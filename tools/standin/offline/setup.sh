#!/bin/bash
# setup.sh [step ...] : makes a bare Ubuntu 24.04 machine ready for this project, also one that cannot reach api.nuget.org. Without a step: all.
#   tools     .NET 8, Mono, OSMesa and the shader translators (all from Ubuntu), the Python packages of the art kit
#   unpack    the parts of pack_from_pc.sh and the painted packs, from $PARTS, to their places below /home/user
#   packages  the libraries from their official sources, wrapped as packages (leave it out where NuGet can be reached)
#   standin   the stand-in's folders, settings and engine; joins the mod to it; the hooks check
#   check     the suites, the hooks check and one picture
# PARTS: where the parts and the painted packs lie (default: where a chat puts what it stages from the PC).
set -e
R=$(cd "$(dirname "$(readlink -f "$0")")/../../.." && pwd); H="$R/tools/standin/offline"; U=/home/user; N=$U/nuget-src; S=$U/sim; A="Darkest Dungeon II_Data"
P=${PARTS:-/mnt/user-data/uploads/painted-scenery-1}; Q=$P/_claude-transfer; export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
mkdir -p $U/refs/{managed,bepinex} $U/{dd1,dd2,work,look/sim} $U/art/{packs,pc,luts} $S/{open,lib,extra,cfg,fonts,harmony} $S/root/BepInEx/{config,plugins,cache} $S/art/{bundles,dx,glsl}
[ "$R" = "$(readlink -f $U/darkest2in1)" ] || ln -sfn "$R" $U/darkest2in1

tools(){
  apt-get update -qq; DEBIAN_FRONTEND=noninteractive apt-get install -y -qq dotnet-sdk-8.0 mono-devel libosmesa6 libosmesa6-dev vkd3d-compiler spirv-cross fonts-dejavu-core libfreetype6 rsync zstd gcc > /dev/null
  [ -d $S/venv ] || python3 -m venv $S/venv; $S/venv/bin/pip install -q UnityPy numpy scipy Pillow lz4 etcpak xatlas texture2ddecoder fsb5
}
have(){ [ -n "$(cat "$Q/$1".* 2>/dev/null | head -c1)" ]; }
unpack(){
  if have a.tar.z; then
    mkdir -p $U/stage; cat "$Q"/a.tar.z.* | tar --zstd -xf - -C $U/stage; cp -r "$U/stage/$A/Managed/." $U/refs/managed/; cp $U/stage/BepInEx/config/piral.darkestdungeon3.cfg $S/cfg/owner.cfg
    for f in BepInEx BepInEx.Preloader 0Harmony Mono.Cecil Mono.Cecil.Mdb Mono.Cecil.Pdb Mono.Cecil.Rocks MonoMod.RuntimeDetour MonoMod.Utils; do cp $U/stage/BepInEx/core/$f.dll $U/refs/bepinex/; done   # a second Harmony would clash
    cp -r "$U/stage/$A" $U/dd2/; cp "$U/stage/$A"/{globalgamemanagers*,resources.assets*} $S/art/bundles/
  fi
  have b.tar.z && cat "$Q"/b.tar.z.* | tar --zstd -xf - -C $U/dd1
  have c.tar.z && cat "$Q"/c.tar.z.* | tar --zstd -xf - -C $U/dd1 --exclude='Private*' && cat "$Q"/c.tar.z.* | tar --zstd -xf - -C $U/art/pc --wildcards 'Private*'
  have d.tar && cat "$Q"/d.tar.* | tar -xf - -C $U/dd1
  for k in e f g; do have $k.tar && cat "$Q"/$k.tar.* | tar -xf - -C $S/art/bundles; done
  have h1.tar && cat "$Q"/h1.tar.* | tar -xf - -C $U/dd1
  mkdir -p "$U/dd2/$A/StreamingAssets/Audio"; have h2.tar && cat "$Q"/h2.tar.* | tar -xf - -C "$U/dd2/$A/StreamingAssets/Audio"
  [ -f "$P/letters.bundle" ] && rsync -a --chmod=u+w --exclude=_claude-transfer "$P/" $U/art/packs/; true
}
source_of(){ [ -d $N/$3 ] || git clone -q --depth 1 ${2:+--branch $2} https://github.com/$1 $N/$3; }
packages(){
  mkdir -p $N/build; source_of jbevain/cecil 0.11.6 cecil; source_of StbSharp/StbImageSharp 2.30.15 StbImageSharp; source_of StbSharp/StbImageWriteSharp 1.16.7 StbImageWriteSharp; source_of ryancheung/FreeTypeSharp v3.0.0 FreeTypeSharp
  source_of nesrak1/AssetsTools.NET "" AssetsTools.NET; source_of xunit/assert.xunit v2-2.5.3 assert.xunit
  F=$N/netfx/.NETFramework/v4.7.2; mkdir -p $F/RedistList; cp -rL /usr/lib/mono/4.7.2-api/. $F/
  echo '<?xml version="1.0" encoding="utf-8"?><FileList Redist="Microsoft-Windows-CLRCoreComp.4.7.2" Name=".NET Framework 4.7.2" RuntimeVersion="4.5" ToolsVersion="4.0" />' > $F/RedistList/FrameworkList.xml
  cp "$H/sources/Directory.Build.props" $N/build/; for f in "$H"/sources/*.csproj; do n=$(basename "$f" .csproj); mkdir -p $N/build/$n; cp "$f" $N/build/$n/; done; for n in gl runner; do mkdir -p $N/build/$n; cp "$H/$n"/* $N/build/$n/; done
  mkdir -p ~/.nuget/NuGet $U/nuget-feed; echo '<?xml version="1.0" encoding="utf-8"?><configuration><packageSources><clear /><add key="local" value="/home/user/nuget-feed" /></packageSources></configuration>' > ~/.nuget/NuGet/NuGet.Config
  for n in cecil rocks stbi stbw ft atools xassert gl runner; do echo "building $n"; dotnet build $N/build/$n -c Release -v q 2>&1 | grep " error " | sort -u | head -5 || true; done
  python3 "$H/packages.py"; dotnet nuget locals global-packages --clear > /dev/null
}
standin(){
  source_of iOrange/bcdec "" bcdec; "$H/sync.sh" in; bash "$R/tools/standin/native/bc.sh" $N/bcdec; cp /usr/share/fonts/truetype/dejavu/DejaVuSans.ttf $S/fonts/fallback.ttf; ln -sfn "$R/data" $S/lib/data; ln -sfn "$R/tools/artkit" $U/art/tools
  [ -f "$R/Directory.Build.local.props" ] || echo '<Project><PropertyGroup><GameDir>/home/user/nogame</GameDir><GameRefs>/home/user/refs/managed</GameRefs><BepInExRefs>/home/user/refs/bepinex</BepInExRefs></PropertyGroup></Project>' > "$R/Directory.Build.local.props"
  # the owner's own settings, with this machine's folders
  sed -E -e 's#^(DarkestDungeon1Folder) *=.*#\1 = /home/user/dd1#' -e 's#^(NativeRoomSceneryFolder) *=.*#\1 = /home/user/art/pc/PrivateScenery#' -e 's#^(ExpeditionArtFolder) *=.*#\1 = /home/user/art/pc/PrivateExpeditionArt#' -e 's#^(HamletArtFolder) *=.*#\1 = /home/user/art/pc/PrivateHamletArt#' \
    -e 's#^(PaintedSceneryFolder) *=.*#\1 = /home/user/art/packs#' -e 's#^(HeroModelFolder) *=.*#\1 = /home/user/art/pc/PrivateHeroModels#' -e 's#^(ExportedBossModel) *=.*#\1 = /home/user/art/pc/PrivateBossModels/soul_of_cinder/soul_of_cinder.gltf#' $S/cfg/owner.cfg > $S/cfg/piral.darkestdungeon3.cfg
  cd "$R"; dotnet build src/DarkestDungeon3 -c Release -v q -p:Deploy=false -p:GameManaged=$U/refs/managed 2>&1 | grep " error " | sort -u | head -5 || true
  cd $S; for p in patch dump sig uses il stubber switches; do dotnet build $p -c Release -v q 2>&1 | grep " error " | sort -u | head -3 || true; done
  L="$R/src/DarkestDungeon3/bin/Release/net472"; dotnet patch/bin/Release/net8.0/patch.dll open open $U/refs/managed $U/refs/bepinex "$L/DarkestDungeon3.dll" "$L/DarkestDungeon3.Core.dll"; FULL=1 ./wire.sh | tail -3
  K=$U/patchcheck; mkdir -p $K/{all,stub,more}; rsync -a --exclude=bin --exclude=obj "$R/tools/standin/patchcheck/" $K/; cp $U/refs/bepinex/Mono.Cecil*.dll $K/more/; (cd $K; dotnet build -c Release -v q 2>&1 | grep " error " | head -3 || true); dotnet stubber/bin/Release/net8.0/stubber.dll $K/stub $U/refs/managed
}
check(){ cd $S; ./tests.sh; ./patches.sh | grep -E "patch classes|NOT"; . ./runs.sh; T=120 run check home=town film=.2 shot=check; echo "picture: $U/look/sim/check.png"; }
[ $# = 0 ] && set -- tools unpack packages standin check
for step; do echo "== $step"; $step; done
