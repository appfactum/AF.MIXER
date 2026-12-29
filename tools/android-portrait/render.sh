#!/bin/sh
# Rendert jede Lichtquelle einzeln nach lay2 und legt die Bilder für den Visualizer ab. Dauer ohne Grafikkarte: etwa 30 Minuten.
set -e
[ -d mh ] || git clone --depth 1 https://github.com/makehumancommunity/makehuman.git mh
mkdir -p lay2
for light in key rimleft rimright cup face low mid high inner; do
  samples=32; [ $light = key ] && samples=72
  python scene.py --layer $light --out lay2/$light --w 1920 --h 1080 --spp $samples --crop .30,1,0,1 --close 1.06 --angle 56 --roll 24 --lens 100 --ax -.55 --az 6.66 --cz 5.7 --sx -.060 --sy .018
done
python export.py
