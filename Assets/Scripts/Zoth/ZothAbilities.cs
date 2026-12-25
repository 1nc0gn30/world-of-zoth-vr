using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace Zoth
{
    // World of Zoth - the VR player's ability wheel for 1nc0gn30.
    //
    // Holds the exact 11-skill kit the web/Android build arms the player with: the six
    // base skills from data.js SKILLS (ping, patch, exploit, firewall, trace, sudo rm -rf)
    // plus the five content.js pushes onto PARTY_BASE.me.skills (overclock, ddos, rootkit,
    // zero-day, whoami), each with its real EN cost and description. Energy regenerates
    // toward the web value of 30 and every cast spends its cost; a cast that cannot be
    // afforded fails visibly (a red lattice burst in front of the player, "not enough EN").
    //
    // Casting fires a real additive lattice effect (LineBuf ring + DotBuf shell) built with
    // the same buffers/materials as the world, tinted with the ability's own colour and
    // animated by a timer in Update. Nothing here is a stub.
    //
    // Controls (only the bindings left free by ZothRig/ZothPlayer):
    //   LEFT  X  (primaryButton)        -> Toggle() the wheel
    //   RIGHT stick press (primary2DAxisClick) -> Cycle(+1)
    //   LEFT  Y  (secondaryButton)      -> Cycle(-1) / Close()
    //   RIGHT trigger (triggerButton) while the wheel is open -> Cast()
    // Devices are refreshed at most every 1.5s like ZothRig; buttons are edge-tracked.
    public class ZothAbilities : MonoBehaviour
    {
        public static ZothAbilities I;

        // ---- the real 1nc0gn30 kit (names, EN costs and descriptions taken verbatim) ----
        class Sk
        {
            public readonly string name, desc;
            public readonly int cost, gain;   // gain = EN refunded on cast (ping +4, overclock +10)
            public readonly float cool;       // seconds before it can cast again
            public readonly Color col;
            public Sk(string name, int cost, int gain, float cool, string desc, Color col)
            { this.name = name; this.cost = cost; this.gain = gain; this.cool = cool; this.desc = desc; this.col = col; }
        }

        // Kernel-module passives (content.js:148-150, verbatim). o* offence / d* defence /
        // t* tech. In this non-battle port the three tech modules drive the energy system:
        // "swap file" (+20% EN) raises regen, "cron job" (+2 EN/round) adds flat regen, and
        // "jit" (skills cost 20% less) shortens recharge - so the advertised EN costs stay the
        // real web values while the passives still have a live, visible effect.
        class Mod
        {
            public readonly string name, branch, req, desc;
            public Mod(string n, string b, string r, string d) { name = n; branch = b; req = r; desc = d; }
        }

        const float EnMax = 30f;      // data.js:5  en:30
        const float EnRegen = 2.5f;   // base EN per second (web gains +3 per round)
        const int PerPage = 6;
        const float FxDur = 0.8f;

        const string MsgNoEn = "not enough EN";
        const string MsgCool = "on cooldown";

        static readonly int IntId = Shader.PropertyToID("_Intensity");

        public ZothRig rig;

        Sk[] kit;
        Mod[] mods;
        string modLine = "";
        float[] cd;
        int sel, page;
        float en;
        float regenRate = EnRegen, cdMul = 1f;   // after kernel-module passives are applied
        bool isOpen;

        // ---- cast effect (built once, animated in Update) ----
        Transform fxRoot, ringT, dotT;
        MeshFilter ringF, dotF;
        Mesh[] ringMesh, dotMesh;
        Material ringM, dotM;
        float fxT, fxSpin;
        bool fxActive;

        // ---- cached HUD strings (rebuilt only when selection / page / EN / open / msg change) ----
        string statusCache = "";
        string wheelCache = "";
        int cSel = -1, cPage = -1, cEnq = int.MinValue;
        bool cOpen, cMsg;
        readonly StringBuilder sbStatus = new StringBuilder(160);
        readonly StringBuilder sbWheel = new StringBuilder(512);

        // ---- input ----
        InputDevice dl, dr;
        float devT = -10f;
        bool lx, ly, lrs, ltrig;

        public bool IsOpen { get { return isOpen; } }

        public string StatusLine { get { EnsureStrings(); return statusCache; } }

        public string WheelText { get { EnsureStrings(); return isOpen ? wheelCache : ""; } }

        // ---- v8.0 structured accessors for the interactive 2x3 HoloGlass Ability Deck UI ----
        public int SkillCount { get { return kit != null ? kit.Length : 0; } }
        public int PerPageCount { get { return PerPage; } }
        public int Page { get { return page; } }
        public int PageCount { get { return kit != null ? (kit.Length + PerPage - 1) / PerPage : 1; } }
        public int SelectedIndex { get { return sel; } }
        public float Energy { get { return en; } }
        public float MaxEnergy { get { return EnMax + (ZothGame.I != null ? ZothGame.I.bonusEn : 0); } }

        public void GetSkillInfo(int idx, out string name, out string desc, out int cost, out float cooldownRem, out Color col, out bool canAfford)
        {
            if (kit == null || idx < 0 || idx >= kit.Length)
            {
                name = ""; desc = ""; cost = 0; cooldownRem = 0f; col = ZothPal.GD; canAfford = false;
                return;
            }
            Sk s = kit[idx];
            name = s.name;
            desc = s.desc;
            cost = s.cost;
            cooldownRem = cd != null && idx < cd.Length ? Mathf.Max(0f, cd[idx]) : 0f;
            col = s.col;
            canAfford = en + 0.0001f >= s.cost;
        }

        public void SelectSkill(int idx)
        {
            if (kit == null || kit.Length == 0) return;
            sel = Mathf.Clamp(idx, 0, kit.Length - 1);
            page = sel / PerPage;
            fb();
        }

        public void NextPage()
        {
            if (kit == null || kit.Length == 0) return;
            int pc = PageCount;
            page = (page + 1) % Mathf.Max(1, pc);
            sel = Mathf.Clamp(page * PerPage, 0, kit.Length - 1);
            fb();
        }

        public bool SelectAndCast(int idx)
        {
            SelectSkill(idx);
            return Cast();
        }

        // =====================================================================
        public static void Build(ZothRig rig)
        {
            if (I != null) return;
            if (rig == null) return;
            var go = new GameObject("ZothAbilities");
            go.transform.SetParent(rig.transform, false);
            I = go.AddComponent<ZothAbilities>();
            if (I != null)
                Debug.LogError("[Zoth] abilities mounted: " + I.kit.Length + " skills (1nc0gn30 kit), EN max " + EnMax);
        }

        void Awake()
        {
            I = this;
            BuildKit();
            BuildMods();
            ApplyMods();
            cd = new float[kit.Length];
            en = EnMax;
            BuildFxMeshes();
            BuildFx();
            fb();
        }

        void BuildMods()
        {
            mods = new Mod[]
            {
                // content.js:148 (offense branch)
                new Mod("overflow",    "offense", "",   "+10% ATK."),
                new Mod("race window", "offense", "o1", "wider crit window on timed strikes."),
                new Mod("heap spray",  "offense", "o2", "crits restore 4 EN."),
                // content.js:149 (defense branch)
                new Mod("hardening",   "defense", "",   "+15% HP."),
                new Mod("honeypot",    "defense", "d1", "wider block / parry window."),
                new Mod("airgap",      "defense", "d2", "start every battle with a firewall."),
                // content.js:150 (tech branch)
                new Mod("swap file",   "tech",    "",   "+20% EN."),
                new Mod("cron job",    "tech",    "t1", "+2 EN for the crew every round."),
                new Mod("jit",         "tech",    "t2", "skills cost 20% less."),
            };
        }

        // Wire the tech-module passives into the energy model and cache the passive list.
        void ApplyMods()
        {
            regenRate = EnRegen;
            cdMul = 1f;
            var sb = new StringBuilder(96);
            sb.Append("passives:");
            for (int i = 0; i < mods.Length; i++)
            {
                Mod m = mods[i];
                if (m.name == "swap file") regenRate *= 1.2f;      // +20% EN
                else if (m.name == "cron job") regenRate += 0.5f;  // +2 EN/round analogue
                else if (m.name == "jit") cdMul *= 0.8f;           // skills recharge 20% faster
                sb.Append(' ').Append(m.name).Append(i < mods.Length - 1 ? "," : " ");
            }
            modLine = sb.ToString();
        }

        void fb() { cSel = -1; cPage = -1; cEnq = int.MinValue; }

        void BuildKit()
        {
            var a = ZothPal.Accent;
            var d = ZothPal.AccentDim;
            var core = ZothPal.CORE;
            var red = ZothPal.RED;
            kit = new Sk[]
            {
                // --- data.js:14-19 (base six) ---
                new Sk("ping",        0, 4,  0.30f, "basic packet hit. +4 EN. time it for a crit.", a),    // data.js:14
                new Sk("patch",       6, 0,  1.00f, "heal one ally.", core),                              // data.js:15
                new Sk("exploit",     8, 0,  1.20f, "2.1x, ignores firewalls.", red),                     // data.js:16
                new Sk("firewall",    6, 0,  2.00f, "party takes half damage for 2 turns.", d),           // data.js:17
                new Sk("trace",       4, 0,  0.80f, "mark: +50% damage taken for 3 turns.", red),         // data.js:18
                new Sk("sudo rm -rf",18, 0,  2.50f, "root-level wipe on every enemy.", red),              // data.js:19
                // --- content.js:29-33 (the five pushed onto PARTY_BASE.me.skills) ---
                new Sk("overclock",   6,10,  2.00f, "+40% attack for 3 turns, +10 EN.", a),               // content.js:29
                new Sk("ddos",       12, 0,  1.50f, "5 packets on random enemies.", red),                 // content.js:30
                new Sk("rootkit",    14, 0,  2.00f, "hits all, traces all for 3 turns.", red),            // content.js:31
                new Sk("zero-day",   20, 0,  2.50f, "3.8x, ignores firewalls. time it.", red),            // content.js:32
                new Sk("whoami",     30, 0,  3.00f, "revives and heals the whole crew.", core),           // content.js:33
                new Sk("quorum",      0, 0,  6.00f, "21 beams. one quorum. (Aether)", core),              // data.js:20
            };
        }

        // ===================================================================== effect geometry
        void BuildFxMeshes()
        {
            int n = kit.Length + 1;   // +1 = the red "cast failed" mesh
            ringMesh = new Mesh[n];
            dotMesh = new Mesh[n];
            for (int i = 0; i < n; i++)
            {
                Color c = i < kit.Length ? kit[i].col : ZothPal.RED;
                ringMesh[i] = BuildRing(c, i);
                dotMesh[i] = BuildDot(c, i);
            }
        }

        // A vertical portal-style ring: outer ring in the ability colour, inner ring in
        // AccentDeep, and spokes between them. Built with LineBuf (MeshTopology.Lines).
        Mesh BuildRing(Color c, int idx)
        {
            var lb = new LineBuf();
            const int N = 48;
            const float R = 1f;
            Color inner = ZothPal.AccentDeep;
            Color spoke = ZothPal.Scale(c, 0.6f);
            float step = Mathf.PI * 2f / N;
            for (int i = 0; i < N; i++)
            {
                float a0 = i * step, a1 = (i + 1) * step;
                float c0 = Mathf.Cos(a0), s0 = Mathf.Sin(a0), c1 = Mathf.Cos(a1), s1 = Mathf.Sin(a1);
                lb.Add(c0 * R, s0 * R, 0f, c1 * R, s1 * R, 0f, c);
                lb.Add(c0 * R * 0.5f, s0 * R * 0.5f, 0f, c1 * R * 0.5f, s1 * R * 0.5f, 0f, inner);
                if (i % 3 == 0) lb.Add(c0 * R * 0.5f, s0 * R * 0.5f, 0f, c0 * R, s0 * R, 0f, spoke);
            }
            return lb.Build("castRing" + idx);
        }

        // The burst: a fibonacci-shell of billboard dots in the ability colour (DotBuf).
        Mesh BuildDot(Color c, int idx)
        {
            var db = new DotBuf();
            const int N = 72;
            float ga = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int i = 0; i < N; i++)
            {
                float y = 1f - (i / (float)(N - 1)) * 2f;
                float r = Mathf.Sqrt(Mathf.Max(0f, 1f - y * y));
                float th = ga * i;
                db.Add(Mathf.Cos(th) * r, y, Mathf.Sin(th) * r, c, 0.12f, (i % 97) * 0.01f);
            }
            return db.Build("castDot" + idx);
        }

        void BuildFx()
        {
            var rt = ZothRuntime.I;
            var root = new GameObject("ZothCastFx");
            if (rt != null) root.transform.SetParent(rt.transform, false);
            fxRoot = root.transform;

            var rg = new GameObject("ring");
            rg.transform.SetParent(root.transform, false);
            ringT = rg.transform;
            ringF = rg.AddComponent<MeshFilter>();
            var rr = rg.AddComponent<MeshRenderer>();
            ringM = ZothMat.Lines("castRing", Color.white, 1.6f, 3f, 55f, 0.2f);
            rr.sharedMaterial = ringM;
            rr.shadowCastingMode = ShadowCastingMode.Off;
            rr.receiveShadows = false;
            ringF.sharedMesh = ringMesh[0];

            var dg = new GameObject("dots");
            dg.transform.SetParent(root.transform, false);
            dotT = dg.transform;
            dotF = dg.AddComponent<MeshFilter>();
            var rr2 = dg.AddComponent<MeshRenderer>();
            dotM = ZothMat.Dots("castDots", 1.8f, 3f, 55f, 0.2f);
            rr2.sharedMaterial = dotM;
            rr2.shadowCastingMode = ShadowCastingMode.Off;
            rr2.receiveShadows = false;
            dotF.sharedMesh = dotMesh[0];

            SetIntensity(0f);
            fxActive = false;
        }

        void SetIntensity(float v)
        {
            if (ringM != null) ringM.SetFloat(IntId, v);
            if (dotM != null) dotM.SetFloat(IntId, v);
        }

        // ===================================================================== public API
        public void Toggle() { isOpen = !isOpen; }

        public void Close() { isOpen = false; }

        public void Cycle(int dir)
        {
            if (kit == null || kit.Length == 0 || dir == 0) return;
            int n = kit.Length;
            sel = ((sel + dir) % n + n) % n;
            page = sel / PerPage;
        }

        public bool Cast()
        {
            if (kit == null || kit.Length == 0) return false;
            Sk s = kit[sel];

            if (cd[sel] > 0f) { msg = MsgCool; msgT = 1.0f; return false; }
            if (en + 0.0001f < s.cost)
            {
                msg = MsgNoEn; msgT = 1.4f;
                SpawnFx(0, true);          // visible failure: red lattice burst in front of the player
                return false;
            }

            en -= s.cost;
            if (s.gain > 0) { en += s.gain; if (en > MaxEnergy) en = MaxEnergy; }
            cd[sel] = s.cool * cdMul;
            SpawnFx(sel, false);
            msg = s.name; msgT = 0.9f;

            // Live combat & world sonar pulse integration (matches 1nc0gn30.si web game)
            Vector3 aimOrigin = transform.position;
            Vector3 aimDir = transform.forward;
            if (ZothRig.I != null && ZothRig.I.HandR != null)
            {
                aimOrigin = ZothRig.I.HandR.position;
                aimDir = ZothRig.I.HandR.forward;
            }
            else if (ZothRuntime.I != null && ZothRuntime.I.head != null)
            {
                aimOrigin = ZothRuntime.I.head.position;
                aimDir = ZothRuntime.I.head.forward;
            }
            ZothGlyphRain.Pulse(aimOrigin, s.col);
            if (ZothCombat.I != null) ZothCombat.I.ApplySkill(s.name, aimOrigin, aimDir);
            return true;
        }

        public bool QuickPing(Vector3 origin, Vector3 dir)
        {
            if (kit == null || kit.Length == 0 || cd[0] > 0f) return false;
            cd[0] = kit[0].cool * cdMul;
            en = Mathf.Min(MaxEnergy, en + kit[0].gain);
            SpawnFx(0, false);
            ZothGlyphRain.Pulse(origin, ZothPal.GD);
            if (ZothCombat.I != null) return ZothCombat.I.ApplySkill("ping", origin, dir);
            return false;
        }

        // ===================================================================== input + frame
        void Update()
        {
            if (kit == null) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);

            if (en < MaxEnergy) { en += regenRate * dt; if (en > MaxEnergy) en = MaxEnergy; }
            for (int i = 0; i < cd.Length; i++) if (cd[i] > 0f) cd[i] -= dt;
            if (msgT > 0f) msgT -= dt;

            RefreshDevices();

            if ((ZothCine.I != null && ZothCine.I.Playing) || (ZothGame.I != null && ZothGame.I.IsDialogueOpen))
            {
                UpdateFx(dt);
                return;
            }

            bool x = Btn(dl, CommonUsages.primaryButton);
            if (x && !lx) Toggle();
            lx = x;

            // Left Y: cycle skills when wheel is open; cycle colour theme when wheel is closed
            bool y = Btn(dl, CommonUsages.secondaryButton);
            if (y && !ly)
            {
                if (isOpen) Cycle(1);
                else if (ZothPlayer.I != null) ZothPlayer.I.CycleTheme();
            }
            ly = y;

            // Right B closes the ability wheel cleanly if open
            bool rb = Btn(dr, CommonUsages.secondaryButton);
            if (rb && !lrs && isOpen) Close();
            lrs = rb;

            bool tr = Btn(dr, CommonUsages.triggerButton);
            // If ZothRig's interactive 2x3 Ability Deck laser is hovering a button/card, ZothRig handles the click cleanly;
            // otherwise pulling Right Trigger casts the currently highlighted skill.
            if (tr && !ltrig && isOpen && (ZothRig.I == null || !ZothRig.I.AbilityLaserHandled)) Cast();
            ltrig = tr;

            UpdateFx(dt);
        }

        void RefreshDevices()
        {
            if (Time.unscaledTime - devT < 1.5f && dl.isValid && dr.isValid) return;
            devT = Time.unscaledTime;
            dl = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
            dr = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
        }

        static bool Btn(InputDevice d, InputFeatureUsage<bool> u)
        {
            if (!d.isValid) return false;
            bool v;
            return d.TryGetFeatureValue(u, out v) && v;
        }

        // ===================================================================== the cast effect
        void SpawnFx(int idx, bool fail)
        {
            if (fxRoot == null || ringF == null) return;
            int m = fail ? kit.Length : idx;
            ringF.sharedMesh = ringMesh[m];
            dotF.sharedMesh = dotMesh[m];

            Vector3 p = FocusPoint();
            fxRoot.position = p;

            Vector3 fwd = Vector3.forward;
            if (ZothRuntime.I != null && ZothRuntime.I.head != null)
            {
                fwd = p - ZothRuntime.I.head.position;
                if (fwd.sqrMagnitude < 0.0001f) fwd = ZothRuntime.I.head.forward;
            }
            fxRoot.rotation = Quaternion.LookRotation(fwd.normalized, Vector3.up);

            fxT = FxDur;
            fxSpin = 0f;
            fxActive = true;
            ringT.localScale = Vector3.one * 0.35f;
            dotT.localScale = Vector3.one * 0.30f;
            SetIntensity(2.2f);
        }

        // Target the gate the player is aiming at if one is close and ahead of them,
        // otherwise a point in front of the camera. Allocation-free.
        Vector3 FocusPoint()
        {
            Vector3 hp = transform.position;
            Vector3 fwd = transform.forward;
            var rt = ZothRuntime.I;
            if (rt != null)
            {
                if (rt.head != null) { hp = rt.head.position; fwd = rt.head.forward; }
                else if (rt.rig != null) { hp = rt.rig.position + Vector3.up * 1.6f; fwd = rt.rig.forward; }

                var z = rt.current;
                if (z != null && z.portals != null)
                {
                    Vector3 best = Vector3.zero;
                    float bestDot = 0.6f;
                    bool found = false;
                    for (int i = 0; i < z.portals.Count; i++)
                    {
                        var po = z.portals[i];
                        Vector3 wp = z.ToWorld(new Vector3(po.pos.x, z.h(po.pos.x, po.pos.z), po.pos.z));
                        wp.y += 2.0f;
                        Vector3 d = wp - hp;
                        float dist = d.magnitude;
                        if (dist < 1f || dist > 14f) continue;
                        float dot = Vector3.Dot(fwd, d / dist);
                        if (dot > bestDot) { bestDot = dot; best = wp; found = true; }
                    }
                    if (found) return best;
                }
            }
            return hp + fwd * 5f;
        }

        void UpdateFx(float dt)
        {
            if (!fxActive) return;
            fxT -= dt;
            float k = 1f - Mathf.Clamp01(fxT / FxDur);
            float rs = 0.35f + 1.5f * k;
            ringT.localScale = new Vector3(rs, rs, rs);
            float ds = 0.30f + 0.9f * k;
            dotT.localScale = new Vector3(ds, ds, ds);
            float fade = (1f - k) * (1f - k);
            ringM.SetFloat(IntId, 2.2f * fade);
            dotM.SetFloat(IntId, 2.6f * fade);
            fxSpin += dt * 130f;
            ringT.localRotation = Quaternion.Euler(0f, 0f, fxSpin);
            if (fxT <= 0f) { fxActive = false; SetIntensity(0f); }
        }

        // ===================================================================== HUD strings
        string msg = "";
        float msgT;

        void EnsureStrings()
        {
            if (kit == null) { statusCache = ""; wheelCache = ""; return; }
            int enq = Mathf.RoundToInt(en);
            bool hasMsg = msgT > 0f;
            if (enq == cEnq && sel == cSel && page == cPage && isOpen == cOpen && hasMsg == cMsg) return;
            cEnq = enq; cSel = sel; cPage = page; cOpen = isOpen; cMsg = hasMsg;
            statusCache = BuildStatus();
            wheelCache = isOpen ? BuildWheel() : "";
        }

        string BuildStatus()
        {
            sbStatus.Length = 0;
            sbStatus.Append(kit.Length).Append(" abilities");
            sbStatus.Append("  \u00b7  A/K: ").Append(kit[sel].name);
            sbStatus.Append(" (").Append(kit[sel].cost).Append(" EN)");
            sbStatus.Append("  \u00b7  EN ").Append(Mathf.RoundToInt(en)).Append('/').Append((int)MaxEnergy);
            if (msgT > 0f) sbStatus.Append("  \u00b7  ").Append(msg);
            return sbStatus.ToString();
        }

        string BuildWheel()
        {
            sbWheel.Length = 0;
            sbWheel.Append("ABILITIES  1nc0gn30   EN ").Append(Mathf.RoundToInt(en)).Append('/').Append((int)MaxEnergy).Append('\n');

            int start = page * PerPage;
            int end = Mathf.Min(start + PerPage, kit.Length);
            for (int i = start; i < end; i++)
            {
                Sk s = kit[i];
                sbWheel.Append(i == sel ? "> " : "  ").Append(s.name);
                int pad = 14 - s.name.Length;
                if (pad < 1) pad = 1;
                sbWheel.Append(' ', pad);
                sbWheel.Append(s.cost).Append(" EN");
                if (cd[i] > 0f) sbWheel.Append("  *");
                else if (en + 0.0001f < s.cost) sbWheel.Append("  -");
                sbWheel.Append('\n');
            }

            sbWheel.Append(kit[sel].desc).Append('\n');
            sbWheel.Append("page ").Append(page + 1).Append('/').Append((kit.Length + PerPage - 1) / PerPage);
            sbWheel.Append('\n').Append(modLine);
            return sbWheel.ToString();
        }
    }
}
