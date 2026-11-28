#!/bin/bash
# Usage: tools/fetch_assets.sh ; downloads the free CC0 packs (no account needed) into _downloads/ and copies
# the models the game uses into Assets/Resources/Models. Kenney: kenney.nl, Quaternius: itch.io page, Poly Haven API.
set -e
cd "$(dirname "$0")/.."
UA="Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130 Safari/537.36"
D=_downloads; mkdir -p $D/kenney $D/quaternius $D/polyhaven
for k in toy-car-kit platformer-kit city-kit-suburban coaster-kit mini-characters fantasy-town-kit holiday-kit; do
  [ -d $D/kenney/$k ] && continue
  J=$(mktemp)
  id=$(curl -s -A "$UA" -c $J https://kenney.nl/assets/$k | grep -oE "data-download-id='[0-9a-f]+'" | head -1 | cut -d"'" -f2)
  url=$(curl -s -A "$UA" -b $J -H "Referer: https://kenney.nl/assets/$k" "https://kenney.nl/download-link/$id" | python3 -c "import json,sys;print(json.load(sys.stdin)['url'])")
  curl -s -A "$UA" -b $J -H "Referer: https://kenney.nl/assets/$k" -L -o $D/kenney/$k.zip "$url"
  mkdir -p $D/kenney/$k && (cd $D/kenney/$k && unzip -qo ../$k.zip)
done
if [ ! -d $D/quaternius/up ]; then
  U=https://quaternius.itch.io/ultimate-platformer-pack; J=$(mktemp)
  T=$(curl -s -A "$UA" -c $J -b $J $U | grep -oE 'name="csrf_token" value="[^"]+"' | head -1 | cut -d'"' -f4)
  DL=$(curl -s -A "$UA" -c $J -b $J -X POST --data-urlencode "csrf_token=$T" -H "Referer: $U" $U/download_url | python3 -c "import json,sys;print(json.load(sys.stdin)['url'])")
  P=$(curl -s -A "$UA" -c $J -b $J "$DL"); T=$(echo "$P" | grep -oE 'name="csrf_token" value="[^"]+"' | head -1 | cut -d'"' -f4)
  ID=$(echo "$P" | grep -oE 'data-upload_id="[0-9]+"' | head -1 | grep -oE '[0-9]+')
  F=$(curl -s -A "$UA" -c $J -b $J -X POST --data-urlencode "csrf_token=$T" -H "Referer: $DL" "$U/file/$ID?source=game_download&after_download_lightbox=true" | python3 -c "import json,sys;print(json.load(sys.stdin)['url'])")
  curl -sL -A "$UA" -o $D/quaternius/up.zip "$F"; mkdir -p $D/quaternius/up && (cd $D/quaternius/up && unzip -qo ../up.zip)
fi
[ -f $D/polyhaven/sky_2k.hdr ] || curl -s -o $D/polyhaven/sky_2k.hdr https://dl.polyhaven.org/file/ph-assets/HDRIs/hdr/2k/kloofendal_48d_partly_cloudy_puresky_2k.hdr

M=Assets/Resources/Models; mkdir -p $M Assets/Resources/Sky
cp $D/polyhaven/sky_2k.hdr Assets/Resources/Sky/sky.hdr
kit() { # kit <folder> <name> <models...>
  local src="$D/kenney/$1/Models/FBX format" dst=$M/$2; mkdir -p $dst/Textures
  cp "$src"/Textures/* $dst/Textures/; cp $D/kenney/$1/License.txt $dst/License.txt
  shift 2; for m in "$@"; do cp "$src/$m.fbx" $dst/; done
}
kit toy-car-kit car vehicle-suv vehicle-racer item-cone gate gate-finish tree tree-pine item-coin-gold
kit platformer-kit plat flag flowers flowers-tall fence-straight fence-low-straight grass mushrooms plant rocks stones tree tree-pine hedge sign
kit city-kit-suburban city building-type-a building-type-b building-type-c building-type-d building-type-e building-type-f building-type-g building-type-h tree-large tree-small planter
kit coaster-kit fair stall-drinks stall-food stall-information bench flowers tree tree-large park-entrance trash
kit mini-characters mini character-female-a character-female-b character-male-a character-male-b character-male-c character-female-c
kit fantasy-town-kit town banner-red banner-green lantern stall-red stall-green cart fountain-round
kit holiday-kit holiday lights-colored present-a-round present-b-cube
Q="$D/quaternius/up/$(ls $D/quaternius/up | head -1)"; mkdir -p $M/quat; cp "$Q/License.txt" $M/quat/License.txt
cp "$Q/Character/FBX/Character.fbx" $M/quat/
for m in Tree Tree_Fruit Bush Bush_Fruit Grass_1 Grass_2 Grass_3 Rock_1 Rock_2 Cloud_1 Cloud_2 Cloud_3; do cp "$Q/Nature/FBX/$m.fbx" $M/quat/; done
for m in Star Coin Heart; do cp "$Q/Powerups and Pickups/FBX/$m.fbx" $M/quat/; done
for m in Chest Fence_1 Fence_Middle Bridge_Small Goal_Flag Plant_Large Plant_Small; do cp "$Q/Level and Mechanics/FBX/$m.fbx" $M/quat/; done
cp _downloads/pad/pad3d.fbx $M/pad3d.fbx 2>/dev/null || true
du -sh $M Assets/Resources/Sky

# ---------------------------------------------------------------- sounds (Kenney CC0) and music (OpenGameArt CC0)
for k in interface-sounds digital-audio impact-sounds music-jingles; do
  [ -d $D/kenney/$k ] && continue
  J=$(mktemp)
  id=$(curl -s -A "$UA" -c $J https://kenney.nl/assets/$k | grep -oE "data-download-id='[0-9a-f]+'" | head -1 | cut -d"'" -f2)
  url=$(curl -s -A "$UA" -b $J -H "Referer: https://kenney.nl/assets/$k" "https://kenney.nl/download-link/$id" | python3 -c "import json,sys;print(json.load(sys.stdin)['url'])")
  curl -s -A "$UA" -b $J -H "Referer: https://kenney.nl/assets/$k" -L -o $D/kenney/$k.zip "$url"
  mkdir -p $D/kenney/$k && (cd $D/kenney/$k && unzip -qo ../$k.zip)
done
mkdir -p $D/music
get() { [ -f $D/music/$2 ] || curl -sL -A "$UA" -o $D/music/$2 "$1"; }
get "https://opengameart.org/sites/default/files/song17.mp3" menu.mp3
get "https://opengameart.org/sites/default/files/the_field_of_dreams.mp3" dreams.mp3
get "https://opengameart.org/sites/default/files/flowerbed_fields.ogg" garden.ogg
get "https://opengameart.org/sites/default/files/apple_cider.ogg" road.ogg
get "https://opengameart.org/sites/default/files/Children%27s%20March%20Theme.mp3" fair.mp3
A=Assets/Resources/Audio
find $A -maxdepth 1 \( -name "*.wav" -o -name "*.ogg" -o -name "*.mp3" \) ! -name "tone.wav" ! -name "engine.wav" -delete
find $A -maxdepth 1 -name "*.meta" | while read m; do [ -f "${m%.meta}" ] || rm "$m"; done
cp $D/music/menu.mp3 $A/m_menu.mp3; cp $D/music/dreams.mp3 $A/m_menu_2.mp3; cp $D/music/garden.ogg $A/m_garden.ogg
cp $D/music/road.ogg $A/m_road.ogg; cp $D/music/fair.mp3 $A/m_fair.mp3
snd() { # snd <name> <pack> <files...>: the files become name, name_2, name_3 ...
  local n=$1 pack=$2 i=1; shift 2
  for f in "$@"; do local src=$(find $D/kenney/$pack -name "$f.ogg" | head -1); local dst=$n; [ $i -gt 1 ] && dst=${n}_$i; cp "$src" $A/$dst.ogg; i=$((i+1)); done
}
snd click interface-sounds click_001 click_002 click_003
snd tick interface-sounds tick_001 tick_002
snd press interface-sounds select_004 select_006 select_008
snd pop interface-sounds drop_001 drop_002 drop_003 drop_004
snd collect interface-sounds confirmation_001 confirmation_002 confirmation_003
snd sparkle interface-sounds glass_001 glass_003 glass_005
snd success music-jingles jingles_PIZZI00 jingles_PIZZI04 jingles_PIZZI10
snd coin interface-sounds select_001 select_002 select_003
snd whoosh interface-sounds maximize_001 maximize_002 maximize_003
snd star interface-sounds glass_004 glass_002 confirmation_004
snd confetti music-jingles jingles_PIZZI05 jingles_PIZZI09
snd boing digital-audio phaseJump1 phaseJump2 phaseJump3
snd chest music-jingles jingles_PIZZI08
snd bump impact-sounds impactSoft_medium_000 impactSoft_medium_001 impactSoft_medium_002
snd ding interface-sounds bong_001
snd puff impact-sounds impactSoft_heavy_000 impactSoft_heavy_001
snd connect interface-sounds confirmation_004
snd sticker music-jingles jingles_PIZZI12 jingles_PIZZI14
ls $A | grep -v meta | wc -l
