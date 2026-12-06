using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using UnityEngine;

namespace FitBeasts.Core
{
    /// <summary>Dashboard metrics. Every number is computed from saved records at read time: nothing is stored twice or estimated.</summary>
    public sealed class Metrics
    {
        public int Encounters, Completed, Failed, Attempts, ValidReps, InvalidReps, Level, Xp, VitalisEarned, VitalisSpent, VitalisBalance;
        public int Captured, SpeciesDiscovered, Evolutions, BattlesWon, BattlesTotal;
        public float DistanceKm, SuccessRate, AvgCompletedDurationSec;
        public Dictionary<string, int> RepsByExercise = new Dictionary<string, int>();
        public List<(string day, int reps, int encounters)> Last7Days = new List<(string, int, int)>();
        public int RepsThisWeek, EncountersThisWeek;

        public static Metrics From(SaveData d, DateTime now)
        {
            var m = new Metrics
            {
                Encounters = d.encounters.Count, Completed = d.encounters.Count(e => e.status == EncounterStatus.Success),
                Attempts = d.encounters.Sum(e => Math.Max(1, e.attempts)), ValidReps = d.encounters.Sum(e => e.validReps), InvalidReps = d.encounters.Sum(e => e.invalidReps),
                Level = ProgressionService.LevelForXp(d.xp), Xp = d.xp, VitalisEarned = d.vitalisTx.Where(t => t.amount > 0).Sum(t => t.amount),
                VitalisSpent = -d.vitalisTx.Where(t => t.amount < 0).Sum(t => t.amount), VitalisBalance = d.vitalis,
                Captured = d.creatures.Count, SpeciesDiscovered = d.creatures.Select(c => c.creatureId).Distinct().Count(), Evolutions = d.evolutions.Count,
                BattlesWon = d.battles.Count(b => b.won), BattlesTotal = d.battles.Count, DistanceKm = d.totalDistanceM / 1000f,
            };
            m.Failed = m.Encounters - m.Completed;
            m.SuccessRate = m.Encounters == 0 ? 0 : m.Completed / (float)m.Encounters;
            var done = d.encounters.Where(e => e.status == EncounterStatus.Success).ToList();
            m.AvgCompletedDurationSec = done.Count == 0 ? 0 : done.Average(e => e.durationSec);
            foreach (var g in d.encounters.GroupBy(e => e.exercise ?? "?")) m.RepsByExercise[g.Key] = g.Sum(e => e.validReps);
            for (int i = 6; i >= 0; i--)
            {
                var day = now.Date.AddDays(-i); string key = day.ToString("yyyy-MM-dd");
                var es = d.encounters.Where(e => Local(e.endUnix).ToString("yyyy-MM-dd") == key).ToList();
                m.Last7Days.Add((day.ToString("ddd"), es.Sum(e => e.validReps), es.Count));
            }
            var ws = Missions.WeekStart(now); var wk = d.encounters.Where(e => Local(e.endUnix) >= ws && Local(e.endUnix) < ws.AddDays(7)).ToList();
            m.RepsThisWeek = wk.Sum(e => e.validReps); m.EncountersThisWeek = wk.Count;
            return m;
        }
        public static DateTime Local(long unix) => DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime().DateTime;
    }

    /// <summary>CSV / JSON / PDF exports of the same records. Includes the schema version; works offline.</summary>
    public static class Exporter
    {
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static readonly string[] Columns = { "encounter_id", "player_id", "creature_id", "region", "point_id", "exercise", "target_reps", "valid_reps", "invalid_reps", "attempts", "duration_sec", "status", "xp_awarded", "vitalis_awarded", "captured", "start_utc", "end_utc", "schema_version" };

        static string Iso(long unix) => DateTimeOffset.FromUnixTimeSeconds(unix).UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", Inv);
        static string Esc(string s) { s ??= ""; return s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s; }

        public static string[] Row(SaveData d, EncounterRecord e) => new[]
        {
            e.id, d.playerId, e.creatureId, e.region ?? "", e.pointId ?? "", e.exercise, e.targetReps.ToString(Inv), e.validReps.ToString(Inv), e.invalidReps.ToString(Inv),
            e.attempts.ToString(Inv), e.durationSec.ToString("0.0", Inv), e.status.ToString(), e.xpAwarded.ToString(Inv), e.vitalisAwarded.ToString(Inv),
            (e.status == EncounterStatus.Success && d.claimedEncounterIds.Contains(e.id)) ? "yes" : "no", Iso(e.startUnix), Iso(e.endUnix), e.schemaVersion.ToString(Inv)
        };

        public static string Csv(SaveData d, IEnumerable<EncounterRecord> rows)
        {
            var sb = new StringBuilder(); sb.AppendLine(string.Join(",", Columns));
            foreach (var e in rows) sb.AppendLine(string.Join(",", Row(d, e).Select(Esc)));
            return sb.ToString();
        }

        [Serializable] class JsonExport { public string app = "FitBeasts GO"; public int schemaVersion; public string exportedUtc, playerId; public int encounterCount; public EncounterRecord[] encounters; public EvolutionRecord[] evolutions; public BattleRecord[] battles; public float totalDistanceM; }
        public static string Json(SaveData d, IEnumerable<EncounterRecord> rows, bool full)
        {
            var list = rows.ToArray();
            return JsonUtility.ToJson(new JsonExport { schemaVersion = SaveData.CurrentSchema, exportedUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", Inv), playerId = d.playerId, encounterCount = list.Length, encounters = list,
                evolutions = full ? d.evolutions.ToArray() : new EvolutionRecord[0], battles = full ? d.battles.ToArray() : new BattleRecord[0], totalDistanceM = full ? d.totalDistanceM : 0 }, true);
        }

        public static byte[] Pdf(SaveData d, IEnumerable<EncounterRecord> rows, string title)
        {
            var list = rows.ToList(); var m = Metrics.From(d, DateTime.Now); var lines = new List<string>
            {
                title, $"Exported {DateTime.Now:yyyy-MM-dd HH:mm}  |  schema v{SaveData.CurrentSchema}  |  player {d.playerId.Substring(0, 8)}", "",
                $"Encounters: {list.Count}   Completed: {list.Count(e => e.status == EncounterStatus.Success)}   Valid reps: {list.Sum(e => e.validReps)}   Invalid reps: {list.Sum(e => e.invalidReps)}",
                $"Trainer level {m.Level}   XP {m.Xp}   Vitalis earned {m.VitalisEarned}   spent {m.VitalisSpent}   Distance {m.DistanceKm:0.00} km", "",
                "Date (UTC)          Creature   Exercise      Reps  Bad  Tries  Secs  Status    XP  Vit", new string('-', 92)
            };
            foreach (var e in list)
                lines.Add($"{Iso(e.endUnix).Replace("T", " ").TrimEnd('Z'),-19} {Trim(e.creatureId, 10),-10} {Trim(e.exercise, 13),-13} {e.validReps,4}/{e.targetReps,-3}{e.invalidReps,4} {e.attempts,5} {e.durationSec,5:0} {e.status,-9} {e.xpAwarded,3} {e.vitalisAwarded,4}");
            if (list.Count == 0) lines.Add("No encounters recorded yet.");
            lines.Add(""); lines.Add("Rep counts come only from on-device pose tracking. No video or images are stored.");
            return PdfWriter.TextDocument(lines);
        }
        static string Trim(string s, int n) => string.IsNullOrEmpty(s) ? "" : s.Length <= n ? s : s.Substring(0, n);

        public static string FileName(string kind, string ext, DateTime now) => $"FitBeasts_{kind}_{now:yyyyMMdd_HHmmss}.{ext}";
    }

    /// <summary>Minimal dependency-free PDF (PDF 1.4, Courier, A4, auto pagination). Enough for printable history reports.</summary>
    public static class PdfWriter
    {
        public const int LinesPerPage = 60;
        public static byte[] TextDocument(IList<string> lines)
        {
            var pages = new List<List<string>>(); for (int i = 0; i < Math.Max(1, lines.Count); i += LinesPerPage) pages.Add(lines.Skip(i).Take(LinesPerPage).ToList());
            var objs = new List<string>(); int n = pages.Count;
            objs.Add("<< /Type /Catalog /Pages 2 0 R >>");
            objs.Add("<< /Type /Pages /Kids [" + string.Join(" ", Enumerable.Range(0, n).Select(i => (4 + i * 2) + " 0 R")) + "] /Count " + n + " >>");
            objs.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Courier >>");
            foreach (var pg in pages)
            {
                var sb = new StringBuilder("BT /F1 8 Tf 11 TL 36 806 Td\n");
                for (int i = 0; i < pg.Count; i++) sb.Append(i == 0 && pg == pages[0] ? "/F1 12 Tf " : i == 1 && pg == pages[0] ? "/F1 8 Tf " : "").Append('(').Append(Escape(pg[i])).Append(") Tj T*\n");
                sb.Append("ET"); string content = sb.ToString();
                objs.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents {objs.Count + 2} 0 R >>");
                objs.Add($"<< /Length {Encoding.ASCII.GetByteCount(content)} >>\nstream\n{content}\nendstream");
            }
            var outp = new StringBuilder("%PDF-1.4\n"); var offsets = new List<int>();
            for (int i = 0; i < objs.Count; i++) { offsets.Add(Encoding.ASCII.GetByteCount(outp.ToString())); outp.Append(i + 1).Append(" 0 obj\n").Append(objs[i]).Append("\nendobj\n"); }
            int xref = Encoding.ASCII.GetByteCount(outp.ToString());
            outp.Append("xref\n0 ").Append(objs.Count + 1).Append("\n0000000000 65535 f \n");
            foreach (var o in offsets) outp.Append(o.ToString("D10")).Append(" 00000 n \n");
            outp.Append("trailer\n<< /Size ").Append(objs.Count + 1).Append(" /Root 1 0 R >>\nstartxref\n").Append(xref).Append("\n%%EOF\n");
            return Encoding.ASCII.GetBytes(outp.ToString());
        }
        static string Escape(string s) { var sb = new StringBuilder(); foreach (char c in s ?? "") { if (c == '(' || c == ')' || c == '\\') sb.Append('\\').Append(c); else sb.Append(c < 32 || c > 126 ? '?' : c); } return sb.ToString(); }
    }
}
