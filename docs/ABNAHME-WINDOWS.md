# Abnahme unter Windows

Diese Liste prüft die Teile von AF.MIXER, die sich unter Linux nicht testen lassen: Installer, Oberfläche (WPF), Audio- und MIDI-Geräte, Plugin-Fenster und VST3. Jeder Punkt nennt, was zu tun ist und was passieren soll. Abweichungen bitte mit Punktnummer, Windows-Version, Audio-Gerät und der Datei `%LOCALAPPDATA%\AF.MIXER\diagnose.txt` melden.

Testrechner möglichst ohne installiertes .NET 10 (prüft, dass die Pakete selbstständig laufen). Version: `____` · Windows: `____` · Audio-Gerät/Treiber: `____`

## 1. Installer und portable Version

- [ ] 1.1 `INNOSETUP_ISCC` auf `ISCC.exe` setzen, Visual Studio neu starten, Lösung in **Release** erstellen. *Erwartet:* Ausgabefenster meldet „AF.MIXER …: Setup …“; in `artifacts\installer` liegen `AF.MIXER-<Version>-setup-x64.exe` und `AF.MIXER-<Version>-win-x64-portable.zip`. Ein zweiter Release-Build ohne Änderungen erstellt sie nicht neu.
- [ ] 1.1a Ohne `INNOSETUP_ISCC` (oder mit falschem Pfad) in Release erstellen. *Erwartet:* Warnung AFMIXER001, Build erfolgreich, kein Setup. Debug-Build: keine Veröffentlichung, kein Setup.
- [ ] 1.2 Setup starten, einmal mit hellem und einmal mit dunklem Windows-Design. *Erwartet:* Setup-Datei zeigt das AF.MIXER-Icon; Sprache folgt Windows (Deutsch/Englisch); Abfrage „nur für mich / für alle Benutzer“; Lizenzseite mit GPLv3; keine Administrator-Abfrage bei „nur für mich“; Willkommensseite mit blauem (hell) bzw. dunklem Bild, oben rechts das Icon, alles scharf auch bei 150–200 % Skalierung.
- [ ] 1.3 Installieren mit „Desktop-Symbol“ und „.afmix-Projektdateien mit AF.MIXER öffnen“. *Erwartet:* Eintrag im Startmenü und Symbol auf dem Desktop mit dem AF.MIXER-Icon; `.afmix`-Dateien zeigen das Projektdatei-Icon (Blatt mit Zeichen); AF.MIXER startet am Ende auf Wunsch; Taskleiste und Alt+Tab zeigen das Icon, auch für Plugin-Fenster.
- [ ] 1.4 Eine gespeicherte `.afmix`-Datei im Explorer doppelklicken (AF.MIXER geschlossen). *Erwartet:* AF.MIXER startet mit genau diesem Projekt; Titel und Spuren stimmen.
- [ ] 1.5 Setup erneut ausführen, während AF.MIXER läuft. *Erwartet:* Setup bietet an, AF.MIXER zu schließen, und aktualisiert die Installation.
- [ ] 1.6 Deinstallieren über Windows-Einstellungen → Apps. *Erwartet:* Programmordner, Startmenü- und Desktop-Eintrag sind weg; `%APPDATA%\AF.MIXER\settings.json` und eigene Projekte bleiben; `.afmix` ist nicht mehr zugeordnet.
- [ ] 1.7 Portable ZIP an einen beliebigen Ort entpacken, `AF.Mixer.exe` starten. *Erwartet:* startet ohne .NET-Installation; Plugins lassen sich laden (der Plugin-Host liegt daneben).

## 2. Start und Ersteinrichtung

- [ ] 2.1 Erster Start nach der Installation. *Erwartet:* Ersteinrichtung mit Audio-Prüfung, Arbeitsordner, Zweck und Erfahrung; danach eine passende Vorlage mit AF-Keys-Spuren („Flügel“, „E-Piano“).
- [ ] 2.2 Zweiter Start. *Erwartet:* keine Ersteinrichtung; Farbschema, Akzent und Sprache wie zuletzt eingestellt.
- [ ] 2.3 Start mit Projektdatei vor der ersten Einrichtung (frisches Benutzerkonto, Doppelklick auf `.afmix`). *Erwartet:* das Projekt öffnet sich; die Ersteinrichtung erscheint beim nächsten Start ohne Datei.

## 3. Audio und MIDI

- [ ] 3.1 Optionen → Audio-Einstellungen, WASAPI: Puffergröße 128, 256, 512 und 1024 Samples wählen. *Erwartet:* Liste zeigt Samples und Millisekunden; unter etwa 10 ms erscheint der Hinweis auf die Untergrenze von Windows; Demo-Projekt spielt ohne Knacken; Einstellungen → Audio zeigt die tatsächliche Puffergröße.
- [ ] 3.2 Abtastrate „Automatisch“, 44,1, 48 und 96 kHz. *Erwartet:* „Automatisch“ nennt die Rate aus Windows; weicht die Wahl davon ab, erscheint der Hinweis auf die Umrechnung; Tonhöhe und Tempo bleiben gleich; Einstellungen → Audio zeigt die gewählte Rate.
- [ ] 3.2a „Exklusiver Modus“ einschalten. *Erwartet:* nur die Abtastraten des Geräts sind wählbar; andere Programme (Browser) sind stumm, solange AF.MIXER läuft; 128 Samples laufen ohne Knacken; nach dem Ausschalten wieder geteilt.
- [ ] 3.2b AF.MIXER schließen und neu starten. *Erwartet:* Treiber, Gerät, Abtastrate, Puffergröße und Modus sind wie zuletzt gewählt.
- [ ] 3.3 Kopfhörer bzw. USB-Interface während der Wiedergabe ab- und wieder anstecken. *Erwartet:* AF.MIXER wechselt auf das neue Standardgerät oder meldet den Ausfall, ohne abzustürzen.
- [ ] 3.4 ASIO-Treiber wählen (Interface-Treiber oder ASIO4ALL). *Erwartet:* Abtastraten und Puffergrößen kommen vom Treiber („Vorgabe des Treibers“ zuerst); Wiedergabe läuft mit der gewählten Größe; Treiber-Eingänge sind auf Audiospuren wählbar; Wechsel zurück zu WASAPI geht ohne Neustart.
- [ ] 3.4a „ASIO-Einstellungen öffnen“ und dort Puffer oder Abtastrate ändern. *Erwartet:* AF.MIXER startet die Ausgabe kurz neu und übernimmt die Werte (bei „Automatisch“ bzw. „Vorgabe des Treibers“).
- [ ] 3.5 Audiospur aufnehmen (WASAPI-Eingang und ASIO-Eingang), mit und ohne Mithören. *Erwartet:* Eingangspegel bewegt sich; die Aufnahme liegt zeitrichtig im Clip; je Schleifendurchgang ein Take.
- [ ] 3.6 „Latenz messen“ mit Kabel von Ausgang zu Eingang. *Erwartet:* plausibler Wert (Puffer × 2 plus Wandler, typisch 5–30 ms); danach liegen Aufnahmen auf dem Raster.
- [ ] 3.7 MIDI-Keyboard anschließen, Instrumentspur aufnahmebereit. *Erwartet:* Noten, Anschlag, Haltepedal, Pitch-Bend und Modulationsrad wirken; Gerät nach Ab- und Anstecken wieder nutzbar.
- [ ] 3.8 Kopfhörer-Mix auf Ausgang 3/4 (Interface mit mindestens vier Ausgängen). *Erwartet:* eigene Mischung je Spur; Klick wahlweise nur im Kopfhörer.

## 4. Plugins (VST3 und CLAP)

- [ ] 4.1 Einstellungen → Plugins: Standardordner prüfen. *Erwartet:* Zähler „… VST3 · … CLAP geprüft“; fehlerhafte Plugins stehen unter „Probleme“, AF.MIXER läuft weiter.
- [ ] 4.2 Instrument-Plugin (z. B. Surge XT, Vital) und Effekt-Plugin laden. *Erwartet:* klingt; Plugin-Karte zeigt Hersteller, Format, Last und Latenz.
- [ ] 4.3 „Editor öffnen“. *Erwartet:* Plugin-Fenster erscheint vorn, folgt der Skalierung des Monitors, schließt sauber.
- [ ] 4.4 Plugin-Parameter im Plugin-Fenster bewegen, Projekt speichern, neu öffnen. *Erwartet:* Klang und Parameter sind wiederhergestellt; zuletzt bewegte Parameter stehen auf der Karte.
- [ ] 4.5 Plugin mit Latenz (z. B. Linear-Phase-EQ) auf einer Spur. *Erwartet:* Spuren bleiben zueinander zeitgleich.
- [ ] 4.6 Plugin-Prozess im Task-Manager beenden (`AF.Mixer.PluginHost.exe`). *Erwartet:* nur diese Spur verstummt kurz, Smart Doctor meldet es, das Plugin startet mit seinem Zustand neu.
- [ ] 4.7 Export mit Plugins. *Erwartet:* Export klingt wie die Wiedergabe.

## 5. Oberfläche

- [ ] 5.1 Hell, Dunkel und Hochkontrast (Windows-Kontrastdesign ein/aus). *Erwartet:* alle Fenster lesbar, keine festen Farben, Bildlaufleisten im Farbschema.
- [ ] 5.2 Skalierung 90–200 % (Einstellungen) und Windows-Anzeigeskalierung 100/150/200 %; Fenster zwischen Monitoren mit unterschiedlicher Skalierung verschieben. *Erwartet:* scharf, nichts abgeschnitten.
- [ ] 5.3 Sprache im laufenden Betrieb umschalten. *Erwartet:* alle sichtbaren Texte wechseln sofort; deutsche Texte werden nicht abgeschnitten.
- [ ] 5.4 Tastenkürzel (F1 zeigt alle) auf deutscher und englischer Tastatur. *Erwartet:* jedes Kürzel wirkt wie in der Übersicht angegeben; Abweichungen je Tastatur notieren.
- [ ] 5.5 Instrument-Fenster von AF Keys, AF Organ, AF Mono und FM-Synth öffnen, alle Reiter. *Erwartet:* Standard-Anordnung verdeckt keine Reiter; Regler lassen sich ziehen, per Mausrad und Doppelklick bedienen.
- [ ] 5.6 Layout-Modus (Symbol in der Titelleiste): Kasten verschieben und in Breite und Höhe ändern, Fenster schließen und öffnen. *Erwartet:* Anordnung bleibt; „Standard wiederherstellen“ setzt zurück; bei AF Keys gilt die Seite „Piano“ für alle Klänge gleich.
- [ ] 5.7 Virtuelles Keyboard. *Erwartet:* Maus und Computer-Tastatur spielen; Höhe passt, nichts abgeschnitten.
- [ ] 5.8 Arrangement, Mixer, Piano-Roll, Drum-Editor, Clip-Launcher, Automation, Routing, Browser im Dock und im Vollbild. *Erwartet:* Größen ziehbar, Auswahl folgt, keine Ruckler beim Abspielen.
- [ ] 5.9 Super-Tipps beim Wechseln: im Instrument-Fenster (AF Mono, AF Organ) einen Tipp öffnen und zügig zum nächsten Regler fahren – nach rechts, nach unten über den offenen Tipp hinweg, vom Feld des Signalwegs auf einen seiner Regler und zurück; dasselbe im Mixer und in der Kopfzeile. *Erwartet:* der alte Tipp verschwindet sofort, sobald die Maus ein anderes Element mit eigenem Tipp erreicht oder ihr Element verlässt; der neue erscheint, sobald die Maus kurz ruht; innerhalb eines Elements (auch in Lücken) bleibt der Tipp stehen; gesperrte Regler zeigen ihren Tipp weiterhin.

## 6. Projekte, Sicherheit, Export

- [ ] 6.1 Neues Projekt über den Assistenten, speichern, schließen, öffnen. *Erwartet:* alles wie gespeichert, Projektdatei im Arbeitsverzeichnis.
- [ ] 6.2 Projekt einer älteren Version mit den früheren Instrumenten „Flügel“ und „E-Piano“ öffnen. *Erwartet:* Spuren spielen als AF Keys mit dem gleichnamigen Klang; Automation der Schnellregler wirkt weiter.
- [ ] 6.3 Gespeichertes Projekt ändern, das Intervall des automatischen Speicherns abwarten (Statuszeile meldet es), AF.MIXER im Task-Manager beenden, Projekt öffnen. *Erwartet:* Stand des automatischen Speicherns; im Ordner `<Projekt>.backups` liegen Sicherungskopien.
- [ ] 6.4 Projekt → Beispielprojekte: alle acht öffnen und abspielen. *Erwartet:* sauber, ohne Aussetzer.
- [ ] 6.5 Projekt → Audio exportieren …: WAV 16 Bit und 32 Bit Float. *Erwartet:* schneller als Echtzeit; Datei klingt wie die Wiedergabe; Beispielprojekte messen in einem externen Messgerät etwa −14 LUFS (Lo-Fi −16, Jazz −17, Ballade −15), Spitze ≤ −0,3 dBFS.

## 7. Leistung

- [ ] 7.1 Demo-Projekt bei 128 Samples Puffer. *Erwartet:* keine Aussetzer; CPU-Anzeige (Experte: je Kern) plausibel.
- [ ] 7.2 Großes Projekt (z. B. 40 Spuren aus Duplikaten) mit Vorausberechnung (Einstellungen → Erweitert). *Erwartet:* „Vorausberechnet: x von y Spuren“ in der Statusleiste; Last sinkt.
- [ ] 7.3 AF Keys mit Haltepedal und dichten Akkorden (Flügel „Konzertflügel“). *Erwartet:* keine Aussetzer bei 256 Samples.

## 8. Barrierefreiheit (Stand vor Etappe 18)

- [ ] 8.1 Windows-Sprachausgabe (Narrator) einschalten, Drehregler und Schalter mit Tab erreichen. *Erwartet:* Name, Wert und Zustand werden vorgelesen; Pfeiltasten ändern Werte.
- [ ] 8.2 Hauptfenster nur mit Tastatur bedienen (Menü, Transport, Spur wählen). *Erwartet:* Fokus sichtbar, alles erreichbar. Andere eigene Bedienelemente sind für Etappe 18 vorgesehen; Lücken bitte trotzdem notieren.

## 9. Tempo und Taktart (Etappe 11)

- [ ] 9.1 Rechtsklick ins Lineal → „Tempospur anzeigen“. *Erwartet:* unter dem Lineal erscheint die Tempospur mit dem Anfangstempo; erneut im Menü blendet sie aus.
- [ ] 9.2 Im Lineal-Menü „Tempowechsel bei Takt 9 einfügen“, dann den Punkt in der Tempospur nach oben und unten ziehen. *Erwartet:* Tempo ändert sich ab Takt 9 hörbar; die Anzeige oben zeigt an der Abspielposition das gültige Tempo; Strg+Z macht das Ziehen in einem Schritt rückgängig.
- [ ] 9.3 Rechtsklick auf den Tempopunkt: „Vom vorigen Tempo gleiten“, „Halbes Tempo“, „Doppeltes Tempo“, Wert im Feld „Tempo“ eintippen, „Tempowechsel löschen“. *Erwartet:* Rampe beschleunigt bzw. verlangsamt gleichmäßig; Werte stimmen; Löschen stellt das vorige Tempo wieder her.
- [ ] 9.4 Lineal-Menü „Taktart ab Takt 5“ → 3/4, später ab Takt 9 → 7/8. *Erwartet:* Taktnummern, Raster und Taktartmarken im Lineal folgen; das Metronom betont die richtigen Schläge; „Taktartwechsel entfernen“ nimmt ihn wieder heraus.
- [ ] 9.5 Audioclip mit „Tempo folgen“ über einen Tempowechsel bzw. eine Rampe legen und abspielen. *Erwartet:* das Audio bleibt im Takt, Tonhöhe unverändert.
- [ ] 9.6 Projekt speichern, schließen, öffnen. *Erwartet:* Tempo- und Taktartwechsel sind erhalten.

## 10. Export und Austausch (Etappe 12)

- [ ] 10.1 Projekt → Audio exportieren … (Strg+E). *Erwartet:* Exportfenster mit Format, Bereich (ganzer Song, Schleife, Abschnitt), Lautheit, Ordner und Dateiname; die zuletzt gewählten Werte sind vorbelegt.
- [ ] 10.2 Je einmal WAV (16/24/32 Float), AIFF und FLAC exportieren. *Erwartet:* Dateien lassen sich in Windows-Medienwiedergabe bzw. Audacity öffnen, klingen wie die Wiedergabe; FLAC ist deutlich kleiner als WAV.
- [ ] 10.3 MP3 (ohne ffmpeg). *Erwartet:* Hinweis „Wird mit … erstellt“ nennt den Windows-Encoder; Datei hat Titel und Interpret im Explorer (Eigenschaften → Details).
- [ ] 10.4 Ogg und Opus ohne ffmpeg. *Erwartet:* Hinweis „brauchen ffmpeg“, Export nicht möglich. Mit Pfad zu `ffmpeg.exe`: Export klappt, Opus immer mit 48 kHz.
- [ ] 10.5 Lautheit „Spotify“ (−14 LUFS, −1 dBTP), dann „Rundfunk“ (−23 LUFS). *Erwartet:* externes Messgerät zeigt den Zielwert ±0,5 LU, Spitze unter der Grenze.
- [ ] 10.6 „Jede Spur einzeln (Stems)“, einmal mit „Stems mit den Master-Effekten“. *Erwartet:* je Spur eine Datei mit Spurnamen; zusammen in einer DAW abgespielt klingen sie wie der Mix.
- [ ] 10.7 Export abbrechen. *Erwartet:* bricht sofort ab, keine halbe Datei bleibt liegen.
- [ ] 10.8 Projekt → MIDI-Datei importieren … (Strg+Umschalt+I) mit einer Datei aus einer anderen DAW; außerdem eine `.mid` aus dem Explorer ins Arrangement ziehen. *Erwartet:* je MIDI-Spur eine Spur mit passendem Instrument (Schlagzeug auf Kanal 10 als Drums); Tempo und Taktart werden übernommen.
- [ ] 10.9 „Als MIDI-Datei exportieren …“ (Projekt) und Rechtsklick auf einen Clip → „Als MIDI-Datei exportieren“; die Datei in einer anderen DAW öffnen. *Erwartet:* Noten, Tempo, Taktart und Spurnamen stimmen.

## 11. Aufnahme und Audio-Clips (Etappe 13)

- [ ] 11.1 Rechtsklick auf die Aufnahmetaste: Vorzähler 1 Takt, Vorlauf 2 Takte; Aufnahme starten. *Erwartet:* Metronom zählt einen Takt (auch bei ausgeschaltetem Metronom), die Wiedergabe beginnt 2 Takte vor der Position, aufgenommen wird erst ab der Position.
- [ ] 11.2 Punch: Taste „P“ (Alt+P), Bereich per Rechtsklick ins Lineal („Punch-In hier“, „Punch-Out hier“). Audio und MIDI aufnehmen. *Erwartet:* rotes Band im Lineal; nur im Bereich wird aufgenommen; gehaltene MIDI-Noten enden am Punch-Out; mit Schleife je Durchgang ein Take.
- [ ] 11.3 Ohne Aufnahme auf dem Keyboard etwas spielen, dann „Gerade Gespieltes übernehmen“ (Umschalt+R). *Erwartet:* die letzte Phrase erscheint als Clip auf der gewählten Spur – bei laufendem Song an der gespielten Stelle.
- [ ] 11.4 Schleifen-Aufnahme mit drei Takes; im Inspektor „An Abspielposition teilen“ und je Bereich einen anderen Take wählen. *Erwartet:* der Clip spielt die gewählten Stellen ohne Knacken an den Übergängen; „Comp aufheben (ein Take)“ stellt einen Take wieder her; Strg+Z wirkt.
- [ ] 11.5 Zwei Audio-Clips auf derselben Spur überlappen lassen; im Inspektor „Weiche Blenden“, Ein- und Ausblenden. *Erwartet:* automatische Überblendung ohne Lautstärkeloch.
- [ ] 11.6 „Rückwärts abspielen“, „Normalisieren (−1 dBFS)“. *Erwartet:* Clip läuft rückwärts; die Clip-Lautstärke wird so gesetzt, dass die Spitze bei −1 dBFS liegt.
- [ ] 11.7 Warp-Marker: Abspielposition auf einen Trommelschlag im Clip setzen, „Warp-Marker an Abspielposition“. *Erwartet:* die Stelle rastet auf die nächste Sechzehntel; „Alle entfernen“ macht es rückgängig.

## 12. Mixer und Effekte (Etappe 14)

- [ ] 12.1 Neue Effekte über „+“ in der Geräte-Kette: Gate, De-Esser, Multiband-Kompressor, Phaser, Faltungshall, Stimmgerät, Build-up. *Erwartet:* jeder Effekt klingt, Presets lassen sich wählen; Gate, De-Esser und Multiband zeigen die Pegelreduktion an.
- [ ] 12.2 Gate auf einer Spur mit Brummen oder Atmern („Atmer im Gesang“). *Erwartet:* Pausen werden leise, Töne bleiben vollständig, kein Flattern am Ende von Tönen.
- [ ] 12.3 De-Esser auf Gesang, „Abhören“ einschalten. *Erwartet:* nur das Zischband ist zu hören; ausgeschaltet werden S-Laute leiser, der Rest der Stimme bleibt gleich.
- [ ] 12.4 Faltungshall: Raum, Nachhallzeit und Dämpfung während der Wiedergabe ändern. *Erwartet:* der Hall wechselt nach kurzer Rechenzeit ohne Knacken; CPU-Last bei 6 s Nachhall bleibt im Rahmen (Notiz: Last mit/ohne).
- [ ] 12.5 Stimmgerät auf einer Audiospur mit Gitarre oder Gesang (Mithören an). *Erwartet:* Note, Frequenz und Cent werden angezeigt, grün bei ±5 Cent; „Stumm beim Stimmen“ schaltet die Spur leise.
- [ ] 12.6 VCA: Im Mischpult unter „Ausgang“ bei zwei Spuren „VCA ▾ → Neue VCA-Gruppe mit dieser Spur“ bzw. die Gruppe wählen; VCA-Fader bewegen, VCA-Stumm. *Erwartet:* beide Spuren werden gemeinsam leiser/lauter bzw. stumm, ihre eigenen Fader bewegen sich nicht; Strg+Z wirkt; Projekt speichern und öffnen erhält Gruppe und Zuordnung.
- [ ] 12.7 Build-up: Rechtsklick ins Lineal bei einem Abschnittsbeginn → „Build-up bis Takt N“ → „Über 8 Takte“ und abspielen. *Erwartet:* Master bekommt den Effekt „Build-up“ (vor dem Limiter); Hochpass, Rauschen und Echo steigen bis zum Drop, am Drop ist alles schlagartig wieder voll; Automation „Menge“ in der Automation-Ansicht sichtbar; ein Strg+Z entfernt alles.
- [ ] 12.8 MIDI-Effekte: In der Geräte-Kette einer Instrumentspur Akkord „Dreiklang der Tonart“, „Auf Tonart einrasten“, Transponieren +12. Auf dem Keyboard spielen und einen Clip abspielen. *Erwartet:* jede Taste spielt einen passenden Akkord eine Oktave höher, keine hängenden Töne beim Umstellen während gehaltener Tasten; Tonart in den Projekteinstellungen ändern → Akkorde folgen.

## 13. Steuerung (Etappe 15)

- [ ] 13.1 MIDI-Learn: Taste „MIDI“ in der Transportleiste (Strg+Umschalt+M), Fader einer Spur in AF.MIXER bewegen, dann einen Drehregler am Controller. *Erwartet:* Statuszeile meldet „Zugewiesen: CC … → Spur: Lautstärke“; nach dem Ausschalten von MIDI-Learn steuert der Regler den Fader.
- [ ] 13.2 Ebenso einen Effektparameter, Panorama, einen Send und Stumm/Solo (Taste am Controller). *Erwartet:* alle reagieren; die Taste schaltet bei jedem Druck um; zugewiesene Tasten spielen keine Noten.
- [ ] 13.3 Rechtsklick auf „MIDI“ → „Befehl zuweisen“ → Transport → Start; Taste am Controller drücken. *Erwartet:* die Taste startet die Wiedergabe.
- [ ] 13.4 Rechtsklick auf „MIDI“ → Zuweisung → „Abholen“ bzw. „Relativ“ (Endlos-Drehregler). *Erwartet:* Abholen: kein Sprung, der Wert folgt erst, wenn der Regler ihn erreicht; Relativ: jede Raste verstellt ein Stück in die richtige Richtung.
- [ ] 13.5 Projekt speichern, schließen, öffnen. *Erwartet:* Zuweisungen sind noch da; „Alle Zuweisungen entfernen“ löscht sie.
- [ ] 13.6 Mackie Control (oder X-Touch/iCON im MC-Modus): Einstellungen → MIDI → Mackie Control: Eingang und Ausgang wählen. *Erwartet:* Display zeigt Spurnamen und Lautstärken, Motorfader fahren auf die Spurwerte; die Pult-Tasten spielen keine Noten.
- [ ] 13.7 Am Pult: Fader, V-Pot (Panorama, Druck = Mitte), Mute/Solo/Rec/Select, Bank/Channel, Master-Fader. *Erwartet:* AF.MIXER folgt sofort; Leuchten stimmen; nach Bank-Wechsel zeigen Fader und Display die nächsten Spuren; ein festgehaltener Fader wird nicht vom Motor verstellt.
- [ ] 13.8 Am Pult: Play, Stop, Record, Rewind/Forward, Cycle, Click, Jog-Rad, Pfeile hoch/runter, Undo, Save, Read/Write/Touch/Latch/Trim. *Erwartet:* Funktion wie beschrieben, Leuchten folgen; die Taktanzeige zeigt Takt, Schlag, Sechzehntel.
- [ ] 13.9 Mit bewegtem Song: Pegelanzeigen am Pult. *Erwartet:* bewegen sich mit; keine spürbare Verzögerung der Oberfläche.
- [ ] 13.10 Einstellungen → Tastenkürzel → Vorlage: „Ableton Live“, „Pro Tools“, „Logic Pro“, zurück zu „AF.MIXER (Standard)“. *Erwartet:* die Liste zeigt die neuen Kürzel (z. B. Ableton: F9 = Aufnahme, Strg+E = Teilen; Logic: C = Schleife, K = Metronom, X = Mixer); sie wirken sofort im Hauptfenster; kein Kürzel ist doppelt belegt.

## 14. Instrumente (Etappe 16)

### AF Wave

- [ ] 14.1 Neue Spur mit „AF Wave“, Klang „Wide Saw“, Instrument-Fenster öffnen (Strg+Umschalt+E). *Erwartet:* das Fenster öffnet ohne Fehlermeldung; Einsteiger: sechs große Regler, Wellenanzeige und Pad; Standard: Seiten Klang / Effekte / Klänge; Experte zusätzlich „Wellen“ (Wellen-Editor). Die Seite Klang prüft Abschnitt 17.
- [ ] 14.2 Seite Klang, Modul Osz. A: auf der Wellenanzeige im Detailfeld seitlich ziehen, Mausrad, Doppelklick (Experte). *Erwartet:* Position ändert sich hörbar, das Mausrad wählt die nächste Tabelle, der Doppelklick öffnet den Wellen-Editor für diesen Oszillator; Strg+Z macht jeden Schritt rückgängig.
- [ ] 14.3 Akkord halten auf „Drift Pad“ oder „Rolling Ball“. *Erwartet:* die hervorgehobene Welle im 3D-Stapel wandert mit der Modulation; die Oberfläche bleibt flüssig.
- [ ] 14.4 Modulationsleiste, Reiter LFO 1: den Ziehgriff „LFO 1“ auf den Positionsregler von Osz. B ziehen (Modul Osz. B wählen); Rechtsklick auf den Ring → „Umkehren“, „Entfernen“. *Erwartet:* Ring in Violett um den Regler, die Welle bewegt sich; solange der Reiter LFO 1 gewählt ist, sind seine Ziele hervorgehoben (dickerer Ring); Umkehren dreht den Ring, Entfernen nimmt ihn weg; jeder Schritt rückgängig.
- [ ] 14.5 Modulationsleiste (Experte): Reiter LFO 1 mit Form „Gezeichnet“, Punkte setzen/ziehen/entfernen, Mausrad auf einem Abschnitt, Vorlagen; Reiter Schritte Balken zeichnen; Reiter Matrix: in einer freien Zeile eine Quelle wählen, ▴ ▾ ×. *Erwartet:* Kurve folgt sofort, Klang ändert sich entsprechend; Matrix-Plätze lassen sich umsortieren und leeren.
- [ ] 14.6 Pad: Experte → „Physik“ einschalten, Pad anschnippen, „Anstoßen“, „Note stößt an“ und Noten spielen; Hügel/Mulde, Ränder „Durchlaufen“. *Erwartet:* die Kugel rollt mit Spur, Höhenlinien zeigen die Fläche, die Mulde zieht die Kugel zurück, jede Note stößt sie an; dasselbe in AF Mono, AF Organ und AF Keys.
- [ ] 14.7 Pad Morph: Reiter Pad-Ziele → Pad-Modus „Morph“, im Reiter Morph-Ecken vier Ecken mit „Aktuelle übernehmen“ belegen (dazwischen Klang ändern), Pad bewegen; Klang „Morph Keys“. *Erwartet:* weiche Überblendung zwischen den Ecken, Hinweis „Morph-Modus“ oben.
- [ ] 14.8 Effekte-Seite: Verzerrung, Chorus, Delay (Takt), Hall einzeln ein; Raum-Makro auf der Karte. *Erwartet:* jeder Effekt hörbar, Delay im Songtempo; der Raum-Makro fügt auch ohne eingeschalteten Hall Raum hinzu.
- [ ] 14.9 Wellen-Editor (Experte): Welle in der Leiste wählen, Obertöne zeichnen, „Zwischenwellen erzeugen“, „Welle verdoppeln/entfernen“, „Normalisieren“, „WAV-Wavetable laden …“ (eine Serum-/Vital-Tabelle), „Tabelle aus Audio …“ (eine Gesangsaufnahme), „Zurück zur Werkstabelle“. *Erwartet:* jede Aktion wirkt sofort und ist rückgängig zu machen; geladene Tabellen haben die richtige Wellenzahl; Projekt speichern, WAV-Datei verschieben, Projekt öffnen → klingt unverändert.
- [ ] 14.10 Klänge-Seite: eigenen Klang speichern. *Erwartet:* Datei in Dokumente\AF.MIXER\Presets\Wavetable, Klang erscheint im Klangmenü unter „Eigene“.
- [ ] 14.11 Durchhören: alle 64 Werksklänge (Pfeile ‹ › im Kopf). *Erwartet:* alle etwa gleich laut, nichts übersteuert, Pad-X/Y und Makros 1–4 tun bei jedem Klang etwas Sinnvolles.
- [ ] 14.12 Leistung: 8 Stimmen auf „Wave Strings“ oder ein eigener Klang mit 3 Oszillatoren und 2 Filtern, Akkord halten. *Erwartet:* CPU-Anzeige des Instruments unter 6 % eines Kerns (Notiz: gemessener Wert); mit Unison 7 auf zwei Oszillatoren unter 15 %.

### AF Poly

- [ ] 14.13 Neue Spur mit „AF Poly“, Klang „Synth-Brass“, Instrument-Fenster öffnen. *Erwartet:* Einsteiger: sechs große Regler (Helligkeit, Wärme, Bewegung, Breite, Länge, Raum), Stimmenanzeige und Pad; Standard: Seiten Klang / Effekte / Klänge, oben Modell, Ebene A/B und Stimmenanzeige (Aufbau der Seite Klang siehe Abschnitt 16).
- [ ] 14.14 Modelle P-5, JP-8, OB-X, JU-60 nacheinander anklicken, dabei einen Akkord halten. *Erwartet:* Filter, Oszillatoren und Hüllkurvenform wechseln hörbar (P-5 rund, JP-8 schlank, OB-X knackig, JU-60 mit einem DCO); Tooltip nennt das Vorbild; beim JU-60 sind Oszillator 2 und „Zwischen den Oszillatoren“ gesperrt (bleiben an ihrem Platz, außer Experte).
- [ ] 14.15 Stimmenanzeige: Akkord mit acht Tönen, dann Vintage auf 100 %. *Erwartet:* acht gefüllte Felder, Tooltip „8 von 16 Stimmen klingen“; mit Vintage sitzen die Felder versetzt und der Akkord schwebt; Vintage 0 klingt völlig stabil.
- [ ] 14.16 Mehr als 16 Töne (Haltepedal, Glissando). *Erwartet:* Stimmenklau ohne Knacken; mit „Stimmen 32“ (Klänge-Seite) klingen bis zu 32 Töne.
- [ ] 14.17 Zwischen den Oszillatoren (Experte): Sync an, Poly-Mod Hüllkurve auf Tonhöhe; Cross-Mod; Poly-Mod Osz. 2 aufs Filter; Klänge „Poly-Mod-Glocken“, „Cross-Mod-Glocke“, „Sync-Lead“. *Erwartet:* Sync-Sweep, Glocken und metallische Klänge wie beim Prophet bzw. Jupiter; alles rückgängig zu machen.
- [ ] 14.18 Stimmen: Unison 8 (mono), Verstimmung und Breite; Glide polyfon (Akkordwechsel); Binaural; Panorama-Streuung. *Erwartet:* fetter Unison-Stapel; beim Akkordwechsel gleitet jede Stimme von ihrem vorigen Ton; Binaural klingt breit und halbiert die Stimmenzahl; Panorama-Streuung verteilt einzelne Töne im Stereobild.
- [ ] 14.19 Ebenen: „Zweiten Klang dazunehmen“, Ebene B wählen, Modell JU-60, dann auf der Klänge-Seite Split mit Trennpunkt C3 und Balance. *Erwartet:* Regler bearbeiten nur Ebene B; Dual spielt beide, Split spielt B links und A rechts vom Trennpunkt; „Ebene B entfernen“ schaltet zurück; Klänge „Bass links, Fläche rechts“, „Brass über Streichern“.
- [ ] 14.20 Modulation: LFO 1 mit Verzögerung 800 ms und Einblenden 1 s auf Tonhöhe (Matrix), Mod-Rad für Vibrato, Matrix „Anschlag → Grenzfrequenz“, Makro 1–6, MPE mit einem MPE-Controller (falls vorhanden). *Erwartet:* Vibrato setzt nach jedem Anschlag verzögert ein; Mod-Rad bringt LFO-2-Vibrato; harter Anschlag klingt heller; MPE: jede Note eigenes Bending und Druck.
- [ ] 14.21 Effekte-Seite: Chorus I, II, I+II, Ensemble; Delay (Takt); Hall; Raum-Makro. *Erwartet:* Juno-Chorus breit und schwebend, I+II schnell, Ensemble für Flächen; in Mono abgehört bleibt der Klang ohne Löcher.
- [ ] 14.22 Pad: X/Y bewegen, Pad-Modus „Morph“ mit vier Ecken, Physik-Modus (Experte). *Erwartet:* jede Achse tut bei jedem Werksklang etwas; Morph überblendet die Ecken; die Kugel rollt wie bei AF Wave.
- [ ] 14.23 Klänge-Seite: eigenen Klang speichern; Durchhören aller 130 Werksklänge (‹ ›). *Erwartet:* Datei in Dokumente\AF.MIXER\Presets\Poly; alle Werksklänge etwa gleich laut, nichts übersteuert.
- [ ] 14.24 Leistung: 16-stimmiger Akkord auf „Synth-Brass“, dann „Wide Unison Pad“ und Unison 16 auf einer Taste; Export eines kurzen Songs mit AF Poly. *Erwartet:* CPU-Anzeige des Instruments unter 20 % eines Kerns (Notiz: gemessene Werte); der Export klingt wie die Wiedergabe (er rechnet mit vierfacher Überabtastung, minimal klarer in den Höhen).

### AF Pads

- [ ] 14.25 Neue Spur mit „AF Pads“, Kit „Boom Bap“ (Hip-Hop), Instrument-Fenster öffnen. *Erwartet:* Einsteiger: Seiten Pads und Kits, Bank A mit 16 Pads (unten links Kick), vier große Regler (Tonhöhe, Länge, Helligkeit, Pegel); Standard: dazu Zerlegen, Mischen, Klangkarte und rechts oben die Bänke A–D.
- [ ] 14.26 Pads anklicken – oben und unten im Pad. *Erwartet:* oben laut, unten leise (leise Snare dunkler); das Pad leuchtet beim Anschlag; Hi-Hat offen wird von geschlossener Hi-Hat abgewürgt (ohne Knacken); MIDI-Keyboard: C2 = Kick, D2 = Snare, F♯2 = Hi-Hat (Notennummern 36, 38, 42).
- [ ] 14.27 Ziehen und Ablegen: eine WAV aus dem Explorer auf ein leeres Pad, einen Ordner mit „Kick_v1/Kick_v2/Snare_rr1/Snare_rr2“ auf Bank B, eine SFZ-Datei; dann ein Pad auf ein anderes (mit und ohne Strg). *Erwartet:* Dateien landen auf ihren Pads (Anschlag-Ebenen, reihum); Pads tauschen bzw. kopieren; alles rückgängig zu machen.
- [ ] 14.28 Wellenform: Start und Ende ziehen; Rechtsklick auf ein Pad: Umbenennen, Choke-Gruppe, Bus, Stumm, Solo, Als WAV exportieren. *Erwartet:* Linien rasten im Nulldurchgang ein, kein Knacken am Anfang; die WAV liegt im Klang-Ordner des Projekts.
- [ ] 14.29 Zerlegen: Werks-Loop „Breakbeat 130“, Art Transienten, dann Raster 1/8, gleiche Teile 16, manuell (in die Wellenform klicken); Stücke vorhören; „Auf Pads legen“. *Erwartet:* Grenzen sitzen auf den Schlägen; die Stücke liegen ab dem ersten freien Pad, ein Muster-Clip spielt den Loop im Original nach; nach Umstellen der Noten im Drum-Editor klingt ein neuer Beat ohne Knacken.
- [ ] 14.30 „Auf Tonart stimmen“ bei einer 808 (Bank D eines Trap-Kits) in einem Projekt in a-Moll; „Pad ans Tempo anpassen“ bei einem Loop-Pad. *Erwartet:* die 808 klingt auf einem Ton der Tonart; der Loop passt ohne Tonhöhenänderung ins Projekttempo.
- [ ] 14.31 Aufnahme aufs Pad (Seite Pads, Standard): Quelle Eingang, Schwelle −40 dB, „Aufnehmen“ und einen Ton spielen; dann Quelle Summe, etwas abspielen und „Rückblick 10 s“; zuletzt „Resampling“ eines Pads mit Filter und Kompressor. *Erwartet:* die Aufnahme beginnt beim ersten lauten Ton (Anschlag vollständig) und endet nach zwei Sekunden Stille; Rückblick holt auch ohne laufende Aufnahme Gespieltes; jede Aufnahme liegt aufgeräumt (ohne Stille, −1 dBFS) aufs gewählte bzw. nächste freie Pad und als WAV im Klang-Ordner des Projekts; alles rückgängig zu machen.
- [ ] 14.32 Mischen: Snare mit Kompressor und Sättigung, Send auf Bus 2 (Hall); Bus 2 „Eigener Kanal im Mixer“. *Erwartet:* Hall- und Delay-Fahnen laufen beim Umschalten weiter; der Bus erscheint als eigene Spur direkt hinter der Pads-Spur, das Fenster bleibt auf der Seite Mischen; Ausschalten entfernt die Spur wieder.
- [ ] 14.33 Spielweisen: Snare-Pad Flam, Drag, Wirbel (Raster 1/32) bei 90 und 140 BPM; Parameter-Locks im Drum-Editor (Tonhöhe, Filter, Start, Länge je Note). *Erwartet:* Vorschläge leiser vor dem Schlag, Wirbel im Takt solange gehalten; Locks wirken nur auf ihre Note.
- [ ] 14.34 Klangkarte: alle Arten anzeigen, über Punkte streichen, einen Punkt auf ein Pad ziehen, „Ähnlicher Klang“; eigenen WAV-Ordner hinzufügen. *Erwartet:* ähnliche Klänge liegen beieinander (Kicks, Hi-Hats, Becken je in einer Gegend); Anspielen ohne Verzögerung; der eigene Ordner erscheint nach kurzer Rechenzeit.
- [ ] 14.35 Kits-Seite: alle 48 Kits der acht Kategorien durchhören (‹ ›), je Kit „Beispiel-Muster“ einfügen und abspielen. *Erwartet:* alle Kits etwa gleich laut, nichts übersteuert; jedes Muster passt zum Kit (Trap mit 808 auf Bank D, Akustik mit Raum); eigenes Kit speichern landet in Dokumente\AF.MIXER\Presets\Pads.
- [ ] 14.36 Leistung: ein Kit mit Hall- und Delay-Bussen, Beispiel-Muster bei 174 BPM, dazu wildes Trommeln auf allen Pads; Export eines kurzen Songs. *Erwartet:* CPU-Anzeige des Instruments unter 10 % eines Kerns (Notiz: gemessene Werte); keine Aussetzer; der Export klingt wie die Wiedergabe.

### Beispielprojekte der 80er

- [ ] 14.37 Projekt → Beispielprojekte → „Neonherz – Synthpop“ abspielen, Mixer öffnen. *Erwartet:* Snare und Clap mit kurzem, abrupt endendem Hall (Gated Reverb) auf dem Kanal „Drumcomputer – Bus 1“ direkt hinter dem Drumcomputer; Tom-Fahrten fallen in der Tonhöhe; die Brass-Stabs spielen Dreiklänge, obwohl im Clip nur Grundtöne stehen (MIDI-Effekt „Akkord“); der VCA-Fader „Synths“ bewegt Fläche, Arpeggio und Stabs gemeinsam.
- [ ] 14.38 „Kalte Fenster – New Wave“: Tempo- und Taktartspur ansehen, bis in den ersten Refrain hören. *Erwartet:* vor jedem Refrain ein 2/4-Takt mit Flams auf der Snare; Lineal und Raster zählen richtig weiter; der Melodiebass führt in den Strophen.
- [ ] 14.39 „Spiegelsaal – Synth-Ballade“ bis zum Schluss hören. *Erwartet:* der letzte Refrain steht einen Halbton höher (E-Dur), am Ende wird das Tempo hörbar langsamer (92 → 70 BPM); Hall aus dem Faltungshall; keine Aussetzer.

## 15. Assistenten (Etappe 17)

### Verlauf und Zeitreise

- [ ] 15.1 Bearbeiten → Verlauf (Strg+H) öffnen, dann ein paar Dinge tun: Spur umbenennen, Clip verschieben, Lautstärke eines Effekt-Busses, Spur hinzufügen, Gruppenbus anlegen. *Erwartet:* das Panel steht rechts an Stelle des Browsers; ganz oben „Projekt geöffnet“, darunter jeder Schritt mit Uhrzeit (Tooltip „vor 2 Min.“), Strukturänderungen mit ◆; die Linie „Jetzt“ steht unter dem letzten Schritt.
- [ ] 15.2 Auf „Projekt geöffnet“ klicken, dann auf den letzten (grauen) Schritt. *Erwartet:* ein Klick macht alles rückgängig, der zweite stellt alles wieder her – auch hinzugefügte Spuren und Busse; graue Schritte sind wiederholbar; der Hinweis „Eine neue Änderung verwirft die … grauen Schritte“ steht darunter.
- [ ] 15.3 Spur hinzufügen, dann Strg+Z, Strg+Y; Spur löschen, Strg+Z; Sidechain im Kompressor setzen, Strg+Z. *Erwartet:* jede Strukturänderung ist ein eigener Rückgängig-Schritt; Änderungen davor (Umbenennen, Farbe, Regler) bleiben dabei erhalten und lassen sich danach weiter einzeln zurücknehmen.
- [ ] 15.4 Ein Projekt im Arbeitsordner zweimal speichern (Strg+S) und das automatische Speichern abwarten (Standard jetzt alle 2 Minuten); im Verlauf auf „Gespeichert“ wechseln. *Erwartet:* Stände nach Tag („Heute“), je mit Uhrzeit und Art (Gespeichert, Automatisch gespeichert); im Ordner „Projekt.backups“ liegen die Dateien.
- [ ] 15.5 Einen älteren Stand wählen. *Erwartet:* Vorschau mit Mini-Übersicht der Spuren und Clips in Spurfarben, Kennzahlen (Spuren, Clips, BPM, Länge) und „Im Vergleich zu jetzt: …“ (z. B. 1 Spur weniger, 3 Clips anders).
- [ ] 15.6 „Wiederherstellen“ (Rückfrage bestätigen), dann Strg+Z; danach einen Stand „Als Kopie öffnen“ und speichern; „Markieren …“ mit Namen. *Erwartet:* das Projekt steht auf dem alten Stand, Strg+Z bringt den neuen zurück; vorher liegt ein Stand „Vor einer Zeitreise“ im Ordner; die Kopie heißt „Name (Stand …)“ und liegt neben dem Original im selben Ordner; markierte Stände tragen ★ und bleiben beim Ausdünnen erhalten (Experte: „Im Ordner zeigen“ markiert die Datei im Explorer).

### Master-Assistent

- [ ] 15.7 Ein Beispielprojekt öffnen, Projekt → Master-Assistent … (oder im Mixer „Mastern …“). *Erwartet:* Schritt 1 mit neun Ziel-Kacheln (Spotify … Club / CD, je LUFS und dBTP) und der Kachel „Referenztrack“; Schritt 2 mit vier Charakteren; „Weiter“ startet die Analyse mit Fortschritt (einige Sekunden), danach der Vorschlag.
- [ ] 15.8 Vorschlag lesen. *Erwartet:* EQ, Bus-Kompressor (bei starkem Bass Mehrband), bei „Warm“/„Druck“ Sättigung, Limiter – je mit einem Satz Begründung; Klangbalance mit drei Kurven (Mix, Ziel, mit Vorschlag); „−19,5 LUFS → −14,0 LUFS“ und „Ziel erreicht, Spitzen sicher“; Experte: Messwerte (LUFS, dBTP, PLR, Breite).
- [ ] 15.9 Abspielen (Leertaste im Fenster) und zwischen Original und Gemastert umschalten, „Gleich laut vergleichen“ an und aus; Stärke von 100 % auf 20 % ziehen. *Erwartet:* mit Ausgleich sind beide Varianten gleich laut (der Unterschied ist nur der Klang), ohne Ausgleich ist Gemastert lauter; geringere Stärke klingt näher am Original, die Lautheit bleibt am Ziel.
- [ ] 15.10 Ziel „Referenztrack“, einen MP3- oder FLAC-Song wählen, analysieren, Vergleich „Referenz“. *Erwartet:* Lautheit und Klangkurve kommen aus der Referenz; „Referenz“ spielt deren lauteste Stelle in Schleife und gleich laut wie der Mix; bei einer viel breiteren Referenz der Hinweis zur Mono-Verträglichkeit.
- [ ] 15.11 „Übernehmen“, Geräte-Kette der Summe öffnen, exportieren (ohne Normalisieren); danach Strg+Z; Assistent erneut öffnen und ohne „Bisherige Summen-Geräte umgehen“ übernehmen. *Erwartet:* die Geräte stehen vorne in der Summe und sind normal einstellbar, der bisherige Limiter ist umgangen; der Export misst etwa das Ziel (±0,5 LU) bei True Peak darunter; Strg+Z entfernt alles in einem Schritt; der zweite Durchlauf ersetzt die Geräte des ersten und lässt den bisherigen Limiter laufen; vor dem Übernehmen liegt ein Stand „Vor dem Master-Assistenten“ in der Zeitreise; „Abbrechen“ lässt die Summe unverändert.

### F1-Hilfe

- [ ] 15.12 Maus über den Wiedergabe-Knopf, einen Mixer-Fader, einen Regler in AF Wave und einen Eintrag im Browser halten und jeweils F1 drücken. *Erwartet:* das Hilfe-Center öffnet sich neben dem Arbeitsplatz (bzw. kommt nach vorn) mit dem Namen des Elements, seinem Kürzel, der ausführlichen Erklärung, „Mehr dazu: <Artikel>“ und verwandten Bedienelementen; F1 funktioniert auch im Instrument-Fenster und im Master-Assistenten.
- [ ] 15.13 Hilfe › Hilfe-Center (bzw. das ?-Symbol in der Titelzeile); alle Themen durchklicken, „Zeig es mir“ und „Lernpfad starten“ im Thema „Mixer und Lautheit“. *Erwartet:* 15 Themen von „Erste Schritte“ bis „Tastenkürzel“, Absätze und Aufzählungen gut lesbar; „Zeig es mir“ öffnet den Mixer, „Lernpfad starten“ den Coach mit dem Pfad „Mix“; „Zurück“ führt zur vorigen Seite.
- [ ] 15.14 Im Hilfe-Center „Lautheit“ bzw. „loudness“ suchen, dann „Verlauf“ und den Treffer „Befehl“ anklicken. *Erwartet:* Treffer aus Artikeln, Bedienelementen und Befehlen; der Befehl wird gleich ausgeführt (Verlauf öffnet sich); Strg+F springt in die Suche, Esc schließt das Fenster.
- [ ] 15.15 Umschalt+F1; Sprache umschalten, während das Hilfe-Center offen ist. *Erwartet:* Umschalt+F1 zeigt die Übersicht der Tastenkürzel (bisher F1); das Thema „Tastenkürzel“ zeigt dieselbe Liste; nach dem Sprachwechsel stehen Themen und Artikel sofort in der neuen Sprache.

### Spielplatz

- [ ] 15.16 Projekt → Spielplatz (in jeder Stufe, auch Einstieg). *Erwartet:* Leiste „Spielplatz – nichts muss gespeichert werden …“ über dem Arrangement, Clip-Launcher offen mit vier Szenen (Intro, Groove, Aufbau, Höhepunkt) und fünf Spuren (Drums, Bass, Akkorde, Arpeggio, Lead), 110 BPM, a-Moll; Szenen starten im Takt und klingen etwa gleich laut, der Höhepunkt am vollsten.
- [ ] 15.17 Computertastatur einschalten (Strg+Umschalt+K), die Lead-Spur wählen und frei spielen, auch „falsche“ Tasten; ein paar Dinge ändern; App schließen und wieder öffnen. *Erwartet:* jeder Ton landet in a-Moll (Skalen-Sperre); keine Nachfrage beim Schließen, kein automatisches Speichern, im Arbeitsordner entsteht nichts.
- [ ] 15.18 Spielplatz wieder öffnen, etwas ändern, „Zurücksetzen“; dann etwas spielen und „Als Projekt behalten …“ (oder Strg+S) mit dem Namen „Mein Jam“. *Erwartet:* Zurücksetzen stellt das Set mit einem Klick wieder her; danach liegt „Mein Jam“ als normales Projekt im Arbeitsordner (Ordner, Datei, Audio-Ordner), die Leiste verschwindet, automatisches Speichern und Zeitreise laufen ab jetzt.

### Startseite

- [ ] 15.19 AF.MIXER ohne Projektdatei starten (Ersteinrichtung schon erledigt). *Erwartet:* Die Startseite „Was möchtest du machen?“ erscheint mit sechs Kacheln (Beat bauen, Song schreiben, Elektronische Musik, Aufnehmen, Mischen und Mastern, Einfach spielen); jede Kachel nennt Inhalt, Lernpfad und Hilfe-Artikel. Esc oder „Schließen“ lässt das offene Projekt unverändert.
- [ ] 15.20 Auf „Beat bauen“ klicken. *Erwartet:* Im Arbeitsordner entsteht der Ordner „Neuer Beat“ mit Projektdatei und Audio-Ordner, das Arrangement zeigt AF Pads, Bass und E-Piano bei 90 BPM, der Pads-Editor öffnet sich. Ist „Mit Lernpfad starten“ an, zeigt der Coach „Erster Song“. Ein zweiter Klick legt „Neuer Beat 2“ an.
- [ ] 15.21 Strg+N, dann „Aufnehmen“. *Erwartet:* Gesang (Eingang 1, scharfgeschaltet und gewählt) und Gitarre (Eingang 2; bei nur einem Eingang ebenfalls Eingang 1), Metronom an, die Statuszeile nennt R zum Aufnehmen.
- [ ] 15.22 Strg+N, „Mischen und Mastern“, drei fertige WAV- oder MP3-Spuren wählen. *Erwartet:* Der Mixer öffnet sich mit einer Audiospur je Datei, alle ab Takt 1 in Originallänge (ohne Time-Stretch); Strg+Z entfernt alle drei in einem Schritt. Danach Projekt › Exportieren bzw. Master-Assistent wie in 15.7.
- [ ] 15.23 Strg+N, „Einfach spielen“. *Erwartet:* Der Spielplatz öffnet sich im Clip-Launcher (wie 15.16).
- [ ] 15.24 Ein Projekt speichern, ein anderes öffnen, dann Strg+N. *Erwartet:* Rechts stehen unter „Zuletzt geöffnet“ beide Projekte mit „Heute, hh:mm“ (neuestes oben), darunter die Beispiele. Eine Projektdatei im Explorer verschieben und Strg+N erneut: der Eintrag ist ausgegraut („Nicht gefunden“) und lässt sich mit × entfernen. Projekt › Zuletzt geöffnet zeigt dieselbe Liste.
- [ ] 15.25 Bedienstufe Einstieg: Strg+N. *Erwartet:* Nur die sechs großen Kacheln, darunter „Weiterarbeiten: <letztes Projekt>“ und „Mit Lernpfad starten“ (vorgewählt). Bedienstufe Experte: kompakte Liste der Ziele, Zuletzt und Beispiele, zusätzlich „Beim Start das letzte Projekt öffnen“ – eingeschaltet startet AF.MIXER direkt mit dem letzten vorhandenen Projekt.
- [ ] 15.26 „Eigenes Projekt …“ bzw. Strg+Umschalt+N. *Erwartet:* Der Projekt-Assistent öffnet sich (Name, Ordner, Tempo, Tonart, Vorlage) und bietet zusätzlich die Vorlagen „Aufnehmen“ und „Mischen und Mastern“. „Beim Start anzeigen“ aus (auch unter Einstellungen › Allgemein › Startseite): beim nächsten Start erscheint keine Startseite. F1 über der Startseite öffnet den Artikel „Projekte und Ordner“, der die Startseite beschreibt.

## 16. Kompakte Oberfläche AF Poly (Vorschlag B)

- [ ] 16.1 AF Poly öffnen, Stufe Standard, Seite Klang. *Erwartet:* oben die Signalweg-Leiste mit neun Feldern (Osz. 1, Osz. 2, Zwischen, Mixer, Filter, Filter-HK, Verstärker, Stimmen, Ausgang), je mit kleinem Bild und zwei Reglern; darunter das Detailfeld (Filter vorgewählt), rechts daneben das Pad, unten die Modulationsleiste mit sieben Reitern; das Fenster wächst beim ersten Öffnen so weit, dass alles ohne Scrollen passt (höchstens Bildschirmgröße), in schmaleren Fenstern scrollt die Seite waagerecht statt sich zusammenzuschieben.
- [ ] 16.2 Nacheinander jedes Feld anklicken, dabei Cutoff, Resonanz, Attack und Pegel ändern. *Erwartet:* das gewählte Feld hat einen Akzentrahmen; das Detailfeld zeigt Titel, einen Satz zur Wirkung, ein großes Bild (Wellenform, Frequenzgang mit Griff, Hüllkurve, Pegelbalken) und alle Regler des Moduls in zwei Reihen; Bild im Feld und im Detail folgen sofort dem Klang; die Höhe des Detailfelds bleibt bei jedem Modul gleich.
- [ ] 16.3 Modelle wechseln (P-5 → JU-60 → OB-X), Pulse auf 0, Unison 1, Glide aus, Delay aus, zwischen Standard und Experte wechseln. *Erwartet:* kein Regler verschwindet oder kommt dazu, solange die Stufe gleich bleibt; was gerade nicht wirkt, steht gedimmt an seinem Platz mit Wert „—“ (Osz. 2 und Zwischen beim JU-60 als gesperrtes Feld mit Schloss); die Anordnung im Layout-Modus bleibt beim Klangwechsel erhalten.
- [ ] 16.4 Maus über einen gesperrten Regler (z. B. Pulsbreite bei Pulse 0) halten, dann darauf klicken und „Puls auf 50 %“ wählen; danach Strg+Z. *Erwartet:* der Super-Tipp nennt in der Hinweiszeile den Grund („Gerade ohne Wirkung: …“); der Klick öffnet die Erklärung mit Grund und Lösung; die Lösung schaltet die Bedingung ein, der Regler wird sofort bedienbar; Strg+Z nimmt die Lösung zurück. Gesperrte Regler lassen sich mit Maus und Mausrad nicht ändern, und auch eine Tastatureingabe ändert den Klang nicht.
- [ ] 16.5 Ein gesperrtes Modul (Osz. 2 beim JU-60) wählen. *Erwartet:* im Detailfeld ein gelber Hinweis mit Grund und einer Schaltfläche für die Lösung; die Regler darunter sind gedimmt.
- [ ] 16.6 Reiter LFO 1: den Ziehgriff „LFO 1“ auf den Cutoff-Regler im Detailfeld ziehen, dann auf den Cutoff im Signalweg-Feld; Maus über den Regler halten. *Erwartet:* violetter Ring um den Regler, violetter Punkt am Filter-Feld; die Verbindung erscheint unter „Bewegt von“ im Detailfeld und unter „Ziele von LFO 1“ im Reiter; die Hinweiszeile im Super-Tipp nennt „Bewegt von: LFO 1 +50 %“; ein zweites Ablegen legt keine doppelte Verbindung an; der Reiter LFO 1 trägt einen violetten Punkt.
- [ ] 16.7 Im Detailfeld des Filters „+ Modulation“; im Reiter Matrix bei der hervorgehobenen Zeile die Quelle „Mod-Rad“ wählen, die Steuerung „Anschlag“ setzen, dann über × leeren. *Erwartet:* die Matrix zeigt alle 16 Plätze als feste Zeilen (leere gedimmt), die vorbereitete Zeile hat einen Akzentrahmen und Ziel Cutoff; das Steuerungszeichen × wird violett; Leeren entfernt die Verbindung auch unter „Bewegt von“; mit 16 belegten Plätzen meldet die Statuszeile, dass die Matrix voll ist.
- [ ] 16.8 Felder Filter-HK und Verstärker wählen; den Ziehgriff im Detailfeld der Filter-HK auf die Resonanz ziehen. *Erwartet:* Hüllkurven-Module werden selbst nicht bewegt (Hinweis „Eine Hüllkurve wird nicht selbst bewegt – sie bewegt andere …“), bieten aber ihren Ziehgriff; die Verbindung erscheint wie bei 16.6.
- [ ] 16.9 Reiter Makros, Spielhilfen, Pad, Morph-Ecken durchklicken; im Reiter Morph-Ecken „Pad auf Morph stellen“; Stufe Experte, Reiter Pad → Physik. *Erwartet:* Makros und Spielhilfen zeigen ihre Regler und ziehbare Quellen (6 bzw. 8; Rechtecke mit abgerundeten Ecken); Pad zeigt je Achse drei Ziele, Pad-Modus und Federn, im Experten-Modus die Physik; Morph-Ecken sind außerhalb des Morph-Modus gesperrt mit Lösung; die Höhe der Leiste bleibt bei jedem Reiter gleich.
- [ ] 16.10 Pad neben dem Detailfeld: X/Y bewegen, Halten, „Pad spielt“ auf Aus / Noten / Akkorde, Grundton, Skala und Oktave. *Erwartet:* Grundton, Skala und Oktave sind gedimmt, solange das Pad keine Noten spielt (Skala zusätzlich außerhalb Skala/Akkord), ohne dass sich das Feld verschiebt.
- [ ] 16.11 Ebene B: im Kopf „B +“ anklicken, dann zwischen A und B wechseln, auf der Seite Klänge „Ebene B entfernen“. *Erwartet:* „B +“ und „B“ sind gleich breit, der Kopf springt nicht; Signalweg, Detail und Leiste zeigen die gewählte Ebene; Ebenen-Regler (Modus, Trennpunkt, Balance) sind ohne Ebene B gesperrt mit Lösung „Ebene B anlegen“.
- [ ] 16.12 Layout-Modus auf der Seite Klang: die vier Kästen Signalweg, Detail, Pad, Modulationsleiste verschieben, Klang und Modell wechseln, Fenster schließen und öffnen; dasselbe in Hell und Dunkel, auf Deutsch und Englisch. *Erwartet:* genau vier Kästen, ihre Anordnung bleibt bei jedem Klang gleich und wird gespeichert; alle Texte übersetzt, Kontraste lesbar, Mindestschrift 10,5 px.
- [ ] 16.13 Reiter Matrix sofort nach dem Öffnen eines AF-Poly-Fensters wählen, dann das Fenster schmaler und breiter ziehen. *Erwartet:* die 16 Plätze stehen von Anfang an in drei Spalten (sechs Zeilen, senkrecht scrollbar) und bleiben es bei jeder Fenstergröße.
- [ ] 16.14 Neue AF-Poly-Spur anlegen und ihr Fenster zum ersten Mal öffnen; ein Projekt laden, dessen AF-Poly-Fenster noch die alte Standardgröße 1240 × 820 hatte. *Erwartet:* beide öffnen in 1280 × 860 (oder so groß, dass die Seite Klang ohne Scrollen passt); ein selbst verkleinertes Fenster behält seine Größe.
- [ ] 16.15 Auf einer AF-Poly-Spur eine Automation für „Helligkeit“ zeichnen und ein LFO-1-Ziel auf Cutoff legen, abspielen; dazu im Editor eine Note halten. *Erwartet:* der Schnellregler Helligkeit im Fenster und in der Gerätekarte zeigt einen wandernden Punkt in Akzentfarbe; Cutoff und alle Regler, die die Helligkeit verändert, zeigen ihn in Modulationsfarbe, ebenso Cutoff durch LFO 1, solange eine Stimme klingt; nach dem Stopp verschwinden die Punkte nach knapp einer Sekunde; beim Drehen eines Reglers erscheint kein falscher Punkt. Eine Automation der Pad-Achse X bewegt den Punkt im Pad.
- [ ] 16.16 Reiter Pad-Ziele: über jeder Achse ein blauer Chip „Pad X/Y/Z“; „Pad Z“ nacheinander auf vier Regler des Filters ziehen. *Erwartet:* die ersten drei erscheinen als Zeilen in der Spalte Z (kompakt: Ziel ▾, kleiner Regler, Wert; leere Zeilen gedimmt) und unter „Bewegt von“ blau umrandet; beim vierten meldet die Statuszeile, dass Pad Z schon drei Ziele hat; rechts neben den Achsen stehen die Pad-Einstellungen.

## 17. Kompakte Oberfläche AF Wave (Variante B)

- [ ] 17.1 AF Wave öffnen, Stufe Standard, Seite Klang. *Erwartet:* Seiten Klang, Effekte, Klänge (Experte dazu Wellen); oben die Signalweg-Leiste mit neun Feldern (Osz. A, Osz. B, Osz. C, Sub · Rausch., Filter 1, Filter 2, Verstärker, Stimmen, Ausgang), je mit kleinem Bild und zwei Reglern; darunter das Detailfeld (Osz. A vorgewählt), rechts das Pad, unten die Modulationsleiste; das Fenster öffnet in 1280 × 860 (oder so groß, dass alles passt) und scrollt in schmaleren Fenstern waagerecht.
- [ ] 17.2 Osz. A im Detailfeld: auf dem Wellenstapel ziehen, Mausrad, ◂ ▸ und das Tabellenmenü. *Erwartet:* der 3D-Stapel zeigt die gespielte Welle hervorgehoben, Ziehen ändert die Position, Mausrad und Pfeile wechseln die Tabelle; daneben in Standard genau sechs Regler (Position, Pegel, Warp 1, Stärke, Unison, Verstimmung) ohne Gruppen.
- [ ] 17.3 Stufe Experte, Osz. A. *Erwartet:* über den Reglern die vier Gruppen Welle · Warp · Unison · Tonhöhe · Phase; jede Gruppe zeigt höchstens zwei Reihen; eine Gruppe mit einer Modulation trägt einen Punkt in der Farbe der Quelle; im Kopf „Im Wellen-Editor öffnen“ öffnet die Seite Wellen mit diesem Oszillator (auch ein Doppelklick auf den Stapel).
- [ ] 17.4 Unison auf 1, Warp 2 auf „Kein“, Phase frei, dann auf die gesperrte Verstimmung, Modulator 2 und Startphase klicken. *Erwartet:* die Regler bleiben gedimmt an ihrem Platz (Wert „—“); der Klick zeigt Grund und Lösung („Unison auf 2“, „Warp 2: FM“, „Phase: fest“); die Lösung macht den Regler sofort bedienbar, Strg+Z nimmt sie zurück; im Verhältnis-Modus zeigt der Platz der Oktave das Verhältnis, Halbtöne sind gesperrt.
- [ ] 17.5 Osz. C ausschalten (Kopf „An“), Filter 2 ausschalten, Filter 2 wählen. *Erwartet:* beide Felder tragen ein Schloss; im Detail von Filter 2 ein gelber Hinweis „Filter 2 ist aus …“ mit „Filter 2 einschalten“; alle neun Regler, der Filtertyp und die Verschaltung bleiben gedimmt stehen, nur „An“ ist bedienbar; Verschaltung steht in beiden Filtern und ist gesperrt, solange eines aus ist; „Übergang“ ist bei Ladder gesperrt mit „Typ: Multimode“.
- [ ] 17.6 Reiter der Leiste in Standard und Experte durchklicken. *Erwartet:* Standard: Hüllkurven, LFO 1, LFO 2, Schritte, Makros, Spielhilfen, Pad-Ziele, Morph-Ecken; Experte zusätzlich LFO 3, LFO 4 und Matrix; ein genutzter Reiter trägt einen Punkt in der Farbe seiner Gruppe (Hüllkurven bernstein, LFOs violett, Schritte petrol, Makros grün, Spielhilfen orange, Pad blau); beim Wechsel auf Standard springt ein gezeigter Experten-Reiter auf den ersten Reiter; die Höhe der Leiste bleibt gleich.
- [ ] 17.7 Reiter LFO 1: Form „Gezeichnet“, Punkte setzen und ziehen, Vorlagen; Ziehgriff „LFO 1“ auf Warp 1 · Stärke im Detail ziehen; mit Sync zeigt der Platz der Rate die Teilung. *Erwartet:* violetter Ring am Regler, violetter Punkt am Feld Osz. A und an der Gruppe Warp; die Verbindung unter „Bewegt von“ und „Ziele von LFO 1“; kein doppeltes Ablegen.
- [ ] 17.8 Reiter Hüllkurven (Experte: Umschalter 2 · 3 · 4), Schritte (Balken zeichnen), Makros (acht Regler der Gerätekarte, automatisierbar, darunter acht grüne Quellen), Spielhilfen (MPE und acht orange Quellen). *Erwartet:* jede Quelle lässt sich auf einen Regler ziehen; der Ring hat die Farbe ihrer Gruppe.
- [ ] 17.9 Standard: Detail eines Filters. *Erwartet:* kein „+ Modulation“, stattdessen der Hinweis, eine Quelle aus der Leiste auf einen Regler zu ziehen. Experte: „+ Modulation“ öffnet die Matrix mit einer vorbereiteten, hervorgehobenen Zeile.
- [ ] 17.10 Reiter Matrix (Experte): alle 32 Plätze in zwei Spalten, eine Zeile anschalten, Quelle, Steuerung (×), Ziel, Stärke, Kurve wählen, nach oben/unten schieben, leeren. *Erwartet:* leere Zeilen gedimmt, der Farbstreifen links zeigt die Quellengruppe, Pad-Quellen blau umrandet; Leeren entfernt die Verbindung auch unter „Bewegt von“; voll meldet die Statuszeile, dass die Matrix voll ist.
- [ ] 17.11 Seite Effekte: Effekte aus- und einschalten, Delay mit Sync, eine Quelle aus der Zeile „Quellen“ auf einen Mix-Regler ziehen. *Erwartet:* ausgeschaltete Effekte lassen ihre Regler gesperrt stehen und bieten „… einschalten“; Zeit und Takt teilen sich einen Platz; der Mix zeigt den Ring in der Farbe der Quelle. Die Zeile „Quellen“ gibt es nur auf dieser Seite.
- [ ] 17.12 Layout-Modus auf der Seite Klang: die vier Kästen Signalweg, Detail, Pad, Modulationsleiste verschieben, Klang wechseln, Fenster schließen und öffnen; dasselbe in Hell und Dunkel, auf Deutsch und Englisch. *Erwartet:* genau vier Kästen, die Anordnung bleibt erhalten; alle Texte übersetzt, Kontraste lesbar, Mindestschrift 10,5 px.
- [ ] 17.13 Auf einer AF-Wave-Spur eine Automation für „Helligkeit“ zeichnen, Hüllkurve 2 auf die Position von Osz. A und LFO 1 auf Cutoff 1 legen, den Schritt-Modulator auf Pegel A; abspielen und im Editor eine Note halten. *Erwartet:* Cutoff, Position und Pegel zeigen einen wandernden Punkt auf ihrem Ring in der Farbe der Quelle (bernstein, violett, petrol); im Wellenstapel zeigt ein Band links den Weg der Position bis zum Ende der Modulation, ein Punkt darauf die gespielte Lage; im Reiter Schritte ist der laufende Schritt hervorgehoben und hat eine Marke; die Regler, die die Helligkeit verändert, zeigen ihre Bewegung; nach dem Stopp verschwinden die Punkte nach knapp einer Sekunde; beim Drehen eines Reglers erscheint kein falscher Punkt.
- [ ] 17.14 Reiter Pad-Ziele: „Pad X“ aus der Spalte X auf Regler von Filter 1 ziehen. *Erwartet:* je Regler eine neue Zeile in der Spalte X mit +50 % (ein Matrix-Platz mit Pad X), blauer Ring am Regler; höchstens drei je Achse (sonst Hinweis in der Statuszeile); leere Zeilen gedimmt.

## 18. Kompakte Oberfläche AF Mono (Variante B)

- [ ] 18.1 AF Mono öffnen, Stufe Standard. *Erwartet:* Seiten Klang und Klänge (die Seiten Synth und Modulation gibt es nicht mehr); oben die Signalweg-Leiste mit neun Feldern nach dem Model D (Osz 1, Osz 2, Osz 3, Mixer, Filter, Filter-HK, Verstärker, Spielweise, Ausgang), je mit kleinem Bild und zwei Reglern; darunter das Detailfeld (Osz 1 vorgewählt), rechts das Pad, unten die Modulationsleiste; das Fenster öffnet in 1320 × 860 (oder so groß, dass alles passt) und scrollt in schmaleren Fenstern waagerecht. Einsteiger sehen weiter die sechs großen Regler und das Pad.
- [ ] 18.2 Form von Osz 1 von Dreieck bis Puls drehen, Oktave ändern. *Erwartet:* das Bild im Feld und im Detail folgt der Form (Dreieck → Säge → Rechteck → schmaler Puls), die Beschreibung zeigt Form und Fußlage („Säge · 8′“); Pulsbreite ist bei Dreieck und Säge gesperrt mit „Form: Rechteck“.
- [ ] 18.3 Im Mixer den Pegel von Osz 3 auf 0 % ziehen. *Erwartet:* das Feld Osz 3 zeigt oben links „stumm“ und wird leicht gedimmt, trägt aber kein Schloss; seine Regler bleiben bedienbar; im Detail von Osz 3 steht „stumm“ neben dem Titel, der Super-Tooltip erklärt, dass Osz 3 weiter moduliert; mit Pegel über 0 % verschwindet der Hinweis.
- [ ] 18.4 Mixer und Filter in Standard und Experte. *Erwartet:* Standard: Mixer mit zehn Reglern, Filter mit acht Reglern, ohne Gruppen; Experte: Mixer mit den Gruppen Quellen · Färbung, Filter mit Tiefpass · Charakter; je Gruppe höchstens zwei Reihen; Charakter und Steilheit stehen im Kopf des Filters.
- [ ] 18.5 Sub und Rauschen auf 0 %, Filtercharakter Curtis, dann auf Sub-Art, Rauschfarbe, Steilheit, Dual, Hochpass, Übergang und Abstand klicken. *Erwartet:* alles bleibt gedimmt an seinem Platz; der Klick nennt Grund und Lösung („Sub auf 50 %“, „Rauschen auf 30 %“, „Charakter: Ladder“, „Charakter: MS“, „Charakter: Multimode“, „Dual: parallel stereo“); die Lösung macht das Bedienelement sofort bedienbar, Strg+Z nimmt sie zurück.
- [ ] 18.6 Spielweise: Glide aus, dann Glide-Zeit 0. *Erwartet:* Glide-Zeit gesperrt mit „Glide: immer“; Glide-Kurve und „gleitet“ der Oszillatoren (Experte) gesperrt mit „Glide: immer, 80 ms“; das Bild der Spielweise zeigt die Glide-Kurve.
- [ ] 18.7 Reiter der Leiste in Standard und Experte durchklicken. *Erwartet:* sieben Reiter: LFO 1, LFO 2, Mod-Mix · Rad, Spielhilfen, Busse (Experte: Matrix), Pad-Ziele, Morph-Ecken; ein genutzter Reiter trägt einen Punkt in der Farbe seiner Gruppe (LFOs violett, Mod-Mix petrol, Spielhilfen orange, Pad blau); die Höhe der Leiste bleibt gleich.
- [ ] 18.8 Reiter LFO 1: Ziehgriff „LFO 1“ auf Cutoff ziehen; Sync einschalten. *Erwartet:* violetter Ring am Cutoff, violetter Punkt am Feld Filter; die Verbindung unter „Bewegt von“ und „Ziele von LFO 1“; mit Sync zeigt der Platz der Rate die Teilung; zweimal dieselbe Quelle ablegen legt keine zweite Verbindung an.
- [ ] 18.9 Reiter Mod-Mix · Rad: Mod-Mix, Osz 3 und Rauschen einzeln auf Regler ziehen; Mix, Rad → Tonhöhe und Rad → Filter einstellen. *Erwartet:* drei petrolfarbene Quellen; das Bild mischt die Form von Osz 3 mit Rauschen; das Mod-Rad wirkt wie beim Model D auf Tonhöhe und Filter.
- [ ] 18.10 Standard: „+ Modulation“ im Detail des Filters dreimal. *Erwartet:* der Reiter Busse öffnet sich mit dem hervorgehobenen Bus 1, dann Bus 2; beim dritten Mal meldet die Statuszeile, dass beide Busse belegt sind. Experte: „+ Modulation“ belegt die weiteren Plätze; der Reiter heißt Matrix und zeigt alle zehn Plätze in zwei Spalten (Bus 1, Bus 2, Platz 1–8), leere Zeilen gedimmt, der Farbstreifen zeigt die Quellengruppe, × leert eine Zeile.
- [ ] 18.11 Reiter Pad-Ziele: ein Ziel der Y-Achse auf Resonanz legen; Pad auf „Halten“. *Erwartet:* die Verbindung erscheint im Detail des Filters unter „Bewegt von“ blau umrandet, ein Klick darauf öffnet die Pad-Ziele, × entfernt sie; Federn ist gesperrt, solange das Pad hält, mit „Zur Mitte zurückfedern“. Morph-Ecken sind außerhalb von Morph gesperrt mit „Pad auf Morph stellen“.
- [ ] 18.12 Layout-Modus auf der Seite Klang: die vier Kästen Signalweg, Detail, Pad, Modulationsleiste verschieben, Klang wechseln, Fenster schließen und öffnen; dasselbe in Hell und Dunkel, auf Deutsch und Englisch. *Erwartet:* genau vier Kästen, die Anordnung bleibt erhalten; alle Texte übersetzt, Kontraste lesbar, Mindestschrift 10,5 px.
- [ ] 18.13 Auf einer AF-Mono-Spur eine Automation für „Cutoff“ zeichnen, LFO 1 auf die Resonanz und den Anschlag auf den Pegel von Osz 1 legen, ein Pad-Ziel der X-Achse auf Feedback; abspielen, im Editor eine Note halten und das Pad bewegen. *Erwartet:* Cutoff, Resonanz, Pegel und Feedback zeigen einen wandernden Punkt auf ihrem Ring in der Farbe der Quelle (violett, orange, blau), der Cutoff folgt der Automation in Akzentfarbe; im Morph-Modus bewegen sich die Regler, die der Morph verändert; nach dem Stopp verschwinden die Punkte nach knapp einer Sekunde; beim Drehen eines Reglers erscheint kein falscher Punkt.
- [ ] 18.14 Reiter Pad-Ziele: „Pad Y“ auf Resonanz und Halbton von Osz 2 ziehen; dann vier Morph-Ecken setzen und den Pad-Modus Morph wählen. *Erwartet:* zwei Pad-Ziele der Y-Achse (Resonanz +50 %, Halbton +12 % = ±3 Halbtöne), kein Platz in den Bussen; im Morph sind die Ziele von X und Y gesperrt mit „Pad-Modus: Zuweisen“, Z bleibt bedienbar.

## 19. Kompakte Oberfläche AF Organ (Variante B)

- [ ] 19.1 AF Organ öffnen, Stufe Standard. *Erwartet:* Seiten Klang und Klänge (die Seiten Orgel und Leslie & Klang gibt es nicht mehr); im Kopf das Modell als Segment Tonrad · Vox · Farfisa; oben die Signalweg-Leiste mit sieben Feldern (Oberes, Unteres, Pedal, Perk, Vibrato, Vorstufe, Leslie) – Manuale und Pedal zeigen ihre Zugriegel als Balken und die Registrierung („88 8000 000“, „Reg. A“), die Vorstufe Klick und Röhre, das Leslie seinen Zustand; darunter das Detailfeld (Oberes Manual vorgewählt), rechts das Pad, unten die Leiste mit den Reitern Pad-Ziele, Morph-Registrierungen, Tastatur; in schmalen Fenstern waagerecht scrollen. Einsteiger sehen weiter oberes Manual, Leslie-Halbmond und Pad.
- [ ] 19.2 Oberes Manual in allen drei Modellen. *Erwartet:* Tonrad: neun große Zugriegel mit A/B und rechts die Gruppen Fundament, Quinten, Oktaven, Glanz; Vox: sechs Zugriegel (16′ 8′ 4′ IV ∿ ∧), die Gruppen mit Klangfarbe und daneben das eigene Vibrato (Vibrato, Schnell); Farfisa: acht Wippschalter-Register, Helligkeit, Booster und Vibrato, keine Gruppen. Das Feld zeigt die Zahl der Register („3 Register“).
- [ ] 19.3 Modell Vox, dann auf Unteres, Pedal, Perk und Vibrato klicken. *Erwartet:* die vier Felder tragen ein Schloss, zeigen „—“ und „nur Tonrad“, bleiben aber an ihrem Platz; im Detail steht der Hinweis „Nur die Tonrad-Orgel hat das …“ mit der Lösung „Modell: Tonrad“ – ein Klick schaltet zurück, Strg+Z nimmt es zurück; der Reiter Tastatur ist ebenso gesperrt.
- [ ] 19.4 Perkussion (Experte) ausschalten, dann auf Leise, Pegel, Abklingzeiten klicken. *Erwartet:* alles gesperrt mit „Perkussion an“; Perkussion an: von Normal/Leise und Schnell/Langsam wirkt je nur ein Pegel bzw. eine Zeit, der andere ist gesperrt mit der passenden Lösung („Perkussion leise“, „Abklingen langsam“); „Pegelabfall“ ist bei leiser Perkussion gesperrt.
- [ ] 19.5 Vorstufe: Klick und Röhre am Feld drehen, dann die Gerätekarte der Spur ansehen; Experte: Gruppen Klang · Tonrad-Charakter. *Erwartet:* Klick, Röhre, Schweller und Lautstärke sind dieselben Werte wie die Regler der Gerätekarte (beide bewegen sich mit); Federhall sitzt in der Vorstufe; der Tonrad-Charakter ist bei Vox und Farfisa gesperrt.
- [ ] 19.6 Leslie: im Kopf Aus, Langsam, Schnell, im Experten-Modus Bremse. *Erwartet:* der Halbmond im Detail folgt; bei Aus sind Kabinett und Rotoren gesperrt mit „Leslie langsam“, der Schalter im Kopf bleibt bedienbar; „Pedal direkt“ (Experte) ist bei ausgeschaltetem Leslie gesperrt; Experte: Gruppen Kabinett · Rotoren.
- [ ] 19.7 Reiter Pad-Ziele: den Chip „Pad Y“ auf die Röhre ziehen, „Pad Z“ auf die Gruppe Glanz, „Pad X“ auf den Leslie-Halbmond. *Erwartet:* je ein neues Pad-Ziel mit +50 % in der Spalte der Achse; die Röhre trägt einen blauen Ring, die Gruppe Glanz ist blau umrandet mit „Z +50 %“, der Halbmond blau umrandet mit „vom Pad bewegt“; das Feld zeigt einen blauen Punkt; unter „Bewegt von“ stehen die Verbindungen blau umrandet, ein Klick öffnet den Reiter Pad-Ziele, × entfernt sie; leere Zeilen sind gedimmt; ist eine Achse voll, meldet die Statuszeile das.
- [ ] 19.8 Pad-Modus Morph mit vier gesetzten Registrierungen. *Erwartet:* die Ziele von X und Y sind gesperrt mit „Pad-Modus: Zuweisen“, Z bleibt bedienbar; außerhalb von Morph ist der Reiter Morph-Registrierungen gesperrt mit Lösung; Federn ist gesperrt, solange das Pad hält.
- [ ] 19.9 Reiter Tastatur: Ganz, Geteilt, Geteilt mit Pedal; Experte: MIDI-Kanäle. *Erwartet:* Teilung und Pedal-Split sind gesperrt, wenn sie nicht gelten (mit Lösung); das Bild der Klaviatur zeigt die Bereiche Pedal, unteres und oberes Manual farbig mit ihren Tönen; der feste Hinweis nennt Mod-Rad (Leslie) und Schwellpedal (CC 11).
- [ ] 19.10 Layout-Modus auf der Seite Klang: die vier Kästen Signalweg, Detail, Pad, Leiste verschieben, Modell wechseln, Fenster schließen und öffnen; dasselbe in Hell und Dunkel, auf Deutsch und Englisch. *Erwartet:* genau vier Kästen, eine Anordnung für alle drei Modelle; alle Texte übersetzt, Kontraste lesbar, Mindestschrift 10,5 px.
- [ ] 19.11 Auf einer Orgel-Spur ein Pad-Ziel der Y-Achse auf die Röhre legen und eine Automation für den 1′-Zugriegel zeichnen; abspielen, im Editor das Pad nach oben ziehen. *Erwartet:* die Röhre zeigt einen wandernden blauen Punkt auf ihrem Ring, der Wert unter dem Regler bleibt der eingestellte; der Schatten des 1′-Zugriegels folgt der Automation; nach dem Stopp bzw. mit dem Pad in Ruhe verschwinden die Punkte nach knapp einer Sekunde; beim Drehen eines Reglers erscheint kein falscher Punkt.

## 20. Kompakte Oberfläche AF Keys (Variante B)

- [ ] 20.1 AF Keys öffnen, Stufe Standard. *Erwartet:* Seiten Klang und Klänge (Piano, Technik und Effekte & Pad gibt es nicht mehr); im Kopf „Schicht“ mit dem Segment A · B – bei einem einzelnen Instrument „A Konzertflügel“ und „B +“ –, daneben die Spielweise („Einzeln“, „Split bei C4“); oben die Signalweg-Leiste mit acht Feldern in der Reihenfolge des Klangs (Instrument, Mechanik, Resonanz, Geräusche, Preamp · EQ, Vari-Pan, Effekte, Raum); darunter das Detailfeld (Instrument vorgewählt) mit Familie, Modellen und Charakter links, rechts das Pad, unten die Leiste mit den Reitern Pad-Ziele, Morph-Ecken, Tastatur, Anschlag, Stimmung; in schmalen Fenstern waagerecht scrollen. Einsteiger sehen weiter alle Modelle, drei große Regler und das Pad.
- [ ] 20.2 Mechanik in allen Familien. *Erwartet:* Flügel und Klavier: Deckel, Saitensteife, Chorsaiten und das Bild des Flügels von der Seite – der Deckel öffnet sich mit dem Regler; einen Regler „Härte“ gibt es nicht mehr (das ist die Helligkeit im Feld Instrument); E-Piano: Bell und Voicing, im Bild Klangstab, Zinke und Tonabnehmer (Voicing rückt den Tonabnehmer näher); Clavinet: die vier Filter-Wippen Brilliant, Treble, Medium, Soft im Bild, Tonabnehmer und Dämpfer als Regler, das Feld zeigt die gedrückten Wippen; Cembalo: die vier Register 8′ I, 8′ II, 4′, Laute.
- [ ] 20.3 Konzertflügel: auf Preamp · EQ und Vari-Pan klicken. *Erwartet:* beide Felder tragen ein Schloss und bleiben an ihrem Platz; im Detail „Flügel, Klavier und Cembalo sind akustisch …“ bzw. „Das Vari-Pan gehört zum Verstärker des E-Pianos …“ mit der Lösung „Modell: Tine-Piano“ – ein Klick setzt das Modell der Schicht, Strg+Z nimmt es zurück; dann ist Resonanz gesperrt mit „Modell: Konzertflügel“. Clavinet: das Pedalgeräusch ist gesperrt („Das Clavinet hat kein Haltepedal“, ohne Lösung); Cembalo: Resonanz offen, nur Saiten, Dämpfer und Duplex gesperrt, das Feld zeigt das Gehäuse.
- [ ] 20.4 Im Kopf „B +“ klicken, für B das Tine-Piano wählen, zwischen A und B wechseln. *Erwartet:* „B +“ schaltet auf Layer und wählt B (ein Rückgängig-Schritt); Signalweg, Detail und Sperren zeigen immer die Schicht im Kopf (B: Resonanz gesperrt, Vari-Pan offen; A: umgekehrt); Raum, Pad, Anschlag und Stimmung gelten für beide; im Reiter Tastatur „Einzeln“ wählen – im Kopf steht wieder „B +“.
- [ ] 20.5 Gerätekarte der Spur: Helligkeit, Raum und Tremolo auf einen Wert stellen (oder automatisieren), dann dieselben Regler im Editor drehen – auch auf Schicht B. *Erwartet:* jede Drehung ist sofort zu hören (vorher änderte der Editor nur den Klang, den der Regler der Karte überdeckte); die Regler der Karte bewegen sich mit; Schicht B klingt genau mit dem gezeigten Wert, und wenn A über die Karte geändert wird, bleibt B, wie sie ist; Modellwahl und Charakter (etwa „Warm“) sind trotz gesetzter Helligkeit hörbar.
- [ ] 20.6 Effekte: Standard und Experte. *Erwartet:* Standard zeigt Kompressor, Menge, Effekt, Tiefe, Anteil, Delay, Zeit und Anteil in einem Kasten; Experte drei feste Gruppen Kompressor · Modulation · Delay mit Tempo, Songtempo und Rückkopplung; was gerade nicht wirkt (Kompressor aus, Effekt aus, Delay aus), ist gesperrt mit Lösung („Kompressor an“, „Effekt: Chorus“, „Delay an“); das Feld zeigt die eingeschalteten Effekte.
- [ ] 20.7 Reiter Pad-Ziele: den Chip „Pad Y“ auf den Deckel ziehen, „Pad Z“ auf Raum. *Erwartet:* je ein neues Pad-Ziel mit +50 %; die Regler tragen einen blauen Ring, die Felder einen blauen Punkt, „Bewegt von“ zeigt die Verbindungen (Klick öffnet den Reiter, × entfernt sie); im Bild des Flügels zeigt eine gestrichelte Linie, wohin das Pad den Deckel zieht; gesperrte Regler (Bark beim Flügel) nehmen nichts an.
- [ ] 20.8 Reiter Tastatur: Einzeln · Layer · Split; auf der Klaviatur klicken und ziehen. *Erwartet:* Split-Punkt und Balance sind gesperrt, solange sie nicht wirken (Lösung „Spielweise: Split“ bzw. „Layer“); die Bereiche der Schichten stehen farbig über der Klaviatur („B · Tine-Piano“ links, „A · Konzertflügel“ rechts); Klicken oder Ziehen setzt den Split-Punkt, der Kopf zeigt „Split bei …“.
- [ ] 20.9 Reiter Anschlag und Stimmung. *Erwartet:* „Stärke“ ist gesperrt, bis die Kurve „Fest“ ist; der Grundton ist bei gleichstufiger Stimmung gesperrt mit „Werckmeister III“; Stimmung und Pegel je Taste gibt es nur im Experten-Modus; der Reiter trägt einen Punkt, wenn etwas vom Standard abweicht.
- [ ] 20.10 Layout-Modus auf der Seite Klang: die vier Kästen Signalweg, Detail, Pad, Leiste verschieben, Familie wechseln, Fenster schließen und öffnen; dasselbe in Hell und Dunkel, auf Deutsch und Englisch. *Erwartet:* genau vier Kästen, eine Anordnung für alle Familien (frühere Anordnungen der Seiten Piano, Technik und Effekte & Pad werden nicht mehr verwendet); alle Texte übersetzt, Kontraste lesbar, Mindestschrift 10,5 px; Super-Tipps erscheinen an Feldern, Reglern, Schichten, Reitern und Wippen.
- [ ] 20.11 Auf einer Keys-Spur (Flügel) ein Pad-Ziel der Y-Achse auf den Deckel legen und eine Automation für die Helligkeit zeichnen; abspielen, im Editor das Pad nach oben ziehen. *Erwartet:* Deckel und Helligkeit zeigen einen wandernden blauen Punkt auf ihrem Ring, die Werte unter den Reglern bleiben die eingestellten; im Bild des Flügels zeigt eine gestrichelte Linie, wohin das Pad den Deckel zieht; nach dem Stopp bzw. mit dem Pad in Ruhe verschwinden die Punkte nach knapp einer Sekunde.
- [ ] 20.12 Gerätekarte: Helligkeit auf 10 % stellen, dann im Editor ein anderes Modell wählen und einmal Strg+Z drücken. *Erwartet:* das neue Modell klingt mit seiner eigenen Helligkeit (der Regler der Karte springt mit); ein einziges Strg+Z bringt Modell und Helligkeit zurück, Strg+Y beides wieder. Dasselbe bei AF Organ mit einer Lösung, die Klang und Karte ändert.

## 21. Kompakte Oberfläche FM-Synth (Variante B)

- [ ] 21.1 FM-Spur öffnen, Stufe Standard. *Erwartet:* Seiten Klang und Klänge (die Seite Modulation gibt es nicht mehr); im Kopf Klangname und Herkunft („ROM 1A“, „eigener Klang“); oben elf Felder in der Reihenfolge des Signals – Algorithmus („DX7 5 · 3 Träger“), OP 1–8 mit Ratio und Pegel und dem Etikett „Träger“ (Akzentfarbe) bzw. „Mod“, Filter, Ausgang; darunter das Detailfeld (OP 1 vorgewählt) mit der Hüllkurve zum Ziehen links, rechts das Pad, unten die Leiste mit Hüllkurven, LFO 1, LFO 2, Makros, Spielhilfen, Matrix, Pad-Ziele, Morph-Ecken. Die Seite ist mindestens 1320 px breit; das Fenster wächst beim ersten Öffnen einmal darauf, in schmalen Fenstern waagerecht scrollen.
- [ ] 21.2 Einsteiger. *Erwartet:* auch hier der FM-Editor (früher nur die Reglerliste): Klangname, sieben große Regler der Gerätekarte (Helligkeit, Rückkopplung, Ausklang, Makro 1–4) und das Pad.
- [ ] 21.3 Operator-Detail: einen Punkt der Hüllkurve ziehen, dann die Regler Pegel, Ratio, Fein, Verstimmen, Fest, Anschlag, Rate-Skal., Panorama. *Erwartet:* waagerecht ändert sich die Rate, senkrecht der Pegel (ein Rückgängig-Schritt je Zug); oben rechts im Bild „R … · L …“; „Fest“ macht aus dem Platz „Ratio“ den Regler „Frequenz“ (1 Hz … 9,8 kHz); im Kopf An, Welle, die Rolle („Mod → OP 1“) und Solo.
- [ ] 21.4 Stufe Experte, OP 3. *Erwartet:* im Kopf zusätzlich „Modus“; im Detail vier feste Gruppen Frequenz · Hüllkurve · Skalierung · Klang (nie mehr als zehn Regler); die Modus-Stärke heißt je nach Modus „Resonanz“, „Frequenz“ oder „Faltung“ und ist bei FM und Ring gesperrt mit „Modus: Filter“; Modus und Stärke sind gesperrt, solange kein Operator OP 3 moduliert (Grund ohne Lösung); Skirt ist nur mit Spektralwelle offen („Welle: Spektral (alle)“), Resonanz nur mit „Spektral resonant“.
- [ ] 21.5 Einen DX7-Klang wählen und auf OP 7 klicken. *Erwartet:* OP 7 und OP 8 tragen ein Schloss und kein Etikett; im Detail „Dieser Operator ist nicht verschaltet …“ mit der Lösung „Vorlage: zwei Viererstapel“ – ein Klick lädt die Vorlage, OP 7 wird „Mod“, Strg+Z nimmt es zurück. Einen Operator mit „An“ ausschalten: alle seine Regler gesperrt mit „Operator an“, „An“ selbst bleibt bedienbar.
- [ ] 21.6 Feld Algorithmus: ◂ ▸ und das Menü der Vorlagen, im Diagramm auf einen Kasten klicken; im Experten-Modus „Verschaltung“. *Erwartet:* Diagramm mit Trägern auf der Ausgangslinie und der gestrichelten Rückkopplung; ein Klick wählt den Operator im Signalweg; die Verschaltung 8 × 8 schaltet mit Klick, das Mausrad setzt die Tiefe, danach heißt die Vorlage „Frei verschaltet“ („Frei“ im Feld); „Von“ und „Auf“ der Rückkopplung sind bei Stärke 0 gesperrt mit „Stärke 3“.
- [ ] 21.7 Filter und Ausgang. *Erwartet:* Filter aus (wie beim DX7): alle Regler gesperrt mit „Filter: Tiefpass 24“, der Typ im Kopf bleibt bedienbar; Ausgang im Standard-Modus Lautstärke, Transponieren, Anschlagkurve, Vintage, Stimmen, Unisono, Glide, Bend; im Experten-Modus die Gruppen Ausgang · Stimmen mit Unisono-Verstimmung und Breite (gesperrt bei einer Stimme, „Unisono 2 Stimmen“), „Nur legato“ (gesperrt ohne Glide, „Glide 50 ms“) und MPE-Bend (gesperrt ohne MPE, „MPE an“).
- [ ] 21.8 Leiste: LFO 2 auf den Cutoff ziehen, Makro 1 auf OP 2 Pegel, „Pad Y“ aus den Pad-Zielen auf die Rückkopplung. *Erwartet:* je ein Platz der Matrix (Standard: unter den ersten acht – sind sie voll, nennt die Statuszeile die Stufe Experte); Ringe und Punkte in der Farbe der Quelle (LFOs violett, Makros grün, Pad blau); „Bewegt von“ zeigt die Verbindung, ein Klick öffnet die Matrix mit dem Platz hervorgehoben; die Matrix zeigt im Standard-Modus 8, im Experten-Modus 16 Plätze, LFO 3 gibt es nur im Experten-Modus; die Tonhöhen-Hüllkurve lässt sich nicht ziehen.
- [ ] 21.9 Pad auf Morph: vier Mal „Aktuellen übernehmen“ (dazwischen den Klang ändern), dann im Pad ziehen. *Erwartet:* der Klang überblendet zwischen den vier Ecken (Pegel und Filter fließend, Ratios und Wellen springen zur nächsten Ecke); die Ziele von X und Y sind gesperrt mit „Pad-Modus: Zuweisen“, Z bleibt offen; im Kopf der Hinweis zum Morph-Modus.
- [ ] 21.10 Gerätekarte: Rückkopplung auf 0 stellen (oder automatisieren), Helligkeit auf +50 %, Ausklang auf +100 %; dann im Editor die Stärke der Rückkopplung, den Pegel eines Modulators und Rate 4 drehen. *Erwartet:* die Stärke dreht den Regler der Karte mit und ist sofort zu hören; Pegel und Rate zeigen die Werte mit der Karte (Modulator +10, Rate −35) und klingen genau so, wie sie zeigen; „Stärke 3“ als Lösung bei gesetzter Karte ist ein einziger Rückgängig-Schritt für Klang und Karte.
- [ ] 21.11 Abspielen mit einer Automation der Rückkopplung und dem Pad auf einem Pegel. *Erwartet:* die Regler zeigen einen wandernden Punkt auf ihrem Ring, die Werte darunter bleiben die eingestellten; mit Solo eines Operators ruht die Anzeige.
- [ ] 21.12 Layout-Modus, Hell und Dunkel, Deutsch und Englisch. *Erwartet:* genau vier Kästen (Signalweg, Detail, Pad, Leiste), frühere Anordnungen der Seiten Operatoren und Modulation werden nicht mehr verwendet; alle Texte übersetzt, Kontraste lesbar; Super-Tipps an Feldern, Reglern, Gruppen, Reitern und der Verschaltung.

## 22. Kompakte Oberfläche AF Pads (Variante B)

- [ ] 22.1 Pads-Spur mit dem Kit „Analog Classic“ öffnen, Stufe Standard. *Erwartet:* Seiten Pads, Zerlegen, Mischen, Klangkarte, Kits und daneben der Name des Kits; auf der Seite Pads oben acht Felder in der Reihenfolge des Signals – Spielen („One-Shot“, darunter die Spielweise), Ebenen („1 Ebene · Nach Anschlag“), Tonhöhe, Filter, Charakter, Hüllkurve, Effekte („—“, „0 von 2 belegt“), Ausgang; darunter das Detailfeld (Ebenen vorgewählt), rechts statt des X/Y-Pads die 16 Pads der Bank mit A–D, „Aufnehmen“ und dem Menü ⋯, unten die Leiste mit Anschlag, Zufall, Mod-Hüllkurve, LFO, Kit, Aufnahme, Matrix. Das Fenster öffnet beim ersten Mal 1280 × 860 groß, die Seite ist mindestens 1232 px breit.
- [ ] 22.2 Einsteiger. *Erwartet:* wie bisher die 16 Pads der Bank A, die Wellenform und vier große Regler des gewählten Pads (Tonhöhe, Länge, Helligkeit, Pegel), Laden und Beispiel-Muster; nur die Seiten Pads und Kits.
- [ ] 22.3 Pad-Raster: Pads anschlagen (oben laut, unten leise), eine WAV auf ein Pad ziehen, zwei Pads tauschen (mit Strg kopieren), Rechtsklick. *Erwartet:* angeschlagene Pads leuchten, unten ein Streifen in der Farbe der Klangart (Kick rot, Snare orange, Hi-Hats türkis, Toms violett, Becken blau); beim Wählen einer Hi-Hat sind die beiden anderen Hi-Hats (Choke-Gruppe C1) türkis umrandet; Kontextmenü wie bisher (Umbenennen, Choke, Ausgang, Stumm, Solo, Export, Leeren); das Menü ⋯ lädt Datei oder Ordner, fügt das Beispiel-Muster ein oder beginnt ein neues Kit.
- [ ] 22.4 Feld Ebenen bei der Kick (Synth-Ebene) und bei einem Pad mit Sample. *Erwartet:* links die Ebenen als Ziffern mit + und −, die Wellenform (bei Samples mit Start und Ende zum Ziehen, rastet im Nulldurchgang ein; Synth-Ebenen ohne Kanten), oben rechts im Bild die Herkunft („Werk · …“, „Datei · …“, „Synth · Bassdrum · Klassisch analog“), darunter die Anschlagskarte; rechts daneben Pegel, Stimmung, Panorama, Dehnen und die fünf Synth-Regler. Bei einer Sample-Ebene sind die Synth-Regler gesperrt mit der Lösung „+ Synth-Ebene“ – ein Klick legt eine Synth-Ebene an und wählt sie; bei einer Synth-Ebene ist Dehnen gesperrt (Grund ohne Lösung).
- [ ] 22.5 Stufe Experte, Feld Ebenen, Ebenen-Wahl im Kopf auf „Alle“. *Erwartet:* elf Regler, darum die Gruppen Ebene · Synth; Anschlag ab/bis und die Anschlagskarte sind gesperrt bzw. gedimmt mit „Ebenen-Wahl: Nach Anschlag“; Spielen zeigt zusätzlich Vorschlag-Pegel und Note.
- [ ] 22.6 Felder Filter und Hüllkurve. *Erwartet:* Filter aus: Frequenz und Resonanz gesperrt mit „Filter: Tiefpass“, die Filterart im Kopf bleibt bedienbar. Hüllkurve aus: Anstieg, Halten und Länge gesperrt mit „Hüllkurve: AHD“; mit AHD die Kurve zum Ziehen über dem grauen Sample (A, H, L; ein Rückgängig-Schritt je Zug), mit ADSR wird aus „Halten“ der „Haltepegel“ und der Punkt „D·S“ setzt senkrecht den Haltepegel; Ausklingen ist bei One-Shot gesperrt mit „Wiedergabe: Gate“.
- [ ] 22.7 Feld Spielen bei der geschlossenen Hi-Hat. *Erwartet:* Zeitstrahl der Spielweise (Wirbel: Folge im Raster, Flam: Vorschlag heller), Choke-Karte der Bank mit den drei Hi-Hats; ohne Choke-Gruppe sind Abwürgen und Ausblendzeit gesperrt mit „Choke: C1“, beim Abschneiden die Ausblendzeit mit „Abwürgen: Ausblenden“; Flam-Zeit nur bei Flam/Drag, Wirbel-Raster nur beim Wirbel.
- [ ] 22.8 Leiste: die Mod-Hüllkurve auf Tonhöhe der Kick ziehen, den Zufall auf Panorama einer Hi-Hat, den LFO auf die Frequenz (Filter vorher auf Tiefpass). *Erwartet:* je ein Platz der Matrix des Pads (Standard 4, Experte 8; sind sie voll, meldet es die Statuszeile); Ringe in der Farbe der Quelle (Mod-Hüllkurve bernstein, Zufall türkis, LFO violett, Anschlag orange); die Kick bekommt den 808-Abfall (+12 HT, im Reiter Mod-Hüllkurve Abklingen und Kurve), die Hi-Hat streut im Panorama („±30 %“); „Bewegt von“ zeigt die Verbindung, Rechtsklick auf den Ring macht stärker, schwächer, kehrt um oder entfernt; „+ Modulation“ öffnet die Matrix mit einem vorbereiteten Platz ohne Quelle. Jedes Pad hat seine eigene Matrix.
- [ ] 22.9 Reiter LFO: Sync aus und wieder an, Neustart aus, dann einen Wirbel spielen. *Erwartet:* mit Sync heißt der Platz „Takt“ (Notenwerte), ohne „Tempo“ in Hz; frei laufend wandert der LFO durch den Wirbel, mit Neustart beginnt er bei jedem Schlag gleich.
- [ ] 22.10 Reiter Anschlag, Kit, Aufnahme. *Erwartet:* Anschlag zeigt die festen Regler „Anschlag → Pegel“ und „Anschlag → Filter“ und die gezogenen Ziele; Kit zeigt die vier Regler der Gerätekarte (Lautstärke, Tonhöhe, Länge, Helligkeit; automatisierbar, Rechtsklick wie auf der Karte); Aufnahme wie bisher (Quelle, Schwelle, Aufnehmen, Rückblick, Neu rechnen) – „Aufnehmen“ gibt es zusätzlich über den Pads.
- [ ] 22.11 Abspielen: ein Muster mit der Kick (Mod-HK → Tonhöhe) und einer Hi-Hat (LFO → Frequenz). *Erwartet:* die modulierten Regler zeigen einen wandernden Punkt auf dem Ring, die Werte darunter bleiben die eingestellten; Pads ohne Modulation klingen wie vor der Umstellung.
- [ ] 22.12 Layout-Modus, Hell und Dunkel, Deutsch und Englisch; die Seiten Zerlegen, Mischen, Klangkarte und Kits. *Erwartet:* auf der Seite Pads genau vier Kästen (Signalweg, Detail, Pads, Leiste); die übrigen Seiten wie bisher; alle Texte übersetzt, Kontraste lesbar; Super-Tipps an Feldern, Reglern, Gruppen, Reitern und Pads.

## 23. Auswahlfelder (Dropdown)

- [ ] 23.1 Ein Instrument mit kompakter Oberfläche öffnen (z. B. AF Mono, Modul Filter; AF Pads, Modul Spielen), Hell und Dunkel. *Erwartet:* Jede Auswahl im Raster („Charakter“, „Choke“, „Wiedergabe“) ist ein gerahmtes Feld 26 px auf leicht abgesetzter Fläche, Wert hell und mittig, ▾ grau dahinter; Überfahren hebt den Rahmen hervor, bei offener Liste ist er blau.
- [ ] 23.2 Kopf-Auswahl (AF Pads „Ebenen-Wahl“, Filterart), Pad-Kasten (AF Poly „Pad spielt“), FM-Vorlage ◂ ▾ ▸, Tabelle von AF Wave. *Erwartet:* dieselben Felder; wo das Feld eine Zeile füllt, steht der Wert links und das ▾ rechts; lange Werte enden mit „…“.
- [ ] 23.3 Gerätekarten (Arpeggiator Modus und Rate, Modulator Rate und Form, Akkord, Sidechain), Inspektor (Klang, MIDI-Eingang, Ausgang, VCA), Mixer im Vollbild (Ausgang, VCA), Automation (Raster), Piano-Roll (Akkord-Stempel), Einstellungen (Mackie Control, Kürzel-Vorlage). *Erwartet:* überall dasselbe Feld; Beschriftungen im Feld („Ausgang: “) grau, der Wert hell.
- [ ] 23.4 Gesperrte Auswahl (AF Pads „Raster“ bei Spielweise Normal). *Erwartet:* das Feld ist mit dem Rest der Zelle gedimmt und trägt das Schloss; Klick auf das Schloss zeigt Grund und Lösung.
- [ ] 23.5 Tastatur: mit Tab auf ein Feld, Enter. *Erwartet:* Fokusrahmen sichtbar, die Liste öffnet unter dem Feld, Pfeiltasten wählen, Esc schließt.

## 24. Effekte mit Bild in der Gerätekette

- [ ] 24.1 Auf einer Gesangsspur Kompressor (Preset „Gesang glätten“) einsetzen und abspielen. *Erwartet:* über den Reglern das Bild (272 × 160): links die Kennlinie mit weichem Knie, ein heller Punkt läuft darauf mit; rechts der Verlauf – grau der Eingang, blau der Ausgang, orange von oben die Pegelreduktion, unten rechts die Zahl. Den Punkt auf der Kennlinie zur Seite ziehen ändert die Schwelle, den Punkt oben rechts hoch/runter das Verhältnis; die Regler darunter folgen; Strg+Z nimmt den ganzen Zug in einem Schritt zurück; Doppelklick auf den Punkt setzt −18 dB.
- [ ] 24.2 Gate, Limiter, De-Esser, Multiband-Kompressor nacheinander auf derselben Spur. *Erwartet:* Gate mit blau hinterlegten offenen Stellen und Schwelle zum Ziehen; Limiter mit Obergrenze und Reduktion oben; De-Esser mit Spektrum, blauem Bereich der S-Laute und Griff (zur Seite Frequenz, hoch/runter Schwelle); Multiband mit drei Bändern, Trennlinien und Schwellen zum Ziehen, je Band Pegel und Reduktion.
- [ ] 24.3 EQ einsetzen. *Erwartet:* Die Kurve mit Spektrum ist zu sehen (war vorher nie sichtbar), jetzt 160 px hoch; Punkte ziehen, Strg+Z: ein Schritt je Zug; im Standard nur die Kurve, im Experten-Modus zusätzlich die Regler.
- [ ] 24.4 Sättigung, Filter (Preset „Wobble 1/8“), Phaser, Chorus beim Abspielen. *Erwartet:* Sättigung mit Kennlinie und Sinus davor/danach, Punkt auf der Kennlinie; Filter mit violettem LFO-Bereich und einer violetten Kurve, die im Takt wandert; Phaser mit wandernden Kerben; Chorus mit violettem Punkt auf der Verzögerung.
- [ ] 24.5 Hall, Faltungshall, Echo. *Erwartet:* Hall mit Direktschall, Reflexionen, Fahne und gestrichelten Höhen; die Griffe für Vorverzögerung und Nachhall lassen sich ziehen, die Zeitachse bleibt während des Zugs stehen. Faltungshall zeigt die Impulsantwort des gewählten Raums (Zimmer kurz, Saal lang). Echo zeigt die Wiederholungen im Taktraster; die erste zur Seite ziehen rastet auf Notenwerte (bei „Frei“ in ms), die zweite hoch/runter ändert die Rückkopplung; mit Ping-Pong oben L, unten R.
- [ ] 24.6 Pump, Build-up (Menge automatisiert), Stimmgerät mit einer Gitarre. *Erwartet:* Pump mit Abspielmarke im Takt; Build-up mit Hochpass, Rauschen und Echo-Fahne und dem Strich der Menge, der der Automation folgt; Stimmgerät mit großer Note und Marke auf der Skala, grün bei ±5 Cent.
- [ ] 24.7 Tastatur und Screenreader: mit Tab auf ein Bild, Pfeiltasten, Bild auf/ab, Entf. *Erwartet:* Fokusring um den gewählten Griff; Pfeile verschieben ihn (Umschalt weiter), Bild auf/ab wechselt den Griff, Entf setzt ihn zurück; der Screenreader nennt, was das Bild zeigt („Kompressor: Schwelle −18,0 dB …“).
- [ ] 24.8 Dock niedrig ziehen, dann hoch. *Erwartet:* Jede Karte (Instrument, MIDI-Effekte, Arpeggiator, Modulatoren, Effekte, „+“) nutzt die ganze Höhe; ist sie zu niedrig, bekommt die Karte einen eigenen Scrollbalken; bei Effekten bleiben Name, Ein/Aus, Presets und ‹ › ✕ stehen.
- [ ] 24.9 Hell und Dunkel, Deutsch und Englisch; einen Effekt ausschalten; ein Plugin einsetzen. *Erwartet:* Farben passen in beiden Themes, Texte übersetzt (auch die Super-Tipps am Bild); ausgeschalteter Effekt gedimmt, Bild bleibt, Live-Werte ruhen; Plugins ohne Bild (eigene Oberfläche).
- [ ] 24.10 Leistungsanzeige mit offener und geschlossener Gerätekette vergleichen. *Erwartet:* keine spürbare Mehrlast; mit geschlossener Gerätekette misst kein Effekt.

## 25. Dezentes 3D (Stil E · Feine Kappe)

- [ ] 25.1 Gerätekette mit Kompressor öffnen, Hell und Dunkel umschalten. *Erwartet:* Drehregler mit schrägem Verlauf (hell oben links, dunkler unten rechts), feinem hellem Innenring und dunkler Kante; Ring, blauer Wertebogen und Zeiger wie bisher; kleine Regler (Signalweg-Leiste, unter 26 px) ohne Innenring. Kein Regler ist größer geworden, nichts verrutscht.
- [ ] 25.2 Mixer öffnen (Dock und Vollbild). *Erwartet:* Fader-Kappe hell (Dunkel) bzw. dunkel (Hell) mit Verlauf, Lichtkante oben und drei Griffrillen; die Bahn wirkt eingelassen. Fader und Pegel stehen wie vorher.
- [ ] 25.3 Inspektor (Lautstärke, Panorama, Verstärkung, Ein-/Ausblenden), Einstellungen, Schlagzeug-Editor (Swing) und Begleiter. *Erwartet:* Alle waagerechten Schieber sehen aus wie die Fader, nur quer: Kappe 14 × 20 px mit senkrechten Rillen, Bahn 4 px eingelassen und bis zur Kappe blau gefüllt; Höhe der Zeilen unverändert. Ziehen, Klicken auf die Bahn und Pfeiltasten wie vorher.
- [ ] 25.4 MIDI-Effekt „Anschlag“ (Mindestanschlag), AF Pads (Aufnahmeschwelle beim Aufnehmen, Empfindlichkeit). *Erwartet:* Diese drei Schieber zeigen nicht mehr den Windows-Standard, sondern denselben Stil wie alle anderen.
- [ ] 25.5 Knöpfe: „Exportieren“ und „Abbrechen“ im Export-Dialog, Wiedergabe, Aufnahme (läuft / läuft nicht), Chips im Browser, Akkord-Knöpfe der Piano-Roll. *Erwartet:* kurzer Verlauf und 1 px Lichtkante in der Kontur; gedrückt sinkt der Knopf sichtbar ein; Hover wie bisher; Rahmen und Fokusrahmen unverändert. Text- und Symbolknöpfe (Menüs, Kopfzeile, Titelleiste, „⋯“) bleiben flach.
- [ ] 25.6 Spurkopf und Kanalzug: M, S, Aufnahmebereit ein und aus; Schleife und Metronom; Sync am Modulator; Wippen und Modell-Kacheln in AF Keys. *Erwartet:* aus = erhaben, an = eingesunken (Verlauf umgekehrt, schmaler Schatten oben); Farben wie bisher, der Buchstabe bleibt gut lesbar.
- [ ] 25.7 Segment-Schalter (Komplexitätsstufe, Dock-Reiter, Werkzeuge der Piano-Roll, Raster), Gruppenwahl in einem Instrument-Editor. *Erwartet:* das gewählte Segment trägt Verlauf und Lichtkante statt eines Schattens; gewählte Gruppe in Akzentfarbe mit kräftigerem Verlauf.
- [ ] 25.8 Auswahlfelder (Gerätekarte, Inspektor) und Klapplisten (Export, Audio-Einstellungen). *Erwartet:* Relief wie ein Nebenknopf; Überfahren und offene Liste färben den Rahmen wie bisher; gedrückt eingesunken.
- [ ] 25.9 Ein/Aus-Schalter in den Einstellungen, Hell · System · Dunkel in der Titelleiste, Orgel (Zugriegel, Vibrato-Schalter). *Erwartet:* Schalter-Bahn eingelassen, Knopf mit leichtem Verlauf und feiner Kante; der Knopf des Dreifach-Schalters ohne Schatten nach außen, mit Verlauf; Zugriegel-Kappen und Vibrato-Knopf mit Verlauf und Fase.
- [ ] 25.10 Akzentfarbe in den Einstellungen wechseln, „Kontrast verstärken“ ein, ausgeschaltete Knöpfe ansehen. *Erwartet:* Das Relief folgt jeder Akzentfarbe (es liegt als Schicht darüber); bei verstärktem Kontrast sind Ränder und Schrift wie bisher kräftig; ausgeschaltete Knöpfe samt Relief halb durchsichtig.
- [ ] 25.11 Ein großes Projekt (viele Spuren, Mixer im Vollbild, Gerätekette offen) abspielen. *Erwartet:* keine spürbare Mehrlast beim Zeichnen gegenüber vorher – das Relief besteht nur aus Pinseln und Linien, ohne Effekte.

## 26. AF Poly: Juno-60-Klänge

- [ ] 26.1 Spur mit AF Poly anlegen, Klänge-Seite bzw. Browser öffnen. *Erwartet:* neue Kategorie „AF Poly · Juno-60“ mit 66 Klängen (Strings 1 … The Surge); AF Poly hat insgesamt 130 Werksklänge.
- [ ] 26.2 Alle 66 Klänge mit ‹ › durchhören und mit den Aufnahmen vergleichen. *Erwartet:* alle etwa gleich laut, nichts übersteuert; Charakter wie in der Aufnahme. Bekannte Abweichungen: Flute und Guitar etwas dunkler, Clarinet, Oboe und Clavichord 2 etwas heller. Die zehn Klänge der Bank B (Low Strings, Fanfare Brass, Clav II, Combo Organ II, Harmonica, Space Sweep, Funk Bass, Space Chime, Martian Chord, The Surge) sind geschätzt – hier bitte besonders genau hinhören und Abweichungen notieren.
- [ ] 26.3 Einen Juno-Klang laden, leise und fest anschlagen. *Erwartet:* kein Unterschied in Lautstärke und Klang (das Original hat keine Anschlagstärke).
- [ ] 26.4 „Violin“: Ton halten, loslassen, sofort neu greifen; dann zwei Sekunden Pause und neu greifen. *Erwartet:* Das Vibrato setzt nur nach der Pause verzögert ein; beim Nachgreifen läuft es weiter.
- [ ] 26.5 Einen Klang mit manuellem LFO (z. B. „Reed 1“, „Wah Brass“ oder „PWM Chorus“) spielen und das Modulationsrad bewegen. *Erwartet:* Vibrato bzw. Filterbewegung nur mit Rad.
- [ ] 26.6 „Percussive Sound 2“, „Whistle“, „Effect Sound 3“. *Erwartet:* Der Ton des schwingenden Filters ist vom ersten Moment an da, folgt der Tastatur und ist sauber gestimmt.
- [ ] 26.7 „Space Sound 2“ und „Mysterious Invention“. *Erwartet:* sehr langsamer Einsatz bzw. sehr langer Ausklang (zehn Sekunden und mehr) – gewollt.
- [ ] 26.8 Chorus an einem JU-60-Klang: I, II, I+II. *Erwartet:* I langsam und breit, II etwas schneller, I+II schnelles Schwirren in der Mitte (mono); der Effekt klingt dunkler als das Direktsignal und rauscht nicht.
- [ ] 26.9 Ältere Projekte mit AF Poly (Modell JU-60 oder Chorus an) öffnen. *Erwartet:* spielen wie vorher; der Chorus klingt etwas dunkler, I+II steht in der Mitte.
- [ ] 26.10 Juno-Klang laden, als eigenen Klang speichern, Projekt speichern und neu laden. *Erwartet:* klingt identisch. Danach einen anderen Modell-Knopf wählen. *Erwartet:* Der Klang ändert sich hörbar (die Juno-Eigenschaften werden zurückgesetzt).

## 27. Modulation ziehen (Vorschlag D · Landeplätze)

- [ ] 27.1 AF Poly, LFO 1 aus der Modulationsleiste auf den Cutoff-Regler **im Signalweg-Feld** „Filter“ ziehen. *Erwartet:* Ablegen geht (bisher nur im Detailfeld); Ring am Regler, „Bewegt von“ zeigt LFO 1.
- [ ] 27.2 Dasselbe noch einmal auf denselben Regler. *Erwartet:* Der Zeiger zeigt „nicht ablegen“; es entsteht keine zweite Verbindung.
- [ ] 27.3 AF Poly, LFO 1 auf „Rate“ von LFO 2 (Reiter LFO 2 öffnen, Quelle aus Makros/Spielhilfen bzw. die Hüllkurve aus dem Signalweg ziehen). *Erwartet:* Die Rate nimmt Quellen an.
- [ ] 27.4 AF Keys und AF Organ: Pad-Achse X auf einen Regler im Signalweg-Feld ziehen. *Erwartet:* Pad-Ziel entsteht, Ring in Blau.
- [ ] 27.5 In jedem der sieben Editoren eine Quelle auf einen Signalweg-Regler ziehen, der ein Ziel ist, und auf einen, der keins ist (z. B. Hüllkurven-Zeiten). *Erwartet:* Ablegen nur auf Zielen.
- [ ] 27.6 AF Poly, Filter im Detailfeld, LFO 1 langsam auf „Cutoff“ ziehen (Dunkel). *Erwartet:* Beim Losziehen tritt in ca. 0,1 s alles zurück, was nichts annimmt (Kopf, Pad, Reiter, Bilder, Auswahlfelder, Hüllkurven-Regler, Texte) – Kästen und Felder selbst bleiben; Cutoff, Resonanz, Hochpass und die Ziel-Regler im Signalweg liegen auf violetter Fläche mit gestricheltem Rand. Nichts verrutscht.
- [ ] 27.7 Über „Cutoff“ halten. *Erwartet:* Fläche kräftiger, Rand durchgezogen, auf dem Ring erscheint gestrichelt die Stärke (+50 %), darüber das Schild „LFO 1 → Cutoff · +50 %“. Loslassen legt genau das an.
- [ ] 27.8 Erneut LFO 1 ziehen. *Erwartet:* Cutoff bleibt hell, aber ohne Fläche; darüber: „LFO 1 → Cutoff · schon verbunden“; Zeiger „nicht ablegen“.
- [ ] 27.9 Während des Ziehens: Die Quelle in der Leiste ist gestrichelt umrandet, rechts unter dem Zeiger hängt „⠿ LFO 1“. Esc drücken. *Erwartet:* Alles sofort wie vorher, keine Verbindung.
- [ ] 27.10 Ziehen und mit dem Zeiger das Editor-Fenster verlassen, dann zurückkehren. *Erwartet:* draußen alles normal, drinnen wieder zurückgetreten; Ablegen außerhalb der Ziele legt nichts an.
- [ ] 27.11 Hell, „Kontrast verstärken“ und „Animationen reduzieren“ einschalten, 27.6 wiederholen. *Erwartet:* Flächen gut sichtbar, ohne Übergang; gesperrte Regler (z. B. Modus beim Curtis-Filter) blasser als die übrigen zurückgetretenen.
- [ ] 27.12 Alle sieben Editoren: je eine Quelle ziehen (AF Keys/Organ: Pad-Achse aus „Pad-Ziele“; AF Organ: auch auf Zugriegel-Gruppen und Leslie-Halbmond). *Erwartet:* überall dasselbe Bild; AF Pads mit leerem Pad: keine Landeflächen.
- [ ] 27.13 AF Poly, LFO 1 ziehen. *Erwartet:* Felder mit Zielen (Osz 1, Osz 2, Zwischen, Mixer, Filter, Stimmen, Ausgang) bleiben vorn mit Zähler oben rechts („4 Ziele“ beim Mixer), alle außer dem offenen Filter mit gestricheltem violettem Rahmen; Filter-Hk. und Verstärker treten ganz zurück.
- [ ] 27.14 Mit LFO 1 über dem Feld „Mixer“ (zwischen den Reglern) verweilen. *Erwartet:* Rahmen durchgezogen, nach ca. 0,5 s öffnet sich der Mixer im Detailfeld, seine Regler liegen sofort auf Landeflächen; dort ablegen legt die Verbindung an. Über einem Regler im Feld verweilen öffnet nichts.
- [ ] 27.15 AF Wave (Experte), Oszillator: über den Gruppen-Knöpfen (Welle, Warp, Unison, Tonhöhe) verweilen. *Erwartet:* Knöpfe mit Zielen tragen eine Zahl; Verweilen wählt die Gruppe.
- [ ] 27.16 AF Organ, Pad-Achse ziehen. *Erwartet:* Felder Oberes Manual, Unteres Manual, Leslie usw. mit Zähler; Verweilen öffnet sie; Zugriegel-Gruppen und Leslie-Halbmond liegen auf Landeflächen (Kante violett).

## 28. Morph-Ecken: Preset je Ecke und „Ecken behalten“

- [ ] 28.1 AF Poly, Pad-Modus Morph, Reiter „Morph-Ecken“. *Erwartet:* vier Karten wie auf dem Pad angeordnet (oben links/rechts oben, unten links/rechts unten), dazwischen ein kleines Pad, rechts „Ecken behalten“; nichts ragt aus der Modulationsleiste. Hell und Dunkel.
- [ ] 28.2 In der Ecke „Rechts unten“ auf das Feld klicken. *Erwartet:* Liste mit Kategorien links, Suche und Klängen rechts, oben „Aktuellen Klang übernehmen“. Einen Klang anklicken: er liegt sofort in der Ecke (Name und Kategorie im Feld); der Cursor steht im Suchfeld – tippen sucht, ↑ ↓ blättert, und jeder Klang klingt sofort (Pad in die Nähe der Ecke stellen).
- [ ] 28.3 Esc drücken. *Erwartet:* Liste zu, die Ecke hat wieder den Klang von vor dem Öffnen. Erneut öffnen, wählen, Enter (oder daneben klicken): Wahl bleibt. Ein Rückgängig nimmt die ganze Wahl-Serie zurück.
- [ ] 28.4 ‹ › an einer Ecke. *Erwartet:* blättert innerhalb der Kategorie des Klangs in der Ecke, am Ende wieder von vorn; bei leerer Ecke in der Kategorie des Hauptklangs. Der Hauptklang (Regler im Signalweg) bleibt unverändert.
- [ ] 28.5 Alle vier Ecken belegen, Pad bewegen. *Erwartet:* Anteile in den Karten (zusammen 100 %) und die Größe der Punkte im kleinen Pad folgen der Lage; solange eine Ecke leer ist „—“ und ein leerer Ring.
- [ ] 28.6 „Ecken behalten“ aus, ein anderes Preset laden (Seite „Klänge“, ‹ › im Kopf). *Erwartet:* Ecken weg, Statuszeile „Morph-Ecken ersetzt – Rückgängig holt sie zurück.“; Rückgängig bringt sie zurück.
- [ ] 28.7 „Ecken behalten“ an. *Erwartet:* Schloss am Reiter. Ein anderes Preset laden: Ecken, Pad-Modus und Pad-Lage bleiben, Statuszeile „Grundklang „…“ geladen – im Morph-Modus klingen die Ecken.“ Ein Preset mit eigenen Ecken laden: „Ecken behalten: Die Ecken von „…“ wurden nicht übernommen.“
- [ ] 28.8 Projekt speichern und neu laden. *Erwartet:* „Ecken behalten“ ist für diese Spur weiter an; andere Spuren unberührt.
- [ ] 28.9 Dasselbe in AF Wave, AF Mono, FM-Synth, AF Keys und AF Organ. *Erwartet:* gleiches Verhalten; bei AF Keys und AF Organ steht unter dem Namen die Kategorie bzw. – bei eigenen Klängen – die Beschreibung (Modell bzw. Registrierung).
- [ ] 28.10 Pad-Modus nicht Morph. *Erwartet:* Reiter gesperrt mit „Pad auf Morph stellen“ (wie bisher).

## 29. AF Sampler

Vorbereitung: einige eigene WAV/AIFF/FLAC-Samples (gerne mit Notennamen im Dateinamen, z. B. „Klavier_C3.wav“), ein SF2 und ein SFZ, zwei echte Songs (einer mit Gesang, einer mit klarem Schlagzeug, verschiedene Tempi und Tonarten), ein Rechner mit DirectX-12-Grafikkarte und einer ohne.

### Seite Sample, Art Zonen
- [ ] 29.1 Neue Spur mit AF Sampler, Instrument-Fenster öffnen. *Erwartet:* vier Ablageflächen (Auf eine Taste, Verteilt, Chromatisch, Nach Dateinamen), Kopf mit den Seiten Sample · Klang · Effekte · Klänge. Hell und Dunkel, 100 % und 150 % Skalierung.
- [ ] 29.2 Drei Samples verschiedener Tonhöhe auf „Verteilt“ ziehen. *Erwartet:* Grundtöne erkannt (Raster zeigt die Punkte auf den Tasten), Bereiche bis zur Mitte; jede Taste spielt in der richtigen Tonhöhe (mit dem Stimmgerät prüfen, Abweichung unter 10 Cent). Ein Rückgängig nimmt das ganze Ablegen zurück.
- [ ] 29.3 Dateien mit Notennamen auf „Nach Dateinamen“, Schichten (v40/v100 bzw. pp/ff). *Erwartet:* Zonen und Anschlagsschichten wie im Namen; leise und laut gespielt klingen die richtigen Schichten.
- [ ] 29.4 Zone wählen, Start, Ende und Schleife ziehen, „Schleife finden“. *Erwartet:* Wellenform folgt, Schleife ohne Knacken (mit Überblendung); Klick in das Raster spielt (oben laut, unten leise).
- [ ] 29.5 SF2 und SFZ laden (Klang-Menü oder Ziehen). *Erwartet:* Zonen nur zum Ansehen, Preset-Auswahl beim SF2; spielt wie vorher.

### Seite Sample, Art Chops und Stems
- [ ] 29.6 Song laden (Chops). *Erwartet:* Tempo, Eins und Tonart stimmen mit dem Song (bei beiden Songs prüfen); 16 Chops nach „Beste Stellen“ liegen auf Schlägen. Projekttempo ändern: Chops folgen dem Tempo ohne Tonhöhenänderung; Projekttonart ändern: Chops werden in die neue Tonart verschoben.
- [ ] 29.7 Zeitdehnung anhören (Song 92 → 120 BPM und 120 → 80 BPM). *Erwartet:* sauber, kein Flattern bei Gesang, Transienten des Schlagzeugs bleiben knackig.
- [ ] 29.8 Pads: tauschen (Ziehen), kopieren (Strg+Ziehen), leeren (Rechtsklick), Bank B. Raster 1/8, Zufall, von Hand (Klick in die Wellenform). *Erwartet:* wie beschrieben; Pads leuchten beim Spielen, auch über MIDI.
- [ ] 29.9 Einstellungen › KI-Modelle: HTDemucs laden. *Erwartet:* Lizenzhinweis, Fortschritt in MB, Prüfsumme geprüft; danach „bereit“. Abbrechen mittendrin lässt keine halben Dateien liegen.
- [ ] 29.10 „Stems trennen“ mit Grafikkarte und auf dem Rechner ohne (Prozessor). *Erwartet:* Fortschritt mit Restzeit, Wiedergabe läuft dabei ohne Aussetzer weiter, die Chops spielen schon während der Trennung. Ergebnis: Gesang, Melodie, Bass, Schlagzeug klar getrennt (gegen das Original anhören: Summe der Stems ≈ Song).
- [ ] 29.11 Stem-Schalter des Songs und je Chop, Umschalt+Klick (allein). „Weiter verwenden“ › Stem als Audiospur. *Erwartet:* nur die gewählten Stems klingen; neue Audiospur im Projekttempo an der Abspielposition.
- [ ] 29.12 Projekt speichern, Rechner neu starten, Projekt öffnen; Projektordner verschieben. *Erwartet:* Stems liegen im Projektordner und werden wiedergefunden; fehlen sie, meldet die Spur „Die Stems dieses Songs fehlen“, und der Song spielt.
- [ ] 29.13 Eigenes ONNX-Modell wählen (falsche Datei, richtige Datei). *Erwartet:* falsche Datei mit klarer Meldung abgelehnt; richtige trennt wie HTDemucs.

### Seiten Klang, Effekte, Klänge
- [ ] 29.14 Seite Klang: jedes Modul im Signalweg anklicken, Regler bewegen (Filter Tiefpass/Hochpass/Bandpass, Hüllkurve, Drive, Transponieren, Glide in Mono). *Erwartet:* sofort zu hören, Kurzinfo im Modul ändert sich, gesperrte Regler sind gedimmt; Einsteiger sieht weniger Regler.
- [ ] 29.15 Modulation: „+ Modulation“, LFO → Cutoff, Sync an (1/4). *Erwartet:* Filter bewegt sich im Songtempo; Mod-Rad → Tonhöhe wirkt am MIDI-Keyboard.
- [ ] 29.16 X/Y-Pad: vier Ecken mit verschiedenen Klängen übernehmen, Punkt ziehen und mit Pfeiltasten bewegen. *Erwartet:* Klang mischt sich stufenlos ohne Knacken; „Laden“ holt eine Ecke zurück (Morph aus).
- [ ] 29.17 Seite Effekte: Hall und Delay einsetzen, Umgehen. *Erwartet:* hörbar, Ausklang endet nicht abrupt beim Loslassen.
- [ ] 29.18 Seite Klänge: eigenen Klang speichern, anderes Projekt, laden. *Erwartet:* steht auch im Klang-Menü der Spur unter „Eigene“; die Samples werden gefunden.

### Werksklänge
- [ ] 29.19 Alle 18 Werksklänge nacheinander laden (‹ › im Kopf). *Erwartet:* Beim ersten Mal kurze Rechenzeit (höchstens wenige Sekunden je Klang), danach sofort (Zwischenspeicher unter %LOCALAPPDATA%\AF.MIXER\Sampler\Factory). Pegel ungefähr gleich laut, kein Knacken an Schleifen (Orgel, Streicher, Flächen lange halten).
- [ ] 29.20 Werksklang bearbeiten, „Zurücksetzen“ im Kopf. *Erwartet:* zurück zum Werksklang, Rückgängig holt die Änderung zurück.
- [ ] 29.21 Werks-Song „Soul-Song-Chops 86“: „Stems trennen“. *Erwartet:* der Song wird als WAV im Projektordner unter „Samples“ abgelegt und getrennt; die Chops bleiben, wo sie sind.
- [ ] 29.22 Zwischenspeicher löschen, Projekt mit Werksklang öffnen (auch auf einem anderen Rechner). *Erwartet:* klingt gleich, die Samples werden neu gerechnet.

### Leistung und Barrierefreiheit
- [ ] 29.23 64 Stimmen (Pedal, Akkorde, Flächen mit langer Release) mit Filter und Effekten. *Erwartet:* keine Aussetzer bei 256 Samples Puffer; Stimmenanzeige zeigt höchstens 64.
- [ ] 29.24 Nur Tastatur: Seiten, Module, Regler, Pad, Listen erreichbar; Bildschirmleser liest die Namen der Regler, Pads und Ecken.

## 30. AF Pads: Zerlegen und Klangkarte mit Pads

- [ ] 30.1 Seite Zerlegen, „Datei laden …“: einen WAV-, einen AIFF-, einen FLAC- und einen MP3-Loop laden. *Erwartet:* Wellenform mit Grenzen erscheint sofort, Name und Tempo stimmen. Eine kaputte Datei meldet „„…“ ließ sich nicht lesen.“ in der Statuszeile.
- [ ] 30.2 Eine SFZ und eine SF2 mit mehreren Presets laden. *Erwartet:* je Sample ein Stück mit Namen, „Preset“-Liste bei der SF2 (Wechsel lädt die Samples des Presets), Art und Tempo ausgeblendet. „Auf Pads legen“ füllt die freien Pads; die WAVs liegen im Klang-Ordner des Projekts.
- [ ] 30.3 Rechts stehen die 16 Pads der Bank. Eine Nummer unter der Wellenform auf ein Pad ziehen. *Erwartet:* Pad leuchtet beim Darüberziehen, nach dem Loslassen spielt es das Stück und ist gewählt; an der Nummer steht „→ A…“. Ein Rückgängig nimmt es zurück.
- [ ] 30.4 Ein Stück direkt aus der Wellenform ziehen (nicht nur klicken). *Erwartet:* wie 30.3; im Modus „Manuell“ setzt ein Klick ohne Ziehen weiter eine Grenze.
- [ ] 30.5 Bank wechseln (B), Stück ablegen, zurück auf die Seite Pads. *Erwartet:* dieselbe Bank ist gewählt; die Bank-Knöpfe auf allen Seiten zeigen dieselbe Wahl.
- [ ] 30.6 Nur Tastatur: Tab zu einer Nummer, Kontextmenü-Taste › „Auf gewähltes Pad legen“; Bildschirmleser liest „3, A6“.
- [ ] 30.7 Seite Klangkarte: Punkt auf ein Pad rechts ziehen; einen Punkt anklicken. *Erwartet:* Ziehen legt auf das Ziel-Pad, Klick auf das gewählte (hervorgehobene) Pad, der Name steht unter den Pads.
- [ ] 30.8 Seite Pads, „Laden …“ mit mehreren Dateien gemischter Formate und einer SF2. *Erwartet:* die Dateien verteilen sich ab dem gewählten Pad; die SF2 legt ihre Samples ab dem Pad; eine Textdatei wird gemeldet.

## 31. Aufnahme-Fenster für Audiospuren (Entwurf A)

### Fenster und Interface
- [ ] 31.1 Audiospur anlegen, Spur-Menü „Aufnahmequelle …“, Knopf „Quelle“ im Inspector und Strg+Umschalt+R. *Erwartet:* je Spur genau ein Fenster „Aufnahme – Spurname“ (ein zweiter Aufruf holt es nach vorn); Titelleiste 52 px mit Spur, „Stufe“ und „Scharf“, links „QUELLENART“ 208 px, Liste 420 px, rechts Einstellungen, unten die Pegelleiste 112 px – wie Entwurf A im hellen und dunklen Farbschema.
- [ ] 31.2 Spur ohne Eingang („Kein Eingang“ im Eingangsmenü) scharf schalten. *Erwartet:* Das Fenster öffnet sich von selbst und sagt „Wähle links eine Quelle …“.
- [ ] 31.3 Seite Eingänge: Interface-Kanal 1 wählen, dann das Paar 1 + 2, dann „Summe Mono“. Ins Mikrofon singen. *Erwartet:* Wahl wirkt sofort (Eingangsfeld im Inspector folgt), kleine Pegel je Kanal; großer Pegel zeigt links und rechts, Spitze bleibt stehen (rot nach Übersteuern, Klick setzt zurück); das Urteil wechselt zwischen „Etwas leise …“, „Gut: Die lauten Stellen liegen im Ziel.“ und „Übersteuert! …“. Strg+Z nimmt jeden Schritt zurück.
- [ ] 31.4 Verstärkung ziehen, Mithören „Aus“, „Beim Scharfschalten“, „Immer“. *Erwartet:* Ziehen ist ein Rückgängig-Schritt; „Immer“ lässt die Quelle auch ohne Scharfschalten hören.
- [ ] 31.5 „Probe 5 s“. *Erwartet:* fünf Sekunden Aufnahme mit Countdown, dann sofort Wiedergabe; kein Clip im Projekt; ein zweiter Klick bricht ab.
- [ ] 31.6 Stufe Einstieg, Standard, Experte. *Erwartet:* Einstieg nur Liste, Pegel, Probe und Hinweis; Standard dazu Kanal, Verstärkung, Mithören, Projekt-Rate; Experte dazu Phase, Rohsignal, Latenzausgleich, Puffer und Takt. Die Stufe gilt auch für die Instrument-Fenster (Bereich Editor).
- [ ] 31.7 Karte „Zuletzt auf dieser Spur“ nach einem Quellenwechsel anklicken. *Erwartet:* die vorige Quelle mit ihren Einstellungen ist zurück.

### Mikrofone und weitere Geräte
- [ ] 31.8 Webcam, USB-Mikrofon und Bluetooth-Headset anstecken, Seite Mikrofone. *Erwartet:* Webcam als „Webcam – Name“ mit Kamera-Symbol, Headset mit Symbol und Chip „Hinweis“ (Bluetooth), Format und Latenz rechts unter dem Namen; Line-Geräte stehen unter „Eingänge › Weitere Eingänge“; das Gerät des Interface-Eingangs steht nicht doppelt.
- [ ] 31.9 Zwei Audiospuren: Spur 1 Interface, Spur 2 Webcam; beide scharf, 2 Minuten aufnehmen. *Erwartet:* beide Takes liegen zeitgleich (Klatschen in beide Mikrofone: Abstand höchstens wenige Millisekunden), keine Aussetzer; Experte zeigt bei der Webcam „Puffer 45 ms · Takt …“.
- [ ] 31.10 USB-Mikrofon während der Wiedergabe abziehen und wieder anstecken. *Erwartet:* Zeile gedimmt „Nicht angeschlossen“, Spur „Quelle fehlt: …“, Hinweis mit ähnlicher Quelle; nach dem Anstecken läuft es von selbst weiter.
- [ ] 31.11 Windows-Einstellungen › Datenschutz › Mikrofon › „Desktop-Apps Zugriff …“ aus. *Erwartet:* Chip „Gesperrt“, Zustand „Gesperrt“ mit Erklärung, Knopf „Windows-Einstellung öffnen“ öffnet die richtige Seite; wieder ein: Quelle läuft.
- [ ] 31.12 Rohsignal (Experte) bei einem Gerät mit und ohne Unterstützung. *Erwartet:* ohne Unterstützung gesperrt mit „vom Treiber nicht angeboten“; mit Unterstützung keine Rauschunterdrückung mehr hörbar.

### Anwendungen
- [ ] 31.13 Browser mit Musik, Musik-Player, Videokonferenz öffnen; Seite Anwendungen. *Erwartet:* „Alles außer AF.MIXER“ (Empfohlen) und „Gesamte Windows-Wiedergabe“ oben, darunter die Programme mit Ton und kleinem Pegel; „nur mit Ton“ aus zeigt auch Programme ohne Ton; die Suche findet Fenstertitel.
- [ ] 31.14 Browser wählen, Spur scharf, aufnehmen; dabei die Lautstärke des Browsers im Windows-Lautstärkemixer auf 30 % ziehen. *Erwartet:* Hinweis „alle Tabs“, Mithören aus, Pegel und Aufnahme bleiben gleich laut; Stummschalten im Mixer → „Im Mixer stumm“ mit Erklärung.
- [ ] 31.15 „Alles außer AF.MIXER“ mit Mithören „Immer“. *Erwartet:* keine Rückkopplung; „Gesamte Windows-Wiedergabe“ mit Mithören zeigt die Warnung.
- [ ] 31.16 Streaming-Dienst mit Kopierschutz abspielen und aufnehmen. *Erwartet:* nach etwa zwei Sekunden Chip „Bleibt stumm“ und Erklärung; keine Umgehung.
- [ ] 31.17 Aufgenommenes Programm beenden und neu starten. *Erwartet:* „Quelle beendet: …“, nach dem Neustart nimmt die Spur wieder auf; Take mit Programmton liegt ohne Versatz um die Ausgabe-Latenz.

### Audio-CD
- [ ] 31.18 Audio-CD (mit und ohne CD-Text), DVD-Film und leeres Laufwerk. *Erwartet:* Laufwerke mit Modell; Audio-CD mit Titelzahl und Länge, „CD-Text fehlt“ wo nötig; Film-Disc „Nicht unterstützt“; CD einlegen/entnehmen aktualisiert die Liste von selbst.
- [ ] 31.19 Alle Titel einlesen (Ziel „Hintereinander“). *Erwartet:* Zustand je Titel, Fortschritt mit Geschwindigkeit und Restzeit, WAVs (44,1 kHz/16 Bit) im Ordner „Audio“; die Clips liegen lückenlos hintereinander ab der Abspielposition; Datei bitgleich zu einem bekannten Ripper (z. B. Prüfsumme der PCM-Daten mit gleichem Leseversatz).
- [ ] 31.20 Titel 2 anklicken, Bereich 1:00 bis 1:20, nur Titel 2 angekreuzt, einlesen. *Erwartet:* ein Clip von 20 Sekunden mit genau diesem Ausschnitt.
- [ ] 31.21 „Je Titel eine Spur“ und „Nur Ordner Audio“; Einlesen abbrechen. *Erwartet:* neue Audiospuren mit Titelnamen bzw. nur Dateien und Meldung; abgebrochene Titel „abgebrochen“, keine halbe Datei.
- [ ] 31.22 Verkratzte CD einlesen. *Erwartet:* Zustand „n unsicher“ bei den betroffenen Titeln, Einlesen läuft weiter.
- [ ] 31.23 „In Echtzeit“: Titel 3 ab 0:30 wählen, Spur scharf, Aufnahme starten, nach 15 s stoppen. *Erwartet:* Pegel zeigt vorher „Der Titel beginnt mit der Aufnahme.“; der Clip beginnt an der Abspielposition mit der Stelle 0:30, hörbar beim Mithören, ohne Aussetzer.

### Barrierefreiheit
- [ ] 31.24 Nur Tastatur: Tab durch Titelleiste, Quellenart, Liste, Einstellungen, Pegelleiste; Leertaste startet die Wiedergabe; Strg+W schließt; F1 öffnet den Artikel „Aufnehmen“. Bildschirmleser liest Quellen, Chips, Stufen und Knöpfe.

## 32. Anpassungen: Supertips, Statuszeile, neue Spuren, Ansichten

- [ ] 32.1 Maus langsam über alle Knöpfe der Titelzeile, des Transports, der Ansichtsleiste und der Statuszeile führen. *Erwartet:* Jedes Element zeigt nach etwa einer halben Sekunde seinen eigenen Supertip (Titel, Kürzel, Erklärung); beim Weiterziehen zum Nachbarn wechselt er sofort (ohne neue Wartezeit), es bleibt nie ein alter Tipp stehen, und der Tipp verdeckt den nächsten Knopf nicht für die Maus.
- [ ] 32.2 In einer Gruppe (Taktart-Segmente in den Projekt-Einstellungen, Farbschema-Kacheln, Modi der Automation, Regler eines Effekts) über die einzelnen Elemente fahren. *Erwartet:* Jedes Element zeigt seinen eigenen Titel („3/4“, „Dunkel“, „Touch“, „Mix“); die Erklärung nennt die Gruppe. Nie erscheint stattdessen der Tipp des umgebenden Rahmens.
- [ ] 32.3 Über Beschriftungen und leere Flächen einer Gruppe fahren. *Erwartet:* Der Tipp der Gruppe; über Bildlaufleisten kein Tipp.
- [ ] 32.4 Gesperrte Knöpfe (z. B. „Rückgängig“ ohne Schritt). *Erwartet:* Tipp mit Hinweis „Gerade nicht verfügbar.“
- [ ] 32.5 Klicken, Mausrad, Taste, Ziehen eines Reglers. *Erwartet:* Der Tipp schließt sofort und kommt erst beim nächsten Element wieder.
- [ ] 32.6 Kontextmenüs (Clip, Abschnitt, Spurkopf, Pad) und Menüs der Titelzeile. *Erwartet:* Einträge zeigen ihren Tipp rechts daneben; Trennlinien keinen.
- [ ] 32.7 Sprache wechseln, dann Tipps ansehen; Einstellungen › Hinweise: „Tooltips zeigen“ und „Erklärungen in Tooltips zeigen“ aus/ein. *Erwartet:* Text in der neuen Sprache; aus = keine Tipps bzw. nur Titel und Kürzel.
- [ ] 32.8 Inspektor: an der Trennlinie rechts davon ziehen, AF.MIXER neu starten. *Erwartet:* Breite zwischen 200 und 520 px, bleibt erhalten; Inspektor aus- und einblenden behält sie.
- [ ] 32.9 Ansichtsleiste und Details der Spur. *Erwartet:* kein Reiter „Gerätekette“ oben und kein Reiter „Routing“ unten (auch nicht in der Symbolleiste links); Strg+4 zeigt die Gerätekette unten, Alt+6 die Ansicht „Routing“. Reiter „Automation“ unten zeigt nur die im Arrangement oder Mixer gewählte Spur; Spur wechseln → Inhalt wechselt mit.
- [ ] 32.10 Browser › Loops: Tonart im Kopf wechseln (und rückgängig machen). *Erwartet:* „Passt zu …“ zeigt sofort die neue Tonart; eingeschaltet zeigt die Liste nur passende Loops (Schlagzeug immer).
- [ ] 32.11 Rechtsklick auf einen Clip → „Schleife über Clip“, auf einen Abschnitt im Lineal → „Schleife über Abschnitt“. *Erwartet:* Schleife genau über Clip bzw. Abschnitt, eingeschaltet.
- [ ] 32.12 „+ Spur“: Instrument, Plugin-Instrument, Audiospur. *Erwartet:* Instrument-Fenster bzw. Plugin-Oberfläche bzw. Fenster „Aufnahme“ öffnen sich sofort, die neue Spur ist gewählt.
- [ ] 32.13 Statuszeile rechts: Ausgabegerät anklicken, anderes Gerät wählen; Kopfhörer an- und abstecken und erneut öffnen. *Erwartet:* Liste mit „Standardgerät von Windows“ und allen Geräten, Häkchen beim aktuellen; Wechsel sofort hörbar und gespeichert; die Liste ist beim Öffnen aktuell.
- [ ] 32.14 Browser › Klänge: „Break-Chops 130“ und „Soul-Song-Chops 86“ vorhören. *Erwartet:* Der Song erklingt (die Chops der Reihe nach).

## 33. Pad-Modus, Mischen in AF Pads, Choke-Gruppen

- [ ] 33.1 AF Mono, AF Poly, AF Wave, FM-Synth, AF Keys, AF Organ: Leiste unten. *Erwartet:* Reiter „Pad-Ziele“ mit nur X, Y, Z; daneben „Pad-Modus“ mit Pad-Modus und Zurückfedern, im Experten-Modus die Physik.
- [ ] 33.2 Physik aus und ein (Experte). *Erwartet:* Auswahlen, „Anstoßen“ und Regler immer sichtbar, ausgegraut und gesperrt, solange die Physik aus ist; die Regler in zwei Zeilen.
- [ ] 33.3 AF Pads › Mischen, Fenster schmal und breit ziehen. *Erwartet:* Pads fließen von links oben nach rechts unten, senkrechter Bildlauf, kein waagerechter; rechts das Feld „Busse und Summe“ mit eigenem Bildlauf.
- [ ] 33.4 AF Pads: Kick in Choke-Gruppe C1 (zu den Hi-Hats) legen, Muster mit Kick und Hi-Hat auf denselben Schritten abspielen; danach offene Hi-Hat und geschlossene im Wechsel. *Erwartet:* Kick und Hi-Hat klingen beide; die geschlossene schneidet die offene ab.

## 34. In Chops zerlegen

- [ ] 34.1 Rechtsklick auf einen Audio-Clip (Song, mindestens 30 s). *Erwartet:* Eintrag „In Chops zerlegen …“ (bei MIDI-Clips nicht).
- [ ] 34.2 Eintrag wählen. *Erwartet:* Dialog „In Chops zerlegen“ mit Gesang, Melodie, Bass, Drums (alle angehakt); ohne Haken ist OK gesperrt mit Hinweis; Abbrechen ändert nichts.
- [ ] 34.3 Melodie und Drums wählen, OK (Modell noch nicht geladen). *Erwartet:* Auswahl des Modells wie im AF Sampler; danach Fortschritt in der Statuszeile; am Ende zwei Audiospuren direkt unter der Spur des Clips („… – Melodie“, „… – Drums“) mit Clips genau unter dem Original; Wiedergabe: zusammen mit stummgeschaltetem Original klingt es wie das Original ohne Gesang und Bass.
- [ ] 34.4 Denselben Clip noch einmal mit Gesang zerlegen. *Erwartet:* sofort eine Spur (vorhandene Stems werden wiederverwendet).
- [ ] 34.5 Strg+Z. *Erwartet:* Die zuletzt angelegten Chop-Spuren verschwinden in einem Schritt.

## 35. Clip-Darstellung (Kopfleiste und gefüllte Wellenform)

- [ ] 35.1 Projekt mit Audio- und MIDI-Spuren in verschiedenen Farben öffnen. *Erwartet:* Jeder Clip hat oben eine deckende Leiste in Spurfarbe mit gut lesbarem Namen (auf hellen Farben dunkle, auf dunklen helle Schrift); darunter eine helle Fläche.
- [ ] 35.2 Audio-Clip mit Gesang oder Song ansehen. *Erwartet:* gefüllte Wellenform: helle Spitzen, darin dunklerer Pegelkern; laute und leise Stellen klar unterscheidbar; Blenden als Linien.
- [ ] 35.3 MIDI-Clip mit unterschiedlich lauten Noten. *Erwartet:* leise Noten blass, laute satt; rechts in der Leiste der Tonumfang („C4–C5“), bei schmalen Clips ausgeblendet.
- [ ] 35.4 Clip auswählen, verschieben, Länge ändern; helles und dunkles Design. *Erwartet:* Auswahlrahmen sichtbar, Bedienung unverändert, in beiden Designs gut lesbar.

## 36. Clip-Griffe

- [ ] 36.1 Maus über einen Clip bewegen bzw. Clip wählen. *Erwartet:* links und rechts je ein schmaler Griff; Mauszeiger über den Rändern ↔.
- [ ] 36.2 Linken Griff eines Audio-Clips nach rechts ziehen. *Erwartet:* Anfang rückt nach rechts, Ende bleibt, Wellenform bleibt an ihrer Stelle im Song (vorderer Teil fehlt); Wiedergabe passt dazu.
- [ ] 36.3 Wieder nach links ziehen, über den Anfang der Aufnahme hinaus. *Erwartet:* stoppt am Anfang der Aufnahme.
- [ ] 36.4 Linken Griff eines MIDI-Clips nach rechts und zurück ziehen. *Erwartet:* Noten bleiben an ihrer Stelle im Song; zurückgezogen sind abgeschnittene Noten wieder da. Strg+Z macht das Ziehen in einem Schritt rückgängig; Esc während des Ziehens bricht ab.

## 37. Clip als Loop speichern

- [ ] 37.1 Rechtsklick auf einen MIDI-Clip einer Synth-Spur mit Hall (eingeschaltet) → „Als Loop speichern …“. *Erwartet:* Dialog „Als Loop speichern“ mit dem Clipnamen als Vorschlag; Abbrechen speichert nichts.
- [ ] 37.2 Namen eingeben, OK. *Erwartet:* Statuszeile „Loop … wird gerechnet …“, dann „… in der Loop-Bibliothek gespeichert“; im Loop-Browser (Kategorie „Eigene Loops“) erscheint „Name - <Tempo> BPM - <Tonart>“ mit passendem Tempo und Tonart.
- [ ] 37.3 Loop vorhören bzw. in eine Audiospur ziehen. *Erwartet:* klingt wie der Clip mit Hall; nahtlos, der Hall des Endes klingt am Anfang weiter.
- [ ] 37.4 Hall ausschalten, erneut speichern. *Erwartet:* trocken; gleicher Name bekommt „(2)“.
- [ ] 37.5 Audio-Clip und Drum-Clip als Loop speichern. *Erwartet:* Audio klingt wie im Clip ohne Spureffekte; Drum-Loop ohne Tonart im Namen. Ordner „Loops“ steht in den Einstellungen unter eigenen Loop-Ordnern.

## 38. Einstieg: Solo, Aufnahme, einfacher Mix

- [ ] 38.1 Einstieg, Spurkopf. *Erwartet:* M, S und R nebeneinander; S schaltet die Spur solo.
- [ ] 38.2 Audiospur wählen (kein R), Aufnahme drücken, singen, Stopp. *Erwartet:* Aufnahme landet in der gewählten Spur; R ist währenddessen an.
- [ ] 38.3 R auf Spur A, dann R auf Spur B. *Erwartet:* A geht aus, B ist gewählt. Danach Spur C wählen: R von B geht aus; Aufnahme nimmt auf C auf.
- [ ] 38.4 Instrumentspur wählen, Aufnahme, auf dem MIDI-Keyboard spielen. *Erwartet:* Noten landen in der gewählten Spur.
- [ ] 38.5 Einfacher Mix unten. *Erwartet:* senkrechte Fader mit Pegel je Spur und Master; Trennlinie darüber ziehen ändert die Höhe, die Fader werden mitlänger; nach Neustart bleibt die Höhe; Standard-Dock behält seine eigene Höhe.

## 39. AF Pads: Lautstärke zerlegter Stücke

- [ ] 39.1 AF Pads → Zerlegen, Loop laden, ein Stück vorhören, dann auf ein Becken- oder Hi-Hat-Pad rechts ziehen und anspielen. *Erwartet:* etwa so laut wie beim Vorhören (voller Anschlag).
- [ ] 39.2 „Auf Pads legen“ mit Muster, Muster abspielen und mit dem Loop als Audio-Clip vergleichen. *Erwartet:* gleiche Lautstärke.

## 40. AF Pads: Grenzen ziehen

- [ ] 40.1 Zerlegen, Art „Raster“. Maus über eine orange Grenze. *Erwartet:* Mauszeiger ↔, oben ein kleiner Griff.
- [ ] 40.2 Grenze ziehen und loslassen. *Erwartet:* Grenze an der neuen Stelle, Art steht jetzt auf „Manuell“, Raster-Einstellungen ausgeblendet, übrige Grenzen unverändert, Nummern stimmen.
- [ ] 40.3 Grenze über die nächste hinaus ziehen. *Erwartet:* bleibt kurz davor stehen.
- [ ] 40.4 In der Mitte eines Stücks ziehen. *Erwartet:* Stück lässt sich wie bisher auf ein Pad ziehen. Klick auf eine Grenze ohne Ziehen entfernt sie.

## 41. Beispiel „Neonküste“

- [ ] 41.1 Startseite bzw. Menü Beispiele. *Erwartet:* „Neonküste – TV-Thema der 80er“ mit Beschreibung; öffnet ein Projekt mit Abschnitten Intro, Thema A/B, Solo, Schluss.
- [ ] 41.2 Abspielen. *Erwartet:* treibender Sechzehntel-Bass, harte Gated Snare, Brass-Stabs im Thema B, Sync-Lead mit Echo, Tom-Fahrt vor dem letzten Thema B; keine Übersteuerung.

## 42. Beispiel „Drehmoment“

- [ ] 42.1 Startseite bzw. Menü Beispiele. *Erwartet:* „Drehmoment – Hi-NRG der 80er“ mit Beschreibung; Abschnitte Intro, Strophe, Vor-Refrain, Refrain, Breakdown, Schluss.
- [ ] 42.2 Abspielen. *Erwartet:* Kick auf jedem Viertel, galoppierender Oktavbass, Orchester-Hits; letzter Refrain einen Ganzton höher; keine Übersteuerung.

## 43. Beispiel „Glasfassade“

- [ ] 43.1 Startseite bzw. Menü Beispiele. *Erwartet:* „Glasfassade – Synth-Instrumental der 80er“; fünf Spuren.
- [ ] 43.2 Abspielen. *Erwartet:* Lead kurz und abgehackt, Marimba antwortet in den Pausen und spielt die Bridge allein; jedes Instrument klar zu hören; keine Übersteuerung.

## 44. Beispiel „Sperrstunde“

- [ ] 44.1 Startseite bzw. Menü Beispiele. *Erwartet:* „Sperrstunde – Nacht-Pop der 80er“ mit Beschreibung.
- [ ] 44.2 Abspielen. *Erwartet:* Clavinet-Riff und Achtelbass in der Strophe, im Refrain Chor-Rufe in Vierteln mit Antworten des Leads; keine Übersteuerung.

## 45. Beispiel „Maschinenhalle“

- [ ] 45.1 Startseite bzw. Menü Beispiele. *Erwartet:* „Maschinenhalle – Industrial-Shuffle“; Tempo 64 BPM, Clips mit Swing 67 %.
- [ ] 45.2 Abspielen. *Erwartet:* stampfender Shuffle (gefühlt 128), Riff, Bass, Sequenz und Lead klar einzeln zu hören; Breakdown mit Drone; keine Übersteuerung.

## 46. Eigene Loops löschen

- [ ] 46.1 Browser → Loops, einen eigenen Loop wählen. *Erwartet:* in der Karte oben zusätzlich „Löschen …“ (bei mitgelieferten Loops nicht).
- [ ] 46.2 „Löschen …“, Rückfrage mit Nein, dann mit Ja. *Erwartet:* Nein ändert nichts; Ja entfernt den Loop aus der Liste und die Datei aus dem Ordner; Statuszeile meldet es.
- [ ] 46.3 Loop in eine Spur ziehen, dann löschen. *Erwartet:* Hinweis, dass er im Projekt verwendet wird; nichts gelöscht.

## 47. Clip-Launcher-Knöpfe, Solo im Spurkopf

- [ ] 47.1 Experte, Clip-Launcher mit belegten und leeren Slots. *Erwartet:* belegte Knöpfe ganz in Spurfarbe und plastisch wie die leeren; Schrift gut lesbar (helles und dunkles Design).
- [ ] 47.2 Slot starten. *Erwartet:* helle Abspiel-Linie am unteren Rand über die ganze Breite, läuft mit.
- [ ] 47.3 Spurkopf: S auf Spur A, dann S auf Spur B. *Erwartet:* A geht aus. Mit Strg+Klick auf A: beide solo. Im Mixer bleibt Solo wie bisher (mehrere möglich).

## 48. AF Pads: Pads beim Mischen, Synth-Regler

- [ ] 48.1 AF Pads → Mischen. *Erwartet:* rechts die 16 Pads der Bank wie bei Pads und Zerlegen; Pad anspielen, Regler eines Kanalzugs ändern, wieder anspielen: Änderung hörbar.
- [ ] 48.2 Pads → Ebenen → Synth: „Abklingen“, „Stimmung“ und „Ton“ mit der Maus hoch und runter ziehen. *Erwartet:* Regler folgt der Maus ohne Verzögerung; kurz nach dem Loslassen aktualisiert sich die Wellenform; der nächste Schlag klingt mit dem neuen Wert.
- [ ] 48.3 Datei-Ebene: „Dehnen“ ziehen. *Erwartet:* ebenso flüssig.

## 49. Klangkarte: Zoom und Verschieben

- [ ] 49.1 AF Pads → Klangkarte: Zoom-Regler nach rechts bzw. Mausrad über der Karte. *Erwartet:* Karte vergrößert sich (Mausrad: um den Mauszeiger), Punkte rücken auseinander, bleiben gleich groß.
- [ ] 49.2 Vergrößert auf freier Fläche drücken und ziehen. *Erwartet:* Ausschnitt verschiebt sich, nicht über den Kartenrand hinaus.
- [ ] 49.3 Auf einem Punkt drücken und auf ein Pad ziehen; Klick auf einen Punkt; Überstreichen. *Erwartet:* wie bisher (ablegen, aufs gewählte Pad legen, anspielen).
- [ ] 49.4 „Ganze Karte“. *Erwartet:* wieder alles sichtbar.

## 50. Mixer: Ausgangs-Analyse

- [ ] 50.1 Mixer (Dock und Vollbild). *Erwartet:* ganz rechts neben dem Master das Feld „Ausgang“ mit Auswahl der Ansicht und Messwert-Zeile.
- [ ] 50.2 Song abspielen, nacheinander alle sechs Ansichten wählen. *Erwartet:* Spektrum (Kurve mit Spitzenlinie, Raster 100/1k/10k), Terzbänder (Balken mit Spitzenstrich), Spektrogramm (läuft von rechts nach links), Oszilloskop (L oben, R unten, ruhiges Bild), Stereobild (Punktwolke, Korrelations-Balken; Mono-Signal = senkrechte Linie, Korrelation +1), Lautheit-Verlauf (Linie über 30 s, gestrichelte Ziel-Linie).
- [ ] 50.3 Knopf ≋. *Erwartet:* Feld klappt auf die Kopfzeile ein und wieder aus; Ansicht und Zustand bleiben nach Neustart.
- [ ] 50.4 Helles und dunkles Design, schmale Dock-Höhe. *Erwartet:* lesbar, nichts abgeschnitten; flüssige Wiedergabe (kein Ruckeln der Pegel).

## 51. Regler in Gruppen

- [ ] 51.1 AF Pads → Pads → Ebenen → Synth: „Abklingen“ in einem Zug langsam von ganz unten nach ganz oben ziehen. *Erwartet:* Regler folgt der Maus über den ganzen Weg, bis die Maustaste losgelassen wird; ebenso „Stimmung“, „Ton“ und die Regler der Gruppe „Ebene“.
- [ ] 51.2 AF Wave → Oszillator: Regler in den Gruppen (Welle, Warp, Unison, Tonhöhe) ziehen. *Erwartet:* ebenso.
- [ ] 51.3 AF Keys (Spielweise: Split-Punkt, Balance) und AF Sampler (Klang-Module): Regler ziehen. *Erwartet:* ebenso.

## 52. Plugins: Bedienung im Plugin-Fenster

- [ ] 52.1 VST3-Instrument mit vielen Parametern laden, Plugin-Fenster öffnen, einen Regler dort einige Sekunden hin und her ziehen (Wiedergabe läuft). *Erwartet:* AF.MIXER bleibt flüssig bedienbar (Pegel laufen, Fenster reagieren); der bewegte Parameter erscheint als Regler auf der Karte und folgt.
- [ ] 52.2 Im Plugin ein XY-Feld oder mehrere Regler abwechselnd bewegen. *Erwartet:* die Regler erscheinen einmal auf der Karte und bleiben an ihrem Platz (kein Flackern/Umsortieren).
- [ ] 52.3 Im Plugin ein Preset wechseln. *Erwartet:* kein Hänger; angeheftete Regler zeigen die neuen Werte; es entsteht keine Reglerflut.
- [ ] 52.4 Dasselbe mit einem Effekt-Plugin. Strg+Z nach einer Reglerbewegung im Plugin. *Erwartet:* Wert springt zurück (ein Schritt je Regler).

## 53. WASAPI geteilt mit kleinem Puffer

- [ ] Einstellungen > Audio, Treiber WASAPI, „Exklusiv“ aus: In der Pufferliste steht oben ein Eintrag „… (kleinster Windows-Puffer)“, wenn der Treiber das unterstützt; sonst erklärt der Hinweis darunter, warum nicht.
- [ ] Den kleinen Puffer wählen: Wiedergabe läuft, andere Programme (Browser, Mediaplayer) bleiben gleichzeitig hörbar, die angezeigte Latenz ist spürbar kleiner als vorher.
- [ ] Abtastrate des Projekts weicht von der in Windows eingestellten ab: Der kleine Puffer wird nicht angeboten, der Hinweis nennt die Abtastrate des Geräts.
- [ ] Mit Aufnahmeeingang (Mikrofon) und kleinem Puffer: Mithören ist deutlich direkter.

## 54. ASIO: Treiberfenster

- [ ] 54.1 ASIO läuft, Wiedergabe an. Einstellungen > Audio > Treiberfenster öffnen und dort die Puffergröße ändern. *Erwartet:* kein Absturz; die Ausgabe startet nach kurzer Pause neu und die Statuszeile zeigt die neue Puffergröße – oder es erscheint die Meldung „ASIO-Treiber“ mit dem Grund und AF.MIXER spielt über WASAPI weiter.
- [ ] 54.2 Dasselbe mit der Abtastrate im Treiberfenster.
- [ ] 54.3 WASAPI läuft; in den Audio-Einstellungen ASIO und einen Treiber wählen (noch nicht übernehmen), Treiberfenster öffnen, Wert ändern, Fenster offen lassen, dann OK. *Erwartet:* kein Absturz.
- [ ] 54.4 Interface ausschalten/abziehen, AF.MIXER mit gespeicherter ASIO-Einstellung starten. *Erwartet:* Meldung mit Grund, Wiedergabe über das Standardgerät von Windows; nach Neustart mit eingeschaltetem Interface läuft wieder ASIO.
- [ ] 54.5 Treiber von einem anderen Programm belegt, Treiberfenster öffnen. *Erwartet:* Hinweis unter der Pufferliste statt Fehlerfenster.

## 55. Tremolo / Auto-Pan

- [ ] 55.1 Effekt „Tremolo / Auto-Pan“ über „+“ in die Kette einer Spur legen, Wiedergabe. *Erwartet:* die Lautstärke pulsiert in Achteln; laut auf dem Schlag.
- [ ] 55.2 Presets durchhören: Klassisches Tremolo, Auto-Pan 1/4, Langsames Wandern, Zerhacker 1/16, Trance-Gate 1/8, Harmonisches Schimmern. *Erwartet:* Auto-Pan wandert ohne Lautstärkeloch in der Mitte; Zerhacker knackt nicht; „Harmonisch“ schimmert, statt nur lauter/leiser zu werden.
- [ ] 55.3 Takt auf „Frei (Hz)“, Tempo drehen. *Erwartet:* Geschwindigkeit folgt dem Regler, unabhängig vom Songtempo.
- [ ] 55.4 Bild auf der Karte: linken Punkt ziehen (Tiefe), oberen Punkt zur Seite ziehen (Stereo). *Erwartet:* Kurven und Regler folgen; beim Abspielen läuft der Strich mit.
- [ ] 55.5 Anzeige kleiner Frequenzen bei Chorus/Phaser (z. B. Tempo 0,3 Hz). *Erwartet:* „0,3 Hz“ statt „0 Hz“.

## 56. Audio-Diagnose

- [ ] 56.1 Einstellungen > Audio: Karte „Audio-Diagnose“ mit Auslastung (Mittel, höchste, Puffer), Aussetzern, verspäteten Weckrufen, Speicherbereinigung; beim Abspielen eines größeren Projekts zusätzlich „Teuerste Spuren“.
- [ ] 56.2 „Zähler zurücksetzen“: Aussetzer, Weckrufe, Höchstwerte und Speicherbereinigung beginnen bei 0.
- [ ] 56.3 Messung für die folgenden Optimierungen: Projekt 2 Minuten abspielen, dabei Fenster wechseln und ein anderes Programm starten; Werte notieren (höchste Auslastung, verspätete Weckrufe, größte Verspätung, Pausen).

## 57. Speicherbereinigung

- [ ] 57.1 Messung aus 56.3 wiederholen. *Erwartet:* „große“ Läufe bleiben selten, die Summe der Pausen wächst langsamer; keine neuen Knackser.
- [ ] 57.2 Programm eine Stunde offen lassen, Projekte wechseln. *Erwartet:* Speicherverbrauch im Task-Manager bleibt im üblichen Rahmen (der neue Modus räumt große Bereiche seltener auf).

## 58. Worker-Threads als „Pro Audio“

- [ ] 58.1 Messung aus 56.3 mit einem Projekt mit vielen Spuren wiederholen, dabei ein anderes Programm rechnen lassen (z. B. Video umwandeln). *Erwartet:* weniger Aussetzer und niedrigere „höchste“ Auslastung als vorher.
- [ ] 58.2 Während der Wiedergabe exportieren oder eine Spur einfrieren. *Erwartet:* Wiedergabe bleibt sauber; der Export dauert bei laufender Wiedergabe etwas länger als im Stillstand.

## 59. Energiesparen

- [ ] 59.1 Notebook im Akkubetrieb, Wiedergabe läuft, AF.MIXER minimieren oder ein anderes Fenster in den Vordergrund holen. *Erwartet:* keine neuen Aussetzer oder verspäteten Weckrufe (Audio-Diagnose); im Task-Manager trägt AF.Mixer kein Blatt-Symbol (Effizienzmodus).
- [ ] 59.2 Energieoption „Ruhezustand nach 1 Minute“, langes Stück abspielen. *Erwartet:* der Rechner bleibt wach, solange die Wiedergabe läuft; nach dem Anhalten gilt wieder die Einstellung von Windows.
- [ ] 59.3 Diagnoseprotokoll enthält nach dem Start die Zeile „audio: process power throttling disabled“.

## 60. Abhörschutz

- [ ] 60.1 Einstellungen > Audio: Schalter „Lautsprecher und Ohren schützen“ ist an. Normales Projekt abspielen. *Erwartet:* kein hörbarer Unterschied zu vorher; Audio-Diagnose zeigt „Spitzen abgefangen 0×“.
- [ ] 60.2 Limiter im Master entfernen, Master-Regler auf +12 dB (leise abhören!). *Erwartet:* Pegelanzeige zeigt weiter Übersteuerung, der Klang verzerrt deutlich weniger als ohne Schutz; Zähler „Spitzen abgefangen“ steigt.
- [ ] 60.3 Schalter aus, dasselbe. *Erwartet:* hartes Übersteuern wie bisher; Diagnose zeigt „Abhörschutz: aus“.
- [ ] 60.4 Export des übersteuernden Projekts mit und ohne Schalter. *Erwartet:* identische Dateien.

## 61. Design „Atelier“ – Farben und Formen

- [ ] 61.1 Programmstart mit vorhandenen Einstellungen: Akzentfarbe ist Bernstein; dunkles Thema mit warmen, fast schwarzen Flächen, helles Thema mit Papierweiß auf warmem Grau.
- [ ] 61.2 Einstellungen > Darstellung: Bernstein steht als erste Akzentfarbe; eine andere Farbe wählen und neu starten – die Wahl bleibt.
- [ ] 61.3 Schrift auf dem Hauptknopf, auf Wiedergabe und auf Solo ist bei Bernstein dunkel und gut lesbar; bei Blau weiß.
- [ ] 61.4 Kürzel auf Spurfarben (Initialen, Clip-Starter, Aufnahme scharf) sind dunkel und in beiden Themen lesbar.
- [ ] 61.5 Ecken von Knöpfen, Feldern, Karten und Dialogen sind nur leicht gerundet (2 bis 7 px).

## 62. Design „Atelier“ – Pegelanzeigen

- [ ] 62.1 Alle Pegelanzeigen sind LED-Ketten (Segmente mit Lücke, grün, oben gelb, ganz oben rot; dunkle Segmente bleiben sichtbar): Spurkopf (Einstieg, Standard, Experte), Inspektor (Spur und Eingang), Mixer unten (Spuren, Gruppen, Rückwege, Summe), einfacher Mix im Einstieg, Vollbild-Mixer, Aufnahme-Fenster (Zeilen und großer Pegel mit gehaltener Spitze).
- [ ] 62.2 Senkrechte Ketten leuchten von unten nach oben, waagerechte von links nach rechts.
- [ ] 62.3 Lautheit im Vollbild-Mixer: LED-Kette in der Akzentfarbe. Auslastung je Kern in der Kopfleiste (Experte): kleine senkrechte Ketten, ab 70 % gelb.
- [ ] 62.4 Fortschrittsbalken sehen überall gleich aus (Export, Master-Assistent, Latenzmessung, Stem-Trennung, Modell-Download, Ersteinrichtung) – keine grünen Windows-Balken mehr; der wandernde Balken bei „läuft …“ ebenfalls im Design.

## 63. Design „Atelier“ – Inseln und Displays

- [ ] 63.1 Hauptfenster: Kopfzeile, Symbolleiste, Inspektor, Arrangement, Dock (bzw. einfacher Mix), Browser/Coach/Verlauf sind einzelne Flächen mit leicht gerundeten Ecken und rund 5 px Abstand auf dunklerem Grund; Titelzeile, Ansichtsleiste und Fußzeile liegen auf dem Grund.
- [ ] 63.2 Die Abstände zwischen Inspektor, Mitte, Dock und Browser lassen sich weiterhin mit der Maus ziehen (der Zeiger wechselt über dem Abstand).
- [ ] 63.3 Vollbildansichten (Mixer, Editor, Automation, Routing, Einstellungen) und das Bildschirm-Keyboard sind ebenfalls Inseln.
- [ ] 63.4 Transport-Anzeige (Position, Zeit, Länge, Tempo, Taktart, Tonart): dunkel mit Bernstein-Schrift – im dunklen und im hellen Thema. Die Menüs für Tempo, Taktart und Tonart erscheinen im Thema (im hellen Thema hell).
- [ ] 63.5 Im hellen Thema sind dunkel: Effektbilder in der Geräte-Kette, Ausgangs-Analyse, Wellenbilder und Kurven der Instrumente (Poly, Mono, Wave, FM, Keys, Orgel, Pads), Klangkarte und Wellenform in AF Pads, Wellenform im AF Sampler, Klangbalance im Master-Assistenten, Vorschau im Verlauf.
- [ ] 63.6 Bekannt hell geblieben (bitte melden, wenn es stört): FM-Hüllkurve zum Ziehen, Leslie-Bild, Überlappungs-Spektrum im Mix-Check, Song-Wellenform der Stem-Trennung.

## 64. Design „Atelier“ – Menüs und Zieh-Elemente

- [ ] 64.1 Rechtsklick auf ein Pad in AF Pads (Pad-Menü, Layer-Menü, Slice-Menü) und auf ein Pad im AF Sampler: Menü im Design der Anwendung, mit Untermenüs und Trennlinien.
- [ ] 64.2 Rechtsklick in ein Textfeld (Suche im Browser, Spurname, Projektname, Werte in der Automation, Felder in AF Pads): Menü mit Ausschneiden, Kopieren, Einfügen, Alles auswählen im Design der Anwendung; die Befehle wirken.
- [ ] 64.3 Schalter in AF Pads (Umgehen, Muster anlegen, Slices abschneiden, eigener Ausgang) und im Auswahl-Dialog sehen aus wie alle anderen Schalter; die Auswahl des Standard-Modells in den Einstellungen wie alle anderen Auswahlpunkte.
- [ ] 64.4 Ziehen einer Modulation (Ring an einem Modulator auf einen Regler): Ziele, Zähler und Etikett im neuen Design, Schrift auf Violett dunkel und lesbar.
- [ ] 64.5 Ziehen von Dateien auf Arrangement, Geräte-Kette (Plugin-Ablage), AF Sampler (Ablageflächen) und AF Pads; Umordnen von Effekten; freie Anordnung im Instrumenten-Editor: Markierungen in den Farben des Themas, Ecken leicht gerundet.
- [ ] 64.6 Bitte melden: jedes Menü, Feld oder Element, das noch im Windows-Standard erscheint.

## 65. Design „Atelier“ – Clips und Regler

- [ ] 65.1 Clips im Arrangement: Kopfleiste in Spurfarbe mit leichtem Verlauf, oben eine feine Lichtkante, Ecken nur leicht gerundet; Name dunkel auf hellen Spurfarben.
- [ ] 65.2 Drehregler: Kappe hebt sich mit weichem Schatten vom Grund ab; Ring und Zeiger in der Akzentfarbe.
- [ ] 65.3 Blöcke in Piano-Roll, Schlagzeug-Raster, Abschnitte und Tempo-Spur mit den kleineren Rundungen.
- [ ] 65.4 Gesamteindruck in beiden Themen prüfen: Hauptfenster, alle Vollbildansichten, alle sieben Instrumenten-Editoren, Aufnahme-Fenster, Export, Master-Assistent, Einstellungen, Startseite, Ersteinrichtung, Hilfe. Bitte jede Stelle melden, die nicht zum neuen Design passt.

## 66. Klangbeispiele im Instrument-Fenster

- [ ] 66.1 Instrument-Fenster öffnen (FM-Synth): Im Kopf stehen zwischen „Zurücksetzen“ und der Anzeige rechts drei Knöpfe – Akkorde, Glocken, Bass.
- [ ] 66.2 Klick auf einen Knopf: das Beispiel spielt in Schleife (rund 15 Sekunden), der Knopf ist in der Akzentfarbe, das Zeichen wechselt von ▶ zu ■, unten läuft der Balken wie im Clip-Starter. Der Song muss nicht laufen.
- [ ] 66.3 Noch ein Klick hält an (Töne klingen aus). Klick auf ein anderes Beispiel ersetzt das laufende.
- [ ] 66.4 Während ein Beispiel läuft, Regler drehen und Preset wechseln: die Änderung ist sofort zu hören; das Beispiel läuft weiter.
- [ ] 66.5 Jedes Instrument hat eigene Beispiele: AF Keys (Ballade, Groove, Läufe), AF Organ (Choral, Groove, Solo), AF Mono (Bass, Lead, Sequenz), AF Poly und AF Wave (Fläche, Arpeggio, Stabs), FM (Akkorde, Glocken, Bass), AF Pads (Rock, Funk, Elektro), AF Sampler und Plugins (Akkorde, Melodie, Tonumfang).
- [ ] 66.6 Fenster schließen, während ein Beispiel läuft: es hält an.
- [ ] 66.7 Super-Tipp auf einem Knopf nennt, was das Beispiel zeigt.

## 67. Clips von Spur zu Spur ziehen

- [ ] 67.1 Noten-Clip mit der Maus auf eine andere Instrument-Spur ziehen: Beim Verlassen der eigenen Spur bleibt der Clip an seinem Platz; alle Instrument-Spuren sind leicht in der Akzentfarbe getönt, die Spur unter der Maus ist kräftig umrandet und zeigt den Clip gestrichelt an der Zielstelle (am Raster). Loslassen verschiebt ihn dorthin.
- [ ] 67.2 Dabei sind Audiospuren abgedunkelt und schraffiert; über ihnen zeigt der Mauszeiger das Verbotszeichen. Loslassen dort: nichts geschieht.
- [ ] 67.3 Dasselbe mit einem Audio-Clip: Audiospuren nehmen ihn auf, Instrument-Spuren nicht; der Clip klingt auf der Zielspur.
- [ ] 67.4 Strg beim Ziehen: die Vorschau zeigt „+“ vor dem Namen, der Clip wird kopiert. Strg lässt sich während des Ziehens drücken und loslassen – die Anzeige wechselt sofort. Mit Strg in der eigenen Spur entsteht eine Kopie an der neuen Stelle.
- [ ] 67.5 Rückgängig nach dem Verschieben auf eine andere Spur stellt in einem Schritt beide Spuren wieder her.
- [ ] 67.6 Esc während des Ziehens bricht ab. Waagerechtes Verschieben in der eigenen Spur, Länge ziehen und Anfang ziehen arbeiten wie bisher.
- [ ] 67.7 Senkrecht ziehen ohne seitliche Bewegung beginnt das Ziehen ebenfalls.

## 68. Loop-Bibliothek

- [ ] 68.1 Browser → Loops: Die Liste zeigt deutlich mehr Loops; neue Kategorien „Orgel“ und „Sequenzen“ erscheinen als Chips und filtern.
- [ ] 68.2 Unter jedem mitgelieferten Loop steht Musikrichtung und Instrument, z. B. „House · AF Pads · 1 Takt · 120 BPM“.
- [ ] 68.3 Suche nach einer Musikrichtung („Jazz“, „Techno“, „Reggae“) und nach einem Instrument („AF Wave“, „AF Organ“) zeigt die passenden Loops.
- [ ] 68.4 Vorhören quer durch die Kategorien: jeder Loop klingt, läuft nahtlos im Kreis und folgt Tempo und Tonart des Projekts (Dur und Moll ausprobieren).
- [ ] 68.5 Hörprobe Swing: „Swing auf dem Ride“, „Walking Bass“, „Blues-Shuffle“ klingen geschwungen, nicht eckig.
- [ ] 68.6 Loops der bisherigen Bibliothek (z. B. „Four on the Floor“, „Lead-Hook“) sind weiter vorhanden; ältere Projekte mit eingefügten Loops laden wie zuvor.
- [ ] 68.7 Loop per Ziehen und per Doppelklick ins Arrangement einfügen arbeitet wie bisher.

## 69. Tiefe wie im Entwurf

- [ ] 69.1 Hauptfenster, dunkles und helles Design: Kopfzeile, Leiste links, Arrangement, Dock, Inspektor, Browser und die Vollbildansichten stehen als Flächen auf dem Grund – weicher Schatten nach unten, feine helle Kante oben, nach unten leicht dunkler.
- [ ] 69.2 Kanalzüge im Mixer, Geräte-Karten im Dock, Karten in den Einstellungen und im Browser, Abschnitte der Instrument-Fenster: Verlauf, Lichtkante oben, Schatten. Text darin ist so scharf wie zuvor.
- [ ] 69.3 Knöpfe mit eigener Fläche (Exportieren, Abbrechen, Transport, M/S/R, Clip-Starter) werfen einen kleinen Schatten; beim Drücken verschwindet er.
- [ ] 69.4 Segment-Leisten (Reiter im Dock, Einsteiger/Standard/Experte, Seiten der Instrumente): die Leiste ist eine dunklere Mulde, das gewählte Segment liegt als helle Kappe mit Schatten darin.
- [ ] 69.5 Textfelder, Suchfelder, Auswahlfelder und Auswahllisten sind eingelassen (dunklere Mulde, Schatten von oben); Text und Fokusrahmen sind gut lesbar.
- [ ] 69.6 Spurkopf im Einstieg: die Spur-Kachel ist ein leicht gerundetes Quadrat in der Spurfarbe mit Verlauf und Schatten.
- [ ] 69.7 Nichts ist verschoben oder abgeschnitten: Kopfzeile, Dock-Reiter und Segment-Leisten haben ihre Höhe behalten (Leisten sind 2 px höher – fällt das irgendwo auf?).
- [ ] 69.8 Ein- und Ausblenden von Inspektor, Browser, Coach, Verlauf, virtuellem Keyboard und Wechsel zwischen den Ansichten arbeitet wie bisher (kein leerer Rahmen bleibt stehen).
- [ ] 69.9 Flüssigkeit: Wiedergabe mit laufenden Pegelanzeigen ruckelt nicht mehr als zuvor.

## 70. Neue Kanalzüge im Mixer und in der Detailansicht

- [ ] 70.1 Mixer (große Ansicht), dunkel und hell: Kanalzüge wie im Entwurf – Kopf mit Klangname, Abschnitte EINGANG, EFFEKTE, SENDS, PAN, AUSGANG mit gravierten Trennlinien, M/S, Fader, zwei Anzeigefelder, Namensschild in Spurfarbe unten.
- [ ] 70.2 Fader: eingelassene Mulde, Skalenstriche beidseits des Schlitzes (lang und kurz), Zahlen links (+6, 0, 6, 12 … ∞), 0-dB-Marke kräftig mit zwei Kerben in der Akzentfarbe. Kappe mit Griffrillen, Schatten und Mittellinie in der Spurfarbe; der Schlitz unter der Kappe leuchtet in der Spurfarbe.
- [ ] 70.3 Kappe ziehen: sie folgt der Maus, um 0 dB feiner als weiter unten; mit Umschalt sehr fein. Beim Ziehen hat die Kappe einen Rahmen in der Akzentfarbe, rechts daneben steht der Wert in einer kleinen dunklen Blase.
- [ ] 70.4 Klick in die Bahn über/unter der Kappe: 3 dB lauter/leiser. Doppelklick: 0 dB. Tastatur: Pfeile 0,5 dB, Bild auf/ab 3 dB, Pos1/Ende.
- [ ] 70.5 Der Fader folgt der Automation und Rückgängig wie bisher; ein Mackie-Controller bewegt ihn wie bisher.
- [ ] 70.6 Pegelfenster: dunkel (auch im hellen Design), zwei LED-Ketten, Zahlen 0/6/12/24/36/48 rechts; grün bis −12, gelb bis 0, darüber rot. Ein Segment hält die Spitze etwa 1,5 s.
- [ ] 70.7 Spitzenpegel-Feld rechts neben der Lautstärke zeigt die höchste Spitze seit dem Zurücksetzen. Spur übersteuern: Zahl wird rot, das oberste Segment im Pegelfenster leuchtet rot und bleibt an. Klick auf die Zahl setzt beides zurück.
- [ ] 70.8 Effekt-Steckplätze: eingelassenes Feld, je Effekt eine Zeile mit Lämpchen (grün = an), Klick schaltet um, „+ Effekte“ öffnet die Geräte-Kette. Bei vielen Effekten erscheint wie bisher die Sammelzeile.
- [ ] 70.9 Gruppe, Return, VCA und Summe im selben Aufbau; die Summe zeigt die Lautheit in einem Display (Wert, LED-Zeile, Ziel, True Peak) und hat breitere LED-Ketten.
- [ ] 70.10 Fenster in der Höhe ziehen: die Fader werden länger (bis 320 px) und kürzer (bis 160 px); nichts ist abgeschnitten, auch bei kleinem Fenster.
- [ ] 70.11 Detailansicht (Dock → Mixer): schmale Kanalzüge mit kleinem Pan-Regler, Sends, M/S, kurzem Fader mit Pegelfenster, Lautstärke-Feld und Namensschild. Passt das in die Standardhöhe des Docks?
- [ ] 70.12 Gewählte Spur: Rahmen in der Akzentfarbe, wärmere Fläche. Klick auf einen Kanalzug wählt die Spur wie bisher.
- [ ] 70.13 Kontexthilfe (F1) auf Fader, Pegelfenster und Spitzenpegel zeigt die neuen Texte.

## 71. Korrekturen nach Bildschirmfotos (helles Design)

- [ ] 71.1 Knöpfe im hellen Design: M/S/R, Schleife/Metronom/MIDI, Zum Anfang/Stopp/Aufnahme, „Clip-Launcher“, „Effekte“, „Mastern …“, „Als A merken“ sehen gleich aus – Verlauf von Weiß nach hellem Grau, feine Kontur, kleiner weicher Schatten. Keiner ist mehr grau gefüllt.
- [ ] 71.2 Eingeschaltet: Stumm gelb, Solo/Wiedergabe in Akzentfarbe, Umschalter in hellem Akzent – jeweils eingesunken.
- [ ] 71.3 Inseln und Karten: der Schatten ist weich und läuft über einige Pixel aus – keine dunkle Linie mehr um die Flächen. Inseln sind oben einen Hauch heller.
- [ ] 71.4 Kanalzüge ohne graue Kontur; die gewählte Spur hat einen feinen Rahmen in der Akzentfarbe (nichts springt beim Wählen).
- [ ] 71.5 Skala am Fader zeigt „0“ (nicht „−0“); die Zahlen im Pegelfenster stehen ohne Strich davor.
- [ ] 71.6 Mixer im Vollbild mit Geräte-Kette darunter: Effekt-Steckplätze und Send-Namen sind sichtbar, nichts ist abgeschnitten. Fläche größer ziehen: erst mehr Steckplätze, dann erscheint „Eingang“, der Fader wird länger.
- [ ] 71.7 Detailansicht: Kanalzüge 104 px breit, Namen und Send-Namen sind lesbar. Bei niedrigem Dock nur Pan, M/S, Fader, Anzeige, Namensschild (wie im Entwurf); bei höherem Dock kommen Sends und Effekt-Steckplätze dazu und der Fader wird länger.
- [ ] 71.8 Der Kanalzug „Master“ ist in beiden Ansichten genauso hoch wie die anderen.

## 72. Trenner zwischen den Bereichen

- [ ] 72.1 Arrangement: die Detailansicht (Mixer, Geräte-Kette, Automation) lässt sich an ihrer Oberkante wieder in der Höhe ziehen – über die ganze Breite, der Mauszeiger wechselt dort zum Doppelpfeil.
- [ ] 72.2 Ebenso ziehbar: Inspektor links, Browser/Coach/Verlauf rechts, im Mixer-Vollbild die Geräte-Kette unter den Kanalzügen.
- [ ] 72.3 Die Schatten der Flächen sind unverändert zu sehen.

## 73. Effekt-Feld und Fader-Mulde

- [ ] 73.1 Detailansicht: das Effekt-Feld hat oben 6 px Abstand zur Farbleiste des Kanalzugs (wie seitlich).
- [ ] 73.2 Fader-Mulde, helles und dunkles Design: keine helle Linie mehr am unteren Rand. Die Mulde hat ringsum eine dunkle Kante (oben kräftiger) und oben innen einen weichen Schatten.

## 74. Akzentfarbe überall

- [ ] 74.1 Einstellungen → Akzentfarbe auf Blau, Violett, Grün usw. stellen: die Laufzeitanzeige in der Kopfzeile (Takt, Zeit, Länge, BPM, Takt, Tonart) wechselt sofort mit – Ziffern hell in der Akzentfarbe, Beschriftungen gedämpft.
- [ ] 74.2 Ebenso alle dunklen Displays: Anzeigefelder der Kanalzüge (Lautstärke, Spitze, Pan, Lautheit), Displays der Instrument- und Effekt-Fenster, Wert-Blase am Fader.
- [ ] 74.3 Gewählter Kanalzug im Mixer: die Fläche ist in der gewählten Akzentfarbe getönt (nicht mehr bernsteinfarben).
- [ ] 74.4 Zurück auf Bernstein: alles sieht aus wie zuvor.
- [ ] 74.5 Helles und dunkles Design, jeweils mit zwei Akzentfarben durchsehen: Bleibt irgendwo noch Orange stehen? (Gewollt orange/gelb bleiben: Spurfarben, Warnungen, der gelbe Bereich der Pegelanzeigen, „Stumm“, die Tempo-Kurve, das Programm-Logo.)

## 75. MIDI-Effekte: Humanizer, Groove, Strumming, Displays

- [ ] 75.1 Geräte-Kette einer MIDI-Spur: Reihenfolge MIDI-Effekte → Humanizer → Groove → Arpeggiator → Instrument; alle vier Karten haben oben ein dunkles Display.
- [ ] 75.2 Humanizer einschalten, Clip abspielen: es klingt lockerer; „Zeit“ höher = unsauberer, „Anschlag“ höher = lebendiger. Im Display erscheint jeder gespielte Ton als Punkt, der neueste hell.
- [ ] 75.3 Groove einschalten, Vorlage „Achtel-Swing“, Stärke 100 %: gerade Achtel swingen. „Backbeat“: 2 und 4 lauter. Im Display läuft beim Abspielen das leuchtende Sechzehntel durch den Takt; die Balken rücken mit der Stärke.
- [ ] 75.4 Groove bei angehaltener Wiedergabe und Live-Spiel: verschiebt nichts (kein Raster) – wie in der Hilfe beschrieben.
- [ ] 75.5 MIDI-Effekte: Akkord „Dur“, Strumming 40 ms: ein Ton wird zum angeschlagenen Akkord (aufwärts/abwärts/abwechselnd hörbar verschieden). Ein Akkord aus einem Clip wird ebenfalls angeschlagen.
- [ ] 75.6 Display der MIDI-Effekte: Klaviatur zeigt ohne Spiel das Beispiel ab C4; beim Spielen leuchten die klingenden Töne. Anschlagkurve folgt den Reglern, der Punkt zeigt den letzten Anschlag. Rechts unten staffeln sich die Balken mit dem Strumming.
- [ ] 75.7 Arpeggiator: Display zeigt das Muster als Treppe (Beispiel C-Dur); Akkord halten: das echte Muster, der laufende Schritt leuchtet. Modus, Oktaven und Tonlänge ändern das Bild sofort.
- [ ] 75.8 Töne bleiben nie hängen: Humanizer/Groove/Strumming während gehaltener Töne ein- und ausschalten, Wiedergabe stoppen, Spur wechseln.
- [ ] 75.9 Rückgängig/Wiederholen für jede Einstellung; Speichern und Laden erhält alles; ältere Projekte klingen unverändert.
- [ ] 75.10 Export und vorausberechnete Spuren enthalten Humanizer, Groove und Strumming (Einstellung ändern → Spur wird neu vorausberechnet).
- [ ] 75.11 Hall und Faltungshall: beim Abspielen zeigt links ein heller Balken den Eingangspegel, die gestrichelte Linie den Ausgang.
- [ ] 75.12 Helles Design: alle neuen Displays bleiben dunkel; F1 auf Karten, Reglern und Displays zeigt die neuen Hilfetexte.

## 76. Zusammengeklappte Effekte

- [ ] 76.1 Geräte-Kette: ein ausgeschalteter Effekt ist eine schmale Karte – oben der Schalter, darunter der Name hochkant. Gilt für Audio-Effekte, MIDI-Effekte, Humanizer, Groove, Arpeggiator und Modulatoren.
- [ ] 76.2 Schalter in der schmalen Karte einschalten: die Karte klappt auf, alle Einstellungen sind wie zuvor. Ausschalten klappt sie wieder zu.
- [ ] 76.3 Neue Spur: MIDI-Effekte, Humanizer, Groove und Arpeggiator sind zunächst aus und damit schmal – die Kette ist deutlich kürzer.
- [ ] 76.4 Zusammengeklappter Audio-Effekt: am Namen ziehen ordnet ihn um; ✕ entfernt ihn; Ablegen eines Effekts darauf funktioniert.
- [ ] 76.5 Rückgängig nach dem Ein-/Ausschalten klappt die Karte entsprechend zu/auf.
- [ ] 76.6 Ausgeschaltete Effekte sind nicht mehr abgedunkelt; Schalter und Name sind in beiden Designs gut lesbar. F1 auf der schmalen Karte erklärt den Zustand.

## 77. Spuren per Ziehen umordnen

- [ ] 77.1 Arrangement: Spurkopf an einer freien Stelle greifen und nach oben/unten ziehen. Die gezogene Zeile wird blass, ein Schild mit Farbstreifen und Namen folgt dem Mauszeiger, eine Linie in der Akzentfarbe (mit Punkt links und weichem Schein) zeigt die Ablagestelle zwischen den Zeilen.
- [ ] 77.2 Loslassen: die Spur steht an der neuen Stelle, bleibt gewählt, Clips und Einstellungen sind unverändert; in der Statuszeile steht „… verschoben“. Rückgängig stellt die alte Reihenfolge her.
- [ ] 77.3 Ein einfacher Klick auf den Spurkopf wählt weiterhin nur die Spur; Knöpfe (M/S/R), Regler, Klang-Auswahl und das Namensfeld im Spurkopf arbeiten wie bisher und starten kein Ziehen.
- [ ] 77.4 Mit Gruppenbus: Spur auf die Bus-Zeile ziehen – die Zeile leuchtet mit Rahmen in der Akzentfarbe, das Schild zeigt „→ Busname“. Nach dem Ablegen steht die Spur eingerückt als erste im Bus, im Mixer zeigt ihr Ausgang den Bus.
- [ ] 77.5 Spur zwischen zwei Spuren eines Busses ziehen: sie läuft danach in diesen Bus. Aus dem Bus heraus hinter eine Spur außerhalb: das Schild zeigt „→ Master“ (bzw. den Bus der Nachbarn), danach läuft sie dorthin.
- [ ] 77.6 Oberes Drittel der Bus-Zeile: Linie über dem Bus – die Spur landet vor dem ganzen Bus. Zugeklappter Bus, unteres Drittel: Linie darunter – sie landet hinter allen Spuren des Busses.
- [ ] 77.7 Unter die letzte Zeile ziehen: Linie am Ende der Liste; die Spur wird letzte und läuft in die Summe.
- [ ] 77.8 Stellen, an denen sich nichts ändern würde (direkt neben der eigenen Zeile), zeigen keine Linie und den „Verboten“-Zeiger; Loslassen dort ändert nichts.
- [ ] 77.9 Viele Spuren: am oberen/unteren Rand rollt die Liste beim Ziehen mit. Esc bricht ab.
- [ ] 77.10 Mixer (groß und Detailansicht): Kanalzug am Namensschild oder Kopf greifen und seitlich ziehen – blasser Kanalzug, Schild am Zeiger, senkrechter Balken zwischen den Kanalzügen. Fader, Regler, M/S und Auswahlfelder starten kein Ziehen. Nach dem Ablegen ist nur die Reihenfolge anders; der Ausgang bleibt.
- [ ] 77.11 Rechtsklick auf den Spurkopf: „Spur nach oben“ / „Spur nach unten“ (am Rand ausgegraut).
- [ ] 77.12 Während der Wiedergabe umordnen: läuft weiter (kurze Unterbrechung wie bei anderen Struktur-Änderungen ist zu erwarten).
- [ ] 77.13 Geräte-Kette: zusammengeklappte Effekte sind so breit wie der Schalter plus 10 px je Seite.

## 78. Schieberegler wie im Entwurf

- [ ] 78.1 Dunkles Design, z. B. Geräte-Kette → MIDI-Effekte → „Strumming“: flache dunkle Rille (6 px, runde Enden), links vom Knopf in der Akzentfarbe gefüllt, runder dunkler Knopf mit hellem Rand oben und weichem Schatten darunter. Keine eckige Kappe mit Griffrillen mehr.
- [ ] 78.2 Helles Design: Rille in warmem Grau, Knopf hell (weiß nach hellgrau) mit weichem Schatten.
- [ ] 78.3 Akzentfarbe wechseln: die Füllung folgt sofort.
- [ ] 78.4 Zeiger über dem Knopf: er wird etwas heller; beim Ziehen noch etwas mehr. Gesperrte Schieberegler sind blass.
- [ ] 78.5 Alle waagerechten Schieberegler sehen gleich aus (Einstellungen, Inspector, Geräte-Kette, Klang-Editor, Dialoge). Der Schatten des Knopfs wird nirgends abgeschnitten; Zeilenhöhen und Abstände sind unverändert.
- [ ] 78.6 Bedienung unverändert: Ziehen, Klick in die Rille springt dorthin, Pfeiltasten, Tab-Rahmen.

## 79. Schalter wie im Entwurf

- [ ] 79.1 Dunkles Design, z. B. Einstellungen oder Geräte-Kette: Schalter aus = dunkle eingelassene Rille mit runden Enden, runder dunkler Knopf links, der oben und unten über die Rille ragt, mit weichem Schatten.
- [ ] 79.2 Schalter ein = Rille in der Akzentfarbe, Knopf rechts. Der Knopf bleibt dunkel (nicht weiß).
- [ ] 79.3 Akzentfarbe wechseln: alle eingeschalteten Schalter folgen sofort.
- [ ] 79.4 Helles Design: Rille warmgrau, Knopf hell (weiß nach hellgrau) mit Schatten; ein = Akzentfarbe.
- [ ] 79.5 Gesperrte Schalter sind blass. Mit Tab angesteuert: feiner Rahmen in der Akzentfarbe um den Schalter.
- [ ] 79.6 Geräte-Kette: zusammengeklappte Effekte sind unverändert breit, der Schalter sitzt mittig; der Schatten des Knopfs wird nicht abgeschnitten.
- [ ] 79.7 Aufnahmefenster: der kleine Schalter „nur mit Ton“ sieht genauso aus, nur kleiner.

## 80. Zusammengeklappte Effekte: Breite, Name, Symbol

- [ ] 80.1 Geräte-Kette, Effekt ausschalten: die Karte ist jetzt wirklich schmal – Schalter plus 10 px je Seite (56 px), nicht mehr rund 170–200 px. Gilt für MIDI-Effekte, Humanizer, Groove, Arpeggiator, Modulatoren und Audio-Effekte, auch in der Experten-Ansicht.
- [ ] 80.2 Der Name steht senkrecht und ist von unten nach oben zu lesen (Kopf nach links neigen).
- [ ] 80.3 Unten auf der Karte sitzt ein kleines dunkles Feld mit einem Symbol des Effekts (z. B. Kompressor: Kennlinie mit Knick; Hall: Bögen; Delay: kleiner werdende Balken; Arpeggiator: Treppe). Ein Teil des Symbols hat die Akzentfarbe und folgt ihr beim Wechsel. Das Feld bleibt auch im hellen Design dunkel.
- [ ] 80.4 Jeder Audio-Effekt hat ein eigenes Symbol (EQ, Kompressor, Limiter, Gate, De-Esser, Multiband, Sättigung, Filter, Pumpen, Hall, Faltungshall, Delay, Chorus, Phaser, Tremolo, Stimmgerät, Build-up).
- [ ] 80.5 Audio-Effekt zusammengeklappt: „✕“ sitzt über dem Symbol; der Name ist weiterhin der Griff zum Umsortieren.
- [ ] 80.6 Einschalten klappt die Karte wie bisher auf; die aufgeklappte Karte ist unverändert breit.
- [ ] 80.7 Niedrige Detailansicht: Schalter, Name und Symbol überdecken sich nicht störend (ein sehr langer Name wird unten abgeschnitten).

## 81. Überblendung überlappender Audio-Clips

- [ ] 81.1 Audiospur mit zwei Audio-Clips; den zweiten so ziehen, dass er im ersten beginnt und über dessen Ende hinausreicht. Die Überlappung ist abgedunkelt, darüber zwei Kurven: weiß fällt (früherer Clip blendet aus), in Akzentfarbe steigt (späterer blendet ein). Beim Ziehen des Clips wandert die Anzeige mit.
- [ ] 81.2 Direkt unter der Kopfleiste sitzen zwei runde Griffe (links weiß = Beginn der Blende, rechts Akzentfarbe = Ende) und – wenn die Blende breit genug ist – dazwischen ein dunkler runder Knopf mit kleiner Kurve. Unter dem Zeiger werden sie etwas größer; Zeiger ↔ über den Griffen, Hand über dem Knopf.
- [ ] 81.3 Linken Griff nach rechts ziehen: die Blende beginnt später; davor verläuft Weiß oben (nur der frühere Clip spielt) und die Akzentlinie unten. Rechten Griff nach links: die Blende endet früher; danach spielt nur der spätere Clip. Feine senkrechte Linien markieren die Grenzen. Die Griffe lassen sich nicht aus der Überlappung und nicht übereinander ziehen.
- [ ] 81.4 Anhören: innerhalb der Überlappung ist vor der Blende nur der frühere, nach ihr nur der spätere Clip zu hören; in der Blende geht es ohne Knacken und ohne Lautstärkeloch über.
- [ ] 81.5 Klick auf den Knopf wechselt den Verlauf: gleiche Leistung → S-Kurve → linear → gleiche Leistung. Die Kurven im Bild und im Knopf ändern ihre Form; man hört den Unterschied (linear: leichte Senke in der Mitte).
- [ ] 81.6 Doppelklick auf einen Griff: die Blende nutzt wieder die ganze Überlappung, Verlauf gleiche Leistung.
- [ ] 81.7 Rechtsklick auf Griff oder Knopf: Menü mit den drei Verläufen (aktueller mit Häkchen) und „Ganze Überlappung nutzen“. Rechtsklick auf einen der beiden Clips: Untermenü „Überblendung am Anfang“ bzw. „Überblendung am Ende“ mit denselben Einträgen.
- [ ] 81.8 Jede Änderung ist ein Rückgängig-Schritt („Überblendung ändern“); Esc beim Ziehen bricht ab.
- [ ] 81.9 Clips unterhalb des Streifens mit den Griffen lassen sich wie bisher greifen: verschieben, am Rand kürzen, Doppelklick öffnet.
- [ ] 81.10 Clip auseinanderziehen (keine Überlappung mehr): Anzeige und Griffe verschwinden; wieder überlappen: die gewählte Einstellung des späteren Clips gilt wieder, begrenzt auf die neue Überlappung.
- [ ] 81.11 Projekt speichern und laden: Fenster und Verlauf bleiben. Altes Projekt mit überlappenden Clips klingt wie bisher (ganze Überlappung, gleiche Leistung).
- [ ] 81.12 Export (Mixdown) enthält die Überblendung so, wie sie eingestellt ist.
- [ ] 81.13 MIDI-Clips: keine Überblendung (unverändert). Ein Audio-Clip, der ganz in einem anderen liegt, wird nur gemischt (unverändert).

## 82. Browser: Favoriten für Loops und Plugins

- [ ] 82.1 Browser → Loops: jede Zeile hat ganz rechts einen Stern (wie bei den Klängen). Klick füllt ihn; erneuter Klick leert ihn.
- [ ] 82.2 Über der Liste steht nach „Alle“ der Chip „Favoriten“. Gewählt zeigt die Liste nur markierte Loops; Suche und „Passt zu …“ wirken zusätzlich.
- [ ] 82.3 In der Favoriten-Ansicht einen Stern abwählen: der Loop verschwindet sofort aus der Liste.
- [ ] 82.4 Eigene Loops (aus Loop-Ordnern) lassen sich ebenso markieren.
- [ ] 82.5 Browser → Plugins: Stern in jeder Zeile; Filter-Chips „Alle · Favoriten · Effekte · Instrumente“. „Favoriten“ zeigt nur markierte Plugins.
- [ ] 82.6 Programm beenden und neu starten: die Favoriten sind noch da. Nach „Neue Plugins suchen“ ebenfalls.
- [ ] 82.7 Stern anklicken fügt nichts ein und startet kein Vorhören; Doppelklick auf die Zeile, „+“, Vorhören und Ziehen arbeiten wie bisher.
- [ ] 82.8 Klänge: Favoriten unverändert.

## 83. AF Saw, Schritt 1: Klangkern

Der Editor folgt im nächsten Schritt; bis dahin zeigt das Instrumentfenster die Schnellregler.

- [ ] 83.1 Neue Spur: das Instrument heißt jetzt „AF Saw“ (statt „Supersaw (EDM)“). Die vier Klänge Trance-Lead, Riesige Fläche, Supersaw-Pluck und Big-Room-Stab sind da und klingen wie bisher (gleicher Charakter, gleiche Lautstärke; in hohen Lagen etwas sauberer).
- [ ] 83.2 Altes Projekt mit Supersaw-Spur öffnen: lädt ohne Meldung, klingt wie zuvor; Automation auf Verstimmung, Mischung, Breite, Sub, Cutoff, Resonanz, Filter-Hüllkurve und Lautstärke läuft weiter.
- [ ] 83.3 Instrument-Karte der Spur: Schnellregler Verstimmung, Weite, Helligkeit, Einsatz, Rhythmus, Raum (weitere über „mehr“). Helligkeit auf/zu ist deutlich zu hören; Raum nach rechts bringt Hall.
- [ ] 83.4 Beispielprojekte und Loops, die den Supersaw nutzen (z. B. EDM-Beispiel, Loops „Riesen-Fläche“, „Trance-Pluck“), spielen wie bisher.
- [ ] 83.5 Viele Stimmen (Akkorde mit Haltepedal): keine Knackser beim Stimmenklau, keine Aussetzer; CPU-Anzeige bleibt ruhig.

## 84. AF Saw, Schritt 2: Editor

- [ ] 84.1 AF-Saw-Spur, Instrumentfenster öffnen (Standard): Kopf mit Seiten „Klang · Effekte · Klänge“, daneben „Güte: Sparsam | Hoch“ und die Stimmenanzeige. Aufbau wie AF Poly: Signalweg oben, Detailfeld und Pad, Modulationsleiste unten.
- [ ] 84.2 Signalweg: zehn Felder – Stapel A, Stapel B, Sub · Rauschen, Filter, Filter-HK, Verstärker, Gate, Pumpen, Stimmen, Ausgang – jedes mit kleinem Bild und zwei Reglern. Klick wählt das Feld (Rahmen in Akzentfarbe) und zeigt seine Regler im Detailfeld.
- [ ] 84.3 Stapel A: das Bild zeigt je Welle einen Strich mit Kopf; die mittlere ist hervorgehoben. „Verstimmung“ zieht die Striche auseinander, „Mischung“ ändert die Höhe der seitlichen, „Stimmen“ ihre Zahl (1–9). Alles hörbar.
- [ ] 84.4 Detailfeld Stapel: zehn Plätze in zwei Reihen – Welle, Stimmen, Verstimmung, Mischung, Breite / Pegel, Kennlinie, Tonlage, Fein, Phase. Welle „Puls“: am letzten Platz steht statt „Phase“ die „Pulsbreite“.
- [ ] 84.5 Stapel B: Pegel aufdrehen, Tonlage +12 – ein zweiter Stapel eine Oktave höher kommt dazu.
- [ ] 84.6 Gate wählen: im Detailfeld stehen statt des Bilds 16 Balken mit Zählzeiten 1–4. Klick auf einen Balken schaltet den Schritt an/aus (das Gate schaltet sich dabei ein), Ziehen nach oben/unten stellt den Pegel, Ziehen zur Seite malt mehrere Schritte. Pfeiltasten und Leertaste gehen auch.
- [ ] 84.7 Gate: „Muster“ bietet Aus, Eigenes und fertige Rhythmen (Achtel, Offbeat, Trance 1–3, Galopp, Synkope, Stotter, Welle). „Aus“ sperrt die übrigen Regler (mit „Gate einschalten“), die Schritte bleiben. Akkord halten: der Klang wird im Takt zerhackt; beim Abspielen leuchtet der laufende Schritt im Detailfeld und im kleinen Bild.
- [ ] 84.8 Gate: Tiefe, Glättung, Länge, Swing, Stereo, „Wirkt auf“ (Lautstärke/Filter/Beides) und Tempo ändern hörbar, was sie versprechen. Wiedergabe mitten im Takt starten: das Gate sitzt auf dem Raster des Lieds.
- [ ] 84.9 Pumpen: einschalten, Tiefe und Form – der Klang duckt sich auf jeden Schlag; das Bild zeigt den Verlauf.
- [ ] 84.10 Filter: Filterart Tiefpass 24/12 dB, Bandpass, Hochpass – Bild und Klang folgen. Filter-HK und Verstärker zeigen ihre Hüllkurven.
- [ ] 84.11 Modulationsleiste: Reiter LFO 1, LFO 2, Mod-Hüllkurve, Makros, Spielhilfen, Matrix, Pad, Pad-Modus, Morph-Ecken. LFO 1 auf „Verstimmung“ ziehen: violetter Ring am Regler, violetter Punkt am Feld „Stapel A“, Eintrag unter „Bewegt von“.
- [ ] 84.12 Pad: X verstimmt, Y öffnet das Filter (Werksklänge). Morph-Ecken wie bei AF Poly.
- [ ] 84.13 Seite Effekte: Chorus, Delay, Hall, Mono-Bass; ausgeschaltete Effekte sperren ihre Regler mit Lösung.
- [ ] 84.14 Seite Klänge: Browser mit den Werksklängen in Gruppen; eigenen Klang speichern (landet unter Presets\\Saw), wieder laden; darunter Stimmenzahl und Güte.
- [ ] 84.15 Einsteiger: sechs große Regler (Verstimmung, Weite, Helligkeit, Einsatz, Rhythmus, Raum), Stimmenanzeige und Pad.
- [ ] 84.16 Experte: in keinem Feld mehr als zehn Regler; nichts springt beim Wechsel der Stufe oder des Klangs.
- [ ] 84.17 Rückgängig/Wiederholen für Regler, Schritte, Muster; „Zurücksetzen“ in der Kopfzeile stellt den Werksklang her. Ein bearbeiteter Werksklang bleibt gleich laut.
- [ ] 84.18 Layout-Modus (Kästen frei anordnen) funktioniert wie bei AF Poly; helles und dunkles Design.

## 85. AF Saw, Schritt 3: Werksklänge

- [ ] 85.1 AF-Saw-Spur, Seite „Klänge“: 68 Werksklänge in sieben Gruppen – Leads (11), Plucks (10), Pads (11), Bass (8), Chords & Stabs (9), Gate & Pump (12), FX (7). Die vier bisherigen (Trance-Lead, Riesige Fläche, Supersaw-Pluck, Big-Room-Stab) stehen in ihren Gruppen und klingen wie zuvor.
- [ ] 85.2 Durch alle Gruppen klicken und je einen Akkord spielen: jeder Klang klingt, keiner übersteuert, alle sind ungefähr gleich laut (sehr kurze Plucks und Stabs dürfen etwas leiser wirken).
- [ ] 85.3 Leads: „Gleit-Lead“ und „Singender Lead“ sind einstimmig (gebunden spielen: der Ton gleitet; beim Singenden setzt nach kurzer Zeit ein Vibrato ein). „Oktav-Lead“ und „Quint-Lead“ nutzen Stapel B hörbar.
- [ ] 85.4 Pads: „Bewegte Fläche“ und „Hohle Fläche“ verändern sich bei gehaltenem Akkord langsam; „Langsamer Aufgang“ öffnet sich über mehrere Sekunden.
- [ ] 85.5 Bass: tief spielen (C1–C2). Alle Bässe sitzen unten mittig (Kopfhörer: der Tiefton wandert nicht). „Rollender Bass“ läuft bei gehaltener Note im Sechzehntel-Muster, „Knurr-Bass“ wobbelt im Takt.
- [ ] 85.6 Gate & Pump: Wiedergabe starten, Akkord halten – jedes Gate läuft im Takt des Lieds, der laufende Schritt leuchtet im Editor. „Stereo-Gate“ springt zwischen links und rechts, „Filter-Gate“ zerhackt die Helligkeit statt der Lautstärke, „Triolen-Gate“ läuft triolisch, „Pump-Fläche“ duckt sich auf jede Zählzeit.
- [ ] 85.7 FX: „Aufgang“ (Note lange halten: Tonhöhe und Helligkeit steigen), „Abgang“ (fällt), „Rauschfahrt“ (nur Rauschen, wandert langsam), „Sirene“, „Wobble“, „Verstimmungs-Sturz“, „Zufallsfunken“.
- [ ] 85.8 Bei jedem Werksklang: Pad X verstimmt, Pad Y öffnet das Filter; Makros 1–6 (Filter, Resonanz, Verstimmung, Weite, Gate, Pumpen) wirken.
- [ ] 85.9 Einsteiger: bei mehreren Klängen die sechs großen Regler drehen – „Rhythmus“ wirkt nur bei Klängen mit Gate oder Pumpen, „Raum“ gibt Hall dazu.
- [ ] 85.10 Altes Projekt mit Supersaw-Spuren laden: Spuren heißen AF Saw, Klang und Lautstärke wie vorher. Browser → Sounds: die neuen Klänge erscheinen unter „AF Saw · …“ und lassen sich als Favorit merken.

## 86. Spurkopf: Pegel senkrecht und Instrument-Schaltfläche

- [ ] 86.1 Arrangement, Stufe Standard: im Spurkopf steht die Pegelanzeige senkrecht am rechten Ende (schmale LED-Kette über die Höhe des Kopfes), vom rechten Rand etwas eingerückt. Die waagerechte Anzeige neben M/S/Rec ist weg.
- [ ] 86.2 Wiedergabe: die Kette steigt von unten nach oben – grün, oben gelb, ganz oben rot; unbeleuchtete Segmente bleiben sichtbar. Helles und dunkles Design.
- [ ] 86.3 Neben M/S/Rec steht eine kleine Schaltfläche mit Klaviatur-Symbol (schwarze Tasten in der Akzentfarbe). Klick: die Spur wird gewählt und ihr Instrumentfenster öffnet sich; ist es schon offen, kommt es nach vorn. Tooltip „Instrument-Editor“.
- [ ] 86.4 Audiospur: keine Klaviatur-Schaltfläche, Pegel ebenfalls senkrecht.
- [ ] 86.5 Stufe Experte: wie Standard. Stufe Einsteiger: unverändert (Pegel waagerecht unter dem Klang).
- [ ] 86.6 Spurkopf schmal ziehen: M/S/Rec, Klaviatur und Pegel bleiben sichtbar; Klick auf M/S/Rec/Klaviatur verschiebt die Spur nicht.
- [ ] 86.7 Geräte-Kette, Instrument-Karte: oben rechts dasselbe Klaviatur-Symbol (statt ⧉) öffnet das Instrumentfenster.
- [ ] 86.8 Akzentfarbe in den Einstellungen wechseln: die schwarzen Tasten des Symbols folgen an beiden Stellen.

## 87. Loops aus dem Browser auf eine Audiospur ziehen

- [ ] 87.1 Browser → Loops: einen Loop mit gedrückter Maustaste aus der Liste ziehen. Sobald das Ziehen beginnt, sind die Audiospuren im Arrangement leicht in der Akzentfarbe getönt, Instrument-Spuren abgedunkelt und schraffiert.
- [ ] 87.2 Maus über eine Audiospur: die Spur ist kräftig umrandet und zeigt den Loop als Phantom-Clip (gestrichelter Umriss in der Spurfarbe, Kopfleiste mit „+ Name“) in seiner echten Länge an der Stelle, an der er landen würde. Das Phantom folgt der Maus und rastet am Raster ein.
- [ ] 87.3 Alt gedrückt halten: das Phantom folgt frei, ohne Raster.
- [ ] 87.4 Loslassen: der Loop liegt genau dort, wo das Phantom stand; Spur und Clip sind gewählt, die Wellenform erscheint, Wiedergabe spielt ihn im Projekttempo.
- [ ] 87.5 Auf eine andere Audiospur weiterziehen: das Phantom wechselt die Spur; die erste zeigt keines mehr.
- [ ] 87.6 Über einer Instrument-Spur: Verbots-Zeiger, kein Phantom; Loslassen legt nichts ab.
- [ ] 87.7 Loop so ablegen, dass er einen vorhandenen Clip überlappt: beide bleiben, die Überblendung erscheint.
- [ ] 87.8 Eigener Loop (Datei aus einem Loop-Ordner), noch nie vorgehört: das Phantom ist zuerst einen Takt lang und springt auf die echte Länge, sobald die Datei gelesen ist.
- [ ] 87.9 Ziehen mit Esc abbrechen oder außerhalb des Fensters loslassen: Tönung und Phantom verschwinden, nichts wurde eingefügt.
- [ ] 87.10 Loop auf die freie Fläche unter den Spuren ziehen: eine neue Audiospur mit dem Loop entsteht.
- [ ] 87.11 Rückgängig nimmt das Ablegen zurück. Doppelklick, „+“ und Vorhören in der Loop-Liste funktionieren wie bisher; ein Klick ohne Ziehen wählt den Loop nur aus.
- [ ] 87.12 Arrangement waagerecht verschoben und gezoomt: das Phantom sitzt trotzdem unter der Maus.

## 88. MIDI-Loops

- [ ] 88.1 Browser → Loops: über der Liste steht der Umschalter „Spur entscheidet | Audio | MIDI“. Kein neuer Reiter.
- [ ] 88.2 Einen mitgelieferten Loop (z. B. Bass) ziehen: Audiospuren **und** Instrument-Spuren sind getönt. Über einer Instrument-Spur zeigt das Phantom die Noten des Loops als kleine Balken.
- [ ] 88.3 Auf der Instrument-Spur loslassen: ein MIDI-Clip mit den Noten liegt an der Stelle; Doppelklick öffnet die Pianorolle, die Noten sind bearbeitbar und stehen in der Tonart des Projekts. Die Spur behält ihren Klang.
- [ ] 88.4 Denselben Loop auf eine Audiospur ziehen: wie bisher ein Audio-Clip.
- [ ] 88.5 Eigene Audiodatei (Loop-Ordner) ziehen: Instrument-Spuren sind gesperrt (schraffiert); Loslassen dort legt nichts ab, die Statuszeile erklärt warum.
- [ ] 88.6 „Spur entscheidet“, Instrument-Spur gewählt, Doppelklick auf einen Loop: MIDI-Clip an der Abspielposition (taktgenau, hinter vorhandenen Clips). Audiospur gewählt: Audio-Clip wie bisher.
- [ ] 88.7 „MIDI“: die Liste zeigt nur Loops mit Noten (eigene Audiodateien fehlen). Doppelklick bei gewählter Audiospur legt eine neue Instrument-Spur mit dem Instrument und Klang des Loops an; die Karte unten zeigt „Neue Instrument-Spur“ statt „Neue Audiospur“. Es öffnet sich kein Instrumentfenster.
- [ ] 88.8 „Audio“: Doppelklick fügt immer Audio ein, auch wenn eine Instrument-Spur gewählt ist (dann auf einer neuen Audiospur).
- [ ] 88.9 Eine .mid-Datei in einen Loop-Ordner legen, „Ordner neu einlesen“: sie erscheint unter „Eigene“ mit „MIDI-Loop · n Takte“. Vorhören spielt sie (Klavier bzw. Schlagzeug), Ziehen auf Instrument-Spur ergibt ihre Noten unverändert, auf Audiospur wird sie als Audio gerechnet. Löschen (mit Rückfrage) und Favorit funktionieren.
- [ ] 88.10 Schlagzeug-Loop auf eine Schlagzeug-Spur (AF Drums/Pads) ziehen: das Muster spielt mit dem Kit der Spur.
- [ ] 88.11 Rückgängig nimmt jedes Einfügen zurück (auch die neue Spur).

## 89. Audiodateien als Clip an die Mausposition ziehen

- [ ] 89.1 Browser → Dateien: die Liste zeigt jetzt auch MP3, FLAC, AIFF, OGG, M4A und MIDI-Dateien (neben WAV, SF2, SFZ, SYX).
- [ ] 89.2 Eine Audiodatei aus dem Datei-Reiter über eine Audiospur ziehen: Phantom-Clip mit dem Dateinamen an der Mausposition (Raster, Alt = frei); zuerst einen Takt lang, dann in echter Länge. Loslassen legt den Clip genau dort ab.
- [ ] 89.3 Dasselbe mit einer Datei aus dem Windows-Explorer.
- [ ] 89.4 MP3/FLAC über einer Instrument-Spur: gesperrt (schraffiert, Verbots-Zeiger). WAV über einer Instrument-Spur: nicht gesperrt, kein Phantom – Loslassen lädt sie wie bisher als Klang der Spur.
- [ ] 89.5 Explorer-Datei über die Spuren ziehen und mit Esc abbrechen oder das Fenster verlassen: das Phantom verschwindet nach etwa einer halben Sekunde. Maus ruhig über einer Spur halten: das Phantom bleibt stehen (falls es flackert: bitte melden).
- [ ] 89.6 MP3 auf die freie Fläche unter den Spuren: neue Audiospur mit dem Clip. WAV auf freie Fläche: wie bisher eine neue Sampler-Spur.
- [ ] 89.7 Datei-Reiter, „+“ auf einer MP3 bei gewählter Instrument-Spur: nichts wird geladen, die Statuszeile erklärt es.

## 90. MIDI-Dateien als Clip auf eine Spur ziehen

- [ ] 90.1 Eine einspurige MIDI-Datei (Datei-Reiter oder Explorer) über eine Instrument-Spur ziehen: Phantom mit Notenvorschau an der Mausposition; Loslassen legt einen MIDI-Clip mit genau diesen Noten dort ab (Tempo und Taktart des Projekts bleiben).
- [ ] 90.2 Dieselbe Datei auf eine Audiospur: sie wird als Audio gerechnet (AF Keys bzw. Schlagzeug) und als Audio-Clip abgelegt.
- [ ] 90.3 Mehrspurige MIDI-Datei auf eine Spur oder freie Fläche: wie bisher der Import des ganzen Stücks (kein Phantom).
- [ ] 90.4 Datei-Reiter, Doppelklick/„+“ auf einer einspurigen MIDI-Datei bei gewählter Instrument-Spur: Clip an der Abspielposition.

## 91. Aus dem Browser zwischen zwei Spuren ablegen

- [ ] 91.1 Einen Klang aus dem Browser langsam über die Spuren ziehen: an der oberen und unteren Kante jeder Zeile (etwa 9 px) erscheint die Einfügemarke (Linie in Akzentfarbe, dieselbe wie beim Umordnen von Spuren). In der Mitte der Zeile verschwindet sie.
- [ ] 91.2 An der Marke loslassen: die neue Spur entsteht genau dort (vor bzw. hinter der Zeile), ist gewählt, ihr Instrumentfenster öffnet sich wie bisher.
- [ ] 91.3 Dasselbe mit einem Instrument-Plugin, einem Loop (neue Audiospur bzw. bei „MIDI“ Instrument-Spur mit Clip), einer WAV (neue Sampler-Spur) und einer MP3 (neue Audiospur mit Clip).
- [ ] 91.4 Zwischen zwei Spuren eines Gruppenbusses ablegen: die neue Spur gehört zum selben Bus (eingerückt).
- [ ] 91.5 Loop in der Mitte einer Zeile: Phantom-Clip wie bisher, keine Marke. An der Kante: Marke, kein Phantom.
- [ ] 91.6 Ziehen abbrechen (Esc) oder Fenster verlassen: die Marke verschwindet.
- [ ] 91.7 Rückgängig entfernt die neue Spur in einem Schritt. Danach „Spur hinzufügen“ im Menü: die Spur kommt wie gewohnt ans Ende.
- [ ] 91.8 Spuren per Maus umordnen funktioniert unverändert.

## 92. Loops und Dateien in einen Launcher-Slot ziehen

- [ ] 92.1 Clip-Launcher einblenden. Einen Loop aus dem Browser über einen Slot ziehen: der Slot bekommt einen Rahmen in der Akzentfarbe; Phantom-Clip und Einfügemarke sind über dem Slot weg.
- [ ] 92.2 Loslassen auf einem Slot einer Instrument-Spur: der Slot ist mit einem MIDI-Clip belegt (Name, Länge); Klick startet ihn, Doppelklick öffnet die Noten.
- [ ] 92.3 Loslassen auf einem Slot einer Audiospur: Audio-Clip im Slot, spielt im Projekttempo.
- [ ] 92.4 Eigene Audiodatei über einem Slot einer Instrument-Spur: Verbots-Zeiger, kein Rahmen; Loslassen belegt nichts.
- [ ] 92.5 Auf einen belegten Slot ablegen: der Inhalt wird ersetzt; Rückgängig stellt den alten wieder her.
- [ ] 92.6 Audio- und einspurige MIDI-Dateien aus dem Datei-Reiter/Explorer funktionieren genauso.
- [ ] 92.7 Slot verlassen: der Rahmen verschwindet; über der Clip-Fläche daneben erscheint wieder das Phantom.

## 93. Clip in den Loops-Reiter ziehen: als eigenen Loop speichern

- [ ] 93.1 Browser auf „Loops“. Einen Clip im Arrangement greifen und nach rechts über den Browser ziehen: der Browser bekommt einen Rahmen in der Akzentfarbe und zeigt mittig „Hier ablegen: „Name“ als eigenen Loop speichern“; der Zeiger wird zur Hand.
- [ ] 93.2 Loslassen: der Clip bleibt im Arrangement an seinem Platz. Statuszeile „Loop … gespeichert“; unter „Eigene“ erscheint der Loop (ohne Rückfrage nach dem Namen, benannt wie der Clip, mit Tempo und Tonart).
- [ ] 93.3 MIDI-Clip: unter „Eigene“ stehen zwei Einträge – der gerechnete Audio-Loop (klingt wie die Spur mit ihren Effekten) und ein „MIDI-Loop“ mit den Noten. Den MIDI-Loop auf eine andere Instrument-Spur ziehen: dieselben Noten.
- [ ] 93.4 Audio-Clip: ein Audio-Loop (Ausschnitt, Blenden, Clip-Lautstärke wie im Clip).
- [ ] 93.5 Clip über den Browser ziehen und wieder zurück auf eine Spur: der Rahmen verschwindet, der Clip lässt sich normal verschieben. Esc bricht ab.
- [ ] 93.6 Reiter „Klänge“ oder „Plugins“: kein Rahmen, Loslassen bewirkt nichts.
- [ ] 93.7 „Als Loop speichern …“ im Kontextmenü des Clips fragt weiterhin nach dem Namen.

## 94. Clip auf einen Ordner im Datei-Reiter ziehen: als Datei exportieren

- [ ] 94.1 Browser auf „Dateien“, einen Ordner geöffnet. Clip über den Browser ziehen: Hinweis „… als WAV nach „Ordner“ exportieren“ (Audio-Clip) bzw. „… als MIDI-Datei …“ (MIDI-Clip).
- [ ] 94.2 Über einer Ordner-Zeile der Liste: der Hinweis nennt diesen Unterordner; Loslassen exportiert dorthin, sonst in den geöffneten Ordner.
- [ ] 94.3 Die Datei erscheint sofort in der Liste; ein zweiter Export desselben Clips heißt „Name (2)“ – nichts wird überschrieben.
- [ ] 94.4 Die WAV klingt wie der Clip (ohne Spureffekte), die MIDI-Datei enthält seine Noten (in einem anderen Programm oder per Zurückziehen prüfen).
- [ ] 94.5 In der Übersicht der Startordner (kein Ordner geöffnet) und nicht über einer Ordner-Zeile: kein Rahmen, kein Export.

## 95. Spurkopf in den Reiter „Klänge“ ziehen

- [ ] 95.1 Browser → Klänge: neuer Chip „Eigene“ neben „Favoriten“. Er zeigt die eigenen Klänge aller Instrumente (dieselben wie auf der Seite „Klänge“ der Instrumentfenster).
- [ ] 95.2 Eine Spur mit bearbeitetem Klang (im Instrumentfenster einen Regler verändert) am Spurkopf greifen und über den Browser ziehen: Rahmen und Hinweis „Klang … unter „Eigene“ speichern“, Zeiger als Hand; im Arrangement erscheint keine Verschiebe-Marke.
- [ ] 95.3 Loslassen: die Spur bleibt an ihrem Platz; der Browser springt auf „Eigene“ und wählt den neuen Klang. Im Instrumentfenster steht er ebenfalls unter den eigenen Klängen.
- [ ] 95.4 Dieselbe Spur noch einmal hineinziehen: kein zweiter Eintrag.
- [ ] 95.5 Den eigenen Klang aus dem Browser auf eine andere Spur ziehen: sie bekommt Instrument und Klang; auf freie Fläche (oder zwischen zwei Spuren): neue Spur mit diesem Klang. Vorhören spielt ihn.
- [ ] 95.6 Spur mit unverändertem Werksklang hineinziehen: Hinweis „… als Favorit merken“; danach hat der Klang den Stern.
- [ ] 95.7 Audiospur oder Plugin-Spur: kein Rahmen. Andere Reiter (Loops, Dateien, Plugins): kein Rahmen.
- [ ] 95.8 Spuren im Arrangement und im Mixer per Maus umordnen funktioniert wie bisher (auch nachdem die Maus kurz über dem Browser war).

## 96. Effekte und Effektketten in den Browser ziehen

- [ ] 96.1 Browser → Plugins: neuer Chip „Eigene Ketten“. Leer zeigt er einen Hinweis, wie man etwas speichert.
- [ ] 96.2 Geräte-Kette einer Spur: einen Effekt am Griff greifen und über den Browser ziehen (Reiter „Plugins“): Rahmen und Hinweis „Effekt … mit seinen Einstellungen speichern (Umschalt: die ganze Kette)“.
- [ ] 96.3 Loslassen: die Kette der Spur bleibt unverändert; der Browser zeigt „Eigene Ketten“ mit dem neuen Eintrag („fx“, Name des Effekts).
- [ ] 96.4 Dasselbe mit gedrückter Umschalttaste: der Hinweis nennt die ganze Kette und die Zahl der Effekte; gespeichert wird „Spurname Kette“ mit „n Effekte: …“.
- [ ] 96.5 Eintrag auf eine andere Spur im Arrangement ziehen oder in die Ablagefläche der Geräte-Kette (Spur, Bus, Master): die Effekte hängen mit ihren Einstellungen an der Kette; ein Limiter am Ende bleibt hinten. Doppelklick/„+“ hängt sie an die gewählte Spur.
- [ ] 96.6 Rückgängig entfernt die angehängten Effekte in einem Schritt.
- [ ] 96.7 Gespeicherten Effekt mit Plugin (VST3/CLAP): der Zustand des Plugins kommt mit.
- [ ] 96.8 Karte der gewählten Kette: „Löschen“ fragt nach und entfernt nur den gespeicherten Eintrag.
- [ ] 96.9 Andere Reiter (Klänge, Loops, Dateien): Effekt über dem Browser → Verbots-Zeiger, kein Rahmen.
- [ ] 96.10 Effekte in der Geräte-Kette per Griff umordnen funktioniert wie bisher.
- [ ] 96.11 Suche im Plugins-Reiter filtert auch die eigenen Ketten; Wechsel zurück auf „Alle“ zeigt wieder die Plugins.

## 97. AF Wave: dreidimensionale Wellenanzeige im Wellen-Editor

- [ ] 97.1 AF-Wave-Spur, Instrumentfenster, Wellen-Editor öffnen (Doppelklick auf das Wellenbild eines Oszillators). Das Feld „Welle“ links zeigt jetzt alle Wellen der Tabelle als gestaffelten 3D-Stapel – vorn die erste, nach hinten rechts oben versetzt die letzte – wie das große Bild des Oszillators.
- [ ] 97.2 Die gewählte Welle ist in der Akzentfarbe mit weichem Schein hervorgehoben und liegt an ihrem Platz im Stapel; die Wellen in ihrer Nähe sind kräftiger, entfernte blasser.
- [ ] 97.3 In der Leiste darüber eine andere Welle wählen: die Hervorhebung wandert im Stapel nach vorn bzw. hinten; „Welle n von m“ stimmt.
- [ ] 97.4 Im 3D-Bild nach links/rechts ziehen, Mausrad drehen oder (mit Fokus) Pfeiltasten: die gewählte Welle wechselt; Leiste und Obertöne folgen.
- [ ] 97.5 Obertöne rechts zeichnen: die hervorgehobene Welle ändert ihre Form sofort; nach dem Loslassen zeigt auch der Stapel dahinter die neue Form.
- [ ] 97.6 Welle hinzufügen/entfernen, Überblenden, Welle importieren: der Stapel folgt. Tabelle mit nur einer Welle: eine einzelne hervorgehobene Welle.
- [ ] 97.7 Akzentfarbe wechseln: die hervorgehobene Welle folgt. Helles Design: die Anzeige bleibt dunkel wie die anderen Displays.

## 98. Seite „Effekte“ der Instrumente: Geräte wie in der Effekt-Kette

- [ ] 98.1 AF Wave, Instrumentfenster, Seite „Effekte“: vier Geräte nebeneinander – Verzerrung, Chorus, Delay, Hall. Jedes sieht aus wie eine Karte der Effekt-Kette: Kopf mit Name und Ein/Aus-Schalter rechts, darunter ein dunkles Display (272 × 160), darunter die Regler.
- [ ] 98.2 Alle Geräte sind gleich breit und gleich hoch – auch ausgeschaltet und auf jeder Stufe (Standard/Experte). Bei schmalem Fenster rutschen Geräte in die nächste Reihe, ohne ihre Größe zu ändern.
- [ ] 98.3 Jedes Gerät hat ein Display: Verzerrung die Kennlinie, Chorus die pendelnde Verzögerung, Delay die Wiederholungen über den Zählzeiten, Hall das Ausklingen. Zum Vergleich denselben Effekt in die Effekt-Kette einer Spur legen: gleiches Bild.
- [ ] 98.4 Regler drehen (Hall: Nachhall; Delay: Rückkopplung, Takt/Zeit, Ping-Pong; Verzerrung: Stärke, Art): das Display folgt sofort.
- [ ] 98.5 Schalter im Kopf aus: das Display wird dunkler, die Regler sind gesperrt (Klick erklärt warum und bietet „einschalten“); das Gerät bleibt gleich groß. Der Schalter „An“ steht nicht mehr zusätzlich bei den Reglern.
- [ ] 98.6 AF Poly, Seite „Effekte“: Chorus, Delay, Hall als Geräte. Der Chorus hat jetzt auch einen Schalter im Kopf; „Aus“ in der Modus-Auswahl und der Schalter zeigen dasselbe.
- [ ] 98.7 AF Saw, Seite „Effekte“: Chorus, Delay, Hall und Mono-Bass. Mono-Bass zeigt die Frequenzachse mit der Grenze: links davon „Mono“ (getönt), rechts „Stereo“; der Regler verschiebt die Grenze.
- [ ] 98.8 Modulation auf einen Effekt-Regler ziehen (AF Wave: LFO auf „Mischung“ des Halls): violetter Ring wie bisher.
- [ ] 98.9 Helles Design: die Displays bleiben dunkel. Akzentfarbe wechseln: Schalter und Bilder folgen.
- [ ] 98.10 Rückgängig/Wiederholen für Schalter und Regler; Klang wechseln: Displays und Schalter zeigen den neuen Klang.

## 99. Schalter der Effekt-Geräte und Layout der Seite „Klänge“

- [ ] 99.1 AF Wave/Poly/Saw, Seite „Effekte“: der Ein/Aus-Schalter im Kopf jedes Geräts ist vollständig zu sehen (Knopf mit Schatten, oben und unten nichts abgeschnitten), in beiden Stellungen.
- [ ] 99.2 Instrumentfenster, Seite „Klänge“ (bei mehreren Instrumenten prüfen, z. B. AF Saw, AF Poly, AF FM): rechts steht jetzt EIN Kasten „Als eigenen Klang speichern“ – darin Name, Kategorie, Speichern, (wo vorhanden) der Import, die Meldung und unten, mit Linie abgesetzt, die Ordner-Anzeige.
- [ ] 99.3 Eine früher gespeicherte Anordnung dieser Seite gilt nicht mehr: die Seite erscheint einmalig in der Standard-Anordnung.
- [ ] 99.4 Layout-Modus einschalten: drei Kästen mit gestricheltem Rand (Kategorien, Liste, Speichern) plus die Kästen darunter. Den Speichern-Kasten verschieben und in der Größe ändern: die Ordner-Anzeige wandert mit, nichts bleibt an der alten Stelle zurück.
- [ ] 99.5 Mit eigener Anordnung die Fenstergröße ändern (schmaler, breiter, höher): der Speichern-Kasten bleibt vollständig sichtbar, sein Inhalt wird nicht seitlich abgeschnitten. Ist der Kasten niedriger als sein Inhalt, erscheint in ihm ein Rollbalken.
- [ ] 99.6 Layout-Modus verlassen, Fenster schließen und wieder öffnen: die Anordnung ist erhalten. „Zurücksetzen“ stellt die Standard-Anordnung her.
- [ ] 99.7 Speichern, Kategorie-Menü, Import und Löschen funktionieren wie bisher.

## 100. Schieberegler: Ziehen

- [ ] 100.1 Geräte-Kette (Detailansicht des Mixers bzw. Geräte-Reiter): LFO hinzufügen, ein Ziel wählen (z. B. Lautstärke). Den Tiefe-Schieber des Ziels mit der Maus ziehen: er folgt der Maus in beide Richtungen und bleibt beim Loslassen stehen; der Prozentwert daneben läuft mit. Kein Zurücklaufen auf 0 %.
- [ ] 100.2 Der Name des Ziels („Lautstärke“) und der Wert stehen vollständig über dem Schieber, nichts überdeckt sich.
- [ ] 100.3 LFO mit zwei Zielen: beide Tiefe-Schieber lassen sich unabhängig ziehen. Klick auf die Bahn setzt den Wert weiterhin sofort. Rückgängig nimmt das Ziehen in einem Schritt zurück.
- [ ] 100.4 Tempo-Schieber des LFO (Sync aus) ziehen: folgt der Maus.
- [ ] 100.5 Einstellungen → Darstellung: „Größe der Oberfläche“ ziehen – der Prozentwert läuft beim Ziehen mit, die Oberfläche ändert ihre Größe erst beim Loslassen; der Regler läuft nicht unter der Maus weg. Klick auf die Bahn und Pfeiltasten übernehmen sofort. Dasselbe für „Schriftgröße“.
- [ ] 100.6 Stichprobe der übrigen Schieber (alle sollen der Maus folgen): Inspektor (Clip-Lautstärke, Blenden, Transponieren, Spur-Lautstärke, Pan, Sends, Hall/Echo/Wärme), einfacher Mix, MIDI-Effekte (Anschlag, Mindest-Anschlag), Schlagzeug-Editor (Swing), Aufnahme-Fenster (Pegel, Latenz), Bildschirmtastatur (Anschlag), AF Pads (Schwelle, Empfindlichkeit, Zoom), Begleiter und Master-Assistent (Stärke), Einstellungen (Autosave, Sicherungen, Aufnahme-Versatz, Ziel-Lautheit).

## 101. Startseite: Stufe wählen; Abspiel-Linie unten; Ausgangs-Analyse als Karte

- [ ] 101.1 Startseite öffnen: Oben rechts steht der Schalter Einsteiger · Standard · Experte mit der Zeile „Wie viel die Oberfläche zeigt – jederzeit änderbar“.
- [ ] 101.2 Auf „Einsteiger“ klicken: Die Startseite stellt sich sofort um (z. B. „Weiterarbeiten“ erscheint); nach dem Schließen zeigt auch das Hauptfenster die Stufe Einsteiger.
- [ ] 101.3 Im Hauptfenster auf „Experte“ stellen, Startseite wieder öffnen: „Experte“ ist markiert.
- [ ] 101.4 In den Einstellungen einen Bereich abweichend einstellen: Auf der Startseite ist keine Stufe markiert; ein Klick stellt wieder alle Bereiche gleich.
- [ ] 101.5 Clip-Launcher: Einen Clip starten. Die Abspiel-Linie läuft am unteren Rand des Feldes, der Name ist frei lesbar und bleibt mittig – auch bei Symbol + Name und bei großer Schrift (Einstellungen → Schriftgröße).
- [ ] 101.6 Instrument öffnen, einen Beispielclip abspielen: Linie am unteren Rand der Schaltfläche, nicht über dem Text.
- [ ] 101.7 Mixer: Karte „Ausgang“ hat rechts oben einen Schalter. Ausschalten: schmaler Streifen mit Schalter oben, „Ausgang“ senkrecht, Symbol unten – wie ein ausgeschalteter Effekt in der Effektkette. Einschalten: Anzeige ist wieder da.
- [ ] 101.8 Helles Design und andere Akzentfarbe: Linie und Schalter folgen der Akzentfarbe, das Symbolfeld bleibt dunkel.

## 102. AF Poly: Reiter „Ebenen & Stimmen“

- [ ] 102.1 AF Poly öffnen (Standard oder Experte), Seite „Klänge“: Unter dem Browser stehen keine Kästen „Ebenen“ und „Stimmenverwaltung“ mehr; der Browser reicht bis unten.
- [ ] 102.2 Seite „Klang“: In der unteren Leiste gibt es hinter „Morph-Ecken“ den Reiter „Ebenen & Stimmen“.
- [ ] 102.3 Reiter öffnen: links „Zweiter Klang“ mit Schaltfläche und Hinweis, daneben „Ebenen“ (Modus, Trennpunkt, Balance – gesperrt ohne zweiten Klang) und „Stimmenverwaltung“. Nichts ist abgeschnitten; passt es nicht, erscheint ein Rollbalken.
- [ ] 102.4 „Zweiten Klang dazunehmen“: Die Schaltfläche wechselt zu „entfernen“, die Regler werden frei, am Reiter erscheint ein Punkt, oben im Kopf erscheint Ebene B.
- [ ] 102.5 Modus auf Split: der Trennpunkt ist bedienbar und wirkt beim Spielen.
- [ ] 102.6 Experten-Modus: „Stimmenvergabe“ ist zusätzlich zu sehen.

## 103. Mixer: Pegelanzeige ohne Zahlen

- [ ] 103.1 Mixer öffnen (Standard oder Experte): Rechts neben den LED-Ketten stehen keine Zahlen (0, 6, 12 …) mehr.
- [ ] 103.2 Die Pegelanzeige ist schmaler und stößt nicht mehr fast am rechten Rand des Kanalzugs an; Fader und Anzeige stehen mittig.
- [ ] 103.3 Die Skala links am Fader ist unverändert; Pegel, gehaltene Spitze und rotes Übersteuerungs-Feld arbeiten wie bisher.
- [ ] 103.4 Master, Gruppen- und Send-Züge sowie die schmale Detailansicht sehen stimmig aus.

## 104. Tastenkürzel einblenden (Alt halten)

- [ ] 104.1 Hauptfenster, Alt gedrückt halten: Nach einem Augenblick erscheinen Schilder an Wiedergabe, Aufnahme, Rückgängig usw. – in der Akzentfarbe, gut lesbar, ohne sich zu überlappen.
- [ ] 104.2 Alt loslassen: Die Schilder verschwinden; der Fokus springt nicht in die Menüleiste.
- [ ] 104.3 Alt nur kurz antippen: keine Schilder; die Menüleiste verhält sich wie bisher.
- [ ] 104.4 Ein Kürzel mit Alt drücken (falls belegt) und Alt+Tab: keine Schilder bleiben stehen.
- [ ] 104.5 Alt halten und in eine Spur klicken/ziehen: Schilder verschwinden sofort, die Mausaktion läuft normal.
- [ ] 104.6 Einstellungen → Tastenkürzel: eine Taste umbelegen, Alt halten – das Schild zeigt die neue Taste.
- [ ] 104.7 Startseite oder Einstellungen offen: Es erscheinen nur Schilder an Schaltflächen, die wirklich sichtbar sind (nichts „scheint durch“).
- [ ] 104.8 Einstellungen → Hinweise: Schalter aus – Alt halten zeigt nichts mehr.
- [ ] 104.9 Helles Design, andere Akzentfarbe, Oberfläche 125 %: Schilder passen sich an und sitzen an den Schaltflächen.

## 105. Loop-Browser: Bild und Vorhören in der Zeile

- [ ] 105.1 Browser → Loops: Jede Zeile beginnt mit dem Abspielknopf; rechts vor „+“ und Stern steht ein kleines dunkles Fenster mit Noten-Balken.
- [ ] 105.2 Schlagzeug-Loops zeigen dichte, kurze Balken auf wenigen Höhen; Bass und Akkorde längere Balken – die Bilder unterscheiden sich sichtbar.
- [ ] 105.3 Chip „Eigene“ (mit eigenen Audiodateien im Loop-Ordner): Die Zeilen zeigen zuerst eine Mittellinie, kurz darauf die Wellenform. Rollen in einer langen Liste bleibt flüssig.
- [ ] 105.4 Eigene MIDI-Datei: Notenbild und Kennzeichen „MIDI“; eigene Audiodatei: Wellenform und „Audio“.
- [ ] 105.5 Abspielknopf einer Zeile: Symbol wechselt auf Stopp, das Bild leuchtet in der Akzentfarbe. Anderen Loop vorhören: das Leuchten wandert mit. Stopp: alles wieder ruhig.
- [ ] 105.6 Schmaler Browser: Der Name wird mit „…“ gekürzt, Bild und Knöpfe bleiben vollständig.
- [ ] 105.7 Ziehen auf eine Spur und Doppelklick funktionieren wie bisher.
- [ ] 105.8 Helles Design und andere Akzentfarbe: Das Fenster bleibt dunkel, das Leuchten folgt der Akzentfarbe.

## 106. Arrangement: Übersicht über das ganze Stück

- [ ] 106.1 Arrangement mit mehreren Spuren und Clips: Über dem Taktlineal steht die Übersicht; jede Spur ist eine Zeile kleiner Balken in ihrer Spurfarbe, Abschnittsnamen stehen oben.
- [ ] 106.2 Der Rahmen in Akzentfarbe entspricht dem sichtbaren Ausschnitt; beim Blättern und Zoomen im Arrangement wandert bzw. ändert er sich mit.
- [ ] 106.3 Rahmen mit der Maus ziehen: Das Arrangement blättert flüssig mit.
- [ ] 106.4 Rechten Rand des Rahmens ziehen: Es wird gezoomt, der linke Rand bleibt stehen; linken Rand ziehen: der rechte bleibt stehen. Sehr eng ziehen: der Zoom endet an seiner Grenze, nichts springt.
- [ ] 106.5 Neben den Rahmen klicken: Der Ausschnitt springt mittig dorthin und lässt sich gleich weiterziehen.
- [ ] 106.6 Doppelklick in die Übersicht: Das ganze Stück ist zu sehen (wie „↔“).
- [ ] 106.7 Wiedergabe: Die feine Linie der Abspielposition läuft durch die Übersicht.
- [ ] 106.8 Clip verschieben, löschen, neue Spur, Abschnitt umbenennen: Die Übersicht zieht innerhalb etwa einer halben Sekunde nach.
- [ ] 106.9 Menü Ansicht → „Übersicht über das Stück“: Häkchen weg, Übersicht verschwindet, das Lineal rückt nach oben. Programm neu starten: bleibt aus. Wieder einschalten.
- [ ] 106.10 Die Werkzeugleiste links (Zoom, Mitlaufen) sieht neben der höheren Zeile ordentlich aus; Launcher-Spalte (Experte) ebenfalls.
- [ ] 106.11 Helles Design und andere Akzentfarbe: Das Fenster bleibt dunkel, der Rahmen folgt der Akzentfarbe. Sehr viele Spuren: die Zeilen werden dünner, nichts läuft aus dem Fenster.

## 107. Klänge-Vorhören vorn, Transport-Standardwerte, Start in der Schleife, Mixer-Rand

- [ ] 107.1 Browser → Klänge: Abspielknopf steht vor Farbstreifen und Name, genau wie unter Loops. Vorhören: Symbol wird zu Stopp.
- [ ] 107.2 Neue Installation (oder Einstellungsdatei entfernt): Transport → Vorzähler und Vorlauf zeigen „1 Takt“. Mit vorhandenen Einstellungen bleiben die bisherigen Werte.
- [ ] 107.3 Schleife über Takt 5–8 ziehen, Position auf Takt 1, Wiedergabe: Es beginnt sofort bei Takt 5. Dasselbe mit Position hinter der Schleife und mit der Leertaste.
- [ ] 107.4 Position mitten in der Schleife: Wiedergabe beginnt dort. Schleife aus: Wiedergabe beginnt an der Position.
- [ ] 107.5 Aufnahme mit Vorzähler/Vorlauf verhält sich wie gewohnt.
- [ ] 107.6 Mixer im Detailbereich: Bei Hall, Echo und Master sitzt das Effekt-Feld mit demselben Abstand unter dem Farbstreifen wie bei den Spuren; auch im Vollbild-Mixer stimmt der Abstand.

## 108. Startbildschirm und „Über AF.MIXER“

- [ ] 108.1 Programm starten: Sofort erscheint mittig der Startbildschirm im eingestellten Farbschema und in der Akzentfarbe. Balken, Leuchten, Wellen und die laufende Linie bewegen sich flüssig, auch während geladen wird.
- [ ] 108.2 Er zeigt „AF.MIXER“, „Let's make some noise...“, „Wird geladen…“ und rechts die Version; er schließt, kurz nachdem das Hauptfenster da ist, und das Hauptfenster ist danach aktiv (im Vordergrund).
- [ ] 108.3 Farbschema auf hell und eine andere Akzentfarbe stellen, neu starten: Der Startbildschirm ist hell und zeigt die neue Akzentfarbe; Schrift bleibt gut lesbar.
- [ ] 108.4 Sprache auf Englisch, neu starten: „Loading“; der Leitspruch bleibt gleich.
- [ ] 108.5 Einstellungen → Barrierefreiheit → „Bewegung reduzieren“, neu starten: ruhiges Bild ohne Bewegung.
- [ ] 108.6 Start per Doppelklick auf eine Projektdatei: Startbildschirm erscheint und schließt ebenso.
- [ ] 108.7 Hilfe → „Über AF.MIXER“: oben das bewegte Markenbild, darunter Beschreibung, Anzeigefeld (Version, Lizenz, Audio z. B. „48 kHz · 256 Samples · 5,3 ms“, System), Lizenzhinweis, Bibliotheken mit Copyright.
- [ ] 108.8 „Lizenz“ öffnet den Lizenztext, „Drittanbieter-Hinweise“ die Hinweise (ausgegraut, falls die Datei fehlt), „Angaben kopieren“ legt vier Zeilen in die Zwischenablage und zeigt „Kopiert“. „Schließen“ und Esc schließen.
- [ ] 108.9 Der Dialog im hellen Design und mit anderer Akzentfarbe: Markenbild folgt beidem, das Anzeigefeld bleibt dunkel.

## 109. Helles Design: Anzeigen als „Papier“

- [ ] 109.1 Helles Design: Transport-Anzeige, Klangnamen in den Instrumenten und Zahlenfelder im Mixer sind cremeweiß mit dunkler Schrift, leicht eingelassen.
- [ ] 109.2 Effektkette (EQ, Kompressor, Hall …): Bilder auf Papier, Raster hellgrau, Kurven und Punkte im dunklen Ton der Akzentfarbe, gut erkennbar.
- [ ] 109.3 Mixer: Pegelfenster hell; Grün/Gelb/Rot deutlich, unbeleuchtete Segmente blass; Übersteuerungs-Feld oben blassrot, bei Übersteuerung kräftig rot.
- [ ] 109.4 Ausgangs-Analyse, Lautheit (LUFS), Wellenform-Anzeigen der Instrumente (AF Wave 3D, Sampler), Loop-Bilder im Browser, Übersicht über dem Lineal: alle hell und lesbar.
- [ ] 109.5 Akzentfarbe wechseln (z. B. Blau, Grün): Kurven und Markierungen in den Anzeigen folgen im dunklen Ton der neuen Farbe.
- [ ] 109.6 Auf dunkles Design umschalten: alle Anzeigen wieder dunkel mit Schrift in der Akzentfarbe – ohne Neustart; zurück auf hell ebenfalls.
- [ ] 109.7 Menüs und Tooltips, die sich aus einer Anzeige öffnen, sehen aus wie überall sonst.
- [ ] 109.8 „Über AF.MIXER“: das Anzeigefeld mit Version/Lizenz/Audio/System ist im hellen Design ebenfalls Papier.
- [ ] 109.9 Stellen notieren, an denen etwas zu blass, zu hart oder noch dunkel ist (mit Bildschirmfoto).

## 110. Audio-Editor, Schritt 1: Editor und Clip-Ebene

- [ ] 110.1 Audio-Clip doppelklicken (Standard/Experte): Im Dock erscheint der Reiter „Audio-Editor“ mit der großen Wellenform; im Einstieg öffnet er sich im Vollbild.
- [ ] 110.2 Einen Noten-Clip wählen: An derselben Stelle steht wieder die Piano-Rolle (bzw. der Drum-Editor); zurück auf den Audio-Clip: wieder der Audio-Editor.
- [ ] 110.3 Das Lineal zeigt die Taktnummern des Stücks (nicht 1 ab Clip-Anfang); die Abspiellinie läuft bei Wiedergabe durch die Wellenform.
- [ ] 110.4 Griff oben links nach innen ziehen: Einblende wird länger, Kurve und Wellenform folgen; im Inspektor steht derselbe Wert. Ebenso rechts. Rückgängig nimmt die ganze Bewegung in einem Schritt zurück.
- [ ] 110.5 Gestrichelte Linie nach oben/unten ziehen: Pegel ändert sich in 0,5-dB-Schritten, die Wellenform wächst/schrumpft, die Zahl steht an der Linie.
- [ ] 110.6 Zeiger: Klick setzt die Abspielposition, Ziehen markiert einen Bereich (rastet ein; mit Alt frei). Rechts oben steht „Bereich: … – … (… Schläge)“.
- [ ] 110.7 „Bereich herausschneiden“: Im Arrangement sind es zwei Clips mit Lücke. „Auf Bereich kürzen“: nur der Bereich bleibt. Rückgängig stellt alles wieder her.
- [ ] 110.8 Schere: Klick in die Wellenform teilt den Clip an dieser Stelle; „An Position teilen“ teilt an der Abspiellinie.
- [ ] 110.9 „Schleife auf Bereich“: Die Schleife des Projekts liegt auf dem Bereich und ist an; Wiedergabe wiederholt ihn. „Allein hören“ schaltet das Solo der Spur.
- [ ] 110.10 Strg+Mausrad zoomt um die Maus, Mausrad blättert, Doppelklick oder „↔“ zeigt den ganzen Clip; Fenster breiter ziehen: der Clip füllt weiter die Breite.
- [ ] 110.11 Entf bei offenem Audio-Editor löscht den Clip (nicht Noten eines früheren Clips).
- [ ] 110.12 Helles Design: die Arbeitsfläche ist „Papier“, Linien und Griffe in der Akzentfarbe.

## 111. Audio-Editor, Schritt 2: Pegelkurve

- [ ] 111.1 Audio-Editor, Schalter auf „Pegel“: Blenden-Griffe und Pegel-Linie verschwinden; eine waagerechte Kurve bei „0 dB“ liegt über der Wellenform.
- [ ] 111.2 Auf die Linie klicken und ziehen: Ein Punkt entsteht und folgt der Maus; der Wert steht daneben; die Wellenform wächst/schrumpft sofort. Rückgängig nimmt Setzen und Ziehen in einem Schritt zurück.
- [ ] 111.3 Mehrere Punkte setzen: Ein Punkt lässt sich nicht an seinen Nachbarn vorbei ziehen. Doppelklick auf einen Punkt entfernt ihn.
- [ ] 111.4 Wiedergabe: Die Lautstärke folgt der Kurve hörbar und ohne Knackser, auch bei steilen Rampen.
- [ ] 111.5 Bereich markieren (Werkzeug „Bereich“), „Bereich +1 dB“ mehrmals: nur der Bereich wird lauter; davor und dahinter bleibt alles gleich. „Bereich −1 dB“ senkt ihn wieder.
- [ ] 111.6 Im Arrangement zeigt der Clip dieselbe Form (lautere Stelle höher).
- [ ] 111.7 Zurück auf „Clip“: Die Kurve ist blass zu sehen, Blenden und Pegel-Linie sind wieder bedienbar; beide Pegel wirken zusammen.
- [ ] 111.8 Clip mit Kurve teilen: Beide Teile klingen und sehen aus wie vorher.
- [ ] 111.9 Projekt speichern, schließen, öffnen: Die Kurve ist da. „Kurve löschen“ entfernt sie; Rückgängig holt sie zurück.

## 112. Audio-Editor, Schritt 3: Timing

- [ ] 112.1 Audio-Editor, Schalter „Timing“: Kurz „Anschläge werden gesucht …“, dann stehen kleine Dreiecke über den Einsätzen; links „… Anschläge · … Marker“.
- [ ] 112.2 Empfindlichkeit höher/niedriger (beim Loslassen): mehr bzw. weniger Dreiecke; sie sitzen an den hörbaren Einsätzen.
- [ ] 112.3 Doppelklick nahe einem Dreieck: Ein Marker (Linie mit Griff) sitzt genau auf dem Anschlag; der Clip klingt unverändert.
- [ ] 112.4 Marker nach links/rechts ziehen: Wellenform und Dreiecke wandern mit, die Abschnitte davor/dahinter färben sich warm (gedehnt) bzw. kühl (gestaucht); man hört das geänderte Timing. Rückgängig = ein Schritt.
- [ ] 112.5 Ein Marker lässt sich nicht an seinem Nachbarn vorbei ziehen; Doppelklick auf einen Marker entfernt ihn; „Marker löschen“ entfernt alle.
- [ ] 112.6 Eine leicht ungenaue Aufnahme: Raster 1/16, Stärke 100 %, „Quantisieren“ – die Dreiecke stehen auf dem Raster, die Aufnahme klingt im Takt. Mit 50 % nur halb so weit.
- [ ] 112.7 „An Anschlägen teilen“: Im Arrangement ist der Clip in einzelne Schläge zerlegt.
- [ ] 112.8 Clip ohne „Tempo folgen“: Marker setzen schaltet es ein; Tempo und Klang bleiben gleich.
- [ ] 112.9 Im Arrangement zeigt der Clip mit Markern dieselbe verschobene Wellenform wie der Editor.

## 113. Audio-Editor: Tonhöhe

- [ ] 113.1 Eine einstimmige Aufnahme (Gesang oder ein gesummter Ton genügt) als Audio-Clip öffnen, im Audio-Editor „Tonhöhe“ wählen: Nach kurzer Suche erscheinen die Töne als Balken auf Klaviatur-Zeilen, links steht „n Töne · 0 korrigiert · Tonart“.
- [ ] 113.2 Einen Balken nach oben ziehen: Er rastet auf Halbtöne, an der alten Stelle bleibt ein gestrichelter Umriss, über dem Balken steht die Korrektur. Abspielen: Der Ton klingt höher, die anderen unverändert, die Länge stimmt.
- [ ] 113.3 Mit gedrückter Alt-Taste ziehen: Der Ton lässt sich fein verschieben.
- [ ] 113.4 Doppelklick auf einen roten (unsauberen) Ton: Er springt auf den nächsten Ton der Tonart und ist nicht mehr rot.
- [ ] 113.5 „Auf Tonart einrasten“, dann Strg+Z: Alle Töne springen in einem Schritt zurück.
- [ ] 113.6 „Audio zu MIDI“ (früher „Noten aus Audio“): Eine neue Instrument-Spur mit einem MIDI-Clip entsteht, dessen Noten der Melodie folgen; der Audio-Clip bleibt im Editor.
- [ ] 113.7 „Tonhöhe zurücksetzen“: alle Balken liegen wieder an ihrer ursprünglichen Stelle.
- [ ] 113.8 Projekt speichern, schließen, öffnen: Die Korrekturen sind noch da.

## 114. Audio-Editor: Spektrum, Reparatur und „Schreibe“

- [ ] 114.1 Audio-Clip im Audio-Editor öffnen, „Spektrum“ wählen: Nach kurzer Berechnung erscheint statt der Wellenform das Spektrum, links eine Skala (100 … 10k).
- [ ] 114.2 Mit der Maus einen Rahmen über eine helle Stelle ziehen: Der Rahmen ist in der Akzentfarbe umrandet, links steht der Frequenzbereich. „Abschwächen“: Die Stelle wird im Bild dunkler und ist beim Abspielen leiser; der Rest klingt wie zuvor.
- [ ] 114.3 Strg+Z: Die Stelle ist wieder wie vorher (Bild und Klang).
- [ ] 114.4 Ohne Markierung „Rauschen mindern“ bei einer verrauschten Aufnahme: Das Rauschen in den Pausen ist deutlich leiser, im Bild sind die Pausen dunkler.
- [ ] 114.5 „Knackser entfernen“ bei einer Aufnahme mit Knacksern (z. B. von Schallplatte): Die Knackser sind weg oder deutlich schwächer.
- [ ] 114.6 „Übersteuerung reparieren“ bei einer übersteuerten Aufnahme: Die Meldung weist auf den höheren Pegel hin; die Verzerrung ist geringer.
- [ ] 114.7 „Letzte zurück“ nimmt die letzte Reparatur zurück, „Alle Reparaturen entfernen“ alle.
- [ ] 114.8 Nach einigen Bearbeitungen „Schreibe“: Eine Rückfrage erscheint. „Nein“: nichts ändert sich. „Ja“: In der Statuszeile steht der Name der neuen Datei, Rückgängig ist ausgegraut, der Clip klingt wie zuvor, „Schreibe“ ist ausgegraut. Im Audio-Ordner des Projekts liegt die neue Datei, die alte ist noch da.
- [ ] 114.9 Helles Design wählen: Das Spektrum erscheint auf cremefarbenem Grund mit dunklen lauten Stellen.

## 115. ARA: Erkennung bei der Plugin-Suche

- [ ] 115.1 AF.MIXER starten: Die Plugin-Suche läuft einmal neu durch (Statuszeile); danach sind alle bisherigen Plugins wie zuvor vorhanden und ladbar.
- [ ] 115.2 Falls ein ARA-Plugin installiert ist (z. B. Melodyne als VST3): Im Plugin-Browser steht in dessen Zeile „… · VST3 · Effekt · ARA“.
- [ ] 115.3 Plugins ohne ARA zeigen keinen Zusatz.
- [ ] 115.4 Ein beliebiges VST3-Plugin auf eine Spur laden und abspielen: Es verhält sich wie vor dieser Änderung.

## 116. ARA: Clip mit einem ARA-Plugin bearbeiten

- [ ] 116.1 Ein ARA-Plugin installieren (z. B. die Melodyne-Testversion als VST3) und AF.MIXER starten; im Plugin-Browser trägt es den Zusatz „· ARA“.
- [ ] 116.2 Eine Gesangs- oder Instrumentenaufnahme als Audio-Clip öffnen. Im Audio-Editor links unten steht „ARA-Plugin“ mit einer Auswahlliste; das Plugin ist darin aufgeführt.
- [ ] 116.3 „Mit Plugin bearbeiten“: Nach einigen Sekunden öffnet sich der Editor des Plugins in einem eigenen Fenster und zeigt die Aufnahme (bei Melodyne: die erkannten Noten, sobald die Analyse fertig ist). Die Statuszeile zeigt währenddessen „wird gestartet“ bzw. „Aufnahme wird analysiert“.
- [ ] 116.4 Im Plugin eine Note deutlich verschieben. Die Statuszeile zeigt „Ergebnis wird gerechnet“, danach „bearbeitet“. In AF.MIXER abspielen: Die Änderung ist zu hören; die Wellenform im Audio-Editor zeigt das Ergebnis.
- [ ] 116.5 Im Plugin Wiedergabe starten und stoppen: Der Transport von AF.MIXER startet und stoppt.
- [ ] 116.6 Editor des Plugins schließen, dann „Editor öffnen“: Der Editor erscheint wieder mit der Bearbeitung.
- [ ] 116.7 Projekt speichern, AF.MIXER beenden, starten, Projekt laden: Der Clip klingt bearbeitet, ohne dass das Plugin gestartet wurde. „Editor öffnen“ zeigt die verschobene Note an ihrer neuen Stelle.
- [ ] 116.8 „ARA entfernen“: Der Clip klingt wieder wie die Aufnahme. Strg+Z: Er klingt wieder bearbeitet.
- [ ] 116.9 Bei gebundenem Clip in der Ebene „Pegel“ eine Pegelkurve ziehen und in „Timing“ einen Marker verschieben: Beides wirkt auf das bearbeitete Ergebnis.
- [ ] 116.10 „Schreibe“: Das Ergebnis wird fest in eine neue Datei geschrieben; der Bereich „ARA-Plugin“ zeigt den Clip danach als nicht gebunden.
- [ ] 116.11 Falls eine Änderung im Plugin nicht zu hören ist: „Neu rechnen“ drücken – danach ist sie zu hören. (Bitte melden, bei welcher Art von Änderung das nötig war.)
- [ ] 116.12 Bei einem Fehler: die Datei %LOCALAPPDATA%\AF.MIXER\diagnose.txt öffnen und die Zeilen mit „ARA“ schicken.

## 117. ARA: Editor im Dock, mitlaufende Abspielposition, Anspielen von Noten

- [ ] 117.1 Einen Audio-Clip mit ARA-Bindung öffnen (oder neu binden): „Mit Plugin bearbeiten“ bzw. „Editor öffnen“. Der Editor des Plugins erscheint nach kurzem Aufblitzen als eigenes Fenster im Audio-Editor an Stelle der Wellenform; in der Ebenen-Leiste ist „Plugin“ gewählt.
- [ ] 117.2 Das Dock höher und breiter ziehen und zwischen Dock und Vollbild-Editor wechseln: Der Editor des Plugins füllt jeweils die Fläche.
- [ ] 117.3 Ebene „Pegel“ wählen: Die Wellenform erscheint. Zurück zu „Plugin“: Der Editor des Plugins ist sofort wieder da, mit unverändertem Inhalt.
- [ ] 117.4 Wiedergabe starten, sodass sie durch den Clip läuft: Die Abspielposition bewegt sich im Editor des Plugins und liegt an derselben Stelle der Aufnahme wie in AF.MIXER. Außerhalb des Clips steht sie.
- [ ] 117.5 Bei angehaltener Wiedergabe in AF.MIXER an eine Stelle im Clip klicken: Die Abspielposition im Plugin springt dorthin.
- [ ] 117.6 Im Plugin eine Note anklicken oder ziehen: Sie ist zu hören. Im Mix ist kurz darauf die geänderte Fassung zu hören; nichts erklingt doppelt.
- [ ] 117.7 „Editor schließen“: Die Wellenform ist wieder da; die Bearbeitung bleibt.
- [ ] 117.8 Schalter „Editor im Dock zeigen“ aus, dann „Editor öffnen“: Der Editor öffnet sich in einem eigenen Fenster; die Ebene „Plugin“ gibt es nicht. Abspielposition und Anspielen funktionieren dort genauso. Schalter wieder ein, „Editor öffnen“: wieder im Dock.
- [ ] 117.9 Einen anderen Clip wählen und zurück: Die Wellenform des Clips ist zu sehen; „Plugin“ zeigt den Editor wieder.
- [ ] 117.10 AF.MIXER mit offenem Editor im Dock beenden: Das Programm schließt ohne Fehlermeldung und ohne hängenden Plugin-Prozess (Task-Manager: kein AF.Mixer.PluginHost mehr).
- [ ] 117.11 Projekt laden, Clip klingt bearbeitet; „Editor öffnen“ zeigt die Bearbeitung (wie in Abnahme 116).

## 118. Audio-Editor: „Im Takt“, Dehn-Art, Tonhöhenkurve, Pinsel

- [ ] 118.1 Einen ungleichmäßig gespielten Audio-Clip (Schlagzeug, Gitarre) öffnen und „Im Takt“ drücken: Die Ebene wechselt zu „Timing“, Marker erscheinen auf dem Raster, der Clip klingt gleichmäßiger. Strg+Z: alles wieder wie gespielt.
- [ ] 118.2 Bei einem Clip ohne erkennbare Anschläge (z. B. eine Fläche) „Im Takt“: In der Statuszeile steht, dass keine Anschläge gefunden wurden; nichts ändert sich.
- [ ] 118.3 Ebene „Timing“: Unter „Dehn-Art“ stehen vier Einträge. Bei einem gedehnten Loop (anderes Tempo als das Stück) nacheinander wählen und abspielen: „Rhythmisch“ klingt bei Schlagzeug knackiger, „Tonal“ bei Gesang/Flächen ruhiger, „Wie Tonband“ ändert die Tonhöhe mit dem Tempo.
- [ ] 118.4 Ebene „Tonhöhe“ bei einer Gesangsaufnahme: In den Balken liegt eine feine Linie, die das Vibrato zeigt. Einen Ton verschieben: Die Linie wandert mit.
- [ ] 118.5 Ebene „Spektrum“: In der Werkzeug-Leiste gibt es „Pinsel“ (in anderen Ebenen nicht). Wählen, über eine helle Stelle malen: Die Spur erscheint in der Akzentfarbe; nach dem Loslassen ist die Stelle im Bild dunkler und beim Abspielen leiser.
- [ ] 118.6 „Pinselgröße“ ändern und erneut malen: Die Spur ist entsprechend dünner oder dicker.
- [ ] 118.7 Strg+Z nimmt den letzten Strich zurück; „Alle Reparaturen entfernen“ alle.
- [ ] 118.8 Ebene wechseln: Das Werkzeug springt auf „Zeiger“ zurück.

## 119. Audio-Editor: Takes in Zeilen, Comping durch Ziehen

- [ ] 119.1 Mit Schleife mehrere Takes aufnehmen (oder einen Clip mit mehreren Takes öffnen): In der Ebenen-Leiste des Audio-Editors gibt es „Takes“. Bei einem Clip mit nur einem Take fehlt der Eintrag.
- [ ] 119.2 „Takes“ wählen: Jeder Take hat eine Zeile mit Namen und Wellenform; die Zeile des spielenden Takes ist über die ganze Länge getönt.
- [ ] 119.3 In der Zeile eines anderen Takes von einer Stelle zu einer anderen ziehen: Während des Ziehens zeigt eine getönte Fläche den Bereich; nach dem Loslassen ist dort diese Zeile getönt und die erste blass. Abspielen: An der Stelle ist der andere Take zu hören.
- [ ] 119.4 Direkt daneben weiterziehen: Die beiden Bereiche werden zu einem.
- [ ] 119.5 In eine blasse Stelle klicken (ohne zu ziehen): Der ganze Abschnitt zwischen zwei Wechseln spielt jetzt diesen Take.
- [ ] 119.6 Doppelklick in eine Zeile: Der ganze Clip spielt diesen Take; nur diese Zeile ist getönt.
- [ ] 119.7 Strg+Z nimmt jeweils einen Schritt zurück. „Ein Take durchgehend“ hebt die Zusammenstellung auf.
- [ ] 119.8 Mit Alt ziehen: Der Bereich rastet nicht auf das Raster.

## 120. ARA im Dock: kein Hänger beim Bearbeiten während der Wiedergabe

- [ ] 120.1 Clip mit ARA-Bindung, Editor im Dock, Wiedergabe in Schleife über den Clip starten. In Melodyne mehrere Noten nacheinander verschieben: AF.MIXER bleibt bedienbar (Menü, Transport, Ebenen wechseln), die Änderungen sind jeweils kurz darauf zu hören.
- [ ] 120.2 Dasselbe, während eine Note noch mit gedrückter Maustaste gehalten wird: kein Hänger.
- [ ] 120.3 Während der Wiedergabe das Dock in der Höhe ziehen: Der Editor des Plugins folgt der Größe.
- [ ] 120.4 Wiedergabe läuft, „Editor schließen“ und „Plugin“ wieder wählen: Der Editor erscheint wieder im Dock.
- [ ] 120.5 Falls es doch hängt: 30 Sekunden warten, ob es weitergeht, dann die Zeilen mit „ARA“ aus diagnose.txt schicken und den Schalter „Editor im Dock zeigen“ ausschalten (eigenes Fenster) – tritt es dort auch auf?

## 121. Projekt öffnen: Anzeige „Projekt wird geöffnet“

- [ ] 121.1 Ein größeres Projekt (mehrere Spuren, Plugins, Audio) über Datei → Öffnen laden: Kurz nach der Auswahl erscheint mittig über dem Hauptfenster die Anzeige mit „Projekt wird geöffnet“, dem Dateinamen und einer laufenden Linie in der Akzentfarbe; der Mauszeiger ist die Sanduhr. Die Linie läuft flüssig, bis das Projekt da ist; dann verschwindet die Anzeige, die Statuszeile zeigt „Geöffnet: …“.
- [ ] 121.2 Ein sehr kleines Projekt öffnen: Es erscheint keine Anzeige (oder nur sehr kurz), nichts flackert.
- [ ] 121.3 Über „Zuletzt geöffnet“ und über die Startseite öffnen: dieselbe Anzeige.
- [ ] 121.4 Helles Design und andere Akzentfarbe: Die Anzeige folgt beidem.
- [ ] 121.5 Einstellungen → „Bewegung reduzieren“ an: Die Linie steht still in der Mitte.
- [ ] 121.6 Eine beschädigte Projektdatei öffnen: Die Anzeige verschwindet, die Statuszeile meldet „Öffnen fehlgeschlagen: …“, das bisherige Projekt bleibt offen.
- [ ] 121.7 Hauptfenster auf einen zweiten Bildschirm schieben und öffnen: Die Anzeige erscheint über dem Hauptfenster, nicht auf dem anderen Bildschirm.

## 122. ARA: kein Stillstand des Plugins beim Bearbeiten während der Wiedergabe

- [ ] 122.1 Clip mit ARA-Bindung, „In Echtzeit mitlaufen“ an, Editor öffnen (im Dock oder im eigenen Fenster). Wiedergabe in Schleife über den Clip, in Melodyne mehrere Minuten lang Noten verschieben, teilen, löschen: Melodyne bleibt bedienbar, die Abspielposition läuft, die Änderungen sind jeweils kurz darauf zu hören.
- [ ] 122.2 Falls Melodyne doch stehen bleibt: die Zeilen mit „ARA“ und „host main thread“ aus %LOCALAPPDATA%\AF.MIXER\diagnose.txt schicken. Dann „In Echtzeit mitlaufen“ ausschalten und „Editor öffnen“: Bearbeiten während der Wiedergabe funktioniert wie in der ersten ARA-Fassung (Abspielposition im Plugin steht, Änderungen kommen nach dem Rechnen an).
- [ ] 122.3 Schalter wieder einschalten, „Editor öffnen“: Die Abspielposition läuft wieder mit; die Bearbeitung ist unverändert da.
- [ ] 122.4 Gegenprobe mit gewöhnlichen VST3-Plugins (Instrument und Effekt): laden, spielen, Editor öffnen, Preset wechseln – alles wie bisher.

## 123. ARA: stehendes Plugin erkennen und neu starten

- [ ] 123.1 Clip mit Melodyne öffnen, abspielen und Noten verschieben, bis Melodyne stehen bleibt. Erwartet: Nach etwa 8 Sekunden zeigt der Bereich „ARA-Plugin“ den Hinweis „Das Plugin antwortet nicht“.
- [ ] 123.2 „Plugin neu starten“ klicken. Erwartet: Melodyne verschwindet nach spätestens 3 Sekunden ohne Task-Manager; AF.MIXER bleibt bedienbar, der Clip klingt mit dem letzten Ergebnis.
- [ ] 123.3 „Editor öffnen“ klicken. Erwartet: Melodyne startet mit dem zuletzt gespeicherten Stand der Bearbeitung.
- [ ] 123.4 Nach einem Stillstand: `%LOCALAPPDATA%\AF.MIXER\diagnose.txt` enthält eine Zeile „plug-in does not answer …“ und `diagnose-host.txt` Zeilen des Hosts aus derselben Minute.
- [ ] 123.5 Denselben Ablauf mit ausgeschaltetem „In Echtzeit mitlaufen“ wiederholen und notieren, ob Melodyne auch dann stehen bleibt.
- [ ] 123.6 Gegenprobe ohne Stillstand: Note verschieben, 1 Sekunde warten. Erwartet: Ergebnis kommt wie bisher von selbst in AF.MIXER an, kein Hinweis „antwortet nicht“.

## 124. ARA: Bearbeiten in Melodyne während der Schleifen-Wiedergabe

- [ ] 124.1 Clip mit Melodyne öffnen („In Echtzeit mitlaufen“ an), Schleife über den Clip setzen, Wiedergabe starten und mindestens zwei Minuten lang Noten verschieben. Erwartet: Melodyne bleibt bedienbar; jede Änderung ist nach etwa einer Sekunde in der Wiedergabe zu hören.
- [ ] 124.2 Dabei prüfen, ob sich die Abspielposition im Melodyne-Editor mitbewegt, und das Ergebnis notieren (ja/nein).
- [ ] 124.3 Bei angehaltener Wiedergabe eine Note anklicken. Erwartet: Das Anspielen der Note ist zu hören.
- [ ] 124.4 Wiedergabe ohne Schleife über das Clip-Ende hinaus laufen lassen und danach weiter bearbeiten. Erwartet: kein Stillstand.
- [ ] 124.5 Sollte Melodyne doch stehen bleiben: Erwartet wird, dass AF.MIXER das Plugin nach etwa 10 Sekunden selbst beendet und im Bereich „ARA-Plugin“ „Plugin unerwartet beendet“ steht; „Editor öffnen“ startet es mit dem letzten Stand.

## 125. ARA: flüssiges Bearbeiten während der Wiedergabe

- [ ] 125.1 Aufnahme mit Melodyne (ARA) öffnen, Echtzeit ein, einen Bereich in der Schleife abspielen.
- [ ] 125.2 Währenddessen in Melodyne Noten ziehen: Die Oberfläche reagiert spürbar gleichmäßiger als zuvor.
- [ ] 125.3 Die Abspielposition in Melodyne läuft weiter mit (in kleinen, gleichmäßigen Schritten) und springt am Schleifenanfang sofort zurück.
- [ ] 125.4 Wiedergabe anhalten und in AF.MIXER an eine andere Stelle klicken: Melodyne zeigt die neue Stelle sofort.

## 126. Audio-Editor: Optik und Aufbau

- [ ] 126.1 Audio-Clip öffnen: Im Kopf sind „Zeiger“ (Symbol) und „Clip“ hervorgehoben. Andere Werkzeuge und Ebenen wählen: Die Hervorhebung folgt; ebenso in der großen Ansicht des Editors.
- [ ] 126.2 „Editor öffnen“ im ARA-Block (Editor im Dock): Im Kopf ist „Plugin“ hervorgehoben.
- [ ] 126.3 Werkzeuge zeigen Symbole (Zeiger, Bereich, Schere; in der Ebene „Spektrum“ zusätzlich Pinsel); die Hilfe nennt beim Überfahren den Namen.
- [ ] 126.4 „Alleine hören“ ist genauso hoch wie „Schleife auf Bereich“ und „Schreiben“.
- [ ] 126.5 Linker Bereich: Texte sind nicht mehr abgeschnitten; der Trenner rechts davon lässt sich ziehen, die Breite bleibt beim Wechsel zwischen Dock und großer Ansicht.
- [ ] 126.6 Der ARA-Block ist als eingelassene Fläche abgesetzt.
- [ ] 126.7 Ebene „Clip“: Dreiecke oben in den Ecken lassen sich leicht greifen und ziehen; die Blende folgt.
- [ ] 126.8 Ebene „Pegel“: Maus über die Linie – ein gefüllter Punkt erscheint; ein Klick setzt genau dort den Punkt. Über einem vorhandenen Punkt erscheint kein zusätzlicher.
- [ ] 126.9 Ebene „Tonhöhe“: Die Schaltfläche heißt „Audio zu MIDI“.

## 127. Audio-Editor: linker Bereich (Variante B)

- [ ] 127.1 Audio-Clip öffnen: Links stehen Name, Datei und Originaltempo, darunter die Abschnitte Ebene (getönt), Clip, Wiedergabe, ARA-Plugin; Ebene und Clip sind aufgeklappt.
- [ ] 127.2 Klick auf eine Kopfzeile klappt auf und zu; der Pfeil dreht sich. Zugeklappt zeigt „Basiswerte“ (bis Abnahme 128: „Clip“) Pegel und Tonhöhe, „Wiedergabe“ z. B. „0 von 3 an“, „ARA-Plugin“ den Namen des gebundenen Plugins.
- [ ] 127.3 Im Kopf die Ebene wechseln: Überschrift, Kurzwert und Inhalt des obersten Abschnitts wechseln mit (Clip, Pegel, Timing, Tonhöhe, Spektrum, Takes, Plugin).
- [ ] 127.4 Alle Schieberegler: Beschriftung links und Wert rechts stehen über dem Regler; kein Text ist abgeschnitten, auch bei schmal gezogenem Bereich.
- [ ] 127.5 Ebene „Timing“: Dehnung und Raster haben die Beschriftung über dem Auswahlfeld.
- [ ] 127.6 Ebene „Plugin“ wählen: Der Abschnitt „ARA-Plugin“ klappt auf.
- [ ] 127.7 Abschnitte auf- und zuklappen, dann zwischen Dock und großer Ansicht wechseln: Der Stand ist derselbe.
- [ ] 127.8 Helles Thema: Die getönte Kopfzeile der Ebene ist gut lesbar.

## 128. Audio-Editor: Abschnitt „Basiswerte“

- [ ] 128.1 Audio-Clip öffnen, Ebene „Clip“: Der oberste Abschnitt heißt „Clip“, der darunter „Basiswerte“ (Pegel, Einblenden, Ausblenden, Tonhöhe).

## 129. Browser: Umbenennen und Ketten speichern

- [ ] 129.1 Browser › Plugins › „Eigene Ketten“ offen lassen, dann einen Effekt am Griff aus der Geräte-Kette hineinziehen: Der Eintrag erscheint sofort und ist gewählt.
- [ ] 129.2 Auf der Karte der Kette „Umbenennen …“: Der neue Name steht in der Liste, die Kette bleibt gewählt. Ein schon vergebener Name bekommt eine Zahl.
- [ ] 129.3 Browser › Loops, eigenen Loop wählen › „Umbenennen …“: Der Loop heißt neu. Mitgelieferte Loops zeigen den Knopf nicht. Ein im Projekt verwendeter Loop meldet in der Statuszeile, dass er seinen Namen behält.
- [ ] 129.4 Dock › Geräte-Kette: Im Kopf steht „Kette speichern“ statt „Vollbild“; in den anderen Dock-Reitern weiter „Vollbild“.
- [ ] 129.5 „Kette speichern“ bei einem Kanal mit Effekten: Der Browser zeigt Plugins › „Eigene Ketten“ mit dem neuen Eintrag. Bei einem Kanal ohne Effekte sagt die Statuszeile, dass es nichts zu speichern gibt.
- [ ] 129.6 Loops ohne eigene Audio-Loops: Der Schalter „Passt zu …“ ist nicht zu sehen; mit eigenen Audio-Loops erscheint er und sortiert Loops anderer Tonart aus.

## 130. Browser: Ablageflächen beim Ziehen

- [ ] 130.1 Eine eigene Kette aus dem Browser ziehen: Das Fenster dunkelt ab; die Spurzeilen (Kopf und Lane) und – bei offener Geräte-Kette – die Ablagefläche dort bleiben hell und gestrichelt gerahmt.
- [ ] 130.2 Über eine Spurzeile fahren: Ihr Rahmen wird durchgezogen und die Fläche leicht getönt. Loslassen weist die Kette zu wie bisher.
- [ ] 130.3 Einen Loop ziehen: zusätzlich sind die Slots des Launchers gerahmt (wenn er zu sehen ist); der Phantom-Clip erscheint wie bisher.
- [ ] 130.4 Mit Esc abbrechen oder außerhalb loslassen: Schleier und Rahmen verschwinden sofort.
- [ ] 130.5 Bei vielen Spuren im Arrangement rollen und erneut ziehen: Rahmen erscheinen nur im sichtbaren Teil der Spurliste, nicht über Lineal oder Dock.
- [ ] 130.6 Helles Thema: Schleier und Rahmen sind gut zu erkennen.

## 131. Browser: Filter für Klänge und Loops

- [ ] 131.1 Browser › Klänge: Unter der Suche steht „Alle · Favoriten · Eigene“ mit Zahlen, darunter „Instrument“ und „Art“, darunter z. B. „744 Klänge“.
- [ ] 131.2 Instrument „AF Mono“ wählen: Die Liste zeigt nur dessen Klänge, das Feld ist gerahmt, „Filter zurücksetzen“ erscheint; im Feld „Art“ zeigen die Zahlen nur noch Klänge des AF Mono.
- [ ] 131.3 Art „Bass“ dazu: nur Bässe des AF Mono. „Filter zurücksetzen“ stellt beide Felder auf „Alle“.
- [ ] 131.4 Einen Klang als Favorit markieren: Die Zahl hinter „Favoriten“ steigt sofort; „Favoriten“ zeigt ihn, auch zusammen mit einem Instrument.
- [ ] 131.5 Die aufgeklappten Felder zeigen Name links und Zahl rechts; Einträge mit 0 stehen blass.
- [ ] 131.6 Browser › Loops: gleiche Dreier-Wahl, Felder „Art“ und „Stil“, darunter „Einfügen als“ mit „Spur entscheidet · Audio · MIDI“.
- [ ] 131.7 Art „Schlagzeug“ und Stil „House“: nur passende Loops; die Trefferzahl stimmt mit der Zahl hinter dem gewählten Stil überein.
- [ ] 131.8 „MIDI“ bei „Einfügen als“: Die Zahlen in den Feldern zählen nur noch Loops mit Noten.
- [ ] 131.9 Sprache umstellen: Feldnamen, Einträge und Arten wechseln die Sprache, die Wahl bleibt.

## 132. Bildschirm-Keyboard und Akkord-Spieler

- [ ] 132.1 Ohne angeschlossenes MIDI-Keyboard starten: Das Bildschirm-Keyboard ist zu sehen. Mit MIDI-Keyboard starten: Es ist aus.
- [ ] 132.2 Alle weißen Tasten tragen unten ihren Namen in Grau, die schwarzen klein darüber bzw. unten; die Buchstaben der Computer-Tasten bleiben gut lesbar.
- [ ] 132.3 Stufe Einsteiger: Rechts neben der Klaviatur steht „Akkorde in <Tonart>“ mit sieben Feldern und dem Schalter „Ein Finger“. In Standard und Experte fehlt der Bereich, die Klaviatur nutzt die volle Breite.
- [ ] 132.4 Ein Feld mit der Maus halten: Der Akkord klingt, das Feld leuchtet, die Tasten des Akkords leuchten auf der Klaviatur; loslassen beendet ihn. Über die Felder gleiten wechselt den Akkord.
- [ ] 132.5 Zifferntasten 1 bis 7 halten die Felder.
- [ ] 132.6 „Ein Finger“ an: Eine Taste der Klaviatur (Maus oder A S D F …) spielt einen Dreiklang; aus: einen einzelnen Ton.
- [ ] 132.7 Tonart des Projekts ändern: Überschrift und Felder wechseln.
- [ ] 132.8 Aufnahme mit dem Akkord-Spieler: Im Clip stehen die Töne der Akkorde.

## 133. Busse: zuordnen, umbenennen, Farbe

- [ ] 133.1 Rechtsklick auf einen Spurkopf › „Einem Bus zuordnen“ › „Neuer Bus“: Ein Bus entsteht, die Spur läuft hinein (Bus-Zeile im Arrangement, Kanalzug im Mixer).
- [ ] 133.2 Rechtsklick auf eine andere Spur › „Einem Bus zuordnen“: Der vorhandene Bus steht in der Liste; wählen leitet die Spur hinein, danach ist er abgehakt.
- [ ] 133.3 „Kein Bus (Master)“ leitet die Spur wieder direkt in den Master.
- [ ] 133.4 Rechtsklick auf den Bus (Mixer oder Bus-Zeile) › „Umbenennen …“: Der neue Name steht im Mixer, im Arrangement und im Untermenü der Spuren.
- [ ] 133.5 Rechtsklick auf den Bus › „Farbe“: Die Farbe des Busses ändert sich, die gewählte ist abgehakt.
- [ ] 133.6 Strg+Z nimmt Farbe und Namen nacheinander zurück.
- [ ] 133.7 Rechtsklick auf „Hall“ im Mixer › „Umbenennen …“ gibt dem Effekt-Bus einen eigenen Namen.

## 134. Eigene Loops: Art und Stil

- [ ] 134.1 Browser › Loops › eigenen Loop wählen › „Umbenennen …“: Die Eingabe zeigt den Namen und darunter die Felder „Art“ und „Stil“, beide anfangs auf „Keine Angabe“.
- [ ] 134.2 Art „Schlagzeug“ und Stil „House“ wählen, Name unverändert, OK: Der Loop erscheint jetzt auch mit den Filtern Art „Schlagzeug“ und Stil „House“; unter „Eigene“ steht er weiterhin.
- [ ] 134.3 Erneut „Umbenennen …“: Die Felder zeigen die zugewiesenen Werte. Namen ändern: Art und Stil bleiben am umbenannten Loop.
- [ ] 134.4 Beide Felder auf „Keine Angabe“: Der Loop erscheint wieder nur unter „Eigene“.
- [ ] 134.5 AF.MIXER neu starten: Die Zuweisung ist noch da.

## 135. LFO in der Effekt-Kette: Anzeige und Entfernen

- [ ] 135.1 Spur wählen, in der Geräte-Kette einen LFO hinzufügen, Ziel „Panorama“: Am Pan-Regler im Mixer wandert ein violetter Punkt um die eingestellte Stellung; der Regler selbst steht still.
- [ ] 135.2 Ziel „Lautstärke“: Am Fader wandert eine violette Marke am Schlitz auf und ab; die Kappe steht still.
- [ ] 135.3 Ziel „Send“ und ein Effektregler (z. B. Filter-Cutoff): wandernder Punkt am jeweiligen Regler.
- [ ] 135.4 Das Ziel am LFO mit ✕ entfernen: Punkt bzw. Marke verschwinden sofort, der Klang wird nicht mehr bewegt. Bewegt er sich doch weiter: bitte notieren, ob Punkt/Marke noch zu sehen sind.
- [ ] 135.5 Ziel wieder zuweisen, dann den ganzen LFO mit ✕ löschen: wie 4.
- [ ] 135.6 LFO mit Effektregler als Ziel, Ziel entfernen: Der Effektregler klingt wieder auf dem eingestellten Wert.
- [ ] 135.7 Wiedergabe angehalten: Punkt und Marke stehen an der Stelle, die der LFO an dieser Position spielt.

## 136. Mixer: Effekt-Displays

- [ ] 136.1 Ansicht „Mixer“, Kanal mit Limiter wählen, Wiedergabe starten: Der Graph des Limiters in der Geräte-Kette unter dem Mixer läuft mit, ebenso die Anzeige der Pegelreduktion.
- [ ] 136.2 Kompressor, EQ (Spektrum) und Hall/Echo zeigen ihre laufenden Bilder ebenfalls.
- [ ] 136.3 Zurück im Arrangement (Dock › Geräte-Kette): alles läuft wie bisher.

## 137. AF GMSynth, Teil 1: Klangerzeugung und Klangbank

- [ ] 137.1 Neue Spur → Instrument „AF GMSynth“: die Spur spielt einen Flügel. Kein Hinweis „Keine Klangbank gefunden“.
- [ ] 137.2 Klangmenü der Spur: 16 Gruppen mit je acht Klängen, danach „Drum Kits“ mit den Schlagzeug-Sets. Ein paar Klänge wählen (Streicher, Bass, Trompete): sie klingen passend und verklingen nach dem Loslassen.
- [ ] 137.3 Ein Schlagzeug-Set wählen: Tasten spielen Schlaginstrumente; die Pianorolle zeigt deren Namen. Geschlossene Hi-Hat beendet die offene.
- [ ] 137.4 Geräte-Karte: „Hall“ aufdrehen → hörbarer Raum; „Chorus“ → breiter; „Helligkeit“ nach links → dunkler; „Ausklang“ nach rechts → längeres Ausklingen.
- [ ] 137.5 Regler „Klang“ drehen: der Klang wechselt (Programm 1–128). Eine Automation auf „Klang“ wechselt den Klang im Stück.
- [ ] 137.6 Vergleich mit Windows: eine MIDI-Datei im Windows-Player und dieselben Noten auf AF-GMSynth-Spuren anhören – auf einem Rechner mit `gm.dls` soll der Grundklang derselbe sein (AF.MIXER mit Hall und in besserer Qualität). Bitte melden, wenn Klänge falsch gestimmt, zu kurz oder stumm sind.
- [ ] 137.7 Projekt speichern, schließen, öffnen: Klang und Regler sind erhalten.
- [ ] 137.8 MIDI-Export eines Projekts mit AF-GMSynth-Spuren: die Datei enthält die gewählten Programme; Schlagzeug liegt auf Kanal 10.
- [ ] 137.9 Der Installer bzw. Ausgabeordner enthält `Sounds\GM\FluidR3Mono_GM.sf3` und `FluidR3Mono_License.md`.
- [ ] 137.10 Sampler: eine `.sf3`-Datei laden → sie spielt.

## 138. AF GMSynth, Teil 2: Editor

- [ ] 138.1 AF-GMSynth-Spur → Editor öffnen: Kopf mit Klangbank, links 18 Gruppen, in der Mitte acht Klänge der Gruppe „Klaviere“, rechts die Schieberegler. Bitte ansehen: passt Aufbau und Aussehen zum Entwurf?
- [ ] 138.2 Gruppe „Streicher“ → „Violine“ anklicken: der Klang wird kurz angespielt, die Spur spielt Violine, unten steht „041  Violine“. Strg+Z stellt den Flügel wieder her.
- [ ] 138.3 Pfeile neben „Anspielen“: schrittweise durch die Klänge; die Gruppe links folgt.
- [ ] 138.4 Suchfeld „bass“: Treffer aus allen Gruppen. Eine Gruppe anklicken leert die Suche.
- [ ] 138.5 Hall, Helligkeit, Ausklang verstellen: hörbar; die Regler der Geräte-Karte zeigen dieselben Werte. Danach einen anderen Klang im Editor wählen: die Werte bleiben.
- [ ] 138.6 Stern an zwei Klängen setzen → Gruppe „Favoriten“ zeigt genau diese. AF.MIXER neu starten: die Favoriten sind noch da.
- [ ] 138.7 Klangbank-Auswahl: zwischen „Windows-Klangsatz“ und „AF.MIXER-Bank“ wechseln – alle AF-GMSynth-Spuren des Projekts klingen danach mit der anderen Bank. Beim Windows-Klangsatz steht der Hinweis zu den Rechten.
- [ ] 138.8 „Bank laden …“ mit einer eigenen SF2-, SF3- oder DLS-Datei: sie spielt, steht in der Auswahl und nach Speichern/Öffnen wieder im Projekt. Eine Datei, die keine Bank ist: Hinweis in der Statuszeile, nichts ändert sich.
- [ ] 138.9 Bank-Datei umbenennen und Projekt öffnen: Hinweis im Editor, die Spuren spielen mit der Vorgabe weiter.
- [ ] 138.10 Betriebsart „Wie Windows“: gedeckter, trocken, bei dichten Stücken fallen Stimmen weg. Zurück auf „Modern“.
- [ ] 138.11 Schlagzeug-Set wählen: unter der Liste erscheinen die Schlaginstrumente; ein Klick spielt sie an.
- [ ] 138.12 Stufe Einsteiger: nur Klangwahl, Hall, Helligkeit, Lautstärke. Stufe Profi: Feinstimmung, Bank MSB/LSB, Lesart, Stimmen, „Bank darüberlegen …“.
- [ ] 138.13 Profi → „Bank darüberlegen …“ mit einer kleinen Bank: ihre Klänge ersetzen die gleichen Programme, der Rest kommt aus der Bank darunter. Im Stapel entfernen: alles wie vorher.

## 139. AF GMSynth, Teil 3: MIDI-Import und Bank-Dateien

- [ ] 139.1 Eine General-MIDI-Datei importieren (Datei-Menü oder in die Spuren ziehen): die Frage „Welche Klänge?“ erscheint. „Klänge der Datei beibehalten“ wählen: je Kanal eine AF-GMSynth-Spur, Schlagzeug rot. Abspielen: Besetzung und Mischung wie in der Datei.
- [ ] 139.2 Vergleich: dieselbe Datei im MIDI-Player von Windows und in AF.MIXER (Klangbank „Windows-Klangsatz“, Betriebsart „Wie Windows“) – der Klang soll sich gleichen. Unterschiede bitte nennen (Klang, Kanal, Stelle).
- [ ] 139.3 Lautstärke, Panorama, Hall und Chorus der Spuren entsprechen der Datei (z. B. eine Spur ganz links, eine mit viel Hall).
- [ ] 139.4 Eine Datei mit Programmwechsel im Stück: die Spur hat eine Automation „Klang“, der Klang wechselt an der richtigen Stelle.
- [ ] 139.5 Import wiederholen und „AF-Instrumente zuordnen“ wählen: Spuren wie früher (AF Keys, AF Mono …). Beim nächsten Import ist diese Wahl vorgewählt.
- [ ] 139.6 Import abbrechen (Esc in der Frage): es entsteht keine Spur.
- [ ] 139.7 Strg+Z nach einem Import: alle importierten Spuren verschwinden.
- [ ] 139.8 Eine XG- oder GS-Datei mit Variationen: die Spuren tragen die Variation (z. B. „Bank 8“), sofern die Bank sie hat; sonst spielt der Grundklang mit Hinweis an der Spur.
- [ ] 139.9 Eine `.dls`-Datei aus dem Explorer auf eine beliebige Spur ziehen: die Spur wird AF GMSynth, die Statuszeile nennt die neue Klangbank, alle AF-GMSynth-Spuren spielen mit ihr.
- [ ] 139.10 Eine `.sf2`-Datei auf eine AF-GMSynth-Spur ziehen: sie wird Klangbank des Projekts. Dieselbe Datei auf eine AF-Keys-Spur: der Sampler lädt sie wie bisher.
- [ ] 139.11 Projekt mit AF-GMSynth-Spuren als MIDI exportieren und wieder importieren („Klänge beibehalten“): dieselben Klänge und Sets.

## 140. Songübersicht-Kopf und Plugin-Seite des Browsers

- [ ] 140.1 Ansicht → Songübersicht ein: links neben der Übersicht stehen Titel, Spuren und Eckdaten; die Tasten sitzen darunter, mittig neben der Zeitleiste. Bitte ansehen: passt Höhe und Abstand, wird nichts abgeschnitten?
- [ ] 140.2 Spur hinzufügen oder löschen, Tempo oder Tonart ändern: die Angaben folgen nach kurzer Zeit.
- [ ] 140.3 Spurköpfe schmal ziehen: lange Titel und Zeilen enden mit „…“, nichts läuft über.
- [ ] 140.4 Songübersicht aus: die Zelle zeigt nur die Tasten, wie vorher.
- [ ] 140.5 Browser → Plugins: oben „Plugins n“ und „Eigene Ketten n“. Bei „Plugins“ darunter die vier Filter; „Alle“ zeigt alle Plugins.
- [ ] 140.6 „Eigene Ketten“ wählen: die Filter verschwinden, die Liste zeigt nur die eigenen Ketten. Zurück zu „Plugins“: der vorher gewählte Filter (z. B. „Effekte“) ist wieder aktiv.
- [ ] 140.7 Einen Effekt aus der Geräte-Kette in den Browser ziehen: die Seite springt auf „Eigene Ketten“, die Zahl steigt um eins.

## 141. ASIO mit nur einer Abtastrate

- [ ] 141.1 Audio-Einstellungen → Treiber ASIO, dein 44,1-kHz-Treiber: Unter „Abtastrate“ stehen die Raten, die der Treiber meldet. „Automatisch“ oder „44 100 Hz“ wählen → Ton läuft, unten rechts steht 44,1 kHz.
- [ ] 141.2 Absichtlich „48 000 Hz“ wählen (falls angeboten): AF.MIXER startet den Treiber trotzdem mit 44,1 kHz; die Statuszeile sagt es. Kein Wechsel auf das Windows-Standardgerät.
- [ ] 141.3 Ein Projekt abspielen: Tonhöhe und Tempo stimmen (nicht zu tief oder zu langsam).
- [ ] 141.4 Bitte melden, falls der Treiber gar nicht startet – mit dem genauen Text der Meldung.

## 142. Mixer im Detailbereich: Hintergrund

- [ ] 142.1 Detailbereich: zwischen „Mixer“ und „Geräte-Kette“ wechseln – der Hintergrund ist derselbe. Bitte ansehen, ob sich die Kanalzüge noch gut abheben.
- [ ] 142.2 Mixer als Vollansicht: Hintergrund wie bisher.

## 143. ASIO: genauere Meldung bei abgelehnter Abtastrate

- [ ] 143.1 Audio-Einstellungen → Realtek ASIO wählen: Die Meldung enthält jetzt „Driver reports: running at … Hz; rates it accepts: …“. Bitte den ganzen Text schicken.
- [ ] 143.2 Dasselbe noch einmal, nachdem alle anderen Programme mit Ton geschlossen sind (Browser, Player) – ändert sich die Meldung?
- [ ] 143.3 Ein anderer ASIO-Treiber (falls vorhanden) startet wie bisher.

## 144. Clip-Launcher: Ziehen zwischen Arrangement und Launcher

- [ ] 144.1 Clip-Launcher einblenden. Einen Noten-Clip in einer Instrument-Spur anfassen und auf einen leeren Slot derselben oder einer anderen Instrument-Spur ziehen: Der Slot leuchtet auf, nach dem Loslassen liegt der Clip im Slot und weiterhin unverändert im Arrangement.
- [ ] 144.2 Denselben Clip über einen Slot einer Audiospur halten: kein Aufleuchten, Loslassen ändert nichts (der Clip springt an seinen Platz zurück).
- [ ] 144.3 Einen belegten Slot anfassen und in die Spur ziehen: Das Phantom folgt der Maus und rastet ein; nach dem Loslassen liegt dort eine Kopie, der Slot ist weiter belegt. Mit Alt ohne Raster.
- [ ] 144.4 Einen Noten-Slot über eine Audiospur ziehen: kein Phantom, Ablegen nicht möglich.
- [ ] 144.5 Einen belegten Slot auf einen anderen Slot ziehen: Der Clip wird kopiert; ein belegter Ziel-Slot wird ersetzt.
- [ ] 144.6 Slot nur anklicken (nicht ziehen): Der Clip startet wie bisher; Doppelklick öffnet ihn im Editor.
- [ ] 144.7 Strg+Z nimmt jede dieser Ablagen einzeln zurück.
- [ ] 144.8 Clip aus der Spur ziehen und Esc drücken, während er über einem Slot schwebt: Der Slot hört auf zu leuchten, nichts wird abgelegt.

## 145. Mixer: Bus auswählen zeigt seine Effekte

- [ ] 145.1 Eine Spur in einen neuen Gruppenbus leiten. Im Mixer (Vollansicht, Effekt-Kette darunter sichtbar) auf den Kanalzug des Busses klicken – irgendwo, nicht nur auf die Effekte-Taste: Die Effekt-Kette zeigt den Bus, sein Kanalzug hat den Akzent-Rahmen.
- [ ] 145.2 Einen Effekt in die Kette legen: Er erscheint im Kanalzug des Busses, nicht in einer Spur.
- [ ] 145.3 Auf Hall, Echo und Master klicken: Die Kette wechselt jeweils; die Markierung wandert mit.
- [ ] 145.4 Auf einen Spur-Kanalzug klicken (auch die schon gewählte Spur): Die Kette zeigt wieder die Spur, der Bus ist nicht mehr markiert.
- [ ] 145.5 Dasselbe im Mixer des Detailbereichs: Bus anklicken, zum Reiter mit der Effekt-Kette wechseln – sie zeigt den Bus.
- [ ] 145.6 Fader, Pan, Stumm und Solo des Busses lassen sich weiter normal bedienen; Rechtsklick öffnet weiter das Menü.
- [ ] 145.7 Im Arrangement auf den Kopf einer Bus-Zeile klicken: Die Effekt-Kette zeigt den Bus; Auf-/Zuklappen und Ziehen der Zeile gehen weiter.

## 146. Effekt-Kette: MIDI-Effekte vor dem Instrument

- [ ] 146.1 Instrument-Spur wählen, Effekt-Kette öffnen: Von links nach rechts stehen MIDI-Effekte, Humanizer, Groove, Arpeggiator, dann die Instrument-Karte, danach Modulatoren und die Effekte.
- [ ] 146.2 Zwischen allen Karten steht ein Pfeil; nach dem Arpeggiator zeigt er auf das Instrument, nach dem Instrument auf die Modulatoren bzw. Effekte.
- [ ] 146.3 MIDI-Effekt-Karten auf- und zuklappen: Die Instrument-Karte rückt mit, nichts überlappt.
- [ ] 146.4 Arpeggiator einschalten und spielen: klingt wie vorher.
- [ ] 146.5 Bus oder Master wählen: keine MIDI-Karten und keine Instrument-Karte, nur die Effekte.

## 147. Menü Projekt: Zuletzt verwendete

- [ ] 147.1 Projekt → Zuletzt verwendete: Die zuletzt geöffneten oder gespeicherten Projekte stehen nummeriert da, das aktuelle ganz oben; höchstens zehn.
- [ ] 147.2 Einen Eintrag anklicken: Das Projekt wird geöffnet und steht danach an erster Stelle.
- [ ] 147.3 Menü mit Alt+P öffnen, „Zuletzt verwendete“ wählen und eine Ziffer drücken: Das Projekt mit dieser Nummer wird geöffnet.
- [ ] 147.4 Ein Projekt mit Unterstrich im Namen (z. B. „Mein_Song“) speichern: Im Menü steht der Name vollständig.
- [ ] 147.5 Zwei Projekte mit gleichem Namen in verschiedenen Ordnern: Hinter dem Namen steht jeweils der Ordner.
- [ ] 147.6 Eine Projektdatei im Explorer umbenennen: Ihr Eintrag ist ausgegraut.
- [ ] 147.7 „Liste leeren“: Danach steht nur „(noch keine Projekte)“ da; die Startseite zeigt ebenfalls keine mehr.

## 148. Windows-Build auf GitHub

- [ ] 148.1 Auf GitHub den Reiter „Actions“ öffnen: Der Lauf „Windows-Build“ zu diesem Commit ist grün.
- [ ] 148.2 Im Lauf den Schritt „Tests ausführen“ öffnen: Alle Tests bestanden; die Plugin-Tests werden unter Windows übersprungen (sie brauchen einen C-Compiler).
- [ ] 148.3 Unten im Lauf liegt das Artefakt „testergebnisse“ (tests.trx); es lässt sich in Visual Studio öffnen.
- [ ] 148.4 Einen weiteren Push machen, während ein Lauf noch läuft: Der alte Lauf wird abgebrochen, der neue startet.

## 149. Speichern: zwei Speichervorgänge zugleich

- [ ] 149.1 Neues Projekt über den Assistenten anlegen und direkt danach Strg+S drücken: Die Statuszeile meldet „Gespeichert“, nicht „Speichern fehlgeschlagen“.
- [ ] 149.2 Im Projektordner liegen danach nur die Projektdatei und die Unterordner – keine Dateien mit der Endung .tmp.
- [ ] 149.3 Auf GitHub unter „Actions“ ist der Lauf „Windows-Build“ zu diesem Commit grün.

## 150. „Bitte warten“ bei länger dauernden Aktionen

- [ ] 150.1 Ein Projekt mit vielen Spuren öffnen (z. B. ein Beispiel). Eine Spur löschen und die Rückfrage bestätigen: Über dem Hauptfenster erscheint „Spur löschen“ mit der Zeile „Einen Moment bitte – Spuren, Instrumente und Effekte werden neu angelegt.“; die Linie läuft. Danach verschwindet die Anzeige.
- [ ] 150.2 Strg+Z: Die Anzeige heißt „Rückgängig: Spur löschen“. Strg+Y: „Wiederholen: Spur löschen“.
- [ ] 150.3 Eine Spur hinzufügen, einen Gruppenbus anlegen und wieder löschen: jeweils die Anzeige mit dem Namen des Schritts (bei sehr schnellem Rechner evtl. gar keine – das ist gewollt).
- [ ] 150.4 Ein Beispielprojekt laden: „Projekt wird geladen“ mit dem Namen des Beispiels.
- [ ] 150.5 Projekt öffnen (Strg+O): weiterhin „Projekt wird geöffnet“, nur eine Anzeige, nicht zwei übereinander.
- [ ] 150.6 Einstellungen → „Bewegung reduzieren“ an: Die Anzeige erscheint, die Linie steht still.
- [ ] 150.7 Die Anzeige liegt mittig über dem Hauptfenster, auch wenn es nicht maximiert ist oder auf einem zweiten Bildschirm liegt. Sie nimmt keinen Fokus und lässt sich nicht anklicken.
- [ ] 150.8 Programmstart: kein „bitte warten“ (dafür gibt es den Startbildschirm).

## 151. ARA: alte Ergebnisse werden gelöscht

- [ ] 151.1 Einen Audio-Clip an ein ARA-Plugin binden und im Plugin mehrmals etwas ändern. Im Audio-Ordner des Projekts (bzw. %LOCALAPPDATA%\AF.MIXER\Recordings bei ungespeicherten Projekten) liegt danach nur die jeweils neueste Datei „ARA … .wav“, keine älteren.
- [ ] 151.2 Wiedergabe läuft dabei: Der Wechsel auf das neue Ergebnis klingt ohne Aussetzer.

## 152. Gitarren-Effekte: Overdrive, Distortion, Verstärker, Wah

- [ ] 152.1 Spur mit Gitarre (Audiospur oder Aufnahme) wählen, „Effekt hinzufügen“: Overdrive, Distortion, Verstärker und Wah stehen hinter „Sättigung“ im Menü.
- [ ] 152.2 Overdrive einfügen: Die Karte zeigt links die Kennlinie, rechts einen Sinus davor und danach. Den Punkt nach links ziehen: Antrieb steigt, die Kurve wird flacher. Beim Abspielen läuft ein Punkt auf der Kennlinie mit.
- [ ] 152.3 Vorlage „Sauberer Booster“: Der Klang wird lauter, aber nicht verzerrt.
- [ ] 152.4 Distortion: Zwischen Silizium, Germanium und LED umschalten – die Kennlinie ändert sich sichtbar, der Klang hörbar. „Tiefen“ herunter: straffer, weniger Bass.
- [ ] 152.5 Verstärker einfügen: links der Lautsprecher mit Mikrofon-Punkt, rechts der Frequenzgang. Den Punkt zum Rand ziehen: Die Kurve fällt in den Höhen, der Klang wird weicher. Box „Aus“: Lautsprecher blass, kein Punkt, Klang deutlich heller und kratziger.
- [ ] 152.6 Gain von 0 auf 100 % drehen: Der Klang wird verzerrter, aber nicht wesentlich lauter. Modell „Bass“ mit einer Bassspur: volle Tiefen.
- [ ] 152.7 Wah einfügen: Den Punkt in der Anzeige hin- und herziehen – der typische „Wa-Wa“-Klang. Den Pedal-Regler einem MIDI-Regler zuweisen (Rechtsklick → MIDI-Lernen) und mit einem Expression-Pedal spielen.
- [ ] 152.8 Wah, Steuerung „Hüllkurve“: Hart anschlagen öffnet das Filter, leise spielen lässt es zu; violett zeigt die Bewegung. Steuerung „Takt“ bei laufender Wiedergabe: Das Filter wippt im eingestellten Notenwert.
- [ ] 152.9 Die vier Effekte haben in der Effekt-Kette eigene Symbole (zugeklappte Karte prüfen).
- [ ] 152.10 Projekt mit den vier Effekten speichern, schließen, wieder öffnen: alle Einstellungen sind wieder da.

## 153. Hintergrundarbeit nur auf Wunsch

- [ ] 153.1 Mit alten Einstellungen starten: Einstellungen → Erweitert → „Vorausberechnung“ und „Ausführliches Diagnoseprotokoll“ sind aus (neu installiert: siehe 199).
- [ ] 153.2 %LOCALAPPDATA%\AF.MIXER\diagnose.txt löschen, Programm starten, arbeiten: Die Datei entsteht nicht (außer bei einem Fehler).
- [ ] 153.3 Protokoll einschalten, ein Plugin laden: diagnose.txt enthält Einträge; ausschalten: keine neuen Einträge mehr.
- [ ] 153.4 Vorausberechnung einschalten, Programm neu starten: bleibt eingeschaltet.
- [ ] 153.5 Arrangement-Ansicht, ein größeres Projekt abspielen, Clips verschieben und Noten bearbeiten: spürbar flüssiger als vorher.
- [ ] 153.6 In den Mixer wechseln, einige Sekunden abspielen: Mix-Vorschläge erscheinen wie gewohnt.
- [ ] 153.7 Tooltips der Kontexthilfe erscheinen weiterhin beim Verweilen, verschwinden beim Klicken.

## 154. Drum-Editor: Auswahl, Zwischenablage und Spur-Befehle

- [ ] 154.1 Drum-Clip öffnen, Umschalt gedrückt halten und einen Rahmen über einige Schläge ziehen: Sie bekommen einen Rahmen, die Fußzeile zeigt „n Schläge ausgewählt“.
- [ ] 154.2 Umschalt+Klick auf einen ausgewählten Schlag: er fällt aus der Auswahl. Esc: Auswahl weg.
- [ ] 154.3 Ausgewählte Schläge ziehen: gestrichelte Vorschau folgt; loslassen verschiebt. Nach oben/unten in einen anderen Sound ziehen: Schläge wechseln den Sound. Mit gedrückter Alt-Taste ziehen: Kopie, Original bleibt; das Hauptmenü öffnet sich dabei nicht.
- [ ] 154.4 Über den Rand ziehen: Vorschau rot, loslassen ändert nichts.
- [ ] 154.5 Strg+Pfeile: Auswahl wandert schrittweise bzw. in den Sound darüber/darunter.
- [ ] 154.6 Strg+C, Markierung (Pfeiltasten) woandershin, Strg+V mehrmals: Muster wird aneinandergereiht. In einem anderen Drum-Clip Strg+V: geht ebenfalls.
- [ ] 154.7 Strg+D: Auswahl erscheint direkt dahinter; am Clip-Ende wächst der Clip.
- [ ] 154.8 Werkzeug „Auswählen“ (V) einschalten: Ziehen über leere Felder zieht Rahmen, Klick wählt einen Schlag; B schaltet zurück auf Malen.
- [ ] 154.9 Rechtsklick auf einen Zeilenkopf: alle Befehle vorhanden; „Tauschen mit → Clap“, „Alle Schläge entfernen“, „Drehen“ wirken wie beschrieben. Ein Zeilenkopf auf einen anderen gezogen verschiebt die Schläge, mit Strg kopiert.
- [ ] 154.10 Strg+Klick auf einen Zeilenkopf wählt alle Schläge des Sounds.
- [ ] 154.11 Mehrere Schläge auswählen, in der Werte-Spur Anschlag an einem ausgewählten Schlag ziehen: alle ausgewählten werden mit lauter/leiser.
- [ ] 154.12 „Takt wiederholen“: der Takt an der Markierung füllt den Rest des Clips.
- [ ] 154.13 Strg+Z nach jeder Aktion: genau ein Schritt zurück, der Verlauf zeigt den Namen der Aktion.

## 155. Gleichzeitiges Speichern

- [ ] 155.1 Projekt mit vielen Spuren öffnen, Strg+S drücken, während das automatische Sichern läuft (oder mehrmals schnell hintereinander Strg+S): keine Fehlermeldung, die Datei ist vollständig.

## 156. Audio-Clips dehnen und stauchen

- [ ] 156.1 Audio-Clip im Arranger wählen: oben rechts erscheint ein kleiner Griff mit Doppelpfeil (bei sehr schmalen Clips nicht).
- [ ] 156.2 Griff nach rechts ziehen: Clip und Wellenform werden länger, daneben die Anzeige „×1,25 · 2 Takte → 2,5 Takte · Automatisch · Tonhöhe bleibt“. Loslassen: Kennzeichen im Clip-Kopf, kurz ein dünner Balken; abspielen – langsamer, gleiche Tonhöhe.
- [ ] 156.3 Alt gedrückt halten und den rechten Rand ziehen: gleiches Verhalten. Nach dem Loslassen von Alt öffnet sich das Hauptmenü nicht.
- [ ] 156.4 Alt + linken Rand ziehen: der Anfang wandert, das Ende bleibt stehen.
- [ ] 156.5 Umschalt beim Ziehen: ohne Raster. Sehr weit ziehen: Faktor bleibt bei ×4, Anzeige farbig mit Hinweis.
- [ ] 156.6 Ohne Alt am Rand ziehen: kürzt wie bisher (kein Dehnen).
- [ ] 156.7 Rechtsklick → Dehnen → „Doppelte Geschwindigkeit“, „Auf ganze Takte anpassen“, „Auf Loop-Bereich dehnen“ (Loop setzen), „Originallänge“, Dehn-Art „Band“ (Tonhöhe ändert sich mit).
- [ ] 156.8 Inspector: Faktor „150“ eingeben und Tab: Clip wird 1,5-mal so lang. −/+ ändern um einen Schlag. „Erkennen“ bei einem Loop mit anderem Tempo: Quelltempo erscheint, der Loop passt sich an.
- [ ] 156.9 Strg+Z nach jeder Aktion: genau ein Schritt („Clip dehnen“) zurück; der Inspector zeigt sofort die alten Werte.
- [ ] 156.10 Projekt speichern und neu laden: Dehnung bleibt erhalten.

## 157. Startseite: Leeres Projekt

- [ ] 157.1 Startseite (Strg+N): unten „Leeres Projekt“ sichtbar, in allen drei Stufen.
- [ ] 157.2 Klick: Startseite schließt, Arrangement ohne Spuren, Titel „Leeres Projekt“; im Arbeitsordner liegt der Ordner „Leeres Projekt“ mit Projektdatei.
- [ ] 157.3 Nochmals Strg+N → „Leeres Projekt“: „Leeres Projekt 2“ in eigenem Ordner; das vorige Projekt wurde gesichert.
- [ ] 157.4 „+ Spur hinzufügen“ funktioniert wie gewohnt.

## 158. Vorausberechnung: Änderungsstand, Freeze-Symbol, Prüfabstand

- [ ] 158.1 Einstellungen → Erweitert → Engine: „Vorausberechnung“ einschalten; darunter „Prüfen alle 10 s“ (Regler 2 … 120 s, nur bei eingeschalteter Vorausberechnung bedienbar).
- [ ] 158.2 Projekt mit mehreren MIDI-Spuren abspielen, eine Spur gewählt lassen: nach etwa 10–20 s erscheint bei den anderen Spuren ❄ vor dem Namen. Hilfe (Maus über ❄): erklärt die Vorausberechnung.
- [ ] 158.3 Eine Spur mit ❄ anklicken: ❄ verschwindet sofort.
- [ ] 158.4 Bei einer nicht gewählten Spur mit ❄ im Arranger einen Clip verschieben: ❄ verschwindet sofort, der Klang folgt der Änderung; nach der nächsten ruhigen Runde kommt ❄ wieder.
- [ ] 158.5 Mit eingeschalteter Vorausberechnung Noten bearbeiten, Clips schieben, Regler drehen: kein Ruckeln mehr wie früher.
- [ ] 158.6 Prüfabstand auf 2 s stellen: ❄ erscheint entsprechend schneller.

## 159. Version 1.2.0

- [ ] 159.1 Hilfe → Über AF.MIXER: „Version 1.2.0“; „Kopieren“ liefert „AF.MIXER 1.2.0+…“.
- [ ] 159.2 Startbild beim Programmstart zeigt „Version 1.2.0“.
- [ ] 159.3 Release-Build mit Installer: artifacts\installer enthält AF.MIXER-1.2.0-setup-x64.exe und AF.MIXER-1.2.0-win-x64-portable.zip; die Setup-Datei zeigt in den Eigenschaften die Version 1.2.0.

## 160. Startseite: Leeres Projekt als Eintrag

- [ ] 160.1 Startseite (Strg+N): In „Neues Projekt“ steht als letzter Eintrag „Leeres Projekt“ mit Dokument-Symbol und „Keine Spuren · 4/4 · 120 BPM“; die Fußzeile zeigt nur noch „Eigenes Projekt …“, „Öffnen …“ und „Schließen“.
- [ ] 160.2 Klick auf „Leeres Projekt“: Startseite schließt, Arrangement ohne Spuren, eigener Ordner „Leeres Projekt“ im Arbeitsordner.
- [ ] 160.3 „?“ in der Zeile öffnet die Hilfe „Erste Schritte“; mit eingeschaltetem „Mit Lernpfad starten“ startet der Lernpfad „Erster Song“.

## 161. AF Mono klingt fetter

- [ ] 161.1 AF Mono mit „Warmer Bass“ auf C1–C2 spielen: deutlich mehr Grundton und Druck als vorher, ohne Übersteuerungsknacken.
- [ ] 161.2 Neue Presets „Fetter Bass“ und „Gefahrener Bass“ in der Kategorie Bass auswählen und anspielen; Lautstärke entspricht den anderen Bass-Presets.
- [ ] 161.3 Eigenen Klang mit Oszillator 1 Sägezahn und Oszillator 2 Rechteck (gleiche Oktave) bauen: der Ton wird mit dem zweiten Oszillator voller und lauter, nicht dünner.
- [ ] 161.4 Mixer-Drive und Filter-Drive aufdrehen: Klang wird dichter und knurriger, der Ausgangspegel bleibt unter 0 dBFS.
- [ ] 161.5 Ein bestehendes Projekt mit AF Wave öffnen: klingt unverändert.

## 162. AF Poly klingt fetter (P-5, JP-8, OB-X)

- [ ] 162.1 AF Poly, Modell P-5: Oszillator 1 Säge und Puls gemischt anspielen – deutlich hohler und kräftiger als Säge allein.
- [ ] 162.2 Oszillator 2 zuschalten (Säge, leicht verstimmt): der Klang wird lauter und dichter, nicht gleich laut.
- [ ] 162.3 Filter-Drive aufdrehen: der Klang wird dichter und knurriger statt leiser.
- [ ] 162.4 Neue Klänge „Hohler Bass“ (Bass) und „Fettes Brass“ (Brass) auswählen; Lautstärke wie die übrigen Klänge der Kategorie.
- [ ] 162.5 Einen Juno-60-Klang spielen: klingt wie bisher.
- [ ] 162.6 16-stimmige Akkorde mit voller Resonanz: kein Knacken, keine Aussetzer.

## 163. Bisheriger Spielplatz entfernt

- [ ] 163.1 Projekt-Menü öffnen: kein Eintrag „Spielplatz“ mehr.
- [ ] 163.2 Startseite: sechs Ziele, „Einfach spielen“ fehlt; „Leeres Projekt“ steht weiterhin zuletzt.
- [ ] 163.3 Befehlssuche (Strg+K) nach „Spielplatz“: kein Treffer.
- [ ] 163.4 Stufe Experte, Clip-Launcher öffnen (Alt+L): funktioniert wie bisher.

## 164. Spielplatz – live spielen mit Klangkörpern, Loops und Szenen

- [ ] 164.1 Ansichtsleiste: „Spielplatz“ neben Mixer anklicken (oder Strg+7): Bühne mit vier Klangkörpern (Schlagzeug, Bass, Akkorde, Fläche), oben die Szenen „Intro“ und „Groove“, es klingt noch nichts.
- [ ] 164.2 Taste 2 drücken (oder „Groove“ anklicken): zum nächsten Takt setzen die Loops ein; die Perlen leuchten, der Punkt läuft im Takt um, die Kreise glimmen mit dem Pegel.
- [ ] 164.3 Einen Klangkörper ziehen: nach links/rechts wandert er im Stereobild, nach oben wird er leiser und halliger; Mausrad ändert die Größe/Lautstärke.
- [ ] 164.4 Tab/Umschalt+Tab wechselt den gewählten Körper (gestrichelter Ring); F1–F8 schalten seine Plätze zum nächsten Takt, Umschalt+F-Taste spielt nur diesen Platz; ein vierter Platz wird abgelehnt (Hinweis in der Statuszeile).
- [ ] 164.5 Reiter Spielen: Y … K bzw. Klick auf die Tasten spielt nur Töne der Tonart, helle Tasten passen zum Akkord; Ziehen mit gedrückter Maus gleitet. Etwas spielen, dann Leertaste („Das war gut!“): ein neuer Loop „Gefangen …“ liegt im nächsten freien Platz und läuft zum nächsten Takt mit.
- [ ] 164.6 Reiter Loops: Karte anklicken schaltet, Umschalt+Klick nur diese; „Energie“ schaltet die Schwelle, „Stumm“, „Leeren“, „Behalten“ (danach unter „Meine Loops“ sichtbar, auch in einem anderen Projekt). Aus „Werks-Loops“ mit Doppelklick einen Loop auf einen freien Platz legen; Klang über „Klang“ wechseln – laufende Loops spielen weiter.
- [ ] 164.7 Reiter Sequenz („Bearbeiten“ bzw. „Zeichnen“ an einer Karte): Klick setzt/löscht Noten, Ziehen verschiebt (auch in der Höhe), rechter Rand ändert die Länge; Anschlag ziehen, Wahrscheinlichkeit und Gleiten anklicken; Länge 1/2/4/8, Swing, Würfeln, halbe/doppelte Zeit, ←/→, Rückgängig. Pfeile + Enter, Umschalt+Pfeil, Entf und Strg+Z funktionieren mit der Tastatur. Änderungen klingen ab dem nächsten Durchlauf.
- [ ] 164.8 Energie-Regler bzw. Bild auf/ab: Plätze mit Energieschwelle gehen ein und aus; Bild auf gedrückt halten (oder „Halten: Aufbau“) lässt einen Filter steigen, Loslassen bringt den Drop.
- [ ] 164.9 „+ Szene merken“, dann andere Plätze schalten und die neue Szene starten: die gemerkten Plätze, Energie und Aufstellung kehren über die Übergangstakte zurück; Enter startet die nächste Szene.
- [ ] 164.10 Strg+R: Audiospur „Spielplatz“ wird angelegt und nimmt auf; nochmals Strg+R beendet. Der Clip liegt ohne Versatz im Takt und klingt beim Abspielen genau wie gespielt (kein doppelter Ton während der Aufnahme).
- [ ] 164.11 „Letzte 60 s sichern“: ein Clip „Spielplatz …“ liegt hinten in der Spur „Spielplatz“ und beginnt kurz vor dem ersten Ton.
- [ ] 164.12 Aufnahmefenster einer anderen Audiospur öffnen: Seite „Spielplatz“ zeigt „Spielplatz – Gesamt“ und jeden Klangkörper mit Pegel; Auswahl übernimmt die Quelle ohne Mithören.
- [ ] 164.13 MIDI-Keyboard anschließen: im Spielplatz spielt es den gewählten Körper; im Arrangement wieder die Spuren.
- [ ] 164.14 Während Loops laufen, über das Menü eine Spur hinzufügen: nach dem kurzen Neuaufbau laufen dieselben Plätze im Takt weiter, die letzten 60 s bleiben sicherbar.
- [ ] 164.15 Projekt speichern, schließen, wieder öffnen: Körper, Plätze, Szenen, Energie und Aufstellung sind wieder da.
- [ ] 164.16 Sprache umschalten: alle Texte im Spielplatz wechseln.

## 165. Deutsch: Loop statt Schleife

- [ ] 165.1 Sprache Deutsch: Transportleiste zeigt „Loop“; Rechtsklick auf einen Clip bzw. Abschnitt: „Loop über Clip“ / „Loop über Abschnitt“.
- [ ] 165.2 Export (Strg+E): Bereich „Loop (Takt …)“.
- [ ] 165.3 AF Pads: Wiedergabeart „Loop“; Sampler: „Loop“, „Loop suchen“, „Überblendung des Loops“.
- [ ] 165.4 Spielplatz: Reiter „Loops · 8 Plätze“, Bibliothek „Werks-Loops“ / „Meine Loops“, Einsatz „Loop-Ende“; „Behalten“ legt die Datei unter …\Spielplatz\Loops ab.
- [ ] 165.5 Kontexthilfe (F1) und Befehlssuche nach „Schleife“: kein deutscher Text mit „Schleife“ mehr außer der FM-Rückkopplung.

## 166. Spielplatz: Bühne, Loops, Sequenz nach Entwurf, Browser und Drag & Drop

- [ ] 166.1 Spielplatz öffnen: Bühne mit Lichtkegel und drei Tiefenlinien; Körper als Kerne mit Lichthof, Name und Zustand darunter; die Leiste „Auf die Bühne ziehen“ schwebt unten mittig, rechts die Energie-Säule, ganz rechts der Browser nur mit Loops.
- [ ] 166.2 Szene 2 starten: um jeden klingenden Körper erscheinen Ringe (einer je laufendem Loop) mit hellen Perlen an den Notenstellen; der weiße Punkt läuft auf dem äußeren Ring im Takt; der Kern ist gefüllt. Ein gerade geschalteter Platz zeigt bis zum Einsatz einen Countdown-Bogen um den Kern.
- [ ] 166.3 Trennlinie über den Reitern nach oben und unten ziehen: der Bereich wird höher oder niedriger; nach Speichern und Wiederöffnen bleibt die Höhe.
- [ ] 166.4 Im Browser rechts einen Melodie-Loop ziehen: passende Körper mit freiem Platz sind gestrichelt hervorgehoben, das Schlagzeug und volle Körper treten zurück; über einem passenden Körper wird der Rahmen kräftig. Loslassen: der Loop liegt im nächsten freien Platz und setzt am nächsten Takt ein.
- [ ] 166.5 Einen Körper mit allen 8 Plätzen belegen: beim Ziehen eines Loops ist er kein Ablageziel mehr.
- [ ] 166.6 Rechtsklick auf einen Körper: „Instrument zeigen“ öffnet rechts oben ein Feld mit Name, Klang, Lautstärke, Stereo, Tiefe; „Loop leeren“ zeigt die belegten Plätze; „Alle Loops leeren“; „Von der Bühne nehmen“.
- [ ] 166.7 Instrument aus der Leiste an eine bestimmte Stelle der Bühne ziehen: es steht dort; ein Klick auf das Instrument stellt es wie bisher auf.
- [ ] 166.8 Reiter Loops: Kopf „Fach von …“ mit Klang und „Start“; Karten wie im Entwurf (Taste, Name, Zustand rechts, Ring, Länge, Herkunft, Energie-Chip); leere Karten gestrichelt mit „Loop hierher ziehen / oder doppelklicken zum Zeichnen“. Klick schaltet, Strg+Klick nur diese Karte, Doppelklick öffnet die Sequenz, Ziehen auf eine andere Karte verschiebt (mit Strg kopiert), Loop aus dem Browser auf eine Karte legt ihn genau dort ab.
- [ ] 166.9 Rechtsklick auf eine Karte: Bearbeiten, Stumm an/aus, Energieschwelle ändern, In Meine Loops sichern (danach im Browser unter „Eigene“), Platz leeren.
- [ ] 166.10 Reiter Sequenz: Kopf mit Farbpunkt, Titel, „läuft · Änderungen klingen ab dem nächsten Durchlauf“ (nur wenn er läuft), Länge 1/2/4/8 Takte, Swing mit %-Anzeige; Raster mit acht Zeilen (unterste „… Grundton“), getönte Akkordtöne, Taktstrich, weißer Laufstrich, Cursor; Bahnen Anschlag, Wahrscheinlichkeit (Klick schaltet 100/75/50/25 %), Gleiten („gleitet“); rechts der Ring, Würfeln, Verschieben, Halbe Zeit, Doppelte Zeit, „Folgt den Akkorden“.
- [ ] 166.11 Energie: Säule ziehen setzt den Wert, Mausrad ändert ihn; „+“ kurz = +10 %, „+“ halten = Aufbau (Fortschrittsbalken), loslassen = Drop.
- [ ] 166.12 „Bibliothek“ in der Leiste blendet den Browser rechts aus und wieder ein; der Browser im Arranger zeigt weiter alle Reiter.

## 167. Spielplatz: Sequenz in der Piano-Roll mit Akkord-Helfer

- [ ] 167.1 Spielplatz, Reiter Sequenz (Doppelklick auf eine Karte): die Piano-Roll sieht aus wie im Arranger – Werkzeugleiste, Klaviatur links, Raster, Anschlagsbahn; Titel „Körper · Platz n · Name“.
- [ ] 167.2 Noten zeichnen, verschieben, in der Länge ändern, Anschlag ziehen: nach dem Loslassen klingt der Loop ab dem nächsten Durchlauf mit der Änderung.
- [ ] 167.3 Eine Note hinter das Ende setzen: der Loop wird 2 (bzw. 4, 8) Takte lang, der Kopf zeigt die neue Länge.
- [ ] 167.4 „Akkord-Helfer“ öffnen: Akkorde werden mit dem Klang des Klangkörpers vorgehört und lassen sich einsetzen.
- [ ] 167.5 Während der Loop läuft, zeigt die Laufmarke der Piano-Roll die Stelle im Loop.
- [ ] 167.6 Schlagzeug-Körper öffnen: die Zeilen tragen die Namen der Klänge.
- [ ] 167.7 Pfeil hoch/runter, Umschalt+Pfeil, Entf, Strg+A, Strg+D, Strg+Z im Reiter Sequenz wirken auf die Noten des Loops; Länge 1/2/4/8, Swing, Würfeln, Verschieben, Halbe/Doppelte Zeit und „Folgt den Akkorden“ wirken weiter.
- [ ] 167.8 Gegenprobe im Arranger: Piano-Roll eines Clips und eines Clip-Launcher-Clips verhalten sich wie bisher (Springen, Schleife, Geisternoten, Rückgängig).
- [ ] 167.9 Bereich unter der Bühne höher ziehen: die Piano-Roll wächst mit.

## 168. Spielplatz: Platz-Kranz und Start/Stopp am Klangkörper

- [ ] 168.1 Spielplatz öffnen: Körper zeigen im Kern ein kleines ▶ in ihrer Farbe.
- [ ] 168.2 Mit der Maus über einen Körper fahren: der Kranz mit 1–8 erscheint, Name und Zustand rutschen darunter; belegte Plätze blass, leere gestrichelt. Maus weg (Körper nicht gewählt): der Kranz verschwindet.
- [ ] 168.3 Auf den Kern klicken: Countdown um den Kern, ▶ blinkt im Akzent, am nächsten Takt setzt das Instrument ein; der Kern ist gefüllt und zeigt ■; die gewählten Plätze sind im Kranz gefüllt.
- [ ] 168.4 Nochmals auf den Kern klicken: am nächsten Takt Stille; Zustand „gestoppt · n Plätze gewählt“, die Auswahl bleibt im Kranz sichtbar.
- [ ] 168.5 Gestoppt Segmente anklicken: Auswahl ändert sich, es klingt nichts; Start spielt genau diese Plätze. Laufend Segment anklicken: der Loop wechselt am nächsten Takt; Strg+Klick lässt nur diesen Platz laufen; ein vierter Platz wird abgelehnt.
- [ ] 168.6 Doppelklick auf ein belegtes Segment: Reiter Sequenz öffnet diesen Platz, die Auswahl ist unverändert; auf ein leeres: zeichnen.
- [ ] 168.7 Loop aus dem Browser über einen Körper ziehen: der Kranz erscheint, das Segment unter dem Zeiger ist hervorgehoben; loslassen legt den Loop genau dort ab. Auf den Körper gezogen: nächster freier Platz.
- [ ] 168.8 Körper am Lichthof oder am Kern ziehen: er wird verschoben, ohne zu starten oder zu stoppen.
- [ ] 168.9 F9 startet/stoppt den gewählten Körper, Umschalt+F9 stoppt alle; „Alle starten“ / „Alle stoppen“ in der Leiste wirken ebenso.
- [ ] 168.10 Szene merken, während ein Instrument gestoppt ist: beim späteren Start der Szene bleibt es still; eine Szene mit seinen Plätzen startet es wieder.
- [ ] 168.11 Projekt speichern und neu öffnen: gestoppte Instrumente sind weiter gestoppt, ihre Auswahl ist erhalten.

## 169. Spielplatz: Drum-Editor in der Sequenz

- [ ] 169.1 Spielplatz → Schlagzeug auf die Bühne, Platz bearbeiten → Reiter Sequenz zeigt den Drum-Editor (Zeilen mit Drum-Namen), keine Piano-Roll.
- [ ] 169.2 Keys-Klangkörper → Sequenz zeigt die Piano-Roll mit Akkord-Helfer.
- [ ] 169.3 Kopf der Sequenz: Länge 1/2/4/8, dahinter Würfeln, Verschieben, Halbe Zeit, Doppelte Zeit; rechts keine Spalte mehr.
- [ ] 169.4 Bei Keys zusätzlich Swing-Regler, Prozent und „Folgt den Akkorden“ im Kopf; beim Schlagzeug fehlen sie.
- [ ] 169.5 Drum-Editor: Swing auf 62 % → Loop swingt hörbar ab dem nächsten Durchlauf.
- [ ] 169.6 Drum-Editor: Solo auf Bassdrum → nur die Bassdrum spielt; Solo aus → alles wieder.
- [ ] 169.7 Wirbel (Repeats) auf einer Snare-Note → im Spielplatz als schnelle Wiederholung hörbar.
- [ ] 169.8 Groove-Vorlage im Drum-Editor vorhören und übernehmen → landet im Platz.

## 170. AF Poly: Juno-106-Chorus

- [ ] 170.1 AF Poly, Sägezahn-Fläche, Effekte → Chorus I, Anteil 100 %: langsames, breites Schweben wie beim Juno-106.
- [ ] 170.2 Chorus II: deutlich schnelleres, satteres Schweben.
- [ ] 170.3 I+II: schnelles, flaches Vibrato, in Mono kaum Breite.
- [ ] 170.4 Chorus aus und an im Wechsel: Lautheit bleibt etwa gleich, Effektanteil klingt etwas dunkler als trocken.
- [ ] 170.5 Ton loslassen und ausklingen lassen: kein Rauschen bleibt stehen.
- [ ] 170.6 Juno-60-Presets (z. B. „Strings 1“, „Strings 2“) klingen typisch nach Juno.
- [ ] 170.7 AF Saw mit Chorus-Preset: klingt weiter stimmig.

## 171. Spielplatz: Loops neben der Sequenz

- [ ] 171.1 Spielplatz → unten Reiter „Play“ und „Loops & Sequenz“ (kein eigener Reiter „Loops“ mehr).
- [ ] 171.2 Loops & Sequenz: rechts 8 Karten (F1–F8) mit Ecken von 5 px, darüber „Start“ (Nächster Takt / 2 Takte / Loop-Ende).
- [ ] 171.3 Karte anklicken → Loop öffnet sich im Editor links, Karte ist umrandet.
- [ ] 171.4 ▶ auf der Karte → Loop startet am nächsten Takt, im kleinen Ring läuft der Punkt mit; nochmal → stoppt.
- [ ] 171.5 Loop aus dem Browser auf eine leere Karte ziehen → Platz belegt.
- [ ] 171.6 Länge 2 Takte, Note auf die letzte Sechzehntel setzen → Länge bleibt 2 Takte, Note endet am Loop-Ende.
- [ ] 171.7 Doppelklick auf einen Klangkörper der Bühne → „Loops & Sequenz“ mit seinen Loops.

## 172. Beispiel-Songs und Instrument-Demo neu

- [ ] 172.1 Datei → Beispiele → Pop „Morgenlicht“: Schlagzeug ist AF Pads (Pop-Kit), Fills vor den Refrains, Juno-Streicher im Refrain, Ausblenden am Schluss.
- [ ] 172.2 Elektronisch „Nachtfahrt“: Snare-Wirbel und Riser vor jedem Drop, Impact auf der Eins, Acid-Linie im zweiten Drop, Fläche pumpt mit der Bassdrum.
- [ ] 172.3 Lo-Fi „Regentag“: geswingtes Lo-Fi-Kit, warmes E-Piano mit drei Effekten, Flöte im Refrain.
- [ ] 172.4 Funk „Groove-Küche“: Clavinet-Sechzehntel, Ghost-Notes, Congas und Kuhglocke im Refrain, Breakdown nur Bass und Schlagzeug.
- [ ] 172.5 Jazz „Spätvorstellung“: Ride im Swing, Walking Bass, Charleston-Klavier, Vibraphon-Solo nach der Bridge.
- [ ] 172.6 Menü „Demo“: Instrument-Demo lädt ohne Fehlermeldung, Schlagzeug-Spur ist AF Pads, Juno-Streicher im Refrain.
- [ ] 172.7 Alle Beispiele einmal ganz abspielen: keine stummen Spuren, keine Übersteuerung, Lautheit ähnlich.

## 173. 80er- und Industrial-Beispiele erweitert

- [ ] 173.1 Neonherz: zweite Strophe klingt anders als die erste (E-Piano auf dem „und“), Celesta im 2. und 3. Refrain, Riser über die Bridge.
- [ ] 173.2 Kalte Fenster: Combo-Orgel in den Refrains, Gitarre in den Strophen, Schimmer im Breakdown.
- [ ] 173.3 Spiegelsaal: Flügel-Arpeggien in der zweiten Strophe und nach der Rückung, Orgel ab der Bridge.
- [ ] 173.4 Neonküste: Gegenstimme in der zweiten Strophe, Riser und Gate-Akkorde zum Schluss.
- [ ] 173.5 Drehmoment: Gate-Akkorde im Breakdown, Oktav-Lead im letzten Refrain.
- [ ] 173.6 Glasfassade: Sequenz nur in der letzten Runde, sonst bleibt es sparsam.
- [ ] 173.7 Sperrstunde: Glitzer-Pluck, Phaser-E-Piano und Abwärts-Effekt an den Refrain-Anfängen.
- [ ] 173.8 Maschinenhalle: Orgel im Breakdown, Atmosphäre in Intro und Schluss; alles im Shuffle.

## 174. 80er-Songs neu: Riffs statt Spielemusik

- [ ] 174.1 Neonherz: Intro nur Riff, Kick und Hi-Hat, dann Bass; Riff kommt nach dem ersten Refrain wieder und trägt den Schluss.
- [ ] 174.2 Neonherz: Strophe ruhig (Fläche, Bass, Melodie), Refrain mit Bläser-Akkorden auf der Eins und dem „und“ der Zwei.
- [ ] 174.3 Kalte Fenster: Gitarren-Riff im Intro, im Breakdown und im Schluss; in den Strophen nur ein liegender Ton.
- [ ] 174.4 Kalte Fenster: 2/4-Takt vor jedem Refrain mit Flam und Drag; Streicher nur im Refrain.
- [ ] 174.5 Spiegelsaal: E-Piano-Thema im Intro, bundloser Bass, Saxofon-Solo in der Bridge, letzter Refrain einen Halbton höher, Ritardando.
- [ ] 174.6 Alle drei: Melodie sitzt im Mix, sticht nicht heraus.

## 175. Übrige Beispiel-Songs umgebaut

- [ ] 175.1 Spiegelsaal: Melodie klingt nach warmem E-Piano mit Hall und Echo.
- [ ] 175.2 Neonküste: Intro nur Sequenzbass und Hi-Hats, Thema A beginnt jede Zeile mit demselben Motiv, Brass nur in Thema B.
- [ ] 175.3 Drehmoment: Orchester-Hits im Intro, Stimme ohne Oktavsprünge, letzter Refrain einen Ganzton höher.
- [ ] 175.4 Glasfassade: kurzes Clavinet-Riff statt Square-Lead, Marimba in Thema B und Bridge.
- [ ] 175.5 Sperrstunde, Maschinenhalle: deutlich weniger gleichzeitige Stimmen, Riff steht vorn.
- [ ] 175.6 Morgenlicht: Klavier-Motiv allein im Intro, Melodie sitzt im Mix.
- [ ] 175.7 Nachtfahrt: Akkordriff trägt die Drops, kein Lead darüber.
- [ ] 175.8 Regentag, Groove-Küche, Spätvorstellung: weniger Spuren, Motiv bzw. Riff erkennbar.

## 176. Kein Brummen mehr nach längerer Laufzeit

- [ ] 176.1 Einstellungen → Audio: Ausgabe- und Eingangsgerät verschieden (z. B. USB-Lautsprecher und eingebautes Mikrofon), eine Audiospur mit Mithören bzw. scharf geschaltet.
- [ ] 176.2 30 Minuten abspielen bzw. laufen lassen: kein Brummen, kein Hängen.
- [ ] 176.3 Stopp und erneutes Abspielen: Ausgabe sauber.
- [ ] 176.4 Mithören über das Mikrofon nach 30 Minuten: klar, ohne Knistern im Blocktakt.

## 177. Spielplatz: Piano-Roll ohne Drum-Namen, Browserbreite einstellbar

- [ ] 177.1 Spielplatz öffnen, einen melodischen Klangkörper (z. B. Bass oder Keys) wählen, Sequenz öffnen: Die Klaviatur zeigt nur Notennamen (C3 …), keine Drum-Bezeichnungen wie „Kick“ oder „Snare“.
- [ ] 177.2 Einen Drum-Klangkörper wählen: Es erscheint weiterhin die Drum-Roll mit den Instrumentnamen.
- [ ] 177.3 Die Trennleiste links vom Loop-Browser mit der Maus ziehen: Der Browser wird breiter/schmaler, nicht schmaler als ca. 220 px und nicht breiter als ca. 640 px; der Mauszeiger zeigt dabei den Doppelpfeil.
- [ ] 177.4 Projekt speichern, schließen, neu öffnen: Der Browser hat wieder die eingestellte Breite.
- [ ] 177.5 Browser ausblenden und wieder einblenden: Beim Ausblenden verschwinden Browser und Trennleiste vollständig, beim Einblenden kommt die alte Breite zurück.

## 178. Spielplatz: Szenenleiste mit Szenen-Karten

- [ ] 178.1 Spielplatz öffnen: Die Kopfleiste ist nicht höher als vorher; links stehen die Karten „1 Intro“ und „2 Groove“, direkt dahinter „+ Szene merken“.
- [ ] 178.2 Unter dem Namen jeder Karte zeigt eine Reihe kleiner Balken die Klangkörper in ihren Farben: bei „Intro“ nur Akkorde und Fläche farbig, Drums und Bass grau; bei „Groove“ alle farbig.
- [ ] 178.3 „2 Groove“ anklicken: Die Karte pulsiert gestrichelt mit „in … Takten“, dann wird sie gefüllt (Akzentrand) und unten läuft ein schmaler Fortschrittsbalken.
- [ ] 178.4 Einen Klangkörper hinzufügen bzw. entfernen: In allen Karten erscheint bzw. verschwindet ein Balken.
- [ ] 178.5 Rechts im Transport-Block: Der laufende Akkord-Chip leuchtet Takt für Takt weiter, die vier Schlag-Balken laufen mit.
- [ ] 178.6 Mehrere Szenen merken (z. B. 8) und das Fenster schmaler ziehen: Die Karten werden gleichmäßig schmaler, Namen werden mit „…“ gekürzt, nichts ragt in den Transport-Block.

## 179. Spielplatz: Klänge im Browser, auf die Bühne ziehen

- [ ] 179.1 Spielplatz öffnen, Browser einblenden: Oben stehen die Reiter „Klänge“ und „Loops“; „Loops“ ist gewählt. Zwischen beiden umschalten; der Browser im Arrangement behält dabei seinen eigenen Reiter.
- [ ] 179.2 Reiter „Klänge“: Suche, Filter und Liste wie im Arrangement; die Karte des gewählten Klangs zeigt statt der Spur-Knöpfe den Hinweis „Auf die Bühne ziehen …“.
- [ ] 179.3 Einen Klang (z. B. einen Bass des AF Mono) auf eine freie Stelle der Bühne ziehen: Die Bühne ist beim Ziehen hervorgehoben; nach dem Loslassen steht dort ein neuer Klangkörper mit dem Namen des Klangs, er ist gewählt und klingt nach diesem Klang, sobald sein Loop läuft.
- [ ] 179.4 Einen eigenen Klang (Quelle „Eigene“) auf die Bühne ziehen: Der Körper klingt wie der eigene Klang.
- [ ] 179.5 Einen Sampler- oder Plugin-Klang auf die Bühne ziehen: Der Mauszeiger zeigt „nicht erlaubt“, es entsteht nichts.
- [ ] 179.6 Im Spielplatz einen Klang doppelklicken: Er erscheint als neuer Körper auf der Bühne; die gewählte Spur im Arrangement bleibt unverändert.

## 180. Spielplatz: Browser zeigt nur, was auf der Bühne funktioniert

- [ ] 180.1 Im Arrangement im Browser „Klänge“ das Instrument „Sampler“ (oder ein Plugin-Instrument) wählen, dann zum Spielplatz wechseln: Der Spielplatz-Browser („Klänge“) zeigt „Alle Instrumente“; im Auswahlfeld fehlen Sampler, Audio und Plugins, die Liste enthält keine solchen Klänge.
- [ ] 180.2 Zurück ins Arrangement: Alle Klänge und Instrumente sind wieder da.
- [ ] 180.3 Im Spielplatz Reiter „Loops“, Quelle „Eigene“: Eigene Audio-Loops (WAV) fehlen, eigene MIDI-Loops sind da.
- [ ] 180.4 Einen Loop wählen: Die Karte zeigt den Hinweis „Auf einen Klangkörper oder eine Platz-Karte ziehen …“, keine Knöpfe „Einfügen“/„Neue Spur“.
- [ ] 180.5 Einen Klangkörper (z. B. Keys) wählen und im Browser einen melodischen Loop doppelklicken: Er landet im nächsten freien Platz dieses Körpers. Einen Drum-Loop doppelklicken: Statuszeile „Dieser Loop passt nicht …“, nichts ändert sich – auch nicht im Arrangement.

## 181. Spielplatz: Play-Bereich mit Endlos-Loop-Aufnahme

- [ ] 181.1 Spielplatz, Reiter „Spielen“, Keys wählen: Oben „Du spielst …“, darunter „Ziel 1 … 8“ (belegte Plätze farbig, der erste freie pulsiert blau), „Länge 1 2 4 8 Takte“, rechts „Leeren“ und SPEICHERN (blau, Chip-Größe); darunter die Takt-Kacheln, ganz unten die Spielfläche.
- [ ] 181.2 Länge 2: zwei Kacheln; die laufende ist blau umrandet, der weiße Abspielkopf wandert durch und springt nach Takt 2 zurück zu Takt 1.
- [ ] 181.3 Ein paar Töne spielen (Y … K oder MIDI-Keyboard): Sie erscheinen sofort hell in der Kachel und klingen in der nächsten Runde mit; nach einer Runde ohne Spielen sind sie gedeckt, aber noch da.
- [ ] 181.4 An einer Stelle mit einer langen alten Note einen kurzen neuen Ton spielen: die alte Note verschwindet ganz, die neue bleibt. Einen Akkord anschlagen: alle Töne bleiben.
- [ ] 181.5 Schloss in Takt 1 anklicken (wird blau): In Takt 1 wird nichts mehr aufgenommen oder überschrieben; ✕ leert den Takt trotzdem.
- [ ] 181.6 Einen anderen freien Platz in „Ziel“ anklicken: Er pulsiert jetzt. SPEICHERN (oder Leertaste): Statuszeile „… Noten (2 Takte) liegen jetzt auf Platz …“, der Platz ist farbig, der Loop setzt am nächsten Einsatzpunkt ein, die Kacheln sind leer, das nächste freie Ziel pulsiert.
- [ ] 181.7 Drums wählen, Bass Drum spielen, eine Runde später Hi-Hat an derselben Stelle: beide bleiben. Zurück zu Keys: dessen Aufnahme ist noch da.
- [ ] 181.8 Reiter Sequenz öffnen: Der Loop des Play-Bereichs verstummt und es wird nichts aufgenommen; zurück im Reiter Spielen läuft er wieder.

## 182. Spielplatz: Hinweis statt Instrumentenleiste, Start/Stopp und Tempo im Kopf

- [ ] 182.1 Spielplatz öffnen: Unten auf der Bühne gibt es keine Instrumenten-Chips mehr, sondern den Hinweis „Klänge aus dem Browser auf die Bühne ziehen …“ und den Schalter „Bibliothek“; er blendet den Browser ein und aus.
- [ ] 182.2 Einen Klang aus dem Browser auf die Bühne ziehen: Es entsteht ein neues Instrument (wie bisher).
- [ ] 182.3 Im Kopf vor „Letzte 60 s“: zwei quadratische Knöpfe mit ▶ und ■ (Tooltip „Alle starten“ / „Alle stoppen“); sie starten bzw. stoppen alle Instrumente zum nächsten Takt.
- [ ] 182.4 Auf das Tempo im Kopf klicken: Die Tempo-Auswahl des Hauptfensters öffnet sich; einen Wert wählen – Tempo im Spielplatz und im Hauptfenster ändern sich.
- [ ] 182.5 Mit dem Mausrad über dem Tempo: ±1 BPM, mit Umschalt ±0,1 BPM.

## 183. Spielplatz: Play-Bereich über die ganze Breite, ohne Bibliothek-Knopf

- [ ] 183.1 Spielplatz, Reiter „Spielen“: Kopfzeile, Ziel/Länge/SPEICHERN, Takt-Kacheln und Spielfläche reichen über die ganze Breite des unteren Bereichs; links ist nichts abgeschnitten („Ziel“, Hinweistext unten vollständig). SPEICHERN steht rechts außen.
- [ ] 183.2 Länge 8: Acht Kacheln teilen sich die ganze Breite; die Tasten der Spielfläche ebenso.
- [ ] 183.3 Reiter „Sequenz“: Piano-Roll bzw. Drum-Editor nutzen weiterhin die ganze Breite.
- [ ] 183.4 Der Hinweis unten auf der Bühne hat keinen Knopf „Bibliothek“ mehr; der Browser rechts ist sichtbar und in der Breite ziehbar.

## 184. Spielplatz: Loop-Aufnahme baut Takte neu auf, Absturz am Loop-Ende behoben, Alle starten startet alle

- [ ] 184.1 Drums wählen, Reiter „Spielen“, Länge 2: Kick genau auf die letzte Zählzeit vor dem Loop-Ende und darüber hinaus spielen – kein Fehler, die Note endet am Loop-Ende.
- [ ] 184.2 In Takt 1 Kick und Snare einspielen; eine Runde nichts spielen: beide bleiben.
- [ ] 184.3 Im nächsten Durchlauf von Takt 1 nur eine Hi-Hat spielen: Kick und Snare in Takt 1 verschwinden, die Hi-Hat bleibt; Takt 2 bleibt unverändert.
- [ ] 184.4 Takt 1 sperren (Schloss) und darin spielen: nichts ändert sich.
- [ ] 184.5 Alle Instrumente stoppen; bei einem Instrument alle Plätze abwählen. ▶ (Alle starten): Alle Instrumente mit Loops starten zum nächsten Takt, auch dieses (sein erster Platz mit Loop ist jetzt gewählt).

## 185. Spielplatz: Audio-Körper mit Audio-Loops aus dem Browser (Zwischenstand)

- [ ] 185.1 Im Spielplatz-Browser „Loops“, Quelle „Eigene“: Eigene Audio-Loops (WAV/MP3) erscheinen wieder neben den MIDI-Loops.
- [ ] 185.2 Einen Audio-Loop (z. B. „Gitarre - 120 BPM - Am.wav“) auf eine freie Stelle der Bühne ziehen: Ein Audio-Körper mit dem Namen des Loops und einer kleinen Welle im Kern entsteht an dieser Stelle; der Loop setzt am nächsten Takt ein und läuft im Takt.
- [ ] 185.3 Einen zweiten Audio-Loop auf diesen Körper ziehen: Er liegt im nächsten freien Platz und läuft mit (höchstens drei gleichzeitig).
- [ ] 185.4 Einen Audio-Loop auf einen Instrument-Körper ziehen: Mauszeiger „nicht erlaubt“. Einen MIDI-Loop auf den Audio-Körper ziehen: ebenfalls nicht erlaubt.
- [ ] 185.5 Tempo im Kopf ändern (Mausrad): Der Loop bleibt im Takt; nach kurzer Pause klingt er wieder sauber gedehnt.
- [ ] 185.6 Tonart des Projekts ändern: Ein tonaler Audio-Loop mit Tonart im Namen klingt transponiert, ein Drum-Loop nicht.
- [ ] 185.7 Einen Loop ohne Tempo im Namen einlegen: Die Platz-Karte zeigt „Länge geschätzt – im Reiter Sequenz prüfen“.
- [ ] 185.8 Projekt speichern: Im Audio-Ordner des Projekts liegen Kopien der benutzten Audio-Loops; nach dem Neuladen spielt der Audio-Körper wie zuvor.
- [ ] 185.9 Platz ausschalten, Szene wechseln, Energie ändern: Audio-Plätze verhalten sich wie Noten-Plätze, ohne Knacken beim Ein- und Ausschalten.

## 186. Spielplatz: Audio-Loops bearbeiten und Mikrofon-Looper

- [ ] 186.1 Audio-Körper wählen, Platz im Reiter „Sequenz“ öffnen: Wellenform mit hervorgehobenem Ausschnitt, Noten-Werkzeuge und Swing fehlen.
- [ ] 186.2 Start verschieben: der Ausschnitt wandert, der Loop spielt ab der neuen Stelle (nach kurzer Rechenzeit).
- [ ] 186.3 Pegel, Tempo der Datei, „Tonart folgen“ und Dehnung ändern: jeweils hörbar, Einstellung bleibt nach Speichern und Laden des Projekts.
- [ ] 186.4 Play-Bereich eines Audio-Körpers: Mikrofon-Leiste erscheint, Eingang wählbar, Pegelanzeige bewegt sich beim Sprechen, Strich zeigt die Schwelle.
- [ ] 186.5 „Aufnahme scharf“, 2 Takte, in einen Takt singen: nach dessen Ende ist die Wellenform in der Kachel zu sehen und beim nächsten Durchlauf zu hören; ein stiller Durchlauf ändert nichts.
- [ ] 186.6 Takt sperren und erneut singen: der gesperrte Takt bleibt. „Dazu“ wählen und singen: die neue Stimme kommt obendrauf.
- [ ] 186.7 „Latenz messen“ ausführen, danach mit Klicks zum Metronom einsingen: die Aufnahme sitzt im Raster.
- [ ] 186.8 SPEICHERN (oder Leertaste): Aufnahme liegt auf dem gewählten freien Platz, läuft mit, Looper ist leer; die WAV liegt im Audio-Ordner des Projekts.
- [ ] 186.9 Rechtsklick auf einen Audio-Platz → „Als Audio-Loop sichern“: erscheint im Browser unter den eigenen Loops mit Tempo und Tonart.
- [ ] 186.10 Mithören einschalten (Kopfhörer!): der Eingang ist zu hören; aus: nicht.

## 187. Spielplatz: Mikrofon / Audio und Audiodateien aus dem Explorer

- [ ] 187.1 Spielplatz öffnen, Browser → Klänge: „Mikrofon / Audio“ steht ganz oben, mit Mikrofon-Symbol statt Vorhören; im Arrangement fehlt der Eintrag.
- [ ] 187.2 „Mikrofon / Audio“ auf die Bühne ziehen: leerer Audio-Körper an dieser Stelle, gewählt, Play-Bereich mit Mikrofon-Leiste offen. Doppelklick: dasselbe an freier Stelle.
- [ ] 187.3 Eine WAV- oder MP3-Datei aus dem Explorer auf freie Bühnenfläche ziehen: neuer Audio-Körper, die Datei spielt in Platz 1 im Takt.
- [ ] 187.4 Drei Dateien gleichzeitig auf einen Audio-Körper ziehen: sie belegen die nächsten freien Plätze. Auf eine Platz-Karte: die erste Datei landet auf genau diesem Platz.
- [ ] 187.5 Browser → Loops → Eigene: die abgelegten Dateien stehen dort; eine Datei, die schon in einem Loop-Ordner lag, erscheint nicht doppelt.
- [ ] 187.6 Eine Datei ohne Tempo im Namen (z. B. 7,5 s lang) bei 120 BPM ablegen: sie läuft sauber als 4-Takt-Loop (128 BPM geschätzt), die Karte zeigt den Hinweis.
- [ ] 187.7 Eine Datei auf ein Instrument (kein Audio-Körper) ziehen: wird nicht angenommen.

## 188. Spielplatz: Mikrofon-Looper nach Entwurf

- [ ] 188.1 Audio-Körper wählen, Reiter Spielen: oben Körper → Ziel-Reihe (freier Platz pulsiert), Länge, Position; großer roter Knopf „Record“ pulsiert, Takte sind gestrichelt, im ersten steht „Hier erscheint, was du singst oder spielst“.
- [ ] 188.2 Ins Mikrofon sprechen ohne Record: Pegel bewegt sich, nichts wird aufgenommen.
- [ ] 188.3 Weißen Strich auf der Pegelanzeige ziehen: „Schwelle … dB“ ändert sich; Pfeiltasten verschieben ihn in 1-dB-Schritten; nach Speichern und Laden des Projekts ist der Wert noch da.
- [ ] 188.4 Record drücken und fortlaufend singen (4 Takte): der laufende Takt ist rot umrandet mit „● wird aufgenommen“, die Wellenform wächst hinter dem Abspielkopf; am Taktende steht sie in Körperfarbe mit „neu“.
- [ ] 188.5 In der nächsten Runde einen Takt schweigen: er bleibt. Einen Takt sperren und hineinsingen: er bleibt. ✕ leert einen Takt.
- [ ] 188.6 Record kurz nach einem Taktende ausschalten: der gerade gesungene Takt ist noch da; Record ist nur umrandet, SPEICHERN pulsiert mit „→ Platz …“.
- [ ] 188.7 SPEICHERN (oder Leertaste): Loop liegt auf dem Ziel-Platz, Rekorder ist leer und wieder bereit.
- [ ] 188.8 Zahnrad: Fenster mit Eingang (Auswahl), Hinweis auf die Audio-Einstellungen, Latenz mit „Messen“; Klick daneben schließt es, Zahnrad öffnet es wieder.
- [ ] 188.9 „Dazu“ wählen und zu einem vorhandenen Takt singen: beide Stimmen sind zu hören. Mithören an (Kopfhörer!): Eingang hörbar.
- [ ] 188.10 Instrument wählen: der gewohnte MIDI-Looper mit Akkorden und Spielfläche erscheint unverändert.

## 189. Spielplatz: Stop-Beschriftung und Einpassen von Audio-Loops

- [ ] 189.1 Mikrofon-Looper: Record drücken – der Knopf heißt „Stop“; nochmal drücken – wieder „Record“.
- [ ] 189.2 Audio-Loop mit Tempo im Namen, dessen Länge nicht genau auf Takte passt, auf einen Audio-Körper ziehen: Platz zeigt 4 (bzw. 1/2/8) Takte, der Loop läuft ohne Lücke und ohne Sprung im Takt; Reiter Sequenz zeigt das angepasste Tempo der Datei.
- [ ] 189.3 Audio-Loop, der genau passt (z. B. 2 Takte bei 120 BPM = 4 s): Tempo der Datei unverändert 120 BPM.

## 190. AF.Rack: Engine, Module und Editor

- [ ] 190.1 Neue Spur → AF.Rack: Der Grundpatch (VCO → Ladder-VCF → VCA → Ausgang, ADSR auf VCA und Filter) klingt beim Spielen und verklingt nach dem Loslassen; das Oszilloskop zeigt den Ausgang.
- [ ] 190.2 Instrumentfenster öffnen: Browser links, Rack mit zwei Reihen ohne Abstände und ohne Schrauben, Tastatur unten; mit der Tastatur spielen, die Note leuchtet.
- [ ] 190.3 Modul aus dem Browser in eine Lücke ziehen (Platzhalter erscheint, Nachbarn rücken zur Seite) und per Doppelklick an die nächste freie Stelle setzen; Modul an der Frontplatte verschieben.
- [ ] 190.4 Kabel von einem Ausgang zu einem Eingang ziehen (passende Buchsen leuchten); Stecker am Eingang umstecken und ins Leere ziehen (abgezogen); Rechtsklick aufs Kabel: Farbe ändern.
- [ ] 190.5 Regler ziehen (Umschalt fein), Doppelklick setzt zurück, Mausrad; das LCD zeigt zwei Sekunden lang den bewegten Wert, Filter-LCD folgt der Hüllkurve.
- [ ] 190.6 Entf löscht, Strg+D verdoppelt das gewählte Modul; Rückgängig/Wiederholen in der Kopfleiste; MIDI und Ausgang lassen sich nicht löschen.
- [ ] 190.7 „Normale zeigen“ zeichnet gestrichelte Linien (z. B. MIDI → VCO 1V/Okt); Kabel-Deckkraft und Zoom wirken; „+ Reihe“ bis vier Reihen, „− Reihe“ nur bei leerer letzter Reihe.
- [ ] 190.8 Oszilloskop: Doppelklick vergrößert, ein Klick schließt; Kabel in „Signal“ zeigt das gesteckte Signal statt des Ausgangs.
- [ ] 190.9 Patch bearbeiten und unter „Klänge“ speichern; Lautstärke bleibt gleich wie beim Werks-Patch.

## 191. AF.Rack: 32 Werks-Patches

- [ ] 191.1 Klänge-Seite von AF.Rack: 32 Patches in fünf Gruppen; jeder Patch zeigt im Notizfeld unter dem Rack einen Spielhinweis.
- [ ] 191.2 „Berliner Sequenz“: Taste halten – die Sechzehntel laufen ab Schritt 1 und folgen der Taste (eine Oktave höher = Folge eine Oktave höher); Loslassen beendet die Folge, das Echo klingt aus. Die laufende Gate-Taste im Sequenzer leuchtet, das LCD zeigt den Schritt.
- [ ] 191.3 „Zahlenwerk“: zufällige Töne in C-Moll-Pentatonik, transponiert von der Taste; „Trans-Europa“: zwei VCOs im Quintabstand.
- [ ] 191.4 Spielplatz: einen AF.Rack-Patch auf die Bühne legen und abspielen – Sequenz-Patches laufen mit gehaltenen Noten (Flächen-Loops).
- [ ] 191.5 Patches nacheinander mit ‹ › durchschalten: alle etwa gleich laut, keine Übersteuerung.
- [ ] 191.6 Werksklang (z. B. AF Mono „Warmer Bass“ oder AF.Rack „Fetter Bass“) spielen, im Instrumentfenster einen Regler leicht bewegen: Die Lautstärke springt nicht (vorher wurde sie um den Pegelabgleich leiser oder lauter).

## 192. AF.Rack: Rack-Ansicht überarbeitet

- [ ] 192.1 AF.Rack öffnen: drei Reihen; das Rack füllt den Bereich neben dem Browser, keine Leiste darunter.
- [ ] 192.2 Fenster verkleinern, bis Module außerhalb liegen: waagrechte und senkrechte Rollbalken erscheinen; vergrößern: Rack wird breiter, Rollbalken verschwinden.
- [ ] 192.3 Module sind deutlich größer, Beschriftungen überlappen nicht; Regler, Kabel und Oszilloskop lassen sich wie bisher bedienen.
- [ ] 192.4 Kopfleiste: nur Seiten, Kabel, Normale zeigen, Zoom, CPU mit grünem Balken und die Notizen des Patches (abgeschnitten mit Tooltip).
- [ ] 192.5 Klänge-Seite: Beim Speichern Name und Notizen eingeben; danach stehen die Notizen in der Kopfleiste.
- [ ] 192.6 VCO: Säge und Dreieck auskabeln – das LCD zeigt beide Wellen in den Kabelfarben; Kabel abziehen – die Welle verschwindet.

## 193. AF.Rack: Optik der Instrumente

- [ ] 193.1 AF.Rack öffnen: Reihen als Gruppenfelder, Module als Felder wie bei AF Saw; ein Klick auf ein Modul hebt es mit Akzentrahmen hervor.
- [ ] 193.2 Regler: Optik wie bei AF Saw; ziehen, Umschalt fein, Doppelklick, Mausrad und Pfeiltasten wirken wie bei den anderen Instrumenten.
- [ ] 193.3 LCDs, Oszilloskop und Ausgangsfelder in Display-Farben mit Akzentfarbe, Schrift in den Ausgangsfeldern hell und gut lesbar.
- [ ] 193.4 Helles Design und andere Akzentfarbe einstellen: das Rack folgt sofort.
- [ ] 193.5 Virtuelles Keyboard einschalten: im Hauptfenster sichtbar, in keinem Instrumentfenster.

## 194. AF.Rack: Miniaturen im Browser

- [ ] 194.1 Modul-Browser: jedes Modul erscheint als kleine Miniatur, die seiner Frontplatte entspricht (z. B. VCO mit LCD, vier Reglern und Buchsen; Sequenzer mit acht Reglern und Schritt-Tasten).
- [ ] 194.2 Sample & Hold einsetzen: Titel „S & H“ passt ins Modul; im Browser steht „Sample & Hold“.

## 195. AF.Rack – Matrix-Sequenzer

- [ ] 195.1 Matrix-Sequenzer aus dem Modul-Browser (Gruppe Sequenzer) einsetzen: 32 HP breit, Miniatur im Browser zeigt LCD, Reihen-Tasten und zwei Reglerreihen.
- [ ] 195.2 Ton → VCO-Pitch, Gate → ADSR; Taste C4 halten: Reihe A läuft (LED an A, Spielkopf im LCD und Rahmen um die laufende Gate-Taste).
- [ ] 195.3 Reihen-Taste B klicken: Regler und Gates zeigen Reihe B, LCD umrandet B gestrichelt; im Modus Manuell wechselt das Spiel erst am Ende der laufenden Reihe.
- [ ] 195.4 „Folgen“ einschalten, Reihen auf „Kette A–D“: Ansicht und LED wandern nach jedem Durchlauf A → B → C → D → A; ein Klick auf eine Reihen-Taste schaltet „Folgen“ aus.
- [ ] 195.5 Reihen auf „Taste“: C4 spielt A, C5 spielt B (gleiche Tonlage, nur andere Reihe), D4 transponiert Reihe A um zwei Halbtöne.
- [ ] 195.6 Reihen auf „CV“, LFO oder Makro an „Reihe“: die Reihe folgt der Spannung (0–2,5 V = A … 7,5–10 V = D).
- [ ] 195.7 Ende → Weiter eines zweiten Matrix-Sequenzers (oder Clock-Ausgang an Weiter): Reihen springen per Trigger.
- [ ] 195.8 Rechtsklick auf Reihen-Taste A → kopieren, auf D → einfügen: D gleicht A; „Reihe D leeren“ schaltet alle Gates von D aus; Strg+Z stellt jeweils in einem Schritt zurück.
- [ ] 195.9 Länge auf 5: im LCD sind die Schritte 6–16 nur Rahmen; Regler drehen, Mausrad und Doppelklick (Vorgabe) wirken auf die bearbeitete Reihe.
- [ ] 195.10 Sound mit Matrix-Sequenzer speichern und neu laden: alle vier Reihen bleiben erhalten.

## 196. AF.Rack – Techno-Presets

- [ ] 196.1 Im Klang-Browser von AF.Rack erscheint die Kategorie „AF.Rack · Techno“ mit fünf Patches; jedes zeigt seine Notizen im Kopf des Editors.
- [ ] 196.2 Acid-Matrix: C4 halten – vier Takte Acid, LED und Spielkopf wandern A → B → C → D; die Linie folgt der Taste.
- [ ] 196.3 Trance-Akkordfolge: C4 halten – Arpeggios über Am, F, C, G, danach wieder von vorn; das Echo läuft punktiert im Songtempo.
- [ ] 196.4 Rave-Hoover: C4, C5, C6 und C7 nacheinander halten – vier verschiedene Rhythmen in gleicher Tonlage, jeder Schlag mit kurzem Tonhöhen-Einbruch und schwebender Pulsbreite.
- [ ] 196.5 Rollender Bass: zusammen mit einer Bassdrum auf den Vierteln – der Bass lässt die Schläge frei; C5/C6/C7 schalten auf Oktavsprünge, Quinte bzw. Offbeats.
- [ ] 196.6 Dub-Akkorde: C4 halten – Offbeat-Stabs mit langem Echo, das Muster variiert über vier Takte; nach dem Loslassen klingt das Echo aus.
- [ ] 196.7 Lautstärke der fünf Patches im Vergleich zu den übrigen Rack-Sounds etwa gleich; kein Übersteuern im Ausgang.

## 197. AF.Rack – Compressor

- [ ] 197.1 Compressor aus dem Modul-Browser (Gruppe Effekte) einsetzen: 18 HP breit, Titel „Compressor“, Regler, Schalter und Buchsen überlappen nicht; im Ausgangsfeld Env, L, R.
- [ ] 197.2 VCA-Ausgang in L, L-Ausgang in den Ausgang: Ratio auf Limit, Schwelle drehen – das LCD zeigt die Kennlinie mit Knick an der Schwelle, der Punkt wandert mit dem Pegel, der GR-Balken wächst; der Klang wird leiser, Gain holt ihn zurück.
- [ ] 197.3 Ratio über Limit hinaus (−1/2, −1/1) mit einem perkussiven Patch und kurzem Attack: der Anschlag wird leiser als der Ausklang (umgekehrte Hüllkurve).
- [ ] 197.4 Attack 30 ms bei Limit: der Anschlag kommt durch, danach greift die Reduktion; Release lang: die Reduktion klingt langsam ab.
- [ ] 197.5 Kick (Analoge Bassdrum aus einem zweiten Patch-Zweig) an SC In, Pad an L: das Pad duckt sich im Takt der Kick (Sidechain-Pumpen); SC-Filter auf HP mit hohem Cutoff: Bässe lösen weniger Reduktion aus.
- [ ] 197.6 Gain auf Aus: stumm; LFO oder ADSR an Gain: das Modul arbeitet als Stereo-VCA.
- [ ] 197.7 Warm einschalten bei hohem Gain: hörbar weiche Sättigung statt hartem Clipping; Bypass: Signal unverändert.
- [ ] 197.8 Env-Ausgang an den Cutoff eines Filters: das Filter folgt der Pegelreduktion.

## 198. Sample-Bibliothek (VCSL)

- [ ] 198.1 Erster Start (oder Einstellungen › Allgemein › Ersteinrichtung): nach „Erfahrung“ folgt der Schritt „Klänge laden“ mit fünf Paketen, Größe und Knopf „Laden“; „Schritt 5 von 6“.
- [ ] 198.2 „Laden“ bei „Schlagzeug & Percussion“: Fortschrittsbalken und „Wird geladen … %“; der Assistent kann weiter durchlaufen werden, das Laden läuft im Hintergrund weiter.
- [ ] 198.3 Einstellungen › Sample-Bibliothek: dieselben Pakete mit Zustand („Geladen“/„Nicht geladen“), „Belegt: … von 2,2 GB“, Quelle und Lizenz; „Abbrechen“ während des Ladens, danach „Laden“ setzt fort.
- [ ] 198.4 Nach dem Laden ohne Neustart: im Klang-Browser bei AF Pads „Akustik-Kit (VCSL)“ und „Weltpercussion (VCSL)“; Kick, Snare (fünf Anschlagsstufen), Hi-Hats (würgen sich ab), Crash, Ride, Congas, Bongos, Cajon klingen echt.
- [ ] 198.5 „Klaviere & Tasten“, „Mallets & Glocken“, „Orchester & Welt“ laden: im AF Sampler die Kategorien VCSL Keys, VCSL Mallets, VCSL Orchestral & World; jeder Klang spielt in der richtigen Tonhöhe (C4 auf C4, Stimmgerät), leise/laute Anschläge klingen verschieden, Wiederholungen wechseln die Aufnahme.
- [ ] 198.6 „Konzertflügel (Steinway B)“ laden: Konzertflügel im Sampler, gleich laut wie die anderen Klaviere.
- [ ] 198.7 Projekt mit VCSL-Klängen speichern, Paket entfernen (Rückfrage), Projekt öffnen: Spur meldet fehlende Samples statt abzustürzen; Paket wieder laden → spielt wieder.
- [ ] 198.8 Ohne Internet „Laden“: Hinweis „Laden fehlgeschlagen – Internetverbindung prüfen …“, keine halben Dateien.

## 199. Vorausberechnung nach der Installation

- [ ] 199.1 Neu installiert (ohne vorhandene Einstellungen) starten: Einstellungen → Erweitert → „Ruhende Spuren vorausberechnen“ ist an, das ausführliche Diagnoseprotokoll aus.
- [ ] 199.2 Projekt mit mehreren MIDI-Spuren abspielen: nach etwa 10–20 s erscheint ❄ bei den nicht gewählten Spuren.
- [ ] 199.3 Vorausberechnung ausschalten, Programm neu starten: bleibt ausgeschaltet.

## 200. Mixer in eigenem Fenster

- [ ] 200.1 Ansicht „Mixer“ öffnen, Symbol im Knopf „Mixer“ anklicken: eigenes Fenster mit Mixer und Geräte-Kette, Hauptfenster zeigt das Arrangement.
- [ ] 200.2 Das Fenster auf den zweiten Bildschirm ziehen, maximieren, abspielen: Pegel, Lautheit und Geräte-Displays laufen in beiden Fenstern flüssig.
- [ ] 200.3 Im Mixer-Fenster eine Spur, einen Bus und den Master anklicken: die Geräte-Kette darunter folgt, das Hauptfenster behält seine Ansicht.
- [ ] 200.4 Effekt aus dem Browser im Hauptfenster auf die Geräte-Kette im Mixer-Fenster ziehen: wird eingefügt.
- [ ] 200.5 Im Mixer-Fenster Leertaste, M, Strg+Z drücken: wirken. Entf löscht keinen Clip.
- [ ] 200.6 Mixer-Fenster hinter das Hauptfenster legen, „Mixer“ klicken (oder Strg+2): kommt nach vorn. Hauptfenster minimieren: das Mixer-Fenster bleibt stehen.
- [ ] 200.7 Symbol zum Andocken (in der Ansichtsleiste und in der Titelzeile des Fensters): Mixer steht wieder im Hauptfenster. Fenster mit X schließen: angedockt, Ansicht im Hauptfenster bleibt.
- [ ] 200.8 Mit offenem Mixer-Fenster beenden und neu starten: Fenster erscheint an derselben Stelle. Danach den zweiten Bildschirm abziehen und starten: Fenster liegt über dem Hauptfenster.

## 201. Details im Hauptfenster bei ausgelagertem Mixer

- [ ] 201.1 Mixer auslagern, kein Clip gewählt: Unter dem Arrangement steht nichts mehr, das Arrangement füllt die ganze Höhe.
- [ ] 201.2 Noten-, Drum- und Audio-Clip nacheinander anklicken: Piano-Roll, Drum-Editor bzw. Audio-Editor erscheint; Klick auf eine leere Stelle blendet ihn wieder aus. Entf nach dem Anklicken löscht den Clip, nach einem Klick in den Editor die gewählten Noten.
- [ ] 201.3 Höhe des Editors ziehen, Auswahl aufheben, Clip erneut wählen: Höhe bleibt gemerkt.
- [ ] 201.4 Mixer-Fenster: zwischen „Geräte-Kette“ und „Automation“ wechseln; Spur, Bus und Master anklicken – beide Reiter zeigen den gewählten Kanal. Automationspunkte zeichnen und abspielen.
- [ ] 201.5 Im Inspektor „Geräte-Kette öffnen“, Strg+4 und Alt+5: Das Mixer-Fenster kommt mit dem passenden Reiter nach vorn.
- [ ] 201.6 Mixer andocken: Reiter Mixer und Geräte-Kette (Experte auch Automation) stehen wieder unter dem Arrangement.
- [ ] 201.7 Dasselbe in den Stufen Einstieg und Experte; Programm mit ausgelagertem Mixer neu starten.

## 202. Auswahlfelder und Portamento

- [ ] 202.1 Master-Assistent bis Schritt 4: Die beiden Felder unten zeigen Ziel (z. B. „Spotify“) und Charakter (z. B. „Transparent“).
- [ ] 202.2 Audio-Einstellungen und Spielplatz: Zugeklappte Auswahlfelder zeigen weiter den Namen der Auswahl.
- [ ] 202.3 AF GMSynth: Portamento auf 0 zeigt „Aus“.

## 203. Loop-Aufnahme kurz nach dem Schleifenanfang stoppen

- [ ] 203.1 Schleife über 4 Takte, Audiospur aufnahmebereit, drei Durchgänge aufnehmen und kurz nach dem Schleifenanfang stoppen: Der Clip hat drei Takes, der dritte spielt.
- [ ] 203.2 Dasselbe, aber etwa einen Takt nach dem Schleifenanfang stoppen: vier Takes, es spielt der dritte; der angefangene vierte steht im Audio-Editor unter „Takes“.

## 204. Aufnahme direkt nach einem Sprung

- [ ] 204.1 Vorlauf 1 Takt, Wiedergabe mitten im Stück stoppen, an den Anfang springen und sofort „Aufnahme“ drücken: Der Clip beginnt bei Takt 1.

## 205. Audio-Editor: Comp aus mehreren Takes

- [ ] 205.1 Loop-Aufnahme mit zwei Takes, einen Takt aus dem anderen Take übernehmen, dann „Timing“: Die Marken liegen auch in diesem Takt auf den Anschlägen der Wellenform; „Quantisieren“ setzt sie aufs Raster.
- [ ] 205.2 Ebene „Tonhöhe“: Ein Ton im übernommenen Takt lässt sich verschieben und klingt danach anders.

## 206. AF Schwarm: spielen

- [ ] 206.1 Neue Spur mit AF Schwarm anlegen und das Instrument-Fenster öffnen: Bühne, sechs Hauptregler und drei Kästen sind ohne Rollbalken zu sehen.
- [ ] 206.2 Akkord „Am“ anklicken, dann „F“: Die Punkte fliegen zu neuen Linien, der Klang gleitet mit und kommt sauber an. „Stopp“ lässt ausklingen.
- [ ] 206.3 Einzelne Tasten spielen: Die Melodie ist eindeutig zu erkennen.
- [ ] 206.4 In die Bühne greifen und ziehen: Alle Stimmen folgen; losgelassen kehren sie zum Akkord zurück.
- [ ] 206.5 Klangbeispiele Reise, Akkorde und Melodie anhören, dazu mehrere Werksklänge aus jeder Gruppe.

## 207. AF Schwarm: Regler und Automation

- [ ] 207.1 Jeden Hauptregler von 0 auf 100 drehen: Der Klang ändert sich deutlich und ohne Knacken.
- [ ] 207.2 Rechtsklick auf „Spannung“, Automation zeigen, Kurve von 100 auf 0 zeichnen: Beim Abspielen löst sich das Chaos in den Akkord auf, der Punkt auf dem Ring wandert mit.
- [ ] 207.3 Clip mit Akkorden im Takt, Flug „2 Schläge“: Der Schwarm landet hörbar auf dem Schlag; mit Einschlag über 0 kommt der tiefe Schlag dazu.
- [ ] 207.4 Puls auf 80: Der Rhythmus läuft im Takt des Liedes; Schritte im Puls-Muster ändern die mittlere Schicht.
- [ ] 207.5 Klangquelle und Oktave einer Schicht ändern, Rückgängig, Zurücksetzen, eigenen Klang speichern und wieder laden, Projekt speichern und öffnen.
- [ ] 207.6 Akkord halten und „Stimmen“ von 64 auf 3 und zurück drehen: Auf der Bühne verlöschen Punkte und kommen wieder, der Akkord bleibt erkennbar, es knackt nicht und wird nicht deutlich leiser. Der Regler zeigt ganze Zahlen.

## 208. Beispielprojekt „Zugvögel“

- [ ] 208.1 Projekt → Beispielprojekte → „Zugvögel – Filmmusik“ öffnen und ganz abspielen: ohne Aussetzer, der Schluss klingt aus.
- [ ] 208.2 Editor der Spur „Schwarm“ öffnen und von vorn abspielen: Auf der Bühne sind zuerst drei Punkte, bis zum Refrain werden es 64, der Regler „Stimmen“ zeigt die Automation.
- [ ] 208.3 Editor der Spur „Chor“ öffnen: Vor jedem Refrain laufen die Punkte auseinander und landen auf der Eins auf dem Akkord.

## 209. Beispielprojekte: runde Leads

- [ ] 209.1 Neonküste, Glasfassade, Morgenlicht und Drehmoment abspielen: Die Melodie fügt sich ein, klingt warm und spielt Akkorde; nichts pfeift oder gleitet auffällig.
- [ ] 209.2 AF Poly, Klang „Sync-Lead“ zusammen mit einem Klavier spielen: Beide stimmen überein.
- [ ] 209.3 In allen Beispielen führt die Musik, der Kick trägt nur; nichts scheppert.
- [ ] 209.4 „Winterlicht“ und „Briefe um Mitternacht“ öffnen und abspielen: ruhig, sauberer Schluss; der Walzer zeigt 3/4 im Lineal.

## 210. AF GMSynth: Schieberegler nach dem Klangwechsel

- [ ] 210.1 AF GMSynth öffnen, einen anderen Klang wählen und „Helligkeit“ ziehen: Der Regler bewegt sich, sein Wert folgt, der Klang ändert sich.

## 211. AF Rondo

- [ ] 211.1 Rechtsklick auf eine leere Stelle einer Instrumentenspur → „Neuer Rondo-Clip“: Das Fenster öffnet sich, Leertaste spielt, die Ringe laufen flüssig, Funken und Leuchtlinie passen zum Ton.
- [ ] 211.2 Schritte auf den Ringen ziehen, während der Song läuft: Der Klang folgt sofort, ohne Lücken oder hängende Töne. Strg+Z nimmt eine ganze Ziehbewegung zurück.
- [ ] 211.3 „Abwickeln“: Die Ringe rollen sich weich zu Zeilen auf und zurück; Ziehen geht in beiden Ansichten.
- [ ] 211.4 Beim Spielen eine Variation anklicken: Die Kachel pulsiert und übernimmt genau am Taktanfang. Im Stammbaum zurück zu Stand 1.
- [ ] 211.5 Regel „Wenn mitspielt: Kick → Platz machen“ einschalten: Auf jedem Kick-Schlag schweigt die Spur, die Regel leuchtet auf, die Vorschau zeigt den Ton gestrichelt.
- [ ] 211.6 Rondo-Clip auf einer Schlagzeug-Spur anlegen: Jeder Ring ist ein Klang; Klang im Menü „⋯“ wechseln, Ring hinzufügen.
- [ ] 211.7 Griff „⠿“ bei „Bewegung führt“ auf „Cutoff“ ziehen: Der Klang bewegt sich im Takt des Rings.
- [ ] 211.8 „Mit Tasten spielen“ einschalten und einen Akkord halten: Das Muster spielt die gehaltenen Töne; eine Taste allein wird zum Dreiklang.
- [ ] 211.9 „Letzte 4 Takte einfangen“: Hinter dem Rondo-Clip liegt ein Noten-Clip, der genauso klingt.
- [ ] 211.10 Rondo-Clip in den Clip-Launcher ziehen und starten; Doppelklick auf den Platz öffnet das Rondo-Fenster.
- [ ] 211.11 Beispielprojekt „Umlaufbahnen“ öffnen und abspielen: Zupfklang, Glocken und Bass klingen harmonisch, das Schlagzeug liegt deutlich unter der Musik.
- [ ] 211.12 Einstellungen → Bewegung reduzieren: keine Funken und kein Nachleuchten mehr, „Abwickeln“ springt.

## 212. Symbole im Effektmenü

- [ ] 212.1 Spur wählen → Geräte → „Effekt hinzufügen“: Vor jedem der 21 Effekte steht ein Symbol, alle Namen beginnen auf derselben Höhe.
- [ ] 212.2 Die Symbole sind im hellen und im dunklen Design gut zu erkennen, auch auf der markierten Zeile.
- [ ] 212.3 Dasselbe Menü über den Inspektor und über das Hauptmenü öffnen: gleiche Symbole.
- [ ] 212.4 Einen Effekt einfügen und seine Karte zuklappen: Sie zeigt dasselbe Symbol wie das Menü.
- [ ] 212.5 Andere Menüs (Klang, Spur, Datei) sehen aus wie vorher; Häkchen stehen weiter vor dem Namen.

## 213. Menüs mit Acryl

- [ ] 213.1 Windows 11: Rechtsklick auf einen Clip. Der Hintergrund scheint weichgezeichnet durch, die Ecken sind rund – schon beim ersten Öffnen und ohne Aufblitzen.
- [ ] 213.2 Hauptmenü „Projekt“ mit Untermenü „Beispielprojekte“: gleicher Effekt, das Untermenü schließt sauber an.
- [ ] 213.3 Menü über hellen Klaviertasten und über bunten Clips öffnen: Alle Einträge sind gut lesbar, im hellen und im dunklen Design.
- [ ] 213.4 Windows-Einstellungen → Personalisierung → Farben → Transparenzeffekte aus: Menüs sind wieder deckend, ohne Neustart.
- [ ] 213.5 AF.MIXER auf hohen Kontrast stellen: Menüs sind deckend.
- [ ] 213.6 Auswahllisten öffnen (Klänge → „Instrument“, Effektkarte → Preset, Einstellungen): gleicher Effekt, die Liste ist mindestens so breit wie das Feld, lange Listen lassen sich blättern.
- [ ] 213.7 Bei laufender Wiedergabe ein Menü offen lassen: kein Knacken, keine ruckelnde Anzeige.

## 214. Clips über die Zwischenablage

- [ ] 214.1 Rechtsklick auf einen Loop → „Kopieren“, Rechtsklick auf eine leere Stelle derselben Spur → „Einfügen“: Die Kopie liegt am Raster an der angeklickten Stelle und ist ausgewählt. Noch einmal einfügen geht auch.
- [ ] 214.2 „Ausschneiden“, dann auf einer anderen Spur derselben Art „Einfügen“: Der Clip ist umgezogen und klingt gleich; Strg+Z zweimal stellt alles wieder her.
- [ ] 214.3 Audio-Clip kopieren, Rechtsklick auf eine leere Stelle einer Instrumentenspur: „Einfügen“ ist grau; auf einer Audiospur geht es. Umgekehrt mit einem Noten-Clip genauso.
- [ ] 214.4 Direkt nach dem Programmstart ist „Einfügen“ grau.

## 215. Synth-Riffs

- [ ] 215.1 Browser → Loops → Art „Synth-Riffs“: 20 Einträge, jeder lässt sich vorhören.
- [ ] 215.2 Einen Riff auf eine leere Fläche ziehen: Es entsteht eine Spur mit dem passenden Klang und bearbeitbaren Noten; der Loop läuft ohne Lücke durch.
- [ ] 215.3 Tonart des Projekts von Moll auf Dur stellen und denselben Riff neu einfügen: Er passt zur neuen Tonart.
- [ ] 215.4 „Disco-Clav“ zu einer Bassfigur in derselben Tonart: Beide passen jetzt zusammen.

## 216. Demo-Songs mit Effekten

- [ ] 216.1 Startseite → Beispiele: „Nachtfahrt“, „Neonherz“, „Regentag“ und „Winterlicht“ anhören. Der Klang ist voller als vorher, das Schlagzeug bleibt unter der Musik, die Melodien klingen nicht schrill.
- [ ] 216.2 „Nachtfahrt“: Im Breakdown wird die Fläche zerhackt, vor dem Drop baut sich die ganze Mischung auf, auf der Eins ist alles wieder da.
- [ ] 216.3 Eine Spur auswählen: Die Effekte stehen in der Gerätekette, die Automation ist im Arrangement zu sehen und lässt sich bearbeiten.
- [ ] 216.4 „Maschinenhalle“ und „Zugvögel“ laufen ohne Aussetzer (Prozessorlast in der Statuszeile).

## 217. Demo-Songs „Uhrwerk“ und „Nachtgarten“

- [ ] 217.1 Projekt → Beispielprojekte: Beide Songs stehen am Ende der Liste, laden und spielen ohne Aussetzer.
- [ ] 217.2 „Uhrwerk“: Der Breakbeat setzt nach dem Zwischenspiel ein und verschwindet vor dem letzten Refrain wieder.
- [ ] 217.3 „Nachtgarten“: Im Zwischenspiel pulsieren die Streicher im Takt, die Automation „Tiefe“ ist auf der Streicherspur zu sehen.

## 218. Demo-Songs Techno und Country

- [ ] 218.1 Projekt → Beispielprojekte: 25 Songs, die Liste passt auf den Bildschirm oder lässt sich blättern.
- [ ] 218.2 „Schwerkraft“, „Sog“ und „Alarmstufe“: Der Build-up steigert sich bis zum stillen Takt, der Drop drückt, nichts verzerrt oder setzt aus.
- [ ] 218.3 „Sonntag auf der Veranda“, „Nachtzug“, „Letzte Runde“: Klavier, Orgel und Fiddle sind gut zu unterscheiden.
- [ ] 218.4 „Spätvorstellung“: kein Ride mehr, das Hi-Hat-Pedal ist auf 2 und 4 klar zu hören.

## 219. Vocoder

- [ ] 219.1 AF Poly, Klänge → „AF Poly · Vocoder“ → „Chor der Maschinen“: Akkord halten. Ein Satz ist zu verstehen, die Tonhöhe folgt den Tasten.
- [ ] 219.2 Seite „Klang“, Modul „Vocoder“: Links lässt sich zwischen Satz, Spur, Mikro und Datei wechseln. Bänder und Pegel bewegen sich zur Stimme, „S“ leuchtet bei Zischlauten.
- [ ] 219.3 Mikro wählen, mit Kopfhörern sprechen und dabei spielen: in AF Poly, AF Mono, AF.Rack („Sprechender Schaltkreis“, Auswahl in der Kopfleiste) und mit dem Effekt „Vocoder“ auf einer anderen Spur. Die Verzögerung stört nicht.
- [ ] 219.4 „Auf eine Spur aufnehmen“: Eine Spur „Stimme“ entsteht, scharf und stumm. Nach der Aufnahme spricht der Vocoder die Aufnahme, auch im Export.
- [ ] 219.5 Satz → „Eigener Satz …“: Satz tippen, Stimme wählen. Der Synthesizer spricht ihn. Projekt speichern und neu öffnen: Der Satz ist noch da.
- [ ] 219.6 AF Mono „Gesungener Lead“, Mikro, eine Taste halten und singen: Der Synthesizer singt mit und trifft die Töne der Tonart.
- [ ] 219.7 AF Poly „Sprechende Fläche“: Die Stimme öffnet das Filter, obwohl der Vocoder aus ist. Im Reiter „Stimme“ eine Quelle auf einen Regler ziehen.
- [ ] 219.8 Effekt „Vocoder“ auf eine Flächenspur legen, als Stimme die Schlagzeugspur: Die Fläche spielt den Rhythmus. Im Routing führt eine Linie von der Schlagzeugspur dorthin.
- [ ] 219.9 Einsteiger-Ansicht von AF Mono und AF Poly: Unter den großen Reglern steht der Vocoder mit Stimme und fünf Bedienelementen, nichts ist abgeschnitten.
- [ ] 219.10 Projekt → Beispielprojekte → „Stromkreis“: 26 Songs in der Liste. Robotersatz in der Strophe, Chor im Refrain, stotternder Build-up; alles läuft ohne Aussetzer.

## 220. Entf im Audio-Editor, Schere in der Piano-Roll

- [ ] 220.1 Noten-Clip öffnen, Strg+A, dann einen Audio-Clip öffnen, in der Wellenform einen Bereich markieren und Entf drücken: Der Bereich ist weg, die Noten des anderen Clips sind alle noch da.
- [ ] 220.2 Dasselbe in der großen Ansicht (Strg+3).
- [ ] 220.3 Rückgängig bringt den Bereich zurück.

## 221. Bedienkarten, Kopieren und Einfügen, Platz in der Piano-Roll

- [ ] 221.1 Piano-Roll: Eine Note anklicken, dann noch einmal: Die Karte erscheint. „Anschlag“ ziehen: Die Karte bleibt offen, beim Loslassen ist die Note kurz zu hören, ein Strg+Z nimmt die ganze Bewegung zurück.
- [ ] 221.2 Mehrere Noten auswählen, eine davon anklicken: Überschrift „… Noten gewählt“, der Regler bewegt alle, die Unterschiede bleiben.
- [ ] 221.3 Kurzer Rechtsklick auf eine Note öffnet die Karte, mit gedrückter rechter Taste über Noten ziehen löscht sie, Rechtsklick auf eine leere Stelle zeigt das Menü mit „Hier einfügen“.
- [ ] 221.4 „Noten bearbeiten“ → Legato, In 2 teilen, Zusammenfügen, Akkorde anschlagen: Ergebnis stimmt, die Noten bleiben ausgewählt.
- [ ] 221.5 Noten mit Strg+C kopieren, einen anderen Noten-Clip öffnen, zweimal Strg+V: Sie stehen an der Abspielposition, die zweite Kopie direkt dahinter.
- [ ] 221.6 Drum-Editor: Kurzer Rechtsklick auf einen Schlag öffnet die Karte, Lautstärke, Verschiebung und Panorama sind zu hören (Panorama mit der Drum Machine). Ein Klick neben die Karte schließt sie nur und setzt keinen Schlag.
- [ ] 221.7 Audio-Editor: Bereich markieren, hineinklicken. „Pegel“, „Einblenden“ und „Ausblenden“ ändern nur diese Stelle, die Wellenform folgt sofort. „Tonhöhe“ verschiebt nur den Bereich.
- [ ] 221.8 Audio-Editor: „Rückwärts“, „Normalisieren“, „Auf neue Spur kopieren“, „Entfernen und aufrücken“ je einmal ausführen und mit einem Strg+Z zurücknehmen.
- [ ] 221.9 Einen rückwärts laufenden Clip und einen mit Warp-Markern teilen: Beide Teile klingen zusammen wie vorher.
- [ ] 221.10 Piano-Roll im Dock, Experten-Ansicht: Noten sind zu sehen, die Werkzeugleiste ist einzeilig. „Ansicht“ → „Anschlag-Spur“ blendet den Streifen aus, die Wahl gilt auch nach einem Neustart.
- [ ] 221.11 Einstellungen → „Rechtsklick löscht sofort“ einschalten: Rechtsklick löscht in Piano-Roll und Drum-Editor wie früher.

## 222. Clip im Editor abspielen, Werkzeugleiste im Audio-Editor

- [ ] 222.1 Noten-Clip öffnen, Song steht: „Clip abspielen“ spielt nur diesen Clip, die Linie läuft in der Piano-Roll mit, die Position des Songs oben ändert sich nicht. Noch ein Klick hält an.
- [ ] 222.2 „Clip wiederholen“ aus: Der Clip spielt einmal bis zum Ende. Ein: Er wiederholt sich ohne Lücke.
- [ ] 222.3 Während er läuft, Noten setzen, verschieben, löschen und den Anschlag ändern: Es ist gleich zu hören, nichts bleibt hängen.
- [ ] 222.4 Dasselbe im Drum-Editor, auch mit Swing.
- [ ] 222.5 Audio-Clip: Pegel, Blenden und Tonhöhe ändern, während er läuft. Er klingt wie im Song.
- [ ] 222.6 Bei laufendem Clip den Song starten (Knopf und Leertaste): Der Clip hört auf. Bei laufendem Song „Clip abspielen“: Der Song hält an.
- [ ] 222.7 Audio-Editor: Alle Symbolknöpfe sind gleich groß und nennen im Tooltip ihren Zweck. Ohne Markierung sind Herausschneiden und Kürzen ausgegraut.

## 223. Update-Hinweis

- [ ] 223.1 Mit einer älteren Version als der auf GitHub starten: In der Titelzeile steht „Update …“, die Karte öffnet sich. Beim nächsten Start bleibt nur der Knopf.
- [ ] 223.2 „Laden“ öffnet das Setup im Browser, „Auf GitHub ansehen“ die Seite der Version.
- [ ] 223.3 „Hilfe → Nach Updates suchen …“ mit der neuesten Version meldet „Du hast die neueste Version“, ohne Internet „nicht erreichbar“.
- [ ] 223.4 Schalter aus (Karte oder Einstellungen): Beim nächsten Start wird nicht gesucht.

## 224. Anspielen im Browser, WaveShell

- [ ] 224.1 Browser: Zehn Instrumente und zehn Loops nacheinander anspielen. Die Taste zeigt jedes Mal Stop, bis der Klang endet oder gestoppt wird.
- [ ] 224.2 Nicht stoppen: Instrument und Loop enden nach drei Durchläufen, die Taste zeigt danach Play.
- [ ] 224.3 Loop anspielen, während der Song läuft: Er liegt im Takt, der angefangene Durchlauf zählt nicht mit.
- [ ] 224.4 Einstellungen → Plugins neu prüfen, mit WaveShell: Die Anzeige zählt die Plugins der Datei hoch, am Ende stehen alle im Browser. Andere Plugins sind schon vorher da.
- [ ] 224.5 Ein Waves-Plugin auf eine Spur legen: „lädt …“, dann läuft es, die eigene Oberfläche öffnet sich.
- [ ] 224.6 Plugin entfernen, während es noch lädt: AF.MIXER bleibt nicht stehen.
- [ ] 224.7 Projekt mit mehreren Waves-Plugins speichern, schließen, öffnen: Alle laden mit ihren Einstellungen.

## 225. Visualizer, erste Etappe

- [ ] 225.1 Der Reiter „Visualizer“ steht ganz rechts, Strg+8 öffnet ihn. Ein Song läuft: Das Bild bewegt sich flüssig, der Ton bleibt ohne Aussetzer.
- [ ] 225.2 „Neon-Klaviatur“: Die Punkte treffen ihre Taste genau, wenn der Ton zu hören ist – auch mit großer Puffergröße oder Bluetooth-Kopfhörer.
- [ ] 225.3 Alle drei Stile und Farbwelten durchklicken, „Stärke der Reaktion“ ziehen. Speichern, Projekt neu öffnen: Die Wahl ist noch da.
- [ ] 225.4 Während der Song läuft, eine Spur stummschalten und Noten in der Piano-Roll ändern: Das Bild zeigt es gleich.
- [ ] 225.5 Symbol am Reiter: Der Visualizer steht im eigenen Fenster, auf einem zweiten Bildschirm, zugleich mit dem Mixer-Fenster. Programm beenden und starten: Beide stehen wieder dort.
- [ ] 225.6 Doppelklick auf das Bild: Vollbild auf demselben Bildschirm. Leertaste startet und stoppt, der Mauszeiger verschwindet, Esc schließt.
- [ ] 225.7 Einstellungen → Diagnose-Protokoll einschalten, Visualizer öffnen: Im Protokoll steht „visualizer: OpenGL, …“ mit dem Namen der Grafikkarte.
- [ ] 225.8 Mixer-Fenster abdocken, verschieben, schließen: verhält sich wie vorher.

## 226. Visualizer: 21 Stile

- [ ] 226.1 Alle 21 Stile bei laufendem Song durchklicken: Jeder bewegt sich flüssig mit der Musik, der Ton bleibt ohne Aussetzer. Das Mausrad blättert durch die Reihe.
- [ ] 226.2 „Rock“: Eine Melodie leuchtet auf den richtigen Saiten und Bünden. „Murmelbahn“: Die Murmeln treffen ihren Klangstab genau, wenn der Ton zu hören ist.
- [ ] 226.3 „Industrial“: Die Presse schlägt auf jeden Bassschlag zu. „Hardrock“: Jeder Snare-Schlag ist ein Blitz.
- [ ] 226.4 „Schallplatte“ und „Schriftplakat“ zeigen den Songtitel.
- [ ] 226.6 „Kassette“: Der Songtitel steht auf dem Etikett, das Licht auf dem Band ist vorn in der Mitte, wenn sein Ton klingt. Nach acht Takten dreht sie auf Seite B.
- [ ] 226.5 Wiedergabe anhalten: Das Bild kommt nach wenigen Sekunden zur Ruhe.

## 227. Visualizer: Video und Texteinblendung

- [ ] 227.1 Visualizer → „Als Video exportieren …“: Es entsteht eine MP4-Datei mit 1920 × 1080. Sie läuft in der Windows-Medienwiedergabe und auf YouTube, Bild und Ton passen vom Anfang bis zum Ende zusammen.
- [ ] 227.2 Die Farben im Video sehen aus wie auf der Bühne (Schwarz ist schwarz, nichts wirkt ausgewaschen).
- [ ] 227.3 Während des Exports einen Song abspielen und Noten ändern: AF.MIXER bleibt bedienbar, das Video zeigt den Stand vom Start des Exports.
- [ ] 227.4 Export abbrechen: Es bleibt keine Datei zurück, eine frühere Fassung ist unverändert.
- [ ] 227.5 „60 Bilder je Sekunde“ einschalten: Das Video läuft sichtbar flüssiger.
- [ ] 227.6 „Text einblenden“: Alle Animationen, Schriften und Lagen durchgehen. Jede Änderung ist gleich auf der Bühne zu sehen, auch bei stehendem Song. Tippen in den Feldern löst keine Tastenkürzel aus.
- [ ] 227.7 Text „Am Anfang und Ende“: Im Video steht er an beiden Stellen, in Vorschau und Vollbild auch.
- [ ] 227.8 Diagnose-Protokoll nach einem Export: „video export: OpenGL, …, Windows“.

## 228. Visualizer: Reiter und anpassbare Breite

- [ ] 228.1 Reiter „Stil“, „Texte“, „Video“ wechseln: Jeder zeigt nur seine Einstellungen, das Symbol daneben öffnet das Vollbild.
- [ ] 228.2 Trenner links vom Einstellbereich ziehen: Der Bereich wird breiter und schmaler, die Bühne passt sich an und bleibt 16:9. Felder ordnen sich in zwei bis vier Spalten.
- [ ] 228.3 Programm neu starten und Visualizer abdocken: Die Breite ist noch da. Doppelklick auf den Trenner stellt sie zurück. Ein schmales Fenster lässt der Bühne ihren Platz.
- [ ] 228.4 Video: Bereich „Schleife“ und einen Abschnitt exportieren. Bild und Ton passen zusammen, der Text erscheint am Anfang des Ausschnitts.
- [ ] 228.5 „Projekt → Als Video exportieren …“ öffnet den Visualizer mit dem Reiter „Video“, auch wenn er im eigenen Fenster steht.

## 229. Visualizer: Strichmännchen

- [ ] 229.1 Stil „Strichmännchen“ bei laufendem Song: Die drei tanzen auf dem Schlag, alle zwei Takte wechselt der Tanz, jeder zweite ist gemeinsam.
- [ ] 229.2 Eine ruhige und eine laute Stelle vergleichen: Die Schritte werden mit der Lautstärke größer. Beim Anhalten bleiben sie stehen.

## 230. Visualizer: CD

- [ ] 230.1 Stil „CD“ bei laufendem Song: Die Spuren leuchten unten am Laser genau auf ihrem Ton auf. Bewegt sich flüssig, der Ton bleibt ohne Aussetzer.
- [ ] 230.2 Nach acht Takten dreht sie sich auf die bedruckte Seite, der Songtitel ist gut zu lesen.
- [ ] 230.3 Stil „Kassette“ sieht aus wie vorher.

## 231. Tippen in Textfeldern

- [ ] 231.1 Visualizer → Texte, Browser-Suche und Spurname: „AF.MIXER Marc Quer rmcq“ lässt sich vollständig tippen, auch im abgedockten Visualizer.
- [ ] 231.2 Ohne Textfeld wirken die Kürzel wie vorher: M stumm, Umschalt+M Solo, R Aufnahme, C Metronom, Leertaste Wiedergabe, Entf löscht.
- [ ] 231.3 Bedienkarte offen (Klick auf eine Note): Entf, Strg+Z und Leertaste wirken weiterhin.

## 232. Visualizer: sachliche Stile, neue Farbwelten

- [ ] 232.1 Die acht Stile am Ende der Reihe bei laufendem Song durchklicken: Jeder folgt der Musik flüssig, auch bei einem Song nur aus Aufnahmen.
- [ ] 232.2 „Akkordkreis“: Ein C-Dur-Akkord spannt ein Dreieck zwischen C, G und E auf. „Stimmenlinien“: Die Punkte sitzen an der Abspiellinie, wenn der Ton klingt.
- [ ] 232.3 Alle 14 Farbwelten mit einem hellen und einem dunklen Stil ansehen. „Schwarz-Weiß“ enthält keine Farbe.

## 233. Visualizer: Androidin

- [ ] 233.1 Stil „Androidin“ bei laufendem Song: Der Kopf steht still, Schleier, Druckwellen und Lichtpunkte folgen der Musik flüssig, auch im Vollbild. Der Ton bleibt ohne Aussetzer.
- [ ] 233.2 Farbwelten „Ozean“, „Gold“ und „Schwarz-Weiß“: Licht am Kopf und Schleier wechseln die Farbe.
- [ ] 233.3 Einen Abschnitt als Video exportieren: Das Bild sieht aus wie in der Vorschau, die Ränder des Kopfs sind sauber.

## 234. Visualizer: Neon-Blaster

- [ ] 234.1 Stil „Neon-Blaster“ bei laufendem Song: Gerät und Membranen pulsieren auf der Bassdrum, die Skala folgt dem Spektrum, alles läuft flüssig, auch im Vollbild. Der Ton bleibt ohne Aussetzer.
- [ ] 234.2 Der Neonschein ist weich, ohne Streifen oder Kanten, auch im exportierten Video.
- [ ] 234.3 Einige Farbwelten durchklicken: Röhren und Klang wechseln die Farbe.

## 235. Visualizer: Neon-Racer

- [ ] 235.1 Stil „Neon-Racer“ bei laufendem Song: Noten erreichen den Bug genau auf ihrem Ton, der Wagen durchfährt die Tore auf der Bassdrum. Die Fahrt läuft flüssig, auch im Vollbild, der Ton bleibt ohne Aussetzer.
- [ ] 235.2 Ein Song nur aus Aufnahmen: Tore kommen im Takt, Häuser und Klangbänder folgen dem Klang.
- [ ] 235.3 Einige Farbwelten durchklicken: Wagen, Stadt und Straße wechseln die Farbe.

## 236. AF Materia

- [ ] 236.1 Neue Spur mit „AF Materia“ anlegen und den Editor öffnen: Signalweg, Bühne, Detailfeld, Pad und Modulationsleiste sind vollständig zu sehen, hell und dunkel.
- [ ] 236.2 Tasten spielen: Beide Körper bewegen sich flüssig zum Ton, die Teiltöne darunter folgen, der Ton bleibt ohne Aussetzer. Klick auf einen Körper schlägt ihn an und setzt den Anschlagpunkt.
- [ ] 236.3 Karten „Körper A“ und „Körper B“: Form wählen, den Materialregler von Gummi bis Stahl ziehen. Der Klang ändert sich stufenlos, Strg+Z nimmt den ganzen Zug zurück.
- [ ] 236.4 Kopplung umschalten, „Variation“ mehrmals drücken, danach mit Strg+Z zurück.
- [ ] 236.5 Aus jeder der acht Gruppen einen Klang anhören, tief und hoch: Gestrichene Klänge treffen die gespielte Tonhöhe, nichts ist auffällig lauter als der Rest.
- [ ] 236.6 Eine Modulationsquelle auf einen Regler ziehen: violetter Ring, der Regler bewegt sich beim Spielen mit.
- [ ] 236.7 Beispielprojekt „Aggregatzustände“ abspielen, dabei den Editor der Spur „Zupfklang“ offen lassen: Das Material wandert sichtbar und hörbar von Gummi bis Stahl.
- [ ] 236.8 AF Materia auf dem Spielplatz als Instrument wählen und eine Szene starten.

## 237. AF Vector

- [ ] 237.1 Neue Spur mit „AF Vector“ anlegen und den Editor öffnen: Signalweg, Klangkarte mit Obertönen, Detailfeld, Mischung und Modulationsleiste sind vollständig zu sehen, hell und dunkel.
- [ ] 237.2 Tasten spielen: Jede Note wandert als heller Punkt mit Schweif über die Karte, Klang, Mischung und Obertöne folgen, der Ton bleibt ohne Aussetzer.
- [ ] 237.3 Eine Quelle ziehen, eine freie Stelle gedrückt halten und weiterziehen (der Ton folgt der Maus), Doppelklick auf eine freie Stelle legt eine Quelle an. Strg+Z nimmt jeden Schritt zurück.
- [ ] 237.4 „Weg zeichnen“ einschalten und einen Strich ziehen: Die Noten folgen ihm. Karte „Weg“ wählen und Punkte einzeln ziehen.
- [ ] 237.5 „Wählen …“: andere Wavetable, Rauschen, eine eigene Aufnahme (WAV oder MP3). Die Aufnahme klingt auf jeder Taste in der richtigen Tonhöhe.
- [ ] 237.6 Überblenden, Verschmelzen und Modulieren nacheinander wählen, während ein Akkord klingt: kein Knacken, etwa gleiche Lautstärke.
- [ ] 237.7 Karte „Wellenfolge“ einschalten und Balken zeichnen: Der laufende Schritt leuchtet, die Quelle wechselt im Takt.
- [ ] 237.8 Neben dem Detailfeld zwischen „Mischung“ und „Pad“ umschalten; das Pad verschiebt den Ort.
- [ ] 237.9 Aus jeder der acht Gruppen einen Klang anhören, tief und hoch: Nichts ist auffällig lauter als der Rest.
- [ ] 237.10 Beispielprojekt „Wanderkarte“ abspielen, dabei den Editor der Spur „Fläche“ offen lassen: Die Automation schiebt die Noten sichtbar über die Karte.
- [ ] 237.11 AF Vector auf dem Spielplatz als Instrument wählen und eine Szene starten.

## 238. AF Nebula

- [ ] 238.1 Neue Spur mit „AF Nebula“ anlegen und den Editor öffnen: Signalweg, Aufnahme mit Kornregen, Detailfeld, Wolken und Modulationsleiste sind vollständig zu sehen, hell und dunkel.
- [ ] 238.2 Tasten spielen: Körner leuchten in der Aufnahme auf, der Kornregen läuft flüssig, der Ton bleibt ohne Aussetzer.
- [ ] 238.3 Orange Marke und gestrichelte Linie ziehen, dann an eine andere Stelle klicken und ziehen: Der Ton folgt der Maus. Strg+Z nimmt jeden Zug zurück.
- [ ] 238.4 Oben auf „Klang“ umschalten: Die Sternkarte erscheint, das Kreuz lässt sich ziehen, Körner blitzen auf den Sternen auf.
- [ ] 238.5 „Wählen …“: Werksaufnahme, eigene Datei (WAV oder MP3), „Klang einer Spur“ und „Audio-Clip des Songs“. Eine gesungene oder gespielte Aufnahme klingt mit „Gestimmt“ auf jeder Taste richtig.
- [ ] 238.6 Projekt mit eigener Aufnahme speichern, die Audiodatei verschieben und das Projekt neu öffnen: Der Klang ist unverändert.
- [ ] 238.7 „Live-Eingang“ wählen, rechts unter „Live“ das Mikrofon einstellen, sprechen und dabei Tasten halten. „Einfrieren“ hält den Klang an, „Aufnehmen“ macht daraus eine feste Aufnahme.
- [ ] 238.8 Karte „Stimmung“: zwischen „Frei“, „Gestimmt“ und „Im Gleichklang“ wechseln, während ein Akkord klingt: kein Knacken, etwa gleiche Lautstärke. „Formant“ aufdrehen und hohe Töne spielen: Die Stimme bleibt dieselbe.
- [ ] 238.9 Zweite Wolke mit „+“ einschalten, unter „Wolken“ die Pegel ziehen, Wolke wieder ausschalten.
- [ ] 238.10 Aus jeder der acht Gruppen einen Klang anhören, tief und hoch: Nichts ist auffällig lauter als der Rest.
- [ ] 238.11 Beispielprojekt „Sternwarte“ abspielen, dabei den Editor der Spur „Fläche“ offen lassen: Die Marke wandert mit der Automation durch die Aufnahme.
- [ ] 238.12 AF Nebula auf dem Spielplatz als Instrument wählen und eine Szene starten.
- [ ] 238.13 Werksaufnahmen „Cello“, „Geige“, „Konzertgitarre“, „Klavier“ und „Chor“ nacheinander wählen: Sie klingen wie die Instrumente aus AF GMSynth.

## 239. AF Prisma

- [ ] 239.1 Neue Spur mit „AF Prisma“ anlegen und den Editor öffnen: Signalweg, Prisma, Spektrum mit Relief, Detailfeld, „Verwandlung“ und Modulationsleiste sind vollständig zu sehen, hell und dunkel. Der Kopf mit Quellen und Morph passt in eine Zeile.
- [ ] 239.2 Akkorde spielen: Farbige Strahlen treten aus dem Prisma und wandern flüssig nach rechts, der Ton bleibt ohne Aussetzer. Nach dem Verklingen steht das Bild still.
- [ ] 239.3 Links am Prisma auf und ab ziehen: Der Klang verwandelt sich ohne Sprung von A nach B. Strg+Z nimmt den Zug zurück.
- [ ] 239.4 Einen Strahl anklicken und halten: Nur dieser Teilton klingt. Nach dem Loslassen klingt wieder alles.
- [ ] 239.5 Rechts im Spektrum ziehen: Die orange Kurve folgt der Maus, die Karte „Relief“ steht auf „Gezeichnet“, der Klang folgt.
- [ ] 239.6 „Verwandlung“: einen der vier Balken ziehen. „Morph“ springt auf „Getrennt“, die anderen drei bleiben stehen.
- [ ] 239.7 Klang „Glocken im Akkord“: Akkorde wechseln. Die Glocken klingen immer rein dazu. Karte „Brechung“ auf „Frei“ stellen: Sie klingen wieder wie echte Glocken.
- [ ] 239.8 Karte „Quellen“, „Wählen …“: Werksspektrum, „Teiltöne zeichnen“ (Balken mit der Maus ziehen), eigene Datei, „Klang einer Spur“ und „Audio-Clip des Songs“. Eine gesungene oder gespielte Aufnahme klingt auf jeder Taste richtig.
- [ ] 239.9 „Live-Eingang“ wählen, rechts unter „Live“ das Mikrofon einstellen, sprechen und dabei Akkorde halten: Der Akkord spricht. „Eingang einfrieren“ hält den Klang an, „Aufnehmen“ macht daraus eine feste Aufnahme.
- [ ] 239.10 Projekt mit eigener Aufnahme speichern, die Audiodatei verschieben und das Projekt neu öffnen: Der Klang ist unverändert.
- [ ] 239.11 Aus jeder der acht Gruppen einen Klang anhören, tief und hoch: Nichts ist auffällig lauter als der Rest.
- [ ] 239.12 Beispielprojekt „Spektralfarben“ abspielen, dabei den Editor der Spur „Fläche“ offen lassen: Die Strahlen rasten bei jedem Akkord neu ein, der Ring am Morph folgt der Automation.
- [ ] 239.13 AF Prisma auf dem Spielplatz als Instrument wählen und eine Szene starten.

## 240. Master-Assistent: Vergleich

- [ ] 240.1 Beispielprojekt „Sonntag auf der Veranda“ laden, Master-Assistenten durchlaufen und bei laufendem Song zwischen „Original“ und „Gemastert“ wechseln: Beide sind etwa gleich laut.
- [ ] 240.2 „Gleich laut vergleichen“ ausschalten: Der echte Lautstärkeunterschied ist zu hören.
- [ ] 240.3 Mit einem Referenztrack als Ziel: Alle drei Varianten sind etwa gleich laut.

## 241. Version 2.0.0

- [ ] 241.1 Hilfe → Über AF.MIXER und das Startbild zeigen „Version 2.0.0“.
- [ ] 241.2 Release-Build: artifacts\installer enthält AF.MIXER-2.0.0-setup-x64.exe und AF.MIXER-2.0.0-win-x64-portable.zip.
- [ ] 241.3 Setup über eine installierte Version 1.8.0 laufen lassen: Einstellungen, eigene Klänge und Projekte bleiben erhalten.

## 242. Drum-Editor: eigene Länge je Zeile

- [ ] 242.1 Clip mit 4 Takten: Im Kopf der Bassdrum auf „Clip“ klicken und „2 Takte“ wählen. Die Schläge der Takte 1 und 2 erscheinen blass in den Takten 3 und 4 und sind zu hören. Die Hi-Hat bleibt unverändert.
- [ ] 242.2 Rechtes Ende des Musters mit der Maus ziehen (Zeiger wird zum Doppelpfeil): Die Länge steht daneben, die Wiederholungen folgen sofort. Zurückziehen bringt Gekürztes wieder, Esc bricht ab, Strg+Z nimmt den Zug in einem Schritt zurück.
- [ ] 242.3 In eine blasse Wiederholung klicken: Der Schlag erscheint in allen Durchläufen. Ebenso Lautstärke und Verschiebung unter dem Raster.
- [ ] 242.4 Alt+Klick auf einen Schlag in der letzten Wiederholung: Er fehlt nur dort. Alt+Klick auf ein leeres Feld setzt ihn nur dort (Punkt in der Ecke). Das Hauptmenü öffnet sich beim Loslassen von Alt nicht.
- [ ] 242.5 Rechtsklick auf einen Schlag: „Gilt“ auf „Nur hier“ stellen und die Lautstärke ändern. Nur dieser Schlag ändert sich. „Überall“ stellt ihn wieder her.
- [ ] 242.6 Karte → „Spielt“ → „Jedes 2. Mal“: In den anderen Durchläufen steht ein leerer Rahmen. Ein Klick darauf lässt den Schlag wieder jedes Mal spielen.
- [ ] 242.7 Hi-Hat auf „3 Viertel“ stellen: Unter dem Raster steht „Gemeinsame Runde“ mit der Länge, nach der alle Zeilen wieder zusammen beginnen. „Clip auf die volle Runde verlängern“ im selben Menü passt den Clip an.
- [ ] 242.8 Clip mit 1 Takt, Hi-Hat auf „Länger“ → „4 Takte“: Der Clip wächst auch im Arrangement auf 4 Takte, die anderen Zeilen wiederholen sich.
- [ ] 242.9 Clip im Arrangement länger und kürzer ziehen und teilen: Kein Schlag geht verloren.
- [ ] 242.10 Dasselbe in einem Launcher-Clip und in einem Schlagzeug-Platz auf dem Spielplatz. Projekt speichern und neu öffnen: Längen und Ausnahmen sind erhalten.

## 243. Drum-Editor: Schläge verteilen

- [ ] 243.1 Rechtsklick auf den Kopf der Hi-Hat → „Schläge verteilen …“: Die Karte öffnet sich unter der Zeile, die Schläge bleiben sichtbar.
- [ ] 243.2 „Schläge“ auf 5 ziehen: „5 auf 16“ steht daneben, das Raster folgt sofort. Mit Wiedergabe in Schleife ist der neue Rhythmus nach dem Loslassen zu hören.
- [ ] 243.3 „Versatz“ ziehen: Das Muster wandert nach rechts und läuft vorne wieder herein.
- [ ] 243.4 „Auf“ von „1 Takt“ auf „2 Takte“ stellen: „Schläge“ reicht jetzt bis 32, der Griff des Reglers steht richtig.
- [ ] 243.5 „Muster von vorher“ stellt die alten Schläge mit ihren Lautstärken her. Strg+Z nimmt jeden Zug einzeln zurück und schließt die Karte.
- [ ] 243.6 Zeile mit eigener Länge „3 Viertel“: Verteilt wird auf 12 Schritte, die blassen Wiederholungen folgen.

## 244. Drum-Editor: Raster und Swing je Zeile, neue Vorschläge

- [ ] 244.1 Rechtsklick auf die Hi-Hat → „Raster dieser Zeile“ → „1/8T“: Nur diese Zeile zeigt breitere Triolen-Felder, im Zeilenkopf steht „1/8T“. Klicken setzt Schläge auf die Triolen, zu hören gegen die gerade Bassdrum.
- [ ] 244.2 Schläge der Bassdrum in die Triolen-Zeile ziehen und zurück: Sie rasten im Raster der Zielzeile ein, die Vorschau beim Ziehen liegt richtig.
- [ ] 244.3 Auswahlrahmen über Zeilen mit verschiedenem Raster, Strg+C, Strg+V, Strg+D: alles bleibt im Takt.
- [ ] 244.4 „Swing dieser Zeile …“ auf 66 % ziehen: Nur diese Zeile schwingt, auch im exportierten Audio. „Wie der Clip“ hebt es auf.
- [ ] 244.5 Bassdrum und Snare sperren (Schloss erscheint). Im Groove-Helfer mehrmals „Neu würfeln“: Nur die anderen Zeilen ändern sich, jeder Klick klingt anders. Strg+Z holt den vorigen Vorschlag zurück.
- [ ] 244.6 „Weniger“, „Normal“ und „Mehr“ ergeben hörbar verschieden dichte Beats. Vorlage einsetzen, Variation und Fill lassen gesperrte Zeilen ebenfalls stehen.
- [ ] 244.7 Projekt speichern und neu öffnen: Raster, Swing und Sperre sind erhalten.

## 245. Visualizer: Breakdance

- [ ] 245.1 Stil „Breakdance“ bei laufendem Song: Schritte sitzen auf dem Schlag, die Neonlinien laufen von der Wand nach vorn, alles flüssig, auch im Vollbild. Der Ton bleibt ohne Aussetzer.
- [ ] 245.2 Song umbenennen (kurzer, langer Titel, Umlaute): Das Graffiti zeigt den neuen Titel lesbar auf bis zu drei Zeilen.
- [ ] 245.3 Einige Farbwelten durchklicken: Schriftzug, Wand und Linien wechseln die Farbe, die Schuhe bleiben weiß.
- [ ] 245.4 Ein Song nur aus Aufnahmen und eine leise Stelle: Es wird im Takt getanzt, bei leiser Musik kleiner.

## 246. Visualizer: Achterbahn

- [ ] 246.1 Stil „Achterbahn“ bei laufendem Song im Vollbild: Die Fahrt ist flüssig und ruckelt nicht, auch im Looping. Der Ton bleibt ohne Aussetzer.
- [ ] 246.2 Tore werden auf dem Bassschlag durchfahren, die Lichter erreichen den Bug auf ihrem Ton.
- [ ] 246.3 Vor einer Stelle, an der der Song deutlich voller wird, geht es bergauf, auf ihrem ersten Schlag beginnt der Sturz.
- [ ] 246.4 Der Songtitel steht kurz nach dem Start oder nach einem Sturz lesbar über der Bahn, auch mit Umlauten.

## 247. Visualizer: Flipper

- [ ] 247.1 Stil „Flipper“ bei laufendem Song im Vollbild: Die Kugel trifft hörbar auf den Tönen der Melodie, alles läuft flüssig, der Ton bleibt ohne Aussetzer.
- [ ] 247.2 In einer Pause der Melodie schlagen die Flipperfinger die Kugel im Takt zurück.
- [ ] 247.3 Die Leuchttafel zeigt den Songtitel lesbar, der Punktestand steigt und stimmt nach einem Sprung im Song wieder.

## 248. Visualizer: Nachtzug

- [ ] 248.1 Stil „Nachtzug“ bei laufendem Song im Vollbild: Der Zug fährt flüssig durch, der Ton bleibt ohne Aussetzer.
- [ ] 248.2 Die Fenster eines Wagens leuchten mit den Noten seiner Spur, die Fahrgäste nicken auf dem Schlag.
- [ ] 248.3 Kurzer und langer Songtitel, auch mit Umlauten: Das Graffiti ist lesbar und spiegelt sich im Bahnsteig.

## 249. Visualizer: Fernsehwand

- [ ] 249.1 Stil „Fernsehwand“ bei laufendem Song im Vollbild: Alles läuft flüssig, der Ton bleibt ohne Aussetzer.
- [ ] 249.2 Notenrollen, Ringe und Bildstörungen passen hörbar zum Takt, das Umschalten sitzt auf dem Schlag.
- [ ] 249.3 Wo der Song deutlich voller wird, erscheint über alle Fernseher der Songtitel; kurze, lange Titel und Umlaute sind lesbar.

## 250. Drum-Editor: Leuchtende Felder

- [ ] 250.1 Clip im Drum-Editor in Schleife abspielen, „Leuchtende Felder“ einschalten: Drei bis fünf leere Felder glimmen ruhig in der Farbe ihrer Zeile, der Ton bleibt ohne Aussetzer.
- [ ] 250.2 Maus auf ein leuchtendes Feld: Es füllt sich, der Schlag ist beim nächsten Durchlauf zu hören. Maus weg: Er ist wieder still. Klingende Becken brechen dabei nicht ab.
- [ ] 250.3 Klick übernimmt den Schlag, danach leuchten neue Felder. Ein Mal Rückgängig nimmt genau diesen Schlag zurück.
- [ ] 250.4 Bei stehender Wiedergabe klingt der Schlag unter der Maus einmal.
- [ ] 250.5 Dasselbe mit einem Clip des Clip-Launchers und einem Drum-Loop im Spielplatz. Den Stil im Groove-Helfer wechseln: Die Felder ändern sich.

## 251. Instrument-Fenster: Kästen auf dem Raster

- [ ] 251.1 Jedes Instrument mit Layout-Symbol öffnen und den Layout-Modus ein- und ausschalten: Kein Kasten verschiebt sich oder ändert seine Größe, auf allen Seiten und Stufen. Gab es dort schon eine eigene Anordnung, vorher „Standard-Anordnung“ wählen.
- [ ] 251.2 Fenster bei laufender Anzeige schmaler und breiter ziehen: Abstände bleiben gleich, die Kästen folgen in ganzen Rasterschritten.
- [ ] 251.3 Windows-Skalierung 125 % und 150 %: wie 251.1.
- [ ] 251.4 Einen Kasten verschieben, Modus verlassen, Fenster neu öffnen: Die eigene Anordnung ist da.

## 252. Browser: Auswahlfelder

- [ ] 252.1 Spielplatz öffnen und zurück ins Arrangement: „Instrument“ und „Art“ zeigen weiter ihre Wahl, auch wenn vorher ein Instrument gewählt war.
- [ ] 252.2 Sprache umschalten: Die Felder in „Klänge“ und „Loops“ sind gefüllt und übersetzt.
