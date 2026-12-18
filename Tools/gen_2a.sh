#!/bin/zsh
# Stage 2A: extra sprites in the same style as gen_all.sh. Skips files that already exist in raw/.
cd "$(dirname "$0")"; source ./cfenv.sh
M=${M:-@cf/black-forest-labs/flux-2-klein-9b}
S="stylized hand-painted cartoon mobile game art, sci-fi, thick clean dark outlines, soft cel shading, saturated colors, glowing neon accents, high detail, single object centered with margin, isolated on plain flat pure white background, no text, no ground shadow"
TOP="orthographic top-down view looking straight down from directly above, bird's-eye view, no perspective, no side visible"
CAR="top-down car sprite for a 2D top-down shooter game like classic GTA 2, viewed exactly from straight above, only the roof visible, vertical vehicle pointing UP, perfectly symmetric left and right"
g(){ [ -f raw/$1.png ] && { echo skip $1; return; }; python3 gen.py $M raw/$1.png "$2" ${3:-1024} ${4:-1024} ${5:-11}; }
jobs_max=3
run(){ g "$@" & while (( $(jobs -r | wc -l) >= jobs_max )); do sleep 2; done; }
run enemy_buggy "$CAR, small fast sci-fi raider buggy, open cockpit with roll cage at the top, big chunky wheels sticking out on the sides, lime green and black armor, green neon lights, $S" 768 1024
run enemy_apc "$CAR, wide heavy armored sci-fi personnel carrier, six wheels, thick sloped armor plates, small turret hatch on the roof, olive orange and dark grey armor, orange warning lights, $S" 768 1024
run enemy_shield "$CAR, sci-fi armored truck carrying a big round energy shield generator dish on the roof, glowing blue hexagon energy dome emitter, white and deep blue armor, blue neon, $S" 768 1024
run enemy_drone "2D game sprite, $TOP, small military quadcopter attack drone seen from above, X shaped frame, four round spinning propellers at the corners, central armored body with a red glowing eye, dark grey and red, symmetric, $S"
run enemy_boss "$CAR, huge heavy sci-fi armored tanker truck, long fuel tank cylinder cargo with glowing yellow weak point vents, massive front ram bumper at the top, black and hazard yellow armor stripes, $S" 768 1024
run truck_wreck "$CAR, burnt destroyed wreck of a sci-fi armored truck, charred black metal, broken armor plates, bent frame, embers glowing orange in cracks, smoke stains, $S" 768 1024
run core_shell "2D game sprite, $TOP, octagonal sci-fi reactor housing seen from above, thick dark steel frame with vents, bolts, cables and cyan light strips, large perfectly round EMPTY hole in the center showing nothing, symmetric, $S"
run debris "2D game sprite sheet, $TOP, four separate pieces of broken metal scrap debris arranged in a 2x2 grid with wide white gaps between them, bent armor plate, torn wheel, twisted pipe, jagged panel shard, dark grey steel with burnt edges, $S"
run casing "2D game sprite, $TOP, a single brass bullet shell casing lying on its side seen from above, shiny golden brass cylinder, vertical, $S" 512 1024
run wall_panel "seamless tileable texture, $TOP, sci-fi military base outer wall strip running vertically from top edge to bottom edge, thick steel bulkhead panels, horizontal pipes and cables, maintenance hatches, small round warning lamps glowing cyan, hazard stripes on the inner edge, dark navy blue steel, flat even lighting, fills the entire image edge to edge, stylized hand-painted cartoon game art" 512 1024
run road_arrows "seamless tileable texture, $TOP, straight road segment running horizontally from left edge to right edge, dark asphalt, glowing cyan chevron arrows pointing RIGHT painted in the middle of the lane, light grey metal curbs along top and bottom edges, flat even lighting, fills the entire image, stylized hand-painted cartoon game art" 1024 512
wait
echo ALL_DONE
