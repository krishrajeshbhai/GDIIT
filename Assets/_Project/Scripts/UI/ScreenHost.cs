using System;
using System.Collections;
using System.Linq;
using FitBeasts.Core;
using FitBeasts.Exercises;
using UnityEngine;
using UnityEngine.UI;
using static FitBeasts.UI.UiKit;

namespace FitBeasts.UI
{
    public enum ScreenKind { Bootstrap, MainMenu, Profile, Collection, Achievements, Settings, WorldMap, Battle, Missions, Analytics }

    /// <summary>One component per scene: builds that scene's UI from live save data. Scenes stay separate (plan section 4).</summary>
    public sealed partial class ScreenHost : MonoBehaviour
    {
        public ScreenKind kind;
        private Canvas _canvas; private RectTransform _content; private GameServices S => GameServices.Instance; private ProgressionService P => S.Prog;
        private float _safeTop;

        private void Start()
        {
            UiKit.TextScale = P.Data.settings.textScale; UiKit.ReducedMotion = P.Data.settings.reducedMotion;
            if (Camera.main) Camera.main.cullingMask &= ~((1 << ModelPreview.Layer) | (1 << StoryStage.Layer));
            Feedback.RefreshMusic();
            _canvas = NewCanvas(kind != ScreenKind.WorldMap);
            _safeTop = Mathf.Max(0, (Screen.height - Screen.safeArea.yMax) / Mathf.Max(0.01f, _canvas.scaleFactor));
            switch (kind)
            {
                case ScreenKind.Bootstrap: Splash(); break;
                case ScreenKind.MainMenu: Frame("FitBeasts GO", true); MainMenu(); break;
                case ScreenKind.Profile: Frame("Trainer Profile", true); Profile(); break;
                case ScreenKind.Collection: Frame("My FitBeasts", true); Collection(); break;
                case ScreenKind.Achievements: Frame("Achievements", true); Achievements(); break;
                case ScreenKind.Settings: Frame("Settings", false); Settings(); break;
                case ScreenKind.WorldMap: Frame("Explore", true); WorldMap(); break;
                case ScreenKind.Battle: Frame("Battle", true); Battle(); break;
                case ScreenKind.Missions: Frame("Quests", true); MissionsScreen(); break;
                case ScreenKind.Analytics: Frame("My Stats", true); Analytics(); break;
            }
            if (_content) EnterFx.Play(_content);
        }

        private void Update()
        {
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;
            if (_canvas && _canvas.transform.Find("Dialog") is Transform d) { Destroy(d.gameObject); return; }
            if (kind == ScreenKind.MainMenu) Application.Quit(); else if (kind != ScreenKind.Bootstrap) S.Go(SceneIds.MainMenu);
        }

        private void LateUpdate()
        {
            if (kind == ScreenKind.WorldMap) TickMap();
        }

        // ---------- frame ----------
        private void Frame(string title, bool nav)
        {
            float top = 190 + _safeTop;
            var h = Label(_canvas.transform, title, 76, TextCol, TextAnchor.MiddleLeft, true); var r = h.rectTransform;
            r.anchorMin = new Vector2(0, 1); r.anchorMax = new Vector2(1, 1); r.pivot = new Vector2(.5f, 1); r.offsetMin = new Vector2(56, -top); r.offsetMax = new Vector2(-56, -_safeTop - 30);
            _content = Scroll(_canvas.transform, 28, top, nav ? 200 : 40);
            if (!nav) { Btn(_canvas.transform, "Back", new Color(1, 1, 1, .15f), () => S.Go(SceneIds.MainMenu), 90, 34, TextCol); var b = _canvas.transform.GetChild(_canvas.transform.childCount - 1).GetComponent<RectTransform>(); b.anchorMin = new Vector2(1, 1); b.anchorMax = new Vector2(1, 1); b.pivot = new Vector2(1, 1); b.sizeDelta = new Vector2(220, 90); b.anchoredPosition = new Vector2(-50, -_safeTop - 50); return; }
            var chip = Img(_canvas.transform, "Chip", new Color(0.04f, 0.06f, 0.17f, .85f)); var cr = chip.rectTransform; cr.anchorMin = cr.anchorMax = new Vector2(1, 1); cr.pivot = new Vector2(1, 1); cr.sizeDelta = new Vector2(330, 84); cr.anchoredPosition = new Vector2(-40, -_safeTop - 56);
            chip.gameObject.AddComponent<Outline>().effectColor = new Color(0.18f, 0.9f, 0.77f, .4f);
            var cl = Label(chip.transform, $"Lv {P.Level}   <color=#2EE6C5>{P.Vitalis} Vitalis</color>", 32, Gold, TextAnchor.MiddleCenter, true); cl.supportRichText = true; Stretch(cl.rectTransform);
            r.offsetMax = new Vector2(-380, -_safeTop - 30);
            var bar = Img(_canvas.transform, "Nav", new Color(0.05f, 0.07f, 0.2f, .96f), false); var nr = bar.rectTransform; nr.anchorMin = Vector2.zero; nr.anchorMax = new Vector2(1, 0); nr.pivot = new Vector2(.5f, 0); nr.sizeDelta = new Vector2(0, 170);
            var row = Horizontal(bar.transform, 16); Stretch(row.GetComponent<RectTransform>(), 30, 24, 30, 24);
            NavBtn(row, "Home", SceneIds.MainMenu, ScreenKind.MainMenu); NavBtn(row, "Map", SceneIds.WorldMap, ScreenKind.WorldMap);
            NavBtn(row, "Beasts", SceneIds.Collection, ScreenKind.Collection); NavBtn(row, "Quests", SceneIds.Missions, ScreenKind.Missions);
            NavBtn(row, "Trainer", SceneIds.Profile, ScreenKind.Profile);
        }

        private void NavBtn(Transform row, string label, string scene, ScreenKind k)
        {
            bool cur = kind == k; Btn(row, label, cur ? Vitalis : new Color(1, 1, 1, .08f), () => { if (!cur) S.Go(scene); }, 120, 34, cur ? Hex("08122B") : TextCol);
        }

        private void Toast(string msg) { StartCoroutine(ToastRoutine(msg)); }
        private IEnumerator ToastRoutine(string msg)
        {
            var i = Img(_canvas.transform, "Toast", new Color(0.1f, 0.9f, 0.75f, .95f)); var r = i.rectTransform; r.anchorMin = r.anchorMax = new Vector2(.5f, 0); r.pivot = new Vector2(.5f, 0); r.anchoredPosition = new Vector2(0, 220); r.sizeDelta = new Vector2(900, 110);
            var l = Label(i.transform, msg, 36, Hex("08122B"), TextAnchor.MiddleCenter, true); Stretch(l.rectTransform); i.raycastTarget = false;
            yield return new WaitForSecondsRealtime(2.2f); Destroy(i.gameObject);
        }

        private void Rebuild() { foreach (Transform c in _content) Destroy(c.gameObject); StartCoroutine(Next()); }
        private IEnumerator Next() { yield return null; switch (kind) { case ScreenKind.MainMenu: MainMenu(); break; case ScreenKind.Achievements: Achievements(); break; case ScreenKind.Settings: Settings(); break; case ScreenKind.Collection: Collection(); break; case ScreenKind.Missions: MissionsScreen(); break; } }

        // ---------- screens ----------
        private void Splash()
        {
            var t = Label(_canvas.transform, "FitBeasts GO", 110, TextCol, TextAnchor.MiddleCenter, true); t.rectTransform.anchorMin = new Vector2(0, .5f); t.rectTransform.anchorMax = new Vector2(1, .5f); t.rectTransform.sizeDelta = new Vector2(0, 200); t.rectTransform.anchoredPosition = new Vector2(0, 60);
            var s = Label(_canvas.transform, "Move. Bond. Evolve.", 44, Vitalis, TextAnchor.MiddleCenter); s.rectTransform.anchorMin = new Vector2(0, .5f); s.rectTransform.anchorMax = new Vector2(1, .5f); s.rectTransform.sizeDelta = new Vector2(0, 80); s.rectTransform.anchoredPosition = new Vector2(0, -90);
            Invoke(nameof(ToMenu), 1.4f);
        }
        private void ToMenu() => S.Go(SceneIds.MainMenu);

        private void TrainerCard()
        {
            var c = CardPanel(_content, 300);
            var row = Horizontal(c.transform, 10); Size(row.gameObject, 80);
            Label(row, $"Level {P.Level}", 56, Gold, TextAnchor.MiddleLeft, true); Label(row, $"Vitalis  {P.Vitalis}", 44, Vitalis, TextAnchor.MiddleRight, true);
            Bar(c.transform, P.LevelProgress01, Vitalis, 26);
            Size(Label(c.transform, $"{P.Xp} / {ProgressionService.XpForLevel(P.Level + 1)} XP to next level", 32, Dim).gameObject, 50);
            Size(Label(c.transform, $"FitBeasts collected: {P.CreatureCount}", 32, Dim).gameObject, 50);
        }

        private void MainMenu()
        {
            Size(Label(_content, "Aetheria needs you, Trainer.", 40, Dim).gameObject, 60);
            TrainerCard();
            StreakCard();
            StoryCard();
            PartnerCard();
            Btn(_content, "EXPLORE & FIND FITBEASTS", Ember, () => S.Go(SceneIds.WorldMap), 170, 50, Hex("1A0B05"));
            Size(Label(_content, "Walk to a wild FitBeast on the map, tap it, then challenge it with real exercise.", 30, Dim).gameObject, 90);
            EggsCard();
            var row = Horizontal(_content, 20); Size(row.gameObject, 140);
            Btn(row, "Train partner", Vitalis, () => { var o = Partner(); if (o != null) Train(o); else Toast("Capture a FitBeast on the map first!"); }, 140, 40);
            Btn(row, "Battle", Hex("7C5CFF"), () => S.Go(SceneIds.Battle), 140, 40, TextCol);
            DailyCard();
            var r2 = Horizontal(_content, 20); Size(r2.gameObject, 110);
            Btn(r2, "Achievements", new Color(1, 1, 1, .12f), () => S.Go(SceneIds.Achievements), 110, 36, TextCol);
            Btn(r2, "Settings", new Color(1, 1, 1, .12f), () => S.Go(SceneIds.Settings), 110, 36, TextCol);
            StoryBeat();
        }

        private void DailyCard()
        {
            var d = DailyChallenge.For(DateTime.Now); int prog = Mathf.Min(d.Progress(P.Data), d.Target); bool claimed = P.DailyClaimed(d);
            var c = CardPanel(_content, 380, CardHi);
            Size(Label(c.transform, "DAILY CHALLENGE", 30, Gold, TextAnchor.MiddleLeft, true).gameObject, 44);
            Size(Label(c.transform, d.Title, 42, TextCol, TextAnchor.MiddleLeft, true).gameObject, 60);
            Bar(c.transform, prog / (float)d.Target, Gold, 24);
            Size(Label(c.transform, $"{prog} / {d.Target}   Reward: {d.RewardVitalis} Vitalis, {d.RewardXp} XP", 30, Dim).gameObject, 46);
            var b = Btn(c.transform, claimed ? "Claimed" : "Claim reward", claimed ? new Color(1, 1, 1, .12f) : Gold, () => { if (P.ClaimDaily(d)) { Feedback.Reward(); Toast($"+{d.RewardVitalis} Vitalis  +{d.RewardXp} XP"); Rebuild(); } }, 100, 38, claimed ? Dim : Hex("08122B"));
            b.interactable = !claimed && prog >= d.Target;
        }

        private void Profile()
        {
            TrainerCard();
            var d = P.Data; int wins = Core.Achievements.Wins(d), tot = d.encounters.Count;
            var c = CardPanel(_content, 460);
            Size(Label(c.transform, "STATS", 30, Gold, TextAnchor.MiddleLeft, true).gameObject, 44);
            foreach (var line in new[] { $"Encounters won: {wins} / {tot}", $"Validated reps: {Core.Achievements.TotalValidReps(d)}", $"Vitalis earned: {d.totalVitalisEarned}", $"Trainer ID: {d.playerId.Substring(0, 8)} (local only)" })
                Size(Label(c.transform, line, 36, TextCol).gameObject, 56);
            Size(Label(c.transform, $"Battles won: {Missions.Wins(d)}   Distance: {d.totalDistanceM / 1000f:F2} km", 36, TextCol).gameObject, 56);
            var pr = Horizontal(_content, 20); Size(pr.gameObject, 110);
            Btn(pr, "My Stats & Export", Vitalis, () => S.Go(SceneIds.Analytics), 110, 36);
            Btn(pr, "Achievements", new Color(1, 1, 1, .12f), () => S.Go(SceneIds.Achievements), 110, 36, TextCol);
            Section("VITALIS WALLET");
            if (d.vitalisTx.Count == 0) Empty("No Vitalis yet. Win an encounter to earn some.");
            foreach (var t in Enumerable.Reverse(d.vitalisTx).Take(10)) Row($"{t.reason}", (t.amount >= 0 ? "+" : "") + t.amount, t.amount >= 0 ? Vitalis : Danger, t.unix);
            Section("ENCOUNTER HISTORY");
            if (d.encounters.Count == 0) Empty("No encounters yet.");
            foreach (var e in Enumerable.Reverse(d.encounters).Take(25)) RowTap(e, $"{e.creatureId.ToUpper()} - {e.status} ({e.validReps}/{e.targetReps})", e.status == EncounterStatus.Success ? "WIN" : "-", e.status == EncounterStatus.Success ? Gold : Dim, e.endUnix);
        }

        private void Section(string t) => Size(Label(_content, t, 32, Gold, TextAnchor.LowerLeft, true).gameObject, 70);
        private void Empty(string t) => Size(Label(_content, t, 32, Dim).gameObject, 80);
        private void RowTap(EncounterRecord e, string left, string right, Color rc, long unix)
        {
            Row(left, right, rc, unix); var row = _content.GetChild(_content.childCount - 1).gameObject;
            var b = row.AddComponent<Button>(); b.targetGraphic = row.GetComponent<Image>(); var cap = e; b.onClick.AddListener(() => ExportSingle(cap));
        }

        private void Row(string left, string right, Color rc, long unix)
        {
            var c = Img(_content, "Row", Card); Size(c.gameObject, 110); var h = c.gameObject.AddComponent<HorizontalLayoutGroup>(); h.padding = new RectOffset(32, 32, 10, 10); h.childControlWidth = h.childControlHeight = true; h.childForceExpandWidth = true;
            var v = Vertical(c.transform, 0); Label(v, left, 34, TextCol); Label(v, DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime().ToString("dd MMM, HH:mm"), 26, Dim);
            var r = Label(c.transform, right, 42, rc, TextAnchor.MiddleRight, true); Size(r.gameObject, -1, 180);
        }

        private void Achievements()
        {
            foreach (var a in Core.Achievements.All)
            {
                int prog = Mathf.Min(a.Progress(P.Data), a.Target); bool claimed = P.Data.claimedAchievements.Contains(a.Id), ready = prog >= a.Target && !claimed;
                var c = CardPanel(_content, 330, claimed ? Hex("14301F") : Card);
                Size(Label(c.transform, a.Title, 44, claimed ? Vitalis : TextCol, TextAnchor.MiddleLeft, true).gameObject, 56);
                Size(Label(c.transform, a.Desc, 30, Dim).gameObject, 44);
                Bar(c.transform, prog / (float)a.Target, claimed ? Vitalis : Gold, 20);
                var row = Horizontal(c.transform, 20); Size(row.gameObject, 80);
                row.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
                Size(Label(row, $"{prog}/{a.Target}   +{a.RewardVitalis} Vitalis  +{a.RewardXp} XP", 28, Dim).gameObject).flexibleWidth = 1;
                var cap = a; var b = Btn(row, claimed ? "Done" : ready ? "Claim" : "Locked", ready ? Gold : new Color(1, 1, 1, .12f), () => { if (P.ClaimAchievement(cap)) { Feedback.Reward(); Toast("Achievement claimed: " + cap.Title); Rebuild(); } }, 80, 32, ready ? Hex("08122B") : Dim);
                b.interactable = ready; Size(b.gameObject, -1, 220).flexibleWidth = 0;
            }
        }

        private void Settings()
        {
            var s = P.Data.settings;
            Toggle("Music", s.music, v => { s.music = v; P.SaveSettings(); Feedback.RefreshMusic(); }); Toggle("Sound effects", s.sound, v => s.sound = v); Toggle("Haptics", s.haptics, v => s.haptics = v);
            Toggle("Reduced motion", s.reducedMotion, v => { s.reducedMotion = v; UiKit.ReducedMotion = v; }); Toggle("Show body skeleton in AR", s.showSkeleton, v => s.showSkeleton = v);
            Section("TEXT SIZE");
            var row = Horizontal(_content, 20); Size(row.gameObject, 110);
            foreach (var sc in new[] { 1f, 1.15f, 1.3f }) { float f = sc; Btn(row, $"{Mathf.RoundToInt(f * 100)}%", Mathf.Approximately(s.textScale, f) ? Vitalis : new Color(1, 1, 1, .12f), () => { s.textScale = f; P.SaveSettings(); S.Go(SceneIds.Settings); }, 110, 36, Mathf.Approximately(s.textScale, f) ? Hex("08122B") : TextCol); }
            Section("PRIVACY");
            Label(_content, "Pose tracking runs only on this device. No camera video or face images are recorded or uploaded. Your progress is stored locally and tied to an anonymous ID.", 32, Dim);
            Section("SAFETY");
            Label(_content, "Exercise only in a clear, safe, indoor or private space. Stop if you feel pain or dizziness. Never use the app while crossing roads.", 32, Dim);
            Section("HELP & DATA");
            Btn(_content, "Export diagnostics log", new Color(1, 1, 1, .12f), () => { var path = GameServices.DiagnosticsPath; var bytes = System.IO.File.Exists(path) ? System.IO.File.ReadAllBytes(path) : System.Text.Encoding.UTF8.GetBytes("No errors recorded."); string w = FitBeasts.Platform.ShareService.Save(Exporter.FileName("diagnostics", "txt", DateTime.Now), "text/plain", bytes, true, out var err); Toast(w != null ? "Saved: " + w : "Failed: " + err); }, 100, 34, TextCol);
            Btn(_content, "My Stats & data export", new Color(1, 1, 1, .12f), () => S.Go(SceneIds.Analytics), 100, 34, TextCol);
            Size(Label(_content, $"FitBeasts GO v{Application.version}. Fonts: Lilita One and Atkinson Hyperlegible (SIL Open Font License).", 24, Dim).gameObject, 70);
            Btn(_content, "Reset all progress", Danger, () => Dialog(_canvas.transform, "Reset all progress?", "This permanently deletes your FitBeasts, XP, Vitalis and history on this device. It cannot be undone.", "Reset", () => { P.ResetAll(); S.Go(SceneIds.MainMenu); }, "Cancel"), 110, 38, Hex("2B0710"));
        }

        private void Toggle(string label, bool on, Action<bool> set)
        {
            Button b = null; bool v = on;
            b = Btn(_content, "", new Color(1, 1, 1, .1f), () => { v = !v; set(v); P.SaveSettings(); Refresh(b, label, v); }, 110, 38, TextCol); Refresh(b, label, v);
        }
        private static void Refresh(Button b, string label, bool v) { var t = b.GetComponentInChildren<Text>(); t.text = $"{label}:  {(v ? "ON" : "OFF")}"; t.color = v ? Vitalis : Dim; }
    }
}
