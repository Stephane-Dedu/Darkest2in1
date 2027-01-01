#!/bin/bash
# missions.sh <tag> <level> <skills> [seeds] : 12 parties a region and seed, 14 fights and 2 camps; WEAR for trinkets ; prints the share of parties that come back whole
tag=$1; L=$2; export SKILLS=$3; seeds=${4:-5}; cd /home/user/sim; export SIMLIB=/home/user/sim/bench/ T=${T:-900}
N=${N:-14}; C=${C:-2}; P=${P:-12}
for s in $seeds; do
  for pair in "dd2_city dd2_farm" "dd2_forest dd2_coast"; do
    for r in $pair; do ./go.sh play bench=mission,$r,$L,$N,$P,$s,$C > /tmp/mis-$tag-$r-$s.txt 2>&1 & done; wait
  done
done
python3 - "$tag" "$seeds" <<'PY'
import sys,re,glob
tag,seeds=sys.argv[1],sys.argv[2].split(); tot=0;n=0;dead=0
for s in seeds:
    for r in ('dd2_city','dd2_farm','dd2_forest','dd2_coast'):
        t=open(f'/tmp/mis-{tag}-{r}-{s}.txt',errors='ignore').read(); m=re.search(r'bench: MISSION .*',t)
        if not m: print(r,s,'NO RESULT',t[-200:]); continue
        l=m.group(0); a=re.search(r'all four back (\d+) %',l); d=re.search(r'([\d.]+) dead each',l); p=re.search(r'(\d+) parties',l)
        k=int(p.group(1)); tot+=int(a.group(1))/100*k; n+=k; dead+=float(d.group(1))*k; print(r,s,l[15:260])
if n: print(f'== {tag}: {n} parties, all four back {100*tot/n:.0f} %, {dead/n:.2f} dead each')
PY
