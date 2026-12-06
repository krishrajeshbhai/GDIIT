using System.Collections.Generic;
using FitBeasts.Core;
using FitBeasts.Encounters;
using UnityEngine;
using UnityEngine.UI;

namespace FitBeasts.UI
{
    /// <summary>Full-screen 3D backdrop for story beats: the FitBeast roster, the Corruption, a hologram Professor Nova,
    /// or a single creature close-up. Rendered off-screen to a RawImage so it works in every scene.</summary>
    public sealed class StoryStage : MonoBehaviour
    {
        public const int Layer = 30;
        Transform _rig, _roster, _nova, _solo, _orbs; Camera _cam; Light _key; RenderTexture _rt; RawImage _img;
        readonly List<Transform> _beasts = new List<Transform>(); string _shot = ""; float _t, _corrupt, _corruptTarget; Color _bg = new Color(0.06f, 0.1f, 0.25f), _bgTarget;
        Material _lit;

        public static StoryStage Create(Transform parent)
        {
            var raw = new GameObject("Stage3D", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); raw.transform.SetParent(parent, false); UiKit.Stretch(raw.rectTransform); raw.raycastTarget = false;
            var s = raw.gameObject.AddComponent<StoryStage>(); s._img = raw; s.Build(); return s;
        }

        Material M(Color c, float emission = 0f) { var m = new Material(_lit); m.SetColor("_BaseColor", c); if (emission > 0) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * emission); } return m; }
        GameObject Prim(PrimitiveType t, Transform p, Vector3 pos, Vector3 scale, Color c, float em = 0f)
        { var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>()); g.layer = Layer; g.transform.SetParent(p, false); g.transform.localPosition = pos; g.transform.localScale = scale; g.GetComponent<Renderer>().material = M(c, em); return g; }

        void Build()
        {
            _lit = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            _rig = new GameObject("StoryRig").transform; _rig.position = new Vector3(0, -8000, 0);
            _cam = new GameObject("StoryCam").AddComponent<Camera>(); _cam.transform.SetParent(_rig, false); _cam.cullingMask = 1 << Layer; _cam.clearFlags = CameraClearFlags.SolidColor; _cam.fieldOfView = 58; _cam.nearClipPlane = 0.05f; _cam.farClipPlane = 50; _cam.allowHDR = false;
            int w = 720, h = Mathf.RoundToInt(720f * Screen.height / Mathf.Max(1, Screen.width)); _rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 }; _cam.targetTexture = _rt; _img.texture = _rt;
            _key = new GameObject("Key").AddComponent<Light>(); _key.type = LightType.Directional; _key.cullingMask = 1 << Layer; _key.transform.SetParent(_rig, false); _key.transform.localRotation = Quaternion.Euler(40, -35, 0);
            var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional; fill.cullingMask = 1 << Layer; fill.intensity = 0.45f; fill.color = new Color(0.5f, 0.45f, 1f); fill.transform.SetParent(_rig, false); fill.transform.localRotation = Quaternion.Euler(20, 150, 0);

            // Platform with a glowing Vitalis rim
            Prim(PrimitiveType.Cylinder, _rig, new Vector3(0, -0.05f, 0), new Vector3(3.2f, 0.05f, 3.2f), new Color(0.12f, 0.15f, 0.35f));
            Prim(PrimitiveType.Cylinder, _rig, new Vector3(0, -0.06f, 0), new Vector3(3.35f, 0.04f, 3.35f), UiKit.Vitalis, 1.5f);

            var set = CreatureModelSet.Instance; _roster = new GameObject("Roster").transform; _roster.SetParent(_rig, false);
            for (int i = 0; i < ContentDb.All.Length; i++)
            {
                float a = (i - 2) * 0.55f; var spot = new GameObject("Spot").transform; spot.SetParent(_roster, false); spot.localPosition = new Vector3(Mathf.Sin(a) * 1.1f, 0, Mathf.Cos(a) * 1.1f - 1.1f);
                spot.localRotation = Quaternion.Euler(0, 180 + a * Mathf.Rad2Deg * 0.6f, 0);
                _beasts.Add(Creature(spot, i, set, 0.75f));
            }
            _solo = new GameObject("Solo").transform; _solo.SetParent(_rig, false);
            _nova = BuildNova(); _orbs = new GameObject("Corruption").transform; _orbs.SetParent(_rig, false);
            for (int i = 0; i < 14; i++) Prim(PrimitiveType.Sphere, _orbs, new Vector3(Random.Range(-2f, 2f), Random.Range(0.2f, 2f), Random.Range(-2f, 1f)), Vector3.one * Random.Range(0.08f, 0.22f), new Color(0.35f, 0.1f, 0.45f), 2f);
            Show("world");
        }

        Transform Creature(Transform parent, int i, CreatureModelSet set, float height)
        {
            var pivot = new GameObject("Pivot").transform; pivot.SetParent(parent, false);
            var model = set ? set.Model(i) : null; var m = model ? Instantiate(model, pivot) : GameObject.CreatePrimitive(PrimitiveType.Sphere);
            if (!model) m.transform.SetParent(pivot, false);
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var t in m.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            CreatureView.Normalize(m.transform, pivot, set ? set.Rotation(i) : Quaternion.identity); pivot.localScale *= height / CreatureView.TargetHeight; return pivot;
        }

        Transform BuildNova()
        {
            var n = new GameObject("NovaHologram").transform; n.SetParent(_rig, false);
            Prim(PrimitiveType.Cylinder, n, new Vector3(0, 0.05f, 0), new Vector3(0.9f, 0.05f, 0.9f), new Color(0.2f, 0.22f, 0.4f));
            Prim(PrimitiveType.Cylinder, n, new Vector3(0, 0.11f, 0), new Vector3(0.75f, 0.01f, 0.75f), new Color(0.49f, 0.36f, 1f), 2f);
            var holo = new GameObject("Holo").transform; holo.SetParent(n, false); holo.localPosition = new Vector3(0, 0.15f, 0);
            Prim(PrimitiveType.Capsule, holo, new Vector3(0, 0.55f, 0), new Vector3(0.42f, 0.45f, 0.32f), new Color(0.86f, 0.88f, 0.95f));                // lab coat
            Prim(PrimitiveType.Cube, holo, new Vector3(0, 0.62f, -0.16f), new Vector3(0.1f, 0.5f, 0.02f), new Color(0.49f, 0.36f, 1f), 0.8f);              // coat seam
            Prim(PrimitiveType.Sphere, holo, new Vector3(0, 1.18f, 0), new Vector3(0.34f, 0.36f, 0.34f), new Color(0.95f, 0.82f, 0.72f));                  // head
            Prim(PrimitiveType.Sphere, holo, new Vector3(0, 1.26f, 0.04f), new Vector3(0.4f, 0.32f, 0.4f), new Color(0.8f, 0.82f, 0.92f));              // silver hair
            Prim(PrimitiveType.Cube, holo, new Vector3(0, 1.19f, -0.16f), new Vector3(0.3f, 0.07f, 0.04f), UiKit.Vitalis, 2.5f);                           // visor
            Prim(PrimitiveType.Sphere, holo, new Vector3(0.28f, 0.75f, -0.12f), new Vector3(0.16f, 0.16f, 0.16f), UiKit.Gold, 2f);                         // Vitalis orb in hand
            for (int i = 0; i < 3; i++) Prim(PrimitiveType.Cylinder, holo, new Vector3(0, 0.22f + i * 0.3f, 0), new Vector3(0.62f - i * 0.08f, 0.003f, 0.62f - i * 0.08f), UiKit.Vitalis, 1.2f);   // scan rings
            return n;
        }

        /// <summary>world | corruption | nova | creature:&lt;id&gt;</summary>
        public void Show(string shot)
        {
            if (string.IsNullOrEmpty(shot) || shot == _shot) return; _shot = shot; _t = 0;
            bool solo = shot.StartsWith("creature:");
            _roster.gameObject.SetActive(shot == "world" || shot == "corruption"); _nova.gameObject.SetActive(shot == "nova"); _solo.gameObject.SetActive(solo);
            _orbs.gameObject.SetActive(shot == "corruption");
            if (solo)
            {
                foreach (Transform c in _solo) Destroy(c.gameObject);
                var def = ContentDb.Get(shot.Substring(9)); Creature(_solo, ContentDb.IndexOf(def), CreatureModelSet.Instance, 1.1f);
                _bgTarget = Color.Lerp(UiKit.ElementColor(def.Element), new Color(0.05f, 0.07f, 0.18f), 0.75f);
            }
            else _bgTarget = shot == "corruption" ? new Color(0.09f, 0.04f, 0.12f) : shot == "nova" ? new Color(0.1f, 0.07f, 0.28f) : new Color(0.06f, 0.14f, 0.3f);
            _corruptTarget = shot == "corruption" ? 1f : 0f;
            if (_img) { var c = _img.color; c.a = 0.2f; _img.color = c; }
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime; _t += dt; _corrupt = Mathf.MoveTowards(_corrupt, _corruptTarget, dt * 0.7f); _bg = Color.Lerp(_bg, _bgTarget, dt * 2f); _cam.backgroundColor = _bg;
            if (_img && _img.color.a < 1f) { var c = _img.color; c.a = Mathf.MoveTowards(c.a, 1f, dt * 2.5f); _img.color = c; }
            _key.color = Color.Lerp(new Color(1f, 0.97f, 0.9f), new Color(0.55f, 0.35f, 0.75f), _corrupt); _key.intensity = Mathf.Lerp(1.25f, 0.55f, _corrupt);
            Vector3 target; float dist, height, orbit = UiKit.ReducedMotion ? 0f : _t * 6f;
            switch (_shot)
            {
                case "nova": target = new Vector3(0, 0.85f, 0); dist = 3.1f - Mathf.Min(_t, 6f) * 0.05f; height = 1.15f; orbit = Mathf.Sin(_t * 0.3f) * 12f; _nova.Find("Holo").localRotation = Quaternion.Euler(0, Mathf.Sin(_t * 0.8f) * 10f, 0); break;
                case "corruption": target = new Vector3(0, 0.35f, -0.6f); dist = 4.4f; height = 1.2f; break;
                case "world": target = new Vector3(0, 0.35f, -0.6f); dist = 4.9f - Mathf.Min(_t, 8f) * 0.06f; height = 1.05f; break;
                default: target = new Vector3(0, 0.5f, 0); dist = 2.6f - Mathf.Min(_t, 6f) * 0.05f; height = 0.95f; orbit = _t * 14f; break;
            }
            var rot = Quaternion.Euler(0, 180 + orbit, 0); var tp = _rig.position + target;
            _cam.transform.position = tp + rot * new Vector3(0, height - target.y, dist) ; _cam.transform.LookAt(tp);
            for (int i = 0; i < _beasts.Count; i++)
            {
                var b = _beasts[i]; float hop = Mathf.Abs(Mathf.Sin(_t * 2f + i)) * 0.05f * (1 - _corrupt);
                b.localPosition = new Vector3(0, hop, 0); b.parent.localScale = Vector3.one * Mathf.Lerp(1f, 0.82f, _corrupt);
                b.localRotation = Quaternion.Euler(Mathf.Sin(_t * 3f + i) * 6f * _corrupt, 0, 0);
            }
            if (_orbs.gameObject.activeSelf) foreach (Transform o in _orbs) o.localPosition += new Vector3(Mathf.Sin(_t + o.GetSiblingIndex()) * 0.002f, Mathf.Cos(_t * 0.7f + o.GetSiblingIndex()) * 0.002f, 0);
            if (_solo.gameObject.activeSelf && _solo.childCount > 0) _solo.GetChild(0).localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(_t * 2.2f)) * 0.06f, 0);
        }

        void OnDestroy() { if (_rig) Destroy(_rig.gameObject); if (_rt) { _rt.Release(); Destroy(_rt); } }
    }
}
