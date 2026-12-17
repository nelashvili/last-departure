using UnityEngine;
using System;
using V=UnityEngine.Vector3;

public sealed partial class Departure {
    Font title,body;
    GUIStyle label;
    Texture2D gradient,portraits;
    static readonly string[] faces={"sava","ryn","talla","ivo","officer","courier"};
    void Portrait(int i,Rect area){
        GUI.color=Color.white;
        var uv=new Rect(i%3/3f+.004f,i<3?.506f:.006f,1f/3-.008f,.488f);
        GUI.DrawTextureWithTexCoords(area,portraits,uv);
    }
    Color pearl=new Color(.95f,.96f,.93f), gold=new Color(1,.715f,.29f),dim=new Color(.66f,.77f,.8f),night=new Color(.006f,.017f,.029f,.95f);
    float unit=>Mathf.Min(Screen.width/1280f,Screen.height/720f);
    float w=>Screen.width/unit;
    float h=>Screen.height/unit;
    AudioSource audioUI;
    AudioClip click,link;
    Vector2 prev;
    AudioSource hum;
    void Artwork(){
        portraits=Resources.Load<Texture2D>("Portraits");
        title=Resources.Load<Font>("Rajdhani-SemiBold");body=Resources.Load<Font>("Barlow-Medium");
        gradient=new Texture2D(128,1);gradient.wrapMode=TextureWrapMode.Clamp;
        for(int i=0;i<128;i++)gradient.SetPixel(i,0,new Color(.004f,.011f,.021f,1-Mathf.SmoothStep(0,1,i/127f)));
        gradient.Apply();
    }
    void Sound(){
        audioUI=gameObject.AddComponent<AudioSource>();audioUI.spatialBlend=0;
        hum=gameObject.AddComponent<AudioSource>();

        const int rate=24000;
        link=Resources.Load<AudioClip>("Link");
        var score=Resources.Load<AudioClip>("LastLight");
        if(score){
            hum.clip=score;hum.volume=.195f;hum.loop=true;hum.Play();
        } else {
            float[] data=new float[rate*16];
            for(int j=0;j<data.Length;j++){
                double t=(double)j/rate,p=2*Math.PI*t;
                double chord=.034*Math.Sin(55*p)+.015*Math.Sin(82.5*p)+.018*Math.Sin(110.125*p)+.012*Math.Sin(165*p);
                data[j]=(float)(chord*(.68+.31*Math.Sin(p/8))+.009*Math.Sin(220*p+1.2*Math.Sin(p/4))+.009*Math.Sin(329.625*p)*Math.Pow(.5+.5*Math.Sin(p/16),5));
            }
            hum.clip=AudioClip.Create("Station drone",data.Length,1,rate,false);hum.clip.SetData(data,0);hum.loop=true;hum.Play();
        }
        var b=new float[6000];for(int i=0;i<b.Length;i++)b[i]=(float)(Math.Sin(i*440*2*Math.PI/rate)*Math.Exp(-i/1050.0));
        click=AudioClip.Create("Relay",b.Length,1,rate,false);click.SetData(b,0);
    }
    void Chime(float freq,float volume){audioUI.pitch=freq/440;audioUI.PlayOneShot(click,volume);}
    void Box(float x,float y,float width,float height,Color c){
        GUI.color=c;GUI.DrawTexture(new Rect(x,y,width,height),Texture2D.whiteTexture);
    }
    void Txt(float x,float y,float width,float height,string s,int size,Color color,bool big=false,TextAnchor align=TextAnchor.MiddleLeft){
        label.font=big?title:body;label.fontSize=size;label.alignment=align;
        GUI.color=color;GUI.Label(new Rect(x,y,width,height),s,label);
    }
    void OnGUI(){
        if(!eye||inTransit)return;
        if(flying)return;
        if(label==null){label=new GUIStyle(GUIStyle.none);label.normal.textColor=Color.white;label.wordWrap=true;}
        var matrix=GUI.matrix;GUI.matrix=Matrix4x4.Scale(new V(unit,unit,1));
        if(modal)Dialog();else if(Event.current.type==EventType.Repaint)Hud();
        GUI.color=Color.white;GUI.matrix=matrix;
    }
    void Hud(){
        float age=clock-entered;
        if(stage==Phase.Broker&&age<4.5f&&target==null){
            GUI.color=Color.white;GUI.DrawTexture(new Rect(0,h-200,720,168),gradient);
            Txt(64,h-180,530,30,"V E Y R A     /     C H A P T E R    0 1",16,gold,true);
            Txt(61,h-153,700,74,"The Last Departure",59,pearl,true);
            Txt(64,h-80,640,25,"WASD   Move       Mouse / ←→   Look       E   Interact       Tab   Log       Esc   Controls",16,dim);
            return;
        }
        GUI.color=Color.white;GUI.DrawTexture(new Rect(0,34,633,81),gradient);
        Box(47,49,3,50,gold);
        Txt(63,45,470,22,cargo?"0 7    /    C O L D   F R E I G H T":"0 1    /    T R A N S I T   L O U N G E",15,gold,true);
        Txt(w-290,45,240,22,debt+" CR OWED",15,dim,true,TextAnchor.MiddleRight);
        Txt(62,67,545,32,Goal(),23,pearl,true);
        if(arsenal==null||arsenal.Holstered)Box(w/2-2,h/2-2,4,4,pearl);
        int leftCount=0,rightCount=0;
        foreach(var s in sites.Values) {
            if(!Relevant(s.id)||s==target||(s.person&&!Cast.Anchor(s.id)))continue;
            var v=eye.WorldToViewportPoint(s.t.position+V.up*(s.person?.26f:.64f));
            float distance=V.Distance(s.t.position,eye.transform.position);
            var right=V.Dot(eye.transform.right,s.t.position-eye.transform.position)>0;
            bool edge=v.z<0||v.x<.09f||v.x>.91f;
            float px=edge?(right?w-97:97):v.x*w;
            float py=edge?h*.5f+41*(right?rightCount++:leftCount++):Mathf.Clamp((1-v.y)*h,156,h-135);
            Box(px-51,py-15,102,30,night);
            Txt(px-51,py-15,102,30,(edge&&!right?"<  ":"")+Mathf.CeilToInt(distance)+" m"+(edge&&right?"  >":""),18,gold,true,TextAnchor.MiddleCenter);
            if(!edge) Box(px-1,py+15,2,14,gold);
        }
        if(target!=null&&fight==null&&clock>=radioUntil){
            float x=w*.5f-180,y=h*.69f;
            Box(x,y,360,48,night);Box(x,y,4,48,gold);
            Txt(x+16,y,36,48,"E",22,gold,true);Txt(x+49,y,305,48,target.title,18,pearl);
        }
        if(clock<noticeUntil&&clock>=radioUntil)Txt(w*.5f-340,h-106,680,38,notice,19,gold,true,TextAnchor.MiddleCenter);
        if(clock<radioUntil){
            float rw=760,rx=(w-rw)/2,ry=h-236;
            Box(rx,ry,rw,86,new Color(night.r,night.g,night.b,.72f));Box(rx,ry,3,86,gold);
            Txt(rx+18,ry+6,rw-30,22,radioWho,15,gold,true);
            Txt(rx+18,ry+28,rw-30,56,radioText,17,pearl,false,TextAnchor.UpperLeft);
        }
        Txt(50,h-58,540,26,"TAB   Job log       SHIFT   Run       ESC   Pause",16,pearl,true);
    }
    void Dialog(){
        int face=portraits && !Cast.Anchor(portraitId)?Array.IndexOf(faces,portraitId):-1;
        float inset=face>=0?222:0;
        float width=886,x=(w-width+inset)/2;
        bool onCamera=Cast.Anchor(portraitId)!=null;
        float lineHeight=102;
        if(onCamera){
            label.font=body;label.fontSize=19;
            lineHeight=Mathf.Clamp(label.CalcHeight(new GUIContent(words),width-56)+13,60,102);
        }
        float height=70+lineHeight+answers.Length*43;
        float y=h-height-42;
        Box(0,0,w,h,new Color(0,.009f,.016f,.25f));Box(x,y,width,height,night);
        if(face>=0){
            Box(x-inset,y,inset,height,night);
            float size=Mathf.Min(inset-12,height-12);
            float top=y+(height-size)*.5f;
            Portrait(face,new Rect(x-(inset+size)*.5f,top,size,size));
            Box(x-1,top,1,size,new Color(.9f,.7f,.39f,.46f));
        }
        Box(x,y,82,3,gold);Box(x+82,y,width-82,1,new Color(.4f,.6f,.64f,.32f));
        Txt(x+28,y+13,width-64,32,speaker.ToUpperInvariant(),21,gold,true);
        Txt(x+28,y+46,width-56,lineHeight,words,19,pearl,false,TextAnchor.UpperLeft);
        var e=Event.current;var pointer=e.mousePosition;
        for(int i=0;i<answers.Length;i++){
            Rect r=new Rect(x+28,y+47+lineHeight+43*i,width-56,39);
            if(r.Contains(pointer)&&((pointer-prev).sqrMagnitude>1||e.type==EventType.MouseDown))cursor=i;
            if(!audit&&r.Contains(pointer)&&e.type==EventType.MouseDown&&e.button==0){e.Use();Pick(i);return;}
            bool sel=cursor==i;
            Box(r.x,r.y,r.width,r.height,sel?new Color(.06f,.084f,.09f,.99f):new Color(.01f,.022f,.032f));
            if(sel)Box(r.x,r.y,3,r.height,gold);
            Txt(r.x+15,r.y,38,r.height,"0"+(i+1),17,sel?gold:dim,true);
            Txt(r.x+59,r.y,r.width-72,r.height,answers[i],18,sel?gold:pearl);
        }
        prev=pointer;
    }
}
