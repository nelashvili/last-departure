# Environment agent brief · Airlock 07

Work in /Users/netanele/github/Jedi. Read Coordination/UI.md and UnityFinal.png first. You own environment art for a Unity 6000.3.30f1 URP walking demo on an 8-core M1 with 16 GB. The other agent owns the UI, controls, main scene, build and integration. Keep this story-free. Build original assets. No franchise characters, ripped assets or paid dependencies.

## Deliverable

Create a standalone, self-contained environment prefab at Veyra/Assets/Environment/Airlock07.prefab. Include its materials, textures, lights, colliders and source files. Use a staging Unity project outside the shared Veyra folder for import and testing. If you need the editor, locate Unity.app under .engine/UnityLocal. Copy your finished Environment folder and its .meta files back with stable GUIDs. Keep any raw art sources in Art/Environment. The workspace has no Git history. Do not replace the live scene or open it in another editor. Leave shared materials, scripts, project settings, packages, UI, launchers and builds untouched.

## Art direction

The current view repeats identical arches, blank panels and uniform lighting. Make one strong composition around a recessed pressure door. Break the corridor rhythm with a maintenance bay on one side and a glazed service recess on the other. Layer surfaces with broad painted panels, recessed seams, fasteners, restrained edge wear and readable hazard markings. Introduce a dark foreground, a cool pool of work light and warmer indirect light at the threshold. Ground cargo with contact shadows. Reserve the brightest highlights for actual fixtures. Avoid strong continuous red bands and floating labels. Use original or permissively licensed assets and record sources.

## Interface

Unity metres, Y up, floor at Y=0, forward +Z. Root identity. Spawn (0.55, 0.05, -4.8), camera height 1.61 m above player. Keep centre lane at least 2 m wide from Z=-8 to Z=14. Door near Z=15.5. Seal both ends with collision. No player, camera, overlay, global volume, audio listener or input bindings. Include a child named AirlockPanel at the accessible control surface, with a collider and empty child PromptAnchor just in front of it. UI agent handles interaction. Keep world text physically on objects.

## Working together

Use /Users/netanele/github/Jedi/Coordination/ENV_STATUS.md as your outbox. Read Coordination/UI.md before starting, before changing the interface and before delivery. Write STARTED with your approach, BLOCKED with the exact question if needed, PREVIEW with absolute screenshot paths, and READY with file list, setup notes, known issues and tests. Append updates with timestamps. Only edit your outbox and owned files. If your chat has a direct messaging tool and you know the UI chat ID, notify it when READY. Otherwise the file is the handoff. Do not assume the other chat has seen a file change.

## Verification

Capture an actual real-time view from spawn and a close-up. Test collision, door approach, rear wall and reset clearance. Aim for 30 fps or better at 1280 × 720 on M1. Record measured performance and method if possible, otherwise mark unmeasured. Do not present offline renders as gameplay. If the prefab cannot be built, deliver the source assets and exact blocker in your outbox.
