using System;
using System.IO;
using Microsoft.Data.Sqlite;
using NLua;
using Xunit;

namespace OpenTaiko.Tests;

[Collection("tja")]
public sealed class QuestLocalScoresTests : IClassFixture<OpenTaikoTests.TjaFixture> {
	[Fact]
	public void SkippingMissingRewardCardsDoesNotDismissTheNextResult() {
		var manager = new CModalManager();
		for (int i = 0; i < 2; i++) {
			manager.rModalQueue.tAddModal(new Modal(Modal.EModalType.Coin, 0), 0);
			Assert.False(manager.rModalQueue.tAreBothQueuesEmpty());
			Assert.True(manager.InputManagement());
			Assert.True(manager.rModalQueue.tAreBothQueuesEmpty());
			manager.Draw();
			Assert.False(manager.AllModalsDone);
		}
	}

	[Fact]
	public void HistoryKeepsRealAttemptsSeparateFromMergedBestsAndOtherCharts() {
		using var db = new SqliteConnection("Data Source=:memory:");
		db.Open();
		string template = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../OpenTaiko/.init/Saves.db3"));
		using (var source = new SqliteConnection($"Data Source={template};Mode=ReadOnly;Pooling=False")) {
			source.Open();
			source.BackupDatabase(db);
		}
		DBSavesAutoupdate.HandleSavesDBAutoupdates(db);
		using var cmd = db.CreateCommand();
		cmd.CommandText = """
			INSERT INTO best_plays(PlayId,SaveId,ChartUniqueId,ChartDifficulty,PlayMods,PlayCount,HighScore,HighScoreGoodCount)
			VALUES (1,0,'港',1,0,4,900,42), (2,0,'港',1,1,1,700,34), (3,0,'港',2,0,1,999,66),
			       (4,1,'港',1,0,1,998,70), (5,0,'別',1,0,1,997,80);
			""";
		cmd.ExecuteNonQuery();
		Assert.Equal(0, LocalScores.Read(db, 0, "港", 0)!.Count);
		var legacy = LocalScores.Read(db, 0, "港", 1)!;
		Assert.Equal(5, legacy.PlayCount);
		Assert.Equal(1, legacy.Count);
		Assert.Null(legacy.Get(0).Number);
		Assert.Equal(42, legacy.Get(0).Good);
		var run = new LocalRun(700, 34, 2, 1, 22, 9, -1, "Toward you", 135);
		LocalScores.Record(db, 2, run);
		foreach (int other in new[] { 3, 4, 5 }) LocalScores.Record(db, other, run);
		cmd.CommandText = "UPDATE best_plays SET PlayCount=5 WHERE PlayId=1";
		cmd.ExecuteNonQuery();
		LocalScores.Record(db, 1, run with { Points = 0, Good = 0 });
		var scores = LocalScores.Read(db, 0, "港", 1)!;
		Assert.Equal(6, scores.PlayCount);
		Assert.Equal(3, scores.Count);
		Assert.Equal(0, scores.Get(0).Points);
		Assert.Equal(6, scores.Get(0).Number);
		Assert.Equal(run with { Number = 5 }, scores.Get(1));
		Assert.Equal(900, scores.Best!.Points);
		Assert.Equal(legacy.Best, scores.Get(2));
		LocalScores.Record(db, 1, run with { Points = 900, Good = 42 });
		Assert.Equal(3, LocalScores.Read(db, 0, "港", 1)!.Count);
	}

	[Fact]
	public void ScoresFollowTheSelectedVariantAndBackKeepsTheSelection() {
		using var lua = new Lua();
		lua["modules"] = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../Quest/Skin/System/Matsuri/Modules"));
		lua.DoString("""
			package.path = modules.."/Lib/?.lua;"..package.path
			local ui = require("harbor")
			ui.load,ui.sound,ui.sprite = function() end,function() end,function() end
			function ui.text(value) seen[value]=true end
			fps = {ms=0,deltaTime=.001}
			INPUT = {CabinetClick=function() return pixel end, KeyboardPressed=function(_,k) return k==key end,
			         Pressed=function() return false end, EnableSongScroll=function() end}
			function press(k,x,y)
			    key,pixel = k,x and 1+y*1280+x or 0
			    update()
			end
			function IsSongsEnumDone() return true end
			function GenerateSongListSettings() return {SetMandatoryDifficultyList=function() end} end
			local root = {IsSong=true,SongTitle="港",VariantCount=2}
			function root:Variant(i)
			    local chart = {Level=i+1}
			    function chart:GetLocalScores(save)
			        assert(save==0)
			        return {Count=i*6, PlayCount=6, Best={Points=1000}, Get=function(_,n)
			            return {Number=6-n,Points=1000-n,Good=9,Ok=2,Miss=1,Combo=6,Rolls=0,Clear=-1}
			        end}
			    end
			    return {GetChart=function(_,d) if d==3 then return chart end end,
			            MountIfNotLocked=function(_,d) assert(i==1 and d==3); return true end}
			end
			function RequestSongList() return {PageCount=1,PageIndex=0,GetSongNodeAtOffset=function() return root end} end
			function Exit(dest) played=dest end
			function check(value)
			    seen={}
			    require("localscores").draw("港",{label="Hard",level=2})
			    assert(seen[value])
			end
			""");
		lua.DoFile(Path.Combine((string)lua["modules"], "Stages/songs/Script.lua"));
		lua.DoString("""
			activate()
			press(nil,1110,625); check("No scores yet")
			press(nil,1075,620)
			press(nil,820,367)
			press("Return"); press("RightArrow"); press("RightArrow"); press("Return")
			check("Play 6")
			press("DownArrow"); check("-1")
			press(nil,510,628); check("Play 1")
			press("Escape")
			press(nil,764,625); assert(played=="play")
			""");
	}
}
