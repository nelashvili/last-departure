using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Builds Assets/Integrated.unity: the cold freight deck for The Last Departure, using the Airlock07 environment prefab.
// Lighting/grading match Look.unity (the baseline the prefab was tuned against).
public static class Freight {
    public static void Make() {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Environment/Airlock07.prefab");
        var env = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        env.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.24f, .3f, .38f);
        RenderSettings.ambientEquatorColor = new Color(.114f, .125f, .133f);
        RenderSettings.ambientGroundColor = new Color(.047f, .043f, .035f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = .022f; RenderSettings.fogColor = new Color(.075f, .155f, .21f);

        var vol = new GameObject("Grade").AddComponent<Volume>();
        vol.isGlobal = true; vol.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Grade.asset");

        var walk = new GameObject("Walk"); walk.transform.position = new Vector3(.55f, .05f, -4.8f);
        var body = walk.AddComponent<CharacterController>(); body.height = 1.8f; body.radius = .31f; body.center = Vector3.up * .91f;
        walk.AddComponent<Walk>();
        var cam = new GameObject("Lens").AddComponent<Camera>(); cam.tag = "MainCamera";
        cam.transform.SetParent(walk.transform, false); cam.transform.localPosition = Vector3.up * 1.61f;
        cam.fieldOfView = 57; cam.nearClipPlane = .04f; cam.farClipPlane = 200;
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true; data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
        cam.gameObject.AddComponent<AudioListener>();

        EditorSceneManager.SaveScene(scene, "Assets/Integrated.unity");
        AssetDatabase.SaveAssets();
        Debug.Log("[Freight] Integrated.unity written");
    }
    public static void MakeAndBuild() { Make(); Observatory.IntroBuild(); }
}
