#!/bin/bash
# Builds ChasmAP.exe with Mono's compiler (package mono-devel, which has the .NET 4.7.2 reference files).
# Usage: mod/build.sh "<Chasm folder>" [folder with 0Harmony.dll]
# The Chasm folder is only read. Harmony 2.3.3 (net48) comes from https://github.com/pardeike/Harmony/releases
set -e
game="$1"; harmony="${2:-$1}"; here="$(cd "$(dirname "$0")" && pwd)"
api="${MONO_API:-/usr/lib/mono/4.7.2-api}"
mkdir -p "$here/../dist"
refs=(); for f in mscorlib System System.Core System.Web.Extensions System.Windows.Forms System.Drawing; do refs+=("-r:$api/$f.dll"); done
mcs -noconfig -nostdlib -langversion:7 -platform:x64 -target:winexe -out:"$here/../dist/ChasmAP.exe" "${refs[@]}" \
  -r:"$game/Chasm.exe" -r:"$game/bitkid.common.dll" -r:"$game/FNA.dll" -r:"$harmony/0Harmony.dll" "$here"/*.cs
