using System;
using System.Collections.Generic;
using FitBeasts.Core;

namespace FitBeasts.World
{
    public static class GeoMath
    {
        const double R = 6371000.0;
        public static double Distance(double lat1, double lon1, double lat2, double lon2)
        {
            double p1 = lat1 * Math.PI / 180, p2 = lat2 * Math.PI / 180, dp = p2 - p1, dl = (lon2 - lon1) * Math.PI / 180;
            double a = Math.Sin(dp / 2) * Math.Sin(dp / 2) + Math.Cos(p1) * Math.Cos(p2) * Math.Sin(dl / 2) * Math.Sin(dl / 2);
            return 2 * R * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }
        /// <summary>Local east/north offset in metres of (lat,lon) from an origin. Accurate at walking scale.</summary>
        public static (double east, double north) Offset(double oLat, double oLon, double lat, double lon)
            => ((lon - oLon) * Math.Cos(oLat * Math.PI / 180) * 111320.0, (lat - oLat) * 110540.0);
        public static uint Hash(long a, long b, uint salt = 0) { unchecked { uint h = 2166136261u ^ salt; h = (h ^ (uint)a) * 16777619u; h = (h ^ (uint)(a >> 32)) * 16777619u; h = (h ^ (uint)b) * 16777619u; h = (h ^ (uint)(b >> 32)) * 16777619u; h ^= h >> 15; h *= 2246822519u; h ^= h >> 13; return h; } }
    }

    /// <summary>Counts walked distance only from accurate fixes, ignores GPS jitter and vehicle speeds.</summary>
    public sealed class DistanceTracker
    {
        public const float MaxAccuracy = 25f, MinStep = 3f, MaxSpeed = 7f;   // m, m, m/s
        bool _has; double _lat, _lon, _t;
        public double Feed(double lat, double lon, float accuracy, double unixSeconds)
        {
            if (accuracy <= 0 || accuracy > MaxAccuracy) return 0;
            if (!_has) { _has = true; _lat = lat; _lon = lon; _t = unixSeconds; return 0; }
            double d = GeoMath.Distance(_lat, _lon, lat, lon), dt = unixSeconds - _t;
            if (d < MinStep) return 0;                                   // jitter: keep the old anchor
            _lat = lat; _lon = lon; _t = unixSeconds;
            if (dt <= 0 || d / dt > MaxSpeed) return 0;                  // teleport or vehicle: re-anchor, count nothing
            return d;
        }
    }

    public sealed class DiscoveryPoint { public string Id; public double Lat, Lon; public CreatureDef Creature; public string Region; }

    /// <summary>Deterministic world: the same place always has the same region and discovery points for every player.</summary>
    public static class Overworld
    {
        public static readonly string[] Regions = { "Green Valley", "Solar Desert", "Frozen Peaks", "Volcanic Zone", "The Void" };
        public const double Cell = 0.0015;            // ~165 m grid for discovery points
        public const float EligibleRadius = 30f, MaxAccuracyForEncounter = 50f; public const long CooldownSeconds = 30 * 60;

        public static string RegionAt(double lat, double lon)
        {
            uint h = GeoMath.Hash((long)Math.Floor(lat * 100), (long)Math.Floor(lon * 100), 77) % 10;   // ~1 km regions
            return h < 3 ? Regions[0] : h < 5 ? Regions[1] : h < 7 ? Regions[2] : h < 9 ? Regions[3] : Regions[4];
        }

        static readonly Dictionary<string, string[]> Habitat = new Dictionary<string, string[]>
        {
            { "Green Valley", new[] { "leafling", "aquor", "leafling" } }, { "Solar Desert", new[] { "pyro", "terron" } },
            { "Frozen Peaks", new[] { "aquor", "voltix" } }, { "Volcanic Zone", new[] { "pyro", "terron", "voltix" } },
            { "The Void", new[] { "pyro", "aquor", "leafling", "voltix", "terron" } },
        };

        public static List<DiscoveryPoint> PointsNear(double lat, double lon, int radiusCells = 2)
        {
            var list = new List<DiscoveryPoint>();
            long ci = (long)Math.Floor(lat / Cell), cj = (long)Math.Floor(lon / Cell);
            for (long i = ci - radiusCells; i <= ci + radiusCells; i++)
                for (long j = cj - radiusCells; j <= cj + radiusCells; j++)
                {
                    uint h = GeoMath.Hash(i, j, 9);
                    if (h % 3 == 0) continue;                                       // ~2/3 of cells hold a point
                    double plat = (i + 0.15 + (h >> 8 & 255) / 255.0 * 0.7) * Cell, plon = (j + 0.15 + (h >> 16 & 255) / 255.0 * 0.7) * Cell;
                    string region = RegionAt(plat, plon); var pool = Habitat[region];
                    list.Add(new DiscoveryPoint { Id = $"p_{i}_{j}", Lat = plat, Lon = plon, Region = region, Creature = ContentDb.Get(pool[(h >> 24) % (uint)pool.Length]) });
                }
            return list;
        }

        /// <summary>A few FitBeasts close to where the player started this session (20-55 m), so there is always
        /// something reachable. Deterministic per day and ~55 m start cell. A new trainer's first spawn is always Pyro.</summary>
        public static List<DiscoveryPoint> NearbySpawns(double anchorLat, double anchorLon, DateTime localDay, bool firstTimer)
        {
            var list = new List<DiscoveryPoint>(); long ci = (long)Math.Floor(anchorLat / 0.0005), cj = (long)Math.Floor(anchorLon / 0.0005); int day = (int)(localDay.Date - new DateTime(2026, 1, 1)).TotalDays;
            for (int k = 0; k < 3; k++)
            {
                uint h = GeoMath.Hash(ci * 31 + k, cj * 17 + day, 4242);
                double ang = (h % 360) * Math.PI / 180 + k * 2.1, r = 55 + (h >> 9) % 46;   // a short walk (55-100 m) so the first catch is a real outing
                double lat = anchorLat + r * Math.Cos(ang) / 110540.0, lon = anchorLon + r * Math.Sin(ang) / (111320.0 * Math.Cos(anchorLat * Math.PI / 180));
                string region = RegionAt(lat, lon);
                // starter spawns show off variety: every one a different species (first-timers always get Pyro first)
                var all = ContentDb.All; int idx = (int)((h >> 20) % (uint)all.Length); CreatureDef c = firstTimer && k == 0 ? ContentDb.Pyro : null;
                for (int t = 0; c == null && t < all.Length; t++) { var cand = all[(idx + t) % all.Length]; if (!list.Exists(x => x.Creature == cand)) c = cand; }
                list.Add(new DiscoveryPoint { Id = $"n_{day}_{ci}_{cj}_{k}", Lat = lat, Lon = lon, Region = region, Creature = c });
            }
            return list;
        }

        public static bool OnCooldown(SaveData d, string pointId, long nowUnix) => d.pointCooldowns.Exists(c => c.pointId == pointId && c.untilUnix > nowUnix);

        /// <summary>Null when the player may start this encounter, otherwise the reason why not.</summary>
        public static string Eligibility(SaveData d, DiscoveryPoint p, double lat, double lon, float accuracy, long nowUnix)
        {
            if (accuracy <= 0 || accuracy > MaxAccuracyForEncounter) return "GPS is not accurate enough here";
            if (OnCooldown(d, p.Id, nowUnix)) return "Resting. Come back later";
            double dist = GeoMath.Distance(lat, lon, p.Lat, p.Lon);
            return dist <= EligibleRadius ? null : $"Walk {Math.Ceiling(dist - EligibleRadius)} m closer";
        }
    }
}
