using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class Balance {
    static void Fill(float x,float y,float z,Color color,float power,float radius) {
        var l=new GameObject("Bounce").AddComponent<Light>();
        l.type=LightType.Point; l.transform.position=new Vector3(x,y,z);
        l.color=color; l.intensity=power; l.range=radius;
    }
    public static void Build() {
        var scene=EditorSceneManager.OpenScene("Assets/Look.unity");
        foreach(var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) {
            if(l.name=="Bounce") Object.DestroyImmediate(l.gameObject);
            else if(l.type==LightType.Spot) {
                var z=l.transform.position.z;
                l.intensity=z==0 || z==8 ? 46:15;
            }
        }
        RenderSettings.ambientLight=new Color(.24f,.30f,.38f);
        var blue=new Color(.57f,.84f,1);
        Fill(-1.75f,2.55f,-1.9f,blue,6,5.8f);
        Fill(1.5f,3.55f,4,blue,7,6.4f);
        Fill(-2,2.3f,10,blue,4,5);
        Fill(.65f,2.8f,13.5f,new Color(1,.67f,.33f),5,5);
        Fill(2.6f,.8f,-2.4f,new Color(1,.45f,.18f),2.2f,4);
        foreach(var probe in Object.FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None)) probe.intensity=1.25f;
        var grade=Object.FindFirstObjectByType<Volume>().sharedProfile;
        if(!grade.TryGet<ColorAdjustments>(out var color)) {
            color=grade.Add<ColorAdjustments>();
            AssetDatabase.AddObjectToAsset(color,grade);
        }
        color.postExposure.Override(.65f);
        color.saturation.Override(-9);
        EditorUtility.SetDirty(color);
        EditorUtility.SetDirty(grade);
        EditorSceneManager.SaveScene(scene);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/Look.unity",true)};
        AssetDatabase.SaveAssets();
        ExportDemo.Build();
    }
}
