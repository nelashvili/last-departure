using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using System;
using V=UnityEngine.Vector3;
using Object=UnityEngine.Object;

[DefaultExecutionOrder(-100)]
public sealed partial class Departure:MonoBehaviour {
    class Site {
        public string id,title; public Transform t; public V where; public bool drone;
        public Site(string key,string name,V point){id=key;title=name;where=point;}
    }
    Walk walk; Camera eye;
    readonly Dictionary<string,Site> sites=new Dictionary<string,Site>();
    readonly Dictionary<string,Material> mats=new Dictionary<string,Material>();
    readonly List<Light> lights=new List<Light>();
    readonly List<float> powers=new List<float>();
    enum Phase { Broker, Leads, Gate, Ryn, Ledger, Ambush, Pod, Hold, Verdict, Return, Lockdown, Gatehold, Escape, End }
    Phase stage;
    int debt=3000,trust,clues,evacuated,talla,wins;
    string route="",outcome="",record="",last="";
    bool voucher,helped,blackout,paused,inTransit,finished,lockerTaken;
    Arsenal arsenal; Encounter fight; V checkpoint;
    string radioWho="",radioText=""; float radioUntil;
    float clock,noticeUntil,entered;
    string speaker="",words="",notice="";
    string[] answers;
    Action<int> choose;
    int cursor;
    Site target;
    bool modal=>answers!=null;
    bool cargo=>SceneManager.GetActiveScene().buildIndex==1;
    bool audit;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot(){
        if(Application.productName!="Last Departure")return;
        var g=new GameObject("The Last Departure");
        DontDestroyOnLoad(g);g.AddComponent<Departure>();
    }
    void Awake() {
        audit=!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DEPARTURE_CHECK"));
        SceneManager.sceneLoaded+=Loaded;
        Artwork(); Sound(); Setup();
        if(audit) StartCoroutine(Check());
    }
    void OnDestroy(){SceneManager.sceneLoaded-=Loaded;}
    void Loaded(Scene scene,LoadSceneMode mode){ Setup(); }
    void Setup() {
        walk=Object.FindFirstObjectByType<Walk>();eye=Camera.main;
        walk.sensitivity=PlayerPrefs.GetFloat("ui.look",2);
        Combat.Audit=audit;Combat.Bark=(id,p)=>Voice.PlayAt(id,p);
        arsenal=Combat.Arm(walk.gameObject,eye);
        arsenal.Downed-=Downed;arsenal.Downed+=Downed;
        if(lockerTaken)arsenal.Give(Weapon.Scattergun);
        arsenal.Holstered=true;
        if(!eye.GetComponent<AudioListener>())eye.gameObject.AddComponent<AudioListener>();
        sites.Clear();lights.Clear();powers.Clear();mats.Clear(); target=null;
        entered=clock;inTransit=false;blackout=false;
        if(cargo){
            Add("med","Ryn Vale  /  medical relay",-1.1f,-2.3f,true);
            Add("list","Cold freight ledger",1.5f,1.15f);
            Add("locker","Bay locker",-2.05f,3.35f);
            Add("pod","Transport pod  /  K-17",-1.25f,12.2f);
            Add("lift","Cargo lift",1.35f,-8.2f);
        } else {
            Add("broker","Sava  /  broker link",-8.95f,-5.3f,true);
            Add("vendor","Ivo  /  salvage dealer",-11.9f,-1.37f,true);
            Add("family","Talla  /  stranded pilot",5.55f,-2.3f,true);
            Add("manifest","Arrivals board",10.7f,-5.9f);
            Add("gate","Freight checkpoint",8.1f,-8.55f,true);
            Add("service","Service lift",-3.4f,-11.95f);
            Add("ship","Morrow  /  boarding",11.94f,-1.16f);
            Add("beacon","Emergency beacon",-4.48f,-1.1f);
        }
        foreach(var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) {
            if(l.type!=LightType.Directional){lights.Add(l);powers.Add(l.intensity);}
        }
        if((cargo&&stage>=Phase.Ambush)||(!cargo&&stage>=Phase.Lockdown)) Alarm();
        Pin(false);
        if(!cargo&&stage==Phase.Lockdown)StartCoroutine(Lockdown());
    }
    void Transit(int index) {
        Close();inTransit=true;SceneManager.LoadScene(index);
    }
    Material Metal(string name,Color c,float power=0) {
        if(mats.TryGetValue(name,out var m))return m;
        m=new Material(Shader.Find("Universal Render Pipeline/Lit"));m.name=name;
        m.SetColor("_BaseColor",c);m.SetFloat("_Metallic",.53f);m.SetFloat("_Smoothness",.58f);
        if(power>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*power);}
        mats[name]=m;return m;
    }
    GameObject Piece(Transform parent,V point,V scale,Material m,PrimitiveType shape=PrimitiveType.Cube) {
        var g=GameObject.CreatePrimitive(shape);g.GetComponent<Collider>().enabled=false;
        g.transform.SetParent(parent,false);g.transform.localPosition=point;g.transform.localScale=scale;
        g.GetComponent<Renderer>().sharedMaterial=m;return g;
    }
    void Add(string key,string label,float x,float z,bool drone=false) {
        var p=new V(x,drone?1.53f:1.17f,z);
        var site=new Site(key,label,p){drone=drone};sites.Add(key,site);
        var t=new GameObject(label).transform;t.position=p;site.t=t;
        var hull=Metal("hull",new Color(.095f,.135f,.16f));
        var trim=Metal("trim",new Color(.59f,.64f,.62f));
        var panel=Metal("glass",new Color(.018f,.042f,.052f));
        var led=key=="broker"||key=="port"||key=="gate"?Metal("gold",new Color(1,.37f,.045f),3):Metal("aqua",new Color(.08f,.86f,1),2);
        var col=t.gameObject.AddComponent<BoxCollider>();
        if(drone){
            col.size=new V(.72f,.64f,.56f);
            Piece(t,V.zero,new V(.68f,.56f,.57f),hull,PrimitiveType.Sphere);
            Piece(t,new V(0,.125f,0),new V(.65f,.31f,.57f),trim,PrimitiveType.Sphere);
            Piece(t,new V(0,0,.215f),new V(.45f,.155f,.15f),panel);
            Piece(t,new V(0,0,.302f),new V(.22f,.042f,.02f),led);
            for(int s=-1;s<=1;s+=2){
                Piece(t,new V(s*.345f,-.05f,0),new V(.14f,.31f,.32f),trim);
                Piece(t,new V(s*.345f,-.219f,0),new V(.102f,.035f,.23f),led);
                Piece(t,new V(s*.19f,-.232f,0),new V(.076f,.175f,.094f),hull);
            }
            Piece(t,new V(-.215f,.29f,0),new V(.019f,.32f,.019f),hull);
            Piece(t,new V(-.215f,.45f,0),V.one*.052f,led,PrimitiveType.Sphere);
        } else {
            col.center=V.down*.41f;col.size=new V(.86f,1.54f,.55f);
            t.rotation=Quaternion.LookRotation(new V(-x*.57f,0,-5-z).normalized);
            Piece(t,V.down*.6f,new V(.49f,1.16f,.4f),hull);
            Piece(t,V.down*1.08f,new V(.84f,.15f,.63f),trim);
            Piece(t,V.zero,new V(.86f,.66f,.33f),trim);
            Piece(t,new V(0,0,.172f),new V(.78f,.57f,.025f),panel);
            for(int i=0;i<6;i++)Piece(t,new V(-.27f+i*.099f,-.16f,.194f),new V(.063f,.044f,.016f),i==4?hull:led);
            for(int i=0;i<3;i++)Piece(t,new V(-.06f*i,.134f-i*.067f,.193f),new V(.57f-.12f*i,.019f,.015f),led);
            if(key=="pod"){
                for(int j=0;j<4;j++)Piece(t,new V(0,.1f,-.32f-j*.4f),new V(1.1f,1.74f,.37f),j%2==0?hull:trim);
                Piece(t,new V(0,.72f,-.04f),new V(.91f,.41f,.32f),panel);
                Piece(t,new V(0,.72f,.13f),new V(.66f,.07f,.035f),led);
                col.size=new V(1.1f,2.18f,2.1f);col.center=new V(0,-.06f,-.8f);
            }
        }
    }
    void Alarm(){
        blackout=true;
        foreach(var ship in Object.FindObjectsByType<Traffic>(FindObjectsSortMode.None)) {
            if(ship.name!="Freighter 0")continue;
            ship.offset=2;ship.stopped=true;
            var line=Piece(ship.transform,V.down*1.2f,new V(7,.036f,.08f),Metal("red",new Color(1,.012f,.003f),6));
            line.transform.localRotation=Quaternion.Euler(0,0,13);
        }
        Chime(86,.55f);
    }
    void Pin(bool open) {
        walk.enabled=!open;Cursor.visible=open;
        Cursor.lockState=open?CursorLockMode.None:CursorLockMode.Locked;
        Time.timeScale=open?0:1;
    }
    void Close(){answers=null;choose=null;paused=false;Pin(false);}
    void Say(string who,string line,Action<int> action,params string[] options){
        speaker=who;words=line;answers=options;choose=action;cursor=0;Pin(true);
    }
    // voiced dialogue from Script.cs
    void Talk(string id,Action<int> action,params string[] options){
        var l=Script.Get(id);Voice.Play(id);Say(l.who,l.text,action,options);
    }
    void Info(string id){Talk(id,_=>{},"Continue");}
    void Next(string id,Action next,string label="Continue"){Talk(id,_=>next(),label);}
    // non-modal voiced line with a subtitle (used during fights)
    void Radio(string id){
        var l=Script.Get(id);Voice.Play(id);radioWho=l.who;radioText=l.text;
        radioUntil=clock+Mathf.Clamp(l.text.Length*.065f,2.5f,9f);
    }
    void Pick(int i){
        if(!modal || i<0 || i>=answers.Length)return;
        var callback=choose;Close();Voice.Stop();Chime(442,.08f);callback(i);
    }
    void Note(string text){notice=text;noticeUntil=clock+4.5f;}
    void Update(){
        Combat.Suspended=modal||flying||inTransit||paused;
        if(inTransit || !walk || flying)return;
        if(!modal)clock+=Time.deltaTime;
        if(blackout)for(int i=0;i<lights.Count;i++) {
            if(!lights[i])continue;
            lights[i].intensity=powers[i]*(.42f+.09f*Mathf.Sin(clock*2.4f+i));
            if(i%3==0)lights[i].color=new Color(1,.23f,.08f);
        }
        if(modal) {
            if(audit)return;
            if(Input.GetKeyDown(KeyCode.Escape)&&paused){Close();return;}
            if(Input.GetKeyDown(KeyCode.DownArrow)||Input.GetKeyDown(KeyCode.S))cursor=(cursor+1)%answers.Length;
            if(Input.GetKeyDown(KeyCode.UpArrow)||Input.GetKeyDown(KeyCode.W))cursor=(cursor+answers.Length-1)%answers.Length;
            if(Input.GetKeyDown(KeyCode.Return)||Input.GetKeyDown(KeyCode.E)||Input.GetKeyDown(KeyCode.Space)){Pick(cursor);return;}
            for(int i=0;i<answers.Length;i++)if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i))){Pick(i);return;}
            return;
        }
        target=null;float best=-1;
        foreach(var site in sites.Values) {
            if(site.drone){
                site.t.position=site.where+V.up*.057f*Mathf.Sin(clock*2+site.where.x);
                site.t.LookAt(new V(eye.transform.position.x,site.t.position.y,eye.transform.position.z));
            }
            var delta=site.t.position-eye.transform.position;
            float dot=V.Dot(delta.normalized,eye.transform.forward);
            if(delta.magnitude>2.72f||dot<.84f||dot<=best)continue;
            if(Physics.Raycast(eye.transform.position,delta,out var hit,delta.magnitude)&&hit.transform!=site.t)continue;
            target=site;best=dot;
        }
        if(audit)return;
        if(Input.GetKeyDown(KeyCode.Escape)) Pause();
        else if(Input.GetKeyDown(KeyCode.E)&&target!=null){Chime(624,.11f);Use(target.id);}
        else if(Input.GetKeyDown(KeyCode.Tab)) Journal();
    }
}
