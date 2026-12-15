using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Media;
using Android.Opengl;
using Android.OS;
using Android.Views;
using Android.Widget;
using ManagedBass;
using Activity = Android.App.Activity;             // disambiguate from System.Diagnostics.Activity
using Stopwatch = System.Diagnostics.Stopwatch;
using Encoding = System.Text.Encoding;             // disambiguate from Android.Media.Encoding

namespace OpenTaiko.Android;

/// <summary>
/// The Android host for OpenTaiko — the counterpart of the iOS port's GameViewController.
/// A SurfaceView provides the EGL window; a dedicated render thread owns the GL context, the game
/// (constructed ON that thread so NLua stays thread-affine), and the frame loop: render the hosted
/// frame off-screen at the skin's logical resolution, then blit aspect-fit to the surface and
/// eglSwapBuffers (vsync-paced). Touches become single-frame HID key pulses exactly like iOS.
/// Init order matters and mirrors the iOS host: audio props → storage roots/extraction →
/// input devices → GL context → game ctor → InitWithExternalContext.
/// </summary>
#if QUEST
[IntentFilter(new[] { "android.intent.action.MAIN" }, Categories = new[] {
	"android.intent.category.LAUNCHER", "com.oculus.intent.category.VR",
	"org.khronos.openxr.intent.category.IMMERSIVE_HMD" })]
#endif
[Activity(
#if QUEST
	Label = "OpenTaiko VR",
	Exported = true,
#else
	Label = "OpenTaiko",
	MainLauncher = true,
#endif
	ScreenOrientation = ScreenOrientation.SensorLandscape,
	Theme = "@android:style/Theme.NoTitleBar.Fullscreen",
	LaunchMode = LaunchMode.SingleTask,
	ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.UiMode)]
public class MainActivity : Activity, ISurfaceHolderCallback {
	private SurfaceView? _surfaceView;
	private TouchOverlayView? _overlay;
	private TextView? _loadingLabel;

	private AndroidGLContext? _glContext;
	private global::OpenTaiko.OpenTaiko? _game;
	private CInputKeyboard_Android? _input;

	private Thread? _renderThread;
	private volatile bool _running;          // render loop lifetime
	private volatile bool _exitRequested;    // the game's exit stage ran → close the app
	private volatile bool _paused;           // activity paused → loop idles
	private volatile bool _surfaceReady;
	private volatile int _surfaceW, _surfaceH;
	private readonly ConcurrentQueue<Action> _renderActions = new();   // host actions on the GL thread
	private readonly AutoResetEvent _wake = new(false);

	// Off-screen render target at the skin's logical resolution (recreated when the skin changes it)
	private int _fbo, _fboTex, _fboDepth, _fboW, _fboH;
#if QUEST
	private QuestHost? _quest;
	private bool _questGameInitialized;
	private readonly object _questPauseGate = new();
	private volatile bool _questPausePending;
	private const string FirstQuestFrame = "first successful managed presentation";
	private string _lastQuestStage = "none";

	private void CompleteQuestStage(string stage) {
		_lastQuestStage = stage;
		global::Android.Util.Log.Info("OpenTaiko", $"Quest startup completed: {stage}");
	}

	private string QuestStageStatus => $"Last completed Quest startup stage: {_lastQuestStage}";

	// Only the initial frame and explicit pause frames use the fixed time step.
	private void RenderQuestFixedStep() {
		bool presented = RenderOneFrame(1.0 / 60.0);
		if (_lastQuestStage != FirstQuestFrame) {
			if (presented) CompleteQuestStage(FirstQuestFrame);
			else global::Android.Util.Log.Warn("OpenTaiko", $"Quest stopped before first successful managed presentation. {QuestStageStatus}");
		}
		_input?.ReleaseTouchKeys();
	}

	private void CompleteQuestPause() {
		lock (_questPauseGate) {
			_questPausePending = false;
			Monitor.PulseAll(_questPauseGate);
		}
	}
#else
	private int _lastDrumVisual = -1;
#endif

	protected override void OnCreate(Bundle? savedInstanceState) {
		base.OnCreate(savedInstanceState);
#if QUEST
		global::Android.Util.Log.Info("OpenTaiko", "Quest startup started. Last completed Quest startup stage: none");
#endif
		// Invariant culture must hold on EVERY thread (the game runs on the render thread and
		// spawns loaders), not just this one — a comma-decimal device locale otherwise breaks
		// numeric parsing. Desktop gets this via Program.Main on its single main thread.
		Thread.CurrentThread.CurrentCulture = CultureInfo.InvariantCulture;
		CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
#if QUEST
		string? dataRoot = GetExternalFilesDir(null)?.AbsolutePath;
		if (string.IsNullOrWhiteSpace(dataRoot)) {
			global::Android.Util.Log.Error("OpenTaiko", $"Quest startup failed: {QuestStorageError}\n{QuestStageStatus}");
			_loadingLabel = CreateLoadingLabel($"Startup failed:\n{QuestStorageError}");
			SetContentView(_loadingLabel);
			ApplyImmersiveMode();
			return;
		}
		CrashLog.Install(dataRoot);
#else
		CrashLog.Install(GetExternalFilesDir(null)!.AbsolutePath);
#endif
		CrashLog.FlushPreviousCrashLogs();
#if !QUEST
		global::Android.Util.Log.Info("OpenTaiko",
			$"MONO_ENV_OPTIONS='{System.Environment.GetEnvironmentVariable("MONO_ENV_OPTIONS")}'");
#endif

		var root = new FrameLayout(this);
		_surfaceView = new SurfaceView(this);
#if QUEST
		LogQuestSurfaceWait(hasValidSurface: false);
#endif
		_surfaceView.Holder!.AddCallback(this);
		root.AddView(_surfaceView);
		_overlay = new TouchOverlayView(this);
		root.AddView(_overlay);
		_loadingLabel = CreateLoadingLabel("Preparing game data…");
		root.AddView(_loadingLabel);
		SetContentView(root);
		ApplyImmersiveMode();
	}

#if QUEST
	private const string QuestStorageError = "OpenTaiko VR cannot access its game data storage. Check headset storage availability and free space, then close and reopen the app.";
#endif

	private TextView CreateLoadingLabel(string text) {
		var label = new TextView(this) {
			Text = text,
			TextSize = 18,
			Gravity = GravityFlags.Center,
		};
		label.SetTextColor(global::Android.Graphics.Color.White);
		label.SetBackgroundColor(global::Android.Graphics.Color.Black);
		return label;
	}

	public override void OnWindowFocusChanged(bool hasFocus) {
		base.OnWindowFocusChanged(hasFocus);
		if (hasFocus) ApplyImmersiveMode();
	}

	private void ApplyImmersiveMode() {
		if (OperatingSystem.IsAndroidVersionAtLeast(30)) {
			// from API 35 an app targeting it is drawn edge to edge anyway (and the call is deprecated)
			if (!OperatingSystem.IsAndroidVersionAtLeast(35)) Window?.SetDecorFitsSystemWindows(false);
			var controller = Window?.InsetsController;
			if (controller != null) {
				controller.Hide(WindowInsets.Type.SystemBars());
				controller.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
			}
		} else {
#pragma warning disable CA1422
			Window!.DecorView.SystemUiFlags = SystemUiFlags.ImmersiveSticky
				| SystemUiFlags.Fullscreen | SystemUiFlags.HideNavigation
				| SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation;
#pragma warning restore CA1422
		}
	}

	// ── surface lifecycle ────────────────────────────────────────────────────────────────
#if QUEST
	private readonly object _questSurfaceGate = new();
	private ISurfaceHolder? _questSurfaceOwner;
	private int _questSurfaceRevision;
	private ISurfaceHolder? _questClaimedOwner;
	private int? _questRetiringRevision;
	private bool? _questWaitingForDimensions;

	// UI-thread diagnostics only; waiting is not a completed startup stage.
	private void LogQuestSurfaceWait(bool hasValidSurface) {
		if (_renderThread != null || _questWaitingForDimensions == hasValidSurface || IsDestroyed || IsFinishing) return;
		_questWaitingForDimensions = hasValidSurface;
		global::Android.Util.Log.Info("OpenTaiko", hasValidSurface
			? "Quest startup: waiting for positive surface dimensions."
			: "Quest startup: waiting for a valid surface.");
	}

	// Only the GL thread acknowledges retirement, after parking or disposing EGL.
	private void QuestWindowDetached() {
		lock (_questSurfaceGate) {
			_questClaimedOwner = null;
			if (_questRetiringRevision == null) return;
			_questRetiringRevision = null;
			Monitor.PulseAll(_questSurfaceGate);
		}
	}

	private void DisposeQuestContext() {
		_glContext?.Dispose();
		_glContext = null;
		QuestWindowDetached();
	}

	// Surface callbacks publish state only. Never execute gameplay actions during startup.
	private bool TryPrepareQuestWindow(out int width, out int height) {
		width = height = 0;
		var gl = _glContext!;
		while (_running) {
			Surface? window = null;
			int revision;
			lock (_questSurfaceGate) {
				if (!_running) return false;
				revision = _questSurfaceRevision;
				if (_questRetiringRevision == null) {
					if (_surfaceW <= 0 || _surfaceH <= 0 ||
						_questSurfaceOwner?.Surface is not { IsValid: true } current) return false;
					width = _surfaceW;
					height = _surfaceH;
					if (_surfaceReady) return true;
					_questClaimedOwner = _questSurfaceOwner;
					window = current;
				}
			}

			if (window == null) {
				// A timed-out UI wait does not release this ownership barrier.
				if (gl.HasWindowSurface) gl.ParkContext();
				if (gl.HasWindowSurface)
					throw new InvalidOperationException("Quest EGL window remained attached after parking.");
				QuestWindowDetached();
				continue;
			}

			try {
				if (!gl.HasWindowSurface) {
					gl.CreateWindowSurface(window);
					gl.MakeCurrent();
					gl.SwapInterval(1);
				}
				if (!gl.HasWindowSurface)
					throw new InvalidOperationException("Quest EGL window binding failed.");
			} catch (Exception ex) {
				lock (_questSurfaceGate) {
					// A failure on the current revision is a real initialization error.
					if (revision == _questSurfaceRevision) throw;
					// Creation may have succeeded before MakeCurrent failed. Never reuse
					// that partial binding, even when the next callback was only a resize.
					_questRetiringRevision ??= revision;
				}
				global::Android.Util.Log.Warn("OpenTaiko",
					$"Superseded Quest EGL binding {revision}: {ex}\n{QuestStageStatus}");
				continue;
			}

			lock (_questSurfaceGate) {
				if (!_running) return false;
				if (revision != _questSurfaceRevision) continue;
				if (!window.IsValid) return false;
			}
			if (_questGameInitialized) _game!.ResizeViewport(width, height);
			lock (_questSurfaceGate) {
				if (!_running) return false;
				if (revision != _questSurfaceRevision) continue;
				if (!window.IsValid) return false;
				_surfaceReady = true;
				return true;
			}
		}
		return false;
	}

	private bool WaitForQuestWindow(out int width, out int height) {
		while (_running) {
			if (TryPrepareQuestWindow(out width, out height)) return true;
			if (_running) _wake.WaitOne();
		}
		width = height = 0;
		return false;
	}
#endif

	public void SurfaceCreated(ISurfaceHolder holder) {
#if QUEST
		// SurfaceChanged supplies the first usable dimensions for this surface.
		lock (_questSurfaceGate) {
			// Keep the old claim until EGL detaches, even if replacement arrives first.
			if (_questClaimedOwner != null) _questRetiringRevision ??= _questSurfaceRevision;
			_questSurfaceOwner = holder;
			_questSurfaceRevision++;
			_surfaceReady = false;
			_surfaceW = _surfaceH = 0;
			if (_renderThread == null) LogQuestSurfaceWait(holder.Surface?.IsValid == true);
		}
		_wake.Set();
#else
		_surfaceReady = true;
		if (_renderThread == null) {
			_running = true;
			_renderThread = new Thread(RenderMain) { Name = "OpenTaiko GL", IsBackground = false };
			_renderThread.Start();
		} else {
			// Surface came back after backgrounding: rebuild the EGL window surface on the GL thread.
			_renderActions.Enqueue(() => {
				_glContext?.CreateWindowSurface(_surfaceView!.Holder!.Surface!);
				_glContext?.MakeCurrent();
			});
		}
		_wake.Set();
#endif
	}

	public void SurfaceChanged(ISurfaceHolder holder, global::Android.Graphics.Format format, int width, int height) {
#if QUEST
		lock (_questSurfaceGate) {
			if (!ReferenceEquals(holder, _questSurfaceOwner)) return;
			_questSurfaceRevision++;
			_surfaceReady = false;
			_surfaceW = _surfaceH = 0;
			if (IsDestroyed || IsFinishing) return;
			bool validSurface = holder.Surface?.IsValid == true;
			if (!validSurface || width <= 0 || height <= 0) {
				LogQuestSurfaceWait(validSurface);
				return;
			}
			_surfaceW = width;
			_surfaceH = height;
			if (_renderThread == null) {
				_running = true;
				_renderThread = new Thread(RenderMain) { Name = "OpenTaiko GL", IsBackground = false };
				global::Android.Util.Log.Info("OpenTaiko", $"Quest startup: starting managed render thread with surface {width}x{height}.");
				_renderThread.Start();
			}
		}
#else
		_surfaceW = width; _surfaceH = height;
		_renderActions.Enqueue(() => _game?.ResizeViewport(width, height));
#endif
		_wake.Set();
	}

	public void SurfaceDestroyed(ISurfaceHolder holder) {
#if QUEST
		int revision;
		lock (_questSurfaceGate) {
			if (ReferenceEquals(holder, _questSurfaceOwner)) {
				_questSurfaceOwner = null;
				_questSurfaceRevision++;
				_surfaceReady = false;
				_surfaceW = _surfaceH = 0;
				LogQuestSurfaceWait(hasValidSurface: false);
			}
			// A late destruction callback may still own EGL, but never the new size.
			if (!ReferenceEquals(holder, _questClaimedOwner)) return;
			revision = _questRetiringRevision ?? _questSurfaceRevision;
			_questRetiringRevision = revision;
			_wake.Set();
			Monitor.Wait(_questSurfaceGate, TimeSpan.FromSeconds(3));
			if (_questRetiringRevision != revision) return;
		}
		global::Android.Util.Log.Warn("OpenTaiko",
			$"Quest surface retirement {revision} timed out; EGL detachment is still pending. {QuestStageStatus}");
#else
		_surfaceReady = false;
		// Park the context on a pbuffer so GL resources survive; block until done so Android can
		// safely release the Surface after this callback returns.
		using var done = new ManualResetEventSlim(false);
		_renderActions.Enqueue(() => { _glContext?.ParkContext(); done.Set(); });
		_wake.Set();
		done.Wait(TimeSpan.FromSeconds(3));
#endif
	}

	// ── render thread ───────────────────────────────────────────────────────────────────
	private void RenderMain() {
		try {
			InitializeGameOnRenderThread();
		} catch (Exception ex) {
#if QUEST
			ReleaseQuestResources();
			string status = QuestStageStatus;
			global::Android.Util.Log.Error("OpenTaiko", $"Game init failed. {status}\n{ex}");
			RunOnUiThread(() => { if (_loadingLabel != null) _loadingLabel.Text = $"Startup failed:\n{status}\n{ex.Message}"; });
			// The startup failure itself may be loss of the crash-log storage.
			try { CrashLog.Write(ex, "GameInit"); }
			catch (Exception logError) {
				global::Android.Util.Log.Warn("OpenTaiko", $"Could not save GameInit crash log: {logError}");
			}
#else
			CrashLog.Write(ex, "GameInit");
			global::Android.Util.Log.Error("OpenTaiko", $"Game init failed: {ex}");
			RunOnUiThread(() => { if (_loadingLabel != null) _loadingLabel.Text = $"Startup failed:\n{ex.Message}"; });
#endif
			return;
		}
#if QUEST
		try {
			if (_running) RunRenderLoop();
		} finally {
			ReleaseQuestResources();
		}
#else
		RunRenderLoop();
		_game?.ShutdownHosted();
		_game?.Dispose();
		_glContext?.Dispose();
#endif

		// The game asked to exit (exit stage): close the activity and end the process — mono's
		// background threads would otherwise keep the "closed" app alive in a broken half-state.
		// The short delay lets the finish/task-removal animation land before the process dies.
		if (_exitRequested) {
			RunOnUiThread(() => {
				FinishAndRemoveTask();
				new global::Android.OS.Handler(global::Android.OS.Looper.MainLooper!).PostDelayed(
					() => global::Android.OS.Process.KillProcess(global::Android.OS.Process.MyPid()), 400);
			});
		}
	}

#if QUEST
	private void ReleaseQuestResources() {
		_running = false;
		_surfaceReady = false;
		CompleteQuestPause();
		void Release(Action action) {
			try { action(); }
			catch (Exception cleanupError) {
				global::Android.Util.Log.Error("OpenTaiko", $"Quest cleanup: {cleanupError}\n{QuestStageStatus}");
			}
		}

		// A failed host or game shutdown must not strand a pending EGL retirement.
		Release(() => _quest?.Dispose());
		if (_questGameInitialized) Release(() => _game!.ShutdownHosted());
		Release(() => _game?.Dispose());
		Release(DisposeQuestContext);
		_quest = null;
		_game = null;
		_questGameInitialized = false;
	}
#endif

	private void RunRenderLoop() {
		RunOnUiThread(() => _loadingLabel!.Visibility = ViewStates.Gone);

		var sw = Stopwatch.StartNew();
		double last = 0;
		while (_running) {
			try {
#if QUEST
				if (!_surfaceReady && !TryPrepareQuestWindow(out _, out _)) {
					if (_running) _wake.WaitOne(100);
					continue;
				}
#endif
				while (_renderActions.TryDequeue(out var act)) {
					try { act(); } catch (Exception ex) {
#if QUEST
						global::Android.Util.Log.Warn("OpenTaiko", $"render action: {ex}\n{QuestStageStatus}");
#else
						global::Android.Util.Log.Warn("OpenTaiko", $"render action: {ex}");
#endif
					}
				}
#if QUEST
				// Read activity state first: resume never cancels an outstanding game pause.
				bool paused = _paused;
				if (_questPausePending) {
					if (!TryPrepareQuestWindow(out _, out _) || !_glContext!.HasWindowSurface) {
						if (_running) _wake.WaitOne(100);
						continue;
					}
					if (!_running || !_surfaceReady) continue;
					try {
						if (global::OpenTaiko.OpenTaiko.rCurrentStage?.eStageID == CStage.EStage.Game) {
							_input!.KeyDown(TouchOverlayView.HID_ESC);
							try { RenderQuestFixedStep(); }
							finally { _input.KeyUp(TouchOverlayView.HID_ESC); }
						}
					} finally {
						CompleteQuestPause();
					}
					last = sw.Elapsed.TotalSeconds;
					continue;
				}
				if (paused || !_surfaceReady || _glContext == null || !_glContext.HasWindowSurface) {
#else
				if (_paused || !_surfaceReady || _glContext == null || !_glContext.HasWindowSurface) {
#endif
					_wake.WaitOne(100);
					continue;
				}

				double now = sw.Elapsed.TotalSeconds;
#if !QUEST
				double delta = last > 0 ? now - last : 1.0 / 60.0;
				last = now;
#endif

#if QUEST
				if (last > 0) {
					RenderOneFrame(now - last);
					_input?.ReleaseTouchKeys();
				} else RenderQuestFixedStep();
				last = now;
#else
				RenderOneFrame(delta);
#endif
			} catch (Exception ex) {
				// Keep the crash readable on screen instead of a silent process death.
				CrashLog.Write(ex, "RenderFrame");
#if QUEST
				string status = QuestStageStatus;
				global::Android.Util.Log.Error("OpenTaiko", $"Quest frame failed. {status}");
#endif
				RunOnUiThread(() => {
					if (_loadingLabel != null) {
#if QUEST
						_loadingLabel.Text = $"Crashed:\n{status}\n{ex.Message}\n(see files/CrashLogs)";
#else
						_loadingLabel.Text = $"Crashed:\n{ex.Message}\n(see files/CrashLogs)";
#endif
						_loadingLabel.Visibility = ViewStates.Visible;
					}
				});
				break;
			}
		}
	}

#if QUEST
	private bool RenderOneFrame(double delta) {
		if (_game == null) return false;
#else
	private void RenderOneFrame(double delta) {
		if (_game == null) return;
#endif

		// Apply UI-thread input events on this thread before the game update (see CInputKeyboard_Android).
		_input?.FlushQueuedKeys();

#if !QUEST
		// Track the touch-drum size setting (mirrors the iOS host's per-frame overlay rebuild)
		int visual = global::OpenTaiko.OpenTaiko.ConfigIni?.nTouchDrumVisual ?? 30;
		bool navMode = global::OpenTaiko.OpenTaiko.rCurrentStage?.eStageID == CStage.EStage.Config;
		if (visual != _lastDrumVisual || navMode != _overlay!.ArrowNavMode) {
			_lastDrumVisual = visual;
			RunOnUiThread(() => {
				_overlay!.DonRadiusPercent = visual;
				_overlay.ArrowNavMode = navMode;
				_overlay.Invalidate();
			});
		}

#endif
		EnsureRenderTarget(FDK.GameWindowSize.Width, FDK.GameWindowSize.Height);
		_game.HostRenderTargetFbo = (uint)_fbo;
		_game.RenderHostedFrame(delta);

#if QUEST
		// Admit the completed frame against the current EGL claim. A replacement
		// after admission must retire that claim on this thread after Present returns.
		while (true) {
			lock (_questSurfaceGate) {
				if (!_running) return false;
				if (_surfaceReady && _questRetiringRevision == null &&
					ReferenceEquals(_questClaimedOwner, _questSurfaceOwner) &&
					_questClaimedOwner?.Surface is { IsValid: true }) break;
			}
			// Rebind without replaying input or advancing the game a second time.
			if (!WaitForQuestWindow(out _, out _)) return false;
		}
		bool presented = _quest!.Present(_fboTex, (float)_fboW / _fboH, _input!);
		if (!presented) {
			_exitRequested = true;
			_running = false;
		}
		// Quest callers record startup progress before releasing single-frame input.
		return presented;
#else
		// Present: aspect-fit blit of the logical-resolution target onto the surface.
		GLES30.GlBindFramebuffer(GLES30.GlReadFramebuffer, _fbo);
		GLES30.GlBindFramebuffer(GLES30.GlDrawFramebuffer, 0);
		GLES30.GlViewport(0, 0, _surfaceW, _surfaceH);
		GLES30.GlClearColor(0, 0, 0, 1);
		GLES30.GlClear(GLES30.GlColorBufferBit);
		double scale = Math.Min((double)_surfaceW / _fboW, (double)_surfaceH / _fboH);
		int dw = (int)(_fboW * scale), dh = (int)(_fboH * scale);
		int dx = (_surfaceW - dw) / 2, dy = (_surfaceH - dh) / 2;
		GLES30.GlBlitFramebuffer(0, 0, _fboW, _fboH, dx, dy, dx + dw, dy + dh,
			GLES30.GlColorBufferBit, GLES30.GlLinear);
		_glContext!.SwapBuffers();

		// Touch pulses last one frame (identical to the iOS host)
		_input?.ReleaseTouchKeys();
#endif
	}

	private void EnsureRenderTarget(int w, int h) {
		if (_fbo != 0 && _fboW == w && _fboH == h) return;
		if (_fbo != 0) {
			GLES30.GlDeleteFramebuffers(1, new[] { _fbo }, 0);
			GLES30.GlDeleteTextures(1, new[] { _fboTex }, 0);
			GLES30.GlDeleteRenderbuffers(1, new[] { _fboDepth }, 0);
		}
		int[] id = new int[1];
		GLES30.GlGenTextures(1, id, 0); _fboTex = id[0];
		GLES30.GlBindTexture(GLES30.GlTexture2d, _fboTex);
		GLES30.GlTexImage2D(GLES30.GlTexture2d, 0, GLES30.GlRgba8, w, h, 0, GLES30.GlRgba, GLES30.GlUnsignedByte, null);
		GLES30.GlTexParameteri(GLES30.GlTexture2d, GLES30.GlTextureMinFilter, GLES30.GlLinear);
		GLES30.GlTexParameteri(GLES30.GlTexture2d, GLES30.GlTextureMagFilter, GLES30.GlLinear);
		GLES30.GlGenRenderbuffers(1, id, 0); _fboDepth = id[0];
		GLES30.GlBindRenderbuffer(GLES30.GlRenderbuffer, _fboDepth);
		GLES30.GlRenderbufferStorage(GLES30.GlRenderbuffer, GLES30.GlDepth24Stencil8, w, h);
		GLES30.GlGenFramebuffers(1, id, 0); _fbo = id[0];
		GLES30.GlBindFramebuffer(GLES30.GlFramebuffer, _fbo);
		GLES30.GlFramebufferTexture2D(GLES30.GlFramebuffer, GLES30.GlColorAttachment0, GLES30.GlTexture2d, _fboTex, 0);
		GLES30.GlFramebufferRenderbuffer(GLES30.GlFramebuffer, GLES30.GlDepthStencilAttachment, GLES30.GlRenderbuffer, _fboDepth);
		_fboW = w; _fboH = h;
	}

	// ── game bring-up (on the render thread; mirrors GameViewController.InitializeGame order) ────
	private void InitializeGameOnRenderThread() {
		// 1) Audio: the device's native rate + burst size make BASS's AAudio output take the
		//    low-latency fast-mixer path (see FDK CSoundDeviceBASS.Android.cs).
		var audioManager = (AudioManager?)GetSystemService(AudioService);
		if (audioManager != null) {
			if (int.TryParse(audioManager.GetProperty(AudioManager.PropertyOutputSampleRate), out int rate))
				FDK.CSoundDeviceBASS.AndroidSampleRate = rate;
			if (int.TryParse(audioManager.GetProperty(AudioManager.PropertyOutputFramesPerBuffer), out int frames))
				FDK.CSoundDeviceBASS.AndroidFramesPerBuffer = frames;
			global::Android.Util.Log.Info("OpenTaiko",
				$"Audio device: rate={FDK.CSoundDeviceBASS.AndroidSampleRate} framesPerBuffer={FDK.CSoundDeviceBASS.AndroidFramesPerBuffer}");
			RequestAudioFocus(audioManager);
		}

		// 2) Storage: extract bundled data once, then root the whole game there (the shared code
		//    resolves everything against the current directory).
#if QUEST
		// Storage may have become unavailable since the activity was created.
		string? dataRoot = GetExternalFilesDir(null)?.AbsolutePath;
		if (string.IsNullOrWhiteSpace(dataRoot)) throw new IOException(QuestStorageError);
#else
		string dataRoot = GetExternalFilesDir(null)!.AbsolutePath;
#endif
		AssetExtractor.EnsureExtracted(this, dataRoot, (done, total) =>
			RunOnUiThread(() => _loadingLabel!.Text = $"Preparing game data… {done}/{total}"));
#if QUEST
		CompleteQuestStage("asset extraction");
#endif
		// Songs are user-provided (not bundled — see the csproj note): make the folder they drop
		// charts into over USB/MTP.
		Directory.CreateDirectory(Path.Combine(dataRoot, "Songs"));
#if !QUEST
		// Offer the full official soundtrack as an in-app download (resumable; user can decline).
		global::OpenTaiko.SoundtrackDownloader.EnsureSoundtrack(new AndroidSoundtrackDownloadHost(this), dataRoot,
			s => RunOnUiThread(() => { if (_loadingLabel != null) _loadingLabel.Text = s; }));
#endif
		Directory.SetCurrentDirectory(dataRoot);

		// 3) Input + GL context, then the game itself.
#if QUEST
		if (!_running) return;
#endif
		_input = new CInputKeyboard_Android();
		global::OpenTaiko.OpenTaiko.ExternalInputDevices = new List<FDK.IInputDevice> { _input };

#if QUEST
		// RenderMain owns teardown from the moment each resource is acquired.
		var gl = _glContext = new AndroidGLContext();
		if (!WaitForQuestWindow(out _, out _)) return;
		CompleteQuestStage("EGL initialization");
		FDK.Game.HostExitRequested = () => { _exitRequested = true; _running = false; _wake.Set(); };
		if (!WaitForQuestWindow(out _, out _)) return;
		_game = new global::OpenTaiko.OpenTaiko();
		if (!WaitForQuestWindow(out int initialWidth, out int initialHeight)) return;
		_game.InitWithExternalContext(gl, initialWidth, initialHeight);
		_questGameInitialized = true;
		CompleteQuestStage("external game-context initialization");
		if (!WaitForQuestWindow(out _, out _)) return;
		_quest = new QuestHost(this);
		CompleteQuestStage("native Quest host creation");
#else
		_glContext = new AndroidGLContext();
		_glContext.CreateWindowSurface(_surfaceView!.Holder!.Surface!);
		_glContext.MakeCurrent();
		_glContext.SwapInterval(1);

		// The exit stage calls Game.Exit(): end the render loop, which shuts the game down
		// (config/score save via ShutdownHosted) and then closes the activity.
		FDK.Game.HostExitRequested = () => { _exitRequested = true; _running = false; _wake.Set(); };

		_game = new global::OpenTaiko.OpenTaiko();
		_game.InitWithExternalContext(_glContext, _surfaceW, _surfaceH);
#endif

		// 4) Native text input: same shared hook the iOS host uses.
		global::OpenTaiko.CTextInput.iOSTextInputHandler = (currentText, maxLength, callback) => {
			RunOnUiThread(() => {
				var edit = new EditText(this) { Text = currentText };
				new AlertDialog.Builder(this)
					.SetTitle("Enter text")!
					.SetView(edit)!
					.SetPositiveButton("OK", (_, _) => {
						string text = edit.Text ?? "";
						if (text.Length > maxLength) text = text[..(int)maxLength];
						callback(text);
					})!
					.SetNegativeButton("Cancel", (_, _) => callback(null))!
					.SetCancelable(false)!
					.Show();
			});
		};
	}

	private void RequestAudioFocus(AudioManager audioManager) {
		if (!OperatingSystem.IsAndroidVersionAtLeast(26)) return;   // AudioFocusRequest is API 26+
		try {
			var attrs = new AudioAttributes.Builder()
				.SetUsage(AudioUsageKind.Game)!
				.SetContentType(AudioContentType.Music)!
				.Build()!;
			var request = new AudioFocusRequestClass.Builder(AudioFocus.Gain)
				.SetAudioAttributes(attrs)!
				.Build()!;
			audioManager.RequestAudioFocus(request);
		} catch (Exception ex) {
			global::Android.Util.Log.Warn("OpenTaiko", $"Audio focus request failed: {ex.Message}");
		}
	}

	// ── input events ────────────────────────────────────────────────────────────────────
	public override bool OnTouchEvent(MotionEvent? e) {
		if (e == null || _input == null || _overlay == null) return base.OnTouchEvent(e);
		int action = (int)e.ActionMasked;
		if (action == (int)MotionEventActions.Down || action == (int)MotionEventActions.PointerDown) {
			int idx = e.ActionIndex;
			long hid = _overlay.HitTest(e.GetX(idx), e.GetY(idx));
			if (hid >= 0) _input.TouchKeyDown(hid);
			return true;   // consume moves/ups: touches are single-frame pulses
		}
		return true;
	}

	public override bool OnKeyDown(Keycode keyCode, KeyEvent? e) {
		if (keyCode is Keycode.VolumeUp or Keycode.VolumeDown or Keycode.VolumeMute)
			return base.OnKeyDown(keyCode, e);
		long hid = CInputKeyboard_Android.KeycodeToHid(keyCode);
		if (hid != 0 && _input != null) { _input.KeyDown(hid); return true; }
		return base.OnKeyDown(keyCode, e);
	}

	public override bool OnKeyUp(Keycode keyCode, KeyEvent? e) {
		if (keyCode is Keycode.VolumeUp or Keycode.VolumeDown or Keycode.VolumeMute)
			return base.OnKeyUp(keyCode, e);
		long hid = CInputKeyboard_Android.KeycodeToHid(keyCode);
		if (hid != 0 && _input != null) { _input.KeyUp(hid); return true; }
		return base.OnKeyUp(keyCode, e);
	}

	// ── app lifecycle ───────────────────────────────────────────────────────────────────
	protected override void OnPause() {
		base.OnPause();
		// During gameplay, pulse ESC and render one frame so the in-game pause engages (iOS parity),
		// then idle the loop and silence BASS.
#if QUEST
		if (!_running) {
			_paused = true;
			return;
		}
		lock (_questPauseGate) {
			bool requestPause = !_paused && _running && _quest != null &&
				global::OpenTaiko.OpenTaiko.rCurrentStage?.eStageID == CStage.EStage.Game;
			_paused = true;
			if (requestPause) {
				// Coalesce requests across surface loss. Only the GL thread clears this flag.
				_questPausePending = true;
				_wake.Set();
				if (_surfaceReady) Monitor.Wait(_questPauseGate, TimeSpan.FromSeconds(1));
			}
		}
#else
		if (_game != null && _input != null &&
			global::OpenTaiko.OpenTaiko.rCurrentStage?.eStageID == CStage.EStage.Game) {
			using var done = new ManualResetEventSlim(false);
			_renderActions.Enqueue(() => {
				_input.KeyDown(TouchOverlayView.HID_ESC);
				RenderOneFrame(1.0 / 60.0);
				_input.KeyUp(TouchOverlayView.HID_ESC);
				done.Set();
			});
			_wake.Set();
			done.Wait(TimeSpan.FromSeconds(1));
		}
		_paused = true;
#endif
		try { Bass.Pause(); } catch { }
	}

	protected override void OnResume() {
		base.OnResume();
		ApplyImmersiveMode();
#if QUEST
		if (!_running) {
			_paused = false;
			return;
		}
#endif
		try { Bass.Start(); } catch { }
		_paused = false;
		_wake.Set();
	}

	public override void OnTrimMemory(TrimMemory level) {
		base.OnTrimMemory(level);
#if QUEST
		if (!_running || _quest == null) return;
#endif
		if (level >= TrimMemory.RunningLow) {
			_renderActions.Enqueue(() =>
				FDK.CTexture.EvictLeastRecentlyDrawnDownTo(512L * 1024 * 1024));
			_wake.Set();
		}
	}

	protected override void OnDestroy() {
		_running = false;
		_wake.Set();
		_renderThread?.Join(TimeSpan.FromSeconds(5));
		base.OnDestroy();
	}
}
