# Veyra Station cast

[Inspect the cast](../Ensemble/Review.html) · [Watch the dialogue](../Ensemble/Dialogue.mp4) · [Texture sheets and prompts](../Ensemble/Generation.md)

The Mac player includes seven principals, six resident models and four generated travelers. The casting room renders the actual Unity rigs at a fixed distance with holograms disabled. Select a speaker to compare game shots with their studio portrait. The animation frames and framing can differ. Keep the companion folders with the HTML.

## Generate a group

Run from the project root on this Mac. This example adds twelve candidates to the project, rebuilds the chapter player and refreshes the casting room.

```bash
Art/Actors/batch.sh port 12 936
```

The arguments are the prefix, total count and seed. Repeating the command preserves matching profiles. Increase the count with the same seed to extend a group. A different seed needs a new prefix. The current variants use `traveler 4 218`. The generator balances six resident families and varies build, age, facial contours, eyes, hair, pigment and clothing. Shared texture regions and silhouettes will recur.

Keep large groups as lightweight JSON files until you select the actors you need. Each prefab under Unity Resources adds to the player size. These commands generate profiles, pack two meshes outside Resources and bake the selected pair. Omitting the IDs on the build command processes every profile. Run one build at a time. The default is two parallel export workers, configurable with `--jobs 1` through `--jobs 4`.

```bash
py=.engine/music/bin/python
"$py" Art/Actors/cast.py generate --prefix harbor --count 500 --seed 880
"$py" Art/Actors/cast.py build --pack-only harbor_004 harbor_011
"$py" Art/Actors/cast.py build harbor_004 harbor_011
DEPARTURE_OUTPUT='../Last Departure - Chapter One.app' .engine/run-editor Observatory.IntroBuild
"$py" Art/Actors/preview.py
```

Variants live in `Art/Actors/variants`. Source and bake hashes live in `.engine/humans/generation.json`. Use `build --force` to refresh cached models and prefabs. The preview uses the latest built player. To refresh the board from existing images use `preview.py --gallery-only`.

## Place a character

Generating profiles preserves the scene layout and named roles. In `Veyra/Assets/Vista/Cast/StationActor.cs`, the Crowd dictionary assigns a prefab ID to each station slot. Four current slots use generated travelers. To cast a new variant, change a slot value to its baked ID and rebuild the player. A new Persona ID can also load a matching prefab directly. Give a speaking role a short ID without underscores, map it to the prefab and use the role as the dialogue line prefix. Writing and recording new dialogue are separate steps.

## Long hair

[Step through the five turns](../Hair/Review.html) · [Play the comparison](../Hair/Comparison.mp4)

The bob uses five independently moving regions. The ponytails and braid each have a single chain. Each chain has five links, with shared skin weights between adjacent links. The solver follows the head after animation, including paused dialogue. The radius at the jaw and the rounded surface over the jacket approximate contact. Hair can still cross itself and the costume in extreme poses.

The converter in `longhair.py` fits continuous outer ribbons to the existing hair, using the profile's seed to vary width, wave and taper. The shader follows those ribbons and uses rest coordinates for the underlying cap. New profiles using these cuts inherit the same treatment. The braid uses its existing woven mesh. The shorter and pinned styles retain three lightweight guides.

To reproduce the right side, build the cast and the player, then run the following commands. The left side is the saved pre-change build. The camera moves between three angles and holds during the turns. These silent takes have 150 frames each at 30 fps. The projected effects on Sava and Ryn are disabled in both takes.

```bash
Art/Actors/hair-test.sh After
python3 Art/Actors/compare-hair.py
.engine/music/bin/python Art/Actors/test_cast.py
```

## Eyes and hairlines

[Inspect the six matched close-ups](../Gaze/Review.html) · [Download the comparison](../Gaze/Comparison.mp4) · [Compare all 17 portraits](../Gaze/Portraits.html)

Every model uses the same eye controls. The iris colour comes from the eyes field of its profile. The converter fits a rounded front surface to the eyes, then samples each eyelid to grow tapered upper and lower lashes. Blink and squint offsets also move the lashes. The eye shader draws the iris, pupil, and corneal highlights in local coordinates. The socket shadow follows the eyelids.

The hairline pass reads the source PNG alpha with FFmpeg, estimates where the visible cut meets the forehead, and adds shorter wisps and a soft contact shadow. It treats overhanging bangs and exposed roots separately. When adding an unfamiliar haircut, check both temples at quarter speed. Deep folds and overlapping hair cards can obscure the actual root surface.

To refresh the current side of the comparison using the rebuilt Mac player, run these commands. The left side retains the preceding facial animation build. Sava and Ryn are shown with their projection effects disabled. The camera, speech, and head turns are matched across each pair.

```bash
TAKE_SET=Gaze Art/Actors/screen-test.sh After
TAKE_SET=Gaze python3 Art/Actors/compare.py
```

## Motion and verification

[Frame-by-frame performance review](../Performance/Review.html) · [Matched video](../Performance/Comparison.mp4)

All 17 rigs have 34 blend shapes including 14 mouth poses. The converter subdivides the head surface, interpolates bone weights and expression offsets, then sculpts local relief. Damped guides respond to movement after the character pose is applied. Root weights pin the scalp. The safety limits reduce penetration on rapid turns. Long cuts have much more travel than short hair.

PocketSphinx 5.1.1 aligns the local script and recordings in two passes. Each line in `phones.json` lists words and their phonemes in hundredths of a second. The facial controls overlap transitions at 50 Hz. Interactive playback follows the audio playhead. Offline tests use the frame clock. Timings are estimates, particularly through intercom effects.

After editing a recording or script line, run these commands before rebuilding the player. The alignment environment uses Python 3.13, NumPy, PocketSphinx and FFmpeg. The full rebuild script installs Python dependencies. The game only needs the baked tracks.

```bash
.engine/sync/bin/python Art/Actors/align.py
.engine/music/bin/python Art/Actors/speech.py
.engine/music/bin/python Art/Actors/test_cast.py
```

Run `Art/Actors/screen-test.sh After` on a rebuilt player, then `python3 Art/Actors/compare.py` to combine the new takes with the preserved baseline. These use the same head turn, camera, timing, lighting and voice per pair. Sava and Ryn appear without hologram effects. The courier is excluded because the previous clip skipped words. The corrected recording uses the same Mac Aman voice at rate 150 with FFmpeg tempo 0.699, a 110 ms lead and loudness normalization. Keep the replacement WAV when regenerating other lines. Forcing a voice rebake will replace it.

After building, `Art/Actors/capture-cast.sh` checks four accelerated routes on Metal and regenerates six dialogue excerpts. Only the first route walks with collision enabled. The test logs speech timing and jaw and consonant peaks from the rendered rigs. FFmpeg adds the original recordings and selectable captions. Offscreen captures omit the HUD and do not measure interactive frame rates or speaker output.

## Source and build

The 13 base characters are generated locally with [Ara 3D Gen](https://github.com/olatunde85/3d-gen) 0.29.0 from MakeHuman data. The [asset notice](MakeHuman-LICENSE.txt) is copied from the source data bundle. The export omits motion clips. The personal-use macOS speech recordings have separate terms described in [the voice notes](../Audio/VOICE_CAST.md).

Unity builds from the saved meshes, materials and prefabs in `Veyra/Assets/Vista/Cast/Resources/People`. It does not require a model generator, Python or network access to run. Shared imported textures use content hashes. Named face and clothing atlases live alongside them in `Surfaces`. The original mesh cache under `.engine/humans` is build input only.

To change a character, edit `Art/Actors/profiles.py`. From the project root, run `Art/Actors/rebuild.sh` to export the profiles, rebuild the geometry cache and bake the Unity assets. The toolchain uses Node 20 or later, npm, Python 3, NumPy, FFmpeg and the local Unity editor. The first run downloads the generator and its model data. The bake replaces the generated assets, so put custom runtime details in `TradeDetails.cs` and custom material logic in `Person.shader` or `StationCastImport.cs`.

## Facial hair

[Compare Ivo in two builds](../BeardReview/Compare.html). The reference links are for visual development only. All the beard geometry is generated locally. In the Ivo and ref1 profiles, keep the source beard disabled to avoid two overlapping layers. The converter calls `groom.py` for these two characters. It samples the skin in millimetres relative to the eyes, attaches tapered strips, and interpolates the same bone weights and expression deltas as the underlying triangles. The Whiskers material uses UV0 for tone and distance along each strand. UV3.x carries the shadow mask for the underlying skin.

After changing the beard generator alone, run `.engine/music/bin/python Art/Actors/convert.py ivo ref1` then `.engine/run-editor StationCastImport.BakeBeards`. Run the chapter check above to capture the new conversation and resting pose in `Art/ChapterOne`.

## Ivo and Talla

[Review the two new sculpts](../FaceReview/Compare.html) and [texture production notes](../FaceReview/Generation.md). The original body, eyes, teeth, skeleton and expression targets carry forward onto the refined head. The converter runs `sculpt.py` before generating facial hair. It modifies the neutral face geometry in eye-relative millimetres, preserves the eyelid and mouth openings, and transforms normals using the local deformation gradient. The UV1 channel maps the complexion to the reshaped skin. The shader blends out that layer near the eyes and mouth and uses its luminance for small surface variations. The eyebrows are part of the new texture. Eye highlights and skin light response are shared across the cast.

For a local iteration with the GLBs already cached, run `.engine/music/bin/python Art/Actors/convert.py ivo talla`, then `.engine/run-editor StationCastImport.BakeLeads` and `.engine/people-check 4 1`. The game captures are in `Art/ChapterOne`. The two comparison galleries preserve separate milestones.

For a Mac without an active display, run `Art/Actors/check-metal.sh` after building. It uses the same player in batch mode, renders individual camera frames to a Metal render texture and samples the audio analysis tracks for mouth motion. These frames omit the HUD. The check does not verify audible output or represent interactive frame rates. Look for four completed outcomes in [the walk log](../Wardrobe/Walk/Playthrough.log).

## Workwear and acting

[Compare the characters](../Wardrobe/Review.html) and [watch the game camera preview](../Wardrobe/Dialogue.mp4). [The wardrobe atlas and generation prompt](../Wardrobe/Generation.md) belong together. The supplied comparison pairs earlier and revised captures. Their dialogue cameras and animation frames can differ.

The converter calls `workwear.py` for the entire cast. It builds a new surface from each torso profile, including a rolled collar and hem, and blends between the spine and neck bones. The radio, pockets, and zipper have local relief on that surface. The back uses a plain material. The existing sleeves stay on the rig. Talla has additional hair ribbons bound to her head and an earpiece fitted from the eye anchor.

The opening performances in `StationActor.cs` use extra squint, brow, and mouth shapes. They follow the audio playhead and the existing amplitude and vowel estimates. Revisit cue times if the line recordings change. `CastLife.cs` applies the head and body movements.

To regenerate the preview from the current player, run `Art/Actors/capture-dialogue.sh`. It needs FFmpeg and the original WAVs. The script captures 212 frames for Ivo and 237 for Talla, at 30 frames per second. It checks the four automated chapter outcomes and pairs the 1440 × 810 frames with the corresponding excerpts from the two original voice files. Sound playback in the normal player needs separate verification. The existing voice usage notes still apply.
