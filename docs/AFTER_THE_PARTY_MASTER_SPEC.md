# AFTER THE PARTY — Master game design & implementation specification
**Version 2.0 | Claude Code handoff | 11 December 2026**

## 0. Read first — non-negotiable instructions

You are implementing a playable original 3D first-person open-world survival-horror game, not a cinematic slideshow, website, or design mockup. Inspect the existing repository, current engine and tooling, dependency installation status, entry points, project conventions and build/run commands before editing. Keep the existing engine and repository; don't delete or restart the project, switch engines, or overwrite user assets. This document does not identify the engine or assert anything has already been implemented. Adapt paths and APIs to discovered conventions. Record actual repository findings and blockers in a development log.

The user will supply external cinematic videos, character/animal sheets and environmental references later. **Do not wait for them.** Build with visibly replaceable blockouts, temporary rigged models, original audio cues/subtitle cards and simple real-time staging. Preserve stable gameplay identities when changing art. Implement, launch, test and fix each playable milestone; do not merely return another plan. Prioritize the mansion vertical slice and ten-item SUV escape before world expansion. Keep all first-person gameplay first-person, even when cinematics use third-person/drone coverage.

Design authority: the latest 15-chapter narrative supersedes the older 10-chapter story and its old ending set. The original opening is immutable in event order, with updated chapter numbering and cinematic hooks. The earlier chat describes a downloadable 7,700-word design and ten items but its accessible text does not expose the exact item names or full attachment; the item list below is a proposed explicit implementation contract, not a claimed verbatim recovery. The visible updated story ends mid-sentence in Redemption; the cutscene timeline supplies the remaining ending summaries. Proposed triggers, branch predicates, asset paths and acceptance standards below convert that material into executable requirements. Do not present estimates as measured results.

## 1. Design pillars
- Luxury contrasted with sudden horror: lavish private tropical island is still fresh from last night's party.
- Survival → guilt → responsibility; Adrian made a mistake, and hidden investor decisions do not absolve him.
- FPP gameplay, cinematic story transitions, meaningful exploration and systemic activities.
- 8 km² land footprint approximately 4 × 2 km on average with an irregular coastline; ocean surrounds the island and playable coastal waters are additional.
- Target main campaign 12–16 hours (aim 15); full experience approximately 50 hours, targets only.
- Main objective evolves from escape alone to saving Marcus and establishing accountability.

## 2. Immutable original opening — verbatim source request
Original wording retained for reference (the later 8 km² clarification and updated chapters control implementation):

> in an open world game to have so many activities, the story is its an high class people partying island 3-4 km squire size , surrounded by sea, the story will be a millionaire scientist was doing some experiments with some bio chemicals from the antarktica, in his lab , he was working , he oppened a glass chemicals big conaines in that there were so many small glass chemicals , with warning be causious dengerous, and he picked one to use it by mistake when he was standing one small glass get dropped into his jacket pocket, and scene changes, he went to rooftop, and sat on his helicopter and fey from there, the next scene, he reached his pocket to put his phone inside, then he felt something when he tooked out , he saw and confused and shocked , then instently someone from the party called that bro we are waiting where are you, he told im just on my way will be there soon and cut the phone, then he tooked a breath tha its okay i bringed it by mistake ill keep it safe in my jacket pocket, and putted it inside, the scene changes, the drone shot, there are big hallipads and pools and big mantion, and there were rich people partying, he went there get welcomed there are so many girls in bickini and met his friends and did party in night , he was drinking beer with his best friend  on the table, then after talking he said his friend that he feels sleepy and he is going to sleep, he went but forget to take his jacket that he hanged on the chair, and he was drunk, he went inside room and just layed down , and when he woke up the scene changes , now the player is cntroling his charecter and and he checked he is not wearing his jacket he wispered where is my jacket, then he get up from the inside door locked their are some blood getting inside and dryed , then text showed and he wispered what happened, and then game and the game guide him to go t the security room, on the way he will get attacked by one zombie girl in bikini, witha small cut scene, whole game is fpp, and there is small make guide in the side, he followed the map guide and in security camera he will see his friend is sleeped on that chair while drinking beer and then some girls were wearing his jacket in their bikini and then one girl pushed the girl who was wearing that jacket and also jumped on her, then we see that small glass broke and the chemical gets on whole pool and ten they infected and after that they started biting others, ten after the cc tv he said shit, and the whole survival  thing started, and create a whole story how he got guns and he is in the middle of the island , he have to drive through the end of the island to get to helipad, he will have to find the cars and fix one of the for than he needs atleast  8-10 things that he have to find in mention by getting saved from zombies, and also i want game map size to increased to 8 km2 and also list so many things that we can put in the map

## 3. Opening cinematic — original expanded staging and dialogue
## 1. Game overview

| Feature | Description |
|--------|--------|
| Genre | Open-world, action, horror, survival |
| Perspective | First-person (FPP) |
| Map size | 8 km² |
| Environment | Luxury tropical private island |
| Main character | Millionaire biochemical scientist |
| Main objective | Survive and escape the island |
| Enemies | Zombies, mutated infected and hostile survivors |
| Vehicles | Supercars, SUVs, golf carts, motorcycles, boats |
| Time system | Dynamic day and night |
| Weather | Sunny, foggy, thunderstorms and heavy rain |
| Main story duration | Target of 12–16 hours |
| Full exploration | Target of 25–35 hours |
| Gameplay | Exploration, combat, crafting, driving, puzzles, stealth and survival |

The atmosphere should constantly contrast **extreme luxury with extreme horror**. Beautiful locations, expensive cars, neon lights, expensive clothing and abandoned parties are now surrounded by destruction, bloodstains and infected guests.

# 2. Complete opening cinematic



**Scene 1 — The laboratory**

A millionaire scientist, Dr. Adrian Carter, is conducting experiments using an unknown biological substance discovered beneath the Antarctic ice.

He opens a large refrigerated glass container holding multiple small sample vials. A warning label reads:

**EXTREME BIOLOGICAL HAZARD — HANDLE WITH CAUTION**

While removing one sample, another accidentally slips into his open jacket pocket. He doesn't notice.

---



**Scene 2 — The journey**

Adrian leaves the laboratory, walks onto the rooftop and boards his private helicopter.

During the flight, he reaches into his jacket to put away his phone and discovers the vial.

His expression changes. He immediately recognizes the danger.

His phone rings.

**Friend:** "Bro, where are you? Everyone's waiting!"

**Adrian:** "I'm on my way. I'll be there soon."

He ends the call, takes a deep breath and whispers:

"It's sealed. Just keep it safe. I'll deal with it tomorrow."

He puts it back into his jacket.

---



**Scene 3 — Welcome to paradise**

A cinematic drone shot reveals the enormous private island, expensive villas, multiple swimming pools, supercars, yachts and large helipads.

Adrian lands at the central mansion. His friends welcome him. Hundreds of wealthy guests are drinking, dancing, swimming and enjoying the party.

The music gets louder as the camera transitions from sunset to nighttime.

---



**Scene 4 — The forgotten jacket**

Adrian and his best friend, Marcus, are sitting beside the swimming pool, drinking beer and talking.

Adrian, now drunk, removes his jacket and hangs it on his chair.

After a while, he gets up.

**Adrian:** "Man, I'm exhausted. I'm going upstairs."

**Marcus:** "Already? The night's just getting started!"

Adrian laughs and walks away, forgetting his jacket. He enters his luxury bedroom, falls onto the bed and closes his eyes.

The screen fades to black.

---



**Scene 5 — The morning after**

Adrian wakes up with a headache. Everything is unusually silent.

The cinematic seamlessly transitions into first-person gameplay.

The player looks around the room and notices that the jacket is missing.

**Adrian:** "Where's my jacket?"

The bedroom door is locked from inside. Dried blood is visible underneath it.

**Adrian:** "What the hell happened last night?"

The first mission appears on the screen.

CHAPTER 01

# The Morning After

Find your way to the security room.

New objective added to minimap



Use later numbering: Chapter 1 is the no-gameplay opening; Chapter 2 begins at the bedroom after CS_007. Keep the cabinet warning, accidental vial drop while standing, phone-pocket discovery on helicopter, call, self-reassurance, drone reveal, party, beer with Marcus, forgotten jacket on chair, locked bedroom door/dried blood, first infected bikini guest, minimap-guided security room, CCTV sequence including the second woman jumping in after Elena, broken vial contaminating pool, attacks and Adrian's realization. No playable laboratory detour. No combat damage on Adrian's opening outfit.

## 4. Updated story — 15 chapters, latest narrative
# AFTER THE PARTY — Complete Game Story

**Genre:** Open-world survival horror, action, mystery and adventure
**Map:** An 8 km² luxury private island surrounded by the ocean
**Perspective:** First-person throughout gameplay, with cinematic cutscenes
**Target story length:** 12–16 hours, excluding optional exploration and side missions

I would build the story around three things: **survival, guilt and responsibility.** The main character should initially want nothing more than to escape, but as the story progresses, he realizes that escaping alone won't undo what he has done.

There should also be a bigger mystery that unfolds gradually. The player should not know everything about the infection after watching the CCTV footage.

## Main characters

| Character | Role in the story |
|--------|--------|
| Dr. Adrian Carter | Main playable character and millionaire scientist |
| Marcus | Adrian's best friend |
| Elena Ross | The party guest who wears Adrian's jacket |
| Isabelle Marin | A surviving party guest who becomes an ally |
| Victor Kell | Billionaire owner of the island |
| Dr. Maya Chen | Adrian's research partner |
| Lucas Reed | Head of island security |
| Captain Daniel | Emergency helicopter pilot |
| Dr. Kellerman | Scientist associated with the Antarctic research |

# ACT I — THE LAST PARTY

## Chapter 1: A Small Mistake

*Opening cinematic — no gameplay.*

The game begins inside Adrian's advanced biochemical research laboratory on the mainland.

His team recently discovered an unidentified biological substance preserved beneath the Antarctic ice. The substance exhibits unusual regenerative properties, and Adrian believes it could revolutionize medicine.

His research partner, Maya, has previously warned him that they don't fully understand its effects.

Adrian accidentally drops a small sample vial into his jacket pocket while working with the sample container.

He finishes his work, leaves the laboratory and boards his private helicopter from the rooftop.

During the flight, he discovers the vial in his pocket. Before he can decide what to do, Marcus calls him.

**Marcus:** "Bro, where are you? Everyone's waiting for you!"

**Adrian:** "I'm on my way. I'll be there soon."

Adrian examines the sealed vial.

**Adrian:** "It's sealed. It'll be fine."

He puts it back into his jacket.

This becomes the most consequential decision of his life.

The helicopter approaches the island. The camera reveals its enormous mansions, swimming pools, luxury villas, yachts, supercars and mountains.

Adrian arrives, meets his friends, drinks, dances and enjoys the party.

Late at night, while drinking beer with Marcus beside the swimming pool, he decides to go to sleep.

He leaves his jacket hanging on the chair.

The camera remains focused on the jacket for a few seconds after Adrian walks away.

Fade to black.

## Chapter 2: The Morning After

*Gameplay begins.*

Adrian wakes up at approximately 8 AM with a severe hangover.

There is no music, no conversation and no sound of people outside. Only the ceiling fan, distant ocean waves and an occasional strange noise.

His phone has several missed calls, but there is no network connection.

**Adrian:** "Where the hell is my jacket?"

He walks toward the bedroom door and notices dried blood underneath it.

The player unlocks the door and enters the mansion corridor.

Everything initially looks normal, except for overturned furniture, broken glasses, abandoned shoes and bloodstains.

Adrian hears a woman quietly crying in the hallway. She is wearing a bikini and sitting with her back toward him.

**Adrian:** "Hey... are you alright?"

She suddenly turns around and attacks him.

A short first-person struggle begins, introducing the player to combat. Adrian pushes her away and picks up a nearby decorative object to defend himself.

He is terrified and confused.

**First mission objectives:**

- Find a flashlight.
- Search the mansion.
- Reach the security room.
- Avoid or fight the infected.

At this stage, Adrian has no firearms, tactical clothing or survival equipment. He is still wearing his normal party clothes.

## Chapter 3: What Happened Last Night?

Adrian reaches the mansion's security control room and watches the CCTV recordings.

The footage shows Marcus asleep beside the table. A group of women discovers the abandoned jacket. Elena puts it on while laughing with her friends.

Another girl playfully pushes Elena into the pool and jumps in after her.

The vial breaks.

The CCTV recording continues. Guests begin behaving strangely. Someone collapses near the pool. Another guest becomes aggressive and attacks someone attempting to help.

Within a short period, the party descends into chaos.

The final recordings show guests running into the mansion, escaping in vehicles and fleeing toward other parts of the island.

Adrian pauses the footage.

He zooms in on his jacket floating in the pool.

**Adrian:** "No... no, no, no."

He understands that he caused the outbreak.

At that moment, the game's title appears.

ONE NIGHT CHANGED EVERYTHING

# AFTER THE

# PARTY

---

Day 01 — Ground Zero

# ACT II — ESCAPE THE MANSION

## Chapter 4: Armed and Alone

Adrian searches the security room and discovers a radio, a flashlight and an injured security guard lying behind a desk.

The guard is barely alive.

**Guard:** "Don't go outside... they're everywhere."

**Adrian:** "What about the helicopters?"

**Guard:** "North airfield... emergency evacuation..."

The guard loses consciousness.

Adrian finds a security access card and unlocks the mansion's weapons cabinet. He obtains a handgun with limited ammunition.

The player now learns shooting, reloading, melee combat, inventory management and healing.

Adrian makes his way to the mansion's helipad, hoping to escape using his private helicopter.

However, the helicopter has been damaged during the evacuation attempt, and his pilot is missing.

He checks the island map and discovers a larger emergency airfield at the opposite end of the island.

It is his best remaining chance of escape.

## Chapter 5: Ten Pieces of Freedom

Adrian enters the mansion's underground garage.

There are dozens of expensive sports cars, but many are damaged, inaccessible or unsuitable for the obstructed roads.

He discovers a black luxury SUV that can be repaired.

The player must explore different sections of the mansion estate to obtain everything required.

Every item introduces a different part of the mansion. The player encounters locked rooms, infected guests, dark basements, environmental puzzles and hidden supplies.

During this mission, Adrian also discovers an abandoned phone containing a message from Marcus.

*Adrian, if you're alive, I'm heading towards the casino.*

Once the SUV is repaired, Adrian starts the engine.

The noise attracts a group of zombies into the garage. The player must open the automatic gate, enter the vehicle and drive out.

The SUV crashes through scattered furniture and abandoned decorations before reaching the main road.

**The entire 8 km² open world is now unlocked.**

# ACT III — PARADISE IS DEAD

## Chapter 6: The Island of the Dead

For the first time, the player can freely explore the island.

The sun is shining, the ocean is beautiful and the palm trees are moving in the wind. Yet the streets are filled with abandoned supercars, emergency vehicles and infected people.

The contrast should be disturbing. This isn't a world that has been abandoned for years. It was alive only a few hours ago.

Adrian attempts to drive directly toward the northern airfield.

However, an emergency lockdown has closed the main security gates. A crash has also blocked the coastal highway.

While searching for another route, he receives a weak radio transmission.

**Marcus:** "Anyone receiving this? I'm inside the casino. Please... someone."

Adrian immediately recognizes his friend's voice.

**Adrian:** "Marcus! Stay where you are. I'm coming."

The player can choose to explore other locations before reaching the casino, but this is the next main story objective.

## Chapter 7: House Always Wins

Adrian arrives at the island's enormous luxury casino.

The electronic gambling machines are still operating. Music plays through the speakers. Money is scattered across the floors, and the casino's golden interiors are covered with signs of panic.

Marcus is hiding inside a locked VIP lounge.

To reach him, the player must explore the casino floor, restaurant, surveillance office, underground cash vault and staff corridors.

After restoring power to the VIP security doors, Adrian finally finds his friend.

**Marcus:** "You look like shit."

**Adrian:** "Have you seen yourself?"

For a brief moment, both laugh.

Marcus is injured but claims he was hurt while climbing through a broken window.

He also reveals that Victor, the island's owner, initiated the emergency lockdown from his private command centre.

Marcus joins Adrian as a companion.

He helps locate supplies, fights infected and talks to Adrian during their journeys.

The friendship between these two characters should become an important emotional part of the game.

## Chapter 8: The Survivors

While travelling through the residential district, Adrian and Marcus hear a distress signal coming from a luxury hotel.

A group of survivors has barricaded itself on an upper floor.

Among them are Isabelle, a party guest, a doctor, a mechanic and several resort employees.

They have limited food, medicine and electricity.

Adrian can help them establish a safe house.

The hotel becomes the player's first permanent base outside the mansion.

The safe house unlocks:

- Weapon and equipment upgrades.
- Vehicle repair and customization.
- Sleeping and saving the game.
- Storage and inventory management.
- Survivor trading.
- Additional side missions.
- Radio communications with other survivors.

The doctor tells Adrian that some infected are developing unusual physical changes.

They aren't simply becoming sick. Something is changing them.

Adrian realizes the island is becoming more dangerous with every passing hour.

# ACT IV — THE TRUTH BEHIND THE EXPERIMENT

## Chapter 9: The Billionaire's Secret

Adrian and Marcus travel to Victor Kell's private cliffside mansion to obtain the emergency lockdown authorization.

Unlike the abandoned buildings elsewhere on the island, Victor's mansion is still protected by automated security systems and has electricity.

After entering the mansion, Adrian finds evidence that Victor was one of the investors funding his Antarctic research.

He discovers secret financial records and communications between Victor and Dr. Kellerman.

The original research was intended to study cellular regeneration, but the investors had secretly authorized other experimental projects.

Adrian's sample came from one of those projects.

He was never given the complete information about what the substance was capable of.

Victor appears on a security monitor.

**Victor:** "You brought it here, Adrian. Whatever happens now is on you."

**Adrian:** "You knew what was inside those containers."

**Victor:** "And you still carried one into a party."

Victor disconnects.

Adrian discovers that Victor has already attempted to escape, leaving the other guests behind.

This revelation doesn't make Adrian innocent. He still made the decision to bring the vial to the island rather than report the mistake.

## Chapter 10: Restore the Island

To reach the airfield, Adrian must restore several critical island systems.

Each location becomes a substantial story mission rather than a simple collectible objective.

| Location | Main mission |
|--------|--------|
| Power station | Restore electricity to emergency infrastructure |
| Water treatment facility | Stop contaminated water from circulating through the island |
| Administration headquarters | Obtain emergency evacuation authorization |
| Communication tower | Establish contact with the mainland |
| Security checkpoint | Open the northern access road |

During these missions, the player travels through the industrial district, forests, shopping areas, underground tunnels and coastal roads.

Adrian finally establishes communication with Maya, his research partner.

**Maya:** "Adrian? Where are you? We've been trying to reach you since last night."

**Adrian:** "Maya... I took one of the samples."

A long silence follows.

**Maya:** "Tell me you're joking."

Adrian explains everything.

Maya tells him that authorities are preparing to quarantine the island. Unverified boats and aircraft will not be allowed to leave until an evacuation procedure is established.

There is still a possible escape window, but Adrian must reach the northern emergency airfield and cooperate with the rescue operation.

# ACT V — THE INFECTION EVOLVES

## Chapter 11: Don't Go Out at Night

*Day 02.*

As the second night begins, the infected start behaving differently.

The player encounters new mutations.

| Infected type | Behaviour |
|--------|--------|
| Common infected | Wander buildings and streets in groups |
| Runners | Chase the player at high speed |
| Armored infected | Former security guards wearing protective equipment |
| Crawlers | Hide underneath vehicles and furniture |
| Screamers | Attract surrounding infected |
| Drowned | Hide around pools, beaches and underwater locations |
| Stalkers | Hunt the player after dark |
| Brutes | Large mutations capable of breaking barricades |

Certain locations that were relatively safe during the day become extremely dangerous at night.

Marcus and Adrian temporarily take shelter in a forest lodge during a thunderstorm.

While searching for supplies, Adrian notices blood on Marcus's arm.

He asks Marcus to remove his bandage.

Underneath it is a bite mark.

**Adrian:** "You told me it was broken glass."

**Marcus:** "What was I supposed to tell you?"

**Adrian:** "How long?"

**Marcus:** "Since last night."

Adrian realizes that Marcus has somehow remained conscious and human much longer than the other infected.

His body appears to be reacting differently to the substance.

Marcus asks Adrian not to abandon him.

Adrian promises that he won't.

The objective changes. Adrian is no longer trying to escape only for himself. He now wants to save his best friend.

## Chapter 12: A Reason to Stay

Maya informs Adrian that a small research facility on the island contains archived information about the Antarctic samples.

The facility was built using funding from Victor and operated by Dr. Kellerman.

There may be information inside that could help Marcus.

Despite having the opportunity to continue towards the airfield, Adrian decides to turn back.

The pair travels through the mountains to the restricted research complex.

Inside, they discover abandoned laboratories, damaged containment chambers, emergency recordings and evidence of experiments that took place before the party.

Adrian discovers that several unusual infected variants already existed in controlled environments before the island outbreak.

This explains why some of the mutations have appeared so quickly.

The outbreak has allowed previously contained experimental creatures to escape, alongside the newly infected party guests.

Adrian retrieves the research records and contacts Maya.

She believes a prototype treatment stored at the facility might temporarily stabilize Marcus, although there is no guarantee it will cure him.

The player must explore the facility and retrieve it.

During the escape, the facility's emergency power fails, releasing a large mutated creature.

This becomes the game's first major boss fight.

After escaping, Adrian gives Marcus the fictional experimental treatment. His condition temporarily improves.

**Marcus:** "You could've just left me, you know."

**Adrian:** "I'm not losing you because of my mistake."

# ACT VI — THE FINAL JOURNEY

## Chapter 13: The Last Road

The security gates are now open.

Adrian and Marcus begin their final journey towards the northern airfield.

However, the road passes through the island's most dangerous regions:

1. **The abandoned security checkpoint**
   
   Crashed evacuation vehicles and infected security personnel.
2. **The mountain highway**
   
   Narrow cliffside roads, abandoned supercars and landslide debris.
3. **The underground tunnel**
   
   Darkness, damaged lighting and infected hiding between vehicles.
4. **The forest reserve**
   
   Dense vegetation, dangerous animals and mutated infected.
5. **The broken bridge**
   
   The player must find an alternative crossing.
6. **The northern airfield**
   
   The final destination and last chance of escape.

The SUV becomes damaged during the journey. Depending on its condition, the player may need to repair it or find another vehicle.

Eventually, Adrian receives a radio transmission from Captain Daniel, a surviving helicopter pilot.

**Daniel:** "I've got one aircraft that can still fly. But I can't get to the hangar. If you're coming, make it quick."

## Chapter 14: One Last Flight

Adrian and Marcus reach the northern airfield at sunset.

The area contains aircraft hangars, private jets, fuel stations, emergency vehicles, a control tower and multiple landing pads.

Hundreds of guests previously attempted to evacuate from here.

Now many of them are infected.

The player must complete the final set of objectives:

- Locate Captain Daniel inside the control tower.
- Restore emergency electrical power.
- Open the aircraft hangar.
- Recover the helicopter's emergency access equipment.
- Clear the evacuation area.
- Establish final communication with Maya.
- Survive until the helicopter is ready.

Adrian also discovers Victor hiding inside the airfield's underground emergency bunker.

Victor's earlier escape attempt failed.

Despite abandoning hundreds of people, he now begs Adrian to help him.

**Victor:** "Whatever happened, we can fix it. Just get me off this island."

**Adrian:** "That's what you said about the research."

The player can choose whether to rescue Victor and take him to face the authorities or leave him behind.

## Chapter 15: The Last Guest

*Final mission.*

As Captain Daniel prepares the helicopter, the airfield's emergency alarms activate.

The sound attracts infected from the surrounding areas.

Adrian and Marcus fight their way towards the landing pad.

Just as they approach the helicopter, Marcus collapses.

The experimental treatment is wearing off.

His breathing changes. His hands begin shaking. He struggles to remain conscious.

**Marcus:** "Adrian... I don't think I'm making it."

**Adrian:** "We're getting out of here. Both of us."

A massive mutated infected emerges from the airfield hangar, initiating the final boss encounter.

After defeating it, Adrian returns to Marcus.

The helicopter is ready, but Marcus has very little strength left.

The player now makes the final decision.

# ACT VII — THE ENDING

## Ending 1: Redemption — True ending

Unlocked by rescuing survivors, retrieving the complete research records and obtaining the prototype treatment.

Adrian refuses to abandon Marcus.

He carries him into the helicopter as the remaining infected approach the landing pad.

Captain Daniel takes off.

Adrian looks through the window at the island.

The mansion where he was partying two nights ago is burning. The luxury yachts are abandoned. Emergency lights are flashing along the coastline.

He contacts Maya.

**Adrian:** "I have the research. And I have someone who needs your help."

**Maya:** "We're ready for you. Follow the evacuation instructions."

Adrian looks at Marcus, who is unconscious but still breathing.

The helicopter disappears into the sunrise.

Several weeks later, a final cinematic shows Adrian sitting inside a secure medical research facility, cooperating with investigators.

He publicly accepts responsibility for his mistake.



Marcus receives care; his treatment is not presented as a guaranteed cure.

### Ending 2 — The Last Friend (CS_045)
Marcus sacrifices his chance to escape. Adrian leaves without him, and listens again to the opening phone call. Keep grief and friendship central.

### Ending 3 — Survival at Any Cost (CS_046)
Adrian escapes but suppresses his involvement. An unknown caller reveals someone knows what he did.

### Post-credit sting (CS_047)
Months later, a quarantined island CCTV reconnects and a mysterious figure moves in darkness; cut to black. The older Containment/It Wasn't an Accident endings are superseded as standalone endings by the updated timeline; use quarantine/background conspiracy as optional lore, not additional required IDs.

## 5. Island topology and district budgets
## Island districts

| District | Size | Main attractions |
|--------|--------|--------|
| Grand Mansion | 0.90 km² | Main party, pools, bedrooms, security |
| Millionaire Villas | 0.85 km² | Luxury houses, private garages |
| Entertainment District | 0.65 km² | Casino, clubs, cinema, restaurants |
| Golf Resort | 0.95 km² | Golf course, clubhouse, artificial lakes |
| Yacht Marina | 0.55 km² | Yachts, boats, underwater exploration |
| Service District | 0.65 km² | Workshops, generators, warehouses |
| Forest Reserve | 1.40 km² | Hiking trails, caves, wildlife |
| Beach Resort | 0.70 km² | Beach bars, water sports, cabanas |
| Coastal Roads & Cliffs | 0.70 km² | Scenic roads, tunnels, viewpoints |
| Northern Airfield | 0.65 km² | Helipad, hangars, control tower |
| **Total** | **8.00 km²** |  |


The starting mansion is central; north airfield is far opposite. Main spine road, coastal ring road, service roads, off-road/trails, bridge and tunnel connect districts. Put the casino and survivor hotel in entertainment/residential transition, Victor's mansion on cliff, equestrian grounds near golf, farm in service edge, research complex in restricted forest/mountains, checkpoint on northern corridor. Landmark visibility and signage plus map pins and route recalculation. Estate gates limit early play, open world unlock only upon completed SUV escape (CS_017), and northern checkpoint separately remains locked until required objectives. Quarantine makes far-ocean escape unavailable; communicate soft boundary via radio/markers and safe return, not unexplained instant death. Build navigable terrain at correct engine scale, stream/chunk with LOD, collision, road network, forest paths, water volumes, changing weather, interiors with functional doors, lighting and navigation. Do not count the ocean or vertical interiors toward 8 km² land. District allocations are target approximations; validate terrain coverage with debug map.

### Location inventory (recoverable prior list, plus proposed remaining slots)
## The grand mansion


|  |  |
|--------|--------|
| 1. Grand entrance lobby | 2. VIP bedrooms |
| 3. Presidential suite | 4. Swimming pools |
| 5. Infinity pool | 6. Underground garage |
| 7. Private cinema | 8. Bowling alley |
| 9. Gaming room | 10. Security room |
| 11. Rooftop helipad | 12. Wine cellar |
| 13. Gymnasium | 14. Spa and sauna |
| 15. Commercial kitchen | 16. Staff quarters |
| 17. Secret panic room | 18. Underground bunker |
| 19. Indoor aquarium | 20. Rooftop bar |

## Millionaire residential district


|  |  |
|--------|--------|
| 21. Beachfront villas | 22. Celebrity mansions |
| 23. Cliffside glass houses | 24. Private swimming pools |
| 25. Personal car collections | 26. Hidden safes |
| 27. Private gyms | 28. Tennis courts |
| 29. Basketball courts | 30. Guest houses |
| 31. Private gardens | 32. Underground shelters |

## Entertainment district


|  |  |
|--------|--------|
| 33. Large casino | 34. Nightclub |
| 35. Strip club | 36. Rooftop restaurant |
| 37. Shopping centre | 38. Arcade gaming centre |
| 39. Karaoke rooms | 40. Concert stage |
| 41. Movie theatre | 42. Luxury clothing stores |
| 43. Jewellery store | 44. Supermarket |
| 45. Pharmacy | 46. Hotel |
| 47. Fast-food restaurants | 48. Underground VIP club |

## Beaches and marina


|  |  |
|--------|--------|
| 49. Private beach | 50. Beach bar |
| 51. Yacht marina | 52. Luxury yachts |
| 53. Fishing docks | 54. Jet ski rental |
| 55. Scuba diving centre | 56. Underwater shipwreck |
| 57. Lifeguard towers | 58. Beach volleyball court |
| 59. Lighthouse | 60. Surfing centre |
| 61. Beachside bungalows | 62. Boat repair workshop |

## Forest and mountain district


|  |  |
|--------|--------|
| 63. Dense jungle | 64. Natural waterfalls |
| 65. Hidden caves | 66. Mountain viewpoints |
| 67. Camping sites | 68. Hunting lodge |
| 69. Watchtowers | 70. Wooden bridges |
| 71. Abandoned cabins | 72. Hiking trails |
| 73. Secret underground tunnels | 74. Natural lakes |
| 75. Zipline facility | 76. Off-road racing track |

## Service and industrial district

|  |  |
|--------|--------|
| 77. Power station | 78. Water treatment facility |
| 79. Fuel station | 80. Vehicle workshop |
| 81. Warehouses | 82. Staff accommodation |
| 83. Medical clinic | 84. Police and security outpost |
| 85. Communication tower | 86. Fire station |
| 87. Sewage tunnels | 88. Waste management facility |
| 89. Construction site | 90. Delivery vehicle depot |


| Sports and recreation | Airfield and infrastructure |
|---|---|
| 91. Golf course | 92. Golf clubhouse |
| 93. Equestrian stables | 94. Riding arena |
| 95. Obstacle course | 96. Farm and grazing fields |
| 97. Tennis centre | 98. Basketball court |
| 99. Fitness centre | 100. Swimming/diving centre |
| 101. Northern runway | 102. Emergency helipad |
| 103. Control tower | 104. Aircraft hangars |
| 105. Private jet apron | 106. Airfield security armoury |
| 107. Airfield fuel station | 108. Underground emergency bunker |
| 109. Northern security checkpoint | 110. Collapsed bridge / bypass |
Additional mission-critical locations: administration HQ, Victor's cliffside mansion and command centre, restricted lab/containment complex, animal sanctuary, hotel safe house. Do not pad the map with empty interiors; prioritize meaningful loot, objectives, route choice and environmental storytelling. These inventory categories can nest within the ten geographic districts, not add land.

## 6. Mission graph and state contract
The chapter pointer is not the sole progression source. Use persistent objective flags, prerequisites and stable IDs; never infer completion from video presence. Optional activities can overlap the main story. The following gates are required; all objective UI updates immediately and saves atomically.

| Chapter / mission ID | Playable objective sequence | Exit prerequisite / next |
|---|---|---|
| 1 M01 | new game → CS_001–006 | bedroom-ready |
| 2 M02 | CS_007 → stand, jacket line, blood inspect, unlock door, flashlight pickup, approach woman CS_008, melee/escape, security room | security console interact |
| 3 M03 | CCTV CS_009 and realization CS_010 | cctvSeen + titleShown |
| 4 M04 | interact guard CS_011; collect radio/card/key; unlock cabinet CS_012; train shooting/reload/heal; discover damaged helicopter CS_013 | weaponUnlocked and airfieldKnown |
| 5 M05 | inspect SUV CS_014; collect all 10 unique items, find Marcus phone CS_015; repair, crank CS_016; open powered garage gate under pursuit, drive out CS_017 | suvRepaired + estateExitCrossed |
| 6 M06 | CS_018; inspect closed checkpoint or crash; CS_019 radio | casinoMarked |
| 7 M07 | clear casino paths; restore VIP power, retrieve access; open VIP CS_020 | marcusJoined |
| 8 M08 | hotel distress signal, enter upper floor CS_021; secure access, provide supplies and restore power CS_022 | hotelSafehouseReady |
| 9 M09 | Victor estate, security puzzles, recover documents CS_023, monitor CS_024, retrieve lockdown credentials | authorizationFound |
| 10 M10 | power CS_025; water CS_026; admin authorization verification; tower CS_027 then CS_028; validate checkpoint access | powerOn + waterSafe + adminAuthorized + commsOnline + checkpointReady |
| 11 M11 | second night CS_029; reach lodge in storm; protect Marcus; inspect bandage CS_030 | marcusBiteKnown |
| 12 M12 | reach lab, records CS_031; collect prototype; containment failure CS_032; boss/escape; treatment CS_033 | labBossDefeated + treatmentGiven |
| 13 M13 | open gates CS_034; travel highway/tunnel/forest; bridge CS_035, find bypass; receive pilot signal CS_036 | alternativeRouteReached + airfieldApproach |
| 14 M14 | CS_037; control tower and rescue pilot CS_038; bunker CS_039 Victor decision; restore power, collect access equipment, open hangar, clear pad and contact Maya | pilotRescued + hangarOpen + padReady + victorDecisionSet |
| 15 M15 | alarms CS_040; fight waves; CS_041; CS_042; defeat final boss, return to Marcus CS_043; choose ending | endingCommitted once |
| Epilogue | exactly one of CS_044–046 then CS_047 | credits and completed save, optional pre-finale roam reload |

### Ten required SUV mission items (explicit proposed spec)
These are fictional game inventory objects, not real vehicle repair instructions. On inspecting the SUV create exactly ten checklist entries; one unique quest item ID each, collected in any order, no consumption by other systems. Use both interior and estate traversal. Set collection flags only when pickup succeeds; all ten mandatory; Marcus phone is separate and not an eleventh repair item.

| ID | Item | Pickup and challenge |
|---|---|---|
| SUV01 | SUV key fob | Security key cabinet, access card puzzle |
| SUV02 | Replacement battery | Maintenance workshop, dark corridor and flashlight |
| SUV03 | Fuel can | Estate generator shed, navigate infected yard |
| SUV04 | Spare wheel | Underground storage cage, find cage key |
| SUV05 | Jack | Garage service bay, avoid crawler under sports car |
| SUV06 | Lug toolkit | Mechanic locker, search tool shelves |
| SUV07 | Coolant container | Mansion utility room, open service door |
| SUV08 | Replacement fuse | Electrical maintenance panel, simple game circuit puzzle |
| SUV09 | Repair kit | Staff supply room, stealth past infected guests |
| SUV10 | Spare ignition module | Estate vehicle office, search locked desk after retrieving code |

At the SUV show 0–10 progress; all collected enables contextual repair. Abstract repair via animation/interact and one transaction, not a mechanical tutorial. Start engine CS_016 once. Spawn horde at authored safe locations, gate control remains reachable, give player control before driving; CS_017 only after driving across estate exit. If SUV destroyed before exit, checkpoint restore repaired SUV and reusable gate without losing collected items. Never trap the player behind a gate after load. After initial mission, vehicles can be found, repaired and replaced through generic systems.

## 7. Cutscene production and runtime contract
The previous 57-ID timeline is authoritative for ID and type. Count verified below: **36 external video slots (V), 21 real-time sequences (R), 57 total.** The nine opening video files retain the exact prior spelling. Other filenames are explicit proposed stable names. Never renumber. Every V must have a fallback and every R must be playable with temporary models. No video asset required for a successful end-to-end campaign.

| ID | Type | Name / content | Exact trigger | Resume state and consequence | Video file (relative to Cutscenes/) |
|---|---|---|---|---|---|
| CS_001 | V | The Experiment: lab sample accident sequence | new game confirmed | mainland lab staged; advance to CS_002 | Act_01_The_Last_Party/CS_001_The_Experiment.mp4 |
| CS_002 | V | Leaving the Laboratory: leaving laboratory | CS_001 committed | helicopter cabin staged; CS_003 | Act_01_The_Last_Party/CS_002_Leaving_The_Lab.mp4 |
| CS_003 | V | The Forgotten Sample: forgotten sample / Marcus call | CS_002 committed | vial remains in jacket; CS_004 | Act_01_The_Last_Party/CS_003_The_Forgotten_Sample.mp4 |
| CS_004 | V | Welcome to Paradise: drone island approach and arrival | CS_003 committed | mansion arrival; CS_005 | Act_01_The_Last_Party/CS_004_Welcome_To_Paradise.mp4 |
| CS_005 | V | The Party: sunset-to-night party montage | CS_004 committed | poolside chair; CS_006 | Act_01_The_Last_Party/CS_005_The_Party.mp4 |
| CS_006 | V | The Jacket: beer, forgotten jacket, bed | CS_005 committed | jacket at pool; bedroom morning; CS_007 | Act_01_The_Last_Party/CS_006_The_Jacket.mp4 |
| CS_007 | V | Waking Up: first-person wake, missing jacket | CS_006 committed | bedroom at 08:00, FPP facing locked door, clean party shirt, no weapons; M02 | Act_01_The_Last_Party/CS_007_Waking_Up.mp4 |
| CS_008 | R | The First Zombie: woman turns and struggles | enter authored hallway encounter volume after door opened | FPP beside decorative object, infected active, prompt push/melee; resume combat | — (real-time) |
| CS_009 | V | The CCTV Footage: CCTV recording pool contamination | interact powered CCTV in security room after first encounter | security console safe anchor; cctvSeen; CS_010 | Act_01_The_Last_Party/CS_009_CCTV_Footage.mp4 |
| CS_010 | V | The Realization: guilt and title/day 01 | CS_009 committed | security console; titleShown, find guard objective | Act_01_The_Last_Party/CS_010_The_Realization.mp4 |
| CS_011 | R | The Security Guard: injured guard directs to north | interact guard in office after CCTV | radio/card/key available; guard unconscious | — (real-time) |
| CS_012 | R | The First Gun: first handgun | cabinet unlocked using key/card and pickup interact | handgun acquired once with limited ammo; shooting tutorial | — (real-time) |
| CS_013 | V | No Escape: damaged helicopter impossible escape | reach mansion helipad after weapon tutorial or equivalent checkpoint | helipad facing garage route; airfieldKnown | Act_02_Escape_The_Mansion/CS_013_No_Escape.mp4 |
| CS_014 | R | The SUV: inspect repairable SUV | interact correct SUV after helipad discovery | garage driver's side; ten item checklist | — (real-time) |
| CS_015 | R | A Friend's Message: Marcus phone message | interact phone during M05 | same position; phone clue saved, casino hint not unlock | — (real-time) |
| CS_016 | R | Engine Started: engine starts and zombies hear | all ten acquired, repair action complete, crank interact | garage at gate control or driver's seat as staged; horde active; gate objective | — (real-time) |
| CS_017 | V | Breaking Free: breaking free aerial reveal | repaired SUV driven across estate exit volume | SUV road-side anchor outside gate, seated, drive enabled; island unlocked | Act_02_Escape_The_Mansion/CS_017_Breaking_Free.mp4 |
| CS_018 | V | Paradise Destroyed: destroyed island montage | CS_017 committed | same SUV road pose; checkpoint destination | Act_03_Paradise_Is_Dead/CS_018_Paradise_Destroyed.mp4 |
| CS_019 | R | Marcus Is Alive: Marcus radio alive | M06 following first blockade discovery and player safe to receive radio | nonblocking, preserve actual pose/vehicle; casino marked | — (real-time) |
| CS_020 | V | The Reunion: reunion VIP lounge | VIP power restored, door unlocked and entered | VIP lounge; Marcus companion active, injured arm concealed | Act_03_Paradise_Is_Dead/CS_020_The_Reunion.mp4 |
| CS_021 | V | Not Everyone Is Dead: hotel survivors introduction | respond to distress and reach upper-floor barricade | hotel meeting anchor; Isabelle/doctor/mechanic; supply objectives | Act_03_Paradise_Is_Dead/CS_021_Not_Everyone_Is_Dead.mp4 |
| CS_022 | V | A New Home: new safe house montage | hotel cleared, supplies delivered and hotel power restored | hotel base; trading, upgrades/storage/save active | Act_03_Paradise_Is_Dead/CS_022_A_New_Home.mp4 |
| CS_023 | V | Hidden Research: hidden research evidence | interact key archive in Victor mansion | archive desk; evidence flag; monitor objective | Act_04_The_Truth/CS_023_Hidden_Research.mp4 |
| CS_024 | V | The Confrontation: Victor confrontation | interact Victor security monitor after CS_023 | monitor anchor; lockdown authorization objective | Act_04_The_Truth/CS_024_The_Confrontation.mp4 |
| CS_025 | R | Power Restored: power restored | finish power station puzzle and activate emergency grid | station switch; powerOn | — (real-time) |
| CS_026 | R | Water Supply Secured: water supply secured | complete water facility isolation objectives | control console; waterSafe | — (real-time) |
| CS_027 | V | Contact with Maya: confession to Maya | comms online and contact interact, admin authorized | tower console; confessionMaya true | Act_04_The_Truth/CS_027_Contact_With_Maya.mp4 |
| CS_028 | V | Quarantine: quarantine montage | CS_027 committed | tower exit; quarantine acknowledged, checkpoint validation | Act_04_The_Truth/CS_028_Quarantine.mp4 |
| CS_029 | V | Something Has Changed: night mutations | all M10 prerequisites and scripted dusk of day 02, safe transition | route anchor at night; new infected spawns enabled | Act_05_Infection_Evolves/CS_029_Something_Has_Changed.mp4 |
| CS_030 | V | The Bite: Marcus bite reveal | enter lodge and speak to Marcus after night encounter | lodge safe anchor; marcusBiteKnown, lab marker | Act_05_Infection_Evolves/CS_030_The_Bite.mp4 |
| CS_031 | V | The Secret Facility: secret facility archives | retrieve key research file in lab | archive room; complete record objective and prototype available | Act_05_Infection_Evolves/CS_031_The_Secret_Facility.mp4 |
| CS_032 | R | Containment Failure: containment breaks | prototype pickup and exit approach activates failure | boss room safe entry; enemy active, combat controls | — (real-time) |
| CS_033 | V | Saving Marcus: saving Marcus | lab boss defeated, exit reached with prototype and interact Marcus | outside lab refuge; treatmentGiven, Marcus stable companion | Act_05_Infection_Evolves/CS_033_Saving_Marcus.mp4 |
| CS_034 | V | The Gates Open: gates open | all infrastructure flags and lab resolved, checkpoint interact | northern road entry, gate open; preserve vehicle if present | Act_06_Final_Journey/CS_034_The_Gates_Open.mp4 |
| CS_035 | R | The Broken Bridge: broken bridge | first approach to collapse during M13 | near overlook safe anchor; alternate route known | — (real-time) |
| CS_036 | R | The Pilot's Signal: pilot radio signal | alternate route reached in M13 | nonblocking actual player pose; airfield marked | — (real-time) |
| CS_037 | V | The Northern Airfield: airfield aerial | cross northern airfield approach boundary | airfield entry outside combat; control tower marked | Act_06_Final_Journey/CS_037_The_Northern_Airfield.mp4 |
| CS_038 | V | The Last Pilot: last pilot | clear tower route and interact Daniel | tower safe anchor; pilot rescued and travels to hangar | Act_06_Final_Journey/CS_038_The_Last_Pilot.mp4 |
| CS_039 | V | Victor's Last Chance: Victor bunker and choice | discover Victor in bunker during M14 | bunker safe anchor and interactive rescue/leave prompt, persist selected decision | Act_06_Final_Journey/CS_039_Victors_Last_Chance.mp4 |
| CS_040 | V | The Final Horde: final horde | all M14 prerequisites and evacuation prep interact | airfield cover anchor; timed/wave defense active | Act_06_Final_Journey/CS_040_The_Final_Horde.mp4 |
| CS_041 | V | Marcus Collapses: Marcus collapses | required defense waves cleared and reach pad with Marcus | Marcus immobile at pad; player nearby cover, no forced death | Act_06_Final_Journey/CS_041_Marcus_Collapses.mp4 |
| CS_042 | R | The Final Monster: final monster emerges | CS_041 committed | boss encounter entry; player armed, boss active | — (real-time) |
| CS_043 | V | The Final Decision: final decision | boss defeated and interact collapsed Marcus | safe final decision interface; ending choice committed once | Act_06_Final_Journey/CS_043_The_Final_Decision.mp4 |
| CS_044 | V | Redemption: Redemption | endingId=REDEMPTION | credits, no combat; Marcus evacuated with research | Act_07_Endings/CS_044_Redemption.mp4 |
| CS_045 | V | The Last Friend: Last Friend | endingId=LAST_FRIEND | credits; Marcus sacrifice, Adrian leaves | Act_07_Endings/CS_045_The_Last_Friend.mp4 |
| CS_046 | V | Survival at Any Cost: Survival at Any Cost | endingId=SURVIVAL | credits; concealment | Act_07_Endings/CS_046_Survival_At_Any_Cost.mp4 |
| CS_047 | V | Post-Credit Scene: post-credit camera | selected ending complete and credits completed/skipped | completed save, menu/replay/pre-finale roam | Act_07_Endings/CS_047_Post_Credit_Scene.mp4 |
| CS_048 | R | Rescuing the German Shepherd: rescue German Shepherd | optional unlock storage room and interact dog | storage doorway; dog rescued, feeding available | — (real-time) |
| CS_049 | R | The dog begins trusting Adrian: dog trusts Adrian | rescue and trust threshold met after feed/interactions | same safe interaction position; dog adoptable and naming prompt | — (real-time) |
| CS_050 | R | First encounter with infected dogs: infected dog pack | first encounter with pack in optional/night encounter zone | nonblocking alert if threatened; pack AI active | — (real-time) |
| CS_051 | V | Discovering the horse stables: horse stables | first optional equestrian club discovery when safe | stable entrance, horse rescue marked | Optional_Animal_Cutscenes/CS_051_Discovering_The_Horse_Stables.mp4 |
| CS_052 | R | Riding a horse for the first time: first ride | tamed healthy horse, mount interact | saddle FPP anchor, ride controls enabled | — (real-time) |
| CS_053 | R | Discovering an infected deer: infected deer | first safe discovery in golf/forest zone | actual pose or safe trail anchor; deer AI and evade prompt | — (real-time) |
| CS_054 | R | Encounter with the infected black stallion: infected black stallion | first rare forest encounter volume | safe trail anchor; stallion active, escape/avoid option | — (real-time) |
| CS_055 | R | Rescuing animals from the farm: farm animal rescue | secure farm and open enclosure/interact survivors | farm gate; rescued animals flagged | — (real-time) |
| CS_056 | V | Establishing the animal sanctuary: animal sanctuary | secured sanctuary plus resources and at least one rescued animal | sanctuary entrance; animals and services enabled | Optional_Animal_Cutscenes/CS_056_Establishing_The_Animal_Sanctuary.mp4 |
| CS_057 | R | Dog companion reunion at the safe house: dog reunion | adopted dog assigned to base and player returns/interacts | safehouse kennel; dog follows or rests per command | — (real-time) |


### Branch logic
- Store survivor rescue completion separately from hotel unlock; canonical Redemption eligibility = survivor rescue objective complete AND full research evidence collected AND treatment administered. CS_033 is mandatory temporary stabilization, but complete research can be an optional side objective in M12.
- CS_039 always presents an interactive choice after video/placeholder; rescue or leave Victor. Rescue means he accompanies the evacuation and faces authorities if applicable; never force his face into an ending video unless compatible. Use real-time insert/text consequence to reconcile choice.
- CS_043 evaluates eligibility from saved flags (not from cutscene watched status). Offer carry Marcus and disclose evidence only when eligible (Redemption); if missing records/survivors, compassionate route is The Last Friend, Marcus sacrifices himself; choose concealment/abandonment for Survival at Any Cost. Explain unavailable option without blocking finish; support returning to pre-finale save to finish prerequisites. Exact one ending flag, then CS_047 once. No fourth ending slot.
- Optional animal scenes never gate main story. Rescue/adoption/sanctuary are independent state, companions safe at base or in compatible vehicle slots. Normalize absent companion states across authored travel transitions; do not silently spawn a dog the player never adopted.

### Manifest and architecture (engine-neutral; map onto existing APIs)
Use one validated versioned data asset/JSON equivalent with 57 entries. Content data owns chapter, event trigger, predicates, priority, once policy, type, optional flag, asset path, subtitles, fallback staging, checkpoint key, start anchor, resume anchor, resume mode, state transition and next objective. Separate persistent orchestrator, mission controller, media adapter, real-time sequencer, subtitle/localization UI, input/time/audio ownership, checkpoint service and asset registry. The implementation must work without a video decoder installed by selecting fallback, never by disabling gameplay.

Example schema (illustrative, not an engine dependency):
```json
{
  "schemaVersion": 1,
  "id": "CS_009",
  "chapter": 3,
  "kind": "external_video",
  "trigger": "security_console.interact",
  "requires": ["M02.complete", "firstEncounterResolved"],
  "once": true,
  "optional": false,
  "asset": "Cutscenes/Act_01_The_Last_Party/CS_009_CCTV_Footage.mp4",
  "subtitles": "CS_009",
  "fallback": "cctv_multi_angle_storyboard",
  "startAnchor": "mansion.security.console",
  "resumeAnchor": "mansion.security.console",
  "resumeMode": "on_foot",
  "commit": ["cctvSeen"],
  "then": "CS_010"
}
```
Resolve media by manifest, not filesystem guessing; case-sensitive names. Validate uniqueness, references, type counts, trigger predicates, anchors and fallback availability. Real-time scenes have null video path; use animation/sequence registry. Each entry's trigger emits a request; director checks predicates/once and queues if encounter safety requires. Blocking mode snapshots world state, owns player input, pauses dangerous simulation or establishes safe staging, handles fade, playback and captions, then releases ownership in finally/cleanup even on errors. Radio CS_019 and CS_036 are nonblocking overlays; radio captions and audio never stop steering/aim. Optional CS_050/053/054 can stage brief alerts only if safe, otherwise nonblocking. Real-time encounters hand back control before required fighting. No scripted instant deaths. Graph should detect impossible prerequisites.

Fallback: missing, empty, corrupt, unsupported video or failed first-frame/playback timeout → log ID and error once; display title, original action synopsis and dialogue as timed caption cards over black or a simple staged real-time animatic/audio cues; player may skip; then apply identical state transition and anchors as full playback. For V scenes with decisions (039/043), always show actual game choice UI AFTER completion/skip/fallback, never bake selected outcome into replacement file. Intro fallback must convey all six beats, wake first-person and CCTV evidence without a video. R scenes with missing anims use camera-independent text/audio/object interaction; no placeholder locomotion required. Provide per-ID debug force-fallback and bounded timeout tests; do not crash, hang, or repeat attempts indefinitely.

Completion transaction: mark pending scene ID and pre-scene checkpoint; normal end/skip/fallback share single finish handler. Commit all story flags/objective changes and resume spawn atomically, set sceneCompleted, clear pending, commit checkpoint. On reload mid-scene load safe pre-scene state and restart or offer skip; completed scene never duplicates pickups, enemies, companions, gates or ending choices. If player dies during playable fight after scene, respawn from post-scene checkpoint (prior inventory/health snapshot) with fight reset, not video loop. Spawn anchors have validated nav/collision; preserve vehicle condition, seat, fuel, inventory, equipment, companion health/trust and active objectives; if anchor invalid use deterministic nearest safe authored anchor. Avoid teleporting for radio, pickups, optional encounters when not needed. Save branch choice immediately; saving/loading at prompts reopens pending choice with same eligibility. Save version and migration; autosave at checkpoints, manual save at safehouse and outside active combat; user settings persisted independently.

Skip: visible configurable key/button, hold-to-skip or confirmation to prevent accidental skip; skip all scenes including placeholder and R but not gameplay/tutorial objectives or decision UI. Fade cleanly and return correct controls. Pausing stops video/sequence and resumes same position; on focus loss avoid background audio. Subtitles independent of dialogue media, accessibility controls (volume, text size, contrast, motion reduction). Replay gallery unlocks completed scenes only; isolated presentation sandbox with no mutation of actual save, world, inventory, branch or unlock flags. Credits skip still plays/invites post-credit scene. NG starts fresh; post-story free roam use explicit pre-finale checkpoint copy with completed ending gallery preserved, not impossible simultaneous evacuation/island presence.

### Video delivery
Use 16:9, 30 fps, prefer 4K master and optimized 1080p MP4 H.264 runtime copy; test existing engine's supported decoder/codec and platform first. Use separate dialogue/music/ambience/SFX stems when possible; game subtitles localized independently. Character identities and architecture consistent throughout; use canonical landmark and camera anchor references, preserve wardrobe chronology, match gameplay direction/pose. 30–40 min estimated total footage across alternatives/optional scenes, not one run. No actual video files required yet. Store large binary assets according to repository existing practices; never commit nonexistent file placeholders as fake MP4s. Use clearly labeled placeholder metadata instead.

## 8. Complete asset roster (71 reference sheets, not 71 unique people)
| No. | Character sheet |
|--------|--------|
| 01 | Adrian Carter — clean party outfit |
| 02 | Adrian Carter — laboratory outfit |
| 03 | Adrian Carter — helicopter outfit with jacket |
| 04 | Adrian Carter — morning-after outfit |
| 05 | Adrian Carter — survival outfit |
| 06 | Marcus — clean party outfit |
| 07 | Marcus — injured survivor |
| 08 | Marcus — late-stage infection |
| 09 | Elena Ross — healthy pool guest |
| 10 | Elena Ross — infected variant |
| 11 | Isabelle Marin — hotel survivor |
| 12 | Victor Kell — island owner |
| 13 | Dr. Maya Chen — research partner |
| 14 | Lucas Reed — security chief |
| 15 | Captain Daniel — helicopter pilot |
| 16 | Dr. Kellerman — research scientist |

| No. | Character |
|--------|--------|
| 17 | Hotel doctor |
| 18 | Island mechanic |
| 19 | Mansion security guard |
| 20 | Male millionaire party guest |
| 21 | Female evening party guest |
| 22 | Female pool guest |
| 23 | Bartender |
| 24 | Nightclub DJ |
| 25 | Resort chef |
| 26 | Hotel housekeeper |
| 27 | Equestrian handler |
| 28 | Estate gardener |

| No. | Zombie type | Distinguishing feature |
|--------|--------|--------|
| 29 | Common male infected | Luxury party clothing |
| 30 | Common female infected | Evening dress |
| 31 | Pool-party infected | First hallway encounter |
| 32 | Armored infected | Security uniform |
| 33 | Runner | Athletic, fast-moving |
| 34 | Crawler | Ground-level movement |
| 35 | Screamer | Sound-based enemy |
| 36 | Drowned | Waterlogged appearance |
| 37 | Night stalker | Tall, lean mutation |
| 38 | Brute | Heavy muscular mutation |
| 39 | Laboratory boss | Escaped experimental creature |
| 40 | Airfield final boss | Largest elite mutation |

| No. | Animal | Purpose |
|--------|--------|--------|
| 41 | German Shepherd | Adoptable companion |
| 42 | Doberman | Security dog |
| 43 | Golden Retriever | Residential pet |
| 44 | Chestnut horse | Rideable animal |
| 45 | Black stallion | Rare rideable horse |
| 46 | Spotted deer stag | Island wildlife |
| 47 | Deer doe | Island wildlife |
| 48 | Domestic cat | Adoptable pet |
| 49 | Rabbit | Garden wildlife |
| 50 | Goat | Farm animal |
| 51 | Cow | Farm animal |
| 52 | Bull | Farm animal |
| 53 | Chicken | Farm animal |
| 54 | Duck | Artificial lakes |
| 55 | Peacock | Luxury estate gardens |
| 56 | Parrot | Island vegetation |
| 57 | Seagull | Coastal areas |
| 58 | Crow | Ambient wildlife |
| 59 | Rat | Underground areas |
| 60 | Tropical reef fish | Underwater ecosystem |
| 61 | Sea turtle | Marine ecosystem |
| 62 | Dolphin | Surrounding ocean |

| No. | Infected animal | Gameplay behaviour |
|--------|--------|--------|
| 63 | Infected German Shepherd | Aggressive pack enemy |
| 64 | Infected Doberman | Fast pursuit enemy |
| 65 | Infected horse | Charging enemy |
| 66 | Infected black stallion | Rare powerful encounter |
| 67 | Infected deer | Sudden antler charge |
| 68 | Infected cat | Indoor ambush enemy |
| 69 | Infected bull | Heavy charging enemy |
| 70 | Infected crow | Aerial disturbance |
| 71 | Infected rat | Underground enemy |

Adrian design: 37 years old, ~183 cm, lean athletic physique, olive-neutral complexion, angular oval face, hazel-brown eyes, dark wavy swept-back hair and short stubble. Clean formal white long-sleeved buttoned shirt with only top button open, charcoal tailored trousers, leather belt, brown Oxford shoes and silver left wristwatch. Laboratory version has appropriate lab clothes, helicopter version wears jacket, morning-after version lacks jacket, survival version modestly torn/bloodstained with chest and abdomen still covered. Maintain proportions and face across all versions. All guests are adults; clothing is appropriate to pool/party setting. Character references are design inputs, not generated models. German Shepherd: adult black-and-tan, recognizable saddle marking, upright ears, simple black removable security collar, consistent identity. 
Character pipeline: stable CharacterID → gameplay controller/stats/faction/AI → rig adapter → visuals/skins/anim sets; character asset registry maps sheet 01–71 to stable variants, missing model uses placeholder with approximate silhouette/scale. Keep colliders, sockets, nav, attach points (hands, dog/harness, saddle, vehicle/passenger seats) independent of meshes. Use one standalone sheet per subject/variant: human neutral A-pose front/side/back/three-quarter plus face/clothing details, animal natural standing front/side/rear/three-quarter/top-down and closeups, gray studio background, identical proportions; each environment has one dedicated sheet with aerial/drone, ground/low, front/side and relevant interior views. Asset substitution must not invalidate saves or animation bindings. No promises of automatic photorealistic image-to-3D; separate modeling, rigging, texture creation may be needed.

## 9. Animals, optional stories and behaviors
Healthy and infected populations coexist in separate habitat-based systems.

# 1. Normal animals

These animals were already living on the island before the outbreak.

| Animal | Location | Player interaction |
|--------|--------|--------|
| Dogs | Villas, streets, security offices | Rescue, feed, adopt |
| Horses | Equestrian club, grasslands | Ride, feed, tame |
| Deer | Golf course, forest, grasslands | Observe, photograph |
| Cats | Mansions, hotels, restaurants | Feed, rescue |
| Rabbits | Gardens, grasslands | Ambient wildlife |
| Goats | Island farm | Feed, observe |
| Cows | Island farm | Passive wildlife |
| Chickens | Farm, staff residential areas | Collect eggs |
| Ducks | Ponds, artificial lakes | Ambient wildlife |
| Peacocks | Luxury gardens | Ambient wildlife |
| Parrots | Trees, luxury estates | Ambient wildlife |
| Seagulls | Beaches, marina | Ambient wildlife |
| Fish | Lakes and ocean | Fishing |
| Sea turtles | Beaches, coral reefs | Underwater exploration |
| Dolphins | Surrounding ocean | Ambient wildlife |

# 2. Infected animals

Not every animal should become infected. Healthy and infected populations should coexist, making encounters unpredictable.



**Infected dog**

Fast, aggressive and capable of chasing the player in packs. Found around residential areas and security facilities.

---



**Infected horse**

Extremely fast and powerful. Charges towards players and can damage vehicles.

---



**Infected deer**

Appears unusually motionless until the player approaches. Charges using its antlers.

---



**Infected cat**

Small, quick and unpredictable. Hides underneath furniture and inside buildings.

---



**Infected bull**

A rare heavy enemy capable of damaging doors, barricades and vehicles.

---



**Infected birds**

Occasionally attack in groups and create distractions that attract other infected.

---



**Infected rats**

Found in sewage systems, underground garages, kitchens and maintenance tunnels.

# 3. Adoptable dog companion


During the mansion exploration, Adrian hears a dog barking from inside a locked storage room.

He discovers a healthy German Shepherd belonging to one of the security guards.

The player can rescue it, feed it and name it. It can become a permanent companion throughout the game.

Companion mechanics include detecting nearby zombies, discovering hidden loot, warning the player of danger, retrieving small objects, defending the player, riding inside vehicles and resting at safe houses.

The player can also issue commands such as *Follow, Stay, Search, Attack, Come Back* and *Hide*.

The dog should have its own health, hunger and trust system.

# 4. Horse riding


Add an exclusive equestrian club near the golf resort.

It should contain horse stables, riding grounds, obstacle courses, grazing fields, equipment storage, training arenas and forest riding trails.

Horses provide an alternative to vehicles. They don't require fuel and can access narrow forest trails where cars cannot travel.

Players can tame different horses, ride them, participate in time trials and customize their saddles.

# 5. Animal-related story missions

| Mission | Story |
|--------|--------|
| Man's Best Friend | Rescue the German Shepherd at the mansion. |
| The Last Stable | Rescue healthy horses trapped inside the equestrian club. |
| Silent Herd | Investigate infected deer wandering around the golf course. |
| A loyal friend | Find a dog refusing to leave its owner's house. |
| The Midnight Pack | Survive an encounter with infected dogs during a nighttime journey. |
| No Animal Left Behind | Rescue abandoned pets from the residential district. |
| The Broken Fence | Secure the island farm and protect its remaining animals. |
| The Black Stallion | Encounter a rare infected horse in the forest. |
| Something in the Water | Investigate unusual animal behaviour around an artificial lake. |
| Sanctuary | Establish a protected shelter for rescued animals. |

# 6. Dynamic animal behaviour

Animals should have their own AI systems rather than simply walking along predetermined paths.

- Deer flee when they hear gunshots.
- Dogs recognize familiar survivors.
- Horses become frightened by nearby zombies.
- Cats hide underneath furniture.
- Birds fly away when vehicles approach.
- Healthy animals avoid infected animals.
- Infected animals roam independently.
- Animals sleep, eat, drink and move around their habitats.
- Rescued animals can populate secured safe houses.


Tie optional missions to CS_048–057; allow early rescue dog before SUV escape without making animal care mandatory for main mission. Dog health/hunger/trust affect behavior, not main progress; feed/rest at base, companion can retreat when injured. Horse has stamina, fear, safe dismount and path recovery; no mandatory mount for final route. Healthy animals avoid danger and repopulate through habitat rules, not arbitrary hostile conversion. Infected animal AI variants have telegraphed charges/pursuit/ambush with dodge and escape counterplay. Marine life supports sightseeing/fishing; avoid forced shark encounters not in roster.

## 10. Core gameplay and activity systems
- First-person controller: walk/sprint/crouch/jump, step/ground detection, camera sensitivity/invert settings, interact prompt, flashlight, inventory and minimap waypoint. Interaction ray/volume must respect occlusion. FPP driving/riding/swimming with accessible fallback camera settings, no third-person protagonist gameplay.
- Survival: health, stamina, healing, food/water optional systems (no artificial mandatory chores for story), safehouse beds/rest, stash, crafting/repair abstractions, battery/flashlight, resource scarcity and difficulty options. Death/respawn checkpoint restores consistent world.
- Combat: believable virtual recoil, ammo/reload, melee push/dodge, stealth crouch and distraction, hit reactions, infected hearing/vision/alert, damage, armor, loot, limited ammo and noise attracting nearby infected. Weapons by progression: decorative object initially, kitchen knife, baseball bat, golf club, fire axe, crowbar; handgun security cabinet, shotgun outpost, SMG bodyguard quarters, hunting rifle lodge, fictional assault rifle airfield armoury, crossbow sports centre, machete gardening shed. Do not supply real-world weapon recipes.
- AI: common infected wander, runner rushes, armored resists, crawler ground movement, screamer alert, drowned water hazards, stalker night hunt, brute barricade damage; laboratory and airfield bosses telegraph phases and openings with fair checkpoint. AI navigation across interior doors/streamed zones, density budgets and off-screen simulation. Human companion follows/assists/scavenges, stays clear of shots, vehicle enter/exit, recover from stuck paths, contextual conversations; survivors can trade, request missions and defend base.
- Vehicles: playable black SUV first, then diverse original generic vehicles—supercar, sports coupe, sedan, luxury sedan, hatchback, convertible, pickup, off-road SUV, van, delivery truck, utility truck, ambulance, security patrol car, fire/rescue vehicle, service/fuel truck, bus, golf cart, ATV, dirt bike, motorcycle, scooter, speedboat, yacht, jet ski, fishing boat, rigid inflatable boat, rowboat, sailboat, private aircraft as scenery, emergency helicopter as finale, rideable horses. Shared controllers per class, keys/condition/fuel/collision/handling, accessible enter/exit, repair/upgrades, storage and seat assignment. No need for all models in vertical slice; do not enable off-island escape via boat.
- Explore: enter authored buildings, loot drawers, read letters/phones/audio logs, CCTV, puzzle locks/power/restoration, safe rooms, map POI discovery and dynamic navigation; hidden caches, rooftop access, caves, bunker and underwater wreck.
- Recreation: golf driving range, tennis, basketball, bowling, arcade, casino games (fictional no real-money wagers), cinema, swimming/diving, fishing, boat/jet ski, racing and time trials, zipline, photography, equestrian obstacle courses and wildlife rescue; activities adapted to unsafe island, usable in secured zones without conflicting story flags.
- World: dynamic sun/weather (clear, fog, thunderstorms/heavy rain), night progression controlled story gates, functional lights and power/water systems, interactive doors, visual decay fresh not years old, ocean/swim/breath, waterlogged enemy hazards, safe road boundaries.
- UI: minimal FPP HUD, minimap, objective list, repair checklist 0/10, ammo/health/stamina, inventory/quest items separated, interaction prompts, map district names, optional animal stats, save/loading indicator, accessibility and pause/settings, subtitle toggle. No UI mockup substituting for interaction.

### Optional side mission inventory (proposed extensions to prior target of 20)
01 Man's Best Friend; 02 Last Stable; 03 Silent Herd; 04 A Loyal Friend; 05 Midnight Pack; 06 No Animal Left Behind; 07 Broken Fence; 08 Black Stallion; 09 Something in the Water; 10 Sanctuary; 11 pharmacy delivery for hotel doctor; 12 mechanic parts recovery; 13 missing hotel employee; 14 lost yacht passenger distress beacon; 15 diver's wreck cache; 16 abandoned supercar recovery; 17 restore beachfront shelter; 18 recover emergency food shipment; 19 collect investor archive pieces; 20 unlock forest observation tower. Each has discoverable giver/trigger, clear objective steps, persistable completion, tangible reward and no dependency that blocks the main campaign unless explicitly marked (research/survivor prerequisites only affect Redemption).

## 11. Implementation milestones and acceptance tests
Maintain DEVELOPMENT_PROGRESS.md or repository equivalent: inspected engine/tool version, file changes, build/run commands actually tested, status per feature, known bugs/risks, placeholders and next action. Each milestone ends with a runnable build, reproducible verification steps and honest results. Do not claim implementation merely from assets or files. If blocked by real tooling/dependency problem, document exact failure and keep progressing on independent tasks.

| Milestone | Deliver playable work | Acceptance tests (manual + automated where feasible) |
|---|---|---|
| 1 Foundation | inspect repository; preserve engine; basic scene, FPP controller, input, interactions, save and mission/event framework; placeholder registry; cutscene director skeleton | existing build still runs; new game moves/interacts; load resumes correct state; absent media runs test scene; no unresolved critical errors |
| 2 Mansion slice M01–04 | six opening fallback beats, bedroom, blood and flashlight, first infected, security CCTV/title, guard/handgun, damaged heli | start with no videos/no final models, pass CS_001–013 in order, no gun before cabinet, first encounter becomes playable, load in bedroom/security, skip intro/CCTV, guard gives northern destination |
| 3 SUV M05 | 10 items, mansion blockout areas, repair abstraction, garage horde/gate, FPP drive exit and unlock | cannot repair at 9/10; exactly ten items in varied locations; pickup duplication prevented on save/reload; gate opens; horde not unfair; SUV damage recovery; CS_017 triggered only on crossing and unlocks map |
| 4 Island | ~8 km² land, all ten districts as streamed blockouts, connected roads, water, weather, POIs, exploration + basic vehicle/animal placement | traverse mansion-to-airfield with gates configured; measure land footprint; no missing collision/falling; stream transitions, save in vehicle, map route, dynamic day/night and ocean boundary; north gate blocks premature approach |
| 5 Story M06–15 | casino, hotel, Victor, systems, lodge, lab boss, north road, pilot, boss, ending branches and post-credit | complete campaign with 0 video files; 57 manifest entries and all triggers debug verifiable; Marcus joins/changes state; infrastructure all required; both bosses and final choice; test each ending, optional Victor decisions, evidence flags after reload |
| 6 Systems | activities/side quests, safehouse, full animal behaviors, horse/dog, infected subclasses, vehicle variety, optimization | rescue/name/feed/command dog & vehicle ride, horse mount/dismount, deer flee, infected variants alert/charge, sanctuary persists; optional quest skipped without blocking story; representative minigames actually playable; streaming/stress/profiling results |
| 7 Art/cinematics | replace placeholder assets as received, final sound/animation/lighting, cinematics integrated one at a time | test all available videos, deliberately missing/corrupt/unsupported one; correct fallback; subtitles/skip/pause/replay all work; character swaps preserve stats/saves; no regression in complete campaign; document remaining art if absent |

### Cross-cutting test checklist
- Manifest validator asserts set CS_001..CS_057, count 36 V/21 R, unique paths and defined anchors/flags. Each scene test trigger false before prerequisites, true once when met, normal/skip/fallback reach identical state. Cutscene 039/043 choices appear after skip and fallback; no hidden automatic choice. Nonblocking radio leaves movement/vehicle controls intact.
- Load immediately pre/mid/post scene, after collecting 9/10, just after SUV exit, after joining Marcus, with dog adopted and horse ridden, after each infrastructure flag, before/after lab boss, after selecting Victor, pre-final and after ending. Assert no duplicate item, escort, boss or ending.
- Force corrupt/missing media, missing asset mesh/animation and failure during playback. Verify bounded timeout, logging, subtitles, input restoration, audio cleanup and playable next objective, no black screen.
- Replay gallery cannot change quest flags, inventory, vehicle, companion or ending. Skip credits still permits CS_047.
- Fresh install with placeholder-only assets reaches all three endings; validate optional animal paths both adopted and skipped. Profile target hardware after discovering platform; set realistic budgets based on measurements, no fabricated FPS guarantee.
- Accessibility smoke: subtitles, keyboard/controller bindings where supported, hold-to-skip, adjustable look, volume, pause/focus; save slot integrity and graceful error.
- Release milestone builds with no final footage/images can be delivered as playable blockout; distinguish placeholders from final assets.

## 12. Production handoff
Maintain a separate asset inventory with stable ID, required views, status (missing / placeholder / received / integrated / tested), filename and source/license. Character sheets separate; architectural refs separate; videos organized by acts per manifest. Do not wait for any. Before producing final videos coordinate consistent visual references and anchor transforms. Ask the user only for real scope-changing decisions, missing permissions or irreplaceable art required for final polish; continue with placeholders otherwise.

### Paste this to Claude Code with the Markdown file
> Read AFTER_THE_PARTY_MASTER_SPEC.md in full. Inspect the existing repository and use its current game engine and dependencies. Preserve my project. Implement the playable 3D FPP game in tested milestones, starting with the mansion, CCTV, first weapon and ten-item SUV escape. All 57 scene IDs and their triggers must work even when no external videos are present: 36 video placeholders and 21 real-time sequences. Use replaceable temporary models for humans, zombies, animals and environments. I will provide the final character sheets and cinematic MP4s later. Do not wait or return another plan—start implementing; maintain the progress document and report actual verified builds and tests.

