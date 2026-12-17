using UnityEngine;
using System.Collections.Generic;

// Shared runtime assets: materials, textures, fonts, audio clips. Created once, survive scene loads.
static class Kit {
    // palette slots
    public const int Gunmetal=0,Jacket=1,Suit=2,Paint=3,Armour=4,Amber=5,Cyan=6,Red=7,Leather=8,Slate=9,Polymer=10,Glove=11,Accent=12,Heat=13,Dead=14,Hazard=15,Steel=16;
    // viewmodel slots (Hidden/Combat/Viewmodel: edge wear, micro normal, knurl, heat)
    public const int VmCoat=17,VmPolymer=18,VmGrip=19,VmSteel=20,VmAccent=21,VmGlove=22,VmPad=23,VmSleeve=24,VmGauge=25,VmGlass=26,VmDark=27,VmDot=28,VmStrap=29,VmScreen=30;
    const int PaletteSize=31;
    static Material[] palette;
    static Material glow,soot;
    public static Texture2D GlowTex,SootTex,Wedge,Vignette,Ring;
    public static Font Title,Body;
    static readonly Dictionary<string,Mesh> meshes=new Dictionary<string,Mesh>();
    static readonly Dictionary<string,Material[]> sets=new Dictionary<string,Material[]>();

    static Material Template(bool emissive){
        var t=Resources.Load<Material>(emissive?"CombatLitGlow":"CombatLit");
        if(t)return new Material(t);
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit"));
        if(emissive)m.EnableKeyword("_EMISSION");
        return m;
    }
    static Material Lit(string name,Color c,float metal,float smooth,Color emission=default){
        bool e=emission.maxColorComponent>0;
        var m=Template(e);m.name="Combat "+name;
        m.SetColor("_BaseColor",c);m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",smooth);
        if(e){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",emission);m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.None;}
        else{m.DisableKeyword("_EMISSION");m.SetColor("_EmissionColor",Color.black);}
        return m;
    }
    public static Material[] Palette{get{
        if(palette!=null&&palette[0])return palette;
        palette=new Material[PaletteSize];
        palette[Gunmetal]=Lit("gunmetal",new Color(.16f,.17f,.185f),.6f,.62f);
        palette[Jacket]=Lit("jacket",new Color(.52f,.42f,.29f),0,.24f);
        palette[Suit]=Lit("suit",new Color(.13f,.14f,.15f),.1f,.34f);
        palette[Paint]=Lit("paint",new Color(.42f,.43f,.37f),.3f,.45f);
        palette[Armour]=Lit("armour",new Color(.64f,.67f,.7f),.4f,.6f);
        palette[Amber]=Lit("amber",new Color(.25f,.12f,.02f),0,.9f,new Color(1,.42f,.06f)*5);
        palette[Cyan]=Lit("cyan",new Color(.02f,.2f,.25f),0,.9f,new Color(.12f,.78f,1)*5);
        palette[Red]=Lit("red",new Color(.25f,.02f,.01f),0,.9f,new Color(1,.05f,.02f)*7);
        palette[Leather]=Lit("leather",new Color(.26f,.17f,.1f),0,.38f);
        palette[Slate]=Lit("slate",new Color(.3f,.3f,.28f),.5f,.48f);
        palette[Polymer]=Lit("polymer",new Color(.075f,.08f,.085f),0,.42f);
        palette[Glove]=Lit("glove",new Color(.13f,.115f,.1f),0,.34f);
        palette[Accent]=Lit("accent",new Color(.55f,.5f,.42f),.9f,.65f);
        palette[Heat]=Lit("heat",new Color(.06f,.03f,.02f),0,.8f,new Color(1,.3f,.05f)*1.5f);
        palette[Dead]=Lit("dead lens",new Color(.02f,.02f,.02f),.2f,.9f);
        palette[Hazard]=Lit("hazard",new Color(.62f,.42f,.05f),.2f,.45f);
        palette[Steel]=Lit("steel",new Color(.42f,.44f,.46f),.75f,.6f);
        // viewmodel: worn cerakote over steel, matte polymer, gloves
        palette[VmCoat]=Vm("coat",new Color(.115f,.12f,.13f),.35f,.5f,new Color(.62f,.62f,.6f),1,.72f,1.1f,.55f,.7f);
        palette[VmPolymer]=Vm("polymer",new Color(.052f,.056f,.06f),0,.36f,new Color(.13f,.135f,.14f),0,.55f,.8f,.6f,.55f);
        palette[VmGrip]=Vm("grip",new Color(.05f,.053f,.056f),0,.3f,new Color(.12f,.12f,.125f),0,.5f,.7f,.7f,.5f,1.15f);
        palette[VmSteel]=Vm("steel",new Color(.34f,.35f,.36f),.85f,.62f,new Color(.7f,.7f,.69f),1,.8f,.6f,.5f,.5f);
        palette[VmAccent]=Vm("accent",new Color(.24f,.215f,.17f),.05f,.4f,new Color(.55f,.55f,.53f),1,.7f,1.2f,.6f,.5f);
        palette[VmGlove]=Vm("glove",new Color(.1f,.092f,.083f),0,.26f,new Color(.13f,.12f,.11f),0,.32f,.35f,.65f,.9f,.9f);
        palette[VmPad]=Vm("glove pad",new Color(.055f,.057f,.06f),0,.4f,new Color(.1f,.1f,.1f),0,.5f,.3f,.6f,.4f);
        palette[VmSleeve]=Vm("sleeve",new Color(.1f,.108f,.112f),0,.2f,new Color(.13f,.14f,.145f),0,.26f,.2f,.75f,1.2f,1.4f);
        palette[VmStrap]=Vm("strap",new Color(.24f,.17f,.105f),0,.34f,new Color(.36f,.28f,.2f),0,.42f,.8f,.6f,.9f);
        palette[VmDark]=Vm("dark",new Color(.018f,.018f,.02f),.4f,.35f,new Color(.04f,.04f,.04f),0,.4f,0,1,.3f);
        palette[VmDot]=Vm("sight dot",new Color(.25f,.12f,.02f),0,.9f,new Color(.25f,.12f,.02f),0,.9f,0,0,0);
        palette[VmDot].SetColor("_Emission",new Color(1,.5f,.1f)*6);
        palette[VmScreen]=Vm("screen",new Color(.02f,.02f,.02f),0,.9f,new Color(.02f,.02f,.02f),0,.9f,0,0,0);
        palette[VmScreen].SetColor("_Emission",new Color(1,.45f,.12f)*.35f);
        palette[VmGauge]=Vm("heat gauge",new Color(.05f,.03f,.02f),0,.85f,new Color(.05f,.03f,.02f),0,.85f,0,0,0);
        palette[VmGauge].SetFloat("_HeatMode",1);
        var glass=Resources.Load<Shader>("CombatViewmodelGlass");
        palette[VmGlass]=glass&&glass.isSupported?new Material(glass){name="Combat vm glass"}:Lit("vm glass",new Color(.02f,.04f,.05f),.2f,.95f);
        return palette;
    }}
    static Shader vmShader;
    public static Texture2D VmDetail,VmNormal,VmKnurl;
    // Viewmodel surface: base (colour, metallic, smoothness), worn-edge (colour, metallic, smoothness), wear, grime, micro-normal, knurl
    static Material Vm(string name,Color c,float metal,float smooth,Color edge,float edgeMetal,float edgeSmooth,float wear,float grime,float micro,float knurl=1){
        if(!vmShader)vmShader=Resources.Load<Shader>("CombatViewmodel");
        if(!vmShader||!vmShader.isSupported){var l=Lit("vm "+name,c,metal,smooth);return l;}
        VmTextures();
        var m=new Material(vmShader){name="Combat vm "+name};
        m.SetColor("_BaseColor",c);m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",smooth);
        m.SetColor("_EdgeColor",edge);m.SetFloat("_EdgeMetal",edgeMetal);m.SetFloat("_EdgeSmooth",edgeSmooth);
        m.SetFloat("_Wear",wear);m.SetFloat("_Grime",grime);m.SetFloat("_NormalStrength",micro);m.SetFloat("_KnurlStrength",knurl);
        m.SetTexture("_Detail",VmDetail);m.SetTexture("_DetailNormal",VmNormal);m.SetTexture("_KnurlNormal",VmKnurl);
        return m;
    }
    // tileable value noise on a period-p lattice
    static float Hash(int x,int y,int seed){unchecked{uint h=(uint)(x*374761393+y*668265263+seed*1442695041);h=(h^(h>>13))*1274126177u;return ((h^(h>>16))&0xffffff)/16777215f;}}
    static float Noise(float x,float y,int p,int seed){
        int x0=Mathf.FloorToInt(x),y0=Mathf.FloorToInt(y);float fx=x-x0,fy=y-y0;
        fx=fx*fx*(3-2*fx);fy=fy*fy*(3-2*fy);
        int X0=((x0%p)+p)%p,Y0=((y0%p)+p)%p,X1=(X0+1)%p,Y1=(Y0+1)%p;
        return Mathf.Lerp(Mathf.Lerp(Hash(X0,Y0,seed),Hash(X1,Y0,seed),fx),Mathf.Lerp(Hash(X0,Y1,seed),Hash(X1,Y1,seed),fx),fy);
    }
    static float Fbm(float u,float v,int p,int oct,int seed){float s=0,a=.5f,t=0;for(int o=0;o<oct;o++){s+=Noise(u*p,v*p,p,seed+o*17)*a;t+=a;a*=.5f;p*=2;}return s/t;}
    static Texture2D NormalFrom(float[] h,int n,float strength,string name){
        var t=new Texture2D(n,n,TextureFormat.RGBA32,true,true){wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4,name=name};
        var px=new Color32[n*n];
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            float dx=h[y*n+(x+1)%n]-h[y*n+(x+n-1)%n],dy=h[((y+1)%n)*n+x]-h[((y+n-1)%n)*n+x];
            var nn=new Vector3(-dx*strength,-dy*strength,1).normalized;
            px[y*n+x]=new Color32((byte)(nn.x*127.5f+127.5f),(byte)(nn.y*127.5f+127.5f),(byte)(nn.z*255),255);
        }
        t.SetPixels32(px);t.Apply(true,true);return t;
    }
    /// Generated viewmodel textures: detail masks (r blotches, g fine noise, b scratches, a grime), micro normal, knurl normal.
    public static void VmTextures(){
        if(VmDetail)return;
        const int N=256;
        var rnd=new System.Random(1234);
        var scratch=new float[N*N];
        for(int k=0;k<160;k++){ // short straight scratches, mostly along the barrel axis
            float x=(float)rnd.NextDouble()*N,y=(float)rnd.NextDouble()*N;
            float ang=(float)(rnd.NextDouble()<.7?(rnd.NextDouble()-.5)*.5:rnd.NextDouble()*Mathf.PI);
            float len=3+(float)rnd.NextDouble()*(rnd.NextDouble()<.1f?40:12);float depth=.25f+(float)rnd.NextDouble()*.75f;
            for(float s=0;s<len;s+=.5f){
                int px=((int)(x+Mathf.Cos(ang)*s)%N+N)%N,py=((int)(y+Mathf.Sin(ang)*s)%N+N)%N;
                float fade=Mathf.Sin(s/len*Mathf.PI);scratch[py*N+px]=Mathf.Max(scratch[py*N+px],depth*fade);
            }
        }
        var det=new Color32[N*N];var height=new float[N*N];
        for(int y=0;y<N;y++)for(int x=0;x<N;x++){
            float u=(float)x/N,v=(float)y/N;
            float blot=Fbm(u,v,4,5,11);
            float fine=Fbm(u,v,32,3,23);
            float grime=Fbm(u,v,8,4,37);
            float sc=scratch[y*N+x];
            det[y*N+x]=new Color32((byte)(Mathf.Clamp01((blot-.5f)*1.8f+.5f)*255),(byte)(fine*255),(byte)(sc*255),(byte)(grime*255));
            float grain=Fbm(u,v,128,1,51);
            height[y*N+x]=grain*.1f-sc*.07f;
        }
        VmDetail=new Texture2D(N,N,TextureFormat.RGBA32,true,true){wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4,name="Combat vm detail"};
        VmDetail.SetPixels32(det);VmDetail.Apply(true,true);
        VmNormal=NormalFrom(height,N,1.6f,"Combat vm micro normal");
        // knurl: diamond pyramids (crossed grooves), one diamond per tile edge-pair
        const int K=64;var kh=new float[K*K];
        for(int y=0;y<K;y++)for(int x=0;x<K;x++){
            float u=(x+.5f)/K*2,v=(y+.5f)/K*2;
            float a=Mathf.Abs(Mathf.Repeat(u+v,1)-.5f),b=Mathf.Abs(Mathf.Repeat(u-v,1)-.5f);
            kh[y*K+x]=Mathf.Min(a,b);
        }
        VmKnurl=NormalFrom(kh,K,22,"Combat vm knurl normal");
    }
    public static Material HeatInstance(){var m=new Material(Palette[Heat]);m.name="Combat heat (instance)";return m;}
    public static Material[] Set(int[] slots){
        string key=string.Join(",",slots);
        if(sets.TryGetValue(key,out var s)&&s[0])return s;
        var p=Palette;s=new Material[slots.Length];
        for(int i=0;i<slots.Length;i++)s[i]=p[slots[i]];
        sets[key]=s;return s;
    }
    public static Mesh Cached(string key,System.Func<Forge,Forge> build,out Material[] mats){
        if(meshes.TryGetValue(key,out var mesh)&&mesh&&sets.TryGetValue(key+"#",out mats)&&mats[0])return mesh;
        var f=build(new Forge());
        mesh=f.Build(key,out var slots);
        meshes[key]=mesh;mats=Set(slots);sets[key+"#"]=mats;
        return mesh;
    }
    static Material FxMat(bool additive){
        var m=new Material(Shader.Find(additive?"Hidden/Combat/Glow":"Hidden/Combat/Soot"));
        m.SetTexture("_MainTex",additive?GlowTex:SootTex);
        if(additive)m.SetFloat("_Intensity",5);
        m.renderQueue=additive?3100:2990;
        return m;
    }
    public static Material Glow{get{Textures();if(!glow)glow=FxMat(true);return glow;}}
    public static Material Soot{get{Textures();if(!soot)soot=FxMat(false);return soot;}}

    public static void Textures(){
        if(GlowTex)return;
        // R: soft halo, G: hot core
        GlowTex=new Texture2D(64,64,TextureFormat.RGBA32,false,true){wrapMode=TextureWrapMode.Clamp,name="Combat glow"};
        for(int y=0;y<64;y++)for(int x=0;x<64;x++){
            float u=(x+.5f)/32-1,v=(y+.5f)/32-1;float d=Mathf.Sqrt(u*u+v*v);
            float halo=Mathf.Pow(Mathf.Clamp01(1-d),2.2f);
            float core=Mathf.Pow(Mathf.Clamp01(1-d*2.1f),1.6f);
            GlowTex.SetPixel(x,y,new Color(halo,core,0,1));
        }
        GlowTex.Apply(false,true);
        SootTex=new Texture2D(64,64,TextureFormat.RGBA32,false,true){wrapMode=TextureWrapMode.Clamp,name="Combat soot"};
        var rnd=new System.Random(7);
        for(int y=0;y<64;y++)for(int x=0;x<64;x++){
            float u=(x+.5f)/32-1,v=(y+.5f)/32-1;float d=Mathf.Sqrt(u*u+v*v);
            float ang=Mathf.Atan2(v,u);
            float edge=.62f+.12f*Mathf.Sin(ang*5+1.3f)+.07f*Mathf.Sin(ang*11);
            float a=Mathf.Clamp01((edge-d)/.35f);a*=a;a*=.75f+.25f*(float)rnd.NextDouble();
            float core=Mathf.Clamp01(1-d*3.2f);
            SootTex.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(a+core*.3f)));
        }
        SootTex.Apply(false,true);
        // directional damage wedge: an arc segment, bright at the outside edge
        Wedge=new Texture2D(128,32,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,name="Combat wedge"};
        for(int y=0;y<32;y++)for(int x=0;x<128;x++){
            // a thin arc (bulging outward) that fades towards its ends
            float u=(x+.5f)/64-1;float yy=(y+.5f)/32;
            float arc=.62f+.3f*(1-u*u);
            float band=Mathf.Clamp01(1-Mathf.Abs(yy-arc)/.16f);
            float side=Mathf.Clamp01(1-Mathf.Pow(Mathf.Abs(u),2.5f));
            Wedge.SetPixel(x,y,new Color(1,1,1,band*band*side));
        }
        Wedge.Apply();
        Vignette=new Texture2D(128,128,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,name="Combat vignette"};
        for(int y=0;y<128;y++)for(int x=0;x<128;x++){
            float u=(x+.5f)/64-1,v=(y+.5f)/64-1;
            float d=Mathf.Sqrt(u*u*.9f+v*v*1.1f);
            Vignette.SetPixel(x,y,new Color(1,1,1,Mathf.Pow(Mathf.SmoothStep(0,1,(d-.62f)/.8f),1.4f)));
        }
        Vignette.Apply();
        Title=Resources.Load<Font>("Rajdhani-SemiBold");Body=Resources.Load<Font>("Barlow-Medium");
    }

    // procedural freight crate for Combat.Cover
    public static Mesh Crate(bool tall,out Material[] mats){
        return Cached(tall?"crate tall":"crate low",f=>{
            Vector3 s=tall?new Vector3(1.2f,.88f,.9f):new Vector3(1.3f,.95f,.8f);
            int stack=tall?2:1;
            for(int k=0;k<stack;k++){
                float y0=k*.9f;
                f.Box(Slate,new Vector3(0,y0+s.y*.5f,0),s-new Vector3(.04f,.02f,.04f),.05f);
                foreach(float sx in new[]{-1f,1f})foreach(float sz in new[]{-1f,1f})
                    f.Box(Gunmetal,new Vector3(sx*(s.x*.5f-.06f),y0+s.y*.5f,sz*(s.z*.5f-.06f)),new Vector3(.14f,s.y,.14f),.03f);
                f.Box(Hazard,new Vector3(0,y0+s.y*.72f,0),new Vector3(s.x+.012f,.07f,s.z+.012f),.01f);
                f.Box(Hazard,new Vector3(0,y0+s.y*.28f,0),new Vector3(s.x+.012f,.07f,s.z+.012f),.01f);
                f.Box(Gunmetal,new Vector3(0,y0+s.y*.5f,s.z*.5f+.005f),new Vector3(.36f,.2f,.03f),.01f);
                f.Box(Amber,new Vector3(0,y0+s.y*.5f,s.z*.5f+.022f),new Vector3(.22f,.025f,.01f),.004f);
            }
            return f;
        },out mats);
    }
}
