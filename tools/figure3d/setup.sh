#!/bin/bash
# Fetches Mesh2Motion and three at the revisions that were tried, builds the headless exporter, writes its 250 clips as numbers.
#   ./setup.sh            needs git, node and esbuild (ESBUILD=path to it, or npx finds it). About 400 MB while it works; everything lands in work/ (FIGURE_WORK)
set -e
H=$(cd "$(dirname "$0")" && pwd); W=${FIGURE_WORK:-$H/work}; mkdir -p "$W"; cd "$W"
at() { [ -d "$1/.git" ] || { git init -q "$1"; git -C "$1" remote add origin "$2"; }; git -C "$1" rev-parse -q --verify HEAD >/dev/null || { [ -n "$4" ] && git -C "$1" sparse-checkout set $4; git -C "$1" fetch -q --depth 1 --filter=blob:none origin "$3"; git -C "$1" checkout -q FETCH_HEAD; }; }
at mesh2motion-app https://github.com/Mesh2Motion/mesh2motion-app.git 342da14956893dab0d2a4687588c2ce09f423e01 "src static/assets/human"
at three https://github.com/mrdoob/three.js.git refs/tags/r187 "build examples/jsm src"
mkdir -p node_modules; [ -e node_modules/three ] || ln -s ../three node_modules/three
E=${ESBUILD:-$(command -v esbuild || ls /opt/npm-tools/node_modules/esbuild/bin/esbuild 2>/dev/null || echo "npx --yes esbuild")}
for n in rig dump; do NODE_PATH="$W/node_modules" $E "$H/node/$n.ts" --bundle --platform=node --format=esm --outfile="$W/$n.mjs" --log-level=warning --alias:m2m="$W/mesh2motion-app" --alias:three="$W/three/build/three.module.js" --alias:three/examples/jsm="$W/three/examples/jsm"; done
node --max-old-space-size=2500 dump.mjs "$W/mesh2motion-app/static/assets/human/" "$W/clips.json"
