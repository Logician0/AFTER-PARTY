# Backlog

Every `TODO` in code has a line here (rule 7). Post v1.0 ideas are in Bible Part 33.

| ID | Where | What | Phase |
|---|---|---|---|
| B-001 | `BuildTools.GenerateWorld` | Implement the terrain generation pipeline (Bible 7.5). | 2 |
| B-002 | `BuildTools.ValidateAssets` | Implement data validation rules (Bible 31.2). | 5 |
| B-003 | `GameBootstrap` | Boot loads MansionSlice directly; replace with the main menu flow. | 15 |
| B-004 | `ObjectiveTracker` | Placeholder objective chain; replace with the data driven quest system. | 14 |
| B-005 | `PlayerInputReader` | Bindings in code; add rebinding and settings (sensitivity, invert Y). | 15 |
| B-006 | `CutscenePlayer` | Subtitles from .srt and mixer audio routing (Bible 21.5). | 14 |
| B-007 | Mansion slice | Replace placeholder layout, story order and objective text with the Owner's design document. | next |
| B-008 | `ZombieBrain` | Replace with the Phase 10 AI: types, tiers, perception by light/noise/smell, hordes, door breaking, spawn director, pooling. | 10 |
| B-009 | `ZombieBrain.OnDied` | Topple placeholder; pooled ragdolls (max 20). | 10 |
| B-010 | `PlayerDeathHandler` | Corpse backpack and bed respawn (Bible 10.6). | 4 |
| B-011 | `PlayerWeapons` | Block, heavy attacks, aim down sights, durability, weapon weight, inventory integration. | 9 |
| B-012 | `WeaponViewModel` | Procedural swing/recoil and grey boxes; real first person models and animations. | 17 |
| B-013 | Weapons | Gunshot, swing, reload and hit sounds (no audio yet). | 14 |
| B-014 | `CctvConsole` | Replace placeholder clips, captions, timestamps and clue texts with the Owner's story (B-007). | next |
| B-015 | `CctvScreen` | Scan lines, noise, rewind and fast forward, camera move, CCTV audio. | 16 |
| B-016 | `ItemBag` / `PlayerItems` | Replace with the Phase 5 slot and weight inventory; parts as real items with icons. | 5 |
| B-017 | `VehicleRepair` | Driving, fuel, damage (Phase 13); cutscene or drive out for the slice ending; fit animation and sounds. | 13 |
| B-018 | `IslandGenerator` | Hydraulic erosion, Owner biome mask PNG import, POIs on the road end pads, bridges where roads ford rivers, more roads and tracks (Bible 7.5). | 12 |
| B-019 | World | Done in D-125: photo terrain layers, CC0 rocks and plants, code built palms and jungle trees, grass and plant details, turquoise sea. Left: tree LOD billboards for 1 km+ views, wind, foam at the shore, caustics, a real water shader. | 12 |
| B-020 | `WorldStreamer` | Addressables based tile loading, vehicle prefetch, floating origin (D-121). | 2 |
| B-021 | World locations | Interiors (D-128): doors stand open (no opening or closing yet); shop goods and hospital beds are still kit boxes; no light sources inside (warehouses read dark). Loot spawn points on the furniture, NavMesh inside for zombies, roof access, street props (cars, signs, lamps, fences); beach club and ocean research platform not placed yet; Crown Mansion still the slice builder's box house. | 30 |
| B-021 | World | NavMesh per tile and the zombie Spawn Director outdoors; swimming. | 10 |
| B-023 | 2026-12-11 | Island zombies steer straight at the player (no NavMesh outside the mansion pad); bake NavMesh per streamed tile so they path around buildings. Pooled ragdolls instead of the death clip (Phase 10). |
| B-024 | 2026-12-11 | The D-131 antique and trophy models (Interior/: heads, chandeliers, gothic and Chinese furniture, clocks, bust) are no longer placed; use a few in the Party Hall or foyer, or delete them if the Owner prefers the modern look throughout. |
| B-025 | 2026-12-11 | Character LODs: the MakeHuman people are 27k to 39k triangles each; add a decimated LOD1 and LOD2 (Blender decimate in blender_humans.py) before crowds of 18 are on screen at once. |
| B-026 | 2026-12-11 | Done (D-136): bikinis and dresses from the Owner approved CC-BY packs. |
| B-027 | 2026-12-11 | In-game credits screen showing CREDITS.md (CC BY attribution for the MakeHuman community clothes) before any public build. |
| B-028 | 2026-12-11 | police_dog.fbx is 26 MB with 839 bones (fur strands are rigged); simplify the rig or swap the model before crowds of dogs are on screen. |
| B-029 | 2026-12-11 | Animal LODs: add decimated LOD1 and LOD2 for the five animal zombies (blender_sketchfab.py). |
| B-030 | 2026-12-11 | The chimp has no hit or death clip (it topples on death); find or author those clips. |
| B-031 | 2026-12-11 | Drivable vehicles: the wrecks are static props; the jeep and golf cart could become drivable later. |
| B-032 | 2026-12-11 | Tree textures are copied per tree variant (Art/World/Trees is 75 MB); share one texture folder per source pack to cut it roughly in half. |
| B-033 | 2026-12-11 | Done (D-140): grass sprites rendered from Poly Haven scans. |
| B-034 | 2026-12-11 | Mangroves are still the procedural trees from D-123; replace with a real mangrove model when a free one is found. |
| B-035 | 2026-12-11 | Measure frame time of the blade grass (D-141) in a play session and log it in PERF_LOG; lower k_BladePatchShare or the detail distance if it is over budget. Distant grassland hills still look paler than the near grass. |
| B-036 | 2026-12-11 | M04 shooting, reload and heal training beat (spec M04) is not built yet; the handgun is usable at once. |
| B-037 | 2026-12-11 | Save does not store the SUV's position or damage; after a load past CS_016 the SUV is back in the garage. Spec: restore a repaired SUV and reusable gate if the SUV is destroyed before the exit. |
| B-038 | 2026-12-11 | The crawler under the sports car is a normal infected standing; crawler, runner and other infected types (spec section 5) need their own behaviour. |
| B-039 | 2026-12-11 | Placeholder driving (DrivableVehicle) is arcade only: no wheels, damage, fuel or third person camera. Replace with the vehicle system in milestone 4. |
| B-040 | 2026-12-11 | Cutscene subtitles (.srt), pause and replay menu for scenes (spec milestone 7) are not built; captions only. |
| B-041 | 2026-12-11 | Island districts are blockouts: casino, nightclubs, cinema and hotel of the Entertainment District, equestrian centre, Victor's cliff mansion, beach resort pier and research complex buildings still to model (spec section 5). |
| B-042 | 2026-12-11 | Map has no route line or objective pin yet; fog of war and signage on roads pending. Weather has no thunder audio or wet surfaces. |
| B-043 | 2026-12-11 | District boxes give Forest Reserve 2.96 km² and Beach Resort 0.26 km² against spec 1.40 and 0.70; rebalance the boxes (DistrictMap) toward section 5 targets. |
| B-044 | 2026-12-12 | City buildings are procedural prefabs (36 variants) with real-time light only; replace with modelled CC0 or CC-BY buildings and give them baked light probes when the bake budget allows. Metro has no signage text, escalators or platform edge detail; the station hall ceiling renders dark and the entrance canopy is crude. |
| B-045 | 2026-12-12 | Signs use a stroke font (upper case only). Interiors load near the player since D-157. |
| B-046 | 2026-12-12 | Survivors at the hotel and Marcus use placeholder bodies, and infected ignore Marcus; needs final character models and companion combat. |
| B-048 | 2026-12-12 | Cans and other table items are part of the furniture mesh: they cannot be picked up or knocked over yet. |
| B-049 | 2026-12-12 | Generated building meshes take 3.7 GB (Island Plaza 727 MB, 6.6 million vertices): furniture is merged into one mesh per building and saved as text. For memory and download size, share furniture as instanced prefabs and save meshes as binary, with no visible change (Owner: never reduce map quality, D-151). |
| B-050 | 2026-12-12 | On some shophouses the canopy hides the lower half of the name board when seen from close by. |
| B-051 | 2026-12-12 | The game has no sound yet: wind and footsteps in snow, stove fire, waterfall, doors and zombies need audio. |
| B-053 | 2026-12-15 | The island light bake needs more memory than the 16 GB development Mac has and swaps to the internal disk: keep about 20 GB free there (it used about 15 GB), or bake the island in smaller parts. |
| B-054 | 2026-12-17 | Infected Doctor: spawn him on the island, finger and jaw bones, physics for sleeves and trousers if wanted, and a walk clip of his own (the shared zombie clip drags the left foot on its toes). |
| B-055 | 2026-12-20 | Player animations: replace the Quaternius clips with Mixamo ones on the new character (idle variants, walk, jog, run, sprint, strafe, backward, turns, crouch, jump, land); the Owner downloads them with an Adobe sign in. Then write ANIMATION_REQUIREMENTS.md and the animation manifest from the final clip list. |
| B-056 | 2026-12-20 | Put the third person player on the island and in the mansion at the next rebuild the Owner asks for (D-163). |
| B-057 | 2026-12-20 | Adrian (D-163) stays in the project as a second character model; decide whether he is kept. His face has a faint seam across the nose at the reduced detail level. |
| B-058 | 2026-12-21 | Death leaves a backpack with part of the bag at the place of death (Bible 10); now the player keeps everything (D-165). |
| B-059 | 2026-12-21 | `Garage_MechanicLocker` in the mansion has no collider, so it cannot be searched; give it one at the next mansion rebuild. |
| B-060 | 2026-12-21 | Weapon magazines are not saved, so a load fills them up. Needs a small hook in `PlayerWeapons` (character work owns that file now). |
| B-061 | 2026-12-21 | Give the third person player the survival loop: `PlayerItems` starts it only for `FirstPersonController`; `ThirdPersonController` has its own InputLocked and no bag. |
| B-062 | 2026-12-21 | Item models: dropped stacks are plain boxes, slots have colours instead of icons. |
