using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using KeraLua;
using SkinFiles = OpenTaiko.Android.QuestAssets.SkinFiles;

namespace OpenTaiko.Android;

// One GL thread per activity. Only the activity thread calls Resume and Join.
// OpenXR presents a shared texture, so no Android window callback is required.
internal sealed class QuestStartup(ThreadStart renderMain, Action resumeRendering) {
	private Thread? _thread;

	public void Resume() {
		if (_thread != null) {
			resumeRendering();
			return;
		}
		_thread = new Thread(renderMain) { Name = "OpenTaiko GL", IsBackground = false };
		_thread.Start();
	}

	public void Join(TimeSpan timeout) => _thread?.Join(timeout);

	// Never construct a game against a partially prepared data root.
	public static void PrepareData(string root, string stamp, Func<string> readIndex, Action<string> extract, CancellationToken stop = default) {
		stop.ThrowIfCancellationRequested();
		string marker = Path.Combine(root, ".assets_version");
		bool ready = false;
		string index;
		var packagedSkins = new Dictionary<string, SkinFiles>(StringComparer.Ordinal);
		try {
			// A matching stamp says nothing about deleted directories. Scan the same
			// index extraction uses, without splitting every asset path on warm starts.
			index = readIndex();
			var skins = packagedSkins.GetAlternateLookup<ReadOnlySpan<char>>();
			foreach (var line in index.AsSpan().EnumerateLines()) {
				var name = QuestAssets.CoreSkinName(line.Trim(), out var file);
				if (name.IsEmpty) continue;
				skins.TryGetValue(name, out var files);
				skins[name] = files | file;
			}
			ready = File.Exists(marker) && !File.Exists(Path.Combine(root, QuestAssets.JournalName)) &&
				File.ReadAllText(marker) == stamp && MissingData(root, packagedSkins) == null;
		} finally {
			// A syntax error is not repairable by overwriting an unjournaled edit.
			// Revoke even a matching stamp before propagating the diagnostic.
			if (!ready) File.Delete(marker);
		}
		if (!ready) {
			extract(index);
			if (MissingData(root, packagedSkins) is string missing)
				throw new InvalidDataException($"Missing {missing} after extraction. Rebuild OpenTaiko VR with the required game data and skin.");
		}
		stop.ThrowIfCancellationRequested();
		try {
			Directory.CreateDirectory(Path.Combine(root, "Songs"));
			if (!ready) File.WriteAllText(marker, stamp);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			File.Delete(marker);
			throw;
		}
	}

	private static string? MissingData(string root, Dictionary<string, SkinFiles> packagedSkins) {
		foreach (string name in new[] { "System", "Global", "Lang", "Databases" }) {
			if (!Directory.Exists(Path.Combine(root, name))) return name + "/";
		}
		// A live save can replace a missing template, but must not mask an empty
		// template left by an interrupted extraction.
		var template = new FileInfo(Path.Combine(root, ".init", "Saves.db3"));
		if (template.Exists ? template.Length == 0 : !File.Exists(Path.Combine(root, "Saves.db3")))
			return ".init/Saves.db3";

		// CSkin falls back when a skin is absent or incomplete. Check the APK's
		// skins independently of what survived on disk before allowing that choice.
		string system = Path.Combine(root, "System");
		bool foundSkin = false;
		foreach (var (name, files) in packagedSkins) {
			if (CheckSkin(Path.Combine(system, name), files) is string missing) return missing;
		}
		foreach (string skin in Directory.EnumerateDirectories(system)) {
			if (packagedSkins.ContainsKey(Path.GetFileName(skin))) continue;
			if (CheckSkin(skin, SkinFiles.None) is string missing) return missing;
		}
		return foundSkin ? null : $"a System skin with SkinConfig.ini version {CSkin.MinimumSkinVersion} or newer and nonempty _boot and _title stages";

		string? MissingStage(FileInfo stage) {
			if (!stage.Exists) return Path.GetRelativePath(root, stage.FullName);
			return stage.Length == 0 ? Path.GetRelativePath(root, stage.FullName) + " (empty)" : null;
		}

		string? CheckSkin(string skin, SkinFiles indexed) {
			var version = CSkin.ReadSkinVersion(skin);
			if (version == null) {
				if (indexed == SkinFiles.None) return null;
				return Path.GetRelativePath(root, Path.Combine(skin, QuestAssets.SkinConfig)) + $" with version {CSkin.MinimumSkinVersion} or newer";
			}
			// A local version edit affects selection, not what the APK must install.
			// For legacy skins require only the stages actually present in the index.
			if (version < CSkin.MinimumSkinVersion) {
				if (indexed.HasFlag(SkinFiles.Boot) && MissingStage(new FileInfo(Path.Combine(skin, QuestAssets.BootScript))) is string missing)
					return missing;
				return indexed.HasFlag(SkinFiles.Title) ? MissingStage(new FileInfo(Path.Combine(skin, QuestAssets.TitleScript))) : null;
			}
			var boot = new FileInfo(Path.Combine(skin, QuestAssets.BootScript));
			var title = new FileInfo(Path.Combine(skin, QuestAssets.TitleScript));
			if (indexed == SkinFiles.None && (!boot.Exists || !title.Exists)) return null;
			if ((MissingStage(boot) ?? MissingStage(title)) is string problem) return problem;
			using var compiler = new Lua(false);
			ValidateStage(compiler, root, boot.FullName);
			ValidateStage(compiler, root, title.FullName);
			foundSkin = true;
			return null;
		}
	}

	private static void ValidateStage(Lua compiler, string root, string path) {
		// Match CLuaScript's BOM-aware text decoding. Load only text chunks and
		// discard the compiled function without executing any skin code.
		string source = File.ReadAllText(path);
		if (string.IsNullOrWhiteSpace(source) ||
			compiler.LoadBuffer(Encoding.UTF8.GetBytes(source), "=Script.lua", "t") != LuaStatus.OK) {
			throw new InvalidDataException($"Invalid Lua in {Path.GetRelativePath(root, path)}. " +
				"Back up the script, then correct it or move it out of the game folder and reopen OpenTaiko VR to extract the packaged copy.");
		}
		compiler.Pop(1);
	}
}
