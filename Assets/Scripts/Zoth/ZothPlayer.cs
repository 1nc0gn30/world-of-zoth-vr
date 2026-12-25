using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Zoth
{
    // =====================================================================
    // ZothPlayer — Cyber-Parkour VR Locomotion Engine:
    //   1. Sandevistan Datamosh Time-Dilation while Sprinting & Phase-Dashing
    //      (slows world shaders, glyph rain, enemies, and celestial rings to
    //      bullet-time while pushing macroblock datamosh smear & speed-lines).
    //   2. Smooth high-velocity Cyber Phase-Dash (works on ground & mid-air!).
    //   3. Double Jump with mid-air shockwave burst & dual haptics.
    //   4. Physical VR Building Climbing (touch any building facade with Left
    //      or Right hand + squeeze Grip to lock & pull yourself up skyscrapers,
    //      fling off edges, and land/sprint across rooftops!).
    // =====================================================================
    public class ZothPlayer : MonoBehaviour
    {
        public static ZothPlayer I;

        // Global dilated clock & datamosh state read by shaders, combat, & atmosphere
        public static float WorldTime = 0f;
        public static float TimeScale = 1f;
        public static float MoshIntensity = 0f;

        public const float WalkSpeed = 2.6f;
        public const float RunSpeed = 6.4f;
        public const float TurnSpeed = 115f;
        public const float SnapTurnAngle = 30f;
        public const string SnapTurnPrefsKey = "Zoth_SnapTurn";
        public const float GrappleRange = 38f;
        public const float GrappleBaseConeDeg = 6.5f;
        public const float GrappleAirConeBoost = 1.15f; // +15% wider forgiving angular lock-on when airborne
        public const float Gravity = 14.5f;
        public const float JumpV = 4.9f;
        public const float DoubleJumpV = 5.9f;
        public const float Radius = 0.45f;

        // Parkour Flow Momentum System (v2.0.0)
        public const float FlowWindow = 4.0f;
        public const int FlowMaxChain = 5;
        public const float FlowMaxSpeedBoost = 0.28f; // +28% speed at 5x (+7% per tier)
        public const string BestFlowPrefsKey = "Zoth_ParkourBestFlowChain";
        public const string BestFlowStreakPrefsKey = "Zoth_ParkourBestFlowStreak";

        public enum ParkourMove
        {
            None = 0,
            WallRun = 1,
            GrappleZip = 2,
            DoubleJump = 3,
            ClimbMantle = 4,
            PhaseDash = 5,
            JumpPad = 6
        }

        public Vector3 pos;          // zone-local position of the rig root
        public float yaw;            // degrees, Unity convention

        // Public parkour telemetry read by ZothBody & ZothRig HUD
        public bool IsSprinting   { get; private set; }
        public bool IsDashing     { get; private set; }
        public bool IsWallRunning { get; private set; }
        public bool IsGrappling   { get { return grappleT > 0f; } }
        public bool IsClimbing    { get { return climbL || climbR; } }
        public bool IsSnapTurn    { get { return snapTurn; } }
        public bool TouchingWallL { get; private set; }
        public bool TouchingWallR { get; private set; }
        public bool ClimbingL { get { return climbL; } }
        public bool ClimbingR { get { return climbR; } }
        public int  JumpsLeft { get { return jumpsLeft; } }
        public float PlanarSpeed { get { return new Vector2(vel.x, vel.z).magnitude; } }

        // Public Parkour Flow Momentum telemetry
        public int   FlowChain           { get; private set; }
        public int   BestFlowChain       { get; private set; }
        public int   FlowStreak          { get; private set; }
        public int   BestFlowStreak      { get; private set; }
        public float FlowTimer           { get; private set; }
        public bool  FlowActive          { get { return FlowTimer > 0f; } }
        public float FlowWindowNorm      { get { return Mathf.Clamp01(FlowTimer / FlowWindow); } }
        public float FlowSpeedMultiplier
        {
            get
            {
                if (FlowTimer <= 0f || FlowChain <= 1) return 1f;
                float step = FlowMaxSpeedBoost / (FlowMaxChain - 1);
                return 1f + Mathf.Clamp(FlowChain - 1, 0, FlowMaxChain - 1) * step;
            }
        }
        public int    FlowBoostPercent { get { return Mathf.RoundToInt((FlowSpeedMultiplier - 1f) * 100f); } }
        public string LastFlowMoveName { get; private set; }
        public int    FlowStateVersion { get; private set; }

        Vector3 vel;
        float vy;
        bool grounded = true;
        int jumpsLeft = 2;
        float stepAcc;
        int stepPulseCount;
        bool prevJumpA, prevLClick, prevRClick;
        bool snapTurn;
        bool snapTurnReady = true;
        float hubHoldT, dashCd;

        // Smooth Sandevistan Phase-Dash state
        float dashMoveT;
        float dashMoshT;
        Vector3 dashDir;

        // Blade Runner Wall-Running & Skyline Grapple Zip-Launch (World of Zoth v3)
        Vector3 wallRunNormal;
        float wallRunSparkT;
        bool prevWallRunning;
        bool prevTrigL;
        float grappleT, grappleCd;
        Vector3 grappleAnchorLocal;
        LineRenderer grappleBeam;

        // Angular ray-assist sample ring offsets for Skyline Grapple Zip-Launch
        static readonly Vector2[] GrappleConeOffsets = new Vector2[]
        {
            new Vector2( 0.00f,  0.55f),
            new Vector2( 0.55f,  0.00f),
            new Vector2(-0.55f,  0.00f),
            new Vector2( 0.00f, -0.55f),
            new Vector2( 0.00f,  1.00f),
            new Vector2( 0.71f,  0.71f),
            new Vector2(-0.71f,  0.71f),
            new Vector2( 1.00f,  0.00f),
            new Vector2(-1.00f,  0.00f),
            new Vector2( 0.71f, -0.71f),
            new Vector2(-0.71f, -0.71f),
            new Vector2( 0.00f, -1.00f),
        };

        // Parkour Flow Momentum internal state
        ParkourMove lastFlowMove = ParkourMove.None;

        // Physical VR Building Climbing state (left & right hands)
        bool climbL, climbR;
        bool prevTouchL, prevTouchR;
        Vector3 prevHandRigL, prevHandRigR;
        Vector3 climbThrowVel;
        float climbRoofY;
        Transform climbRingL, climbRingR;

        InputDevice L, R;
        float lastRefresh;
        Material vigMat;
        float flash;

        const float VignetteMax = 0.5f;
        const float FlashPeak = 0.9f;
        const float FlashDecay = 3.2f;

        static readonly int MoshId = Shader.PropertyToID("_ZothMosh");
        static readonly int SlowTimeId = Shader.PropertyToID("_ZothSlowTime");
        static readonly int VelDirId = Shader.PropertyToID("_ZothVelDir");

        bool kb = true;

        void Awake()
        {
            I = this;
            WorldTime = Time.time;
            TimeScale = 1f;
            MoshIntensity = 0f;
            FlowChain = 1;
            FlowTimer = 0f;
            FlowStreak = 0;
            LastFlowMoveName = "";
            BestFlowChain = Mathf.Clamp(PlayerPrefs.GetInt(BestFlowPrefsKey, 1), 1, FlowMaxChain);
            BestFlowStreak = Mathf.Max(0, PlayerPrefs.GetInt(BestFlowStreakPrefsKey, 0));
            FlowStateVersion = 1;
            snapTurn = PlayerPrefs.GetInt(SnapTurnPrefsKey, 0) != 0;
            snapTurnReady = true;
        }

        void Start()
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.current == null) { enabled = false; return; }
            pos = rt.current.spawn;
            pos.y = rt.current.h(pos.x, pos.z);
            yaw = rt.current.spawnYaw;
            Refresh();
            BuildVignette(rt.head);
            BuildClimbAnchors();
            BuildGrappleBeam();
            Debug.LogError(string.Format("[Zoth] player ready zone={0} spawn=({1:F1},{2:F1}) yaw={3:F0} parkour=climb+wallrun+grapple+2xjump+datamosh+flow(best={4}x)",
                rt.current.id, pos.x, pos.z, yaw, BestFlowChain));
        }

        void BuildGrappleBeam()
        {
            var go = new GameObject("ZothGrappleBeam");
            go.transform.SetParent(transform, false);
            grappleBeam = go.AddComponent<LineRenderer>();
            grappleBeam.positionCount = 2;
            grappleBeam.startWidth = 0.022f;
            grappleBeam.endWidth = 0.012f;
            grappleBeam.useWorldSpace = true;
            var sh = Shader.Find("Sprites/Default");
            grappleBeam.sharedMaterial = new Material(sh != null ? sh : ZothMat.Lattice);
            grappleBeam.startColor = new Color(1.0f, 0.80f, 0.24f, 0.95f);
            grappleBeam.endColor   = new Color(0.16f, 0.94f, 1.00f, 0.95f);
            grappleBeam.enabled = false;
        }

        static bool TryFindGrappleAnchor(ZothZone zone, Vector3 origLoc, Transform hand, bool airborne, out Vector3 anchorLoc)
        {
            Vector3 fwd = hand.forward;
            if (fwd.sqrMagnitude < 1e-6f) { anchorLoc = Vector3.zero; return false; }
            fwd.Normalize();

            // Exact center ray takes highest priority
            if (ZothZones.FindGrappleAnchor(zone, origLoc, fwd, GrappleRange, out anchorLoc))
                return true;

            // Grounded aim must still tilt upward so flat portal beams are never hijacked;
            // airborne widens the angular assist cone by +15% for responsive rooftop-to-rooftop zips.
            if (!airborne && fwd.y < 0.08f) return false;

            float coneDeg = airborne ? GrappleBaseConeDeg * GrappleAirConeBoost : GrappleBaseConeDeg;
            float tanCone = Mathf.Tan(coneDeg * Mathf.Deg2Rad);
            Vector3 right = hand.right;
            Vector3 up = hand.up;

            bool found = false;
            float bestDot = -2f;
            Vector3 bestAnchor = Vector3.zero;

            for (int i = 0; i < GrappleConeOffsets.Length; i++)
            {
                Vector2 o = GrappleConeOffsets[i];
                Vector3 candDir = (fwd + (right * o.x + up * o.y) * tanCone).normalized;
                Vector3 candAnchor;
                if (ZothZones.FindGrappleAnchor(zone, origLoc, candDir, GrappleRange, out candAnchor))
                {
                    Vector3 toCand = candAnchor - origLoc;
                    float dot = toCand.sqrMagnitude > 1e-4f ? Vector3.Dot(fwd, toCand.normalized) : Vector3.Dot(fwd, candDir);
                    if (dot > bestDot)
                    {
                        bestDot = dot;
                        bestAnchor = candAnchor;
                        found = true;
                    }
                }
            }

            anchorLoc = bestAnchor;
            return found;
        }

        void BuildClimbAnchors()
        {
            var mat = ZothMat.Lines("climbAnchor", new Color(0.14f, 0.95f, 1f, 1f), 1.35f, 0.2f, 25f, 0.2f);
            mat.SetFloat("_NearMin", 0.02f);
            mat.SetFloat("_NearFull", 0.08f);

            var lb = new LineBuf();
            var ring = new List<float>();
            ZothGeo.Ring(ring, 0f, 0f, 0f, 0.11f, 18, 1, 'y'); lb.AddFlat(ring, Color.white);
            ring.Clear();
            ZothGeo.Ring(ring, 0f, 0f, 0f, 0.16f, 18, 2, 'y'); lb.AddFlat(ring, new Color(0.95f, 0.78f, 0.28f, 1f));
            var mesh = lb.Build("climbAnchorRing");

            climbRingL = MakeAnchor("ClimbAnchorL", mesh, mat);
            climbRingR = MakeAnchor("ClimbAnchorR", mesh, mat);
        }

        static Transform MakeAnchor(string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            go.SetActive(false);
            return go.transform;
        }

        void Refresh()
        {
            L = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            R = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            if (!L.isValid)
            {
                var list = new List<InputDevice>();
                InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.HeldInHand | InputDeviceCharacteristics.Left, list);
                if (list.Count > 0) L = list[0];
            }
            if (!R.isValid)
            {
                var list = new List<InputDevice>();
                InputDevices.GetDevicesWithCharacteristics(InputDeviceCharacteristics.Controller | InputDeviceCharacteristics.HeldInHand | InputDeviceCharacteristics.Right, list);
                if (list.Count > 0) R = list[0];
            }
        }

        static Vector2 Stick(InputDevice d)
        {
            Vector2 v = Vector2.zero;
            if (d.isValid) d.TryGetFeatureValue(CommonUsages.primary2DAxis, out v);
            return v;
        }

        static bool Btn(InputDevice d, InputFeatureUsage<bool> u)
        {
            bool b = false;
            if (d.isValid) d.TryGetFeatureValue(u, out b);
            return b;
        }

        static float Axis(InputDevice d, InputFeatureUsage<float> u)
        {
            float v = 0f;
            if (d.isValid) d.TryGetFeatureValue(u, out v);
            return v;
        }

        void Update()
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.rig == null || rt.current == null) return;
            if (ZothCine.I != null && ZothCine.I.Playing)
            {
                UpdateTimeDilation(Time.deltaTime, 0f, Vector3.forward);
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (Time.time - lastRefresh > 1.5f) { lastRefresh = Time.time; Refresh(); }
            if (dashCd > 0f) dashCd = Mathf.Max(0f, dashCd - dt);
            if (dashMoveT > 0f) dashMoveT = Mathf.Max(0f, dashMoveT - dt);
            if (dashMoshT > 0f) dashMoshT = Mathf.Max(0f, dashMoshT - dt);
            if (grappleCd > 0f) grappleCd = Mathf.Max(0f, grappleCd - dt);
            if (grappleT > 0f) grappleT = Mathf.Max(0f, grappleT - dt);
            UpdateFlowTimer(dt);

            bool uiBlocking = (ZothGame.I != null && ZothGame.I.IsDialogueOpen)
                           || (ZothV4Polish.I != null && ZothV4Polish.I.IsMenuOpen)
                           || (ZothDeck.I != null && ZothDeck.I.IsOpen);
            if (uiBlocking)
            {
                UpdateTimeDilation(dt, 0f, Vector3.forward);
                return;
            }

            // ---- Turn (Right Stick: Smooth Turn or 30° Snap Turn) ----
            Vector2 rs = Stick(R);
            if (snapTurn)
            {
                if (snapTurnReady && Mathf.Abs(rs.x) >= 0.65f)
                {
                    yaw += Mathf.Sign(rs.x) * SnapTurnAngle;
                    snapTurnReady = false;
                    ZothHaptics.PulseRight(0.14f, 0.03f);
                }
                else if (!snapTurnReady && Mathf.Abs(rs.x) <= 0.30f)
                {
                    snapTurnReady = true;
                }
            }
            else
            {
                float turn = Mathf.Abs(rs.x) > 0.25f ? Mathf.Sign(rs.x) * Mathf.Clamp01((Mathf.Abs(rs.x) - 0.25f) / 0.6f) : 0f;
                yaw += turn * TurnSpeed * dt;
                snapTurnReady = true;
            }

            // ---- Movement input (Left Stick, head-relative) ----
            Vector2 ls = Stick(L);
            float mag = Mathf.Clamp01(new Vector2(ls.x, ls.y).magnitude);
            Vector3 wish = Vector3.zero;
            if (mag > 0.15f)
            {
                Vector3 f = rt.head != null ? Vector3.ProjectOnPlane(rt.head.forward, Vector3.up).normalized : rt.rig.forward;
                Vector3 r = rt.head != null ? Vector3.ProjectOnPlane(rt.head.right, Vector3.up).normalized : rt.rig.right;
                wish = (f * ls.y + r * ls.x);
                if (wish.sqrMagnitude > 1f) wish.Normalize();
                wish *= Mathf.Clamp01((mag - 0.15f) / 0.75f);
            }

            // ---- Desktop fallback ----
            float kx = 0f, kz = 0f;
            bool kJump = false, kDash = false, kSprint = false;
            if (kb)
            {
                try
                {
                    if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) kx -= 1f;
                    if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) kx += 1f;
                    if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) kz -= 1f;
                    if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) kz += 1f;
                    if (Input.GetKey(KeyCode.J)) yaw -= TurnSpeed * dt * 0.6f;
                    if (Input.GetKey(KeyCode.L)) yaw += TurnSpeed * dt * 0.6f;
                    kJump = Input.GetKeyDown(KeyCode.Space);
                    kDash = Input.GetKeyDown(KeyCode.C);
                    kSprint = Input.GetKey(KeyCode.LeftShift);
                    if (Input.GetKeyDown(KeyCode.M))
                    {
                        bool stereoOn = ZothMusic.ToggleStereoTrack();
                        if (ZothRig.I != null)
                            ZothRig.I.FlashAbility(stereoOn ? "> OST: HD STEREO (WORLDOFZOTH CYBER)" : "> OST: PROCEDURAL SYNTH", 1.8f);
                    }
                    if (kz != 0f || kx != 0f)
                    {
                        Vector3 f = Vector3.ProjectOnPlane(rt.rig.forward, Vector3.up).normalized;
                        Vector3 r = Vector3.ProjectOnPlane(rt.rig.right, Vector3.up).normalized;
                        wish += f * kz + r * kx;
                        if (wish.sqrMagnitude > 1f) wish.Normalize();
                    }
                }
                catch { kb = false; }
            }

            // ---- Physical VR Building Climbing (reach onto any skyscraper wall + squeeze Grip!) ----
            bool gripL = Btn(L, CommonUsages.gripButton) || Axis(L, CommonUsages.grip) > 0.55f;
            bool gripR = Btn(R, CommonUsages.gripButton) || Axis(R, CommonUsages.grip) > 0.55f;
            UpdateClimbing(rt, gripL, gripR, dt);

            // ---- Cyber Phase-Dash (Left Stick Click or 'C'): smooth high-speed surge + 1.4s Datamosh Bullet-Time! ----
            bool lClick = Btn(L, CommonUsages.primary2DAxisClick);
            if (((lClick && !prevLClick) || kDash) && dashCd <= 0f)
            {
                dashCd = 1.65f;
                dashMoveT = 0.30f;
                dashMoshT = 1.45f;
                climbL = false; climbR = false;
                dashDir = wish.sqrMagnitude > 0.05f
                    ? wish.normalized
                    : (rt.head != null ? Vector3.ProjectOnPlane(rt.head.forward, Vector3.up).normalized : rt.rig.forward);
                if (vy < 1.2f && !grounded) vy = 1.2f; // air-dash lift!
                ZothRuntime.Play2D(rt.Sfx("jump"), 0.30f);
                ZothHaptics.PulseBoth(0.65f, 0.15f);
                ZothGlyphRain.Pulse(rt.current.ToWorld(pos), new Color(0.14f, 0.94f, 1f, 1f));
                if (ZothRig.I != null) ZothRig.I.FlashAbility("> PHASE-DASH · TIME DILATED", 1.5f);
                RegisterParkourMove(rt, ParkourMove.PhaseDash, "PHASE-DASH");
            }
            prevLClick = lClick;

            // Right Stick Click = quick use patch.kit (+35 HP when injured), otherwise toggle Smooth <-> 30° Snap Turn
            bool rClick = Btn(R, CommonUsages.primary2DAxisClick);
            if (rClick && !prevRClick)
            {
                bool usedPatch = ZothGame.I != null && ZothGame.I.UsePatchKit();
                if (!usedPatch)
                {
                    snapTurn = !snapTurn;
                    snapTurnReady = Mathf.Abs(rs.x) <= 0.30f;
                    PlayerPrefs.SetInt(SnapTurnPrefsKey, snapTurn ? 1 : 0);
                    PlayerPrefs.Save();
                    ZothHaptics.PulseRight(0.22f, 0.045f);
                    if (ZothRig.I != null) ZothRig.I.Flash(snapTurn ? "TURN: 30° SNAP" : "TURN: SMOOTH");
                }
            }
            prevRClick = rClick;

            // ---- Skyline Grapple Zip-Launch (Left Trigger aimed upward at any building facade/rooftop!) ----
            bool trigL = Btn(L, CommonUsages.triggerButton) || Axis(L, CommonUsages.trigger) > 0.65f;
            Transform handL = ZothRig.I != null ? ZothRig.I.HandL : null;
            if (trigL && !prevTrigL && grappleCd <= 0f && handL != null)
            {
                Vector3 anchorLoc;
                Vector3 origLoc = rt.current.ToLocal(handL.position);
                if (TryFindGrappleAnchor(rt.current, origLoc, handL, !grounded, out anchorLoc))
                {
                    grappleAnchorLocal = anchorLoc;
                    grappleT = 0.75f;
                    grappleCd = 1.85f;
                    climbL = false; climbR = false;
                    grounded = false;
                    jumpsLeft = 2;
                    dashMoshT = Mathf.Max(dashMoshT, 0.70f);
                    ZothRuntime.Play2D(rt.Sfx("gate"), 0.28f);
                    ZothHaptics.PulseLeft(0.65f, 0.14f);
                    ZothGlyphRain.Pulse(rt.current.ToWorld(anchorLoc), new Color(1.0f, 0.80f, 0.24f, 1f));
                    if (ZothRig.I != null) ZothRig.I.FlashAbility("> SKYLINE GRAPPLE ZIP", 1.3f);
                    RegisterParkourMove(rt, ParkourMove.GrappleZip, "GRAPPLE ZIP");
                }
            }
            prevTrigL = trigL;
            if (grappleBeam != null)
            {
                grappleBeam.enabled = grappleT > 0f && handL != null;
                if (grappleBeam.enabled)
                {
                    grappleBeam.SetPosition(0, handL.position);
                    grappleBeam.SetPosition(1, rt.current.ToWorld(grappleAnchorLocal));
                }
            }

            // ---- Double Jump & Wall-Run Kick (Right A / Space) ----
            bool btnA = Btn(R, CommonUsages.primaryButton);
            bool jumpEdge = (btnA && !prevJumpA) || kJump;
            prevJumpA = btnA;

            if (jumpEdge)
            {
                if (IsWallRunning)
                {
                    IsWallRunning = false;
                    if (ZothRig.I != null) ZothRig.I.FlashAbility("> WALL-RUN KICK LAUNCH", 1.1f);
                    RegisterParkourMove(rt, ParkourMove.WallRun, "WALL-RUN");
                    float flowBoost = FlowSpeedMultiplier;
                    vy = DoubleJumpV;
                    vel = wallRunNormal * (6.8f * flowBoost) + wish * (3.8f * flowBoost);
                    jumpsLeft = 1;
                    dashMoshT = Mathf.Max(dashMoshT, 0.45f);
                    ZothRuntime.Play2D(rt.Sfx("jump"), 0.30f);
                    ZothHaptics.PulseBoth(0.48f, 0.09f);
                }
                else if (grounded || IsClimbing)
                {
                    climbL = false; climbR = false;
                    vy = JumpV;
                    grounded = false;
                    jumpsLeft = 1;
                    ZothRuntime.Play2D(rt.Sfx("jump"), 0.24f);
                    ZothHaptics.PulseBoth(0.25f, 0.06f);
                }
                else if (jumpsLeft > 0)
                {
                    jumpsLeft = 0;
                    if (ZothRig.I != null) ZothRig.I.FlashAbility("> CYBER DOUBLE JUMP", 1.1f);
                    RegisterParkourMove(rt, ParkourMove.DoubleJump, "DOUBLE-JUMP");
                    vy = DoubleJumpV;
                    if (wish.sqrMagnitude > 0.05f) vel += wish.normalized * (2.2f * FlowSpeedMultiplier);
                    dashMoshT = Mathf.Max(dashMoshT, 0.45f); // crisp brief datamosh pop on cyber double-jump!
                    ZothRuntime.Play2D(rt.Sfx("jump"), 0.32f);
                    ZothHaptics.PulseBoth(0.52f, 0.11f);
                    ZothGlyphRain.Pulse(rt.current.ToWorld(pos), new Color(0.18f, 0.94f, 1f, 1f));
                }
            }

            // ---- Horizontal + Vertical Physics (Climbing vs Grapple Zip vs Wall-Run vs Free Motion) ----
            bool sprintHeld = (gripL && !climbL && !TouchingWallL) || kSprint;
            IsDashing = dashMoveT > 0f;
            IsSprinting = sprintHeld && wish.sqrMagnitude > 0.08f && !IsClimbing;
            IsWallRunning = false;

            if (IsClimbing)
            {
                grappleT = 0f;
                grounded = false;
                jumpsLeft = 2; // Wall grip refreshes double-jump!
                vy = 0f;
                vel = Vector3.zero;
                float cRoof;
                ZothZones.Collide(rt.current, ref pos, Radius, out cRoof);
            }
            else if (grappleT > 0f)
            {
                Vector3 toAnchor = grappleAnchorLocal - pos;
                float distA = toAnchor.magnitude;
                if (distA < 1.35f)
                {
                    grappleT = 0f;
                    vy = Mathf.Max(vy, 4.4f); // Vault boost cleanly onto roof!
                    ZothHaptics.PulseBoth(0.35f, 0.07f);
                }
                else
                {
                    Vector3 gDir = toAnchor / distA;
                    float gSpd = 19.5f * FlowSpeedMultiplier;
                    vel = new Vector3(gDir.x * gSpd, 0f, gDir.z * gSpd);
                    vy = gDir.y * gSpd;
                    pos += gDir * (gSpd * dt);
                }
            }
            else
            {
                if (IsDashing)
                {
                    vel = dashDir * (17.5f * FlowSpeedMultiplier);
                    vy = Mathf.Max(vy - Gravity * 0.25f * dt, -1.5f);
                }
                else
                {
                    // Check Blade Runner Magnetic Wall-Running when airborne alongside a skyscraper wall!
                    Vector3 wNorm = Vector3.zero, wPt = Vector3.zero;
                    bool canWallRun = !grounded && wish.sqrMagnitude > 0.20f && vy > -5.5f
                        && ZothZones.FindWallRun(rt.current, pos, Radius + 0.58f, out wNorm, out wPt);

                    if (canWallRun)
                    {
                        IsWallRunning = true;
                        wallRunNormal = wNorm;
                        jumpsLeft = 2;
                        if (!prevWallRunning)
                        {
                            RegisterParkourMove(rt, ParkourMove.WallRun, "WALL-RUN");
                        }
                        Vector3 wallTangent = Vector3.ProjectOnPlane(wish, wNorm);
                        if (wallTangent.sqrMagnitude < 0.01f) wallTangent = Vector3.Cross(Vector3.up, wNorm);
                        wallTangent.Normalize();
                        vel = Vector3.Lerp(vel, wallTangent * (8.4f * FlowSpeedMultiplier), 1f - Mathf.Exp(-10f * dt));
                        vy = Mathf.Max(vy - 2.1f * dt, -0.75f); // Anti-grav magnetic glide along wall!
                        wallRunSparkT -= dt;
                        if (wallRunSparkT <= 0f)
                        {
                            wallRunSparkT = 0.22f;
                            ZothHaptics.PulseBoth(0.14f, 0.03f);
                            ZothGlyphRain.Pulse(rt.current.ToWorld(wPt), new Color(0.16f, 0.95f, 1f, 1f));
                        }
                    }
                    else
                    {
                        float speed = (IsSprinting ? RunSpeed : WalkSpeed) * FlowSpeedMultiplier;
                        Vector3 target = wish * speed;
                        float accel = grounded ? 10.5f : 5.5f;
                        vel = Vector3.Lerp(vel, target, 1f - Mathf.Exp(-accel * dt));
                        vy -= Gravity * dt;
                    }
                }

                Vector3 next = new Vector3(pos.x + vel.x * dt, pos.y + vy * dt, pos.z + vel.z * dt);
                float roofY;
                ZothZones.Collide(rt.current, ref next, Radius, out roofY);
                float travelled = new Vector2(next.x - pos.x, next.z - pos.z).magnitude;
                pos = next;

                float terrainY = rt.current.h(pos.x, pos.z);
                float supportY = Mathf.Max(terrainY, roofY);

                if (grounded && pos.y > supportY + 0.18f)
                {
                    // Stepped off a building rooftop -> fall smoothly (and keep 1 air jump!)
                    grounded = false;
                    jumpsLeft = Mathf.Min(jumpsLeft, 1);
                }

                if (pos.y <= supportY + 0.04f && vy <= 0f)
                {
                    if (!grounded && vy < -3.0f) ZothHaptics.PulseBoth(0.30f, 0.08f);
                    pos.y = supportY;
                    vy = 0f;
                    grounded = true;
                    jumpsLeft = 2;
                }

                if (grounded && travelled > 0.0005f)
                {
                    stepAcc += travelled;
                    float stride = IsSprinting ? 1.05f : 0.72f;
                    if (stepAcc >= stride)
                    {
                        stepAcc = 0f;
                        ZothRuntime.Play2D(rt.Sfx("step"), 0.13f);
                        if (IsSprinting) ZothHaptics.PulseBoth(0.08f, 0.025f);
                        stepPulseCount++;
                        if (stepPulseCount >= (IsSprinting ? 2 : 3))
                        {
                            stepPulseCount = 0;
                            ZothGlyphRain.Pulse(rt.current.ToWorld(pos), IsSprinting ? new Color(0.16f, 0.92f, 1f, 1f) : ZothPal.Accent);
                        }
                    }
                }
            }

            prevWallRunning = IsWallRunning;

            // Right Grip summons the 3D VR Runeblade (v9.0); Fast Travel to Hub is always available in the Left Menu RPG Console.
            hubHoldT = 0f;

            // ---- Portals ----
            var ps = rt.current.portals;
            for (int i = 0; i < ps.Count; i++)
            {
                var p = ps[i];
                if (p.locked) continue;
                float dx = p.pos.x - pos.x, dz = p.pos.z - pos.z;
                if (dx * dx + dz * dz < p.radius * p.radius && Mathf.Abs(pos.y - rt.current.h(p.pos.x, p.pos.z)) < 3.5f)
                {
                    if (p.play)
                    {
                        if (ZothDeck.I != null && ZothDeck.I.CurrentId != p.target) ZothDeck.I.Open(p.target);
                        break;
                    }
                    ZothZone to;
                    if (rt.zones.TryGetValue(p.target, out to))
                    {
                        Travel(to, p.spawn, p.spawnYaw);
                        break;
                    }
                }
            }

            // ---- Drive XR Rig ----
            rt.rig.position = rt.current.offset + pos;
            rt.rig.rotation = Quaternion.Euler(0f, yaw, 0f);

            // ---- Drive Sandevistan Datamosh Time-Dilation & Shaders ----
            float wantMosh = dashMoshT > 0f ? Mathf.Clamp01(dashMoshT / 0.65f) : (IsSprinting ? 0.62f : 0f);
            Vector3 moveDir = vel.sqrMagnitude > 0.25f ? vel.normalized : (rt.head != null ? rt.head.forward : Vector3.forward);
            UpdateTimeDilation(dt, wantMosh, moveDir);
            Comfort(dt, PlanarSpeed);
        }

        void UpdateClimbing(ZothRuntime rt, bool gripL, bool gripR, float dt)
        {
            Transform hL = ZothRig.I != null ? ZothRig.I.HandL : null;
            Transform hR = ZothRig.I != null ? ZothRig.I.HandR : null;

            Vector3 handLocalL = hL != null ? rt.current.ToLocal(hL.position) : Vector3.zero;
            Vector3 handLocalR = hR != null ? rt.current.ToLocal(hR.position) : Vector3.zero;

            Vector3 wallPtL = Vector3.zero, wallPtR = Vector3.zero;
            float roofL = 0f, roofR = 0f;
            TouchingWallL = hL != null && ZothZones.FindClimbable(rt.current, handLocalL, 0.48f, out wallPtL, out roofL);
            TouchingWallR = hR != null && ZothZones.FindClimbable(rt.current, handLocalR, 0.48f, out wallPtR, out roofR);

            // Visual cyan magnetic wall-anchor rings + gentle tactile touch hint
            if (TouchingWallL && !prevTouchL) ZothHaptics.PulseLeft(0.10f, 0.03f);
            if (TouchingWallR && !prevTouchR) ZothHaptics.PulseRight(0.10f, 0.03f);
            prevTouchL = TouchingWallL;
            prevTouchR = TouchingWallR;

            if (climbRingL != null)
            {
                climbRingL.gameObject.SetActive(TouchingWallL || climbL);
                if (TouchingWallL) { climbRingL.position = rt.current.ToWorld(wallPtL); climbRingL.Rotate(0f, 120f * dt, 0f); }
            }
            if (climbRingR != null)
            {
                climbRingR.gameObject.SetActive(TouchingWallR || climbR);
                if (TouchingWallR) { climbRingR.position = rt.current.ToWorld(wallPtR); climbRingR.Rotate(0f, -120f * dt, 0f); }
            }

            Vector3 curRigL = hL != null ? hL.localPosition : Vector3.zero;
            Vector3 curRigR = hR != null ? hR.localPosition : Vector3.zero;

            // Start grabbing a wall
            if (!climbL && gripL && TouchingWallL)
            {
                climbL = true;
                climbR = false; // clean hand-over-hand transfer
                prevHandRigL = curRigL;
                climbRoofY = roofL;
                climbThrowVel = Vector3.zero;
                ZothHaptics.PulseLeft(0.45f, 0.07f);
                if (ZothRig.I != null) ZothRig.I.FlashAbility("> WALL CLIMB [L]", 0.9f);
            }
            if (!climbR && gripR && TouchingWallR)
            {
                climbR = true;
                climbL = false;
                prevHandRigR = curRigR;
                climbRoofY = roofR;
                climbThrowVel = Vector3.zero;
                ZothHaptics.PulseRight(0.45f, 0.07f);
                if (ZothRig.I != null) ZothRig.I.FlashAbility("> WALL CLIMB [R]", 0.9f);
            }

            // Active pulling motion: hand moves down in rig space -> player rises in zone space!
            Quaternion rigRot = Quaternion.Euler(0f, yaw, 0f);
            if (climbL)
            {
                if (!gripL)
                {
                    climbL = false;
                    ReleaseClimbBoost(rt);
                }
                else
                {
                    Vector3 deltaLocal = prevHandRigL - curRigL;
                    prevHandRigL = curRigL;
                    Vector3 worldDelta = rigRot * deltaLocal * 1.24f;
                    pos += worldDelta;
                    climbThrowVel = Vector3.Lerp(climbThrowVel, worldDelta / Mathf.Max(0.01f, dt), 0.45f);
                }
            }
            else if (climbR)
            {
                if (!gripR)
                {
                    climbR = false;
                    ReleaseClimbBoost(rt);
                }
                else
                {
                    Vector3 deltaLocal = prevHandRigR - curRigR;
                    prevHandRigR = curRigR;
                    Vector3 worldDelta = rigRot * deltaLocal * 1.24f;
                    pos += worldDelta;
                    climbThrowVel = Vector3.Lerp(climbThrowVel, worldDelta / Mathf.Max(0.01f, dt), 0.45f);
                }
            }
        }

        void ReleaseClimbBoost(ZothRuntime rt)
        {
            // Fling/mantle launch when releasing a climb grip!
            vy = Mathf.Clamp(climbThrowVel.y, 0f, 6.8f);

            // Auto-mantle onto skyscraper rooftop if releasing near the top edge!
            if (climbRoofY > 1f && pos.y >= climbRoofY - 1.35f)
            {
                if (ZothRig.I != null) ZothRig.I.FlashAbility("> ROOFTOP MANTLE", 1.1f);
                RegisterParkourMove(rt, ParkourMove.ClimbMantle, "MANTLE");
                float flowBoost = FlowSpeedMultiplier;
                vel = new Vector3(climbThrowVel.x, 0f, climbThrowVel.z) * flowBoost;
                vy = Mathf.Max(vy, 4.6f);
                Vector3 fwd = rt.head != null ? Vector3.ProjectOnPlane(rt.head.forward, Vector3.up).normalized : Vector3.forward;
                vel += fwd * (2.4f * flowBoost);
                ZothHaptics.PulseBoth(0.38f, 0.08f);
            }
            else
            {
                if (vy >= 2.6f) RegisterParkourMove(rt, ParkourMove.ClimbMantle, "CLIMB VAULT");
                float flowBoost = FlowSpeedMultiplier;
                vel = new Vector3(climbThrowVel.x, 0f, climbThrowVel.z) * flowBoost;
            }
        }

        // ---- Parkour Flow Momentum System (4.0s chain window, 1x..5x, up to +28% speed) ----
        void UpdateFlowTimer(float dt)
        {
            if (FlowTimer <= 0f) return;

            if (IsWallRunning || IsGrappling || IsClimbing)
            {
                // Prevent flow expiring mid-maneuver while actively wall-running, grappling, or climbing
                FlowTimer = Mathf.Max(FlowTimer - dt * 0.25f, 1.0f);
            }
            else
            {
                FlowTimer = Mathf.Max(0f, FlowTimer - dt);
            }

            if (FlowTimer <= 0f) ResetFlow();
        }

        void RegisterParkourMove(ZothRuntime rt, ParkourMove move, string label)
        {
            if (move == ParkourMove.None) return;

            bool wasActive = FlowTimer > 0f;
            bool chainedUp = false;
            bool newBest = false;

            if (!wasActive)
            {
                FlowChain = 1;
                FlowStreak = 1;
            }
            else if (move != lastFlowMove)
            {
                FlowStreak++;
                if (FlowChain < FlowMaxChain)
                {
                    FlowChain++;
                    chainedUp = true;
                }
                else
                {
                    // Peak 5x flow maintained: crisp rhythm pulse
                    ZothHaptics.PulseBoth(0.48f, 0.055f);
                }
            }

            FlowTimer = FlowWindow;
            lastFlowMove = move;
            LastFlowMoveName = label;
            FlowStateVersion++;

            if (FlowChain > BestFlowChain)
            {
                BestFlowChain = FlowChain;
                PlayerPrefs.SetInt(BestFlowPrefsKey, BestFlowChain);
                PlayerPrefs.Save();
                newBest = true;
            }
            if (FlowStreak > BestFlowStreak)
            {
                BestFlowStreak = FlowStreak;
                PlayerPrefs.SetInt(BestFlowStreakPrefsKey, BestFlowStreak);
                PlayerPrefs.Save();
            }

            ZothMusic.SetFlowChain(FlowChain);

            if (chainedUp)
            {
                float amp = Mathf.Clamp01(0.32f + (FlowChain - 1) * 0.14f);
                float dur = 0.055f + (FlowChain - 1) * 0.015f;
                ZothHaptics.PulseBoth(amp, dur);
                ZothMusic.Sfx(FlowChain >= FlowMaxChain ? "level" : "loot");
                if (rt != null && rt.current != null)
                    ZothGlyphRain.Pulse(rt.current.ToWorld(pos), FlowChain >= 4 ? ZothPal.GD : new Color(0.16f, 0.95f, 1f, 1f));
                if (ZothRig.I != null)
                {
                    string bestTag = newBest ? "  \u2605 NEW BEST" : "";
                    ZothRig.I.FlashAbility(
                        string.Format("> FLOW {0}x (+{1}% SPD) \u00b7 {2}{3}", FlowChain, FlowBoostPercent, label, bestTag),
                        1.65f);
                }
            }
        }

        void ResetFlow()
        {
            if (FlowChain != 1 || FlowTimer > 0f || FlowStreak != 0 || lastFlowMove != ParkourMove.None)
            {
                FlowChain = 1;
                FlowTimer = 0f;
                FlowStreak = 0;
                lastFlowMove = ParkourMove.None;
                LastFlowMoveName = "";
                FlowStateVersion++;
                ZothMusic.SetFlowChain(0);
            }
        }

        void UpdateTimeDilation(float dt, float wantMosh, Vector3 moveDir)
        {
            MoshIntensity = Mathf.Lerp(MoshIntensity, wantMosh, 1f - Mathf.Exp(-10f * dt));
            float targetScale = dashMoshT > 0f ? 0.16f : (IsSprinting ? 0.36f : 1.0f);
            TimeScale = Mathf.Lerp(TimeScale, targetScale, 1f - Mathf.Exp(-9f * dt));
            WorldTime += dt * TimeScale;

            Shader.SetGlobalFloat(MoshId, MoshIntensity);
            Shader.SetGlobalFloat(SlowTimeId, WorldTime);
            Shader.SetGlobalVector(VelDirId, new Vector4(moveDir.x, moveDir.y, moveDir.z, MoshIntensity));
        }

        public void CycleTheme()
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.current == null) return;
            int next = (ZothPal.ThemeIndex + 1) % ZothPal.Themes.Length;
            var keepZone = rt.current.id;
            var keepPos = pos;
            var keepYaw = yaw;
            rt.RebuildWorld(keepPos, keepYaw, keepZone, next);
            pos = keepPos; yaw = keepYaw;
            vel = Vector3.zero; vy = 0f; grounded = true; jumpsLeft = 2; climbL = false; climbR = false;
            ZothRuntime.Play2D(rt.Sfx("gate"), 0.3f);
        }

        void Comfort(float dt, float planarSpeed)
        {
            float want = Mathf.Clamp01((planarSpeed - 1.4f) / (RunSpeed - 1.4f));
            flash = Mathf.Max(0f, flash - dt * FlashDecay);
            float amt = Mathf.Min(VignetteMax, Mathf.Max(want * 0.58f, flash));
            if (vigMat != null)
            {
                float cur = vigMat.GetFloat("_Amount");
                vigMat.SetFloat("_Amount", Mathf.Lerp(cur, amt, 1f - Mathf.Exp(-7f * dt)));
                vigMat.SetColor("_Color", Color.black);
            }
        }

        public void TriggerFlash() { flash = FlashPeak; }

        // Additive v5.0 Cyber Jump-Pad skyward launch — chains directly into Double-Jump, Grapple & Parkour Flow
        public void LaunchFromPad(float upSpeed, Vector3 horizontalBoost, string flowLabel = "JUMP-PAD")
        {
            var rt = ZothRuntime.I;
            climbL = false;
            climbR = false;
            grappleT = 0f;
            IsWallRunning = false;
            grounded = false;
            vy = Mathf.Max(vy, upSpeed);
            vel = new Vector3(vel.x + horizontalBoost.x, 0f, vel.z + horizontalBoost.z);
            jumpsLeft = 2; // Full mid-air double-jump & rooftop grapple chain ready!
            dashMoshT = Mathf.Max(dashMoshT, 0.42f);
            if (grappleBeam != null) grappleBeam.enabled = false;
            if (rt != null) RegisterParkourMove(rt, ParkourMove.JumpPad, flowLabel);
        }

        public void Travel(ZothZone to, Vector3 localSpawn, float yawDeg)
        {
            var rt = ZothRuntime.I;
            if (rt == null || to == null) return;
            ZothRuntime.Play2D(rt.Sfx("gate"), 0.4f);
            ZothHaptics.PulseBoth(0.55f, 0.12f);
            pos = localSpawn;
            yaw = yawDeg;
            pos.y = to.h(pos.x, pos.z);
            vel = Vector3.zero; vy = 0f; grounded = true; jumpsLeft = 2; stepAcc = 0f;
            climbL = false; climbR = false; dashMoveT = 0f; dashMoshT = 0f;
            grappleT = 0f; IsWallRunning = false; prevWallRunning = false;
            ResetFlow();
            if (grappleBeam != null) grappleBeam.enabled = false;
            rt.SetZone(to, pos, yaw, true);
        }

        void BuildVignette(Transform head)
        {
            if (head == null) return;

            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = "ZothVignette";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(head, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.34f);
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = new Vector3(3.6f, 2.4f, 1f);

            vigMat = new Material(ZothMat.Vignette);
            vigMat.name = "vignette";
            vigMat.SetColor("_Color", Color.black);
            vigMat.SetFloat("_Amount", 0f);
            vigMat.SetFloat("_InnerRadius", 0.44f);
            vigMat.SetFloat("_OuterRadius", 1.06f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = vigMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.allowOcclusionWhenDynamic = false;
            Debug.LogError("[Zoth] comfort + datamosh vignette mounted on '" + head.name + "'");
        }
    }
}
