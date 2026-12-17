using System;
using System.Collections.Generic;
using UnityEngine;

// Runtime voice playback for baked dialogue (Assets/Resources/Voice/<id>.wav, made by Editor/VoiceBake.cs).
// Works while Time.timeScale == 0 (dialogs are modal): AudioSources ignore timeScale and all timing here
// uses unscaled / realtime clocks. Missing clips are a silent no-op, so unbaked lines never break the game.
public static class Voice {
    /// Fired with true when a dialogue line starts speaking and false when it ends or is stopped.
    public static Action<bool> OnSpeaking;
    /// Duck the music bus (the "Station drone" hum) while a dialogue line is speaking.
    public static bool DuckMusic = true;
    /// Music volume multiplier while ducked.
    public static float DuckLevel = .45f;
    /// Minimum seconds between two plays of the same bark id.
    public static float BarkCooldown = 4f;
    /// Minimum seconds between any two barks.
    public static float BarkGap = .35f;
    public const int MaxBarks = 3;
    const string Pref = "ui.voice";

    static Host host;
    static AudioSource dialog;
    static readonly AudioSource[] barks = new AudioSource[MaxBarks];
    static readonly float[] barkStarted = new float[MaxBarks];
    static readonly Dictionary<string, float> lastBark = new Dictionary<string, float>();
    static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
    static float lastAnyBark = -99, volume = -1;
    static bool pending, speaking;

    public static float Volume {
        get { if (volume < 0) volume = Mathf.Clamp01(PlayerPrefs.GetFloat(Pref, 1f)); return volume; }
        set {
            volume = Mathf.Clamp01(value); PlayerPrefs.SetFloat(Pref, volume);
            if (dialog) dialog.volume = volume;
            foreach (var b in barks) if (b) b.volume = volume;
        }
    }

    /// True while a dialogue line (Play) is loading or audible. Barks do not count.
    public static bool Speaking => speaking;
    public static string Actor {get;private set;}
    public static float Envelope {get;private set;}
    static readonly Dictionary<string,byte[]> motion=new Dictionary<string,byte[]>();
    static readonly Dictionary<string,byte[]> poses=new Dictionary<string,byte[]>();
    static byte[] curve,pose;
    public static bool Aligned => pose!=null;
    public static float Viseme(int channel){
        // Account for one frame of smoothing and the natural visual lead.
        float frame=(LineTime+.038f)*50;
        int offset=(int)frame*14+channel;
        if(pose==null || offset>=pose.Length)return 0;
        return Mathf.Lerp(pose[offset],offset+14<pose.Length?pose[offset+14]:0,frame-(int)frame)*(100f/255);
    }
    static float captureTime;
    // Offline rendering can take longer than the sound being recorded.
    // Follow presentation frames through the end of the source clip.
    static bool recording;
    static bool Playing => recording ? captureTime<dialog.clip.length : dialog.isPlaying;
    public static string LineId {get;private set;}
    public static float LineTime {get;private set;}
    public static float Vowel {get;private set;}
    public static float Friction {get;private set;}
    public static float Closure {get;private set;}
    static void LoadMotion(string id){
        if(motion.Count==0){
            var tracks=Resources.Load<TextAsset>("Articulation");
            if(tracks)foreach(var line in tracks.text.Split('\n')){
                int split=line.IndexOf(' ');
                if(split>0)poses[line.Substring(0,split)]=Convert.FromBase64String(line.Substring(split+1));
            }
            var data=Resources.Load<TextAsset>("MouthMotion");
            if(data)foreach(var line in data.text.Split('\n')){
                int split=line.IndexOf(' ');
                if(split>0)motion[line.Substring(0,split)]=Convert.FromBase64String(line.Substring(split+1));
            }
        }
        motion.TryGetValue(id,out curve);poses.TryGetValue(id,out pose);
        LineId=id;LineTime=0;captureTime=0;
        Vowel=Friction=Closure=0;
    }
    static readonly float[] samples=new float[256];

    /// 2D dialogue line. Interrupts the previous dialogue line.
    public static void Play(string id) {
        var clip = Load(id);
        if (!Ensure()) return;
        recording=false;dialog.Stop();
        if (clip == null) { pending = false; host.Tick(); return; }
        if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
        LoadMotion(id);Actor=Script.Get(id).actor; Envelope=0;
        dialog.clip = clip; dialog.volume = Volume; dialog.Play();
        recording=Application.isBatchMode && Time.captureFramerate>0 && curve!=null;
        pending = true;
        host.Tick();
    }

    /// 3D bark at a world position. At most MaxBarks at once; rate-limited per id and globally.
    public static void PlayAt(string id, Vector3 p) {
        float now = Time.realtimeSinceStartup;
        if (now - lastAnyBark < BarkGap) return;
        if (lastBark.TryGetValue(id ?? "", out var t) && now - t < BarkCooldown) return;
        var clip = Load(id);
        if (clip == null || !Ensure()) return;
        int slot = -1; float oldest = float.MaxValue;
        for (int i = 0; i < MaxBarks; i++) {
            if (!barks[i].isPlaying) { slot = i; break; }
            if (barkStarted[i] < oldest) { oldest = barkStarted[i]; slot = i; }
        }
        // All busy: only steal a voice that has been talking for a while, otherwise drop this bark.
        if (barks[slot].isPlaying && now - barkStarted[slot] < .8f) return;
        var s = barks[slot];
        s.Stop(); s.transform.position = p; s.clip = clip; s.volume = Volume; s.Play();
        barkStarted[slot] = now; lastBark[id] = now; lastAnyBark = now;
    }

    /// Stops the dialogue line and all barks.
    public static void Stop() {
        if (!host) return;
        recording=false;dialog.Stop(); pending = false;
        foreach (var b in barks) b.Stop();
        host.Tick();
    }

    static AudioClip Load(string id) {
        if (string.IsNullOrEmpty(id)) return null;
        if (cache.TryGetValue(id, out var c) && c) return c;
        c = Resources.Load<AudioClip>("Voice/" + id);
        if (c) cache[id] = c;
        return c;
    }

    static bool Ensure() {
        if (host) return true;
        if (!Application.isPlaying) return false;
        var go = new GameObject("Voice");
        UnityEngine.Object.DontDestroyOnLoad(go);
        host = go.AddComponent<Host>();
        dialog = go.AddComponent<AudioSource>();
        Setup2D(dialog);
        for (int i = 0; i < MaxBarks; i++) {
            var child = new GameObject("Bark " + i); child.transform.SetParent(go.transform, false);
            var s = child.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = 1; s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.minDistance = 2.5f; s.maxDistance = 45; s.dopplerLevel = 0; s.spread = 30; s.priority = 40;
            s.ignoreListenerPause = true; s.volume = Volume;
            barks[i] = s;
        }
        return true;
    }

    static void Setup2D(AudioSource s) {
        s.playOnAwake = false; s.spatialBlend = 0; s.loop = false; s.priority = 0;
        s.ignoreListenerPause = true; s.bypassReverbZones = true; s.volume = Volume;
    }

    // Per-frame state: Speaking edge detection, OnSpeaking, music ducking. Update runs at timeScale 0.
    sealed class Host : MonoBehaviour {
        AudioSource music; float musicBase = -1, duck = 1, nextSearch; bool ducked;

        public void Tick() {
            bool loading = pending && dialog.clip && dialog.clip.loadState == AudioDataLoadState.Loading;
            bool now = Playing || loading;
            if (!now) pending = false;
            if (now == speaking) return;
            speaking = now;
            try { OnSpeaking?.Invoke(now); } catch (Exception e) { Debug.LogException(e); }
        }

        void Update() {
            Tick();
            // Batch captures have a fixed presentation rate even when a
            // particular frame takes longer to render and write to disk.
            float dt = Application.isBatchMode && Time.captureFramerate>0
                ? 1f/Time.captureFramerate : Time.unscaledDeltaTime;
            float energy=0;
            if(dialog.isPlaying){
                dialog.GetOutputData(samples,0);
                foreach(float sample in samples)energy+=sample*sample;
            }
            float level=Mathf.Clamp01(Mathf.Sqrt(energy/samples.Length)*7f);
            if(Playing && curve!=null){
                // Interactive playback stays locked to the actual voice source.
                if(recording)captureTime+=dt;
                float seconds=recording?captureTime:dialog.time;
                LineTime=seconds;
                // Anticipate sound slightly to allow time for the lips to travel.
                int j=Mathf.Clamp((int)((seconds+.044f)*50)*4,0,curve.Length-4);
                level=curve[j]/255f;
                float follow=1-Mathf.Exp(-dt*34);
                Vowel=Mathf.Lerp(Vowel,curve[j+1]/127.5f-1,follow);
                Friction=Mathf.Lerp(Friction,curve[j+2]/255f,follow);
                Closure=Mathf.Lerp(Closure,curve[j+3]/255f,follow);
            }
            Envelope=Mathf.Lerp(Envelope,level,1-Mathf.Exp(-dt*(level>Envelope?43:28)));
            float target = DuckMusic && speaking ? DuckLevel : 1;
            duck = Mathf.MoveTowards(duck, target, dt * (target < duck ? 4f : 1.2f));
            if (!music && Time.realtimeSinceStartup > nextSearch) { FindMusic(); nextSearch = Time.realtimeSinceStartup + 2; }
            if (music) {
                if (duck < 1) { if (musicBase < 0) musicBase = music.volume; music.volume = musicBase * duck; ducked = true; }
                else { if (ducked) { music.volume = musicBase; ducked = false; } musicBase = music.volume; } // follow other code's changes
            }
        }

        void FindMusic() {
            foreach (var s in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (s.clip && (s.clip.name == "LastLight" || s.clip.name == "Station drone")) { music = s; musicBase = s.volume; return; }
        }

        void OnDestroy() { if (music && ducked) music.volume = musicBase; }
    }
}
