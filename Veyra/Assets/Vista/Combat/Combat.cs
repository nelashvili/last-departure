using UnityEngine;
using System;

public enum Weapon { Sidearm, Scattergun }
public enum Foe { Merc, Drone, Heavy, Boarder }

[Serializable] public struct Spawn {
    public Foe foe; public Vector3 position; public float yaw; public float delay; public Vector3[] cover;
    public Spawn(Foe foe,Vector3 position,float yaw=0,float delay=0,params Vector3[] cover){
        this.foe=foe;this.position=position;this.yaw=yaw;this.delay=delay;this.cover=cover;
    }
}

public static class Combat {
    /// Bark hook: (lineId, worldPosition). Wire to Voice.PlayAt. May be null.
    public static Action<string,Vector3> Bark;
    /// True while dialogs/cutscenes are open: no firing, no weapon switching, enemies and bolts freeze, no HUD.
    public static bool Suspended;
    /// Automated test mode: no input is read, enemy bolts never hurt the player.
    public static bool Audit=!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DEPARTURE_CHECK"));

    internal static Arsenal Player;
    static float nextBark;

    /// Idempotent: adds (or returns) the Arsenal on the player. Call again after each scene load.
    public static Arsenal Arm(GameObject player,Camera eye){
        var a=player.GetComponent<Arsenal>();
        if(!a)a=player.AddComponent<Arsenal>();
        a.Attach(eye);
        HostileBody.Prewarm();
        Player=a;
        return a;
    }

    /// Optional helper: a collidable procedural freight crate that enemies (and the player) can use as cover.
    /// tall=false gives waist-high cover (0.95 m), tall=true a 1.8 m stack.
    public static GameObject Cover(Vector3 position,float yaw,bool tall=false){
        var g=new GameObject(tall?"Cover crate (tall)":"Cover crate");
        g.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
        var mesh=Kit.Crate(tall,out var mats);
        g.AddComponent<MeshFilter>().sharedMesh=mesh;
        g.AddComponent<MeshRenderer>().sharedMaterials=mats;
        var box=g.AddComponent<BoxCollider>();
        box.size=tall?new Vector3(1.2f,1.8f,.9f):new Vector3(1.3f,.95f,.8f);box.center=Vector3.up*box.size.y*.5f;
        return g;
    }

    internal static void Say(string id,Vector3 at,float gap=3.2f){
        if(Bark==null||Time.time<nextBark)return;
        nextBark=Time.time+gap;
        try{Bark(id,at);}catch(Exception e){Debug.LogException(e);}
    }
    internal static bool Live=>Player&&Player.isActiveAndEnabled&&!Player.Down;
    internal const QueryTriggerInteraction Solid=QueryTriggerInteraction.Ignore;
}
