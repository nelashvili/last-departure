using UnityEngine;
using System;
using System.IO;
using System.Collections;
using V=UnityEngine.Vector3;

public sealed partial class Departure {
    void AssertState(bool ok,string step) {
        if(ok)return;
        Debug.LogError("INTRO FAILED "+step+" phase "+stage+" / "+speaker+" / "+words);
        Application.Quit(1);throw new Exception(step);
    }
    IEnumerator Shot(string name,string reel=null) {
        yield return new WaitForEndOfFrame();
        var previous=RenderTexture.active;
        RenderTexture capture=null;
        if(Application.isBatchMode){
            // There is no system back buffer in a headless standalone player.
            capture=RenderTexture.GetTemporary(1440,810,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default,4);
            var target=eye.targetTexture;
            eye.targetTexture=capture;
            eye.Render();
            eye.targetTexture=target;
            RenderTexture.active=capture;
        }
        var shot=new Texture2D(capture?capture.width:Screen.width,capture?capture.height:Screen.height,TextureFormat.RGB24,false);
        shot.ReadPixels(new Rect(0,0,shot.width,shot.height),0,0);shot.Apply();
        if(capture){RenderTexture.active=previous;RenderTexture.ReleaseTemporary(capture);}
        if(reel==null)File.WriteAllBytes(Path.Combine(Environment.GetEnvironmentVariable("DEPARTURE_CHECK"),name+".png"),shot.EncodeToPNG());
        else File.WriteAllBytes(Path.Combine(reel,name+".jpg"),shot.EncodeToJPG(94));
        Destroy(shot);
    }
    void Steps(params int[] picks) {
        foreach(int i in picks){AssertState(modal&&i<answers.Length,"option "+i);Pick(i);}
    }
    int auditRun;
    IEnumerator AuditFight(Encounter e){
        if(playtest){yield return PlayFight(e);yield break;}
        float t=Time.realtimeSinceStartup;
        while(e&&Time.realtimeSinceStartup-t<(auditRun==0?2.6f:.4f))yield return null;
        if(auditRun==0&&e&&fight==e){
            Hostile best=null;float bd=99;
            foreach(var hst in UnityEngine.Object.FindObjectsByType<Hostile>(FindObjectsSortMode.None)){
                float d=V.Distance(hst.transform.position,eye.transform.position);if(d<bd){bd=d;best=hst;}
            }
            Debug.Log("AUDIT AIM "+e.name+" hostiles="+UnityEngine.Object.FindObjectsByType<Hostile>(FindObjectsSortMode.None).Length+" best="+(best?best.transform.position.ToString():"none")+" suspended="+Combat.Suspended+" ts="+Time.timeScale+" alive="+e.Alive);
            if(best){
                walk.enabled=false;
                var dir=best.transform.position+V.up*1.2f-eye.transform.position;
                walk.transform.rotation=Quaternion.Euler(0,Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg,0);
                eye.transform.localRotation=Quaternion.Euler(-Mathf.Asin(dir.normalized.y)*Mathf.Rad2Deg,0,0);
                yield return null;yield return null;
            }
            yield return Shot("Fight_"+e.name.Replace(" ","_").Replace("'",""));
        }
        if(e&&fight==e)e.KillAll();
    }
    IEnumerator WaitFight(){
        AssertState(fight!=null,"expected a fight");
        while(fight!=null)yield return null;
        float t=Time.realtimeSinceStartup;
        while(!modal&&Time.realtimeSinceStartup-t<5)yield return null;
    }
    IEnumerator WaitModal(){
        float t=Time.realtimeSinceStartup;
        while((inTransit||!modal)&&Time.realtimeSinceStartup-t<8)yield return null;
        AssertState(modal,"expected dialog");
    }
    // Test via the same capsule and target selection as the player. Search for
    // a visible spot in front of each speaker, then walk there in real time.
    IEnumerator Approach(Site site,CharacterController cc){
        var origin=walk.transform.position;
        var anchor=site.person?Cast.Anchor(site.id):null;
        var forward=anchor?anchor.GetComponentInParent<CastLife>().transform.forward:V.zero;
        float height=eye.transform.position.y-origin.y;
        cc.enabled=false;
        const float stride=.26f;
        var prev=new System.Collections.Generic.Dictionary<Vector2Int,Vector2Int>();
        var queue=new System.Collections.Generic.Queue<Vector2Int>();
        var zero=Vector2Int.zero;
        prev[zero]=zero;queue.Enqueue(zero);
        V Point(Vector2Int v)=>origin+new V(v.x*stride,0,v.y*stride);
        var end=zero;float best=float.MaxValue;
        while(queue.Count>0){
            var pos=queue.Dequeue();
            var feet=Point(pos);
            var head=feet+V.up*height;
            var to=site.where-head;
            float dist=to.magnitude;
            if(dist>1.02f && dist<2.52f){
                float cost=Mathf.Abs(dist-1.52f)+1.5f*(1+V.Dot(forward,to.normalized));
                if(cost<best && (!Physics.Raycast(head,to,out var hit,dist)||hit.transform==site.t||(anchor&&anchor.IsChildOf(hit.transform)))){
                    end=pos;best=cost;
                }
            }
            for(int k=0;k<4;k++){
                var n=pos+(k==0?Vector2Int.right:k==1?Vector2Int.up:k==2?Vector2Int.left:Vector2Int.down);
                if(prev.ContainsKey(n))continue;
                var p=Point(n);
                if(Mathf.Abs(p.x)>(hangar?19.5f:15)||Mathf.Abs(p.z)>(hangar?36:14))continue;
                prev[n]=pos;
                if(!Physics.Raycast(p+V.up*.3f,V.down,.6f))continue;
                if(Physics.CheckCapsule(p+V.up*(cc.radius+.08f),p+V.up*(cc.height-cc.radius),cc.radius+.048f))continue;
                queue.Enqueue(n);
            }
        }
        cc.enabled=true;
        AssertState(best<float.MaxValue,"no path to "+site.id+" from "+origin+" to "+site.where);
        var turns=new System.Collections.Generic.Stack<V>();
        var last=zero;
        for(var p=end;p!=zero;p=prev[p]){
            var dir=p-prev[p];
            if(dir!=last)turns.Push(Point(p));
            last=dir;
        }
        foreach(var pt in turns){
            float budget=1+V.Distance(walk.transform.position,pt)/2;
            while(true){
                var dir=pt-walk.transform.position;dir.y=0;
                if(dir.magnitude<.045f)break;
                budget-=Mathf.Min(Time.unscaledDeltaTime,.1f);
                AssertState(budget>0,"blocked approaching "+site.id+" at "+walk.transform.position+" toward "+pt);
                walk.transform.rotation=Quaternion.LookRotation(dir);eye.transform.localRotation=Quaternion.identity;
                cc.Move(V.ClampMagnitude(dir,Time.deltaTime*2.8f)+V.down*Time.deltaTime);
                yield return null;
            }
        }
        for(float time=0;time<.45f;time+=Time.unscaledDeltaTime){
            eye.transform.LookAt(site.t);
            yield return null;
        }
        Debug.Log("WALKED "+site.id+" from "+origin+" to "+walk.transform.position);
    }
    bool continuous=>auditRun==0 && Environment.GetEnvironmentVariable("DEPARTURE_WALK")=="1";
    IEnumerator Hear(string id){
        float t=Time.realtimeSinceStartup;
        float max=0;
        AssertState(hum.isPlaying && hum.clip.name=="LastLight" && link,"chapter score and call cue");
        // Optional continuous frames from the same conversation camera. Each
        // clip ends during the first pause after a complete sentence.
        string reel=Environment.GetEnvironmentVariable("DEPARTURE_REEL");
        int frames=id=="ivo_Leads"?212:id=="talla_Leads"?237:0;
        if(Environment.GetEnvironmentVariable("DEPARTURE_ENSEMBLE")=="1"){
            if(id=="sava_Broker")frames=64;
            if(id=="officer_Gate")frames=65;
            if(id=="ryn_Ryn")frames=125;
            if(id=="Courier")frames=62;
        }
        if(Application.isBatchMode && !string.IsNullOrEmpty(reel) && frames>0){
            Directory.CreateDirectory(reel);
            var rig=Cast.Anchor(portraitId).GetComponentInParent<CastLife>().rig;
            var renderer=rig.body.GetComponent<SkinnedMeshRenderer>();
            int jawShape=renderer.sharedMesh.GetBlendShapeIndex("viseme_aa");
            int lipShape=renderer.sharedMesh.GetBlendShapeIndex("viseme_SS");
            AssertState(jawShape>=0 && lipShape>=0,"mouth controls "+id);
            float jawPeak=0,lipPeak=0;
            for(int i=0;i<frames;i++){
                yield return Shot(id+"_"+i.ToString("D4"),reel);
                max=Mathf.Max(max,Voice.Envelope);
                jawPeak=Mathf.Max(jawPeak,renderer.GetBlendShapeWeight(jawShape));
                lipPeak=Mathf.Max(lipPeak,renderer.GetBlendShapeWeight(lipShape));
            }
            AssertState(Mathf.Abs(Voice.LineTime-frames/30f)<.07f,"speech clock "+id+" at "+Voice.LineTime);
            AssertState(jawPeak>4 && lipPeak>.2f,"facial movement "+id+" "+jawPeak+" "+lipPeak);
            Debug.Log("REEL "+id+" frames "+frames+" speech "+Voice.LineTime+" jaw "+jawPeak+" friction "+lipPeak);
        }
        // Measure rendered animation time. Sleep or a suspended window should
        // never count as frames in the conversation camera blend.
        float animationTime=0;
        do {
            max=Mathf.Max(max,Voice.Envelope);
            yield return null;
            animationTime+=Mathf.Min(Time.unscaledDeltaTime,.05f);
        }while(animationTime<.85f);
        AssertState(portraits && Array.IndexOf(faces,portraitId)>=0 && max>.001f,"voiced portrait "+id+" / "+portraitId+" / "+max);
        var anchor=Cast.Anchor(portraitId);
        AssertState(anchor && anchor.GetComponentInParent<CastLife>().rig.face!=null,"missing actor rig "+id);
        if(anchor){
            var view=eye.WorldToViewportPoint(anchor.position);
            AssertState(view.z>0 && view.y>.55f && view.y<.95f && Mathf.Abs(view.x-.5f)<.13f,"speaker framing "+id+" at "+view);
        }
        yield return Shot(id);
        if(id=="ivo_Leads" && anchor){
            var skin=anchor.GetComponentInParent<CastLife>().rig.body.GetComponent<SkinnedMeshRenderer>();
            AssertState(Array.Exists(skin.sharedMaterials,m=>m.name.EndsWith(" Whiskers")),"missing Ivo beard");
            int jaw=skin.sharedMesh.GetBlendShapeIndex("viseme_aa");
            AssertState(jaw>=0,"missing Ivo speech shape");
            while(skin.GetBlendShapeWeight(jaw)>2 && Time.realtimeSinceStartup-t<4)yield return null;
            yield return Shot("IvoRest");
        }
        if(id=="talla_Leads" && !Application.isBatchMode) {
            var begin=Time.realtimeSinceStartupAsDouble;
            for(int frame=0;frame<45;frame++)yield return null;
            Debug.Log("DIALOGUE FPS "+45/(Time.realtimeSinceStartupAsDouble-begin));
        }
        if(continuous && Environment.GetEnvironmentVariable("DEPARTURE_QUICK")!="1")while(Voice.Speaking && Time.realtimeSinceStartup-t<18)yield return null;
    }
    IEnumerator Go(string id) {
        while(inTransit)yield return null;
        yield return null;
        AssertState(!modal&&sites.ContainsKey(id),"missing "+id);
        var unitBody=walk.GetComponent<CharacterController>();
        walk.enabled=false;
        var site=sites[id];
        if(continuous)yield return Approach(site,unitBody);
        else{
            unitBody.enabled=false;
            for(int j=0;j<12;j++){
                V at=site.where+Quaternion.Euler(0,j*30,0)*V.back*1.72f;at.y=.04f;
                if(!Physics.Raycast(at+V.up*.6f,V.down,1.2f)||Physics.CheckCapsule(at+V.up*.37f,at+V.up*1.5f,.28f))continue;
                walk.transform.position=at;eye.transform.LookAt(site.t);
                Physics.SyncTransforms();yield return null;yield return null;
                if(target==site)break;
            }
        }
        AssertState(target==site,"unreachable "+id);
        unitBody.enabled=true;
        var anchor=Cast.Anchor(id);
        if(anchor && id!="pod")
            AssertState(V.Distance(site.t.position,anchor.position)<.18f,"interaction detached from "+id);
        Use(id);
        if(auditRun==0 && site.person && id!="dock")yield return Hear(portraitId+"_"+stage);
    }
    IEnumerator WalkTrial(bool freight) {
        while(inTransit)yield return null;
        yield return null;
        var cc=walk.GetComponent<CharacterController>();
        walk.enabled=false;
        var spawn=walk.transform.position;
        Vector3 goal=freight?new V(0,.05f,11):new V(-8.3f,.05f,-4.35f);
        for(int i=0;i<240;i++){
            var d=goal-walk.transform.position;d.y=0;
            if(d.magnitude<.12f)break;
            cc.Move(d.normalized*.1f+V.down*.04f);
            if(i%6==0)yield return null;
        }
        Debug.Log("Walk test: "+spawn+" to "+walk.transform.position);
        AssertState(Vector3.Distance(walk.transform.position,goal)<.35f,"walk from spawn");
    }
    IEnumerator Check(){
        Application.runInBackground=true;
        if(playtest)StartCoroutine(PhaseClock());
        if(Application.isBatchMode){
            // No monitor refresh to follow. Advance the controller and camera
            // in fixed increments, including after resuming a sleeping Mac.
            Application.targetFrameRate=-1;
            Time.captureFramerate=30;
        }
        yield return null;
        for(int i=0;i<20;i++)yield return null;
        string studio=Environment.GetEnvironmentVariable("DEPARTURE_PORTRAITS");
        if(Application.isBatchMode && !string.IsNullOrEmpty(studio)){
            yield return Portraits(studio);
            Application.Quit();yield break;
        }
        if(int.TryParse(Environment.GetEnvironmentVariable("DEPARTURE_TOUR"),out var tour)){
            yield return Tour(Environment.GetEnvironmentVariable("DEPARTURE_CHECK"),tour);
            Application.Quit();yield break;
        }
        if(Environment.GetEnvironmentVariable("DEPARTURE_VIEWMODEL")=="1"){
            yield return InspectViewmodel(Environment.GetEnvironmentVariable("DEPARTURE_CHECK"));
            Application.Quit();yield break;
        }
        yield return Shot("Title");
        if(!Application.isBatchMode){
            var start=Time.realtimeSinceStartupAsDouble;
            for(int i=0;i<240;i++)yield return null;
            Debug.Log("VISTA FPS "+(240/(Time.realtimeSinceStartupAsDouble-start)));
        }
        if(!continuous)yield return WalkTrial(false);
        int runs=int.TryParse(Environment.GetEnvironmentVariable("DEPARTURE_RUNS"),out var rr)?rr:4;
        for(int run=0;run<runs;run++){
            auditRun=run;
            yield return Go("broker");if(run==0)yield return Shot("Sava");
            Steps(1,0,0,0);AssertState(debt==2000&&stage==Phase.Leads,"negotiation");
            yield return Go("family");Steps(0,0,0);
            yield return WaitModal();Steps(run%2);yield return WaitModal();Steps(0);
            AssertState(omenHeeded==(run%2==0),"omen");
            yield return Go("vendor");Steps(0,0,0);
            if(run%2==1){
                yield return Go("hawker");Steps(0,0,0);AssertState(shard,"relic");
                yield return Go("refugees");Steps(0,0,0);AssertState(found.Contains("refugees"),"refugee lead");
            }
            AssertState(stage==Phase.Gate,"two leads");
            yield return Go("manifest");Steps(0);
            if(run%2==0){yield return Go("gate");Steps(0,0,0);}
            else {yield return Go("service");Steps(0,0);yield return WaitFight();Steps(0,0);}
            if(run==0&&!continuous)yield return WalkTrial(true);
            yield return Go("med");Steps(0,0,0);
            yield return Go("list");Steps(0,0,0,0,0);
            AssertState(stage==Phase.Ambush,"ambush");yield return WaitFight();Steps(0);
            if(run<2){yield return Go("locker");Steps(0);AssertState(arsenal.Has(Weapon.Scattergun),"scattergun");}
            yield return Go("pod");if(run==0)yield return Shot("Pod");
            Steps(0,0);yield return WaitFight();Steps(0);
            AssertState(stage==Phase.Verdict,"hold");
            yield return Go("pod");Steps(0);if(run==0)yield return Hear("Courier");Steps(0,0);if(run==0)yield return Shot("Decision");
            Steps(run,0);yield return Go("lift");Steps(0);
            yield return WaitModal();Steps(0,0);yield return WaitFight();
            Steps(0,0);AssertState(stage==Phase.Escape,"beacon");
            if(run!=2){
                yield return Go("family");
                if(run==3)Steps(1,0);
                else{Steps(0);yield return WaitFight();Steps(0);}
            }
            yield return null;
            AssertState((Cast.Anchor("family")!=null)==(evacuated==0),"family boarding");
            AssertState((Cast.Anchor("mira")!=null)==(evacuated==0) && (Cast.Anchor("ref1")!=null)==(evacuated<6),"passenger count");
            yield return Go("ship");Steps(0);Steps(0);
            AssertState(stage==Phase.Hangar,"hangar transit");
            yield return WaitModal();Steps(0);yield return WaitFight();
            AssertState(hangarCleared,"hangar fight");
            if(run==0)yield return Shot("Hangar");
            if(run%2==0){yield return Go("dock");Steps(0,0);AssertState(dockFreed,"dockhand");}
            yield return Go("console");Steps(run%2);
            yield return WaitModal();Steps(0);Steps(run);if(run==0){yield return new WaitForSecondsRealtime(.4f);yield return Shot("Stranger");}Steps(0);
            for(float w=0;fight==null&&w<5;w+=Time.unscaledDeltaTime)yield return null;
            yield return WaitFight();Steps(0);
            AssertState(stage==Phase.Ramp&&witness==run,"stranger");
            yield return Go("ramp");Steps(0);while(flying)yield return null;
            Steps(0);if(evacuated==6)Steps(0);
            AssertState(finished&&stage==Phase.End&&debt==(run==2?0:2000)&&evacuated==(run==2?0:run==3?2:6),"outcome");
            AssertState(dockAboard==(run%2==0),"dockhand aboard");
            Debug.Log("INTRO PASS "+run+" "+route+" "+outcome+" trust "+trust+" wins "+wins);
            if(run==0)yield return Shot("Ending");
            if(run!=runs-1)Steps(0);
        }
        Debug.Log("INTRO CHECK COMPLETE");Application.Quit();
    }
}
