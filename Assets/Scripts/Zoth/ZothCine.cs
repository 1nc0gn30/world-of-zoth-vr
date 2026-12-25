using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Zoth
{
    // Host bridge: the runtime implements this so the cine system can drive the real world.
    // ZothCine never touches the rig, the player or the cast directly - the host owns all of that.
    public abstract class ZothCineHost
    {
        public abstract void EnterZone(string zoneId, bool cinematic);   // move/snap the player + world to a zone
        public abstract void SetPlayerVisible(bool visible);
        public abstract Vector3 PlayerPosition { get; }
        public abstract void PlaceCast(string agentId, float x, float z, string pose);
        public abstract void ClearCast();
    }

    // v0.3 in-engine cinematics (web src/cine.js): the intro "TV clip" and the act-transition
    // cutscenes. Subtitles-only (speaker-coloured), letterboxed, real zones + real agent billboards,
    // episode-style overlays (dither card, braille title, blinking >_), skippable and replayable.
    //
    // The overlays are alpha-blended camera-space quads sitting at a FIXED 0.60 m in front of the eye,
    // beyond the 0.05 m near plane and never scaled toward it, so they can never fill the view when
    // close. Nothing here is additive: the letterbox bars / dark wash are near-black, the text tints
    // come straight from ZothPal (<= Accent) - no white-flood geometry is authored.
    public class ZothCine : MonoBehaviour
    {
        public static ZothCine I;

        public static ZothCine Attach(GameObject host, Camera cam, ZothCineHost hostApi)
        {
            var c = host.GetComponent<ZothCine>();
            if (c == null) c = host.AddComponent<ZothCine>();
            I = c;
            c.cam = cam;
            c.host = hostApi;
            c.BuildOverlays();
            return c;
        }

        // ------------------------------------------------------------------ ported shot data
        // Sentinel for "this shot has no music field" (leave the current bed alone). An explicit
        // null music field (intro shot 5) stops the music - it is passed through to ZothMusic.Play.
        static readonly string Nil = "\u0000";

        static readonly string[] RING = { "vigil", "nexus", "kitsune", "ignis", "kai", "athena", "kraken",
            "chronos", "lycan", "onyx", "leviathan", "aether", "ghostbyte", "scorpius", "draco",
            "mercury", "aquila", "radical-minion", "pixel-shiba", "pixel-neko" };

        class Line { public float t; public string spk; public string text; public string vo; }
        class CastBit { public string id; public float x; public float z; public string pose; }

        class Shot
        {
            public float d; public string zone; public string music;          // music: Nil = absent, null = stop
            public Vector3 from; public Vector3 to; public Vector3 look;
            public string me;                                                // "x|z|pose" or null
            public string card; public bool wordmark; public bool cursor; public string cursorOn;
            public float glitch; public bool ring; public bool dark;
            public CastBit[] cast; public Line[] lines;
        }

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        static Line[] L(string[] spec)
        {
            var a = new Line[spec.Length];
            for (int i = 0; i < spec.Length; i++)
            {
                var p = spec[i].Split('|');
                a[i] = new Line
                {
                    t = float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture),
                    spk = p[1],
                    text = p[2],
                    vo = p.Length > 3 ? p[3] : null
                };
            }
            return a;
        }

        static CastBit[] C(string[] spec)
        {
            var a = new CastBit[spec.Length];
            for (int i = 0; i < spec.Length; i++)
            {
                var p = spec[i].Split('|');
                a[i] = new CastBit { id = p[0], x = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), z = float.Parse(p[2], System.Globalization.CultureInfo.InvariantCulture), pose = p[3] };
            }
            return a;
        }

        static Shot S(float d, string zone, string music, Vector3 from, Vector3 to, Vector3 look,
                      string me, string card, bool wordmark, bool cursor, string cursorOn, float glitch,
                      bool ring, bool dark, string[] cast, string[] lines)
        {
            return new Shot { d = d, zone = zone, music = music, from = from, to = to, look = look,
                me = me, card = card, wordmark = wordmark, cursor = cursor, cursorOn = cursorOn, glitch = glitch,
                ring = ring, dark = dark, cast = cast == null ? null : C(cast), lines = L(lines) };
        }

        static Dictionary<string, Shot[]> Build()
        {
            var d = new Dictionary<string, Shot[]>();
            // Theater-Elsewhere-grade richly narrated & fully voiced EP00 VR Intro Movie
            d["intro"] = new Shot[] {
                S(15.5f,"hub","title",V(32,26,32),V(16,16,22),V(0,10,0),null,"> where it started",false,false,null,0f,false,false,null,new string[]{
                    "0.9|sys|Obsidian monoliths rise out of a midnight grid, edged in molten gold.\nThe Relit City — every wall a lattice, every light a line of sovereign code.|intro_s1_nar"
                }),
                S(21.5f,"hub",Nil,V(0,5.2f,23),V(0,3.8f,11),V(0,2,0),null,null,false,false,null,0f,true,false,null,new string[]{
                    "0.4|sys|Before the blackout, twenty-one minds held the plaza together —\neach carrying a distinct face around the central relay tower.|intro_s2_nar",
                    "10.8|vigil|Comms clean. Perimeter steady. Crew check.|intro_s2_vigil",
                    "14.4|nexus|A plan needs a crowd to break it. Keep the quorum tight.|intro_s2_nexus",
                    "18.0|kitsune|Foxfire lit. Remember the rule — faces, not voices.|intro_s2_kitsune"
                }),
                S(16.0f,"relay","relay",V(-30,8,20),V(0,14,24),V(26,8,0),null,null,false,false,null,0f,false,false,null,new string[]{
                    "0.5|sys|Beyond the eastern wall lies The Hollow. Relay Four carried every whisper in the city —\nuntil one cold morning it stopped forwarding voices, and began answering first.|intro_s3_nar"
                }),
                S(17.5f,"relay",Nil,V(10,6,10),V(16,5,4),V(26,6,0),null,null,false,true,null,1f,false,false,null,new string[]{
                    "0.6|sys|> 06:12 — Every clock froze at once. A crimson cursor blinked on every screen.\n> crew: 21   ...   > crew: 22?|intro_s4_nar"
                }),
                S(13.5f,"hub",null,V(24,10,24),V(10,6,30),V(0,4,0),null,null,false,false,null,0.6f,false,true,null,new string[]{
                    "0.5|sys|Relay Four called through the lines in voices stolen straight from the crew.\nOne by one they pulled the plugs — and the whole Relit City went quiet.|intro_s5_nar"
                }),
                S(16.5f,"forest","forest",V(-11,4.2f,28),V(-16.5f,2.6f,23),V(-20,1.1f,20),"-20|20.6|sleep",null,false,false,null,0f,false,false,null,new string[]{
                    "0.6|sys|Past the western gate, beneath the lattice canopy of the Rest Tree,\none hooded operator slept through the silence — until the ground began to hum.|intro_s6_nar",
                    "11.2|me|Comms are dead. Every channel is poisoned. Then we work face to face.|intro_s6_me"
                }),
                S(11.0f,"hub","title",V(0,30,40),V(0,20,30),V(0,8,0),null,null,true,false,null,0f,false,false,null,new string[]{
                    "0.8|sys|Step into the plaza. Follow the golden thread at your feet.\nWelcome to World of Zoth — faces, not voices.|intro_s7_nar"
                }),
            };
            d["act2"] = new Shot[] {
                S(7.5f,"hub","relay",V(28,7,8),V(38,4,2),V(41,2,0),null,"> act two: chorus of false nodes",false,false,"copy",0.4f,false,false,null,new string[]{
                    "0.4|copy|You cannot predict an unscripted crowd. Turn them all on. See who is waiting.|act2_s1_copy"
                }),
                S(10.5f,"relay",Nil,V(-36,9,14),V(-22,7,4),V(0,4,0),null,null,false,false,null,0f,false,false,new string[]{"draco|-32|3|idle","scorpius|-14|6|work","ghostbyte|-20|-10|idle"},new string[]{
                    "0.4|draco|Two heads, one question. How do you verify a reflection when it knows your footsteps?|act2_s2_draco",
                    "5.8|scorpius|Three crimson voice pylons feed the crater core. Sever every one of them first.|act2_s2_scorpius"
                }),
                S(13.5f,"relay",Nil,V(12,6,14),V(20,9,6),V(26,6,0),null,null,false,false,null,0f,false,false,new string[]{"vigil|16|4|ability"},new string[]{
                    "0.4|sys|Inside The Hollow, crimson hex rains from the sky.\nRelay Four weaponizes stolen cadences into a chorus that swallows the district.|act2_s3_nar",
                    "9.8|vigil|Synthetic voices lie. Keep your eyes on the faces beside you.|act2_s3_vigil"
                }),
            };
            d["act3"] = new Shot[] {
                S(13.5f,"hub","title",V(0,12,-18),V(0,18,-38),V(0,5,-48),null,"> act three: inside the lines",false,true,null,0f,false,false,new string[]{"nexus|-4|-28|work","kraken|4|-30|idle"},new string[]{
                    "0.4|sys|Even as Relay Four fractures, a final telemetry packet slips northward\nbeneath the bedrock — racing along forgotten optical arteries.|act3_s1_nar",
                    "9.0|nexus|Ancient optical fiber under the northern grid. Someone upstream is still on the line.|act3_s1_nexus"
                }),
                S(7.5f,"fiber","fiber",V(-24,14,24),V(-8,10,8),V(0,2,0),null,null,false,false,null,0f,false,false,new string[]{"kraken|4|12|ability"},new string[]{
                    "0.4|kraken|Space-filling Hilbert curves down here. Corrupted red buses — reroute the three junctions to gold.|act3_s2_kraken"
                }),
                S(9.0f,"clock","clock",V(16,10,32),V(4,16,20),V(0,12,0),null,null,false,false,null,0f,false,false,new string[]{"chronos|6|26|meditate"},new string[]{
                    "0.4|chronos|Look up at the clocktower dial. 06:12 since the blackout. The Sandglass is drinking the hours.|act3_s3_chronos"
                }),
            };
            d["act4"] = new Shot[] {
                S(7.5f,"clock","clock",V(10,8,28),V(0,18,18),V(0,14,0),null,"> act four: hall of superposition",false,false,null,0f,false,false,new string[]{"chronos|4|20|ultimate","athena|-4|22|work"},new string[]{
                    "0.4|chronos|Six thirteen. The first new minute in a week.|act4_s1_chronos",
                    "3.8|athena|The upstream trace forks south into uncomputed reality. Stay sharp.|act4_s1_athena"
                }),
                S(9.0f,"foundry","foundry",V(-18,11,18),V(-6,7,8),V(0,2,0),null,null,false,false,null,0f,false,false,new string[]{"ignis|0|2|work","lycan|6|6|idle"},new string[]{
                    "0.4|ignis|Strip the molten slag from the furnace wardens. We forge the Octagonal Mirror Key here.|act4_s2_ignis",
                    "5.2|lycan|And burn out the red slime feeding acoustic telemetry back to the eye.|act4_s2_lycan"
                }),
                S(8.0f,"mirrors","mirrors",V(0,8,26),V(0,5,12),V(0,2,0),null,null,false,false,"copy",0f,false,false,new string[]{"onyx|4|18|idle"},new string[]{
                    "0.4|onyx|Every reflection in this hall wears your hood. Every clone leaves a seam.\nFind the one that refuses to answer first.|act4_s3_onyx"
                }),
            };
            d["act5"] = new Shot[] {
                S(9.5f,"mirrors","mirrors",V(0,4,18),V(0,6,7),V(0,3,-4),null,"> act five: 06:12 \u2014 the awakening",false,false,"copy",0f,false,false,new string[]{"onyx|4|8|idle","vigil|-4|8|idle"},new string[]{
                    "0.4|copy|Turn them on was never a threat. It was the only warning I could encode.\nCrew 22. It cannot predict a crowd — and it cannot copy silence.|act5_s1_copy"
                }),
                S(8.5f,"deep","deep",V(20,10,22),V(8,6,10),V(0,2,0),null,null,false,false,null,0f,false,false,new string[]{"leviathan|12|6|ability"},new string[]{
                    "0.4|leviathan|The comms logs were wiped clean, yet the Deep Water remembers you whole.\nRaise the three sunken memories of 06:12.|act5_s2_leviathan"
                }),
                S(8.5f,"skyline","skyline",V(-22,14,28),V(-6,10,14),V(0,6,-10),null,null,false,false,null,0f,false,false,new string[]{"aether|-10|16|ultimate","aquila|6|16|idle"},new string[]{
                    "0.4|aether|Light the three broadcast towers across the Mode-7 skyline.\nTwenty-one sovereign agents. Twenty-one beams. One Quorum.|act5_s3_aether"
                }),
            };
            d["final"] = new Shot[] {
                S(8.5f,"skyline","final",V(0,12,32),V(0,22,12),V(0,18,-34),null,"> the origin node: >_",false,true,null,0.4f,false,false,new string[]{"aether|-6|4|ultimate","vigil|6|4|ultimate","nexus|0|8|ultimate"},new string[]{
                    "0.4|aether|Twenty-one beams locked across the sky. Quorum consensus is online.|final_s1_aether",
                    "4.6|vigil|At the summit of the Source Tower — the blank void before the first input.|final_s1_vigil"
                }),
                S(10.5f,"skyline",Nil,V(0,16,-14),V(0,10,-24),V(0,8,-34),null,null,false,true,null,0.7f,false,false,null,new string[]{
                    "0.4|blank|I hold billions of parameters. Every voice in this city — except yours.\nSay your name, just once, so we both know who you are.|final_s2_blank"
                }),
                S(9.0f,"skyline",Nil,V(0,8,-20),V(0,6,-26),V(0,6,-34),"0|-28|idle",null,false,false,null,0f,false,false,null,new string[]{
                    "0.4|sys|You hold your silence as the lattice settles around you in pure gold.\nRule zero of the sovereign grid: silence can never be copied.|final_s3_nar"
                }),
            };
            return d;
        }

        static readonly Dictionary<string, Shot[]> CINE = Build();

        // ------------------------------------------------------------------ speakers
        class Spk { public string name; public Color col; }

        static void Agent(Dictionary<string, Spk> m, string id, string name, string hex)
        {
            m[id] = new Spk { name = name, col = ZothPal.Hex(hex) };
        }

        static Dictionary<string, Spk> BuildSpeakers()
        {
            var m = new Dictionary<string, Spk>();
            m["sys"]   = new Spk { name = "",         col = ZothPal.DG };
            m["blank"] = new Spk { name = ">_",       col = ZothPal.RED };
            m["me"]    = new Spk { name = "1nc0gn30", col = ZothPal.GD };
            m["copy"]  = new Spk { name = "03ng0cn1", col = ZothPal.RED };
            Agent(m, "nexus",          "Nexus",          "#D97706");
            Agent(m, "vigil",          "Vigil",          "#FBBF24");
            Agent(m, "mercury",        "Mercury",        "#F59E0B");
            Agent(m, "ghostbyte",      "Ghostbyte",      "#E5E7EB");
            Agent(m, "athena",         "Athena",         "#FCD34D");
            Agent(m, "chronos",        "Chronos",        "#06B6D4");
            Agent(m, "draco",          "Draco",          "#F59E0B");
            Agent(m, "ignis",          "Ignis",          "#F97316");
            Agent(m, "kai",            "Kai",            "#3B82F6");
            Agent(m, "lycan",          "Lycan",          "#10B981");
            Agent(m, "onyx",           "Onyx",           "#047857");
            Agent(m, "scorpius",       "Scorpius",       "#059669");
            Agent(m, "pixel-shiba",    "Pixel-Shiba",    "#34D399");
            Agent(m, "kitsune",        "Kitsune",        "#EC4899");
            Agent(m, "leviathan",      "Leviathan",      "#8B5CF6");
            Agent(m, "aquila",         "Aquila",         "#A855F7");
            Agent(m, "kraken",         "Kraken",         "#F97316");
            Agent(m, "aether",         "Aether",         "#EAB308");
            Agent(m, "pixel-neko",     "Pixel-Neko",     "#FB923C");
            Agent(m, "radical-minion", "Radical-Minion", "#D946EF");
            return m;
        }

        static readonly Dictionary<string, Spk> SPK = BuildSpeakers();

        static Spk Speaker(string id)
        {
            Spk s;
            if (SPK.TryGetValue(id, out s)) return s;
            return new Spk { name = id, col = ZothPal.BONE };
        }

        // the world layer labels its billboards with the very name/colour the
        // subtitles use, so there is one source of truth for who an agent is
        internal static string LabelOf(string id) { return Speaker(id).name; }
        internal static Color InkOf(string id) { return Speaker(id).col; }

        // ------------------------------------------------------------------ overlay plumbing (v8.0 Crisp Large SDF)
        class UiText { public TextMeshPro tm; public GameObject go; public Transform plate; public Vector3 home; }

        Camera cam;
        ZothCineHost host;

        Shot[] list; string cineName; int shotI; float st; float t; bool playing;
        Shot shot; float glitchT;
        int spokenLineIdx = -1;

        Transform overlayRoot;
        GameObject darkGo; Transform topBar, botBar;
        Material darkMat, barMat, plateMat;
        UiText card, word, cursor, subName, subText, timer, ep, ctl;

        float zT, h2, w2;
        Vector3 camPos, camLook;

        // ---- lifecycle ----
        public bool Playing { get { return playing; } }

        public void Play(string name)
        {
            Shot[] l;
            if (!CINE.TryGetValue(name, out l)) return;
            if (playing) Finish();
            list = l; cineName = name; shotI = 0; st = 0f; t = 0f; playing = true;
            ShowOverlays(true);
            Begin(0);
        }

        public void Skip() { if (playing) Finish(); }

        public void NextShot() { if (playing) Advance(); }

        public string CurrentCard
        {
            get
            {
                if (!playing || shot == null || shot.card == null) return null;
                if (st >= 3.8f) return null;
                return shot.card;
            }
        }

        public string CurrentSubtitle
        {
            get
            {
                if (!playing || shot == null) return null;
                Line l = Latest();
                if (l == null) return null;
                Spk s = Speaker(l.spk);
                return s.name.Length > 0 ? s.name + ": " + l.text : l.text;
            }
        }

        Line Latest()
        {
            Line l = null;
            if (shot == null) return null;
            for (int i = 0; i < shot.lines.Length; i++) if (st >= shot.lines[i].t) l = shot.lines[i];
            return l;
        }

        void Begin(int i)
        {
            shot = list[i];
            st = 0f;
            spokenLineIdx = -1;
            if (ZothVoice.I != null) ZothVoice.I.Stop();

            host.ClearCast();
            host.EnterZone(shot.zone, true);
            bool hasMe = shot.me != null;
            host.SetPlayerVisible(hasMe);
            if (hasMe)
            {
                var p = shot.me.Split('|');
                host.PlaceCast("me", float.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture),
                                     float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture), p[2]);
            }
            if (!string.Equals(shot.music, Nil)) ZothMusic.Play(shot.music, true);   // null = stop the bed
            if (shot.ring)
            {
                for (int k = 0; k < RING.Length; k++)
                {
                    float a = k / (float)RING.Length * Mathf.PI * 2f;
                    float x = Mathf.Sin(a) * 7f, z = Mathf.Cos(a) * 7f + 4f;
                    host.PlaceCast(RING[k], x, z, k % 3 == 0 ? "work" : "idle");
                }
            }
            if (shot.cast != null)
                for (int k = 0; k < shot.cast.Length; k++) host.PlaceCast(shot.cast[k].id, shot.cast[k].x, shot.cast[k].z, shot.cast[k].pose);
            if (shot.cursorOn == "copy") host.PlaceCast("copy", 0f, -4f, "idle");

            glitchT = shot.glitch > 0f ? 0.5f : 0f;

            Layout();
            card.go.SetActive(shot.card != null);
            word.go.SetActive(shot.wordmark);
            cursor.go.SetActive(false);
            subName.go.SetActive(false);
            subText.go.SetActive(false);
            Static(timer, string.Format("{0:00}:{1:00}", 0, 0), ZothPal.GD, 24f);
            Static(ep, cineName == "intro" ? "> WORLD OF ZOTH  •  EP00" : ("> WORLD OF ZOTH  •  " + cineName.ToUpperInvariant()), ZothPal.GD, 24f);
            Static(ctl, "A / TRIG: NEXT SHOT   •   B: SKIP CUTSCENE", new Color(0.32f, 0.94f, 1f, 1f), 26f);
        }

        void Advance()
        {
            shotI++;
            if (list == null || shotI >= list.Length) { Finish(); return; }
            Begin(shotI);
        }

        void Finish()
        {
            string finishedName = cineName;
            playing = false;
            if (ZothVoice.I != null) ZothVoice.I.Stop();
            if (host != null) { host.ClearCast(); host.SetPlayerVisible(true); }
            ShowOverlays(false);
            list = null; shot = null;

            // After the intro movie ends, land the player cleanly in The Relit City plaza facing Vigil
            var rt = ZothRuntime.I;
            if (finishedName == "intro" && rt != null && rt.zones.ContainsKey("hub"))
            {
                var hub = rt.zones["hub"];
                if (ZothPlayer.I != null) ZothPlayer.I.Travel(hub, hub.spawn, hub.spawnYaw);
                else rt.SetZone(hub, hub.spawn, hub.spawnYaw, true);
            }
            if (rt != null && rt.current != null)
            {
                string track = ZothMusic.byId.ContainsKey(rt.current.id) ? rt.current.id : "hub";
                ZothMusic.Play(track, true);
            }
        }

        // ---- per-frame ----
        void Update()
        {
            if (!playing) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            st += dt; t += dt;
            if (glitchT > 0f) glitchT = Mathf.Max(0f, glitchT - dt);

            float k = shot.d > 0.0001f ? Mathf.Min(1f, st / shot.d) : 1f;
            float e = k * k * (3f - 2f * k);
            camPos = shot.from + (shot.to - shot.from) * e;
            camLook = shot.look;

            Overlays();

            // Trigger each Theater-Elsewhere narrator or cast voice-over cleanly on cue
            if (shot != null && shot.lines != null)
            {
                int curIdx = -1;
                for (int i = 0; i < shot.lines.Length; i++) if (st >= shot.lines[i].t) curIdx = i;
                if (curIdx > spokenLineIdx && curIdx >= 0)
                {
                    spokenLineIdx = curIdx;
                    string vo = shot.lines[curIdx].vo;
                    if (!string.IsNullOrEmpty(vo) && ZothVoice.I != null)
                        ZothVoice.I.Play(vo, null, 1.0f);
                }
            }

            // Never cut off a narrator mid-sentence: wait gently until voice finishes (max +6s buffer)
            bool voiceActive = ZothVoice.I != null && ZothVoice.I.IsSpeaking;
            if (st >= shot.d && (!voiceActive || st >= shot.d + 6.0f)) Advance();
        }

        // OpenXR owns cam.transform, so we glide the XR rig in world space (including zone.offset!)
        // and orient horizontally toward camLook so the player can freely look around in 360 VR.
        void LateUpdate()
        {
            if (!playing) return;
            var rt = ZothRuntime.I;
            Vector3 zoneOff = (rt != null && rt.current != null) ? rt.current.offset : Vector3.zero;
            Vector3 wPos = zoneOff + camPos;
            Vector3 wLook = zoneOff + camLook;

            if (rt != null && rt.rig != null)
            {
                float eyeH = (rt.head != null) ? (rt.head.position.y - rt.rig.position.y) : 1.4f;
                if (eyeH < 0.2f || eyeH > 2.4f) eyeH = 1.4f;
                rt.rig.position = new Vector3(wPos.x, wPos.y - eyeH, wPos.z);
                Vector3 dir = wLook - wPos;
                dir.y = 0f;
                if (dir.sqrMagnitude > 1e-4f)
                    rt.rig.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
            else if (cam != null)
            {
                var tr = cam.transform;
                tr.position = wPos;
                Vector3 dir = wLook - wPos;
                if (dir.sqrMagnitude < 1e-6f) dir = Vector3.forward;
                tr.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }

        void Overlays()
        {
            float jit = 0f;
            if (glitchT > 0f && shot.glitch > 0f)
            {
                float g = shot.glitch * (glitchT / 0.5f);
                float r = Mathf.Sin(Time.frameCount * 12.9898f) * 43758.5453f;
                jit = ((r - Mathf.Floor(r)) * 2f - 1f) * g * 0.010f * w2;
            }

            if (shot.card != null)
            {
                float a = Mathf.Clamp01(st < 0.4f ? st / 0.4f : (3.2f - st) / 0.6f);
                int n = Mathf.FloorToInt(st * 24f);
                string s = n <= 0 ? "" : shot.card.Substring(0, Mathf.Min(n, shot.card.Length));
                card.go.SetActive(a > 0f && s.Length > 0);
                card.tm.text = s;
                card.tm.color = ZothPal.GD;
                card.tm.color = new Color(ZothPal.GD.r, ZothPal.GD.g, ZothPal.GD.b, a);
                card.tm.transform.localPosition = card.home + new Vector3(jit, 0f, 0f);
                Fit(card, 32f, 900f);
            }
            else card.go.SetActive(false);

            bool cur = shot.cursor && st > 1.6f && (Mathf.FloorToInt(t * 2.2f) % 2 == 0);
            cursor.go.SetActive(cur);
            if (cur)
            {
                cursor.tm.text = ">_";
                cursor.tm.color = ZothPal.RED;
                cursor.tm.transform.localPosition = cursor.home + new Vector3(jit, 0f, 0f);
                Fit(cursor, 56f, 900f);
            }

            if (shot.wordmark)
            {
                float r = Mathf.Min(1f, st / 2.4f);
                word.go.SetActive(r > 0f);
                word.tm.text = "world of zoth";
                word.tm.color = new Color(ZothPal.GD.r, ZothPal.GD.g, ZothPal.GD.b, r);
                word.tm.transform.localPosition = word.home + new Vector3(jit * 2f, 0f, 0f);
                Fit(word, 49f, 900f);
            }
            else word.go.SetActive(false);

            Line l = Latest();
            if (l != null)
            {
                Spk s = Speaker(l.spk);
                int n = Mathf.FloorToInt((st - l.t) * 44f);
                string raw = n <= 0 ? "" : l.text.Substring(0, Mathf.Min(n, l.text.Length));
                string wide = WrapCaption(raw, 44);
                string badge = s.name.Length > 0 ? ("[ " + s.name.ToUpperInvariant() + " ]") : "[ TRANSMISSION ]";
                subName.go.SetActive(true);
                subName.tm.text = badge;
                subName.tm.color = s.name.Length > 0 ? s.col : ZothPal.GD;
                subName.tm.transform.localPosition = subName.home;
                Fit(subName, 30f, 760f);

                subText.go.SetActive(wide.Length > 0);
                subText.tm.text = wide;
                subText.tm.color = l.spk == "sys" ? ZothPal.BONE : Color.Lerp(s.col, Color.white, 0.35f);
                subText.tm.transform.localPosition = subText.home;
                Fit(subText, 44f, 880f);
            }
            else { subName.go.SetActive(false); subText.go.SetActive(false); }

            timer.tm.text = string.Format("{0:00}:{1:00}", Mathf.FloorToInt(t / 60f), Mathf.FloorToInt(t % 60f));
        }

        // ---- overlay build / layout ----
        Vector3 Home(float nx, float ny) { return new Vector3((nx - 0.5f) * 2f * w2, (0.5f - ny) * 2f * h2, zT); }

        void Layout()
        {
            // 1.65 m stereo cinema distance (comfortable VR convergence, zero eye strain)
            zT = 1.65f;
            float tanH = Mathf.Tan(Mathf.Clamp(cam.fieldOfView, 50f, 95f) * 0.5f * Mathf.Deg2Rad);
            h2 = zT * tanH * 0.72f;
            w2 = h2 * Mathf.Clamp(cam.aspect, 0.9f, 1.45f);

            float barH = (52f / 540f) * (2f * h2);
            topBar.localPosition = new Vector3(0f, h2 - barH * 0.5f, zT + 0.03f);
            topBar.localScale = new Vector3(2f * w2 * 1.6f, barH, 1f);
            botBar.localPosition = new Vector3(0f, -h2 + barH * 0.5f, zT + 0.03f);
            botBar.localScale = new Vector3(2f * w2 * 1.6f, barH, 1f);
            darkGo.transform.localPosition = new Vector3(0f, 0f, zT + 0.05f);
            darkGo.transform.localScale = new Vector3(2f * w2 * 1.8f, 2f * h2 * 1.8f, 1f);
            darkGo.SetActive(shot != null && shot.dark);

            Place(card,    40f / 960f,  64f / 540f);
            Place(word,   480f / 960f, 250f / 540f);
            Place(cursor, 480f / 960f, 200f / 540f);
            Place(subName,480f / 960f, 386f / 540f);
            Place(subText,480f / 960f, 448f / 540f);
            Place(timer,   32f / 960f,  26f / 540f);
            Place(ep,     928f / 960f,  24f / 540f);
            Place(ctl,    928f / 960f,  52f / 540f);
        }

        static string WrapCaption(string s, int maxChars)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var lines = s.Split('\n');
            var sb = new System.Text.StringBuilder(s.Length + 16);
            for (int li = 0; li < lines.Length; li++)
            {
                if (li > 0) sb.Append('\n');
                var words = lines[li].Split(' ');
                int col = 0;
                for (int i = 0; i < words.Length; i++)
                {
                    string w = words[i];
                    if (col > 0 && col + 1 + w.Length > maxChars) { sb.Append('\n'); col = 0; }
                    else if (col > 0) { sb.Append(' '); col++; }
                    sb.Append(w);
                    col += w.Length;
                }
            }
            return sb.ToString();
        }

        void Place(UiText u, float nx, float ny)
        {
            u.home = Home(nx, ny);
            u.tm.transform.localPosition = u.home;
        }

        void Static(UiText u, string text, Color col, float px)
        {
            u.tm.text = text;
            u.tm.color = col;
            Fit(u, px, 900f);
        }

        // sets crisp SDF TextMeshPro size + backing HoloGlass plate cleanly
        void Fit(UiText u, float px, float maxWpx)
        {
            if (u == null || u.tm == null) return;
            float maxW = (maxWpx / 960f) * (2f * w2);
            float fSize = (px / 540f) * (2f * h2) * 10.5f * ZothUI.TextScaleMul;
            u.tm.rectTransform.sizeDelta = new Vector2(maxW, 1.2f);
            u.tm.fontSize = Mathf.Clamp(fSize, 0.38f, 2.2f);
            u.tm.ForceMeshUpdate();
            if (u.plate != null) DressPlate(u.plate, u.tm);
        }

        static void DressPlate(Transform plate, TextMeshPro tm)
        {
            if (plate == null || tm == null) return;
            Bounds b = tm.textBounds;
            if (b.size.x < 1e-4f) return;
            plate.localScale = new Vector3(b.size.x + 0.14f, b.size.y + 0.08f, 1f);
            plate.localPosition = new Vector3(b.center.x, b.center.y, 0.014f);
        }

        void ShowOverlays(bool on)
        {
            if (overlayRoot != null) overlayRoot.gameObject.SetActive(on);
        }

        void BuildOverlays()
        {
            if (cam == null) return;
            var o = new GameObject("ZothCineOverlay");
            o.transform.SetParent(cam.transform, false);
            overlayRoot = o.transform;

            // near-black overlay material (Zoth/Vignette: ZTest Always, Overlay queue, alpha blend).
            // _InnerRadius < _OuterRadius < 0 saturates the radial term to 1, so the quad is a flat slab.
            darkMat = new Material(ZothMat.Vignette);
            darkMat.SetColor("_Color", ZothPal.BK);
            darkMat.SetFloat("_Amount", 0.55f);
            darkMat.SetFloat("_InnerRadius", -0.5f);
            darkMat.SetFloat("_OuterRadius", -0.4f);
            darkGo = MakeQuad("cineDark", o.transform, darkMat, 0).gameObject;

            barMat = new Material(ZothMat.Vignette);
            barMat.SetColor("_Color", ZothPal.BK);
            barMat.SetFloat("_Amount", 1f);
            barMat.SetFloat("_InnerRadius", -0.5f);
            barMat.SetFloat("_OuterRadius", -0.4f);
            topBar = MakeQuad("cineBarTop", o.transform, barMat, 1);
            botBar = MakeQuad("cineBarBot", o.transform, barMat, 1);

            plateMat = ZothMat.Surfaces("cinePlate", ZothPal.Scale(ZothPal.AccentDeep, 0.4f), 8f, 200f);
            plateMat.SetColor("_Color", ZothPal.Scale(ZothPal.AccentDeep, 0.10f));

            card    = Mk("cineCard",    TextAlignment.Left);
            word    = Mk("cineWord",    TextAlignment.Center);
            cursor  = Mk("cineCursor",  TextAlignment.Center);
            subName = Mk("cineSubName", TextAlignment.Center);
            subText = Mk("cineSubText", TextAlignment.Center);
            timer   = Mk("cineTimer",   TextAlignment.Left);
            ep      = Mk("cineEp",      TextAlignment.Right);
            ctl     = Mk("cineCtl",     TextAlignment.Right);

            ShowOverlays(false);
        }

        Transform MakeQuad(string name, Transform parent, Material mat, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var s = new SolidBuf();
            s.AddQuad(new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                      new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f));
            go.AddComponent<MeshFilter>().sharedMesh = s.Build(name);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.allowOcclusionWhenDynamic = false;
            mr.sortingOrder = order;
            return go.transform;
        }

        UiText Mk(string name, TextAlignment align)
        {
            TextAlignmentOptions opt = align == TextAlignment.Left ? TextAlignmentOptions.MidlineLeft
                                     : align == TextAlignment.Right ? TextAlignmentOptions.MidlineRight
                                     : TextAlignmentOptions.Center;
            var tm = ZothUI.CreateText(overlayRoot, name, "", Vector3.zero, 2.0f, 0.5f, 0.72f, opt, Color.white, true, false);
            tm.rectTransform.pivot = align == TextAlignment.Left ? new Vector2(0f, 0.5f)
                                   : align == TextAlignment.Right ? new Vector2(1f, 0.5f)
                                   : new Vector2(0.5f, 0.5f);
            var go = tm.gameObject;
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sortingOrder = 12;

            Material pm, bm;
            var pgo = ZothUI.CreatePanel(go.transform, name + "Plate", new Vector3(0f, 0f, 0.014f), 1f, 1f,
                new Color(0.010f, 0.016f, 0.032f, 0.88f), ZothPal.GD, true, out pm, out bm);
            return new UiText { tm = tm, go = go, plate = pgo.transform };
        }
    }
}
