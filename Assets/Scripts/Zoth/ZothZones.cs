using System.Collections.Generic;
using UnityEngine;

namespace Zoth
{
    // A gate between zones. Walking into the ring teleports to `target` at `spawn`
    // (target-zone local coords) facing `spawnYaw` degrees, exactly like the web build's portals.
    public class ZothPortal
    {
        public Vector3 pos;      // zone-local centre of the gate
        public string target;    // destination zone id ("" = locked)
        public Vector3 spawn;    // local spawn point in the destination zone
        public float spawnYaw;   // degrees, Unity convention (0 = facing +Z)
        public string label;
        public float radius = 3f;
        public bool locked;
        public bool play;        // true = a game-content deck gate: target is a deck id, not a zone
    }

    public class ZothZone
    {
        public string id, name, sub;
        public Vector4 bounds;                     // x0, z0, x1, z1
        public Vector3 offset;                     // world offset of the whole zone
        public Vector3 spawn;                      // zone-local spawn (y ignored; ground is h())
        public float spawnYaw;
        public System.Func<float, float, float> h;
        public List<ZothCollider> col = new List<ZothCollider>();
        public List<ZothPortal> portals = new List<ZothPortal>();
        public List<System.Action<float>> anim = new List<System.Action<float>>();
        public GameObject root;
        public Color rainCol;
        public float stars;
        public float ambBase;                      // drone base frequency (Hz)

        public Vector3 WorldSpawn { get { return offset + new Vector3(spawn.x, h(spawn.x, spawn.z), spawn.z); } }
        public Vector3 ToWorld(Vector3 local) { return local + offset; }
        public Vector3 ToLocal(Vector3 world) { return world - offset; }
    }

    // ---- runtime pieces that need their own transform / per-frame update ----
    public class ZothPieceAnim : MonoBehaviour
    {
        public System.Action<Transform, float> anim;
        void Update() { if (anim != null) anim(transform, Time.time); }
    }

    public class ZothFireflies : MonoBehaviour
    {
        public Vector3[] basePos;
        public float[] phase;
        public System.Func<float, float, float> h;
        public Mesh mesh;
        Vector3[] verts;

        public void Init()
        {
            verts = new Vector3[basePos.Length * 4];
            var b = new Bounds(new Vector3(0f, 6f, 0f), new Vector3(220f, 60f, 220f));
            mesh.bounds = b;
        }

        void Update()
        {
            float t = Time.time;
            for (int i = 0; i < basePos.Length; i++)
            {
                Vector3 p = basePos[i];
                Vector3 q = new Vector3(
                    p.x + Mathf.Sin(t * 0.4f + i) * 1.5f,
                    p.y + Mathf.Sin(t * 0.9f + i * 0.3f) * 0.5f + h(p.x, p.z),
                    p.z + Mathf.Cos(t * 0.35f + i) * 1.5f);
                int v = i * 4;
                verts[v] = q; verts[v + 1] = q; verts[v + 2] = q; verts[v + 3] = q;
            }
            mesh.vertices = verts;
        }
    }

    // Game of Life texture layer on the plaza / clearing floors (web build's LIFE layer).
    public class ZothLife : MonoBehaviour
    {
        public int n = 64;
        public float cell = 0.34f;
        public Color col;
        public float size = 22f;
        public MeshFilter filter;
        byte[] g;
        float acc;
        System.Random rnd;

        public void Init(int seed)
        {
            g = new byte[n * n];
            rnd = new System.Random(seed);
            for (int i = 0; i < g.Length; i++) g[i] = (byte)(rnd.NextDouble() < 0.28 ? 1 : 0);
            Rebuild();
        }

        int At(int x, int y) { return g[((y + n) % n) * n + ((x + n) % n)]; }

        void Step()
        {
            var o = new byte[n * n];
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    int c = 0;
                    for (int j = -1; j <= 1; j++)
                        for (int i = -1; i <= 1; i++)
                            if (i != 0 || j != 0) c += At(x + i, y + j);
                    byte v = g[y * n + x];
                    o[y * n + x] = (byte)(((v != 0) && (c == 2 || c == 3)) || ((v == 0) && c == 3) ? 1 : 0);
                }
            }
            g = o;

            int alive = 0;
            for (int i = 0; i < g.Length; i++) if (g[i] != 0) alive++;
            if (alive < 200) for (int i = 0; i < 300; i++) g[rnd.Next(n * n)] = 1;
        }

        void Rebuild()
        {
            var d = new DotBuf();
            float origin = -size * 0.5f;
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    if (g[y * n + x] == 0) continue;
                    d.Add(origin + (x + 0.5f) * cell, 0f, origin + (y + 0.5f) * cell, col, cell * 0.9f, (x * 7 + y * 13) % 100 * 0.01f);
                }
            }
            var m = d.Build("life");
            m.bounds = new Bounds(Vector3.zero, new Vector3(size * 1.5f, 2f, size * 1.5f));
            filter.mesh = m;
        }

        void Update()
        {
            acc += Time.deltaTime;
            if (acc < 0.5f) return;
            acc = 0f;
            Step();
            Rebuild();
        }
    }

    // ---- the three connected lattice zones, ported from world.js ----
    public static class ZothZones
    {
        public const float Spacing = 900f;

        public static List<ZothZone> Build()
        {
            var list = new List<ZothZone>();
            list.Add(BuildHub(new Vector3(0f, 0f, 0f)));
            list.Add(BuildForest(new Vector3(Spacing, 0f, 0f)));
            list.Add(BuildRelay(new Vector3(-Spacing, 0f, 0f)));
            list.AddRange(ZothWorlds.Build());     // the 17 Act III-V districts, offsets 2..18 * Spacing
            return list;
        }

        // ===================== the hub gate table =====================
        // One row per gate standing in the hub concourse: the ring, the zone/deck it opens
        // and where an arriving player lands (HubLanding). The hub builder and every
        // district's walk-back portal both read this, so the two can never drift apart.
        public struct HubGate
        {
            public string id;      // zone id, or a deck id for play gates
            public string label;   // the real name from the original build
            public Vector3 pos;    // hub-local ring centre (y ignored)
            public float yaw;      // degrees the arriving player faces (toward the plaza)
            public bool play;      // true = opens a deck (game content), not a zone
        }

        static HubGate[] hubGates;

        static HubGate G(string id, string label, float x, float z, float yaw, bool play)
        {
            var g = new HubGate();
            g.id = id; g.label = label; g.pos = new Vector3(x, 0f, z); g.yaw = yaw; g.play = play;
            return g;
        }

        public static HubGate[] HubGates()
        {
            if (hubGates != null) return hubGates;
            var L = new List<HubGate>();

            // ---- authentic 4 cardinal gates (exact match to src/world.js:70) ----
            // No cluttered rows of 40+ spam portals in the plaza: the city opens into
            // its four cardinal districts, and the story guides you naturally through them.
            L.Add(G("forest",  "rest woods",      -50f,   0f,  90f, false));
            L.Add(G("relay",   "the hollow",       50f,   0f, 270f, false));
            L.Add(G("fiber",   "fiber tunnels",     0f, -50f,   0f, false));
            L.Add(G("streets", "collapse streets",  0f,  50f, 180f, false));

            hubGates = L.ToArray();
            return hubGates;
        }

        // spawn inside a target zone (forest/relay are the core zones; the rest are districts)
        public static Vector3 TargetSpawn(string id, out float yaw)
        {
            switch (id)
            {
                case "forest": yaw = 270f; return new Vector3(44f, 0f, 0f);
                case "relay":  yaw = 90f;  return new Vector3(-40f, 0f, 0f);
                default:       return ZothWorlds.SpawnPoint(id, out yaw);
            }
        }

        // where an arriving player stands in the hub after walking back through a gate
        public static Vector3 HubLanding(string id, out float yaw)
        {
            var gates = HubGates();
            for (int i = 0; i < gates.Length; i++)
            {
                if (gates[i].id != id) continue;
                yaw = gates[i].yaw;
                Vector3 f = new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));
                Vector3 p = gates[i].pos + f * 5.5f;
                p.x = Mathf.Clamp(p.x, -56f, 56f);
                p.z = Mathf.Clamp(p.z, -56f, 70f);
                return p;
            }
            yaw = 0f;
            return new Vector3(0f, 0f, 14f);
        }

        static ZothZone NewZone(ZothBrush b, string id, string name, string sub, Vector3 offset, float ambBase)
        {
            var z = new ZothZone();
            z.id = id; z.name = name; z.sub = sub; z.offset = offset; z.ambBase = ambBase;
            z.anim = b.anim; z.col = b.col;
            // the root exists before the geometry so animated pieces can parent to it
            var root = new GameObject("ZothZone_" + id);
            root.transform.position = offset;
            z.root = root;
            return z;
        }

        // mounts the merged zone meshes under the zone root
        static void Mount(ZothZone z, ZothBrush b, Color accent, float fogNear, float fogFar, float lineTwinkle)
        {
            var root = z.root;
            root.transform.position = z.offset;

            var lineMat = ZothMat.Lines(z.id + ".lines", Color.white, 1f, fogNear, fogFar, lineTwinkle);
            var dotMat = ZothMat.Dots(z.id + ".dots", 1f, fogNear, fogFar, 0.3f);
            var solidMat = ZothMat.Surfaces(z.id + ".solid", accent, fogNear + 2f, fogFar + 18f);

            if (b.lines.Verts > 0) AddMesh(root, "lines", b.lines.Build(z.id + "_lines"), lineMat, true);
            if (b.dots.Count > 0) AddMesh(root, "dots", b.dots.Build(z.id + "_dots"), dotMat, true);
            if (b.solid.Verts > 0) AddMesh(root, "solid", b.solid.Build(z.id + "_solid"), solidMat, false);
        }

        static GameObject AddMesh(GameObject parent, string name, Mesh mesh, Material mat, bool additive)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            mr.allowOcclusionWhenDynamic = false;
            if (additive)
            {
                mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            }
            return go;
        }

        // a detached, animatable piece (its own pivot) under the zone root
        static GameObject Piece(ZothZone z, string name, Vector3 localPos, LineBuf l, DotBuf d,
                                Color tint, float intensity, float fogNear, float fogFar, Color? dotCol, float dotIntensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(z.root.transform, false);
            go.transform.localPosition = localPos;

            if (l != null && l.Verts > 0)
                AddMesh(go, "lines", l.Build(name + "_lines"),
                        ZothMat.Lines(name + ".lines", tint, intensity, fogNear, fogFar, 0f), true);
            if (d != null && d.Count > 0)
                AddMesh(go, "dots", d.Build(name + "_dots"),
                        ZothMat.Dots(name + ".dots", dotIntensity, fogNear, fogFar, 0.6f), true);
            return go;
        }

        // ======================= HUB: the relit city =======================
        static ZothZone BuildHub(Vector3 offset)
        {
            var b = new ZothBrush();
            b.R = new ZothRng(21);
            var z = NewZone(b, "hub", "relit city", "district grid · relay 1", offset, 55f);
            z.bounds = new Vector4(-58f, -58f, 58f, 72f);
            z.spawn = new Vector3(0f, 0f, 14f);
            z.spawnYaw = 0f;
            z.rainCol = ZothPal.Scale(ZothPal.DG, 0.66f);
            z.stars = 1f;

            Color GD = ZothPal.Scale(ZothPal.Accent, 1f);
            Color DG = ZothPal.Scale(ZothPal.AccentDim, 1f);
            Color DDG = ZothPal.Scale(ZothPal.AccentDeep, 1f);
            Color RED = ZothPal.RED;
            System.Func<float, float, float> flat = (x, zz) => 0f;
            z.h = flat;

            ZothGeo.Grid(b, -72f, 72f, -72f, 72f, 3f, flat, ZothPal.Scale(DDG, 1.6f), 1f);
            ZothGeo.GroundPlane(b, 400f, flat, 50f);
            ZothGeo.DotPlane(b, -72f, 72f, -72f, 72f, 3f, flat, ZothPal.Scale(GD, 0.9f), 1.6f, 0.02f);

            // dashed street centre lines
            for (float s = -58f; s < 58f; s += 2.2f)
            {
                b.lines.Add(s, 0.02f, -1.5f, s + 1.1f, 0.02f, -1.5f, ZothPal.Scale(GD, 0.8f));
                b.lines.Add(s, 0.02f, 1.5f, s + 1.1f, 0.02f, 1.5f, ZothPal.Scale(GD, 0.8f));
                b.lines.Add(-1.5f, 0.02f, s, -1.5f, 0.02f, s + 1.1f, ZothPal.Scale(GD, 0.8f));
                b.lines.Add(1.5f, 0.02f, s, 1.5f, 0.02f, s + 1.1f, ZothPal.Scale(GD, 0.8f));
            }

            Color edge = ZothPal.Scale(GD, 0.75f), band = ZothPal.Scale(DG, 0.9f), win = ZothPal.Scale(GD, 1.2f);
            for (int gx = -5; gx <= 5; gx++)
            {
                for (int gz = -5; gz <= 5; gz++)
                {
                    if (gx == 0 || gz == 0) continue;
                    if (Mathf.Abs(gx) <= 1 && Mathf.Abs(gz) <= 1) continue;
                    if (gz >= 2) continue;               // north concourse: the portal banks stand here
                    if (gz == 1 && gx <= -4) continue;   // west road
                    if (gz == -1 && gx <= -4) continue;

                    float x = gx * 9.5f + (b.R.Next() - 0.5f) * 1.5f;
                    float zz = gz * 9.5f + (b.R.Next() - 0.5f) * 1.5f;
                    float w = 3.2f + b.R.Next() * 2.6f, d = 3.2f + b.R.Next() * 2.6f;
                    bool edgeRing = Mathf.Max(Mathf.Abs(gx), Mathf.Abs(gz)) >= 5;
                    float hh = edgeRing ? 14f + b.R.Next() * 22f
                                        : 3f + b.R.Next() * (Mathf.Max(Mathf.Abs(gx), Mathf.Abs(gz)) * 3.5f);
                    ZothGeo.Building(b, x, zz, w, d, hh, b.R, edge, band, win);

                    if (b.R.Next() < 0.18f)
                    {
                        var ra = new List<float>();
                        ZothGeo.Ring(ra, 0f, 0f, 0f, 1.1f, 24, 2, 'y');
                        var rl = new LineBuf();
                        rl.AddFlat(ra, ZothPal.Scale(GD, 1.2f));
                        float sp = 0.25f + b.R.Next() * 0.5f;
                        var go = Piece(z, "antenna", new Vector3(x, hh + 1.2f, zz), rl, null, Color.white, 1f, 8f, 90f, null, 1f);
                        var an = go.AddComponent<ZothPieceAnim>();
                        an.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * sp * 57.29578f, 0f); };
                    }
                }
            }

            // ---- relay 1: gold lattice tower in the plaza ----
            {
                var ta = new List<float>();
                ZothGeo.Truss(ta, 0f, 0f, 16f, 2.2f, 0.5f, 10, 4);
                var tl = new LineBuf();
                tl.AddFlat(ta, ZothPal.Scale(GD, 1.1f));
                Piece(z, "relay1_tower", Vector3.zero, tl, null, Color.white, 1f, 8f, 110f, null, 1f);
            }
            {
                var ringA = new List<float>();
                ZothGeo.Ring(ringA, 0f, 0f, 0f, 3f, 64, 1, 'y');
                var ringB = new List<float>();
                ZothGeo.Ring(ringB, 0f, 0f, 0f, 4.4f, 64, 2, 'y');
                var ringC = new List<float>();
                ZothGeo.Ring(ringC, 0f, 0f, 0f, 5.8f, 64, 1, 'y');

                var l1 = new LineBuf(); l1.AddFlat(ringA, ZothPal.Scale(GD, 1.4f));
                var l2 = new LineBuf(); l2.AddFlat(ringB, ZothPal.Scale(GD, 1.4f));
                var l3 = new LineBuf(); l3.AddFlat(ringC, ZothPal.Scale(DG, 1.4f));

                var r1 = Piece(z, "relay1_ring0", new Vector3(0f, 6f, 0f), l1, null, Color.white, 1f, 8f, 110f, null, 1f);
                var r2 = Piece(z, "relay1_ring1", new Vector3(0f, 9.5f, 0f), l2, null, Color.white, 1f, 8f, 110f, null, 1f);
                var r3 = Piece(z, "relay1_ring2", new Vector3(0f, 13f, 0f), l3, null, Color.white, 1f, 8f, 110f, null, 1f);
                float[] dir = new float[] { 1f, -1f, 1f };
                float[] spd = new float[] { 0.3f, 0.5f, 0.7f };
                var a1 = r1.AddComponent<ZothPieceAnim>();
                var a2 = r2.AddComponent<ZothPieceAnim>();
                var a3 = r3.AddComponent<ZothPieceAnim>();
                a1.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.5f) * 7f, t * spd[0] * dir[0] * 57.29578f, 0f); };
                a2.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.5f + 1f) * 7f, t * spd[1] * dir[1] * 57.29578f, 0f); };
                a3.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.5f + 2f) * 7f, t * spd[2] * dir[2] * 57.29578f, 0f); };
            }
            {
                var core = new List<Vector3>();
                ZothGeo.SphereCloud(core, 0f, 16.8f, 0f, 1.3f, 220, b.R);
                var cd = new DotBuf();
                foreach (var p in core) cd.Add(p, ZothPal.Scale(GD, 0.75f), 1.6f, b.R.Next());
                Piece(z, "relay1_core", Vector3.zero, null, cd, Color.white, 1f, 8f, 120f, GD, 0.75f);
            }
            {
                // the faint red pulse under the plaza: relay 4 is below
                var rp = new List<float>();
                ZothGeo.Ring(rp, 0f, 0f, 0f, 5f, 64, 3, 'y');
                var rl = new LineBuf();
                rl.AddFlat(rp, ZothPal.Scale(RED, 0.8f));
                var go = Piece(z, "relay1_pulse", new Vector3(0f, 0.04f, 0f), rl, null, Color.white, 1f, 8f, 60f, null, 1f);
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) =>
                {
                    float k = (t * 0.25f) % 1f;
                    tr.localScale = new Vector3(1f + k * 1.4f, 1f, 1f + k * 1.4f);
                };
            }

            // Game of Life floor on the plaza
            {
                var go = new GameObject("life_plaza");
                go.transform.SetParent(z.root.transform, false);
                go.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = ZothMat.Dots("life.dots", 0.9f, 4f, 40f, 0.5f);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var life = go.AddComponent<ZothLife>();
                life.filter = mf; life.col = GD; life.size = 22f; life.cell = 22f / 64f;
                life.Init(11);
            }

            // save terminal
            {
                var tl = new LineBuf();
                ZothGeo.BoxEdges(tl, -5f, 0f, -2f, 1.2f, 1.1f, 0.8f, ZothPal.Scale(GD, 1.3f));
                ZothGeo.BoxEdges(tl, -5f, 1.1f, -2.2f, 1.2f, 0.9f, 0.1f, ZothPal.Scale(GD, 1.3f));
                Piece(z, "terminal", Vector3.zero, tl, null, Color.white, 1f, 8f, 60f, null, 1f);
                var sd = new DotBuf();
                for (int i = 0; i < 40; i++)
                    sd.Add(-5.5f + Random.value, 1.2f + Random.value * 0.7f, -2.1f, ZothPal.Scale(GD, 1.4f), 1.2f, Random.value);
                Piece(z, "terminal_screen", Vector3.zero, null, sd, Color.white, 1f, 8f, 60f, GD, 1.4f);
                b.col.Add(ZothCollider.Circle(-5f, -2f, 0.8f));
                b.col.Add(ZothCollider.Circle(0f, 0f, 2.6f));
            }

            // ---- gates: the hub gate table drives every ring and every landing point ----
            // Explore/core gates glow gold; play gates (which open a deck, not a zone) glow cyan.
            Color playCol = ZothPal.Hex("#22d3ee");
            var table = HubGates();
            for (int gi = 0; gi < table.Length; gi++)
            {
                var g = table[gi];
                ZothGeo.Portal(b, g.pos.x, g.pos.z, g.yaw * Mathf.Deg2Rad, g.play ? playCol : GD);
                var gp = new ZothPortal
                {
                    pos = new Vector3(g.pos.x, 0f, g.pos.z),
                    target = g.id,
                    label = g.label,
                    play = g.play
                };
                if (!g.play)
                {
                    float sy;
                    gp.spawn = TargetSpawn(g.id, out sy);
                    gp.spawnYaw = sy;
                }
                z.portals.Add(gp);
            }

            // sky: braille moon + stars
            ZothGeo.Disc(b, 0f, 60f, -150f, 9f, 600, ZothPal.Scale(GD, 0.8f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 1500, 260f, GD);

            Mount(z, b, ZothPal.Accent, 8f, 80f, 0.25f);
            Debug.LogError(string.Format("[Zoth] zone hub: lines={0} dots={1} solidQuads={2} col={3}",
                b.lines.Verts / 2, b.dots.Count, b.solid.Verts / 4, b.col.Count));
            return z;
        }

        // ======================= FOREST: rest woods (EP10) =======================
        static ZothZone BuildForest(Vector3 offset)
        {
            var b = new ZothBrush();
            b.R = new ZothRng(10);
            var z = NewZone(b, "forest", "rest woods", "where he sleeps", offset, 82f);
            z.bounds = new Vector4(-52f, -52f, 52f, 52f);
            z.spawn = new Vector3(44f, 0f, 0f);
            z.spawnYaw = 270f;
            z.rainCol = ZothPal.Scale(ZothPal.AccentDeep, 1f);
            z.stars = 2.4f;

            Color GD = ZothPal.Accent, DG = ZothPal.AccentDim;

            float[][] flatAt = new float[][]
            {
                new float[] { -22f, -14f, 9f },
                new float[] { 15f, -18f, 9f },
                new float[] { -20f, 20f, 6f },
                new float[] { 0f, 26f, 5f },
                new float[] { 44f, 0f, 6f },
            };

            System.Func<float, float, float> h = (x, zz) =>
            {
                float v = 1.8f * Mathf.Sin(x * 0.075f) * Mathf.Cos(zz * 0.062f)
                        + 0.9f * Mathf.Sin(x * 0.19f + zz * 0.13f)
                        + 0.5f * Mathf.Cos(zz * 0.21f - x * 0.05f);
                float r = Mathf.Sqrt(x * x + zz * zz);
                v += Mathf.Max(0f, r - 40f) * 0.25f;
                for (int i = 0; i < flatAt.Length; i++)
                {
                    float fx = flatAt[i][0], fz = flatAt[i][1], fr = flatAt[i][2];
                    float d = Mathf.Sqrt((x - fx) * (x - fx) + (zz - fz) * (zz - fz));
                    if (d < fr) v *= Mathf.Pow(Mathf.Min(1f, d / fr * 1.1f), 2f);
                }
                return v;
            };
            z.h = h;

            ZothGeo.Grid(b, -56f, 56f, -56f, 56f, 2f, h, ZothPal.Scale(ZothPal.AccentDeep, 1.7f), 2f);
            ZothGeo.GroundPlane(b, 240f, h, 45f);
            ZothGeo.DotPlane(b, -56f, 56f, -56f, 56f, 3f, h, ZothPal.Scale(DG, 1.1f), 1.4f, 0.02f);

            // trees: interior scatter + dense wall just outside the walkable bounds
            for (int i = 0; i < 120; i++)
            {
                float x = (b.R.Next() - 0.5f) * 104f, zz = (b.R.Next() - 0.5f) * 104f;
                bool ok = true;
                for (int k = 0; k < flatAt.Length; k++)
                    if (Mathf.Sqrt((x - flatAt[k][0]) * (x - flatAt[k][0]) + (zz - flatAt[k][1]) * (zz - flatAt[k][1])) < flatAt[k][2] + 2f) ok = false;
                if (Mathf.Abs(zz) < 3f && Mathf.Abs(x) > 20f) ok = false;
                if (!ok) continue;
                float s = 0.8f + b.R.Next() * 1.0f;
                ZothGeo.Tree(b, b.lines, b.dots, x, h(x, zz), zz, b.R, s, ZothPal.Scale(DG, 1.5f), ZothPal.Scale(GD, 0.9f), 2);
                b.col.Add(ZothCollider.Circle(x, zz, 0.5f * s));
            }
            for (int i = 0; i < 50; i++)
            {
                float a = i / 50f * Mathf.PI * 2f + b.R.Next() * 0.05f, r = 55f + b.R.Next() * 6f;
                float x = Mathf.Cos(a) * r, zz = Mathf.Sin(a) * r;
                if (Mathf.Abs(zz) < 5f) continue;
                ZothGeo.Tree(b, b.lines, b.dots, x, h(x, zz), zz, b.R, 1.3f + b.R.Next() * 0.8f, ZothPal.Scale(DG, 1.5f), ZothPal.Scale(GD, 0.9f), 2);
            }
            // the rest tree
            ZothGeo.Tree(b, b.lines, b.dots, -20f, h(-20f, 20f), 20f, new ZothRng(3), 2.0f, ZothPal.Scale(DG, 1.5f), ZothPal.Scale(GD, 0.9f), 3);
            b.col.Add(ZothCollider.Circle(-20f, 20f, 0.9f));

            // pond with ripples
            float[] pondR = new float[] { 1.5f, 2.7f, 3.9f, 5.1f, 6.3f };
            string[] pondNames = new string[] { "pond0", "pond1", "pond2", "pond3", "pond4" };
            for (int i = 0; i < pondR.Length; i++)
            {
                var ra = new List<float>();
                ZothGeo.Ring(ra, 0f, 0f, 0f, pondR[i], 48, 1, 'y');
                var rl = new LineBuf();
                rl.AddFlat(ra, ZothPal.Scale(GD, 0.9f));
                var go = Piece(z, pondNames[i], new Vector3(15f, 0.05f, -18f), rl, null, Color.white, 1f, 5f, 50f, null, 1f);
                float p0 = i * 0.1f;
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) =>
                {
                    float s = 1f + ((t * 0.3f + p0) % 1f) * 0.35f;
                    tr.localScale = new Vector3(s, 1f, s);
                };
            }
            b.col.Add(ZothCollider.Circle(15f, -18f, 4.2f));

            // Game of Life clearing
            {
                var go = new GameObject("life_clearing");
                go.transform.SetParent(z.root.transform, false);
                go.transform.localPosition = new Vector3(-22f, 0.03f, -14f);
                var mf = go.AddComponent<MeshFilter>();
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = ZothMat.Dots("life2.dots", 0.9f, 4f, 40f, 0.5f);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var life = go.AddComponent<ZothLife>();
                life.filter = mf; life.col = GD; life.size = 16f; life.cell = 16f / 64f;
                life.Init(23);
            }

            // fireflies
            {
                int n = 90;
                var positions = new Vector3[n];
                for (int i = 0; i < n; i++)
                    positions[i] = new Vector3((b.R.Next() - 0.5f) * 90f, 1f + b.R.Next() * 3f, (b.R.Next() - 0.5f) * 90f);

                var d = new DotBuf();
                for (int i = 0; i < n; i++) d.Add(positions[i], ZothPal.Scale(GD, 1.5f), 2f, i * 0.37f);
                var mesh = d.Build("fireflies");
                var go = new GameObject("fireflies");
                go.transform.SetParent(z.root.transform, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = ZothMat.Dots("fireflies.dots", 1.5f, 4f, 40f, 1f);
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
                var ff = go.AddComponent<ZothFireflies>();
                ff.basePos = positions; ff.h = h; ff.mesh = mesh;
                ff.Init();
            }

            // low crescent moon on the horizon
            ZothGeo.Disc(b, 40f, 40f, -140f, 8f, 500, ZothPal.Scale(GD, 0.9f), 1.4f, 7f, new Vector2(3f, -2f));
            ZothGeo.StarField(b, 2600, 260f, GD);

            // gates
            ZothGeo.Portal(b, 50f, 0f, Mathf.PI / 2f, ZothPal.AccentDim);
            ZothGeo.Portal(b, -50f, 0f, Mathf.PI / 2f, ZothPal.Scale(ZothPal.AccentDim, 0.8f));
            z.portals.Add(new ZothPortal { pos = new Vector3(50f, 0f, 0f), target = "hub", spawn = new Vector3(-44f, 0f, 0f), spawnYaw = 90f, label = "relit city" });
            float caveYaw; var caveSpawn = TargetSpawn("caves", out caveYaw);
            z.portals.Add(new ZothPortal { pos = new Vector3(-50f, 0f, 0f), target = "caves", spawn = caveSpawn, spawnYaw = caveYaw, label = "physarum caves" });

            Mount(z, b, ZothPal.Accent, 5f, 52f, 0.35f);
            Debug.LogError(string.Format("[Zoth] zone forest: lines={0} dots={1} solidQuads={2} col={3}",
                b.lines.Verts / 2, b.dots.Count, b.solid.Verts / 4, b.col.Count));
            return z;
        }

        // ======================= RELAY: the hollow / chorus core =======================
        static ZothZone BuildRelay(Vector3 offset)
        {
            var b = new ZothBrush();
            b.R = new ZothRng(4);
            var z = NewZone(b, "relay", "the hollow", "relay 4 · chorus", offset, 41f);
            z.bounds = new Vector4(-50f, -50f, 50f, 50f);
            z.spawn = new Vector3(-40f, 0f, 0f);
            z.spawnYaw = 90f;
            z.rainCol = ZothPal.RED2;
            z.stars = 0.4f;

            Color DG = ZothPal.AccentDim, GD = ZothPal.Accent, RED = ZothPal.RED, RED2 = ZothPal.RED2;

            System.Func<float, float, float> h = (x, zz) =>
            {
                float r = Mathf.Sqrt((x - 26f) * (x - 26f) + zz * zz);
                if (r < 9f) return 0f;
                return Mathf.Floor((Mathf.Sin(x * 0.11f) + Mathf.Cos(zz * 0.09f)) * 1.2f) * 0.6f * Mathf.Min(1f, (r - 9f) / 8f);
            };
            z.h = h;

            ZothGeo.Grid(b, -50f, 50f, -50f, 50f, 2.5f, h, ZothPal.Scale(ZothPal.AccentDeep, 1.7f), 2f);
            ZothGeo.GroundPlane(b, 200f, h, 40f);
            ZothGeo.DotPlane(b, -50f, 50f, -50f, 50f, 2.5f, h, ZothPal.Scale(DG, 1f), 1.5f, 0.02f);

            // red crack lines spreading from the core
            for (int k = 0; k < 14; k++)
            {
                float x = 26f, zz = 0f, a = k / 14f * Mathf.PI * 2f;
                for (int s = 0; s < 22; s++)
                {
                    float nx = x + Mathf.Cos(a) * 2.2f, nz = zz + Mathf.Sin(a) * 2.2f;
                    b.lines.Add(x, h(x, zz) + 0.06f, zz, nx, h(nx, nz) + 0.06f, nz, ZothPal.Scale(RED, 0.9f));
                    x = nx; zz = nz; a += (b.R.Next() - 0.5f) * 0.9f;
                }
            }

            // floating broken voxels
            for (int i = 0; i < 40; i++)
            {
                float s = 0.6f + b.R.Next() * 1.8f;
                var l = new LineBuf();
                ZothGeo.BoxEdges(l, 0f, -s * 0.5f, 0f, s, s, s, b.R.Next() < 0.8f ? ZothPal.Scale(DG, 1.2f) : ZothPal.Scale(GD, 1.2f));
                float vx = (b.R.Next() - 0.5f) * 90f, vz = (b.R.Next() - 0.5f) * 90f, vy = 3f + b.R.Next() * 12f;
                var go = Piece(z, "vox", new Vector3(vx, vy, vz), l, null, Color.white, 1f, 8f, 70f, null, 1f);
                float sp = b.R.Next() * 0.5f + 0.2f;
                float ph = i;
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) =>
                {
                    tr.localRotation = Quaternion.Euler(t * sp * 57.29578f, t * sp * 1.3f * 57.29578f, 0f);
                    tr.localPosition = new Vector3(vx, vy + Mathf.Sin(t + ph) * 0.6f, vz);
                };
            }

            // data cliffs at the rim: falling points
            {
                var d = new DotBuf();
                for (int i = 0; i < 700; i++)
                {
                    float a = b.R.Next() * Mathf.PI * 2f;
                    d.Add(Mathf.Cos(a) * (52f + b.R.Next() * 4f), b.R.Next() * 20f, Mathf.Sin(a) * (52f + b.R.Next() * 4f),
                          ZothPal.Scale(DG, 1f), 1.3f, b.R.Next());
                }
                var go = Piece(z, "datafall", Vector3.zero, null, d, Color.white, 1f, 8f, 90f, DG, 1f);
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) => { tr.localPosition = new Vector3(0f, -((t * 2f) % 4f), 0f); };
            }

            // relay 4 core: red lattice tower + point-cloud sphere + braille-dashed rings
            {
                var ta = new List<float>();
                ZothGeo.Truss(ta, 0f, 0f, 14f, 3.2f, 1.2f, 9, 6);
                var tl = new LineBuf();
                tl.AddFlat(ta, ZothPal.Scale(RED, 0.9f));
                Piece(z, "relay4_tower", new Vector3(26f, 0f, 0f), tl, null, Color.white, 1f, 8f, 120f, null, 1f);
            }
            {
                var sp = new List<Vector3>();
                ZothGeo.SphereCloud(sp, 0f, 17f, 0f, 3.4f, 700, b.R);
                var d = new DotBuf();
                foreach (var p in sp) d.Add(p, ZothPal.Scale(RED, 0.7f), 1.6f, b.R.Next());
                var go = Piece(z, "relay4_sphere", new Vector3(26f, 0f, 0f), null, d, Color.white, 1f, 8f, 140f, RED, 0.7f);
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) =>
                {
                    tr.localRotation = Quaternion.Euler(0f, t * 0.3f * 57.29578f, 0f);
                    float s = 1f + Mathf.Sin(t * 3f) * 0.04f;
                    tr.localScale = new Vector3(s, s, s);
                };
            }
            for (int i = 0; i < 4; i++)
            {
                var ra = new List<float>();
                ZothGeo.Ring(ra, 0f, 0f, 0f, 4.5f + i * 1.6f, 72, 2 + i % 2, 'y');
                var rl = new LineBuf();
                rl.AddFlat(ra, ZothPal.Scale(i % 2 == 1 ? RED : RED2, 1.3f));
                var go = Piece(z, "relay4_ring" + i, new Vector3(26f, 17f, 0f), rl, null, Color.white, 1f, 8f, 140f, null, 1f);
                int k = i;
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) =>
                {
                    float dir = (k % 2 == 0) ? 1f : -1f;
                    tr.localRotation = Quaternion.Euler(t * (0.4f + k * 0.15f) * dir * 57.29578f,
                                                        t * (0.3f + k * 0.1f) * dir * 57.29578f, 0f);
                };
            }
            b.col.Add(ZothCollider.Circle(26f, 0f, 3.5f));

            // three voice pylons
            string[] pids = new string[] { "p1", "p2", "p3" };
            float[] px = new float[] { 4f, 14f, 36f };
            float[] pz = new float[] { 26f, -24f, 20f };
            for (int i = 0; i < 3; i++)
            {
                var ta = new List<float>();
                ZothGeo.Truss(ta, 0f, 0f, 7f, 0.9f, 0.25f, 6, 3);
                var tl = new LineBuf();
                tl.AddFlat(ta, ZothPal.Scale(RED, 1.1f));
                var pgo = Piece(z, pids[i] + "_lines", new Vector3(px[i], h(px[i], pz[i]), pz[i]), tl, null, Color.white, 1f, 8f, 90f, null, 1f);

                var rr = new List<float>();
                ZothGeo.Ring(rr, 0f, 0f, 0f, 1.2f, 32, 2, 'y');
                ZothGeo.Ring(rr, 0f, 0f, 0f, 0.6f, 24, 1, 'y');
                var rl = new LineBuf();
                rl.AddFlat(rr, ZothPal.Scale(RED, 1.5f));
                var rgo = Piece(z, pids[i] + "_rings", new Vector3(px[i], h(px[i], pz[i]) + 7.6f, pz[i]), rl, null, Color.white, 1f, 8f, 90f, null, 1f);
                float ph = px[i];
                var an = rgo.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) =>
                {
                    tr.localRotation = Quaternion.Euler(Mathf.Sin(t * 2f + ph) * 7f, t * 1.5f * 57.29578f, 0f);
                };
                b.col.Add(ZothCollider.Circle(px[i], pz[i], 1f));
            }

            ZothGeo.Portal(b, -48f, 0f, Mathf.PI / 2f, ZothPal.Scale(DG, 0.9f));
            ZothGeo.Portal(b, 48f, 0f, Mathf.PI / 2f, ZothPal.Scale(RED2, 0.9f));
            z.portals.Add(new ZothPortal { pos = new Vector3(-48f, 0f, 0f), target = "hub", spawn = new Vector3(44f, 0f, 0f), spawnYaw = 270f, label = "relit city" });
            float skyYaw; var skySpawn = TargetSpawn("skyline", out skyYaw);
            z.portals.Add(new ZothPortal { pos = new Vector3(48f, 0f, 0f), target = "skyline", spawn = skySpawn, spawnYaw = skyYaw, label = "mode-7 skyline" });

            ZothGeo.StarField(b, 400, 260f, GD);

            Mount(z, b, RED, 5f, 55f, 0.45f);
            Debug.LogError(string.Format("[Zoth] zone relay: lines={0} dots={1} solidQuads={2} col={3}",
                b.lines.Verts / 2, b.dots.Count, b.solid.Verts / 4, b.col.Count));
            return z;
        }
        public static void Collide(ZothZone zone, ref Vector3 p, float r)
        {
            float unusedRoof;
            Collide(zone, ref p, r, out unusedRoof);
        }

        // Height-aware collision: pushes horizontally below roof height, and reports standable rooftop Y when above!
        public static void Collide(ZothZone zone, ref Vector3 p, float r, out float roofY)
        {
            roofY = -999f;
            for (int i = 0; i < zone.col.Count; i++)
            {
                var c = zone.col[i];
                float ch = c.height > 0.1f ? c.height : 16f;
                if (c.circle)
                {
                    float dx = p.x - c.cx, dz = p.z - c.cz;
                    float d = Mathf.Sqrt(dx * dx + dz * dz), m = c.r + r;
                    if (d < m && d > 1e-4f)
                    {
                        if (p.y >= ch - 0.55f) { if (ch > roofY) roofY = ch; }
                        else { p.x = c.cx + dx / d * m; p.z = c.cz + dz / d * m; }
                    }
                }
                else
                {
                    if (p.x > c.x0 - r && p.x < c.x1 + r && p.z > c.z0 - r && p.z < c.z1 + r)
                    {
                        // Standing or mantling on top of a building roof!
                        if (p.y >= ch - 0.72f)
                        {
                            if (ch > roofY) roofY = ch;
                            continue;
                        }
                        float dl = p.x - (c.x0 - r), dr = (c.x1 + r) - p.x;
                        float dt = p.z - (c.z0 - r), db = (c.z1 + r) - p.z;
                        float m = Mathf.Min(Mathf.Min(dl, dr), Mathf.Min(dt, db));
                        if (m == dl) p.x = c.x0 - r;
                        else if (m == dr) p.x = c.x1 + r;
                        else if (m == dt) p.z = c.z0 - r;
                        else p.z = c.z1 + r;
                    }
                }
            }
            var bb = zone.bounds;
            p.x = Mathf.Max(bb.x, Mathf.Min(bb.z, p.x));
            p.z = Mathf.Max(bb.y, Mathf.Min(bb.w, p.z));
        }

        // Tests whether a VR hand in zone-local space is touching/within reach of a climbable building wall.
        public static bool FindClimbable(ZothZone zone, Vector3 handLocal, float reach, out Vector3 wallPoint, out float roofY)
        {
            wallPoint = handLocal;
            roofY = 0f;
            if (zone == null) return false;
            float bestD = reach;
            bool found = false;

            for (int i = 0; i < zone.col.Count; i++)
            {
                var c = zone.col[i];
                float ch = c.height > 0.1f ? c.height : 16f;
                if (handLocal.y < 0.25f || handLocal.y > ch + 0.55f) continue;

                if (c.circle)
                {
                    float dx = handLocal.x - c.cx, dz = handLocal.z - c.cz;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);
                    float surf = Mathf.Abs(dist - c.r);
                    if (surf < bestD && dist > 1e-4f)
                    {
                        bestD = surf;
                        found = true;
                        wallPoint = new Vector3(c.cx + dx / dist * c.r, Mathf.Min(handLocal.y, ch), c.cz + dz / dist * c.r);
                        roofY = ch;
                    }
                }
                else
                {
                    float cx = Mathf.Clamp(handLocal.x, c.x0, c.x1);
                    float cz = Mathf.Clamp(handLocal.z, c.z0, c.z1);
                    float dx = handLocal.x - cx, dz = handLocal.z - cz;
                    float dist = Mathf.Sqrt(dx * dx + dz * dz);

                    // Also handle hand slightly penetrating the facade
                    if (dist < 0.001f)
                    {
                        float dl = handLocal.x - c.x0, dr = c.x1 - handLocal.x;
                        float dt = handLocal.z - c.z0, db = c.z1 - handLocal.z;
                        float m = Mathf.Min(Mathf.Min(dl, dr), Mathf.Min(dt, db));
                        if (m < reach)
                        {
                            bestD = 0f;
                            found = true;
                            if (m == dl) cx = c.x0;
                            else if (m == dr) cx = c.x1;
                            else if (m == dt) cz = c.z0;
                            else cz = c.z1;
                            wallPoint = new Vector3(cx, Mathf.Min(handLocal.y, ch), cz);
                            roofY = ch;
                        }
                    }
                    else if (dist < bestD)
                    {
                        bestD = dist;
                        found = true;
                        wallPoint = new Vector3(cx, Mathf.Min(handLocal.y, ch), cz);
                        roofY = ch;
                    }
                }
            }
            return found;
        }

        // Tests whether an airborne player is right beside a vertical building wall for Blade Runner Wall-Running.
        public static bool FindWallRun(ZothZone zone, Vector3 playerLocal, float reach, out Vector3 wallNormal, out Vector3 wallPoint)
        {
            wallNormal = Vector3.zero;
            wallPoint = playerLocal;
            if (zone == null) return false;
            float bestD = reach;
            bool found = false;

            for (int i = 0; i < zone.col.Count; i++)
            {
                var c = zone.col[i];
                float ch = c.height > 0.1f ? c.height : 16f;
                if (playerLocal.y < 0.6f || playerLocal.y > ch - 0.6f) continue;

                if (c.circle)
                {
                    float dx = playerLocal.x - c.cx, dz = playerLocal.z - c.cz;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    float surf = Mathf.Abs(d - c.r);
                    if (surf < bestD && d > 1e-4f)
                    {
                        bestD = surf; found = true;
                        wallNormal = new Vector3(dx / d, 0f, dz / d);
                        wallPoint = new Vector3(c.cx + wallNormal.x * c.r, playerLocal.y + 1.0f, c.cz + wallNormal.z * c.r);
                    }
                }
                else
                {
                    float cx = Mathf.Clamp(playerLocal.x, c.x0, c.x1);
                    float cz = Mathf.Clamp(playerLocal.z, c.z0, c.z1);
                    float dx = playerLocal.x - cx, dz = playerLocal.z - cz;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d > 0.001f && d < bestD)
                    {
                        bestD = d; found = true;
                        wallNormal = new Vector3(dx / d, 0f, dz / d);
                        wallPoint = new Vector3(cx, playerLocal.y + 1.0f, cz);
                    }
                }
            }
            return found;
        }

        // Raycasts from player hand to locate an elevated building edge/rooftop anchor for Skyline Grapple Zip-Launch.
        public static bool FindGrappleAnchor(ZothZone zone, Vector3 originLocal, Vector3 dir, float maxDist, out Vector3 anchorLocal)
        {
            anchorLocal = Vector3.zero;
            if (zone == null || dir.y < 0.10f) return false;
            dir.Normalize();
            float bestT = maxDist;
            bool found = false;

            for (int step = 3; step <= 36; step++)
            {
                float t = step * (maxDist / 36f);
                if (t >= bestT) break;
                Vector3 p = originLocal + dir * t;
                for (int i = 0; i < zone.col.Count; i++)
                {
                    var c = zone.col[i];
                    float ch = c.height > 0.1f ? c.height : 16f;
                    if (p.y < 1.5f || p.y > ch + 2.2f) continue;
                    bool hit = c.circle
                        ? ((p.x - c.cx) * (p.x - c.cx) + (p.z - c.cz) * (p.z - c.cz) <= (c.r + 0.9f) * (c.r + 0.9f))
                        : (p.x >= c.x0 - 0.9f && p.x <= c.x1 + 0.9f && p.z >= c.z0 - 0.9f && p.z <= c.z1 + 0.9f);
                    if (hit)
                    {
                        bestT = t;
                        found = true;
                        // Pull slightly above top edge if aiming near roofline so player vaults cleanly onto rooftops!
                        float targetY = (p.y > ch - 3.2f) ? ch + 0.45f : Mathf.Min(ch + 0.35f, p.y + 0.8f);
                        anchorLocal = new Vector3(p.x, targetY, p.z);
                        break;
                    }
                }
                if (found) break;
            }
            return found;
        }
    }
}
