using System.IO;
using FitBeasts.Core;
using FitBeasts.Encounters;
using FitBeasts.Exercises;
using NUnit.Framework;

public class EncounterTests
{
    string _dir;
    [SetUp] public void Up() { _dir = Path.Combine(Path.GetTempPath(), "fb_test_" + System.Guid.NewGuid().ToString("N")); }
    [TearDown] public void Down() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }
    SaveStore Store() => new SaveStore(Path.Combine(_dir, "save.json"));

    static EncounterRecord WonRecord(int reps = 10)
    {
        var s = new EncounterSession(ContentDb.Pyro, 0); s.StartAttempt(0);
        s.Tick(30, new ExerciseResult { ValidReps = reps, InvalidReps = 2 });
        return s.BuildRecord();
    }

    [Test] public void Success_AwardsOnce_AndDuplicateClaimIsBlocked()
    {
        var p = new ProgressionService(Store()); var rec = WonRecord();
        Assert.IsTrue(p.CompleteEncounter(rec, ContentDb.Pyro));
        Assert.IsFalse(p.CompleteEncounter(rec, ContentDb.Pyro));
        Assert.AreEqual(50, p.Xp); Assert.AreEqual(10, p.Vitalis); Assert.AreEqual(1, p.CreatureCount);
    }

    [Test] public void Rewards_SurviveRestart()
    {
        var p = new ProgressionService(Store()); var rec = WonRecord(); p.CompleteEncounter(rec, ContentDb.Pyro);
        var p2 = new ProgressionService(Store());
        Assert.AreEqual(50, p2.Xp); Assert.AreEqual(1, p2.CreatureCount);
        Assert.IsFalse(p2.CompleteEncounter(rec, ContentDb.Pyro));        // still blocked after restart
        Assert.AreEqual(50, p2.Xp);
    }

    [Test] public void Timeout_GivesNoReward_ButIsRecorded()
    {
        var s = new EncounterSession(ContentDb.Pyro, 0); s.StartAttempt(0);
        Assert.AreEqual(EncounterPhase.TimedOut, s.Tick(100, new ExerciseResult { ValidReps = 4 }));
        var p = new ProgressionService(Store()); var rec = s.BuildRecord();
        Assert.IsFalse(p.CompleteEncounter(rec, ContentDb.Pyro));
        Assert.IsTrue(p.RecordFailed(rec));
        Assert.AreEqual(0, p.Xp); Assert.AreEqual(0, p.CreatureCount); Assert.AreEqual(1, p.Data.encounters.Count);
    }

    [Test] public void UnderTarget_IsNeverRewarded()
    {
        var rec = WonRecord(); rec.validReps = 9;
        Assert.IsFalse(new ProgressionService(Store()).CompleteEncounter(rec, ContentDb.Pyro));
    }

    [Test] public void CorruptSave_RecoversFromBackup()
    {
        var st = Store(); var p = new ProgressionService(st); p.CompleteEncounter(WonRecord(), ContentDb.Pyro);
        var rec2 = WonRecord(); p.CompleteEncounter(rec2, ContentDb.Pyro);             // second save creates .bak of first
        File.WriteAllText(st.Path, "{ not json");
        var p2 = new ProgressionService(Store());
        Assert.GreaterOrEqual(p2.CreatureCount, 1);
    }

    [Test] public void Retry_IncrementsAttempts()
    {
        var s = new EncounterSession(ContentDb.Pyro, 0); s.StartAttempt(0); s.Tick(100, default); s.StartAttempt(101);
        Assert.AreEqual(2, s.Attempts); Assert.AreEqual(EncounterPhase.Active, s.Phase);
    }
}
