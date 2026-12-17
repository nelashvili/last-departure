using UnityEngine;
using System.Collections.Generic;

// One enemy. CharacterController movement with capsule-cast steering, cover use, LOS raycasts,
// procedural animation and a ragdoll-lite death. Identified by component (no layers/tags).
public sealed class Hostile : MonoBehaviour {
    internal static readonly List<Hostile> All=new List<Hostile>();
    public Foe Kind{get;private set;}
    public bool Dead{get;private set;}
    public float Health{get;private set;}

    struct Stats{public float hp,speed,damage,gap,restMin,restMax,spread,moveSpread,boltSpeed,height,radius,headZone,prefer;public int burst;public Color32 bolt;public float boltWidth;}
    static Stats For(Foe f){
        switch(f){
            case Foe.Drone:return new Stats{hp=40,speed=5.2f,damage=4,burst=2,gap=.13f,restMin=1.1f,restMax=1.9f,spread=3.2f,moveSpread=1.4f,boltSpeed=34,height=.6f,radius=.3f,prefer=7,bolt=new Color32(255,40,30,255),boltWidth=.045f};
            case Foe.Heavy:return new Stats{hp=420,speed=1.55f,damage=6,burst=8,gap=.11f,restMin=1.8f,restMax=2.6f,spread=3.4f,moveSpread=1.1f,boltSpeed=36,height=2.12f,radius=.48f,headZone=.36f,prefer=7,bolt=new Color32(255,60,30,255),boltWidth=.075f};
            case Foe.Boarder:return new Stats{hp=120,speed=3.6f,damage=8,burst=4,gap=.13f,restMin=1.3f,restMax=2.2f,spread=1.9f,moveSpread=1.05f,boltSpeed=42,height=1.86f,radius=.36f,headZone=.32f,prefer=9,bolt=new Color32(60,200,255,255),boltWidth=.055f};
            default:return new Stats{hp=90,speed=3.3f,damage=8,burst=3,gap=.17f,restMin=1.6f,restMax=2.7f,spread=2.5f,moveSpread=1.3f,boltSpeed=40,height=1.8f,radius=.34f,headZone=.3f,prefer=9,bolt=new Color32(255,150,40,255),boltWidth=.055f};
        }
    }

    Stats st;Encounter owner;Vector3[] cover;
    CharacterController cc;AudioSource voice,hum;
    HostileBody.Rig rig;
    enum Mode{Move,Hold,Advance}
    Mode mode;
    Vector3 goal,lastKnown,vel,peekSpot;int coverIndex=-1;
    float vy,think,holdTime,holdMax,rest,peekT,blindTime,stuckT,sideHold,retarget;
    int coverType;// 0 exposed, 1 low, 2 tall (sidestep peek), 3 useless
    bool peeking,token,seeing,contact;int shotsLeft;float shotT;
    int side=1;Vector3 stuckFrom;
    // animation
    float crouch,crouchTarget,phase,flinch,aimPitch,lookYaw,recoil;
    // death
    float fallAngle,fallVel,deadT;Vector3 fallAxis,gunVel,gunSpin;bool settled;

    internal static Hostile Create(Spawn s,Encounter owner){
        var g=new GameObject(s.foe+" ("+owner.name+")");
        g.transform.SetParent(owner.transform,false);
        g.transform.SetPositionAndRotation(s.position,Quaternion.Euler(0,s.yaw,0));
        var h=g.AddComponent<Hostile>();h.Setup(s,owner);return h;
    }
    void Setup(Spawn s,Encounter e){
        Kind=s.foe;owner=e;st=For(Kind);Health=st.hp;cover=s.cover??new Vector3[0];
        Synth.Make();
        cc=gameObject.AddComponent<CharacterController>();
        cc.height=st.height;cc.radius=st.radius;cc.center=Kind==Foe.Drone?Vector3.zero:Vector3.up*(st.height*.5f);
        cc.slopeLimit=45;cc.stepOffset=Kind==Foe.Drone?.05f:.3f;cc.skinWidth=.03f;cc.minMoveDistance=0;
        rig=HostileBody.Build(Kind,transform);
        voice=gameObject.AddComponent<AudioSource>();Fx.Spatial(voice,2,45);
        if(Kind==Foe.Drone){
            hum=gameObject.AddComponent<AudioSource>();Fx.Spatial(hum,1,18);
            hum.clip=Synth.Whine;hum.loop=true;hum.volume=.32f;hum.pitch=Random.Range(.92f,1.08f);hum.Play();
        }
        mode=cover.Length>0?Mode.Move:Mode.Advance;
        if(mode==Mode.Move){coverIndex=Choose(-1);if(coverIndex<0)mode=Mode.Advance;else goal=cover[coverIndex];}
        rest=Random.Range(.3f,1.2f);think=Random.value*.2f;
        lastKnown=Combat.Player?Combat.Player.transform.position:transform.position+transform.forward*5;
        stuckFrom=transform.position;retarget=0;
        All.Add(this);
    }
    void OnDestroy(){All.Remove(this);if(token&&owner)owner.tokens--;}
    internal void Detach(){token=false;}

    // ---------- queries ----------
    Vector3 Pos=>transform.position;
    float Height=>cc.height;
    internal bool IsHead(Vector3 p)=>Kind!=Foe.Drone&&p.y>Pos.y+Height-st.headZone;
    static Vector3 Target(){var a=Combat.Player;return a.Eye.transform.position-Vector3.up*.38f;}
    static bool Sees(Vector3 from){
        var a=Combat.Player;if(!a||!a.Eye)return false;
        var to=Target()-from;float d=to.magnitude;
        if(Physics.Raycast(from,to/d,out var hit,d+.6f,~0,Combat.Solid))return hit.collider.gameObject==a.gameObject;
        return true;
    }
    Vector3 EyeAt(Vector3 feet,float h)=>feet+Vector3.up*h;
    int Classify(Vector3 p,out Vector3 peek){
        peek=p;
        if(!Combat.Player)return 3;
        bool low=Sees(EyeAt(p,.9f)),high=Sees(EyeAt(p,Kind==Foe.Heavy?1.9f:1.55f));
        if(low)return 0;
        if(high)return 1;
        var to=Combat.Player.transform.position-p;to.y=0;
        var right=Vector3.Cross(Vector3.up,to.normalized);
        for(int s=-1;s<=1;s+=2){
            var q=p+right*(s*.85f);
            if(Physics.Raycast(p+Vector3.up*1.1f,right*s,.85f+st.radius,~0,Combat.Solid))continue;
            if(Sees(EyeAt(q,1.5f))){peek=q;return 2;}
        }
        return 3;
    }
    int Choose(int exclude){
        if(cover.Length==0||!Combat.Player)return -1;
        var player=Combat.Player.transform.position;
        int best=-1;float score=-99;
        for(int i=0;i<cover.Length;i++){
            if(i==exclude||owner.Claimed(cover[i],this))continue;
            int t=Classify(cover[i],out _);
            float s=t==1?3:t==2?2.6f:t==0?1:.2f;
            float d=Vector3.Distance(cover[i],player);
            s-=Mathf.Abs(d-st.prefer)*.12f;if(d<4)s-=3;
            s-=Vector3.Distance(cover[i],Pos)*.04f;
            if(Kind==Foe.Boarder&&exclude>=0&&d<Vector3.Distance(Pos,player))s+=.8f;
            s+=Random.value*.4f;
            if(s>score){score=s;best=i;}
        }
        return best;
    }
    internal Vector3 Claim=>coverIndex>=0&&!Dead?cover[coverIndex]:new Vector3(1e6f,0,0);

    // ---------- damage ----------
    /// returns true if this hit killed
    internal bool Hurt(float dmg,Vector3 dir,Vector3 point,bool head){
        if(Dead)return false;
        Health-=dmg;flinch=Mathf.Min(1.4f,flinch+.6f+dmg/80);
        lastKnown=Combat.Player?Combat.Player.transform.position:lastKnown;
        var fx=Fx.I;
        Color32 c=Kind==Foe.Boarder?new Color32(120,220,255,255):new Color32(255,170,90,255);
        for(int i=0;i<(head?10:6);i++)fx.Spark(point,(-dir+Random.insideUnitSphere).normalized*Random.Range(1.5f,4),Random.Range(.12f,.3f),c,.012f,.03f);
        fx.Flash(point-dir*.05f,head?.35f:.22f,.06f,c);
        fx.Play(Synth.Impacts[Random.Range(0,3)],point,.45f,.75f);
        if(Health<=0){Die(dir);return true;}
        if(Kind==Foe.Merc&&Random.value<.4f)Combat.Say("merc_hit",Pos+Vector3.up*1.6f,2.5f);
        if(mode==Mode.Hold&&peeking&&Random.value<.5f)EndPeek();
        return false;
    }
    internal void Kill(){if(!Dead){Health=0;Die(transform.forward*-1,true);}}

    void Die(Vector3 dir,bool silent=false){
        Dead=true;if(token){owner.tokens--;token=false;}
        cc.enabled=false;
        if(hum)hum.Stop();
        var dead=Kit.Palette[Kit.Dead];
        foreach(var r in rig.glow){
            var m=r.sharedMaterials;
            for(int i=0;i<m.Length;i++){if(m[i]==Kit.Palette[Kit.Amber]||m[i]==Kit.Palette[Kit.Cyan]||m[i]==Kit.Palette[Kit.Red])m[i]=dead;}
            r.sharedMaterials=m;
        }
        dir.y=0;if(dir.sqrMagnitude<1e-4f)dir=-transform.forward;dir.Normalize();
        if(Kind==Foe.Drone){vel=dir*3+Vector3.up*1.5f;gunSpin=Random.onUnitSphere*500;}
        else{
            var fall=dir;
            if(Physics.Raycast(Pos+Vector3.up*.9f,fall,1.9f,~0,Combat.Solid)){
                fall=-dir;
                if(Physics.Raycast(Pos+Vector3.up*.9f,fall,1.9f,~0,Combat.Solid))fall=Vector3.Cross(Vector3.up,dir);
            }
            fallAxis=transform.InverseTransformDirection(Vector3.Cross(Vector3.up,fall)).normalized;
            fallVel=1.1f+Random.value*.6f;
            if(rig.gun){rig.gun.SetParent(transform,true);gunVel=fall*1.5f+Vector3.up*1.2f;gunSpin=new Vector3(Random.Range(-300,300),Random.Range(-200,200),Random.Range(-300,300));}
        }
        if(!silent){
            voice.PlayOneShot(Kind==Foe.Drone?Synth.Pop:Synth.Hurt,Kind==Foe.Drone?.9f:.5f);
            owner.Died(this);
        }else owner.Died(this,true);
    }

    // ---------- behaviour ----------
    void Update(){
        float dt=Time.deltaTime;
        if(Combat.Suspended||dt<=0)return;
        if(Dead){Fallen(dt);return;}
        var player=Combat.Player;
        bool live=Combat.Live&&player.Eye;
        think-=dt;
        if(think<=0){
            think=.18f;
            seeing=live&&Sees(EyeAt(Pos,Kind==Foe.Drone?0:Height-.25f));
            if(seeing){lastKnown=player.transform.position;blindTime=0;if(!contact){contact=true;owner.Contact(this);}}
        }
        if(!seeing)blindTime+=dt;
        if(Kind==Foe.Drone)DroneThink(dt,live);
        else if(Kind==Foe.Heavy)HeavyThink(dt,live);
        else TrooperThink(dt,live);
        Animate(dt);
    }

    void TrooperThink(float dt,bool live){
        float dist=live?Vector3.Distance(Pos,Combat.Player.transform.position):99;
        switch(mode){
            case Mode.Move:{
                bool arrived=Steer(goal,st.speed,dt);
                crouchTarget=0;
                if(Kind==Foe.Boarder)FireCycle(dt,live,true);
                if(arrived){mode=Mode.Hold;holdTime=0;holdMax=Random.Range(7f,13f);coverType=Classify(goal,out peekSpot);peeking=false;rest=Random.Range(.2f,.9f);}
                else if(Stuck(dt)){coverIndex=Choose(coverIndex);if(coverIndex<0){mode=Mode.Advance;}else goal=cover[coverIndex];}
                break;}
            case Mode.Hold:{
                holdTime+=dt;retarget-=dt;
                if(retarget<=0){retarget=1.2f;if(!peeking){coverType=Classify(coverIndex>=0?cover[coverIndex]:Pos,out peekSpot);}}
                var home=coverIndex>=0?cover[coverIndex]:goal;
                bool relocate=(live&&dist<3.6f)||holdTime>holdMax||coverType==3&&blindTime>2.5f||coverType==0&&holdTime>4.5f;
                if(relocate&&!peeking){Relocate();break;}
                if(coverType==2)Steer(peeking?peekSpot:home,st.speed*.75f,dt);
                else if(coverType==0&&peeking){Steer(home+Vector3.right*Mathf.Sin(Time.time*.9f+GetInstanceID())*.6f,1.4f,dt);}
                else Steer(home,st.speed*.6f,dt);
                crouchTarget=coverType==1&&!peeking?1:coverType==0&&!peeking?.55f:0;
                FireCycle(dt,live,false);
                break;}
            case Mode.Advance:{
                crouchTarget=0;
                if(seeing&&live&&dist<st.prefer+3){mode=Mode.Hold;goal=Pos;coverIndex=-1;holdTime=0;holdMax=Random.Range(4f,7f);coverType=Classify(Pos,out peekSpot);break;}
                Steer(lastKnown,st.speed*.85f,dt);
                FireCycle(dt,live,true);
                if(Stuck(dt)){side=-side;}
                break;}
        }
    }
    void Relocate(){
        if(peeking)EndPeek();
        int next=Choose(coverIndex);
        if(next>=0){coverIndex=next;goal=cover[next];mode=Mode.Move;stuckT=0;stuckFrom=Pos;
            Combat.Say(Kind==Foe.Boarder?"boarder_push":"merc_flank",Pos+Vector3.up*1.6f,4);}
        else{mode=Mode.Advance;coverIndex=-1;}
    }
    void FireCycle(float dt,bool live,bool onTheMove){
        if(!live){if(peeking)EndPeek();return;}
        if(!peeking){
            rest-=dt;
            if(rest<=0&&(seeing||coverType==1||coverType==2)&&owner.TakeToken(this)){token=true;peeking=true;peekT=0;shotsLeft=st.burst;shotT=Kind==Foe.Heavy?.5f:.38f;}
            return;
        }
        peekT+=dt;shotT-=dt;
        if(shotT<=0&&shotsLeft>0){
            if(seeing&&Sees(rig.muzzle.position)){Shoot(onTheMove?1.6f:0);shotsLeft--;}
            shotT=st.gap;
        }
        if(shotsLeft<=0&&shotT<=0||peekT>2.4f)EndPeek();
    }
    void EndPeek(){
        peeking=false;rest=Random.Range(st.restMin,st.restMax)*(owner.Alive<=1?.8f:1);
        if(token){owner.tokens--;token=false;}
    }
    void Shoot(float extra){
        var player=Combat.Player;
        var m=rig.muzzle.position;
        var to=Target()-m;
        float spread=st.spread+extra+player.Velocity.magnitude*st.moveSpread*(new Vector2(vel.x,vel.z).magnitude>.6f?1.25f:1);
        var r=Random.insideUnitCircle*Mathf.Tan(spread*Mathf.Deg2Rad);
        var f=to.normalized;var right=Vector3.Cross(Vector3.up,f).normalized;var up=Vector3.Cross(f,right);
        var dir=(f+right*r.x+up*r.y).normalized;
        Fx.I.Bolt(m,dir,st.boltSpeed,st.damage,st.bolt,cc,st.boltWidth,Kind==Foe.Drone?.8f:1.4f);
        Fx.I.Flash(m,Kind==Foe.Heavy?.38f:.24f,.06f,st.bolt);
        Fx.I.Light(m+dir*.2f,(Color)st.bolt,2.4f,4,.06f,true);
        voice.pitch=Random.Range(.93f,1.07f)*(Kind==Foe.Boarder?1.15f:1);
        voice.PlayOneShot(Kind==Foe.Drone?Synth.DroneShot:Kind==Foe.Heavy?Synth.HeavyShot:Synth.EnemyShot,.85f);
        recoil=1;
    }

    void HeavyThink(float dt,bool live){
        float dist=live?Vector3.Distance(Pos,Combat.Player.transform.position):99;
        crouchTarget=0;
        if(!live){Steer(Pos,0,dt);return;}
        if(seeing&&dist<st.prefer){
            var to=Combat.Player.transform.position-Pos;to.y=0;
            var strafe=Vector3.Cross(Vector3.up,to.normalized)*side;
            if(Blocked(strafe,.8f))side=-side;
            Steer(Pos+strafe*2,.6f,dt);
        }else{
            Steer(coverIndex>=0&&mode==Mode.Move?goal:lastKnown,st.speed,dt);
            if(mode==Mode.Move&&Vector3.Distance(Pos,goal)<.6f)mode=Mode.Advance;
            if(Stuck(dt))side=-side;
        }
        // heavies do not wait for a firing token; they lay down long bursts
        if(!peeking){rest-=dt;if(rest<=0&&seeing){peeking=true;peekT=0;shotsLeft=st.burst;shotT=.45f;}}
        else{
            peekT+=dt;shotT-=dt;
            if(shotT<=0&&shotsLeft>0){if(seeing)Shoot(0);shotsLeft--;shotT=st.gap;}
            if(shotsLeft<=0){peeking=false;rest=Random.Range(st.restMin,st.restMax);}
        }
    }

    void DroneThink(float dt,bool live){
        var player=live?Combat.Player.transform.position:Pos;
        retarget-=dt;
        if(retarget<=0||Vector3.Distance(Pos,goal)<.5f){
            retarget=Random.Range(1.6f,2.8f);
            if(live){
                var from=Pos-player;from.y=0;float ang=Mathf.Atan2(from.z,from.x);
                for(int tries=0;tries<6;tries++){
                    float a=ang+Random.Range(-1.1f,1.1f);float rad=Random.Range(4.5f,8.5f);
                    var p=player+new Vector3(Mathf.Cos(a)*rad,Random.Range(1.7f,2.7f),Mathf.Sin(a)*rad);
                    if(Physics.CheckSphere(p,.45f,~0,Combat.Solid))continue;
                    var d=p-Pos;
                    if(Physics.SphereCast(Pos,.28f,d.normalized,out _,d.magnitude,~0,Combat.Solid))continue;
                    if(!Sees(p))continue;
                    goal=p;break;
                }
            }else goal=Pos;
        }
        var to=goal-Pos;
        var want=Vector3.ClampMagnitude(to*2.2f,st.speed);
        vel=Vector3.MoveTowards(vel,want,dt*9);
        cc.Move((vel+Vector3.up*Mathf.Sin(Time.time*2.3f+GetInstanceID())*.25f)*dt);
        if(!live)return;
        if(!peeking){rest-=dt;if(rest<=0&&seeing){peeking=true;shotsLeft=st.burst;shotT=.25f;}}
        else{shotT-=dt;if(shotT<=0&&shotsLeft>0){if(seeing)Shoot(0);shotsLeft--;shotT=st.gap;}if(shotsLeft<=0){peeking=false;rest=Random.Range(st.restMin,st.restMax);}}
    }

    // ---------- locomotion ----------
    bool Blocked(Vector3 dir,float dist){
        var p=Pos;float r=cc.radius*.92f;
        var a=p+Vector3.up*(r+cc.stepOffset+.05f);var b=p+Vector3.up*Mathf.Max(r+cc.stepOffset+.06f,cc.height-r);
        if(!Physics.CapsuleCast(a,b,r,dir,out var hit,dist,~0,Combat.Solid))return false;
        return !hit.collider.TryGetComponent<Hostile>(out _);
    }
    bool Steer(Vector3 target,float speed,float dt){
        var to=target-Pos;to.y=0;float dist=to.magnitude;
        Vector3 want=Vector3.zero;
        bool arrived=dist<.35f;
        if(!arrived&&speed>0){
            var dir=to/dist;
            sideHold-=dt;
            if(Blocked(dir,.85f)){
                bool found=false;
                for(int k=1;k<=5&&!found;k++)for(int s=0;s<2&&!found;s++){
                    int sg=s==0?side:-side;
                    var d=Quaternion.Euler(0,k*30*sg,0)*dir;
                    if(!Blocked(d,.85f)){dir=d;found=true;if(sg!=side&&sideHold<=0){side=sg;}sideHold=1;}
                }
            }
            want=dir*Mathf.Min(speed,dist*2.5f+.4f);
        }
        // separation from squad mates
        for(int i=0;i<All.Count;i++){
            var o=All[i];if(o==this||o.Dead||o.Kind==Foe.Drone)continue;
            var d=Pos-o.Pos;d.y=0;float m=d.magnitude;
            if(m<1.1f&&m>1e-3f)want+=d/m*(1.1f-m)*2.5f;
        }
        vel=Vector3.MoveTowards(vel,want,dt*14);
        vy=cc.isGrounded?-2:vy-25*dt;
        cc.Move(new Vector3(vel.x,vy,vel.z)*dt);
        return arrived;
    }
    bool Stuck(float dt){
        stuckT+=dt;
        if(stuckT<1.4f)return false;
        bool stuck=Vector3.Distance(stuckFrom,Pos)<.3f&&vel.sqrMagnitude>.04f;
        stuckT=0;stuckFrom=Pos;
        if(stuck)side=-side;
        return stuck;
    }

    // ---------- animation ----------
    void Animate(float dt){
        var player=Combat.Player;
        Vector3 face;
        bool engaged=(seeing||peeking)&&player;
        if(engaged)face=player.transform.position-Pos;
        else face=new Vector3(vel.x,0,vel.z);
        face.y=0;
        if(face.sqrMagnitude>.01f){
            var q=Quaternion.LookRotation(face);
            transform.rotation=Quaternion.RotateTowards(transform.rotation,q,dt*(Kind==Foe.Drone?400:Kind==Foe.Heavy?120:320));
        }
        flinch=Mathf.MoveTowards(flinch,0,dt*4);recoil=Mathf.MoveTowards(recoil,0,dt*10);
        if(Kind==Foe.Drone){
            float pitch=0;
            if(player&&player.Eye){var to=Target()-Pos;pitch=-Mathf.Atan2(to.y,new Vector2(to.x,to.z).magnitude)*Mathf.Rad2Deg;}
            aimPitch=Mathf.Lerp(aimPitch,pitch,1-Mathf.Exp(-dt*8));
            var lean=transform.InverseTransformDirection(vel);
            rig.hull.localRotation=Quaternion.Euler(aimPitch+lean.z*6-recoil*8+flinch*20,0,-lean.x*9+Mathf.Sin(Time.time*3.1f)*4);
            if(hum)hum.pitch=.95f+vel.magnitude*.04f;
            return;
        }
        crouch=Mathf.MoveTowards(crouch,crouchTarget,dt*4);
        float h=st.height*Mathf.Lerp(1,.64f,crouch);
        if(Mathf.Abs(cc.height-h)>.01f){cc.height=h;cc.center=Vector3.up*h*.5f;}
        var local=transform.InverseTransformDirection(vel);local.y=0;
        float mv=Mathf.Clamp01(local.magnitude/3);
        phase+=dt*local.magnitude*(Kind==Foe.Heavy?3.2f:2.7f);
        float dirSign=local.z<-.2f?-1:1;
        float swing=Mathf.Sin(phase)*34*mv*dirSign;
        float c=crouch;
        float thighL=swing-c*72,thighR=-swing-c*72;
        float kneeL=Mathf.Max(0,Mathf.Sin(phase+1.2f))*50*mv+c*118;
        float kneeR=Mathf.Max(0,Mathf.Sin(phase+1.2f+Mathf.PI))*50*mv+c*118;
        rig.thighL.localRotation=Quaternion.Euler(-thighL,0,-local.x*4);rig.thighR.localRotation=Quaternion.Euler(-thighR,0,-local.x*4);
        rig.shinL.localRotation=Quaternion.Euler(kneeL,0,0);rig.shinR.localRotation=Quaternion.Euler(kneeR,0,0);
        float LegH(float t,float k){float a=t*Mathf.Deg2Rad,b=(k-t)*Mathf.Deg2Rad;return HostileBody.Thigh*Mathf.Cos(a)+HostileBody.Shin*Mathf.Cos(b)+.02f;}
        float hip=Mathf.Max(LegH(-thighL,kneeL),LegH(-thighR,kneeR));
        hip=Mathf.Min(hip,.94f)+Mathf.Abs(Mathf.Sin(phase))*.025f*mv;
        rig.hips.localPosition=new Vector3(0,hip,c*-.08f);
        // aim
        float pitch2=0,yaw=0;
        if(engaged&&player.Eye){
            var to=Target()-rig.arms.position;
            pitch2=-Mathf.Atan2(to.y,new Vector2(to.x,to.z).magnitude)*Mathf.Rad2Deg;
            yaw=Vector3.SignedAngle(transform.forward,new Vector3(to.x,0,to.z),Vector3.up);
        }
        bool raised=engaged||peeking;
        aimPitch=Mathf.Lerp(aimPitch,raised?pitch2:32,1-Mathf.Exp(-dt*9));
        lookYaw=Mathf.Lerp(lookYaw,Mathf.Clamp(yaw,-50,50),1-Mathf.Exp(-dt*9));
        rig.spine.localRotation=Quaternion.Euler(c*22+mv*9*dirSign-flinch*18,lookYaw*.5f,Mathf.Sin(phase)*3*mv);
        rig.arms.localRotation=Quaternion.Euler(aimPitch-c*22-recoil*4,lookYaw*.5f,0);
        rig.arms.localPosition=new Vector3(0,.46f,-recoil*.03f);
        rig.head.localRotation=Quaternion.Euler(Mathf.Clamp(aimPitch*.5f,-25,25)-c*10,lookYaw*.3f,flinch*10);
    }

    void Fallen(float dt){
        if(settled)return;
        deadT+=dt;
        if(Kind==Foe.Drone){
            vel.y-=12*dt;
            var step=vel*dt;
            if(Physics.SphereCast(Pos,.25f,step.normalized,out var hit,step.magnitude+.01f,~0,Combat.Solid)){
                transform.position=hit.point+hit.normal*.26f;
                if(deadT<5&&vel.magnitude>1.5f){
                    if(fallVel==0){Fx.I.Impact(hit.point,hit.normal,new Color32(255,90,40,255),true,2.2f);Fx.I.Light(hit.point+hit.normal*.4f,new Color(1,.35f,.1f),6,6,.25f);fallVel=1;}
                    vel=Vector3.Reflect(vel,hit.normal)*.35f;gunSpin*=.4f;
                }else{settled=true;}
            }else transform.position+=step;
            rig.hull.localRotation=Quaternion.Euler(gunSpin*dt)*rig.hull.localRotation;
            if(Random.value<.5f&&deadT<2.5f)Fx.I.Spark(Pos,Random.insideUnitSphere*2+Vector3.up,.4f,new Color32(255,120,40,255),.015f,.04f);
            if(deadT>8)settled=true;
            return;
        }
        float g=9.8f/1.0f;
        fallVel+=g*Mathf.Sin(fallAngle)*dt+.4f*dt;
        fallAngle+=fallVel*dt;
        if(fallAngle>=Mathf.PI*.5f-.04f){fallAngle=Mathf.PI*.5f-.04f;fallVel=-fallVel*.28f;if(Mathf.Abs(fallVel)<.25f)fallVel=0;}
        if(fallAngle<.3f&&fallVel<0)fallVel=.2f;
        rig.body.localRotation=Quaternion.AngleAxis(fallAngle*Mathf.Rad2Deg,fallAxis);
        rig.body.localPosition=Vector3.up*Mathf.Sin(fallAngle)*.13f*(Kind==Foe.Heavy?1.4f:1);
        float k=Mathf.Clamp01(deadT*3);
        crouch=Mathf.Lerp(crouch,deadT<.3f?.45f:.12f,1-Mathf.Exp(-dt*6));
        rig.thighL.localRotation=Quaternion.Slerp(rig.thighL.localRotation,Quaternion.Euler(crouch*60,0,-8),k);
        rig.thighR.localRotation=Quaternion.Slerp(rig.thighR.localRotation,Quaternion.Euler(crouch*20,0,10),k);
        rig.shinL.localRotation=Quaternion.Slerp(rig.shinL.localRotation,Quaternion.Euler(crouch*90,0,0),k);
        rig.shinR.localRotation=Quaternion.Slerp(rig.shinR.localRotation,Quaternion.Euler(crouch*30,0,0),k);
        rig.hips.localPosition=Vector3.Lerp(rig.hips.localPosition,new Vector3(0,.94f-crouch*.3f,0),k);
        rig.spine.localRotation=Quaternion.Slerp(rig.spine.localRotation,Quaternion.Euler(-12,0,6),dt*4);
        rig.arms.localRotation=Quaternion.Slerp(rig.arms.localRotation,Quaternion.Euler(75,15,0),dt*5);
        rig.head.localRotation=Quaternion.Slerp(rig.head.localRotation,Quaternion.Euler(-20,30,25),dt*3);
        if(rig.gun&&rig.gun.parent==transform){
            gunVel.y-=9.8f*dt;var step=gunVel*dt;
            if(Physics.Raycast(rig.gun.position,step.normalized,out var hit,step.magnitude+.05f,~0,Combat.Solid)){
                gunVel=Vector3.Reflect(gunVel,hit.normal)*.3f;gunSpin*=.3f;
                if(gunVel.magnitude<.4f){gunVel=Vector3.zero;gunSpin=Vector3.zero;}
            }else rig.gun.position+=step;
            rig.gun.rotation=Quaternion.Euler(gunSpin*dt)*rig.gun.rotation;
        }
        if(deadT>4)settled=true;
    }

    // glow sprites for eyes/visors and drone thrusters (drawn into the shared FX mesh)
    internal static void EmitAll(Fx fx){
        for(int i=0;i<All.Count;i++){
            var h=All[i];if(!h||h.Dead||!h.isActiveAndEnabled)continue;
            if(h.Kind==Foe.Drone){
                var t=h.rig.hull;
                fx.GlowSprite(t.TransformPoint(new Vector3(0,0,.29f)),.15f,new Color32(255,30,20,90));
                float fl=.8f+.2f*Mathf.Sin(Time.time*37+i);
                fx.GlowSprite(t.TransformPoint(new Vector3(-.19f,-.31f,0)),.16f*fl,new Color32(255,110,50,120));
                fx.GlowSprite(t.TransformPoint(new Vector3(.19f,-.31f,0)),.16f*fl,new Color32(255,110,50,120));
            }else{
                var hd=h.rig.head;
                Color32 c=h.Kind==Foe.Merc?new Color32(255,120,30,70):h.Kind==Foe.Boarder?new Color32(60,200,255,80):new Color32(255,30,20,80);
                fx.GlowSprite(hd.TransformPoint(new Vector3(0,.17f,.16f)),.2f,c);
            }
        }
    }
}
