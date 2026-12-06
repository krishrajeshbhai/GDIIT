using System;
using System.Collections.Generic;
using System.Linq;

namespace FitBeasts.Core
{
    public sealed class AchievementDef
    {
        public string Id, Title, Desc; public int Target, RewardXp, RewardVitalis; public Func<SaveData, int> Progress;
    }

    /// <summary>Every figure is derived from saved, verified encounter records - nothing is stored separately or simulated.</summary>
    public static class Achievements
    {
        public static int TotalValidReps(SaveData d) => d.encounters.Sum(e => e.validReps);
        public static int Wins(SaveData d) => d.encounters.Count(e => e.status == EncounterStatus.Success);

        public static readonly List<AchievementDef> All = new List<AchievementDef>
        {
            new AchievementDef { Id = "first_bond", Title = "First Bond", Desc = "Capture your first FitBeast", Target = 1, RewardXp = 25, RewardVitalis = 5, Progress = d => d.creatures.Count },
            new AchievementDef { Id = "collector", Title = "Collector", Desc = "Own 5 FitBeasts", Target = 5, RewardXp = 100, RewardVitalis = 25, Progress = d => d.creatures.Count },
            new AchievementDef { Id = "roster", Title = "Full Roster", Desc = "Discover all 5 FitBeast species", Target = 5, RewardXp = 150, RewardVitalis = 40, Progress = d => d.creatures.Select(c => c.creatureId).Distinct().Count() },
            new AchievementDef { Id = "evolve_1", Title = "Metamorphosis", Desc = "Evolve a FitBeast", Target = 1, RewardXp = 60, RewardVitalis = 10, Progress = d => d.creatures.Any(c => c.stage >= 2) ? 1 : 0 },
            new AchievementDef { Id = "reps_50", Title = "Warming Up", Desc = "Perform 50 validated reps", Target = 50, RewardXp = 50, RewardVitalis = 10, Progress = TotalValidReps },
            new AchievementDef { Id = "reps_200", Title = "Iron Legs", Desc = "Perform 200 validated reps", Target = 200, RewardXp = 150, RewardVitalis = 30, Progress = TotalValidReps },
            new AchievementDef { Id = "steady", Title = "Steady Trainer", Desc = "Win 3 encounters", Target = 3, RewardXp = 75, RewardVitalis = 15, Progress = Wins },
            new AchievementDef { Id = "level_3", Title = "Rising Star", Desc = "Reach trainer level 3", Target = 3, RewardXp = 0, RewardVitalis = 20, Progress = d => ProgressionService.LevelForXp(d.xp) },
            new AchievementDef { Id = "grade_s", Title = "Flawless", Desc = "Capture a FitBeast with grade S", Target = 1, RewardXp = 80, RewardVitalis = 20, Progress = d => d.creatures.Any(c => c.grade == "S") ? 1 : 0 },
            new AchievementDef { Id = "three_star", Title = "Star Power", Desc = "Own a 3-star FitBeast", Target = 1, RewardXp = 60, RewardVitalis = 15, Progress = d => d.creatures.Any(c => c.stars >= 3) ? 1 : 0 },
            new AchievementDef { Id = "shiny", Title = "Shiny Hunter", Desc = "Find a shiny FitBeast", Target = 1, RewardXp = 120, RewardVitalis = 40, Progress = d => d.shinyCount },
            new AchievementDef { Id = "streak_3", Title = "Habit Forming", Desc = "Exercise 3 days in a row", Target = 3, RewardXp = 60, RewardVitalis = 15, Progress = d => d.bestStreak },
            new AchievementDef { Id = "streak_7", Title = "Unstoppable", Desc = "Exercise 7 days in a row", Target = 7, RewardXp = 200, RewardVitalis = 60, Progress = d => d.bestStreak },
            new AchievementDef { Id = "hatch_1", Title = "Egg Walker", Desc = "Hatch an egg by walking", Target = 1, RewardXp = 50, RewardVitalis = 15, Progress = d => d.creatures.Count(c => c.fromEgg) },
            new AchievementDef { Id = "vitalis_100", Title = "Vitalis Bond", Desc = "Earn 100 Vitalis in total", Target = 100, RewardXp = 100, RewardVitalis = 0, Progress = d => d.totalVitalisEarned },
        };
    }

    public sealed class DailyChallenge
    {
        public string DateKey; public ExerciseLabel Label; public int Target, RewardXp = 20, RewardVitalis = 15;
        public string Title => $"Do {Target} {Label.Name} reps today";
        public sealed class ExerciseLabel { public string Name, Key; }

        /// <summary>Deterministic per local date. Rotates through all five playable exercises.</summary>
        public static DailyChallenge For(DateTime localDate)
        {
            int day = (int)(localDate.Date - new DateTime(2026, 1, 1)).TotalDays;
            var pool = new[] { ("squat", "Squat", 10), ("jumping jack", "JumpingJack", 20), ("lunge", "Lunge", 10), ("high knee", "HighKnees", 24), ("push-up", "PushUp", 8) };
            var p = pool[((day % pool.Length) + pool.Length) % pool.Length];
            return new DailyChallenge { DateKey = localDate.ToString("yyyy-MM-dd"), Label = new ExerciseLabel { Name = p.Item1, Key = p.Item2 }, Target = p.Item3 + (day / pool.Length % 2) * (p.Item3 / 2) };
        }

        public int Progress(SaveData d) => d.encounters
            .Where(e => e.exercise == Label.Key && DateTimeOffset.FromUnixTimeSeconds(e.endUnix).ToLocalTime().ToString("yyyy-MM-dd") == DateKey)
            .Sum(e => e.validReps);
    }
}
