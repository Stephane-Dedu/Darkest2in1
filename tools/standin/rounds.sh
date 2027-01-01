#!/bin/bash
# rounds.sh keep <build> [tour…]           : the tours below in that build (keep.sh), each run steady; what they leave is the yardstick
# rounds.sh check <build> <other> [tour…]  : the same tours in another build ("now"), and what differs (same.sh, compare.py)
# rounds.sh list                           : their names
# For changes that must not change anything. All of them take about an hour on two cores; WIDE=2 runs two at a time (each needs 2 to 4 GB).
cd /home/user/sim
M(){ echo "$1_A,$2_A,$3_A,$4_A"; }                                        # four monsters
F="film=1.5 wait=1 shot=stand blow=maa_crush,hero:1,foe:0,hit+crit,.4 wait=.25 shot=struck wait=1.5 blow=hwm_wicked_slice,hero:0,foe:1,miss wait=.2 shot=missed wait=1.5 foedo=2,0 wait=.5 shot=deed foehurt=3 wait=.3 shot=hurt wait=1 foedies=0 wait=.4 shot=dies wait=1.2 shot=after fightend film=.5 wait=.5 shot=road"
G=${F//shot=/shot=b-}   # the second fight of a tour
tour(){ case $1 in
  town)      o="home=town rich=12 film=.1 monkey=200,1";;
  town2)     o="home=town rich=30,8 film=.1 monkey=160,2";;
  houses)    o="home=town rich=16 calm film=1 shot=town"; for p in stage_coach guild blacksmith sanitarium tavern abbey camping_trainer nomad_wagon graveyard statue academy; do o="$o page=$p wait=1 flat=$p"; done; for p in guild blacksmith sanitarium camping_trainer academy; do o="$o page=$p,vestal wait=1 flat=$p-her click=1180,420 wait=.4 flat=$p-her2"; done; o="$o click=1717,1005 wait=1 flat=trinkets hover=1400,420 wait=.3 flat=trinkets2"
             ;;
  sheets)    o="home=town rich=16 calm film=.2"; for h in highwayman vestal man_at_arms plague_doctor occultist; do o="$o page=hero,$h wait=.6 flat=sheet-$h"; done;;
  sheets2)   o="home=town rich=16 calm film=.2"; for h in jester leper hellion bounty_hunter; do o="$o page=hero,$h wait=.6 flat=sheet-$h"; done;;
  sheets3)   o="home=town rich=16 calm film=.2"; for h in flagellant runaway shieldbreaker; do o="$o page=hero,$h wait=.6 flat=sheet-$h"; done;;
  map)       o="home=town rich=20,5 calm film=.3 click=990,1016 wait=2 film=.3 shot=map monkey=160,3";;
  supplies)  o="home=town rich=6 calm film=.3 click=990,1016 wait=2 film=.3 letter=crypts wait=1 shot=letter letter=warrens wait=1 shot=letter2 letter=weald wait=1 shot=letter3 letter=cove wait=1 shot=letter4 monkey=60,4";;
  opening)   o="opening=old0 film=1 shot=old1 hold=1 film=6 hold=0 shot=old2 film=1 shot=old3";;
  city)      o="zone=dd2_city,2,7 party=highwayman,man_at_arms,plague_doctor,vestal go film=.5 shot=room cast rooms monkey=110,5";;
  farm)      o="zone=dd2_farm,2,8 party=bounty_hunter,leper,jester,vestal go film=.5 shot=room rooms monkey=110,6";;
  forest)    o="zone=dd2_forest,2,9 party=flagellant,hellion,runaway,occultist go film=.5 shot=room rooms monkey=110,7";;
  coast)     o="zone=dd2_coast,2,10 party=crusader,hellion,plague_doctor,occultist go film=.5 shot=room rooms monkey=110,8";;
  walk)      o="zone=dd2_city,2,11 go clear film=.5 shot=w0 to=1 film=1 shot=w1 film=2 shot=w2 hall=0,0 film=.5 shot=w3 hold=1 film=3 shot=w4 film=3 shot=w5 hold=-1 film=1.5 shot=w5b hold=0 film=.5 shot=w5c light=10 film=.5 shot=w6 light=100 film=.5 shot=w7";;
  camp)      o="zone=dd2_forest,2,12 go clear peace film=.5 camp film=1 shot=c0 meal=2 film=1 shot=c1 click=700,800 film=.5 shot=c2 click=900,800 film=.5 shot=c3 rest film=2 shot=c4 film=3 shot=c5";;
  curios)    o="zone=dd2_city,1,5 go clear peace furnish=#0,crate,sack*,b:rubble,t:spikes,discarded_pack hall=0,0 film=.5 shot=q0 hall=0,1 film=.5 shot=q1 hall=0,2 film=.5 shot=q2 hall=0,3 film=.5 shot=q3 hall=0,0 live use=hand film=3 shot=q4 loot=5 film=.5 shot=q5 loot=14 film=.5 shot=q6";;
  ills)      o="zone=dd2_farm,1,6 go clear trait=0,depressed,8 trait=1,powerful film=.5 shot=i0 speak=0,critbyhero film=.5 shot=i1 die=3 film=1 shot=i2 sheet=0 film=.5 shot=i3 sheet=1 film=.5 shot=i4";;
  foes1)     o="zone=dd2_city,1,7 light=100 go film=.3 foes=$(M skeleton_common skeleton_defender skeleton_arbalist skeleton_courtier) fight $F foes=$(M cultist_brawler madman cultist_witch skeleton_spear) fight $G";;
  foes2)     o="zone=dd2_farm,1,7 light=70 go film=.3 foes=$(M swine_slasher swine_drummer swine_wretch swine_skiver) fight $F foes=$(M carrion_eater rabid_dog brigand_fusilier brigand_hunter) fight $G";;
  foes3)     o="zone=dd2_forest,1,7 light=40 go film=.3 foes=$(M fungal_bloat fungal_artillery ectoplasm crone) fight $F foes=$(M brigand_cutthroat brigand_raider brigand_blood spider_webber) fight $G";;
  foes4)     o="zone=dd2_coast,1,7 light=20 go film=.3 foes=$(M fishman_harpoon fishman_crabby fishman_shaman snail_urchin) fight $F foes=$(M drowned_pirate bloated_corpse octotank jellyfish) fight $G";;
  foes5)     o="zone=dd2_city,1,7 light=0 go film=.3 foes=ghoul_A,gargoyle_A fight $F foes=unclean_giant_A,spider_spitter_A,maggot_A fight $G";;
  bosses1)   o="zone=dd2_city,1,7 light=100 go film=.3 foes=necromancer_A fight $F foes=swine_prince_A,swine_piglet_A fight $G";;
  bosses2)   o="zone=dd2_coast,1,7 light=60 go film=.3 foes=siren_A fight $F foes=hag_A,cauldron_empty_A fight $G";;
  bosses3)   o="zone=dd2_farm,1,7 light=60 go film=.3 foes=formless_melee_A,formless_guard_A,formless_weak_A,formless_ranged_A fight $F foes=prophet_A,pew_small_A,pew_medium_A,pew_large_A fight $G";;
  drawn)     o="zone=dd2_city,1,7 asold light=60 go film=.3 foes=brigand_fuseman_A,brigand_cannon_A fight $F foes=drowned_captain_A,drowned_anchor_A fight $G";;
  altar)     o="boss=necromancer zone=dd2_city go stand=boss camefrom foes=necromancer_A film=2 shot=a0 live use=hand film=3 shot=a1 film=3 shot=a2 film=4 shot=a3 blow=maa_crush,hero:1,foe:0,hit+crit,.9 film=1 shot=a4 foedies=0 film=2 shot=a5 fightend film=2 shot=a6 film=4 shot=a7";;
  mountain)  o="plot=plot_darkest_dungeon_2 go film=.5 shot=m0 rooms monkey=60,9";;
  results)   o="zone=dd2_city,1,7 go film=.3 results=complete film=1 shot=r0 film=3 shot=r1 film=4 shot=r2";;
  results2)  o="zone=dd2_coast,1,7 go film=.3 results=retreat film=1 shot=r0 film=3 shot=r1 film=4 shot=r2";;
  results3)  o="zone=dd2_farm,1,7 go film=.3 results=defeat film=1 shot=r0 film=3 shot=r1 film=4 shot=r2";;
  robot)     o="home gold=6775 bot=3,6,.3";;
  robot2)    o="home gold=6775 bot=3,11,1,9";;
  *) return 1;; esac; }
ALL="town town2 houses sheets sheets2 sheets3 map supplies opening city farm forest coast walk camp curios ills foes1 foes2 foes3 foes4 foes5 bosses1 bosses2 bosses3 drawn altar mountain results results2 results3 robot robot2"
[ "$1" = list ] && { echo $ALL; exit; }
export SHOTS=${SHOTS:-10} STEADY=1 DRAFT=${DRAFT:-.25} LEAN=${LEAN:-1}
one(){ tour $3 || { echo "no tour $3"; return; }; case $3 in robot*) export THRIFT=1 LEDGER=1;; esac
  local L=/tmp/same/$3; mkdir -p $L
  if [ "$1" = keep ]; then out=$L/$2; else out=$L/$4; fi; b=$2; [ "$1" = check ] && b=$4
  rm -rf $out; mkdir -p $out/pictures; KEPT=${b/#now/} LOOK=$out/pictures FMODLOG=$out/sounds.txt SAVEAS=$out/saves T=${T:-1800} W=900 ./go.sh play $o > $out/log.txt 2>&1
  if [ "$1" = keep ]; then echo "$3: $(tail -1 $out/log.txt | cut -c1-120), $(ls $out/pictures | wc -l) pictures"
  else python3 compare.py $L/$2 $out > $L/told-$4.txt 2>&1 && echo "$3: the same ($(grep -a pictures: $L/told-$4.txt | cut -d' ' -f2) pictures)" || { echo "$3: DIFFERENT, see $L/told-$4.txt"; head -${SHOW:-5} $L/told-$4.txt; }; fi; }
what=$1 a=$2; if [ "$what" = check ]; then b=$3; shift 3; else b=; shift 2; fi
for t in ${@:-$ALL}; do while [ $(jobs -rp | wc -l) -ge ${WIDE:-1} ]; do sleep .5; done; if [ "$what" = keep ]; then one keep $a $t & else one check $a $t $b & fi; done; wait
