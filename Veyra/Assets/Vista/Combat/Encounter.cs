using UnityEngine;
using System;
using System.Collections.Generic;

// A fight: a list of spawns (optionally staggered by Spawn.delay) and a cleared callback.
// Alive counts enemies still waiting to spawn plus living ones, so it only reaches 0 when the fight is over.
public sealed class Encounter : MonoBehaviour {
    public static readonly List<Encounter> Active=new List<Encounter>();
    Spawn[] spawns;Action cleared;
    Hostile[] units;bool[] spawned;
    float clock;bool done,contact;
    internal int tokens;int maxTokens=2;
    public string Title{get;private set;}
    public int Total=>spawns==null?0:spawns.Length;
    public int Alive{get{
        if(spawns==null)return 0;
        int n=0;
        for(int i=0;i<spawns.Length;i++)if(!spawned[i]||units[i]&&!units[i].Dead)n++;
        return n;
    }}

    public static Encounter Begin(string name,Spawn[] spawns,Action cleared){
        var g=new GameObject("Encounter "+name);
        var e=g.AddComponent<Encounter>();
        e.Title=name;e.spawns=spawns??new Spawn[0];e.cleared=cleared;
        e.units=new Hostile[e.spawns.Length];e.spawned=new bool[e.spawns.Length];
        int boarders=0;foreach(var s in e.spawns)if(s.foe==Foe.Boarder)boarders++;
        e.maxTokens=boarders>=3?3:2;
        Active.Add(e);
        e.Tick(0);
        return e;
    }
    void OnDestroy(){Active.Remove(this);}
    void Update(){if(!Combat.Suspended)Tick(Time.deltaTime);}
    void Tick(float dt){
        if(done||spawns==null)return;
        clock+=dt;
        for(int i=0;i<spawns.Length;i++)
            if(!spawned[i]&&clock>=spawns[i].delay){spawned[i]=true;units[i]=Hostile.Create(spawns[i],this);}
        if(spawns.Length==0||Alive==0)Finish();
    }
    void Finish(){
        if(done)return;done=true;
        if(spawned!=null)for(int i=0;i<spawned.Length;i++)spawned[i]=true;
        if(cleared!=null)try{cleared();}catch(Exception ex){Debug.LogException(ex);}
    }
    void Clear(){
        for(int i=0;i<units.Length;i++){if(units[i]){units[i].Detach();Destroy(units[i].gameObject);}units[i]=null;spawned[i]=false;}
        for(int i=transform.childCount-1;i>=0;i--)Destroy(transform.GetChild(i).gameObject);
        tokens=0;contact=false;
        if(Fx.Exists)Fx.I.ClearBolts();
    }
    /// Respawn everything from scratch (the story moves the player to a checkpoint first).
    public void Restart(){
        if(!this||spawns==null)return; // already aborted
        Clear();clock=0;done=false;
        if(!Active.Contains(this))Active.Add(this);
        Tick(0);
    }
    /// Remove all enemies silently; the cleared callback is not invoked.
    public void Abort(){
        if(!this||spawns==null)return;
        Clear();done=true;
        for(int i=0;i<spawned.Length;i++)spawned[i]=true; // Alive==0
        Active.Remove(this);
        Destroy(gameObject);
    }
    /// Kill everything (including enemies not yet spawned) and invoke cleared once.
    public void KillAll(){
        if(!this||spawns==null){Finish();return;}
        for(int i=0;i<spawns.Length;i++){
            if(!spawned[i]){spawned[i]=true;continue;}
            if(units[i]&&!units[i].Dead)units[i].Kill();
        }
        if(Fx.Exists)Fx.I.ClearBolts();
        Finish();
    }

    internal bool TakeToken(Hostile h){if(tokens>=maxTokens)return false;tokens++;return true;}
    internal bool Claimed(Vector3 p,Hostile asker){
        for(int i=0;i<units.Length;i++){var u=units[i];if(!u||u==asker||u.Dead)continue;if((u.Claim-p).sqrMagnitude<.64f)return true;}
        return false;
    }
    internal void Contact(Hostile h){
        if(contact)return;
        if(h.Kind==Foe.Merc){contact=true;Combat.Say(UnityEngine.Random.value<.5f?"merc_contact1":"merc_contact2",h.transform.position+Vector3.up*1.6f,1);}
        else if(h.Kind==Foe.Boarder){contact=true;Combat.Say(UnityEngine.Random.value<.5f?"boarder_contact1":"boarder_contact2",h.transform.position+Vector3.up*1.6f,1);}
    }
    internal void Died(Hostile h,bool silent=false){
        if(!silent&&(h.Kind==Foe.Merc||h.Kind==Foe.Boarder)){
            Hostile near=null;float best=1e9f;int mercs=0;
            for(int i=0;i<units.Length;i++){
                var u=units[i];if(!u||u.Dead||u.Kind!=h.Kind)continue;
                mercs++;float d=(u.transform.position-h.transform.position).sqrMagnitude;
                if(d<best){best=d;near=u;}
            }
            bool pending=false;for(int i=0;i<spawns.Length;i++)if(!spawned[i]&&spawns[i].foe==h.Kind)pending=true;
            if(near){
                var at=near.transform.position+Vector3.up*1.6f;
                if(h.Kind==Foe.Merc)Combat.Say(mercs==1&&!pending?"merc_last":"merc_down",at,1.5f);
                else Combat.Say("boarder_down",at,1.5f);
            }
        }
        if(!done&&Alive==0)Finish();
    }
}
