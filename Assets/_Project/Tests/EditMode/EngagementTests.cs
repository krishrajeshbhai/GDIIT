using System;
using System.IO;
using System.Linq;
using FitBeasts.Core;
using FitBeasts.Encounters;
using FitBeasts.Exercises;
using NUnit.Framework;

public class EngagementTests
{
    string _dir; DateTime _now = new DateTime(2026, 11, 27, 18, 0, 0);
    [SetUp] public void Up() { _dir = Path.Combine(Path.GetTempPath(), "fb_eng_" + Guid.NewGuid().ToString("N")); ProgressionService.Clock = () => _now; }
    [TearDown] public void Down() { ProgressionService.Clock = () => DateTime.Now; if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }
    ProgressionService New() => new ProgressionService(new SaveStore(Path.Combine(_dir, "save.json")));
    static EncounterRecord Win(int valid, int invalid, int combo)
    {
        var s = new EncounterSession(ContentDb.Pyro, 0); s.StartAttempt(0); s.Tick(20, new ExerciseResult { ValidReps = valid, InvalidReps = invalid });
        var r = s.BuildRecord(); r.maxCombo = combo; return r;
    }

    [Test] public void Grade_RewardsFormAndCombo()
    {
        Assert.AreEqual("S", CatchQuality.Grade(Win(10, 0, 10)));
        Assert.AreEqual("A", CatchQuality.Grade(Win(10, 1, 4)));
        Assert.AreEqual("B", CatchQuality.Grade(Win(10, 3, 4)));
        Assert.AreEqual("C", CatchQuality.Grade(Win(10, 8, 2)));
    }

    [Test] public void Roll_IsDeterministic_AndInRange()
    {
        int shinies = 0;
        for (int i = 0; i < 2000; i++)
        {
            var (st, sh) = CatchQuality.Roll("enc" + i, "B"); Assert.That(st, Is.InRange(1, 3)); if (sh) shinies++;
            Assert.AreEqual((st, sh), CatchQuality.Roll("enc" + i, "B"));
        }
        Assert.That(shinies, Is.InRange(60, 200), "about 1 in 16");
    }

    [Test] public void Capture_StoresQuality_AndGivesStarterEgg()
    {
        var p = New(); var rec = Win(10, 0, 10);
        Assert.IsTrue(p.CompleteEncounter(rec, ContentDb.Pyro));
        var o = p.Data.creatures[0]; Assert.AreEqual("S", o.grade); Assert.That(o.stars, Is.InRange(2, 3)); Assert.AreSame(o, p.LastCaught);
        Assert.AreEqual(1, p.Data.eggs.Count, "first capture comes with an egg");
        Assert.AreEqual(ContentDb.Pyro.RewardVitalis + 8, p.Vitalis);
        p.CompleteEncounter(Win(10, 0, 0), ContentDb.Pyro); Assert.AreEqual(1, p.Data.eggs.Count, "only one starter egg");
    }

    [Test] public void Streak_CountsConsecutiveActiveDays_AndChestOncePerDay()
    {
        var p = New(); Assert.IsFalse(p.ChestReady, "no chest before exercising");
        p.CompleteEncounter(Win(10, 0, 0), ContentDb.Pyro); Assert.AreEqual(1, p.Streak); Assert.IsTrue(p.ChestReady);
        Assert.IsTrue(p.ClaimChest(out var r1)); Assert.AreEqual(15, r1.vitalis); Assert.IsFalse(p.ClaimChest(out _));
        _now = _now.AddDays(1); Assert.AreEqual(1, p.Streak, "still alive the next day"); Assert.IsFalse(p.ChestReady);
        p.CompleteEncounter(Win(10, 0, 0), ContentDb.Aquor); Assert.AreEqual(2, p.Streak);
        _now = _now.AddDays(1); p.CompleteEncounter(Win(10, 0, 0), ContentDb.Pyro); Assert.AreEqual(3, p.Streak);
        int eggs = p.Data.eggs.Count; Assert.IsTrue(p.ClaimChest(out var r3)); Assert.IsTrue(r3.egg); Assert.AreEqual(eggs + 1, p.Data.eggs.Count, "every 3rd day holds an egg");
        _now = _now.AddDays(3); Assert.AreEqual(0, p.Streak, "missed days break the streak");
        p.CompleteEncounter(Win(10, 0, 0), ContentDb.Pyro); Assert.AreEqual(1, p.Streak); Assert.AreEqual(3, p.Data.bestStreak);
        Assert.AreEqual(0, p.Vitalis - p.Data.vitalisTx.Sum(t => t.amount), "wallet reconciles");
    }

    [Test] public void Egg_HatchesOnlyAfterWalking_AndOnlyOnce()
    {
        var p = New(); p.CompleteEncounter(Win(10, 0, 0), ContentDb.Pyro); var egg = p.Data.eggs[0];
        Assert.IsNull(p.Hatch(egg.id));
        p.AddDistance(600, _now); p.FlushDistance(); Assert.IsNull(p.Hatch(egg.id));
        p.AddDistance(450, _now); p.FlushDistance(); Assert.IsTrue(p.EggReady(egg));
        var born = p.Hatch(egg.id); Assert.IsNotNull(born); Assert.IsTrue(born.fromEgg); Assert.AreEqual(2, p.CreatureCount); Assert.AreEqual(0, p.Data.eggs.Count);
        Assert.IsNull(p.Hatch(egg.id));
        Assert.AreEqual(2, New().CreatureCount, "hatch persisted");
    }

    [Test] public void LevelUp_PaysBonus_AndRaisesEvent()
    {
        var p = New(); int got = 0; p.LeveledUp += lv => got = lv;
        p.ClaimAchievement(null); // no-op
        for (int i = 0; i < 2; i++) p.CompleteEncounter(Win(10, 0, 0), ContentDb.Get(ContentDb.All[i].Id));
        Assert.GreaterOrEqual(p.Level, 2); Assert.AreEqual(p.Level, got);
        Assert.IsTrue(p.Data.vitalisTx.Any(t => t.reason.StartsWith("Reached level")));
    }

    [Test] public void StarsAndShiny_MakeFightersStronger()
    {
        var a = Fighter.From(ContentDb.Pyro, 1, 1); var b = Fighter.From(ContentDb.Pyro, 1, 1, "", 0, 3, true);
        Assert.Greater(b.MaxHp, a.MaxHp); Assert.Greater(b.Atk, a.Atk); StringAssert.StartsWith("Shiny", b.Name);
    }
}
