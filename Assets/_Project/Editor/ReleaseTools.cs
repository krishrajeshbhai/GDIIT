#if UNITY_EDITOR
using System.IO;
using FitBeasts.Encounters;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

/// <summary>Milestone 12: release configuration, generated store art, and signed AAB / release APK builds.</summary>
public static class ReleaseTools
{
    const string Art = "Assets/_Project/Branding";
    public const string Version = "1.0.0"; public const int VersionCode = 1;

    [MenuItem("FitBeasts/Release/1. Configure Release Player Settings")]
    public static void Configure()
    {
        PlayerSettings.companyName = "FitBeasts"; PlayerSettings.productName = "FitBeasts GO";
        PlayerSettings.bundleVersion = Version; PlayerSettings.Android.bundleVersionCode = VersionCode;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.fitbeasts.go");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel30;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;   // highest installed; re-check Play's current requirement before release
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.SplashScreen.backgroundColor = new Color(0.04f, 0.06f, 0.17f);
        PlayerSettings.Android.forceInternetPermission = true;   // OpenStreetMap tiles for the exploration map
        Debug.Log($"[FitBeasts] Release settings: v{Version} ({VersionCode}), IL2CPP arm64, min API 30, target = highest installed.");
    }

    [MenuItem("FitBeasts/Release/2. Generate App Icon + Feature Graphic")]
    public static void GenerateArt()
    {
        Directory.CreateDirectory(Art);
        var set = Resources.Load<CreatureModelSet>("CreatureModels");
        var icon = Render(set, new[] { 2 }, 1024, 1024, 0.62f);                // Leafling as the hero
        File.WriteAllBytes(Art + "/AppIcon_1024.png", icon.EncodeToPNG());
        var feature = Render(set, new[] { 0, 1, 2, 3, 4 }, 1024, 500, 2.95f);   // whole roster
        File.WriteAllBytes(Art + "/FeatureGraphic_1024x500.png", feature.EncodeToPNG());
        AssetDatabase.Refresh();
        var imp = (TextureImporter)AssetImporter.GetAtPath(Art + "/AppIcon_1024.png"); imp.textureType = TextureImporterType.Default; imp.SaveAndReimport();
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/AppIcon_1024.png");
        PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { tex });
        Debug.Log("[FitBeasts] Store art written to " + Art + " and set as the app icon. Add the title text to the feature graphic in any editor if desired.");
    }

    static Texture2D Render(CreatureModelSet set, int[] which, int w, int h, float frameWidth)
    {
        var root = new GameObject("ArtRig"); root.transform.position = new Vector3(0, -3000, 0); int layer = 31;
        var cam = new GameObject("ArtCam").AddComponent<Camera>(); cam.transform.SetParent(root.transform, false);
        var light = new GameObject("ArtLight").AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.3f; light.transform.rotation = Quaternion.Euler(35, -30, 0); light.cullingMask = 1 << layer;
        var rim = new GameObject("Rim").AddComponent<Light>(); rim.type = LightType.Directional; rim.intensity = 0.6f; rim.color = new Color(0.4f, 1f, 0.9f); rim.transform.rotation = Quaternion.Euler(20, 150, 0); rim.cullingMask = 1 << layer;
        for (int k = 0; k < which.Length; k++)
        {
            int i = which[k]; var spot = new GameObject("Spot").transform; spot.SetParent(root.transform, false);
            spot.localPosition = new Vector3((k - (which.Length - 1) / 2f) * 0.55f, 0, 0); spot.localRotation = Quaternion.Euler(0, 180 + (which.Length > 1 ? (k - 2) * 8 : 20), 0);
            var pivot = new GameObject("Pivot").transform; pivot.SetParent(spot, false);
            var m = set && set.Model(i) ? Object.Instantiate(set.Model(i), pivot) : GameObject.CreatePrimitive(PrimitiveType.Sphere);
            foreach (var t in m.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
            CreatureView.Normalize(m.transform, pivot, set ? set.Rotation(i) : Quaternion.identity);
        }
        cam.cullingMask = 1 << layer; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.1f, 0.07f, 0.3f); cam.fieldOfView = 30; cam.allowHDR = false;
        float dist = frameWidth / (2f * Mathf.Tan(15f * Mathf.Deg2Rad) * (w / (float)h));
        cam.transform.localPosition = new Vector3(0, 0.26f, -Mathf.Max(0.8f, dist)); cam.transform.LookAt(root.transform.position + Vector3.up * 0.22f);
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 }; cam.targetTexture = rt; cam.Render();
        var prev = RenderTexture.active; RenderTexture.active = rt; var tex = new Texture2D(w, h, TextureFormat.RGBA32, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        // Vignette + Vitalis glow behind the creatures
        for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
        {
            var c = tex.GetPixel(x, y); float dx = (x - w / 2f) / (w / 2f), dy = (y - h * 0.55f) / (h / 2f), r = Mathf.Sqrt(dx * dx + dy * dy);
            bool bg = Mathf.Abs(c.r - 0.1f) < 0.02f && Mathf.Abs(c.g - 0.07f) < 0.02f && Mathf.Abs(c.b - 0.3f) < 0.02f;
            if (bg) c = Color.Lerp(new Color(0.18f, 0.9f, 0.77f) * 0.55f + new Color(0.16f, 0.08f, 0.35f), new Color(0.03f, 0.04f, 0.14f), Mathf.Clamp01(r * 0.85f));
            c.a = 1; tex.SetPixel(x, y, c);
        }
        tex.Apply(); RenderTexture.active = prev; cam.targetTexture = null; rt.Release();
        Object.DestroyImmediate(root); Object.DestroyImmediate(light.gameObject); Object.DestroyImmediate(rim.gameObject);
        return tex;
    }

    [MenuItem("FitBeasts/Release/3. Build Test APK (release build + indoor test tools)")]
    public static void BuildApk() => Build(false);

    [MenuItem("FitBeasts/Release/4. Build Signed AAB (Google Play)")]
    public static void BuildAab() => Build(true);

    static void Build(bool aab)
    {
        if (aab && (!PlayerSettings.Android.useCustomKeystore || string.IsNullOrEmpty(PlayerSettings.Android.keystoreName) || !File.Exists(PlayerSettings.Android.keystoreName)))
        {
            EditorUtility.DisplayDialog("Upload key needed", "Create or select your upload keystore first:\nProject Settings > Player > Android > Publishing Settings > Keystore Manager.\n\nEnter the passwords there yourself (they are never stored in this project), keep the keystore backed up, then run this again.", "OK");
            return;
        }
        Configure();
        var nt = NamedBuildTarget.Android; string defines = PlayerSettings.GetScriptingDefineSymbols(nt);
        PlayerSettings.SetScriptingDefineSymbols(nt, aab ? defines.Replace("FITBEASTS_TEST", "") : (defines.Contains("FITBEASTS_TEST") ? defines : (defines + ";FITBEASTS_TEST").Trim(';')));
        EditorUserBuildSettings.buildAppBundle = aab; EditorUserBuildSettings.development = false;
        Directory.CreateDirectory("Builds");
        var scenes = System.Array.ConvertAll(EditorBuildSettings.scenes, s => s.path);
        string path = $"Builds/FitBeastsGO_v{Version}" + (aab ? ".aab" : "_test.apk");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = scenes, locationPathName = path, target = BuildTarget.Android, options = BuildOptions.None });
        EditorUserBuildSettings.buildAppBundle = false; PlayerSettings.SetScriptingDefineSymbols(nt, defines);
        Debug.Log($"[FitBeasts] {(aab ? "AAB" : "APK")} build {report.summary.result}: {path} ({report.summary.totalSize / 1048576f:F1} MB)");
    }
}
#endif
