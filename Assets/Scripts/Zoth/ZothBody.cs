using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Zoth
{
    // =====================================================================
    // ZothBody — Bespoke 1nc0gn30 Cyber-Alchemist Articulated VR Avatar.
    //
    // Visual Design:
    //   - Layered obsidian cyber-cloak torso, V-lapels, shoulder pauldrons,
    //     and rotating hexagonal sternum core.
    //   - Sculpted octagonal armored forearm bracers with raised armor fins,
    //     twin glowing fiber-optic energy conduits, articulated dual-ring
    //     elbow joints, and tapered bicep sleeves.
    //   - 5 individual 2-phalanx articulated fingers per hand (Thumb, Index,
    //     Middle, Ring, Pinky — 20 animated bone segments) with glowing gold
    //     knuckle guards, fingertip emitters, dorsal Hermetic sigils, and
    //     reactive palm climb/energy cores (flare electric cyan on walls!).
    //
    // Movement & IK Logic:
    //   - Gimbal-free 2-bone analytical arm IK using continuous bend-plane
    //     frames (never flips 180° when reaching straight up to climb!).
    //   - Dynamic clavicle lift + smooth pole-vector blending as hands rise
    //     overhead or cross chest.
    //   - Real anatomical forearm roll distribution (55% wrist pronation/
    //     supination twist smoothly applied along the forearm bracer).
    // =====================================================================
    public class ZothBody : MonoBehaviour
    {
        public static ZothBody I;

        // v9.0 Physical VR Melee Runeblade & Left-Bracer Holo-Aegis Shield telemetry
        public bool BladeActive { get; private set; }
        public Vector3 BladeBaseWorld { get; private set; }
        public Vector3 BladeTipWorld { get; private set; }
        public Vector3 BladeForwardWorld { get; private set; }
        public float BladeSpeed { get; private set; }
        public Vector3 BladeSwingDir { get; private set; }

        public bool ShieldRaised { get; private set; }
        public Vector3 ShieldWorldPos { get; private set; }
        public Vector3 ShieldNormal { get; private set; }

        struct FingerRig
        {
            public Transform prox;
            public Transform dist;
            public float curl;
            public float idleAngle;
            public float maxProx;
            public float maxDist;
            public float scaleMul;
        }

        struct HandRig
        {
            public Transform hand;
            public Transform shoulderCap;
            public Transform upperArm, forearm, elbowNode;
            public Transform sigil, palmCore, wristArc;
            public FingerRig index, middle, ring, pinky, thumb;
            public float sigilSpin;
            public bool isLeft;
        }

        Transform torsoRoot;
        Transform coreNode;
        HandRig left, right;

        Material coatMat, armorMat, trimMat, conduitMat, cyanMat, coreDotMat;
        Transform bladeRoot, bladeTipT, shieldRoot, shieldRingT;
        Material bladeMat, bladeTrailMat, shieldGlassMat, shieldRimMat;
        TrailRenderer bladeTrail;
        float bladeScaleT, shieldScaleT, shieldFlashT;
        Vector3 prevBladeTipWorld;
        bool hasPrevBladeTip;
        InputDevice devL, devR;
        float devRefreshT = -10f;
        float torsoYaw;
        int tintTheme = -1;

        const float UpperLen = 0.285f;
        const float ForeLen  = 0.265f;

        public static void Build(ZothRig rig)
        {
            if (rig == null) return;
            if (rig.GetComponent<ZothBody>() != null) return;

            var rt = ZothRuntime.I;
            if (rt == null || rt.rig == null)
            {
                Debug.LogError("[Zoth] body skipped: no rig root");
                return;
            }

            var b = rig.gameObject.AddComponent<ZothBody>();
            b.Init(rig, rt.rig);
        }

        void Init(ZothRig rig, Transform root)
        {
            I = this;
            // Matte obsidian cyber-fabric coat (upgraded to StereoPBR & live-customizable via RPG Character Sheet!)
            coatMat = ZothUI.CreateArmorMat("cloak.fabric", ZothUI.CurrentArmor.coat, ZothUI.CurrentArmor.trim, 0.32f, 0.52f, "Textures/vr_avatar_leather");

            // Sleek reflective brushed carbon-titanium PBR armor plates (v8.0 live-styled)
            armorMat = ZothUI.CreateArmorMat("cloak.armor", ZothUI.CurrentArmor.armor, ZothUI.CurrentArmor.trim,
                ZothUI.CurrentArmor.metallic, ZothUI.CurrentArmor.roughness, "Textures/vr_avatar_carbon");

            ZothUI.OnArmorStyleChanged += OnArmorStyleChanged;

            trimMat = ZothMat.Lines("cloak.trim", ZothPal.Accent, 0.92f, 0.3f, 40f, 0.10f);
            trimMat.SetFloat("_NearMin", 0.01f);
            trimMat.SetFloat("_NearFull", 0.07f);

            conduitMat = ZothMat.Lines("cloak.conduit", new Color(0.18f, 0.92f, 1f, 1f), 1.15f, 0.2f, 35f, 0.16f);
            conduitMat.SetFloat("_NearMin", 0.01f);
            conduitMat.SetFloat("_NearFull", 0.06f);

            cyanMat = ZothMat.Lines("cloak.cyan", new Color(0.14f, 0.96f, 1f, 1f), 1.30f, 0.2f, 35f, 0.22f);
            cyanMat.SetFloat("_NearMin", 0.01f);
            cyanMat.SetFloat("_NearFull", 0.06f);

            coreDotMat = ZothMat.Dots("cloak.core", 1.25f, 0.2f, 35f, 0.35f);
            coreDotMat.SetFloat("_NearMin", 0.01f);
            coreDotMat.SetFloat("_NearFull", 0.06f);
            coreDotMat.SetFloat("_SizeCap", 0.028f);

            tintTheme = ZothPal.ThemeIndex;

            BuildTorso(root);

            Transform hL = rig.HandL != null ? rig.HandL : root.Find("ZothHandL");
            Transform hR = rig.HandR != null ? rig.HandR : root.Find("ZothHandR");

            Mesh upperSolid   = LoadSculptMesh("vr_upper_arm") ?? BuildUpperArmSolid();
            Mesh upperTrim    = BuildUpperArmTrim();
            Mesh bracerSolid  = LoadSculptMesh("vr_forearm") ?? BuildBracerSolid();
            Mesh bracerTrim   = BuildBracerTrim();
            Mesh bracerConduit= BuildBracerConduits();
            Mesh elbowMesh    = BuildElbowCuff();
            Mesh shoulderMesh = LoadSculptMesh("vr_pauldron") ?? BuildShoulderCap();
            Mesh sigilMesh    = BuildGauntletSigil();
            Mesh palmCoreMesh = BuildPalmCore();
            Mesh palmArmorL   = LoadSculptMesh("vr_palm_L") ?? BuildHandArmorOverlay();
            Mesh palmArmorR   = LoadSculptMesh("vr_palm_R") ?? BuildHandArmorOverlay();
            Mesh wristArcMesh = BuildWristTelemetryArc();

            left  = BuildArmAndHand("L", true,  hL, root, upperSolid, upperTrim, bracerSolid, bracerTrim, bracerConduit, elbowMesh, shoulderMesh, sigilMesh, palmCoreMesh, palmArmorL, wristArcMesh);
            right = BuildArmAndHand("R", false, hR, root, upperSolid, upperTrim, bracerSolid, bracerTrim, bracerConduit, elbowMesh, shoulderMesh, sigilMesh, palmCoreMesh, palmArmorR, null);

            BuildRuneblade(hR);
            BuildAegisShield(hL);

            Debug.LogError("[Zoth] avatar v9.0 up: sculpted gauntlets + summonable Runeblade + Aegis Shield L=" + (left.hand != null) + " R=" + (right.hand != null));
        }

        void BuildRuneblade(Transform hR)
        {
            if (hR == null) return;
            var pal = ZothUI.CurrentArmor;
            var root = new GameObject("ZothRuneblade");
            root.transform.SetParent(hR, false);
            root.transform.localPosition = new Vector3(0f, -0.015f, 0.055f);
            root.transform.localRotation = Quaternion.Euler(72f, 0f, 0f) * Quaternion.Euler(0f, 90f, 0f);
            root.transform.localScale = Vector3.zero;
            bladeRoot = root.transform;

            Mesh m = LoadSculptMesh("rpg_weapon_blade");
            bladeMat = ZothUI.CreateEmissivePbrMat("vr.runeblade.mat", pal.glow, 1.95f, 3.2f, true);
            if (m != null)
            {
                AddMesh(bladeRoot, "bladeMesh", m, bladeMat);
            }
            else
            {
                var sb = new SolidBuf();
                sb.AddBox(new Vector3(0f, 0.65f, 0f), new Vector3(0.08f, 1.2f, 0.025f));
                AddMesh(bladeRoot, "bladeMesh", sb.Build("fallbackBlade"), bladeMat);
            }

            // Tip anchor + glowing plasma slash ribbon TrailRenderer
            var tipGo = new GameObject("bladeTip");
            tipGo.transform.SetParent(bladeRoot, false);
            tipGo.transform.localPosition = new Vector3(0f, 1.44f, 0f);
            bladeTipT = tipGo.transform;

            var tr = tipGo.AddComponent<TrailRenderer>();
            tr.time = 0.22f;
            tr.minVertexDistance = 0.03f;
            tr.startWidth = 0.24f;
            tr.endWidth = 0.01f;
            tr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            tr.receiveShadows = false;
            var tsh = Shader.Find("Sprites/Default");
            bladeTrailMat = new Material(tsh != null ? tsh : ZothMat.Lattice);
            tr.sharedMaterial = bladeTrailMat;
            ApplyBladeTrailColor(tr, pal.glow, pal.trim);
            tr.emitting = false;
            bladeTrail = tr;
            root.SetActive(false);
        }

        static void ApplyBladeTrailColor(TrailRenderer tr, Color glow, Color trim)
        {
            if (tr == null) return;
            var grad = new Gradient();
            grad.SetKeys(
                new GradientColorKey[] {
                    new GradientColorKey(Color.Lerp(glow, Color.white, 0.45f), 0f),
                    new GradientColorKey(glow, 0.35f),
                    new GradientColorKey(trim, 1f)
                },
                new GradientAlphaKey[] {
                    new GradientAlphaKey(0.92f, 0f),
                    new GradientAlphaKey(0.45f, 0.55f),
                    new GradientAlphaKey(0.0f, 1f)
                });
            tr.colorGradient = grad;
        }

        void BuildAegisShield(Transform hL)
        {
            if (hL == null) return;
            var pal = ZothUI.CurrentArmor;
            var root = new GameObject("ZothAegisShield");
            root.transform.SetParent(hL, false);
            root.transform.localPosition = new Vector3(-0.045f, 0.095f, 0.015f);
            root.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            root.transform.localScale = Vector3.zero;
            shieldRoot = root.transform;

            Mesh sm = LoadSculptMesh("rpg_weapon_shield");
            Shader holoSh = Shader.Find("QuestSuite/HoloGlass");
            if (holoSh != null)
            {
                shieldGlassMat = new Material(holoSh);
                shieldGlassMat.name = "vr.aegis.glass";
                shieldGlassMat.SetColor("_Tint", new Color(pal.glow.r * 0.16f, pal.glow.g * 0.28f, pal.glow.b * 0.36f, 0.42f));
                shieldGlassMat.SetColor("_RimCol", pal.glow);
                shieldGlassMat.SetFloat("_RimPow", 1.9f);
                shieldGlassMat.SetFloat("_ScanAmp", 0.38f);
                shieldGlassMat.SetFloat("_ScanFreq", 36f);
                shieldGlassMat.SetFloat("_ScanSpd", 2.8f);
            }
            else
            {
                shieldGlassMat = ZothUI.CreateEmissivePbrMat("vr.aegis.glass", pal.glow, 1.4f, 2.2f, false);
            }

            if (sm != null)
            {
                AddMesh(shieldRoot, "aegisMesh", sm, shieldGlassMat);
            }

            // Crisp luminous hexagonal energy rim around the Aegis shield
            var rimGo = new GameObject("aegisRim");
            rimGo.transform.SetParent(shieldRoot, false);
            var lb = new LineBuf();
            var ring = new List<float>();
            ZothGeo.Ring(ring, 0f, 0f, 0.04f, 0.375f, 6, 1, 'z');
            lb.AddFlat(ring, Color.white);
            ring.Clear();
            ZothGeo.Ring(ring, 0f, 0f, 0.04f, 0.255f, 6, 1, 'z');
            lb.AddFlat(ring, pal.trim);
            shieldRimMat = ZothMat.Lines("vr.aegis.rim", pal.glow, 1.45f, 0.2f, 35f, 0.22f);
            shieldRimMat.SetFloat("_NearMin", 0.01f);
            shieldRimMat.SetFloat("_NearFull", 0.06f);
            AddMesh(rimGo.transform, "hexRim", lb.Build("aegisHexRim"), shieldRimMat);
            shieldRingT = rimGo.transform;
            root.SetActive(false);
        }

        public void TriggerShieldFlash()
        {
            shieldFlashT = 0.45f;
        }

        static Mesh LoadSculptMesh(string resName)
        {
            var m = Resources.Load<Mesh>("Models/" + resName);
            if (m != null) return m;
            var go = Resources.Load<GameObject>("Models/" + resName);
            if (go != null) { var mf = go.GetComponentInChildren<MeshFilter>(); if (mf != null) return mf.sharedMesh; }
            return null;
        }

        void OnDestroy()
        {
            ZothUI.OnArmorStyleChanged -= OnArmorStyleChanged;
        }

        void OnArmorStyleChanged(int styleIdx)
        {
            var pal = ZothUI.CurrentArmor;
            if (armorMat != null)
            {
                if (armorMat.HasProperty("_Color")) armorMat.SetColor("_Color", pal.armor);
                if (armorMat.HasProperty("_RimCol")) armorMat.SetColor("_RimCol", pal.trim);
                if (armorMat.HasProperty("_Metallic")) armorMat.SetFloat("_Metallic", pal.metallic);
                if (armorMat.HasProperty("_Roughness")) armorMat.SetFloat("_Roughness", pal.roughness);
            }
            if (coatMat != null)
            {
                if (coatMat.HasProperty("_Color")) coatMat.SetColor("_Color", pal.coat);
                if (coatMat.HasProperty("_RimCol")) coatMat.SetColor("_RimCol", pal.trim);
            }
            if (trimMat != null) trimMat.SetColor("_Tint", pal.trim);
            if (cyanMat != null) cyanMat.SetColor("_Tint", pal.glow);
            if (bladeMat != null)
            {
                if (bladeMat.HasProperty("_Color")) bladeMat.SetColor("_Color", Color.Lerp(pal.glow, Color.white, 0.30f));
                if (bladeMat.HasProperty("_Emission")) bladeMat.SetColor("_Emission", pal.glow * 1.95f);
                if (bladeMat.HasProperty("_RimCol")) bladeMat.SetColor("_RimCol", pal.trim);
            }
            ApplyBladeTrailColor(bladeTrail, pal.glow, pal.trim);
            if (shieldGlassMat != null)
            {
                if (shieldGlassMat.HasProperty("_Tint")) shieldGlassMat.SetColor("_Tint", new Color(pal.glow.r * 0.16f, pal.glow.g * 0.28f, pal.glow.b * 0.36f, 0.42f));
                if (shieldGlassMat.HasProperty("_RimCol")) shieldGlassMat.SetColor("_RimCol", pal.glow);
            }
            if (shieldRimMat != null) shieldRimMat.SetColor("_Tint", pal.glow);
        }

        void BuildTorso(Transform root)
        {
            torsoRoot = new GameObject("ZothAvatarTorso").transform;
            torsoRoot.SetParent(root, false);

            // v8.0 Sculpted Blender Cyber-Alchemist Armored Cuirass + High Collar (replaces 4 crude boxes!)
            Mesh sculptedTorso = LoadSculptMesh("vr_player_torso");
            if (sculptedTorso != null)
            {
                AddMesh(torsoRoot, "torsoSolid", sculptedTorso, armorMat);
            }
            else
            {
                var sb = new SolidBuf();
                sb.AddBox(new Vector3(0f, -0.23f, -0.05f), new Vector3(0.32f, 0.36f, 0.17f));
                sb.AddBox(new Vector3(0f, -0.52f, -0.06f), new Vector3(0.28f, 0.24f, 0.15f));
                AddMesh(torsoRoot, "torsoSolid", sb.Build("avatarTorsoSolid"), coatMat);
            }

            var lb = new LineBuf();
            Color lit = new Color(0.96f, 0.92f, 0.85f, 1f);
            Color dim = new Color(0.55f, 0.52f, 0.48f, 1f);
            // Cyber-alchemist V-lapel & rib conduits
            lb.Add(-0.15f, -0.02f, 0.085f, 0f, -0.24f, 0.095f, lit);
            lb.Add( 0.15f, -0.02f, 0.085f, 0f, -0.24f, 0.095f, lit);
            lb.Add(-0.13f, -0.28f, 0.082f, -0.05f, -0.34f, 0.085f, dim);
            lb.Add( 0.13f, -0.28f, 0.082f,  0.05f, -0.34f, 0.085f, dim);
            AddMesh(torsoRoot, "torsoTrim", lb.Build("avatarTorsoTrim"), trimMat);

            coreNode = new GameObject("sternumCore").transform;
            coreNode.SetParent(torsoRoot, false);
            coreNode.localPosition = new Vector3(0f, -0.18f, 0.098f);

            var clb = new LineBuf();
            var ring = new List<float>();
            ZothGeo.Ring(ring, 0f, 0f, 0f, 0.050f, 6, 1, 'z');
            clb.AddFlat(ring, lit);
            AddMesh(coreNode, "coreRing", clb.Build("sternumRing"), conduitMat);

            var cdb = new DotBuf();
            cdb.Add(Vector3.zero, ZothPal.GD, 4.8f, 0.2f);
            AddMesh(coreNode, "coreDot", cdb.Build("sternumDot"), coreDotMat);
        }

        HandRig BuildArmAndHand(string tag, bool isLeft, Transform hand, Transform root,
            Mesh upperSolid, Mesh upperTrim, Mesh bracerSolid, Mesh bracerTrim, Mesh bracerConduit,
            Mesh elbowMesh, Mesh shoulderMesh, Mesh sigilMesh, Mesh palmCoreMesh, Mesh palmArmor, Mesh wristArcMesh)
        {
            var hr = new HandRig { hand = hand, isLeft = isLeft };
            if (hand == null) return hr;

            float side = isLeft ? 1f : -1f; // +X = thumb/index side on Left hand; -X on Right hand

            // Shoulder pauldron
            hr.shoulderCap = new GameObject("pauldron." + tag).transform;
            hr.shoulderCap.SetParent(root, false);
            AddMesh(hr.shoulderCap, "armor", shoulderMesh, armorMat);

            // Upper arm sleeve
            hr.upperArm = new GameObject("armUpper." + tag).transform;
            hr.upperArm.SetParent(root, false);
            AddMesh(hr.upperArm, "coat", upperSolid, coatMat);
            AddMesh(hr.upperArm, "trim", upperTrim, trimMat);

            // Sculpted layered forearm cyber-bracer with twin glowing conduits
            hr.forearm = new GameObject("armFore." + tag).transform;
            hr.forearm.SetParent(root, false);
            AddMesh(hr.forearm, "bracer",   bracerSolid,   armorMat);
            AddMesh(hr.forearm, "trim",     bracerTrim,    trimMat);
            AddMesh(hr.forearm, "conduits", bracerConduit, conduitMat);

            if (wristArcMesh != null)
            {
                hr.wristArc = new GameObject("wristArc." + tag).transform;
                hr.wristArc.SetParent(hr.forearm, false);
                hr.wristArc.localPosition = new Vector3(0f, 0.048f, 0.78f);
                AddMesh(hr.wristArc, "arc", wristArcMesh, cyanMat);
            }

            // Articulated dual-ring elbow cuff
            hr.elbowNode = new GameObject("elbow." + tag).transform;
            hr.elbowNode.SetParent(root, false);
            AddMesh(hr.elbowNode, "cuff", elbowMesh, trimMat);

            // Sculpted armored dorsal backplate & knuckle guard bridge on hand
            AddMesh(hand, "dorsalArmor", palmArmor, armorMat);

            // 5 Individual 2-Phalanx Articulated Fingers!
            // Local hand space: +Z forward toward fingertips, +Y back of hand (dorsal), -Y palm
            hr.index  = BuildFinger(hand, "index."  + tag, new Vector3( side * 0.027f, 0.002f, 0.073f), 0.0135f, 0.036f, 0.028f, 10f, 68f, 62f, 1.00f);
            hr.middle = BuildFinger(hand, "middle." + tag, new Vector3( side * 0.009f, 0.003f, 0.076f), 0.0138f, 0.040f, 0.030f, 14f, 74f, 68f, 0.96f);
            hr.ring   = BuildFinger(hand, "ring."   + tag, new Vector3(-side * 0.009f, 0.002f, 0.074f), 0.0130f, 0.037f, 0.028f, 18f, 78f, 72f, 1.04f);
            hr.pinky  = BuildFinger(hand, "pinky."  + tag, new Vector3(-side * 0.026f, 0.000f, 0.068f), 0.0115f, 0.030f, 0.023f, 22f, 82f, 76f, 1.12f);

            // Opposable 2-phalanx Thumb
            var thumbRoot = new GameObject("thumbRoot." + tag).transform;
            thumbRoot.SetParent(hand, false);
            thumbRoot.localPosition = new Vector3(side * 0.039f, -0.005f, 0.028f);
            thumbRoot.localRotation = Quaternion.Euler(8f, side * 38f, side * -32f);
            hr.thumb = BuildFinger(thumbRoot, "thumb." + tag, Vector3.zero, 0.0155f, 0.028f, 0.024f, 8f, 44f, 48f, 1.0f);

            // Dorsal Hermetic rotating energy sigil on back of gauntlet
            hr.sigil = new GameObject("sigil." + tag).transform;
            hr.sigil.SetParent(hand, false);
            hr.sigil.localPosition = new Vector3(0f, 0.020f, 0.033f);
            hr.sigil.localRotation = Quaternion.Euler(90f, 0f, 0f);
            AddMesh(hr.sigil, "lines", sigilMesh, conduitMat);

            // Recessed Palm Energy Emitter Core (flares bright cyan on climbable walls!)
            hr.palmCore = new GameObject("palmCore." + tag).transform;
            hr.palmCore.SetParent(hand, false);
            hr.palmCore.localPosition = new Vector3(0f, -0.015f, 0.036f);
            hr.palmCore.localRotation = Quaternion.Euler(90f, 0f, 0f);
            AddMesh(hr.palmCore, "ring", palmCoreMesh, cyanMat);

            return hr;
        }

        FingerRig BuildFinger(Transform parent, string name, Vector3 basePos, float thick, float proxLen, float distLen,
            float idleDeg, float maxProx, float maxDist, float scaleMul)
        {
            var proxT = new GameObject(name + "_prox").transform;
            proxT.SetParent(parent, false);
            proxT.localPosition = basePos;

            // Smooth Blender sculpted anatomical phalanges instead of boxy cubes!
            var pMesh = LoadSculptMesh("vr_finger_prox");
            if (pMesh != null)
            {
                var pGo = AddMesh(proxT, "solid", pMesh, armorMat);
                pGo.transform.localScale = new Vector3(thick / 0.017f, thick / 0.017f, proxLen / 0.039f);
            }
            else
            {
                var psb = new SolidBuf();
                psb.AddBox(new Vector3(0f, 0f, proxLen * 0.5f), new Vector3(thick, thick * 0.92f, proxLen * 0.92f));
                AddMesh(proxT, "solid", psb.Build(name + "_pSolid"), armorMat);
            }

            // Distal tapered phalanx pivoted at the mid-knuckle
            var distT = new GameObject(name + "_dist").transform;
            distT.SetParent(proxT, false);
            distT.localPosition = new Vector3(0f, 0f, proxLen);

            var dMesh = LoadSculptMesh("vr_finger_dist");
            if (dMesh != null)
            {
                var dGo = AddMesh(distT, "solid", dMesh, armorMat);
                dGo.transform.localScale = new Vector3(thick / 0.016f, thick / 0.016f, distLen / 0.023f);
            }
            else
            {
                var dsb = new SolidBuf();
                dsb.AddBox(new Vector3(0f, 0f, distLen * 0.48f), new Vector3(thick * 0.88f, thick * 0.80f, distLen * 0.92f));
                AddMesh(distT, "solid", dsb.Build(name + "_dSolid"), armorMat);
            }

            var dlb = new LineBuf();
            dlb.Add(-thick * 0.35f, thick * 0.42f, distLen * 0.86f, thick * 0.35f, thick * 0.42f, distLen * 0.86f, Color.white);
            AddMesh(distT, "tip", dlb.Build(name + "_tip"), conduitMat);

            return new FingerRig
            {
                prox = proxT,
                dist = distT,
                idleAngle = idleDeg,
                maxProx = maxProx,
                maxDist = maxDist,
                scaleMul = scaleMul
            };
        }

        static GameObject AddMesh(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.allowOcclusionWhenDynamic = false;
            return go;
        }

        static Mesh BuildUpperArmSolid()
        {
            var sb = new SolidBuf();
            BuildOctTube(sb, 0.056f, 0.048f, 0.0f, 1.0f);
            return sb.Build("upperArmSolid");
        }

        static Mesh BuildUpperArmTrim()
        {
            var lb = new LineBuf();
            var ring = new List<float>();
            Color dim = new Color(0.55f, 0.52f, 0.46f, 1f);
            ZothGeo.Ring(ring, 0f, 0f, 0.14f, 0.058f, 12, 2, 'z'); lb.AddFlat(ring, dim);
            ring.Clear();
            ZothGeo.Ring(ring, 0f, 0f, 0.86f, 0.051f, 12, 1, 'z'); lb.AddFlat(ring, Color.white);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                lb.Add(Mathf.Cos(a) * 0.057f, Mathf.Sin(a) * 0.051f, 0.04f,
                       Mathf.Cos(a) * 0.049f, Mathf.Sin(a) * 0.044f, 0.96f, dim);
            }
            return lb.Build("upperArmTrim");
        }

        // Layered sculpted cyber-bracer with dorsal armor ridge
        static Mesh BuildBracerSolid()
        {
            var sb = new SolidBuf();
            BuildOctTube(sb, 0.052f, 0.039f, 0.0f, 0.96f);
            // Dorsal raised cyber-armor fin along top of forearm
            sb.AddBox(new Vector3(0f, 0.044f, 0.48f), new Vector3(0.036f, 0.016f, 0.72f));
            // Lateral armor guards
            sb.AddBox(new Vector3(-0.046f, 0.006f, 0.44f), new Vector3(0.012f, 0.028f, 0.62f));
            sb.AddBox(new Vector3( 0.046f, 0.006f, 0.44f), new Vector3(0.012f, 0.028f, 0.62f));
            return sb.Build("bracerSolid");
        }

        static Mesh BuildBracerTrim()
        {
            var lb = new LineBuf();
            var ring = new List<float>();
            Color lit = new Color(0.98f, 0.92f, 0.80f, 1f);
            Color dim = new Color(0.58f, 0.54f, 0.46f, 1f);
            ZothGeo.Ring(ring, 0f, 0f, 0.08f, 0.054f, 14, 1, 'z'); lb.AddFlat(ring, dim);
            ring.Clear();
            ZothGeo.Ring(ring, 0f, 0f, 0.62f, 0.046f, 14, 2, 'z'); lb.AddFlat(ring, lit);
            ring.Clear();
            ZothGeo.Ring(ring, 0f, 0f, 0.93f, 0.042f, 16, 1, 'z'); lb.AddFlat(ring, lit);
            ZothGeo.BoxEdges(lb, 0f, 0.036f, 0.48f, 0.038f, 0.018f, 0.74f, lit);
            return lb.Build("bracerTrim");
        }

        // Twin glowing fiber-optic conduits along dorsal forearm bracer
        static Mesh BuildBracerConduits()
        {
            var lb = new LineBuf();
            Color c = Color.white;
            lb.Add(-0.020f, 0.049f, 0.12f, -0.016f, 0.042f, 0.92f, c);
            lb.Add( 0.020f, 0.049f, 0.12f,  0.016f, 0.042f, 0.92f, c);
            lb.Add(-0.049f, 0.010f, 0.16f, -0.040f, 0.008f, 0.84f, new Color(0.65f, 0.92f, 1f, 1f));
            lb.Add( 0.049f, 0.010f, 0.16f,  0.040f, 0.008f, 0.84f, new Color(0.65f, 0.92f, 1f, 1f));
            return lb.Build("bracerConduits");
        }

        static Mesh BuildElbowCuff()
        {
            var lb = new LineBuf();
            var ring = new List<float>();
            ZothGeo.Ring(ring, 0f, 0f, -0.014f, 0.056f, 14, 1, 'z'); lb.AddFlat(ring, Color.white);
            ring.Clear();
            ZothGeo.Ring(ring, 0f, 0f,  0.014f, 0.056f, 14, 2, 'z'); lb.AddFlat(ring, new Color(0.75f, 0.75f, 0.75f, 1f));
            return lb.Build("elbowCuff");
        }

        static Mesh BuildShoulderCap()
        {
            var sb = new SolidBuf();
            sb.AddBox(new Vector3(0f, 0.02f, 0f), new Vector3(0.115f, 0.068f, 0.135f));
            sb.AddBox(new Vector3(0f, 0.052f, -0.005f), new Vector3(0.088f, 0.024f, 0.105f));
            return sb.Build("shoulderCap");
        }

        static Mesh BuildHandArmorOverlay()
        {
            var sb = new SolidBuf();
            // Sculpted dorsal armor shield + raised knuckle bridge
            sb.AddBox(new Vector3(0f, 0.012f, 0.032f), new Vector3(0.064f, 0.010f, 0.056f));
            sb.AddBox(new Vector3(0f, 0.010f, 0.066f), new Vector3(0.072f, 0.014f, 0.016f));
            return sb.Build("handArmorOverlay");
        }

        static Mesh BuildGauntletSigil()
        {
            var lb = new LineBuf();
            var ring = new List<float>();
            Color c1 = Color.white;
            Color c2 = new Color(0.55f, 0.92f, 1f, 1f);
            ZothGeo.Ring(ring, 0f, 0f, 0f, 0.026f, 18, 1, 'z'); lb.AddFlat(ring, c1);
            ring.Clear();
            ZothGeo.Ring(ring, 0f, 0f, 0f, 0.019f, 6, 1, 'z');  lb.AddFlat(ring, c2);
            for (int i = 0; i < 3; i++)
            {
                float a0 = i * Mathf.PI * 2f / 3f, a1 = (i + 1) * Mathf.PI * 2f / 3f;
                lb.Add(Mathf.Cos(a0) * 0.024f, Mathf.Sin(a0) * 0.024f, 0f,
                       Mathf.Cos(a1) * 0.024f, Mathf.Sin(a1) * 0.024f, 0f, c1);
            }
            return lb.Build("gauntletSigil");
        }

        static Mesh BuildPalmCore()
        {
            var lb = new LineBuf();
            var ring = new List<float>();
            ZothGeo.Ring(ring, 0f, 0f, 0f, 0.020f, 12, 1, 'z'); lb.AddFlat(ring, Color.white);
            ring.Clear();
            ZothGeo.Ring(ring, 0f, 0f, 0f, 0.011f, 6, 1, 'z');  lb.AddFlat(ring, Color.white);
            return lb.Build("palmCore");
        }

        static Mesh BuildWristTelemetryArc()
        {
            var lb = new LineBuf();
            for (int i = 0; i < 10; i++)
            {
                float a0 = -0.8f + i * 0.16f;
                float a1 = a0 + 0.12f;
                lb.Add(Mathf.Sin(a0) * 0.044f, 0.008f, (Mathf.Cos(a0) - 1f) * 0.03f,
                       Mathf.Sin(a1) * 0.044f, 0.008f, (Mathf.Cos(a1) - 1f) * 0.03f, Color.white);
            }
            return lb.Build("wristTelemetryArc");
        }

        static void BuildOctTube(SolidBuf sb, float r0, float r1, float z0, float z1)
        {
            const int N = 8;
            Vector3[] a = new Vector3[N];
            Vector3[] b = new Vector3[N];
            for (int i = 0; i < N; i++)
            {
                float ang = i * Mathf.PI * 2f / N + Mathf.PI / 8f;
                float cx = Mathf.Cos(ang), cy = Mathf.Sin(ang);
                a[i] = new Vector3(cx * r0, cy * r0 * 0.88f, z0);
                b[i] = new Vector3(cx * r1, cy * r1 * 0.88f, z1);
            }
            for (int i = 0; i < N; i++)
            {
                int j = (i + 1) % N;
                sb.AddQuad(a[i], a[j], b[j], b[i]);
            }
        }

        void RefreshDevices()
        {
            devL = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            devR = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        }

        static float Axis(InputDevice d, InputFeatureUsage<float> u)
        {
            float v = 0f;
            if (d.isValid) d.TryGetFeatureValue(u, out v);
            return v;
        }

        static bool Touch(InputDevice d, InputFeatureUsage<bool> u)
        {
            bool b = false;
            if (d.isValid) d.TryGetFeatureValue(u, out b);
            return b;
        }

        void LateUpdate()
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.rig == null) return;

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (Time.time - devRefreshT > 1.5f) { devRefreshT = Time.time; RefreshDevices(); }

            if (trimMat != null && tintTheme != ZothPal.ThemeIndex)
            {
                tintTheme = ZothPal.ThemeIndex;
                trimMat.SetColor("_Tint", ZothPal.Accent);
            }

            // Highlight conduits bright electric cyan when sprinting/dashing or climbing!
            var pl = ZothPlayer.I;
            bool hyper = pl != null && (pl.IsSprinting || pl.IsDashing || pl.IsClimbing);
            if (conduitMat != null)
            {
                Color wantConduit = hyper ? new Color(0.14f, 0.98f, 1f, 1f) : ZothPal.Accent;
                conduitMat.SetColor("_Tint", wantConduit);
                conduitMat.SetFloat("_Intensity", hyper ? 1.65f : 1.05f);
            }

            // Smooth yaw-following cyber-cloak torso anchored cleanly below/behind headset
            Vector3 headLocal = rt.head != null ? rt.rig.InverseTransformPoint(rt.head.position) : new Vector3(0f, 1.6f, 0f);
            Vector3 headFwd = rt.head != null ? rt.rig.InverseTransformDirection(rt.head.forward) : Vector3.forward;
            headFwd.y = 0f;
            if (headFwd.sqrMagnitude > 1e-4f)
            {
                float targetYaw = Mathf.Atan2(headFwd.x, headFwd.z) * Mathf.Rad2Deg;
                // Gentle deadzone + smooth follow so torso doesn't jitter on tiny head turns
                float diff = Mathf.DeltaAngle(torsoYaw, targetYaw);
                float rate = Mathf.Abs(diff) > 28f ? 10f : 5.5f;
                torsoYaw = Mathf.LerpAngle(torsoYaw, targetYaw, 1f - Mathf.Exp(-rate * dt));
            }
            Quaternion tRot = Quaternion.Euler(0f, torsoYaw, 0f);
            Vector3 backOff = tRot * new Vector3(0f, 0f, -0.075f);
            if (torsoRoot != null)
            {
                torsoRoot.localPosition = new Vector3(headLocal.x + backOff.x, headLocal.y - 0.16f, headLocal.z + backOff.z);
                torsoRoot.localRotation = tRot;
            }
            if (coreNode != null)
                coreNode.localRotation = Quaternion.Euler(0f, 0f, Time.time * (hyper ? 130f : 42f));

            bool climbL = pl != null && (pl.ClimbingL || pl.TouchingWallL);
            bool climbR = pl != null && (pl.ClimbingR || pl.TouchingWallR);

            UpdateHandRig(ref left,  torsoRoot.localPosition, tRot, devL, climbL, dt);
            UpdateHandRig(ref right, torsoRoot.localPosition, tRot, devR, climbR, dt);
            UpdateCombatGear(pl, climbL, climbR, dt);
        }

        void UpdateCombatGear(ZothPlayer pl, bool climbL, bool climbR, float dt)
        {
            bool uiBlocked = (ZothCine.I != null && ZothCine.I.Playing)
                          || (ZothGame.I != null && ZothGame.I.IsDialogueOpen)
                          || (ZothV4Polish.I != null && ZothV4Polish.I.IsMenuOpen)
                          || (ZothDeck.I != null && ZothDeck.I.IsOpen)
                          || (ZothAbilities.I != null && ZothAbilities.I.IsOpen);

            float gripRVal = Axis(devR, CommonUsages.grip);
            float gripLVal = Axis(devL, CommonUsages.grip);
            bool btnB = Touch(devR, CommonUsages.secondaryButton);

            bool wantBlade = !uiBlocked && !climbR && gripRVal > 0.55f && right.hand != null;
            bool wantShield = !uiBlocked && !climbL && (gripLVal > 0.55f || btnB) && left.hand != null;

            // Smooth deploy / retract for Right-Hand 3D Runeblade
            if (wantBlade && !BladeActive)
            {
                ZothHaptics.PulseRight(0.32f, 0.05f);
                if (ZothRuntime.I != null) ZothRuntime.Play2D(ZothRuntime.I.Sfx("talk"), 0.18f);
            }
            BladeActive = wantBlade;
            float targetBladeScale = wantBlade ? 0.68f : 0f;
            bladeScaleT = Mathf.MoveTowards(bladeScaleT, targetBladeScale, dt * 6.5f);
            if (bladeRoot != null)
            {
                bool showBlade = bladeScaleT > 0.02f;
                if (bladeRoot.gameObject.activeSelf != showBlade)
                {
                    bladeRoot.gameObject.SetActive(showBlade);
                    if (!showBlade && bladeTrail != null) bladeTrail.Clear();
                    hasPrevBladeTip = false;
                }
                if (showBlade)
                {
                    bladeRoot.localScale = new Vector3(0.68f, bladeScaleT, 0.68f);
                    BladeBaseWorld = bladeRoot.position;
                    BladeTipWorld = bladeTipT != null ? bladeTipT.position : (bladeRoot.position + bladeRoot.up * (1.44f * bladeScaleT));
                    BladeForwardWorld = right.hand != null ? right.hand.forward : bladeRoot.up;

                    if (hasPrevBladeTip && dt > 0.0005f)
                    {
                        Vector3 delta = BladeTipWorld - prevBladeTipWorld;
                        float rawSpd = delta.magnitude / dt;
                        BladeSpeed = Mathf.Lerp(BladeSpeed, rawSpd, 1f - Mathf.Exp(-18f * dt));
                        if (delta.sqrMagnitude > 1e-6f) BladeSwingDir = delta.normalized;
                    }
                    else
                    {
                        BladeSpeed = 0f;
                    }
                    prevBladeTipWorld = BladeTipWorld;
                    hasPrevBladeTip = true;

                    if (bladeTrail != null)
                        bladeTrail.emitting = wantBlade && BladeSpeed > 0.75f;
                }
                else
                {
                    BladeSpeed = 0f;
                    if (bladeTrail != null) bladeTrail.emitting = false;
                }
            }

            // Smooth deploy / retract for Left-Bracer Holographic Aegis Parry Shield
            if (wantShield && !ShieldRaised)
            {
                ZothHaptics.PulseLeft(0.28f, 0.05f);
            }
            ShieldRaised = wantShield;
            float targetShieldScale = wantShield ? 0.78f : 0f;
            shieldScaleT = Mathf.MoveTowards(shieldScaleT, targetShieldScale, dt * 7.2f);
            if (shieldFlashT > 0f) shieldFlashT = Mathf.Max(0f, shieldFlashT - dt);

            if (shieldRoot != null)
            {
                bool showShield = shieldScaleT > 0.02f;
                if (shieldRoot.gameObject.activeSelf != showShield)
                    shieldRoot.gameObject.SetActive(showShield);
                if (showShield)
                {
                    float flashBoost = 1f + shieldFlashT * 0.42f;
                    shieldRoot.localScale = Vector3.one * (shieldScaleT * flashBoost);
                    ShieldWorldPos = shieldRoot.position;
                    ShieldNormal = shieldRoot.forward;
                    if (shieldRingT != null)
                        shieldRingT.localRotation = Quaternion.Euler(0f, 0f, Time.time * (shieldFlashT > 0f ? 220f : 38f));
                    if (shieldRimMat != null)
                        shieldRimMat.SetFloat("_Intensity", shieldFlashT > 0f ? 2.6f : 1.45f);
                }
            }
        }

        void UpdateHandRig(ref HandRig hr, Vector3 torsoPos, Quaternion torsoRot, InputDevice dev, bool wallContact, float dt)
        {
            if (hr.hand == null) return;

            float s = hr.isLeft ? -1f : 1f;
            Vector3 wrist = hr.hand.localPosition - hr.hand.localRotation * new Vector3(0f, 0f, 0.015f);

            // 1. Dynamic Clavicle Lift when reaching overhead (e.g. climbing skyscrapers!)
            Vector3 baseSh = torsoPos + torsoRot * new Vector3(s * 0.205f, -0.105f, -0.025f);
            float aboveShoulder = Mathf.Clamp01((wrist.y - baseSh.y) / 0.42f);
            Vector3 shoulder = baseSh + torsoRot * new Vector3(s * (-0.015f * aboveShoulder), 0.055f * aboveShoulder, 0.035f * aboveShoulder);

            if (hr.shoulderCap != null)
            {
                hr.shoulderCap.localPosition = shoulder + torsoRot * new Vector3(s * 0.01f, 0.015f, 0f);
                hr.shoulderCap.localRotation = torsoRot * Quaternion.Euler(-aboveShoulder * 18f, 0f, s * (8f - aboveShoulder * 20f));
            }

            // 2. Gimbal-Free Analytical 2-Bone IK with Smooth Pole Blending
            Vector3 delta = wrist - shoulder;
            float maxReach = UpperLen + ForeLen - 0.004f;
            float dist = Mathf.Clamp(delta.magnitude, 0.07f, maxReach);
            Vector3 dir = delta.sqrMagnitude > 1e-5f ? delta.normalized : (torsoRot * Vector3.forward);

            // Blend elbow pole smoothly from outward-down (resting) to forward-down (overhead climbing)
            Vector3 handDown = hr.hand.localRotation * Vector3.down;
            Vector3 torsoPole = torsoRot * Vector3.Lerp(new Vector3(s * 0.72f, -0.78f, -0.32f), new Vector3(s * 0.35f, -0.55f, 0.65f), aboveShoulder);
            Vector3 pole = (torsoPole * 0.72f + handDown * 0.28f).normalized;

            Vector3 bendDir = Vector3.ProjectOnPlane(pole, dir);
            if (bendDir.sqrMagnitude < 1e-4f)
                bendDir = Vector3.ProjectOnPlane(torsoRot * new Vector3(s, -0.5f, -0.5f), dir);
            bendDir.Normalize();

            float cosA = Mathf.Clamp((UpperLen * UpperLen + dist * dist - ForeLen * ForeLen) / (2f * UpperLen * dist), -1f, 1f);
            float adj = UpperLen * cosA;
            float opp = Mathf.Sqrt(Mathf.Max(0f, UpperLen * UpperLen - adj * adj));
            Vector3 elbow = shoulder + dir * adj + bendDir * opp;

            // Continuous anatomical up-vector for Upper Arm (ZERO gimbal flip even vertically!)
            Vector3 upperFwd = (elbow - shoulder).normalized;
            Vector3 upperUp  = Vector3.ProjectOnPlane(-bendDir, upperFwd);
            if (upperUp.sqrMagnitude < 1e-4f) upperUp = torsoRot * Vector3.up;
            PlaceAnatomicalSegment(hr.upperArm, shoulder, elbow, upperUp.normalized);

            // Forearm with smooth anatomical 55% wrist pronation/supination twist!
            Vector3 foreFwd = (wrist - elbow).normalized;
            Vector3 baseForeUp = Vector3.ProjectOnPlane(-bendDir, foreFwd);
            if (baseForeUp.sqrMagnitude < 1e-4f) baseForeUp = upperUp;
            baseForeUp.Normalize();

            Vector3 handUpProj = Vector3.ProjectOnPlane(hr.hand.localRotation * Vector3.up, foreFwd);
            if (handUpProj.sqrMagnitude > 0.02f)
            {
                handUpProj.Normalize();
                float twistAngle = Vector3.SignedAngle(baseForeUp, handUpProj, foreFwd);
                baseForeUp = Quaternion.AngleAxis(twistAngle * 0.58f, foreFwd) * baseForeUp;
            }
            PlaceAnatomicalSegment(hr.forearm, elbow, wrist, baseForeUp);

            if (hr.elbowNode != null)
            {
                hr.elbowNode.localPosition = elbow;
                hr.elbowNode.localRotation = Quaternion.LookRotation((upperFwd + foreFwd).normalized, baseForeUp);
            }

            // 3. Individual 5-Finger 2-Phalanx Live Articulation
            float trig = Axis(dev, CommonUsages.trigger);
            float grip = Axis(dev, CommonUsages.grip);
            float thumb = (Touch(dev, CommonUsages.primaryTouch) || Touch(dev, CommonUsages.secondaryTouch) || Touch(dev, CommonUsages.primary2DAxisTouch)) ? 1f : 0f;

            // Climbing locks fingers into a crisp magnetic wall-claw grip
            if (wallContact && grip > 0.4f) { trig = Mathf.Max(trig, 0.72f); thumb = 0.85f; }

            AnimateFinger(ref hr.index,  trig,  dt);
            AnimateFinger(ref hr.middle, grip,  dt);
            AnimateFinger(ref hr.ring,   grip,  dt);
            AnimateFinger(ref hr.pinky,  grip,  dt);
            AnimateFinger(ref hr.thumb,  thumb, dt);

            // 4. Dorsal Hermetic Sigil & Reactive Palm Core
            float power = Mathf.Max(trig, grip);
            if (hr.sigil != null)
            {
                hr.sigilSpin += (42f + power * 260f + (wallContact ? 180f : 0f)) * dt;
                hr.sigil.localRotation = Quaternion.Euler(90f, hr.sigilSpin, 0f);
                float sc = 1f + power * 0.32f + (wallContact ? 0.25f : 0f);
                hr.sigil.localScale = new Vector3(sc, sc, sc);
            }
            if (hr.palmCore != null)
            {
                float pSc = wallContact ? (1.45f + Mathf.Sin(Time.time * 14f) * 0.18f) : (0.85f + power * 0.4f);
                hr.palmCore.localScale = new Vector3(pSc, pSc, pSc);
                hr.palmCore.localRotation = Quaternion.Euler(90f, -hr.sigilSpin * 0.8f, 0f);
            }
        }

        static void AnimateFinger(ref FingerRig f, float inputVal, float dt)
        {
            if (f.prox == null) return;
            float target = Mathf.Clamp01(inputVal * f.scaleMul);
            f.curl = Mathf.Lerp(f.curl, target, 1f - Mathf.Exp(-22f * dt));
            float pAng = Mathf.Lerp(f.idleAngle, f.maxProx, f.curl);
            float dAng = Mathf.Lerp(f.idleAngle * 0.75f, f.maxDist, f.curl);
            f.prox.localRotation = Quaternion.Euler(pAng, 0f, 0f);
            if (f.dist != null) f.dist.localRotation = Quaternion.Euler(dAng, 0f, 0f);
        }

        static void PlaceAnatomicalSegment(Transform seg, Vector3 a, Vector3 b, Vector3 up)
        {
            if (seg == null) return;
            Vector3 d = b - a;
            float len = d.magnitude;
            if (len < 1e-4f) return;
            seg.localPosition = a;
            seg.localRotation = Quaternion.LookRotation(d / len, up);
            seg.localScale = new Vector3(1f, 1f, len);
        }
    }
}
