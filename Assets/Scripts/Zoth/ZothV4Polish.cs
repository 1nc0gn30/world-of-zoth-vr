using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace Zoth
{
    // =========================================================================
    // ZothV4Polish (v5.0.0 LIVING CYBER-METROPOLIS) — Additive Quest 3S VR Polish:
    //   1. Dynamic Stereo Comfort Vignette ("QuestSuite/Vignette") driven by
    //      player velocity & artificial yaw turn rate (OFF / LOW / MED, default LOW).
    //   2. Translucent HoloGlass ("QuestSuite/HoloGlass") Left-Menu Comfort &
    //      Controls Overlay ("WORLD OF ZOTH v5.0") with Vignette, Seated Height
    //      (+0.42m), Audio Output, Replay Intro, and full RPG Controls Reference.
    //   3. Photogrammetry Cyber-Cathedral Monuments (ph_gothic_statue, ph_marble_bust)
    //      with rotating QuestSuite/HoloGlass scan-rings, grounded QuestSuite/ShadowBlob
    //      contact shadows, and animated QuestSuite/Water Cyber-Hydro Reflecting Basins.
    //   4. 8 Interactive Destructible ph_barrel_red Energy Canisters + ph_ammo_box &
    //      ph_wooden_crate Relic Caches: punch, slash, or trigger-blast to detonate
    //      in a blazing GPU shockwave + sfx_explosion + haptic boom (18s HoloGlass reform).
    //   5. 16 Animated Cyber-Skyway Hover-Traffic Cruisers (cyan westbound, gold/magenta
    //      eastbound), 4 Sweeping Volumetric Skyline Searchlight Beams, and 4 Glowing
    //      Interactive Cyber Jump-Pads chaining directly into rooftop grapple & Parkour Flow.
    // =========================================================================
    [DefaultExecutionOrder(200)]
    public class ZothV4Polish : MonoBehaviour
    {
        public static ZothV4Polish I { get; private set; }

        // PlayerPrefs persistence keys
        const string PrefVignette = "ZothV4_ComfortVignette"; // 0=OFF, 1=LOW (default), 2=MED
        const string PrefSeated   = "ZothV4_SeatedMode";      // 0=STANDING, 1=SEATED (+0.42m)
        const string PrefAudio    = "ZothV4_AudioMode";       // 0=NORMAL, 1=BOOST (+45%), 2=MUTED

        const float SeatedHeightOffset = 0.42f;
        const float PanelWidth  = 2.12f;
        const float PanelHeight = 1.34f;

        public bool IsMenuOpen { get { return menuOpen; } }

        // Settings state
        int comfortMode = 1; // default LOW
        bool seatedMode = false;
        int audioMode = 0;   // 0=NORMAL, 1=BOOST, 2=MUTED

        // Core references
        Camera mainCam;
        Transform camOffset;
        Font uiFont;

        // Stereo Comfort Vignette ("QuestSuite/Vignette")
        Material vigMat;
        MeshRenderer vigRenderer;
        float vigCurrent;
        Vector3 prevRigPos;
        float prevRigYaw;
        bool hasPrevMotion;

        // 3D Spatial SFX clips (Assets/Resources/Audio/)
        AudioClip sfxOpen, sfxClose, sfxClick, sfxBonus, sfxLand;
        AudioClip sfxExplosion, sfxJump, sfxBlaster;

        // Shared particle material, reusable bursts & canister trigger-blast beam
        Material particleMat;
        Texture2D particleTex;
        ParticleSystem burstPs;
        ParticleSystem shockwavePs;
        LineRenderer blastBeam;
        float blastBeamT;

        // Left-Menu Sovereign RPG Console v8.0 (5 Tabs + Live 3D Hero Hologram + Large Crisp SDF)
        GameObject menuRoot;
        bool menuOpen;
        int activeTab; // 0=CHARACTER, 1=QUESTS&CREW, 2=FAST TRAVEL, 3=CONTROLS, 4=SETTINGS
        int selectedAction;
        int hoveredAction = -1;
        LineRenderer menuLaser;
        Transform menuCursor;
        TextMeshPro statusFooterT;

        // Tab containers & interactive hitboxes (all mapped cleanly to current active tab!)
        ZothUI.UiButton[] tabBtns;
        GameObject[] tabPages;

        class ConsoleAction
        {
            public int tab; // -1 = always active (top tabs / resume)
            public ZothUI.UiButton btn;
            public System.Action onClick;
        }
        readonly List<ConsoleAction> consoleActions = new List<ConsoleAction>();

        // Character Sheet live refs
        Transform heroHoloStage;
        GameObject heroHoloModel;
        int heroHoloBuiltStyle = -1;
        TextMeshPro charTitleT, charStatsT, charSkillPtsT, charGearT, charStyleDescT;
        ZothUI.UiBar charHpBar, charXpBar;
        ZothUI.UiButton[] armorStyleBtns;
        ZothUI.UiButton[] skillUpBtns;
        ZothUI.UiButton patchKitBtn;

        // Fast Travel 20-world paging refs
        int warpPage;
        ZothUI.UiButton warpPageBtn;
        ZothUI.UiButton[] warpBtns;
        static readonly string[,] AllWarps = new string[,]
        {
            // Page 1 (Worlds 1-10)
            { "hub",      "THE RELIT CITY  (HUB)" },
            { "forest",   "REST WOODS  (ACT I)" },
            { "relay",    "THE HOLLOW  (ACT II)" },
            { "fiber",    "FIBER TUNNELS  (ACT III)" },
            { "clock",    "SAND CLOCKTOWER" },
            { "foundry",  "DOOM-FIRE FOUNDRY" },
            { "mirrors",  "HALL OF MIRRORS  (ACT IV)" },
            { "skyline",  "MODE-7 SKYLINE  (ACT V)" },
            { "citadel",  "ZERO-KNOWLEDGE CITADEL" },
            { "rooftop",  "THE ROOFTOP  (06:12)" },
            // Page 2 (Worlds 11-20)
            { "streets",  "RAIN STREETS  (SECTOR 04)" },
            { "caves",    "CRYSTAL CAVERNS" },
            { "deep",     "THE DEEP RELAY" },
            { "abyss",    "ABYSSAL CORE" },
            { "nullcore", "NULL-CORE SANCTUM" },
            { "loom",     "SIGNAL LOOM" },
            { "vault",    "ARCHIVE VAULT" },
            { "astral",   "ASTRAL CONDUIT" },
            { "omega",    "OMEGA FURNACE" },
            { "horizon",  "HORIZON SPIRE" },
        };

        // Quests & Crew live refs
        TextMeshPro questTitleT, questStepT, questLogT;
        MeshRenderer[] crewPortMrs;
        Material[] crewPortMats;
        TextMeshPro[] crewNameTs;

        // Settings buttons
        ZothUI.UiButton setVigBtn, setHeightBtn, setAudioBtn, setTextBtn, setThemeBtn, setIntroBtn, setResetBtn, resumeBtn;
        bool resetConfirmArmed;

        // Input devices & edge-detection state
        InputDevice devL, devR;
        float devRefreshT;
        bool prevMenuBtn, prevTrig, prevBtnA, prevBtnB, prevStickStep;
        bool prevWorldTrigR, prevWorldTrigL;
        Vector3 prevHandLPos, prevHandRPos;
        bool hasPrevHands;
        bool desktopInputOk = true;

        // Hub CC0 Cyber-City Accents & v5.0 Living Metropolis Systems + v9.0 All-District Accents
        GameObject hubAccentsRoot;
        int hubAccentsTheme = -1;
        readonly HashSet<string> decoratedZones = new HashSet<string>();
        Material v7SkyMat;
        readonly List<DroneAgent> drones = new List<DroneAgent>();
        readonly List<KioskNode> kiosks = new List<KioskNode>();
        readonly List<BeaconNode> beacons = new List<BeaconNode>();
        readonly List<MonumentNode> monuments = new List<MonumentNode>();
        readonly List<CanisterNode> canisters = new List<CanisterNode>();
        readonly List<CruiserNode> cruisers = new List<CruiserNode>();
        readonly List<SearchlightNode> searchlights = new List<SearchlightNode>();
        readonly List<JumpPadNode> jumpPads = new List<JumpPadNode>();
        readonly Dictionary<string, Mesh> meshCache = new Dictionary<string, Mesh>();
        readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();

        // Shared procedural UV-mapped meshes for v5.0 stereo shaders
        Mesh shadowBlobMesh;
        Transform v7SkyDome;
        Mesh holoRingOuterMesh;
        Mesh holoRingInnerMesh;
        Mesh holoScanCylMesh;
        Mesh searchlightConeMesh;
        Mesh cruiserMesh;
        Mesh shockRingMesh;

        struct DroneAgent
        {
            public Transform root;
            public float radius;
            public float altitude;
            public float speed;
            public float phase;
            public float bobAmp;
            public float bobFreq;
            public Vector3 lastPos;
        }

        struct KioskNode
        {
            public Transform root;
            public Material mat;
            public Transform holoRing;
            public ParticleSystem motes;
            public float pingCd;
        }

        struct BeaconNode
        {
            public Transform halo;
            public Material mat;
            public float phase;
            public Color baseCol;
        }

        struct MonumentNode
        {
            public Transform root;
            public Transform haloOuter;
            public Transform haloInner;
            public Material haloMat;
            public float phase;
            public float baseHaloY;
        }

        struct CanisterNode
        {
            public Transform root;
            public GameObject visualGo;
            public GameObject shadowGo;
            public GameObject warnHaloGo;
            public GameObject holoReformerGo;
            public Material holoReformerMat;
            public Transform shockRing;
            public Material shockRingMat;
            public float shockT;
            public bool alive;
            public float respawnT;
            public float chainDelay;
            public Vector3 baseScale;
        }

        struct CruiserNode
        {
            public Transform root;
            public float x;
            public float z;
            public float yBase;
            public float speed;
            public float dir;
            public float bobAmp;
            public float bobFreq;
            public float phase;
            public float laneHalfLen;
        }

        struct SearchlightNode
        {
            public Transform pivot;
            public float baseYaw;
            public float yawAmp;
            public float yawFreq;
            public float basePitch;
            public float pitchAmp;
            public float pitchFreq;
            public float phase;
        }

        struct JumpPadNode
        {
            public Transform root;
            public Transform ringA;
            public Transform ringB;
            public Transform launchRing;
            public Material plateMat;
            public Vector3 horizBoost;
            public float cooldown;
            public float launchFxT;
            public float phase;
        }

        // Jump-pad airborne spark trail state
        float jumpTrailT;
        float jumpTrailAcc;

        // Parkour flow & hard-landing tactile feedback tracking
        int lastFlowChain = 1;
        float prevYVel;
        bool wasAirborne;
        float prevRigY;
        float landSfxCd;

        // =====================================================================
        // Bootstrap
        // =====================================================================
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (I != null) return;
            var go = new GameObject("ZothV4Polish");
            DontDestroyOnLoad(go);
            go.AddComponent<ZothV4Polish>();
        }

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;

            comfortMode = Mathf.Clamp(PlayerPrefs.GetInt(PrefVignette, 1), 0, 2);
            seatedMode  = PlayerPrefs.GetInt(PrefSeated, 0) != 0;
            audioMode   = Mathf.Clamp(PlayerPrefs.GetInt(PrefAudio, 0), 0, 2);
        }

        IEnumerator Start()
        {
            // Wait for ZothRuntime + ZothRig + ZothPlayer to finish initialization
            for (int frame = 0; frame < 90; frame++)
            {
                if (ZothRuntime.I != null && ZothRuntime.I.current != null &&
                    (ZothRuntime.I.cam != null || Camera.main != null))
                    break;
                yield return null;
            }
            yield return null;

            LoadFont();
            LoadAudioClips();
            EnsureParticleMaterial();
            EnsurePolyHavenFallback();

            ResolveCameraAndRig();
            // Global studio-grade PBR lighting so all 3D sculpted RPG characters, armor & holograms gleam across all 20 worlds!
            Shader.SetGlobalVector("_QKeyDir", new Vector4(0.42f, 0.84f, 0.35f, 1f));
            Shader.SetGlobalColor("_QKeyCol", new Color(1.0f, 0.95f, 0.86f, 1f));
            Shader.SetGlobalColor("_QAmbCol", new Color(0.24f, 0.30f, 0.42f, 1f));
            Shader.SetGlobalColor("_QFogCol", new Color(0.015f, 0.025f, 0.048f, 1f));
            Shader.SetGlobalVector("_QFogParams", new Vector4(22f, 130f, 0f, 0f));

            BuildStereoComfortVignette();
            BuildComfortMenuOverlay();

            ApplyAudioMode(false);
            ApplySeatedHeight();
            EnsureHubAccents();
            if (ZothRuntime.I != null && ZothRuntime.I.current != null)
            {
                ApplyZoneLighting(ZothRuntime.I.current);
                EnsureDistrictAccents(ZothRuntime.I.current);
            }

            if (ZothRuntime.I != null)
                ZothRuntime.I.ZoneChanged += OnZoneChanged;

            Debug.Log("[ZothV5] v5.0.0 Living Cyber-Metropolis online: vignette=" + ComfortLabel()
                + " seated=" + seatedMode
                + " audio=" + AudioLabel()
                + " drones=" + drones.Count
                + " kiosks=" + kiosks.Count
                + " monuments=" + monuments.Count
                + " canisters=" + canisters.Count
                + " cruisers=" + cruisers.Count
                + " searchlights=" + searchlights.Count
                + " jumpPads=" + jumpPads.Count);
        }

        void OnDestroy()
        {
            if (ZothRuntime.I != null)
                ZothRuntime.I.ZoneChanged -= OnZoneChanged;
            if (I == this) I = null;
        }

        void OnZoneChanged(ZothZone zone)
        {
            if (menuOpen) SetMenuOpen(false, false);
            if (zone != null)
            {
                ApplyZoneLighting(zone);
                if (zone.id == "hub") EnsureHubAccents();
                else EnsureDistrictAccents(zone);
            }
            hasPrevMotion = false;
        }

        void ApplyZoneLighting(ZothZone z)
        {
            if (z == null) return;
            string id = z.id;
            Vector4 keyDir = new Vector4(0.42f, 0.84f, 0.35f, 1f);
            Color keyCol = new Color(1.0f, 0.95f, 0.86f, 1f);
            Color ambCol = new Color(0.24f, 0.30f, 0.42f, 1f);
            Color fogCol = new Color(0.015f, 0.025f, 0.048f, 1f);
            Vector4 fogParams = new Vector4(22f, 130f, 0f, 0f);
            Color skyTint = new Color(0.98f, 0.96f, 0.94f, 1f);

            if (id == "forest")
            {
                keyDir = new Vector4(-0.35f, 0.82f, 0.45f, 1f);
                keyCol = new Color(0.76f, 1.0f, 0.86f, 1f);
                ambCol = new Color(0.18f, 0.34f, 0.32f, 1f);
                fogCol = new Color(0.012f, 0.042f, 0.038f, 1f);
                skyTint = new Color(0.72f, 1.0f, 0.88f, 1f);
            }
            else if (id == "relay" || id == "abyss" || id == "nullcore")
            {
                keyDir = new Vector4(0.25f, 0.78f, -0.55f, 1f);
                keyCol = new Color(1.0f, 0.52f, 0.44f, 1f);
                ambCol = new Color(0.32f, 0.14f, 0.22f, 1f);
                fogCol = new Color(0.045f, 0.012f, 0.024f, 1f);
                fogParams = new Vector4(16f, 105f, 0f, 0f);
                skyTint = new Color(1.0f, 0.62f, 0.60f, 1f);
            }
            else if (id == "foundry" || id == "omega")
            {
                keyDir = new Vector4(0.50f, 0.72f, 0.45f, 1f);
                keyCol = new Color(1.0f, 0.72f, 0.34f, 1f);
                ambCol = new Color(0.36f, 0.20f, 0.12f, 1f);
                fogCol = new Color(0.052f, 0.022f, 0.008f, 1f);
                fogParams = new Vector4(18f, 112f, 0f, 0f);
                skyTint = new Color(1.0f, 0.76f, 0.56f, 1f);
            }
            else if (id == "mirrors" || id == "astral" || id == "vault")
            {
                keyDir = new Vector4(-0.42f, 0.88f, -0.22f, 1f);
                keyCol = new Color(0.90f, 0.82f, 1.0f, 1f);
                ambCol = new Color(0.28f, 0.22f, 0.44f, 1f);
                fogCol = new Color(0.028f, 0.018f, 0.058f, 1f);
                skyTint = new Color(0.88f, 0.78f, 1.0f, 1f);
            }
            else if (id == "fiber" || id == "deep" || id == "loom" || id == "caves")
            {
                keyDir = new Vector4(0.32f, 0.86f, 0.38f, 1f);
                keyCol = new Color(0.62f, 0.96f, 1.0f, 1f);
                ambCol = new Color(0.14f, 0.32f, 0.42f, 1f);
                fogCol = new Color(0.008f, 0.032f, 0.056f, 1f);
                skyTint = new Color(0.68f, 0.96f, 1.0f, 1f);
            }
            else if (id == "rooftop" || id == "horizon" || id == "skyline" || id == "clock")
            {
                keyDir = new Vector4(0.56f, 0.68f, 0.48f, 1f);
                keyCol = new Color(1.0f, 0.88f, 0.68f, 1f);
                ambCol = new Color(0.28f, 0.28f, 0.40f, 1f);
                fogCol = new Color(0.024f, 0.022f, 0.048f, 1f);
                skyTint = new Color(1.0f, 0.90f, 0.78f, 1f);
            }

            Shader.SetGlobalVector("_QKeyDir", keyDir);
            Shader.SetGlobalColor("_QKeyCol", keyCol);
            Shader.SetGlobalColor("_QAmbCol", ambCol);
            Shader.SetGlobalColor("_QFogCol", fogCol);
            Shader.SetGlobalVector("_QFogParams", fogParams);
            if (v7SkyMat != null && v7SkyMat.HasProperty("_Tint")) v7SkyMat.SetColor("_Tint", skyTint);
        }

        void EnsureDistrictAccents(ZothZone z)
        {
            if (z == null || z.root == null || z.id == "hub") return;
            if (hubAccentsTheme != ZothPal.ThemeIndex)
            {
                decoratedZones.Clear();
                EnsureHubAccents();
            }
            if (!decoratedZones.Add(z.id)) return;

            EnsureV5SharedMeshes();
            var dRoot = new GameObject("ZothV9_DistrictAccents_" + z.id);
            dRoot.transform.SetParent(z.root.transform, false);

            int hash = 17;
            for (int i = 0; i < z.id.Length; i++) hash = hash * 31 + z.id[i];
            Color accent = ZothPal.Accent;
            Color cyan = new Color(0.18f, 0.92f, 1.0f, 1f);
            Color zoneCol = (z.id == "relay" || z.id == "abyss" || z.id == "nullcore") ? ZothPal.RED
                : (z.id == "forest" ? new Color(0.24f, 0.96f, 0.62f, 1f)
                : ((z.id == "foundry" || z.id == "omega") ? new Color(1.0f, 0.56f, 0.16f, 1f)
                : ((z.id == "mirrors" || z.id == "astral" || z.id == "vault") ? new Color(0.76f, 0.44f, 1.0f, 1f) : cyan)));

            // 1. Twin Volumetric Cathedral God-Ray Light Shafts framing each district's arrival vista!
            var raySh = Shader.Find("QuestSuite/GodRay");
            Mesh rayMesh = LoadModelMesh("godray_shaft");
            if (raySh != null && rayMesh != null)
            {
                for (int ri = 0; ri < 2; ri++)
                {
                    float side = ri == 0 ? -1f : 1f;
                    float rx = z.spawn.x + side * 9.5f;
                    float rz = z.spawn.z + 13.5f;
                    float ry = z.h(rx, rz) + 14.5f;
                    var rm = new Material(raySh);
                    rm.SetColor("_Color", ri == 0 ? zoneCol : accent);
                    rm.SetFloat("_Intensity", 0.15f);
                    rm.SetFloat("_Speed", 0.50f);
                    rm.SetFloat("_Softness", 1.75f);
                    var rgo = new GameObject("DistrictGodRay_" + ri);
                    rgo.transform.SetParent(dRoot.transform, false);
                    rgo.transform.localPosition = new Vector3(rx, ry, rz);
                    rgo.transform.localEulerAngles = new Vector3(12f, 0f, side * 14f);
                    rgo.transform.localScale = new Vector3(3.2f, 28.0f, 3.2f);
                    rgo.AddComponent<MeshFilter>().sharedMesh = rayMesh;
                    var rmr = rgo.AddComponent<MeshRenderer>();
                    rmr.sharedMaterial = rm;
                    rmr.shadowCastingMode = ShadowCastingMode.Off;
                    rmr.receiveShadows = false;
                }
            }

            // 2. Twin Sculpted PBR District Landmarks grounded on terrain + ShadowBlob + floating ring
            string landmarkKey = (Mathf.Abs(hash) % 3 == 0) ? "stage_light" : ((Mathf.Abs(hash) % 3 == 1) ? "ph_gothic_statue" : "scifi_console");
            Mesh lmMesh = LoadModelMesh(landmarkKey);
            if (lmMesh != null)
            {
                Material lmMat = CreatePropMaterial(landmarkKey, new Color(0.88f, 0.92f, 0.96f, 1f), zoneCol, accent, zoneCol * 0.35f, 2.2f, 0.34f, 0.64f);
                float lmScale = landmarkKey == "stage_light" ? 3.5f : (landmarkKey == "ph_gothic_statue" ? 3.2f : 1.8f);
                for (int li = 0; li < 2; li++)
                {
                    float side = li == 0 ? -1f : 1f;
                    float lx = z.spawn.x + side * 7.8f;
                    float lz = z.spawn.z + 9.2f;
                    float ly = z.h(lx, lz);
                    var lRoot = new GameObject("DistrictLandmark_" + li);
                    lRoot.transform.SetParent(dRoot.transform, false);
                    lRoot.transform.localPosition = new Vector3(lx, ly, lz);
                    lRoot.transform.localRotation = Quaternion.Euler(0f, side < 0f ? 135f : -135f, 0f);
                    SpawnContactShadow(lRoot.transform, Vector3.zero, 2.6f, 0.56f);
                    AttachMeshChild(lRoot.transform, "LandmarkMesh", lmMesh, lmMat, Vector3.zero, Quaternion.identity, Vector3.one * lmScale);
                }
            }

            // 3. Pair of Interactive Destructible Energy Canisters inside each district!
            Mesh barrelMesh = LoadModelMesh("ph_barrel_red");
            if (barrelMesh != null)
            {
                Color hotAmber = new Color(1.0f, 0.36f, 0.12f, 1f);
                for (int ci = 0; ci < 2; ci++)
                {
                    float side = ci == 0 ? -1f : 1f;
                    float cx = z.spawn.x + side * 5.6f;
                    float cz = z.spawn.z + 6.8f;
                    float cy = z.h(cx, cz);

                    var cRoot = new GameObject("DistrictCanister_" + z.id + "_" + ci);
                    cRoot.transform.SetParent(dRoot.transform, false);
                    cRoot.transform.localPosition = new Vector3(cx, cy, cz);

                    GameObject shadowGo = SpawnContactShadow(cRoot.transform, Vector3.zero, 1.45f, 0.58f);
                    Material bMat = CreatePropMaterial("ph_barrel_red", new Color(0.96f, 0.86f, 0.84f, 1f), accent, zoneCol,
                        new Color(0.36f, 0.10f, 0.03f, 1f), 3.4f, 0.36f, 0.58f, true);
                    Vector3 bScale = Vector3.one * 1.16f;
                    GameObject visGo = AttachMeshChild(cRoot.transform, "CanisterMesh", barrelMesh, bMat, Vector3.zero, Quaternion.identity, bScale);

                    var warnGo = new GameObject("HazardHalo");
                    warnGo.transform.SetParent(cRoot.transform, false);
                    warnGo.transform.localPosition = new Vector3(0f, 1.32f, 0f);
                    var wlb = new LineBuf();
                    var rPts = new List<float>();
                    ZothGeo.Ring(rPts, 0f, 0f, 0f, 0.36f, 18, 1, 'y');
                    wlb.AddFlat(rPts, hotAmber);
                    warnGo.AddComponent<MeshFilter>().sharedMesh = wlb.Build("DistCanWarn_" + z.id + "_" + ci);
                    var wmr = warnGo.AddComponent<MeshRenderer>();
                    wmr.sharedMaterial = ZothMat.Lines("DistCanWarnMat_" + z.id + "_" + ci, Color.white, 1.55f, 4f, 70f, 0.35f);
                    wmr.shadowCastingMode = ShadowCastingMode.Off;
                    wmr.receiveShadows = false;

                    Material reformMat = CreateHoloGlassMaterial("DistCanRef_" + z.id + "_" + ci, new Color(0.04f, 0.18f, 0.26f, 0.42f), zoneCol, 4.2f);
                    GameObject reformGo = AttachMeshChild(cRoot.transform, "HoloReformer", holoScanCylMesh, reformMat,
                        new Vector3(0f, 0.62f, 0f), Quaternion.identity, new Vector3(0.55f, 1.24f, 0.55f));
                    reformGo.SetActive(false);

                    Material shockMat = CreateHoloGlassMaterial("DistCanShock_" + z.id + "_" + ci,
                        new Color(0.95f, 0.34f, 0.08f, 0.38f), new Color(1.0f, 0.82f, 0.26f, 1f), 6.0f);
                    GameObject shockGo = AttachMeshChild(cRoot.transform, "ShockRing", shockRingMesh, shockMat,
                        new Vector3(0f, 0.55f, 0f), Quaternion.identity, Vector3.one * 0.4f);
                    shockGo.SetActive(false);

                    canisters.Add(new CanisterNode
                    {
                        root = cRoot.transform,
                        visualGo = visGo,
                        shadowGo = shadowGo,
                        warnHaloGo = warnGo,
                        holoReformerGo = reformGo,
                        holoReformerMat = reformMat,
                        shockRing = shockGo.transform,
                        shockRingMat = shockMat,
                        shockT = 0f,
                        alive = true,
                        respawnT = 0f,
                        chainDelay = -1f,
                        baseScale = bScale
                    });
                }
            }
        }

        public bool TryDetonateNear(Vector3 worldPos, float radius)
        {
            float r2 = radius * radius;
            bool hitAny = false;
            for (int i = 0; i < canisters.Count; i++)
            {
                var cn = canisters[i];
                if (!cn.alive || cn.root == null || !cn.root.gameObject.activeInHierarchy) continue;
                Vector3 center = cn.root.position + Vector3.up * 0.60f;
                if ((center - worldPos).sqrMagnitude <= r2)
                {
                    DetonateCanister(i);
                    hitAny = true;
                }
            }
            return hitAny;
        }

        void LoadFont()
        {
            uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (uiFont == null)
                uiFont = Font.CreateDynamicFontFromOSFont(new string[] { "DejaVu Sans", "Liberation Sans", "Arial" }, 64);
        }

        void LoadAudioClips()
        {
            sfxOpen      = Resources.Load<AudioClip>("Audio/sfx_ui_open");
            sfxClose     = Resources.Load<AudioClip>("Audio/sfx_ui_close");
            sfxClick     = Resources.Load<AudioClip>("Audio/sfx_ui_click");
            sfxBonus     = Resources.Load<AudioClip>("Audio/sfx_ui_bonus");
            sfxLand      = Resources.Load<AudioClip>("Audio/sfx_land");
            sfxExplosion = Resources.Load<AudioClip>("Audio/sfx_explosion");
            sfxJump      = Resources.Load<AudioClip>("Audio/sfx_jump");
            sfxBlaster   = Resources.Load<AudioClip>("Audio/sfx_blaster");
        }

        void ResolveCameraAndRig()
        {
            var rt = ZothRuntime.I;
            mainCam = (rt != null && rt.cam != null) ? rt.cam : Camera.main;
            if (mainCam == null)
            {
                var cams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < cams.Length; i++)
                {
                    if (cams[i] != null && cams[i].enabled) { mainCam = cams[i]; break; }
                }
            }

            if (rt != null && rt.head != null && rt.rig != null && rt.head != rt.rig && rt.head.parent != null)
                camOffset = rt.head.parent;
            else if (mainCam != null && mainCam.transform.parent != null)
                camOffset = mainCam.transform.parent;
        }

        void EnsurePolyHavenFallback()
        {
            // Only supply Poly Haven asphalt if cyber_asphalt was absent
            if (Shader.GetGlobalFloat("_ZothHasBasalt") > 0.5f) return;
            var alb = Resources.Load<Texture2D>("Textures/ph_asphalt");
            var nrm = Resources.Load<Texture2D>("Textures/ph_asphalt_normal");
            var orm = Resources.Load<Texture2D>("Textures/ph_asphalt_orm");
            if (alb != null && nrm != null && orm != null)
            {
                Shader.SetGlobalTexture("_ZothBasaltTex", alb);
                Shader.SetGlobalTexture("_ZothBasaltNorm", nrm);
                Shader.SetGlobalTexture("_ZothBasaltOrm", orm);
                Shader.SetGlobalFloat("_ZothHasBasalt", 1f);
            }
        }

        // =====================================================================
        // 1. Dynamic Stereo Comfort Vignette ("QuestSuite/Vignette")
        // =====================================================================
        void BuildStereoComfortVignette()
        {
            if (mainCam == null) return;
            Shader sh = Shader.Find("QuestSuite/Vignette");
            if (sh == null)
            {
                Debug.LogWarning("[ZothV4] QuestSuite/Vignette shader not found; skipping stereo comfort vignette.");
                return;
            }

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "ZothV4ComfortVignette";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            go.transform.SetParent(mainCam.transform, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.30f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale    = new Vector3(3.4f, 2.3f, 1f);

            vigMat = new Material(sh);
            vigMat.name = "ZothV4ComfortVignetteMat";
            vigMat.SetFloat("_Intensity", 0f);
            vigMat.SetFloat("_Radius", 0.56f);
            vigMat.SetFloat("_Softness", 0.28f);

            vigRenderer = go.GetComponent<MeshRenderer>();
            vigRenderer.sharedMaterial = vigMat;
            vigRenderer.shadowCastingMode = ShadowCastingMode.Off;
            vigRenderer.receiveShadows = false;
            vigRenderer.lightProbeUsage = LightProbeUsage.Off;
            vigRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            vigRenderer.allowOcclusionWhenDynamic = false;
            vigRenderer.enabled = false;
        }

        void UpdateComfortVignette(float dt)
        {
            if (vigMat == null || vigRenderer == null) return;

            var rt = ZothRuntime.I;
            Transform rig = rt != null ? rt.rig : null;

            float planarSpeed = 0f;
            float verticalSpeed = 0f;
            float yawRate = 0f;

            if (rig != null)
            {
                Vector3 curPos = rig.position;
                float curYaw = ZothPlayer.I != null ? ZothPlayer.I.yaw : rig.eulerAngles.y;

                if (hasPrevMotion && dt > 0.0001f)
                {
                    Vector3 delta = curPos - prevRigPos;
                    float measuredPlanar = new Vector2(delta.x, delta.z).magnitude / dt;
                    // Ignore teleport jumps (> 28 m/s)
                    if (measuredPlanar < 28f)
                    {
                        planarSpeed = ZothPlayer.I != null
                            ? Mathf.Max(ZothPlayer.I.PlanarSpeed, measuredPlanar)
                            : measuredPlanar;
                        verticalSpeed = Mathf.Abs(delta.y) / dt;
                    }
                    float dYaw = Mathf.Abs(Mathf.DeltaAngle(prevRigYaw, curYaw)) / dt;
                    if (dYaw < 720f) yawRate = dYaw;
                }

                prevRigPos = curPos;
                prevRigYaw = curYaw;
                hasPrevMotion = true;
            }

            bool suppress = comfortMode == 0
                || menuOpen
                || (ZothCine.I != null && ZothCine.I.Playing)
                || (ZothGame.I != null && ZothGame.I.IsDialogueOpen);

            float target = 0f;
            float radius = 0.56f;
            float softness = 0.28f;

            if (!suppress)
            {
                float speedNorm = Mathf.Clamp01((planarSpeed - 1.15f) / 6.2f);
                float vertNorm  = Mathf.Clamp01((verticalSpeed - 2.4f) / 8.0f) * 0.45f;
                float turnNorm  = Mathf.Clamp01((yawRate - 26f) / 135f);
                float motion = Mathf.Max(Mathf.Max(speedNorm, vertNorm), turnNorm * 0.92f);

                if (comfortMode == 1) // LOW — smooth & open for fast parkour/sprinting
                {
                    radius = 0.58f;
                    softness = 0.28f;
                    target = motion * 0.44f;
                }
                else // MED — stronger comfort tunnel
                {
                    radius = 0.44f;
                    softness = 0.24f;
                    target = motion * 0.76f;
                }
            }

            float rate = target > vigCurrent ? 10.5f : 5.2f;
            vigCurrent = Mathf.Lerp(vigCurrent, target, 1f - Mathf.Exp(-rate * dt));
            if (vigCurrent < 0.002f && target <= 0.001f) vigCurrent = 0f;

            vigMat.SetFloat("_Intensity", vigCurrent);
            vigMat.SetFloat("_Radius", radius);
            vigMat.SetFloat("_Softness", softness);
            vigRenderer.enabled = vigCurrent > 0.002f;
        }

        // =====================================================================
        // 2. Seated Height Calibration & Audio Output Mode
        // =====================================================================
        void ApplySeatedHeight()
        {
            if (camOffset == null) ResolveCameraAndRig();
            if (camOffset != null)
            {
                Vector3 lp = camOffset.localPosition;
                lp.y = seatedMode ? SeatedHeightOffset : 0f;
                camOffset.localPosition = lp;
            }
        }

        void AlignSeatedHands()
        {
            if (!seatedMode || ZothRig.I == null) return;
            // Runs at ExecutionOrder +200 (after ZothRig.Update, before ZothBody.LateUpdate)
            // so tracked hands stay 1:1 with the raised +0.42m seated camera offset and avatar IK.
            OffsetTrackedHand(devL, ZothRig.I.HandL);
            OffsetTrackedHand(devR, ZothRig.I.HandR);
        }

        static void OffsetTrackedHand(InputDevice dev, Transform hand)
        {
            if (hand == null || !dev.isValid) return;
            Vector3 p;
            if (!dev.TryGetFeatureValue(CommonUsages.devicePosition, out p)) return;
            // Only lift when ZothRig placed the hand at raw tracked localPosition (not rest-parked)
            if ((hand.localPosition - p).sqrMagnitude < 0.0025f)
            {
                Vector3 lp = hand.localPosition;
                lp.y += SeatedHeightOffset;
                hand.localPosition = lp;
            }
        }

        void ApplyAudioMode(bool playFeedback)
        {
            if (audioMode == 2)
                AudioListener.volume = 0f;
            else if (audioMode == 1)
                AudioListener.volume = 1.45f;
            else
                AudioListener.volume = 1.0f;

            if (playFeedback && audioMode != 2)
            {
                Vector3 p = menuRoot != null ? menuRoot.transform.position : GetHeadPos();
                PlaySfx3D(sfxClick, p, 0.72f, audioMode == 1 ? 1.15f : 1.0f, 12f);
            }
        }

        string ComfortLabel()
        {
            return comfortMode == 0 ? "OFF" : (comfortMode == 1 ? "LOW" : "MED");
        }

        string AudioLabel()
        {
            return audioMode == 0 ? "NORMAL (100%)" : (audioMode == 1 ? "BOOST (+45%)" : "MUTED (0%)");
        }

        // =====================================================================
        // 3. Left-Menu Quick Comfort & Controls Overlay ("QuestSuite/HoloGlass")
        // =====================================================================
        static Mesh BuildQuadUvMesh(float w, float h)
        {
            float hx = w * 0.5f, hy = h * 0.5f;
            var m = new Mesh { name = "V6_UiQuad" };
            m.vertices  = new[] { new Vector3(-hx, -hy, 0f), new Vector3(hx, -hy, 0f), new Vector3(hx, hy, 0f), new Vector3(-hx, hy, 0f) };
            m.normals   = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            m.uv        = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        void BuildComfortMenuOverlay()
        {
            menuRoot = new GameObject("ZothV8RpgConsole");
            DontDestroyOnLoad(menuRoot);

            float hw = PanelWidth * 0.5f, hh = PanelHeight * 0.5f;

            // Main Translucent HoloGlass Cockpit Console Backdrop
            Material backMat, backBorder;
            ZothUI.CreatePanel(menuRoot.transform, "ConsoleBackdrop", Vector3.zero, PanelWidth, PanelHeight,
                new Color(0.009f, 0.016f, 0.034f, 0.92f), ZothPal.GD, true, out backMat, out backBorder);

            // Crisp v8.0 Header Crest Image sitting cleanly above the top edge
            var crispSh = Shader.Find("QuestSuite/CrispUI");
            var hdrTex  = Resources.Load<Texture2D>("UI/ui_header");
            if (crispSh != null && hdrTex != null)
            {
                var mh = new Material(crispSh);
                mh.SetTexture("_MainTex", hdrTex);
                mh.SetColor("_Color", Color.white);
                mh.SetColor("_Accent", ZothPal.GD);
                var hGo = new GameObject("HeaderCrestV8");
                hGo.transform.SetParent(menuRoot.transform, false);
                hGo.transform.localPosition = new Vector3(0f, hh + 0.145f, -0.012f);
                hGo.AddComponent<MeshFilter>().sharedMesh = BuildQuadUvMesh(PanelWidth * 0.88f, 0.28f);
                var hmr = hGo.AddComponent<MeshRenderer>();
                hmr.sharedMaterial = mh;
                hmr.shadowCastingMode = ShadowCastingMode.Off;
            }

            // 5 Large Tactile Top Navigation Tabs
            string[] tabLabels = { "CHARACTER", "QUESTS & CREW", "FAST TRAVEL", "CONTROLS", "SETTINGS" };
            tabBtns = new ZothUI.UiButton[tabLabels.Length];
            tabPages = new GameObject[tabLabels.Length];
            consoleActions.Clear();

            float tabGap = 0.025f;
            float tabW = (PanelWidth - 0.14f - tabGap * (tabLabels.Length - 1)) / tabLabels.Length;
            float tabH = 0.105f;
            float tabY = hh - 0.105f;
            float tabStartX = -hw + 0.07f + tabW * 0.5f;

            for (int i = 0; i < tabLabels.Length; i++)
            {
                int tabIdx = i;
                float cx = tabStartX + i * (tabW + tabGap);
                var btn = ZothUI.CreateButton(menuRoot.transform, "Tab_" + i,
                    new Vector2(cx, tabY), -0.012f, tabW, tabH, tabLabels[i], 0.44f,
                    ZothPal.DG, new Color(0.20f, 0.95f, 1f, 1f), ZothPal.BONE);
                tabBtns[i] = btn;
                consoleActions.Add(new ConsoleAction { tab = -1, btn = btn, onClick = () => SelectTab(tabIdx) });

                var page = new GameObject("TabPage_" + i);
                page.transform.SetParent(menuRoot.transform, false);
                tabPages[i] = page;
            }

            // Luminous Horizontal Header & Footer Divider Lines
            var divGo = new GameObject("ConsoleDividers");
            divGo.transform.SetParent(menuRoot.transform, false);
            var dlb = new LineBuf();
            dlb.Add(-hw + 0.06f, hh - 0.185f, -0.010f, hw - 0.06f, hh - 0.185f, -0.010f, ZothPal.GD);
            dlb.Add(-hw + 0.06f, -hh + 0.185f, -0.010f, hw - 0.06f, -hh + 0.185f, -0.010f, new Color(0.18f, 0.92f, 1f, 0.9f));
            divGo.AddComponent<MeshFilter>().sharedMesh = dlb.Build("ZothV8DivMesh");
            var dmr = divGo.AddComponent<MeshRenderer>();
            dmr.sharedMaterial = ZothMat.Lines("ZothV8DivMat", Color.white, 1.25f, 0.05f, 16f, 0.08f);
            dmr.shadowCastingMode = ShadowCastingMode.Off;
            dmr.receiveShadows = false;

            // ---- BUILD ALL 5 TAB PAGES ----
            BuildCharacterTab(tabPages[0].transform);
            BuildQuestsCrewTab(tabPages[1].transform);
            BuildFastTravelTab(tabPages[2].transform);
            BuildControlsTab(tabPages[3].transform);
            BuildSettingsTab(tabPages[4].transform);

            // Always-accessible Bottom RESUME button + Clear Large Footer Hint
            resumeBtn = ZothUI.CreateButton(menuRoot.transform, "BtnResumeGlobal",
                new Vector2(hw - 0.28f, -hh + 0.095f), -0.012f, 0.42f, 0.095f, "RESUME  [B]", 0.44f,
                ZothPal.GD, new Color(0.22f, 0.96f, 1f, 1f), ZothPal.GD);
            consoleActions.Add(new ConsoleAction { tab = -1, btn = resumeBtn, onClick = () => SetMenuOpen(false, true) });

            statusFooterT = ZothUI.CreateText(menuRoot.transform, "Footer",
                "POINT LASER + TRIGGER TO CLICK   •   L-STICK / R-STICK: NAVIGATE   •   B / MENU: RESUME",
                new Vector3(-0.22f, -hh + 0.095f, -0.014f), PanelWidth - 0.62f, 0.09f, 0.38f,
                TextAlignmentOptions.MidlineLeft, new Color(0.74f, 0.90f, 0.98f, 1f), true, true, 0.28f);

            // Laser pointer & hit cursor
            var laserGo = new GameObject("ZothV5MenuLaser");
            DontDestroyOnLoad(laserGo);
            menuLaser = laserGo.AddComponent<LineRenderer>();
            menuLaser.positionCount = 2;
            menuLaser.startWidth = 0.008f;
            menuLaser.endWidth = 0.004f;
            menuLaser.useWorldSpace = true;
            var lSh = Shader.Find("Sprites/Default");
            menuLaser.sharedMaterial = new Material(lSh != null ? lSh : ZothMat.Lattice);
            menuLaser.startColor = new Color(0.18f, 0.94f, 1.0f, 0.95f);
            menuLaser.endColor   = new Color(1.0f, 0.80f, 0.24f, 0.95f);
            menuLaser.enabled = false;

            var curGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            curGo.name = "ZothV5MenuCursor";
            var cCol = curGo.GetComponent<Collider>();
            if (cCol != null) Destroy(cCol);
            curGo.transform.SetParent(menuRoot.transform, false);
            curGo.transform.localScale = Vector3.one * 0.022f;
            var cMr = curGo.GetComponent<MeshRenderer>();
            cMr.sharedMaterial = ZothUI.CreateEmissivePbrMat("ZothV8CursorMat", ZothPal.GD, 2.2f, 0f, false);
            cMr.shadowCastingMode = ShadowCastingMode.Off;
            cMr.receiveShadows = false;
            menuCursor = curGo.transform;
            menuCursor.gameObject.SetActive(false);

            activeTab = 0;
            SelectTab(0);
            menuRoot.SetActive(false);
        }

        // ---- TAB 0: LIVE 3D HERO HOLOGRAM + RPG CHARACTER SHEET & ARMOR CUSTOMIZER ----
        void BuildCharacterTab(Transform parent)
        {
            Material pm, bm;
            // Left Hologram Preview Chamber
            ZothUI.CreatePanel(parent, "HoloChamber", new Vector3(-0.62f, 0.00f, -0.006f), 0.72f, 0.88f,
                new Color(0.012f, 0.026f, 0.054f, 0.76f), new Color(0.18f, 0.92f, 1f, 1f), true, out pm, out bm);

            ZothUI.CreateText(parent, "HoloTag", "3D HERO AVATAR  •  1NC0GN30",
                new Vector3(-0.62f, 0.37f, -0.014f), 0.68f, 0.08f, 0.42f,
                TextAlignmentOptions.Center, new Color(0.28f, 0.94f, 1f, 1f), true, true, 0.28f);

            // Live Rotating 3D Sculpted Hero Turntable Stage (stands right out of the holo chamber!)
            var stage = new GameObject("HeroHoloStage");
            stage.transform.SetParent(parent, false);
            stage.transform.localPosition = new Vector3(-0.62f, -0.34f, -0.22f);
            stage.transform.localScale = Vector3.one * 0.40f;
            heroHoloStage = stage.transform;

            // Spinning gold holo pedestal under hero
            var lb = new LineBuf();
            var ring = new List<float>();
            ZothGeo.Ring(ring, 0f, 0.02f, 0f, 0.65f, 24, 1, 'y');
            lb.AddFlat(ring, ZothPal.GD);
            ring.Clear();
            ZothGeo.Ring(ring, 0f, 0.04f, 0f, 0.80f, 24, 2, 'y');
            lb.AddFlat(ring, new Color(0.18f, 0.94f, 1f, 1f));
            var pedGo = new GameObject("HoloTurntable");
            pedGo.transform.SetParent(heroHoloStage, false);
            pedGo.AddComponent<MeshFilter>().sharedMesh = lb.Build("HoloTurntableMesh");
            var pmr = pedGo.AddComponent<MeshRenderer>();
            pmr.sharedMaterial = ZothMat.Lines("HoloTurntableMat", Color.white, 1.3f, 0.05f, 20f, 0.1f);
            pmr.shadowCastingMode = ShadowCastingMode.Off;

            RebuildHeroHologram();

            // Right Side: Large Crisp RPG Stats + Bars + v9.0 Skill Point Upgrades + 4 Armor Styles + Patch Kit
            float rx = 0.38f;
            charTitleT = ZothUI.CreateText(parent, "CharTitle", "1NC0GN30  •  LEVEL 1 CYBER-ALCHEMIST",
                new Vector3(rx, 0.385f, -0.014f), 1.18f, 0.085f, 0.52f,
                TextAlignmentOptions.MidlineLeft, ZothPal.GD, true, true, 0.34f);

            charHpBar = ZothUI.CreateBar(parent, "CharHpBar", new Vector3(rx - 0.28f, 0.295f, -0.010f), 0.56f, 0.048f,
                new Color(0.22f, 0.92f, 0.48f, 1f), new Color(0.05f, 0.12f, 0.08f, 0.92f));
            charXpBar = ZothUI.CreateBar(parent, "CharXpBar", new Vector3(rx + 0.32f, 0.295f, -0.010f), 0.54f, 0.048f,
                ZothPal.GD, new Color(0.12f, 0.10f, 0.04f, 0.92f));

            charStatsT = ZothUI.CreateText(parent, "CharStats", "",
                new Vector3(rx, 0.205f, -0.014f), 1.18f, 0.095f, 0.42f,
                TextAlignmentOptions.MidlineLeft, ZothPal.BONE, true, true, 0.28f);

            // v9.0 Spendable Level-Up Skill Points Row
            charSkillPtsT = ZothUI.CreateText(parent, "SkillPtsHead", "SKILL POINTS AVAILABLE: 2  (CLICK TO UPGRADE):",
                new Vector3(rx, 0.115f, -0.014f), 1.18f, 0.068f, 0.38f,
                TextAlignmentOptions.MidlineLeft, ZothPal.GD, true, true, 0.26f);

            string[] spKeys = { "atk", "def", "hp", "en" };
            string[] spLbls = { "+2 ATK", "+1 DEF", "+15 HP", "+10 EN" };
            skillUpBtns = new ZothUI.UiButton[4];
            for (int i = 0; i < 4; i++)
            {
                string sk = spKeys[i];
                float bx = rx - 0.44f + i * 0.295f;
                var sBtn = ZothUI.CreateButton(parent, "SkillUp_" + sk,
                    new Vector2(bx, 0.032f), -0.012f, 0.275f, 0.078f, spLbls[i], 0.38f,
                    ZothPal.GD, new Color(0.20f, 0.96f, 1f, 1f), ZothPal.CORE);
                skillUpBtns[i] = sBtn;
                consoleActions.Add(new ConsoleAction
                {
                    tab = 0,
                    btn = sBtn,
                    onClick = () =>
                    {
                        bool spent = ZothGame.I != null && ZothGame.I.SpendSkillPoint(sk);
                        PlaySfx3D(spent ? (sfxBonus ?? sfxClick) : sfxClick, sBtn.root.transform.position, 0.78f, spent ? 1.18f : 0.72f, 12f);
                        if (spent && heroHoloStage != null) SpawnBurst(heroHoloStage.position + Vector3.up * 0.35f, ZothPal.GD, 20);
                        RefreshMenuLabels();
                    }
                });
            }

            ZothUI.CreateText(parent, "ArmorHeading", "AVATAR ARMOR STYLE (UPDATES VR BODY & BLADE LIVE):",
                new Vector3(rx, -0.052f, -0.014f), 1.18f, 0.065f, 0.36f,
                TextAlignmentOptions.MidlineLeft, new Color(0.28f, 0.94f, 1f, 1f), true, true, 0.26f);

            // 4 Interactive Armor Style Customizer Buttons (2x2 grid)
            armorStyleBtns = new ZothUI.UiButton[ZothUI.ArmorStyles.Length];
            for (int i = 0; i < ZothUI.ArmorStyles.Length; i++)
            {
                int styleIdx = i;
                int c = i % 2, r = i / 2;
                float bx = rx - 0.29f + c * 0.59f;
                float by = -0.132f - r * 0.100f;
                var pal = ZothUI.ArmorStyles[i];
                var btn = ZothUI.CreateButton(parent, "ArmorStyle_" + i,
                    new Vector2(bx, by), -0.012f, 0.56f, 0.084f, pal.name, 0.40f,
                    pal.trim, pal.glow, ZothPal.BONE);
                armorStyleBtns[i] = btn;
                consoleActions.Add(new ConsoleAction
                {
                    tab = 0,
                    btn = btn,
                    onClick = () =>
                    {
                        ZothUI.SetArmorStyle(styleIdx);
                        RebuildHeroHologram();
                        PlaySfx3D(sfxBonus != null ? sfxBonus : sfxClick, btn.root.transform.position, 0.78f, 1.05f + styleIdx * 0.08f, 12f);
                        SpawnBurst(heroHoloStage.position + Vector3.up * 0.35f, ZothUI.CurrentArmor.trim, 24);
                        if (ZothRig.I != null) ZothRig.I.Flash("ARMOR EQUIPPED: " + ZothUI.CurrentArmor.name);
                        RefreshMenuLabels();
                    }
                });
            }

            charStyleDescT = ZothUI.CreateText(parent, "ArmorDesc", "",
                new Vector3(rx, -0.308f, -0.014f), 1.18f, 0.062f, 0.34f,
                TextAlignmentOptions.MidlineLeft, new Color(0.78f, 0.88f, 0.96f, 1f), false, true, 0.24f);

            charGearT = ZothUI.CreateText(parent, "CharGear", "",
                new Vector3(rx - 0.24f, -0.392f, -0.014f), 0.72f, 0.095f, 0.35f,
                TextAlignmentOptions.MidlineLeft, ZothPal.GD, true, true, 0.24f);

            patchKitBtn = ZothUI.CreateButton(parent, "BtnUsePatchKit",
                new Vector2(rx + 0.36f, -0.392f), -0.012f, 0.44f, 0.088f, "HEAL (+35 HP)", 0.40f,
                new Color(0.20f, 0.92f, 0.50f, 1f), ZothPal.CORE, ZothPal.BONE);
            consoleActions.Add(new ConsoleAction
            {
                tab = 0,
                btn = patchKitBtn,
                onClick = () =>
                {
                    bool healed = ZothGame.I != null && ZothGame.I.UsePatchKit();
                    PlaySfx3D(healed ? (sfxBonus ?? sfxClick) : sfxClick, patchKitBtn.root.transform.position, 0.75f, healed ? 1.15f : 0.75f, 12f);
                    RefreshMenuLabels();
                }
            });
        }

        void RebuildHeroHologram()
        {
            if (heroHoloStage == null) return;
            int idx = ZothUI.ArmorStyleIndex;
            if (heroHoloModel != null && heroHoloBuiltStyle == idx) return;
            if (heroHoloModel != null) Destroy(heroHoloModel);
            heroHoloBuiltStyle = idx;
            Transform hp, ex;
            Material gm;
            var pal = ZothUI.CurrentArmor;
            heroHoloModel = ZothAgentArt.BuildCharacterModel(heroHoloStage, "me", pal.trim, idx == 2, out hp, out ex, out gm, pal);
        }

        // ---- TAB 1: QUESTS & RECRUITED PARTY CREW PORTRAIT SHOWCASE ----
        void BuildQuestsCrewTab(Transform parent)
        {
            Material pm, bm;
            // Active Story Quest Card
            ZothUI.CreatePanel(parent, "QuestBox", new Vector3(0f, 0.28f, -0.008f), PanelWidth - 0.16f, 0.26f,
                new Color(0.016f, 0.028f, 0.056f, 0.88f), ZothPal.GD, true, out pm, out bm);

            questTitleT = ZothUI.CreateText(parent, "QuestTitle", "ACT I · FACES, NOT VOICES",
                new Vector3(0f, 0.345f, -0.014f), PanelWidth - 0.24f, 0.09f, 0.56f,
                TextAlignmentOptions.MidlineLeft, ZothPal.GD, true, true, 0.36f);

            questStepT = ZothUI.CreateText(parent, "QuestStep", "> Talk to Vigil in the plaza",
                new Vector3(0f, 0.235f, -0.014f), PanelWidth - 0.24f, 0.11f, 0.48f,
                TextAlignmentOptions.MidlineLeft, ZothPal.BONE, false, true, 0.32f);

            ZothUI.CreateText(parent, "CrewHead", "RECRUITED PARTY CREW (EACH ALLY GRANTS +16% ATK & ORBITING COMBAT DRONE):",
                new Vector3(0f, 0.085f, -0.014f), PanelWidth - 0.18f, 0.08f, 0.40f,
                TextAlignmentOptions.MidlineLeft, new Color(0.28f, 0.94f, 1f, 1f), true, true, 0.28f);

            // 3 Large AAA Portrait Crew Cards
            crewPortMrs = new MeshRenderer[3];
            crewPortMats = new Material[3];
            crewNameTs = new TextMeshPro[3];

            float cw = 0.60f, ch = 0.38f, cgap = 0.05f;
            for (int i = 0; i < 3; i++)
            {
                float cx = (i - 1) * (cw + cgap);
                float cy = -0.15f;
                ZothUI.CreatePanel(parent, "CrewCard_" + i, new Vector3(cx, cy, -0.008f), cw, ch,
                    new Color(0.014f, 0.024f, 0.048f, 0.86f), ZothPal.DG, true, out pm, out bm);
                crewPortMrs[i] = ZothUI.CreatePortraitQuad(parent, "CrewPort_" + i,
                    new Vector3(cx - 0.16f, cy, -0.014f), 0.26f, 0.26f, out crewPortMats[i]);
                crewNameTs[i] = ZothUI.CreateText(parent, "CrewTxt_" + i, "",
                    new Vector3(cx + 0.12f, cy, -0.014f), 0.30f, 0.30f, 0.40f,
                    TextAlignmentOptions.MidlineLeft, ZothPal.BONE, true, true, 0.26f);
            }

            questLogT = ZothUI.CreateText(parent, "QuestLog", "",
                new Vector3(0f, -0.405f, -0.014f), PanelWidth - 0.18f, 0.09f, 0.38f,
                TextAlignmentOptions.Center, ZothPal.GD, true, true, 0.26f);
        }

        // ---- TAB 2: ONE-CLICK FAST TRAVEL DISTRICT GRID (ALL 20 WORLDS WITH PAGE 1 / PAGE 2!) ----
        void BuildFastTravelTab(Transform parent)
        {
            ZothUI.CreateText(parent, "WarpHead", "SELECT ANY OF THE 20 DISTRICTS TO FAST-TRAVEL:",
                new Vector3(-0.34f, 0.38f, -0.014f), 1.24f, 0.08f, 0.44f,
                TextAlignmentOptions.MidlineLeft, new Color(0.28f, 0.94f, 1f, 1f), true, true, 0.30f);

            warpPageBtn = ZothUI.CreateButton(parent, "BtnWarpPage",
                new Vector2(0.62f, 0.38f), -0.012f, 0.62f, 0.086f, "WORLDS 1-10  [PAGE 1/2]", 0.38f,
                ZothPal.GD, new Color(0.20f, 0.95f, 1f, 1f), ZothPal.CORE);
            consoleActions.Add(new ConsoleAction
            {
                tab = 2,
                btn = warpPageBtn,
                onClick = () =>
                {
                    warpPage = (warpPage + 1) % 2;
                    PlaySfx3D(sfxClick, warpPageBtn.root.transform.position, 0.75f, 1.12f, 12f);
                    RefreshMenuLabels();
                }
            });

            warpBtns = new ZothUI.UiButton[10];
            float bw = 0.92f, bh = 0.118f, colGap = 0.07f, rowGap = 0.026f;
            float startY = 0.245f;

            for (int i = 0; i < 10; i++)
            {
                int slot = i;
                int col = i % 2, row = i / 2;
                float cx = (col == 0 ? -1f : 1f) * (bw * 0.5f + colGap * 0.5f);
                float cy = startY - row * (bh + rowGap);

                var btn = ZothUI.CreateButton(parent, "WarpSlot_" + i,
                    new Vector2(cx, cy), -0.012f, bw, bh, AllWarps[i, 1], 0.44f,
                    ZothPal.DG, new Color(0.20f, 0.95f, 1f, 1f), ZothPal.BONE);
                warpBtns[i] = btn;
                consoleActions.Add(new ConsoleAction
                {
                    tab = 2,
                    btn = btn,
                    onClick = () =>
                    {
                        int idx = warpPage * 10 + slot;
                        if (idx >= AllWarps.GetLength(0)) return;
                        string zid = AllWarps[idx, 0];
                        SetMenuOpen(false, true);
                        var rt = ZothRuntime.I;
                        ZothZone tz;
                        if (rt != null && rt.zones.TryGetValue(zid, out tz) && tz != null)
                        {
                            if (ZothPlayer.I != null) ZothPlayer.I.Travel(tz, tz.spawn, tz.spawnYaw);
                            else rt.SetZone(tz, tz.spawn, tz.spawnYaw, true);
                        }
                    }
                });
            }
        }

        // ---- TAB 3: FULL-SIZE ULTRA-CRISP HIGH-DPI VISUAL CONTROLS CARD ----
        void BuildControlsTab(Transform parent)
        {
            var crispSh = Shader.Find("QuestSuite/CrispUI");
            var ctlTex  = Resources.Load<Texture2D>("UI/ui_controls");
            if (crispSh != null && ctlTex != null)
            {
                var mc = new Material(crispSh);
                mc.SetTexture("_MainTex", ctlTex);
                mc.SetColor("_Color", Color.white);
                mc.SetColor("_Accent", new Color(0.18f, 0.92f, 1f, 1f));
                var cGo = new GameObject("ControlsBigCard");
                cGo.transform.SetParent(parent, false);
                cGo.transform.localPosition = new Vector3(0f, 0.00f, -0.014f);
                cGo.AddComponent<MeshFilter>().sharedMesh = BuildQuadUvMesh(1.22f, 0.94f);
                var cmr = cGo.AddComponent<MeshRenderer>();
                cmr.sharedMaterial = mc;
                cmr.shadowCastingMode = ShadowCastingMode.Off;
            }
            else
            {
                ZothUI.CreateText(parent, "CtlFallback",
                    "L-STICK: Move / Sprint (Click=Dash)   •   R-STICK: Turn (Click=Heal)\nA: Double Jump   •   B: Parry / Close   •   GRIP: Climb\nR-TRIGGER: Talk / Cast / Click Menu   •   X: Ability Deck   •   MENU: RPG Console",
                    new Vector3(0f, 0f, -0.014f), 1.85f, 0.72f, 0.50f, TextAlignmentOptions.Center, ZothPal.BONE, true, true, 0.34f);
            }
        }

        // ---- TAB 4: CHUNKY READABLE VR COMFORT, TEXT SCALE, AUDIO & THEME SETTINGS ----
        void BuildSettingsTab(Transform parent)
        {
            ZothUI.CreateText(parent, "SetHead", "VR COMFORT, TYPOGRAPHY & WORLD DISPLAY SETTINGS",
                new Vector3(0f, 0.37f, -0.014f), PanelWidth - 0.18f, 0.08f, 0.46f,
                TextAlignmentOptions.Center, ZothPal.GD, true, true, 0.32f);

            float bw = 0.92f, bh = 0.132f, colGap = 0.07f, rowGap = 0.036f;
            float leftX = -(bw * 0.5f + colGap * 0.5f);
            float rightX = (bw * 0.5f + colGap * 0.5f);
            float y0 = 0.225f, y1 = y0 - (bh + rowGap), y2 = y1 - (bh + rowGap);

            setVigBtn = ZothUI.CreateButton(parent, "SetVig", new Vector2(leftX, y0), -0.012f, bw, bh, "", 0.46f, ZothPal.DG, new Color(0.20f, 0.95f, 1f, 1f), ZothPal.BONE);
            setHeightBtn = ZothUI.CreateButton(parent, "SetHeight", new Vector2(rightX, y0), -0.012f, bw, bh, "", 0.46f, ZothPal.DG, new Color(0.20f, 0.95f, 1f, 1f), ZothPal.BONE);
            setAudioBtn = ZothUI.CreateButton(parent, "SetAudio", new Vector2(leftX, y1), -0.012f, bw, bh, "", 0.46f, ZothPal.DG, new Color(0.20f, 0.95f, 1f, 1f), ZothPal.BONE);
            setTextBtn = ZothUI.CreateButton(parent, "SetText", new Vector2(rightX, y1), -0.012f, bw, bh, "", 0.46f, ZothPal.GD, new Color(0.20f, 0.95f, 1f, 1f), ZothPal.CORE);
            setThemeBtn = ZothUI.CreateButton(parent, "SetTheme", new Vector2(leftX, y2), -0.012f, bw, bh, "", 0.46f, ZothPal.DG, new Color(0.20f, 0.95f, 1f, 1f), ZothPal.BONE);
            setIntroBtn = ZothUI.CreateButton(parent, "SetIntro", new Vector2(rightX, y2), -0.012f, bw, bh, "REPLAY INTRO CUTSCENE", 0.46f, ZothPal.DG, ZothPal.GD, ZothPal.BONE);
            setResetBtn = ZothUI.CreateButton(parent, "SetResetSave", new Vector2(0f, -0.355f), -0.012f, 1.08f, 0.105f, "RESET RPG SAVE PROGRESS", 0.42f, ZothPal.RED2, ZothPal.RED, ZothPal.BONE);

            consoleActions.Add(new ConsoleAction { tab = 4, btn = setVigBtn, onClick = () => {
                comfortMode = (comfortMode + 1) % 3;
                PlayerPrefs.SetInt(PrefVignette, comfortMode); PlayerPrefs.Save();
                PlaySfx3D(sfxClick, setVigBtn.root.transform.position, 0.75f, 0.95f + comfortMode * 0.12f, 12f);
                if (ZothRig.I != null) ZothRig.I.Flash("VIGNETTE: " + ComfortLabel());
                RefreshMenuLabels();
            }});
            consoleActions.Add(new ConsoleAction { tab = 4, btn = setHeightBtn, onClick = () => {
                seatedMode = !seatedMode;
                PlayerPrefs.SetInt(PrefSeated, seatedMode ? 1 : 0); PlayerPrefs.Save();
                ApplySeatedHeight(); PlaceMenuInFrontOfHead();
                PlaySfx3D(sfxBonus ?? sfxClick, setHeightBtn.root.transform.position, 0.75f, seatedMode ? 1.12f : 0.92f, 12f);
                if (ZothRig.I != null) ZothRig.I.Flash(seatedMode ? "HEIGHT: SEATED (+0.42m)" : "HEIGHT: STANDING");
                RefreshMenuLabels();
            }});
            consoleActions.Add(new ConsoleAction { tab = 4, btn = setAudioBtn, onClick = () => {
                audioMode = (audioMode + 1) % 3;
                PlayerPrefs.SetInt(PrefAudio, audioMode); PlayerPrefs.Save();
                ApplyAudioMode(true);
                if (ZothRig.I != null) ZothRig.I.Flash("AUDIO: " + AudioLabel());
                RefreshMenuLabels();
            }});
            consoleActions.Add(new ConsoleAction { tab = 4, btn = setTextBtn, onClick = () => {
                ZothUI.CycleTextScale();
                PlaySfx3D(sfxBonus ?? sfxClick, setTextBtn.root.transform.position, 0.78f, 1.15f, 12f);
                if (ZothRig.I != null) ZothRig.I.Flash("UI TEXT SIZE: " + ZothUI.TextScaleLabel);
                RefreshMenuLabels();
            }});
            consoleActions.Add(new ConsoleAction { tab = 4, btn = setThemeBtn, onClick = () => {
                if (ZothPlayer.I != null) ZothPlayer.I.CycleTheme();
                PlaySfx3D(sfxClick, setThemeBtn.root.transform.position, 0.75f, 1.10f, 12f);
                RefreshMenuLabels();
            }});
            consoleActions.Add(new ConsoleAction { tab = 4, btn = setIntroBtn, onClick = () => {
                SetMenuOpen(false, true);
                if (ZothCine.I != null) ZothCine.I.Play("intro");
            }});
            consoleActions.Add(new ConsoleAction { tab = 4, btn = setResetBtn, onClick = () => {
                if (!resetConfirmArmed)
                {
                    resetConfirmArmed = true;
                    PlaySfx3D(sfxClick, setResetBtn.root.transform.position, 0.78f, 0.85f, 12f);
                    RefreshMenuLabels();
                }
                else
                {
                    resetConfirmArmed = false;
                    if (ZothGame.I != null) ZothGame.I.ResetProgress();
                    PlaySfx3D(sfxClose ?? sfxClick, setResetBtn.root.transform.position, 0.85f, 0.75f, 12f);
                    RefreshMenuLabels();
                }
            }});
        }

        void SelectTab(int tabIdx)
        {
            activeTab = Mathf.Clamp(tabIdx, 0, tabPages.Length - 1);
            resetConfirmArmed = false;
            hoveredAction = -1;
            selectedAction = 0;
            for (int i = 0; i < tabPages.Length; i++)
                if (tabPages[i] != null) tabPages[i].SetActive(i == activeTab);
            RefreshMenuLabels();
        }

        void RefreshMenuLabels()
        {
            if (tabBtns == null) return;
            for (int i = 0; i < tabBtns.Length; i++)
                tabBtns[i].SetVisual(hoveredAction >= 0 && consoleActions[hoveredAction].btn == tabBtns[i], i == activeTab);

            var g = ZothGame.I;
            // Refresh Tab 0: Character Sheet
            if (charTitleT != null && g != null)
            {
                charTitleT.text = string.Format("1NC0GN30   •   LEVEL {0} CYBER-ALCHEMIST", g.level);
                charHpBar.SetFill(g.hp / Mathf.Max(1f, (float)g.maxHp));
                charXpBar.SetFill(g.xp / Mathf.Max(1f, (float)g.XpToNext));
                charStatsT.text = string.Format("HP {0}/{1}   •   XP {2}/{3}   •   ATK {4:F0}   •   DEF {5}   •   MAX EN {6}\n◆ {7} BITS   •   {8} KILLS   •   {9} PATCH KITS",
                    g.hp, g.maxHp, g.xp, g.XpToNext, g.EffectiveAtk, g.EffectiveDef, 30 + g.bonusEn, g.bits, g.kills, g.patchKits);
                if (charSkillPtsT != null)
                {
                    charSkillPtsT.text = g.skillPoints > 0
                        ? string.Format("<color=#FBBF24>SKILL POINTS AVAILABLE: {0}</color>  (CLICK ANY STAT TO UPGRADE!)", g.skillPoints)
                        : "SKILL POINTS: 0  (DEFEAT ENEMIES & COLLECT DATA-SHARDS TO LEVEL UP)";
                }
                if (skillUpBtns != null)
                {
                    bool hasPts = g.skillPoints > 0;
                    for (int i = 0; i < skillUpBtns.Length; i++)
                        skillUpBtns[i].idleAccent = hasPts ? ZothPal.GD : ZothPal.DDG;
                }
                charStyleDescT.text = "ACTIVE SUIT:  " + ZothUI.CurrentArmor.desc;

                string gear = "RELICS: ";
                if (g.hasLantern) gear += "[FOXFIRE LANTERN] ";
                if (g.hasRuneblade) gear += "[RUNEBLADE] ";
                if (g.hasKeycapRing) gear += "[KEYCAP RING] ";
                if (g.hasHoodV2) gear += "[HOOD v2] ";
                if (g.quorumUnlocked) gear += "[QUORUM] ";
                if (gear == "RELICS: ") gear = "RELICS: Explore & visit Pixel-Neko to upgrade gear!";
                charGearT.text = gear;
                patchKitBtn.label.text = string.Format("USE PATCH KIT ({0})", g.patchKits);
            }
            if (armorStyleBtns != null)
            {
                for (int i = 0; i < armorStyleBtns.Length; i++)
                    armorStyleBtns[i].SetVisual(hoveredAction >= 0 && consoleActions[hoveredAction].btn == armorStyleBtns[i], i == ZothUI.ArmorStyleIndex);
            }

            // Refresh Tab 1: Quests & Crew Portraits
            if (questTitleT != null && g != null)
            {
                questTitleT.text = g.ActiveQuestTitle;
                questStepT.text = g.ActiveQuestStep;
                int shards = ZothRelics.I != null ? ZothRelics.I.TotalCollected : 0;
                questLogT.text = string.Format("ACT I [{0}]  •  FOXFIRE [{1}]  •  MIRROR [{2}]  •  CHORUS [{3}]  •  SHARDS: {4}  •  R-GRIP: BLADE / L-GRIP: SHIELD",
                    g.q1 >= 4 ? "DONE" : "ACTIVE", g.q2 >= 4 ? "DONE" : (g.q2 >= 0 ? "ACTIVE" : "LOCKED"),
                    g.q3 >= 3 ? "DONE" : (g.q3 >= 0 ? "ACTIVE" : "LOCKED"), g.q4 >= 3 ? "DONE" : (g.q4 >= 0 ? "ACTIVE" : "LOCKED"), shards);

                for (int i = 0; i < 3; i++)
                {
                    if (i < g.crew.Count)
                    {
                        string cid = g.crew[i];
                        Texture2D pt = ZothUI.LoadPortrait(cid);
                        if (pt != null && crewPortMats[i] != null) { crewPortMats[i].mainTexture = pt; crewPortMrs[i].enabled = true; }
                        else if (crewPortMrs[i] != null) crewPortMrs[i].enabled = false;
                        crewNameTs[i].text = string.Format("<color=#FBBF24>{0}</color>\n<size=78%><color=#38E8FF>{1}</color></size>\n+16% ATK & DRONE",
                            ZothCine.LabelOf(cid).ToUpperInvariant(), ZothUI.RoleOf(cid));
                    }
                    else
                    {
                        if (crewPortMrs[i] != null) crewPortMrs[i].enabled = false;
                        crewNameTs[i].text = "<color=#94A3B8>OPEN CREW SLOT</color>\n<size=78%>Talk to Vigil, Kitsune, Ignis, or Kai to recruit!</size>";
                    }
                }
            }

            // Refresh Tab 2: Fast Travel 20-world paging labels
            if (warpPageBtn != null)
                warpPageBtn.label.text = warpPage == 0 ? "WORLDS 1-10  [NEXT 10 >]" : "WORLDS 11-20  [< PREV 10]";
            if (warpBtns != null)
            {
                string curZ = (ZothRuntime.I != null && ZothRuntime.I.current != null) ? ZothRuntime.I.current.id : "";
                for (int i = 0; i < warpBtns.Length; i++)
                {
                    int idx = warpPage * 10 + i;
                    bool valid = idx < AllWarps.GetLength(0);
                    warpBtns[i].root.SetActive(valid);
                    if (!valid) continue;
                    bool here = AllWarps[idx, 0] == curZ;
                    warpBtns[i].label.text = here ? ("★ " + AllWarps[idx, 1]) : AllWarps[idx, 1];
                    warpBtns[i].idleAccent = here ? ZothPal.GD : ZothPal.DG;
                }
            }

            // Refresh Tab 4: Settings Labels
            if (setVigBtn != null) setVigBtn.label.text = "COMFORT VIGNETTE:  [" + ComfortLabel() + "]";
            if (setHeightBtn != null) setHeightBtn.label.text = "HEIGHT MODE:  [" + (seatedMode ? "SEATED +0.42m" : "STANDING") + "]";
            if (setAudioBtn != null) setAudioBtn.label.text = "AUDIO OUTPUT:  [" + AudioLabel() + "]";
            if (setTextBtn != null) setTextBtn.label.text = "UI TEXT SIZE:  [" + ZothUI.TextScaleLabel + "]";
            if (setThemeBtn != null) setThemeBtn.label.text = "WORLD THEME:  [" + ZothPal.ThemeName(ZothPal.ThemeIndex).ToUpperInvariant() + "]";
            if (setResetBtn != null) setResetBtn.label.text = resetConfirmArmed ? "CONFIRM WIPE? CLICK AGAIN TO RESET SAVE" : "RESET RPG SAVE PROGRESS  (AUTO-SAVES)";

            // Highlight active / hovered action buttons cleanly
            for (int i = 0; i < consoleActions.Count; i++)
            {
                var ca = consoleActions[i];
                if (ca.tab >= 0 && ca.tab != activeTab) continue;
                bool isTabBtn = ca.tab == -1 && ca.btn != resumeBtn;
                if (isTabBtn) continue;
                bool isArmorBtn = ca.tab == 0 && System.Array.IndexOf(armorStyleBtns, ca.btn) >= 0;
                if (isArmorBtn) continue;
                bool hov = i == hoveredAction;
                bool sel = hoveredAction < 0 && i == selectedAction;
                ca.btn.SetVisual(hov, sel);
            }
        }

        void SetMenuOpen(bool open, bool playSfx)
        {
            if (menuRoot == null) return;
            menuOpen = open;
            menuRoot.SetActive(open);
            if (menuLaser != null) menuLaser.enabled = false;
            if (menuCursor != null) menuCursor.gameObject.SetActive(false);

            if (open)
            {
                PlaceMenuInFrontOfHead();
                hoveredAction = -1;
                RebuildHeroHologram();
                RefreshMenuLabels();
                if (playSfx)
                {
                    PlaySfx3D(sfxOpen, menuRoot.transform.position, 0.78f, 1.0f, 14f);
                    ZothHaptics.PulseLeft(0.24f, 0.045f);
                }
            }
            else if (playSfx)
            {
                PlaySfx3D(sfxClose, menuRoot.transform.position, 0.72f, 1.0f, 14f);
                ZothHaptics.PulseLeft(0.18f, 0.035f);
            }
        }

        void PlaceMenuInFrontOfHead()
        {
            Transform head = (ZothRuntime.I != null && ZothRuntime.I.head != null)
                ? ZothRuntime.I.head
                : (mainCam != null ? mainCam.transform : null);
            if (head == null || menuRoot == null) return;

            Vector3 fwd = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();

            Vector3 pos = head.position + fwd * 1.48f + Vector3.up * -0.06f;
            menuRoot.transform.position = pos;
            Vector3 lookDir = pos - head.position;
            lookDir.y *= 0.20f;
            if (lookDir.sqrMagnitude > 0.0001f)
                menuRoot.transform.rotation = Quaternion.LookRotation(lookDir.normalized, Vector3.up);
        }

        // =====================================================================
        // 4. Main Update Loop
        // =====================================================================
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (dt <= 0f) return;

            RefreshDevices();
            EnsureV7SkyboxDome();
            if (v7SkyDome != null && mainCam != null) v7SkyDome.position = mainCam.transform.position;
            // Soft warm-gold heroic fill light moving gently with player so nearby 3D RPG characters & hero hologram catch rich PBR specular!
            if (mainCam != null)
            {
                Vector3 lp = mainCam.transform.position + mainCam.transform.forward * 0.45f + Vector3.up * 0.55f;
                Shader.SetGlobalVector("_QPointPos", new Vector4(lp.x, lp.y, lp.z, 2.2f));
                Shader.SetGlobalColor("_QPointCol", new Color(1.0f, 0.88f, 0.68f, 1f));
            }
            AlignSeatedHands();
            UpdateComfortVignette(dt);
            UpdateMenuInput();
            UpdateHubAccents(dt);
            UpdateParkourTactilePolish(dt);
        }

        void RefreshDevices()
        {
            if (Time.unscaledTime - devRefreshT < 1.2f && devL.isValid && devR.isValid) return;
            devRefreshT = Time.unscaledTime;
            devL = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            devR = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        }

        static bool Btn(InputDevice d, InputFeatureUsage<bool> u)
        {
            bool v = false;
            if (d.isValid) d.TryGetFeatureValue(u, out v);
            return v;
        }

        static float Axis(InputDevice d, InputFeatureUsage<float> u)
        {
            float v = 0f;
            if (d.isValid) d.TryGetFeatureValue(u, out v);
            return v;
        }

        static Vector2 Stick(InputDevice d)
        {
            Vector2 v = Vector2.zero;
            if (d.isValid) d.TryGetFeatureValue(CommonUsages.primary2DAxis, out v);
            return v;
        }

        void UpdateMenuInput()
        {
            bool cinePlaying = ZothCine.I != null && ZothCine.I.Playing;
            bool dlgOpen = ZothGame.I != null && ZothGame.I.IsDialogueOpen;

            if ((cinePlaying || dlgOpen) && menuOpen)
            {
                SetMenuOpen(false, false);
                return;
            }

            bool menuBtn = Btn(devL, CommonUsages.menuButton);
            bool kMenu = false, kUp = false, kDown = false, kConfirm = false;
            if (desktopInputOk)
            {
                try
                {
                    kMenu = Input.GetKeyDown(KeyCode.Tab);
                    if (menuOpen)
                    {
                        kUp = Input.GetKeyDown(KeyCode.UpArrow);
                        kDown = Input.GetKeyDown(KeyCode.DownArrow);
                        kConfirm = Input.GetKeyDown(KeyCode.Return);
                    }
                }
                catch { desktopInputOk = false; }
            }

            if (((menuBtn && !prevMenuBtn) || kMenu) && !cinePlaying && !dlgOpen)
            {
                SetMenuOpen(!menuOpen, true);
            }
            prevMenuBtn = menuBtn;

            if (!menuOpen || menuRoot == null) return;

            // Smoothly rotate the live 3D Hero Hologram on the Character Sheet turntable!
            if (activeTab == 0 && heroHoloStage != null)
                heroHoloStage.Rotate(0f, 32f * Time.deltaTime, 0f, Space.Self);

            // Auto-close if player walks far away from the floating console
            Vector3 headPos = GetHeadPos();
            if (Vector3.Distance(headPos, menuRoot.transform.position) > 5.0f)
            {
                SetMenuOpen(false, true);
                return;
            }

            // Laser pointer raycast from Right Hand (fallback Left Hand) onto the RPG Console plane
            Transform ptr = (ZothRig.I != null && ZothRig.I.HandR != null)
                ? ZothRig.I.HandR
                : (ZothRig.I != null ? ZothRig.I.HandL : null);

            int newHover = -1;
            if (ptr != null && menuLaser != null)
            {
                Vector3 rayOrig = ptr.position;
                Vector3 rayDir  = ptr.forward;
                Plane panelPlane = new Plane(-menuRoot.transform.forward, menuRoot.transform.position);
                float enter;
                if (panelPlane.Raycast(new Ray(rayOrig, rayDir), out enter) && enter > 0.05f && enter < 5.5f)
                {
                    Vector3 worldHit = rayOrig + rayDir * enter;
                    Vector3 localHit = menuRoot.transform.InverseTransformPoint(worldHit);

                    if (Mathf.Abs(localHit.x) <= PanelWidth * 0.56f && Mathf.Abs(localHit.y) <= PanelHeight * 0.56f)
                    {
                        menuLaser.enabled = true;
                        menuLaser.SetPosition(0, rayOrig);
                        menuLaser.SetPosition(1, worldHit);
                        if (menuCursor != null)
                        {
                            menuCursor.gameObject.SetActive(true);
                            menuCursor.localPosition = new Vector3(localHit.x, localHit.y, -0.022f);
                        }

                        Vector2 pt = new Vector2(localHit.x, localHit.y);
                        for (int i = 0; i < consoleActions.Count; i++)
                        {
                            var ca = consoleActions[i];
                            if (ca.tab >= 0 && ca.tab != activeTab) continue;
                            if (ca.btn != null && ca.btn.localRect.Contains(pt))
                            {
                                newHover = i;
                                break;
                            }
                        }
                    }
                    else
                    {
                        menuLaser.enabled = false;
                        if (menuCursor != null) menuCursor.gameObject.SetActive(false);
                    }
                }
                else
                {
                    menuLaser.enabled = false;
                    if (menuCursor != null) menuCursor.gameObject.SetActive(false);
                }
            }

            if (newHover != hoveredAction)
            {
                hoveredAction = newHover;
                if (hoveredAction >= 0)
                {
                    selectedAction = hoveredAction;
                    PlaySfx3D(sfxClick, consoleActions[hoveredAction].btn.root.transform.position, 0.35f, 1.32f, 10f);
                    ZothHaptics.PulseRight(0.08f, 0.02f);
                }
                RefreshMenuLabels();
            }

            // Stick navigation fallback: Horizontal switches tabs, Vertical cycles active buttons
            Vector2 ls = Stick(devL);
            Vector2 rs = Stick(devR);
            Vector2 st = rs.sqrMagnitude > ls.sqrMagnitude ? rs : ls;
            bool stickStep = Mathf.Abs(st.y) > 0.62f || Mathf.Abs(st.x) > 0.68f;
            if ((stickStep && !prevStickStep) || kUp || kDown)
            {
                if (!kUp && !kDown && Mathf.Abs(st.x) > Mathf.Abs(st.y))
                {
                    int nextTab = (activeTab + (st.x > 0f ? 1 : -1) + tabPages.Length) % tabPages.Length;
                    SelectTab(nextTab);
                    PlaySfx3D(sfxClick, menuRoot.transform.position, 0.45f, 1.25f, 10f);
                    ZothHaptics.PulseLeft(0.10f, 0.025f);
                }
                else
                {
                    int dir = (kDown || st.y < -0.5f) ? 1 : -1;
                    for (int tries = 0; tries < consoleActions.Count; tries++)
                    {
                        selectedAction = (selectedAction + dir + consoleActions.Count) % consoleActions.Count;
                        if (consoleActions[selectedAction].tab < 0 || consoleActions[selectedAction].tab == activeTab) break;
                    }
                    hoveredAction = -1;
                    PlaySfx3D(sfxClick, menuRoot.transform.position, 0.42f, 1.20f, 10f);
                    ZothHaptics.PulseLeft(0.09f, 0.02f);
                    RefreshMenuLabels();
                }
            }
            prevStickStep = stickStep;

            bool trig = Btn(devR, CommonUsages.triggerButton) || Axis(devR, CommonUsages.trigger) > 0.72f
                     || Btn(devL, CommonUsages.triggerButton) || Axis(devL, CommonUsages.trigger) > 0.72f;
            bool btnA = Btn(devR, CommonUsages.primaryButton);
            bool btnB = Btn(devR, CommonUsages.secondaryButton);

            if (btnB && !prevBtnB)
            {
                SetMenuOpen(false, true);
            }
            else if ((trig && !prevTrig) || (btnA && !prevBtnA) || kConfirm)
            {
                int target = hoveredAction >= 0 ? hoveredAction : selectedAction;
                if (target >= 0 && target < consoleActions.Count)
                {
                    var ca = consoleActions[target];
                    if (ca.tab < 0 || ca.tab == activeTab)
                    {
                        ZothHaptics.PulseRight(0.22f, 0.04f);
                        if (ca.onClick != null) ca.onClick();
                    }
                }
            }

            prevTrig = trig;
            prevBtnA = btnA;
            prevBtnB = btnB;
        }

        // =====================================================================
        // 5. Curated CC0 & Photogrammetry v5.0 Living Cyber-Metropolis Hub Systems
        // =====================================================================
        void EnsureHubAccents()
        {
            var rt = ZothRuntime.I;
            if (rt == null || !rt.zones.ContainsKey("hub")) return;
            ZothZone hub = rt.zones["hub"];
            if (hub == null || hub.root == null) return;

            // Respawn cleanly if theme rebuild destroyed the old hub root
            if (hubAccentsRoot != null && hubAccentsTheme == ZothPal.ThemeIndex) return;

            if (hubAccentsRoot != null) Destroy(hubAccentsRoot);
            drones.Clear();
            kiosks.Clear();
            beacons.Clear();
            monuments.Clear();
            canisters.Clear();
            cruisers.Clear();
            searchlights.Clear();
            jumpPads.Clear();
            matCache.Clear();

            hubAccentsTheme = ZothPal.ThemeIndex;
            hubAccentsRoot = new GameObject("ZothV5_HubLivingMetropolis");
            hubAccentsRoot.transform.SetParent(hub.root.transform, false);
            hubAccentsRoot.transform.localPosition = Vector3.zero;

            EnsureV5SharedMeshes();

            Color accent = ZothPal.Accent;
            Color cyan   = new Color(0.14f, 0.90f, 1.0f, 1f);

            // 1. Patrolling Skyway Sentinel Drones (drone_gun) orbiting overhead (zero ground collision)
            SpawnSentinelDrones(hubAccentsRoot.transform, accent, cyan);

            // 2. Glowing Cyber Kiosks (scifi_console) on Poly Haven ORM plinths + ShadowBlob
            SpawnCyberKiosks(hubAccentsRoot.transform, accent, cyan);

            // 3. Tactical Supply Caches (scifi_crate) framing concourse depots + ShadowBlob
            SpawnSupplyCaches(hubAccentsRoot.transform, accent, cyan);

            // 4. Neon Pylons (stage_light) framing the plaza perimeter & north avenue + ShadowBlob
            SpawnNeonPylons(hubAccentsRoot.transform, accent, cyan);

            // 5. Rooftop Communications Towers (stage_antenna) mounted flush on actual Hub skyscrapers
            SpawnRooftopAntennas(hub, hubAccentsRoot.transform, accent, cyan);

            // 6. v5.0 Photogrammetry Cyber-Cathedral Monuments (ph_gothic_statue & ph_marble_bust)
            SpawnCyberMonuments(hubAccentsRoot.transform, accent, cyan);

            // 7. v5.0 Animated Cyber-Hydro Reflecting Basins (QuestSuite/Water)
            SpawnCyberWaterBasins(hubAccentsRoot.transform, accent, cyan);

            // 8. v5.0 8 Interactive Destructible ph_barrel_red Energy Canisters + ph_ammo_box/ph_wooden_crate Relic Caches
            SpawnDestructibleCanisters(hubAccentsRoot.transform, accent, cyan);

            // 9. v5.0 16 Animated Cyber-Skyway Hover-Traffic Cruisers (cyan westbound, gold/magenta eastbound)
            SpawnSkywayTraffic(hubAccentsRoot.transform, accent, cyan);

            // 10. v5.0 4 Sweeping Volumetric Skyline Searchlight Beams (QuestSuite/HoloGlass)
            SpawnSkylineSearchlights(hub, hubAccentsRoot.transform, accent, cyan);

            // 11. v5.0 4 Glowing Interactive Cyber Jump-Pads chaining into Grapple & Parkour Flow
            SpawnCyberJumpPads(hubAccentsRoot.transform, accent, cyan);

            Debug.Log("[ZothV5] Spawned Hub Living Cyber-Metropolis (theme=" + ZothPal.ThemeName(hubAccentsTheme)
                + ", drones=" + drones.Count
                + ", kiosks=" + kiosks.Count
                + ", monuments=" + monuments.Count
                + ", canisters=" + canisters.Count
                + ", cruisers=" + cruisers.Count
                + ", searchlights=" + searchlights.Count
                + ", jumpPads=" + jumpPads.Count + ")");
        }

        void SpawnSentinelDrones(Transform parent, Color accent, Color cyan)
        {
            Mesh mesh = LoadModelMesh("drone_gun");
            if (mesh == null) return;

            Material mat = CreatePropMaterial("drone_gun",
                new Color(0.84f, 0.90f, 0.98f, 1f),
                accent, cyan,
                new Color(0.08f, 0.36f, 0.44f, 1f), 3.6f, 0.34f, 0.72f);

            float[] radii = { 15.0f, 20.5f, 25.5f, 31.0f };
            float[] alts  = { 10.5f, 13.4f, 16.2f, 19.0f };
            float[] spds  = {  0.24f, -0.19f, 0.16f, -0.14f };

            for (int i = 0; i < radii.Length; i++)
            {
                var root = new GameObject("V4_SentinelDrone_" + i);
                root.transform.SetParent(parent, false);

                float phase = i * 1.5707f + 0.45f;
                Vector3 p = new Vector3(Mathf.Cos(phase) * radii[i], alts[i], Mathf.Sin(phase) * radii[i]);
                root.transform.localPosition = p;

                var body = AttachMeshChild(root.transform, "Mesh", mesh, mat, Vector3.zero, Quaternion.identity, Vector3.one * 2.35f);

                // Downward holographic scanner cone (subtle cyan/gold wireframe)
                var coneGo = new GameObject("ScanCone");
                coneGo.transform.SetParent(body.transform, false);
                var lb = new LineBuf();
                Color scanCol = (i % 2 == 0) ? ZothPal.Scale(cyan, 0.55f) : ZothPal.Scale(accent, 0.55f);
                for (int s = 0; s < 4; s++)
                {
                    float a = s * Mathf.PI * 0.5f;
                    lb.Add(0f, -0.14f, 0f, Mathf.Cos(a) * 0.55f, -1.85f, Mathf.Sin(a) * 0.55f, scanCol);
                }
                var ring = new List<float>();
                ZothGeo.Ring(ring, 0f, -1.85f, 0f, 0.55f, 16, 2, 'y');
                lb.AddFlat(ring, scanCol);
                coneGo.AddComponent<MeshFilter>().sharedMesh = lb.Build("V4DroneCone_" + i);
                var cmr = coneGo.AddComponent<MeshRenderer>();
                cmr.sharedMaterial = ZothMat.Lines("V4DroneConeMat_" + i, Color.white, 1.1f, 6f, 95f, 0.35f);
                cmr.shadowCastingMode = ShadowCastingMode.Off;
                cmr.receiveShadows = false;

                // GPU thruster spark trail
                AttachAmbientParticles(root.transform, "ThrusterSparks",
                    new Vector3(0f, 0f, -0.85f),
                    i % 2 == 0 ? cyan : accent,
                    8f, 0.45f, 0.14f, 0.18f, -0.35f);

                drones.Add(new DroneAgent
                {
                    root = root.transform,
                    radius = radii[i],
                    altitude = alts[i],
                    speed = spds[i],
                    phase = phase,
                    bobAmp = 0.55f + (i % 2) * 0.25f,
                    bobFreq = 1.1f + i * 0.22f,
                    lastPos = p
                });
            }
        }

        void SpawnCyberKiosks(Transform parent, Color accent, Color cyan)
        {
            Mesh mesh = LoadModelMesh("scifi_console");
            if (mesh == null) return;

            Material plinthMat = CreatePolyHavenConcreteMaterial(accent, cyan);

            // 4 perimeter kiosks clearly outside all walkways, portals, save terminal, and Hub NPCs
            Vector3[] positions =
            {
                new Vector3(-10.5f, 0f, 12.5f), // NW Plaza Perimeter (visible right from spawn)
                new Vector3( 10.5f, 0f, 12.5f), // NE Plaza Perimeter
                new Vector3(-12.5f, 0f, 26.0f), // North Concourse West Flank
                new Vector3( 12.5f, 0f, 26.0f), // North Concourse East Flank
            };
            float[] yaws = { 138f, -138f, 108f, -108f };

            for (int i = 0; i < positions.Length; i++)
            {
                var root = new GameObject("V4_CyberKiosk_" + i);
                root.transform.SetParent(parent, false);
                root.transform.localPosition = positions[i];
                root.transform.localRotation = Quaternion.Euler(0f, yaws[i], 0f);

                // Poly Haven ORM worn-concrete base plinth + grounded ShadowBlob
                SpawnContactShadow(root.transform, Vector3.zero, 2.55f, 0.54f);
                SpawnConcretePlinth(root.transform, plinthMat, 1.65f, 0.14f, 1.35f);

                // Dedicated material per kiosk so proximity pulse glows individually
                Material kMat = CreatePropMaterial("scifi_console",
                    new Color(0.86f, 0.90f, 0.96f, 1f),
                    accent, cyan,
                    new Color(0.08f, 0.42f, 0.50f, 1f), 2.4f, 0.36f, 0.58f, true);

                AttachMeshChild(root.transform, "Console", mesh, kMat,
                    new Vector3(0f, 0.14f, 0f), Quaternion.identity, Vector3.one * 1.85f);

                // Floating holographic status ring above kiosk
                var holoGo = new GameObject("HoloRing");
                holoGo.transform.SetParent(root.transform, false);
                holoGo.transform.localPosition = new Vector3(0f, 2.38f, 0f);
                var lb = new LineBuf();
                var rPts = new List<float>();
                ZothGeo.Ring(rPts, 0f, 0f, 0f, 0.42f, 24, 2, 'y');
                lb.AddFlat(rPts, i % 2 == 0 ? cyan : accent);
                holoGo.AddComponent<MeshFilter>().sharedMesh = lb.Build("V4KioskHolo_" + i);
                var hmr = holoGo.AddComponent<MeshRenderer>();
                hmr.sharedMaterial = ZothMat.Lines("V4KioskHoloMat_" + i, Color.white, 1.35f, 6f, 75f, 0.2f);
                hmr.shadowCastingMode = ShadowCastingMode.Off;
                hmr.receiveShadows = false;

                var motes = AttachAmbientParticles(root.transform, "DataMotes",
                    new Vector3(0f, 1.45f, 0.15f),
                    i % 2 == 0 ? cyan : accent,
                    6f, 1.15f, 0.07f, 0.32f, 0.45f);

                kiosks.Add(new KioskNode
                {
                    root = root.transform,
                    mat = kMat,
                    holoRing = holoGo.transform,
                    motes = motes,
                    pingCd = 0f
                });
            }
        }

        void SpawnSupplyCaches(Transform parent, Color accent, Color cyan)
        {
            Mesh mesh = LoadModelMesh("scifi_crate");
            if (mesh == null) return;

            Material mat = CreatePropMaterial("scifi_crate",
                new Color(0.84f, 0.86f, 0.90f, 1f),
                accent, cyan,
                new Color(0.18f, 0.12f, 0.03f, 1f), 1.6f, 0.48f, 0.46f);

            // Cleanly outside all walkways, portals, and NPCs
            Vector4[] specs =
            {
                new Vector4(-14.5f, 16.5f,  22f, 1.18f),
                new Vector4(-15.8f, 15.2f, -14f, 0.96f),
                new Vector4( 14.5f, 16.5f, -26f, 1.18f),
                new Vector4( 15.8f, 15.2f,  18f, 0.96f),
                new Vector4(-11.5f,-11.5f,  42f, 1.12f),
                new Vector4(-15.0f, 34.0f,  15f, 1.22f),
                new Vector4( 15.0f, 34.0f, -15f, 1.22f),
            };

            for (int i = 0; i < specs.Length; i++)
            {
                Vector3 cPos = new Vector3(specs[i].x, 0f, specs[i].y);
                SpawnContactShadow(parent, cPos, 1.65f * specs[i].w, 0.50f);
                AttachMeshChild(parent, "V4_SupplyCrate_" + i, mesh, mat,
                    cPos,
                    Quaternion.Euler(0f, specs[i].z, 0f),
                    Vector3.one * specs[i].w);
            }
        }

        void SpawnNeonPylons(Transform parent, Color accent, Color cyan)
        {
            Mesh mesh = LoadModelMesh("stage_light");
            if (mesh == null) return;

            Material plinthMat = CreatePolyHavenConcreteMaterial(accent, cyan);

            Vector3[] positions =
            {
                // 4 Inner Plaza Perimeter Corners (well clear of walkways & NPCs)
                new Vector3(-10.5f, 0f,  9.5f),
                new Vector3( 10.5f, 0f,  9.5f),
                new Vector3(-10.5f, 0f, -9.5f),
                new Vector3( 10.5f, 0f, -9.5f),
                // 4 North Concourse Avenue Framing Pylons (well outside x=[-3,3] walkway)
                new Vector3( -9.0f, 0f, 20.0f),
                new Vector3(  9.0f, 0f, 20.0f),
                new Vector3( -9.0f, 0f, 36.0f),
                new Vector3(  9.0f, 0f, 36.0f),
            };

            for (int i = 0; i < positions.Length; i++)
            {
                bool isCyan = (i % 2 == 1);
                Color glowCol = isCyan ? cyan : accent;

                var root = new GameObject("V4_NeonPylon_" + i);
                root.transform.SetParent(parent, false);
                root.transform.localPosition = positions[i];
                // Face inward toward central X axis
                float yaw = positions[i].x < 0f ? 90f : -90f;
                root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);

                SpawnContactShadow(root.transform, Vector3.zero, 1.85f, 0.52f);
                SpawnConcretePlinth(root.transform, plinthMat, 1.05f, 0.12f, 1.05f);

                Material pMat = CreatePropMaterial("stage_light",
                    new Color(0.88f, 0.90f, 0.94f, 1f),
                    accent, cyan,
                    glowCol * 0.42f, 2.2f + (i % 3) * 0.4f, 0.30f, 0.68f, true);

                AttachMeshChild(root.transform, "Pylon", mesh, pMat,
                    new Vector3(0f, 0.12f, 0f), Quaternion.identity, Vector3.one * 3.65f);

                // Luminous halo ring at pylon crown
                var haloGo = new GameObject("PylonHalo");
                haloGo.transform.SetParent(root.transform, false);
                haloGo.transform.localPosition = new Vector3(0f, 3.85f, 0f);
                var lb = new LineBuf();
                var rPts = new List<float>();
                ZothGeo.Ring(rPts, 0f, 0f, 0f, 0.36f, 20, 1, 'y');
                lb.AddFlat(rPts, glowCol);
                lb.Add(0f, -0.25f, 0f, 0f, 0.85f, 0f, glowCol);
                haloGo.AddComponent<MeshFilter>().sharedMesh = lb.Build("V4PylonHalo_" + i);
                var hmr = haloGo.AddComponent<MeshRenderer>();
                hmr.sharedMaterial = ZothMat.Lines("V4PylonHaloMat_" + i, Color.white, 1.45f, 6f, 95f, 0.25f);
                hmr.shadowCastingMode = ShadowCastingMode.Off;
                hmr.receiveShadows = false;

                if (i < 4)
                {
                    AttachAmbientParticles(root.transform, "PylonMotes",
                        new Vector3(0f, 3.6f, 0f), glowCol,
                        4.5f, 1.5f, 0.08f, 0.35f, 0.55f);
                }

                beacons.Add(new BeaconNode
                {
                    halo = haloGo.transform,
                    mat = pMat,
                    phase = i * 0.85f,
                    baseCol = glowCol
                });
            }
        }

        void SpawnRooftopAntennas(ZothZone hub, Transform parent, Color accent, Color cyan)
        {
            Mesh mesh = LoadModelMesh("stage_antenna");
            if (mesh == null) return;

            Material mat = CreatePropMaterial("stage_antenna",
                new Color(0.86f, 0.90f, 0.96f, 1f),
                accent, cyan,
                new Color(0.28f, 0.18f, 0.04f, 1f), 1.8f, 0.32f, 0.78f);

            var chosen = new List<Vector3>();
            if (hub.col != null)
            {
                for (int i = 0; i < hub.col.Count && chosen.Count < 8; i++)
                {
                    var c = hub.col[i];
                    if (c.circle || c.height < 7.5f) continue;

                    float cx = (c.x0 + c.x1) * 0.5f;
                    float cz = (c.z0 + c.z1) * 0.5f;
                    float distSq = cx * cx + cz * cz;
                    if (distSq < 180f || distSq > 2600f) continue;

                    bool tooClose = false;
                    for (int k = 0; k < chosen.Count; k++)
                    {
                        float dx = chosen[k].x - cx;
                        float dz = chosen[k].z - cz;
                        if (dx * dx + dz * dz < 196f) { tooClose = true; break; }
                    }
                    if (tooClose) continue;

                    chosen.Add(new Vector3(cx, c.height, cz));
                }
            }

            // Ensure two perimeter north-skyline relay towers frame the concourse horizon
            chosen.Add(new Vector3(-26f, 0f, 40f));
            chosen.Add(new Vector3( 26f, 0f, 40f));

            for (int i = 0; i < chosen.Count; i++)
            {
                Vector3 pos = chosen[i];
                float scale = pos.y > 0.5f ? (5.5f + (i % 3) * 1.1f) : 8.5f;

                var root = new GameObject("V4_RooftopAntenna_" + i);
                root.transform.SetParent(parent, false);
                root.transform.localPosition = pos;
                root.transform.localRotation = Quaternion.Euler(0f, i * 47f, 0f);

                AttachMeshChild(root.transform, "Spire", mesh, mat,
                    Vector3.zero, Quaternion.identity, Vector3.one * scale);

                // Signal beacon ring at top of antenna spire
                var tip = new GameObject("SignalBeacon");
                tip.transform.SetParent(root.transform, false);
                tip.transform.localPosition = new Vector3(0f, scale * 0.98f, 0f);
                var lb = new LineBuf();
                var rPts = new List<float>();
                Color bCol = (i % 3 == 0) ? ZothPal.RED : (i % 2 == 0 ? cyan : accent);
                ZothGeo.Ring(rPts, 0f, 0f, 0f, 0.65f, 18, 2, 'y');
                lb.AddFlat(rPts, bCol);
                tip.AddComponent<MeshFilter>().sharedMesh = lb.Build("V4AntennaTip_" + i);
                var tmr = tip.AddComponent<MeshRenderer>();
                tmr.sharedMaterial = ZothMat.Lines("V4AntennaTipMat_" + i, Color.white, 1.55f, 10f, 140f, 0.45f);
                tmr.shadowCastingMode = ShadowCastingMode.Off;
                tmr.receiveShadows = false;

                beacons.Add(new BeaconNode
                {
                    halo = tip.transform,
                    mat = null,
                    phase = i * 1.1f,
                    baseCol = bCol
                });
            }
        }

        void SpawnConcretePlinth(Transform parent, Material plinthMat, float w, float h, float d)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "ConcretePlinth";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
            go.transform.localScale = new Vector3(w, h, d);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = plinthMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.allowOcclusionWhenDynamic = false;
        }

        void EnsureV7SkyboxDome()
        {
            if (v7SkyDome != null) return;
            var skyTex = Resources.Load<Texture2D>("Textures/worldofzoth_skybox_360");
            var skySh  = Shader.Find("QuestSuite/Skybox360");
            if (skyTex == null || skySh == null) return;
            skyTex.wrapMode = TextureWrapMode.Repeat;
            skyTex.anisoLevel = 8;
            var mat = new Material(skySh);
            mat.SetTexture("_MainTex", skyTex);
            mat.SetColor("_Tint", new Color(0.98f, 0.96f, 0.94f, 1f));
            mat.SetFloat("_Exposure", 1.12f);
            mat.SetFloat("_RotSpeed", 0.0025f);
            v7SkyMat = mat;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "V7_CyberAlchemistSkybox360";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.localScale = Vector3.one * 340f;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.allowOcclusionWhenDynamic = false;
            DontDestroyOnLoad(go);
            v7SkyDome = go.transform;
        }

        // =====================================================================
        // 5b. v5.0 Photogrammetry Cyber-Cathedral Monuments (ph_gothic_statue & ph_marble_bust)
        // =====================================================================
        void SpawnCyberMonuments(Transform parent, Color accent, Color cyan)
        {
            // v7.0 Towering Cyber-Alchemist Cathedral God-Ray Light Shafts!
            var raySh = Shader.Find("QuestSuite/GodRay");
            Mesh rayMesh = LoadModelMesh("godray_shaft");
            if (raySh != null && rayMesh != null)
            {
                Vector3[] rPos = {
                    new Vector3(-8.5f, 14.5f, 18.0f),
                    new Vector3( 8.5f, 14.5f, 18.0f),
                    new Vector3(-11.0f, 16.0f, 31.0f),
                    new Vector3( 11.0f, 16.0f, 31.0f)
                };
                for (int ri = 0; ri < rPos.Length; ri++)
                {
                    var rm = new Material(raySh);
                    rm.SetColor("_Color", (ri % 2 == 0) ? new Color(1.0f, 0.80f, 0.34f) : new Color(0.18f, 0.92f, 1.0f));
                    rm.SetFloat("_Intensity", 0.14f);
                    rm.SetFloat("_Speed", 0.48f);
                    rm.SetFloat("_Softness", 1.75f);
                    var rgo = new GameObject("CathedralGodRay_" + ri);
                    rgo.transform.SetParent(parent, false);
                    rgo.transform.localPosition = rPos[ri];
                    rgo.transform.localEulerAngles = new Vector3(14f, 0f, (ri % 2 == 0) ? -14f : 14f);
                    rgo.transform.localScale = new Vector3(3.4f, 30.0f, 3.4f);
                    rgo.AddComponent<MeshFilter>().sharedMesh = rayMesh;
                    var rmr = rgo.AddComponent<MeshRenderer>();
                    rmr.sharedMaterial = rm;
                    rmr.shadowCastingMode = ShadowCastingMode.Off;
                    rmr.receiveShadows = false;
                }
            }
            Mesh statueMesh = LoadModelMesh("ph_gothic_statue");
            Mesh bustMesh   = LoadModelMesh("ph_marble_bust");
            if (statueMesh == null && bustMesh == null) return;

            Material plinthMat = CreatePolyHavenConcreteMaterial(accent, cyan);

            Material statueMat = statueMesh != null ? CreatePropMaterial("ph_gothic_statue",
                new Color(0.92f, 0.94f, 0.98f, 1f),
                accent, cyan,
                new Color(0.05f, 0.16f, 0.22f, 1f), 1.4f, 0.42f, 0.22f) : null;

            Material bustMat = bustMesh != null ? CreatePropMaterial("ph_marble_bust",
                new Color(0.96f, 0.94f, 0.92f, 1f),
                accent, cyan,
                new Color(0.14f, 0.10f, 0.04f, 1f), 1.6f, 0.34f, 0.18f) : null;

            // 6 Neo-Classical Cyber Monuments framing the Hub Nexus vista & north promenade
            // Zero overlap with NPCs, walkways, portals, kiosks, pylons, or buildings.
            Vector4[] specs =
            {
                // x, z, yaw, type (0 = ph_gothic_statue, 1 = ph_marble_bust)
                new Vector4( -7.8f, 18.0f,  148f, 0f), // Opening Vista West Cathedral Guardian
                new Vector4(  7.8f, 18.0f, -148f, 0f), // Opening Vista East Cathedral Guardian
                new Vector4( -9.6f,  5.2f,  112f, 1f), // West Nexus Oracle Bust
                new Vector4(  9.6f,  5.2f, -112f, 1f), // East Nexus Oracle Bust
                new Vector4(-11.4f, 30.8f,  118f, 0f), // North Promenade West Guardian
                new Vector4( 11.4f, 30.8f, -118f, 0f), // North Promenade East Guardian
            };

            for (int i = 0; i < specs.Length; i++)
            {
                bool isBust = specs[i].w > 0.5f;
                Mesh useMesh = isBust ? (bustMesh ?? statueMesh) : (statueMesh ?? bustMesh);
                Material useMat = isBust ? (bustMat ?? statueMat) : (statueMat ?? bustMat);
                if (useMesh == null || useMat == null) continue;

                var root = new GameObject("V5_CyberMonument_" + i);
                root.transform.SetParent(parent, false);
                root.transform.localPosition = new Vector3(specs[i].x, 0f, specs[i].y);
                root.transform.localRotation = Quaternion.Euler(0f, specs[i].z, 0f);

                // Grounded stereo soft contact shadow (QuestSuite/ShadowBlob)
                SpawnContactShadow(root.transform, Vector3.zero, isBust ? 2.75f : 3.65f, 0.64f);

                // Tiered Poly Haven concrete pedestal plinth with luminous gold/cyan trim
                float plinthTopY;
                if (isBust)
                {
                    SpawnConcretePlinth(root.transform, plinthMat, 1.60f, 0.28f, 1.60f);
                    var mid = new GameObject("PedestalShaft");
                    mid.transform.SetParent(root.transform, false);
                    mid.transform.localPosition = new Vector3(0f, 0.28f, 0f);
                    SpawnConcretePlinth(mid.transform, plinthMat, 1.08f, 0.96f, 1.08f);
                    plinthTopY = 1.24f;
                }
                else
                {
                    SpawnConcretePlinth(root.transform, plinthMat, 2.35f, 0.34f, 2.35f);
                    var mid = new GameObject("PedestalUpper");
                    mid.transform.SetParent(root.transform, false);
                    mid.transform.localPosition = new Vector3(0f, 0.34f, 0f);
                    SpawnConcretePlinth(mid.transform, plinthMat, 1.68f, 0.26f, 1.68f);
                    plinthTopY = 0.60f;
                }

                // Glowing cyber trim bezel around plinth cap
                Color ringCol = (i % 2 == 0) ? cyan : accent;
                var trimGo = new GameObject("PlinthTrim");
                trimGo.transform.SetParent(root.transform, false);
                trimGo.transform.localPosition = new Vector3(0f, plinthTopY + 0.015f, 0f);
                var tlb = new LineBuf();
                float tw = isBust ? 0.58f : 0.88f;
                tlb.Add(-tw, 0f, -tw,  tw, 0f, -tw, ringCol);
                tlb.Add( tw, 0f, -tw,  tw, 0f,  tw, ringCol);
                tlb.Add( tw, 0f,  tw, -tw, 0f,  tw, ringCol);
                tlb.Add(-tw, 0f,  tw, -tw, 0f, -tw, ringCol);
                trimGo.AddComponent<MeshFilter>().sharedMesh = tlb.Build("V5MonumentTrim_" + i);
                var tmr = trimGo.AddComponent<MeshRenderer>();
                tmr.sharedMaterial = ZothMat.Lines("V5MonumentTrimMat_" + i, Color.white, 1.45f, 6f, 95f, 0.25f);
                tmr.shadowCastingMode = ShadowCastingMode.Off;
                tmr.receiveShadows = false;

                // Mount photogrammetry statue/bust cleanly atop plinth (bottom pivot at y=0)
                float modelScale = isBust ? 1.95f : 3.65f;
                AttachMeshChild(root.transform, isBust ? "MarbleBust" : "GothicStatue",
                    useMesh, useMat,
                    new Vector3(0f, plinthTopY, 0f),
                    Quaternion.identity,
                    Vector3.one * modelScale);

                // Dual counter-rotating translucent QuestSuite/HoloGlass halo scan-rings
                float haloY = plinthTopY + modelScale * (isBust ? 0.58f : 0.56f);
                Material holoMat = CreateHoloGlassMaterial("V5MonumentHolo_" + i,
                    new Color(ringCol.r * 0.08f, ringCol.g * 0.14f, ringCol.b * 0.18f, 0.26f),
                    ringCol, 2.2f);

                var outerGo = AttachMeshChild(root.transform, "HoloScanRingOuter",
                    holoRingOuterMesh, holoMat,
                    new Vector3(0f, haloY, 0f),
                    Quaternion.Euler(11f, i * 35f, 0f),
                    Vector3.one * (isBust ? 0.78f : 1.05f));

                var innerGo = AttachMeshChild(root.transform, "HoloScanRingInner",
                    holoRingInnerMesh, holoMat,
                    new Vector3(0f, haloY + 0.35f, 0f),
                    Quaternion.Euler(-14f, i * -50f, 0f),
                    Vector3.one * (isBust ? 0.62f : 0.84f));

                // Rising holographic cyber motes
                AttachAmbientParticles(root.transform, "MonumentMotes",
                    new Vector3(0f, plinthTopY + 0.55f, 0f), ringCol,
                    5.5f, 1.85f, 0.085f, isBust ? 0.55f : 0.85f, 0.65f);

                monuments.Add(new MonumentNode
                {
                    root = root.transform,
                    haloOuter = outerGo.transform,
                    haloInner = innerGo.transform,
                    haloMat = holoMat,
                    phase = i * 1.05f,
                    baseHaloY = haloY
                });
            }
        }

        // =====================================================================
        // 5c. v5.0 Animated Cyber-Hydro Reflecting Basins ("QuestSuite/Water")
        // =====================================================================
        void SpawnCyberWaterBasins(Transform parent, Color accent, Color cyan)
        {
            Shader waterSh = Shader.Find("QuestSuite/Water");
            if (waterSh == null) return;

            // Set clean cyber-night lighting & fog globals read by QuestSuite/Water
            Shader.SetGlobalVector("_QKeyDir", new Vector4(0.38f, 0.86f, 0.34f, 1f));
            Shader.SetGlobalColor("_QKeyCol", new Color(0.85f, 0.94f, 1.0f, 1f));
            Shader.SetGlobalColor("_QFogCol", new Color(0.015f, 0.025f, 0.048f, 1f));
            Shader.SetGlobalVector("_QFogParams", new Vector4(16f, 118f, 0f, 0f));

            Material waterMat = new Material(waterSh);
            waterMat.name = "V5CyberWaterMat";
            waterMat.SetColor("_DeepCol",    new Color(0.015f, 0.075f, 0.165f, 0.90f));
            waterMat.SetColor("_ShallowCol", new Color(0.08f,  0.54f,  0.76f,  0.86f));
            waterMat.SetColor("_FoamCol",    new Color(0.72f,  0.96f,  1.0f,   1.0f));
            waterMat.SetFloat("_WaveAmp",   0.042f);
            waterMat.SetFloat("_WaveFreq",  1.55f);
            waterMat.SetFloat("_WaveSpeed", 1.75f);
            waterMat.SetFloat("_LavaMode",  0.0f);

            Material curbMat = CreatePolyHavenConcreteMaterial(accent, cyan);
            Mesh waterMesh = BuildSubdividedWaterGrid("V5CyberBasinWater", 2.95f, 7.25f, 14, 24);

            Vector3[] centers =
            {
                new Vector3(-6.2f, 0f, 25.5f),
                new Vector3( 6.2f, 0f, 25.5f),
            };

            for (int i = 0; i < centers.Length; i++)
            {
                var root = new GameObject("V5_CyberWaterBasin_" + i);
                root.transform.SetParent(parent, false);
                root.transform.localPosition = centers[i];

                // Grounded soft shadow beneath basin perimeter
                SpawnContactShadow(root.transform, Vector3.zero, 6.2f, 0.45f);

                // Low obsidian-concrete curb frame around water (north, south, east, west walls)
                SpawnCurbSegment(root.transform, curbMat, new Vector3(-1.60f, 0.12f,  0.00f), new Vector3(0.28f, 0.24f, 7.80f));
                SpawnCurbSegment(root.transform, curbMat, new Vector3( 1.60f, 0.12f,  0.00f), new Vector3(0.28f, 0.24f, 7.80f));
                SpawnCurbSegment(root.transform, curbMat, new Vector3( 0.00f, 0.12f, -3.76f), new Vector3(3.48f, 0.24f, 0.28f));
                SpawnCurbSegment(root.transform, curbMat, new Vector3( 0.00f, 0.12f,  3.76f), new Vector3(3.48f, 0.24f, 0.28f));

                // Luminous edge strip tracing the water curb
                var rimGo = new GameObject("WaterRim");
                rimGo.transform.SetParent(root.transform, false);
                var rlb = new LineBuf();
                Color rCol = (i == 0) ? cyan : accent;
                rlb.Add(-1.46f, 0.25f, -3.62f,  1.46f, 0.25f, -3.62f, rCol);
                rlb.Add( 1.46f, 0.25f, -3.62f,  1.46f, 0.25f,  3.62f, rCol);
                rlb.Add( 1.46f, 0.25f,  3.62f, -1.46f, 0.25f,  3.62f, rCol);
                rlb.Add(-1.46f, 0.25f,  3.62f, -1.46f, 0.25f, -3.62f, rCol);
                rimGo.AddComponent<MeshFilter>().sharedMesh = rlb.Build("V5BasinRim_" + i);
                var rmr = rimGo.AddComponent<MeshRenderer>();
                rmr.sharedMaterial = ZothMat.Lines("V5BasinRimMat_" + i, Color.white, 1.35f, 6f, 95f, 0.2f);
                rmr.shadowCastingMode = ShadowCastingMode.Off;
                rmr.receiveShadows = false;

                // Animated Gerstner GPU water surface
                AttachMeshChild(root.transform, "WaterSurface", waterMesh, waterMat,
                    new Vector3(0f, 0.17f, 0f), Quaternion.identity, Vector3.one);

                // Subtle rising hydro-mist motes
                AttachAmbientParticles(root.transform, "WaterMist",
                    new Vector3(0f, 0.26f, 0f), cyan,
                    3.8f, 1.9f, 0.09f, 1.35f, 0.28f);
            }
        }

        static void SpawnCurbSegment(Transform parent, Material mat, Vector3 pos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "BasinCurb";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.allowOcclusionWhenDynamic = false;
        }

        // =====================================================================
        // 5d. v5.0 8 Interactive Destructible ph_barrel_red Energy Canisters
        //     & ph_ammo_box / ph_wooden_crate Relic Caches (18s Rematerialization)
        // =====================================================================
        void SpawnDestructibleCanisters(Transform parent, Color accent, Color cyan)
        {
            Mesh barrelMesh = LoadModelMesh("ph_barrel_red");
            Mesh ammoMesh   = LoadModelMesh("ph_ammo_box");
            Mesh crateMesh  = LoadModelMesh("ph_wooden_crate");
            if (barrelMesh == null) return;

            Material ammoMat = ammoMesh != null ? CreatePropMaterial("ph_ammo_box",
                new Color(0.88f, 0.90f, 0.92f, 1f),
                accent, cyan,
                new Color(0.06f, 0.24f, 0.28f, 1f), 1.8f, 0.44f, 0.56f) : null;

            Material crateMat = crateMesh != null ? CreatePropMaterial("ph_wooden_crate",
                new Color(0.90f, 0.86f, 0.82f, 1f),
                accent, cyan,
                new Color(0.10f, 0.06f, 0.02f, 1f), 0f, 0.64f, 0.14f) : null;

            // 8 clean perimeter & spawn-flanking canister sites (zero NPC/walkway overlap)
            Vector4[] sites =
            {
                // x, z, yaw, propStyle (0=ammo, 1=crate+ammo, 2=crate)
                new Vector4( -5.8f, 14.5f,  28f, 0f),
                new Vector4(  5.8f, 14.5f, -34f, 0f),
                new Vector4(-13.2f,  7.8f,  64f, 1f),
                new Vector4( 13.2f,  7.8f, -58f, 1f),
                new Vector4(-13.2f, -6.8f, 118f, 0f),
                new Vector4( 13.2f, -6.8f,-112f, 0f),
                new Vector4(-10.8f, 22.8f,  42f, 2f),
                new Vector4( 10.8f, 22.8f, -42f, 2f),
            };

            Color hotAmber = new Color(1.0f, 0.36f, 0.12f, 1f);

            for (int i = 0; i < sites.Length; i++)
            {
                var root = new GameObject("V5_EnergyCanister_" + i);
                root.transform.SetParent(parent, false);
                root.transform.localPosition = new Vector3(sites[i].x, 0f, sites[i].y);
                root.transform.localRotation = Quaternion.Euler(0f, sites[i].z, 0f);

                // Grounded ShadowBlob under the canister
                GameObject shadowGo = SpawnContactShadow(root.transform, Vector3.zero, 1.48f, 0.60f);

                // Photogrammetry red energy canister with pulsing volatile amber core glow
                Material barrelMat = CreatePropMaterial("ph_barrel_red",
                    new Color(0.96f, 0.86f, 0.84f, 1f),
                    accent, cyan,
                    new Color(0.36f, 0.10f, 0.03f, 1f), 3.4f, 0.36f, 0.58f, true);

                Vector3 bScale = Vector3.one * 1.18f;
                GameObject visGo = AttachMeshChild(root.transform, "CanisterMesh",
                    barrelMesh, barrelMat, Vector3.zero, Quaternion.identity, bScale);

                // Subtle floating hazard ring hovering above cap so player spots destructibles instantly
                var warnGo = new GameObject("HazardHalo");
                warnGo.transform.SetParent(root.transform, false);
                warnGo.transform.localPosition = new Vector3(0f, 1.32f, 0f);
                var wlb = new LineBuf();
                var rPts = new List<float>();
                ZothGeo.Ring(rPts, 0f, 0f, 0f, 0.36f, 18, 1, 'y');
                wlb.AddFlat(rPts, hotAmber);
                warnGo.AddComponent<MeshFilter>().sharedMesh = wlb.Build("V5CanisterWarn_" + i);
                var wmr = warnGo.AddComponent<MeshRenderer>();
                wmr.sharedMaterial = ZothMat.Lines("V5CanisterWarnMat_" + i, Color.white, 1.55f, 4f, 70f, 0.35f);
                wmr.shadowCastingMode = ShadowCastingMode.Off;
                wmr.receiveShadows = false;

                // Translucent QuestSuite/HoloGlass rematerialization scan-sheath (shown during respawn reform)
                Material reformMat = CreateHoloGlassMaterial("V5CanisterReform_" + i,
                    new Color(0.04f, 0.18f, 0.26f, 0.42f), cyan, 4.2f);
                GameObject reformGo = AttachMeshChild(root.transform, "HoloReformer",
                    holoScanCylMesh, reformMat,
                    new Vector3(0f, 0.62f, 0f), Quaternion.identity, new Vector3(0.55f, 1.24f, 0.55f));
                reformGo.SetActive(false);

                // Expanding shockwave ring mesh (hidden until detonation!)
                Material shockMat = CreateHoloGlassMaterial("V5CanisterShock_" + i,
                    new Color(0.95f, 0.34f, 0.08f, 0.38f), new Color(1.0f, 0.82f, 0.26f, 1f), 6.0f);
                GameObject shockGo = AttachMeshChild(root.transform, "ShockRing",
                    shockRingMesh, shockMat,
                    new Vector3(0f, 0.55f, 0f), Quaternion.identity, Vector3.one * 0.4f);
                shockGo.SetActive(false);

                // Paired photogrammetry ph_ammo_box & ph_wooden_crate relic caches beside canister
                int style = Mathf.RoundToInt(sites[i].w);
                if ((style == 0 || style == 1) && ammoMesh != null && ammoMat != null)
                {
                    Vector3 aOff = new Vector3(0.92f, 0f, -0.32f);
                    SpawnContactShadow(root.transform, aOff, 1.35f, 0.52f);
                    AttachMeshChild(root.transform, "RelicAmmoBox", ammoMesh, ammoMat,
                        aOff, Quaternion.Euler(0f, 24f + i * 17f, 0f), Vector3.one * 0.96f);
                }
                if ((style == 1 || style == 2) && crateMesh != null && crateMat != null)
                {
                    Vector3 cOff = new Vector3(-0.98f, 0f, -0.45f);
                    SpawnContactShadow(root.transform, cOff, 1.55f, 0.52f);
                    AttachMeshChild(root.transform, "RelicWoodCrate", crateMesh, crateMat,
                        cOff, Quaternion.Euler(0f, -18f + i * 13f, 0f), Vector3.one * 1.18f);
                }

                canisters.Add(new CanisterNode
                {
                    root = root.transform,
                    visualGo = visGo,
                    shadowGo = shadowGo,
                    warnHaloGo = warnGo,
                    holoReformerGo = reformGo,
                    holoReformerMat = reformMat,
                    shockRing = shockGo.transform,
                    shockRingMat = shockMat,
                    shockT = 0f,
                    alive = true,
                    respawnT = 0f,
                    chainDelay = -1f,
                    baseScale = bScale
                });
            }
        }

        // =====================================================================
        // 5e. v5.0 16 Animated Cyber-Skyway Hover-Traffic Cruisers (2 Sky-Lanes)
        // =====================================================================
        void SpawnSkywayTraffic(Transform parent, Color accent, Color cyan)
        {
            Color magentaGold = new Color(1.0f, 0.46f, 0.72f, 1f);
            Color warmGold    = new Color(1.0f, 0.78f, 0.22f, 1f);

            // Subtle elevated sky-lane guide rails framing both aerial highways
            var laneGo = new GameObject("V5_SkywayLaneRails");
            laneGo.transform.SetParent(parent, false);
            var llb = new LineBuf();
            // Westbound cyan sky-lane markers
            llb.Add(-84f, 24.0f, 18.5f, 84f, 24.0f, 18.5f, ZothPal.Scale(cyan, 0.28f));
            llb.Add(-84f, 24.0f, 26.5f, 84f, 24.0f, 26.5f, ZothPal.Scale(cyan, 0.28f));
            // Eastbound warm gold/magenta sky-lane markers
            llb.Add(-84f, 30.2f, 14.5f, 84f, 30.2f, 14.5f, ZothPal.Scale(warmGold, 0.28f));
            llb.Add(-84f, 30.2f, 32.5f, 84f, 30.2f, 32.5f, ZothPal.Scale(magentaGold, 0.28f));
            laneGo.AddComponent<MeshFilter>().sharedMesh = llb.Build("V5SkywayRails");
            var lmr = laneGo.AddComponent<MeshRenderer>();
            lmr.sharedMaterial = ZothMat.Lines("V5SkywayRailsMat", Color.white, 1.0f, 14f, 155f, 0.20f);
            lmr.shadowCastingMode = ShadowCastingMode.Off;
            lmr.receiveShadows = false;

            Material westMat = CreatePropMaterial("V5_CruiserWest",
                new Color(0.14f, 0.20f, 0.28f, 1f), accent, cyan,
                new Color(0.12f, 0.72f, 0.88f, 1f), 4.0f, 0.26f, 0.82f, true);
            Material eastMat = CreatePropMaterial("V5_CruiserEast",
                new Color(0.24f, 0.14f, 0.22f, 1f), warmGold, magentaGold,
                new Color(0.85f, 0.36f, 0.22f, 1f), 3.6f, 0.26f, 0.82f, true);

            Material wakeCyanMat = CreateHoloGlassMaterial("V5CruiserWakeCyan",
                new Color(0.06f, 0.42f, 0.54f, 0.26f), cyan, 5.0f);
            Material wakeWarmMat = CreateHoloGlassMaterial("V5CruiserWakeWarm",
                new Color(0.56f, 0.20f, 0.36f, 0.26f), warmGold, 5.0f);

            Mesh wakeQuad = BuildUVQuadXZ("V5CruiserWakeQuad", 0.55f, 7.2f);

            const float halfLen = 88f;

            // 8 Westbound Cruisers (cyan) + 8 Eastbound Cruisers (warm gold/magenta) = 16 total
            float[] westZ = { 19.5f, 22.5f, 25.5f, 21.0f, 24.0f, 27.5f, -18.5f, -23.0f };
            float[] eastZ = { 15.5f, 30.5f, 34.0f, 16.8f, 31.8f, 36.2f, -20.5f, -26.5f };

            for (int i = 0; i < 16; i++)
            {
                bool eastbound = (i >= 8);
                int idx = eastbound ? (i - 8) : i;
                float dir = eastbound ? 1f : -1f;
                float z = eastbound ? eastZ[idx] : westZ[idx];
                float yBase = eastbound ? (30.6f + (idx % 3) * 1.65f) : (24.6f + (idx % 3) * 1.45f);
                float speed = (eastbound ? 16.5f : 18.5f) + (idx % 4) * 2.8f;
                float startX = -halfLen + (idx + 0.5f) * (halfLen * 2f / 8f) + (eastbound ? 6.5f : -4.0f);

                var root = new GameObject("V5_SkywayCruiser_" + i);
                root.transform.SetParent(parent, false);
                root.transform.localPosition = new Vector3(startX, yBase, z);
                root.transform.localRotation = Quaternion.Euler(0f, eastbound ? 90f : -90f, 0f);

                AttachMeshChild(root.transform, "Hull", cruiserMesh,
                    eastbound ? eastMat : westMat,
                    Vector3.zero, Quaternion.identity, Vector3.one * (1.25f + (idx % 2) * 0.22f));

                // Luminous navigation light-ribbon wake trailing behind cruiser (-Z local)
                AttachMeshChild(root.transform, "LightWake", wakeQuad,
                    eastbound ? wakeWarmMat : wakeCyanMat,
                    new Vector3(0f, 0.05f, -4.4f), Quaternion.identity, Vector3.one);

                // Crisp headlight & tail-light laser streak lines
                var lightGo = new GameObject("NavStreaks");
                lightGo.transform.SetParent(root.transform, false);
                var nlb = new LineBuf();
                Color headCol = eastbound ? warmGold : cyan;
                Color tailCol = eastbound ? magentaGold : new Color(0.24f, 0.96f, 1.0f, 1f);
                nlb.Add(-0.65f, 0.02f, -0.9f, -0.65f, 0.02f, -7.8f, tailCol);
                nlb.Add( 0.65f, 0.02f, -0.9f,  0.65f, 0.02f, -7.8f, tailCol);
                nlb.Add(-0.45f, 0.06f,  1.6f, -0.45f, 0.06f,  4.8f, headCol);
                nlb.Add( 0.45f, 0.06f,  1.6f,  0.45f, 0.06f,  4.8f, headCol);
                lightGo.AddComponent<MeshFilter>().sharedMesh = nlb.Build("V5CruiserLights_" + i);
                var nmr = lightGo.AddComponent<MeshRenderer>();
                nmr.sharedMaterial = ZothMat.Lines("V5CruiserLightsMat_" + i, Color.white, 1.75f, 10f, 165f, 0.15f);
                nmr.shadowCastingMode = ShadowCastingMode.Off;
                nmr.receiveShadows = false;

                cruisers.Add(new CruiserNode
                {
                    root = root.transform,
                    x = startX,
                    z = z,
                    yBase = yBase,
                    speed = speed,
                    dir = dir,
                    bobAmp = 0.28f + (idx % 3) * 0.12f,
                    bobFreq = 1.3f + idx * 0.19f,
                    phase = i * 0.92f,
                    laneHalfLen = halfLen
                });
            }
        }

        // =====================================================================
        // 5f. v5.0 4 Sweeping Volumetric Skyline Searchlight Beams ("QuestSuite/HoloGlass")
        // =====================================================================
        void SpawnSkylineSearchlights(ZothZone hub, Transform parent, Color accent, Color cyan)
        {
            // 4 corner tower anchors sweeping dramatically across the night sky over the Hub
            Vector3[] fallbackAnchors =
            {
                new Vector3(-34f, 16f,  36f),
                new Vector3( 34f, 16f,  36f),
                new Vector3(-34f, 18f, -30f),
                new Vector3( 34f, 18f, -30f),
            };
            float[] aimYaws = { 135f, -135f, 45f, -45f };

            Material emitterMat = CreatePolyHavenConcreteMaterial(accent, cyan);

            for (int i = 0; i < 4; i++)
            {
                Vector3 anchor = fallbackAnchors[i];

                // Snap cleanly onto a nearby tall Hub skyscraper roof if one stands in that quadrant
                if (hub != null && hub.col != null)
                {
                    float bestScore = float.MaxValue;
                    for (int cIdx = 0; cIdx < hub.col.Count; cIdx++)
                    {
                        var c = hub.col[cIdx];
                        if (c.circle || c.height < 12f) continue;
                        float cx = (c.x0 + c.x1) * 0.5f;
                        float cz = (c.z0 + c.z1) * 0.5f;
                        if (Mathf.Sign(cx) != Mathf.Sign(anchor.x)) continue;
                        if (i >= 2 && cz > -12f) continue;
                        float d2 = (cx - anchor.x) * (cx - anchor.x) + (cz - anchor.z) * (cz - anchor.z);
                        if (d2 < 320f && d2 < bestScore)
                        {
                            bestScore = d2;
                            anchor = new Vector3(cx, c.height, cz);
                        }
                    }
                }

                var mount = new GameObject("V5_SkylineSearchlight_" + i);
                mount.transform.SetParent(parent, false);
                mount.transform.localPosition = anchor;

                SpawnConcretePlinth(mount.transform, emitterMat, 1.4f, 0.55f, 1.4f);

                var pivot = new GameObject("SweepPivot");
                pivot.transform.SetParent(mount.transform, false);
                pivot.transform.localPosition = new Vector3(0f, 0.65f, 0f);

                bool isCyan = (i % 2 == 0);
                Color beamCol = isCyan ? cyan : new Color(1.0f, 0.78f, 0.28f, 1f);
                Material beamMat = CreateHoloGlassMaterial("V5SearchlightBeam_" + i,
                    new Color(beamCol.r * 0.28f, beamCol.g * 0.28f, beamCol.b * 0.28f, 0.11f),
                    beamCol, 0.85f);

                AttachMeshChild(pivot.transform, "VolumetricBeam", searchlightConeMesh, beamMat,
                    Vector3.zero, Quaternion.identity, Vector3.one);

                // Bright central searchlight laser core spine
                var coreGo = new GameObject("BeamCore");
                coreGo.transform.SetParent(pivot.transform, false);
                var clb = new LineBuf();
                clb.Add(0f, 0f, 0.2f, 0f, 0f, 92f, ZothPal.Scale(beamCol, 0.65f));
                coreGo.AddComponent<MeshFilter>().sharedMesh = clb.Build("V5SearchCore_" + i);
                var cmr = coreGo.AddComponent<MeshRenderer>();
                cmr.sharedMaterial = ZothMat.Lines("V5SearchCoreMat_" + i, Color.white, 1.15f, 18f, 180f, 0.12f);
                cmr.shadowCastingMode = ShadowCastingMode.Off;
                cmr.receiveShadows = false;

                searchlights.Add(new SearchlightNode
                {
                    pivot = pivot.transform,
                    baseYaw = aimYaws[i],
                    yawAmp = 34f + (i % 2) * 8f,
                    yawFreq = 0.24f + i * 0.05f,
                    basePitch = -38f, // negative X rotation pitches +Z cone UP into night sky!
                    pitchAmp = 14f,
                    pitchFreq = 0.31f + i * 0.04f,
                    phase = i * 1.57f
                });
            }
        }

        // =====================================================================
        // 5g. v5.0 4 Glowing Interactive Cyber Jump-Pads (Launch -> Grapple & Flow)
        // =====================================================================
        void SpawnCyberJumpPads(Transform parent, Color accent, Color cyan)
        {
            Material plinthMat = CreatePolyHavenConcreteMaterial(accent, cyan);
            Mesh padDeckMesh = BuildUVQuadXZ("V5JumpPadDeck", 1.95f, 1.95f);

            // 4 perimeter jump pads cleanly clear of NPCs, walkways, kiosks & portals,
            // oriented so stepping on launches skyward toward surrounding skyscrapers!
            Vector3[] positions =
            {
                new Vector3(-15.2f, 0f,   2.0f), // West Plaza Sky-Launch
                new Vector3( 15.2f, 0f,   2.0f), // East Plaza Sky-Launch
                new Vector3( -6.5f, 0f, -13.5f), // South-West Sky-Launch
                new Vector3(  6.5f, 0f, -13.5f), // South-East Sky-Launch
            };
            Vector3[] boosts =
            {
                new Vector3(-2.4f, 0f,  0.0f),
                new Vector3( 2.4f, 0f,  0.0f),
                new Vector3(-0.9f, 0f, -2.2f),
                new Vector3( 0.9f, 0f, -2.2f),
            };

            for (int i = 0; i < positions.Length; i++)
            {
                var root = new GameObject("V5_CyberJumpPad_" + i);
                root.transform.SetParent(parent, false);
                root.transform.localPosition = positions[i];

                // Grounded ShadowBlob under launch pad
                SpawnContactShadow(root.transform, Vector3.zero, 3.05f, 0.58f);

                // Low beveled launch base plinth
                SpawnConcretePlinth(root.transform, plinthMat, 2.25f, 0.14f, 2.25f);

                // Glowing translucent QuestSuite/HoloGlass energy launch plate
                Material plateMat = CreateHoloGlassMaterial("V5JumpPadPlate_" + i,
                    new Color(0.03f, 0.24f, 0.34f, 0.78f), cyan, 3.6f);
                AttachMeshChild(root.transform, "HoloEnergyDeck", padDeckMesh, plateMat,
                    new Vector3(0f, 0.165f, 0f), Quaternion.identity, Vector3.one);

                // Two continuously rising glowing concentric cyan launch rings
                Transform ringA = BuildJumpPadRing(root.transform, "PulseRingA_" + i, 0.92f, cyan);
                Transform ringB = BuildJumpPadRing(root.transform, "PulseRingB_" + i, 0.68f, accent);
                Transform launchRing = BuildJumpPadRing(root.transform, "LaunchShockRing_" + i, 1.05f, new Color(0.55f, 0.98f, 1.0f, 1f));
                launchRing.gameObject.SetActive(false);

                // Continuous upward-streaming cyan GPU sparks
                AttachAmbientParticles(root.transform, "JumpPadSparks",
                    new Vector3(0f, 0.25f, 0f), cyan,
                    9.5f, 1.15f, 0.08f, 0.82f, 2.2f);

                jumpPads.Add(new JumpPadNode
                {
                    root = root.transform,
                    ringA = ringA,
                    ringB = ringB,
                    launchRing = launchRing,
                    plateMat = plateMat,
                    horizBoost = boosts[i],
                    cooldown = 0f,
                    launchFxT = 0f,
                    phase = i * 0.75f
                });
            }
        }

        static Transform BuildJumpPadRing(Transform parent, string name, float radius, Color col)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            var lb = new LineBuf();
            var pts = new List<float>();
            ZothGeo.Ring(pts, 0f, 0f, 0f, radius, 28, 2, 'y');
            lb.AddFlat(pts, col);
            go.AddComponent<MeshFilter>().sharedMesh = lb.Build(name + "_mesh");
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ZothMat.Lines(name + "_mat", Color.white, 1.65f, 4f, 90f, 0.25f);
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        void UpdateHubAccents(float dt)
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.current == null) return;

            float wt = ZothPlayer.WorldTime > 0.001f ? ZothPlayer.WorldTime : Time.time;

            if (rt.current.id != "hub")
            {
                // Still update destructible energy canisters in non-hub districts!
                UpdateDestructibleCanisters(dt, wt);
                return;
            }

            // Respawn automatically if player switched theme (RebuildWorld destroys hub.root)
            if (hubAccentsRoot == null || hubAccentsTheme != ZothPal.ThemeIndex)
                EnsureHubAccents();

            // Animate patrolling skyway sentinel drones
            for (int i = 0; i < drones.Count; i++)
            {
                var d = drones[i];
                if (d.root == null) continue;
                float ang = d.phase + wt * d.speed;
                float y = d.altitude + Mathf.Sin(wt * d.bobFreq + d.phase) * d.bobAmp;
                Vector3 nextPos = new Vector3(Mathf.Cos(ang) * d.radius, y, Mathf.Sin(ang) * d.radius);
                Vector3 vel = nextPos - d.lastPos;
                d.root.localPosition = nextPos;

                if (vel.sqrMagnitude > 1e-6f)
                {
                    Vector3 flatVel = new Vector3(vel.x, 0f, vel.z);
                    if (flatVel.sqrMagnitude > 1e-6f)
                    {
                        Quaternion look = Quaternion.LookRotation(flatVel.normalized, Vector3.up);
                        float bank = d.speed > 0f ? -14f : 14f;
                        d.root.localRotation = look * Quaternion.Euler(4f, 0f, bank);
                    }
                }
                d.lastPos = nextPos;
                drones[i] = d;
            }

            // Animate cyber kiosks & proximity greeting pulse
            Vector3 playerPos = rt.rig != null ? rt.rig.position : Vector3.zero;
            for (int i = 0; i < kiosks.Count; i++)
            {
                var k = kiosks[i];
                if (k.root == null) continue;
                if (k.pingCd > 0f) k.pingCd = Mathf.Max(0f, k.pingCd - dt);

                if (k.holoRing != null)
                {
                    k.holoRing.localRotation = Quaternion.Euler(
                        Mathf.Sin(wt * 1.4f + i) * 14f,
                        wt * (42f + i * 9f),
                        0f);
                }

                float dist = Vector3.Distance(playerPos, k.root.position);
                float prox = 1f - Mathf.Clamp01((dist - 1.5f) / 4.5f);
                if (k.mat != null && k.mat.HasProperty("_EmissionColor"))
                {
                    Color c = Color.Lerp(new Color(0.08f, 0.42f, 0.50f, 1f), new Color(0.32f, 0.92f, 1.0f, 1f), prox);
                    k.mat.SetColor("_EmissionColor", c);
                }

                if (dist < 3.2f && k.pingCd <= 0f)
                {
                    k.pingCd = 14f;
                    PlaySfx3D(sfxBonus, k.root.position + Vector3.up * 1.5f, 0.42f, 1.08f + i * 0.04f, 14f);
                    SpawnBurst(k.root.position + Vector3.up * 1.9f, new Color(0.18f, 0.94f, 1f, 1f), 12);
                }
                kiosks[i] = k;
            }

            // Animate pylon crowns & rooftop signal rings
            for (int i = 0; i < beacons.Count; i++)
            {
                var b = beacons[i];
                if (b.halo == null) continue;
                b.halo.localRotation = Quaternion.Euler(0f, wt * 48f + b.phase * 57.3f, 0f);
                float pulse = 0.92f + 0.14f * Mathf.Sin(wt * 2.6f + b.phase);
                b.halo.localScale = new Vector3(pulse, 1f, pulse);
            }

            // v5.0: Animate Photogrammetry Cyber-Cathedral Monument HoloGlass scan-rings
            for (int i = 0; i < monuments.Count; i++)
            {
                var m = monuments[i];
                if (m.root == null) continue;
                float bob = Mathf.Sin(wt * 1.45f + m.phase) * 0.14f;
                if (m.haloOuter != null)
                {
                    m.haloOuter.localPosition = new Vector3(0f, m.baseHaloY + bob, 0f);
                    m.haloOuter.localRotation = Quaternion.Euler(
                        12f * Mathf.Sin(wt * 0.7f + m.phase),
                        wt * (26f + (i % 2) * 8f),
                        8f * Mathf.Cos(wt * 0.6f + m.phase));
                }
                if (m.haloInner != null)
                {
                    m.haloInner.localPosition = new Vector3(0f, m.baseHaloY + 0.34f - bob * 0.8f, 0f);
                    m.haloInner.localRotation = Quaternion.Euler(
                        -14f * Mathf.Cos(wt * 0.85f + m.phase),
                        -wt * (38f + (i % 3) * 6f),
                        0f);
                }
            }

            // v5.0: Animate 16 Cyber-Skyway Hover-Traffic Cruisers streaming along dual elevated lanes
            for (int i = 0; i < cruisers.Count; i++)
            {
                var c = cruisers[i];
                if (c.root == null) continue;
                c.x += c.dir * c.speed * dt;
                if (c.dir > 0f && c.x > c.laneHalfLen) c.x = -c.laneHalfLen;
                else if (c.dir < 0f && c.x < -c.laneHalfLen) c.x = c.laneHalfLen;

                float y = c.yBase + Mathf.Sin(wt * c.bobFreq + c.phase) * c.bobAmp;
                c.root.localPosition = new Vector3(c.x, y, c.z);
                float bank = Mathf.Sin(wt * c.bobFreq * 0.8f + c.phase) * 5.5f;
                c.root.localRotation = Quaternion.Euler(0f, c.dir > 0f ? 90f : -90f, bank);
                cruisers[i] = c;
            }

            // v5.0: Animate 4 Sweeping Volumetric Skyline Searchlight Beams crisscrossing night clouds
            for (int i = 0; i < searchlights.Count; i++)
            {
                var sl = searchlights[i];
                if (sl.pivot == null) continue;
                float yaw = sl.baseYaw + Mathf.Sin(wt * sl.yawFreq + sl.phase) * sl.yawAmp;
                float pitch = sl.basePitch + Mathf.Sin(wt * sl.pitchFreq + sl.phase * 1.4f) * sl.pitchAmp;
                sl.pivot.localRotation = Quaternion.Euler(pitch, yaw, 0f);
            }

            // v5.0: Update 8 Interactive Destructible Energy Canisters & 4 Cyber Jump-Pads
            UpdateDestructibleCanisters(dt, wt);
            UpdateCyberJumpPads(dt, wt, playerPos);
        }

        // =====================================================================
        // 5h. v5.0 Interactive Destructible Energy Canisters (Punch / Slash / Blast)
        // =====================================================================
        void UpdateDestructibleCanisters(float dt, float wt)
        {
            // Decay temporary trigger-blast plasma beam
            if (blastBeamT > 0f)
            {
                blastBeamT = Mathf.Max(0f, blastBeamT - dt);
                if (blastBeam != null && blastBeamT <= 0f) blastBeam.enabled = false;
            }

            if (canisters.Count == 0) return;

            Transform handL = ZothRig.I != null ? ZothRig.I.HandL : null;
            Transform handR = ZothRig.I != null ? ZothRig.I.HandR : null;

            Vector3 posL = handL != null ? handL.position : Vector3.zero;
            Vector3 posR = handR != null ? handR.position : Vector3.zero;
            float spdL = 0f, spdR = 0f;
            if (hasPrevHands && dt > 0.0001f)
            {
                if (handL != null) spdL = (posL - prevHandLPos).magnitude / dt;
                if (handR != null) spdR = (posR - prevHandRPos).magnitude / dt;
            }
            if (handL != null) prevHandLPos = posL;
            if (handR != null) prevHandRPos = posR;
            hasPrevHands = (handL != null || handR != null);

            bool trigR = Btn(devR, CommonUsages.triggerButton) || Axis(devR, CommonUsages.trigger) > 0.72f;
            bool trigL = Btn(devL, CommonUsages.triggerButton) || Axis(devL, CommonUsages.trigger) > 0.72f;
            bool gripR = Btn(devR, CommonUsages.gripButton) || Axis(devR, CommonUsages.grip) > 0.65f;
            bool gripL = Btn(devL, CommonUsages.gripButton) || Axis(devL, CommonUsages.grip) > 0.65f;

            bool kBlast = false;
            if (desktopInputOk)
            {
                try { kBlast = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.F); }
                catch { desktopInputOk = false; }
            }

            bool trigREdge = trigR && !prevWorldTrigR;
            bool trigLEdge = trigL && !prevWorldTrigL;
            prevWorldTrigR = trigR;
            prevWorldTrigL = trigL;

            bool canInteract = !menuOpen
                && !(ZothCine.I != null && ZothCine.I.Playing)
                && !(ZothGame.I != null && ZothGame.I.IsDialogueOpen);

            // Trigger-blast raycast from Right Hand (or Left Hand / Camera on desktop)
            if (canInteract && (trigREdge || trigLEdge || kBlast))
            {
                Transform shooter = trigREdge ? (handR != null ? handR : (mainCam != null ? mainCam.transform : null))
                                  : (trigLEdge ? (handL != null ? handL : null)
                                               : (mainCam != null ? mainCam.transform : null));
                if (shooter != null)
                {
                    Vector3 orig = shooter.position;
                    Vector3 dir  = shooter.forward.normalized;
                    int hitIdx = -1;
                    float bestDist = 20f;

                    for (int i = 0; i < canisters.Count; i++)
                    {
                        var cn = canisters[i];
                        if (!cn.alive || cn.root == null || !cn.root.gameObject.activeInHierarchy) continue;
                        Vector3 center = cn.root.position + Vector3.up * 0.60f;
                        Vector3 toC = center - orig;
                        float along = Vector3.Dot(toC, dir);
                        if (along < 0.35f || along > bestDist) continue;
                        Vector3 closest = orig + dir * along;
                        if ((center - closest).sqrMagnitude <= 0.78f * 0.78f)
                        {
                            bestDist = along;
                            hitIdx = i;
                        }
                    }

                    if (hitIdx >= 0)
                    {
                        Vector3 hitPos = canisters[hitIdx].root.position + Vector3.up * 0.60f;
                        FireBlastBeam(orig, hitPos);
                        PlaySfx3D(sfxBlaster != null ? sfxBlaster : sfxClick, orig, 0.72f, Random.Range(0.95f, 1.12f), 20f);
                        DetonateCanister(hitIdx);
                    }
                }
            }

            // Per-canister punch/slash proximity check, chain delay, shockwave ring & 18s HoloGlass reform
            for (int i = 0; i < canisters.Count; i++)
            {
                var cn = canisters[i];
                if (cn.root == null || !cn.root.gameObject.activeInHierarchy) continue;

                // Animate expanding detonation shockwave ring
                if (cn.shockT > 0f && cn.shockRing != null)
                {
                    cn.shockT = Mathf.Max(0f, cn.shockT - dt);
                    float u = 1f - (cn.shockT / 0.52f);
                    float rad = Mathf.Lerp(0.45f, 5.4f, u);
                    cn.shockRing.localScale = new Vector3(rad, 1f - u * 0.55f, rad);
                    if (cn.shockRingMat != null && cn.shockRingMat.HasProperty("_Tint"))
                        cn.shockRingMat.SetColor("_Tint", new Color(1.0f, 0.42f, 0.10f, (1f - u) * 0.48f));
                    if (cn.shockT <= 0f) cn.shockRing.gameObject.SetActive(false);
                }

                if (cn.alive)
                {
                    if (cn.warnHaloGo != null)
                    {
                        cn.warnHaloGo.transform.localPosition = new Vector3(0f, 1.32f + Mathf.Sin(wt * 3.1f + i) * 0.06f, 0f);
                        cn.warnHaloGo.transform.localRotation = Quaternion.Euler(0f, wt * 72f + i * 45f, 0f);
                    }

                    // Staggered chain-reaction detonation from neighboring exploding canister
                    if (cn.chainDelay >= 0f)
                    {
                        cn.chainDelay -= dt;
                        canisters[i] = cn;
                        if (cn.chainDelay <= 0f)
                        {
                            DetonateCanister(i);
                        }
                        continue;
                    }

                    // Physical VR Punch or Slash check
                    if (canInteract)
                    {
                        Vector3 center = cn.root.position + Vector3.up * 0.60f;
                        bool hitL = handL != null && Vector3.Distance(posL, center) < ((gripL || trigL) ? 1.05f : 0.88f)
                                    && (spdL > 1.35f || gripL || trigL);
                        bool hitR = handR != null && Vector3.Distance(posR, center) < ((gripR || trigR) ? 1.05f : 0.88f)
                                    && (spdR > 1.35f || gripR || trigR);
                        if (hitL || hitR)
                        {
                            canisters[i] = cn;
                            DetonateCanister(i);
                            continue;
                        }
                    }
                }
                else
                {
                    // Smooth 18-second rematerialization with QuestSuite/HoloGlass scan sheath
                    cn.respawnT -= dt;
                    if (cn.respawnT <= 1.8f && cn.respawnT > 0f)
                    {
                        float p = 1f - (cn.respawnT / 1.8f); // 0 -> 1
                        if (cn.holoReformerGo != null && !cn.holoReformerGo.activeSelf)
                            cn.holoReformerGo.SetActive(true);
                        if (cn.holoReformerGo != null)
                        {
                            cn.holoReformerGo.transform.localRotation = Quaternion.Euler(0f, wt * 140f, 0f);
                            cn.holoReformerGo.transform.localScale = new Vector3(0.55f, Mathf.Lerp(0.15f, 1.28f, p), 0.55f);
                        }
                        if (cn.visualGo != null)
                        {
                            if (!cn.visualGo.activeSelf) cn.visualGo.SetActive(true);
                            float s = Mathf.SmoothStep(0.06f, 1f, p);
                            cn.visualGo.transform.localScale = cn.baseScale * s;
                        }
                        if (cn.shadowGo != null && !cn.shadowGo.activeSelf) cn.shadowGo.SetActive(true);
                    }
                    else if (cn.respawnT <= 0f)
                    {
                        cn.alive = true;
                        cn.respawnT = 0f;
                        cn.chainDelay = -1f;
                        if (cn.visualGo != null)
                        {
                            cn.visualGo.SetActive(true);
                            cn.visualGo.transform.localScale = cn.baseScale;
                        }
                        if (cn.shadowGo != null) cn.shadowGo.SetActive(true);
                        if (cn.warnHaloGo != null) cn.warnHaloGo.SetActive(true);
                        if (cn.holoReformerGo != null) cn.holoReformerGo.SetActive(false);

                        Vector3 wp = cn.root.position + Vector3.up * 0.65f;
                        SpawnBurst(wp, new Color(0.18f, 0.94f, 1.0f, 1f), 16);
                        PlaySfx3D(sfxOpen, wp, 0.42f, 1.22f, 16f);
                    }
                }

                canisters[i] = cn;
            }
        }

        void DetonateCanister(int idx)
        {
            if (idx < 0 || idx >= canisters.Count) return;
            var cn = canisters[idx];
            if (!cn.alive || cn.root == null) return;

            cn.alive = false;
            cn.respawnT = 18.0f; // Smooth 18-second rematerialization!
            cn.chainDelay = -1f;
            cn.shockT = 0.52f;

            if (cn.visualGo != null) cn.visualGo.SetActive(false);
            if (cn.shadowGo != null) cn.shadowGo.SetActive(false);
            if (cn.warnHaloGo != null) cn.warnHaloGo.SetActive(false);
            if (cn.holoReformerGo != null) cn.holoReformerGo.SetActive(false);
            if (cn.shockRing != null)
            {
                cn.shockRing.gameObject.SetActive(true);
                cn.shockRing.localScale = Vector3.one * 0.45f;
            }
            canisters[idx] = cn;

            Vector3 boomPos = cn.root.position + Vector3.up * 0.65f;

            // Blazing multi-layer GPU particle shockwave + sfx_explosion + dual haptic boom!
            SpawnExplosionShockwave(boomPos);
            PlaySfx3D(sfxExplosion != null ? sfxExplosion : sfxLand, boomPos, 0.94f, Random.Range(0.90f, 1.08f), 38f);
            ZothHaptics.PulseBoth(0.88f, 0.22f);
            ZothGlyphRain.Pulse(boomPos, new Color(1.0f, 0.45f, 0.12f, 1f));
            if (ZothRig.I != null) ZothRig.I.FlashAbility("> ENERGY CANISTER DETONATED!  [REFORMING 18s]", 1.8f);

            // Schedule chain-reaction detonation for any adjacent live canister within 4.5m
            for (int j = 0; j < canisters.Count; j++)
            {
                if (j == idx) continue;
                var other = canisters[j];
                if (!other.alive || other.chainDelay >= 0f || other.root == null) continue;
                if (Vector3.Distance(cn.root.position, other.root.position) <= 4.5f)
                {
                    other.chainDelay = 0.18f;
                    canisters[j] = other;
                }
            }
        }

        void FireBlastBeam(Vector3 start, Vector3 end)
        {
            if (blastBeam == null) return;
            blastBeam.SetPosition(0, start);
            blastBeam.SetPosition(1, end);
            blastBeam.enabled = true;
            blastBeamT = 0.14f;
        }

        // =====================================================================
        // 5i. v5.0 4 Glowing Interactive Cyber Jump-Pads (Skyward Parkour Launch)
        // =====================================================================
        void UpdateCyberJumpPads(float dt, float wt, Vector3 playerWorldPos)
        {
            // Continuous GPU spark trail while ascending from a Jump-Pad launch
            if (jumpTrailT > 0f)
            {
                jumpTrailT = Mathf.Max(0f, jumpTrailT - dt);
                jumpTrailAcc += dt;
                if (jumpTrailAcc >= 0.045f)
                {
                    jumpTrailAcc = 0f;
                    SpawnBurst(playerWorldPos + Vector3.up * 0.12f, new Color(0.18f, 0.95f, 1.0f, 1f), 7);
                }
            }

            if (jumpPads.Count == 0) return;

            bool canLaunch = !menuOpen
                && ZothPlayer.I != null
                && !(ZothCine.I != null && ZothCine.I.Playing)
                && !(ZothGame.I != null && ZothGame.I.IsDialogueOpen);

            for (int i = 0; i < jumpPads.Count; i++)
            {
                var pad = jumpPads[i];
                if (pad.root == null) continue;
                if (pad.cooldown > 0f) pad.cooldown = Mathf.Max(0f, pad.cooldown - dt);

                // Animate rising concentric neon pad rings
                float cycA = (wt * 0.95f + pad.phase) % 1f;
                float cycB = (wt * 0.95f + pad.phase + 0.5f) % 1f;
                if (pad.ringA != null)
                {
                    pad.ringA.localPosition = new Vector3(0f, 0.22f + cycA * 1.15f, 0f);
                    float sA = Mathf.Lerp(0.85f, 1.22f, cycA);
                    pad.ringA.localScale = new Vector3(sA, 1f, sA);
                    pad.ringA.localRotation = Quaternion.Euler(0f, wt * 44f, 0f);
                }
                if (pad.ringB != null)
                {
                    pad.ringB.localPosition = new Vector3(0f, 0.22f + cycB * 1.15f, 0f);
                    float sB = Mathf.Lerp(0.85f, 1.22f, cycB);
                    pad.ringB.localScale = new Vector3(sB, 1f, sB);
                    pad.ringB.localRotation = Quaternion.Euler(0f, -wt * 52f, 0f);
                }

                // Animate expanding cyan launch shock-ring
                if (pad.launchFxT > 0f && pad.launchRing != null)
                {
                    pad.launchFxT = Mathf.Max(0f, pad.launchFxT - dt);
                    float u = 1f - (pad.launchFxT / 0.55f);
                    float sc = Mathf.Lerp(1.0f, 3.6f, u);
                    pad.launchRing.localPosition = new Vector3(0f, 0.25f + u * 2.8f, 0f);
                    pad.launchRing.localScale = new Vector3(sc, 1f, sc);
                    if (pad.launchFxT <= 0f) pad.launchRing.gameObject.SetActive(false);
                }

                // Trigger skyward launch when player steps onto the glowing pad
                if (canLaunch && pad.cooldown <= 0f)
                {
                    Vector3 padPos = pad.root.position;
                    float dx = playerWorldPos.x - padPos.x;
                    float dz = playerWorldPos.z - padPos.z;
                    float dy = playerWorldPos.y - padPos.y;

                    if (dx * dx + dz * dz <= 1.28f * 1.28f && dy >= -0.35f && dy <= 1.20f)
                    {
                        pad.cooldown = 1.15f;
                        pad.launchFxT = 0.55f;
                        if (pad.launchRing != null)
                        {
                            pad.launchRing.gameObject.SetActive(true);
                            pad.launchRing.localPosition = new Vector3(0f, 0.25f, 0f);
                            pad.launchRing.localScale = Vector3.one;
                        }

                        // Launch smoothly skyward into rooftop grapple & Parkour Flow!
                        ZothPlayer.I.LaunchFromPad(14.8f, pad.horizBoost, "JUMP-PAD");

                        jumpTrailT = 0.85f;
                        jumpTrailAcc = 0f;

                        PlaySfx3D(sfxJump != null ? sfxJump : sfxBonus, padPos + Vector3.up * 0.6f, 0.88f, 1.06f, 26f);
                        ZothHaptics.PulseBoth(0.76f, 0.16f);
                        SpawnBurst(padPos + Vector3.up * 0.45f, new Color(0.18f, 0.96f, 1.0f, 1f), 32);
                        ZothGlyphRain.Pulse(padPos, new Color(0.16f, 0.95f, 1.0f, 1f));
                        if (ZothRig.I != null)
                            ZothRig.I.FlashAbility("> CYBER JUMP-PAD LAUNCH!  [L-TRIG GRAPPLE / A 2x-JUMP]", 1.85f);
                    }
                }

                jumpPads[i] = pad;
            }
        }

        // =====================================================================
        // 6. Parkour Flow & Hard-Landing Tactile 3D Audio + GPU Burst Polish
        // =====================================================================
        void UpdateParkourTactilePolish(float dt)
        {
            var pl = ZothPlayer.I;
            var rt = ZothRuntime.I;
            if (pl == null || rt == null || rt.rig == null) return;

            if (landSfxCd > 0f) landSfxCd = Mathf.Max(0f, landSfxCd - dt);

            // Celebrate parkour flow chain tier-up with subtle spatial chime + GPU spark burst
            if (pl.FlowActive && pl.FlowChain > lastFlowChain && pl.FlowChain >= 2)
            {
                float pitch = 0.96f + Mathf.Clamp(pl.FlowChain - 2, 0, 4) * 0.10f;
                PlaySfx3D(sfxBonus, rt.rig.position + Vector3.up * 1.1f, 0.45f, pitch, 14f);
                SpawnBurst(rt.rig.position + Vector3.up * 0.35f,
                    pl.FlowChain >= ZothPlayer.FlowMaxChain ? new Color(0.18f, 0.95f, 1f, 1f) : ZothPal.GD,
                    16);
            }
            lastFlowChain = pl.FlowActive ? pl.FlowChain : 1;

            // Crisp spatial landing thud + ground spark puff after big parkour drop
            float curY = rt.rig.position.y;
            float yVel = dt > 0.0001f ? (curY - prevRigY) / dt : 0f;
            if (yVel < -4.2f)
            {
                wasAirborne = true;
            }
            else if (wasAirborne && Mathf.Abs(yVel) < 0.35f && prevYVel < -2.2f && landSfxCd <= 0f)
            {
                wasAirborne = false;
                landSfxCd = 0.45f;
                PlaySfx3D(sfxLand, rt.rig.position, 0.52f, Random.Range(0.92f, 1.08f), 12f);
                SpawnBurst(rt.rig.position + Vector3.up * 0.08f, ZothPal.Accent, 10);
            }
            else if (Mathf.Abs(yVel) < 0.25f)
            {
                wasAirborne = false;
            }
            prevYVel = yVel;
            prevRigY = curY;
        }

        // =====================================================================
        // Asset Loading, PBR Shaders, GPU Particles & 3D Spatial Audio Helpers
        // =====================================================================
        Mesh LoadModelMesh(string resName)
        {
            Mesh cached;
            if (meshCache.TryGetValue(resName, out cached)) return cached;

            Mesh m = Resources.Load<Mesh>("Models/" + resName);
            if (m == null)
            {
                GameObject prefab = Resources.Load<GameObject>("Models/" + resName);
                if (prefab != null)
                {
                    var mf = prefab.GetComponentInChildren<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) m = mf.sharedMesh;
                }
            }

            if (m == null)
                Debug.LogWarning("[ZothV4] Could not load CC0 model mesh: Models/" + resName);

            meshCache[resName] = m;
            return m;
        }

        Material CreatePropMaterial(string resName, Color tint, Color accent, Color cyan,
                                    Color emission, float emissionPulse, float rough, float metal, bool uniqueInstance = false)
        {
            string key = resName + "_" + hubAccentsTheme;
            Material cached;
            if (!uniqueInstance && matCache.TryGetValue(key, out cached) && cached != null) return cached;

            Shader sh = Shader.Find("Zoth/PropPBR");
            if (sh == null) sh = ZothMat.Solid;

            var mat = new Material(sh);
            mat.name = "V4Prop_" + resName;

            Texture2D alb = Resources.Load<Texture2D>("Models/" + resName + "_alb");
            Texture2D orm = Resources.Load<Texture2D>("Models/" + resName + "_orm");
            Texture2D nrm = Resources.Load<Texture2D>("Models/" + resName + "_nor");
            if (nrm == null) nrm = Resources.Load<Texture2D>("Models/" + resName + "_normal");

            if (mat.HasProperty("_MainTex") && alb != null) mat.SetTexture("_MainTex", alb);
            if (mat.HasProperty("_OrmTex") && orm != null)
            {
                mat.SetTexture("_OrmTex", orm);
                if (mat.HasProperty("_HasOrm")) mat.SetFloat("_HasOrm", 1f);
            }
            if (mat.HasProperty("_NormalTex") && nrm != null)
            {
                mat.SetTexture("_NormalTex", nrm);
                if (mat.HasProperty("_HasNormal")) mat.SetFloat("_HasNormal", 1f);
            }
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", tint);
            if (mat.HasProperty("_Accent")) mat.SetColor("_Accent", accent);
            if (mat.HasProperty("_Cyan")) mat.SetColor("_Cyan", cyan);
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", emission);
            if (mat.HasProperty("_EmissionPulse")) mat.SetFloat("_EmissionPulse", emissionPulse);
            if (mat.HasProperty("_Roughness")) mat.SetFloat("_Roughness", rough);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metal);
            if (mat.HasProperty("_FogNear")) mat.SetFloat("_FogNear", 14f);
            if (mat.HasProperty("_FogFar")) mat.SetFloat("_FogFar", 125f);

            if (!uniqueInstance) matCache[key] = mat;
            return mat;
        }

        Material CreatePolyHavenConcreteMaterial(Color accent, Color cyan)
        {
            string key = "ph_concrete_worn_" + hubAccentsTheme;
            Material cached;
            if (matCache.TryGetValue(key, out cached) && cached != null) return cached;

            Shader sh = Shader.Find("Zoth/PropPBR");
            if (sh == null) sh = ZothMat.Solid;

            var mat = new Material(sh);
            mat.name = "V4PlinthConcrete";
            var alb = Resources.Load<Texture2D>("Textures/ph_concrete_worn");
            var nrm = Resources.Load<Texture2D>("Textures/ph_concrete_worn_normal");
            var orm = Resources.Load<Texture2D>("Textures/ph_concrete_worn_orm");

            if (mat.HasProperty("_MainTex") && alb != null) mat.SetTexture("_MainTex", alb);
            if (mat.HasProperty("_OrmTex") && orm != null)
            {
                mat.SetTexture("_OrmTex", orm);
                if (mat.HasProperty("_HasOrm")) mat.SetFloat("_HasOrm", 1f);
            }
            if (mat.HasProperty("_NormalTex") && nrm != null)
            {
                mat.SetTexture("_NormalTex", nrm);
                if (mat.HasProperty("_HasNormal")) mat.SetFloat("_HasNormal", 1f);
            }
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", new Color(0.32f, 0.34f, 0.38f, 1f));
            if (mat.HasProperty("_Accent")) mat.SetColor("_Accent", accent);
            if (mat.HasProperty("_Cyan")) mat.SetColor("_Cyan", cyan);
            if (mat.HasProperty("_Roughness")) mat.SetFloat("_Roughness", 0.68f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 0.18f);
            if (mat.HasProperty("_UvScale")) mat.SetFloat("_UvScale", 1.5f);
            if (mat.HasProperty("_FogNear")) mat.SetFloat("_FogNear", 14f);
            if (mat.HasProperty("_FogFar")) mat.SetFloat("_FogFar", 120f);

            matCache[key] = mat;
            return mat;
        }

        static GameObject AttachMeshChild(Transform parent, string name, Mesh mesh, Material mat,
                                          Vector3 localPos, Quaternion localRot, Vector3 localScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale    = localScale;
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.allowOcclusionWhenDynamic = false;
            return go;
        }

        void EnsureParticleMaterial()
        {
            if (particleMat != null) return;

            // Procedural 32x32 smooth radial glow sprite
            particleTex = new Texture2D(32, 32, TextureFormat.RGBA32, false);
            particleTex.wrapMode = TextureWrapMode.Clamp;
            var pixels = new Color[32 * 32];
            for (int y = 0; y < 32; y++)
            {
                for (int x = 0; x < 32; x++)
                {
                    float u = (x + 0.5f) / 32f * 2f - 1f;
                    float v = (y + 0.5f) / 32f * 2f - 1f;
                    float a = Mathf.Clamp01(1f - (u * u + v * v));
                    a = a * a;
                    pixels[y * 32 + x] = new Color(1f, 1f, 1f, a);
                }
            }
            particleTex.SetPixels(pixels);
            particleTex.Apply(false, true);

            Shader sh = Shader.Find("Zoth/V4Particle");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            particleMat = new Material(sh);
            particleMat.name = "ZothV4ParticleMat";
            particleMat.mainTexture = particleTex;

            // Reusable one-shot burst ParticleSystem
            var bGo = new GameObject("ZothV4BurstPS");
            bGo.transform.SetParent(transform, false);
            burstPs = bGo.AddComponent<ParticleSystem>();
            var main = burstPs.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.55f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.maxParticles = 96;

            var em = burstPs.emission;
            em.enabled = false;

            var shape = burstPs.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.08f;

            var colOverLife = burstPs.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;

            var psr = bGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = particleMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;

            // Dedicated high-energy GPU explosion shockwave burst for destructible canisters
            var sGo = new GameObject("ZothV5ShockwavePS");
            sGo.transform.SetParent(transform, false);
            shockwavePs = sGo.AddComponent<ParticleSystem>();
            var sm = shockwavePs.main;
            sm.playOnAwake = false;
            sm.loop = false;
            sm.simulationSpace = ParticleSystemSimulationSpace.World;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.05f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(3.4f, 9.2f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.11f, 0.34f);
            sm.gravityModifier = 0.42f;
            sm.maxParticles = 192;

            var sem = shockwavePs.emission;
            sem.enabled = false;

            var ssh = shockwavePs.shape;
            ssh.shapeType = ParticleSystemShapeType.Sphere;
            ssh.radius = 0.28f;

            var scol = shockwavePs.colorOverLifetime;
            scol.enabled = true;
            var sgrad = new Gradient();
            sgrad.SetKeys(
                new GradientColorKey[]
                {
                    new GradientColorKey(new Color(1.0f, 0.96f, 0.72f, 1f), 0.0f),
                    new GradientColorKey(new Color(1.0f, 0.46f, 0.10f, 1f), 0.35f),
                    new GradientColorKey(new Color(0.18f, 0.92f, 1.0f, 1f), 1.0f)
                },
                new GradientAlphaKey[]
                {
                    new GradientAlphaKey(1.0f, 0.0f),
                    new GradientAlphaKey(0.85f, 0.45f),
                    new GradientAlphaKey(0.0f, 1.0f)
                });
            scol.color = sgrad;

            var spsr = sGo.GetComponent<ParticleSystemRenderer>();
            spsr.sharedMaterial = particleMat;
            spsr.shadowCastingMode = ShadowCastingMode.Off;
            spsr.receiveShadows = false;

            // Reusable trigger-blast plasma bolt LineRenderer for aiming at canisters
            if (blastBeam == null)
            {
                var bbGo = new GameObject("ZothV5BlastBeam");
                bbGo.transform.SetParent(transform, false);
                blastBeam = bbGo.AddComponent<LineRenderer>();
                blastBeam.positionCount = 2;
                blastBeam.startWidth = 0.032f;
                blastBeam.endWidth = 0.014f;
                blastBeam.useWorldSpace = true;
                var bSh = Shader.Find("Sprites/Default");
                blastBeam.sharedMaterial = new Material(bSh != null ? bSh : ZothMat.Lattice);
                blastBeam.startColor = new Color(0.20f, 0.96f, 1.0f, 0.98f);
                blastBeam.endColor   = new Color(1.0f, 0.56f, 0.14f, 0.98f);
                blastBeam.enabled = false;
            }
        }

        ParticleSystem AttachAmbientParticles(Transform parent, string name, Vector3 localPos, Color col,
                                              float rate, float lifetime, float size, float radius, float speedY)
        {
            if (particleMat == null) EnsureParticleMaterial();

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = lifetime;
            main.startSpeed = Mathf.Abs(speedY);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.65f, size * 1.25f);
            main.startColor = new Color(col.r, col.g, col.b, 0.85f);
            main.maxParticles = 32;

            var em = ps.emission;
            em.rateOverTime = rate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = 0f;
            vel.y = speedY;
            vel.z = 0f;

            var colLife = ps.colorOverLifetime;
            colLife.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0f, 1f) });
            colLife.color = g;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = particleMat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            return ps;
        }

        void SpawnBurst(Vector3 worldPos, Color col, int count)
        {
            if (burstPs == null) return;
            burstPs.transform.position = worldPos;
            var main = burstPs.main;
            main.startColor = new Color(col.r, col.g, col.b, 0.95f);
            burstPs.Emit(count);
        }

        void SpawnExplosionShockwave(Vector3 worldPos)
        {
            if (shockwavePs != null)
            {
                shockwavePs.transform.position = worldPos;
                var sm = shockwavePs.main;
                sm.startColor = new Color(1.0f, 0.72f, 0.22f, 1f);
                shockwavePs.Emit(52);
                sm.startColor = new Color(0.24f, 0.95f, 1.0f, 1f);
                shockwavePs.Emit(24);
            }
            SpawnBurst(worldPos + Vector3.up * 0.25f, new Color(1.0f, 0.42f, 0.10f, 1f), 30);
        }

        // =====================================================================
        // v5.0 Stereo Shader Helpers & UV-Mapped Procedural Meshes
        // =====================================================================
        void EnsureV5SharedMeshes()
        {
            if (shadowBlobMesh == null)      shadowBlobMesh      = BuildUVQuadXZ("V5ShadowBlobQuad", 1f, 1f);
            if (holoRingOuterMesh == null)   holoRingOuterMesh   = BuildHoloRingMesh("V5HoloRingOuter", 1.55f, 0.24f, 32);
            if (holoRingInnerMesh == null)   holoRingInnerMesh   = BuildHoloRingMesh("V5HoloRingInner", 1.24f, 0.16f, 28);
            if (holoScanCylMesh == null)     holoScanCylMesh     = BuildHoloRingMesh("V5HoloScanCyl",   1.0f,  1.0f,  24);
            if (shockRingMesh == null)       shockRingMesh       = BuildHoloRingMesh("V5ShockRing",     1.0f,  0.32f, 32);
            if (searchlightConeMesh == null) searchlightConeMesh = BuildVolumetricConeMesh("V5SearchCone", 0.48f, 8.2f, 94f, 20);
            if (cruiserMesh == null)         cruiserMesh         = BuildCruiserMesh("V5SkywayCruiser");
        }

        GameObject SpawnContactShadow(Transform parent, Vector3 localPos, float diameter, float darkness = 0.58f)
        {
            Shader sh = Shader.Find("QuestSuite/ShadowBlob");
            if (sh == null) return null;
            if (shadowBlobMesh == null) shadowBlobMesh = BuildUVQuadXZ("V5ShadowBlobQuad", 1f, 1f);

            int dBucket = Mathf.RoundToInt(Mathf.Clamp(darkness, 0.1f, 0.9f) * 100f);
            string key = "shadowblob_" + dBucket;
            Material mat;
            if (!matCache.TryGetValue(key, out mat) || mat == null)
            {
                mat = new Material(sh);
                mat.name = "V5ShadowBlob_" + dBucket;
                mat.SetFloat("_Darkness", dBucket * 0.01f);
                matCache[key] = mat;
            }

            return AttachMeshChild(parent, "ContactShadow", shadowBlobMesh, mat,
                new Vector3(localPos.x, localPos.y + 0.016f, localPos.z),
                Quaternion.identity,
                new Vector3(diameter, 1f, diameter));
        }

        static Material CreateHoloGlassMaterial(string name, Color tint, Color accent, float scanSpeed)
        {
            Shader sh = Shader.Find("QuestSuite/HoloGlass");
            if (sh != null)
            {
                var mat = new Material(sh);
                mat.name = name;
                mat.SetColor("_Tint", tint);
                mat.SetColor("_Accent", accent);
                mat.SetFloat("_ScanSpeed", scanSpeed);
                return mat;
            }
            return ZothMat.Lines(name + "_fallback", accent, 1.3f, 6f, 110f, 0.25f);
        }

        static Mesh BuildUVQuadXY(string name, float w, float h)
        {
            float hw = w * 0.5f, hh = h * 0.5f;
            var m = new Mesh();
            m.name = name;
            m.vertices = new Vector3[]
            {
                new Vector3(-hw, -hh, 0f),
                new Vector3( hw, -hh, 0f),
                new Vector3( hw,  hh, 0f),
                new Vector3(-hw,  hh, 0f),
            };
            m.normals = new Vector3[]
            {
                new Vector3(0f, 0f, -1f),
                new Vector3(0f, 0f, -1f),
                new Vector3(0f, 0f, -1f),
                new Vector3(0f, 0f, -1f),
            };
            m.uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            m.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildUVQuadXZ(string name, float w, float d)
        {
            float hw = w * 0.5f, hd = d * 0.5f;
            var m = new Mesh();
            m.name = name;
            m.vertices = new Vector3[]
            {
                new Vector3(-hw, 0f, -hd),
                new Vector3( hw, 0f, -hd),
                new Vector3( hw, 0f,  hd),
                new Vector3(-hw, 0f,  hd),
            };
            m.normals = new Vector3[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(1f, 1f),
                new Vector2(0f, 1f),
            };
            m.triangles = new int[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildSubdividedWaterGrid(string name, float w, float d, int segX, int segZ)
        {
            int vx = segX + 1, vz = segZ + 1;
            var verts = new Vector3[vx * vz];
            var norms = new Vector3[vx * vz];
            var uvs   = new Vector2[vx * vz];
            var tris  = new int[segX * segZ * 6];

            for (int iz = 0; iz < vz; iz++)
            {
                float v = (float)iz / segZ;
                float z = (v - 0.5f) * d;
                for (int ix = 0; ix < vx; ix++)
                {
                    float u = (float)ix / segX;
                    float x = (u - 0.5f) * w;
                    int k = iz * vx + ix;
                    verts[k] = new Vector3(x, 0f, z);
                    norms[k] = Vector3.up;
                    uvs[k]   = new Vector2(u, v);
                }
            }

            int t = 0;
            for (int iz = 0; iz < segZ; iz++)
            {
                for (int ix = 0; ix < segX; ix++)
                {
                    int a = iz * vx + ix;
                    int b = a + 1;
                    int c = a + vx;
                    int e = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = e;
                }
            }

            var m = new Mesh();
            m.name = name;
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildHoloRingMesh(string name, float radius, float height, int segs)
        {
            int cols = segs + 1;
            var verts = new Vector3[cols * 2];
            var norms = new Vector3[cols * 2];
            var uvs   = new Vector2[cols * 2];
            var tris  = new int[segs * 6];
            float hh = height * 0.5f;

            for (int i = 0; i <= segs; i++)
            {
                float u = (float)i / segs;
                float ang = u * Mathf.PI * 2f;
                float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                Vector3 n = new Vector3(cs, 0f, sn);
                int idx = i * 2;
                verts[idx]     = new Vector3(cs * radius, -hh, sn * radius);
                verts[idx + 1] = new Vector3(cs * radius,  hh, sn * radius);
                norms[idx]     = n;
                norms[idx + 1] = n;
                // Keep uv.x in [0.10, 0.90] so HoloGlass highlights crisp top/bottom borders with no vertical seam
                float ux = Mathf.Lerp(0.10f, 0.90f, u);
                uvs[idx]     = new Vector2(ux, 0f);
                uvs[idx + 1] = new Vector2(ux, 1f);
            }

            int t = 0;
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                tris[t++] = a; tris[t++] = b; tris[t++] = c;
                tris[t++] = b; tris[t++] = d; tris[t++] = c;
            }

            var m = new Mesh();
            m.name = name;
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildVolumetricConeMesh(string name, float baseR, float topR, float length, int segs)
        {
            int cols = segs + 1;
            var verts = new Vector3[cols * 2];
            var norms = new Vector3[cols * 2];
            var uvs   = new Vector2[cols * 2];
            var tris  = new int[segs * 6];

            for (int i = 0; i <= segs; i++)
            {
                float u = (float)i / segs;
                float ang = u * Mathf.PI * 2f;
                float cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                Vector3 n = new Vector3(cs, sn, -0.08f).normalized;
                int idx = i * 2;
                verts[idx]     = new Vector3(cs * baseR, sn * baseR, 0f);
                verts[idx + 1] = new Vector3(cs * topR,  sn * topR,  length);
                norms[idx]     = n;
                norms[idx + 1] = n;
                // Keep UVs inside [0.12, 0.88] so QuestSuite/HoloGlass renders smooth volumetric haze without hard borders
                uvs[idx]     = new Vector2(Mathf.Lerp(0.12f, 0.88f, u), 0.12f);
                uvs[idx + 1] = new Vector2(Mathf.Lerp(0.12f, 0.88f, u), 0.88f);
            }

            int t = 0;
            for (int i = 0; i < segs; i++)
            {
                int a = i * 2;
                int b = a + 1;
                int c = a + 2;
                int d = a + 3;
                tris[t++] = a; tris[t++] = b; tris[t++] = c;
                tris[t++] = b; tris[t++] = d; tris[t++] = c;
            }

            var m = new Mesh();
            m.name = name;
            m.vertices = verts;
            m.normals = norms;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateBounds();
            return m;
        }

        static Mesh BuildCruiserMesh(string name)
        {
            // Sleek sculpted Blade-Runner cyber-spinner wedge chassis (+Z nose, twin nacelles)
            var verts = new List<Vector3>();
            var uvs   = new List<Vector2>();
            var tris  = new List<int>();

            System.Action<Vector3, Vector3, Vector3> addTri = (a, b, c) =>
            {
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 0f));
                uvs.Add(new Vector2(0.5f, 1f));
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            };
            System.Action<Vector3, Vector3, Vector3, Vector3> addQuad = (a, b, c, d) =>
            {
                addTri(a, b, c);
                addTri(a, c, d);
            };

            Vector3 nose   = new Vector3( 0.00f,  0.04f,  2.10f);
            Vector3 topF   = new Vector3( 0.00f,  0.46f,  0.65f);
            Vector3 topB   = new Vector3( 0.00f,  0.38f, -1.55f);
            Vector3 botF   = new Vector3( 0.00f, -0.22f,  1.25f);
            Vector3 botB   = new Vector3( 0.00f, -0.24f, -1.65f);
            Vector3 wingL  = new Vector3(-1.35f, -0.02f, -1.35f);
            Vector3 wingR  = new Vector3( 1.35f, -0.02f, -1.35f);
            Vector3 cheekL = new Vector3(-0.72f,  0.12f,  0.45f);
            Vector3 cheekR = new Vector3( 0.72f,  0.12f,  0.45f);

            // Upper fuselage & swept delta wings
            addTri(nose, cheekR, topF);
            addTri(nose, topF, cheekL);
            addQuad(topF, cheekR, wingR, topB);
            addQuad(cheekL, topF, topB, wingL);

            // Lower fuselage belly
            addTri(nose, botF, cheekR);
            addTri(nose, cheekL, botF);
            addQuad(botF, botB, wingR, cheekR);
            addQuad(cheekL, wingL, botB, botF);

            // Rear thruster transom
            addTri(topB, wingR, botB);
            addTri(topB, botB, wingL);

            var m = new Mesh();
            m.name = name;
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        public static void PlaySfx3D(AudioClip clip, Vector3 worldPos, float volume = 0.7f, float pitch = 1f, float maxDist = 18f)
        {
            if (clip == null || AudioListener.volume <= 0.001f) return;
            var go = new GameObject("ZothV4_Sfx3D");
            go.transform.position = worldPos;
            var src = go.AddComponent<AudioSource>();
            src.clip = clip;
            src.volume = Mathf.Clamp01(volume);
            src.pitch = Mathf.Clamp(pitch, 0.5f, 1.8f);
            src.spatialBlend = 1.0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
            src.minDistance = 1.2f;
            src.maxDistance = maxDist;
            src.dopplerLevel = 0f;
            src.playOnAwake = false;
            src.Play();
            Destroy(go, clip.length / Mathf.Max(0.5f, src.pitch) + 0.15f);
        }

        Vector3 GetHeadPos()
        {
            if (ZothRuntime.I != null && ZothRuntime.I.head != null) return ZothRuntime.I.head.position;
            if (mainCam != null) return mainCam.transform.position;
            return Vector3.zero;
        }
    }
}
