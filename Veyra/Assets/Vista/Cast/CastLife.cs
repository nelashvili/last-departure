using UnityEngine;

enum Stance{Stand,Sit,SitBar,SitLow,Crouch,Lie,SitUp,Lean,Desk,Stall,Holo,HoldBag,Pockets,Kid,Comfort,CrossArms,Comm}

// Idle life for one character: breathing, weight shifts, blinking, head turning to the player within ~4 m,
// and occasional gestures layered over a base stance. Drives the skin skeleton and facial blend shapes.
sealed class CastLife : MonoBehaviour {
    enum J{Pelvis,Spine,Head,UpperL,ForeL,UpperR,ForeR,ThighL,ShinL,ThighR,ShinR,Count}
    public Rig rig;public Stance stance;public float seatY=-1;   // seat height for sitting stances
    public bool gestures=true,lookAtPlayer=true;public float lookRange=4f;
    public static Transform Viewer;
    readonly Vector3[] pose=new Vector3[(int)J.Count];
    readonly Vector3[] add=new Vector3[(int)J.Count];
    Transform[] joints;
    float t,seed,nextGesture,gestureT=-1,gestureLen,blinkAt,blinkT=-1;int gesture;
    float yaw,pitch,spineYaw;float pelvisY,pelvisZ;bool freeL,freeR;
    static readonly System.Random rnd=new System.Random(5);
    float R(float a,float b)=>a+(float)rnd.NextDouble()*(b-a);

    public void Init(Rig r,Stance s,float seat=-1){
        rig=r;stance=s;seatY=seat;
        joints=new[]{r.pelvis,r.spine,r.head,r.upperL,r.foreL,r.upperR,r.foreR,r.thighL,r.shinL,r.thighR,r.shinR};
        seed=R(0,100);nextGesture=R(2,9);blinkAt=R(1,4);
        Apply(s);Tick(0);
    }
    void Set(J j,float x,float y,float z){pose[(int)j]=new Vector3(x,y,z);}
    public void Apply(Stance s){
        stance=s;
        for(int i=0;i<pose.Length;i++)pose[i]=Vector3.zero;
        float hip=rig.hipY;pelvisY=hip;pelvisZ=0;freeL=freeR=true;
        // relaxed standing arms and legs
        Set(J.UpperL,2,0,-6);Set(J.UpperR,2,0,6);Set(J.ForeL,-14,0,0);Set(J.ForeR,-12,0,0);
        Set(J.ThighL,0,0,-2.5f);Set(J.ThighR,0,0,2.5f);
        float seat=(seatY>0?seatY:.45f)/rig.scale;
        switch(s){
            case Stance.Sit:case Stance.SitBar:case Stance.SitLow:{
                pelvisY=seat+.085f*rig.s;pelvisZ=-.02f;
                float knee=s==Stance.SitLow?-72:-86;
                Set(J.ThighL,knee,-6,-3);Set(J.ThighR,knee,6,3);
                float shinA=s==Stance.SitBar?60:s==Stance.SitLow?105:84;
                Set(J.ShinL,shinA,0,0);Set(J.ShinR,shinA+(s==Stance.SitBar?14:-4),0,0);
                Set(J.Spine,s==Stance.SitBar?9:5,0,0);
                if(s==Stance.SitBar){Set(J.UpperL,-48,18,-6);Set(J.ForeL,-72,0,0);Set(J.UpperR,-44,-16,6);Set(J.ForeR,-80,0,0);}
                else if(s==Stance.SitLow){Set(J.UpperL,-30,24,-6);Set(J.ForeL,-62,0,0);Set(J.UpperR,-28,-24,6);Set(J.ForeR,-60,0,0);}
                else{Set(J.UpperL,-22,10,-4);Set(J.ForeL,-50,0,0);Set(J.UpperR,-20,-10,4);Set(J.ForeR,-52,0,0);}
                break;}
            case Stance.Crouch:
                pelvisY=hip*.4f;pelvisZ=-.12f;
                Set(J.ThighL,-122,-14,-8);Set(J.ThighR,-114,14,8);Set(J.ShinL,150,0,0);Set(J.ShinR,140,0,0);
                Set(J.Spine,36,0,0);Set(J.Head,-26,0,0);
                Set(J.UpperL,-42,30,-6);Set(J.ForeL,-80,0,0);Set(J.UpperR,-38,-30,6);Set(J.ForeR,-84,0,0);
                break;
            case Stance.Lie:
                Set(J.UpperL,0,0,-8);Set(J.UpperR,0,0,8);Set(J.ForeL,-6,0,0);Set(J.ForeR,-30,-40,0);Set(J.ThighL,0,0,-2);Set(J.ThighR,0,0,2);
                freeL=freeR=false;break;
            case Stance.SitUp:
                pelvisY=seat+.085f*rig.s;
                Set(J.ThighL,-88,-3,-2);Set(J.ThighR,-84,3,2);Set(J.ShinL,6,0,0);Set(J.ShinR,14,0,0);
                Set(J.Spine,16,0,0);Set(J.Head,4,0,0);
                Set(J.UpperL,18,0,-14);Set(J.ForeL,-14,0,0);Set(J.UpperR,-46,-30,8);Set(J.ForeR,-70,0,0);
                freeL=false;break;
            case Stance.CrossArms when rig.p.id=="talla":
                // Brace the pilot's hands low against her harness.
                Set(J.Spine,4,0,0);Set(J.Head,-3,0,0);
                Set(J.UpperL,7,47,-19);Set(J.UpperR,1,-42,13);
                Set(J.ForeL,-48,0,4);Set(J.ForeR,-37,0,-6);
                freeL=freeR=false;break;
            case Stance.Lean:case Stance.CrossArms:
                pelvisZ=s==Stance.Lean?.1f:0;Set(J.Spine,s==Stance.Lean?-5:0,0,0);
                Set(J.UpperL,-16,62,-12);Set(J.ForeL,-100,0,0);Set(J.UpperR,-22,-58,10);Set(J.ForeR,-96,0,0);
                if(s==Stance.Lean){Set(J.ThighR,-8,0,6);Set(J.ShinR,8,0,0);}
                freeL=freeR=false;break;
            case Stance.Desk:
                Set(J.Spine,6,0,0);Set(J.UpperL,-30,14,-4);Set(J.ForeL,-58,0,0);Set(J.UpperR,-26,-12,4);Set(J.ForeR,-62,0,0);
                break;
            case Stance.Stall:
                Set(J.Spine,13,0,0);Set(J.Head,-8,0,0);Set(J.UpperL,-34,8,-12);Set(J.ForeL,-34,0,0);Set(J.UpperR,-36,-8,12);Set(J.ForeR,-30,0,0);
                Set(J.ThighL,-3,0,-4);Set(J.ThighR,2,0,4);break;
            case Stance.Holo:
                Set(J.UpperL,-10,58,-8);Set(J.ForeL,-88,0,0);Set(J.UpperR,-21,-36,16);Set(J.ForeR,-87,0,0);Set(J.Head,-3,0,4);
                freeL=false;break;
            case Stance.Comm:
                Set(J.UpperL,-14,50,-6);Set(J.ForeL,-80,0,0);Set(J.UpperR,-16,-36,14);Set(J.ForeR,-83,0,0);Set(J.Head,2,0,-8);
                freeL=freeR=false;break;
            case Stance.HoldBag:
                Set(J.UpperR,0,0,9);Set(J.ForeR,-3,0,0);freeR=false;break;
            case Stance.Pockets:
                Set(J.UpperL,8,10,-9);Set(J.ForeL,-30,0,0);Set(J.UpperR,8,-10,9);Set(J.ForeR,-30,0,0);freeL=freeR=false;break;
            case Stance.Comfort:
                Set(J.UpperL,-30,30,-20);Set(J.ForeL,-40,0,0);freeL=false;break;
            case Stance.Kid:
                Set(J.UpperL,-30,40,-6);Set(J.ForeL,-90,0,0);Set(J.UpperR,-28,-40,6);Set(J.ForeR,-88,0,0);freeL=freeR=false;break;
        }
    }
    static int stamp=-1;
    // dialogue pauses the game with timeScale 0; the cast keeps breathing, so it runs on unscaled time
    void Update(){
        if(stamp!=Time.frameCount){stamp=Time.frameCount;Shader.SetGlobalFloat(CastTime,Time.unscaledTime);}
        Tick(Application.isBatchMode && Time.captureFramerate>0
            ? 1f/Time.captureFramerate : Mathf.Min(Time.unscaledDeltaTime,.1f));
    }
    static readonly int CastTime=Shader.PropertyToID("_CastTime");
    void Tick(float dt){
        if(rig==null||!rig.pelvis)return;
        t+=dt;
        for(int i=0;i<add.Length;i++)add[i]=Vector3.zero;
        bool seated=stance==Stance.Sit||stance==Stance.SitBar||stance==Stance.SitLow||stance==Stance.Crouch||stance==Stance.Lie||stance==Stance.SitUp;
        // breathing (~4 s), slower and deeper when crouched in fear
        float bp=stance==Stance.Crouch?2.6f:4.2f;float br=Mathf.Sin((t+seed)*Mathf.PI*2/bp);
        rig.spine.localScale=new Vector3(1+.005f*br,1+.008f*br,1+.012f*br);
        add[(int)J.UpperL].z-=.8f*br;add[(int)J.UpperR].z+=.8f*br;add[(int)J.Head].x-=.6f*br;
        // weight shift (standing) or a slow sway (seated)
        float w=Mathf.Sin((t+seed*3)*Mathf.PI*2/9.5f)+.35f*Mathf.Sin((t+seed)*Mathf.PI*2/3.7f);
        float px=0;
        if(!seated){px=.018f*w*rig.s;add[(int)J.Pelvis].z-=2.2f*w;add[(int)J.Spine].z+=2.6f*w;add[(int)J.ThighL].z+=2.2f*w;add[(int)J.ThighR].z+=2.2f*w;}
        else{add[(int)J.Spine].z+=1.2f*w;add[(int)J.Spine].x+=.8f*Mathf.Sin(t*.7f+seed);}
        bool speaking=Voice.Speaking && Voice.Actor==rig.p.id;
        if(rig.face!=null || rig.mouth){
            float amount=speaking?Voice.Envelope:0;
            if(rig.mouth)rig.mouth.localScale=new Vector3(1-.15f*amount,1+3.8f*amount,1);
            add[(int)J.Head].x+=amount*(1.7f+1.9f*Mathf.Sin(t*5+seed));
            add[(int)J.Spine].x+=amount*.9f;
        }
        // gestures
        if(gestures&&!speaking&&Time.timeScale>0&&stance!=Stance.Lie&&t>nextGesture&&gestureT<0){gestureT=0;gesture=rnd.Next(5);gestureLen=R(1.6f,2.8f);}
        if(gestureT>=0){
            gestureT+=dt;float f=gestureT/gestureLen;
            float e=Mathf.SmoothStep(0,1,Mathf.Clamp01(f*3.5f))*Mathf.SmoothStep(0,1,Mathf.Clamp01((1-f)*3.5f));
            if(Time.timeScale==0)e*=.18f;
            switch(gesture){
                case 0:if(freeR){add[(int)J.UpperR]+=new Vector3(-22,-6,4)*e;add[(int)J.ForeR]+=new Vector3(-50+8*Mathf.Sin(gestureT*6),0,0)*e;}break; // talking hand
                case 1:if(freeR&&!seated){add[(int)J.UpperR]+=new Vector3(-40,-28,12)*e;add[(int)J.ForeR]+=new Vector3(-118,0,0)*e;add[(int)J.Head]+=new Vector3(6,0,4)*e;}break; // hand to chin
                case 2:add[(int)J.UpperL].z-=7*e;add[(int)J.UpperR].z+=7*e;add[(int)J.Spine].x-=2*e;add[(int)J.Head].z+=6*e;break; // shrug
                case 3:if(freeL){add[(int)J.UpperL]+=new Vector3(-28,40,0)*e;add[(int)J.ForeL]+=new Vector3(-82,0,0)*e;add[(int)J.Head]+=new Vector3(22,10,0)*e;}break; // check wrist
                default:if(!speaking)add[(int)J.Head]+=new Vector3(0,38*Mathf.Sin(f*Mathf.PI*2),0)*e;break; // glance around
            }
            if(f>=1){gestureT=-1;nextGesture=t+R(4,11);}
        }
        // blink
        if(t>blinkAt&&blinkT<0)blinkT=0;
        float blink=0;
        if(blinkT>=0){
            blinkT+=dt;
            // Quick closure, slower opening.
            blink=blinkT<.055f?Mathf.SmoothStep(0,1,blinkT/.055f):Mathf.SmoothStep(1,0,(blinkT-.055f)/.128f);
            if(blinkT>.183f){blinkT=-1;blinkAt=t+R(2.2f,5.5f);blink=0;}
        }
        if(rig.eyes)rig.eyes.localScale=new Vector3(1,1-.9f*blink,1);
        // look at the player
        float tyaw=12*Mathf.Sin(t*.21f+seed)+8*Mathf.Sin(t*.53f+seed*2),tpitch=3*Mathf.Sin(t*.33f+seed);
        if(lookAtPlayer&&Viewer&&stance!=Stance.Lie){
            var to=Viewer.position-rig.anchor.position;
            if(to.sqrMagnitude<lookRange*lookRange){
                var local=rig.spine.parent.InverseTransformDirection(to);
                float y=Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg;
                if(Mathf.Abs(y)<115){
                    tyaw=Mathf.Clamp(y,-75,75);
                    float horiz=new Vector2(local.x,local.z).magnitude;
                    tpitch=Mathf.Clamp(-Mathf.Atan2(local.y,horiz)*Mathf.Rad2Deg-pose[(int)J.Spine].x-pose[(int)J.Head].x,-28,28);
                }
            }
        }
        float k=1-Mathf.Exp(-dt*3.2f);
        yaw=Mathf.Lerp(yaw,tyaw,k);pitch=Mathf.Lerp(pitch,tpitch,k);spineYaw=Mathf.Lerp(spineYaw,tyaw*.28f,k*.6f);
        add[(int)J.Spine].y+=spineYaw;
        rig.pelvis.localPosition=new Vector3(px,pelvisY,pelvisZ+rig.hipOffset);
        if(rig.face!=null){
            rig.face.Animate(dt,t+seed,blink*100,speaking?Voice.Envelope:0,tyaw-yaw,tpitch-pitch);
            add[(int)J.Head]+=rig.face.Tilt;
            add[(int)J.UpperL].z-=5;add[(int)J.UpperR].z+=5;
        }
        for(int i=0;i<joints.Length;i++){
            var e=pose[i]+add[i];
            if(i==(int)J.Head){rig.head.localRotation=Quaternion.Euler(0,yaw-spineYaw,0)*Quaternion.Euler(e.x+pitch,e.y,e.z);continue;}
            joints[i].localRotation=Quaternion.Euler(e);
        }
    }
}
