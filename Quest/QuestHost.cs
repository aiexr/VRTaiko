using System.Runtime.InteropServices;
using Android.App;
using Android.Runtime;

namespace OpenTaiko.Android;

/// <summary>Render-thread bridge to the OpenXR context sharing the game's GLES texture.</summary>
internal sealed class QuestHost : IDisposable {
	private nint _app;

	[DllImport("taikoxr")]
	private static extern nint quest_create(nint environment, nint activity, nint assets,
		[MarshalAs(UnmanagedType.LPUTF8Str)] string? filesDir);
	[DllImport("taikoxr")]
	private static extern long quest_frame(nint app, int texture, float aspect);
	[DllImport("taikoxr")]
	private static extern InstallCommand quest_install_frame(nint app, InstallPhase phase, int percent);
	[DllImport("taikoxr")]
	private static extern void quest_destroy(nint app);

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
	}

	public bool Present(int texture, float aspect, CInputKeyboard_Android keyboard) {
		long pulses = quest_frame(_app, texture, aspect);
		if (pulses < 0) return false;
		// Both drumsticks and two menu actions can all land in one frame.
		for (; pulses != 0; pulses >>= 8) {
			long usage = pulses & 0xff;
			if (usage != 0) keyboard.TouchKeyDown(usage);
		}
		return true;
	}

	public void Dispose() {
		if (_app != 0) quest_destroy(_app);
		_app = 0;
	}
}
