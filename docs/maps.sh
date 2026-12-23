#!/bin/zsh
# Usage: docs/maps.sh [KilnStreet,RedQuarry]   Rebuilds the maps (all, or those named), then measures them and draws their plans.
cd "${0:A:h}/.." || exit 1
A=(); [ -n "$1" ] && A=(-bfMaps "$1")
zsh docs/run-method.sh Brassfall.Editor.Batch.Run maps -bfSteps MapScenes.Build,MapCheck.Run "${A[@]}" | grep -vE "MAP |MAPBUILD_OK"
grep -hE '^CHECK|MAPBUILD_BAD' docs/maps.log | cut -c1-200
