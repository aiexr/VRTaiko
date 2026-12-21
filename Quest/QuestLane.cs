using System.Runtime.InteropServices;

namespace OpenTaiko.Android;

// Shared with LaneNote in Drum.hpp. Use the positions already calculated by
// OpenTaiko so BPM changes, branches and note speed follow the same clock.
[StructLayout(LayoutKind.Sequential)]
internal struct LaneNote {
	public int Offset, End, Kind;

	public static int Capture(CTja chart, LaneNote[] notes) {
		int count = 0;
		foreach (var chip in chart.listNoteChip) {
			if (!chip.bVisible || !chip.bShow || !chip.bShowSudden || NotesManager.IsRollEnd(chip)
				|| NotesManager.IsADLIB(chip) || chip.bHit && !NotesManager.IsRoll(chip)) continue;
			int x = chip.nHorizontalChipDistance;
			bool roll = NotesManager.IsGenericRoll(chip);
			int end = roll ? chip.end.nHorizontalChipDistance : x;
			if (x > 1250 || end < -100) continue;
			int kind = NotesManager.IsRoll(chip) ? (NotesManager.IsBigRollTaiko(chip, EGameType.Taiko) ? 6 : 5)
				: NotesManager.IsGenericBalloon(chip) ? 7 : NotesManager.IsMine(chip) ? 8
				: NotesManager.NoteTextureColumn(chip, EGameType.Taiko);
			notes[count++] = new() { Offset = x, End = end, Kind = kind };
			if (count == notes.Length) break;
		}
		return count;
	}
}
