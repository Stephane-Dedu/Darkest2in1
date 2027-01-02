#!/bin/bash
# bossfilm.sh <out folder> <zone> <foes> <index of the boss> [his skills, comma separated] [more orders …]
# A boss as DD2's own close-ups show him: struck, struck hard, each strike of his own, missed, and his death. One sheet, all.jpg.
# FIGS=<folder with the private figures>, W=<width of one picture>, T=<seconds allowed>
[ $# -ge 4 ] || { sed -n 2,4p "$0"; exit 1; }
mkdir -p "$1"; out=$(cd "$1" && pwd) zone=$2 foes=$3 at=$4 skills=$5; shift $(( $# < 5 ? $# : 5 ))
cd /home/user/sim || exit 1
own=""; n=0
for s in ${skills//,/ }; do own="$own foedo=$at,$s,0 frames=own$n,6,8,6 wait=2"; n=$((n+1)); done
LOOK=$out W=${W:-200} T=${T:-240} LEAN=1 ./go.sh play zone=$zone go film=.6 foes=$foes fight film=2 wait=1 shot=line closeups=on \
  blow=smite,hero:0,foe:$at,hit,.1 frames=hit,6,12,6 wait=2 blow=smite,hero:0,foe:$at,crit,.2 frames=crit,6,12,6 wait=2 $own \
  blow=smite,hero:0,foe:$at,miss frames=miss,6,12,6 wait=2 "$@" blow=smite,hero:0,foe:$at,kill,.3 frames=kill,12,8,6 2>&1 \
  | grep -v "no match" | grep -E "fail|Exception|error|kinds|off the field|drawn\]" | cut -c1-230 | tail -8
./venv/bin/python -I - "$out" <<'P'
import glob, os, sys
from PIL import Image
out = sys.argv[1]
rows = []
for name in ["hit", "crit"] + sorted(os.path.splitext(os.path.basename(p))[0] for p in glob.glob(f"{out}/own*.png")) + ["miss", "kill"]:
    if os.path.exists(f"{out}/{name}.png"):
        im = Image.open(f"{out}/{name}.png").convert("RGB")
        rows.append(im.resize((1680, im.size[1] * 1680 // im.size[0]), Image.LANCZOS))
sheet = Image.new("RGB", (1680, sum(r.size[1] for r in rows)))
y = 0
for r in rows:
    sheet.paste(r, (0, y)); y += r.size[1]
sheet.save(f"{out}/all.jpg", quality=82)
print(f"{out}/all.jpg", sheet.size)
P
