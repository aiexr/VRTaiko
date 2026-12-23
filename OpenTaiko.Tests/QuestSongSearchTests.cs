using System;
using System.IO;
using System.Runtime.CompilerServices;
using NLua;
using Xunit;

namespace OpenTaiko.Tests;

[Collection("tja")]
public sealed class QuestSongSearchTests : IClassFixture<OpenTaikoTests.TjaFixture> {
	[Theory]
	[InlineData("東京", "toukyou")]
	[InlineData("東京", "tokyo")]
	[InlineData("ハッピー", "happi")]
	[InlineData("きょう", "kyo")]
	public void AcceptsRomaji(string name, string query) =>
		Assert.Contains(query, Romaji.Aliases(name));

	[Fact]
	public void FolderAndCollectionSearchKeepCoursesOnTheSameChart() {
		var original = OpenTaiko.SongManager;
		var database = typeof(OpenTaiko).GetProperty(nameof(OpenTaiko.Databases))!;
		var previousDb = OpenTaiko.Databases;
		var previousSave = OpenTaiko.SaveFileInstances[0];
		// Song nodes read unlock state on construction. Keep this fixture independent of SQLite.
		var unlocks = (DBSongUnlockables)RuntimeHelpers.GetUninitializedObject(typeof(DBSongUnlockables));
		unlocks.data = new();
		try {
			database.SetValue(null, new Databases { DBSongUnlockables = unlocks });
			OpenTaiko.SaveFileInstances[0] = new SaveFile();
			OpenTaiko.SongManager = new CSongManager();
			CSongListNode Chart(string title, string? version = null) {
				var song = new CSongListNode { nodeType = CSongListNode.ENodeType.SCORE };
				song.ldTitle.SetString("default", title);
				Array.Fill(song.nLevel, -1);
				song.nLevel[0] = 1;
				song.score[0] = new CScore();
				song.score[0]!.ChartInfo.ArtistName = "Day Break";
				song.score[0]!.ChartInfo.strBGMFileName = title + ".ogg";
				if (version != null) song.customMetadataGScope["OsuVersion"] = version;
				else {
					song.nLevel[3] = 8;
					song.score[3] = song.score[0];
				}
				return song;
			}
			var folder = new CSongListNode { nodeType = CSongListNode.ENodeType.BOX,
				childrenList = [Chart("東京", "Dawn"), Chart("東京", "Sunset")] };
			OpenTaiko.SongManager.listSongRoot.AddRange([folder, Chart("Harbor")]);
			var list = new LuaSongList(new LuaSongListSettings { GroupBySong = true, AppendMainRandomBox = false,
				AppendSubRandomBoxes = false, SubBackBoxFrequency = 0, FlattenOpenedFolders = false });
			var search = list.CreateSearch(null);
			var tokyo = Assert.Single(search.Find("suNs  DAY tok"));
			Assert.False(search.Matches(tokyo.Variant(0), 0));
			Assert.True(search.Matches(tokyo.Variant(1), 0));
			Assert.Empty(search.Find("dawn sunset"));
			Assert.Same(tokyo, Assert.Single(search.Find("東京")));
			var harbor = Assert.Single(search.Find("  oni   HARb  "));
			Assert.False(search.Matches(harbor, 0));
			Assert.True(search.Matches(harbor, 3));
			Assert.Empty(search.Find("oni easy"));
			Assert.Empty(list.CreateSearch([harbor]).Find("tokyo"));
			Assert.True(list.OpenFolder());
			Assert.Empty(list.CreateSearch(null).Find("Harbor"));
			Assert.True(list.CloseFolder());
			Assert.Equal(0, list.PageIndex);
		} finally {
			OpenTaiko.SongManager = original;
			OpenTaiko.SaveFileInstances[0] = previousSave;
			database.SetValue(null, previousDb);
		}
	}

	[Fact]
	public void FilteredPlayUsesTheMatchingCourseAndBackRestoresLibrary() {
		using var lua = new Lua();
		string modules = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../Quest/Skin/System/Matsuri/Modules"));
		lua["modules"] = modules;
		lua.DoString("""
			package.path = modules.."/Lib/?.lua;"..package.path
			local ui = require("harbor")
			ui.load,ui.sound = function() end,function() end
			fps = {ms=0,deltaTime=.001}
			INPUT = {CabinetClick=function() return pixel end, KeyboardPressed=function(_,k) return k==key end,
			         Pressed=function() return false end, EnableSongScroll=function() end}
			function press(k,x,y)
			    key,pixel = k,x and 1+y*1280+x or 0
			    update()
			end
			function IsSongsEnumDone() return true end
			function GenerateSongListSettings() return {SetMandatoryDifficultyList=function() end} end
			local function song(title)
			    local s={IsSong=true,SongTitle=title,UniqueId=title,VariantCount=1}
			    function s:Variant() return self end
			    function s:GetChart(d) if d==0 or d==3 then return {Level=d+1} end end
			    function s:MountIfNotLocked(id) played=title..id; return true end
			    return s
			end
			local first,second=song("A"),song("B")
			local index={Ready=true}
			function index:Find(q) self.query=q; return {Count=1,[0]=second} end
			function index:Matches(source,d) return self.query=="Q" and d==3 and source==second end
			function RequestSongList()
			    return {PageCount=1,PageIndex=0,GetSongNodeAtOffset=function() return first end,
			        CreateSearch=function(_,collection) assert(not collection); return index end}
			end
			function Exit(dest) assert(dest=="play") end
			""");
		lua.DoFile(Path.Combine(modules, "Stages/songs/Script.lua"));
		lua.DoString("""
			activate()
			press("LeftArrow"); press("LeftArrow"); press("Return")
			press("Return") -- Q
			press(nil,1100,82) -- Done
			press(nil,1057,64); press(nil,916,82); press("Escape") -- cancel an edit
			press(nil,808,625)
			assert(played=="B3")
			activate(); press("Escape")
			press(nil,808,625)
			assert(played=="A0")
			""");
	}

	[Fact]
	public void KeyboardSupportsPointerAndStickWithoutApplyingEmptyResults() {
		using var lua = new Lua();
		lua["modules"] = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../Quest/Skin/System/Matsuri/Modules"));
		lua.DoString("""
			package.path = modules.."/Lib/?.lua;"..package.path
			local ui = require("harbor")
			local keyboard = require("songsearch")
			local dx,dy,confirm,cancel
			ui.sound = function() end
			ui.axis = function(horizontal) return horizontal and dx or dy end
			ui.confirm = function() return confirm end
			ui.cancel = function() return cancel end
			local index = {Ready=false,Find=function(self,q) self.query=q; return {Count=q=="W/" and 0 or 2} end}
			keyboard.open(index,"",0)
			dx,dy=1,0
			keyboard.update()
			dx,confirm=0,true
			keyboard.update()
			assert(not index.query)
			index.Ready,confirm=true,false
			keyboard.update()
			assert(index.query=="W")
			keyboard.update(225,634)
			keyboard.update(970,450)
			assert(index.query=="W/" and not keyboard.update(1100,82))
			keyboard.update(1055,634)
			assert(index.query=="W")
			keyboard.update(1134,174)
			local action,text,list,cursor=keyboard.update(640,174)
			assert(action=="apply" and text=="W" and list.Count==2 and cursor==1)
			keyboard.update(916,82)
			assert(keyboard.update(1100,82)=="clear")
			cancel=true
			assert(keyboard.update()=="cancel")
			keyboard.close()
			""");
	}
}
