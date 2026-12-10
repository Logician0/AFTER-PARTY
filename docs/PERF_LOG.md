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
