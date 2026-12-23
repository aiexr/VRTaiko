using System.IO.Compression;
using System.Text;

namespace OpenTaiko;

// Search aliases only. Keep the imported titles and their original spelling intact.
// Adapted from USP VR's Romaji.java (MIT, Quest/USC-LICENSE.md).
internal static class Romaji {
	private static readonly Lazy<Dictionary<char, string>> Readings = new(LoadReadings);
	private static readonly Dictionary<string, string> Sounds = Syllables();

	// UniDic rows are sorted by initial kanji, then longest match first.
	// Keep a single string per initial rather than a managed object per word.
	private static Dictionary<char, string> LoadReadings() {
		using var data = typeof(Romaji).Assembly.GetManifestResourceStream("OpenTaiko.readings.tsv.gz")!;
		using var reader = new StreamReader(new GZipStream(data, CompressionMode.Decompress));
		var words = new Dictionary<char, string>();
		var bucket = new StringBuilder();
		while (reader.ReadLine() is { } line) {
			if (bucket.Length > 0 && bucket[0] != line[0]) {
				words.Add(bucket[0], bucket.ToString());
				bucket.Clear();
			}
			bucket.Append(line).Append('\n');
		}
		if (bucket.Length > 0) words.Add(bucket[0], bucket.ToString());
		return words;
	}

	private static Dictionary<string, string> Syllables() {
		var sounds = new Dictionary<string, string>();
		string[] rows = [
			"アイウエオ a i u e o", "ァィゥェォ a i u e o", "カキクケコ ka ki ku ke ko",
			"ガギグゲゴ ga gi gu ge go", "サシスセソ sa shi su se so", "ザジズゼゾ za ji zu ze zo",
			"タチツテト ta chi tsu te to", "ダヂヅデド da ji zu de do", "ナニヌネノ na ni nu ne no",
			"ハヒフヘホ ha hi fu he ho", "バビブベボ ba bi bu be bo", "パピプペポ pa pi pu pe po",
			"マミムメモ ma mi mu me mo", "ヤユヨャュョ ya yu yo ya yu yo", "ラリルレロ ra ri ru re ro",
			"ワヰヱヲンヴヵヶヮ wa i e wo n vu ka ke wa"
		];
		foreach (var row in rows) {
			var parts = row.Split(' ');
			for (int i = 0; i < parts[0].Length; ++i) sounds.Add(parts[0][i].ToString(), parts[i + 1]);
		}
		foreach (var pair in "キky ギgy シsh ジj チch ヂj ニny ヒhy ビby ピpy ミmy リry".Split(' '))
			for (int i = 0; i < 4; ++i) sounds.Add(pair[0].ToString() + "ャュョェ"[i], pair[1..] + "auoe"[i]);
		foreach (var pair in ("ファfa フィfi フェfe フォfo フュfyu ティti ディdi トゥtu ドゥdu " +
			"ウィwi ウェwe ウォwo ヴァva ヴィvi ヴェve ヴォvo ヴュvyu ツァtsa ツェtse ツォtso イェye").Split(' '))
			sounds.Add(pair[..2], pair[2..]);
		return sounds;
	}

	private static string Latin(string kana) {
		var text = new StringBuilder();
		bool doubleNext = false;
		for (int i = 0; i < kana.Length; ++i) {
			char c = kana[i];
			if (c == 'ッ') { doubleNext = true; continue; }
			if (c == 'ー' && text.Length > 0 && "aeiou".Contains(text[^1])) {
				text.Append(text[^1]);
				continue;
			}
			string? sound;
			if (i + 1 < kana.Length && Sounds.TryGetValue(kana.Substring(i, 2), out sound)) ++i;
			else Sounds.TryGetValue(c.ToString(), out sound);
			if (sound != null) {
				if (doubleNext) text.Append(sound.StartsWith("ch", StringComparison.Ordinal) ? 't' : sound[0]);
				text.Append(sound);
			} else if (char.IsAsciiLetterOrDigit(c)) text.Append(c);
			doubleNext = false;
		}
		return text.ToString();
	}

	internal static IEnumerable<string> Aliases(string text) {
		if (text.All(char.IsAscii)) yield break;
		var readings = new List<StringBuilder> { new() };
		for (int i = 0; i < text.Length; ++i) {
			char c = text[i];
			string kana = (c is >= 'ぁ' and <= 'ゖ' ? (char)(c + 96) : c).ToString();
			string? other = c switch { 'は' => "ワ", 'を' => "オ", _ => null };
			if (c is >= '一' and <= '鿿' && Readings.Value.TryGetValue(c, out var bucket)) {
				for (int pos = 0, end; pos < bucket.Length; pos = end + 1) {
					end = bucket.IndexOf('\n', pos);
					int tab = bucket.IndexOf('\t', pos);
					if (!text.AsSpan(i).StartsWith(bucket.AsSpan(pos, tab - pos))) continue;
					int split = bucket.IndexOf('\t', tab + 1, end - tab - 1);
					kana = bucket[(tab + 1)..(split < 0 ? end : split)];
					if (split >= 0) other = bucket[(split + 1)..end];
					i += tab - pos - 1;
					break;
				}
			}
			// Limit alternate pronunciations instead of multiplying them at each kanji.
			var extra = other != null && readings.Count < 6 ? new StringBuilder().Append(readings[0]).Append(other) : null;
			foreach (var reading in readings) reading.Append(kana);
			if (extra != null) readings.Add(extra);
		}
		foreach (var reading in readings) {
			string word = Latin(reading.ToString());
			yield return word;
			yield return word.Replace("ou", "o").Replace("oo", "o").Replace("uu", "u")
				.Replace("aa", "a").Replace("ee", "e").Replace("ii", "i");
		}
	}
}
