using UnityEngine;
using System;
using System.Collections.Generic;

// Smooth procedural mesh builder for the cast: every primitive is a parametric grid (lathe, loft, deformed shell,
// superellipsoid) with vertex colour (rgb albedo, alpha = surface class) and metre-scaled UVs for the detail map.
// Normals come from grid differences so deformed shapes shade smoothly.
sealed class Loom {
    readonly List<Vector3> v=new List<Vector3>(8192),n=new List<Vector3>(8192);
    readonly List<Color32> c=new List<Color32>(8192);
    readonly List<Vector2> uv=new List<Vector2>(8192);
    readonly List<int> t=new List<int>(24000);
    public Matrix4x4 M=Matrix4x4.identity;
    public int Triangles=>t.Count/3;
    public float SegLen=.08f;
    // surface classes (see CastFigure.shader)
    public const int Skin=0,Cloth=1,Leather=2,Paint=3,Metal=4,Hair=5,Gloss=6,Glow=7;
    public static Color32 Col(Color col,int cls){var g=(Color32)col;g.a=(byte)Mathf.RoundToInt(cls/7f*255);return g;}

    // Core: rows x (cols+1) grid of points; u wraps around when closed. Normals from central differences.
    public void Grid(int rows,int cols,Func<int,int,Vector3> pos,Func<int,int,Vector3,Color32> paint,bool closed=true,Func<int,int,Vector3,bool> keep=null,float uScale=1,float vScale=1){
        int W=cols+1;var P=new Vector3[rows*W];
        for(int r=0;r<rows;r++)for(int k=0;k<W;k++)P[r*W+k]=pos(r,closed&&k==cols?0:k);
        var N=new Vector3[P.Length];var centroid=Vector3.zero;foreach(var p in P)centroid+=p;centroid/=P.Length;
        float outward=0;
        for(int r=0;r<rows;r++)for(int k=0;k<W;k++){
            Vector3 du,dv;
            int k0=k-1,k1=k+1;
            if(closed){if(k0<0)k0=cols-1;if(k1>cols)k1=1;}else{k0=Mathf.Max(k0,0);k1=Mathf.Min(k1,cols);}
            du=P[r*W+k1]-P[r*W+k0];
            int r0=Mathf.Max(r-1,0),r1=Mathf.Min(r+1,rows-1);
            dv=P[r1*W+k]-P[r0*W+k];
            var nn=Vector3.Cross(dv,du);
            if(nn.sqrMagnitude<1e-14f){ // pole: average ring neighbour directions
                int rr=r==0?1:rows-2;var ring=Vector3.zero;for(int q=0;q<cols;q++)ring+=P[rr*W+q];ring/=cols;
                nn=P[r*W+k]-ring;
            }
            // Vector3.normalized drops vectors below 1e-5. Cross products on
            // eyelids and fine stitching routinely fall below that threshold.
            N[r*W+k]=nn.sqrMagnitude>1e-20f?nn/Mathf.Sqrt(nn.sqrMagnitude):Vector3.up;
            outward+=Vector3.Dot(N[r*W+k],P[r*W+k]-centroid);
        }
        bool flip=outward<0;
        int start=v.Count;
        // metre-based UV lengths
        var ul=new float[W];var vl=new float[rows];
        int mid=rows/2;for(int k=1;k<W;k++)ul[k]=ul[k-1]+(P[mid*W+k]-P[mid*W+k-1]).magnitude;
        int mc=cols/4;for(int r=1;r<rows;r++)vl[r]=vl[r-1]+(P[r*W+mc]-P[(r-1)*W+mc]).magnitude;
        var alive=new bool[P.Length];
        for(int r=0;r<rows;r++)for(int k=0;k<W;k++){
            int i=r*W+k;var nn=flip?-N[i]:N[i];
            alive[i]=keep==null||keep(r,k,P[i]);
            v.Add(M.MultiplyPoint3x4(P[i]));n.Add(M.MultiplyVector(nn).normalized);
            c.Add(paint(r,k,P[i]));uv.Add(new Vector2(ul[k]*uScale,vl[r]*vScale));
        }
        for(int r=0;r<rows-1;r++)for(int k=0;k<cols;k++){
            int a=r*W+k,b=a+1,cc=a+W,d=cc+1;
            if(keep!=null&&!(alive[a]&&alive[b]&&alive[cc]&&alive[d]))continue;
            a+=start;b+=start;cc+=start;d+=start;
            if(!flip){t.Add(a);t.Add(cc);t.Add(b);t.Add(b);t.Add(cc);t.Add(d);}
            else{t.Add(a);t.Add(b);t.Add(cc);t.Add(b);t.Add(d);t.Add(cc);}
        }
    }
    static Func<int,int,Vector3,Color32> Flat(Color32 col)=>(r,k,p)=>col;

    // Deformable ellipsoid shell. deform gets the unit direction and returns a local point (before radii scaling).
    // Density warp: W(t) packs samples around t0 (k in 0..1 = strength), keeps W(0)=0 and W(1)=1.
    public static float Warp(float t,float t0,float k)=>k<=0?t:t-k/(2*Mathf.PI)*(Mathf.Sin(2*Mathf.PI*(t-t0))+Mathf.Sin(2*Mathf.PI*t0));
    public float WarpT0=.5f,WarpK=0,WarpPhiK=0;   // for Shell: dense latitude band and dense front (+Z)
    public void Shell(Vector3 center,Vector3 radii,Quaternion rot,int rings,int sides,Color32 col,Func<Vector3,Vector3> deform=null,Func<Vector3,Color32> paint=null,Func<Vector3,bool> keep=null){
        var dirs=new Vector3[(rings+1)*(sides+1)];
        float wt=WarpT0,wk=WarpK,wp=WarpPhiK;
        Grid(rings+1,sides,(r,k)=>{
            float th=Mathf.PI*Warp((float)r/rings,wt,wk),ph=Mathf.PI*2*Warp((float)k/sides,0,wp);
            var d=new Vector3(Mathf.Sin(th)*Mathf.Sin(ph),Mathf.Cos(th),Mathf.Sin(th)*Mathf.Cos(ph));
            dirs[r*(sides+1)+k]=d;
            var p=deform!=null?deform(d):d;
            return center+rot*Vector3.Scale(p,radii);
        },(r,k,p)=>paint!=null?paint(dirs[r*(sides+1)+(k==sides?0:k)]):col,true,
        keep==null?null:(Func<int,int,Vector3,bool>)((r,k,p)=>keep(dirs[r*(sides+1)+(k==sides?0:k)])));
    }
    public void Ball(Vector3 center,Vector3 radii,Quaternion rot,int rings,int sides,Color32 col)=>Shell(center,radii,rot,rings,sides,col);
    public void Ball(Vector3 center,float r,int rings,int sides,Color32 col)=>Shell(center,Vector3.one*r,Quaternion.identity,rings,sides,col);

    // Superellipsoid (rounded box). e: 1 = ellipsoid, small (0.15-0.3) = box with soft edges.
    public void Block(Vector3 center,Vector3 size,Quaternion rot,Color32 col,float e=.25f,int rings=8,int sides=12,float taper=1){
        var h=size*.5f;
        Grid(rings+1,sides,(r,k)=>{
            float th=Mathf.PI*r/rings-Mathf.PI*.5f,ph=Mathf.PI*2*k/sides;
            float ct=Mathf.Cos(th),st=Mathf.Sin(th),cp=Mathf.Cos(ph),sp=Mathf.Sin(ph);
            float x=S(ct,e)*S(sp,e),y=S(st,e),z=S(ct,e)*S(cp,e);
            float tp=Mathf.Lerp(1,taper,(y+1)*.5f);
            return center+rot*new Vector3(x*h.x*tp,-y*h.y,z*h.z*tp);
        },Flat(col));
    }
    static float S(float x,float e)=>Mathf.Sign(x)*Mathf.Pow(Mathf.Abs(x),e);

    public struct Ring{public Vector3 c;public Quaternion q;public float rx,rz,e;public Color32 col;
        public Ring(Vector3 center,float x,float z,Color32 colour,float squareness=1){c=center;q=Quaternion.identity;rx=x;rz=z;e=squareness;col=colour;}}
    // Loft through rings (ring local X/Z plane, Y = path direction). Rings with radius ~0 close the ends.
    // ring.e > 1 squares the section (superellipse exponent 2/e^-1).
    public void Loft(IList<Ring> rings,int sides,Func<int,float,Color32> paint=null,float phase=0){
        Grid(rings.Count,sides,(r,k)=>{
            var g=rings[r];float a=Mathf.PI*2*k/sides+phase;
            float ca=Mathf.Cos(a),sa=Mathf.Sin(a);
            float x=g.e==1?sa:S(sa,1/g.e),z=g.e==1?ca:S(ca,1/g.e);
            return g.c+g.q*new Vector3(x*g.rx,0,z*g.rz);
        },(r,k,p)=>paint!=null?paint(r,(float)k/sides):rings[r].col);
    }
    // Capsule-like limb from a to b with radii ra, rb and rounded ends. squash scales depth (z) of the section.
    public void Limb(Vector3 a,Vector3 b,float ra,float rb,Color32 col,int sides=12,float squash=1,int cap=3,Func<float,float> bulge=null,Color32? endCol=null){
        var dir=b-a;float len=dir.magnitude;if(len<1e-5f)return;
        var q=Quaternion.FromToRotation(Vector3.up,dir/len);
        var list=new List<Ring>();
        for(int i=cap;i>=1;i--){float an=Mathf.PI*.5f*i/cap;list.Add(Rg(a-dir/len*Mathf.Sin(an)*ra*.8f,ra*Mathf.Cos(an),squash,q,col));}
        int seg=Mathf.Max(2,Mathf.CeilToInt(len/SegLen));
        for(int i=0;i<=seg;i++){float f=(float)i/seg;float r=Mathf.Lerp(ra,rb,f)*(bulge!=null?bulge(f):1);list.Add(Rg(a+dir*f,r,squash,q,i==seg&&endCol.HasValue?endCol.Value:col));}
        for(int i=1;i<=cap;i++){float an=Mathf.PI*.5f*i/cap;list.Add(Rg(b+dir/len*Mathf.Sin(an)*rb*.8f,rb*Mathf.Cos(an)+(i==cap?0:0),squash,q,endCol??col));}
        Loft(list,sides);
    }
    static Ring Rg(Vector3 c,float r,float squash,Quaternion q,Color32 col)=>new Ring(c,Mathf.Max(r,0),Mathf.Max(r,0)*squash,col){q=q};
    // Lathe around local Y: profile (radius, height) pairs.
    public void Lathe(Vector3 c,Quaternion rot,IList<Vector2> profile,int sides,Color32 col,float squash=1){
        var list=new List<Ring>();foreach(var p in profile)list.Add(new Ring(c+rot*new Vector3(0,p.y,0),p.x,p.x*squash,col){q=rot});
        Loft(list,sides);
    }
    // Torus-like band (belt, collar, strap ring) around local Y.
    public void Band(Vector3 c,Quaternion rot,float rx,float rz,float tube,float height,int sides,Color32 col){
        var list=new List<Ring>{
            new Ring(c+rot*new Vector3(0,-height*.5f,0),rx,rz,col){q=rot},
            new Ring(c+rot*new Vector3(0,-height*.5f,0),rx+tube,rz+tube,col){q=rot},
            new Ring(c+rot*new Vector3(0,height*.5f,0),rx+tube,rz+tube,col){q=rot},
            new Ring(c+rot*new Vector3(0,height*.5f,0),rx,rz,col){q=rot}};
        Loft(list,sides);
    }
    public Mesh Build(string name){
        var m=new Mesh{name=name};
        if(v.Count>65000)m.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v);m.SetNormals(n);m.SetColors(c);m.SetUVs(0,uv);m.SetTriangles(t,0);
        m.RecalculateTangents();m.RecalculateBounds();m.UploadMeshData(true);
        return m;
    }
}
