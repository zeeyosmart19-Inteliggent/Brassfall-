#!/bin/zsh
# Usage: contact.sh <out> <gun>...   One picture with side and close view of each gun, two guns a row.
cd "${0:A:h}/../../captures/models" || exit 1; O=$1; shift; a=(); for g in $@; do a+=(-i ${g}_all.png); done; n=$#; f=""; l=""
for ((i=0;i<n;i++)); do f+="[$i]scale=1280:360[v$i];"; l+="[v$i]"; done; p=""; for ((i=0;i<n;i++)); do p+="$((i%2*1280))_$((i/2*360))|"; done
ffmpeg -v error -y $a -filter_complex "${f}${l}xstack=inputs=${n}:layout=${p%|}" $O
