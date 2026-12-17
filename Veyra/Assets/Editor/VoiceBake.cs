// VoiceBake: renders every voiced line in Script.All to Assets/Resources/Voice/<id>.wav
// using the macOS `say` command (offline system voices) plus a C# DSP chain per actor.
//
//   Unity (batchmode):  Unity -batchmode -projectPath <proj> -executeMethod VoiceBake.Run -quit
//   Unity (menu):       Tools > Voice > Bake Voices
//   Standalone CLI:     Art/Audio/bake_voices.sh (compiles this file with -define:VOICEBAKE_CLI)
//
// Incremental: a line is skipped when sha1(spoken text + actor settings + DSP version) matches
// the manifest (_manifest.json next to the clips). Clips whose id is no longer voiced are deleted.
// The cast, DSP and level targets are documented in Art/Audio/VOICE_CAST.md.
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
#endif
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Random = System.Random;

public static class VoiceBake {
    // Bump when the DSP chain changes in a way that should re-render every clip.
    public const int DspVersion = 7;
    public const int SampleRate = 24000;
    public const float TargetLufs = -16f;   // integrated, K-weighted, gated (BS.1770-style)
    public const float PeakCeiling = -1.5f; // dBFS, sample peak after the limiter
    public const string OutDir = "Assets/Resources/Voice";
    public const string ManifestName = "_manifest.json";

    public enum Fx { Private, Comm, Dry, Helmet, PA }

    public sealed class Actor {
        public string Voice;            // `say -v` name
        public string[] Alts;           // optional alternates, picked per line (crowd variety)
        public int Wpm = 160;           // final speaking rate (words per minute), reached by calibration + time-stretch
        public int SayRate = 160;       // rate passed to `say -r` (lower = more natural slow speech from the synth itself)
        public float Pitch = 1f;        // resample factor (formants move too): <1 lower/older, >1 higher
        public float RateJitter = .03f; // per-line deterministic rate variation
        public string Prefix = "";      // embedded `say` commands, e.g. [[pmod 20]] (ignored by neural voices)
        public Fx Fx = Fx.Comm;
        public float Hp = 120, Lp = 7000; public int Order = 2; // band limits, 2 = 12 dB/oct, 4 = 24 dB/oct
        public float PeakHz = 2500, PeakDb = 0, PeakQ = 1;
        public float LowShelfDb = 0, HighShelfDb = 0;          // at 220 Hz and 4.5 kHz
        public float Drive = 0;         // 0..1 tanh saturation
        public float CompDb = -20, CompRatio = 3;               // threshold relative to peak-normalised speech
        public float Hoarse = 0;        // envelope-following breath noise
        public float Tremolo = 0;       // amplitude/pitch wobble depth (fear)
        public float CombMs = 0, CombFb = 0;                    // helmet / mask box resonance
        public float NoiseDb = -99;     // radio hiss relative to speech RMS
        public float Crackle = 0;       // crackles per second
        public bool Squelch = false;    // key-up / key-down bursts
        public float RoomMix = .06f, RoomT60 = .35f, PreDelayMs = 8;
        public string Note = "";

        public string Signature() {
            var c = CultureInfo.InvariantCulture;
            return string.Join("|", new[] {
                Voice, Alts == null ? "" : string.Join(",", Alts), Wpm.ToString(c), SayRate.ToString(c), Pitch.ToString("R", c), RateJitter.ToString("R", c), Prefix,
                Fx.ToString(), Hp.ToString("R", c), Lp.ToString("R", c), Order.ToString(c), PeakHz.ToString("R", c), PeakDb.ToString("R", c), PeakQ.ToString("R", c),
                LowShelfDb.ToString("R", c), HighShelfDb.ToString("R", c), Drive.ToString("R", c), CompDb.ToString("R", c), CompRatio.ToString("R", c),
                Hoarse.ToString("R", c), Tremolo.ToString("R", c), CombMs.ToString("R", c), CombFb.ToString("R", c), NoiseDb.ToString("R", c), Crackle.ToString("R", c),
                Squelch ? "1" : "0", RoomMix.ToString("R", c), RoomT60.ToString("R", c), PreDelayMs.ToString("R", c) });
        }
    }

    // ------------------------------------------------------------------ the cast
    // Wpm is the final speaking rate. SayRate is what `say -r` gets; the bake calibrates each voice
    // and time-stretches the remainder. Pitch < 1 lowers pitch and formants (older / bigger).
    public static readonly Dictionary<string, Actor> Cast = new Dictionary<string, Actor> {
        // Smooth, older, controlling broker on a private, clean, wide channel. Lowered Irish voice, unhurried, dark.
        ["sava"] = new Actor { Voice = "kokoro:21", Wpm = 158, SayRate = 175, Pitch = 0.98f, Fx = Fx.Private,
            Hp = 120, Lp = 6200, PeakHz = 2600, PeakDb = .5f, LowShelfDb = 3.5f, HighShelfDb = -3, Drive = .04f,
            CompDb = -18, CompRatio = 3, NoiseDb = -54, Crackle = .05f, Squelch = true, RoomMix = .05f, RoomT60 = .3f,
            Note = "smooth, older, controlling broker; private encrypted channel" },
        // Jovial, rough salvage dealer. Lowered British voice, gritty saturation, chesty low end, quick.
        ["ivo"] = new Actor { Voice = "kokoro:26", Wpm = 195, SayRate = 175, Pitch = 1f, Fx = Fx.Comm,
            Hp = 200, Lp = 4300, PeakHz = 1300, PeakDb = 2, LowShelfDb = 3, Drive = .35f, Hoarse = .08f,
            CompDb = -20, CompRatio = 4, NoiseDb = -42, Crackle = .5f, Squelch = true,
            Note = "jovial, rough salvage dealer; stall relay" },
        // Tired, warm ex-tug pilot. Slow, slightly lowered, dark top end, a little breath.
        ["talla"] = new Actor { Voice = "kokoro:9", Wpm = 150, SayRate = 175, Pitch = 1f, Fx = Fx.Comm,
            Hp = 240, Lp = 3900, Order = 4, PeakHz = 1700, PeakDb = 1, LowShelfDb = 2, HighShelfDb = -2.5f, Drive = .1f, Hoarse = .07f,
            CompDb = -20, CompRatio = 3, NoiseDb = -40, Crackle = .6f, Squelch = true,
            Note = "tired, warm ex-tug pilot and mother; civilian handset relay" },
        // Calm, sharp field medic. Brighter, quicker, narrow medical relay with presence. Contrasts Sava (lower, darker, slower, wider).
        ["ryn"] = new Actor { Voice = "kokoro:3", Wpm = 190, SayRate = 175, Pitch = 1f, Fx = Fx.Comm,
            Hp = 380, Lp = 4800, Order = 4, PeakHz = 2900, PeakDb = 5, PeakQ = .9f, LowShelfDb = -2, Drive = .12f,
            CompDb = -20, CompRatio = 4, NoiseDb = -42, Crackle = .3f, Squelch = true,
            Note = "calm, sharp field medic; medical relay" },
        // Frightened and hoarse, in person in a cold pod: fast, raised, breathy, trembling, small metal room.
        ["courier"] = new Actor { Voice = "kokoro:18", Wpm = 204, SayRate = 175, Pitch = 1.02f, RateJitter = .05f, Fx = Fx.Dry,
            Hp = 130, Lp = 6500, PeakHz = 3200, PeakDb = 1.5f, HighShelfDb = -1, Drive = .12f, Hoarse = .28f, Tremolo = .35f,
            CompDb = -18, CompRatio = 3, RoomMix = .14f, RoomT60 = .45f,
            Note = "frightened, hoarse courier; in person inside the pod" },
        // Bored, bureaucratic customs officer on a desk intercom: slow monotone, nasal, heavily compressed.
        ["officer"] = new Actor { Voice = "kokoro:13", Wpm = 160, SayRate = 175, Pitch = 1f, Fx = Fx.Comm,
            Hp = 450, Lp = 3300, Order = 4, PeakHz = 1400, PeakDb = 4, PeakQ = 1.4f, Drive = .08f,
            CompDb = -24, CompRatio = 5, NoiseDb = -46, Crackle = .15f, Squelch = true, RoomMix = .1f, RoomT60 = .6f,
            Note = "bored customs watch officer; desk intercom" },
        // Scavenger boss on a cheap, dirty radio: deep, distorted, crackly.
        ["dock"] = new Actor { Voice = "kokoro:27", Wpm = 178, SayRate = 175, Pitch = 1f, RateJitter = .04f, Fx = Fx.Dry,
            Hp = 110, Lp = 7000, PeakHz = 2600, PeakDb = 1.5f, Drive = .1f, Hoarse = .18f,
            CompDb = -18, CompRatio = 3, RoomMix = .22f, RoomT60 = 1.1f,
            Note = "injured dock worker in Hangar Three; in person, big echoing hall" },
        ["hawker"] = new Actor { Voice = "kokoro:22", Wpm = 190, SayRate = 175, Pitch = 1f, RateJitter = .05f, Fx = Fx.Dry,
            Hp = 120, Lp = 7000, PeakHz = 2400, PeakDb = 2, Drive = .08f, Hoarse = .1f, CompDb = -18, CompRatio = 3, RoomMix = .18f, RoomT60 = .8f,
            Note = "fast-talking relic hawker at a cantina stall; in person" },
        ["refugee"] = new Actor { Voice = "kokoro:4", Wpm = 160, SayRate = 175, Pitch = 1f, RateJitter = .04f, Fx = Fx.Dry,
            Hp = 120, Lp = 6500, Drive = .05f, Hoarse = .2f, CompDb = -18, CompRatio = 3, RoomMix = .18f, RoomT60 = .8f,
            Note = "tired refugee mother from Tessaly Reach; in person" },
        ["elder"] = new Actor { Voice = "kokoro:24", Wpm = 150, SayRate = 175, Pitch = 0.98f, RateJitter = .04f, Fx = Fx.Dry,
            Hp = 100, Lp = 6000, Drive = .08f, Hoarse = .3f, Tremolo = .2f, CompDb = -18, CompRatio = 3, RoomMix = .18f, RoomT60 = .8f,
            Note = "old refugee, sceptical; in person" },
        ["kell"] = new Actor { Voice = "kokoro:17", Wpm = 180, SayRate = 175, Pitch = 0.97f, Fx = Fx.Comm,
            Hp = 280, Lp = 2800, Order = 4, PeakHz = 1200, PeakDb = 2.5f, LowShelfDb = 3, Drive = .5f, Hoarse = .05f,
            CompDb = -22, CompRatio = 5, NoiseDb = -34, Crackle = 1.4f, Squelch = true,
            Note = "scavenger boss; cheap scavenger radio" },
        // Station announcer: cold, measured, ceiling horns in a huge concourse.
        ["pa"] = new Actor { Voice = "kokoro:5", Wpm = 165, SayRate = 175, Pitch = 1f, RateJitter = 0, Fx = Fx.PA,
            Hp = 300, Lp = 5200, Order = 4, PeakHz = 2200, PeakDb = 2, HighShelfDb = -1, CompDb = -24, CompRatio = 4,
            RoomMix = .34f, RoomT60 = 3.2f, PreDelayMs = 55,
            Note = "station announcer; ceiling horns, big concourse reverb" },
        // Recovery-team mercs: shouted barks through a half-mask. Three alternating synth voices.
        ["merc"] = new Actor { Voice = "kokoro:15", Alts = new[] { "kokoro:15", "kokoro:12", "kokoro:11" },
            Wpm = 205, SayRate = 190, Pitch = 1f, RateJitter = .05f, Fx = Fx.Dry,
            Hp = 190, Lp = 7000, PeakHz = 2600, PeakDb = 6, PeakQ = .9f, LowShelfDb = -2, Drive = .6f, Hoarse = .06f,
            CombMs = .9f, CombFb = .25f, CompDb = -26, CompRatio = 6, RoomMix = .1f, RoomT60 = .5f,
            Note = "shouted barks, slightly distorted, through a half-mask" },
        // Grey-armour boarders: flat military tone through a sealed helmet with a voice filter.
        ["boarder"] = new Actor { Voice = "kokoro:16", Wpm = 175, SayRate = 175, Pitch = 0.98f, RateJitter = .02f, Fx = Fx.Helmet,
            Hp = 380, Lp = 2700, Order = 4, PeakHz = 1000, PeakDb = 6, PeakQ = 2, Drive = .35f,
            CombMs = 1.4f, CombFb = .45f, CompDb = -24, CompRatio = 6, NoiseDb = -44, Crackle = .2f, Squelch = true, RoomMix = .04f,
            Note = "flat military tone through a sealed helmet filter" },
    };

    // Unknown actors (new ones added to Script.cs before the cast is updated) get this, with a warning.
    public static readonly Actor Fallback = new Actor { Voice = "kokoro:11", Wpm = 180, Pitch = .98f, Fx = Fx.Comm,
        Hp = 300, Lp = 3800, Order = 4, PeakHz = 1800, PeakDb = 2, Drive = .15f, CompDb = -20, CompRatio = 4,
        NoiseDb = -42, Crackle = .4f, Squelch = true, Note = "fallback for unknown actors (generic relay)" };

    public static readonly HashSet<string> Unvoiced = new HashSet<string> { "nar" };

    // Spoken-text fixes. Applied before hashing, so changing one re-renders the affected lines.
    static readonly (string pattern, string with)[] Pronounce = {
        (@"\bRyn\b", "Rinn"),
        (@"\b(\d[\d,]*)\s?CR\b", "$1 credits"),
        (@"\bK-(\d+)", "K $1"),
        (@"\bB-0(\d)", "B oh $1"),
        (@"\s*/\s*", ", "),
        (@"\s*\n+\s*", ". "),
        (@"\s{2,}", " "),
    };

    // ------------------------------------------------------------------ data
    public struct VoiceLine { public string id, who, text; public string Actor => id.IndexOf('_') < 0 ? id : id.Substring(0, id.IndexOf('_')); }

    public sealed class Stats { public string id, actor, hash, voice; public float dur, lufs, peak, centroid, wpm, limit, f0; public bool baked; }

    public sealed class Result { public int voiced, baked, skipped, deleted, failed; public double seconds; public List<Stats> stats = new List<Stats>(); public List<string> warnings = new List<string>(); }

    public static Action<string> Info = Console.WriteLine;
    public static Action<string> Warn = s => Console.WriteLine("WARNING: " + s);

    /// Reads Script.All by reflection so this file never needs to change when Script.cs changes shape.
    public static List<VoiceLine> ReadScript() {
        Type script = null;
        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies()) {
            try { script = asm.GetType("Script", false); } catch { }
            if (script != null) break;
        }
        if (script == null) throw new Exception("VoiceBake: type Script not found");
        var all = script.GetField("All", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null) as Array;
        if (all == null) throw new Exception("VoiceBake: Script.All not found or not an array");
        var list = new List<VoiceLine>();
        foreach (var o in all) {
            if (o == null) continue;
            list.Add(new VoiceLine { id = Member(o, "id"), who = Member(o, "who"), text = Member(o, "text") });
        }
        return list;
    }
    static string Member(object o, string name) {
        var t = o.GetType(); const BindingFlags f = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.IgnoreCase;
        var fi = t.GetField(name, f); if (fi != null) return fi.GetValue(o) as string;
        var pi = t.GetProperty(name, f); return pi?.GetValue(o) as string;
    }

    public static Actor CastFor(string actor, out bool known) {
        known = Cast.TryGetValue(actor, out var a);
        return known ? a : Fallback;
    }

    public static string Spoken(string text) {
        var s = text ?? "";
        foreach (var (p, w) in Pronounce) s = Regex.Replace(s, p, w);
        return s.Trim();
    }

    static uint Hash32(string s) { uint h = 2166136261; foreach (char c in s) { h ^= c; h *= 16777619; } return h; }

    static string Sha1(string s) {
        using (var sha = SHA1.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").ToLowerInvariant();
    }

    // ------------------------------------------------------------------ bake
    public static Result Bake(string projectPath, List<VoiceLine> lines, bool force = false, int maxParallel = 0) {
        var sw = Stopwatch.StartNew();
        var res = new Result();
        string dir = Path.Combine(projectPath, OutDir);
        Directory.CreateDirectory(dir);
        string manifestPath = Path.Combine(dir, ManifestName);
        var old = ReadManifest(manifestPath);
        // Calibrations are cached in the manifest so incremental bakes keep each actor's tempo consistent
        // (some voices, e.g. Aman, vary run to run). --force / Rebake All recalibrates.
        lock (calibration) {
            calibration.Clear();
            foreach (var kv in ReadCalibration(force ? "" : manifestPath)) { double v = kv.Value; calibration[kv.Key] = new Lazy<double>(() => v); }
        }
        var tmp = Path.Combine(Path.GetTempPath(), "voicebake_" + Process.GetCurrentProcess().Id);
        Directory.CreateDirectory(tmp);

        var jobs = new List<(VoiceLine line, Actor actor, string voice, string spoken, string hash)>();
        var seen = new HashSet<string>();
        var unknown = new HashSet<string>();
        foreach (var l in lines) {
            if (string.IsNullOrEmpty(l.id) || string.IsNullOrWhiteSpace(l.text)) continue;
            if (Unvoiced.Contains(l.Actor)) continue;
            if (!seen.Add(l.id)) { res.warnings.Add("duplicate id " + l.id + " (first one wins)"); continue; }
            if (l.id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) { res.warnings.Add("id not usable as a file name: " + l.id); continue; }
            var a = CastFor(l.Actor, out bool known);
            if (!known && unknown.Add(l.Actor)) res.warnings.Add("unknown actor '" + l.Actor + "' (e.g. " + l.id + "), using fallback voice " + Fallback.Voice + ". Add it to VoiceBake.Cast.");
            string voice = a.Alts != null && a.Alts.Length > 0 ? a.Alts[Hash32(l.id) % a.Alts.Length] : a.Voice;
            string spoken = Spoken(l.text);
            string hash = Sha1(spoken + "\n" + voice + "\n" + a.Signature() + "\nDSP" + DspVersion + "\n" + SampleRate + "\n" + l.id);
            jobs.Add((l, a, voice, spoken, hash));
        }
        res.voiced = jobs.Count;
        foreach (var w in res.warnings) Warn(w);

        var stats = new Stats[jobs.Count];
        int done = 0;
        var po = new ParallelOptions { MaxDegreeOfParallelism = maxParallel > 0 ? maxParallel : Math.Max(1, Environment.ProcessorCount - 1) };
        Parallel.For(0, jobs.Count, po, i => {
            var j = jobs[i];
            string wav = Path.Combine(dir, j.line.id + ".wav");
            if (!force && File.Exists(wav) && old.TryGetValue(j.line.id, out var prev) && prev.hash == j.hash) {
                prev.baked = false; stats[i] = prev; Interlocked.Increment(ref res.skipped); return;
            }
            try {
                var st = Render(j.line, j.actor, j.voice, j.spoken, wav, tmp);
                st.hash = j.hash; st.baked = true; stats[i] = st;
                Interlocked.Increment(ref res.baked);
                int n = Interlocked.Increment(ref done);
                if (n % 25 == 0) Info("VoiceBake: rendered " + n + " clips...");
            } catch (Exception e) {
                Interlocked.Increment(ref res.failed);
                lock (res.warnings) res.warnings.Add("failed " + j.line.id + ": " + e.Message);
                Warn("VoiceBake failed " + j.line.id + ": " + e.Message);
            }
        });

        // Orphans: clips whose id is no longer a voiced line.
        foreach (var f in Directory.GetFiles(dir, "*.wav")) {
            string id = Path.GetFileNameWithoutExtension(f);
            if (seen.Contains(id)) continue;
            File.Delete(f); if (File.Exists(f + ".meta")) File.Delete(f + ".meta");
            res.deleted++;
            Info("VoiceBake: deleted orphan " + id);
        }

        res.stats = stats.Where(s => s != null).ToList();
        var calib = new SortedDictionary<string, double>(StringComparer.Ordinal);
        lock (calibration) foreach (var j in jobs) {
            string key = CalibrationKey(j.voice, j.actor.SayRate, j.actor.Prefix);
            if (calibration.TryGetValue(key, out var l) && (l.IsValueCreated || seeded.Contains(key))) calib[key] = l.Value;
        }
        WriteManifest(manifestPath, res.stats, calib);
        try { Directory.Delete(tmp, true); } catch { }
        res.seconds = sw.Elapsed.TotalSeconds;
        Info(Summary(res));
        return res;
    }

    public static string Summary(Result r) {
        var sb = new StringBuilder();
        sb.AppendFormat(CultureInfo.InvariantCulture, "VoiceBake: {0} voiced lines, {1} rendered, {2} unchanged, {3} orphans deleted, {4} failed, {5:F1} s\n",
            r.voiced, r.baked, r.skipped, r.deleted, r.failed, r.seconds);
        sb.AppendLine("actor      clips  voice                    LUFS(avg)  peak(max)  limiter(avg/max dB)  centroid(Hz)  F0(Hz)  wpm(avg)  dur(s)");
        foreach (var g in r.stats.GroupBy(s => s.actor).OrderBy(g => g.Key)) {
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0,-10} {1,5}  {2,-24} {3,9:F1}  {4,9:F1}  {8,8:F1} / {9,4:F1}      {5,12:F0}  {10,6:F0}  {6,8:F0}  {7,6:F1}\n",
                g.Key, g.Count(), Trunc(string.Join("/", g.Select(s => s.voice).Distinct()), 24), g.Average(s => s.lufs), g.Max(s => s.peak),
                g.Average(s => s.centroid), g.Average(s => s.wpm), g.Sum(s => s.dur), g.Average(s => s.limit), g.Max(s => s.limit), Median(g.Select(s => s.f0)));
        }
        if (r.stats.Count > 0)
            sb.AppendFormat(CultureInfo.InvariantCulture, "all: LUFS {0:F1}..{1:F1}, max peak {2:F2} dBFS, total audio {3:F0} s",
                r.stats.Min(s => s.lufs), r.stats.Max(s => s.lufs), r.stats.Max(s => s.peak), r.stats.Sum(s => s.dur));
        foreach (var w in r.warnings) sb.Append("\n  ! " + w);
        return sb.ToString();
    }
    static string Trunc(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "~";

    // ------------------------------------------------------------------ render one line
    static Stats Render(VoiceLine line, Actor a, string voice, string spoken, string outWav, string tmp) {
        uint h = Hash32(line.id);
        float jitter = 1 + a.RateJitter * (((h >> 8) & 1023) / 511.5f - 1);
        string txt = Path.Combine(tmp, line.id + ".txt"), raw = Path.Combine(tmp, line.id + ".raw.wav");
        File.WriteAllText(txt, a.Prefix + " " + spoken, new UTF8Encoding(false));
        Say(voice, a.SayRate, txt, raw);
        float[] x = ReadWav(raw, out int sr);
        if (sr != SampleRate) x = Resample(x, (double)sr / SampleRate);
        x = Trim(x);
        if (x.Length < SampleRate / 20) throw new Exception("say produced no audio (voice '" + voice + "' installed?)");
        if (Math.Abs(a.Pitch - 1) > 1e-4) x = Resample(x, a.Pitch);
        // Tempo: system voices only loosely follow `say -r` (neural voices barely slow down), so each
        // voice is calibrated on a reference paragraph and the remainder is done with WSOLA time-stretch.
        // The pitch resample above already scaled the tempo by Pitch.
        double natural = Calibrated(voice, a.SayRate, a.Prefix, tmp) * a.Pitch;
        double stretch = Math.Max(.6, Math.Min(1.7, natural / (a.Wpm * jitter)));
        if (Math.Abs(stretch - 1) > .015) x = Stretch(x, stretch);
        float speechSec = x.Length / (float)SampleRate, f0 = PitchHz(x);
        var rng = new Random((int)h);
        float[] y = Chain(x, a, rng);
        float lufs = Normalise(y, out float limitDb);
        float peak = PeakDb(y);
        WriteWav(outWav, y, rng);
        File.Delete(txt); File.Delete(raw);
        int words = Words(spoken);
        return new Stats { id = line.id, actor = line.Actor, voice = voice, dur = y.Length / (float)SampleRate, lufs = lufs, peak = peak,
            centroid = Centroid(y), wpm = words / Math.Max(.3f, speechSec) * 60, limit = limitDb, f0 = f0 };
    }

    static int Words(string s) => Regex.Matches(s, @"[A-Za-z0-9']+").Count;

    const string CalibrationText = "She owns my debt too. Told me to carry a list through the blockade. When I saw what it was, I hid in the only berth they were not scanning. If you hand me over, they will have the key and the names.";
    static readonly Dictionary<string, Lazy<double>> calibration = new Dictionary<string, Lazy<double>>();
    /// Words per minute this voice actually produces at this `say -r` rate (trimmed reference paragraph).
    static double Calibrated(string voice, int rate, string prefix, string tmp) {
        string key = CalibrationKey(voice, rate, prefix); Lazy<double> l;
        lock (calibration) {
            if (!calibration.TryGetValue(key, out l)) {
                l = new Lazy<double>(() => {
                    string f = Path.Combine(tmp, "calib_" + Hash32(key).ToString("x8"));
                    File.WriteAllText(f + ".txt", prefix + " " + CalibrationText, new UTF8Encoding(false));
                    var runs = new List<double>();
                    for (int r = 0; r < 3; r++) { // median of three: some voices are not deterministic
                        Say(voice, rate, f + ".txt", f + ".wav");
                        var c = Trim(ReadWav(f + ".wav", out int csr));
                        runs.Add(Words(CalibrationText) / (c.Length / (double)csr) * 60);
                    }
                    File.Delete(f + ".txt"); File.Delete(f + ".wav");
                    runs.Sort(); return runs[1];
                }, LazyThreadSafetyMode.ExecutionAndPublication);
                calibration[key] = l;
            }
        }
        return l.Value;
    }

    /// WSOLA time-stretch: factor > 1 makes it longer (slower) without changing pitch.
    static float[] Stretch(float[] x, double factor) {
        int N = SampleRate * 3 / 100 & ~1, Hs = N / 2, tol = SampleRate / 100;
        double Ha = Hs / factor;
        int outLen = (int)(x.Length * factor);
        var y = new float[outLen + N]; var wsum = new float[outLen + N]; var win = new float[N];
        for (int i = 0; i < N; i++) win[i] = (float)(.5 - .5 * Math.Cos(2 * Math.PI * i / N));
        int prev = 0;
        for (int k = 0; k * Hs < outLen; k++) {
            int nominal = (int)(k * Ha), best = nominal;
            if (k > 0) {
                int target = prev + Hs; double bestC = double.MinValue;
                for (int d = -tol; d <= tol; d += 2) {
                    int p = nominal + d; if (p < 0 || p + N > x.Length) continue;
                    double c = 0, e = 1e-9;
                    for (int i = 0; i < N; i += 2) { float v = x[p + i]; c += v * At(x, target + i); e += v * v; }
                    c /= Math.Sqrt(e);
                    if (c > bestC) { bestC = c; best = p; }
                }
            }
            int o = k * Hs;
            for (int i = 0; i < N; i++) { y[o + i] += At(x, best + i) * win[i]; wsum[o + i] += win[i]; }
            prev = best;
        }
        for (int i = 0; i < y.Length; i++) if (wsum[i] > 1e-3f) y[i] /= Math.Max(wsum[i], .5f);
        Array.Resize(ref y, outLen);
        Fade(y, SampleRate / 200);
        return y;
    }

    /// Kokoro v1.0 (Apache-2.0) via Art/Audio/kokoro_say.py. Voice "kokoro:<speaker id>"; rate 175 = natural speed.
    static string jediRoot;
    static void Kokoro(string voice, int rate, string txt, string outWav) {
        if (jediRoot == null) {
            var d = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (d != null && !File.Exists(Path.Combine(d.FullName, "Art/Audio/kokoro_say.py"))) d = d.Parent;
            if (d == null) throw new Exception("Art/Audio/kokoro_say.py not found above " + Directory.GetCurrentDirectory());
            jediRoot = d.FullName;
        }
        string py = Path.Combine(jediRoot, "Art/Audio/.tools/env/bin/python"), script = Path.Combine(jediRoot, "Art/Audio/kokoro_say.py");
        string speed = (rate / 175.0).ToString("0.###", CultureInfo.InvariantCulture);
        string args = "\"" + script + "\" " + voice.Substring(7) + " " + speed + " \"" + txt + "\" \"" + outWav + "\" " + SampleRate;
        string error = "";
        for (int attempt = 0; attempt < 2; attempt++) {
            if (File.Exists(outWav)) File.Delete(outWav);
            var psi = new ProcessStartInfo(py, args) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
            using (var p = System.Diagnostics.Process.Start(psi)) {
                var err = p.StandardError.ReadToEndAsync(); var outp = p.StandardOutput.ReadToEndAsync();
                if (!p.WaitForExit(120000)) { try { p.Kill(); } catch { } error = "kokoro timed out"; continue; }
                p.WaitForExit();
                string log = err.Wait(1000) ? err.Result : "";
                foreach (var l in log.Split('\n')) if (l.Contains("OOV")) Console.WriteLine("[VoiceBake] " + l.Trim());
                if (p.ExitCode == 0 && File.Exists(outWav) && new FileInfo(outWav).Length > 1000) return;
                error = "kokoro failed (" + p.ExitCode + "): " + log.Trim();
            }
        }
        throw new Exception(error + " (voice '" + voice + "')");
    }

    /// Runs `say`, with a timeout and retries: under heavy system load the speech service occasionally stalls.
    static void Say(string voice, int rate, string txt, string outWav) {
        if (voice.StartsWith("kokoro:")) { Kokoro(voice, rate, txt, outWav); return; }
        string args = "-v \"" + voice + "\" -r " + rate + " --data-format=LEI16@" + SampleRate + " -o \"" + outWav + "\" -f \"" + txt + "\"";
        string error = "";
        for (int attempt = 0; attempt < 3; attempt++) {
            if (File.Exists(outWav)) File.Delete(outWav);
            var psi = new ProcessStartInfo("/usr/bin/say", args) { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true, CreateNoWindow = true };
            using (var p = System.Diagnostics.Process.Start(psi)) {
                var err = p.StandardError.ReadToEndAsync(); var outp = p.StandardOutput.ReadToEndAsync();
                if (!p.WaitForExit(60000)) { try { p.Kill(); } catch { } p.WaitForExit(2000); error = "say timed out"; continue; }
                p.WaitForExit(); // flush async readers
                if (p.ExitCode == 0 && File.Exists(outWav) && new FileInfo(outWav).Length > 1000) return;
                error = "say failed (" + p.ExitCode + "): " + (err.Wait(1000) ? err.Result.Trim() : "");
            }
        }
        throw new Exception(error + " after 3 attempts (voice '" + voice + "')");
    }

    // ------------------------------------------------------------------ DSP chain
    static float[] Chain(float[] x, Actor a, Random rng) {
        int sr = SampleRate;
        Scale(x, .5f / Math.Max(1e-6f, Peak(x)));
        // Fear: slow random wobble in amplitude and a touch of vibrato.
        if (a.Tremolo > 0) x = Wobble(x, a.Tremolo, rng);
        // Breath / hoarseness: noise shaped by the speech envelope, high-passed.
        if (a.Hoarse > 0) {
            var env = Envelope(x, 2f, 30f);
            var n = new float[x.Length];
            for (int i = 0; i < n.Length; i++) n[i] = (float)(rng.NextDouble() * 2 - 1) * env[i];
            Biquad.HighPass(1800, .7f).Run(n); Biquad.LowPass(7000, .7f).Run(n);
            float k = a.Hoarse * 2.2f;
            for (int i = 0; i < x.Length; i++) x[i] += n[i] * k;
        }
        // Tone: band limits and EQ.
        for (int o = 0; o < a.Order; o += 2) { Biquad.HighPass(a.Hp, .707f).Run(x); Biquad.LowPass(Math.Min(a.Lp, sr * .45f), .707f).Run(x); }
        if (Math.Abs(a.LowShelfDb) > .01f) Biquad.LowShelf(220, a.LowShelfDb).Run(x);
        if (Math.Abs(a.HighShelfDb) > .01f) Biquad.HighShelf(4500, a.HighShelfDb).Run(x);
        if (Math.Abs(a.PeakDb) > .01f) Biquad.Peak(a.PeakHz, a.PeakQ, a.PeakDb).Run(x);
        // Helmet / mask box: short feedback comb.
        if (a.CombMs > 0) {
            int d = Math.Max(1, (int)(a.CombMs * sr / 1000)); var buf = (float[])x.Clone();
            for (int i = d; i < x.Length; i++) x[i] = buf[i] + a.CombFb * x[i - d];
            Scale(x, 1 - a.CombFb * .5f);
        }
        // Saturation.
        if (a.Drive > 0) {
            Scale(x, .5f / Math.Max(1e-6f, Peak(x)));
            float k = 1 + a.Drive * 9, norm = (float)Math.Tanh(k * .5f);
            for (int i = 0; i < x.Length; i++) x[i] = (float)Math.Tanh(k * x[i]) / norm * .5f;
            if (a.Fx != Fx.Dry) Biquad.LowPass(Math.Min(a.Lp * 1.15f, sr * .45f), .707f).Run(x); // tame the new harmonics on band-limited channels
        }
        // Compression.
        Scale(x, 1 / Math.Max(1e-6f, Peak(x)));
        Compress(x, a.CompDb, a.CompRatio, 4, 90);
        if (a.Fx == Fx.Comm || a.Fx == Fx.Helmet || a.Fx == Fx.Dry) { // radio / shout character: soft-clip the remaining transients
            Scale(x, 1 / Math.Max(1e-6f, Peak(x))); float k = 1.2f + a.Drive * 2, nrm = (float)Math.Tanh(k);
            for (int i = 0; i < x.Length; i++) x[i] = (float)Math.Tanh(k * x[i]) / nrm;
        }

        float speechRms = Rms(x, true);
        int lead = a.Squelch ? (int)(.09f * sr) : (int)(.03f * sr);
        float tailSec = a.Fx == Fx.PA ? Math.Min(3.5f, a.RoomT60 * 1.1f) : Math.Min(1.2f, a.RoomT60 * 1.2f + (a.Squelch ? .12f : .05f));
        int tail = (int)(tailSec * sr);
        var y = new float[lead + x.Length + tail];
        Array.Copy(x, 0, y, lead, x.Length);

        // Radio bed: band-limited hiss, crackle, squelch bursts.
        if (a.NoiseDb > -90 || a.Crackle > 0 || a.Squelch) {
            int s0 = a.Squelch ? (int)(.02f * sr) : 0, s1 = lead + x.Length + (a.Squelch ? (int)(.1f * sr) : 0);
            var bed = new float[y.Length];
            float hiss = speechRms * Db(a.NoiseDb);
            for (int i = s0; i < Math.Min(s1, bed.Length); i++) {
                float fade = Math.Min(1, Math.Min((i - s0) / (.015f * sr), (s1 - i) / (.015f * sr)));
                bed[i] = (float)(rng.NextDouble() * 2 - 1) * hiss * fade;
            }
            if (a.Crackle > 0) {
                int count = (int)Math.Round(a.Crackle * (s1 - s0) / (float)sr + rng.NextDouble() * .7);
                for (int c = 0; c < count; c++) {
                    int at = s0 + rng.Next(Math.Max(1, s1 - s0)), len = (int)(sr * (.001 + rng.NextDouble() * .006));
                    float amp = speechRms * (float)(.4 + rng.NextDouble() * 1.4);
                    for (int i = 0; i < len && at + i < bed.Length; i++) bed[at + i] += (float)(rng.NextDouble() * 2 - 1) * amp * (float)Math.Exp(-4.0 * i / len);
                }
            }
            if (a.Squelch) {
                Burst(bed, s0, (int)(.045f * sr), speechRms * .5f, rng);                       // key up
                Burst(bed, lead + x.Length + (int)(.03f * sr), (int)(.07f * sr), speechRms * .65f, rng); // key down "kssh"
            }
            for (int o = 0; o < Math.Max(2, a.Order); o += 2) { Biquad.HighPass(Math.Max(300, a.Hp), .707f).Run(bed); Biquad.LowPass(Math.Min(a.Lp, sr * .45f), .707f).Run(bed); }
            for (int i = 0; i < y.Length; i++) y[i] += bed[i];
        }

        // Space: a short room tail (relay speaker or helmet in the deck), or the concourse hall for the PA.
        if (a.Fx == Fx.PA) {
            // Distant secondary horns: two delayed, darker copies before the hall.
            var echo = new float[y.Length];
            AddDelayed(echo, y, (int)(.11f * sr), .32f); AddDelayed(echo, y, (int)(.23f * sr), .18f);
            Biquad.LowPass(2600, .707f).Run(echo);
            for (int i = 0; i < y.Length; i++) y[i] += echo[i];
        }
        if (a.RoomMix > 0) y = Reverb(y, a.RoomT60, a.RoomMix, a.PreDelayMs, a.Fx == Fx.PA ? .25f : .45f);
        return y;
    }

    static void AddDelayed(float[] dst, float[] src, int d, float g) { for (int i = d; i < dst.Length; i++) dst[i] += src[i - d] * g; }

    static void Burst(float[] b, int at, int len, float amp, Random rng) {
        for (int i = 0; i < len && at + i < b.Length; i++) {
            if (at + i < 0) continue;
            float e = (float)Math.Sin(Math.PI * i / len);
            b[at + i] += (float)(rng.NextDouble() * 2 - 1) * amp * e;
        }
    }

    static float[] Wobble(float[] x, float depth, Random rng) {
        // Smoothed random LFO around 5-7 Hz drives a tiny variable delay (vibrato) and gain (tremor).
        int sr = SampleRate; var y = new float[x.Length];
        double ph = rng.NextDouble() * 6.28, f = 5.5, lfo = 0; float maxDelay = .0012f * sr * depth;
        for (int i = 0; i < x.Length; i++) {
            if (i % 480 == 0) f = 4.5 + rng.NextDouble() * 3;
            ph += 2 * Math.PI * f / sr; lfo = Math.Sin(ph);
            double pos = i - maxDelay * (1 + lfo) * .5;
            y[i] = Sample(x, pos) * (float)(1 - depth * .25 * (1 + lfo) * .5);
        }
        return y;
    }

    /// Feed-forward compressor; the gain is applied `look` samples early so onsets are caught too.
    static void Compress(float[] x, float threshDb, float ratio, float attMs, float relMs) {
        int sr = SampleRate, look = (int)(attMs * 1.5f * .001f * sr);
        var env = Envelope(x, attMs, relMs); float thr = Db(threshDb);
        for (int i = 0; i < x.Length; i++) {
            float e = env[Math.Min(x.Length - 1, i + look)];
            if (e > thr) x[i] *= (float)Math.Pow(e / thr, 1 / ratio - 1);
        }
    }

    static float[] Envelope(float[] x, float attMs, float relMs) {
        int sr = SampleRate; float att = (float)Math.Exp(-1 / (attMs * .001 * sr)), rel = (float)Math.Exp(-1 / (relMs * .001 * sr));
        var e = new float[x.Length]; float env = 0;
        for (int i = 0; i < x.Length; i++) { float v = Math.Abs(x[i]); env = v > env ? att * env + (1 - att) * v : rel * env + (1 - rel) * v; e[i] = env; }
        return e;
    }

    // Freeverb-style: 8 damped combs + 4 allpasses, delays scaled for 24 kHz; feedback derived from T60.
    static float[] Reverb(float[] x, float t60, float mix, float preMs, float damp) {
        int sr = SampleRate;
        int[] combs = { 1116, 1188, 1277, 1356, 1422, 1491, 1557, 1617 }, aps = { 556, 441, 341, 225 };
        float scale = sr / 44100f * (t60 > 1.5f ? 1.6f : t60 < .5f ? .55f : 1f);
        int pre = (int)(preMs * .001f * sr), tail = (int)(Math.Min(t60, 3.5f) * sr * .9f);
        var y = new float[x.Length + tail]; var wet = new float[y.Length];
        for (int c = 0; c < combs.Length; c++) {
            int d = Math.Max(8, (int)(combs[c] * scale)); var buf = new float[d]; int idx = 0; float lp = 0;
            float g = (float)Math.Pow(10, -3.0 * d / sr / Math.Max(.05f, t60));
            for (int i = 0; i < y.Length; i++) {
                int src = i - pre; float input = src >= 0 && src < x.Length ? x[src] : 0;
                float o = buf[idx]; lp = o * (1 - damp) + lp * damp;
                buf[idx] = input * .015f + lp * g; idx = (idx + 1) % d;
                wet[i] += o;
            }
        }
        foreach (var ap in aps) {
            int d = Math.Max(4, (int)(ap * scale)); var buf = new float[d]; int idx = 0;
            for (int i = 0; i < wet.Length; i++) { float b = buf[idx]; float o = -wet[i] + b; buf[idx] = wet[i] + b * .5f; idx = (idx + 1) % d; wet[i] = o; }
        }
        Biquad.HighPass(180, .707f).Run(wet);
        // Level-match the wet signal to the dry RMS, then mix.
        float dr = Rms(x, false), wr = Rms(wet, false);
        float k = wr > 1e-9f ? dr / wr * mix * 1.6f : 0;
        for (int i = 0; i < y.Length; i++) y[i] = (i < x.Length ? x[i] * (1 - mix * .35f) : 0) + wet[i] * k;
        // Trim the inaudible end of the tail (below -60 dB of peak) with a 30 ms fade.
        float floor = Peak(y) * .001f; int end = y.Length; while (end > x.Length && Math.Abs(y[end - 1]) < floor) end--;
        end = Math.Min(y.Length, end + sr / 50); Array.Resize(ref y, end);
        int fade = Math.Min(sr * 3 / 100, end); for (int i = 0; i < fade; i++) y[end - 1 - i] *= i / (float)fade;
        return y;
    }

    // ------------------------------------------------------------------ levels
    /// Gain to TargetLufs then a look-ahead limiter at PeakCeiling; iterates because the limiter costs loudness.
    static float Normalise(float[] y, out float limitDb) {
        var src = (float[])y.Clone(); float gain = Db(TargetLufs - Lufs(src)), l = 0; limitDb = 0;
        for (int it = 0; it < 4; it++) {
            for (int i = 0; i < y.Length; i++) y[i] = src[i] * gain;
            limitDb = Math.Max(0, PeakDb(y) - PeakCeiling);
            Limit(y, Db(PeakCeiling));
            l = Lufs(y);
            if (Math.Abs(l - TargetLufs) < .15f) break;
            gain *= Db(Math.Min(6, TargetLufs - l));
        }
        Fade(y, SampleRate / 200);
        return l;
    }

    static void Limit(float[] y, float ceil) {
        int sr = SampleRate, look = sr * 3 / 1000; int n = y.Length;
        var g = new float[n];
        for (int i = 0; i < n; i++) { float v = Math.Abs(y[i]); g[i] = v > ceil ? ceil / v : 1; }
        // backward pass: start ducking `look` samples before a peak (attack)
        float atk = 1f / look, e = 1;
        for (int i = n - 1; i >= 0; i--) { e = Math.Min(g[i], e + atk); g[i] = e; }
        // forward pass: smooth release
        float rel = 1 - (float)Math.Exp(-1 / (.06 * sr)); e = 1;
        for (int i = 0; i < n; i++) { e = Math.Min(g[i], e + (1 - e) * rel); g[i] = e; }
        for (int i = 0; i < n; i++) { y[i] *= g[i]; if (y[i] > ceil) y[i] = ceil; else if (y[i] < -ceil) y[i] = -ceil; }
    }

    /// Integrated loudness (ITU-R BS.1770 K-weighting, 400 ms blocks, absolute -70 and relative -10 gates).
    public static float Lufs(float[] x) {
        var k = (float[])x.Clone();
        KShelf().Run(k); Biquad.HighPass(38.135f, .50033f).Run(k);
        int sr = SampleRate, blk = (int)(.4 * sr), hop = blk / 4;
        var z = new List<double>();
        for (int s = 0; s + blk <= k.Length; s += hop) { double sum = 0; for (int i = s; i < s + blk; i++) sum += k[i] * (double)k[i]; z.Add(sum / blk); }
        if (z.Count == 0) { double sum = 0; foreach (var v in k) sum += v * (double)v; z.Add(sum / Math.Max(1, k.Length)); }
        Func<double, double> L = m => -0.691 + 10 * Math.Log10(Math.Max(1e-12, m));
        var abs = z.Where(m => L(m) > -70).ToList(); if (abs.Count == 0) return -70;
        double rel = L(abs.Average()) - 10;
        var g = abs.Where(m => L(m) > rel).ToList();
        return (float)L(g.Count > 0 ? g.Average() : abs.Average());
    }
    static Biquad KShelf() {
        double fs = SampleRate, G = 3.99984385397, Q = 0.7071752369554193, fc = 1681.9744509555319;
        double A = Math.Pow(10, G / 40), w = 2 * Math.PI * fc / fs, c = Math.Cos(w), al = Math.Sin(w) / (2 * Q), sA = Math.Sqrt(A);
        return new Biquad(A * ((A + 1) + (A - 1) * c + 2 * sA * al), -2 * A * ((A - 1) + (A + 1) * c), A * ((A + 1) + (A - 1) * c - 2 * sA * al),
            (A + 1) - (A - 1) * c + 2 * sA * al, 2 * ((A - 1) - (A + 1) * c), (A + 1) - (A - 1) * c - 2 * sA * al);
    }

    /// Energy-weighted mean spectral centroid over 2048-sample Hann frames.
    public static float Centroid(float[] x) {
        const int N = 2048; var re = new double[N]; var im = new double[N]; double num = 0, den = 0;
        for (int s = 0; s + N <= x.Length; s += N / 2) {
            double e = 0;
            for (int i = 0; i < N; i++) { double w = .5 - .5 * Math.Cos(2 * Math.PI * i / (N - 1)); re[i] = x[s + i] * w; im[i] = 0; e += re[i] * re[i]; }
            if (e < 1e-4) continue;
            Fft(re, im);
            double fn = 0, fd = 0;
            for (int b = 1; b < N / 2; b++) { double m = Math.Sqrt(re[b] * re[b] + im[b] * im[b]); fn += m * b * SampleRate / (double)N; fd += m; }
            if (fd > 0) { num += fn / fd * e; den += e; }
        }
        return den > 0 ? (float)(num / den) : 0;
    }
    static void Fft(double[] re, double[] im) {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++) {
            int bit = n >> 1; for (; (j & bit) != 0; bit >>= 1) j ^= bit; j ^= bit;
            if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
        }
        for (int len = 2; len <= n; len <<= 1) {
            double ang = -2 * Math.PI / len, wr = Math.Cos(ang), wi = Math.Sin(ang);
            for (int i = 0; i < n; i += len) {
                double cr = 1, ci = 0;
                for (int k = 0; k < len / 2; k++) {
                    int a = i + k, b = a + len / 2;
                    double tr = re[b] * cr - im[b] * ci, ti = re[b] * ci + im[b] * cr;
                    re[b] = re[a] - tr; im[b] = im[a] - ti; re[a] += tr; im[a] += ti;
                    double ncr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = ncr;
                }
            }
        }
    }

    /// Median fundamental (Hz) over voiced 40 ms frames, normalised autocorrelation, 60-400 Hz. Report-only.
    public static float PitchHz(float[] x) {
        int sr = SampleRate, N = sr / 25, minLag = sr / 400, maxLag = sr / 60; var f = new List<float>();
        float gate = Peak(x) * .1f;
        int end = Math.Min(x.Length, sr * 8); // the first 8 s is plenty for a report statistic
        for (int s = 0; s + N + maxLag < end; s += N) {
            double e0 = 0; float pk = 0; for (int i = 0; i < N; i++) { if ((i & 1) == 0) e0 += x[s + i] * x[s + i]; pk = Math.Max(pk, Math.Abs(x[s + i])); }
            if (pk < gate) continue;
            double best = 0; int lag = 0;
            for (int l = minLag; l <= maxLag; l++) {
                double c = 0, e1 = 0; for (int i = 0; i < N; i += 2) { c += x[s + i] * x[s + i + l]; e1 += x[s + i + l] * x[s + i + l]; }
                c /= Math.Sqrt(e0 * e1) + 1e-12; if (c > best) { best = c; lag = l; }
            }
            if (best > .6 && lag > 0) f.Add(sr / (float)lag);
        }
        return Median(f);
    }
    static float Median(IEnumerable<float> v) { var a = v.Where(z => z > 0).OrderBy(z => z).ToList(); return a.Count == 0 ? 0 : a[a.Count / 2]; }

    // ------------------------------------------------------------------ helpers
    static float Db(float db) => (float)Math.Pow(10, db / 20);
    static float Peak(float[] x) { float p = 0; foreach (var v in x) p = Math.Max(p, Math.Abs(v)); return p; }
    public static float PeakDb(float[] x) => 20 * (float)Math.Log10(Math.Max(1e-9f, Peak(x)));
    static void Scale(float[] x, float k) { for (int i = 0; i < x.Length; i++) x[i] *= k; }
    static void Fade(float[] x, int n) { n = Math.Min(n, x.Length / 2); for (int i = 0; i < n; i++) { float k = i / (float)n; x[i] *= k; x[x.Length - 1 - i] *= k; } }
    static float Rms(float[] x, bool gated) {
        double s = 0; int c = 0; float thr = gated ? Peak(x) * .05f : -1;
        foreach (var v in x) if (Math.Abs(v) > thr) { s += v * v; c++; }
        return c > 0 ? (float)Math.Sqrt(s / c) : 0;
    }
    static float Sample(float[] x, double pos) {
        // 4-point Hermite interpolation
        int i = (int)Math.Floor(pos); float t = (float)(pos - i);
        float xm1 = At(x, i - 1), x0 = At(x, i), x1 = At(x, i + 1), x2 = At(x, i + 2);
        float c1 = .5f * (x1 - xm1), c2 = xm1 - 2.5f * x0 + 2 * x1 - .5f * x2, c3 = .5f * (x2 - xm1) + 1.5f * (x0 - x1);
        return ((c3 * t + c2) * t + c1) * t + x0;
    }
    static float At(float[] x, int i) => i < 0 || i >= x.Length ? 0 : x[i];
    /// y[n] = x(n * step). step > 1 shortens and raises pitch; band-limits first when decimating.
    static float[] Resample(float[] x, double step) {
        if (step > 1.0) { var c = (float[])x.Clone(); var lp = Biquad.LowPass((float)(SampleRate * .45 / step), .707f); lp.Run(c); Biquad.LowPass((float)(SampleRate * .45 / step), .707f).Run(c); x = c; }
        int n = (int)(x.Length / step); var y = new float[n];
        for (int i = 0; i < n; i++) y[i] = Sample(x, i * step);
        return y;
    }
    static float[] Trim(float[] x) {
        float thr = Peak(x) * .01f; int a = 0, b = x.Length - 1;
        while (a < b && Math.Abs(x[a]) < thr) a++;
        while (b > a && Math.Abs(x[b]) < thr) b--;
        int pad = SampleRate / 50; a = Math.Max(0, a - pad); b = Math.Min(x.Length - 1, b + pad * 3);
        var y = new float[Math.Max(0, b - a + 1)]; Array.Copy(x, a, y, 0, y.Length); Fade(y, pad / 2);
        return y;
    }

    public static float[] ReadWav(string path, out int sr) {
        var d = File.ReadAllBytes(path); sr = SampleRate; int ch = 1, bits = 16; int p = 12;
        if (d.Length < 12 || Encoding.ASCII.GetString(d, 0, 4) != "RIFF") throw new Exception("not a WAV: " + path);
        while (p + 8 <= d.Length) {
            string id = Encoding.ASCII.GetString(d, p, 4); int len = BitConverter.ToInt32(d, p + 4);
            if (id == "fmt ") { ch = BitConverter.ToInt16(d, p + 10); sr = BitConverter.ToInt32(d, p + 12); bits = BitConverter.ToInt16(d, p + 22); }
            else if (id == "data") {
                if (bits != 16) throw new Exception("expected 16-bit PCM");
                len = Math.Min(len, d.Length - p - 8); int frames = len / (2 * ch); var x = new float[frames];
                for (int i = 0; i < frames; i++) { float s = 0; for (int c = 0; c < ch; c++) s += BitConverter.ToInt16(d, p + 8 + (i * ch + c) * 2); x[i] = s / ch / 32768f; }
                return x;
            }
            p += 8 + len + (len & 1);
        }
        throw new Exception("no data chunk: " + path);
    }

    public static void WriteWav(string path, float[] x, Random rng) {
        using (var ms = new MemoryStream()) using (var w = new BinaryWriter(ms)) {
            int bytes = x.Length * 2;
            w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(SampleRate); w.Write(SampleRate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (var v in x) {
                double dither = (rng.NextDouble() - rng.NextDouble()) / 32768.0; // TPDF, 1 LSB
                int s = (int)Math.Round((v + dither) * 32767); w.Write((short)Math.Max(-32767, Math.Min(32767, s)));
            }
            w.Flush(); File.WriteAllBytes(path, ms.ToArray());
        }
    }

    // ------------------------------------------------------------------ manifest (tiny hand-rolled JSON, no dependencies)
    static string CalibrationKey(string voice, int rate, string prefix) => voice + "|" + rate + "|" + prefix;
    static readonly HashSet<string> seeded = new HashSet<string>();
    static Dictionary<string, double> ReadCalibration(string path) {
        var d = new Dictionary<string, double>(); seeded.Clear();
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return d;
        var m = Regex.Match(File.ReadAllText(path), "\"calibration\"\\s*:\\s*\\{([^{}]*)\\}");
        if (!m.Success) return d;
        foreach (Match e in Regex.Matches(m.Groups[1].Value, "\"([^\"]+)\"\\s*:\\s*([0-9.]+)")) {
            d[e.Groups[1].Value] = double.Parse(e.Groups[2].Value, CultureInfo.InvariantCulture); seeded.Add(e.Groups[1].Value);
        }
        return d;
    }

    static Dictionary<string, Stats> ReadManifest(string path) {
        var m = new Dictionary<string, Stats>();
        if (!File.Exists(path)) return m;
        var c = CultureInfo.InvariantCulture;
        foreach (Match e in Regex.Matches(File.ReadAllText(path), "\"([^\"]+)\"\\s*:\\s*\\{([^{}]*)\\}")) {
            if (e.Groups[1].Value == "calibration") continue;
            string body = e.Groups[2].Value;
            Func<string, string> S = k => { var mm = Regex.Match(body, "\"" + k + "\"\\s*:\\s*\"([^\"]*)\""); return mm.Success ? mm.Groups[1].Value : ""; };
            Func<string, float> F = k => { var mm = Regex.Match(body, "\"" + k + "\"\\s*:\\s*(-?[0-9.eE+-]+)"); return mm.Success ? float.Parse(mm.Groups[1].Value, c) : 0; };
            m[e.Groups[1].Value] = new Stats { id = e.Groups[1].Value, hash = S("hash"), actor = S("actor"), voice = S("voice"),
                dur = F("dur"), lufs = F("lufs"), peak = F("peak"), centroid = F("centroid"), wpm = F("wpm"), limit = F("limit"), f0 = F("f0") };
        }
        return m;
    }
    static void WriteManifest(string path, List<Stats> stats, SortedDictionary<string, double> calib) {
        var c = CultureInfo.InvariantCulture; var sb = new StringBuilder();
        sb.Append("{\n  \"dspVersion\": ").Append(DspVersion).Append(",\n  \"sampleRate\": ").Append(SampleRate).Append(",\n  \"clips\": {\n");
        var ordered = stats.OrderBy(s => s.id, StringComparer.Ordinal).ToList();
        for (int i = 0; i < ordered.Count; i++) {
            var s = ordered[i];
            sb.AppendFormat(c, "    \"{0}\": {{\"hash\": \"{1}\", \"actor\": \"{2}\", \"voice\": \"{3}\", \"dur\": {4:F3}, \"lufs\": {5:F2}, \"peak\": {6:F2}, \"centroid\": {7:F0}, \"wpm\": {8:F0}, \"limit\": {9:F1}, \"f0\": {11:F0}{10}\n",
                s.id, s.hash, s.actor, s.voice, s.dur, s.lufs, s.peak, s.centroid, s.wpm, s.limit, i < ordered.Count - 1 ? "}," : "}", s.f0); // closing brace passed as an argument: Mono and .NET parse "}}}" after a format spec differently
        }
        sb.Append("  },\n  \"calibration\": {");
        sb.Append(string.Join(", ", calib.Select(kv => "\"" + kv.Key + "\": " + kv.Value.ToString("F2", c))));
        sb.Append("}\n}\n");
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
    }

    // ------------------------------------------------------------------ biquad (RBJ cookbook), transposed direct form II
    sealed class Biquad {
        readonly double b0, b1, b2, a1, a2;
        public Biquad(double b0, double b1, double b2, double a0, double a1, double a2) { this.b0 = b0 / a0; this.b1 = b1 / a0; this.b2 = b2 / a0; this.a1 = a1 / a0; this.a2 = a2 / a0; }
        public void Run(float[] x) {
            double z1 = 0, z2 = 0;
            for (int i = 0; i < x.Length; i++) { double v = x[i], o = b0 * v + z1; z1 = b1 * v - a1 * o + z2; z2 = b2 * v - a2 * o; x[i] = (float)o; }
        }
        static void W(float f, float q, out double c, out double al) { double w = 2 * Math.PI * f / SampleRate; c = Math.Cos(w); al = Math.Sin(w) / (2 * q); }
        public static Biquad LowPass(float f, float q) { W(f, q, out var c, out var al); return new Biquad((1 - c) / 2, 1 - c, (1 - c) / 2, 1 + al, -2 * c, 1 - al); }
        public static Biquad HighPass(float f, float q) { W(f, q, out var c, out var al); return new Biquad((1 + c) / 2, -(1 + c), (1 + c) / 2, 1 + al, -2 * c, 1 - al); }
        public static Biquad Peak(float f, float q, float db) {
            W(f, q, out var c, out var al); double A = Math.Pow(10, db / 40);
            return new Biquad(1 + al * A, -2 * c, 1 - al * A, 1 + al / A, -2 * c, 1 - al / A);
        }
        public static Biquad LowShelf(float f, float db) {
            W(f, .707f, out var c, out var al); double A = Math.Pow(10, db / 40), s = 2 * Math.Sqrt(A) * al;
            return new Biquad(A * ((A + 1) - (A - 1) * c + s), 2 * A * ((A - 1) - (A + 1) * c), A * ((A + 1) - (A - 1) * c - s),
                (A + 1) + (A - 1) * c + s, -2 * ((A - 1) + (A + 1) * c), (A + 1) + (A - 1) * c - s);
        }
        public static Biquad HighShelf(float f, float db) {
            W(f, .707f, out var c, out var al); double A = Math.Pow(10, db / 40), s = 2 * Math.Sqrt(A) * al;
            return new Biquad(A * ((A + 1) + (A - 1) * c + s), -2 * A * ((A - 1) + (A + 1) * c), A * ((A + 1) + (A - 1) * c - s),
                (A + 1) - (A - 1) * c + s, 2 * ((A - 1) - (A + 1) * c), (A + 1) - (A - 1) * c - s);
        }
    }

#if UNITY_EDITOR
    // ------------------------------------------------------------------ Unity entry points
    [MenuItem("Tools/Voice/Bake Voices")]
    public static void Run() { RunInternal(false); }

    [MenuItem("Tools/Voice/Rebake All Voices")]
    public static void RunForce() { RunInternal(true); }

    static void RunInternal(bool force) {
        Info = s => UnityEngine.Debug.Log(s);
        Warn = s => UnityEngine.Debug.LogWarning("VoiceBake: " + s);
        bool forceArg = force || Environment.GetCommandLineArgs().Contains("-voiceForce");
        int code = 0;
        try {
            string project = Directory.GetParent(Application.dataPath).FullName;
            var r = Bake(project, ReadScript(), forceArg);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            int fixedCount = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { OutDir })) {
                var imp = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as AudioImporter;
                if (imp != null && VoiceImport.Apply(imp)) { imp.SaveAndReimport(); fixedCount++; }
            }
            if (fixedCount > 0) Info("VoiceBake: corrected import settings on " + fixedCount + " clips");
            if (r.failed > 0) code = 1;
        } catch (Exception e) { UnityEngine.Debug.LogError("VoiceBake: " + e); code = 1; }
        if (Application.isBatchMode && code != 0) EditorApplication.Exit(code);
    }
#endif

#if VOICEBAKE_CLI
    // Standalone: compiled together with Script.cs by Art/Audio/bake_voices.sh (no Unity needed, no project lock).
    public static int Main(string[] args) {
        string project = args.FirstOrDefault(a => !a.StartsWith("-")) ?? ".";
        bool force = args.Contains("--force");
        try {
            var r = Bake(Path.GetFullPath(project), ReadScript(), force);
            return r.failed > 0 ? 1 : 0;
        } catch (Exception e) { Console.Error.WriteLine("VoiceBake: " + e); return 2; }
    }
#endif
}

#if UNITY_EDITOR
/// Import settings for everything under Assets/Resources/Voice: mono (no normalize), Vorbis q0.5, compressed in memory, load in background.
public sealed class VoiceImport : AssetPostprocessor {
    void OnPreprocessAudio() {
        if (!assetPath.StartsWith(VoiceBake.OutDir + "/")) return;
        Apply((AudioImporter)assetImporter);
    }
    /// Returns true if anything changed.
    public static bool Apply(AudioImporter imp) {
        bool changed = false;
        if (!imp.forceToMono) { imp.forceToMono = true; changed = true; }
        if (!imp.loadInBackground) { imp.loadInBackground = true; changed = true; }
        // "Normalize" (applied with Force To Mono) would re-peak each clip and undo the loudness matching.
        var so = new SerializedObject(imp); var norm = so.FindProperty("m_Normalize");
        if (norm != null && norm.boolValue) { norm.boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); changed = true; }
        var s = imp.defaultSampleSettings;
        if (s.loadType != AudioClipLoadType.CompressedInMemory || s.compressionFormat != AudioCompressionFormat.Vorbis ||
            Mathf.Abs(s.quality - .5f) > .001f || s.preloadAudioData || s.sampleRateSetting != AudioSampleRateSetting.PreserveSampleRate) {
            s.loadType = AudioClipLoadType.CompressedInMemory;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = .5f;
            s.preloadAudioData = false;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            imp.defaultSampleSettings = s;
            changed = true;
        }
        return changed;
    }
}
#endif
