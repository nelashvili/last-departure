# Last Departure: working notes for Claude

A short first-person sci-fi chapter ("The Last Departure", chapter one) built in Unity 6000.3.30f1 (URP) on an M1 Mac. The story outline is in `STORY.md`, and the mission plan and owners are in `Coordination/GAME_PLAN.md`.

## Repository
- GitHub: https://github.com/nelashvili/last-departure (public). Code is GPL-3.0 (`LICENSE`). For asset licences, see "Licences" in `README.md`.
- Branch: `main`. Commit and push as needed, in small commits with clear messages. Before a commit you call a milestone, make sure the automated chapter check passes (below).
- The commit identity is set per repo to the GitHub noreply address. Keep it that way, and never commit a personal email.
- **Never commit** the following:
  - Baked voice WAVs (`Veyra/Assets/Resources/Voice/*.wav`, `Art/Audio/Clips/`). They are now Kokoro output (Apache-2.0, so redistributable), but they stay ignored until the user decides to commit them. Never commit anything rendered with macOS `say`, which is personal-use only.
  - Baked character assets (`Veyra/Assets/Vista/Cast/Resources/People/*.asset`, up to 345 MB each).
  - Builds (`*.app`), Unity `Library/`, `.engine/` toolchains, `Art/Audio/.tools/`, or review captures and videos.
  - `.gitignore` encodes all of this. Check `git status` before `git add -A`.
- A fresh clone has to regenerate the ignored files: run `Art/Actors/rebuild.sh` for the characters and `Art/Audio/bake_voices.sh` for the voices.

## Layout
- `Veyra/`: the live Unity project.
  - `Assets/Vista/`: game code. It holds `Story.cs` (missions), `Departure.cs` (flow and scenes), `Script.cs` (all dialogue as `Line(id, who, text)`), `Interface.cs`, `Voice.cs` and `IntroCheck.cs` (the automated playthrough).
  - `Assets/Vista/Combat/`: weapons, enemies and the HUD.
  - `Assets/Vista/Cast/`: the people.
  - `Assets/Environment/`: the Airlock07 prefab.
  - `Assets/Editor/`: build entry points (`Observatory.IntroBuild`), the voice bake and the cast import.
- `Art/`: generators and pipelines.
  - `Art/Actors`: characters (see its README).
  - `Art/Audio`: voices and music.
  - `Art/Environment`: the Airlock07 generator.
  - `Art/Labs`: sandbox Unity projects. Only their scripts are tracked.
- `Coordination/`: agent briefs and the running status log (`ENV_STATUS.md`). Append a dated entry after each meaningful change.
- `.engine/`: local Unity editor and Python environments (ignored), plus small helper scripts (tracked).
- Root `*.gd`, `project.godot`: the original Godot prototype. They are legacy and unused.

## Build and test
```bash
# Build the Mac player (it is placed at the project root):
DEPARTURE_OUTPUT='../Last Departure - Chapter One.app' .engine/run-editor Observatory.IntroBuild
# Build, then run all 4 routes automatically (the first walks with collision). The log is Art/ChapterOne/Playthrough.log:
.engine/people-check 4      # PASS = "INTRO CHECK COMPLETE"
# Character unit tests:
.engine/music/bin/python Art/Actors/test_cast.py
```
- `.engine/run-editor` cannot run while the Veyra project is open in the Unity editor.
- macOS App Nap throttles an unfocused player. For unattended runs: `defaults write <bundle id> NSAppSleepDisabled -bool YES`.
- Performance budget: 60 fps at 1280×720 on M1.

## Conventions
- Missions are about people and choices, with no logic puzzles. Every spoken line is voiced. After changing `Script.cs`, rebake with `Art/Audio/bake_voices.sh` (Kokoro; add invented names to `Art/Audio/lexicon-extra.txt`), then realign lip sync with `.engine/sync/bin/python Art/Actors/align.py` and then `speech.py` (add new words to the glossary in `align.py`). A new actor needs an entry in `VoiceBake.Cast` with `Voice = "kokoro:<id>"`.
- Sound effects: our synthesised layer (`Combat/Synth.cs`) plus CC0 Kenney recordings in `Resources/Sfx`, blended by `Combat/Foley.cs`. Only add CC0 or our own audio.
- Theme: the far future of the Star Wars setting (see `STORY.md`), with blasters, energy bolts, heat venting and salvage-era tech. Weapons are blasters, not firearms, so there are no slides, shells or bullets.
- Assets are original or procedural, and there are no paid assets. Evoke the style but never copy film props, logos, characters, music or sounds.
- Character fidelity work is frozen as of 2026-12-16. Prioritise gameplay, bugs and playtest findings.
