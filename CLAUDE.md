# CLAUDE.md

Open world zombie survival game, first person, 8 km² island (working title `GAME_NAME`, repo AFTER-PARTY). Unity 6000.7.0f1 (6.7 LTS), URP 17.7. Single source of truth: [GAME_BIBLE.md](GAME_BIBLE.md).
Owner: Suraj Kumar. Builder: Claude Code.

## Working rules (Game Bible Part 5)

1. Read `docs/PROGRESS.md` and `GAME_BIBLE.md` at the start of every session.
2. Work on **one phase at a time**. Each phase has "Done when" criteria. Do not claim done until each is verified.
3. After every meaningful change: compile (`tools/unity.sh compile`), run EditMode tests (`tools/unity.sh test-edit`), commit with a clear message.
4. Never leave the project in a non compiling state at the end of a session.
5. Never delete user data (Owner cutscenes, Owner story files, `/SourceArt`).
6. Prefer small, readable scripts. Comment public APIs. No dead code.
7. No placeholder `TODO` left without an entry in `docs/BACKLOG.md`.
8. Log every external asset in `docs/ASSET_LICENSES.md` at the moment it is imported (source URL, author, license, date).
9. Do not install packages, plugins or paid assets without logging them in `docs/DECISIONS.md`. Free and open licenses only unless the Owner approves.
10. Keep the repo size sane: compress textures, use LODs, no uncompressed audio over 5 MB.
11. When a task is blocked by something only the Owner can do (playtest, art approval, story text), write it in `docs/OWNER_TODO.md` and continue with other work.
12. Performance is a feature: after each phase, record frame time and memory in `docs/PERF_LOG.md`.
13. **Never reduce the 8.0 km² island** (Bible 2.1, 2.2). Lower detail instead.
14. Use deterministic seeds for all procedural generation so results can be reproduced and saved.
15. Do not use dashes as bullet separators in player facing text; keep UI copy clean and short.
16. Ambiguity: pick the simplest option that satisfies the intent, log it in `docs/DECISIONS.md`, continue. Only stop for taste or story (art approval, story text, cutscenes, naming).
17. Never invent final story content. Placeholders only, clearly marked (Bible Part 21, Appendix C).
18. Update `docs/PROGRESS.md` at the end of every work session.

## Commands

Unity must be **closed** while batch commands run on this project.

```
tools/unity.sh compile      # open project headless, compile, quit (non zero exit on errors)
tools/unity.sh setup        # BuildTools.SetupProject: scenes, build list, player + quality settings
tools/unity.sh packages     # BuildTools.InstallPackages: add the Part 3.1 package set
tools/unity.sh test-edit    # EditMode tests -> TestResults/edit.xml
tools/unity.sh test-play    # PlayMode tests -> TestResults/play.xml
tools/unity.sh build-win    # Builds/Windows/GAME_NAME.exe (Mono, LZ4)
tools/unity.sh build-mac
tools/unity.sh mansion     # regenerate MansionSlice + Boot scenes and placeholder data (MansionSliceBuilder)
tools/unity.sh world       # generate the island: terrain tiles, far proxies, Island scene (WorldBuilder, seeded)
tools/unity.sh island-preview  # top down island map -> docs/screenshots/island_preview.png
tools/unity.sh shots       # render review screenshots of the Island scene (needs graphics)
python3 tools/size_report.py  # writes docs/SIZE_REPORT.md
```

Logs go to `Logs/batch_<command>.log`.

## Project facts

* Project root = repo root = `/Volumes/Samsung 512/OpenWorldSurvival`. GitHub: Logician0/AFTER-PARTY.
* Owner decisions that override the original bible: first person camera, 8 km² irregular island (DECISIONS D-101 to D-105).
* The Samsung drive is **exFAT**, not APFS; the Owner chose to keep it (D-003). Eject properly and push often. Unity ignores the `._*` AppleDouble files macOS writes there; keep them out of git (already in `.gitignore`).
* Cutscene videos go in `Assets/StreamingAssets/Cutscenes/` (Unity only honours a root level StreamingAssets folder; D-001).
* Assemblies: `Game.Runtime` (Assets/_Game/Scripts), `Game.Editor` (Assets/Editor), `Game.Editor.Pipeline` (URP specific editor code), `Game.Tests.EditMode`, `Game.Tests.PlayMode` (Assets/Tests).
* Naming and architecture rules: Bible Part 4.4 and 4.5.
