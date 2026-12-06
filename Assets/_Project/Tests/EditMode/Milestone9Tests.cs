using System;
using System.IO;
using System.Linq;
using System.Text;
using FitBeasts.Core;
using FitBeasts.Encounters;
using FitBeasts.Exercises;
using NUnit.Framework;
using UnityEngine;

public class AnalyticsExportTests
{
    string _dir;
    [SetUp] public void Up() { _dir = Path.Combine(Path.GetTempPath(), "fb_m9_" + Guid.NewGuid().ToString("N")); }
    [TearDown] public void Down() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }
    ProgressionService New() => new ProgressionService(new SaveStore(Path.Combine(_dir, "s.json")));
    static EncounterRecord Run(CreatureDef d, int reps, int bad = 0) { var s = new EncounterSession(d, 0); s.StartAttempt(0); s.Tick(reps >= d.TargetReps ? 10 : 999, new ExerciseResult { ValidReps = reps, InvalidReps = bad }); return s.BuildRecord(); }

    ProgressionService Seeded()
    {
        var p = New();
        p.CompleteEncounter(Run(ContentDb.Pyro, 10, 2), ContentDb.Pyro);
        p.CompleteEncounter(Run(ContentDb.Aquor, 20), ContentDb.Aquor);
        p.RecordFailed(Run(ContentDb.Terron, 3, 1));
        return p;
    }

    [Test] public void Dashboard_ReconcilesWithRecords()
    {
        var p = Seeded(); var m = Metrics.From(p.Data, DateTime.Now);
        Assert.AreEqual(3, m.Encounters); Assert.AreEqual(2, m.Completed); Assert.AreEqual(1, m.Failed);
        Assert.AreEqual(33, m.ValidReps); Assert.AreEqual(3, m.InvalidReps);
        Assert.AreEqual(p.Vitalis, m.VitalisEarned - m.VitalisSpent);
        Assert.AreEqual(33, m.Last7Days.Sum(d => d.reps)); Assert.AreEqual(10, m.RepsByExercise["Squat"]);
        Assert.AreEqual(2 / 3f, m.SuccessRate, 1e-4);
    }

    [Test] public void Csv_Json_Pdf_ContainSameFacts()
    {
        var p = Seeded(); var d = p.Data;
        var csv = Exporter.Csv(d, d.encounters).Trim().Split('\n');
        Assert.AreEqual(d.encounters.Count + 1, csv.Length); StringAssert.StartsWith("encounter_id,", csv[0]);
        foreach (var e in d.encounters) Assert.IsTrue(csv.Any(l => l.StartsWith(e.id + ",") && l.Contains("," + e.validReps + ",")), "csv row for " + e.id);
        var json = Exporter.Json(d, d.encounters, true);
        foreach (var e in d.encounters) StringAssert.Contains(e.id, json);
        StringAssert.Contains("\"schemaVersion\": " + SaveData.CurrentSchema, json);
        var pdf = Encoding.ASCII.GetString(Exporter.Pdf(d, d.encounters, "History"));
        StringAssert.StartsWith("%PDF-1.4", pdf); StringAssert.EndsWith("%%EOF\n", pdf);
        StringAssert.Contains("Valid reps: 33", pdf);
        foreach (var e in d.encounters) StringAssert.Contains(e.creatureId, pdf);
    }

    [Test] public void Exports_HandleEmpty_AndLargeHistories()
    {
        var d = new SaveData();
        Assert.AreEqual(1, Exporter.Csv(d, d.encounters).Trim().Split('\n').Length);
        StringAssert.Contains("No encounters recorded yet", Encoding.ASCII.GetString(Exporter.Pdf(d, d.encounters, "x")));
        for (int i = 0; i < 500; i++) d.encounters.Add(new EncounterRecord { id = "e" + i, creatureId = "pyro", exercise = "Squat", validReps = 1, endUnix = 1_800_000_000 + i });
        var pdf = Encoding.ASCII.GetString(Exporter.Pdf(d, d.encounters, "big"));
        int pages = pdf.Split(new[] { "/Type /Page " }, StringSplitOptions.None).Length - 1;
        Assert.Greater(pages, 8); StringAssert.Contains("/Count " + pages, pdf);
    }

    [Test] public void Csv_EscapesCommasAndQuotes()
    {
        var d = new SaveData(); d.encounters.Add(new EncounterRecord { id = "a", creatureId = "py,ro", exercise = "Sq\"uat" });
        var row = Exporter.Csv(d, d.encounters).Split('\n')[1];
        StringAssert.Contains("\"py,ro\"", row); StringAssert.Contains("\"Sq\"\"uat\"", row);
    }

    [Test] public void Migration_UpgradesV1Saves_WithoutLosingData()
    {
        string path = Path.Combine(_dir, "old.json"); Directory.CreateDirectory(_dir);
        File.WriteAllText(path, "{\"schemaVersion\":1,\"playerId\":\"abc\",\"xp\":120,\"vitalis\":7,\"creatures\":[{\"instanceId\":\"i1\",\"creatureId\":\"pyro\",\"stage\":1}],\"encounters\":[],\"claimedEncounterIds\":[]}");
        var p = new ProgressionService(new SaveStore(path));
        Assert.AreEqual(SaveData.CurrentSchema, p.Data.schemaVersion); Assert.AreEqual("abc", p.Data.playerId); Assert.AreEqual(120, p.Xp); Assert.AreEqual(1, p.CreatureCount);
        Assert.IsNotNull(p.Data.evolutions); Assert.IsNotNull(p.Data.seenStory); Assert.IsNotNull(p.Data.battles);
    }

    [Test] public void Story_Script_CoversEveryChapter()
    {
        Assert.AreEqual(Missions.Story.Count, StoryScript.Intro.Length); Assert.AreEqual(Missions.Story.Count, StoryScript.Outro.Length);
        Assert.Greater(StoryScript.Prologue.Count, 3);
    }
}

public class TileMathTests
{
    [Test] public void Tile_And_Mercator_AreConsistent()
    {
        double lat = 13.555, lon = 80.025; var (x, y) = FitBeasts.World.TileMath.TileAt(lat, lon, 17);
        var (mx, my) = FitBeasts.World.TileMath.TileCorner(x, y, 17); double s = FitBeasts.World.TileMath.TileSize(17);
        double px = FitBeasts.World.TileMath.MercX(lon), py = FitBeasts.World.TileMath.MercY(lat);
        Assert.That(px, Is.InRange(mx, mx + s)); Assert.That(py, Is.InRange(my - s, my));
        Assert.AreEqual(305.7, s, 0.5);   // z17 tile edge at the equator, metres (Mercator)
        Assert.AreEqual((0, 0), FitBeasts.World.TileMath.TileAt(85, -180, 0));
    }
}

public class SquatWithoutFeetTests
{
    static void Frame(FitBeasts.PoseTracking.PoseFrame f, float kneeDeg, double t)
    {
        // hips at (0.5,0.55); thigh length 0.15; ankles invisible (out of frame)
        for (int i = 0; i < f.Visibility.Length; i++) f.Visibility[i] = 0f;
        float a = kneeDeg * Mathf.Deg2Rad; var hip = new Vector2(0.5f, 0.55f);
        var knee = hip - new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * 0.15f;   // standing (180): knee straight below the hip (image y is down)
        foreach (var (h, k) in new[] { (FitBeasts.PoseTracking.Lm.LHip, FitBeasts.PoseTracking.Lm.LKnee), (FitBeasts.PoseTracking.Lm.RHip, FitBeasts.PoseTracking.Lm.RKnee) })
        { f.Points[h] = hip; f.Points[k] = knee; f.Visibility[h] = f.Visibility[k] = 0.9f; }
        f.Aspect = 1f; f.HasPose = true; f.Timestamp = t;
    }

    [Test] public void Squats_Count_WhenAnklesAreOutOfFrame()
    {
        var d = new SquatDetector(); d.Initialize(new ExerciseConfig { TargetReps = 3, Smoothing = 1f }); var f = new FitBeasts.PoseTracking.PoseFrame(); double t = 0;
        for (int i = 0; i < 15; i++) { Frame(f, 178, t += 0.1); d.ProcessPose(f); }
        Assert.AreEqual(ExerciseState.Standing, d.GetResult().State, "calibrates on hips+knees only");
        for (int rep = 0; rep < 3; rep++)
        {
            foreach (var deg in new[] { 150f, 120f, 95f, 90f, 95f, 120f, 150f, 175f, 178f }) { Frame(f, deg, t += 0.1); d.ProcessPose(f); }
            t += 0.5;
        }
        Assert.AreEqual(3, d.GetResult().ValidReps);
    }
}
