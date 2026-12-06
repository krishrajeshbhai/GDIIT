using System;
using System.Collections;
using System.Linq;
using FitBeasts.Core;
using FitBeasts.World;
using UnityEngine;
using UnityEngine.UI;
using static FitBeasts.UI.UiKit;

namespace FitBeasts.UI
{
    /// <summary>Exploration: real GPS over a stylised OpenStreetMap. Pick a FitBeast, follow the guide line, and when you
    /// are within reach the map shrinks into a minimap and the AR camera opens on the creature.</summary>
    public sealed partial class ScreenHost
    {
        private MapWorld _map; private GeoTracker Geo => GeoTracker.Instance;
        private Text _region, _gps, _cardTitle, _cardInfo; private Image _gpsDot, _barFill; private RectTransform _card, _previewHolder; private Button _cardBtn; private Text _cardBtnText;
        private string _previewFor; private bool _leaving; private float _arrivalHold;

        private void WorldMap()
        {
            Geo.Begin(); Geo.NewRegion += OnNewRegion;
            _map = new GameObject("MapWorld").AddComponent<MapWorld>(); _map.Init(Camera.main); _map.Selected += _ => { _previewFor = null; _arrivalHold = 0; };

            // status pill
            var top = Img(_canvas.transform, "Status", new Color(0.03f, 0.1f, 0.14f, .9f)); var tr = top.rectTransform; tr.anchorMin = new Vector2(0, 1); tr.anchorMax = new Vector2(1, 1); tr.pivot = new Vector2(.5f, 1);
            tr.offsetMin = new Vector2(30, -_safeTop - 300); tr.offsetMax = new Vector2(-150, -_safeTop - 190); top.gameObject.AddComponent<Outline>().effectColor = new Color(0.18f, 0.9f, 0.77f, .35f);
            _gpsDot = Img(top.transform, "Dot", Dim, false); _gpsDot.sprite = Circle; var dr = _gpsDot.rectTransform; dr.anchorMin = dr.anchorMax = new Vector2(0, .5f); dr.sizeDelta = new Vector2(26, 26); dr.anchoredPosition = new Vector2(36, 0);
            _region = Label(top.transform, "Finding you...", 38, Gold, TextAnchor.UpperLeft, true); Stretch(_region.rectTransform, 64, 44, 20, 10);
            _gps = Label(top.transform, "", 24, Dim, TextAnchor.LowerLeft); Stretch(_gps.rectTransform, 64, 10, 20, 60);
            var north = Btn(_canvas.transform, "N", new Color(0.03f, 0.1f, 0.14f, .9f), () => _map.ResetNorth(), 110, 40, Gold); var nr = north.GetComponent<RectTransform>(); nr.anchorMin = nr.anchorMax = new Vector2(1, 1); nr.pivot = new Vector2(1, 1); nr.sizeDelta = new Vector2(110, 110); nr.anchoredPosition = new Vector2(-30, -_safeTop - 190);

            // target card
            var card = Img(_canvas.transform, "Card", new Color(0.03f, 0.1f, 0.14f, .94f)); _card = card.rectTransform; _card.anchorMin = Vector2.zero; _card.anchorMax = new Vector2(1, 0); _card.pivot = new Vector2(.5f, 0);
            _card.offsetMin = new Vector2(30, 200); _card.offsetMax = new Vector2(-30, 560); card.gameObject.AddComponent<Outline>().effectColor = new Color(0.18f, 0.9f, 0.77f, .4f); card.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -8);
            _previewHolder = new GameObject("Preview", typeof(RectTransform)).GetComponent<RectTransform>(); _previewHolder.SetParent(card.transform, false); _previewHolder.anchorMin = new Vector2(0, 0); _previewHolder.anchorMax = new Vector2(0, 1); _previewHolder.pivot = new Vector2(0, .5f); _previewHolder.offsetMin = new Vector2(16, 16); _previewHolder.offsetMax = new Vector2(276, -16);
            _cardTitle = Label(card.transform, "", 44, TextCol, TextAnchor.UpperLeft, true); var ct = _cardTitle.rectTransform; ct.anchorMin = new Vector2(0, 1); ct.anchorMax = new Vector2(1, 1); ct.offsetMin = new Vector2(296, -96); ct.offsetMax = new Vector2(-24, -24);
            _cardInfo = Label(card.transform, "", 28, Dim, TextAnchor.UpperLeft); var ci = _cardInfo.rectTransform; ci.anchorMin = new Vector2(0, 1); ci.anchorMax = new Vector2(1, 1); ci.offsetMin = new Vector2(296, -196); ci.offsetMax = new Vector2(-24, -98);
            var bar = Img(card.transform, "Proximity", new Color(1, 1, 1, .12f)); var br = bar.rectTransform; br.anchorMin = new Vector2(0, 0); br.anchorMax = new Vector2(1, 0); br.offsetMin = new Vector2(296, 132); br.offsetMax = new Vector2(-24, 148);
            _barFill = Img(bar.transform, "Fill", Vitalis); var bf = _barFill.rectTransform; bf.anchorMin = Vector2.zero; bf.anchorMax = new Vector2(0.02f, 1); bf.offsetMin = bf.offsetMax = Vector2.zero;
            _cardBtn = Btn(card.transform, "", Ember, OnCardButton, 100, 36, Hex("1A0B05")); var cb = _cardBtn.GetComponent<RectTransform>(); cb.anchorMin = new Vector2(0, 0); cb.anchorMax = new Vector2(1, 0); cb.pivot = new Vector2(.5f, 0); cb.offsetMin = new Vector2(296, 20); cb.offsetMax = new Vector2(-24, 116);
            _cardBtnText = _cardBtn.GetComponentInChildren<Text>();
            var att = Label(_canvas.transform, "(c) OpenStreetMap contributors", 20, new Color(1, 1, 1, .75f), TextAnchor.LowerRight); var ar = att.rectTransform; ar.anchorMin = ar.anchorMax = new Vector2(1, 0); ar.pivot = new Vector2(1, 0); ar.sizeDelta = new Vector2(520, 36); ar.anchoredPosition = new Vector2(-34, 566);
            Size(Label(_content, "", 10).gameObject, 1);
        }

        private void OnNewRegion(string r) { if (this) { Toast("New region discovered: " + r); Feedback.Reward(); } }

        private DiscoveryPoint NearestAvailable(out float dist)
        {
            dist = float.MaxValue; DiscoveryPoint best = null; long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            foreach (var p in _map.Points) { if (Overworld.OnCooldown(P.Data, p.Id, now)) continue; float d = Geo.DistanceTo(p); if (d < dist) { dist = d; best = p; } }
            return best;
        }

        private void OnCardButton()
        {
            var p = _map.SelectedPoint;
            if (p == null) { var n = NearestAvailable(out _); if (n != null) _map.Select(n); return; }
            if (Overworld.Eligibility(P.Data, p, Geo.Lat, Geo.Lon, Geo.Accuracy, DateTimeOffset.UtcNow.ToUnixTimeSeconds()) == null) StartCoroutine(Arrive(p));
            else _map.ResetNorth();
        }

        private void TickMap()
        {
            if (_map == null || _leaving) return;
            if (!Geo.HasFix)
            {
                _gpsDot.color = Dim; _region.text = "Location";
                _gps.text = Geo.State == "denied" ? "Allow location to explore. Training & battles still work." : Geo.State == "off" ? "Turn on Location (GPS) to explore." : Geo.State == "failed" ? "Can't get GPS here. Try outdoors." : "Finding your location... best outdoors";
                _cardTitle.text = "Waiting for GPS"; _cardInfo.text = "Head outside for the best signal. Wild FitBeasts will appear around you."; _cardBtn.interactable = false; _cardBtnText.text = "..."; return;
            }
            _map.SetPlayer(Geo.Lat, Geo.Lon, Geo.Accuracy);
            bool good = !Geo.Stale && Geo.Accuracy <= Overworld.MaxAccuracyForEncounter;
            _gpsDot.color = good ? Vitalis : Gold;
            _region.text = Overworld.RegionAt(Geo.Lat, Geo.Lon);
            _gps.text = (Geo.Stale ? "GPS signal lost..." : $"GPS {(Geo.Accuracy <= 15 ? "strong" : Geo.Accuracy <= 50 ? "good" : "weak")} (about {Geo.Accuracy:F0} m)") + $"   Walked {(P.Data.totalDistanceM + P.PendingMeters) / 1000f:F2} km";

            var p = _map.SelectedPoint; long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if (p == null)
            {
                var n = NearestAvailable(out float nd); int count = _map.Points.Count(x => !Overworld.OnCooldown(P.Data, x.Id, now) && Geo.DistanceTo(x) < 400);
                if (n != null && nd <= Overworld.EligibleRadius && !Geo.Stale) { _map.Select(n); return; }   // walked right up to one: lock on, arrival follows
                ShowPreview(n);
                _cardTitle.text = count > 0 ? $"{count} FitBeasts nearby" : "Searching for FitBeasts...";
                _cardInfo.text = n != null ? $"Closest: {n.Creature.DisplayName}, {nd:F0} m {GeoTracker.Direction(Geo.Lat, Geo.Lon, n.Lat, n.Lon)}.\nTap a creature on the map, or:" : "Keep walking to find more.";
                SetBar(n == null ? 0 : 1f - Mathf.Clamp01((nd - Overworld.EligibleRadius) / 300f)); _cardBtn.interactable = n != null; _cardBtnText.text = "GUIDE ME TO IT";
                return;
            }
            ShowPreview(p);
            float d = Geo.DistanceTo(p); string why = Geo.Stale ? "Waiting for GPS" : Overworld.Eligibility(P.Data, p, Geo.Lat, Geo.Lon, Geo.Accuracy, now);
            _cardTitle.text = $"Wild {p.Creature.DisplayName}";
            _cardInfo.text = why == null ? "It's right here! Stop walking, find a clear spot..." : Overworld.OnCooldown(P.Data, p.Id, now) ? "Resting. Come back in a while." : $"{p.Creature.Element} - {ContentDb.Pretty(p.Creature.Exercise)} challenge\nWalk {Mathf.Max(0, d - Overworld.EligibleRadius):F0} m {GeoTracker.Direction(Geo.Lat, Geo.Lon, p.Lat, p.Lon)} along the gold line.";
            SetBar(1f - Mathf.Clamp01((d - Overworld.EligibleRadius) / 300f));
            _cardBtn.interactable = why == null || why.StartsWith("Walk"); _cardBtnText.text = why == null ? "CHALLENGE IT!" : "RESET VIEW";
            bool snoozed = S.SnoozedPoints.TryGetValue(p.Id, out float until) && Time.realtimeSinceStartup < until;
            if (why == null && !snoozed) { _arrivalHold += Time.unscaledDeltaTime; if (_arrivalHold > 1.2f) StartCoroutine(Arrive(p)); } else _arrivalHold = 0;
            // auto-select a creature the player walks right up to
            if (why != null) { var n = NearestAvailable(out float nd); if (n != null && n != p && nd <= Overworld.EligibleRadius * 0.7f) _map.Select(n); }
        }

        private void SetBar(float v) { _barFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp(v, 0.02f, 1f), 1); _barFill.color = Color.Lerp(Ember, Vitalis, v); }

        private void ShowPreview(DiscoveryPoint p)
        {
            string key = p?.Creature.Id; if (key == _previewFor) return; _previewFor = key;
            foreach (Transform c in _previewHolder) Destroy(c.gameObject);
            if (p == null) { var o = Orb(_previewHolder, new Color(1, 1, 1, .08f), "?", Dim, 200); Stretch(o.rectTransform); return; }
            var raw = ModelPreview.Create(_previewHolder, p.Creature, 1, 320, new Color(0.03f, 0.1f, 0.14f)); Stretch(raw.rectTransform);
        }

        /// <summary>Arrival: the map collapses into the top-right corner and the AR camera takes over.</summary>
        private IEnumerator Arrive(DiscoveryPoint p)
        {
            if (_leaving) yield break; _leaving = true; Feedback.Success();
            var flash = Label(_canvas.transform, $"A wild {p.Creature.DisplayName} is here!", 64, Gold, TextAnchor.MiddleCenter, true); var fr = flash.rectTransform; fr.anchorMin = new Vector2(0, .45f); fr.anchorMax = new Vector2(1, .6f); fr.offsetMin = fr.offsetMax = Vector2.zero;
            var cam = _map.Cam; var full = cam.rect;
            var bg = new GameObject("ArrivalBackdrop").AddComponent<Camera>();   // clears the screen outside the shrinking map viewport
            bg.depth = cam.depth - 1; bg.clearFlags = CameraClearFlags.SolidColor; bg.backgroundColor = new Color(0.02f, 0.06f, 0.09f); bg.cullingMask = 0;
            for (float t = 0; t < 1f; t += Time.unscaledDeltaTime / 0.9f)
            {
                float e = 1f - Mathf.Pow(1f - t, 3f); cam.rect = new Rect(Mathf.Lerp(0, 0.68f, e), Mathf.Lerp(0, 0.7f, e), Mathf.Lerp(1, 0.29f, e), Mathf.Lerp(1, 0.16f, e));
                _card.anchoredPosition = new Vector2(0, -600f * e); yield return null;
            }
            S.PendingCreature = p.Creature; S.PendingPointId = p.Id; S.PendingPoint = p; P.FlushDistance(); S.Go(SceneIds.AREncounter);
        }

        private void OnDestroy() { if (kind != ScreenKind.WorldMap) return; P.FlushDistance(); if (Geo != null) Geo.NewRegion -= OnNewRegion; }
    }
}
