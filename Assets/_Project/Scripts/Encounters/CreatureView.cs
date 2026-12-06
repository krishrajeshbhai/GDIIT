using UnityEngine;

namespace FitBeasts.Encounters
{
    /// <summary>The wild FitBeast in AR: any imported model normalized to a common size, idles, faces the player,
    /// reacts to each validated rep and plays a capture or escape animation. Purely visual.</summary>
    public sealed class CreatureView : MonoBehaviour
    {
        public const float TargetHeight = 0.45f;
        private Transform _pivot, _cam; private Vector3 _baseScale; private float _t, _hit, _modeT; private int _mode; // 0 idle, 1 capture, 2 flee
        private Vector3 _fleeDir; private Transform _ring; public const float Hover = 0.14f;

        public static CreatureView Create(Transform parent, GameObject model, Color tint, Transform cam, Quaternion modelRotation = default)
        {
            var root = new GameObject("Creature"); root.transform.SetParent(parent, false);
            var v = root.AddComponent<CreatureView>(); v._cam = cam;
            var pivot = new GameObject("Pivot").transform; pivot.SetParent(root.transform, false);
            GameObject m;
            if (model) m = Instantiate(model, pivot);
            else { m = GameObject.CreatePrimitive(PrimitiveType.Sphere); m.transform.SetParent(pivot, false); Destroy(m.GetComponent<Collider>()); m.GetComponent<Renderer>().material.color = tint; }
            foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
            Normalize(m.transform, pivot, modelRotation);
            v._pivot = pivot; v._baseScale = pivot.localScale;
            var ring = GameObject.CreatePrimitive(PrimitiveType.Quad); Destroy(ring.GetComponent<Collider>()); ring.name = "GlowRing"; ring.transform.SetParent(root.transform, false);
            ring.transform.localRotation = Quaternion.Euler(90, 0, 0); ring.transform.localPosition = new Vector3(0, 0.005f, 0); ring.transform.localScale = Vector3.one * (TargetHeight * 0.9f);
            ring.GetComponent<Renderer>().material = new Material(Shader.Find("Sprites/Default")) { mainTexture = FitBeasts.UI.UiKit.Glow.texture, color = new Color(tint.r, tint.g, tint.b, 0.85f) }; v._ring = ring.transform;
            if (cam) { var d = cam.position - root.transform.position; d.y = 0; if (d.sqrMagnitude > 1e-4f) root.transform.rotation = Quaternion.LookRotation(d); }
            return v;
        }

        /// <summary>Scales the model to TargetHeight and puts its feet on the pivot origin, whatever the source units.</summary>
        /// <summary>Soft vertical light beam so the beast can be spotted from a few metres away, even at night.</summary>
        public void AddBeacon(Color c)
        {
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(beam.GetComponent<Collider>()); beam.name = "Beacon"; beam.transform.SetParent(transform, false);
            beam.transform.localPosition = new Vector3(0, 1.45f, 0); beam.transform.localScale = new Vector3(0.035f, 0.9f, 0.035f);   // starts above the head
            beam.GetComponent<Renderer>().material = new Material(Shader.Find("Sprites/Default")) { color = new Color(c.r, c.g, c.b, 0.35f) };
            _beacon = beam.transform;
        }
        private Transform _beacon;

        /// <summary>Shiny variant: an alternate colourway (hue shifted, pale parts turned gold) on instanced materials.</summary>
        public static void MakeShiny(GameObject m)
        {
            foreach (var r in m.GetComponentsInChildren<Renderer>(true))
                foreach (var mat in r.materials)
                {
                    string prop = mat.HasProperty("_BaseColor") ? "_BaseColor" : mat.HasProperty("_Color") ? "_Color" : null; if (prop == null) continue;
                    var c = mat.GetColor(prop); Color.RGBToHSV(c, out float h, out float sat, out float v);
                    var n = sat > 0.15f ? Color.HSVToRGB((h + 0.45f) % 1f, Mathf.Min(1f, sat * 1.1f), Mathf.Max(v, 0.55f)) : Color.Lerp(c, new Color(1f, 0.82f, 0.35f), 0.55f);
                    n.a = c.a; mat.SetColor(prop, n);
                }
        }

        public static void Normalize(Transform m, Transform pivot, Quaternion rotation = default)
        {
            m.localPosition = Vector3.zero; m.localRotation = rotation.x == 0f && rotation.y == 0f && rotation.z == 0f && rotation.w == 0f ? Quaternion.identity : rotation; pivot.localScale = Vector3.one;
            var rs = m.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) return;
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            Vector3 lc = pivot.InverseTransformPoint(b.center), lb = pivot.InverseTransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
            m.localPosition = new Vector3(-lc.x, -lb.y, -lc.z);
            float size = Mathf.Max(b.size.y, Mathf.Max(b.size.x, b.size.z) * 0.7f);
            pivot.localScale = Vector3.one * (TargetHeight / Mathf.Max(size, 1e-4f));
        }

        public void Hit() { if (_mode == 0) _hit = 1f; }
        public void Capture() { _mode = 1; _modeT = 0; }
        public void Flee() { _mode = 2; _modeT = 0; _fleeDir = _cam ? Vector3.ProjectOnPlane(transform.position - _cam.position, Vector3.up).normalized : -transform.forward; if (_fleeDir.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(_fleeDir); }

        private void Update()
        {
            float dt = Time.deltaTime; _t += dt;
            if (_cam && _mode != 2)
            {
                var d = _cam.position - transform.position; d.y = 0;
                if (d.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), dt * 4f);
            }
            if (_mode == 0)
            {
                _hit = Mathf.Max(0f, _hit - dt * 3.5f);
                float k = (1f + Mathf.Sin(_t * 4.2f) * 0.025f) * (1f - 0.3f * Mathf.Sin(_hit * Mathf.PI));
                float side = 1f / Mathf.Sqrt(k);
                _pivot.localScale = new Vector3(_baseScale.x * side, _baseScale.y * k, _baseScale.z * side);
                _pivot.localPosition = new Vector3(0f, Hover + Mathf.Sin(_t * 1.8f) * 0.035f + _hit * 0.05f, -_hit * 0.04f);
                if (_ring) { float s = TargetHeight * (0.85f + Mathf.Sin(_t * 3f) * 0.08f); _ring.localScale = new Vector3(s, s, 1); }
                if (_beacon) { float w = 0.035f * (1f + Mathf.Sin(_t * 4f) * 0.3f); _beacon.localScale = new Vector3(w, 0.9f, w); }
                return;
            }
            _modeT += dt; float p = Mathf.Clamp01(_modeT / 1.3f);
            if (_mode == 1)
            {
                _pivot.localRotation = Quaternion.Euler(0f, p * p * 1080f, 0f);
                _pivot.localPosition = new Vector3(0f, Mathf.Sin(p * Mathf.PI) * 0.25f, 0f);
                _pivot.localScale = _baseScale * (1f - p) * (1f - p);
            }
            else
            {
                transform.position += _fleeDir * dt * 1.4f;
                _pivot.localPosition = new Vector3(0f, Mathf.Abs(Mathf.Sin(_modeT * 12f)) * 0.06f, 0f);
                _pivot.localScale = _baseScale * (1f - p);
            }
            if (p >= 1f) _pivot.gameObject.SetActive(false);
        }
    }
}
