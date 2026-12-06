using System;
using System.Collections;
using System.Linq;
using FitBeasts.Core;
using UnityEngine;
using UnityEngine.UI;
using static FitBeasts.UI.UiKit;

namespace FitBeasts.UI
{
    /// <summary>Reasons to come back every day: activity streak + chest, and eggs that hatch by walking.</summary>
    public sealed partial class ScreenHost
    {
        private void StreakCard()
        {
            int streak = P.Streak; bool active = P.ActiveToday, ready = P.ChestReady;
            var c = CardPanel(_content, 330, ready ? Hex("3A2410") : Card); c.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(28, 28, 22, 22);
            if (ready) c.AddComponent<Outline>().effectColor = new Color(Gold.r, Gold.g, Gold.b, .8f);
            var h = Horizontal(c.transform, 26); Size(h.gameObject, 180); h.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var flame = Orb(h, streak > 0 ? Ember : new Color(1, 1, 1, .1f), streak.ToString(), streak > 0 ? Hex("1A0B05") : Dim, 170); Size(flame.gameObject, 170, 170);
            var v = Vertical(h, 6); Size(v.gameObject).flexibleWidth = 1; v.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            Size(Label(v, streak > 0 ? $"{streak}-DAY STREAK" : "START A STREAK", 44, streak > 0 ? Gold : TextCol, TextAnchor.MiddleLeft, true).gameObject, 62);
            var dots = Horizontal(v, 12); Size(dots.gameObject, 46); var dg = dots.GetComponent<HorizontalLayoutGroup>(); dg.childForceExpandWidth = false; dg.childControlWidth = dg.childControlHeight = true;
            int inWeek = streak == 0 ? 0 : (streak - 1) % 7 + 1;
            for (int i = 0; i < 7; i++) { var d = Img(dots, "Day", i < inWeek ? Ember : new Color(1, 1, 1, .12f), false); d.sprite = i == 6 ? Star : Circle; Size(d.gameObject, 42, 42); }
            Size(Label(v, !active ? (streak > 0 ? "Do any exercise today to keep it alive!" : "Exercise any day to start one.") : ready ? "Your Activity Chest is ready!" : $"Done for today. Tomorrow's chest: {ProgressionService.ChestFor(streak + 1).vitalis} Vitalis", 28, ready ? Gold : Dim).gameObject, 44);
            if (ready)
            {
                var b = Btn(c.transform, "OPEN ACTIVITY CHEST", Gold, OpenChest, 110, 42, Hex("2A1A00")); StartCoroutine(Breathe(b.transform));
            }
            else if (!active) Btn(c.transform, Partner() != null ? "TRAIN NOW (2 MIN)" : "FIND A FITBEAST", Vitalis, () => { var o = Partner(); if (o != null) Train(o); else S.Go(SceneIds.WorldMap); }, 100, 38);
        }

        private IEnumerator Breathe(Transform t) { while (t) { if (!ReducedMotion) t.localScale = Vector3.one * (1f + 0.035f * Mathf.Sin(Time.unscaledTime * 4f)); yield return null; } }

        private void OpenChest()
        {
            if (!P.ClaimChest(out var r)) return; Feedback.Reward();
            Celebrate.Show($"DAY {r.streak} ACTIVITY CHEST", $"+{r.vitalis} Vitalis\n+{r.xp} XP", Gold, null, 1, 0, false,
                (r.egg ? "...and an EGG! Walk 1 km to hatch it.\n" : "") + $"Keep your streak: day {r.streak + 1} pays {ProgressionService.ChestFor(r.streak + 1).vitalis} Vitalis" + (ProgressionService.ChestFor(r.streak + 1).egg ? " and an egg!" : "."),
                "NICE!", Rebuild);
        }

        private void EggsCard()
        {
            var eggs = P.Data.eggs; if (eggs.Count == 0) return;
            var c = CardPanel(_content, 140 + eggs.Count * 150, Card);
            Size(Label(c.transform, $"EGGS  {eggs.Count}/{ProgressionService.MaxEggs}   -   walk to hatch them", 30, Gold, TextAnchor.MiddleLeft, true).gameObject, 50);
            foreach (var e in eggs.ToList())
            {
                var row = Horizontal(c.transform, 20); Size(row.gameObject, 130); row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                var orb = Orb(row, Hex("F3E9D2"), "?", Hex("B58863"), 110); Size(orb.gameObject, 110, 110);
                var v = Vertical(row, 6); Size(v.gameObject).flexibleWidth = 1;
                float walked = P.EggWalked(e); bool ready = P.EggReady(e);
                Bar(v, walked / e.needM, ready ? Gold : Vitalis, 20);
                Size(Label(v, ready ? "Ready to hatch!" : $"{Mathf.Min(walked, e.needM) / 1000f:F2} / {e.needM / 1000f:F1} km walked", 30, ready ? Gold : Dim, TextAnchor.MiddleLeft, true).gameObject, 44);
                if (ready) { var id = e.id; var b = Btn(row, "HATCH", Gold, () => StartCoroutine(HatchRoutine(id)), 110, 38, Hex("2A1A00")); Size(b.gameObject, 110, 230); StartCoroutine(Breathe(b.transform)); }
            }
        }

        private IEnumerator HatchRoutine(string eggId)
        {
            var dim = Img(_canvas.transform, "Dialog", new Color(0.02f, 0.03f, 0.1f, .92f), false); Stretch(dim.rectTransform);
            var egg = Orb(dim.transform, Hex("F3E9D2"), "?", Hex("B58863"), 360); var er = egg.rectTransform; er.anchorMin = er.anchorMax = new Vector2(.5f, .55f); er.sizeDelta = new Vector2(360, 440);
            var l = Label(dim.transform, "Oh? The egg is moving...", 52, TextCol, TextAnchor.MiddleCenter, true); var lr = l.rectTransform; lr.anchorMin = new Vector2(0, .3f); lr.anchorMax = new Vector2(1, .3f); lr.sizeDelta = new Vector2(0, 120);
            for (int i = 0; i < 3; i++)
            {
                Feedback.Tap(); for (float t = 0; t < 0.45f; t += Time.unscaledDeltaTime) { egg.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * 40f) * (10f + i * 6f)); yield return null; }
                egg.transform.localRotation = Quaternion.identity; yield return new WaitForSecondsRealtime(0.35f - i * 0.08f);
            }
            var born = P.Hatch(eggId); Destroy(dim.gameObject);
            if (born == null) { Toast("Keep walking, it isn't ready yet."); Rebuild(); yield break; }
            var def = ContentDb.Get(born.creatureId); bool isNew = P.Data.creatures.Count(c => c.creatureId == born.creatureId) == 1;
            Celebrate.Show(isNew ? "NEW SPECIES DISCOVERED!" : "YOUR EGG HATCHED!", (born.shiny ? "SHINY " : "") + def.DisplayName + "!", born.shiny ? ShinyCol : Vitalis, def, 1, born.stars, born.shiny,
                $"+40 XP   +15 Vitalis\nTrain it with {ContentDb.Pretty(def.Exercise).ToLowerInvariant()} to evolve it.", "AWESOME!", Rebuild, "Train it now", () => Train(born));
        }
    }
}
