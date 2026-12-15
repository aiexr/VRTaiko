using System.Runtime.InteropServices;
using Android.App;
using Android.Runtime;

namespace OpenTaiko.Android;

/// <summary>Render-thread bridge to the OpenXR context sharing the game's GLES texture.</summary>
internal sealed class QuestHost : IDisposable {
	private nint _app;

	[DllImport("taikoxr")]
	private static extern nint quest_create(nint environment, nint activity, nint assets);
	[DllImport("taikoxr")]
	private static extern long quest_frame(nint app, int texture, float aspect);
	[DllImport("taikoxr")]
	private static extern void quest_destroy(nint app);

	public QuestHost(Activity activity) {
		var assets = activity.Assets!;
		_app = quest_create(JNIEnv.Handle, activity.Handle, assets.Handle);
		GC.KeepAlive(assets);
		if (_app == 0) throw new InvalidOperationException("OpenXR initialization failed. See OpenTaikoVR log.");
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
