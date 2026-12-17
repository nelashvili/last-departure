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
    IEnumerator Shot(string name) {
        yield return new WaitForEndOfFrame();
        var shot=new Texture2D(Screen.width,Screen.height,TextureFormat.RGB24,false);
        shot.ReadPixels(new Rect(0,0,shot.width,shot.height),0,0);shot.Apply();
        File.WriteAllBytes(Path.Combine(Environment.GetEnvironmentVariable("DEPARTURE_CHECK"),name+".png"),shot.EncodeToPNG());
        Destroy(shot);
    }
    void Steps(params int[] picks) {
        foreach(int i in picks){AssertState(modal&&i<answers.Length,"option "+i);Pick(i);}
    }
    int auditRun;
    IEnumerator AuditFight(Encounter e){
        float t=Time.realtimeSinceStartup;
        while(e&&Time.realtimeSinceStartup-t<(auditRun==0?2.6f:.4f))yield return null;
        if(auditRun==0&&e&&fight==e)yield return Shot("Fight_"+e.name.Replace(" ","_").Replace("'",""));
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
    IEnumerator Go(string id) {
        while(inTransit)yield return null;
        yield return null;
        AssertState(!modal&&sites.ContainsKey(id),"missing "+id);
        var unitBody=walk.GetComponent<CharacterController>();
        walk.enabled=false;unitBody.enabled=false;
        var site=sites[id];
        for(int j=0;j<12;j++){
            V at=site.where+Quaternion.Euler(0,j*30,0)*V.back*1.72f;at.y=.04f;
            if(!Physics.Raycast(at+V.up*.6f,V.down,1.2f)||Physics.CheckCapsule(at+V.up*.37f,at+V.up*1.5f,.28f))continue;
            walk.transform.position=at;eye.transform.LookAt(site.t);
            Physics.SyncTransforms();yield return null;yield return null;
            if(target==site)break;
        }
        AssertState(target==site,"unreachable "+id);
        unitBody.enabled=true;
        Use(id);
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
        yield return null;
        for(int i=0;i<20;i++)yield return null;
        yield return Shot("Title");
        var start=Time.realtimeSinceStartupAsDouble;
        for(int i=0;i<240;i++)yield return null;
        Debug.Log("VISTA FPS "+(240/(Time.realtimeSinceStartupAsDouble-start)));
        yield return WalkTrial(false);
        for(int run=0;run<4;run++){
            auditRun=run;
            yield return Go("broker");if(run==0)yield return Shot("Sava");
            Steps(1,0,0,0);AssertState(debt==2000&&stage==Phase.Leads,"negotiation");
            yield return Go("family");Steps(0,0,0);
            yield return Go("vendor");Steps(0,0,0);
            AssertState(stage==Phase.Gate,"two leads");
            yield return Go("manifest");Steps(0);
            if(run%2==0){yield return Go("gate");Steps(0,0,0);}
            else {yield return Go("service");Steps(0,0);yield return WaitFight();Steps(0,0);}
            if(run==0)yield return WalkTrial(true);
            yield return Go("med");Steps(0,0,0);
            yield return Go("list");Steps(0,0,0,0,0);
            AssertState(stage==Phase.Ambush,"ambush");yield return WaitFight();Steps(0);
            if(run<2){yield return Go("locker");Steps(0);AssertState(arsenal.Has(Weapon.Scattergun),"scattergun");}
            yield return Go("pod");if(run==0)yield return Shot("Pod");
            Steps(0,0);yield return WaitFight();Steps(0);
            AssertState(stage==Phase.Verdict,"hold");
            yield return Go("pod");Steps(0,0,0);if(run==0)yield return Shot("Decision");
            Steps(run,0);yield return Go("lift");Steps(0);
            yield return WaitModal();Steps(0,0);yield return WaitFight();
            Steps(0,0);AssertState(stage==Phase.Escape,"beacon");
            if(run!=2){yield return Go("family");Steps(0);yield return WaitFight();Steps(0);}
            yield return Go("ship");Steps(0);while(flying)yield return null;
            Steps(0);if(evacuated==6)Steps(0);
            AssertState(finished&&stage==Phase.End&&debt==(run==2?0:2000)&&evacuated==(run==2?0:6),"outcome");
            Debug.Log("INTRO PASS "+run+" "+route+" "+outcome+" trust "+trust+" wins "+wins);
            if(run==0)yield return Shot("Ending");
            if(run!=3)Steps(0);
        }
        Debug.Log("INTRO CHECK COMPLETE");Application.Quit();
    }
}
