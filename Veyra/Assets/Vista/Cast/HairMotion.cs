using UnityEngine;
using System.Collections.Generic;

// Skinned hair motion for short cuts and articulated lengths.
// Simulate after the dialogue pose, including while the world clock is paused.
[DefaultExecutionOrder(80)]
public sealed class HairMotion : MonoBehaviour {
    // Long cuts use independent world-space particles along each lock.
    // Rotations are derived from fixed-length links so a turn can't stretch it.
    sealed class Chain {
        const int N=5;
        readonly Transform head,chest;
        readonly Vector3 eyeRest;
        readonly Transform[] joint=new Transform[N];
        readonly Vector3[] rest=new Vector3[N+1], point=new Vector3[N+1], speed=new Vector3[N+1];
        readonly bool bob,braid;
        readonly int region;
        readonly float scale;
        Vector3 last;
        Quaternion rotation;
        public bool ready;
        public Chain(Dictionary<string,Transform> bones,int c,bool shortBob){
            bob=shortBob;region=c;
            head=bones["Head"];
            scale=head.lossyScale.x;
            chest=bones["Spine2"];
            eyeRest=chest.InverseTransformPoint((bones["LeftEye"].position+bones["RightEye"].position)*.5f);
            braid=bones.ContainsKey("BraidEnd");
            for(int j=0;j<=N;j++){
                var bone=bones[braid && j==N?"BraidEnd":c==0 && j==0?"HairGuide0":"Length_"+c+"_"+j];
                rest[j]=bone.localPosition*scale;
                if(j<N)joint[j]=bone;
            }
        }
        public void Advance(float dt,HairMotion motion){
            Vector3 next=head.position;
            Quaternion pose=head.rotation;
            if(!ready || dt>.12f || (last-next).sqrMagnitude>.16f || Quaternion.Angle(pose,rotation)>65){
                for(int j=0;j<=N;j++){
                    point[j]=next+pose*rest[j];speed[j]=Vector3.zero;
                    if(j<N)joint[j].SetPositionAndRotation(point[j],pose);
                }
                last=next;rotation=pose;ready=true;
                return;
            }
            int steps=Mathf.CeilToInt(dt*120);
            var eye=chest.TransformPoint(eyeRest);
            var torso=chest.rotation;
            float h=dt/steps;
            for(int k=1;k<=steps;k++){
                float f=k/(float)steps;
                var centre=Vector3.Lerp(last,next,f);
                var q=Quaternion.Slerp(rotation,pose,f);
                point[0]=centre+q*rest[0];
                Quaternion bend=Quaternion.identity;
                for(int j=1;j<=N;j++){
                    float u=(j-1)*.25f;
                    Vector3 axis=q*(rest[j]-rest[j-1]);
                    float span=axis.magnitude;
                    // Retain a fraction of the preceding bend, then relax
                    // towards the sculpted curve. The ends follow more slowly.
                    Vector3 preferred=Vector3.Lerp(axis,bend*axis,braid?.38f:.22f);
                    float w=bob?43-15*u+region*.9f:braid?41-13*u:38-16*u;
                    var goal=point[j-1]+preferred;
                    Vector3 accel=(goal-point[j])*(w*w)+Vector3.down*(bob?2.2f:4.6f);
                    var v=(speed[j]+h*accel)/(1+h*w*1.19f);
                    Vector3 delta=point[j]+h*v-point[j-1];
                    var local=Quaternion.Inverse(q)*(point[j-1]+delta-centre);
                    if(bob && (region==0 || region==4)){
                        // The cheek is wider than the jaw beneath it.
                        float side=region==0?-1:1;
                        float radius=Mathf.Lerp(.061f,.029f,u)*scale;
                        local.x=side*Mathf.Max(radius,local.x*side);
                    }else if(!bob){
                        // Keep the falling lengths clear of the nape.
                        local.z=Mathf.Min(local.z,rest[j].z+(.011f+.028f*u)*scale);
                    }
                    delta=centre+q*local-point[j-1];
                    if(!bob){
                        // Rounded jacket back in upper-spine space. Its side
                        // profile follows the stand collar down to the yoke.
                        Vector3 p=Quaternion.Inverse(torso)*(point[j-1]+delta-eye)/scale;
                        float depth=.165f+.046f*Mathf.SmoothStep(0,1,(-p.y-.093f)/.123f);
                        float side=Mathf.Abs(p.x);
                        float edge=.059f+.115f*Mathf.SmoothStep(0,1,(-p.y-.114f)/.062f);
                        float contact=Mathf.SmoothStep(0,1,(-p.y-.060f)/.044f)*
                            Mathf.SmoothStep(0,1,(edge+.04f-side)/.045f);
                        float back=-depth-(braid?.027f:.019f)+.027f*Mathf.Pow(Mathf.Min(1,side/edge),2);
                        p.z=Mathf.Lerp(p.z,Mathf.Min(p.z,back),contact);
                        delta=eye+torso*(p*scale)-point[j-1];
                    }
                    float limit=bob?.11f+.26f*u:braid?.17f+.23f*u:.16f+.34f*u;
                    var dir=Vector3.RotateTowards(axis/span,delta.normalized,limit,0);
                    var result=point[j-1]+dir*span;
                    speed[j]=Vector3.ClampMagnitude((result-point[j])/h,3);
                    point[j]=result;
                    bend=Quaternion.FromToRotation(axis,dir);
                    if(k==steps){
                        joint[j-1].SetPositionAndRotation(point[j-1],bend*q);
                        motion.Swing=Mathf.Max(motion.Swing,Quaternion.Angle(Quaternion.identity,bend));
                    }
                }
            }
            float offset=Vector3.Distance(point[N],next+pose*rest[N])*1000;
            motion.TipOffset=Mathf.Max(motion.TipOffset,offset);
            motion.PeakOffset=Mathf.Max(motion.PeakOffset,offset);
            rotation=pose;last=next;
        }
    }
    Chain[] chains;
    public float TipOffset {get;private set;}
    public float PeakOffset {get;private set;}
    sealed class Guide {
        public Transform joint;
        public Vector3 previous,position,velocity;
        public bool ready;
    }
    readonly Guide[] guides={new Guide(),new Guide(),new Guide()};
    public float PeakSwing { get; private set; }
    public float Swing { get; private set; }
    public void Bind(Dictionary<string,Transform> bones){
        if(bones.ContainsKey("Length_0_1")){
            bool bob=bones.ContainsKey("Length_1_0");
            chains=new Chain[bob?5:1];
            for(int c=0;c<chains.Length;c++)chains[c]=new Chain(bones,c,bob);
            return;
        }
        for(int i=0;i<3;i++)guides[i].joint=bones["HairGuide"+i];
    }
    void OnDisable(){
        if(chains!=null)foreach(var c in chains)c.ready=false;
        foreach(var g in guides)g.ready=false;
    }
    void LateUpdate(){
        float dt=Application.isBatchMode && Time.captureFramerate>0 ?
            1f/Time.captureFramerate : Time.unscaledDeltaTime;
        if(dt<=0)return;
        Swing=0;
        if(chains!=null){
            TipOffset=0;
            foreach(var c in chains)c.Advance(dt,this);
            PeakSwing=Mathf.Max(PeakSwing,Swing);
            return;
        }
        for(int index=0;index<guides.Length;index++){
            var g=guides[index];
            if(!g.joint)continue;
            var frame=g.joint.parent;
            var origin=g.joint.position;
            bool back=index==2;
            Vector3 arm=frame.TransformVector(back?new Vector3(0,-.208f,-.062f):
                new Vector3(index==0?-.014f:.014f,-.172f,.038f));
            float span=arm.magnitude;
            Vector3 rest=origin+arm;
            // Seated and standing transitions can teleport a character.
            if(!g.ready || dt>.12f || (rest-g.previous).sqrMagnitude>.16f){
                g.previous=g.position=rest;g.velocity=Vector3.zero;
                g.joint.localRotation=Quaternion.identity;g.ready=true;continue;
            }
            int steps=Mathf.CeilToInt(dt*120);
            float h=dt/steps,frequency=back?14:17+index*1.7f;
            for(int i=1;i<=steps;i++){
                var target=Vector3.Lerp(g.previous,rest,i/(float)steps);
                // Semi-implicit integration with gravity and an inextensible tip.
                var pivot=target-arm;
                var accel=(target-g.position)*(frequency*frequency)-g.velocity*(1.09f*frequency);
                accel+=Vector3.down*2.95f;
                g.velocity+=accel*h;
                var direction=(g.position+g.velocity*h-pivot).normalized;
                var local=frame.InverseTransformDirection(direction);
                if(!back){
                    // Keep the front guides outside the cheek and jaw.
                    local.x=index==0?Mathf.Min(local.x,-.026f):Mathf.Max(local.x,.026f);
                    local.z=Mathf.Max(.113f,local.z);
                }else local.z=Mathf.Min(local.z,-.155f);
                direction=Vector3.RotateTowards(arm.normalized,frame.TransformDirection(local.normalized),back?.31f:.206f,0);
                g.position=pivot+direction*span;
                g.velocity=Vector3.ProjectOnPlane(g.velocity,direction);
            }
            g.previous=rest;
            var swing=Quaternion.FromToRotation(arm,g.position-origin);
            g.joint.rotation=swing*frame.rotation;
            Swing=Mathf.Max(Swing,Quaternion.Angle(Quaternion.identity,swing));
        }
        PeakSwing=Mathf.Max(PeakSwing,Swing);
    }
}
