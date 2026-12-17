using UnityEngine;
using UnityEngine.Rendering;
using K=Kit;

// Procedural enemy models. Meshes are cached per foe type; each instance is a small transform rig.
static class HostileBody {
    public struct Rig{public Transform body,hips,spine,head,arms,gun,muzzle,thighL,shinL,thighR,shinR,hull;public Renderer[] glow;}
    struct Style{public int cloth,under,plate,glow,boots,trim;public float bulk;}
    static Style Of(Foe f){
        switch(f){
            case Foe.Boarder:return new Style{cloth=K.Suit,under=K.Suit,plate=K.Armour,glow=K.Cyan,boots=K.Slate,trim=K.Gunmetal,bulk=1.05f};
            case Foe.Heavy:return new Style{cloth=K.Suit,under=K.Suit,plate=K.Slate,glow=K.Red,boots=K.Gunmetal,trim=K.Hazard,bulk=1.35f};
            default:return new Style{cloth=K.Jacket,under=K.Suit,plate=K.Paint,glow=K.Amber,boots=K.Leather,trim=K.Leather,bulk=1};
        }
    }
    static Transform Node(string name,Transform parent,Vector3 local){
        var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=local;return t;
    }
    static Renderer Skin(Transform t,Mesh m,Material[] mats){
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
        var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mats;
        r.lightProbeUsage=LightProbeUsage.Off;
        return r;
    }
    public const float Thigh=.45f,Shin=.45f;
    static bool warmed;
    /// Builds every cached enemy mesh once so the first spawn of each type does not hitch.
    public static void Prewarm(){
        if(warmed)return;warmed=true;
        var t=new GameObject("Combat prewarm").transform;
        foreach(Foe f in System.Enum.GetValues(typeof(Foe)))Build(f,t);
        Object.Destroy(t.gameObject);
    }

    // Detailed parts never cast shadows; 1-2 ellipsoids per enemy do (ShadowsOnly). This keeps
    // shadowed point lights (6 cube faces each) from re-drawing ~30 submeshes per enemy.
    static void Proxy(Transform parent,Vector3 local,Vector3 radii){
        var t=Node("Shadow proxy",parent,local);
        var m=K.Cached("shadow proxy",f=>{f.Ball(K.Suit,Vector3.zero,Vector3.one,Quaternion.identity,6,10);return f;},out var mats);
        t.localScale=radii;
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
        var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mats;
        r.shadowCastingMode=ShadowCastingMode.ShadowsOnly;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;
    }
    public static Rig Build(Foe foe,Transform root){
        var rig=Assemble(foe,root);
        foreach(var r in root.GetComponentsInChildren<MeshRenderer>())if(r.name!="Shadow proxy")r.shadowCastingMode=ShadowCastingMode.Off;
        if(foe==Foe.Drone)Proxy(rig.hull,Vector3.zero,new Vector3(.27f,.24f,.27f));
        else{
            float b=Of(foe).bulk;
            Proxy(rig.hips,new Vector3(0,-.45f,0),new Vector3(.18f*b,.47f,.12f*b));
            Proxy(rig.spine,new Vector3(0,.42f,0),new Vector3(.25f*b,.46f,.15f*b));
        }
        return rig;
    }
    static Rig Assemble(Foe foe,Transform root){
        var rig=new Rig();
        rig.body=Node("Pose",root,Vector3.zero);
        if(foe==Foe.Drone)return Drone(rig);
        var s=Of(foe);string k=foe.ToString();float b=s.bulk;
        if(foe==Foe.Heavy)rig.body.localScale=Vector3.one*1.14f;
        rig.hips=Node("Hips",rig.body,new Vector3(0,.94f,0));
        var glow=new System.Collections.Generic.List<Renderer>();
        Skin(rig.hips,K.Cached(k+" pelvis",f=>{
            f.Box(s.under,new Vector3(0,-.02f,0),new Vector3(.34f*b,.18f,.22f*b),.05f);
            f.Box(K.Leather,new Vector3(0,.06f,0),new Vector3(.37f*b,.06f,.25f*b),.02f);
            foreach(float x in new[]{-1f,1f})f.Box(K.Leather,new Vector3(x*.16f*b,.02f,.1f),new Vector3(.07f,.09f,.06f),.015f);
            if(foe==Foe.Merc){
                f.Box(K.Jacket,new Vector3(0,-.2f,-.135f),new Vector3(.37f,.44f,.035f),.012f,new Vector3(-9,0,0));
                foreach(float x in new[]{-1f,1f})f.Box(K.Jacket,new Vector3(x*.11f,-.17f,.13f),new Vector3(.15f,.36f,.03f),.012f,new Vector3(8,0,x*-4));
            }else{
                foreach(float x in new[]{-1f,1f})f.Box(s.plate,new Vector3(x*.1f*b,-.1f,.125f*b),new Vector3(.15f*b,.2f,.04f),.02f,new Vector3(10,0,0));
                f.Box(s.plate,new Vector3(0,-.06f,-.125f*b),new Vector3(.3f*b,.2f,.04f),.02f,new Vector3(-6,0,0));
            }
            return f;
        },out var pm),pm);
        for(int side=-1;side<=1;side+=2){
            var thigh=Node(side<0?"ThighL":"ThighR",rig.hips,new Vector3(side*.1f*b,-.02f,0));
            Skin(thigh,K.Cached(k+" thigh",f=>{
                f.Box(s.under,new Vector3(0,-.21f,0),new Vector3(.15f*b,.44f,.16f*b),.05f,Quaternion.identity,1.15f);
                f.Box(s.plate,new Vector3(0,-.43f,.075f),new Vector3(.12f*b,.11f,.05f),.022f);
                if(foe!=Foe.Merc)f.Box(s.plate,new Vector3(0,-.2f,.075f*b),new Vector3(.15f*b,.27f,.04f),.02f);
                else f.Box(K.Leather,new Vector3(.08f,-.15f,0),new Vector3(.04f,.12f,.1f),.015f);
                return f;
            },out var tm),tm);
            var shin=Node("Shin",thigh,new Vector3(0,-Thigh,0));
            Skin(shin,K.Cached(k+" shin",f=>{
                f.Box(s.under,new Vector3(0,-.2f,0),new Vector3(.13f*b,.4f,.14f*b),.045f,Quaternion.identity,1.1f);
                if(foe!=Foe.Merc)f.Box(s.plate,new Vector3(0,-.2f,.07f*b),new Vector3(.13f*b,.3f,.04f),.02f);
                f.Box(s.boots,new Vector3(0,-.41f,.035f),new Vector3(.14f*b,.12f,.26f),.035f);
                f.Box(K.Polymer,new Vector3(0,-.465f,.035f),new Vector3(.15f*b,.03f,.27f),.01f);
                return f;
            },out var sm),sm);
            if(side<0){rig.thighL=thigh;rig.shinL=shin;}else{rig.thighR=thigh;rig.shinR=shin;}
        }
        rig.spine=Node("Spine",rig.hips,new Vector3(0,.07f,0));
        Skin(rig.spine,K.Cached(k+" torso",f=>{
            if(foe==Foe.Merc){
                f.Box(K.Jacket,new Vector3(0,.26f,0),new Vector3(.4f,.5f,.26f),.07f,Quaternion.identity,1.12f);
                f.Box(K.Jacket,new Vector3(0,.52f,-.01f),new Vector3(.3f,.09f,.22f),.04f);
                f.Box(K.Paint,new Vector3(0,.3f,.11f),new Vector3(.34f,.3f,.07f),.03f);
                for(int i=0;i<3;i++)f.Box(K.Leather,new Vector3(-.1f+.1f*i,.19f,.16f),new Vector3(.08f,.1f,.05f),.015f);
                f.Box(K.Suit,new Vector3(0,.3f,-.2f),new Vector3(.3f,.36f,.14f),.04f);
                f.Box(K.Leather,new Vector3(0,.15f,-.2f),new Vector3(.32f,.06f,.16f),.02f);
                f.Tube(K.Gunmetal,new Vector3(.1f,.45f,-.24f),new Vector3(.11f,.88f,-.27f),.006f,.002f,6);
                f.Box(K.Paint,new Vector3(-.25f,.49f,0),new Vector3(.17f,.07f,.21f),.03f,new Vector3(0,0,20));
                f.Limb(K.Leather,new Vector3(-.17f,.5f,.12f),new Vector3(.17f,.05f,.14f),.05f,.02f,.008f);
                f.Box(K.Amber,new Vector3(.12f,.38f,.148f),new Vector3(.03f,.012f,.01f),.004f);
            }else if(foe==Foe.Boarder){
                f.Box(K.Suit,new Vector3(0,.26f,0),new Vector3(.38f,.5f,.24f),.06f);
                f.Box(K.Armour,new Vector3(0,.33f,.05f),new Vector3(.47f,.36f,.25f),.065f,Quaternion.identity,1.08f);
                for(int i=0;i<2;i++)f.Box(K.Armour,new Vector3(0,.07f+.075f*i,.1f),new Vector3(.3f,.06f,.07f),.02f);
                f.Box(K.Armour,new Vector3(0,.3f,-.14f),new Vector3(.42f,.4f,.08f),.03f);
                foreach(float x in new[]{-1f,1f}){
                    f.Box(K.Armour,new Vector3(x*.27f,.47f,0),new Vector3(.2f,.11f,.25f),.045f,new Vector3(0,0,x*-20));
                    f.Box(K.Cyan,new Vector3(x*.12f,.43f,.18f),new Vector3(.06f,.012f,.01f),.004f);
                }
                f.Box(K.Gunmetal,new Vector3(0,.3f,-.2f),new Vector3(.24f,.26f,.08f),.03f);
            }else{
                f.Box(K.Suit,new Vector3(0,.28f,0),new Vector3(.5f,.55f,.32f),.08f);
                f.Box(K.Slate,new Vector3(0,.33f,.07f),new Vector3(.62f,.46f,.33f),.08f,Quaternion.identity,1.1f);
                f.Box(K.Hazard,new Vector3(0,.49f,.24f),new Vector3(.46f,.045f,.02f),.008f);
                foreach(float x in new[]{-1f,1f}){
                    f.Box(K.Slate,new Vector3(x*.38f,.5f,0),new Vector3(.27f,.17f,.36f),.07f,new Vector3(0,0,x*-14));
                    f.Box(K.Hazard,new Vector3(x*.4f,.56f,0),new Vector3(.2f,.02f,.3f),.008f,new Vector3(0,0,x*-14));
                    f.Tube(K.Gunmetal,new Vector3(x*.13f,.08f,-.27f),new Vector3(x*.13f,.62f,-.27f),.095f,.025f,14);
                    f.Tube(K.Red,new Vector3(x*.13f,.5f,-.27f),new Vector3(x*.13f,.52f,-.27f),.1f,.004f,14);
                }
                for(int i=0;i<3;i++)f.Box(K.Slate,new Vector3(0,.04f+.07f*i,.13f),new Vector3(.4f,.06f,.08f),.02f);
            }
            return f;
        },out var tom),tom);
        rig.head=Node("Head",rig.spine,new Vector3(0,.56f*(foe==Foe.Heavy?.96f:1),0));
        glow.Add(Skin(rig.head,K.Cached(k+" head",f=>{
            f.Box(s.under,new Vector3(0,.04f,0),new Vector3(.11f,.1f,.11f),.03f);
            if(foe==Foe.Merc){
                f.Box(K.Paint,new Vector3(0,.175f,-.01f),new Vector3(.25f,.25f,.28f),.1f);
                f.Box(K.Paint,new Vector3(0,.28f,-.03f),new Vector3(.21f,.05f,.22f),.025f);
                f.Box(K.Gunmetal,new Vector3(0,.17f,.118f),new Vector3(.23f,.088f,.05f),.022f);
                f.Box(K.Amber,new Vector3(0,.17f,.134f),new Vector3(.2f,.052f,.03f),.018f);
                f.Box(K.Gunmetal,new Vector3(0,.075f,.11f),new Vector3(.12f,.08f,.07f),.025f);
                foreach(float x in new[]{-1f,1f})f.Tube(K.Gunmetal,new Vector3(x*.05f,.06f,.13f),new Vector3(x*.075f,.04f,.17f),.025f,.006f,10);
                f.Box(K.Gunmetal,new Vector3(.135f,.17f,0),new Vector3(.03f,.08f,.1f),.012f);
            }else if(foe==Foe.Boarder){
                f.Box(K.Armour,new Vector3(0,.18f,-.01f),new Vector3(.26f,.29f,.3f),.09f,Quaternion.identity,.92f);
                f.Box(K.Gunmetal,new Vector3(0,.15f,.115f),new Vector3(.21f,.17f,.08f),.03f);
                f.Box(K.Cyan,new Vector3(0,.185f,.156f),new Vector3(.15f,.014f,.012f),.005f);
                foreach(float x in new[]{-1f,1f})f.Ball(K.Cyan,new Vector3(x*.05f,.15f,.155f),.022f);
                f.Box(K.Armour,new Vector3(0,.335f,-.01f),new Vector3(.04f,.04f,.24f),.015f);
                foreach(float x in new[]{-1f,1f})f.Box(K.Armour,new Vector3(x*.135f,.13f,0),new Vector3(.03f,.14f,.18f),.012f);
            }else{
                f.Box(K.Slate,new Vector3(0,.04f,0),new Vector3(.36f,.1f,.34f),.04f);
                f.Box(K.Slate,new Vector3(0,.15f,0),new Vector3(.3f,.24f,.32f),.09f);
                f.Box(K.Gunmetal,new Vector3(0,.13f,.13f),new Vector3(.22f,.14f,.08f),.03f);
                for(int i=0;i<3;i++)f.Box(K.Red,new Vector3(0,.1f+.03f*i,.17f),new Vector3(.16f,.011f,.01f),.004f);
            }
            return f;
        },out var hm),hm));
        float sh=foe==Foe.Heavy?.3f:.21f*b;
        rig.arms=Node("Arms",rig.spine,new Vector3(0,.46f,0));
        Skin(rig.arms,K.Cached(k+" arms",f=>{
            var R=new Vector3(.07f,-.17f,.34f);var L=new Vector3(-.05f,-.1f,.56f);
            var eR=new Vector3(sh+.01f,-.3f,.12f);var eL=new Vector3(-sh+.01f,-.24f,.3f);
            float t=foe==Foe.Heavy?.15f:.105f*b;
            foreach(var pair in new[]{(new Vector3(sh,0,0),eR,R),(new Vector3(-sh,0,0),eL,L)}){
                f.Limb(s.cloth,pair.Item1,pair.Item2,t,t);
                f.Limb(s.cloth,pair.Item2,pair.Item3,t*.92f,t*.92f,-1,.9f);
                if(foe!=Foe.Merc)f.Limb(s.plate,Vector3.Lerp(pair.Item2,pair.Item3,.25f),Vector3.Lerp(pair.Item2,pair.Item3,.75f),t*1.12f,t*1.12f);
                f.Box(K.Glove,pair.Item3,new Vector3(.08f,.09f,.1f)*(foe==Foe.Heavy?1.25f:1),.03f);
            }
            return f;
        },out var am),am);
        rig.gun=Node("Gun",rig.arms,Vector3.zero);
        Vector3 muzzle;
        if(foe==Foe.Heavy){
            muzzle=new Vector3(.08f,-.18f,1.0f);
            glow.Add(Skin(rig.gun,K.Cached("heavy cannon",f=>{
                f.Box(K.Gunmetal,new Vector3(.08f,-.19f,.45f),new Vector3(.16f,.18f,.5f),.04f);
                for(int i=0;i<3;i++){float a=i*Mathf.PI*2/3;var o=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0)*.04f;
                    f.Tube(K.Steel,new Vector3(.08f,-.18f,.6f)+o,new Vector3(.08f,-.18f,.98f)+o,.022f,.004f,10);}
                f.Tube(K.Gunmetal,new Vector3(.08f,-.18f,.75f),new Vector3(.08f,-.18f,.8f),.08f,.01f,14);
                f.Tube(K.Red,new Vector3(.08f,-.18f,.81f),new Vector3(.08f,-.18f,.825f),.075f,.003f,14);
                f.Box(K.Hazard,new Vector3(.165f,-.19f,.4f),new Vector3(.01f,.06f,.2f),.004f);
                f.Tube(K.Polymer,new Vector3(.0f,-.3f,.3f),new Vector3(-.1f,-.15f,.05f),.025f,.006f,8);
                return f;
            },out var gm),gm));
        }else{
            bool bo=foe==Foe.Boarder;
            muzzle=new Vector3(.07f,-.12f,bo?.93f:.84f);
            glow.Add(Skin(rig.gun,K.Cached(bo?"boarder rifle":"merc carbine",f=>{
                f.Box(K.Gunmetal,new Vector3(.07f,-.14f,.43f),new Vector3(.065f,.11f,bo?.46f:.38f),.02f);
                f.Tube(K.Gunmetal,new Vector3(.07f,-.12f,.6f),new Vector3(.07f,-.12f,bo?.92f:.83f),.022f,.004f,10);
                f.Box(K.Polymer,new Vector3(.07f,-.235f,.46f),new Vector3(.045f,.12f,.07f),.015f,new Vector3(15,0,0));
                f.Box(K.Polymer,new Vector3(.07f,-.13f,.17f),new Vector3(.05f,.09f,.2f),.02f);
                f.Box(K.Gunmetal,new Vector3(.07f,-.065f,.43f),new Vector3(.04f,.04f,.13f),.015f);
                f.Box(bo?K.Cyan:K.Amber,new Vector3(.104f,-.13f,.43f),new Vector3(.004f,.012f,.18f),.002f);
                if(bo)f.Box(K.Armour,new Vector3(.07f,-.17f,.66f),new Vector3(.07f,.07f,.16f),.02f);
                return f;
            },out var gm),gm));
        }
        rig.muzzle=Node("Muzzle",rig.gun,muzzle);
        rig.glow=glow.ToArray();
        return rig;
    }

    static Rig Drone(Rig rig){
        rig.hull=Node("Hull",rig.body,Vector3.zero);
        var r=Skin(rig.hull,K.Cached("drone hull",f=>{
            f.Ball(K.Gunmetal,Vector3.zero,new Vector3(.26f,.23f,.26f),Quaternion.identity,12,20);
            f.Tube(K.Steel,new Vector3(0,-.035f,0),new Vector3(0,.035f,0),.28f,.012f,28);
            f.Tube(K.Polymer,new Vector3(0,0,.17f),new Vector3(0,0,.265f),.105f,.018f,18);
            f.Ball(K.Red,new Vector3(0,0,.262f),new Vector3(.068f,.068f,.022f),Quaternion.identity,8,16);
            foreach(float x in new[]{-1f,1f}){
                f.Box(K.Slate,new Vector3(x*.33f,0,-.03f),new Vector3(.13f,.03f,.24f),.012f,new Vector3(0,0,x*15));
                f.Tube(K.Gunmetal,new Vector3(x*.19f,-.17f,0),new Vector3(x*.19f,-.29f,0),.052f,.012f,12);
                f.Tube(K.Gunmetal,new Vector3(x*.08f,-.05f,.25f),new Vector3(x*.08f,-.05f,.38f),.014f,.003f,8);
            }
            f.Box(K.Hazard,new Vector3(0,.2f,-.06f),new Vector3(.08f,.02f,.14f),.008f);
            f.Tube(K.Gunmetal,new Vector3(.08f,.2f,-.05f),new Vector3(.1f,.42f,-.09f),.006f,.002f,6);
            f.Ball(K.Red,new Vector3(.1f,.43f,-.09f),.014f);
            return f;
        },out var m),m);
        rig.glow=new[]{r};
        rig.muzzle=Node("Muzzle",rig.hull,new Vector3(0,-.05f,.4f));
        return rig;
    }
}
