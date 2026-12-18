#!/bin/bash
set -euo pipefail

if [[ $# -gt 1 || ( $# -eq 1 && $1 != --install ) ]]; then
    echo "Usage: $0 [--install]" >&2
    exit 2
fi

repo=$(cd "$(dirname "$0")/.." && pwd)
steam="$HOME/Library/Application Support/Steam/steamapps"
game=${STS2_GAME_ROOT:-"$steam/common/Slay the Spire 2"}
arch=${STS2_ARCH:-$(uname -m)}
data=${STS2_GAME_DATA:-"$game/SlayTheSpire2.app/Contents/Resources/data_sts2_macos_$arch"}
workshop=${STS2_SOLVER_DIR:-"$steam/workshop/content/2868840/3839527748"}
out="$repo/artifacts/macos"
dest="${STS2_MODS_DIR:-"$game/SlayTheSpire2.app/Contents/MacOS/mods"}/SpireAutopilot"
solver_files=(SpireAutopilot.CombatSolver.dll CombatSolver.LICENSE CombatSolver.NOTICE.md)

for file in "${solver_files[@]}"; do
    if [[ ! -s "$workshop/$file" ]]; then
        echo "Missing $workshop/$file. Set STS2_SOLVER_DIR to a compatible Workshop package or backup." >&2
        exit 1
    fi
done

echo "Game data: $data"
dotnet build "$repo/source/SpireAutopilot.csproj" -c Release -m:1 \
    "-p:GameData=$data" -o "$out/build"

# Stage a fresh package, keeping previous builds available for rollback.
stage=$(mktemp -d "$out/package.XXXXXX")
package="$stage/SpireAutopilot"
mkdir "$package"
cp "$repo"/{SpireAutopilot.json,LICENSE,NOTICE} "$out/build/SpireAutopilot.dll" "$package/"
for file in "${solver_files[@]}"; do
    cp "$workshop/$file" "$package/"
done
echo "Package: $package"

if [[ ${1:-} == --install ]]; then
    if [[ ! -d "$game/SlayTheSpire2.app" ]]; then
        echo "Check STS2_GAME_ROOT: $game" >&2
        exit 1
    fi
    echo "Installing inside a signed .app invalidates its resource signature." >&2
    mkdir -p "$(dirname "$dest")"
    if ! mkdir "$dest"; then
        echo "Move any existing local mod out of the mods directory before installing." >&2
        exit 1
    fi
    cp "$package"/* "$dest/"
    echo "Installed: $dest"
fi
