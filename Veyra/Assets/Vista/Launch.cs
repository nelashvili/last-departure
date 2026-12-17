using UnityEngine;
using System;
using System.Collections;
using V=UnityEngine.Vector3;
public sealed partial class Departure {
    bool flying;
    IEnumerator Launch(Action complete) {
        flying=true;
        walk.enabled=false;
        var hull=Metal("hull",new Color(.095f,.135f,.16f));
        var glass=Metal("glass",new Color(.018f,.042f,.052f));
        var trim=Metal("trim",new Color(.59f,.64f,.62f));
        var blue=Metal("aqua",new Color(.08f,.86f,1),2);
        var amber=Metal("gold",new Color(1,.37f,.045f),3);
        if(hangar){var parked=GameObject.Find("Hangar Three/Morrow");if(parked)parked.SetActive(false);}
        var cockpit=new GameObject("Morrow").transform;
        eye.transform.SetParent(cockpit,false);eye.transform.localPosition=V.zero;eye.transform.localRotation=Quaternion.identity;
        foreach(int sign in new[]{-1,1}){
            var post=Piece(cockpit,new V(sign*.91f,.04f,1.13f),new V(.09f,1.67f,.13f),hull);
            post.transform.localRotation=Quaternion.Euler(0,0,sign*17);
            var stack=Piece(cockpit,new V(sign*.62f,-.52f,1.04f),new V(.72f,.27f,.38f),hull);
            stack.transform.localRotation=Quaternion.Euler(-19,0,sign*5);
            for(int k=0;k<9;k++)Piece(cockpit,new V(sign*(.33f+k*.057f),-.393f+k*.005f,.973f),new V(.04f,.012f,.08f),k%3==0?amber:blue);
        }
        Piece(cockpit,new V(0,-.59f,1.14f),new V(2.6f,.21f,.25f),glass);
        Piece(cockpit,new V(0,.64f,1.14f),new V(2.6f,.2f,.31f),hull);
        Piece(cockpit,new V(0,.534f,1.12f),new V(1.46f,.018f,.02f),trim);
        var duration=audit?1.15f:12f;
        float age=0;
        bool captured=false;
        Chime(65,.43f);
        while(age<duration) {
            float t=age/duration;
            var z=4+154*t*t;
            float drift=Mathf.SmoothStep(0,1,t);
            float roll=PlayerPrefs.GetInt("ui.motion")==1?0:Mathf.Sin(2*Mathf.PI*t)*-6;
            if(hangar){
                // out of Hangar Three: rise off pad one, swing toward the bay mouth (+X) and through the field
                float side=-6.2f*Mathf.Sin(Mathf.PI*t)+5.4f*drift;
                float climb=Mathf.SmoothStep(0,1,Mathf.Clamp01(t*3));
                cockpit.position=new V(z-4,4.4f+2.2f*climb+6*drift,14-side);
                cockpit.rotation=Quaternion.Euler(-2f-5*drift,97-12*drift+83*(1-Mathf.SmoothStep(0,1,Mathf.Clamp01(t*4))),-roll);
            } else {
                cockpit.position=new V(9.4f-6.2f*Mathf.Sin(Mathf.PI*t)+5.4f*drift,2.6f+6*drift,z);
                cockpit.rotation=Quaternion.Euler(-2f-5*drift,-7+12*drift,roll);
            }
            if(audit&&!captured&&t>.45f){captured=true;yield return Shot("Launch");}
            if(!audit&&age>1&&Input.GetKeyDown(KeyCode.Space))break;
            age+=Time.deltaTime;yield return null;
        }
        flying=false;complete();
    }
}
