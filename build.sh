#!/bin/sh
set -eu
cd "$(dirname "$0")"
"${DOTNET:-dotnet}" build MarstekOverlay.sln --configuration Release -m:1 "$@"
