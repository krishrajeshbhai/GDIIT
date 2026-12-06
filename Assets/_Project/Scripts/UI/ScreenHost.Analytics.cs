using System;
using System.Linq;
using FitBeasts.Core;
using FitBeasts.Platform;
using UnityEngine;
using UnityEngine.UI;
using static FitBeasts.UI.UiKit;

namespace FitBeasts.UI
{
    /// <summary>Milestone 9: activity dashboard from saved records, plus CSV / JSON / PDF exports.</summary>
    public sealed partial class ScreenHost
    {
        private void Analytics()
        {
            var d = P.Data; var m = Metrics.From(d, DateTime.Now);
            if (m.Encounters == 0 && m.BattlesTotal == 0) Empty("No activity yet. Your stats appear here after your first encounter.");
            Tiles(("Encounters", $"{m.Completed}/{m.Encounters}"), ("Success", $"{m.SuccessRate * 100:0}%"), ("Valid reps", m.ValidReps.ToString()));
            Tiles(("Level", m.Level.ToString()), ("XP", m.Xp.ToString()), ("Captured", $"{m.Captured} ({m.SpeciesDiscovered} sp.)"));
            Tiles(("Vitalis +", m.VitalisEarned.ToString()), ("Vitalis -", m.VitalisSpent.ToString()), ("Evolutions", m.Evolutions.ToString()));
            Tiles(("Battles won", $"{m.BattlesWon}/{m.BattlesTotal}"), ("Walked", $"{m.DistanceKm:0.00} km"), ("Avg win time", $"{m.AvgCompletedDurationSec:0}s"));

            Section($"LAST 7 DAYS  ({m.RepsThisWeek} reps, {m.EncountersThisWeek} encounters this week)");
            int max = Mathf.Max(1, m.Last7Days.Max(x => x.reps));
            var chart = CardPanel(_content, 360); var row = Horizontal(chart.transform, 14); Size(row.gameObject, 300); row.GetComponent<HorizontalLayoutGroup>().childForceExpandHeight = true;
            foreach (var (day, reps, enc) in m.Last7Days)
            {
                var col = Vertical(row, 4); col.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.LowerCenter;
                Size(Label(col, reps > 0 ? reps.ToString() : "", 24, TextCol, TextAnchor.LowerCenter).gameObject, 30);
                Size(Img(col, "Bar", reps > 0 ? Vitalis : new Color(1, 1, 1, .08f)).gameObject, 8 + 200f * reps / max);
                Size(Label(col, day, 24, Dim, TextAnchor.UpperCenter).gameObject, 30);
            }

            Section("REPS BY EXERCISE");
            if (m.RepsByExercise.Count == 0) Empty("No reps recorded yet.");
            int tot = Mathf.Max(1, m.RepsByExercise.Values.Sum());
            foreach (var kv in m.RepsByExercise.OrderByDescending(k => k.Value))
            {
                var c = CardPanel(_content, 130); Size(Label(c.transform, $"{(Enum.TryParse<FitBeasts.Exercises.ExerciseType>(kv.Key, out var t) ? ContentDb.Pretty(t) : kv.Key)}   {kv.Value} reps ({kv.Value * 100 / tot}%)", 32, TextCol).gameObject, 44);
                Bar(c.transform, kv.Value / (float)tot, Gold, 18);
            }

            Section("EXPORT YOUR DATA");
            Size(Label(_content, "Saved to Downloads/FitBeasts and opened in the share sheet. All three formats contain the same records.", 28, Dim).gameObject, 80);
            var ex = Horizontal(_content, 16); Size(ex.gameObject, 120);
            Btn(ex, "CSV", Vitalis, () => Export("history", "csv", "text/csv", System.Text.Encoding.UTF8.GetBytes(Exporter.Csv(d, d.encounters))), 120, 40);
            Btn(ex, "JSON", Vitalis, () => Export("history", "json", "application/json", System.Text.Encoding.UTF8.GetBytes(Exporter.Json(d, d.encounters, true))), 120, 40);
            Btn(ex, "PDF", Vitalis, () => Export("history", "pdf", "application/pdf", Exporter.Pdf(d, d.encounters, "FitBeasts GO - Full activity history")), 120, 40);
            Size(Label(_content, "Tip: tap any encounter in Trainer > history to export just that one.", 26, Dim).gameObject, 60);
        }

        private void Tiles(params (string label, string value)[] items)
        {
            var row = Horizontal(_content, 16); Size(row.gameObject, 170);
            foreach (var (label, value) in items)
            {
                var c = Img(row, "Tile", Card); var v = c.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(16, 16, 18, 18); v.childControlHeight = v.childControlWidth = true; v.childForceExpandHeight = false;
                Size(Label(c.transform, value, 44, TextCol, TextAnchor.MiddleCenter, true).gameObject, 70); Size(Label(c.transform, label, 26, Dim, TextAnchor.MiddleCenter).gameObject, 40);
            }
        }

        private void Export(string kind, string ext, string mime, byte[] bytes)
        {
            string where = ShareService.Save(Exporter.FileName(kind, ext, DateTime.Now), mime, bytes, true, out var err);
            Toast(where != null ? "Saved: " + where : "Export failed: " + err);
        }

        private void ExportSingle(EncounterRecord e)
        {
            var d = P.Data; var one = new[] { e };
            Dialog(_canvas.transform, "Export this encounter", $"{e.creatureId.ToUpper()} - {e.exercise}, {e.validReps}/{e.targetReps} reps, {e.status}.\nChoose PDF for a printable summary, or CSV from the Stats screen.", "PDF",
                () => Export("encounter_" + e.id.Substring(0, 8), "pdf", "application/pdf", Exporter.Pdf(d, one, "FitBeasts GO - Encounter " + e.id.Substring(0, 8))), "Cancel");
        }
    }
}
