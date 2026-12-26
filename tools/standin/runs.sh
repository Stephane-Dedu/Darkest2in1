# source me: run <name> <orders…>; three at a time, started a little apart
cd /home/user/sim; export DRAFT=${DRAFT:-.6}
run(){ n=$1; shift; T=${T:-55} ./go.sh play "$@" > /tmp/tour-$n.txt 2>&1; echo "$n: $(tail -1 /tmp/tour-$n.txt | cut -c1-200)"; }
