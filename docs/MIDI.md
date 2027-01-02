# MIDI 2.0 und System Exclusive

## Was nötig ist

| Windows | Weg | Ergebnis |
| --- | --- | --- |
| Windows 11 25H2 oder neuer | Windows MIDI Services (`Windows.Devices.Midi2`), sobald Windows sie mitbringt | MIDI 1.0 und 2.0, mehrere Programme teilen sich ein Gerät, angesteckte Geräte erscheinen von selbst |
| ältere Fassungen | Windows-Multimedia-Schnittstelle | MIDI 1.0 wie bisher, dazu System Exclusive |

AF.MIXER erkennt den Weg beim Start; installiert werden muss nichts. Einstellungen → MIDI zeigt, welcher Weg aktiv ist und welche Geräte MIDI 2.0 sprechen. Hat man Windows auf die alte MIDI-Schnittstelle umgestellt („Legacy API mode“), gilt der zweite Weg.

## Was ankommt und hinausgeht

- **Volle Auflösung:** Anschlag in 16 Bit, Regler, Tonhöhenrad und Druck in 32 Bit, vom Gerät bis ins Instrument und in den Clip.
- **Ausdruck einzelner Noten:** Tonhöhe, Druck, Klangfarbe, Lautstärke und Panorama je Taste. Das gilt auch für MPE-Geräte, die ihre Zone ansagen; am Klang muss dafür nichts eingeschaltet werden.
- **Instrumente:** FM Synth, AF Wave, AF Poly, Supersaw, AF Materia, AF Vector, AF Nebula, AF Prisma, AF Sampler und AF GMSynth spielen alles davon. AF Keys, AF Pads und die Drum Machine folgen Tonhöhe, Lautstärke und Panorama; AF Mono, AF Organ, AF.Rack und AF Schwarm der Tonhöhe.
- **Plugins:** CLAP bekommt den Ausdruck als Note Expression und Regler in 32 Bit, wenn das Plugin MIDI 2.0 anbietet. VST3 bekommt Note Expression, Druck je Taste und die Regler, die das Plugin nennt (IMidiMapping).
- **MIDI-Ausgang je Spur:** Inspektor → MIDI-Ausgang. Die Spur spielt das Gerät zusätzlich zu ihrem Instrument, nach MIDI-Effekten und Arpeggiator. Geräte mit MIDI 1.0 bekommen übersetzte Nachrichten.

## Virtueller Anschluss

Einstellungen → MIDI → „Virtueller MIDI-Anschluss“. Andere Programme sehen dann „AF.MIXER“ als MIDI-2.0-Gerät, ältere auch als MIDI-1.0-Anschluss. In AF.MIXER heißt er „AF.MIXER (virtual)“: Was andere Programme senden, kommt dort als Eingang an; eine Spur mit diesem MIDI-Ausgang spielt das andere Programm. Der Anschluss besteht, solange AF.MIXER läuft, und braucht die Windows MIDI Services.

## Aufnehmen und bearbeiten

Die Aufnahme speichert Ausdruck je Note, Reglerverläufe und – wenn die Spur einen MIDI-Ausgang hat – System Exclusive im Clip. In der Piano-Roll erscheint der Ausdruck als Linie in der Note. Rechtsklick auf den Clip → „Ausdruck und Reglerverläufe entfernen“ lässt nur die Noten übrig. Räder, Druck und Pedale kehren am Clip-Ende in die Ruhelage zurück. Das Haltepedal verlängert wie bisher die Noten. Die nachträgliche Aufnahme (Umschalt+R) übernimmt dasselbe, außer System Exclusive.

## Dateien

- **`.midi2`** (MIDI-Clip-Datei, SMF2): Import und Export mit voller Auflösung und Ausdruck. Im Dialog „MIDI exportieren“ als Dateityp wählen.
- **`.mid`**: Import und Export jetzt auch mit Tonhöhenrad, Modulation, Pedalen, Druck und System Exclusive. Ausdruck einzelner Noten kennt das Format nur als Druck.
- **`.syx`**: Dumps senden und sichern.

## Fenster „MIDI-Geräte und SysEx“

Einstellungen → MIDI → Öffnen, Menü Transport oder Befehlssuche.

- Empfangene und gesendete Nachrichten mit Hersteller und Inhalt, auch lange Dumps.
- Datei, eigene Nachricht oder Geräteabfrage senden.
- DX7-Klänge aus einem Dump direkt in den FM Synth laden.
- Nachricht an der Abspielposition in den Clip legen.
- MIDI-CI: Geräte suchen, Profile ein- und ausschalten, Eigenschaften ansehen. Kann ein Gerät über seinen Zustand berichten, holt „Reglerstand holen“ die aktuellen Stellungen.
- AF.MIXER antwortet seinerseits: Es bietet auf Kanal 1 das Profil MPE an (ein Gerät kann MPE damit selbst einschalten), nennt Name und Fassung und berichtet auf Anfrage, welche Regler und Noten es an diesem Anschluss zuletzt empfangen hat.

## Grenzen

- Den virtuellen Anschluss gibt es nur mit den Windows MIDI Services (Windows 11 25H2 oder neuer).
- MIDI-CI: Von den Standardprofilen bietet AF.MIXER nur MPE an. Der Bericht über den Zustand umfasst keine Systemnachrichten und keine RPN/NRPN.
- AF Organ kennt keine Lautstärke und kein Panorama je Note: Alle Tasten laufen über dieselben Sammelschienen.

## Für Entwickler

- `src/AF.Mixer.Midi`: Universal MIDI Packets, Übersetzung 1.0 ↔ 2.0, System Exclusive (7 Bit, 8 Bit, Mixed Data Set), MIDI-CI, Clip-Datei. Ohne Abhängigkeiten.
- `src/AF.Mixer.ViewModels/Midi`: Decoder für Eingänge, Encoder und Zeitgeber für Ausgänge, Fenstermodell.
- `src/AF.Mixer.Audio/Midi`: Windows MIDI Services ohne Vorschau-Paket, direkt über die festgeschriebene Schnittstelle. `tools/midi/pruefe-schnittstelle.ps1` vergleicht die Methodenplätze mit Microsofts Metadaten und läuft bei jedem Push auf `avalonia`.
