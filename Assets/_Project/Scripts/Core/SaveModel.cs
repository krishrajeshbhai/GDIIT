using System;
using System.Collections.Generic;

namespace FitBeasts.Core
{
    public enum EncounterStatus { Success = 0, TimedOut = 1, Abandoned = 2 }

    [Serializable] public class OwnedCreature { public string instanceId; public string creatureId; public int stage = 1; public long capturedAtUnix; public string encounterId; public int bondReps; public int stars = 1; public bool shiny; public string grade = ""; public bool fromEgg; }
    /// <summary>An egg hatches after the player walks needM metres from the moment it was received.</summary>
    [Serializable] public class EggRecord { public string id; public float startM; public float needM = 1000f; public long createdUnix; }

    [Serializable]
    public class EncounterRecord
    {
        public string id; public string creatureId; public string exercise; public int targetReps;
        public int validReps, invalidReps, attempts; public float durationSec;
        public EncounterStatus status; public int xpAwarded, vitalisAwarded;
        public long startUnix, endUnix; public int schemaVersion = SaveData.CurrentSchema;
        public string pointId, region;   // coarse discovery identifiers only, never raw GPS coordinates
        public string mode = "capture", trainedInstanceId;   // "capture" or "train"
        public int maxCombo;
    }

    [Serializable] public class VitalisTx { public string id; public long unix; public int amount; public string reason; public int balanceAfter; }
    [Serializable] public class SettingsData { public bool music = true; public bool sound = true; public bool haptics = true; public bool reducedMotion = false; public bool showSkeleton = true; public float textScale = 1f; }
    [Serializable] public class DailyState { public string dateKey = ""; public bool claimed; }

    [Serializable] public class EvolutionRecord { public string instanceId, creatureId; public int fromStage, toStage, vitalisSpent; public long unix; }
    [Serializable] public class DayDistance { public string dateKey; public float meters; }
    [Serializable] public class BattleRecord { public string id, myCreatureId, opponentId; public bool won; public int turns; public long unix; public int xpAwarded, vitalisAwarded; }
    [Serializable] public class PointCooldown { public string pointId; public long untilUnix; }

    [Serializable]
    public class SaveData
    {
        public const int CurrentSchema = 2;
        public int schemaVersion = CurrentSchema;
        public string playerId = Guid.NewGuid().ToString("N");   // local anonymous id
        public int xp, vitalis;
        public List<OwnedCreature> creatures = new List<OwnedCreature>();
        public List<EncounterRecord> encounters = new List<EncounterRecord>();
        public List<string> claimedEncounterIds = new List<string>();   // idempotency keys
        public List<VitalisTx> vitalisTx = new List<VitalisTx>();
        public List<string> claimedAchievements = new List<string>();
        public SettingsData settings = new SettingsData();
        public DailyState daily = new DailyState();
        public int totalVitalisEarned;
        // Milestone 6-8
        public float totalDistanceM;
        public List<DayDistance> distance = new List<DayDistance>();
        public List<string> visitedRegions = new List<string>();
        public List<PointCooldown> pointCooldowns = new List<PointCooldown>();
        public List<BattleRecord> battles = new List<BattleRecord>();
        public List<string> claimedMissions = new List<string>();   // idempotency keys: story_N, weekly keys
        public bool seenIntro;
        public List<EvolutionRecord> evolutions = new List<EvolutionRecord>();
        public List<string> seenStory = new List<string>();
        // Engagement: daily activity streak, activity chest, eggs
        public int streak, bestStreak; public string lastActiveDay = "", chestDay = "";
        public List<EggRecord> eggs = new List<EggRecord>();
        public int shinyCount;
    }
}
