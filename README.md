# Last Departure

A 15-minute first-person sci-fi chapter made in Unity 6 (URP). You play a freelancer in debt on Veyra Station. Take a recovery job, get past customs, fight through a blacked-out freight deck and decide what happens to a courier sealed in a cargo pod. Every asset is original or procedurally generated.

- 7 missions with no puzzles: choices, persuasion, short firefights and four endings.
- 17 generated human characters with lip sync, eyes and simulated hair.
- A procedural environment (Airlock 07), weapons and the voice pipeline.

## Status
Chapter one is playable on macOS (Apple Silicon). An automated test plays all four routes. See `Coordination/ENV_STATUS.md` for the running log.

## Building
You need Unity 6000.3.30f1 and macOS. Some generated content is not stored in git:
1. Characters: run `Art/Actors/rebuild.sh`. It needs Node 20+, Python 3 with NumPy, and FFmpeg, and downloads the generator on first run.
2. Voices: run `Art/Audio/bake_voices.sh`. It renders every line with Kokoro v1.0 (Apache-2.0) through sherpa-onnx. The model goes in `Art/Audio/.tools/kokoro-multi-lang-v1_0` and is not committed; see `Art/Audio/VOICE_CAST.md` for setup.
3. Open `Veyra/` in Unity, or build with `Observatory.IntroBuild`.

## Licences
- Code (all `.cs`, `.py`, `.sh`, shaders and tools): **GPL-3.0**, see `LICENSE`.
- Original art, textures, meshes, music and text in this repository: **CC BY-SA 4.0**.
- Character base data: MakeHuman, **CC0 1.0** (`Art/Actors/MakeHuman-LICENSE.txt`). Motion capture comes from the CMU Graphics Lab database.
- Voices: rendered locally with Kokoro v1.0 (model and voices **Apache-2.0**, via sherpa-onnx). The baked clips are not committed yet. See `Art/Audio/VOICE_CAST.md`.
- Sound effects in `Veyra/Assets/Resources/Sfx`: Kenney Sci-Fi Sounds and Interface Sounds, **CC0 1.0** (`KENNEY_LICENSE.txt`), layered with our own synthesised sounds (`Vista/Combat/Synth.cs`, `Foley.cs`).
