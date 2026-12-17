# The Last Departure: voice cast and pipeline

All dialogue is rendered offline with the macOS `say` command (built-in system voices) and processed by a C# DSP chain in `Veyra/Assets/Editor/VoiceBake.cs`. There are no paid services, no downloads and no extra Unity packages.

## Licence: read this before shipping
The macOS software licence on this machine (`/Library/Documentation/License.lpdf`, macOS 27.2.1, section 2.F "Voices") says:

> you may: (i) use the system voices included in the Apple Software ("System Voices") (1) while running the Apple Software and (2) to create your own original content and projects for your personal, non-commercial use … No other creation or use of the System Voices … is permitted by this License, including but not limited to the use, reproduction, display, performance, recording, publishing or redistribution of any of the System Voices … in a profit, non-profit, public sharing or commercial context.

Honest position:
- Rendering these clips and playing them in our own local builds is personal, non-commercial use, so it is covered.
- Distributing a build that contains these clips is not covered by the licence. That includes free itch.io uploads, festival or jam submissions, public demos and anything sold. It makes no difference that the voices are pitch-shifted, filtered or mixed.
- So the baked voices are temp/scratch VO. Before any public release, replace them with licensed VO, either human actors or a TTS engine whose licence allows redistribution. The pipeline is built for that swap: `Voice.Play(id)` only loads `Resources/Voice/<id>`, so any WAVs dropped there with the same ids will work. Adding a different renderer to VoiceBake would mean replacing `Say()`.

## Cast (VoiceBake.Cast)
Wpm is the target set in the cast table, measured on a reference paragraph. "Line wpm" is what the real lines measured, including pauses. Statistics come from the 200-line lab bake (DSP v7).

| Actor | Role | System voice | Pitch (resample) | Target / line wpm | Treatment | Centroid Hz | Median F0 Hz |
|---|---|---|---|---|---|---|---|
| sava | Smooth, older, controlling broker (F) | Moira (en_IE) | 0.88 | 158 / 121 | Private channel: wide (120 Hz to 6.2 kHz), warm low shelf +3.5 dB, darker top, almost no hiss, soft squelch | 984 | 167 |
| ivo | Jovial, rough salvage dealer (M) | Daniel (en_GB) | 0.86 | 195 / 151 | Stall relay: 200 Hz to 4.3 kHz, chesty, tanh drive 0.35, breathiness, hiss, crackle | 1475 | 101 |
| talla | Tired, warm ex-tug pilot and mother (F) | Karen (en_AU) | 0.95 | 150 / 117 | Civilian handset: 240 Hz to 3.9 kHz at 24 dB/oct, warm, dark top, a little breath, crackly link | 1313 | 179 |
| ryn | Calm, sharp field medic (F) | Samantha (en_US) | 1.04 | 190 / 152 | Medical relay: 380 Hz to 4.8 kHz, +5 dB presence at 2.9 kHz, crisp | 1711 | 185 |
| courier | Frightened, hoarse (M) | Aman (en_IN) | 1.05 | 204 / 158-184 | In person in the pod: dry, heavy breath noise, tremor and vibrato wobble, small metal room | 2722 | 146 |
| officer | Bored, bureaucratic customs officer (M) | Rishi (en_IN), `[[pmod 15]]` | 0.94 | 160 / 129 | Desk intercom: 450 Hz to 3.3 kHz, nasal +4 dB at 1.4 kHz, ratio-5 compression, flat | 1372 | 108 |
| kell | Scavenger boss (M) | Ralph | 0.93 | 180 / 141 | Cheap scav radio: 280 Hz to 2.8 kHz, drive 0.5, loud hiss, lots of crackle | 1093 | 69 |
| pa | Station announcer, cold | Tessa (en_ZA) | 0.97 | 165 / 117 | Ceiling horns at 300 Hz to 5.2 kHz, two distant horn echoes (110 and 230 ms), 3.2 s hall reverb at 34% | 1658 | 178 |
| merc | Shouted combat barks | Reed / Rocko / Eddy (en_US), rotated per line, `[[pmod 70]]` | 1.06 | 205 / 156 | Shout: +6 dB at 2.6 kHz, drive 0.6, half-mask comb, heavy compression, short room | 2271 | 118 |
| boarder | Flat military tone through a helmet | Fred, `[[pmod 0]]` | 0.92 | 175 / 122 (barks) | Sealed helmet: 380 Hz to 2.7 kHz, resonant +6 dB at 1 kHz, 1.4 ms box comb, drive, radio clicks | 1184 | 97 |
| (fallback) | Any unknown actor, with a warning | Grandpa (English (UK)) | 0.98 | 180 | Generic relay | 1044 | 93 |

`nar` is not voiced. To add an actor, add an entry to `Cast`. Unknown actors still bake, using the fallback voice, and the bake prints a warning naming the actor.

Distinctness:
- Every actor's mean spectral centroid differs from the next closest by at least 55 Hz. Most differ by far more.
- Sava and Ryn differ in voice and accent (Moira, Irish, against Samantha, US), in centroid (984 against 1711 Hz), in pace (121 against 152 line wpm) and in pitch (0.88, lower and older, against 1.04). Their channels are also different (wide and dark against narrow and bright).
- Talla, Sava and the PA share a similar F0 range, but they use different voices and accents, different treatments and different pace.

## DSP chain (per line)
1. Render: `say -v <voice> -r <SayRate> --data-format=LEI16@24000 -f <text>`. Spoken-text fixes in `Pronounce` turn Ryn into "Rinn", K-17 into "K 17" and `/` and newlines into pauses.
2. Trim the silence. Shift pitch and formants by resampling with Hermite interpolation.
3. Tempo:
   - System voices barely follow `-r`; neural voices hardly slow down at all. So each voice/rate pair is calibrated on a reference paragraph, taking the median of 3 renders.
   - A WSOLA time-stretch then reaches the target Wpm, with ±3–5% deterministic variation per line.
   - Calibrations are cached in the manifest, so incremental bakes keep the pace consistent. Aman's output varies by about 8% from run to run, which is why this cache exists.
4. Character: tremor/vibrato (courier), breath noise that follows the speech envelope, HP/LP band limits (12 or 24 dB/oct), low and high shelves, a presence peak, a helmet or mask comb, and tanh drive.
5. Compression: look-ahead feed-forward. On comm, helmet and shout voices it is followed by a soft clipper.
6. Radio bed for relay voices: band-limited hiss relative to the speech RMS, random crackles, and squelch bursts at key-up and key-down.
7. Space: a Freeverb-style room tail (8 combs and 4 all-passes, feedback derived from T60, tail trimmed at -60 dB). The PA also gets horn echoes.
8. Levels:
   - Integrated loudness per ITU-R BS.1770 (K-weighting, 400 ms blocks, gates at -70 and -10), set to **-16 LUFS**.
   - A look-ahead limiter with a ceiling of **-1.5 dBFS**.
   - TPDF dither, then a 16-bit mono 24 kHz WAV.

Unity import settings (applied by the `VoiceImport` AssetPostprocessor, and re-checked by `Run`):
- Force To Mono, with **Normalize off** (otherwise Unity would re-peak each clip and undo the loudness matching).
- Vorbis at quality 0.5, Compressed In Memory.
- Load In Background, with Preload off.
- Sample rate preserved.

## Measured levels (200-line lab bake)
- Integrated loudness: -16.0 to -16.1 LUFS for every clip. ffmpeg's ebur128 filter agrees to within 0.3 LU.
- Sample peaks: at most -1.50 dBFS, and none clipped. Most actors stay between -2 and -5 dBFS. The limiter acts only on the PA, officer and Sava, averaging under 0.5 dB.
- The 71 lines in the current script produce 695 s of audio (about 1.4 MB of Vorbis in the build).

## Running the bake
```
Art/Audio/bake_voices.sh                      # bakes Veyra (Unity batchmode; falls back to standalone if Veyra is open in Unity or does not compile)
Art/Audio/bake_voices.sh /path/to/Project     # any project with Assets/Editor/VoiceBake.cs
Art/Audio/bake_voices.sh --standalone         # compiles Script.cs + VoiceBake.cs with Unity's bundled .NET, no editor and no project lock
Art/Audio/bake_voices.sh --force              # re-render everything and recalibrate
```
In the editor, use Tools > Voice > Bake Voices, or Rebake All Voices to force a full rebake.

The bake is incremental:
- A clip is skipped when sha1(spoken text, voice, actor settings, DSP version, id) matches `Assets/Resources/Voice/_manifest.json`.
- Clips whose ids are no longer voiced are deleted, together with their `.meta` files.
- The manifest also stores per-clip duration, LUFS, peak, limiter gain reduction, centroid, F0 and wpm, and the bake prints a per-actor summary table.

Timing (M1, 200 lines, about 33 minutes of audio, fresh bake):
- Unattended: 105–155 s of bake time, plus about 20 s of Unity start-up and import.
- With other heavy jobs running at the same time, it was as slow as 390 s.
- `say` is the bottleneck: the speech service only gives about 2.6× speed-up across 7 parallel jobs.
- A no-change rerun takes about 6 s in Unity mode and about 2 s standalone.

## Runtime (Assets/Vista/Voice.cs)
- `Voice.Play(id)` plays 2D dialogue and interrupts the previous line.
- `Voice.PlayAt(id, pos)` plays a 3D bark. At most 3 play at once, with a 4 s cooldown per id and a 0.35 s gap between barks.
- `Voice.Stop()`, `Voice.Speaking`, and `Voice.Volume` (persisted in PlayerPrefs as `ui.voice`).
- `Voice.OnSpeaking(bool)` reports when a line starts and stops speaking.
- Optional music ducking: the source whose clip is named "Station drone" drops to 45% while a line is speaking.
- Everything uses unscaled or realtime clocks, so it works while `Time.timeScale == 0` during modal dialogs.
- A missing clip is a silent no-op.
