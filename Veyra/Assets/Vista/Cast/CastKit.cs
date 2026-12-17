using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

// Shared runtime assets for the cast. Everything uses at most four materials:
// Figure (every opaque body and prop, vertex coloured), Holo amber (Sava), Holo cyan (Ryn), Frost (pod lid).
static class CastKit {
    static Material figure,amber,cyan,frost;
    static Texture2D detail;
    static readonly Dictionary<string,Mesh> meshes=new Dictionary<string,Mesh>();

    public static Mesh Cached(string key,System.Action<Loom> build){
        if(meshes.TryGetValue(key,out var m)&&m)return m;
        var l=new Loom{SegLen=SegLen};build(l);m=l.Build("Cast "+key);meshes[key]=m;Tris+=l.Triangles;
        return m;
    }
    public static int Tris;
    public static float SegLen=.08f;
    public static int TriangleCount(Mesh m){int s=0;for(int i=0;i<m.subMeshCount;i++)s+=(int)m.GetIndexCount(i)/3;return s;}

    static Shader Find(string name){
        var s=Shader.Find(name);
        if(!s)Debug.LogWarning("Cast: shader "+name+" missing, falling back to URP Lit");
        return s?s:Shader.Find("Universal Render Pipeline/Lit");
    }
    public static Material Figure{get{
        if(figure)return figure;
        figure=new Material(Find("Cast/Figure")){name="Cast figure",enableInstancing=false};
        figure.SetTexture("_Detail",Detail);
        return figure;
    }}
    static Material Holo(string name,Color c){
        var m=new Material(Find("Cast/Holo")){name=name};
        m.SetColor("_Color",c);m.renderQueue=3050;
        return m;
    }
    public static Material Amber{get{if(!amber)amber=Holo("Cast holo amber",new Color(2.2f,1.05f,.28f,1));return amber;}}
    public static Material Cyan{get{if(!cyan)cyan=Holo("Cast holo cyan",new Color(.35f,1.5f,2.0f,1));return cyan;}}
    public static Material Frost{get{
        if(frost)return frost;
        frost=Holo("Cast frost",new Color(.78f,.9f,1f,.85f));
        frost.SetFloat("_Frost",1);frost.SetFloat("_Src",(float)BlendMode.One);frost.SetFloat("_Dst",(float)BlendMode.OneMinusSrcAlpha);
        frost.renderQueue=3000;
        return frost;
    }}

    // Tileable 128x128 detail: R,G = surface slope (weave + fine grain), B = cavity. Linear, mipmapped.
    public static Texture2D Detail{get{
        if(detail)return detail;
        const int N=128;
        var h=new float[N*N];var rnd=new System.Random(41);
        var noise=new float[N*N];for(int i=0;i<noise.Length;i++)noise[i]=(float)rnd.NextDouble();
        float Noise(int x,int y)=>noise[((y%N+N)%N)*N+((x%N+N)%N)];
        float Smooth(float fx,float fy,int cell){
            int x0=Mathf.FloorToInt(fx/cell),y0=Mathf.FloorToInt(fy/cell);float tx=fx/cell-x0,ty=fy/cell-y0;
            tx=tx*tx*(3-2*tx);ty=ty*ty*(3-2*ty);int w=N/cell;
            float a=Noise((x0%w)*cell,(y0%w)*cell),b=Noise(((x0+1)%w)*cell,(y0%w)*cell),c=Noise((x0%w)*cell,((y0+1)%w)*cell),d=Noise(((x0+1)%w)*cell,((y0+1)%w)*cell);
            return Mathf.Lerp(Mathf.Lerp(a,b,tx),Mathf.Lerp(c,d,tx),ty);
        }
        for(int y=0;y<N;y++)for(int x=0;x<N;x++){
            // plain weave: alternating over/under threads, 16 threads across
            float u=x/(float)N*16*Mathf.PI*2,v=y/(float)N*16*Mathf.PI*2;
            float warp=Mathf.Sin(u)*.5f+.5f,weft=Mathf.Sin(v)*.5f+.5f;
            bool over=((x*16/N)+(y*16/N))%2==0;
            float weave=over?Mathf.Pow(Mathf.Sin(v*.5f+.0f)*.5f+.5f,.6f)*warp:Mathf.Pow(Mathf.Sin(u*.5f)*.5f+.5f,.6f)*weft;
            float grain=Smooth(x,y,8)*.55f+Smooth(x,y,4)*.3f+Noise(x,y)*.15f;
            h[y*N+x]=weave*.55f+grain*.45f;
        }
        detail=new Texture2D(N,N,TextureFormat.RGBA32,true,true){name="Cast detail",wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=2};
        var px=new Color32[N*N];
        for(int y=0;y<N;y++)for(int x=0;x<N;x++){
            float dx=h[y*N+(x+1)%N]-h[y*N+(x+N-1)%N],dy=h[((y+1)%N)*N+x]-h[((y+N-1)%N)*N+x];
            px[y*N+x]=new Color32((byte)Mathf.Clamp(128-dx*300,0,255),(byte)Mathf.Clamp(128-dy*300,0,255),(byte)Mathf.Clamp(h[y*N+x]*200+28,0,255),255);
        }
        detail.SetPixels32(px);detail.Apply(true,true);
        return detail;
    }}
}
