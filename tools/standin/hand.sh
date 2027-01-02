#!/bin/bash
# Play by hand, as a player does: look at a picture, then decide.
#   hand.sh start <orders…>      begins a run that listens for orders (HELP=1: with DD1's help cards; FROM=<folder>: with these saved estates, then "resume")
#   hand.sh do <orders…>         sends orders, waits until they are carried out and shows the new lines of the log
#   hand.sh end                  ends the run; its saved estates lie in $HAND/save then (FROM for the next start)
# Pictures: "shot=name" writes $HAND/look/name.png; sheet.py puts several side by side. HAND (/tmp/hand) may be another folder for a second run.
# S=<seconds> how long "do" waits, N=<lines> C=<letters> how much of the log it shows.
H=${HAND:-/tmp/hand}; mkdir -p "$H/look"
case $1 in
start) shift; : > "$H/orders"; rm -f "$H/log"; cd /home/user/sim
  (LOOK=$H/look MARK=1 LEAN=1 DRAFT=${DRAFT:-.5} T=${T:-7200} W=400 SAVEAS=$H/save setsid ./go.sh play "$@" listen="$H/orders" > "$H/log" 2>&1 &)
  for i in $(seq 90); do grep -q "listening to" "$H/log" 2>/dev/null && break; sleep 1; done; tail -3 "$H/log" | cut -c1-300;;
do) shift; n=$(wc -l < "$H/log"); mark="mark-$(date +%s%N)"; for o in "$@"; do echo "$o" >> "$H/orders"; done; echo "mark=$mark" >> "$H/orders"
  for i in $(seq "${S:-110}"); do tail -n +$((n+1)) "$H/log" | grep -q "$mark" && break; sleep 1; done
  tail -n +$((n+1)) "$H/log" | grep -v "$mark\|s order " | grep -v "^ *$" | tail -"${N:-25}" | cut -c1-"${C:-260}";;
end) echo end >> "$H/orders"; for i in $(seq 30); do grep -q "s done\b" "$H/log" && break; sleep 1; done; tail -3 "$H/log" | cut -c1-300; ls "$H/save" 2>/dev/null;;
*) sed -n 2,8p "$0"; exit 1;;
esac
