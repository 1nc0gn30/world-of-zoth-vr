using System;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace Zoth
{
    // =========================================================================
    // ZothDeck v8.0 — In-VR Lab & Story Deck Player with HoloGlass Framing,
    // Large Razor-Sharp SDF TextMeshPro Typography, Laser Pointer + Cursor,
    // and Tactile Hoverable Option & Keyboard Keys.
    // =========================================================================
    public class ZothDeck : MonoBehaviour
    {
        public static ZothDeck Mount(Transform parent)
        {
            var go = new GameObject("ZothDeck");
            if (parent != null) go.transform.SetParent(parent, false);
            var d = go.AddComponent<ZothDeck>();
            I = d;

            var l = GameObject.Find("ZothHandL");
            if (l != null) d.handL = l.transform;
            var r = GameObject.Find("ZothHandR");
            if (r != null) d.handR = r.transform;
            return d;
        }

        public void Open(string deckId)
        {
            var d = ZothDeckData.Get(deckId);
            if (d == null)
            {
                Debug.LogError("[ZothDeck] no deck '" + (deckId ?? "<null>") + "'");
                return;
            }
            if (!_built) Build();

            _deck = d;
            _step = 0;
            _stage = 0;
            _pick = -1;
            _typed.Length = 0;
            _status = "";

            panelGo.SetActive(true);
            PlacePanel();
            LayOut();
            _open = true;
        }

        public void Close()
        {
            _open = false;
            _hover = -1;
            if (panelGo != null) panelGo.SetActive(false);
            if (deckLaser != null) deckLaser.enabled = false;
            if (cursorGo != null) cursorGo.SetActive(false);
        }

        public bool IsOpen { get { return _open; } }
        public static ZothDeck I;
        public string CurrentId { get { return _open && _deck != null ? _deck.id : null; } }

        const float PW = 2.02f;
        const float PH = 1.34f;
        const float M  = 0.08f;
        const float ZT = -0.014f; // -Z faces the player!
        const int MAXROWS = 40;
        const string KEYS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";

        const int ACT_NEXT = 1, ACT_CLOSE = 2, ACT_PICK = 3, ACT_KEY = 4, ACT_DEL = 5, ACT_OK = 6;

        bool _built, _open;
        ZothDeckData.Deck _deck;
        int _step, _stage, _pick = -1;
        readonly StringBuilder _typed = new StringBuilder(64);
        string _status = "";

        Transform deckRoot, panel, handL, handR;
        GameObject panelGo, cursorGo, fieldGo;
        LineRenderer deckLaser;

        TextMeshPro titleT, subT, progT, whoT, bodyT, replyT, fieldT, statusT;

        ZothUI.UiButton[] rowBtns;
        int[] ract, rarg;
        int rowCount, _hover = -1;

        string[] keyStr;
        float _faceYaw;
        float _devT = -10f;
        bool _held, _prevB;
        InputDevice _ld, _rd;

        void Build()
        {
            _built = true;
            deckRoot = transform;

            panelGo = new GameObject("ZothDeckPanel");
            panel = panelGo.transform;
            panel.SetParent(deckRoot, false);

            Material pm, bm;
            ZothUI.CreatePanel(panel, "backGlass", Vector3.zero, PW, PH,
                new Color(0.010f, 0.018f, 0.036f, 0.92f), ZothPal.GD, true, out pm, out bm);

            float hw = PW * 0.5f, hh = PH * 0.5f;

            // Header divider line
            var divGo = new GameObject("deckDiv");
            divGo.transform.SetParent(panel, false);
            var lb = new LineBuf();
            lb.Add(-hw + M, hh - 0.22f, -0.008f, hw - M, hh - 0.22f, -0.008f, ZothPal.GD);
            divGo.AddComponent<MeshFilter>().sharedMesh = lb.Build("deckDivMesh");
            var dmr = divGo.AddComponent<MeshRenderer>();
            dmr.sharedMaterial = ZothMat.Lines("deckDivMat", Color.white, 1.15f, 0.05f, 40f, 0.05f);
            dmr.shadowCastingMode = ShadowCastingMode.Off;
            dmr.receiveShadows = false;

            titleT  = ZothUI.CreateText(panel, "title", "", new Vector3(-hw + M + 0.66f, hh - 0.085f, ZT), 1.32f, 0.11f, 0.68f, TextAlignmentOptions.MidlineLeft, ZothPal.GD, true, true, 0.42f);
            subT    = ZothUI.CreateText(panel, "sub",   "", new Vector3(-hw + M + 0.66f, hh - 0.165f, ZT), 1.32f, 0.08f, 0.44f, TextAlignmentOptions.MidlineLeft, new Color(0.32f, 0.94f, 1f, 1f), true, true, 0.30f);
            progT   = ZothUI.CreateText(panel, "prog",  "", new Vector3(hw - M - 0.40f, hh - 0.095f, ZT), 0.32f, 0.09f, 0.44f, TextAlignmentOptions.MidlineRight, ZothPal.BONE, true, true, 0.30f);
            whoT    = ZothUI.CreateText(panel, "who",   "", new Vector3(0f, hh - 0.285f, ZT), PW - 2f * M, 0.09f, 0.58f, TextAlignmentOptions.MidlineLeft, ZothPal.GD, true, true, 0.38f);
            bodyT   = ZothUI.CreateText(panel, "body",  "", new Vector3(0f, 0.17f, ZT), PW - 2f * M, 0.42f, 0.58f, TextAlignmentOptions.TopLeft, new Color(0.96f, 0.95f, 0.92f, 1f), false, true, 0.38f);
            bodyT.lineSpacing = 10f;
            replyT  = ZothUI.CreateText(panel, "reply", "", new Vector3(0f, -0.14f, ZT), PW - 2f * M, 0.34f, 0.56f, TextAlignmentOptions.TopLeft, ZothPal.CORE, true, true, 0.38f);
            statusT = ZothUI.CreateText(panel, "status","", new Vector3(0f, -0.54f, ZT), PW - 2f * M, 0.09f, 0.48f, TextAlignmentOptions.Center, ZothPal.RED, true, true, 0.32f);

            // Typed-answer field
            fieldGo = ZothUI.CreatePanel(panel, "fieldPlate", new Vector3(0f, 0.14f, -0.008f), PW - 2f * M, 0.115f,
                new Color(0.018f, 0.036f, 0.068f, 0.90f), new Color(0.22f, 0.92f, 1f, 1f), true, out pm, out bm);
            fieldT = ZothUI.CreateText(panel, "field", "", new Vector3(0f, 0.14f, ZT), PW - 2f * M - 0.08f, 0.095f, 0.58f, TextAlignmentOptions.MidlineLeft, ZothPal.CORE, true, true, 0.36f);

            // Cursor sphere + Laser pointer
            cursorGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cursorGo.name = "ZothDeckCursor";
            var cc = cursorGo.GetComponent<Collider>();
            if (cc != null) Destroy(cc);
            cursorGo.transform.SetParent(panel, false);
            cursorGo.transform.localScale = Vector3.one * 0.024f;
            var cmr = cursorGo.GetComponent<MeshRenderer>();
            cmr.sharedMaterial = ZothUI.CreateEmissivePbrMat("deckCursorMat", ZothPal.GD, 2.2f, 0f, false);
            cmr.shadowCastingMode = ShadowCastingMode.Off;
            cmr.receiveShadows = false;
            cursorGo.SetActive(false);

            var lGo = new GameObject("ZothDeckLaser");
            lGo.transform.SetParent(deckRoot, false);
            deckLaser = lGo.AddComponent<LineRenderer>();
            deckLaser.positionCount = 2;
            deckLaser.startWidth = 0.008f;
            deckLaser.endWidth = 0.004f;
            deckLaser.useWorldSpace = true;
            var lsh = Shader.Find("Sprites/Default");
            deckLaser.sharedMaterial = new Material(lsh != null ? lsh : ZothMat.Lattice);
            deckLaser.startColor = new Color(0.18f, 0.94f, 1f, 0.95f);
            deckLaser.endColor = ZothPal.GD;
            deckLaser.enabled = false;

            // Pooled tactile HoloGlass interactive buttons
            rowBtns = new ZothUI.UiButton[MAXROWS];
            ract = new int[MAXROWS];
            rarg = new int[MAXROWS];
            for (int i = 0; i < MAXROWS; i++)
            {
                rowBtns[i] = ZothUI.CreateButton(panel, "rowBtn_" + i, Vector2.zero, -0.010f, 0.2f, 0.09f, "", 0.48f,
                    ZothPal.DG, new Color(0.20f, 0.95f, 1f, 1f), ZothPal.BONE);
                rowBtns[i].root.SetActive(false);
            }

            keyStr = new string[KEYS.Length];
            for (int i = 0; i < KEYS.Length; i++) keyStr[i] = KEYS[i].ToString();

            panelGo.SetActive(false);
        }

        static void Show(TextMeshPro tm, bool on)
        {
            if (tm != null && tm.gameObject.activeSelf != on) tm.gameObject.SetActive(on);
        }

        void LayOut()
        {
            if (!_built) return;
            for (int i = 0; i < MAXROWS; i++)
                if (rowBtns[i].root.activeSelf) rowBtns[i].root.SetActive(false);
            rowCount = 0;
            _hover = -1;

            int n = (_deck != null && _deck.steps != null) ? _deck.steps.Length : 0;
            float hw = PW * 0.5f, hh = PH * 0.5f;

            titleT.text = _deck != null ? _deck.title.ToUpperInvariant() : "";
            subT.text   = _deck != null ? _deck.sub : "";
            progT.text  = Prog();
            Show(titleT, true); Show(subT, true); Show(progT, true);

            // Big readable [CLOSE] button top-right
            rowCount = AddRow(rowCount, hw - M - 0.12f, hh - 0.095f, 0.24f, 0.105f, "CLOSE", 0.48f, ACT_CLOSE, 0, ZothPal.RED2, ZothPal.BONE);

            if (n == 0)
            {
                HideField();
                Show(whoT, false); Show(bodyT, false); Show(replyT, false); Show(statusT, false);
                return;
            }

            var st = Cur();
            string kind = st.kind != null ? st.kind : "";
            if (kind == "pick") LayPick(st);
            else if (kind == "type") LayType(st);
            else LaySay(st);
        }

        void LaySay(ZothDeckData.Step st)
        {
            HideField();
            bool who = !string.IsNullOrEmpty(st.who);
            if (who) whoT.text = st.who.ToUpperInvariant();
            Show(whoT, who);

            bodyT.transform.localPosition = new Vector3(0f, who ? 0.11f : 0.18f, ZT);
            bodyT.rectTransform.sizeDelta = new Vector2(PW - 2f * M, 0.52f);
            bodyT.text = st.text ?? "";
            Show(bodyT, true);
            Show(replyT, false);
            Show(statusT, false);

            rowCount = AddRow(rowCount, 0f, -0.46f, 0.78f, 0.135f, "NEXT  >", 0.58f, ACT_NEXT, 0, ZothPal.GD, ZothPal.GD);
        }

        void LayPick(ZothDeckData.Step st)
        {
            HideField();
            Show(whoT, false);
            bodyT.transform.localPosition = new Vector3(0f, 0.25f, ZT);
            bodyT.rectTransform.sizeDelta = new Vector2(PW - 2f * M, 0.28f);
            bodyT.text = st.text ?? "";
            Show(bodyT, true);

            if (_stage == 0)
            {
                Show(replyT, false);
                Show(statusT, false);
                var opts = st.opts;
                int nopt = opts == null ? 0 : Mathf.Min(opts.Length, 4);
                float w = PW - 2f * M;
                float hh = 0.125f;
                float gap = 0.022f;
                float y = 0.01f;
                for (int k = 0; k < nopt; k++)
                {
                    rowCount = AddRow(rowCount, 0f, y, w, hh, "  " + opts[k], 0.48f, ACT_PICK, k, ZothPal.DG, ZothPal.BONE, TextAlignmentOptions.MidlineLeft);
                    y -= (hh + gap);
                }
                if (nopt == 0)
                    rowCount = AddRow(rowCount, 0f, -0.46f, 0.78f, 0.135f, "NEXT  >", 0.58f, ACT_NEXT, 0, ZothPal.GD, ZothPal.GD);
            }
            else
            {
                Show(statusT, false);
                string rep = st.reply;
                if (string.IsNullOrEmpty(rep) && st.opts != null && _pick >= 0 && _pick < st.opts.Length)
                    rep = "> " + st.opts[_pick];
                replyT.transform.localPosition = new Vector3(0f, -0.10f, ZT);
                replyT.text = rep ?? "";
                Show(replyT, true);
                rowCount = AddRow(rowCount, 0f, -0.46f, 0.78f, 0.135f, "NEXT  >", 0.58f, ACT_NEXT, 0, ZothPal.GD, ZothPal.GD);
            }
        }

        void LayType(ZothDeckData.Step st)
        {
            Show(whoT, false);
            bodyT.transform.localPosition = new Vector3(0f, 0.32f, ZT);
            bodyT.rectTransform.sizeDelta = new Vector2(PW - 2f * M, 0.20f);
            bodyT.text = st.text ?? "";
            Show(bodyT, true);

            if (_stage == 0)
            {
                fieldGo.SetActive(true);
                Show(fieldT, true);
                UpdateField();
                Show(replyT, false);

                if (string.IsNullOrEmpty(_status)) Show(statusT, false);
                else { statusT.text = _status; Show(statusT, true); }

                int cols = 12;
                float gap = 0.014f;
                float kw = (PW - 2f * M - (cols - 1) * gap) / cols;
                float kh = 0.102f;
                float ky = 0.00f;
                float vstep = kh + 0.018f;

                for (int k = 0; k < KEYS.Length; k++)
                {
                    int rrow = k / cols;
                    int ccol = k % cols;
                    float cx = -PW * 0.5f + M + kw * 0.5f + ccol * (kw + gap);
                    float cy = ky - rrow * vstep;
                    rowCount = AddRow(rowCount, cx, cy, kw, kh, keyStr[k], 0.52f, ACT_KEY, k, ZothPal.DG, ZothPal.BONE);
                }

                float by = ky - 3f * vstep;
                float bw = (PW - 2f * M) * 0.5f - gap * 0.5f;
                rowCount = AddRow(rowCount, -PW * 0.5f + M + bw * 0.5f, by, bw, kh, "DELETE", 0.52f, ACT_DEL, 0, ZothPal.RED2, ZothPal.BONE);
                rowCount = AddRow(rowCount,  PW * 0.5f - M - bw * 0.5f, by, bw, kh, "SUBMIT", 0.52f, ACT_OK, 0, ZothPal.GD, ZothPal.GD);
            }
            else
            {
                HideField();
                Show(statusT, false);
                replyT.transform.localPosition = new Vector3(0f, -0.08f, ZT);
                replyT.text = st.reply ?? "";
                Show(replyT, true);
                rowCount = AddRow(rowCount, 0f, -0.46f, 0.78f, 0.135f, "NEXT  >", 0.58f, ACT_NEXT, 0, ZothPal.GD, ZothPal.GD);
            }
        }

        void HideField()
        {
            if (fieldT != null) fieldT.gameObject.SetActive(false);
            if (fieldGo != null) fieldGo.SetActive(false);
        }

        int AddRow(int i, float cx, float cy, float w, float hh, string label, float fontSize, int act, int arg, Color borderCol, Color textCol,
            TextAlignmentOptions align = TextAlignmentOptions.Center)
        {
            if (i >= MAXROWS) return i;
            var btn = rowBtns[i];
            btn.root.SetActive(true);
            btn.root.transform.localPosition = new Vector3(cx, cy, -0.010f);
            btn.root.transform.localScale = Vector3.one;

            // Resize backing quad & border cleanly
            var plateT = btn.root.transform.Find("plate");
            if (plateT != null) plateT.localScale = new Vector3(w, hh, 1f);
            var borderT = btn.root.transform.Find("border");
            if (borderT != null) borderT.localScale = new Vector3(w / 0.2f, hh / 0.09f, 1f);

            btn.localRect = new Rect(cx - w * 0.5f, cy - hh * 0.5f, w, hh);
            btn.idleAccent = borderCol;
            btn.idleTextCol = textCol;
            btn.label.rectTransform.sizeDelta = new Vector2(w - 0.04f, hh - 0.012f);
            btn.label.fontSize = fontSize;
            btn.label.fontSizeMax = fontSize;
            btn.label.fontSizeMin = Mathf.Max(0.28f, fontSize * 0.6f);
            btn.label.alignment = align;
            btn.label.text = label;
            btn.SetVisual(false, false);

            ract[i] = act;
            rarg[i] = arg;
            return i + 1;
        }

        void UpdateField()
        {
            if (fieldT == null) return;
            bool has = _typed.Length > 0;
            fieldT.text = has ? _typed.ToString() : "(point & click keys below)";
            fieldT.color = has ? ZothPal.CORE : ZothPal.ASH;
        }

        void DoAction(int act, int arg)
        {
            if (!_open) return;
            switch (act)
            {
                case ACT_NEXT:
                    _step++;
                    int n = (_deck != null && _deck.steps != null) ? _deck.steps.Length : 0;
                    if (_step >= n) { Close(); return; }
                    _stage = 0; _pick = -1; _typed.Length = 0; _status = "";
                    LayOut();
                    break;
                case ACT_CLOSE:
                    Close();
                    break;
                case ACT_PICK:
                    _pick = arg; _stage = 1;
                    LayOut();
                    break;
                case ACT_KEY:
                    if (arg >= 0 && arg < KEYS.Length && _typed.Length < 40)
                    {
                        _typed.Append(KEYS[arg]);
                        if (!string.IsNullOrEmpty(_status)) { _status = ""; Show(statusT, false); }
                        UpdateField();
                    }
                    break;
                case ACT_DEL:
                    if (_typed.Length > 0) { _typed.Length--; UpdateField(); }
                    break;
                case ACT_OK:
                    CheckTyped();
                    break;
            }
        }

        void CheckTyped()
        {
            var st = Cur();
            string key = st.key != null ? st.key.Trim() : "";
            string typed = _typed.ToString().Trim();
            bool ok = key.Length == 0 || string.Equals(typed, key, StringComparison.OrdinalIgnoreCase);
            if (ok) { _stage = 2; _status = ""; LayOut(); }
            else { _status = "NOT QUITE — TRY AGAIN"; LayOut(); }
        }

        ZothDeckData.Step Cur()
        {
            if (_deck == null || _deck.steps == null || _step < 0 || _step >= _deck.steps.Length)
                return default(ZothDeckData.Step);
            return _deck.steps[_step];
        }

        string Prog()
        {
            int n = (_deck != null && _deck.steps != null) ? _deck.steps.Length : 0;
            int i = (n == 0) ? 0 : (_step + 1);
            return "STEP " + i + " / " + n;
        }

        void PlacePanel()
        {
            var rt = ZothRuntime.I;
            Vector3 eye = (rt != null && rt.head != null) ? rt.head.position : Vector3.up * 1.6f;
            Vector3 fwd = (rt != null && rt.head != null) ? Vector3.ProjectOnPlane(rt.head.forward, Vector3.up) : Vector3.forward;
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            panel.position = eye + fwd * 1.58f + Vector3.up * -0.04f;
            FacePlayer(eye);
            float sc = Mathf.Lerp(1.0f, ZothUI.TextScaleMul, 0.45f);
            panel.localScale = Vector3.one * sc;
        }

        void FacePlayer(Vector3 hp)
        {
            // -Z faces the player cleanly (matches ZothUI HoloGlass + TextMeshPro!)
            Vector3 d = panel.position - hp;
            d.y = 0f;
            if (d.sqrMagnitude < 1e-6f) return;
            _faceYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            panel.rotation = Quaternion.Euler(0f, _faceYaw, 0f);
        }

        void Update()
        {
            if (!_open || panel == null) return;
            var rt = ZothRuntime.I;
            if (rt == null || rt.head == null) return;

            if (Time.unscaledTime - _devT > 1.5f)
            {
                _devT = Time.unscaledTime;
                _ld = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                _rd = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            }

            // Allow closing with Right B anytime
            bool bBtn = Btn(_rd, CommonUsages.secondaryButton);
            if (bBtn && !_prevB) { _prevB = bBtn; Close(); return; }
            _prevB = bBtn;

            int hit = -1;
            Vector3 laserOrig = Vector3.zero, laserEnd = Vector3.zero;
            Vector3 localCursor = Vector3.zero;
            bool have = false;

            Transform ptr = handR != null ? handR : (handL != null ? handL : rt.head);
            Plane plane = new Plane(-panel.forward, panel.position);
            float enter;
            if (ptr != null && plane.Raycast(new Ray(ptr.position, ptr.forward), out enter) && enter > 0.05f && enter < 6f)
            {
                Vector3 worldHit = ptr.position + ptr.forward * enter;
                Vector3 lp = panel.InverseTransformPoint(worldHit);
                if (Mathf.Abs(lp.x) <= PW * 0.56f && Mathf.Abs(lp.y) <= PH * 0.56f)
                {
                    have = true;
                    laserOrig = ptr.position;
                    laserEnd = worldHit;
                    localCursor = new Vector3(lp.x, lp.y, -0.022f);
                    Vector2 pt = new Vector2(lp.x, lp.y);
                    for (int i = 0; i < rowCount; i++)
                    {
                        if (rowBtns[i].localRect.Contains(pt)) { hit = i; break; }
                    }
                }
            }

            if (hit != _hover)
            {
                if (_hover >= 0 && _hover < rowCount) rowBtns[_hover].SetVisual(false, false);
                if (hit >= 0 && hit < rowCount) { rowBtns[hit].SetVisual(true, false); ZothHaptics.PulseRight(0.07f, 0.018f); }
                _hover = hit;
            }

            if (deckLaser != null)
            {
                deckLaser.enabled = have && ptr != rt.head;
                if (deckLaser.enabled) { deckLaser.SetPosition(0, laserOrig); deckLaser.SetPosition(1, laserEnd); }
            }
            if (cursorGo != null)
            {
                if (cursorGo.activeSelf != have) cursorGo.SetActive(have);
                if (have) cursorGo.transform.localPosition = localCursor;
            }

            bool held = Btn(_rd, CommonUsages.triggerButton) || Btn(_rd, CommonUsages.primaryButton)
                     || Btn(_ld, CommonUsages.triggerButton);
            bool edge = held && !_held;
            _held = held;

            if (edge && hit >= 0) DoAction(ract[hit], rarg[hit]);
        }

        static bool Btn(InputDevice d, InputFeatureUsage<bool> u)
        {
            bool b = false;
            if (d.isValid) d.TryGetFeatureValue(u, out b);
            return b;
        }
    }
}
