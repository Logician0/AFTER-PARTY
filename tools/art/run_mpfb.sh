#!/bin/bash
# Runs a Blender script in the isolated MPFB2 profile (SourceArt/Tools/blender_mpfb, D-135), never the user's own.
ROOT="$(cd "$(dirname "$0")/../.." && pwd)"
T="$ROOT/SourceArt/Tools/blender_mpfb"
export BLENDER_USER_CONFIG="$T/config" BLENDER_USER_SCRIPTS="$T/scripts" BLENDER_USER_EXTENSIONS="$T/extensions" BLENDER_USER_DATAFILES="$T/datafiles"
exec /Applications/Blender.app/Contents/MacOS/Blender -b -P "$@"
