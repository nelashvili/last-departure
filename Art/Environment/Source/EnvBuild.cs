// Airlock 07 environment generator · layout, materials, lights, colliders, prefab.
// Original work. Unity metres, Y up, +Z forward, floor Y=0, root identity.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using V3 = UnityEngine.Vector3;

namespace Airlock07Gen {

public static class EnvBuild {
    public const string Root = "Assets/Environment";
    const string MatDir = Root + "/Materials";
    const string MeshPath = Root + "/Meshes/Airlock07_Meshes.asset";
    public const string PrefabPath = Root + "/Airlock07.prefab";
    const string ReflPath = Root + "/Lighting/Airlock07_Reflection.png";

    // ---------- interface constants (ENVIRONMENT.md) ----------
    public static readonly V3 Spawn = new V3(0.55f, 0.05f, -4.8f);
    public const float EyeHeight = 1.61f;
    public static readonly V3 PanelPos = new V3(1.86f, 1.33f, 13.30f);

    static Dictionary<string, Material> mats;
    static Dictionary<string, Dictionary<string, MeshBuf>> secs;
    static Dictionary<string, V3> secOrigin;
    static string sec = "Shell";
    static System.Random rng;

    static readonly Dictionary<string, float> uvScale = new Dictionary<string, float> {
        {"BlueGrey",0.5f},{"OffWhite",0.5f},{"Graphite",0.5f},{"Ochre",0.5f},{"Teal",0.5f},
        {"Floor",0.625f},{"FloorSmooth",0.8f},{"Grate",2.5f},{"Steel",1f},{"Hazard",1f},{"FXHaze",1f},{"Rubber",1f},{"Glass",0.6f},
    };

    static MeshBuf B(string mat) {
        if (!secs.TryGetValue(sec, out var d)) { d = new Dictionary<string, MeshBuf>(); secs[sec] = d; }
        if (!d.TryGetValue(mat, out var b)) { b = new MeshBuf { uvScale = uvScale.TryGetValue(mat, out var u) ? u : 1f }; d[mat] = b; }
        b.uvOffset = new Vector2((float)rng.NextDouble(), (float)rng.NextDouble());
        return b;
    }
    static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    // side-mapped box: x measured as distance from centre line on side s
    static void BoxS(string m, int s, float xIn, float xOut, float y0, float y1, float z0, float z1, float bevel = 0.01f) {
        float a = s * xIn, b = s * xOut;
        B(m).BoxMM(new V3(Mathf.Min(a, b), y0, z0), new V3(Mathf.Max(a, b), y1, z1), bevel);
    }
    static void BoxMM(string m, float x0, float y0, float z0, float x1, float y1, float z1, float bevel = 0.01f) {
        B(m).BoxMM(new V3(x0, y0, z0), new V3(x1, y1, z1), bevel);
    }

    // =====================================================================
    [MenuItem("Airlock07/Build Everything")]
    public static void BuildAll() {
        if (!File.Exists(EnvTex.Dir + "/T_Floor_A.png")) EnvTex.GenerateAll();
        BuildPrefab();
        StageScene.Build(bake: true);
    }
    [MenuItem("Airlock07/Regenerate Textures")]
    public static void Textures() { EnvTex.GenerateAll(); }

    public static void BuildPrefab() {
        rng = new System.Random(707);
        Directory.CreateDirectory(MatDir); Directory.CreateDirectory(Root + "/Meshes"); Directory.CreateDirectory(Root + "/Lighting");
        AssetDatabase.Refresh();
        Materials();
        secs = new Dictionary<string, Dictionary<string, MeshBuf>>();
        secOrigin = new Dictionary<string, V3>();

        sec = "Floor"; Floor();
        sec = "Shell"; Shell();
        sec = "Rear"; Rear();
        sec = "Bay"; Bay();
        sec = "Recess"; Recess();
        sec = "Door"; Door();
        sec = "Panel"; secOrigin["Panel"] = PanelPos; Panel();
        sec = "Decals"; Decals();
        sec = "Seal"; Seal();

        // ---------- assemble ----------
        var root = new GameObject("Airlock07");
        var geo = new GameObject("Geometry"); geo.transform.SetParent(root.transform, false);
        var meshes = new List<Mesh>();
        GameObject panelGO = null;
        foreach (var s in secs) {
            var sgo = new GameObject(s.Key);
            if (s.Key == "Panel") {
                panelGO = sgo; sgo.name = "AirlockPanel";
                sgo.transform.SetParent(root.transform, false); sgo.transform.localPosition = PanelPos;
            } else sgo.transform.SetParent(geo.transform, false);
            V3 o = secOrigin.TryGetValue(s.Key, out var oo) ? oo : V3.zero;
            foreach (var kv in s.Value) {
                if (kv.Value.Empty) continue;
                for (int i = 0; i < kv.Value.v.Count; i++) kv.Value.v[i] -= o;
                var mesh = kv.Value.ToMesh($"{s.Key}_{kv.Key}");
                meshes.Add(mesh);
                var go = new GameObject($"{s.Key}_{kv.Key}");
                go.transform.SetParent(sgo.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mats[kv.Key];
                bool fx = kv.Key.StartsWith("FX") || kv.Key.StartsWith("Emit") || kv.Key == "Glass" || kv.Key == "Stencil" || kv.Key == "Screen";
                mr.shadowCastingMode = fx ? ShadowCastingMode.Off : ShadowCastingMode.On;
                mr.lightProbeUsage = LightProbeUsage.Off;
                mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
                var flags = StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic;
                if (!fx) flags |= StaticEditorFlags.OccluderStatic;
                if (!kv.Key.StartsWith("FX") && kv.Key != "Glass") flags |= StaticEditorFlags.ReflectionProbeStatic;   // baked probe only sees these (glass excluded: no feedback)
                if (s.Key == "Panel") flags = StaticEditorFlags.ReflectionProbeStatic;
                GameObjectUtility.SetStaticEditorFlags(go, flags);
            }
        }

        // AirlockPanel interaction surface
        var col = panelGO.AddComponent<BoxCollider>();
        col.center = new V3(0.0f, 0.0f, 0f); col.size = new V3(0.16f, 0.72f, 0.62f);
        var anchor = new GameObject("PromptAnchor"); anchor.transform.SetParent(panelGO.transform, false);
        anchor.transform.localPosition = new V3(-0.09f, 0.145f, -0.02f);   // 6 cm in front of the lit screen, screen centre
        anchor.transform.localRotation = Quaternion.LookRotation(V3.left); // faces the player (+Z of anchor points into the lane)

        extraMeshes.Clear();
        Lights(root.transform);
        Fx(root.transform);
        Collision(root.transform);
        Probe(root.transform);
        meshes.AddRange(extraMeshes);
        // mesh container asset: first mesh is the main asset, the rest are sub-assets (no custom script types)
        if (File.Exists(MeshPath)) AssetDatabase.DeleteAsset(MeshPath);
        AssetDatabase.CreateAsset(meshes[0], MeshPath);
        for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], meshes[0]);

        AssetDatabase.SaveAssets();
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Airlock07] prefab built: {meshes.Count} meshes, {meshes.Sum(m => m.triangles.Length / 3)} tris");
    }

    // =====================================================================
    // MATERIALS
    static Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{EnvTex.Dir}/{n}.png");
    static Material Mat(string name, string shader) {
        string path = $"{MatDir}/M_{name}.mat";
        var sh = Shader.Find(shader);
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        else { m.shader = sh; m.shaderKeywords = new string[0]; }
        mats[name] = m; return m;
    }
    static Material Lit(string name, string alb, string msk, string nrm, Color tint, float smooth = 1, float nScale = 1) {
        var m = Mat(name, "Universal Render Pipeline/Lit");
        m.SetColor("_BaseColor", tint);
        if (alb != null) m.SetTexture("_BaseMap", T(alb));
        if (msk != null) { m.SetTexture("_MetallicGlossMap", T(msk)); m.SetFloat("_Smoothness", smooth); m.SetFloat("_SmoothnessTextureChannel", 0); }
        else { m.SetTexture("_MetallicGlossMap", null); m.SetFloat("_Smoothness", smooth); }
        if (nrm != null) { m.SetTexture("_BumpMap", T(nrm)); m.SetFloat("_BumpScale", nScale); }
        m.SetFloat("_Surface", 0); m.SetFloat("_AlphaClip", 0); m.SetFloat("_Cull", 2);
        m.SetColor("_EmissionColor", Color.black);
        m.SetFloat("_EnvironmentReflections", 1); m.SetFloat("_SpecularHighlights", 1);
        return m;
    }
    static void Emit(Material m, Color c, float intensity, string tex = null) {
        m.SetColor("_EmissionColor", c * intensity);
        if (tex != null) m.SetTexture("_EmissionMap", T(tex));
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
    }
    static Material Fx(string name, string tex, Color c, bool additive) {
        var m = Mat(name, "Universal Render Pipeline/Unlit");
        m.SetTexture("_BaseMap", T(tex)); m.SetColor("_BaseColor", c);
        m.SetFloat("_Surface", 1); m.SetFloat("_Blend", additive ? 2 : 0); m.SetFloat("_Cull", 0);
        m.SetFloat("_ZWrite", 0);
        return m;
    }
    static void Materials() {
        mats = new Dictionary<string, Material>();
        foreach (var p in EnvTex.Paints) {
            string key = p.name.Replace("Paint", "");
            Lit(key, $"T_{p.name}_A", $"T_{p.name}_M", "T_Paint_N", Color.white, 1, 0.6f);
        }
        Lit("Floor", "T_Floor_A", "T_Floor_M", "T_Floor_N", Color.white, 1, 1f);
        Lit("FloorSmooth", "T_Steel_A", "T_Steel_M", "T_Steel_N", new Color(0.42f, 0.43f, 0.45f), 1.15f, 0.5f);
        var haze = Fx("FXHaze", "T_Shaft", new Color(0.35f, 0.55f, 0.7f, 0.05f), true);
        var grate = Lit("Grate", "T_Grate_A", "T_Grate_M", "T_Grate_N", Color.white, 1, 1f);
        grate.SetFloat("_AlphaClip", 1); grate.SetFloat("_Cutoff", 0.5f); grate.SetFloat("_Cull", 0);
        Lit("Steel", "T_Steel_A", "T_Steel_M", "T_Steel_N", Color.white, 1, 0.6f);
        Lit("Hazard", "T_Hazard_A", "T_Hazard_M", "T_Hazard_N", Color.white, 1, 0.8f);
        var rub = Lit("Rubber", null, null, "T_Paint_N", new Color(0.018f, 0.018f, 0.02f), 0.32f, 0.4f); rub.SetFloat("_Metallic", 0);
        var voidm = Lit("Void", null, null, null, new Color(0.006f, 0.006f, 0.007f), 0.2f); voidm.SetFloat("_Metallic", 0);
        var glass = Lit("Glass", null, "T_Glass_M", null, new Color(0.02f, 0.03f, 0.035f, 0.07f), 1f);
        glass.SetFloat("_Surface", 1); glass.SetFloat("_Blend", 0); glass.SetFloat("_Cull", 0); glass.SetFloat("_BlendModePreserveSpecular", 1);
        var st = Lit("Stencil", "T_Stencil07_A", null, null, Color.white, 0.35f); st.SetFloat("_Metallic", 0);
        st.SetFloat("_AlphaClip", 1); st.SetFloat("_Cutoff", 0.45f);
        Lit("Gauge", "T_Gauge_A", null, null, Color.white, 0.75f).SetFloat("_Metallic", 0);
        var scr = Lit("Screen", null, null, null, new Color(0.01f, 0.012f, 0.014f), 0.55f); scr.SetFloat("_Metallic", 0);
        Emit(scr, Color.white, 1.6f, "T_Screen_E");
        var ec = Lit("EmitCool", null, null, null, new Color(0.8f, 0.85f, 0.9f), 0.5f); ec.SetFloat("_Metallic", 0);
        Emit(ec, new Color(0.78f, 0.88f, 1f), 7f, "T_Diffuser_E");
        var ew = Lit("EmitWarm", null, null, null, new Color(0.9f, 0.6f, 0.3f), 0.6f); ew.SetFloat("_Metallic", 0);
        Emit(ew, new Color(1f, 0.52f, 0.16f), 5f);
        var ewd = Lit("EmitWarmDim", null, null, null, new Color(0.05f, 0.03f, 0.02f), 0.9f); ewd.SetFloat("_Metallic", 0);
        Emit(ewd, new Color(1f, 0.55f, 0.22f), 1.1f);
        var et = Lit("EmitTeal", null, null, null, new Color(0.2f, 0.6f, 0.55f), 0.6f); et.SetFloat("_Metallic", 0);
        Emit(et, new Color(0.25f, 0.95f, 0.85f), 3.5f);
        var eg = Lit("EmitGreen", null, null, null, new Color(0.2f, 0.6f, 0.3f), 0.6f); eg.SetFloat("_Metallic", 0);
        Emit(eg, new Color(0.35f, 1f, 0.45f), 2.5f);
        foreach (var sm in new[] { ("ShaftDark", 0.014f, 0f, 0.3f), ("ShaftMetal", 0.05f, 0.7f, 0.45f) }) {
            var m = Lit(sm.Item1, null, null, "T_Paint_N", new Color(sm.Item2, sm.Item2, sm.Item2 * 1.1f), sm.Item4, 0.5f);
            m.SetFloat("_Metallic", sm.Item3); m.SetFloat("_EnvironmentReflections", 0);
        }
        voidm.SetFloat("_EnvironmentReflections", 0); voidm.SetFloat("_SpecularHighlights", 0);
        var pw = Lit("EmitPinWarm", null, null, null, Color.black, 0.5f); pw.SetFloat("_Metallic", 0); Emit(pw, new Color(1f, 0.62f, 0.3f), 22f);
        var pc = Lit("EmitPinCool", null, null, null, Color.black, 0.5f); pc.SetFloat("_Metallic", 0); Emit(pc, new Color(0.6f, 0.8f, 1f), 18f);
        Fx("FXBlob", "T_Blob", new Color(0, 0, 0, 0.82f), false);
        Fx("FXAO", "T_AOStrip", new Color(0, 0, 0, 0.6f), false);
        Fx("FXShaftCool", "T_Shaft", new Color(0.55f, 0.68f, 0.85f, 0.07f), true);
        Fx("FXShaftWarm", "T_Shaft", new Color(1f, 0.6f, 0.3f, 0.06f), true);
        var dust = Mat("FXDust", "Universal Render Pipeline/Particles/Unlit");
        dust.SetTexture("_BaseMap", T("T_Dot")); dust.SetColor("_BaseColor", new Color(0.7f, 0.8f, 0.9f, 0.35f));
        dust.SetFloat("_Surface", 1); dust.SetFloat("_Blend", 2);
        foreach (var m in mats.Values) {
            if (m.shader.name == "Universal Render Pipeline/Lit")
                UnityEditor.BaseShaderGUI.SetMaterialKeywords(m, UnityEditor.Rendering.Universal.ShaderGUI.LitGUI.SetMaterialKeywords);
            else UnityEditor.BaseShaderGUI.SetMaterialKeywords(m);
            EditorUtility.SetDirty(m);
        }
        // Dust uses a white soft dot: invert blob alpha usage via colour.
        AssetDatabase.SaveAssets();
    }

    // =====================================================================
    // FLOOR
    static void Floor() {
        // dark substructure under walkway (shows through seams)
        BoxMM("Void", -1.26f, -0.45f, -10.4f, 1.26f, -0.05f, 15.5f, 0);
        int row = 0;
        for (float z = -10.1f; z < 14.39f; z += 1.2f, row++) {
            float len = Mathf.Min(1.2f, 14.4f - z);
            foreach (int s in new[] { -1, 1 }) {
                // alternate tread plate with worn smooth service plates; centre inset strip between halves
                bool smooth = (row % 4 == 1) || (row % 7 == 3 && s > 0) || (row % 5 == 2 && s < 0);
                BoxS(smooth ? "FloorSmooth" : "Floor", s, 0.09f, 1.25f, -0.05f, smooth ? -0.002f : 0f, z + 0.004f, z + len - 0.004f, 0.006f);
                BoxS("Steel", s, 0.004f, 0.085f, -0.05f, -0.004f, z + 0.004f, z + len - 0.004f, 0.003f);
                foreach (float bx in new[] { 0.14f, 1.19f }) foreach (float bz in new[] { z + 0.06f, z + len - 0.06f })
                    B("Steel").Cyl(new V3(s * bx, -0.003f, bz), new V3(s * bx, 0.002f, bz), 0.012f, 8, true);
            }
        }
        // service trenches with grating either side of the walkway
        foreach (int s in new[] { -1, 1 }) {
            BoxS("Void", s, 1.25f, 2.0f, -0.46f, -0.40f, -10.4f, 15.0f, 0);
            BoxS("Graphite", s, 1.25f, 1.29f, -0.40f, 0f, -10.4f, 14.4f, 0.004f);
            BoxS("Graphite", s, 1.9f, 1.95f, -0.40f, 0f, -10.4f, 14.4f, 0.004f);
            BoxS("Steel", s, 1.25f, 1.31f, -0.03f, 0f, -10.4f, 14.4f, 0.004f);
            BoxS("Steel", s, 1.87f, 1.93f, -0.03f, 0f, -10.4f, 14.4f, 0.004f);
            for (float z = -10.4f; z < 14.39f; z += 1.0f) {
                float len = Mathf.Min(1.0f, 14.4f - z);
                BoxS("Grate", s, 1.31f, 1.87f, -0.028f, -0.006f, z + 0.005f, z + len - 0.005f, 0.002f);
            }
            // pipes and cable runs under the grating
            B("Steel").Cyl(new V3(s * 1.45f, -0.24f, -10.4f), new V3(s * 1.45f, -0.24f, 14.4f), 0.055f, 12, false);
            B("Ochre").Cyl(new V3(s * 1.72f, -0.29f, -10.4f), new V3(s * 1.72f, -0.29f, 14.4f), 0.04f, 10, false);
            B("Rubber").Cyl(new V3(s * 1.6f, -0.36f, -10.4f), new V3(s * 1.6f, -0.36f, 14.4f), 0.025f, 8, false);
            for (float z = -9f; z < 14; z += 2.4f) {
                B("Steel").Cyl(new V3(s * 1.45f, -0.24f, z), new V3(s * 1.45f, -0.24f, z + 0.06f), 0.075f, 12, true, 0.008f);
                BoxS("Graphite", s, 1.3f, 1.9f, -0.40f, -0.30f, z + 0.5f, z + 0.56f, 0.004f);
            }
        }
        // threshold under the door frame
        BoxMM("Graphite", -2.45f, -0.45f, 14.4f, 2.45f, 0f, 15.6f, 0.004f);
    }

    // =====================================================================
    // SHELL: ribs, walls, ceiling, pipes
    static readonly float[] Ribs = { -9.75f, -7.2f, -3.6f, -0.2f, 2.3f, 8.7f, 11.6f };
    const float BayZ0 = 2.49f, BayZ1 = 8.51f;

    static void Shell() {
        foreach (var z in Ribs) Rib(z, z == 2.3f || z == 8.7f);
        for (int i = 0; i < Ribs.Length; i++) {
            float z0 = Ribs[i] + 0.19f, z1 = (i + 1 < Ribs.Length ? Ribs[i + 1] : 14.35f) - 0.19f;
            if (i == Ribs.Length - 1) z1 = 14.35f;
            int seed = i * 13 + 5;
            bool fixture = Ribs[i] == -3.6f || Ribs[i] == 8.7f;
            Ceiling(z0, z1, fixture, i);
            // left side
            quiet = i <= 2;   // keep the player's near walls calm
            if (Ribs[i] == 2.3f) BayMouth(z0, z1); else Wall(-1, 2.0f, z0, z1, seed, 0.92f, 2.28f);
            // right side
            if (Ribs[i] == 2.3f) RecessWall(z0, z1); else Wall(1, 2.0f, z0, z1, seed + 7, 0.92f, 2.28f);
            quiet = false;
            if (Ribs[i] != 2.3f) Upper(-1, z0, z1, i);
            Upper(1, z0, z1, i + 3);
        }
        // continuous pipe runs along the upper walls
        foreach (int s in new[] { -1, 1 }) {
            float zA = -9.6f, zB = 14.35f;
            B("Steel").Cyl(new V3(s * 2.12f, 2.47f, zA), new V3(s * 2.12f, 2.47f, zB), 0.06f, 14, false);
            B(s < 0 ? "Ochre" : "Teal").Cyl(new V3(s * 2.0f, 2.6f, zA), new V3(s * 2.0f, 2.6f, zB), 0.042f, 12, false);
            B("Graphite").Cyl(new V3(s * 2.2f, 2.66f, zA), new V3(s * 2.2f, 2.66f, zB), 0.035f, 10, false);
            B("Rubber").Cyl(new V3(s * 2.02f, 2.38f, zA), new V3(s * 2.02f, 2.38f, zB), 0.018f, 8, false);
            for (float z = -8.4f; z < 14; z += 1.6f) {
                // clamp bracket
                BoxS("Graphite", s, 1.92f, 2.3f, 2.31f, 2.35f, z, z + 0.05f, 0.005f);
                BoxS("Graphite", s, 1.94f, 1.97f, 2.31f, 2.72f, z, z + 0.05f, 0.005f);
                B("Steel").Cyl(new V3(s * 2.12f, 2.47f, z - 0.02f), new V3(s * 2.12f, 2.47f, z + 0.07f), 0.068f, 14, true, 0.006f);
            }
            for (float z = -6f; z < 14; z += 4.7f)
                B("Steel").Cyl(new V3(s * 2.12f, 2.47f, z), new V3(s * 2.12f, 2.47f, z + 0.05f), 0.09f, 14, true, 0.01f);
        }
    }

    static void Rib(float z, bool heavy) {
        float d = heavy ? 0.26f : 0.19f;
        foreach (int s in new[] { -1, 1 }) {
            BoxS("Graphite", s, 1.9f, 2.42f, 0, 2.62f, z - d, z + d, 0.025f);
            BoxS("Steel", s, 1.875f, 1.9f, 0.3f, 2.3f, z - d + 0.06f, z + d - 0.06f, 0.006f);
            foreach (float y in new[] { 0.42f, 1.3f, 2.18f }) foreach (float dz in new[] { -1f, 1f })
                B("Steel").Bolt(new V3(s * 1.875f, y, z + dz * (d - 0.1f)), new V3(-s, 0, 0), 0.014f);
            BoxS("Graphite", s, 1.85f, 2.42f, 0, 0.2f, z - d - 0.05f, z + d + 0.05f, 0.02f);
            // haunch
            var a = new V3(s * 2.15f, 2.5f, z); var b = new V3(s * 1.08f, 3.33f, z);
            var mid = (a + b) * 0.5f; float len = (b - a).magnitude + 0.25f;
            float ang = Mathf.Atan2(0.83f, 1.07f) * Mathf.Rad2Deg * -s;
            var rot = Quaternion.Euler(0, 0, ang);
            B("Graphite").Box(mid, new V3(len, 0.36f, d * 2), rot, 0.025f);
            var nrm = new V3(-s * 0.613f, -0.79f, 0);
            B("Steel").Box(mid + nrm * 0.185f, new V3(len - 0.35f, 0.014f, d * 2 - 0.12f), rot, 0.004f);
            if (heavy) {
                // gusset plates and a riveted collar on heavy frames
                B("BlueGrey").Box(new V3(s * 2.0f, 2.55f, z), new V3(0.18f, 0.5f, d * 2 + 0.06f), Quaternion.Euler(0, 0, s * 20), 0.02f);
                BoxS("BlueGrey", s, 1.86f, 1.95f, 0.9f, 1.15f, z - d - 0.03f, z + d + 0.03f, 0.012f);
                for (int k = -2; k <= 2; k++) B("Steel").Bolt(new V3(s * 1.86f, 1.025f, z + k * (d / 2.6f)), new V3(-s, 0, 0), 0.012f);
            }
        }
        BoxMM("Graphite", -1.25f, 3.22f, z - d, 1.25f, 3.56f, z + d, 0.025f);
        BoxMM("Steel", -1.0f, 3.205f, z - d + 0.06f, 1.0f, 3.225f, z + d - 0.06f, 0.004f);
    }

    // Lower wall: kick, wainscot, rail, mid panels with varied inserts.
    static bool quiet;
    static void Wall(int s, float xf, float z0, float z1, int seed, float yMid0, float yMid1) {
        float o = xf - 2.0f;
        BoxS("Graphite", s, 2.05f + o, 2.45f + o, 0, 2.75f, z0, z1, 0);                 // skin
        BoxS("Steel", s, 1.93f + o, 2.05f + o, 0, 0.07f, z0, z1, 0.008f);                // kick plate
        float L = z1 - z0; int nW = Mathf.Max(1, Mathf.RoundToInt(L / 1.05f));
        for (int i = 0; i < nW; i++) {
            float za = z0 + L * i / nW, zb = z0 + L * (i + 1) / nW;
            BoxS("Graphite", s, 1.95f + o, 2.05f + o, 0.08f, 0.84f, za + 0.007f, zb - 0.007f, 0.012f);
            BoxS("Graphite", s, 1.938f + o, 1.95f + o, 0.17f, 0.75f, za + 0.09f, zb - 0.09f, 0.006f);
            foreach (float zz in new[] { za + 0.045f, zb - 0.045f }) foreach (float yy in new[] { 0.12f, 0.8f })
                B("Steel").Bolt(new V3(s * (1.95f + o), yy, zz), new V3(-s, 0, 0), 0.011f);
        }
        // hand rail with brackets
        B("Steel").Cyl(new V3(s * (1.87f + o), 0.95f, z0 + 0.05f), new V3(s * (1.87f + o), 0.95f, z1 - 0.05f), 0.022f, 10, true, 0.004f);
        for (float zz = z0 + 0.3f; zz < z1 - 0.2f; zz += Mathf.Max(0.9f, (L - 0.6f) / Mathf.Max(1, Mathf.Round((L - 0.6f) / 1.1f))))
            BoxS("Graphite", s, 1.87f + o, 2.0f + o, 0.93f, 0.97f, zz - 0.02f, zz + 0.02f, 0.006f);
        BoxS("BlueGrey", s, 1.98f + o, 2.05f + o, 0.84f, 0.9f, z0, z1, 0.006f);
        if (yMid1 <= yMid0) return;
        int n = Mathf.Max(1, Mathf.RoundToInt(L / 1.2f));
        for (int i = 0; i < n; i++) {
            float za = z0 + L * i / n, zb = z0 + L * (i + 1) / n;
            int type = (seed + i * 7 + (i * i)) % 6;
            if (quiet) type = (type == 2 || type == 4 || type == 3) ? 0 : type;
            string paint = (seed + i) % 5 == 0 ? "OffWhite" : "BlueGrey";
            MidPanel(s, o, za, zb, yMid0, yMid1, type, paint);
        }
        BoxS("BlueGrey", s, 1.975f + o, 2.05f + o, yMid1, yMid1 + 0.05f, z0, z1, 0.006f);
    }

    static void MidPanel(int s, float o, float za, float zb, float y0, float y1, int type, string paint) {
        float xF = 1.97f + o;
        if (type == 2) { // louvred vent
            BoxS(paint, s, xF, 2.05f + o, y0 + 0.02f, y0 + 0.16f, za + 0.008f, zb - 0.008f, 0.012f);
            BoxS(paint, s, xF, 2.05f + o, y1 - 0.16f, y1 - 0.02f, za + 0.008f, zb - 0.008f, 0.012f);
            BoxS(paint, s, xF, 2.05f + o, y0 + 0.16f, y1 - 0.16f, za + 0.008f, za + 0.12f, 0.012f);
            BoxS(paint, s, xF, 2.05f + o, y0 + 0.16f, y1 - 0.16f, zb - 0.12f, zb - 0.008f, 0.012f);
            BoxS("Void", s, 2.03f + o, 2.05f + o, y0 + 0.16f, y1 - 0.16f, za + 0.12f, zb - 0.12f, 0);
            for (float y = y0 + 0.2f; y < y1 - 0.18f; y += 0.06f)
                B("Graphite").Box(new V3(s * (2.0f + o), y, (za + zb) * 0.5f), new V3(0.075f, 0.008f, zb - za - 0.24f), Quaternion.Euler(0, 0, s * 40), 0.002f);
            return;
        }
        BoxS(paint, s, xF, 2.05f + o, y0 + 0.02f, y1 - 0.02f, za + 0.008f, zb - 0.008f, 0.012f);
        foreach (float zz in new[] { za + 0.05f, zb - 0.05f }) foreach (float yy in new[] { y0 + 0.07f, y1 - 0.07f })
            B("Steel").Bolt(new V3(s * xF, yy, zz), new V3(-s, 0, 0), 0.012f);
        float ym = (y0 + y1) * 0.5f;
        switch (type) {
            case 0: // split inset plates
                BoxS(paint, s, xF - 0.014f, xF, y0 + 0.12f, ym - 0.02f, za + 0.1f, zb - 0.1f, 0.006f);
                BoxS(paint, s, xF - 0.014f, xF, ym + 0.02f, y1 - 0.12f, za + 0.1f, zb - 0.1f, 0.006f);
                break;
            case 1: // single raised plate with small id plate
                BoxS(paint, s, xF - 0.016f, xF, y0 + 0.11f, y1 - 0.11f, za + 0.1f, zb - 0.1f, 0.008f);
                BoxS("OffWhite", s, xF - 0.022f, xF - 0.016f, y1 - 0.24f, y1 - 0.18f, za + 0.16f, za + 0.34f, 0.002f);
                break;
            case 3: // service hatch with recessed handle
                BoxS("Void", s, xF - 0.002f, xF, y0 + 0.1f, y1 - 0.1f, za + 0.09f, za + 0.1f, 0);
                BoxS("Void", s, xF - 0.002f, xF, y0 + 0.1f, y1 - 0.1f, zb - 0.1f, zb - 0.09f, 0);
                BoxS(paint, s, xF - 0.012f, xF, y0 + 0.11f, y1 - 0.11f, za + 0.11f, zb - 0.11f, 0.006f);
                B("Steel").Cyl(new V3(s * (xF - 0.05f), ym - 0.1f, zb - 0.2f), new V3(s * (xF - 0.05f), ym + 0.1f, zb - 0.2f), 0.012f, 8, true);
                BoxS("Steel", s, xF - 0.05f, xF - 0.012f, ym - 0.115f, ym - 0.095f, zb - 0.21f, zb - 0.19f, 0.002f);
                BoxS("Steel", s, xF - 0.05f, xF - 0.012f, ym + 0.095f, ym + 0.115f, zb - 0.21f, zb - 0.19f, 0.002f);
                break;
            case 4: // junction box with conduit up into the pipe zone
                BoxS("Graphite", s, xF - 0.12f, xF, ym - 0.2f, ym + 0.18f, za + 0.2f, za + 0.52f, 0.015f);
                BoxS("Steel", s, xF - 0.13f, xF - 0.12f, ym - 0.17f, ym + 0.15f, za + 0.23f, za + 0.49f, 0.004f);
                B("EmitGreen").Cyl(new V3(s * (xF - 0.13f), ym + 0.11f, za + 0.45f), new V3(s * (xF - 0.14f), ym + 0.11f, za + 0.45f), 0.008f, 8, true);
                B("Steel").Cyl(new V3(s * (xF - 0.05f), ym + 0.18f, za + 0.3f), new V3(s * (xF - 0.05f), 2.75f, za + 0.3f), 0.018f, 8, false);
                B("Steel").Cyl(new V3(s * (xF - 0.05f), ym + 0.18f, za + 0.42f), new V3(s * (xF - 0.05f), 2.75f, za + 0.42f), 0.014f, 8, false);
                break;
            default: // plain with horizontal seam
                BoxS(paint, s, xF - 0.01f, xF, y0 + 0.1f, y1 - 0.1f, za + 0.09f, zb - 0.09f, 0.005f);
                BoxS("Void", s, xF - 0.011f, xF - 0.009f, ym - 0.004f, ym + 0.004f, za + 0.09f, zb - 0.09f, 0);
                break;
        }
    }

    static void Upper(int s, float z0, float z1, int seed) {
        // sloped shoulder plates behind the haunches
        var a = new V3(s * 2.3f, 2.75f, 0); var b = new V3(s * 1.28f, 3.47f, 0);
        var mid = (a + b) * 0.5f; float len = (b - a).magnitude + 0.06f;
        var rot = Quaternion.Euler(0, 0, Mathf.Atan2(0.72f, 1.02f) * Mathf.Rad2Deg * -s);
        float L = z1 - z0; int n = Mathf.Max(1, Mathf.RoundToInt(L / 1.3f));
        for (int i = 0; i < n; i++) {
            float za = z0 + L * i / n + 0.006f, zb = z0 + L * (i + 1) / n - 0.006f;
            B((seed + i) % 4 == 0 ? "BlueGrey" : "Graphite").Box(new V3(mid.x, mid.y, (za + zb) * 0.5f), new V3(len, 0.05f, zb - za), rot, 0.008f);
        }
        // cables sagging between frames
        float[] off = { 0.0f, 0.07f, 0.13f };
        for (int k = 0; k < 3; k++) {
            float x = s * (1.5f + off[k]), y = 3.24f - off[k] * 0.6f;
            B("Rubber").Tube(MeshBuf.Sag(new V3(x, y, z0 - 0.1f), new V3(x, y, z1 + 0.1f), 0.08f + 0.06f * k + 0.04f * (seed % 3), 14), 0.016f + 0.004f * k, 8);
        }
    }

    static void Ceiling(float z0, float z1, bool fixture, int idx) {
        foreach (int s in new[] { -1, 1 }) {
            BoxS("Graphite", s, 0.75f, 1.32f, 3.42f, 3.48f, z0, z1, 0.006f);
            BoxS("Graphite", s, 0.72f, 0.78f, 3.42f, 3.86f, z0, z1, 0.006f);
        }
        BoxMM("Void", -0.75f, 3.86f, z0 - 0.2f, 0.75f, 3.92f, z1 + 0.2f, 0);
        // ventilation duct
        BoxMM(idx % 2 == 0 ? "BlueGrey" : "Graphite", -0.62f, 3.5f, z0 - 0.2f, -0.1f, 3.74f, z1 + 0.2f, 0.015f);
        for (float z = z0 + 0.3f; z < z1; z += 1.5f) BoxMM("Graphite", -0.64f, 3.48f, z, -0.08f, 3.76f, z + 0.06f, 0.01f);
        // cable tray
        BoxMM("Steel", 0.1f, 3.56f, z0 - 0.2f, 0.62f, 3.57f, z1 + 0.2f, 0);
        BoxMM("Steel", 0.1f, 3.57f, z0 - 0.2f, 0.11f, 3.63f, z1 + 0.2f, 0);
        BoxMM("Steel", 0.61f, 3.57f, z0 - 0.2f, 0.62f, 3.63f, z1 + 0.2f, 0);
        for (int k = 0; k < 5; k++) {
            float x = 0.16f + k * 0.1f;
            var p = new List<V3>();
            for (int i = 0; i <= 10; i++) { float t = i / 10f; p.Add(new V3(x + Mathf.Sin(t * 7 + k) * 0.01f, 3.6f + (k % 2) * 0.02f, Mathf.Lerp(z0 - 0.2f, z1 + 0.2f, t))); }
            B("Rubber").Tube(p, 0.018f + (k % 3) * 0.006f, 8);
        }
        if (fixture) {
            float zc = (z0 + z1) * 0.5f;
            BoxMM("Graphite", -0.16f, 3.30f, zc - 0.85f, 0.16f, 3.40f, zc + 0.85f, 0.015f);
            BoxMM("EmitCool", -0.12f, 3.292f, zc - 0.8f, 0.12f, 3.302f, zc + 0.8f, 0);
            foreach (float dz in new[] { -0.7f, 0.7f }) B("Steel").Cyl(new V3(0, 3.4f, zc + dz), new V3(0, 3.6f, zc + dz), 0.01f, 6, false);
        }
    }

    // left maintenance bay mouth: header over the opening, floor marking
    static void BayMouth(float z0, float z1) {
        BoxS("Hazard", -1, 1.95f, 2.12f, 0f, 0.004f, z0 + 0.05f, z1 - 0.05f, 0.002f);
        for (float z = z0 + 0.9f; z < z1 - 0.5f; z += 1.6f) {
            B("Steel").Cyl(new V3(-2.12f, 2.53f, z), new V3(-2.12f, 4.6f, z), 0.012f, 6, false);
            B("Steel").Cyl(new V3(-2.0f, 2.64f, z + 0.05f), new V3(-2.0f, 4.6f, z + 0.05f), 0.01f, 6, false);
            BoxS("Graphite", -1, 1.94f, 2.3f, 2.31f, 2.35f, z - 0.03f, z + 0.03f, 0.005f);
        }
    }

    // right side wall with glazed opening into the service recess
    const float WinZ0 = 3.1f, WinZ1 = 7.9f, Sill = 0.95f, Head = 2.28f;
    static void RecessWall(float z0, float z1) {
        int s = 1;
        Wall(s, 2.0f, z0, WinZ0, 3, 0.92f, 2.28f);
        Wall(s, 2.0f, WinZ1, z1, 4, 0.92f, 2.28f);
        // under-sill wall (no skin behind the glass)
        BoxS("Graphite", s, 2.05f, 2.2f, 0, Sill, WinZ0, WinZ1, 0);
        BoxS("Steel", s, 1.93f, 2.05f, 0, 0.07f, WinZ0, WinZ1, 0.008f);
        for (int i = 0; i < 4; i++) {
            float za = WinZ0 + (WinZ1 - WinZ0) * i / 4, zb = WinZ0 + (WinZ1 - WinZ0) * (i + 1) / 4;
            BoxS("Graphite", s, 1.95f, 2.05f, 0.08f, Sill - 0.05f, za + 0.007f, zb - 0.007f, 0.012f);
            BoxS("Graphite", s, 1.938f, 1.95f, 0.17f, Sill - 0.14f, za + 0.09f, zb - 0.09f, 0.006f);
        }
        BoxS("Graphite", s, 2.05f, 2.45f, Head, 2.75f, WinZ0, WinZ1, 0);
        // frame
        BoxS("Steel", s, 1.88f, 2.14f, Sill - 0.04f, Sill + 0.03f, WinZ0 - 0.05f, WinZ1 + 0.05f, 0.01f);
        BoxS("Graphite", s, 1.93f, 2.14f, Head - 0.05f, Head + 0.18f, WinZ0, WinZ1, 0.015f);
        foreach (var zp in new[] { (WinZ0, WinZ0 + 0.2f), (WinZ1 - 0.2f, WinZ1), (5.42f, 5.58f) })
            BoxS("Graphite", s, 1.93f, 2.14f, Sill, Head, zp.Item1, zp.Item2, 0.015f);
        foreach (var zp in new[] { (WinZ0 + 0.2f, 5.42f), (5.58f, WinZ1 - 0.2f) }) {
            BoxS("Rubber", s, 2.04f, 2.1f, Sill + 0.03f, Sill + 0.05f, zp.Item1, zp.Item2, 0.003f);
            BoxS("Rubber", s, 2.04f, 2.1f, Head - 0.07f, Head - 0.05f, zp.Item1, zp.Item2, 0.003f);
            BoxS("Glass", s, 2.065f, 2.075f, Sill + 0.03f, Head - 0.05f, zp.Item1, zp.Item2, 0);
        }
        // bolts on the posts
        foreach (float zc in new[] { WinZ0 + 0.1f, 5.5f, WinZ1 - 0.1f }) for (float y = Sill + 0.15f; y < Head; y += 0.4f)
            B("Steel").Bolt(new V3(1.93f, y, zc), V3.left, 0.012f);
    }

    // Outer light-tight shell around corridor + bay (the shaft has its own enclosure on +X).
    // Guarantees no skybox in live views or in the reflection bake.
    static void Seal() {
        float x0 = -5.3f, x1 = 3.35f, y0 = -0.7f, y1 = 5.0f, z0 = -10.75f, z1 = 16.7f;
        BoxMM("Void", x0, y1, z0, x1, y1 + 0.1f, z1, 0);
        BoxMM("Void", x0, y0 - 0.1f, z0, x1, y0, z1, 0);
        BoxMM("Void", x0 - 0.1f, y0, z0, x0, y1, z1, 0);
        BoxMM("Void", x0, y0, z0 - 0.1f, x1, y1, z0, 0);
        BoxMM("Void", x0, y0, z1, x1, y1, z1 + 0.1f, 0);
        // +X side: solid except where the shaft enclosure takes over around the ledge
        BoxMM("Void", 2.9f, y0, z0, x1, y1, 2.6f, 0);
        BoxMM("Void", 2.9f, y0, 8.4f, x1, y1, z1, 0);
        BoxMM("Void", 2.9f, 3.1f, 2.6f, x1, y1, 8.4f, 0);
    }

    // =====================================================================
    static void Rear() {
        // bulkhead
        BoxMM("Graphite", -2.45f, 0, -10.45f, 2.45f, 3.92f, -10.1f, 0);
        foreach (int s in new[] { -1, 1 }) {
            BoxS("Graphite", s, 0.85f, 2.45f, 0, 2.6f, -10.1f, -9.95f, 0.02f);
            BoxS("BlueGrey", s, 0.85f, 1.1f, 0, 2.45f, -10.12f, -9.88f, 0.02f);
            for (float y = 0.3f; y < 2.4f; y += 0.5f) B("Steel").Bolt(new V3(s * 0.97f, y, -9.88f), V3.forward, 0.014f);
        }
        BoxMM("BlueGrey", -1.1f, 2.45f, -10.12f, 1.1f, 2.7f, -9.88f, 0.02f);
        BoxMM("Graphite", -2.45f, 2.6f, -10.1f, 2.45f, 3.92f, -9.95f, 0);
        // sealed hatch
        BoxMM("Graphite", -0.85f, 0.04f, -10.1f, 0.85f, 2.45f, -10.05f, 0);
        BoxMM("BlueGrey", -0.8f, 0.08f, -10.06f, 0.8f, 2.4f, -10.0f, 0.01f);
        BoxMM("Hazard", -0.8f, 0.08f, -10.01f, 0.8f, 0.3f, -9.98f, 0.005f);
        BoxMM("Steel", -0.62f, 1.0f, -10.01f, 0.62f, 1.12f, -9.97f, 0.008f);
        BoxMM("Steel", -0.62f, 1.75f, -10.01f, 0.62f, 1.87f, -9.97f, 0.008f);
        B("Steel").Torus(new V3(0, 1.45f, -9.93f), V3.forward, 0.2f, 0.018f, 24, 8);
        B("Steel").Cyl(new V3(0, 1.45f, -10.0f), new V3(0, 1.45f, -9.9f), 0.04f, 10, true, 0.005f);
        for (int k = 0; k < 4; k++) { float a = k * Mathf.PI / 2 + 0.4f; B("Steel").Cyl(new V3(0, 1.45f, -9.93f), new V3(Mathf.Cos(a) * 0.2f, 1.45f + Mathf.Sin(a) * 0.2f, -9.93f), 0.01f, 6, false); }
        B("EmitTeal").Cyl(new V3(1.0f, 2.0f, -9.88f), new V3(1.0f, 2.0f, -9.86f), 0.02f, 10, true);
    }

    // =====================================================================
    static void Bay() {
        float x0 = -4.6f, zA = BayZ0, zB = BayZ1;
        // floor
        BoxMM("Void", -4.7f, -0.4f, zA, -2.0f, -0.05f, zB, 0);
        for (float z = zA; z < zB - 0.01f; z += 1.2f) for (float x = -1.95f; x > -4.6f; x -= 1.32f) {
            float zz = Mathf.Min(z + 1.2f, zB), xx = Mathf.Max(x - 1.32f, -4.6f);
            BoxMM("Floor", xx + 0.004f, -0.05f, z + 0.004f, x - 0.004f, 0, zz - 0.004f, 0.006f);
        }
        // back wall (reuse wall builder at a deeper face), tall upper wall
        Wall(-1, 4.6f, zA, zB, 9, 0.92f, 2.28f);
        BoxS("Graphite", -1, 4.65f, 5.0f, 2.28f, 4.75f, zA, zB, 0);
        for (int k = 0; k < 4; k++) {
            float za = zA + 0.1f + k * 1.5f, zb = za + 1.42f;
            B(k == 2 ? "OffWhite" : "BlueGrey").BoxMM(new V3(-4.65f, 2.45f, za), new V3(-4.57f, 3.9f, zb), 0.015f);
            B("Graphite").BoxMM(new V3(-4.66f, 3.98f, za), new V3(-4.58f, 4.55f, zb), 0.012f);
            foreach (float y in new[] { 2.53f, 3.82f }) foreach (float z in new[] { za + 0.07f, zb - 0.07f }) B("Steel").Bolt(new V3(-4.57f, y, z), V3.right, 0.013f);
        }
        // side walls (planes facing into the bay)
        foreach (var zw in new[] { (zA - 0.25f, zA, 1f), (zB, zB + 0.25f, -1f) }) {
            BoxMM("Graphite", -4.7f, 0, zw.Item1, -2.42f, 3.4f, zw.Item2, 0);
            BoxMM("Graphite", -4.7f, 3.3f, zw.Item1, -1.25f, 4.75f, zw.Item2, 0);
            float f = zw.Item3, zf = f > 0 ? zA : zB;
            for (float x = -4.5f; x < -2.6f; x += 0.95f) {
                B("BlueGrey").BoxMM(new V3(x + 0.01f, 0.95f, Mathf.Min(zf, zf + f * 0.07f)), new V3(x + 0.93f, 2.25f, Mathf.Max(zf, zf + f * 0.07f)), 0.012f);
                B("Graphite").BoxMM(new V3(x + 0.01f, 0.08f, Mathf.Min(zf, zf + f * 0.1f)), new V3(x + 0.93f, 0.84f, Mathf.Max(zf, zf + f * 0.1f)), 0.012f);
            }
        }
        // high ceiling with exposed beams; inner fascia closes the bay above the corridor ceiling
        BoxMM("Graphite", -4.75f, 4.6f, zA - 0.25f, -1.25f, 4.72f, zB + 0.25f, 0);
        BoxMM("Graphite", -1.34f, 3.4f, zA - 0.3f, -1.22f, 4.72f, zB + 0.3f, 0.01f);
        BoxMM("BlueGrey", -1.36f, 3.48f, zA - 0.3f, -1.34f, 3.62f, zB + 0.3f, 0.004f);
        // close the shoulder above the heavy rib haunches at both bay ends (no sightline over the next segment)
        foreach (var zz in new[] { (zA - 0.42f, zA - 0.25f), (zB + 0.25f, zB + 0.42f) }) {
            BoxMM("Graphite", -2.45f, 2.62f, zz.Item1, -1.22f, 4.75f, zz.Item2, 0);
        }
        foreach (float z in new[] { 3.1f, 4.6f, 6.1f, 7.6f }) BoxMM("Steel", -4.6f, 4.45f, z - 0.06f, -1.3f, 4.6f, z + 0.06f, 0.006f);
        // gantry crane: two runway beams along Z, a bridge, trolley, hook and a hanging load
        foreach (float x in new[] { -2.55f, -4.4f }) {
            IBeam("Ochre", new V3(x, 4.05f, zA + 0.05f), new V3(x, 4.05f, zB - 0.05f), 0.28f, 0.2f);
            for (float z = zA + 0.6f; z < zB; z += 1.5f) B("Steel").Cyl(new V3(x, 4.2f, z), new V3(x, 4.6f, z), 0.025f, 8, false);
        }
        float gz = 6.55f, lx = -3.45f;
        IBeam("Ochre", new V3(-4.55f, 3.72f, gz), new V3(-2.4f, 3.72f, gz), 0.32f, 0.22f);
        foreach (float x in new[] { -2.55f, -4.4f }) BoxMM("Graphite", x - 0.12f, 3.6f, gz - 0.35f, x + 0.12f, 3.92f, gz + 0.35f, 0.02f);
        BoxMM("Hazard", -2.75f, 3.56f, gz - 0.12f, -2.55f, 3.58f, gz + 0.12f, 0.004f);
        BoxMM("Graphite", lx - 0.2f, 3.3f, gz - 0.16f, lx + 0.2f, 3.56f, gz + 0.16f, 0.02f);
        B("Ochre").Cyl(new V3(lx, 3.42f, gz + 0.16f), new V3(lx, 3.42f, gz + 0.38f), 0.11f, 16, true, 0.015f);
        foreach (float dx in new[] { -0.03f, 0.03f }) B("Steel").Cyl(new V3(lx + dx, 3.3f, gz), new V3(lx + dx, 2.78f, gz), 0.012f, 6, false);
        BoxMM("Ochre", lx - 0.1f, 2.62f, gz - 0.07f, lx + 0.1f, 2.8f, gz + 0.07f, 0.015f);
        B("Steel").Torus(new V3(lx, 2.52f, gz), V3.forward, 0.08f, 0.018f, 16, 6);
        BoxMM("Steel", lx - 0.62f, 2.42f, gz - 0.05f, lx + 0.62f, 2.5f, gz + 0.05f, 0.01f);
        foreach (float dx in new[] { -0.58f, 0.58f }) foreach (float dz in new[] { -0.38f, 0.38f })
            B("Rubber").Cyl(new V3(lx + dx, 2.44f, gz), new V3(lx + dx * 0.85f, 2.02f, gz + dz), 0.01f, 6, false);
        // the load: a pressure coupling module in a lifting cradle
        float ly = 1.62f;
        B("OffWhite").Cyl(new V3(lx - 0.62f, ly, gz), new V3(lx + 0.62f, ly, gz), 0.42f, 28, true, 0.04f);
        foreach (float x in new[] { lx - 0.66f, lx + 0.58f }) B("Steel").Cyl(new V3(x, ly, gz), new V3(x + 0.08f, ly, gz), 0.5f, 28, true, 0.012f);
        for (int k = 0; k < 16; k++) { float a = k * Mathf.PI / 8; foreach (float x in new[] { lx - 0.665f, lx + 0.665f }) B("Steel").Bolt(new V3(x, ly + Mathf.Sin(a) * 0.45f, gz + Mathf.Cos(a) * 0.45f), new V3(Mathf.Sign(x - lx), 0, 0), 0.012f); }
        foreach (float x in new[] { lx - 0.3f, lx + 0.25f }) B("Ochre").Cyl(new V3(x, ly, gz), new V3(x + 0.07f, ly, gz), 0.43f, 28, false);
        B("Steel").Cyl(new V3(lx - 0.1f, ly + 0.4f, gz), new V3(lx - 0.1f, ly + 0.58f, gz), 0.07f, 12, true, 0.01f);
        B("Steel").Cyl(new V3(lx + 0.15f, ly, gz - 0.4f), new V3(lx + 0.15f, ly, gz - 0.55f), 0.06f, 12, true, 0.01f);
        foreach (float dz in new[] { -0.46f, 0.46f }) {
            BoxMM("Graphite", lx - 0.72f, ly - 0.5f, gz + dz - 0.04f, lx + 0.72f, ly - 0.42f, gz + dz + 0.04f, 0.01f);
            foreach (float dx in new[] { -0.58f, 0.58f }) BoxMM("Graphite", lx + dx - 0.04f, ly - 0.5f, gz + dz - 0.04f, lx + dx + 0.04f, 2.05f, gz + dz + 0.04f, 0.01f);
        }

        // ---- compressor / pump skid ----
        BoxMM("Steel", -4.45f, 0f, 2.95f, -3.05f, 0.16f, 4.95f, 0.02f);
        foreach (float x in new[] { -4.38f, -3.12f }) foreach (float z in new[] { 3.02f, 4.88f }) BoxMM("Graphite", x - 0.06f, 0, z - 0.06f, x + 0.06f, 0.05f, z + 0.06f, 0.01f);
        B("Ochre").Cyl(new V3(-3.75f, 0.62f, 3.05f), new V3(-3.75f, 0.62f, 3.98f), 0.36f, 24, true, 0.03f);
        for (float z = 3.15f; z < 3.95f; z += 0.075f) B("Graphite").Cyl(new V3(-3.75f, 0.62f, z), new V3(-3.75f, 0.62f, z + 0.018f), 0.385f, 24, false);
        B("Steel").Cyl(new V3(-3.75f, 0.62f, 2.97f), new V3(-3.75f, 0.62f, 3.06f), 0.16f, 16, true, 0.01f);
        BoxMM("Graphite", -4.1f, 0.16f, 3.2f, -3.4f, 0.32f, 3.85f, 0.02f);
        B("Steel").Cyl(new V3(-3.75f, 0.62f, 3.98f), new V3(-3.75f, 0.62f, 4.12f), 0.24f, 20, true, 0.015f);
        BoxMM("BlueGrey", -4.28f, 0.16f, 4.12f, -3.22f, 1.08f, 4.88f, 0.04f);
        BoxMM("BlueGrey", -4.2f, 1.08f, 4.2f, -3.3f, 1.14f, 4.8f, 0.02f);
        foreach (float y in new[] { 0.3f, 0.95f }) foreach (float z in new[] { 4.2f, 4.8f }) B("Steel").Bolt(new V3(-3.22f, y, z), V3.right, 0.014f);
        BoxMM("Graphite", -3.24f, 0.55f, 4.32f, -3.2f, 0.95f, 4.68f, 0.006f);
        B("Gauge").CardUV(new V3(-3.195f, 0.82f, 4.5f), new V3(0, 0, -0.07f), new V3(0, 0.07f, 0), V3.right, new Rect(0, 0, 1, 1));
        B("Steel").Torus(new V3(-3.19f, 0.82f, 4.5f), V3.right, 0.075f, 0.008f, 20, 6);
        B("EmitWarm").Cyl(new V3(-3.2f, 0.65f, 4.4f), new V3(-3.19f, 0.65f, 4.4f), 0.012f, 8, true);
        B("EmitGreen").Cyl(new V3(-3.2f, 0.65f, 4.6f), new V3(-3.19f, 0.65f, 4.6f), 0.012f, 8, true);
        // outlet riser into the ceiling
        var riser = new List<V3> { new V3(-3.75f, 1.14f, 4.5f), new V3(-3.75f, 1.55f, 4.5f) };
        for (int i = 1; i <= 8; i++) { float t = i / 8f * Mathf.PI / 2; riser.Add(new V3(-3.75f - (1 - Mathf.Cos(t)) * 0.35f, 1.55f + Mathf.Sin(t) * 0.35f, 4.5f)); }
        for (int i = 1; i <= 8; i++) { float t = i / 8f * Mathf.PI / 2; riser.Add(new V3(-4.1f - Mathf.Sin(t) * 0.3f, 1.9f + (1 - Mathf.Cos(t)) * 0.3f, 4.5f)); }
        riser.Add(new V3(-4.4f, 3.0f, 4.5f));
        B("Steel").Tube(riser, 0.075f, 14);
        B("Steel").Cyl(new V3(-3.75f, 1.14f, 4.5f), new V3(-3.75f, 1.22f, 4.5f), 0.12f, 16, true, 0.01f);
        B("Steel").Cyl(new V3(-4.4f, 2.6f, 4.5f), new V3(-4.4f, 2.68f, 4.5f), 0.12f, 16, true, 0.01f);
        // valve on riser
        B("Steel").Cyl(new V3(-3.75f, 1.4f, 4.5f), new V3(-3.55f, 1.4f, 4.5f), 0.02f, 8, false);
        B("Ochre").Torus(new V3(-3.55f, 1.4f, 4.5f), V3.right, 0.13f, 0.013f, 24, 8);
        for (int k = 0; k < 3; k++) { float a = k * Mathf.PI * 2 / 3; B("Ochre").Cyl(new V3(-3.55f, 1.4f, 4.5f), new V3(-3.55f, 1.4f + Mathf.Sin(a) * 0.13f, 4.5f + Mathf.Cos(a) * 0.13f), 0.009f, 6, false); }

        // ---- gas bottles strapped to the wall ----
        string[] gc = { "Ochre", "Teal", "Ochre" };
        for (int k = 0; k < 3; k++) {
            var bp = new V3(-4.42f + (k == 1 ? 0.03f : 0f), 0, 2.76f + k * 0.25f);
            B(gc[k]).Cyl(bp + V3.up * 0.0f, bp + V3.up * 1.3f, 0.115f, 18, true, 0.05f);
            B("Steel").Cyl(bp + V3.up * 1.3f, bp + V3.up * 1.42f, 0.03f, 8, true, 0.004f);
            B("Steel").Cyl(bp + new V3(0, 1.38f, 0), bp + new V3(0.07f, 1.38f, 0), 0.012f, 6, true);
        }
        BoxMM("Steel", -4.6f, 1.0f, 2.62f, -4.25f, 1.04f, 3.6f, 0.004f);
        BoxMM("Steel", -4.6f, 0.4f, 2.62f, -4.25f, 0.44f, 3.6f, 0.004f);

        // ---- electrical cabinet, door open ----
        float cz0 = 5.15f, cz1 = 6.15f, cx = -4.16f;
        BoxMM("Graphite", -4.6f, 0, cz0, cx, 0.1f, cz1, 0.01f);
        BoxMM("BlueGrey", -4.6f, 0.1f, cz0, -4.55f, 2.1f, cz1, 0.01f);
        BoxMM("BlueGrey", -4.6f, 0.1f, cz0, cx, 2.1f, cz0 + 0.04f, 0.01f);
        BoxMM("BlueGrey", -4.6f, 0.1f, cz1 - 0.04f, cx, 2.1f, cz1, 0.01f);
        BoxMM("BlueGrey", -4.6f, 2.06f, cz0, cx, 2.14f, cz1, 0.015f);
        BoxMM("BlueGrey", -4.6f, 0.1f, cz0, cx, 0.16f, cz1, 0.01f);
        BoxMM("Graphite", -4.55f, 0.16f, cz0 + 0.04f, -4.53f, 2.06f, cz1 - 0.04f, 0);
        for (int r = 0; r < 4; r++) {
            float y = 0.55f + r * 0.38f;
            BoxMM("Steel", -4.53f, y - 0.02f, cz0 + 0.1f, -4.5f, y + 0.02f, cz1 - 0.1f, 0.002f);
            for (int c = 0; c < 8; c++) {
                float z = cz0 + 0.14f + c * 0.092f;
                BoxMM(c % 3 == 0 ? "Graphite" : "OffWhite", -4.52f, y + 0.02f, z, -4.44f, y + 0.17f, z + 0.07f, 0.006f);
                if ((r * 8 + c) % 5 == 1) B(c % 2 == 0 ? "EmitGreen" : "EmitWarm").BoxMM(new V3(-4.441f, y + 0.13f, z + 0.025f), new V3(-4.437f, y + 0.15f, z + 0.045f), 0);
            }
        }
        for (int k = 0; k < 5; k++) {
            var a = new V3(-4.5f, 2.02f, cz0 + 0.15f + k * 0.17f); var b = new V3(-4.48f, 0.3f + k * 0.08f, cz0 + 0.25f + k * 0.12f);
            var p = new List<V3>(); for (int i = 0; i <= 12; i++) { float t = i / 12f; p.Add(V3.Lerp(a, b, t) + new V3(0.06f * Mathf.Sin(t * Mathf.PI), 0, 0)); }
            B("Rubber").Tube(p, 0.009f + 0.003f * (k % 2), 6);
        }
        { // door swung open ~70 degrees around the +Z hinge
            var hinge = new V3(cx, 1.12f, cz1); var dir = new V3(Mathf.Sin(48 * Mathf.Deg2Rad), 0, -Mathf.Cos(48 * Mathf.Deg2Rad));
            var rot = Quaternion.LookRotation(dir);
            B("BlueGrey").Box(hinge + dir * 0.5f + rot * new V3(0.02f, 0, 0), new V3(0.03f, 1.94f, 0.98f), rot, 0.01f);
            B("Graphite").Box(hinge + dir * 0.5f + rot * new V3(-0.003f, 0, 0), new V3(0.012f, 1.8f, 0.86f), rot, 0.004f);
            B("Steel").Box(hinge + dir * 0.85f + rot * new V3(0.06f, 0.1f, 0), new V3(0.03f, 0.22f, 0.03f), rot, 0.004f);
        }
        // ---- workbench + pegboard ----
        float bz0 = 6.45f, bz1 = 8.3f;
        BoxMM("Steel", -4.6f, 0.86f, bz0, -3.85f, 0.92f, bz1, 0.01f);
        BoxMM("Graphite", -4.58f, 0.72f, bz0 + 0.02f, -3.9f, 0.86f, bz1 - 0.02f, 0.008f);
        foreach (float z in new[] { bz0 + 0.05f, bz1 - 0.1f }) foreach (float x in new[] { -4.55f, -3.93f }) BoxMM("Graphite", x, 0, z, x + 0.05f, 0.86f, z + 0.05f, 0.006f);
        BoxMM("Steel", -4.56f, 0.2f, bz0 + 0.05f, -3.92f, 0.23f, bz1 - 0.05f, 0.004f);
        BoxMM("Graphite", -4.6f, 1.0f, bz0, -4.56f, 1.95f, bz1, 0.006f);
        for (int k = 0; k < 9; k++) {
            float z = bz0 + 0.15f + k * 0.18f;
            if (k % 3 == 0) B("Steel").Box(new V3(-4.53f, 1.5f, z), new V3(0.02f, 0.3f, 0.03f), Quaternion.Euler(R(-10, 10), 0, 0), 0.004f);
            else if (k % 3 == 1) B("Ochre").Box(new V3(-4.53f, 1.62f, z), new V3(0.025f, 0.18f, 0.05f), Quaternion.identity, 0.006f);
            else B("Steel").Cyl(new V3(-4.53f, 1.35f, z), new V3(-4.53f, 1.7f, z), 0.012f, 6, true);
        }
        BoxMM("Ochre", -4.45f, 0.92f, 7.25f, -4.0f, 1.14f, 7.7f, 0.015f);
        BoxMM("Graphite", -4.45f, 1.14f, 7.25f, -4.0f, 1.16f, 7.7f, 0.006f);
        B("Steel").Cyl(new V3(-4.22f, 1.22f, 7.35f), new V3(-4.22f, 1.22f, 7.6f), 0.012f, 8, true);
        B("Steel").Cyl(new V3(-4.4f, 0.92f, 8.1f), new V3(-4.4f, 1.15f, 8.1f), 0.05f, 12, true, 0.008f);
        B("Teal").Cyl(new V3(-4.25f, 0.92f, 8.12f), new V3(-4.25f, 1.05f, 8.12f), 0.035f, 12, true, 0.006f);
        // ---- cargo near the mouth ----
        Crate(new V3(-2.95f, 0f, 7.85f), new V3(1.0f, 0.8f, 1.1f), 4f);
        Crate(new V3(-3.02f, 0.8f, 7.9f), new V3(0.78f, 0.66f, 0.8f), -7f);
        Crate(new V3(-2.62f, 0f, 6.1f), new V3(0.62f, 0.56f, 0.62f), 22f);
        // floor cables
        var fc = new List<V3>(); for (int i = 0; i <= 20; i++) { float t = i / 20f; fc.Add(new V3(Mathf.Lerp(-3.3f, -4.15f, t) + Mathf.Sin(t * 5) * 0.2f, 0.028f, Mathf.Lerp(4.92f, 5.5f, t) + Mathf.Sin(t * 3) * 0.1f)); }
        B("Rubber").Tube(fc, 0.025f, 8);
        var fc2 = new List<V3>(); for (int i = 0; i <= 24; i++) { float t = i / 24f; fc2.Add(new V3(-2.7f - Mathf.Sin(t * 2.6f) * 0.5f, 0.022f, Mathf.Lerp(5.4f, 3.1f, t))); }
        B("Ochre").Tube(fc2, 0.018f, 8);
        // ---- work lamp clamped under the inner runway beam ----
        var lp = BayLamp;
        B("Graphite").BoxMM(lp + new V3(-0.06f, 0.14f, -0.06f), lp + new V3(0.06f, 0.4f, 0.06f), 0.01f);
        B("Graphite").Cyl(lp + V3.up * 0.16f, lp, 0.07f, 16, true, 0.0f, 0.24f);
        B("EmitCool").Cyl(lp + V3.up * 0.02f, lp + V3.up * 0.005f, 0.2f, 20, true);
    }

    static readonly V3 BayLamp = new V3(-2.75f, 3.62f, 5.25f);
    static void IBeam(string m, V3 a, V3 b, float h, float w) {
        V3 d = (b - a); float len = d.magnitude; var rot = Quaternion.LookRotation(d / len); V3 c = (a + b) * 0.5f;
        B(m).Box(c + V3.up * (h * 0.5f - 0.015f), new V3(w, 0.03f, len), rot, 0.006f);
        B(m).Box(c - V3.up * (h * 0.5f - 0.015f), new V3(w, 0.03f, len), rot, 0.006f);
        B(m).Box(c, new V3(0.022f, h - 0.05f, len), rot, 0.004f);
    }
    static void Crate(V3 basePos, V3 size, float yaw) {
        var rot = Quaternion.Euler(0, yaw, 0);
        V3 c = basePos + V3.up * size.y * 0.5f;
        B("Graphite").Box(c, size - new V3(0.02f, 0.02f, 0.02f), rot, 0.03f);
        // ribs and ochre bands
        B("Ochre").Box(c + rot * new V3(0, size.y * 0.18f, 0), new V3(size.x + 0.006f, 0.06f, size.z + 0.006f), rot, 0.008f);
        B("Ochre").Box(c - rot * new V3(0, size.y * 0.18f, 0), new V3(size.x + 0.006f, 0.06f, size.z + 0.006f), rot, 0.008f);
        foreach (float sx in new[] { -1f, 1f }) foreach (float sy in new[] { -1f, 1f }) foreach (float sz in new[] { -1f, 1f }) {
            var off = new V3(sx * (size.x * 0.5f - 0.04f), sy * (size.y * 0.5f - 0.04f), sz * (size.z * 0.5f - 0.04f));
            B("Steel").Box(c + rot * off, new V3(0.1f, 0.1f, 0.1f), rot, 0.012f);
        }
        foreach (float sx in new[] { -1f, 1f }) {
            B("Steel").Box(c + rot * new V3(sx * (size.x * 0.5f + 0.012f), size.y * 0.05f, 0), new V3(0.02f, 0.05f, 0.22f), rot, 0.006f);
            B("OffWhite").Box(c + rot * new V3(sx * (size.x * 0.5f + 0.002f), -size.y * 0.02f, size.z * 0.22f), new V3(0.004f, 0.08f, 0.16f), rot, 0.001f);
        }
    }

    // =====================================================================
    static void Recess() {
        float x0 = 2.12f, xr = 3.35f, z0 = 2.9f, z1 = 8.1f, h = 2.9f;
        // viewing ledge: grating floor over the drop, side returns, low ceiling, railing
        BoxMM("Steel", x0, -0.12f, z0, xr, -0.03f, z0 + 0.06f, 0.006f);
        BoxMM("Steel", x0, -0.12f, z1 - 0.06f, xr, -0.03f, z1, 0.006f);
        BoxMM("Steel", xr - 0.06f, -0.14f, z0, xr, -0.03f, z1, 0.006f);
        for (float z = z0 + 0.06f; z < z1 - 0.07f; z += 1.0f) BoxMM("Grate", x0 + 0.01f, -0.028f, z + 0.004f, xr - 0.06f, -0.006f, Mathf.Min(z + 1.0f, z1 - 0.06f) - 0.004f, 0.002f);
        for (float z = z0 + 0.6f; z < z1 - 0.3f; z += 1.0f) B("Graphite").BoxMM(new V3(x0, -0.3f, z), new V3(xr, -0.12f, z + 0.06f), 0.004f);
        foreach (var zz in new[] { (z0 - 0.12f, z0), (z1, z1 + 0.12f) }) {
            BoxMM("Graphite", x0, -0.6f, zz.Item1, xr + 0.25f, h + 0.1f, zz.Item2, 0.01f);
            BoxMM("BlueGrey", xr + 0.02f, -0.6f, zz.Item1 - 0.15f, xr + 0.25f, h + 0.1f, zz.Item2 + 0.15f, 0.02f);
        }
        BoxMM("Graphite", x0, h, z0 - 0.12f, xr + 0.25f, h + 0.12f, z1 + 0.12f, 0);
        BoxMM("BlueGrey", xr - 0.1f, h - 0.25f, z0 - 0.12f, xr + 0.25f, h, z1 + 0.12f, 0.02f);
        for (float z = z0 + 0.25f; z < z1; z += 1.15f) B("Steel").Cyl(new V3(xr - 0.1f, -0.03f, z), new V3(xr - 0.1f, 1.08f, z), 0.022f, 8, true, 0.004f);
        foreach (float y in new[] { 0.55f, 1.08f }) B("Steel").Cyl(new V3(xr - 0.1f, y, z0), new V3(xr - 0.1f, y, z1), 0.022f, 10, true, 0.004f);
        BoxMM("EmitCool", 2.4f, h - 0.006f, z0 + 0.5f, 2.5f, h, z1 - 0.5f, 0);
        // service valves on the ledge side walls
        foreach (var zz in new[] { (z0 + 0.12f, 1f), (z1 - 0.12f, -1f) }) {
            float z = zz.Item1 + zz.Item2 * 0.12f;
            B("Teal").Cyl(new V3(2.75f, -0.1f, z), new V3(2.75f, h, z), 0.07f, 14, false);
            B("Steel").Cyl(new V3(2.75f, 1.2f, z), new V3(2.75f, 1.25f, z), 0.095f, 14, true, 0.008f);
            B("Steel").Cyl(new V3(2.75f, 1.45f, z), new V3(2.75f, 1.45f, z + zz.Item2 * 0.2f), 0.018f, 8, false);
            B("Ochre").Torus(new V3(2.75f, 1.45f, z + zz.Item2 * 0.2f), V3.forward, 0.12f, 0.012f, 22, 6);
            B("Graphite").Cyl(new V3(2.6f, 1.75f, z), new V3(2.6f, 1.75f, z + zz.Item2 * 0.08f), 0.05f, 14, true, 0.006f);
            B("Gauge").CardUV(new V3(2.6f, 1.75f, z + zz.Item2 * 0.081f), new V3(0.045f * zz.Item2, 0, 0), new V3(0, 0.045f, 0), new V3(0, 0, zz.Item2), new Rect(0, 0, 1, 1));
        }

        sec = "Shaft";
        // sealed enclosure so no sky can ever show through the glass (kept close enough that live exp2 fog stays dark)
        BoxMM("Void", 40f, -32f, -36f, 41f, 30f, 46f, 0); BoxMM("Void", 3.3f, -32f, -36f, 41f, 30f, -35f, 0);
        BoxMM("Void", 3.3f, -32f, 45f, 41f, 30f, 46f, 0); BoxMM("Void", 3.3f, -33f, -36f, 41f, -32f, 46f, 0);
        BoxMM("Void", 3.3f, 30f, -36f, 41f, 31f, 46f, 0);
        BoxMM("Void", 3.3f, -32f, -36f, 3.6f, 30f, z0 - 0.12f, 0); BoxMM("Void", 3.3f, -32f, z1 + 0.12f, 3.6f, 30f, 46f, 0);
        BoxMM("Void", 3.3f, -32f, z0 - 0.15f, 3.6f, -0.6f, z1 + 0.15f, 0); BoxMM("Void", 3.3f, h + 0.1f, z0 - 0.15f, 3.6f, 30f, z1 + 0.15f, 0);
        for (float z = -10f; z < 20f; z += 3.2f) {
            if (z > 1.8f && z < 8.6f) continue;   // keep the window view open
            B("ShaftDark").BoxMM(new V3(3.6f, -30f, z), new V3(4.1f, 26f, z + 0.35f), 0.03f);
        }
        BoxMM("Graphite", 1.95f, -30f, z0 - 0.12f, 2.12f, -0.03f, z1 + 0.12f, 0);
        // one readable crossing truss, slightly skewed, in the middle distance
        Truss(new V3(8.6f, 0.9f, -26f), new V3(10.8f, 1.7f, 38f), 1.2f);
        // dark gap, then a far structure with pinlights
        var r2 = new System.Random(77);
        BoxMM("ShaftDark", 22.5f, -30f, -34f, 24f, 28f, 44f, 0);
        for (float y = -20f; y < 22f; y += 5.5f) BoxMM("ShaftDark", 20.5f, y, -34f, 22.5f, y + 0.6f, 44f, 0.05f);
        for (int k = 0; k < 8; k++) { float z = -30f + k * 10f; BoxMM("ShaftDark", 20.2f, -30f, z, 22.5f, 28f, z + 1.4f, 0.05f); }
        for (int k = 0; k < 160; k++) {
            float y = (float)(r2.NextDouble() * 40 - 18); float z = (float)(r2.NextDouble() * 70 - 28);
            float sz = 0.06f + (float)r2.NextDouble() * 0.09f;
            string m = r2.NextDouble() < 0.7 ? "EmitPinWarm" : "EmitPinCool";
            B(m).BoxMM(new V3(20.4f, y, z), new V3(20.45f, y + sz, z + sz * (r2.NextDouble() < 0.3 ? 4 : 1)), 0);
        }
        for (int k = 0; k < 70; k++) {   // deeper scattered pinlights for parallax
            float x = 30f + (float)r2.NextDouble() * 8f, y = (float)(r2.NextDouble() * 34 - 15), z = (float)(r2.NextDouble() * 70 - 28);
            B(r2.NextDouble() < 0.5 ? "EmitPinWarm" : "EmitPinCool").BoxMM(new V3(x, y, z), new V3(x + 0.12f, y + 0.12f, z + 0.12f), 0);
        }
        // faint haze layer between truss and far structure so the truss reads as a silhouette
        B("FXHaze").Quad(new V3(16f, -8f, -24f), new V3(16f, -8f, 36f), new V3(16f, 10f, 36f), new V3(16f, 10f, -24f), V3.left, new Rect(0, 0, 1, 1));
        sec = "Recess";
    }

    static void Truss(V3 a, V3 b, float w) {
        V3 d = (b - a).normalized; V3 side = V3.Cross(V3.up, d).normalized; V3 up = V3.Cross(d, side).normalized;
        float len = (b - a).magnitude; float hw = w * 0.5f;
        V3[] corners = { side * hw + up * hw, -side * hw + up * hw, -side * hw - up * hw, side * hw - up * hw };
        foreach (var c in corners) B("ShaftMetal").Cyl(a + c, b + c, 0.07f, 8, false);
        int n = Mathf.RoundToInt(len / 1.6f);
        for (int i = 0; i < n; i++) {
            V3 p0 = a + d * (len * i / n), p1 = a + d * (len * (i + 1) / n);
            for (int f = 0; f < 4; f++) {
                V3 c0 = corners[f], c1 = corners[(f + 1) % 4];
                B("ShaftMetal").Cyl(p0 + c0, p0 + c1, 0.035f, 5, false);
                B("ShaftMetal").Cyl(((i & 1) == 0 ? p0 + c0 : p1 + c0), ((i & 1) == 0 ? p1 + c1 : p0 + c1), 0.03f, 5, false);
            }
            if (i % 4 == 2) B("EmitPinWarm").Cyl(p0 - up * (hw + 0.02f), p0 - up * (hw + 0.08f), 0.05f, 8, true);
        }
        // catwalk deck on top
        B("ShaftDark").Box((a + b) * 0.5f + up * (hw + 0.03f), new V3(w + 0.4f, 0.04f, len), Quaternion.LookRotation(d, up), 0.01f);
    }

    // =====================================================================
    static void Door() {
        // outer portal
        foreach (int s in new[] { -1, 1 }) {
            BoxS("OffWhite", s, 1.25f, 2.45f, 0, 3.0f, 14.35f, 14.78f, 0.03f);
            BoxS("Graphite", s, 1.3f, 2.45f, 0, 0.18f, 14.3f, 14.8f, 0.02f);
            B("OffWhite").Box(new V3(s * 1.25f, 2.92f, 14.565f), new V3(0.5f, 0.5f, 0.43f), Quaternion.Euler(0, 0, 45), 0.02f);
            for (float y = 0.4f; y < 2.8f; y += 0.55f) B("Steel").Bolt(new V3(s * 1.6f, y, 14.35f), V3.back, 0.016f);
            // warning lamp housings
            BoxS("Graphite", s, 1.48f, 1.72f, 2.5f, 2.72f, 14.26f, 14.35f, 0.015f);
            B("EmitWarm").Cyl(new V3(s * 1.6f, 2.61f, 14.26f), new V3(s * 1.6f, 2.61f, 14.24f), 0.07f, 16, true);
            // inner step with worn hazard paint
            BoxS("Hazard", s, 1.12f, 1.28f, 0, 2.74f, 14.78f, 15.36f, 0.015f);
            foreach (float y in new[] { 0.55f, 1.4f, 2.25f })
                BoxS("Steel", s, 1.06f, 1.13f, y - 0.09f, y + 0.09f, 15.1f, 15.36f, 0.008f);
        }
        BoxMM("OffWhite", -2.45f, 2.9f, 14.35f, 2.45f, 3.92f, 14.78f, 0.03f);
        BoxMM("Hazard", -1.28f, 2.72f, 14.78f, 1.28f, 2.92f, 15.36f, 0.015f);
        BoxMM("Graphite", -1.3f, 2.92f, 14.78f, 1.3f, 3.92f, 15.6f, 0);
        foreach (int s in new[] { -1, 1 }) BoxS("Graphite", s, 1.28f, 2.45f, 0, 3.92f, 14.78f, 15.6f, 0);
        // header underside warm strip (indirect)
        BoxMM("EmitWarmDim", -0.9f, 2.715f, 14.95f, 0.9f, 2.72f, 15.05f, 0);
        // threshold plate
        BoxMM("Steel", -1.25f, 0, 14.35f, 1.25f, 0.03f, 15.36f, 0.008f);
        for (float z = 14.5f; z < 15.3f; z += 0.12f) BoxMM("Void", -1.1f, 0.029f, z, 1.1f, 0.031f, z + 0.015f, 0);
        // door leaves
        foreach (int s in new[] { -1, 1 }) {
            BoxS("BlueGrey", s, 0.006f, 1.14f, 0.0f, 2.74f, 15.36f, 15.58f, 0.012f);
            foreach (float y in new[] { 0.32f, 1.28f, 2.1f })
                BoxS("Steel", s, 0.05f, 1.06f, y, y + 0.12f, 15.33f, 15.36f, 0.006f);
            BoxS("OffWhite", s, 0.05f, 1.06f, 0.06f, 0.3f, 15.34f, 15.36f, 0.006f);
            // window slit with warm light beyond
            BoxS("Graphite", s, 0.3f, 0.62f, 1.62f, 2.02f, 15.33f, 15.36f, 0.01f);
            BoxS("EmitWarm", s, 0.36f, 0.56f, 1.68f, 1.96f, 15.345f, 15.35f, 0);
            for (float y = 0.45f; y < 2.3f; y += 0.85f) B("Steel").Bolt(new V3(s * 0.95f, y + 0.4f, 15.36f), V3.back, 0.014f);
        }
        BoxMM("Rubber", -0.03f, 0, 15.32f, 0.03f, 2.74f, 15.4f, 0.006f);
        B("Stencil").CardUV(new V3(0, 0.86f, 15.328f), new V3(0.44f, 0, 0), new V3(0, 0.22f, 0), V3.back, new Rect(0, 0, 1, 1));
        // pistons on the inner step
        foreach (int s in new[] { -1, 1 }) {
            B("Steel").Cyl(new V3(s * 1.05f, 2.55f, 14.85f), new V3(s * 0.95f, 2.66f, 15.28f), 0.035f, 10, true, 0.004f);
            B("Graphite").Cyl(new V3(s * 1.08f, 2.5f, 14.8f), new V3(s * 1.04f, 2.56f, 14.98f), 0.05f, 10, true, 0.006f);
        }
        // sealed space behind
        BoxMM("Graphite", -2.45f, 0, 15.6f, 2.45f, 3.92f, 16.4f, 0);
    }

    // =====================================================================
    static void Panel() {
        float x = 1.97f, y = PanelPos.y, z = PanelPos.z;
        BoxMM("Hazard", x - 0.03f, y - 0.4f, z - 0.33f, x + 0.03f, y + 0.4f, z + 0.33f, 0.012f);
        BoxMM("OffWhite", x - 0.13f, y - 0.33f, z - 0.27f, x - 0.03f, y + 0.33f, z + 0.27f, 0.025f);
        BoxMM("Graphite", x - 0.135f, y + 0.02f, z - 0.22f, x - 0.125f, y + 0.27f, z + 0.18f, 0.006f);
        B("Screen").CardUV(new V3(x - 0.1365f, y + 0.145f, z - 0.02f), new V3(0, 0, -0.185f), new V3(0, 0.115f, 0), V3.left, new Rect(0, 0, 1, 1));
        for (int r = 0; r < 4; r++) for (int c = 0; c < 3; c++) {
            float yy = y - 0.27f + r * 0.065f, zz = z - 0.2f + c * 0.07f;
            BoxMM(r == 3 && c == 2 ? "EmitWarm" : "Graphite", x - 0.15f, yy, zz, x - 0.13f, yy + 0.05f, zz + 0.055f, 0.006f);
        }
        // pull lever
        BoxMM("Graphite", x - 0.16f, y - 0.28f, z + 0.1f, x - 0.13f, y - 0.02f, z + 0.22f, 0.008f);
        B("Steel").Cyl(new V3(x - 0.17f, y - 0.25f, z + 0.16f), new V3(x - 0.17f, y - 0.05f, z + 0.16f), 0.016f, 10, true, 0.003f);
        B("Ochre").Cyl(new V3(x - 0.17f, y - 0.05f, z + 0.16f), new V3(x - 0.23f, y - 0.0f, z + 0.16f), 0.018f, 10, true, 0.004f);
        // status lamp + conduit
        B("EmitWarm").Cyl(new V3(x - 0.13f, y + 0.3f, z + 0.22f), new V3(x - 0.145f, y + 0.3f, z + 0.22f), 0.014f, 10, true);
        B("Steel").Cyl(new V3(x - 0.06f, y + 0.33f, z + 0.2f), new V3(x - 0.06f, 2.7f, z + 0.2f), 0.022f, 8, false);
        B("Steel").Cyl(new V3(x - 0.06f, y + 0.33f, z - 0.2f), new V3(x - 0.06f, 2.7f, z - 0.2f), 0.016f, 8, false);
    }

    // =====================================================================
    // contact shadows / AO cards (unlit transparent, no shadows)
    static void Blob(V3 c, float sx, float sz, float yaw = 0) {
        var r = Quaternion.Euler(0, yaw, 0);
        B("FXBlob").CardUV(c + V3.up * 0.006f, r * new V3(sx, 0, 0), r * new V3(0, 0, sz), V3.up, new Rect(0, 0, 1, 1));
    }
    static void AOFloor(float x0, float x1, float z0, float z1, int dirSign, bool alongZ) {
        // strip on the floor whose dark edge hugs the wall at x0 (alongZ) fading toward x1
        float y = 0.004f;
        if (alongZ) {
            var a = new V3(x0, y, z0); var b = new V3(x0, y, z1); var c = new V3(x1, y, z1); var d = new V3(x1, y, z0);
            B("FXAO").Quad(a, b, c, d, V3.up, new Rect(0, 0, 1, 1));
            // reorder uvs: v=0 at wall: Quad uses u along a->b, v along a->d
        } else {
            var a = new V3(x0, y, z0); var b = new V3(x1, y, z0); var c = new V3(x1, y, z1); var d = new V3(x0, y, z1);
            B("FXAO").Quad(a, b, c, d, V3.up, new Rect(0, 0, 1, 1));
        }
    }
    static void Decals() {
        // wall bases (floor side)
        float[] zs = { -10.0f, 2.49f, 8.51f, 14.35f };
        AOFloor(-1.93f, -1.45f, -9.95f, 2.1f, 1, true); AOFloor(-1.93f, -1.45f, 8.9f, 14.35f, 1, true);
        AOFloor(1.93f, 1.45f, -9.95f, 14.35f, 1, true);
        AOFloor(-4.6f, -4.1f, 2.49f, 8.51f, 1, true);
        AOFloor(-4.6f, -2.2f, 2.49f, 2.9f, 1, false); AOFloor(-4.6f, -2.2f, 8.51f, 8.1f, 1, false);
        AOFloor(-1.25f, 1.25f, -10.0f, -9.4f, 1, false);
        AOFloor(-1.12f, 1.12f, 15.33f, 14.7f, 1, false);

        // rib feet
        foreach (var z in Ribs) foreach (int s in new[] { -1, 1 }) Blob(new V3(s * 1.78f, 0, z), 0.28f, 0.42f);
        // props
        Blob(new V3(-2.95f, 0, 7.85f), 0.68f, 0.76f, 4); Blob(new V3(-3.45f, 0, 6.55f), 0.7f, 0.55f); Blob(new V3(-2.62f, 0, 6.1f), 0.45f, 0.45f, 22);
        Blob(new V3(-3.75f, 0, 3.95f), 0.85f, 1.2f); Blob(new V3(-4.38f, 0, 5.65f), 0.4f, 0.65f);
        Blob(new V3(-4.25f, 0, 7.4f), 0.5f, 1.1f); Blob(new V3(-4.35f, 0, 3.1f), 0.35f, 0.55f);

        // ceiling corners under ribs beams (above): darken shoulder joints a touch on the walls
        foreach (var w in new[] { (-1, -9.95f, 2.1f), (-1, 8.9f, 14.35f), (1, -9.95f, 14.35f) }) {
            // vertical AO strips at wall base, facing into the corridor
            int s = w.Item1;
            var a = new V3(s * 1.928f, 0.07f, w.Item2); var b = new V3(s * 1.928f, 0.07f, w.Item3);
            var c = new V3(s * 1.928f, 0.5f, w.Item3); var d = new V3(s * 1.928f, 0.5f, w.Item2);
            B("FXAO").Quad(a, b, c, d, new V3(-s, 0, 0), new Rect(0, 0, 1, 1));
        }
    }

    // =====================================================================
    static Light AddLight(Transform p, string name, LightType t, V3 pos, V3 dir, Color c, float intensity, float range, float angle = 0, float inner = 0, bool shadows = false) {
        var go = new GameObject(name); go.transform.SetParent(p, false);
        go.transform.position = pos;
        if (dir != V3.zero) go.transform.rotation = Quaternion.LookRotation(dir, Mathf.Abs(dir.normalized.y) > 0.9f ? V3.forward : V3.up);
        var l = go.AddComponent<Light>();
        l.type = t; l.color = c; l.intensity = intensity; l.range = range;
        if (t == LightType.Spot) { l.spotAngle = angle; l.innerSpotAngle = inner; }
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
        l.shadowBias = 0.02f; l.shadowNormalBias = 0.3f;
        l.lightmapBakeType = LightmapBakeType.Realtime;
        return l;
    }
    static void Lights(Transform root) {
        var lr = new GameObject("Lights").transform; lr.SetParent(root, false);
        var cool = new Color(0.78f, 0.88f, 1f); var warm = new Color(1f, 0.6f, 0.32f);
        AddLight(lr, "Fixture_Mid", LightType.Spot, new V3(0, 3.27f, -1.9f), V3.down, cool, 9f, 7.5f, 150, 70, true);
        AddLight(lr, "Fixture_Threshold", LightType.Spot, new V3(0, 3.27f, 10.15f), V3.down, new Color(0.92f, 0.93f, 1f), 5f, 6.5f, 150, 60);
        AddLight(lr, "Bay_WorkLamp", LightType.Spot, BayLamp - V3.up * 0.02f, new V3(-0.25f, -1f, 0.35f), cool, 32f, 7f, 92, 38, true);
        AddLight(lr, "Bay_PoolBounce", LightType.Point, new V3(-2.6f, 0.6f, 6.0f), V3.zero, new Color(0.6f, 0.72f, 0.85f), 0.7f, 3.6f);
        AddLight(lr, "Bay_HighFill", LightType.Point, new V3(-3.6f, 4.2f, 4.0f), V3.zero, new Color(0.55f, 0.65f, 0.8f), 0.6f, 3.5f);
        AddLight(lr, "Ledge_Fill", LightType.Point, new V3(2.6f, 2.5f, 5.5f), V3.zero, new Color(0.55f, 0.75f, 0.9f), 1.0f, 3.2f);
        AddLight(lr, "Shaft_TrussRim", LightType.Spot, new V3(15f, 8f, 5.5f), new V3(-0.6f, -0.62f, -0.05f), new Color(0.55f, 0.72f, 0.95f), 28f, 16f, 45, 18);
        AddLight(lr, "Door_Header", LightType.Spot, new V3(0, 2.68f, 14.5f), new V3(0, -0.62f, 0.78f), warm, 4.5f, 4.5f, 78, 40, true);
        AddLight(lr, "Threshold_Bounce", LightType.Point, new V3(0, 0.35f, 14.1f), V3.zero, new Color(1f, 0.55f, 0.28f), 0.6f, 3.2f);
        AddLight(lr, "Door_LampL", LightType.Point, new V3(-1.6f, 2.61f, 14.1f), V3.zero, new Color(1f, 0.5f, 0.15f), 0.7f, 1.6f);
        AddLight(lr, "Door_LampR", LightType.Point, new V3(1.6f, 2.61f, 14.1f), V3.zero, new Color(1f, 0.5f, 0.15f), 0.7f, 1.6f);
        AddLight(lr, "Panel_Glow", LightType.Point, PanelPos + new V3(-0.3f, -0.38f, 0), V3.zero, new Color(0.4f, 0.9f, 0.85f), 0.18f, 0.9f);
        AddLight(lr, "Rear_Rim", LightType.Point, new V3(0, 2.9f, -9.3f), V3.zero, new Color(0.45f, 0.6f, 0.85f), 0.25f, 3.0f);
    }

    static void Fx(Transform root) {
        var fx = new GameObject("FX").transform; fx.SetParent(root, false);
        // light shafts: crossed trapezoid cards (meshes built here into their own section)
        var b = new MeshBuf(); var bw = new MeshBuf();
        void Cone(MeshBuf mb, V3 top, float rt, float rb, float h) {
            for (int k = 0; k < 3; k++) {
                float a = k * Mathf.PI / 3; var dir = new V3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var p0 = top + dir * rt; var p1 = top - dir * rt; var p2 = top + V3.down * h - dir * rb; var p3 = top + V3.down * h + dir * rb;
                // u across, v=1 at the fixture (top)
                mb.Quad(p3, p2, p1, p0, V3.Cross(dir, V3.up), new Rect(0, 0, 1, 1));
            }
        }
        Cone(b, BayLamp, 0.18f, 1.25f, 3.5f);
        Cone(b, new V3(0, 3.28f, -1.9f), 0.12f, 1.1f, 3.2f);
        Cone(bw, new V3(0, 2.7f, 14.9f), 0.7f, 1.3f, 2.6f);
        MeshFx(fx, "Shaft_Cool", b, "FXShaftCool");
        MeshFx(fx, "Shaft_Warm", bw, "FXShaftWarm");
        // dust motes in the work-light pool
        var dgo = new GameObject("Dust_WorkPool"); dgo.transform.SetParent(fx, false); dgo.transform.position = new V3(-3.0f, 1.6f, 5.6f);
        var ps = dgo.AddComponent<ParticleSystem>();
        var main = ps.main; main.loop = true; main.startLifetime = 14f; main.startSpeed = 0.02f; main.startSize = new ParticleSystem.MinMaxCurve(0.006f, 0.014f);
        main.maxParticles = 120; main.simulationSpace = ParticleSystemSimulationSpace.World; main.prewarm = true; main.startColor = new Color(0.8f, 0.88f, 1f, 0.5f);
        var em = ps.emission; em.rateOverTime = 8f;
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new V3(1.6f, 2.2f, 1.6f);
        var no = ps.noise; no.enabled = true; no.strength = 0.03f; no.frequency = 0.3f;
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.3f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
        col.color = g;
        var pr = dgo.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = mats["FXDust"]; pr.shadowCastingMode = ShadowCastingMode.Off;
    }
    static void MeshFx(Transform p, string name, MeshBuf b, string mat) {
        var mesh = b.ToMesh("FX_" + name);
        var go = new GameObject(name); go.transform.SetParent(p, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mats[mat]; mr.shadowCastingMode = ShadowCastingMode.Off;
        extraMeshes.Add(mesh);
    }
    static readonly List<Mesh> extraMeshes = new List<Mesh>();

    // =====================================================================
    static void Col(Transform p, string name, V3 min, V3 max) {
        var go = new GameObject(name); go.transform.SetParent(p, false);
        go.transform.localPosition = (min + max) * 0.5f;
        go.AddComponent<BoxCollider>().size = max - min;
        go.isStatic = true;
    }
    static void Collision(Transform root) {
        var c = new GameObject("Collision").transform; c.SetParent(root, false);
        Col(c, "Floor", new V3(-5, -0.5f, -11), new V3(5, 0, 17));
        Col(c, "Ceiling", new V3(-5, 3.2f, -11), new V3(5, 3.8f, 17));
        Col(c, "Wall_L_A", new V3(-2.8f, 0, -11), new V3(-1.86f, 3.4f, 2.5f));
        Col(c, "Wall_L_B", new V3(-2.8f, 0, 8.5f), new V3(-1.86f, 3.4f, 15f));
        Col(c, "Wall_R", new V3(1.86f, 0, -11), new V3(2.8f, 3.4f, 15f));
        Col(c, "Ledge_Guard", new V3(1.86f, 0, 2.8f), new V3(3.5f, 3.0f, 8.2f));
        Col(c, "Rear_Seal", new V3(-3, 0, -11), new V3(3, 3.8f, -9.86f));
        Col(c, "Door_Seal", new V3(-3, 0, 15.3f), new V3(3, 3.8f, 16.5f));
        Col(c, "Door_JambL", new V3(-3, 0, 14.3f), new V3(-1.1f, 3.8f, 15.4f));
        Col(c, "Door_JambR", new V3(1.1f, 0, 14.3f), new V3(3, 3.8f, 15.4f));
        Col(c, "Door_Header", new V3(-1.2f, 2.7f, 14.3f), new V3(1.2f, 3.8f, 15.4f));
        Col(c, "Bay_Back", new V3(-5.2f, 0, 2.2f), new V3(-4.55f, 3.2f, 8.8f));
        Col(c, "Bay_SideA", new V3(-5.2f, 0, 2.1f), new V3(-1.86f, 3.2f, 2.49f));
        Col(c, "Bay_SideB", new V3(-5.2f, 0, 8.51f), new V3(-1.86f, 3.2f, 8.9f));
        Col(c, "Bay_Ceiling", new V3(-5.2f, 4.55f, 2.2f), new V3(-1.2f, 5.0f, 8.8f));
        Col(c, "Bay_Load", new V3(-4.2f, 1.1f, 5.95f), new V3(-2.65f, 2.15f, 7.15f));
        Col(c, "Bay_Compressor", new V3(-4.5f, 0, 2.9f), new V3(-3.0f, 1.2f, 5.0f));
        Col(c, "Bay_Bottles", new V3(-4.6f, 0, 2.6f), new V3(-4.2f, 1.45f, 3.5f));
        Col(c, "Bay_Cabinet", new V3(-4.6f, 0, 5.1f), new V3(-4.1f, 2.15f, 6.2f));
        Col(c, "Bay_CabinetDoor", new V3(-4.16f, 0.1f, 5.8f), new V3(-3.2f, 2.1f, 6.2f));
        Col(c, "Bay_Bench", new V3(-4.6f, 0, 6.45f), new V3(-3.85f, 1.2f, 8.3f));
        Col(c, "Bay_CrateStack", new V3(-3.5f, 0, 7.2f), new V3(-2.4f, 1.48f, 8.5f));
        var g = new GameObject("Bay_CrateSmall"); g.transform.SetParent(c, false); g.transform.localPosition = new V3(-2.62f, 0.28f, 6.1f);
        g.transform.localRotation = Quaternion.Euler(0, 22, 0); g.AddComponent<BoxCollider>().size = new V3(0.62f, 0.56f, 0.62f);
    }

    static void Probe(Transform root) {
        var go = new GameObject("ReflectionProbe"); go.transform.SetParent(root, false);
        go.transform.localPosition = new V3(0, 1.6f, 3.0f);
        var rp = go.AddComponent<ReflectionProbe>();
        rp.mode = ReflectionProbeMode.Custom;
        rp.size = new V3(9.6f, 5.4f, 27.5f); rp.center = new V3(-0.4f, 0.9f, 0.2f);
        rp.boxProjection = true; rp.resolution = 256; rp.hdr = false; rp.intensity = 1f;   // LDR: HDR probe decoded red on M1 Forward+ atlas
        rp.importance = 1; rp.blendDistance = 0.5f;
        var cube = AssetDatabase.LoadAssetAtPath<Texture>(ReflPath);
        if (cube != null) rp.customBakedTexture = cube;
    }

    // called after a stage scene exists: bake the probe and store it on the prefab
    public static void BakeProbe(ReflectionProbe inScene) {
        bool ok = Lightmapping.BakeReflectionProbe(inScene, ReflPath);
        AssetDatabase.ImportAsset(ReflPath);
        var ti = AssetImporter.GetAtPath(ReflPath) as TextureImporter;
        if (ti != null) { ti.textureCompression = TextureImporterCompression.CompressedHQ; ti.SaveAndReimport(); }
        var cube = AssetDatabase.LoadAssetAtPath<Texture>(ReflPath);
        Debug.Log($"[Airlock07] reflection bake ok={ok} tex={cube}");
        var contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        var rp = contents.GetComponentInChildren<ReflectionProbe>();
        rp.mode = ReflectionProbeMode.Custom; rp.customBakedTexture = cube;
        PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
        PrefabUtility.UnloadPrefabContents(contents);
    }
}
}
