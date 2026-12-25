using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;

namespace Zoth
{
    // =========================================================================
    // ZothUI — Unified Quest 3S VR Ergonomic SDF Typography, HoloGlass Panel,
    // Tactile Button, 3D Progress Bar, and Cached PBR Material Toolkit (v8.0).
    //
    // Design Rules (Meta Quest 3S @ 1.45-1.65 m viewing distance):
    //   * All text uses TextMeshPro Signed Distance Field (LiberationSans SDF)
    //     so every glyph is razor-sharp at any distance or stereo angle.
    //   * Zero Fit()-squashing! Every label lives inside an explicit RectTransform
    //     with automatic wrapping, generous padding, and high-contrast SDF outline.
    //   * Minimum readable cap height >= 3.2 cm at 1.5 m (~1.25 deg angular);
    //     body text ~4.2-4.8 cm (~1.7 deg); headers ~6.0-7.6 cm (~2.5 deg).
    //   * Player-adjustable global Text Scale (NORMAL / LARGE / XLARGE).
    // =========================================================================
    public static class ZothUI
    {
        const string PrefTextScale = "ZothV8_TextScaleIdx"; // 0=STANDARD(1.0), 1=LARGE(1.18), 2=XLARGE(1.34)
        const string PrefArmorStyle = "ZothV8_ArmorStyle";  // 0=Obsidian Gold, 1=Cyber Ronin, 2=Crimson Phantom, 3=Ivory Archon

        static TMP_FontAsset _tmpFont;
        static Material _tmpCrispMat;
        static Mesh _unitQuadXY;
        static readonly Dictionary<string, Mesh> _meshCache = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Texture2D> _portraitCache = new Dictionary<string, Texture2D>();

        static int _textScaleIdx = -1;
        static int _armorStyleIdx = -1;

        public static event Action OnTextScaleChanged;
        public static event Action<int> OnArmorStyleChanged;

        public struct ArmorPalette
        {
            public string name;
            public string desc;
            public Color armor;
            public Color trim;
            public Color glow;
            public Color coat;
            public float metallic;
            public float roughness;
        }

        public static readonly ArmorPalette[] ArmorStyles = new ArmorPalette[]
        {
            new ArmorPalette {
                name = "OBSIDIAN ALCHEMIST", desc = "Brushed carbon-titanium + molten gold conduits",
                armor = new Color(0.24f, 0.27f, 0.33f, 1f), trim = new Color(0.98f, 0.78f, 0.24f, 1f),
                glow = new Color(0.18f, 0.94f, 1.0f, 1f), coat = new Color(0.06f, 0.07f, 0.10f, 1f),
                metallic = 0.78f, roughness = 0.24f
            },
            new ArmorPalette {
                name = "CYBER-RONIN CYAN", desc = "Midnight cobalt weave + plasma cyan edge trim",
                armor = new Color(0.14f, 0.24f, 0.38f, 1f), trim = new Color(0.22f, 0.94f, 1.0f, 1f),
                glow = new Color(0.32f, 1.0f, 0.72f, 1f), coat = new Color(0.04f, 0.08f, 0.16f, 1f),
                metallic = 0.72f, roughness = 0.22f
            },
            new ArmorPalette {
                name = "CRIMSON PHANTOM", desc = "Mirrored obsidian-red shell + ember plasma veins",
                armor = new Color(0.26f, 0.10f, 0.12f, 1f), trim = new Color(1.0f, 0.26f, 0.20f, 1f),
                glow = new Color(1.0f, 0.56f, 0.14f, 1f), coat = new Color(0.10f, 0.03f, 0.04f, 1f),
                metallic = 0.82f, roughness = 0.20f
            },
            new ArmorPalette {
                name = "IVORY ARCHON", desc = "Porcelain-white ceramic plate + solar gold sigils",
                armor = new Color(0.84f, 0.82f, 0.78f, 1f), trim = new Color(0.98f, 0.76f, 0.20f, 1f),
                glow = new Color(1.0f, 0.88f, 0.42f, 1f), coat = new Color(0.22f, 0.24f, 0.30f, 1f),
                metallic = 0.45f, roughness = 0.26f
            },
        };

        public static int TextScaleIndex
        {
            get
            {
                if (_textScaleIdx < 0) _textScaleIdx = Mathf.Clamp(PlayerPrefs.GetInt(PrefTextScale, 1), 0, 2);
                return _textScaleIdx;
            }
        }

        public static float TextScaleMul
        {
            get
            {
                int idx = TextScaleIndex;
                if (idx == 0) return 0.92f;
                if (idx == 2) return 1.24f;
                return 1.08f; // Default LARGE — crisp & effortless in Quest 3S!
            }
        }

        public static string TextScaleLabel
        {
            get
            {
                int idx = TextScaleIndex;
                if (idx == 0) return "STANDARD";
                if (idx == 2) return "XLARGE";
                return "LARGE";
            }
        }

        public static void CycleTextScale()
        {
            _textScaleIdx = (TextScaleIndex + 1) % 3;
            PlayerPrefs.SetInt(PrefTextScale, _textScaleIdx);
            PlayerPrefs.Save();
            if (OnTextScaleChanged != null) OnTextScaleChanged();
        }

        public static int ArmorStyleIndex
        {
            get
            {
                if (_armorStyleIdx < 0) _armorStyleIdx = Mathf.Clamp(PlayerPrefs.GetInt(PrefArmorStyle, 0), 0, ArmorStyles.Length - 1);
                return _armorStyleIdx;
            }
        }

        public static ArmorPalette CurrentArmor { get { return ArmorStyles[ArmorStyleIndex]; } }

        public static void SetArmorStyle(int idx)
        {
            _armorStyleIdx = ((idx % ArmorStyles.Length) + ArmorStyles.Length) % ArmorStyles.Length;
            PlayerPrefs.SetInt(PrefArmorStyle, _armorStyleIdx);
            PlayerPrefs.Save();
            if (OnArmorStyleChanged != null) OnArmorStyleChanged(_armorStyleIdx);
        }

        // ---- Shared SDF Font Asset + High-Contrast Outlined Material ----
        public static TMP_FontAsset FontAsset
        {
            get
            {
                if (_tmpFont == null)
                {
                    _tmpFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
                    if (_tmpFont == null) _tmpFont = TMP_Settings.defaultFontAsset;
                }
                return _tmpFont;
            }
        }

        public static Material CrispTextMat
        {
            get
            {
                if (_tmpCrispMat == null && FontAsset != null && FontAsset.material != null)
                {
                    _tmpCrispMat = new Material(FontAsset.material);
                    _tmpCrispMat.name = "ZothUI_CrispSDF";
                    // Crisp dark outline + slight dilation so text pops off neon backgrounds
                    _tmpCrispMat.EnableKeyword("OUTLINE_ON");
                    if (_tmpCrispMat.HasProperty("_OutlineWidth")) _tmpCrispMat.SetFloat("_OutlineWidth", 0.14f);
                    if (_tmpCrispMat.HasProperty("_OutlineColor")) _tmpCrispMat.SetColor("_OutlineColor", new Color(0.02f, 0.03f, 0.06f, 0.92f));
                    if (_tmpCrispMat.HasProperty("_FaceDilate")) _tmpCrispMat.SetFloat("_FaceDilate", 0.06f);
                }
                return _tmpCrispMat;
            }
        }

        public static Mesh UnitQuadXY
        {
            get
            {
                if (_unitQuadXY == null)
                {
                    _unitQuadXY = new Mesh { name = "ZothUI_UnitQuadXY" };
                    _unitQuadXY.vertices = new[]
                    {
                        new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                        new Vector3(0.5f, 0.5f, 0f),   new Vector3(-0.5f, 0.5f, 0f)
                    };
                    _unitQuadXY.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
                    _unitQuadXY.uv = new[]
                    {
                        new Vector2(0f, 0f), new Vector2(1f, 0f),
                        new Vector2(1f, 1f), new Vector2(0f, 1f)
                    };
                    _unitQuadXY.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                    _unitQuadXY.RecalculateBounds();
                }
                return _unitQuadXY;
            }
        }

        // ---- World-Space Razor-Sharp SDF Text Factory ----
        public static TextMeshPro CreateText(
            Transform parent, string name, string text, Vector3 localPos,
            float rectW, float rectH, float fontSize, TextAlignmentOptions align,
            Color color, bool bold = false, bool autoSize = false, float minFont = 0.28f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;

            var tmp = go.AddComponent<TextMeshPro>();
            if (FontAsset != null) tmp.font = FontAsset;
            if (CrispTextMat != null) tmp.fontSharedMaterial = CrispTextMat;

            var rt = tmp.rectTransform;
            rt.sizeDelta = new Vector2(rectW, rectH);
            rt.pivot = new Vector2(0.5f, 0.5f);

            tmp.text = text ?? "";
            tmp.fontSize = fontSize;
            tmp.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            tmp.alignment = align;
            tmp.color = color;
            tmp.richText = true;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Overflow;
            tmp.lineSpacing = 8f;
            tmp.extraPadding = true;
            if (autoSize)
            {
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = minFont;
                tmp.fontSizeMax = fontSize;
            }

            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
                mr.allowOcclusionWhenDynamic = false;
                mr.sortingOrder = 10;
            }
            return tmp;
        }

        // ---- Translucent HoloGlass Panel Plate + Crisp Gold/Cyan Double Frame ----
        public static GameObject CreatePanel(
            Transform parent, string name, Vector3 localPos, float w, float h,
            Color tint, Color accent, bool withBorder, out Material plateMat, out Material borderMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;

            var quadGo = new GameObject("plate");
            quadGo.transform.SetParent(go.transform, false);
            quadGo.transform.localScale = new Vector3(w, h, 1f);
            quadGo.AddComponent<MeshFilter>().sharedMesh = UnitQuadXY;
            var mr = quadGo.AddComponent<MeshRenderer>();

            Shader sh = Shader.Find("QuestSuite/HoloGlass");
            if (sh != null)
            {
                plateMat = new Material(sh);
                plateMat.name = name + "_holo";
                plateMat.SetColor("_Tint", tint);
                plateMat.SetColor("_Accent", accent);
                plateMat.SetFloat("_ScanSpeed", 1.15f);
            }
            else
            {
                plateMat = ZothMat.Surfaces(name + "_solid", ZothPal.Scale(accent, 0.45f), 0.2f, 60f);
                plateMat.SetColor("_Color", new Color(tint.r, tint.g, tint.b, 1f));
                plateMat.SetFloat("_Wet", 0.1f);
                plateMat.SetFloat("_Win", 0f);
            }
            mr.sharedMaterial = plateMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.allowOcclusionWhenDynamic = false;

            borderMat = null;
            if (withBorder)
            {
                float hw = w * 0.5f, hh = h * 0.5f;
                var bGo = new GameObject("border");
                bGo.transform.SetParent(go.transform, false);
                var lb = new LineBuf();
                lb.Add(-hw,  hh, -0.004f,  hw,  hh, -0.004f, Color.white);
                lb.Add(-hw, -hh, -0.004f,  hw, -hh, -0.004f, Color.white);
                lb.Add(-hw, -hh, -0.004f, -hw,  hh, -0.004f, Color.white);
                lb.Add( hw, -hh, -0.004f,  hw,  hh, -0.004f, Color.white);
                bGo.AddComponent<MeshFilter>().sharedMesh = lb.Build(name + "_bmesh");
                var bmr = bGo.AddComponent<MeshRenderer>();
                borderMat = ZothMat.Lines(name + "_bmat", accent, 1.35f, 0.05f, 40f, 0.08f);
                borderMat.SetFloat("_NearMin", 0.01f);
                borderMat.SetFloat("_NearFull", 0.04f);
                bmr.sharedMaterial = borderMat;
                bmr.shadowCastingMode = ShadowCastingMode.Off;
                bmr.receiveShadows = false;
                bmr.allowOcclusionWhenDynamic = false;
            }
            return go;
        }

        // ---- Tactile Interactive Laser-Hoverable VR Button ----
        public class UiButton
        {
            public GameObject root;
            public Material plateMat;
            public Material borderMat;
            public TextMeshPro label;
            public Rect localRect;
            public Color idleAccent;
            public Color hoverAccent;
            public Color idleTextCol;
            public bool selected;

            public void SetVisual(bool hovered, bool isSelected = false)
            {
                selected = isSelected;
                bool lit = hovered || isSelected;
                if (plateMat != null && plateMat.HasProperty("_Tint"))
                {
                    plateMat.SetColor("_Tint", hovered
                        ? new Color(0.065f, 0.140f, 0.210f, 0.90f)
                        : isSelected
                            ? new Color(0.080f, 0.095f, 0.050f, 0.88f)
                            : new Color(0.016f, 0.032f, 0.062f, 0.80f));
                    plateMat.SetColor("_Accent", lit ? hoverAccent : idleAccent);
                }
                if (borderMat != null)
                {
                    borderMat.SetColor("_Tint", lit ? hoverAccent : idleAccent);
                    borderMat.SetFloat("_Intensity", hovered ? 2.1f : (isSelected ? 1.7f : 0.95f));
                }
                if (label != null)
                    label.color = hovered ? new Color(1f, 0.95f, 0.62f, 1f) : (isSelected ? ZothPal.GD : idleTextCol);
                if (root != null)
                    root.transform.localScale = hovered ? new Vector3(1.03f, 1.045f, 1f) : Vector3.one;
            }
        }

        public static UiButton CreateButton(
            Transform parent, string name, Vector2 center, float zOff, float w, float h,
            string text, float fontSize, Color idleAccent, Color hoverAccent, Color textCol,
            TextAlignmentOptions align = TextAlignmentOptions.Center, bool bold = true)
        {
            Material pm, bm;
            var root = CreatePanel(parent, name, new Vector3(center.x, center.y, zOff), w, h,
                new Color(0.016f, 0.032f, 0.062f, 0.80f), idleAccent, true, out pm, out bm);

            var tmp = CreateText(root.transform, "lbl", text, new Vector3(0f, 0f, -0.008f),
                w - 0.04f, h - 0.012f, fontSize, align, textCol, bold, true, Mathf.Max(0.24f, fontSize * 0.62f));

            var btn = new UiButton
            {
                root = root,
                plateMat = pm,
                borderMat = bm,
                label = tmp,
                localRect = new Rect(center.x - w * 0.5f, center.y - h * 0.5f, w, h),
                idleAccent = idleAccent,
                hoverAccent = hoverAccent,
                idleTextCol = textCol
            };
            btn.SetVisual(false, false);
            return btn;
        }

        // ---- 3D Glowing Visual Progress Bar (HP, EN, XP, Enemy Health) ----
        public class UiBar
        {
            public GameObject root;
            public Transform fillT;
            public Material fillMat;
            public float width;
            public float height;

            public void SetFill(float t01, Color? overrideCol = null)
            {
                float t = Mathf.Clamp01(t01);
                if (fillT != null)
                {
                    float fw = Mathf.Max(0.0001f, width * t);
                    fillT.localScale = new Vector3(fw, height * 0.82f, 1f);
                    fillT.localPosition = new Vector3(-width * 0.5f + fw * 0.5f, 0f, -0.003f);
                }
                if (overrideCol.HasValue && fillMat != null && fillMat.HasProperty("_Tint"))
                {
                    Color c = overrideCol.Value;
                    fillMat.SetColor("_Tint", new Color(c.r, c.g, c.b, 0.94f));
                    fillMat.SetColor("_Accent", Color.Lerp(c, Color.white, 0.35f));
                }
            }
        }

        public static UiBar CreateBar(Transform parent, string name, Vector3 localPos, float w, float h, Color fillCol, Color bgCol)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;

            Material bgMat, borderM;
            CreatePanel(root.transform, "bg", Vector3.zero, w, h, bgCol, new Color(fillCol.r, fillCol.g, fillCol.b, 0.65f), false, out bgMat, out borderM);

            var fillGo = new GameObject("fill");
            fillGo.transform.SetParent(root.transform, false);
            fillGo.AddComponent<MeshFilter>().sharedMesh = UnitQuadXY;
            var mr = fillGo.AddComponent<MeshRenderer>();
            Shader sh = Shader.Find("QuestSuite/HoloGlass");
            Material fm;
            if (sh != null)
            {
                fm = new Material(sh);
                fm.SetColor("_Tint", new Color(fillCol.r, fillCol.g, fillCol.b, 0.94f));
                fm.SetColor("_Accent", Color.Lerp(fillCol, Color.white, 0.4f));
                fm.SetFloat("_ScanSpeed", 2.2f);
            }
            else
            {
                fm = ZothMat.Surfaces(name + "_fill", fillCol, 100f, 200f);
                fm.SetColor("_Color", fillCol);
            }
            mr.sharedMaterial = fm;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sortingOrder = 5;

            var bar = new UiBar { root = root, fillT = fillGo.transform, fillMat = fm, width = w, height = h };
            bar.SetFill(1f);
            return bar;
        }

        // ---- Crisp Portrait Quad using QuestSuite/CrispUI ----
        public static MeshRenderer CreatePortraitQuad(Transform parent, string name, Vector3 localPos, float w, float h, out Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(w, h, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = UnitQuadXY;
            var mr = go.AddComponent<MeshRenderer>();
            Shader sh = Shader.Find("QuestSuite/CrispUI");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            mat = new Material(sh);
            mat.SetColor("_Color", Color.white);
            if (mat.HasProperty("_Accent")) mat.SetColor("_Accent", ZothPal.GD);
            if (mat.HasProperty("_Hover")) mat.SetFloat("_Hover", 0.15f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.sortingOrder = 8;
            return mr;
        }

        public static Texture2D LoadPortrait(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            string key = id.ToLowerInvariant();
            if (key == "vigil?") key = "vigil";
            if (key == "sys" || key == "narrator") key = "ghostbyte";
            if (key == "blank") key = "relay4";

            Texture2D tex;
            if (_portraitCache.TryGetValue(key, out tex)) return tex;
            tex = Resources.Load<Texture2D>("Portraits/" + key);
            _portraitCache[key] = tex;
            return tex;
        }

        // ---- Shared Cached 3D Sculpted PBR Mesh & Material Factory ----
        public static Mesh LoadModel(string resName)
        {
            Mesh m;
            if (_meshCache.TryGetValue(resName, out m)) return m;
            m = Resources.Load<Mesh>("Models/" + resName);
            if (m == null)
            {
                var go = Resources.Load<GameObject>("Models/" + resName);
                if (go != null)
                {
                    var mf = go.GetComponentInChildren<MeshFilter>();
                    if (mf != null) m = mf.sharedMesh;
                }
            }
            _meshCache[resName] = m;
            return m;
        }

        public static Material CreateArmorMat(string name, Color baseCol, Color rimCol, float metal = 0.74f, float rough = 0.24f, string texPrefix = "Textures/vr_avatar_carbon")
        {
            var sh = Shader.Find("QuestSuite/StereoPBR");
            if (sh == null)
            {
                var fallback = ZothMat.Surfaces(name, rimCol, 12f, 120f);
                fallback.SetColor("_Color", baseCol);
                return fallback;
            }
            var mat = new Material(sh);
            mat.name = name;
            mat.SetColor("_Color", baseCol);
            mat.SetColor("_Emission", new Color(rimCol.r * 0.06f, rimCol.g * 0.06f, rimCol.b * 0.06f, 1f));
            mat.SetColor("_RimCol", rimCol);
            mat.SetFloat("_Metallic", metal);
            mat.SetFloat("_Roughness", rough);
            mat.SetFloat("_RimPow", 2.4f);
            mat.SetFloat("_RimStr", 0.62f);
            mat.SetFloat("_Clearcoat", 0.58f);
            mat.SetFloat("_MicroDetail", 0.26f);

            if (!string.IsNullOrEmpty(texPrefix))
            {
                var alb = Resources.Load<Texture2D>(texPrefix + "_alb");
                var nor = Resources.Load<Texture2D>(texPrefix + "_nor");
                var orm = Resources.Load<Texture2D>(texPrefix + "_orm");
                if (alb != null) { alb.wrapMode = TextureWrapMode.Repeat; mat.SetTexture("_MainTex", alb); mat.SetFloat("_UseTex", 1f); }
                if (nor != null) { nor.wrapMode = TextureWrapMode.Repeat; mat.SetTexture("_BumpMap", nor); mat.SetFloat("_BumpStr", 0.72f); }
                if (orm != null) { orm.wrapMode = TextureWrapMode.Repeat; mat.SetTexture("_OrmMap", orm); mat.SetFloat("_UseOrm", 1f); }
                mat.SetFloat("_TexTile", 1.8f);
            }
            return mat;
        }

        public static Material CreateEmissivePbrMat(string name, Color glowCol, float intensity = 1.65f, float pulse = 2.4f, bool flowVeins = false)
        {
            var sh = Shader.Find("QuestSuite/StereoPBR");
            if (sh == null)
            {
                var fallback = ZothMat.Surfaces(name, glowCol, 12f, 120f);
                fallback.SetColor("_Color", glowCol);
                return fallback;
            }
            var mat = new Material(sh);
            mat.name = name;
            mat.SetColor("_Color", Color.Lerp(glowCol, Color.white, 0.25f));
            mat.SetColor("_Emission", new Color(glowCol.r * intensity, glowCol.g * intensity, glowCol.b * intensity, 1f));
            mat.SetColor("_RimCol", Color.Lerp(glowCol, Color.white, 0.5f));
            mat.SetFloat("_Metallic", 0.35f);
            mat.SetFloat("_Roughness", 0.16f);
            mat.SetFloat("_RimPow", 1.8f);
            mat.SetFloat("_RimStr", 0.85f);
            mat.SetFloat("_Pulse", pulse);
            if (flowVeins)
            {
                mat.SetFloat("_AnimMode", 3.0f);
                mat.SetFloat("_AnimAmp", 0.22f);
                mat.SetFloat("_AnimSpeed", 2.6f);
                mat.SetFloat("_AnimFreq", 5.5f);
            }
            return mat;
        }

        public static GameObject AttachMesh(Transform parent, string name, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            if (mesh == null) return null;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.allowOcclusionWhenDynamic = false;
            return go;
        }

        // ---- Character Class / Role Lore Titles for World Nameplates & Portraits ----
        public static string RoleOf(string id)
        {
            switch (id)
            {
                case "vigil":          return "RELAY SENTINEL";
                case "nexus":          return "QUORUM ARCHITECT";
                case "kitsune":        return "FOXFIRE MAGE";
                case "ignis":          return "FORGE TITAN";
                case "kai":            return "RUNEBLADE RONIN";
                case "athena":         return "TACTICAL ORACLE";
                case "onyx":           return "SEAM WARDEN";
                case "mercury":        return "WARP COURIER";
                case "aquila":         return "SKYLINE SCOUT";
                case "draco":          return "GATE GUARDIAN";
                case "scorpius":       return "STRIKE ANALYST";
                case "kraken":         return "FIBER DIVER";
                case "chronos":        return "TIME KEEPER";
                case "lycan":          return "APEX TRACKER";
                case "leviathan":      return "DEEP MEMORY";
                case "aether":         return "QUORUM SERAPH";
                case "ghostbyte":      return "ACADEMY SPIRIT";
                case "pixel-neko":     return "GEAR MERCHANT";
                case "pixel-shiba":    return "PATROL SCOUT";
                case "radical-minion": return "CHAOS SPRITE";
                case "me":             return "CYBER-ALCHEMIST";
                case "copy":           return "MIRROR PHANTOM";
                case "relay4":         return "ROGUE CHORUS";
                default:               return "SOVEREIGN AGENT";
            }
        }
    }
}
