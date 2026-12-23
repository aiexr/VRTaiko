using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using OpenTaiko.Android;
using Xunit;

namespace OpenTaiko.Tests;

[Collection("tja")]
public sealed class QuestPackageTests : IClassFixture<OpenTaikoTests.TjaFixture> {
	private sealed class PackageFactAttribute : FactAttribute {
		public PackageFactAttribute(bool upgrade = false) {
			if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("QUEST_APK")))
				Skip = "Set QUEST_APK to the full-game APK to exercise the first-run installer.";
			if (upgrade && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("QUEST_PREVIOUS_APK")))
				Skip = "Set QUEST_PREVIOUS_APK to the previous game APK to check the skin upgrade.";
		}
	}

	[Fact]
	public void MenuChangesPersistWithoutShutdownAndFailedWriteKeepsLastSettings() {
		Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
		string root = Directory.CreateTempSubdirectory("quest-settings-").FullName;
		try {
			string path = Path.Combine(root, "Config.ini");
			var config = new CConfigIni();
			var menu = new QuestSettings(config, path);
			menu.SaveChanges();
			Assert.False(File.Exists(path));
			config.ArcadeMode = false;
			config.HorizontalTrack = true;
			config.HitAhead = true;
			config.MasterLevel = 32;
			config.SoundEffectLevel = 75;
			config.SongPlaybackLevel = 69;
			config.nGlobalOffsetMs = -41;
			menu.SaveChanges();
			var loaded = new CConfigIni(path);
			Assert.False(loaded.ArcadeMode);
			Assert.True(loaded.HorizontalTrack && loaded.HitAhead);
			Assert.Equal((32, 75, 69, -41), (loaded.MasterLevel, loaded.SoundEffectLevel, loaded.SongPlaybackLevel, loaded.nGlobalOffsetMs));
			Directory.CreateDirectory(path + ".tmp");
			config.MasterLevel = 27;
			menu.SaveChanges();
			Assert.Equal(32, new CConfigIni(path).MasterLevel);
		} finally {
			Directory.Delete(root, recursive: true);
		}
	}

	[PackageFact(upgrade: true)]
	public void UpgradeOnlyRefreshesUneditedFactoryMenus() {
		using var old = ZipFile.OpenRead(Environment.GetEnvironmentVariable("QUEST_PREVIOUS_APK")!);
		using var apk = ZipFile.OpenRead(Environment.GetEnvironmentVariable("QUEST_APK")!);
		string root = Directory.CreateTempSubdirectory("quest-update-").FullName;
		try {
			string[] playerFiles = ["Config.ini", "NoteSpeeds.json", "Favorite.json", "RecentlyPlayedSongs.json", "Saves.db3", "positions.tsv"];
			foreach (string file in playerFiles) File.WriteAllText(Path.Combine(root, file), "player data");
			using var indexReader = new StreamReader(apk.GetEntry("assets/assets_index.txt")!.Open());
			string index = indexReader.ReadToEnd();
			QuestAssets.Extract(root, index.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
				name => apk.GetEntry("assets/" + name)!.Open());
			foreach (string file in playerFiles) Assert.Equal("player data", File.ReadAllText(Path.Combine(root, file)));
			foreach (var module in new[] { "Stages/_title/Script.lua", "Stages/songs/Script.lua", "ROActivities/config_ui/Script.lua", "Lib/songsearch.lua" }) {
				var path = $"System/Matsuri/Modules/{module}";
				var file = Path.Combine(root, path);
				Directory.CreateDirectory(Path.GetDirectoryName(file)!);
				old.GetEntry("assets/" + path)!.ExtractToFile(file, overwrite: true);
				var original = File.ReadAllText(file);
				void Upgrade() => QuestAssets.Extract(root, [path], name => apk.GetEntry("assets/" + name)!.Open());
				Upgrade();
				using var reader = new StreamReader(apk.GetEntry("assets/" + path)!.Open());
				var current = reader.ReadToEnd();
				if (module is "Stages/songs/Script.lua" or "Lib/songsearch.lua") Assert.NotEqual(original, current);
				Assert.Equal(current, File.ReadAllText(file));
				File.WriteAllText(file, original + "\n-- customized");
				Upgrade();
				Assert.Equal(original + "\n-- customized", File.ReadAllText(file));
			}
		} finally {
			Directory.Delete(root, recursive: true);
		}
	}

	[PackageFact]
	public void InstallGameAndLoadStarterCharts() {
		using var apk = ZipFile.OpenRead(Environment.GetEnvironmentVariable("QUEST_APK")!);
		using var reader = new StreamReader(apk.GetEntry("assets/assets_index.txt")!.Open());
		var index = reader.ReadToEnd();
		Stream Open(string name) => apk.GetEntry("assets/" + name)!.Open();
		string root = Directory.CreateTempSubdirectory("quest-game-").FullName;
		try {
			QuestStartup.PrepareData(root, "apk", () => index, text => {
				QuestAssets.Extract(root, text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries), Open);
				using var songs = Open("songs.zip");
				QuestAssets.InstallSongs(root, songs, (_, _) => { }, default);
			});
			QuestStartup.PrepareData(root, "apk", () => index, _ => Assert.Fail("Unexpected reinstall"));
			using var fallback = SkiaSharp.SKTypeface.FromFile(Path.Combine(root, "Lang", "font.ttf"));
			Assert.NotNull(fallback);
			foreach (char glyph in "海辺のリズム・夏祭りー！") Assert.True(fallback.ContainsGlyph(glyph), $"Missing glyph {glyph}");
			Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
			foreach (var (title, difficulty, don, ka) in new[] {
				("Rooftop", Difficulty.Easy, 25, 18), ("Rooftop", Difficulty.Normal, 42, 32),
				("Express", Difficulty.Easy, 29, 17), ("Express", Difficulty.Normal, 47, 29),
				("Undertow", Difficulty.Easy, 23, 12), ("Undertow", Difficulty.Normal, 28, 27)
			}) {
				var folder = Path.Combine(root, "Songs", title);
				var song = Path.Combine(folder, title);
				Assert.True(new FileInfo(song + ".wav").Length > 0);
				Assert.True(new FileInfo(Path.Combine(folder, "cover.png")).Length > 0);
				var chart = new CTja(song + ".tja", CTja.ETjaCompat.OOS, difficulty, 0, loadChart: true);
				try {
					Assert.Equal("cover.png", chart.PREIMAGE);
					Assert.Equal(don, chart.listChip.Count(c => c.nChannelNo == 0x11));
					Assert.Equal(ka, chart.listChip.Count(c => c.nChannelNo == 0x12));
				} finally {
					chart.DeActivate();
				}
			}
		} finally {
			Directory.Delete(root, recursive: true);
		}
	}
}
