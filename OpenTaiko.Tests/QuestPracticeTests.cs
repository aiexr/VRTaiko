using System;
using System.IO;
using NLua;
using OpenTaiko;
using Xunit;

namespace OpenTaikoTests;

public class QuestPracticeTests {
	[Fact]
	public void DisplayChoicesUseSupportedRatesAndRejectFailedRequests() {
		Assert.Null(CConfigOptionBuilder.RefreshRateChoice([], 90, _ => true));
		float requested = -1;
		var option = CConfigOptionBuilder.RefreshRateChoice([90, 72, 80, 90], 120, rate => {
			requested = rate;
			return rate != 80;
		})!;
		Assert.Equal(new[] { "Auto", "72 Hz", "80 Hz", "90 Hz" }, option.Choices);
		Assert.Equal("Auto", option.Display());
		option.SetIndex(1);
		Assert.Equal(72, requested);
		option.SetIndex(2);
		Assert.Equal(80, requested);
		Assert.Equal("72 Hz", option.Display());
		option.SetIndex(0);
		Assert.Equal(0, requested);
	}

	[Fact]
	public void DisplayRowAcceptsStickAndLaserAtTheSamePosition() {
		string modules = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
			"../../../../Quest/Skin/System/Matsuri/Modules"));
		using var lua = new Lua();
		lua["modules"] = modules;
		float requested = -1;
		lua["rate"] = CConfigOptionBuilder.RefreshRateChoice([72, 80, 90, 120], 90, hz => {
			requested = hz;
			return true;
		});
		lua.DoString("""
			package.path = modules.."/Lib/?.lua;"..package.path
			local ui = require("harbor")
			ui.load, ui.sound, ui.backdrop, ui.sprite, ui.text = function() end,function() end,function() end,function() end,function() end
			function ui.row(x,y,w,name,active,value)
			    if name=="Refresh rate" then rateY=y; shown=value end
			end
			LANG = {GetString=function(_,k) return k end}
			INPUT = {KeyboardPressed=function(_,k) return key==k end,Pressed=function() return false end,
			         CabinetClick=function() return pixel or 0 end}
			""");
		lua.DoFile(Path.Combine(modules, "ROActivities/config_ui/Script.lua"));
		lua.DoString("""
			activate({Options={Count=2,[0]={Name="Import .osz",Kind="Action"},[1]=rate}})
			draw()
			assert(shown=="<  90 Hz  >")
			pixel=rateY*1280+646
			update()
			draw()
			assert(shown=="<  120 Hz  >")
			""");
		Assert.Equal(120, requested);
		lua.DoString("pixel=0; key='RightArrow'; update()");
		Assert.Equal(0, requested);
		lua.DoString("key='LeftArrow'; update()");
		Assert.Equal(120, requested);
	}

	[Fact]
	public void ScrollSpeedPersistsPerDifficultyUntilReplacedForAllCharts() {
		string path = Path.GetTempFileName();
		try {
			var settings = new NoteSpeeds(path);
			Assert.True(settings.Save("track/1", 120, false));
			settings = new NoteSpeeds(path);
			Assert.Equal(120, settings.Get("track/1", 100));
			Assert.Equal(100, settings.Get("track/0", 100));
			Assert.True(settings.Save("track/0", 80, true));
			settings = new NoteSpeeds(path);
			Assert.Equal(80, settings.Get("track/1", 100));
			Assert.Equal(80, settings.Get("another/1", 100));
			Assert.True(settings.Save("track/0", 300, false));
			Assert.Equal(250, settings.Get("track/0", 100));
		} finally {
			File.Delete(path);
		}
	}

	[Fact]
	public void TitleKeepsHitPointWhenSwitchingViews() {
		string modules = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
			"../../../../Quest/Skin/System/Matsuri/Modules"));
		using var lua = new Lua();
		lua["modules"] = modules;
		lua.DoString("""
			package.path = modules.."/Lib/?.lua;"..package.path
			local ui = require("harbor")
			ui.sound = function() end
			CONFIG = {ArcadeMode=true,HorizontalTrack=false,HitAhead=false}
			INPUT = {CabinetClick=function() return pixel or 0 end, KeyboardPressed=function(_,k) return k==key end,Pressed=function() return false end}
			function press(k) key=k; update() end
			""");
		lua.DoFile(Path.Combine(modules, "Stages/_title/Script.lua"));
		lua.DoString("""
			press("UpArrow")
			press("Return")
			assert(not CONFIG.ArcadeMode and not CONFIG.HorizontalTrack and not CONFIG.HitAhead)
			press("DownArrow")
			press("DownArrow")
			press("RightArrow")
			assert(CONFIG.HitAhead)
			press("UpArrow")
			press("Return")
			assert(CONFIG.HorizontalTrack)
			press("DownArrow")
			press("UpArrow")
			press("Return")
			assert(not CONFIG.HorizontalTrack and CONFIG.HitAhead)
			""");
	}

	[Fact]
	public void PracticeSpeedDoesNotOverwritePlayerSpeed() {
		var config = new CConfigIni { nSongSpeed = 22 };
		config.Practice = new(14000, 80);
		Assert.Equal(.8, config.SongPlaybackSpeed);
		Assert.Equal(22, config.nSongSpeed);
		config.Practice = null;
		Assert.Equal(1.1, config.SongPlaybackSpeed);
	}

	[Fact]
	public void SeekAndSpeedUseTheSelectedChartsAudioAndReleaseThePreview() {
		string modules = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory,
			"../../../../Quest/Skin/System/Matsuri/Modules"));
		using var lua = new Lua();
		lua["modules"] = modules;
		lua.DoString("""
			package.path = modules.."/Lib/?.lua;"..package.path
			local ui = require("harbor")
			ui.load, ui.sound = function() end, function() end
			fps = {ms=0,deltaTime=.016}
			INPUT = {CabinetClick=function() return pixel or 0 end, KeyboardPressed=function(_,k) return key==k end,Pressed=function() return false end}
			function press(k)
			    fps.ms = fps.ms + 500
			    key = k
			    update()
			end
			function IsSongsEnumDone() return true end
			function GenerateSongListSettings() return {SetMandatoryDifficultyList=function() end} end
			local song = {IsSong=true,VariantCount=1}
			function song:Variant() return self end
			function song:GetChart(d)
			    if d<2 then return {Level=2,AudioPath="audio"..d} end
			end
			function song:MountPractice(d,start,speed)
			    assert(d==1 and start==1000 and speed==95)
			    practiced=true
			    return true
			end
			function song:MountIfNotLocked(d)
			    assert(d==1)
			    played=true
			    return true
			end
			function RequestSongList()
			    return {PageCount=1, PageIndex=0,
			        GetFavorites=function() favorites=true; return {Count=0} end,
			        GetRecentlyPlayed=function() recent=true; return {Count=1,[0]=song} end,
			        GetSongNodeAtOffset=function() return song end}
			end
			function Exit(destination) assert(destination=="play") end
			SOUND = {}
			function SOUND:CreatePreviewFromAbsolutePath(path)
			    assert(path=="audio1")
			    local sound={Loaded=true,DurationMs=30000}
			    function sound:Stop() self.playing=false end
			    function sound:Play() self.playing=true end
			    function sound:SetSpeed(rate) self.rate=rate end
			    function sound:SetTimestampMs(ms)
			        assert(self.playing)
			        position=ms*self.rate
			    end
			    function sound:Dispose() assert(not self.playing); closed=true end
			    return sound
			end
			""");
		lua.DoFile(Path.Combine(modules, "Stages/songs/Script.lua"));
		lua.DoString("""
			activate()
			press("DownArrow")
			press("RightArrow")
			press("Return")
			press("DownArrow")
			press("Return")
			press("RightArrow")
			press("DownArrow")
			press("LeftArrow")
			assert(math.abs(position-1000) < .001)
			press("Return")
			press("Return")
			assert(practiced and closed and not played)
			activate()
			press("Return")
			press("DownArrow")
			press("Return")
			closed=false
			press("Escape")
			assert(closed)
			press("UpArrow")
			press("Return")
			assert(played)
			function tap(x,y)
			    pixel=1+y*1280+x
			    press(nil)
			    pixel=0
			end
			activate()
			tap(640,64)
			assert(favorites and not recent)
			tap(978,64)
			assert(recent)
			tap(302,64)
			played=false
			tap(808,521)
			tap(316,629)
			assert(played)
			""");
	}
}
