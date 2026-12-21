using System.Diagnostics;
using FDK;

namespace OpenTaiko;

// Thin adapter: builds the in-game pause-menu model (Resume / Restart / Exit) + action dispatch, and drives the
// shared CPopupMenuManager (which renders via the popup_menu ROActivity). Replaces the old CActSelectPopupMenu-based
// implementation; the Pause/Resume/tPlayRetry/tPlayAbort state logic stays in CStagePlayScreenCommon.
internal class CActPlayPauseMenu : CActivity {
	private enum EOrder { Continue, Redoing, Return }
	private List<EOrder> menuActions = new();

	private bool bRetrySelected;
	private Stopwatch sw = new();

	public CActPlayPauseMenu() {
		base.IsDeActivated = true;
	}

	public bool bIsActivePopupMenu => editingSpeed || OpenTaiko.PopupMenuManager.IsActive;

	private LuaROActivityWrapper? speedMenu;
	private NoteSpeeds? speeds;
	private string chart = "";
	private bool editingSpeed, saveFailed;
	private int percent, row;
	public int? ScrollPercent { get; private set; }

	public override void Activate() {
		base.Activate();
		ScrollPercent = null;
		speedMenu = OpenTaiko.ConfigIni.nPlayerCount == 1 ? LuaROActivityWrapper.GetROActivity("note_speed") : null;
		if (speedMenu == null || OpenTaiko.SongMount.rChoosenSong is not { } song) return;
		int difficulty = OpenTaiko.SongMount.nChoosenSongDifficulty[0];
		string id = song.tGetUniqueId();
		if (string.IsNullOrEmpty(id)) id = song.score[difficulty]?.FileInfo.FileAbsolutePath ?? "";
		chart = $"{id}/{difficulty}";
		speeds ??= new NoteSpeeds(Path.Combine(OpenTaiko.strEXEFolder, "NoteSpeeds.json"));
		ScrollPercent = speeds.Get(chart, (OpenTaiko.ConfigIni.nScrollSpeed[0] + 1) * 10);
	}

	public bool OpenNoteSpeed() {
		if (speedMenu == null || ScrollPercent == null) return false;
		editingSpeed = true;
		saveFailed = false;
		row = 0;
		percent = ScrollPercent.Value;
		long now = OpenTaiko.stageGameScreen.GetChartTimeNow(0);
		var preview = OpenTaiko.TJA!.listChip
			.Where(c => c.nChannelNo is >= 17 and <= 20 && c.nSoundTimems >= now)
			.Take(24).Select(c => $"{(long)c.nSoundTimems - now}:{c.nChannelNo - 17}");
		speedMenu.Activate(string.Join(",", preview));
		return true;
	}

	private void UpdateSpeed() {
		bool Pressed(SlimDXKeys.Key key) => OpenTaiko.InputManager.Keyboard.KeyPressed((int)key);
		if (Pressed(SlimDXKeys.Key.Escape) || Pressed(SlimDXKeys.Key.Return) && row != 0) {
			if (!Pressed(SlimDXKeys.Key.Escape)) {
				saveFailed = !speeds!.Save(chart, percent, row == 2);
				if (saveFailed) return;
				ScrollPercent = percent;
			}
			speedMenu!.Deactivate();
			editingSpeed = false;
			OpenTaiko.stageGameScreen.Resume();
			return;
		}
		if (Pressed(SlimDXKeys.Key.UpArrow)) row = (row + 2) % 3;
		if (Pressed(SlimDXKeys.Key.DownArrow) || Pressed(SlimDXKeys.Key.Return)) row = (row + 1) % 3;
		if (Pressed(SlimDXKeys.Key.LeftArrow)) percent = Math.Max(50, percent - 10);
		if (Pressed(SlimDXKeys.Key.RightArrow)) percent = Math.Min(250, percent + 10);
	}

	public void tActivatePopupMenu(EKeyConfigPart einst) {
		this.bRetrySelected = false;
		this.sw.Reset();

		var items = new List<string>();
		menuActions = new List<EOrder>();

		items.Add(CLangManager.LangInstance.GetString("PAUSE_RESUME"));
		menuActions.Add(EOrder.Continue);
		// Restart is unavailable in Dan mode and after a song-jump (matches the original).
		if (OpenTaiko.SongMount.nChoosenSongDifficulty[0] != (int)Difficulty.Dan && !OpenTaiko.SongMount.bIsAfterSongJump) {
			items.Add(CLangManager.LangInstance.GetString("PAUSE_RESTART"));
			menuActions.Add(EOrder.Redoing);
		}
		items.Add(CLangManager.LangInstance.GetString("PAUSE_EXIT"));
		menuActions.Add(EOrder.Return);

		OpenTaiko.PopupMenuManager.Open(
			CLangManager.LangInstance.GetString("PAUSE_TITLE"),
			items.ToArray(), 0, OnDecide, null, escEnabled: false, onUpdateSub: OnUpdateSub);
	}

	public void tDeativatePopupMenu() => OpenTaiko.PopupMenuManager.Close();

	private void OnDecide(int index) {
		if (index < 0 || index >= menuActions.Count) return;
		switch (menuActions[index]) {
			case EOrder.Continue:
				OpenTaiko.stageGameScreen.Resume();
				OpenTaiko.PopupMenuManager.Close();
				break;
			case EOrder.Redoing:
				// Defer the retry: lock input + run the 1.5 s delay in OnUpdateSub (matches the old UpdateSub).
				this.bRetrySelected = true;
				OpenTaiko.PopupMenuManager.LockSelection();
				break;
			case EOrder.Return:
				OpenTaiko.stageGameScreen.tPlayAbort();
				OpenTaiko.PopupMenuManager.Close();
				break;
		}
	}

	private void OnUpdateSub() {
		if (this.bRetrySelected) {
			if (!sw.IsRunning)
				this.sw = Stopwatch.StartNew();
			if (sw.ElapsedMilliseconds > 1500) {
				OpenTaiko.stageGameScreen.tPlayRetry();
				OpenTaiko.PopupMenuManager.Close();
				this.sw.Reset();
				this.bRetrySelected = false;
			}
		}
	}

	public int Update() {
		if (editingSpeed) UpdateSpeed();
		else OpenTaiko.PopupMenuManager.Update();
		return 0;
	}

	public override int Draw() {
		if (editingSpeed) speedMenu!.Draw(percent, row, saveFailed);
		else OpenTaiko.PopupMenuManager.Draw();
		return 0;
	}

	public override void DeActivate() {
		if (editingSpeed) speedMenu!.Deactivate();
		editingSpeed = false;
		if (OpenTaiko.PopupMenuManager.IsActive) OpenTaiko.PopupMenuManager.Close();
		base.DeActivate();
	}
}
