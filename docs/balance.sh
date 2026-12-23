#!/bin/zsh
# Win shares by map end and by role, from many bot rounds with equal money. Usage: docs/balance.sh [seed] [matches per process]
cd "${0:A:h}/.." || exit 1
TRIAL_ARGS="${TRIAL_ARGS--bfFlat}" TRIAL_JOBS="${TRIAL_JOBS:-BreachCharge:1 BreachCharge:2f BreachCharge:3 BreachCharge:4f LastUnit:5 LastUnit:6f LastUnit:7 LastUnit:8f}" docs/trials.sh ${2:-8} 7 ${1:-1} | python3 -c '
import re,sys
tot={}
for l in sys.stdin:
    m=re.match(r"(\w+?)_(\d+)(f?) .*rounds=(\d+) west=(\d+) east=(\d+) draws=(\d+) attack=(\d+) defend=(\d+) .*stuck=(\d+) .*botMs=([\d.]+)",l); g=re.search(r"teams=(\d+):(\d+)",l)
    if not m: print(l[:220].rstrip()); continue
    d=tot.setdefault(m[1],[0]*8); w,e=int(m[5]),int(m[6])
    for i,v in enumerate((int(m[4]),w,e,int(m[8]),int(m[9]),int(m[10]),int(g[1]),int(g[2]))): d[i]+=v
for k,(n,w,e,a,b,s,x,y) in tot.items():
    if n: print(f"BALANCE {k}: {n} rounds, west end {100*w/n:.0f}%, east end {100*e/n:.0f}%" + (f", attackers {100*a/n:.0f}%" if k=="BreachCharge" else "") + f", team one {100*x/n:.0f}%, team two {100*y/n:.0f}%, stuck {s}, margin +-{98/n**.5:.0f}")
'
