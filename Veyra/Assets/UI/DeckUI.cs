using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[DefaultExecutionOrder(-50)]
public sealed partial class DeckUI : MonoBehaviour {
    public string Mode { get; private set; } = "Explore";
    public bool Focused { get; private set; }
    public bool Lit => Time.unscaledTime < lampUntil;
    Walk walk;
    Camera lens;
    Transform panel, anchor;
    Light lamp;
    Volume menuBlur;
    float lampUntil, arrived, opened, scale;
    bool reduced, tested;
    int selected;
    Vector2 mouse;
    static readonly KeyCode[] keys={KeyCode.Escape,KeyCode.E,KeyCode.UpArrow,KeyCode.DownArrow,
        KeyCode.LeftArrow,KeyCode.RightArrow,KeyCode.Return,KeyCode.Space,KeyCode.W,KeyCode.S,KeyCode.A,KeyCode.D};
    static readonly string[] pause={"Resume","Settings","Quit game"};
    static readonly string[] options={"Mouse sensitivity","Interface scale","Reduced motion","Back"};
    static readonly string[] inspect={"Test indicator","Close"};
    string[] Items => Mode=="Settings" ? options : Mode=="Inspect" ? inspect : pause;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Install() {
        if(Application.productName!="Last Departure" && Camera.main && Camera.main.GetComponentInParent<Walk>())
            new GameObject("Flight interface").AddComponent<DeckUI>();
    }
    void Awake() {
        lens=Camera.main;
        walk=lens.GetComponentInParent<Walk>();
        walk.sensitivity=Mathf.Clamp(PlayerPrefs.GetFloat("ui.look",2),.5f,4);
        scale=Mathf.Clamp(PlayerPrefs.GetFloat("ui.scale",1),.85f,1.2f);
        reduced=PlayerPrefs.GetInt("ui.motion")==1;
        arrived=Time.unscaledTime;
        InitArt();
        menuBlur=gameObject.AddComponent<Volume>();
        menuBlur.isGlobal=true;
        menuBlur.priority=100;
        menuBlur.weight=0;
        var depth=menuBlur.profile.Add<DepthOfField>();
        depth.mode.Override(DepthOfFieldMode.Gaussian);
        depth.gaussianStart.Override(.1f);
        depth.gaussianEnd.Override(1);
        depth.gaussianMaxRadius.Override(1.5f);
        depth.highQualitySampling.Override(true);
        panel=GameObject.Find("AirlockPanel")?.transform;
        if(!panel) CreatePanel();
        foreach(var child in panel.GetComponentsInChildren<Transform>())
            if(child.name=="PromptAnchor") anchor=child;
        if(!anchor) anchor=panel;
        lamp=new GameObject("Seal indicator").AddComponent<Light>();
        lamp.transform.SetParent(anchor,false);
        lamp.transform.position=anchor.position;
        lamp.range=1.7f;
        lamp.color=new Color(.1f,1,.78f);
        lamp.enabled=false;
    }
    void CreatePanel() {
        var shader=Shader.Find("Universal Render Pipeline/Lit");
        var root=GameObject.CreatePrimitive(PrimitiveType.Cube);
        root.name="AirlockPanel";
        panel=root.transform;
        panel.position=new Vector3(.94f,1.49f,15.24f);
        panel.localScale=new Vector3(.52f,.78f,.14f);
        root.GetComponent<Renderer>().material=new Material(shader){color=new Color(.05f,.08f,.1f)};
        var marker=new GameObject("PromptAnchor").transform;
        marker.SetParent(panel,false);
        marker.localPosition=new Vector3(0,0,-.55f);
        for(int i=0;i<7;i++) {
            var piece=GameObject.CreatePrimitive(PrimitiveType.Cube);
            piece.GetComponent<Collider>().enabled=false;
            piece.transform.SetParent(panel,false);
            piece.transform.localPosition=new Vector3(i<2?0:-.32f+(i-2)*.16f,i==0?.39f:i==1?.06f:-.32f,-.52f);
            piece.transform.localScale=new Vector3(i<2?.8f:.1f,i==0?.055f:i==1?.39f:.08f,.04f);
            var mat=new Material(shader){color=new Color(.015f,.028f,.04f)};
            if(i!=1) {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor",i==0?new Color(3,1,.12f):new Color(.2f,.85f,1));
            }
            piece.GetComponent<Renderer>().material=mat;
        }
    }
    bool CanInspect() {
        Vector3 delta=anchor.position-lens.transform.position;
        if(delta.magnitude>2.2f || Vector3.Dot(lens.transform.forward,delta.normalized)<.966f) return false;
        return !Physics.Raycast(lens.transform.position,delta,out var hit,delta.magnitude,~0,QueryTriggerInteraction.Ignore)
            || hit.transform==panel || hit.transform.IsChildOf(panel);
    }
    void Update() {
        Focused=Mode=="Explore" && CanInspect();
        if(Lit) lamp.transform.position=Vector3.MoveTowards(anchor.position,lens.transform.position,.18f);
        lamp.enabled=Lit;
        if(Lit) lamp.intensity=reduced?3:2.8f+.6f*Mathf.Sin(Time.unscaledTime*9);
        foreach(var k in keys) if(Input.GetKeyDown(k)) { Key(k); break; }
        if(Mode=="Explore") return;
        var pos=new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y)/Ratio;
        bool moved=(mouse-pos).sqrMagnitude>1;
        mouse=pos;
        for(int i=0;i<Items.Length;i++) {
            Rect row=Row(i);
            if(!row.Contains(pos)) continue;
            if(moved) selected=i;
            if(Input.GetMouseButtonDown(0)) {
                selected=i;
                Activate(pos.x<row.xMax-110?-1:1);
                break;
            }
        }
    }
    void Show(string next) {
        if(Mode=="Settings") PlayerPrefs.Save();
        Mode=next;
        menuBlur.weight=next=="Pause" || next=="Settings" ? 1 : 0;
        selected=0;
        opened=Time.unscaledTime;
        bool play=Mode=="Explore";
        walk.enabled=play;
        Time.timeScale=play?1:0;
        Cursor.lockState=play?CursorLockMode.Locked:CursorLockMode.None;
        Cursor.visible=!play;
        if(play) Focused=CanInspect();
    }
    public void Key(KeyCode k) {
        if(k==KeyCode.Escape) { Show(Mode=="Explore"?"Pause":Mode=="Settings"?"Pause":"Explore"); return; }
        if(k==KeyCode.E) {
            if(Mode=="Inspect") Show("Explore");
            else if(Mode=="Explore" && Focused) Show("Inspect");
            return;
        }
        if(Mode=="Explore") return;
        int n=Items.Length;
        if(k==KeyCode.DownArrow || k==KeyCode.S) selected=(selected+1)%n;
        if(k==KeyCode.UpArrow || k==KeyCode.W) selected=(selected+n-1)%n;
        if(k==KeyCode.Return || k==KeyCode.Space) Activate(1);
        else if(Mode=="Settings" && selected<3) {
            if(k==KeyCode.LeftArrow || k==KeyCode.A) Activate(-1);
            if(k==KeyCode.RightArrow || k==KeyCode.D) Activate(1);
        }
    }
    void Activate(int d) {
        if(Mode=="Settings") {
            switch(selected) {
                case 0: walk.sensitivity=Mathf.Clamp(walk.sensitivity+d*.25f,.5f,4); PlayerPrefs.SetFloat("ui.look",walk.sensitivity); break;
                case 1: scale=Mathf.Clamp(scale+d*.05f,.85f,1.2f); PlayerPrefs.SetFloat("ui.scale",scale); break;
                case 2: reduced=!reduced; PlayerPrefs.SetInt("ui.motion",reduced?1:0); break;
                default: Show("Pause"); break;
            }
        } else if(Mode=="Inspect" && selected==0) {
            lampUntil=Time.unscaledTime+1.5f;
            tested=true;
        } else if(Mode=="Pause" && selected==1) Show("Settings");
        else if(Mode=="Pause" && selected==2) Application.Quit();
        else Show("Explore");
    }
}
