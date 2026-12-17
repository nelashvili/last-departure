using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;
using System.IO;
using Object=UnityEngine.Object;

public static class Look {
    const string Dir="Assets/Surface/";
    static Dictionary<string,Material> skins=new Dictionary<string,Material>();
    static T Keep<T>(T item,string path) where T:Object {
        var old=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!old) { AssetDatabase.CreateAsset(item,path); return item; }
        EditorUtility.CopySerialized(item,old);
        EditorUtility.SetDirty(old);
        return old;
    }
    static void Configure() {
        var r=AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/DeckRenderer.asset");
        r.postProcessData=AssetDatabase.LoadAssetAtPath<PostProcessData>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
        if(!r.postProcessData) throw new System.Exception("Missing post process data");
        if(r.rendererFeatures.Count==0) {
            var ao=ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
            ao.name="ScreenSpaceAmbientOcclusion";
            var so=new SerializedObject(ao);
            so.FindProperty("m_Settings.Downsample").boolValue=true;
            so.FindProperty("m_Settings.Intensity").floatValue=2.1f;
            so.FindProperty("m_Settings.Radius").floatValue=.24f;
            so.FindProperty("m_Settings.DirectLightingStrength").floatValue=.65f;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.AddObjectToAsset(ao,r);
            r.rendererFeatures.Add(ao);
            ao.Create();
        }
        EditorUtility.SetDirty(r);
        foreach(var f in Directory.GetFiles(Dir,"*nor_gl*.jpg")) {
            var ti=(TextureImporter)AssetImporter.GetAtPath(f);
            if(ti.textureType!=TextureImporterType.NormalMap) {
                ti.textureType=TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
        }
    }
    static Color32[] Read(string file) {
        var tex=new Texture2D(2,2,TextureFormat.RGBA32,false,true);
        tex.LoadImage(File.ReadAllBytes(file));
        var p=tex.GetPixels32();
        Object.DestroyImmediate(tex);
        return p;
    }
    static Material Skin(Material original) {
        string id=original.name;
        if(skins.TryGetValue(id,out var cached)) return cached;
        var m=new Material(original);
        if(id=="Heat" || id=="Frost" || id=="Signal") {
            m.SetColor("_EmissionColor",id=="Frost"?new Color(3,5,7):id=="Heat"?new Color(1.4f,.26f,.035f):new Color(.05f,2,3));
            m.SetColor("_BaseColor",Color.black);
            m.EnableKeyword("_EMISSION");
        } else {
            bool deck=id=="Deckplate";
            string src=Dir+(deck?"metal_plate_02":id=="Gunmetal"?"metal_plate":"blue_metal_plate");
            var normal=AssetDatabase.LoadAssetAtPath<Texture2D>(src+"_nor_gl_1k.jpg");
            var colors=Read(src+"_diff_1k.jpg");
            var mask=Read(src+"_rough_1k.jpg");
            float avg=0;
            foreach(var p in colors) avg+=p.g;
            avg/=colors.Length;
            for(int i=0;i<colors.Length;i++) {
                byte g=(byte)Mathf.Clamp(184+(colors[i].g-avg)*(deck?2.1f:1.35f),68,255);
                colors[i]=new Color32(g,g,g,255);
                byte smooth=(byte)Mathf.Clamp((deck?237:201)-mask[i].r*.48f,88,232);
                mask[i]=new Color32((byte)(deck?155:id=="Ceramic"?47:115),0,0,smooth);
            }
            var albedo=new Texture2D(1024,1024,TextureFormat.RGBA32,true,false);
            var metallic=new Texture2D(1024,1024,TextureFormat.RGBA32,true,true);
            albedo.SetPixels32(colors); metallic.SetPixels32(mask);
            albedo.Apply(); metallic.Apply();
            albedo.Compress(true); metallic.Compress(true);
            m.SetTexture("_BaseMap",Keep(albedo,Dir+id+"Color.asset"));
            m.SetTexture("_MetallicGlossMap",Keep(metallic,Dir+id+"Mask.asset"));
            m.SetTexture("_BumpMap",normal);
            m.SetFloat("_BumpScale",id=="Gunmetal"?.28f:.72f);
            m.SetFloat("_Smoothness",deck?1:.86f);
            m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_METALLICSPECGLOSSMAP");
            if(id=="Rescue") m.SetColor("_BaseColor",new Color(.95f,.42f,.15f));
        }
        skins[id]=Keep(m,Dir+id+".mat");
        return skins[id];
    }
    static void Surface(MeshFilter filter,int index) {
        var renderer=filter.GetComponent<MeshRenderer>();
        if(!renderer || !renderer.sharedMaterial) return;
        string id=renderer.sharedMaterial.name;
        renderer.sharedMaterial=Skin(renderer.sharedMaterial);
        var mesh=Object.Instantiate(filter.sharedMesh);
        var vertices=mesh.vertices; var normals=mesh.normals;
        var uv=new Vector2[vertices.Length];
        for(int i=0;i<vertices.Length;i++) {
            Vector3 p=filter.transform.TransformPoint(vertices[i]), n=filter.transform.TransformDirection(normals[i]);
            float x=Mathf.Abs(n.x),y=Mathf.Abs(n.y),z=Mathf.Abs(n.z);
            uv[i]=(y>x && y>z?new Vector2(p.x,p.z):x>z?new Vector2(p.z,p.y):new Vector2(p.x,p.y))/(id=="Gunmetal"?1.65f:3.5f);
        }
        mesh.uv=uv;
        mesh.RecalculateTangents();
        filter.sharedMesh=Keep(mesh,Dir+"Mesh"+index+".asset");
    }
    static void LightPass() {
        foreach(var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) {
            var p=l.transform.position;
            if(Mathf.Abs(p.x)<.1f) {
                l.type=LightType.Spot;
                l.spotAngle=115; l.innerSpotAngle=43;
                l.transform.rotation=Quaternion.Euler(81,0,0);
                l.range=9;
                l.intensity=p.z==0 || p.z==8 ? 26:7;
                l.color=new Color(.58f,.8f,1);
                if(p.z==0 || p.z==8 || p.z==12) {
                    l.shadows=LightShadows.Soft;
                    l.shadowBias=.045f; l.shadowNormalBias=.15f;
                }
            } else {
                l.intensity=p.x<0?.45f:1.25f;
                l.range=3.6f;
                l.color=new Color(1,.42f,.12f);
            }
        }
        var key=new GameObject("Lock wash").AddComponent<Light>();
        key.transform.position=new Vector3(0,3.45f,13.9f);
        key.color=new Color(1,.57f,.26f); key.range=5; key.intensity=5;
        foreach(float z in new[]{-1f,10f}) {
            var probe=new GameObject("Deck reflections").AddComponent<ReflectionProbe>();
            probe.transform.position=new Vector3(0,1.65f,z);
            probe.resolution=256; probe.mode=ReflectionProbeMode.Realtime;
            probe.refreshMode=ReflectionProbeRefreshMode.OnAwake;
            probe.timeSlicingMode=ReflectionProbeTimeSlicingMode.NoTimeSlicing;
            probe.boxProjection=true;
            probe.size=new Vector3(8.6f,6.8f,16);
            probe.blendDistance=2;
            probe.intensity=.84f;
            probe.clearFlags=ReflectionProbeClearFlags.SolidColor;
            probe.backgroundColor=new Color(.02f,.03f,.05f);
        }
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.16f,.215f,.28f);
        RenderSettings.fog=true;
        RenderSettings.fogColor=new Color(.075f,.155f,.21f);
        RenderSettings.fogDensity=.022f;
        var cam=Camera.main;
        cam.GetUniversalAdditionalCameraData().antialiasing=AntialiasingMode.FastApproximateAntialiasing;
        var profile=Object.FindFirstObjectByType<Volume>().sharedProfile;
        if(profile.TryGet<Bloom>(out var bloom)) {
            bloom.intensity.Override(.35f); bloom.threshold.Override(.83f);
            EditorUtility.SetDirty(bloom);
        }
    }
    public static void Build() {
        Configure();
        var scene=EditorSceneManager.OpenScene("Assets/Corridor.unity");
        var root=GameObject.Find("Veyra | Airlock 07");
        int i=0;
        foreach(var filter in root.GetComponentsInChildren<MeshFilter>()) Surface(filter,i++);
        LightPass();
        EditorSceneManager.SaveScene(scene,"Assets/Look.unity");
        AssetDatabase.SaveAssets();
        ExportDemo.Build();
    }
}
