#!/usr/bin/env python3
"""Bedient AF.MIXER unter macOS mit echter Maus und Tastatur und hält jeden Schritt als Bild fest. Dazu wird der Ton an
der virtuellen Soundkarte „BlackHole“ mitgeschnitten und geprüft.

Aufruf: drive.py <AF.MIXER.app> <Ausgabeordner>
Braucht: cliclick, sox, BlackHole als Standardausgabe, Bedienungshilfen und Bildschirmaufnahme für den Aufrufer erlaubt
"""
import array
import json
import math
import pathlib
import shutil
import subprocess
import sys
import time

application, output = pathlib.Path(sys.argv[1]).resolve(), pathlib.Path(sys.argv[2])
output.mkdir(parents=True, exist_ok=True)
home = pathlib.Path.home()
support = home / "Library" / "Application Support" / "AF.MIXER"
support.mkdir(parents=True, exist_ok=True)
(support / "settings.json").write_text(json.dumps({
    "IsFirstRunCompleted": True, "ShowStartPage": False, "ScanPluginsOnStart": False, "DesignGeneration": 1, "PerformanceGeneration": 1,
    "Language": "de", "Theme": "Dark", "IsPrecomputeEnabled": False, "CheckForUpdates": False, "IsDiagnosticsLogEnabled": True}))
log = (output / "lauf.txt").open("w")
shot_number = 0
LEFT, TOP, WIDTH, HEIGHT = 0, 40, 1600, 950


def note(text):
    print(text, flush=True)
    log.write(text + "\n")
    log.flush()


def run(*command):
    done = subprocess.run([str(part) for part in command], capture_output=True, text=True)
    if done.returncode:
        note(f"! {command[0]} {command[1] if len(command) > 1 else ''}: {done.stderr.strip()[:300]}")
    return done.stdout.strip()


def script(text):
    return run("osascript", "-e", text)


def shot(name, whole=False):
    global shot_number
    time.sleep(0.4)
    shot_number += 1
    area = [] if whole else ["-R", f"{LEFT},{TOP},{WIDTH},{HEIGHT}"]
    run("screencapture", "-x", *area, output / f"{shot_number:02d}-{name}.png")


def at(x, y):
    return f"{LEFT + x},{TOP + y}"


def click(x, y, kind="c"):
    run("cliclick", "-w", "60", f"m:{at(x, y)}", f"{kind}:{at(x, y)}")
    time.sleep(0.5)


def drag(x1, y1, x2, y2):
    steps = [f"m:{at(x1, y1)}", f"dd:{at(x1, y1)}"]
    steps += [f"dm:{at(x1 + (x2 - x1) * step // 10, y1 + (y2 - y1) * step // 10)}" for step in range(1, 11)]
    run("cliclick", "-w", "40", *steps, f"du:{at(x2, y2)}")
    time.sleep(0.5)


def key(code, *modifiers):
    using = " using {" + ", ".join(name + " down" for name in modifiers) + "}" if modifiers else ""
    script(f'tell application "System Events" to key code {code}{using}' if isinstance(code, int) else f'tell application "System Events" to keystroke "{code}"{using}')
    time.sleep(0.6)


ESCAPE, DELETE, SPACE = 53, 51, 49


def windows():
    return script('tell application "System Events" to get name of windows of (first process whose unix id is %d)' % process.pid)


def pixels(x, y, width, height):
    picture = output / "_.bmp"
    run("screencapture", "-x", "-t", "bmp", "-R", f"{LEFT + x},{TOP + y},{width},{height}", picture)
    content = picture.read_bytes()
    picture.unlink()
    return content[54:]


def motion(name, x, y, width, height):
    parts = []
    for _ in range(4):
        first = pixels(x, y, width, height)
        time.sleep(0.15)
        second = pixels(x, y, width, height)
        count = min(len(first), len(second))
        changed = sum(abs(first[index] - second[index]) > 10 for index in range(0, count, 7))
        parts.append(round(changed * 1000 / max(1, count / 7)))
    note(f"Bewegung {name}: {' '.join(map(str, parts))} Promille")


def sound(name, seconds=6):
    if shutil.which("sox") is None:
        note("Ton: sox fehlt")
        return
    recorder = subprocess.run(["sox", "-q", "-t", "coreaudio", "BlackHole 2ch", "-t", "f32", "-r", "48000", "-c", "2", "-", "trim", "0", str(seconds)], capture_output=True)
    samples = array.array("f", recorder.stdout[: len(recorder.stdout) // 8 * 8])
    if not samples:
        note("Ton: nichts aufgenommen: " + recorder.stderr.decode()[-300:])
        return
    silent, places = 0, []
    for index in range(0, len(samples), 2):
        if samples[index] == 0 and samples[index + 1] == 0:
            silent += 1
        else:
            if silent >= 96:
                places.append(f"{(index // 2 - silent) / 48000:.3f} s ({silent / 48:.1f} ms)")
            silent = 0
    level = math.sqrt(sum(value * value for value in samples) / len(samples))
    note(f"Ton {name}: {len(samples) / 96000:.1f} s, Effektivwert {20 * math.log10(max(level, 1e-9)):.1f} dB, Spitze {max(map(abs, samples)):.2f}, Lücken {len(places)} {', '.join(places)}")


def load(name):
    values = run("ps", "-o", "%cpu=,rss=", "-p", process.pid).split()
    if len(values) == 2:
        note(f"Last {name}: {values[0]} % eines Kerns, {int(values[1]) // 1000} MB")


started = time.time()
process = subprocess.Popen([str(application / "Contents" / "MacOS" / "AF.Mixer")], stdout=(output / "ausgabe.txt").open("w"), stderr=subprocess.STDOUT, cwd=home)
while time.time() - started < 90 and process.poll() is None and "AF.MIXER" not in windows():
    time.sleep(0.5)
note(f"Hauptfenster nach {(time.time() - started) * 1000:.0f} ms: {windows()}")
if process.poll() is not None:
    note(f"beendet: {process.poll()} " + (output / "ausgabe.txt").read_text()[-3000:])
    sys.exit(1)
time.sleep(6)
shot("start", whole=True)
note("Bildschirm: " + script('tell application "Finder" to get bounds of window of desktop'))
script(f'tell application "System Events" to tell (first process whose unix id is {process.pid}) to set position of window 1 to {{{LEFT}, {TOP}}}')
script(f'tell application "System Events" to tell (first process whose unix id is {process.pid}) to set size of window 1 to {{{WIDTH}, {HEIGHT}}}')
time.sleep(4)
shot("hauptfenster", whole=True)
load("Ruhe")

# Wiedergabe: Bewegung und Ton
click(50, 75)
click(84, 75)
time.sleep(9)
shot("spielt")
sound("Arrangement")
motion("Arrangement", 430, 230, 880, 260)
load("Wiedergabe")
click(50, 75)
click(490, 123)
time.sleep(8)
shot("visualizer")
motion("Visualizer", 290, 160, 720, 400)
load("Visualizer")
click(124, 75)
click(62, 123)

# Bedienung
click(200, 21)
shot("menue")
key(ESCAPE)
key(ESCAPE)
click(300, 275)
shot("spur-gewaehlt")
drag(313, 612, 313, 590)
shot("fader")
click(1100, 290, "rc")
shot("clip-rechtsklick")
key(ESCAPE)
drag(1420, 440, 700, 370)
shot("klang-abgelegt")
key("z", "command")
for name, x in (("mixer", 145), ("spielplatz", 242), ("automation", 330), ("routing", 412)):
    click(x, 123)
    time.sleep(1)
    shot(name)
click(62, 123)
click(1180, 275, "dc")
time.sleep(2)
shot("drum-editor")
click(1180, 365, "dc")
time.sleep(1)
shot("piano-roll")
key("e", "command", "shift")
time.sleep(4)
shot("instrument-fenster", whole=True)
note("Fenster: " + windows())
key("w", "command")
time.sleep(1)
key("p", "command", "shift")
time.sleep(2)
shot("projekt-einstellungen")
key(ESCAPE)
key("o", "command")
time.sleep(4)
shot("datei-oeffnen", whole=True)
key(ESCAPE)
time.sleep(1)
key("e", "command")
time.sleep(2)
shot("export")
key(ESCAPE)
key("r", "command", "shift")
time.sleep(2)
shot("aufnahme-fenster", whole=True)
key(ESCAPE)
key(",", "command")
time.sleep(2)
for page in range(12):
    click(110, 181 + 35 * page)
    shot(f"einstellung-{page + 1}")
click(30, 140)
time.sleep(1)
click(700, 21, "dc")
time.sleep(2)
shot("gross", whole=True)
click(700, 21, "dc")
time.sleep(2)
drag(700, 21, 760, 61)
shot("verschoben", whole=True)
note(f"läuft noch: {process.poll() is None}")
script(f'tell application "System Events" to set frontmost of (first process whose unix id is {process.pid}) to true')
key("q", "command")
time.sleep(4)
shot("beenden", whole=True)
if process.poll() is None:
    note("Fenster beim Beenden: " + windows())
    process.terminate()
    time.sleep(3)
note(f"Ende: {process.poll()}")
diagnosis = support / "diagnose.txt"
if diagnosis.exists():
    (output / "diagnose.txt").write_text(diagnosis.read_text())
