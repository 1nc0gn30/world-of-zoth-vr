using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using UnityEngine;

namespace Zoth
{
    // Faithful port of the web build's procedural WebAudio chiptune score (src/audio.js).
    // Note-for-note parity: the same 30 TRACKS, the same 23 SFX, the same step() 16th-note
    // scheduler, the same hsh() variation hash, and the same pw() band-limited periodic square
    // (reproduced here as summed harmonics 1..H, re[k]=(2/(k*pi))*sin(k*pi*duty), peak-normalised
    // exactly as WebAudio's createPeriodicWave normalises by default).
    //
    // PCM is synthesised at runtime inside OnAudioFilterRead - there are no audio asset files and
    // no per-note AudioClip allocation. The note scheduler (Plan/PlanSfx) is pure, Unity-free and
    // sample-accurate via a per-sample frame cursor; the renderer realises the planned notes into
    // samples with anti-aliased wavetables and RBJ biquads (matching the WebAudio filter set).
    public static class ZothMusic
    {
        // ------------------------------------------------------------------ featured HD stereo OST
        public const string FeaturedTrackId = "worldofzoth_cyber";
        public const string FeaturedResourcePath = "Audio/worldofzoth_cyber";
        const string StereoPrefsKey = "Zoth_StereoSoundtrack";

        // ------------------------------------------------------------------ public API
        public static void Init(Transform host)
        {
            if (synth != null) return;
            var go = new GameObject("ZothMusic");
            if (host != null) go.transform.SetParent(host, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = true;
            src.spatialBlend = 0f;
            src.volume = 1f;

            // Dedicated child AudioSource so OnAudioFilterRead on ZothMusicSynth never overwrites
            // or downmixes the mastered 44.1kHz stereo WAV clip.
            var hdGo = new GameObject("ZothMusicHD");
            hdGo.transform.SetParent(go.transform, false);
            var hdSrc = hdGo.AddComponent<AudioSource>();
            hdSrc.playOnAwake = false;
            hdSrc.loop = true;
            hdSrc.spatialBlend = 0f;
            hdSrc.volume = 0f;
            hdSrc.priority = 64;

            AudioClip hdClip = Resources.Load<AudioClip>(FeaturedResourcePath);
            bool stereoPref = _stereoPrefSet ? _wantStereoLayer : (PlayerPrefs.GetInt(StereoPrefsKey, 1) != 0);

            var sy = go.AddComponent<ZothMusicSynth>();
            sy.Setup(src, hdSrc, hdClip, stereoPref);
            synth = sy;
            if (_wantFlowChain > 0) sy.SetFlowChain(_wantFlowChain);
            if (_wantSet) { sy.SetTrack(_want, true); _want = null; _wantSet = false; }
        }

        public static void Play(string trackId, bool force = false)
        {
            if (synth != null) synth.SetTrack(trackId, force);
            else { _want = trackId; _wantSet = true; }
        }

        public static string CurrentTrack
        {
            get { return synth != null ? synth.track : _want; }
        }

        public static bool HasStereoTrack
        {
            get { return synth != null && synth.HasStereoClip; }
        }

        public static bool IsPlayingStereo
        {
            get { return synth != null && synth.UsingStereo; }
        }

        public static bool StereoLayerEnabled
        {
            get { return synth != null ? synth.stereoLayerEnabled : _wantStereoLayer; }
        }

        public static string ActiveTrackLabel
        {
            get
            {
                if (synth != null && synth.UsingStereo) return "HD STEREO · WORLDOFZOTH CYBER";
                string cur = CurrentTrack;
                return string.IsNullOrEmpty(cur) ? "SILENT" : ("SYNTH · " + cur.ToUpperInvariant());
            }
        }

        public static bool IsValidTrack(string trackId)
        {
            if (string.IsNullOrEmpty(trackId)) return false;
            return trackId == FeaturedTrackId || trackId == "cyber_hd" || byId.ContainsKey(trackId);
        }

        public static void SetStereoLayer(bool enabled)
        {
            _wantStereoLayer = enabled;
            _stereoPrefSet = true;
            PlayerPrefs.SetInt(StereoPrefsKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
            if (synth != null) synth.SetStereoLayer(enabled);
        }

        public static bool ToggleStereoTrack()
        {
            if (synth != null)
            {
                bool on = synth.ToggleFeaturedTrack();
                _wantStereoLayer = on;
                _stereoPrefSet = true;
                PlayerPrefs.SetInt(StereoPrefsKey, on ? 1 : 0);
                PlayerPrefs.Save();
                return on;
            }
            bool next = !StereoLayerEnabled;
            SetStereoLayer(next);
            return StereoLayerEnabled;
        }

        public static void SetFlowChain(int chain)
        {
            _wantFlowChain = chain < 0 ? 0 : chain;
            if (synth != null) synth.SetFlowChain(_wantFlowChain);
        }

        public static void Duck(bool on) { if (synth != null) synth.SetDuck(on); }
        public static void Sfx(string name) { if (synth != null) synth.PlaySfx(name); }
        public static void Mute(bool on) { if (synth != null) synth.SetMute(on); }

        internal static bool IsFeaturedStereoZone(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return id == FeaturedTrackId || id == "cyber_hd" || id == "hub" || id == "title"
                || id == "skyline" || id == "streets" || id == "synthwave";
        }

        internal static ZothMusicSynth synth;
        static string _want;
        static bool _wantSet;
        static bool _wantStereoLayer = true;
        static bool _stereoPrefSet;
        static int _wantFlowChain;

        // ------------------------------------------------------------------ wave ids
        internal const int W_SINE = 0, W_TRI = 1, W_SQ = 2, W_SAW = 3, W_NOISE = 4;

        // ------------------------------------------------------------------ score data (verbatim from audio.js)
        // chords as midi triads; D minor world
        internal static readonly int[] Dm = { 50, 53, 57 };
        internal static readonly int[] Bb = { 46, 50, 53 };
        internal static readonly int[] C  = { 48, 52, 55 };
        internal static readonly int[] A  = { 45, 49, 52 };
        internal static readonly int[] F  = { 41, 45, 48 };
        internal static readonly int[] Gm = { 43, 46, 50 };
        internal static readonly int[] Eb = { 51, 55, 58 };
        internal static readonly int[] Am = { 45, 48, 52 };

        internal struct TrackDef
        {
            public string id; public int bpm; public int[][] prog; public string bass; public int[] arp;
            public int arpDiv; public float duty; public string drums; public float lead; public float pad;
            public bool drone, crickets, shimmer, phonk;
        }

        internal static readonly TrackDef[] Tracks = new TrackDef[]
        {
            T("title", 96, new[]{Dm,Bb,F,C},      "x...x...x...x.x.", new[]{0,1,2,1},       2, .25f,  "soft",   .3f,  1f),
            T("hub", 110, new[]{Dm,Bb,F,C},       "x..x..x.x..x..x.", new[]{0,1,2,3,2,1},   4, .125f, "hub",    .5f,  .6f),
            T("forest", 84, new[]{Dm,Am,Bb,F},    "x.......x.......", new[]{0,2,1,2},       2, .5f,   "none",   .25f, 1f, false, true, false, false),
            T("relay", 100, new[]{Dm,Eb,Dm,Eb},   "x.x.x.x.x.x.x.x.", new[]{0,1,0,2},       4, .125f, "relay",  .2f,  .7f, true),
            T("battle", 142, new[]{Dm,C,Bb,A},    "x.xxx.xxx.xxx.xx", new[]{0,1,2,1,0,2},   4, .25f,  "battle", .7f,  .3f),
            T("boss", 152, new[]{Dm,Eb,C,A},      "xxx.xxx.xx.xxx.x", new[]{0,2,1,3},       4, .125f, "battle", .8f,  .4f, true),
            T("fiber", 118, new[]{Dm,Gm,Dm,A},    "x.x...x.x.x...x.", new[]{0,1,2,1,2,0,1,2}, 4, .125f, "hub",  .35f, .5f),
            T("clock", 90, new[]{Dm,Bb,Gm,A},     "x...x...x...x...", new[]{0,2,1,2},       4, .25f,  "soft",   .4f,  .8f),
            T("streets", 112, new[]{Am,F,C,Gm},   "x..x..x...x..x..", new[]{0,1,2,1},       4, .125f, "hub",    .4f,  .6f),
            T("foundry", 128, new[]{Dm,Eb,Dm,C},  "xx.xx.xxx.xx.x.x", new[]{0,2,0,1},       4, .25f,  "battle", .3f,  .4f, true),
            T("caves", 76, new[]{Dm,Eb,Bb,A},     "x.......x...x...", new[]{0,1,2},         2, .5f,   "none",   .2f,  1f,  true),
            T("mirrors", 96, new[]{Dm,Dm,Eb,A},   "x...x.x.x...x.x.", new[]{2,1,0,1},       4, .125f, "relay",  .45f, .7f),
            T("deep", 70, new[]{Dm,F,Bb,Am},      "x...............", new[]{0,1,2,1},       2, .5f,   "none",   .2f,  1.2f),
            T("abyss", 66, new[]{Dm,Eb,Gm,A},     "x.......x...x...", new[]{0,2,1,0},       2, .25f,  "soft",   .35f, 1.3f, true),
            T("skyline", 124, new[]{Dm,Bb,C,A},   "x.x.x.xxx.x.x.xx", new[]{0,1,2,3,2,1,2,0}, 4, .125f, "hub",  .6f,  .5f),
            T("citadel", 148, new[]{Dm,Bb,Eb,A},  "xx.xx.xxx.xx.xxx", new[]{0,2,1,3,2,1,3,0}, 4, .125f, "battle", .8f, .6f, true),
            T("phonk", 144, new[]{Dm,Eb,Dm,Bb},   "x.x.xx.xx.x.xx.x", new[]{0,2,1,2},       4, .25f,  "phonk",  .85f, .4f, false, false, false, true),
            T("archon", 158, new[]{Dm,Eb,Gm,A},   "xxx.xxx.xxxxxxx.", new[]{0,2,1,3,2,0,3,1}, 4, .125f, "phonk", .95f, .5f, true, false, false, true),
            T("stack", 136, new[]{Dm,Bb,C,A},     "x.xxx.x.x.xxx.xx", new[]{0,1,2,3,1,2},   4, .25f,  "battle", .75f, .6f),
            T("loom", 132, new[]{Dm,F,Eb,A},      "x..xx..xx..xx.x.", new[]{0,2,1,3,2,0},   4, .25f,  "relay",  .7f,  .9f, true),
            T("vault", 102, new[]{Gm,Dm,Eb,A},    "x..x..x.x...x.x.", new[]{0,2,1,3,0,1,2,1}, 4, .25f, "soft",  .55f, 1.1f, true),
            T("astral", 120, new[]{Dm,Bb,Eb,A},   "x..x.x..x..x.x.x", new[]{0,2,1,3,2,1,0,3}, 4, .125f, "relay", .65f, 1.05f, true),
            T("omega", 134, new[]{Dm,Eb,C,A},     "xx.x.xx.xx.x.xxx", new[]{0,3,1,2,3,1,2,0}, 4, .25f,  "battle", .78f, .7f, true),
            T("final", 160, new[]{Dm,Eb,Bb,A},    "xxxxxxx.xxxxxx.x", new[]{0,2,1,3,1,2},   4, .125f, "battle", .9f,  .4f, true),
            // GhostByte Sovereign Soundtrack Selection (2026-2027)
            T("synthwave", 116, new[]{Dm,Bb,F,C}, "x.x.x.x.x.x.x.x.", new[]{0,2,1,3,2,1,0,2}, 4, .25f, "hub",  .62f, 1.35f, false, false, true),
            T("cyberjazz", 88, new[]{Dm,Gm,Bb,A}, "x.....x...x...x.", new[]{0,1,2,3,1,2},   2, .5f,   "soft",  .48f, 1.4f, false, false, true),
            T("hermes_pulse", 128, new[]{Am,F,C,Gm}, "x..xx..xx..xx.x.", new[]{0,2,3,1,2,3,0,1}, 4, .125f, "battle", .72f, 1.0f, false, false, true),
            T("ghost_choir", 78, new[]{Dm,F,C,Am}, "x.......x.......", new[]{0,2,1,3},      2, .5f,   "none",  .38f, 1.6f, true, false, true),
            T("hyper_phonk", 146, new[]{Dm,Eb,Dm,A}, "x.x.xx.xx.x.xx.x", new[]{0,2,1,3,2,1}, 4, .125f, "phonk", .88f, .55f, false, false, false, true),
            T("coastal_dawn", 108, new[]{F,C,Dm,Bb}, "x..x..x.x..x..x.", new[]{0,1,2,3,2,1,2,3}, 4, .25f, "hub", .58f, 1.25f, false, false, true),
        };

        static TrackDef T(string id, int bpm, int[][] prog, string bass, int[] arp, int arpDiv, float duty,
                          string drums, float lead, float pad,
                          bool drone = false, bool crickets = false, bool shimmer = false, bool phonk = false)
        {
            return new TrackDef
            {
                id = id, bpm = bpm, prog = prog, bass = bass, arp = arp, arpDiv = arpDiv,
                duty = duty, drums = drums, lead = lead, pad = pad,
                drone = drone, crickets = crickets, shimmer = shimmer, phonk = phonk
            };
        }

        internal static readonly Dictionary<string, TrackDef> byId = BuildIndex();
        static Dictionary<string, TrackDef> BuildIndex()
        {
            var d = new Dictionary<string, TrackDef>(Tracks.Length);
            for (int i = 0; i < Tracks.Length; i++) d[Tracks[i].id] = Tracks[i];
            return d;
        }

        // ---- helpers ----
        // N(m)=440*2^((m-69)/12)
        internal static double N(int m) { return 440.0 * Math.Pow(2.0, (m - 69) / 12.0); }
        // hsh(n)=frac(sin(n*127.1)*43758.5453)
        internal static double Hsh(double n) { double x = Math.Sin(n * 127.1) * 43758.5453; return x - Math.Floor(x); }

        // deterministic replacement for the web's Math.random in a couple of SFX (talk / glitch)
        static uint _rs = 0x9e3779b9u;
        internal static float Rnd()
        {
            unchecked { _rs = _rs * 1664525u + 1013904223u; }
            return (_rs >> 8) * (1f / 16777216f);
        }

        // ------------------------------------------------------------------ one planned note/sfx event
        internal struct Note
        {
            public double t;      // start time, seconds, relative to the step (or to now for SFX)
            public int wave;
            public float duty;    // for W_SQ
            public double hz, hz2;// start freq; slide target (0 = no slide)
            public double dur;
            public float vol;
            public double a, rel;
            public double hp, lp, bp;
            public bool pad; public double padD;
        }

        static Note Osc(int wave, float duty, double hz, double hz2, double t, double dur, float vol, double a = 0.004, double rel = 0.02)
        {
            return new Note { t = t, wave = wave, duty = duty, hz = hz, hz2 = hz2, dur = dur, vol = vol, a = a, rel = rel };
        }
        static Note Noise(double t, double dur, float vol, double hp = 6000, double lp = 0, double bp = 0)
        {
            return new Note { t = t, wave = W_NOISE, duty = 0f, dur = dur, vol = vol, a = 0.002, rel = 0.02, hp = hp, lp = lp, bp = bp };
        }

        static void Kick(double t, float v, List<Note> o) { o.Add(Osc(W_SINE, 0f, 150, 150 * .27, t, .22, v)); }
        static void Snare(double t, float v, List<Note> o)
        {
            o.Add(Noise(t, .14, v, 1200));
            o.Add(Osc(W_TRI, 0f, 190, 190 * .6, t, .08, v * .6f));
        }
        static void Hat(double t, float v, List<Note> o) { o.Add(Noise(t, .03, v, 7000)); }
        static void Cowbell(double f, double t, float v, List<Note> o)
        {
            o.Add(Osc(W_SQ, .5f, f, 0, t, .11, v));
            o.Add(Osc(W_SQ, .25f, f * 1.48, 0, t, .09, v * .7f));
        }

        static readonly int[] LeadScale = { 0, 2, 3, 5, 7, 8, 10 };
        static readonly int[] CowbellNotes = { 62, 62, 65, 69, 68, 65, 62, 57 };

        // ------------------------------------------------------------------ step() : schedule one 16th step
        internal static void Plan(string id, int i, int chain, double tBase, List<Note> o)
        {
            TrackDef tr;
            if (!byId.TryGetValue(id, out tr)) return;
            double s16 = 60.0 / tr.bpm / 4;
            int bar = (i / 16) % tr.prog.Length;
            int[] ch = tr.prog[bar];
            int k = i % 16;

            if (tr.bass[k] == 'x') o.Add(Osc(W_TRI, 0f, N(ch[0] - 12), 0, tBase, s16 * 1.6, .32f));

            double adv = 16.0 / (tr.arpDiv * 4);
            int aStep = (int)Math.Floor(adv + 0.5); if (aStep < 1) aStep = 1;
            if (k % aStep == 0)
            {
                int ai = (int)Math.Floor(k / adv) % tr.arp.Length;
                int nn = tr.arp[ai];
                int m = nn < 3 ? ch[nn] + 12 : ch[0] + 24;
                o.Add(Osc(W_SQ, tr.duty, N(m), 0, tBase, s16 * .9, .07f));
                if (chain >= 3 && (id == "battle" || id == "boss")) o.Add(Osc(W_SQ, .125f, N(m + 12), 0, tBase, s16 * .55, .045f));
            }

            if (tr.pad > 0 && k == 0)
            {
                double d = s16 * 16;
                for (int j = 0; j < ch.Length; j++)
                {
                    var n = Osc(W_SAW, 0f, N(ch[j]) * (1 + (j - 1) * .003), 0, tBase, d, .022f * tr.pad);
                    n.lp = tr.shimmer ? 1400 : 900;
                    n.pad = true; n.padD = d;
                    o.Add(n);
                }
            }

            if (tr.shimmer && (k == 0 || k == 8))
            {
                o.Add(Osc(W_SINE, 0f, N(ch[2] + 24), 0, tBase, s16 * 7, .032f, .08));
                o.Add(Osc(W_TRI, 0f, N(ch[0] + 12), 0, tBase, s16 * 6, .04f, .04));
            }

            if (tr.drone && k == 0)
            {
                o.Add(Osc(W_SQ, .5f, N(38) * 1.003, 0, tBase, s16 * 16, .035f, .4));
                o.Add(Osc(W_SQ, .125f, N(39), 0, tBase, s16 * 16, .02f, .6));
            }

            if (tr.lead > 0 && (k == 0 || k == 6 || k == 10) && Hsh(i * 1.7 + bar) < tr.lead)
            {
                int m = 62 + LeadScale[(int)Math.Floor(Hsh(i * 3.3) * 7)] + (Hsh(i) > .7 ? 12 : 0);
                o.Add(Osc(W_SQ, .5f, N(m), 0, tBase, s16 * (k == 0 ? 3 : 1.6), .06f));
            }

            string d2 = tr.drums;
            if (tr.phonk && k % 2 == 0)
            {
                double cb = N(CowbellNotes[(k / 2) % 8] + (bar % 2 != 0 ? 12 : 0));
                Cowbell(cb, tBase, .075f, o);
            }
            if (d2 == "phonk")
            {
                if (k == 0 || k == 3 || k == 6 || k == 10 || k == 12) Kick(tBase, .58f, o);
                if (k == 4 || k == 12) Snare(tBase, .26f, o);
                Hat(tBase, k % 2 != 0 ? .04f : .06f, o);
            }
            if (d2 == "hub")
            {
                if (k % 8 == 0) Kick(tBase, .35f, o);
                if (k % 8 == 4) Snare(tBase, .12f, o);
                if (k % 2 == 0) Hat(tBase, .03f, o);
            }
            if (d2 == "battle")
            {
                if (k % 4 == 0) Kick(tBase, .45f, o);
                if (k % 8 == 4) Snare(tBase, .2f, o);
                Hat(tBase, k % 2 != 0 ? (chain >= 3 ? .038f : .02f) : .045f, o);
            }
            if (d2 == "relay")
            {
                if (k == 0 || k == 10) Kick(tBase, .4f, o);
                if (k == 8) Snare(tBase, .16f, o);
                if (k % 4 == 2) o.Add(Noise(tBase, .05, .03f, 6000, 0, 2400));
            }
            if (d2 == "soft")
            {
                if (k == 0) Kick(tBase, .2f, o);
                if (k % 4 == 2) Hat(tBase, .02f, o);
            }

            if (tr.crickets && k % 8 == 3 && Hsh(i * .37) > .4)
                for (int r = 0; r < 3; r++) o.Add(Osc(W_SINE, 0f, 4200 + Hsh(i) * 600, 0, tBase + r * .045, .02, .01f));
        }

        // ------------------------------------------------------------------ SFX (all 23, verbatim)
        internal static readonly string[] SfxNames = {
            "blip","talk","move","confirm","cancel","hit","crit","hurt","block","heal","zap","glitch",
            "encounter","level","win","loot","save","door","charge","boom","sleep","step","red"
        };

        internal static void PlanSfx(string name, List<Note> o)
        {
            switch (name)
            {
                case "blip": o.Add(Osc(W_SQ, .25f, N(84), 0, 0, .03, .05f)); break;
                case "talk":
                    {
                        int b = 69;                                   // default speaker voice 'me'
                        bool boss = b < 55;
                        float duty = b > 74 ? .25f : .125f;
                        o.Add(Osc(boss ? W_SAW : W_SQ, duty, N(b + (int)(Rnd() * 5)), 0, 0, boss ? .038 : .025, .028f));
                        break;
                    }
                case "move": o.Add(Osc(W_SQ, .25f, N(79), 0, 0, .03, .04f)); break;
                case "confirm":
                    o.Add(Osc(W_SQ, .25f, N(81), 0, 0, .05, .07f));
                    o.Add(Osc(W_SQ, .25f, N(88), 0, .05, .08, .07f));
                    break;
                case "cancel":
                    o.Add(Osc(W_SQ, .5f, N(76), 0, 0, .05, .06f));
                    o.Add(Osc(W_SQ, .5f, N(69), 0, .05, .08, .06f));
                    break;
                case "hit":
                    o.Add(Noise(0, .09, .25f, 800));
                    o.Add(Osc(W_SQ, .5f, 220, 220 * .4, 0, .08, .12f));
                    break;
                case "crit":
                    o.Add(Noise(0, .15, .3f, 500));
                    o.Add(Osc(W_SQ, .125f, 660, 660 * .25, 0, .18, .12f));
                    o.Add(Osc(W_SQ, .5f, N(93), 0, .02, .1, .06f));
                    break;
                case "hurt":
                    o.Add(Osc(W_SAW, 0f, 160, 160 * .4, 0, .2, .18f));
                    o.Add(Noise(0, .12, .15f, 0, 1500));
                    break;
                case "block":
                    o.Add(Osc(W_SQ, .125f, N(96), 0, 0, .04, .08f));
                    o.Add(Osc(W_TRI, 0f, N(84), 0, 0, .12, .15f));
                    break;
                case "heal":
                    { int[] ms = { 72, 76, 79, 84 }; for (int i = 0; i < ms.Length; i++) o.Add(Osc(W_TRI, 0f, N(ms[i]), 0, i * .06, .12, .12f)); }
                    break;
                case "zap":
                    o.Add(Osc(W_SQ, .125f, 1200, 1200 * .08, 0, .25, .09f));
                    o.Add(Noise(0, .2, .08f, 6000, 0, 3000));
                    break;
                case "glitch":
                    for (int i = 0; i < 6; i++) o.Add(Osc(W_SQ, .125f, 200 + Rnd() * 1800, 0, i * .025, .02, .06f));
                    o.Add(Noise(0, .15, .1f, 3000));
                    break;
                case "encounter":
                    for (int i = 0; i < 8; i++) o.Add(Osc(W_SQ, .25f, N(60 + ((i * 5) % 12) + (i % 2) * 12), 0, i * .04, .04, .07f));
                    o.Add(Noise(.3, .25, .12f, 1500));
                    break;
                case "level":
                    { int[] ms = { 62, 65, 69, 74, 77, 81, 86 }; for (int i = 0; i < ms.Length; i++) o.Add(Osc(W_SQ, .25f, N(ms[i]), 0, i * .07, .14, .08f)); }
                    break;
                case "win":
                    { int[] ms = { 62, 65, 69, 74 }; for (int i = 0; i < ms.Length; i++) o.Add(Osc(W_SQ, .25f, N(ms[i]), 0, i * .12, .25, .08f)); }
                    o.Add(Osc(W_TRI, 0f, N(50), 0, 0, .9, .2f));
                    break;
                case "loot":
                    o.Add(Osc(W_SQ, .125f, N(88), 0, 0, .05, .06f));
                    o.Add(Osc(W_SQ, .125f, N(93), 0, .06, .1, .06f));
                    break;
                case "save":
                    { int[] ms = { 74, 81, 86 }; for (int i = 0; i < ms.Length; i++) o.Add(Osc(W_TRI, 0f, N(ms[i]), 0, i * .09, .2, .12f)); }
                    break;
                case "door":
                    o.Add(Osc(W_SQ, .5f, N(50), N(50) * 2, 0, .4, .08f));
                    o.Add(Noise(0, .4, .06f, 6000, 0, 900));
                    break;
                case "charge": o.Add(Osc(W_SQ, .125f, 200, 200 * 4, 0, .5, .07f)); break;
                case "boom":
                    Kick(0, .6f, o);
                    o.Add(Noise(0, .6, .3f, 0, 900));
                    break;
                case "sleep":
                    { int[] ms = { 69, 65, 62, 57 }; for (int i = 0; i < ms.Length; i++) o.Add(Osc(W_TRI, 0f, N(ms[i]), 0, i * .25, .4, .12f)); }
                    break;
                case "step": o.Add(Noise(0, .02, .02f, 6000, 0, 1800)); break;
                case "red":
                    o.Add(Osc(W_SAW, 0f, N(38), 0, 0, .5, .12f, .05));
                    o.Add(Osc(W_SAW, 0f, N(39), 0, 0, .5, .1f, .05));
                    break;
            }
        }
    }

    // ---------------------------------------------------------------------- the synth (one internal MonoBehaviour, same file)
    // Realises the planned notes into PCM inside OnAudioFilterRead using a per-sample cursor so the
    // tempo is exact. Periodic voices use harmonic-summed, peak-normalised wavetables (the pw()
    // band-limited square plus a band-limited saw, limited per pitch to stay under Nyquist);
    // noise voices read the same LCG noise as the web; envelopes are the exact WebAudio ADSR ramps.
    internal class ZothMusicSynth : MonoBehaviour
    {
        internal volatile string track;
        volatile string synthTrack;              // audio-thread-owned target procedural track (null when HD stereo active)
        AudioSource src;
        AudioSource hdSrc;
        AudioClip hdClip;
        internal bool stereoLayerEnabled = true;
        bool usingStereo;
        bool loggedFallback;
        string prevNonFeaturedTrack;
        volatile int flowChain;

        internal bool HasStereoClip { get { return hdClip != null; } }
        internal bool UsingStereo { get { return usingStereo && hdClip != null; } }

        int sr = 48000;
        bool ready;
        double s16 = 0.125;

        long cur;                 // frames rendered since playback start (per-sample cursor)
        double nextStepSample;    // frame at which the next 16th step is planned
        int stepIdx;

        double musicGain;
        const double SfxGain = .8;
        volatile bool ducked, musicOn = true;   // plain bool writes are atomic; read on the audio thread
        double gainK;

        string playing;                          // audio-thread-owned: the track the cursor is stepping
        volatile bool restart;                   // main thread asks the audio thread to reseat the cursor
        readonly ConcurrentQueue<string> sfxQ = new ConcurrentQueue<string>();
        readonly List<ZothMusic.Note> sfxPlan = new List<ZothMusic.Note>(16);

        readonly List<ZothMusic.Note> plan = new List<ZothMusic.Note>(96);

        // ---- voice pool (no per-note allocation on the audio thread) ----
        const int PoolSize = 512;
        readonly Voice[] pool = new Voice[PoolSize];
        int poolCount;

        // ---- wavetables: one per wave type, each the peg() harmonic sum (harmonics 1..31) ----
        // The web's pw(ctx,duty) builds a 32-point periodic wave (k=1..31, re[k]=(2/(k*pi))*sin(k*pi*duty));
        // WebAudio peak-normalises it, so each table here is that same sum, peak-normalised. The pad/saw
        // voices use the native WebAudio sawtooth, reproduced here as the 1/k harmonic sum.
        const int HM = 31;              // harmonics 1..31, exactly as the web's 32-point pw()
        const int TS = 2048;            // table size (power of two)
        const int TM = TS - 1;
        float[][] tabs;                 // one table per wave type
        const int WT_SQ125 = 0, WT_SQ25 = 1, WT_SQ50 = 2, WT_SAW = 3;
        float[] noiseBuf;

        void Awake()
        {
            tabs = new float[4][];
            tabs[WT_SQ125] = BuildTable(HM, .125f);
            tabs[WT_SQ25] = BuildTable(HM, .25f);
            tabs[WT_SQ50] = BuildTable(HM, .5f);
            tabs[WT_SAW] = BuildTable(HM, 0f);
            noiseBuf = new float[sr];
            int s = 7;
            for (int i = 0; i < noiseBuf.Length; i++) { s = (int)((long)s * 16807 % 2147483647); noiseBuf[i] = (s / 2147483647f) * 2f - 1f; }
        }

        static float[] BuildTable(int h, float duty)
        {
            var t = new float[TS];
            double peak = 0;
            for (int i = 0; i < TS; i++)
            {
                double ph = (double)i / TS, acc = 0;
                for (int k = 1; k <= h; k++)
                {
                    double amp = duty > 0 ? (2.0 / (k * Math.PI)) * Math.Sin(k * Math.PI * duty) : (1.0 / k);
                    acc += amp * Math.Sin(2 * Math.PI * k * ph);
                }
                t[i] = (float)acc;
                double a = Math.Abs(acc); if (a > peak) peak = a;
            }
            if (peak > 0) for (int i = 0; i < TS; i++) t[i] = (float)(t[i] / peak);   // WebAudio normalises by peak
            return t;
        }

        internal void Setup(AudioSource source, AudioSource stereoSource, AudioClip stereoClip, bool enableStereoLayer)
        {
            src = source;
            hdSrc = stereoSource;
            hdClip = stereoClip;
            stereoLayerEnabled = enableStereoLayer;

            if (hdSrc != null && hdClip != null)
            {
                hdCitadelClip = Resources.Load<AudioClip>("Audio/worldofzoth_citadel");
                hdSrc.clip = hdClip;
                hdSrc.loop = true;
                hdSrc.volume = 0f;
                Debug.Log(string.Format("[ZothMusic] HD stereo OST ready: {0} ({1}ch {2}Hz {3:F1}s) citadel={4}",
                    ZothMusic.FeaturedResourcePath, hdClip.channels, hdClip.frequency, hdClip.length, hdCitadelClip != null));
            }
            else
            {
                Debug.LogWarning("[ZothMusic] HD stereo OST not found at Resources/" + ZothMusic.FeaturedResourcePath + " — using procedural synth fallback.");
            }

            sr = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            if (noiseBuf == null || noiseBuf.Length != sr)
            {
                noiseBuf = new float[sr];
                int s = 7;
                for (int i = 0; i < noiseBuf.Length; i++) { s = (int)((long)s * 16807 % 2147483647); noiseBuf[i] = (s / 2147483647f) * 2f - 1f; }
            }
            gainK = 1 - Math.Exp(-1.0 / (.08 * sr));
            musicGain = musicOn ? (ducked ? .14 : .55) : 0;
            nextStepSample = 0;

            var clip = AudioClip.Create("zoth_music", sr, 1, sr, false);
            clip.SetData(new float[sr], 0);
            src.clip = clip;
            src.loop = true;
            src.volume = 1f;
            src.Play();
            ready = true;
        }

        AudioClip hdCitadelClip;

        internal void SetTrack(string id, bool force)
        {
            if (id == "cyber_hd") id = ZothMusic.FeaturedTrackId;
            if (id != null && id != ZothMusic.FeaturedTrackId && !ZothMusic.byId.ContainsKey(id)) id = null;   // unknown id stops (web would crash)
            if (track == id && !force) return;
            ApplyRouting(id, force);
        }

        internal void SetStereoLayer(bool enabled)
        {
            stereoLayerEnabled = enabled;
            if (track != null) ApplyRouting(track, false);
        }

        internal bool ToggleFeaturedTrack()
        {
            if (UsingStereo)
            {
                stereoLayerEnabled = false;
                string restore = (track == ZothMusic.FeaturedTrackId && !string.IsNullOrEmpty(prevNonFeaturedTrack))
                    ? prevNonFeaturedTrack
                    : track;
                prevNonFeaturedTrack = null;
                if (restore != null) ApplyRouting(restore, false);
                return false;
            }

            stereoLayerEnabled = true;
            if (hdClip == null || hdSrc == null)
            {
                if (track != null) ApplyRouting(track, false);
                return false;
            }

            if (!string.IsNullOrEmpty(track) && track != ZothMusic.FeaturedTrackId)
                prevNonFeaturedTrack = track;
            ApplyRouting(ZothMusic.FeaturedTrackId, true);
            return true;
        }

        void ApplyRouting(string id, bool force)
        {
            bool explicitStereo = id == ZothMusic.FeaturedTrackId;
            string fallbackSynth = ZothMusic.byId.ContainsKey("synthwave") ? "synthwave" : "hub";

            if (explicitStereo && (hdClip == null || hdSrc == null))
            {
                if (!loggedFallback)
                {
                    loggedFallback = true;
                    Debug.LogWarning("[ZothMusic] Featured stereo WAV unavailable; falling back to procedural track '" + fallbackSynth + "'.");
                }
                id = fallbackSynth;
                explicitStereo = false;
            }

            bool wantStereo = hdClip != null && hdSrc != null && id != null
                && (explicitStereo || (stereoLayerEnabled && ZothMusic.IsFeaturedStereoZone(id)));

            track = id;
            if (wantStereo)
            {
                bool wasStereo = usingStereo;
                usingStereo = true;
                synthTrack = null;
                bool wantCitadel = !explicitStereo && hdCitadelClip != null && (id == "hub" || id == "title" || id == "sanctuary");
                AudioClip targetClip = wantCitadel ? hdCitadelClip : hdClip;
                if (hdSrc.clip != targetClip)
                {
                    hdSrc.clip = targetClip;
                    hdSrc.time = 0f;
                    hdSrc.Play();
                }
                else if (!hdSrc.isPlaying)
                {
                    if (!wasStereo) hdSrc.time = 0f;
                    hdSrc.Play();
                }
                else if (force && explicitStereo && !wasStereo)
                {
                    hdSrc.time = 0f;
                }
            }
            else
            {
                usingStereo = false;
                string procId = id == ZothMusic.FeaturedTrackId ? fallbackSynth : id;
                if (procId != null && !ZothMusic.byId.ContainsKey(procId)) procId = null;
                synthTrack = procId;
                restart = true;   // audio thread reseats the step cursor; gain smoothing makes it click-free
            }
        }

        void Update()
        {
            if (hdSrc == null || hdClip == null) return;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float flowLift = flowChain >= 2 ? Mathf.Clamp01((flowChain - 1) / 4f) * 0.08f : 0f;
            float targetVol = (usingStereo && musicOn && track != null) ? (ducked ? 0.16f : (0.66f + flowLift)) : 0f;

            if (targetVol > 0.001f && !hdSrc.isPlaying)
            {
                hdSrc.UnPause();
                if (!hdSrc.isPlaying) hdSrc.Play();
            }

            float k = 1f - Mathf.Exp(-dt / 0.12f);
            hdSrc.volume = Mathf.Lerp(hdSrc.volume, targetVol, k);

            if (targetVol <= 0.0001f && hdSrc.volume < 0.003f)
            {
                hdSrc.volume = 0f;
                if (hdSrc.isPlaying) hdSrc.Pause();
            }
        }

        internal void SetFlowChain(int chain) { flowChain = chain < 0 ? 0 : chain; }
        internal void SetDuck(bool on) { ducked = on; }
        internal void SetMute(bool on) { musicOn = !on; }

        internal void PlaySfx(string name) { sfxQ.Enqueue(name); }

        // ------------------------------------------------------------------ render
        void OnAudioFilterRead(float[] data, int channels)
        {
            if (!ready || tabs == null) return;

            // Track changes and SFX are handed to the audio thread here, so the voice pool,
            // plan list and step cursor are only ever touched by OnAudioFilterRead.
            string want = synthTrack;
            if (want != playing || restart)
            {
                restart = false; playing = want;
                stepIdx = 0;
                nextStepSample = cur + (long)(.08 * sr);
                if (want != null && ZothMusic.byId.ContainsKey(want)) s16 = 60.0 / ZothMusic.byId[want].bpm / 4;
            }
            string q;
            while (sfxQ.TryDequeue(out q))
            {
                sfxPlan.Clear();
                ZothMusic.PlanSfx(q, sfxPlan);
                for (int i = 0; i < sfxPlan.Count; i++) Spawn(sfxPlan[i], 1);
            }

            int frames = data.Length / channels;
            for (int f = 0; f < frames; f++)
            {
                // plan every 16th whose sample slot we have reached
                while (playing != null && cur >= nextStepSample)
                {
                    plan.Clear();
                    ZothMusic.Plan(playing, stepIdx, flowChain, 0.0, plan);
                    for (int i = 0; i < plan.Count; i++) Spawn(plan[i], 0);
                    stepIdx++;
                    nextStepSample += s16 * sr;
                }

                // master gain smoothing (setTargetAtTime, tau = .08); duck .55 -> .14, mute/stereo -> 0
                double tgt = (musicOn && playing != null) ? (ducked ? .14 : .55) : 0;
                musicGain += (tgt - musicGain) * gainK;

                double mono = 0;
                for (int vi = 0; vi < poolCount; vi++)
                {
                    var v = pool[vi];
                    if (!v.used) continue;
                    double el = (cur - v.startFrame) / (double)sr;
                    double total = v.pad ? v.padD : (v.a + v.d + v.rel);
                    if (el >= total) { v.used = false; v.lastFrame = cur; continue; }

                    double env;
                    if (v.pad)
                    {
                        double rise = v.padD * .3;
                        env = el < rise ? v.vol * (el / rise) : v.vol * (1 - (el - rise) / (v.padD * .7));
                        if (env < 0) env = 0;
                    }
                    else
                    {
                        double fl = Math.Max(v.vol * .02, 1e-4);
                        if (v.a > 0 && el < v.a) env = v.vol * (el / v.a);
                        else
                        {
                            double e2 = el - v.a;
                            if (v.d > 0 && e2 < v.d) env = v.vol * Math.Pow(fl / v.vol, e2 / v.d);
                            else { double e3 = e2 - v.d; env = e3 < v.rel ? fl * (1 - e3 / v.rel) : 0; }
                        }
                    }

                    double freq = v.hz2 > 0 ? v.hz * Math.Pow(v.hz2 / v.hz, Math.Min(el, v.dur) / v.dur) : v.hz;
                    double ph = v.phase, s;
                    if (v.wave == ZothMusic.W_SINE) s = Math.Sin(2 * Math.PI * ph);
                    else if (v.wave == ZothMusic.W_TRI) s = 1 - 4 * Math.Abs(ph - .5);
                    else if (v.wave == ZothMusic.W_NOISE) { int ni = (int)(v.noiseOff + el * sr) % noiseBuf.Length; s = noiseBuf[ni]; }
                    else s = v.tab[(int)(ph * TS) & TM];
                    v.phase += freq / sr; if (v.phase >= 1) v.phase -= Math.Floor(v.phase);

                    double y = s;
                    for (int fi = 0; fi < v.nfilt; fi++)
                    {
                        double yy = v.fb0[fi] * y + v.fb1[fi] * v.fx1[fi] + v.fb2[fi] * v.fx2[fi]
                                    - v.fa1[fi] * v.fy1[fi] - v.fa2[fi] * v.fy2[fi];
                        v.fx2[fi] = v.fx1[fi]; v.fx1[fi] = y; v.fy2[fi] = v.fy1[fi]; v.fy1[fi] = yy; y = yy;
                    }
                    y *= env;
                    mono += y * (v.grp == 1 ? SfxGain : musicGain);
                }

                float sample = (float)SoftClip(mono);
                int b = f * channels;
                for (int c = 0; c < channels; c++) data[b + c] = sample;
                cur++;
            }
        }

        static double SoftClip(double x)
        {
            const double T = 0.8;
            if (x > T) return T + (1 - T) * Math.Tanh((x - T) / (1 - T));
            if (x < -T) return -T - (1 - T) * Math.Tanh((-x - T) / (1 - T));
            return x;
        }

        // ------------------------------------------------------------------ voice spawn
        class Voice
        {
            public bool used;
            public int wave, grp;
            public float[] tab; public double hz, hz2, dur;
            public long startFrame, lastFrame;
            public float vol; public double a, d, rel;
            public bool pad; public double padD;
            // serial biquad chain: WebAudio nz()/pad() stack highpass->bandpass->lowpass; up to 3 taps
            public int nfilt;
            public readonly double[] fb0 = new double[3], fb1 = new double[3], fb2 = new double[3];
            public readonly double[] fa1 = new double[3], fa2 = new double[3];
            public readonly double[] fx1 = new double[3], fx2 = new double[3], fy1 = new double[3], fy2 = new double[3];
            public float noiseOff;
            public double phase;
        }

        void Spawn(ZothMusic.Note n, int grp)
        {
            Voice v = null;
            for (int i = 0; i < PoolSize; i++)
            {
                int idx = (poolCount + i) % PoolSize;
                if (pool[idx] == null) { var nv = new Voice(); pool[idx] = nv; v = nv; break; }
                if (!pool[idx].used) { v = pool[idx]; break; }
            }
            if (v == null) return;   // pool saturated - drop (rare)
            if (poolCount < PoolSize) poolCount++;

            v.used = true; v.grp = grp; v.wave = n.wave;
            v.hz = n.hz; v.hz2 = n.hz2; v.dur = n.dur; v.vol = n.vol;
            v.a = n.a; v.d = n.dur; v.rel = n.rel;
            v.pad = n.pad; v.padD = n.padD;
            v.startFrame = cur + (long)(n.t * sr);
            v.phase = 0; v.noiseOff = 0;
            v.nfilt = 0;

            if (n.wave == ZothMusic.W_SQ)
            {
                int wt = n.duty <= .125f + 1e-6f ? WT_SQ125 : (n.duty <= .25f + 1e-6f ? WT_SQ25 : WT_SQ50);
                v.tab = tabs[wt];
            }
            else if (n.wave == ZothMusic.W_SAW) v.tab = tabs[WT_SAW];

            // WebAudio nz()/pad() chain filters in series: highpass -> bandpass -> lowpass
            if (n.hp > 0) SetBiquad(v, 1, (float)n.hp, 1.0f);
            if (n.bp > 0) SetBiquad(v, 2, (float)n.bp, 1.2f);
            if (n.lp > 0) SetBiquad(v, 0, (float)n.lp, 1.0f);
        }

        // type: 0 lowpass, 1 highpass, 2 bandpass  (RBJ cookbook, matching WebAudio's biquads)
        void SetBiquad(Voice v, int type, float f, float q)
        {
            if (v.nfilt >= 3) return;
            int i = v.nfilt++;
            double w0 = 2 * Math.PI * f / sr, cw = Math.Cos(w0), sw = Math.Sin(w0), alpha = sw / (2 * q);
            double a0 = 1 + alpha, b0, b1, b2;
            if (type == 0) { b0 = (1 - cw) / 2; b1 = 1 - cw; b2 = (1 - cw) / 2; }
            else if (type == 1) { b0 = (1 + cw) / 2; b1 = -(1 + cw); b2 = (1 + cw) / 2; }
            else { b0 = alpha; b1 = 0; b2 = -alpha; }
            v.fb0[i] = b0 / a0; v.fb1[i] = b1 / a0; v.fb2[i] = b2 / a0; v.fa1[i] = -2 * cw / a0; v.fa2[i] = (1 - alpha) / a0;
            v.fx1[i] = 0; v.fx2[i] = 0; v.fy1[i] = 0; v.fy2[i] = 0;
        }
    }
}
