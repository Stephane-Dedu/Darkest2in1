#!/bin/bash
# keep.sh <name> <folder with a built plugin>: joins that build of the mod to the stand-in and keeps it under this name, beside the present one.
# KEPT=<name> before go.sh, bot.sh, meter.sh, … then runs it: the same orders in two builds tell what a change did (compare.py).
set -eo pipefail; export P=$(readlink -f "$2") FULL=1; cd /home/user/sim; K=kept/$1; mkdir -p $K
was=$(mktemp -d); cp -r open run/bin/Release/net8.0 $was/; cp -rP lib $was/lib
./wire.sh | tail -1 | cut -c1-200
rm -rf $K/lib $K/run; cp -rP lib $K/lib; cp -r run/bin/Release/net8.0 $K/run
rm -rf open lib run/bin/Release/net8.0; cp -r $was/open open; cp -rP $was/lib lib; cp -r $was/net8.0 run/bin/Release/net8.0; rm -rf $was; echo "kept as $1"
