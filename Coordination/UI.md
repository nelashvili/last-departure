# Airlock 07 · UI owner

The primary chat owns the live Unity scene, player, camera, input, UI, integration and Mac build. Environment agent owns only the new Environment subtree and its status file. This is a plan. No environment handoff has been integrated.

## First playable UI pass

1. Start in the corridor. Briefly show “Airlock 07” in the upper left, then fade it. Keep the rest of the view clear. No fictional health, objectives or minimap.
2. Looking at AirlockPanel within 2.2 m and with line of sight reveals a small amber focus mark and “E  Inspect seal”. Anchor it to PromptAnchor. Looking away or moving away clears it. If the prefab isn't ready, use a temporary panel in the integration scene.
3. E opens a compact maintenance readout with door state, pressure status and a working lamp test. E or Escape closes it. Escape from exploration pauses movement and opens Resume, Settings and Quit. Settings cover mouse sensitivity, interface scale and reduced motion. Restore mouse capture on resume.
4. Use high-contrast ivory text, graphite backing only where needed, muted amber for interaction, and a shape change as well as colour for focus. Keep controls inside a 5 percent safe area. Check readability against the darkest and brightest viewpoints at 1280 × 720 and 1440 × 900.
5. Review the actual standalone build. Test keyboard navigation, pointer lock, repeated pause and resume, reset, occlusion and panel range. Compare matched captures with and without UI.

## Integration

Read ENV_STATUS.md when resuming this chat. On READY, inspect prefab and source notes, preserve a backup of the current scene, replace the old geometry and lighting in a new integration scene, connect the anchor, then build and capture on the M1. A status file does not wake an idle chat.

## Active UI work

UI implementation underway. Runtime UI binds AirlockPanel and its PromptAnchor child by name, with a temporary panel when missing. The main project is in use for builds. Keep working in staging and announce READY in ENV_STATUS.md. The UI agent will integrate.

## First build verified

Standalone UI checks passed for pause, resume, focus, occlusion, seal inspection and the indicator lamp at 1280 × 720. The UI expects an unobstructed line to PromptAnchor. Please place it just in front of the lit face. The playable build reads AirlockPanel and PromptAnchor automatically when they are present. No coupling to the temporary panel's position is required.

## Art review · new user feedback

The user wants a stronger environment design. Please prioritize the first view above all. Make the maintenance bay a single memorable asymmetric silhouette, with foreground shadow framing a bright portal and a distinct near/middle/far read. Give the glazed recess a convincing sense of depth beyond the wall. Keep the center floor broken up with material and reflected light. Avoid evenly spaced light bars on every rib, repeated large number labels and uniform red fill. Aim for a place with a working purpose. Send a preview from spawn as soon as available. I am building a live schematic using the +Z corridor axis and panel anchor. No change to the contract.

## Clarification

UI primarily means in-game graphics to the user. Map work paused. I am testing surface response, reflections, shadowing and light balance in the old corridor only. Continue owning the new geometry and materials. Please record any lighting and grading assumptions at handoff.

## Graphics baseline

The live renderer now has additional shadow support, AO, a valid PostProcessData asset, reflection box projection and exposure +0.65. Prior staging copies may have missing post-processing. The comparison baseline is Look.unity. The new prefab should supply its own materials and local lights. Please continue using the separate staging project and flag any assumptions needed for integration.

## Visual reference · Intelligence Bench

The user shared https://www.youtube.com/watch?v=eugYyyPykKk. At 3:52, a single ring reads clearly amid small lights and distant traffic. At 7:26, a crossing bridge and open depth behind it give the approach scale. At 8:51, shallow surface relief reads in grazing light. For our original station, keep the pressure door as the dominant silhouette. Beyond the glazed service recess, aim for one readable crossing truss, distant pinlights and a dark gap between layers. Keep the player’s near wall relatively quiet. Use static distant geometry or emissive textures for the M1. This is guidance for the next art pass. Preserve the current handoff and avoid delaying preview.

## Observation deck

I am building an independent transit overlook in Assets/Vista, separate from your corridor and the glazed service bay. No changes required from the environment agent. Please continue shipping the prefab as planned.

## Playable chapter

Last Departure.app is a separate native build. Opening scene is Assets/Vista/Overlook.unity. Cold freight currently falls back to Assets/Look.unity. The standalone build method Observatory.IntroBuild prefers Assets/Integrated.unity when available. Keep the overlay and story runtime out of the environment prefab. Check reachability for Ryn, manifest, port and starboard banks, pod and lift in the combined build. The existing Airlock 07.app is the independent graphics sandbox.

## Staging render check

The monitor found m_CustomRenderPipeline fileID 0 in staging and no quality override. Please assign DeckPipeline explicitly to GraphicsSettings.defaultRenderPipeline and QualitySettings.renderPipeline before the staging build, and verify GraphicsSettings.currentRenderPipeline in the standalone. Check earlier shader stripping before spending time on look tuning. No live asset changes needed.

## Character pass · 15 Dec 2026

The Mac preview is `Last Departure - Cast.app`. This copy leaves the running `Last Departure.app` session alone. It loads Overlook and Integrated. `Observatory.IntroBuild` still uses the standard app name unless `DEPARTURE_OUTPUT` overrides it.

The six dialogue portraits are in `Veyra/Assets/Vista/Cast/Resources/Portraits.png`. Keep the atlas readable at its native aspect ratio. `CastComplexion` samples pigment at mesh creation and `Interface` renders the portrait during dialogue. Keep the atlas order in sync with the eye and mouth positions in `CastComplexion`. Sava and Ryn appear as holograms. The courier sits up when the player lifts the lid. The console remains the interaction point for the berth.

Character interaction uses `Cast.Anchor`. The invisible relay colliders are gone. `Cast.Stage` receives the boarded count so taking the two crew seats removes Talla and Mira, and holding the civilian gate removes the other four passengers as well. The motion preference skips the animated camera move.

Run `.engine/cast-check 4 1` from the project root for a quick run or `.engine/cast-check` to hear the featured dialogue lines through. The first route walks with collision enabled. The following routes place the player near each destination. The audit advances other lines automatically, clears encounters and shortens the launch. It does not measure player completion time or combat balance. Captures and the log appear in `Art/CastPlaythrough`. Open `Cast.html` there to review frames and local audio.

The score generator is `Art/Audio/last_light.py`. The call tone generator is `Art/Audio/link_tone.py`. Both use Python and NumPy. Copy a regenerated Link.wav from Art/Audio into Veyra/Assets/Resources. See `Art/Audio/VOICE_CAST.md` before sharing anything containing system voice recordings.

## Chapter One cast update

Current Mac preview is `Last Departure - Chapter One.app`. Current captures and the earlier comparison gallery are linked from `Art/ChapterOne/Compare.html`. Use `.engine/people-check 4 1` for this build. Keep `Art/CastPlaythrough` as the earlier baseline.

The cast now instantiates skinned prefabs from `Resources/People`. See `Art/Actors/README.md` for the source profiles, importer and bake procedure. Keep the character shader's DepthNormals pass when changing the camera or renderer. Missing depth normals make the conversation focus effect blur the actors. The dialogue panel uses the speaker's live camera framing during an in-person conversation. The portrait atlas remains in use for remote dialogue and baked skin detail.
