using UnityEngine;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using V=UnityEngine.Vector3;

// Chapter 01 mission flow. No logic puzzles: records state their facts, and progress comes from people, choices and fights.
public sealed partial class Departure {
    readonly HashSet<string> found=new HashSet<string>();
    string Goal(){
        switch(stage) {
            case Phase.Broker:return "Meet Sava at the cantina counter";
            case Phase.Leads:return "Find out where the transport went   "+clues+" / 2";
            case Phase.Gate:return fight!=null?"Survive Kell's ambush   "+fight.Alive+" left":"Get down to deck seven: customs or the service lift";
            case Phase.Ryn:return "Answer the medical relay";
            case Phase.Ledger:return "Check the freight ledger";
            case Phase.Ambush:return "Fight off Sava's recovery team   "+(fight!=null?fight.Alive+" left":"");
            case Phase.Pod:return lockerTaken?"Reach pod K-17":"Reach pod K-17   /   optional: bay locker";
            case Phase.Hold:return "Hold the deck while Ryn cuts the seal   "+(fight!=null?fight.Alive+" left":"");
            case Phase.Verdict:return "Open pod K-17";
            case Phase.Return:return "Take the cargo lift back up";
            case Phase.Lockdown:return "Clear the concourse   "+(fight!=null?fight.Alive+" left":"");
            case Phase.Gatehold:return "Hold the lounge while the civilian gate cycles   "+(fight!=null?fight.Alive+" left":"");
            case Phase.Hangar:return fight!=null?"Fight through Hangar Three   "+fight.Alive+" left":dockFreed?"Release the clamps at the dock console":"Release the clamps at the dock console   /   optional: the pinned dockhand";
            case Phase.Stranger:return fight!=null?"Hold until the boarders break   "+fight.Alive+" left":"Hangar Three";
            case Phase.Ramp:return "Board the Morrow";
            default:return evacuated>0||talla==2?"Board the Morrow":"Board the Morrow   /   optional: help Talla's group";
        }
    }
    bool Relevant(string id){
        if(fight!=null)return false;
        switch(stage){
            case Phase.Broker:return id=="broker";
            case Phase.Leads:return (id=="vendor"||id=="family"||id=="manifest"||id=="refugees")&&!found.Contains(id)||(id=="hawker"&&!shard);
            case Phase.Gate:return id=="gate"||id=="service"||(id=="hawker"&&!shard)||(id=="refugees"&&!found.Contains(id));
            case Phase.Ryn:return id=="med";
            case Phase.Ledger:return id=="list";
            case Phase.Pod:return id=="pod"||(!lockerTaken&&id=="locker");
            case Phase.Verdict:return id=="pod";
            case Phase.Return:return id=="lift";
            case Phase.Escape:return id=="ship"||(evacuated==0&&talla==0&&id=="family");
            case Phase.Hangar:return hangarCleared&&(id=="console"||(!dockFreed&&id=="dock"));
            case Phase.Ramp:return id=="ramp";
            default:return false;
        }
    }
    void Pause(){
        paused=true;
        Talk("nar_pause",i=>{
            if(i==1)Journal();
            if(i==2)Say("RESTART","Start from the cantina? This clears the current run.",j=>{if(j==0)Restart();},"Restart chapter","Keep playing");
            if(i==3)Application.Quit();
        },"Resume","Job log","Restart chapter","Quit to desktop");
    }
    void Restart(){
        fight?.Abort();fight=null;
        stage=Phase.Broker;found.Clear();clues=trust=evacuated=talla=wins=0;
        debt=3000;voucher=helped=finished=lockerTaken=false;HangarReset();CantinaReset();route=outcome=record=last="";clock=noticeUntil=0;
        Transit(0);
    }
    void Journal(){
        string note=stage==Phase.Broker?"Sava bought the lien on your ship. She wants to speak in private. Follow the amber marker.":
            stage==Phase.Leads?"Ask the salvage dealer and the stranded pilot, or check the arrivals board. Any two leads will do.":
            stage==Phase.Gate?"Customs will listen to a good reason, or to money. The service lift is quicker, but someone else wants it too.":record;
        Say("JOB LOG    /    "+debt+" CR OUTSTANDING",Goal()+"\n\n"+note+(last!=""?"\n"+last:""),_=>{},"Close");
    }
    void Lead(string id,string fact){
        if(found.Add(id)){clues++;last=fact;if(clues==1&&!omenDone)StartCoroutine(Omen());}
        if(clues>=2&&stage==Phase.Leads){stage=Phase.Gate;Note("Two ways down   /   Customs or the service lift");}
        else Note(fact);
    }
    void Use(string id) {
        if(fight!=null){Note("Not now. Deal with the fight first.");return;}
        if(stage==Phase.Broker&&id!="broker"){Say(sites[id].title,"A private call cuts in before you can speak. Sava is waiting at the counter. You recognise the three-note chime from the day she took your ship.",_=>{},"Disconnect");return;}
        switch(id){
            case "broker":Broker();return;
            case "vendor":case "manifest":Investigate(id);return;
            case "family":if(stage>=Phase.Escape)Evacuate();else Investigate(id);return;
            case "gate":case "service":
                if(stage<Phase.Gate){Info("nar_notyet_gate");return;}
                if(stage>Phase.Gate){Say(sites[id].title,"Locked down. Military seals across every panel.",_=>{},"Step away");return;}
                if(id=="gate")Customs();else Service();return;
            case "ship":if(stage==Phase.Escape)Depart();else Info("nar_ship_locked");return;
            case "dock":case "console":case "ramp":HangarUse(id);return;
            case "hawker":Hawker();return;
            case "refugees":Refugees();return;
            case "beacon":Say(sites[id].title,stage>=Phase.Escape?"The freighter beyond the glass is still hanging in place, engines burning against nothing.":"Emergency traffic only. The last distress call is nineteen years old. You hear three seconds of someone singing before the buffer loops.",_=>{},"Step away");return;
            case "med":if(stage==Phase.Ryn)Medic();else Radio(stage<Phase.Hold?"ryn_k17":"ryn_v0");return;
            case "list":if(stage==Phase.Ledger)Ledger();else Info("nar_ledger");return;
            case "locker":Locker();return;
            case "pod":if(stage==Phase.Pod)PodHold();else if(stage==Phase.Verdict)PodOpen();else Say(sites[id].title,"Empty. Frost is already melting off the inside of the lid.",_=>{},"Step away");return;
            case "lift":
                if(stage!=Phase.Return){Say(sites[id].title,"The cargo lift is locked to the deck until the freight is released.",_=>{},"Step away");return;}
                Next("nar_return",()=>{stage=Phase.Lockdown;Transit(0);},"Ride up to the concourse");return;
        }
    }
    // ---------------- M1 ----------------
    void Broker(){
        if(stage!=Phase.Broker){Info(stage>=Phase.Lockdown?"sava_silent":"sava_later");return;}
        Talk("sava_open",i=>{
            if(i==1)debt=2000;
            Next(i==0?"sava_work":i==1?"sava_receipt":"sava_walk",()=>{
                Talk("sava_job",j=>{
                    Next(j==0?"sava_inside":"sava_deal",()=>{stage=Phase.Leads;Note("Trace the arrival   /   Tab opens your job log");},"Cut the link");
                },"What's inside the pod?","Deal. Release the lien when I deliver.");
            });
        },"I can work it off.","My receipt caps the debt at two thousand.","Keep the ship. I'll walk.");
    }
    // ---------------- M2 ----------------
    void Investigate(string id){
        if(found.Contains(id)){Info(id=="manifest"?"nar_board_again":id=="vendor"?"ivo_again":"talla_again");return;}
        if(id=="vendor"){
            Talk("ivo_open",i=>Next(i==0?"ivo_truth":"ivo_strip",()=>{
                voucher=true;Next("ivo_tag",()=>Lead(id,"Ivo's service tag   /   Opens the service lift"),"Pocket the tag");
            }),"That's a bearing from a coolant pump.","Did you strip the Republic transport?");
        } else if(id=="family"){
            Talk("talla_open",i=>{
                if(i==0){trust++;helped=true;}
                Next(i==0?"talla_crew":"talla_tow",()=>Next("talla_seen",()=>Lead(id,"Witness   /   Tow 19, something alive in the freight")));
            },"I'll put you both on my crew list.","I need the transport's tow number.");
        } else Next("nar_board",()=>Lead("manifest","Arrival 19   /   Deck seven   /   Seal 641"),"Note the seal");
    }
    // ---------------- M3 ----------------
    void Customs(){
        var options=new List<string>();var acts=new List<Action>();
        if(found.Contains("manifest")){options.Add("Medical transfer. Seal 641, arrival 19.");acts.Add(()=>Next("officer_seal",()=>Access("Customs clearance"),"Take the lift"));}
        if(helped){options.Add("Check my crew list. Talla and her daughter are on it.");acts.Add(()=>Next("officer_crew",()=>Access("Crew manifest"),"Take the lift"));}
        options.Add("Five hundred says you saw nothing.   (+500 CR debt)");acts.Add(()=>{debt+=500;Next("officer_bribe",()=>Access("A bribe"),"Take the lift");});
        options.Add("Never mind.");acts.Add(()=>Info("officer_no"));
        Talk("officer_open",i=>acts[i](),options.ToArray());
    }
    void Service(){
        Say("SERVICE LIFT",voucher?"Ivo's tag fits the panel. The lift starts to climb toward you. Then the lights in the lounge dip, and somebody laughs over an open channel.":"The panel has been pried open. Fresh scratches. The lift is already on its way up, and somebody laughs over an open channel.",i=>{
            if(i!=0)return;
            arsenal.Holstered=false;
            Next("kell_ambush",()=>Fight("Kell's crew",new[]{
                S(Foe.Merc,-10.5f,-10.6f,90,0,C(-9.2f,-9.5f,-4.7f,-9.3f,-11.6f,-5.6f)),
                S(Foe.Merc,2.6f,-11.8f,-90,1.2f,C(1.2f,-8.4f,3.4f,-6.2f,-1.6f,-6.8f)),
                S(Foe.Drone,-6.2f,-12.6f,0,3.5f,C(-6f,-10.5f,-2f,-9f)),
            },new V(-3.4f,.05f,-10.2f),()=>{
                arsenal.Holstered=true;
                Next("kell_retreat",()=>Access("Maintenance lift"),"Take the lift");
            }),"Draw your blaster");
        },"Call the lift","Step away");
    }
    void Access(string method){
        route=method;record="Access via "+method+". A medic is tracking the shipment.";
        Next("nar_lift",()=>{stage=Phase.Ryn;Transit(1);},"Descend to cold freight");
    }
    // ---------------- M4 ----------------
    void Medic(){
        Talk("ryn_first",i=>{
            trust+=i==0?1:i==2?-1:0;
            Next(i==0?"ryn_sava":i==1?"ryn_secret":"ryn_contract",()=>Next("ryn_brief",()=>{
                stage=Phase.Ledger;record="Read the cold freight ledger and find the live pod.";
            },"Find the freight ledger"));
        },"Sava hired me to take a container.","Tell me who's inside first.","Move aside. This is my contract.");
    }
    void Ledger(){
        Next("nar_ledger",()=>Next("ryn_k17",()=>{
            Alarm();
            Next("pa_attack",()=>Next("ryn_blackout",()=>Next("kell_deck",()=>{
                arsenal.Holstered=false;stage=Phase.Ambush;Radio("ryn_wave1");
                Fight("Recovery team",new[]{
                    S(Foe.Merc,-.5f,-8.4f,0,0,Rear),
                    S(Foe.Merc,.6f,-8.5f,0,1.6f,Rear),
                    S(Foe.Drone,-3.3f,6.2f,180,3.5f,C(-2.2f,4.5f,-.6f,3.2f,-2.5f,7f)),
                    S(Foe.Merc,0,-8.6f,0,7f,Rear),
                },new V(.9f,.05f,1.2f),()=>{
                    stage=Phase.Pod;record="Reach pod K-17 at the far end. A riot gun waits in the bay locker.";
                    Info("ryn_clear1");
                });
            },"Find cover")));
        },"Tell Ryn: K-17."),"Read the ledger");
    }
    static readonly V[] Rear={new V(-1.45f,0,-6.8f),new V(1.45f,0,-6.8f),new V(-1.45f,0,-3.9f),new V(1.45f,0,-3.9f),new V(-1.45f,0,-.6f),new V(1.45f,0,-.6f)};
    void Locker(){
        if(lockerTaken){Say(sites["locker"].title,"Empty foam cradle. The crooked smile is still there.",_=>{},"Step away");return;}
        Talk("nar_locker",i=>{if(i==0){lockerTaken=true;arsenal.Give(Weapon.Scattergun);Note("Riot scattergun   /   press 2");}},"Take the scattergun","Leave it");
    }
    void PodHold(){
        Next("ryn_pod",()=>Next("kell_wave2",()=>{
            stage=Phase.Hold;arsenal.Holstered=false;
            Fight("Hold K-17",new[]{
                S(Foe.Merc,-.6f,-8.4f,0,0,Mid),
                S(Foe.Merc,.7f,-8.5f,0,2f,Mid),
                S(Foe.Drone,-3.4f,6.4f,180,6f,C(-1.6f,7.6f,.4f,9.6f)),
                S(Foe.Merc,0,-8.6f,0,11f,Mid),
                S(Foe.Merc,-.5f,-8.6f,0,17f,Mid),
                S(Foe.Heavy,.2f,-8.6f,0,22f,Mid),
            },new V(-.2f,.05f,11.2f),()=>{
                Radio("kell_down");
                stage=Phase.Verdict;
                Next("ryn_clear2",()=>Note("Open pod K-17"),"Get to the pod");
            });
            StartCoroutine(HalfWay(fight));
        },"Hold the line"),"I'm here. Start cutting.");
    }
    static readonly V[] Mid={new V(-1.45f,0,-3.9f),new V(1.45f,0,-3.9f),new V(-1.45f,0,-.6f),new V(1.45f,0,-.6f),new V(-1.5f,0,2.2f),new V(1.45f,0,2f),new V(-1.6f,0,5.2f),new V(1.45f,0,8.4f)};
    IEnumerator HalfWay(Encounter e){
        while(e&&fight==e&&e.Total-e.Alive<(e.Total+1)/2)yield return null;
        if(e&&fight==e)Radio("ryn_hold");
    }
    // ---------------- M5 ----------------
    void PodOpen(){
        Next("nar_pod",()=>{Cast.OpenCradle();Talk("courier_plea",i=>Next(i==0?"ryn_both":"ryn_erase",Verdict,"Make the call"),"Can we take both of you?","What if I destroy the archive?");},"Lift the lid");
    }
    void Verdict(){
        Talk("nar_verdict",i=>{
            outcome=new[]{"Courier rescued. Archive in Ryn's custody.","Archive taken. Courier left in medical care.","Courier surrendered. Sava took the archive.","Archive erased. Courier evacuated anonymously."}[i];
            trust+=new[]{2,-1,-3,1}[i];if(i==2)debt=0;
            record=outcome;stage=Phase.Return;arsenal.Holstered=true;
            Next(new[]{"ryn_v0","ryn_v1","sava_v2","ryn_v3"}[i],()=>Note("Return to the cargo lift at the rear of the deck"),"Leave the pod");
        },"Take the courier and protect the archive.","Keep the archive. Leave the courier.","Give both to Sava and clear my debt.","Erase the list and arrange an evacuation.");
    }
    // ---------------- M6 ----------------
    IEnumerator Lockdown(){
        yield return new WaitForSeconds(.8f);
        Next("pa_lockdown",()=>Next("talla_radio",()=>{
            arsenal.Holstered=false;Radio("boarder_lead");
            Fight("Concourse",new[]{
                S(Foe.Boarder,9.2f,-12.6f,-30,0,Customs_),
                S(Foe.Boarder,11.6f,-12.6f,-30,1.4f,Customs_),
                S(Foe.Drone,12.2f,-6.2f,-90,3f,C(9.5f,-4f,6.5f,-5.5f)),
                S(Foe.Boarder,7.2f,-12.7f,-30,6f,Customs_),
                S(Foe.Boarder,12.6f,-3.2f,-90,9f,C(10.8f,-3.6f,8.2f,-2.6f)),
            },new V(0,.05f,-4.4f),()=>{arsenal.Holstered=true;Beacon();});
        },"Draw your blaster"));
    }
    static readonly V[] Customs_={new V(6.6f,0,-8.7f),new V(8.4f,0,-8.7f),new V(10.2f,0,-8.7f),new V(12f,0,-8.7f),new V(4.6f,0,-7.2f),new V(9.2f,0,-6.8f)};
    void Beacon(){
        Next("nar_beacon",()=>Talk("talla_stories",i=>{
            stage=Phase.Escape;record=outcome+" The Morrow has one departure slot.";
            Note(i==0?"Find Talla by the window before boarding":"Board the Morrow at the far right of the window");
        },"Keep your daughter close. I'll come over.","The ring is closing. I have to go."),"Look through the glass");
    }
    void Evacuate(){
        if(evacuated>0){Info("talla_saved");return;}
        if(talla==2){Info("talla_left");return;}
        Talk(helped?"talla_helped":"talla_clear",i=>{
            if(i==0){
                stage=Phase.Gatehold;arsenal.Holstered=false;Radio("talla_hold");
                Fight("Civilian gate",new[]{
                    S(Foe.Boarder,9.4f,-12.6f,-30,0,Customs_),
                    S(Foe.Boarder,11.8f,-12.6f,-30,3f,Customs_),
                    S(Foe.Drone,12.4f,-6f,-90,6f,C(8.5f,-4.2f,6f,-6f)),
                    S(Foe.Boarder,7.4f,-12.7f,-30,10f,Customs_),
                },new V(3.6f,.05f,-3.6f),()=>{
                    evacuated=6;trust++;stage=Phase.Escape;arsenal.Holstered=true;Info("talla_saved");
                });
            } else if(helped){evacuated=2;Info("talla_seats");}
            else {talla=2;Info("talla_left");}
        },"Hold the lounge while the gate cycles.",helped?"Take your two crew seats.":"I can't risk it.");
    }
    void Depart(){
        Talk(evacuated>0?"nar_depart":"nar_depart_alone",i=>{
            if(i!=0)return;
            Next("nar_hangar_go",()=>{stage=Phase.Hangar;Transit(2);},"Take the tunnel to Hangar Three");
        },"Head for the Morrow","Go back");
    }
    void Finish(){
        stage=Phase.End;finished=true;
        string result=outcome+"\n"+debt+" CR owed    /    "+evacuated+" civilians aboard    /    Ryn "+(trust>=1?"trusts you":trust<0?"is wary":"is undecided")+"\nEntry via "+route+".    Fights won: "+wins+"."+(witness>=0?"\nHangar Three: "+Witness[witness]+(dockAboard?" The dockhand came with you.":""):"");
        if(!audit)File.WriteAllText(Path.Combine(Application.persistentDataPath,"last-departure.json"),JsonUtility.ToJson(new Ending{debt=debt,trust=trust,civilians=evacuated,route=route,outcome=outcome},true));
        Say("CHAPTER COMPLETE",result,i=>{if(i==0)Restart();else Application.Quit();},"Play another route","Quit to desktop");
    }
    [Serializable] class Ending {public int debt,trust,civilians;public string route,outcome;}
    // ---------------- fights ----------------
    static Spawn S(Foe foe,float x,float z,float yaw,float delay,V[] cover)=>new Spawn{foe=foe,position=new V(x,foe==Foe.Drone?1.7f:.05f,z),yaw=yaw,delay=delay,cover=cover};
    static V[] C(params float[] xz){var r=new V[xz.Length/2];for(int i=0;i<r.Length;i++)r[i]=new V(xz[2*i],0,xz[2*i+1]);return r;}
    void Fight(string name,Spawn[] spawns,V checkpointAt,Action cleared){
        checkpoint=checkpointAt;
        fight=Encounter.Begin(name,spawns,null);
        var mine=fight;
        StartCoroutine(Watch(mine,cleared));
        if(audit)StartCoroutine(AuditFight(mine));
    }
    IEnumerator Watch(Encounter e,Action cleared){
        // poll instead of relying on a callback, so Restart() can't fire it twice
        while(e&&fight==e&&e.Alive>0)yield return null;
        if(!e||fight!=e)yield break;
        fight=null;wins++;
        yield return new WaitForSeconds(.9f);
        cleared();
    }
    void Downed(){
        if(fight==null){arsenal.Revive();return;}
        Talk("nar_down",_=>{
            var cc=walk.GetComponent<CharacterController>();cc.enabled=false;walk.transform.position=checkpoint;cc.enabled=true;
            arsenal.Revive();fight.Restart();
        },"Get up");
    }
}
