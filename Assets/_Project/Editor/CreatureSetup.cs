#if UNITY_EDITOR
using FitBeasts.Core;
using FitBeasts.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Linq;
using UnityEngine;
using FitBeasts.Encounters;

/// <summary>Wires the imported creature models (Assets/Creatures) into the AR encounter scene, one per species.</summary>
public static class CreatureSetup
{
    // Order must match ContentDb.All: Pyro, Aquor, Leafling, Voltix, Terron.
    public static readonly string[] ModelPaths =
    {
        "Assets/Creatures/mutant-monster-low-poly/source/Monster.fbx",                                  // Pyro (red, fire)
        "Assets/Creatures/cute-monster/source/cute_monster.fbx",                                         // Aquor (teal, water)
        "Assets/Creatures/Leafy.fbx",                                                                    // Leafling (nature)
        "Assets/Creatures/low-poly-monster/source/player.fbx",                                           // Voltix (purple, electric)
        "Assets/Creatures/stylysed-lowpoly-animal/source/olen hz/Animal1.fbx",                           // Terron (horned deer, earth)
    };
    /// <summary>Per-model correction so each stands upright facing +Z.</summary>
    public static readonly Vector3[] ModelEuler = { Vector3.zero, Vector3.zero, Vector3.zero, Vector3.zero, new Vector3(-90, 0, 0) };
    /// <summary>The fox ships without textures; these are its glTF base colours (converted to sRGB).</summary>
    static readonly System.Collections.Generic.Dictionary<string, Color> FoxColors = new System.Collections.Generic.Dictionary<string, Color>
    { { "head", new Color(0.74f, 0.32f, 0.07f) }, { "Material.004", new Color(0.64f, 0.27f, 0.12f) }, { "mouth", new Color(0.95f, 0.95f, 0.95f) }, { "Material.003", new Color(0.19f, 0.19f, 0.19f) } };

    [MenuItem("FitBeasts/Milestone 5/Assign Creature Models to AR Scene")]
    public static void Assign()
    {
        // Keep APK size and GPU memory sane: creature textures are mobile-sized.
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Creatures" }))
        {
            var ti = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
            if (ti != null && ti.maxTextureSize > 1024) { ti.maxTextureSize = 1024; ti.SaveAndReimport(); }
        }

        var scenePath = "Assets/_Project/Scenes/" + SceneIds.AREncounter + ".unity";
        var scene = EditorSceneManager.OpenScene(scenePath);
        var proto = Object.FindObjectOfType<ARFitnessPrototype>();
        if (proto == null) { Debug.LogError("[FitBeasts] ARFitnessPrototype not found in " + scenePath); return; }
        var models = new GameObject[ModelPaths.Length]; int found = 0;
        for (int i = 0; i < ModelPaths.Length; i++)
        {
            models[i] = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPaths[i]);
            if (models[i] == null) Debug.LogWarning("[FitBeasts] model missing: " + ModelPaths[i]); else found++;
        }
        proto.creatureModels = models; proto.creatureRotations = ModelEuler;
        // Same models for every menu scene (3D previews), via Resources.
        System.IO.Directory.CreateDirectory("Assets/_Project/Resources");
        var set = AssetDatabase.LoadAssetAtPath<CreatureModelSet>("Assets/_Project/Resources/CreatureModels.asset");
        if (set == null) { set = ScriptableObject.CreateInstance<CreatureModelSet>(); AssetDatabase.CreateAsset(set, "Assets/_Project/Resources/CreatureModels.asset"); }
        set.models = models; set.rotations = ModelEuler; EditorUtility.SetDirty(set); AssetDatabase.SaveAssets();
        EditorUtility.SetDirty(proto); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
        Debug.Log($"[FitBeasts] Assigned {found}/{ModelPaths.Length} creature models to {scenePath}");
    }

    /// <summary>Gives every creature model a working URP material: reuses a URP .mat shipped with the model,
    /// otherwise builds a URP Lit material from the best texture in the model's folder, and remaps the FBX to it.</summary>
    [MenuItem("FitBeasts/Milestone 5/Fix Creature Materials (URP)")]
    public static void FixMaterials()
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        System.IO.Directory.CreateDirectory("Assets/_Project/Materials/Creatures");
        foreach (var path in ModelPaths)
        {
            var imp = AssetImporter.GetAtPath(path) as ModelImporter; var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (imp == null || go == null) { Debug.LogWarning("[FitBeasts] skip " + path); continue; }
            string root = path.Substring(0, path.IndexOf('/', "Assets/Creatures/".Length) > 0 ? path.IndexOf('/', "Assets/Creatures/".Length) : path.LastIndexOf('/'));
            bool loose = root == "Assets/Creatures";   // a bare model file: only trust its own embedded textures
            var shipped = loose ? null : AssetDatabase.FindAssets("t:Material", new[] { root }).Select(g => AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g)))
                .FirstOrDefault(m => m != null && m.shader != null && m.shader.name.StartsWith("Universal Render Pipeline") && !AssetDatabase.GetAssetPath(m).EndsWith(".fbx"));
            var map = imp.GetExternalObjectMap();
            var mats = go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToList();
            foreach (var m in mats)
            {
                var key = map.FirstOrDefault(kv => kv.Value == m).Key; string srcName = key.name ?? m.name;
                Material target = shipped;
                if (target == null)
                {
                    Texture tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null; if (tex == null && m.HasProperty("_MainTex")) tex = m.GetTexture("_MainTex");
                    if (tex == null && !loose) tex = FindTexture(root, m.name);
                    string mp = $"Assets/_Project/Materials/Creatures/{System.IO.Path.GetFileNameWithoutExtension(path).Replace("%", "")}_{Safe(srcName)}.mat";
                    target = AssetDatabase.LoadAssetAtPath<Material>(mp);
                    if (target == null) { target = new Material(lit); AssetDatabase.CreateAsset(target, mp); }
                    Color baseCol = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : m.HasProperty("_Color") ? m.color : Color.white;
                    if (path.Contains("CATT") && FoxColors.TryGetValue(srcName, out var fc)) baseCol = fc;
                    target.shader = lit; target.SetTexture("_BaseMap", tex); target.SetColor("_BaseColor", tex ? Color.white : baseCol);
                    target.SetFloat("_Smoothness", 0.35f); EditorUtility.SetDirty(target);
                }
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), srcName), target);
                Debug.Log($"[FitBeasts] {System.IO.Path.GetFileName(path)}: '{srcName}' ({m.shader?.name}) -> {target.name} tex={(target.GetTexture("_BaseMap") ? target.GetTexture("_BaseMap").name : "none")}");
            }
            imp.SaveAndReimport();
        }
        AssetDatabase.SaveAssets();
    }

    static string Safe(string s) => new string(s.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());

    static Texture FindTexture(string folder, string matName)
    {
        var texs = AssetDatabase.FindAssets("t:Texture2D", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => { var n = System.IO.Path.GetFileNameWithoutExtension(p).ToLowerInvariant(); return !(n.Contains("normal") || n.Contains("rough") || n.Contains("metal") || n.Contains("_ao") || n.Contains("emit") || n.Contains("height")); }).ToList();
        string mn = matName.ToLowerInvariant();
        string best = texs.FirstOrDefault(p => mn.Length > 2 && System.IO.Path.GetFileNameWithoutExtension(p).ToLowerInvariant().Contains(mn.Split(' ', '_', '.')[0]))
            ?? texs.FirstOrDefault(p => { var n = p.ToLowerInvariant(); return n.Contains("body") || n.Contains("base") || n.Contains("albedo") || n.Contains("diffuse") || n.Contains("color"); })
            ?? texs.FirstOrDefault();
        return best != null ? AssetDatabase.LoadAssetAtPath<Texture>(best) : null;
    }

    [MenuItem("FitBeasts/QA (Editor only)/Creature Lineup Scene")]
    public static void Lineup()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        for (int i = 0; i < ModelPaths.Length; i++)
        {
            var root = new GameObject("Spot_" + i).transform; root.position = new Vector3((i - 2) * 0.7f, 0, 0); root.rotation = Quaternion.Euler(0, 180, 0);
            var pivot = new GameObject("Pivot").transform; pivot.SetParent(root, false);
            var m = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPaths[i]); if (m == null) continue;
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(m); inst.transform.SetParent(pivot, false);
            CreatureView.Normalize(inst.transform, pivot, Quaternion.Euler(ModelEuler[i]));
        }
        var cam = Camera.main; cam.transform.position = new Vector3(0, 0.45f, -2.6f); cam.transform.rotation = Quaternion.Euler(6, 0, 0); cam.fieldOfView = 50; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.25f, 0.27f, 0.32f);
        EditorSceneManager.SaveScene(scene, "Assets/_Project/Scenes/QA_CreatureLineup.unity");
    }

    [MenuItem("FitBeasts/QA (Editor only)/All Models Lineup")]
    public static void AllModels()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var paths = AssetDatabase.FindAssets("t:Model", new[] { "Assets/Creatures" }).Select(AssetDatabase.GUIDToAssetPath).Where(p => p.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)).OrderBy(p => p).ToList();
        for (int i = 0; i < paths.Count; i++)
        {
            var root = new GameObject(i + "_" + System.IO.Path.GetFileNameWithoutExtension(paths[i])).transform;
            root.position = new Vector3((i % 5 - 2) * 0.75f, i < 5 ? 0.65f : 0f, 0); root.rotation = Quaternion.Euler(0, 180, 0);
            var pivot = new GameObject("Pivot").transform; pivot.SetParent(root, false);
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(paths[i])); inst.transform.SetParent(pivot, false);
            CreatureView.Normalize(inst.transform, pivot); Debug.Log($"[FitBeasts][QA] {i}: {paths[i]}");
        }
        var cam = Camera.main; cam.transform.position = new Vector3(0, 0.55f, -3.2f); cam.transform.rotation = Quaternion.Euler(2, 0, 0); cam.fieldOfView = 45; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.25f, 0.27f, 0.32f);
    }
}
#endif
