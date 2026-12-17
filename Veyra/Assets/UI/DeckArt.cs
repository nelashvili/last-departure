using UnityEngine;

public sealed partial class DeckUI {
    Font display,body;
    Texture2D shade,corner;
    GUIStyle style;
    static readonly Color ink=new Color(.022f,.045f,.064f,.96f), ivory=new Color(.96f,.95f,.89f),
        amber=new Color(1,.72f,.32f), quiet=new Color(.7f,.78f,.79f), rule=new Color(.75f,.86f,.86f,.29f);
    float Ratio=>Mathf.Min(Screen.width/1280f,Screen.height/720f)*scale;
    float W=>Screen.width/Ratio;
    float H=>Screen.height/Ratio;
    float Left=>W*.068f;
    float Top=>H*.5f-230;
    Rect Row(int i)=>new Rect(Left,Top+(Mode=="Inspect"?318:172)+i*58,Mode=="Settings"?455:356,50);
    void InitArt() {
        display=Resources.Load<Font>("Rajdhani-SemiBold");
        body=Resources.Load<Font>("Barlow-Medium");
        shade=new Texture2D(256,1,TextureFormat.RGBA32,false);
        shade.wrapMode=TextureWrapMode.Clamp;
        for(int i=0;i<256;i++) shade.SetPixel(i,0,new Color(.016f,.035f,.05f,1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(75,245,i))));
        shade.Apply();
        corner=new Texture2D(128,64,TextureFormat.RGBA32,false);
        for(int i=0;i<128;i++) for(int j=0;j<64;j++)
            corner.SetPixel(i,j,new Color(1,1,1,Mathf.SmoothStep(0,1,i/80f)*Mathf.Sin(Mathf.PI*j/63)));
        corner.Apply();
    }
    void Paint(Rect rect,Color color,Texture image=null) {
        GUI.color=color;
        GUI.DrawTexture(rect,image?image:Texture2D.whiteTexture);
    }
    void Bar(float x,float y,float w,float h,Color c)=>Paint(new Rect(x,y,w,h),c);
    void TextAt(float x,float y,string value,int size,Color c,bool heading=false,float width=500,TextAnchor align=TextAnchor.MiddleLeft) {
        style.font=heading?display:body;
        style.fontSize=size;
        style.alignment=align;
        GUI.color=c;
        GUI.Label(new Rect(x,y-size*.85f,width,size*1.7f),value,style);
    }
    void Line(Vector2 a,Vector2 b,float thick,Color c) {
        Matrix4x4 old=GUI.matrix;
        GUI.matrix=old*Matrix4x4.TRS(a,Quaternion.Euler(0,0,Vector2.SignedAngle(Vector2.right,b-a)),Vector3.one);
        Bar(0,-thick/2,(b-a).magnitude,thick,c);
        GUI.matrix=old;
    }
    void Emblem(float x,float y,float s,Color c) {
        for(int i=-1;i<=1;i++) {
            Line(new Vector2(x+i*s*.26f-s*.31f,y-s*.34f),new Vector2(x+i*s*.26f,y+s*.29f),s*.09f,c);
            Line(new Vector2(x+i*s*.26f,y+s*.29f),new Vector2(x+i*s*.26f+s*.31f,y-s*.34f),s*.09f,c);
        }
    }
    void Keycap(float x,float y,string key,float w) {
        Bar(x,y-13,w,26,quiet); Bar(x+1,y-12,w-2,24,ink);
        TextAt(x,y,key,15,ivory,true,w,TextAnchor.MiddleCenter);
    }
    void OnGUI() {
        if(Event.current.type!=EventType.Repaint) return;
        if(style==null) {
            style=new GUIStyle(GUIStyle.none);
            style.normal.textColor=Color.white;
            style.clipping=TextClipping.Clip;
        }
        Matrix4x4 save=GUI.matrix;
        GUI.matrix=Matrix4x4.Scale(new Vector3(Ratio,Ratio,1));
        if(Mode=="Explore") DrawHud(); else DrawMenu();
        GUI.matrix=save;
        GUI.color=Color.white;
    }
    void DrawHud() {
        float age=Time.unscaledTime-arrived;
        float alpha=reduced?(age<4?1:0):Mathf.Clamp01((5-age)*1.4f);
        if(alpha>0 && !Focused) {
            float x=W*.055f,y=H*.095f;
            GUI.contentColor=new Color(1,1,1,alpha);
            Paint(new Rect(0,y-34,460,107),new Color(1,1,1,.74f*alpha),shade);
            Bar(x,y-10,3,61,new Color(1,.72f,.32f,alpha));
            TextAt(x+16,y,"V E Y R A    /    D E C K   0 7",15,amber,true);
            TextAt(x+14,y+34,"Airlock 07",40,ivory,true);
            GUI.contentColor=Color.white;
        }
        if(!Focused) {
            Bar(W/2-2,H/2-2,4,4,new Color(1,1,1,.65f));
            return;
        }
        Vector3 pt=lens.WorldToScreenPoint(anchor.position);
        float px=pt.x/Ratio,py=H-pt.y/Ratio;
        for(int i=0;i<4;i++) {
            float a=i*Mathf.PI/2;
            Line(new Vector2(px+11*Mathf.Cos(a),py+11*Mathf.Sin(a)),new Vector2(px-11*Mathf.Sin(a),py+11*Mathf.Cos(a)),2,amber);
        }
        float bx=Mathf.Clamp(px+30,Left,W-230),by=Mathf.Clamp(py,48,H-48);
        Bar(bx,by-23,181,46,ink);
        Bar(bx,by-23,3,46,amber);
        Keycap(bx+14,by,"E",28);
        TextAt(bx+55,by,"Inspect seal",19,ivory);
    }
    void DrawMenu() {
        bool scan=Mode=="Inspect", settings=Mode=="Settings";
        float x=Left,y=Top;
        float a=reduced?1:Mathf.Clamp01((Time.unscaledTime-opened)*9);
        Bar(0,0,W,H,new Color(.01f,.03f,.045f,scan?.16f:.42f));
        Paint(new Rect(0,0,Mathf.Max(810,W*.76f),H),Color.white,shade);
        Emblem(x+16,y+13,28,amber);
        TextAt(x+48,y+13,"V E Y R A     /     0 7",17,ivory,true);
        TextAt(x-3,y+88,scan?"Seal control":settings?"Settings":"Paused",66,ivory,true);
        Bar(x,y+137,Row(0).width,1,rule);
        Bar(x,y+136,58*a,3,amber);
        if(scan) {
            string[] labels={"Door","Pressure","Indicator"};
            string[] state={"Sealed","Stable",Lit?"Testing":tested?"Test complete":"Standby"};
            for(int i=0;i<3;i++) {
                TextAt(x,y+174+i*43,labels[i],18,quiet);
                TextAt(x,y+174+i*43,state[i],20,i==2?amber:ivory,true,354,TextAnchor.MiddleRight);
            }
        }
        for(int i=0;i<Items.Length;i++) {
            Rect r=Row(i);
            bool focus=i==selected;
            Paint(r,focus?amber:new Color(.28f,.37f,.43f,.2f));
            Color c=focus?ink:ivory;
            TextAt(x+18,r.center.y,Items[i],22,c,true);
            if(settings && i<3) {
                string value=i==0?walk.sensitivity.ToString("0.00"):i==1?Mathf.RoundToInt(scale*100)+"%":reduced?"On":"Off";
                TextAt(r.xMax-158,r.center.y,"<",23,c,true);
                TextAt(r.xMax-140,r.center.y,value,19,c,true,100,TextAnchor.MiddleCenter);
                TextAt(r.xMax-31,r.center.y,">",23,c,true);
            } else if(focus) {
                Line(new Vector2(r.xMax-28,r.y+19),new Vector2(r.xMax-22,r.y+25),2,c);
                Line(new Vector2(r.xMax-22,r.y+25),new Vector2(r.xMax-28,r.y+31),2,c);
            }
        }
        float foot=H*.92f;
        Keycap(x,foot,"ESC",42);
        TextAt(x+54,foot,settings?"Back":scan?"Close":"Resume",16,quiet);
        Keycap(x+151,foot,"ENTER",63);
        TextAt(x+226,foot,"Select",16,quiet);
        if(!scan) {
            Paint(new Rect(W-350,foot-55,350,74),new Color(.01f,.025f,.035f,.72f),corner);
            TextAt(W-410,foot-26,"A I R L O C K    0 7",19,ivory,true,410-Left,TextAnchor.MiddleRight);
            TextAt(W-410,foot,"Flight deck",16,quiet,false,410-Left,TextAnchor.MiddleRight);
        }
    }
}
