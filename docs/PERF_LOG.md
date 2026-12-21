# Performance Log

Budgets (Medium, 16.6 ms): CPU main 8 ms, render 6 ms, physics 1.5 ms, AI 1.5 ms, UI 0.5 ms. Draw calls < 3500, SetPass < 400, RAM < 8 GB, VRAM < 6 GB.

| Date | Phase | Scene | Hardware | Quality | Avg ms | 1% low ms | RAM | VRAM | Draw calls | Notes |
|---|---|---|---|---|---|---|---|---|---|---|

## 2026-12-11 Island first pass (Mac, batch tools)
* World generation: 17 s for 48 land tiles. Per tile: 257² heightmap, 128² splat (7 layers), about 480 KB of terrain data.
* Streaming: at most 9 tiles loaded (about 4 MB of terrain data) plus 48 far proxy meshes (33² vertices each, one shared material).
* FPS and memory in a player build: not measured yet (needs a run on the target PC; OWNER_TODO).

## 2026-12-11 Island detail pass (Mac, batch tools)
* World generation: 19 s; preview map: 4 s. 59,770 scattered props over 48 tiles (busiest forest tiles about 3,000). Props: 40 to 300 triangles each, instanced terrain trees, 400 m draw distance.
* Windows build: 106.9 MB (was 104.7 MB). FPS still needs a run on the target PC (OWNER_TODO).


## 2026-12-11 Detailed tropical island (Mac, batch tools)
* World generation: 43 s for 49 land tiles; 52,440 trees and rocks (palms 800, canopy trees 700, scans 1,500 to 2,200 triangles with LOD cull at 1.5% screen height), 450 m tree distance. Per tile: 256² splat over 8 layers, 256² detail cells (grass, ferns, plants, pebbles; instanced, 90 m).
* Mac build: 186.5 MB (was about 107). Frame time not measured: needs a run on the target PC (OWNER_TODO).

## 2026-12-11 Location buildings (Mac, batch tools)
* 140 buildings, one combined mesh each (one draw per material, static batching, LOD cull at 0.6% screen height), 18 MB of mesh assets; 11 building textures at 1k (13 MB source JPGs). World generation still about 45 s. Mac build 208.9 MB (was 186.5).
* Frame time not measured: needs a run on the target PC (OWNER_TODO).

## 2026-12-11 Building interiors (Mac, batch tools)
* 88 enterable buildings with floors, stairs and furniture; mesh colliders on those. Building meshes 118 MB of assets (was 18 MB; largest: Island Plaza mall 14.8 MB, Grand Hotel 13 MB). Mac build 228.2 MB (was 208.9).
* Interiors are lit by ambient light only (no probes or baked GI yet). Frame time not measured: needs a run on the target PC (OWNER_TODO).

## 2026-12-11 Interior lighting and detail (Mac, batch tools)
* Building meshes 76 MB (was 118: glass split out, goods merged); interior models and maps 40 MB; probe volume data 39 MB (debug support data deleted after the bake); reflection probes 64 px per building. 6,293 prop instances (static, instanced materials, LOD cull). Bake: about 75 s on the Mac GPU lightmapper.
* Frame time not measured: needs a run on the target PC (OWNER_TODO).

## 2026-12-11 Outdoor look (D-129)
* Grass detail cells 1 m (was 2 m), up to about 9 tufts per m² in grassland, draw distance 110 m. Terrain data 71 MB (was 50 MB).
* HDRI sky 4k (no mips). Mac build 318 MB. Player smoke: 11,267 renderer materials, 0 broken.
* Frame time not measured on hardware yet (Owner playtest).

## 2026-12-11 Clothed characters (D-135)
* 13 character FBX files 18 MB in all, 27k to 39k triangles each (body hidden under clothes is deleted). Textures 91 MB on disk (living and zombie sets, 2k max, JPEG where no alpha).
* Island crowds stay asleep beyond 170 m; LODs pending (B-025). Frame time not measured on hardware yet (Owner playtest).

## 2026-12-11 Island milestone 4 (D-144)
* World build 110 s; 174 location buildings, 16 roads 10.2 km, 83,151 trees and rocks. Building meshes 85 MB, terrain data 95 MB, map texture 164 KB.
* Rain is one particle system (max 6,000 particles) following the camera. Frame time not measured on hardware yet (Owner playtest).

## 2026-12-12 Island city (D-146)
* World build about 300 s; 483 places (1256 meshes) plus 829 city buildings from 36 prefabs (3 MB), 158 streets, 10 stations, 9 tunnels. Light bake 401 s (city kept out of the GPU bake).
* Data: building meshes 233 MB, terrain 224 MB (1024 detail resolution for 5x grass), world data 525 MB in all. Frame time not measured on hardware yet (Owner playtest).

## 2026-12-12 Lived-in city (D-147)
* World build 1017 s (was about 300), light bake 1176 s. 3014 city lots from 52 prefabs (City data 77 MB); Island scene file 120 MB. Island scene load in PlayMode about 90 to 200 s.
* Thousands of furnished rooms and switchable (off by default) point lights all live in the Island scene; interior streaming is B-045. Frame time not measured on hardware yet (Owner playtest).

## 2026-12-12 Small items, posters and story chapters 6 to 8 (D-149, D-150)
* Building meshes 3.7 GB on disk as text (Island Plaza 727 MB, 6.6 million vertices), terrain 214 MB, light bake data 66 MB, Island scene file 119 MB. Mesh memory is a risk: see B-049. Frame time not measured on hardware yet (Owner playtest).

## 2026-12-12 Grassland cities and own grass drawing (D-155)
* Development Mac (M4), editor, 1600 x 900: all grass 3 to 34 ms per frame (terrain details before: 15 to 78 ms). Whole frame 16 to 186 ms, mostly buildings (B-052).
* World data 4.4 GB (buildings 4.0 GB, city 112 MB, terrain about 190 MB, light 66 MB); world scenes about 230 MB. World build about 28 min, light bake 45 min, Mac build 23 min and 1515 MB.
* Frame time in a player build: not measured yet.

## 2026-12-15 Whole island open (D-156)
* Light bake 2512 s for 202 buildings. Lowest free space on the internal disk during the bake 11.4 GB, from 26 GB at the start; two earlier tries that started with 6.6 and 7.2 GB free were killed by macOS (B-053).
* EditMode about 5 min, PlayMode 15 min, Mac build 20 min and 1518 MB.
* Frame time in a player build: not measured yet.

## 2026-12-16 Player build, rooms loaded near the player, frame guard (D-157 to D-160)
* First real numbers: Mac mini M4 (10 core GPU, 16 GB), own player build, 1920 x 1080, `-perfTour` at 10 spots standing and walking plus two drives.
* Mean frame: thick jungle 20 to 29 ms (35 to 49 fps), meadow 24 ms, villas 17 to 22 ms, city 11 to 12 ms (about 87 fps), drives 14 and 18 ms. Slowest mean 28.5 ms (35 fps). One frame of about 9,450 took longer than 33 ms (34.4 ms).
* The picture stayed at full resolution in every spot; the guard only used lighter far trees. Without the guard the thickest jungle takes 31 to 38 ms.
* Costs in the thickest jungle: trees and plants about 20 ms, grass about 10 ms, ambient occlusion about 2 ms.
* Memory 1.7 to 2.0 GB. Mac build 1653 MB in 16 min. Numbers vary about 15% with the heat of the machine.
* Not measured: a Windows PC, and fights with many zombies.

## 2026-12-17 Infected Doctor coat (D-162)
* One coat, one frame: 0.32 ms of processor time, measured in the editor on the Mac mini M4. Not measured in a player build.
* Detail levels 249,000, 88,000 and 24,000 triangles. Art folder 54 MB.
* Not measured: several doctors at once on the island.

## 2026-12-20: third person player (D-163, D-164)
* Animation test scene, scripted run of about 17 s at 60 frames: worst frame 3.6 ms in the editor on the Mac mini M4 (includes filming). Not measured in a player build.
* Player character detail levels 310,000, 60,000 and 15,000 triangles; four 2K textures. Hero art folder about 55 MB (model 16 MB, idle source 25 MB).

## 2026-12-21 The app "After the Party" (D-166)
* Mac mini M4, 16 GB, 1920 x 1080 window, `-perfTour` at 8 spots standing and walking plus one drive (`Logs/perf_app`).
* Mean frame: thickest jungle 21 to 28 ms (36 to 47 fps), stormy meadow 25 ms, villas 18 to 23 ms, city 12 ms, golf resort 10 to 12 ms, snow mountain 13 to 15 ms, city drive 14 ms.
* One frame of about 8,000 took longer than 33 ms: 99.5 ms in the city drive. The picture went down to 0.90 size at two jungle spots while walking.
* Memory 2.0 to 2.3 GB. App 2035 MB, built in 25 min. Play ready about 50 s after the very first start, Test and Explore about 15 s on a later start. Loading is much slower while the window is not in front.
* Not measured: fights with many zombies, flying fast over the island, a Windows PC.
