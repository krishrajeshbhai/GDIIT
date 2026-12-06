using FitBeasts.Core;
using FitBeasts.Encounters;
using UnityEngine;
using UnityEngine.UI;

namespace FitBeasts.UI
{
    /// <summary>Renders a slowly turning 3D FitBeast into a RawImage, so menus show the real creature instead of an icon.</summary>
    public sealed class ModelPreview : MonoBehaviour
    {
        public const int Layer = 31; static int _slot; static Light _light; bool _shiny;
        Transform _rig, _turn; Camera _cam; RenderTexture _rt; float _speed = 28f; int _px; bool _sized; RawImage _raw; float _bump, _flash; Color _bg, _flashCol;

        public static RawImage Create(Transform parent, CreatureDef def, int stage, int px, Color background, bool shiny = false)
        {
            var raw = new GameObject("Preview3D", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>(); raw.transform.SetParent(parent, false); raw.raycastTarget = false;
            var mp = raw.gameObject.AddComponent<ModelPreview>(); mp._raw = raw; mp._shiny = shiny; mp.Build(def, stage, px, background); raw.texture = mp._rt; return raw;
        }

        void Build(CreatureDef def, int stage, int px, Color bg)
        {
            var origin = new Vector3(5000f + (_slot++ % 64) * 25f, -5000f, 0f);
            _rig = new GameObject("PreviewRig").transform; _rig.position = origin;
            _turn = new GameObject("Turntable").transform; _turn.SetParent(_rig, false); _turn.localRotation = Quaternion.Euler(0, 180f + 25f, 0);
            var pivot = new GameObject("Pivot").transform; pivot.SetParent(_turn, false);
            int i = ContentDb.IndexOf(def); var set = CreatureModelSet.Instance; var model = set ? set.Model(i) : null;
            GameObject m = model ? Instantiate(model, pivot) : GameObject.CreatePrimitive(PrimitiveType.Sphere);
            if (!model) { m.transform.SetParent(pivot, false); m.GetComponent<Renderer>().material.color = UiKit.ElementColor(def.Element); }
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var t in m.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layer;
            CreatureView.Normalize(m.transform, pivot, set ? set.Rotation(i) : Quaternion.identity);
            pivot.localScale *= 1f + (Mathf.Max(1, stage) - 1) * 0.12f;
            if (_shiny) CreatureView.MakeShiny(m);

            _cam = new GameObject("PreviewCam").AddComponent<Camera>(); _cam.transform.SetParent(_rig, false);
            _cam.transform.localPosition = new Vector3(0, 0.32f, -1.42f); _cam.transform.LookAt(origin + Vector3.up * 0.23f);
            _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = bg; _bg = bg; _cam.cullingMask = 1 << Layer; _cam.fieldOfView = 30; _cam.nearClipPlane = 0.05f; _cam.farClipPlane = 10f; _cam.allowHDR = false;
            _px = px; _rt = new RenderTexture(px, px, 16, RenderTextureFormat.ARGB32) { antiAliasing = 2 }; _cam.targetTexture = _rt;
            if (!_light)
            {
                _light = new GameObject("PreviewLight").AddComponent<Light>(); _light.type = LightType.Directional; _light.intensity = 1.25f; _light.cullingMask = 1 << Layer;
                _light.transform.rotation = Quaternion.Euler(35, -30, 0); DontDestroyOnLoad(_light.gameObject);
            }
        }

        void Update()
        {
            if (!_sized && _raw)
            {
                // Match the render target to the on-screen frame so creatures are never stretched.
                var r = ((RectTransform)transform).rect; if (r.width > 1 && r.height > 1)
                {
                    _sized = true; float a = r.width / r.height; int w = Mathf.Clamp(Mathf.RoundToInt(_px * a), 64, 1024), h = Mathf.Clamp(Mathf.RoundToInt(_px), 64, 1024);
                    if (w != _rt.width || h != _rt.height) { var old = _rt; _rt = new RenderTexture(w, h, 16, RenderTextureFormat.ARGB32) { antiAliasing = 2 }; _cam.targetTexture = _rt; _raw.texture = _rt; old.Release(); Destroy(old); }
                }
            }
            if (_turn && !UiKit.ReducedMotion) _turn.Rotate(0, _speed * Time.unscaledDeltaTime, 0, Space.Self);
            if (_turn) { _bump = Mathf.Max(0, _bump - Time.unscaledDeltaTime * 4f); float k = 1f + 0.25f * Mathf.Sin(_bump * Mathf.PI); _turn.localScale = new Vector3(1f / Mathf.Sqrt(k), k, 1f / Mathf.Sqrt(k)); }
            if (_cam && _flash > 0) { _flash = Mathf.Max(0, _flash - Time.unscaledDeltaTime * 3f); _cam.backgroundColor = Color.Lerp(_bg, _flashCol, _flash); }
        }
        /// <summary>Background flash, e.g. red when the beast takes a hit.</summary>
        public void Flash(Color c) { _flash = 1f; _flashCol = c; }
        /// <summary>Squash-and-stretch hop, used when the player lands a rep.</summary>
        public void Bump() => _bump = 1f;
        void OnDestroy() { if (_rig) Destroy(_rig.gameObject); if (_rt) { _rt.Release(); Destroy(_rt); } }
    }
}
