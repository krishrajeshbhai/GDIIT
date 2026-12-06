#if UNITY_EDITOR
using FitBeasts.Prototype;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

public static class BuildPrototypeScene
{
    [MenuItem("FitBeasts/Milestone 1/Create AR Fitness Prototype Scene + Android Settings")]
    public static void Create()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var session = new GameObject("AR Session"); session.AddComponent<ARSession>();
        var origin = new GameObject("XR Origin"); var xr = origin.AddComponent<Unity.XR.CoreUtils.XROrigin>();
        var offset = new GameObject("Camera Offset"); offset.transform.SetParent(origin.transform, false);
        var camGo = new GameObject("AR Camera"); camGo.tag = "MainCamera"; camGo.transform.SetParent(offset.transform, false);
        var cam = camGo.AddComponent<Camera>(); cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.nearClipPlane = 0.1f; cam.farClipPlane = 30f;
        var camMgr = camGo.AddComponent<ARCameraManager>(); camGo.AddComponent<ARCameraBackground>();
        var tpd = camGo.AddComponent<UnityEngine.InputSystem.XR.TrackedPoseDriver>();
        tpd.positionInput = new UnityEngine.InputSystem.InputActionProperty(new UnityEngine.InputSystem.InputAction("Position", binding: "<HandheldARInputDevice>/devicePosition", expectedControlType: "Vector3"));
        tpd.rotationInput = new UnityEngine.InputSystem.InputActionProperty(new UnityEngine.InputSystem.InputAction("Rotation", binding: "<HandheldARInputDevice>/deviceRotation", expectedControlType: "Quaternion"));
        tpd.trackingStateInput = new UnityEngine.InputSystem.InputActionProperty(new UnityEngine.InputSystem.InputAction("Tracking", binding: "<HandheldARInputDevice>/trackingState", expectedControlType: "Integer"));
        xr.Camera = cam; xr.CameraFloorOffsetObject = offset;
        var rc = origin.AddComponent<ARRaycastManager>(); var pm = origin.AddComponent<ARPlaneManager>();
        pm.requestedDetectionMode = UnityEngine.XR.ARSubsystems.PlaneDetectionMode.Horizontal;
        var am = origin.AddComponent<ARAnchorManager>();
        var plane = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/MobileARTemplateAssets/Prefabs/ARFeatheredPlane.prefab");
        if (plane) pm.planePrefab = plane;

        var light = new GameObject("Directional Light"); var l = light.AddComponent<Light>(); l.type = LightType.Directional; light.transform.rotation = Quaternion.Euler(50, -30, 0);

        var proto = new GameObject("ARFitnessPrototype").AddComponent<ARFitnessPrototype>();
        proto.cameraManager = camMgr; proto.raycastManager = rc; proto.anchorManager = am; proto.planeManager = pm;
        proto.poseModel = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/_Project/Models/pose_landmarker_lite.bytes");

        System.IO.Directory.CreateDirectory("Assets/_Project/Scenes");
        const string path = "Assets/_Project/Scenes/M1_ARFitnessPrototype.unity";
        EditorSceneManager.SaveScene(scene, path);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(path, true) };

        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel30;
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "com.fitbeasts.go");
        PlayerSettings.productName = "FitBeasts GO";
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3, UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
        AssetDatabase.SaveAssets();
        Debug.Log("[FitBeasts] Prototype scene created: " + path);
    }
}
#endif
