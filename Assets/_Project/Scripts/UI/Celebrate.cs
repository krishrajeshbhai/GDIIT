using System;
using System.Collections;
using System.Collections.Generic;
using FitBeasts.Core;
using UnityEngine;
using UnityEngine.UI;
using static FitBeasts.UI.UiKit;

namespace FitBeasts.UI
{
    /// <summary>Full-screen reward moment: light rays, confetti, a 3D FitBeast popping in, stars and a shiny badge.
    /// Used for captures, hatching, level-ups and chests so every win feels like a win.</summary>
    public sealed class Celebrate : MonoBehaviour
    {
        public static bool Open => _open != null; static Celebrate _open;
        RectTransform _rays, _root; readonly List<(RectTransform r, Vector2 v, float spin)> _bits = new List<(RectTransform, Vector2, float)>(); float _t; Action _onClose;
        readonly List<(Transform t, float at)> _pops = new List<(Transform, float)>();

        public static Celebrate Show(string kicker, string title, Color accent, CreatureDef def = null, int stage = 1, int stars = 0, bool shiny = false,
            string body = "", string button = "AWESOME!", Action onClose = null, string secondary = null, Action onSecondary = null)
        {
            if (_open) Destroy(_open.gameObject);
            var canvas = NewCanvas(false); canvas.sortingOrder = 500; DontDestroyOnLoad(canvas.gameObject);
            var c = canvas.gameObject.AddComponent<Celebrate>(); _open = c; c._onClose = onClose;
            var dim = Img(canvas.transform, "Dim", new Color(0.02f, 0.03f, 0.1f, .97f), false); Stretch(dim.rectTransform);
            var rays = Img(canvas.transform, "Rays", new Color(accent.r, accent.g, accent.b, .35f), false); rays.sprite = Rays(); rays.raycastTarget = false;
            c._rays = rays.rectTransform; c._rays.anchorMin = c._rays.anchorMax = new Vector2(.5f, .62f); c._rays.sizeDelta = new Vector2(1900, 1900);
            var glow = Img(canvas.transform, "Glow", new Color(accent.r, accent.g, accent.b, .55f), false); glow.sprite = Glow; glow.raycastTarget = false; var gr = glow.rectTransform; gr.anchorMin = gr.anchorMax = new Vector2(.5f, .62f); gr.sizeDelta = new Vector2(1100, 1100);

            var root = Vertical(canvas.transform, 18); c._root = root; root.anchorMin = new Vector2(0.06f, 0.08f); root.anchorMax = new Vector2(0.94f, 0.94f); root.offsetMin = root.offsetMax = Vector2.zero;
            var vg = root.GetComponent<VerticalLayoutGroup>(); vg.childAlignment = TextAnchor.MiddleCenter; vg.childForceExpandHeight = false;
            float at = 0.1f;
            void Pop(Component x) { x.transform.localScale = Vector3.zero; c._pops.Add((x.transform, at)); at += 0.12f; }
            var k = Label(root, kicker, 36, accent, TextAnchor.MiddleCenter, true); Size(k.gameObject, 56); Pop(k);
            var t = Label(root, title, 84, TextCol, TextAnchor.MiddleCenter, true); Size(t.gameObject, 210); Pop(t);
            if (def != null)
            {
                var holder = new GameObject("Beast", typeof(RectTransform)); holder.transform.SetParent(root, false); Size(holder, 520);
                var raw = ModelPreview.Create(holder.transform, def, stage, 640, new Color(0, 0, 0, 0)); var rr = raw.rectTransform; rr.anchorMin = rr.anchorMax = new Vector2(.5f, .5f); rr.sizeDelta = new Vector2(520, 520); Pop(raw);
                if (shiny) { var b = Img(holder.transform, "Shiny", ShinyCol); var br = b.rectTransform; br.anchorMin = br.anchorMax = new Vector2(.5f, 1); br.sizeDelta = new Vector2(300, 74); br.anchoredPosition = new Vector2(0, -30); var bl = Label(b.transform, "SHINY!", 40, Hex("2A1A00"), TextAnchor.MiddleCenter, true); Stretch(bl.rectTransform); Pop(b); }
            }
            if (stars > 0) Pop(Stars(root, stars, 96));
            if (!string.IsNullOrEmpty(body)) { var l = Label(root, body, 38, TextCol, TextAnchor.MiddleCenter); l.resizeTextForBestFit = true; l.resizeTextMinSize = 22; l.resizeTextMaxSize = 38; Size(l.gameObject, 250); Pop(l); }
            var btn = Btn(root, button, accent, () => c.Close(), 150, 48); Size(btn.gameObject, 150, 760); Pop(btn);
            if (secondary != null) { var b2 = Btn(root, secondary, new Color(1, 1, 1, .14f), () => { c.Close(false); onSecondary?.Invoke(); }, 120, 38, TextCol); Size(b2.gameObject, 120, 760); Pop(b2); }

            if (!ReducedMotion)
            {
                var cols = new[] { accent, Gold, Vitalis, Ember, Hex("7C5CFF"), Color.white };
                for (int i = 0; i < 90; i++)
                {
                    var bit = Img(canvas.transform, "Confetti", cols[i % cols.Length], false); bit.raycastTarget = false; if (i % 3 == 0) bit.sprite = Star;
                    var r = bit.rectTransform; r.anchorMin = r.anchorMax = new Vector2(.5f, .6f); r.sizeDelta = i % 3 == 0 ? new Vector2(34, 34) : new Vector2(UnityEngine.Random.Range(14, 26), UnityEngine.Random.Range(24, 40));
                    float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f), sp = UnityEngine.Random.Range(700f, 1700f);
                    c._bits.Add((r, new Vector2(Mathf.Cos(a), Mathf.Abs(Mathf.Sin(a)) * 1.3f + 0.2f) * sp, UnityEngine.Random.Range(-540f, 540f)));
                }
            }
            Feedback.Success();
            return c;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime; _t += dt;
            if (_rays && !ReducedMotion) _rays.Rotate(0, 0, -14f * dt);
            for (int i = _pops.Count - 1; i >= 0; i--)
            {
                var (tr, at) = _pops[i]; if (!tr) { _pops.RemoveAt(i); continue; }
                float u = Mathf.Clamp01((_t - at) / 0.35f); float s = u >= 1 ? 1f : 1f + 2.7f * Mathf.Pow(u - 1, 3) + 1.7f * Mathf.Pow(u - 1, 2);   // ease-out-back
                tr.localScale = Vector3.one * (ReducedMotion ? 1f : s); if (u >= 1) _pops.RemoveAt(i);
            }
            for (int i = _bits.Count - 1; i >= 0; i--)
            {
                var (r, v, spin) = _bits[i]; if (!r) { _bits.RemoveAt(i); continue; }
                v.y -= 1900f * dt; v.x *= 1f - 0.9f * dt; r.anchoredPosition += v * dt; r.Rotate(0, 0, spin * dt); _bits[i] = (r, v, spin);
                if (r.anchoredPosition.y < -1400) { Destroy(r.gameObject); _bits.RemoveAt(i); }
            }
        }

        public void Close(bool runCallback = true) { if (_open == this) _open = null; var cb = _onClose; Destroy(gameObject); Feedback.Tap(); if (runCallback) cb?.Invoke(); }

        static Sprite _raysSprite;
        static Sprite Rays()
        {
            if (_raysSprite) return _raysSprite;
            const int n = 256; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                float dx = x - n / 2f, dy = y - n / 2f, d = Mathf.Sqrt(dx * dx + dy * dy) / (n / 2f), a = Mathf.Atan2(dy, dx);
                float ray = Mathf.Pow(Mathf.Max(0, Mathf.Cos(a * 8f)), 6f); t.SetPixel(x, y, new Color(1, 1, 1, ray * Mathf.Clamp01(1f - d) * Mathf.Clamp01(d * 4f)));
            }
            t.Apply(); return _raysSprite = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f));
        }
    }
}
