using System;
using System.Diagnostics;
using System.IO;

namespace OpenTaiko.Android;

// Android can replace the app without running the game's shutdown code.
// Keep Config.ini as the only source of truth for the cabinet's menu options.
internal sealed class QuestSettings(CConfigIni config, string path) {
	private static (bool, bool, bool, int, int, int, int) Options(CConfigIni c) =>
		(c.ArcadeMode, c.HorizontalTrack, c.HitAhead, c.MasterLevel,
		 c.SoundEffectLevel, c.SongPlaybackLevel, c.nGlobalOffsetMs);

	private (bool, bool, bool, int, int, int, int) _last = Options(config);

	public void SaveChanges() {
		var options = Options(config);
		if (options == _last) return;
		// Avoid retrying on every frame if storage fills up. The next menu change
		// and normal game shutdown both write the full configuration again.
		_last = options;
		try {
			config.SaveAtomically(path);
		} catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
			Trace.TraceError($"Could not save Quest settings: {e.Message}");
		}
	}
}
