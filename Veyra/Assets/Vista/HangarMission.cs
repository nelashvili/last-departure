using UnityEngine;
using System;
using System.Collections;
using V=UnityEngine.Vector3;

// Hangar Three: the playable finale (scene build index 2, built by Editor/Hangar.cs).
// Flow: arrive (Phase.Hangar) -> fight through the boarders -> optional dockhand -> dock console
//       -> the stranger stops the shuttle (Phase.Stranger, one choice) -> panic wave -> Phase.Ramp -> launch.
public sealed partial class Departure {
    bool hangarCleared,dockFreed,dockAboard,fieldWindow;
    int witness=-1;
    static readonly string[] Witness={"You watched it, and it never looked at you.","You pulled the dockhand to cover.","You called out, and it turned.","You ran for the ramp."};

    void HangarSetup(){
        Add("dock","Dockhand  /  pinned under a crate",-11.6f,-6.2f,true);
        Add("console","Dock control  /  pad one",-5f,7.9f);
        Add("ramp","Morrow  /  boarding ramp",1.9f,6.6f);
        if(stage==Phase.Hangar&&!hangarCleared)StartCoroutine(HangarArrive());
        // ambience: low engine room tone everywhere, a larger engine hum out at the bay mouth
        Foley.Loop(walk.gameObject,"spaceEngineLow_001",.22f,.8f);
        var bay=new GameObject("Bay hum");bay.transform.position=new V(19.5f,4,5);
        Foley.Loop(bay,"spaceEngineLarge_001",.3f,.7f,true);
    }
    void HangarReset(){hangarCleared=dockFreed=dockAboard=fieldWindow=false;witness=-1;}
    IEnumerator HangarArrive(){
        yield return new WaitForSeconds(.6f);
        Next("pa_hangar",()=>{
            Radio("ryn_hangar");arsenal.Holstered=false;
            Fight("Hangar",new[]{
                S(Foe.Boarder,-2f,-3f,180,0,HangarCover_),
                S(Foe.Boarder,6f,-5f,190,.8f,HangarCover_),
                S(Foe.Boarder,-12f,-4f,160,2.2f,HangarCover_),
                S(Foe.Drone,0f,-9f,180,5f,C(-2f,-12f,3f,-16f,0f,-20f)),
                S(Foe.Boarder,12f,1f,200,8f,HangarCover_),
                S(Foe.Boarder,-6f,5f,180,11f,HangarCover_),
                S(Foe.Drone,9f,-10f,200,14f,C(7f,-14f,10f,-18f,4f,-20f)),
                S(Foe.Boarder,2f,6f,180,17f,HangarCover_),
            },new V(0,.05f,-26f),()=>{
                hangarCleared=true;arsenal.Holstered=true;Radio("ryn_clamps");
                Note("Release the clamps at the dock console, left of the ramp");
            });
        },"Draw your blaster");
    }
    static readonly V[] HangarCover_={new V(-4.5f,0,-6.2f),new V(4.5f,0,-8.6f),new V(-13f,0,-6.6f),new V(14f,0,-5.6f),new V(-6f,0,-17.4f),new V(10f,0,-13.2f),new V(-3f,0,5.6f),new V(6f,0,5.8f)};
    static readonly V[] PanicCover_={new V(-13f,0,-13.6f),new V(4.5f,0,-15.6f),new V(14f,0,-12.6f),new V(-4.5f,0,-11.8f),new V(-9.5f,0,-12.4f)};

    void HangarUse(string id){
        switch(id){
            case "dock":
                if(dockFreed){Info("dock_later");return;}
                if(!hangarCleared){Note("Not with blaster bolts in the air.");return;}
                Talk("dock_help",i=>{
                    if(i!=0){Note("The dockhand watches you go");return;}
                    dockFreed=true;trust++;Cast.FreeDockhand();Info("dock_thanks");
                },"Lift the crate off his leg.","Not now.");
                return;
            case "console":
                if(stage!=Phase.Hangar){Say(sites[id].title,"Clamps released. Pad one clear. The shuttle channel is silent.",_=>{},"Step away");return;}
                if(!hangarCleared){Note("Clear the hangar first");return;}
                Talk("nar_console",i=>{
                    fieldWindow=i==1;
                    StartCoroutine(StrangerScene());
                },"Release the Morrow's clamps.","Release the clamps, then open a field window for the shuttle.");
                return;
            case "ramp":
                if(stage!=Phase.Ramp){Say(sites[id].title,"The ramp is down, but the Morrow is still clamped to the deck.",_=>{},"Step away");return;}
                Next("nar_ramp",DepartHangar,"Climb the ramp");
                return;
        }
    }

    // The set piece. The shuttle lifts, freezes, a dark figure appears on the catwalk holding a line of red light.
    IEnumerator StrangerScene(){
        stage=Phase.Stranger;
        var shuttle=GameObject.Find("Civilian shuttle");
        var start=shuttle?shuttle.transform.position:V.zero;
        var startRot=shuttle?shuttle.transform.rotation:Quaternion.identity;
        Chime(52,.5f);
        var thrust=shuttle?Foley.Loop(shuttle,"thrusterFire_000",.55f,.9f,true):null;
        StartCoroutine(Turn(new V(8,5.5f,-4),audit?.1f:1.4f));
        float t=0,lift=audit?.4f:3.2f;
        while(t<lift){
            t+=Time.deltaTime;float k=Mathf.Clamp01(t/lift);
            if(shuttle){
                shuttle.transform.position=start+V.up*(5.2f*Mathf.SmoothStep(0,1,k))+new V(Mathf.Sin(t*9)*.05f,Mathf.Sin(t*13)*.04f,0);
                shuttle.transform.rotation=startRot*Quaternion.Euler(Mathf.Sin(t*5)*2.5f*k,0,Mathf.Sin(t*7)*3*k);
            }
            yield return null;
        }
        if(shuttle)shuttle.transform.rotation=startRot*Quaternion.Euler(1.8f,0,-2.4f);
        Cast.ShowStranger(true);
        var blade=RedLine();
        StartCoroutine(Flicker(1.4f));
        bool done=false;
        if(shard)Note("In your pocket, the hawker's glass shard is warm");
        Next("nar_lift",()=>{
            StartCoroutine(Turn(new V(-18.1f,7.1f,2.6f),audit?.05f:1.1f,30));
            var options=new System.Collections.Generic.List<string>{"Stay still and watch."};
            options.Add(dockFreed?"Get the dockhand to cover.":"Get behind the dock console.");
            options.Add("Call out to the figure.");options.Add("Run for the ramp.");
            Talk("nar_stranger",i=>{
                witness=i;if(i==2)trust--;
                Next(i==0?"nar_stranger_still":i==1&&dockFreed?"nar_stranger_help":i==1?"nar_stranger_still":i==2?"nar_stranger_call":"nar_stranger_run",()=>done=true,"Continue");
            },options.ToArray());
        },"Look up");
        while(!done)yield return null;
        // set the shuttle down and take the figure away
        if(witness==2)StartCoroutine(Flicker(.8f));
        t=0;var hover=shuttle?shuttle.transform.position:V.zero;
        while(t<(audit?.2f:2f)){
            t+=Time.deltaTime;float k=Mathf.SmoothStep(0,1,t/(audit?.2f:2f));
            if(shuttle){shuttle.transform.position=V.Lerp(hover,start,k);shuttle.transform.rotation=Quaternion.Slerp(shuttle.transform.rotation,startRot,k);}
            yield return null;
        }
        if(thrust)Destroy(thrust);
        if(blade)Destroy(blade);
        eye.fieldOfView=57;
        Cast.ShowStranger(false);
        record=outcome+" "+Witness[witness];
        // the boarders that are left panic and come back through the tunnel
        Radio("boarder_panic");arsenal.Holstered=false;
        Fight("Panic",new[]{
            S(Foe.Boarder,-13f,-16f,10,0,PanicCover_),
            S(Foe.Boarder,5f,-18f,0,1f,PanicCover_),
            S(Foe.Boarder,13f,-15f,-10,2.5f,PanicCover_),
            S(Foe.Drone,0f,-20f,0,4f,C(-4f,-12f,2f,-10f)),
            S(Foe.Boarder,-3f,-22f,0,6f,PanicCover_),
        },new V(-3f,.05f,7f),()=>{
            stage=Phase.Ramp;arsenal.Holstered=true;
            if(dockFreed){dockAboard=true;Cast.BoardDockhand();}
            Next("ryn_ramp",()=>{Note("Board the Morrow");if(dockAboard)Radio("dock_board");},"Continue");
        });
    }
    GameObject RedLine(){
        var hand=Cast.StrangerHand;
        var at=hand?hand.position:new V(-17.8f,7f,2.8f);
        var root=new GameObject("Red line");root.transform.position=at;
        root.transform.rotation=Quaternion.LookRotation(new V(.6f,-.55f,-.3f).normalized);
        var core=Piece(root.transform,new V(0,0,.48f),new V(.018f,.018f,.95f),Metal("redline",new Color(1,.03f,.02f),9));
        Piece(root.transform,new V(0,0,.48f),new V(.04f,.04f,.97f),Metal("redglow",new Color(1,.1f,.06f),2.5f)).GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        core.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        Piece(root.transform,new V(0,0,-.08f),new V(.035f,.035f,.2f),Metal("hull",new Color(.095f,.135f,.16f)));
        var l=new GameObject("Red light").AddComponent<Light>();l.transform.SetParent(root.transform,false);l.transform.localPosition=new V(0,0,.5f);
        l.type=LightType.Point;l.color=new Color(1,.12f,.08f);l.intensity=9;l.range=7;
        StartCoroutine(Hum(l));
        return root;
    }
    IEnumerator Hum(Light l){while(l){l.intensity=5.5f+Mathf.PerlinNoise(Time.unscaledTime*9,0)*1.6f;yield return null;}}
    IEnumerator Flicker(float seconds){
        float t=0;
        while(t<seconds){
            for(int i=0;i<lights.Count;i++)if(lights[i])lights[i].intensity=powers[i]*(UnityEngine.Random.value<.35f?.08f:1);
            t+=.06f;yield return new WaitForSecondsRealtime(.06f);
        }
        for(int i=0;i<lights.Count;i++)if(lights[i])lights[i].intensity=powers[i];
    }
    // Guided look for set pieces; runs on unscaled time so it also works under a dialogue pause.
    IEnumerator Turn(V point,float seconds,float fov=0){
        bool was=walk.enabled;walk.enabled=false;float fromFov=eye.fieldOfView;
        var fromYaw=walk.transform.rotation;var fromPitch=eye.transform.localRotation;
        var d=point-eye.transform.position;
        var toYaw=Quaternion.Euler(0,Mathf.Atan2(d.x,d.z)*Mathf.Rad2Deg,0);
        var toPitch=Quaternion.Euler(-Mathf.Asin(d.normalized.y)*Mathf.Rad2Deg,0,0);
        for(float t=0;t<seconds;t+=Time.unscaledDeltaTime){
            float k=Mathf.SmoothStep(0,1,t/seconds);
            walk.transform.rotation=Quaternion.Slerp(fromYaw,toYaw,k);eye.transform.localRotation=Quaternion.Slerp(fromPitch,toPitch,k);
            if(fov>0)eye.fieldOfView=Mathf.Lerp(fromFov,fov,k);
            yield return null;
        }
        walk.transform.rotation=toYaw;eye.transform.localRotation=toPitch;if(fov>0)eye.fieldOfView=fov;
        if(was&&!modal)walk.enabled=true;
    }
    void DepartHangar(){
        StartCoroutine(Launch(()=>Next(trust>=1?"ryn_end":"nar_end_alone",()=>{
            if(evacuated==6)Next("talla_end",Finish,"End chapter");else Finish();
        },"Continue")));
    }
}
