using System;
using System.Linq;
using FitBeasts.Core;
using FitBeasts.World;
using NUnit.Framework;

public class NearbySpawnTests
{
    [Test] public void StarterSpawns_AreAShortWalkAway_AndAllDifferent()
    {
        double lat = 13.5550, lon = 80.0250;
        var list = Overworld.NearbySpawns(lat, lon, new DateTime(2026, 11, 27), true);
        Assert.AreEqual(3, list.Count);
        Assert.AreSame(ContentDb.Pyro, list[0].Creature, "first-timers meet Pyro first");
        Assert.AreEqual(3, list.Select(p => p.Creature).Distinct().Count(), "starter spawns are three different species");
        foreach (var p in list)
        {
            double d = GeoMath.Distance(lat, lon, p.Lat, p.Lon);
            Assert.That(d, Is.InRange(50.0, 105.0), "spawn should need a short walk");
            Assert.Greater(d, Overworld.EligibleRadius, "never in reach without walking");
        }
    }
}
