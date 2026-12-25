using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zoth
{
    // =========================================================================
    // ZothAgentArt v8.0 — Full 3D Sculpted Multi-Part PBR RPG Character Engine.
    //
    // Replaces flat 96x96 2D pixel billboards with sculpted multi-layer 3D PBR
    // cyber-fantasy RPG characters built from Blender-sculpted modular meshes:
    //   * Obsidian brushed carbon-titanium armor/cloak shell (QuestSuite/StereoPBR)
    //   * Separate emissive luminous core/lapel/trim/visor/eyes mesh per archetype
    //   * Distinct silhouettes across all 20+ cast members:
    //       - Sentinel Helm Knights (Vigil, Nexus, Athena, Kai, Mercury)
    //       - Deep Hooded Alchemists (1nc0gn30, 03ng0cn1, Onyx, Chronos)
    //       - Foxfire Kitsune with white fox mask & 5 sweeping luminous tails
    //       - Winged Cyber-Seraphs (Aquila, Draco, Aether)
    //       - Heavy Forge Titans with Siege Armor & War-Hammer (Ignis, Leviathan, Lycan, Scorpius, Kraken)
    //       - Armored Cyber-Pets with glowing visors (Pixel-Neko, Pixel-Shiba)
    //       - Floating Spirit Drone (Ghostbyte, Radical-Minion)
    //   * Signature 3D held weapons (Truth-Staff, Runeblade, Forge War-Hammer)
    //   * Living animation: breathing torso, smooth head-tracking toward player,
    //     tail/wing sway, spinning sacred-cyber pedestal, and floating golden
    //     3D Quest / Shop / Warp / Crew beacon diamond above their head.
    //   * Large, razor-sharp SDF TextMeshPro RPG Nameplates (NAME + CLASS ROLE +
    //     interactive "[R-TRIG] TALK" proximity prompt) with distance scaling.
    // =========================================================================
    public class ZothAgentArt : MonoBehaviour
    {
        static ZothAgentArt live;

        class CharacterInst
        {
            public string id;
            public Transform root;
            public Transform rigBody;
            public Transform headPivot;
            public Transform extraAnim;   // tails / wings / weapon glow
            public Transform plateRoot;
            public TextMeshPro nameTmp;
            public TextMeshPro roleTmp;
            public Transform questIcon;
            public Transform pedestalOuter;
            public Transform pedestalInner;
            public Material glowMat;
            public float phase;
            public float prox;
            public float baseYaw;
            public float heightOffset;
            public bool isPet;
            public bool isFloating;
            public bool extraSpinsZ;
            public int lastQuestVersion = -1;
        }

        static Mesh pedestalOuterMesh, pedestalInnerMesh, questDiamondMesh;
        static Material pedestalMat, questDiamondMat;

        readonly List<CharacterInst> chars = new List<CharacterInst>();
        Camera cam;

        public static bool Has(string id)
        {
            return !string.IsNullOrEmpty(id);
        }

        public static int Placed { get { return live == null ? 0 : live.chars.Count; } }

        public static ZothAgentArt Attach(Transform parent, Camera camera)
        {
            if (live != null) return live;
            var go = new GameObject("ZothAgentArt");
            go.transform.SetParent(parent, false);
            live = go.AddComponent<ZothAgentArt>();
            live.cam = camera;
            return live;
        }

        // ---- Reusable 3D Sculpted Character Builder (used by World NPCs, Cutscenes, 03ng0cn1 Boss, & RPG Sheet!) ----
        public static GameObject BuildCharacterModel(
            Transform parent, string id, Color accent, bool crimsonMode,
            out Transform headPivot, out Transform extraAnim, out Material glowMat,
            ZothUI.ArmorPalette? customPalette = null)
        {
            headPivot = null;
            extraAnim = null;

            string key = (id ?? "").ToLowerInvariant();
            bool isPet = key == "pixel-neko" || key == "pixel-shiba";
            bool isFloat = key == "ghostbyte" || key == "radical-minion";
            bool isTitan = key == "ignis" || key == "leviathan" || key == "lycan" || key == "scorpius" || key == "kraken";
            bool isKitsune = key == "kitsune";
            bool isWinged = key == "aquila" || key == "draco" || key == "aether";
            bool isHood = key == "me" || key == "copy" || key == "onyx" || key == "chronos";

            Color baseArmorCol = customPalette.HasValue
                ? customPalette.Value.armor
                : crimsonMode
                    ? new Color(0.18f, 0.05f, 0.06f, 1f)
                    : Color.Lerp(new Color(0.18f, 0.21f, 0.27f, 1f), accent, 0.16f);

            Color trimCol = customPalette.HasValue
                ? customPalette.Value.trim
                : (crimsonMode ? new Color(1.0f, 0.18f, 0.14f, 1f) : accent);

            Color eyeCol = customPalette.HasValue
                ? customPalette.Value.glow
                : (crimsonMode ? new Color(1.0f, 0.16f, 0.12f, 1f) : Color.Lerp(accent, new Color(0.24f, 0.96f, 1f, 1f), 0.35f));

            float metal = customPalette.HasValue ? customPalette.Value.metallic : (isTitan ? 0.84f : 0.72f);
            float rough = customPalette.HasValue ? customPalette.Value.roughness : 0.24f;
            string tex = isTitan ? "Textures/vr_avatar_bronze" : (isPet ? "Textures/vr_avatar_leather" : "Textures/vr_avatar_carbon");

            var armorMat = ZothUI.CreateArmorMat("char.armor." + key, baseArmorCol, trimCol, metal, rough, tex);
            glowMat = ZothUI.CreateEmissivePbrMat("char.glow." + key, trimCol, crimsonMode ? 2.1f : 1.55f, 2.2f, true);
            var visorMat = ZothUI.CreateEmissivePbrMat("char.visor." + key, eyeCol, 2.2f, 3.0f, false);

            var rig = new GameObject("rpgModel." + key);
            rig.transform.SetParent(parent, false);

            if (isPet)
            {
                float petScale = key == "pixel-neko" ? 1.08f : 1.02f;
                rig.transform.localScale = Vector3.one * petScale;
                ZothUI.AttachMesh(rig.transform, "petBody", ZothUI.LoadModel("rpg_cyber_pet"), armorMat, Vector3.zero, Quaternion.identity, Vector3.one);
                ZothUI.AttachMesh(rig.transform, "petAccents", ZothUI.LoadModel("rpg_pet_accents"), visorMat, Vector3.zero, Quaternion.identity, Vector3.one);
                headPivot = rig.transform;
                return rig;
            }

            if (isFloat)
            {
                var bodyGo = new GameObject("floatCore");
                bodyGo.transform.SetParent(rig.transform, false);
                bodyGo.transform.localPosition = new Vector3(0f, 1.38f, 0f);
                bodyGo.transform.localScale = Vector3.one * (key == "radical-minion" ? 0.92f : 1.05f);
                ZothUI.AttachMesh(bodyGo.transform, "spiritShell", ZothUI.LoadModel("rpg_ghostbyte"), armorMat, Vector3.zero, Quaternion.identity, Vector3.one);
                ZothUI.AttachMesh(bodyGo.transform, "spiritEyes", ZothUI.LoadModel("rpg_ghostbyte_eyes"), visorMat, Vector3.zero, Quaternion.identity, Vector3.one);
                headPivot = bodyGo.transform;
                extraAnim = bodyGo.transform;
                return rig;
            }

            // Humanoid Alchemist or Heavy Forge Titan
            if (isTitan)
            {
                ZothUI.AttachMesh(rig.transform, "titanBody", ZothUI.LoadModel("rpg_titan_body"), armorMat, Vector3.zero, Quaternion.identity, Vector3.one);
                ZothUI.AttachMesh(rig.transform, "titanAccents", ZothUI.LoadModel("rpg_titan_accents"), glowMat, Vector3.zero, Quaternion.identity, Vector3.one);
            }
            else
            {
                ZothUI.AttachMesh(rig.transform, "alchBody", ZothUI.LoadModel("rpg_alchemist_body"), armorMat, Vector3.zero, Quaternion.identity, Vector3.one);
                ZothUI.AttachMesh(rig.transform, "alchAccents", ZothUI.LoadModel("rpg_alchemist_accents"), glowMat, Vector3.zero, Quaternion.identity, Vector3.one);
            }

            // Articulated Head Pivot (smoothly tracks the VR player!)
            var hp = new GameObject("headPivot");
            hp.transform.SetParent(rig.transform, false);
            hp.transform.localPosition = new Vector3(0f, isTitan ? 1.56f : 1.43f, 0f);
            float hScale = isTitan ? 1.14f : 1.02f;
            hp.transform.localScale = Vector3.one * hScale;
            headPivot = hp.transform;

            if (isKitsune)
            {
                var ivoryMaskMat = ZothUI.CreateArmorMat("char.kitsuneMask", new Color(0.92f, 0.89f, 0.94f, 1f), trimCol, 0.25f, 0.24f, "");
                ZothUI.AttachMesh(hp.transform, "kitsuneHead", ZothUI.LoadModel("rpg_head_kitsune"), ivoryMaskMat, Vector3.zero, Quaternion.identity, Vector3.one);
                ZothUI.AttachMesh(hp.transform, "kitsuneEyes", ZothUI.LoadModel("rpg_head_hood_eyes"), visorMat, new Vector3(0f, 0f, 0.03f), Quaternion.identity, Vector3.one);

                var tailsGo = new GameObject("kitsuneTails");
                tailsGo.transform.SetParent(rig.transform, false);
                tailsGo.transform.localPosition = new Vector3(0f, 0.88f, -0.06f);
                ZothUI.AttachMesh(tailsGo.transform, "tailsMesh", ZothUI.LoadModel("rpg_kitsune_tails"), glowMat, Vector3.zero, Quaternion.identity, Vector3.one);
                extraAnim = tailsGo.transform;
            }
            else if (isHood)
            {
                ZothUI.AttachMesh(hp.transform, "hoodHead", ZothUI.LoadModel("rpg_head_hood"), armorMat, Vector3.zero, Quaternion.identity, Vector3.one);
                ZothUI.AttachMesh(hp.transform, "hoodEyes", ZothUI.LoadModel("rpg_head_hood_eyes"), visorMat, Vector3.zero, Quaternion.identity, Vector3.one);
            }
            else
            {
                ZothUI.AttachMesh(hp.transform, "helmHead", ZothUI.LoadModel("rpg_head_helm"), armorMat, Vector3.zero, Quaternion.identity, Vector3.one);
                ZothUI.AttachMesh(hp.transform, "helmVisor", ZothUI.LoadModel("rpg_head_visor_glow"), visorMat, Vector3.zero, Quaternion.identity, Vector3.one);
            }

            // Swept Sculpted Cyber-Seraph Wings (Aquila, Draco, Aether)
            if (isWinged)
            {
                var wingsGo = new GameObject("cyberWings");
                wingsGo.transform.SetParent(rig.transform, false);
                wingsGo.transform.localPosition = new Vector3(0f, isTitan ? 1.38f : 1.24f, 0f);
                ZothUI.AttachMesh(wingsGo.transform, "wingsMesh", ZothUI.LoadModel("rpg_cyber_wings"), glowMat, Vector3.zero, Quaternion.identity, Vector3.one);
                extraAnim = wingsGo.transform;
            }
            // v9.0 Clockwork Astrolabe Gear Halo (Chronos & Nexus)
            else if (key == "chronos" || key == "nexus")
            {
                Mesh haloMesh = ZothUI.LoadModel("rpg_clock_halo");
                if (haloMesh != null)
                {
                    var haloGo = new GameObject("clockHalo");
                    haloGo.transform.SetParent(rig.transform, false);
                    haloGo.transform.localPosition = new Vector3(0f, 1.48f, -0.26f);
                    float hSc = key == "chronos" ? 0.98f : 0.84f;
                    ZothUI.AttachMesh(haloGo.transform, "haloMesh", haloMesh, glowMat, Vector3.zero, Quaternion.identity, Vector3.one * hSc);
                    extraAnim = haloGo.transform;
                }
            }
            // v9.0 4-Arm Optical Fiber Pincer Exo-Pack (Kraken & Scorpius)
            else if (key == "kraken" || key == "scorpius")
            {
                Mesh packMesh = ZothUI.LoadModel("rpg_kraken_pack");
                if (packMesh != null)
                {
                    var packGo = new GameObject("krakenPack");
                    packGo.transform.SetParent(rig.transform, false);
                    packGo.transform.localPosition = new Vector3(0f, 1.24f, -0.22f);
                    ZothUI.AttachMesh(packGo.transform, "packMesh", packMesh, glowMat, Vector3.zero, Quaternion.identity, Vector3.one * 1.05f);
                    extraAnim = packGo.transform;
                }
            }

            // v9.0 Athena's Left-Forearm Cyber-Aegis Holo-Shield
            if (key == "athena")
            {
                Mesh shMesh = ZothUI.LoadModel("rpg_weapon_shield");
                if (shMesh != null)
                {
                    ZothUI.AttachMesh(rig.transform, "aegisShield", shMesh, visorMat,
                        new Vector3(-0.40f, 0.96f, 0.14f), Quaternion.Euler(8f, -24f, 6f), Vector3.one * 0.82f);
                }
            }

            // Signature 3D Held RPG Weapon / Relic per character role!
            if (key == "ignis" || key == "draco" || key == "leviathan")
            {
                ZothUI.AttachMesh(rig.transform, "warHammer", ZothUI.LoadModel("rpg_weapon_hammer"), glowMat,
                    new Vector3(isTitan ? 0.45f : 0.36f, 0.14f, 0.18f), Quaternion.Euler(6f, 0f, -4f), Vector3.one);
            }
            else if (key == "kai" || key == "copy" || key == "onyx" || key == "me")
            {
                ZothUI.AttachMesh(rig.transform, "runebladeR", ZothUI.LoadModel("rpg_weapon_blade"), visorMat,
                    new Vector3(0.34f, 0.68f, 0.18f), Quaternion.Euler(26f, 0f, -8f), Vector3.one);
                if (key == "copy")
                {
                    // Crimson Mirror Phantom dual-wields twin red runeblades!
                    ZothUI.AttachMesh(rig.transform, "runebladeL", ZothUI.LoadModel("rpg_weapon_blade"), visorMat,
                        new Vector3(-0.34f, 0.68f, 0.18f), Quaternion.Euler(26f, 0f, 8f), Vector3.one);
                }
            }
            else if (key == "vigil" || key == "nexus" || key == "kitsune" || key == "athena" || key == "chronos" || key == "aether")
            {
                ZothUI.AttachMesh(rig.transform, "relayStaff", ZothUI.LoadModel("rpg_weapon_staff"), glowMat,
                    new Vector3(0.38f, 0.04f, 0.16f), Quaternion.Euler(4f, 0f, -3f), Vector3.one);
            }

            return rig;
        }

        // ---- Place a full 3D RPG NPC in the world ----
        public static GameObject Place(GameObject zoneRoot, in AgentDef def, float groundY)
        {
            if (live == null) return null;

            var root = new GameObject("agent." + def.id);
            var rt = root.transform;
            if (zoneRoot != null) rt.SetParent(zoneRoot.transform, false);
            rt.localPosition = new Vector3(def.x, groundY, def.z);
            float baseYaw = def.hasFace ? def.face * Mathf.Rad2Deg : Mathf.Atan2(-def.x, -def.z) * Mathf.Rad2Deg;
            rt.localRotation = Quaternion.Euler(0f, baseYaw, 0f);

            Color ink = ZothCine.InkOf(def.id);
            Transform headPivot, extraAnim;
            Material glowMat;
            var modelGo = BuildCharacterModel(rt, def.id, ink, def.id == "copy", out headPivot, out extraAnim, out glowMat);

            string key = (def.id ?? "").ToLowerInvariant();
            bool isPet = key == "pixel-neko" || key == "pixel-shiba";
            bool isFloat = key == "ghostbyte" || key == "radical-minion";
            bool isTitan = key == "ignis" || key == "leviathan" || key == "lycan" || key == "scorpius" || key == "kraken";
            float nameY = isPet ? 1.48f : (isTitan ? 2.48f : 2.26f);

            // ---- 3D Sacred-Cyber Pedestal Rings grounding every RPG character ----
            EnsurePedestalAssets();
            var pedOuter = new GameObject("pedestalOuter");
            pedOuter.transform.SetParent(rt, false);
            pedOuter.transform.localPosition = new Vector3(0f, 0.035f, 0f);
            pedOuter.AddComponent<MeshFilter>().sharedMesh = pedestalOuterMesh;
            var pomr = pedOuter.AddComponent<MeshRenderer>();
            pomr.sharedMaterial = pedestalMat;
            pomr.shadowCastingMode = ShadowCastingMode.Off;
            pomr.receiveShadows = false;

            var pedInner = new GameObject("pedestalInner");
            pedInner.transform.SetParent(rt, false);
            pedInner.transform.localPosition = new Vector3(0f, 0.065f, 0f);
            pedInner.AddComponent<MeshFilter>().sharedMesh = pedestalInnerMesh;
            var pimr = pedInner.AddComponent<MeshRenderer>();
            pimr.sharedMaterial = pedestalMat;
            pimr.shadowCastingMode = ShadowCastingMode.Off;
            pimr.receiveShadows = false;

            // ---- Floating 3D Quest / Shop / Warp Diamond Beacon above NPC ----
            var qIcon = new GameObject("questDiamond");
            qIcon.transform.SetParent(rt, false);
            qIcon.transform.localPosition = new Vector3(0f, nameY + 0.50f, 0f);
            qIcon.AddComponent<MeshFilter>().sharedMesh = questDiamondMesh;
            var qmr = qIcon.AddComponent<MeshRenderer>();
            qmr.sharedMaterial = questDiamondMat;
            qmr.shadowCastingMode = ShadowCastingMode.Off;
            qmr.receiveShadows = false;
            qIcon.SetActive(false);

            // ---- LARGE, CRISP SDF TextMeshPro RPG Nameplate (NAME + ROLE + TALK PROMPT) ----
            var plateRoot = new GameObject("rpgNameplate");
            plateRoot.transform.SetParent(rt, false);
            plateRoot.transform.localPosition = new Vector3(0f, nameY, 0f);

            Material pMat, bMat;
            ZothUI.CreatePanel(plateRoot.transform, "bg", new Vector3(0f, 0f, 0.01f), 1.08f, 0.36f,
                new Color(0.010f, 0.018f, 0.036f, 0.86f), ink, true, out pMat, out bMat);

            string display = ZothCine.LabelOf(def.id).ToUpperInvariant();
            string role = ZothUI.RoleOf(def.id);

            var nameTmp = ZothUI.CreateText(plateRoot.transform, "name", display, new Vector3(0f, 0.065f, -0.008f),
                1.02f, 0.16f, 0.95f, TextAlignmentOptions.Center, Color.Lerp(ink, Color.white, 0.28f), true, true, 0.55f);
            var roleTmp = ZothUI.CreateText(plateRoot.transform, "role", role, new Vector3(0f, -0.075f, -0.008f),
                1.02f, 0.14f, 0.58f, TextAlignmentOptions.Center, new Color(0.76f, 0.92f, 1.0f, 1f), true, true, 0.36f);

            live.chars.Add(new CharacterInst
            {
                id = def.id,
                root = rt,
                rigBody = modelGo.transform,
                headPivot = headPivot,
                extraAnim = extraAnim,
                plateRoot = plateRoot.transform,
                nameTmp = nameTmp,
                roleTmp = roleTmp,
                questIcon = qIcon.transform,
                pedestalOuter = pedOuter.transform,
                pedestalInner = pedInner.transform,
                glowMat = glowMat,
                phase = Random.value * 6.28f,
                baseYaw = baseYaw,
                heightOffset = nameY,
                isPet = isPet,
                isFloating = isFloat,
                extraSpinsZ = (key == "chronos" || key == "nexus")
            });
            return root;
        }

        // Fast aim-lock helper for ZothRig world reticle (zero allocations)
        public static string FindAimedNpc(Vector3 headPos, Vector3 origin, Vector3 dir, float maxDist, out Vector3 reticleWorld)
        {
            reticleWorld = Vector3.zero;
            var rt = ZothRuntime.I;
            if (rt == null || rt.current == null) return null;
            string zId = rt.current.id;
            string bestId = null;
            float bestScore = 999f;
            for (int i = 0; i < ZothAgents.Count; i++)
            {
                var def = ZothAgents.Roster[i];
                if (def.zone != zId) continue;
                Vector3 wp = rt.current.ToWorld(new Vector3(def.x, rt.current.h(def.x, def.z) + 1.32f, def.z));
                float d = Vector3.Distance(headPos, wp);
                if (d > maxDist) continue;
                Vector3 to = wp - origin;
                float along = Vector3.Dot(to, dir);
                if (along < 0.25f || along > maxDist + 1.5f) continue;
                float perp = (to - dir * along).magnitude;
                if (perp < 1.15f)
                {
                    float score = perp * 2.0f + along * 0.2f;
                    if (score < bestScore) { bestScore = score; bestId = def.id; reticleWorld = wp; }
                }
            }
            return bestId;
        }

        static bool HasActiveQuestOrService(string id, out string tag)
        {
            tag = null;
            var g = ZothGame.I;
            if (g == null) return false;
            if (id == "vigil" && (g.q1 == 0 || g.q1 == 2)) { tag = "! STORY QUEST"; return true; }
            if (id == "nexus" && (g.q1 == 3 || g.q2 == 3 || g.q3 == 2)) { tag = "! STORY QUEST"; return true; }
            if (id == "kitsune" && (g.q2 == 0 || g.q2 == 2)) { tag = "! STORY QUEST"; return true; }
            if (id == "aquila" && g.q3 == 1) { tag = "! STORY QUEST"; return true; }
            if (id == "draco" && g.q4 == 0) { tag = "! STORY QUEST"; return true; }
            if (id == "kai" && !g.InCrew("kai") && g.k1 < 2) { tag = "! SIDE QUEST"; return true; }
            if (id == "ignis" && !g.InCrew("ignis") && g.q3 >= 0) { tag = "+ RECRUIT ALLY"; return true; }
            if (id == "pixel-neko") { tag = "$ GEAR SHOP"; return true; }
            if (id == "mercury") { tag = ">> FAST TRAVEL"; return true; }
            if (id == "leviathan") { tag = "+ FULL HEAL"; return true; }
            if (g.InCrew(id)) { tag = "* CREW ALLY"; return false; }
            return false;
        }

        static void EnsurePedestalAssets()
        {
            if (pedestalMat == null)
            {
                pedestalMat = ZothMat.Lines("agentPedestal", ZothPal.Accent, 0.85f, 4f, 65f, 0.16f);
                pedestalMat.SetFloat("_NearMin", 0.25f);
                pedestalMat.SetFloat("_NearFull", 0.85f);
            }
            if (pedestalOuterMesh == null)
            {
                var lb = new LineBuf();
                var ring = new List<float>();
                Color lit = new Color(0.95f, 0.90f, 0.80f, 1f);
                Color dim = new Color(0.32f, 0.88f, 1.0f, 1f);
                ZothGeo.Ring(ring, 0f, 0f, 0f, 0.72f, 24, 1, 'y');
                lb.AddFlat(ring, lit);
                ring.Clear();
                ZothGeo.Ring(ring, 0f, 0.02f, 0f, 0.88f, 24, 2, 'y');
                lb.AddFlat(ring, dim);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                    float x = Mathf.Cos(a) * 0.72f, z = Mathf.Sin(a) * 0.72f;
                    lb.Add(x, 0f, z, x, 0.28f, z, dim);
                }
                pedestalOuterMesh = lb.Build("agentPedestalOuter");
            }
            if (pedestalInnerMesh == null)
            {
                var lb = new LineBuf();
                var ring = new List<float>();
                Color c = new Color(0.98f, 0.82f, 0.36f, 1f);
                ZothGeo.Ring(ring, 0f, 0f, 0f, 0.48f, 6, 1, 'y');
                lb.AddFlat(ring, c);
                pedestalInnerMesh = lb.Build("agentPedestalInner");
            }
            if (questDiamondMesh == null)
            {
                var sb = new SolidBuf();
                Vector3 top = new Vector3(0f, 0.24f, 0f), bot = new Vector3(0f, -0.24f, 0f);
                Vector3[] q = { new Vector3(0.14f, 0, 0), new Vector3(0, 0, 0.14f), new Vector3(-0.14f, 0, 0), new Vector3(0, 0, -0.14f) };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = q[i], b = q[(i + 1) & 3];
                    sb.AddQuad(top, a, b, top);
                    sb.AddQuad(bot, b, a, bot);
                }
                questDiamondMesh = sb.Build("questDiamond");
                questDiamondMat = ZothUI.CreateEmissivePbrMat("questDiamondMat", ZothPal.GD, 2.2f, 4.0f, false);
            }
        }

        public static void SetPose(string id, string pose)
        {
            // Kept for cutscene API compatibility; 3D characters animate smoothly via breathing/head-tracking.
        }

        void Update()
        {
            if (cam == null)
            {
                cam = ZothRuntime.I != null ? ZothRuntime.I.cam : Camera.main;
                if (cam == null) return;
            }
            Vector3 eye = cam.transform.position;
            float t = Time.time;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            int qv = ZothGame.I != null ? ZothGame.I.StateVersion : 0;

            for (int i = 0; i < chars.Count; i++)
            {
                var c = chars[i];
                if (c.root == null) { chars.RemoveAt(i--); continue; }

                Vector3 p = c.root.position;
                float dx = eye.x - p.x, dz = eye.z - p.z;
                float d2 = dx * dx + dz * dz;
                float dist = Mathf.Sqrt(d2);

                // Smooth proximity reaction: turns smoothly to face player as you approach (<12m)
                float targetProx = Mathf.Clamp01(1f - (dist - 2.0f) / 6.0f);
                c.prox = Mathf.Lerp(c.prox, targetProx, Mathf.Min(1f, dt * 5f));

                if (dist < 14f && d2 > 0.04f)
                {
                    Quaternion lookYaw = Quaternion.LookRotation(new Vector3(dx, 0f, dz).normalized, Vector3.up);
                    c.root.rotation = Quaternion.Slerp(c.root.rotation, lookYaw, 1f - Mathf.Exp(-3.5f * dt));
                }

                // v9.0 True VR Eye-Contact Head Tracking (subtle clamped yaw + pitch toward player's headset!)
                if (c.headPivot != null && !c.isPet && !c.isFloating)
                {
                    Quaternion targetHead = Quaternion.identity;
                    if (dist < 13f && d2 > 0.08f)
                    {
                        Vector3 localEye = c.root.InverseTransformPoint(eye) - c.headPivot.localPosition;
                        float horiz = Mathf.Sqrt(localEye.x * localEye.x + localEye.z * localEye.z);
                        if (horiz > 0.15f)
                        {
                            float headYaw = Mathf.Clamp(Mathf.Atan2(localEye.x, localEye.z) * Mathf.Rad2Deg, -28f, 28f);
                            float headPitch = Mathf.Clamp(-Mathf.Atan2(localEye.y, horiz) * Mathf.Rad2Deg, -18f, 18f);
                            targetHead = Quaternion.Euler(headPitch, headYaw, 0f);
                        }
                    }
                    c.headPivot.localRotation = Quaternion.Slerp(c.headPivot.localRotation, targetHead, 1f - Mathf.Exp(-6.5f * dt));
                }

                // Living idle breathing + gentle floating spirit bob + tail/wing sway + spinning clockwork halo
                if (c.rigBody != null)
                {
                    float breath = Mathf.Sin((t + c.phase) * (c.isFloating ? 2.6f : 1.9f));
                    if (c.isFloating)
                    {
                        c.rigBody.localPosition = new Vector3(0f, breath * 0.09f, 0f);
                    }
                    else
                    {
                        float sY = 1f + breath * 0.012f;
                        c.rigBody.localScale = new Vector3(1f, sY, 1f) * (c.isPet ? 1.05f : 1f);
                    }
                }
                if (c.extraAnim != null && !c.isFloating)
                {
                    if (c.extraSpinsZ)
                    {
                        float spinDir = c.id == "chronos" ? 30f : -22f;
                        c.extraAnim.localRotation = Quaternion.Euler(0f, 0f, (t + c.phase) * spinDir * (1f + c.prox * 1.3f));
                    }
                    else
                    {
                        float sway = Mathf.Sin((t + c.phase) * 2.4f) * (6.5f + c.prox * 5f);
                        c.extraAnim.localRotation = Quaternion.Euler(sway * 0.4f, sway, 0f);
                    }
                }

                float spinBoost = 1f + c.prox * 2.5f;
                if (c.pedestalOuter != null)
                    c.pedestalOuter.localRotation = Quaternion.Euler(0f, (t + c.phase) * 22f * spinBoost, 0f);
                if (c.pedestalInner != null)
                    c.pedestalInner.localRotation = Quaternion.Euler(0f, -(t + c.phase) * 34f * spinBoost, 0f);

                // Update quest diamond & subtitle role/talk prompt cleanly
                if (c.lastQuestVersion != qv || (c.prox > 0.55f) != (c.roleTmp != null && c.roleTmp.text.Contains("[R-TRIG]")))
                {
                    c.lastQuestVersion = qv;
                    string tag;
                    bool showDiamond = HasActiveQuestOrService(c.id, out tag);
                    if (c.questIcon != null) c.questIcon.gameObject.SetActive(showDiamond);
                    if (c.roleTmp != null)
                    {
                        if (dist < 5.5f)
                            c.roleTmp.text = "[R-TRIG] TALK  •  " + (tag ?? ZothUI.RoleOf(c.id));
                        else
                            c.roleTmp.text = tag ?? ZothUI.RoleOf(c.id);
                    }
                }

                if (c.questIcon != null && c.questIcon.gameObject.activeSelf)
                {
                    c.questIcon.localPosition = new Vector3(0f, c.heightOffset + 0.50f + Mathf.Sin(t * 3.4f + c.phase) * 0.08f, 0f);
                    c.questIcon.localRotation = Quaternion.Euler(0f, t * 95f, 0f);
                }

                // Crisp distance-scaled RPG Nameplate (visible up to 24m, ALWAYS readable!)
                bool showPlate = dist < 24f;
                if (c.plateRoot != null)
                {
                    if (c.plateRoot.gameObject.activeSelf != showPlate)
                        c.plateRoot.gameObject.SetActive(showPlate);
                    if (showPlate)
                    {
                        c.plateRoot.rotation = Quaternion.LookRotation(c.plateRoot.position - eye, Vector3.up);
                        float scale = Mathf.Clamp(dist * 0.24f, 0.92f, 2.65f) * ZothUI.TextScaleMul;
                        c.plateRoot.localScale = Vector3.one * scale;
                    }
                }
            }
        }
    }
}
