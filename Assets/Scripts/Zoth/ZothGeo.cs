using System.Collections.Generic;
using UnityEngine;

namespace Zoth
{
    // Collision primitive: either a circle (trees, relays, pylons) or an axis-aligned
    // box (buildings), matching the web build's zone.col entries.
    public struct ZothCollider
    {
        public bool circle;
        public float cx, cz, r;
        public float x0, z0, x1, z1;
        public float height;

        public static ZothCollider Circle(float x, float z, float r, float h = 12f)
        {
            ZothCollider c = new ZothCollider();
            c.circle = true; c.cx = x; c.cz = z; c.r = r; c.height = h;
            return c;
        }

        public static ZothCollider Box(float x0, float z0, float x1, float z1, float h = 16f)
        {
            ZothCollider c = new ZothCollider();
            c.circle = false; c.x0 = x0; c.z0 = z0; c.x1 = x1; c.z1 = z1; c.height = h;
            return c;
        }
    }

    // Everything one zone needs while it is being generated.
    public class ZothBrush
    {
        public LineBuf lines = new LineBuf();
        public DotBuf dots = new DotBuf();
        public SolidBuf solid = new SolidBuf();
        public List<System.Action<float>> anim = new List<System.Action<float>>();
        public List<ZothCollider> col = new List<ZothCollider>();
        public ZothRng R;
    }

    // Ports geo.js: lattice grids, dot planes, wire boxes, L-system trees, rings, trusses.
    public static class ZothGeo
    {
        static void Push(List<float> a, float x0, float y0, float z0, float x1, float y1, float z1)
        {
            a.Add(x0); a.Add(y0); a.Add(z0); a.Add(x1); a.Add(y1); a.Add(z1);
        }

        // ---- terrain sheet only (large dark ground under everything) ----
        public static void GroundPlane(ZothBrush b, float size, System.Func<float, float, float> hf, float cell)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(size / cell), 4, 64);
            float x0 = -size * 0.5f, z0 = -size * 0.5f;
            for (int iz = 0; iz < n; iz++)
            {
                for (int ix = 0; ix < n; ix++)
                {
                    float ax = x0 + size * (ix / (float)n), bx = x0 + size * ((ix + 1) / (float)n);
                    float az = z0 + size * (iz / (float)n), bz = z0 + size * ((iz + 1) / (float)n);
                    b.solid.AddQuad(
                        new Vector3(ax, hf(ax, az) - 0.03f, az),
                        new Vector3(ax, hf(ax, bz) - 0.03f, bz),
                        new Vector3(bx, hf(bx, bz) - 0.03f, bz),
                        new Vector3(bx, hf(bx, az) - 0.03f, az));
                }
            }
        }

        // ---- lattice grid lines + terrain sheet beneath them ----
        public static void Grid(ZothBrush b, float x0, float x1, float z0, float z1, float step,
                               System.Func<float, float, float> hf, Color col, float sub)
        {
            float ds = step / Mathf.Max(1f, sub);
            for (float x = x0; x <= x1 + 1e-4f; x += step)
                for (float z = z0; z < z1 - 1e-4f; z += ds)
                    b.lines.Add(x, hf(x, z), z, x, hf(x, z + ds), z + ds, col);
            for (float z = z0; z <= z1 + 1e-4f; z += step)
                for (float x = x0; x < x1 - 1e-4f; x += ds)
                    b.lines.Add(x, hf(x, z), z, x + ds, hf(x + ds, z), z, col);

            int nx = Mathf.Clamp(Mathf.RoundToInt((x1 - x0) / step), 4, 48);
            int nz = Mathf.Clamp(Mathf.RoundToInt((z1 - z0) / step), 4, 48);
            for (int iz = 0; iz < nz; iz++)
            {
                for (int ix = 0; ix < nx; ix++)
                {
                    float ax = x0 + (x1 - x0) * (ix / (float)nx), bx = x0 + (x1 - x0) * ((ix + 1) / (float)nx);
                    float az = z0 + (z1 - z0) * (iz / (float)nz), bz = z0 + (z1 - z0) * ((iz + 1) / (float)nz);
                    b.solid.AddQuad(
                        new Vector3(ax, hf(ax, az) - 0.03f, az),
                        new Vector3(ax, hf(ax, bz) - 0.03f, bz),
                        new Vector3(bx, hf(bx, bz) - 0.03f, bz),
                        new Vector3(bx, hf(bx, az) - 0.03f, az));
                }
            }
        }

        public static void DotPlane(ZothBrush b, float x0, float x1, float z0, float z1, float step,
                                   System.Func<float, float, float> hf, Color col, float size, float yoff)
        {
            for (float x = x0; x <= x1 + 1e-4f; x += step)
                for (float z = z0; z <= z1 + 1e-4f; z += step)
                    b.dots.Add(x, hf(x, z) + yoff, z, col, size, b.R.Next());
        }

        // ---- wire box, matching geo.js boxEdges(): x/z are centre, y is the base ----
        static readonly int[] BOXE = new int[]
        {
            0,0,0, 1,0,0,  1,0,0, 1,0,1,  1,0,1, 0,0,1,  0,0,1, 0,0,0,
            0,1,0, 1,1,0,  1,1,0, 1,1,1,  1,1,1, 0,1,1,  0,1,1, 0,1,0,
            0,0,0, 0,1,0,  1,0,0, 1,1,0,  1,0,1, 1,1,1,  0,0,1, 0,1,1,
        };

        public static void BoxEdges(LineBuf l, float x, float y, float z, float w, float h, float d, Color col)
        {
            for (int i = 0; i + 5 < BOXE.Length; i += 6)
                l.Add(x + (BOXE[i] - 0.5f) * w, y + BOXE[i + 1] * h, z + (BOXE[i + 2] - 0.5f) * d,
                      x + (BOXE[i + 3] - 0.5f) * w, y + BOXE[i + 4] * h, z + (BOXE[i + 5] - 0.5f) * d, col);
        }

        public static void Building(ZothBrush b, float x, float z, float w, float d, float h, ZothRng R,
                                    Color edge, Color band, Color win)
        {
            b.solid.AddBox(new Vector3(x, h * 0.5f, z), new Vector3(w * 0.98f, h * 0.995f, d * 0.98f));
            // Register exact building footprint + roof height so every skyscraper is climbable & standable on top!
            b.col.Add(ZothCollider.Box(x - w * 0.5f, z - d * 0.5f, x + w * 0.5f, z + d * 0.5f, h));
            BoxEdges(b.lines, x, 0f, z, w, h, d, edge);

            for (float y = 2.6f; y < h - 0.5f; y += 2.6f)
            {
                if (R.Next() < 0.5f) continue;
                BoxEdges(b.lines, x, y, z, w * 1.001f, 0f, d * 1.001f, band);
            }

            int fx = Mathf.Max(1, Mathf.FloorToInt(w / 1.1f));
            int fz = Mathf.Max(1, Mathf.FloorToInt(d / 1.1f));
            for (float y = 1.2f; y < h - 0.6f; y += 1.3f)
            {
                for (int i = 0; i < fx; i++)
                {
                    float px = x - w * 0.5f + (i + 0.5f) * w / fx;
                    if (R.Next() < 0.35f) b.dots.Add(px, y, z + d * 0.5f + 0.03f, win, 1.3f, R.Next());
                    if (R.Next() < 0.35f) b.dots.Add(px, y, z - d * 0.5f - 0.03f, win, 1.3f, R.Next());
                }
                for (int i = 0; i < fz; i++)
                {
                    float pz = z - d * 0.5f + (i + 0.5f) * d / fz;
                    if (R.Next() < 0.35f) b.dots.Add(x + w * 0.5f + 0.03f, y, pz, win, 1.3f, R.Next());
                    if (R.Next() < 0.35f) b.dots.Add(x - w * 0.5f - 0.03f, y, pz, win, 1.3f, R.Next());
                }
            }
        }

        // ---- dashed ring ----
        public static void Ring(List<float> a, float cx, float cy, float cz, float r, int n, int dash, char ax)
        {
            for (int i = 0; i < n; i++)
            {
                if (dash > 1 && i % dash != 0) continue;
                float t0 = i / (float)n * Mathf.PI * 2f, t1 = (i + 1) / (float)n * Mathf.PI * 2f;
                if (ax == 'y') Push(a, cx + Mathf.Cos(t0) * r, cy, cz + Mathf.Sin(t0) * r, cx + Mathf.Cos(t1) * r, cy, cz + Mathf.Sin(t1) * r);
                else if (ax == 'z') Push(a, cx + Mathf.Cos(t0) * r, cy + Mathf.Sin(t0) * r, cz, cx + Mathf.Cos(t1) * r, cy + Mathf.Sin(t1) * r, cz);
                else Push(a, cx, cy + Mathf.Sin(t0) * r, cz + Mathf.Cos(t0) * r, cx, cy + Mathf.Sin(t1) * r, cz + Mathf.Cos(t1) * r);
            }
        }

        // ---- lattice truss tower (relays, pylons) ----
        public static void Truss(List<float> a, float x, float z, float h, float r0, float r1, int levels, int sides)
        {
            for (int l = 0; l < levels; l++)
            {
                float y0 = l / (float)levels * h, y1 = (l + 1) / (float)levels * h;
                float ra = r0 + (r1 - r0) * l / levels, rb = r0 + (r1 - r0) * (l + 1) / levels;
                for (int s = 0; s < sides; s++)
                {
                    float t0 = s / (float)sides * Mathf.PI * 2f + Mathf.PI / 4f;
                    float t1 = (s + 1) / (float)sides * Mathf.PI * 2f + Mathf.PI / 4f;
                    float ax = x + Mathf.Cos(t0) * ra, az = z + Mathf.Sin(t0) * ra;
                    float bx = x + Mathf.Cos(t1) * ra, bz = z + Mathf.Sin(t1) * ra;
                    float cx2 = x + Mathf.Cos(t0) * rb, cz2 = z + Mathf.Sin(t0) * rb;
                    float dx2 = x + Mathf.Cos(t1) * rb, dz2 = z + Mathf.Sin(t1) * rb;
                    Push(a, ax, y0, az, cx2, y1, cz2);
                    Push(a, ax, y0, az, bx, y0, bz);
                    Push(a, ax, y0, az, dx2, y1, dz2);
                    Push(a, bx, y0, bz, cx2, y1, cz2);
                }
            }
        }

        // ---- L-system-ish branching tree: segments + leaf points ----
        public static void Tree(ZothBrush b, LineBuf l, DotBuf d, float x, float y, float z, ZothRng R,
                                float size, Color trunk, Color leaf, int leafPerTip)
        {
            Branch(b, l, d, x, y, z, 0f, 1f, 0f, 1.6f * size, 4, R, size, trunk, leaf, leafPerTip);
        }

        static void Branch(ZothBrush b, LineBuf l, DotBuf d, float px, float py, float pz,
                           float dx, float dy, float dz, float len, int depth, ZothRng R,
                           float size, Color trunk, Color leaf, int leafPerTip)
        {
            float nx = px + dx * len, ny = py + dy * len, nz = pz + dz * len;
            l.Add(px, py, pz, nx, ny, nz, trunk);
            if (depth <= 0 || len < 0.25f)
            {
                for (int i = 0; i < leafPerTip; i++)
                    d.Add(nx + (R.Next() - 0.5f) * 0.9f * size, ny + (R.Next() - 0.3f) * 0.7f * size,
                          nz + (R.Next() - 0.5f) * 0.9f * size, leaf, 1.5f, R.Next());
                return;
            }
            int n = depth > 2 ? 3 : 2;
            for (int i = 0; i < n; i++)
            {
                float ang = R.Next() * Mathf.PI * 2f, spread = 0.45f + R.Next() * 0.35f;
                float ddx = dx + Mathf.Cos(ang) * spread, ddy = dy + 0.15f, ddz = dz + Mathf.Sin(ang) * spread;
                float nl = Mathf.Sqrt(ddx * ddx + ddy * ddy + ddz * ddz);
                if (nl < 1e-5f) nl = 1e-5f;
                Branch(b, l, d, nx, ny, nz, ddx / nl, ddy / nl, ddz / nl, len * (0.62f + R.Next() * 0.15f),
                       depth - 1, R, size, trunk, leaf, leafPerTip);
            }
        }

        public static void SphereCloud(List<Vector3> a, float cx, float cy, float cz, float r, int n, ZothRng R)
        {
            for (int i = 0; i < n; i++)
            {
                float u = R.Next() * 2f - 1f, t = R.Next() * Mathf.PI * 2f, s = Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                a.Add(new Vector3(cx + s * Mathf.Cos(t) * r, cy + u * r, cz + s * Mathf.Sin(t) * r));
            }
        }

        // ---- lattice archway gate ----
        public static void Portal(ZothBrush b, float x, float z, float rot, Color col)
        {
            Quaternion q = Quaternion.Euler(0f, rot * Mathf.Rad2Deg, 0f);
            System.Action<float, float, float, float, float, float> seg = (ax, ay, az, bx, by, bz) =>
            {
                Vector3 a = q * new Vector3(ax, ay, az) + new Vector3(x, 0f, z);
                Vector3 c = q * new Vector3(bx, by, bz) + new Vector3(x, 0f, z);
                b.lines.Add(a, c, col);
            };

            float w = 3.2f, h = 5f;
            for (int i = 0; i < 8; i++)
            {
                float t0 = i / 8f * Mathf.PI, t1 = (i + 1) / 8f * Mathf.PI;
                seg(Mathf.Cos(t0) * w, h - 1.5f + Mathf.Sin(t0) * 1.5f, 0f,
                    Mathf.Cos(t1) * w, h - 1.5f + Mathf.Sin(t1) * 1.5f, 0f);
            }
            seg(-w, 0f, 0f, -w, h - 1.5f, 0f);
            seg(w, 0f, 0f, w, h - 1.5f, 0f);
            for (float y = 0f; y < h - 1.5f; y += 0.8f)
            {
                seg(-w - 0.3f, y, 0f, -w + 0.3f, y + 0.4f, 0f);
                seg(w - 0.3f, y, 0f, w + 0.3f, y + 0.4f, 0f);
            }

            for (int i = 0; i < 220; i++)
            {
                float sx = (Random.value - 0.5f) * w * 2f;
                float sy = Random.value * (h - 1.5f);
                Vector3 p = q * new Vector3(sx, sy, 0f) + new Vector3(x, 0f, z);
                b.dots.Add(p, col, 1.5f, Random.value);
            }
        }

        // ---- braille star / moon disc: a dense random disc of dots ----
        public static void Disc(ZothBrush b, float cx, float cy, float cz, float r, int n, Color col, float size, float holeR, Vector2 hole)
        {
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * Mathf.PI * 2f, rr = Mathf.Sqrt(Random.value) * r;
                float px = Mathf.Cos(a) * rr, py = Mathf.Sin(a) * rr;
                if (Mathf.Sqrt((px - hole.x) * (px - hole.x) + (py - hole.y) * (py - hole.y)) < holeR) continue;
                b.dots.Add(cx + px, cy + py, cz, col, size, Random.value);
            }
        }

        // ---- sky dome of stars ----
        public static void StarField(ZothBrush b, int n, float radius, Color col)
        {
            for (int i = 0; i < n; i++)
            {
                float u = Random.value * 0.92f + 0.06f;       // keep clear of the ground plane
                float a = Random.value * Mathf.PI * 2f;
                float y = u * radius, rr = Mathf.Sqrt(Mathf.Max(0f, radius * radius - y * y));
                b.dots.Add(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr, col, 1.4f + Random.value * 1.3f, Random.value);
            }
        }
    }
}
