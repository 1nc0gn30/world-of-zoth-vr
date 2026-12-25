using System.Collections.Generic;
using UnityEngine;

namespace Zoth
{
    // The 17 Act III-V lattice districts from the web build's zones2.js, one episode
    // technique each: fiber (Hilbert curve), clock (falling sand), streets (wave function
    // collapse), foundry (doom fire), caves (physarum), mirrors (kaleidoscope), deep
    // (wave-equation water + boids), skyline (mode-7 floor + 21 skybeams), abyss, citadel,
    // nullcore, loom, vault, astral, omega, horizon, rooftop (secret sunrise).
    //
    // Every world is merged into a few meshes (lines / dots / solid) through the ZothBuf
    // classes, carries its own h(x,z), palette accent, a distinct motif, its own sky
    // (Disc moon + StarField) and one walk-back portal to 'hub' near its spawn.
    public static class ZothWorlds
    {
        // ===================== spawn table =====================
        // Single source of truth: the hub gates and the world builders both read it, and the
        // world builders set z.spawn / z.spawnYaw from it, so the two can never drift apart.
        public static Vector3 SpawnPoint(string id, out float yaw)
        {
            switch (id)
            {
                case "fiber": yaw = 180f; return new Vector3(0f, 0f, 44f);
                case "clock": yaw = 180f; return new Vector3(0f, 0f, 42f);
                case "streets": yaw = 0f; return new Vector3(0f, 0f, -43f);
                case "foundry": yaw = 0f; return new Vector3(0f, 0f, -42f);
                case "caves": yaw = 270f; return new Vector3(42f, 0f, 0f);
                case "mirrors": yaw = 180f; return new Vector3(0f, 0f, 40f);
                case "deep": yaw = 270f; return new Vector3(40f, 0f, 0f);
                case "skyline": yaw = 90f; return new Vector3(-44f, 0f, 30f);
                case "abyss": yaw = 270f; return new Vector3(40f, 0f, 0f);
                case "citadel": yaw = 180f; return new Vector3(0f, 0f, 38f);
                case "nullcore": yaw = 180f; return new Vector3(0f, 0f, 36f);
                case "loom": yaw = 180f; return new Vector3(0f, 0f, 36f);
                case "vault": yaw = 180f; return new Vector3(0f, 0f, 36f);
                case "astral": yaw = 180f; return new Vector3(0f, 0f, 36f);
                case "omega": yaw = 180f; return new Vector3(0f, 0f, 36f);
                case "horizon": yaw = 180f; return new Vector3(0f, 0f, 36f);
                case "rooftop": yaw = 180f; return new Vector3(0f, 0f, 6f);
            }
            yaw = 0f; return Vector3.zero;
        }

        // ===================== the 17 districts, at Spacing multiples 2..18 =====================
        public static List<ZothZone> Build()
        {
            var list = new List<ZothZone>();
            int k = 2;
            list.Add(Fiber(Off(k++)));
            list.Add(Clock(Off(k++)));
            list.Add(Streets(Off(k++)));
            list.Add(Foundry(Off(k++)));
            list.Add(Caves(Off(k++)));
            list.Add(Mirrors(Off(k++)));
            list.Add(Deep(Off(k++)));
            list.Add(Skyline(Off(k++)));
            list.Add(Abyss(Off(k++)));
            list.Add(Citadel(Off(k++)));
            list.Add(NullCore(Off(k++)));
            list.Add(Loom(Off(k++)));
            list.Add(Vault(Off(k++)));
            list.Add(Astral(Off(k++)));
            list.Add(Omega(Off(k++)));
            list.Add(Horizon(Off(k++)));
            list.Add(Rooftop(Off(k++)));
            return list;
        }

        static Vector3 Off(int k) { return new Vector3(0f, 0f, k * ZothZones.Spacing); }

        // ===================== shared generation idioms (copied from ZothZones) =====================
        static ZothBrush Brush(int seed)
        {
            var b = new ZothBrush();
            b.R = new ZothRng(seed);
            return b;
        }

        static ZothZone Zone(ZothBrush b, string id, string name, string sub, Vector3 offset, float ambBase)
        {
            var z = new ZothZone();
            z.id = id; z.name = name; z.sub = sub; z.offset = offset; z.ambBase = ambBase;
            z.anim = b.anim; z.col = b.col;
            var root = new GameObject("ZothZone_" + id);
            root.transform.position = offset;
            z.root = root;
            return z;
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
            if (additive) mr.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return go;
        }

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

        // A dot cloud whose vertices are recomputed every frame by a delegate (packets / waves / embers).
        static ZothPoints Points(ZothZone z, string name, DotBuf d, Vector3[] basePos,
                                 float fogNear, float fogFar, float intensity, Vector3 bCenter, Vector3 bSize)
        {
            var mesh = d.Build(name);
            mesh.bounds = new Bounds(bCenter, bSize);
            var go = new GameObject(name);
            go.transform.SetParent(z.root.transform, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ZothMat.Dots(name + ".dots", intensity, fogNear, fogFar, 0.6f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var p = go.AddComponent<ZothPoints>();
            p.basePos = basePos; p.mesh = mesh;
            p.Init();
            return p;
        }

        static LineBuf RingBuf(float r, int n, int dash, char ax, Color col)
        {
            var a = new List<float>();
            ZothGeo.Ring(a, 0f, 0f, 0f, r, n, dash, ax);
            var l = new LineBuf();
            l.AddFlat(a, col);
            return l;
        }

        static LineBuf TrussBuf(float x, float z, float h, float r0, float r1, int levels, int sides, Color col)
        {
            var a = new List<float>();
            ZothGeo.Truss(a, x, z, h, r0, r1, levels, sides);
            var l = new LineBuf();
            l.AddFlat(a, col);
            return l;
        }

        static void WireOcta(LineBuf l, float s, float x, float y, float z, Color col)
        {
            var a = new List<float>();
            WireOcta(a, s, x, y, z);
            l.AddFlat(a, col);
        }

        // Flat-coordinate variant: appends xyz triples to a List<float> accumulator so the
        // caller can merge it with other flat geometry (ZothGeo.Ring/Truss) and flush once.
        static void WireOcta(List<float> l, float s, float x, float y, float z)
        {
            Vector3[] v = new Vector3[]
            {
                new Vector3(0f, s, 0f), new Vector3(0f, -s, 0f),
                new Vector3(s, 0f, 0f), new Vector3(-s, 0f, 0f),
                new Vector3(0f, 0f, s), new Vector3(0f, 0f, -s)
            };
            int[][] e = new int[][]
            {
                new[]{0,2}, new[]{0,3}, new[]{0,4}, new[]{0,5},
                new[]{1,2}, new[]{1,3}, new[]{1,4}, new[]{1,5},
                new[]{2,4}, new[]{4,3}, new[]{3,5}, new[]{5,2}
            };
            for (int i = 0; i < e.Length; i++)
            {
                Vector3 p = v[e[i][0]], q = v[e[i][1]];
                l.Add(x + p.x); l.Add(y + p.y); l.Add(z + p.z);
                l.Add(x + q.x); l.Add(y + q.y); l.Add(z + q.z);
            }
        }

        // Hilbert space-filling curve order-n index (matches geo.js hilbert()).
        static List<Vector2Int> Hilbert(int order)
        {
            int n = 1 << order;
            var o = new List<Vector2Int>(n * n);
            for (int d = 0; d < n * n; d++)
            {
                int x = 0, y = 0, t = d;
                for (int s = 1; s < n; s *= 2)
                {
                    int rx = 1 & (t / 2), ry = 1 & (t ^ rx);
                    if (ry == 0)
                    {
                        if (rx == 1) { x = s - 1 - x; y = s - 1 - y; }
                        int tmp = x; x = y; y = tmp;
                    }
                    x += s * rx; y += s * ry; t /= 4;
                }
                o.Add(new Vector2Int(x, y));
            }
            return o;
        }

        // One walk-back portal to 'hub': placed behind the player's spawn, arch turned to face
        // the player, landing them next to the hub gate that owns this district.
        static void HubGate(ZothZone z, ZothBrush b, Vector3 spawn, float yaw, Color col)
        {
            float hy;
            Vector3 land = ZothZones.HubLanding(z.id, out hy);
            Vector3 back = new Vector3(-Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, -Mathf.Cos(yaw * Mathf.Deg2Rad));
            Vector3 p = spawn + back * 5.5f;
            p.x = Mathf.Clamp(p.x, z.bounds.x + 1.2f, z.bounds.z - 1.2f);
            p.z = Mathf.Clamp(p.z, z.bounds.y + 1.2f, z.bounds.w - 1.2f);
            ZothGeo.Portal(b, p.x, p.z, yaw + 180f, col);
            z.portals.Add(new ZothPortal
            {
                pos = new Vector3(p.x, 0f, p.z),
                target = "hub",
                spawn = land,
                spawnYaw = hy,
                label = "relit city"
            });
        }

        static void MountLine(ZothZone z, ZothBrush b)
        {
            Debug.LogError(string.Format("[Zoth] zone {0}: lines={1} dots={2} solidQuads={3} col={4} portals={5}",
                z.id, b.lines.Verts / 2, b.dots.Count, b.solid.Verts / 4, b.col.Count, z.portals.Count));
        }

        // ===================== FIBER TUNNELS: Hilbert space-filling curve =====================
        static ZothZone Fiber(Vector3 off)
        {
            var b = Brush(31);
            float yaw; var sp = SpawnPoint("fiber", out yaw);
            var z = Zone(b, "fiber", "fiber tunnels", "hilbert curve · kraken", off, 96f);
            z.bounds = new Vector4(-48f, -48f, 48f, 48f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Scale(ZothPal.DDG, 1f); z.stars = 0.6f;

            Color GD = ZothPal.GD, DG = ZothPal.Scale(ZothPal.DG, 1f), DDG = ZothPal.DDG, RED = ZothPal.RED;
            System.Func<float, float, float> flat = (x, zz) => 0f;
            z.h = flat;

            ZothGeo.Grid(b, -48f, 48f, -48f, 48f, 2.5f, flat, ZothPal.Scale(DDG, 1.6f), 1f);
            ZothGeo.GroundPlane(b, 192f, flat, 2.5f);
            ZothGeo.DotPlane(b, -48f, 48f, -48f, 48f, 2.5f, flat, ZothPal.Scale(DG, 1.1f), 1.4f, 0.02f);

            var H = Hilbert(4);
            float S = 6f, o0 = -45f;
            Vector2[] path = new Vector2[H.Count];
            for (int i = 0; i < H.Count; i++) path[i] = new Vector2(o0 + H[i].x * S, o0 + H[i].y * S);

            for (int i = 1; i < path.Length; i++)
            {
                Vector2 p0 = path[i - 1], p1 = path[i];
                b.lines.Add(p0.x, 0.08f, p0.y, p1.x, 0.08f, p1.y, ZothPal.Scale(GD, 1.1f));
                b.lines.Add(p0.x, 2.6f, p0.y, p1.x, 2.6f, p1.y, ZothPal.Scale(GD, 0.6f));
            }
            for (int i = 0; i < path.Length; i++)
            {
                Vector2 p = path[i], q = path[Mathf.Min(path.Length - 1, i + 1)];
                float ang = Mathf.Atan2(q.y - p.y, q.x - p.x) + Mathf.PI * 0.5f;
                for (int k = 0; k < 10; k++)
                {
                    float a0 = k / 10f * Mathf.PI, a1 = (k + 1) / 10f * Mathf.PI;
                    float c0 = Mathf.Cos(a0), c1 = Mathf.Cos(a1), s0 = Mathf.Sin(a0), s1 = Mathf.Sin(a1);
                    b.lines.Add(p.x + Mathf.Cos(ang) * c0 * 1.6f, s0 * 2.6f, p.y + Mathf.Sin(ang) * c0 * 1.6f,
                                 p.x + Mathf.Cos(ang) * c1 * 1.6f, s1 * 2.6f, p.y + Mathf.Sin(ang) * c1 * 1.6f,
                                 ZothPal.Scale(DG, 1.1f));
                }
            }

            // packets running along the curve (per-frame dot animation)
            int NP = 60;
            var pkd = new DotBuf();
            var baseP = new Vector3[NP];
            for (int i = 0; i < NP; i++)
            {
                baseP[i] = new Vector3(path[0].x, 1.3f, path[0].y);
                pkd.Add(baseP[i], ZothPal.BONE, 2.4f, i * 0.13f);
            }
            var packets = Points(z, "fiber_packets", pkd, baseP, 4f, 44f, 1.6f, new Vector3(0f, 1.3f, 0f), new Vector3(130f, 8f, 130f));
            var pp = path;
            packets.update = (v, t) =>
            {
                for (int i = 0; i < NP; i++)
                {
                    float u = ((t * 0.04f + i / (float)NP) % 1f) * (pp.Length - 1);
                    int kk = Mathf.Clamp((int)u, 0, pp.Length - 2);
                    float f = u - kk;
                    Vector3 pos = new Vector3(Mathf.Lerp(pp[kk].x, pp[kk + 1].x, f),
                                              1.3f + Mathf.Sin(t * 3f + i) * 0.2f,
                                              Mathf.Lerp(pp[kk].y, pp[kk + 1].y, f));
                    int vv = i * 4;
                    v[vv] = pos; v[vv + 1] = pos; v[vv + 2] = pos; v[vv + 3] = pos;
                }
            };

            // three junction boxes with spinning rings (quest goals)
            float[][] jc = new float[][] { new[] { -33f, -33f }, new[] { 27f, -21f }, new[] { -9f, 33f } };
            for (int i = 0; i < jc.Length; i++)
            {
                float jx = jc[i][0], jz = jc[i][1];
                var box = new LineBuf();
                ZothGeo.BoxEdges(box, jx, 0f, jz, 1.6f, 2.2f, 1.6f, ZothPal.Scale(RED, 1.2f));
                Piece(z, "fiber_junc" + i, Vector3.zero, box, null, Color.white, 1.4f, 4f, 60f, null, 1f);
                var go = Piece(z, "fiber_jring" + i, new Vector3(jx, 2.6f, jz),
                               RingBuf(1.2f, 24, 2, 'y', ZothPal.Scale(RED, 1.6f)), null,
                               Color.white, 1.6f, 4f, 60f, null, 1f);
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * 40f, 0f); };
                b.col.Add(ZothCollider.Circle(jx, jz, 1f));
            }

            ZothGeo.Disc(b, 0f, 60f, -140f, 8f, 500, ZothPal.Scale(GD, 0.8f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 1000, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(GD, 1.1f));

            Mount(z, b, ZothPal.Scale(ZothPal.DG, 0.9f), 5f, 50f, 0.4f);
            MountLine(z, b);
            return z;
        }

        // ===================== SAND CLOCKTOWER: falling-sand automaton =====================
        static ZothZone Clock(Vector3 off)
        {
            var b = Brush(41);
            float yaw; var sp = SpawnPoint("clock", out yaw);
            var z = Zone(b, "clock", "sand clocktower", "falling sand · 06:12", off, 66f);
            z.bounds = new Vector4(-48f, -48f, 48f, 48f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Scale(ZothPal.DDG, 1f); z.stars = 1.6f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, DDG = ZothPal.DDG, RED = ZothPal.RED, BONE = ZothPal.BONE;

            System.Func<float, float, float> h = (x, zz) =>
            {
                float r = Mathf.Sqrt(x * x + zz * zz);
                return r < 10f ? 0f : Mathf.Min(6f, Mathf.Floor((r - 10f) / 7f)) * 0.9f;
            };
            z.h = h;

            ZothGeo.Grid(b, -48f, 48f, -48f, 48f, 2.5f, h, ZothPal.Scale(DDG, 1.6f), 1f);
            ZothGeo.GroundPlane(b, 192f, h, 2.5f);
            ZothGeo.DotPlane(b, -48f, 48f, -48f, 48f, 2.5f, h, ZothPal.Scale(DG, 1.1f), 1.4f, 0.02f);

            // tower
            Piece(z, "clock_tower", Vector3.zero, TrussBuf(0f, 0f, 30f, 4.2f, 2.6f, 12, 4, ZothPal.Scale(DG, 1.2f)),
                  null, Color.white, 1.2f, 6f, 120f, null, 1f);

            // clock face (rings live on the tower at y=24)
            var face = new LineBuf();
            {
                var a = new List<float>();
                ZothGeo.Ring(a, 0f, 0f, 0f, 4f, 64, 1, 'z');
                ZothGeo.Ring(a, 0f, 0f, 0f, 3.4f, 12, 1, 'z');
                for (int i = 0; i < 12; i++)
                {
                    float ang = i / 12f * Mathf.PI * 2f;
                    a.Add(Mathf.Cos(ang) * 3.4f); a.Add(Mathf.Sin(ang) * 3.4f); a.Add(0f);
                    a.Add(Mathf.Cos(ang) * 3.9f); a.Add(Mathf.Sin(ang) * 3.9f); a.Add(0f);
                }
                face.AddFlat(a, ZothPal.Scale(GD, 1.4f));
            }
            Piece(z, "clock_face", new Vector3(0f, 24f, 4.4f), face, null, Color.white, 1.4f, 6f, 120f, null, 1f);

            // hands (animated sweep)
            var hands = new LineBuf();
            hands.Add(0f, 0f, 0f, 0f, 2.2f, 0f, ZothPal.Scale(BONE, 1.8f));
            hands.Add(0f, 0f, 0f, 0f, 3.3f, 0f, ZothPal.Scale(GD, 1.8f));
            var hgo = Piece(z, "clock_hands", new Vector3(0f, 24f, 4.5f), hands, null, Color.white, 1.8f, 6f, 120f, null, 1f);
            var han = hgo.AddComponent<ZothPieceAnim>();
            han.anim = (tr, t) =>
            {
                float mins = 6f * 60f + 12f + t * 0.5f;
                tr.localRotation = Quaternion.Euler(0f, 0f, -((mins / 60f) % 12f) / 12f * 360f);
            };

            // dune terraces
            for (int k = 1; k < 7; k++)
            {
                var l = RingBuf(10f + k * 7f, 96, 2, 'y', ZothPal.Scale(DG, 1f));
                Piece(z, "clock_terrace" + k, new Vector3(0f, k * 0.9f + 0.05f, 0f), l, null, Color.white, 1f, 6f, 70f, null, 1f);
            }

            // hourglass (spinning red glass) above the tower
            var glass = new LineBuf();
            {
                var a = new List<float>();
                ZothGeo.Truss(a, 0f, 0f, 4f, 1.6f, 0.3f, 4, 6);
                ZothGeo.Truss(a, 0f, 0f, -4f, 1.6f, 0.3f, 4, 6);
                glass.AddFlat(a, ZothPal.Scale(RED, 1.4f));
            }
            var ggo = Piece(z, "clock_glass", new Vector3(0f, 34.5f, 0f), glass, null, Color.white, 1.4f, 6f, 90f, null, 1f);
            var gan = ggo.AddComponent<ZothPieceAnim>();
            gan.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * 22f, 0f); };

            // escapement wheel at the base
            var esc = RingBuf(3f, 24, 1, 'x', ZothPal.Scale(GD, 1.35f));
            var ego = Piece(z, "clock_escapement", new Vector3(0f, 15f, 0f), esc, null, Color.white, 1.35f, 6f, 110f, null, 1f);
            var wan = ego.AddComponent<ZothPieceAnim>();
            wan.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * 8f, Mathf.Floor(t * 2f) * 7.5f); };

            b.col.Add(ZothCollider.Circle(0f, 0f, 4.6f));
            b.col.Add(ZothCollider.Circle(0f, 0f, 2.6f));

            ZothGeo.Disc(b, 0f, 60f, -140f, 9f, 600, ZothPal.Scale(GD, 0.8f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 1600, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(GD, 1.2f));

            Mount(z, b, GD, 5f, 56f, 0.3f);
            MountLine(z, b);
            return z;
        }

        // ===================== COLLAPSE STREETS: wave function collapse =====================
        static ZothZone Streets(Vector3 off)
        {
            var b = Brush(51);
            float yaw; var sp = SpawnPoint("streets", out yaw);
            var z = Zone(b, "streets", "collapse streets", "wave function collapse · athena", off, 44f);
            z.bounds = new Vector4(-48f, -48f, 48f, 48f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Scale(ZothPal.DG, 0.7f); z.stars = 1f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, DDG = ZothPal.DDG, BONE = ZothPal.BONE, RED = ZothPal.RED;
            System.Func<float, float, float> flat = (x, zz) => 0f;
            z.h = flat;

            ZothGeo.Grid(b, -48f, 48f, -48f, 48f, 2.5f, flat, ZothPal.Scale(DDG, 1.6f), 2f);
            ZothGeo.GroundPlane(b, 192f, flat, 2.5f);
            ZothGeo.DotPlane(b, -48f, 48f, -48f, 48f, 2.5f, flat, ZothPal.Scale(DG, 1.1f), 1.4f, 0.02f);

            // two solved road crosses (the collapsed lattice): N-S and E-W through the plaza
            for (float s = -46f; s < 46f; s += 4f)
            {
                b.lines.Add(-1.4f, 0.03f, s, -1.4f, 0.03f, s + 4f, ZothPal.Scale(GD, 0.8f));
                b.lines.Add(1.4f, 0.03f, s, 1.4f, 0.03f, s + 4f, ZothPal.Scale(GD, 0.8f));
                b.lines.Add(s, 0.03f, -1.4f, s + 4f, 0.03f, -1.4f, ZothPal.Scale(GD, 0.8f));
                b.lines.Add(s, 0.03f, 1.4f, s + 4f, 0.03f, 1.4f, ZothPal.Scale(GD, 0.8f));
            }

            // deterministic city: buildings on a jittered grid, roads kept clear
            Color edge = ZothPal.Scale(GD, 0.75f), band = ZothPal.Scale(DG, 0.9f), win = ZothPal.Scale(GD, 1.2f);
            for (int gx = -5; gx <= 5; gx++)
            {
                for (int gz = -5; gz <= 5; gz++)
                {
                    if (gx == 0 || gz == 0) continue;
                    float x = gx * 9.5f + (b.R.Next() - 0.5f) * 1.6f;
                    float zz = gz * 9.5f + (b.R.Next() - 0.5f) * 1.6f;
                    float w = 3.2f + b.R.Next() * 2.8f, dd = 3.2f + b.R.Next() * 2.8f;
                    float hh = 4f + b.R.Next() * 16f;
                    ZothGeo.Building(b, x, zz, w, dd, hh, b.R, edge, band, win);
                }
            }

            // three superposed cells: every tile option overlapping until collapsed (flicker)
            float[][] sup = new float[][] { new[] { 2f * 8f - 48f, 2f * 8f - 48f }, new[] { 9f * 8f - 48f, 3f * 8f - 48f }, new[] { 3f * 8f - 48f, 9f * 8f - 48f } };
            for (int i = 0; i < sup.Length; i++)
            {
                float cx = sup[i][0], cz = sup[i][1];
                var grp = new GameObject("streets_sup" + i);
                grp.transform.SetParent(z.root.transform, false);
                grp.transform.localPosition = new Vector3(cx, 0f, cz);
                var rends = new List<Renderer>();
                for (int k = 0; k < 4; k++)
                {
                    var lb = new LineBuf();
                    Color oc = (k % 2 == 0) ? ZothPal.Scale(GD, 1.3f) : ZothPal.Scale(BONE, 1.3f);
                    if (k == 0) ZothGeo.BoxEdges(lb, 0f, 0f, 0f, 4f, 6f, 4f, oc);
                    else if (k == 1) { lb.Add(-1.4f, 0.05f, -4f, -1.4f, 0.05f, 4f, oc); lb.Add(1.4f, 0.05f, -4f, 1.4f, 0.05f, 4f, oc); }
                    else if (k == 2) { lb.Add(-4f, 0.05f, -1.4f, 4f, 0.05f, -1.4f, oc); lb.Add(-4f, 0.05f, 1.4f, 4f, 0.05f, 1.4f, oc); }
                    else ZothGeo.BoxEdges(lb, 0f, 0f, 0f, 2.5f, 10f, 2.5f, oc);
                    var go = AddMesh(grp, "opt" + k, lb.Build("sup" + i + "_" + k),
                                     ZothMat.Lines("sup" + i + "." + k, Color.white, 1.3f, 6f, 60f, 0f), true);
                    rends.Add(go.GetComponent<MeshRenderer>());
                }
                var an = grp.AddComponent<ZothPieceAnim>();
                float seedOff = cx * 0.03f;
                an.anim = (tr, t) =>
                {
                    int f = Mathf.FloorToInt(t * 9f + seedOff) % 4; if (f < 0) f += 4;
                    for (int r = 0; r < rends.Count; r++) rends[r].enabled = (r == f);
                };
                b.col.Add(ZothCollider.Circle(cx, cz, 3f));
            }

            ZothGeo.Disc(b, 0f, 60f, -150f, 8f, 500, ZothPal.Scale(GD, 0.7f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 1800, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(RED, 0.9f));

            Mount(z, b, ZothPal.Scale(GD, 0.9f), 5f, 52f, 0.35f);
            MountLine(z, b);
            return z;
        }

        // ===================== DOOM-FIRE FOUNDRY =====================
        static ZothZone Foundry(Vector3 off)
        {
            var b = Brush(61);
            float yaw; var sp = SpawnPoint("foundry", out yaw);
            var z = Zone(b, "foundry", "doom-fire foundry", "ignis's forge", off, 58f);
            z.bounds = new Vector4(-46f, -46f, 46f, 46f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Scale(ZothPal.RED3, 1f); z.stars = 0.3f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, DDG = ZothPal.DDG, RED = ZothPal.RED, EMBER = ZothPal.Hex("#fb923c");
            System.Func<float, float, float> flat = (x, zz) => 0f;
            z.h = flat;

            ZothGeo.Grid(b, -46f, 46f, -46f, 46f, 2.5f, flat, ZothPal.Scale(DDG, 1.6f), 1f);
            ZothGeo.GroundPlane(b, 184f, flat, 2.5f);
            ZothGeo.DotPlane(b, -46f, 46f, -46f, 46f, 2.5f, flat, ZothPal.Scale(DG, 1.1f), 1.4f, 0.02f);

            // three furnace mouths with ember curtains
            float[][] walls = new float[][] { new[] { 0f, -30f, 0f }, new[] { -30f, 0f, Mathf.PI / 2f }, new[] { 30f, 0f, -Mathf.PI / 2f } };
            for (int i = 0; i < walls.Length; i++)
            {
                float wx = walls[i][0], wz = walls[i][1], wr = walls[i][2];
                var fr = new LineBuf();
                ZothGeo.BoxEdges(fr, 0f, 0f, 0f, 37f, 19f, 1f, ZothPal.Scale(DG, 1.2f));
                var go = Piece(z, "foundry_wall" + i, new Vector3(wx, -0.5f, wz), fr, null, Color.white, 1.2f, 6f, 70f, null, 1f);
                go.transform.localRotation = Quaternion.Euler(0f, wr * Mathf.Rad2Deg, 0f);
            }

            // grates
            var gr = new LineBuf();
            for (float x = -20f; x <= 20f; x += 2f) gr.Add(x, 0.05f, -20f, x, 0.05f, 20f, ZothPal.Scale(DDG, 1.4f));
            Piece(z, "foundry_grate", Vector3.zero, gr, null, Color.white, 1.4f, 6f, 50f, null, 1f);

            // three anvils (quest goals)
            float[][] anv = new float[][] { new[] { -16f, -14f }, new[] { 16f, -14f }, new[] { 0f, 16f } };
            for (int i = 0; i < anv.Length; i++)
            {
                var a = new LineBuf();
                ZothGeo.BoxEdges(a, anv[i][0], 0f, anv[i][1], 2.2f, 1.2f, 1.2f, ZothPal.Scale(GD, 1.3f));
                ZothGeo.BoxEdges(a, anv[i][0], 1.2f, anv[i][1], 3f, 0.5f, 1.4f, ZothPal.Scale(GD, 1.3f));
                Piece(z, "foundry_anvil" + i, Vector3.zero, a, null, Color.white, 1.3f, 6f, 60f, null, 1f);
                b.col.Add(ZothCollider.Circle(anv[i][0], anv[i][1], 1.3f));
            }

            // ember rain rising (per-frame dot animation)
            const int NE = 200;
            var baseE = new Vector3[NE];
            var ed = new DotBuf();
            for (int i = 0; i < NE; i++)
            {
                baseE[i] = new Vector3((b.R.Next() - 0.5f) * 90f, b.R.Next() * 14f, (b.R.Next() - 0.5f) * 90f);
                ed.Add(baseE[i], ZothPal.Scale(EMBER, 1.3f), 1.8f, i * 0.11f);
            }
            var embers = Points(z, "foundry_embers", ed, baseE, 6f, 50f, 1.6f, new Vector3(0f, 7f, 0f), new Vector3(95f, 24f, 95f));
            embers.update = (v, t) =>
            {
                for (int i = 0; i < NE; i++)
                {
                    Vector3 p = baseE[i];
                    p.y = (p.y + t * 1.5f) % 16f;
                    int vv = i * 4;
                    v[vv] = p; v[vv + 1] = p; v[vv + 2] = p; v[vv + 3] = p;
                }
            };

            // stoke core (animated pulse)
            var core = RingBuf(2.4f, 32, 1, 'y', ZothPal.Scale(RED, 1.5f));
            var cgo = Piece(z, "foundry_stoke", new Vector3(0f, 3f, 0f), core, null, Color.white, 1.5f, 6f, 80f, null, 1f);
            var can = cgo.AddComponent<ZothPieceAnim>();
            can.anim = (tr, t) => { float s = 1f + Mathf.Sin(t * 4f) * 0.18f; tr.localScale = new Vector3(s, 1f, s); };
            b.col.Add(ZothCollider.Circle(0f, 0f, 2.6f));

            ZothGeo.Disc(b, 20f, 50f, -140f, 8f, 500, ZothPal.Scale(EMBER, 0.9f), 1.4f, 6f, new Vector2(3f, -2f));
            ZothGeo.StarField(b, 700, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(EMBER, 1.2f));

            Mount(z, b, EMBER, 5f, 50f, 0.4f);
            MountLine(z, b);
            return z;
        }

        // ===================== PHYSARUM CAVES =====================
        static ZothZone Caves(Vector3 off)
        {
            var b = Brush(71);
            float yaw; var sp = SpawnPoint("caves", out yaw);
            var z = Zone(b, "caves", "physarum caves", "the slime trail · lycan", off, 72f);
            z.bounds = new Vector4(-46f, -46f, 46f, 46f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Scale(ZothPal.RED3, 1f); z.stars = 0.2f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, DDG = ZothPal.DDG, RED = ZothPal.RED;

            System.Func<float, float, float> h = (x, zz) =>
                0.6f * Mathf.Sin(x * 0.12f) * Mathf.Cos(zz * 0.1f) + Mathf.Max(0f, Mathf.Sqrt(x * x + zz * zz) - 38f) * 0.5f;
            z.h = h;

            ZothGeo.Grid(b, -46f, 46f, -46f, 46f, 2f, h, ZothPal.Scale(DDG, 1.7f), 1f);
            ZothGeo.GroundPlane(b, 184f, h, 2f);
            ZothGeo.DotPlane(b, -46f, 46f, -46f, 46f, 2.5f, h, ZothPal.Scale(RED, 0.6f), 1.4f, 0.02f);

            // jagged cave ribs + stalactites around the rim
            var rb = new LineBuf();
            for (int i = 0; i < 46; i++)
            {
                float a = i / 46f * Mathf.PI * 2f, r = 40f + b.R.Next() * 6f;
                float px = Mathf.Cos(a) * r, pz = Mathf.Sin(a) * r;
                for (int j = 0; j < 6; j++)
                {
                    float y0 = j * 2.4f, y1 = (j + 1) * 2.4f;
                    float nx = Mathf.Cos(a) * (r - j * 2.8f) + (b.R.Next() - 0.5f);
                    float nz = Mathf.Sin(a) * (r - j * 2.8f) + (b.R.Next() - 0.5f);
                    rb.Add(px, y0 + h(px, pz), pz, nx, y1 + h(px, pz), nz, ZothPal.Scale(DG, 1.2f));
                    px = nx; pz = nz;
                }
            }
            for (int i = 0; i < 60; i++)
            {
                float x = (b.R.Next() - 0.5f) * 70f, zz = (b.R.Next() - 0.5f) * 70f;
                float l = 1f + b.R.Next() * 3.5f;
                rb.Add(x, 14f, zz, x, 14f - l, zz, ZothPal.Scale(RED, 0.9f));
            }
            Piece(z, "caves_ribs", Vector3.zero, rb, null, Color.white, 1.2f, 4f, 44f, null, 1f);

            // three slime nodes (pulsing dot spheres)
            float[][] nodes = new float[][] { new[] { -24f, -18f }, new[] { 22f, -24f }, new[] { 18f, 22f } };
            for (int i = 0; i < nodes.Length; i++)
            {
                var sp2 = new List<Vector3>();
                ZothGeo.SphereCloud(sp2, 0f, 1.6f, 0f, 1.4f, 180, b.R);
                var d = new DotBuf();
                foreach (var p in sp2) d.Add(p, ZothPal.Scale(RED, 1.2f), 2f, b.R.Next());
                var go = Piece(z, "caves_node" + i, new Vector3(nodes[i][0], 0f, nodes[i][1]), null, d, Color.white, 1.3f, 4f, 50f, RED, 1.3f);
                float ph = nodes[i][0];
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) => { float s = 1f + Mathf.Sin(t * 2.5f + ph) * 0.08f; tr.localScale = new Vector3(1f, s, 1f); };
                b.col.Add(ZothCollider.Circle(nodes[i][0], nodes[i][1], 1.2f));
            }

            ZothGeo.Disc(b, 0f, 55f, -140f, 7f, 500, ZothPal.Scale(RED, 0.7f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 500, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(RED, 1.1f));

            Mount(z, b, RED, 5f, 42f, 0.3f);
            MountLine(z, b);
            return z;
        }

        // ===================== HALL OF MIRRORS: kaleidoscope =====================
        static ZothZone Mirrors(Vector3 off)
        {
            var b = Brush(81);
            float yaw; var sp = SpawnPoint("mirrors", out yaw);
            var z = Zone(b, "mirrors", "hall of mirrors", "every clone has a seam", off, 90f);
            z.bounds = new Vector4(-28f, -28f, 28f, 44f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Scale(ZothPal.DDG, 1f); z.stars = 0.8f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, DDG = ZothPal.DDG, BONE = ZothPal.BONE, RED = ZothPal.RED;
            System.Func<float, float, float> flat = (x, zz) => 0f;
            z.h = flat;

            ZothGeo.Grid(b, -28f, 28f, -28f, 44f, 2.5f, flat, ZothPal.Scale(DDG, 1.6f), 2f);
            ZothGeo.GroundPlane(b, 168f, flat, 2.5f);
            ZothGeo.DotPlane(b, -28f, 28f, -28f, 44f, 2.5f, flat, ZothPal.Scale(DG, 1.1f), 1.4f, 0.02f);

            // octagon of tall mirror frames
            var fr = new LineBuf();
            for (int k = 0; k < 8; k++)
            {
                float a = k / 8f * Mathf.PI * 2f, c = (k + 1) / 8f * Mathf.PI * 2f, r = 30f;
                float x0 = Mathf.Cos(a) * r, z0 = Mathf.Sin(a) * r, x1 = Mathf.Cos(c) * r, z1 = Mathf.Sin(c) * r;
                for (float y = 0f; y <= 16f; y += 4f) fr.Add(x0, y, z0, x1, y, z1, ZothPal.Scale(DG, 1.1f));
                fr.Add(x0, 0f, z0, x0, 16f, z0, ZothPal.Scale(DG, 1.1f));
                for (int i = 1; i < 6; i++)
                {
                    float f = i / 6f;
                    fr.Add(x0 + (x1 - x0) * f, 0f, z0 + (z1 - z0) * f, x0 + (x1 - x0) * f, 16f, z0 + (z1 - z0) * f, ZothPal.Scale(DG, 1.1f));
                }
            }
            Piece(z, "mirrors_octagon", new Vector3(0f, 0f, 8f), fr, null, Color.white, 1.1f, 6f, 80f, null, 1f);
            for (int k = 0; k < 8; k++)
            {
                float a = (k + 0.5f) / 8f * Mathf.PI * 2f;
                b.col.Add(ZothCollider.Circle(Mathf.Cos(a) * 30f + 0f, Mathf.Sin(a) * 30f + 8f, 3f));
            }

            // inner mirror pillars
            var ps = new LineBuf();
            for (int k = 0; k < 6; k++)
            {
                float a = k / 6f * Mathf.PI * 2f + 0.3f, r = 15f;
                float x = Mathf.Cos(a) * r, zz = Mathf.Sin(a) * r;
                ZothGeo.BoxEdges(ps, x, 0f, zz, 0.6f, 7f, 2.6f, ZothPal.Scale(GD, 1.2f));
                b.col.Add(ZothCollider.Circle(x, zz, 1.2f));
            }
            Piece(z, "mirrors_pillars", Vector3.zero, ps, null, Color.white, 1.2f, 6f, 70f, null, 1f);

            // kaleidoscope rosette (spinning)
            var rose = new LineBuf();
            {
                var a = new List<float>();
                for (int k = 0; k < 16; k++)
                {
                    float ang = k / 16f * Mathf.PI * 2f;
                    a.Add(0f); a.Add(0.05f); a.Add(0f);
                    a.Add(Mathf.Cos(ang) * 12f); a.Add(0.05f); a.Add(Mathf.Sin(ang) * 12f);
                }
                for (float r = 3f; r <= 12f; r += 3f) ZothGeo.Ring(a, 0f, 0.05f, 0f, r, 64, 2, 'y');
                rose.AddFlat(a, ZothPal.Scale(GD, 0.9f));
            }
            var rgo = Piece(z, "mirrors_rosette", Vector3.zero, rose, null, Color.white, 0.9f, 6f, 50f, null, 1f);
            var ran = rgo.AddComponent<ZothPieceAnim>();
            ran.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * 6f, 0f); };

            // central obelisk (counter-spinning) replaces the Blender mesh
            var ob = new LineBuf();
            ZothGeo.BoxEdges(ob, 0f, 0f, 0f, 1.6f, 9f, 1.6f, ZothPal.Scale(BONE, 1.35f));
            for (float y = 0.8f; y < 9f; y += 1.4f) ZothGeo.BoxEdges(ob, 0f, y, 0f, 2.2f, 0.2f, 2.2f, ZothPal.Scale(GD, 1.1f));
            var ogo = Piece(z, "mirrors_obelisk", new Vector3(0f, 0f, -8f), ob, null, Color.white, 1.35f, 6f, 70f, null, 1f);
            var oan = ogo.AddComponent<ZothPieceAnim>();
            oan.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, -t * 20f, 0f); };
            b.col.Add(ZothCollider.Circle(0f, -8f, 1.6f));

            ZothGeo.Disc(b, 0f, 60f, -140f, 8f, 500, ZothPal.Scale(BONE, 0.8f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 1400, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(BONE, 1.1f));

            Mount(z, b, ZothPal.Scale(BONE, 0.9f), 5f, 52f, 0.3f);
            MountLine(z, b);
            return z;
        }

        // ===================== DEEP-WATER MEMORY (wave equation + boids) =====================
        static ZothZone Deep(Vector3 off)
        {
            var b = Brush(91);
            float yaw; var sp = SpawnPoint("deep", out yaw);
            var z = Zone(b, "deep", "deep-water memory", "leviathan remembers", off, 63f);
            z.bounds = new Vector4(-46f, -46f, 46f, 46f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Hex("#2a2246"); z.stars = 0.6f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, VIOLET = ZothPal.Hex("#8b5cf6"), BONE = ZothPal.BONE;
            System.Func<float, float, float> flat = (x, zz) => 0f;
            z.h = flat;

            ZothGeo.Grid(b, -46f, 46f, -46f, 46f, 2.5f, flat, ZothPal.Hex("#1c1a2a"), 2f);
            ZothGeo.GroundPlane(b, 184f, flat, 2.5f);

            // wave field: a dot plane lifted by travelling ripples (per-frame dot animation)
            var wv = new List<Vector3>();
            for (float x = -46f; x <= 46f; x += 2f)
                for (float zz = -46f; zz <= 46f; zz += 2f)
                    wv.Add(new Vector3(x, 0.2f, zz));
            var wd = new DotBuf();
            for (int i = 0; i < wv.Count; i++) wd.Add(wv[i], ZothPal.Scale(VIOLET, 1.2f), 1.6f, i * 0.03f);
            var baseW = wv.ToArray();
            var wave = Points(z, "deep_wave", wd, baseW, 5f, 46f, 1.2f, Vector3.zero, new Vector3(100f, 8f, 100f));
            wave.update = (v, t) =>
            {
                for (int i = 0; i < baseW.Length; i++)
                {
                    float x = baseW[i].x, zz = baseW[i].z;
                    float y = 0.35f * Mathf.Sin(Mathf.Sqrt((x - 10f) * (x - 10f) + (zz + 8f) * (zz + 8f)) * 0.45f - t * 2f)
                            + 0.25f * Mathf.Sin(Mathf.Sqrt((x + 20f) * (x + 20f) + (zz - 14f) * (zz - 14f)) * 0.5f - t * 1.6f)
                            + 0.2f;
                    Vector3 p = new Vector3(x, y, zz);
                    int vv = i * 4;
                    v[vv] = p; v[vv + 1] = p; v[vv + 2] = p; v[vv + 3] = p;
                }
            };

            // light shafts
            var sh = new LineBuf();
            for (int i = 0; i < 40; i++)
            {
                float x = (b.R.Next() - 0.5f) * 80f, zz = (b.R.Next() - 0.5f) * 80f;
                for (float y = 4f; y < 30f; y += 1.2f) sh.Add(x, y, zz, x + 0.4f, y + 0.6f, zz, ZothPal.Scale(GD, 0.5f));
            }
            Piece(z, "deep_shafts", Vector3.zero, sh, null, Color.white, 0.5f, 6f, 60f, null, 1f);

            // boids school (rotating gold swarm)
            var bd = new DotBuf();
            var fish = new List<Vector3>();
            for (int i = 0; i < 120; i++)
            {
                var p = new Vector3((b.R.Next() - 0.5f) * 30f, 4f + b.R.Next() * 6f, (b.R.Next() - 0.5f) * 30f);
                fish.Add(p); bd.Add(p, ZothPal.Scale(GD, 1.5f), 2f, i * 0.07f);
            }
            var school = Piece(z, "deep_school", Vector3.zero, null, bd, Color.white, 1.5f, 6f, 50f, null, 1.5f);
            var san = school.AddComponent<ZothPieceAnim>();
            san.anim = (tr, t) =>
            {
                float r = 18f;
                tr.localPosition = new Vector3(Mathf.Cos(t * 0.2f) * r, Mathf.Sin(t * 0.5f) * 1.2f, Mathf.Sin(t * 0.2f) * r);
                tr.localRotation = Quaternion.Euler(0f, t * 0.2f * Mathf.Rad2Deg + 90f, 0f);
            };

            // whale ribs (Leviathan's memory) drifting
            var wr = new LineBuf();
            for (int i = 0; i < 14; i++)
            {
                float x = -20f + i * 2.4f, r = 4f * Mathf.Sin(i / 13f * Mathf.PI) + 0.8f;
                var a = new List<float>();
                ZothGeo.Ring(a, x, 0f, 0f, r, 24, 1, 'x');
                wr.AddFlat(a, ZothPal.Scale(VIOLET, 1f));
            }
            var wgo = Piece(z, "deep_whale", new Vector3(0f, 14f, -24f), wr, null, Color.white, 1f, 6f, 70f, null, 1f);
            var wan = wgo.AddComponent<ZothPieceAnim>();
            wan.anim = (tr, t) => { tr.localPosition = new Vector3(Mathf.Sin(t * 0.1f) * 20f, tr.localPosition.y, tr.localPosition.z); };

            // three memory orbs (rotating)
            float[][] mem = new float[][] { new[] { -28f, 10f }, new[] { 24f, 18f }, new[] { 4f, -30f } };
            for (int i = 0; i < mem.Length; i++)
            {
                var cloud = new List<Vector3>();
                ZothGeo.SphereCloud(cloud, 0f, 2f, 0f, 1f, 140, b.R);
                var d = new DotBuf();
                foreach (var p in cloud) d.Add(p, ZothPal.Scale(BONE, 1.4f), 1.8f, b.R.Next());
                var go = Piece(z, "deep_orb" + i, new Vector3(mem[i][0], 0f, mem[i][1]), null, d, Color.white, 1.4f, 6f, 60f, BONE, 1.4f);
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * 20f, 0f); };
                b.col.Add(ZothCollider.Circle(mem[i][0], mem[i][1], 1.2f));
            }

            ZothGeo.Disc(b, 0f, 58f, -140f, 8f, 500, ZothPal.Scale(VIOLET, 0.8f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 1200, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(VIOLET, 1.1f));

            Mount(z, b, VIOLET, 5f, 52f, 0.3f);
            MountLine(z, b);
            return z;
        }

        // ===================== MODE-7 SKYLINE (21 skybeams + the source) =====================
        static ZothZone Skyline(Vector3 off)
        {
            var b = Brush(101);
            float yaw; var sp = SpawnPoint("skyline", out yaw);
            var z = Zone(b, "skyline", "mode-7 skyline", "21 skybeams · the source", off, 88f);
            z.bounds = new Vector4(-50f, -48f, 50f, 46f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Scale(ZothPal.DG, 0.7f); z.stars = 2f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, DDG = ZothPal.DDG, RED = ZothPal.RED, YELLOW = ZothPal.Hex("#ffd166");
            System.Func<float, float, float> flat = (x, zz) => 0f;
            z.h = flat;

            ZothGeo.Grid(b, -50f, 50f, -48f, 46f, 4f, flat, ZothPal.Scale(DDG, 1.6f), 1f);
            ZothGeo.GroundPlane(b, 200f, flat, 4f);
            ZothGeo.DotPlane(b, -50f, 50f, -48f, 46f, 4f, flat, ZothPal.Scale(DG, 1f), 1.4f, 0.02f);

            // 21 skybeams
            var bm = new LineBuf();
            for (int i = 0; i < 21; i++)
            {
                float a = i / 21f * Mathf.PI * 2f, r = 60f + b.R.Next() * 20f;
                float x = Mathf.Cos(a) * r, zz = Mathf.Sin(a) * r - 30f;
                for (float y = 0f; y < 120f; y += 3f) bm.Add(x, y, zz, x, y + 1.8f, zz, ZothPal.Scale(DG, 0.9f));
            }
            Piece(z, "skyline_beams", Vector3.zero, bm, null, Color.white, 0.9f, 60f, 260f, null, 1f);

            // three beacon towers
            float[][] bea = new float[][] { new[] { -30f, -10f }, new[] { 30f, -10f }, new[] { 0f, 20f } };
            for (int i = 0; i < bea.Length; i++)
            {
                Piece(z, "skyline_beacon" + i, Vector3.zero, TrussBuf(bea[i][0], bea[i][1], 12f, 1.2f, 0.4f, 6, 3, ZothPal.Scale(DG, 1.2f)),
                      null, Color.white, 1.2f, 6f, 90f, null, 1f);
                b.col.Add(ZothCollider.Circle(bea[i][0], bea[i][1], 1.4f));
            }

            // the source tower + blinking cursor
            Piece(z, "skyline_source", new Vector3(0f, 0f, -40f), TrussBuf(0f, 0f, 60f, 6f, 2f, 16, 4, ZothPal.Scale(DG, 1f)),
                  null, Color.white, 1f, 6f, 220f, null, 1f);
            b.col.Add(ZothCollider.Circle(0f, -40f, 6.5f));
            var cur = new DotBuf();
            for (int i = 0; i < 300; i++)
            {
                float u = b.R.Next(), v = b.R.Next();
                Vector3 p = u < 0.25f ? new Vector3(-6f + u * 16f, 62f + v * 6f, -40f) : new Vector3(1f + u * 7f, 61f, -40f);
                cur.Add(p, ZothPal.Scale(RED, 1.8f), 2.6f, b.R.Next());
            }
            var cgo = Piece(z, "skyline_cursor", Vector3.zero, null, cur, Color.white, 1.8f, 60f, 280f, RED, 1.8f);
            var can = cgo.AddComponent<ZothPieceAnim>();
            can.anim = (tr, t) => { float s = (Mathf.FloorToInt(t * 1.6f) % 2 == 0) ? 1f : 0f; tr.localScale = new Vector3(s, s, s); };

            // city blocks
            Color edge = ZothPal.Scale(GD, 0.6f), band = ZothPal.Scale(DG, 0.8f), win = ZothPal.Scale(GD, 1.1f);
            for (int i = 0; i < 40; i++)
            {
                float a = b.R.Next() * Mathf.PI * 2f, r = 70f + b.R.Next() * 50f;
                float x = Mathf.Cos(a) * r, zz = Mathf.Sin(a) * r;
                float w = 4f + b.R.Next() * 5f, dd = 4f + b.R.Next() * 5f, hh = 10f + b.R.Next() * 40f;
                ZothGeo.Building(b, x, zz, w, dd, hh, b.R, edge, band, win);
            }

            ZothGeo.Disc(b, 30f, 62f, -150f, 10f, 600, ZothPal.Scale(YELLOW, 0.85f), 1.5f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 2600, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(YELLOW, 1.1f));

            Mount(z, b, YELLOW, 6f, 70f, 0.4f);
            MountLine(z, b);
            return z;
        }

        // ===================== SUB-LATTICE ABYSS =====================
        static ZothZone Abyss(Vector3 off)
        {
            var b = Brush(111);
            float yaw; var sp = SpawnPoint("abyss", out yaw);
            var z = Zone(b, "abyss", "sub-lattice abyss", "menger trench · depth 4096m", off, 70f);
            z.bounds = new Vector4(-46f, -46f, 46f, 46f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Hex("#312e81"); z.stars = 1.4f;

            Color GD = ZothPal.GD, VIOLET = ZothPal.Hex("#a78bfa"), CYAN = ZothPal.Hex("#22d3ee"), DG = ZothPal.DG;

            System.Func<float, float, float> h = (x, zz) => 0.35f * Mathf.Sin(x * 0.09f) * Mathf.Sin(zz * 0.09f);
            z.h = h;

            ZothGeo.Grid(b, -46f, 46f, -46f, 46f, 2.5f, h, ZothPal.Hex("#161224"), 2f);
            ZothGeo.GroundPlane(b, 184f, h, 2.5f);
            ZothGeo.DotPlane(b, -46f, 46f, -46f, 46f, 2.5f, h, ZothPal.Scale(ZothPal.Hex("#6d28d9"), 1.1f), 1.4f, 0.02f);

            // monolith: nested rotating rings (replaces the Blender monolith)
            var mono = new LineBuf();
            {
                var a = new List<float>();
                for (float r = 2f; r <= 6f; r += 2f) ZothGeo.Ring(a, 0f, 0f, 0f, r, 40, 2, 'y');
                ZothGeo.Ring(a, 0f, 0f, 0f, 4f, 32, 1, 'z');
                ZothGeo.Ring(a, 0f, 0f, 0f, 4f, 32, 1, 'x');
                mono.AddFlat(a, ZothPal.Scale(VIOLET, 1.4f));
            }
            var mgo = Piece(z, "abyss_monolith", new Vector3(0f, 8f, 0f), mono, null, Color.white, 1.4f, 8f, 120f, null, 1f);
            var man = mgo.AddComponent<ZothPieceAnim>();
            man.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * 25f, Mathf.Sin(t * 0.5f) * 12f); };
            b.col.Add(ZothCollider.Circle(0f, 0f, 2.8f));

            // three zero-knowledge seals (spinning wire octahedra)
            float[][] seals = new float[][] { new[] { -24f, -20f }, new[] { 24f, -20f }, new[] { 0f, 24f } };
            for (int i = 0; i < seals.Length; i++)
            {
                float x = seals[i][0], zz = seals[i][1];
                var l = new LineBuf();
                WireOcta(l, 1.2f, 0f, 2.2f, 0f, ZothPal.Scale(GD, 1.4f));
                var a = new List<float>();
                ZothGeo.Ring(a, 0f, 0.1f, 0f, 2.2f, 32, 2, 'y');
                l.AddFlat(a, ZothPal.Scale(GD, 1.4f));
                var go = Piece(z, "abyss_seal" + i, new Vector3(x, 0f, zz), l, null, Color.white, 1.4f, 6f, 70f, null, 1f);
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * 30f, 0f); };
                b.col.Add(ZothCollider.Circle(x, zz, 1.3f));
            }

            // dust field
            var sp2 = new DotBuf();
            for (int i = 0; i < 260; i++)
                sp2.Add((b.R.Next() - 0.5f) * 84f, b.R.Next() * 18f, (b.R.Next() - 0.5f) * 84f, ZothPal.Scale(CYAN, 1.4f), 1.8f, b.R.Next());
            Piece(z, "abyss_dust", Vector3.zero, null, sp2, Color.white, 1.4f, 6f, 60f, CYAN, 1.4f);

            ZothGeo.Disc(b, 0f, 56f, -140f, 9f, 500, ZothPal.Scale(VIOLET, 0.7f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 2200, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(VIOLET, 1.1f));

            Mount(z, b, VIOLET, 6f, 54f, 0.3f);
            MountLine(z, b);
            return z;
        }

        // ===================== ZERO-KNOWLEDGE CITADEL =====================
        static ZothZone Citadel(Vector3 off)
        {
            var b = Brush(121);
            float yaw; var sp = SpawnPoint("citadel", out yaw);
            var z = Zone(b, "citadel", "zero-knowledge citadel", "pantheon sanctum · archon-0", off, 84f);
            z.bounds = new Vector4(-44f, -44f, 44f, 44f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Scale(ZothPal.DG, 0.7f); z.stars = 2.2f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, DDG = ZothPal.DDG, RED = ZothPal.RED, PALE = ZothPal.Hex("#f5c451");
            System.Func<float, float, float> flat = (x, zz) => 0f;
            z.h = flat;

            ZothGeo.Grid(b, -44f, 44f, -44f, 44f, 2.5f, flat, ZothPal.Scale(DDG, 1.6f), 2f);
            ZothGeo.GroundPlane(b, 176f, flat, 2.5f);
            ZothGeo.DotPlane(b, -44f, 44f, -44f, 44f, 2.5f, flat, ZothPal.Scale(GD, 1f), 1.4f, 0.02f);

            // pantheon throne (stepped dais + ring, replaces the Blender throne)
            var thr = new LineBuf();
            {
                var a = new List<float>();
                ZothGeo.BoxEdges(thr, 0f, 0f, 0f, 6f, 1f, 6f, ZothPal.Scale(GD, 1.35f));
                ZothGeo.BoxEdges(thr, 0f, 1f, 0f, 4f, 4f, 4f, ZothPal.Scale(GD, 1.35f));
                ZothGeo.Ring(a, 0f, 6f, 0f, 3.2f, 40, 2, 'y');
                thr.AddFlat(a, ZothPal.Scale(GD, 1.2f));
            }
            var tgo = Piece(z, "citadel_throne", new Vector3(0f, 0f, -22f), thr, null, Color.white, 1.35f, 6f, 140f, null, 1f);
            var tan = tgo.AddComponent<ZothPieceAnim>();
            tan.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, -t * 8f, 0f); };
            b.col.Add(ZothCollider.Circle(0f, -22f, 4.2f));

            // archon seraph (red halo rings, spinning + bobbing)
            var arc = new LineBuf();
            {
                var a = new List<float>();
                for (float r = 2f; r <= 6f; r += 2f) ZothGeo.Ring(a, 0f, 0f, 0f, r, 36, 1, 'z');
                ZothGeo.Ring(a, 0f, 0f, 0f, 4f, 36, 2, 'y');
                arc.AddFlat(a, ZothPal.Scale(RED, 1.45f));
            }
            var ago = Piece(z, "citadel_seraph", new Vector3(0f, 9f, -16f), arc, null, Color.white, 1.45f, 6f, 140f, null, 1f);
            var aan = ago.AddComponent<ZothPieceAnim>();
            aan.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * 26f, 0f); tr.localPosition = new Vector3(0f, 9f + Mathf.Sin(t * 1.8f) * 0.5f, -16f); };

            // colonnade
            var coln = new LineBuf();
            for (int i = -3; i <= 3; i++)
            {
                if (i == 0) continue;
                float zz = i * 10f;
                ZothGeo.Truss(new List<float>(), 0f, 0f, 0f, 0f, 0f, 1, 1); // no-op guard (keeps the idiom explicit)
                var ta = new List<float>(); ZothGeo.Truss(ta, -18f, zz, 14f, 1.1f, 0.5f, 6, 4); coln.AddFlat(ta, ZothPal.Scale(DG, 1.15f));
                var tb = new List<float>(); ZothGeo.Truss(tb, 18f, zz, 14f, 1.1f, 0.5f, 6, 4); coln.AddFlat(tb, ZothPal.Scale(DG, 1.15f));
                b.col.Add(ZothCollider.Circle(-18f, zz, 1.3f));
                b.col.Add(ZothCollider.Circle(18f, zz, 1.3f));
            }
            Piece(z, "citadel_colonnade", Vector3.zero, coln, null, Color.white, 1.15f, 6f, 90f, null, 1f);

            ZothGeo.Disc(b, 0f, 60f, -150f, 9f, 600, ZothPal.Scale(PALE, 0.85f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 2400, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(PALE, 1.1f));

            Mount(z, b, PALE, 6f, 68f, 0.3f);
            MountLine(z, b);
            return z;
        }

        // ===================== THE NULL CORE (memory singularity) =====================
        static ZothZone NullCore(Vector3 off)
        {
            var b = Brush(131);
            float yaw; var sp = SpawnPoint("nullcore", out yaw);
            var z = Zone(b, "nullcore", "the null core", "memory singularity · 06:13", off, 78f);
            z.bounds = new Vector4(-44f, -44f, 44f, 44f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Hex("#06b6d4"); z.stars = 2.5f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, CYAN = ZothPal.Hex("#22d3ee"), ROSE = ZothPal.Hex("#f43f5e");

            System.Func<float, float, float> h = (x, zz) => -0.25f * Mathf.Cos(Mathf.Sqrt(x * x + zz * zz) * 0.12f);
            z.h = h;

            ZothGeo.Grid(b, -44f, 44f, -44f, 44f, 2.5f, h, ZothPal.Hex("#0d242a"), 2f);
            ZothGeo.GroundPlane(b, 176f, h, 2.5f);
            ZothGeo.DotPlane(b, -44f, 44f, -44f, 44f, 2.5f, h, ZothPal.Scale(CYAN, 1f), 1.4f, 0.02f);

            // singularity: two nested spinning ring sets
            var sing = new LineBuf();
            {
                var a = new List<float>();
                for (int k = 0; k < 3; k++) ZothGeo.Ring(a, 0f, 0f, 0f, 2f + k * 1.5f, 40, 1, k % 2 == 0 ? 'y' : 'z');
                sing.AddFlat(a, ZothPal.Scale(CYAN, 1.5f));
            }
            var sgo = Piece(z, "nullcore_sing", new Vector3(0f, 3f, -8f), sing, null, Color.white, 1.5f, 8f, 140f, null, 1f);
            var san = sgo.AddComponent<ZothPieceAnim>();
            san.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(Mathf.Cos(t * 0.3f) * 20f, t * 22f, Mathf.Sin(t * 0.4f) * 12f); };
            b.col.Add(ZothCollider.Circle(0f, -8f, 4.5f));

            var outer = new LineBuf();
            {
                var a = new List<float>();
                for (int k = 0; k < 3; k++) ZothGeo.Ring(a, 0f, 0f, 0f, 5f + k * 1.5f, 40, 1, k % 2 == 1 ? 'y' : 'x');
                outer.AddFlat(a, ZothPal.Scale(GD, 1.25f));
            }
            var ogo = Piece(z, "nullcore_outer", new Vector3(0f, 3f, -8f), outer, null, Color.white, 1.25f, 8f, 140f, null, 1f);
            var oan = ogo.AddComponent<ZothPieceAnim>();
            oan.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, -t * 13f, Mathf.Cos(t * 0.3f) * 14f); };

            // three pylons
            float[][] pyl = new float[][] { new[] { -22f, -8f }, new[] { 22f, -8f }, new[] { 0f, 18f } };
            for (int i = 0; i < pyl.Length; i++)
            {
                var l = new LineBuf();
                WireOcta(l, 1.5f, 0f, 2.6f, 0f, ZothPal.Scale(GD, 1.5f));
                var a = new List<float>(); ZothGeo.Ring(a, 0f, 0.15f, 0f, 2.8f, 32, 2, 'y'); l.AddFlat(a, ZothPal.Scale(GD, 1.5f));
                var go = Piece(z, "nullcore_pylon" + i, new Vector3(pyl[i][0], 0f, pyl[i][1]), l, null, Color.white, 1.5f, 6f, 80f, null, 1f);
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, -t * 32f, 0f); };
                b.col.Add(ZothCollider.Circle(pyl[i][0], pyl[i][1], 1.5f));
            }

            var st = new DotBuf();
            for (int i = 0; i < 320; i++)
                st.Add((b.R.Next() - 0.5f) * 84f, b.R.Next() * 24f, (b.R.Next() - 0.5f) * 84f, ZothPal.Scale(ROSE, 1.5f), 1.9f, b.R.Next());
            Piece(z, "nullcore_star", Vector3.zero, null, st, Color.white, 1.5f, 6f, 70f, ROSE, 1.5f);

            ZothGeo.Disc(b, 0f, 60f, -145f, 9f, 600, ZothPal.Scale(CYAN, 0.85f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 2600, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(CYAN, 1.1f));

            Mount(z, b, CYAN, 6f, 64f, 0.3f);
            MountLine(z, b);
            return z;
        }

        // ===================== THE QUANTUM LOOM (entangled spindle) =====================
        static ZothZone Loom(Vector3 off)
        {
            var b = Brush(161);
            float yaw; var sp = SpawnPoint("loom", out yaw);
            var z = Zone(b, "loom", "the quantum loom", "entangled spindle · 06:14", off, 80f);
            z.bounds = new Vector4(-44f, -44f, 44f, 44f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Hex("#a78bfa"); z.stars = 2.6f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, VIOLET = ZothPal.Hex("#a78bfa"), CYAN = ZothPal.Hex("#22d3ee");

            System.Func<float, float, float> h = (x, zz) => 0.18f * Mathf.Sin(x * 0.15f) * Mathf.Cos(zz * 0.15f);
            z.h = h;

            ZothGeo.Grid(b, -44f, 44f, -44f, 44f, 2.5f, h, ZothPal.Hex("#1f1235"), 2f);
            ZothGeo.GroundPlane(b, 176f, h, 2.5f);
            ZothGeo.DotPlane(b, -44f, 44f, -44f, 44f, 2.5f, h, ZothPal.Scale(VIOLET, 1.1f), 1.4f, 0.02f);

            // outer spindle + inner counter-rotating hub (replaces the Blender loom mesh)
            var spd = new LineBuf();
            {
                var a = new List<float>();
                ZothGeo.Truss(a, 0f, 0f, 12f, 3f, 0.4f, 8, 6);
                for (int k = 0; k < 6; k++) ZothGeo.Ring(a, 0f, k * 2f, 0f, 3f - k * 0.45f, 32, 2, 'y');
                spd.AddFlat(a, ZothPal.Scale(VIOLET, 1.5f));
            }
            var sgo = Piece(z, "loom_spindle", new Vector3(0f, 0f, -8f), spd, null, Color.white, 1.5f, 8f, 140f, null, 1f);
            var san = sgo.AddComponent<ZothPieceAnim>();
            san.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * 24f, 0f); };
            b.col.Add(ZothCollider.Circle(0f, -8f, 4.8f));

            var inner = new LineBuf();
            {
                var a = new List<float>();
                WireOcta(a, 2.2f, 0f, 0f, 0f);
                ZothGeo.Ring(a, 0f, 0f, 0f, 2.6f, 32, 1, 'y');
                inner.AddFlat(a, ZothPal.Scale(GD, 1.3f));
            }
            var igo = Piece(z, "loom_inner", new Vector3(0f, 2.2f, -8f), inner, null, Color.white, 1.3f, 8f, 140f, null, 1f);
            var ian = igo.AddComponent<ZothPieceAnim>();
            ian.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, -t * 39f, 0f); tr.localPosition = new Vector3(0f, 2.2f + Mathf.Sin(t * 1.6f) * 0.45f, -8f); };

            float[][] pyl = new float[][] { new[] { -20f, -8f }, new[] { 20f, -8f }, new[] { 0f, 16f } };
            for (int i = 0; i < pyl.Length; i++)
            {
                var l = new LineBuf();
                WireOcta(l, 1.6f, 0f, 2.8f, 0f, ZothPal.Scale(CYAN, 1.4f));
                var a = new List<float>(); ZothGeo.Ring(a, 0f, 0.15f, 0f, 3f, 32, 2, 'y'); l.AddFlat(a, ZothPal.Scale(CYAN, 1.4f));
                var go = Piece(z, "loom_pylon" + i, new Vector3(pyl[i][0], 0f, pyl[i][1]), l, null, Color.white, 1.4f, 6f, 85f, null, 1f);
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * 29f, 0f); };
                b.col.Add(ZothCollider.Circle(pyl[i][0], pyl[i][1], 1.6f));
            }

            var st = new DotBuf();
            for (int i = 0; i < 300; i++)
                st.Add((b.R.Next() - 0.5f) * 84f, b.R.Next() * 24f, (b.R.Next() - 0.5f) * 84f, ZothPal.Scale(VIOLET, 1.45f), 1.8f, b.R.Next());
            Piece(z, "loom_dust", Vector3.zero, null, st, Color.white, 1.45f, 6f, 75f, VIOLET, 1.45f);

            ZothGeo.Disc(b, 0f, 60f, -145f, 9f, 600, ZothPal.Scale(VIOLET, 0.85f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 2600, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(VIOLET, 1.1f));

            Mount(z, b, VIOLET, 6f, 68f, 0.3f);
            MountLine(z, b);
            return z;
        }

        // ===================== THE CHRONO-VAULT (celestial orrery) =====================
        static ZothZone Vault(Vector3 off)
        {
            var b = Brush(171);
            float yaw; var sp = SpawnPoint("vault", out yaw);
            var z = Zone(b, "vault", "the chrono-vault", "celestial orrery · 06:15", off, 86f);
            z.bounds = new Vector4(-44f, -44f, 44f, 44f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Scale(ZothPal.GD, 1f); z.stars = 2.8f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, EMERALD = ZothPal.Hex("#4ade80");

            System.Func<float, float, float> h = (x, zz) => 0.15f * Mathf.Cos(Mathf.Sqrt(x * x + zz * zz) * 0.14f);
            z.h = h;

            ZothGeo.Grid(b, -44f, 44f, -44f, 44f, 2.5f, h, ZothPal.Hex("#261c08"), 2f);
            ZothGeo.GroundPlane(b, 176f, h, 2.5f);
            ZothGeo.DotPlane(b, -44f, 44f, -44f, 44f, 2.5f, h, ZothPal.Scale(GD, 1f), 1.4f, 0.02f);

            // orrery: three orthogonal orbit rings + sun
            var orr = new LineBuf();
            {
                var a = new List<float>();
                ZothGeo.Ring(a, 0f, 0f, 0f, 3f, 40, 1, 'y');
                ZothGeo.Ring(a, 0f, 0f, 0f, 4.5f, 40, 1, 'x');
                ZothGeo.Ring(a, 0f, 0f, 0f, 6f, 40, 1, 'z');
                orr.AddFlat(a, ZothPal.Scale(GD, 1.55f));
            }
            var ogo = Piece(z, "vault_orrery", new Vector3(0f, 4f, -8f), orr, null, Color.white, 1.55f, 8f, 140f, null, 1f);
            var oan = ogo.AddComponent<ZothPieceAnim>();
            oan.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.5f) * 10f, t * 20f, Mathf.Cos(t * 0.4f) * 8f); };
            b.col.Add(ZothCollider.Circle(0f, -8f, 5.2f));

            // inner emerald wheel
            var inner = new LineBuf();
            {
                var a = new List<float>();
                for (int k = 0; k < 8; k++)
                {
                    float ang = k / 8f * Mathf.PI * 2f;
                    a.Add(0f); a.Add(0f); a.Add(0f);
                    a.Add(Mathf.Cos(ang) * 2.2f); a.Add(0f); a.Add(Mathf.Sin(ang) * 2.2f);
                }
                ZothGeo.Ring(a, 0f, 0f, 0f, 2.2f, 32, 2, 'y');
                inner.AddFlat(a, ZothPal.Scale(EMERALD, 1.35f));
            }
            var igo = Piece(z, "vault_inner", new Vector3(0f, 6.1f, -8f), inner, null, Color.white, 1.35f, 8f, 140f, null, 1f);
            var ian = igo.AddComponent<ZothPieceAnim>();
            ian.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, -t * 33f, Mathf.Sin(t * 0.8f) * 13f); };

            float[][] pyl = new float[][] { new[] { -20f, -8f }, new[] { 20f, -8f }, new[] { 0f, 16f } };
            for (int i = 0; i < pyl.Length; i++)
            {
                var l = new LineBuf();
                WireOcta(l, 1.6f, 0f, 2.8f, 0f, ZothPal.Scale(EMERALD, 1.45f));
                var a = new List<float>(); ZothGeo.Ring(a, 0f, 0.15f, 0f, 3f, 32, 2, 'y'); l.AddFlat(a, ZothPal.Scale(EMERALD, 1.45f));
                var go = Piece(z, "vault_pylon" + i, new Vector3(pyl[i][0], 0f, pyl[i][1]), l, null, Color.white, 1.45f, 6f, 85f, null, 1f);
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, -t * 28f, 0f); };
                b.col.Add(ZothCollider.Circle(pyl[i][0], pyl[i][1], 1.6f));
            }

            var st = new DotBuf();
            for (int i = 0; i < 320; i++)
                st.Add((b.R.Next() - 0.5f) * 84f, b.R.Next() * 24f, (b.R.Next() - 0.5f) * 84f, ZothPal.Scale(GD, 1.5f), 1.9f, b.R.Next());
            Piece(z, "vault_star", Vector3.zero, null, st, Color.white, 1.5f, 6f, 75f, GD, 1.5f);

            ZothGeo.Disc(b, 0f, 60f, -145f, 9f, 600, ZothPal.Scale(GD, 0.9f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 2800, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(GD, 1.1f));

            Mount(z, b, GD, 6f, 70f, 0.3f);
            MountLine(z, b);
            return z;
        }

        // ===================== THE ASTRAL RELAY (stellar astrolabe) =====================
        static ZothZone Astral(Vector3 off)
        {
            var b = Brush(181);
            float yaw; var sp = SpawnPoint("astral", out yaw);
            var z = Zone(b, "astral", "the astral relay", "stellar astrolabe · 06:16", off, 92f);
            z.bounds = new Vector4(-44f, -44f, 44f, 44f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Hex("#22d3ee"); z.stars = 3.2f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, SKY = ZothPal.Hex("#7dd3fc"), CYAN = ZothPal.Hex("#22d3ee");

            System.Func<float, float, float> h = (x, zz) => 0.18f * Mathf.Sin(x * 0.12f) * Mathf.Sin(zz * 0.12f);
            z.h = h;

            ZothGeo.Grid(b, -44f, 44f, -44f, 44f, 2.5f, h, ZothPal.Hex("#0e222e"), 2f);
            ZothGeo.GroundPlane(b, 176f, h, 2.5f);
            ZothGeo.DotPlane(b, -44f, 44f, -44f, 44f, 2.5f, h, ZothPal.Scale(CYAN, 1f), 1.4f, 0.02f);

            // astrolabe: nested ring hierarchy
            var astro = new LineBuf();
            {
                var a = new List<float>();
                for (int k = 0; k < 5; k++) ZothGeo.Ring(a, 0f, 0f, 0f, 1.5f + k * 1.2f, 36, 2, k % 2 == 0 ? 'y' : 'x');
                astro.AddFlat(a, ZothPal.Scale(CYAN, 1.6f));
            }
            var ago = Piece(z, "astral_astrolabe", new Vector3(0f, 5f, -8f), astro, null, Color.white, 1.6f, 8f, 140f, null, 1f);
            var aan = ago.AddComponent<ZothPieceAnim>();
            aan.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.35f) * 14f, t * 22f, 0f); };
            b.col.Add(ZothCollider.Circle(0f, -8f, 5.4f));

            var inner = new LineBuf();
            {
                var a = new List<float>();
                WireOcta(a, 2.5f, 0f, 0f, 0f);
                ZothGeo.Ring(a, 0f, 0f, 0f, 2.8f, 32, 1, 'y');
                inner.AddFlat(a, ZothPal.Scale(GD, 1.4f));
            }
            var igo = Piece(z, "astral_inner", new Vector3(0f, 7.3f, -8f), inner, null, Color.white, 1.4f, 8f, 140f, null, 1f);
            var ian = igo.AddComponent<ZothPieceAnim>();
            ian.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(Mathf.Sin(t * 0.7f) * 15f, -t * 36f, 0f); };

            float[][] pyl = new float[][] { new[] { -20f, -8f }, new[] { 20f, -8f }, new[] { 0f, 16f } };
            for (int i = 0; i < pyl.Length; i++)
            {
                var l = new LineBuf();
                WireOcta(l, 1.7f, 0f, 2.9f, 0f, ZothPal.Scale(GD, 1.5f));
                var a = new List<float>(); ZothGeo.Ring(a, 0f, 0.15f, 0f, 3.1f, 32, 2, 'y'); l.AddFlat(a, ZothPal.Scale(GD, 1.5f));
                var go = Piece(z, "astral_pylon" + i, new Vector3(pyl[i][0], 0f, pyl[i][1]), l, null, Color.white, 1.5f, 6f, 85f, null, 1f);
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * 31f, 0f); };
                b.col.Add(ZothCollider.Circle(pyl[i][0], pyl[i][1], 1.7f));
            }

            var st = new DotBuf();
            for (int i = 0; i < 360; i++)
                st.Add((b.R.Next() - 0.5f) * 86f, b.R.Next() * 26f, (b.R.Next() - 0.5f) * 86f, ZothPal.Scale(SKY, 1.55f), 2f, b.R.Next());
            Piece(z, "astral_star", Vector3.zero, null, st, Color.white, 1.55f, 6f, 80f, SKY, 1.55f);

            ZothGeo.Disc(b, 0f, 60f, -145f, 10f, 600, ZothPal.Scale(SKY, 0.9f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 3200, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(SKY, 1.1f));

            Mount(z, b, SKY, 6f, 72f, 0.3f);
            MountLine(z, b);
            return z;
        }

        // ===================== THE OMEGA FOUNDRY (reactor crucible) =====================
        static ZothZone Omega(Vector3 off)
        {
            var b = Brush(191);
            float yaw; var sp = SpawnPoint("omega", out yaw);
            var z = Zone(b, "omega", "the omega foundry", "reactor crucible · 06:17", off, 74f);
            z.bounds = new Vector4(-44f, -44f, 44f, 44f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Hex("#fb923c"); z.stars = 2.8f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, ORANGE = ZothPal.Hex("#fb923c"), ROSE = ZothPal.Hex("#f43f5e");

            System.Func<float, float, float> h = (x, zz) => 0.22f * Mathf.Sin(x * 0.14f) * Mathf.Cos(zz * 0.14f);
            z.h = h;

            ZothGeo.Grid(b, -44f, 44f, -44f, 44f, 2.5f, h, ZothPal.Hex("#2e140c"), 2f);
            ZothGeo.GroundPlane(b, 176f, h, 2.5f);
            ZothGeo.DotPlane(b, -44f, 44f, -44f, 44f, 2.5f, h, ZothPal.Scale(ORANGE, 1f), 1.4f, 0.02f);

            // crucible core: nested spinning rings
            var core = new LineBuf();
            {
                var a = new List<float>();
                for (int k = 0; k < 4; k++) ZothGeo.Ring(a, 0f, 0f, 0f, 2f + k * 1.3f, 40, k % 2 == 0 ? 1 : 2, k % 2 == 0 ? 'y' : 'z');
                core.AddFlat(a, ZothPal.Scale(ORANGE, 1.65f));
            }
            var cgo = Piece(z, "omega_core", new Vector3(0f, 4f, -8f), core, null, Color.white, 1.65f, 8f, 140f, null, 1f);
            var can = cgo.AddComponent<ZothPieceAnim>();
            can.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * 25f, Mathf.Sin(t * 0.4f) * 14f); };
            b.col.Add(ZothCollider.Circle(0f, -8f, 5.6f));

            var inner = new LineBuf();
            {
                var a = new List<float>();
                WireOcta(a, 2.6f, 0f, 0f, 0f);
                inner.AddFlat(a, ZothPal.Scale(GD, 1.45f));
            }
            var igo = Piece(z, "omega_inner", new Vector3(0f, 6.4f, -8f), inner, null, Color.white, 1.45f, 8f, 140f, null, 1f);
            var ian = igo.AddComponent<ZothPieceAnim>();
            ian.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, -t * 41f, 0f); tr.localPosition = new Vector3(0f, 6.4f + Mathf.Sin(t * 1.9f) * 0.4f, -8f); };

            float[][] pyl = new float[][] { new[] { -20f, -8f }, new[] { 20f, -8f }, new[] { 0f, 16f } };
            for (int i = 0; i < pyl.Length; i++)
            {
                var l = new LineBuf();
                WireOcta(l, 1.8f, 0f, 3f, 0f, ZothPal.Scale(ROSE, 1.5f));
                var a = new List<float>(); ZothGeo.Ring(a, 0f, 0.15f, 0f, 3.2f, 32, 2, 'y'); l.AddFlat(a, ZothPal.Scale(ROSE, 1.5f));
                var go = Piece(z, "omega_pylon" + i, new Vector3(pyl[i][0], 0f, pyl[i][1]), l, null, Color.white, 1.5f, 6f, 85f, null, 1f);
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, -t * 34f, 0f); };
                b.col.Add(ZothCollider.Circle(pyl[i][0], pyl[i][1], 1.8f));
            }

            var st = new DotBuf();
            for (int i = 0; i < 360; i++)
                st.Add((b.R.Next() - 0.5f) * 86f, b.R.Next() * 26f, (b.R.Next() - 0.5f) * 86f, ZothPal.Scale(ORANGE, 1.55f), 2f, b.R.Next());
            Piece(z, "omega_spark", Vector3.zero, null, st, Color.white, 1.55f, 6f, 80f, ORANGE, 1.55f);

            ZothGeo.Disc(b, 0f, 58f, -145f, 9f, 600, ZothPal.Scale(ORANGE, 0.9f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 2800, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(ORANGE, 1.1f));

            Mount(z, b, ORANGE, 6f, 70f, 0.3f);
            MountLine(z, b);
            return z;
        }

        // ===================== THE DAWN HORIZON (solar archway · 06:18) =====================
        static ZothZone Horizon(Vector3 off)
        {
            var b = Brush(201);
            float yaw; var sp = SpawnPoint("horizon", out yaw);
            var z = Zone(b, "horizon", "the dawn horizon", "solar archway · 06:18", off, 68f);
            z.bounds = new Vector4(-44f, -44f, 44f, 44f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Hex("#fde047"); z.stars = 3.5f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, YELLOW = ZothPal.Hex("#fde047"), EMERALD = ZothPal.Hex("#4ade80"), CYAN = ZothPal.Hex("#22d3ee");

            System.Func<float, float, float> h = (x, zz) => 0.18f * Mathf.Cos(x * 0.12f) * Mathf.Cos(zz * 0.12f);
            z.h = h;

            ZothGeo.Grid(b, -44f, 44f, -44f, 44f, 2.5f, h, ZothPal.Hex("#30230a"), 2f);
            ZothGeo.GroundPlane(b, 176f, h, 2.5f);
            ZothGeo.DotPlane(b, -44f, 44f, -44f, 44f, 2.5f, h, ZothPal.Scale(YELLOW, 0.9f), 1.4f, 0.02f);

            // solar archway: a big half-torus gate with a cyan inner arch
            var gate = new LineBuf();
            {
                var a = new List<float>();
                for (int i = 0; i < 24; i++)
                {
                    float t0 = i / 24f * Mathf.PI, t1 = (i + 1) / 24f * Mathf.PI;
                    a.Add(Mathf.Cos(t0) * 9f); a.Add(Mathf.Sin(t0) * 9f); a.Add(0f);
                    a.Add(Mathf.Cos(t1) * 9f); a.Add(Mathf.Sin(t1) * 9f); a.Add(0f);
                    a.Add(Mathf.Cos(t0) * 9f); a.Add(Mathf.Sin(t0) * 9f); a.Add(-1f);
                    a.Add(Mathf.Cos(t1) * 9f); a.Add(Mathf.Sin(t1) * 9f); a.Add(-1f);
                }
                a.Add(-9f); a.Add(0f); a.Add(0f); a.Add(-9f); a.Add(0f); a.Add(-1f);
                a.Add(9f); a.Add(0f); a.Add(0f); a.Add(9f); a.Add(0f); a.Add(-1f);
                gate.AddFlat(a, ZothPal.Scale(YELLOW, 1.75f));
            }
            var ggo = Piece(z, "horizon_gate", new Vector3(0f, 0f, -8f), gate, null, Color.white, 1.75f, 8f, 150f, null, 1f);
            var gan = ggo.AddComponent<ZothPieceAnim>();
            gan.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * 20f, 0f); };
            b.col.Add(ZothCollider.Circle(0f, -8f, 5.8f));

            var inner = new LineBuf();
            {
                var a = new List<float>();
                for (int i = 0; i < 20; i++)
                {
                    float t0 = i / 20f * Mathf.PI, t1 = (i + 1) / 20f * Mathf.PI;
                    a.Add(Mathf.Cos(t0) * 5.6f); a.Add(Mathf.Sin(t0) * 5.6f); a.Add(0f);
                    a.Add(Mathf.Cos(t1) * 5.6f); a.Add(Mathf.Sin(t1) * 5.6f); a.Add(0f);
                }
                inner.AddFlat(a, ZothPal.Scale(CYAN, 1.45f));
            }
            var igo = Piece(z, "horizon_inner", new Vector3(0f, 2.5f, -8f), inner, null, Color.white, 1.45f, 8f, 150f, null, 1f);
            var ian = igo.AddComponent<ZothPieceAnim>();
            ian.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, -t * 38f, 0f); tr.localPosition = new Vector3(0f, 2.5f + Mathf.Sin(t * 1.8f) * 0.42f, -8f); };

            float[][] pyl = new float[][] { new[] { -20f, -8f }, new[] { 20f, -8f }, new[] { 0f, 16f } };
            for (int i = 0; i < pyl.Length; i++)
            {
                var l = new LineBuf();
                WireOcta(l, 1.8f, 0f, 3f, 0f, ZothPal.Scale(EMERALD, 1.55f));
                var a = new List<float>(); ZothGeo.Ring(a, 0f, 0.15f, 0f, 3.2f, 32, 2, 'y'); l.AddFlat(a, ZothPal.Scale(EMERALD, 1.55f));
                var go = Piece(z, "horizon_pylon" + i, new Vector3(pyl[i][0], 0f, pyl[i][1]), l, null, Color.white, 1.55f, 6f, 85f, null, 1f);
                var an = go.AddComponent<ZothPieceAnim>();
                an.anim = (tr, t) => { tr.localRotation = Quaternion.Euler(0f, t * 33f, 0f); };
                b.col.Add(ZothCollider.Circle(pyl[i][0], pyl[i][1], 1.8f));
            }

            var st = new DotBuf();
            for (int i = 0; i < 400; i++)
                st.Add((b.R.Next() - 0.5f) * 88f, b.R.Next() * 28f, (b.R.Next() - 0.5f) * 88f, ZothPal.Scale(YELLOW, 1.6f), 2.1f, b.R.Next());
            Piece(z, "horizon_dust", Vector3.zero, null, st, Color.white, 1.6f, 6f, 84f, YELLOW, 1.6f);

            ZothGeo.Disc(b, 0f, 40f, -180f, 16f, 900, ZothPal.Scale(YELLOW, 1.2f), 1.9f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 1600, 260f, GD);

            HubGate(z, b, sp, yaw, ZothPal.Scale(YELLOW, 1.1f));

            Mount(z, b, YELLOW, 6f, 74f, 0.3f);
            MountLine(z, b);
            return z;
        }

        // ===================== SECRET: THE ROOFTOP AT 06:12 =====================
        static ZothZone Rooftop(Vector3 off)
        {
            var b = Brush(612);
            float yaw; var sp = SpawnPoint("rooftop", out yaw);
            var z = Zone(b, "rooftop", "the rooftop", "06:12", off, 52f);
            z.bounds = new Vector4(-13f, -9f, 13f, 9f);
            z.spawn = sp; z.spawnYaw = yaw;
            z.rainCol = ZothPal.Scale(ZothPal.DDG, 1f); z.stars = 0.5f;

            Color GD = ZothPal.GD, DG = ZothPal.DG, DDG = ZothPal.DDG;
            System.Func<float, float, float> flat = (x, zz) => 0f;
            z.h = flat;

            ZothGeo.Grid(b, -14f, 14f, -10f, 10f, 2f, flat, ZothPal.Scale(DDG, 1.6f), 2f);
            ZothGeo.GroundPlane(b, 60f, flat, 4f);
            ZothGeo.DotPlane(b, -14f, 14f, -10f, 10f, 2f, flat, ZothPal.Scale(DG, 1.2f), 1.4f, 0.02f);

            // parapet
            var ed = new LineBuf();
            ZothGeo.BoxEdges(ed, 0f, -0.6f, 0f, 28f, 0.6f, 20f, ZothPal.Scale(GD, 1f));
            Piece(z, "rooftop_parapet", Vector3.zero, ed, null, Color.white, 1f, 6f, 50f, null, 1f);

            // distant skyline
            Color edge = ZothPal.Scale(DG, 0.6f), band = ZothPal.Scale(DDG, 0.8f), win = ZothPal.Scale(GD, 0.9f);
            for (int i = 0; i < 70; i++)
            {
                float x = (b.R.Next() - 0.5f) * 260f, zz = -40f - b.R.Next() * 120f;
                float w = 5f + b.R.Next() * 8f, dd = 5f + b.R.Next() * 8f, hh = -20f + b.R.Next() * 45f;
                ZothGeo.Building(b, x, zz, w, dd, hh, b.R, edge, band, win);
            }

            // laptop (the first night)
            var lap = new LineBuf();
            ZothGeo.BoxEdges(lap, 0f, 0f, -4f, 1f, 0.05f, 0.7f, ZothPal.Scale(GD, 1.8f));
            lap.Add(-0.5f, 0.05f, -4.35f, -0.5f, 0.7f, -4.55f, ZothPal.Scale(GD, 1.8f));
            lap.Add(0.5f, 0.05f, -4.35f, 0.5f, 0.7f, -4.55f, ZothPal.Scale(GD, 1.8f));
            lap.Add(-0.5f, 0.7f, -4.55f, 0.5f, 0.7f, -4.55f, ZothPal.Scale(GD, 1.8f));
            Piece(z, "rooftop_laptop", Vector3.zero, lap, null, Color.white, 1.8f, 6f, 40f, null, 1f);
            b.col.Add(ZothCollider.Circle(0f, -4f, 0.6f));

            // the sun: a braille disc rising over the skyline
            var sun = new DotBuf();
            for (int i = 0; i < 1500; i++)
            {
                float a = b.R.Next() * Mathf.PI * 2f, r = Mathf.Sqrt(b.R.Next()) * 16f;
                sun.Add(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f, ZothPal.Scale(GD, 1.2f), 1.8f, b.R.Next());
            }
            var rays = new LineBuf();
            for (int i = 0; i < 24; i++)
            {
                float a = i / 24f * Mathf.PI;
                for (float r = 20f; r < 80f; r += 3f)
                    rays.Add(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * (r + 1.4f), Mathf.Sin(a) * (r + 1.4f), 0f, ZothPal.Scale(DG, 0.7f));
            }
            var sgo = Piece(z, "rooftop_sun", new Vector3(0f, -10f, -200f), rays, sun,
                            Color.white, 0.7f, 200f, 520f, GD, 1.2f);
            var san = sgo.AddComponent<ZothPieceAnim>();
            san.anim = (tr, t) =>
            {
                float y = Mathf.Min(14f, -10f + t * 0.6f);
                tr.localPosition = new Vector3(0f, y, -200f);
                tr.localRotation = Quaternion.Euler(0f, 0f, t * 1.15f);
            };

            b.col.Add(ZothCollider.Circle(0f, 0f, 1f));
            b.col.Add(ZothCollider.Box(-12f, -8f, 12f, 8f));

            // sky: the last stars and a low dawn moon (per-world sky contract)
            ZothGeo.Disc(b, 0f, 60f, -140f, 8f, 500, ZothPal.Scale(DG, 0.7f), 1.4f, 0f, Vector2.zero);
            ZothGeo.StarField(b, 700, 260f, ZothPal.Scale(GD, 0.8f));

            HubGate(z, b, sp, yaw, ZothPal.Scale(GD, 1.1f));

            Mount(z, b, GD, 6f, 60f, 0.25f);
            MountLine(z, b);
            return z;
        }
    }

    // A dot cloud whose vertices are recomputed every frame by a delegate (curve packets,
    // wave-equation water, ember rain). Mirrors the vertex-update idiom of ZothFireflies.
    public class ZothPoints : MonoBehaviour
    {
        public Vector3[] basePos;
        public Mesh mesh;
        public System.Action<Vector3[], float> update;
        Vector3[] verts;

        public void Init()
        {
            verts = new Vector3[basePos.Length * 4];
            for (int i = 0; i < basePos.Length; i++)
                for (int k = 0; k < 4; k++) verts[i * 4 + k] = basePos[i];
            mesh.vertices = verts;
        }

        void Update()
        {
            if (update == null) return;
            update(verts, Time.time);
            mesh.vertices = verts;
        }
    }
}
