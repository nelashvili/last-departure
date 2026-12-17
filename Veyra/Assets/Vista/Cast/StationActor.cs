using UnityEngine;
using System.Collections.Generic;

// Bind the chapter animation controls to imported skeletons. The original
// rig remains a fallback when opening the environment-only test project.
static class StationActor {
    static readonly Dictionary<string,string> Crowd=new Dictionary<string,string>{
        {"t1","traveler_000"},{"t2","traveler_001"},{"t3","ref1"},{"t4","ref2"},{"t5","ref5"},
        {"t6","ref6"},{"t7","ref3"},{"t8","traveler_002"},{"t9","traveler_003"},
        {"h1","ref6"},{"h2","ref5"},{"h3","ref4"},{"dock","ref3"},{"stranger","ref1"}
    };
    public static Rig Build(Persona p,Transform parent){
        bool extra=Crowd.TryGetValue(p.id,out string asset);
        var prefab=Resources.Load<GameObject>("People/"+(extra?asset:p.id));
        if(!prefab){
            Debug.LogWarning("Missing skinned character "+p.id);
            return CastBody.Build(p,parent,CastKit.Figure);
        }
        var r=new Rig{p=p,s=p.height/1.75f};
        r.root=new GameObject(p.id).transform;
        r.root.SetParent(parent,false);
        r.body=Object.Instantiate(prefab,r.root,false).transform;
        var bones=new Dictionary<string,Transform>();
        foreach(var bone in r.body.GetComponentsInChildren<Transform>())bones[bone.name]=bone;
        var skin=r.body.GetComponent<SkinnedMeshRenderer>();
        r.parts.Add(skin);
        r.scale=p.height/skin.sharedMesh.bounds.max.y;
        r.body.localScale=Vector3.one*r.scale;
        r.pelvis=bones["Hips"];r.spine=bones["Spine"];r.head=bones["Head"];
        r.thighL=bones["LeftUpLeg"];r.thighR=bones["RightUpLeg"];
        r.shinL=bones["LeftLeg"];r.shinR=bones["RightLeg"];
        r.upperL=bones["LeftArm"];r.upperR=bones["RightArm"];
        r.foreL=bones["LeftForeArm"];r.foreR=bones["RightForeArm"];
        r.handL=bones["LeftHand"];r.handR=bones["RightHand"];
        r.hipY=r.pelvis.localPosition.y;
        r.hipOffset=r.pelvis.localPosition.z;
        r.anchor=new GameObject("Eye line").transform;
        r.anchor.SetParent(r.head,false);
        r.anchor.localPosition=(bones["LeftEye"].localPosition+bones["RightEye"].localPosition)*.5f;
        TradeDetails.Fit(r);
        r.face=new Performance(skin,bones,p);
        if(bones.ContainsKey("HairGuide0"))r.root.gameObject.AddComponent<HairMotion>().Bind(bones);
        if(extra){
            var props=new MaterialPropertyBlock();
            props.SetVector("_Variation",new Vector4(.42f+p.top.r*2,.38f+p.top.g*1.7f,.32f+p.top.b*1.5f,1));
            skin.SetPropertyBlock(props);
        }
        return r;
    }
}

sealed class Performance {
    readonly SkinnedMeshRenderer skin;
    readonly Transform left,right;
    readonly MaterialPropertyBlock ocular=new MaterialPropertyBlock();
    static readonly int EyePose=Shader.PropertyToID("_EyePose");
    readonly int blinkL,blinkR,browL,browR,inner,smile,frown;
    readonly float tension,worry,grin;
    readonly int squintL,squintR,raiseL,raiseR,press,wideL,wideR;
    readonly string actor;
    readonly int stretch,sneerL,sneerR;
    static readonly string[] Phones={"PP","FF","TH","DD","kk","CH","SS","nn","RR","aa","E","I","O","U"};
    readonly int[] targets=new int[14];
    readonly float[] weights=new float[14];
    float focusAt,focusX,focusY,targetX,targetY,friction,seal;
    float amount,doubt,relief,alarm,glance,emphasis;
    public Vector3 Tilt {get;private set;}
    public Performance(SkinnedMeshRenderer renderer,Dictionary<string,Transform> bones,Persona p){
        actor=p.id;
        skin=renderer;
        left=bones["LeftEye"];right=bones["RightEye"];
        int Shape(string name)=>skin.sharedMesh.GetBlendShapeIndex(name);
        blinkL=Shape("eyeBlinkLeft");blinkR=Shape("eyeBlinkRight");
        browL=Shape("browDownLeft");browR=Shape("browDownRight");inner=Shape("browInnerUp");
        smile=Shape("mouthSmile");frown=Shape("mouthFrown");
        squintL=Shape("eyeSquintLeft");squintR=Shape("eyeSquintRight");
        wideL=Shape("eyeWideLeft");wideR=Shape("eyeWideRight");
        raiseL=Shape("browOuterUpLeft");raiseR=Shape("browOuterUpRight");
        press=Shape("mouthPress");
        for(int i=0;i<Phones.Length;i++)targets[i]=Shape("viseme_"+Phones[i]);
        stretch=Shape("mouthStretch");
        sneerL=Shape("noseSneerLeft");sneerR=Shape("noseSneerRight");
        tension=p.id=="officer"?22:p.id=="sava"?12:p.id=="talla"?9:3;
        worry=p.id=="courier"?44:p.id=="talla"||p.id=="ryn"?32:p.id=="mira"?20:3;
        grin=p.id=="ivo"?28:p.id=="sava"?13:0;
        foreach(string side in new[]{"Left","Right"}){
            float sign=side=="Left"?1:-1;
            foreach(string finger in new[]{"Index","Middle","Ring","Pinky"})
                for(int i=1;i<=3;i++)
                    if(bones.TryGetValue(side+"Hand"+finger+i,out var digit))
                        digit.localRotation=Quaternion.Euler(0,0,sign*(i==1?11:16));
        }
    }
    void Set(int index,float weight){if(index>=0)skin.SetBlendShapeWeight(index,weight);}
    public void Animate(float dt,float time,float blink,float voice,float yaw,float pitch){
        amount=Mathf.Lerp(amount,voice,1-Mathf.Exp(-dt*27));
        bool speaking=Voice.Speaking && Voice.Actor==actor;
        float follow=1-Mathf.Exp(-dt*49);
        for(int i=0;i<targets.Length;i++){
            float control=speaking?Voice.Viseme(i):0;
            if(speaking && !Voice.Aligned){
                if(i==9)control=amount*42;
                if(i==10)control=amount*Mathf.Max(0,-Voice.Vowel)*23;
                if(i==12)control=amount*Mathf.Max(0,Voice.Vowel)*34;
            }
            weights[i]=Mathf.Lerp(weights[i],control,follow);
            Set(targets[i],weights[i]);
        }
        seal=weights[0]*.01f;
        friction=(weights[1]+weights[5]+weights[6])*.01f;
        Set(stretch,(weights[10]+weights[11])*.19f);
        if(squintL>=0){
            // Asymmetric expressions held across pauses in each recorded line.
            float beat=Voice.LineTime;
            float Cue(float start,float end)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start-.18f,start+.14f,beat))
                *Mathf.SmoothStep(0,1,Mathf.InverseLerp(end+.32f,end,beat));
            float d=0,r=0,a=0,g=0;
            if(speaking){
                switch(Voice.LineId){
                    case "ivo_open":
                        d=.80f*Cue(.2f,2.2f)+Cue(5.1f,6.3f);g=-Cue(2.25f,3.12f);
                        r=.43f*Cue(3,4.5f)+Cue(10.2f,13.3f);break;
                    case "ivo_truth":r=Cue(0,2.1f)+.5f*Cue(4.5f,7.8f);break;
                    case "ivo_tag":case "ivo_strip":d=Cue(.1f,1.8f);g=Cue(2.5f,3.15f);break;
                    case "talla_open":
                        d=.61f*Cue(.1f,2.3f);a=.67f*Cue(2.4f,6.1f)+.46f*Cue(12.4f,16.4f);
                        g=Cue(4.3f,5.45f);break;
                    case "talla_crew":case "talla_helped":case "talla_saved":
                        r=Cue(.1f,2.5f);a=.4f*Cue(.1f,1.25f);break;
                    case "talla_seen":case "talla_stories":case "talla_radio":
                        a=.72f*Cue(.4f,8f);g=-Cue(1.85f,2.65f);break;
                    case "sava_open":
                        d=.94f*Cue(.14f,1.82f);g=-.55f*Cue(1.8f,2.36f);r=.72f*Cue(3.94f,5.8f);break;
                    case "sava_receipt":case "sava_work":
                        d=Cue(.18f,1.7f);r=Cue(1.84f,3.21f);break;
                    case "officer_open":case "officer_no":
                        d=.89f*Cue(.23f,1.71f);g=Cue(1.83f,2.52f);break;
                    case "officer_crew":case "officer_bribe":
                        g=-.8f*Cue(.1f,1.32f);d=Cue(1.53f,4.2f);break;
                    case "ryn_first":
                        a=.82f*Cue(.03f,1.1f);d=.72f*Cue(1.4f,3.46f);g=.75f*Cue(2.1f,2.95f);break;
                    case "ryn_blackout":case "ryn_wave1":case "ryn_hold":
                        a=Cue(.12f,4.6f);g=-Cue(.84f,1.6f);break;
                    case "courier_plea":
                        g=-.74f*Cue(.1f,.77f);a=.87f*Cue(.82f,1.95f)+.68f*Cue(3.5f,5.2f);break;
                    default:d=.48f*Cue(.1f,1.65f);break;
                }
            }
            float fade=1-Mathf.Exp(-dt*9);
            doubt=Mathf.Lerp(doubt,d,fade);relief=Mathf.Lerp(relief,r,fade);
            alarm=Mathf.Lerp(alarm,a,fade);glance=Mathf.Lerp(glance,g,1-Mathf.Exp(-dt*20));
            emphasis=Mathf.Lerp(emphasis,amount,1-Mathf.Exp(-dt*5));
            float eyes=1-blink*.01f;
            float relax=7.5f*(1-Mathf.Clamp01(alarm))+.95f*Mathf.Sin(time*1.63f);
            Set(squintL,(relax+doubt*23+relief*17)*eyes);Set(squintR,(relax+doubt*12+relief*20)*eyes);
            Set(wideL,alarm*17*eyes);Set(wideR,alarm*19*eyes);
            Set(raiseL,alarm*19+doubt*6);Set(raiseR,doubt*47+alarm*12);
            Set(press,(1-amount)*(doubt*23+alarm*9+seal*12));
            Set(sneerL,doubt*9+friction*5);Set(sneerR,doubt*4+friction*6);
            Tilt=new Vector3(2.8f*Mathf.Abs(glance)-alarm*2+emphasis*.8f,glance*4.5f,doubt*3.2f-relief*2);
            yaw+=glance*6.8f+Mathf.Sin(time*1.83f)*.45f;
            pitch+=Mathf.Abs(glance)*3.1f;
        }
        // Hold a fixation between short eye movements. The per-rig time
        // offset keeps groups of passengers from looking around in unison.
        if(time>=focusAt){
            targetX=1.32f*Mathf.Sin(time*11.47f);
            targetY=.79f*Mathf.Cos(time*7.65f);
            focusAt=time+1.14f+.61f*Mathf.Sin(time*4.79f);
        }
        focusX=Mathf.Lerp(focusX,targetX,follow);focusY=Mathf.Lerp(focusY,targetY,follow);
        yaw+=focusX;pitch+=focusY;
        Set(blinkL,blink);Set(blinkR,blink*(.97f+.0003f*blink));
        Set(browL,tension+amount*8+doubt*24);Set(browR,tension*.84f);
        Set(inner,worry+amount*14+alarm*23);Set(smile,(grin+relief*38)*(1-.55f*amount)*(1-seal));Set(frown,worry*(.45f-.35f*relief)+alarm*9);
        var gaze=Quaternion.Euler(Mathf.Clamp(pitch,-10,10),Mathf.Clamp(yaw,-14,14),0);
        // Converge slightly at conversation distance. Pin the contact
        // shadow to the socket instead of rotating it with the eyeball.
        left.localRotation=gaze*Quaternion.Euler(0,1.05f,0);
        right.localRotation=gaze*Quaternion.Euler(0,-1.05f,0);
        var forward=gaze*Vector3.forward;
        skin.GetPropertyBlock(ocular);
        ocular.SetVector(EyePose,new Vector4(forward.x*13.6f,forward.y*13.6f,blink*.01f,0));
        skin.SetPropertyBlock(ocular);
    }
}
