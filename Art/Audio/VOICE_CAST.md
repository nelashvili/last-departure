# The Last Departure: voice cast and pipeline

All dialogue is rendered offline with **Kokoro v1.0** (82M-parameter neural TTS, Apache-2.0) through **sherpa-onnx**. A C# DSP chain in `Veyra/Assets/Editor/VoiceBake.cs` then gives each character a channel (radio, helmet, PA, room) and matches loudness. No audio leaves the machine.

## Licence
- Kokoro's model and voices are Apache-2.0, so the rendered clips can be redistributed, including in builds we share.
- The WAVs (`Veyra/Assets/Resources/Voice/*.wav`) are still gitignored for now. Committing them is the user's call. A fresh clone regenerates them with `Art/Audio/bake_voices.sh`.
- The older macOS `say` path is still in `VoiceBake.Say()` for any voice name that does not start with `kokoro:`, but no actor uses it. Apple's licence makes `say` output personal-use only, so it must not come back into a shared build.

## Setup (local only, not committed)
- Model: `Art/Audio/.tools/kokoro-multi-lang-v1_0/` (sherpa-onnx release `kokoro-multi-lang-v1_0.tar.bz2`, about 311 MB). It includes `lexicon-us-en.txt` and `lexicon-gb-en.txt`.
- Python environment: `Art/Audio/.tools/env` (sherpa-onnx 2.0.4, numpy).
- Renderer: `Art/Audio/kokoro_say.py <speaker id> <speed> <text file> <out.wav> <rate>`, called by `VoiceBake.Kokoro()` for `kokoro:<id>` voices. SayRate 175 means speed 1.0.
- Pronunciation:
  - Speaker IDs 20–27 (British) use the GB lexicon; all others use the US lexicon.
  - `Art/Audio/lexicon-extra.txt` (committed) adds the invented names: Sava, Talla, Tessaly, Sith, Ryn/Rinn, Ivo, Kell, wingmate.
  - `derive()` builds missing possessives ('s), contractions ('ll, 're, 've, 'd) and simple inflections (-s, -es, -ies, -ed) from a known stem.
  - Numbers are spelled out ("641" is read as "six forty one").
  - Words still unknown are skipped by sherpa-onnx with an `OOV word skipped` warning, which the bake prints.
- Lip sync after a bake: `.engine/sync/bin/python Art/Actors/align.py` then `speech.py`. Add new invented words to the glossary in `align.py` as well.

## Cast (VoiceBake.Cast)
Speaker IDs were confirmed by measured F0: 0–10 are US female, 11–19 US male, 20–23 GB female and 24–27 GB male.

| Actor | Role | Kokoro speaker | Treatment |
|---|---|---|---|
| ryn | Calm, sharp field medic (F) | 3 af_heart | Medical relay, crisp presence |
| sava | Smooth, controlling broker (F) | 21 bf_emma (pitch 0.98) | Private channel, wide and warm |
| ivo | Jovial salvage dealer (M) | 26 bm_george | Stall relay, chesty, light drive |
| talla | Tired, warm ex-tug pilot and mother (F) | 9 af_sarah | Civilian handset, crackly |
| courier | Frightened, hoarse (M) | 18 am_puck (pitch 1.02) | In person, breath, tremor, small room |
| officer | Bored customs officer (M) | 13 am_eric | Desk intercom, nasal, compressed |
| kell | Scavenger boss (M) | 17 am_onyx (pitch 0.97) | Cheap scavenger radio |
| pa | Station announcer | 5 af_kore | Ceiling horns, hall reverb |
| merc | Combat barks | 15 am_liam / 12 am_echo / 11 am_adam (rotated) | Shout through a half-mask |
| boarder | Flat military tone (M) | 16 am_michael (pitch 0.98) | Sealed helmet, radio clicks |
| dock | Injured dockhand, Hangar Three (M) | 27 bm_lewis | In person, big hall |
| hawker | Relic hawker (F) | 22 bf_isabella | In person, cantina |
| refugee | Refugee mother (F) | 4 af_jessica | In person |
| elder | Old refugee, sceptical (M) | 24 bm_daniel (pitch 0.98) | In person, tremor |
| (fallback) | Unknown actor, with a warning | 11 am_adam | Generic relay |

`nar_*` lines are not voiced. The 2026-12-16 bake rendered 92 lines, 861 s in total, all at -16.0 LUFS with peaks at or below -1.5 dBFS.

## DSP chain (per line)
1. Render: Kokoro via `kokoro_say.py` (or `say` for a non-kokoro voice). Spoken-text fixes in `Pronounce` turn Ryn into "Rinn", K-17 into "K 17" and `/` and newlines into pauses.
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
