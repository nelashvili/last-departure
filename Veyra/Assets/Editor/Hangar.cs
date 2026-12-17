using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;
using V=UnityEngine.Vector3;
using Q=UnityEngine.Quaternion;
using R=UnityEngine.Random;
using Object=UnityEngine.Object;

// Builds Assets/Vista/Hangar.unity: Hangar Three, the playable finale of The Last Departure.
// Layout (metres, +Z forward, floor y=0): entry tunnel at z -36..-28, hall x -20..20, z -28..30, 15 m high.
// The Morrow sits nose-out at the far end (ramp foot near z 10). A civilian shuttle waits on pad two (x 8, z -4);
// the story lifts it and stops it in midair. A catwalk runs along the left wall at y 6 for the stranger.
// The right wall is open to space between z -12 and 22 behind a pressure field.
// Everything is boxes batched per material, like Observatory.cs, but dressed with the Airlock07 PBR set.
public static class Hangar {
    const string Dir="Assets/Vista/Hangar/";
    // Airlock07 materials (Assets/Environment/Materials) and lounge materials (Assets/Surface)
    const string Floor="E:M_Floor",Grate="E:M_Grate",Hazard="E:M_Hazard",Steel="E:M_Steel",Blue="E:M_BlueGrey",
        Graphite="E:M_Graphite",Ochre="E:M_Ochre",OffWhite="E:M_OffWhite",Rubber="E:M_Rubber",Teal="E:M_Teal",
        EmitCool="E:M_EmitCool",EmitWarm="E:M_EmitWarm",EmitDim="E:M_EmitWarmDim",Screen="E:M_Screen",Glass="E:M_Glass",
        Carbon="S:Carbon",Gunmetal="S:Gunmetal",Titanium="S:Titanium",Ceramic="S:Ceramic",Rescue="S:Rescue",Signal="S:Signal",Heat="S:Heat",Frost="S:Frost";
    static Transform root;
    static readonly Dictionary<string,List<CombineInstance>> parts=new Dictionary<string,List<CombineInstance>>();
    static Mesh block;static int index;

    static Material Mat(string id){
        var path=id.StartsWith("E:")?"Assets/Environment/Materials/"+id.Substring(2)+".mat":"Assets/Surface/"+id.Substring(2)+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m)Debug.LogWarning("[Hangar] missing material "+path);
        return m;
    }
    static T Save<T>(T obj,string path) where T:Object{
        T old=AssetDatabase.LoadAssetAtPath<T>(path);
        if(old){EditorUtility.CopySerialized(obj,old);EditorUtility.SetDirty(old);return old;}
        AssetDatabase.CreateAsset(obj,path);return obj;
    }
    static GameObject Node(string name,Transform parent=null){var g=new GameObject(name);g.transform.SetParent(parent?parent:root,false);return g;}
    static void B(string id,V pos,V size,Q? rot=null){
        if(!parts.ContainsKey(id))parts[id]=new List<CombineInstance>();
        parts[id].Add(new CombineInstance{mesh=block,transform=Matrix4x4.TRS(pos,rot??Q.identity,size)});
    }
    static void Beam(string m,V a,V b,float w,float h){
        B(m,(a+b)/2,new V(w,h,(a-b).magnitude),Q.LookRotation(b-a,Mathf.Abs((a-b).normalized.y)>.98f?V.forward:V.up));
    }
    static void Hit(string name,V pos,V size,Transform parent=null){var g=Node(name,parent);g.transform.localPosition=pos;g.AddComponent<BoxCollider>().size=size;}
    static GameObject Batch(string name,Transform parent=null){
        var g=Node(name,parent);
        foreach(var pair in parts){
            var mesh=new Mesh{indexFormat=IndexFormat.UInt32,name=pair.Key.Substring(2)};
            mesh.CombineMeshes(pair.Value.ToArray());
            var v=mesh.vertices;var n=mesh.normals;var uv=new Vector2[v.Length];
            for(int i=0;i<v.Length;i++){var p=v[i];var a=n[i];
                uv[i]=(Mathf.Abs(a.y)>.68f?new Vector2(p.x,p.z):Mathf.Abs(a.x)>.68f?new Vector2(p.z,p.y):new Vector2(p.x,p.y))/2.4f;}
            mesh.uv=uv;mesh.RecalculateTangents();mesh.RecalculateBounds();
            var child=Node(pair.Key.Substring(2),g.transform);
            child.AddComponent<MeshFilter>().sharedMesh=Save(mesh,Dir+"HGeometry"+(index++)+".asset");
            var r=child.AddComponent<MeshRenderer>();r.sharedMaterial=Mat(pair.Key);
            if(pair.Key.Contains("Emit")||pair.Key==Frost||pair.Key==Signal||pair.Key==Heat||pair.Key==Screen)r.shadowCastingMode=ShadowCastingMode.Off;
        }
        parts.Clear();return g;
    }
    static Light Lamp(V p,Color c,float power,float range,Transform parent=null){
        var l=Node("Lamp",parent).AddComponent<Light>();l.transform.localPosition=p;
        l.type=LightType.Point;l.color=c;l.intensity=power;l.range=range;return l;
    }
    static Light Flood(V p,V target,Color c,float power,float range,float angle,bool shadows){
        var l=Node("Floodlight").AddComponent<Light>();l.transform.localPosition=p;l.transform.rotation=Q.LookRotation(target-p);
        l.type=LightType.Spot;l.color=c;l.intensity=power;l.range=range;l.spotAngle=angle;l.innerSpotAngle=angle*.55f;
        l.shadows=shadows?LightShadows.Soft:LightShadows.None;return l;
    }

    // ---------------- structure ----------------
    static void Tunnel(){
        // entry tunnel from the concourse, z -36..-28, 4.4 m wide
        for(int i=0;i<5;i++){
            float z=-35.5f+i*1.9f;
            B(Floor,new V(0,-.1f,z),new V(4.4f,.2f,1.88f));
            for(int s=-1;s<=1;s+=2){
                B(Blue,new V(s*2.35f,1.6f,z),new V(.3f,3.2f,1.8f));
                B(Graphite,new V(s*2.1f,1.6f,z-.92f),new V(.5f,3.3f,.16f));
                B(i%2==0?EmitCool:EmitDim,new V(s*2.18f,2.7f,z),new V(.05f,.06f,1.5f));
                B(Hazard,new V(s*1.9f,.01f,z),new V(.12f,.02f,1.7f));
            }
            B(Graphite,new V(0,3.3f,z),new V(4.8f,.25f,1.86f));
            B(Steel,new V(0,3.15f,z),new V(1.2f,.06f,1.6f));
        }
        B(Carbon,new V(0,1.6f,-36.6f),new V(4.8f,3.4f,.3f));
        Hit("Tunnel back",new V(0,1.6f,-36.6f),new V(4.8f,3.4f,.3f));
        for(int s=-1;s<=1;s+=2)Hit("Tunnel side",new V(s*2.35f,1.6f,-32),new V(.3f,3.4f,9));
        Hit("Tunnel floor",new V(0,-.1f,-32),new V(4.4f,.2f,9));
        // the pressure door frame where the tunnel meets the hall
        B(Ochre,new V(-2.6f,2,-27.9f),new V(.8f,4,.6f));B(Ochre,new V(2.6f,2,-27.9f),new V(.8f,4,.6f));
        B(Ochre,new V(0,4.2f,-27.9f),new V(6,.6f,.6f));
        for(int i=0;i<7;i++)B(i%2==0?Hazard:Graphite,new V(-2.25f+i*.75f,4.2f,-27.55f),new V(.7f,.3f,.05f));
        Batch("Entry tunnel");
    }
    static void Hall(){
        // floor: 2 m deck tiles with grate lanes and hazard borders around the pads
        for(int i=-10;i<10;i++)for(int j=-14;j<15;j++){
            var p=new V(2*i+1,-.1f,2*j+1);
            bool lane=(i==-1||i==0)&&j<6;
            B(lane?"E:M_FloorSmooth":Floor,p,new V(1.98f,.2f,1.98f));
        }
        Hit("Hall floor",new V(0,-.1f,1),new V(40,.2f,58));
        // walls: left (x -20) solid with catwalk, back (z -28) with the entry door, far (z 30) behind the Morrow
        for(int j=-14;j<15;j++){
            float z=2*j+1;
            B(Blue,new V(-20.2f,7.5f,z),new V(.4f,15,1.96f));
            B(j%4==0?Ochre:Graphite,new V(-19.85f,3,z),new V(.3f,6,1.6f));
            for(int k=0;k<4;k++)B(Steel,new V(-19.7f,1+k*1.4f,z),new V(.12f,.09f,1.5f));
            if(j%3==0)B(EmitWarm,new V(-19.65f,5.4f,z),new V(.05f,.08f,1.2f));
            // right wall only outside the open bay
            if(z<-12||z>22){
                B(Blue,new V(20.2f,7.5f,z),new V(.4f,15,1.96f));
                B(j%4==0?Ochre:Graphite,new V(19.85f,3,z),new V(.3f,6,1.6f));
                if(j%3==0)B(EmitCool,new V(19.65f,5.4f,z),new V(.05f,.08f,1.2f));
            }
        }
        Hit("Left wall",new V(-20.2f,7.5f,1),new V(.4f,15,58));
        Hit("Right wall back",new V(20.2f,7.5f,-20),new V(.4f,15,16));
        Hit("Right wall front",new V(20.2f,7.5f,26),new V(.4f,15,8));
        Hit("Pressure field",new V(20.2f,7.5f,5),new V(.4f,15,34));
        for(int i=-10;i<10;i++){
            if(Mathf.Abs(i)<2)continue;
            float x=2*i+1;
            B(Blue,new V(x,7.5f,-28.2f),new V(1.96f,15,.4f));
            B(i%4==0?Ochre:Graphite,new V(x,3,-27.85f),new V(1.6f,6,.3f));
            B(Blue,new V(x,7.5f,30.2f),new V(1.96f,15,.4f));
        }
        B(Blue,new V(0,9.6f,-28.2f),new V(4,10.8f,.4f));
        Hit("Back wall L",new V(-11,7.5f,-28.2f),new V(18,15,.4f));Hit("Back wall R",new V(11,7.5f,-28.2f),new V(18,15,.4f));
        Hit("Back wall top",new V(0,9.6f,-28.2f),new V(4,10.8f,.4f));Hit("Far wall",new V(0,7.5f,30.2f),new V(40,15,.4f));
        // bay mouth: heavy frame and the pressure field strips
        B(Ochre,new V(20.3f,7.5f,-12.4f),new V(1.4f,15,.9f));B(Ochre,new V(20.3f,7.5f,22.4f),new V(1.4f,15,.9f));
        B(Ochre,new V(20.3f,14.4f,5),new V(1.4f,1.2f,35.6f));
        B(Hazard,new V(20.1f,.02f,5),new V(.6f,.04f,34));
        for(int k=0;k<9;k++)B(Frost,new V(20.25f,.5f+k*1.6f,5),new V(.04f,.035f,34));
        // ceiling: trusses every 4 m, roof plates
        for(int j=-7;j<8;j++){
            float z=j*4;
            B(Graphite,new V(0,15.2f,z),new V(40,.4f,.45f));
            Beam(Steel,new V(-20,13.6f,z),new V(0,14.9f,z),.25f,.3f);Beam(Steel,new V(20,13.6f,z),new V(0,14.9f,z),.25f,.3f);
            for(int i=-4;i<=4;i++)Beam(Steel,new V(i*4.4f,13.9f,z),new V(i*4.4f+2.2f,15,z),.12f,.12f);
            B(Carbon,new V(0,15.6f,z+2),new V(40,.3f,3.96f));
        }
        Batch("Hangar hall");
    }
    static void Catwalk(){
        // left catwalk at y 6, x -19.8..-17.4, with railing and two stairs down to the deck
        for(int j=-13;j<14;j++){
            float z=2*j+1;
            B(Grate,new V(-18.6f,6,z),new V(2.4f,.12f,1.98f));
            B(Steel,new V(-17.4f,6.55f,z),new V(.06f,1.1f,.06f));
            B(Steel,new V(-17.4f,7.1f,z),new V(.07f,.07f,2));
            B(Steel,new V(-17.4f,6.6f,z),new V(.05f,.05f,2));
            if(j%2==0)Beam(Graphite,new V(-17.6f,5.9f,z),new V(-19.9f,4.4f,z),.18f,.18f);
            if(j%3==0)B(EmitDim,new V(-17.5f,5.85f,z),new V(.04f,.04f,1.6f));
        }
        Hit("Catwalk",new V(-18.6f,6,1),new V(2.4f,.12f,54));
        Hit("Catwalk rail",new V(-17.35f,6.6f,1),new V(.1f,1.2f,54));
        foreach(float z0 in new[]{-24f,16f}){
            for(int k=0;k<20;k++){
                var p=new V(-16.6f,.15f+k*.3f,z0+k*.28f);
                B(Grate,p,new V(1.2f,.06f,.32f));
            }
            Beam(Steel,new V(-16f,1.1f,z0),new V(-16f,7.1f,z0+5.6f),.06f,.06f);
            Beam(Steel,new V(-17.2f,1.1f,z0),new V(-17.2f,7.1f,z0+5.6f),.06f,.06f);
            // stair ramp collider (walkable slope)
            var g=Node("Stair");g.transform.localPosition=new V(-16.6f,3.05f,z0+2.8f);
            g.transform.localRotation=Q.Euler(-Mathf.Atan2(6,5.6f)*Mathf.Rad2Deg,0,0);
            g.AddComponent<BoxCollider>().size=new V(1.2f,.12f,8.2f);
        }
        Batch("Catwalk");
    }
    static void Pad(V c,float radius,string id){
        // landing pad: dark disc of tiles with a hazard ring and glow markers
        int n=28;
        for(int k=0;k<n;k++){
            float a=k*Mathf.PI*2/n;var p=c+new V(Mathf.Cos(a),0,Mathf.Sin(a))*radius;
            B(k%2==0?Hazard:Graphite,p+V.up*.02f,new V(radius*.24f,.03f,.32f),Q.Euler(0,-a*Mathf.Rad2Deg,0));
            if(k%4==0)B(EmitWarm,p+V.up*.05f,new V(.2f,.04f,.2f));
        }
        B(Steel,c+V.up*.015f,new V(radius*1.2f,.02f,.08f));B(Steel,c+V.up*.015f,new V(.08f,.02f,radius*1.2f));
        Batch("Pad "+id);
    }
    // a parametric freighter hull: wide, flat, cockpit offset, engine block at the back. Built at the origin then placed.
    static GameObject Freighter(string name,V at,float yaw,float scale,bool ramp,string hull,string top,string accent){
        // hull: a wide lifting body with a raised spine, side pods, offset cockpit and engine block
        B(hull,V.zero,new V(5.2f,1.25f,9));
        B(hull,new V(0,-.2f,4.9f),new V(4.2f,.85f,1.2f),Q.Euler(-12,0,0));
        B(top,new V(0,.72f,-.6f),new V(4.2f,.3f,6.4f));
        B(top,new V(0,1.05f,-1.4f),new V(2,.5f,4.4f));
        B(Graphite,new V(0,1.32f,-1.4f),new V(1.6f,.06f,3.8f));
        B(Ceramic,new V(1.95f,.35f,4.6f),new V(1.3f,1.1f,1.8f),Q.Euler(-8,0,0));
        B(Glass,new V(1.95f,.62f,5.5f),new V(1.1f,.45f,.2f),Q.Euler(-38,0,0));
        B(Carbon,new V(0,.05f,-4.9f),new V(5.6f,1.6f,1.1f));
        for(int s=-1;s<=1;s+=2){
            B(hull,new V(s*3.2f,-.1f,-1.5f),new V(1.4f,1,5.4f));
            B(top,new V(s*3.2f,.45f,-1.5f),new V(1.2f,.15f,5));
            B(EmitWarm,new V(s*3.2f,-.1f,-4.25f),new V(1,.6f,.12f));
            B(Heat,new V(s*1.4f,.05f,-5.48f),new V(1.6f,.8f,.12f));
            B(accent,new V(s*2.62f,.35f,1.8f),new V(.06f,.32f,3.2f));
            B(accent,new V(s*2.62f,-.25f,0),new V(.06f,.12f,6.5f));
            for(int i=0;i<5;i++)B(i==3?accent:Graphite,new V(s*1.3f,.9f,-3.2f+i*1.2f),new V(.9f,.12f,1));
            B(EmitCool,new V(s*2.64f,.62f,3.6f),new V(.04f,.08f,.08f));
            B(Steel,new V(s*1.9f,-1.5f,2.6f),new V(.22f,1.7f,.22f));B(Rubber,new V(s*1.9f,-2.35f,2.6f),new V(.8f,.12f,1));
            B(Steel,new V(s*2.4f,-1.5f,-3f),new V(.22f,1.7f,.22f));B(Rubber,new V(s*2.4f,-2.35f,-3f),new V(.8f,.12f,1));
            Beam(Steel,new V(s*1.9f,-.7f,2.6f),new V(s*1.2f,-1.6f,2.2f),.08f,.08f);
        }
        B(EmitCool,new V(0,-.66f,0),new V(.5f,.05f,6));
        if(ramp){
            B(Floor,new V(0,-1.45f,6.1f),new V(1.8f,.12f,3.6f),Q.Euler(21,0,0));
            B(Hazard,new V(-.95f,-1.42f,6.1f),new V(.08f,.14f,3.6f),Q.Euler(21,0,0));
            B(Hazard,new V(.95f,-1.42f,6.1f),new V(.08f,.14f,3.6f),Q.Euler(21,0,0));
            B(EmitWarm,new V(0,-.72f,4.4f),new V(1.4f,.05f,.05f));
        }
        var g=Batch(name);
        g.transform.localPosition=at;g.transform.localRotation=Q.Euler(0,yaw,0);g.transform.localScale=V.one*scale;
        return g;
    }
    static void Containers(){
        // cargo containers and crates: cover and lanes. (x, z, yaw, stack height)
        var spots=new(float x,float z,float yaw,int h,string paint)[]{
            (-6,-21,0,1,Teal),(-9.5f,-19,90,2,Ochre),(5.5f,-20,10,1,OffWhite),(10,-17,90,2,Teal),
            (-13,-10,0,1,OffWhite),(-4.5f,-9,80,1,Ochre),(4.5f,-12,0,1,Teal),(14,-9,0,1,Ochre),
            (-11,0,90,1,Teal),(15,4,90,1,Teal),(-14,9,0,1,Ochre),(6,9,90,1,OffWhite),(13,14,0,2,Ochre)};
        foreach(var s in spots){
            for(int k=0;k<s.h;k++){
                var q=Q.Euler(0,s.yaw+k*4,0);var c=new V(s.x,1.3f+k*2.6f,s.z);
                B(s.paint,c,new V(2.5f,2.6f,6),q);
                for(int r=-4;r<=4;r++)B(Steel,c+q*new V(1.27f,0,r*.66f),new V(.04f,2.4f,.06f),q);
                for(int r=-4;r<=4;r++)B(Steel,c+q*new V(-1.27f,0,r*.66f),new V(.04f,2.4f,.06f),q);
                B(Steel,c+q*new V(0,1.31f,0),new V(2.52f,.06f,6.02f),q);
                B(Steel,c+q*new V(0,0,3.02f),new V(2.4f,2.5f,.05f),q);
                B(Hazard,c+q*new V(0,-1.1f,3.05f),new V(2.3f,.18f,.03f),q);
            }
            var col=Node("Container");col.transform.localPosition=new V(s.x,1.3f*s.h,s.z);col.transform.localRotation=Q.Euler(0,s.yaw,0);
            col.AddComponent<BoxCollider>().size=new V(2.5f,2.6f*s.h,6);
        }
        // loose crates near the lanes
        for(int i=0;i<16;i++){
            var p=new V(R.Range(-17f,17f),0,R.Range(-24f,6f));
            if(Mathf.Abs(p.x)<2.5f)p.x+=p.x<0?-3:3;
            float sz=R.Range(.7f,1.2f);var q=Q.Euler(0,R.Range(0,90),0);
            B(i%3==0?Ochre:Graphite,p+V.up*sz*.5f,V.one*sz,q);
            B(Steel,p+V.up*sz*.5f,new V(sz+.04f,.08f,sz+.04f),q);
            var col=Node("Crate");col.transform.localPosition=p+V.up*sz*.5f;col.transform.localRotation=q;col.AddComponent<BoxCollider>().size=V.one*sz;
        }
        Batch("Cargo");
    }
    static void DockControl(){
        // dock control station beside the Morrow: console, screens, clamp arms
        B(Graphite,new V(-5,.6f,9),new V(2.4f,1.2f,1));B(Steel,new V(-5,1.25f,9.05f),new V(2.5f,.1f,1.1f));
        B(Screen,new V(-5,1.75f,8.75f),new V(2,.8f,.06f),Q.Euler(-12,0,0));
        for(int i=0;i<5;i++)B(i==2?EmitWarm:EmitCool,new V(-5.8f+i*.4f,1.32f,8.7f),new V(.22f,.03f,.12f));
        Hit("Dock console",new V(-5,.6f,9),new V(2.4f,1.2f,1));
        for(int s=-1;s<=1;s+=2){
            var b=new V(s*6.5f,0,18);
            B(Ochre,b+V.up*1.5f,new V(.9f,3,.9f));
            Beam(Ochre,b+V.up*2.8f,new V(s*3.4f,3.2f,18),.5f,.5f);
            B(Hazard,b+V.up*.6f,new V(.95f,.25f,.95f));
            Hit("Clamp",b+V.up*1.5f,new V(.9f,3,.9f));
        }
        // fuel line along the floor to the Morrow
        Beam(Rubber,new V(-5,.15f,10),new V(-2,.15f,15),.22f,.22f);
        Batch("Dock control");
    }
    static void Smoke(V at,V size,float rate,Color tint){
        var g=Node("Smoke");g.transform.localPosition=at;
        var ps=g.AddComponent<ParticleSystem>();
        var main=ps.main;main.loop=true;main.prewarm=true;main.startLifetime=new ParticleSystem.MinMaxCurve(9,14);
        main.startSpeed=new ParticleSystem.MinMaxCurve(.1f,.45f);main.startSize=new ParticleSystem.MinMaxCurve(3,6.5f);
        main.startRotation=new ParticleSystem.MinMaxCurve(0,6.28f);main.startColor=tint;main.maxParticles=120;
        main.simulationSpace=ParticleSystemSimulationSpace.World;
        var em=ps.emission;em.rateOverTime=rate;
        var sh=ps.shape;sh.shapeType=ParticleSystemShapeType.Box;sh.scale=size;
        var vel=ps.velocityOverLifetime;vel.enabled=true;vel.y=new ParticleSystem.MinMaxCurve(.15f,.35f);vel.space=ParticleSystemSimulationSpace.World;
        var col=ps.colorOverLifetime;col.enabled=true;
        var grad=new Gradient();grad.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
            new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.25f),new GradientAlphaKey(.7f,.7f),new GradientAlphaKey(0,1)});
        col.color=grad;
        var rot=ps.rotationOverLifetime;rot.enabled=true;rot.z=new ParticleSystem.MinMaxCurve(-.15f,.15f);
        var r=g.GetComponent<ParticleSystemRenderer>();r.sharedMaterial=Mat("E:M_FXHaze");r.sortingFudge=10;
    }
    static void Dust(){
        var g=Node("Dust");g.transform.localPosition=new V(0,4,0);
        var ps=g.AddComponent<ParticleSystem>();var main=ps.main;main.loop=true;main.prewarm=true;main.startLifetime=14;
        main.startSpeed=.05f;main.startSize=new ParticleSystem.MinMaxCurve(.02f,.05f);main.maxParticles=500;
        main.startColor=new Color(1,.9f,.8f,.5f);
        var em=ps.emission;em.rateOverTime=30;var sh=ps.shape;sh.shapeType=ParticleSystemShapeType.Box;sh.scale=new V(36,8,50);
        g.GetComponent<ParticleSystemRenderer>().sharedMaterial=Mat("E:M_FXDust");
    }

    static void Outside(){
        var planet=GameObject.CreatePrimitive(PrimitiveType.Sphere);Object.DestroyImmediate(planet.GetComponent<Collider>());
        planet.name="Planet";planet.transform.SetParent(root,false);planet.transform.localPosition=new V(260,-150,60);planet.transform.localScale=V.one*300;
        planet.GetComponent<Renderer>().sharedMaterial=Mat("S:Ceramic");
        // distant station spars and parked ships seen through the bay
        for(int i=0;i<6;i++){var p=new V(60+i*18,R.Range(-12f,20f),R.Range(-40f,60f));
            B(Gunmetal,p,new V(R.Range(6,14),R.Range(2,4),R.Range(10,24)));B(EmitCool,p+V.up*2.2f,new V(1,.3f,6));}
        for(int i=0;i<4;i++)Beam(Steel,new V(40,-20+i*12,-30),new V(140,-10+i*9,90),1.2f,1.2f);
        Batch("Outside");
    }
    public static void Make(){
        index=0;R.InitState(2207);
        if(!AssetDatabase.IsValidFolder("Assets/Vista/Hangar"))AssetDatabase.CreateFolder("Assets/Vista","Hangar");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        block=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        root=new GameObject("Hangar Three").transform;
        RenderSettings.skybox=AssetDatabase.LoadAssetAtPath<Material>("Assets/Vista/Twilight.mat");
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.36f,.40f,.47f);RenderSettings.ambientEquatorColor=new Color(.2f,.19f,.18f);
        RenderSettings.ambientGroundColor=new Color(.05f,.045f,.04f);
        RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;
        RenderSettings.fogDensity=.0095f;RenderSettings.fogColor=new Color(.2f,.19f,.19f);
        var sun=Node("Planet light").AddComponent<Light>();sun.type=LightType.Directional;
        sun.transform.rotation=Q.Euler(24,-115,0);sun.color=new Color(.95f,.78f,.6f);sun.intensity=1.3f;sun.shadows=LightShadows.Soft;
        var vol=Node("Grade").AddComponent<Volume>();vol.isGlobal=true;vol.sharedProfile=AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Grade.asset");

        Tunnel();Hall();Catwalk();Outside();
        Pad(new V(0,0,16),7,"one");Pad(new V(8,0,-4),5,"two");
        Containers();DockControl();
        // the Morrow, nose toward the bay, ramp toward the player
        var morrow=Freighter("Morrow",new V(0,3.25f,18),180,1.35f,true,Blue,OffWhite,Ochre);
        Flood(new V(-9,12,8),new V(0,3,18),new Color(1,.85f,.7f),70,28,40,true);Flood(new V(9,12,10),new V(0,3,18),new Color(.8f,.9f,1),50,28,40,false);
        Hit("Morrow hull",new V(0,3.9f,18),new V(10,3.2f,13));
        var rampCol=Node("Morrow ramp");rampCol.transform.localPosition=new V(0,1.3f,9.8f);rampCol.transform.localRotation=Q.Euler(-21,0,0);
        rampCol.AddComponent<BoxCollider>().size=new V(2.4f,.16f,4.9f);
        // the civilian shuttle on pad two; the story lifts it (named so Departure can find it)
        var shuttle=Freighter("Civilian shuttle",new V(8,1.95f,-4),70,.8f,false,OffWhite,Teal,Rescue);
        Flood(new V(14,12,-10),new V(8,1,-4),new Color(1,.9f,.8f),45,22,40,false);
        Hit("Shuttle hull",V.zero,new V(4.5f,1.2f,7.5f),shuttle.transform);
        // lighting: warm floods from the trusses, cool fill at the bay, alarm strips, practicals
        var floods=new[]{new V(-10,14,-18),new V(10,14,-12),new V(-8,14,2),new V(8,14,10),new V(0,14,22)};
        for(int i=0;i<floods.Length;i++){var p=floods[i];
            Flood(p,new V(p.x*.6f,0,p.z+3),i%2==0?new Color(1,.78f,.55f):new Color(.85f,.9f,1),i<3?80:65,34,64,i==0||i==3);}
        Flood(new V(18,9,5),new V(-4,0,6),new Color(.55f,.72f,1),50,40,75,false);
        for(int j=-3;j<=3;j++)Lamp(new V(-19,5.6f,j*8),new Color(1,.55f,.22f),2.4f,7);
        for(int i=0;i<5;i++)Lamp(new V(0,2.6f,-35+i*1.9f),new Color(.55f,.8f,1),1.6f,4);
        Lamp(new V(-5,2.2f,8.4f),new Color(.4f,.85f,1),1.8f,4);
        Lamp(new V(0,1.2f,9),new Color(1,.6f,.3f),3,6);
        Smoke(new V(0,1.5f,-6),new V(30,1,30),5,new Color(.55f,.52f,.5f,.55f));
        Smoke(new V(8,1,-4),new V(8,1,8),3,new Color(.6f,.55f,.5f,.6f));
        Smoke(new V(-8,3,14),new V(14,2,10),2,new Color(.5f,.48f,.47f,.5f));
        Dust();
        var probe=Node("Hall reflection").AddComponent<ReflectionProbe>();
        probe.transform.position=new V(0,5,0);probe.size=new V(40,16,60);probe.boxProjection=true;
        probe.mode=ReflectionProbeMode.Realtime;probe.refreshMode=ReflectionProbeRefreshMode.OnAwake;
        probe.timeSlicingMode=ReflectionProbeTimeSlicingMode.NoTimeSlicing;probe.resolution=128;

        var walk=new GameObject("Walk");walk.transform.position=new V(0,.05f,-33.5f);
        var body=walk.AddComponent<CharacterController>();body.height=1.8f;body.radius=.31f;body.center=V.up*.91f;
        walk.AddComponent<Walk>();
        var cam=new GameObject("Lens").AddComponent<Camera>();cam.tag="MainCamera";
        cam.transform.SetParent(walk.transform,false);cam.transform.localPosition=V.up*1.61f;
        cam.fieldOfView=57;cam.nearClipPlane=.04f;cam.farClipPlane=400;
        var data=cam.GetUniversalAdditionalCameraData();data.renderPostProcessing=true;data.antialiasing=AntialiasingMode.FastApproximateAntialiasing;
        cam.gameObject.AddComponent<AudioListener>();
        AssetDatabase.SaveAssets();EditorSceneManager.SaveScene(scene,Dir+"Hangar.unity");
        Debug.Log("[Hangar] Hangar.unity written");
    }
    public static void MakeAndBuild(){Make();Observatory.IntroBuild();}
}
