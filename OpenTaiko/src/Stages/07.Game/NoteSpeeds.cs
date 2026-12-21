using Newtonsoft.Json;

namespace OpenTaiko;

// Percentages apply to the lane only. Keep map overrides out of Config.ini
// so playing one chart cannot change the next chart or the music clock.
internal sealed class NoteSpeeds(string path) {
	private Dictionary<string, int> values = Load(path);

	private static Dictionary<string, int> Load(string path) {
		try {
			if (File.Exists(path))
				return JsonConvert.DeserializeObject<Dictionary<string, int>>(File.ReadAllText(path)) ?? new();
		} catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) {
			System.Diagnostics.Trace.TraceWarning("Could not read note speeds.");
		}
		return new();
	}

	public int Get(string chart, int fallback) {
		int percent = values.GetValueOrDefault(chart, values.GetValueOrDefault("*", fallback));
		return Math.Clamp(percent, 50, 250);
	}

	public bool Save(string chart, int percent, bool all) {
		var next = all ? new Dictionary<string, int>() : new(values);
		next[all ? "*" : chart] = Math.Clamp(percent, 50, 250);
		try {
			File.WriteAllText(path + ".tmp", JsonConvert.SerializeObject(next));
			File.Move(path + ".tmp", path, true);
		} catch (Exception e) when (e is IOException or UnauthorizedAccessException) {
			return false;
		}
		values = next;
		return true;
	}
}
