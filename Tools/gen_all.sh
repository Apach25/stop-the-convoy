#!/bin/zsh
cd "$(dirname "$0")"; source ./cfenv.sh
M=${M:-@cf/black-forest-labs/flux-2-klein-9b}
S="stylized hand-painted cartoon mobile game art, sci-fi, thick clean dark outlines, soft cel shading, saturated colors, glowing neon accents, high detail, single object centered with margin, isolated on plain flat pure white background, no text, no ground shadow"
TOP="orthographic top-down view looking straight down from directly above, bird's-eye view, no perspective, no side visible"
g(){ [ -f raw/$1.png ] && return; python3 gen.py $M raw/$1.png "$2" ${3:-1024} ${4:-1024} ${5:-11}; }
g truck "top-down car sprite for a 2D top-down shooter game like classic GTA 2, viewed exactly from straight above, only the roof visible, vertical vehicle pointing UP, armored sci-fi convoy truck, cab at the top, armored cargo box at the bottom, purple and violet armor plates, magenta neon stripes, perfectly symmetric left and right, $S" 768 1024
g truck_heavy "top-down car sprite for a 2D top-down shooter game like classic GTA 2, viewed exactly from straight above, only the roof visible, vertical vehicle pointing UP, heavy armored sci-fi tank truck with thick ram plate at the top front, crimson red and black armor plates, red neon lights, perfectly symmetric left and right, $S" 768 1024
g turret_base "2D game sprite, $TOP, square armored gun turret platform base seen from above, no gun, steel blue plates with rounded corners, bolts, glowing cyan light strips on the edges, circular empty socket in the middle, symmetric, $S"
g turret_head "2D game sprite, $TOP, rotating cannon turret head seen from above, round armored body in the lower half, long double gun barrel pointing straight UP to the top edge, white and steel blue armor, glowing cyan energy core, symmetric left and right, $S" 768 1024
g core "2D game sprite, $TOP, sci-fi energy reactor core seen from above, octagonal dark metal housing with vents and bolts, big glowing amber orange energy orb in the center, symmetric, $S"
g explosion "2D game effect sprite, cartoon explosion burst seen from above, round fireball orange yellow core, grey smoke puffs around, sparks, $S"
g floor_tile "seamless tileable texture, $TOP, sci-fi military base metal floor plates, dark teal graphite steel panels, rivets, seams, subtle scratches and hazard marks, flat even lighting, fills the entire image edge to edge, stylized hand-painted cartoon game art" 1024 1024
g road_tile "seamless tileable texture, $TOP, straight road segment running horizontally from left edge to right edge, dark asphalt, yellow dashed center line, light grey metal curbs along top and bottom edges, flat even lighting, fills the entire image, stylized hand-painted cartoon game art" 1024 512
echo ALL_DONE
