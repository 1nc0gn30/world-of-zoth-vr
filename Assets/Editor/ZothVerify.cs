using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Zoth;

// Headless verification of the World of Zoth port: builds all three zones for real,
// checks the shaders will survive the player build (Always Included Shaders) and
// reports every count so a run can be trusted without wearing the headset.
public static class ZothVerify
{
    static int fails;

    static void Check(bool ok, string what)
    {
        if (ok) Debug.Log("[ZothVerify] OK   " + what);
        else { fails++; Debug.LogError("[ZothVerify] FAIL " + what); }
    }

    [MenuItem("Zoth/Verify World Build")]
    public static void Verify()
    {
        fails = 0;
        Debug.Log("[ZothVerify] ==== running ====");

        // ---- 1. shaders must be present AND always-included, or a player build strips them
        string[] shaderNames = { "Zoth/Lattice", "Zoth/Dot", "Zoth/Solid", "Zoth/Vignette" };
        var shaders = new List<Shader>();
        for (int i = 0; i < shaderNames.Length; i++)
        {
            var sh = Shader.Find(shaderNames[i]);
            Check(sh != null, "shader found: " + shaderNames[i]);
            if (sh != null) shaders.Add(sh);
            if (sh != null) EnsureAlwaysIncluded(sh);
        }
        Check(AlwaysIncluded(shaders), "all four Zoth shaders are in Always Included Shaders");

        // ---- 2. materials actually carry the shaders
        var lineMat = ZothMat.Lines("verify.lines", Color.white, 1f, 6f, 80f, 0.2f);
        var dotMat = ZothMat.Dots("verify.dots", 1f, 6f, 80f, 0.2f);
        var solidMat = ZothMat.Surfaces("verify.solid", ZothPal.GD, 8f, 98f);
        var vigMat = new Material(ZothMat.Vignette);
        Check(lineMat != null && lineMat.shader != null && lineMat.shader.name == "Zoth/Lattice", "lines material shader");
        Check(dotMat != null && dotMat.shader != null && dotMat.shader.name == "Zoth/Dot", "dots material shader");
        Check(solidMat != null && solidMat.shader != null && solidMat.shader.name == "Zoth/Solid", "solid material shader");
        Check(vigMat != null && vigMat.shader != null && vigMat.shader.name == "Zoth/Vignette", "vignette material shader");
        Object.DestroyImmediate(lineMat); Object.DestroyImmediate(dotMat);
        Object.DestroyImmediate(solidMat); Object.DestroyImmediate(vigMat);

        // ---- 3. the HUD font must resolve at runtime
        var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Check(font != null, "built-in font LegacyRuntime.ttf resolves");

        // ---- 4. build the actual world
        var zones = ZothZones.Build();
        Check(zones != null && zones.Count == 20, "twenty zones built (got " + (zones != null ? zones.Count : -1) + ")");

        for (int i = 0; i < zones.Count; i++)
        {
            var z = zones[i];
            int lineMeshes = 0, dotMeshes = 0, solidMeshes = 0, lineVerts = 0, dotCount = 0, solidQuads = 0;
            var mfs = z.root.GetComponentsInChildren<MeshFilter>(true);
            for (int m = 0; m < mfs.Length; m++)
            {
                var mesh = mfs[m].sharedMesh;
                if (mesh == null) continue;
                if (mfs[m].name == "lines") { lineMeshes++; lineVerts += mesh.vertexCount; }
                if (mfs[m].name == "dots") { dotMeshes++; dotCount += mesh.vertexCount / 4; }
                if (mfs[m].name == "solid") { solidMeshes++; solidQuads += (int)(mesh.GetIndexCount(0) / 3u); }
            }

            // splitters built with indexFormat UInt32 must not silently overflow 16 bit
            bool overflow = false;
            for (int m = 0; m < mfs.Length; m++)
                if (mfs[m].sharedMesh != null && mfs[m].sharedMesh.vertexCount > 65535 &&
                    mfs[m].sharedMesh.indexFormat != UnityEngine.Rendering.IndexFormat.UInt32)
                    overflow = true;

            Debug.Log(string.Format(
                "[ZothVerify] zone {0} '{1}': offset={2} bounds=({3:F0},{4:F0})-({5:F0},{6:F0}) spawn=({7:F1},{8:F1}) yaw={9:F0}\n" +
                "            lines={10} verts={11} dots={12} ({13} meshes) solid={14} tris ({15} meshes) colliders={16} portals={17} ambBase={18}Hz",
                z.id, z.name, z.offset, z.bounds.x, z.bounds.y, z.bounds.z, z.bounds.w,
                z.spawn.x, z.spawn.z, z.spawnYaw,
                lineMeshes, lineVerts, dotCount, dotMeshes, solidQuads, solidMeshes,
                z.col.Count, z.portals.Count, z.ambBase));

            Check(lineMeshes > 0 && lineVerts > 100, z.id + ": line lattice present (" + lineVerts + " verts)");
            Check(dotCount > 50, z.id + ": dots present (" + dotCount + ")");
            Check(!overflow, z.id + ": no >64k mesh without UInt32 indices");
            Check(z.col.Count > 0, z.id + ": collision shapes present (" + z.col.Count + ")");
            Check(Mathf.Abs(z.spawn.x) <= 60f && Mathf.Abs(z.spawn.z) <= 60f, z.id + ": spawn inside the zone");
            float h = z.h(z.spawn.x, z.spawn.z);
            Check(!float.IsNaN(h) && h > -50f && h < 50f, z.id + ": ground height finite (" + h.ToString("F2") + ")");

            // walking into a portal must land on a real zone
            for (int p = 0; p < z.portals.Count; p++)
            {
                var portal = z.portals[p];
                bool known = false;
                for (int q = 0; q < zones.Count; q++) if (zones[q].id == portal.target) known = true;
                Check(known || portal.locked || portal.play, z.id + ": portal " + p + " target '" + portal.target + "' exists, is locked, or is a play gate");
                Check(portal.label != null, z.id + ": portal " + p + " has a label");
            }
        }

        // ---- 4b. gate coverage: every district is reachable and the banks are wired exactly
        int playGates = 0, zoneGates = 0;
        var targeted = new HashSet<string>();
        for (int i = 0; i < zones.Count; i++)
            for (int p = 0; p < zones[i].portals.Count; p++)
            {
                var po = zones[i].portals[p];
                if (po.play) playGates++;
                else if (!string.IsNullOrEmpty(po.target)) { zoneGates++; targeted.Add(po.target); }
            }
        Check(playGates == 30, "30 play gates wired to deck ids (got " + playGates + ")");
        Check(zoneGates == 38, "38 zone gates wired across the 20 zones (got " + zoneGates + ")");
        Check(zones[0].portals.Count == 47, "hub carries 47 gates: 4 core + 13 explore + 30 play (got " + zones[0].portals.Count + ")");
        Check(zones[0].id == "hub", "zone 0 is the hub");

        string[] district = { "fiber", "clock", "streets", "foundry", "caves", "mirrors", "deep", "skyline",
                              "abyss", "citadel", "nullcore", "loom", "vault", "astral", "omega", "horizon", "rooftop" };
        for (int i = 0; i < district.Length; i++)
            Check(targeted.Contains(district[i]), "district reachable by gate: " + district[i]);

        // a play gate's target is a deck id, never a zone
        for (int i = 0; i < zones.Count; i++)
            for (int p = 0; p < zones[i].portals.Count; p++)
            {
                var po = zones[i].portals[p];
                if (!po.play) continue;
                bool isZone = false;
                for (int q = 0; q < zones.Count; q++) if (zones[q].id == po.target) isZone = true;
                Check(!isZone, "play gate '" + po.target + "' is a deck id, not a zone");
            }

        // ---- 5. collision sanity on the real zone
        var hub = zones[0];
        var p0 = new Vector3(hub.spawn.x, 0f, hub.spawn.z);
        ZothZones.Collide(hub, ref p0, 0.45f);
        Check(Mathf.Abs(p0.x) <= Mathf.Abs(hub.bounds.x) + 0.01f && Mathf.Abs(p0.z) <= Mathf.Abs(hub.bounds.y) + 0.01f,
            "collide() keeps the player inside the zone bounds (got " + p0.x.ToString("F1") + "," + p0.z.ToString("F1") + ")");

        var far = new Vector3(9999f, 0f, -9999f);
        ZothZones.Collide(hub, ref far, 0.45f);
        Check(far.x <= hub.bounds.z + 0.01f && far.z >= hub.bounds.y - 0.01f, "collide() clamps an out-of-bounds position back in");

        // ---- 6. the scene still needs a camera rig (open it first: batchmode starts with no scene)
        const string scenePath = "Assets/Scenes/GetStarted_Scene.unity";
        Check(System.IO.File.Exists(scenePath), "build scene present on disk: " + scenePath);

        bool inBuild = false;
        var buildScenes = UnityEditor.EditorBuildSettings.scenes;
        for (int i = 0; i < buildScenes.Length; i++) if (buildScenes[i].path == scenePath) inBuild = true;
        Check(inBuild, "scene is listed in EditorBuildSettings");

        var opened = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
            scenePath, UnityEditor.SceneManagement.OpenSceneMode.Single);
        Check(opened.IsValid(), "build scene opened");

        var cam = Object.FindAnyObjectByType<Camera>();
        Check(cam != null, "scene has a camera");
        var xr = GameObject.Find("XR Origin");
        Check(xr != null, "scene has an XR Origin rig");
        Check(cam != null && xr != null && cam.transform.IsChildOf(xr.transform), "camera lives inside the XR Origin rig");
        Check(cam != null && cam.stereoTargetEye == StereoTargetEyeMask.Both, "camera is set to render both eyes");

        // ---- 7. cleanup
        for (int i = 0; i < zones.Count; i++) if (zones[i].root != null) Object.DestroyImmediate(zones[i].root);

        Debug.Log("[ZothVerify] ==== " + (fails == 0 ? "PASS" : fails + " FAILURES") + " ====");
        if (Application.isBatchMode) EditorApplication.Exit(fails == 0 ? 0 : 1);
    }

    static SerializedObject Graphics()
    {
        var objs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        return (objs != null && objs.Length > 0) ? new SerializedObject(objs[0]) : null;
    }

    static void EnsureAlwaysIncluded(Shader sh)
    {
        var so = Graphics();
        if (so == null) { Debug.LogError("[ZothVerify] cannot open GraphicsSettings.asset"); fails++; return; }
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        if (arr == null) { Debug.LogError("[ZothVerify] m_AlwaysIncludedShaders not found"); fails++; return; }

        for (int i = 0; i < arr.arraySize; i++)
            if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) return;

        arr.InsertArrayElementAtIndex(arr.arraySize);
        arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
        so.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        Debug.Log("[ZothVerify] added '" + sh.name + "' to Always Included Shaders");
    }

    static bool AlwaysIncluded(List<Shader> shaders)
    {
        var so = Graphics();
        if (so == null) return false;
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        if (arr == null) return false;
        int found = 0;
        for (int i = 0; i < arr.arraySize; i++)
        {
            var v = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader;
            if (v == null) continue;
            for (int j = 0; j < shaders.Count; j++) if (shaders[j] == v) found++;
        }
        Debug.Log("[ZothVerify] Always Included Shaders list size=" + arr.arraySize + " zoth entries=" + found);
        return found == shaders.Count;
    }
}
