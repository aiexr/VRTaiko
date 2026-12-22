namespace OpenTaiko;

internal class Favorites {
	public void tFavorites() {
		if (!File.Exists("Favorite.json"))
			tSaveFile();

		tLoadFile();
	}

	#region [Auxiliary methods]

	public void tToggleFavorite(string chartID) => ToggleGroup([chartID]);

	internal void ToggleGroup(IEnumerable<string> ids) {
		var original = data.favorites[0];
		var updated = new HashSet<string>(original);
		if (updated.Overlaps(ids)) updated.ExceptWith(ids);
		else updated.Add(ids.First());
		data.favorites[0] = updated;
		try {
			tSaveFile();
		} catch {
			data.favorites[0] = original;
			throw;
		}
	}

	public bool tIsFavorite(string chartID) {
		return (data.favorites[0].Contains(chartID));
	}


	#endregion

	public class Data {
		public HashSet<string>[] favorites = new HashSet<string>[2] { new HashSet<string>(), new HashSet<string>() };
	}

	public Data data = new Data();

	#region [private]

	private void tSaveFile() {
		ConfigManager.SaveConfig(data, "Favorite.json.tmp");
		File.Move("Favorite.json.tmp", "Favorite.json", true);
	}

	private void tLoadFile() {
		data = ConfigManager.GetConfig<Data>(@"Favorite.json");
	}

	#endregion
}
