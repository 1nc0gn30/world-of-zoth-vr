using System.Collections.Generic;
using UnityEngine;

namespace Zoth
{
    // =====================================================================
    // ZothAgents — the original web build's NPC placements rebuilt as real
    // braille-lattice figures. 20 of the 21 `NPCS` rows from
    // src/data.js are assembled here; `ghostbyte` is owned by a separate
    // task and is intentionally absent.
    //
    // Every figure is authored from the same primitives the player body uses
    // (ZothBuf.LineBuf cages + DotBuf braille cells, the ZothPal palette) and
    // is placed at the exact zone-local x/z the web build uses.
    //
    // Colour budget (guards the known white-flood regression):
    //   * every colour is a palette entry scaled by <= 1.0, so no channel
    //     ever exceeds ZothPal.Accent x 1.0 and nothing is pure white;
    //   * line material intensity <= 0.85 (LineInt), dot <= 0.90 (DotInt);
    //   * nothing is authored within 0.3 m of a viewer's eye (these are
    //     world NPCs seen from metres away), and the arm/palm dots are
    //     authored in the dim (mid) palette tone regardless;
    //   * every DotBuf size stays in the body's family norm (6-10). No
    //     20/30-size dots are ever emitted.
    // =====================================================================

    public struct AgentDef
    {
        public string id;
        public string zone;
        public float x;
        public float z;
        public float face;
        public bool hasFace;
        public int pitch;
    }

    public static class ZothAgents
    {
        // ---- braille + intensity budget (mirrors ZothBody) ---------------
        const float BrPitch = 0.012f;    // metres between dot centres in a cell
        const float BrSize  = 8f;        // dot size units (family norm 6-10)
        const float LineInt = 0.80f;     // <= 0.85
        const float DotInt  = 0.85f;     // <= 0.90

        // neutral line vertex colours; the palette arrives through the material _Tint
        static readonly Color LitC  = new Color(0.90f, 0.90f, 0.90f, 1f);
        static readonly Color MidC  = new Color(0.48f, 0.48f, 0.48f, 1f);
        static readonly Color DeepC = new Color(0.17f, 0.17f, 0.17f, 1f);

        static readonly int[] BrMasks = { 0xFF, 0x77, 0x07, 0x13, 0xB7, 0x5F, 0x3F, 0x6B };

        // shape kinds
        const int K_HUMAN = 0, K_SENTINEL = 1, K_OBELISK = 2, K_QUAD = 3, K_WING = 4,
                  K_MINION = 5, K_CHRONO = 6, K_BEAST = 7, K_KRAKEN = 8, K_KITSUNE = 9,
                  K_SERPENT = 10, K_SCORPION = 11, K_COURIER = 12;

        static readonly HashSet<string> builtIds = new HashSet<string>();

        // =================================================================
        // Roster — data.js NPCS order, minus `ghostbyte` (20 entries)
        // =================================================================
        static AgentDef D(string id, string zone, float x, float z, int pitch)
        {
            AgentDef a = new AgentDef();
            a.id = id; a.zone = zone; a.x = x; a.z = z;
            a.face = 0f; a.hasFace = false; a.pitch = pitch;
            return a;
        }

        static AgentDef DF(string id, string zone, float x, float z, float face, int pitch)
        {
            AgentDef a = D(id, zone, x, z, pitch);
            a.face = face; a.hasFace = true;
            return a;
        }

        public static readonly AgentDef[] Roster = new AgentDef[]
        {
            DF("vigil",          "hub",      4f,   7f,  3.14159265f, 64),
            D ("nexus",          "hub",     -6f,   5f,              67),
            D ("athena",         "hub",      7f,  -6f,              71),
            D ("onyx",           "hub",     -7f,  -7f,              66),
            D ("pixel-neko",     "hub",     12f,   3.5f,            80),
            D ("mercury",        "hub",    -12f,  -3.5f,            77),
            D ("radical-minion", "hub",      3f, -10f,              81),
            D ("pixel-shiba",    "hub",     -3f,  11f,              78),
            D ("ignis",          "hub",     14f, -12f,              57),
            D ("aquila",         "hub",     36f,   5f,              75),
            D ("kitsune",        "forest", -22f, -14f,              76),
            D ("leviathan",      "forest",  15f, -11.5f,            52),
            D ("chronos",        "forest",   0f,  26f,              62),
            D ("lycan",          "forest",  30f,  14f,              58),
            D ("kai",            "forest", -38f,  36f,              74),
            D ("mercury",        "forest",  40f,   5f,              77),
            D ("draco",          "relay",  -34f,   3f,              56),
            D ("scorpius",       "relay",  -10f,   8f,              65),
            D ("kraken",         "relay",  -26f, -28f,              55),
            D ("mercury",        "relay",  -40f,  -5f,              77),
        };

        public static int Count { get { return Roster.Length; } }

        public static bool IsBuilt(string id) { return id != null && builtIds.Contains(id); }

        // =================================================================
        // Public build entry point
        // =================================================================
        public static GameObject Build(GameObject parent, in AgentDef def, float groundY)
        {
            Prm p = PrmOf(def.id, def.pitch);

            LineBuf l = new LineBuf();
            DotBuf d = new DotBuf();
            Figure(l, d, p);

            GameObject root = new GameObject("agent." + def.id);
            Transform t = root.transform;
            if (parent != null) t.SetParent(parent.transform, false);
            t.localPosition = new Vector3(def.x, groundY, def.z);
            float yawDeg = def.hasFace ? def.face * Mathf.Rad2Deg : FacingYaw(def.x, def.z);
            t.localRotation = Quaternion.Euler(0f, yawDeg, 0f);

            // tint = a <=1.0 blend of two palette colours (still "Accent x <=1.0")
            Color lineTint = Color.Lerp(ZothPal.Accent, p.ca, 0.65f);
            if (l.Verts > 0)
            {
                Material lm = ZothMat.Lines(root.name + ".lines", lineTint, LineInt, 6f, 120f, 0.05f);
                lm.SetFloat("_NearMin", 0.30f);  lm.SetFloat("_NearFull", 0.95f);   // near-eye guard
                Child(root, "lines", l.Build(root.name + ".lines"), lm);
            }
            if (d.Count > 0)
            {
                Material dm = ZothMat.Dots(root.name + ".dots", DotInt, 6f, 120f, 0.06f);
                dm.SetFloat("_NearMin", 0.30f);  dm.SetFloat("_NearFull", 1.10f);   // near-eye guard
                Child(root, "dots", d.Build(root.name + ".dots"), dm);
            }

            builtIds.Add(def.id);
            return root;
        }

        static void Child(GameObject parent, string name, Mesh mesh, Material mat)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }

        // =================================================================
        // Per-agent parameters — silhouette kind from id, accent from hash
        // =================================================================
        struct Prm
        {
            public string id;
            public string kindName;
            public int kind;
            public int seed;
            public int pitch;
            public float h;
            public float girth;
            public int limbs;
            public int chestRows;
            public int shine;
            public Color ca, cb, core;
        }

        static int HashId(string id)
        {
            unchecked
            {
                uint hsh = 2166136261u;
                for (int i = 0; i < id.Length; i++) { hsh ^= id[i]; hsh *= 16777619u; }
                return (int)(hsh & 0x7fffffff);
            }
        }

        static Prm PrmOf(string id, int pitch)
        {
            Prm p = new Prm();
            p.id = id;
            p.pitch = pitch;
            p.seed = HashId(id);

            int kind; float baseH, baseG; string kn; int limbs;
            switch (id)
            {
                case "vigil":          kind = K_HUMAN;    kn = "watcher";   baseH = 1.16f; baseG = 1.05f; limbs = 4; break;
                case "nexus":          kind = K_SENTINEL; kn = "sentinel";  baseH = 1.10f; baseG = 1.15f; limbs = 4; break;
                case "athena":         kind = K_HUMAN;    kn = "armoured";  baseH = 1.08f; baseG = 1.05f; limbs = 4; break;
                case "onyx":           kind = K_OBELISK;  kn = "obelisk";   baseH = 1.30f; baseG = 1.10f; limbs = 2; break;
                case "pixel-neko":     kind = K_QUAD;     kn = "quadruped"; baseH = 0.72f; baseG = 0.85f; limbs = 4; break;
                case "mercury":        kind = K_COURIER;  kn = "courier";   baseH = 1.04f; baseG = 0.92f; limbs = 4; break;
                case "radical-minion": kind = K_MINION;   kn = "minion";    baseH = 0.62f; baseG = 1.20f; limbs = 4; break;
                case "pixel-shiba":    kind = K_QUAD;     kn = "quadruped"; baseH = 0.66f; baseG = 0.80f; limbs = 4; break;
                case "ignis":          kind = K_HUMAN;    kn = "smith";     baseH = 1.14f; baseG = 1.28f; limbs = 4; break;
                case "aquila":         kind = K_WING;     kn = "winged";    baseH = 1.12f; baseG = 1.00f; limbs = 4; break;
                case "kitsune":        kind = K_KITSUNE;  kn = "fox";       baseH = 1.05f; baseG = 0.95f; limbs = 4; break;
                case "leviathan":      kind = K_SERPENT;  kn = "leviathan"; baseH = 1.05f; baseG = 1.35f; limbs = 4; break;
                case "chronos":        kind = K_CHRONO;   kn = "clockwork"; baseH = 1.35f; baseG = 0.95f; limbs = 2; break;
                case "lycan":          kind = K_BEAST;    kn = "beast";     baseH = 1.00f; baseG = 1.15f; limbs = 4; break;
                case "kai":            kind = K_HUMAN;    kn = "shadow";    baseH = 1.06f; baseG = 0.96f; limbs = 4; break;
                case "draco":          kind = K_SERPENT;  kn = "dragon";    baseH = 1.20f; baseG = 1.05f; limbs = 6; break;
                case "scorpius":       kind = K_SCORPION; kn = "scorpion";  baseH = 1.00f; baseG = 1.05f; limbs = 6; break;
                case "kraken":         kind = K_KRAKEN;   kn = "kraken";    baseH = 1.15f; baseG = 1.40f; limbs = 8; break;
                default:               kind = K_HUMAN;    kn = "agent";     baseH = 1.00f; baseG = 1.00f; limbs = 4; break;
            }

            p.kind = kind;
            p.kindName = kn;
            p.limbs = limbs;

            float j = (p.seed % 11) / 11f;                 // 0 .. 0.909
            p.h     = baseH * (0.92f + 0.18f * j);
            p.girth = baseG * (0.90f + 0.22f * j);

            p.chestRows = 3 + (pitch % 4);                 // 3..6 chest braille rows
            p.shine     = 2 + (pitch % 5);                 // 2..6 shine dots

            int ai = p.seed % 4;                           // 0 gold 1 cyan 2 emerald 3 violet
            p.ca   = ZothPal.Scale(ZothPal.Themes[ai].GD, 0.80f);
            p.cb   = ZothPal.Scale(ZothPal.Themes[ai].DG, 0.85f);
            p.core = ZothPal.Scale(ZothPal.CORE, 0.70f);
            return p;
        }

        static float FacingYaw(float x, float z)
        {
            if (Mathf.Abs(x) < 1e-4f && Mathf.Abs(z) < 1e-4f) return 0f;
            return Mathf.Atan2(-x, -z) * Mathf.Rad2Deg;
        }

        // =================================================================
        // Figure dispatch
        // =================================================================
        static void Figure(LineBuf l, DotBuf d, Prm p)
        {
            switch (p.kind)
            {
                case K_HUMAN:    Humanoid(l, d, p, 0f, false); HumanoidExtra(l, d, p); break;
                case K_SENTINEL: Humanoid(l, d, p, 0.12f, true); SentinelExtra(l, d, p); break;
                case K_WING:     Humanoid(l, d, p, 0f, false);
                                 Wing(l, d, -1, p.h * 1.18f, p.ca, p.cb, p.seed + 0.5f);
                                 Wing(l, d, 1, p.h * 1.18f, p.ca, p.cb, p.seed + 0.9f); break;
                case K_KITSUNE:  Humanoid(l, d, p, 0f, false); Tails(l, d, p);
                                 Ear(l, d, -1, 0.09f, p.h * 1.60f, true, p.ca, p.seed + 6f);
                                 Ear(l, d, 1, 0.09f, p.h * 1.60f, true, p.ca, p.seed + 6.4f); break;
                case K_COURIER:  Courier(l, d, p); break;
                case K_OBELISK:  Obelisk(l, d, p); break;
                case K_QUAD:     Quadruped(l, d, p); break;
                case K_MINION:   Minion(l, d, p); break;
                case K_CHRONO:   Chrono(l, d, p); break;
                case K_BEAST:    Beast(l, d, p); break;
                case K_KRAKEN:   Kraken(l, d, p); break;
                case K_SERPENT:  Serpent(l, d, p); break;
                case K_SCORPION: Scorpion(l, d, p); break;
            }
        }

        // =================================================================
        // Geometry helpers
        // =================================================================
        static void Frame(Vector3 axis, out Vector3 right, out Vector3 up)
        {
            Vector3 a = axis.sqrMagnitude < 1e-8f ? Vector3.forward : axis.normalized;
            Vector3 r = Mathf.Abs(a.y) > 0.95f ? Vector3.forward : Vector3.up;
            right = Vector3.Cross(r, a).normalized;
            up = Vector3.Cross(a, right).normalized;
        }

        static Vector3 OnCircle(Vector3 c, Vector3 right, Vector3 up, float ang, float r)
        {
            return c + right * (Mathf.Cos(ang) * r) + up * (Mathf.Sin(ang) * r);
        }

        // 2x4 braille cell centred at c, oriented by right/up (bit = col*4 + row)
        static void Braille(DotBuf d, Vector3 c, Vector3 right, Vector3 up, int mask, Color col, float size, float seed)
        {
            for (int cx = 0; cx < 2; cx++)
                for (int row = 0; row < 4; row++)
                {
                    if ((mask & (1 << (cx * 4 + row))) == 0) continue;
                    Vector3 p = c + right * ((cx - 0.5f) * BrPitch) + up * ((1.5f - row) * BrPitch);
                    d.Add(p, col, size, seed + (cx * 4 + row) * 0.0137f);
                }
        }

        // tapered line cage: rings + rails from radius r0 (at a) to r1 (at b)
        static void Tube(LineBuf l, Vector3 a, Vector3 b, float r0, float r1, int sides, Color ringC, Color railC)
        {
            Vector3 axis = b - a;
            if (axis.sqrMagnitude < 1e-8f) return;
            Vector3 right, up; Frame(axis, out right, out up);
            const int RINGS = 4;
            for (int k = 0; k <= RINGS; k++)
            {
                float t = k / (float)RINGS;
                float r = Mathf.Lerp(r0, r1, t);
                Vector3 c = a + axis * t;
                Color col = (k == 0 || k == RINGS) ? ringC : railC;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i / (float)sides * Mathf.PI * 2f;
                    float a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                    l.Add(OnCircle(c, right, up, a0, r), OnCircle(c, right, up, a1, r), col);
                }
            }
            for (int i = 0; i < sides; i += 2)
            {
                float ang = i / (float)sides * Mathf.PI * 2f;
                Vector3 dr = right * Mathf.Cos(ang) + up * Mathf.Sin(ang);
                l.Add(a + dr * r0, b + dr * r1, railC);
            }
        }

        // braille cells spiralled around a limb (mirrors ZothBody.LimbBraille)
        static void BrailleLimb(DotBuf d, Vector3 a, Vector3 b, float r, float size, int cells, Color c0, Color c1, float seed)
        {
            Vector3 axis = b - a;
            float len = axis.magnitude;
            if (len < 1e-4f) return;
            Vector3 right, up; Frame(axis, out right, out up);
            for (int ci = 0; ci < cells; ci++)
            {
                float t = 0.20f + 0.62f * (ci / Mathf.Max(1f, cells - 1f));
                Vector3 ctr = a + axis * t;
                for (int f = 0; f < 3; f++)
                {
                    float ang = f * 2.0944f;
                    Vector3 nrm = right * Mathf.Cos(ang) + up * Mathf.Sin(ang);
                    Vector3 up2 = Vector3.Cross(nrm, axis).normalized;
                    int mask = BrMasks[(ci * 3 + f) % BrMasks.Length];
                    Color col = ((ci + f) & 1) == 0 ? c0 : c1;
                    Braille(d, ctr + nrm * r, nrm, up2, mask, col, size, seed + ci * 0.31f + f * 0.07f);
                }
            }
        }

        // braille band around an ellipse (torso ring)
        static void BrailleBand(DotBuf d, float y, float rx, float rz, int count, Color ca, Color cb, float size, float seed, float rot)
        {
            for (int i = 0; i < count; i++)
            {
                float ang = i / (float)count * Mathf.PI * 2f + rot;
                Vector3 ctr = new Vector3(Mathf.Cos(ang) * rx, y, Mathf.Sin(ang) * rz);
                Vector3 right = new Vector3(-Mathf.Sin(ang) * rx, 0f, Mathf.Cos(ang) * rz).normalized;
                int mask = BrMasks[(i + (int)(y * 31f)) % BrMasks.Length];
                Color col = (i & 1) == 0 ? ca : cb;
                Braille(d, ctr, right, Vector3.up, mask, col, size, seed + i * 0.29f);
            }
        }

        // horizontal ellipse ring (XZ plane)
        static void Ring(LineBuf l, float y, float rx, float rz, int count, Color col)
        {
            for (int i = 0; i < count; i++)
            {
                float a0 = i / (float)count * Mathf.PI * 2f;
                float a1 = (i + 1) / (float)count * Mathf.PI * 2f;
                l.Add(new Vector3(Mathf.Cos(a0) * rx, y, Mathf.Sin(a0) * rz),
                      new Vector3(Mathf.Cos(a1) * rx, y, Mathf.Sin(a1) * rz), col);
            }
        }

        // vertical ring in the XY plane (clock face)
        static void RingXY(LineBuf l, Vector3 c, float r, int count, Color col)
        {
            for (int i = 0; i < count; i++)
            {
                float a0 = i / (float)count * Mathf.PI * 2f;
                float a1 = (i + 1) / (float)count * Mathf.PI * 2f;
                l.Add(c + new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, 0f),
                      c + new Vector3(Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, 0f), col);
            }
        }

        static void BoxWire(LineBuf l, Vector3 c, Vector3 s, Color col)
        {
            Vector3 h = s * 0.5f;
            Vector3[] p = new Vector3[8];
            p[0] = c + new Vector3(-h.x, -h.y, -h.z); p[1] = c + new Vector3(h.x, -h.y, -h.z);
            p[2] = c + new Vector3(h.x, h.y, -h.z);   p[3] = c + new Vector3(-h.x, h.y, -h.z);
            p[4] = c + new Vector3(-h.x, -h.y, h.z);  p[5] = c + new Vector3(h.x, -h.y, h.z);
            p[6] = c + new Vector3(h.x, h.y, h.z);    p[7] = c + new Vector3(-h.x, h.y, h.z);
            int[] e = { 0,1, 1,2, 2,3, 3,0, 4,5, 5,6, 6,7, 7,4, 0,4, 1,5, 2,6, 3,7 };
            for (int i = 0; i < e.Length; i += 2) l.Add(p[e[i]], p[e[i + 1]], col);
        }

        // braille torso cage + chest beacon rows + head cell grid
        static void Torso(DotBuf d, LineBuf l, float y0, float y1, float girth, Color wire, Color ca, Color cb, Color core, float size, float seed, int rows)
        {
            float[] ys = { y0, Mathf.Lerp(y0, y1, 0.34f), Mathf.Lerp(y0, y1, 0.68f), y1 };
            float[] rx = { 0.150f, 0.130f, 0.185f, 0.205f };
            float[] rz = { 0.100f, 0.092f, 0.122f, 0.112f };
            for (int r = 0; r < ys.Length; r++)
            {
                Ring(l, ys[r], rx[r] * girth, rz[r] * girth, 10, wire);
                BrailleBand(d, ys[r], rx[r] * girth, rz[r] * girth, 10, ca, cb, size, seed + r, r * 0.31f);
            }
            for (int i = 0; i < 5; i++)
            {
                float ang = i / 5f * Mathf.PI * 2f;
                for (int r = 0; r + 1 < ys.Length; r++)
                    l.Add(new Vector3(Mathf.Cos(ang) * rx[r] * girth, ys[r], Mathf.Sin(ang) * rz[r] * girth),
                          new Vector3(Mathf.Cos(ang) * rx[r + 1] * girth, ys[r + 1], Mathf.Sin(ang) * rz[r + 1] * girth), wire);
            }
            int rowsN = Mathf.Clamp(rows, 1, 6);
            for (int r = 0; r < rowsN; r++)
            {
                float y = y1 - 0.04f - r * (BrPitch * 2.2f);
                Braille(d, new Vector3(0f, y, rz[3] * girth + 0.012f), Vector3.right, Vector3.up,
                        BrMasks[r % BrMasks.Length], core, size * 0.85f, seed + 2f + r * 0.2f);
            }
            for (int i = 0; i < 6; i++)
            {
                float ang = i / 6f * Mathf.PI * 2f;
                d.Add(new Vector3(Mathf.Cos(ang) * 0.036f, y1 - 0.13f, rz[2] * girth + 0.016f), core, size * 0.80f, seed + 3f + i * 0.1f);
            }
        }

        // box head: wireframe + braille cell grid on front/left faces + shine dots
        static void Head(DotBuf d, LineBuf l, Vector3 c, float w, float hgt, float dep, Color wire, Color ca, Color cb, float size, float seed, int shine)
        {
            BoxWire(l, c, new Vector3(w, hgt, dep), wire);
            int cols = Mathf.Max(2, Mathf.RoundToInt(w / (BrPitch * 2.4f)));
            int rows = Mathf.Max(2, Mathf.RoundToInt(hgt / (BrPitch * 2.4f)));
            for (int ix = 0; ix < cols; ix++)
                for (int iy = 0; iy < rows; iy++)
                {
                    float fx = (ix + 0.5f) / cols - 0.5f;
                    float fy = (iy + 0.5f) / rows - 0.5f;
                    Color col = ((ix + iy) & 1) == 0 ? ca : cb;
                    Braille(d, c + new Vector3(fx * w, fy * hgt, dep * 0.5f + 0.004f), Vector3.right, Vector3.up,
                            BrMasks[(ix * 5 + iy) % BrMasks.Length], col, size, seed + ix * 0.17f + iy * 0.11f);
                    if (((ix + iy) & 1) == 0)
                        Braille(d, c + new Vector3(-w * 0.5f - 0.004f, fy * hgt, fx * dep), Vector3.forward, Vector3.up,
                                BrMasks[(ix + iy * 3 + 2) % BrMasks.Length], cb, size, seed + 0.5f + ix * 0.13f + iy * 0.19f);
                }
            for (int s = 0; s < shine; s++)
            {
                float t = shine <= 1 ? 0.5f : s / (float)(shine - 1);
                Vector3 p = c + new Vector3(Mathf.Lerp(-w * 0.35f, w * 0.35f, t), hgt * 0.32f, dep * 0.5f + 0.01f);
                d.Add(p, ca, size * 0.80f, seed + 0.9f + s * 0.23f);
            }
        }

        // three-circle sphere cage + front braille patch (used for the kraken mantle)
        static void SphereCage(LineBuf l, DotBuf d, Vector3 c, float r, int n, Color wire, Color ca, Color cb, float size, float seed)
        {
            for (int i = 0; i < n; i++)
            {
                float a0 = i / (float)n * Mathf.PI * 2f;
                float a1 = (i + 1) / (float)n * Mathf.PI * 2f;
                l.Add(c + new Vector3(Mathf.Cos(a0) * r, Mathf.Sin(a0) * r, 0f), c + new Vector3(Mathf.Cos(a1) * r, Mathf.Sin(a1) * r, 0f), wire);
                l.Add(c + new Vector3(0f, Mathf.Cos(a0) * r, Mathf.Sin(a0) * r), c + new Vector3(0f, Mathf.Cos(a1) * r, Mathf.Sin(a1) * r), wire);
                l.Add(c + new Vector3(Mathf.Cos(a0) * r, 0f, Mathf.Sin(a0) * r), c + new Vector3(Mathf.Cos(a1) * r, 0f, Mathf.Sin(a1) * r), wire);
            }
            for (int i = 0; i < 5; i++)
            {
                float fx = (i % 3 - 1) * r * 0.45f;
                float fy = (1.5f - i / 3) * r * 0.45f;
                Braille(d, c + new Vector3(fx, fy, r * 0.86f), Vector3.right, Vector3.up, BrMasks[i % BrMasks.Length], (i & 1) == 0 ? ca : cb, size, seed + i * 0.2f);
            }
        }

        // segmented tube along a polyline, braille-wrapped
        static void Spine(LineBuf l, DotBuf d, Vector3[] pts, float r0, float r1, Color ringC, Color railC, Color ca, Color cb, float seed, float brSize, int cellsPer)
        {
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                float t0 = i / (float)(pts.Length - 1);
                float t1 = (i + 1) / (float)(pts.Length - 1);
                float ra = Mathf.Lerp(r0, r1, t0);
                float rb = Mathf.Lerp(r0, r1, t1);
                Tube(l, pts[i], pts[i + 1], ra, rb, 6, ringC, railC);
                BrailleLimb(d, pts[i], pts[i + 1], Mathf.Max(ra, rb) * 1.05f, brSize, cellsPer, ca, cb, seed + i * 0.4f);
            }
        }

        static void Halo(LineBuf l, DotBuf d, float y, float r, Color c, Color dc, float seed)
        {
            Ring(l, y, r, r, 20, MidC);
            for (int i = 0; i < 20; i++)
            {
                if ((i & 1) != 0) continue;
                float a = i / 20f * Mathf.PI * 2f;
                d.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r), (i % 4 == 0) ? c : dc, BrSize * 0.70f, seed + i * 0.1f);
            }
        }

        static void Spear(LineBuf l, DotBuf d, float x, Color c, float seed)
        {
            l.Add(new Vector3(x, 0f, 0.02f), new Vector3(x, 2.30f, 0.02f), MidC);
            l.Add(new Vector3(x - 0.07f, 2.20f, 0.02f), new Vector3(x, 2.36f, 0.02f), LitC);
            l.Add(new Vector3(x + 0.07f, 2.20f, 0.02f), new Vector3(x, 2.36f, 0.02f), LitC);
            d.Add(new Vector3(x, 2.36f, 0.02f), c, BrSize * 0.80f, seed);
        }

        static void Katana(LineBuf l, DotBuf d, float x, Color c, float seed)
        {
            l.Add(new Vector3(x, 0.90f, -0.10f), new Vector3(x + 0.05f, 1.70f, 0.35f), LitC);
            l.Add(new Vector3(x - 0.02f, 0.75f, -0.02f), new Vector3(x + 0.02f, 0.95f, -0.08f), MidC);
            d.Add(new Vector3(x + 0.05f, 1.70f, 0.35f), c, BrSize * 0.70f, seed);
        }

        static void Hammer(LineBuf l, DotBuf d, Vector3 hand, Color c, float seed)
        {
            BoxWire(l, hand + new Vector3(0.10f, -0.18f, 0.02f), new Vector3(0.18f, 0.20f, 0.16f), MidC);
            d.Add(hand + new Vector3(0.10f, -0.30f, 0.02f), c, BrSize * 0.80f, seed);
        }

        static void Scarf(LineBuf l, DotBuf d, Vector3 from, Color c, Color dc, float seed)
        {
            Vector3 a = from;
            Vector3 b = from + new Vector3(0.10f, -0.30f, -0.34f);
            Vector3 e = b + new Vector3(0.06f, -0.24f, -0.18f);
            Tube(l, a, b, 0.030f, 0.025f, 5, MidC, DeepC);
            Tube(l, b, e, 0.025f, 0.020f, 5, MidC, DeepC);
            BrailleLimb(d, a, b, 0.035f, BrSize * 0.80f, 2, c, dc, seed);
        }

        static void Wing(LineBuf l, DotBuf d, int s, float y, Color c, Color dc, float seed)
        {
            for (int i = 0; i < 5; i++)
            {
                float t = i / 4f;
                Vector3 root = new Vector3(s * 0.20f, y - 0.02f, -0.02f);
                Vector3 tip = new Vector3(s * (0.55f + 0.95f * t), y + 0.75f * t - 0.15f, -0.10f - 0.30f * t);
                l.Add(root, tip, LitC);
                l.Add(tip, tip + new Vector3(s * 0.10f, -0.18f, 0f), MidC);
            }
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f;
                Vector3 m = new Vector3(s * (0.35f + 0.85f * t), y + 0.30f + 0.35f * t, -0.08f - 0.18f * t);
                Braille(d, m, new Vector3(s, 0f, 0f), Vector3.up, BrMasks[i % BrMasks.Length], c, BrSize * 0.80f, seed + i * 0.1f);
            }
        }

        static void Ear(LineBuf l, DotBuf d, int s, float x, float y, bool pointy, Color ca, float seed)
        {
            Vector3 b = new Vector3(s * x, y, -0.01f);
            Vector3 tip = pointy ? new Vector3(s * (x + 0.02f), y + 0.20f, -0.01f)
                                 : new Vector3(s * (x + 0.09f), y + 0.12f, 0.01f);
            l.Add(b, tip, LitC);
            l.Add(new Vector3(s * (x - 0.06f), y, 0f), tip, MidC);
            d.Add(tip, ca, BrSize * 0.75f, seed);
        }

        static void Tails(LineBuf l, DotBuf d, Prm p)
        {
            int n = 3 + (p.seed % 2);      // 3 or 4 tail ribbons
            for (int i = 0; i < n; i++)
            {
                float off = i - (n - 1) * 0.5f;
                Vector3[] pts = new Vector3[]
                {
                    new Vector3(off * 0.10f, 0.85f * p.h, -0.12f),
                    new Vector3(off * 0.16f, 0.95f * p.h, -0.32f),
                    new Vector3(off * 0.24f, 0.92f * p.h, -0.52f),
                    new Vector3(off * 0.30f, 0.78f * p.h, -0.66f)
                };
                Spine(l, d, pts, 0.050f, 0.020f, MidC, DeepC, p.ca, p.cb, p.seed + i, BrSize * 0.85f, 3);
                d.Add(pts[3], p.core, BrSize * 0.80f, p.seed + 9f + i * 0.1f);
            }
        }

        // =================================================================
        // Silhouette builders
        // =================================================================
        static void Humanoid(LineBuf l, DotBuf d, Prm p, float armSpread, bool wideArms)
        {
            float h = p.h;
            float hipY = 0.90f * h;
            float shY = 1.42f * h;
            float headY = shY + 0.12f * h;
            float legR = 0.062f * p.girth;
            float armR = 0.045f * p.girth;

            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 hip = new Vector3(s * 0.09f * p.girth * 1.6f, hipY, 0f);
                Vector3 knee = new Vector3(s * 0.11f * p.girth * 1.6f, hipY * 0.5f, 0.02f);
                Vector3 foot = new Vector3(s * 0.12f * p.girth * 1.6f, 0.03f, 0.03f);
                Tube(l, hip, knee, legR, legR * 0.80f, 6, MidC, DeepC);
                Tube(l, knee, foot, legR * 0.80f, legR * 0.60f, 6, MidC, DeepC);
                BrailleLimb(d, hip, knee, legR * 1.05f, BrSize * 0.90f, 4, p.cb, p.cb, p.seed + s * 0.3f);
                BrailleLimb(d, knee, foot, legR * 0.85f, BrSize * 0.90f, 3, p.cb, p.cb, p.seed + 0.5f + s * 0.3f);
            }

            Torso(d, l, hipY, shY, p.girth, MidC, p.ca, p.cb, p.core, BrSize * 0.85f, p.seed + 1f, p.chestRows);
            float sw = wideArms ? 0.34f : 0.22f;
            Head(d, l, new Vector3(0f, headY, 0f), 0.22f * p.girth, 0.24f * p.girth, 0.20f * p.girth, MidC, p.ca, p.cb, BrSize * 0.85f, p.seed + 2f, p.shine);

            float reachX = wideArms ? 0.44f : 0.10f;
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 sh = new Vector3(s * sw * 1.15f * p.girth, shY - 0.04f * h, 0f);
                Vector3 elb = new Vector3(s * (sw + (wideArms ? 0.30f : 0.06f)) * p.girth, shY - 0.30f * h, armSpread);
                Vector3 hand = new Vector3(s * (sw + reachX) * p.girth, shY - 0.58f * h, armSpread);
                Tube(l, sh, elb, armR, armR * 0.82f, 6, MidC, DeepC);
                Tube(l, elb, hand, armR * 0.82f, armR * 0.60f, 6, MidC, DeepC);
                BrailleLimb(d, sh, elb, armR * 1.10f, BrSize * 0.90f, 3, p.ca, p.cb, p.seed + 3f + s * 0.2f);
                BrailleLimb(d, elb, hand, armR * 0.90f, BrSize * 0.90f, 3, p.cb, p.cb, p.seed + 4f + s * 0.2f);
                d.Add(hand, p.core, BrSize * 0.80f, p.seed + 5f + s * 0.1f);
            }
        }

        static void HumanoidExtra(LineBuf l, DotBuf d, Prm p)
        {
            if (p.id == "vigil") Halo(l, d, p.h * 1.72f, 0.24f, p.ca, p.cb, p.seed + 8f);
            else if (p.id == "athena") Spear(l, d, 0.34f, p.core, p.seed + 8f);
            else if (p.id == "ignis") Hammer(l, d, new Vector3(0.46f, 0.86f, 0.06f), p.core, p.seed + 8f);
            else if (p.id == "kai")
            {
                Katana(l, d, 0.30f, p.core, p.seed + 8f);
                Scarf(l, d, new Vector3(-0.14f, 1.22f * p.h, 0.02f), p.ca, p.cb, p.seed + 9f);
            }
        }

        static void SentinelExtra(LineBuf l, DotBuf d, Prm p)
        {
            Ring(l, p.h * 1.42f, 0.42f, 0.30f, 16, MidC);
            for (int i = 0; i < 16; i++)
            {
                if ((i & 1) != 0) continue;
                float a = i / 16f * Mathf.PI * 2f;
                d.Add(new Vector3(Mathf.Cos(a) * 0.42f, p.h * 1.42f, Mathf.Sin(a) * 0.30f), p.ca, BrSize * 0.75f, p.seed + i * 0.1f);
            }
        }

        static void Obelisk(LineBuf l, DotBuf d, Prm p)
        {
            float h = p.h * 1.32f;
            Tube(l, new Vector3(0f, 0.02f, 0f), new Vector3(0f, h * 0.80f, 0f), 0.24f * p.girth, 0.15f * p.girth, 6, MidC, DeepC);
            l.Add(new Vector3(0f, h * 0.80f, 0f), new Vector3(0f, h, 0f), LitC);
            Ring(l, h * 0.84f, 0.15f * p.girth, 0.15f * p.girth, 12, MidC);
            BoxWire(l, new Vector3(0f, 0.05f, 0f), new Vector3(0.62f * p.girth, 0.10f, 0.62f * p.girth), MidC);
            // front braille column (torso grid)
            for (int i = 0; i < 7; i++)
            {
                float y = 0.30f + i * 0.24f;
                Braille(d, new Vector3(0f, y, 0.16f * p.girth), Vector3.right, Vector3.up, BrMasks[i % BrMasks.Length],
                        (i & 1) == 0 ? p.ca : p.cb, BrSize * 0.85f, p.seed + i * 0.2f);
            }
            // head cell grid near the cap
            Head(d, l, new Vector3(0f, h * 0.90f, 0f), 0.16f * p.girth, 0.14f * p.girth, 0.16f * p.girth, MidC, p.ca, p.cb, BrSize * 0.85f, p.seed + 4f, p.shine);
            // two arm stubs
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 a = new Vector3(s * 0.22f * p.girth, h * 0.55f, 0f);
                Vector3 b = new Vector3(s * 0.30f * p.girth, h * 0.34f, 0.05f);
                Tube(l, a, b, 0.040f, 0.030f, 5, MidC, DeepC);
                BrailleLimb(d, a, b, 0.050f, BrSize * 0.85f, 2, p.cb, p.cb, p.seed + s);
            }
        }

        static void Quadruped(LineBuf l, DotBuf d, Prm p)
        {
            bool shiba = p.id.Contains("shiba");
            float bh = 0.16f * p.girth;
            float bodyY = 0.30f * p.h + 0.06f;
            Vector3 back = new Vector3(0f, bodyY, -0.30f * p.h);
            Vector3 front = new Vector3(0f, bodyY, 0.24f * p.h);
            Tube(l, back, front, bh, bh * 1.05f, 6, MidC, DeepC);
            for (int i = 0; i < 6; i++)
            {
                float t = i / 5f;
                Vector3 c = Vector3.Lerp(back, front, t) + new Vector3(0f, bh * 0.95f, 0f);
                Braille(d, c, Vector3.right, Vector3.forward, BrMasks[i % BrMasks.Length], (i & 1) == 0 ? p.ca : p.cb, BrSize * 0.85f, p.seed + i * 0.2f);
            }
            for (int fz = -1; fz <= 1; fz += 2)
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 top = new Vector3(s * bh * 1.2f, bodyY - bh * 0.5f, (fz < 0 ? back.z : front.z) * 0.7f);
                    Vector3 foot = new Vector3(s * bh * 1.5f, 0.02f, top.z + fz * 0.02f);
                    Tube(l, top, foot, 0.045f * p.girth, 0.032f * p.girth, 5, MidC, DeepC);
                    BrailleLimb(d, top, foot, 0.050f * p.girth, BrSize * 0.90f, 2, p.cb, p.cb, p.seed + 1f + fz * 0.1f + s * 0.05f);
                }
            Vector3 hc = front + new Vector3(0f, 0.06f * p.h, 0.16f * p.h);
            Head(d, l, hc, 0.18f * p.girth, 0.16f * p.girth, 0.18f * p.girth, MidC, p.ca, p.cb, BrSize * 0.85f, p.seed + 2f, p.shine);
            Ear(l, d, -1, 0.07f * p.girth, hc.y + 0.09f * p.girth, shiba, p.ca, p.seed + 3f);
            Ear(l, d, 1, 0.07f * p.girth, hc.y + 0.09f * p.girth, shiba, p.ca, p.seed + 3.4f);
            if (shiba)
                Spine(l, d, new Vector3[] {
                    back + new Vector3(0f, bh, 0f),
                    back + new Vector3(0f, bh * 2.4f, -0.10f),
                    back + new Vector3(0f, bh * 3.0f, 0.02f) }, 0.050f, 0.035f, MidC, DeepC, p.ca, p.cb, p.seed + 4f, BrSize * 0.85f, 2);
            else
                Spine(l, d, new Vector3[] {
                    back + new Vector3(0f, bh, 0f),
                    back + new Vector3(0.05f, bh * 1.4f, -0.24f),
                    back + new Vector3(0.02f, bh * 0.9f, -0.42f) }, 0.050f, 0.030f, MidC, DeepC, p.ca, p.cb, p.seed + 4f, BrSize * 0.85f, 2);
        }

        static void Minion(LineBuf l, DotBuf d, Prm p)
        {
            float h = p.h;
            Torso(d, l, 0.18f * h, 0.62f * h, p.girth * 1.25f, MidC, p.ca, p.cb, p.core, BrSize * 0.85f, p.seed, Mathf.Min(6, p.chestRows + 1));
            Head(d, l, new Vector3(0f, 0.80f * h, 0f), 0.34f * p.girth, 0.30f * p.girth, 0.30f * p.girth, MidC, p.ca, p.cb, BrSize * 0.85f, p.seed + 2f, p.shine);
            for (int i = 0; i < 6; i++)
                d.Add(new Vector3((i - 2.5f) * 0.035f, 0.72f * h, 0.17f * p.girth), p.core, BrSize * 0.80f, p.seed + 4f + i * 0.1f);
            for (int s = -1; s <= 1; s += 2)
            {
                Tube(l, new Vector3(s * 0.24f * p.girth, 0.50f * h, 0f), new Vector3(s * 0.40f * p.girth, 0.30f * h, 0.06f), 0.045f, 0.035f, 5, MidC, DeepC);
                Tube(l, new Vector3(s * 0.10f, 0.20f * h, 0f), new Vector3(s * 0.13f, 0.02f, 0.03f), 0.050f, 0.040f, 5, MidC, DeepC);
                BrailleLimb(d, new Vector3(s * 0.24f * p.girth, 0.50f * h, 0f), new Vector3(s * 0.40f * p.girth, 0.30f * h, 0.06f), 0.050f, BrSize * 0.90f, 2, p.ca, p.cb, p.seed + 5f + s);
            }
            l.Add(new Vector3(-0.10f, 0.96f * h, 0f), new Vector3(-0.16f, 1.06f * h, -0.02f), LitC);
            l.Add(new Vector3(0.10f, 0.96f * h, 0f), new Vector3(0.16f, 1.06f * h, -0.02f), LitC);
        }

        static void Chrono(LineBuf l, DotBuf d, Prm p)
        {
            float h = p.h;
            Tube(l, new Vector3(0f, 0.02f, 0f), new Vector3(0f, 1.10f * h, 0f), 0.12f * p.girth, 0.10f * p.girth, 8, MidC, DeepC);
            for (int i = 0; i < 6; i++)
            {
                float y = 0.25f + i * 0.16f * h;
                Braille(d, new Vector3(0f, y, 0.11f * p.girth), Vector3.right, Vector3.up, BrMasks[i % BrMasks.Length], (i & 1) == 0 ? p.ca : p.cb, BrSize * 0.85f, p.seed + i * 0.2f);
                Ring(l, y, 0.12f * p.girth, 0.12f * p.girth, 8, DeepC);
            }
            Vector3 cc = new Vector3(0f, 1.28f * h, 0f);
            RingXY(l, cc, 0.26f, 24, MidC);
            RingXY(l, cc, 0.20f, 20, DeepC);
            for (int i = 0; i < 12; i++)
            {
                float a = i / 12f * Mathf.PI * 2f;
                Vector3 o = new Vector3(Mathf.Cos(a) * 0.26f, Mathf.Sin(a) * 0.26f, 0f);
                Vector3 r = new Vector3(Mathf.Cos(a) * 0.20f, Mathf.Sin(a) * 0.20f, 0f);
                l.Add(cc + o, cc + r, i % 3 == 0 ? LitC : MidC);
            }
            l.Add(cc + new Vector3(0f, 0f, 0.01f), cc + new Vector3(0f, 0.16f, 0.01f), LitC);
            l.Add(cc + new Vector3(0f, 0f, 0.01f), cc + new Vector3(0.13f, 0.03f, 0.01f), MidC);
            d.Add(cc, p.core, BrSize * 0.80f, p.seed + 2f);
            Braille(d, cc + new Vector3(0f, -0.10f * h, 0.02f), Vector3.right, Vector3.up, BrMasks[0], p.ca, BrSize * 0.85f, p.seed + 3f);
            for (int s = -1; s <= 1; s += 2)
            {
                Tube(l, new Vector3(s * 0.10f, 0.20f, 0f), new Vector3(s * 0.16f, 0.02f, 0.05f), 0.050f, 0.040f, 5, MidC, DeepC);
                Vector3 a = new Vector3(s * 0.14f, 0.95f * h, 0f);
                Vector3 b = new Vector3(s * 0.30f, 0.70f * h, 0.05f);
                Tube(l, a, b, 0.040f, 0.030f, 5, MidC, DeepC);
                BrailleLimb(d, a, b, 0.045f, BrSize * 0.85f, 2, p.cb, p.cb, p.seed + s);
            }
        }

        static void Beast(LineBuf l, DotBuf d, Prm p)
        {
            float h = p.h;
            Vector3[] sp = new Vector3[]
            {
                new Vector3(0f, 0.62f * h, -0.22f),
                new Vector3(0f, 0.86f * h, -0.06f),
                new Vector3(0f, 0.98f * h, 0.12f),
                new Vector3(0f, 1.00f * h, 0.28f)
            };
            Spine(l, d, sp, 0.16f * p.girth, 0.13f * p.girth, MidC, DeepC, p.ca, p.cb, p.seed, BrSize * 0.85f, 5);
            Head(d, l, new Vector3(0f, 1.02f * h, 0.46f), 0.22f * p.girth, 0.20f * p.girth, 0.24f * p.girth, MidC, p.ca, p.cb, BrSize * 0.85f, p.seed + 2f, p.shine);
            for (int i = 0; i < 6; i++)
            {
                float y = 0.90f * h + i * 0.03f;
                l.Add(new Vector3(-0.16f * p.girth, y, 0.10f + i * 0.05f), new Vector3(-0.24f, y + 0.10f, 0.06f + i * 0.05f), LitC);
                l.Add(new Vector3(0.16f * p.girth, y, 0.10f + i * 0.05f), new Vector3(0.24f, y + 0.10f, 0.06f + i * 0.05f), LitC);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 sh = new Vector3(s * 0.24f * p.girth, 0.92f * h, 0.14f);
                Vector3 elb = new Vector3(s * 0.34f, 0.55f * h, 0.30f);
                Vector3 hand = new Vector3(s * 0.40f, 0.14f * h, 0.42f);
                Tube(l, sh, elb, 0.060f, 0.050f, 6, MidC, DeepC);
                Tube(l, elb, hand, 0.050f, 0.040f, 6, MidC, DeepC);
                BrailleLimb(d, sh, elb, 0.070f, BrSize * 0.90f, 3, p.ca, p.cb, p.seed + 3f + s);
                d.Add(hand, p.core, BrSize * 0.80f, p.seed + 5f + s);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 h0 = new Vector3(s * 0.14f, 0.62f * h, -0.20f);
                Vector3 h1 = new Vector3(s * 0.20f, 0.30f * h, -0.30f);
                Tube(l, h0, h1, 0.070f, 0.055f, 6, MidC, DeepC);
                Tube(l, h1, new Vector3(s * 0.20f, 0.02f, -0.16f), 0.055f, 0.045f, 6, MidC, DeepC);
                BrailleLimb(d, h0, h1, 0.075f, BrSize * 0.90f, 3, p.cb, p.cb, p.seed + 7f + s);
            }
            Spine(l, d, new Vector3[] {
                new Vector3(0f, 0.55f * h, -0.26f),
                new Vector3(0f, 0.42f * h, -0.44f),
                new Vector3(0f, 0.30f * h, -0.58f) }, 0.050f, 0.020f, MidC, DeepC, p.ca, p.cb, p.seed + 9f, BrSize * 0.80f, 2);
        }

        static void Kraken(LineBuf l, DotBuf d, Prm p)
        {
            float h = p.h;
            float by = 0.70f * h;
            SphereCage(l, d, new Vector3(0f, by, 0f), 0.34f * p.girth, 10, MidC, p.ca, p.cb, BrSize * 0.85f, p.seed);
            d.Add(new Vector3(-0.12f, by + 0.06f, 0.30f * p.girth), p.core, BrSize * 0.80f, p.seed + 2f);
            d.Add(new Vector3(0.12f, by + 0.06f, 0.30f * p.girth), p.core, BrSize * 0.80f, p.seed + 2.2f);
            int nt = 6;
            for (int i = 0; i < nt; i++)
            {
                float a = (i / (float)(nt - 1) - 0.5f) * 2.4f;
                Vector3[] pts = new Vector3[]
                {
                    new Vector3(Mathf.Sin(a) * 0.20f, by - 0.20f, Mathf.Cos(a) * 0.20f),
                    new Vector3(Mathf.Sin(a) * 0.40f, 0.34f * h, Mathf.Cos(a) * 0.40f),
                    new Vector3(Mathf.Sin(a) * 0.52f, 0.14f * h, Mathf.Cos(a) * 0.52f),
                    new Vector3(Mathf.Sin(a) * 0.60f, 0.02f, Mathf.Cos(a) * 0.60f)
                };
                Spine(l, d, pts, 0.070f, 0.030f, MidC, DeepC, p.ca, p.cb, p.seed + i, BrSize * 0.85f, 2);
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3[] pts = new Vector3[]
                {
                    new Vector3(s * 0.26f * p.girth, by, 0.16f),
                    new Vector3(s * 0.44f, by - 0.28f, 0.34f),
                    new Vector3(s * 0.50f, 0.22f * h, 0.46f)
                };
                Spine(l, d, pts, 0.080f, 0.035f, MidC, DeepC, p.core, p.cb, p.seed + 5f + s, BrSize * 0.85f, 2);
            }
            for (int i = 0; i < 4; i++)
                Braille(d, new Vector3((i % 2 - 0.5f) * 0.10f, by + 0.20f - i * 0.06f, 0.30f * p.girth), Vector3.right, Vector3.up,
                        BrMasks[i % BrMasks.Length], (i & 1) == 0 ? p.ca : p.cb, BrSize * 0.85f, p.seed + 7f + i * 0.2f);
        }

        static void Serpent(LineBuf l, DotBuf d, Prm p)
        {
            bool dragon = p.id == "draco";
            float h = p.h;
            int n = 6;
            Vector3[] pts = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)(n - 1);
                pts[i] = new Vector3(Mathf.Sin(t * Mathf.PI * 1.5f) * 0.22f, 0.34f * h + Mathf.Cos(t * Mathf.PI) * 0.06f, -0.55f + t * 1.25f);
            }
            Spine(l, d, pts, 0.13f * p.girth, 0.09f * p.girth, MidC, DeepC, p.ca, p.cb, p.seed, BrSize * 0.85f, 4);
            Head(d, l, pts[n - 1] + new Vector3(0f, 0.14f * h, 0.14f), 0.22f * p.girth, 0.18f * p.girth, 0.26f * p.girth, MidC, p.ca, p.cb, BrSize * 0.85f, p.seed + 2f, p.shine);
            for (int i = 1; i < n - 1; i++)
                l.Add(pts[i] + new Vector3(0f, 0.12f * p.girth, 0f), pts[i] + new Vector3(0f, 0.24f * p.girth, -0.02f), LitC);
            if (dragon)
            {
                for (int s = -1; s <= 1; s += 2) Wing(l, d, s, pts[3].y + 0.10f, p.ca, p.cb, p.seed + 3f + s);
            }
            else
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    Vector3 v = pts[2];
                    Vector3 f1 = v + new Vector3(s * 0.30f, -0.02f, -0.04f);
                    l.Add(v, f1, MidC);
                    l.Add(f1, v + new Vector3(s * 0.34f, -0.14f, 0.04f), MidC);
                }
            }
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 b0 = pts[1] + new Vector3(s * 0.10f, 0f, 0f);
                Vector3 b1 = pts[n - 2] + new Vector3(s * 0.10f, 0f, 0f);
                Vector3 f0 = b0 + new Vector3(s * 0.08f, -b0.y + 0.02f, 0.02f);
                Vector3 f1 = b1 + new Vector3(s * 0.08f, -b1.y + 0.02f, 0.02f);
                Tube(l, b0, f0, 0.050f, 0.040f, 5, MidC, DeepC);
                Tube(l, b1, f1, 0.050f, 0.040f, 5, MidC, DeepC);
                BrailleLimb(d, b0, f0, 0.055f, BrSize * 0.85f, 2, p.cb, p.cb, p.seed + 6f + s);
            }
        }

        static void Scorpion(LineBuf l, DotBuf d, Prm p)
        {
            float h = p.h;
            float by = 0.36f * h;
            Tube(l, new Vector3(0f, by, -0.30f), new Vector3(0f, by, 0.30f), 0.14f * p.girth, 0.12f * p.girth, 7, MidC, DeepC);
            for (int i = 0; i < 5; i++)
            {
                float z = -0.24f + i * 0.12f;
                Braille(d, new Vector3(0f, by + 0.13f * p.girth, z), Vector3.right, Vector3.forward, BrMasks[i % BrMasks.Length], (i & 1) == 0 ? p.ca : p.cb, BrSize * 0.85f, p.seed + i * 0.2f);
            }
            Head(d, l, new Vector3(0f, by, 0.44f), 0.20f * p.girth, 0.16f * p.girth, 0.18f * p.girth, MidC, p.ca, p.cb, BrSize * 0.85f, p.seed + 2f, p.shine);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 sh = new Vector3(s * 0.14f, by, 0.34f);
                Vector3 elb = new Vector3(s * 0.30f, by + 0.06f, 0.54f);
                Vector3 claw = new Vector3(s * 0.22f, by + 0.10f, 0.74f);
                Tube(l, sh, elb, 0.050f, 0.040f, 5, MidC, DeepC);
                Tube(l, elb, claw, 0.040f, 0.050f, 5, MidC, DeepC);
                l.Add(elb + new Vector3(s * 0.02f, 0.06f, 0.02f), elb + new Vector3(s * 0.16f, 0.06f, 0.10f), LitC);
                l.Add(elb + new Vector3(s * 0.02f, -0.04f, 0.02f), elb + new Vector3(s * 0.16f, -0.04f, 0.10f), LitC);
                BrailleLimb(d, sh, elb, 0.055f, BrSize * 0.85f, 2, p.ca, p.cb, p.seed + 3f + s);
            }
            Vector3[] tp = new Vector3[] {
                new Vector3(0f, by, -0.34f),
                new Vector3(0f, by + 0.34f, -0.42f),
                new Vector3(0f, by + 0.60f, -0.24f),
                new Vector3(0f, by + 0.66f, 0.00f) };
            Spine(l, d, tp, 0.070f, 0.030f, MidC, DeepC, p.ca, p.cb, p.seed + 5f, BrSize * 0.85f, 2);
            d.Add(tp[3] + new Vector3(0f, 0.04f, 0.06f), p.core, BrSize * 0.80f, p.seed + 9f);
            for (int i = 0; i < 4; i++)
            {
                int s = (i % 2 == 0) ? -1 : 1;
                float z = -0.18f + (i / 2) * 0.30f;
                Tube(l, new Vector3(s * 0.14f, by, z), new Vector3(s * 0.28f, 0.02f, z + 0.04f), 0.040f, 0.035f, 5, MidC, DeepC);
            }
        }

        static void Courier(LineBuf l, DotBuf d, Prm p)
        {
            float h = p.h;
            float hipY = 0.86f * h;
            float shY = 1.36f * h;
            float headY = shY + 0.12f * h;
            float legR = 0.052f * p.girth;
            float armR = 0.038f * p.girth;

            Vector3 hipL = new Vector3(-0.09f, hipY, 0f);
            Vector3 kneeL = new Vector3(-0.12f, 0.30f, 0.22f);
            Vector3 hipR = new Vector3(0.09f, hipY, 0f);
            Vector3 kneeR = new Vector3(0.13f, 0.30f, -0.22f);
            Tube(l, hipL, kneeL, legR, legR * 0.75f, 6, MidC, DeepC);
            Tube(l, kneeL, new Vector3(-0.13f, 0.03f, 0.30f), legR * 0.75f, legR * 0.55f, 6, MidC, DeepC);
            Tube(l, hipR, kneeR, legR, legR * 0.75f, 6, MidC, DeepC);
            Tube(l, kneeR, new Vector3(0.14f, 0.03f, -0.28f), legR * 0.75f, legR * 0.55f, 6, MidC, DeepC);
            BrailleLimb(d, hipL, kneeL, legR * 1.10f, BrSize * 0.90f, 3, p.cb, p.cb, p.seed);
            BrailleLimb(d, hipR, kneeR, legR * 1.10f, BrSize * 0.90f, 3, p.cb, p.cb, p.seed + 0.4f);

            Torso(d, l, hipY, shY, p.girth, MidC, p.ca, p.cb, p.core, BrSize * 0.85f, p.seed + 1f, p.chestRows);
            Head(d, l, new Vector3(0f, headY, 0f), 0.21f * p.girth, 0.22f * p.girth, 0.20f * p.girth, MidC, p.ca, p.cb, BrSize * 0.85f, p.seed + 2f, p.shine);
            Scarf(l, d, new Vector3(0.13f, shY - 0.02f, 0.02f), p.ca, p.cb, p.seed + 6f);

            for (int s = -1; s <= 1; s += 2)
            {
                float fwd = s < 0 ? 0.20f : -0.16f;
                Vector3 sh = new Vector3(s * 0.18f * p.girth, shY - 0.04f * h, 0f);
                Vector3 elb = new Vector3(s * 0.24f * p.girth, shY - 0.28f * h, fwd * 0.5f);
                Vector3 hand = new Vector3(s * 0.26f * p.girth, shY - 0.52f * h, fwd);
                Tube(l, sh, elb, armR, armR * 0.82f, 6, MidC, DeepC);
                Tube(l, elb, hand, armR * 0.82f, armR * 0.60f, 6, MidC, DeepC);
                BrailleLimb(d, sh, elb, armR * 1.10f, BrSize * 0.90f, 3, p.ca, p.cb, p.seed + 3f + s * 0.2f);
                d.Add(hand, p.core, BrSize * 0.80f, p.seed + 5f + s * 0.1f);
            }
        }
    }
}
