using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;

namespace Zoth
{
    // Bridges the cine system to the live world. ZothCine owns the shots, cards and subtitles and
    // never touches the rig or the cast itself - everything it needs goes through this host.
    // It also owns the two controls the original build gives the player over cutscenes: skip and replay.
    public class ZothCineApp : ZothCineHost
    {
        readonly ZothRuntime rt;
        ZothCine cine;
        readonly List<GameObject> cast = new List<GameObject>();
        ZothBody body;
        bool prevMenu, prevSkip, prevNext;

        public ZothCineApp(ZothRuntime runtime) { rt = runtime; }
        public void Bind(ZothCine c) { cine = c; }
        public ZothCine Cine { get { return cine; } }

        // ---- ZothCineHost ----
        public override void EnterZone(string zoneId, bool cinematic)
        {
            if (rt == null || string.IsNullOrEmpty(zoneId)) return;
            ZothZone z;
            if (!rt.zones.TryGetValue(zoneId, out z) || z == null) return;
            rt.SetZone(z, z.spawn, z.spawnYaw, false);
        }

        public override void SetPlayerVisible(bool visible)
        {
            if (body == null) body = Object.FindFirstObjectByType<ZothBody>(FindObjectsInactive.Include);
            if (body == null) return;
            var rs = body.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++) rs[i].enabled = visible;
        }

        public override Vector3 PlayerPosition
        {
            get { return rt != null && rt.rig != null ? rt.rig.position : Vector3.zero; }
        }

        // Places real pixel-art sprites for "me" (1nc0gn30 sleeping under Rest Tree / standing),
        // "copy" (crimson-tinted 03ng0cn1), and all 20 named agents during cutscenes.
        public override void PlaceCast(string agentId, float x, float z, string pose)
        {
            if (rt == null || rt.current == null || string.IsNullOrEmpty(agentId)) return;

            if (agentId == "me" || agentId == "copy")
            {
                bool isSleep = agentId == "me" && pose == "sleep";
                var go = new GameObject("cine." + agentId);
                go.transform.SetParent(rt.current.root.transform, false);
                float gy = rt.current.h(x, z);
                go.transform.localPosition = new Vector3(x, gy, z);
                Transform hp, ex;
                Material gm;
                Color col = agentId == "copy" ? ZothPal.RED : ZothPal.GD;
                var model = ZothAgentArt.BuildCharacterModel(go.transform, agentId, col, agentId == "copy", out hp, out ex, out gm,
                    agentId == "me" ? (ZothUI.ArmorPalette?)ZothUI.CurrentArmor : null);
                if (isSleep && model != null)
                {
                    // Resting pose leaning peacefully beneath the Rest Tree
                    model.transform.localPosition = new Vector3(0f, 0.12f, 0f);
                    model.transform.localRotation = Quaternion.Euler(-55f, 18f, 0f);
                }
                cast.Add(go);
                return;
            }

            AgentDef def = new AgentDef();
            def.id = agentId;
            def.zone = rt.current.id;
            def.x = x;
            def.z = z;
            def.face = 0f;
            def.hasFace = false;
            def.pitch = 100;

            GameObject ago = ZothAgentArt.Has(agentId)
                ? ZothAgentArt.Place(rt.current.root, def, rt.current.h(x, z))
                : ZothAgents.Build(rt.current.root, def, rt.current.h(x, z));
            if (ago == null) return;
            cast.Add(ago);

            ZothAgentArt.SetPose(agentId, pose);
        }

        public override void ClearCast()
        {
            for (int i = 0; i < cast.Count; i++)
                if (cast[i] != null) Object.Destroy(cast[i]);
            cast.Clear();
        }

        // ---- native VR cutscene controls: A / Trigger advances shot, B skips, Menu replays intro ----
        public void Tick()
        {
            if (cine == null) return;

            // Left Menu is reserved in v4.0+ for the Quick Comfort & Controls Overlay (which also provides Replay Intro).
            bool menu = Held(XRNode.RightHand, CommonUsages.menuButton);
            bool skipBtn = Held(XRNode.RightHand, CommonUsages.secondaryButton) || Held(XRNode.LeftHand, CommonUsages.primary2DAxisClick);
            bool nextBtn = Held(XRNode.RightHand, CommonUsages.primaryButton) || Held(XRNode.RightHand, CommonUsages.triggerButton);

            if (cine.Playing)
            {
                if (skipBtn && !prevSkip) cine.Skip();
                else if (nextBtn && !prevNext) cine.NextShot();
            }
            else if (menu && !prevMenu)
            {
                cine.Play("intro");
                Debug.LogError("[Zoth] intro cine replayed from the menu button");
            }

            prevMenu = menu;
            prevSkip = skipBtn;
            prevNext = nextBtn;
        }

        static bool Held(XRNode node, InputFeatureUsage<bool> use)
        {
            var d = InputDevices.GetDeviceAtXRNode(node);
            bool v = false;
            if (d.isValid) d.TryGetFeatureValue(use, out v);
            return v;
        }
    }
}
