using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace Zoth
{
    // =========================================================================
    // ZothRig v8.0 — Crisp Ergonomic VR Visor HUD (HoloGlass + Real 3D HP/EN
    // Bars + Large SDF Text), Interactive Laser-Clickable 2x3 Ability Deck,
    // Distance-Scaled Gate Labels, Zone Title Card, Parkour Flow Gauge, and
    // Hand Tracking + Gate/NPC Trigger Beam.
    // =========================================================================
    public class ZothRig : MonoBehaviour
    {
        public static ZothRig I;

        Transform lh, rh, hud, title, compassBar, flowHud, flowWrist;
        TextMeshPro hudHeaderT, hudBarsT, hudQuestT, hudFlashT;
        ZothUI.UiBar hudHpBar, hudEnBar;
        TextMeshPro titleT, compassT, flowHudT, flowWristT;
        ZothUI.UiBar flowHudBar;

        // Interactive v8.0 2x3 HoloGlass Ability Deck (world-anchored when opened)
        GameObject deckPanelGo;
        TextMeshPro deckHeaderT, deckEnT, deckDescT, deckFooterT;
        ZothUI.UiBar deckEnBar;
        ZothUI.UiButton[] deckSkillBtns;
        ZothUI.UiButton deckPageBtn, deckCloseBtn;
        LineRenderer deckLaser;
        Transform deckCursor;
        int deckHoverIdx = -1; // 0..5 = skill cards, 100 = page btn, 101 = close btn
        bool deckPrevTrig;
        const float DeckW = 1.88f;
        const float DeckH = 1.22f;

        public bool AbilityLaserHandled { get; private set; }

        readonly List<Transform> gateLabelRoots = new List<Transform>();
        readonly List<TextMeshPro> gateLabels = new List<TextMeshPro>();

        Renderer[] hudRenderers, titleRenderers, compassRenderers, flowHudRenderers, flowWristRenderers;
        float compassTick, flowTick, deckRefreshTick;
        bool lhTracked, wasShowingFlowHud, wasShowingFlowWrist;

        public Transform HandL { get { return lh; } }
        public Transform HandR { get { return rh; } }

        LineRenderer beam;
        Material beamMat;

        // v9.0 World-Space Aim-Lock Reticle + Crisp Tooltip (Enemies / NPCs / Portals)
        GameObject aimReticleGo;
        Transform aimReticleRing;
        TextMeshPro aimReticleT;
        Material aimReticleRingMat, aimReticleBorderMat;
        float aimReticleTick;

        InputDevice ld, rd;
        float lastRefresh;
        float titleFade;
        bool warnedRest;

        string abilityMsg;
        float abilityFade;
        string abilityStatus;
        bool abilityOpen;
        int gameVersion = -1;
        int parkourState = -1;
        int flowVersion = -1;

        void Awake() { I = this; }

        void OnDestroy()
        {
            ZothUI.OnTextScaleChanged -= ApplyTextScale;
        }

        void Start()
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.rig == null) { enabled = false; return; }

            BuildHand(ref lh, "ZothHandL");
            BuildHand(ref rh, "ZothHandR");
            BuildHud();
            BuildAbilityDeckPanel();
            BuildAimReticle();
            BuildTitle();
            BuildBeam();

            if (lh != null) { lh.localPosition = new Vector3(-0.25f, 1.05f, 0.35f); lh.localRotation = Quaternion.Euler(20f, 0f, 0f); }
            if (rh != null) { rh.localPosition = new Vector3(0.25f, 1.05f, 0.35f); rh.localRotation = Quaternion.Euler(20f, 0f, 0f); }

            rt.ZoneChanged += OnZone;
            ZothUI.OnTextScaleChanged += ApplyTextScale;
            ApplyTextScale();

            if (rt.current != null) OnZone(rt.current);

            ZothBody.Build(this);
            if (ZothAbilities.I == null) ZothAbilities.Build(this);
            if (ZothDeck.I == null) ZothDeck.Mount(rt.transform);

            Debug.LogError("[Zoth] rig v8.0 SDF HUD + interactive 2x3 Ability Deck up");
        }

        void ApplyTextScale()
        {
            float sc = Mathf.Lerp(1.0f, ZothUI.TextScaleMul, 0.55f);
            if (hud != null) hud.localScale = Vector3.one * sc;
            if (compassBar != null) compassBar.localScale = Vector3.one * sc;
            if (flowHud != null) flowHud.localScale = Vector3.one * sc;
            if (deckPanelGo != null) deckPanelGo.transform.localScale = Vector3.one * sc;
        }

        static bool Btn(InputDevice d, InputFeatureUsage<bool> u)
        {
            bool b = false;
            if (d.isValid) d.TryGetFeatureValue(u, out b);
            return b;
        }

        void Refresh()
        {
            ld = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            rd = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        }

        static bool Looking(Transform head, Vector3 target, float maxDeg)
        {
            if (head == null) return false;
            Vector3 to = target - head.position;
            if (to.sqrMagnitude < 1e-6f) return false;
            return Vector3.Angle(head.forward, to) <= maxDeg;
        }

        static void SetRenderers(Renderer[] rs, bool on)
        {
            if (rs == null) return;
            for (int i = 0; i < rs.Length; i++) if (rs[i] != null) rs[i].enabled = on;
        }

        // ---- Clean hand anchor (no blocky clipping box when Blender sculpted vr_palm exists!) ----
        void BuildHand(ref Transform hand, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(ZothRuntime.I.rig, false);
            hand = go.transform;

            bool hasSculptPalm = ZothUI.LoadModel("vr_palm_L") != null;
            if (!hasSculptPalm)
            {
                var sb = new SolidBuf();
                sb.AddBox(new Vector3(0f, 0f, 0.034f), new Vector3(0.072f, 0.025f, 0.078f));
                var glove = new GameObject("glove");
                glove.transform.SetParent(hand, false);
                glove.AddComponent<MeshFilter>().sharedMesh = sb.Build(name + "_glove");
                var gmr = glove.AddComponent<MeshRenderer>();
                gmr.sharedMaterial = ZothUI.CreateArmorMat(name + ".glove", ZothUI.CurrentArmor.armor, ZothUI.CurrentArmor.trim);
                gmr.shadowCastingMode = ShadowCastingMode.Off;
                gmr.receiveShadows = false;
            }

            // Sleek luminous wrist energy collar ring
            var l = new LineBuf();
            var ring = new List<float>();
            ZothGeo.Ring(ring, 0f, 0f, -0.008f, 0.045f, 18, 1, 'z');
            l.AddFlat(ring, ZothPal.Scale(ZothPal.Accent, 0.95f));
            var lm = new GameObject("lines");
            lm.transform.SetParent(hand, false);
            lm.AddComponent<MeshFilter>().sharedMesh = l.Build(name + "_lines");
            var lr = lm.AddComponent<MeshRenderer>();
            lr.sharedMaterial = ZothMat.Lines(name + ".lines", Color.white, 0.80f, 0.4f, 60f, 0.08f);
            lr.sharedMaterial.SetFloat("_NearMin", 0.02f);
            lr.sharedMaterial.SetFloat("_NearFull", 0.12f);
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
        }

        // ---- Peripheral Visor HUD (Large Crisp SDF + Real Visual 3D HP & EN Bars!) ----
        void BuildHud()
        {
            Transform head = ZothRuntime.I != null && ZothRuntime.I.head != null
                ? ZothRuntime.I.head : ZothRuntime.I.rig;

            // Top-left peripheral RPG Telemetry Card (0.96m x 0.42m at 1.58m, angled gently)
            hud = new GameObject("ZothHud").transform;
            hud.SetParent(head, false);
            hud.localPosition = new Vector3(-0.66f, 0.34f, 1.58f);
            hud.localRotation = Quaternion.Euler(0f, -15f, 0f);

            Material pm, bm;
            ZothUI.CreatePanel(hud, "hudGlass", Vector3.zero, 0.96f, 0.42f,
                new Color(0.010f, 0.018f, 0.036f, 0.84f), ZothPal.GD, true, out pm, out bm);

            hudHeaderT = ZothUI.CreateText(hud, "hudHeader", "THE RELIT CITY  •  LV 1  •  20 BITS",
                new Vector3(0f, 0.145f, -0.010f), 0.90f, 0.09f, 0.46f,
                TextAlignmentOptions.MidlineLeft, ZothPal.GD, true, true, 0.32f);

            // Real Glowing Visual HP Bar (green-gold) & EN Bar (electric cyan)
            hudHpBar = ZothUI.CreateBar(hud, "hpBar", new Vector3(-0.22f, 0.055f, -0.008f), 0.42f, 0.044f,
                new Color(0.22f, 0.92f, 0.48f, 1f), new Color(0.05f, 0.12f, 0.08f, 0.92f));
            hudEnBar = ZothUI.CreateBar(hud, "enBar", new Vector3(0.24f, 0.055f, -0.008f), 0.40f, 0.044f,
                new Color(0.18f, 0.90f, 1.0f, 1f), new Color(0.04f, 0.10f, 0.16f, 0.92f));

            hudBarsT = ZothUI.CreateText(hud, "hudBars", "HP 60/60        EN 30/30",
                new Vector3(0f, -0.008f, -0.010f), 0.90f, 0.075f, 0.39f,
                TextAlignmentOptions.MidlineLeft, ZothPal.BONE, true, true, 0.28f);

            hudQuestT = ZothUI.CreateText(hud, "hudQuest", "> Talk to Vigil in the plaza",
                new Vector3(0f, -0.095f, -0.010f), 0.90f, 0.11f, 0.40f,
                TextAlignmentOptions.TopLeft, new Color(0.95f, 0.94f, 0.88f, 1f), false, true, 0.30f);

            hudFlashT = ZothUI.CreateText(hud, "hudFlash", "",
                new Vector3(0f, -0.175f, -0.010f), 0.90f, 0.065f, 0.38f,
                TextAlignmentOptions.MidlineLeft, new Color(0.24f, 0.96f, 1.0f, 1f), true, true, 0.28f);

            hudRenderers = hud.GetComponentsInChildren<Renderer>(true);
            SetRenderers(hudRenderers, true);

            // Top-right peripheral circular gold radar minimap
            ZothRadar.Attach(head);

            // Top-center large crisp compass pill
            compassBar = new GameObject("ZothCompass").transform;
            compassBar.SetParent(head, false);
            compassBar.localPosition = new Vector3(0f, 0.42f, 1.58f);
            compassBar.localRotation = Quaternion.identity;
            ZothUI.CreatePanel(compassBar, "compassGlass", Vector3.zero, 0.86f, 0.135f,
                new Color(0.010f, 0.018f, 0.036f, 0.82f), ZothPal.GD, true, out pm, out bm);
            compassT = ZothUI.CreateText(compassBar, "compassTxt", "W  •  [ N 000° ]  •  E",
                new Vector3(0f, 0f, -0.010f), 0.82f, 0.11f, 0.50f,
                TextAlignmentOptions.Center, ZothPal.GD, true, true, 0.34f);
            compassRenderers = compassBar.GetComponentsInChildren<Renderer>(true);
            SetRenderers(compassRenderers, true);

            // Lower-center Parkour Flow Momentum bar (visible while chaining moves)
            flowHud = new GameObject("ZothFlowHud").transform;
            flowHud.SetParent(head, false);
            flowHud.localPosition = new Vector3(0f, -0.36f, 1.55f);
            flowHud.localRotation = Quaternion.Euler(8f, 0f, 0f);
            ZothUI.CreatePanel(flowHud, "flowGlass", Vector3.zero, 0.82f, 0.19f,
                new Color(0.010f, 0.022f, 0.044f, 0.86f), new Color(0.18f, 0.94f, 1f, 1f), true, out pm, out bm);
            flowHudT = ZothUI.CreateText(flowHud, "flowTxt", "",
                new Vector3(0f, 0.032f, -0.010f), 0.78f, 0.09f, 0.46f,
                TextAlignmentOptions.Center, new Color(0.22f, 0.96f, 1f, 1f), true, true, 0.30f);
            flowHudBar = ZothUI.CreateBar(flowHud, "flowBar", new Vector3(0f, -0.045f, -0.008f), 0.72f, 0.040f,
                new Color(0.18f, 0.94f, 1f, 1f), new Color(0.04f, 0.10f, 0.16f, 0.90f));
            flowHudRenderers = flowHud.GetComponentsInChildren<Renderer>(true);
            SetRenderers(flowHudRenderers, false);

            // Diegetic left-wrist RPG Quick-Watch (LV · HP · EN · FLOW)
            if (lh != null)
            {
                flowWrist = new GameObject("ZothFlowWrist").transform;
                flowWrist.SetParent(lh, false);
                flowWrist.localPosition = new Vector3(0f, 0.064f, -0.01f);
                ZothUI.CreatePanel(flowWrist, "wristGlass", Vector3.zero, 0.25f, 0.105f,
                    new Color(0.010f, 0.020f, 0.042f, 0.90f), ZothPal.GD, true, out pm, out bm);
                flowWristT = ZothUI.CreateText(flowWrist, "wristTxt", "",
                    new Vector3(0f, 0f, -0.006f), 0.23f, 0.095f, 0.23f,
                    TextAlignmentOptions.Center, ZothPal.GD, true, true, 0.14f);
                flowWristRenderers = flowWrist.GetComponentsInChildren<Renderer>(true);
                SetRenderers(flowWristRenderers, false);
            }
        }

        void BuildAimReticle()
        {
            aimReticleGo = new GameObject("ZothAimReticle");
            aimReticleGo.transform.SetParent(ZothRuntime.I.transform, false);

            var rGo = new GameObject("ring");
            rGo.transform.SetParent(aimReticleGo.transform, false);
            var lb = new LineBuf();
            var ring = new List<float>();
            ZothGeo.Ring(ring, 0f, 0f, 0f, 0.22f, 20, 1, 'z');
            lb.AddFlat(ring, Color.white);
            lb.Add(-0.30f, 0f, 0f, -0.17f, 0f, 0f, Color.white);
            lb.Add( 0.17f, 0f, 0f,  0.30f, 0f, 0f, Color.white);
            lb.Add(0f, -0.30f, 0f, 0f, -0.17f, 0f, Color.white);
            lb.Add(0f,  0.17f, 0f, 0f,  0.30f, 0f, Color.white);
            rGo.AddComponent<MeshFilter>().sharedMesh = lb.Build("aimReticleRing");
            var rmr = rGo.AddComponent<MeshRenderer>();
            aimReticleRingMat = ZothMat.Lines("aimReticleRingMat", ZothPal.GD, 1.55f, 2f, 80f, 0.2f);
            rmr.sharedMaterial = aimReticleRingMat;
            rmr.shadowCastingMode = ShadowCastingMode.Off;
            rmr.receiveShadows = false;
            aimReticleRing = rGo.transform;

            Material pm;
            ZothUI.CreatePanel(aimReticleGo.transform, "tipBg", new Vector3(0f, -0.36f, 0.006f), 1.32f, 0.22f,
                new Color(0.010f, 0.018f, 0.036f, 0.88f), ZothPal.GD, true, out pm, out aimReticleBorderMat);
            aimReticleT = ZothUI.CreateText(aimReticleGo.transform, "tipTxt", "",
                new Vector3(0f, -0.36f, -0.008f), 1.24f, 0.18f, 0.62f,
                TextAlignmentOptions.Center, ZothPal.CORE, true, true, 0.36f);

            aimReticleGo.SetActive(false);
        }

        // ---- v8.0 Interactive 2x3 HoloGlass Ability Deck (Replaces tiny 6.9mm text wall!) ----
        void BuildAbilityDeckPanel()
        {
            deckPanelGo = new GameObject("ZothAbilityDeckPanel");
            deckPanelGo.transform.SetParent(ZothRuntime.I.transform, false);

            Material pm, bm;
            ZothUI.CreatePanel(deckPanelGo.transform, "deckGlass", Vector3.zero, DeckW, DeckH,
                new Color(0.010f, 0.018f, 0.036f, 0.90f), ZothPal.GD, true, out pm, out bm);

            float hw = DeckW * 0.5f, hh = DeckH * 0.5f;

            deckHeaderT = ZothUI.CreateText(deckPanelGo.transform, "deckHeader", "ABILITY DECK  •  1NC0GN30",
                new Vector3(-hw + 0.56f, hh - 0.095f, -0.014f), 1.04f, 0.11f, 0.68f,
                TextAlignmentOptions.MidlineLeft, ZothPal.GD, true, true, 0.44f);

            deckPageBtn = ZothUI.CreateButton(deckPanelGo.transform, "btnPage",
                new Vector2(hw - 0.46f, hh - 0.095f), -0.012f, 0.36f, 0.105f, "PAGE 1 / 2", 0.48f,
                new Color(0.18f, 0.90f, 1f, 1f), ZothPal.GD, new Color(0.22f, 0.95f, 1f, 1f));

            deckCloseBtn = ZothUI.CreateButton(deckPanelGo.transform, "btnClose",
                new Vector2(hw - 0.14f, hh - 0.095f), -0.012f, 0.22f, 0.105f, "CLOSE", 0.48f,
                ZothPal.RED2, ZothPal.RED, ZothPal.BONE);

            // Live Energy Gauge Bar across top
            deckEnBar = ZothUI.CreateBar(deckPanelGo.transform, "deckEnBar",
                new Vector3(-0.22f, hh - 0.205f, -0.010f), 1.24f, 0.058f,
                new Color(0.18f, 0.94f, 1.0f, 1f), new Color(0.04f, 0.09f, 0.16f, 0.94f));
            deckEnT = ZothUI.CreateText(deckPanelGo.transform, "deckEnTxt", "EN 30 / 30",
                new Vector3(hw - 0.24f, hh - 0.205f, -0.014f), 0.38f, 0.08f, 0.50f,
                TextAlignmentOptions.Center, new Color(0.24f, 0.96f, 1.0f, 1f), true, true, 0.32f);

            // 6 HUGE Clickable Skill Cards (2 cols x 3 rows)
            deckSkillBtns = new ZothUI.UiButton[6];
            float cardW = 0.85f;
            float cardH = 0.205f;
            float colGap = 0.055f;
            float rowGap = 0.032f;
            float startY = 0.21f;

            for (int i = 0; i < 6; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float cx = (col == 0 ? -1f : 1f) * (cardW * 0.5f + colGap * 0.5f);
                float cy = startY - row * (cardH + rowGap);
                deckSkillBtns[i] = ZothUI.CreateButton(deckPanelGo.transform, "skillCard_" + i,
                    new Vector2(cx, cy), -0.012f, cardW, cardH, "", 0.54f,
                    ZothPal.DG, new Color(0.20f, 0.95f, 1f, 1f), ZothPal.BONE,
                    TextAlignmentOptions.MidlineLeft, true);
            }

            // Large Selected Skill Description Banner
            ZothUI.CreatePanel(deckPanelGo.transform, "descBox", new Vector3(0f, -hh + 0.195f, -0.008f),
                DeckW - 0.10f, 0.175f, new Color(0.016f, 0.028f, 0.052f, 0.88f), ZothPal.DG, true, out pm, out bm);

            deckDescT = ZothUI.CreateText(deckPanelGo.transform, "deckDesc", "",
                new Vector3(0f, -hh + 0.195f, -0.014f), DeckW - 0.18f, 0.15f, 0.52f,
                TextAlignmentOptions.Center, ZothPal.CORE, true, true, 0.34f);

            deckFooterT = ZothUI.CreateText(deckPanelGo.transform, "deckFooter",
                "POINT LASER + TRIGGER TO CAST ANY SKILL  •  [Y] NEXT SKILL  •  [X / B] CLOSE",
                new Vector3(0f, -hh + 0.055f, -0.014f), DeckW - 0.10f, 0.075f, 0.40f,
                TextAlignmentOptions.Center, new Color(0.70f, 0.88f, 0.98f, 1f), true, true, 0.28f);

            // Dedicated Ability Deck Laser + Cursor
            var lGo = new GameObject("ZothAbilityLaser");
            lGo.transform.SetParent(ZothRuntime.I.transform, false);
            deckLaser = lGo.AddComponent<LineRenderer>();
            deckLaser.positionCount = 2;
            deckLaser.startWidth = 0.008f;
            deckLaser.endWidth = 0.004f;
            deckLaser.useWorldSpace = true;
            var lsh = Shader.Find("Sprites/Default");
            deckLaser.sharedMaterial = new Material(lsh != null ? lsh : ZothMat.Lattice);
            deckLaser.startColor = new Color(0.20f, 0.95f, 1f, 0.95f);
            deckLaser.endColor = ZothPal.GD;
            deckLaser.enabled = false;

            var cGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cGo.name = "ZothAbilityCursor";
            var cc = cGo.GetComponent<Collider>();
            if (cc != null) Destroy(cc);
            cGo.transform.SetParent(deckPanelGo.transform, false);
            cGo.transform.localScale = Vector3.one * 0.022f;
            var cmr = cGo.GetComponent<MeshRenderer>();
            cmr.sharedMaterial = ZothUI.CreateEmissivePbrMat("abCursorMat", ZothPal.GD, 2.2f, 0f, false);
            cmr.shadowCastingMode = ShadowCastingMode.Off;
            cmr.receiveShadows = false;
            deckCursor = cGo.transform;
            deckCursor.gameObject.SetActive(false);

            deckPanelGo.SetActive(false);
        }

        void PlaceAbilityDeckInFrontOfHead()
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.head == null || deckPanelGo == null) return;
            Vector3 fwd = Vector3.ProjectOnPlane(rt.head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            deckPanelGo.transform.position = rt.head.position + fwd * 1.48f + Vector3.up * -0.06f;
            deckPanelGo.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
        }

        void RefreshAbilityDeckUI()
        {
            var ab = ZothAbilities.I;
            if (ab == null || deckSkillBtns == null) return;

            int page = ab.Page;
            int perPage = ab.PerPageCount;
            int start = page * perPage;

            if (deckEnBar != null) deckEnBar.SetFill(ab.Energy / Mathf.Max(1f, ab.MaxEnergy));
            if (deckEnT != null) deckEnT.text = "EN " + Mathf.RoundToInt(ab.Energy) + " / " + Mathf.RoundToInt(ab.MaxEnergy);
            if (deckPageBtn != null)
            {
                deckPageBtn.label.text = "PAGE " + (page + 1) + " / " + ab.PageCount;
                deckPageBtn.SetVisual(deckHoverIdx == 100, false);
            }
            if (deckCloseBtn != null) deckCloseBtn.SetVisual(deckHoverIdx == 101, false);

            int descIdx = (deckHoverIdx >= 0 && deckHoverIdx < 6 && start + deckHoverIdx < ab.SkillCount)
                ? (start + deckHoverIdx)
                : ab.SelectedIndex;

            for (int i = 0; i < 6; i++)
            {
                int idx = start + i;
                bool valid = idx < ab.SkillCount;
                deckSkillBtns[i].root.SetActive(valid);
                if (!valid) continue;

                string sName, sDesc;
                int sCost;
                float sCd;
                Color sCol;
                bool canAfford;
                ab.GetSkillInfo(idx, out sName, out sDesc, out sCost, out sCd, out sCol, out canAfford);

                string status = sCd > 0.05f
                    ? string.Format("<color=#FF6B6B>CD {0:F1}s</color>", sCd)
                    : (canAfford ? string.Format("<color=#38E8FF>{0} EN</color>", sCost) : string.Format("<color=#FF5555>NEED {0} EN</color>", sCost));

                bool isSel = idx == ab.SelectedIndex;
                bool isHov = deckHoverIdx == i;
                deckSkillBtns[i].idleAccent = canAfford && sCd <= 0.05f ? sCol : ZothPal.DDG;
                deckSkillBtns[i].label.text = string.Format("  <b>{0}</b>   [{1}]\n  <size=72%><color=#CBD5E1>{2}</color></size>",
                    sName.ToUpperInvariant(), status, sDesc);
                deckSkillBtns[i].SetVisual(isHov, isSel);
            }

            string dName, dDesc; int dCost; float dCd; Color dCol; bool dAff;
            ab.GetSkillInfo(descIdx, out dName, out dDesc, out dCost, out dCd, out dCol, out dAff);
            if (deckDescT != null)
                deckDescT.text = string.Format("<color=#FBBF24>{0}</color> ({1} EN)  —  {2}", dName.ToUpperInvariant(), dCost, dDesc);
        }

        void UpdateAbilityDeckInteraction(bool open)
        {
            AbilityLaserHandled = false;
            if (deckPanelGo == null) return;

            if (deckPanelGo.activeSelf != open)
            {
                deckPanelGo.SetActive(open);
                if (open)
                {
                    PlaceAbilityDeckInFrontOfHead();
                    deckHoverIdx = -1;
                    RefreshAbilityDeckUI();
                }
                else
                {
                    if (deckLaser != null) deckLaser.enabled = false;
                    if (deckCursor != null) deckCursor.gameObject.SetActive(false);
                }
            }

            if (!open) return;

            deckRefreshTick -= Time.deltaTime;
            if (deckRefreshTick <= 0f)
            {
                deckRefreshTick = 0.12f;
                RefreshAbilityDeckUI();
            }

            Transform ptr = rh != null ? rh : lh;
            int newHover = -1;
            if (ptr != null && deckLaser != null)
            {
                Plane plane = new Plane(-deckPanelGo.transform.forward, deckPanelGo.transform.position);
                float enter;
                if (plane.Raycast(new Ray(ptr.position, ptr.forward), out enter) && enter > 0.05f && enter < 5.5f)
                {
                    Vector3 worldHit = ptr.position + ptr.forward * enter;
                    Vector3 localHit = deckPanelGo.transform.InverseTransformPoint(worldHit);
                    if (Mathf.Abs(localHit.x) <= DeckW * 0.56f && Mathf.Abs(localHit.y) <= DeckH * 0.56f)
                    {
                        deckLaser.enabled = true;
                        deckLaser.SetPosition(0, ptr.position);
                        deckLaser.SetPosition(1, worldHit);
                        if (deckCursor != null)
                        {
                            deckCursor.gameObject.SetActive(true);
                            deckCursor.localPosition = new Vector3(localHit.x, localHit.y, -0.022f);
                        }
                        Vector2 pt = new Vector2(localHit.x, localHit.y);
                        if (deckPageBtn.localRect.Contains(pt)) newHover = 100;
                        else if (deckCloseBtn.localRect.Contains(pt)) newHover = 101;
                        else
                        {
                            for (int i = 0; i < 6; i++)
                            {
                                if (deckSkillBtns[i].root.activeSelf && deckSkillBtns[i].localRect.Contains(pt))
                                {
                                    newHover = i;
                                    break;
                                }
                            }
                        }
                    }
                    else
                    {
                        deckLaser.enabled = false;
                        if (deckCursor != null) deckCursor.gameObject.SetActive(false);
                    }
                }
                else
                {
                    deckLaser.enabled = false;
                    if (deckCursor != null) deckCursor.gameObject.SetActive(false);
                }
            }

            if (newHover != deckHoverIdx)
            {
                deckHoverIdx = newHover;
                if (deckHoverIdx >= 0) ZothHaptics.PulseRight(0.08f, 0.02f);
                RefreshAbilityDeckUI();
            }

            bool trig = Btn(rd, CommonUsages.triggerButton) || Btn(ld, CommonUsages.triggerButton);
            bool trigEdge = trig && !deckPrevTrig;
            deckPrevTrig = trig;

            if (deckHoverIdx >= 0) AbilityLaserHandled = true;

            if (trigEdge && deckHoverIdx >= 0 && ZothAbilities.I != null)
            {
                if (deckHoverIdx == 100)
                {
                    ZothAbilities.I.NextPage();
                    RefreshAbilityDeckUI();
                }
                else if (deckHoverIdx == 101)
                {
                    ZothAbilities.I.Close();
                }
                else
                {
                    int skillIdx = ZothAbilities.I.Page * ZothAbilities.I.PerPageCount + deckHoverIdx;
                    ZothAbilities.I.SelectAndCast(skillIdx);
                    RefreshAbilityDeckUI();
                }
            }
        }

        void UpdateHud()
        {
            var rt = ZothRuntime.I;
            if (hudHeaderT == null || rt == null || rt.current == null) return;

            var g = ZothGame.I;
            var ab = ZothAbilities.I;
            var pl = ZothPlayer.I;

            string modeTag = "";
            var bd = ZothBody.I;
            if (bd != null && bd.BladeActive && bd.ShieldRaised) modeTag = "  [BLADE+AEGIS]";
            else if (bd != null && bd.BladeActive) modeTag = "  [RUNEBLADE]";
            else if (bd != null && bd.ShieldRaised) modeTag = "  [AEGIS]";
            else if (pl != null)
            {
                if (pl.IsGrappling) modeTag = "  [GRAPPLE]";
                else if (pl.IsWallRunning) modeTag = "  [WALL-RUN]";
                else if (pl.IsDashing) modeTag = "  [DASH]";
                else if (pl.IsClimbing) modeTag = "  [CLIMB]";
                else if (pl.IsSprinting) modeTag = "  [SPRINT]";
            }

            if (g != null)
            {
                hudHeaderT.text = string.Format("{0}{1}   •   LV {2}   •   ◆ {3} BITS",
                    rt.current.name.ToUpperInvariant(), modeTag, g.level, g.bits);
                float hp01 = g.hp / Mathf.Max(1f, (float)g.maxHp);
                if (hudHpBar != null)
                    hudHpBar.SetFill(hp01, hp01 < 0.30f ? ZothPal.RED : new Color(0.22f, 0.92f, 0.48f, 1f));

                int enCur = ab != null ? Mathf.RoundToInt(ab.Energy) : 30;
                int enMax = ab != null ? Mathf.RoundToInt(ab.MaxEnergy) : 30;
                if (hudEnBar != null) hudEnBar.SetFill(enCur / Mathf.Max(1f, (float)enMax));

                string crewStr = g.crew.Count > 0 ? ("   CREW: " + g.crew.Count + "/3") : "";
                hudBarsT.text = string.Format("HP {0}/{1}      EN {2}/{3}{4}", g.hp, g.maxHp, enCur, enMax, crewStr);
                hudQuestT.text = g.ActiveQuestStep;
            }
            else
            {
                hudHeaderT.text = rt.current.name.ToUpperInvariant() + modeTag;
                hudBarsT.text = "";
                hudQuestT.text = "";
            }

            if (abilityFade > 0f && !string.IsNullOrEmpty(abilityMsg))
                hudFlashT.text = ">> " + abilityMsg;
            else if (pl != null && pl.FlowActive)
                hudFlashT.text = string.Format("FLOW {0}x (+{1}% SPD)  •  BEST {2}x", pl.FlowChain, pl.FlowBoostPercent, pl.BestFlowChain);
            else
                hudFlashT.text = "[MENU] RPG SHEET   •   [X] ABILITIES";
        }

        public void Flash(string msg) { FlashAbility(msg, 3f); }

        public void FlashAbility(string msg, float dur = 2.6f)
        {
            abilityMsg = string.IsNullOrEmpty(msg) ? null : msg;
            abilityFade = abilityMsg != null ? dur : 0f;
            if (hudHeaderT != null) UpdateHud();
        }

        // ---- Zone Arrival Title Card (Large Crisp SDF on HoloGlass) ----
        void BuildTitle()
        {
            var go = new GameObject("ZothTitle");
            go.transform.SetParent(ZothRuntime.I.rig, false);
            title = go.transform;
            Material pm, bm;
            ZothUI.CreatePanel(title, "titleGlass", Vector3.zero, 2.25f, 0.62f,
                new Color(0.010f, 0.018f, 0.036f, 0.88f), ZothPal.GD, true, out pm, out bm);
            titleT = ZothUI.CreateText(title, "titleTxt", "", new Vector3(0f, 0f, -0.014f),
                2.12f, 0.54f, 1.35f, TextAlignmentOptions.Center, ZothPal.BONE, true, true, 0.68f);
            titleRenderers = title.GetComponentsInChildren<Renderer>(true);
            SetRenderers(titleRenderers, false);
            title.gameObject.SetActive(false);
        }

        void OnZone(ZothZone z)
        {
            if (z == null) return;
            if (titleT != null)
            {
                titleT.text = string.Format("<color=#FBBF24>{0}</color>\n<size=58%><color=#38E8FF>{1}</color></size>",
                    z.name.ToUpperInvariant(), z.sub.ToUpperInvariant());
                if (title != null) title.gameObject.SetActive(true);
            }
            titleFade = 5.5f;
            UpdateHud();
            BuildGateLabels(z);
            Debug.LogError("[Zoth] HUD -> " + z.name + " | " + z.sub);
        }

        // ---- Large Crisp Distance-Scaled Floating Gate Labels ----
        void BuildGateLabels(ZothZone z)
        {
            for (int i = 0; i < gateLabelRoots.Count; i++)
                if (gateLabelRoots[i] != null) Destroy(gateLabelRoots[i].gameObject);
            gateLabelRoots.Clear();
            gateLabels.Clear();
            if (z == null) return;

            for (int i = 0; i < z.portals.Count; i++)
            {
                var p = z.portals[i];
                var go = new GameObject("gate_" + i);
                go.transform.SetParent(z.root.transform, false);
                go.transform.localPosition = p.pos + new Vector3(0f, 3.65f, 0f);

                Color accent = p.locked ? ZothPal.ASH : (p.play ? new Color(0.20f, 0.94f, 1f, 1f) : ZothPal.GD);
                Material pm, bm;
                ZothUI.CreatePanel(go.transform, "gateGlass", Vector3.zero, 1.85f, 0.48f,
                    new Color(0.010f, 0.018f, 0.036f, 0.88f), accent, true, out pm, out bm);

                string mainLbl = p.locked
                    ? "LOCKED GATE"
                    : (string.IsNullOrEmpty(p.label) ? p.target.ToUpperInvariant() : p.label.ToUpperInvariant());
                string subLbl = p.locked ? "PROGRESS STORY TO UNLOCK" : (p.play ? "[R-TRIG] LAUNCH LAB / ACT" : "[R-TRIG] TRAVEL PORTAL");

                var tmp = ZothUI.CreateText(go.transform, "gateTxt",
                    string.Format("<b>{0}</b>\n<size=58%><color=#94E2FF>{1}</color></size>", mainLbl, subLbl),
                    new Vector3(0f, 0f, -0.012f), 1.76f, 0.42f, 0.95f,
                    TextAlignmentOptions.Center, p.locked ? ZothPal.ASH : ZothPal.CORE, true, true, 0.48f);

                gateLabelRoots.Add(go.transform);
                gateLabels.Add(tmp);
            }
        }

        void BuildBeam()
        {
            var go = new GameObject("ZothBeam");
            go.transform.SetParent(ZothRuntime.I.rig, false);
            beam = go.AddComponent<LineRenderer>();
            beam.positionCount = 2;
            beam.useWorldSpace = true;
            beam.widthMultiplier = 0.012f;
            beam.numCapVertices = 2;
            beam.shadowCastingMode = ShadowCastingMode.Off;
            beam.receiveShadows = false;
            beamMat = ZothMat.Lines("beam", ZothPal.Accent, 0.9f, 40f, 400f, 0f);
            beam.material = beamMat;
            beam.enabled = false;
        }

        void Update()
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.rig == null || rt.head == null) return;

            if (Time.time - lastRefresh > 1.5f) { lastRefresh = Time.time; Refresh(); }

            lhTracked = Pose(ld, lh, -1f);
            Pose(rd, rh, 1f);

            bool cineOn = ZothCine.I != null && ZothCine.I.Playing;
            bool menuOn = ZothV4Polish.I != null && ZothV4Polish.I.IsMenuOpen;
            bool hideVisor = cineOn || (ZothGame.I != null && ZothGame.I.IsDialogueOpen) || menuOn;
            if (hud != null) SetRenderers(hudRenderers, !hideVisor);
            if (compassBar != null) SetRenderers(compassRenderers, !hideVisor);
            if (ZothRadar.I != null) ZothRadar.I.SetVisible(!hideVisor);

            if (!hideVisor && compassT != null && rt.current != null)
            {
                compassTick -= Time.deltaTime;
                if (compassTick <= 0f)
                {
                    compassTick = 0.10f;
                    UpdateCompass(rt);
                }
            }

            if (title != null && title.gameObject.activeSelf)
            {
                titleFade -= Time.deltaTime;
                if (titleFade <= 0f)
                {
                    title.gameObject.SetActive(false);
                    SetRenderers(titleRenderers, false);
                }
                else
                {
                    float a = Mathf.Clamp01(titleFade / 1.5f);
                    title.transform.position = rt.head.position + Vector3.ProjectOnPlane(rt.head.forward, Vector3.up).normalized * 3.1f + Vector3.up * 0.25f;
                    title.rotation = Quaternion.LookRotation(title.position - rt.head.position, Vector3.up);
                    if (titleT != null) { var c = titleT.color; c.a = a; titleT.color = c; }
                    SetRenderers(titleRenderers, !cineOn && Looking(rt.head, title.position, 48f));
                }
            }

            // Distance-scaled crisp Gate Labels (readable from 40m away!)
            Vector3 eye = rt.head.position;
            for (int i = 0; i < gateLabelRoots.Count; i++)
            {
                var gr = gateLabelRoots[i];
                if (gr == null) continue;
                float dist = Vector3.Distance(eye, gr.position);
                bool show = dist < 48f;
                if (gr.gameObject.activeSelf != show) gr.gameObject.SetActive(show);
                if (show)
                {
                    gr.rotation = Quaternion.LookRotation(gr.position - eye, Vector3.up);
                    float sc = Mathf.Clamp(dist * 0.16f, 0.95f, 3.4f) * ZothUI.TextScaleMul;
                    gr.localScale = Vector3.one * sc;
                }
            }

            if (abilityFade > 0f)
            {
                abilityFade -= Time.deltaTime;
                if (abilityFade <= 0f)
                {
                    abilityFade = 0f;
                    abilityMsg = null;
                    if (hudHeaderT != null) UpdateHud();
                }
            }

            var ab = ZothAbilities.I;
            string abStatus = ab != null ? ab.StatusLine : null;
            bool abOpen = ab != null && ab.IsOpen && !cineOn && !menuOn;
            UpdateAbilityDeckInteraction(abOpen);

            int gv = ZothGame.I != null ? ZothGame.I.StateVersion : 0;
            var pl = ZothPlayer.I;
            var bd = ZothBody.I;
            int pk = (pl == null ? 0 : ((pl.IsGrappling ? 16 : 0) | (pl.IsWallRunning ? 8 : 0) | (pl.IsDashing ? 4 : 0) | (pl.IsClimbing ? 2 : 0) | (pl.IsSprinting ? 1 : 0)))
                   | (bd != null && bd.BladeActive ? 32 : 0)
                   | (bd != null && bd.ShieldRaised ? 64 : 0);
            int fv = pl != null ? pl.FlowStateVersion : 0;
            if (abOpen != abilityOpen || !string.Equals(abStatus, abilityStatus) || gv != gameVersion || pk != parkourState || fv != flowVersion)
            {
                abilityOpen = abOpen;
                abilityStatus = abStatus;
                gameVersion = gv;
                parkourState = pk;
                flowVersion = fv;
                if (hudHeaderT != null) UpdateHud();
                flowTick = 0f;
            }

            UpdateFlowIndicator(rt, pl, hideVisor, abOpen);
            UpdateAimReticle(rt, hideVisor || abOpen);
            Beam();
        }

        void UpdateAimReticle(ZothRuntime rt, bool hidden)
        {
            if (aimReticleGo == null) return;
            bool deckOpen = ZothDeck.I != null && ZothDeck.I.IsOpen;
            if (hidden || deckOpen || rh == null || rt.head == null || rt.current == null)
            {
                if (aimReticleGo.activeSelf) aimReticleGo.SetActive(false);
                return;
            }

            aimReticleTick -= Time.deltaTime;
            if (aimReticleTick > 0f)
            {
                if (aimReticleGo.activeSelf)
                {
                    aimReticleGo.transform.rotation = Quaternion.LookRotation(aimReticleGo.transform.position - rt.head.position, Vector3.up);
                    if (aimReticleRing != null) aimReticleRing.localRotation = Quaternion.Euler(0f, 0f, Time.time * 65f);
                }
                return;
            }
            aimReticleTick = 0.06f;

            Vector3 from = rh.position;
            Vector3 dir = rh.forward;
            Vector3 hitWorld = Vector3.zero;
            string tip = null;
            Color col = ZothPal.GD;

            // Priority 1: Aimed Enemy
            if (ZothCombat.I != null)
            {
                var en = ZothCombat.I.FindAimedEnemy(from, dir, 30f);
                if (en != null && en.root != null)
                {
                    hitWorld = en.root.transform.position + (en.type == "copy" ? Vector3.up * 1.15f : Vector3.zero);
                    bool bladeOut = ZothBody.I != null && ZothBody.I.BladeActive;
                    tip = (bladeOut ? "SLASH / WAVE: " : "[R-TRIG] STRIKE: ") + en.name;
                    col = ZothPal.RED;
                }
            }

            // Priority 2: Aimed NPC within talk distance
            if (tip == null)
            {
                Vector3 npcWp;
                string npcId = ZothAgentArt.FindAimedNpc(rt.head.position, from, dir, 8.5f, out npcWp);
                if (!string.IsNullOrEmpty(npcId))
                {
                    hitWorld = npcWp;
                    tip = "[R-TRIG] TALK: " + ZothCine.LabelOf(npcId).ToUpperInvariant();
                    col = new Color(0.20f, 0.94f, 1.0f, 1f);
                }
            }

            // Priority 3: Aimed unlocked Portal within 24m
            if (tip == null)
            {
                var ps = rt.current.portals;
                float best = 24f;
                for (int i = 0; i < ps.Count; i++)
                {
                    var p = ps[i];
                    if (p.locked) continue;
                    Vector3 wp = rt.current.ToWorld(p.pos) + Vector3.up * 1.75f;
                    Vector3 to = wp - from;
                    float along = Vector3.Dot(to, dir);
                    if (along < 1.0f || along > best) continue;
                    float perp = (to - dir * along).magnitude;
                    if (perp < p.radius + 0.95f)
                    {
                        best = along;
                        hitWorld = wp;
                        string lbl = string.IsNullOrEmpty(p.label) ? p.target.ToUpperInvariant() : p.label.ToUpperInvariant();
                        tip = (p.play ? "[R-TRIG] LAUNCH: " : "[R-TRIG] ENTER: ") + lbl;
                        col = ZothPal.GD;
                    }
                }
            }

            if (tip == null)
            {
                if (aimReticleGo.activeSelf) aimReticleGo.SetActive(false);
                return;
            }

            if (!aimReticleGo.activeSelf) aimReticleGo.SetActive(true);
            Vector3 toEye = (rt.head.position - hitWorld).normalized;
            aimReticleGo.transform.position = hitWorld + toEye * 0.55f;
            aimReticleGo.transform.rotation = Quaternion.LookRotation(aimReticleGo.transform.position - rt.head.position, Vector3.up);
            float dist = Vector3.Distance(rt.head.position, aimReticleGo.transform.position);
            float sc = Mathf.Clamp(dist * 0.13f, 0.52f, 1.75f) * ZothUI.TextScaleMul;
            aimReticleGo.transform.localScale = Vector3.one * sc;

            if (aimReticleRing != null) aimReticleRing.localRotation = Quaternion.Euler(0f, 0f, Time.time * 65f);
            if (aimReticleRingMat != null) aimReticleRingMat.SetColor("_Tint", col);
            if (aimReticleBorderMat != null) aimReticleBorderMat.SetColor("_Tint", col);
            if (aimReticleT != null)
            {
                aimReticleT.text = tip;
                aimReticleT.color = Color.Lerp(col, Color.white, 0.35f);
            }
        }

        static Color FlowColor(int chain)
        {
            if (chain >= 5) return ZothPal.CORE;
            if (chain >= 3) return ZothPal.Accent;
            return new Color(0.18f, 0.95f, 1f, 1f);
        }

        void UpdateFlowIndicator(ZothRuntime rt, ZothPlayer pl, bool hideVisor, bool abOpen)
        {
            bool active = pl != null && pl.FlowActive;
            bool shieldOn = ZothBody.I != null && ZothBody.I.ShieldRaised;
            bool showHud = !hideVisor && !abOpen && active && flowHudT != null;
            bool showWrist = !hideVisor && !shieldOn && lhTracked && flowWrist != null && flowWristT != null
                && Looking(rt.head, flowWrist.position, 30f);

            if (flowHudRenderers != null) SetRenderers(flowHudRenderers, showHud);
            if (flowWristRenderers != null) SetRenderers(flowWristRenderers, showWrist);
            if (showWrist && flowWrist != null)
                flowWrist.rotation = Quaternion.LookRotation(flowWrist.position - rt.head.position, Vector3.up);

            if (showHud != wasShowingFlowHud || showWrist != wasShowingFlowWrist)
            {
                wasShowingFlowHud = showHud;
                wasShowingFlowWrist = showWrist;
                flowTick = 0f;
            }
            if (!showHud && !showWrist) return;

            flowTick -= Time.deltaTime;
            if (flowTick > 0f) return;
            flowTick = 0.08f;

            Color col = active ? FlowColor(pl.FlowChain) : ZothPal.GD;
            if (showHud)
            {
                string maxTag = pl.FlowChain >= ZothPlayer.FlowMaxChain ? " MAX" : "";
                string moveTag = string.IsNullOrEmpty(pl.LastFlowMoveName) ? "CHAIN" : pl.LastFlowMoveName;
                flowHudT.text = string.Format("FLOW {0}x{1}  +{2}% SPD  •  {3}  ({4:F1}s)",
                    pl.FlowChain, maxTag, pl.FlowBoostPercent, moveTag, pl.FlowTimer);
                flowHudT.color = col;
                if (flowHudBar != null) flowHudBar.SetFill(pl.FlowWindowNorm, col);
            }
            if (showWrist)
            {
                var g = ZothGame.I;
                var ab = ZothAbilities.I;
                int lv = g != null ? g.level : 1;
                int hpC = g != null ? g.hp : 60, hpM = g != null ? g.maxHp : 60;
                int enC = ab != null ? Mathf.RoundToInt(ab.Energy) : 30;
                int enM = ab != null ? Mathf.RoundToInt(ab.MaxEnergy) : 30;
                flowWristT.text = active
                    ? string.Format("FLOW {0}x +{1}%  •  LV {2}\nHP {3}/{4}  •  EN {5}/{6}", pl.FlowChain, pl.FlowBoostPercent, lv, hpC, hpM, enC, enM)
                    : string.Format("LV {0}  •  ◆ {1} BITS\nHP {2}/{3}  •  EN {4}/{5}", lv, g != null ? g.bits : 0, hpC, hpM, enC, enM);
                flowWristT.color = col;
            }
        }

        bool Pose(InputDevice d, Transform t, float side)
        {
            if (t == null) return false;
            var rt = ZothRuntime.I;
            if (rt == null || rt.head == null) return false;

            Vector3 head = rt.head.position;
            bool good = false;

            if (d.isValid)
            {
                Vector3 p; Quaternion q;
                if (d.TryGetFeatureValue(CommonUsages.devicePosition, out p) && d.TryGetFeatureValue(CommonUsages.deviceRotation, out q))
                {
                    Vector3 world = rt.rig.TransformPoint(p);
                    float fromOrigin = p.magnitude;
                    float fromHead = Vector3.Distance(world, head);
                    good = fromOrigin > 0.04f && fromHead > 0.05f && fromHead < 1.85f;
                    if (good)
                    {
                        t.localPosition = p;
                        t.localRotation = q;
                    }
                }
            }

            if (!good)
            {
                t.position = head + rt.head.rotation * new Vector3(0.26f * side, -0.40f, 0.22f);
                t.rotation = rt.head.rotation * Quaternion.Euler(-58f, 0f, 0f);
                if (!warnedRest)
                {
                    warnedRest = true;
                    Debug.LogError("[Zoth] hands: no usable controller pose -> parked at rest pose clear of the view");
                }
            }
            return good;
        }

        static readonly string[] CardNames = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };

        void UpdateCompass(ZothRuntime rt)
        {
            Vector3 fwd = Vector3.ProjectOnPlane(rt.head.forward, Vector3.up);
            float deg = fwd.sqrMagnitude > 0.001f ? (Mathf.Atan2(fwd.x, -fwd.z) * Mathf.Rad2Deg + 360f) % 360f : 0f;
            int idx = Mathf.RoundToInt(deg / 45f) % 8;
            string left = CardNames[(idx + 7) % 8];
            string mid  = CardNames[idx];
            string right = CardNames[(idx + 1) % 8];

            string distTag = "";
            if (ZothGame.I != null && ZothGame.I.HasMarker)
            {
                Vector3 pLocal = rt.current.ToLocal(rt.head.position);
                Vector3 tgt = ZothGame.I.MarkerLocal;
                if (ZothGame.I.MarkerZone != rt.current.id)
                {
                    var ps = rt.current.portals;
                    for (int i = 0; i < ps.Count; i++)
                        if (ps[i].target == ZothGame.I.MarkerZone || ps[i].target == "hub") { tgt = ps[i].pos; break; }
                }
                int meters = Mathf.RoundToInt(new Vector2(tgt.x - pLocal.x, tgt.z - pLocal.z).magnitude);
                distTag = "   <color=#38E8FF>◆ " + meters + "m</color>";
            }

            compassT.text = string.Format("{0}   •   [ <color=#FFFFFF>{1}</color> {2:D3}° ]   •   {3}{4}",
                left, mid, Mathf.RoundToInt(deg), right, distTag);
        }

        void Beam()
        {
            var rt = ZothRuntime.I;
            if (beam == null) return;
            if ((ZothCine.I != null && ZothCine.I.Playing)
                || (ZothGame.I != null && ZothGame.I.IsDialogueOpen)
                || (ZothV4Polish.I != null && ZothV4Polish.I.IsMenuOpen)
                || (ZothAbilities.I != null && ZothAbilities.I.IsOpen)
                || (ZothDeck.I != null && ZothDeck.I.IsOpen))
            {
                if (beam.enabled) beam.enabled = false;
                return;
            }

            bool heldR = Btn(rd, CommonUsages.triggerButton);
            bool heldL = Btn(ld, CommonUsages.triggerButton);
            bool held = heldR || heldL;
            Transform hand = heldR ? rh : lh;

            bool edge = held && !beamHeld;
            beamHeld = held;

            if (!held || hand == null || rt.current == null)
            {
                if (beam.enabled) beam.enabled = false;
                return;
            }

            Vector3 from = hand.position;
            Vector3 dir = hand.forward;
            Vector3 hitPoint = from + dir * 60f;

            ZothPortal hit = null;
            float best = 61f;
            var ps = rt.current.portals;
            for (int i = 0; i < ps.Count; i++)
            {
                var p = ps[i];
                Vector3 wp = rt.current.ToWorld(p.pos) + Vector3.up * 1.6f;
                Vector3 to = wp - from;
                float along = Vector3.Dot(to, dir);
                if (along < 0f || along > 60f) continue;
                float perp = (to - dir * along).magnitude;
                if (perp < p.radius + 1.2f && along < best)
                {
                    best = along;
                    hit = p;
                    hitPoint = wp;
                }
            }

            beam.enabled = true;
            beam.SetPosition(0, from);
            beam.SetPosition(1, hitPoint);
            beam.startColor = ZothPal.Accent;
            beam.endColor = hit != null ? ZothPal.CORE : ZothPal.AccentDim;

            if (hit != null && !hit.locked && edge)
            {
                if (hit.play)
                {
                    if (ZothDeck.I != null && ZothDeck.I.CurrentId != hit.target) ZothDeck.I.Open(hit.target);
                }
                else
                {
                    ZothZone to;
                    if (rt.zones.TryGetValue(hit.target, out to) && ZothPlayer.I != null)
                        ZothPlayer.I.Travel(to, hit.spawn, hit.spawnYaw);
                }
            }
            else if (edge)
            {
                bool talked = ZothGame.I != null && ZothGame.I.TryTalkToNearest(rt.head.position, from, dir, 7.5f);
                if (!talked && ZothCombat.I != null && ZothAbilities.I != null)
                {
                    if (ZothCombat.I.FindAimedEnemy(from, dir, 34f) != null)
                        ZothAbilities.I.QuickPing(from, dir);
                }
            }
        }

        bool beamHeld;
    }
}
