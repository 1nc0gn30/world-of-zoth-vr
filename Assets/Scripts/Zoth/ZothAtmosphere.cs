using System.Collections.Generic;
using UnityEngine;

namespace Zoth
{
    // =====================================================================
    // ZothAtmosphere — Procedural Cyber-Celestial Sky Dome, Perimeter
    // Skybeams, and 3D Drifting Parallax Embers for Quest 3S (72 FPS).
    //
    // Zero new shaders: reuses Zoth/Lattice + Zoth/Dot so stereo instancing
    // is guaranteed. Zero per-frame allocations.
    // =====================================================================
    public class ZothAtmosphere : MonoBehaviour
    {
        public static ZothAtmosphere I;

        Transform skyRoot;
        Transform ringA, ringB;
        Transform moteRoot;
        Material skyLineMat, skyDotMat, moteMat;
        int cachedTheme = -1;

        public static ZothAtmosphere Attach(Transform parent)
        {
            if (I != null) return I;
            var go = new GameObject("ZothAtmosphere");
            if (parent != null) go.transform.SetParent(parent, false);
            I = go.AddComponent<ZothAtmosphere>();
            return I;
        }

        void Awake()
        {
            I = this;
            BuildSkyDome();
            BuildAmbientMotes();
        }

        void BuildSkyDome()
        {
            skyRoot = new GameObject("SkyDome").transform;
            skyRoot.SetParent(transform, false);

            skyLineMat = ZothMat.Lines("sky.lines", ZothPal.Accent, 0.42f, 40f, 380f, 0.22f);
            skyLineMat.SetFloat("_NearMin", 2f);
            skyLineMat.SetFloat("_NearFull", 8f);

            skyDotMat = ZothMat.Dots("sky.stars", 0.95f, 30f, 420f, 0.55f);
            skyDotMat.SetFloat("_NearMin", 2f);
            skyDotMat.SetFloat("_NearFull", 8f);
            skyDotMat.SetFloat("_SizeCap", 0.04f);

            // 1. Horizon lattice & celestial meridian dome + vertical cyber-skybeams
            var lb = new LineBuf();
            var db = new DotBuf();
            var rng = new ZothRng(77031);

            Color gold = ZothPal.GD;
            Color dimGold = ZothPal.DG;
            Color cyan = new Color(0.18f, 0.85f, 0.96f, 1f);

            // Distant horizon rings at 140m radius
            var ring = new List<float>();
            ZothGeo.Ring(ring, 0f, 2.5f, 0f, 140f, 64, 1, 'y');
            lb.AddFlat(ring, dimGold);
            ring.Clear();
            ZothGeo.Ring(ring, 0f, 18f, 0f, 138f, 48, 2, 'y');
            lb.AddFlat(ring, ZothPal.Scale(dimGold, 0.55f));

            // 12 towering perimeter skybeams reaching into the zenith
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f + 0.18f;
                float r = 118f + (i % 3) * 14f;
                float x = Mathf.Cos(a) * r;
                float z = Mathf.Sin(a) * r;
                float h = 75f + (i % 4) * 28f;
                Color bc = (i % 3 == 0) ? cyan : gold;
                lb.Add(x, 0f, z, x, h, z, ZothPal.Scale(bc, 0.65f));
                lb.Add(x + 0.6f, 0f, z, x + 0.6f, h * 0.72f, z, ZothPal.Scale(bc, 0.35f));
                db.Add(x, h, z, bc, 16f, rng.Next());
            }

            // Starfield canopy (320 crisp stars + constellation nodes)
            for (int i = 0; i < 320; i++)
            {
                float u = rng.Next();
                float v = rng.Next();
                float theta = u * Mathf.PI * 2f;
                float phi = Mathf.Acos(0.08f + 0.92f * v); // upper hemisphere only
                float rad = 160f + rng.Next() * 60f;
                float sx = rad * Mathf.Sin(phi) * Mathf.Cos(theta);
                float sy = rad * Mathf.Cos(phi);
                float sz = rad * Mathf.Sin(phi) * Mathf.Sin(theta);
                Color sc = rng.Next() > 0.82f ? cyan : (rng.Next() > 0.35f ? gold : ZothPal.BONE);
                float szDot = 5f + rng.Next() * 9f;
                db.Add(sx, sy, sz, sc, szDot, rng.Next());
            }

            AddMesh(skyRoot, "skyLines", lb.Build("skyLines"), skyLineMat);
            AddMesh(skyRoot, "skyStars", db.Build("skyStars"), skyDotMat);

            // 2. Twin rotating celestial astrolabe rings high overhead
            ringA = BuildCelestialRing("celestialRingA", 92f, 44f, 48, gold, 18f);
            ringB = BuildCelestialRing("celestialRingB", 68f, 56f, 36, cyan, -24f);
        }

        Transform BuildCelestialRing(string name, float radius, float height, int segs, Color col, float tiltDeg)
        {
            var go = new GameObject(name);
            go.transform.SetParent(skyRoot, false);
            go.transform.localPosition = new Vector3(0f, height, 0f);
            go.transform.localRotation = Quaternion.Euler(tiltDeg, 0f, tiltDeg * 0.5f);

            var lb = new LineBuf();
            var ring = new List<float>();
            ZothGeo.Ring(ring, 0f, 0f, 0f, radius, segs, 1, 'y');
            lb.AddFlat(ring, ZothPal.Scale(col, 0.55f));
            ring.Clear();
            ZothGeo.Ring(ring, 0f, 0f, 0f, radius * 0.92f, segs, 2, 'y');
            lb.AddFlat(ring, ZothPal.Scale(col, 0.30f));

            AddMesh(go.transform, "mesh", lb.Build(name), skyLineMat);
            return go.transform;
        }

        // 3D floating data-motes around the player for rich stereoscopic depth parallax
        void BuildAmbientMotes()
        {
            moteRoot = new GameObject("AmbientMotes").transform;
            moteRoot.SetParent(transform, false);

            moteMat = ZothMat.Dots("mote.dots", 0.78f, 1.5f, 26f, 0.65f);
            moteMat.SetFloat("_NearMin", 0.55f);
            moteMat.SetFloat("_NearFull", 1.4f);
            moteMat.SetFloat("_SizeCap", 0.025f);

            var db = new DotBuf();
            var rng = new ZothRng(99107);
            Color gold = ZothPal.GD;
            Color cyan = new Color(0.18f, 0.85f, 0.96f, 1f);

            for (int i = 0; i < 160; i++)
            {
                float a = rng.Next() * Mathf.PI * 2f;
                float r = 2.2f + rng.Next() * 19f;
                float y = 0.4f + rng.Next() * 8.5f;
                Color c = rng.Next() > 0.72f ? cyan : gold;
                db.Add(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r, ZothPal.Scale(c, 0.75f), 2.8f + rng.Next() * 3.4f, rng.Next());
            }
            AddMesh(moteRoot, "motes", db.Build("ambientMotes"), moteMat);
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

        void LateUpdate()
        {
            var rt = ZothRuntime.I;
            if (rt == null) return;

            if (cachedTheme != ZothPal.ThemeIndex)
            {
                cachedTheme = ZothPal.ThemeIndex;
                if (skyLineMat != null) skyLineMat.SetColor("_Tint", ZothPal.Accent);
            }

            Vector3 anchor = rt.head != null ? rt.head.position : (rt.rig != null ? rt.rig.position : Vector3.zero);
            if (skyRoot != null)
                skyRoot.position = new Vector3(anchor.x, anchor.y - 1.6f, anchor.z);

            float t = ZothPlayer.WorldTime > 0.001f ? ZothPlayer.WorldTime : Time.time;
            if (ringA != null) ringA.localRotation = Quaternion.Euler(16f, t * 2.2f, 8f);
            if (ringB != null) ringB.localRotation = Quaternion.Euler(-22f, -t * 3.1f, -11f);

            if (moteRoot != null)
            {
                float driftY = Mathf.Sin(t * 0.45f) * 0.45f;
                moteRoot.position = new Vector3(anchor.x, anchor.y - 1.5f + driftY, anchor.z);
                moteRoot.rotation = Quaternion.Euler(0f, t * 2.6f, 0f);
            }
        }
    }
}
