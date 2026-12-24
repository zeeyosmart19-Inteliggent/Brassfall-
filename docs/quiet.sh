#!/bin/zsh
# Waits until other programs leave the Mac mostly alone, so that a timing means something. Usage: docs/quiet.sh [seconds to wait at most]
# Prints the processor use of everything else in percent of one core. Fails if it never got quiet.
others() { top -l 2 -s 1 -n 40 -stats cpu,command 2>/dev/null | awk '/^%CPU/{n++; next} n==2 && $2!="top" && $2!="kernel_task" && $2 !~ /^Brassfall/ {s+=$1} END{printf "%d", s}'; }
for i in {1..$(( ${1:-60} / 3 + 1 ))}; do B=$(others); [ $B -lt ${QUIET:-150} ] && { echo $B; exit 0; }; sleep 1; done; echo $B; exit 1
