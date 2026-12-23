#!/bin/zsh
# Packs prop textures for HDRP into Unity: BaseColor, Normal, Mask = metal (R), occlusion (G), detail (B), smoothness (A).
setopt null_glob; cd "${0:A:h}"; U=../Brassfall/Assets/Brassfall/Art/Environment/Props
one() { # folder, texture prefix
  local d=Models/$1/textures p=$2 o=$U/$1; mkdir -p "$o"; [ -f "$o/$2_Mask.png" ] && return
  # .exr files must be turned into .png first with exr_to_png.py
  local b=($d/${p}_diff_4k.(png|jpg)) n=($d/${p}_nor_gl_4k.(png|jpg)) r=($d/${p}_rough_4k.(png|jpg) $d/${p}_roughness_4k.(png|jpg)) m=($d/${p}_metal_4k.(png|jpg) $d/${p}_metallic_4k.(png|jpg))
  [ -n "$b[1]" ] && [ -n "$n[1]" ] && [ -n "$r[1]" ] || { echo "MISSING maps for $1 $2"; return; }
  local s=$(ffprobe -v error -show_entries stream=width,height -of csv=p=0:s=x "$b[1]"); local M; [ -n "$m[1]" ] && M=(-i "$m[1]") || M=(-f lavfi -i color=black:s=$s:d=1:r=1)
  ffmpeg -v error -xerror -y -i "$b[1]" -pix_fmt rgb24 "$o/$2_BaseColor.png"; ffmpeg -v error -xerror -y -i "$n[1]" -pix_fmt rgb24 "$o/$2_Normal.png"
  ffmpeg -v error -xerror -y $M -f lavfi -i color=white:s=$s:d=1:r=1 -i "$r[1]" -filter_complex "[0]format=gray,scale=out_range=full,setsar=1[r];[1]format=gray,scale=out_range=full,setsar=1,split[g][b];[2]format=gray,scale=out_range=full,negate,setsar=1[a];[g][b][r][a]mergeplanes=0x00102030:gbrap[o]" -map "[o]" -frames:v 1 -pix_fmt rgba "$o/$2_Mask.png" && echo "packed $2"
}
for d in Models/*(/); do i=${d:t}; mkdir -p $U/$i; cp -n $d/$i.fbx $U/$i/; done
N=0; for f in Models/*/textures/*_diff_4k.*; do i=${${f:h:h}:t}; p=${${f:t}%_diff_4k.*}; [[ $p = *glass* ]] && continue; one $i $p & N=$((N+1)); (( N % 5 == 0 )) && wait; done; wait
