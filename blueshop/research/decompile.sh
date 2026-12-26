#!/bin/sh
# Decompile the game assemblies used for research into research/decompiled/ (git-ignored).
# Usage: research/decompile.sh "D:/SteamLibrary/steamapps/common/PlateUp/PlateUp"
# Needs ilspycmd: dotnet tool install -g ilspycmd
set -e
GAME_DIR="${1:?usage: $0 <PlateUp game dir>}"
MANAGED="$GAME_DIR/PlateUp_Data/Managed"
OUT="$(dirname "$0")/decompiled"
for a in Controllers KitchenMode Kitchen.Common Kitchen.GameData Kitchen.RestaurantMode Kitchen.FranchiseMode Kitchen.PostgameMode KitchenMods; do
  mkdir -p "$OUT/$a"
  ilspycmd -p -o "$OUT/$a" "$MANAGED/$a.dll"
done
