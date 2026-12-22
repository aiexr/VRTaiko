using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace OpenTaiko.Tests;

[Collection("tja")]
public sealed class QuestSongFolderTests : IDisposable, IClassFixture<OpenTaikoTests.TjaFixture> {
	private readonly string root = Directory.CreateTempSubdirectory("quest-songs-").FullName;
	private string Songs => Path.Combine(root, "Songs");

	public QuestSongFolderTests() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
	public void Dispose() {
		CSongDict.tClearSongNodes();
		Directory.Delete(root, true);
	}

	private const string Chart = """
		TITLE:Harbor
		BPM:120
		WAVE:audio\song.ogg
		PREIMAGE:art\jacket.png
		COURSE:Easy
		LEVEL:1
		#START
		1000,
		#END
		COURSE:Oni
		LEVEL:8
		#START
		1212,
		#END
		""";

	private CSongManager Scan(CSongManager? previous = null) {
		CSongDict.tClearSongNodes();
		var library = new CSongManager();
		if (previous != null) {
			using var cache = new MemoryStream();
			CEnumSongs.WriteSongListCache(cache, previous.listSongsDB);
			cache.Position = 0;
			library.listSongsDB = CEnumSongs.ReadSongListCache(cache)!;
		}
		library.PreparseTjaCharts([Songs]);
		library.tSongSearchListCreate(Songs, true);
		library.ClearPreparse();
		return library;
	}

	[Theory]
	[InlineData("utf-8")]
	[InlineData("shift_jis")]
	public void CopiedLibraryKeepsBoxesChartsAndSongIdentity(string encoding) {
		string genre = Directory.CreateDirectory(Path.Combine(Songs, "Songs", "01 Genre")).FullName;
		Encoding codec = encoding == "utf-8" ? new UTF8Encoding(false) : Encoding.GetEncoding(encoding);
		File.WriteAllText(Path.Combine(genre, "BOX.DEF"), "#TITLE:夏祭り\n#GENRE:Festival\n", codec);
		string folder = Directory.CreateDirectory(Path.Combine(genre, "Disc 1", "港")).FullName;
		string path = Path.Combine(folder, "Harbor.TJA");
		string text = Chart.Replace("TITLE:Harbor", encoding == "utf-8" ? "TITLE:海辺のリズム" : "TITLEJA:海辺のリズム");
		File.WriteAllText(path, text, codec);
		File.WriteAllText(Path.Combine(folder, "UniqueId.JSON"), """{"id":"harbor-id","url":""}""");
		string audio = Directory.CreateDirectory(Path.Combine(folder, "Audio")).FullName;
		string art = Directory.CreateDirectory(Path.Combine(folder, "Art")).FullName;
		File.WriteAllText(Path.Combine(audio, "Song.OGG"), "track");
		File.WriteAllText(Path.Combine(art, "Jacket.PNG"), "cover");
		File.WriteAllText(Path.Combine(folder, "preview.ogg"), "preview");

		var library = Scan();
		foreach (var scan in new[] { library, Scan(library) }) {
			var box = Assert.Single(scan.listSongRoot);
			Assert.Equal(CSongListNode.ENodeType.BOX, box.nodeType);
			Assert.Equal("夏祭り", box.ldTitle.GetString(""));
			var song = Assert.Single(box.childrenList!);
			Assert.Same(box, song.rParentNode);
			Assert.Equal("harbor-id", song.uniqueId.data.id);
			Assert.Equal("Festival", song.songGenre);
			Assert.Equal("海辺のリズム", song.ldTitle.GetString(""));
			Assert.Equal(2, song.difficultiesCount);
			foreach (var difficulty in new[] { Difficulty.Easy, Difficulty.Oni }) {
				var score = song.score[(int)difficulty]!;
				var preview = new LuaSongChart(null, song, (int)difficulty);
				Assert.Equal("track", File.ReadAllText(preview.AudioPath));
				Assert.Equal("cover", File.ReadAllText(Path.Combine(folder, score.ChartInfo.Preimage)));
				var chart = new CTja(score.FileInfo.FileAbsolutePath, difficulty: difficulty, loadChart: true);
				try {
					Assert.Equal("海辺のリズム", chart.TITLE.GetString(""));
					Assert.Equal(preview.AudioPath, Path.Combine(folder, chart.listWAV[1].strFileName));
					Assert.Equal(difficulty == Difficulty.Easy ? 1 : 4, chart.listChip.Count(c => c.nChannelNo is 0x11 or 0x12));
				} finally { chart.DeActivate(); }
			}
		}
		Assert.Equal(text, File.ReadAllText(path, codec));
	}

	[Fact]
	public void BrokenMetadataDoesNotHideOtherFolders() {
		string broken = Directory.CreateDirectory(Songs).FullName;
		File.WriteAllText(Path.Combine(broken, "bad.tja"), Chart);
		string id = Path.Combine(broken, "uniqueID.json");
		File.WriteAllText(id, "{");
		string good = Directory.CreateDirectory(Path.Combine(Songs, "Working")).FullName;
		File.WriteAllText(Path.Combine(good, "song.tja"), Chart);
		Assert.Equal("Harbor", Assert.Single(Scan().listSongRoot).ldTitle.GetString(""));
		Assert.Equal("{", File.ReadAllText(id));
	}
}
