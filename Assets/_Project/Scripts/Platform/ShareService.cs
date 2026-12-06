using System;
using System.IO;
using UnityEngine;

namespace FitBeasts.Platform
{
    /// <summary>Saves an export into the phone's Downloads/FitBeasts folder (MediaStore, no storage permission needed on
    /// Android 10+) and opens the Android share sheet. In the Editor it writes to persistentDataPath/exports.</summary>
    public static class ShareService
    {
        public static string Save(string fileName, string mime, byte[] bytes, bool openShareSheet, out string error)
        {
            error = null;
            try
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var resolver = activity.Call<AndroidJavaObject>("getContentResolver");
                using var values = new AndroidJavaObject("android.content.ContentValues");
                values.Call("put", "_display_name", fileName);
                values.Call("put", "mime_type", mime);
                values.Call("put", "relative_path", "Download/FitBeasts");
                using var downloads = new AndroidJavaClass("android.provider.MediaStore$Downloads");
                using var collection = downloads.GetStatic<AndroidJavaObject>("EXTERNAL_CONTENT_URI");
                using var uri = resolver.Call<AndroidJavaObject>("insert", collection, values);
                if (uri == null) { error = "Could not create the file in Downloads."; return null; }
                using (var os = resolver.Call<AndroidJavaObject>("openOutputStream", uri)) { os.Call("write", (sbyte[])(Array)bytes); os.Call("flush"); os.Call("close"); }
                if (openShareSheet)
                {
                    using var intent = new AndroidJavaObject("android.content.Intent", "android.intent.action.SEND");
                    intent.Call<AndroidJavaObject>("setType", mime);
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.STREAM", uri);
                    intent.Call<AndroidJavaObject>("addFlags", 1);   // FLAG_GRANT_READ_URI_PERMISSION
                    using var intentClass = new AndroidJavaClass("android.content.Intent");
                    using var chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, "Share " + fileName);
                    activity.Call("startActivity", chooser);
                }
                return "Downloads/FitBeasts/" + fileName;
#else
                string dir = Path.Combine(Application.persistentDataPath, "exports"); Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, fileName); File.WriteAllBytes(path, bytes); Debug.Log("[FitBeasts] export written: " + path);
                return path;
#endif
            }
            catch (Exception e) { error = e.Message; Debug.LogError("[FitBeasts] export failed: " + e); return null; }
        }
    }
}
