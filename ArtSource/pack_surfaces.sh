#!/bin/zsh
# Packs scans for HDRP: Mask = metal (R), occlusion (G), detail (B), smoothness (A).
setopt null_glob; cd "${0:A:h}"; mkdir -p Packed
pack() {
  local d=Surfaces/$1 o=Packed/$1; mkdir -p "$o"; [ -f "$o/$1_Mask.png" ] && return
  local b=($d/$1_BaseColor.*) n=($d/$1_Normal.*) r=($d/$1_Rough.*) a=($d/$1_AO.*) m=($d/$1_Metal.*); cp "$n[1]" "$o/$1_Normal.${n[1]:e}"
  ffmpeg -v error -y -i "$b[1]" -pix_fmt rgb24 "$o/$1_BaseColor.png"
  local M; [ -n "$m[1]" ] && M=(-i "$m[1]") || M=(-f lavfi -i color=black:s=4096x4096:d=1:r=1)
  ffmpeg -v error -y $M -i "$a[1]" -i "$r[1]" -f lavfi -i color=white:s=4096x4096:d=1:r=1 -filter_complex "[0]scale=out_range=full,format=gray,setsar=1[r];[1]scale=out_range=full,format=gray,setsar=1[g];[2]scale=out_range=full,format=gray,negate,setsar=1[a];[3]scale=out_range=full,format=gray,setsar=1[b];[g][b][r][a]mergeplanes=0x00102030:gbrap[o]" -map "[o]" -frames:v 1 -pix_fmt rgba "$o/$1_Mask.png" && echo "packed $1"
}
for s in Surfaces/*(/); do pack ${s:t} & done; wait
