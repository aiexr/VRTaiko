namespace OpenTaiko;

internal class RecentlyPlayedSongs {
	public void tRecentlyPlayedSongs() {
		if (!File.Exists("RecentlyPlayedSongs.json"))
			tSaveFile();

		tLoadFile();
	}

	#region [Auxiliary methods]

	public void tAddChart(string chartID) {
		if (string.IsNullOrEmpty(chartID)) return;
		Record(data.recentlyplayedsongs[0], chartID, OpenTaiko.ConfigIni.nRecentlyPlayedMax);
		tSaveFile();
	}

	internal static void Record(Queue<string> history, string id, int limit) {
		// Replaying a song moves it to the newest end of the saved queue.
		for (int i = history.Count; i > 0; i--) {
			var previous = history.Dequeue();
			if (previous != id) history.Enqueue(previous);
		}
		history.Enqueue(id);
		while (history.Count > Math.Max(0, limit)) history.Dequeue();
	}

	#endregion

	public class Data {
		public Queue<string>[] recentlyplayedsongs = new Queue<string>[2] { new Queue<string>(), new Queue<string>() };
	}

	public Data data = new Data();

	#region [private]

	private void tSaveFile() {
		ConfigManager.SaveConfig(data, "RecentlyPlayedSongs.json");
	}

	private void tLoadFile() {
		try {
			data = ConfigManager.GetConfig<Data>(@"RecentlyPlayedSongs.json");
		} catch {
			data = new Data();
		}
	}

	#endregion
}
