using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;

// World of Zoth - Quest readiness pass, driven entirely from the Unity CLI:
//
//   <Editor/Unity> -batchmode -nographics -quit \
//       -projectPath ./ \
//       -executeMethod ZothRigFix.Apply -logFile -
//
// The level scene (GetStarted_Scene) is the finished "collect the stars" tutorial
// geometry, but the learner's player rig was never added to it - it has exactly zero
// Camera and zero AudioListener components. A scene with no camera renders nothing,
// so the last frame Unity ever draws is the splash screen. This command repairs the
// scene in place by adding the standard OpenXR rig (XR Origin -> Camera Offset ->
// Main Camera + head tracking) at the level's spawn point, and verifies afterwards.
public static class ZothRigFix
{
    const string ScenePath = "Assets/Scenes/GetStarted_Scene.unity";
    const string SpawnName = "SpawnPoint_1";

    // Package types resolved by name so this compiles no matter how the assemblies load.
    static readonly Type XrOriginType = FindType("Unity.XR.CoreUtils.XROrigin");
    static readonly Type LegacyDriver = FindType("UnityEngine.SpatialTracking.TrackedPoseDriver");
    static readonly Type InputDriver = FindType("UnityEngine.InputSystem.XR.TrackedPoseDriver");
    static readonly Type UrpCameraData = FindType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData");

    public static void Apply()
    {
        ReportSettings();
        TryDisableSplash();
        RepairScene(ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[ZothRigFix] DONE ok");
    }

    static void ReportSettings()
    {
        string splash;
        try { splash = PlayerSettings.SplashScreen.show.ToString(); }
        catch (Exception e) { splash = "locked(" + e.GetType().Name + ")"; }

        Debug.Log(string.Format(
            "[ZothRigFix] settings target={0} backend={1} arch={2} minSdk={3} targetSdk={4} " +
            "colorSpace={5} product={6}/{7} bundle={8} version={9} splash={10}",
            EditorUserBuildSettings.activeBuildTarget,
            PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android),
            PlayerSettings.Android.targetArchitectures,
            PlayerSettings.Android.minSdkVersion,
            PlayerSettings.Android.targetSdkVersion,
            PlayerSettings.colorSpace,
            PlayerSettings.companyName, PlayerSettings.productName,
            PlayerSettings.applicationIdentifier, PlayerSettings.bundleVersion,
            splash));
    }

    static void TryDisableSplash()
    {
        // Unity Personal refuses to hide the splash; that is fine, it only flashes briefly
        // once the scene actually renders. Log which licence rule we won.
        try
        {
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            Debug.Log("[ZothRigFix] splash: disabled (show=" + PlayerSettings.SplashScreen.show + ")");
        }
        catch (Exception e)
        {
            Debug.LogWarning("[ZothRigFix] splash: license locks it on (" + e.Message + ")");
        }
    }

    static void RepairScene(string path)
    {
        var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        var before = UnityEngine.Object.FindObjectsByType<Camera>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        Debug.Log("[ZothRigFix] scene=" + scene.name + " roots=" + scene.rootCount +
                  " cameras_before=" + before.Length);

        if (before.Length > 0)
        {
            Debug.Log("[ZothRigFix] a camera already exists - scene left untouched");
            return;
        }

        var root = GameObject.Find("XR Origin");
        if (root == null)
        {
            root = new GameObject("XR Origin");
            Debug.Log("[ZothRigFix] rig: created 'XR Origin'");
        }
        else
        {
            Debug.Log("[ZothRigFix] rig: reusing existing 'XR Origin'");
        }

        // Stand the player on the level's spawn point, floor at y = 0, facing the middle.
        var spawn = GameObject.Find(SpawnName);
        if (spawn != null)
        {
            var p = spawn.transform.position;
            root.transform.position = new Vector3(p.x, 0f, p.z);
            var flat = new Vector3(p.x, 0f, p.z);
            if (flat.sqrMagnitude > 0.01f)
                root.transform.rotation = Quaternion.LookRotation(-flat.normalized, Vector3.up);
            Debug.Log("[ZothRigFix] rig: origin at " + root.transform.position + " facing level centre");
        }
        else
        {
            root.transform.position = Vector3.zero;
            Debug.Log("[ZothRigFix] rig: '" + SpawnName + "' not found - origin at world zero");
        }

        var origin = XrOriginType != null ? root.GetComponent(XrOriginType) : null;
        if (origin == null && XrOriginType != null)
        {
            origin = root.AddComponent(XrOriginType);
            Debug.Log("[ZothRigFix] rig: +" + XrOriginType.FullName);
        }

        var offset = Child(root.transform, "Camera Offset");
        if (offset == null)
        {
            offset = new GameObject("Camera Offset");
            offset.transform.SetParent(root.transform, false);
            Debug.Log("[ZothRigFix] rig: +Camera Offset");
        }
        offset.transform.localPosition = Vector3.zero;
        offset.transform.localRotation = Quaternion.identity;

        var camGo = Child(offset.transform, "Main Camera");
        if (camGo == null)
        {
            camGo = new GameObject("Main Camera");
            camGo.transform.SetParent(offset.transform, false);
            Debug.Log("[ZothRigFix] rig: +Main Camera");
        }
        camGo.transform.localPosition = new Vector3(0f, 1.1176f, 0f); // default eye height
        camGo.transform.localRotation = Quaternion.identity;
        try { camGo.tag = "MainCamera"; }
        catch (Exception e) { Debug.LogWarning("[ZothRigFix] rig: tag MainCamera failed: " + e.Message); }

        var cam = camGo.GetComponent<Camera>();
        if (cam == null) cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 1000f;
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.stereoTargetEye = StereoTargetEyeMask.Both;

        if (camGo.GetComponent<AudioListener>() == null) camGo.AddComponent<AudioListener>();
        if (UrpCameraData != null && camGo.GetComponent(UrpCameraData) == null)
        {
            camGo.AddComponent(UrpCameraData);
            Debug.Log("[ZothRigFix] rig: +UniversalAdditionalCameraData (URP)");
        }

        var driver = LegacyDriver != null ? LegacyDriver : InputDriver;
        if (driver != null && camGo.GetComponent(driver) == null) camGo.AddComponent(driver);
        Debug.Log("[ZothRigFix] rig: head tracking = " +
                  (driver != null ? driver.FullName : "NONE FOUND (camera will not follow the HMD)"));

        if (origin != null)
        {
            var so = new SerializedObject(origin);
            SetRef(so, "m_Camera", cam);
            SetRef(so, "m_CameraFloorOffsetObject", offset);
            SetRef(so, "m_OriginBaseGameObject", root);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, path);
        var after = UnityEngine.Object.FindObjectsByType<Camera>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        Debug.Log("[ZothRigFix] rig: saved=" + saved + " cameras_after=" + after.Length);
        if (after.Length == 0) throw new Exception("repair failed: scene still has no camera");
    }

    static GameObject Child(Transform parent, string name)
    {
        var t = parent.Find(name);
        return t != null ? t.gameObject : null;
    }

    static void SetRef(SerializedObject so, string prop, UnityEngine.Object value)
    {
        var p = so.FindProperty(prop);
        if (p == null)
        {
            Debug.LogWarning("[ZothRigFix] XROrigin has no serialized field '" + prop + "'");
            return;
        }
        p.objectReferenceValue = value;
        Debug.Log("[ZothRigFix] XROrigin." + prop + " = " + (value != null ? value.name : "null"));
    }

    static Type FindType(string fullName)
    {
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = asm.GetType(fullName, false);
            if (t != null) return t;
        }
        return null;
    }
}
