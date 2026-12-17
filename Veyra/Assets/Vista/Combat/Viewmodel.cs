using UnityEngine;

// Procedural first-person weapon meshes (gloved hands included). Weapon space: +Z barrel, origin at the grip.
// Built from chamfered side-profile prisms, lathed barrels, lofted grips and wrapped glove fingers; surfaces use
// Hidden/Combat/Viewmodel (edge wear, micro normal, knurl, heat). Moving parts (slide, pump + support hand) are
// separate meshes animated by ViewmodelPolish.
static class Viewmodel {
    public struct Spec{public Vector3 hip,ads,muzzle,vent;public float yaw;}
    public static Spec Of(Weapon w)=>w==Weapon.Sidearm
        ?new Spec{hip=new Vector3(.112f,-.118f,.305f),ads=new Vector3(0,-SidearmSight*Scale,.37f),muzzle=new Vector3(0,Bore,.236f),vent=new Vector3(0,.1f,.06f),yaw=-3}
        :new Spec{hip=new Vector3(.13f,-.158f,.27f),ads=new Vector3(0,-ScatterSight*Scale,.285f),muzzle=new Vector3(0,.056f,.5f),vent=new Vector3(0,.11f,.08f),yaw=-2.5f};
    public const float Scale=.8f;
    const float Bore=.066f,SidearmSight=.0995f,ScatterSight=.138f;

    // ---------- helpers ----------
    static Vector2[] P(params float[] a){var o=new Vector2[a.Length/2];for(int i=0;i<o.Length;i++)o[i]=new Vector2(a[i*2],a[i*2+1]);return o;}
    // chamfered bar: size (x width, y height, z length), rotated by deg about X
    static void Bar(Forge f,int slot,Vector3 c,Vector3 size,float ch,float deg=0,float corner=-1){
        float hz=size.z*.5f,hy=size.y*.5f;var q=Quaternion.Euler(deg,0,0);
        var pts=new Vector2[4];var cs=new[]{new Vector2(-hz,-hy),new Vector2(hz,-hy),new Vector2(hz,hy),new Vector2(-hz,hy)};
        for(int i=0;i<4;i++){var r=q*new Vector3(0,cs[i].y,cs[i].x);pts[i]=new Vector2(c.z+r.z,c.y+r.y);}
        if(corner<0)corner=ch;
        if(corner>0)pts=Forge.Fillet(pts,corner,1);
        f.Prism(slot,new Vector3(c.x,0,0),pts,size.x,ch);
    }
    static void Slab(Forge f,int slot,float x0,float x1,Vector2[] zy,float ch,float fillet=0,int seg=1){
        if(fillet>0)zy=Forge.Fillet(zy,fillet,seg);
        f.Prism(slot,new Vector3((x0+x1)*.5f,0,0),zy,x1-x0,ch);
    }
    static void Screw(Forge f,Vector3 c,Vector3 normal,float r=.0018f){
        f.Lathe(Kit.VmSteel,c-normal*.001f,normal,P(0,0,r,0,r,.0013f,r*.6f,.0016f,0,.0016f),6,40);
    }

    // ---------- gloved hands ----------
    static readonly float[][] FingerLen={new[]{.040f,.025f,.021f},new[]{.044f,.027f,.022f},new[]{.041f,.026f,.021f},new[]{.033f,.021f,.018f}};
    static readonly float[] FingerRad={.0087f,.0091f,.0087f,.0078f};
    static readonly float[] Taper={1,.93f,.88f,.8f};
    static Vector3 E(float A,float B,float th,float o,float y)=>new Vector3((A+o)*Mathf.Cos(th),y,(B+o)*Mathf.Sin(th));
    // finger joints wrapped around an elliptic section (half axes A on local X, B on local Z, axis local Y)
    static Vector3[] Curl(float A,float B,float th0,float y,int k,float slope){
        var L=FingerLen[k];float r=FingerRad[k];
        float[] o={.0115f+r,.003f+r,.0016f+r,.0016f+r};
        var J=new Vector3[4];J[0]=E(A,B,th0,o[0],y);float th=th0;
        for(int s=0;s<3;s++){
            float yy=y-(s+1)*slope;Vector3 p=J[s];
            for(int it=0;it<600;it++){th+=.005f;p=E(A,B,th,o[s+1],yy);if((p-J[s]).magnitude>=L[s])break;}
            J[s+1]=p;
        }
        return J;
    }
    static void Finger(Forge f,Vector3[] J,float r,Vector3 axisPoint){
        for(int s=0;s<3;s++)f.Capsule(Kit.VmGlove,J[s],J[s+1],r*Taper[s],r*Taper[s+1],10,2);
        // armour pad on the back of the proximal segment, small pad on the middle one
        var mid=Vector3.Lerp(J[0],J[1],.5f);var seg=(J[1]-J[0]).normalized;
        var outDir=Vector3.ProjectOnPlane(mid-axisPoint,seg);outDir.y=0;outDir=Vector3.ProjectOnPlane(outDir,seg).normalized;
        f.Capsule(Kit.VmPad,Vector3.Lerp(J[0],J[1],.22f)+outDir*r*.5f,Vector3.Lerp(J[0],J[1],.68f)+outDir*r*.5f,r*.66f,r*.6f,8,2);
        var mid2=Vector3.Lerp(J[1],J[2],.5f);var seg2=(J[2]-J[1]).normalized;
        var out2=Vector3.ProjectOnPlane(mid2-axisPoint,seg2);out2.y=0;out2=Vector3.ProjectOnPlane(out2,seg2).normalized;
        f.Capsule(Kit.VmPad,Vector3.Lerp(J[1],J[2],.3f)+out2*r*.5f,Vector3.Lerp(J[1],J[2],.62f)+out2*r*.5f,r*.55f,r*.5f,8,1);
    }
    /// Hand wrapped around a grip. M maps the local wrap frame (axis +Y, palm on +X, fingers curl via +Z) into weapon space.
    /// index: optional explicit index-finger joints in weapon space (trigger finger). Returns the heel (wrist) point in weapon space.
    static Vector3 Hand(Forge f,Matrix4x4 M,float A,float B,float th0,float y0,float spacing,float palmArc,Vector3[] index,out Vector3 heelDir){
        var old=f.Current;f.Frame(old*M);var inv=M.inverse;
        for(int k=0;k<4;k++){
            float y=y0-k*spacing;
            Vector3[] J;
            if(k==0&&index!=null){J=new Vector3[4];J[0]=E(A,B,th0-.1f,.0115f+FingerRad[0],y);for(int i=1;i<4;i++)J[i]=inv.MultiplyPoint3x4(index[i]);}
            else J=Curl(A,B,th0,y,k,.0024f*Mathf.Sign(spacing));
            Finger(f,J,FingerRad[k],new Vector3(0,J[0].y,0));
        }
        float yA=y0+spacing*.55f,yB=y0-3*spacing-spacing*.62f;
        float half=Mathf.Abs(yA-yB)*.5f,yc=(yA+yB)*.5f;
        int n=9;var path=new Vector3[n];
        for(int i=0;i<n;i++){float th=th0+.12f-palmArc*i/(n-1);path[i]=E(A,B,th,.0128f,yc-spacing*.15f*i/(n-1));}
        f.Sweep(Kit.VmGlove,path,(t,ang)=>Forge.Super(ang,.0118f+.0035f*t,half*(1-.12f*t),2.7f),Vector3.up,18);
        // knuckle armour: one rounded pad per knuckle on the back of the hand
        for(int k=0;k<4;k++){float y=y0-k*spacing;var kc=E(A,B,th0-.16f,.0245f,y);
            f.Capsule(Kit.VmPad,kc+Vector3.up*.0045f,kc-Vector3.up*.0045f,.0062f,.0062f,8,2);}
        // back-of-hand panel seam strip
        var bp=new Vector3[4];
        for(int i=0;i<4;i++){float th=th0-.35f-palmArc*.45f*i/3f;bp[i]=E(A,B,th,.0255f,yc+spacing*.2f);}
        f.Sweep(Kit.VmPad,bp,(t,ang)=>Forge.Super(ang,.0022f,half*.55f,3),Vector3.up,10);
        var heel=path[n-1];var hd=(path[n-1]-path[n-2]).normalized;
        f.Frame(old);
        heelDir=M.MultiplyVector(hd).normalized;
        return M.MultiplyPoint3x4(heel);
    }
    static void Thumb(Forge f,Vector3[] J){
        float[] r={.0118f,.0108f,.0101f,.0093f};
        for(int s=0;s<3;s++)f.Capsule(Kit.VmGlove,J[s],J[s+1],r[s],r[s+1],10,2);
        f.Capsule(Kit.VmGlove,J[0]-(J[1]-J[0])*.25f,Vector3.Lerp(J[0],J[1],.55f),.0175f,.0128f,12,2); // thenar
        var d=(J[2]-J[1]).normalized;var up=Vector3.ProjectOnPlane(Vector3.up,d).normalized;
        f.Capsule(Kit.VmPad,Vector3.Lerp(J[1],J[2],.25f)+up*.0055f,Vector3.Lerp(J[1],J[2],.7f)+up*.0055f,.0062f,.0056f,8,2);
    }
    // glove cuff, strap and suit sleeve from the wrist back to the elbow
    static void Forearm(Forge f,Vector3 wrist,Vector3 elbow,Vector3 heelDir,bool device){
        var dir=(elbow-wrist).normalized;
        var w0=wrist-heelDir*.006f;
        var cuffEnd=w0+dir*.06f;
        f.Sweep(Kit.VmGlove,new[]{w0-dir*.004f,w0+dir*.02f,cuffEnd},(t,a)=>Forge.Super(a,.0255f+.004f*t,.021f+.004f*t,2.3f),Vector3.up,16);
        f.Sweep(Kit.VmStrap,new[]{w0+dir*.024f,w0+dir*.038f},(t,a)=>Forge.Super(a,.0298f,.0253f,2.6f),Vector3.up,16);
        f.Box(Kit.VmPad,w0+dir*.031f+Vector3.Cross(dir,Vector3.up).normalized*-.004f+Vector3.up*.024f,new Vector3(.016f,.006f,.016f),.002f,Quaternion.LookRotation(dir));
        // sleeve: rib cuff then the suit fabric with soft folds
        var s0=w0+dir*.052f;
        f.Sweep(Kit.VmSleeve,new[]{s0,s0+dir*.022f},(t,a)=>Forge.Super(a,.033f,.029f,2.4f),Vector3.up,18);
        int n=8;var path=new Vector3[n];float len=(elbow-s0).magnitude;
        for(int i=0;i<n;i++)path[i]=s0+dir*(.018f+len*i/(n-1));
        f.Sweep(Kit.VmSleeve,path,(t,a)=>{float fold=1+.022f*Mathf.Sin(t*13+a*2)*Mathf.Sin(a*3+t*4);return Forge.Super(a,(.035f+.012f*t)*fold,(.031f+.011f*t)*fold,2.2f);},Vector3.up,18,false,false);
        if(device){ // wrist computer on the support arm
            var side=Vector3.Cross(Vector3.up,dir).normalized;var top=Vector3.Cross(dir,side).normalized;
            var c=s0+dir*.06f+top*.035f;var rot=Quaternion.LookRotation(dir,top);
            f.Box(Kit.VmCoat,c,new Vector3(.036f,.011f,.05f),.004f,rot);
            f.Box(Kit.VmScreen,c+top*.0057f,new Vector3(.024f,.001f,.03f),.0006f,rot);
            f.Box(Kit.VmDot,c+top*.0062f+dir*.012f,new Vector3(.016f,.0008f,.0015f),.0003f,rot);
        }
    }
    // lofted pistol grip in a local frame (axis +Y from the bottom up to y=0), half width a, half depth b
    static void Grip(Forge f,float a,float b,float len,float swell){
        int n=15;var path=new Vector3[n];
        for(int i=0;i<n;i++)path[i]=new Vector3(0,-len+len*i/(n-1),0);
        f.Knurl=1;
        f.Sweep(Kit.VmGrip,path,(t,ang)=>{
            float s=Mathf.Sin(ang),c=Mathf.Cos(ang);
            float aa=a*(1+swell*Mathf.Sin(t*Mathf.PI)*.08f)+(t<.08f?.0016f*(1-t/.08f):0);
            float bb=b+(t<.08f?.0012f*(1-t/.08f):0);
            var q=Forge.Super(ang,aa,bb,2.7f);
            // finger grooves on the front strap (local +Z = section y>0 after the sweep frame below)
            if(s>0&&t>.14f&&t<.78f)q.y-=.0017f*Mathf.Pow(s,3)*(.5f+.5f*Mathf.Cos((t-.14f)/.64f*3*Mathf.PI*2));
            // palm swell at the back
            if(s<0)q.y+= -.0014f*Mathf.Pow(-s,2)*Mathf.Sin(t*Mathf.PI);
            return new Vector2(-q.x,q.y);
        },Vector3.forward,22,true,false);
        f.Knurl=0;
    }

    // ---------- sidearm ----------
    static readonly Matrix4x4 SidearmGrip=Matrix4x4.TRS(new Vector3(0,.019f,-.006f),Quaternion.Euler(15,0,0),Vector3.one);

    public static Mesh Sidearm(out Material[] mats)=>Kit.Cached("vm sidearm v2",f=>{
        f.BevelScale=1;f.BoxSeg=1;
        // frame (polymer): dust cover, beavertail, trigger guard
        Slab(f,Kit.VmPolymer,-.0172f,.0172f,P(-.046f,.0495f, .196f,.0495f, .2f,.034f, .192f,.0175f, .1f,.0165f, .02f,.0165f, -.03f,.0175f, -.05f,.031f, -.061f,.039f, -.058f,.046f, -.05f,.0495f),.0032f,.0035f);
        // accessory rail under the dust cover
        f.Cavity=.6f;for(int i=0;i<3;i++)Bar(f,Kit.VmPolymer,new Vector3(0,.0145f,.142f+i*.018f),new Vector3(.03f,.005f,.009f),.0012f);f.Cavity=1;
        // left-side grip panel seam plate + takedown lever + slide stop + screws
        Slab(f,Kit.VmPolymer,-.0186f,-.0168f,P(-.03f,.022f, .016f,.022f, .03f,.034f, .03f,.046f, -.042f,.046f, -.046f,.034f),.0006f,.003f);
        Bar(f,Kit.VmCoat,new Vector3(-.0188f,.04f,.064f),new Vector3(.0026f,.0056f,.03f),.0008f);
        Bar(f,Kit.VmCoat,new Vector3(-.019f,.031f,.038f),new Vector3(.0024f,.0046f,.022f),.0008f,-8);
        Screw(f,new Vector3(-.0186f,.0285f,-.024f),Vector3.left);Screw(f,new Vector3(-.0186f,.0285f,.012f),Vector3.left);
        f.Sweep(Kit.VmPolymer,new[]{new Vector3(0,.019f,.1f),new Vector3(0,.006f,.104f),new Vector3(0,-.004f,.098f),new Vector3(0,-.0072f,.08f),new Vector3(0,-.0072f,.05f),new Vector3(0,-.004f,.031f),new Vector3(0,.004f,.02f),new Vector3(0,.014f,.016f)},
            (t,a)=>Forge.Super(a,.0029f,.0052f,3),Vector3.right,12);
        // trigger (steel blade)
        Slab(f,Kit.VmSteel,-.0032f,.0032f,P(.054f,.0175f, .061f,.0175f, .0635f,.01f, .0628f,.002f, .059f,-.0035f, .0555f,-.0028f, .058f,.003f, .0575f,.011f),.0011f,.0012f);
        // grip (lofted, knurled) and mag base plate
        var old=f.Current;f.Frame(old*SidearmGrip);
        Grip(f,.0158f,.0247f,.112f,1);
        f.Box(Kit.VmCoat,new Vector3(0,-.1145f,-.002f),new Vector3(.035f,.007f,.056f),.0022f,Quaternion.identity);
        f.Box(Kit.VmDot,new Vector3(-.0176f,-.1145f,.012f),new Vector3(.0008f,.0022f,.012f),.0004f,Quaternion.identity);
        f.Frame(old);
        // power cell under the dust cover (accent ceramic) with charge window
        Slab(f,Kit.VmAccent,-.0135f,.0135f,P(.108f,.0165f, .19f,.0165f, .195f,.011f, .186f,.003f, .118f,.003f, .106f,.009f),.0026f,.003f,2);
        f.Box(Kit.VmDot,new Vector3(-.0137f,.0098f,.153f),new Vector3(.0006f,.0018f,.02f),.0003f,Quaternion.identity);
        // emitter barrel (lathe), hot crown
        f.Lathe(Kit.VmSteel,new Vector3(0,Bore,.17f),Vector3.forward,P(0,0, .0112f,0, .0112f,.038f, .0124f,.04f, .0124f,.058f, .0108f,.064f, .0086f,.064f),20);
        f.Glow=1;f.Lathe(Kit.VmCoat,new Vector3(0,Bore,.17f),Vector3.forward,P(.0086f,.064f, .0086f,.06f, .0058f,.058f, 0,.058f),20);f.Glow=0;
        // ---- hands ----
        var rIndex=new[]{Vector3.zero,new Vector3(.0195f,.0118f,.034f),new Vector3(.011f,.0098f,.053f),new Vector3(.0035f,.0062f,.0605f)};
        var heelR=Hand(f,SidearmGrip,.0158f,.0247f,-.08f,-.036f,.0186f,1.8f,rIndex,out var hdR);
        Thumb(f,new[]{new Vector3(-.006f,.012f,-.036f),new Vector3(-.0235f,.0195f,-.014f),new Vector3(-.0278f,.0262f,.016f),new Vector3(-.0262f,.0298f,.04f)});
        Forearm(f,heelR,new Vector3(.08f,-.22f,-.32f),hdR,false);
        var left=SidearmGrip*Matrix4x4.TRS(new Vector3(0,-.002f,.001f),Quaternion.identity,new Vector3(-1,1,1));
        var heelL=Hand(f,left,.0345f,.0445f,-.3f,-.034f,.0186f,1.45f,null,out var hdL);
        Thumb(f,new[]{new Vector3(-.03f,-.03f,-.012f),new Vector3(-.039f,-.012f,.008f),new Vector3(-.031f,.0005f,.034f),new Vector3(-.0262f,.0048f,.056f)});
        Forearm(f,heelL,new Vector3(-.17f,-.21f,-.27f),hdL,true);
        return f;
    },out mats);

    /// Sidearm slide (moves on each shot, locks back while venting).
    public static Mesh SidearmSlide(out Material[] mats)=>Kit.Cached("vm sidearm slide v2",f=>{
        f.BevelScale=1;f.BoxSeg=1;
        // slide body: angled nose, stepped lower edge
        Slab(f,Kit.VmCoat,-.0202f,.0202f,P(-.053f,.0495f, .118f,.0495f, .126f,.0565f, .193f,.0565f, .208f,.07f, .207f,.0865f, -.053f,.0865f),.0032f,.0022f);
        // narrower upper slide (stepped, tapered top)
        Slab(f,Kit.VmCoat,-.0168f,.0168f,P(-.051f,.084f, .204f,.084f, .2f,.0915f, .193f,.094f, -.04f,.094f, -.051f,.0885f),.0045f,.0018f);
        // top sight rib (knurled) and rear cap
        f.Knurl=1;Bar(f,Kit.VmCoat,new Vector3(0,.0952f,.07f),new Vector3(.012f,.0034f,.2f),.0011f);f.Knurl=0;
        Slab(f,Kit.VmPolymer,-.0175f,.0175f,P(-.0565f,.053f, -.051f,.053f, -.051f,.086f, -.0565f,.082f),.002f,.0015f);
        // rear cocking serrations both sides, forward serrations on the left
        foreach(float s in new[]{-1f,1f})for(int i=0;i<6;i++)Bar(f,Kit.VmCoat,new Vector3(s*.0207f,.071f,-.045f+i*.0058f),new Vector3(.0016f,.03f,.0026f),.0005f,-14,0);
        for(int i=0;i<4;i++)Bar(f,Kit.VmCoat,new Vector3(-.0207f,.077f,.153f+i*.0058f),new Vector3(.0016f,.019f,.0026f),.0005f,-14,0);
        // heat gauge window on the left flank: dark bezel + 8-cell strip
        f.Cavity=.4f;Bar(f,Kit.VmDark,new Vector3(-.0204f,.0692f,.09f),new Vector3(.0012f,.0118f,.122f),.0004f,0,.003f);f.Cavity=1;
        var g0=f.Vertices;
        for(int i=0;i<8;i++){f.Glow=(i+.5f)/8;Bar(f,Kit.VmGauge,new Vector3(-.0212f,.0692f,.034f+i*.0142f),new Vector3(.0008f,.0062f,.0118f),.0003f);}
        f.Glow=0;
        // ejection port / vent slots on top-right and right flank (dark), top vents near the nose
        f.Cavity=.5f;
        Bar(f,Kit.VmDark,new Vector3(.006f,.0942f,.015f),new Vector3(.012f,.0008f,.04f),.0003f);
        for(int i=0;i<4;i++)Bar(f,Kit.VmDark,new Vector3(0,.0942f,.118f+i*.013f),new Vector3(.024f,.0009f,.0055f),.0003f);
        f.Cavity=1;
        // sights: rear notch posts with dots, front post with dot (ADS line at y=SidearmSight)
        foreach(float s in new[]{-1f,1f}){
            Bar(f,Kit.VmCoat,new Vector3(s*.0078f,.0985f,-.038f),new Vector3(.0088f,.0085f,.011f),.001f);
            f.Box(Kit.VmDot,new Vector3(s*.0078f,.0992f,-.0438f),new Vector3(.0026f,.0026f,.0012f),.0005f,Quaternion.identity);
        }
        Bar(f,Kit.VmCoat,new Vector3(0,.0962f,.186f),new Vector3(.0052f,.0086f,.011f),.0008f);
        f.Box(Kit.VmDot,new Vector3(0,SidearmSight,.1803f),new Vector3(.0028f,.0028f,.0012f),.0005f,Quaternion.identity);
        // left-side screws on the slide plate
        Screw(f,new Vector3(-.0207f,.087f,.02f),Vector3.left,.0015f);Screw(f,new Vector3(-.0207f,.087f,.13f),Vector3.left,.0015f);
        return f;
    },out mats);

    // ---------- scattergun ----------
    static readonly Matrix4x4 ScatterGrip=Matrix4x4.TRS(new Vector3(0,.017f,-.012f),Quaternion.Euler(21,0,0),Vector3.one);
    public const float PumpZ=.29f;
    static readonly Matrix4x4 PumpHand=Matrix4x4.TRS(new Vector3(0,.031f,PumpZ),Quaternion.LookRotation(Vector3.right,Vector3.back),Vector3.one);

    public static Mesh Scattergun(out Material[] mats)=>Kit.Cached("vm scattergun v2",f=>{
        f.BevelScale=1;f.BoxSeg=1;
        // receiver (worn coat): wide lower body, narrower stepped upper with a tapered rear
        Slab(f,Kit.VmCoat,-.028f,.028f,P(-.075f,.024f, -.075f,.066f, -.062f,.08f, .2f,.08f, .206f,.04f, .192f,.02f, .06f,.015f, -.02f,.015f, -.055f,.02f),.0045f,.003f);
        Slab(f,Kit.VmCoat,-.0232f,.0232f,P(-.056f,.077f, .199f,.077f, .199f,.088f, .17f,.1f, -.036f,.1f, -.052f,.088f),.0042f,.002f);
        // left accent side panel (seams) with vents, screws, status window
        Slab(f,Kit.VmAccent,-.0306f,-.0276f,P(-.058f,.03f, -.058f,.064f, -.047f,.075f, .118f,.075f, .148f,.058f, .148f,.03f),.0011f,.004f);
        f.Cavity=.45f;
        for(int i=0;i<5;i++)Bar(f,Kit.VmDark,new Vector3(-.0309f,.053f,.07f+i*.0135f),new Vector3(.0008f,.03f,.0052f),.0003f,-22,.0018f);
        f.Cavity=1;
        foreach(var p in new[]{new Vector3(-.0308f,.036f,-.052f),new Vector3(-.0308f,.066f,-.05f),new Vector3(-.0308f,.036f,.141f)})Screw(f,p,Vector3.left);
        f.Box(Kit.VmDot,new Vector3(-.031f,.066f,-.03f),new Vector3(.0008f,.004f,.012f),.0004f,Quaternion.identity);
        // heat gauge along the upper receiver flank
        f.Cavity=.4f;Bar(f,Kit.VmDark,new Vector3(-.0236f,.0893f,.05f),new Vector3(.0012f,.0082f,.15f),.0004f,0,.003f);f.Cavity=1;
        for(int i=0;i<8;i++){f.Glow=(i+.5f)/8;Bar(f,Kit.VmGauge,new Vector3(-.0244f,.0893f,-.0185f+i*.0172f),new Vector3(.0008f,.0046f,.0142f),.0003f);}
        f.Glow=0;
        // top rail with cross-slots
        Bar(f,Kit.VmCoat,new Vector3(0,.103f,.075f),new Vector3(.022f,.007f,.23f),.0016f);
        for(int i=0;i<13;i++)Bar(f,Kit.VmCoat,new Vector3(0,.1083f,-.028f+i*.017f),new Vector3(.0222f,.0036f,.0085f),.0009f);
        // mini reflex sight: low body on the rail, open-backed hood around the lens, ring reticle (ADS line y=ScatterSight)
        Slab(f,Kit.VmCoat,-.0155f,.0155f,P(-.004f,.11f, .062f,.11f, .062f,.121f, .05f,.1245f, -.004f,.1245f),.0022f,.002f);
        Slab(f,Kit.VmPolymer,-.0165f,.0165f,P(.0f,.1105f, .02f,.1105f, .02f,.119f, .0f,.119f),.0015f,.0015f);
        // hood: two posts + arched top, chamfered
        foreach(float s2 in new[]{-1f,1f})Slab(f,Kit.VmCoat,s2>0?.0135f:-.0185f,s2>0?.0185f:-.0135f,P(.036f,.12f, .064f,.12f, .064f,.147f, .052f,.153f, .036f,.15f),.0013f,.0018f);
        Slab(f,Kit.VmCoat,-.0185f,.0185f,P(.036f,.1495f, .052f,.1525f, .064f,.1465f, .064f,.1535f, .054f,.1575f, .036f,.155f),.0016f,.0012f);
        Bar(f,Kit.VmPolymer,new Vector3(-.0168f,.1155f,.03f),new Vector3(.002f,.004f,.007f),.0006f);
        Bar(f,Kit.VmPolymer,new Vector3(-.0168f,.1155f,.04f),new Vector3(.002f,.004f,.007f),.0006f);
        f.Box(Kit.VmGlass,new Vector3(0,ScatterSight,.056f),new Vector3(.027f,.027f,.0008f),.0003f,Quaternion.identity);
        f.Lathe(Kit.VmDot,new Vector3(0,ScatterSight,.0548f),Vector3.forward,P(.0033f,0, .0039f,0, .0039f,.0004f, .0033f,.0004f, .0033f,0),20);
        f.Box(Kit.VmDot,new Vector3(0,ScatterSight,.055f),new Vector3(.0009f,.0009f,.0005f),.0002f,Quaternion.identity);
        // barrels (steel) under a vented heat shroud, mag tube
        foreach(float s2 in new[]{-1f,1f})f.Lathe(Kit.VmSteel,new Vector3(s2*.0145f,.056f,.18f),Vector3.forward,P(0,0, .0128f,0, .0128f,.29f, .0122f,.295f, 0,.295f),18);
        f.Lathe(Kit.VmCoat,new Vector3(0,.029f,.18f),Vector3.forward,P(0,0, .0115f,0, .0115f,.265f, .0105f,.27f, 0,.27f),16);
        Slab(f,Kit.VmCoat,-.0305f,.0305f,P(.19f,.06f, .19f,.088f, .205f,.094f, .44f,.087f, .45f,.076f, .45f,.06f, .4f,.064f, .25f,.064f),.0035f,.003f);
        f.Cavity=.4f;
        foreach(float s2 in new[]{-1f,1f})for(int i=0;i<3;i++)Slab(f,Kit.VmDark,s2>0?.0302f:-.031f,s2>0?.031f:-.0302f,P(.235f+i*.065f,.069f, .282f+i*.065f,.069f, .285f+i*.065f,.08f, .238f+i*.065f,.08f),.0002f,.0035f,2);
        for(int i=0;i<5;i++)Bar(f,Kit.VmDark,new Vector3(0,.0915f,.235f+i*.042f),new Vector3(.034f,.0009f,.012f),.0003f,0,.003f);
        f.Cavity=1;
        // muzzle brake block with ports and hot crowns
        Slab(f,Kit.VmCoat,-.034f,.034f,P(.445f,.024f, .445f,.09f, .475f,.094f, .5f,.084f, .502f,.03f, .485f,.02f),.0045f,.003f);
        foreach(float s2 in new[]{-1f,1f}){
            f.Cavity=.5f;Slab(f,Kit.VmDark,s2>0?.0338f:-.0345f,s2>0?.0345f:-.0338f,P(.457f,.045f, .485f,.045f, .485f,.07f, .457f,.07f),.0002f,.004f,2);f.Cavity=1;
            f.Lathe(Kit.VmDark,new Vector3(s2*.0145f,.056f,.492f),Vector3.forward,P(.0105f,.0115f, .0105f,0, 0,0),16);
            f.Glow=1;f.Lathe(Kit.VmCoat,new Vector3(s2*.0145f,.056f,.495f),Vector3.forward,P(.0105f,0, .0118f,.0085f, .0128f,.009f),16);f.Glow=0;
        }
        // trigger guard, trigger, grip
        f.Sweep(Kit.VmPolymer,new[]{new Vector3(0,.017f,.066f),new Vector3(0,.0f,.07f),new Vector3(0,-.0085f,.06f),new Vector3(0,-.01f,.032f),new Vector3(0,-.006f,.012f),new Vector3(0,.004f,.003f),new Vector3(0,.014f,.0f)},
            (t,a)=>Forge.Super(a,.0031f,.0058f,3),Vector3.right,12);
        Slab(f,Kit.VmSteel,-.0034f,.0034f,P(.026f,.0155f, .033f,.0155f, .0355f,.008f, .0348f,0, .031f,-.0055f, .0275f,-.0048f, .03f,.001f, .0295f,.009f),.0011f,.0012f);
        var old=f.Current;f.Frame(old*ScatterGrip);
        Grip(f,.0165f,.026f,.112f,1);
        f.Box(Kit.VmCoat,new Vector3(0,-.1145f,-.002f),new Vector3(.037f,.007f,.058f),.0022f,Quaternion.identity);
        f.Frame(old);
        // stock adapter (the folding stock itself sits below the view)
        Slab(f,Kit.VmPolymer,-.022f,.022f,P(-.09f,.03f, -.074f,.026f, -.074f,.066f, -.09f,.06f),.003f,.003f);
        // right hand on the grip
        var rIndex=new[]{Vector3.zero,new Vector3(.0205f,.011f,.006f),new Vector3(.0125f,.0085f,.024f),new Vector3(.0045f,.0055f,.032f)};
        var heelR=Hand(f,ScatterGrip,.0165f,.026f,-.08f,-.036f,.0186f,1.8f,rIndex,out var hdR);
        Thumb(f,new[]{new Vector3(-.008f,.008f,-.045f),new Vector3(-.026f,.016f,-.024f),new Vector3(-.0335f,.024f,.004f),new Vector3(-.0325f,.029f,.027f)});
        Forearm(f,heelR,new Vector3(.09f,-.24f,-.32f),hdR,false);
        return f;
    },out mats);

    /// Scattergun pump: ribbed forend, action bars, and the support hand riding on it.
    public static Mesh ScattergunPump(out Material[] mats)=>Kit.Cached("vm scattergun pump v2",f=>{
        f.BevelScale=1;f.BoxSeg=1;
        int n=26;var path=new Vector3[n];
        for(int i=0;i<n;i++)path[i]=new Vector3(0,.031f,PumpZ-.072f+.15f*i/(n-1));
        f.Sweep(Kit.VmPolymer,path,(t,a)=>{
            float rib=t>.12f&&t<.88f?.0016f*Mathf.Pow(Mathf.Abs(Mathf.Sin((t-.12f)/.76f*Mathf.PI*7)),.6f):0;
            float end=Mathf.Min(1,Mathf.Min(t,1-t)*14);
            var q=Forge.Super(a,(.0305f-rib)*(.9f+.1f*end),(.0235f-rib*.5f)*(.9f+.1f*end),2.6f);
            return new Vector2(q.x,q.y);
        },Vector3.up,20);
        foreach(float s in new[]{-1f,1f})Bar(f,Kit.VmSteel,new Vector3(s*.0245f,.036f,PumpZ-.13f),new Vector3(.003f,.006f,.13f),.0008f);
        var heel=Hand(f,PumpHand,.0235f,.0305f,.42f,-.03f,-.0186f,1.55f,null,out var hd);
        Thumb(f,new[]{new Vector3(-.028f,.0f,PumpZ-.052f),new Vector3(-.04f,.019f,PumpZ-.028f),new Vector3(-.0425f,.029f,PumpZ+.004f),new Vector3(-.0395f,.034f,PumpZ+.027f)});
        Forearm(f,heel,new Vector3(-.15f,-.3f,-.06f),hd,false);
        return f;
    },out mats);

    /// The moving part of a weapon (built in weapon space; animate along -Z).
    public static Mesh Moving(Weapon w,out Material[] mats)=>w==Weapon.Sidearm?SidearmSlide(out mats):ScattergunPump(out mats);
}
