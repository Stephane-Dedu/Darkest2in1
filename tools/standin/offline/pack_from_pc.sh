#!/bin/bash
# pack_from_pc.sh <step> : runs in the shell on the owner's PC (device_bash) and packs what a new machine needs, in parts a chat can carry
# (at most 400 MB each), into the painted packs' folder on D: (C: is nearly full). After each step stage its parts here, then run "empty".
#   a libraries, tables, texts   b DD1's data   c DLC, private models and maps   d DD1's sounds   e heroes, monsters, shaders
#   f the regions   g arenas, Catacombs, interface   h DD1's films, DD2's sound banks   empty: the parts hold nothing any more
# The painted packs themselves (*.000 ..., letters.bundle, the loose folders) are staged as they are. A step takes one to two minutes.
G=$HOME/mnt/game; T=$HOME/mnt/painted-scenery-1/_claude-transfer; D="Darkest Dungeon II_Data"; mkdir -p "$T"; cd "$G" || exit 1
parts(){ split -b 380m - "$T/$1"; }
case "$1" in
a) tar -cf - "$D/Managed" "$D"/globalgamemanagers* "$D"/resources.assets* "$D/StreamingAssets/Excel" "$D/StreamingAssets/Localization" "$D/StreamingAssets/aa/catalog.json" "$D/StreamingAssets/aa/settings.json" BepInEx/core BepInEx/config | zstd -3 -T4 -q | parts a.tar.z. ;;
b) tar -cf - activity_log campaign colours curios cursors dungeons effects fe_flow fx game_over heroes inventory loading_screen localization loot maps modes monsters overlays panels props raid raid_results scripts scrolls shared trinkets upgrades svn_revision.txt | zstd -3 -T4 -q | parts b.tar.z. ;;
c) tar -cf - --exclude='*/1117860_arena_mp/audio' --exclude='*/735730_color_of_madness/audio' dlc PrivateHeroModels PrivateExpeditionArt PrivateHamletArt PrivateBossModels $(ls -d fonts/* | grep -viE 'korean|japanese|chinese|russian|polish|czech') | zstd -3 -T4 -q | parts c.tar.z. ;;
d) tar -cf - audio dlc/580100_crimson_court/audio dlc/702540_shieldbreaker/audio dlc/445700_musketeer/audio | parts d.tar. ;;
e) cd "$D/StreamingAssets/aa" && tar -cf - $(ls -d hero_* faction_* boss_* allies* characters_shared* fonts* c54ec* shaders* lut* sprite_assets* ui_assets* node_* item_* tokens_* quirks* scriptable* timelines* darkest_assets* skill_icon* memory* actouts* addressable_resources_assets_{font,data,combat,light}* stagecoach*) | parts e.tar. ;;
f) cd "$D/StreamingAssets/aa" && tar -cf - biome_* | parts f.tar. ;;
g) cd "$D/StreamingAssets/aa" && tar -cf - $(ls -d scenes_* dlc_* addressable_resources_assets_addressableresources.bundle inn_* quests* story_choice* kingdoms_menu* altar* tutorial_ui_assets* 2>/dev/null) | parts g.tar. ;;
h) tar -cf - video | parts h1.tar.; cd "$D/StreamingAssets/Audio" && tar -cf - $(ls *.bank | grep -E '^(ui|biome_|shared_|battle|stagecoach|vo_battle|vo_general|vo_node|vo_inn|vo_driving|[Mm]aster|hero|music_(city|farm|forest|coast|shared|panel|camping|title|inn)|.*strings)') | parts h2.tar. ;;
empty) for f in "$T"/*; do : > "$f"; done ;;
*) sed -n 2,7p "$0"; exit 1 ;;
esac
ls -la "$T" | awk '$5>0{print $5,$9}'
