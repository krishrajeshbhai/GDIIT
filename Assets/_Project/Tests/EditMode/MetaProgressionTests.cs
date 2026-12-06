using System;
using System.IO;
using System.Linq;
using FitBeasts.Core;
using FitBeasts.Encounters;
using FitBeasts.Exercises;
using NUnit.Framework;

public class MetaProgressionTests
{
    string _dir;
    [SetUp] public void Up() { _dir = Path.Combine(Path.GetTempPath(), "fb_meta_" + Guid.NewGuid().ToString("N")); }
    [TearDown] public void Down() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }
    ProgressionService New() => new ProgressionService(new SaveStore(Path.Combine(_dir, "save.json")));

    static EncounterRecord Win(int reps = 10) { var s = new EncounterSession(ContentDb.Pyro, 0); s.StartAttempt(0); s.Tick(20, new ExerciseResult { ValidReps = reps }); return s.BuildRecord(); }

    [Test] public void Level_Math() { Assert.AreEqual(1, ProgressionService.LevelForXp(0)); Assert.AreEqual(2, ProgressionService.LevelForXp(100)); Assert.AreEqual(3, ProgressionService.LevelForXp(400)); Assert.AreEqual(400, ProgressionService.XpForLevel(3)); }

    [Test] public void Capture_WritesWalletTransaction_AndSurvivesRestart()
    {
        var p = New(); p.CompleteEncounter(Win(), ContentDb.Pyro);
        Assert.AreEqual(1, p.Data.vitalisTx.Count); Assert.AreEqual(14, p.Data.vitalisTx[0].balanceAfter, "10 + grade A bonus 4");
        Assert.AreEqual(14, New().Vitalis);
    }

    [Test] public void Achievement_NeedsRealProgress_AndClaimsOnce()
    {
        var p = New(); var a = Achievements.All.First(x => x.Id == "first_bond");
        Assert.IsFalse(p.ClaimAchievement(a));
        p.CompleteEncounter(Win(), ContentDb.Pyro);
        Assert.IsTrue(p.ClaimAchievement(a)); Assert.IsFalse(p.ClaimAchievement(a));
        Assert.AreEqual(14 + 5, p.Vitalis); Assert.AreEqual(50 + 25, p.Xp);
        Assert.IsFalse(New().ClaimAchievement(a));
    }

    [Test] public void Daily_ClaimsOncePerDate_AndOnlyWhenComplete()
    {
        var p = New(); var d = DailyChallenge.For(DateTime.Now);
        Assert.IsFalse(p.ClaimDaily(d));
        var rec = Win(d.Target); rec.exercise = d.Label.Key; rec.endUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        p.RecordFailed(new EncounterRecord { id = "x", exercise = d.Label.Key, validReps = d.Target, status = EncounterStatus.TimedOut, endUnix = rec.endUnix });
        Assert.IsTrue(p.ClaimDaily(d)); Assert.IsFalse(p.ClaimDaily(d)); Assert.IsTrue(p.DailyClaimed(d));
        Assert.IsFalse(New().ClaimDaily(d));
    }

    [Test] public void Reset_ClearsEverything() { var p = New(); p.CompleteEncounter(Win(), ContentDb.Pyro); p.ResetAll(); Assert.AreEqual(0, p.CreatureCount); Assert.AreEqual(0, New().Xp); }

    [Test] public void Settings_Persist() { var p = New(); p.Data.settings.sound = false; p.Data.settings.textScale = 1.3f; p.SaveSettings(); var q = New(); Assert.IsFalse(q.Data.settings.sound); Assert.AreEqual(1.3f, q.Data.settings.textScale, 0.001f); }
}

public class EvolutionTests
{
    string _dir;
    [SetUp] public void Up() { _dir = Path.Combine(Path.GetTempPath(), "fb_evo_" + Guid.NewGuid().ToString("N")); }
    [TearDown] public void Down() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }
    ProgressionService New() => new ProgressionService(new SaveStore(Path.Combine(_dir, "save.json")));
    static EncounterRecord Win(CreatureDef d) { var s = new EncounterSession(d, 0); s.StartAttempt(0); s.Tick(20, new ExerciseResult { ValidReps = d.TargetReps }); return s.BuildRecord(); }

    [Test] public void Content_IsConsistent() { Assert.AreEqual(5, ContentDb.All.Length); foreach (var d in ContentDb.All) { Assert.AreEqual(3, d.StageNames.Length); Assert.AreSame(d, ContentDb.ForExercise(d.Exercise)); Assert.AreSame(d, ContentDb.Get(d.Id)); } }

    static EncounterRecord Train(OwnedCreature o, int reps) { var d = ContentDb.Get(o.creatureId); return new EncounterRecord { id = Guid.NewGuid().ToString("N"), mode = "train", trainedInstanceId = o.instanceId, creatureId = o.creatureId, exercise = d.Exercise.ToString(), targetReps = reps, validReps = reps, status = EncounterStatus.Success, endUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds() }; }

    [Test] public void Evolve_IsBlocked_UntilEnoughTrainingReps()
    {
        var p = New(); p.CompleteEncounter(Win(ContentDb.Pyro), ContentDb.Pyro); var o = p.Data.creatures[0];
        Assert.IsNotNull(p.EvolveBlocker(o)); Assert.IsFalse(p.Evolve(o.instanceId)); Assert.AreEqual(1, o.stage);
        Assert.AreEqual(1, p.CompleteTraining(Train(o, 10))); Assert.AreEqual(10, p.Data.creatures[0].bondReps);
    }

    [Test] public void Training_EvolvesAutomatically_AtThreshold_Once_AndCapsAtMax()
    {
        var p = New(); p.CompleteEncounter(Win(ContentDb.Pyro), ContentDb.Pyro); var o = p.Data.creatures[0];
        var rec = Train(o, ProgressionService.BondNeeded(1));
        Assert.AreEqual(2, p.CompleteTraining(rec)); Assert.AreEqual(0, p.CompleteTraining(rec), "same set never pays twice");
        Assert.AreEqual(2, p.CompleteTraining(Train(p.Data.creatures[0], ProgressionService.BondNeeded(2) - 1)));
        Assert.AreEqual(3, p.CompleteTraining(Train(p.Data.creatures[0], 1)));
        Assert.AreEqual(3, p.CompleteTraining(Train(p.Data.creatures[0], 50))); Assert.AreEqual(3, New().Data.creatures[0].stage);
        Assert.AreEqual(2, p.Data.evolutions.Count); Assert.AreEqual(0, p.Vitalis - p.Data.vitalisTx.Sum(t => t.amount), "wallet reconciles with transactions");
    }

    [Test] public void Species_Counting() { var p = New(); p.CompleteEncounter(Win(ContentDb.Pyro), ContentDb.Pyro); p.CompleteEncounter(Win(ContentDb.Pyro), ContentDb.Pyro); p.CompleteEncounter(Win(ContentDb.Aquor), ContentDb.Aquor); Assert.AreEqual(2, p.OwnedSpecies()); Assert.AreEqual(3, p.CreatureCount); }
}

public class DailyRotationTests
{
    [Test] public void Daily_RotatesThroughRealExercises_AndIsDeterministic()
    {
        var seen = new System.Collections.Generic.HashSet<string>();
        for (int i = 0; i < 10; i++)
        {
            var day = new DateTime(2026, 11, 27).AddDays(i); var d = DailyChallenge.For(day);
            Assert.IsTrue(Enum.TryParse<ExerciseType>(d.Label.Key, out _), d.Label.Key);
            Assert.Greater(d.Target, 0); Assert.AreEqual(d.Title, DailyChallenge.For(day).Title);
            seen.Add(d.Label.Key);
        }
        Assert.AreEqual(5, seen.Count);
    }
}

public class IdentityTests
{
    [Test] public void PlayerId_IsStableAcrossLaunches_BeforeAnyReward()
    {
        var dir = Path.Combine(Path.GetTempPath(), "fb_id_" + Guid.NewGuid().ToString("N"));
        try { string f = Path.Combine(dir, "save.json"); var a = new ProgressionService(new SaveStore(f)).Data.playerId; Assert.AreEqual(a, new ProgressionService(new SaveStore(f)).Data.playerId); }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}

public class PoseOrientationTests
{
    // Back camera, portrait: sensor image is landscape. A point at the TOP-centre of the portrait screen sits at the
    // left-centre of the sensor image; the person's right-hand side of the screen is the sensor image's bottom.
    [Test] public void Portrait270_MapsSensorFrameToUpright()
    {
        var top = FitBeasts.PoseTracking.PoseMath.ToUpright(0f, 0.5f, 270); Assert.AreEqual(0.5f, top.x, 1e-4f); Assert.AreEqual(0f, top.y, 1e-4f);
        var right = FitBeasts.PoseTracking.PoseMath.ToUpright(0.5f, 0f, 270); Assert.AreEqual(1f, right.x, 1e-4f); Assert.AreEqual(0.5f, right.y, 1e-4f);
    }
    [Test] public void Rotations_RoundTrip()
    {
        foreach (int r in new[] { 0, 90, 180, 270 })
        {
            var p = FitBeasts.PoseTracking.PoseMath.ToUpright(0.2f, 0.7f, r);
            var back = FitBeasts.PoseTracking.PoseMath.ToUpright(p.x, p.y, (360 - r) % 360);
            Assert.AreEqual(0.2f, back.x, 1e-4f, "rot " + r); Assert.AreEqual(0.7f, back.y, 1e-4f, "rot " + r);
        }
    }
}
