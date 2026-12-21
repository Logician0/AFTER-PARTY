#!/usr/bin/env bash
# Batch mode wrapper for Unity (Bible 3.4). Unity must be closed on this project first.
# Usage: tools/unity.sh <compile|setup|packages|test-edit|test-play|build-win|build-mac|bake|validate|mansion>
set -euo pipefail

PROJ="$(cd "$(dirname "$0")/.." && pwd)"
HUB_EDITORS="/Applications/Unity/Hub/Editor"

if [[ -n "${UNITY:-}" ]]; then
  :
else
  # Newest installed Unity 6 editor (6000.x).
  VERSION="$(ls "$HUB_EDITORS" 2>/dev/null | grep '^6000\.' | sort -V | tail -1 || true)"
  if [[ -z "$VERSION" ]]; then
    echo "No Unity 6 editor found in $HUB_EDITORS. Install Unity 6 LTS via Unity Hub, or set UNITY=/path/to/Unity." >&2
    exit 2
  fi
  UNITY="$HUB_EDITORS/$VERSION/Unity.app/Contents/MacOS/Unity"
fi

if [[ -f "$PROJ/Temp/UnityLockfile" ]] && pgrep -f "Unity.app/Contents/MacOS/Unity.*$(basename "$PROJ")" >/dev/null; then
  echo "Unity appears to have this project open. Close the editor first." >&2
  exit 3
fi

CMD="${1:-}"
mkdir -p "$PROJ/Logs" "$PROJ/TestResults"
LOG="$PROJ/Logs/batch_${CMD}.log"

run() { "$UNITY" -batchmode -nographics -projectPath "$PROJ" -logFile "$LOG" "$@"; }
method() { run -quit -executeMethod "Game.EditorTools.BuildTools.$1"; }

set +e
case "$CMD" in
  compile)   run -quit ;;
  setup)     method SetupProject ;;
  packages)  run -executeMethod Game.EditorTools.BuildTools.InstallPackages ;;  # exits itself
  test-edit) run -runTests -testPlatform EditMode -testResults "$PROJ/TestResults/edit.xml" ;;
  test-play) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -runTests -testPlatform PlayMode -testResults "$PROJ/TestResults/play.xml" "${@:2}" ;;  # -testFilter Name runs one
  build-win) method BuildWindows ;;
  build-mac) method BuildMac ;;
  bake)      method BakeLighting ;;
  validate)  method ValidateAssets ;;
  mansion)   run -quit -executeMethod Game.EditorTools.MansionSliceBuilder.Build ;;
  island-preview) run -quit -executeMethod Game.EditorTools.World.IslandPreview.Write ;;
  zombies)   run -quit -executeMethod Game.EditorTools.Characters.ZombieAssets.Build ;;  # character roster (D-135)
  crawler)   run -quit -executeMethod Game.EditorTools.Characters.CrawlerAssets.Build ;;  # the crawling zombies' animator (D-168)
  doctor)    run -quit -executeMethod Game.EditorTools.Characters.DoctorAssets.Build ;;  # infected doctor with live coat (D-162)
  adrian)    run -quit -executeMethod Game.EditorTools.Characters.AdrianAssets.Build ;;  # playable Adrian in third person (D-163)
  hero)      run -quit -executeMethod Game.EditorTools.Characters.HeroAssets.Build ;;  # the playable character, test scene (D-164)
  hero-shots) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.Characters.HeroAssets.Gallery ;;  # every animation on him, HERO_GALLERY=<folder>; needs graphics
  world)     run -quit -executeMethod Game.EditorTools.World.WorldBuilder.Build ;;
  story)     run -quit -executeMethod Game.EditorTools.World.IslandStory.Run ;;  # chapters 6 to 8 only (D-149)
  map)       "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.MapBuilder.Run ;;  # minimap and big map in place, with pictures (D-159)
  prints)    run -quit -executeMethod Game.EditorTools.World.SignArt.Redraw ;;  # redraw signs, posters, hoardings in place (D-150)
  audit-access) run -quit -executeMethod Game.EditorTools.World.AccessAudit.Run ;;  # can every front door be walked through
  audit-walk) run -quit -executeMethod Game.EditorTools.World.WalkAudit.Run ;;  # holes, blocked streets, unseen colliders, floating things (D-157)
  shots)     "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.WorldScreenshots.Capture ;;  # needs graphics
  location-shots) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.WorldScreenshots.CaptureLocations ;;  # needs graphics
  bake-island) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.Pipeline.InteriorLighting.BakeIsland ;;  # GPU baker needs graphics
  mansion-shots) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.WorldScreenshots.CaptureMansion ;;  # needs graphics
  animal-shots) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.WorldScreenshots.CaptureAnimalsAndVehicles ;;  # D-138, needs graphics
  zombie-shots) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.WorldScreenshots.CaptureZombies ;;  # needs graphics
  crawler-shots) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.WorldScreenshots.CaptureCrawlers ;;  # D-168, needs graphics
  city-shots) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.WorldScreenshots.CaptureCity ;;  # D-146, needs graphics
  mountain-shots) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.WorldScreenshots.CaptureMountain ;;  # D-154, needs graphics
  land-shots) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.WorldScreenshots.CaptureLand ;;  # D-155, needs graphics
  land-preview) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.WorldScreenshots.PreviewLand ;;  # rebuilds only the tiles in the pictures
  place-shots) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.WorldScreenshots.CapturePlaces ;;  # D-145, needs graphics
  nature)    run -quit -executeMethod Game.EditorTools.World.NatureAssets.Refresh ;;  # trees, plants, grass meshes in place
  model-shots) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.WorldScreenshots.CaptureModels "${@:2}" ;;  # D-158, needs graphics; -only id,id -lots Park:1,Plaza:0
  room-shots) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.WorldScreenshots.CaptureRooms "${@:2}" ;;  # D-161, needs graphics; furnishes test rooms, the island is not touched; -only House,Shop
  interior-shots) "$UNITY" -batchmode -projectPath "$PROJ" -logFile "$LOG" -quit -executeMethod Game.EditorTools.World.WorldScreenshots.CaptureInteriors ;;  # needs graphics
  *) echo "Usage: $0 <compile|setup|packages|test-edit|test-play|build-win|build-mac|bake|validate|mansion|island-preview|world|shots|location-shots|interior-shots|bake-island|place-shots|model-shots|room-shots|nature|city-shots|mountain-shots|land-shots|land-preview|story|map|prints|audit-access|audit-walk|doctor|adrian|hero|hero-shots>" >&2; exit 64 ;;
esac
CODE=$?
set -e

# Surface compile errors and our own log lines.
grep -E "error CS[0-9]+|\[BuildTools\]|\[QualityTierSetup\]|\[MansionSliceBuilder\]|\[IslandPreview\]|\[WorldBuilder\]|\[WorldScreenshots\]|\[InteriorLighting\]|\[WalkAudit\]|\[MapBuilder\]|\[DoctorAssets\]|\[CrawlerAssets\]|Scripts have compiler errors" "$LOG" | awk '!seen[$0]++' | tail -80 || true
case "$CMD" in test-*)
  [[ "$CMD" == test-edit ]] && RESULT="$PROJ/TestResults/edit.xml"
  [[ "$CMD" == test-play ]] && RESULT="$PROJ/TestResults/play.xml"
  [[ -f "$RESULT" ]] && grep -o '<test-run[^>]*>' "$RESULT" | grep -oE '(total|passed|failed|skipped)="[0-9]+"' | tr '\n' ' ' && echo
esac
echo "Exit code $CODE. Full log: $LOG"
exit $CODE
