using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FitBeasts.UI
{
    /// <summary>Small code-built UI kit: one consistent theme (Aetheria night + Vitalis teal + ember orange).</summary>
    public static class UiKit
    {
        public static readonly Color Bg1 = Hex("0A0F2C"), Bg2 = Hex("2A1458"), Card = Hex("161C42"), CardHi = Hex("212A5C"),
            Vitalis = Hex("2EE6C5"), Ember = Hex("FF7A3D"), Gold = Hex("FFC857"), TextCol = Hex("F4F6FF"), Dim = Hex("9AA3D6"), Danger = Hex("FF5C7A");
        public static float TextScale = 1f; public static bool ReducedMotion;
        public static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }

        static Sprite _round, _bg, _gloss, _glow; static Font _font, _display, _bodyBold;
        public static Font Font => _font ? _font : (_font = Resources.Load<Font>("Fonts/AtkinsonHyperlegible-Regular") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        public static Font BodyBold => _bodyBold ? _bodyBold : (_bodyBold = Resources.Load<Font>("Fonts/AtkinsonHyperlegible-Bold") ?? Font);
        public static Font Display => _display ? _display : (_display = Resources.Load<Font>("Fonts/LilitaOne-Regular") ?? BodyBold);

        /// <summary>White-to-transparent vertical sheen used on buttons.</summary>
        public static Sprite Gloss
        {
            get
            {
                if (_gloss) return _gloss; var t = new Texture2D(2, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < 64; y++) { float a = Mathf.Clamp01((y - 30) / 34f) * 0.28f; t.SetPixel(0, y, new Color(1, 1, 1, a)); t.SetPixel(1, y, new Color(1, 1, 1, a)); }
                t.Apply(); return _gloss = Sprite.Create(t, new Rect(0, 0, 2, 64), new Vector2(.5f, .5f));
            }
        }
        /// <summary>Soft radial glow.</summary>
        public static Sprite Glow
        {
            get
            {
                if (_glow) return _glow; const int n = 128; var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f); t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - d), 2.2f))); }
                t.Apply(); return _glow = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f));
            }
        }

        public static Sprite Round
        {
            get
            {
                if (_round) return _round;
                const int n = 64, r = 20; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float dx = Mathf.Max(r - x - 0.5f, x + 0.5f - (n - r), 0), dy = Mathf.Max(r - y - 0.5f, y + 0.5f - (n - r), 0);
                    float d = Mathf.Sqrt(dx * dx + dy * dy); t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(r - d + 0.5f)));
                }
                t.Apply(); return _round = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(r, r, r, r));
            }
        }

        static Sprite _circle;
        public static Sprite Circle
        {
            get
            {
                if (_circle) return _circle;
                const int n = 128; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) { float d = Vector2.Distance(new Vector2(x + .5f, y + .5f), new Vector2(n / 2f, n / 2f)); t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(n / 2f - d))); }
                t.Apply(); return _circle = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f));
            }
        }
        static Sprite _star;
        /// <summary>Five-point star (the fonts have no star glyph).</summary>
        public static Sprite Star
        {
            get
            {
                if (_star) return _star;
                const int n = 96; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                var pts = new Vector2[10]; for (int i = 0; i < 10; i++) { float a = Mathf.PI / 2 + i * Mathf.PI / 5, r = (i % 2 == 0 ? 0.48f : 0.2f) * n; pts[i] = new Vector2(n / 2f + Mathf.Cos(a) * r, n / 2f + Mathf.Sin(a) * r - n * 0.03f); }
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    int inside = 0; for (int sy = 0; sy < 3; sy++) for (int sx = 0; sx < 3; sx++) { var q = new Vector2(x + (sx + .5f) / 3f, y + (sy + .5f) / 3f); bool c = false; for (int i = 0, j = 9; i < 10; j = i++) if ((pts[i].y > q.y) != (pts[j].y > q.y) && q.x < (pts[j].x - pts[i].x) * (q.y - pts[i].y) / (pts[j].y - pts[i].y) + pts[i].x) c = !c; if (c) inside++; }
                    t.SetPixel(x, y, new Color(1, 1, 1, inside / 9f));
                }
                t.Apply(); return _star = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f));
            }
        }
        static Sprite _arrow;
        /// <summary>Right-pointing chevron arrow (rotate to aim).</summary>
        public static Sprite Arrow
        {
            get
            {
                if (_arrow) return _arrow;
                const int n = 96; var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
                for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    float u = (x + .5f) / n, v = (y + .5f) / n - .5f;
                    float tri = Mathf.Clamp01((0.92f - u - Mathf.Abs(v) * 1.3f) * n * 0.5f) * Mathf.Clamp01((u - 0.1f) * n * 0.5f);   // solid triangle tip on the right
                    float notch = Mathf.Clamp01((u - 0.1f - (0.42f - Mathf.Abs(v) * 1.3f)) * n * 0.5f);
                    t.SetPixel(x, y, new Color(1, 1, 1, tri * notch));
                }
                t.Apply(); return _arrow = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(.5f, .5f));
            }
        }
        /// <summary>A row of filled/empty stars (star power of a FitBeast).</summary>
        public static RectTransform Stars(Transform p, int stars, float size, int max = 3)
        {
            var row = Horizontal(p, size * 0.15f); var hg = row.GetComponent<HorizontalLayoutGroup>(); hg.childForceExpandWidth = false; hg.childAlignment = TextAnchor.MiddleCenter; hg.childControlWidth = hg.childControlHeight = true;
            for (int i = 0; i < max; i++) { var st = Img(row, "Star", i < stars ? Gold : new Color(1, 1, 1, .15f), false); st.sprite = Star; st.preserveAspect = true; Size(st.gameObject, size, size); }
            Size(row.gameObject, size); return row;
        }
        public static readonly Color ShinyCol = new Color(1f, 0.84f, 0.3f);

        public static Image Orb(Transform p, Color c, string glyph, Color glyphCol, float size)
        {
            var i = Img(p, "Orb", c, false); i.sprite = Circle; i.preserveAspect = true; Size(i.gameObject, size);
            var l = Label(i.transform, glyph, Mathf.RoundToInt(size * 0.5f / Mathf.Max(0.5f, TextScale)), glyphCol, TextAnchor.MiddleCenter, true); Stretch(l.rectTransform); return i;
        }

        static Sprite Gradient()
        {
            if (_bg) return _bg;
            var t = new Texture2D(2, 256, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            for (int y = 0; y < 256; y++) { var c = Color.Lerp(Bg2, Bg1, y / 255f); t.SetPixel(0, y, c); t.SetPixel(1, y, c); }
            t.Apply(); return _bg = Sprite.Create(t, new Rect(0, 0, 2, 256), new Vector2(.5f, .5f));
        }

        public static Canvas NewCanvas(bool background = true)
        {
            var go = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay;
            var s = go.GetComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1080, 1920); s.matchWidthOrHeight = 0.5f;
            if (UnityEngine.Object.FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
                es.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
            }
            if (background)
            {
                var bg = Img(go.transform, "Background", Color.white, false); bg.sprite = Gradient(); Stretch(bg.rectTransform);
                var glow = Img(go.transform, "Glow", new Color(0.49f, 0.36f, 1f, 0.35f), false); glow.sprite = Glow; glow.raycastTarget = false; var gr = glow.rectTransform; gr.anchorMin = new Vector2(-0.4f, 0.55f); gr.anchorMax = new Vector2(1.4f, 1.25f); gr.offsetMin = gr.offsetMax = Vector2.zero;
                var glow2 = Img(go.transform, "Glow2", new Color(0.18f, 0.9f, 0.77f, 0.16f), false); glow2.sprite = Glow; glow2.raycastTarget = false; var g2 = glow2.rectTransform; g2.anchorMin = new Vector2(-0.5f, -0.3f); g2.anchorMax = new Vector2(1.1f, 0.4f); g2.offsetMin = g2.offsetMax = Vector2.zero;
                if (!ReducedMotion) { var fx = new GameObject("Motes", typeof(RectTransform)); fx.transform.SetParent(go.transform, false); Stretch((RectTransform)fx.transform); fx.AddComponent<BgFx>(); }
            }
            return c;
        }

        public static void Stretch(RectTransform r, float l = 0, float b = 0, float rt = 0, float t = 0) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(-rt, -t); }

        public static Image Img(Transform p, string name, Color c, bool rounded = true)
        {
            var i = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>(); i.transform.SetParent(p, false);
            i.color = c; if (rounded) { i.sprite = Round; i.type = Image.Type.Sliced; } return i;
        }

        public static Text Label(Transform p, string txt, int size, Color? col = null, TextAnchor a = TextAnchor.MiddleLeft, bool bold = false)
        {
            var t = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>(); t.transform.SetParent(p, false);
            t.font = bold ? (size >= 38 ? Display : BodyBold) : Font; t.text = txt; t.fontSize = Mathf.RoundToInt(size * TextScale); t.color = col ?? TextCol; t.alignment = a; t.fontStyle = FontStyle.Normal;
            if (bold && size >= 38) { var sh = t.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .35f); sh.effectDistance = new Vector2(0, -3); }
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow; t.raycastTarget = false; return t;
        }

        public static LayoutElement Size(GameObject g, float h = -1, float w = -1) { if (!g.TryGetComponent<LayoutElement>(out var le)) le = g.AddComponent<LayoutElement>(); if (h >= 0) le.preferredHeight = h; if (w >= 0) le.preferredWidth = w; return le; }

        public static Button Btn(Transform p, string txt, Color bg, Action onClick, float h = 120, int size = 40, Color? fg = null)
        {
            var img = Img(p, "Button_" + txt, bg); var b = img.gameObject.AddComponent<Button>(); b.targetGraphic = img; img.gameObject.AddComponent<PressFx>();
            var sh = img.gameObject.AddComponent<Shadow>(); sh.effectColor = new Color(0, 0, 0, .4f); sh.effectDistance = new Vector2(0, -6);
            var gl = Img(img.transform, "Gloss", Color.white, false); gl.sprite = Gloss; gl.raycastTarget = false; Stretch(gl.rectTransform, 6, 4, 6, 4);
            var cb = b.colors; cb.highlightedColor = new Color(1.1f, 1.1f, 1.1f); cb.pressedColor = new Color(.75f, .75f, .75f); cb.disabledColor = new Color(.5f, .5f, .5f, .6f); b.colors = cb;
            var l = Label(img.transform, txt, size, fg ?? Hex("08122B"), TextAnchor.MiddleCenter, false); l.font = Display; Stretch(l.rectTransform, 8, 0, 8, 0);
            b.onClick.AddListener(() => onClick?.Invoke()); Size(img.gameObject, h); return b;
        }

        public static RectTransform Vertical(Transform p, float spacing = 24, int pad = 0)
        {
            var go = new GameObject("VStack", typeof(RectTransform), typeof(VerticalLayoutGroup)); go.transform.SetParent(p, false);
            var v = go.GetComponent<VerticalLayoutGroup>(); v.spacing = spacing; v.padding = new RectOffset(pad, pad, pad, pad);
            v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; v.childForceExpandWidth = true; return go.GetComponent<RectTransform>();
        }

        public static RectTransform Horizontal(Transform p, float spacing = 20)
        {
            var go = new GameObject("HStack", typeof(RectTransform), typeof(HorizontalLayoutGroup)); go.transform.SetParent(p, false);
            var h = go.GetComponent<HorizontalLayoutGroup>(); h.spacing = spacing; h.childControlHeight = true; h.childControlWidth = true; h.childForceExpandHeight = true; h.childForceExpandWidth = true; return go.GetComponent<RectTransform>();
        }

        /// <summary>Vertical scroll area; returns the content stack.</summary>
        public static RectTransform Scroll(Transform p, float spacing = 24, float top = 0, float bottom = 0)
        {
            var sv = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect), typeof(RectMask2D)); sv.transform.SetParent(p, false);
            Stretch(sv.GetComponent<RectTransform>(), 40, bottom, 40, top);
            var content = Vertical(sv.transform, spacing, 0); var cr = content; cr.anchorMin = new Vector2(0, 1); cr.anchorMax = new Vector2(1, 1); cr.pivot = new Vector2(.5f, 1); cr.offsetMin = cr.offsetMax = Vector2.zero;
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var s = sv.GetComponent<ScrollRect>(); s.content = cr; s.horizontal = false; s.movementType = ScrollRect.MovementType.Elastic; s.scrollSensitivity = 40; return content;
        }

        public static GameObject CardPanel(Transform p, float h, Color? c = null)
        {
            var i = Img(p, "Card", c ?? Card); var csh = i.gameObject.AddComponent<Shadow>(); csh.effectColor = new Color(0, 0, 0, .35f); csh.effectDistance = new Vector2(0, -8);
            var ol = i.gameObject.AddComponent<Outline>(); ol.effectColor = new Color(1, 1, 1, .06f); ol.effectDistance = new Vector2(2, -2);
            var v = i.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(36, 36, 28, 28); v.spacing = 12;
            v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false; Size(i.gameObject, h); return i.gameObject;
        }

        public static void Bar(Transform p, float v01, Color fill, float h = 22)
        {
            var back = Img(p, "Bar", new Color(1, 1, 1, .12f)); Size(back.gameObject, h);
            var f = Img(back.transform, "Fill", fill); f.rectTransform.anchorMin = Vector2.zero; f.rectTransform.anchorMax = new Vector2(Mathf.Clamp(v01, 0.03f, 1f), 1); f.rectTransform.offsetMin = f.rectTransform.offsetMax = Vector2.zero;
        }

        public static void Dialog(Transform canvas, string title, string body, string ok, Action onOk, string cancel = null)
        {
            var dim = Img(canvas, "Dialog", new Color(0, 0, 0, .7f), false); Stretch(dim.rectTransform); dim.raycastTarget = true;
            var card = Img(dim.transform, "Box", CardHi); var rt = card.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(.5f, .5f); rt.sizeDelta = new Vector2(900, 620); card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var v = card.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(48, 48, 48, 48); v.spacing = 24; v.childControlHeight = true; v.childControlWidth = true; v.childForceExpandHeight = false;
            Size(Label(card.transform, title, 52, TextCol, TextAnchor.MiddleLeft, true).gameObject, 70);
            Label(card.transform, body, 36, Dim);
            var row = Horizontal(card.transform, 24); Size(row.gameObject, 120);
            if (cancel != null) Btn(row, cancel, new Color(1, 1, 1, .15f), () => UnityEngine.Object.Destroy(dim.gameObject), 120, 38, TextCol);
            Btn(row, ok, cancel != null && ok.StartsWith("Reset") ? Danger : Vitalis, () => { UnityEngine.Object.Destroy(dim.gameObject); onOk?.Invoke(); }, 120, 38);
        }

        public static Color ElementColor(FitBeasts.Core.Element e) => e == FitBeasts.Core.Element.Fire ? Ember : e == FitBeasts.Core.Element.Water ? Hex("4DA3FF") : e == FitBeasts.Core.Element.Nature ? Hex("5DDB6F") : e == FitBeasts.Core.Element.Electric ? Gold : Hex("B58863");
    }
}
