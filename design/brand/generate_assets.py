"""Erzeugt alle Bild-Assets von AF.MIXER aus Vektor-Vorlagen.

Generates every AF.MIXER image asset from vector templates.

Ausgaben (relativ zum Repository):
  src/AF.Mixer.App/Assets/AF.Mixer.ico          Programm-Icon (16–256 px, kleine Größen pixelgenau)
  src/AF.Mixer.App/Assets/AF.Mixer.Project.ico  Icon der .afmix-Projektdateien
  installer/assets/wizard-large-{light,dark}-*.png   linkes Bild im Setup (Willkommen, Fertig), je DPI-Stufe
  installer/assets/wizard-small-*.png           kleines Bild oben rechts im Setup, je DPI-Stufe
  design/brand/af-mixer-mark.svg                Vorlage des Zeichens (256 × 256)
  design/brand/af-mixer-icon-256.png            Zeichen als PNG
  design/brand/af-mixer-logo-{light,dark}.png   Zeichen mit Schriftzug (README; light = für helle Flächen)

Das Zeichen ist das Logo der Titelleiste (src/AF.Mixer.App/Themes/Chrome.xaml): fünf weiße Pegelstriche auf der
Akzentfarbe #2F6FEB. Schrift: Inter (SIL Open Font License), nur in die Bilder gerendert, nicht mitgeliefert.

Benötigt: Python 3, rsvg-convert (librsvg), ImageMagick (convert), Schrift Inter. Aufruf im Repository:
    python3 design/brand/generate_assets.py
"""

from __future__ import annotations

import math
import pathlib
import shutil
import subprocess
import tempfile

ROOT = pathlib.Path(__file__).resolve().parents[2]
APP_ASSETS = ROOT / "src" / "AF.Mixer.App" / "Assets"
INSTALLER_ASSETS = ROOT / "installer" / "assets"
BRAND = ROOT / "design" / "brand"

ACCENT_LIGHT = "#4C8BFF"
ACCENT = "#2F6FEB"
ACCENT_DEEP = "#1F4FC4"
SURFACE_DARK = "#121418"
PANEL_DARK = "#1B1E24"
TEXT_DARK = "#1B1F27"
TEXT_ON_DARK = "#E9EBEF"
TEXT_SECONDARY_DARK = "#A0A7B4"

# Pegelstriche des Titelleisten-Logos (22er-Raster): x-Mitte und sichtbare Länge inklusive runder Enden.
# Der erste ist ein Punkt, die übrigen stehen senkrecht um die Mittellinie.
MARK_CENTERS = (3.75, 7.5, 11.0, 14.5, 18.0)
MARK_LENGTHS = (1.7, 7.7, 13.7, 6.7, 3.7)
MARK_STROKE = 1.7

# Kleine Icon-Größen pixelgenau: (Rand, Eckenradius, Strichbreite, linke Kanten der Striche, Höhen der Striche).
PIXEL_ICONS = {
    16: (0, 3.5, 2, (1, 4, 7, 10, 13), (2, 6, 12, 6, 2)),
    20: (1, 4.0, 2, (3, 6, 9, 12, 15), (2, 6, 12, 6, 4)),
    24: (1, 5.0, 2, (3, 7, 11, 15, 19), (2, 8, 14, 6, 4)),
    32: (1, 7.0, 3, (5, 10, 15, 20, 25), (3, 10, 18, 9, 5)),
    40: (2, 8.5, 3, (6, 12, 18, 24, 30), (3, 12, 22, 11, 6)),
    48: (2, 10.0, 4, (8, 15, 22, 29, 36), (4, 16, 28, 14, 6)),
    64: (2, 14.0, 6, (9, 19, 29, 39, 49), (6, 22, 38, 18, 8)),
}


def run(*arguments: str) -> None:
    subprocess.run(arguments, check=True)


def render(svg: str, path: pathlib.Path, width: int, height: int | None = None) -> None:
    """Rendert SVG-Text als PNG mit genau dieser Pixelgröße."""
    with tempfile.NamedTemporaryFile("w", suffix=".svg", delete=False, encoding="utf-8") as svg_file:
        svg_file.write(svg)
    try:
        run("rsvg-convert", "-w", str(width), "-h", str(height or width), "-o", str(path), svg_file.name)
    finally:
        pathlib.Path(svg_file.name).unlink()


def gradient(identifier: str, start: str, end: str, x2: float = 1.0, y2: float = 1.0) -> str:
    return (f'<linearGradient id="{identifier}" x1="0" y1="0" x2="{x2}" y2="{y2}">'
            f'<stop offset="0" stop-color="{start}"/><stop offset="1" stop-color="{end}"/></linearGradient>')


def mark_strokes(left: float, top: float, size: float, color: str, stroke_scale: float = 1.0) -> str:
    """Die fünf Pegelstriche in ein Quadrat der Kantenlänge size (Koordinaten wie im 22er-Logo)."""
    scale = size / 22.0
    width = MARK_STROKE * scale * stroke_scale
    center_y = top + 11.0 * scale
    parts = []
    for center_x, length in zip(MARK_CENTERS, MARK_LENGTHS):
        x = left + center_x * scale
        height = max(length * scale, width)
        parts.append(f'<rect x="{x - width / 2:.3f}" y="{center_y - height / 2:.3f}" width="{width:.3f}" '
                     f'height="{height:.3f}" rx="{width / 2:.3f}" fill="{color}"/>')
    return "".join(parts)


def icon_svg(size: int) -> str:
    """Programm-Icon: Akzent-Quadrat mit Pegelstrichen; kleine Größen pixelgenau."""
    defs = icon_defs()
    if size in PIXEL_ICONS:
        margin, radius, stroke, lefts, heights = PIXEL_ICONS[size]
        box = size - 2 * margin
        center_y = size / 2
        bars = "".join(
            f'<rect x="{left}" y="{center_y - height / 2}" width="{stroke}" height="{height}" '
            f'rx="{min(stroke, height) / 2 if size >= 32 else 0.5}" fill="#FFFFFF"/>'
            for left, height in zip(lefts, heights))
        return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 {size} {size}">'
                f'<defs>{defs}</defs>'
                f'<rect x="{margin}" y="{margin}" width="{box}" height="{box}" rx="{radius}" fill="url(#bg)"/>'
                f'<rect x="{margin}" y="{margin}" width="{box}" height="{box}" rx="{radius}" fill="url(#shine)"/>'
                f'{bars}</svg>')

    return master_icon_svg()


def icon_defs() -> str:
    """Verlauf der Akzentfläche und weicher Glanz in der oberen Hälfte."""
    return (gradient("bg", ACCENT_LIGHT, ACCENT_DEEP)
            + '<linearGradient id="shine" x1="0" y1="0" x2="0" y2="1">'
              '<stop offset="0" stop-color="#FFFFFF" stop-opacity="0.22"/>'
              '<stop offset="0.55" stop-color="#FFFFFF" stop-opacity="0"/></linearGradient>')


def master_icon_svg() -> str:
    margin = 8
    box = 256 - 2 * margin
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="256" height="256" viewBox="0 0 256 256">'
            f'<defs>{icon_defs()}</defs>'
            f'<rect x="{margin}" y="{margin}" width="{box}" height="{box}" rx="54" fill="url(#bg)"/>'
            f'<rect x="{margin}" y="{margin}" width="{box}" height="{box}" rx="54" fill="url(#shine)"/>'
            f'{mark_strokes(margin, margin, box, "#FFFFFF", stroke_scale=1.15)}</svg>')


# Zeichen auf dem Projektdatei-Icon in kleinen Größen (Kantenlänge: Eckenradius, Strichbreite, linke Kanten, Höhen).
PIXEL_BADGES = {
    10: (2.0, 1, (2, 4, 6, 8), (4, 8, 4, 2)),
    12: (2.5, 1, (3, 5, 7, 9), (6, 10, 6, 2)),
    14: (3.0, 2, (2, 5, 8, 11), (6, 10, 6, 2)),
}


def document_svg(size: int) -> str:
    """Icon der Projektdatei: Blatt mit Eselsohr, darauf das Zeichen."""
    unit = size / 256.0
    border = max(1.0, round(4 * unit))
    half = border / 2
    if size <= 24:
        # Pixelgenau: Blatt links oben, Zeichen rechts unten über der Ecke.
        badge = {16: 10, 20: 12, 24: 14}[size]
        left, right, top, bottom = 1.5, size - 4.5, 0.5, size - 0.5
        fold = round(size * 0.25)
        badge_left = badge_top = size - badge
        radius, stroke, lefts, heights = PIXEL_BADGES[badge]
        mark = "".join(
            f'<rect x="{badge_left + bar_left}" y="{badge_top + badge / 2 - height / 2}" width="{stroke}" '
            f'height="{height}" fill="#FFFFFF"/>' for bar_left, height in zip(lefts, heights))
    else:
        left, right, top, bottom = 40 * unit + half, 216 * unit - half, 10 * unit + half, 246 * unit - half
        fold = 54 * unit
        badge = 132 * unit
        badge_left = (left + right) / 2 - badge / 2
        badge_top = bottom - badge - 24 * unit
        radius = badge * 0.22
        mark = mark_strokes(badge_left, badge_top, badge, "#FFFFFF", stroke_scale=1.3 if size <= 32 else 1.15)
    page = f'M{left},{top} L{right - fold},{top} L{right},{top + fold} L{right},{bottom} L{left},{bottom} Z'
    corner = f'M{right - fold},{top} L{right - fold},{top + fold} L{right},{top + fold}'
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{size}" height="{size}" viewBox="0 0 {size} {size}">'
            f'<defs>{gradient("bg", ACCENT_LIGHT, ACCENT_DEEP)}</defs>'
            f'<path d="{page}" fill="#FFFFFF" stroke="#B3BAC7" stroke-width="{border}" stroke-linejoin="round"/>'
            f'<path d="{corner}" fill="#E6EAF0" stroke="#B3BAC7" stroke-width="{border}" stroke-linejoin="round"/>'
            f'<rect x="{badge_left}" y="{badge_top}" width="{badge}" height="{badge}" rx="{radius:.2f}" fill="url(#bg)"/>'
            f'{mark}</svg>')


def wizard_large_svg(dark: bool) -> str:
    """Linkes Setup-Bild (Seitenverhältnis 164 : 314): Zeichen, Schriftzug, Pegelband."""
    width, height = 164, 314
    if dark:
        background = gradient("bg", PANEL_DARK, SURFACE_DARK, 0, 1)
        meter_color, meter_opacity = ACCENT, 0.35
        title_color, tagline_color = TEXT_ON_DARK, TEXT_SECONDARY_DARK
        mark = (f'<rect x="47" y="64" width="70" height="70" rx="16" fill="url(#accent)"/>'
                f'{mark_strokes(47, 64, 70, "#FFFFFF", stroke_scale=1.15)}')
    else:
        background = gradient("bg", ACCENT, ACCENT_DEEP, 0, 1)
        meter_color, meter_opacity = "#FFFFFF", 0.14
        title_color, tagline_color = "#FFFFFF", "#DCE6FF"
        mark = mark_strokes(37, 54, 90, "#FFFFFF", stroke_scale=1.1)

    # Pegelband am unteren Rand: schmale Striche wie ein Spektrum, nach rechts abfallend.
    meters = []
    for index in range(20):
        x = 6 + index * 7.9
        level = 0.55 + 0.45 * math.sin(index * 0.9) * math.cos(index * 0.31)
        bar_height = 18 + 52 * level * (1.0 - index / 34)
        meters.append(f'<rect x="{x:.2f}" y="{height - 14 - bar_height:.2f}" width="3.2" height="{bar_height:.2f}" '
                      f'rx="1.6" fill="{meter_color}" opacity="{meter_opacity}"/>')

    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" viewBox="0 0 {width} {height}" '
            f'preserveAspectRatio="xMidYMid slice">'
            f'<defs>{background}{gradient("accent", ACCENT_LIGHT, ACCENT_DEEP)}'
            f'<radialGradient id="glow" cx="0.2" cy="0.05" r="0.9">'
            f'<stop offset="0" stop-color="#FFFFFF" stop-opacity="{0.06 if dark else 0.18}"/>'
            f'<stop offset="1" stop-color="#FFFFFF" stop-opacity="0"/></radialGradient></defs>'
            f'<rect width="{width}" height="{height}" fill="url(#bg)"/>'
            f'<rect width="{width}" height="{height}" fill="url(#glow)"/>'
            f'{"".join(meters)}{mark}'
            f'<text x="82" y="172" text-anchor="middle" font-family="Inter" font-weight="700" font-size="21" '
            f'letter-spacing="0.6" fill="{title_color}">AF.MIXER</text>'
            f'<text x="82" y="190" text-anchor="middle" font-family="Inter" font-weight="500" font-size="9.5" '
            f'letter-spacing="0.3" fill="{tagline_color}">Open-Source DAW</text></svg>')


def logo_svg(dark_text: bool) -> str:
    """Zeichen mit Schriftzug, quer (README)."""
    text_color = TEXT_DARK if dark_text else TEXT_ON_DARK
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="440" height="112" viewBox="0 0 440 112">'
            f'<defs>{gradient("bg", ACCENT_LIGHT, ACCENT_DEEP)}</defs>'
            f'<rect x="8" y="8" width="96" height="96" rx="22" fill="url(#bg)"/>'
            f'{mark_strokes(8, 8, 96, "#FFFFFF", stroke_scale=1.15)}'
            f'<text x="126" y="74" font-family="Inter" font-weight="700" font-size="50" letter-spacing="1" '
            f'fill="{text_color}">AF.MIXER</text></svg>')


def write_ico(sources: list[pathlib.Path], target: pathlib.Path) -> None:
    run("convert", *map(str, sources), str(target))


def main() -> None:
    for tool in ("rsvg-convert", "convert"):
        if shutil.which(tool) is None:
            raise SystemExit(f"{tool} fehlt.")

    APP_ASSETS.mkdir(parents=True, exist_ok=True)
    INSTALLER_ASSETS.mkdir(parents=True, exist_ok=True)
    BRAND.mkdir(parents=True, exist_ok=True)

    with tempfile.TemporaryDirectory() as work_folder:
        work = pathlib.Path(work_folder)

        icon_sizes = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]
        icon_files = []
        for size in icon_sizes:
            path = work / f"icon-{size}.png"
            render(icon_svg(size), path, size)
            icon_files.append(path)
        write_ico(icon_files, APP_ASSETS / "AF.Mixer.ico")

        document_files = []
        for size in [16, 20, 24, 32, 40, 48, 64, 128, 256]:
            path = work / f"document-{size}.png"
            render(document_svg(size), path, size)
            document_files.append(path)
        write_ico(document_files, APP_ASSETS / "AF.Mixer.Project.ico")

        (BRAND / "af-mixer-mark.svg").write_text(master_icon_svg() + "\n", encoding="utf-8")
        shutil.copy(work / "icon-256.png", BRAND / "af-mixer-icon-256.png")

    # Setup-Bilder je DPI-Stufe (Größen laut Inno-Setup-Hilfe); Setup wählt die passende Datei.
    large_sizes = {100: (202, 386), 125: (269, 515), 150: (336, 643), 175: (403, 772), 200: (430, 824), 225: (498, 953), 250: (534, 1022)}
    small_sizes = {100: 58, 125: 71, 150: 85, 175: 103, 200: 112, 225: 129, 250: 147}
    for percent, (width, height) in large_sizes.items():
        render(wizard_large_svg(dark=False), INSTALLER_ASSETS / f"wizard-large-light-{percent}.png", width, height)
        render(wizard_large_svg(dark=True), INSTALLER_ASSETS / f"wizard-large-dark-{percent}.png", width, height)
    for percent, size in small_sizes.items():
        render(master_icon_svg(), INSTALLER_ASSETS / f"wizard-small-{percent}.png", size)

    render(logo_svg(dark_text=True), BRAND / "af-mixer-logo-light.png", 440, 112)
    render(logo_svg(dark_text=False), BRAND / "af-mixer-logo-dark.png", 440, 112)
    print("Assets erzeugt.")


if __name__ == "__main__":
    main()
