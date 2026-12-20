# Owner TODO

## Phase 0
- [ ] Run `Builds/Windows/GAME_NAME.exe` on a real Windows PC and report whether it starts (D-117).

## Playtest (Milestones 1 to 4)
- [ ] Open the project in Unity 6000.7.0f1, open `Assets/_Game/Scenes/Boot/Boot.unity` and press Play. Report how movement, camera, zombies, weapons and the CCTV console feel.

## Island review
- [ ] Look at `docs/screenshots/island_preview.png` (top down map) and the `island_*.png` shots. Tell the Builder what to change in the shape (bays, mountains, where the mansion sits). A biome mask image can replace the generated layout.

## Cutscenes and art for the master spec (no rush, the game plays without them)
- [ ] Drop finished videos into `Assets/StreamingAssets/Cutscenes/` with the exact paths from the spec, e.g. `Act_01_The_Last_Party/CS_001_The_Experiment.mp4`. 36 video slots; each plays automatically and the caption card is used until then.
- [ ] Character reference sheets (Adrian, Marcus, Elena, Isabelle, Victor, Maya, Lucas, Captain Daniel, Kellerman and the roster).
- [ ] Playtest the mansion slice M01 to M05 and say what feels wrong (layout of the service wing, where the ten parts are, the driving).

## Now
- [ ] Player character (D-164): open https://www.cgtrader.com/items/6099796 and tell me the license line (for example "Royalty Free") and whether it says "No AI" or "Editorial". Needed before release.
- [ ] Better player animations (B-055): sign in at mixamo.com with your free Adobe account and download the clips I list, as FBX for Unity, "Without Skin", 30 fps. Put them in Character_Production/09_Base_Meshes/Leather_Jacket_Man/mixamo.
- [ ] Try the player: open Unity, menu Game > Dev > Open Animation Test Scene, press Play. WASD move, Shift sprint, Ctrl crouch, Space jump, right mouse aim, V switch shoulder.

## Later
- [ ] Put the updated design document (8 km², first person, mansion story) in the project folder.
- [ ] Name the game and choose a UI accent colour.
- [ ] Provide the story (Bible Appendix C), character reference sheets, cutscene videos.
- [ ] Decide the AI generated asset policy (Bible 26.1 item 4).
- [ ] Approve the vertical slice art test after Phase 3.
- [ ] Optional: sign in to Sketchfab in the app's browser if you want more models from there (doors, walkie talkie, breaker panel, G-class car; all CC Attribution).
- [ ] Check that the service which made the 3D character models allows use in a released game (needed before release for the Infected Doctor and every other generated character, D-162).
