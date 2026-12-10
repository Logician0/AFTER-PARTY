# Progress

**Current phase:** 0 (Project setup). Everything done except the Windows build, which is blocked by the exFAT drive (DECISIONS D-106).

## Done (2026-12-10)
* Unity 6000.7.0f1 (6.7 LTS) project created from the URP template, in `/Volumes/Samsung 512/OpenWorldSurvival`.
* Packages pinned in `Packages/manifest.json`: URP 17.7, Input System 6.7, Cinemachine 6.7, Timeline 6.7, Addressables 5.0, AI Navigation 2.0.17, Burst 2.0, Collections 6.7, Mathematics 1.4, VFX Graph 17.7, uGUI 2.7, Test Framework 1.9.
* `BuildTools.SetupProject`: Boot, MainMenu, Test scenes in the build list; product `GAME_NAME`; Mono backend; linear colour; quality tiers Low/Medium/High/Ultra (Forward+, GPU Resident Drawer, GPU occlusion culling, STP).
* Compile: 0 errors, 0 warnings. EditMode tests 3/3 pass, PlayMode 1/1 pass.
* Docs, CLAUDE.md, folder layout, LFS rules, `tools/unity.sh`, `tools/size_report.py`.
* Spec changes logged: first person camera, 8 km² irregular island (D-101 to D-104).

## Broken / blocked
* `tools/unity.sh build-win` and `build-mac` fail on exFAT (D-106). Unblocks when the SSD is APFS.

## Next
1. Owner reformats the SSD to APFS (docs/OWNER_TODO.md), then re-clones this repo onto it.
2. Rerun `tools/unity.sh build-win` and `build-mac`, record size with `tools/size_report.py`, close Phase 0.
3. Phase 1: first person character, camera, input.
