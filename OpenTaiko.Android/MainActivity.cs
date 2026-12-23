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
/// A dedicated render thread owns the GL context, game (NLua is thread-affine) and frame loop.
/// Phone blits the hosted frame to a SurfaceView. Quest renders offscreen and shares the
/// game texture with OpenXR; it must not wait for a phone window to start or resume.
/// Quest creates its shared EGL context and cabinet before installation so the
/// player can see progress and retry without a working game data directory.
/// </summary>
#if QUEST
[IntentFilter(new[] { "android.intent.action.MAIN" }, Categories = new[] {
	"android.intent.category.LAUNCHER", "com.oculus.intent.category.VR",
	"org.khronos.openxr.intent.category.IMMERSIVE_HMD" })]
#endif
[Activity(
#if QUEST
	Label = "VRTaiko",
	Exported = true,
#else
	Label = "OpenTaiko",
	MainLauncher = true,
#endif
	ScreenOrientation = ScreenOrientation.SensorLandscape,
	Theme = "@android:style/Theme.NoTitleBar.Fullscreen",
	LaunchMode = LaunchMode.SingleTask,
	ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.KeyboardHidden | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.UiMode)]
public partial class MainActivity : Activity
#if !QUEST
	, ISurfaceHolderCallback
#endif
{
#if QUEST
	private QuestStartup? _questStartup;
	private QuestSettings? _questSettings;
#else
	private SurfaceView? _surfaceView;
	private TouchOverlayView? _overlay;
	private Thread? _renderThread;
	private volatile bool _surfaceReady;
	private volatile int _surfaceW, _surfaceH;
#endif
	private TextView? _loadingLabel;

	private AndroidGLContext? _glContext;
	private global::OpenTaiko.OpenTaiko? _game;
	private CInputKeyboard_Android? _input;

	private volatile bool _running;          // render loop lifetime
	private volatile bool _exitRequested;    // the game's exit stage ran → close the app
	private volatile bool _paused;           // activity paused → loop idles
	private readonly ConcurrentQueue<Action> _renderActions = new();   // host actions on the GL thread
	private readonly AutoResetEvent _wake = new(false);

	// Off-screen render target at the skin's logical resolution (recreated when the skin changes it)
	private int _fbo, _fboTex, _fboDepth, _fboW, _fboH;
#if QUEST
	private QuestHost? _quest;
	private volatile bool _questGameInitialized;
	private readonly object _questPauseGate = new();
	private volatile bool _questPausePending;
	private const string FirstQuestFrame = "first successful managed presentation";
	private const string QuestTitleFrame = "Matsuri title frame";
	private string _lastQuestStage = "none";

	private void CompleteQuestStage(string stage) {
		_lastQuestStage = stage;
		global::Android.Util.Log.Info("OpenTaiko", $"Quest startup completed: {stage}");
	}

	private string QuestStageStatus => $"Last completed Quest startup stage: {_lastQuestStage}";

	// Only the initial frame and explicit pause frames use the fixed time step.
	private void RenderQuestFixedStep() {
		bool presented = RenderOneFrame(1.0 / 60.0);
		if (_lastQuestStage != FirstQuestFrame && _lastQuestStage != QuestTitleFrame) {
			if (global::OpenTaiko.OpenTaiko.rCurrentStage?.eStageID == CStage.EStage.CRASH)
				global::Android.Util.Log.Error("OpenTaiko", $"Quest startup rendered the system error screen. {QuestStageStatus}");
			else if (presented) CompleteQuestStage(FirstQuestFrame);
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
#if !QUEST
		CrashLog.Install(GetExternalFilesDir(null)!.AbsolutePath);
		CrashLog.FlushPreviousCrashLogs();
		global::Android.Util.Log.Info("OpenTaiko",
			$"MONO_ENV_OPTIONS='{System.Environment.GetEnvironmentVariable("MONO_ENV_OPTIONS")}'");
#endif

#if QUEST
		_loadingLabel = CreateLoadingLabel("Preparing game data…");
		SetContentView(_loadingLabel);
		_questStartup = new QuestStartup(RenderMain, ResumeRendering);
		_running = true;
#else
		var root = new FrameLayout(this);
		_surfaceView = new SurfaceView(this);
		_surfaceView.Holder!.AddCallback(this);
		root.AddView(_surfaceView);
		_overlay = new TouchOverlayView(this);
		root.AddView(_overlay);
		_loadingLabel = CreateLoadingLabel("Preparing game data…");
		root.AddView(_loadingLabel);
		SetContentView(root);
#endif
		ApplyImmersiveMode();
	}

#if QUEST
	private bool InstallQuestData(QuestHost host) {
		string? ResolveRoot() {
			global::Android.Util.Log.Info("OpenTaiko", "Quest: checking game data storage and packaged assets");
			try { return GetExternalFilesDir(null)?.AbsolutePath; }
			catch (Java.Lang.SecurityException ex) { throw new UnauthorizedAccessException("Quest storage access denied.", ex); }
		}
		void Install(string root, Action<int, int> progress, CancellationToken stop) {
			try { AssetExtractor.EnsureExtracted(this, root, progress, stop); }
			catch (Java.IO.IOException ex) { throw new IOException("Could not read packaged assets.", ex); }
			stop.ThrowIfCancellationRequested();
			Directory.SetCurrentDirectory(root);
			CrashLog.Install(root);
			CrashLog.FlushPreviousCrashLogs();
		}
		InstallCommand Present(InstallPhase phase, int percent) {
			while (_running && _paused) _wake.WaitOne();
			if (!_running) return InstallCommand.Exit;
			var command = host.PresentInstallation(phase, percent);
			if (command == InstallCommand.Exit) _exitRequested = true;
			return command;
		}
		return QuestInstallation.Run(ResolveRoot, Install, Present, error => {
			global::Android.Util.Log.Error("OpenTaiko", $"Quest installation failed. {QuestStageStatus}\n{error}");
			RunOnUiThread(() => _loadingLabel!.Text = $"Installation failed:\n{error.Message}\nPress A to retry in VR.");
		});
	}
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

#if !QUEST
	// ── phone surface lifecycle ──────────────────────────────────────────────────────────
	public void SurfaceCreated(ISurfaceHolder holder) {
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
	}

	public void SurfaceChanged(ISurfaceHolder holder, global::Android.Graphics.Format format, int width, int height) {
		_surfaceW = width; _surfaceH = height;
		_renderActions.Enqueue(() => _game?.ResizeViewport(width, height));
		_wake.Set();
	}

	public void SurfaceDestroyed(ISurfaceHolder holder) {
		_surfaceReady = false;
		// Park the context on a pbuffer so GL resources survive; block until done so Android can
		// safely release the Surface after this callback returns.
		using var done = new ManualResetEventSlim(false);
		_renderActions.Enqueue(() => { _glContext?.ParkContext(); done.Set(); });
		_wake.Set();
		done.Wait(TimeSpan.FromSeconds(3));
	}
#endif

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

		// Quest also needs to handle Quit from the headset menu, which bypasses the exit stage.
#if QUEST
		if (_exitRequested) RunOnUiThread(FinishAndRemoveTask);
#else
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
#endif
	}

#if QUEST
	private void ReleaseQuestResources() {
		_running = false;
		CompleteQuestPause();
		void Release(Action action) {
			try { action(); }
			catch (Exception cleanupError) {
				global::Android.Util.Log.Error("OpenTaiko", $"Quest cleanup: {cleanupError}\n{QuestStageStatus}");
			}
		}

		// ShutdownHosted disposes the shared context on success. Keep ownership
		// here if startup stopped early or shutdown failed before disposal.
		Release(() => _quest?.Dispose());
		if (_questGameInitialized) Release(() => {
			_game!.ShutdownHosted();
			_glContext = null;
		});
		Release(() => _game?.Dispose());
		Release(() => _glContext?.Dispose());
		_glContext = null;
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
					if (!_running) break;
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
				if (paused) {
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
#if QUEST
		bool drawingTitle = _lastQuestStage == FirstQuestFrame &&
			global::OpenTaiko.OpenTaiko.rCurrentStage?.customStageName == "_title";
#endif
		_game.RenderHostedFrame(delta);

#if QUEST
		if (!_running) return false;
		if (global::OpenTaiko.OpenTaiko.rCurrentStage is { eStageID: CStage.EStage.Config } or { customStageName: "_title" })
			_questSettings?.SaveChanges();
		bool presented = _quest!.Present(_fboTex, (float)_fboW / _fboH, _input!);
		if (!presented) {
			_exitRequested = true;
			_running = false;
		} else if (drawingTitle && global::OpenTaiko.OpenTaiko.rCurrentStage?.customStageName == "_title") {
			CompleteQuestStage(QuestTitleFrame);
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
#if QUEST
		// The cabinet and its glyphs live in the APK, not the writable data root.
		var gl = _glContext = new AndroidGLContext();
		gl.BindOffscreen();
		CompleteQuestStage("EGL initialization");
		while (_running && _paused) _wake.WaitOne();
		if (!_running) return;
		_quest = new QuestHost(this);
		CompleteQuestStage("native Quest host creation");
		if (!InstallQuestData(_quest)) {
			_running = false;
			return;
		}
		CompleteQuestStage("asset extraction");
		if (!_running) return;
#endif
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

#if !QUEST
		// 2) Phone storage and optional soundtrack.
		string dataRoot = GetExternalFilesDir(null)!.AbsolutePath;
		AssetExtractor.EnsureExtracted(this, dataRoot, (done, total) =>
			RunOnUiThread(() => _loadingLabel!.Text = $"Preparing game data… {done}/{total}"));
		Directory.CreateDirectory(Path.Combine(dataRoot, "Songs"));
		// Offer the full official soundtrack as an in-app download (resumable; user can decline).
		global::OpenTaiko.SoundtrackDownloader.EnsureSoundtrack(new AndroidSoundtrackDownloadHost(this), dataRoot,
			s => RunOnUiThread(() => { if (_loadingLabel != null) _loadingLabel.Text = s; }));
		Directory.SetCurrentDirectory(dataRoot);
#endif

		// 3) Input + GL context, then the game itself.
		_input = new CInputKeyboard_Android();
		global::OpenTaiko.OpenTaiko.ExternalInputDevices = new List<FDK.IInputDevice> { _input };

#if QUEST
		FDK.Game.HostExitRequested = () => { _exitRequested = true; _running = false; _wake.Set(); };
		CConfigOptionBuilder.PickOsu = PickOsu;
		_game = new global::OpenTaiko.OpenTaiko();
		// A previous installation can still have its old skin and saved SkinPath.
		global::OpenTaiko.OpenTaiko.ConfigIni.strSystemSkinSubfolderFullName =
			Path.Combine(Directory.GetCurrentDirectory(), "System", "Matsuri") + Path.DirectorySeparatorChar;
		if (!_running) return;
		_game.InitWithExternalContext(gl, FDK.GameWindowSize.Width, FDK.GameWindowSize.Height);
		_questGameInitialized = true;
		_questSettings = new QuestSettings(global::OpenTaiko.OpenTaiko.ConfigIni,
			Path.Combine(global::OpenTaiko.OpenTaiko.strEXEFolder, "Config.ini"));
		CompleteQuestStage("external game-context initialization");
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
#if !QUEST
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

#endif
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
		if (!_running || !_questGameInitialized) {
			_paused = true;
			return;
		}
		lock (_questPauseGate) {
			bool requestPause = !_paused && _running &&
				global::OpenTaiko.OpenTaiko.rCurrentStage?.eStageID == CStage.EStage.Game;
			_paused = true;
			if (requestPause) {
				// Only the GL thread acknowledges the pending pause.
				_questPausePending = true;
				_wake.Set();
				Monitor.Wait(_questPauseGate, TimeSpan.FromSeconds(1));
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
		if (_running && !IsFinishing && !IsDestroyed) _questStartup!.Resume();
#else
		ResumeRendering();
#endif
	}

	private void ResumeRendering() {
#if QUEST
		if (_questGameInitialized)
#endif
		try { Bass.Start(); } catch { }
		_paused = false;
		_wake.Set();
	}

	public override void OnTrimMemory(TrimMemory level) {
		base.OnTrimMemory(level);
#if QUEST
		if (!_running || !_questGameInitialized) return;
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
#if QUEST
		_importStop.Cancel();
		CConfigOptionBuilder.PickOsu = null;
		bool finished = IsFinishing && !IsChangingConfigurations;
		bool stopped = _questStartup?.Join(TimeSpan.FromSeconds(5)) ?? true;
#else
		_renderThread?.Join(TimeSpan.FromSeconds(5));
#endif
		base.OnDestroy();
#if QUEST
		// OpenTaiko's Lua modules and GL resources live for one process. A headset
		// quit can leave Mono cached even after ShutdownHosted tore down the game.
		// Only end a finished task, and never interrupt the worker writing saves.
		if (finished && stopped)
			global::Android.OS.Process.KillProcess(global::Android.OS.Process.MyPid());
#endif
	}
}
