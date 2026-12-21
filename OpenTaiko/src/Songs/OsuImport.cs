using System.IO.Compression;
using System.Security.Cryptography;
using System.Diagnostics;

namespace OpenTaiko;

// Native chart playback reads the .osu file. Imports copy only maps and their
// referenced audio into a new folder. Never extract an archive path verbatim.
internal static class OsuImport {
	internal record Source(string Name, Func<Stream> Open);
	internal const int MaxChart = 8 * 1024 * 1024;
	private const int MaxSet = 256 * 1024 * 1024;
	private static readonly string[] Audio = { ".mp3", ".ogg", ".wav", ".flac", ".m4a", ".opus" };

	internal static bool IsAudio(string name) =>
		IsLeaf(name) && Audio.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase);

	private static bool IsLeaf(string name) => !string.IsNullOrWhiteSpace(name) && name is not ("." or "..")
		&& name.IndexOfAny(new[] { '/', '\\', ':', '\0' }) < 0 && !name.Any(char.IsControl);

	internal static string? FindAudio(string folder, string name) {
		if (!IsAudio(name)) return null;
		// Return the actual spelling even when scanning on a case-insensitive PC.
		string? match = null;
		foreach (string path in Directory.EnumerateFiles(folder)) {
			string file = Path.GetFileName(path);
			if (!name.Equals(file, StringComparison.OrdinalIgnoreCase) || new FileInfo(path) is not { Length: > 0, LinkTarget: null }) continue;
			if (file == name) return file;
			match ??= file;
		}
		return match;
	}

	// A non-seekable Android content stream must be bounded before opening the zip.
	private static void Copy(Source item, string target, int limit, CancellationToken stop) {
		using var input = item.Open();
		Copy(input, target, limit, stop);
	}

	private static void Copy(Stream input, string target, int limit, CancellationToken stop) {
		using var output = new FileStream(target, FileMode.CreateNew, FileAccess.Write);
		byte[] buffer = new byte[65536];
		int count;
		while ((count = input.Read(buffer)) > 0) {
			stop.ThrowIfCancellationRequested();
			if ((limit -= count) < 0) throw new InvalidDataException("Beatmap exceeds the import size limit.");
			output.Write(buffer, 0, count);
		}
		if (output.Length == 0) throw new InvalidDataException("Empty beatmap file.");
	}

	private static int ImportArchive(string songs, Source archive, CancellationToken stop) {
		using var input = archive.Open();
		string? temp = null;
		try {
			// Direct file drops are seekable. Avoid copying the music on every rescan.
			if (!input.CanSeek) {
				temp = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
				Copy(input, temp, MaxSet, stop);
			} else if (input.Length > MaxSet) throw new InvalidDataException("Beatmap archive is too large.");
			using var zip = temp == null ? new ZipArchive(input, ZipArchiveMode.Read, true) : ZipFile.OpenRead(temp);
			if (zip.Entries.Count > 4096 || zip.Entries.Sum(e => e.Length) > MaxSet)
				throw new InvalidDataException("Beatmap archive is too large.");
			// Some exporters wrap the set in a directory. Group by directory, then
			// pass only leaf names, even for a zip that contains unrelated files.
			int added = 0;
			foreach (var group in zip.Entries.Where(e => e.Name.Length > 0)
				.GroupBy(e => Path.GetDirectoryName(e.FullName))) {
				if (group.Key?.Split('/', '\\').Any(s => s is ".." or ".") == true || Path.IsPathRooted(group.Key)) continue;
				added += ImportSet(songs, group.Select(e => new Source(e.Name, e.Open)), stop);
			}
			return added;
		} finally {
			if (temp != null) File.Delete(temp);
		}
	}

	internal static int ImportSet(string songs, IEnumerable<Source> entries, CancellationToken stop = default) {
		var files = entries.Where(f => IsLeaf(f.Name)).ToArray();
		var charts = files.Where(f => f.Name.EndsWith(".osu", StringComparison.OrdinalIgnoreCase)).ToArray();
		if (charts.Length == 0) return 0;
		if (charts.Length > 128) throw new InvalidDataException("Too many charts in one beatmap set.");
		Directory.CreateDirectory(songs);
		// A sibling directory keeps unfinished charts invisible to the song scanner.
		string stage = Path.Combine(Path.GetFullPath(songs), "..", ".osu-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(stage);
		try {
			int remaining = MaxSet;
			var audio = new HashSet<Source>();
			using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
			int count = 0;
			foreach (var chart in charts.OrderBy(c => c.Name, StringComparer.Ordinal)) {
				stop.ThrowIfCancellationRequested();
				string path = Path.Combine(stage, chart.Name);
				Copy(chart, path, Math.Min(remaining, MaxChart), stop);
				remaining -= (int)new FileInfo(path).Length;
				var map = new COsu(path, metadataOnly: true);
				var track = files.FirstOrDefault(f => f.Name.Equals(map.AudioFilename, StringComparison.OrdinalIgnoreCase));
				if (!map.Playable || track == null || !IsAudio(track.Name)) {
					File.Delete(path);
					continue;
				}
				digest.AppendData(SHA256.HashData(File.ReadAllBytes(path)));
				audio.Add(track);
				count++;
			}
			if (count == 0) return 0;
			string dest = Path.Combine(songs, "osu-" + Convert.ToHexString(digest.GetHashAndReset()));
			if (Directory.Exists(dest)) return 0;
			foreach (var track in audio) {
				string path = Path.Combine(stage, track.Name);
				Copy(track, path, remaining, stop);
				remaining -= (int)new FileInfo(path).Length;
			}
			stop.ThrowIfCancellationRequested();
			Directory.Move(stage, dest);
			return count;
		} finally {
			if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
		}
	}

	internal static int ImportFile(string songs, Source file, CancellationToken stop = default) {
		try {
			return ImportArchive(songs, file, stop);
		} catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or NotSupportedException) {
			Trace.TraceWarning($"Skipped osu! archive: {ex.Message}");
			return 0;
		}
	}

	internal static void ScanInbox(string songs) {
		if (!Directory.Exists(songs)) return;
		foreach (var path in Directory.EnumerateFiles(songs)) {
			if (!path.EndsWith(".osz", StringComparison.OrdinalIgnoreCase) || new FileInfo(path).LinkTarget != null) continue;
			ImportFile(songs, new Source(Path.GetFileName(path), () => File.OpenRead(path)));
		}
	}
}
