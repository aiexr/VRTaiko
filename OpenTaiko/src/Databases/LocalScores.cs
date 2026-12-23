using System.Diagnostics;
using Microsoft.Data.Sqlite;

namespace OpenTaiko;

// best_plays keeps the winning judgements but merges clear status across runs.
// Only a recorded run can tell us its actual clear, view and note speed.
internal sealed record LocalRun(long Points, long Good, long Ok, long Miss, long Combo, long Rolls,
	long? Clear = null, string? View = null, int? Speed = null, long? Number = null);

internal sealed class LocalScores {
	public long PlayCount { get; private set; }
	public LocalRun? Best { get; private set; }
	private readonly List<LocalRun> runs = new();
	public int Count => runs.Count;
	public LocalRun Get(int index) => runs[index];

	private static void EnsureTable(SqliteConnection db) {
		using var cmd = db.CreateCommand();
		cmd.CommandText = """
			CREATE TABLE IF NOT EXISTS quest_runs (
				RunId INTEGER PRIMARY KEY, PlayId INTEGER NOT NULL REFERENCES best_plays(PlayId) ON DELETE CASCADE,
				Points INTEGER, Good INTEGER, Ok INTEGER, Miss INTEGER, Combo INTEGER, Rolls INTEGER,
				ClearStatus INTEGER, Track TEXT, Speed INTEGER, PlayNumber INTEGER
			);
			CREATE INDEX IF NOT EXISTS quest_runs_play ON quest_runs(PlayId, RunId);
			""";
		cmd.ExecuteNonQuery();
	}

	public static void Record(SqliteConnection db, long playId, LocalRun run) {
		EnsureTable(db);
		using var cmd = db.CreateCommand();
		cmd.CommandText = """
			INSERT INTO quest_runs (PlayId, Points, Good, Ok, Miss, Combo, Rolls, ClearStatus, Track, Speed, PlayNumber)
			SELECT $id, $points, $good, $ok, $miss, $combo, $rolls, $clear, $track, $speed, SUM(b.PlayCount)
			FROM best_plays p JOIN best_plays b USING (ChartUniqueId, ChartDifficulty, SaveId)
			WHERE p.PlayId = $id;
			""";
		cmd.Parameters.AddWithValue("$id", playId);
		cmd.Parameters.AddWithValue("$points", run.Points);
		cmd.Parameters.AddWithValue("$good", run.Good);
		cmd.Parameters.AddWithValue("$ok", run.Ok);
		cmd.Parameters.AddWithValue("$miss", run.Miss);
		cmd.Parameters.AddWithValue("$combo", run.Combo);
		cmd.Parameters.AddWithValue("$rolls", run.Rolls);
		cmd.Parameters.AddWithValue("$clear", run.Clear);
		cmd.Parameters.AddWithValue("$track", run.View);
		cmd.Parameters.AddWithValue("$speed", run.Speed);
		cmd.ExecuteNonQuery();
	}

	public static LocalScores? Read(SqliteConnection db, long save, string chart, int difficulty) {
		try {
			var scores = new LocalScores();
			using var cmd = db.CreateCommand();
			cmd.Parameters.AddWithValue("$save", save);
			cmd.Parameters.AddWithValue("$chart", chart);
			cmd.Parameters.AddWithValue("$diff", difficulty);
			cmd.CommandText = """
				SELECT HighScore, HighScoreGoodCount, HighScoreOkCount, HighScoreBadCount, HighScoreMaxCombo,
				       HighScoreRollCount, SUM(PlayCount) OVER ()
				FROM best_plays WHERE SaveId=$save AND ChartUniqueId=$chart AND ChartDifficulty=$diff
				ORDER BY HighScore DESC, PlayId DESC LIMIT 1;
				""";
			using (var row = cmd.ExecuteReader()) {
				if (!row.Read()) return scores;
				scores.Best = new(row.GetInt64(0), row.GetInt64(1), row.GetInt64(2), row.GetInt64(3), row.GetInt64(4), row.GetInt64(5));
				scores.PlayCount = row.GetInt64(6);
			}
			EnsureTable(db);
			cmd.CommandText = """
				SELECT r.Points, r.Good, r.Ok, r.Miss, r.Combo, r.Rolls, r.ClearStatus, r.Track, r.Speed, r.PlayNumber
				FROM quest_runs r JOIN best_plays b USING (PlayId)
				WHERE b.SaveId=$save AND b.ChartUniqueId=$chart AND b.ChartDifficulty=$diff
				ORDER BY r.RunId DESC LIMIT 50;
				""";
			using var rows = cmd.ExecuteReader();
			while (rows.Read()) {
				var run = new LocalRun(rows.GetInt64(0), rows.GetInt64(1), rows.GetInt64(2), rows.GetInt64(3),
					rows.GetInt64(4), rows.GetInt64(5), rows.GetInt64(6), rows.GetString(7), rows.GetInt32(8), rows.GetInt64(9));
				scores.runs.Add(run);
			}
			if (!scores.runs.Any(r => r.Points == scores.Best.Points)) scores.runs.Add(scores.Best);
			return scores;
		} catch (SqliteException e) {
			Trace.TraceError(e.ToString());
			return null;
		}
	}
}
