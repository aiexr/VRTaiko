using System.Text;

namespace OpenTaiko;

internal sealed class LuaSongSearch {
	private static readonly string[] Courses = ["Easy Kantan", "Normal Futsuu", "Hard Muzukashii", "Extreme Oni", "Extra Ura"];
	private readonly Dictionary<LuaSongNode, int> matches = new();
	private readonly List<Entry> entries = new();
	private readonly Task index;
	private int course = -1, level = -1, order;
	internal sealed record ChartRow(LuaSongNode Song, LuaSongNode Source, int Course, LuaSongChart Chart);
	private readonly List<ChartRow> sorted = new();
	public bool Ready => index.IsCompleted;

	// Snapshot metadata on the game thread. Expanding Japanese readings can take
	// several frames on large packs, so only the worker touches the dictionary.
	internal LuaSongSearch(IEnumerable<LuaSongNode> songs) {
		foreach (var song in songs) {
			for (int i = 0; i < song.VariantCount; ++i) {
				var source = song.Variant(i);
				if (source.InternalNode is not { } node) continue;
				var fields = node.ldTitle.Strings.Values.Concat(node.ldSubtitle.Strings.Values)
					.Append(source.SongTitle).Append(node.score.FirstOrDefault(s => s != null)?.ChartInfo.ArtistName)
					.Append(source.ChartName).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToArray();
				var charts = new List<ChartRow>();
				for (int d = 0; d < Courses.Length; ++d)
					if (source.GetChart(d) is { } chart) charts.Add(new(song, source, d, chart));
				if (charts.Count > 0) entries.Add(new Entry(charts, fields, !string.IsNullOrEmpty(source.ChartName)));
			}
		}
		// Level-only browsing can start immediately, even if a favorite is
		// removed while the worker is still preparing the text index.
		var snapshot = entries.ToArray();
		index = Task.Run(() => {
			foreach (var entry in snapshot) entry.BuildText();
		});
	}

	private sealed class Entry(List<ChartRow> charts, string?[] fields, bool named) {
		public readonly List<ChartRow> Rows = charts;
		private readonly int mask = charts.Aggregate(0, (bits, row) => bits | (1 << row.Course));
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

	// A filter applies to individual charts, including versions grouped under one cover.
	private IEnumerable<ChartRow> Charts(string query, int difficulty) {
		var terms = query.Normalize(NormalizationForm.FormKC).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
		if (terms.Length > 0) index.GetAwaiter().GetResult();
		foreach (var entry in entries) {
			int mask = entry.MatchingCourses(terms);
			if (difficulty >= 0) mask &= 1 << difficulty;
			if (mask == 0) continue;
			foreach (var row in entry.Rows)
				if ((mask & (1 << row.Course)) != 0) yield return row;
		}
	}

	public List<int> Levels(string query, int difficulty) =>
		Charts(query, difficulty).Select(c => c.Chart.Level).Where(n => n >= 0).Distinct().Order().ToList();

	public void SetFilter(int difficulty, int rating, int direction) {
		course = difficulty;
		level = rating;
		order = Math.Sign(direction);
	}

	public ChartRow? ChartAt(int index) => index >= 0 && index < sorted.Count ? sorted[index] : null;
	public int FirstAtLevel(int rating) => sorted.FindIndex(c => c.Chart.Level == rating);

	// Library order groups matching courses. Level order needs a row for each
	// chart so the same song can occur at two different points in the list.
	public List<LuaSongNode> Find(string query) {
		var result = new List<LuaSongNode>();
		matches.Clear();
		sorted.Clear();
		foreach (var row in Charts(query, course)) {
			if (level >= 0 && row.Chart.Level != level) continue;
			matches[row.Source] = matches.GetValueOrDefault(row.Source) | (1 << row.Course);
			if (order != 0) sorted.Add(row);
			else if (result.Count == 0 || result[^1] != row.Song) result.Add(row.Song);
		}
		if (order == 0) return result;
		sorted.Sort((a, b) => {
			int cmp = (a.Chart.Level < 0).CompareTo(b.Chart.Level < 0);
			if (cmp == 0) cmp = order * a.Chart.LevelDecimal.CompareTo(b.Chart.LevelDecimal);
			if (cmp == 0) cmp = StringComparer.OrdinalIgnoreCase.Compare(a.Song.SongTitle, b.Song.SongTitle);
			if (cmp == 0) cmp = a.Course.CompareTo(b.Course);
			if (cmp == 0) cmp = StringComparer.OrdinalIgnoreCase.Compare(a.Source.ChartName, b.Source.ChartName);
			return cmp;
		});
		return sorted.Select(row => row.Song).ToList();
	}

	public void Remove(LuaSongNode song) => entries.RemoveAll(entry => entry.Rows[0].Song == song);

	public bool Matches(LuaSongNode source, int difficulty) =>
		(matches.GetValueOrDefault(source) & (1 << difficulty)) != 0;
}
