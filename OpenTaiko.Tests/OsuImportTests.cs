using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using Xunit;

namespace OpenTaiko.Tests;

[Collection("tja")]
public sealed class OsuImportTests : IDisposable, IClassFixture<OpenTaikoTests.TjaFixture> {
	private readonly string root = Directory.CreateTempSubdirectory("osu-import-").FullName;
	private string Songs => Path.Combine(root, "Songs");
	public void Dispose() => Directory.Delete(root, true);

	private static string Map(string version = "Oni", int mode = 1, string audio = "music.ogg") => $"""
		osu file format v14
		[General]
		AudioFilename: {audio}
		Mode: {mode}
		PreviewTime: 1234
		[Metadata]
		Title:Night
		Artist:Artist
		Creator:Mapper
		Version:{version}
		[Difficulty]
		OverallDifficulty:7
		[TimingPoints]
		0.25,500,4,2,1,80,1,0
		[HitObjects]
		256,192,1000,1,0,0:0:0:0:
		256,192,1500,1,8,0:0:0:0:
		256,192,2000,1,4,0:0:0:0:
		256,192,2500,1,6,0:0:0:0:
		""";

	private static OsuImport.Source Item(string name, string text) =>
		new(name, () => new MemoryStream(Encoding.UTF8.GetBytes(text)));

	[Fact]
	public void FolderScanPlaysEachDifficultyWithoutEditingSource() {
		string dir = Directory.CreateDirectory(Path.Combine(Songs, "Set")).FullName;
		File.WriteAllText(Path.Combine(dir, "one.osu"), Map());
		File.WriteAllText(Path.Combine(dir, "two.OSU"), Map("Extra", 0));
		File.WriteAllText(Path.Combine(dir, "other.osu"), Map("Keys", 3));
		File.WriteAllText(Path.Combine(dir, "Music.ogg"), "audio");
		var library = new CSongManager();
		library.tSongSearchListCreate(Songs, true);
		Assert.Equal(2, library.listSongRoot.Count);
		Assert.Equal(2, library.listSongRoot.Select(n => n.uniqueId.data.id).Distinct().Count());
		Assert.All(library.listSongRoot, node => Assert.Equal("Night", node.customMetadataGScope["OsuTitle"]));
		Assert.Equal(new[] { "Extra", "Oni" }, library.listSongRoot.Select(n => n.customMetadataGScope["OsuVersion"]).Order());
		foreach (var node in library.listSongRoot) {
			var score = node.score[(int)Difficulty.Oni]!;
			Assert.Equal("Music.ogg", score.ChartInfo.strBGMFileName);
			Assert.Equal(1234, score.ChartInfo.nDemoBGMOffset);
			Assert.Equal(120, score.ChartInfo.Bpm);
			var direct = new CTci(score.FileInfo.FileAbsolutePath);
			Assert.Equal(node.uniqueId.data.id, direct.UniqueID.data.id);
			var chart = direct.BuildCtja((int)Difficulty.Oni);
			try {
				Assert.Equal(new[] { 0x11, 0x12, 0x13, 0x14 }, chart.listNoteChip.Select(c => (int)c.nChannelNo));
				Assert.Equal(1500, chart.listNoteChip[1].dbSoundTimems);
			} finally { chart.DeActivate(); }
		}
		Assert.Equal(4, Directory.GetFiles(dir).Length);
	}

	[Fact]
	public void QuestRecentSongsMoveToFrontOnReplayAndRespectLimit() {
		var history = new System.Collections.Generic.Queue<string>(new[] { "a", "b", "a", "c" });
		RecentlyPlayedSongs.Record(history, "a", 3);
		Assert.Equal(new[] { "a", "c", "b" }, history.Reverse());
		RecentlyPlayedSongs.Record(history, "d", 2);
		Assert.Equal(new[] { "d", "a" }, history.Reverse());
	}

	[Fact]
	public void GroupedCoursesAreNotListedTwice() {
		Directory.CreateDirectory(Songs);
		File.WriteAllText(Path.Combine(Songs, "one.osu"), Map());
		File.WriteAllText(Path.Combine(Songs, "music.ogg"), "audio");
		File.WriteAllText(Path.Combine(Songs, "song.tci"), """{"title":"Grouped","courses":[{"difficulty":"oni","level":7,"single":"one.osu"}]}""");
		var library = new CSongManager();
		library.tSongSearchListCreate(Songs, true);
		Assert.Equal("Grouped", Assert.Single(library.listSongRoot).ldTitle.GetString(""));
		File.WriteAllText(Path.Combine(Songs, "two.osu"), Map("Extra"));
		library = new CSongManager();
		library.tSongSearchListCreate(Songs, true);
		Assert.Equal(2, library.listSongRoot.Count);
	}

	[Fact]
	public void OszInboxInstallsOnlyReferencedFilesAndSkipsDuplicates() {
		Directory.CreateDirectory(Songs);
		string path = Path.Combine(Songs, "map.OSZ");
		using (var archive = ZipFile.Open(path, ZipArchiveMode.Create)) {
			void Add(string name, string text) {
				using var writer = new StreamWriter(archive.CreateEntry(name).Open());
				writer.Write(text);
			}
			Add("包/night.osu", Map());
			Add("包/music.ogg", "audio");
			Add("包/a.lua", "unrelated");
			Add("包/cover.png", "unused");
			Add("../escape.osu", Map());
			Add("../music.ogg", "outside");
		}
		File.WriteAllText(Path.Combine(Songs, "invalid.osz"), "invalid");
		OsuImport.ScanInbox(Songs);
		OsuImport.ScanInbox(Songs);
		string dest = Assert.Single(Directory.GetDirectories(Songs));
		Assert.Equal(2, Directory.GetFiles(dest).Length);
		Assert.Equal(Map(), File.ReadAllText(Path.Combine(dest, "night.osu")));
		Assert.True(File.Exists(path));
		Assert.False(File.Exists(Path.Combine(root, "music.ogg")));
	}

	[Fact]
	public void MixedFolderSkipsUnsupportedAndMissingTracksAndSharesAudio() {
		var items = new[] { Item("a.osu", Map()), Item("b.osu", Map("Hard")),
			Item("c.osu", Map(mode: 2)), Item("d.osu", Map(audio: "../music.ogg")),
			Item("e.osu", Map(audio: "missing.ogg")), Item("music.ogg", "track") };
		Assert.Equal(2, OsuImport.ImportSet(Songs, items));
		Assert.Equal(0, OsuImport.ImportSet(Songs, items.Reverse()));
		Assert.Equal(3, Directory.GetFiles(Assert.Single(Directory.GetDirectories(Songs))).Length);
	}

	private sealed class ForwardOnly(byte[] bytes) : MemoryStream(bytes) {
		public override bool CanSeek => false;
	}

	[Fact]
	public void NonSeekablePickerStreamLoadsFromTopLevelArchive() {
		using var buffer = new MemoryStream();
		using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, true)) {
			using (var writer = new StreamWriter(archive.CreateEntry("night.osu").Open())) writer.Write(Map());
			using (var writer = new StreamWriter(archive.CreateEntry("music.ogg").Open())) writer.Write("track");
		}
		Assert.Equal(1, OsuImport.ImportFile(Songs, new OsuImport.Source("night.osz", () => new ForwardOnly(buffer.ToArray()))));
		var library = new CSongManager();
		library.tSongSearchListCreate(Songs, true);
		Assert.Equal("Night [Oni]", Assert.Single(library.listSongRoot).ldTitle.GetString(""));
	}

	[Fact]
	public void OneBadArchiveCannotPreventTheNextSongLoading() {
		Directory.CreateDirectory(Songs);
		using (var archive = ZipFile.Open(Path.Combine(Songs, "oversize.osz"), ZipArchiveMode.Create)) {
			using var stream = archive.CreateEntry("big.osu").Open();
			stream.Write(new byte[OsuImport.MaxChart + 1]);
		}
		using (var archive = ZipFile.Open(Path.Combine(Songs, "good.osz"), ZipArchiveMode.Create)) {
			using (var writer = new StreamWriter(archive.CreateEntry("map.osu").Open())) writer.Write(Map());
			using (var writer = new StreamWriter(archive.CreateEntry("music.ogg").Open())) writer.Write("track");
		}
		OsuImport.ScanInbox(Songs);
		var dest = Assert.Single(Directory.GetDirectories(Songs));
		Assert.True(File.Exists(Path.Combine(dest, "map.osu")));
		Assert.False(File.Exists(Path.Combine(dest, "big.osu")));
		Assert.Single(Directory.GetDirectories(root));
	}

	[Fact]
	public void InterruptedImportLeavesNoPartialSongs() {
		var items = new[] { Item("song.osu", Map()), new OsuImport.Source("music.ogg", () => throw new IOException()) };
		Assert.Throws<IOException>(() => OsuImport.ImportSet(Songs, items));
		Assert.Throws<OperationCanceledException>(() => OsuImport.ImportSet(Songs, items, new CancellationToken(true)));
		Assert.Empty(Directory.GetFileSystemEntries(Songs));
		Assert.Single(Directory.GetDirectories(root));
	}
}
