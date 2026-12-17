using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;
using System.IO;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using R=UnityEngine.Random;
using Object=UnityEngine.Object;

public static class Observatory {
    const string Dir="Assets/Vista/";
    const string D="Carbon",I="Gunmetal",S="Titanium",W="Ceramic",O="Rescue",F="Frost",A="Heat",C="Signal";
    static Transform root;
    static readonly Dictionary<string,List<CombineInstance>> parts=new Dictionary<string,List<CombineInstance>>();
    static Mesh block;
    static int index;
    static Material Mat(string id)=>AssetDatabase.LoadAssetAtPath<Material>("Assets/Surface/"+id+".mat");
    static T Save<T>(T obj,string path) where T:Object {
        T old=AssetDatabase.LoadAssetAtPath<T>(path);
        if(old){EditorUtility.CopySerialized(obj,old);EditorUtility.SetDirty(old);return old;}
        AssetDatabase.CreateAsset(obj,path);return obj;
    }
    static GameObject Node(string name) {
        var g=new GameObject(name); g.transform.SetParent(root,false);return g;
    }
    static void B(string id,V pos,V size,Q? rot=null) {
        if(!parts.ContainsKey(id)) parts[id]=new List<CombineInstance>();
        parts[id].Add(new CombineInstance{mesh=block,transform=Matrix4x4.TRS(pos,rot??Q.identity,size)});
    }
    static void Beam(string m,V a,V b,float w,float h) {
        B(m,(a+b)/2,new V(w,h,(a-b).magnitude),Q.LookRotation(b-a,Mathf.Abs((a-b).normalized.y)>.98f?V.forward:V.up));
    }
    static void Hit(string name,V pos,V size) {
        var g=Node(name);g.transform.localPosition=pos;g.AddComponent<BoxCollider>().size=size;
    }
    static GameObject Batch(string name) {
        var g=Node(name);
        foreach(var pair in parts) {
            var mesh=new Mesh{indexFormat=IndexFormat.UInt32,name=pair.Key};
            mesh.CombineMeshes(pair.Value.ToArray());
            var v=mesh.vertices; var n=mesh.normals; var uv=new Vector2[v.Length];
            for(int i=0;i<v.Length;i++) {
                var p=v[i];var a=n[i];
                uv[i]=(Mathf.Abs(a.y)>.68f?new Vector2(p.x,p.z):Mathf.Abs(a.x)>.68f?new Vector2(p.z,p.y):new Vector2(p.x,p.y))/2.8f;
            }
            mesh.uv=uv; mesh.RecalculateTangents();
            var child=Node(pair.Key);child.transform.SetParent(g.transform,false);
            child.AddComponent<MeshFilter>().sharedMesh=Save(mesh,Dir+"Geometry"+(index++)+".asset");
            var renderer=child.AddComponent<MeshRenderer>();renderer.sharedMaterial=Mat(pair.Key);
            if(pair.Key==F || pair.Key==C || pair.Key==A) renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
        parts.Clear();return g;
    }
    static void Lamp(V p,Color c,float power,float range) {
        var l=Node("Fixture").AddComponent<Light>();l.transform.localPosition=p;
        l.type=LightType.Point;l.color=c;l.intensity=power;l.range=range;
    }
    static void Ring(V center,float radius,int count) {
        for(int j=0;j<count;j++) {
            Q q=Q.Euler(0,0,j*360f/count);
            V radial=q*V.up;
            float span=radius*6.284f/count;
            B(I,center+radial*radius,new V(span*1.06f,4.2f,6),q);
            B(j%6==0?O:S,center+radial*radius-V.forward*3.22f,new V(span*.96f,3.68f,.66f),q);
            B(D,center+radial*(radius-1.42f)-V.forward*3.65f,new V(span*.91f,.78f,.4f),q);
            B(j%6==0?A:F,center+radial*(radius-1.41f)-V.forward*3.91f,new V(span*.71f,.16f,.25f),q);
            for(int k=0;k<5;k++) {
                var p=center+q*new V((k-2)*span*.175f,radius+.64f,-3.7f);
                float deep=R.Range(.2f,1.75f);
                B(k%2==0?D:I,p,new V(span*.147f,R.Range(1f,2.1f),deep),q);
                if(k==1 || k==3) B(j%3==0?A:C,p-V.forward*(deep*.5f+.02f),new V(.12f,.63f,.1f),q);
            }
            if(j%6==0) {
                B(D,center+radial*(radius+2.9f),new V(3,7,9),q);
                B(O,center+radial*(radius+3.6f)-V.forward*4.55f,new V(2.5f,4,.32f),q);
                for(int k=0;k<3;k++) B(A,center+radial*(radius+3+k*.5f)-V.forward*4.8f,new V(1.3f,.12f,.12f),q);
            }
        }
        Batch("Transit ring");
    }
    static void Tower(float x,float z,float top,float width) {
        B(D,new V(x,top-60,z),new V(width,120,width));
        for(int j=0;j<16;j++) {
            float y=top-3-j*6,front=z-width/2;
            B(j%4==0?S:I,new V(x,y,front),new V(width*.96f,5.83f,.78f));
            for(int i=0;i<7;i++) {
                float u=x+width*(i-3)/7;
                float d=R.Range(.8f,2.9f);
                B(i%3==0?D:I,new V(u,y,front-d*.5f),new V(width*.125f,R.Range(3.7f,5.9f),d));
                for(int k=0;k<3;k++) if(R.value>.46f)
                    B(R.value>.3f?F:A,new V(u,y+1.1f-k*.55f,front-d-.06f),new V(.7f,.11f,.12f));
            }
            if(j%3==0) B(O,new V(x,y+2.8f,front-1.4f),new V(width+.5f,.28f,3));
        }
        for(int j=0;j<8;j++) {
            var p=new V(x+R.Range(-.4f,.4f)*width,top,z+R.Range(-.4f,.4f)*width);
            float h=R.Range(1,12);
            B(S,p+V.up*h*.5f,new V(.19f,h,.19f));
            B(A,p+V.up*h,new V(.28f,.28f,.28f));
        }
    }
    static void Ship(V pos,float speed,float size,int number) {
        B(I,V.zero,new V(5,1.2f,1.65f));B(W,new V(1.96f,.26f,0),new V(1.7f,1,1.48f),Q.Euler(0,0,-12));
        B(D,new V(2.38f,.46f,0),new V(.75f,.4f,1.55f));
        for(int s=-1;s<=1;s+=2) {
            B(S,new V(-1,0,s*1.12f),new V(3.9f,.73f,.77f));
            B(C,new V(-3,0,s*1.12f),new V(.22f,.48f,.54f));
            B(F,new V(2.63f,.1f,s*.69f),new V(.34f,.13f,.18f));
            for(int i=0;i<4;i++) B(i==2?O:D,new V(-2.1f+.77f*i,.52f,s*.46f),new V(.68f,.66f,.76f));
            B(A,new V(-.18f,.12f,s*1.54f),new V(.18f,.15f,.06f));
        }
        var g=Batch("Freighter "+number);
        g.transform.localPosition=new V(0,pos.y,pos.z);g.transform.localScale=V.one*size;
        if(speed<0)g.transform.localRotation=Q.Euler(0,180,0);
        var t=g.AddComponent<Traffic>(); t.speed=speed;t.range=pos.z*1.35f;t.offset=pos.x;
    }
    static void Outside() {
        Ring(new V(9,6,76),23,60);
        Ring(new V(12,7,116),23,48);
        for(int s=-1;s<=1;s+=2) {
            for(int j=0;j<7;j++) Tower(s*(23+10*j),31+19*j,R.Range(14,57),10+2*j);
            for(int j=0;j<7;j++) Tower(s*(12+j*7),55+j%3*13,R.Range(-24,-11),9);
            for(int j=0;j<13;j++) {
                float h=R.Range(-16,-6);
                B(I,new V(s*(13+j*3),h-15,22+j*2),new V(2.6f,30,4));
                B(F,new V(s*(13+j*3),h,22+j*2),new V(1,.14f,.12f));
            }
            Batch("Foundry stacks");
        }
        for(int j=-12;j<12;j++) {
            V p=new V(j*3,-6.4f,33);
            B(S,p,new V(3,.38f,3.4f));
            B(D,p+V.down*2,new V(3,.31f,3.2f));
            for(int s=-1;s<=1;s+=2) {
                Beam(I,p+new V(-1.5f,0,s*1.5f),p+new V(1.5f,-2,s*1.5f),.22f,.22f);
                Beam(I,p+new V(1.5f,0,s*1.5f),p+new V(-1.5f,-2,s*1.5f),.2f,.2f);
            }
            B(j%4==0?A:F,p+new V(0,.05f,-1.74f),new V(1.38f,.11f,.08f));
        }
        Batch("Service bridge");
        Ship(new V(-12,3.6f,25),2.1f,1,0);
        Ship(new V(16,-2.8f,38),-3.8f,.83f,1);
        for(int i=2;i<11;i++) Ship(new V(R.Range(-47,47),R.Range(-9,14),R.Range(48,90)),i%2==0?4:-5,R.Range(.32f,.72f),i);
    }
    static void Room() {
        Hit("Window barrier",new V(0,2,0),new V(29,6,.25f));
        Hit("Floor",new V(0,-.2f,-7),new V(29,.4f,15));
        Hit("Back",new V(0,2,-14),new V(29,6,.5f));
        for(int s=-1;s<=1;s+=2) Hit("Hull",new V(14*s,2,-7),new V(.5f,6,15));
        for(int i=-7;i<7;i++) for(int j=0;j<7;j++) {
            var p=new V(2*i+1,-.08f,-1-2*j);
            B("Deckplate",p,new V(1.985f,.16f,1.98f));
            B(I,p+V.up*5.55f,new V(1.96f,.28f,1.95f));
            if(j%3==1) {
                B(D,p+V.up*5.32f,new V(1.95f,.22f,.48f));
                B(i%3==0?F:A,p+V.up*5.2f,new V(1.64f,.045f,.078f));
            }
        }
        for(int i=-2;i<=2;i++){
            float x=i*6;
            if(i!=0) {
                B(D,new V(x,2.5f,0),new V(.49f,6,.65f));
                B(S,new V(x,2.5f,-.34f),new V(.28f,6,.09f));
                for(int s=-1;s<=1;s+=2) Beam(S,new V(x,3.2f,0),new V(x+1.65f*s,5.3f,0),.29f,.56f);
                B(A,new V(x,1.9f,-.41f),new V(.042f,1.04f,.05f));
            }
        }
        B(D,new V(0,.23f,0),new V(28,.46f,.6f));
        B(S,new V(0,.49f,0),new V(28,.073f,.68f));
        B(A,new V(0,.35f,-.31f),new V(28,.025f,.046f));
        B(I,new V(0,5,0),new V(28,.73f,1));
        for(int s=-1;s<=1;s+=2) {
            B(D,new V(14*s,2.7f,-7),new V(.65f,6,14));
            for(int i=0;i<7;i++) {
                var p=new V(13.63f*s,2.52f,-1-i*2);
                B(i%3==0?O:S,p,new V(.2f,4.8f,1.86f));
                B(D,p+new V(-s*.18f,.42f,0),new V(.28f,1.94f,1.56f));
                for(int k=-3;k<=3;k++)B(I,p+new V(-s*.36f,.42f+k*.236f,0),new V(.095f,.084f,1.47f));
                B(s<0?A:C,p+new V(-s*.19f,-1.22f,0),new V(.08f,.04f,1.4f));
            }
        }
        B(D,new V(0,2.7f,-14),new V(28,6,.4f));
        for(int i=-6;i<=6;i++) {
            V p=new V(i*2,2.65f,-13.65f);
            B(I,p,new V(1.94f,5,.33f));
            for(int k=0;k<5;k++) B(k%2==0?S:D,p+new V(-.72f+k*.36f,.16f,.22f),new V(.31f,3.67f,.25f));
            B(i%3==0?F:A,p+new V(0,1.98f,.24f),new V(1.6f,.08f,.15f));
        }
        // Counter, storage, bottle silhouettes and lighting rails
        B(D,new V(-9,.59f,-8),new V(7,1.18f,1.42f));
        B(S,new V(-9,1.17f,-8),new V(7.3f,.13f,1.65f));
        Hit("Counter",new V(-9,.6f,-8),new V(7.3f,1.2f,1.65f));
        for(int k=0;k<3;k++) {
            B(A,new V(-9,.84f-k*.19f,-7.28f),new V(6.96f,.05f,.04f));
            B(D,new V(-9,1.1f+k*.84f,-12.99f),new V(7,.12f,.75f));
            B(A,new V(-9,1.03f+k*.84f,-12.68f),new V(7,.033f,.08f));
            for(int i=0;i<24;i++) {
                var p=new V(-12.1f+i*.26f,1.18f+k*.84f,-12.89f);
                var h=R.Range(.2f,.54f);
                B(i%5==0?C:i%3==0?O:I,p+V.up*h*.5f,new V(.138f,h,.16f));
                B(S,p+V.up*h,new V(.07f,.15f,.07f));
            }
        }
        for(int i=0;i<5;i++) {
            V p=new V(-11.7f+i*1.36f,.4f,-6.46f);
            B(I,p,new V(.14f,.8f,.14f));B(O,p+V.up*.4f,new V(.58f,.15f,.5f));
            B(D,p-V.up*.34f,new V(.55f,.07f,.45f));Hit("Seat",p,new V(.46f,.87f,.49f));
        }
        for(int i=0;i<4;i++) {
            var p=new V(6.6f+i*1.82f,.54f,-10);
            B(I,p,new V(1.76f,1.08f,1.38f));
            B(S,p+V.up*.54f,new V(1.74f,.08f,1.5f));B(C,p+new V(0,.48f,.705f),new V(1.28f,.035f,.03f));
            Hit("Customs",p,new V(1.8f,1.14f,1.4f));
        }
        for(int i=0;i<10;i++) {
            var p=new V(-1.24f,.01f,-2-i*1.2f);
            B("Safety",p,new V(.055f,.01f,1.13f));B("Safety",p+V.right*2.48f,new V(.055f,.01f,1.13f));
        }
        Batch("Departure lounge");
        for(int i=-2;i<=2;i++) {
            Lamp(new V(i*5,3,-3),new Color(.37f,.72f,1),6,8);
            Lamp(new V(i*5,3,-10),i<0?new Color(1,.41f,.12f):new Color(.47f,.71f,1),9,8);
        }
        Lamp(new V(-9,2.7f,-11.58f),new Color(1,.54f,.21f),4,5);
        var probe=Node("Cabin reflection").AddComponent<ReflectionProbe>();
        probe.transform.position=new V(0,2,-4);probe.size=new V(29,7,17);probe.boxProjection=true;
        probe.mode=ReflectionProbeMode.Realtime;probe.refreshMode=ReflectionProbeRefreshMode.OnAwake;
        probe.timeSlicingMode=ReflectionProbeTimeSlicingMode.NoTimeSlicing;probe.resolution=256;
    }
    public static void Make() {
        index=0;R.InitState(657);
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        block=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        root=new GameObject("Overlook").transform;
        RenderSettings.skybox=Save(new Material(Shader.Find("Veyra/Twilight")),Dir+"Twilight.mat");
        RenderSettings.ambientMode=AmbientMode.Flat;
        RenderSettings.ambientLight=new Color(.21f,.29f,.39f);
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Exponential;
        RenderSettings.fogDensity=.0057f;RenderSettings.fogColor=new Color(.10f,.175f,.25f);
        var sun=Node("Skylight").AddComponent<Light>();sun.type=LightType.Directional;
        sun.transform.rotation=Q.Euler(32,147,0);sun.color=new Color(.92f,.82f,.68f);
        sun.intensity=2;sun.shadows=LightShadows.Soft;
        var vol=Node("Grade").AddComponent<Volume>();vol.isGlobal=true;vol.sharedProfile=AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Grade.asset");
        Room();Outside();
        var walk=new GameObject("Walk");walk.transform.position=new V(0,.045f,-4.4f);
        var body=walk.AddComponent<CharacterController>();body.height=1.8f;body.radius=.31f;body.center=V.up*.91f;
        walk.AddComponent<Walk>();
        var cam=new GameObject("Lens").AddComponent<Camera>();cam.tag="MainCamera";
        cam.transform.SetParent(walk.transform,false);cam.transform.localPosition=V.up*1.61f;
        cam.fieldOfView=57; cam.nearClipPlane=.04f;cam.farClipPlane=450;
        cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;
        cam.GetUniversalAdditionalCameraData().antialiasing=AntialiasingMode.FastApproximateAntialiasing;
        cam.gameObject.AddComponent<AudioListener>();
        AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,Dir+"Overlook.unity");
    }
    public static void Build(){Make();IntroBuild();}
    public static void IntroBuild() {
        PlayerSettings.productName="Last Departure";
        PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth=1280;PlayerSettings.defaultScreenHeight=720;
        var list=new List<string>{Dir+"Overlook.unity",File.Exists("Assets/Integrated.unity")?"Assets/Integrated.unity":"Assets/Look.unity"};
        if(File.Exists(Dir+"Hangar/Hangar.unity"))list.Add(Dir+"Hangar/Hangar.unity");
        var scenes=list.ToArray();
        var report=BuildPipeline.BuildPlayer(scenes,System.Environment.GetEnvironmentVariable("DEPARTURE_OUTPUT")??"../Last Departure.app",BuildTarget.StandaloneOSX,BuildOptions.None);
        if(report.summary.result!=UnityEditor.Build.Reporting.BuildResult.Succeeded)throw new System.Exception(report.summary.result.ToString());
    }
}
