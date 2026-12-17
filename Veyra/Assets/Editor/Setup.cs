using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.IO;

public static class Setup {
    [InitializeOnLoadMethod]
    static void OpenFirstTime() {
        if (!Application.isBatchMode && !File.Exists("Assets/Corridor.unity"))
            EditorApplication.delayCall += Create;
    }
    [MenuItem("Veyra/Create walkthrough")]
    public static void Create() {
        if (File.Exists("Assets/Corridor.unity")) {
            EditorSceneManager.OpenScene("Assets/Corridor.unity");
            return;
        }
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
        renderer.renderingMode = RenderingMode.ForwardPlus;
        AssetDatabase.CreateAsset(renderer,"Assets/DeckRenderer.asset");
        var pipe = UniversalRenderPipelineAsset.Create(renderer);
        pipe.supportsHDR = true;
        pipe.msaaSampleCount = 4;
        pipe.maxAdditionalLightsCount = 8;
        AssetDatabase.CreateAsset(pipe,"Assets/DeckPipeline.asset");
        GraphicsSettings.defaultRenderPipeline = pipe;
        QualitySettings.renderPipeline = pipe;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Deck.fbx");
        var deck = Object.Instantiate(model);
        deck.name = "Veyra | Airlock 07";
        var mats = new System.Collections.Generic.Dictionary<string,Material>();
        foreach(var r in deck.GetComponentsInChildren<MeshRenderer>()) {
            var src = r.sharedMaterial;
            string id = src.name.Split(' ')[0];
            if (!mats.TryGetValue(id,out var m)) {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor",src.color);
                m.SetFloat("_Metallic",id=="Ceramic" ? .24f : .54f);
                m.SetFloat("_Smoothness",id=="Deckplate" ? .74f : .54f);
                if (id=="Heat" || id=="Signal" || id=="Frost") {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", (id=="Heat" ? new Color(1,.19f,.02f) :
                        id=="Signal" ? Color.cyan : new Color(.62f,.89f,1))*5);
                }
                AssetDatabase.CreateAsset(m,"Assets/"+id+".mat");
                mats[id]=m;
            }
            r.sharedMaterial=m;
            r.gameObject.AddComponent<MeshCollider>();
        }
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.19f,.23f,.3f);
        RenderSettings.fog=true;
        RenderSettings.fogColor=new Color(.11f,.18f,.24f);
        RenderSettings.fogDensity=.017f;
        for(int z=-9;z<=15;z+=4) {
            Lamp(0,3.85f,z+1,new Color(.62f,.84f,1),5,6);
            foreach(int s in new[]{-1,1}) Lamp(s*2.9f,.78f,z-.6f,new Color(1,.25f,.04f),2,2.8f);
        }
        var volume = new GameObject("Grade").AddComponent<Volume>();
        volume.isGlobal=true;
        var profile=ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile,"Assets/Grade.asset");
        var bloom=profile.Add<Bloom>(); bloom.intensity.Override(.25f); bloom.threshold.Override(.85f);
        var tone=profile.Add<Tonemapping>(); tone.mode.Override(TonemappingMode.ACES);
        AssetDatabase.AddObjectToAsset(bloom,profile);
        AssetDatabase.AddObjectToAsset(tone,profile);
        volume.sharedProfile=profile;
        var player=new GameObject("Walk");
        player.transform.position=new Vector3(.75f,.08f,-4.8f);
        var body=player.AddComponent<CharacterController>();
        body.height=1.8f; body.radius=.31f; body.center=Vector3.up*.91f;
        player.AddComponent<Walk>();
        var cam=new GameObject("Lens").AddComponent<Camera>();
        cam.tag="MainCamera";
        cam.transform.SetParent(player.transform,false);
        cam.transform.localPosition=Vector3.up*1.61f;
        cam.nearClipPlane=.045f;
        cam.fieldOfView=53;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene,"Assets/Corridor.unity");
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene("Assets/Corridor.unity",true)};
    }
    static void Lamp(float x,float y,float z,Color col,float power,float range) {
        var l=new GameObject("Practical").AddComponent<Light>();
        l.type=LightType.Point; l.transform.position=new Vector3(x,y,z);
        l.color=col; l.intensity=power; l.range=range;
    }
}
