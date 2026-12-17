using UnityEngine;
using System.Collections.Generic;

// Procedural mesh builder: bevelled boxes, chamfered tubes and ellipsoids,
// accumulated into one mesh with one submesh per palette slot.
sealed class Forge {
    readonly List<Vector3> v=new List<Vector3>(4096);
    readonly List<Vector3> n=new List<Vector3>(4096);
    readonly List<Vector2> uv=new List<Vector2>(4096);
    readonly List<Color> col=new List<Color>(4096);
    readonly SortedDictionary<int,List<int>> subs=new SortedDictionary<int,List<int>>();
    Matrix4x4 frame=Matrix4x4.identity;
    public float BevelScale=1;
    // vertex masks read by the viewmodel shader (ignored by URP/Lit): r edge-wear multiplier, g knurl, b cavity (1 open), a heat zone / gauge position
    public float Wear=1,Knurl=0,Cavity=1,Glow=0;
    /// Default corner segments for Box (2 = rounded, 1 = single chamfer).
    public int BoxSeg=2;
    public int Vertices=>v.Count;
    static readonly float[] coords=new float[8];

    public Forge Frame(Matrix4x4 m){frame=m;return this;}
    public Matrix4x4 Current=>frame;
    List<int> Tris(int slot){
        if(!subs.TryGetValue(slot,out var t)){t=new List<int>();subs[slot]=t;}
        return t;
    }
    void Put(Vector3 p,Vector3 normal){
        p=frame.MultiplyPoint3x4(p);normal=frame.MultiplyVector(normal).normalized;
        v.Add(p);n.Add(normal);col.Add(new Color(Wear,Knurl,Cavity,Glow));
        var a=new Vector3(Mathf.Abs(normal.x),Mathf.Abs(normal.y),Mathf.Abs(normal.z));
        uv.Add(a.y>.6f?new Vector2(p.x,p.z)*3:a.x>.6f?new Vector2(p.z,p.y)*3:new Vector2(p.x,p.y)*3);
    }
    // Adds a triangle facing along its vertex normals (so mirrored frames and any winding work).
    void Tri(List<int> t,int a,int b,int c){
        var fn=Vector3.Cross(v[b]-v[a],v[c]-v[a]);
        if(Vector3.Dot(fn,n[a]+n[b]+n[c])<0){t.Add(a);t.Add(c);t.Add(b);}else{t.Add(a);t.Add(b);t.Add(c);}
    }
    int Axis(float h,float r,int seg){
        int k=0;
        if(r<=1e-5f){coords[k++]=-h;coords[k++]=h;return k;}
        for(int i=seg;i>=0;i--)coords[k++]=-(h-r+r*Mathf.Tan(Mathf.PI*.25f*i/seg));
        for(int i=0;i<=seg;i++)coords[k++]=h-r+r*Mathf.Tan(Mathf.PI*.25f*i/seg);
        return k;
    }
    // Rounded/bevelled box. taper scales X and Z of the top (+Y) end, skew shifts the top along Z.
    public void Box(int slot,Vector3 c,Vector3 size,float bevel,Quaternion rot,float taper=1,float skew=0,int seg=-1){
        if(seg<0)seg=BoxSeg;
        var h=size*.5f;
        bevel*=BevelScale;
        bevel=Mathf.Min(bevel,Mathf.Min(h.x,Mathf.Min(h.y,h.z))*.98f);
        var tris=Tris(slot);
        var inner=h-Vector3.one*bevel;
        float[] ax=new float[8],ay=new float[8];
        for(int f=0;f<6;f++){
            int axis=f/2;float sign=(f%2==0)?1:-1;
            int u=(axis+1)%3,w=(axis+2)%3;
            int cu=Axis(h[u],bevel,seg);for(int i=0;i<cu;i++)ax[i]=coords[i];
            int cw=Axis(h[w],bevel,seg);for(int i=0;i<cw;i++)ay[i]=coords[i];
            int start=v.Count;
            for(int j=0;j<cw;j++)for(int i=0;i<cu;i++){
                var p=Vector3.zero;p[axis]=sign*h[axis];p[u]=ax[i];p[w]=ay[j];
                var q=new Vector3(Mathf.Clamp(p.x,-inner.x,inner.x),Mathf.Clamp(p.y,-inner.y,inner.y),Mathf.Clamp(p.z,-inner.z,inner.z));
                var d=p-q;Vector3 nn;
                if(d.sqrMagnitude<1e-12f){nn=Vector3.zero;nn[axis]=sign;}else nn=d.normalized;
                var pos=q+nn*bevel;
                if(bevel<=1e-5f)pos=p;
                float t=(pos.y+h.y)/(2*h.y);
                float s=Mathf.Lerp(1,taper,t);
                pos.x*=s;pos.z=pos.z*s+skew*t;
                Put(c+rot*pos,rot*nn);
            }
            for(int j=0;j<cw-1;j++)for(int i=0;i<cu-1;i++){
                int a=start+j*cu+i,b=a+1,cc=a+cu,d2=cc+1;
                Tri(tris,a,b,cc);Tri(tris,b,d2,cc);
            }
        }
    }
    public void Box(int slot,Vector3 c,Vector3 size,float bevel){Box(slot,c,size,bevel,Quaternion.identity);}
    public void Box(int slot,Vector3 c,Vector3 size,float bevel,Vector3 euler,float taper=1){Box(slot,c,size,bevel,Quaternion.Euler(euler),taper);}
    // Box spanning two points (limb), cross-section w x d.
    public void Limb(int slot,Vector3 a,Vector3 b,float w,float d,float bevel=-1,float taper=1){
        var dir=b-a;float len=dir.magnitude;if(len<1e-4f)return;
        var rot=Quaternion.LookRotation(dir/len,Mathf.Abs(dir.normalized.y)>.95f?Vector3.forward:Vector3.up)*Quaternion.Euler(90,0,0);
        Box(slot,(a+b)*.5f,new Vector3(w,len,d),bevel<0?Mathf.Min(w,d)*.38f:bevel,rot,taper);
    }
    // Chamfered cylinder from a to b.
    public void Tube(int slot,Vector3 a,Vector3 b,float r,float chamfer,int sides=14,float r2=-1){
        if(r2<0)r2=r;
        var dir=b-a;float len=dir.magnitude;var z=dir/len;
        var x=Vector3.Cross(z,Mathf.Abs(z.y)>.9f?Vector3.right:Vector3.up).normalized;var y=Vector3.Cross(z,x);
        chamfer=Mathf.Min(chamfer,len*.45f,Mathf.Min(r,r2)*.9f);
        var tris=Tris(slot);
        // rings: (radius, distance along, normal-z weight)
        float[] rr={r-chamfer,r,r2,r2-chamfer};
        float[] zz={0,chamfer,len-chamfer,len};
        float[] nz={-.7f,-.15f,.15f,.7f};
        int ring0=v.Count;
        for(int k=0;k<4;k++)for(int s=0;s<=sides;s++){
            float ang=s*Mathf.PI*2/sides;var radial=x*Mathf.Cos(ang)+y*Mathf.Sin(ang);
            Put(a+z*zz[k]+radial*rr[k],(radial*(1-Mathf.Abs(nz[k]))+z*nz[k]).normalized);
        }
        for(int k=0;k<3;k++)for(int s=0;s<sides;s++){
            int i0=ring0+k*(sides+1)+s,i1=i0+1,j0=i0+sides+1,j1=j0+1;
            Tri(tris,i0,i1,j0);Tri(tris,i1,j1,j0);
        }
        for(int cap=0;cap<2;cap++){
            int center=v.Count;var cz=cap==0?-z:z;
            Put(cap==0?a:b,cz);
            int ringStart=v.Count;float rad=cap==0?rr[0]:rr[3];
            for(int s=0;s<=sides;s++){
                float ang=s*Mathf.PI*2/sides;var radial=x*Mathf.Cos(ang)+y*Mathf.Sin(ang);
                Put((cap==0?a:b)+radial*rad,cz);
            }
            for(int s=0;s<sides;s++){
                Tri(tris,center,ringStart+s,ringStart+s+1);
            }
        }
    }
    public void Ball(int slot,Vector3 c,Vector3 radii,Quaternion rot,int rings=10,int sides=16){
        var tris=Tris(slot);int start=v.Count;
        for(int i=0;i<=rings;i++){
            float th=Mathf.PI*i/rings;
            for(int s=0;s<=sides;s++){
                float ph=Mathf.PI*2*s/sides;
                var unit=new Vector3(Mathf.Sin(th)*Mathf.Cos(ph),Mathf.Cos(th),Mathf.Sin(th)*Mathf.Sin(ph));
                var p=Vector3.Scale(unit,radii);
                var nn=new Vector3(unit.x/radii.x,unit.y/radii.y,unit.z/radii.z).normalized;
                Put(c+rot*p,rot*nn);
            }
        }
        for(int i=0;i<rings;i++)for(int s=0;s<sides;s++){
            int a=start+i*(sides+1)+s,b=a+1,cc=a+sides+1,d=cc+1;
            Tri(tris,a,b,cc);Tri(tris,b,d,cc);
        }
    }
    public void Ball(int slot,Vector3 c,float r){Ball(slot,c,Vector3.one*r,Quaternion.identity);}

    // ---------------- profile-based primitives (viewmodels) ----------------

    static float Area(IList<Vector2> p){float a=0;for(int i=0;i<p.Count;i++){var q=p[i];var r=p[(i+1)%p.Count];a+=q.x*r.y-r.x*q.y;}return a*.5f;}
    /// Rounds the corners of a closed 2D polygon: radius r (clamped per corner), seg points per corner (1 = chamfer).
    public static Vector2[] Fillet(Vector2[] pts,float r,int seg=2,float[] radii=null){
        var o=new List<Vector2>();int n=pts.Length;
        for(int i=0;i<n;i++){
            var p=pts[i];var a=pts[(i+n-1)%n];var b=pts[(i+1)%n];
            float ri=radii!=null?radii[i]:r;
            var da=(a-p);var db=(b-p);float la=da.magnitude,lb=db.magnitude;
            if(ri<=1e-5f||la<1e-5f||lb<1e-5f){o.Add(p);continue;}
            da/=la;db/=lb;
            float ang=Mathf.Acos(Mathf.Clamp(Vector2.Dot(da,db),-1,1));
            if(ang>Mathf.PI-.02f){o.Add(p);continue;}
            float t=ri/Mathf.Tan(ang*.5f);t=Mathf.Min(t,la*.48f,lb*.48f);
            var s0=p+da*t;var s1=p+db*t;
            // quadratic bezier through the corner gives a smooth fillet
            for(int k=0;k<=seg;k++){float u=(float)k/seg;o.Add((1-u)*(1-u)*s0+2*u*(1-u)*p+u*u*s1);}
        }
        return o.ToArray();
    }
    static List<int> EarClip(IList<Vector2> p){
        var idx=new List<int>();for(int i=0;i<p.Count;i++)idx.Add(i);
        var res=new List<int>();int guard=0;
        bool ccw=Area(p)>0;
        while(idx.Count>3&&guard++<5000){
            bool cut=false;
            for(int k=0;k<idx.Count;k++){
                int ia=idx[(k+idx.Count-1)%idx.Count],ib=idx[k],ic=idx[(k+1)%idx.Count];
                var a=p[ia];var b=p[ib];var c=p[ic];
                float cr=(b.x-a.x)*(c.y-a.y)-(b.y-a.y)*(c.x-a.x);
                if(ccw?cr<=1e-9f:cr>=-1e-9f)continue;
                bool inside=false;
                for(int m=0;m<idx.Count&&!inside;m++){int im=idx[m];if(im==ia||im==ib||im==ic)continue;if(InTri(p[im],a,b,c))inside=true;}
                if(inside)continue;
                res.Add(ia);res.Add(ib);res.Add(ic);idx.RemoveAt(k);cut=true;break;
            }
            if(!cut){ // degenerate: fan the rest
                for(int k=1;k<idx.Count-1;k++){res.Add(idx[0]);res.Add(idx[k]);res.Add(idx[k+1]);}
                idx.Clear();break;
            }
        }
        if(idx.Count==3){res.Add(idx[0]);res.Add(idx[1]);res.Add(idx[2]);}
        return res;
    }
    static bool InTri(Vector2 p,Vector2 a,Vector2 b,Vector2 c){
        float d1=(p.x-b.x)*(a.y-b.y)-(a.x-b.x)*(p.y-b.y),d2=(p.x-c.x)*(b.y-c.y)-(b.x-c.x)*(p.y-c.y),d3=(p.x-a.x)*(c.y-a.y)-(c.x-a.x)*(p.y-a.y);
        bool neg=d1<0||d2<0||d3<0,pos=d1>0||d2>0||d3>0;return !(neg&&pos);
    }
    /// Side-profile extrusion: zy is a closed polygon in the (z,y) plane, extruded along X (width), with chamfered rims.
    /// smoothDeg: profile corners flatter than this are smooth-shaded.
    public void Prism(int slot,Vector3 c,Vector2[] zy,float width,float chamfer,Quaternion rot,float smoothDeg=38){
        var P=new List<Vector2>(zy);
        if(Area(P)<0)P.Reverse();
        int cnt=P.Count;float hw=width*.5f;chamfer=Mathf.Min(chamfer*BevelScale,hw*.9f);
        var en=new Vector2[cnt];
        for(int i=0;i<cnt;i++){var d=(P[(i+1)%cnt]-P[i]).normalized;en[i]=new Vector2(d.y,-d.x);}
        var Q=new Vector2[cnt];
        for(int i=0;i<cnt;i++){
            var n0=en[(i+cnt-1)%cnt];var n1=en[i];float dt=Vector2.Dot(n0,n1);
            var m=(n0+n1)/Mathf.Max(1+dt,.35f);
            Q[i]=P[i]-m*chamfer;
        }
        float cosS=Mathf.Cos(smoothDeg*Mathf.Deg2Rad);
        var tris=Tris(slot);
        System.Func<float,float,float,Vector3> At=(x,z,y)=>c+rot*new Vector3(x,y,z);
        for(int e=0;e<cnt;e++){
            int i0=e,i1=(e+1)%cnt;
            var nE=en[e];
            Vector2 nA=Vector2.Dot(en[(e+cnt-1)%cnt],nE)>cosS?(en[(e+cnt-1)%cnt]+nE).normalized:nE;
            Vector2 nB=Vector2.Dot(en[i1],nE)>cosS?(en[i1]+nE).normalized:nE;
            float[] xs={-hw,-hw+chamfer,hw-chamfer,hw};
            int start=v.Count;
            for(int r=0;r<4;r++){
                bool rim=r==0||r==3;float sx=r<2?-1:1;
                for(int k=0;k<2;k++){
                    var pt=rim?(k==0?Q[i0]:Q[i1]):(k==0?P[i0]:P[i1]);
                    var nn2=k==0?nA:nB;
                    var nn=new Vector3(0,nn2.y,nn2.x);
                    if(rim)nn=(nn+new Vector3(sx*1.6f,0,0)).normalized;
                    Put(At(xs[r],pt.x,pt.y),rot*nn);
                }
            }
            for(int r=0;r<3;r++){int a=start+r*2,b=a+1,cc=a+2,d=a+3;Tri(tris,a,b,cc);Tri(tris,b,d,cc);}
        }
        var ear=EarClip(Q);
        for(int side=0;side<2;side++){
            float x=side==0?-hw:hw;int start=v.Count;
            for(int i=0;i<cnt;i++)Put(At(x,Q[i].x,Q[i].y),rot*new Vector3(side==0?-1:1,0,0));
            for(int k=0;k<ear.Count;k+=3)Tri(tris,start+ear[k],start+ear[k+1],start+ear[k+2]);
        }
    }
    public void Prism(int slot,Vector3 c,Vector2[] zy,float width,float chamfer){Prism(slot,c,zy,width,chamfer,Quaternion.identity);}
    /// Surface of revolution around the axis a->(a+axis): rz = (radius, distance along axis), from the axis outward and back.
    public void Lathe(int slot,Vector3 a,Vector3 axis,Vector2[] rz,int sides=18,float smoothDeg=40,float startAng=0){
        var z=axis.normalized;
        var x=Vector3.Cross(z,Mathf.Abs(z.y)>.9f?Vector3.right:Vector3.up).normalized;var y=Vector3.Cross(z,x);
        int cnt=rz.Length;var sn=new Vector2[cnt-1];
        for(int i=0;i<cnt-1;i++){var d=rz[i+1]-rz[i];float l=d.magnitude;sn[i]=l<1e-7f?Vector2.zero:new Vector2(d.y,-d.x)/l;}
        float cosS=Mathf.Cos(smoothDeg*Mathf.Deg2Rad);
        var tris=Tris(slot);
        for(int s=0;s<cnt-1;s++){
            if(sn[s]==Vector2.zero)continue;
            Vector2 nA=s>0&&Vector2.Dot(sn[s-1],sn[s])>cosS?(sn[s-1]+sn[s]).normalized:sn[s];
            Vector2 nB=s<cnt-2&&Vector2.Dot(sn[s+1],sn[s])>cosS?(sn[s+1]+sn[s]).normalized:sn[s];
            int start=v.Count;
            for(int k=0;k<=sides;k++){
                float ang=startAng+k*Mathf.PI*2/sides;var radial=x*Mathf.Cos(ang)+y*Mathf.Sin(ang);
                Put(a+z*rz[s].y+radial*rz[s].x,(radial*nA.x+z*nA.y).normalized);
                Put(a+z*rz[s+1].y+radial*rz[s+1].x,(radial*nB.x+z*nB.y).normalized);
            }
            for(int k=0;k<sides;k++){int i0=start+k*2,i1=i0+1,j0=i0+2,j1=i0+3;Tri(tris,i0,j0,i1);Tri(tris,i1,j0,j1);}
        }
    }
    /// Generic swept surface: rings of `sides` points along a path. section(t, angle) gives the 2D cross-section point
    /// in the ring frame (x = side axis, y = up axis). refUp picks the ring's up axis. Normals from the grid.
    public void Sweep(int slot,Vector3[] path,System.Func<float,float,Vector2> section,Vector3 refUp,int sides=16,bool capStart=true,bool capEnd=true){
        int nv=path.Length;var pts=new Vector3[sides*nv];
        for(int j=0;j<nv;j++){
            var T=(path[Mathf.Min(j+1,nv-1)]-path[Mathf.Max(j-1,0)]).normalized;
            var S=Vector3.Cross(refUp,T).normalized;if(S.sqrMagnitude<1e-6f)S=Vector3.Cross(Vector3.right,T).normalized;
            var U=Vector3.Cross(T,S);
            float t=nv>1?(float)j/(nv-1):0;
            for(int i=0;i<sides;i++){var q=section(t,i*Mathf.PI*2/sides);pts[j*sides+i]=path[j]+S*q.x+U*q.y;}
        }
        Grid(slot,pts,sides,nv,capStart,capEnd);
    }
    /// Closed-ring grid (u wraps, v open). Normals by central differences, oriented away from each ring's centre.
    public void Grid(int slot,Vector3[] pts,int nu,int nv,bool capStart,bool capEnd){
        var tris=Tris(slot);int start=v.Count;
        var cen=new Vector3[nv];
        for(int j=0;j<nv;j++){var s=Vector3.zero;for(int i=0;i<nu;i++)s+=pts[j*nu+i];cen[j]=s/nu;}
        for(int j=0;j<nv;j++)for(int i=0;i<nu;i++){
            var p=pts[j*nu+i];
            var du=pts[j*nu+(i+1)%nu]-pts[j*nu+(i+nu-1)%nu];
            var dv=pts[Mathf.Min(j+1,nv-1)*nu+i]-pts[Mathf.Max(j-1,0)*nu+i];
            var nn=Vector3.Cross(du,dv);
            if(nn.sqrMagnitude<1e-14f)nn=p-cen[j];
            nn.Normalize();
            var outward=p-cen[j];
            if(outward.sqrMagnitude>1e-12f&&Vector3.Dot(nn,outward)<0)nn=-nn;
            else if(outward.sqrMagnitude<=1e-12f)nn=(j==0?cen[0]-cen[Mathf.Min(1,nv-1)]:cen[j]-cen[j-1]).normalized;
            Put(p,nn);
        }
        for(int j=0;j<nv-1;j++)for(int i=0;i<nu;i++){
            int a=start+j*nu+i,b=start+j*nu+(i+1)%nu,c=a+nu,d=b+nu;Tri(tris,a,b,c);Tri(tris,b,d,c);
        }
        for(int cap=0;cap<2;cap++){
            if(cap==0&&!capStart||cap==1&&!capEnd||nv<2)continue;
            int j=cap==0?0:nv-1;var dir=(cap==0?cen[0]-cen[1]:cen[nv-1]-cen[nv-2]).normalized;
            int cs=v.Count;
            for(int i=0;i<nu;i++)Put(pts[j*nu+i],dir);
            int center=v.Count;Put(cen[j],dir);
            for(int i=0;i<nu;i++)Tri(tris,center,cs+i,cs+(i+1)%nu);
        }
    }
    /// Tapered capsule from a (radius ra) to b (radius rb).
    public void Capsule(int slot,Vector3 a,Vector3 b,float ra,float rb,int sides=10,int hemi=3){
        var dir=b-a;float len=dir.magnitude;if(len<1e-6f){Ball(slot,a,Vector3.one*ra,Quaternion.identity,hemi*2,sides);return;}
        var z=dir/len;var x=Vector3.Cross(z,Mathf.Abs(z.y)>.9f?Vector3.right:Vector3.up).normalized;var y=Vector3.Cross(z,x);
        int rings=2*(hemi+1);var tris=Tris(slot);int start=v.Count;
        for(int k=0;k<rings;k++){
            bool second=k>hemi;float phi=second?(k-hemi-1)*Mathf.PI*.5f/hemi:-Mathf.PI*.5f+k*Mathf.PI*.5f/hemi;
            var c=second?b:a;float r=second?rb:ra;
            for(int s=0;s<=sides;s++){
                float ang=s*Mathf.PI*2/sides;var radial=x*Mathf.Cos(ang)+y*Mathf.Sin(ang);
                var nn=radial*Mathf.Cos(phi)+z*Mathf.Sin(phi);
                Put(c+nn*r,nn);
            }
        }
        for(int k=0;k<rings-1;k++)for(int s=0;s<sides;s++){
            int i0=start+k*(sides+1)+s,i1=i0+1,j0=i0+sides+1,j1=j0+1;Tri(tris,i0,i1,j0);Tri(tris,i1,j1,j0);
        }
    }
    /// Superellipse point: half-sizes (a,b), exponent e (2 = ellipse, larger = boxier).
    public static Vector2 Super(float ang,float a,float b,float e){
        float c=Mathf.Cos(ang),s=Mathf.Sin(ang);
        return new Vector2(a*Mathf.Sign(c)*Mathf.Pow(Mathf.Abs(c),2/e),b*Mathf.Sign(s)*Mathf.Pow(Mathf.Abs(s),2/e));
    }

    public Mesh Build(string name,out int[] slots){
        var m=new Mesh{name=name};
        if(v.Count>65000)m.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(v);m.SetNormals(n);m.SetUVs(0,uv);m.SetColors(col);
        m.subMeshCount=subs.Count;slots=new int[subs.Count];
        int k=0;foreach(var pair in subs){m.SetTriangles(pair.Value,k);slots[k]=pair.Key;k++;}
        m.RecalculateBounds();
        m.UploadMeshData(true);
        return m;
    }
}
