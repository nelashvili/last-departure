using UnityEngine;
using UnityEngine.Rendering;
using System;

// Player combat: weapons, viewmodel, health with regen, damage feedback and HUD (ArsenalHud.cs).
public sealed partial class Arsenal : MonoBehaviour {
    public float Health{get;private set;}=100;
    public float MaxHealth=>100;
    public bool Down{get;private set;}
    public event Action Downed;
    public bool Holstered{get=>holstered;set{if(holstered!=value){holstered=value;if(value)aiming=false;if(audio2D&&!value)audio2D.PlayOneShot(Synth.Draw,.5f);}}}

    // ---- tuning ----
    const float RegenDelay=4.5f,RegenRate=28;
    struct Gun{public float damage,interval,heatPerShot,spread,adsSpread,kick,vmKick,range;public int pellets;}
    static readonly Gun[] guns={
        new Gun{damage=34,interval=.2f,heatPerShot=.085f,spread=.9f,adsSpread=.22f,kick=1.05f,vmKick=1,range=150,pellets=1},
        new Gun{damage=15,interval=.78f,heatPerShot=.25f,spread=4.6f,adsSpread=3.4f,kick=5.2f,vmKick=2.6f,range=45,pellets=7}};
    const float VentTime=1.2f,CoolDelay=.35f,CoolRate=.6f,AdsFov=42;

    internal Camera Eye;
    bool holstered,aiming;
    readonly bool[] owned=new bool[2];
    Weapon current=Weapon.Sidearm,shown=Weapon.Sidearm;
    readonly float[] heat=new float[2];
    readonly bool[] venting=new bool[2];
    readonly float[] ventLeft=new float[2];
    float cooldown,lastShot=-9,lastHurt=-99,bloom;
    float baseFov=-1,fovNow;bool fovDriven;
    Quaternion camBase,camWritten;bool camDriven;
    float kickPitch,kickYaw,shake;
    float vmKick,lower=1,switchT,adsT,ventPose,retract;
    Vector3 sway,swayVel,lastPos;Vector2 lastLook;float bobPhase,speed;
    internal Vector3 Velocity;
    int lockedFrames;float unsuspended;
    Transform rig;
    readonly Transform[] models=new Transform[2];
    readonly Material[] heatMats=new Material[2];
    AudioSource audio2D;
    Light fill;
    CombatHud hud;
    // harness / scripted control (lab and cutscenes): when Autopilot is true, input is ignored and these drive the gun
    [NonSerialized] public bool Autopilot,AutoFire,AutoAim;
    /// Hide the combat HUD without holstering (photo mode, cutscene framing).
    [NonSerialized] public bool HideHud;

    internal void Attach(Camera eye){
        if(Eye==eye&&rig)return;
        Eye=eye;
        Synth.Make();Kit.Textures();
        if(rig)Destroy(rig.gameObject);
        rig=new GameObject("Viewmodel").transform;rig.SetParent(eye.transform,false);
        for(int i=0;i<2;i++){
            var m=new GameObject(((Weapon)i).ToString()).transform;m.SetParent(rig,false);m.localScale=Vector3.one*Viewmodel.Scale;
            var mesh=i==0?Viewmodel.Sidearm(out var mats):Viewmodel.Scattergun(out mats);
            mats=(Material[])mats.Clone();
            heatMats[i]=Kit.HeatInstance();
            for(int k=0;k<mats.Length;k++)if(mats[k]==Kit.Palette[Kit.Heat])mats[k]=heatMats[i];
            m.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=m.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mats;
            r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;
            m.gameObject.SetActive(false);models[i]=m;
        }
        fill=new GameObject("Viewmodel fill").AddComponent<Light>();fill.transform.SetParent(rig,false);
        fill.transform.localPosition=new Vector3(-.16f,.2f,.12f);fill.type=LightType.Point;fill.range=.75f;fill.intensity=.9f;
        fill.color=new Color(.78f,.86f,1);fill.shadows=LightShadows.None;fill.renderMode=LightRenderMode.ForcePixel;fill.enabled=false;
        if(!hud){hud=GetComponent<CombatHud>();if(!hud)hud=gameObject.AddComponent<CombatHud>();hud.owner=this;hud.enabled=false;}
        if(!audio2D){audio2D=gameObject.AddComponent<AudioSource>();audio2D.playOnAwake=false;audio2D.spatialBlend=0;}
        baseFov=eye.fieldOfView;fovNow=baseFov;fovDriven=false;camDriven=false;
        if(!owned[0]&&!owned[1])owned[0]=true;
        lastPos=transform.position;lower=1;
        var e=eye.transform.eulerAngles;lastLook=new Vector2(e.y,e.x);
        _=Fx.I;
    }
    public void Give(Weapon kind){
        bool fresh=!owned[(int)kind];owned[(int)kind]=true;
        if(fresh&&kind!=current)Select(kind);
    }
    public bool Has(Weapon kind)=>owned[(int)kind];
    /// The weapon in hand (setting it switches if the weapon is owned).
    public Weapon Equipped{get=>current;set=>Select(value);}
    public void Revive(){
        Health=MaxHealth;Down=false;lastHurt=-99;for(int i=0;i<hits.Length;i++)hits[i].life=0;flashHurt=0;
        heat[0]=heat[1]=0;venting[0]=venting[1]=false;
    }
    public void ApplyDamage(float amount,Vector3 from){
        if(Down||amount<=0)return;
        Health=Mathf.Max(0,Health-amount);lastHurt=Time.time;
        Indicate(from);flashHurt=Mathf.Min(1,flashHurt+.35f+amount/40);
        shake=Mathf.Min(1.5f,shake+amount/25);
        if(audio2D)audio2D.PlayOneShot(Synth.Hurt,Mathf.Clamp01(.45f+amount/30));
        if(Health<=0){Down=true;aiming=false;try{Downed?.Invoke();}catch(Exception e){Debug.LogException(e);}}
    }
    void Select(Weapon w){if(w==current||!owned[(int)w])return;current=w;switchT=0;aiming=false;}

    bool InputAllowed=>!Combat.Audit&&!Autopilot&&!Combat.Suspended&&lockedFrames>3&&Time.unscaledTime-unsuspended>.25f;

    void Update(){
        if(!Eye)return;
        float dt=Time.deltaTime;
        if(Combat.Suspended)unsuspended=Time.unscaledTime;
        lockedFrames=Cursor.lockState==CursorLockMode.Locked?lockedFrames+1:0;
        if(dt<=0)return;
        var pos=transform.position;var v=(pos-lastPos)/dt;lastPos=pos;
        if(v.sqrMagnitude>400)v=Vector3.zero; // teleport
        Velocity=Vector3.Lerp(Velocity,v,1-Mathf.Exp(-dt*12));
        speed=new Vector2(Velocity.x,Velocity.z).magnitude;
        if(!Down&&Time.time-lastHurt>RegenDelay)Health=Mathf.Min(MaxHealth,Health+RegenRate*dt);
        for(int i=0;i<2;i++){
            if(venting[i]){ventLeft[i]-=dt;heat[i]=Mathf.Clamp01(ventLeft[i]/VentTime);if(ventLeft[i]<=0){venting[i]=false;heat[i]=0;}}
            else if(Time.time-lastShot>CoolDelay||i!=(int)current)heat[i]=Mathf.Max(0,heat[i]-CoolRate*dt);
        }
        bloom=Mathf.MoveTowards(bloom,0,dt*(aiming?9:6));
        cooldown-=dt;
        bool fire=false,wantAim=false;
        if(InputAllowed){
            if(Input.GetKeyDown(KeyCode.Q))Holstered=!Holstered;
            if(Input.GetKeyDown(KeyCode.Alpha1)){Holstered=false;Select(Weapon.Sidearm);}
            if(Input.GetKeyDown(KeyCode.Alpha2)&&owned[1]){Holstered=false;Select(Weapon.Scattergun);}
            float wheel=Input.mouseScrollDelta.y;
            if(Mathf.Abs(wheel)>.5f&&owned[0]&&owned[1]&&!holstered)Select(current==Weapon.Sidearm?Weapon.Scattergun:Weapon.Sidearm);
            fire=Input.GetMouseButton(0);wantAim=Input.GetMouseButton(1);
        }else if(Autopilot&&!Combat.Suspended){fire=AutoFire;wantAim=AutoAim;}
        bool ready=!holstered&&!Down&&!Combat.Suspended&&switchT>=1&&lower<.35f;
        aiming=wantAim&&ready&&!venting[(int)current];
        if(fire&&ready&&cooldown<=0&&!venting[(int)current]&&retract<.75f)Shoot();
        if(Down)aiming=false;
        float k=1-Mathf.Exp(-dt*28);
        kickPitch=Mathf.Lerp(kickPitch,0,1-Mathf.Exp(-dt*9));kickYaw=Mathf.Lerp(kickYaw,0,1-Mathf.Exp(-dt*9));
        vmKick=Mathf.Lerp(vmKick,0,k*.5f);
        shake=Mathf.MoveTowards(shake,0,dt*3);
        flashHurt=Mathf.MoveTowards(flashHurt,0,dt*1.6f);
        hitMark-=dt;
        for(int i=0;i<hits.Length;i++)hits[i].life-=dt;
    }

    void Shoot(){
        int w=(int)current;var g=guns[w];
        cooldown=g.interval;lastShot=Time.time;ViewShots++;
        heat[w]+=g.heatPerShot;
        var eye=Eye.transform;
        var muzzle=models[w].TransformPoint(Viewmodel.Of(current).muzzle);
        float spread=(aiming?g.adsSpread:g.spread)+bloom+speed*(aiming?.12f:.35f);
        Color32 bolt=new Color32(255,52,38,255); // blaster red
        bool any=false,killed=false;
        for(int p=0;p<g.pellets;p++){
            var dir=Cone(eye.forward,eye.up,eye.right,p==0&&g.pellets>1?spread*.25f:spread);
            Vector3 end;
            if(Physics.Raycast(eye.position,dir,out var hit,g.range,~0,Combat.Solid)){
                end=hit.point;
                if(hit.collider.TryGetComponent<Hostile>(out var foe)&&!foe.Dead){
                    float dmg=g.damage;
                    if(g.pellets>1)dmg*=Mathf.Lerp(1,.35f,Mathf.InverseLerp(7,22,hit.distance));
                    bool head=foe.IsHead(hit.point);
                    if(head)dmg*=1.6f;
                    any=true;
                    if(foe.Hurt(dmg,dir,hit.point,head))killed=true;
                }else{
                    Fx.I.Impact(hit.point,hit.normal,new Color32(255,80,50,255),true,g.pellets>1?.55f:1,p==0,p<2);
                }
            }else end=eye.position+dir*g.range;
            // Visible energy bolts: slower and shorter than bullet tracers so each shot reads as a blaster bolt.
            Fx.I.Tracer(muzzle,end,bolt,g.pellets>1?.045f:.065f,g.pellets>1?95:120,g.pellets>1?.9f:1.5f);
        }
        if(any){hitMark=killed?.4f:.16f;hitKill=killed;audio2D.PlayOneShot(killed?Synth.Kill:Synth.Tick,killed?.55f:.45f);}
        float fs=aiming?.6f:1;
        Fx.I.Flash(muzzle,(g.pellets>1?.17f:.11f)*fs,.05f,new Color32(255,70,50,255),models[w]);
        Fx.I.Flash(muzzle+eye.forward*.02f,(g.pellets>1?.09f:.055f)*fs,.04f,new Color32(255,225,215,255),models[w]);
        Fx.I.Light(muzzle+eye.forward*.15f,new Color(1,.28f,.2f),g.pellets>1?5:3.2f,g.pellets>1?7:5,.07f);
        audio2D.pitch=UnityEngine.Random.Range(.95f,1.05f);
        audio2D.PlayOneShot(g.pellets>1?Synth.Boom:Synth.Zap,g.pellets>1?.95f:.7f);
        kickPitch+=g.kick*(aiming?.6f:1);kickYaw+=UnityEngine.Random.Range(-.35f,.35f)*g.kick*.4f;
        vmKick+=g.vmKick*(aiming?.55f:1);
        bloom=Mathf.Min(bloom+(g.pellets>1?2:.55f),4);
        if(heat[w]>=1){heat[w]=1;venting[w]=true;ventLeft[w]=VentTime;audio2D.PlayOneShot(Synth.Vent,.55f);}
        else if(heat[w]>.78f&&heat[w]-g.heatPerShot<=.78f)audio2D.PlayOneShot(Synth.Warn,.25f);
    }
    static Vector3 Cone(Vector3 f,Vector3 up,Vector3 right,float degrees){
        var r=UnityEngine.Random.insideUnitCircle*Mathf.Tan(degrees*Mathf.Deg2Rad);
        return (f+up*r.y+right*r.x).normalized;
    }

    void LateUpdate(){
        if(hud){bool want=HudWanted;if(hud.enabled!=want)hud.enabled=want;}
        if(!Eye||!rig)return;
        float dt=Time.deltaTime;var cam=Eye.transform;
        // camera kick on top of whatever the look controller wrote this frame
        bool wantKick=Mathf.Abs(kickPitch)>.01f||Mathf.Abs(kickYaw)>.01f||shake>.01f;
        if(wantKick||camDriven){
            var cur=cam.localRotation;
            if(!camDriven||Quaternion.Angle(cur,camWritten)>.001f)camBase=cur;
            float sh=shake*shake;
            var off=Quaternion.Euler(-kickPitch+Mathf.Sin(Time.time*47)*sh*.6f,kickYaw+Mathf.Sin(Time.time*39)*sh*.6f,Mathf.Sin(Time.time*31)*sh*.8f);
            cam.localRotation=camBase*off;camWritten=cam.localRotation;
            camDriven=wantKick;
            if(!wantKick)cam.localRotation=camBase;
        }
        // FOV for aiming down sights
        float target=aiming?AdsFov:baseFov;
        if(aiming||fovDriven){
            fovNow=Mathf.Lerp(fovNow,target,1-Mathf.Exp(-dt*14));
            if(!aiming&&Mathf.Abs(fovNow-baseFov)<.05f){fovNow=baseFov;fovDriven=false;}else fovDriven=true;
            Eye.fieldOfView=fovNow;
        }else{baseFov=Eye.fieldOfView;fovNow=baseFov;}
        if(dt<=0)return;
        // states
        bool hide=holstered||Down||switchT<1;
        if(switchT<1){
            if(shown!=current){lower=Mathf.MoveTowards(lower,1,dt*6);if(lower>=1){shown=current;if(audio2D)audio2D.PlayOneShot(Synth.Draw,.45f);switchT=.5f;}}
            else{switchT=1;}
        }
        lower=Mathf.MoveTowards(lower,hide&&shown!=current||holstered||Down?1:0,dt*(holstered||Down?4:5));
        for(int i=0;i<2;i++){bool on=i==(int)shown&&lower<.99f;if(models[i].gameObject.activeSelf!=on)models[i].gameObject.SetActive(on);}
        bool lit=lower<.99f;if(fill.enabled!=lit)fill.enabled=lit;
        adsT=Mathf.MoveTowards(adsT,aiming?1:0,dt*7);
        float ads=Mathf.SmoothStep(0,1,adsT);
        ventPose=Mathf.MoveTowards(ventPose,venting[(int)shown]?1:0,dt*5);
        // retract when the muzzle would clip into a wall
        float near=.62f;
        if(Physics.SphereCast(cam.position,.06f,cam.forward,out var wall,near,~0,Combat.Solid)&&!wall.collider.TryGetComponent<Hostile>(out _))
            retract=Mathf.MoveTowards(retract,Mathf.Clamp01((near-wall.distance)/.42f),dt*6);
        else retract=Mathf.MoveTowards(retract,0,dt*4);
        // sway from look delta
        var e=cam.eulerAngles;var look=new Vector2(e.y,e.x);
        var d=new Vector2(Mathf.DeltaAngle(lastLook.x,look.x),Mathf.DeltaAngle(lastLook.y,look.y));lastLook=look;
        float swayAmt=Mathf.Lerp(1,.18f,ads);
        var swayTarget=new Vector3(-d.x*.0016f,d.y*.0016f,0)*swayAmt;
        swayTarget=Vector3.ClampMagnitude(swayTarget,.03f);
        sway=Vector3.SmoothDamp(sway,swayTarget,ref swayVel,.07f);
        // bob
        float moving=Mathf.Clamp01(speed/3);
        bobPhase+=dt*(2.2f+speed*2.1f);
        var bob=new Vector3(Mathf.Sin(bobPhase)*.011f,-Mathf.Abs(Mathf.Cos(bobPhase))*.009f,0)*moving*Mathf.Lerp(1,.2f,ads);
        float breathe=Mathf.Sin(Time.time*1.3f)*.0018f*(1-ads);
        var spec=Viewmodel.Of(shown);
        var p=Vector3.Lerp(spec.hip,spec.ads,ads)+sway+bob+new Vector3(0,breathe,0);
        p.z-=vmKick*.022f;p.y+=vmKick*.004f;
        p+=new Vector3(-.02f,-.06f,-.16f)*retract;
        p+=new Vector3(.03f,-.32f,-.05f)*Mathf.SmoothStep(0,1,lower);
        p+=new Vector3(.02f,-.02f,-.03f)*ventPose;
        var r=Quaternion.Euler(-vmKick*6-ventPose*6+retract*-28+lower*45+sway.y*-260+bob.y*-120,
            sway.x*-140+retract*-20+(1-ads)*spec.yaw,
            -sway.x*120+ventPose*-32+lower*-18+(1-ads)*-2.5f);
        models[(int)shown].localPosition=p;models[(int)shown].localRotation=r;
        // heat strip glow
        float h=heat[(int)shown];
        var hc=new Color(1,.3f,.05f)*Mathf.Lerp(.25f,14f,h*h)*(venting[(int)shown]?1.2f+.5f*Mathf.Sin(Time.time*40):1);
        heatMats[(int)shown].SetColor(EmissionId,hc);
    }
    static readonly int EmissionId=Shader.PropertyToID("_EmissionColor");

    // called by Fx while it builds the glow mesh: vent steam
    internal void EmitGlow(Fx fx){
        if(!Eye||ventPose<.05f||lower>.9f)return;
        var m=models[(int)shown];var spec=Viewmodel.Of(shown);
        float t=Time.time;
        for(int i=0;i<5;i++){
            float ph=(t*1.7f+i*.2f)%1;
            var p=m.TransformPoint(spec.vent+new Vector3(Mathf.Sin(i*2.1f+t*3)*.01f,ph*.09f,i*.02f-.04f));
            fx.GlowSprite(p,.05f+ph*.08f,new Color32(255,170,120,(byte)(ventPose*(1-ph)*60)));
        }
    }
    void OnDisable(){if(Eye&&fovDriven){Eye.fieldOfView=baseFov;fovDriven=false;}if(hud)hud.enabled=false;if(fill)fill.enabled=false;}
    void OnDestroy(){if(rig)Destroy(rig.gameObject);if(hud)Destroy(hud);if(Combat.Player==this)Combat.Player=null;}
}
