using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
public static class Finish {
    public static void Apply() {
        var scene=EditorSceneManager.OpenScene("Assets/Corridor.unity");
        GameObject.Find("Veyra | Airlock 07").transform.rotation=Quaternion.Euler(0,180,0);
        foreach(string name in new[]{"Frost","Signal","Heat"}) {
            var mat=AssetDatabase.LoadAssetAtPath<Material>("Assets/"+name+".mat");
            mat.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;
            mat.EnableKeyword("_EMISSION");
            EditorUtility.SetDirty(mat);
        }
        if(!GameObject.Find("Rear bulkhead")) {
            var cap=GameObject.CreatePrimitive(PrimitiveType.Cube);
            cap.name="Rear bulkhead";
            cap.transform.position=new Vector3(0,2.5f,-8.8f);
            cap.transform.localScale=new Vector3(9,6,.2f);
            cap.GetComponent<Renderer>().sharedMaterial=AssetDatabase.LoadAssetAtPath<Material>("Assets/Gunmetal.mat");
        }
        var player=GameObject.Find("Walk");
        player.transform.position=new Vector3(.55f,.05f,-4.8f);
        RenderSettings.ambientLight=new Color(.11f,.15f,.20f);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene);
        ExportDemo.Build();
    }
}
