using UnityEngine;

// Layers CC0 recordings (Kenney Sci-Fi Sounds, Resources/Sfx, see KENNEY_LICENSE.txt) under the
// synthesised combat sounds. The synth layer keeps the weapons distinctive; the recordings add body and air.
static class Foley {
    const int Rate=44100;
    static float[] Load(string name){
        var c=Resources.Load<AudioClip>("Sfx/"+name);
        if(!c){Debug.LogWarning("[Foley] missing Sfx/"+name);return null;}
        if(c.loadState!=AudioDataLoadState.Loaded)c.LoadAudioData();
        var raw=new float[c.samples*c.channels];
        if(!c.GetData(raw,0))return null;
        var mono=new float[c.samples];
        for(int i=0;i<c.samples;i++){float s=0;for(int k=0;k<c.channels;k++)s+=raw[i*c.channels+k];mono[i]=s/c.channels;}
        if(c.frequency==Rate)return mono;
        int n=(int)((long)mono.Length*Rate/c.frequency);var r=new float[n];
        for(int i=0;i<n;i++){float x=i*(float)c.frequency/Rate;int a=(int)x;float f=x-a;r[i]=Mathf.Lerp(mono[Mathf.Min(a,mono.Length-1)],mono[Mathf.Min(a+1,mono.Length-1)],f);}
        return r;
    }
    static float Peak(float[] d){float p=1e-4f;foreach(var v in d)p=Mathf.Max(p,Mathf.Abs(v));return p;}
    // synth at weight ws plus recording at weight wr (both peak-normalised), recording optionally pitched
    public static AudioClip Blend(AudioClip synth,string sample,float ws,float wr,float pitch=1){
        if(!synth)return synth;
        var rec=Load(sample);if(rec==null)return synth;
        if(pitch!=1){int n=(int)(rec.Length/pitch);var p=new float[n];for(int i=0;i<n;i++){float x=i*pitch;int a=(int)x;p[i]=a+1<rec.Length?Mathf.Lerp(rec[a],rec[a+1],x-a):0;}rec=p;}
        var s=new float[synth.samples];synth.GetData(s,0);
        float ks=ws/Peak(s),kr=wr/Peak(rec);
        var o=new float[Mathf.Max(s.Length,rec.Length)];
        for(int i=0;i<o.Length;i++)o[i]=(i<s.Length?s[i]*ks:0)+(i<rec.Length?rec[i]*kr:0);
        float k=.92f/Peak(o);for(int i=0;i<o.Length;i++)o[i]*=k;
        int fade=Mathf.Min(o.Length,400);for(int i=0;i<fade;i++)o[o.Length-1-i]*=i/(float)fade;
        var c=AudioClip.Create(synth.name+" +"+sample,o.Length,1,Rate,false);c.SetData(o,0);return c;
    }
    public static void Apply(){
        Synth.Zap=Blend(Synth.Zap,"laserLarge_000",.55f,.8f);
        Synth.EnemyShot=Blend(Synth.EnemyShot,"laserSmall_000",.5f,.8f,.85f);
        Synth.DroneShot=Blend(Synth.DroneShot,"laserRetro_000",.5f,.7f,1.1f);
        Synth.HeavyShot=Blend(Synth.HeavyShot,"laserLarge_003",.5f,.8f,.7f);
        Synth.Boom=Blend(Blend(Synth.Boom,"laserLarge_002",.6f,.6f,.8f),"explosionCrunch_000",.8f,.35f);
        Synth.Vent=Blend(Synth.Vent,"forceField_000",.5f,.7f);
        Synth.Draw=Blend(Synth.Draw,"forceField_001",.6f,.5f,1.3f);
        Synth.Kill=Blend(Synth.Kill,"explosionCrunch_002",.6f,.5f,1.2f);
        if(Synth.Impacts!=null)for(int i=0;i<Synth.Impacts.Length;i++)Synth.Impacts[i]=Blend(Synth.Impacts[i],"impactMetal_00"+(i%5),.45f,.8f);
    }
    public static AudioSource Loop(GameObject host,string sample,float volume,float pitch=1,bool spatial=false){
        var c=Resources.Load<AudioClip>("Sfx/"+sample);if(!c)return null;
        var a=host.AddComponent<AudioSource>();a.clip=c;a.loop=true;a.volume=volume;a.pitch=pitch;a.spatialBlend=spatial?1:0;
        if(spatial){a.rolloffMode=AudioRolloffMode.Linear;a.minDistance=3;a.maxDistance=40;}
        a.Play();return a;
    }
    public static void Once(Vector3 at,string sample,float volume){var c=Resources.Load<AudioClip>("Sfx/"+sample);if(c)AudioSource.PlayClipAtPoint(c,at,volume);}
}
