using System;
using System.IO;
using System.Linq;
using FitBeasts.Core;
using FitBeasts.Encounters;
using FitBeasts.Exercises;
using FitBeasts.World;
using NUnit.Framework;

public class BattleTests
{
    [Test] public void ElementChart_MatchesDesign()
    {
        Assert.AreEqual(1.5f, ElementChart.Multiplier(Element.Fire, Element.Nature));
        Assert.AreEqual(1.5f, ElementChart.Multiplier(Element.Water, Element.Fire));
        Assert.AreEqual(1.5f, ElementChart.Multiplier(Element.Nature, Element.Water));
        Assert.AreEqual(1.5f, ElementChart.Multiplier(Element.Electric, Element.Water));
        Assert.AreEqual(1.5f, ElementChart.Multiplier(Element.Earth, Element.Electric));
        Assert.AreEqual(0.67f, ElementChart.Multiplier(Element.Nature, Element.Fire), 1e-4);
        Assert.AreEqual(1f, ElementChart.Multiplier(Element.Fire, Element.Electric));
    }

    static BattleEngine New(string id = "b1") => new BattleEngine(id, Fighter.From(ContentDb.Pyro, 1, 3), BattleEngine.Opponent(id, 3));

    [Test] public void Battle_IsDeterministic_ForSameIdAndChoices()
    {
        var a = New(); var b = New(); var plan = new[] { BattleAction.Special, BattleAction.Attack, BattleAction.Guard, BattleAction.Attack, BattleAction.Special };
        for (int i = 0; i < 40 && a.Outcome == BattleOutcome.Ongoing; i++) { var p = plan[i % plan.Length]; a.PlayRound(p); b.PlayRound(p); }
        Assert.AreEqual(a.Outcome, b.Outcome); Assert.AreEqual(a.Player.Hp, b.Player.Hp); Assert.AreEqual(a.Enemy.Hp, b.Enemy.Hp); CollectionAssert.AreEqual(a.Log, b.Log);
        Assert.AreNotEqual(BattleOutcome.Ongoing, a.Outcome, "a battle must end within 40 rounds");
    }

    [Test] public void Special_HasCooldown_AndAdvantageHurtsMore()
    {
        var atk = Fighter.From(ContentDb.Aquor, 1, 1); var fire = Fighter.From(ContentDb.Pyro, 1, 1); var nature = Fighter.From(ContentDb.Leafling, 1, 1);
        nature.Def = fire.Def;   // isolate the element effect
        Assert.Greater(BattleEngine.Damage(atk, fire, BattleAction.Special), BattleEngine.Damage(atk, nature, BattleAction.Special));
        var e = New(); e.PlayRound(BattleAction.Special); Assert.IsFalse(e.CanUse(e.Player, BattleAction.Special));
    }

    [Test] public void BattleReward_PaysOnce_AndOnlyForWins()
    {
        var dir = Path.Combine(Path.GetTempPath(), "fb_bt_" + Guid.NewGuid().ToString("N"));
        try
        {
            var p = new ProgressionService(new SaveStore(Path.Combine(dir, "s.json")));
            Assert.IsTrue(p.CompleteBattle(new BattleRecord { id = "x", won = false })); Assert.AreEqual(0, p.Xp);
            Assert.IsTrue(p.CompleteBattle(new BattleRecord { id = "y", won = true })); Assert.IsFalse(p.CompleteBattle(new BattleRecord { id = "y", won = true }));
            Assert.AreEqual(ProgressionService.BattleWinXp, p.Xp); Assert.AreEqual(ProgressionService.BattleWinVitalis, p.Vitalis);
            Assert.IsFalse(new ProgressionService(new SaveStore(Path.Combine(dir, "s.json"))).CompleteBattle(new BattleRecord { id = "y", won = true }));
        }
        finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
    }
}

public class GeoTests
{
    const double Lat = 13.5550, Lon = 80.0250;   // any fixed point
    [Test] public void Distance_IsSane() { Assert.AreEqual(111195, GeoMath.Distance(0, 0, 1, 0), 300); Assert.AreEqual(0, GeoMath.Distance(Lat, Lon, Lat, Lon), 1e-6); }

    [Test] public void Tracker_IgnoresJitter_BadAccuracy_AndVehicles()
    {
        var t = new DistanceTracker(); double step = 10 / 110540.0;   // 10 m north
        Assert.AreEqual(0, t.Feed(Lat, Lon, 5, 0));
        Assert.AreEqual(0, t.Feed(Lat + step * 0.1, Lon, 5, 1));            // 1 m jitter
        Assert.AreEqual(10, t.Feed(Lat + step, Lon, 5, 10), 0.5);            // walking
        Assert.AreEqual(0, t.Feed(Lat + step * 2, Lon, 60, 20));             // inaccurate fix
        Assert.AreEqual(0, t.Feed(Lat + step * 30, Lon, 5, 21));             // 290 m in 11 s: vehicle
        Assert.AreEqual(10, t.Feed(Lat + step * 31, Lon, 5, 31), 0.5);       // walking again from new anchor
    }

    [Test] public void World_IsDeterministic_AndRegionsAreValid()
    {
        var a = Overworld.PointsNear(Lat, Lon); var b = Overworld.PointsNear(Lat, Lon);
        Assert.Greater(a.Count, 5); CollectionAssert.AreEqual(a.Select(p => p.Id + p.Creature.Id), b.Select(p => p.Id + p.Creature.Id));
        foreach (var p in a) CollectionAssert.Contains(Overworld.Regions, p.Region);
    }

    [Test] public void Eligibility_NeedsProximity_Accuracy_AndRespectsCooldown()
    {
        var d = new SaveData(); var p = Overworld.PointsNear(Lat, Lon)[0]; long now = 1_800_000_000;
        Assert.IsNull(Overworld.Eligibility(d, p, p.Lat, p.Lon, 10, now));
        Assert.IsNotNull(Overworld.Eligibility(d, p, p.Lat, p.Lon, 80, now));
        Assert.IsNotNull(Overworld.Eligibility(d, p, p.Lat + 0.001, p.Lon, 10, now));
        d.pointCooldowns.Add(new PointCooldown { pointId = p.Id, untilUnix = now + 60 });
        Assert.IsNotNull(Overworld.Eligibility(d, p, p.Lat, p.Lon, 10, now)); Assert.IsNull(Overworld.Eligibility(d, p, p.Lat, p.Lon, 10, now + 61));
    }
}

public class StoryMissionTests
{
    string _dir;
    [SetUp] public void Up() { _dir = Path.Combine(Path.GetTempPath(), "fb_st_" + Guid.NewGuid().ToString("N")); }
    [TearDown] public void Down() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }
    ProgressionService New() => new ProgressionService(new SaveStore(Path.Combine(_dir, "s.json")));
    static EncounterRecord Win(CreatureDef d) { var s = new EncounterSession(d, 0); s.StartAttempt(0); s.Tick(10, new ExerciseResult { ValidReps = d.TargetReps }); return s.BuildRecord(); }

    [Test] public void Story_UnlocksInOrder_FromRealEvents_AndClaimsOnce()
    {
        var p = New(); var c0 = Missions.Story[0]; var c1 = Missions.Story[1];
        Assert.IsFalse(p.ClaimStory(c0));
        p.CompleteEncounter(Win(ContentDb.Pyro), ContentDb.Pyro);
        p.CompleteBattle(new BattleRecord { id = "b", won = true });
        Assert.IsFalse(p.ClaimStory(c1), "chapter 2 is locked until chapter 1 is claimed");
        Assert.IsTrue(p.ClaimStory(c0)); Assert.IsFalse(p.ClaimStory(c0));
        Assert.IsTrue(p.ClaimStory(c1)); Assert.AreEqual(2, Missions.CurrentChapter(New().Data));
    }

    [Test] public void Weekly_UsesThisWeeksEvents_AndClaimsOncePerWeek()
    {
        var p = New(); var now = DateTime.Now; var w = Missions.Weekly.First(x => x.Id == "bond");
        for (int i = 0; i < 3; i++) p.CompleteEncounter(Win(ContentDb.Aquor), ContentDb.Aquor);
        Assert.AreEqual(3, w.Progress(p.Data, now)); Assert.AreEqual(0, w.Progress(p.Data, now.AddDays(14)));
        Assert.IsTrue(p.ClaimWeekly(w, now)); Assert.IsFalse(p.ClaimWeekly(w, now));
    }

    [Test] public void Distance_PersistsInBatches()
    {
        var p = New(); var day = new DateTime(2026, 11, 27, 10, 0, 0);
        p.AddDistance(10, day); Assert.AreEqual(0, New().Data.totalDistanceM);
        p.AddDistance(20, day); Assert.AreEqual(30, New().Data.totalDistanceM, 0.01);
        p.AddDistance(5, day); p.FlushDistance(); var q = New(); Assert.AreEqual(35, q.Data.totalDistanceM, 0.01); Assert.AreEqual(1, q.Data.distance.Count);
    }
}
