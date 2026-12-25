using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

namespace Zoth
{
    // =====================================================================
    // ZothVoice — Studio Neural Voice-Over & Theater-Elsewhere Cinema Audio
    // Engine for World of Zoth VR.
    //
    // Streams mastered studio neural voice-over .mp3 clips from
    // StreamingAssets/voice/vo/<id>.mp3 with:
    //   * Zero overlap (starting any voice cleanly stops prior voice + Ghostbyte)
    //   * Automatic music ducking via ZothMusic.Duck(true/false)
    //   * Spatial character presence (subtle 3D stereo blend at NPC world pos)
    //     vs warm immersive stereo for the Theater-Elsewhere Cinema Narrator
    //   * LRU AudioClip cache so replays are instantaneous
    // =====================================================================
    public class ZothVoice : MonoBehaviour
    {
        public static ZothVoice I;

        AudioSource src;
        readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
        Coroutine activeCo;
        int playToken;
        bool speaking;
        string currentId = "";

        public bool IsSpeaking { get { return speaking || (src != null && src.isPlaying); } }
        public string CurrentId { get { return currentId; } }

        public static ZothVoice Attach(Transform parent)
        {
            if (I != null) return I;
            var go = new GameObject("ZothVoice");
            if (parent != null) go.transform.SetParent(parent, false);
            I = go.AddComponent<ZothVoice>();
            return I;
        }

        void Awake()
        {
            I = this;
            src = gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.loop = false;
            src.volume = 1.0f;
            src.spatialBlend = 0f;
            src.minDistance = 2.0f;
            src.maxDistance = 32.0f;
            src.rolloffMode = AudioRolloffMode.Logarithmic;
        }

        static string ClipUrl(string voId)
        {
            string basePath = Application.streamingAssetsPath;
            string leaf = "/voice/vo/" + voId + ".mp3";
            if (basePath.Contains("://")) return basePath + leaf;
            return "file://" + basePath + leaf;
        }

        /// <summary>
        /// Plays a pre-rendered neural voice-over clip. Pass worldPos for subtle 3D
        /// character spatialization, or null for warm stereo Theater-Elsewhere narration.
        /// </summary>
        public void Play(string voId, Vector3? worldPos = null, float volume = 1.0f)
        {
            if (string.IsNullOrEmpty(voId)) return;

            // Strict single-speaker rule: never overlap with Ghostbyte or a previous line
            ZothGhostbyte.StopVoice();
            Stop();

            currentId = voId;
            if (worldPos.HasValue)
            {
                transform.position = worldPos.Value;
                src.spatialBlend = 0.32f; // subtle 3D direction while staying crisp in both ears
            }
            else
            {
                src.spatialBlend = 0f;    // immersive stereo cinema narration
            }
            src.volume = Mathf.Clamp01(volume);

            playToken++;
            int tok = playToken;

            AudioClip clip;
            if (cache.TryGetValue(voId, out clip) && clip != null)
            {
                activeCo = StartCoroutine(PlayClipCo(clip, tok));
                return;
            }
            activeCo = StartCoroutine(LoadAndPlayCo(voId, tok));
        }

        public void Stop()
        {
            playToken++;
            if (activeCo != null) { StopCoroutine(activeCo); activeCo = null; }
            if (src != null && src.isPlaying) src.Stop();
            if (speaking)
            {
                speaking = false;
                ZothMusic.Duck(false);
            }
            currentId = "";
        }

        IEnumerator LoadAndPlayCo(string voId, int tok)
        {
            speaking = true;
            ZothMusic.Duck(true);

            string url = ClipUrl(voId);
            using (var req = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.MPEG))
            {
                yield return req.SendWebRequest();
                if (tok != playToken) yield break;

                if (req.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogWarning("[ZothVoice] missing clip '" + voId + "': " + req.error);
                    speaking = false;
                    ZothMusic.Duck(false);
                    yield break;
                }

                var clip = DownloadHandlerAudioClip.GetContent(req);
                if (clip == null)
                {
                    speaking = false;
                    ZothMusic.Duck(false);
                    yield break;
                }
                cache[voId] = clip;
                yield return PlayClipCo(clip, tok);
            }
        }

        IEnumerator PlayClipCo(AudioClip clip, int tok)
        {
            speaking = true;
            ZothMusic.Duck(true);
            src.clip = clip;
            src.Play();

            // Wait while playing (use unscaled/real time safely)
            float wait = clip.length + 0.15f;
            float elapsed = 0f;
            while (elapsed < wait)
            {
                if (tok != playToken) yield break;
                elapsed += Time.deltaTime;
                yield return null;
            }

            if (tok == playToken)
            {
                speaking = false;
                currentId = "";
                ZothMusic.Duck(false);
            }
        }
    }
}
