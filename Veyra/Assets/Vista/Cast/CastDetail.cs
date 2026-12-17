using UnityEngine;
using L=Loom;

static partial class CastBody {
    // All small parts share the existing per-person meshes and surface palette.
    static void Tailoring(L l,Persona p,float s,float t,float sh){
        var brass=C(new Color(.76f,.57f,.32f),L.Metal);
        var pewter=C(new Color(.58f,.59f,.56f),L.Metal);
        var leather=C(new Color(.16f,.13f,.11f),L.Leather);
        var thread=C(Mix(p.top,Color.white,.36f),L.Cloth);
        if(p.id=="sava" || p.id=="talla" || p.id=="courier"){
            var lining=C(Mul(p.top,.55f),L.Cloth);
            var shell=C(Mul(p.top,1.08f),L.Leather);
            float h=p.id=="sava"?.107f:.067f;
            // Collar tapers up and opens in a V below the chin.
            for(int side=-1;side<=1;side+=2){
                Vector3 At(int i,int j){
                    float u=j/18f,f=i/5f,a=Mathf.Lerp(.18f+.6f*f,3.16f,u);
                    float radius=.079f+(p.id=="sava"?.041f:.028f)*f;
                    return new Vector3(side*Mathf.Sin(a)*radius*s,
                        t+s*(-.039f+h*f+.043f*Mathf.Sin(u*Mathf.PI*.83f)),
                        s*(Mathf.Cos(a)*radius*1.14f-.008f));
                }
                l.Grid(6,18,At,(i,j,pt)=>i==5?lining:shell,false);
                // Line the open collar on its inside too.
                for(int j=0;j<18;j++){
                    var bottom=(At(0,j)+At(0,j+1))*.5f;
                    var top=(At(5,j)+At(5,j+1))*.5f;
                    var tangent=At(5,j+1)-At(5,j);
                    var rot=Quaternion.LookRotation(Vector3.Cross(tangent,top-bottom),top-bottom);
                    l.Block((bottom+top)*.5f,new Vector3(tangent.magnitude*1.21f,(top-bottom).magnitude,.005f*s),rot,lining,.25f,4,8);
                }
                for(int j=0;j<18;j++)
                    l.Limb(At(5,j),At(5,j+1),.003f*s,.003f*s,p.id=="sava"?brass:thread,6);
                l.Limb(At(0,0),At(5,0),.005f*s,.004f*s,lining,6);
            }
        }
        if(p.id=="courier" || p.id=="talla" || p.id=="ivo"){
            for(int side=-1;side<=1;side+=2){
                float depth=(p.female?.16f:.147f)*s*p.girth;
                var a=new Vector3(side*sh*.68f,t*.945f,.086f*s);
                var b=new Vector3(side*.096f*s,t*.68f,depth-.012f*s);
                var c=new Vector3(side*.089f*s,t*.5f,depth);
                var d=new Vector3(side*.094f*s,t*.11f,.096f*s*p.girth);
                void Strap(Vector3 from,Vector3 to){
                    var direction=to-from;
                    var rotation=Quaternion.LookRotation(Vector3.Cross(Vector3.right,direction),direction);
                    l.Block((from+to)*.5f,new Vector3(.041f*s,direction.magnitude+.008f*s,.014f*s),rotation,leather,.22f,4,8);
                    foreach(float edge in new[]{-.016f,.016f}){
                        var off=rotation*new Vector3(edge,0,-.007f)*s;
                        l.Limb(from+off,to+off,.0008f*s,.0008f*s,thread,5);
                    }
                }
                var shoulder=new Vector3(side*.119f*s,t*.84f,.109f*s*p.girth);
                Strap(a,shoulder);Strap(shoulder,b);Strap(b,c);Strap(c,d);
                var q=Quaternion.Euler(13,0,side*-5);
                l.Block(b,new Vector3(.052f,.045f,.021f)*s,q,pewter,.2f,5,8);
                l.Block(b+q*Vector3.forward*.011f*s,new Vector3(.039f,.026f,.006f)*s,q,leather,.18f,4,8);
                l.Block(b+q*Vector3.forward*.016f*s,new Vector3(.044f,.006f,.005f)*s,q,pewter,.2f,4,8);
                for(int j=1;j<=3;j++)l.Ball(Vector3.Lerp(c,d,.16f*j)+Vector3.forward*.008f*s,.003f*s,4,6,brass);
            }
        }
        if(p.id=="sava"||p.id=="officer"){
            l.Band(new Vector3(0,t+.051f*s,-.004f),Quaternion.Euler(-8,0,0),.075f*s,.07f*s,.002f*s,.005f*s,28,brass);
            for(int i=0;i<5;i++)
                l.Ball(new Vector3(-.034f*s,t*(.2f+.12f*i),(.109f+.015f*Mathf.Sin(Mathf.PI*i/4))*s*p.girth),.005f*s,5,8,brass);
            if(p.id=="officer")for(int i=0;i<3;i++)
                l.Block(new Vector3((.074f+.015f*i)*s,t*.72f,.112f*s),new Vector3(.011f,.029f,.009f)*s,Quaternion.Euler(-10,15,0),i==2?brass:pewter,.22f,4,6);
        }
        if(p.id=="ryn"){
            for(int side=-1;side<=1;side+=2){
                var a=new Vector3(side*.084f*s,t*.94f,.058f*s);
                var b=new Vector3(side*.105f*s,t*.62f,.14f*s);
                l.Limb(a,b,.013f*s,.011f*s,leather,8);
                l.Ball(b,.017f*s,7,12,pewter);
            }
        }
        if(p.id=="mira"){
            // A small brass star pinned to the hood.
            for(int i=0;i<5;i++)
                l.Limb(new Vector3(.062f,t*.67f/s,.104f)*s,new Vector3(.062f,t*.67f/s,.104f)*s+Quaternion.Euler(0,0,i*72)*Vector3.up*.019f*s,.007f*s,.001f*s,brass,6);
        }
    }
    static void HairAndFeatures(L l,Persona p,Vector3 hc,float rx,float ry,float rz,float s){
        var gold=C(new Color(.94f,.73f,.38f),L.Metal);
        var radius=new Vector3(rx,ry,rz);
        Vector3 At(float x,float y){
            var d=new Vector3(x,y,Mathf.Sqrt(Mathf.Max(0,1-x*x-y*y)));
            return hc+Vector3.Scale(HeadShape(d,p),radius);
        }
        for(int side=-1;side<=1;side+=2){
            l.Ball(At(.082f*side,-.385f),new Vector3(.0042f,.0019f,.0028f)*s,Quaternion.Euler(14,side*12,side*8),5,8,C(Mul(p.skin,.31f),L.Skin));
            if(p.earrings){
                var stud=hc+new Vector3(side*rx*1.04f,-.28f*ry,-.03f*rz);
                l.Limb(stud,stud-Vector3.up*.049f*s,.0012f*s,.002f*s,gold,6);
                l.Ball(stud,.004f*s,5,8,gold);
            }
        }
        if(p.id=="courier"){
            var rot=Quaternion.Euler(7,-31,-24);
            var cheek=At(-.51f,-.24f)+Vector3.forward*.003f*s;
            var linen=C(new Color(.82f,.76f,.64f),L.Cloth);
            l.Block(cheek,new Vector3(.041f,.013f,.004f)*s,rot,linen,.24f,5,8);
            for(int i=-1;i<=1;i++)
                l.Block(cheek+rot*new Vector3(.013f*i,0,.002f)*s,new Vector3(.004f,.019f,.002f)*s,rot,linen,.2f,4,6);
        }
        if(p.beard){
            var ash=C(new Color(.51f,.47f,.43f),L.Hair);
            for(int side=-1;side<=1;side+=2){
                l.Ball(At(side*.21f,-.535f)+Vector3.forward*.004f*s,new Vector3(.024f,.009f,.012f)*s,Quaternion.Euler(0,side*15,side*-15),8,14,ash);
                for(int i=0;i<14;i++){
                    float f=i/13f;
                    var start=At(side*(.64f-.6f*f),-.34f-.43f*f);
                    var tip=start+new Vector3(-side*.009f,-.043f-.006f*Mathf.Sin(i*7),.001f)*s;
                    var streak=C(Mul(p.hair,.99f+f*.51f+.12f*Mathf.Cos(i*11)),L.Hair);
                    l.Limb(start,tip,.011f*s,.003f*s,streak,7,.9f,2);
                }
            }
        }
        if(p.cap)return;
        if(p.id=="talla"||p.id=="sava"||p.id=="ryn"){
            for(int i=0;i<14;i++){
                float a=(i-6.5f)*.215f;
                float f=Mathf.Sin(a*3.2f),side=Mathf.Sign(a);
                bool swept=p.id=="sava";
                var pos=hc+new Vector3(Mathf.Sin(a)*rx*(swept?1.07f:1f),Mathf.Cos(a)*ry,
                      rz*(.14f+.32f*Mathf.Cos(a)+.13f*f));
                float thickness=(p.id=="talla"?.024f:.021f)+.006f*f;
                var tint=C(Mul(p.hair,.91f+.17f*f),L.Hair);
                l.Shell(pos,new Vector3(thickness,thickness*1.47f,thickness*1.54f)*s,
                    Quaternion.Euler(-17,side*17,swept?42:-a*42+23*f),10,14,tint,
                    d=>d*(1+.085f*Mathf.Sin(9*d.x+2*d.z)*Mathf.Sin(6*d.y)));
            }
        }
        // Locks follow arcs over the scalp. Stagger length and value to break up the silhouette.
        for(int i=0;i<32;i++){
            float a=i*Mathf.PI/16;
            var tint=C(Mul(p.hair,.83f+.35f*Mathf.Abs(Mathf.Sin(i*9.2f))),L.Hair);
            bool curl=p.style==HairStyle.Curly;
            float stop=1.88f-.68f*Mathf.Cos(a)+.092f*Mathf.Sin(11*a);
            if(p.style==HairStyle.Bob)stop+=.3f*(1-Mathf.Cos(a));
            if(p.id=="courier")stop+=.38f*Mathf.Pow(Mathf.Abs(Mathf.Sin(i*3.7f)),3);
            Vector3 prev=Vector3.zero;
            for(int j=0;j<=7;j++){
                float f=j/7f,b=.23f+f*(stop-.23f);
                float phi=a+(1-f)*(p.id=="sava"?1.05f:.35f)+(curl?.115f*Mathf.Sin(j*1.95f+i):0);
                float wave=curl?.06f*Mathf.Sin(2.1f*j+i):0;
                var d=new Vector3(Mathf.Sin(phi)*Mathf.Sin(b),Mathf.Cos(b),Mathf.Cos(phi)*Mathf.Sin(b));
                var at=hc+Vector3.Scale(d,radius)*(1.09f+wave+.04f*(1-f));
                if(j>0)l.Limb(prev,at,.009f*s,(j==7?.001f:.0095f)*s,tint,6,.8f,1);
                prev=at;
            }
        }
    }
}
