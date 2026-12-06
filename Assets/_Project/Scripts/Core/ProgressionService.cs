using System;
using UnityEngine;

namespace FitBeasts.Core
{
    /// <summary>All progression changes go through here: only from verified events, idempotent, all-or-nothing, persisted.</summary>
    public sealed class ProgressionService
    {
        public SaveData Data { get; private set; }
        private readonly SaveStore _store;
        public event Action Changed;
        /// <summary>Raised after a commit that raised the trainer level (new level). Each level pays a Vitalis bonus.</summary>
        public event Action<int> LeveledUp;
        public const int LevelUpVitalis = 25;
        public ProgressionService(SaveStore store) { _store = store; Data = store.Load(); if (!System.IO.File.Exists(store.Path)) { try { store.Save(Data); } catch (Exception e) { Debug.LogWarning("[FitBeasts] initial save failed: " + e.Message); } } }

        public static int LevelForXp(int xp) => 1 + Mathf.FloorToInt(Mathf.Sqrt(Mathf.Max(0, xp) / 100f));
        public static int XpForLevel(int level) => 100 * (level - 1) * (level - 1);
        public int Level => LevelForXp(Data.xp);
        public int Xp => Data.xp;
        public int Vitalis => Data.vitalis;
        public int CreatureCount => Data.creatures.Count;
        public float LevelProgress01 { get { int a = XpForLevel(Level), b = XpForLevel(Level + 1); return Mathf.Clamp01((Data.xp - a) / (float)(b - a)); } }

        /// <summary>Applies a mutation and saves atomically; on any failure the in-memory state is restored.</summary>
        private bool Commit(Func<bool> mutate)
        {
            string snapshot = JsonUtility.ToJson(Data);
            int lvBefore = Level;
            try
            {
                if (!mutate()) { Data = JsonUtility.FromJson<SaveData>(snapshot); return false; }
                int lvAfter = Level; if (lvAfter > lvBefore) AddVitalis(LevelUpVitalis * (lvAfter - lvBefore), "Reached level " + lvAfter);
                _store.Save(Data); Changed?.Invoke(); if (lvAfter > lvBefore) LeveledUp?.Invoke(lvAfter); return true;
            }
            catch (Exception e) { Debug.LogError("[FitBeasts] commit failed, rolled back: " + e.Message); Data = JsonUtility.FromJson<SaveData>(snapshot); return false; }
        }

        private void AddVitalis(int amount, string reason)
        {
            Data.vitalis += amount; if (amount > 0) Data.totalVitalisEarned += amount;
            Data.vitalisTx.Add(new VitalisTx { id = Guid.NewGuid().ToString("N"), unix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), amount = amount, reason = reason, balanceAfter = Data.vitalis });
        }

        /// <summary>The FitBeast added by the last successful CompleteEncounter (stars, shiny, grade).</summary>
        public OwnedCreature LastCaught { get; private set; } public string LastGrade { get; private set; }
        public bool CompleteEncounter(EncounterRecord rec, CreatureDef def)
        {
            if (rec == null || def == null || rec.status != EncounterStatus.Success) return false;
            if (rec.validReps < rec.targetReps) return false;
            if (Data.claimedEncounterIds.Contains(rec.id)) return false;
            OwnedCreature caught = null; string grade = CatchQuality.Grade(rec);
            bool ok = Commit(() =>
            {
                var (stars, shiny) = CatchQuality.Roll(rec.id, grade);
                rec.xpAwarded = def.RewardXp; rec.vitalisAwarded = def.RewardVitalis + CatchQuality.BonusVitalis(grade);
                Data.xp += def.RewardXp; AddVitalis(rec.vitalisAwarded, "Captured " + def.DisplayName);
                bool first = Data.creatures.Count == 0;
                caught = new OwnedCreature { instanceId = Guid.NewGuid().ToString("N"), creatureId = def.Id, stage = 1, capturedAtUnix = rec.endUnix, encounterId = rec.id, stars = stars, shiny = shiny, grade = grade };
                Data.creatures.Add(caught); if (shiny) Data.shinyCount++;
                if (first && Data.eggs.Count == 0) GiveEgg();   // starter egg: a reason to keep walking
                Data.encounters.Add(rec); Data.claimedEncounterIds.Add(rec.id); TouchStreak();
                return true;
            });
            LastCaught = ok ? caught : null; LastGrade = grade; return ok;
        }

        public bool RecordFailed(EncounterRecord rec)
        {
            if (rec == null || rec.status == EncounterStatus.Success || Data.encounters.Exists(e => e.id == rec.id)) return false;
            return Commit(() => { rec.xpAwarded = 0; rec.vitalisAwarded = 0; Data.encounters.Add(rec); if (rec.validReps > 0) TouchStreak(); return true; });
        }

        public bool ClaimAchievement(AchievementDef a)
        {
            if (a == null || Data.claimedAchievements.Contains(a.Id) || a.Progress(Data) < a.Target) return false;
            return Commit(() => { Data.xp += a.RewardXp; AddVitalis(a.RewardVitalis, "Achievement: " + a.Title); Data.claimedAchievements.Add(a.Id); return true; });
        }

        public bool ClaimDaily(DailyChallenge d)
        {
            if (d == null || Data.daily.dateKey == d.DateKey && Data.daily.claimed || d.Progress(Data) < d.Target) return false;
            return Commit(() => { Data.xp += d.RewardXp; AddVitalis(d.RewardVitalis, "Daily challenge"); Data.daily.dateKey = d.DateKey; Data.daily.claimed = true; return true; });
        }

        public const int MaxStage = 3;
        /// <summary>Evolution is earned by exercising: validated reps of the creature's signature exercise done while training it.</summary>
        public static int BondNeeded(int stage) => stage == 1 ? 40 : 120;
        public string EvolveBlocker(OwnedCreature o)
        {
            if (o == null) return "Unknown FitBeast";
            if (o.stage >= MaxStage) return "Fully evolved";
            int need = BondNeeded(o.stage) - o.bondReps;
            return need > 0 ? $"Train {need} more {ContentDb.Pretty(ContentDb.Get(o.creatureId).Exercise).ToLowerInvariant()} with it" : null;
        }
        public bool Evolve(string instanceId)
        {
            var o = Data.creatures.Find(c => c.instanceId == instanceId);
            if (EvolveBlocker(o) != null) return false;
            return Commit(() => { var t = Data.creatures.Find(c => c.instanceId == instanceId); EvolveInPlace(t); return true; });
        }
        private void EvolveInPlace(OwnedCreature t)
        {
            Data.evolutions.Add(new EvolutionRecord { instanceId = t.instanceId, creatureId = t.creatureId, fromStage = t.stage, toStage = t.stage + 1, vitalisSpent = 0, unix = DateTimeOffset.UtcNow.ToUnixTimeSeconds() });
            t.stage++; t.bondReps = 0;
        }

        public const int TrainXpPerRep = 2;
        /// <summary>Applies a finished training set once: validated reps become Bond (and XP / Vitalis). Evolves automatically
        /// when the Bond threshold is reached. Returns the new stage, or 0 if nothing was applied.</summary>
        public int CompleteTraining(EncounterRecord rec)
        {
            if (rec == null || rec.mode != "train" || rec.validReps <= 0 || Data.claimedEncounterIds.Contains(rec.id)) return 0;
            var o = Data.creatures.Find(c => c.instanceId == rec.trainedInstanceId); if (o == null) return 0;
            int stageAfter = 0;
            bool ok = Commit(() =>
            {
                var t = Data.creatures.Find(c => c.instanceId == rec.trainedInstanceId);
                if (t.stage < MaxStage) t.bondReps += rec.validReps;
                rec.xpAwarded = rec.validReps * TrainXpPerRep; rec.vitalisAwarded = rec.validReps / 2;
                Data.xp += rec.xpAwarded; if (rec.vitalisAwarded > 0) AddVitalis(rec.vitalisAwarded, "Trained " + ContentDb.Get(t.creatureId).NameAt(t.stage));
                if (t.stage < MaxStage && t.bondReps >= BondNeeded(t.stage)) EvolveInPlace(t);
                Data.encounters.Add(rec); Data.claimedEncounterIds.Add(rec.id); stageAfter = t.stage; TouchStreak(); return true;
            });
            return ok ? stageAfter : 0;
        }
        public int OwnedSpecies() { var h = new System.Collections.Generic.HashSet<string>(); foreach (var c in Data.creatures) h.Add(c.creatureId); return h.Count; }

        // ---------- Milestone 6: exploration ----------
        private float _pendingMeters; private string _pendingDay;
        /// <summary>Buffers walked distance and persists every ~25 m (or on Flush) to avoid writing on every GPS fix.</summary>
        public void AddDistance(float meters, DateTime local)
        {
            if (meters <= 0) return; string day = local.ToString("yyyy-MM-dd");
            if (_pendingDay != null && _pendingDay != day) FlushDistance();
            _pendingDay = day; _pendingMeters += meters; if (_pendingMeters >= 25f) FlushDistance();
        }
        public void FlushDistance()
        {
            if (_pendingMeters <= 0 || _pendingDay == null) return; float m = _pendingMeters; string day = _pendingDay;
            if (Commit(() => { Data.totalDistanceM += m; var e = Data.distance.Find(x => x.dateKey == day); if (e == null) Data.distance.Add(new DayDistance { dateKey = day, meters = m }); else e.meters += m; return true; })) _pendingMeters = 0;
        }
        public float PendingMeters => _pendingMeters;
        public bool VisitRegion(string region) => !Data.visitedRegions.Contains(region) && Commit(() => { Data.visitedRegions.Add(region); return true; });
        public bool SetCooldown(string pointId, long untilUnix) => Commit(() => { Data.pointCooldowns.RemoveAll(c => c.pointId == pointId || c.untilUnix < DateTimeOffset.UtcNow.ToUnixTimeSeconds()); Data.pointCooldowns.Add(new PointCooldown { pointId = pointId, untilUnix = untilUnix }); return true; });

        // ---------- Milestone 7: battles ----------
        public const int BattleWinXp = 30, BattleWinVitalis = 8;
        /// <summary>Records a finished battle once. Only victories pay, and each battle id pays at most once.</summary>
        public bool CompleteBattle(BattleRecord rec)
        {
            if (rec == null || string.IsNullOrEmpty(rec.id) || Data.battles.Exists(b => b.id == rec.id)) return false;
            return Commit(() =>
            {
                rec.xpAwarded = rec.won ? BattleWinXp : 0; rec.vitalisAwarded = rec.won ? BattleWinVitalis : 0;
                if (rec.won) { Data.xp += BattleWinXp; AddVitalis(BattleWinVitalis, "Battle won"); }
                Data.battles.Add(rec); return true;
            });
        }

        // ---------- Milestone 8: story & weekly missions ----------
        public bool ClaimStory(StoryChapter c)
        {
            if (c == null || Missions.CurrentChapter(Data) != c.Index || c.Progress(Data) < c.Target) return false;
            return Commit(() => { Data.xp += c.RewardXp; AddVitalis(c.RewardVitalis, "Story: " + c.Title); Data.claimedMissions.Add(c.Key); return true; });
        }
        public bool ClaimWeekly(WeeklyMission w, DateTime now)
        {
            if (w == null) return false; string key = w.KeyFor(now);
            if (Data.claimedMissions.Contains(key) || w.Progress(Data, now) < w.Target) return false;
            return Commit(() => { Data.xp += w.RewardXp; AddVitalis(w.RewardVitalis, "Weekly: " + w.Title); Data.claimedMissions.Add(key); return true; });
        }
        public bool MarkStorySeen(string key) => !Data.seenStory.Contains(key) && Commit(() => { Data.seenStory.Add(key); return true; });
        public bool MarkIntroSeen() => !Data.seenIntro && Commit(() => { Data.seenIntro = true; return true; });

        // ---------- Engagement: activity streak, daily chest, eggs ----------
        public static Func<DateTime> Clock = () => DateTime.Now;   // tests can move time
        static string DayKey(DateTime d) => d.ToString("yyyy-MM-dd");
        /// <summary>Called inside commits whenever the player did real reps today.</summary>
        private void TouchStreak()
        {
            var today = Clock().Date; string k = DayKey(today);
            if (Data.lastActiveDay == k) return;
            Data.streak = Data.lastActiveDay == DayKey(today.AddDays(-1)) ? Data.streak + 1 : 1;
            Data.bestStreak = Math.Max(Data.bestStreak, Data.streak); Data.lastActiveDay = k;
        }
        /// <summary>Current streak as shown: still alive if the player was active today or yesterday.</summary>
        public int Streak { get { var t = Clock().Date; return Data.lastActiveDay == DayKey(t) || Data.lastActiveDay == DayKey(t.AddDays(-1)) ? Data.streak : 0; } }
        public bool ActiveToday => Data.lastActiveDay == DayKey(Clock().Date);
        public bool ChestClaimedToday => Data.chestDay == DayKey(Clock().Date);
        public bool ChestReady => ActiveToday && !ChestClaimedToday;
        public const int MaxEggs = 3;
        public static ChestReward ChestFor(int streak) => new ChestReward { streak = streak, vitalis = 10 + 5 * Math.Min(streak, 7), xp = 20 + 5 * Math.Min(streak, 7), egg = streak % 3 == 0 };
        /// <summary>The daily Activity Chest opens once per day after any real exercise. Longer streaks pay more; every 3rd day holds an egg.</summary>
        public bool ClaimChest(out ChestReward reward)
        {
            reward = ChestFor(Data.streak); var r = reward; if (!ChestReady) return false;
            bool ok = Commit(() =>
            {
                Data.xp += r.xp; AddVitalis(r.vitalis, $"Activity chest (day {r.streak})");
                if (r.egg && Data.eggs.Count < MaxEggs) GiveEgg(); else r.egg = false;
                Data.chestDay = DayKey(Clock().Date); return true;
            });
            reward = r; return ok;
        }
        private void GiveEgg() => Data.eggs.Add(new EggRecord { id = Guid.NewGuid().ToString("N"), startM = Data.totalDistanceM + _pendingMeters, needM = 1000f, createdUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds() });
        public float EggWalked(EggRecord e) => Mathf.Max(0f, Data.totalDistanceM + _pendingMeters - e.startM);
        public bool EggReady(EggRecord e) => e != null && EggWalked(e) >= e.needM;
        /// <summary>Hatches a ready egg into a new FitBeast, favouring species the player has not found yet.</summary>
        public OwnedCreature Hatch(string eggId)
        {
            FlushDistance(); var egg = Data.eggs.Find(e => e.id == eggId); if (!EggReady(egg)) return null;
            OwnedCreature born = null;
            Commit(() =>
            {
                uint h = CatchQuality.Hash(egg.id); var all = ContentDb.All; int start = (int)(h % (uint)all.Length); CreatureDef def = all[start];
                if (h % 10 < 7) for (int i = 0; i < all.Length; i++) { var c = all[(start + i) % all.Length]; if (!Data.creatures.Exists(o => o.creatureId == c.Id)) { def = c; break; } }
                var (stars, shiny) = CatchQuality.Roll(egg.id + "hatch", "A");
                born = new OwnedCreature { instanceId = Guid.NewGuid().ToString("N"), creatureId = def.Id, stage = 1, capturedAtUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(), encounterId = "egg_" + egg.id, stars = stars, shiny = shiny, grade = "Egg", fromEgg = true };
                Data.creatures.Add(born); if (shiny) Data.shinyCount++; Data.eggs.RemoveAll(e => e.id == eggId); Data.xp += 40; AddVitalis(15, "Hatched " + def.DisplayName); return true;
            });
            return born;
        }

        public bool DailyClaimed(DailyChallenge d) => Data.daily.dateKey == d.DateKey && Data.daily.claimed;
        public bool SaveSettings() => Commit(() => true);
        public bool ResetAll() => Commit(() => { Data = new SaveData(); return true; });
    }
}
