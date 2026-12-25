using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Zoth
{
    // =====================================================================
    // ZothRadar — Authentic circular golden radar minimap from 1nc0gn30.si
    // World of Zoth (top-right radar in the web game), mounted diegetically
    // beside the left wrist HUD in VR.
    //
    // Displays:
    //   * 3 concentric gold rings + crosshair + rotating sweep needle
    //   * Player center triangle (bone white)
    //   * NPC agents (gold dots), live crimson enemies (red dots),
    //     portals (cyan dots), active quest marker (bright core dot)
    //
    // Zero per-frame allocations (reuses pre-allocated blip transforms).
    // =====================================================================
    public class ZothRadar : MonoBehaviour
    {
        public static ZothRadar I;

        const float RadiusM = 0.106f;   // crisp upper-right peripheral radar radius at 1.55 m
        const float RangeW = 48f;       // world-space radar range in metres
        const int MaxBlips = 28;

        Transform sweepNeedle;
        Transform northPivot;
        TextMeshPro northTmp, radarInfoTmp;
        float infoTick;
        Transform[] blipT;
        MeshRenderer[] blipMr;
        Material matGold, matRed, matCyan, matCore;
        Renderer[] allRenderers;
        bool visible;

        public static ZothRadar Attach(Transform headParent)
        {
            if (I != null) return I;
            var go = new GameObject("ZothRadar");
            if (headParent != null) go.transform.SetParent(headParent, false);
            // Upper-right peripheral HUD corner (matches 1nc0gn30.si top-right radar)
            go.transform.localPosition = new Vector3(0.56f, 0.30f, 1.55f);
            go.transform.localRotation = Quaternion.Euler(0f, 14f, 0f);
            I = go.AddComponent<ZothRadar>();
            return I;
        }

        public void SetVisible(bool on)
        {
            if (visible == on || allRenderers == null) return;
            visible = on;
            for (int i = 0; i < allRenderers.Length; i++)
                if (allRenderers[i] != null) allRenderers[i].enabled = on;
        }

        void Awake()
        {
            I = this;
            BuildRadar();
        }

        void BuildRadar()
        {
            var rends = new List<Renderer>(MaxBlips + 4);

            // Dark obsidian backing disc (Zoth/Solid)
            var sb = new SolidBuf();
            sb.AddBox(new Vector3(0f, 0f, 0.004f), new Vector3(RadiusM * 2.15f, RadiusM * 2.15f, 0.004f));
            var bg = new GameObject("bg");
            bg.transform.SetParent(transform, false);
            bg.AddComponent<MeshFilter>().sharedMesh = sb.Build("radarBg");
            var bgMr = bg.AddComponent<MeshRenderer>();
            var bgMat = ZothMat.Surfaces("radarBgMat", ZothPal.DDG, 100f, 200f);
            bgMat.SetColor("_Color", new Color(0.004f, 0.003f, 0.002f, 1f));
            bgMat.SetFloat("_Bump", 0f); bgMat.SetFloat("_Wet", 0f); bgMat.SetFloat("_Win", 0f);
            bgMr.sharedMaterial = bgMat;
            rends.Add(bgMr);

            // Concentric gold rings + crosshairs + center player triangle (Zoth/Lattice)
            var lb = new LineBuf();
            var ring = new List<float>();
            ZothGeo.Ring(ring, 0f, 0f, 0f, RadiusM, 28, 1, 'z');
            lb.AddFlat(ring, ZothPal.GD);
            ring.Clear();
            ZothGeo.Ring(ring, 0f, 0f, 0f, RadiusM * 0.66f, 22, 1, 'z');
            lb.AddFlat(ring, ZothPal.DG);
            ring.Clear();
            ZothGeo.Ring(ring, 0f, 0f, 0f, RadiusM * 0.33f, 16, 1, 'z');
            lb.AddFlat(ring, ZothPal.DDG);

            // Crosshairs
            lb.Add(-RadiusM, 0f, 0f, RadiusM, 0f, 0f, ZothPal.DDG);
            lb.Add(0f, -RadiusM, 0f, 0f, RadiusM, 0f, ZothPal.DDG);

            // Center player chevron (pointing +Y = forward)
            float ch = 0.0065f;
            lb.Add(0f, ch, -0.001f, -ch * 0.7f, -ch * 0.7f, -0.001f, ZothPal.BONE);
            lb.Add(0f, ch, -0.001f,  ch * 0.7f, -ch * 0.7f, -0.001f, ZothPal.BONE);
            lb.Add(-ch * 0.7f, -ch * 0.7f, -0.001f, ch * 0.7f, -ch * 0.7f, -0.001f, ZothPal.BONE);

            var ringsGo = new GameObject("rings");
            ringsGo.transform.SetParent(transform, false);
            ringsGo.AddComponent<MeshFilter>().sharedMesh = lb.Build("radarRings");
            var rMr = ringsGo.AddComponent<MeshRenderer>();
            rMr.sharedMaterial = ZothMat.Lines("radarRingMat", Color.white, 0.85f, 50f, 120f, 0.1f);
            rends.Add(rMr);

            // Rotating radar sweep line
            var slb = new LineBuf();
            slb.Add(0f, 0f, -0.001f, 0f, RadiusM * 0.96f, -0.001f, ZothPal.GD);
            var sweepGo = new GameObject("sweep");
            sweepGo.transform.SetParent(transform, false);
            sweepGo.AddComponent<MeshFilter>().sharedMesh = slb.Build("radarSweep");
            var sMr = sweepGo.AddComponent<MeshRenderer>();
            sMr.sharedMaterial = ZothMat.Lines("radarSweepMat", Color.white, 0.75f, 50f, 120f, 0f);
            sweepNeedle = sweepGo.transform;
            rends.Add(sMr);

            // Reusable blip pool (tiny quads using Zoth/Lattice)
            matGold = ZothMat.Lines("blipGold", ZothPal.GD, 1.0f, 50f, 120f, 0f);
            matRed  = ZothMat.Lines("blipRed",  ZothPal.RED, 1.15f, 50f, 120f, 0f);
            matCyan = ZothMat.Lines("blipCyan", ZothPal.Hex("#22d3ee"), 1.0f, 50f, 120f, 0f);
            matCore = ZothMat.Lines("blipCore", ZothPal.CORE, 1.25f, 50f, 120f, 0.25f);

            var blipMesh = new LineBuf();
            float bs = 0.0032f;
            blipMesh.Add(-bs, -bs, 0f, bs,  bs, 0f, Color.white);
            blipMesh.Add(-bs,  bs, 0f, bs, -bs, 0f, Color.white);
            blipMesh.Add(-bs, 0f, 0f, bs, 0f, 0f, Color.white);
            var bm = blipMesh.Build("radarBlip");

            blipT = new Transform[MaxBlips];
            blipMr = new MeshRenderer[MaxBlips];
            for (int i = 0; i < MaxBlips; i++)
            {
                var bgo = new GameObject("blip." + i);
                bgo.transform.SetParent(transform, false);
                bgo.AddComponent<MeshFilter>().sharedMesh = bm;
                var mr = bgo.AddComponent<MeshRenderer>();
                mr.sharedMaterial = matGold;
                mr.enabled = false;
                blipT[i] = bgo.transform;
                blipMr[i] = mr;
                rends.Add(mr);
            }

            // Crisp SDF Rotating North Rim Marker & Live Threat/NPC Micro-Readout
            var np = new GameObject("northMarker");
            np.transform.SetParent(transform, false);
            northPivot = np.transform;
            northTmp = ZothUI.CreateText(northPivot, "northN", "N", new Vector3(0f, RadiusM + 0.015f, -0.004f),
                0.045f, 0.032f, 0.24f, TextAlignmentOptions.Center, new Color(0.24f, 0.96f, 1.0f, 1f), true, false);
            var nRend = northTmp.GetComponent<Renderer>();
            if (nRend != null) rends.Add(nRend);

            radarInfoTmp = ZothUI.CreateText(transform, "radarInfo", "RADAR READY", new Vector3(0f, -RadiusM - 0.026f, -0.004f),
                0.28f, 0.038f, 0.22f, TextAlignmentOptions.Center, ZothPal.GD, true, true, 0.14f);
            var iRend = radarInfoTmp.GetComponent<Renderer>();
            if (iRend != null) rends.Add(iRend);

            allRenderers = rends.ToArray();
            visible = false;
            SetVisible(true);
        }

        void Update()
        {
            if (!visible) return;
            var rt = ZothRuntime.I;
            if (rt == null || rt.head == null || rt.current == null) return;

            if (sweepNeedle != null)
                sweepNeedle.localRotation = Quaternion.Euler(0f, 0f, -Time.time * 75f);

            Vector3 pLocal = rt.current.ToLocal(rt.head.position);
            Vector3 fwd = Vector3.ProjectOnPlane(rt.head.forward, Vector3.up);
            float yawRad = fwd.sqrMagnitude > 0.001f ? Mathf.Atan2(fwd.x, fwd.z) : 0f;
            float cosY = Mathf.Cos(yawRad), sinY = Mathf.Sin(yawRad);

            if (northPivot != null)
            {
                // Rotate N marker to point toward world North (+Z) relative to player heading
                float northRx = -sinY;
                float northRy =  cosY;
                northPivot.localPosition = new Vector3(northRx * (RadiusM + 0.015f), northRy * (RadiusM + 0.015f), -0.004f);
                if (northTmp != null) northTmp.transform.localPosition = Vector3.zero;
            }

            int used = 0;
            int enemyCount = 0, npcCount = 0;
            string zId = rt.current.id;

            // 1. Active Quest Marker (bright white-gold core blip)
            if (ZothGame.I != null && ZothGame.I.HasMarker && ZothGame.I.MarkerZone == zId)
                PlaceBlip(ref used, ZothGame.I.MarkerLocal, pLocal, cosY, sinY, matCore, 1.55f);

            // 2. Live Crimson Enemies (red blips)
            if (ZothCombat.I != null)
            {
                var ens = ZothCombat.I.enemies;
                for (int i = 0; i < ens.Count && used < MaxBlips; i++)
                {
                    var e = ens[i];
                    if (!e.alive || e.zone != zId) continue;
                    enemyCount++;
                    PlaceBlip(ref used, e.homeLocal, pLocal, cosY, sinY, matRed, e.boss ? 1.45f : 1.0f);
                }
            }

            // 3. NPCs in zone (gold blips)
            for (int i = 0; i < ZothAgents.Count && used < MaxBlips; i++)
            {
                var a = ZothAgents.Roster[i];
                if (a.zone != zId) continue;
                npcCount++;
                PlaceBlip(ref used, new Vector3(a.x, 0f, a.z), pLocal, cosY, sinY, matGold, 0.9f);
            }

            // 4. Portals (cyan blips)
            var ps = rt.current.portals;
            for (int i = 0; i < ps.Count && used < MaxBlips; i++)
            {
                if (ps[i].locked) continue;
                PlaceBlip(ref used, ps[i].pos, pLocal, cosY, sinY, matCyan, 0.85f);
            }

            for (int i = used; i < MaxBlips; i++)
                if (blipMr[i].enabled) blipMr[i].enabled = false;

            infoTick -= Time.deltaTime;
            if (infoTick <= 0f && radarInfoTmp != null)
            {
                infoTick = 0.25f;
                radarInfoTmp.text = enemyCount > 0
                    ? string.Format("<color=#FF6B6B>{0} HOSTILE</color>  •  {1} NPC", enemyCount, npcCount)
                    : string.Format("<color=#38E8FF>SAFE ZONE</color>  •  {0} NPC", npcCount);
            }
        }

        void PlaceBlip(ref int idx, Vector3 targetLocal, Vector3 pLocal, float cosY, float sinY, Material mat, float scale)
        {
            if (idx >= MaxBlips) return;
            float dx = targetLocal.x - pLocal.x;
            float dz = targetLocal.z - pLocal.z;
            // Rotate into player-heading space (up on radar = forward)
            float rx =  dx * cosY - dz * sinY;
            float ry =  dx * sinY + dz * cosY;

            Vector2 v = new Vector2(rx, ry) / RangeW;
            if (v.sqrMagnitude > 0.92f) v = v.normalized * 0.96f;

            var t = blipT[idx];
            t.localPosition = new Vector3(v.x * RadiusM, v.y * RadiusM, -0.002f);
            t.localScale = Vector3.one * scale;
            var mr = blipMr[idx];
            if (mr.sharedMaterial != mat) mr.sharedMaterial = mat;
            if (!mr.enabled) mr.enabled = true;
            idx++;
        }
    }
}
