# OPEN WORLD SURVIVAL GAME: MASTER BUILD DOCUMENT

Working title: **TO BE DECIDED** (use `GAME_NAME` placeholder everywhere until the owner names it)
Engine: **Unity 6 (LTS), Universal Render Pipeline**
Primary target: **Windows 10/11 PC, offline, downloadable**. Secondary: macOS (Apple Silicon).
Dev machine: **Mac Mini M4** (editor + builds). Project drive: **external Samsung SSD (APFS)**.
Document owner: Suraj Kumar (the "Owner"). Builder: **Claude Code** (the "Builder").

---

## PART 0. HOW THE BUILDER MUST USE THIS DOCUMENT

0.1 This is the single source of truth for the whole game. Read it fully before writing any code.
0.2 Build in **phases** (Part 6). Never skip ahead. Finish a phase, verify it, commit, then start the next.
0.3 Copy Part 5 (Working Rules) into a `CLAUDE.md` file at the repo root on day one so it is always loaded.
0.4 Where the Owner has not yet supplied something (story, names, cutscenes), build the **system** now and use clearly marked placeholders. Never invent final story content. See Part 21 and Appendix C.
0.5 When a requirement here conflicts with performance, follow the rule in 2.2 (reduce detail, never reduce map area).
0.6 Keep a running file `docs/PROGRESS.md` with: current phase, what is done, what is broken, what is next. Update it at the end of every work session.
0.7 If something here is ambiguous, pick the simplest option that satisfies the intent, log the decision in `docs/DECISIONS.md`, and continue. Only stop and ask the Owner for things that need taste or story (art style approval, story text, cutscene content, naming).

---

## PART 1. VISION

1.1 **Pitch:** A first-person (FPP), high-fidelity open world survival game in the spirit of ARK: Survival Evolved and Minecraft. The player gathers materials, crafts tools and weapons, builds freeform bases (not blocks), survives hunger, cold, heat and thirst, fights evolving zombies, and follows a main story. After the story ends the world keeps generating reasons to play.

1.2 **Pillars**
* **Survive:** health, hunger, thirst, temperature, stamina, status effects, day and night danger.
* **Gather and craft:** every material is visibly harvested from the world; every tool is crafted.
* **Build anything:** snap based freeform construction with tiers (thatch, wood, stone, metal).
* **Fight smart:** zombies scale with the player, become harder and gain new behaviors; weapons need maintenance and ammo.
* **Never boring:** dynamic events, raids, seasons, procedural dungeons, bounties, endless mode.
* **Story:** a main story told through quests, dialogue and Owner supplied cutscene videos.

1.3 **Game modes** (selectable at new game, see Part 20)
* **Story Mode:** guided progression with the main quest line, standard survival.
* **Survival Mode:** no forced story, full survival rules, hardcore tuning options.
* **Free Mode:** creative sandbox, no hunger or damage, unlimited resources, fly camera, instant building.

1.4 **Audience:** PC players who want an offline, single player ARK/Minecraft style game. No online requirement.

---

## PART 2. NON NEGOTIABLE CONSTRAINTS

2.1 **PLAYABLE LAND IS FIXED AT 8.0 km² (an irregular island, see 7.1). DO NOT REDUCE IT.** This is an Owner requirement (changed from 4.0 km² on 2026-12-10, DECISIONS D-101).
2.2 **Performance rule:** if the game runs too slowly, reduce **visual detail, draw distance, vegetation density, shadow distance, resolution scale or texture size**. Never shrink the playable area, never delete biomes. Use streaming, LOD, culling and impostors (Part 27) to make the full map work.
2.3 **Offline:** the game must run with zero internet. No online services, no DRM, no telemetry.
2.4 **Not blocky:** building and world art are high quality meshes, not voxels.
2.5 **Day and night cycle** must exist, plus weather and temperature effects on survival.
2.6 **Licenses:** every third party asset must be CC0, CC BY, or otherwise legally usable in a commercial game. Log each in `docs/ASSET_LICENSES.md` (Part 26.6). No ripped assets from other games. No copyrighted characters, music or names.
2.7 **Download size target:** the Windows build should stay under **25 GB** installed for v1.0 (hard ceiling 40 GB). Track size per phase (Part 30.1).
2.8 **Frame rate targets** (Part 27): 60 FPS on Medium for a mid range PC (GTX 1660 / RTX 3050 class, 16 GB RAM), 30 FPS floor on Low.
2.9 **Save safety:** the game must never corrupt a save. Use atomic writes and backups (Part 28).
2.10 **Single player only for v1.** Do not add multiplayer.

---

## PART 3. TECH STACK AND ENVIRONMENT

### 3.1 Engine and packages
* Unity 6 LTS (latest 6.x LTS offered in Unity Hub), **URP** (Universal Render Pipeline).
* Packages (install via Package Manager, pin versions in `Packages/manifest.json`):
  * Universal RP, Input System, Cinemachine, Timeline, Video (built in VideoPlayer)
  * Addressables (asset streaming and chunk loading)
  * AI Navigation (NavMesh), Burst, Collections, Mathematics, Jobs
  * VFX Graph, Visual Effect Graph samples are NOT needed
  * TextMeshPro, Localization (optional, English only at v1)
  * Test Framework (EditMode and PlayMode tests)
  * ProBuilder is NOT needed; do not add unused packages.
* **Terrain:** built in Unity Terrain, tiled (see Part 7).
* **Vegetation:** Unity Terrain Trees plus GPU instanced grass/detail; SpeedTree style meshes from Blender or free libraries.
* **Water:** custom URP shader graph water for lakes and sea, plus rivers as spline meshes.
* **Language:** C# (.NET Standard 2.1 / Unity default). No unsafe code except in tightly scoped Burst jobs.

### 3.2 URP configuration (Unity 6 features to use)
* Forward+ rendering path (many lights, good for night bases with lamps).
* **GPU Resident Drawer** and **GPU Occlusion Culling** ON (big win for dense vegetation and buildings).
* **Spatial Temporal Post processing (STP)** upscaling option, FSR style scale slider in settings.
* Adaptive Probe Volumes for indirect lighting where possible (bake per terrain tile).
* Soft shadows, cascaded shadow maps (4 cascades), shadow distance exposed in settings.
* HDR on, ACES tonemapping, bloom, color grading, vignette (subtle), motion blur (off by default), SSAO.
* Volumetric fog approximation via URP fog + a custom height fog shader.
* Three quality tiers: **Low, Medium, High, Ultra** (4 URP quality assets) configured in Project Settings, selectable in game.

### 3.3 Tools on the dev machine (the Owner installs these, see the install list in the chat reply)
* Unity Hub, Unity 6 LTS with Windows Build Support (Mono) and Mac Build Support (Mono)
* Xcode Command Line Tools (full Xcode only if a build error requires it)
* Blender (for all 3D creation and batch processing)
* Git and Git LFS, a private GitHub repo
* Claude Code, VS Code (or Rider), .NET SDK 8 (for tooling), Python 3, ffmpeg

### 3.4 Command line automation (the Builder must use these)
Unity cannot be open in the editor while batch commands run on the same project. The Owner closes the editor before the Builder runs these.

```
# Variables (adjust the version folder to the installed Unity 6 version)
UNITY="/Applications/Unity/Hub/Editor/<VERSION>/Unity.app/Contents/MacOS/Unity"
PROJ="<ABSOLUTE PATH TO PROJECT ON SAMSUNG SSD>"

# Run an editor script (create scenes, bake data, import assets)
"$UNITY" -batchmode -quit -projectPath "$PROJ" -executeMethod BuildTools.SetupProject -logFile -

# Run tests
"$UNITY" -batchmode -projectPath "$PROJ" -runTests -testPlatform EditMode -testResults "$PROJ/TestResults/edit.xml" -logFile -
"$UNITY" -batchmode -projectPath "$PROJ" -runTests -testPlatform PlayMode -testResults "$PROJ/TestResults/play.xml" -logFile -

# Build Windows
"$UNITY" -batchmode -quit -projectPath "$PROJ" -executeMethod BuildTools.BuildWindows -logFile build_win.log

# Blender headless
/Applications/Blender.app/Contents/MacOS/Blender -b -P tools/blender/<script>.py -- <args>
```

The Builder must create `Assets/Editor/BuildTools.cs` with static methods `SetupProject`, `BuildWindows`, `BuildMac`, `BakeLighting`, `GenerateWorld`, `ValidateAssets`.

### 3.5 Honest limits of an AI builder (read this)
* The Builder cannot feel gameplay. The Owner playtests and reports problems.
* Graphics need screenshots to judge. The Builder should create an automated **screenshot tool** (Part 31.4) that renders defined camera views to PNG in a non-headless run so results can be reviewed.
* Unity compile errors, missing references and NavMesh bakes are the usual failure points. Always run the compile check and tests after each change.

---

## PART 4. REPOSITORY AND FOLDER STRUCTURE

4.1 Git repo root, Unity project at root. Use **Git LFS** for binary files (fbx, png, tga, psd, wav, ogg, mp4, exr, unity terrain data). `.gitignore` for Unity (Library, Temp, Obj, Logs, UserSettings, Builds).

4.2 Because Git LFS free quota is small, **large raw sources** (Blender files, raw textures, original cutscene videos) live in `/SourceArt` which is git ignored and backed up separately (second drive or cloud). Only game ready assets go into `/Assets`.

4.3 Layout:

```
/Assets
  /_Game
    /Art
      /Characters  (player, zombies, NPCs)
      /Creatures   (animals)
      /Environment (terrain layers, rocks, trees, plants, props)
      /Buildings   (building pieces by tier)
      /Items       (resources, tools, weapons, consumables)
      /Vehicles
      /VFX
      /UI
      /Materials  /Shaders  /Textures
    /Audio (Music, SFX, Ambience, Voice)
    /Data (ScriptableObjects: Items, Recipes, Creatures, Zombies, Quests, Skills, Biomes, Weather)
    /Prefabs
    /Scenes
      /Boot  /MainMenu  /World (terrain tiles as additive scenes)  /Test
    /Scripts
      /Core  /Player  /Survival  /Inventory  /Crafting  /Building
      /Combat  /AI  /World  /Quests  /Cutscenes  /Save  /UI  /Audio  /Settings  /Util
    /StreamingAssets
      /Cutscenes  (Owner supplied .mp4 files go here)
  /Editor  (BuildTools, importers, validators, generators)
  /Tests  (EditMode, PlayMode)
/SourceArt   (not in git)
/tools/blender  (python scripts)
/docs  (PROGRESS.md, DECISIONS.md, ASSET_LICENSES.md, DESIGN notes)
/Packages  /ProjectSettings
CLAUDE.md
```

4.4 **Naming:** PascalCase for C# types and files, `camelCase` for fields, `k_` prefix for constants. Assets use prefixes: `SM_` static mesh, `SK_` skeletal mesh, `T_` texture, `M_` material, `MI_` material instance, `P_` prefab, `SO_` ScriptableObject, `A_` animation, `AC_` animator controller, `SFX_`, `MUS_`, `VFX_`, `UI_`.
Texture suffixes: `_BC` base color, `_N` normal, `_ORM` occlusion/roughness/metal packed, `_E` emissive.

4.5 **Architecture rules**
* Data driven: items, recipes, zombies, animals, quests, skills, biomes are **ScriptableObjects** or JSON, never hard coded.
* Systems talk through a small **event bus** (`GameEvents`) and interfaces (`IDamageable`, `IInteractable`, `ISaveable`, `IPoolable`).
* One `GameBootstrap` scene that loads services (Save, Audio, Settings, Input, Time) then the menu.
* No singletons that hold scene objects across scene loads, except explicit service locator `Services`.
* Object pooling for projectiles, impacts, damage numbers, zombies, resource pickups.
* Everything that persists implements `ISaveable` with a stable GUID.

---

## PART 5. WORKING RULES FOR THE BUILDER (copy into CLAUDE.md)

5.1 Read `docs/PROGRESS.md` and this document at the start of every session.
5.2 Work on **one phase at a time**. Each phase has "Done when" criteria. Do not claim done until each is verified.
5.3 After every meaningful change: compile (`-batchmode -quit`), run EditMode tests, commit with a clear message.
5.4 Never leave the project in a non compiling state at the end of a session.
5.5 Never delete user data (Owner cutscenes, Owner story files, `/SourceArt`).
5.6 Prefer small, readable scripts. Comment public APIs. No dead code.
5.7 No placeholder `TODO` left without an entry in `docs/BACKLOG.md`.
5.8 Log every external asset in `docs/ASSET_LICENSES.md` at the moment it is imported (source URL, author, license, date).
5.9 Do not install packages, plugins or paid assets without logging them in `docs/DECISIONS.md`. Free and open licenses only unless the Owner approves.
5.10 Keep the repo size sane: compress textures, use LODs, no uncompressed audio over 5 MB.
5.11 When a task is blocked by something only the Owner can do (playtest, art approval, story text), write it in `docs/OWNER_TODO.md` and continue with other work.
5.12 Performance is a feature: after each phase, record frame time and memory in `docs/PERF_LOG.md`.
5.13 Never reduce the 8.0 km² map (2.1, 2.2).
5.14 Use deterministic seeds for all procedural generation so results can be reproduced and saved.
5.15 Do not use dashes as bullet separators in player facing text; keep UI copy clean and short.

---

## PART 6. BUILD ROADMAP (PHASES)

Each phase lists tasks and **Done when**. Complete in order. Rough effort assumes the Builder working in sessions with the Owner playtesting.

### PHASE 0. Project setup
Tasks: create Unity 6 URP project on the SSD; install packages (3.1); create folder structure (Part 4); `.gitignore`, Git LFS rules; `CLAUDE.md`; `BuildTools.cs`; blank Boot, MainMenu, Test scenes; quality tier assets; test that `BuildWindows` produces an exe.
Done when: project opens with zero errors, empty Windows build runs, repo pushed, docs files exist.

### PHASE 1. Character, camera, input
Tasks: Input System actions (keyboard and mouse, gamepad). First person controller (walk, run, sprint, crouch, jump, vault over low obstacles, swim, climb ladders). Cinemachine first person camera with head bob (toggle), lean, aim down sights, camera never inside geometry. Full body awareness: the player sees their own arms and legs and casts a full body shadow. Placeholder humanoid with Mixamo style animation set (idle, walk, run, jump, fall, land, crouch, swim). Footstep surface detection. Stamina hook (value only).
Done when: character moves smoothly on a test terrain, camera never clips through walls, 60 FPS on test scene, PlayMode tests for movement state machine pass.

### PHASE 2. World framework and one terrain tile
Tasks: world coordinate system (origin, floating origin handling), tile grid 9 by 6 (500 m tiles, ocean only tiles carry no terrain), `WorldStreamer` that loads and unloads tile scenes with Addressables around the player, one fully authored test tile (heightmap, 6 to 8 terrain layers, trees, grass, rocks). Terrain generation tool in Editor that builds heightmaps from noise plus hand shaped masks (Part 7.5). Minimap data hook.
Done when: moving across the borders of the first tiles loads and unloads without hitches over 2 ms spikes beyond one frame budget, memory stays flat, tile scenes are additive.

### PHASE 3. Time, weather, lighting
Tasks: `TimeOfDay` (24 h game day, default 30 real minutes, configurable 10 to 120), sun and moon, sky, stars, procedural clouds, fog, ambient and probe lighting changes. Weather states: clear, overcast, rain, storm (lightning), snow (in cold biomes), fog, heatwave, sandstorm (desert). Weather per biome with transition rules. Temperature model input (Part 10). Shadows, night darkness (readable but dangerous), flashlight and torch light.
Done when: a full day cycle looks good at each hour in screenshots, weather transitions smooth, nights are dark but navigable.

### PHASE 4. Survival stats
Tasks: Health, Hunger, Thirst, Stamina, Body Temperature, Oxygen, Fatigue (optional), status effects (bleeding, infection, fracture, poison, wet, burning, well fed). HUD bars. Death and respawn (Part 10.6). Tuning file as ScriptableObject.
Done when: all stats drain and recover as specified in Part 10, unit tests cover the formulas, HUD updates correctly, Free Mode disables them.

### PHASE 5. Items and inventory
Tasks: item data model (Appendix A), inventory grid or list with weight, stacking, hotbar (1 to 9), equipment slots (head, chest, legs, feet, back, tool, weapon), drag and drop, item tooltips, ground drops, containers (chest, backpack), durability, quality tiers. Save hook.
Done when: items can be picked up, moved, dropped, stacked, equipped; tests pass; at least 60 placeholder items defined.

### PHASE 6. Gathering and resources
Tasks: harvestable framework (`IHarvestable`): trees (chop), rocks and ore nodes (mine), plants (pick), bushes (berries), fiber, animals (butcher), water sources (drink, fill bottle), fishing. Tool requirements and tiers (hands, stone, copper, iron, steel). Resource respawn timers. Hit effects, sounds, falling trees, node depletion visuals (LOD swap).
Done when: every resource in Part 12 can be harvested with correct tools, trees fall, nodes deplete and respawn, 1000 harvestables in view stay within budget.

### PHASE 7. Crafting
Tasks: recipe data model, crafting from inventory (basic), crafting stations (workbench, forge, cooking fire, grill, chemistry bench, sewing table, tanning rack, furnace, electronics bench), crafting queues with time, blueprints and unlock by level or research, UI with search and filters.
Done when: the recipe table in Part 13 is implemented end to end, queue works while the player moves away, tests pass.

### PHASE 8. Freeform building
Tasks: build mode, ghost preview, socket snapping, free placement with angle snap, terrain adaptive foundations and pillars, structural integrity, tiers and upgrade in place, doors, gates, windows, storage, beds (respawn), workbench placement, decay (optional), demolish with refund, base protection check. Detail in Part 14.
Done when: a 3 story house with stairs, roof and a door can be built and saved and reloaded; integrity collapses correctly when supports are removed; 500 pieces stay under budget.

### PHASE 9. Weapons and combat
Tasks: melee (swing, block, stamina cost, hit reaction), ranged (bow, crossbow, pistol, rifle, shotgun, SMG), projectiles (hitscan and ballistic), recoil, spread, reload, ammo types, durability and jamming, weapon crafting and attachments, damage model with body parts (head, torso, limbs), armor, stagger, knockback, hit marker and damage numbers (toggle), gore level setting.
Done when: all weapons in Part 15 feel distinct, headshots and limb damage work, tests cover damage math.

### PHASE 10. Zombies and the spawn director
Tasks: zombie archetypes and tier scaling (Part 16), perception (sight, hearing, smell), state machine (idle, wander, investigate, chase, attack, flee for some, horde follow), navigation with NavMesh and fallback steering, climbing/vaulting, group behaviors, hordes at night and in ruins, the **Spawn Director** (spawns near but outside view, density by biome, time and player level), LOD and animation instancing, pooling, boss zombies.
Done when: 100 zombies can be active near the player at 60 FPS on target hardware (using LOD and culling), tiers scale as specified, the director never spawns in view.

### PHASE 11. Wildlife
Tasks: species list in Part 17 with behavior trees (passive, skittish, neutral, predator), hunting, drops, herds, day and night routines, tracks, simple taming of selected animals (optional v1.1). Pooling and distance simulation.
Done when: at least 12 species roam their biomes believably, predators attack and can be fought, performance within budget.

### PHASE 12. FULL WORLD (8.0 km²)
Tasks: generate and author every land tile (about 40 of the 54) (Part 7), 6 biomes plus coast and ocean, rivers, lakes, caves, mountains, roads, ruined town, military bunker, farm, mines, lighthouse, crash site, 40 or more points of interest (POIs), vegetation scatter, resource node scatter by biome tables, NavMesh per tile, lighting bake or probes per tile, minimap and full map with fog of war, fast travel points (unlockable).
Done when: the whole island (8.0 km² of land) is walkable coast to coast, no holes, no falling through terrain, every POI reachable, streaming works end to end, memory under 8 GB RAM in the Windows build.

### PHASE 13. Progression
Tasks: XP and player level 1 to 60, skill tree (Survival, Crafting, Combat, Building, Stealth), tech unlock tree for recipes, perks. Zombie and world difficulty hooks use player level.
Done when: leveling changes stats and unlocks as in Part 19; tests cover XP curve.

### PHASE 14. Story, quests, cutscenes
Tasks: data driven quest system, dialogue system, NPCs (Part 21), cutscene player for Owner videos and real time Timeline cutscenes, journal UI, map markers, story state saved. Build the system with **placeholder quests** until the Owner supplies the story.
Done when: a 5 quest test chapter with dialogue and two placeholder cutscenes plays and saves correctly.

### PHASE 15. Game modes, save and load, settings
Tasks: Story, Survival, Free modes; new game wizard (mode, difficulty, seed options for dynamic events), 3 save slots plus autosave, atomic saves, settings menu (graphics, audio, controls, gameplay, accessibility), key rebinding, pause menu, main menu with background scene.
Done when: save, quit and load restore everything (position, inventory, buildings, quests, world state, NPC and animal state, time, weather).

### PHASE 16. Audio, VFX, UI polish
Tasks: full audio pass (ambience per biome and time, footsteps per surface, weapon sounds, zombie sounds, UI sounds, music system with intensity layers), VFX (impacts, blood, dust, fire, smoke, rain, snow, lightning, campfire, muzzle flashes), UI polish, tutorial tooltips, loading screens.
Done when: no silent actions, music adapts to danger, UI is consistent and readable at 1080p and 4K.

### PHASE 17. Vehicles and mounts (v1 scope: 3 vehicles)
Tasks: raft, bicycle or motorbike, off road truck. Fuel, damage, storage, simple physics. Optional.
Done when: vehicles are drivable, do not break streaming, save and load works.

### PHASE 18. Replayability systems
Tasks: random world events, base raids, supply drops, seasonal modifiers, procedural bunkers, bounty board, endless mode, achievements, NG+ (Part 22).
Done when: after finishing the story the world still generates new goals; events do not repeat too fast.

### PHASE 19. Optimization, QA, packaging
Tasks: profiling pass, memory budget pass, draw call batching, texture streaming budgets, shader variant stripping, load time optimization, crash handling, logging, full QA checklist (Part 31), Windows build, installer or zip, size report.
Done when: all performance targets in Part 27 met, QA checklist passes, build size reported against Part 30.1.

### PHASE 20. Release candidate
Tasks: final art pass requests from Owner, credits, licenses file in game, version number, release notes, upload to hosting (Part 30).
Done when: Owner approves the build.

---

## PART 7. WORLD DESIGN (8.0 km²)

7.1 **Dimensions and shape:** world bounds 4500 m (east to west) by 3000 m (south to north), mostly sea at the edges. Inside sits **one irregular island with at least 8.0 km² of land**. It must read like a real map, never a square or rectangle: a ragged coastline with bays, coves, headlands and a peninsula or two, a river mouth, beaches alternating with cliffs, two or three small offshore islets, and a silhouette that is longer east to west than north to south. No straight coastline over 150 m. The coastline comes from the biome mask (7.5) and is checked by measuring land area after generation; exact shape is refined when the Owner's updated design document arrives (DECISIONS D-101, D-104). Origin at the south west corner is (0,0). Sea level at Y = 0 m. Maximum height 280 m (mountain peak).

7.2 **Tile grid:** 9 by 6 tiles (54), each 500 m by 500 m, named `Tile_X_Z` (X 0 to 8, Z 0 to 5). Tiles that touch land get a terrain; pure ocean tiles hold only the water surface and are nearly free. Floating origin is mandatory: coordinates reach 4500 m. Each tile is an additive scene containing its terrain, props, resource nodes, spawn markers, NavMesh and lighting data. Tiles load within 700 m of the player and unload beyond 1100 m (tune). Keep a 3 by 3 neighborhood loaded at most.
* Heightmap resolution per tile: 1025 (about 0.49 m per sample). Control map: 1024. Detail resolution per tile: 1024 with 16 patch size.
* Terrain layers per tile: max 8 (blend limits).
* Ocean: a large water plane/shader mesh around the island, island edge fades into deep water with invisible but natural boundary (cliffs and deep water, never an invisible wall that feels fake).

7.3 **Biome layout (approximate, can be tuned, but all six must exist and be reachable)**

| Biome | Share of land | Elevation | Temperature | Notes |
|---|---|---|---|---|
| Temperate forest | 26% | 5 to 60 m | mild | Starting area, oak/pine, berries, deer, wolves |
| Meadow and river plains | 18% | 0 to 25 m | mild | Farms, river, fishing, easy building |
| Snow mountains | 17% | 80 to 280 m | very cold | Caves, ore, snow weather, bears, frost zombies |
| Desert and badlands | 14% | 5 to 50 m | very hot | Cacti, rock arches, oil, scorpions, sandstorm |
| Swamp | 10% | 0 to 8 m | humid warm | Disease, fog, poison, crocodiles, toxic zombies |
| Coast and beaches | 10% | 0 to 6 m | mild | Shells, fishing, wrecks, lighthouse |
| Ruined town (urban) | 5% | 5 to 20 m | mild | Highest loot, hordes, military bunker nearby |

Starting spawn: south west forest edge near the coast, safe zone radius 120 m (reduced zombie spawn for first 20 minutes).

7.4 **Points of interest (minimum 40)**
Starter camp ruins, abandoned farm (x3), fishing village, lighthouse, shipwreck (x3), crashed plane, mine entrance (x4), deep cave system (x3), military bunker (x2), radio tower (x2), hospital, police station, gas station (x4), supermarket (x3), school, church, graveyard, cabin (x6), ranger tower (x4), dam, power plant, quarry, snow research station, desert oil rig, swamp hut, ancient ruins (story related, locations set by Owner later), bridge crossings (x4), harbor, water treatment plant, boss arenas (x3).
Each POI is a prefab with: loot tables, spawn markers, difficulty tier, optional quest hooks, map icon.

7.5 **Terrain generation pipeline (Editor tool `GenerateWorld`)**
* Inputs: a seed, an Owner editable **biome mask PNG** (4608 by 3072, 1 px per about 1 m, color per biome), **river and road spline data**, **POI placement JSON**.
* Steps: base heightmap from layered noise (fBm + ridged for mountains) shaped by island falloff mask, hydraulic erosion pass, river carving along splines, road flattening, POI flatten pads, then split into tile heightmaps for every land tile with matching edges (no seams).
* Texture splat by slope, height, biome mask and noise. Rock on steep slopes, sand near water, snow above height and in snow biome.
* Scatter by biome tables (trees, bushes, grass, rocks, ore, flowers) with Poisson disk sampling, avoiding roads, POIs and water. Density tuned per quality tier.
* Everything deterministic from the seed. The world layout (heights, biomes, POIs) is fixed so the Owner can hand place story locations; **only loot, spawns and events vary**.

7.6 **Caves:** hand built modular cave prefab kit (Blender) entered via mesh portals on cliff faces so the terrain tile needs no holes except with terrain hole mask at the entrance. Dark, tight, high loot.

7.7 **Water:** ocean, lakes and rivers with swimming, buoyancy, drowning (oxygen), fishing, water collection. Shore foam and depth color. River flow direction pushes the player gently.

7.8 **Map:** top down render of the terrain (generated once, baked to texture), icons, player arrow, discovered POIs, fog of war, waypoint, compass at top of HUD. Minimap toggle.

7.9 **Navigation of large distance:** player base building, bicycle/vehicle (Phase 17), unlockable fast travel beacons (craftable late game, limited number, require power).

---

## PART 8. TIME AND WEATHER

8.1 Game day: default 24 game hours in 30 real minutes (setting range 10 to 120). Day 6:00 to 18:00 approx, dusk 18:00 to 20:00, night 20:00 to 5:00, dawn 5:00 to 6:00.
8.2 Danger by time: zombie spawn rate x1 day, x1.6 dusk, x2.5 night in open terrain; special night zombies (Stalker) appear only at night.
8.3 Weather system: Markov style transitions with per biome probability tables. Weather affects temperature, visibility, noise (rain masks sound), fire (rain extinguishes), crops (v1.1), wetness.
8.4 Seasons (optional v1.1 flag, but data hooks required in v1): spring, summer, autumn, winter, 12 game days each; winter lowers temperature, snow in more biomes.
8.5 Lighting: realtime directional sun, baked or probe volume indirect, night lighting via moon, torches, lamps, flashlights. Night must be dark enough to feel risky but never fully black (minimum ambient).

---

## PART 9. PLAYER

9.1 **First person (FPP) only** for gameplay (changed from third person on 2026-12-10, DECISIONS D-102). Third person cameras are used only in real time cutscenes and, if needed, vehicles. Mouse and gamepad both supported. FOV slider 70 to 110, default 85.
9.2 Movement: walk 1.8 m/s, jog 3.5, sprint 6.0 (stamina), crouch 1.2, swim 2.0, climb 1.5. Jump height about 1.0 m. Low obstacle vault.
9.3 Stamina: 100 max; sprint 12 per second, jump 8, melee swing 6 to 15, block drain 8 per second; regen 15 per second after 1.2 s delay; slowed by hunger, cold, weight.
9.4 Carry weight: base 60 kg, +skills, +backpack. Over limit: slow, over 120%: cannot sprint, over 150%: cannot move.
9.5 Character creation: gender, body presets, face presets, skin tones, hair, name. Low poly cost, high visual quality. Clothing visibly changes with equipment.
9.6 Animation: layered Animator (locomotion base, upper body actions, additive hit reactions), IK for feet and look, tool use animations per tool, weapon stances, interactions (open, sit, sleep, eat, drink).
9.7 Interaction: look at object, prompt "E: Action", hold to confirm for long actions. Interaction range 2.5 m.

---

## PART 10. SURVIVAL SYSTEMS

10.1 **Stats table (default Survival difficulty)**

| Stat | Max | Drain or change | Effects |
|---|---|---|---|
| Health | 100 | Regen 0.5 per second when hunger, thirst above 50% and not bleeding | 0 means death |
| Hunger | 100 | Drains 100 to 0 over about 45 real minutes idle, x1.5 sprinting | Below 25%: stamina regen reduced. At 0: lose 1 HP per second |
| Thirst | 100 | Drains 100 to 0 over about 30 real minutes, x2 in desert heat | Below 25%: slower, vision blur. At 0: lose 1.5 HP per second |
| Stamina | 100 | See 9.3 | At 0: cannot sprint or swing |
| Body temperature | 37.0 C core | Moves toward environment target based on clothing, weather, fire, wetness | Below 35: shivering, slow. Below 32: hypothermia damage. Above 39: heat exhaustion. Above 41: heatstroke damage |
| Oxygen | 100 | Drains 5 per second underwater, regens 30 per second on surface | At 0: drowning damage |
| Fatigue (optional) | 100 | Drains 100 to 0 over 3 game days | Low fatigue: blurry, micro sleeps. Sleep in bed restores |

10.2 **Temperature model:** `target = ambientBiomeTemp(timeOfDay, weather, altitude) + fireWarmth + shelterBonus + clothingInsulation (cold) or clothingBreathability (heat) - wetnessPenalty - windChill`. Core temp moves toward target at a rate based on difference. Comfort band for ambient 15 to 25 C. Biome ambient ranges: snow mountain -20 to 2, desert 28 to 48 (day), swamp 18 to 30, forest 8 to 24, night drops 8 to 12 C versus day.
10.3 **Status effects:** bleeding (stops with bandage), infection (from wounds or dirty water, treat with antibiotics or herbs), fracture (slow, fix with splint), poison, sickness (from raw meat or swamp water), wet (stays 60 s after leaving water or in rain), burning, radiation optional (v1.1), well fed buff (cooked meal gives temporary regen and stamina bonus), adrenaline.
10.4 **Food:** raw ingredients, cooked food (better), preserved food (jerky, canned). Spoilage timers (raw meat 3 game days, cooked 6, canned never). Water: dirty (risk), boiled or filtered (safe), bottled.
10.5 **Sleep and shelter:** beds set the respawn point. Sleeping skips night if no zombies within 60 m and shelter is enclosed (v1.1, but bed respawn required in v1).
10.6 **Death and respawn:** on death, drop all items in a **corpse backpack** at the death place (stays 30 real minutes in Survival, 2 hours in Story). Respawn at last bed or starter spawn with minimal stats. Hardcore option: permanent death (delete save optional with confirm).
10.7 **Difficulty presets:** Easy (drain x0.6, damage taken x0.7, fewer zombies), Normal (as above), Hard (drain x1.3, damage x1.3), Nightmare (x1.6, tougher zombie tier at same level, no corpse backpack). Individual sliders in custom.
10.8 All numbers live in `SO_SurvivalTuning` so they can be rebalanced without code changes.

---

## PART 11. ITEMS AND INVENTORY

11.1 Item categories: Resource, Tool, Weapon, Ammo, Armor, Clothing, Food, Drink, Medical, Building piece, Station, Container, Quest item, Key, Misc, Blueprint.
11.2 Properties (see Appendix A): id, name, icon, mesh prefab, weight, stack size, durability, tier, rarity (common, uncommon, rare, epic), value, tags, effects, crafting origin.
11.3 Inventory: grid with weight (70 slots base) plus hotbar (9) plus equipment slots. Quick transfer (shift click), split stack (ctrl click), sort button, search.
11.4 Containers: wooden crate (30 slots), metal locker (50), fridge (slows spoilage), backpack (extra slots), cooking pots.
11.5 Item quality: rarity affects stats of weapons, armor, tools. Durability decays with use; repair at stations with materials.
11.6 Ground items are pooled `WorldItem` prefabs with merge of identical stacks nearby; despawn after 15 real minutes outside bases.
11.7 Minimum **item list for v1** (about 300 items), grouped: raw resources (wood, stone, flint, fiber, clay, sand, coal, copper ore, iron ore, tin ore, gold ore, sulfur, saltpeter, animal hide, bone, fat, feathers, plastic, rubber, scrap metal, cloth, wire, battery, circuit, fuel, glass, concrete mix), processed (planks, charcoal, ingots, rope, leather, nails, bricks, steel, gunpowder, cloth roll, glass sheet), tools, weapons, ammo, armor sets, clothing, food, medicine, stations, building pieces, quest items.

---

## PART 12. RESOURCES AND GATHERING

12.1 Source table

| Resource | Source | Tool | Biome |
|---|---|---|---|
| Wood, bark, resin | Trees (chop) | Axe | Forest, swamp, meadow |
| Stone, flint | Rocks, ground rocks | Pickaxe or hands (flint) | All |
| Fiber | Tall grass, plants | Hands, knife | Meadow, forest |
| Berries, herbs, mushrooms | Bushes, ground plants | Hands | Forest, swamp |
| Clay, sand | Riverbank, desert | Shovel | River, desert |
| Copper, tin, iron, coal | Ore nodes | Pickaxe tier gated | Mountains, quarry, mines |
| Gold, sulfur, saltpeter | Rare nodes | Iron+ pickaxe | Snow, desert, caves |
| Hide, meat, bone, fat | Animals | Knife | Everywhere |
| Fish | Water | Rod, spear, net | Rivers, coast |
| Water | Rivers, lakes, rain collectors | Bottle | Everywhere |
| Salvage (scrap, wire, circuits, plastic, batteries) | Loot containers, vehicles, ruins | Hands, crowbar | Ruined town, POIs |

12.2 Tool tiers: Tier 0 hands, Tier 1 stone, Tier 2 copper or bronze, Tier 3 iron, Tier 4 steel. Higher tier = more yield and faster. Some nodes need a minimum tier.
12.3 Harvest feedback: tree shakes, chips, falls in the hit direction (crushing risk with enemies), ore chips with particle and sound, node shrinks through LOD steps and leaves a stump or rubble, respawn in 20 to 60 real minutes (setting).
12.4 Every resource has a world prefab, an inventory icon, a sound set and a particle set. Resource scatter uses biome tables in `SO_Biome` assets.

---

## PART 13. CRAFTING

13.1 Crafting levels: Hands (no station), Campfire, Workbench, Forge, Cooking station, Chemistry bench, Sewing table, Electronics bench, Vehicle bench (optional).
13.2 Recipe tiers and unlocks by level and **blueprints found in the world** (loot) or bought from NPCs; basics always known.
13.3 Starter recipes (no station): stone knife, stone axe, stone pickaxe, torch, rope, bandage (cloth), campfire kit, wooden spear, simple bow, arrows, basic shelter pieces (thatch), bedroll, water bottle (from containers).
13.4 Sample recipe table (full list in `SO_Recipes`, at least 250 recipes)

| Item | Station | Ingredients | Time |
|---|---|---|---|
| Wooden plank | Workbench | 2 wood | 3 s |
| Nails | Workbench | 1 iron ingot | 2 s |
| Copper ingot | Forge | 2 copper ore + 1 coal | 8 s |
| Iron ingot | Forge | 2 iron ore + 2 coal | 12 s |
| Steel ingot | Forge | 2 iron ingot + 1 coal | 15 s |
| Iron axe | Workbench | 3 iron ingot + 2 wood + 1 rope | 20 s |
| Machete | Workbench | 3 iron ingot + 1 leather | 25 s |
| Crossbow | Workbench | 4 wood + 2 iron ingot + 2 rope + 1 steel | 40 s |
| Gunpowder | Chemistry | 2 sulfur + 3 saltpeter + 1 charcoal | 10 s |
| 9mm ammo (x10) | Workbench | 1 gunpowder + 2 copper ingot | 15 s |
| Leather armor | Sewing | 6 leather + 3 rope | 40 s |
| Fur coat | Sewing | 8 fur hide + 4 rope + 2 leather | 60 s |
| Cooked meat | Campfire | 1 raw meat | 20 s |
| Stew | Cooking | 1 meat + 2 veg + 1 water | 40 s |
| Water filter | Workbench | 1 plastic + 1 charcoal + 1 cloth | 25 s |
| Generator | Electronics | 8 steel + 4 copper wire + 2 circuit | 90 s |
| Rain collector | Workbench | 4 wood + 1 cloth + 1 barrel | 20 s |

13.5 Crafting queue: time scaled by Crafting skill; can queue up to 10; continues while the player explores (only at a station you stay near; or "auto craft" at powered stations in your base).
13.6 Research: late game recipes require **Research Points** gained from reading found documents and disassembling tech.
13.7 Recipes are **data**; the crafting UI lists recipes from data. Adding a recipe must need zero code changes.

---

## PART 14. FREEFORM BUILDING

14.1 **Goal:** ARK style modular building using high quality meshes, not blocks. Pieces snap to **sockets** but also allow free placement and rotation with snapping toggles.
14.2 Piece types: foundation (square, triangle), floor, wall, doorframe, door, window frame, window shutter, half wall, ceiling, roof (flat, slanted, gable), stairs, ramp, pillar, fence, gate, ladder, catwalk, trapdoor, stilt platform, tree house platform.
14.3 Tiers: **Thatch, Wood, Stone, Metal** (later Reinforced Concrete). Upgrade in place with materials; each tier changes mesh, HP, resistance, build cost, decay time.
14.4 Placement: ghost preview (green valid, red invalid), distance 6 m, rotation with mouse wheel, grid snap 0.25 m optional, socket snap highest priority. Terrain adaptive foundations extend pillars down to the ground. Slope limit for foundations 25 degrees without pillars.
14.5 **Structural integrity:** each piece has a stability value 0 to 100 computed from supports (foundation 100, each step away reduces). Pieces with stability below 10 collapse (destroyed with debris and sound). Show integrity colors in build mode. Implement with a graph, updated incrementally on place and remove, with unit tests.
14.6 Stations and furniture: workbench, forge, furnace, cooking pot, sewing table, chemistry bench, electronics bench, storage crate, locker, fridge, bed, bedroll, campfire, fireplace, lamp, wall torch, rain collector, water barrel, planter (farming v1.1), generator, power poles, doors with locks (keypad code optional v1.1), turrets (late game), barricades, spike traps, beartraps.
14.7 Base rules: building not allowed inside POIs, in water deeper than 1.5 m, or too close to quest critical objects. Max 2500 pieces per world at v1 (tune with performance).
14.8 Performance: merge static meshes into **chunk batches** per 16 m cell for rendering while keeping per piece colliders and HP data; pooled destruction effects; occlusion culling aware.
14.9 Decay (optional in Survival Mode): unpowered or unmaintained wood bases decay slowly; always off in Story and Free modes.
14.10 Raids: zombie hordes can target bases (Part 22), turrets and walls matter.
14.11 Free Mode building: instant placement, no costs, no integrity, can place any piece on any terrain.
14.12 Save: each piece saves position, rotation, tier, HP, owner container contents, state.

---

## PART 15. WEAPONS AND COMBAT

15.1 **Weapons list v1 (at least 24)**
* Melee: fists, stone knife, wooden club, baseball bat, stone axe, hatchet, fire axe, machete, katana (rare), spear, sledgehammer, crowbar.
* Ranged primitive: wooden bow, compound bow, crossbow, throwing spears, slingshot (optional).
* Firearms: pistol, revolver, double barrel shotgun, pump shotgun, hunting rifle, bolt action sniper, SMG, assault rifle (late/rare), flare gun.
* Throwables: Molotov, pipe bomb, smoke, flashbang, rock.
* Traps: bear trap, spike trap, tripwire alarm, landmine (late).

15.2 **Weapon data:** damage, fire rate, reload time, magazine size, range, spread, recoil pattern, noise radius, durability, weight, ammo type, armor penetration, stagger power, tier, attachments.
15.3 **Damage model:** `damage = baseDamage * qualityMult * bodyPartMult * (1 - armorReduction) * distanceFalloff * critMult`. Body part multipliers: head 2.5, torso 1.0, arms 0.7, legs 0.6. Zombies can lose limbs (visual only dismember toggle) and crawl.
15.4 Noise: gunfire attracts zombies within noise radius (pistol 60 m, rifle 120 m, suppressed lower). Melee noise 8 m. This drives stealth tradeoffs.
15.5 Melee: light and heavy attacks, directional swing hit detection with capsule sweeps, block and parry window, stamina costs, stagger, knockback, finisher on downed zombies.
15.6 Ranged: aim down sights, hitscan for firearms with simulated bullet drop on rifles above 100 m, arrows are physical projectiles with gravity and stick in targets, headshot detection by hit zones.
15.7 Ammo: arrows (stone, flint, iron, fire), bolts, 9mm, .357, 12 gauge, 5.56, .308. Crafted or found. Ammo is not unlimited; weapons jam when durability is low.
15.8 Armor: head, chest, legs, feet slots, weight and stamina penalty for heavy armor, protection values for slash, pierce, blunt, bite, cold, heat. Armor degrades.
15.9 Player stagger and hit reactions; screen effect on hit; directional damage indicator.
15.10 Gore setting: Off, Low, Normal, High. Default Normal.
15.11 Aim assist for gamepad, sensitivity curves, FOV slider.

---

## PART 16. ZOMBIES

16.1 **Core rule:** zombies scale with **player level** and **world tier**, and "evolve" in behavior, not just numbers.

16.2 **Zombie archetypes (v1, 9 types)**

| Type | Role | Notes |
|---|---|---|
| Walker | Basic | Slow, shambling, weak alone, dangerous in groups |
| Runner | Fast | Sprints at night, low health |
| Crawler | Ambush | Low profile, hides under cars and debris, grabs legs |
| Brute | Tank | High health and damage, slow, breaks wooden bases |
| Spitter | Ranged | Acid spit, damages armor and structures |
| Screamer | Support | Scream calls nearby hordes, high priority target |
| Stalker | Night hunter | Fast, only at night, flees light, hits and retreats |
| Armored | Elite | Armor plates, weak points, resists bullets, vulnerable to blunt |
| Mutant (boss) | Boss | Unique mechanics per boss, drops rare blueprints (3 bosses v1) |

16.3 **Tier bands by player level**

| Player level | Zombie tier | Unlocked behavior and appearance |
|---|---|---|
| 1 to 9 | Tier 1 Fresh | Walkers, Runners at night only |
| 10 to 19 | Tier 2 Hardened | Crawlers, Brutes, packs of 5 to 10, open doors |
| 20 to 29 | Tier 3 Mutated | Spitters, Screamers, climb low walls, rare armored |
| 30 to 39 | Tier 4 Evolved | Stalkers, smarter pathing, flank, react to light and noise better |
| 40 to 49 | Tier 5 Apex | Armored common, hordes of 20 to 40, break stone walls slowly |
| 50 to 60 | Tier 6 Ancient | Elite mutated variants, regenerate, boss variants roam |

Appearance changes by tier through **material overlays, armor attachments, glow, skin damage decals** on the same few base meshes to keep size small.

16.4 **Stat scaling formulas**
* `health = baseHealth * (1 + 0.14 * (level - 1)) * tierMult` where tierMult is 1.0, 1.3, 1.7, 2.2, 3.0, 4.0 for tiers 1 to 6.
* `damage = baseDamage * (1 + 0.08 * (level - 1)) * tierMult` capped so the player with proper gear can survive 4 hits (adjust by difficulty).
* `speed` increases only through type and tier steps, never continuously.
* Difficulty presets multiply these. **Zombies must be "difficult to kill" but fair:** armor, weak points, stagger resistance, regeneration and numbers create difficulty, not infinite health sponges. Max time to kill a standard zombie with an appropriate weapon is about 3 to 6 seconds in melee, 1 to 3 shots at the player's tier.

16.5 **AI design**
* Perception: sight cone (distance 25 m day, 15 m night, doubled by light), hearing (noise events), smell (blood, cooked food within 20 m, tier 3+).
* States: Idle, Wander, Investigate (go to last noise), Chase, Attack, Search (lost target), Horde Follow, Climb, Stunned, Dead. Behavior tree or hierarchical state machine; keep per zombie cost tiny (below 0.05 ms average).
* Navigation: NavMesh agents for near zombies; **simulation LOD**: far zombies use simple steering or are not simulated at all; beyond 120 m become statistical "density" and are spawned only when the player gets near.
* Hordes: a horde has a leader, members follow with formation noise; hordes patrol POIs, migrate at night toward noise sources and player bases (raids).
* Doors and barricades: zombies attack barriers; wood breaks fast, stone slowly, metal very slowly (tier dependent).
* Group alert: screams and gunshots propagate alerts to nearby zombies.

16.6 **Spawn Director**
* Maintains a **budget of active zombies** (default 60 near player, tuned per quality: Low 30, Medium 60, High 100) and a density map per biome and POI.
* Spawn rules: outside camera view, minimum 40 m from player, on NavMesh, not in safe zones, tier by player level, count by time of day and biome threat (urban high, forest medium, snow low, desert medium, swamp high).
* Despawn: beyond 150 m or when not seen for 60 s.
* Special events: horde nights every 7 game days (announced by radio or sound cues), POI guardians (fixed), roaming bosses.

16.7 **Animation and rendering:** shared humanoid rig, 6 to 8 body meshes per zombie type with material variation; GPU animation instancing for far zombies; ragdoll on death with pooled ragdolls (max 20 at a time); LOD0 15k tris, LOD1 6k, LOD2 2k, LOD3 600.

16.8 **Loot:** zombies drop cloth, scrap, rare items by type. Bosses drop blueprints.
16.9 **Sound:** unique idle, alert, attack, pain, death sounds per type, directional so players can locate them.

---

## PART 17. WILDLIFE

17.1 Species list (v1 minimum 16)
* Passive: rabbit, deer, boar, chicken, goat, fish, seagull, crab, frog.
* Neutral/defensive: moose, bison, crocodile (swamp) when approached, snake (poison).
* Predators: wolf (pack), bear, mountain lion, scorpion (desert), polar bear (snow, rare).
17.2 Behaviors by archetype: Skittish (flee), Herd (group movement, leader), Neutral (attack if harmed), Predator (hunt player at hunger, stalk then rush, ambush at night), Aquatic (stay in water).
17.3 Daily routines: sleep at night (some), drink at water, graze, wander between zones.
17.4 Drops: meat (raw), hide, fur, bone, fat, feathers. Butchering time by tool.
17.5 Simulation: only within 200 m of the player; spawn by biome density tables; pooled.
17.6 Taming (optional v1.1): feed passive animals to tame (dog companion with fetch and defend, horse mount). Reserve data fields now: `tameable`, `mountable`.
17.7 Fishing: rod, bait, time of day tables, fish types with sizes.

---

## PART 18. VEHICLES AND TRAVEL (Phase 17 scope)

18.1 Raft (water), bicycle, off road truck. Fuel, repair with scrap, storage 20 slots in the truck, headlights, horn, damage zones.
18.2 Arcade-realistic physics with wheel colliders; keep simple and stable; speed limit 90 km/h; terrain streaming must handle vehicle speed (prefetch ahead along velocity vector).
18.3 Save position, fuel, damage, contents.

---

## PART 19. PROGRESSION

19.1 XP sources: gathering, crafting, kills (scaled by tier), discovering POIs, completing quests, surviving days.
19.2 Level curve: `xpToNext(level) = 100 * level^1.6` rounded; max level 60.
19.3 Each level: +1 skill point; every 5 levels: +1 perk point.
19.4 **Skill trees (5)**
* Survival: lower hunger/thirst drain, better temperature resistance, foraging yield, medicine effects.
* Crafting: faster craft, material savings, unlock higher tier recipes, repair efficiency.
* Combat: damage, stamina efficiency, reload speed, headshot bonus, armor mastery.
* Building: build cost reduction, integrity bonus, faster upgrade, turret tech.
* Stealth: lower noise, sneak speed, zombie detection reduction, backstab damage.
19.5 Tech unlocks gated by level and by **research points** (documents, lab items).
19.6 Perks are passive, sample: Iron Stomach, Lumberjack, Marksman, Packrat, Night Eyes, Quick Hands, Cold Blooded.
19.7 Respec at a late game station (limited).
19.8 Level also drives zombie tier (Part 16) and world tier for loot.

---

## PART 20. GAME MODES

| Feature | Story | Survival | Free |
|---|---|---|---|
| Main quest line | Yes | No (side events only) | No |
| Survival stats | Yes (tunable) | Yes (hardcore options) | Off |
| Zombies | Yes | Yes | Optional toggle |
| Death penalty | Corpse backpack | Corpse backpack or permadeath | None |
| Resources | Normal | Normal | Unlimited |
| Building costs | Yes | Yes | None, instant |
| Fly camera | No | No | Yes |
| Time control | No | No | Yes (set time, speed, weather) |
| Spawn tools | No | No | Yes (spawn items, creatures, zombies) |
| Saves | 3 slots + autosave | 3 slots + autosave | 3 slots + autosave |

* Each mode has its own save data and flag set; a Free Mode world cannot award achievements.
* Mode is chosen at new game; Story Mode can unlock "Continue in Survival" after the ending (see Part 22).

---

## PART 21. STORY, QUESTS, CUTSCENES

21.1 **Status:** The Owner will supply the full story, characters, locations and cutscene videos. The Builder builds the **story engine** and fills it with clearly marked placeholder quests. **Do not write final story content.**
21.2 **Quest system (data driven)**
* `SO_Quest`: id, title, description, chapter, prerequisites, objectives (list), rewards, on start events, on complete events, map markers, failure conditions, optional timers.
* Objective types: Go To (zone), Collect (item x count), Craft, Build (piece), Kill (type x count), Talk To (NPC), Interact (object), Survive (days), Discover (POI), Use Item, Deliver Item, Escort (v1.1), Custom Event.
* Chapters and acts for structure; quest state machine saved per player.
* Quest log UI with tracking, marker on map and compass, journal entries, collected lore documents.
21.3 **Dialogue system:** node graph data (JSON or ScriptableObject), speaker, text, choices, conditions (quest state, items, skills), actions (give item, start quest, set flag). Voice lines optional (AudioClip reference). Subtitle always on option. Camera framing for conversations.
21.4 **NPCs:** survivors at settlements, traders (barter currency: scrap or bottle caps), quest givers, companions (v1.1). Schedules by time of day, simple needs, idle animations. Placeholder NPC models reuse the player rig.
21.5 **Cutscenes**
* Type A: **Owner videos** (MP4). Stored in `Assets/_Game/StreamingAssets/Cutscenes/`. Played by `CutscenePlayer` using Unity `VideoPlayer` full screen with a skip (hold ESC), subtitles from an `.srt` with the same name, audio routed through the mixer. Format: H.264, 1920 by 1080 (or 2560 by 1440), 24 or 30 fps, AAC stereo. Naming: `CS_<chapter>_<number>_<slug>.mp4`, for example `CS_01_001_intro.mp4`.
* Type B: **Real time cutscenes** with Timeline and Cinemachine using in game characters. Placeholder camera cutscenes are acceptable until the Owner decides.
* Trigger via quest events or world triggers: `PlayCutscene(id)`. State flag "seen" saved. Replay from the main menu "Story Gallery".
* Preload next video during gameplay to avoid hitches; pause game and survival ticking while a cutscene plays.
* Placeholders: black screen with text "CUTSCENE PLACEHOLDER: <id>" and a short timer so the flow is testable.
21.6 **Ending:** story ending credits cutscene, then "Continue Playing" restores the world with **Post Story** state: more events and endless mode (Part 22).
21.7 **Lore items:** collectible documents, audio logs, graffiti decals; all data driven.
21.8 **Intake:** when the Owner provides the story, convert it using the template in Appendix C into quest and dialogue assets. Keep story text in `/Assets/_Game/Data/Story/*.json` for easy editing by the Owner.

---

## PART 22. REPLAYABILITY ("never boring after the mission")

22.1 **Dynamic events** (random, with cooldowns, scaled by player level): supply drop (flare, race zombies for loot), horde night, trader caravan, distress signal (rescue survivor), bandit camp raid (human enemies v1.1 flag), storm of the century (extreme weather), wildlife migration, meteor shower (rare materials), outbreak zone (infected area with timer).
22.2 **Base raids:** zombie waves target large bases; strength by player level and base wealth; rewards for successful defense; turrets and traps matter.
22.3 **Procedural bunkers and dungeons:** modular room kits assembled by seed, scaled loot, boss at the end, 30 unique layouts through combinations.
22.4 **Bounty board and contracts:** repeatable quests from traders (hunt a boss, gather 50 iron, clear a POI).
22.5 **Seasons and world tier:** after the story, "World Tier +1" increases loot quality and zombie variants; each tier resets POIs.
22.6 **New Game Plus:** keep skills, restart the map with higher world tier and new modifiers.
22.7 **Endless mode:** infinite days with escalating threats and a leaderboard (local only).
22.8 **Achievements:** local list of 60 achievements (no online).
22.9 **Building goals:** blueprint challenge, cartographer (discover all POIs), collector (all items), survivor (reach day 100).
22.10 **Modifiers:** optional run modifiers (night only, low resources, fast zombies) for challenge.

---

## PART 23. UI AND UX

23.1 Screens: main menu (continue, new game, load, settings, story gallery, credits, quit), new game wizard, HUD, inventory, crafting, build menu, map, journal, skills, pause, death, loading, settings.
23.2 HUD: compact bars (health, hunger, thirst, stamina), temperature indicator, compass, minimap (optional), hotbar, interaction prompt, quest tracker, ammo, damage indicator, status effect icons, time and day.
23.3 Style: clean, readable, semi transparent dark panels, one accent color (decided with the Owner), icon based with text on hover.
23.4 Accessibility: UI scale (75 to 150%), colorblind palettes, subtitles with size, toggle hold actions, remappable keys, reduce screen shake, no flashing option.
23.5 Resolution support from 1280 by 720 to 3840 by 2160, ultrawide safe, UI anchors.
23.6 Controller support for all menus. Prompts switch icons automatically (keyboard vs Xbox/PlayStation style).
23.7 Tooltips for every item show stats and comparisons with the equipped item.
23.8 Tutorial: contextual hints in the first 30 minutes (can be disabled).

---

## PART 24. AUDIO

24.1 Mixer groups: Master, Music, SFX, Ambience, Voice, UI. Sliders in settings.
24.2 Ambience layers per biome and time of day (wind, insects, birds, night sounds, water), weather loops, indoor reverb zones.
24.3 Music: adaptive stems (calm exploration, tension, combat, night, menu, story themes). Use CC0 or purchased music; log licenses.
24.4 SFX: surface footsteps (grass, dirt, sand, rock, wood, metal, snow, water), weapons, tools, building, crafting, UI, creature sounds, zombie sounds, impacts.
24.5 3D audio with occlusion (cheap raycast based), distance rolloff, doppler off for most.
24.6 Audio size budget: 1 to 4 GB total (OGG Vorbis, quality 5 to 6; long ambience streamed).

---

## PART 25. GRAPHICS AND ART DIRECTION

25.1 **Look:** realistic stylized survival, painterly PBR, rich saturated but grounded colors, strong silhouettes, cinematic lighting. "ARK level quality" means high mesh and texture quality for hero assets, dense lush vegetation, believable lighting, good water and weather. Ask the Owner for approval of a **vertical slice art test** (Phase 3) before mass producing assets.
25.2 Texture resolution: hero props 2048, terrain layers 2048 tiling, characters 2048 to 4096 body atlas, small props 512 to 1024. Pack ORM. Use texture streaming and mip bias in Low tier.
25.3 Polygon budgets (LOD0 triangles)

| Asset | LOD0 | Notes |
|---|---|---|
| Player character | 40k | Plus clothing |
| Zombie (near) | 15k | See 16.7 |
| Large creature | 25k | Bear |
| Medium creature | 12k | Wolf |
| Small creature | 3k | Rabbit |
| Tree (hero) | 12k | With LOD to billboard |
| Bush | 2k | |
| Rock (large) | 6k | |
| Building piece | 2 to 5k | |
| Weapon (first person) | 25k | |
| Vehicle | 60k | |

25.4 LOD: 4 levels plus billboard or impostor for trees; LOD bias per quality tier. Auto generate LODs in Blender with decimate in the asset pipeline.
25.5 Shaders: URP Shader Graph for terrain (height blend), vegetation (wind, translucency, distance fade), water (depth, foam, refraction), snow (accumulation), rain wetness on materials, damage decals, emissive.
25.6 Post processing per biome volumes (desert warm, swamp green fog, snow cold blue).
25.7 VFX Graph for fire, smoke, rain, snow, sandstorm, blood, sparks, impacts. Budget particles per quality tier.
25.8 Decals for blood, scorch, bullet holes with pooling.
25.9 Screenshot test cameras (Part 31.4) at defined spots and times of day to validate look after changes.

---

## PART 26. ASSET PIPELINE

26.1 **Sources, in order of preference**
1. **Created procedurally or modeled in Blender by the Builder** using Python scripts (`tools/blender/*.py`): rocks (displaced meshes), trees (geometry nodes or L-system scripts), building pieces (parametric), props, weapons (blockout then detail), caves (modules). Keep the script in the repo so assets can be regenerated.
2. **CC0 libraries:** Poly Haven (models, textures, HDRI), ambientCG (PBR textures), Kenney (props), Quaternius (low poly packs, many CC0), OpenGameArt (check license per item), Freesound (CC0 only), Mixamo animations (free with Adobe account, verify current terms for games).
3. **Sketchfab** models with CC0 or CC BY only (attribution recorded).
4. **AI generated meshes and textures** only for props, always cleaned in Blender; the Owner decides if AI assets are acceptable for release (flag in `docs/DECISIONS.md`).
5. **Unity Asset Store** free assets only if the license allows use outside the store; log them.
26.2 Download automation: the Builder may use scripts to fetch assets from sites that allow it. The Owner may need to approve or manually download from sites that block bots.
26.3 **Import settings** (enforced by an `AssetPostprocessor`): meshes (read/write off, optimize, generate colliders only where needed, normals import), textures (compress with ASTC or BC7 by platform; max sizes by folder), audio (Vorbis, streaming for clips over 10 s), animation (humanoid rig, loop flags).
26.4 **Blender to Unity:** export FBX or glTF; correct scale (1 unit = 1 m), forward axis, apply transforms, pivot at the base, name per Part 4.4. Include LOD groups via `_LOD0`, `_LOD1` naming.
26.5 **Material instances:** limit unique materials; use atlases and shared materials; keep shader variants low.
26.6 **License log:** `docs/ASSET_LICENSES.md` table: Asset, source URL, author, license, attribution text, date added, used in. Generate an in game credits file from it.
26.7 **Master asset list** (see Appendix D for counts). The Builder tracks completion in `docs/ASSET_STATUS.md` (not started, blockout, final, approved).
26.8 Placeholder policy: until final art exists, use clean greybox or low detail placeholders so systems can be tested, then replace in later passes. Do not block systems on art.

---

## PART 27. PERFORMANCE

27.1 **Targets**
| Tier | Hardware | Resolution | FPS |
|---|---|---|---|
| Low | GTX 1050 Ti / integrated, 8 GB RAM | 1080p (render scale 75%) | 30 |
| Medium | GTX 1660 / RTX 3050, 16 GB RAM | 1080p | 60 |
| High | RTX 3060 to 4060 | 1440p | 60 |
| Ultra | RTX 4070+ | 4K with upscaling | 60 |
Dev check on Mac M4 at Medium equivalent.
27.2 **Budgets (Medium, 60 FPS = 16.6 ms)**: CPU main thread 8 ms, render 6 ms, physics 1.5 ms, AI 1.5 ms (zombies and animals together), UI 0.5 ms. Draw calls under 3500 (GPU resident drawer helps), SetPass calls under 400, triangles under 6 million visible, texture memory under 3 GB, total RAM under 8 GB, VRAM under 6 GB.
27.3 **Techniques (mandatory)**
* Streaming tiles (Part 7), Addressables, async loading, never load on the main thread in a way that stalls.
* LOD and impostors, aggressive distance culling for small props, occlusion culling, GPU occlusion.
* Terrain: basemap distance, tree billboards, detail distance by quality, pixel error settings.
* Pooling everywhere; no `Instantiate` in hot paths; no garbage per frame in gameplay loops.
* Simulation LOD for AI (Part 16.5), update rates by distance.
* Job system and Burst for scatter, perception queries, integrity updates where it helps.
* Shadow cascade tuning, shadow distance limit, light count limits, baked or probe GI for static.
* Texture streaming and mipmap budget; compressed formats; atlases.
* Shader variant stripping and warm up on load.
* Physics: simple colliders, layer matrix, no mesh colliders on moving things.
27.4 **Profiling:** use Unity Profiler and Frame Debugger; record a **PERF_LOG** each phase. Provide an in game debug overlay (F3) with FPS, frame time, memory, active zombies, draw calls, tile status.
27.5 **Rule:** if a budget is exceeded, optimize or lower detail (2.2), never shrink the world.

---

## PART 28. SAVE AND LOAD

28.1 Save format: JSON for readability during development, compressed binary optional later; version number in every file for migration.
28.2 Contents: player (position, stats, inventory, equipment, skills, XP, discovered map), world (time, weather, day, seed, tile state: depleted nodes and respawn timers, placed buildings and containers, dropped items, killed unique entities, boss state), quests and flags, cutscenes seen, settings are separate.
28.3 Atomic write: write to `save.tmp`, verify, then rename; keep last 2 backups; autosave every 5 real minutes and on sleep, bed use, quit.
28.4 Only dynamic differences are saved (delta against procedural defaults) to keep saves small (target under 20 MB for large bases).
28.5 Save location: Windows `%LOCALAPPDATA%Low/<Company>/<Game>/Saves`. 3 manual slots + autosave slot per mode.
28.6 Tests: save/load roundtrip for every `ISaveable`; corrupted file handling shows a friendly message and uses the backup.

---

## PART 29. SETTINGS AND INPUT

29.1 Graphics: quality preset, resolution, fullscreen mode, VSync, frame cap, render scale and upscaling, shadows, texture quality, view distance, vegetation density, anti aliasing, SSAO, motion blur, bloom, FOV.
29.2 Audio sliders per group.
29.3 Controls: full rebinding for keyboard and mouse and gamepad, sensitivity, invert Y, hold vs toggle for crouch and sprint.
29.4 Gameplay: difficulty preset and sliders, gore, damage numbers, hints, autosave interval, units (metric/imperial for temperature).
29.5 Default keyboard: WASD move, Shift sprint, Ctrl crouch, Space jump, E interact, Tab inventory, C craft, B build, M map, J journal, K skills, F flashlight, R reload, 1 to 9 hotbar, Mouse L attack, Mouse R aim or block, Q and X lean left and right, F3 debug (dev builds), Esc pause.

---

## PART 30. PACKAGING, SIZE AND OFFLINE DISTRIBUTION

30.1 **Size budget (installed, Windows)**

| Content | Target | Ceiling |
|---|---|---|
| Engine runtime and code | 0.6 GB | 1 GB |
| Terrain data (about 40 land tiles) | 4 GB | 8 GB |
| Environment art (vegetation, rocks, props, textures) | 6 GB | 10 GB |
| Buildings and items | 1.5 GB | 3 GB |
| Characters, zombies, creatures and animations | 3 GB | 5 GB |
| Weapons | 1 GB | 2 GB |
| Vehicles | 0.7 GB | 1.5 GB |
| Audio | 2 GB | 4 GB |
| VFX and UI | 0.5 GB | 1 GB |
| Owner cutscene videos | 3 GB | 6 GB |
| **Total** | **about 22 GB** | **40 GB (2.7; row ceilings are per row, not summed)** |

Report the size after every asset heavy phase using a script `tools/size_report.py`.
30.2 Build: IL2CPP is NOT available when building Windows from Mac, so use **Mono** scripting backend for Windows builds from the Mac. Compress with LZ4. Strip unused code. Create `Builds/Windows/<Game>.exe`.
30.3 Packaging: zip with 7z/zip64 splitting into parts of 2 GB for easy download, or a simple launcher (optional) that downloads and verifies files with hashes. Include `README.txt` and the licenses file.
30.4 **Hosting (Owner plan): Cloudflare R2**: bucket for installers, public custom domain (not the default r2.dev link), version folders, a `latest.json` manifest with version, size, sha256. Cloudflare Pages for the landing page. R2 has no download bandwidth fees; storage above 10 GB costs about $0.015 per GB per month. Alternative: itch.io or Steam.
30.5 **Updating:** simple patcher (v1.1) or full re-download. Keep save compatibility via version migration.
30.6 Windows SmartScreen will warn about an unsigned exe. Explain in the download page; code signing is optional and costs money.
30.7 Anti piracy and DRM: none for v1.
30.8 macOS build is optional, notarization requires an Apple Developer account; skip for v1 unless the Owner decides.

---

## PART 31. TESTING AND QA

31.1 **Automated:** EditMode tests (math, data validation, recipes, save serialization, integrity graph, zombie scaling formulas, quest state machine). PlayMode tests (movement, inventory interactions, harvest, crafting queue, build place and remove, damage, AI smoke test, streaming loads/unloads, save roundtrip).
31.2 **Data validation tool (`ValidateAssets`):** every item has an icon and prefab, every recipe references existing items, every quest references existing NPCs and zones, no missing references, textures under size limits, no duplicate IDs.
31.3 **Soak tests:** automated 60 minute run with a scripted player walking across all tiles, harvesting, building, fighting; fails on memory growth above 10% per hour, exceptions, NavMesh errors or FPS below 30.
31.4 **Screenshot tool:** `ScreenshotRunner` loads named camera presets (biome vistas, POIs, base, night, weather) and writes PNGs to `/docs/screenshots/` for the Owner and Builder to review. Run after any visual change.
31.5 **Manual QA checklist (Owner)**
* New game in each mode works, tutorial hints appear.
* Survive 3 in game days using only found and crafted items.
* Every biome reachable, temperature effects visible.
* Build a base with every tier and have a raid test it.
* Save, quit, load, everything intact.
* Run to every corner of the map, no void or stuck spots, no invisible walls except at the sea edge.
* Fight each zombie type at three player levels, tiers feel different.
* Play every placeholder quest and cutscene.
* Change every setting and verify it applies.
* Low spec test on a weak PC.
31.6 Bug tracking: `docs/BUGS.md` with severity (blocker, major, minor, polish), status and repro steps. Zero blockers and majors for release.
31.7 Crash handling: catch exceptions at boundaries, log to a rolling file, show a friendly dialog with the log path.

---

## PART 32. RISKS AND MITIGATIONS

| Risk | Impact | Mitigation |
|---|---|---|
| Scope is very large | Never finishes | Strict phases, vertical slice first, ship playable at every phase, cut optional features (vehicles, taming) before cutting core |
| 8 km² map costs performance | Low FPS | Tile streaming, culling, LOD, impostors, lower detail not map size (2.2) |
| Dev machine RAM or disk is limited | Slow editor | Work in tile scenes, close tiles in editor, keep Library on the SSD, use Medium preview quality on the Mac |
| Asset licensing mistakes | Legal | License log, CC0 first, review before release |
| Mixed art quality from many sources | Ugly game | Art bible, material and color grading unification, curated list, Owner approves vertical slice |
| AI Builder cannot see or feel the game | Hidden problems | Screenshot tool, tests, soak tests, Owner playtests every phase |
| Unity compile or package conflicts | Blocked | Pin packages, commit often, never upgrade Unity mid project without Owner approval |
| Save corruption | Player trust | Atomic writes and backups, version migration, tests |
| Build size grows | Download cost | Size report each phase, compression, texture budgets |
| Zombie AI too expensive | FPS drops | Sim LOD, budgets, pooling, update rates |
| Windows build from Mac issues | Cannot ship | Test the Windows build early in Phase 0 and every phase, test on a real Windows PC regularly |

---

## PART 33. BACKLOG (after v1.0)

Co-op multiplayer, farming and cooking depth, animal taming and mounts, companions, seasons fully, radiation and hazard zones, more weapons, base defense AI, mod support, Steam release prep, controller haptics, additional islands, DLC story chapters, photo mode, localization.

---

## APPENDIX A. DATA SCHEMAS (ScriptableObject or JSON)

```
Item {
  string id;               // "iron_ingot"
  string displayName;
  Sprite icon;
  GameObject worldPrefab;
  ItemCategory category;
  float weightKg;
  int maxStack;
  int tier;                // 0..4
  Rarity rarity;
  float maxDurability;     // 0 means none
  string[] tags;
  ItemEffect[] effects;    // eat, drink, heal, apply status
  ToolStats tool;          // optional
  WeaponStats weapon;      // optional
  ArmorStats armor;        // optional
  int value;
}

Recipe {
  string id;
  string station;          // "workbench"
  ItemStack[] inputs;
  ItemStack[] outputs;
  float craftSeconds;
  int requiredLevel;
  string blueprintItemId;  // optional unlock
  string[] tags;
}

ZombieType {
  string id; GameObject[] bodyVariants; float baseHealth, baseDamage, baseSpeed;
  float sightDay, sightNight, hearing, smell;
  Tier[] tierOverrides;    // material overlay, attachments, abilities
  LootTable loot; AudioSet sounds; AIProfile ai;
}

CreatureType {
  string id; Archetype archetype; float health, damage, speed;
  BiomeSpawn[] spawns; LootTable drops; bool tameable, mountable;
}

Quest {
  string id; string title; string chapter; string[] prerequisites;
  Objective[] objectives; Reward[] rewards;
  string[] onStartEvents, onCompleteEvents;
}

Biome {
  string id; Color maskColor; TerrainLayer[] layers;
  ScatterRule[] flora, rocks, ores; WeatherTable weather;
  Vector2 tempDayRange, tempNightRange; float zombieThreat;
}
```

---

## APPENDIX B. PHASE PROMPTS (the Owner pastes these into Claude Code, one at a time)

**Start of project**
"Read GAME_BIBLE.md fully. Create CLAUDE.md from Part 5. Execute PHASE 0. Do not start Phase 1 until Phase 0 'Done when' is verified. Update docs/PROGRESS.md."

**Each next phase**
"Read docs/PROGRESS.md and GAME_BIBLE.md. Execute PHASE N exactly as written, including tests and docs. Record performance in docs/PERF_LOG.md and asset sizes with tools/size_report.py. List anything you need from me in docs/OWNER_TODO.md. Stop at the end of the phase."

**Asset generation sessions**
"Using Part 26 and Appendix D, generate or source the next batch of assets for <category>. Log every license. Update docs/ASSET_STATUS.md. Run ValidateAssets."

**Bug fix sessions**
"Here are the bugs I found: <list>. Reproduce, fix, add a regression test, update docs/BUGS.md."

---

## APPENDIX C. STORY INTAKE TEMPLATE (the Owner fills this in later)

```
TITLE:
SETTING (where and when):
PREMISE (3 sentences):
PROTAGONIST (name, background, voice):
ALLIES (name, role, personality, where they live):
ANTAGONISTS / THREATS:
WORLD LORE (what happened to the world):
THEMES AND TONE:
ENDING(S):

CHAPTERS:
  Chapter 1: <name>
    Goal:
    Location(s) (by POI name):
    Quests: 1) ... 2) ... 3) ...
    Characters introduced:
    Cutscenes: <id and description>
    Player power level expected:
  Chapter 2: ...

CUTSCENE LIST:
  CS_01_001_intro   | when it plays | length | owner video or real time
  ...

NPC LIST:
  Name | role | location | schedule | dialogue notes

LORE DOCUMENTS / AUDIO LOGS:
  id | title | text | where found
```

The Builder converts this into quest, dialogue, NPC and cutscene data in `/Assets/_Game/Data/Story/`.

---

## APPENDIX D. MASTER ASSET LIST (minimum counts for v1.0)

| Category | Count | Notes |
|---|---|---|
| Terrain layers | 24 | 8 per tile max, reused by biome |
| Trees | 16 species/variants (4 each of 4 types) + 4 snow + 3 desert + 3 swamp | LODs and billboards |
| Bushes and plants | 40 | Include berry, fiber, herbs, mushrooms |
| Grass and flowers | 20 | |
| Rocks and cliffs | 30 | + ore nodes 8 types |
| Props (world) | 250 | Furniture, vehicles wrecks, signs, crates, barrels, farm items |
| Buildings (POI shells) | 40 | Modular kits plus unique hero buildings |
| Building pieces (player) | 22 shapes x 4 tiers | Shared meshes with material tiers |
| Stations and furniture | 30 | |
| Items (inventory models) | 300 | Many small, share textures |
| Weapons | 24 | + attachments |
| Armor and clothing | 40 pieces | |
| Player character parts | 1 base body, 8 hair, 6 faces | |
| Zombie bodies | 9 types x 6 variants = 54 meshes | Overlays for tiers |
| Creatures | 16 species | Animations each |
| NPC characters | 12 | |
| Vehicles | 3 | |
| Animations | player 120, zombie 60 per rig, animals 15 per species | Mixamo plus authored |
| VFX | 60 effects | |
| Audio | 1500 clips | SFX, ambience, music |
| UI icons | 500+ | Generated or drawn |
| Skyboxes, HDRIs | 8 | |

---

## APPENDIX E. EVERYTHING THE OWNER MUST PROVIDE OR DO

* Install the tools (the install list in chat) and keep Unity closed when the Builder runs batch commands.
* Create the private GitHub repository; set a second backup for `/SourceArt` (Samsung SSD plus cloud).
* Name the game and choose an accent color.
* Provide the story using Appendix C.
* Produce cutscene videos and drop them in `StreamingAssets/Cutscenes/` with the naming rule.
* Approve the **vertical slice art test** after Phase 3.
* Playtest after every phase and report issues (screenshots and console logs help).
* Decide on AI generated assets policy (26.1 item 4).
* Test the Windows build on a real Windows PC at least once per few phases.
* Decide the hosting and release plan (30.4).

---

## APPENDIX F. DEFINITION OF DONE FOR v1.0

* Phases 0 to 20 complete.
* All six biomes plus coast and ruined town exist across the full 8.0 km² island with 40 or more POIs.
* Story Mode, Survival Mode, Free Mode all playable start to finish.
* Zombie tier scaling to level 60 working; 9 zombie types, 3 bosses.
* At least 24 weapons, 250 recipes, 300 items, 16 species.
* Freeform building with four tiers and structural integrity.
* Day and night, weather, temperature and survival stats working.
* Save and load verified, 3 slots plus autosave.
* Performance targets met on Medium (60 FPS) and Low (30 FPS).
* Windows build under 40 GB (target 20 GB), runs offline.
* Licenses logged, credits included, zero blocker bugs.

END OF DOCUMENT
