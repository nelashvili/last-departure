using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;
using System;
using V=UnityEngine.Vector3;
using Object=UnityEngine.Object;

[DefaultExecutionOrder(-100)]
public sealed partial class Departure:MonoBehaviour {
    class Site {
        public string id,title; public Transform t; public V where; public bool person;
        public Site(string key,string name,V point){id=key;title=name;where=point;}
    }
    Walk walk; Camera eye;
    readonly Dictionary<string,Site> sites=new Dictionary<string,Site>();
    readonly Dictionary<string,Material> mats=new Dictionary<string,Material>();
    readonly List<Light> lights=new List<Light>();
    readonly List<float> powers=new List<float>();
    enum Phase { Broker, Leads, Gate, Ryn, Ledger, Ambush, Pod, Hold, Verdict, Return, Lockdown, Gatehold, Escape, Hangar, Stranger, Ramp, End }
    Phase stage;
    int debt=3000,trust,clues,evacuated,talla,wins;
    string route="",outcome="",record="",last="";
    bool voucher,helped,blackout,paused,inTransit,finished,lockerTaken;
    Arsenal arsenal; Encounter fight; V checkpoint; int staged=-1,stagedCount=-1;
    string radioWho="",radioText=""; float radioUntil;
    float clock,noticeUntil,entered;
    string speaker="",words="",notice="";
    string[] answers;
    Action<int> choose;
    int cursor;
    Site target;
    bool modal=>answers!=null;
    bool cargo=>SceneManager.GetActiveScene().buildIndex==1;
    bool hangar=>SceneManager.GetActiveScene().buildIndex==2;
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
        Combat.Audit=audit&&!playtest;Combat.Bark=(id,p)=>Voice.PlayAt(id,p);
        arsenal=Combat.Arm(walk.gameObject,eye);
        arsenal.Downed-=Downed;arsenal.Downed+=Downed;
        if(lockerTaken)arsenal.Give(Weapon.Scattergun);
        arsenal.Holstered=true;
        if(!eye.GetComponent<AudioListener>())eye.gameObject.AddComponent<AudioListener>();
        sites.Clear();lights.Clear();powers.Clear();mats.Clear(); target=null;
        entered=clock;inTransit=false;blackout=false;
        if(hangar){
            HangarSetup();
        } else if(cargo){
            Add("med","Ryn Vale  /  medical relay",-1.1f,-2.3f,true);
            Add("list","Cold freight ledger",1.5f,1.15f);
            Add("locker","Bay locker",-2.05f,3.35f);
            Add("pod","Transport pod  /  K-17",-1.25f,12.2f);
            Add("lift","Cargo lift",1.35f,-8.2f);
            Combat.Cover(new V(1.45f,0,-2.4f),0);Combat.Cover(new V(-1.4f,0,.9f),90);Combat.Cover(new V(1.4f,0,6.4f),90,true);
        } else {
            Add("broker","Sava  /  broker link",-8.95f,-5.3f,true);
            Add("vendor","Ivo  /  salvage dealer",-11.9f,-1.37f,true);
            Add("family","Talla  /  stranded pilot",5.55f,-2.3f,true);
            Add("manifest","Arrivals board",10.7f,-5.9f);
            Add("gate","Freight checkpoint",8.1f,-8.55f,true);
            Add("service","Service lift",-3.4f,-11.95f);
            Add("ship","Morrow  /  boarding",11.94f,-1.16f);
            Add("beacon","Emergency beacon",-4.48f,-1.1f);
            CantinaSetup();
            if(stage>=Phase.Lockdown){Combat.Cover(new V(3.6f,0,-7.2f),15);Combat.Cover(new V(7.6f,0,-5.4f),-10,true);Combat.Cover(new V(-1.8f,0,-8.6f),80);}
        }
        foreach(var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) {
            if(l.type!=LightType.Directional){lights.Add(l);powers.Add(l.intensity);}
        }
        if((cargo&&stage>=Phase.Ambush)||(!cargo&&!hangar&&stage>=Phase.Lockdown)) Alarm();
        Pin(false);
        if(!cargo&&stage==Phase.Lockdown)StartCoroutine(Lockdown());
        staged=-1;
    }
    void Transit(int index) {
        ClearFrame();Close();inTransit=true;noticeUntil=radioUntil=0;SceneManager.LoadScene(index);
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
    void Add(string key,string label,float x,float z,bool person=false) {
        var p=new V(x,person?1.53f:1.17f,z);
        var site=new Site(key,label,p){person=person};sites.Add(key,site);
        var t=new GameObject(label).transform;t.position=p;site.t=t;
        if(person)return;
        var hull=Metal("hull",new Color(.095f,.135f,.16f));
        var trim=Metal("trim",new Color(.59f,.64f,.62f));
        var panel=Metal("glass",new Color(.018f,.042f,.052f));
        var led=key=="broker"||key=="port"||key=="gate"?Metal("gold",new Color(1,.37f,.045f),3):Metal("aqua",new Color(.08f,.86f,1),2);
        var col=t.gameObject.AddComponent<BoxCollider>();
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
    // Track the speaker in the upper half of the frame, clear of the choice panel.
    string portraitId;
    Camera framed;
    Volume focusVolume;
    DepthOfField lens;
    void Focus(float distance){
        if(!focusVolume){
            focusVolume=gameObject.AddComponent<Volume>();
            focusVolume.isGlobal=true;focusVolume.priority=90;
            lens=focusVolume.profile.Add<DepthOfField>(true);
            lens.mode.Override(DepthOfFieldMode.Gaussian);
            lens.gaussianMaxRadius.Override(1.45f);
            lens.highQualitySampling.Override(true);
        }
        lens.gaussianStart.Override(distance+.24f);
        lens.gaussianEnd.Override(distance+1.1f);
        focusVolume.weight=1;
    }
    Quaternion previousView;
    V previousOffset;
    float previousFov;
    void ClearFrame(){
        if(focusVolume)focusVolume.weight=0;
        if(!framed)return;
        framed.transform.localPosition=previousOffset;
        framed.transform.localRotation=previousView;
        framed.fieldOfView=previousFov;
        framed=null;
    }
    void LateUpdate(){
        if(!eye || flying || inTransit || !modal || portraitId==null){ClearFrame();return;}
        var face=Cast.Anchor(portraitId);
        if(!face){ClearFrame();return;}
        var to=face.position-eye.transform.position;
        bool cradle=portraitId=="courier" && cargo && stage==Phase.Verdict;
        if(!cradle && (to.magnitude>3.8f || (!framed && V.Dot(eye.transform.forward,to.normalized)<.55f))){
            ClearFrame();return;
        }
        if(!framed){
            previousOffset=eye.transform.localPosition;
            framed=eye;previousView=eye.transform.localRotation;previousFov=eye.fieldOfView;
        }
        if(cradle){
            // The terminal is offset from the berth. Cut to its clear side.
            eye.transform.position=new V(.6f,1.48f,11.24f);
            to=face.position-eye.transform.position;
        }
        Focus(to.magnitude);
        float framing=(portraitId=="ivo" || portraitId=="talla")?.316f:.338f;
        float fov=Mathf.Clamp(2*Mathf.Atan(framing/to.magnitude)*Mathf.Rad2Deg,17,previousFov);
        float down=Mathf.Atan(.48f*Mathf.Tan(fov*.5f*Mathf.Deg2Rad))*Mathf.Rad2Deg;
        var look=Quaternion.LookRotation(to)*Quaternion.Euler(down,0,0);
        float blend=cradle || PlayerPrefs.GetInt("ui.motion")==1?1:1-Mathf.Exp(-Time.unscaledDeltaTime*8);
        eye.transform.rotation=Quaternion.Slerp(eye.transform.rotation,look,blend);
        eye.fieldOfView=Mathf.Lerp(eye.fieldOfView,fov,blend);
    }
    void Close(){portraitId=null;answers=null;choose=null;paused=false;Pin(false);}
    void Say(string who,string line,Action<int> action,params string[] options){
        portraitId=null;speaker=who;words=line;answers=options;choose=action;cursor=0;Pin(true);radioUntil=0;
    }
    // voiced dialogue from Script.cs
    void Talk(string id,Action<int> action,params string[] options){
        var l=Script.Get(id);Voice.Play(id);Say(l.who,l.text,action,options);portraitId=l.actor;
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
        if(!inTransit && ((int)stage!=staged || stagedCount!=evacuated)){
            staged=(int)stage;stagedCount=evacuated;
            Cast.Stage(cargo,staged,evacuated,hangar);
        }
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
            Transform anchor=null;
            if(site.person){
                anchor=Cast.Anchor(site.id);
                if(!anchor)continue;
                site.t.position=site.where=anchor.position;
            }
            var delta=site.t.position-eye.transform.position;
            float dot=V.Dot(delta.normalized,eye.transform.forward);
            if(delta.magnitude>2.72f||dot<.84f||dot<=best)continue;
            if(Physics.Raycast(eye.transform.position,delta,out var hit,delta.magnitude)&&hit.transform!=site.t
                && (!anchor || !anchor.IsChildOf(hit.transform)))continue;
            target=site;best=dot;
        }
        if(audit)return;
        if(Input.GetKeyDown(KeyCode.Escape)) Pause();
        else if(Input.GetKeyDown(KeyCode.E)&&target!=null){
            if(link && (target.id=="broker" || target.id=="med")){audioUI.pitch=1;audioUI.PlayOneShot(link);}
            else Chime(624,.11f);
            Use(target.id);
        }
        else if(Input.GetKeyDown(KeyCode.Tab)) Journal();
    }
}
