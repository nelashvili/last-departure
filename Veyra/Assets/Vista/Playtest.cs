using UnityEngine;
using System;
using System.IO;
using System.Collections;
using V=UnityEngine.Vector3;

// Playtest bot: DEPARTURE_CHECK=<dir> DEPARTURE_PLAYTEST=1 (with or without DEPARTURE_WALK=1).
// The route script in IntroCheck still drives the story, but every fight is
// actually played: enemies deal damage, and the bot aims at human speed, fires
// through Arsenal's autopilot inputs, strafes, retreats on low health and
// gets up after going down. Findings go to <dir>/Playtest.txt and the log.
public sealed partial class Departure {
    static readonly bool playtest=Environment.GetEnvironmentVariable("DEPARTURE_PLAYTEST")=="1";
    const float TurnRate=260, Reaction=.32f, FightLimit=150;

    void PlayNote(string line){
        Debug.Log("PLAYTEST "+line);
        var dir=Environment.GetEnvironmentVariable("DEPARTURE_CHECK");
        if(!string.IsNullOrEmpty(dir))File.AppendAllText(Path.Combine(dir,"Playtest.txt"),line+"\n");
    }

    IEnumerator PhaseClock(){
        var dir=Environment.GetEnvironmentVariable("DEPARTURE_CHECK");
        if(!string.IsNullOrEmpty(dir))File.WriteAllText(Path.Combine(dir,"Playtest.txt"),"Last Departure playtest "+DateTime.Now.ToString("yyyy-MM-dd HH:mm")+"\n");
        var last=stage;float since=Time.time;int run=auditRun;
        while(true){
            yield return null;
            if(stage!=last||run!=auditRun){
                PlayNote($"  phase {last} took {Time.time-since:F1}s (run {run})");
                if(stage==Phase.Escape||stage==Phase.End)StartCoroutine(LoungeCheck());
                last=stage;since=Time.time;run=auditRun;
            }
        }
    }

    // Known bug watch: Talla's group should leave the lounge once they have boarded.
    IEnumerator LoungeCheck(){
        for(int i=0;i<30;i++)yield return null;
        PlayNote($"  lounge at {stage}: evacuated {evacuated}, family visible {Cast.Anchor("family")!=null}, mira visible {Cast.Anchor("mira")!=null}");
    }

    static V AimPoint(Hostile h)=>h.transform.position+(h.Kind==Foe.Drone?V.zero:V.up*1.15f);

    bool Visible(Hostile h){
        var from=eye.transform.position;var to=AimPoint(h)-from;
        if(!Physics.Raycast(from,to,out var hit,to.magnitude+.5f))return true;
        return hit.transform.IsChildOf(h.transform)||hit.distance>to.magnitude-.3f;
    }

    IEnumerator PlayFight(Encounter e){
        var cc=walk.GetComponent<CharacterController>();
        string name=e.name;
        float t0=Time.time,minHp=arsenal.Health,taken=0,lastHp=arsenal.Health,acquired=0,blind=0;
        int downs=0,shots0=arsenal.ViewShots,spawned=e.Total;
        Action onDown=()=>downs++;arsenal.Downed+=onDown;
        while(inTransit)yield return null;
        walk.enabled=false;
        float yaw=walk.transform.eulerAngles.y,pitch=eye.transform.localEulerAngles.x;if(pitch>180)pitch-=360;
        Hostile target=null;bool shot=false;
        arsenal.Autopilot=true;arsenal.Holstered=false;
        while(e&&fight==e&&e.Alive>0&&Time.time-t0<FightLimit){
            if(modal){Pick(0);yield return null;yield return null;continue;}   // "Get up" after a down
            float hp=arsenal.Health;if(hp<lastHp)taken+=lastHp-hp;lastHp=hp;minHp=Mathf.Min(minHp,hp);
            // Nearest visible living hostile.
            Hostile best=null;float bd=1e9f;
            foreach(var h in Hostile.All){
                if(!h||h.Dead||!h.gameObject.activeInHierarchy)continue;
                float d=V.Distance(h.transform.position,walk.transform.position);
                if(d<bd&&Visible(h)){bd=d;best=h;}
            }
            if(best!=target){target=best;acquired=Time.time;}
            float err=180;
            if(target){
                blind=0;
                var dir=AimPoint(target)-eye.transform.position;
                float wantYaw=Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg;
                float wantPitch=-Mathf.Asin(Mathf.Clamp(dir.normalized.y,-1,1))*Mathf.Rad2Deg;
                if(Time.time-acquired>Reaction){
                    yaw=Mathf.MoveTowardsAngle(yaw,wantYaw,TurnRate*Time.deltaTime);
                    pitch=Mathf.MoveTowards(pitch,wantPitch,TurnRate*Time.deltaTime);
                }
                err=Mathf.Abs(Mathf.DeltaAngle(yaw,wantYaw))+Mathf.Abs(pitch-wantPitch);
                arsenal.Equipped=arsenal.Has(Weapon.Scattergun)&&bd<7?Weapon.Scattergun:Weapon.Sidearm;
            }else{
                // Nothing in sight: turn toward the nearest living hostile to find it.
                blind+=Time.deltaTime;
                Hostile any=null;float ad=1e9f;
                foreach(var h in Hostile.All)if(h&&!h.Dead){float d=V.Distance(h.transform.position,walk.transform.position);if(d<ad){ad=d;any=h;}}
                if(any){var dir=any.transform.position-walk.transform.position;yaw=Mathf.MoveTowardsAngle(yaw,Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg,TurnRate*.5f*Time.deltaTime);}
                pitch=Mathf.MoveTowards(pitch,0,90*Time.deltaTime);
            }
            int w=(int)arsenal.Equipped;
            bool hurt=hp<35;
            bool hot=arsenal.ViewHeat(w)>.85f||arsenal.ViewVenting(w);
            arsenal.AutoAim=target&&bd>5&&!hurt;
            arsenal.AutoFire=target&&err<3f&&!hot&&!hurt;
            // Move: strafe while fighting, back off when hurt, advance when blind for a while.
            var right=Quaternion.Euler(0,yaw,0)*V.right;var fwd=Quaternion.Euler(0,yaw,0)*V.forward;
            V move=right*Mathf.Sin((Time.time-t0)*1.3f)*.8f;
            if(hurt)move+=-fwd*1.2f;else if(blind>2.5f)move+=fwd*1.4f;
            if(!arsenal.Down&&cc.enabled)cc.Move(move*Time.deltaTime*2.2f+V.down*Time.deltaTime*2);
            walk.transform.rotation=Quaternion.Euler(0,yaw,0);eye.transform.localRotation=Quaternion.Euler(pitch,0,0);
            if(!shot&&Time.time-t0>3&&auditRun==0){shot=true;yield return Shot("Play_"+name.Replace(" ","_").Replace("'",""));}
            yield return null;
        }
        arsenal.AutoFire=false;arsenal.AutoAim=false;arsenal.Autopilot=false;arsenal.Downed-=onDown;
        bool timeout=e&&fight==e&&e.Alive>0;
        int corpses=0;foreach(var h in Hostile.All)if(h&&h.Dead)corpses++;
        PlayNote($"FIGHT run {auditRun} '{name}' {(timeout?"TIMEOUT alive "+e.Alive:"cleared")} in {Time.time-t0:F1}s, enemies {spawned}, min health {minHp:F0}, damage taken {taken:F0}, downs {downs}, shots {arsenal.ViewShots-shots0}, bodies left {corpses}");
        if(timeout)e.KillAll();
    }
    // Viewmodel inspection: DEPARTURE_CHECK=<dir> DEPARTURE_VIEWMODEL=1 (batch mode).
    // Captures each weapon from the player's eye (idle, firing, aiming, venting) and from an
    // orbit camera clipped to 1.5 m, so the hands can be judged against the grip.
    IEnumerator InspectViewmodel(string dir){
        while(inTransit)yield return null;
        for(int i=0;i<30;i++)yield return null;
        walk.enabled=false;
        arsenal.Give(Weapon.Scattergun);arsenal.Autopilot=true;arsenal.Holstered=false;arsenal.HideHud=true;
        eye.transform.localRotation=Quaternion.identity;
        var cam=new GameObject("Inspect").AddComponent<Camera>();
        cam.clearFlags=CameraClearFlags.SolidColor;cam.backgroundColor=new Color(.32f,.34f,.37f);
        cam.nearClipPlane=.01f;cam.farClipPlane=1.5f;cam.fieldOfView=30;cam.enabled=false;
        var light=new GameObject("Inspect light").AddComponent<Light>();light.type=LightType.Directional;light.intensity=1.2f;light.enabled=false;
        foreach(var w in new[]{Weapon.Sidearm,Weapon.Scattergun}){
            arsenal.Equipped=w;string n=w==Weapon.Sidearm?"pistol":"scatter";
            for(float t=0;t<1.4f;t+=Time.deltaTime)yield return null;
            yield return Shot("VM_"+n+"_hip");
            arsenal.AutoFire=true;for(int i=0;i<3;i++)yield return null;arsenal.AutoFire=false;
            yield return Shot("VM_"+n+"_fire");
            for(float t=0;t<.5f;t+=Time.deltaTime)yield return null;
            arsenal.AutoAim=true;for(float t=0;t<.8f;t+=Time.deltaTime)yield return null;
            yield return Shot("VM_"+n+"_aim");arsenal.AutoAim=false;
            for(float t=0;t<.8f;t+=Time.deltaTime)yield return null;
            // orbit: freeze sway by suspending combat, then render around the model
            Combat.Suspended=true;yield return null;
            var model=arsenal.ViewModel((int)w);
            var centre=model.position+model.forward*(w==Weapon.Sidearm?.04f:.13f);float dist=w==Weapon.Sidearm?.42f:.7f;
            light.enabled=true;light.transform.rotation=Quaternion.LookRotation(model.forward*.4f-model.up+model.right*.3f);
            int k=0;
            foreach(var (yaw,pitch) in new[]{(90f,5f),(-90f,5f),(150f,20f),(-150f,20f),(180f,-25f),(0f,35f),(60f,-30f),(-60f,-30f)}){
                var rot=model.rotation*Quaternion.Euler(pitch,yaw,0);
                cam.transform.position=centre-rot*Vector3.forward*dist;cam.transform.rotation=rot;
                var rt=RenderTexture.GetTemporary(900,900,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
                cam.targetTexture=rt;cam.Render();cam.targetTexture=null;
                var prev=RenderTexture.active;RenderTexture.active=rt;
                var tex=new Texture2D(900,900,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,900,900),0,0);tex.Apply();
                RenderTexture.active=prev;RenderTexture.ReleaseTemporary(rt);
                File.WriteAllBytes(Path.Combine(dir,$"VM_{n}_orbit{k++}.png"),tex.EncodeToPNG());Destroy(tex);
                yield return null;
            }
            light.enabled=false;Combat.Suspended=false;
            // venting pose
            arsenal.AutoFire=true;for(float t=0;t<6&&!arsenal.ViewVenting((int)w);t+=Time.deltaTime)yield return null;
            arsenal.AutoFire=false;for(float t=0;t<.35f;t+=Time.deltaTime)yield return null;
            yield return Shot("VM_"+n+"_vent");
            for(float t=0;t<3;t+=Time.deltaTime)yield return null;
        }
        // Motion strip from the eye: holster/draw, idle, walk, run, fire, aim, vent, switch.
        string reel=Path.Combine(dir,"Motion");Directory.CreateDirectory(reel);arsenal.HideHud=false;
        var cc=walk.GetComponent<CharacterController>();
        arsenal.Equipped=Weapon.Sidearm;arsenal.Holstered=true;
        int f=0;float clock=0;
        string[] beats={"holstered","draw","idle","walk","run","fire","aim","aimfire","switch","scatter walk","scatter fire","holster"};
        for(int b=0;b<beats.Length;b++){
            string beat=beats[b];
            if(beat=="draw")arsenal.Holstered=false;
            if(beat=="switch")arsenal.Equipped=Weapon.Scattergun;
            if(beat=="holster")arsenal.Holstered=true;
            arsenal.AutoAim=beat=="aim"||beat=="aimfire";
            for(int i=0;i<24;i++){
                arsenal.AutoFire=beat=="fire"||beat=="aimfire"||beat=="scatter fire";
                float speed=beat=="walk"||beat=="scatter walk"?2.8f:beat=="run"?5.2f:0;
                if(speed>0){float side=Mathf.Sin(clock*.8f);cc.Move((walk.transform.forward*.3f+walk.transform.right*side)*speed*Time.deltaTime+V.down*.02f);}
                clock+=Time.deltaTime;
                yield return Shot($"m{f++:D4}_{beat.Replace(' ','_')}",reel);
            }
        }
        arsenal.AutoFire=false;arsenal.AutoAim=false;
        Debug.Log("VIEWMODEL COMPLETE");
    }
    // Scene tour: DEPARTURE_CHECK=<dir> DEPARTURE_TOUR=<build index> (batch). Captures fixed viewpoints.
    IEnumerator Tour(string dir,int index){
        if(index!=0){Transit(index);while(inTransit)yield return null;}
        for(int i=0;i<40;i++)yield return null;
        walk.enabled=false;var cc=walk.GetComponent<CharacterController>();cc.enabled=false;
        var views=index==2?new[]{(new V(0,.05f,-33),new V(0,1.5f,0)),(new V(0,.05f,-25),new V(0,3,15)),(new V(-15,.05f,-25),new V(5,2,0)),
            (new V(16,.05f,-24),new V(0,2,0)),(new V(0,.05f,-6),new V(0,3,18)),(new V(-18.6f,6.1f,-12),new V(8,1,0)),
            (new V(12,.05f,-12),new V(8,2,-4)),(new V(0,.05f,4),new V(0,1.8f,12)),(new V(17,.05f,8),new V(30,5,4))}
            :index==0?new[]{(new V(-10.4f,.05f,-3.2f),new V(-12.6f,1.0f,-3.9f)),(new V(.6f,.05f,-2.4f),new V(2.6f,1.5f,-1.4f))}
            :new[]{(walk.transform.position,walk.transform.position+walk.transform.forward)};
        int k=0;
        foreach(var (pos,look) in views){
            walk.transform.position=pos;var d=look-(pos+V.up*1.61f);
            walk.transform.rotation=Quaternion.Euler(0,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,0);
            eye.transform.localRotation=Quaternion.Euler(-Mathf.Asin(d.normalized.y)*Mathf.Rad2Deg,0,0);
            for(int i=0;i<4;i++)yield return null;
            yield return Shot($"Tour{index}_{k++:D2}");
        }
        Debug.Log("TOUR COMPLETE");
    }
}
