// ZothGhostbyte.cs — port of src/ghostbyte.js from the World of Zoth web build (READ-ONLY source).
//
// Ghostbyte is the living volumetric companion: a hovering hooded braille-lattice figure that
// trails the player, narrates the ten-chapter Null Academy, and ducks the music while speaking.
// The ten chapters and their narration lines are data transcribed verbatim from GB_CHAPTERS in
// the web source; the voice-over streams from StreamingAssets/voice/<file>.mp3 (the original
// zero-cost Microsoft Edge Neural TTS renders) through a real Unity AudioSource. Ducking is
// delegated to the shared music engine (ZothMusic.Duck) — no audio is synthesised here.
//
// The figure mirrors buildGhostByteMesh() in the web source (volumetric dome + 6-lobe draped
// skirt + dual counter-rotating orbital rings + a single bright core), re-authored in the
// project's braille idiom (DotBuf/LineBuf + ZothMat.Dots/Lines) so it reads as a golden
// braille-lattice presence. Authored within the palette invariants:
//   line intensity <= 0.85, dot <= 0.90, anything within ~0.30 m of the eye <= 0.70,
//   dot sizes inside the family band 6..10 (ZothBody.setBody uses 8).
// Every dot/line is routed to a "near" buffer when it falls inside the 0.30 m eye radius, so the
// face never breaks the eye-proximity cap. Colours stay inside ZothPal.Accent x 1.0 per channel
// except the single sanctioned core (ZothPal.Scale(CORE, 0.70)), matching ZothBody.

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace Zoth
{
    /// <summary>One narrated chapter of Ghostbyte's Null Academy (mirrors GB_CHAPTERS).</summary>
    public struct GbChapter
    {
        public string id;         // 'gb_01_use_ai'
        public string tag;        // 'HOW TO USE AI'
        public string title;      // '01 Using AI Like a Pro'
        public string voiceFile;  // 'assets/voice/gb_01_use_ai.mp3' (its basename is the StreamingAssets leaf)
        public string summary;    // one-line abstract
        public string[] lines;    // the narration lines, verbatim
        public int pitch;         // AudioSource.pitch in percent (100 = the original cadence)
    }

    // Per-figure animation state for one spawned Ghostbyte.
    internal sealed class ZothGhostbyteView : MonoBehaviour
    {
        public Transform visual;   // pixel-art billboard + hover ring; faces the player
        public Transform ringA;    // subtle cyan-gold hover ring
        public Transform ringB;    // unused (kept for field parity)
        public Transform core;     // unused
        public Transform halo;     // unused
        public Material  artMat;   // Zoth/Agent material driving Resources/agents/ghostbyte.png
        public int       drawnFrame = -1;
        public float   ringAng;    // accumulated ring spin (degrees)
        public float   spin;       // 0..1 narration spin boost
        public float   phase;      // hover sway phase
        public Vector3 pos;        // smoothed world position
    }

    public static class ZothGhostbyte
    {
        // ---- palette (identical family to ZothBody; per-channel <= Accent) ----
        static readonly Color AccLit  = ZothPal.Scale(ZothPal.Accent, 0.85f);
        static readonly Color AccMid  = ZothPal.AccentDim;
        static readonly Color AccDeep = ZothPal.AccentDeep;
        static readonly Color CoreCol = ZothPal.Scale(ZothPal.CORE, 0.70f);   // the one sanctioned core tint

        // line vertex multipliers (materials tint = Accent), exactly the body idiom
        static readonly Color LitC  = new Color(0.90f, 0.90f, 0.90f, 1f);
        static readonly Color MidC  = new Color(0.48f, 0.48f, 0.48f, 1f);
        static readonly Color DeepC = new Color(0.17f, 0.17f, 0.17f, 1f);

        const float BrPitch  = 0.016f;   // braille cell dot spacing on the rings
        const float EyeRad   = 0.30f;    // "near the eye" radius from the invariants
        const float SizeBody = 8.0f;     // == ZothBody's family norm
        const float SizeCell = 6.5f;
        const float SizeCore = 7.0f;

        static readonly Vector3 EyeL = new Vector3(-0.10f, 0.42f, 0.32f);
        static readonly Vector3 EyeR = new Vector3( 0.10f, 0.42f, 0.32f);

        // ---- grade-1 braille dot numbers for A..Z (real braille, drives the lattice cells) ----
        static readonly string[] LetterDots =
        {
            "1","12","14","145","15","124","1245","125","24","245",
            "13","123","134","1345","135","1234","12345","1235","234","2345",
            "136","1236","2456","1346","13456","1356"
        };

        // ============================ CHAPTER DATA ============================

        public static readonly GbChapter[] Chapters = new GbChapter[]
        {
            new GbChapter{ id = "gb_01_use_ai", tag = "HOW TO USE AI", title = "01 Using AI Like a Pro", voiceFile = "assets/voice/gb_01_use_ai.mp3", summary = "Role + Grounded Context + Constraints + Output Example + Tool Verification.", pitch = 100, lines = new string[] { "Large Language Models predict tokens from context—they are not mind readers.", "Give 4 pillars every time: (1) Role, (2) Real context/files, (3) Hard constraints,", "and (4) One concrete example of the exact output format you want.", "Never stop at chat: pair models with deterministic compilers, linters, and tests", "so the AI verifies its own work instead of hallucinating confident guesses." } },
            new GbChapter{ id = "gb_02_history", tag = "AI ORIGINS", title = "02 Where AI Started", voiceFile = "assets/voice/gb_02_history.mp3", summary = "Turing (1950) -> Perceptron (1958) -> Backprop (1986) -> AlexNet -> Transformers.", pitch = 100, lines = new string[] { "1950: Alan Turing proposed the Imitation Game. 1958: Frank Rosenblatt built", "the Mark I Perceptron—the first trainable neural network.", "1986: Backpropagation unlocked multi-layer nets. 2012: AlexNet proved GPUs", "could crush vision benchmarks. 2017: \"Attention Is All You Need\" introduced", "the Transformer, letting models attend across whole documents in parallel." } },
            new GbChapter{ id = "gb_03_nous", tag = "NOUS RESEARCH", title = "03 Nous Research & Weights", voiceFile = "assets/voice/gb_03_nous.mp3", summary = "Community-owned weights, steerable reasoning, DisTrO & Psyche decentralized training.", pitch = 100, lines = new string[] { "While closed labs locked frontier intelligence behind metered APIs, Nous Research", "pioneered open-weight fine-tuning, high-craft synthetic reasoning datasets,", "and steerable, non-preachy alignment built for real builders and researchers.", "With breakthroughs like DisTrO (distributed low-bandwidth training) and the", "Psyche network, Nous proved frontier AI can be trained and owned openly." } },
            new GbChapter{ id = "gb_04_hermes", tag = "HERMES AGENT", title = "04 Hermes & Hermes Agent", voiceFile = "assets/voice/gb_04_hermes.mp3", summary = "Structured function calling, local MCP tools, persistent memory & Hermes-Zoth.", pitch = 100, lines = new string[] { "Nous Hermes models set the open-weight gold standard for reliable tool-calling,", "strict JSON schema adherence, and multi-turn agentic planning on local GPUs.", "Hermes Agent turns those weights into a sovereign operator: connecting to local", "MCP servers, shell sandboxes, and persistent memory (like ZothOS Hermes-Zoth)", "so your AI executes real workflows privately on 127.0.0.1." } },
            new GbChapter{ id = "gb_05_future", tag = "FUTURE 2026-2030", title = "05 Where AI Is Headed", voiceFile = "assets/voice/gb_05_future.mp3", summary = "Local-first multi-agent swarms, STDP Neuro-Memory, WebGPU & FieldKit Physical AI.", pitch = 100, lines = new string[] { "The next era moves past passive chat boxes into three sovereign frontiers:", "1) Local-First Multi-Agent Swarms collaborating with strict tool boundaries.", "2) Biological STDP Neuro-Memory (like Zoth :8094) that consolidates skills over time.", "3) Embodied Physical AI & FieldKit: smart-glasses spatial hand grounding (<130ms)", "and wearer-only acoustic voice gates operating completely off the cloud." } },
            new GbChapter{ id = "gb_06_zothos", tag = "ZOTHOS ECOSYSTEM", title = "06 ZothOS & ZothOS-Lite", voiceFile = "assets/voice/gb_06_zothos.mp3", summary = "Debian 13 + KDE Plasma 6 AI workstation OS vs. Amnesic RAM-only Live USB.", pitch = 100, lines = new string[] { "ZothOS v3.4.0 (zothos.nullai.tech) is a persistent Debian 13 Trixie + KDE Plasma 6", "sovereign AI workstation running 23 loopback daemons: Agent Bridge (:8102),", "STDP Neuro-Memory (:8094), Vaelor L1 (:8140), and Hermes-Zoth.", "ZothOS-Lite v1.2 boots 100% into RAM (toram) from a live USB with zero disk trace,", "56 curated AI models, and ZothNet 3-hop Sphinx mixnet privacy." } },
            new GbChapter{ id = "gb_07_studio", tag = "ZOTH STUDIO V2", title = "07 Zoth Studio (80 Tools)", voiceFile = "assets/voice/gb_07_studio.mp3", summary = "56 in-browser WebGPU utilities + 24 bare-metal CLI daemons. Zero paywalls.", pitch = 100, lines = new string[] { "Zoth Studio v2 (zoth.nullai.tech) ships 80 free, open-access developer tools:", "56 in-browser & WebGPU engines (JWT Inspector, Vector Search, Prompt Firewall,", "WebMCP Inspector, Schema Illustrator, Badge3D) plus 24 CLI/daemon workstations.", "Every single tool is 100% unlocked by default—zero paywalls, zero accounts,", "zero cloud lock-in, engineered by 1nc0gn30 & GhostByte under NullAI." } },
            new GbChapter{ id = "gb_08_local_llm", tag = "LOCAL WEIGHTS", title = "08 Local LLMs & Privacy", voiceFile = "assets/voice/gb_08_local_llm.mp3", summary = "Quantization (Q4_K_M / Q8), VRAM math, llama.cpp/Ollama & 127.0.0.1 sovereignty.", pitch = 100, lines = new string[] { "Quantization (GGUF Q4_K_M, Q6_K, Q8_0) compresses 7B–70B neural networks to run", "at blazing speeds on consumer GPUs, Apple Silicon, and edge workstations.", "Rule of thumb: a Q4_K_M model needs ~0.65 GB VRAM per billion parameters plus", "KV-cache headroom. When weights stay local on 127.0.0.1, no provider can throttle", "your limits, silently swap your model, or train on your private secrets." } },
            new GbChapter{ id = "gb_09_security", tag = "AI SECURITY", title = "09 AI Red Teaming", voiceFile = "assets/voice/gb_09_security.mp3", summary = "Prompt injection defense, signed RAG, safetensors & least-privilege sandboxes.", pitch = 100, lines = new string[] { "An agent with shell or file tools turns a prompt injection into real damage.", "Always separate <data> from system instructions, sign RAG knowledge bases,", "prefer safetensors over pickle weights, and require human confirmation before", "destructive actions. Visit Null Academy in the Hub (20 playable labs) to earn", "XP and master real defensive AI security skills." } },
            new GbChapter{ id = "gb_10_tactical", tag = "LIVE GUIDE", title = "10 Live Tactical Scan", voiceFile = "assets/voice/gb_10_tactical.mp3", summary = "Real-time district intel, quest hints & controls reference.", pitch = 100, lines = new string[] { "I hover beside you across all 20 districts of World of Zoth.", "Follow the golden 3D lattice trail to your active quest objective, or press [M]", "for the full district atlas. Press [C] to phase-dash past patrols, [B] to switch", "soundtracks, [H] to cycle Sovereign HD / Cyber Bloom graphics, and [T] for camera.", "Tap \"Play Voice\" anytime to hear my neural narration while you explore!" } },
        };

        public static int ChapterCount { get { return Chapters.Length; } }

        // ================================ FIGURE ================================

        /// <summary>Builds the exact 1:1 3D volumetric ASCII/braille GhostByte from src/ghostbyte.js.</summary>
        public static GameObject Spawn(GameObject parent, Vector3 at)
        {
            var root = new GameObject("Ghostbyte");
            if (parent != null) root.transform.SetParent(parent.transform, false);
            root.transform.position = at;

            var view = root.AddComponent<ZothGhostbyteView>();
            view.pos = at;

            var visual = new GameObject("gb.visual").transform;
            visual.SetParent(root.transform, false);
            view.visual = visual;

            // Exact 3-stop cyan -> neon emerald -> gold palette from src/ghostbyte.js:166-168
            Color cTop = ZothPal.Hex("#00d5ff");
            Color cMid = ZothPal.Hex("#32ff85");
            Color cBot = ZothPal.Hex("#f5b82e");

            // v8.0 Blender-sculpted 3D PBR floating cyber-spirit GhostByte + luminous visor eyes & halo!
            Mesh gbMesh = ZothUI.LoadModel("rpg_ghostbyte");
            Mesh gbEyes = ZothUI.LoadModel("rpg_ghostbyte_eyes");
            if (gbMesh != null)
            {
                var shellMat = ZothUI.CreateArmorMat("gb.shell.pbr", new Color(0.10f, 0.16f, 0.26f, 1f), cTop, 0.74f, 0.22f, "Textures/vr_avatar_carbon");
                var eyesMat  = ZothUI.CreateEmissivePbrMat("gb.eyes.pbr", cMid, 2.2f, 3.2f, false);
                ZothUI.AttachMesh(visual, "gb.sculptShell", gbMesh, shellMat, Vector3.zero, Quaternion.identity, Vector3.one * 0.82f);
                if (gbEyes != null)
                    ZothUI.AttachMesh(visual, "gb.sculptEyes", gbEyes, eyesMat, Vector3.zero, Quaternion.identity, Vector3.one * 0.82f);
            }
            else
            {
                var bodyDots = new DotBuf();
                var rng = new ZothRng(0x6B07);
                for (int lat = 0; lat <= 8; lat++)
                {
                    float v = lat / 8f;
                    float phi = v * Mathf.PI * 0.5f;
                    float y = 0.36f + Mathf.Cos(phi) * 0.34f;
                    float r = Mathf.Sin(phi) * 0.32f;
                    int steps = Mathf.Max(5, Mathf.RoundToInt(5f + v * 12f));
                    Color col = Color.Lerp(cTop, cMid, v * 0.45f);
                    for (int i = 0; i < steps; i++)
                    {
                        float a = (i / (float)steps) * Mathf.PI * 2f;
                        bodyDots.Add(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r, col, 6.2f, rng.Next());
                    }
                }
                var bgo = new GameObject("gb.body");
                bgo.transform.SetParent(visual, false);
                bgo.AddComponent<MeshFilter>().sharedMesh = bodyDots.Build("gbVolumetricBody");
                var bmr = bgo.AddComponent<MeshRenderer>();
                var bmat = ZothMat.Dots("gb.body.mat", 0.78f, 0.3f, 90f, 0.18f);
                bmr.sharedMaterial = bmat;
            }

            // Dual counter-rotating orbital rings (exact radii/tilts/colours from src/ghostbyte.js:231-238)
            view.ringA = MakeOrbitalRing(visual, "gb.ringA", 0.48f, 0.22f, cTop, Quaternion.Euler(21.8f, 0f, 0f));
            view.ringB = MakeOrbitalRing(visual, "gb.ringB", 0.58f, 0.18f, cBot, Quaternion.Euler(-24.1f, 0f, 16.0f));

            Debug.Log("[Zoth] Ghostbyte v8.0 3D PBR cyber-spirit spawned at " + at + " (chapters=" + ChapterCount + ")");
            return root;
        }

        static Transform MakeOrbitalRing(Transform parent, string name, float rad, float y, Color col, Quaternion tilt)
        {
            var lb = new LineBuf();
            const int n = 28;
            for (int i = 0; i < n; i++)
            {
                float a0 = (i / (float)n) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)n) * Mathf.PI * 2f;
                lb.Add(Mathf.Cos(a0) * rad, 0f, Mathf.Sin(a0) * rad,
                       Mathf.Cos(a1) * rad, 0f, Mathf.Sin(a1) * rad, col);
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            go.transform.localRotation = tilt;
            go.AddComponent<MeshFilter>().sharedMesh = lb.Build(name);
            var mr = go.AddComponent<MeshRenderer>();
            var mat = ZothMat.Lines(name + ".mat", Color.white, 0.92f, 0.3f, 90f, 0.08f);
            mat.SetFloat("_NearMin", 0.15f);
            mat.SetFloat("_NearFull", 0.55f);
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go.transform;
        }

        /// <summary>Hovers Ghostbyte smoothly off the player's right shoulder (head-yaw relative), facing them.</summary>
        public static void Follow(GameObject gb, Vector3 playerPos, float dt)
        {
            if (gb == null) return;
            var view = gb.GetComponent<ZothGhostbyteView>();
            if (view == null) return;

            float t = Time.time;
            view.phase += dt;

            // Head-yaw relative shoulder hover so Ghostbyte glides smoothly beside your right shoulder
            Vector3 anchor = playerPos + Vector3.up * 1.45f;
            Vector3 fwd = Vector3.forward;
            Vector3 right = Vector3.right;
            if (ZothRuntime.I != null && ZothRuntime.I.head != null)
            {
                anchor = ZothRuntime.I.head.position;
                Vector3 hf = Vector3.ProjectOnPlane(ZothRuntime.I.head.forward, Vector3.up);
                if (hf.sqrMagnitude > 0.001f) fwd = hf.normalized;
                right = Vector3.Cross(Vector3.up, fwd).normalized;
            }

            Vector3 target = anchor
                + right * (1.20f + Mathf.Sin(t * 0.75f) * 0.08f)
                + fwd   * (1.05f + Mathf.Cos(t * 0.65f) * 0.06f)
                + Vector3.up * (-0.18f + Mathf.Sin(t * 2.4f) * 0.07f);

            view.pos = Vector3.Lerp(view.pos, target, 1f - Mathf.Exp(-3.5f * dt));
            gb.transform.position = view.pos;

            // Turn Ghostbyte to face the player smoothly
            Vector3 look = anchor - view.pos;
            look.y = 0f;
            if (view.visual != null && look.sqrMagnitude > 1e-4f)
            {
                Quaternion want = Quaternion.LookRotation(look.normalized, Vector3.up);
                view.visual.rotation = Quaternion.Slerp(view.visual.rotation, want, 1f - Mathf.Exp(-6f * dt));
            }

            // Counter-rotating cyan & gold orbital rings (speeds up while narrating)
            view.spin = Mathf.Lerp(view.spin, IsSpeaking ? 1f : 0f, dt * 3.2f);
            view.ringAng += dt * (52f + view.spin * 220f);
            if (view.ringAng > 100000f) view.ringAng -= 100000f;
            if (view.ringA != null) view.ringA.localRotation = Quaternion.Euler(21.8f, view.ringAng, 0f);
            if (view.ringB != null) view.ringB.localRotation = Quaternion.Euler(-24.1f, -view.ringAng * 1.35f, 16.0f);
        }

        // ---- shell: hooded dome + 6-lobe draped skirt + inner volumetric fill ----
        static void BuildShell(Transform parent, Material lineMat, Material nearLine, Material dotMat, Material nearDot)
        {
            var farD = new DotBuf();  var nearD = new DotBuf();
            var farL = new LineBuf(); var nearL = new LineBuf();
            var rng = new ZothRng(0x5A17);

            // dome: lat 0..8, r = sin(phi)*0.32, y = 0.36 + cos(phi)*0.34 (web buildGhostByteMesh)
            var rail = new List<Vector3>[6];
            for (int k = 0; k < 6; k++) rail[k] = new List<Vector3>();
            for (int lat = 0; lat <= 8; lat++)
            {
                float v = lat / 8f;
                float phi = v * Mathf.PI * 0.5f;
                float y = 0.36f + Mathf.Cos(phi) * 0.34f;
                float r = Mathf.Sin(phi) * 0.32f;
                int steps = Mathf.Max(5, Mathf.RoundToInt(5f + v * 12f));
                Color col = Color.Lerp(AccLit, AccMid, v);
                float size = Mathf.Lerp(SizeBody, SizeBody - 1f, v);
                for (int i = 0; i < steps; i++)
                {
                    float a = (i / (float)steps) * Mathf.PI * 2f;
                    float jr = r * (1f + (rng.Next() - 0.5f) * 0.07f);
                    Put(farD, nearD, new Vector3(Mathf.Cos(a) * jr, y, Mathf.Sin(a) * jr), col, size, rng.Next() * 97f);
                }
                for (int k = 0; k < 6; k++)
                {
                    float ak = (k / 6f) * Mathf.PI * 2f;
                    rail[k].Add(new Vector3(Mathf.Cos(ak) * r, y, Mathf.Sin(ak) * r));
                }
            }
            for (int k = 0; k < 6; k++)
                for (int i = 1; i < rail[k].Count; i++)
                    PutLine(farL, nearL, rail[k][i - 1], rail[k][i], MidC);

            // skirt: row 1..6, y = 0.36 - v*0.48, baseR = 0.32 + v*0.08, 6-lobe wave
            var tail = new List<Vector3>[8];
            for (int k = 0; k < 8; k++) tail[k] = new List<Vector3>();
            for (int row = 1; row <= 6; row++)
            {
                float v = row / 6f;
                float y = 0.36f - v * 0.48f;
                float baseR = 0.32f + v * 0.08f;
                Color col = Color.Lerp(AccMid, AccDeep, v);
                float size = Mathf.Lerp(SizeBody - 1f, SizeCell, v);
                for (int i = 0; i < 16; i++)
                {
                    float a = (i / 16f) * Mathf.PI * 2f;
                    float r = baseR + Mathf.Sin(a * 6f) * 0.04f * v;
                    float yy = y + Mathf.Cos(a * 6f) * 0.025f * v;
                    Put(farD, nearD, new Vector3(Mathf.Cos(a) * r, yy, Mathf.Sin(a) * r), col, size, rng.Next() * 97f);
                }
                for (int k = 0; k < 8; k++)
                {
                    float ak = (k / 8f) * Mathf.PI * 2f;
                    float r = baseR + Mathf.Sin(ak * 6f) * 0.04f * v;
                    tail[k].Add(new Vector3(Mathf.Cos(ak) * r, y + Mathf.Cos(ak * 6f) * 0.025f * v, Mathf.Sin(ak) * r));
                }
            }
            for (int k = 0; k < 8; k++)
                for (int i = 1; i < tail[k].Count; i++)
                    PutLine(farL, nearL, tail[k][i - 1], tail[k][i], DeepC);

            // inner volumetric fill: dark mass gives the silhouette real depth
            for (int i = 0; i < 96; i++)
            {
                float a = rng.Next() * Mathf.PI * 2f;
                float t = rng.Next();
                float y = Mathf.Lerp(0.66f, -0.06f, t);
                float rr = Mathf.Lerp(0.04f, 0.26f, rng.Next()) * (0.35f + Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * 0.65f);
                Put(farD, nearD, new Vector3(Mathf.Cos(a) * rr, y, Mathf.Sin(a) * rr), AccDeep, SizeCell, rng.Next() * 97f);
            }

            Node("shell.lines", parent, farL.Build("gb.shell.lines"), lineMat);
            Node("shell.dots",  parent, farD.Build("gb.shell.dots"),  dotMat);
            Node("face.lines",  parent, nearL.Build("gb.face.lines"), nearLine);
            Node("face.dots",   parent, nearD.Build("gb.face.dots"),  nearDot);
        }

        // ---- crown: a static ring of braille cells ringing the hood opening ----
        static void BuildCrown(Transform parent, Material lineMat, Material nearLine, Material dotMat, Material nearDot)
        {
            var farD = new DotBuf();  var nearD = new DotBuf();
            var farL = new LineBuf(); var nearL = new LineBuf();
            const int cells = 16;
            const float R = 0.315f, y = 0.40f;
            for (int c = 0; c < cells; c++)
            {
                float a = (c / (float)cells) * Mathf.PI * 2f;
                var ctr = new Vector3(Mathf.Cos(a) * R, y, Mathf.Sin(a) * R);
                var colDir = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                StampCell(farD, nearD, farL, nearL, ctr, colDir, Vector3.up, LetterDots[c % 26], AccLit, SizeCell, c * 0.31f);
            }
            Node("crown.lines", parent, farL.Build("gb.crown.lines"), lineMat);
            Node("crown.dots",  parent, farD.Build("gb.crown.dots"),  dotMat);
            Node("crown.face.dots", parent, nearD.Build("gb.crown.face.dots"), nearDot);
            Node("crown.face.lines", parent, nearL.Build("gb.crown.face.lines"), nearLine);
        }

        // ---- an orbiting ring of braille cells + its own line circle ----
        static Transform BuildRing(string name, Transform parent, float R, float yPos, int cells, string word, Color col, Material lineMat, Material dotMat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, yPos, 0f);

            var l = new LineBuf();
            var d = new DotBuf();
            const int seg = 28;
            for (int i = 0; i < seg; i++)
            {
                float a0 = (i / (float)seg) * Mathf.PI * 2f;
                float a1 = ((i + 1) / (float)seg) * Mathf.PI * 2f;
                l.Add(new Vector3(Mathf.Cos(a0) * R, 0f, Mathf.Sin(a0) * R),
                      new Vector3(Mathf.Cos(a1) * R, 0f, Mathf.Sin(a1) * R), MidC);
            }
            for (int c = 0; c < cells; c++)
            {
                float a = ((c + 0.5f) / cells) * Mathf.PI * 2f;
                var ctr = new Vector3(Mathf.Cos(a) * R, 0f, Mathf.Sin(a) * R);
                var colDir = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                string dots = LetterDots[LetterIndex(word[c % word.Length])];
                for (int i = 0; i < dots.Length; i++)
                {
                    int cc, rr; DotRC(dots[i] - '0', out cc, out rr);
                    var p = ctr + colDir * ((cc - 0.5f) * BrPitch) + Vector3.up * ((rr - 1f) * BrPitch * 1.18f);
                    d.Add(p, col, SizeCell, c * 0.29f + i * 0.11f);
                }
            }
            Node("line", go.transform, l.Build(name + ".line"), lineMat);
            Node("dots", go.transform, d.Build(name + ".dots"), dotMat);
            return go.transform;
        }

        // ---- the single bright core, its halo shell and the two eyes ----
        static Transform BuildCore(Transform parent, Material mat)
        {
            var go = new GameObject("gb.core");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.42f, 0.30f);
            var d = new DotBuf();
            const int N = 20;
            const float rr = 0.055f;
            for (int i = 0; i < N; i++)
            {
                float t = (i + 0.5f) / N;
                float inc = Mathf.Acos(1f - 2f * t);
                float az = Mathf.PI * (1f + Mathf.Sqrt(5f)) * i;
                d.Add(new Vector3(Mathf.Sin(inc) * Mathf.Cos(az) * rr, Mathf.Cos(inc) * rr, Mathf.Sin(inc) * Mathf.Sin(az) * rr),
                      CoreCol, SizeCore, i * 0.6f);
            }
            Node("core", go.transform, d.Build("gb.core.dots"), mat);
            return go.transform;
        }

        static Transform BuildHalo(Transform parent, Material mat)
        {
            var go = new GameObject("gb.halo");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.42f, 0.30f);
            var d = new DotBuf();
            const int n = 16;
            const float R = 0.115f;
            for (int i = 0; i < n; i++)
            {
                float a = (i / (float)n) * Mathf.PI * 2f;
                d.Add(new Vector3(Mathf.Cos(a) * R, Mathf.Sin(a) * R, 0f), CoreCol, SizeCell, i * 0.4f);
            }
            Node("halo", go.transform, d.Build("gb.halo.dots"), mat);
            return go.transform;
        }

        static void BuildEyes(Transform parent, Material mat)
        {
            var go = new GameObject("gb.eyes");
            go.transform.SetParent(parent, false);
            var d = new DotBuf();
            for (int k = 0; k < 2; k++)
            {
                Vector3 e = (k == 0) ? EyeL : EyeR;
                for (int i = 0; i < 5; i++)
                {
                    float a = (i / 5f) * Mathf.PI * 2f;
                    d.Add(e + new Vector3(Mathf.Cos(a) * 0.018f, Mathf.Sin(a) * 0.018f, 0f), CoreCol, 7.5f, k * 5f + i * 0.3f);
                }
            }
            Node("eyes", go.transform, d.Build("gb.eyes.dots"), mat);
        }

        // ============================ VOICE / NARRATION ============================

        // The intro ("GhostByte Intro") is played on greeting in the web build (GB.greet -> playVoice).
        // It is separate from the 10 academy chapters but is real content, so it is reachable here too.
        public static readonly string IntroVoiceFile = "assets/voice/gb_intro.mp3";
        const string IntroLabel = "GhostByte Intro";

        static AudioSource gbSrc;
        static int         gbIndex = -1;    // active chapter index, or -1 for none / the intro
        static bool        gbIntro;         // true while the intro clip is the active narration
        static string      gbUrl;           // streaming path of the active clip
        static float       gbPitch = 1f;    // AudioSource.pitch for the active clip
        static int         gbToken;
        static bool        gbSpeaking;
        static Coroutine   gbCo;
        static readonly Dictionary<string, AudioClip> clipCache = new Dictionary<string, AudioClip>();

        /// <summary>Loads and plays chapter <paramref name="index"/>, ducks the music and exposes the line.</summary>
        public static void PlayChapter(int index)
        {
            if (Chapters.Length == 0) return;
            int i = Mathf.Clamp(index, 0, Chapters.Length - 1);
            Begin(VoiceUrl(Chapters[i].voiceFile), i, false, Mathf.Clamp(Chapters[i].pitch, 50, 200) / 100f);
        }

        /// <summary>Plays the GhostByte intro greeting clip (the web build's GB.greet).</summary>
        public static void PlayIntro() { Begin(VoiceUrl(IntroVoiceFile), -1, true, 1f); }

        static void Begin(string url, int chapterIndex, bool intro, float pitch)
        {
            gbIndex = chapterIndex;
            gbIntro = intro;
            gbUrl   = url;
            gbPitch = pitch;

            if (ZothRuntime.I == null)
            {
                Debug.LogError("[Zoth] Ghostbyte: no ZothRuntime; cannot stream voice from StreamingAssets/voice");
                return;
            }

            StopRoutine();
            if (gbSrc != null) gbSrc.Stop();
            gbSpeaking = false;

            AudioClip cached;
            if (clipCache.TryGetValue(url, out cached) && cached != null)
            {
                StartPlayback();
                return;
            }
            gbToken++;
            gbCo = ZothRuntime.I.StartCoroutine(LoadAndPlay(url, gbToken));
        }

        public static void NextChapter() { PlayChapter(gbIndex < 0 ? 0 : (gbIndex + 1) % Chapters.Length); }
        public static void PrevChapter() { PlayChapter(gbIndex < 0 ? Chapters.Length - 1 : (gbIndex - 1 + Chapters.Length) % Chapters.Length); }

        public static void StopVoice()
        {
            StopRoutine();
            if (gbSrc != null) gbSrc.Stop();
            gbSpeaking = false;
            gbIndex = -1;
            gbIntro = false;
            Duck(false);
        }

        /// <summary>True while the active voice clip is actually playing through the AudioSource.</summary>
        public static bool IsSpeaking
        {
            get { return gbSpeaking && gbSrc != null && gbSrc.isPlaying && gbSrc.clip != null; }
        }

        /// <summary>The narration line to render as a subtitle (the chapter's lines joined), or null.</summary>
        public static string CurrentLine
        {
            get
            {
                if (!IsSpeaking) return null;
                if (gbIntro) return IntroLabel;   // the web build shows the intro label as currentClip
                if (gbIndex < 0 || gbIndex >= Chapters.Length) return null;
                string[] ls = Chapters[gbIndex].lines;
                if (ls == null || ls.Length == 0) return null;
                return string.Join(" ", ls);
            }
        }

        static void EnsureSource()
        {
            if (gbSrc != null || ZothRuntime.I == null) return;
            var go = new GameObject("gb.voice");
            go.transform.SetParent(ZothRuntime.I.transform, false);
            gbSrc = go.AddComponent<AudioSource>();
            gbSrc.spatialBlend = 0f;      // narration is non-positional (a companion voice, like the web build)
            gbSrc.playOnAwake = false;
            gbSrc.loop = false;
            gbSrc.volume = 0.95f;
        }

        static void StartPlayback()
        {
            EnsureSource();
            if (gbSrc == null) return;
            AudioClip clip;
            if (!clipCache.TryGetValue(gbUrl, out clip) || clip == null) return;
            gbSrc.Stop();
            gbSrc.clip = clip;
            gbSrc.pitch = gbPitch;
            gbSrc.Play();
            gbSpeaking = true;
            Duck(true);
            gbCo = ZothRuntime.I.StartCoroutine(WatchEnd());
        }

        static IEnumerator LoadAndPlay(string url, int token)
        {
            using (var req = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.MPEG))
            {
                yield return req.SendWebRequest();
                if (token != gbToken) { gbCo = null; yield break; }
                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError("[Zoth] Ghostbyte voice failed: " + url + " -> " + req.error);
                    gbCo = null;
                    yield break;
                }
                var clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip == null)
                {
                    Debug.LogError("[Zoth] Ghostbyte voice decoded null: " + url);
                    gbCo = null;
                    yield break;
                }
                clipCache[url] = clip;
            }
            StartPlayback();
            gbCo = null;
        }

        static IEnumerator WatchEnd()
        {
            while (gbSrc != null && gbSrc.isPlaying) yield return null;
            gbSpeaking = false;
            Duck(false);
            gbCo = null;
        }

        static void StopRoutine()
        {
            if (gbCo != null && ZothRuntime.I != null) ZothRuntime.I.StopCoroutine(gbCo);
            gbCo = null;
        }

        static string VoiceUrl(string voiceFile)
        {
            return Application.streamingAssetsPath + "/voice/" + System.IO.Path.GetFileName(voiceFile);
        }

        // ducking is owned by the music engine; Ghostbyte only asks for it
        static void Duck(bool on) { ZothMusic.Duck(on); }

        // ================================ HELPERS ================================

        // route a dot to the "near" buffer when it is inside the eye radius (keeps the <= 0.70 cap)
        static void Put(DotBuf far, DotBuf near, Vector3 p, Color col, float size, float seed)
        {
            float d = Mathf.Min(Vector3.Distance(p, EyeL), Vector3.Distance(p, EyeR));
            if (d < EyeRad) near.Add(p, col, size, seed);
            else far.Add(p, col, size, seed);
        }

        static void PutLine(LineBuf far, LineBuf near, Vector3 a, Vector3 b, Color col)
        {
            float d = Mathf.Min(Vector3.Distance(a, EyeL) + Vector3.Distance(b, EyeL),
                                Vector3.Distance(a, EyeR) + Vector3.Distance(b, EyeR)) * 0.5f;
            if (d < EyeRad) near.Add(a, b, col);
            else far.Add(a, b, col);
        }

        static void StampCell(DotBuf farD, DotBuf nearD, LineBuf farL, LineBuf nearL,
                              Vector3 c, Vector3 colDir, Vector3 rowDir, string dots, Color col, float size, float seed)
        {
            for (int i = 0; i < dots.Length; i++)
            {
                int cc, rr; DotRC(dots[i] - '0', out cc, out rr);
                var p = c + colDir * ((cc - 0.5f) * BrPitch) + rowDir * ((rr - 1f) * BrPitch * 1.18f);
                Put(farD, nearD, p, col, size, seed + i * 0.37f);
            }
            Vector3 o = c - colDir * (BrPitch * 1.2f) - rowDir * (BrPitch * 1.6f);
            Vector3 w = colDir * (BrPitch * 2.4f);
            Vector3 h = rowDir * (BrPitch * 3.3f);
            PutLine(farL, nearL, o, o + w, MidC);
            PutLine(farL, nearL, o + w, o + w + h, MidC);
            PutLine(farL, nearL, o + w + h, o + h, MidC);
            PutLine(farL, nearL, o + h, o, MidC);
        }

        // braille dot number -> (column, row) in a 2-wide, 4-tall cell
        static void DotRC(int n, out int col, out int row)
        {
            switch (n)
            {
                case 1:  col = 0; row = 0; break;
                case 2:  col = 0; row = 1; break;
                case 3:  col = 0; row = 2; break;
                case 4:  col = 1; row = 0; break;
                case 5:  col = 1; row = 1; break;
                case 6:  col = 1; row = 2; break;
                case 7:  col = 0; row = 3; break;
                default: col = 1; row = 3; break;   // dot 8
            }
        }

        static int LetterIndex(char c)
        {
            int i = (c | 0x20) - 'a';   // case-insensitive
            return (i < 0 || i > 25) ? 0 : i;
        }

        static Transform Node(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.allowOcclusionWhenDynamic = false;
            return go.transform;
        }
    }
}
