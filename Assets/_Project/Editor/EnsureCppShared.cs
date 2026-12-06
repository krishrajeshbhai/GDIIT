#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// libopencv_java4.so (inside the MediaPipe Android plugin) needs libc++_shared.so, which Unity does not package by itself.
/// Without it the native library fails to load at runtime. This copies it from Unity's own bundled Android NDK.
/// </summary>
[InitializeOnLoad]
public static class EnsureCppShared
{
    const string Dest = "Assets/Plugins/Android/libs/arm64-v8a/libc++_shared.so";
    static EnsureCppShared() { if (!File.Exists(Dest)) EditorApplication.delayCall += Copy; }

    [MenuItem("FitBeasts/Milestone 1/Install libc++_shared.so for MediaPipe")]
    public static void Copy()
    {
        string ndk = Path.Combine(EditorApplication.applicationContentsPath, "PlaybackEngines", "AndroidPlayer", "NDK");
        if (!Directory.Exists(ndk)) { Debug.LogError("[FitBeasts] Unity NDK not found at " + ndk); return; }
        foreach (var f in Directory.GetFiles(ndk, "libc++_shared.so", SearchOption.AllDirectories))
        {
            if (!f.Replace('\\', '/').Contains("aarch64")) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(Dest));
            File.Copy(f, Dest, true); AssetDatabase.ImportAsset(Dest);
            Debug.Log("[FitBeasts] Installed libc++_shared.so from " + f); return;
        }
        Debug.LogError("[FitBeasts] aarch64 libc++_shared.so not found under " + ndk);
    }
}
#endif
