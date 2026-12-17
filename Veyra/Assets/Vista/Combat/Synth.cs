using UnityEngine;
using System;

// Every combat sound, synthesised once with AudioClip.Create.
static class Synth {
    const int Rate=44100;
    public static AudioClip Zap,Boom,Vent,Hurt,Whizz,EnemyShot,DroneShot,HeavyShot,Whine,Pop,Draw,Tick,Kill,Warn,Step;
    public static AudioClip[] Impacts;
    static System.Random rnd=new System.Random(1234);
    static float N()=>(float)(rnd.NextDouble()*2-1);
    static float[] Buf(float seconds)=>new float[(int)(seconds*Rate)];
    static AudioClip Clip(string name,float[] d,float gain=1){
        float peak=1e-4f;for(int i=0;i<d.Length;i++)peak=Mathf.Max(peak,Mathf.Abs(d[i]));
        float k=gain*.92f/peak;for(int i=0;i<d.Length;i++)d[i]*=k;
        // de-click tail
        int fade=Mathf.Min(d.Length,220);for(int i=0;i<fade;i++)d[d.Length-1-i]*=i/(float)fade;
        var c=AudioClip.Create("Combat "+name,d.Length,1,Rate,false);c.SetData(d,0);return c;
    }
    static void Room(float[] d,float ms,float fb,float mix){
        int delay=(int)(ms*Rate/1000);var tail=new float[d.Length];
        int d2=(int)(delay*1.37f),d3=(int)(delay*1.83f);
        for(int i=0;i<d.Length;i++){
            float s=0;
            if(i>=delay)s+=(d[i-delay]+tail[i-delay])*fb;
            if(i>=d2)s+=d[i-d2]*fb*.6f;
            if(i>=d3)s+=d[i-d3]*fb*.4f;
            tail[i]=s;
        }
        for(int i=0;i<d.Length;i++)d[i]+=tail[i]*mix;
    }
    public static void Make(){
        if(Zap)return;
        float tau=Mathf.PI*2;
        { // player blaster pistol: falling energy chirp with a punchy body
            var d=Buf(.42f);double ph=0,ph2=0;float lp=0;
            for(int i=0;i<d.Length;i++){float t=i/(float)Rate;
                // Blaster "pew": a long falling chirp with a springy metallic ring.
                float f=2400*Mathf.Exp(-t*13)+180+90*Mathf.Sin(tau*31*t)*Mathf.Exp(-t*8);ph+=tau*f/Rate;ph2+=tau*(f*.503f)/Rate;
                float env=Mathf.Min(1,t*1500)*Mathf.Exp(-t*8);
                float tone=(float)(Math.Sin(ph)+.45*Math.Sign(Math.Sin(ph2))*.5);
                lp+=(N()-lp)*.35f;
                float body=Mathf.Sin(tau*(95+60*Mathf.Exp(-t*30))*t)*Mathf.Exp(-t*28);
                d[i]=tone*env*.55f+lp*Mathf.Exp(-t*55)*.8f+body*.9f;}
            Room(d,23,.35f,.5f);Zap=Clip("zap",d);
        }
        { // scatter blaster: heavy thump, crack, falling energy sweep
            var d=Buf(.9f);float lp=0,lp2=0;double ph=0;
            for(int i=0;i<d.Length;i++){float t=i/(float)Rate;
                float n=N();lp+=(n-lp)*Mathf.Lerp(.5f,.03f,Mathf.Clamp01(t*6));lp2+=(lp-lp2)*.2f;
                float thump=Mathf.Sin(tau*(48+90*Mathf.Exp(-t*18))*t)*Mathf.Exp(-t*6);
                float f=1500*Mathf.Exp(-t*8)+120;ph+=tau*f/Rate;
                float sweep=(float)Math.Sin(ph)*Mathf.Exp(-t*7)*.6f;
                float crack=n*Mathf.Exp(-t*90);
                d[i]=thump*1.1f+lp2*Mathf.Exp(-t*5)*2.2f+sweep+crack*.6f;}
            Room(d,31,.4f,.6f);Boom=Clip("boom",d);
        }
        { // vent: clack, pressurised hiss, falling whistle
            var d=Buf(1.3f);float hp=0,prev=0,lp=0;double ph=0;
            for(int i=0;i<d.Length;i++){float t=i/(float)Rate;
                float n=N();hp=.97f*(hp+n-prev);prev=n;lp+=(hp-lp)*.5f;
                float env=Mathf.Clamp01(t*25)*Mathf.Clamp01((1.25f-t)/.6f);
                ph+=tau*(2900-1300*t)/Rate;
                float clack=(t<.03f?N()*Mathf.Exp(-t*200):0)+(t>1.12f&&t<1.16f?N()*Mathf.Exp(-(t-1.12f)*150):0);
                d[i]=lp*env*.55f+(float)Math.Sin(ph)*env*.05f+clack*.9f;}
            Vent=Clip("vent",d,.8f);
        }
        Impacts=new AudioClip[3];
        for(int k=0;k<3;k++){ // impacts: noise burst plus a metallic ping
            var d=Buf(.32f);float lp=0;float ping=1700+k*700;
            for(int i=0;i<d.Length;i++){float t=i/(float)Rate;
                lp+=(N()-lp)*(.25f+.1f*k);
                d[i]=lp*Mathf.Exp(-t*40)*1.4f+Mathf.Sin(tau*ping*t)*Mathf.Exp(-t*26)*.22f+Mathf.Sin(tau*(ping*1.51f)*t)*Mathf.Exp(-t*40)*.12f;}
            Room(d,17,.3f,.4f);Impacts[k]=Clip("impact"+k,d,.8f);
        }
        { // enemy rifle: buzzier, lower pew
            var d=Buf(.42f);double ph=0;float lp=0;
            for(int i=0;i<d.Length;i++){float t=i/(float)Rate;
                float f=950*Mathf.Exp(-t*14)+170;ph+=tau*f/Rate;
                float saw=(float)(2*(ph/tau-Math.Floor(ph/tau+.5)));
                lp+=(saw-lp)*.3f;
                float env=Mathf.Min(1,t*900)*Mathf.Exp(-t*10);
                d[i]=lp*env*.8f+N()*Mathf.Exp(-t*60)*.5f+Mathf.Sin(tau*80*t)*Mathf.Exp(-t*30)*.6f;}
            Room(d,27,.35f,.55f);EnemyShot=Clip("enemy shot",d);
        }
        { // drone: thin chirp
            var d=Buf(.22f);double ph=0;
            for(int i=0;i<d.Length;i++){float t=i/(float)Rate;
                float f=2300*Mathf.Exp(-t*25)+700;ph+=tau*f/Rate;
                d[i]=(float)Math.Sin(ph)*Mathf.Min(1,t*2000)*Mathf.Exp(-t*18)+N()*Mathf.Exp(-t*90)*.3f;}
            DroneShot=Clip("drone shot",d);
        }
        { // heavy cannon: chunky low
            var d=Buf(.5f);double ph=0;float lp=0;
            for(int i=0;i<d.Length;i++){float t=i/(float)Rate;
                float f=520*Mathf.Exp(-t*10)+70;ph+=tau*f/Rate;
                float sq=Math.Sin(ph)>0?1:-1;lp+=(sq-lp)*.12f;
                d[i]=lp*Mathf.Exp(-t*8)+N()*Mathf.Exp(-t*40)*.5f;}
            Room(d,29,.35f,.5f);HeavyShot=Clip("heavy shot",d);
        }
        { // drone whine loop: integer cycles per second so it loops cleanly
            var d=new float[Rate];
            for(int i=0;i<d.Length;i++){float t=i/(float)Rate;
                float am=.75f+.25f*Mathf.Sin(tau*14*t);
                d[i]=(Mathf.Sin(tau*196*t)*.6f+Mathf.Sin(tau*392*t+Mathf.Sin(tau*3*t))*.3f+Mathf.Sin(tau*1177*t)*.06f)*am;}
            Whine=Clip("drone whine",d,.6f);
        }
        { // hurt: low thud with a muffled ring
            var d=Buf(.45f);float lp=0;
            for(int i=0;i<d.Length;i++){float t=i/(float)Rate;
                lp+=(N()-lp)*.05f;
                d[i]=Mathf.Sin(tau*(48+40*Mathf.Exp(-t*20))*t)*Mathf.Exp(-t*9)+lp*Mathf.Exp(-t*14)*3+Mathf.Sin(tau*620*t)*Mathf.Exp(-t*12)*.06f;}
            Hurt=Clip("hurt",d);
        }
        { // near miss: band-passed noise swell with a falling pitch
            var d=Buf(.38f);float a=0,b=0;
            for(int i=0;i<d.Length;i++){float t=i/(float)Rate;
                float fc=Mathf.Lerp(.45f,.08f,t/.38f);
                a+=(N()-a)*fc;b+=(a-b)*fc;
                float env=Mathf.Exp(-Mathf.Pow((t-.11f)/.07f,2));
                d[i]=(a-b)*env*3+Mathf.Sin(tau*(1400-1600*t)*t)*env*.15f;}
            Whizz=Clip("whizz",d,.7f);
        }
        { // drone death pop
            var d=Buf(1.1f);float lp=0;
            for(int i=0;i<d.Length;i++){float t=i/(float)Rate;
                lp+=(N()-lp)*Mathf.Lerp(.6f,.04f,Mathf.Clamp01(t*3));
                d[i]=lp*Mathf.Exp(-t*4)*2+Mathf.Sin(tau*(40+80*Mathf.Exp(-t*15))*t)*Mathf.Exp(-t*5);}
            Room(d,35,.4f,.6f);Pop=Clip("pop",d);
        }
        { // draw / holster: two mechanical clicks
            var d=Buf(.2f);
            for(int i=0;i<d.Length;i++){float t=i/(float)Rate;
                d[i]=N()*(Mathf.Exp(-t*300)+(t>.07f?Mathf.Exp(-(t-.07f)*250)*.7f:0))+Mathf.Sin(tau*2200*t)*Mathf.Exp(-t*60)*.2f;}
            Draw=Clip("draw",d,.6f);
        }
        { var d=Buf(.06f);for(int i=0;i<d.Length;i++){float t=i/(float)Rate;d[i]=Mathf.Sin(tau*2600*t)*Mathf.Exp(-t*90)+N()*Mathf.Exp(-t*400)*.3f;}Tick=Clip("tick",d,.5f);}
        { var d=Buf(.22f);for(int i=0;i<d.Length;i++){float t=i/(float)Rate;d[i]=(Mathf.Sin(tau*1900*t)+Mathf.Sin(tau*2850*t)*.5f)*Mathf.Exp(-t*22);}Kill=Clip("kill",d,.5f);}
        { var d=Buf(.3f);for(int i=0;i<d.Length;i++){float t=i/(float)Rate;float f=t<.12f?1300:980;d[i]=Mathf.Sin(tau*f*t)*(t<.1f||t>.14f?1:0)*Mathf.Exp(-t*6);}Warn=Clip("warn",d,.4f);}
        { var d=Buf(.12f);float lp=0;for(int i=0;i<d.Length;i++){float t=i/(float)Rate;lp+=(N()-lp)*.15f;d[i]=lp*Mathf.Exp(-t*50)+Mathf.Sin(tau*90*t)*Mathf.Exp(-t*60)*.5f;}Step=Clip("step",d,.5f);}
        Foley.Apply();
    }
}
