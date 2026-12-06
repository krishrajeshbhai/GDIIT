using System;
using FitBeasts.Core;
using Object = UnityEngine.Object;
using UnityEngine;
using UnityEngine.UI;
using static FitBeasts.UI.UiKit;

namespace FitBeasts.UI
{
    /// <summary>Game HUD for the AR encounter: compact top bar, rep counter, timer, one coaching line and big controls.
    /// Leaves the middle of the screen clear for the player's body. Debug numbers live behind the "i" button.</summary>
    public sealed class EncounterHud
    {
        public Action OnStartStop, OnMenu, OnDebug; public Action<int> OnPickExercise;
        private readonly RectTransform _safe; private readonly Canvas _canvas;
        private Text _name, _element, _body, _reps, _repsSub, _timer, _coach, _start; private Image _bodyBg, _timerBg, _startBg, _orb; private Button[] _chips;
        private GameObject _result; private float _pulse, _comboT; private RectTransform _repsRt, _meterFill; private Image _meterImg; private Text _meterLabel, _combo; private string _sub = ""; private GameObject _creaturePanel; private ModelPreview _creaturePreview; private string _startOverride; private GameObject _chipRow;
        private readonly System.Collections.Generic.List<(Text t, float age)> _floats = new System.Collections.Generic.List<(Text, float)>();

        public EncounterHud(string[] chipLabels)
        {
            _canvas = NewCanvas(false); _canvas.sortingOrder = 10;
            _safe = new GameObject("Safe", typeof(RectTransform)).GetComponent<RectTransform>(); _safe.SetParent(_canvas.transform, false);
            var sa = Screen.safeArea; _safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height); _safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height); _safe.offsetMin = _safe.offsetMax = Vector2.zero;

            // top bar
            var bar = Img(_safe, "TopBar", new Color(0.03f, 0.05f, 0.14f, .93f)); Place(bar.rectTransform, 0, 1, 1, 1, 24, -184, -24, -24);
            var menu = Btn(bar.transform, "Menu", new Color(1, 1, 1, .14f), () => OnMenu?.Invoke(), 110, 36, TextCol); Place(menu.GetComponent<RectTransform>(), 0, .5f, 0, .5f, 20, -55, 210, 55);
            _orb = Img(bar.transform, "Orb", Ember, false); _orb.sprite = Circle; Place(_orb.rectTransform, 0, .5f, 0, .5f, 240, -45, 330, 45);
            _name = Label(bar.transform, "Pyro", 48, TextCol, TextAnchor.LowerLeft, true); Place(_name.rectTransform, 0, .5f, 1, .5f, 350, 0, -260, 62);
            _element = Label(bar.transform, "Fire", 26, Dim, TextAnchor.UpperLeft); _element.horizontalOverflow = HorizontalWrapMode.Overflow; Place(_element.rectTransform, 0, .5f, 1, .5f, 350, -40, -260, 0);
            var mb = Img(bar.transform, "Meter", new Color(1, 1, 1, .12f)); Place(mb.rectTransform, 0, 0, 1, 0, 350, 16, -260, 34);
            _meterImg = Img(mb.transform, "Fill", Vitalis); _meterFill = _meterImg.rectTransform; _meterFill.anchorMin = Vector2.zero; _meterFill.anchorMax = new Vector2(0.02f, 1); _meterFill.offsetMin = _meterFill.offsetMax = Vector2.zero;
            _meterLabel = Label(bar.transform, "", 22, Dim, TextAnchor.LowerLeft); _meterLabel.gameObject.SetActive(false);
            _combo = Label(_safe, "", 64, Gold, TextAnchor.MiddleCenter, true); Place(_combo.rectTransform, .3f, 1, 1, 1, 0, -430, -130, -330);
            _bodyBg = Img(bar.transform, "Body", new Color(1, 1, 1, .12f)); Place(_bodyBg.rectTransform, 1, .5f, 1, .5f, -250, -45, -20, 45);
            _body = Label(_bodyBg.transform, "No body", 30, TextCol, TextAnchor.MiddleCenter, true); Stretch(_body.rectTransform);

            // reps card (top-left) + timer (top-right) + info
            var rc = Img(_safe, "Reps", new Color(0.03f, 0.05f, 0.14f, .9f)); Place(rc.rectTransform, 0, 1, 0, 1, 24, -540, 384, -316);
            _repsRt = rc.rectTransform;
            _reps = Label(rc.transform, "0", 110, TextCol, TextAnchor.MiddleCenter, true); Place(_reps.rectTransform, 0, 0, 1, 1, 0, 70, 0, 0);
            _repsSub = Label(rc.transform, "/ 10 SQUATS", 26, Dim, TextAnchor.MiddleCenter, true); Place(_repsSub.rectTransform, 0, 0, 1, 0, 0, 10, 0, 80);
            _timerBg = Img(_safe, "Timer", new Color(0.03f, 0.05f, 0.14f, .9f)); Place(_timerBg.rectTransform, 1, 1, 1, 1, -264, -426, -24, -316);
            _timer = Label(_timerBg.transform, "1:30", 60, TextCol, TextAnchor.MiddleCenter, true); Stretch(_timer.rectTransform);
            var info = Btn(_safe, "i", new Color(1, 1, 1, .14f), () => OnDebug?.Invoke(), 90, 40, TextCol); Place(info.GetComponent<RectTransform>(), 1, 1, 1, 1, -114, -536, -24, -446);

            // bottom: coach, chips, start
            var coach = Img(_safe, "Coach", new Color(0.03f, 0.05f, 0.14f, .93f)); Place(coach.rectTransform, 0, 1, 1, 1, 24, -304, -24, -196);
            _coach = Label(coach.transform, "", 34, TextCol, TextAnchor.MiddleCenter, true); Stretch(_coach.rectTransform, 24, 0, 24, 0);
            var row = Horizontal(_safe, 12); Place(row, 0, 0, 1, 0, 24, 196, -24, 276); _chipRow = row.gameObject;
            _chips = new Button[chipLabels.Length];
            for (int i = 0; i < chipLabels.Length; i++) { int k = i; _chips[i] = Btn(row, chipLabels[i], new Color(1, 1, 1, .14f), () => OnPickExercise?.Invoke(k), 80, 28, TextCol); }
            var sb = Btn(_safe, "START", Ember, () => OnStartStop?.Invoke(), 150, 56, Hex("1A0B05")); Place(sb.GetComponent<RectTransform>(), 0, 0, 1, 0, 24, 30, -24, 176);
            _startBg = sb.GetComponent<Image>(); _start = sb.GetComponentInChildren<Text>();
        }

        private static void Place(RectTransform r, float ax0, float ay0, float ax1, float ay1, float l, float b, float rt, float t)
        { r.anchorMin = new Vector2(ax0, ay0); r.anchorMax = new Vector2(ax1, ay1); r.pivot = new Vector2(.5f, .5f); r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(rt, t); }

        public void SetCreature(CreatureDef d, int index)
        {
            _name.text = d.DisplayName; _sub = $"{d.Element}"; _element.text = _sub; _orb.color = ElementColor(d.Element);
            for (int i = 0; i < _chips.Length; i++)
            {
                bool on = i == index; _chips[i].GetComponent<Image>().color = on ? Vitalis : new Color(1, 1, 1, .14f);
                _chips[i].GetComponentInChildren<Text>().color = on ? Hex("08122B") : TextCol;
            }
        }

        /// <summary>0 = no body, 1 = partial (legs missing), 2 = full body.</summary>
        public void SetBody(int level)
        {
            _body.text = level == 2 ? "Body OK" : level == 1 ? "Step back" : "No body";
            _bodyBg.color = level == 2 ? new Color(0.18f, 0.9f, 0.77f, .9f) : level == 1 ? new Color(1f, 0.78f, 0.34f, .9f) : new Color(1, 1, 1, .14f);
            _body.color = level == 0 ? TextCol : Hex("08122B");
        }

        public void SetReps(int done, int target, string exercise) { _reps.text = done.ToString(); _repsSub.text = $"/ {target} {exercise.ToUpperInvariant()}"; }
        public void SetTimer(float secondsLeft) { bool on = secondsLeft >= 0; _timerBg.gameObject.SetActive(on); if (on) { int s = Mathf.CeilToInt(secondsLeft); _timer.text = $"{s / 60}:{s % 60:00}"; _timer.color = s <= 10 ? Danger : TextCol; } }
        public void SetCoach(string s) { if (_coach.text != s) _coach.text = s; }
        public void SetRunning(bool r) { _start.text = _startOverride ?? (r ? "STOP" : "START"); _startBg.color = r ? new Color(1, 1, 1, .2f) : Ember; _start.color = r ? TextCol : Hex("1A0B05"); foreach (var c in _chips) c.interactable = !r; }
        public void SetVisible(bool v) => _safe.gameObject.SetActive(v);
        public void SetChipsVisible(bool v) => _chipRow.SetActive(v);
        /// <summary>Front-camera phase: the creature watches you train from a panel and reacts to every rep.</summary>
        public void ShowCreature(CreatureDef d, int stage)
        {
            if (_creaturePanel) Object.Destroy(_creaturePanel);
            var p = Img(_safe, "CreaturePanel", new Color(0.03f, 0.05f, 0.14f, .93f)); _creaturePanel = p.gameObject; Place(p.rectTransform, 1, 1, 1, 1, -344, -900, -24, -556);
            p.gameObject.AddComponent<Outline>().effectColor = new Color(ElementColor(d.Element).r, ElementColor(d.Element).g, ElementColor(d.Element).b, .6f);
            var raw = ModelPreview.Create(p.transform, d, stage, 320, new Color(0.04f, 0.06f, 0.17f)); Stretch(raw.rectTransform, 8, 40, 8, 8); _creaturePreview = raw.GetComponent<ModelPreview>();
            var l = Label(p.transform, d.NameAt(stage), 30, TextCol, TextAnchor.MiddleCenter, true); Place(l.rectTransform, 0, 0, 1, 0, 0, 4, 0, 44);
        }
        private GameObject _mini;
        /// <summary>Live GPS minimap in the top-right corner while the creature is revealed in AR.</summary>
        public void ShowMinimap(Texture rt)
        {
            if (_mini) Object.Destroy(_mini);
            var frame = Img(_safe, "Minimap", new Color(0.03f, 0.1f, 0.14f, 1f), false); frame.sprite = Circle; _mini = frame.gameObject; Place(frame.rectTransform, 1, 1, 1, 1, -324, -660, -24, -360);
            frame.gameObject.AddComponent<Outline>().effectColor = new Color(0.18f, 0.9f, 0.77f, .8f);
            var mask = Img(frame.transform, "Mask", Color.white, false); mask.sprite = Circle; Stretch(mask.rectTransform, 8, 8, 8, 8); mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var raw = new GameObject("Map", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); raw.transform.SetParent(mask.transform, false); Stretch(raw.rectTransform); raw.texture = rt; raw.raycastTarget = false;
        }
        /// <summary>Front-camera phase: shrink the bottom button so it does not cover the player's legs.</summary>
        public void CompactStart() { var r = _startBg.rectTransform; r.anchorMin = new Vector2(.28f, 0); r.anchorMax = new Vector2(.72f, 0); r.offsetMin = new Vector2(0, 24); r.offsetMax = new Vector2(0, 124); _start.fontSize = 40; }
        public void HideMinimap() { if (_mini) Object.Destroy(_mini); }
        public void BumpCreature() { if (_creaturePreview) _creaturePreview.Bump(); }
        public void SetStartLabel(string overrideText) => _startOverride = overrideText;
        private bool _startShown = true;
        /// <summary>CAPTURE only appears once the beast is actually in view.</summary>
        public void SetStartVisible(bool v)
        {
            if (v == _startShown) return; _startShown = v; _startBg.gameObject.SetActive(v);
            if (v) { _startBg.transform.localScale = Vector3.one * 0.6f; _popStart = 1f; }
        }
        private float _popStart; private Image _pointer;
        /// <summary>Edge arrow pointing towards an off-screen beast (dir in screen space), or null to hide.</summary>
        public void SetPointer(Vector2? dir)
        {
            if (dir == null) { if (_pointer) _pointer.gameObject.SetActive(false); return; }
            if (!_pointer) { _pointer = Img(_canvas.transform, "Pointer", Gold, false); _pointer.sprite = Arrow; _pointer.raycastTarget = false; var pr = _pointer.rectTransform; pr.anchorMin = pr.anchorMax = new Vector2(.5f, .5f); pr.sizeDelta = new Vector2(150, 150); }
            _pointer.gameObject.SetActive(true); var d = dir.Value; var size = ((RectTransform)_canvas.transform).rect.size;
            float k = Mathf.Min((size.x * 0.5f - 110) / Mathf.Max(0.01f, Mathf.Abs(d.x)), (size.y * 0.5f - 420) / Mathf.Max(0.01f, Mathf.Abs(d.y)));
            _pointer.rectTransform.anchoredPosition = d * k + d * Mathf.Sin(Time.unscaledTime * 6f) * 14f;
            _pointer.rectTransform.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
        }
        public void SetTitle(string name, string sub) { _name.text = name; _sub = sub; _element.text = sub; }
        /// <summary>Top-bar meter: how calm the wild beast is (capture) or Bond towards the next evolution (training).</summary>
        public void SetMeter(float v01, string label, Color c) { _meterFill.anchorMax = new Vector2(Mathf.Clamp(v01, 0.02f, 1f), 1); _meterImg.color = c; string t = string.IsNullOrEmpty(label) ? _sub : $"{_sub}  -  {label}"; if (_element.text != t) _element.text = t; }
        public void Combo(int n) { if (n < 2) { _combo.text = ""; return; } _combo.text = $"COMBO x{n}"; _comboT = 1f; }
        public void Float(string text, Color c)
        {
            var t = Label(_safe, text, 72, c, TextAnchor.MiddleCenter, true); var r = t.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0, 1); r.sizeDelta = new Vector2(320, 110); r.anchoredPosition = new Vector2(204, -430);
            _floats.Add((t, 0f));
        }
        /// <summary>Damage number over the creature panel (or the middle of the screen in AR).</summary>
        public void FloatAtCreature(string text, Color c, int size = 80)
        {
            var t = Label(_safe, text, size, c, TextAnchor.MiddleCenter, true); var r = t.rectTransform; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            if (_creaturePanel) { r.anchorMin = r.anchorMax = new Vector2(1, 1); r.anchoredPosition = new Vector2(-184 + UnityEngine.Random.Range(-60f, 60f), -640); }
            else { r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.anchoredPosition = new Vector2(UnityEngine.Random.Range(-80f, 80f), 120); }
            r.sizeDelta = new Vector2(420, 130); _floats.Add((t, 0f));
        }
        private float _shake; private Text _announce; private float _announceT; private Image _flashImg; private float _flashT;
        /// <summary>The beast takes a hit: panel wobble, red flash, squash.</summary>
        public void HitCreature(bool crit) { _shake = crit ? 1.6f : 1f; if (_creaturePreview) { _creaturePreview.Bump(); _creaturePreview.Flash(crit ? Gold : Danger); } }
        /// <summary>Big centre banner ("FIGHT!", "FINISH IT!").</summary>
        public void Announce(string text, Color c)
        {
            if (!_announce) { _announce = Label(_canvas.transform, "", 110, c, TextAnchor.MiddleCenter, true); var r = _announce.rectTransform; r.anchorMin = new Vector2(0, .5f); r.anchorMax = new Vector2(1, .5f); r.sizeDelta = new Vector2(0, 260); r.anchoredPosition = new Vector2(0, 80); _announce.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, .6f); }
            _announce.text = text; _announce.color = c; _announceT = 1.4f;
        }
        public void FlashScreen(Color c)
        {
            if (!_flashImg) { _flashImg = Img(_canvas.transform, "Flash", Color.clear, false); Stretch(_flashImg.rectTransform); _flashImg.raycastTarget = false; }
            _flashImg.transform.SetAsLastSibling(); _flashImg.color = c; _flashT = 1f;
        }
        public void Pulse() => _pulse = 1f;

        public void Tick(float dt)
        {
            _pulse = Mathf.Max(0f, _pulse - dt * 3f);
            _repsRt.localScale = Vector3.one * (1f + 0.18f * Mathf.Sin(_pulse * Mathf.PI));
            _reps.color = Color.Lerp(TextCol, Vitalis, _pulse);
            _comboT = Mathf.Max(0f, _comboT - dt * 0.6f); _combo.transform.localScale = Vector3.one * (1f + 0.25f * Mathf.Max(0f, _comboT - 0.6f) * 2.5f); _combo.color = new Color(Gold.r, Gold.g, Gold.b, Mathf.Clamp01(_comboT * 2f));
            if (_popStart > 0) { _popStart = Mathf.Max(0, _popStart - dt * 4f); float u = 1f - _popStart; _startBg.transform.localScale = Vector3.one * (u >= 1 ? 1f : 1f + 2.7f * Mathf.Pow(u - 1, 3) + 1.7f * Mathf.Pow(u - 1, 2)); }
            if (_creaturePanel) { _shake = Mathf.Max(0, _shake - dt * 4f); _creaturePanel.transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.unscaledTime * 55f) * 7f * _shake); _creaturePanel.transform.localScale = Vector3.one * (1f + 0.06f * _shake); }
            if (_announce) { _announceT = Mathf.Max(0, _announceT - dt); float u = 1.4f - _announceT; _announce.transform.localScale = Vector3.one * (u < 0.2f ? Mathf.Lerp(2.2f, 1f, u / 0.2f) : 1f); var ac = _announce.color; ac.a = Mathf.Clamp01(_announceT * 2.5f); _announce.color = ac; }
            if (_flashImg) { _flashT = Mathf.Max(0, _flashT - dt * 2.5f); var fc = _flashImg.color; fc.a = _flashT * 0.85f; _flashImg.color = fc; }
            for (int i = _floats.Count - 1; i >= 0; i--)
            {
                var (t, age) = _floats[i]; age += dt; if (!t || age > 0.9f) { if (t) Object.Destroy(t.gameObject); _floats.RemoveAt(i); continue; }
                _floats[i] = (t, age); t.rectTransform.anchoredPosition += new Vector2(0, 170f * dt); var c = t.color; c.a = 1f - age / 0.9f; t.color = c;
            }
        }

        public void HideResult() { if (_result) UnityEngine.Object.Destroy(_result); _result = null; }

        public void ShowResult(string title, string body, Color titleCol, string primary, Action onPrimary, string secondary, Action onSecondary)
        {
            HideResult();
            var dim = Img(_canvas.transform, "Result", new Color(0, 0, 0, .55f), false); Stretch(dim.rectTransform); _result = dim.gameObject;
            var card = Img(dim.transform, "Card", CardHi); var r = card.rectTransform; r.anchorMin = r.anchorMax = new Vector2(.5f, .5f); r.sizeDelta = new Vector2(940, 600);
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var v = card.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(50, 50, 50, 50); v.spacing = 28; v.childControlHeight = v.childControlWidth = true; v.childForceExpandHeight = false;
            Size(Label(card.transform, title, 66, titleCol, TextAnchor.MiddleCenter, true).gameObject, 90);
            Label(card.transform, body, 40, TextCol, TextAnchor.MiddleCenter);
            Btn(card.transform, primary, Vitalis, () => onPrimary?.Invoke(), 130, 42);
            if (secondary != null) Btn(card.transform, secondary, new Color(1, 1, 1, .15f), () => onSecondary?.Invoke(), 120, 38, TextCol);
        }
    }
}
