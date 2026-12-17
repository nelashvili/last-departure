using UnityEngine;

// Combat HUD (IMGUI), drawn only when armed (not holstered) and not Suspended.
// Uses the story HUD's palette and its unit = min(w/1280, h/720) scaling, inside a 5% safe area.
public sealed partial class Arsenal {
    struct Hit{public Vector3 from;public float life;}
    readonly Hit[] hits=new Hit[6];int hitNext;
    float hitMark,flashHurt;bool hitKill;
    GUIStyle label;
    static readonly Color pearl=new Color(.95f,.96f,.93f),gold=new Color(1,.715f,.29f),dim=new Color(.66f,.77f,.8f),night=new Color(.006f,.017f,.029f,.95f);
    static readonly Color danger=new Color(1,.24f,.16f);
    static readonly string[] names={"B L A S T E R","S C A T T E R   B L A S T E R"};
    static readonly string[] keys={"1","2"};

    void Indicate(Vector3 from){hits[hitNext]=new Hit{from=from,life=1.2f};hitNext=(hitNext+1)%hits.Length;}
    float unit=>Mathf.Min(Screen.width/1280f,Screen.height/720f);
    static void Box(float x,float y,float w,float h,Color c){GUI.color=c;GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);}
    void Txt(float x,float y,float w,float h,string s,int size,Color c,bool big,TextAnchor a){
        label.font=big?Kit.Title:Kit.Body;label.fontSize=size;label.alignment=a;GUI.color=c;GUI.Label(new Rect(x,y,w,h),s,label);
    }
    internal bool HudWanted=>Eye&&!holstered&&!HideHud&&!Combat.Suspended&&isActiveAndEnabled;
    internal void DrawHud(){
        if(!HudWanted||Event.current.type!=EventType.Repaint)return;
        if(label==null){label=new GUIStyle(GUIStyle.none);label.normal.textColor=Color.white;}
        GUI.depth=10;
        var saved=GUI.matrix;float u=unit;
        GUI.matrix=Matrix4x4.Scale(new Vector3(u,u,1));
        float w=Screen.width/u,h=Screen.height/u;
        float cx=w*.5f,cy=h*.5f;
        float healthK=Health/MaxHealth;
        // low health vignette + hurt flash (full screen, under everything else)
        float low=Mathf.Clamp01((.55f-healthK)/.45f);
        float pulse=low>0?.85f+.15f*Mathf.Sin(Time.unscaledTime*(3+low*4)):0;
        float vig=Mathf.Clamp01(low*.42f*pulse+flashHurt*.22f+(Down?.5f:0));
        if(vig>.005f){GUI.color=new Color(.42f,.015f,.01f,vig);GUI.DrawTexture(new Rect(0,0,w,h),Kit.Vignette);}
        // directional damage wedges
        var fwd=Eye.transform.forward;fwd.y=0;
        for(int i=0;i<hits.Length;i++){
            if(hits[i].life<=0)continue;
            var to=hits[i].from-transform.position;to.y=0;
            float ang=Vector3.SignedAngle(fwd,to,Vector3.up);
            float a=Mathf.Clamp01(hits[i].life/.8f);
            var m=GUI.matrix;
            GUIUtility.RotateAroundPivot(ang,new Vector2(cx*u,cy*u));
            GUI.color=new Color(1,.22f,.12f,.95f*a);
            GUI.DrawTexture(new Rect(cx-80,cy-196,160,30),Kit.Wedge);
            GUI.matrix=m;
        }
        if(!Down){
            // crosshair: four ticks that bloom with spread
            int wi=(int)shown;var g=guns[wi];
            float spread=(aiming?g.adsSpread:g.spread)+bloom+speed*(aiming?.12f:.35f);
            float gap=3+spread*Screen.height/u/Eye.fieldOfView*.9f;
            gap=Mathf.Min(gap,60);
            float alpha=Mathf.Lerp(.85f,.35f,adsT)*(1-lower);
            var c=venting[wi]?new Color(danger.r,danger.g,danger.b,alpha*.8f):new Color(pearl.r,pearl.g,pearl.b,alpha);
            var shadow=new Color(0,0,0,alpha*.35f);
            float len=g.pellets>1?5:6,th=1.5f;
            Box(cx-.75f-0,cy-gap-len+1,th+1,len,shadow);
            Box(cx-th*.5f,cy-gap-len,th,len,c);Box(cx-th*.5f,cy+gap,th,len,c);
            Box(cx-gap-len,cy-th*.5f,len,th,c);Box(cx+gap,cy-th*.5f,len,th,c);
            Box(cx-1,cy-1,2,2,new Color(c.r,c.g,c.b,c.a*.9f));
            if(g.pellets>1){Box(cx-gap-len,cy-gap-len,3,1.2f,c);Box(cx+gap+len-3,cy-gap-len,3,1.2f,c);Box(cx-gap-len,cy+gap+len,3,1.2f,c);Box(cx+gap+len-3,cy+gap+len,3,1.2f,c);}
            // hit marker
            if(hitMark>0){
                float k=Mathf.Clamp01(hitMark/.16f);
                var hc=hitKill?new Color(gold.r,gold.g,gold.b,k):new Color(1,1,1,k*.95f);
                var m=GUI.matrix;
                GUIUtility.RotateAroundPivot(45,new Vector2(cx*u,cy*u));
                float o=7+(hitKill?3:0)*(1-k),l=hitKill?9:7;
                Box(cx-1,cy-o-l,2,l,hc);Box(cx-1,cy+o,2,l,hc);Box(cx-o-l,cy-1,l,2,hc);Box(cx+o,cy-1,l,2,hc);
                GUI.matrix=m;
            }
        }
        // bottom-left status block, above the controls hint, so it never covers the right-handed viewmodel
        float bw=210;float x=w*.05f+14;float right=x+bw;
        float y=h-80-70;
        var shade=new Color(night.r,night.g,night.b,.55f);
        Box(x-14,y-8,bw+14,70,shade);
        Box(x-14,y-8,2,70,gold);
        int cur=(int)shown;
        Txt(x,y-4,bw,20,names[cur],15,gold,true,TextAnchor.MiddleLeft);
        // owned weapon keys
        for(int i=1;i>=0;i--){
            if(!owned[i])continue;
            float kx=right-(i==1?14:(owned[1]?32:14));
            Box(kx,y-1,14,14,i==cur?new Color(gold.r,gold.g,gold.b,.9f):new Color(dim.r,dim.g,dim.b,.25f));
            Txt(kx,y-2,14,16,keys[i],12,i==cur?night:pearl,true,TextAnchor.MiddleCenter);
        }
        // health
        float hy=y+24;
        Txt(x,hy-3,60,14,"VITALS",11,dim,true,TextAnchor.MiddleLeft);
        Box(x+56,hy+3,bw-56,3,new Color(1,1,1,.12f));
        var hcol=healthK<.35f?Color.Lerp(danger,pearl,.15f+.15f*Mathf.Sin(Time.unscaledTime*8)):pearl;
        Box(x+56,hy+3,(bw-56)*healthK,3,hcol);
        // heat
        float vy=y+42;float ht=heat[cur];bool vent=venting[cur];
        Txt(x,vy-3,60,14,vent?"VENTING":"HEAT",11,vent?danger:dim,true,TextAnchor.MiddleLeft);
        Box(x+56,vy+3,bw-56,3,new Color(1,1,1,.12f));
        var heatCol=vent?new Color(danger.r,danger.g,danger.b,.6f+.4f*Mathf.Sin(Time.unscaledTime*24)):Color.Lerp(gold,danger,Mathf.Clamp01((ht-.6f)/.4f));
        Box(x+56,vy+3,(bw-56)*ht,3,heatCol);
        Box(x+56+(bw-56)*.78f,vy+1,1,7,new Color(pearl.r,pearl.g,pearl.b,.35f));
        GUI.matrix=saved;GUI.color=Color.white;
    }
}

// Separate component so OnGUI only exists (and IMGUI only allocates) while the HUD is actually visible.
[DisallowMultipleComponent]
sealed class CombatHud : MonoBehaviour {
    internal Arsenal owner;
    void Awake(){useGUILayout=false;}
    void OnGUI(){if(owner)owner.DrawHud();}
}
