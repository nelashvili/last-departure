# The Last Departure · chapter 1 production plan (v2)

Owner: environment/rendering chat, extended to the game on the user's direct instruction (2026-12-15).
Status 2026-12-15 03:05: all seven missions, combat, voice, characters and weapon polish are in and the automated four-route test passes. Next step: a hand playtest and art fidelity (faces, skinning).
Goal: a finished, playable chapter with less puzzle solving and more missions, combat, voiced dialogue and choices.
Backup of the previous scripts: Art/Backups/Veyra_Vista_scripts_2026-12-15.tgz

## Pillars
- Missions are about people, choices and danger. No logic puzzles, quizzes or code-guessing. Reading a record gives you the answer directly.
- Combat is short and readable: a few firefights per chapter. Dialogue often offers a way to avoid a fight.
- Every spoken line is voiced. Most NPCs speak through relays and comms, so a radio filter suits synthetic voices.
- M1 budget: 60 fps or better at 1280×720. No paid assets. Everything is procedural or original.

## Missions
1. **Three Thousand** (lounge). Sava raises your debt. Negotiate, threaten or accept the job.
2. **Somebody Saw It** (lounge). Talk to Ivo (salvage) and Talla (stranded pilot), and read the arrivals board. Any two leads open the way down.
3. **The Way Down** (lounge). Choose one route:
   - Customs: talk your way through. Persuasion options depend on what you learned.
   - Bribe: costs 500 CR of debt.
   - Service lift: Kell's scavengers jump you there, so you fight.
4. **Cold Freight** (Airlock 07 deck). Ryn Vale answers on the medical relay. The freight ledger states plainly which pod is live (K-17). A cruiser hits the ring, the lights go out, and Sava's recovery team boards. Fight through the maintenance bay and pick up the scattergun from the cabinet. Then hold the deck while Ryn cuts K-17 open.
5. **K-17** (Airlock 07 deck). The courier wakes. Decide the fate of the courier and the archive.
6. **Lockdown** (lounge). Grey-armour boarders hold the concourse. Fight to the Morrow. Optionally defend Talla's group while the civilian gate cycles.
7. **Last Departure**. A cutscene: a red line in the smoke and a freighter held in midair. Then the launch and the ending summary.

## Systems and owners
- Story, missions, flow, scenes, integration and build: me, in Assets/Vista/Story.cs, Departure.cs, Script.cs and Assets/Integrated.unity.
- Weapons, enemies, health, encounters and combat HUD: combat subagent, in Assets/Vista/Combat/.
- Voice pipeline and cast: voice subagent, in Assets/Editor/VoiceBake.cs, Assets/Vista/Voice.cs and Assets/Resources/Voice/.
- Dialogue text is data in Assets/Vista/Script.cs, as `Line(id, who, text)`. The voice bake reads Script.All.
