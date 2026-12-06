using System;
using System.Linq;
using FitBeasts.Core;
using UnityEngine;
using UnityEngine.UI;
using static FitBeasts.UI.UiKit;

namespace FitBeasts.UI
{
    /// <summary>Creature-facing screens: partner card, 3D collection, Bond/Train/Evolve, and the story director.</summary>
    public sealed partial class ScreenHost
    {
        static readonly Color PartnerBg = Hex("1B2350");

        private OwnedCreature Partner() => P.Data.creatures.OrderByDescending(c => c.stage).ThenByDescending(c => c.bondReps).ThenBy(c => c.capturedAtUnix).FirstOrDefault();

        private void PartnerCard()
        {
            var o = Partner(); var c = CardPanel(_content, 470, PartnerBg); c.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(24, 24, 20, 20);
            var h = Horizontal(c.transform, 20); Size(h.gameObject, 420); h.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            if (o == null)
            {
                Size(Orb(h, new Color(1, 1, 1, .08f), "?", Dim, 300).gameObject, 300, 300);
                var v0 = Vertical(h, 12); Size(v0.gameObject).flexibleWidth = 1; v0.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
                Size(Label(v0, "No partner yet", 46, TextCol, TextAnchor.MiddleLeft, true).gameObject, 70);
                Size(Label(v0, "Wild FitBeasts bond only with trainers who really move. Find one and complete its challenge!", 30, Dim).gameObject, 200);
                return;
            }
            var def = ContentDb.Get(o.creatureId);
            Size(ModelPreview.Create(h, def, o.stage, 512, PartnerBg, o.shiny).gameObject, 380, 380);
            var v = Vertical(h, 10); Size(v.gameObject).flexibleWidth = 1;
            Size(Label(v, "YOUR PARTNER", 26, Vitalis, TextAnchor.MiddleLeft, true).gameObject, 40);
            Size(Label(v, def.NameAt(o.stage), 56, TextCol, TextAnchor.MiddleLeft, true).gameObject, 74);
            Size(Label(v, $"{(o.shiny ? "Shiny - " : "")}{def.Element} - Stage {o.stage}/3", 28, o.shiny ? ShinyCol : Dim).gameObject, 40);
            Stars(v, o.stars, 40).GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.MiddleLeft;
            BondBar(v, o);
            Btn(v, "TRAIN", Gold, () => Train(o), 100, 40, Hex("1A0B05"));
        }

        private void BondBar(Transform parent, OwnedCreature o)
        {
            if (o.stage >= ProgressionService.MaxStage) { Size(Label(parent, "Fully evolved", 28, Gold, TextAnchor.MiddleLeft, true).gameObject, 40); return; }
            int need = ProgressionService.BondNeeded(o.stage); var def = ContentDb.Get(o.creatureId);
            Bar(parent, o.bondReps / (float)need, Gold, 20);
            Size(Label(parent, $"Bond {o.bondReps}/{need} {ContentDb.Pretty(def.Exercise).ToLowerInvariant()} to evolve", 26, Dim).gameObject, 40);
        }

        private void Train(OwnedCreature o) { S.PendingTrainInstance = o.instanceId; S.Go(SceneIds.AREncounter); }

        private void Collection()
        {
            Size(Label(_content, $"Discovered {P.OwnedSpecies()} / {ContentDb.All.Length} species. Train a FitBeast with its signature exercise to evolve it.", 30, Dim).gameObject, 90);
            var grid = new GameObject("Grid", typeof(RectTransform), typeof(GridLayoutGroup)); grid.transform.SetParent(_content, false);
            var g = grid.GetComponent<GridLayoutGroup>(); g.cellSize = new Vector2(470, 660); g.spacing = new Vector2(30, 30); g.constraint = GridLayoutGroup.Constraint.FixedColumnCount; g.constraintCount = 2;
            foreach (var def in ContentDb.All)
            {
                var o = P.Data.creatures.Where(c => c.creatureId == def.Id).OrderByDescending(c => c.stage).ThenByDescending(c => c.shiny).ThenByDescending(c => c.stars).ThenByDescending(c => c.bondReps).FirstOrDefault(); bool have = o != null;
                int owned = P.Data.creatures.Count(c => c.creatureId == def.Id);
                var bg = have ? Card : Hex("0F1330");
                var card = Img(grid.transform, "Beast", bg); card.gameObject.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, .35f);
                var v = card.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(22, 22, 20, 20); v.spacing = 6; v.childControlHeight = v.childControlWidth = true; v.childForceExpandHeight = false;
                if (have) Size(ModelPreview.Create(card.transform, def, o.stage, 384, bg, o.shiny).gameObject, 300);
                else Size(Orb(card.transform, new Color(1, 1, 1, .08f), "?", Dim, 200).gameObject, 300);
                Size(Label(card.transform, have ? def.NameAt(o.stage) : "Undiscovered", 44, have ? TextCol : Dim, TextAnchor.MiddleCenter, true).gameObject, 60);
                Size(Label(card.transform, have ? $"{def.Element}  -  Stage {o.stage}/3" : $"Hint: {ContentDb.Pretty(def.Exercise)}", 26, have ? Gold : Dim, TextAnchor.MiddleCenter).gameObject, 36);
                if (!have) continue;
                Stars(card.transform, o.stars, 34);
                if (o.shiny || owned > 1) Size(Label(card.transform, (o.shiny ? "SHINY  " : "") + (owned > 1 ? $"x{owned}" : ""), 24, o.shiny ? ShinyCol : Dim, TextAnchor.MiddleCenter, true).gameObject, 30);
                if (o.stage < ProgressionService.MaxStage) { Bar(card.transform, o.bondReps / (float)ProgressionService.BondNeeded(o.stage), Gold, 14); Size(Label(card.transform, $"Bond {o.bondReps}/{ProgressionService.BondNeeded(o.stage)}", 24, Dim, TextAnchor.MiddleCenter).gameObject, 32); }
                var cap = o; var bt = card.gameObject.AddComponent<Button>(); bt.targetGraphic = card; bt.onClick.AddListener(() => Detail(cap)); card.gameObject.AddComponent<PressFx>();
            }
        }

        private void Detail(OwnedCreature o)
        {
            var def = ContentDb.Get(o.creatureId); int count = P.Data.creatures.Count(c => c.creatureId == def.Id);
            var dim = Img(_canvas.transform, "Dialog", new Color(0, 0, 0, .75f), false); Stretch(dim.rectTransform);
            var box = Img(dim.transform, "Box", CardHi); var rt = box.rectTransform; rt.anchorMin = new Vector2(.04f, .5f); rt.anchorMax = new Vector2(.96f, .5f); rt.pivot = new Vector2(.5f, .5f); rt.offsetMin = rt.offsetMax = Vector2.zero; box.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var v = box.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(40, 40, 36, 36); v.spacing = 14; v.childControlHeight = v.childControlWidth = true; v.childForceExpandHeight = false;
            Size(ModelPreview.Create(box.transform, def, o.stage, 640, CardHi, o.shiny).gameObject, 560);
            Stars(box.transform, o.stars, 64);
            Size(Label(box.transform, (o.shiny ? "Shiny " : "") + def.NameAt(o.stage), 64, TextCol, TextAnchor.MiddleCenter, true).gameObject, 84);
            Size(Label(box.transform, $"{(o.shiny ? "SHINY  -  " : "")}{def.Element} {def.Rarity}  -  Stage {o.stage} of 3  -  owned x{count}" + (string.IsNullOrEmpty(o.grade) ? "" : o.fromEgg ? "  -  hatched" : $"  -  caught with grade {o.grade}"), 30, o.shiny ? ShinyCol : Gold, TextAnchor.MiddleCenter).gameObject, 44);
            var f = Fighter.From(def, o.stage, P.Level, "", o.bondReps, o.stars, o.shiny);
            Size(Label(box.transform, $"Battle stats: HP {f.MaxHp}   ATK {f.Atk}   DEF {f.Def}   SPD {f.Spd}\nSignature exercise: {ContentDb.Pretty(def.Exercise)}\nBonded {DateTimeOffset.FromUnixTimeSeconds(o.capturedAtUnix).ToLocalTime():dd MMM yyyy}", 30, Dim, TextAnchor.MiddleCenter).gameObject, 140);
            if (o.stage < ProgressionService.MaxStage)
            {
                Size(Label(box.transform, $"Next form: {def.NameAt(o.stage + 1)}", 34, TextCol, TextAnchor.MiddleCenter, true).gameObject, 50);
                BondBar(box.transform, o);
            }
            var row = Horizontal(box.transform, 20); Size(row.gameObject, 130);
            Btn(row, "Close", new Color(1, 1, 1, .15f), () => Destroy(dim.gameObject), 120, 38, TextCol);
            if (P.EvolveBlocker(o) == null) Btn(row, "EVOLVE!", Gold, () => { string a = def.NameAt(o.stage), b = def.NameAt(o.stage + 1); if (P.Evolve(o.instanceId)) { Destroy(dim.gameObject); Feedback.Evolve(); StoryPlayer.Play(_canvas, new System.Collections.Generic.List<StoryLine> { new StoryLine(StoryScript.Nova, $"Your training paid off: {a} evolved into {b}!") }, Rebuild, "EVOLUTION", b); } }, 120, 40, Hex("1A0B05"));
            else Btn(row, "TRAIN", Gold, () => Train(o), 120, 40, Hex("1A0B05"));
        }

        // ---------- story director ----------
        private void StoryBeat()
        {
            var d = P.Data;
            if (!d.seenStory.Contains("prologue")) { StoryPlayer.Play(_canvas, StoryScript.Prologue, () => { P.MarkStorySeen("prologue"); P.MarkIntroSeen(); StoryBeat(); }, "FITBEASTS GO", "Aetheria"); return; }
            int ci = Missions.CurrentChapter(d);
            if (ci < Missions.Story.Count && !d.seenStory.Contains($"ch{ci}_intro"))
                StoryPlayer.Play(_canvas, StoryScript.Intro[ci], () => P.MarkStorySeen($"ch{ci}_intro"), $"CHAPTER {ci + 1}", Missions.Story[ci].Title.Substring(3));
        }

        private void ClaimChapter(StoryChapter ch)
        {
            if (!P.ClaimStory(ch)) return; Feedback.Success();
            StoryPlayer.Play(_canvas, StoryScript.Outro[ch.Index], () => { P.MarkStorySeen($"ch{ch.Index}_outro"); Rebuild(); StoryBeat(); }, "CHAPTER COMPLETE", ch.Title.Substring(3));
        }

        private void ContinueStory(int ci)
        {
            switch (ci)
            {
                case 1: case 5: S.Go(SceneIds.Battle); break;
                case 3: case 4: { var o = Partner(); if (o != null) Train(o); else S.Go(SceneIds.WorldMap); break; }
                default: S.Go(SceneIds.WorldMap); break;
            }
        }

        private void StoryCard()
        {
            int ci = Missions.CurrentChapter(P.Data); var c = CardPanel(_content, 330, Hex("221B4F")); c.AddComponent<Outline>().effectColor = new Color(0.49f, 0.36f, 1f, .5f);
            var h = Horizontal(c.transform, 20); Size(h.gameObject, 270); h.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
            var por = Orb(h, Hex("7C5CFF"), "N", TextCol, 150); Size(por.gameObject, 150, 150);
            var v = Vertical(h, 8); Size(v.gameObject).flexibleWidth = 1;
            if (ci >= Missions.Story.Count)
            {
                Size(Label(v, "PROFESSOR NOVA", 26, Gold, TextAnchor.MiddleLeft, true).gameObject, 40);
                Size(Label(v, "\"Aetheria is safe because of you. Keep moving, trainer!\"", 32, TextCol).gameObject, 120); return;
            }
            var ch = Missions.Story[ci]; int prog = Mathf.Min(ch.Progress(P.Data), ch.Target); bool ready = prog >= ch.Target;
            Size(Label(v, $"CHAPTER {ci + 1}: {ch.Title.Substring(3).ToUpperInvariant()}", 26, Gold, TextAnchor.MiddleLeft, true).gameObject, 40);
            Size(Label(v, ready ? "\"You did it! Come, let me show you what happened...\"" : $"\"{ch.Objective}. I'll be watching!\"", 30, TextCol).gameObject, 84);
            Bar(v, prog / (float)ch.Target, Vitalis, 16);
            var b = Btn(v, ready ? "COMPLETE CHAPTER" : $"CONTINUE  ({prog}/{ch.Target})", ready ? Gold : Hex("7C5CFF"), () => { if (ready) ClaimChapter(ch); else ContinueStory(ci); }, 90, 34, ready ? Hex("1A0B05") : TextCol);
            if (ready && !ReducedMotion) StartCoroutine(PulseForever(b.transform));
        }

        private System.Collections.IEnumerator PulseForever(Transform t) { while (t) { yield return Tween.Pop(t, 1.05f, 0.5f); yield return new WaitForSecondsRealtime(0.6f); } }
    }
}
