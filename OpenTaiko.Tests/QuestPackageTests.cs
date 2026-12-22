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
		public PackageFactAttribute() {
			if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("QUEST_APK")))
				Skip = "Set QUEST_APK to the full-game APK to exercise the first-run installer.";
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
