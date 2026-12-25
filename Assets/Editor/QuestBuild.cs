// Editor-only build script. Copied into Assets/Editor/ only when a headless build is about to run.
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class QuestBuild
{
    const string OutDir = "Build/Quest";
    const string ApkName = "WorldOfZoth.apk";

    // ---- XR: activate OpenXR + Meta Quest feature for the Android target ----
    static void ConfigureXr()
    {
        try
        {
            var perTarget = GetOrCreatePerTarget();
            if (!perTarget.HasSettingsForBuildTarget(BuildTargetGroup.Android))
                perTarget.CreateDefaultSettingsForBuildTarget(BuildTargetGroup.Android);
            if (!perTarget.HasManagerSettingsForBuildTarget(BuildTargetGroup.Android))
                perTarget.CreateDefaultManagerSettingsForBuildTarget(BuildTargetGroup.Android);
            var general = perTarget.SettingsForBuildTarget(BuildTargetGroup.Android);
            if (general == null)
            {
                UnityEngine.Debug.LogError("[QuestBuild] XR: could not get XRGeneralSettings for Android.");
                return;
            }
            var ok = UnityEditor.XR.Management.Metadata.XRPackageMetadataStore.AssignLoader(
                general.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", BuildTargetGroup.Android);

            general.InitManagerOnStart = true;
            EditorUtility.SetDirty(general);

            var xr = UnityEngine.XR.OpenXR.OpenXRSettings.GetSettingsForBuildTargetGroup(BuildTargetGroup.Android);
            if (xr == null)
            {
                UnityEngine.Debug.LogError("[QuestBuild] XR: no OpenXRSettings for Android.");
            }
            else
            {
                // OpenXR 1.19 exposes features through GetFeature<T>(); the `features` array is internal.
                xr.renderMode = UnityEngine.XR.OpenXR.OpenXRSettings.RenderMode.SinglePassInstanced;
                Enable<UnityEngine.XR.OpenXR.Features.FoveatedRenderingFeature>(xr, "Foveated Rendering");
                Enable<UnityEngine.XR.OpenXR.Features.MetaQuestSupport.MetaQuestFeature>(xr, "Meta Quest Support");
                Enable<UnityEngine.XR.OpenXR.Features.Interactions.MetaQuestTouchPlusControllerProfile>(xr, "Quest 3 - Touch Plus");
                Enable<UnityEngine.XR.OpenXR.Features.Interactions.OculusTouchControllerProfile>(xr, "Quest 1/2 - Oculus Touch");
                Enable<UnityEngine.XR.OpenXR.Features.Interactions.MetaQuestTouchProControllerProfile>(xr, "Quest Pro - Touch Pro");
                EditorUtility.SetDirty(xr);
            }
            AssetDatabase.SaveAssets();

            UnityEngine.Debug.Log(string.Format(
                "[QuestBuild] XR: loaderAssigned={0} manager={1} mqsEnabled={2}",
                ok, general.Manager != null ? general.Manager.name : "null",
                xr != null && xr.GetFeature<UnityEngine.XR.OpenXR.Features.MetaQuestSupport.MetaQuestFeature>() != null
                    ? xr.GetFeature<UnityEngine.XR.OpenXR.Features.MetaQuestSupport.MetaQuestFeature>().enabled.ToString()
                    : "missing"));
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogError("[QuestBuild] XR configuration threw: " + e);
        }
    }

    static void Enable<T>(UnityEngine.XR.OpenXR.OpenXRSettings xr, string label)
        where T : UnityEngine.XR.OpenXR.Features.OpenXRFeature
    {
        var f = xr.GetFeature<T>();
        if (f == null)
        {
            UnityEngine.Debug.LogWarning("[QuestBuild] XR: feature absent: " + label + " (" + typeof(T).Name + ")");
            return;
        }
        f.enabled = true;
        UnityEngine.Debug.Log("[QuestBuild] XR: " + label + " -> " + typeof(T).Name + " enabled=" + f.enabled);
    }

    static UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget GetOrCreatePerTarget()
    {
        UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget s;
        EditorBuildSettings.TryGetConfigObject(
            UnityEngine.XR.Management.XRGeneralSettings.settingsKey,
            out s);
        if (s != null) return s;

        s = UnityEngine.ScriptableObject.CreateInstance<UnityEditor.XR.Management.XRGeneralSettingsPerBuildTarget>();
        Directory.CreateDirectory("Assets/XR");
        AssetDatabase.CreateAsset(s, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
        EditorBuildSettings.AddConfigObject(
            UnityEngine.XR.Management.XRGeneralSettings.settingsKey, s, true);
        UnityEngine.Debug.Log("[QuestBuild] XR: created XRGeneralSettingsPerBuildTarget.asset");
        return s;
    }

    // ---- Android player settings a Quest build needs ----
    static void ConfigurePlayer()
    {
        PlayerSettings.companyName = "Neal Frazier Tech";
        PlayerSettings.productName = "World of Zoth";
        PlayerSettings.bundleVersion = "9.0.0";
        PlayerSettings.Android.bundleVersionCode = 900;
        PlayerSettings.SetApplicationIdentifier(BuildTargetGroup.Android, "tech.nullai.worldofzoth");
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;

        string ks = Environment.GetEnvironmentVariable("VR_KEYSTORE_PATH");
        string ksPass = Environment.GetEnvironmentVariable("VR_KEYSTORE_PASS");
        string aliasName = Environment.GetEnvironmentVariable("VR_KEYALIAS_NAME");
        string aliasPass = Environment.GetEnvironmentVariable("VR_KEYALIAS_PASS");
        if (!string.IsNullOrEmpty(ks) && File.Exists(ks) && !string.IsNullOrEmpty(ksPass))
        {
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = ks;
            PlayerSettings.Android.keystorePass = ksPass;
            PlayerSettings.Android.keyaliasName = string.IsNullOrEmpty(aliasName) ? "release" : aliasName;
            PlayerSettings.Android.keyaliasPass = string.IsNullOrEmpty(aliasPass) ? ksPass : aliasPass;
        }
        else
        {
            PlayerSettings.Android.useCustomKeystore = false;
        }

        var iconTex = AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>("Assets/Icons/app_icon.png");
        if (iconTex != null)
            PlayerSettings.SetIconsForTargetGroup(BuildTargetGroup.Unknown, new[] { iconTex });

        PlayerSettings.colorSpace = UnityEngine.ColorSpace.Linear;
        EditorUserBuildSettings.buildAppBundle = false;     // APK, not AAB

        UnityEngine.Debug.Log(string.Format(
            "[QuestBuild] Player: id={0} ver={1} ({2}) il2cpp={3} arch={4} minSdk={5} linear={6}",
            PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android),
            PlayerSettings.bundleVersion,
            PlayerSettings.Android.bundleVersionCode,
            PlayerSettings.GetScriptingBackend(BuildTargetGroup.Android),
            PlayerSettings.Android.targetArchitectures,
            PlayerSettings.Android.minSdkVersion,
            PlayerSettings.colorSpace));
    }

    // ---- Audio import settings: Vorbis q=0.72, DecompressOnLoad, Stereo for Resources/Audio/*.wav ----
    static void ConfigureAudio()
    {
        const string audioDir = "Assets/Resources/Audio";
        if (!Directory.Exists(audioDir))
        {
            UnityEngine.Debug.Log("[QuestBuild] Audio: directory absent (" + audioDir + ") — skipping");
            return;
        }

        string[] wavs = Directory.GetFiles(audioDir, "*.wav", SearchOption.TopDirectoryOnly);
        int configured = 0;
        for (int i = 0; i < wavs.Length; i++)
        {
            string assetPath = wavs[i].Replace('\\', '/');
            var ai = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (ai == null)
            {
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                ai = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            }
            if (ai == null)
            {
                UnityEngine.Debug.LogWarning("[QuestBuild] Audio: AudioImporter missing for " + assetPath);
                continue;
            }

            ai.forceToMono = false;
            var settings = ai.defaultSampleSettings;
            settings.loadType = UnityEngine.AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = UnityEngine.AudioCompressionFormat.Vorbis;
            settings.quality = 0.72f;
            ai.defaultSampleSettings = settings;
            ai.SetOverrideSampleSettings("Android", settings);
            ai.SaveAndReimport();
            configured++;
        }

        string[] oggs = Directory.GetFiles(audioDir, "*.ogg", SearchOption.TopDirectoryOnly);
        for (int i = 0; i < oggs.Length; i++)
        {
            string assetPath = oggs[i].Replace('\\', '/');
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            var ai = AssetImporter.GetAtPath(assetPath) as AudioImporter;
            if (ai == null) continue;
            ai.forceToMono = false;
            var ss = ai.defaultSampleSettings;
            ss.loadType = UnityEngine.AudioClipLoadType.Streaming;
            ss.compressionFormat = UnityEngine.AudioCompressionFormat.Vorbis;
            ss.quality = 0.78f;
            ai.defaultSampleSettings = ss;
            ai.SetOverrideSampleSettings("Android", ss);
            ai.SaveAndReimport();
            configured++;
        }
        if (Directory.Exists("Assets/Resources/UI"))
        {
            foreach (var p in Directory.GetFiles("Assets/Resources/UI", "*.png", SearchOption.TopDirectoryOnly))
            {
                string ap = p.Replace('\\', '/');
                AssetDatabase.ImportAsset(ap, ImportAssetOptions.ForceSynchronousImport);
                var ti = AssetImporter.GetAtPath(ap) as TextureImporter;
                if (ti == null) continue;
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.anisoLevel = 8;
                ti.maxTextureSize = 2048;
                ti.SaveAndReimport();
            }
        }
        if (Directory.Exists("Assets/Resources/Portraits"))
        {
            foreach (var p in Directory.GetFiles("Assets/Resources/Portraits", "*.png", SearchOption.TopDirectoryOnly))
            {
                string ap = p.Replace('\\', '/');
                AssetDatabase.ImportAsset(ap, ImportAssetOptions.ForceSynchronousImport);
                var ti = AssetImporter.GetAtPath(ap) as TextureImporter;
                if (ti == null) continue;
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = true;
                ti.alphaIsTransparency = true;
                ti.mipmapEnabled = false;
                ti.filterMode = UnityEngine.FilterMode.Bilinear;
                ti.anisoLevel = 8;
                ti.maxTextureSize = 512;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
        }
        UnityEngine.Debug.Log("[QuestBuild] Audio: configured " + configured + " audio asset(s)");
    }

    // ---- CC0 3D models & PBR ORM texture import settings ----
    static void ConfigureModelsAndTextures()
    {
        const string modelsDir = "Assets/Resources/Models";
        int objsConfigured = 0;
        int modelTexConfigured = 0;

        if (Directory.Exists(modelsDir))
        {
            string[] objs = Directory.GetFiles(modelsDir, "*.obj", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < objs.Length; i++)
            {
                string assetPath = objs[i].Replace('\\', '/');
                var mi = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                if (mi == null)
                {
                    AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                    mi = AssetImporter.GetAtPath(assetPath) as ModelImporter;
                }
                if (mi == null)
                {
                    UnityEngine.Debug.LogWarning("[QuestBuild] Models: ModelImporter missing for " + assetPath);
                    continue;
                }

                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.meshCompression = ModelImporterMeshCompression.Medium;
                mi.importBlendShapes = false;
                mi.importCameras = false;
                mi.importLights = false;
                mi.SaveAndReimport();
                objsConfigured++;
            }

            string[] modelImgs = Directory.GetFiles(modelsDir, "*.jpg", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < modelImgs.Length; i++)
            {
                string assetPath = modelImgs[i].Replace('\\', '/');
                var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti == null)
                {
                    AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                    ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                }
                if (ti == null) continue;

                string lower = assetPath.ToLowerInvariant();
                bool isLinear = lower.EndsWith("_orm.jpg") || lower.EndsWith("_normal.jpg") || lower.EndsWith("_nor.jpg");
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = !isLinear;
                ti.mipmapEnabled = true;
                ti.anisoLevel = 8;
                ti.filterMode = UnityEngine.FilterMode.Trilinear;
                ti.maxTextureSize = 1024;
                ti.textureCompression = isLinear ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
                modelTexConfigured++;
            }
        }

        const string texDir = "Assets/Resources/Textures";
        int pbrTexConfigured = 0;
        if (Directory.Exists(texDir))
        {
            string[] texImgs = Directory.GetFiles(texDir, "*.jpg", SearchOption.TopDirectoryOnly);
            for (int i = 0; i < texImgs.Length; i++)
            {
                string assetPath = texImgs[i].Replace('\\', '/');
                var ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (ti == null)
                {
                    AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                    ti = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                }
                if (ti == null) continue;

                string lower = assetPath.ToLowerInvariant();
                bool isLinear = lower.EndsWith("_orm.jpg") || lower.EndsWith("_normal.jpg") || lower.EndsWith("_nor.jpg");
                bool isSky    = lower.Contains("skybox");
                ti.textureType = TextureImporterType.Default;
                ti.sRGBTexture = !isLinear;
                ti.mipmapEnabled = !isSky;
                ti.anisoLevel = 16;
                ti.filterMode = isSky ? UnityEngine.FilterMode.Bilinear : UnityEngine.FilterMode.Trilinear;
                ti.wrapMode = UnityEngine.TextureWrapMode.Repeat;
                ti.maxTextureSize = isSky ? 2048 : 1024;
                ti.textureCompression = (isLinear || isSky) ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Compressed;
                ti.SaveAndReimport();
                pbrTexConfigured++;
            }
        }

        UnityEngine.Debug.Log(string.Format(
            "[QuestBuild] Models & PBR: {0} OBJ(s) (NoMat, Medium), {1} model JPG(s), {2} PBR texture JPG(s)",
            objsConfigured, modelTexConfigured, pbrTexConfigured));
    }

    // ---- Ensure custom stereo shaders are never stripped (NEVER add GUI/Text Shader!) ----
    static void ConfigureAlwaysIncludedShaders()
    {
        var objs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
        if (objs == null || objs.Length == 0)
        {
            UnityEngine.Debug.LogWarning("[QuestBuild] Shaders: GraphicsSettings.asset missing.");
            return;
        }

        var so = new SerializedObject(objs[0]);
        var arr = so.FindProperty("m_AlwaysIncludedShaders");
        if (arr == null)
        {
            UnityEngine.Debug.LogWarning("[QuestBuild] Shaders: m_AlwaysIncludedShaders property missing.");
            return;
        }

        string[] required =
        {
            "QuestSuite/StereoPBR",
            "QuestSuite/CrispUI",
            "QuestSuite/GodRay",
            "QuestSuite/Skybox360",
            "QuestSuite/Vignette",
            "QuestSuite/Water",
            "QuestSuite/HoloGlass",
            "QuestSuite/ShadowBlob",
            "Zoth/PropPBR",
            "Zoth/V4Particle",
            "Zoth/Solid",
            "Zoth/Lattice",
            "Zoth/Dot",
            "Zoth/Vignette",
            "Zoth/Agent",
            "TextMeshPro/Mobile/Distance Field"
        };

        int added = 0;
        for (int s = 0; s < required.Length; s++)
        {
            var sh = UnityEngine.Shader.Find(required[s]);
            if (sh == null)
            {
                UnityEngine.Debug.LogWarning("[QuestBuild] Shaders: shader not found: " + required[s]);
                continue;
            }
            bool exists = false;
            for (int i = 0; i < arr.arraySize; i++)
            {
                if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh)
                {
                    exists = true;
                    break;
                }
            }
            if (!exists)
            {
                arr.InsertArrayElementAtIndex(arr.arraySize);
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh;
                added++;
            }
        }

        if (added > 0)
        {
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
        }
        UnityEngine.Debug.Log("[QuestBuild] Shaders: ensured v5.0 stereo shaders in m_AlwaysIncludedShaders (added=" + added + ")");
    }

    static string[] Scenes()
    {
        var enabled = EditorBuildSettings.scenes.Where(x => x.enabled).Select(x => x.path).ToArray();
        if (enabled.Length > 0) return enabled;
        var found = AssetDatabase.FindAssets("t:Scene")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.StartsWith("Assets/"))
            .OrderBy(p => p)
            .ToArray();
        UnityEngine.Debug.Log("[QuestBuild] Scenes (auto): " + string.Join(", ", found));
        return found;
    }

    public static void BuildQuestApk()
    {
        Build(ApkName, BuildOptions.None, false);
    }

    // Development build: full engine logging + debuggable, so side-load diagnostics are readable.
    public static void BuildQuestApkDev()
    {
        Build("WorldOfZothDev.apk", BuildOptions.Development | BuildOptions.AllowDebugging, true);
    }

    static void Build(string apkName, BuildOptions buildOptions, bool development)
    {
        UnityEngine.Debug.Log("[QuestBuild] === start (" + apkName + ", dev=" + development + ") ===");

        EditorUserBuildSettings.development = development;
        EditorUserBuildSettings.allowDebugging = development;
        EditorUserBuildSettings.connectProfiler = false;

        var switched = EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
        UnityEngine.Debug.Log("[QuestBuild] SwitchActiveBuildTarget(Android) -> " + switched);

        ConfigurePlayer();
        ConfigureXr();
        ConfigureAudio();
        ConfigureModelsAndTextures();
        ConfigureAlwaysIncludedShaders();
        Zoth.ZothAgentArtImport.Run();

        var scenes = Scenes();
        if (scenes.Length == 0)
        {
            UnityEngine.Debug.LogError("[QuestBuild] no scenes found - aborting");
            EditorApplication.Exit(2);
            return;
        }
        UnityEngine.Debug.Log("[QuestBuild] scenes: " + string.Join(", ", scenes));

        Directory.CreateDirectory(OutDir);
        var opts = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(OutDir, apkName),
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = buildOptions,
        };

        var report = BuildPipeline.BuildPlayer(opts);
        var sum = report.summary;
        UnityEngine.Debug.Log(string.Format(
            "[QuestBuild] result={0} size={1} bytes errors={2} warnings={3} time={4}",
            sum.result, sum.totalSize, sum.totalErrors, sum.totalWarnings, sum.totalTime));
        UnityEngine.Debug.Log("[QuestBuild] === end ===");
        EditorApplication.Exit(sum.result == BuildResult.Succeeded ? 0 : 1);
    }
}
