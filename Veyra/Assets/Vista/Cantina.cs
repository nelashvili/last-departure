using UnityEngine;
using System;
using System.Collections;
using V=UnityEngine.Vector3;

// Optional cantina beats (STORY.md, minutes 2-5): a relic hawker selling fake Jedi relics,
// refugees from the war (an alternative lead), and one small moment of intuition that is easily luck.
public sealed partial class Departure {
    bool shard,omenDone,omenHeeded;

    void CantinaSetup(){
        Add("hawker","Oddments  /  relic hawker",-12.2f,-4.3f,true);
        Add("refugees","Refugees from Tessaly Reach",2.65f,-1.4f,true);
        RelicStall();
    }
    void CantinaReset(){shard=omenDone=omenHeeded=false;}
    void RelicStall(){
        if(stage>=Phase.Lockdown)return;
        var stall=new GameObject("Relic stall").transform;stall.position=new V(-12.15f,0,-3.45f);stall.rotation=Quaternion.Euler(0,-12,0);
        var wood=Metal("crate",new Color(.24f,.17f,.11f));var cloth=Metal("cloth",new Color(.28f,.05f,.06f));
        Piece(stall,new V(0,.38f,0),new V(.9f,.76f,.55f),wood);
        Piece(stall,new V(0,.775f,0),new V(.96f,.02f,.6f),cloth);
        var colours=new[]{new Color(.25f,.55f,1f),new Color(1f,.12f,.08f),new Color(.4f,1f,.45f),new Color(.9f,.8f,.5f)};
        for(int i=0;i<4;i++){
            var g=Piece(stall,new V(-.33f+i*.22f,.83f,.06f*(i%2)),new V(.035f,.09f,.035f),Metal("relic"+i,colours[i],2.2f));
            g.transform.localRotation=Quaternion.Euler(0,i*37,8);
        }
        Piece(stall,new V(.25f,.81f,-.15f),new V(.05f,.05f,.2f),Metal("trim",new Color(.59f,.64f,.62f)));
        var l=new GameObject("Relic glow").AddComponent<Light>();l.transform.SetParent(stall,false);l.transform.localPosition=new V(0,1.05f,0);
        l.type=LightType.Point;l.color=new Color(.6f,.7f,1f);l.intensity=.8f;l.range=1.6f;
    }
    void Hawker(){
        if(shard){Info("hawker_after");return;}
        Talk("hawker_open",i=>{
            if(i==0)Talk("hawker_real",j=>{
                if(j==0){shard=true;Info("hawker_sold");}else Info("hawker_bye");
            },"Buy the blue shard.","Walk away.");
            else if(i==1){shard=true;Info("hawker_fake");}
            else Info("hawker_bye");
        },"How do you know they're real?","Those are glass, and you know it.","Not today.");
    }
    void Refugees(){
        if(found.Contains("refugees")){Info("refugee_later");return;}
        Talk("refugee_open",i=>{
            if(i==0)Next("refugee_war",()=>Next("elder_story",()=>Lead("refugees","Refugees saw the K-17 transport dock dark, its beacon off"),"Continue"),"Continue");
            else {trust++;Next("refugee_help",()=>Lead("refugees","Refugees saw the K-17 transport dock dark, its beacon off"),"Continue");}
        },"Who did this to you?","What do you need?");
    }
    // A prickle at the back of the neck after the first lead. Either way it reads as luck.
    IEnumerator Omen(){
        omenDone=true;
        while(modal||inTransit)yield return null;
        yield return new WaitForSeconds(.8f);
        while(modal)yield return null;
        Talk("nar_omen",i=>{omenHeeded=i==0;StartCoroutine(OmenDrop(omenHeeded));},"Step back.","Keep walking.");
    }
    IEnumerator OmenDrop(bool heeded){
        var fwd=walk.transform.forward;fwd.y=0;fwd.Normalize();
        var land=walk.transform.position+fwd*(heeded?.9f:.25f);land.y=0;
        var crate=Piece(null,land+V.up*5.5f,new V(.55f,.4f,.55f),Metal("crate",new Color(.24f,.17f,.11f)));
        crate.name="Fallen cargo";
        float t=0,fall=.62f;
        while(t<fall){t+=Time.deltaTime;float k=t/fall;crate.transform.position=land+V.up*(.2f+5.3f*(1-k*k));crate.transform.rotation=Quaternion.Euler(k*40,k*25,k*18);yield return null;}
        crate.transform.position=land+V.up*.2f;crate.transform.rotation=Quaternion.Euler(0,25,6);
        audioUI.pitch=.55f;audioUI.PlayOneShot(Synth.Boom,.8f);
        if(!heeded&&!audit)arsenal.ApplyDamage(22,land+V.up*3);
        yield return new WaitForSeconds(.4f);
        Info(heeded?"nar_omen_back":"nar_omen_hit");
    }
}
