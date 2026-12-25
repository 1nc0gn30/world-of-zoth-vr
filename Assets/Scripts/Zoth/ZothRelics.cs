using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Zoth
{
    // =====================================================================
    // ZothRelics — Tactile 3D Collectible Data-Shards & Hermetic Relics
    // across all 20 World of Zoth districts.
    //
    // Reach out with either VR hand to snatch a shard directly, OR aim a
    // hand within 7.5m and squeeze Grip/Trigger to magnetically pull it
    // straight into your palm. Grants real XP + Bits + Combo Streaks +
    // sonar wave bursts + Quest 3S haptic pulses.
    // =====================================================================
    public class ZothRelics : MonoBehaviour
    {
        public static ZothRelics I;

        class Shard
        {
            public Transform root;
            public Transform core;
            public Transform ring;
            public Vector3 homeWorld;
            public float phase;
            public bool collected;
            public bool pulling;
            public bool pullToLeft;
            public float respawnT;
        }

        const int PoolSize = 8;
        readonly Shard[] pool = new Shard[PoolSize];

        Mesh shardCoreMesh, shardRingMesh, shardDotMesh;
        Material matCrystal, matLine, matDot;

        InputDevice devL, devR;
        float devT = -10f;
        int comboCount;
        float comboTimer;
        int totalCollected;

        public int TotalCollected { get { return totalCollected; } }

        public static ZothRelics Attach(Transform parent)
        {
            if (I != null) return I;
            var go = new GameObject("ZothRelics");
            if (parent != null) go.transform.SetParent(parent, false);
            I = go.AddComponent<ZothRelics>();
            return I;
        }

        void Awake()
        {
            I = this;
            BuildAssets();
            BuildPool();
        }

        void Start()
        {
            var rt = ZothRuntime.I;
            if (rt != null)
            {
                rt.ZoneChanged += OnZoneChanged;
                if (rt.current != null) OnZoneChanged(rt.current);
            }
        }

        void BuildAssets()
        {
            matLine = ZothMat.Lines("relic.line", Color.white, 1.15f, 4f, 65f, 0.25f);
            matLine.SetFloat("_NearMin", 0.04f);
            matLine.SetFloat("_NearFull", 0.18f);

            matDot = ZothMat.Dots("relic.dot", 1.25f, 4f, 65f, 0.45f);
            matDot.SetFloat("_NearMin", 0.04f);
            matDot.SetFloat("_NearFull", 0.18f);
            matDot.SetFloat("_SizeCap", 0.045f);

            // v9.0 Sculpted Blender 3D PBR Sovereign Data-Relic Crystal (fallback to wireframe octahedron)
            Mesh sculptedCrystal = ZothUI.LoadModel("rpg_relic_crystal");
            if (sculptedCrystal != null)
            {
                shardCoreMesh = sculptedCrystal;
                matCrystal = ZothUI.CreateEmissivePbrMat("relic.pbr.crystal", new Color(0.20f, 0.92f, 1.0f, 1f), 1.85f, 3.2f, true);
                if (matCrystal.HasProperty("_RimCol")) matCrystal.SetColor("_RimCol", ZothPal.GD);
            }
            else
            {
                var lb = new LineBuf();
                Color gold = ZothPal.GD;
                Color cyan = new Color(0.20f, 0.90f, 1f, 1f);
                float r = 0.22f, h = 0.34f;
                Vector3 top = new Vector3(0f, h, 0f);
                Vector3 bot = new Vector3(0f, -h, 0f);
                Vector3[] eq = { new Vector3(r,0,0), new Vector3(0,0,r), new Vector3(-r,0,0), new Vector3(0,0,-r) };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = eq[i], b = eq[(i + 1) & 3];
                    lb.Add(top, a, gold);
                    lb.Add(bot, a, cyan);
                    lb.Add(a, b, gold);
                }
                shardCoreMesh = lb.Build("relicCore");
                matCrystal = matLine;
            }

            // Orbital Hermetic ring around the crystal
            Color goldCol = ZothPal.GD;
            Color cyanCol = new Color(0.20f, 0.90f, 1f, 1f);
            var rlb = new LineBuf();
            var ring = new List<float>();
            ZothGeo.Ring(ring, 0f, 0f, 0f, 0.42f, 20, 1, 'y');
            rlb.AddFlat(ring, goldCol);
            ring.Clear();
            ZothGeo.Ring(ring, 0f, 0f, 0f, 0.32f, 16, 1, 'x');
            rlb.AddFlat(ring, cyanCol);
            shardRingMesh = rlb.Build("relicRing");

            var db = new DotBuf();
            db.Add(Vector3.zero, ZothPal.CORE, 7.5f, 0.17f);
            db.Add(new Vector3(0f, 0.38f, 0f), goldCol, 4.5f, 0.41f);
            db.Add(new Vector3(0f, -0.38f, 0f), cyanCol, 4.5f, 0.73f);
            shardDotMesh = db.Build("relicDot");
        }

        void BuildPool()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                var root = new GameObject("shard." + i).transform;
                root.SetParent(transform, false);

                var core = new GameObject("core").transform;
                core.SetParent(root, false);
                AddMesh(core, "crystal", shardCoreMesh, matCrystal);
                AddMesh(core, "dots", shardDotMesh, matDot);

                var ring = new GameObject("ring").transform;
                ring.SetParent(root, false);
                AddMesh(ring, "lines", shardRingMesh, matLine);

                root.gameObject.SetActive(false);
                pool[i] = new Shard
                {
                    root = root,
                    core = core,
                    ring = ring,
                    phase = i * 0.91f
                };
            }
        }

        static void AddMesh(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.allowOcclusionWhenDynamic = false;
        }

        void OnZoneChanged(ZothZone z)
        {
            if (z == null) return;
            int seed = 1337;
            for (int i = 0; i < z.id.Length; i++) seed = seed * 31 + z.id[i];
            var rng = new ZothRng(seed);

            // Distribute 8 tactile data-shards around the zone's explorable ring (6m .. 34m from spawn)
            for (int i = 0; i < PoolSize; i++)
            {
                float angle = (i * Mathf.PI * 2f / PoolSize) + rng.Range(-0.28f, 0.28f);
                float dist = (i < 3) ? rng.Range(5.5f, 13f) : rng.Range(14f, 34f);
                float lx = z.spawn.x + Mathf.Cos(angle) * dist;
                float lz = z.spawn.z + Mathf.Sin(angle) * dist;
                float ly = z.h(lx, lz) + rng.Range(1.25f, 1.95f);

                var s = pool[i];
                s.homeWorld = z.ToWorld(new Vector3(lx, ly, lz));
                s.collected = false;
                s.pulling = false;
                s.respawnT = 0f;
                s.root.position = s.homeWorld;
                s.root.localScale = Vector3.one;
                s.root.gameObject.SetActive(true);
            }
        }

        static bool PullingInput(InputDevice d)
        {
            if (!d.isValid) return false;
            float g = 0f, tr = 0f;
            d.TryGetFeatureValue(CommonUsages.grip, out g);
            d.TryGetFeatureValue(CommonUsages.trigger, out tr);
            return g > 0.45f || tr > 0.45f;
        }

        void Update()
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.current == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            float t = Time.time;

            if (comboTimer > 0f)
            {
                comboTimer -= dt;
                if (comboTimer <= 0f) comboCount = 0;
            }

            if (t - devT > 1.5f)
            {
                devT = t;
                devL = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                devR = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            }

            Transform hL = ZothRig.I != null ? ZothRig.I.HandL : null;
            Transform hR = ZothRig.I != null ? ZothRig.I.HandR : null;
            Vector3 pL = hL != null ? hL.position : (rt.head != null ? rt.head.position : Vector3.zero);
            Vector3 pR = hR != null ? hR.position : pL;
            bool pullL = PullingInput(devL);
            bool pullR = PullingInput(devR);

            for (int i = 0; i < PoolSize; i++)
            {
                var s = pool[i];
                if (s.collected)
                {
                    s.respawnT -= dt;
                    if (s.respawnT <= 0f)
                    {
                        s.collected = false;
                        s.pulling = false;
                        s.root.position = s.homeWorld;
                        s.root.localScale = Vector3.one;
                        s.root.gameObject.SetActive(true);
                    }
                    continue;
                }

                // Spin & hover
                s.core.localRotation = Quaternion.Euler(22f, (t + s.phase) * 78f, 14f);
                s.ring.localRotation = Quaternion.Euler(Mathf.Sin(t + s.phase) * 35f, -(t + s.phase) * 110f, 25f);

                if (!s.pulling)
                {
                    float bob = Mathf.Sin((t + s.phase) * 2.4f) * 0.14f;
                    s.root.position = new Vector3(s.homeWorld.x, s.homeWorld.y + bob, s.homeWorld.z);

                    // Check direct physical hand snatch (<0.72m)
                    float dL = Vector3.Distance(s.root.position, pL);
                    float dR = Vector3.Distance(s.root.position, pR);
                    if (dL < 0.72f) { Collect(s, true); continue; }
                    if (dR < 0.72f) { Collect(s, false); continue; }

                    // Check magnetic force-pull from hand aim + grip/trigger (<7.8m, within 28 deg cone)
                    if (pullL && hL != null && dL < 7.8f && Vector3.Angle(hL.forward, s.root.position - pL) < 28f)
                    {
                        s.pulling = true;
                        s.pullToLeft = true;
                        ZothHaptics.PulseLeft(0.18f, 0.05f);
                    }
                    else if (pullR && hR != null && dR < 7.8f && Vector3.Angle(hR.forward, s.root.position - pR) < 28f)
                    {
                        s.pulling = true;
                        s.pullToLeft = false;
                        ZothHaptics.PulseRight(0.18f, 0.05f);
                    }
                }
                else
                {
                    // Streak magnetically straight into the player's palm
                    Vector3 target = s.pullToLeft ? pL : pR;
                    s.root.position = Vector3.MoveTowards(s.root.position, target, 14.5f * dt);
                    float shrink = Mathf.Clamp(Vector3.Distance(s.root.position, target) * 0.45f, 0.35f, 1f);
                    s.root.localScale = Vector3.one * shrink;
                    if (Vector3.Distance(s.root.position, target) < 0.32f)
                        Collect(s, s.pullToLeft);
                }
            }
        }

        void Collect(Shard s, bool byLeft)
        {
            s.collected = true;
            s.pulling = false;
            s.respawnT = 45f;
            s.root.gameObject.SetActive(false);

            totalCollected++;
            comboCount++;
            comboTimer = 10f;

            int xpGain = 8 + comboCount * 4;
            int bitsGain = 6 + comboCount * 3;
            if (ZothGame.I != null)
            {
                ZothGame.I.AddReward(xpGain, bitsGain);
                ZothGame.I.Heal(4);
            }

            if (byLeft) ZothHaptics.PulseLeft(0.48f, 0.09f);
            else ZothHaptics.PulseRight(0.48f, 0.09f);

            var rt = ZothRuntime.I;
            if (rt != null) ZothRuntime.Play2D(rt.Sfx("jump"), 0.22f);
            ZothGlyphRain.Pulse(s.root.position, new Color(0.20f, 0.90f, 1f, 1f));

            if (ZothRig.I != null)
            {
                string msg = comboCount > 1
                    ? string.Format("> SHARD x{0} (+{1} XP · +{2} BITS)", comboCount, xpGain, bitsGain)
                    : string.Format("> DATA-SHARD (+{0} XP · +{1} BITS)", xpGain, bitsGain);
                ZothRig.I.FlashAbility(msg, 1.8f);
            }
        }
    }
}
