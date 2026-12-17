using UnityEngine;
using UnityEngine.Rendering;
using L=Loom;

// Procedural set dressing for the cast: luggage, the salvage stall and its junk, holo emitters, the pod cradle.
static class CastProps {
    static Color32 C(float r,float g,float b,int k)=>L.Col(new Color(r,g,b),k);
    public static GameObject Place(string key,Transform parent,Vector3 pos,float yaw,System.Action<Loom> build,bool shadows=false){
        var g=new GameObject(key);g.transform.SetParent(parent,false);g.transform.localPosition=pos;g.transform.localRotation=Quaternion.Euler(0,yaw,0);
        g.AddComponent<MeshFilter>().sharedMesh=CastKit.Cached("prop/"+key,build);
        var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=CastKit.Figure;r.lightProbeUsage=LightProbeUsage.Off;
        r.shadowCastingMode=shadows?ShadowCastingMode.On:ShadowCastingMode.Off;
        return g;
    }
    public static void Suitcase(Loom l,Color shell,float h=.62f){
        var c=L.Col(shell,L.Paint);var trim=C(.1f,.1f,.11f,L.Leather);
        l.Block(new Vector3(0,h*.5f+.04f,0),new Vector3(.42f,h,.24f),Quaternion.identity,c,.22f,8,12);
        l.Band(new Vector3(0,h*.5f+.04f,0),Quaternion.Euler(0,0,90),h*.5f-.01f,.12f,.006f,.015f,16,trim);
        for(int s=-1;s<=1;s+=2){l.Ball(new Vector3(s*.16f,.028f,-.08f),.028f,4,8,trim);}
        l.Limb(new Vector3(-.06f,h+.04f,0),new Vector3(-.06f,h+.12f,0),.008f,.008f,trim,6,1,1);
        l.Limb(new Vector3(.06f,h+.04f,0),new Vector3(.06f,h+.12f,0),.008f,.008f,trim,6,1,1);
        l.Limb(new Vector3(-.07f,h+.125f,0),new Vector3(.07f,h+.125f,0),.012f,.012f,trim,6,1,1);
    }
    public static void Duffel(Loom l,Color cloth,float len=.62f,float r=.17f){
        var c=L.Col(cloth,L.Cloth);var strap=C(.12f,.11f,.1f,L.Leather);
        var q=Quaternion.Euler(0,0,90);
        l.Limb(new Vector3(-len*.5f+r*.6f,r,0),new Vector3(len*.5f-r*.6f,r,0),r,r*.96f,c,14,.85f,4,f=>1+.04f*Mathf.Sin(f*Mathf.PI));
        l.Band(new Vector3(-len*.22f,r,0),q,r*.98f,r*.86f,.006f,.035f,14,strap);
        l.Band(new Vector3(len*.22f,r,0),q,r*.98f,r*.86f,.006f,.035f,14,strap);
        l.Limb(new Vector3(-.1f,r*1.9f,0),new Vector3(.1f,r*1.9f,0),.012f,.012f,strap,6,1,1);
    }
    public static void Bundle(Loom l,Color cloth){
        var c=L.Col(cloth,L.Cloth);
        l.Shell(new Vector3(0,.13f,0),new Vector3(.2f,.13f,.16f),Quaternion.identity,8,12,c,d=>d*(1+.06f*Mathf.Sin(d.x*9+d.z*7)));
        l.Shell(new Vector3(0,.27f,0),new Vector3(.05f,.04f,.05f),Quaternion.identity,4,8,c);
    }
    // Ivo's salvage stall: a battered folding table, an awning frame, a lamp and a spread of junk.
    public static void Stall(Loom l){
        var top=C(.30f,.31f,.30f,L.Paint);var leg=C(.16f,.16f,.17f,L.Metal);var cloth=C(.30f,.24f,.17f,L.Cloth);
        float H=.86f,W=.62f,Ln=1.5f;
        l.Block(new Vector3(0,H-.02f,0),new Vector3(W,.04f,Ln),Quaternion.identity,top,.2f,4,10);
        l.Block(new Vector3(.01f,H-.03f,0),new Vector3(W+.02f,.03f,Ln-.1f),Quaternion.identity,cloth,.3f,4,10); // cloth runner
        l.Block(new Vector3(W*.5f-.01f,H-.18f,0),new Vector3(.012f,.3f,Ln-.1f),Quaternion.identity,cloth,.3f,4,10); // cloth drape front
        for(int a=-1;a<=1;a+=2)for(int b=-1;b<=1;b+=2)l.Limb(new Vector3(a*(W*.5f-.04f),0,b*(Ln*.5f-.05f)),new Vector3(a*(W*.5f-.04f),H-.04f,b*(Ln*.5f-.05f)),.014f,.014f,leg,6,1,1);
        // junk: power cells, a coil, a gauge, a circuit board, a broken visor, the "compass"
        l.Tube2(new Vector3(.08f,H,-.5f),.045f,.16f,C(.42f,.36f,.22f,L.Metal),12);
        l.Tube2(new Vector3(-.02f,H,-.42f),.035f,.13f,C(.24f,.26f,.28f,L.Metal),12);
        l.Band(new Vector3(.05f,H+.025f,-.18f),Quaternion.identity,.06f,.06f,.016f,.05f,16,C(.55f,.33f,.18f,L.Metal));
        l.Block(new Vector3(-.12f,H+.006f,-.05f),new Vector3(.16f,.012f,.12f),Quaternion.Euler(0,20,0),C(.1f,.28f,.16f,L.Paint),.2f,3,8);
        for(int i=0;i<4;i++)l.Block(new Vector3(-.12f+.03f*i-.04f,H+.018f,-.05f+.02f*i),new Vector3(.018f,.012f,.03f),Quaternion.Euler(0,20,0),C(.12f,.12f,.12f,L.Paint),.3f,3,6);
        l.Lathe(new Vector3(.1f,H,.18f),Quaternion.identity,new System.Collections.Generic.List<Vector2>{new Vector2(0,0),new Vector2(.07f,0),new Vector2(.075f,.025f),new Vector2(.06f,.04f),new Vector2(0,.042f)},16,C(.5f,.42f,.26f,L.Metal));
        l.Shell(new Vector3(.1f,H+.044f,.18f),new Vector3(.05f,.006f,.05f),Quaternion.identity,3,14,C(.15f,.35f,.33f,L.Glow));
        l.Shell(new Vector3(-.1f,H+.03f,.42f),new Vector3(.11f,.04f,.08f),Quaternion.Euler(0,-25,0),6,12,C(.18f,.18f,.19f,L.Metal));
        l.Block(new Vector3(-.12f,H+.07f,.6f),new Vector3(.2f,.14f,.16f),Quaternion.Euler(0,10,0),C(.36f,.3f,.2f,L.Paint),.25f,6,10);
        l.Block(new Vector3(.12f,H+.03f,.56f),new Vector3(.08f,.06f,.12f),Quaternion.Euler(0,-30,0),C(.2f,.22f,.24f,L.Metal),.3f,4,8);
        for(int i=0;i<5;i++)l.Limb(new Vector3(-.2f+i*.025f,H+.004f,-.68f),new Vector3(-.05f+i*.03f,H+.004f,-.58f+.02f*i),.004f,.004f,i%2==0?C(.6f,.2f,.1f,L.Paint):C(.15f,.3f,.5f,L.Paint),5,1,1);
        // awning frame with a canvas strip and a lamp
        var pole=C(.2f,.2f,.21f,L.Metal);
        for(int b=-1;b<=1;b+=2)l.Limb(new Vector3(-W*.5f-.25f,0,b*(Ln*.5f)),new Vector3(-W*.5f-.25f,2.05f,b*(Ln*.5f)),.018f,.018f,pole,8,1,1);
        l.Limb(new Vector3(-W*.5f-.25f,2.05f,-Ln*.5f),new Vector3(-W*.5f-.25f,2.05f,Ln*.5f),.016f,.016f,pole,8,1,1);
        l.Block(new Vector3(-.12f,2.0f,0),new Vector3(.95f,.02f,Ln+.1f),Quaternion.Euler(0,0,-12),C(.42f,.3f,.18f,L.Cloth),.3f,4,10);
        l.Limb(new Vector3(.12f,1.98f,.35f),new Vector3(.12f,1.9f,.35f),.004f,.004f,pole,4,1,1);
        l.Lathe(new Vector3(.12f,1.83f,.35f),Quaternion.identity,new System.Collections.Generic.List<Vector2>{new Vector2(.0f,.07f),new Vector2(.02f,.07f),new Vector2(.09f,0),new Vector2(.085f,-.005f)},14,C(.25f,.22f,.18f,L.Metal));
        l.Ball(new Vector3(.12f,1.82f,.35f),.03f,5,8,C(1f,.75f,.45f,L.Glow));
        // crate behind
        l.Block(new Vector3(-W*.5f-.38f,.24f,.45f),new Vector3(.5f,.48f,.45f),Quaternion.Euler(0,8,0),C(.33f,.31f,.24f,L.Paint),.2f,4,10);
        l.Block(new Vector3(-W*.5f-.36f,.62f,.42f),new Vector3(.36f,.28f,.34f),Quaternion.Euler(0,-12,0),C(.24f,.27f,.25f,L.Paint),.2f,4,10);
    }
    // Holo emitter puck (sits on a surface) with a glowing ring.
    public static void Emitter(Loom l){
        l.Lathe(Vector3.zero,Quaternion.identity,new System.Collections.Generic.List<Vector2>{new Vector2(0,0),new Vector2(.13f,0),new Vector2(.14f,.02f),new Vector2(.12f,.035f),new Vector2(0,.036f)},24,C(.12f,.12f,.13f,L.Metal));
        l.Band(new Vector3(0,.034f,0),Quaternion.identity,.08f,.08f,.012f,.004f,24,C(1f,.5f,.15f,L.Glow));
        l.Shell(new Vector3(0,.036f,0),new Vector3(.05f,.008f,.05f),Quaternion.identity,3,16,C(1f,.62f,.3f,L.Glow));
    }
    // Pod K-17 cradle: a padded bed with raised sides, a frost-rimmed headrest and status lights.
    public static void Cradle(Loom l){
        var shell=C(.55f,.58f,.6f,L.Paint);var pad=C(.18f,.2f,.22f,L.Leather);var dark=C(.1f,.11f,.12f,L.Metal);
        l.Block(new Vector3(0,.33f,0),new Vector3(.82f,.46f,2.05f),Quaternion.identity,shell,.18f,6,14);
        l.Block(new Vector3(0,.58f,0),new Vector3(.66f,.08f,1.9f),Quaternion.identity,pad,.3f,4,12);
        for(int s=-1;s<=1;s+=2)l.Block(new Vector3(s*.38f,.66f,0),new Vector3(.08f,.18f,2.0f),Quaternion.identity,shell,.3f,4,12);
        l.Block(new Vector3(0,.66f,.88f),new Vector3(.5f,.1f,.22f),Quaternion.identity,pad,.35f,4,10);
        l.Block(new Vector3(0,.1f,0),new Vector3(.7f,.2f,1.8f),Quaternion.identity,dark,.2f,4,10);
        for(int i=0;i<5;i++)l.Block(new Vector3(.42f,.42f,-.5f+i*.12f),new Vector3(.01f,.025f,.06f),Quaternion.identity,i==4?C(1f,.3f,.1f,L.Glow):C(.2f,.8f,1f,L.Glow),.3f,3,6);
        var rn=new System.Random(17);for(int i=0;i<9;i++){var p=new Vector3((float)rn.NextDouble()*.6f-.3f,.63f,(float)rn.NextDouble()*1.8f-.9f);l.Shell(p,new Vector3(.06f,.012f,.05f),Quaternion.Euler(0,i*40,0),3,8,C(.82f,.9f,.95f,L.Gloss));}
    }
    public static void Tube2(this Loom l,Vector3 basePos,float r,float h,Color32 col,int sides){
        l.Lathe(basePos,Quaternion.identity,new System.Collections.Generic.List<Vector2>{new Vector2(0,0),new Vector2(r*.9f,0),new Vector2(r,r*.15f),new Vector2(r,h-r*.15f),new Vector2(r*.9f,h),new Vector2(0,h)},sides,col);
    }
    // Frosted half-lid over the lower two thirds of the cradle.
    public static void Lid(Loom l){
        var c=L.Col(Color.white,0);var rings=new System.Collections.Generic.List<L.Ring>();
        for(int i=0;i<=6;i++){float f=i/6f;rings.Add(new L.Ring(new Vector3(0,0,-1.0f+f*1.45f),.36f,.3f,c){q=Quaternion.Euler(90,0,0)});}
        rings.Insert(0,new L.Ring(rings[0].c,0,0,c){q=Quaternion.Euler(90,0,0)});rings.Add(new L.Ring(rings[rings.Count-1].c,0,0,c){q=Quaternion.Euler(90,0,0)});
        l.Loft(rings,20);
    }
    // Mira's plush toy: a worn little creature with button eyes.
    public static void Plush(Loom l){
        var f=L.Col(new Color(.62f,.5f,.36f),L.Cloth);var d=L.Col(new Color(.08f,.07f,.06f),L.Gloss);
        l.Shell(new Vector3(0,0,0),new Vector3(.05f,.065f,.045f),Quaternion.identity,6,10,f);
        l.Shell(new Vector3(0,.085f,.005f),new Vector3(.045f,.042f,.04f),Quaternion.identity,6,10,f);
        for(int s=-1;s<=1;s+=2){l.Ball(new Vector3(s*.03f,.12f,0),.016f,4,6,f);l.Ball(new Vector3(s*.016f,.09f,.038f),.006f,3,6,d);
            l.Limb(new Vector3(s*.04f,.02f,.01f),new Vector3(s*.055f,-.03f,.03f),.016f,.014f,f,6,1,1);l.Limb(new Vector3(s*.025f,-.05f,.0f),new Vector3(s*.03f,-.08f,.03f),.018f,.016f,f,6,1,1);}
        l.Ball(new Vector3(0,.075f,.04f),.012f,3,6,L.Col(new Color(.75f,.65f,.5f),L.Cloth));
    }
    // Faint additive light cone for a holo projector.
    public static void Cone(Loom l,float r0,float r1,float h){
        l.Lathe(Vector3.zero,Quaternion.identity,new System.Collections.Generic.List<Vector2>{new Vector2(r0,0),new Vector2(r1,h)},24,L.Col(new Color(.25f,.25f,.25f),0));
    }
}
