using System;
using System.Linq;
using FitBeasts.Core;
using UnityEngine;
using UnityEngine.UI;
using static FitBeasts.UI.UiKit;

namespace FitBeasts.UI
{
    /// <summary>Milestone 8: story chapters with Professor Nova, daily and weekly missions. Progress comes from saved gameplay only.</summary>
    public sealed partial class ScreenHost
    {
        private void MissionsScreen()
        {
            int ci = Missions.CurrentChapter(P.Data);
            Section("STORY");
            if (ci >= Missions.Story.Count) Empty("Aetheria is safe again, thanks to you. New chapters are coming.");
            else
            {
                var ch = Missions.Story[ci]; int prog = Mathf.Min(ch.Progress(P.Data), ch.Target); bool ready = prog >= ch.Target;
                var c = CardPanel(_content, 620, Hex("1D2552"));
                Size(Label(c.transform, ch.Title, 46, Gold, TextAnchor.MiddleLeft, true).gameObject, 64);
                var q = Label(c.transform, "Professor Nova: \"" + ch.Nova + "\"", 32, TextCol); q.fontStyle = FontStyle.Italic; Size(q.gameObject, 230);
                Size(Label(c.transform, "Objective: " + ch.Objective, 36, TextCol, TextAnchor.MiddleLeft, true).gameObject, 56);
                Bar(c.transform, prog / (float)ch.Target, Vitalis, 22);
                Size(Label(c.transform, $"{prog} / {ch.Target}    Reward: {ch.RewardVitalis} Vitalis, {ch.RewardXp} XP", 30, Dim).gameObject, 44);
                var b = Btn(c.transform, ready ? "Complete chapter" : "In progress", ready ? Gold : new Color(1, 1, 1, .12f), () => ClaimChapter(ch), 100, 38, ready ? Hex("08122B") : Dim);
                b.interactable = ready;
            }
            for (int i = 0; i < Missions.Story.Count; i++)
            {
                var ch = Missions.Story[i]; string st = i < ci ? "Done" : i == ci ? "Current" : "Locked";
                var r = Horizontal(_content, 10); Size(r.gameObject, 64);
                Label(r, ch.Title, 32, i <= ci ? TextCol : Dim);
                if (i < ci) { int k = i; Size(Btn(r, "Replay", new Color(1, 1, 1, .12f), () => StoryPlayer.Play(_canvas, StoryScript.Intro[k].Concat(StoryScript.Outro[k]).ToList(), null, $"CHAPTER {k + 1}", Missions.Story[k].Title.Substring(3)), 52, 26, TextCol).gameObject, -1, 200); }
                else { var sl = Label(r, st, 30, i == ci ? Gold : Dim, TextAnchor.MiddleRight, true); Size(sl.gameObject, -1, 200); }
            }

            Section("DAILY");
            DailyCard();

            var now = DateTime.Now;
            Section($"WEEKLY  (resets {Missions.WeekStart(now).AddDays(7):ddd dd MMM})");
            foreach (var w in Missions.Weekly)
            {
                int prog = Mathf.Min(w.Progress(P.Data, now), w.Target); bool claimed = P.Data.claimedMissions.Contains(w.KeyFor(now)), ready = prog >= w.Target && !claimed;
                var c = CardPanel(_content, 270, claimed ? Hex("14301F") : Card);
                Size(Label(c.transform, w.Title, 38, claimed ? Vitalis : TextCol, TextAnchor.MiddleLeft, true).gameObject, 54);
                Bar(c.transform, prog / (float)w.Target, claimed ? Vitalis : Gold, 20);
                var row = Horizontal(c.transform, 20); Size(row.gameObject, 90); row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                string unit = w.Id == "walk" ? $"{prog / 1000f:F2} / {w.Target / 1000f:F1} km" : $"{prog} / {w.Target}";
                Size(Label(row, $"{unit}   +{w.RewardVitalis} Vitalis  +{w.RewardXp} XP", 28, Dim).gameObject).flexibleWidth = 1;
                var cap = w; var b = Btn(row, claimed ? "Done" : ready ? "Claim" : "Locked", ready ? Gold : new Color(1, 1, 1, .12f), () => { if (P.ClaimWeekly(cap, DateTime.Now)) { Toast("Weekly mission complete!"); Rebuild(); } }, 80, 32, ready ? Hex("08122B") : Dim);
                b.interactable = ready; Size(b.gameObject, -1, 220).flexibleWidth = 0;
            }
            Btn(_content, "Achievements", new Color(1, 1, 1, .12f), () => S.Go(SceneIds.Achievements), 110, 36, TextCol);
        }
    }
}
