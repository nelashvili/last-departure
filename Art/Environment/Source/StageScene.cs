// Staging only (not delivered): scene that mirrors the live Corridor.unity render setup,
// reflection bake, and a macOS player build for real-time captures + measurements.
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Airlock07Gen {
public static class StageScene {
    public const string ScenePath = "Assets/Stage/Stage.unity";

    // live settings copied from Veyra/Assets/Editor/Setup.cs (read-only reference)
    public static void ApplyLiveRenderSettings() {
        // Look.unity (live comparison baseline, read 2026-12-14 23:35)
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.24f, 0.3f, 0.38f);
        RenderSettings.ambientEquatorColor = new Color(0.114f, 0.125f, 0.133f);
        RenderSettings.ambientGroundColor = new Color(0.047f, 0.043f, 0.035f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.075f, 0.155f, 0.21f);
        RenderSettings.fogDensity = 0.022f;
        RenderSettings.skybox = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
    }

    public static void Build(bool bake) {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        ApplyLiveRenderSettings();
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnvBuild.PrefabPath);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var vol = new GameObject("Grade").AddComponent<Volume>();
        vol.isGlobal = true; vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Stage/Grade.asset");
        var rig = new GameObject("Walk"); rig.transform.position = EnvBuild.Spawn;
        var cam = new GameObject("Lens").AddComponent<Camera>();
        cam.tag = "MainCamera"; cam.transform.SetParent(rig.transform, false);
        cam.transform.localPosition = Vector3.up * EnvBuild.EyeHeight;
        cam.nearClipPlane = .045f; cam.fieldOfView = 53; cam.farClipPlane = 60;
        cam.clearFlags = CameraClearFlags.Skybox;   // like live: proves the shaft enclosure hides the sky
        cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        cam.gameObject.AddComponent<StageRunner>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        if (bake) {
            var rp = inst.GetComponentInChildren<ReflectionProbe>();
            EnvBuild.BakeProbe(rp);
            EditorSceneManager.SaveScene(scene, ScenePath);
        }
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
    }

    public static void BuildPlayer() {
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.resizableWindow = false; PlayerSettings.runInBackground = true;
        PlayerSettings.productName = "A07Stage"; PlayerSettings.companyName = "Airlock07Staging";
        PlayerSettings.usePlayerLog = true;
        try { PlayerSettings.SplashScreen.show = false; } catch { }
        var opts = new BuildPlayerOptions {
            scenes = new[] { ScenePath },
            locationPathName = "Build/A07Stage.app",
            target = BuildTarget.StandaloneOSX,
            options = BuildOptions.None
        };
        var rep = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"[Airlock07] player build: {rep.summary.result} {rep.summary.totalSize / 1048576f:F1} MB in {rep.summary.totalTime}");
        if (rep.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) EditorApplication.Exit(2);
    }

    // Recommended-settings player: copy of the live pipeline + additional-light soft shadows + SSAO.
    // Only staging assets are touched; Veyra's DeckPipeline is not modified.
    // batch entry points
    // Guard: the staging project must render with the copied live pipeline.
    static void EnsurePipeline() {
        var pipe = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Stage/DeckPipeline.asset");
        if (GraphicsSettings.defaultRenderPipeline != pipe) GraphicsSettings.defaultRenderPipeline = pipe;
        QualitySettings.renderPipeline = pipe;   // explicit, per primary agent's staging render check
        Debug.Log($"[Airlock07] pipeline: {GraphicsSettings.currentRenderPipeline?.name ?? "NONE"}");
        if (GraphicsSettings.currentRenderPipeline == null) EditorApplication.Exit(3);
    }
    public static void CI_All() {
        EnsurePipeline();
        EnvTex.GenerateAll();
        EnvBuild.BuildPrefab();
        Build(true);
        Stats();
        BuildPlayer();
    }
    public static void CI_Geo() {   // skip texture regeneration
        EnsurePipeline();
        EnvBuild.BuildPrefab();
        Build(true);
        Stats();
        BuildPlayer();
    }


    public static void Stats() {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(EnvBuild.PrefabPath);
        int tris = 0, verts = 0, renderers = 0, lights = 0, cols = 0;
        var matsUsed = new System.Collections.Generic.HashSet<Material>();
        foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true)) { tris += mf.sharedMesh.triangles.Length / 3; verts += mf.sharedMesh.vertexCount; }
        foreach (var r in prefab.GetComponentsInChildren<Renderer>(true)) { renderers++; foreach (var m in r.sharedMaterials) matsUsed.Add(m); }
        lights = prefab.GetComponentsInChildren<Light>(true).Length;
        cols = prefab.GetComponentsInChildren<Collider>(true).Length;
        long texBytes = 0;
        foreach (var g in AssetDatabase.FindAssets("t:Texture", new[] { EnvBuild.Root })) {
            var t = AssetDatabase.LoadAssetAtPath<Texture>(AssetDatabase.GUIDToAssetPath(g));
            texBytes += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t);
        }
        string s = $"[Airlock07] STATS tris={tris} verts={verts} renderers={renderers} materials={matsUsed.Count} lights={lights} colliders={cols} textureMemoryEditorMB={texBytes / 1048576f:F1}";
        Debug.Log(s);
        System.IO.File.WriteAllText("Build/prefab_stats.txt", s + "\n");
    }
}
}
