using System;
using System.Collections;
using FitBeasts.Core;
using UnityEngine;

namespace FitBeasts.World
{
    /// <summary>Single, persistent GPS source (lives on GameServices) shared by the map and the AR minimap.
    /// Counts walked distance with jitter/vehicle filtering and reports newly discovered regions.
    /// Real GPS only on devices; the Unity Editor (never a build) simulates a fix movable with WASD for development.</summary>
    public sealed class GeoTracker : MonoBehaviour
    {
        public static GeoTracker Instance { get; private set; }
        public double Lat { get; private set; } public double Lon { get; private set; } public float Accuracy { get; private set; }
        public double FixTime { get; private set; } public bool HasFix { get; private set; }
        public string State { get; private set; } = "idle";   // idle, init, ok, denied, off, failed
        public bool Simulated => Application.isEditor && State != "ok";
        public bool Stale => HasFix && Now - FixTime > 30;
        public double AnchorLat { get; private set; } public double AnchorLon { get; private set; } public bool HasAnchor { get; private set; }
        public event Action<string> NewRegion;
        static double Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        readonly DistanceTracker _tracker = new DistanceTracker(); bool _started;

        void Awake() { Instance = this; }

        public void Begin() { if (_started) return; _started = true; StartCoroutine(StartLocation()); }

        IEnumerator StartLocation()
        {
            State = "init";
#if UNITY_EDITOR
            State = "sim"; yield break;   // editor: simulated fix (WASD), never real location
#endif
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.FineLocation))
            {
                bool done = false; var cb = new UnityEngine.Android.PermissionCallbacks();
                cb.PermissionGranted += _ => done = true; cb.PermissionDenied += _ => done = true; cb.PermissionDeniedAndDontAskAgain += _ => done = true;
                UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.FineLocation, cb);
                float t = 0; while (!done && t < 60f) { t += Time.unscaledDeltaTime; yield return null; }
                if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.FineLocation)) { State = "denied"; _started = false; yield break; }
            }
#endif
            bool enabled = false;
            try { enabled = Input.location.isEnabledByUser; } catch (Exception e) { Debug.LogWarning("[FitBeasts] location unavailable: " + e.Message); State = "failed"; _started = false; yield break; }
            if (!enabled) { State = "off"; _started = false; yield break; }
            Input.location.Start(4f, 1f);
            float w = 0; while (Input.location.status == LocationServiceStatus.Initializing && w < 30f) { w += Time.unscaledDeltaTime; yield return null; }
            State = Input.location.status == LocationServiceStatus.Running ? "ok" : "failed"; if (State != "ok") _started = false;
        }

        void Update()
        {
            if (State == "ok")
            {
                try { var li = Input.location.lastData; if (li.timestamp > FixTime) Apply(li.latitude, li.longitude, li.horizontalAccuracy, li.timestamp); }
                catch (Exception e) { State = "failed"; _started = false; Debug.LogWarning(e.Message); }
            }
            else if (Simulated && _started)
            {
                double lat = HasFix ? Lat : 13.5550, lon = HasFix ? Lon : 80.0250; var kb = UnityEngine.InputSystem.Keyboard.current; float step = 4f * Time.deltaTime;
                if (kb != null) { if (kb.wKey.isPressed) lat += step / 110540.0; if (kb.sKey.isPressed) lat -= step / 110540.0; if (kb.dKey.isPressed) lon += step / (111320.0 * Math.Cos(lat * Math.PI / 180)); if (kb.aKey.isPressed) lon -= step / (111320.0 * Math.Cos(lat * Math.PI / 180)); }
                Apply(lat, lon, 5f, Now + Time.time % 1);
            }
        }

#if UNITY_EDITOR
        public void SimMoveTo(double lat, double lon) { if (Simulated) Apply(lat, lon, 5f, Now); }
#endif
        void Apply(double lat, double lon, float acc, double t)
        {
            Lat = lat; Lon = lon; Accuracy = acc; FixTime = Math.Min(t, Now); HasFix = true;
            if (!HasAnchor && acc <= Overworld.MaxAccuracyForEncounter) { AnchorLat = lat; AnchorLon = lon; HasAnchor = true; }
            var gs = GameServices.Instance; if (gs == null) return;
            double m = _tracker.Feed(lat, lon, acc, t); if (m > 0) gs.Prog.AddDistance((float)m, DateTime.Now);
            var r = Overworld.RegionAt(lat, lon); if (gs.Prog.VisitRegion(r)) NewRegion?.Invoke(r);
        }

        public float DistanceTo(DiscoveryPoint p) => HasFix ? (float)GeoMath.Distance(Lat, Lon, p.Lat, p.Lon) : float.MaxValue;
        public static string Direction(double fromLat, double fromLon, double toLat, double toLon)
        {
            var (e, n) = GeoMath.Offset(fromLat, fromLon, toLat, toLon); double deg = (Math.Atan2(e, n) * 180 / Math.PI + 360) % 360;
            string[] dirs = { "north", "north-east", "east", "south-east", "south", "south-west", "west", "north-west" }; return dirs[(int)Math.Round(deg / 45) % 8];
        }
    }
}
