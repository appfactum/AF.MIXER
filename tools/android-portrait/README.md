# Kopf des Visualizer-Stils „Androidin“

Quelle der Bilder in `src/AF.Mixer.Visuals/Android`: eine Blender-Szene, vollständig als Skript.

- `headmesh.py` formt das Gesicht aus dem Grundnetz von MakeHuman (CC0 1.0).
- `scene.py` baut Schale, Technik, Wirbelsäule und Kopfhörer und rendert eine Lichtquelle je Aufruf.
- `export.py` staucht die Bilder und zeichnet die Segmente des Leuchtrings ein.

Aufruf in diesem Ordner: `pip install bpy opencv-python-headless OpenEXR`, dann `sh render.sh`.
