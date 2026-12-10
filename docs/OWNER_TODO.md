# Owner TODO

## Blocking Phase 0 (Windows build)
- [ ] **Reformat the Samsung SSD to APFS** (D-106). This erases the WHOLE drive, including `Client Raw Files`.
  1. Push is done: the project is safe on GitHub (Logician0/AFTER-PARTY). Quit Unity and Unity Hub.
  2. Copy everything else on the drive (about 185 GB, e.g. `Client Raw Files`) to another drive or cloud. The internal drive only has about 23 GB free, so it cannot hold it.
  3. Disk Utility > View > Show All Devices > select the Samsung **device** (not the volume) > Erase > Format **APFS**, Scheme **GUID Partition Map**, name `Samsung 512`.
  4. Copy your files back. Then tell the Builder; it will re-clone the project onto the drive.

## Playtest (Milestone 1)
- [ ] Open the project in Unity 6000.7.0f1, open `Assets/_Game/Scenes/Boot/Boot.unity` and press Play. Report how movement, camera and the mansion feel.

## Later
- [ ] Put the updated design document (8 km², first person, mansion story) in the project folder.
- [ ] Name the game and choose a UI accent colour.
- [ ] Provide the story (Bible Appendix C), character reference sheets, cutscene videos.
- [ ] Decide the AI generated asset policy (Bible 26.1 item 4).
- [ ] Approve the vertical slice art test after Phase 3.
