using System;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Text;
using OpenTaiko.Android;
using Xunit;

namespace OpenTaiko.Tests;

public sealed class QuestStartupTests : IDisposable {
	private readonly string _root = Directory.CreateTempSubdirectory("quest-startup-").FullName;
	private string Marker => Path.Combine(_root, ".assets_version");
	private string Songs => Path.Combine(_root, "Songs");
	private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

	public void Dispose() => Directory.Delete(_root, recursive: true);

	private void Write(string relative, string contents) {
		string path = Path.Combine(_root, relative);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, contents);
	}

	private const string TestIndex = "System/Test/SkinConfig.ini\nSystem/Test/Modules/Stages/_boot/Script.lua\nSystem/Test/Modules/Stages/_title/Script.lua\n";

	private void PrepareData(string stamp, Action extract) =>
		QuestStartup.PrepareData(_root, stamp, () => TestIndex, _ => extract());

	private void SupplyData() {
		foreach (string name in new[] { "Global", "Lang", "Databases" })
			Directory.CreateDirectory(Path.Combine(_root, name));
		Write(".init/Saves.db3", "initial save");
		Write("System/Test/SkinConfig.ini", "Version=0.7.0.0");
		Write("System/Test/Modules/Stages/_boot/Script.lua", "return {}");
		Write("System/Test/Modules/Stages/_title/Script.lua", "return {}");
	}

	[Fact]
	public void StorageRetryRechecksRootResumesPartialFileAndOnlyStartsAfterValidation() {
		Write("Songs/player.tja", "my chart");
		Write("Saves.db3", "my save");
		const string first = "Global/first";
		const string second = "Global/second";
		const string index = first + "\n" + second + "\nLang/en\nDatabases/db\n__init__/Saves.db3\n" + TestIndex;
		int roots = 0, reports = 0, retryFrames = 0, starts = 0;
		int glThread = Environment.CurrentManagedThreadId;
		using var progressSeen = new ManualResetEventSlim();
		bool ready = QuestInstallation.Run(() => ++roots == 1 ? null : _root, (root, progress, stop) => {
			Assert.NotEqual(glThread, Environment.CurrentManagedThreadId);
			QuestStartup.PrepareData(root, "v2", () => index, text => {
				QuestAssets.Extract(root, text.Split('\n', StringSplitOptions.RemoveEmptyEntries), path => {
					if (path == second && roots == 2) {
						Assert.True(progressSeen.Wait(Timeout));
						return new InterruptedStream();
					}
					return Bytes(path.EndsWith(".ini") ? "Version=0.7" : "return 42");
				}, progress, stop);
			}, stop);
		}, (phase, percent) => {
			Assert.Equal(glThread, Environment.CurrentManagedThreadId);
			if (phase == InstallPhase.Copying && percent > 0 && percent < 100) progressSeen.Set();
			if (phase == InstallPhase.StorageError) {
				Assert.False(File.Exists(Marker));
				Assert.Equal(reports, roots);
				if (reports == 2) Assert.Equal("return", File.ReadAllText(Path.Combine(_root, second)));
				return ++retryFrames % 2 == 0 ? InstallCommand.Retry : InstallCommand.Wait;
			}
			if (phase == InstallPhase.Starting) {
				starts++;
				Assert.Equal(100, percent);
				Assert.Equal("v2", File.ReadAllText(Marker));
				Assert.Equal("return 42", File.ReadAllText(Path.Combine(_root, second)));
				Assert.False(File.Exists(Path.Combine(_root, QuestAssets.JournalName)));
			}
			Thread.Yield();
			return InstallCommand.Wait;
		}, error => { Assert.True(error is IOException); Assert.True(++reports <= 2); });
		Assert.True(ready);
		Assert.Equal(3, roots);
		Assert.Equal(1, starts);
		Assert.Equal("my chart", File.ReadAllText(Path.Combine(Songs, "player.tja")));
		Assert.Equal("my save", File.ReadAllText(Path.Combine(_root, "Saves.db3")));
	}

	[Fact]
	public void LeavingDuringCopyStopsTheWriterBeforeReturningToTheActivity() {
		using var copying = new ManualResetEventSlim();
		bool finished = false;
		bool ready = QuestInstallation.Run(() => _root, (root, progress, stop) => {
			try {
				QuestStartup.PrepareData(root, "v1", () => TestIndex, _ => {
					SupplyData();
					copying.Set();
					Assert.True(stop.WaitHandle.WaitOne(Timeout));
				}, stop);
			} finally { finished = true; }
		}, (_, _) => {
			Assert.True(copying.Wait(Timeout));
			return InstallCommand.Exit;
		}, error => throw error);
		Assert.False(ready);
		Assert.True(finished);
		Assert.False(File.Exists(Marker));
	}

	[Fact]
	public void UnavailableSongDirectoryRevokesMatchingStampUntilStorageIsRestored() {
		SupplyData();
		Write(".assets_version", "v1");
		Write("Songs", "player file");
		Assert.Throws<IOException>(() => PrepareData("v1", SupplyData));
		Assert.False(File.Exists(Marker));
		Assert.Equal("player file", File.ReadAllText(Songs));
		File.Move(Songs, Path.Combine(_root, "backup"));
		PrepareData("v1", SupplyData);
		Assert.True(Directory.Exists(Songs));
		Assert.Equal("v1", File.ReadAllText(Marker));
	}

	[Fact]
	public void InterruptedSongUpgradeAddsMissingSongsWithoutReplacingExistingOnes() {
		SupplyData();
		Write(".assets_version", "v1");
		Write("Songs/My Set/chart.tja", "player chart");
		Write("Songs/custom.ogg", "player audio");
		using var archive = new MemoryStream();
		using (var zip = new ZipArchive(archive, ZipArchiveMode.Create, leaveOpen: true)) {
			foreach (string path in new[] { "My Set/chart.tja", "My Set/new.ogg", "My Set/new.tja" }) {
				using var output = new StreamWriter(zip.CreateEntry(path).Open());
				output.Write("packaged " + path);
			}
		}
		int copies = 0;
		void Launch() => PrepareData("v2", () => {
			archive.Position = 0;
			copies++;
			QuestAssets.InstallSongs(_root, archive, (done, _) => {
				if (copies == 1 && done == 2) throw new IOException("storage lost");
			}, CancellationToken.None);
		});
		Assert.Throws<IOException>(Launch);
		Assert.False(File.Exists(Marker));
		Assert.False(File.Exists(Path.Combine(Songs, "My Set/new.tja")));
		Launch();
		Launch();
		Assert.Equal(2, copies);
		Assert.Equal("v2", File.ReadAllText(Marker));
		Assert.Equal("player chart", File.ReadAllText(Path.Combine(Songs, "My Set/chart.tja")));
		Assert.Equal("player audio", File.ReadAllText(Path.Combine(Songs, "custom.ogg")));
		Assert.Equal("packaged My Set/new.tja", File.ReadAllText(Path.Combine(Songs, "My Set/new.tja")));
		Assert.Equal("packaged My Set/new.ogg", File.ReadAllText(Path.Combine(Songs, "My Set/new.ogg")));
	}

	[Fact]
	public void InvalidSongPathOffersExitWithoutWritingOutsideSongsOrStarting() {
		using var archive = new MemoryStream();
		using (var zip = new ZipArchive(archive, ZipArchiveMode.Create, leaveOpen: true))
			zip.CreateEntry("../unexpected");
		archive.Position = 0;
		bool reported = false;
		bool ready = QuestInstallation.Run(() => _root, (root, progress, stop) =>
			PrepareData("v1", () => QuestAssets.InstallSongs(root, archive, progress, stop)),
			(phase, _) => {
				Assert.NotEqual(InstallPhase.Starting, phase);
				return phase == InstallPhase.DataError ? InstallCommand.Exit : InstallCommand.Wait;
			}, error => { Assert.True(error is InvalidDataException); reported = true; });
		Assert.True(reported);
		Assert.False(ready);
		Assert.False(File.Exists(Path.Combine(_root, "unexpected")));
		Assert.False(File.Exists(Marker));
	}

	[Fact]
	public void ColdResumeStartsOffscreenWithoutWindowAndLaterResumesWakeTheSameWorker() {
		using var ready = new ManualResetEventSlim();
		using var wake = new AutoResetEvent(false);
		int starts = 0, resumes = 0, worker = 0;
		bool resumed = false;
		Exception? failure = null;
		var startup = new QuestStartup(() => {
			try {
				Interlocked.Increment(ref starts);
				worker = Environment.CurrentManagedThreadId;
				PrepareData("quest-v1", SupplyData);
				ready.Set();
				resumed = wake.WaitOne(Timeout);
			} catch (Exception ex) { failure = ex; ready.Set(); }
		}, () => { resumes++; wake.Set(); });

		startup.Resume();
		try {
			Assert.True(ready.Wait(Timeout));
			Assert.False(startup.Join(TimeSpan.Zero));
			Assert.Null(failure);
			Assert.NotEqual(Environment.CurrentManagedThreadId, worker);
			Assert.True(Directory.Exists(Songs));
			Assert.Equal(0, resumes);
		} finally {
			startup.Resume();
			Assert.True(startup.Join(Timeout));
		}
		Assert.Null(failure);
		Assert.True(resumed);
		Assert.Equal(1, starts);
		Assert.Equal(1, resumes);
	}

	[Fact]
	public void ExtractionFinishesBeforeStampAndSongDirectoryAndIsNotRepeatedOnReopen() {
		int copies = 0;
		void Extract() {
			copies++;
			Assert.False(File.Exists(Marker));
			Assert.False(Directory.Exists(Songs));
			SupplyData();
		}
		PrepareData("quest-v1", Extract);
		Assert.Equal("quest-v1", File.ReadAllText(Marker));
		Write("Songs/local.tja", "player chart");
		PrepareData("quest-v1", Extract);
		Assert.Equal(1, copies);
		Assert.Equal("player chart", File.ReadAllText(Path.Combine(Songs, "local.tja")));
	}

	[Theory]
	[InlineData(".init/Saves.db3", "Saves.db3")]
	[InlineData("System/Test/Modules/Stages/_boot/Script.lua", "_boot")]
	[InlineData("System/Test/Modules/Stages/_title/Script.lua", "_title")]
	[InlineData("System/Test/SkinConfig.ini", "SkinConfig.ini")]
	public void IncompletePackageCannotBeMarkedReady(string missing, string diagnostic) {
		var error = Assert.Throws<InvalidDataException>(() => PrepareData("quest-v1", () => {
			SupplyData();
			File.Delete(Path.Combine(_root, missing));
		}));
		Assert.Contains(diagnostic, error.Message);
		Assert.False(File.Exists(Marker));
		Assert.False(Directory.Exists(Songs));
	}

	[Fact]
	public void FailureDuringExtractionDoesNotPreventNextLaunchFromRepairingTheData() {
		Assert.Throws<IOException>(() => PrepareData("quest-v1", () => {
			SupplyData();
			throw new IOException("storage unavailable");
		}));
		Assert.False(File.Exists(Marker));
		Assert.False(Directory.Exists(Songs));
		PrepareData("quest-v1", SupplyData);
		Assert.True(Directory.Exists(Songs));
	}

	[Theory]
	[InlineData("0.6.0.24")]
	[InlineData("Unknown")]
	public void InvalidSkinRevokesEvenAMatchingStamp(string version) {
		SupplyData();
		Write(".assets_version", "quest-v1");
		Write("System/Test/SkinConfig.ini", "Version=" + version);
		var error = Assert.Throws<InvalidDataException>(() => PrepareData("quest-v1", () =>
			QuestAssets.Extract(_root, new[] { "System/Test/SkinConfig.ini" }, _ => Bytes("Version=0.7.0.0"))));
		Assert.Contains(CSkin.MinimumSkinVersion.ToString(), error.Message);
		Assert.False(File.Exists(Marker));
		Assert.Equal("Version=" + version, File.ReadAllText(Path.Combine(_root, "System/Test/SkinConfig.ini")));
	}

	[Theory]
	[InlineData("0.7")]
	[InlineData("0.7.0.0")]
	[InlineData("0.7.0.2-beta")]
	[InlineData("0.8.1")]
	public void CompatibleSkinAllowsStartupAlongsideAnOldSkin(string version) {
		QuestStartup.PrepareData(_root, "quest-v1", () => TestIndex + "System/Old/SkinConfig.ini", _ => {
			SupplyData();
			Write("System/Old/SkinConfig.ini", "Version=0.6.0.24");
			Write("System/Test/SkinConfig.ini", "Version=0.6.0.24\r\n Version = " + version + "\r\n");
		});
		Assert.True(Directory.Exists(Songs));
		Assert.Equal("quest-v1", File.ReadAllText(Marker));
	}

	private static Stream Bytes(string text) => new MemoryStream(Encoding.UTF8.GetBytes(text));

	[Theory]
	[InlineData("_boot", 0)]
	[InlineData("_boot", 150000)]
	[InlineData("_title", 6)]
	public void CompletesOnlyTheMissingSuffixOfAJournaledStageAndSkipsNextLaunch(string stage, int length) {
		SupplyData();
		string path = $"System/Test/Modules/Stages/{stage}/Script.lua";
		string script = "--" + new string('a', length) + "\nreturn {}";
		Write(path, script[..length]);
		Write(".quest-extracting", path + "\n");
		Write(".assets_version", "quest2-v1");
		int copies = 0;
		void Extract() {
			copies++;
			QuestAssets.Extract(_root, new[] { path }, _ => Bytes(script));
		}
		PrepareData("quest2-v1", Extract);
		PrepareData("quest2-v1", Extract);
		Assert.Equal(1, copies);
		Assert.Equal(script, File.ReadAllText(Path.Combine(_root, path)));
		Assert.Equal("quest2-v1", File.ReadAllText(Marker));
	}

	[Theory]
	[InlineData("_boot")]
	[InlineData("_title")]
	public void ShortenedScriptWithoutJournalSurvivesUpgradeAndReopen(string stage) {
		SupplyData();
		string path = $"System/Test/Modules/Stages/{stage}/Script.lua";
		const string custom = "function boot() end\n--\n";
		const string packaged = custom + "function start() end\n--\n";
		Write(path, custom);
		Write(".assets_version", "quest-v1");
		for (int i = 0; i < 2; i++) {
			PrepareData("quest2-v2", () => QuestAssets.Extract(_root, [path], _ => Bytes(packaged)));
			Assert.Equal(custom, File.ReadAllText(Path.Combine(_root, path)));
			Assert.Equal("quest2-v2", File.ReadAllText(Marker));
		}
	}

	[Theory]
	[InlineData("_boot", null)]
	[InlineData("_boot", "quest-v1")]
	[InlineData("_boot", "quest2-v1")]
	[InlineData("_title", null)]
	[InlineData("_title", "quest-v1")]
	[InlineData("_title", "quest2-v1")]
	public void IncompleteUnjournaledScriptNeedsRepairBeforeStamping(string stage, string? previousStamp) {
		SupplyData();
		const string stamp = "quest2-v1";
		string path = $"System/Test/Modules/Stages/{stage}/Script.lua";
		const string partial = "function start()\n  local text = 'end'\n";
		const string packaged = partial + "end\n";
		Write(path, partial);
		if (previousStamp != null) Write(".assets_version", previousStamp);
		void Launch() => PrepareData(stamp, () =>
			QuestAssets.Extract(_root, [path], _ => Bytes(packaged)));

		for (int i = 0; i < 2; i++) {
			var error = Assert.Throws<InvalidDataException>(Launch);
			Assert.Contains(Path.Combine("System", "Test", "Modules", "Stages", stage, "Script.lua"), error.Message);
			Assert.Contains("Back up", error.Message);
			Assert.Contains("reopen", error.Message);
			Assert.False(File.Exists(Marker));
			Assert.Equal(partial, File.ReadAllText(Path.Combine(_root, path)));
		}

		File.Move(Path.Combine(_root, path), Path.Combine(_root, "backup.lua"));
		Launch();
		Launch();
		Assert.Equal(stamp, File.ReadAllText(Marker));
		Assert.Equal(packaged, File.ReadAllText(Path.Combine(_root, path)));
		Assert.Equal(partial, File.ReadAllText(Path.Combine(_root, "backup.lua")));
	}

	[Fact]
	public void SyntaxCheckNeverExecutesValidCustomCodeAndChecksEverySelectableSkin() {
		SupplyData();
		const string script = "\uFEFFerror('must not run during extraction')";
		const string boot = "System/Custom/Modules/Stages/_boot/Script.lua";
		Write(boot, script);
		Write("System/Custom/Modules/Stages/_title/Script.lua", "return {}");
		Write("System/Custom/SkinConfig.ini", "Version=0.7");
		void Launch() => PrepareData("quest2-v1", () =>
			QuestAssets.Extract(_root, [boot], _ => Bytes("return {}")));
		Launch();
		Assert.Equal("quest2-v1", File.ReadAllText(Marker));
		Assert.Equal(Encoding.UTF8.GetBytes(script), File.ReadAllBytes(Path.Combine(_root, boot)));
		Write(boot, "fun");
		Assert.Throws<InvalidDataException>(Launch);
		Assert.False(File.Exists(Marker));
		Write(boot, "return 2");
		Launch();
		Assert.Equal("return 2", File.ReadAllText(Path.Combine(_root, boot)));
		Assert.Equal("quest2-v1", File.ReadAllText(Marker));
	}

	[Fact]
	public void ChangedPackageCannotStampAnInterruptedScriptUntilRepaired() {
		SupplyData();
		const string boot = "System/Test/Modules/Stages/_boot/Script.lua";
		const string script = "local stage = {}\nreturn stage";
		string journal = Path.Combine(_root, ".quest-extracting");
		Write(boot, "fun");
		Write(".quest-extracting", boot + "\n");
		Write(".assets_version", "quest2-v1");
		void Launch() => PrepareData("quest2-v2", () =>
			QuestAssets.Extract(_root, [boot], _ => Bytes(script)));
		for (int i = 0; i < 2; i++) {
			Assert.Contains(boot, Assert.Throws<InvalidDataException>(Launch).Message);
			Assert.False(File.Exists(Marker));
			Assert.Equal(boot, File.ReadAllText(journal).Trim());
			Assert.Equal("fun", File.ReadAllText(Path.Combine(_root, boot)));
		}
		File.Move(Path.Combine(_root, boot), Path.Combine(_root, "backup.lua"));
		Launch();
		Launch();
		Assert.Equal("fun", File.ReadAllText(Path.Combine(_root, "backup.lua")));
		Assert.Equal(script, File.ReadAllText(Path.Combine(_root, boot)));
		Assert.False(File.Exists(journal));
		Assert.Equal("quest2-v2", File.ReadAllText(Marker));
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void RepairsEmptyTemplateEvenWithMatchingStampWithoutTouchingPlayerData(bool liveSave) {
		SupplyData();
		Write(".assets_version", "quest2-v1");
		Write(".init/Saves.db3", "");
		if (liveSave) Write("Saves.db3", "player save");
		Write("Songs/local.tja", "player chart");
		int copies = 0;
		for (int i = 0; i < 2; i++) {
			PrepareData("quest2-v1", () => {
				copies++;
				QuestAssets.Extract(_root, ["__init__/Saves.db3", "Saves.db3", "Songs/local.tja"], _ => Bytes("template"));
			});
			Assert.Equal("template", File.ReadAllText(Path.Combine(_root, ".init", "Saves.db3")));
			Assert.Equal("quest2-v1", File.ReadAllText(Marker));
		}
		Assert.Equal(1, copies);
		if (liveSave) Assert.Equal("player save", File.ReadAllText(Path.Combine(_root, "Saves.db3")));
		else Assert.False(File.Exists(Path.Combine(_root, "Saves.db3")));
		Assert.Equal("player chart", File.ReadAllText(Path.Combine(_root, "Songs/local.tja")));
	}

	[Fact]
	public void EmptyPackagedEntryScriptCannotBeStampedAndIsRepairedOnRetry() {
		const string boot = "System/Test/Modules/Stages/_boot/Script.lua";
		string[] index = ["__init__/Saves.db3", "System/Test/SkinConfig.ini", boot,
			"System/Test/Modules/Stages/_title/Script.lua", "Global/file", "Lang/file", "Databases/file"];
		void Launch(string script) => PrepareData("quest2-v1", () =>
			QuestAssets.Extract(_root, index, path => Bytes(path switch {
				boot => script,
				"System/Test/Modules/Stages/_title/Script.lua" => "return {}",
				"System/Test/SkinConfig.ini" => "Version=0.7.0.0",
				_ => "data"
			})));
		Assert.Throws<InvalidDataException>(() => Launch(""));
		Assert.False(File.Exists(Marker));
		Launch("return {}");
		Assert.Equal("data", File.ReadAllText(Path.Combine(_root, ".init", "Saves.db3")));
		Assert.Equal("return {}", File.ReadAllText(Path.Combine(_root, boot)));
		Assert.True(Directory.Exists(Songs));
	}

	[Fact]
	public void InterruptedWriteResumesWithoutReplacingSongsSavesOrEdits() {
		SupplyData();
		const string file = "Global/Modules/Example.lua";
		string[] preserved = { "Songs/chart.tja", "Saves.db3", "System/Test/SkinConfig.ini", "System/Test/Modules/Stages/_boot/Script.lua" };
		Write(preserved[0], "player song");
		Write(preserved[1], "player save");
		Write(preserved[3], "return 2");
		string[] index = [file, ..preserved];
		Assert.Throws<IOException>(() => PrepareData("quest2-v1", () =>
			QuestAssets.Extract(_root, index, _ => new InterruptedStream())));
		Assert.False(File.Exists(Marker));
		Assert.Equal("return", File.ReadAllText(Path.Combine(_root, file)));
		PrepareData("quest2-v1", () => QuestAssets.Extract(_root, index, path =>
			Bytes(path == file ? "return 42" : "return 123456")));
		Assert.Equal("return 42", File.ReadAllText(Path.Combine(_root, file)));
		Assert.Equal("player song", File.ReadAllText(Path.Combine(_root, preserved[0])));
		Assert.Equal("player save", File.ReadAllText(Path.Combine(_root, preserved[1])));
		Assert.Equal("Version=0.7.0.0", File.ReadAllText(Path.Combine(_root, preserved[2])));
		Assert.Equal("return 2", File.ReadAllText(Path.Combine(_root, preserved[3])));
		Assert.Equal("quest2-v1", File.ReadAllText(Marker));
	}

	private sealed class InterruptedStream() : MemoryStream(Encoding.UTF8.GetBytes("return")) {
		public override int Read(byte[] buffer, int offset, int count) => Position == 0
			? base.Read(buffer, offset, count) : throw new IOException("storage unavailable");
	}

	[Theory]
	[InlineData("_boot", "_title")]
	[InlineData("_title", "_boot")]
	public void IntactFallbackCannotMaskMissingPackagedStage(string missing, string edited) {
		SupplyData(); // A complete fallback skin.
		const string stamp = "quest2-v1";
		const string config = "System/Selected/SkinConfig.ini";
		const string custom = "function draw() end";
		const string packaged = "function draw() end\nfunction update() end";
		string absent = $"System/Selected/Modules/Stages/{missing}/Script.lua";
		string existing = $"System/Selected/Modules/Stages/{edited}/Script.lua";
		Write("Config.ini", "[System]\nSkinPath=Selected/\n");
		Write(config, "Version=0.7\nName=Edited");
		Write(existing, custom);
		Write(".assets_version", stamp);
		int copies = 0;
		void Launch(string[] index) => QuestStartup.PrepareData(_root, stamp, () => TestIndex + string.Join('\n', index), text => {
			Assert.False(File.Exists(Marker));
			copies++;
			QuestAssets.Extract(_root, text.Split('\n'), _ => Bytes(packaged));
		});

		// An incomplete package must not regain its stamp on a retry.
		for (int i = 0; i < 2; i++) {
			var error = Assert.Throws<InvalidDataException>(() => Launch([config, existing]));
			Assert.Contains(absent.Replace('/', Path.DirectorySeparatorChar), error.Message);
			Assert.False(File.Exists(Marker));
		}
		// Exercise a successful repair directly from a matching but stale stamp.
		Write(".assets_version", stamp);
		Launch([config, existing, absent]);
		Assert.Equal(packaged, File.ReadAllText(Path.Combine(_root, absent)));
		Assert.Equal(stamp, File.ReadAllText(Marker));
		Launch([config, existing, absent]);
		Assert.Equal(3, copies);
		Assert.Equal(custom, File.ReadAllText(Path.Combine(_root, existing)));
		Assert.Equal("Version=0.7\nName=Edited", File.ReadAllText(Path.Combine(_root, config)));
		Assert.Equal(stamp, File.ReadAllText(Marker));
	}

	[Theory]
	[InlineData("_boot", "_title")]
	[InlineData("_title", "_boot")]
	public void OutdatedLocalConfigDoesNotHideMissingIndexedStage(string missing, string edited) {
		SupplyData(); // Compatible fallback.
		const string stamp = "quest2-v1";
		const string config = "System/Selected/SkinConfig.ini";
		const string local = "Version=0.6.0.24\nName=Edited";
		const string legacy = "System/Legacy/SkinConfig.ini";
		const string custom = "function draw() end";
		const string packaged = custom + "\nfunction update() end";
		string absent = $"System/Selected/Modules/Stages/{missing}/Script.lua";
		string existing = $"System/Selected/Modules/Stages/{edited}/Script.lua";
		string legacyStage = $"System/Legacy/Modules/Stages/{edited}/Script.lua";
		string index = TestIndex + string.Join('\n', absent, config, existing, legacy, legacyStage);
		Write("Config.ini", "[System]\nSkinPath=Selected/\n");
		Write(config, local);
		Write(existing, custom);
		Write(legacy, "Version=0.6");
		Write(legacyStage, custom);
		Write(".assets_version", stamp);
		int copies = 0;
		void Launch(string script) => QuestStartup.PrepareData(_root, stamp, () => index, text => {
			Assert.False(File.Exists(Marker));
			copies++;
			QuestAssets.Extract(_root, text.Split('\n'), path => Bytes(path == config ? "Version=0.7" : script));
		});

		for (int i = 0; i < 2; i++) {
			Launch(packaged);
			Assert.Equal(1, copies);
			Assert.Equal(stamp, File.ReadAllText(Marker));
			Assert.Equal(packaged, File.ReadAllText(Path.Combine(_root, absent)));
			Assert.Equal(custom, File.ReadAllText(Path.Combine(_root, existing)));
			Assert.Equal(local, File.ReadAllText(Path.Combine(_root, config)));
			Assert.Equal("Version=0.6", File.ReadAllText(Path.Combine(_root, legacy)));
			Assert.Equal(custom, File.ReadAllText(Path.Combine(_root, legacyStage)));
			Assert.False(File.Exists(Path.Combine(_root, $"System/Legacy/Modules/Stages/{missing}/Script.lua")));
		}

		File.Delete(Path.Combine(_root, absent));
		for (int i = 0; i < 2; i++) {
			Assert.Contains(missing, Assert.Throws<InvalidDataException>(() => Launch("")).Message);
			Assert.False(File.Exists(Marker));
		}
		Launch(packaged);
		Assert.Equal(packaged, File.ReadAllText(Path.Combine(_root, absent)));
		Assert.Equal(local, File.ReadAllText(Path.Combine(_root, config)));
		Assert.Equal(stamp, File.ReadAllText(Marker));
	}

	[Theory]
	[InlineData("_boot")]
	[InlineData("_title")]
	[InlineData(null)] // Entire selected skin is absent.
	public void MatchingMarkerCannotHideMissingSelectedSkinConfigAndStages(string? missing) {
		SupplyData();
		const string stamp = "quest2-v1";
		const string config = "System/Selected/SkinConfig.ini";
		const string boot = "System/Selected/Modules/Stages/_boot/Script.lua";
		const string title = "System/Selected/Modules/Stages/_title/Script.lua";
		const string index = TestIndex + boot + "\r\n" + config + "\r\n" + title + "\r\n";
		const string custom = "return 7";
		const string selection = "[System]\nSkinPath=Selected/\n";
		Write("Config.ini", selection);
		Write("Songs/player.tja", "player song");
		Write("Saves.db3", "player save");
		Write("System/Test/Modules/Stages/_title/Script.lua", custom);
		if (missing != null) Write(missing == "_boot" ? title : boot, custom);
		Write(".assets_version", stamp);
		int copies = 0;
		void Launch() => QuestStartup.PrepareData(_root, stamp, () => index, text => {
			Assert.False(File.Exists(Marker));
			copies++;
			QuestAssets.Extract(_root, text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
				path => Bytes(path == config ? "Version=0.7" : "return 42"));
		});
		for (int i = 0; i < 2; i++) {
			Launch();
			Assert.Equal(1, copies);
			Assert.Equal(stamp, File.ReadAllText(Marker));
			Assert.Equal("Version=0.7", File.ReadAllText(Path.Combine(_root, config)));
			Assert.Equal(missing == "_title" ? custom : "return 42", File.ReadAllText(Path.Combine(_root, boot)));
			Assert.Equal(missing == "_boot" ? custom : "return 42", File.ReadAllText(Path.Combine(_root, title)));
			Assert.Equal(custom, File.ReadAllText(Path.Combine(_root, "System/Test/Modules/Stages/_title/Script.lua")));
			Assert.Equal(selection, File.ReadAllText(Path.Combine(_root, "Config.ini")));
			Assert.Equal("player song", File.ReadAllText(Path.Combine(_root, "Songs/player.tja")));
			Assert.Equal("player save", File.ReadAllText(Path.Combine(_root, "Saves.db3")));
		}
	}

	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public void IndexedStagesCannotBeStampedWithoutReadableSkinConfig(bool edited) {
		SupplyData();
		const string config = "System/Selected/SkinConfig.ini";
		const string boot = "System/Selected/Modules/Stages/_boot/Script.lua";
		const string title = "System/Selected/Modules/Stages/_title/Script.lua";
		const string custom = "Name=Custom\nVersion=Unknown";
		string index = TestIndex + boot + "\n" + title + (edited ? "\n" + config : "");
		if (edited) Write(config, custom);
		Write(".assets_version", "quest2-v1");
		void Launch() => QuestStartup.PrepareData(_root, "quest2-v1", () => index, text =>
			QuestAssets.Extract(_root, text.Split('\n'), path => Bytes(path == config ? "Version=0.7" : "return 1")));
		for (int i = 0; i < 2; i++) {
			Assert.Contains("SkinConfig.ini", Assert.Throws<InvalidDataException>(Launch).Message);
			Assert.False(File.Exists(Marker));
			Assert.Equal("return 1", File.ReadAllText(Path.Combine(_root, boot)));
			Assert.Equal("return 1", File.ReadAllText(Path.Combine(_root, title)));
			if (edited) Assert.Equal(custom, File.ReadAllText(Path.Combine(_root, config)));
		}
	}

	[Fact]
	public void IncompletePlayerSkinDoesNotForcePackagedSkinReinstallation() {
		SupplyData();
		Write("System/Draft/SkinConfig.ini", "Version=0.7");
		Write(".assets_version", "quest2-v1");
		int copies = 0;
		PrepareData("quest2-v1", () => copies++);
		Assert.Equal(0, copies);
		Assert.Equal("quest2-v1", File.ReadAllText(Marker));
		Assert.Equal("Version=0.7", File.ReadAllText(Path.Combine(_root, "System/Draft/SkinConfig.ini")));
	}

	[Fact]
	public void StaleCompletionMarkerDoesNotHideMissingBootStageOrRemoveSongs() {
		Write(".assets_version", "quest-v1");
		Write("Songs/local.tja", "player chart");
		SupplyData();
		const string boot = "System/Test/Modules/Stages/_boot/Script.lua";
		File.Delete(Path.Combine(_root, boot));
		PrepareData("quest-v1", () => Write(boot, "return {}"));
		Assert.True(File.Exists(Path.Combine(_root, boot)));
		Assert.Equal("player chart", File.ReadAllText(Path.Combine(Songs, "local.tja")));
	}
}
