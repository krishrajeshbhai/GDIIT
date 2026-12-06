#if UNITY_EDITOR
using FitBeasts.Core;
using FitBeasts.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using System.Collections.Generic;

public static class BuildScenes
{
    const string Dir = "Assets/_Project/Scenes/";

    [MenuItem("FitBeasts/Milestone 4/Create UI Scenes + Build Settings (M4-M8)")]
    public static void Create()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Dir + "M1_ARFitnessPrototype.unity") != null && AssetDatabase.LoadAssetAtPath<SceneAsset>(Dir + SceneIds.AREncounter + ".unity") == null)
            AssetDatabase.MoveAsset(Dir + "M1_ARFitnessPrototype.unity", Dir + SceneIds.AREncounter + ".unity");

        Make(SceneIds.Bootstrap, ScreenKind.Bootstrap); Make(SceneIds.MainMenu, ScreenKind.MainMenu); Make(SceneIds.Profile, ScreenKind.Profile);
        Make(SceneIds.Collection, ScreenKind.Collection); Make(SceneIds.WorldMap, ScreenKind.WorldMap); Make(SceneIds.Battle, ScreenKind.Battle); Make(SceneIds.Missions, ScreenKind.Missions); Make(SceneIds.Analytics, ScreenKind.Analytics); Make(SceneIds.Achievements, ScreenKind.Achievements); Make(SceneIds.Settings, ScreenKind.Settings);

        var list = new List<EditorBuildSettingsScene>();
        foreach (var id in SceneIds.All) { string p = Dir + id + ".unity"; if (System.IO.File.Exists(p)) list.Add(new EditorBuildSettingsScene(p, true)); }
        EditorBuildSettings.scenes = list.ToArray();
        EditorSceneManager.OpenScene(Dir + SceneIds.MainMenu + ".unity");
        Debug.Log("[FitBeasts] Created scenes and build settings: " + list.Count + " scenes");
    }

    static void Make(string id, ScreenKind kind)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)); cam.tag = "MainCamera";
        var c = cam.GetComponent<Camera>(); c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(0.04f, 0.06f, 0.17f);
        new GameObject("ScreenHost").AddComponent<ScreenHost>().kind = kind;
        EditorSceneManager.SaveScene(scene, Dir + id + ".unity");
    }
}
#endif
