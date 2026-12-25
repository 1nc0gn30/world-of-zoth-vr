using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace Zoth
{
    // =========================================================================
    // ZothCombat v8.0 — Sculpted 3D PBR RPG Enemies & Multi-Part Bosses,
    // 3D Visual Enemy HP Bars, Large Crisp SDF Combat Popups, Timed VR Parry,
    // Magnetic Golden Loot Shards, and Orbiting Recruited Crew Guardian Drones.
    // =========================================================================
    public class ZothCombat : MonoBehaviour
    {
        public static ZothCombat I;

        public class Enemy
        {
            public string id, type, name, zone, tag;
            public Vector3 homeLocal;
            public int maxHp, hp, atk, xp, bits;
            public bool boss, alive, respawn;
            public float respawnT;
            public float traceT;
            public float attackCd;
            public float telegraphT;
            public float hitFlashT;
            public float meleeHitCd;
            public float spin;
            public bool facesPlayer;
            public GameObject root;
            public Transform body;
            public Transform facingRig;
            public Transform plateRoot;
            public TextMeshPro labelTmp;
            public ZothUI.UiBar hpBar;
            public Material armorMat;
            public LineRenderer teleBeam;
            public bool halfHpTriggered;
        }

        public readonly List<Enemy> enemies = new List<Enemy>();

        Material matTeleBeam, matStrikeBeam;
        Material matEnemyArmor, matRustedArmor, matEnemyGlow, matBossGlow;
        Mesh meshScanCone, meshLootOrb;
        Material matScanLine, matLootOrb;

        LineRenderer strikeBeam, crewBeam;
        float strikeBeamT, crewBeamT;
        int crewAssistCursor;

        // Pool of large, crisp SDF 3D combat popups
        const int PopupPool = 8;
        TextMeshPro[] popups;
        float[] popupT;
        int popupCursor;

        // Pool of magnetic golden XP/Bit loot shards that zip into player on enemy kill
        const int LootPool = 12;
        Transform[] lootOrbs;
        Vector3[] lootVel;
        float[] lootLife;
        int lootCursor;

        // Orbiting recruited crew guardian drones (up to 3 allies physically flanking player!)
        Transform[] crewOrbs;
        Material[] crewOrbMats;
        string[] crewOrbIds;

        // v9.0 Crescent Energy Wave projectile pool (launched by whipping the VR Runeblade!)
        const int WavePool = 4;
        Transform[] waveTrs;
        Vector3[] waveDirs;
        float[] waveLife;
        int waveCursor;
        float waveLaunchCd;
        Mesh meshCrescentWave;
        Material matCrescentWave;

        InputDevice dl, dr;
        float devT = -10f;
        bool prevGrip;
        float parryWindowT;

        public static ZothCombat Attach(Transform parent)
        {
            if (I != null) return I;
            var go = new GameObject("ZothCombat");
            if (parent != null) go.transform.SetParent(parent, false);
            I = go.AddComponent<ZothCombat>();
            return I;
        }

        void Awake()
        {
            I = this;
            BuildSharedAssets();
            BuildPopupPool();
            BuildLootPool();
            BuildCrewGuardianOrbs();
            BuildWavePool();
            BuildStrikeBeam();
        }

        void BuildSharedAssets()
        {
            var sh = Shader.Find("Sprites/Default");
            matTeleBeam = new Material(sh != null ? sh : ZothMat.Lattice);
            matStrikeBeam = new Material(sh != null ? sh : ZothMat.Lattice);

            matEnemyArmor = ZothUI.CreateArmorMat("enemy.pbr.armor", new Color(0.20f, 0.08f, 0.10f, 1f), ZothPal.RED, 0.80f, 0.24f, "Textures/vr_avatar_carbon");
            matRustedArmor = ZothUI.CreateArmorMat("enemy.pbr.rust", new Color(0.42f, 0.22f, 0.12f, 1f), new Color(1.0f, 0.45f, 0.14f, 1f), 0.72f, 0.42f, "Textures/vr_avatar_bronze");
            matEnemyGlow = ZothUI.CreateEmissivePbrMat("enemy.pbr.glow", new Color(1.0f, 0.18f, 0.14f, 1f), 2.1f, 3.6f, true);
            matBossGlow = ZothUI.CreateEmissivePbrMat("enemy.boss.glow", new Color(1.0f, 0.22f, 0.12f, 1f), 2.5f, 4.4f, true);

            // Subtle downward crimson scanner cone rays for flying Hunter Drones
            var lb = new LineBuf();
            Color r2 = ZothPal.RED2;
            Vector3 tip = new Vector3(0f, -0.45f, 0f);
            Vector3[] basePts = {
                new Vector3(0.95f, -1.65f, 0f), new Vector3(0f, -1.65f, 0.95f),
                new Vector3(-0.95f, -1.65f, 0f), new Vector3(0f, -1.65f, -0.95f)
            };
            for (int i = 0; i < 4; i++)
            {
                lb.Add(tip, basePts[i], r2);
                lb.Add(basePts[i], basePts[(i + 1) & 3], r2);
            }
            meshScanCone = lb.Build("enemyScanCone");
            matScanLine = ZothMat.Lines("enemyScanLine", Color.white, 0.85f, 6f, 80f, 0.22f);

            // Octahedral golden XP/Bit loot crystal mesh
            var sb = new SolidBuf();
            Vector3 top = new Vector3(0f, 0.14f, 0f), bot = new Vector3(0f, -0.14f, 0f);
            Vector3[] eq = { new Vector3(0.09f, 0, 0), new Vector3(0, 0, 0.09f), new Vector3(-0.09f, 0, 0), new Vector3(0, 0, -0.09f) };
            for (int i = 0; i < 4; i++)
            {
                sb.AddQuad(top, eq[i], eq[(i + 1) & 3], top);
                sb.AddQuad(bot, eq[(i + 1) & 3], eq[i], bot);
            }
            meshLootOrb = sb.Build("lootCrystal");
            matLootOrb = ZothUI.CreateEmissivePbrMat("lootCrystalMat", ZothPal.GD, 2.2f, 5.0f, false);
        }

        void BuildPopupPool()
        {
            popups = new TextMeshPro[PopupPool];
            popupT = new float[PopupPool];
            for (int i = 0; i < PopupPool; i++)
            {
                var tmp = ZothUI.CreateText(transform, "combatPopup." + i, "", Vector3.zero,
                    2.6f, 0.55f, 1.35f, TextAlignmentOptions.Center, ZothPal.GD, true, false);
                tmp.gameObject.SetActive(false);
                popups[i] = tmp;
            }
        }

        void BuildLootPool()
        {
            lootOrbs = new Transform[LootPool];
            lootVel = new Vector3[LootPool];
            lootLife = new float[LootPool];
            for (int i = 0; i < LootPool; i++)
            {
                var go = ZothUI.AttachMesh(transform, "lootOrb." + i, meshLootOrb, matLootOrb, Vector3.zero, Quaternion.identity, Vector3.one);
                go.SetActive(false);
                lootOrbs[i] = go.transform;
            }
        }

        void BuildCrewGuardianOrbs()
        {
            crewOrbs = new Transform[3];
            crewOrbMats = new Material[3];
            crewOrbIds = new string[3];
            for (int i = 0; i < 3; i++)
            {
                var root = new GameObject("crewGuardian." + i);
                root.transform.SetParent(transform, false);
                var mat = ZothUI.CreateEmissivePbrMat("crewOrbMat." + i, ZothPal.GD, 1.9f, 3.0f, false);
                crewOrbMats[i] = mat;
                ZothUI.AttachMesh(root.transform, "crystal", meshLootOrb, mat, Vector3.zero, Quaternion.identity, Vector3.one * 1.45f);
                // Subtle orbital halo ring
                var lb = new LineBuf();
                var ring = new List<float>();
                ZothGeo.Ring(ring, 0f, 0f, 0f, 0.22f, 16, 1, 'y');
                lb.AddFlat(ring, Color.white);
                var rGo = new GameObject("ring");
                rGo.transform.SetParent(root.transform, false);
                rGo.AddComponent<MeshFilter>().sharedMesh = lb.Build("crewRing." + i);
                var rmr = rGo.AddComponent<MeshRenderer>();
                rmr.sharedMaterial = ZothMat.Lines("crewRingMat." + i, ZothPal.GD, 1.1f, 0.2f, 40f, 0.1f);
                rmr.shadowCastingMode = ShadowCastingMode.Off;
                rmr.receiveShadows = false;
                root.SetActive(false);
                crewOrbs[i] = root.transform;
            }
        }

        void BuildWavePool()
        {
            // Sculpted curved energy crescent blade-arc mesh (zero per-frame allocations!)
            var sb = new SolidBuf();
            const int Segs = 10;
            float rOuter = 0.72f, rInner = 0.44f, thick = 0.045f;
            for (int i = 0; i < Segs; i++)
            {
                float t0 = (i / (float)Segs) * 2f - 1f;
                float t1 = ((i + 1) / (float)Segs) * 2f - 1f;
                float a0 = t0 * 1.15f, a1 = t1 * 1.15f;
                float w0 = 1f - t0 * t0 * 0.72f;
                float w1 = 1f - t1 * t1 * 0.72f;
                float rIn0 = Mathf.Lerp(rOuter, rInner, w0);
                float rIn1 = Mathf.Lerp(rOuter, rInner, w1);

                Vector3 o0 = new Vector3(Mathf.Sin(a0) * rOuter, 0f, Mathf.Cos(a0) * rOuter - rOuter * 0.55f);
                Vector3 o1 = new Vector3(Mathf.Sin(a1) * rOuter, 0f, Mathf.Cos(a1) * rOuter - rOuter * 0.55f);
                Vector3 n0 = new Vector3(Mathf.Sin(a0) * rIn0, 0f, Mathf.Cos(a0) * rIn0 - rOuter * 0.55f);
                Vector3 n1 = new Vector3(Mathf.Sin(a1) * rIn1, 0f, Mathf.Cos(a1) * rIn1 - rOuter * 0.55f);

                Vector3 up = new Vector3(0f, thick, 0f);
                sb.AddQuad(o0 + up, o1 + up, n1 + up, n0 + up);
                sb.AddQuad(o0 - up, n0 - up, n1 - up, o1 - up);
                sb.AddQuad(o0 - up, o1 - up, o1 + up, o0 + up);
            }
            meshCrescentWave = sb.Build("crescentEnergyWave");
            matCrescentWave = ZothUI.CreateEmissivePbrMat("crescentWaveMat", new Color(0.22f, 0.96f, 1.0f, 1f), 2.5f, 5.5f, true);
            if (matCrescentWave.HasProperty("_RimCol")) matCrescentWave.SetColor("_RimCol", ZothPal.GD);

            waveTrs = new Transform[WavePool];
            waveDirs = new Vector3[WavePool];
            waveLife = new float[WavePool];
            for (int i = 0; i < WavePool; i++)
            {
                var go = ZothUI.AttachMesh(transform, "crescentWave." + i, meshCrescentWave, matCrescentWave, Vector3.zero, Quaternion.identity, Vector3.one);
                go.SetActive(false);
                waveTrs[i] = go.transform;
            }
        }

        void LaunchCrescentWave(Vector3 origin, Vector3 forward, Vector3 swingDir)
        {
            var wt = waveTrs[waveCursor];
            waveDirs[waveCursor] = forward.normalized;
            waveLife[waveCursor] = 1.25f;
            waveCursor = (waveCursor + 1) % WavePool;

            wt.position = origin;
            Vector3 upAxis = Vector3.Cross(forward, swingDir);
            if (upAxis.sqrMagnitude < 0.01f) upAxis = Vector3.up;
            wt.rotation = Quaternion.LookRotation(forward.normalized, upAxis.normalized);
            wt.localScale = Vector3.one * 1.15f;
            wt.gameObject.SetActive(true);

            ZothHaptics.PulseRight(0.55f, 0.09f);
            if (ZothRuntime.I != null) ZothRuntime.Play2D(ZothRuntime.I.Sfx("jump"), 0.24f);
            ZothGlyphRain.Pulse(origin, ZothUI.CurrentArmor.glow);
        }

        void BuildStrikeBeam()
        {
            var go = new GameObject("strikeBeam");
            go.transform.SetParent(transform, false);
            strikeBeam = go.AddComponent<LineRenderer>();
            strikeBeam.positionCount = 2;
            strikeBeam.startWidth = 0.030f;
            strikeBeam.endWidth = 0.075f;
            strikeBeam.useWorldSpace = true;
            strikeBeam.sharedMaterial = matStrikeBeam;
            strikeBeam.enabled = false;

            var cgo = new GameObject("crewAssistBeam");
            cgo.transform.SetParent(transform, false);
            crewBeam = cgo.AddComponent<LineRenderer>();
            crewBeam.positionCount = 2;
            crewBeam.startWidth = 0.025f;
            crewBeam.endWidth = 0.065f;
            crewBeam.useWorldSpace = true;
            crewBeam.sharedMaterial = matStrikeBeam;
            crewBeam.enabled = false;
        }

        public void SpawnAll()
        {
            ClearAll();
            var rt = ZothRuntime.I;
            if (rt == null) return;

            // ---- Hub (The Relit City) spawns ----
            AddEnemy("h_tut",  "drone",    "HUNTER DRONE", "hub",    0f,  -34f, 24,  6,  9,  6, false, true, "tut");
            AddEnemy("h_d1",   "drone",    "HUNTER DRONE", "hub",  -30f,    0f, 24,  6,  9,  6, false, true, "");
            AddEnemy("h_d2",   "sentinel", "SENTINEL",     "hub",    0f,   38f, 42,  8, 16, 10, false, true, "");
            AddEnemy("h_copy", "copy",     "03ng0cn1",     "hub",   40f,    0f, 170,10, 90, 40, true,  true, "copy");

            // ---- Rest Woods (forest) spawns ----
            AddEnemy("f_n1",   "drone",    "EMBER DRONE",  "forest", 22f,  32f, 28,  7, 12,  8, false, true, "ember");
            AddEnemy("f_n2",   "sentinel", "EMBER WARDEN", "forest",-36f,   2f, 44,  8, 16, 10, false, true, "ember");
            AddEnemy("f_n3",   "drone",    "EMBER DRONE",  "forest",  6f, -36f, 28,  7, 12,  8, false, true, "ember");
            AddEnemy("f_rust", "rusted",   "RUSTED BOSS",  "forest",-30f,  44f, 110,10, 45, 30, true,  true, "rust");

            // ---- The Hollow (relay) spawns ----
            AddEnemy("r_n1",   "node",     "VOICE PYLON",  "relay",   6f, -12f, 30,  5, 10,  6, false, false, "pylon");
            AddEnemy("r_n2",   "node",     "VOICE PYLON",  "relay",  14f,  16f, 30,  5, 10,  6, false, false, "pylon");
            AddEnemy("r_n3",   "node",     "VOICE PYLON",  "relay",  20f, -20f, 30,  5, 10,  6, false, false, "pylon");
            AddEnemy("r_e1",   "echo",     "ECHO HUNTER",  "relay", -12f, -22f, 34,  7, 14,  8, false, true, "");
            AddEnemy("r_boss", "relay4",   "RELAY 4",      "relay",  26f,   0f, 380,12,220,120, true,  true, "boss");

            // ---- 17 upstream districts: sculpted sentinel wardens ----
            string[] extraZones = { "fiber","clock","streets","foundry","caves","mirrors","deep","skyline",
                "abyss","citadel","nullcore","loom","vault","astral","omega","horizon","rooftop" };
            for (int i = 0; i < extraZones.Length; i++)
            {
                string zid = extraZones[i];
                if (!rt.zones.ContainsKey(zid)) continue;
                AddEnemy("d_" + zid, "sentinel", "SECTOR WARDEN", zid, 0f, -18f, 48 + i * 4, 8 + (i / 4), 18 + i * 2, 12 + i, i % 4 == 3, true, "");
            }

            Debug.LogError("[Zoth] combat v8.0 mounted: " + enemies.Count + " 3D sculpted PBR enemies across zones");
        }

        void ClearAll()
        {
            for (int i = 0; i < enemies.Count; i++)
                if (enemies[i].root != null) Destroy(enemies[i].root);
            enemies.Clear();
        }

        void AddEnemy(string id, string type, string labelName, string zoneId, float x, float z,
                      int maxHp, int atk, int xp, int bits, bool boss, bool respawn, string tag)
        {
            var rt = ZothRuntime.I;
            ZothZone zn;
            if (rt == null || !rt.zones.TryGetValue(zoneId, out zn) || zn == null || zn.root == null) return;

            float gy = zn.h(x, z);
            var root = new GameObject("enemy." + id);
            root.transform.SetParent(zn.root.transform, false);
            float baseY = type == "copy" ? gy : (type == "node" ? gy + 1.1f : gy + (boss ? 2.6f : 1.95f));
            root.transform.localPosition = new Vector3(x, baseY, z);

            var body = new GameObject("body");
            body.transform.SetParent(root.transform, false);

            // Unique instance material per enemy so _HitFlash lights ONLY the struck enemy!
            Material localArmor = new Material(type == "rusted" ? matRustedArmor : matEnemyArmor);
            Transform facingRig = null;
            bool facesPlayer = false;
            float plateY = boss ? 2.55f : 1.45f;

            if (type == "copy")
            {
                // Full 3D Sculpted Crimson Mirror Phantom Boss (dual glowing crimson runeblades!)
                Transform hp, ex;
                Material gm;
                var model = ZothAgentArt.BuildCharacterModel(body.transform, "copy", ZothPal.RED, true, out hp, out ex, out gm);
                if (model != null)
                {
                    model.transform.localScale = Vector3.one * 1.18f;
                    facingRig = body.transform;
                    facesPlayer = true;
                }
                plateY = 2.75f;
            }
            else if (type == "relay4")
            {
                // Colossal 3D Sculpted Sovereign Gyro-Core Boss!
                ZothUI.AttachMesh(body.transform, "bossCore", ZothUI.LoadModel("enemy_boss_core"), localArmor, Vector3.zero, Quaternion.identity, Vector3.one * 1.25f);
                ZothUI.AttachMesh(body.transform, "bossHeart", ZothUI.LoadModel("enemy_drone_glow"), matBossGlow, Vector3.zero, Quaternion.identity, Vector3.one * 2.4f);
                plateY = 3.15f;
            }
            else if (type == "node")
            {
                // Sculpted Obsidian-Crimson Voice Pylon Monolith
                ZothUI.AttachMesh(body.transform, "pylon", ZothUI.LoadModel("enemy_pylon_obelisk"), localArmor, Vector3.zero, Quaternion.identity, Vector3.one * 1.1f);
                ZothUI.AttachMesh(body.transform, "pylonGlow", ZothUI.LoadModel("enemy_drone_glow"), matEnemyGlow, new Vector3(0f, 1.35f, 0f), Quaternion.identity, Vector3.one * 0.9f);
                plateY = 2.10f;
            }
            else if (type == "sentinel" || type == "rusted")
            {
                // Towering Floating Armored Sentinel Arbiter Mech with shoulder cannons!
                float sc = boss ? 1.32f : 0.98f;
                ZothUI.AttachMesh(body.transform, "sentinelBody", ZothUI.LoadModel("enemy_sentinel_mech"), localArmor, Vector3.zero, Quaternion.identity, Vector3.one * sc);
                ZothUI.AttachMesh(body.transform, "sentinelGlow", ZothUI.LoadModel("enemy_sentinel_glow"), matEnemyGlow, Vector3.zero, Quaternion.identity, Vector3.one * sc);
                facingRig = body.transform;
                facesPlayer = true;
                plateY = boss ? 2.45f : 1.95f;
            }
            else
            {
                // Predatory Armored Hunter-Wasp Drone + crimson scanner cone!
                ZothUI.AttachMesh(body.transform, "droneBody", ZothUI.LoadModel("enemy_hunter_drone"), localArmor, Vector3.zero, Quaternion.identity, Vector3.one * 0.95f);
                ZothUI.AttachMesh(body.transform, "droneGlow", ZothUI.LoadModel("enemy_drone_glow"), matEnemyGlow, Vector3.zero, Quaternion.identity, Vector3.one * 0.95f);
                ZothUI.AttachMesh(body.transform, "scanCone", meshScanCone, matScanLine, Vector3.zero, Quaternion.identity, Vector3.one);
                facingRig = body.transform;
                facesPlayer = true;
                plateY = 1.25f;
            }

            // ---- LARGE, CRISP SDF ENEMY NAMEPLATE + REAL 3D VISUAL CRIMSON HP BAR ----
            var plateRoot = new GameObject("enemyPlate");
            plateRoot.transform.SetParent(root.transform, false);
            plateRoot.transform.localPosition = new Vector3(0f, plateY, 0f);

            Material pm, bm;
            ZothUI.CreatePanel(plateRoot.transform, "bg", new Vector3(0f, 0f, 0.01f), 1.28f, 0.42f,
                new Color(0.035f, 0.008f, 0.012f, 0.88f), boss ? ZothPal.GD : ZothPal.RED, true, out pm, out bm);

            var lbl = ZothUI.CreateText(plateRoot.transform, "name",
                (boss ? "[BOSS] " : "") + labelName + "  " + maxHp + "/" + maxHp,
                new Vector3(0f, 0.085f, -0.008f), 1.20f, 0.18f, 0.84f,
                TextAlignmentOptions.Center, boss ? ZothPal.GD : new Color(1f, 0.42f, 0.36f, 1f), true, true, 0.46f);

            var hpBar = ZothUI.CreateBar(plateRoot.transform, "hpBar",
                new Vector3(0f, -0.085f, -0.008f), 1.12f, 0.095f,
                boss ? new Color(1.0f, 0.28f, 0.14f, 1f) : new Color(0.96f, 0.18f, 0.16f, 1f),
                new Color(0.14f, 0.03f, 0.04f, 0.92f));

            // Telegraph laser beam (crimson lock-on before enemy strikes — parry cue!)
            var bgo = new GameObject("teleBeam");
            bgo.transform.SetParent(root.transform, false);
            var lr = bgo.AddComponent<LineRenderer>();
            lr.positionCount = 2;
            lr.startWidth = 0.028f;
            lr.endWidth = 0.065f;
            lr.useWorldSpace = true;
            lr.sharedMaterial = matTeleBeam;
            lr.startColor = ZothPal.RED;
            lr.endColor = ZothPal.CORE;
            lr.enabled = false;

            enemies.Add(new Enemy
            {
                id = id, type = type, name = labelName, zone = zoneId, tag = tag,
                homeLocal = new Vector3(x, gy, z),
                maxHp = maxHp, hp = maxHp, atk = atk, xp = xp, bits = bits,
                boss = boss, alive = true, respawn = respawn, facesPlayer = facesPlayer,
                attackCd = Random.Range(2.8f, 5.2f),
                root = root, body = body.transform, facingRig = facingRig,
                plateRoot = plateRoot.transform, labelTmp = lbl, hpBar = hpBar,
                armorMat = localArmor, teleBeam = lr
            });
        }

        public Enemy FindAimedEnemy(Vector3 origin, Vector3 dir, float maxDist = 30f)
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.current == null) return null;
            string zId = rt.current.id;

            Enemy best = null;
            float bestScore = 999f;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (!e.alive || e.zone != zId || e.root == null) continue;
                Vector3 wp = e.root.transform.position + (e.type == "copy" ? Vector3.up * 1.2f : Vector3.zero);
                Vector3 to = wp - origin;
                float along = Vector3.Dot(to, dir);
                if (along < 0.5f || along > maxDist) continue;
                float perp = (to - dir * along).magnitude;
                float hitR = e.boss ? 3.2f : 2.1f;
                if (perp < hitR)
                {
                    float score = perp * 2.0f + along * 0.25f;
                    if (score < bestScore) { bestScore = score; best = e; }
                }
            }
            return best;
        }

        public Enemy FindNearestEnemy(Vector3 worldPos, float maxDist = 26f)
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.current == null) return null;
            string zId = rt.current.id;
            Enemy best = null;
            float bestD = maxDist;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (!e.alive || e.zone != zId || e.root == null) continue;
                float d = Vector3.Distance(worldPos, e.root.transform.position);
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        public bool ApplySkill(string skillName, Vector3 origin, Vector3 dir)
        {
            var g = ZothGame.I;
            float baseAtk = g != null ? g.EffectiveAtk : 9f;

            if (skillName == "patch")
            {
                if (g != null) g.Heal(28 + g.level * 4);
                SpawnPopup(origin + dir * 2.2f, "+HEAL!", ZothPal.CORE);
                ZothGlyphRain.Pulse(origin, ZothPal.CORE);
                return true;
            }
            if (skillName == "firewall")
            {
                if (g != null) g.firewallT = 14f;
                SpawnPopup(origin + dir * 2.2f, "FIREWALL UP", ZothPal.GD);
                ZothGlyphRain.Pulse(origin, ZothPal.GD);
                return true;
            }
            if (skillName == "overclock")
            {
                if (g != null) g.overclockT = 14f;
                SpawnPopup(origin + dir * 2.2f, "OVERCLOCK +40%", ZothPal.GD);
                ZothGlyphRain.Pulse(origin, ZothPal.GD);
                return true;
            }
            if (skillName == "whoami")
            {
                if (g != null) g.Heal(g.maxHp);
                SpawnPopup(origin + dir * 2.2f, "WHOAMI RESTORE", ZothPal.CORE);
                ZothGlyphRain.Pulse(origin, ZothPal.CORE);
                HitAllInZone(origin, baseAtk * 1.4f, false, false);
                return true;
            }
            if (skillName == "quorum")
            {
                ZothGlyphRain.Pulse(origin, ZothPal.CORE);
                SpawnPopup(origin + dir * 2.5f, "21 BEAMS · QUORUM!", ZothPal.CORE);
                return HitAllInZone(origin, baseAtk * 4.5f, true, true);
            }
            if (skillName == "sudo rm -rf")
            {
                ZothGlyphRain.Pulse(origin, ZothPal.RED);
                return HitAllInZone(origin, baseAtk * 2.2f, false, true);
            }
            if (skillName == "rootkit")
            {
                ZothGlyphRain.Pulse(origin, ZothPal.RED);
                return HitAllInZone(origin, baseAtk * 1.35f, true, false);
            }
            if (skillName == "ddos")
            {
                ZothGlyphRain.Pulse(origin, ZothPal.GD);
                return HitAllInZone(origin, baseAtk * 1.75f, false, false);
            }

            Enemy tgt = FindAimedEnemy(origin, dir, 34f);
            if (tgt == null) tgt = FindNearestEnemy(origin, 22f);
            if (tgt == null) return false;

            if (skillName == "trace")
            {
                tgt.traceT = 15f;
                FireStrikeBeam(origin, tgt.root.transform.position + Vector3.up * 0.6f, ZothPal.RED);
                SpawnPopup(tgt.root.transform.position + Vector3.up * 1.8f, "TRACED +50%", ZothPal.GD);
                UpdateEnemyLabel(tgt);
                return true;
            }

            float mul = 1.0f;
            if (skillName == "exploit") mul = 2.1f;
            else if (skillName == "zero-day") mul = 3.8f;

            bool crit = Random.value < 0.25f || skillName == "zero-day";
            int dmg = Mathf.RoundToInt(baseAtk * mul * (crit ? 1.5f : 1.0f));
            DamageEnemy(tgt, dmg, origin, crit ? "CRIT " : "");
            ZothHaptics.PulseRight(crit ? 0.85f : 0.48f, crit ? 0.14f : 0.08f);
            return true;
        }

        bool HitAllInZone(Vector3 origin, float rawDmg, bool applyTrace, bool bigFlash)
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.current == null) return false;
            string zId = rt.current.id;
            int hitCount = 0;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (!e.alive || e.zone != zId || e.root == null) continue;
                if (Vector3.Distance(origin, e.root.transform.position) > 38f) continue;
                if (applyTrace) e.traceT = 15f;
                DamageEnemy(e, Mathf.RoundToInt(rawDmg), origin, bigFlash ? "WIPE " : "");
                hitCount++;
            }
            return hitCount > 0;
        }

        void UpdateEnemyLabel(Enemy e)
        {
            if (e == null) return;
            if (e.labelTmp != null)
                e.labelTmp.text = (e.boss ? "[BOSS] " : "") + e.name + "  " + e.hp + "/" + e.maxHp + (e.traceT > 0f ? " [TRACED]" : "");
            if (e.hpBar != null)
                e.hpBar.SetFill(e.hp / (float)Mathf.Max(1, e.maxHp));
        }

        void SpawnLootBurst(Vector3 pos, int count)
        {
            for (int k = 0; k < count; k++)
            {
                var orb = lootOrbs[lootCursor];
                lootLife[lootCursor] = 1.45f;
                float ang = k * (Mathf.PI * 2f / Mathf.Max(1, count)) + Random.Range(-0.4f, 0.4f);
                lootVel[lootCursor] = new Vector3(Mathf.Cos(ang) * 2.8f, Random.Range(2.4f, 4.0f), Mathf.Sin(ang) * 2.8f);
                orb.position = pos;
                orb.gameObject.SetActive(true);
                lootCursor = (lootCursor + 1) % LootPool;
            }
        }

        void DamageEnemy(Enemy e, int dmg, Vector3 fromPos, string prefix)
        {
            if (e == null || !e.alive) return;
            if (e.traceT > 0f) dmg = Mathf.RoundToInt(dmg * 1.5f);
            e.hp = Mathf.Max(0, e.hp - dmg);
            e.hitFlashT = 0.25f;

            Vector3 ep = e.root.transform.position + (e.type == "copy" ? Vector3.up * 1.2f : Vector3.zero);
            FireStrikeBeam(fromPos, ep, ZothPal.GD);
            ZothGlyphRain.Pulse(ep, ZothPal.GD);
            if (ZothRuntime.I != null) ZothRuntime.Play2D(ZothRuntime.I.Sfx("hit"), 0.28f);

            // Live crew assist bolt fired directly from your orbiting recruited crew guardian drone!
            if (ZothGame.I != null && ZothGame.I.crew.Count > 0 && crewBeam != null && ZothRuntime.I != null && ZothRuntime.I.head != null)
            {
                int slot = crewAssistCursor % Mathf.Min(3, ZothGame.I.crew.Count);
                string ally = ZothGame.I.crew[slot];
                crewAssistCursor++;
                Color acol = ZothCine.InkOf(ally);
                Vector3 orbStart = (crewOrbs[slot] != null && crewOrbs[slot].gameObject.activeSelf)
                    ? crewOrbs[slot].position
                    : (ZothRuntime.I.head.position + ZothRuntime.I.head.right * (slot == 0 ? -1.1f : 1.1f));
                crewBeam.enabled = true;
                crewBeam.SetPosition(0, orbStart);
                crewBeam.SetPosition(1, ep);
                crewBeam.startColor = acol;
                crewBeam.endColor = ZothPal.CORE;
                crewBeamT = 0.24f;
            }

            if (e.type == "relay4" && !e.halfHpTriggered && e.hp > 0 && e.hp <= e.maxHp / 2)
            {
                e.halfHpTriggered = true;
                if (ZothGame.I != null) ZothGame.I.OpenStoryScript("aether_mid");
            }

            if (e.hp <= 0)
            {
                e.alive = false;
                e.telegraphT = 0f;
                if (e.teleBeam != null) e.teleBeam.enabled = false;
                e.root.SetActive(false);
                e.respawnT = e.boss ? 45f : 22f;

                SpawnLootBurst(ep, e.boss ? 6 : 3);
                SpawnPopup(ep + Vector3.up * 1.7f, "+" + e.xp + " XP  +" + e.bits + " BITS", ZothPal.CORE);
                if (ZothRuntime.I != null) ZothRuntime.Play2D(ZothRuntime.I.Sfx("boom"), 0.34f);
                if (ZothGame.I != null)
                {
                    ZothGame.I.AddReward(e.xp, e.bits);
                    ZothGame.I.OnEnemyDefeated(e.type, e.tag);
                }
            }
            else
            {
                UpdateEnemyLabel(e);
                SpawnPopup(ep + Vector3.up * 1.7f, prefix + dmg + "!", prefix.Length > 0 ? ZothPal.CORE : ZothPal.GD);
            }
        }

        void FireStrikeBeam(Vector3 a, Vector3 b, Color col)
        {
            if (strikeBeam == null) return;
            strikeBeam.enabled = true;
            strikeBeam.SetPosition(0, a);
            strikeBeam.SetPosition(1, b);
            strikeBeam.startColor = col;
            strikeBeam.endColor = ZothPal.CORE;
            strikeBeamT = 0.18f;
        }

        void SpawnPopup(Vector3 worldPos, string text, Color col)
        {
            var tmp = popups[popupCursor];
            popupT[popupCursor] = 1.25f;
            popupCursor = (popupCursor + 1) % PopupPool;
            tmp.text = text;
            tmp.color = col;
            tmp.transform.position = worldPos;
            tmp.gameObject.SetActive(true);
        }

        void Update()
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.head == null || rt.current == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            Vector3 eye = rt.head.position;
            string zId = rt.current.id;

            if (Time.unscaledTime - devT > 1.5f)
            {
                devT = Time.unscaledTime;
                dl = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                dr = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            }

            bool parryBtn = Btn(dr, CommonUsages.secondaryButton);
            if (parryBtn && !prevGrip) parryWindowT = 0.55f;
            prevGrip = parryBtn;
            if (parryWindowT > 0f) parryWindowT -= dt;

            if (strikeBeamT > 0f)
            {
                strikeBeamT -= dt;
                if (strikeBeamT <= 0f && strikeBeam != null) strikeBeam.enabled = false;
            }
            if (crewBeamT > 0f)
            {
                crewBeamT -= dt;
                if (crewBeamT <= 0f && crewBeam != null) crewBeam.enabled = false;
            }

            // Animate large distance-scaled SDF combat popups
            for (int i = 0; i < PopupPool; i++)
            {
                if (popupT[i] <= 0f) continue;
                popupT[i] -= dt;
                var tmp = popups[i];
                if (popupT[i] <= 0f) { tmp.gameObject.SetActive(false); continue; }
                tmp.transform.position += Vector3.up * (1.05f * dt);
                tmp.transform.rotation = Quaternion.LookRotation(tmp.transform.position - eye, Vector3.up);
                float d = Vector3.Distance(eye, tmp.transform.position);
                float sc = Mathf.Clamp(d * 0.14f, 0.72f, 2.5f) * ZothUI.TextScaleMul;
                tmp.transform.localScale = Vector3.one * sc;
            }

            // Animate magnetic golden XP/Bit loot shards zipping into the player!
            Vector3 collectPos = eye + Vector3.down * 0.35f;
            for (int i = 0; i < LootPool; i++)
            {
                if (lootLife[i] <= 0f) continue;
                lootLife[i] -= dt;
                var orb = lootOrbs[i];
                if (lootLife[i] <= 0f) { orb.gameObject.SetActive(false); continue; }
                Vector3 toPlayer = collectPos - orb.position;
                float dist = toPlayer.magnitude;
                if (dist < 0.45f)
                {
                    lootLife[i] = 0f;
                    orb.gameObject.SetActive(false);
                    ZothHaptics.PulseBoth(0.18f, 0.03f);
                    continue;
                }
                lootVel[i] = Vector3.Lerp(lootVel[i], toPlayer.normalized * 12.5f, dt * 4.5f);
                orb.position += lootVel[i] * dt;
                orb.Rotate(0f, 240f * dt, 90f * dt);
            }

            // Animate Orbiting Recruited Crew Guardian Drones flanking the player!
            var g = ZothGame.I;
            int crewCount = g != null ? Mathf.Min(3, g.crew.Count) : 0;
            bool cineOn = ZothCine.I != null && ZothCine.I.Playing;
            Vector3 headFwd = Vector3.ProjectOnPlane(rt.head.forward, Vector3.up);
            if (headFwd.sqrMagnitude < 0.001f) headFwd = Vector3.forward;
            headFwd.Normalize();
            Vector3 headRight = Vector3.Cross(Vector3.up, headFwd).normalized;

            for (int i = 0; i < 3; i++)
            {
                bool show = !cineOn && i < crewCount;
                if (crewOrbs[i].gameObject.activeSelf != show) crewOrbs[i].gameObject.SetActive(show);
                if (!show) continue;
                string cid = g.crew[i];
                if (crewOrbIds[i] != cid)
                {
                    crewOrbIds[i] = cid;
                    Color c = ZothCine.InkOf(cid);
                    if (crewOrbMats[i] != null)
                    {
                        if (crewOrbMats[i].HasProperty("_Color")) crewOrbMats[i].SetColor("_Color", Color.Lerp(c, Color.white, 0.3f));
                        if (crewOrbMats[i].HasProperty("_Emission")) crewOrbMats[i].SetColor("_Emission", c * 2.0f);
                    }
                }
                float side = i == 0 ? -1.15f : (i == 1 ? -0.78f : 1.55f);
                float back = i == 1 ? 0.65f : 0.35f;
                float bob = Mathf.Sin(Time.time * 2.8f + i * 2.1f) * 0.12f;
                Vector3 tgt = eye + headRight * side - headFwd * back + Vector3.up * (-0.05f + bob);
                crewOrbs[i].position = Vector3.Lerp(crewOrbs[i].position, tgt, 1f - Mathf.Exp(-5.5f * dt));
                crewOrbs[i].Rotate(0f, 75f * dt, 0f);
            }

            // Update enemies in active zone + v9.0 Physical VR Melee Runeblade & Crescent Energy Waves
            bool dlgPaused = g != null && g.IsDialogueOpen;
            if (waveLaunchCd > 0f) waveLaunchCd -= dt;

            // Launch glowing Crescent Energy Wave when whipping the summoned VR Runeblade fast!
            var body = ZothBody.I;
            bool bladeActive = !dlgPaused && !cineOn && body != null && body.BladeActive;
            if (bladeActive && body.BladeSpeed > 2.45f && waveLaunchCd <= 0f)
            {
                waveLaunchCd = 0.55f;
                Vector3 aimDir = Vector3.Lerp(rt.head.forward, body.BladeForwardWorld, 0.45f).normalized;
                LaunchCrescentWave(body.BladeTipWorld, aimDir, body.BladeSwingDir);
            }

            // Advance active Crescent Energy Waves (pierce enemies & detonate canisters!)
            for (int w = 0; w < WavePool; w++)
            {
                if (waveLife[w] <= 0f) continue;
                waveLife[w] -= dt;
                var wt = waveTrs[w];
                if (waveLife[w] <= 0f) { wt.gameObject.SetActive(false); continue; }
                wt.position += waveDirs[w] * (19.5f * dt);
                float grow = Mathf.Lerp(1.15f, 2.35f, 1f - waveLife[w] / 1.25f);
                wt.localScale = new Vector3(grow, 1.0f, grow * 0.85f);

                if (ZothV4Polish.I != null) ZothV4Polish.I.TryDetonateNear(wt.position, 1.45f);

                for (int ei = 0; ei < enemies.Count; ei++)
                {
                    var en = enemies[ei];
                    if (!en.alive || en.zone != zId || en.root == null || en.meleeHitCd > 0f) continue;
                    Vector3 center = en.root.transform.position + (en.type == "copy" ? Vector3.up * 1.15f : Vector3.zero);
                    if (Vector3.Distance(wt.position, center) < (en.boss ? 2.55f : 1.75f))
                    {
                        en.meleeHitCd = 0.32f;
                        int wDmg = Mathf.RoundToInt((g != null ? g.EffectiveAtk : 9f) * 1.25f);
                        DamageEnemy(en, wDmg, wt.position, "WAVE ");
                    }
                }
            }

            // Direct blade slash into destructible energy canisters
            if (bladeActive && body.BladeSpeed > 1.35f && ZothV4Polish.I != null)
                ZothV4Polish.I.TryDetonateNear(body.BladeTipWorld, 1.35f);

            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (!e.alive)
                {
                    if (e.respawn)
                    {
                        e.respawnT -= dt;
                        if (e.respawnT <= 0f && e.root != null)
                        {
                            e.hp = e.maxHp;
                            e.traceT = 0f;
                            e.meleeHitCd = 0f;
                            e.alive = true;
                            e.root.SetActive(true);
                            UpdateEnemyLabel(e);
                        }
                    }
                    continue;
                }

                if (e.zone != zId || e.root == null) continue;

                if (e.meleeHitCd > 0f) e.meleeHitCd = Mathf.Max(0f, e.meleeHitCd - dt);
                if (e.traceT > 0f) e.traceT = Mathf.Max(0f, e.traceT - dt);

                // Direct physical VR Runeblade melee slash hit detection!
                if (bladeActive && body.BladeSpeed > 1.45f && e.meleeHitCd <= 0f)
                {
                    Vector3 eCenter = e.root.transform.position + (e.type == "copy" ? Vector3.up * 1.15f : Vector3.zero);
                    float dTip = Vector3.Distance(body.BladeTipWorld, eCenter);
                    float dMid = Vector3.Distance((body.BladeBaseWorld + body.BladeTipWorld) * 0.5f, eCenter);
                    float reach = e.boss ? 2.45f : 1.85f;
                    if (dTip < reach || dMid < reach)
                    {
                        e.meleeHitCd = 0.28f;
                        bool critSlash = body.BladeSpeed > 3.1f;
                        float sMul = critSlash ? 2.0f : 1.35f;
                        int sDmg = Mathf.RoundToInt((g != null ? g.EffectiveAtk : 9f) * sMul);
                        DamageEnemy(e, sDmg, body.BladeTipWorld, critSlash ? "CRIT SLASH " : "SLASH ");
                        ZothHaptics.PulseRight(critSlash ? 0.95f : 0.72f, critSlash ? 0.14f : 0.09f);
                        if (!e.alive) continue;
                    }
                }
                if (e.hitFlashT > 0f)
                {
                    e.hitFlashT = Mathf.Max(0f, e.hitFlashT - dt);
                    float sc = 1f + e.hitFlashT * 0.65f;
                    e.body.localScale = new Vector3(sc, sc, sc);
                    if (e.armorMat != null && e.armorMat.HasProperty("_HitFlash"))
                        e.armorMat.SetFloat("_HitFlash", e.hitFlashT * 4f);
                }
                else
                {
                    e.body.localScale = Vector3.one;
                    if (e.armorMat != null && e.armorMat.HasProperty("_HitFlash"))
                        e.armorMat.SetFloat("_HitFlash", 0f);
                }

                float worldDt = dt * Mathf.Clamp(ZothPlayer.TimeScale, 0.15f, 1f);
                Vector3 ep = e.root.transform.position;
                float dist = Vector3.Distance(eye, ep);

                if (e.facesPlayer && e.facingRig != null)
                {
                    Vector3 look = eye - ep; look.y = 0f;
                    if (look.sqrMagnitude > 1e-4f)
                    {
                        Quaternion want = Quaternion.LookRotation(look.normalized, Vector3.up);
                        e.facingRig.rotation = Quaternion.Slerp(e.facingRig.rotation, want, 1f - Mathf.Exp(-4.5f * worldDt));
                    }
                    if (e.type != "copy")
                    {
                        float hover = Mathf.Sin(ZothPlayer.WorldTime * 2.2f + i) * 0.14f;
                        e.body.localPosition = new Vector3(0f, hover, 0f);
                    }
                }
                else
                {
                    e.spin += worldDt * (e.boss ? 36f : 52f);
                    e.body.localRotation = Quaternion.Euler(Mathf.Sin(ZothPlayer.WorldTime * 1.4f + i) * 8f, e.spin, 0f);
                }

                if (!dlgPaused && !cineOn && g != null)
                {
                    if (e.type == "copy" && !g.copyIntroPlayed && dist < 13f)
                    {
                        g.copyIntroPlayed = true;
                        g.OpenStoryScript("copy_1");
                        continue;
                    }
                    if (e.type == "relay4" && !g.coreIntroPlayed && dist < 16f)
                    {
                        g.coreIntroPlayed = true;
                        g.OpenStoryScript("core_1");
                        continue;
                    }
                }

                // Distance-scaled crisp SDF Enemy Nameplate + 3D HP Bar within 32m!
                if (e.plateRoot != null)
                {
                    bool show = dist < 32f;
                    if (e.plateRoot.gameObject.activeSelf != show) e.plateRoot.gameObject.SetActive(show);
                    if (show)
                    {
                        e.plateRoot.rotation = Quaternion.LookRotation(e.plateRoot.position - eye, Vector3.up);
                        float sc = Mathf.Clamp(dist * 0.22f, 0.95f, 3.0f) * ZothUI.TextScaleMul;
                        e.plateRoot.localScale = Vector3.one * sc;
                    }
                }

                if (dlgPaused || e.atk <= 0) continue;

                if (e.telegraphT > 0f)
                {
                    e.telegraphT -= dt;
                    if (e.teleBeam != null)
                    {
                        e.teleBeam.enabled = true;
                        e.teleBeam.SetPosition(0, ep + (e.type == "copy" ? Vector3.up * 1.3f : Vector3.zero));
                        e.teleBeam.SetPosition(1, eye + Vector3.down * 0.25f);
                    }

                    bool aegisParry = body != null && body.ShieldRaised && e.telegraphT < 0.85f;
                    if ((parryWindowT > 0f && e.telegraphT < 0.80f) || aegisParry)
                    {
                        e.telegraphT = 0f;
                        parryWindowT = 0f;
                        if (e.teleBeam != null) e.teleBeam.enabled = false;
                        e.attackCd = aegisParry ? 4.6f : 4.2f;

                        int counterDmg = Mathf.RoundToInt((g != null ? g.EffectiveAtk : 9f) * (aegisParry ? 1.85f : 1.65f));
                        Vector3 parryOrigin = aegisParry ? body.ShieldWorldPos : (eye + Vector3.down * 0.2f);
                        if (aegisParry) body.TriggerShieldFlash();
                        SpawnPopup(eye + rt.head.forward * 2.2f + Vector3.up * 0.25f, aegisParry ? "AEGIS PARRY!" : "PARRY!", ZothPal.CORE);
                        if (ZothRig.I != null) ZothRig.I.FlashAbility((aegisParry ? "AEGIS SHIELD PARRY! COUNTER " : "PARRY! COUNTER ") + counterDmg, 1.8f);
                        ZothHaptics.PulseBoth(0.95f, 0.18f);
                        ZothGlyphRain.Pulse(parryOrigin, ZothPal.CORE);
                        DamageEnemy(e, counterDmg, parryOrigin, "COUNTER ");
                        continue;
                    }

                    if (e.telegraphT <= 0f)
                    {
                        if (e.teleBeam != null) e.teleBeam.enabled = false;
                        e.attackCd = Random.Range(3.6f, 5.4f);
                        if (dist < 22f && g != null)
                        {
                            g.TakeDamage(e.atk);
                            SpawnPopup(eye + rt.head.forward * 2.0f, "-" + e.atk + " HP", ZothPal.RED);
                        }
                    }
                }
                else if (dist < 17f)
                {
                    e.attackCd -= dt;
                    if (e.attackCd <= 0f)
                    {
                        e.telegraphT = 1.15f;
                        ZothRuntime.Play2D(rt.Sfx("warn"), 0.26f);
                        if (ZothRig.I != null) ZothRig.I.FlashAbility("INCOMING! RAISE [L-GRIP] SHIELD OR [B] PARRY", 1.2f);
                    }
                }
            }
        }

        static bool Btn(InputDevice d, InputFeatureUsage<bool> u)
        {
            bool v;
            return d.isValid && d.TryGetFeatureValue(u, out v) && v;
        }
    }
}
