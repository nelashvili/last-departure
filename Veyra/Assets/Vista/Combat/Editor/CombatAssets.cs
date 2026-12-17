using UnityEngine;
using UnityEditor;

// Creates the two URP/Lit template materials in Combat/Resources so the Lit variants
// (with and without _EMISSION) and the FX shader are guaranteed to ship in player builds.
public static class CombatAssets {
    const string Dir="Assets/Vista/Combat/Resources/";
    [MenuItem("Veyra/Combat/Create template materials")]
    public static void Make(){
        var sh=Shader.Find("Universal Render Pipeline/Lit");
        foreach(var emissive in new[]{false,true}){
            string path=Dir+(emissive?"CombatLitGlow.mat":"CombatLit.mat");
            if(AssetDatabase.LoadAssetAtPath<Material>(path))continue;
            var m=new Material(sh);
            m.SetColor("_BaseColor",Color.gray);m.SetFloat("_Metallic",.5f);m.SetFloat("_Smoothness",.5f);
            if(emissive){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",Color.white);m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;}
            AssetDatabase.CreateAsset(m,path);
        }
        AssetDatabase.SaveAssets();
    }
}
