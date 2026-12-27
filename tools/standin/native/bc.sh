#!/bin/bash
# bc.sh <folder with bcdec.h> : builds libbc.so for the stand-in (into /home/user/sim beside the engine)
gcc -O3 -march=native -shared -fPIC -I"${1:-/home/user/nuget-src/bcdec}" "$(dirname "$0")/bc.c" -o /home/user/sim/libbc.so -lpthread && echo built
