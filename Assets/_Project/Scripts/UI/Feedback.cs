using System.Collections.Generic;
using FitBeasts.Core;
using UnityEngine;

namespace FitBeasts.UI
{
    /// <summary>Sound effects, ambient music and haptics. All audio is synthesised at runtime (no audio assets).
    /// Honors the Sound / Music / Haptics settings. Every audio cue also has an on-screen visual equivalent.</summary>
    public static class Feedback
    {
        static AudioSource _sfx, _music; static readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        static SettingsData Set => GameServices.Instance != null ? GameServices.Instance.Prog.Data.settings : null;
        const int Rate = 44100;

        static void Ensure()
        {
            if (_sfx) return;
            var go = new GameObject("Feedback"); Object.DontDestroyOnLoad(go);
            _sfx = go.AddComponent<AudioSource>(); _sfx.playOnAwake = false;
            _music = go.AddComponent<AudioSource>(); _music.loop = true; _music.volume = 0.11f; _music.playOnAwake = false;
        }

        static AudioClip Tone(string key, float[] freqs, float noteLen, float vol, bool sweep = false, bool noise = false)
        {
            if (_clips.TryGetValue(key, out var c)) return c;
            int n = (int)(Rate * noteLen * freqs.Length); var data = new float[n]; double ph = 0; var rnd = new System.Random(7);
            for (int i = 0; i < n; i++)
            {
                int k = Mathf.Min(freqs.Length - 1, (int)(i / (Rate * noteLen))); float local = (i % (int)(Rate * noteLen)) / (Rate * noteLen);
                float f = sweep ? Mathf.Lerp(freqs[0], freqs[freqs.Length - 1], i / (float)n) : freqs[k];
                ph += 2 * Mathf.PI * f / Rate; float env = Mathf.Min(1f, local * 30f) * Mathf.Pow(1f - local, 1.6f);
                float s = (float)(System.Math.Sin(ph) * 0.7 + System.Math.Sin(ph * 2) * 0.2); if (noise) s = s * 0.3f + (float)(rnd.NextDouble() * 2 - 1) * 0.7f;
                data[i] = s * env * vol;
            }
            c = AudioClip.Create(key, n, 1, Rate, false); c.SetData(data, 0); _clips[key] = c; return c;
        }

        static void Play(AudioClip c, float pitch = 1f) { var s = Set; if (s != null && !s.sound) return; Ensure(); _sfx.pitch = pitch; _sfx.PlayOneShot(c); }

        public static void Tap() { Play(Tone("tap", new[] { 1400f }, 0.03f, 0.18f)); Haptic(12, 60); }
        public static void Rep(int n) { Play(Tone("rep", new[] { 660f, 990f }, 0.06f, 0.45f), 1f + Mathf.Min(n, 12) * 0.03f); Haptic(35, 160); }
        public static void BadRep() { Play(Tone("bad", new[] { 300f, 220f }, 0.07f, 0.35f)); }
        public static void Success() { Play(Tone("win", new[] { 523f, 659f, 784f, 1047f }, 0.11f, 0.45f)); Haptic(120, 255); }
        public static void Fail() { Play(Tone("fail", new[] { 392f, 330f, 262f }, 0.14f, 0.35f)); Haptic(60, 120); }
        public static void Evolve() { Play(Tone("evolve", new[] { 300f, 1400f }, 0.6f, 0.4f, sweep: true)); Haptic(200, 200); }
        public static void Hit() { Play(Tone("hit", new[] { 140f }, 0.12f, 0.5f, noise: true)); Haptic(40, 200); }
        public static void Reward() { Play(Tone("coin", new[] { 988f, 1319f }, 0.07f, 0.35f)); }
        public static void Dialogue() { Play(Tone("blip", new[] { 880f }, 0.018f, 0.08f)); }

        public static void RefreshMusic()
        {
            var s = Set; Ensure();
            if (s != null && !s.music) { _music.Stop(); return; }
            if (_music.isPlaying) return;
            if (!_clips.TryGetValue("music", out var c))
            {
                // 16 s ambient loop: four soft chords (Am - F - C - G) with slow swells.
                int len = Rate * 16; var d = new float[len]; float[][] chords = { new[] { 220f, 261.6f, 329.6f }, new[] { 174.6f, 220f, 261.6f }, new[] { 261.6f, 329.6f, 392f }, new[] { 196f, 246.9f, 293.7f } };
                for (int i = 0; i < len; i++)
                {
                    int ci = i / (Rate * 4); float t = i / (float)Rate, local = (i % (Rate * 4)) / (Rate * 4f); float env = Mathf.Sin(local * Mathf.PI); float v = 0;
                    foreach (var f in chords[ci]) v += Mathf.Sin(2 * Mathf.PI * f * t) + 0.3f * Mathf.Sin(2 * Mathf.PI * f * 2.003f * t);
                    d[i] = v / 4f * env * 0.6f;
                }
                c = AudioClip.Create("music", len, 1, Rate, false); c.SetData(d, 0); _clips["music"] = c;
            }
            _music.clip = c; _music.Play();
        }

        public static void Haptic(long ms, int amplitude)
        {
            var s = Set; if (s != null && !s.haptics) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var act = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var vib = act.Call<AndroidJavaObject>("getSystemService", "vibrator");
                using var effect = new AndroidJavaClass("android.os.VibrationEffect").CallStatic<AndroidJavaObject>("createOneShot", ms, Mathf.Clamp(amplitude, 1, 255));
                vib.Call("vibrate", effect);
            }
            catch { if (ms >= 100) Handheld.Vibrate(); }   // Handheld.Vibrate also makes Unity declare the VIBRATE permission
#endif
        }
    }
}
