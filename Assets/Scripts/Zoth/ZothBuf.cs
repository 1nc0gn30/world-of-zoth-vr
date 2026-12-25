using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zoth
{
    // ---- additive line buffer: one merged MeshTopology.Lines mesh per zone ----
    public class LineBuf
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Color> c = new List<Color>();
        public int Verts { get { return v.Count; } }

        public void Add(Vector3 a, Vector3 b, Color col)
        {
            v.Add(a); v.Add(b);
            c.Add(col); c.Add(col);
        }

        public void Add(float ax, float ay, float az, float bx, float by, float bz, Color col)
        {
            Add(new Vector3(ax, ay, az), new Vector3(bx, by, bz), col);
        }

        public void AddFlat(List<float> f, Color col)
        {
            for (int i = 0; i + 5 < f.Count; i += 6) Add(f[i], f[i + 1], f[i + 2], f[i + 3], f[i + 4], f[i + 5], col);
        }

        public Mesh Build(string name)
        {
            var m = new Mesh();
            m.name = name;
            m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetColors(c);
            var idx = new int[v.Count];
            for (int i = 0; i < v.Count; i++) idx[i] = i;
            m.SetIndices(idx, MeshTopology.Lines, 0, true);
            m.RecalculateBounds();
            return m;
        }
    }

    // ---- additive billboard dots: 4 verts per dot, quad expanded in the vertex shader ----
    public class DotBuf
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Color> c = new List<Color>();
        readonly List<Vector2> uv0 = new List<Vector2>();
        readonly List<Vector2> uv1 = new List<Vector2>();
        readonly List<int> idx = new List<int>();
        public int Count { get { return v.Count; } }

        public void Add(Vector3 p, Color col, float size, float seed)
        {
            int b = v.Count;
            for (int k = 0; k < 4; k++) { v.Add(p); c.Add(col); }
            uv0.Add(new Vector2(-1f, -1f));
            uv0.Add(new Vector2(1f, -1f));
            uv0.Add(new Vector2(1f, 1f));
            uv0.Add(new Vector2(-1f, 1f));
            var s = new Vector2(size, seed);
            for (int k = 0; k < 4; k++) uv1.Add(s);
            idx.Add(b); idx.Add(b + 1); idx.Add(b + 2);
            idx.Add(b); idx.Add(b + 2); idx.Add(b + 3);
        }

        public void Add(float x, float y, float z, Color col, float size, float seed) { Add(new Vector3(x, y, z), col, size, seed); }

        public Mesh Build(string name)
        {
            var m = new Mesh();
            m.name = name;
            m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetColors(c);
            m.SetUVs(0, uv0);
            m.SetUVs(1, uv1);
            m.SetTriangles(idx, 0, true);
            m.RecalculateBounds();
            return m;
        }
    }

    // ---- opaque surface buffer: terrain sheets + building volumes ----
    public class SolidBuf
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<int> idx = new List<int>();
        public int Verts { get { return v.Count; } }

        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            idx.Add(i); idx.Add(i + 2); idx.Add(i + 1);
            idx.Add(i); idx.Add(i + 3); idx.Add(i + 2);
        }

        public void AddBox(Vector3 ctr, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3 p000 = ctr + new Vector3(-h.x, -h.y, -h.z);
            Vector3 p100 = ctr + new Vector3(h.x, -h.y, -h.z);
            Vector3 p110 = ctr + new Vector3(h.x, h.y, -h.z);
            Vector3 p010 = ctr + new Vector3(-h.x, h.y, -h.z);
            Vector3 p001 = ctr + new Vector3(-h.x, -h.y, h.z);
            Vector3 p101 = ctr + new Vector3(h.x, -h.y, h.z);
            Vector3 p111 = ctr + new Vector3(h.x, h.y, h.z);
            Vector3 p011 = ctr + new Vector3(-h.x, h.y, h.z);
            AddQuad(p001, p101, p111, p011); // +Z
            AddQuad(p100, p000, p010, p110); // -Z
            AddQuad(p101, p100, p110, p111); // +X
            AddQuad(p000, p001, p011, p010); // -X
            AddQuad(p010, p011, p111, p110); // +Y
            AddQuad(p000, p100, p101, p001); // -Y
        }

        public Mesh Build(string name)
        {
            var m = new Mesh();
            m.name = name;
            m.indexFormat = IndexFormat.UInt32;
            m.SetVertices(v);
            m.SetTriangles(idx, 0, true);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    // ---- shader-backed materials ----
    public static class ZothMat
    {
        static Shader shLattice, shDot, shSolid, shVig;
        static Shader Find(ref Shader cache, string name)
        {
            if (cache == null) cache = Shader.Find(name);
            if (cache == null) Debug.LogError("[Zoth] shader missing: " + name);
            return cache;
        }

        public static Shader Lattice { get { return Find(ref shLattice, "Zoth/Lattice"); } }
        public static Shader Dot { get { return Find(ref shDot, "Zoth/Dot"); } }
        public static Shader Solid { get { return Find(ref shSolid, "Zoth/Solid"); } }
        public static Shader Vignette { get { return Find(ref shVig, "Zoth/Vignette"); } }

        public static Material Lines(string name, Color tint, float intensity, float fogNear, float fogFar, float twinkle)
        {
            var m = new Material(Lattice);
            m.name = name;
            m.SetColor("_Tint", tint);
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_FogNear", fogNear);
            m.SetFloat("_FogFar", fogFar);
            m.SetFloat("_Twinkle", twinkle);
            return m;
        }

        public static Material Dots(string name, float intensity, float fogNear, float fogFar, float twinkle)
        {
            var m = new Material(Dot);
            m.name = name;
            m.SetFloat("_Intensity", intensity);
            m.SetFloat("_FogNear", fogNear);
            m.SetFloat("_FogFar", fogFar);
            m.SetFloat("_Twinkle", twinkle);
            return m;
        }

        public static Material Surfaces(string name, Color accent, float fogNear, float fogFar)
        {
            var m = new Material(Solid);
            m.name = name;
            m.SetColor("_Accent", accent);
            m.SetFloat("_FogNear", fogNear);
            m.SetFloat("_FogFar", fogFar);
            return m;
        }
    }
}
