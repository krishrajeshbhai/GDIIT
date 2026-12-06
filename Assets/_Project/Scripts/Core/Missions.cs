using System;
using System.Collections.Generic;
using System.Linq;

namespace FitBeasts.Core
{
    public sealed class StoryChapter
    {
        public int Index; public string Title, Nova, Objective; public int Target, RewardXp, RewardVitalis; public Func<SaveData, int> Progress;
        public string Key => "story_" + Index;
    }

    public sealed class WeeklyMission
    {
        public string Id, Title; public int Target, RewardXp, RewardVitalis; public Func<SaveData, DateTime, int> Progress;
        public string KeyFor(DateTime now) => "w_" + Missions.WeekKey(now) + "_" + Id;
    }

    /// <summary>Story chapters and weekly missions. All progress is derived from saved gameplay records.</summary>
    public static class Missions
    {
        public static int Wins(SaveData d) => d.battles.Count(b => b.won);
        public static int Species(SaveData d) => d.creatures.Select(c => c.creatureId).Distinct().Count();

        public static readonly List<StoryChapter> Story = new List<StoryChapter>
        {
            new StoryChapter { Index = 0, Title = "1. Awakening", Target = 1, RewardXp = 40, RewardVitalis = 10,
                Nova = "Trainer! I'm Professor Nova. Aetheria's creatures feed on Vitalis, the energy of real movement. Show one of them your strength and it will bond with you.",
                Objective = "Capture your first FitBeast", Progress = d => d.creatures.Count },
            new StoryChapter { Index = 1, Title = "2. First Corruption", Target = 1, RewardXp = 60, RewardVitalis = 15,
                Nova = "Something is wrong. A grey Corruption is spreading through wild FitBeasts. Battle a corrupted one with your partner to purify it.",
                Objective = "Win a battle", Progress = Wins },
            new StoryChapter { Index = 2, Title = "3. Secrets of the Desert", Target = 1, RewardXp = 70, RewardVitalis = 15,
                Nova = "My readings point to the Solar Desert. Its guardian Terron only trusts trainers with real upper-body strength.",
                Objective = "Bond with Terron (push-ups)", Progress = d => d.creatures.Any(c => c.creatureId == "terron") ? 1 : 0 },
            new StoryChapter { Index = 3, Title = "4. Frozen Signal", Target = 1, RewardXp = 80, RewardVitalis = 20,
                Nova = "A signal from the Frozen Peaks! Creatures there grow stronger with their trainers. Help one of yours evolve.",
                Objective = "Evolve a FitBeast", Progress = d => d.creatures.Any(c => c.stage >= 2) ? 1 : 0 },
            new StoryChapter { Index = 4, Title = "5. Burning Core", Target = 200, RewardXp = 120, RewardVitalis = 30,
                Nova = "The Volcanic Zone's core is unstable. Only a huge surge of Vitalis can calm it. Every validated rep counts.",
                Objective = "Perform 200 validated reps", Progress = Achievements.TotalValidReps },
            new StoryChapter { Index = 5, Title = "6. Final Void", Target = 5, RewardXp = 250, RewardVitalis = 60,
                Nova = "The Void is the source of the Corruption. Bond with every species and purify five corrupted beasts. Aetheria is counting on you.",
                Objective = "Win 5 battles", Progress = Wins },
        };

        public static int CurrentChapter(SaveData d) { int i = 0; while (i < Story.Count && d.claimedMissions.Contains(Story[i].Key)) i++; return i; } // == Story.Count when finished

        public static DateTime WeekStart(DateTime local) => local.Date.AddDays(-(((int)local.DayOfWeek + 6) % 7));
        public static string WeekKey(DateTime local) => WeekStart(local).ToString("yyyy-MM-dd");
        static bool InWeek(long unix, DateTime now) { var t = DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime().DateTime; return t >= WeekStart(now) && t < WeekStart(now).AddDays(7); }
        static bool InWeek(string dateKey, DateTime now) => DateTime.TryParse(dateKey, out var t) && t >= WeekStart(now) && t < WeekStart(now).AddDays(7);

        public static readonly List<WeeklyMission> Weekly = new List<WeeklyMission>
        {
            new WeeklyMission { Id = "reps", Title = "Do 150 validated reps", Target = 150, RewardXp = 80, RewardVitalis = 20, Progress = (d, n) => d.encounters.Where(e => InWeek(e.endUnix, n)).Sum(e => e.validReps) },
            new WeeklyMission { Id = "bond", Title = "Bond with 3 FitBeasts", Target = 3, RewardXp = 60, RewardVitalis = 15, Progress = (d, n) => d.encounters.Count(e => e.status == EncounterStatus.Success && InWeek(e.endUnix, n)) },
            new WeeklyMission { Id = "walk", Title = "Walk 2 km while exploring", Target = 2000, RewardXp = 70, RewardVitalis = 20, Progress = (d, n) => (int)d.distance.Where(x => InWeek(x.dateKey, n)).Sum(x => x.meters) },
            new WeeklyMission { Id = "arena", Title = "Win 2 battles", Target = 2, RewardXp = 60, RewardVitalis = 15, Progress = (d, n) => d.battles.Count(b => b.won && InWeek(b.unix, n)) },
        };
    }
}
