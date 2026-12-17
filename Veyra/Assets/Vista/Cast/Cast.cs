using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

// The Last Departure: procedural characters and ambient people.
// Departure calls Cast.Stage(cargo, (int)stage) after every scene load and whenever the phase changes.
// Everything is generated at runtime (meshes cached across scene loads) and parented under one "Cast" object
// in the active scene, so a scene load cleans it up.
public static class Cast {
    // phases, mirrored from Departure.Phase
    const int Broker=0,Leads=1,Gate=2,Ryn=3,Ledger=4,Ambush=5,Pod=6,Hold=7,Verdict=8,Return=9,Lockdown=10,Gatehold=11,Escape=12,Hangar=13,Stranger=14,Ramp=15,End=16;
    const float SiteRadius=1.7f;

    sealed class Actor{public string id;public Rig rig;public CastLife life;public GameObject go;public Collider col;}
    static Transform root;static int builtScene=-1;static bool builtCargo;
    static readonly Dictionary<string,Actor> actors=new Dictionary<string,Actor>();
    static readonly Dictionary<string,GameObject> groups=new Dictionary<string,GameObject>();
    static MaterialPropertyBlock block;
    static int lastPhase=-1;

    static readonly Vector2[] LoungeSites={new Vector2(-8.95f,-5.3f),new Vector2(-11.9f,-1.37f),new Vector2(5.55f,-2.3f),new Vector2(10.7f,-5.9f),
        new Vector2(8.1f,-8.55f),new Vector2(-3.4f,-11.95f),new Vector2(11.94f,-1.16f),new Vector2(-4.48f,-1.1f)};
    static readonly Vector2[] FreightSites={new Vector2(-1.1f,-2.3f),new Vector2(1.5f,1.15f),new Vector2(-2.05f,3.35f),new Vector2(-1.25f,12.2f),new Vector2(1.35f,-8.2f)};

    /// Head anchor of a character ("sava","ivo","talla","mira","officer","ryn","courier"), or null if not staged in this scene.
    public static Transform Anchor(string id){
        switch(id){case "broker":id="sava";break;case "vendor":id="ivo";break;case "family":id="talla";break;case "daughter":id="mira";break;
            case "gate":case "customs":id="officer";break;case "hawker":id="t7";break;case "refugees":id="t5";break;case "med":id="ryn";break;case "pod":id="courier";break;}
        if(id!=null&&actors.TryGetValue(id,out var a)&&a.rig!=null&&a.rig.anchor&&a.go&&a.go.activeInHierarchy)return a.rig.anchor;
        return null;
    }

    public static void Stage(bool cargo,int phase,int boarded=0,bool hangar=false){
        var scene=SceneManager.GetActiveScene();
        if(!root||builtScene!=scene.handle||builtCargo!=cargo){
            actors.Clear();groups.Clear();
            var g=new GameObject("Cast");SceneManager.MoveGameObjectToScene(g,scene);root=g.transform;
            builtScene=scene.handle;builtCargo=cargo;
            if(hangar)BuildHangar();else if(cargo)BuildFreight();else BuildLounge();
        }
        var cam=Camera.main;CastLife.Viewer=cam?cam.transform:null;
        lastPhase=phase;
        if(hangar)PhaseHangar(phase);
        else if(cargo)PhaseFreight(phase);else {
            PhaseLounge(phase);
            Show("family",phase!=End && boarded<6);
            actors["talla"].go.SetActive(boarded==0);
            actors["mira"].go.SetActive(boarded==0);
            if(boarded>0){
                var baggage=Group("family").transform.Find("case_fam");
                if(baggage)baggage.gameObject.SetActive(false);
            }
        }
    }

    // ------------------------------------------------------------------ helpers
    static GameObject Group(string name){
        if(groups.TryGetValue(name,out var g)&&g)return g;
        g=new GameObject(name);g.transform.SetParent(root,false);groups[name]=g;return g;
    }
    static Actor Spawn(string id,Persona p,string group,Vector3 pos,float yaw,Stance st,float seat=-1,bool holo=false,bool hero=false){
        p.id=id;p.hero=hero;
        var parent=Group(group).transform;
        var rig=StationActor.Build(p,parent);
        rig.root.localPosition=pos;rig.root.localRotation=Quaternion.Euler(0,yaw,0);
        var life=rig.root.gameObject.AddComponent<CastLife>();life.Init(rig,st,seat);
        if(hero&&!holo)CastBody.ShadowProxy(rig);
        var a=new Actor{id=id,rig=rig,life=life,go=rig.root.gameObject};
        actors[id]=a;
        return a;
    }
    static void Holo(Actor a,Material m,float fadeLo,float fadeHi){
        if(a.rig.face!=null)return;
        block??=new MaterialPropertyBlock();
        foreach(var r in a.rig.parts){
            r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
            r.GetPropertyBlock(block);block.SetFloat("_FadeLo",fadeLo);block.SetFloat("_FadeHi",fadeHi);r.SetPropertyBlock(block);
        }
    }
    // capsule so the player cannot walk through, unless it would intrude on an interaction site's approach circle
    static void Solid(Actor a,float radius,float height,Vector2[] sites,float yOffset=0){
        var p=a.rig.root.position;
        foreach(var s in sites)if(Vector2.Distance(new Vector2(p.x,p.z),s)<SiteRadius+radius)return;
        var c=a.go.AddComponent<CapsuleCollider>();c.radius=radius;c.height=Mathf.Max(height,radius*2);c.center=new Vector3(0,yOffset+height*.5f,0);
        a.col=c;
    }
    static void Box(GameObject g,Vector3 center,Vector3 size,Vector2[] sites){
        var p=g.transform.TransformPoint(center);
        float r=Mathf.Max(size.x,size.z)*.5f;
        foreach(var s in sites)if(Vector2.Distance(new Vector2(p.x,p.z),s)<SiteRadius*.35f)return;
        var b=g.AddComponent<BoxCollider>();b.center=center;b.size=size;
    }
    static Light Lamp(Transform parent,Vector3 pos,Color c,float intensity,float range){
        var l=new GameObject("Cast lamp").AddComponent<Light>();l.transform.SetParent(parent,false);l.transform.localPosition=pos;
        l.type=LightType.Point;l.color=c;l.intensity=intensity;l.range=range;l.shadows=LightShadows.None;l.renderMode=LightRenderMode.ForcePixel;
        return l;
    }
    static Color Hex(int rgb)=>new Color(((rgb>>16)&255)/255f,((rgb>>8)&255)/255f,(rgb&255)/255f);
    static void Show(string group,bool on){var g=Group(group);if(g.activeSelf!=on)g.SetActive(on);}
    static void Pose(string id,Vector3 pos,float yaw,Stance st,float seat=-1){
        if(!actors.TryGetValue(id,out var a))return;
        a.rig.root.localPosition=pos;a.rig.root.localRotation=Quaternion.Euler(0,yaw,0);
        a.life.seatY=seat;a.life.Apply(st);
    }

    // ------------------------------------------------------------------ people
    static Persona PSava()=>new Persona{female=true,height=1.76f,girth=.9f,skin=Hex(0xC79A80),hair=Hex(0xD1C1A5),style=HairStyle.Bob,garb=Garb.Coat,
        top=Hex(0x232632),under=Hex(0x6A5C50),legs=Hex(0x1E1B19),shoes=Hex(0x121010),accent=Hex(0xC08A3A),earrings=true,collar=true,jaw=.9f};
    static Persona PIvo()=>new Persona{height=1.73f,girth=1.12f,skin=Hex(0xA9785C),hair=Hex(0x706457),style=HairStyle.Curly,garb=Garb.Jacket,beard=true,
        top=Hex(0x5A4630),under=Hex(0x6B6658),legs=Hex(0x34352B),shoes=Hex(0x2A1F16),accent=Hex(0x9C3B1C),goggles=true,scarf=true,gloves=true,boots=true,jaw=1.15f,brow=1.3f};
    static Persona PTalla()=>new Persona{female=true,height=1.7f,skin=Hex(0xC6977A),hair=Hex(0x35221B),style=HairStyle.Curly,garb=Garb.Flight,
        top=Hex(0xBF5425),under=Hex(0x7A7A74),legs=Hex(0x262A33),shoes=Hex(0x2A2420),accent=Hex(0xD06A1E),boots=true};
    static Persona PMira()=>new Persona{female=true,child=true,height=1.27f,girth=.95f,skin=Hex(0xCC9F82),hair=Hex(0x4A2716),style=HairStyle.Bob,garb=Garb.Kid,
        top=Hex(0x4C6B70),under=Hex(0x9A968C),legs=Hex(0x3A3A44),shoes=Hex(0x5A4A3A),accent=Hex(0xE2B634),eyes=Hex(0x3A5A3A)};
    static Persona POfficer()=>new Persona{height=1.87f,girth=1.06f,skin=Hex(0x7A5440),hair=Hex(0x16110E),style=HairStyle.Crop,garb=Garb.Uniform,cap=true,collar=true,
        top=Hex(0x2A3240),under=Hex(0x2A3240),legs=Hex(0x232A36),shoes=Hex(0x0E0E10),accent=Hex(0xC9A043),boots=true,jaw=1.1f};
    static Persona PRyn()=>new Persona{female=true,height=1.69f,skin=Hex(0x80543C),hair=Hex(0x211912),style=HairStyle.Bun,garb=Garb.Scrubs,armour=true,headlamp=true,
        top=Hex(0xE2D4B9),under=Hex(0xBE5A2B),legs=Hex(0x3F6E6A),shoes=Hex(0x1A1A1C),accent=Hex(0xC23A2E),boots=true};
    static Persona PCourier()=>new Persona{height=1.71f,girth=.95f,skin=Hex(0xC7AFA6),hair=Hex(0xAA895D),style=HairStyle.Short,garb=Garb.Thermal,
        top=Hex(0xC1B69F),under=Hex(0xC1B69F),legs=Hex(0x7E868C),shoes=Hex(0x3A3C40),accent=Hex(0xE0B21E),eyes=Hex(0x4A5A6A)};

    static readonly Color[] Skins={Hex(0xE0B89C),Hex(0xC69476),Hex(0x9C6B4E),Hex(0x6E4A36),Hex(0xB3866A),Hex(0x4E3426),Hex(0xD7A98B),Hex(0x8A5E44)};
    static readonly Color[] Hairs={Hex(0x1C1714),Hex(0x3B2A1E),Hex(0x5E4632),Hex(0x8A8580),Hex(0x24201C),Hex(0x6B3A22)};
    static Persona Traveller(int i){
        var r=new System.Random(100+i*13);
        float F()=>(float)r.NextDouble();
        Color M(Color a,float v)=>new Color(a.r*v,a.g*v,a.b*v);
        Color[] tops={Hex(0x4A4F55),Hex(0x5B4B3E),Hex(0x3E4A44),Hex(0x5A3E3E),Hex(0x3A3F4E),Hex(0x6A6458),Hex(0x2F3338),Hex(0x4E5A60)};
        Color[] accents={Hex(0xB8562A),Hex(0x2E7C8C),Hex(0xB89A2E),Hex(0x8C3A5A),Hex(0x5A8C3A),Hex(0xC06A2A),Hex(0x3A6AB8),Hex(0xA83A2E)};
        Garb[] garbs={Garb.Hoodie,Garb.Coat,Garb.Jacket,Garb.Sweater,Garb.Flight,Garb.Hoodie,Garb.Sweater,Garb.Jacket,Garb.Coat,Garb.Sweater};
        bool fem=i%2==1;
        HairStyle[] fs={HairStyle.Bun,HairStyle.Bob,HairStyle.Ponytail,HairStyle.Short,HairStyle.Curly};
        HairStyle[] ms={HairStyle.Crop,HairStyle.Curly,HairStyle.Crop,HairStyle.None,HairStyle.Short};
        var p=new Persona{female=fem,height=fem?1.6f+F()*.12f:1.7f+F()*.14f,girth=.92f+F()*.22f,skin=Skins[i%Skins.Length],hair=Hairs[(i*5+1)%Hairs.Length],
            style=fem?fs[i/2%fs.Length]:ms[i/2%ms.Length],garb=garbs[i%garbs.Length],top=tops[i%tops.Length],under=M(tops[(i+3)%tops.Length],1.5f),
            legs=M(tops[(i+5)%tops.Length],.7f),shoes=Hex(0x1E1A18),accent=accents[i%accents.Length],beard=!fem&&i%3==0,scarf=i%4==2,boots=i%3==1,backpack=i%5==3};
        return p;
    }

    // ------------------------------------------------------------------ lounge
    static void BuildLounge(){
        var S=LoungeSites;
        // Sava: amber hologram over the counter relay
        {
            var g=Group("sava").transform;
            var emitterPos=new Vector3(-7.85f,1.237f,-7.42f);
            CastProps.Place("emitter",g,emitterPos,0,CastProps.Emitter);
            var a=Spawn("sava",PSava(),"sava",new Vector3(-7.85f,.6f,-7.5f),-16,Stance.Holo,-1,true,true);
            a.rig.root.localScale=Vector3.one*.92f;
            Holo(a,CastKit.Amber,1.3f,1.55f);
            a.life.lookRange=5.5f;
            Lamp(g,new Vector3(-7.9f,1.9f,-6.8f),new Color(1,.55f,.2f),1.1f,3.2f);
        }
        // Ivo behind his salvage stall
        {
            var g=Group("ivo").transform;
            var stall=CastProps.Place("stall",g,new Vector3(-12.45f,0,-2.2f),0,CastProps.Stall,true);
            Box(stall,new Vector3(0,.43f,0),new Vector3(.62f,.86f,1.5f),new Vector2[0]);
            var a=Spawn("ivo",PIvo(),"ivo",new Vector3(-13.05f,0,-2.35f),80,Stance.Stall,-1,false,true);
            Solid(a,.24f,1.7f,new Vector2[0]);
            Lamp(g,new Vector3(-12.3f,1.75f,-1.85f),new Color(1,.68f,.4f),.9f,3.2f);
        }
        // Talla, her daughter Mira and four refugees by the window, clear of the Talla and Morrow circles
        {
            var t=Spawn("talla",PTalla(),"family",new Vector3(7.75f,0,-2.05f),-105,Stance.CrossArms,-1,false,true);
            var m=Spawn("mira",PMira(),"family",new Vector3(7.62f,0,-2.62f),-95,Stance.Kid,-1,false,true);
            var plush=CastProps.Place("plush",m.rig.foreL,new Vector3(.03f,-.2f,.05f),0,CastProps.Plush);
            Lamp(Group("family").transform,new Vector3(6.9f,2.3f,-3.4f),new Color(1f,.86f,.7f),.7f,3.6f);
            var r1=Spawn("ref1",new Persona{height=1.72f,girth=1.05f,skin=Hex(0x9A7058),hair=Hex(0x9A948C),style=HairStyle.Crop,beard=true,garb=Garb.Coat,top=Hex(0x4A4034),under=Hex(0x6A6050),legs=Hex(0x2E2C2A),accent=Hex(0x7A5A2A)},
                "family",new Vector3(8.75f,0,-2.75f),-125,Stance.SitLow,.36f);
            CastProps.Place("duffel1",Group("family").transform,new Vector3(8.78f,0,-2.68f),-35,l=>CastProps.Duffel(l,Hex(0x3E4434),.66f,.18f));
            var r2=Spawn("ref2",new Persona{female=true,height=1.63f,skin=Hex(0xD2A488),hair=Hex(0x241A16),style=HairStyle.Bun,garb=Garb.Sweater,top=Hex(0x5A3434),under=Hex(0x6A5A50),legs=Hex(0x2A2A30),accent=Hex(0xA8823A),scarf=true},
                "family",new Vector3(9.35f,0,-1.04f),-150,Stance.CrossArms);
            var r3=Spawn("ref3",new Persona{height=1.78f,girth=.95f,skin=Hex(0x5E3E2C),hair=Hex(0x14100E),style=HairStyle.Short,garb=Garb.Hoodie,top=Hex(0x30353C),under=Hex(0x50555C),legs=Hex(0x24262A),accent=Hex(0x3A8C8C),backpack=true},
                "family",new Vector3(8.25f,0,-.12f),180,Stance.Sit,.53f);
            var r4=Spawn("ref4",new Persona{female=true,height=1.66f,skin=Hex(0xB07E62),hair=Hex(0x3A2418),style=HairStyle.Ponytail,garb=Garb.Jacket,top=Hex(0x3E4652),under=Hex(0x7A766C),legs=Hex(0x2A2C30),accent=Hex(0xB04A3A)},
                "family",new Vector3(9.85f,0,-2.45f),-100,Stance.HoldBag);
            var hb=CastProps.Place("case4",r4.rig.handR,new Vector3(0,-.73f,0),0,l=>CastProps.Suitcase(l,Hex(0x5C6266),.6f));
            hb.transform.localPosition=new Vector3(0,-.68f,0);hb.transform.localRotation=Quaternion.Euler(0,90,0);
            CastProps.Place("bundle",Group("family").transform,new Vector3(9.15f,0,-1.95f),20,l=>CastProps.Bundle(l,Hex(0x6A5A44)));
            CastProps.Place("case_fam",Group("family").transform,new Vector3(8.15f,0,-2.95f),70,l=>CastProps.Suitcase(l,Hex(0x4C3A30),.5f));
            foreach(var a in new[]{t,m,r2,r4})Solid(a,a==m?.18f:.22f,a.rig.p.height,S);
            Solid(r1,.3f,1.1f,S);
        }
        // customs watch officer behind the second desk
        {
            var a=Spawn("officer",POfficer(),"officer",new Vector3(9.8f,0,-10.88f),-16,Stance.Desk,-1,false,true);
            Solid(a,.24f,1.8f,S);
            Lamp(Group("officer").transform,new Vector3(9.6f,1.5f,-9.8f),new Color(.75f,.85f,1f),.5f,2.4f);
        }
        // ambient travellers (before the lockdown)
        {
            const string G="travellers";
            var a1=Spawn("t1",Traveller(0),G,new Vector3(-11.7f,0,-6.38f),178,Stance.SitBar,.875f);
            var a2=Spawn("t2",Traveller(1),G,new Vector3(-6.26f,0,-6.38f),184,Stance.SitBar,.875f);
            var a3=Spawn("t3",Traveller(2),G,new Vector3(-10.34f,0,-6.55f),20,Stance.Sit,.875f);
            var a4=Spawn("t4",Traveller(3),G,new Vector3(-8.3f,0,-1.05f),8,Stance.HoldBag);
            var c4=CastProps.Place("case_t4",a4.rig.handR,Vector3.zero,0,l=>CastProps.Suitcase(l,Hex(0x6A2E2A),.62f));
            c4.transform.localPosition=new Vector3(0,-.73f,0);c4.transform.localRotation=Quaternion.Euler(0,90,0);
            var a5=Spawn("t5",Traveller(4),G,new Vector3(2.25f,0,-1.25f),112,Stance.Pockets);
            var a6=Spawn("t6",Traveller(5),G,new Vector3(3.05f,0,-1.55f),-68,Stance.CrossArms);
            var a7=Spawn("t7",Traveller(6),G,new Vector3(-13.05f,0,-4.3f),90,Stance.Lean);
            var a8=Spawn("t8",Traveller(7),G,new Vector3(-4.7f,0,-4.7f),18,Stance.Pockets);
            CastProps.Place("duffel_t8",Group(G).transform,new Vector3(-4.35f,0,-4.95f),60,l=>CastProps.Duffel(l,Hex(0x2E3A4A),.6f,.16f));
            var a9=Spawn("t9",Traveller(8),G,new Vector3(4.3f,0,-4.15f),-32,Stance.SitLow,.5f);
            CastProps.Place("case_t9",Group(G).transform,new Vector3(4.32f,0,-4.1f),-32+90,l=>{CastProps.Suitcase(l,Hex(0x3A4A40),.46f);});
            foreach(var a in new[]{a4,a5,a6,a7,a8})Solid(a,.22f,a.rig.p.height,S);
            Solid(a9,.3f,1.1f,S);
            foreach(var a in new[]{a1,a2,a3})a.life.lookRange=3f;
        }
        // lockdown: a few civilians hiding behind the bar stools and the counter end
        {
            const string G="hiding";
            var h1=Spawn("h1",Traveller(1),G,new Vector3(-12.25f,0,-5.75f),165,Stance.Crouch);
            var h2=Spawn("h2",Traveller(4),G,new Vector3(-5.95f,0,-5.8f),-160,Stance.Crouch);
            var h3=Spawn("h3",Traveller(9),G,new Vector3(-13.0f,0,-9.7f),70,Stance.Crouch);
            foreach(var a in new[]{h1,h2,h3})Solid(a,.28f,1.0f,S);
        }
    }
    static void PhaseLounge(int phase){
        bool calm=phase<Lockdown;
        Show("sava",calm);
        Show("ivo",true);
        if(actors.TryGetValue("ivo",out var ivo))ivo.go.SetActive(calm);
        Show("officer",calm);
        Show("travellers",calm);
        Show("hiding",!calm&&phase!=End);

        if(phase==Lockdown||phase==Gatehold){
            Pose("talla",new Vector3(7.55f,0,-1.25f),-150,Stance.Crouch);
            Pose("mira",new Vector3(7.95f,0,-.85f),-170,Stance.Crouch);
            Pose("ref1",new Vector3(8.85f,0,-.75f),-175,Stance.SitLow,.18f);
            Pose("ref2",new Vector3(9.45f,0,-1.15f),-160,Stance.Crouch);
            Pose("ref3",new Vector3(8.4f,0,-.6f),175,Stance.Crouch);
            Pose("ref4",new Vector3(10.0f,0,-1.0f),-140,Stance.Crouch);
        }else if(calm||phase==Escape){
            Pose("talla",new Vector3(7.75f,0,-2.05f),-105,Stance.CrossArms);
            Pose("mira",new Vector3(7.62f,0,-2.62f),-95,Stance.Kid);
            Pose("ref1",new Vector3(8.75f,0,-2.75f),-125,Stance.SitLow,.36f);
            Pose("ref2",new Vector3(9.35f,0,-1.04f),-150,Stance.CrossArms);
            Pose("ref3",new Vector3(8.25f,0,-.12f),180,Stance.Sit,.53f);
            Pose("ref4",new Vector3(9.85f,0,-2.45f),-100,Stance.HoldBag);
        }
        foreach(var id in new[]{"duffel1","bundle","case_fam"}){var t=Group("family").transform.Find(id);if(t)t.gameObject.SetActive(calm||phase==Escape);}
    }

    // ------------------------------------------------------------------ freight
    static void BuildFreight(){
        var S=FreightSites;
        // Ryn Vale: cyan medical-relay projection
        {
            var a=Spawn("ryn",PRyn(),"ryn",new Vector3(-1.5f,.02f,-3.05f),150,Stance.Comm,-1,true,true);
            a.life.lookRange=5f;
            Holo(a,CastKit.Cyan,.95f,1.2f);
            Lamp(Group("ryn").transform,new Vector3(-1.3f,1.5f,-3.2f),new Color(.3f,.8f,1f),.6f,2.5f);
        }
        // the courier inside pod K-17 (behind the pod console, under a frosted lid)
        {
            var g=Group("courier").transform;
            CastProps.Place("cradle",g,new Vector3(.88f,0,12.35f),0,CastProps.Cradle,true);
            var a=Spawn("courier",PCourier(),"courier",Vector3.zero,0,Stance.Lie,-1,false,true);
            a.life.gestures=false;
            var lid=CastProps.Place("lid",g,new Vector3(.88f,.66f,12.35f),0,l=>CastProps.Lid(l));
            lid.GetComponent<MeshRenderer>().sharedMaterial=CastKit.Frost;
            Lamp(g,new Vector3(.9f,1.6f,12.3f),new Color(.55f,.8f,1f),.8f,2.6f);
        }
    }
    // ------------------------------------------------------------------ Hangar Three
    static Persona PDock()=>new Persona{height=1.78f,girth=1.08f,skin=Hex(0x8A5E44),hair=Hex(0x2A211B),style=HairStyle.Crop,garb=Garb.Jacket,
        top=Hex(0xB8742A),under=Hex(0x3C4046),legs=Hex(0x3E4652),shoes=Hex(0x2A2A2C),accent=Hex(0xE0B21E),eyes=Hex(0x3A2E26)};
    static Persona PStranger()=>new Persona{height=1.84f,girth=.96f,skin=Hex(0x9A7A66),hair=Hex(0x141210),style=HairStyle.Short,garb=Garb.Coat,
        top=Hex(0x16171A),under=Hex(0x101114),legs=Hex(0x121316),shoes=Hex(0x0C0C0E),accent=Hex(0x2A2224),eyes=Hex(0x2A2A2A)};
    public static Transform StrangerHand;
    static void BuildHangar(){
        // the dockhand, pinned by a crate beside a container on the left lane
        {
            var a=Spawn("dock",PDock(),"dock",new Vector3(-11.6f,.02f,-6.2f),60,Stance.Crouch,-1,false,true);
            a.life.lookRange=6f;
            CastProps.Place("dock_crate",Group("dock").transform,new Vector3(-11.1f,0,-6.9f),25,l=>CastProps.Suitcase(l,Hex(0x6A5A44),.9f));
        }
        // the stranger on the catwalk: dark coat, still, hidden until the shuttle stops
        {
            var a=Spawn("stranger",PStranger(),"stranger",new Vector3(-18.1f,6.06f,2.6f),110,Stance.Stand,-1,false,true);
            a.life.gestures=false;a.life.lookRange=0;
            var dark=new Material(Shader.Find("Universal Render Pipeline/Lit"));dark.SetColor("_BaseColor",new Color(.035f,.035f,.04f));dark.SetFloat("_Smoothness",.25f);
            foreach(var r in a.rig.parts)r.sharedMaterial=dark;
            StrangerHand=a.rig.handR;
            var halo=new GameObject("Stranger halo").AddComponent<Light>();halo.transform.SetParent(Group("stranger").transform,false);
            halo.transform.position=new Vector3(-19.6f,7.6f,2.6f);halo.type=LightType.Point;halo.color=new Color(.62f,.75f,1f);halo.intensity=5;halo.range=4.5f;
            Group("stranger").SetActive(false);
        }
    }
    static void PhaseHangar(int phase){
        Show("stranger",phase==Stranger);
    }
    public static void ShowStranger(bool on){if(root)Show("stranger",on);}
    public static void FreeDockhand(){
        if(!actors.TryGetValue("dock",out var a))return;
        a.life.Apply(Stance.Stand);
        var crate=Group("dock").transform.Find("dock_crate");
        if(crate){crate.localPosition+=new Vector3(.7f,0,-.4f);crate.localRotation=Quaternion.Euler(0,70,8);}
    }
    public static void BoardDockhand(){if(root)Show("dock",false);}
    public static void OpenCradle(){
        PhaseFreight(Return);
    }
    static void PhaseFreight(int phase){
        Show("ryn",phase>=Ryn&&phase<Lockdown);
        Show("courier",phase>=Verdict&&phase<Lockdown);
        if(actors.TryGetValue("courier",out var c)){
            bool up=phase>=Return;
            c.life.lookAtPlayer=up;
            // lying on the cradle pad (head toward the pressure door), then sitting up facing the deck
            if(up)Pose("courier",new Vector3(.88f,0,12.95f),180,Stance.SitUp,.62f);
            else{Pose("courier",new Vector3(.88f,.73f,12.35f-c.rig.p.height*.5f+.04f),0,Stance.Lie);c.rig.root.localRotation=Quaternion.Euler(-90,180,0);}
            var lid=Group("courier").transform.Find("lid");if(lid)lid.gameObject.SetActive(!up);
        }
    }
}
