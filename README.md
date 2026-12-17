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
2. Voices: run `Art/Audio/bake_voices.sh`. It uses the macOS system voices, which are personal-use only, so those clips are not redistributed.
3. Open `Veyra/` in Unity, or build with `Observatory.IntroBuild`.

## Licences
- Code (all `.cs`, `.py`, `.sh`, shaders and tools): **GPL-3.0**, see `LICENSE`.
- Original art, textures, meshes, music and text in this repository: **CC BY-SA 4.0**.
- Character base data: MakeHuman, **CC0 1.0** (`Art/Actors/MakeHuman-LICENSE.txt`). Motion capture comes from the CMU Graphics Lab database.
- Voices: not included. See `Art/Audio/VOICE_CAST.md`.
