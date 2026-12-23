using System.Runtime.InteropServices;
using Android.App;
using Android.Runtime;

namespace OpenTaiko.Android;

/// <summary>Render-thread bridge to the OpenXR context sharing the game's GLES texture.</summary>
internal sealed class QuestHost : IDisposable {
	private nint _app;
	private readonly LaneNote[] notes = new LaneNote[128];

	[DllImport("taikoxr")]
	private static extern nint quest_create(nint environment, nint activity, nint assets,
		[MarshalAs(UnmanagedType.LPUTF8Str)] string? filesDir);
	[DllImport("taikoxr")]
	private static extern long quest_frame(nint app, int texture, float aspect, int score, int combo, int menu,
		int view, [In] LaneNote[] notes, int count, int good, int ok, int miss, int balloon);
	[DllImport("taikoxr")]
	private static extern InstallCommand quest_install_frame(nint app, InstallPhase phase, int percent);
	[DllImport("taikoxr")]
	private static extern void quest_destroy(nint app);
	[DllImport("taikoxr")]
	private static extern int quest_refresh_rates(nint app, int capacity, [Out] float[]? rates);
	[DllImport("taikoxr")]
	private static extern int quest_set_refresh_rate(nint app, float hz);

	public InstallCommand PresentInstallation(InstallPhase phase, int percent) => quest_install_frame(_app, phase, percent);

	public QuestHost(Activity activity) {
		var assets = activity.Assets!;
		var environment = JNIEnv.Handle;
		var activityHandle = activity.Handle;
		var assetsHandle = assets.Handle;
		try {
			_app = quest_create(environment, activityHandle, assetsHandle, activity.FilesDir?.AbsolutePath);
		} catch (DllNotFoundException ex) {
			throw new DllNotFoundException(
				"Could not load libtaikoxr.so or one of its dependencies. " +
				"Rebuild the Quest native libraries and verify the ARM64 APK contains " +
				$"libtaikoxr.so and libopenxr_loader.so.\n{ex.Message}", ex);
		} catch (BadImageFormatException ex) {
			throw new BadImageFormatException(
				"The Quest native bridge or one of its dependencies has an invalid binary format. " +
				$"Rebuild and package the arm64-v8a libraries for android-arm64.\n{ex.Message}", ex);
		} catch (EntryPointNotFoundException ex) {
			throw new EntryPointNotFoundException(
				"The Quest native bridge could not resolve quest_create. " +
				$"Rebuild libtaikoxr.so from the same revision as the managed host and reinstall the APK.\n{ex.Message}", ex);
		} finally {
			GC.KeepAlive(assets);
		}
		if (_app == 0) throw new InvalidOperationException(
			"OpenXR initialization failed: quest_create returned a null handle. " +
			"Check the OpenTaikoVR log in Android logcat for the native error. " +
			"Verify the Quest host APK is running on a headset with an available OpenXR runtime.");
		ConfigureDisplay(activity);
	}

	private void ConfigureDisplay(Activity activity) {
		const string key = "refreshHz";
		var prefs = activity.GetSharedPreferences("display", global::Android.Content.FileCreationMode.Private)!;
		var rates = new float[quest_refresh_rates(_app, 0, null)];
		if (rates.Length > 0 && quest_refresh_rates(_app, rates.Length, rates) != rates.Length)
			rates = [];
		float preferred = prefs.GetFloat(key, 0);
		if (preferred > 0 && Array.IndexOf(rates, preferred) >= 0)
			quest_set_refresh_rate(_app, preferred);

		CConfigOptionBuilder.QuestRefreshRate = () => CConfigOptionBuilder.RefreshRateChoice(rates, preferred, hz => {
			if (_app == 0 || quest_set_refresh_rate(_app, hz) == 0) return false;
			preferred = hz;
			prefs.Edit()!.PutFloat(key, hz)!.Apply();
			return true;
		});
	}

	public bool Present(int texture, float aspect, CInputKeyboard_Android keyboard) {
		var play = global::OpenTaiko.OpenTaiko.stageGameScreen;
		if (play != null) play.actBalloon.ExternalDisplay = true;
		bool playing = play != null && global::OpenTaiko.OpenTaiko.rCurrentStage == play;
		var config = global::OpenTaiko.OpenTaiko.ConfigIni;
		int view = !playing || config.ArcadeMode ? 0 : config.HorizontalTrack ? 2 : config.HitAhead ? 3 : 1;
		int count = view != 0 && global::OpenTaiko.OpenTaiko.TJA is { } chart ? LaneNote.Capture(chart, notes) : 0;
		// Opt in to picking and held vertical input separately, per frame.
		int menu = !playing || play!.bPAUSE ? 1 : 0;
		if (!playing && LuaInputFunc.PointerEnabled) menu |= 2;
		if (!playing && LuaInputFunc.SongScrollEnabled) menu |= 4;
		LuaInputFunc.SongScrollEnabled = false;
		long pulses = quest_frame(_app, texture, aspect,
			playing ? play!.CChartScore[0].nScore : -1,
			playing ? play!.actCombo.nCurrentCombo[0] : 0,
			menu, view, notes, count,
			playing ? play!.nHitCount_ExclAuto.Perfect : 0,
			playing ? play!.nHitCount_ExclAuto.Great : 0,
			playing ? play!.nHitCount_ExclAuto.Miss : 0,
			playing && !play!.bPAUSE && play.chipCurrentProcessingRollChip[0].Count > 0
				? LaneNote.BalloonRemaining(play.chipCurrentProcessingRollChip[0], play.GetChartTimeNow(0)) : 0);
		if (pulses < 0) return false;
		// High word carries a single trigger edge, low word holds four USB keys.
		LuaInputFunc.PointerEnabled = false;
		LuaInputFunc.PointerClick = (int)(pulses >> 32);
		pulses &= uint.MaxValue;
		// Drum contacts can keep arriving after the final note. Only A/B advance results.
		bool results = global::OpenTaiko.OpenTaiko.rCurrentStage == global::OpenTaiko.OpenTaiko.stageResults;
		// Both drumsticks and two menu actions can all land in one frame.
		for (; pulses != 0; pulses >>= 8) {
			long usage = pulses & 0xff;
			if (usage != 0 && (!results || usage is 40 or 41)) keyboard.TouchKeyDown(usage);
		}
		return true;
	}

	public void Dispose() {
		CConfigOptionBuilder.QuestRefreshRate = null;
		if (_app != 0) quest_destroy(_app);
		_app = 0;
	}
}
