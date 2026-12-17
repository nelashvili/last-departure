using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using L=Loom;

enum HairStyle{None,Crop,Short,Bun,Ponytail,Bob,Curly}
enum Garb{Jacket,Coat,Flight,Uniform,Scrubs,Hoodie,Thermal,Sweater,Kid}

// What a character looks like. Colours are muted; accent is the one saturated colour per character.
sealed class Persona {
    public string id;public float height=1.75f,girth=1;public bool female,child,hero;
    public Color skin=new Color(.72f,.55f,.43f),hair=new Color(.12f,.09f,.07f),top=new Color(.3f,.32f,.33f),under=new Color(.6f,.6f,.58f),
        legs=new Color(.18f,.19f,.21f),shoes=new Color(.1f,.09f,.08f),accent=new Color(.8f,.45f,.1f),eyes=new Color(.25f,.17f,.1f);
    public HairStyle style=HairStyle.Crop;public Garb garb=Garb.Jacket;
    public bool goggles,cap,headlamp,armour,scarf,backpack,beard,gloves,earrings,boots,collar;
    public float jaw=1,brow=1;
}

// A transform rig of rigid, smoothly modelled parts (pelvis, spine, head, eyes, arms, legs).
sealed class Rig {
    public Persona p;public Transform root,body,pelvis,spine,head,eyes,mouth,upperL,foreL,upperR,foreR,thighL,shinL,thighR,shinR,anchor,handL,handR;
    public Performance face;
    public float scale=1,hipOffset;
    public float hipY,thigh,shin,upper,fore,s,spineY,neckY;
    public readonly List<Renderer> parts=new List<Renderer>();
}

static partial class CastBody {
    static float G(float v,float s){v/=s;return Mathf.Exp(-v*v);}
    static Color32 C(Color c,int k)=>L.Col(c,k);
    static Color Mul(Color a,float f)=>new Color(a.r*f,a.g*f,a.b*f,1);
    static Color Mix(Color a,Color b,float t)=>Color.Lerp(a,b,Mathf.Clamp01(t));

    static Transform Node(string name,Transform parent,Vector3 local){
        var t=new GameObject(name).transform;t.SetParent(parent,false);t.localPosition=local;return t;
    }
    static void Skin(Rig rig,Transform t,Mesh m,Material mat){
        t.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
        var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
        r.shadowCastingMode=ShadowCastingMode.Off;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;
        r.allowOcclusionWhenDynamic=true;
        rig.parts.Add(r);
    }
    public static Vector3 HeadShape(Vector3 d,Persona p,bool sockets=true){
        float x=d.x,y=d.y,z=d.z;var q=d;
        float front=Mathf.SmoothStep(0,1,(z-.2f)/.6f);
        float fem=p.female?1:0,kid=p.child?1:0,ax=Mathf.Abs(x);
        // jaw: narrower towards the chin, with a defined angle below the ears
        if(y<0){
            float j=-y;
            q.x*=JawWidth(j,p)*(1-.14f*Mathf.SmoothStep(0,1,(j-.12f)/.6f));
            q.z*=1-.025f*j;
            q.z+=.13f*front*Mathf.SmoothStep(0,1,(j-.37f)/.56f);
        }
        q.z+=-.07f*Mathf.Clamp01(-z)*Mathf.Clamp01(y+.4f);                  // fuller occiput
        q.y+=.05f*Mathf.Clamp01(y);
        q.x*=1-.05f*front*Mathf.Clamp01(y+.25f);                            // temples
        q.z+=.046f*front*G(ax-.49f,.33f)*G(y+.18f,.38f);
        q.z+=(.07f-.03f*fem)*p.brow*G(x,.42f)*G(y-.19f,.07f)*front*(1-.6f*kid); // brow ridge
        for(int s=-1;s<=1;s+=2){
            if(sockets)q.z-=.15f*G(x-s*.31f,.11f)*G(y-.04f,.07f)*front;       // eye sockets
            float cb=G(x-s*.52f,.16f)*G(y+.1f,.12f);q.x+=s*.035f*cb;q.z+=.045f*cb*front;  // cheekbones
            q.z-=.04f*G(x-s*.42f,.12f)*G(y+.42f,.12f)*front;                 // cheek hollow
            q.z+=.06f*G(x-s*.095f,.05f)*G(y+.36f,.045f)*front;               // nostril wings
            q.z+=.03f*G(x-s*.2f,.07f)*G(y+.6f,.06f)*front;                   // mouth corners/muzzle
        }
        float nb=G(x,.095f+.015f*kid)*front;
        q.z+=nb*((.12f-.025f*fem)*Mathf.SmoothStep(0,1,(.1f-y)/.16f)*Mathf.SmoothStep(0,1,(y+.43f)/.06f)+(.16f-.08f*kid)*G(y+.32f,.07f));
        // Model philtrum and chin separately to keep the lip line readable.
        q.z-=.023f*G(x,.05f)*G(y+.48f,.066f)*front;
        float m=G(x,.2f)*front;
        q.z+=m*(.07f*G(y+.55f,.045f)+.065f*G(y+.69f,.05f)-.03f*G(y+.615f,.014f)+.03f);   // lips
        q.z+=(.11f-.04f*fem)*G(x,.2f)*G(y+.86f,.09f)*front*(1-.5f*kid);    // chin
        q.z-=.04f*G(x,.25f)*G(y+.77f,.04f)*front;                          // chin crease
        return q;
    }
    // half-width of the lower face relative to the cranium, j = 0 (eye line) .. 1 (chin)
    static float JawWidth(float j,Persona p){
        // multiplier on the ellipsoid's own taper: >1 squares the jaw, <1 slims it
        float fem=p.female?1:0,kid=p.child?1:0,sq=Mathf.Clamp01((p.jaw-.8f)*1.5f)*(1-fem*.7f)*(1-kid);
        float bump=Mathf.SmoothStep(0,1,(j-.35f)/.35f)*(1-Mathf.SmoothStep(0,1,(j-.85f)/.15f));
        return 1+(.12f*sq-.05f*fem-.02f)*bump+.12f*Mathf.SmoothStep(0,1,(j-.9f)/.1f);
    }
    static Color32 HeadPaint(Vector3 d,Persona p){
        float x=d.x,y=d.y,z=d.z;float front=Mathf.SmoothStep(0,1,(z-.25f)/.6f);
        var c=CastComplexion.Tint(p,d,p.skin);
        c=Mix(c,new Color(c.r*1.04f,c.g*.86f,c.b*.82f),.5f*G(Mathf.Abs(x)-.45f,.15f)*G(y+.28f,.15f)*front);             // cheeks
        c=Mix(c,new Color(c.r*.78f,c.g*.5f,c.b*.5f),Mathf.Clamp01(G(x,.18f)*G(y+.615f,.07f)*front*1.4f));            // lips
        c=Mix(c,new Color(c.r*.6f,c.g*.42f,c.b*.4f),.8f*G(x,.2f)*G(y+.615f,.014f)*front);                          // mouth line
        for(int s=-1;s<=1;s+=2){
            float cheek=Mathf.Abs(x);
            c=Mix(c,Mul(p.skin,.62f),.54f*G(x-s*.32f,.16f)*G(y+.055f,.066f)*front);
            if(p.id=="ivo" || p.id=="sava" || p.id=="officer"){
                c=Mix(c,Mul(p.skin,.56f),.63f*G(x-s*(.16f-.52f*(y+.36f)),.023f)*G(y+.51f,.16f)*front);
                c=Mix(c,Mul(p.skin,.56f),.63f*G(x-s*.38f,.15f)*G(y+.098f-.34f*(cheek-.34f),.016f)*front);
            }
            c=Mix(c,Mul(p.hair,.9f),Mathf.Clamp01(1.4f*G(x-s*.3f,.13f)*G(y-.2f+.25f*(x-s*.3f)*(x-s*.3f)*4,.035f)*front*(p.child?.6f:1))); // brows
            c=Mix(c,new Color(.06f,.04f,.035f),.85f*G(x-s*.31f,.075f)*G(y-.075f,.022f)*front);                     // upper lash line
            c=Mix(c,Mul(p.skin,.72f),.4f*G(x-s*.31f,.11f)*G(y-.03f,.08f)*front);                                     // lids/sockets
        }
        if(p.beard)c=Mix(c,Mix(p.skin,p.hair,.7f),Mathf.Clamp01((-.3f-y)*5+(Mathf.Abs(x)>.6f&&z>-.2f&&z<.45f&&y<.15f?1:0))*Mathf.Clamp01(z*3+.6f)*(1-.9f*G(x,.17f)*G(y+.615f,.05f)));
        // hairline shadow so the hair shell edge blends
        float line=HairLine(d,p);
        if(p.style!=HairStyle.None&&!p.cap)c=Mix(c,p.hair,Mathf.Clamp01((y-line+.06f)*8));
        return C(c,L.Skin);
    }
    static float HairLine(Vector3 d,Persona p){
        float f=p.style==HairStyle.Short||p.style==HairStyle.Bob?.36f:.40f,back=p.style==HairStyle.Bob?-.7f:-.58f;
        float line=Mathf.Lerp(back,f,Mathf.SmoothStep(0,1,(d.z+.55f)/1.35f));
        if(p.style!=HairStyle.Crop&&p.style!=HairStyle.None)line-=.12f*Mathf.Clamp01((Mathf.Abs(d.x)-.2f)*3)*Mathf.Clamp01(d.z*2);
        if(Mathf.Abs(d.x)>.6f&&d.z>-.35f&&d.z<.5f)line=Mathf.Max(line,p.style==HairStyle.Bob?-.55f:.08f); // above the ears
        return line;
    }

    public static Rig Build(Persona p,Transform parent,Material mat){
        var rig=new Rig{p=p};
        float H=p.height,s=H/1.75f,g=p.girth;bool hero=p.hero,kid=p.child;float fem=p.female?1:0;
        rig.s=s;CastKit.SegLen=hero?.075f:.11f;
        rig.root=Node(p.id,parent,Vector3.zero);
        rig.body=Node("Body",rig.root,Vector3.zero);
        float hipY=(kid?.49f:.515f)*H,ankle=.05f*H;
        float thigh=(hipY-ankle)*.5f+.012f*s,shin=hipY-ankle-thigh;
        float shoulderY=(kid?.80f:.818f)*H,spineY=hipY+.06f*s;
        float T=shoulderY+.035f*s-spineY;
        float sh=(p.female?.172f:.196f)*s*(kid?.92f:1)*Mathf.Lerp(1,g,.6f);
        float upper=.178f*H,fore=.152f*H;
        float headH=(kid?.17f:.128f)*H*(kid?.98f:1);
        rig.hipY=hipY;rig.thigh=thigh;rig.shin=shin;rig.upper=upper;rig.fore=fore;rig.spineY=spineY;
        int sides=hero?16:12,lsides=hero?10:7,cap=hero?3:2;float sl=p.garb==Garb.Coat||p.garb==Garb.Flight||p.garb==Garb.Jacket||p.garb==Garb.Hoodie||p.garb==Garb.Kid?1.1f:1;
        string k=p.id+"/";
        var top=C(p.top,p.garb==Garb.Thermal||p.garb==Garb.Coat?L.Cloth:p.garb==Garb.Flight?L.Leather:L.Cloth);
        var under=C(p.under,L.Cloth);var legs=C(p.legs,L.Cloth);var skin=C(p.skin,L.Skin);
        var shoes=C(p.shoes,L.Leather);var accent=C(p.accent,L.Paint);var hairC=C(p.hair,L.Hair);
        var dark=C(Mul(p.top,.55f),L.Leather);

        // ---------- pelvis: trousers seat, belt, coat skirt ----------
        rig.pelvis=Node("Pelvis",rig.body,new Vector3(0,hipY,0));
        Skin(rig,rig.pelvis,CastKit.Cached(k+"pelvis",l=>{
            float wx=(.142f-.012f*fem)*s*g,hx=(.15f+.016f*fem)*s*g;
            var r=new List<L.Ring>{
                new L.Ring(new Vector3(0,.10f*s,0),0,0,legs),
                new L.Ring(new Vector3(0,.10f*s,0),wx*.96f,.097f*s*g,legs,1.2f),
                new L.Ring(new Vector3(0,.03f*s,-.005f),hx,.108f*s*g,legs,1.2f),
                new L.Ring(new Vector3(0,-.04f*s,-.01f),hx*.98f,.106f*s*g,legs,1.2f),
                new L.Ring(new Vector3(0,-.10f*s,0),hx*.8f,.09f*s*g,legs,1.1f),
                new L.Ring(new Vector3(0,-.13f*s,.01f),0,0,legs)};
            l.Loft(r,sides);
            if(false)
                l.Band(new Vector3(0,.075f*s,0),Quaternion.identity,wx*.97f,.098f*s*g,.008f,.035f*s,sides,C(Mix(p.shoes,p.legs,.3f),L.Leather));
            if(p.garb==Garb.Uniform){
                l.Block(new Vector3(0,.075f*s,.105f*s*g),new Vector3(.05f,.035f,.012f)*s,Quaternion.identity,C(p.accent,L.Metal),.3f,4,8);
                l.Block(new Vector3(.15f*s*g,.0f,.03f),new Vector3(.04f,.13f,.09f)*s,Quaternion.Euler(0,0,-6),C(new Color(.06f,.06f,.065f),L.Leather),.3f,6,8);
            }
        }),mat);
        if(p.garb==Garb.Coat){ // long coat skirt from waist to below the knee, slightly flared and open at the front
            var skirt=Node("Coat",rig.pelvis,Vector3.zero);
            Skin(rig,skirt,CastKit.Cached(k+"coat",l=>{
                float L0=hipY*.62f;var r=new List<L.Ring>();
                r.Add(new L.Ring(new Vector3(0,-.005f*s,0),0,0,top));for(int i=0;i<=5;i++){float f=i/5f;r.Add(new L.Ring(new Vector3(0,-.005f*s-f*L0,-.01f*f),(.19f+.022f*fem+.06f*f)*s*g,(.134f+.045f*f)*s*g,top,1.15f));}
                l.Loft(r,sides,(ri,u)=>(u<.03f||u>.97f)&&ri>2?C(Mul(p.top,.6f),L.Cloth):top);
                l.Band(new Vector3(0,.06f*s,0),Quaternion.identity,(.146f-.016f*fem)*s*g*1.03f,.104f*s*g*1.03f,.008f,.045f*s,sides,accent);
            }),mat);
        }

        // ---------- legs ----------
        float hipX=(.085f+.008f*fem)*s*g;
        for(int side=-1;side<=1;side+=2){
            var th=Node(side<0?"ThighL":"ThighR",rig.pelvis,new Vector3(side*hipX,-.02f*s,0));
            Skin(rig,th,CastKit.Cached(k+"thigh",l=>{
                l.Limb(new Vector3(0,.04f*s,0),new Vector3(0,-thigh,0),(.09f+.006f*fem)*s*g,.064f*s*g,legs,lsides,.95f,cap,f=>1+.04f*Mathf.Sin(f*Mathf.PI));
            }),mat);
            var sn=Node("Shin",th,new Vector3(0,-thigh,0));
            Skin(rig,sn,CastKit.Cached(k+"shin",l=>{
                l.Limb(new Vector3(0,.03f*s,0),new Vector3(0,-shin+.04f*s,0),.062f*s*g,.05f*s*g,legs,lsides,1,cap,f=>1+.05f*Mathf.Sin(Mathf.Clamp01(f*1.4f)*Mathf.PI)*(f<.75f?1:0));
                if(p.boots)l.Limb(new Vector3(0,-shin*.55f,0),new Vector3(0,-shin+.02f*s,0),.05f*s*g,.047f*s*g,shoes,lsides);
                l.Block(new Vector3(0,-shin-ankle*.35f,.045f*s),new Vector3(.098f,ankle*1.25f,.265f)*s,Quaternion.Euler(-3,0,0),shoes,.32f,hero?6:4,hero?10:8,.8f);
                l.Block(new Vector3(0,-shin-ankle+.012f*s,.045f*s),new Vector3(.104f,.026f,.272f)*s,Quaternion.identity,C(new Color(.05f,.05f,.05f),L.Leather),.25f,hero?4:3,hero?10:8);
            }),mat);
            if(side<0){rig.thighL=th;rig.shinL=sn;}else{rig.thighR=th;rig.shinR=sn;}
        }

        // ---------- torso: lofted jacket/shirt, neck, collar, layers ----------
        rig.spine=Node("Spine",rig.pelvis,new Vector3(0,.06f*s,0));
        float neckH=.042f*s;rig.neckY=T+neckH*.55f;
        Skin(rig,rig.spine,CastKit.Cached(k+"torso",l=>{
            float hem=p.garb==Garb.Jacket||p.garb==Garb.Flight||p.garb==Garb.Hoodie||p.garb==Garb.Uniform||p.garb==Garb.Kid?-.13f*s:-.075f*s;
            float bust=fem*(kid?0:1);
            var r=new List<L.Ring>{
                new L.Ring(new Vector3(0,hem,0),0,0,top),
                new L.Ring(new Vector3(0,hem,0),(.184f+.022f*fem)*s*g,.13f*s*g,top,1.25f),
                new L.Ring(new Vector3(0,.0f,0),(.146f-.016f*fem)*s*g,.102f*s*g,top,1.25f),
                new L.Ring(new Vector3(0,.25f*T,.004f),(.152f-.016f*fem)*s*g,(.106f)*s*g,top,1.25f),
                new L.Ring(new Vector3(0,.52f*T,.012f+.012f*bust),(.168f-.02f*fem)*s*g,(.116f+.012f*bust)*s*g,top,1.3f),
                new L.Ring(new Vector3(0,.75f*T,.008f),(.178f-.02f*fem)*s*g,.108f*s*g,top,1.45f),
                new L.Ring(new Vector3(0,.9f*T,-.004f),sh+.012f*s,.095f*s*g,top,1.7f),
                new L.Ring(new Vector3(0,.975f*T,-.008f),sh*.62f,.075f*s,top,1.4f),
                new L.Ring(new Vector3(0,T,-.006f),.068f*s,.062f*s,top),
                new L.Ring(new Vector3(0,T+.004f,-.006f),0,0,top)};
            // garment paint: open fronts, zips, quilting
            l.Loft(r,hero?sides+4:sides+2,(ri,u)=>{
                float fu=Mathf.Min(u,1-u); // 0 = centre front
                switch(p.garb){
                    case Garb.Jacket:return ri>=2&&ri<=7&&fu<.055f?under:ri==1?C(Mul(p.top,.8f),L.Cloth):top;
                    case Garb.Coat:return ri>=5&&fu<.05f?under:top;
                    case Garb.Scrubs:return ri>=6&&fu<.06f?skin:top;
                    case Garb.Flight:return ri==1?C(Mul(p.top,.62f),L.Cloth):ri>=3&&fu<.012f?C(new Color(.5f,.48f,.42f),L.Metal):top;
                    case Garb.Uniform:return top;
                    case Garb.Thermal:return (ri%2==0)?C(Mul(p.top,.86f),L.Cloth):top;
                    case Garb.Hoodie:return top;
                    default:return top;
                }
            });
            // neck
            l.Limb(new Vector3(0,T-.05f*s,.0f),new Vector3(0,T+neckH+.02f*s,.012f*s),(.056f-.008f*fem)*s,(.052f-.008f*fem)*s,skin,lsides,.95f,2);
            // collars
            if(p.garb==Garb.Coat||p.collar)l.Band(new Vector3(0,T+.025f*s,-.004f),Quaternion.Euler(-8,0,0),.062f*s,.058f*s,.012f*s,.07f*s,sides,top);
            else if(p.garb==Garb.Flight)l.Band(new Vector3(0,T-.005f*s,-.01f),Quaternion.Euler(-14,0,0),.07f*s,.064f*s,.016f*s,.04f*s,sides,C(new Color(.55f,.47f,.36f),L.Cloth));
            else if(p.garb==Garb.Jacket||p.garb==Garb.Uniform)l.Band(new Vector3(0,T+.005f*s,-.008f),Quaternion.Euler(-12,0,0),.068f*s,.064f*s,.012f*s,.045f*s,sides,p.garb==Garb.Uniform?top:C(Mul(p.top,.85f),L.Cloth));
            else if(p.garb==Garb.Hoodie||p.garb==Garb.Kid){ // hood bunched behind the neck
                l.Shell(new Vector3(0,T+.0f,-.075f*s),new Vector3(.12f,.07f,.06f)*s,Quaternion.Euler(20,0,0),6,10,C(Mul(p.top,.9f),L.Cloth));
                if(p.garb==Garb.Hoodie)l.Block(new Vector3(0,.22f*T,.1f*s*g),new Vector3(.17f,.09f,.02f)*s,Quaternion.Euler(-4,0,0),C(Mul(p.top,.85f),L.Cloth),.3f,4,8);
            }
            if(p.scarf)l.Band(new Vector3(0,T+.01f*s,0),Quaternion.Euler(-10,0,0),.064f*s,.06f*s,.03f*s,.06f*s,sides,C(p.accent,L.Cloth));
            if(bust>0)for(int sd=-1;sd<=1;sd+=2)l.Shell(new Vector3(sd*.056f*s,.53f*T,.07f*s*g),new Vector3(.058f,.055f,.05f)*s,Quaternion.identity,6,10,top);
            // layers per garb
            if(p.garb==Garb.Jacket){
                for(int sd=-1;sd<=1;sd+=2){
                    l.Block(new Vector3(sd*.085f*s,.62f*T,.115f*s*g),new Vector3(.07f,.07f,.02f)*s,Quaternion.Euler(-6,0,0),C(Mul(p.top,.82f),L.Cloth),.3f,4,8);
                    l.Block(new Vector3(sd*.06f*s,.88f*T,.09f*s),new Vector3(.05f,.12f,.012f)*s,Quaternion.Euler(-30,sd*-20,sd*25),C(Mul(p.top,.9f),L.Cloth),.3f,4,6); // lapel
                }
            }
            if(p.garb==Garb.Uniform)l.Band(new Vector3(0,-.02f*s,0),Quaternion.identity,.15f*s*g,.106f*s*g,.008f,.04f*s,sides,C(new Color(.07f,.07f,.08f),L.Leather));
            if(p.garb==Garb.Uniform)l.Block(new Vector3(.045f*s,.47f*T,.112f*s*g),new Vector3(.01f,.62f*T,.008f*s),Quaternion.Euler(-4,0,0),accent,.3f,4,6);
            if(p.garb==Garb.Uniform)for(int sd=-1;sd<=1;sd+=2){
                l.Block(new Vector3(sd*(sh-.03f*s),.93f*T,-.004f),new Vector3(.08f,.014f,.05f)*s,Quaternion.Euler(0,0,sd*-12),accent,.3f,4,8);
                if(sd<0)l.Block(new Vector3(-.08f*s,.66f*T,.118f*s*g),new Vector3(.035f,.04f,.008f)*s,Quaternion.Euler(-8,0,0),C(new Color(.75f,.6f,.3f),L.Metal),.3f,4,6);
            }
            if(p.armour){ // chest plate and back plate over scrubs
                var plate=C(p.id=="ryn"?p.top:new Color(.33f,.36f,.37f),L.Paint);
                l.Block(new Vector3(0,.58f*T,.098f*s*g),new Vector3(.27f,.26f,.06f)*s,Quaternion.Euler(-5,0,0),plate,.28f,6,10,.92f);
                l.Block(new Vector3(0,.58f*T,-.098f*s*g),new Vector3(.28f,.3f,.05f)*s,Quaternion.Euler(4,0,0),plate,.3f,6,10);
                l.Block(new Vector3(0,.66f*T,.132f*s*g),new Vector3(.07f,.022f,.01f)*s,Quaternion.identity,C(p.accent,L.Paint),.3f,4,6);
                l.Block(new Vector3(0,.66f*T,.132f*s*g),new Vector3(.022f,.07f,.01f)*s,Quaternion.identity,C(p.accent,L.Paint),.3f,4,6);
                for(int sd=-1;sd<=1;sd+=2)l.Block(new Vector3(sd*.1f*s,.3f*T,.1f*s),new Vector3(.06f,.07f,.035f)*s,Quaternion.identity,C(new Color(.2f,.21f,.2f),L.Leather),.3f,4,8);
            }
            // A continuous shoulder yoke blends the sleeve heads into the collar.
            for(int sd=-1;sd<=1;sd+=2)
                l.Shell(new Vector3(sd*sh*.65f,.884f*T,-.004f),new Vector3(sh*.665f,.052f*s,.086f*s*g),Quaternion.Euler(0,0,-sd*10),9,16,top);
            if(hero)Tailoring(l,p,s,T,sh);
            if(p.backpack){
                var bag=C(new Color(.24f,.25f,.2f),L.Cloth);
                l.Block(new Vector3(0,.5f*T,-.17f*s*g),new Vector3(.27f,.36f,.14f)*s,Quaternion.Euler(6,0,0),bag,.32f,6,10);
                l.Block(new Vector3(0,.38f*T,-.25f*s*g),new Vector3(.2f,.14f,.05f)*s,Quaternion.Euler(6,0,0),C(new Color(.2f,.2f,.18f),L.Cloth),.3f,4,8);
                for(int sd=-1;sd<=1;sd+=2)l.Limb(new Vector3(sd*.09f*s,.93f*T,.02f),new Vector3(sd*.1f*s,.35f*T,.11f*s*g),.012f*s,.012f*s,C(new Color(.12f,.12f,.11f),L.Leather),6,.4f,1);
            }
        }),mat);

        // ---------- head ----------
        float ry=headH*.5f*1.0f,rx=ry*(kid?.82f:.79f-.02f*fem),rz=ry*(kid?.92f:.9f);
        rig.head=Node("Head",rig.spine,new Vector3(0,T+neckH,.012f*s));
        var hc=new Vector3(0,ry*.82f,.018f*s);
        Skin(rig,rig.head,CastKit.Cached(k+"head",l=>{
            int rings=hero?104:30,hs=hero?144:36;
            l.WarpT0=.64f;l.WarpK=hero?.55f:.35f;l.WarpPhiK=hero?.6f:.4f;
            l.Shell(hc,new Vector3(rx,ry,rz),Quaternion.identity,rings,hs,skin,d=>HeadShape(d,p),d=>HeadPaint(d,p));
            l.WarpK=0;l.WarpPhiK=0;
            for(int sd=-1;sd<=1;sd+=2){
                l.Shell(hc+new Vector3(sd*rx*.9f,-.03f*ry,-.06f*rz),new Vector3(.014f,.031f,.02f)*s*(kid?.9f:1),Quaternion.Euler(0,sd*-20,sd*-8),hero?6:4,hero?10:6,skin);
                if(p.earrings)l.Ball(hc+new Vector3(sd*rx*1.0f,-.42f*ry,-.04f*rz),.006f*s,4,6,C(new Color(.85f,.68f,.35f),L.Metal));
            }
            // hair
            if(p.style!=HairStyle.None){
                float thick=p.style==HairStyle.Crop?.045f:p.style==HairStyle.Curly?.12f:p.style==HairStyle.Bob?.1f:.08f;
                if(p.cap)thick=.04f;
                l.WarpT0=.3f;l.WarpK=.0f;
                l.Shell(hc,new Vector3(rx,ry,rz)*(1+thick),Quaternion.identity,hero?20:11,hero?24:13,hairC,
                    d=>{var q=HeadShape(d,p);if(p.style==HairStyle.Curly)q*=1+.035f*Mathf.Sin(d.x*23)*Mathf.Sin(d.y*19+d.z*17);
                        if(p.style==HairStyle.Bob&&d.y<.2f)q.x*=1+.08f*Mathf.Clamp01(.2f-d.y);
                        if(d.z>.3f&&d.y>.25f)q.z*=1-.03f*(1-d.y);if(p.style!=HairStyle.Crop)q*=1+.04f*Mathf.Clamp01(d.y)*(1+.5f*d.x); return q;},
                    null,d=>d.y>HairLine(d,p)-.02f&&!(p.cap&&d.y>.25f));
                if(p.style==HairStyle.Bun)l.Shell(hc+new Vector3(0,.55f*ry,-.82f*rz),new Vector3(.05f,.045f,.045f)*s,Quaternion.Euler(30,0,0),hero?8:5,hero?12:8,hairC);
                if(p.style==HairStyle.Ponytail){
                    l.Band(hc+new Vector3(0,.25f*ry,-.98f*rz),Quaternion.Euler(-60,0,0),.018f*s,.018f*s,.006f*s,.016f*s,8,accent);
                    var tail=new List<L.Ring>();
                    for(int i=0;i<=6;i++){float f=i/6f;var c0=hc+new Vector3(0,.25f*ry-f*.2f*s,-.99f*rz-.05f*s*Mathf.Sin(f*2.2f));
                        float rr=(.024f+.012f*Mathf.Sin(f*Mathf.PI*.9f))*s*(i==6?.2f:1);tail.Add(new L.Ring(c0,rr,rr*.8f,hairC){q=Quaternion.Euler(-12+f*14,0,0)});}
                    tail.Insert(0,new L.Ring(tail[0].c,0,0,hairC));
                    l.Loft(tail,8);
                }
            }
            if(hero)HairAndFeatures(l,p,hc,rx,ry,rz,s);
            if(p.cap){ // peaked uniform cap
                var cc=C(p.top,L.Cloth);
                var crown=new List<Vector2>{new Vector2(0,ry*.62f),new Vector2(rx*1.08f,ry*.62f),new Vector2(rx*1.12f,ry*.86f),new Vector2(rx*1.2f,ry*1.1f),new Vector2(rx*1.05f,ry*1.16f),new Vector2(0,ry*1.17f)};
                l.Lathe(hc+new Vector3(0,-.02f*s,-.01f),Quaternion.Euler(-4,0,0),crown,hero?20:12,cc,1.1f);
                l.Band(hc+new Vector3(0,ry*.7f-.02f*s,-.01f),Quaternion.Euler(-4,0,0),rx*1.08f,rz*1.1f*1.06f,.004f,.035f*s,hero?20:12,C(new Color(.08f,.08f,.09f),L.Leather));
                l.Band(hc+new Vector3(0,ry*.76f-.02f*s,-.006f),Quaternion.Euler(-4,0,0),rx*1.085f,rz*1.115f,.005f,.012f*s,hero?20:12,accent);
                l.Block(hc+new Vector3(0,ry*.6f,rz*1.05f),new Vector3(rx*1.6f,.012f*s,.07f*s),Quaternion.Euler(14,0,0),C(new Color(.05f,.05f,.06f),L.Metal),.3f,4,12);
                l.Block(hc+new Vector3(0,ry*.86f,rz*1.04f),new Vector3(.03f,.032f,.008f)*s,Quaternion.Euler(-10,0,0),C(new Color(.8f,.65f,.3f),L.Metal),.3f,4,6);
            }
            if(p.goggles){ // pushed up on the forehead
                var strap=C(new Color(.16f,.12f,.08f),L.Leather);
                l.Band(hc+new Vector3(0,ry*.5f,-.02f*s),Quaternion.Euler(-18,0,0),rx*1.08f,rz*1.04f,.004f,.022f*s,hero?22:12,strap);
                for(int sd=-1;sd<=1;sd+=2){
                    var at=hc+new Vector3(sd*.037f*s,ry*.68f,rz*.94f);var dir=Quaternion.Euler(61,sd*12,0);
                    l.Lathe(at,dir,new List<Vector2>{new Vector2(0,-.01f*s),new Vector2(.019f*s,-.01f*s),new Vector2(.029f*s,.004f*s),new Vector2(.018f*s,.016f*s),new Vector2(.015f*s,.018f*s),new Vector2(0,.018f*s)},12,C(new Color(.52f,.4f,.24f),L.Metal));
                    l.Shell(at+dir*new Vector3(0,.019f*s,0),new Vector3(.018f,.003f,.018f)*s,dir,4,12,C(new Color(.15f,.19f,.21f),L.Gloss));
                }
            }
            if(p.headlamp){
                var strap=C(new Color(.1f,.1f,.11f),L.Leather);
                l.Band(hc+new Vector3(0,ry*.42f,0),Quaternion.Euler(-12,0,0),rx*1.07f,rz*1.04f,.004f,.02f*s,hero?22:12,strap);
                var at=hc+new Vector3(0,ry*.52f,rz*1.0f);
                l.Block(at,new Vector3(.045f,.03f,.03f)*s,Quaternion.Euler(-12,0,0),C(new Color(.2f,.22f,.22f),L.Paint),.3f,4,8);
                l.Shell(at+new Vector3(0,.002f,.016f*s),new Vector3(.013f,.011f,.005f)*s,Quaternion.Euler(-12,0,0),4,10,C(new Color(1,.95f,.85f),L.Glow));
            }
        }),mat);
        rig.anchor=Node("Anchor",rig.head,hc+new Vector3(0,.0f,rz*.6f));
        if(hero){
            var d=new Vector3(0,-.615f,Mathf.Sqrt(1-.615f*.615f));
            var mid=hc+Vector3.Scale(HeadShape(d,p),new Vector3(rx,ry,rz));
            rig.mouth=Node("Speech",rig.head,mid+Vector3.forward*.008f*s);
            Skin(rig,rig.mouth,CastKit.Cached(k+"mouth",l=>{
                l.Ball(Vector3.zero,new Vector3(.02f,.001f,.004f)*s,Quaternion.identity,8,18,C(new Color(.22f,.08f,.076f),L.Skin));
            }),mat);
        }
        // eyes (separate so they can blink)
        rig.eyes=Node("Eyes",rig.head,hc+new Vector3(0,.03f*ry,0));
        Skin(rig,rig.eyes,CastKit.Cached(k+"eyes",l=>{
            var lidC=C(Mul(p.skin,.92f),L.Skin);var lash=C(new Color(.05f,.035f,.03f),L.Hair);
            for(int sd=-1;sd<=1;sd+=2){
                var d=new Vector3(sd*.31f,.04f,1).normalized;var surf=Vector3.Scale(HeadShape(d,p,false),new Vector3(rx,ry,rz));
                float er=.0135f*s*(kid?1.1f:1);
                var c0=surf-new Vector3(0,.03f*ry,0)-new Vector3(sd*.0015f*s,0,er-(hero?.001f:0)*s);
                var look=Quaternion.Euler(0,sd*-3,0);
                l.Shell(c0,new Vector3(1.13f,.76f,1)*er,look,hero?18:10,hero?28:14,C(Color.white,L.Gloss),null,dd=>{
                    float z=dd.z;return z>.969f?C(new Color(.015f,.015f,.015f),L.Gloss):z>.856f?C(Mul(p.eyes,1.28f),L.Gloss):C(new Color(.66f,.6f,.53f),L.Gloss);});
                if(hero)l.Ball(c0+look*new Vector3(-.15f,.14f,.975f)*er,.00112f*s,4,6,C(new Color(.89f,.91f,.91f),L.Paint));
                // upper lid with a lash line, small lower lid: gives the almond shape
                l.Shell(c0,Vector3.one*er*1.13f,Quaternion.Euler(-3,sd*-6,sd*-6),hero?16:9,hero?22:14,lidC,null,dd=>dd.y<.28f?lash:lidC,dd=>dd.y>.175f&&dd.z>-.5f);
                l.Shell(c0,Vector3.one*er*1.1f,Quaternion.Euler(3,0,0),hero?14:8,hero?20:12,lidC,null,dd=>dd.y>-.47f?C(Mul(p.skin,.8f),L.Skin):lidC,dd=>dd.y<-.31f&&dd.z>-.5f);
            }
        }),mat);
        // eyebrows and beard follow the head (not the blink)
        Skin(rig,Node("Brows",rig.head,Vector3.zero),CastKit.Cached(k+"brows",l=>{
            var bc=C(Mul(p.hair,p.id=="sava"?.42f:.85f),L.Hair);
            for(int sd=-1;sd<=1;sd+=2){
                var rings=new List<L.Ring>();
                for(int i=0;i<=5;i++){float f=i/5f;float bx=sd*(.12f+.34f*f),by=.2f+.05f*Mathf.Sin(Mathf.PI*f*.85f)-.02f*f;
                    var d=new Vector3(bx,by,Mathf.Sqrt(Mathf.Max(.05f,1-bx*bx-by*by))).normalized;
                    var pnt=hc+Vector3.Scale(HeadShape(d,p),new Vector3(rx,ry,rz));var nrm=Vector3.Scale(d,new Vector3(1/rx,1/ry,1/rz)).normalized;
                    float th=(kid?.0035f:p.female?.004f:.0055f)*s*p.brow*Mathf.Lerp(1.15f,.55f,f)*(i==0||i==5?.4f:1);
                    rings.Add(new L.Ring(pnt+nrm*.0012f,th*1.1f,th*.35f,bc){q=Quaternion.LookRotation(nrm,Vector3.up)*Quaternion.Euler(90,0,0)*Quaternion.Euler(0,0,0)});}
                // orient rings along the arc
                for(int i=0;i<rings.Count;i++){var a=rings[Mathf.Max(0,i-1)].c;var b=rings[Mathf.Min(rings.Count-1,i+1)].c;var r=rings[i];var nrm=(r.c-hc).normalized;
                    r.q=Quaternion.LookRotation(nrm,(b-a).normalized)*Quaternion.Euler(90,0,0);rings[i]=r;}
                rings.Insert(0,new L.Ring(rings[0].c,0,0,bc){q=rings[0].q});rings.Add(new L.Ring(rings[rings.Count-1].c,0,0,bc){q=rings[rings.Count-1].q});
                l.Loft(rings,6);
            }
            if(p.beard){
                var bh=C(Mix(p.hair,p.skin,.15f),L.Hair);
                l.Shell(hc,new Vector3(rx,ry,rz)*1.02f,Quaternion.identity,hero?28:14,hero?32:16,bh,d=>{var q=HeadShape(d,p);q.z+=.03f*Mathf.Clamp01(-d.y-.6f)*Mathf.Clamp01(d.z);return q;},null,
                    d=>d.y<-.52f&&d.z>-.15f&&!(Mathf.Abs(d.x)<.26f&&d.y>-.76f&&d.z>.5f));
            }
        }),mat);

        // ---------- arms and hands ----------
        for(int side=-1;side<=1;side+=2){
            var ua=Node(side<0?"UpperL":"UpperR",rig.spine,new Vector3(side*sh,.885f*T,-.006f));
            bool rolled=p.garb==Garb.Scrubs;
            Skin(rig,ua,CastKit.Cached(k+"upper"+side,l=>{
                l.Shell(new Vector3(side*-.004f,-.012f*s,0),new Vector3(.062f,.051f,.065f)*s*g,Quaternion.identity,hero?8:5,hero?12:8,top);
                if(rolled){
                    l.Limb(Vector3.zero,new Vector3(0,-upper*.45f,0),.05f*s*g,.047f*s*g,top,lsides);
                    l.Limb(new Vector3(0,-upper*.4f,0),new Vector3(0,-upper,0),.04f*s*g,.034f*s*g,skin,lsides);
                }else l.Limb(Vector3.zero,new Vector3(0,-upper,0),(.057f-.007f*fem)*s*g*sl,(.049f-.005f*fem)*s*g*sl,top,lsides,1,cap,f=>1+.05f*Mathf.Sin(f*Mathf.PI));
                if(p.armour)l.Shell(new Vector3(side*.012f,.0f,0),new Vector3(.068f,.05f,.066f)*s,Quaternion.Euler(0,0,side*-18),5,10,C(new Color(.33f,.36f,.37f),L.Paint));
                if(p.garb==Garb.Flight&&side<0)l.Block(new Vector3(side*.044f*s,-.07f*s,0),new Vector3(.01f,.05f,.05f)*s,Quaternion.identity,accent,.3f,4,8);
                if(p.garb==Garb.Thermal&&side>0)l.Block(new Vector3(side*.045f*s,-.08f*s,0),new Vector3(.01f,.045f,.06f)*s,Quaternion.identity,accent,.3f,4,8);
            }),mat);
            var fa=Node("Fore",ua,new Vector3(0,-upper,0));
            Skin(rig,fa,CastKit.Cached(k+"fore"+side,l=>{
                var sleeve=rolled||p.garb==Garb.Kid&&false?skin:top;
                l.Limb(new Vector3(0,.012f*s,0),new Vector3(0,-fore+.02f*s,0),(.048f-.006f*fem)*s*g*sl,(.037f-.004f*fem)*s*g*sl,sleeve,lsides,.92f,2,f=>1+.06f*Mathf.Sin(Mathf.Clamp01(f*1.6f)*Mathf.PI)*(f<.6f?1:0));
                if(p.garb==Garb.Flight||p.garb==Garb.Hoodie||p.garb==Garb.Kid||p.garb==Garb.Thermal)l.Band(new Vector3(0,-fore+.035f*s,0),Quaternion.identity,.03f*s*g,.028f*s*g,.006f*s,.04f*s,lsides,C(Mul(p.top,.7f),L.Cloth));
                // wrist + hand. Palm faces the body (+x for the left hand)
                float inward=-side;var glove=p.gloves?C(new Color(.15f,.12f,.09f),L.Leather):skin;
                l.Limb(new Vector3(0,-fore+.03f*s,0),new Vector3(0,-fore-.01f*s,0),.026f*s,.024f*s,skin,8,.8f,1);
                float hy=-fore-.012f*s;
                l.Block(new Vector3(0,hy-.042f*s,.004f),new Vector3(.03f,.085f,.078f)*s,Quaternion.Euler(0,0,inward*4),glove,.38f,hero?6:4,hero?10:6);
                if(hero){
                    for(int f=0;f<4;f++){
                        float z=(-.026f+f*.0175f)*s,len=(f==0||f==3?.062f:.074f)*s*(f==0?.88f:1);
                        var a=new Vector3(inward*.002f,hy-.083f*s,z);var mid=a+new Vector3(inward*.006f,-len*.55f,0);var b=mid+new Vector3(inward*.016f,-len*.42f,0);
                        var fc=p.gloves&&p.garb!=Garb.Jacket?glove:skin;
                        var knuckle=Vector3.Lerp(mid,b,.57f);
                        b.x+=inward*.007f*s;
                        l.Limb(a,mid,.0094f*s,.0086f*s,fc,7,.94f,2);
                        l.Limb(mid,knuckle,.0086f*s,.0079f*s,fc,7,.94f,2);
                        l.Limb(knuckle,b,.0079f*s,.0069f*s,fc,7,.94f,2);
                    }
                    l.Limb(new Vector3(inward*.01f,hy-.025f*s,.03f*s),new Vector3(inward*.026f,hy-.068f*s,.04f*s),.011f*s,.0085f*s,p.gloves&&p.garb!=Garb.Jacket?glove:skin,5,.9f,1);
                }else{
                    l.Block(new Vector3(inward*.006f,hy-.1f*s,.002f),new Vector3(.024f,.06f,.07f)*s,Quaternion.Euler(0,0,inward*-12),glove,.4f,4,6);
                    l.Limb(new Vector3(inward*.01f,hy-.025f*s,.03f*s),new Vector3(inward*.024f,hy-.065f*s,.038f*s),.011f*s,.009f*s,glove,5,.9f,1);
                }
            }),mat);
            var hand=Node("Hand",fa,new Vector3(0,-fore-.07f*s,0));
            if(side<0){rig.upperL=ua;rig.foreL=fa;rig.handL=hand;}else{rig.upperR=ua;rig.foreR=fa;rig.handR=hand;}
        }
        return rig;
    }

    // Two soft ellipsoids that cast the character's shadow (ShadowsOnly), as the combat bodies do.
    public static void ShadowProxy(Rig rig){
        var m=CastKit.Cached("shadow proxy",l=>l.Ball(Vector3.zero,1,6,10,L.Col(Color.gray,1)));
        void Add(Transform parent,Vector3 local,Vector3 radii){
            var t=Node("Shadow proxy",parent,local);t.localScale=radii;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
            var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterial=CastKit.Figure;
            r.shadowCastingMode=ShadowCastingMode.ShadowsOnly;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;
        }
        float s=rig.s;
        Add(rig.pelvis,new Vector3(0,-rig.hipY*.45f,0),new Vector3(.17f*s,rig.hipY*.5f,.12f*s));
        Add(rig.spine,new Vector3(0,.28f*s,0),new Vector3(.22f*s,.4f*s,.13f*s));
        Add(rig.head,new Vector3(0,.1f*s,.01f),new Vector3(.09f,.12f,.1f)*s);
    }
}
