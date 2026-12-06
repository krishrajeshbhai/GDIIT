using System;

namespace FitBeasts.Core
{
    /// <summary>How well a capture went decides what you get: a grade from form and combo, then star power and a rare shiny
    /// roll. Rolls are seeded by the encounter id, so they are deterministic and cannot be re-rolled by retrying a claim.</summary>
    public static class CatchQuality
    {
        public static string Grade(EncounterRecord r)
        {
            int total = r.validReps + r.invalidReps; float form = total == 0 ? 0f : r.validReps / (float)total;
            if (form >= 0.999f && r.maxCombo >= r.targetReps) return "S";
            if (form >= 0.9f) return "A";
            if (form >= 0.7f) return "B";
            return "C";
        }
        public static int BonusVitalis(string grade) => grade == "S" ? 8 : grade == "A" ? 4 : 0;
        public static uint Hash(string s) { uint h = 2166136261; foreach (char c in s ?? "") { h ^= c; h *= 16777619; } h ^= h >> 13; h *= 0x5bd1e995; h ^= h >> 15; return h; }

        /// <summary>Stars 1-3 (better grade = better odds) and shiny (1 in 16, 1 in 8 with an S grade).</summary>
        public static (int stars, bool shiny) Roll(string seed, string grade)
        {
            uint h = Hash(seed); int d100 = (int)(h % 100);
            int stars = grade == "S" ? (d100 < 60 ? 3 : 2) : grade == "A" ? (d100 < 25 ? 3 : d100 < 80 ? 2 : 1) : grade == "B" ? (d100 < 8 ? 3 : d100 < 45 ? 2 : 1) : (d100 < 20 ? 2 : 1);
            bool shiny = ((h >> 8) % (grade == "S" ? 8u : 16u)) == 0;
            return (stars, shiny);
        }
        public static string StarText(int stars) => new string('*', Math.Max(1, stars));
    }

    public struct ChestReward { public int vitalis, xp; public bool egg; public int streak; }
}
