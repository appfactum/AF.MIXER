#!/usr/bin/env python3
"""Bedient AF.MIXER unter Linux mit echter Maus und Tastatur (X11) – dieselben Schritte und Bildnamen wie
tools/avalonia/drive.ps1 unter Windows, damit sich die Bilder nebeneinanderlegen lassen. Dazu wird der Ton am Tonserver
mitgeschnitten und geprüft.

Aufruf: drive.py <Programm> <Ausgabeordner>     Braucht: xdotool, ImageMagick, parec, einen X-Server mit Fensterverwaltung
"""
import array
import json
import math
import os
import pathlib
import subprocess
import sys
import time

program, output = pathlib.Path(sys.argv[1]).resolve(), pathlib.Path(sys.argv[2])
output.mkdir(parents=True, exist_ok=True)
home = pathlib.Path(os.environ["HOME"])
log = (output / "lauf.txt").open("w")
settings = home / ".config" / "AF.MIXER" / "settings.json"
settings.parent.mkdir(parents=True, exist_ok=True)
settings.write_text(json.dumps({
    "IsFirstRunCompleted": True, "ShowStartPage": False, "ScanPluginsOnStart": False, "DesignGeneration": 1, "PerformanceGeneration": 1,
    "Language": "de", "Theme": "Dark", "IsPrecomputeEnabled": False, "CheckForUpdates": False, "IsDiagnosticsLogEnabled": True}))
shot_number = 0


def note(text):
    print(text, flush=True)
    log.write(text + "\n")
    log.flush()


def run(*command):
    return subprocess.run([str(part) for part in command], capture_output=True, text=True).stdout.strip()


def xdo(*arguments):
    return run("xdotool", *arguments)


def shot(name, width=1600, height=950):
    global shot_number
    time.sleep(0.3)
    shot_number += 1
    run("import", "-window", "root", "-crop", f"{width}x{height}+0+0", "+repage", output / f"{shot_number:02d}-{name}.png")


def move(x, y):
    xdo("mousemove", "--sync", x, y)


def click(x, y, count=1, button=1):
    move(x, y)
    time.sleep(0.15)
    for _ in range(count):
        xdo("mousedown", button)
        time.sleep(0.04)
        xdo("mouseup", button)
        time.sleep(0.05)
    time.sleep(0.45)


def drag(x1, y1, x2, y2, name=None):
    move(x1, y1)
    time.sleep(0.15)
    xdo("mousedown", 1)
    for step in range(1, 13):
        move(x1 + (x2 - x1) * step // 12, y1 + (y2 - y1) * step // 12)
        time.sleep(0.03)
    if name:
        shot(name)
    xdo("mouseup", 1)
    time.sleep(0.4)


def key(*names):
    xdo("key", "--clearmodifiers", "+".join(names))
    time.sleep(0.4)


def type_text(text):
    xdo("type", "--delay", 50, text)
    time.sleep(0.4)


def pixels(x, y, width, height):
    return subprocess.run(["import", "-window", "root", "-crop", f"{width}x{height}+{x}+{y}", "+repage", "-depth", "8", "rgb:-"], capture_output=True).stdout


def motion(name, x, y, width, height):
    """Anteil der Bildpunkte in Promille, die sich zwischen zwei Aufnahmen geändert haben."""
    parts = []
    for _ in range(4):
        first = pixels(x, y, width, height)
        time.sleep(0.18)
        second = pixels(x, y, width, height)
        changed = sum(abs(first[i] - second[i]) + abs(first[i + 1] - second[i + 1]) + abs(first[i + 2] - second[i + 2]) > 24 for i in range(0, min(len(first), len(second)) - 2, 9))
        parts.append(round(changed * 1000 / (len(first) / 9)))
    note(f"Bewegung {name}: {' '.join(map(str, parts))} Promille")


def sound(name, seconds=5):
    """Schneidet mit, was am Standardgerät ankommt: Pegel und Lücken."""
    monitor = run("pactl", "get-default-sink") + ".monitor"
    recorder = subprocess.Popen(["parec", "-d", monitor, "--format=float32le", "--rate=48000", "--channels=2"], stdout=subprocess.PIPE)
    data = recorder.stdout.read(seconds * 48000 * 8)
    recorder.kill()
    samples = array.array("f", data[: len(data) // 8 * 8])
    gaps, silent, places = 0, 0, []
    for index in range(0, len(samples), 2):
        if samples[index] == 0 and samples[index + 1] == 0:
            silent += 1
            gaps += silent == 96
        else:
            if silent >= 96:
                places.append(f"{(index // 2 - silent) / 48000:.3f} s ({silent / 48:.1f} ms)")
            silent = 0
    level = math.sqrt(sum(value * value for value in samples) / max(1, len(samples)))
    note(f"Ton {name}: Effektivwert {20 * math.log10(max(level, 1e-9)):.1f} dB, Spitze {max(map(abs, samples), default=0):.2f}, Lücken {gaps} {', '.join(places)}")


def load(name):
    def ticks():
        fields = pathlib.Path(f"/proc/{process.pid}/stat").read_text().rsplit(")", 1)[1].split()
        return int(fields[11]) + int(fields[12])
    start, began = ticks(), time.time()
    time.sleep(3)
    used = (ticks() - start) / os.sysconf("SC_CLK_TCK") / (time.time() - began) * 100
    memory = int(pathlib.Path(f"/proc/{process.pid}/statm").read_text().split()[1]) * 4096 // 1_000_000
    note(f"Last {name}: {used:.0f} % eines Kerns, {memory} MB")


def windows():
    found = {}
    for identifier in xdo("search", "--onlyvisible", "--pid", process.pid).split():
        name = xdo("getwindowname", identifier)
        if name:
            found[identifier] = name
    return found


started = time.time()
process = subprocess.Popen([str(program)], stdout=(output / "ausgabe.txt").open("w"), stderr=subprocess.STDOUT, cwd=home)
for moment in range(1, 3):
    time.sleep(1.5)
    shot(f"start-{moment}")
main = None
while main is None and time.time() - started < 120 and process.poll() is None:
    time.sleep(0.5)
    main = next((identifier for identifier, name in windows().items() if name.endswith("AF.MIXER")), None)
note(f"Hauptfenster nach {(time.time() - started) * 1000:.0f} ms: {windows()}")
if main is None:
    note((output / "ausgabe.txt").read_text()[-3000:])
    sys.exit(1)
time.sleep(5)
xdo("windowsize", "--sync", main, 1600, 950)
xdo("windowmove", "--sync", main, 0, 0)
time.sleep(4)
move(760, 700)
shot("hauptfenster")
load("Ruhe")

# Wiedergabe: Bewegung und Ton
click(50, 75)
click(84, 75)
time.sleep(9)
shot("spielt")
sound("Arrangement")
motion("Arrangement", 430, 230, 880, 260)
load("Wiedergabe im Arrangement")
click(50, 75)
click(490, 123)
time.sleep(8)
shot("visualizer-spielt")
motion("Visualizer", 290, 160, 720, 400)
load("Visualizer bei Wiedergabe")
for style in (1, 3):
    click(110 + 162 * style, 640)
    time.sleep(2)
    shot(f"visualizer-stil-{style}")
    motion(f"Visualizer Stil {style}", 290, 160, 720, 400)
click(124, 75)
click(62, 123)
for instrument in ("NEBULA", "SCHWARM"):
    click(1460, 225)
    key("ctrl", "a")
    type_text(instrument.lower())
    time.sleep(1)
    click(1450, 405)
    click(1492, 692)
    time.sleep(3)
    key("ctrl", "shift", "e")
    time.sleep(4)
    editor = next((identifier for identifier in windows() if identifier != main), None)
    note(f"Fenster {instrument}: {windows().get(editor)}")
    if editor:
        xdo("windowsize", "--sync", editor, 1480, 1040)
        xdo("windowmove", "--sync", editor, 0, 0)
        time.sleep(1)
        click(745, 80)
        time.sleep(2)
        shot(f"instrument-{instrument}")
        motion(instrument, 40, 250, 1300, 300)
        xdo("windowclose", editor)
        time.sleep(1)
    xdo("windowactivate", "--sync", main)
click(1460, 225)
key("ctrl", "a")
key("Delete")
click(50, 75)

# Bedienung
click(62, 21)
shot("menue-projekt")
key("Escape")
key("Escape")
move(205, 75)
time.sleep(1.5)
shot("tooltip")
click(300, 275)
shot("spur-gewaehlt")
drag(313, 612, 313, 590, "fader-ziehen")
shot("fader-danach")
click(1100, 290, button=3)
shot("clip-rechtsklick")
key("Escape")
drag(1420, 440, 700, 370, "klang-ziehen")
shot("klang-abgelegt")
key("ctrl", "z")
for name, x in (("mixer", 145), ("spielplatz", 242), ("automation", 330), ("routing", 412)):
    click(x, 123)
    time.sleep(1)
    shot(name)
    if name == "mixer":
        click(1128, 222)
        shot("anzeige-liste")
        click(1100, 300)
        shot("anzeige-gewaehlt")
click(62, 123)
time.sleep(1)
click(1180, 275, 2)
time.sleep(2)
shot("drum-editor")
click(1180, 365, 2)
time.sleep(1)
shot("piano-roll")
key("ctrl", "shift", "p")
time.sleep(2)
shot("projekt-einstellungen")
key("Escape")
time.sleep(1)
key("ctrl", "o")
time.sleep(4)
shot("datei-oeffnen")
key("Escape")
time.sleep(1)
key("ctrl", "e")
time.sleep(2)
shot("export")
key("Escape")
time.sleep(1)
click(760, 21, 2)
time.sleep(2)
shot("maximiert", 1920, 1080)
click(760, 21, 2)
time.sleep(2)
shot("wiederhergestellt")
click(1232, 21)
time.sleep(2)
shot("hell")
click(1260, 21)
time.sleep(1)
key("ctrl", "comma")
time.sleep(1)
for page in range(12):
    click(110, 181 + 35 * page)
    shot(f"einstellung-{page + 1}")
click(30, 140)
click(62, 123)
time.sleep(1)
for name, x in (("loops", 1420), ("dateien", 1485), ("plugins", 1545)):
    click(x, 184)
    time.sleep(1)
    shot(name)
key("ctrl", "shift", "r")
time.sleep(2)
shot("aufnahme-fenster")
key("Escape")
note(f"läuft noch: {process.poll() is None}")
click(1580, 21)
time.sleep(4)
shot("schliessen")
if process.poll() is None:
    note(f"Fenster beim Schließen: {windows()}")
    process.terminate()
    time.sleep(3)
note(f"Ende: {process.poll()}")
diagnosis = home / ".local" / "share" / "AF.MIXER" / "diagnose.txt"
if diagnosis.exists():
    (output / "diagnose.txt").write_text(diagnosis.read_text())
