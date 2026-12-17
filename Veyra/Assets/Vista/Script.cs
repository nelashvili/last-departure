using System.Collections.Generic;

// All spoken / displayed dialogue for The Last Departure, as data.
// id prefix before the first '_' is the actor key used by the voice cast (VoiceBake):
//   sava, ivo, talla, ryn, courier, officer, kell, pa, merc, boarder  -> voiced
//   nar (narration / records / system text)                           -> not voiced
// `who` is the on-screen speaker label.
public readonly struct Line {
    public readonly string id, who, text;
    public Line(string id, string who, string text) { this.id = id; this.who = who; this.text = text; }
    public string actor => id.Substring(0, id.IndexOf('_') < 0 ? id.Length : id.IndexOf('_'));
}

public static partial class Script {
    static Dictionary<string, Line> map;
    public static Line Get(string id) {
        if (map == null) { map = new Dictionary<string, Line>(); foreach (var l in All) map[l.id] = l; }
        return map.TryGetValue(id, out var line) ? line : new Line(id, "MISSING", id);
    }
    public static bool Has(string id) { Get(id); return map.ContainsKey(id); }

    public static readonly Line[] All = {
        // ---- combat barks (used by Assets/Vista/Combat) ----
        new Line("merc_contact1", "RECOVERY TEAM", "Contact! Freelancer on the deck!"),
        new Line("merc_contact2", "RECOVERY TEAM", "There. By the bay. Light them up."),
        new Line("merc_flank",    "RECOVERY TEAM", "Moving left. Keep their head down."),
        new Line("merc_hit",      "RECOVERY TEAM", "I'm hit!"),
        new Line("merc_down",     "RECOVERY TEAM", "Man down! Man down!"),
        new Line("merc_last",     "RECOVERY TEAM", "Sava didn't pay us enough for this."),
        new Line("boarder_contact1", "BOARDER", "Civilian with a weapon. Engage."),
        new Line("boarder_contact2", "BOARDER", "Hostile at the concourse. Suppress."),
        new Line("boarder_push",  "BOARDER", "Advance. Advance."),
        new Line("boarder_down",  "BOARDER", "Unit down."),
        // ================= M1  THREE THOUSAND =================
        new Line("sava_open", "SAVA   /   PRIVATE", "Three thousand credits. Before you say anything, yes, it was two yesterday. Today I had to buy your ship out of a marshal's auction. You can thank me when you've got the money."),
        new Line("sava_receipt", "SAVA", "You kept the original receipt? Clever. Two thousand, then. Keep that little victory between us. I have a job that could wipe the whole balance."),
        new Line("sava_walk", "SAVA", "I remember the last time you walked away. Six months in a bunk above a coolant pump. Sit with that memory a moment. Now listen."),
        new Line("sava_work", "SAVA", "Work it off? You'd die of old age first. There's a faster way out."),
        new Line("sava_job", "SAVA", "A transport came through the ring broadcasting a Republic call sign. Yes, that Republic. Half the station wants a souvenir. My buyer wants one cold freight pod. Bring it back sealed and the Morrow is yours again."),
        new Line("sava_inside", "SAVA", "Why sealed? Because broken seals lower the price. If you hear knocking, it's the coolant settling. I need you to understand that before you go down there."),
        new Line("sava_deal", "SAVA", "Good. No manifest, no registered berth. Ask around the concourse. Someone saw it arrive. Someone always does."),
        new Line("sava_later", "SAVA", "You have my terms. Find the transport. Get me the pod. You can ask your questions when your ship belongs to you again."),
        new Line("sava_silent", "SAVA", "The line is open. Someone is breathing on the other end. Then the connection dies."),
        // ================= M2  SOMEBODY SAW IT =================
        new Line("ivo_open", "IVO   /   SALVAGE", "Piece of an old order's compass. Still points home, wherever you are. Don't ask me which order. My grandmother said they could hear a lie through a wall. I make a living hoping she was wrong."),
        new Line("ivo_truth", "IVO", "Ha. You've got eyes. I cut that off a refrigeration unit this morning. You're the first customer who wanted the truth, so here's some for free."),
        new Line("ivo_strip", "IVO", "That old tub? It had a row of cold pods strapped under the keel. I stripped a service tag off one before the tow crew waved me off."),
        new Line("ivo_tag", "IVO", "Take the tag. It opens the service lift on the far wall. And friend, a woman with a medical badge was asking about the very same ship. She didn't haggle. People who don't haggle scare me."),
        new Line("ivo_again", "IVO", "The tag works on the service lift. If anyone asks, you found it in a drain."),
        new Line("talla_open", "TALLA   /   PILOT", "The station sold us two seats and then counted my little girl as cargo. She's eight. I used to fly tugs through this ring, and now I can't even get my family across it."),
        new Line("talla_crew", "TALLA", "You have room on the Morrow? Then I'll tell you something I didn't tell the inspectors."),
        new Line("talla_tow", "TALLA", "You want the tow number? Fine. The pilot of the quarantine tug was my old wingmate."),
        new Line("talla_seen", "TALLA", "Tow nineteen. They made him switch his beacon off halfway through docking. Right before he did, something tapped the distress rhythm on his hull. Three slow. Two fast. Three slow. Something in that freight is alive."),
        new Line("talla_again", "TALLA", "Tow nineteen, cold freight deck seven. My daughter is still watching for the blue light on the tug."),
        new Line("nar_board", "ARRIVALS   /   LOCAL COPY", "Arrival 19. Unregistered hull under quarantine tow. Cold cargo routed to deck seven. Customs seal 641. A second entry has been deleted, but its weight is still in the total."),
        new Line("nar_board_again", "ARRIVALS", "Arrival 19. Deck seven. Customs seal 641."),
        new Line("nar_twoleads", "JOB LOG", "Two ways down to deck seven: the customs checkpoint, or the service lift across the lounge."),
        new Line("nar_notyet_gate", "PORT CONTROL", "Deck seven is sealed to the public. Find out where the transport went first. The salvage dealer, the pilot by the window and the arrivals board are good places to start."),
        // ================= M3  THE WAY DOWN =================
        new Line("officer_open", "CUSTOMS   /   WATCH OFFICER", "Quarantine deck is closed. If you want through, tell me why. And don't say the broker sent you. She's tried that twice today."),
        new Line("officer_seal", "WATCH OFFICER", "Seal 641, medical transfer. That matches what I've got. Fine. Your name goes against it. If this goes wrong, it's your licence, not mine."),
        new Line("officer_crew", "WATCH OFFICER", "A crew list with a pilot and a child on it? You're either a saint or a smuggler. Go on. Take the lift before I change my mind."),
        new Line("officer_bribe", "WATCH OFFICER", "I didn't see anything. Neither did you. Lift's on your left."),
        new Line("officer_no", "WATCH OFFICER", "Then you're not going down. Try the maintenance crews. They're less fussy than me."),
        new Line("kell_ambush", "KELL   /   OPEN CHANNEL", "Sava's little errand runner. She hired two crews for one pod, friend. Only one of us is going down that lift."),
        new Line("kell_retreat", "KELL", "Not bad. Keep the lift. I'll see you on the deck. Bring the pod to me and I might let you leave with your teeth."),
        new Line("nar_lift", "LIFT   /   DECK 07", "The gate closes behind you. A voice on the service band is reading numbers in a steady rhythm. Halfway down, you realise she's counting breaths."),
        // ================= M4  COLD FREIGHT =================
        new Line("ryn_first", "RYN VALE   /   MEDICAL", "Who sent you? I can see your boots through the relay camera. I've spent two hours keeping someone alive inside one of those containers. Step away from the pod controls."),
        new Line("ryn_sava", "RYN VALE", "Sava. Of course. She bought the medical channel ten minutes after we docked. I wondered why nobody was answering."),
        new Line("ryn_secret", "RYN VALE", "Keep your secrets. I'm on the wrong side of a pressure door with a bag of emergency supplies. You're on the right side with two working hands."),
        new Line("ryn_contract", "RYN VALE", "Your contract. Right. Then let me tell you what's in your contract."),
        new Line("ryn_brief", "RYN VALE", "A courier came aboard under a false name. Their archive holds the names of everyone who used the evacuation corridor last winter. Families. Defectors. People who paid to disappear. Check the freight ledger. Tell me which pod is still drawing power."),
        new Line("nar_ledger", "FREIGHT LEDGER", "Three pods still connected. K-12, cold, zero draw. B-04, ballast heater. K-17, medical, drawing six units at idle. Last hull contact: three slow, two fast, three slow."),
        new Line("ryn_k17", "RYN VALE", "K-17. That's our courier. It's at the far end, by the pressure door. Get there and I'll talk you through the seal."),
        new Line("pa_attack", "STATION ALERT", "Attention all decks. Unidentified cruiser inside the outer ring. Bulkheads closing. Civilian traffic, shelter in place."),
        new Line("ryn_blackout", "RYN VALE", "The lights. That's the grid, not the cruiser. Someone cut deck seven on purpose. Watch the lift, I'm hearing boots on the shaft."),
        new Line("kell_deck", "KELL   /   OPEN CHANNEL", "Recovery team, deck seven. Pod first, witnesses second. Freelancer's yours if they want to be brave."),
        new Line("ryn_wave1", "RYN VALE", "That's Sava's recovery team. They're not here to sign anything. Stay behind the ribs and keep moving."),
        new Line("ryn_clear1", "RYN VALE", "Quiet. For now. There's a riot gun in the bay locker, the maintenance crews keep it for vermin. Take it. Then get to K-17."),
        new Line("nar_locker", "BAY LOCKER", "A scuffed riot scatter-blaster in a foam cradle, its power cell half charged, and a maintenance note: for vermin only. Someone has drawn a small crooked smile next to it."),
        new Line("ryn_pod", "RYN VALE", "I'm patching into the pod from my side. The latch needs ninety seconds of cutting and I can't stop once I start. Hold this deck for me."),
        new Line("kell_wave2", "KELL", "Ninety seconds? I can count too, medic. Everybody in. Pull the pod off its rails if you have to."),
        new Line("ryn_hold", "RYN VALE", "Halfway there. Whatever you're doing, keep doing it."),
        new Line("kell_down", "KELL", "You don't even know what you're protecting. Ask Sava. Ask her who else she sold."),
        new Line("ryn_clear2", "RYN VALE", "The seal's open. I can see a hand. Get the lid up before the frost takes them."),
        // ================= M5  K-17 =================
        new Line("nar_pod", "K-17   /   INTERNAL MIC", "The latch gives. A hand catches your wrist. The courier is awake. Under the frost on their sleeve you recognise the yellow impound stamp Sava put on your ship."),
        new Line("courier_plea", "THE COURIER", "She owns my debt too. Told me to carry a list through the blockade. When I saw what it was, I hid in the only berth they weren't scanning. If you hand me over, they'll have the key and the names."),
        new Line("ryn_both", "RYN VALE", "I can get the courier onto your ship. Keeping the archive gives us evidence. It also gives them a reason to chase us for the rest of our lives."),
        new Line("ryn_erase", "RYN VALE", "Erase the archive and the names are safe. But it's also the only proof that the people we lost made it through. Some of those families have been waiting years for an answer."),
        new Line("nar_verdict", "K-17   /   DECISION", "Sava breaks into the channel. The lien on the Morrow is ready to clear. Ryn has a stretcher at the service hatch. The courier holds out the archive."),
        new Line("ryn_v0", "RYN VALE", "I've got them. Send the lift back up. I'll meet you at the Morrow. Leave the medical channel open. I don't want to lose your voice in the blackout."),
        new Line("ryn_v1", "RYN VALE", "You got your prize. I'll stay with the patient until the rescue team arrives. Go. Every minute you're here puts the archive closer to that cruiser."),
        new Line("sava_v2", "SAVA", "Transfer confirmed. Your lien is gone. The courier signed the same contract you did. Remember that before you decide who to blame."),
        new Line("ryn_v3", "RYN VALE", "The names are gone. I hope someone remembers them. I've put the courier on a relief shuttle under a new number. Get yourself out."),
        new Line("nar_return", "CARGO LIFT", "A low vibration travels up the wall. Through the mesh you see someone on the level below. The lift drops past them. For a second they seem to be standing on empty air."),
        // ================= M6  LOCKDOWN =================
        new Line("pa_lockdown", "STATION ALERT", "Concourse is under military control. Remain where you are. Armed civilians will be treated as hostile."),
        new Line("talla_radio", "TALLA   /   OPEN CHANNEL", "Freelancer, it's Talla. Grey armour came through customs. They're checking faces against a list. Get to your ship. Please, don't leave us here."),
        new Line("boarder_lead", "BOARDER LEAD", "Concourse secure. Find the courier's carrier. Lethal force authorised."),
        new Line("talla_clear", "TALLA", "They're down. You did that? The civilian gate is jammed. If you can hold the lounge while it cycles, six of us can reach your ship."),
        new Line("talla_helped", "TALLA", "You kept your word. Our crew permits are active, and there's room for four more if we drop the freight clamps. The gate needs thirty seconds to cycle."),
        new Line("talla_hold", "TALLA", "Gate's cycling. More of them on the customs side. Keep them off us."),
        new Line("talla_saved", "TALLA", "All six aboard. I flew this ring before they built the new towers. I know a line through the gap. Get us moving."),
        new Line("talla_seats", "TALLA", "We'll take our two seats. I wish I could tell the others why the gate won't open."),
        new Line("talla_left", "TALLA", "Then go. I'll find another way. I always have."),
        new Line("nar_beacon", "DISTRESS BAND", "A freighter has stopped dead beyond the glass. Its engines are still burning. A thin red line cuts through the exhaust. The traffic controller asks the pilot what he's seeing. Nobody answers."),
        new Line("talla_stories", "TALLA", "Do you see that? My little girl says it's like the stories. A hand that can hold a ship without touching it. Tell me it's a tractor tug. Please."),
        new Line("nar_ship_locked", "MORROW", "The Morrow. Your ship. Sava's ugly yellow impound seal covers the hatch. Someone has scratched a tally of unpaid docking fees into the paint."),
        // ---- Cantina: relics, refugees, intuition ----
        new Line("hawker_open", "HAWKER", "Relics! Genuine relics of the old orders. A Jedi's focusing shard, still warm from the hand. A Sith mask, half of one. Prices fair, history priceless."),
        new Line("hawker_real", "HAWKER", "Real? Friend, nobody's seen a Jedi in a thousand years. That makes every relic exactly as real as the next. Blue one's forty. It hums if you believe hard enough."),
        new Line("hawker_sold", "HAWKER", "Wise. Keep it close. They say the old knights could feel trouble coming before it arrived. Me, I just feel rent."),
        new Line("hawker_fake", "HAWKER", "Keep your voice down. Fine. Glass, mostly. Take the blue one and walk on, and we never had this talk. Funny thing. Some days it is warm."),
        new Line("hawker_bye", "HAWKER", "Your loss. History waits for no one. Except me. I'll be here."),
        new Line("hawker_after", "HAWKER", "Still warm? Told you. No refunds, either way."),
        new Line("refugee_open", "REFUGEE", "We came off Tessaly Reach. Three ships left the yards. Ours is the only one that docked. They're telling us to wait. Wait for what, nobody says."),
        new Line("refugee_war", "REFUGEE", "Nobody flies colours anymore. Cruisers with scraped hulls, boarders who don't say a word. Some say it's the Hegemony. Some say there's nobody left to blame."),
        new Line("elder_story", "ELDER", "And she'll tell you about the man on the hull at Tessaly, holding the cruiser off with his hand. Don't believe it. I was there. It was a power fault. But there was a dark transport on pad nine when we came in, no beacon at all."),
        new Line("refugee_help", "REFUGEE", "Water, if you have any. Thank you. If you're chasing that dark transport, it docked without a beacon, two hours before us. The old man saw it too."),
        new Line("refugee_later", "REFUGEE", "We're still here. Still waiting."),
        new Line("nar_omen", "CANTINA", "The back of your neck prickles. No sound, no shadow. Just a sudden certainty that you should not take the next step."),
        new Line("nar_omen_back", "CANTINA", "A cargo crate drops from the gantry and bursts on the deck where you would have been standing. Someone laughs nervously. Bad clamps, the barman says. Lucky you."),
        new Line("nar_omen_hit", "CANTINA", "A cargo crate drops from the gantry and clips your shoulder on the way down. It hurts, and it could have been worse. Bad clamps, the barman says. Lucky you."),
        // ---- Hangar Three (finale) ----
        new Line("nar_hangar_go", "MORROW   /   HANGAR THREE", "The Morrow is berthed in Hangar Three, two hundred metres down the access tunnel. The tower log shows armed boarders entering the hangar four minutes ago."),
        new Line("pa_hangar", "STATION ALERT", "Hangar Three. Pressure field unstable. All departures are suspended. Crews, remain with your vessels."),
        new Line("ryn_hangar", "RYN VALE", "I'm aboard the Morrow. The boarders are between you and the ramp. Use the containers, keep your head down. I'll start the engines."),
        new Line("boarder_hangar", "BOARDER LEAD", "Contact at the tunnel mouth. Hold the pads. Nobody leaves this hangar."),
        new Line("ryn_clamps", "RYN VALE", "That's the last of them. The docking clamps are still locked from the tower. There's a manual release on the dock console, left of the ramp."),
        new Line("dock_help", "DOCKHAND", "Don't shoot. Dock crew. My leg's caught under this crate. That shuttle on pad two is full of families, and they're waiting on a clearance that isn't coming."),
        new Line("dock_thanks", "DOCKHAND", "Thanks. Listen. Your clamps answer to the dock console. And the shuttle pilot means to launch blind. Somebody has to open the field for her, or she'll hit it."),
        new Line("dock_later", "DOCKHAND", "Go. I'm not going anywhere on this leg."),
        new Line("nar_console", "DOCK CONTROL   /   PAD ONE", "Clamps: locked. Pressure field: unstable. A second channel shows pad two. The civilian shuttle is cycling for launch with no clearance and no field window."),
        new Line("nar_lift", "PAD TWO", "The shuttle lifts on raw thrust, rocking in the smoke. The field ahead of it flickers. Five metres up, it stops. Not slowing. Stopped, as if the air had closed around it."),
        new Line("nar_stranger", "HANGAR THREE", "On the catwalk above the pad stands a figure in a dark coat. A line of red light hums in one hand, steady as a held breath. Nobody saw where it came from."),
        new Line("nar_stranger_still", "HANGAR THREE", "You keep still. The figure never looks at you. The red line dips, and the shuttle settles back onto its pad as gently as a set-down cup. Then the catwalk is empty."),
        new Line("nar_stranger_help", "HANGAR THREE", "You drag the dockhand into the lee of the ramp. When you look up, the shuttle is back on its pad with its engines cut, and the catwalk is empty. The dockhand keeps staring at the place where the light was."),
        new Line("nar_stranger_call", "HANGAR THREE", "You shout. The figure turns its head toward you, once. The red light goes out. Every lamp in the hangar stutters. When they steady, the shuttle is down, and the catwalk is empty."),
        new Line("nar_stranger_run", "HANGAR THREE", "You run. Behind you, metal groans, and something heavy settles back onto pad two. You don't look back until your boots hit the ramp."),
        new Line("boarder_panic", "BOARDER", "What was that? What was that! Fall back to the tunnel! Shoot anything that moves!"),
        new Line("ryn_ramp", "RYN VALE", "Clamps are off. I don't know what I just saw on the camera, and I'm not waiting for an encore. Get on the ramp."),
        new Line("dock_board", "DOCKHAND", "You've got room? Then I'm coming. I want to be very far from that catwalk."),
        new Line("nar_ramp", "MORROW   /   BOARDING RAMP", "Ryn is in the hatch, waving you up. Behind you, the shuttle on pad two sits silent under the smoke, its passengers pressed to the windows."),
        new Line("nar_depart", "MORROW   /   LAST DEPARTURE", "The tower has stopped responding. The clamps release one by one. Beyond the glass, the red line is gone, and so is the freighter."),
        new Line("nar_depart_alone", "MORROW   /   LAST DEPARTURE", "The departure slot is closing. You can still turn back for the civilians. Once you leave, the ring will be sealed."),
        // ================= M7  ENDING =================
        new Line("ryn_end", "RYN VALE", "The station's behind us. Sava didn't choose you by accident, you know. Somebody gave her your name. Who put you in touch with her?"),
        new Line("nar_end_alone", "OPEN CHANNEL", "The station falls away. The channel goes quiet. Then an old recording starts playing on the Morrow's receiver. It's your own voice, giving Sava the courier's name."),
        new Line("talla_end", "TALLA", "My girl's asleep against the bulkhead. She asked if the red line was a ghost. I told her ghosts don't stop freighters. I don't know what I believe anymore."),
        // ================= system =================
        new Line("nar_down", "DOWN", "Your vision tunnels. The deck is cold against your cheek. Somewhere, Ryn is shouting your name."),
        new Line("nar_pause", "PAUSED", "WASD move. Shift run. Mouse or left and right arrows look. Left mouse fire, right mouse aim. 1 and 2 switch weapons, Q holsters. E interacts. Tab opens the job log. R returns you to this deck's entrance."),
    };
}
