#!/bin/bash
# sync.sh in|out : the stand-in is built in /home/user/sim (its code has fixed paths). "in" copies its sources there from the repo and links
# the scripts, "out" copies changed sources back.
R=$(cd "$(dirname "$(readlink -f "$0")")/.." && pwd); S=/home/user/sim; X="--exclude=bin/ --exclude=obj/ --exclude=__pycache__/ --exclude=*.pkl"
D="banks dec dump fetchharmony find game il look loud native patch patchcheck prof run sig spine spinels stubber switches uses"
if [ "$1" = out ]; then for d in $D; do rsync -a $X "$S/$d/" "$R/$d/"; done; git -C "$R" status --short . | head -20
else
  for d in $D; do mkdir -p "$S/$d"; rsync -a $X "$R/$d/" "$S/$d/"; done
  mkdir -p "$S/art"; for f in "$R"/art/*.py; do ln -sfn "$f" "$S/art/$(basename "$f")"; done; for f in "$R"/*.sh "$R/mix.py" "$R/sheet.py" "$R/compare.py"; do ln -sfn "$f" "$S/$(basename "$f")"; done
fi
