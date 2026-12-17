using UnityEngine;
using UnityEngine.Rendering;

// One per scene, created on demand. Pools every transient combat effect:
// tracers, enemy bolts, sparks, flashes, scorch decals, 5 pooled lights (+1 viewmodel fill in Arsenal = 6 max) and 3D one-shot sources.
// All effects are drawn as two dynamic meshes (additive glow, alpha soot): two draw calls total.
[DefaultExecutionOrder(500)]
sealed class Fx : MonoBehaviour {
    static Fx inst;
    public static Fx I{get{if(!inst)Create();return inst;}}
    public static bool Exists=>inst;

    struct SparkP{public Vector3 p,v;public float life,max,w,len;public Color32 c;public bool gravity;}
    struct FlashP{public Vector3 p;public Transform anchor;public float size,life,max,rot;public Color32 c;public bool plate;public Vector3 n;}
    struct TracerP{public Vector3 a,b;public float head,speed,len,w;public Color32 c;}
    struct BoltP{public Vector3 p,d;public float speed,dmg,life,len,w;public Color32 c;public Collider owner;public bool whizzed;}
    struct MarkP{public Vector3 p,n,r;public float size,life;}

    const int MaxSparks=320,MaxFlash=64,MaxTracer=64,MaxBolt=96,MaxMark=48,MaxGlowQuads=900,LightCount=5,Voices=12;
    readonly SparkP[] sparks=new SparkP[MaxSparks];int sparkCount;
    readonly FlashP[] flashes=new FlashP[MaxFlash];int flashCount;
    readonly TracerP[] tracers=new TracerP[MaxTracer];int tracerCount;
    readonly BoltP[] bolts=new BoltP[MaxBolt];int boltCount;
    readonly MarkP[] marks=new MarkP[MaxMark];int markNext;
    readonly Light[] lights=new Light[LightCount];
    readonly float[] lightLife=new float[LightCount],lightMax=new float[LightCount],lightPower=new float[LightCount];
    readonly AudioSource[] voices=new AudioSource[Voices];int voiceNext;

    Mesh glowMesh,sootMesh;
    Vector3[] gv,sv;Color32[] gc,sc;
    int glowUsed,glowPrev,sootPrev;
    Vector3 cam,camUp,camRight;
    public static int LightsActive,BoltsInFlight,TracersInFlight,GlowQuads,Sparks;

    static void Create(){
        var g=new GameObject("Combat FX");inst=g.AddComponent<Fx>();
    }
    void Awake(){
        Synth.Make();
        glowMesh=Quads(MaxGlowQuads,out gv,out gc);
        sootMesh=Quads(MaxMark,out sv,out sc);
        Part("Glow",glowMesh,Kit.Glow);Part("Soot",sootMesh,Kit.Soot);
        for(int i=0;i<LightCount;i++){
            var l=new GameObject("Combat light").AddComponent<Light>();
            l.transform.SetParent(transform,false);l.type=LightType.Point;l.shadows=LightShadows.None;
            l.renderMode=LightRenderMode.ForcePixel;l.enabled=false;lights[i]=l;
        }
        for(int i=0;i<Voices;i++){
            var s=new GameObject("Combat voice").AddComponent<AudioSource>();
            s.transform.SetParent(transform,false);Spatial(s,1.5f,38);voices[i]=s;
        }
    }
    void OnDestroy(){if(inst==this)inst=null;}
    public static void Spatial(AudioSource s,float min,float max){
        s.playOnAwake=false;s.spatialBlend=1;s.rolloffMode=AudioRolloffMode.Linear;s.minDistance=min;s.maxDistance=max;s.dopplerLevel=0;s.spread=40;
    }
    Mesh Quads(int count,out Vector3[] verts,out Color32[] cols){
        var m=new Mesh{name="Combat fx"};m.MarkDynamic();
        verts=new Vector3[count*4];cols=new Color32[count*4];
        var uv=new Vector2[count*4];var tri=new int[count*6];
        for(int i=0;i<count;i++){
            uv[i*4]=new Vector2(0,0);uv[i*4+1]=new Vector2(0,1);uv[i*4+2]=new Vector2(1,1);uv[i*4+3]=new Vector2(1,0);
            tri[i*6]=i*4;tri[i*6+1]=i*4+1;tri[i*6+2]=i*4+2;tri[i*6+3]=i*4;tri[i*6+4]=i*4+2;tri[i*6+5]=i*4+3;
        }
        m.vertices=verts;m.uv=uv;m.colors32=cols;m.triangles=tri;
        m.bounds=new Bounds(Vector3.zero,Vector3.one*4000);
        return m;
    }
    void Part(string name,Mesh m,Material mat){
        var g=new GameObject(name);g.transform.SetParent(transform,false);
        g.AddComponent<MeshFilter>().sharedMesh=m;
        var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=mat;
        r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;
        r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
    }

    // ---------- spawning API ----------
    public void Tracer(Vector3 from,Vector3 to,Color32 c,float width=.045f,float speed=260,float len=4){
        if(tracerCount>=MaxTracer)return;
        tracers[tracerCount++]=new TracerP{a=from,b=to,head=0,speed=speed,len=len,w=width,c=c};
    }
    public void Bolt(Vector3 from,Vector3 dir,float speed,float damage,Color32 c,Collider owner,float width=.075f,float len=1.1f){
        if(boltCount>=MaxBolt)return;
        bolts[boltCount++]=new BoltP{p=from,d=dir.normalized,speed=speed,dmg=damage,life=2.6f,len=len,w=width,c=c,owner=owner};
    }
    public void Spark(Vector3 p,Vector3 v,float life,Color32 c,float w=.018f,float len=.05f,bool gravity=true){
        if(sparkCount>=MaxSparks)return;
        sparks[sparkCount++]=new SparkP{p=p,v=v,life=life,max=life,c=c,w=w,len=len,gravity=gravity};
    }
    public void Flash(Vector3 p,float size,float life,Color32 c,Transform anchor=null){
        if(flashCount>=MaxFlash)return;
        flashes[flashCount++]=new FlashP{p=anchor?anchor.InverseTransformPoint(p):p,anchor=anchor,size=size,life=life,max=life,c=c,rot=Random.value*360};
    }
    public void Plate(Vector3 p,Vector3 n,float size,float life,Color32 c){
        if(flashCount>=MaxFlash)return;
        flashes[flashCount++]=new FlashP{p=p+n*.012f,n=n,plate=true,size=size,life=life,max=life,c=c,rot=Random.value*360};
    }
    public void Scorch(Vector3 p,Vector3 n,float size){
        var r=Vector3.Cross(n,Mathf.Abs(n.y)>.9f?Vector3.right:Vector3.up).normalized;
        r=Quaternion.AngleAxis(Random.value*360,n)*r;
        marks[markNext]=new MarkP{p=p+n*.006f,n=n,r=r,size=size,life=9};
        markNext=(markNext+1)%MaxMark;
    }
    /// Pooled point light. low=true never steals a busy light (enemy muzzles); returns false if none was free.
    public bool Light(Vector3 p,Color c,float intensity,float range,float life,bool low=false){
        int pick=-1;float best=float.MaxValue;
        for(int i=0;i<LightCount;i++){
            if(lightLife[i]<=0){pick=i;break;}
            if(!low&&lightLife[i]<best){best=lightLife[i];pick=i;}
        }
        if(pick<0)return false;
        var l=lights[pick];l.transform.position=p;l.color=c;l.range=range;l.intensity=intensity;l.enabled=true;
        lightLife[pick]=lightMax[pick]=life;lightPower[pick]=intensity;
        return true;
    }
    public void Play(AudioClip clip,Vector3 p,float volume=1,float pitch=1){
        if(!clip)return;
        var s=voices[voiceNext];voiceNext=(voiceNext+1)%Voices;
        s.transform.position=p;s.pitch=pitch;s.clip=clip;s.volume=volume;s.Play();
    }
    internal int BoltsInView(Camera c){
        int n=0;for(int i=0;i<boltCount;i++){var v=c.WorldToViewportPoint(bolts[i].p);if(v.z>1.5f&&v.x>.1f&&v.x<.9f&&v.y>.15f&&v.y<.9f)n++;}return n;
    }
    public void ClearBolts(){boltCount=0;tracerCount=0;}

    // Surface impact: sparks, flash, scorch, short light, sound.
    public void Impact(Vector3 p,Vector3 n,Color32 tint,bool scorch=true,float scale=1,bool light=true,bool sound=true){
        int count=(int)(9*scale);
        for(int i=0;i<count;i++){
            var v=(n+Random.insideUnitSphere*.85f).normalized*Random.Range(1.5f,5.5f)*scale;
            Spark(p+n*.02f,v,Random.Range(.18f,.45f),i%3==0?new Color32(255,236,190,255):tint,.014f,.035f);
        }
        Flash(p+n*.05f,.3f*scale,.07f,tint);
        Plate(p,n,.16f*scale,.6f,tint);
        if(scorch)Scorch(p,n,Random.Range(.13f,.19f)*scale);
        if(light)Light(p+n*.25f,new Color(1,.45f,.15f),2.2f*scale,3.2f,.09f,true);
        if(sound)Play(Synth.Impacts[Random.Range(0,3)],p,.55f,Random.Range(.9f,1.12f));
    }

    // ---------- simulation ----------
    void Update(){
        float dt=Time.deltaTime;
        if(Combat.Suspended){for(int i=0;i<LightCount;i++)if(lightLife[i]>0){lightLife[i]=0;lights[i].enabled=false;}return;}
        if(dt<=0)return;
        for(int i=0;i<LightCount;i++){
            if(lightLife[i]<=0)continue;
            lightLife[i]-=dt;
            if(lightLife[i]<=0){lights[i].enabled=false;continue;}
            float k=lightLife[i]/lightMax[i];lights[i].intensity=lightPower[i]*k*k;
        }
        for(int i=sparkCount-1;i>=0;i--){
            ref var s=ref sparks[i];
            s.life-=dt;if(s.life<=0){sparks[i]=sparks[--sparkCount];continue;}
            if(s.gravity)s.v.y-=9.8f*dt;
            s.v*=1-1.8f*dt;s.p+=s.v*dt;
        }
        for(int i=flashCount-1;i>=0;i--){flashes[i].life-=dt;if(flashes[i].life<=0)flashes[i]=flashes[--flashCount];}
        for(int i=tracerCount-1;i>=0;i--){
            ref var t=ref tracers[i];t.head+=t.speed*dt;
            if(t.head-t.len>(t.b-t.a).magnitude)tracers[i]=tracers[--tracerCount];
        }
        for(int i=0;i<MaxMark;i++)if(marks[i].life>0)marks[i].life-=dt;
        Bolts(dt);
    }
    void Bolts(float dt){
        var player=Combat.Player;
        Transform eye=player&&player.Eye?player.Eye.transform:null;
        for(int i=boltCount-1;i>=0;i--){
            ref var b=ref bolts[i];
            b.life-=dt;
            float step=b.speed*dt;
            bool remove=b.life<=0;
            if(!remove&&Physics.Raycast(b.p,b.d,out var hit,step,~0,Combat.Solid)&&hit.collider!=b.owner){
                remove=true;
                if(player&&hit.collider.gameObject==player.gameObject){
                    if(!Combat.Audit)player.ApplyDamage(b.dmg,b.p-b.d*3);
                    Spark(hit.point,-b.d*2+Random.insideUnitSphere,.15f,b.c);
                }else if(hit.collider.TryGetComponent<Hostile>(out var h)){
                    Impact(hit.point,hit.normal,b.c,false,.5f,false,false);
                }else Impact(hit.point,hit.normal,b.c,true,.8f);
                b.p=hit.point;
            }
            if(!remove&&eye&&!b.whizzed){
                var e=eye.position;var to=e-b.p;float along=Vector3.Dot(to,b.d);
                if(along>0&&along<step+.5f&&(to-b.d*along).sqrMagnitude<1.1f){
                    b.whizzed=true;Play(Synth.Whizz,b.p+b.d*along,.8f,Random.Range(.9f,1.15f));
                }
            }
            if(remove){bolts[i]=bolts[--boltCount];continue;}
            b.p+=b.d*step;
        }
    }

    // ---------- rendering ----------
    void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color32 col){
        if(glowUsed>=MaxGlowQuads)return;
        int k=glowUsed*4;gv[k]=a;gv[k+1]=b;gv[k+2]=c;gv[k+3]=d;
        gc[k]=gc[k+1]=gc[k+2]=gc[k+3]=col;glowUsed++;
    }
    void Streak(Vector3 a,Vector3 b,float w,Color32 col){
        var axis=b-a;float len=axis.magnitude;
        Vector3 dir=len>1e-4f?axis/len:camUp;
        var mid=(a+b)*.5f;
        var side=Vector3.Cross(dir,mid-cam);
        float sl=side.magnitude;side=sl>1e-5f?side*(w*.5f/sl):camRight*w*.5f;
        var ext=dir*(w*.5f);
        var a2=a-ext;var b2=b+ext;
        Quad(a2-side,a2+side,b2+side,b2-side,col);
    }
    void Sprite(Vector3 p,float size,float rot,Color32 col){
        float s=Mathf.Sin(rot*Mathf.Deg2Rad),c=Mathf.Cos(rot*Mathf.Deg2Rad);
        var r=(camRight*c+camUp*s)*size*.5f;var u=(camUp*c-camRight*s)*size*.5f;
        Quad(p-r-u,p-r+u,p+r+u,p+r-u,col);
    }
    static Color32 Fade(Color32 c,float k){c.a=(byte)(Mathf.Clamp01(k)*255);return c;}
    void LateUpdate(){
        var eyeCam=Combat.Player&&Combat.Player.Eye?Combat.Player.Eye:Camera.main;
        if(!eyeCam)return;
        var t=eyeCam.transform;cam=t.position;camUp=t.up;camRight=t.right;
        glowUsed=0;
        for(int i=0;i<tracerCount;i++){
            ref var tr=ref tracers[i];var ab=tr.b-tr.a;float total=ab.magnitude;if(total<1e-3f)continue;var dir=ab/total;
            float h=Mathf.Min(tr.head,total),tail=Mathf.Max(0,tr.head-tr.len);
            if(h<=tail)continue;
            Streak(tr.a+dir*tail,tr.a+dir*h,tr.w,tr.c);
        }
        for(int i=0;i<boltCount;i++){
            ref var b=ref bolts[i];
            Streak(b.p-b.d*b.len,b.p,b.w,b.c);
            Sprite(b.p,b.w*2.6f,0,Fade(b.c,.3f));
        }
        for(int i=0;i<sparkCount;i++){
            ref var s=ref sparks[i];float k=s.life/s.max;
            var tail=s.p-s.v*s.len*.25f;
            Streak(tail,s.p,s.w*(.5f+k*.5f),Fade(s.c,k*1.4f));
        }
        for(int i=0;i<flashCount;i++){
            ref var f=ref flashes[i];float k=f.life/f.max;
            var p=f.anchor?f.anchor.TransformPoint(f.p):f.p;
            if(f.plate){
                var r=Vector3.Cross(f.n,Mathf.Abs(f.n.y)>.9f?Vector3.right:Vector3.up).normalized*f.size*.5f;
                var u=Vector3.Cross(f.n,r);
                Quad(p-r-u,p-r+u,p+r+u,p+r-u,Fade(f.c,k*k*.9f));
            }else Sprite(p,f.size*(.7f+.3f*k),f.rot,Fade(f.c,k));
        }
        if(Combat.Player)Combat.Player.EmitGlow(this);
        Hostile.EmitAll(this);
        for(int i=glowUsed;i<glowPrev;i++){int k=i*4;gv[k]=gv[k+1]=gv[k+2]=gv[k+3]=Vector3.zero;}
        int upto=Mathf.Max(glowUsed,glowPrev);
        if(upto>0){
            glowMesh.SetVertices(gv,0,gv.Length,MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);
            glowMesh.SetColors(gc,0,gc.Length,MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);
        }
        glowPrev=glowUsed;
        int used=0;
        for(int i=0;i<MaxMark;i++){
            ref var m=ref marks[i];int k=i*4;
            if(m.life<=0){if(i<sootPrev){sv[k]=sv[k+1]=sv[k+2]=sv[k+3]=Vector3.zero;}continue;}
            used=i+1;
            var r=m.r*m.size;var u=Vector3.Cross(m.n,m.r)*m.size;
            sv[k]=m.p-r-u;sv[k+1]=m.p-r+u;sv[k+2]=m.p+r+u;sv[k+3]=m.p+r-u;
            var c=new Color32(0,0,0,(byte)(Mathf.Clamp01(m.life/3)*210));
            sc[k]=sc[k+1]=sc[k+2]=sc[k+3]=c;
        }
        int su=Mathf.Max(used,sootPrev);
        if(su>0){
            sootMesh.SetVertices(sv,0,sv.Length,MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);
            sootMesh.SetColors(sc,0,sc.Length,MeshUpdateFlags.DontRecalculateBounds|MeshUpdateFlags.DontValidateIndices);
        }
        sootPrev=used;
        int lit=0;for(int i=0;i<LightCount;i++)if(lightLife[i]>0)lit++;LightsActive=lit;BoltsInFlight=boltCount;TracersInFlight=tracerCount;GlowQuads=glowUsed;Sparks=sparkCount;
    }
    // glow helpers for other systems
    public void GlowSprite(Vector3 p,float size,Color32 c){Sprite(p,size,0,c);}
    public void GlowStreak(Vector3 a,Vector3 b,float w,Color32 c){Streak(a,b,w,c);}
}
