using System;
using System.Collections;
using System.Collections.Generic;
using FitBeasts.Core;
using UnityEngine;
using UnityEngine.UI;
using static FitBeasts.UI.UiKit;

namespace FitBeasts.UI
{
    /// <summary>Plays story beats: optional chapter title card, then lines with a typewriter effect.
    /// Narrator lines are full-screen; Nova lines use a dialogue box with her portrait. Tap to advance, Skip to finish.</summary>
    public sealed class StoryPlayer : MonoBehaviour
    {
        List<StoryLine> _lines; Action _done; int _i = -2; float _shown; bool _typing;
        Text _narr, _body, _name, _hint; GameObject _box, _narrBand; CanvasGroup _cg; string _cardTop, _cardTitle; StoryStage _stage;

        public static void Play(Canvas canvas, List<StoryLine> lines, Action done, string cardTop = null, string cardTitle = null)
        {
            var go = new GameObject("Story", typeof(RectTransform), typeof(CanvasGroup)); go.transform.SetParent(canvas.transform, false); Stretch((RectTransform)go.transform);
            var sp = go.AddComponent<StoryPlayer>(); sp._lines = lines ?? new List<StoryLine>(); sp._done = done; sp._cardTop = cardTop; sp._cardTitle = cardTitle; sp.Build();
        }

        void Build()
        {
            _cg = GetComponent<CanvasGroup>();
            var black = Img(transform, "Black", new Color(0.02f, 0.03f, 0.08f, 1f), false); Stretch(black.rectTransform); black.raycastTarget = false;
            _stage = StoryStage.Create(transform);
            var bg = Img(transform, "Dim", new Color(0.02f, 0.03f, 0.1f, 0.12f), false); Stretch(bg.rectTransform);
            foreach (var y in new[] { 0f, 1f }) { var bar = Img(transform, "Letterbox", Color.black, false); bar.raycastTarget = false; var r = bar.rectTransform; r.anchorMin = new Vector2(0, y); r.anchorMax = new Vector2(1, y); r.pivot = new Vector2(.5f, y); r.sizeDelta = new Vector2(0, 150); }
            var tap = bg.gameObject.AddComponent<Button>(); tap.transition = Selectable.Transition.None; tap.onClick.AddListener(Advance);

            var band = Img(transform, "NarrBand", new Color(0.02f, 0.03f, 0.1f, 0.72f), false); band.raycastTarget = false; Place(band.rectTransform, 0, .1f, 1, .34f); _narrBand = band.gameObject;
            _narr = Label(transform, "", 46, TextCol, TextAnchor.MiddleCenter); _narr.fontStyle = FontStyle.Italic; var nr = _narr.rectTransform; nr.anchorMin = new Vector2(0, .1f); nr.anchorMax = new Vector2(1, .34f); nr.offsetMin = new Vector2(80, 0); nr.offsetMax = new Vector2(-80, 0);
            var sh = _narr.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .8f); sh.effectDistance = new Vector2(0, -3);

            var box = Img(transform, "Box", CardHi); _box = box.gameObject; var br = box.rectTransform; br.anchorMin = new Vector2(0, 0); br.anchorMax = new Vector2(1, 0); br.pivot = new Vector2(.5f, 0); br.offsetMin = new Vector2(30, 120); br.offsetMax = new Vector2(-30, 620);
            box.gameObject.AddComponent<Outline>().effectColor = new Color(0.18f, 0.9f, 0.77f, .45f);
            box.raycastTarget = false;
            // Professor Nova portrait: violet hologram disc with visor
            var por = Img(_box.transform, "Portrait", Hex("7C5CFF"), false); por.sprite = Circle; var pr = por.rectTransform; pr.anchorMin = pr.anchorMax = new Vector2(0, 1); pr.pivot = new Vector2(0, .5f); pr.sizeDelta = new Vector2(210, 210); pr.anchoredPosition = new Vector2(40, 10);
            var hair = Img(por.transform, "Hair", Hex("E9ECFF"), false); hair.sprite = Circle; Place(hair.rectTransform, .12f, .3f, .88f, .94f);
            var coat = Img(por.transform, "Coat", Color.white, true); Place(coat.rectTransform, .18f, .02f, .82f, .22f);
            var face = Img(por.transform, "Face", Hex("F2D7C2"), false); face.sprite = Circle; Place(face.rectTransform, .24f, .16f, .76f, .7f);
            var fringe = Img(por.transform, "Fringe", Hex("E9ECFF"), false); fringe.sprite = Circle; Place(fringe.rectTransform, .22f, .56f, .62f, .78f);
            var visor = Img(por.transform, "Visor", Vitalis, true); Place(visor.rectTransform, .27f, .36f, .73f, .5f);
            var smile = Img(por.transform, "Smile", Hex("C2547A"), true); Place(smile.rectTransform, .43f, .24f, .57f, .28f);
            _name = Label(_box.transform, "Professor Nova", 44, Gold, TextAnchor.MiddleLeft, true); var nmr = _name.rectTransform; nmr.anchorMin = new Vector2(0, 1); nmr.anchorMax = new Vector2(1, 1); nmr.offsetMin = new Vector2(270, -100); nmr.offsetMax = new Vector2(-40, -20);
            _body = Label(_box.transform, "", 38, TextCol, TextAnchor.UpperLeft); var bdr = _body.rectTransform; bdr.anchorMin = Vector2.zero; bdr.anchorMax = Vector2.one; bdr.offsetMin = new Vector2(44, 80); bdr.offsetMax = new Vector2(-44, -130);
            _hint = Label(_box.transform, "Tap to continue", 26, Dim, TextAnchor.LowerRight); var hr = _hint.rectTransform; hr.anchorMin = Vector2.zero; hr.anchorMax = new Vector2(1, 0); hr.offsetMin = new Vector2(40, 20); hr.offsetMax = new Vector2(-40, 70);

            var skip = Btn(transform, "Skip", new Color(1, 1, 1, .14f), Finish, 90, 32, TextCol); var sr = skip.GetComponent<RectTransform>(); sr.anchorMin = sr.anchorMax = new Vector2(1, 1); sr.pivot = new Vector2(1, 1); sr.sizeDelta = new Vector2(200, 90); sr.anchoredPosition = new Vector2(-40, -80);
            StartCoroutine(Run());
        }

        static void Place(RectTransform r, float x0, float y0, float x1, float y1) { r.anchorMin = new Vector2(x0, y0); r.anchorMax = new Vector2(x1, y1); r.offsetMin = r.offsetMax = Vector2.zero; }

        IEnumerator Run()
        {
            _cg.alpha = 0; for (float t = 0; t < 1; t += Time.unscaledDeltaTime / 0.35f) { _cg.alpha = t; yield return null; } _cg.alpha = 1;
            if (_cardTitle != null)
            {
                _box.SetActive(false); _narrBand.SetActive(false); _narr.text = ""; var top = Label(transform, _cardTop ?? "", 40, Vitalis, TextAnchor.MiddleCenter, true); Place(top.rectTransform, 0, .52f, 1, .6f);
                var title = Label(transform, _cardTitle, 92, Gold, TextAnchor.MiddleCenter, true); Place(title.rectTransform, .05f, .4f, .95f, .53f);
                Feedback.Evolve(); if (!ReducedMotion) StartCoroutine(Tween.Pop(title.transform, 1.08f, 0.6f));
                float w = 0; while (w < 2.2f && !_skipCard) { w += Time.unscaledDeltaTime; yield return null; }
                Destroy(top.gameObject); Destroy(title.gameObject); _skipCard = true;
            }
            _i = -1; Advance();
        }
        bool _skipCard;

        void Show(StoryLine l)
        {
            bool nova = !string.IsNullOrEmpty(l.Speaker); _box.SetActive(nova); _narr.gameObject.SetActive(!nova); _narrBand.SetActive(!nova);
            if (_stage) _stage.Show(l.Shot ?? (nova ? "nova" : "world"));
            if (nova) _name.text = l.Speaker; _shown = 0; _typing = true; SetText("");
        }
        void SetText(string s) { if (_box.activeSelf) _body.text = s; else _narr.text = s; }

        void Update()
        {
            if (!_typing || _i < 0 || _i >= _lines.Count) return;
            var full = _lines[_i].Text; int before = (int)_shown; _shown += Time.unscaledDeltaTime * (ReducedMotion ? 400f : 48f);
            int n = Mathf.Min(full.Length, (int)_shown); if (n / 3 != before / 3 && n < full.Length) Feedback.Dialogue();
            SetText(full.Substring(0, n)); if (n >= full.Length) _typing = false;
            _hint.text = _i == _lines.Count - 1 ? "Tap to finish" : "Tap to continue";
        }

        void Advance()
        {
            if (_cardTitle != null && _i == -2 && !_skipCard) { _skipCard = true; return; }
            if (_i == -2) return;
            if (_typing && _i >= 0) { _typing = false; SetText(_lines[_i].Text); return; }
            _i++; if (_i >= _lines.Count) { Finish(); return; }
            Show(_lines[_i]);
        }

        void Finish() { if (!this) return; StopAllCoroutines(); var d = _done; _done = null; Destroy(gameObject); d?.Invoke(); }
    }
}
