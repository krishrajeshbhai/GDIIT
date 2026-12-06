using System;
using System.IO;
using UnityEngine;

namespace FitBeasts.Core
{
    /// <summary>Local-first save. Atomic write (tmp -> copy over, previous kept as .bak), corruption recovery. Every change goes through ProgressionService.Commit (all-or-nothing). Schema migrations run on load.</summary>
    public sealed class SaveStore
    {
        private readonly string _path;
        public SaveStore(string path) { _path = path; }
        public string Path => _path;

        public SaveData Load()
        {
            var d = TryRead(_path) ?? TryRead(_path + ".bak");
            if (d != null) return Migrate(d);
            if (File.Exists(_path)) { try { File.Move(_path, _path + ".corrupt-" + DateTimeOffset.UtcNow.ToUnixTimeSeconds()); } catch { } }
            return new SaveData();
        }

        public void Save(SaveData data)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path));
            string tmp = _path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(data));
            if (File.Exists(_path)) File.Copy(_path, _path + ".bak", true);
            File.Copy(tmp, _path, true);
            File.Delete(tmp);
        }

        /// <summary>Upgrades older saves in place, one version at a time. Never drops player data.</summary>
        public static SaveData Migrate(SaveData d)
        {
            if (d.schemaVersion < 2)
            {
                // v1 -> v2: lists added in milestones 6-9 may be missing from v1 JSON.
                d.distance ??= new System.Collections.Generic.List<DayDistance>(); d.visitedRegions ??= new System.Collections.Generic.List<string>();
                d.pointCooldowns ??= new System.Collections.Generic.List<PointCooldown>(); d.battles ??= new System.Collections.Generic.List<BattleRecord>();
                d.claimedMissions ??= new System.Collections.Generic.List<string>(); d.evolutions ??= new System.Collections.Generic.List<EvolutionRecord>(); d.seenStory ??= new System.Collections.Generic.List<string>();
                d.vitalisTx ??= new System.Collections.Generic.List<VitalisTx>(); d.claimedAchievements ??= new System.Collections.Generic.List<string>();
                d.settings ??= new SettingsData(); d.daily ??= new DailyState();
                d.schemaVersion = 2;
            }
            return d;
        }

        private static SaveData TryRead(string p)
        {
            try { if (!File.Exists(p)) return null; var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(p)); return d != null && d.schemaVersion >= 1 && d.creatures != null && d.encounters != null && d.claimedEncounterIds != null ? d : null; }
            catch { return null; }
        }
    }
}
