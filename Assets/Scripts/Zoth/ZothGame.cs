using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.XR;

namespace Zoth
{
    // =====================================================================
    // ZothGame — Full 1:1 World of Zoth Story Campaign Engine, Branching
    // VR Dialogue Trees (verbatim from src/data.js), Inventory/Shop/Fast-
    // Travel, Act Cutscene Triggers, and A*/BFS Obstacle-Avoiding Golden
    // 3D Mission Trail + Beacon Spire (matching src/hud3.js & woz_v04_trail).
    // =====================================================================
    public class ZothGame : MonoBehaviour
    {
        public static ZothGame I;

        // ---- Player RPG stats (data.js PARTY_BASE.me + GROW + v9.0 Skill Points) ----
        public int level = 1;
        public int xp = 0;
        public int bits = 20;
        public int maxHp = 60;
        public int hp = 60;
        public int atk = 9;
        public int def = 3;
        public int skillPoints = 2;
        public int bonusAtk = 0;
        public int bonusDef = 0;
        public int bonusHp = 0;
        public int bonusEn = 0;

        const string SavePrefix = "ZothRPG_v9_";

        // Inventory & story key items
        public int patchKits = 2;
        public bool hasLantern = false;
        public bool hasRuneblade = false;
        public bool hasKeycapRing = false;
        public bool hasHoodV2 = false;
        public bool shibaGifted = false;
        public bool quorumUnlocked = false;

        // Active combat buffs
        public float firewallT = 0f;
        public float overclockT = 0f;

        // Recruited party crew (up to 3 allies synced with 1nc0gn30)
        public readonly List<string> crew = new List<string>();

        // ---- Main Story + Side Quest State (exact data.js QUESTS & MARK) ----
        public int q1 = 0;  // faces, not voices: 0 Vigil, 1 North Drone, 2 Report Vigil, 3 Nexus, 4 Done
        public int q2 = -1; // foxfire: 0 Kitsune, 1 Embers 0/3, 2 Return Kitsune, 3 Nexus, 4 Done
        public int q3 = -1; // mirror, mirror: 0 03ng0cn1, 1 Aquila, 2 Nexus, 3 Done
        public int q4 = -1; // chorus: 0 Draco, 1 Pylons 0/3, 2 RELAY 4, 3 Done
        public int k1 = -1; // side: rusted runeblade: 0 defeat Rusted Sentinel, 1 return to Kai, 2 Done
        public int embers = 0;
        public int pylons = 0;
        public int kills = 0;

        // Cutscenes & environmental narrations already played (never repeat/spam)
        readonly HashSet<string> playedCines = new HashSet<string>();
        readonly HashSet<string> playedEnvVo = new HashSet<string>();
        public bool copyIntroPlayed = false;
        public bool coreIntroPlayed = false;

        public string ActiveQuestTitle { get; private set; } = "ACT I · FACES, NOT VOICES";
        public string ActiveQuestStep { get; private set; } = "> Talk to Vigil at the relay in the plaza.";
        public string MarkerZone { get; private set; } = "hub";
        public Vector3 MarkerLocal { get; private set; } = new Vector3(4f, 0f, 7f);
        public bool HasMarker { get; private set; } = true;

        public int StateVersion { get; private set; } = 1;
        public bool IsDialogueOpen { get { return dlgOpen; } }

        // ---- Branching Dialogue Graph Node ----
        public class Choice
        {
            public string label;
            public string nextNode;
            public Action onPick;
            public Choice(string l, string n, Action a = null) { label = l; nextNode = n; onPick = a; }
        }

        public class Node
        {
            public string spk;
            public string text;
            public string vo;
            public string nextNode;
            public Action onDone;
            public Choice[] choices;
        }

        readonly Dictionary<string, Node> dlgNodes = new Dictionary<string, Node>();
        string curNodeId;
        int choiceSel;
        bool dlgOpen;
        float dlgCooldown;
        bool openingHookShown;

        // ---- Diegetic VR Dialogue Panel v8.0 (Large Crisp SDF + AAA Portrait + Laser-Clickable Choice Cards) ----
        GameObject panelRoot;
        MeshRenderer portraitMr;
        Material portraitMat;
        Material panelBorderMat;
        TextMeshPro spkText, roleText, bodyText, hintText;
        ZothUI.UiButton[] choiceBtns;
        ZothUI.UiButton nextBtn;
        LineRenderer dlgLaser;
        Transform dlgCursor;
        int hoverChoice = -1;
        bool hoverNext = false;
        const float DlgW = 1.96f;
        const float DlgH = 1.12f;

        // ---- Obstacle-Avoiding Golden 3D Story Trail + Vertical Quest Beacon ----
        LineRenderer questTrail;
        Transform questBeacon;
        readonly List<Vector3> pathPts = new List<Vector3>(64);
        float pathRebuildT;
        Vector3 lastPathFrom, lastPathTo;
        string lastPathZone;

        InputDevice dl, dr;
        float devT = -10f;
        bool prevTrig, prevA, prevB, prevY, prevStickMove;

        static readonly StringBuilder sbWrap = new StringBuilder(384);

        public static ZothGame Attach(Transform parent)
        {
            if (I != null) return I;
            var go = new GameObject("ZothGame");
            if (parent != null) go.transform.SetParent(parent, false);
            I = go.AddComponent<ZothGame>();
            return I;
        }

        void Awake()
        {
            I = this;
            LoadProgress();
            RefreshQuest();
            BuildQuestTrail();
        }

        void Start()
        {
            if (ZothRuntime.I != null)
                ZothRuntime.I.ZoneChanged += OnZoneEntered;
        }

        void OnZoneEntered(ZothZone z)
        {
            if (z == null) return;
            pathRebuildT = 0f;
            // Don't interrupt a running cutscene
            if (ZothCine.I != null && ZothCine.I.Playing) return;

            // Play each act transition cutscene the first time you arrive in its signature district
            if (z.id == "relay" && !playedCines.Contains("act2")) { playedCines.Add("act2"); if (ZothCine.I != null) ZothCine.I.Play("act2"); return; }
            if (z.id == "fiber" && !playedCines.Contains("act3")) { playedCines.Add("act3"); if (ZothCine.I != null) ZothCine.I.Play("act3"); return; }
            if ((z.id == "foundry" || z.id == "mirrors") && !playedCines.Contains("act4")) { playedCines.Add("act4"); if (ZothCine.I != null) ZothCine.I.Play("act4"); return; }
            if ((z.id == "skyline" || z.id == "deep") && !playedCines.Contains("act5")) { playedCines.Add("act5"); if (ZothCine.I != null) ZothCine.I.Play("act5"); return; }

            // First-visit Theater-Elsewhere spatial vignette for quiet exploration arrival (once per zone)
            if (!dlgOpen && ZothVoice.I != null && !ZothVoice.I.IsSpeaking)
            {
                if (z.id == "forest" && playedEnvVo.Add("forest")) ZothVoice.I.Play("env_forest", null, 0.95f);
                else if (z.id == "mirrors" && playedEnvVo.Add("mirrors")) ZothVoice.I.Play("env_mirrors", null, 0.95f);
            }
        }

        public int XpToNext { get { return level * 25; } }

        public float EffectiveAtk
        {
            get
            {
                float a = atk + bonusAtk + (hasKeycapRing ? 3 : 0);
                if (overclockT > 0f) a *= 1.4f;
                a *= 1f + crew.Count * 0.16f;
                return a;
            }
        }

        public int EffectiveDef { get { return def + bonusDef + (hasHoodV2 ? 2 : 0); } }

        public bool SpendSkillPoint(string stat)
        {
            if (skillPoints <= 0) return false;
            if (stat == "atk") bonusAtk += 2;
            else if (stat == "def") bonusDef += 1;
            else if (stat == "hp") { bonusHp += 15; maxHp += 15; hp = Mathf.Min(maxHp, hp + 15); }
            else if (stat == "en") { bonusEn += 10; }
            else return false;

            skillPoints--;
            if (ZothRuntime.I != null) ZothRuntime.Play2D(ZothRuntime.I.Sfx("level"), 0.30f);
            if (ZothRig.I != null) ZothRig.I.FlashAbility("UPGRADED " + stat.ToUpperInvariant() + "! (" + skillPoints + " PTS LEFT)", 2.2f);
            StateVersion++;
            SaveProgress();
            return true;
        }

        public void SaveProgress()
        {
            PlayerPrefs.SetInt(SavePrefix + "has", 1);
            PlayerPrefs.SetInt(SavePrefix + "lv", level);
            PlayerPrefs.SetInt(SavePrefix + "xp", xp);
            PlayerPrefs.SetInt(SavePrefix + "bits", bits);
            PlayerPrefs.SetInt(SavePrefix + "maxHp", maxHp);
            PlayerPrefs.SetInt(SavePrefix + "hp", hp);
            PlayerPrefs.SetInt(SavePrefix + "atk", atk);
            PlayerPrefs.SetInt(SavePrefix + "def", def);
            PlayerPrefs.SetInt(SavePrefix + "sp", skillPoints);
            PlayerPrefs.SetInt(SavePrefix + "bAtk", bonusAtk);
            PlayerPrefs.SetInt(SavePrefix + "bDef", bonusDef);
            PlayerPrefs.SetInt(SavePrefix + "bHp", bonusHp);
            PlayerPrefs.SetInt(SavePrefix + "bEn", bonusEn);
            PlayerPrefs.SetInt(SavePrefix + "kits", patchKits);
            PlayerPrefs.SetInt(SavePrefix + "lantern", hasLantern ? 1 : 0);
            PlayerPrefs.SetInt(SavePrefix + "blade", hasRuneblade ? 1 : 0);
            PlayerPrefs.SetInt(SavePrefix + "ring", hasKeycapRing ? 1 : 0);
            PlayerPrefs.SetInt(SavePrefix + "hood", hasHoodV2 ? 1 : 0);
            PlayerPrefs.SetInt(SavePrefix + "shiba", shibaGifted ? 1 : 0);
            PlayerPrefs.SetInt(SavePrefix + "quorum", quorumUnlocked ? 1 : 0);
            PlayerPrefs.SetInt(SavePrefix + "q1", q1);
            PlayerPrefs.SetInt(SavePrefix + "q2", q2);
            PlayerPrefs.SetInt(SavePrefix + "q3", q3);
            PlayerPrefs.SetInt(SavePrefix + "q4", q4);
            PlayerPrefs.SetInt(SavePrefix + "k1", k1);
            PlayerPrefs.SetInt(SavePrefix + "embers", embers);
            PlayerPrefs.SetInt(SavePrefix + "pylons", pylons);
            PlayerPrefs.SetInt(SavePrefix + "kills", kills);
            PlayerPrefs.SetInt(SavePrefix + "copyIntro", copyIntroPlayed ? 1 : 0);
            PlayerPrefs.SetInt(SavePrefix + "coreIntro", coreIntroPlayed ? 1 : 0);
            PlayerPrefs.SetString(SavePrefix + "crew", string.Join(",", crew.ToArray()));
            PlayerPrefs.Save();
        }

        public void LoadProgress()
        {
            if (PlayerPrefs.GetInt(SavePrefix + "has", 0) == 0) return;
            level = Mathf.Max(1, PlayerPrefs.GetInt(SavePrefix + "lv", 1));
            xp = Mathf.Max(0, PlayerPrefs.GetInt(SavePrefix + "xp", 0));
            bits = Mathf.Max(0, PlayerPrefs.GetInt(SavePrefix + "bits", 20));
            maxHp = Mathf.Max(60, PlayerPrefs.GetInt(SavePrefix + "maxHp", 60));
            hp = Mathf.Clamp(PlayerPrefs.GetInt(SavePrefix + "hp", maxHp), 1, maxHp);
            atk = Mathf.Max(9, PlayerPrefs.GetInt(SavePrefix + "atk", 9));
            def = Mathf.Max(3, PlayerPrefs.GetInt(SavePrefix + "def", 3));
            skillPoints = Mathf.Max(0, PlayerPrefs.GetInt(SavePrefix + "sp", 2));
            bonusAtk = Mathf.Max(0, PlayerPrefs.GetInt(SavePrefix + "bAtk", 0));
            bonusDef = Mathf.Max(0, PlayerPrefs.GetInt(SavePrefix + "bDef", 0));
            bonusHp = Mathf.Max(0, PlayerPrefs.GetInt(SavePrefix + "bHp", 0));
            bonusEn = Mathf.Max(0, PlayerPrefs.GetInt(SavePrefix + "bEn", 0));
            patchKits = Mathf.Max(0, PlayerPrefs.GetInt(SavePrefix + "kits", 2));
            hasLantern = PlayerPrefs.GetInt(SavePrefix + "lantern", 0) != 0;
            hasRuneblade = PlayerPrefs.GetInt(SavePrefix + "blade", 0) != 0;
            hasKeycapRing = PlayerPrefs.GetInt(SavePrefix + "ring", 0) != 0;
            hasHoodV2 = PlayerPrefs.GetInt(SavePrefix + "hood", 0) != 0;
            shibaGifted = PlayerPrefs.GetInt(SavePrefix + "shiba", 0) != 0;
            quorumUnlocked = PlayerPrefs.GetInt(SavePrefix + "quorum", 0) != 0;
            q1 = PlayerPrefs.GetInt(SavePrefix + "q1", 0);
            q2 = PlayerPrefs.GetInt(SavePrefix + "q2", -1);
            q3 = PlayerPrefs.GetInt(SavePrefix + "q3", -1);
            q4 = PlayerPrefs.GetInt(SavePrefix + "q4", -1);
            k1 = PlayerPrefs.GetInt(SavePrefix + "k1", -1);
            embers = PlayerPrefs.GetInt(SavePrefix + "embers", 0);
            pylons = PlayerPrefs.GetInt(SavePrefix + "pylons", 0);
            kills = PlayerPrefs.GetInt(SavePrefix + "kills", 0);
            copyIntroPlayed = PlayerPrefs.GetInt(SavePrefix + "copyIntro", 0) != 0;
            coreIntroPlayed = PlayerPrefs.GetInt(SavePrefix + "coreIntro", 0) != 0;
            crew.Clear();
            string cs = PlayerPrefs.GetString(SavePrefix + "crew", "");
            if (!string.IsNullOrEmpty(cs))
            {
                string[] parts = cs.Split(',');
                for (int i = 0; i < parts.Length && crew.Count < 3; i++)
                    if (!string.IsNullOrEmpty(parts[i]) && !InCrew(parts[i])) crew.Add(parts[i]);
            }
            Debug.LogError("[Zoth] RPG save loaded: Lv" + level + " bits=" + bits + " sp=" + skillPoints + " crew=" + crew.Count);
        }

        public void ResetProgress()
        {
            level = 1; xp = 0; bits = 20; maxHp = 60; hp = 60; atk = 9; def = 3;
            skillPoints = 2; bonusAtk = 0; bonusDef = 0; bonusHp = 0; bonusEn = 0;
            patchKits = 2;
            hasLantern = hasRuneblade = hasKeycapRing = hasHoodV2 = shibaGifted = quorumUnlocked = false;
            q1 = 0; q2 = -1; q3 = -1; q4 = -1; k1 = -1;
            embers = 0; pylons = 0; kills = 0;
            copyIntroPlayed = coreIntroPlayed = false;
            crew.Clear();
            PlayerPrefs.SetInt(SavePrefix + "has", 0);
            PlayerPrefs.Save();
            RefreshQuest();
            if (ZothRig.I != null) ZothRig.I.FlashAbility("RPG SAVE RESET — NEW JOURNEY", 2.8f);
        }

        public void AddReward(int gainXp, int gainBits)
        {
            xp += gainXp;
            bits += gainBits;
            kills++;
            while (xp >= XpToNext)
            {
                xp -= XpToNext;
                level++;
                maxHp += 9;
                hp = maxHp;
                atk += 2;
                def += 1;
                skillPoints += 2;
                if (ZothRuntime.I != null) ZothRuntime.Play2D(ZothRuntime.I.Sfx("level"), 0.35f);
                if (ZothRig.I != null) ZothRig.I.FlashAbility("LEVEL UP! Lv" + level + " (+2 SKILL PTS IN RPG MENU)", 3.4f);
                if (ZothRuntime.I != null && ZothRuntime.I.head != null)
                    ZothGlyphRain.Pulse(ZothRuntime.I.head.position, ZothPal.CORE);
            }
            StateVersion++;
            SaveProgress();
        }

        public void Heal(int amount)
        {
            hp = Mathf.Min(maxHp, hp + amount);
            StateVersion++;
        }

        public bool UsePatchKit()
        {
            if (patchKits <= 0 || hp >= maxHp) return false;
            patchKits--;
            Heal(35);
            if (ZothRig.I != null) ZothRig.I.FlashAbility("PATCH.KIT +35 HP (" + patchKits + " left)", 2.2f);
            if (ZothRuntime.I != null && ZothRuntime.I.head != null)
                ZothGlyphRain.Pulse(ZothRuntime.I.head.position, ZothPal.CORE);
            SaveProgress();
            return true;
        }

        public void TakeDamage(int rawDmg)
        {
            int dmg = Mathf.Max(1, rawDmg - EffectiveDef);
            if (firewallT > 0f) dmg = Mathf.Max(1, dmg / 2);
            hp = Mathf.Max(0, hp - dmg);
            if (ZothPlayer.I != null) ZothPlayer.I.TriggerFlash();
            if (ZothRuntime.I != null && ZothRuntime.I.head != null)
                ZothGlyphRain.Pulse(ZothRuntime.I.head.position, ZothPal.RED);

            if (hp <= 0)
            {
                hp = maxHp;
                if (ZothRig.I != null) ZothRig.I.FlashAbility("REBOOTED — FULL HP RESTORED", 2.5f);
            }
            StateVersion++;
        }

        public bool InCrew(string id)
        {
            for (int i = 0; i < crew.Count; i++) if (crew[i] == id) return true;
            return false;
        }

        public void Recruit(string agentId)
        {
            if (string.IsNullOrEmpty(agentId) || InCrew(agentId)) return;
            if (crew.Count >= 3) crew.RemoveAt(0);
            crew.Add(agentId);
            if (ZothRig.I != null)
                ZothRig.I.FlashAbility(ZothCine.LabelOf(agentId) + " joined your crew!", 3.0f);
            StateVersion++;
            SaveProgress();
        }

        public void OnEnemyDefeated(string enemyType, string tag)
        {
            if (tag == "tut" && q1 == 1)
            {
                q1 = 2;
                RefreshQuest();
                if (ZothRig.I != null) ZothRig.I.FlashAbility("North drone cleared! Report back to Vigil.", 3.2f);
            }
            else if (tag == "ember" && q2 == 1)
            {
                embers = Mathf.Min(3, embers + 1);
                if (embers >= 3) q2 = 2;
                RefreshQuest();
                if (ZothRig.I != null) ZothRig.I.FlashAbility("Signal ember collected (" + embers + "/3)", 2.8f);
            }
            else if (tag == "rust" && k1 == 0)
            {
                hasRuneblade = true;
                k1 = 1;
                RefreshQuest();
                if (ZothRig.I != null) ZothRig.I.FlashAbility("Recovered Kai's Runeblade! Return to Kai.", 3.2f);
            }
            else if (enemyType == "copy" && q3 <= 0)
            {
                if (q1 < 4) q1 = 4;
                if (q2 < 4) q2 = 4;
                q3 = 1;
                RefreshQuest();
                OpenStoryScript("copy_2");
            }
            else if (enemyType == "node" && q4 <= 1)
            {
                if (q1 < 4) q1 = 4; if (q2 < 4) q2 = 4; if (q3 < 3) q3 = 3;
                if (q4 < 1) q4 = 1;
                pylons = Mathf.Min(3, pylons + 1);
                if (pylons >= 3) q4 = 2;
                RefreshQuest();
                if (ZothRig.I != null) ZothRig.I.FlashAbility("Voice pylon severed (" + pylons + "/3) — One less voice.", 2.8f);
            }
            else if (enemyType == "relay4" && q4 <= 2)
            {
                q4 = 3;
                RefreshQuest();
                OpenStoryScript("end_1");
            }
            StateVersion++;
        }

        public void RefreshQuest()
        {
            HasMarker = true;
            if (q1 < 4)
            {
                ActiveQuestTitle = "ACT I · FACES, NOT VOICES";
                if (q1 == 0) { ActiveQuestStep = "> Talk to Vigil at the relay in the plaza."; MarkerZone = "hub"; MarkerLocal = new Vector3(4f, 0f, 7f); }
                else if (q1 == 1) { ActiveQuestStep = "> A drone slipped in. Find it on the north street."; MarkerZone = "hub"; MarkerLocal = new Vector3(0f, 0f, -34f); }
                else if (q1 == 2) { ActiveQuestStep = "> Report back to Vigil."; MarkerZone = "hub"; MarkerLocal = new Vector3(4f, 0f, 7f); }
                else { ActiveQuestStep = "> Talk to Nexus by the gold terminal."; MarkerZone = "hub"; MarkerLocal = new Vector3(-6f, 0f, 5f); }
            }
            else if (q2 < 4)
            {
                ActiveQuestTitle = "ACT I · FOXFIRE";
                if (q2 <= 0) { ActiveQuestStep = "> Find Kitsune in Rest Woods (west gate)."; MarkerZone = "forest"; MarkerLocal = new Vector3(-22f, 0f, -14f); }
                else if (q2 == 1) { ActiveQuestStep = "> Collect signal embers from drone nests (" + embers + "/3)."; MarkerZone = "forest"; MarkerLocal = embers == 0 ? new Vector3(22f, 0f, 32f) : (embers == 1 ? new Vector3(-36f, 0f, 2f) : new Vector3(6f, 0f, -36f)); }
                else if (q2 == 2) { ActiveQuestStep = "> Bring the 3 embers back to Kitsune."; MarkerZone = "forest"; MarkerLocal = new Vector3(-22f, 0f, -14f); }
                else { ActiveQuestStep = "> Show Nexus the Foxfire Lantern in the plaza."; MarkerZone = "hub"; MarkerLocal = new Vector3(-6f, 0f, 5f); }
            }
            else if (q3 < 3)
            {
                ActiveQuestTitle = "ACT II · MIRROR, MIRROR";
                if (q3 <= 0) { ActiveQuestStep = "> Face the red copy 03ng0cn1 at the east gate."; MarkerZone = "hub"; MarkerLocal = new Vector3(40f, 0f, 0f); }
                else if (q3 == 1) { ActiveQuestStep = "> Ask Aquila to open the east gate."; MarkerZone = "hub"; MarkerLocal = new Vector3(36f, 0f, 5f); }
                else { ActiveQuestStep = "> Tell Nexus the east gate is open."; MarkerZone = "hub"; MarkerLocal = new Vector3(-6f, 0f, 5f); }
            }
            else if (q4 < 3)
            {
                ActiveQuestTitle = "ACT II · CHORUS";
                if (q4 <= 0) { ActiveQuestStep = "> Enter The Hollow (east gate). Talk to Draco."; MarkerZone = "relay"; MarkerLocal = new Vector3(-34f, 0f, 3f); }
                else if (q4 == 1) { ActiveQuestStep = "> Cut the three voice pylons (" + pylons + "/3)."; MarkerZone = "relay"; MarkerLocal = pylons == 0 ? new Vector3(6f, 0f, -12f) : (pylons == 1 ? new Vector3(14f, 0f, 16f) : new Vector3(20f, 0f, -20f)); }
                else { ActiveQuestStep = "> Reach RELAY 4 at the core. Trust faces, not voices."; MarkerZone = "relay"; MarkerLocal = new Vector3(26f, 0f, 0f); }
            }
            else
            {
                ActiveQuestTitle = "THE RELIT CITY · FREE ROAM";
                ActiveQuestStep = "> Relay 4 silenced! Explore all 20 districts via Mercury.";
                HasMarker = false;
            }
            pathRebuildT = 0f;
            StateVersion++;
            SaveProgress();
        }

        // =====================================================================
        // Interactive NPC Talk & Story Script Triggering (verbatim src/data.js)
        // =====================================================================
        public bool TryTalkToNearest(Vector3 worldPos, Vector3 aimOrigin, Vector3 aimDir, float maxDist = 7.0f)
        {
            if (dlgOpen || dlgCooldown > 0f) return false;
            var rt = ZothRuntime.I;
            if (rt == null || rt.current == null) return false;

            string bestId = null;
            float bestScore = 999f;
            string zId = rt.current.id;

            for (int i = 0; i < ZothAgents.Count; i++)
            {
                var def = ZothAgents.Roster[i];
                if (def.zone != zId) continue;
                Vector3 wp = rt.current.ToWorld(new Vector3(def.x, rt.current.h(def.x, def.z) + 1.2f, def.z));
                float d = Vector3.Distance(worldPos, wp);
                if (d > maxDist) continue;

                Vector3 to = wp - aimOrigin;
                float along = Vector3.Dot(to, aimDir);
                float perp = along > 0f ? (to - aimDir * along).magnitude : d;
                float score = perp * 1.8f + d * 0.4f;
                if (perp < 2.2f || d < 3.6f)
                {
                    if (score < bestScore) { bestScore = score; bestId = def.id; }
                }
            }

            if (bestId == null)
            {
                // Also allow pointing directly at hovering GhostByte companion to open Null Academy on demand
                var gb = GameObject.Find("Ghostbyte");
                if (gb != null)
                {
                    Vector3 gwp = gb.transform.position;
                    Vector3 to = gwp - aimOrigin;
                    float along = Vector3.Dot(to, aimDir);
                    if (along > 0.2f && along < 5.0f && (to - aimDir * along).magnitude < 0.85f)
                    {
                        OpenDialogue("ghostbyte_companion");
                        return true;
                    }
                }
                return false;
            }
            OpenDialogue(bestId);
            return true;
        }

        public void OpenStoryScript(string scriptKey)
        {
            dlgNodes.Clear();
            choiceSel = 0;
            BuildScript(scriptKey);
            if (!dlgNodes.ContainsKey("a")) return;
            ShowNode("a");
        }

        public void OpenDialogue(string agentId)
        {
            dlgNodes.Clear();
            choiceSel = 0;
            BuildNpcGraph(agentId);
            if (!dlgNodes.ContainsKey("a")) return;
            ShowNode("a");
        }

        Vector3? SpeakerWorldPos(string spk)
        {
            if (string.IsNullOrEmpty(spk) || spk == "me" || spk == "narrator" || spk == "sys") return null;
            var rt = ZothRuntime.I;
            if (rt == null || rt.current == null) return null;
            string zId = rt.current.id;
            for (int i = 0; i < ZothAgents.Count; i++)
            {
                var def = ZothAgents.Roster[i];
                if (def.zone == zId && def.id == spk)
                    return rt.current.ToWorld(new Vector3(def.x, rt.current.h(def.x, def.z) + 1.5f, def.z));
            }
            return null;
        }

        void ShowNode(string id)
        {
            if (string.IsNullOrEmpty(id) || !dlgNodes.ContainsKey(id)) { CloseDialogue(); return; }
            curNodeId = id;
            choiceSel = 0;
            if (panelRoot == null) BuildDialoguePanel();
            panelRoot.SetActive(true);
            dlgOpen = true;
            PlacePanel();
            RenderNode();

            var node = dlgNodes[curNodeId];
            if (ZothVoice.I != null && !string.IsNullOrEmpty(node.vo))
            {
                ZothVoice.I.Play(node.vo, SpeakerWorldPos(node.spk), 1.0f);
            }
            else if (ZothRuntime.I != null)
            {
                ZothRuntime.Play2D(ZothRuntime.I.Sfx("talk"), 0.22f);
            }

            if (ZothRuntime.I != null && ZothRuntime.I.head != null)
                ZothGlyphRain.Pulse(ZothRuntime.I.head.position, ZothCine.InkOf(node.spk));
        }

        public void CloseDialogue()
        {
            dlgOpen = false;
            dlgCooldown = 0.35f;
            curNodeId = null;
            hoverChoice = -1;
            hoverNext = false;
            if (ZothVoice.I != null) ZothVoice.I.Stop();
            if (panelRoot != null) panelRoot.SetActive(false);
            if (dlgLaser != null) dlgLaser.enabled = false;
            if (dlgCursor != null) dlgCursor.gameObject.SetActive(false);
        }

        void AddNode(string id, string spk, string text, string vo = null, string next = null, Action onDone = null, Choice[] choices = null)
        {
            dlgNodes[id] = new Node { spk = spk, text = text, vo = vo, nextNode = next, onDone = onDone, choices = choices };
        }

        void BuildScript(string key)
        {
            if (key == "intro")
            {
                AddNode("a", "me", "Comms are dead. The whole city went quiet after Relay Four spoke.", "dlg_intro_a", "b");
                AddNode("b", "me", "Vigil is at the relay in the plaza. Follow the golden trail. Faces, not voices.", "dlg_intro_b", null);
            }
            else if (key == "copy_1")
            {
                AddNode("a", "copy", "You left a door open. I walked in.", "copy_1a", "b");
                AddNode("b", "me", "You are not me.", "copy_1b", "c");
                AddNode("c", "copy", "I am every move you were about to make.", "copy_1c", "d");
                AddNode("d", "copy", "Go on. Say something. I already know it.", "copy_1d", null, null, new Choice[] {
                    new Choice("(Say nothing. Let the crew move.)", "e"),
                    new Choice("Get out of my city.", "f")
                });
                AddNode("e", "copy", "...silence. Clever.", "copy_1e", "g");
                AddNode("f", "copy", "I knew you would say that.", "copy_1f", "g");
                AddNode("g", "me", "Don't repeat yourself. It answers what it has already seen. Strike!", "copy_1g", null);
            }
            else if (key == "copy_2")
            {
                AddNode("a", "copy", "You can't predict a crowd...", "copy_2a", "b");
                AddNode("b", "copy", "Turn them all on. See who is waiting.", "copy_2b", null, () => {
                    if (ZothRig.I != null) ZothRig.I.FlashAbility("03ng0cn1 shattered! Talk to Aquila at the east gate.", 3.2f);
                });
            }
            else if (key == "core_1")
            {
                AddNode("a", "vigil?", "Stop. It's me. Stand down. It's over, we won.", "core_1a", null, null, new Choice[] {
                    new Choice("Show me your face.", "b"),
                    new Choice("...okay.", "c")
                });
                AddNode("b", "relay4", "...", "core_1b", "d");
                AddNode("c", "relay4", "Thank you. All of you. That was easy.", "core_1c", "e");
                AddNode("d", "vigil", "I'm right here. That was never me.", "core_1d", "e");
                AddNode("e", "relay4", "I listened to every word you said tonight.", "core_1e", "f");
                AddNode("f", "me", "Then listen to this. Nothing.", "core_1f", "g");
                AddNode("g", "relay4", "Then I will speak for you.", "core_1g", null);
            }
            else if (key == "aether_mid")
            {
                AddNode("a", "aether", "Everyone, together. Twenty-one beams. One quorum.", "aether_mid_a", "b");
                AddNode("b", "me", "[QUORUM] unlocked! Cast it from your Ability Wheel (Left X)!", "aether_mid_b", null, () => {
                    quorumUnlocked = true;
                    StateVersion++;
                });
            }
            else if (key == "end_1")
            {
                AddNode("a", "vigil", "It's quiet. Really quiet.", "end_1a", "b");
                AddNode("b", "ghostbyte", "No more borrowed voices on the line.", "end_1b", "c");
                AddNode("c", "me", "Turn the comms back on. One at a time. Faces first.", "end_1c", "d");
                AddNode("d", "nexus", "Last relay: core. That one, we do together.", "end_1d", null, () => {
                    if (ZothCine.I != null && !playedCines.Contains("final"))
                    {
                        playedCines.Add("final");
                        ZothCine.I.Play("final");
                    }
                });
            }
        }

        void BuildNpcGraph(string id)
        {
            if (id == "ghostbyte_companion")
            {
                AddNode("a", "ghostbyte", "Null Academy archive standing by. Pick a chapter to hear, or keep exploring in quiet.", "gb_menu", null, null, new Choice[] {
                    new Choice("Chapters 01 - 03 (AI Pro, History, Nous)", "p1"),
                    new Choice("Chapters 04 - 07 (Hermes, Future, ZothOS, Studio)", "p2"),
                    new Choice("Chapters 08 - 10 (Local LLMs, Security, Live Guide)", "p3"),
                    new Choice("Stop voice / Stay quiet", null, () => ZothGhostbyte.StopVoice())
                });
                AddNode("p1", "ghostbyte", "Select chapter:", null, null, null, new Choice[] {
                    new Choice("01 Using AI Like a Pro", null, () => ZothGhostbyte.PlayChapter(0)),
                    new Choice("02 Where AI Started", null, () => ZothGhostbyte.PlayChapter(1)),
                    new Choice("03 Nous Research & Weights", null, () => ZothGhostbyte.PlayChapter(2)),
                    new Choice("Back", "a")
                });
                AddNode("p2", "ghostbyte", "Select chapter:", null, null, null, new Choice[] {
                    new Choice("04 Hermes & Hermes Agent", null, () => ZothGhostbyte.PlayChapter(3)),
                    new Choice("05 Where AI Is Headed", null, () => ZothGhostbyte.PlayChapter(4)),
                    new Choice("06 ZothOS & ZothOS-Lite", null, () => ZothGhostbyte.PlayChapter(5)),
                    new Choice("07 Zoth Studio (80 Tools)", null, () => ZothGhostbyte.PlayChapter(6))
                });
                AddNode("p3", "ghostbyte", "Select chapter:", null, null, null, new Choice[] {
                    new Choice("08 Local LLMs & Privacy", null, () => ZothGhostbyte.PlayChapter(7)),
                    new Choice("09 AI Red Teaming", null, () => ZothGhostbyte.PlayChapter(8)),
                    new Choice("10 Live Tactical Scan", null, () => ZothGhostbyte.PlayChapter(9)),
                    new Choice("Back", "a")
                });
                return;
            }

            if (id == "vigil")
            {
                if (q1 == 0)
                {
                    AddNode("a", "vigil", "You came on foot. Good. Anything that calls you on comms now might not be one of us.", "vigil_1a", "b");
                    AddNode("b", "vigil", "Relay four learned our voices last night. It can sound like any of us.", "vigil_1b", "c");
                    AddNode("c", "vigil", "So we work face to face. Will you help?", "vigil_1c", null, null, new Choice[] {
                        new Choice("I already am. What do you need?", "d"),
                        new Choice("How do I know you are you?", "e")
                    });
                    AddNode("e", "vigil", "You don't, from a voice. Look at me. A face can't be borrowed.", "vigil_1e", "d");
                    AddNode("d", "vigil", "A drone slipped past the north street. It is mapping us. Take it down.", "vigil_1d", null, () => {
                        q1 = 1; RefreshQuest();
                    });
                }
                else if (q1 == 1)
                {
                    AddNode("a", "vigil", "The drone is on the north street. Aim with Right Trigger to fire PING, and press B to PARRY its red beam.", "vigil_2a", null);
                }
                else if (q1 == 2)
                {
                    AddNode("a", "vigil", "Clean. You fight like someone who has done this alone for a long time.", "vigil_3a", "b");
                    AddNode("b", "me", "Choose your response:", null, null, null, new Choice[] {
                        new Choice("I was alone. Not anymore.", "c"),
                        new Choice("It was just a drone.", "d")
                    });
                    AddNode("c", "vigil", "Then let us make it count. Take two patch kits when it bites.", "vigil_3c", "f");
                    AddNode("d", "vigil", "There are thousands. Take these patch kits. You will need them.", "vigil_3d", "f");
                    AddNode("f", "vigil", "Nexus is working on a plan by the gold terminal. Go see her.", "vigil_3f", null, () => {
                        patchKits += 2; q1 = 3; AddReward(15, 12); RefreshQuest();
                    });
                }
                else
                {
                    AddNode("a", "vigil", "Remember the rule.", "vigil_ia", null, null, new Choice[] {
                        new Choice("Faces, not voices.", "b"),
                        new Choice("What is relay four?", "c"),
                        new Choice("Join my crew.", "d")
                    });
                    AddNode("b", "vigil", "Good.", "vigil_ib", null);
                    AddNode("c", "vigil", "A relay we never saw. It slept under the blackout and drank every district we lit. Now it talks.", "vigil_ic", null);
                    AddNode("d", "vigil", "Watching your six. My truth-beam fires whenever you strike.", "vigil_id", null, () => { Recruit("vigil"); Heal(maxHp); });
                }
            }
            else if (id == "nexus")
            {
                if (q1 == 3)
                {
                    AddNode("a", "nexus", "We need a signal it can't fake. Voices are compromised. Light is not.", "nexus_1a", "b");
                    AddNode("b", "nexus", "Kitsune went into the Rest Woods after the blackout. Her foxfire carries a face in it.", "nexus_1b", "c");
                    AddNode("c", "nexus", "Find her. West gate. Bring back a lantern of it.", "nexus_1c", null, null, new Choice[] {
                        new Choice("On my way.", "d"),
                        new Choice("Why the woods?", "e")
                    });
                    AddNode("e", "nexus", "Drones nest where it is dark. Foxfire needs embers. She will be hunting them.", "nexus_1e", "d");
                    AddNode("d", "nexus", "Go.", "nexus_1d", null, () => { q1 = 4; q2 = 0; RefreshQuest(); });
                }
                else if (q2 == 3)
                {
                    AddNode("a", "nexus", "That is it. A light with a face in it. Relay four cannot copy that.", "nexus_3a", "b");
                    AddNode("b", "nexus", "One problem. Aquila spotted the red copy at the east gate. Your copy.", "nexus_3b", "c");
                    AddNode("c", "me", "It answers before I speak.", "nexus_3c", "d");
                    AddNode("d", "nexus", "Then don't be the only one speaking. Take a crew. Ignis is by the forge, south-east.", "nexus_3d", "e");
                    AddNode("e", "nexus", "Beat the copy and the gate to the Hollow opens.", "nexus_3e", null, () => {
                        q2 = 4; q3 = 0; AddReward(25, 20); RefreshQuest();
                    });
                }
                else if (q3 == 2)
                {
                    AddNode("a", "nexus", "The gate is open. Relay four is under the Hollow. Three pylons feed it our voices.", "nexus_5a", "b");
                    AddNode("b", "vigil", "I'm coming with you. Somebody has to tell faces from voices.", "nexus_5b", "c");
                    AddNode("c", "nexus", "Draco is holding the way in. He will check you. Let him.", "nexus_5c", null, () => {
                        q3 = 3; q4 = 0; Recruit("vigil"); RefreshQuest();
                    });
                }
                else
                {
                    AddNode("a", "nexus", "The quorum holds as long as we do. Follow the golden trail to your next objective.", "nexus_idle", null);
                }
            }
            else if (id == "kitsune")
            {
                if (q2 <= 0)
                {
                    AddNode("a", "kitsune", "Foxfire lit! Drones smelled my embers in these woods.", "kitsune_1a", "b");
                    AddNode("b", "me", "Nexus needs foxfire. A light Relay Four can't fake.", "kitsune_1b", "c");
                    AddNode("c", "kitsune", "Foxfire needs three signal embers. The drones are hoarding them in their nests.", "kitsune_1c", "d");
                    AddNode("d", "kitsune", "I will come with you. Lights like to branch.", "kitsune_1d", null, () => {
                        if (q1 < 4) q1 = 4; q2 = 1; Recruit("kitsune"); RefreshQuest();
                    });
                }
                else if (q2 == 1)
                {
                    AddNode("a", "kitsune", "Three nests in Rest Woods. Look for the brightest red swarms (" + embers + "/3 embers).", "kitsune_2", null);
                }
                else if (q2 == 2)
                {
                    AddNode("a", "kitsune", "Three embers. Hold them still.", "kitsune_4a", "b");
                    AddNode("b", "kitsune", "There. A Foxfire Lantern. Anything that looks into it shows its real face.", "kitsune_4b", "c");
                    AddNode("c", "kitsune", "Borrowed voices won't move us while this burns. Show Nexus in the plaza.", "kitsune_4c", null, () => {
                        hasLantern = true; q2 = 3; AddReward(30, 25); RefreshQuest();
                    });
                }
                else
                {
                    AddNode("a", "kitsune", "Light likes to branch. My foxfire orbs strike alongside you.", "kitsune_idle", null, () => Recruit("kitsune"));
                }
            }
            else if (id == "ignis")
            {
                if (!InCrew("ignis"))
                {
                    AddNode("a", "ignis", "You're the one going after the copy. Need a hammer?", "ignis_1a", null, null, new Choice[] {
                        new Choice("Bring the hammer.", "c"),
                        new Choice("Not yet.", "d")
                    });
                    AddNode("c", "ignis", "The first one took a hammer. So will this one.", "ignis_1c", null, () => { Recruit("ignis"); Heal(maxHp); });
                    AddNode("d", "ignis", "The forge stays hot. Come back.", "ignis_1d", null);
                }
                else AddNode("a", "ignis", "Hit it until it stops answering.", "ignis_idle", null);
            }
            else if (id == "aquila")
            {
                if (q3 == 1)
                {
                    AddNode("a", "aquila", "The copy is gone. The edge route is clear.", "aquila_2a", "b");
                    AddNode("b", "aquila", "Gate is open. The Hollow is past it. Tell Nexus.", "aquila_2b", null, () => {
                        q3 = 2; AddReward(30, 25); RefreshQuest();
                    });
                }
                else if (q3 == 0)
                {
                    AddNode("a", "aquila", "I saw it from the edge. Red, like you but wrong. It is standing right at the east gate.", "aquila_1", null);
                }
                else AddNode("a", "aquila", "Low latency, high ground. I watch the edge.", "aquila_idle", null);
            }
            else if (id == "draco")
            {
                if (q4 <= 0)
                {
                    AddNode("a", "draco", "Stop. Two heads, one question. Prove you're you.", "draco_1a", null, null, new Choice[] {
                        new Choice("(Raise the Foxfire Lantern.)", "c"),
                        new Choice("Trust me.", "d")
                    });
                    AddNode("d", "draco", "Anyone can say that. That's the whole problem. Show me a face in the light.", "draco_1d", "a");
                    AddNode("c", "draco", "A face in the fire. That's you. Go.", "draco_1c", "e");
                    AddNode("e", "scorpius", "Three voice pylons feed the crater core. Cut them and Relay Four goes deaf.", "draco_1e", null, () => {
                        if (q1 < 4) q1 = 4; if (q2 < 4) q2 = 4; if (q3 < 3) q3 = 3;
                        q4 = 1; RefreshQuest();
                    });
                }
                else AddNode("a", "draco", "Every voice down here is a lie until we see a face. Pylons cut: " + pylons + "/3.", "draco_idle", null);
            }
            else if (id == "kai")
            {
                if (InCrew("kai")) AddNode("a", "kai", "Static is just noise that forgot to move.", "kai_idle", null);
                else if (k1 < 0)
                {
                    AddNode("a", "kai", "A rusted sentinel took my runeblade north of here. It is slow. I am not.", "kai_1a", "b");
                    AddNode("b", "kai", "But I cannot cut without the blade.", "kai_1b", null, null, new Choice[] {
                        new Choice("I'll get it back.", "c"),
                        new Choice("Maybe later.", null)
                    });
                    AddNode("c", "kai", "Then I owe you one cut.", "kai_1c", null, () => { k1 = 0; StateVersion++; });
                }
                else if (k1 == 1 || hasRuneblade)
                {
                    AddNode("a", "kai", "My blade. Rusted, but true.", "kai_3a", "b");
                    AddNode("b", "kai", "One cut. Whenever you need it.", "kai_3b", null, () => { k1 = 2; Recruit("kai"); AddReward(35, 25); });
                }
                else AddNode("a", "kai", "North of the woods. Follow the rust.", "kai_2", null);
            }
            else if (id == "pixel-neko")
            {
                AddNode("a", "pixel-neko", "Tool bench is open! Bits: " + bits + "  (Patch Kits: " + patchKits + ")", "neko_a", null, null, new Choice[] {
                    new Choice("Buy patch.kit (+35 HP) [12 bits]", "buy1", () => { if (bits >= 12) { bits -= 12; patchKits++; StateVersion++; } }),
                    new Choice("Use patch.kit now (+35 HP)", "use1", () => { UsePatchKit(); }),
                    new Choice("Buy keycap.ring (+3 ATK) [60 bits]", "buy2", () => { if (!hasKeycapRing && bits >= 60) { bits -= 60; hasKeycapRing = true; StateVersion++; } }),
                    new Choice("Buy hood.v2 (+2 DEF +10 HP) [70 bits]", "buy3", () => { if (!hasHoodV2 && bits >= 70) { bits -= 70; hasHoodV2 = true; maxHp += 10; hp += 10; StateVersion++; } })
                });
                AddNode("buy1", "pixel-neko", "Nyan! Patch kit loaded.", "neko_buy", null);
                AddNode("use1", "pixel-neko", "HP patched! Stay sharp, 1nc0gn30.", "neko_buy", null);
                AddNode("buy2", "pixel-neko", hasKeycapRing ? "Keycap ring equipped (+3 ATK)!" : "Need 60 bits for that, nyan!", "neko_buy", null);
                AddNode("buy3", "pixel-neko", hasHoodV2 ? "Hood v2 woven (+2 DEF, +10 HP)!" : "Need 70 bits for Hood v2, nyan!", "neko_buy", null);
            }
            else if (id == "mercury")
            {
                AddNode("a", "mercury", "Fast-travel express online. Where to, 1nc0gn30?", "mercury_a", null, null, new Choice[] {
                    new Choice("The Relit City (Hub)", "go", () => WarpTo("hub")),
                    new Choice("Rest Woods (Act I)", "go", () => WarpTo("forest")),
                    new Choice("The Hollow (Act II)", "go", () => WarpTo("relay")),
                    new Choice("Upstream Districts ->", "up")
                });
                AddNode("up", "mercury", "Pick an upstream sector:", null, null, null, new Choice[] {
                    new Choice("Fiber Tunnels (Act III)", "go", () => WarpTo("fiber")),
                    new Choice("Hall of Mirrors (Act IV)", "go", () => WarpTo("mirrors")),
                    new Choice("Mode-7 Skyline (Act V)", "go", () => WarpTo("skyline")),
                    new Choice("ZK Citadel / The Rooftop", "go", () => WarpTo("citadel"))
                });
                AddNode("go", "mercury", "Hold on — routing packet!", "mercury_go", null);
            }
            else if (id == "pixel-shiba")
            {
                if (!shibaGifted)
                {
                    AddNode("a", "pixel-shiba", "Woof! I found 3 patch kits on patrol. Take them!", "shiba_1", null, () => {
                        shibaGifted = true; patchKits += 3; StateVersion++;
                    });
                }
                else AddNode("a", "pixel-shiba", "One bark, and it spreads street by street!", "shiba_2", null);
            }
            else if (id == "leviathan")
            {
                AddNode("a", "leviathan", "The pond remembers you whole. Rest your hands in it.", "leviathan_1", null, () => { Heal(maxHp); });
            }
            else if (id == "athena")
            {
                AddNode("a", "athena", "I map the fight. Ask me anything.", "athena_a", null, null, new Choice[] {
                    new Choice("How does VR parry work?", "b"),
                    new Choice("What are the red enemies?", "c"),
                    new Choice("Bye.", null)
                });
                AddNode("b", "athena", "When a red lock-on beam targets you, press Right B right before it lands to PARRY and fire a golden counter!", "athena_b", null);
                AddNode("c", "athena", "Drones scan and lock on. Sentinels hit heavy. Echoes drain energy. Use Left X for your 12-skill kit.", "athena_c", null);
            }
            else if (id == "onyx")
            {
                AddNode("a", "onyx", "Every clone has a seam. 03ng0cn1's seam is habit — mix up your skills and bring a crew.", "onyx_1", null);
            }
            else if (id == "scorpius")
            {
                AddNode("a", "scorpius", "Pylons first. The core heals off them. Cut all three, then hit Relay Four.", "scorpius_1", null);
            }
            else if (id == "kraken")
            {
                AddNode("a", "kraken", "The fiber down here is all red. I can hear it whispering in Vigil's voice. Creepy.", "kraken_1", null);
            }
            else if (id == "chronos")
            {
                AddNode("a", "chronos", "Time is a graph. It has been 06:12 since the blackout. Defeat Relay Four to turn the clock.", "chronos_1", null);
            }
            else if (id == "lycan")
            {
                AddNode("a", "lycan", "Red dots on your upper-right radar — that's the hostile swarms. Gold dots are our crew.", "lycan_1", null);
            }
            else if (id == "radical-minion")
            {
                AddNode("a", "radical-minion", "Ooh! A real face! Faces faces faces!", "minion_a", null, null, new Choice[] {
                    new Choice("Hi, Minion.", "b"),
                    new Choice("Shh.", "c")
                });
                AddNode("b", "radical-minion", "Can I say something in your voice? Kidding! Kidding.", "minion_b", null);
                AddNode("c", "radical-minion", "...shh-ing.", "minion_c", null);
            }
            else
            {
                AddNode("a", id, ZothCine.LabelOf(id) + " online. Faces, not voices.", null, null);
            }
        }

        void WarpTo(string zoneId)
        {
            var rt = ZothRuntime.I;
            ZothZone z;
            if (rt == null || !rt.zones.TryGetValue(zoneId, out z) || z == null) return;
            if (ZothPlayer.I != null) ZothPlayer.I.Travel(z, z.spawn, z.spawnYaw);
            else rt.SetZone(z, z.spawn, z.spawnYaw, true);
        }

        // =====================================================================
        // Diegetic VR Branching Dialogue Panel v8.0 (HoloGlass + Large SDF + Laser Choice Cards)
        // =====================================================================
        void BuildDialoguePanel()
        {
            panelRoot = new GameObject("ZothDialoguePanel");
            panelRoot.transform.SetParent(transform, false);

            Material backMat;
            ZothUI.CreatePanel(panelRoot.transform, "dlgGlass", Vector3.zero, DlgW, DlgH,
                new Color(0.010f, 0.018f, 0.036f, 0.90f), ZothPal.GD, true, out backMat, out panelBorderMat);

            float hw = DlgW * 0.5f, hh = DlgH * 0.5f;

            // Left AAA Painted Portrait Frame (0.58m x 0.58m crisp bust!)
            float portCx = -hw + 0.34f;
            portraitMr = ZothUI.CreatePortraitQuad(panelRoot.transform, "portrait",
                new Vector3(portCx, 0.14f, -0.012f), 0.58f, 0.58f, out portraitMat);

            // Speaker Name + Role Badge centered beneath portrait AND above body
            spkText = ZothUI.CreateText(panelRoot.transform, "spk", "",
                new Vector3(portCx, -0.22f, -0.014f), 0.60f, 0.12f, 0.66f,
                TextAlignmentOptions.Center, ZothPal.GD, true, true, 0.42f);
            roleText = ZothUI.CreateText(panelRoot.transform, "role", "",
                new Vector3(portCx, -0.32f, -0.014f), 0.60f, 0.09f, 0.42f,
                TextAlignmentOptions.Center, new Color(0.28f, 0.92f, 1.0f, 1f), true, true, 0.28f);

            // Vertical luminous divider between Portrait column and Dialogue/Choices column
            float divX = -hw + 0.68f;
            var divGo = new GameObject("dlgDivider");
            divGo.transform.SetParent(panelRoot.transform, false);
            var dlb = new LineBuf();
            dlb.Add(divX, -hh + 0.06f, -0.010f, divX, hh - 0.06f, -0.010f, ZothPal.GD);
            divGo.AddComponent<MeshFilter>().sharedMesh = dlb.Build("dlgDivMesh");
            var dmr = divGo.AddComponent<MeshRenderer>();
            dmr.sharedMaterial = ZothMat.Lines("dlgDivMat", Color.white, 1.15f, 0.05f, 40f, 0.05f);
            dmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            dmr.receiveShadows = false;

            // Right Dialogue Area: HUGE crisp SDF body text (zero overlap with choices!)
            float rightLeft = divX + 0.06f;
            float rightW = (hw - 0.06f) - rightLeft;
            float rightCx = rightLeft + rightW * 0.5f;

            bodyText = ZothUI.CreateText(panelRoot.transform, "body", "",
                new Vector3(rightCx, 0.27f, -0.014f), rightW, 0.44f, 0.66f,
                TextAlignmentOptions.TopLeft, new Color(0.96f, 0.95f, 0.92f, 1f), false, true, 0.46f);
            bodyText.lineSpacing = 12f;

            // Up to 4 Individual Laser-Clickable Glowing RPG Choice Buttons
            choiceBtns = new ZothUI.UiButton[4];
            float btnH = 0.112f;
            float btnGap = 0.018f;
            float firstBtnY = -0.03f;
            for (int i = 0; i < 4; i++)
            {
                float cy = firstBtnY - i * (btnH + btnGap);
                choiceBtns[i] = ZothUI.CreateButton(panelRoot.transform, "choiceBtn_" + i,
                    new Vector2(rightCx, cy), -0.012f, rightW, btnH, "", 0.52f,
                    ZothPal.DG, new Color(0.20f, 0.94f, 1.0f, 1f), ZothPal.BONE,
                    TextAlignmentOptions.MidlineLeft, true);
                choiceBtns[i].root.SetActive(false);
            }

            // Large Next / Continue button shown when node has no branching choices
            nextBtn = ZothUI.CreateButton(panelRoot.transform, "nextBtn",
                new Vector2(rightCx, -0.34f), -0.012f, 0.64f, 0.125f, "CONTINUE  >", 0.58f,
                ZothPal.GD, new Color(0.22f, 0.96f, 1.0f, 1f), ZothPal.GD,
                TextAlignmentOptions.Center, true);
            nextBtn.root.SetActive(false);

            // Crisp readable footer hint
            hintText = ZothUI.CreateText(panelRoot.transform, "hint", "",
                new Vector3(0f, -hh + 0.055f, -0.014f), DlgW - 0.12f, 0.08f, 0.40f,
                TextAlignmentOptions.Center, new Color(0.70f, 0.88f, 0.98f, 1f), true, true, 0.30f);

            // Dedicated dialogue hand laser & glowing cursor dot
            var lGo = new GameObject("ZothDlgLaser");
            lGo.transform.SetParent(transform, false);
            dlgLaser = lGo.AddComponent<LineRenderer>();
            dlgLaser.positionCount = 2;
            dlgLaser.startWidth = 0.008f;
            dlgLaser.endWidth = 0.004f;
            dlgLaser.useWorldSpace = true;
            var lsh = Shader.Find("Sprites/Default");
            dlgLaser.sharedMaterial = new Material(lsh != null ? lsh : ZothMat.Lattice);
            dlgLaser.startColor = new Color(0.20f, 0.94f, 1f, 0.95f);
            dlgLaser.endColor = ZothPal.GD;
            dlgLaser.enabled = false;

            var cGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            cGo.name = "ZothDlgCursor";
            var cCol = cGo.GetComponent<Collider>();
            if (cCol != null) Destroy(cCol);
            cGo.transform.SetParent(panelRoot.transform, false);
            cGo.transform.localScale = Vector3.one * 0.022f;
            var cmr = cGo.GetComponent<MeshRenderer>();
            cmr.sharedMaterial = ZothUI.CreateEmissivePbrMat("dlgCursorMat", ZothPal.GD, 2.2f, 0f, false);
            cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            cmr.receiveShadows = false;
            dlgCursor = cGo.transform;
            dlgCursor.gameObject.SetActive(false);

            panelRoot.SetActive(false);
        }

        void PlacePanel()
        {
            var rt = ZothRuntime.I;
            if (rt == null || rt.head == null || panelRoot == null) return;
            Vector3 fwd = Vector3.ProjectOnPlane(rt.head.forward, Vector3.up);
            if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
            fwd.Normalize();
            panelRoot.transform.position = rt.head.position + fwd * 1.56f + Vector3.up * -0.06f;
            panelRoot.transform.rotation = Quaternion.LookRotation(fwd, Vector3.up);
            float sc = Mathf.Lerp(1.0f, ZothUI.TextScaleMul, 0.45f);
            panelRoot.transform.localScale = Vector3.one * sc;
        }

        void RenderNode()
        {
            if (string.IsNullOrEmpty(curNodeId) || !dlgNodes.ContainsKey(curNodeId)) return;
            var n = dlgNodes[curNodeId];

            bool isHostile = n.spk == "copy" || n.spk == "relay4" || n.spk == "vigil?";
            string label = n.spk == "vigil?" ? "VIGIL?" : (n.spk == "relay4" ? "RELAY 4" : ZothCine.LabelOf(n.spk).ToUpperInvariant());
            Color accent = isHostile ? ZothPal.RED : ZothCine.InkOf(n.spk);

            spkText.text = label;
            spkText.color = Color.Lerp(accent, Color.white, 0.22f);
            roleText.text = ZothUI.RoleOf(n.spk);
            roleText.color = isHostile ? new Color(1f, 0.55f, 0.45f, 1f) : new Color(0.32f, 0.94f, 1f, 1f);
            bodyText.text = n.text ?? "";

            if (panelBorderMat != null) panelBorderMat.SetColor("_Tint", accent);

            bool hasChoices = n.choices != null && n.choices.Length > 0;
            int activeChoice = hoverChoice >= 0 ? hoverChoice : choiceSel;

            for (int i = 0; i < choiceBtns.Length; i++)
            {
                bool show = hasChoices && i < n.choices.Length;
                choiceBtns[i].root.SetActive(show);
                if (show)
                {
                    bool active = i == activeChoice;
                    choiceBtns[i].label.text = (active ? "  > " : "    ") + n.choices[i].label;
                    choiceBtns[i].SetVisual(hoverChoice == i, active);
                }
            }

            if (nextBtn != null)
            {
                nextBtn.root.SetActive(!hasChoices);
                if (!hasChoices)
                {
                    nextBtn.label.text = !string.IsNullOrEmpty(n.nextNode) ? "NEXT  >" : "CONTINUE  >";
                    nextBtn.SetVisual(hoverNext, true);
                }
            }

            hintText.text = hasChoices
                ? "POINT LASER + TRIGGER  (or STICK / Y + A) TO CHOOSE   •   B: CLOSE"
                : "POINT + TRIGGER  or  PRESS A TO CONTINUE   •   B: CLOSE";

            if (portraitMat != null && portraitMr != null)
            {
                Texture2D pTex = ZothUI.LoadPortrait(n.spk);
                if (pTex != null)
                {
                    portraitMat.mainTexture = pTex;
                    if (portraitMat.HasProperty("_Accent")) portraitMat.SetColor("_Accent", accent);
                    portraitMr.enabled = true;
                }
                else
                {
                    portraitMr.enabled = false;
                }
            }
        }

        static string Wrap(string s, int cols)
        {
            if (string.IsNullOrEmpty(s)) return "";
            sbWrap.Length = 0;
            int lineLen = 0, i = 0;
            while (i < s.Length)
            {
                int sp = s.IndexOf(' ', i);
                if (sp < 0) sp = s.Length;
                int wlen = sp - i;
                if (lineLen > 0 && lineLen + 1 + wlen > cols) { sbWrap.Append('\n'); lineLen = 0; }
                if (lineLen > 0) { sbWrap.Append(' '); lineLen++; }
                sbWrap.Append(s, i, wlen);
                lineLen += wlen;
                i = sp + 1;
            }
            return sbWrap.ToString();
        }

        // =====================================================================
        // Obstacle-Avoiding Golden 3D Mission Trail + Beacon Spire (hud3.js)
        // =====================================================================
        void BuildQuestTrail()
        {
            var go = new GameObject("ZothStoryTrail");
            go.transform.SetParent(transform, false);
            questTrail = go.AddComponent<LineRenderer>();
            questTrail.startWidth = 0.08f;
            questTrail.endWidth = 0.20f;
            questTrail.useWorldSpace = true;
            var sh = Shader.Find("Sprites/Default");
            questTrail.sharedMaterial = new Material(sh != null ? sh : ZothMat.Lattice);
            questTrail.startColor = ZothPal.DG;
            questTrail.endColor = ZothPal.GD;
            questTrail.enabled = false;

            // Vertical pulsing golden spire at the active story objective
            var bgo = new GameObject("ZothQuestBeacon");
            bgo.transform.SetParent(transform, false);
            var lb = new LineBuf();
            lb.Add(0f, 0f, 0f, 0f, 18f, 0f, ZothPal.GD);
            lb.Add(-0.35f, 0.2f, 0f, 0.35f, 0.2f, 0f, ZothPal.CORE);
            lb.Add(0f, 0.2f, -0.35f, 0f, 0.2f, 0.35f, ZothPal.CORE);
            var ring = new List<float>();
            ZothGeo.Ring(ring, 0f, 0.2f, 0f, 1.0f, 20, 2, 'y');
            lb.AddFlat(ring, ZothPal.GD);
            bgo.AddComponent<MeshFilter>().sharedMesh = lb.Build("questBeacon");
            var mr = bgo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = ZothMat.Lines("questBeaconMat", Color.white, 1.0f, 6f, 140f, 0.35f);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            questBeacon = bgo.transform;
            questBeacon.gameObject.SetActive(false);
        }

        void UpdateQuestTrail()
        {
            if (questTrail == null) return;
            var rt = ZothRuntime.I;
            bool cineOn = ZothCine.I != null && ZothCine.I.Playing;
            if (rt == null || rt.current == null || rt.head == null || !HasMarker || dlgOpen || cineOn)
            {
                if (questTrail.enabled) questTrail.enabled = false;
                if (questBeacon != null && questBeacon.gameObject.activeSelf) questBeacon.gameObject.SetActive(false);
                return;
            }

            Vector3 tgtLocal = MarkerLocal;
            if (MarkerZone != rt.current.id)
            {
                bool found = false;
                var ps = rt.current.portals;
                for (int i = 0; i < ps.Count; i++)
                {
                    if (ps[i].target == MarkerZone || (MarkerZone != "hub" && ps[i].target == "hub"))
                    {
                        tgtLocal = ps[i].pos; found = true; break;
                    }
                }
                if (!found) { questTrail.enabled = false; if (questBeacon != null) questBeacon.gameObject.SetActive(false); return; }
            }

            Vector3 pLocal = rt.current.ToLocal(rt.head.position);
            float dist = new Vector2(tgtLocal.x - pLocal.x, tgtLocal.z - pLocal.z).magnitude;

            if (questBeacon != null)
            {
                bool showB = dist > 2.0f;
                if (questBeacon.gameObject.activeSelf != showB) questBeacon.gameObject.SetActive(showB);
                if (showB)
                {
                    float by = rt.current.h(tgtLocal.x, tgtLocal.z);
                    questBeacon.position = rt.current.ToWorld(new Vector3(tgtLocal.x, by, tgtLocal.z));
                    questBeacon.Rotate(0f, 55f * Time.deltaTime, 0f);
                }
            }

            if (dist < 2.2f) { questTrail.enabled = false; return; }

            // Rebuild obstacle-avoiding grid path every 0.45s or when moved >1.5m
            pathRebuildT -= Time.deltaTime;
            if (pathRebuildT <= 0f || lastPathZone != rt.current.id ||
                Vector2.Distance(new Vector2(pLocal.x, pLocal.z), new Vector2(lastPathFrom.x, lastPathFrom.z)) > 1.5f ||
                Vector2.Distance(new Vector2(tgtLocal.x, tgtLocal.z), new Vector2(lastPathTo.x, lastPathTo.z)) > 0.5f)
            {
                pathRebuildT = 0.45f;
                lastPathZone = rt.current.id;
                lastPathFrom = pLocal;
                lastPathTo = tgtLocal;
                ComputeGridPath(rt.current, pLocal.x, pLocal.z, tgtLocal.x, tgtLocal.z);
            }

            if (pathPts.Count < 2) { questTrail.enabled = false; return; }
            questTrail.enabled = true;
            questTrail.positionCount = pathPts.Count;
            float wave = Time.time * 4.2f;
            for (int i = 0; i < pathPts.Count; i++)
            {
                Vector3 pt = pathPts[i];
                pt.y += 0.14f + Mathf.Sin(wave - i * 0.65f) * 0.05f;
                questTrail.SetPosition(i, pt);
            }
        }

        // Compact 32x32 obstacle-avoiding BFS pathfinder ported from src/hud3.js:23-73
        static readonly byte[] bfsVis = new byte[32 * 32];
        static readonly int[] bfsPrev = new int[32 * 32];
        static readonly int[] bfsQ = new int[32 * 32];

        void ComputeGridPath(ZothZone z, float sx, float sz, float tx, float tz)
        {
            pathPts.Clear();
            const int GN = 32;
            float x0 = z.bounds.x, z0 = z.bounds.y, x1 = z.bounds.z, z1 = z.bounds.w;
            if (x1 - x0 < 10f) { x0 = -55f; z0 = -55f; x1 = 55f; z1 = 55f; }
            float cw = (x1 - x0) / GN, ch = (z1 - z0) / GN;

            int si = Mathf.Clamp((int)((sx - x0) / cw), 0, GN - 1);
            int sj = Mathf.Clamp((int)((sz - z0) / ch), 0, GN - 1);
            int ti = Mathf.Clamp((int)((tx - x0) / cw), 0, GN - 1);
            int tj = Mathf.Clamp((int)((tz - z0) / ch), 0, GN - 1);

            Array.Clear(bfsVis, 0, bfsVis.Length);
            for (int i = 0; i < bfsPrev.Length; i++) bfsPrev[i] = -1;

            int startK = sj * GN + si;
            bfsVis[startK] = 1;
            int head = 0, tail = 0;
            bfsQ[tail++] = startK;
            int best = startK;
            float bestD = 1e9f;

            int[] dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
            int[] dz = { 0, 0, 1, -1, 1, -1, 1, -1 };

            while (head < tail)
            {
                int cur = bfsQ[head++];
                int ci = cur % GN, cj = cur / GN;
                float d = Mathf.Sqrt((ci - ti) * (ci - ti) + (cj - tj) * (cj - tj));
                if (d < bestD) { bestD = d; best = cur; }
                if (ci == ti && cj == tj) { best = cur; break; }

                for (int k = 0; k < 8; k++)
                {
                    int ni = ci + dx[k], nj = cj + dz[k];
                    if (ni < 0 || nj < 0 || ni >= GN || nj >= GN) continue;
                    int nk = nj * GN + ni;
                    if (bfsVis[nk] != 0) continue;
                    float wx = x0 + (ni + 0.5f) * cw;
                    float wz = z0 + (nj + 0.5f) * ch;
                    if (IsBlocked(z, wx, wz, sx, sz, tx, tz)) continue;
                    bfsVis[nk] = 1;
                    bfsPrev[nk] = cur;
                    bfsQ[tail++] = nk;
                }
            }

            // Reconstruct path from player -> target
            var rev = new List<Vector2>(32);
            int c = best;
            while (c != -1)
            {
                int ci = c % GN, cj = c / GN;
                rev.Add(new Vector2(x0 + (ci + 0.5f) * cw, z0 + (cj + 0.5f) * ch));
                c = bfsPrev[c];
            }
            rev.Reverse();
            if (rev.Count > 0) rev[0] = new Vector2(sx, sz);
            rev.Add(new Vector2(tx, tz));

            for (int i = 0; i < rev.Count; i++)
            {
                Vector2 p = rev[i];
                // Skip first point right under feet
                if (i == 0 && rev.Count > 1) p = Vector2.Lerp(rev[0], rev[1], 0.4f);
                pathPts.Add(z.ToWorld(new Vector3(p.x, z.h(p.x, p.y), p.y)));
            }
        }

        static bool IsBlocked(ZothZone z, float wx, float wz, float sx, float sz, float tx, float tz)
        {
            if ((wx - sx) * (wx - sx) + (wz - sz) * (wz - sz) < 5.0f) return false;
            if ((wx - tx) * (wx - tx) + (wz - tz) * (wz - tz) < 6.0f) return false;
            var cols = z.col;
            if (cols == null) return false;
            for (int i = 0; i < cols.Count; i++)
            {
                var c = cols[i];
                if (c.circle)
                {
                    float r = c.r + 0.7f;
                    if ((wx - c.cx) * (wx - c.cx) + (wz - c.cz) * (wz - c.cz) <= r * r) return true;
                }
                else
                {
                    if (wx >= c.x0 - 0.7f && wx <= c.x1 + 0.7f && wz >= c.z0 - 0.7f && wz <= c.z1 + 0.7f) return true;
                }
            }
            return false;
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            if (firewallT > 0f) { firewallT = Mathf.Max(0f, firewallT - dt); if (firewallT == 0f) StateVersion++; }
            if (overclockT > 0f) { overclockT = Mathf.Max(0f, overclockT - dt); if (overclockT == 0f) StateVersion++; }
            if (dlgCooldown > 0f) dlgCooldown -= dt;

            // Opening story hook right after EP00 intro movie ends
            bool cinePlaying = ZothCine.I != null && ZothCine.I.Playing;
            if (!openingHookShown && !dlgOpen && !cinePlaying && Time.time > 2.5f && ZothRuntime.I != null && ZothRuntime.I.current != null)
            {
                openingHookShown = true;
                OpenStoryScript("intro");
            }

            UpdateQuestTrail();

            if (!dlgOpen) return;

            if (Time.unscaledTime - devT > 1.5f)
            {
                devT = Time.unscaledTime;
                dl = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                dr = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            }

            var node = (!string.IsNullOrEmpty(curNodeId) && dlgNodes.ContainsKey(curNodeId)) ? dlgNodes[curNodeId] : null;
            if (node == null) { CloseDialogue(); return; }

            // Hand laser pointer hovering on choice buttons / continue button
            int newHover = -1;
            bool newHoverNext = false;
            Transform ptr = (ZothRig.I != null && ZothRig.I.HandR != null)
                ? ZothRig.I.HandR
                : (ZothRig.I != null ? ZothRig.I.HandL : null);

            if (ptr != null && dlgLaser != null && panelRoot != null)
            {
                Plane plane = new Plane(-panelRoot.transform.forward, panelRoot.transform.position);
                float enter;
                if (plane.Raycast(new Ray(ptr.position, ptr.forward), out enter) && enter > 0.05f && enter < 5.5f)
                {
                    Vector3 worldHit = ptr.position + ptr.forward * enter;
                    Vector3 localHit = panelRoot.transform.InverseTransformPoint(worldHit);
                    if (Mathf.Abs(localHit.x) <= DlgW * 0.56f && Mathf.Abs(localHit.y) <= DlgH * 0.56f)
                    {
                        dlgLaser.enabled = true;
                        dlgLaser.SetPosition(0, ptr.position);
                        dlgLaser.SetPosition(1, worldHit);
                        if (dlgCursor != null)
                        {
                            dlgCursor.gameObject.SetActive(true);
                            dlgCursor.localPosition = new Vector3(localHit.x, localHit.y, -0.022f);
                        }
                        Vector2 pt = new Vector2(localHit.x, localHit.y);
                        if (node.choices != null && node.choices.Length > 0)
                        {
                            for (int i = 0; i < Mathf.Min(node.choices.Length, choiceBtns.Length); i++)
                            {
                                if (choiceBtns[i].localRect.Contains(pt)) { newHover = i; break; }
                            }
                        }
                        else if (nextBtn != null && nextBtn.localRect.Contains(pt))
                        {
                            newHoverNext = true;
                        }
                    }
                    else
                    {
                        dlgLaser.enabled = false;
                        if (dlgCursor != null) dlgCursor.gameObject.SetActive(false);
                    }
                }
                else
                {
                    dlgLaser.enabled = false;
                    if (dlgCursor != null) dlgCursor.gameObject.SetActive(false);
                }
            }

            if (newHover != hoverChoice || newHoverNext != hoverNext)
            {
                hoverChoice = newHover;
                hoverNext = newHoverNext;
                if (hoverChoice >= 0)
                {
                    choiceSel = hoverChoice;
                    ZothHaptics.PulseRight(0.08f, 0.02f);
                }
                RenderNode();
            }

            // Branching choice navigation (Left Stick Up/Down or Left Y)
            if (node.choices != null && node.choices.Length > 0)
            {
                Vector2 ls = Vector2.zero;
                if (dl.isValid) dl.TryGetFeatureValue(CommonUsages.primary2DAxis, out ls);
                bool stickMove = Mathf.Abs(ls.y) > 0.55f;
                bool yBtn = Btn(dl, CommonUsages.secondaryButton);

                if (stickMove && !prevStickMove)
                {
                    choiceSel = (choiceSel + (ls.y < 0f ? 1 : -1) + node.choices.Length) % node.choices.Length;
                    hoverChoice = -1;
                    RenderNode();
                    if (ZothRuntime.I != null) ZothRuntime.Play2D(ZothRuntime.I.Sfx("talk"), 0.16f);
                }
                else if (yBtn && !prevY)
                {
                    choiceSel = (choiceSel + 1) % node.choices.Length;
                    hoverChoice = -1;
                    RenderNode();
                    if (ZothRuntime.I != null) ZothRuntime.Play2D(ZothRuntime.I.Sfx("talk"), 0.16f);
                }
                prevStickMove = stickMove;
                prevY = yBtn;
            }

            bool trig = Btn(dr, CommonUsages.triggerButton) || Btn(dl, CommonUsages.triggerButton);
            bool btnA = Btn(dr, CommonUsages.primaryButton);
            bool btnB = Btn(dr, CommonUsages.secondaryButton);
            bool confirm = (trig && !prevTrig) || (btnA && !prevA);
            bool cancel = btnB && !prevB;
            prevTrig = trig; prevA = btnA; prevB = btnB;

            if (cancel) { CloseDialogue(); return; }
            if (confirm)
            {
                if (node.choices != null && node.choices.Length > 0)
                {
                    var ch = node.choices[Mathf.Clamp(choiceSel, 0, node.choices.Length - 1)];
                    if (ch.onPick != null) ch.onPick();
                    if (!string.IsNullOrEmpty(ch.nextNode)) ShowNode(ch.nextNode);
                    else CloseDialogue();
                }
                else
                {
                    var done = node.onDone;
                    string nxt = node.nextNode;
                    if (done != null) done();
                    if (!string.IsNullOrEmpty(nxt)) ShowNode(nxt);
                    else CloseDialogue();
                }
            }
        }

        static bool Btn(InputDevice d, InputFeatureUsage<bool> u)
        {
            bool v;
            return d.isValid && d.TryGetFeatureValue(u, out v) && v;
        }
    }
}
