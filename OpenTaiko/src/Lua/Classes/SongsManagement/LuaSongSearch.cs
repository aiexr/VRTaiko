using System.Text;

namespace OpenTaiko;

internal sealed class LuaSongSearch {
	private static readonly string[] Courses = ["Easy Kantan", "Normal Futsuu", "Hard Muzukashii", "Extreme Oni", "Extra Ura"];
	private readonly Dictionary<LuaSongNode, int> matches = new();
	private readonly Task<List<Entry>> index;
	public bool Ready => index.IsCompleted;

	// Snapshot metadata on the game thread. Expanding Japanese readings can take
	// several frames on large packs, so only the worker touches the dictionary.
	internal LuaSongSearch(IEnumerable<LuaSongNode> songs) {
		var entries = new List<Entry>();
		foreach (var song in songs) {
			for (int i = 0; i < song.VariantCount; ++i) {
				var source = song.Variant(i);
				if (source.InternalNode is not { } node) continue;
				var fields = node.ldTitle.Strings.Values.Concat(node.ldSubtitle.Strings.Values)
					.Append(source.SongTitle).Append(node.score.FirstOrDefault(s => s != null)?.ChartInfo.ArtistName)
					.Append(source.ChartName).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToArray();
				int mask = 0;
				for (int d = 0; d < Courses.Length; ++d)
					if (source.GetChart(d) != null) mask |= 1 << d;
				entries.Add(new Entry(song, source, fields, mask, !string.IsNullOrEmpty(source.ChartName)));
			}
		}
		index = Task.Run(() => {
			foreach (var entry in entries) entry.BuildText();
			return entries;
		});
	}

	private sealed class Entry(LuaSongNode song, LuaSongNode source, string?[] fields, int mask, bool named) {
		public readonly LuaSongNode Song = song, Source = source;
		private string text = "";

		public void BuildText() {
			var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (var field in fields) {
				if (string.IsNullOrEmpty(field)) continue;
				var value = field.Normalize(NormalizationForm.FormKC);
				words.Add(value);
				words.UnionWith(Romaji.Aliases(value));
			}
			text = string.Join(' ', words);
		}

		public int MatchingCourses(string[] terms) {
			int remaining = mask;
			foreach (var term in terms) {
				if (text.Contains(term, StringComparison.OrdinalIgnoreCase)) continue;
				if (named) return 0;
				for (int d = 0; d < Courses.Length; ++d)
					if ((remaining & (1 << d)) != 0 && !Courses[d].Contains(term, StringComparison.OrdinalIgnoreCase))
						remaining &= ~(1 << d);
				if (remaining == 0) break;
			}
			return remaining;
		}
	}

	// Filter before grouping. Each word must match the same playable chart.
	public List<LuaSongNode> Find(string query) {
		var terms = query.Normalize(NormalizationForm.FormKC).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
		var result = new List<LuaSongNode>();
		matches.Clear();
		foreach (var entry in index.GetAwaiter().GetResult()) {
			int mask = entry.MatchingCourses(terms);
			if (mask == 0) continue;
			matches[entry.Source] = mask;
			if (result.Count == 0 || result[^1] != entry.Song) result.Add(entry.Song);
		}
		return result;
	}

	public void Remove(LuaSongNode song) => index.GetAwaiter().GetResult().RemoveAll(entry => entry.Song == song);

	public bool Matches(LuaSongNode source, int difficulty) =>
		(matches.GetValueOrDefault(source) & (1 << difficulty)) != 0;
}
