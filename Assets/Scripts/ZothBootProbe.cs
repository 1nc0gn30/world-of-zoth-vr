using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR;

// Diagnostic probe: proves how far Unity's boot gets on device.
// Every line is Debug.LogError so it survives logcat filtering.
public static class ZothBootProbe
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void AtSubsystemRegistration()
    {
        Debug.LogError("ZOTHPROBE: SubsystemRegistration (engine booted, scene not yet loaded)");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    static void AtBeforeSplashScreen()
    {
        Debug.LogError("ZOTHPROBE: BeforeSplashScreen");
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AtAfterSceneLoad()
    {
        var s = SceneManager.GetActiveScene();
        Debug.LogError("ZOTHPROBE: AfterSceneLoad scene='" + s.name + "' valid=" + s.IsValid() +
                       " roots=" + (s.IsValid() ? s.rootCount : -1) +
                       " xrDeviceActive=" + XRSettings.isDeviceActive +
                       " xrLoadedDevice='" + XRSettings.loadedDeviceName + "'" +
                       " cams=" + Camera.allCamerasCount);
        var go = new GameObject("ZothProbe");
        Object.DontDestroyOnLoad(go);
        go.AddComponent<ZothProbeRunner>();
    }
}

public class ZothProbeRunner : MonoBehaviour
{
    int frames;
    float t;
    bool didCensus;

    void Awake()
    {
        Debug.LogError("ZOTHPROBE: runner Awake, xrDeviceActive=" + XRSettings.isDeviceActive +
                       " loaded='" + XRSettings.loadedDeviceName + "'");
    }

    void Update()
    {
        frames++;
        t += Time.unscaledDeltaTime;
        if (frames == 1 || frames % 300 == 0)
        {
            Debug.LogError(string.Format(
                "ZOTHPROBE: frame={0} t={1:F1}s xrActive={2} dev='{3}' cams={4}",
                frames, t, XRSettings.isDeviceActive, XRSettings.loadedDeviceName, Camera.allCamerasCount));
        }
        if (!didCensus && t > 7f) { didCensus = true; Census(); }
    }

    static Camera Cam()
    {
        var c = Camera.main;
        if (c != null) return c;
        var all = Camera.allCameras;
        return all.Length > 0 ? all[0] : null;
    }

    static string MInfo(Material m)
    {
        if (m == null) return "mat=null";
        var sb = new StringBuilder();
        sb.Append("mat='").Append(m.name).Append("' shader='")
          .Append(m.shader != null ? m.shader.name : "NULL").Append("' q=").Append(m.renderQueue);
        try
        {
            if (m.HasProperty("_Tint")) sb.Append(" _Tint=").Append(m.GetColor("_Tint"));
            if (m.HasProperty("_Intensity")) sb.Append(" _Intensity=").Append(m.GetFloat("_Intensity"));
            if (m.HasProperty("_Color")) sb.Append(" _Color=").Append(m.GetColor("_Color"));
            if (m.HasProperty("_Accent")) sb.Append(" _Accent=").Append(m.GetColor("_Accent"));
            if (m.HasProperty("_Amount")) sb.Append(" _Amount=").Append(m.GetFloat("_Amount"));
        }
        catch (System.Exception) { }
        return sb.ToString();
    }

    // Names whatever geometry sits on top of the camera: a renderer whose world bounds
    // ENCLOSE the camera position fills the whole field of view by definition.
    void Census()
    {
        var cam = Cam();
        if (cam == null) { Debug.LogError("ZOTHPROBE: CENSUS no camera"); return; }
        var rs = Object.FindObjectsOfType<Renderer>();
        Debug.LogError(string.Format(
            "ZOTHPROBE: CENSUS cam='{0}' pos={1} rot={2} clear={3} bg={4} fov={5} near={6} far={7} mask={8} stereoEye={9} target={10}",
            cam.name, cam.transform.position, cam.transform.eulerAngles, cam.clearFlags, cam.backgroundColor,
            cam.fieldOfView, cam.nearClipPlane, cam.farClipPlane, cam.cullingMask, cam.stereoTargetEye,
            cam.targetTexture == null ? "null" : cam.targetTexture.name));
        Debug.LogError(string.Format(
            "ZOTHPROBE: CENSUS renderers={0} skybox='{1}' ambMode={2} ambLight={3} ambInt={4} fog={5}",
            rs.Length, RenderSettings.skybox == null ? "null" : RenderSettings.skybox.name,
            RenderSettings.ambientMode, RenderSettings.ambientLight, RenderSettings.ambientIntensity, RenderSettings.fog));

        var cp = cam.transform.position;
        var list = new List<Renderer>(rs);
        list.Sort((a, b) => Vector3.Distance(cp, a.bounds.ClosestPoint(cp))
                            .CompareTo(Vector3.Distance(cp, b.bounds.ClosestPoint(cp))));
        int enclose = 0, near1 = 0;
        for (int i = 0; i < list.Count; i++)
        {
            float d = Vector3.Distance(cp, list[i].bounds.ClosestPoint(cp));
            if (list[i].bounds.Contains(cp) && list[i].enabled) enclose++;
            if (d < 1f) near1++;
        }
        Debug.LogError(string.Format("ZOTHPROBE: CENSUS enclosing={0} within1m={1}", enclose, near1));

        int shown = 0;
        for (int i = 0; i < list.Count && shown < 10; i++)
        {
            var r = list[i];
            if (!r.enabled) continue;
            float d = Vector3.Distance(cp, r.bounds.ClosestPoint(cp));
            Debug.LogError(string.Format("ZOTHPROBE: CENSUS[{0}] '{1}' d={2:F3} encloses={3} size={4} {5}",
                shown, r.name, d, r.bounds.Contains(cp), r.bounds.size, MInfo(r.sharedMaterial)));
            shown++;
        }

        // the agent art layer gets its own sweep: every NPC billboard wears a material
        // named 'agent.<id>.art' (shader Zoth/Agent) and its name plate shares
        // 'agentNames'. Reported every boot, so a stripped shader or an unimported
        // sheet can never pass unnoticed again.
        int art = 0, plates = 0;
        var ag = new StringBuilder("ZOTHPROBE: AGENTS");
        for (int i = 0; i < rs.Length; i++)
        {
            var m = rs[i].sharedMaterial;
            if (m == null) continue;
            if (m.name.StartsWith("agent."))
            {
                art++;
                if (art <= 6)
                    ag.Append(" [").Append(m.name).Append(" @").Append(rs[i].transform.position.ToString("F1"))
                      .Append(" yaw=").Append(rs[i].transform.rotation.eulerAngles.y.ToString("F0")).Append("]");
            }
            else if (m.name == "agentNames")
            {
                plates++;
                if (plates <= 2)
                    ag.Append(" [plate @").Append(rs[i].transform.position.ToString("F1"))
                      .Append(" scale=").Append(rs[i].transform.lossyScale.x.ToString("F2")).Append("]");
            }
        }
        ag.Append(" billboards=").Append(art).Append(" plates=").Append(plates);
        Debug.LogError(ag.ToString());
    }
}