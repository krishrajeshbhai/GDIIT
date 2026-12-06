using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using FitBeasts.Core;
using FitBeasts.Encounters;
using FitBeasts.UI;
using UnityEngine;
using UnityEngine.Networking;

namespace FitBeasts.World
{
    /// <summary>3D exploration map over OpenStreetMap, restyled in the game palette. Shows the player, a reach ring,
    /// 3D FitBeasts with name labels and element rings, and a guide line to the selected one.
    /// Runs full-screen in the Map scene or as a live minimap (own layer + render texture) inside AR.</summary>
    public sealed class MapWorld : MonoBehaviour
    {
        public const int MapLayer = 29; public const float CreatureHeight = 30f;
        public event Action<DiscoveryPoint> Selected;
        public DiscoveryPoint SelectedPoint { get; private set; }
        public IEnumerable<DiscoveryPoint> Points { get { foreach (var b in _beasts.Values) yield return b.p; } }
        public bool HasOrigin => _hasOrigin; public Camera Cam => _cam;

        Camera _cam; bool _mini; double _ox, _oy, _k = 1; bool _hasOrigin; float _yaw, _camDist = 430f, _pitch = 50f;
        Transform _player, _accuracy, _reach, _selRing; Material _tileMat, _flatMat; LineRenderer _path; Vector3 _playerTarget;
        readonly Dictionary<(int, int), Renderer> _tiles = new Dictionary<(int, int), Renderer>();
        readonly Dictionary<string, (DiscoveryPoint p, Transform t, TextMesh label, Transform ring)> _beasts = new Dictionary<string, (DiscoveryPoint, Transform, TextMesh, Transform)>();
        readonly Queue<(int x, int y)> _queue = new Queue<(int, int)>(); int _inFlight; (int x, int y) _centerTile = (-1, -1); bool _spawnsAdded;
        Vector2 _pressPos; bool _pressing; float _pressT; static Texture2D _gridTex;

        public void Init(Camera cam, bool minimap = false, RenderTexture target = null)
        {
            _mini = minimap; if (minimap) transform.position = new Vector3(0, -20000, 0);
            if (cam == null) { cam = new GameObject("MapCam").AddComponent<Camera>(); cam.transform.SetParent(transform); }
            _cam = cam; _cam.clearFlags = CameraClearFlags.SolidColor; _cam.backgroundColor = new Color(0.07f, 0.16f, 0.2f); _cam.fieldOfView = minimap ? 40 : 50; _cam.farClipPlane = 4000; _cam.nearClipPlane = 1;
            _cam.cullingMask = 1 << MapLayer; if (target) _cam.targetTexture = target;
            if (minimap) { _camDist = 260f; _pitch = 62f; }
            var sun = new GameObject("MapSun").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.SetParent(transform, false); sun.transform.rotation = Quaternion.Euler(50, -30, 0); sun.intensity = 1.2f; sun.cullingMask = 1 << MapLayer;
            var fill = new GameObject("MapFill").AddComponent<Light>(); fill.type = LightType.Directional; fill.transform.SetParent(transform, false); fill.transform.rotation = Quaternion.Euler(30, 150, 0); fill.intensity = 0.5f; fill.color = new Color(0.6f, 0.7f, 1f); fill.cullingMask = 1 << MapLayer;
            _tileMat = new Material(Shader.Find("Sprites/Default"));
            _flatMat = new Material(Shader.Find("Sprites/Default")) { mainTexture = UiKit.Circle.texture };
            _player = BuildAvatar();
            _accuracy = Disc("Accuracy", new Color(0.3f, 0.7f, 1f, .12f), 1f, 0.05f, transform);
            _reach = Disc("Reach", new Color(0.18f, 0.9f, 0.77f, .22f), Overworld.EligibleRadius * 2f, 0.1f, transform);
            _selRing = Disc("Selection", new Color(1f, 0.78f, 0.34f, .75f), 40f, 0.4f, transform); _selRing.gameObject.SetActive(false);
            _path = new GameObject("Path").AddComponent<LineRenderer>(); _path.transform.SetParent(transform, false); _path.gameObject.layer = MapLayer; _path.useWorldSpace = true;
            _path.material = new Material(Shader.Find("Sprites/Default")); _path.startWidth = _path.endWidth = minimap ? 6f : 5f; _path.startColor = new Color(1f, 0.85f, 0.4f, .95f); _path.endColor = new Color(1f, 0.78f, 0.34f, .5f); _path.positionCount = 0;
        }

        void Layerize(GameObject g) { foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = MapLayer; }

        static Texture2D GridTex()
        {
            if (_gridTex) return _gridTex; const int n = 128; _gridTex = new Texture2D(n, n) { wrapMode = TextureWrapMode.Repeat };
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) _gridTex.SetPixel(x, y, (x % 32 == 0 || y % 32 == 0) ? new Color(0.22f, 0.42f, 0.42f) : new Color(0.12f, 0.27f, 0.3f));
            _gridTex.Apply(); return _gridTex;
        }

        Transform Disc(string name, Color c, float diameter, float y, Transform parent)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = name; Destroy(q.GetComponent<Collider>()); q.transform.SetParent(parent, false); q.layer = MapLayer;
            q.transform.localRotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = new Vector3(diameter, diameter, 1); q.transform.localPosition = new Vector3(0, y, 0);
            q.GetComponent<Renderer>().material = new Material(_flatMat) { color = c }; return q.transform;
        }

        Transform BuildAvatar()
        {
            var root = new GameObject("Player").transform; root.SetParent(transform, false);
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            Material M(Color c) { var m = new Material(lit); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", 0.5f); return m; }
            void P(PrimitiveType t, Vector3 pos, Vector3 sc, Color c) { var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>()); g.transform.SetParent(root, false); g.transform.localPosition = pos; g.transform.localScale = sc; g.GetComponent<Renderer>().material = M(c); }
            P(PrimitiveType.Capsule, new Vector3(0, 9, 0), new Vector3(8, 9, 8), new Color(0.48f, 0.36f, 1f));
            P(PrimitiveType.Sphere, new Vector3(0, 21, 0), Vector3.one * 8f, new Color(0.95f, 0.84f, 0.74f));
            P(PrimitiveType.Sphere, new Vector3(0, 24, 0), new Vector3(8.6f, 3.6f, 8.6f), UiKit.Vitalis);
            P(PrimitiveType.Cube, new Vector3(0, 10, 4.2f), new Vector3(5, 7, 2), new Color(1f, 0.78f, 0.34f));   // backpack
            var shadow = Disc("Shadow", new Color(0, 0, 0, .35f), 16f, 0.2f, root);
            Layerize(root.gameObject); return root;
        }

        Vector3 Local(double lat, double lon) => new Vector3((float)((TileMath.MercX(lon) - _ox) * _k), 0, (float)((TileMath.MercY(lat) - _oy) * _k));

        public void SetPlayer(double lat, double lon, float accuracy)
        {
            if (!_hasOrigin) { _ox = TileMath.MercX(lon); _oy = TileMath.MercY(lat); _k = Math.Cos(lat * Math.PI / 180.0); _hasOrigin = true; _player.localPosition = Vector3.zero; }
            _playerTarget = Local(lat, lon);
            _accuracy.localScale = new Vector3(Mathf.Max(10, accuracy * 2), Mathf.Max(10, accuracy * 2), 1);
            var t = TileMath.TileAt(lat, lon, TileMath.Zoom);
            if (t != _centerTile) { _centerTile = t; RefreshTiles(); RefreshBeasts(lat, lon); }
            if (!_spawnsAdded && GeoTracker.Instance != null && GeoTracker.Instance.HasAnchor) { _spawnsAdded = true; RefreshBeasts(lat, lon); }
        }

        void RefreshTiles()
        {
            var keep = new HashSet<(int, int)>(); int R = _mini ? 1 : 2;
            for (int dx = -R; dx <= R; dx++) for (int dy = -R; dy <= R; dy++)
            {
                var key = (_centerTile.x + dx, _centerTile.y + dy); keep.Add(key); if (_tiles.ContainsKey(key)) continue;
                var (mx, my) = TileMath.TileCorner(key.Item1, key.Item2, TileMath.Zoom); double s = TileMath.TileSize(TileMath.Zoom);
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad); q.name = $"Tile {key.Item1},{key.Item2}"; Destroy(q.GetComponent<Collider>()); q.transform.SetParent(transform, false); q.layer = MapLayer;
                q.transform.localRotation = Quaternion.Euler(90, 0, 0); q.transform.localScale = new Vector3((float)(s * _k) + 0.3f, (float)(s * _k) + 0.3f, 1);
                q.transform.localPosition = new Vector3((float)((mx + s / 2 - _ox) * _k), 0, (float)((my - s / 2 - _oy) * _k));
                var r = q.GetComponent<Renderer>(); r.material = new Material(_tileMat) { mainTexture = GridTex() }; _tiles[key] = r; _queue.Enqueue(key);
            }
            foreach (var k in new List<(int, int)>(_tiles.Keys)) if (!keep.Contains(k)) { Destroy(_tiles[k].material); Destroy(_tiles[k].gameObject); _tiles.Remove(k); }
        }

        void RefreshBeasts(double lat, double lon)
        {
            var gt = GeoTracker.Instance; var data = GameServices.Instance != null ? GameServices.Instance.Prog.Data : null;
            var pts = Overworld.PointsNear(lat, lon, _mini ? 2 : 4);
            if (gt != null && gt.HasAnchor) pts.AddRange(Overworld.NearbySpawns(gt.AnchorLat, gt.AnchorLon, DateTime.Now, data == null || data.creatures.Count == 0));
            var now = new HashSet<string>(); var set = CreatureModelSet.Instance;
            foreach (var p in pts)
            {
                now.Add(p.Id); if (_beasts.ContainsKey(p.Id)) continue;
                var root = new GameObject("Beast " + p.Creature.Id).transform; root.SetParent(transform, false); root.localPosition = Local(p.Lat, p.Lon);
                var pivot = new GameObject("Pivot").transform; pivot.SetParent(root, false);
                int i = ContentDb.IndexOf(p.Creature); var model = set ? set.Model(i) : null;
                var m = model ? Instantiate(model, pivot) : GameObject.CreatePrimitive(PrimitiveType.Sphere); if (!model) m.transform.SetParent(pivot, false);
                foreach (var c in m.GetComponentsInChildren<Collider>()) Destroy(c);
                CreatureView.Normalize(m.transform, pivot, set ? set.Rotation(i) : Quaternion.identity); pivot.localScale *= CreatureHeight / CreatureView.TargetHeight;
                var col = UiKit.ElementColor(p.Creature.Element);
                var ring = Disc("Ring", new Color(col.r, col.g, col.b, .55f), 30f, 0.3f, root);
                Disc("Shadow", new Color(0, 0, 0, .3f), 20f, 0.25f, root);
                TextMesh label = null;
                if (!_mini)
                {
                    var lg = new GameObject("Label"); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(0, CreatureHeight + 12f, 0);
                    label = lg.AddComponent<TextMesh>(); label.font = UiKit.Display; label.GetComponent<MeshRenderer>().material = UiKit.Display.material; label.text = p.Creature.DisplayName;
                    label.characterSize = 1.6f; label.fontSize = 64; label.anchor = TextAnchor.MiddleCenter; label.alignment = TextAlignment.Center; label.color = Color.white;
                }
                var bc = root.gameObject.AddComponent<BoxCollider>(); bc.center = new Vector3(0, CreatureHeight / 2, 0); bc.size = new Vector3(34, CreatureHeight + 10, 34);
                Layerize(root.gameObject); _beasts[p.Id] = (p, root, label, ring);
            }
            foreach (var id in new List<string>(_beasts.Keys)) if (!now.Contains(id)) { if (SelectedPoint != null && SelectedPoint.Id == id) Select(null); Destroy(_beasts[id].t.gameObject); _beasts.Remove(id); }
        }

        public void Select(DiscoveryPoint p)
        {
            SelectedPoint = p; _selRing.gameObject.SetActive(p != null);
            if (p != null && !_mini) Feedback.Tap();
            Selected?.Invoke(p);
        }
        public void SelectById(string id) { if (id != null && _beasts.TryGetValue(id, out var b)) Select(b.p); }
        public void ResetNorth() => _yaw = 0f;

        void Update()
        {
            if (_cam == null || !_hasOrigin) return;
            if (!_mini) HandleInput();
            _player.localPosition = Vector3.Lerp(_player.localPosition, _playerTarget, Time.deltaTime * 3f);
            _accuracy.localPosition = _player.localPosition + Vector3.up * 0.05f; _reach.localPosition = _player.localPosition + Vector3.up * 0.1f;
            float t = Time.time; _reach.localScale = Vector3.one * (Overworld.EligibleRadius * 2f) * (1f + Mathf.Sin(t * 2.5f) * 0.03f); _reach.localScale = new Vector3(_reach.localScale.x, _reach.localScale.y, 1);
            var target = transform.TransformPoint(_player.localPosition + Vector3.up * 10f); var rot = Quaternion.Euler(_pitch, _yaw, 0);
            _cam.transform.position = Vector3.Lerp(_cam.transform.position, target - rot * Vector3.forward * _camDist, _cam.transform.position == Vector3.zero ? 1f : Time.deltaTime * 4f);
            _cam.transform.rotation = Quaternion.Slerp(_cam.transform.rotation, rot, Time.deltaTime * 6f);
            var data = GameServices.Instance != null ? GameServices.Instance.Prog.Data : null; long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            foreach (var (p, tr, label, ring) in _beasts.Values)
            {
                if (!tr) continue; var pivot = tr.GetChild(0); bool rest = data != null && Overworld.OnCooldown(data, p.Id, now);
                float ph = (p.Id.GetHashCode() & 255) / 40f; bool sel = SelectedPoint == p;
                pivot.localPosition = new Vector3(0, rest ? 0 : 3f + Mathf.Abs(Mathf.Sin(t * (sel ? 5f : 2f) + ph)) * (sel ? 7f : 3f), 0);
                var look = _cam.transform.position - tr.position; look.y = 0; if (look.sqrMagnitude > 1) pivot.rotation = Quaternion.Slerp(pivot.rotation, Quaternion.LookRotation(look) * Quaternion.Inverse(Quaternion.identity), Time.deltaTime * 3f);
                tr.localScale = Vector3.one * (rest ? 0.55f : sel ? 1.15f : 1f);
                ring.localScale = new Vector3(30f + Mathf.Sin(t * 3f + ph) * 3f, 30f + Mathf.Sin(t * 3f + ph) * 3f, 1);
                if (label) { label.transform.rotation = _cam.transform.rotation; label.text = rest ? p.Creature.DisplayName + " (resting)" : p.Creature.DisplayName; label.color = rest ? new Color(1, 1, 1, .5f) : Color.white; }
            }
            if (SelectedPoint != null && _beasts.TryGetValue(SelectedPoint.Id, out var s) && s.t)
            {
                _selRing.localPosition = s.t.localPosition + Vector3.up * 0.4f; float sc = 40f + Mathf.Sin(t * 4f) * 4f; _selRing.localScale = new Vector3(sc, sc, 1);
                _path.positionCount = 2; _path.SetPosition(0, transform.TransformPoint(_player.localPosition + Vector3.up * 0.6f)); _path.SetPosition(1, transform.TransformPoint(s.t.localPosition + Vector3.up * 0.6f));
            }
            else _path.positionCount = 0;
            while (_inFlight < 4 && _queue.Count > 0) { var k = _queue.Dequeue(); if (_tiles.ContainsKey(k)) StartCoroutine(LoadTile(k)); }
        }

        void HandleInput()
        {
            Vector2 pos; bool down, up, held; var ts = UnityEngine.InputSystem.Touchscreen.current; var ms = UnityEngine.InputSystem.Mouse.current; bool touch = false;
            if (ts != null && (ts.primaryTouch.press.isPressed || ts.primaryTouch.press.wasReleasedThisFrame)) { touch = true; pos = ts.primaryTouch.position.ReadValue(); down = ts.primaryTouch.press.wasPressedThisFrame; up = ts.primaryTouch.press.wasReleasedThisFrame; held = ts.primaryTouch.press.isPressed; }
            else if (ms != null) { pos = ms.position.ReadValue(); down = ms.leftButton.wasPressedThisFrame; up = ms.leftButton.wasReleasedThisFrame; held = ms.leftButton.isPressed; }
            else return;
            var es = UnityEngine.EventSystems.EventSystem.current;
            if (down) { _pressing = !(es != null && es.IsPointerOverGameObject(touch ? ts.primaryTouch.touchId.ReadValue() : -1)); _pressPos = pos; _pressT = Time.unscaledTime; }
            if (!_pressing) return;
            if (held && !down && (pos - _pressPos).magnitude > Screen.width * 0.02f) _yaw += (touch ? ts.primaryTouch.delta.ReadValue().x : ms.delta.ReadValue().x) * 0.15f;
            if (up)
            {
                _pressing = false;
                if ((pos - _pressPos).magnitude < Screen.width * 0.03f && Time.unscaledTime - _pressT < 0.5f && Physics.Raycast(_cam.ScreenPointToRay(pos), out var hit, 6000f, 1 << MapLayer))
                    foreach (var b in _beasts.Values) if (b.t == hit.transform) { Select(b.p); return; }
            }
        }

        /// <summary>Recolours OpenStreetMap's light style into the game palette: deep teal land, bright paths, glowing water.</summary>
        static void Stylize(Texture2D tex)
        {
            var px = tex.GetPixels32();
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i]; float r = c.r / 255f, g = c.g / 255f, b = c.b / 255f, L = 0.299f * r + 0.587f * g + 0.114f * b, mx = Mathf.Max(r, Mathf.Max(g, b)), mn = Mathf.Min(r, Mathf.Min(g, b)), sat = mx - mn;
                Color o;
                if (b > r + 0.08f && b > g - 0.02f && sat > 0.12f) o = new Color(0.2f, 0.62f, 0.95f);                              // water
                else if (g > r + 0.04f && g >= b && sat > 0.07f) o = Color.Lerp(new Color(0.16f, 0.48f, 0.36f), new Color(0.3f, 0.7f, 0.45f), L); // parks, grass
                else if (L > 0.94f && sat < 0.06f) o = new Color(0.93f, 0.97f, 1f);                                                    // roads & paths
                else if (sat < 0.08f && L < 0.86f) o = Color.Lerp(new Color(0.32f, 0.34f, 0.55f), new Color(0.55f, 0.56f, 0.78f), L);   // buildings
                else if (r > g + 0.08f && sat > 0.15f) o = Color.Lerp(new Color(0.95f, 0.55f, 0.35f), new Color(1f, 0.8f, 0.5f), L);    // major roads (orange/red)
                else o = Color.Lerp(new Color(0.1f, 0.3f, 0.32f), new Color(0.2f, 0.45f, 0.44f), L);                                    // land
                if (L < 0.35f && sat < 0.2f) o = Color.Lerp(o, new Color(0.95f, 0.95f, 1f), 0.6f);                                     // labels stay readable
                px[i] = o;
            }
            tex.SetPixels32(px); tex.Apply();
        }

        IEnumerator LoadTile((int x, int y) k)
        {
            _inFlight++;
            string path = Path.Combine(Application.persistentDataPath, "tiles", TileMath.Zoom.ToString(), $"{k.x}_{k.y}.png"); Texture2D tex = null;
            if (File.Exists(path) && (DateTime.UtcNow - File.GetLastWriteTimeUtc(path)).TotalDays < 30) { tex = new Texture2D(2, 2, TextureFormat.RGBA32, false); tex.LoadImage(File.ReadAllBytes(path)); }
            else
            {
                using var req = UnityWebRequest.Get($"https://tile.openstreetmap.org/{TileMath.Zoom}/{k.x}/{k.y}.png");
                req.SetRequestHeader("User-Agent", "FitBeastsGO/" + Application.version + " (Unity; on-device fitness game)"); req.timeout = 15;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success)
                {
                    tex = new Texture2D(2, 2, TextureFormat.RGBA32, false); tex.LoadImage(req.downloadHandler.data);
                    try { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllBytes(path, req.downloadHandler.data); } catch { }
                }
            }
            if (tex) { Stylize(tex); tex.wrapMode = TextureWrapMode.Clamp; if (_tiles.TryGetValue(k, out var r) && r) r.material.mainTexture = tex; else Destroy(tex); }
            _inFlight--;
        }

        void OnDestroy() { foreach (var r in _tiles.Values) if (r && r.material) { if (r.material.mainTexture != _gridTex) Destroy(r.material.mainTexture); Destroy(r.material); } }
    }
}
