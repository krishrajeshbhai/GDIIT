#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>Editor-only frame recorder for the sample video: fixed 30 fps game time (Time.captureFramerate), one JPG per frame at 720x1440.</summary>
public sealed class Recorder : MonoBehaviour
{
    public static Recorder I; public static int Frame; public static bool Active => I != null;
    public static float Seconds => Frame / 30f;
    string _dir; RenderTexture _rt; Texture2D _out;

    public static void Begin(string clip)
    {
        if (I) return; var go = new GameObject("Recorder"); DontDestroyOnLoad(go); var r = go.AddComponent<Recorder>();
        r._dir = Path.Combine("Automation", "frames", clip); Directory.CreateDirectory(r._dir);
        foreach (var f in Directory.GetFiles(r._dir)) File.Delete(f);
        Frame = 0; Time.captureFramerate = 30; I = r;
        r._rt = new RenderTexture(720, 1440, 0, RenderTextureFormat.ARGB32); r._out = new Texture2D(720, 1440, TextureFormat.RGB24, false);
        r.StartCoroutine(r.Loop());
    }

    IEnumerator Loop()
    {
        while (true)
        {
            yield return new WaitForEndOfFrame();
            try
            {
                var full = RenderTexture.GetTemporary(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
                ScreenCapture.CaptureScreenshotIntoRenderTexture(full); Graphics.Blit(full, _rt, new Vector2(1, -1), new Vector2(0, 1)); RenderTexture.ReleaseTemporary(full);
                RenderTexture.active = _rt; _out.ReadPixels(new Rect(0, 0, 720, 1440), 0, 0); RenderTexture.active = null;
            }
            catch (System.Exception e) { Debug.LogError("[Rec] " + e.Message); }
            File.WriteAllBytes(Path.Combine(_dir, $"f{Frame:D5}.jpg"), _out.EncodeToJPG(88)); Frame++;
        }
    }

    public static void End()
    {
        if (!I) return; Time.captureFramerate = 0; File.WriteAllText(Path.Combine(I._dir, "DONE.txt"), Frame.ToString());
        I.StopAllCoroutines(); Destroy(I.gameObject); I = null;
    }
}
#endif
