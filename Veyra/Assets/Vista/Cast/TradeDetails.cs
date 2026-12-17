using UnityEngine;
using V=UnityEngine.Vector3;

static class TradeDetails {
    public static void Fit(Rig rig){
        if(rig.p.id=="ivo")CastProps.Place("Ivo loupe",rig.anchor,V.zero,0,Goggles);
        if(rig.p.id=="talla")CastProps.Place("Talla receiver",rig.anchor,V.zero,0,Receiver);
        if(rig.p.id=="courier")CastProps.Place("Courier dressing",rig.anchor,new V(-.039f,-.026f,.0136f),0,Dressing);
    }
    static void Receiver(Loom mesh){
        var pad=Loom.Col(new Color(.09f,.085f,.076f),Loom.Leather);
        var housing=Loom.Col(new Color(.33f,.35f,.37f),Loom.Metal);
        var paint=Loom.Col(new Color(.63f,.29f,.12f),Loom.Paint);
        var lamp=Loom.Col(new Color(.25f,.81f,.92f),Loom.Glow);
        var c=new V(.073f,-.009f,-.049f);
        var q=Quaternion.Euler(4,12,2);
        mesh.Block(c,new V(.023f,.054f,.038f),q,pad,.57f);
        mesh.Block(c+new V(.009f,.002f,0),new V(.017f,.047f,.035f),q,housing,.45f);
        mesh.Block(c+new V(.008f,.004f,.016f),new V(.014f,.033f,.006f),q,paint,.32f);
        for(int i=0;i<3;i++)mesh.Block(c+new V(.010f,.012f-i*.004f,.020f),new V(.009f,.0018f,.002f),q,pad);
        mesh.Ball(c+new V(.009f,-.006f,.020f),.002f,5,8,lamp);
        V a=c+new V(.002f,-.017f,.011f);
        for(int i=1;i<=10;i++){
            float t=i*.1f;
            var b=c+new V(.002f-.037f*t*t,-.017f-.029f*t,.011f+.071f*t);
            mesh.Limb(a,b,.0017f,.0017f,housing,8);a=b;
        }
        mesh.Block(a,new V(.014f,.006f,.009f),Quaternion.Euler(0,33,10),pad,.58f);
    }
    static void Goggles(Loom mesh){
        var strap=Loom.Col(new Color(.19f,.12f,.082f),Loom.Leather);
        var brass=Loom.Col(new Color(.56f,.41f,.25f),Loom.Metal);
        var lens=Loom.Col(new Color(.079f,.114f,.133f),Loom.Gloss);
        mesh.Band(new V(0,.038f,-.061f),Quaternion.Euler(-9,0,0),.077f,.082f,.004f,.018f,40,strap);
        mesh.Limb(new V(-.016f,.05f,.036f),new V(.016f,.05f,.036f),.004f,.004f,brass);
        for(int sign=-1;sign<=1;sign+=2){
            var c=new V(sign*.034f,.05f,.026f);
            var q=Quaternion.Euler(72,sign*14,0);
            mesh.Ball(c,new V(.031f,.012f,.03f),q,12,28,strap);
            mesh.Band(c+q*V.up*.008f,q,.023f,.023f,.005f,.018f,32,brass);
            mesh.Band(c+q*V.up*.014f,q,.021f,.021f,.003f,.008f,32,strap);
            mesh.Ball(c+q*V.up*.016f,new V(.022f,.005f,.022f),q,12,28,lens);
            mesh.Band(c+q*V.up*.018f,q,.0205f,.0205f,.0009f,.0018f,40,brass);
            var steel=Loom.Col(new Color(.28f,.27f,.25f),Loom.Metal);
            mesh.Block(new V(.062f*sign,.047f,.009f),new V(.012f,.016f,.025f),Quaternion.Euler(0,sign*27,0),steel);
            for(int i=0;i<8;i++){
                float angle=i*Mathf.PI/4;
                mesh.Ball(c+q*new V(Mathf.Sin(angle)*.026f,.017f,Mathf.Cos(angle)*.026f),.00135f,4,7,brass);
            }
        }
    }
    static void Dressing(Loom mesh){
        var linen=Loom.Col(new Color(.81f,.72f,.59f),Loom.Cloth);
        var tape=Loom.Col(new Color(.68f,.59f,.48f),Loom.Cloth);
        var q=Quaternion.Euler(7,-23,-19);
        mesh.Block(V.zero,new V(.033f,.011f,.002f),q,linen);
        for(int i=-1;i<=1;i++)
            mesh.Block(q*new V(i*.011f,0,.0012f),new V(.0045f,.016f,.0013f),q,tape);
    }
}
