using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Zoth
{
    // Boots the World of Zoth on the headset: hides the tutorial level, stands up the
    // three lattice zones from world.js, and wires the XR player, hands, HUD and ambience.
    public class ZothRuntime : MonoBehaviour
    {
        public static ZothRuntime I;

        public readonly Dictionary<string, ZothZone> zones = new Dictionary<string, ZothZone>();
        public ZothZone current;
        public Transform rig;
        public Transform head;
        public Camera cam;
        public System.Action<ZothZone> ZoneChanged;

        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource ambA, ambB, rain;
        bool ambOnA = true;
        string ambZone = "";

        // the original cast and cutscenes
        GameObject ghost;
        ZothCine cine;
        ZothCineApp cineApp;
        float narrateT;
        bool greeted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("ZothRuntime");
            DontDestroyOnLoad(go);
            go.AddComponent<ZothRuntime>();
        }

        void Awake()
        {
            I = this;
            // Quest 3S Ultra-Crisp Hardware Rendering + Photographic Wet Cyber-Basalt PBR
            Application.targetFrameRate = 90;
            QualitySettings.vSyncCount = 0;
            QualitySettings.antiAliasing = 4;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            try
            {
                UnityEngine.XR.XRSettings.eyeTextureResolutionScale = 1.38f;
                var displays = new System.Collections.Generic.List<UnityEngine.XR.XRDisplaySubsystem>();
                UnityEngine.SubsystemManager.GetSubsystems(displays);
                for (int i = 0; i < displays.Count; i++)
                    if (displays[i] != null) displays[i].foveatedRenderingLevel = 0.65f;
            }
            catch { }

            var bAlb = Resources.Load<Texture2D>("Textures/cyber_asphalt_albedo");
            var bNrm = Resources.Load<Texture2D>("Textures/cyber_asphalt_normal");
            var bOrm = Resources.Load<Texture2D>("Textures/cyber_asphalt_orm");
            if (bAlb != null && bNrm != null && bOrm != null)
            {
                Shader.SetGlobalTexture("_ZothBasaltTex", bAlb);
                Shader.SetGlobalTexture("_ZothBasaltNorm", bNrm);
                Shader.SetGlobalTexture("_ZothBasaltOrm", bOrm);
                Shader.SetGlobalFloat("_ZothHasBasalt", 1f);
            }

            FindRig();
            Quiet();
            // the agents' art layer must exist before the zones are built: BuildAgents
            // gives every NPC a billboard and skips the lattice figure when it has a sheet
            ZothAgentArt.Attach(transform, cam);
            ZothGlyphRain.Attach(transform);
            ZothAtmosphere.Attach(transform);
            ZothRelics.Attach(transform);
            ZothGame.Attach(transform);
            ZothCombat.Attach(transform);
            BuildWorld();

            gameObject.AddComponent<ZothPlayer>();
            gameObject.AddComponent<ZothRig>();

            ambA = MakeSource("ambA", 0.0f, true);
            ambB = MakeSource("ambB", 0.0f, true);
            rain = MakeSource("rain", 0.0f, true);

            // the original score: the same 30 tracks and 24 SFX the web build synthesises
            ZothMusic.Init(transform);
            ZothVoice.Attach(transform);

            if (zones.ContainsKey("hub")) SetZone(zones["hub"], zones["hub"].spawn, zones["hub"].spawnYaw, false);

            SpawnGhost();
            AttachCine();
            StartCoroutine(IntroBoot());

            Debug.LogError(string.Format(
                "[Zoth] runtime up: zones={0} rig='{1}' head='{2}' camera='{3}' listeners={4}",
                zones.Count, rig != null ? rig.name : "NONE", head != null ? head.name : "NONE",
                cam != null ? cam.name : "NONE",
                Object.FindObjectsByType<AudioListener>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length));
        }

        void OnApplicationFocus(bool hasFocus) { AudioListener.pause = !hasFocus; }
        void OnApplicationPause(bool paused) { AudioListener.pause = paused; }

        AudioSource MakeSource(string name, float vol, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.volume = vol;
            s.loop = loop;
            s.spatialBlend = 0f;
            s.playOnAwake = false;
            return s;
        }

        // ---- find the XR rig the scene was repaired with (ZothRigFix) ----
        void FindRig()
        {
            var or = GameObject.Find("XR Origin");
            if (or != null) rig = or.transform;

            var c = Camera.main;
            if (c == null)
            {
                var cams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                for (int i = 0; i < cams.Length; i++)
                    if (c == null || cams[i].stereoTargetEye == StereoTargetEyeMask.Both) c = cams[i];
            }
            cam = c;
            if (cam != null) head = cam.transform;

            if (rig == null && head != null)
            {
                var t = head;
                while (t.parent != null && t.parent.parent != null) t = t.parent;
                rig = t;
            }

            if (rig == null)
            {
                Debug.LogError("[Zoth] no camera/rig in the scene - building a fallback rig (no head tracking)");
                var root = new GameObject("ZothRigRoot");
                var off = new GameObject("Camera Offset");
                off.transform.SetParent(root.transform, false);
                var cgo = new GameObject("Main Camera");
                cgo.transform.SetParent(off.transform, false);
                cgo.transform.localPosition = new Vector3(0f, 1.1176f, 0f);
                cam = cgo.AddComponent<Camera>();
                cgo.AddComponent<AudioListener>();
                try { cgo.tag = "MainCamera"; } catch { }
                rig = root.transform;
                head = cgo.transform;
            }
            if (rig == null) { var root = new GameObject("ZothRigRoot"); rig = root.transform; }

            // never let a wrong-height camera offset break the world scale
            if (head != null && head != rig && head.parent != null)
            {
                var off = head.parent;
                off.localPosition = new Vector3(0f, 0f, 0f);
            }
        }

        // ---- dark Zoth environment, tutorial geometry off ----
        void Quiet()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.black;
            RenderSettings.fog = false;

            if (cam != null)
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = ZothPal.BK;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 1200f;
                cam.stereoTargetEye = StereoTargetEyeMask.Both;
                cam.depth = 0f;
            }

            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            int hidden = 0;
            for (int i = 0; i < roots.Length; i++)
            {
                var go = roots[i];
                if (go == gameObject) continue;
                if (go.name == "XR Origin") continue;
                if (go.name.StartsWith("Zoth")) continue;
                if (head != null && (go.transform == head || head.IsChildOf(go.transform))) continue;
                if (go.activeSelf) { go.SetActive(false); hidden++; }
            }
            Debug.LogError("[Zoth] tutorial roots hidden: " + hidden + " (rig kept: " + (rig != null ? rig.name : "none") + ")");
        }

        void BuildWorld()
        {
            var list = ZothZones.Build();
            for (int i = 0; i < list.Count; i++) zones[list[i].id] = list[i];
            Debug.LogError("[Zoth] BuildWorld registered " + zones.Count + " zones (expected 20)");
            BuildAgents();
            if (ZothCombat.I != null) ZothCombat.I.SpawnAll();
        }

        // ---- the original build's 20 named NPCs, standing where the game's data puts them ----
        void BuildAgents()
        {
            int built = 0, missed = 0;
            for (int i = 0; i < ZothAgents.Count; i++)
            {
                var def = ZothAgents.Roster[i];
                ZothZone z;
                if (string.IsNullOrEmpty(def.zone) || !zones.TryGetValue(def.zone, out z) || z == null || z.root == null)
                { missed++; continue; }
                float g = z.h(def.x, def.z);
                // the web build's NPCs are its own atlas art; the lattice figure is only
                // the fallback for a roster entry that ships no sheet
                if (ZothAgentArt.Has(def.id)) ZothAgentArt.Place(z.root, def, g);
                else ZothAgents.Build(z.root, def, g);
                built++;
            }
            Debug.LogError("[Zoth] agents placed " + built + "/" + ZothAgents.Count + " (unplaced=" + missed + ", art=" + ZothAgentArt.Placed + ")");
        }

        public void RebuildWorld(Vector3 keepLocal, float keepYaw, string keepZone, int theme)
        {
            ZothPal.ThemeIndex = theme;
            var keys = new List<string>(zones.Keys);
            for (int i = 0; i < keys.Count; i++)
                if (zones[keys[i]].root != null) Destroy(zones[keys[i]].root);
            zones.Clear();
            BuildWorld();

            var z = zones.ContainsKey(keepZone) ? zones[keepZone] : zones["hub"];
            SetZone(z, keepLocal, keepYaw, false);
            Debug.LogError("[Zoth] world rebuilt on theme " + ZothPal.ThemeName(theme));
        }

        public void SetZone(ZothZone z, Vector3 localPos, float yawDeg, bool flash)
        {
            if (z == null) return;
            current = z;
            if (rig != null)
            {
                float y = z.h(localPos.x, localPos.z);
                rig.position = z.offset + new Vector3(localPos.x, y, localPos.z);
                rig.rotation = Quaternion.Euler(0f, yawDeg, 0f);
            }
            Ambience(z);
            if (ZothGlyphRain.I != null)
            {
                ZothGlyphRain.I.SetTint(z.rainCol);
                if (rig != null) ZothGlyphRain.Pulse(rig.position, ZothPal.Accent);
            }
            if (ZoneChanged != null) ZoneChanged(z);
            if (flash && ZothPlayer.I != null) ZothPlayer.I.TriggerFlash();
            Debug.LogError("[Zoth] entered '" + z.name + "' (" + z.sub + ") pos=" + localPos);
        }

        // ---- Ghostbyte trails the player; the cine owns the camera and cards while a shot runs ----
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (ghost != null && rig != null) ZothGhostbyte.Follow(ghost, rig.position, dt);
            if (cineApp != null) cineApp.Tick();
        }

        void SpawnGhost()
        {
            Vector3 at = rig != null ? rig.position + new Vector3(0.86f, 1.46f, 0.40f)
                                     : new Vector3(0.86f, 1.46f, 0.40f);
            ghost = ZothGhostbyte.Spawn(gameObject, at);
        }

        void AttachCine()
        {
            cineApp = new ZothCineApp(this);
            cine = ZothCine.Attach(gameObject, cam, cineApp);
            cineApp.Bind(cine);
        }

        // the original boot order: title bed, then the intro cutscene over the real hub
        IEnumerator IntroBoot()
        {
            yield return null;                     // let the rig, hands, deck and agents finish Start()
            ZothMusic.Play("title", true);
            if (cine != null) cine.Play("intro");
            Debug.LogError("[Zoth] intro cine started ghost=" + (ghost != null) + " cine=" + (cine != null));
        }

        // the companion narrates its academy a chapter at a time as the player crosses zones
        void Narrate(ZothZone z)
        {
            if (cine != null && cine.Playing) return;
            if (ZothGhostbyte.IsSpeaking) return;
            if (narrateT < 8f) return;
            narrateT = 0f;
            ZothGhostbyte.NextChapter();
            Debug.LogError("[Zoth] ghostbyte chapter: " + ZothGhostbyte.CurrentLine);
        }

        // ---- clean per-zone soundtrack only (static white-noise rain & buzzy drone removed) ----
        void Ambience(ZothZone z)
        {
            if (ambZone == z.id) return;
            ambZone = z.id;

            // Keep legacy ambience sources silent so there is zero background static hiss
            if (ambA != null && ambA.isPlaying) ambA.Stop();
            if (ambB != null && ambB.isPlaying) ambB.Stop();
            if (rain != null && rain.isPlaying) rain.Stop();

            // Play the zone's clean synthesized music track
            if (cine == null || !cine.Playing) ZothMusic.Play(TrackFor(z.id));
        }

        static string TrackFor(string zoneId)
        {
            if (!string.IsNullOrEmpty(zoneId) && ZothMusic.byId.ContainsKey(zoneId)) return zoneId;
            return "hub";
        }

        IEnumerator Fade(AudioSource from, AudioSource to, float dur, float peak)
        {
            float t = 0f;
            float f0 = from != null ? from.volume : 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float k = Mathf.Clamp01(t / dur);
                if (to != null) to.volume = peak * k;
                if (from != null) from.volume = f0 * (1f - k);
                yield return null;
            }
            if (from != null) { from.volume = 0f; from.Stop(); }
        }

        AudioClip Drone(float baseHz, bool hostile)
        {
            string key = "drone" + baseHz + (hostile ? "h" : "");
            AudioClip have;
            if (clips.TryGetValue(key, out have)) return have;

            int sr = 44100, n = sr * 8;
            var d = new float[n];
            var r = new System.Random((int)(baseHz * 977f) + (hostile ? 7 : 1));
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float am = 0.62f + 0.38f * Mathf.Sin(t * 0.26f * Mathf.PI);
                float v = Mathf.Sin(t * baseHz * Mathf.PI * 2f) * 0.5f
                        + Mathf.Sin(t * baseHz * 1.5f * Mathf.PI * 2f) * 0.22f
                        + Mathf.Sin(t * baseHz * 2.01f * Mathf.PI * 2f) * 0.12f;
                if (hostile) v += Mathf.Sin(t * baseHz * 1.06f * Mathf.PI * 2f) * 0.2f * Mathf.Sin(t * 0.7f);
                float noise = (float)(r.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.004f;
                d[i] = (v + lp * 1.2f) * am * 0.22f;
            }
            int fade = sr / 2;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                d[i] = d[i] * k + d[n - fade + i] * (1f - k);
            }

            var clip = AudioClip.Create(key, n, 1, sr, false);
            clip.SetData(d, 0);
            clips[key] = clip;
            return clip;
        }

        AudioClip Noise(float bright)
        {
            string key = "noise" + bright;
            AudioClip have;
            if (clips.TryGetValue(key, out have)) return have;

            int sr = 44100, n = sr * 6;
            var d = new float[n];
            var r = new System.Random(4242);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float noise = (float)(r.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * (0.02f + 0.2f * bright);
                d[i] = lp * 2.2f;
            }
            int fade = sr;
            for (int i = 0; i < fade; i++)
            {
                float k = i / (float)fade;
                d[i] = d[i] * k + d[n - fade + i] * (1f - k);
            }
            var clip = AudioClip.Create(key, n, 1, sr, false);
            clip.SetData(d, 0);
            clips[key] = clip;
            return clip;
        }

        public AudioClip Sfx(string name)
        {
            AudioClip have;
            if (clips.TryGetValue("sfx" + name, out have)) return have;

            int sr = 44100;
            if (name == "step")
            {
                int n = (int)(sr * 0.16f);
                var d = new float[n];
                var r = new System.Random(909);
                float lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float k = i / (float)n;
                    float noise = (float)(r.NextDouble() * 2.0 - 1.0);
                    lp += (noise - lp) * 0.12f;
                    d[i] = (lp * 0.8f + Mathf.Sin(i / (float)sr * 120f * Mathf.PI * 2f) * 0.25f) * Mathf.Exp(-9f * k) * 0.5f;
                }
                var c = AudioClip.Create("sfxstep", n, 1, sr, false);
                c.SetData(d, 0);
                clips["sfxstep"] = c;
                return c;
            }

            if (name == "jump")
            {
                int n = (int)(sr * 0.22f);
                var d = new float[n];
                for (int i = 0; i < n; i++)
                {
                    float k = i / (float)n, t = i / (float)sr;
                    d[i] = Mathf.Sin(t * (320f + 420f * k) * Mathf.PI * 2f) * Mathf.Exp(-6f * k) * 0.35f;
                }
                var c = AudioClip.Create("sfxjump", n, 1, sr, false);
                c.SetData(d, 0);
                clips["sfxjump"] = c;
                return c;
            }

            // teleport whoosh
            {
                int n = (int)(sr * 1.1f);
                var d = new float[n];
                var r = new System.Random(77);
                float lp = 0f;
                for (int i = 0; i < n; i++)
                {
                    float k = i / (float)n, t = i / (float)sr;
                    float noise = (float)(r.NextDouble() * 2.0 - 1.0);
                    lp += (noise - lp) * 0.05f;
                    float sweep = Mathf.Sin(t * (1400f - 1200f * k) * Mathf.PI * 2f);
                    d[i] = (sweep * 0.3f + lp * 1.6f) * Mathf.Sin(Mathf.PI * k) * 0.5f;
                }
                var c = AudioClip.Create("sfxgate", n, 1, sr, false);
                c.SetData(d, 0);
                clips["sfxgate"] = c;
                return c;
            }
        }

        public static AudioSource Play2D(AudioClip clip, float vol)
        {
            if (I == null || clip == null) return null;
            var go = new GameObject("sfx");
            go.transform.SetParent(I.transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip;
            s.volume = vol;
            s.spatialBlend = 0f;
            s.Play();
            Destroy(go, clip.length + 0.2f);
            return s;
        }
    }
}
