using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Threading;

namespace OpenTaiko.Android;

internal static class QuestAssets {
	internal const string JournalName = ".quest-extracting";
	private const string SaveTemplate = "__init__/Saves.db3";

	// Only replace known factory assets. Preserve player edits across upgrades.
	private static bool IsStockAsset(string rel, string path) {
		string[]? hashes = rel switch {
			"System/Matsuri/Modules/Lib/songsearch.lua" => ["656444B8EEF3BA9D41EA81F5116CB8B8EA0C7BB6C3F29FB1C47096CA50DADCE2"],
			"System/Matsuri/Modules/Stages/songs/Script.lua" => [
				"0F11501C4C2DA11C9CBBAED9E40B7F624E344F7F0D3F2C7B6BAC933CA96DCF07",
				"14FAE9C2D9992EF4AF0B1BD7BEC8DAB1FAF2D3F452AF32B6A5EC16AF8698999F",
				"29A26F980AE701A068AB4FEDC95A5C354B55AEF0AE1C1104FD42496998D56094",
				"3216BA54B63C105BCC6B917431ED713FCE0A36D5CE6B77C07E33A80A36D29979",
				"E5E81389F44C239B1551BE1A370836914D026D1EC84CD77987783A5997F339B6"],
			"System/Matsuri/SkinConfig.ini" => ["A3C8F0B1ABDA9367B127AA86632E918D8F3780417F833A53DEA43886C88EF32A"],
			"System/Matsuri/Modules/Stages/_title/Script.lua" => ["1D3E0E3B19EDBA1A1177B265C5AC35B781B1D6524BE3A2CCDD700919F7400A38"],
			"System/Matsuri/Modules/ROActivities/config_ui/Script.lua" => [
				"D8A6F565FA37063B77A9952D73962CE9C3AFD190CC4A074C57E7E911B83AC697",
				"EC53FAC3F860E057468D7A574A91C07FE7D6E71576F64C15245ECA420D7366E0"],
			_ => null
		};
		if (hashes == null) return false;
		using var input = File.OpenRead(path);
		return Array.IndexOf(hashes, Convert.ToHexString(SHA256.HashData(input))) >= 0;
	}

	// A single writer extracts the index in order. Record the path before creating a
	// file: a process kill bypasses catch/finally, and renaming on Android's external
	// storage is unreliable. Keep the journal outside the trees enumerated by the game.
	public static void Extract(string root, string[] index, Func<string, Stream> open, Action<int, int>? progress = null, CancellationToken stop = default) {
		progress?.Invoke(0, index.Length);
		string journal = Path.Combine(root, JournalName);
		string? interrupted = null;
		if (File.Exists(journal)) {
			using var reader = File.OpenText(journal);
			interrupted = reader.ReadLine();
			if (interrupted != null && Array.IndexOf(index, interrupted) < 0)
				throw new InvalidDataException($"Interrupted asset {interrupted} is missing from this APK. Restore the matching package to finish extraction.");
		}
		byte[] buffer = new byte[256 * 1024];
		using (var writer = new StreamWriter(File.OpenWrite(journal))) {
			// Finish the interrupted file before another new file can replace its record.
			if (interrupted != null) Install(interrupted, writer, resume: true);
			for (int i = 0; i < index.Length; i++) {
				if (index[i] != interrupted) Install(index[i], writer, resume: false);
				if (i + 1 < index.Length) progress?.Invoke(i + 1, index.Length);
			}
		}
		File.Delete(journal);
		progress?.Invoke(index.Length, index.Length);

		void Install(string rel, StreamWriter writer, bool resume) {
			stop.ThrowIfCancellationRequested();
			ValidatePath(rel);
			if (rel.StartsWith("Songs/", StringComparison.OrdinalIgnoreCase) ||
				rel.Equals("Saves.db3", StringComparison.OrdinalIgnoreCase)) return;
			const string init = "__init__/";
			string dst = Path.Combine(root, rel.StartsWith(init, StringComparison.Ordinal) ? ".init/" + rel[init.Length..] : rel);
			bool exists = File.Exists(dst);
			bool upgrade = exists && IsStockAsset(rel, dst);
			// A shorter script, even an exact prefix, can be a deliberate edit. Without
			// a pending write, repair only empty files that cannot serve as boot data.
			if (exists && !resume && !upgrade && ((rel != SaveTemplate && CoreSkinName(rel, out _).IsEmpty) || new FileInfo(dst).Length != 0)) return;
			try {
				using var source = open(rel);
				if (exists && resume && !upgrade && !MatchesPrefix(dst, source, buffer, stop))
					throw new InvalidDataException($"Interrupted asset {rel} differs from this APK. Back up the file and move it out of the game folder, then reopen VRTaiko to extract a fresh copy.");
				int count = source.Read(buffer, 0, buffer.Length);
				if (!exists) Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
				if (!resume) {
					writer.BaseStream.Position = 0;
					writer.WriteLine(rel);
					writer.Flush();
				}
				if (!exists || count != 0) {
					using var output = new FileStream(dst, upgrade ? FileMode.Create : exists ? FileMode.Append : FileMode.CreateNew, FileAccess.Write);
					output.Write(buffer, 0, count);
					Copy(source, output, buffer, stop);
				}
				// Only an unfinished output may authorize appending on the next launch.
				writer.BaseStream.SetLength(0);
			} catch (IOException ex) {
				throw new IOException($"Cannot extract {rel}. Check free space and the packaged game data.", ex);
			}
		}
	}

	private static void ValidatePath(string rel) {
		if (Path.IsPathRooted(rel) || rel.Contains('\\') || rel.Contains('\0') || rel.Contains('\r') || rel.Contains('\n'))
			throw new InvalidDataException($"Invalid packaged asset path: {rel}");
		foreach (var segment in rel.AsSpan().Split('/')) {
			if (rel.AsSpan(segment) is "" or "." or "..")
				throw new InvalidDataException($"Invalid packaged asset path: {rel}");
		}
	}

	private static void Copy(Stream source, Stream output, byte[] buffer, CancellationToken stop) {
		while (true) {
			stop.ThrowIfCancellationRequested();
			int count = source.Read(buffer, 0, buffer.Length);
			if (count == 0) return;
			output.Write(buffer, 0, count);
		}
	}

	// APK streams aren't seekable. Stage the archive and each new song outside
	// Songs so retries never mistake a partial output for a player's existing file.
	public static void InstallSongs(string root, Stream source, Action<int, int> progress, CancellationToken stop) {
		string archive = Path.Combine(root, ".quest-bundle.tmp");
		string staged = Path.Combine(root, ".quest-song.tmp");
		byte[] buffer = new byte[256 * 1024];
		try {
			using (var output = File.Create(archive)) Copy(source, output, buffer, stop);
			using var zip = ZipFile.OpenRead(archive);
			int done = 0;
			foreach (var entry in zip.Entries) {
				stop.ThrowIfCancellationRequested();
				if (entry.Name.Length != 0) {
					ValidatePath(entry.FullName);
					string dst = Path.Combine(root, "Songs", entry.FullName);
					if (!File.Exists(dst)) {
						Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
						using (var song = entry.Open())
						using (var output = File.Create(staged)) {
							Copy(song, output, buffer, stop);
							if (output.Length != entry.Length) throw new InvalidDataException($"Incomplete song: {entry.FullName}");
						}
						File.Move(staged, dst, overwrite: false);
					}
				}
				progress(++done, zip.Entries.Count);
			}
		} finally {
			File.Delete(staged);
			File.Delete(archive);
		}
	}

	internal const string SkinConfig = "SkinConfig.ini";
	internal const string BootScript = "Modules/Stages/_boot/Script.lua";
	internal const string TitleScript = "Modules/Stages/_title/Script.lua";

	[Flags]
	internal enum SkinFiles { None = 0, Config = 1, Boot = 2, Title = 4 }

	// Only direct children of System are game skins. Never resolve a path from
	// the index until its skin name is known to be a single safe component.
	internal static ReadOnlySpan<char> CoreSkinName(ReadOnlySpan<char> path, out SkinFiles file) {
		file = SkinFiles.None;
		const string prefix = "System/";
		if (!path.StartsWith(prefix, StringComparison.Ordinal)) return default;
		path = path[prefix.Length..];
		int slash = path.IndexOf('/');
		if (slash <= 0) return default;
		file = path[(slash + 1)..] switch {
			SkinConfig => SkinFiles.Config,
			BootScript => SkinFiles.Boot,
			TitleScript => SkinFiles.Title,
			_ => SkinFiles.None
		};
		if (file == SkinFiles.None) return default;
		var name = path[..slash];
		if (name is "." or ".." || name.Contains('\\') || Path.IsPathRooted(name))
			throw new InvalidDataException($"Invalid packaged skin name: {name}");
		return name;
	}

	// A journal identifies the file, not the APK version. Only a byte-for-byte
	// match leaves the new APK stream positioned for a safe append.
	private static bool MatchesPrefix(string path, Stream source, byte[] buffer, CancellationToken stop) {
		using var local = File.OpenRead(path);
		int half = buffer.Length / 2;
		int count;
		while ((count = local.Read(buffer, 0, half)) > 0) {
			stop.ThrowIfCancellationRequested();
			var packaged = buffer.AsSpan(half, count);
			if (source.ReadAtLeast(packaged, count, throwOnEndOfStream: false) != count ||
				!packaged.SequenceEqual(buffer.AsSpan(0, count))) return false;
		}
		return true;
	}
}
