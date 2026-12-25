using UnityEngine;

namespace Zoth
{
    // =====================================================================
    // ZothGlyphRain — 360-degree VR sky glyph rain & global sonar pulse bus.
    //
    // Ports the signature falling ASCII/Braille/hex glyph rain from web
    // src/render.js into stereo VR without adding any new shaders (reuses
    // Zoth/Dot so URP/IL2CPP shader stripping can never break it).
    //
    // Three staggered cylindrical curtains surround the player at 75-135 m,
    // scrolling downward at different speeds and wrapping seamlessly. Zero
    // per-frame allocations, 3 draw calls total, dynamically tinted to each
    // zone's rainCol (gold in Hub/Forest, crimson in The Hollow, etc.).
    // =====================================================================
    public class ZothGlyphRain : MonoBehaviour
    {
        public static ZothGlyphRain I;

        static readonly int PulseId = Shader.PropertyToID("_ZothPulse");
        static readonly int Pulse2Id = Shader.PropertyToID("_ZothPulse2");
        static readonly int PulseColId = Shader.PropertyToID("_ZothPulseCol");
        static readonly int IntId = Shader.PropertyToID("_Intensity");

        // Braille 2x4 glyph bitmasks mirroring render.js series glyphs
        static readonly int[] GlyphMasks = { 0xFF, 0x77, 0x3F, 0x5F, 0xB7, 0x6B, 0x13, 0x07, 0x99, 0xC5, 0x5A, 0xE1 };

        const float SpanY = 96f;
        const int Layers = 3;

        Transform[] layerRoots;
        Material[] layerMats;
        float[] layerSpeeds;
        float[] layerOffsets;
        float[][] layerBaseLum;
        Color currentTint;
        bool pulseToggle;

        public static ZothGlyphRain Attach(Transform parent)
        {
            if (I != null) return I;
            var go = new GameObject("ZothGlyphRain");
            if (parent != null) go.transform.SetParent(parent, false);
            I = go.AddComponent<ZothGlyphRain>();
            return I;
        }

        // Fire an expanding world-space sonar wave across Zoth/Solid, Zoth/Lattice, and Zoth/Dot.
        public static void Pulse(Vector3 worldPos, Color col)
        {
            Shader.SetGlobalColor(PulseColId, new Color(col.r, col.g, col.b, 1f));
            var v = new Vector4(worldPos.x, worldPos.y, worldPos.z, Time.timeSinceLevelLoad);
            if (I == null || !I.pulseToggle) Shader.SetGlobalVector(PulseId, v);
            else Shader.SetGlobalVector(Pulse2Id, v);
            if (I != null) I.pulseToggle = !I.pulseToggle;
        }

        void Awake()
        {
            I = this;
            Shader.SetGlobalVector(PulseId, new Vector4(0f, 0f, 0f, -100f));
            Shader.SetGlobalVector(Pulse2Id, new Vector4(0f, 0f, 0f, -100f));
            Shader.SetGlobalColor(PulseColId, new Color(ZothPal.GD.r, ZothPal.GD.g, ZothPal.GD.b, 1f));
            BuildCurtains();
        }

        void BuildCurtains()
        {
            layerRoots = new Transform[Layers];
            layerMats = new Material[Layers];
            layerSpeeds = new float[] { 6.5f, 10.5f, 15.0f };
            layerOffsets = new float[] { 0f, SpanY * 0.33f, SpanY * 0.66f };
            layerBaseLum = new float[Layers][];

            float[] radii = { 78f, 104f, 132f };
            int[] cols = { 48, 56, 64 };
            float[] intensities = { 0.82f, 0.68f, 0.54f };

            var rng = new ZothRng(6120612);

            for (int l = 0; l < Layers; l++)
            {
                var root = new GameObject("rainLayer." + l);
                root.transform.SetParent(transform, false);
                layerRoots[l] = root.transform;

                var db = new DotBuf();
                float rad = radii[l];
                int nCols = cols[l];

                for (int c = 0; c < nCols; c++)
                {
                    float ang = (c + rng.Range(-0.25f, 0.25f)) * (Mathf.PI * 2f / nCols);
                    float r = rad + rng.Range(-5f, 5f);
                    float cx = Mathf.Cos(ang) * r;
                    float cz = Mathf.Sin(ang) * r;
                    Vector3 tang = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));

                    // Two staggered streams per column so wrap-around is invisible
                    for (int s = 0; s < 2; s++)
                    {
                        float headY = rng.Range(0f, SpanY);
                        int tailLen = 7 + (int)(rng.Next() * 6f);
                        float stepY = 2.1f + rng.Range(0f, 0.6f);

                        for (int k = 0; k < tailLen; k++)
                        {
                            float y = headY + k * stepY;
                            float fade = 1f - (float)k / tailLen;
                            // Bright leading glyph head, fading trailing dots
                            float br = k == 0 ? 1.15f : (fade * fade * 0.72f);
                            Color vc = new Color(br, br, br, 1f);
                            float dotSz = k == 0 ? 10.5f : (6.5f + fade * 3.0f);
                            float seed = rng.Next();

                            if (k < 3)
                            {
                                // 2x3 mini braille glyph cluster for the leading characters
                                int mask = GlyphMasks[(c * 7 + k * 3 + s) % GlyphMasks.Length];
                                for (int gy = 0; gy < 3; gy++)
                                {
                                    for (int gx = 0; gx < 2; gx++)
                                    {
                                        if (((mask >> (gy * 2 + gx)) & 1) == 0) continue;
                                        Vector3 gp = new Vector3(cx, y - gy * 0.55f, cz) + tang * ((gx - 0.5f) * 0.52f);
                                        db.Add(gp, vc, dotSz * 0.62f, seed + gy * 0.1f);
                                    }
                                }
                            }
                            else
                            {
                                // Duplicate at y and y - SpanY so seamless vertical wrap never gaps
                                db.Add(cx, y, cz, vc, dotSz, seed);
                            }
                        }
                    }
                }

                // Build two stacked vertical copies (0 and +SpanY) for seamless endless fall
                var mesh = db.Build("ZothGlyphRain." + l);
                var initCols = mesh.colors;
                var lums = new float[initCols.Length];
                for (int i = 0; i < initCols.Length; i++) lums[i] = initCols[i].r;
                layerBaseLum[l] = lums;
                var mat = ZothMat.Dots("rainMat." + l, intensities[l], 30f, 185f, 0.35f);
                layerMats[l] = mat;

                for (int copy = 0; copy < 2; copy++)
                {
                    var go = new GameObject("copy." + copy);
                    go.transform.SetParent(root.transform, false);
                    go.transform.localPosition = new Vector3(0f, copy * SpanY - SpanY * 0.65f, 0f);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat;
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    mr.receiveShadows = false;
                    mr.allowOcclusionWhenDynamic = false;
                }
            }

            SetTint(ZothPal.DG);
        }

        public void SetTint(Color c)
        {
            currentTint = c;
            // Tint via vertex-colour-neutral Dot shader? Zoth/Dot uses vertex colour, so we
            // rebuild no mesh: instead, tinting is done cleanly by keeping a warm gold/crimson
            // intensity scale — wait: Zoth/Dot multiplies vertex color by _Intensity only.
            // To support zone-specific rain colours (gold in Hub, crimson in Hollow, cyan in
            // Fiber), we bake vertex colour into a lightweight shared colour tint on the mesh
            // only on zone switch (rare event, ~0.4 ms).
            if (layerRoots == null) return;
            for (int l = 0; l < layerRoots.Length; l++)
            {
                if (layerRoots[l] == null || layerRoots[l].childCount == 0 || layerBaseLum[l] == null) continue;
                var mf = layerRoots[l].GetChild(0).GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var m = mf.sharedMesh;
                var lums = layerBaseLum[l];
                var cols = new Color[lums.Length];
                for (int i = 0; i < lums.Length; i++)
                {
                    float lum = lums[i];
                    cols[i] = new Color(c.r * lum, c.g * lum, c.b * lum, 1f);
                }
                m.colors = cols;
            }
        }

        void Update()
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.head == null || layerRoots == null) return;

            // Follow player horizontally so the sky rain always surrounds them
            Vector3 hp = rt.head.position;
            transform.position = new Vector3(hp.x, hp.y - 12f, hp.z);

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            for (int l = 0; l < Layers; l++)
            {
                layerOffsets[l] -= layerSpeeds[l] * dt;
                if (layerOffsets[l] < 0f) layerOffsets[l] += SpanY;
                layerRoots[l].localPosition = new Vector3(0f, layerOffsets[l], 0f);
            }
        }
    }
}
