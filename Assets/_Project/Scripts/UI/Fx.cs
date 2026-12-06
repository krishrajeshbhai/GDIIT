using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace FitBeasts.UI
{
    /// <summary>Button squish on press, with a light haptic tick.</summary>
    public sealed class PressFx : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        float _target = 1f;
        public void OnPointerDown(PointerEventData e) { var b = GetComponent<Button>(); if (b && !b.interactable) return; _target = 0.94f; Feedback.Tap(); }
        public void OnPointerUp(PointerEventData e) => _target = 1f;
        public void OnPointerExit(PointerEventData e) => _target = 1f;
        void Update() { float s = Mathf.Lerp(transform.localScale.x, _target, Time.unscaledDeltaTime * 22f); transform.localScale = new Vector3(s, s, 1); }
    }

    /// <summary>Slow drifting Vitalis motes behind the UI. Disabled by the Reduced motion setting.</summary>
    public sealed class BgFx : MonoBehaviour
    {
        readonly List<(RectTransform r, Vector2 v, float phase)> _motes = new List<(RectTransform, Vector2, float)>();
        void Start()
        {
            var rt = (RectTransform)transform;
            for (int i = 0; i < 22; i++)
            {
                var img = UiKit.Img(transform, "Mote", new Color(0.18f, 0.9f, 0.77f, Random.Range(0.05f, 0.18f)), false); img.sprite = UiKit.Circle; img.raycastTarget = false;
                float s = Random.Range(10f, 34f); var r = img.rectTransform; r.anchorMin = r.anchorMax = Vector2.zero; r.sizeDelta = new Vector2(s, s);
                r.anchoredPosition = new Vector2(Random.Range(0f, 1080f), Random.Range(0f, 2200f));
                _motes.Add((r, new Vector2(Random.Range(-8f, 8f), Random.Range(10f, 34f)), Random.Range(0f, 6f)));
            }
        }
        void Update()
        {
            float h = ((RectTransform)transform).rect.height + 60f, w = ((RectTransform)transform).rect.width;
            foreach (var (r, v, ph) in _motes)
            {
                var p = r.anchoredPosition + v * Time.unscaledDeltaTime + new Vector2(Mathf.Sin(Time.unscaledTime * 0.7f + ph) * 0.3f, 0);
                if (p.y > h) p = new Vector2(Random.Range(0f, w), -40f); r.anchoredPosition = p;
            }
        }
    }

    /// <summary>Staggered fade/slide-in of a container's children when a screen opens.</summary>
    public sealed class EnterFx : MonoBehaviour
    {
        public static void Play(Transform container) { if (UiKit.ReducedMotion || !container) return; var fx = container.gameObject.AddComponent<EnterFx>(); fx.StartCoroutine(fx.Run()); }
        IEnumerator Run()
        {
            yield return null;
            var groups = new List<CanvasGroup>();
            foreach (Transform c in transform) { if (!c.TryGetComponent<CanvasGroup>(out var g)) g = c.gameObject.AddComponent<CanvasGroup>(); g.alpha = 0; groups.Add(g); }
            for (int i = 0; i < groups.Count; i++) StartCoroutine(In(groups[i], i * 0.045f));
        }
        static IEnumerator In(CanvasGroup g, float delay)
        {
            yield return new WaitForSecondsRealtime(delay);
            for (float t = 0; t < 1f && g; t += Time.unscaledDeltaTime / 0.28f) { g.alpha = t; g.transform.localScale = Vector3.one * (0.96f + 0.04f * t); yield return null; }
            if (g) { g.alpha = 1; g.transform.localScale = Vector3.one; }
        }
    }

    /// <summary>Small one-shot UI tweens.</summary>
    public static class Tween
    {
        public static IEnumerator Shake(RectTransform r, float amp = 18f, float dur = 0.3f)
        {
            if (UiKit.ReducedMotion || !r) yield break; var basePos = r.anchoredPosition;
            for (float t = 0; t < dur && r; t += Time.unscaledDeltaTime) { r.anchoredPosition = basePos + new Vector2(Mathf.Sin(t * 70f) * amp * (1 - t / dur), 0); yield return null; }
            if (r) r.anchoredPosition = basePos;
        }
        public static IEnumerator Pop(Transform tr, float to = 1.15f, float dur = 0.25f)
        {
            if (UiKit.ReducedMotion || !tr) yield break;
            for (float t = 0; t < 1f && tr; t += Time.unscaledDeltaTime / dur) { tr.localScale = Vector3.one * (1 + (to - 1) * Mathf.Sin(t * Mathf.PI)); yield return null; }
            if (tr) tr.localScale = Vector3.one;
        }
    }
}
