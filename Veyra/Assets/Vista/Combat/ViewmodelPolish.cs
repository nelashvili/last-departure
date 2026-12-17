using UnityEngine;
using UnityEngine.Rendering;

// Animation layer on top of the Arsenal's viewmodel pose (runs after Arsenal.LateUpdate, never changes its state):
// moving parts (sidearm slide, scattergun pump with the support hand), draw/holster swing with a settle,
// idle breathing, per-shot roll, and the global heat value read by the viewmodel shader.
// Every extra rotation fades out while aiming so the ADS sight line stays exact.
[DefaultExecutionOrder(500)]
sealed class ViewmodelPolish : MonoBehaviour {
    static ViewmodelPolish inst;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot(){
        if(inst)return;
        var g=new GameObject("Viewmodel polish"){hideFlags=HideFlags.HideInHierarchy|HideFlags.DontSave};
        DontDestroyOnLoad(g);inst=g.AddComponent<ViewmodelPolish>();
    }

    readonly Transform[] seen=new Transform[2],parts=new Transform[2];
    float lastShotSeen=float.NaN,shotT=9,shotRoll;int shotWeapon=-1,lastShown=-1;
    float drawS=1,drawV;
    static readonly int HeatId=Shader.PropertyToID("_VmHeat"),VentId=Shader.PropertyToID("_VmVent");

    static Transform AddPart(Transform model,int i){
        var g=new GameObject(i==0?"Slide":"Pump");
        g.transform.SetParent(model,false);
        var mesh=Viewmodel.Moving((Weapon)i,out var mats);
        g.AddComponent<MeshFilter>().sharedMesh=mesh;
        var r=g.AddComponent<MeshRenderer>();r.sharedMaterials=mats;
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.BlendProbes;
        var parent=model.GetComponent<MeshRenderer>();if(parent){r.lightProbeUsage=parent.lightProbeUsage;r.reflectionProbeUsage=parent.reflectionProbeUsage;}
        return g.transform;
    }
    static float Ease(float x)=>x*x*(3-2*x);

    void LateUpdate(){
        var a=Combat.Player;
        if(!a||!a.isActiveAndEnabled||!a.Eye)return;
        for(int i=0;i<2;i++){var m=a.ViewModel(i);if(m&&m!=seen[i]){seen[i]=m;parts[i]=AddPart(m,i);}}
        int w=a.ViewShown;var model=seen[w];
        float dt=Time.deltaTime;
        Shader.SetGlobalFloat(HeatId,a.ViewHeat(w));
        Shader.SetGlobalFloat(VentId,a.ViewVenting(w)?1:0);
        if(!model||!model.gameObject.activeSelf||dt<=0)return;
        float ads=a.ViewAds,lower=a.ViewLower,vent=a.ViewVentPose,t=Time.time;
        float hip=1-ads;

        // shots
        float ls=a.ViewLastShot;
        if(float.IsNaN(lastShotSeen))lastShotSeen=ls;
        if(ls!=lastShotSeen){lastShotSeen=ls;shotT=0;shotWeapon=w;shotRoll=Random.Range(.6f,1f)*(Random.value<.5f?-1:1);}else shotT+=dt;
        if(shotWeapon!=w)shotT=9;
        if(w!=lastShown){lastShown=w;drawS=Mathf.Max(drawS,lower);}

        // draw / holster: an under-damped spring chasing the Arsenal's lower value gives a swing-in and a small settle
        float steps=Mathf.Ceil(dt/(1/240f));float h=dt/steps;
        for(int s=0;s<steps;s++){drawV+=(220*(lower-drawS)-2*Mathf.Sqrt(220)*.5f*drawV)*h;drawS+=drawV*h;}
        float over=drawS-lower;
        float swing=Mathf.Sin(Mathf.Clamp01(lower)*Mathf.PI);

        // idle breathing (figure-eight), damped while moving and aiming
        float move=Mathf.Clamp01(a.ViewSpeed/3);
        float idle=hip*(1-.6f*move);
        float bp=Mathf.Sin(t*1.15f)*.45f,by=Mathf.Sin(t*.57f+1.3f)*.35f,br=Mathf.Sin(t*.83f+.4f)*.5f;

        var rot=new Vector3(bp*idle,by*idle,br*idle);
        var pos=new Vector3(0,Mathf.Sin(t*1.15f+.6f)*.0009f*idle,0);
        rot+=new Vector3(over*-40,swing*(w==0?9:6),swing*(w==0?-16:-11));
        pos+=new Vector3(.01f,0,-.02f)*swing;

        float travel=0;
        if(w==0){
            // slide: snaps back 16 mm, returns in ~90 ms; locks back while venting
            float s=shotT<.018f?shotT/.018f:Mathf.Max(0,1-(shotT-.018f)/.075f);
            travel=.0165f*Ease(Mathf.Clamp01(s));
            travel=Mathf.Max(travel,.012f*vent);
            float e=shotT<.03f?shotT/.03f:Mathf.Exp(-(shotT-.03f)*16);
            rot+=new Vector3(-e*1.2f,0,shotRoll*e*2.4f)*(1-.8f*ads);
        }else{
            // pump: rack ~170 ms after the shot, with a cant and lift of the gun while racking; held open while venting
            float u=shotT-.17f;
            float back=u>0&&u<.42f?Ease(Mathf.Clamp01(u/.1f))*(1-Ease(Mathf.Clamp01((u-.16f)/.2f))):0;
            travel=Mathf.Max(.052f*back,.04f*vent);
            rot+=new Vector3(-back*3.5f,back*-3,back*9)*(1-.75f*ads);
            pos+=new Vector3(-.006f,.004f,-.006f)*back*(1-.75f*ads);
            float e=shotT<.035f?shotT/.035f:Mathf.Exp(-(shotT-.035f)*11);
            rot+=new Vector3(-e*2.5f,0,shotRoll*e*3.2f)*(1-.75f*ads);
        }
        if(parts[w])parts[w].localPosition=new Vector3(0,0,-travel);

        model.localRotation*=Quaternion.Euler(rot);
        model.localPosition+=pos;
    }
}
