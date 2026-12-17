// Staging only (not delivered). Real-time captures, collision tests and frame timing
// inside a standalone player. Activated with: -a07out <dir> [-a07tag name]
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

public class StageRunner : MonoBehaviour {
    string outDir, tag = "live";
    readonly StringBuilder log = new StringBuilder();

    IEnumerator Start() {
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++) {
            if (args[i] == "-a07out") outDir = args[i + 1];
            if (args[i] == "-a07tag") tag = args[i + 1];
        }
        if (string.IsNullOrEmpty(outDir)) yield break;
        if (System.Array.IndexOf(args, "-a07rec") >= 0) {
            // recommended scene lighting for integration (see ENV_STATUS.md)
            RenderSettings.ambientLight = new Color(0.045f, 0.052f, 0.066f);
            RenderSettings.fogColor = new Color(0.035f, 0.05f, 0.065f);
            RenderSettings.fogDensity = 0.012f;
        }
        Directory.CreateDirectory(outDir);
        QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
        Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
        for (int i = 0; i < 90; i++) yield return null;
        log.AppendLine($"# Airlock07 staging run '{tag}'");
        log.AppendLine($"device: {SystemInfo.deviceModel} | GPU {SystemInfo.graphicsDeviceName} ({SystemInfo.graphicsDeviceType}) | CPU {SystemInfo.processorType} x{SystemInfo.processorCount} | RAM {SystemInfo.systemMemorySize} MB");
        log.AppendLine($"render size: {Screen.width}x{Screen.height}, vsync off, targetFrameRate -1, Unity {Application.unityVersion}");
        var rpa = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        log.AppendLine($"{(rpa != null && rpa.name == "DeckPipeline" ? "PASS" : "FAIL")}  standalone GraphicsSettings.currentRenderPipeline = {(rpa ? rpa.name : "NONE")}; quality '{QualitySettings.names[QualitySettings.GetQualityLevel()]}' override = {(QualitySettings.renderPipeline ? QualitySettings.renderPipeline.name : "none")}");

        var cam = Camera.main;
        var shots = new (string, Vector3, Vector3)[] {
            ("01_spawn",           new Vector3(0.55f, 1.66f, -4.8f), new Vector3(0, 0, 0)),
            ("02_bay",             new Vector3(-0.5f, 1.66f, 3.3f),  new Vector3(6, -58, 0)),
            ("03_recess",          new Vector3(0.3f, 1.66f, 3.6f),   new Vector3(4, 55, 0)),
            ("04_threshold",       new Vector3(-0.2f, 1.66f, 9.6f),  new Vector3(3, 12, 0)),
            ("05_door_close",      new Vector3(0.15f, 1.66f, 12.2f), new Vector3(-6, 0, 0)),
            ("06_panel_close",     new Vector3(0.95f, 1.66f, 12.55f),new Vector3(20, 58, 0)),
            ("07_rear",            new Vector3(-0.3f, 1.66f, -5.2f), new Vector3(2, 180, 0)),
            ("08_bay_detail",      new Vector3(-2.2f, 1.45f, 4.3f),  new Vector3(14, -115, 0)),
            ("09_bay_up",          new Vector3(-0.9f, 1.66f, 2.0f),  new Vector3(-14, -48, 0)),
            ("10_shaft_glass",     new Vector3(1.25f, 1.66f, 5.5f),  new Vector3(2, 84, 0)),
            ("11_floor_mid",       new Vector3(0.2f, 1.66f, -1.0f),  new Vector3(24, 4, 0)),
        };
        foreach (var s in shots) {
            cam.transform.SetPositionAndRotation(s.Item2, Quaternion.Euler(s.Item3));
            for (int i = 0; i < 20; i++) yield return null;
            yield return new WaitForEndOfFrame();
            var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); tex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, $"{tag}_{s.Item1}.png"), tex.EncodeToPNG());
            Destroy(tex);
        }

        // diagnostics: view from the ledge (beyond the glass) and the same window view with glass hidden
        cam.transform.SetPositionAndRotation(new Vector3(2.8f, 1.66f, 5.5f), Quaternion.Euler(2, 90, 0));
        for (int i = 0; i < 15; i++) yield return null; yield return new WaitForEndOfFrame(); Grab("12_ledge_out");
        var glass = new List<Renderer>();
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) if (r.sharedMaterial && r.sharedMaterial.name == "M_Glass") { glass.Add(r); r.enabled = false; }
        cam.transform.SetPositionAndRotation(shots[9].Item2, Quaternion.Euler(shots[9].Item3));
        for (int i = 0; i < 15; i++) yield return null; yield return new WaitForEndOfFrame(); Grab("13_shaft_noglass");
        foreach (var r in glass) r.enabled = true;
        // diagnostics: which reflection probes do key renderers actually receive?
        foreach (var rp in FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
            log.AppendLine($"INFO  probe '{rp.name}' mode={rp.mode} tex={(rp.texture ? rp.texture.name : "null")} custom={(rp.customBakedTexture ? rp.customBakedTexture.name : "null")} bounds={rp.bounds} enabled={rp.enabled && rp.gameObject.activeInHierarchy}");
        var info = new List<UnityEngine.Rendering.ReflectionProbeBlendInfo>();
        foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) {
            if (!(r.name.EndsWith("_Glass") || r.name == "Floor_Floor" || r.name == "Floor_FloorSmooth")) continue;
            r.GetClosestReflectionProbes(info);
            var sb = new StringBuilder();
            foreach (var bi in info) sb.Append($"{bi.probe.name}:{bi.weight:F2} ");
            log.AppendLine($"INFO  renderer '{r.name}' usage={r.reflectionProbeUsage} bounds={r.bounds.center}/{r.bounds.size} probes=[{sb}]");
        }
        log.AppendLine($"INFO  RenderSettings.defaultReflectionMode={RenderSettings.defaultReflectionMode} customReflection={(RenderSettings.customReflectionTexture ? RenderSettings.customReflectionTexture.name : "null")}");
        var seal = GameObject.Find("Seal");
        if (seal) seal.SetActive(false);
        yield return LeakScan(cam, "unsealed shell (diagnostic: gaps the Seal hides)", true);
        if (seal) seal.SetActive(true);
        yield return LeakScan(cam, "as delivered", false);

        Screen.SetResolution(1440, 900, FullScreenMode.Windowed);
        for (int i = 0; i < 40; i++) yield return null;
        cam.transform.SetPositionAndRotation(shots[0].Item2, Quaternion.Euler(shots[0].Item3));
        for (int i = 0; i < 20; i++) yield return null;
        yield return new WaitForEndOfFrame();
        { var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
          tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); tex.Apply();
          File.WriteAllBytes(Path.Combine(outDir, $"{tag}_01_spawn_{Screen.width}x{Screen.height}.png"), tex.EncodeToPNG()); Destroy(tex); }
        Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
        for (int i = 0; i < 40; i++) yield return null;

        Collisions();

        // ---- performance: static spawn view, then a scripted walk ----
        cam.transform.SetPositionAndRotation(shots[0].Item2, Quaternion.identity);
        for (int i = 0; i < 60; i++) yield return null;
        var stat = new List<float>();
        float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < 8f) { yield return null; stat.Add(Time.unscaledDeltaTime); }
        Report("spawn view, static 8 s", stat);

        var walk = new List<float>();
        t0 = Time.realtimeSinceStartup; const float dur = 20f;
        while (true) {
            float t = (Time.realtimeSinceStartup - t0) / dur; if (t > 1) break;
            float z = Mathf.Lerp(-4.8f, 13.2f, t);
            float yaw = 0;
            if (z > 2.5f && z < 5.5f) yaw = -60 * Mathf.Sin((z - 2.5f) / 3f * Mathf.PI);
            else if (z > 5.5f && z < 8.5f) yaw = 60 * Mathf.Sin((z - 5.5f) / 3f * Mathf.PI);
            else if (z > 11.5f) yaw = 35 * Mathf.Sin((z - 11.5f) / 1.7f * Mathf.PI * 0.5f);
            cam.transform.SetPositionAndRotation(new Vector3(Mathf.Lerp(0.55f, 0.4f, t), 1.66f + Mathf.Sin(t * 60) * 0.012f, z), Quaternion.Euler(2, yaw, 0));
            yield return null; walk.Add(Time.unscaledDeltaTime);
        }
        Report("scripted walk spawn -> door, 20 s, looks into bay/recess/panel", walk);

        File.WriteAllText(Path.Combine(outDir, $"{tag}_report.txt"), log.ToString());
        Application.Quit();
    }

    void Grab(string name) {
        var tex = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0); tex.Apply();
        File.WriteAllBytes(Path.Combine(outDir, $"{tag}_{name}.png"), tex.EncodeToPNG()); Destroy(tex);
    }

    // Staging strips the skybox shader, so any gap in the shell renders magenta. Scan many views for it.
    IEnumerator LeakScan(Camera cam, string label, bool save) {
        var rt = new RenderTexture(320, 180, 24); var prev = cam.targetTexture; cam.targetTexture = rt;
        var tex = new Texture2D(320, 180, TextureFormat.RGB24, false);
        var pts = new[] { new Vector3(0.55f, 1.66f, -4.8f), new Vector3(0, 1.66f, 1f), new Vector3(-0.8f, 1.66f, 5.5f), new Vector3(-3f, 1.6f, 5f), new Vector3(0.5f, 1.66f, 11f) };
        int views = 0, leaky = 0; long px = 0; var where = new StringBuilder();
        foreach (var p in pts) for (int yaw = 0; yaw < 360; yaw += 45) foreach (int pitch in new[] { -50, -20, 10 }) {
            cam.transform.SetPositionAndRotation(p, Quaternion.Euler(pitch, yaw, 0));
            cam.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 320, 180), 0, 0); tex.Apply(); RenderTexture.active = null;
            int n = 0; foreach (var c in tex.GetPixels32()) if (c.r > 200 && c.g < 60 && c.b > 200) n++;
            views++; if (n > 0) { leaky++; px += n; if (where.Length < 600) where.Append($" [{p} yaw{yaw} pitch{pitch}: {n}px]");
                if (save && leaky <= 12) File.WriteAllBytes(Path.Combine(outDir, $"leak_{leaky:00}_{p.x:F1}_{p.z:F1}_y{yaw}_p{pitch}.png"), tex.EncodeToPNG()); }
            if (views % 10 == 0) yield return null;
        }
        cam.targetTexture = prev; Destroy(rt); Destroy(tex);
        log.AppendLine(save ? $"INFO  sky-leak scan, {label}: leaky views={leaky}/{views}, pixels={px}{where}"
                            : $"{(leaky == 0 ? "PASS" : "FAIL")}  sky-leak scan, {label} ({views} views from 5 points; staging strips the sky shader so any gap shows magenta): leaky views={leaky}, pixels={px}{where}");
    }

    void Report(string name, List<float> dts) {
        if (dts.Count < 5) { log.AppendLine($"{name}: too few frames"); return; }
        var ms = dts.Skip(3).Select(d => d * 1000f).OrderBy(x => x).ToList();
        float total = ms.Sum();
        float avgFps = ms.Count / (total / 1000f);
        float P(float p) => ms[Mathf.Clamp((int)(p * (ms.Count - 1)), 0, ms.Count - 1)];
        log.AppendLine($"\n## {name}");
        log.AppendLine($"frames {ms.Count}, avg {avgFps:F1} fps, median {P(.5f):F2} ms ({1000 / P(.5f):F0} fps), p95 {P(.95f):F2} ms, p99 {P(.99f):F2} ms ({1000 / P(.99f):F0} fps), worst {ms[ms.Count - 1]:F2} ms");
    }

    void Collisions() {
        log.AppendLine("\n## collision / interface tests (CharacterController h1.8 r0.31, like live Walk)");
        var go = new GameObject("TestBody");
        var cc = go.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = .31f; cc.center = Vector3.up * .91f; cc.stepOffset = .3f; cc.skinWidth = .02f;
        var spawn = new Vector3(0.55f, 0.05f, -4.8f);
        Vector3 Run(Vector3 start, Vector3 dir, int steps = 800) {
            cc.enabled = false; go.transform.position = start; cc.enabled = true;
            for (int i = 0; i < steps; i++) cc.Move(dir * 0.05f + Vector3.down * 0.03f);
            return go.transform.position;
        }
        void Check(string what, bool ok, string detail) => log.AppendLine($"{(ok ? "PASS" : "FAIL")}  {what}: {detail}");

        cc.enabled = false;
        bool blocked = Physics.CheckCapsule(spawn + Vector3.up * 0.4f, spawn + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore);
        Check("spawn clearance", !blocked, $"capsule at {spawn} overlaps={blocked}");
        bool ground = Physics.Raycast(spawn + Vector3.up, Vector3.down, out var gh, 3f);
        Check("spawn floor", ground && Mathf.Abs(gh.point.y) < 0.01f, $"floor hit y={(ground ? gh.point.y : float.NaN):F3}");

        var f = Run(spawn, Vector3.forward);
        Check("door approach (+Z from spawn)", f.z > 13.5f && f.z < 15.1f, $"stops at z={f.z:F2}, y={f.y:F2}");
        var b = Run(spawn, Vector3.back);
        Check("rear wall (-Z from spawn)", b.z > -9.9f && b.z < -9.2f, $"stops at z={b.z:F2}");
        var r2 = Run(spawn, Vector3.forward); r2 = Run(spawn, Vector3.zero, 5); cc.enabled = false;
        bool again = Physics.CheckCapsule(spawn + Vector3.up * 0.4f, spawn + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore);
        Check("reset to spawn", !again && Vector3.Distance(r2, spawn) < 0.2f, $"teleport back -> {r2}");

        int laneFails = 0; float minHalf = 99;
        for (float z = -8f; z <= 14.01f; z += 0.25f) {
            cc.enabled = false;
            foreach (float x in new[] { -0.69f, 0f, 0.69f }) {
                var p = new Vector3(x, 0.05f, z);
                if (Physics.CheckCapsule(p + Vector3.up * 0.4f, p + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) laneFails++;
            }
            var l = Run(new Vector3(0, 0.05f, z), Vector3.left, 120); var rr = Run(new Vector3(0, 0.05f, z), Vector3.right, 120);
            minHalf = Mathf.Min(minHalf, Mathf.Min(-l.x, rr.x) + 0.31f);
        }
        Check("centre lane >= 2 m, Z -8..14", laneFails == 0 && minHalf >= 1.0f, $"blocked samples={laneFails}, narrowest half-width {minHalf:F2} m");

        int escapes = 0;
        for (int k = 0; k < 24; k++) {
            float a = k * 15 * Mathf.Deg2Rad;
            foreach (var st in new[] { spawn, new Vector3(-3f, 0.05f, 5.5f), new Vector3(0, 0.05f, 12f) }) {
                var e = Run(st, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)), 600);
                if (e.x < -4.65f || e.x > 2.0f || e.z < -9.9f || e.z > 15.35f || e.y < -0.2f) escapes++;
            }
        }
        Check("sealed (72 radial walks from 3 points)", escapes == 0, $"escapes={escapes}");

        var anchor = GameObject.Find("PromptAnchor"); var panel = GameObject.Find("AirlockPanel");
        if (anchor && panel) {
            var near = Run(new Vector3(0.9f, 0.05f, 13.3f), Vector3.right, 60);
            var eye = near + Vector3.up * 1.61f;
            float d = Vector3.Distance(eye, anchor.transform.position);
            var pc = panel.GetComponent<Collider>();
            bool hit = Physics.Raycast(eye, (pc.bounds.center - eye).normalized, out var ph, 3f) && ph.collider == pc;
            Check("AirlockPanel reach + line of sight", d < 2.2f && hit, $"player stops at x={near.x:F2}; eye->PromptAnchor {d:F2} m; ray hits '{(hit ? ph.collider.name : "other")}'");
            var fromLane = new Vector3(0.3f, 1.66f, 11.8f);
            bool hit2 = Physics.Raycast(fromLane, (pc.bounds.center - fromLane).normalized, out var ph2, 5f) && ph2.collider == pc;
            Check("panel visible from lane (0.3,1.66,11.8)", hit2, $"distance {Vector3.Distance(fromLane, anchor.transform.position):F2} m");
        } else Check("AirlockPanel/PromptAnchor present", false, "missing");
        Destroy(go);
    }
}
