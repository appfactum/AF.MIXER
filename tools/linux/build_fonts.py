#!/usr/bin/env python3
"""Baut die Schriften der Linux-Fassung (src/AF.Mixer.App/Assets/Fonts) aus freien Quellen.

Windows bringt Segoe UI, Segoe Fluent Icons und Cascadia Mono mit; Linux nicht. Ersatz:
  AF Sans        (Selawik, Microsoft, OFL)  gleiche Breiten wie Segoe UI; Halbfett wird aus Normal und Fett berechnet
  AF Symbols     (Fluent UI System Icons, Microsoft, MIT)  nur die verwendeten Zeichen, auf den Nummern von Segoe Fluent Icons
  AF Mono        (Cascadia Mono, Microsoft, OFL)  feste Schnitte aus der variablen Schrift

Die Lizenz verlangt für geänderte Fassungen einen anderen Namen, daher „AF …“.

Aufruf: build_fonts.py <Ordner mit den Quellen> <Zielordner>
Quellen: FluentSystemIcons-{Regular,Filled}.{ttf,json}, DejaVuSans{,-Bold}.ttf, casc.ttf (CascadiaMono[wght].ttf), sel/ (github.com/microsoft/Selawik)
"""
import json
import pathlib
import sys

import ufo2ft
import ufoLib2
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.recordingPen import DecomposingRecordingPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

# Nummer in Segoe Fluent Icons → Name in Fluent UI System Icons („*“ = gefüllte Fassung)
SYMBOLS = {
    0xE706: "weather_sunny", 0xE708: "weather_moon", 0xE70D: "chevron_down", 0xE70E: "chevron_up", 0xE70F: "edit", 0xE710: "add",
    0xE711: "dismiss", 0xE713: "settings", 0xE716: "people", 0xE71A: "stop", 0xE720: "mic", 0xE72C: "arrow_clockwise", 0xE72E: "lock_closed",
    0xE734: "star", 0xE735: "star*", 0xE738: "subtract", 0xE73E: "checkmark", 0xE73F: "arrow_minimize", 0xE740: "arrow_maximize",
    0xE74A: "arrow_up", 0xE74D: "delete", 0xE74E: "save", 0xE74F: "speaker_mute", 0xE75C: "eraser", 0xE765: "keyboard", 0xE767: "speaker_2",
    0xE768: "play", 0xE76B: "chevron_left", 0xE76C: "chevron_right", 0xE774: "globe", 0xE776: "accessibility", 0xE77F: "clipboard_paste",
    0xE790: "color", 0xE7BA: "warning", 0xE7F4: "desktop", 0xE7F6: "headphones", 0xE80A: "grid", 0xE81E: "layer", 0xE896: "arrow_download",
    0xE897: "question", 0xE8A0: "panel_right", 0xE8A5: "document", 0xE8A7: "open", 0xE8AB: "arrow_swap", 0xE8B0: "cursor", 0xE8B3: "select_all_on",
    0xE8B7: "folder", 0xE8BB: "dismiss", 0xE8C6: "cut", 0xE8C8: "copy", 0xE8CB: "arrow_sort", 0xE8D6: "music_note_2", 0xE8EE: "arrow_repeat_all",
    0xE90F: "wrench", 0xE916: "timer", 0xE921: "subtract", 0xE922: "maximize", 0xE923: "square_multiple", 0xE945: "flash", 0xE946: "info",
    0xE950: "brain_circuit", 0xE9CE: "question_circle", 0xE9D2: "data_area", 0xE9E9: "options", 0xEA80: "lightbulb", 0xEA86: "puzzle_piece",
    0xEC4F: "music_note_1", 0xED63: "edit",
}
UNITS = 2048

# Diese Zeichen füllen in Segoe Fluent Icons das ganze Feld (Fensterknöpfe, Schließen-Kreuze), hier haben sie Rand.
ENLARGED = {0xE711: 1.4, 0xE8BB: 1.45, 0xE921: 1.3, 0xE922: 1.4, 0xE923: 1.25}

# Zeichen der Oberfläche, die Selawik nicht hat: aus DejaVu Sans, drei aus den Symbolen.
EXTRA_CHARACTERS = "′⅓⅔⅗←↑→↓↔↗↶↺↻−∞∧∿⋯⌨─┄■□▦▴▶▷▸▾◂◆○●★♪♭♯⚠✎✓✕✦❄⟳⠿"
EXTRA_SYMBOLS = {0x2315: "search", 0x23F8: "pause", 0x23FB: "power"}
EXTRA_SCALE = 0.84


def build_symbols(source: pathlib.Path, target: pathlib.Path) -> None:
    styles = {}
    for style in ("Regular", "Filled"):
        styles[style] = (TTFont(source / f"FluentSystemIcons-{style}.ttf"), json.loads((source / f"FluentSystemIcons-{style}.json").read_text()))
    glyphs = {".notdef": TTGlyphPen(None).glyph()}
    character_map = {}
    for code, name in SYMBOLS.items():
        style = "Filled" if name.endswith("*") else "Regular"
        font, codes = styles[style]
        source_name = font.getBestCmap()[codes[f"ic_fluent_{name.rstrip('*')}_20_{style.lower()}"]]
        glyph_set = font.getGlyphSet()
        recording = DecomposingRecordingPen(glyph_set)
        glyph_set[source_name].draw(recording)
        # Jedes Zeichen füllt dort sein Geviert (Breite = Vorschub); hier sitzt es auf der Grundlinie.
        scale = UNITS / glyph_set[source_name].width
        bottom = font["hhea"].descent * UNITS / font["head"].unitsPerEm
        pen = TTGlyphPen(None)
        enlarged = ENLARGED.get(code, 1.0)
        inset = UNITS * (1.0 - enlarged) / 2
        recording.replay(TransformPen(pen, (scale * enlarged, 0, 0, scale * enlarged, inset, inset - (bottom * enlarged))))
        glyph_name = f"uni{code:04X}"
        glyphs[glyph_name] = pen.glyph()
        character_map[code] = glyph_name
    builder = FontBuilder(UNITS, isTTF=True)
    builder.setupGlyphOrder(list(glyphs))
    builder.setupCharacterMap(character_map)
    builder.setupGlyf(glyphs)
    builder.setupHorizontalMetrics({name: (UNITS, 0) for name in glyphs})
    builder.setupHorizontalHeader(ascent=UNITS, descent=0)
    builder.setupNameTable({"familyName": "AF Symbols", "styleName": "Regular", "copyright": "Fluent UI System Icons, Copyright (c) Microsoft Corporation, MIT License"})
    builder.setupOS2(sTypoAscender=UNITS, sTypoDescender=0, sTypoLineGap=0, usWinAscent=UNITS, usWinDescent=0)
    builder.setupPost()
    builder.save(target / "AF-Symbols.ttf")


def interpolate(regular: ufoLib2.Font, bold: ufoLib2.Font, share: float) -> ufoLib2.Font:
    """Halbfett: jeder Punkt auf dem Weg von Normal nach Fett; passt ein Zeichen nicht zusammen, bleibt das fette."""
    for glyph in regular:
        other = bold.get(glyph.name)
        if other is None:
            continue
        same = len(glyph.contours) == len(other.contours) and all(len(a.points) == len(b.points) for a, b in zip(glyph.contours, other.contours))
        if not same:
            glyph.clearContours()
            other.drawPoints(glyph.getPointPen())
            glyph.width = other.width
            continue
        for own_contour, other_contour in zip(glyph.contours, other.contours):
            for own_point, other_point in zip(own_contour.points, other_contour.points):
                own_point.x = round(own_point.x + ((other_point.x - own_point.x) * share))
                own_point.y = round(own_point.y + ((other_point.y - own_point.y) * share))
        glyph.width = round(glyph.width + ((other.width - glyph.width) * share))
    for pair, value in list(regular.kerning.items()):
        regular.kerning[pair] = round(value + ((bold.kerning.get(pair, value) - value) * share))
    return regular


def add_characters(path: pathlib.Path, source: pathlib.Path, is_bold: bool) -> None:
    font = TTFont(path)
    extra = TTFont(source / ("DejaVuSans-Bold.ttf" if is_bold else "DejaVuSans.ttf"))
    regular = TTFont(source / "DejaVuSans.ttf")
    icons = TTFont(source / "FluentSystemIcons-Regular.ttf")
    icon_codes = json.loads((source / "FluentSystemIcons-Regular.json").read_text())
    glyf, metrics = font["glyf"], font["hmtx"]

    def add(code: int, donor: TTFont, donor_name: str, scale: float, lift: float) -> None:
        glyph_set = donor.getGlyphSet()
        recording = DecomposingRecordingPen(glyph_set)
        glyph_set[donor_name].draw(recording)
        pen = TTGlyphPen(None)
        recording.replay(TransformPen(pen, (scale, 0, 0, scale, 0, lift)))
        name = f"uni{code:04X}"
        glyf[name] = pen.glyph()
        glyf[name].recalcBounds(glyf)
        metrics[name] = (round(glyph_set[donor_name].width * scale), getattr(glyf[name], "xMin", 0))
        for table in font["cmap"].tables:
            if table.isUnicode():
                table.cmap[code] = name

    plus_width = metrics[font.getBestCmap()[ord("+")]][0]
    for character in EXTRA_CHARACTERS:
        donor = extra if ord(character) in extra.getBestCmap() else regular
        donor_name = donor.getBestCmap()[ord(character)]
        scale = plus_width / donor["hmtx"][donor_name][0] if character == "−" else EXTRA_SCALE
        add(ord(character), donor, donor_name, scale, 0)
    for code, icon in EXTRA_SYMBOLS.items():
        size = 0.64 if icon == "search" else 0.84
        add(code, icons, icons.getBestCmap()[icon_codes[f"ic_fluent_{icon}_20_regular"]], UNITS * size / icons["head"].unitsPerEm, UNITS * (0.37 - (size / 2)))
    font.save(path)


def build_text(source: pathlib.Path, target: pathlib.Path) -> None:
    folder = source / "sel" / "Source files" / "UFO"
    load = lambda name: ufoLib2.Font.open(folder / f"Selawik-{name}.ufo")
    fonts = {("Regular", 400): load("Regular"), ("SemiBold", 600): interpolate(load("Regular"), load("Bold"), 0.62), ("Bold", 700): load("Bold")}
    for (style, weight), ufo in fonts.items():
        # Zeilenhöhe von Segoe UI, damit Text an denselben Stellen sitzt wie unter Windows.
        ufo.info.openTypeHheaAscender = ufo.info.openTypeOS2WinAscent = ufo.info.openTypeOS2TypoAscender = 2210
        ufo.info.openTypeHheaDescender = ufo.info.openTypeOS2TypoDescender = -514
        ufo.info.openTypeOS2WinDescent = 514
        ufo.info.openTypeHheaLineGap = ufo.info.openTypeOS2TypoLineGap = 0
        ufo.info.familyName = "AF Sans"
        ufo.info.styleName = style
        ufo.info.styleMapFamilyName = "AF Sans" if weight != 600 else "AF Sans SemiBold"
        ufo.info.styleMapStyleName = "bold" if weight == 700 else "regular"
        ufo.info.openTypeNamePreferredFamilyName = "AF Sans"
        ufo.info.openTypeNamePreferredSubfamilyName = style
        ufo.info.openTypeOS2WeightClass = weight
        ufo.info.postscriptFontName = f"AFSans-{style}"
        ufo2ft.compileTTF(ufo, removeOverlaps=False).save(target / f"AF-Sans-{style}.ttf")
        add_characters(target / f"AF-Sans-{style}.ttf", source, is_bold=weight > 400)


def build_mono(source: pathlib.Path, target: pathlib.Path) -> None:
    for style, weight in (("Regular", 400), ("SemiBold", 600)):
        font = instancer.instantiateVariableFont(TTFont(source / "casc.ttf"), {"wght": weight}, updateFontNames=False)
        font["OS/2"].usWeightClass = weight
        names = {1: "AF Mono" if weight == 400 else "AF Mono SemiBold", 2: "Regular", 3: f"AF Mono {style}", 4: f"AF Mono {style}", 6: f"AFMono-{style}", 16: "AF Mono", 17: style}
        for name_id, text in names.items():
            font["name"].setName(text, name_id, 3, 1, 0x409)
        font.save(target / f"AF-Mono-{style}.ttf")


if __name__ == "__main__":
    source_folder, target_folder = pathlib.Path(sys.argv[1]), pathlib.Path(sys.argv[2])
    build_symbols(source_folder, target_folder)
    build_text(source_folder, target_folder)
    build_mono(source_folder, target_folder)
