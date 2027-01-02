# Änderungen

Neueste Etappe oben. Die Reihenfolge der kommenden Etappen steht im Konzept, Abschnitt 10.

## MIDI 2.0 und System Exclusive (Avalonia-Fassung)

- **MIDI 2.0:** Ab Windows 11 25H2 spricht AF.MIXER MIDI-Geräte über die Windows MIDI Services an: Anschlag in 16 Bit, Regler in 32 Bit, Tonhöhe, Druck, Klangfarbe, Lautstärke und Panorama für jede einzelne Note. Ältere Windows-Fassungen nutzen weiter den bisherigen Weg.
- **Aufnehmen und Abspielen:** Ausdruck einzelner Noten und Reglerverläufe landen im Clip und sind in der Piano-Roll als Linie in der Note zu sehen.
- **MIDI-Ausgang je Spur:** Spuren spielen zusätzlich auf Hardware, zeitgenau und mit voller Auflösung.
- **System Exclusive:** Neues Fenster „MIDI-Geräte und SysEx“ zum Empfangen, Senden und Sichern, mit Übernahme von DX7-Klängen in den FM Synth und MIDI-CI (Profile und Eigenschaften).
- **Plugins:** Note Expression für CLAP und VST3; VST3-Instrumente reagieren jetzt auch auf Modulationsrad, Tonhöhenrad und Pedale.
- **Dateien:** MIDI-Clip-Dateien (.midi2) lesen und schreiben; .mid-Dateien behalten Tonhöhenrad, Pedale, Druck und SysEx.
- **AF.MIXER als MIDI-Gerät:** Auf Wunsch sehen andere Programme einen virtuellen Anschluss „AF.MIXER“ (Einstellungen → MIDI, ab Windows 11 25H2).
- **Ausdruck in allen Instrumenten:** Auch AF Keys, AF Organ, AF Pads und die Drum Machine folgen der Tonhöhe einzelner Noten.
- **Nachträgliche Aufnahme:** Umschalt+R übernimmt jetzt auch Ausdruck, Räder, Druck und Haltepedal.
- **MIDI-CI:** AF.MIXER bietet das Profil MPE an und berichtet anderen Geräten über den Stand der Regler; umgekehrt holt „Reglerstand holen“ die Stellungen eines Geräts.
- Einzelheiten: docs/MIDI.md.

## Browser: Auswahlfelder bleiben gefüllt

- **Behoben:** Im Browser waren die Auswahlfelder „Instrument“ und „Art“ nach einem Besuch im Spielplatz leer, die Felder der Loops nach einem Wechsel der Sprache. Die Auswahl bleibt jetzt stehen.

## Instrument-Fenster: Kästen von Anfang an auf dem Raster

- **Kein Springen mehr:** Die Kästen der Instrumente liegen schon in der Standardanordnung auf dem Raster. Beim Wechsel in den Layout-Modus bleiben sie, wo und wie groß sie sind, in jeder Fenstergröße.
- **Ruhigere Anordnung:** Zwischen den Kästen ist überall ein Rasterschritt (10 Pixel) Platz, nebeneinanderliegende sind gleich hoch. Auf den Einsteiger-Seiten schließen Regler und Pad unten gemeinsam ab, der Vocoder-Kasten ist so breit wie beide zusammen.
- **Feineres Raster:** 10 statt 20 Pixel, jede fünfte Linie ist kräftiger. Gespeicherte Anordnungen passen weiter.
- **Nichts verschoben, nichts gespeichert:** Wer den Layout-Modus ohne Änderung verlässt, behält die selbsttätige Anordnung, die der Fenstergröße folgt. Bisher wurde sie dabei festgeschrieben.
- **Behoben:** Auf den Einsteiger-Seiten von AF Poly und AF Saw, im Wellen-Editor von AF Wave und neben dem Detailfeld von AF Vector, AF Nebula und AF Prisma rutschten Anzeigen und Umschalter im Layout-Modus an eine falsche Stelle.

## Drum-Editor: Leuchtende Felder

- **Was als Nächstes passt:** Die Taste „Leuchtende Felder“ über dem Raster lässt drei bis fünf leere Felder glimmen, auf denen ein Schlag zum vorhandenen Beat passt. Maßgeblich sind der im Groove-Helfer gewählte Stil, die anderen Takte des Clips und das, was dem Beat noch fehlt.
- **Probehören:** Unter der Maus spielt der Schlag in der laufenden Schleife mit, ohne den Clip zu ändern. Steht die Wiedergabe, klingt er einmal. Ein Klick übernimmt ihn samt Lautstärke, danach leuchten neue Felder.
- **Rücksicht:** Gesperrte und stumme Zeilen leuchten nicht, gelöschte und ausgelassene Schläge werden nicht gleich wieder angeboten. Eigenes Raster und eigene Länge einer Zeile gelten auch hier, ebenso im Clip-Launcher und im Spielplatz. Esc schaltet die Felder aus.

## Visualizer: Fernsehwand

- **Neuer Stil „Fernsehwand“:** Neun alte Röhrenfernseher aus Neon-Umrissen, jeder kleine gehört einer Spur. Sie zeigen Notenrollen, Wellenform, Spektrum, Tunnel, Strahlenkränze und einen Sonnenuntergang der 80er und schalten alle zwei Takte mit kurzem Rauschen um.
- **Alle zusammen:** An den Höhepunkten des Songs und am Ende jeder achttaktigen Runde zeigen alle Fernseher ein gemeinsames Bild, zum Beispiel den Songtitel vor der Sonne. Die Snare stört den Empfang.

## Visualizer: Nachtzug

- **Neuer Stil „Nachtzug“:** Ein U-Bahn-Zug aus Neon-Umrissen fährt durch eine Station, unter den Fenstern steht der Songtitel als buntes Graffiti. Jeder Wagen gehört einer Spur: Seine Fenster leuchten mit ihren Noten auf, die Fahrgäste nicken im Takt.
- **Station:** Zug und Schriftzug spiegeln sich im nassen Bahnsteig, über dem Dach stehen Neonröhren als Spektrum, und die Snare schlägt Funken aus den Schienen.

## Visualizer: Flipper

- **Neuer Stil „Flipper“:** Ein Flippertisch aus Neonröhren in einer dunklen Spielhalle. Die Kugel spielt die Melodie: Auf jedem Ton trifft sie einen Bumper, eine Schleuder oder eine Zielscheibe, hohe Töne liegen oben auf dem Tisch. In Pausen schlagen die Flipperfinger sie im Takt zurück.
- **Spielfeld und Tafel:** Die Lampen im Spielfeld leuchten mit den Noten der einzelnen Spuren, der Bass rüttelt am Tisch. Auf der Leuchttafel stehen der Songtitel, das Spektrum und ein Punktestand, der mit den Noten steigt.

## Visualizer: Achterbahn

- **Neuer Stil „Achterbahn“:** Eine Fahrt vorn im Wagen durch die Nacht, auf einer Bahn aus Neonröhren. Die Strecke entsteht aus dem Song: Ihre Höhe folgt der Melodie. Wo die Musik deutlich voller wird, zieht vorher die Kette den Wagen hoch, und auf dem ersten Schlag kommt der Sturz. Dazwischen liegen Loopings und Schrauben auf Taktanfängen.
- **Im Takt:** Jeder Bassschlag ist ein Tor, jede Note ein Licht über den Schienen, das der Wagen genau auf ihrem Ton erreicht.
- **Umgebung:** Ein Rummelplatz mit Riesenrädern, Zelten und Freifalltürmen, eine Stadt aus Spektrumsbalken am Horizont, das Spektrum im Armaturenbrett und der Songtitel als Leuchtschild über der Bahn.

## Visualizer: Breakdance

- **Neuer Stil „Breakdance“:** Der Songtitel steht als Graffiti im Stil der 80er auf einer Ziegelwand, mit dicken Buchstaben, 3D-Block, Glanzlichtern und Farbläufern. Lange Titel verteilen sich auf bis zu drei Zeilen, Farbwelten färben alles um.
- **Straße:** Von der Wand her laufen bunte Neonlinien über den nassen Asphalt. Jede schwingt mit ihrem Frequenzbereich, die Noten fahren als helle Stücke auf ihr nach vorn. Der Bass lässt Wand und Straße aufleuchten.
- **Turnschuhe:** Zwei Hightops aus weißen Neonlinien tanzen im Takt, unter anderem Toprock, Six-Step, Headspin, Windmühle, Moonwalk und Freezes. Alle zwei Takte kommt eine neue Figur, laute Stellen werden größer getanzt.

## Drum-Editor: Raster und Swing je Zeile, neue Vorschläge

- **Eigenes Raster je Zeile:** Zum Beispiel Hi-Hat in Triolen über gerader Bassdrum. Rechtsklick auf den Zeilenkopf → „Raster dieser Zeile“. Beim Wechsel zwischen geraden Schritten und Triolen rücken die Schläge auf das neue Raster. Verschieben, Kopieren, Verteilen und die Werte unter dem Raster arbeiten mit gemischten Rastern.
- **Eigener Swing je Zeile:** „Swing dieser Zeile …“ öffnet einen Regler. Er gilt in Wiedergabe, Launcher, Spielplatz, MIDI- und Audio-Export.
- **Neuer Vorschlag:** Im Groove-Helfer erzeugt „Neu würfeln“ einen neuen Beat im gewählten Stil, mit wenigen, normal vielen oder vielen Schlägen. Jeder Klick ergibt einen anderen, Strg+Z holt den vorigen zurück.
- **Zeile sperren:** Gesperrte Zeilen (Schloss im Zeilenkopf) bleiben bei Vorlagen, Vorschlägen, Variation und Fill unverändert.

## Drum-Editor: Schläge verteilen

- **Schläge verteilen:** Rechtsklick auf den Zeilenkopf öffnet eine Karte mit zwei Reglern. „Schläge“ setzt eine Zahl von Schlägen möglichst gleichmäßig (euklidischer Rhythmus, etwa 5 auf 16), „Versatz“ lässt sie später beginnen. Das Ergebnis ist sofort im Raster zu sehen.
- Verteilt wird auf 1 Takt, 2 Takte oder den ganzen Clip, bei Zeilen mit eigener Länge auf deren Muster.
- Schläge, die auf ihrem Schritt bleiben, behalten ihre Lautstärke und übrigen Werte. „Muster von vorher“ stellt den alten Stand wieder her.

## Drum-Editor: eigene Länge je Zeile

- **Muster mit eigener Länge:** Jede Zeile kann kürzer sein als der Clip und wiederholt sich dann von selbst, etwa Bassdrum 2 Takte und Hi-Hat 4 Takte. Einstellen über den Knopf im Zeilenkopf oder durch Ziehen am rechten Ende des Musters.
- **Wiederholungen** sind blass. Eine Änderung an einer Stelle gilt für alle. Wird der Clip länger, füllen sich kurze Zeilen von selbst.
- **Krumme Längen** (etwa 3 Viertel gegen 4) sind erlaubt. Der Editor zeigt, wann sich alle Zeilen wieder treffen, und verlängert den Clip auf Wunsch bis dorthin.
- **Länger als der Clip:** Eine Zeile lässt sich auch länger machen. Der Clip wächst mit, die anderen Zeilen wiederholen sich.
- **Nur hier:** Alt+Klick setzt oder löscht einen Schlag in nur einer Wiederholung. In der Bedienkarte bekommt ein Schlag mit „Gilt: Nur hier“ eigene Werte.
- **Jedes n. Mal:** Schläge spielen auf Wunsch nur jedes 2., 3., 4. oder 8. Mal, nur beim ersten oder letzten Mal oder immer außer dann.
- Variation und Fill ändern bei solchen Zeilen nur ihre Stelle. „Wie der Clip“ macht aus allen Wiederholungen einzelne Schläge.
- Funktioniert auch in Launcher-Clips und auf dem Spielplatz. Export und Visualizer spielen die Wiederholungen mit.
- Behoben: In einer stummgeschalteten Zeile klang ein neu gesetzter Schlag trotzdem.

## Version 2.0.0 (29.12.2026)

- Versionsnummer auf 2.0.0 angehoben (Directory.Build.props). Programm, Über-Dialog, Startbild, Installer und portable ZIP übernehmen sie von dort.
- Neu seit 1.8.0: die Synthesizer AF Materia, AF Vector, AF Nebula und AF Prisma mit eigenen Beispielprojekten, die Visualizer-Stile „Androidin“, „Neon-Racer“ und „Neon-Blaster“ sowie der fairere Vergleich im Master-Assistenten.
- Readme: alle 17 Instrumente, die 22 Effekte und der Visualizer mit aktuellen Bildern.

## Master-Assistent: fairer Vergleich

- Behoben: „Gleich laut vergleichen“ war nicht gleich laut, wenn auf der Summe schon Geräte lagen. „Original“ konnte dann über 10 dB lauter sein als „Gemastert“. Jetzt zählt, was wirklich zu hören ist, samt vorhandener Geräte und Plugins.
- Beim Vergleich wird nur noch leiser gestellt, nie lauter. So kann beim Abhören nichts übersteuern.

## Klangnamen

- Behoben: Ein bearbeiteter Klang ohne eigenen Namen zeigte seine interne Kennung (etwa „wave.vowel-lead“). Jetzt steht der Name des Werksklangs da („Vokal-Lead“), auch in den Demo-Songs.

## AF Prisma: neuer Synthesizer aus Teiltönen

- **Neues Instrument „AF Prisma“:** Zerlegt zwei Klänge in ihre einzelnen Teiltöne und setzt daraus einen neuen zusammen, mit bis zu 512 Teiltönen je Stimme.
- **Echte Verwandlung statt Überblenden:** Auf halbem Weg zwischen Cello und Stimme klingt ein einziges neues Instrument. Tonhöhen, Farbe, Bewegung und Geräusch lassen sich gemeinsam oder getrennt verwandeln.
- **Magnet:** Teiltöne rasten auf Halbtöne, die Tonleiter des Songs oder die gerade gespielten Töne ein. So klingen auch Glocken und Metall rein zu jedem Akkord.
- **Relief:** Ein Filter, das jeden Teilton einzeln einstellt: Tiefpass von sanft bis senkrecht, Band, Kamm, Vokal oder eine frei gezeichnete Kurve. Der Bass-Schutz erhält das Fundament.
- **Ausklang und Fächer:** Jeder Teilton bekommt eigenen Einsatz, Ausklang und Platz im Raum. Verwischen macht aus Sprache oder Musik eine Fläche.
- **Quellen:** 39 Werksspektren (echte Instrumente spielt AF GMSynth aus der mitgelieferten Klangbank), von Hand gezeichnete Teiltöne, eigene Dateien, der Klang einer anderen Spur, Audio-Clips oder der Live-Eingang. Eigene Aufnahmen werden im Klang mitgespeichert.
- **Bühne im Editor:** Zwei Lichtstrahlen laufen in ein Glasprisma, jeder Teilton tritt als farbiger Strahl aus. Ziehen am Prisma verwandelt den Klang, ein Klick auf einen Strahl spielt nur diesen Teilton.
- **Vollständige Modulation und Effekte** wie bei AF Nebula, dazu 64 Werksklänge in acht Gruppen.
- **Neues Beispielprojekt „Spektralfarben“:** Zehn von zwölf Spuren spielen AF Prisma.

## AF Nebula: neuer Synthesizer aus Klangkörnern

- **Neues Instrument „AF Nebula“:** Bis zu vier Wolken aus kurzen Klangstücken (Körnern), jede mit eigener Aufnahme. Der Ort wandert durch die Aufnahme, steht still oder läuft rückwärts, je Note, gemeinsam oder nach der Position im Song.
- **Drei Stimmungen:** Frei lässt die Aufnahme, wie sie ist. Gestimmt zieht jedes Korn auf den gespielten Ton. Im Gleichklang schwingen alle Körner zusammen, das ergibt einen klaren, ruhigen Ton. Formant hält die Klangfarbe über die Tastatur fest.
- **Aufnahmen aus vielen Quellen:** 35 Werksaufnahmen, eigene Dateien, der Klang einer anderen Spur, Audio-Clips des Songs oder der Live-Eingang (Spur, Mikrofon oder Datei). Der Live-Eingang lässt sich einfrieren und als Aufnahme übernehmen.
- **Echte Instrumente:** Cello, Geige, Streicher, Konzertgitarre, Harfe, Klavier, Flöte, Bambusflöte, Klarinette, Horn, Orgel, Chor, Spieluhr, Glocke, Kalimba und Marimba spielt AF GMSynth aus der mitgelieferten Klangbank. Stimmen, Glas, Natur und Elektronik werden berechnet.
- **Eigene Aufnahmen reisen mit:** Bis zu 60 Sekunden je Wolke stehen verlustfrei gepackt im Projekt und im gespeicherten Klang. Dateien aus einer Sample-Bibliothek werden nur verknüpft.
- **Ordnung nach Klang:** Auf Wunsch liegen alle Stellen aller Aufnahmen als Sternkarte vor dir, von dunkel bis hell und von glatt bis rau.
- **Bühne im Editor:** Jedes klingende Korn leuchtet dort auf, wo es gelesen wird, daneben fallen die Körner der letzten zwei Sekunden mit Länge und Tonhöhe. Ein Klick in die Aufnahme spielt genau diese Stelle.
- **Vollständige Modulation:** drei LFOs, zwei freie Hüllkurven, Schritte, acht Makros, 24 Matrix-Plätze (auch der Pegel des Live-Eingangs steuert), XY-Pad mit Morph, dazu Filter, Drive, Chorus, Delay und Hall.
- **64 Werksklänge** in acht Gruppen: Flächen, Stimmen, Akustisches, Glas und Glocken, Bass, Melodie, Rhythmus, Landschaften.
- **Neues Beispielprojekt „Sternwarte“:** Zehn von zwölf Spuren spielen AF Nebula.

## AF Vector: neuer Synthesizer mit Klangkarte

- **Neues Instrument „AF Vector“:** Bis zu acht Quellen liegen als Orte auf einer Karte, jede Note wandert auf einem Weg hindurch und klingt nach dem, was in ihrer Nähe liegt. Eine Quelle ist eine von 120 Wavetables, FM, Rauschen, eine eigene Aufnahme oder eine eigene Wavetable, mit eigener Tonhöhe, eigenem Filterversatz, Hallanteil und Panorama.
- **Drei Arten von Zwischenklang:** Überblenden bei gleicher Lautstärke, Verschmelzen (die Obertöne wandern vom einen Klang zum anderen) und Modulieren.
- **Weg und Umlauf:** sechs Formen oder selbst gezeichnet, frei oder im Takt, je Note, gemeinsam oder nach der Position im Song. Mit Zeitraster und Einrasten springt der Klang im Rhythmus von Quelle zu Quelle. Jede Quelle kann zusätzlich eine Wellenfolge spielen.
- **Klangkarte im Editor:** Alle klingenden Noten wandern sichtbar über die Karte, daneben die Obertöne als Landschaft. Quellen lassen sich ziehen, eine freie Stelle gedrückt halten spielt genau dort.
- **Vollständige Modulation:** drei LFOs, zwei freie Hüllkurven, Schritte, acht Makros, 24 Matrix-Plätze (auch Ort und Nähe zu einer Quelle steuern), XY-Pad mit Morph, dazu Filter, Drive, Chorus, Delay und Hall.
- **64 Werksklänge** in acht Gruppen: Flächen, Reisen, Stimmen, Glas und Glocken, Bass, Melodie, Rhythmus, Fremdes.
- **Neues Beispielprojekt „Wanderkarte“:** Acht von zehn Spuren spielen AF Vector, eine Automation schiebt die Fläche quer über die Karte.

## AF Materia: neuer Synthesizer aus schwingenden Körpern

- **Neues Instrument „AF Materia“:** Statt Oszillatoren schwingen zwei Körper. Du wählst ihre Form (Saite, Stab, Fell, Platte, Röhre, Glas, Glocke oder Fremdkörper) und ihr Material stufenlos von Gummi über Holz, Stein und Glas bis Stahl, schlägst sie an oder streichst sie mit Bogen, Atem, Rauschen oder Funken.
- **Zwei Körper wirken aufeinander:** nebeneinander, in Reihe (A treibt B) oder in Wechselwirkung, bei der die Energie hin und her wandert.
- **Bühne im Editor:** Beide Körper sind zu sehen, wie sie gerade schwingen, berechnet aus dem echten Klang. Ein Klick auf einen Körper schlägt ihn genau dort an.
- **Vollständige Modulation:** drei LFOs, zwei freie Hüllkurven, Schritte, acht Makros, 24 Matrix-Plätze, XY-Pad mit Morph, dazu Filter, Drive, Chorus, Delay, Hall und mitschwingende Saiten. „Variation“ leitet mit einem Klick einen verwandten Klang ab.
- **64 Werksklänge** in acht Gruppen: Zupfen, Schlagen, Streichen und Atem, Glocken und Metall, Bass, Flächen, Bewegung, Fremdartiges. Eigene Klänge lassen sich speichern, die Schnellregler automatisieren.
- **Neues Beispielprojekt „Aggregatzustände“:** Zehn von zwölf Spuren spielen AF Materia, eine Automation führt die Zupffigur von Gummi bis Stahl.

## Visualizer: Neon-Racer

- **Neuer Stil „Neon-Racer“:** Ein futuristischer Sportwagen aus Neonlinien rast nachts durch die Stadt, und die Musik kommt ihm entgegen. Jede Note liegt als Licht auf der Straße und zerspringt genau auf ihrem Ton am Bug, jeder Bassschlag ist ein Neontor, durch das er schießt. In den Hochhäusern leuchten so viele Stockwerke, wie ihr Frequenzbereich laut ist, Klangbänder laufen über den Leitplanken. Der Wagen spiegelt sich auf der nassen Straße, die Rücklichter leuchten mit dem Bass.

## Visualizer: Neon-Blaster

- **Neuer Stil „Neon-Blaster“:** Ein Ghettoblaster der 80er, nur aus gebogenen Neonröhren in grellem Gelb, Grün und Rot, schwebt im Raum und pulsiert mit dem Bass. Die Membranen stoßen beim Schlag nach vorn, die Skala zeigt das Spektrum, die Kassette läuft, Regler und Pegel bewegen sich zur Musik. Aus den Boxen kommen Schallringe, Schleier und Funken, jede Note springt als kleine Neonform heraus.

## Visualizer: Androidin

- **Neuer Stil „Androidin“:** Der fotorealistische Kopf einer Roboterfrau mit Kopfhörern. Sie hört still und mit geschlossenen Augen zu, der Klang liegt in der Luft: Sechs Schleier aus Licht, je Frequenzbereich einer, wandern vom Kopfhörer durch den Raum, Bassschläge werfen Druckwellen, jede Note leuchtet auf und zerstäubt. Der Ring am Kopfhörer zeigt das Spektrum, und das Licht auf ihrem Gesicht folgt der Musik in den Farben der Farbwelt.

## Visualizer: acht sachliche Stile, acht Farbwelten

- **Acht neue Stile nur aus Linien, Kurven und Flächen,** die die Musik steuert, alle mit Spiegelung: Spektrum, Wellenband, Ringspektrum, Säulenfeld, Klangkurve, Akkordkreis, Klangkugel und Stimmenlinien.
- **Acht neue Farbwelten:** Schwarz-Weiß, Arktis, Kupfer, Lavendel, Smaragd, Mitternacht und Bernstein, Bordeaux und Pastell. Sie gelten für alle 31 Stile.

## Visualizer: ruhigere Blitze

- „Hardrock“: Bei Snare-Wirbeln blitzt nur noch der erste Schlag, statt dass sich viele Blitze zu einem Flackern überlagern.

## Tippen in Textfeldern

- Behoben: In Textfeldern fehlten Buchstaben, die auch Tastenkürzel sind (M, R, C, Q, auch groß geschrieben). Das betraf alle Textfelder im Hauptfenster und in den eigenen Fenstern von Mixer und Visualizer.

## Visualizer: Flackern im Verlauf

- Behoben: In einzelnen Bildern fehlte der jüngste Klang. Klanggebirge, Schallplatte, CD und Strichmännchen konnten dadurch kurz zucken, vor allem im Video.

## Visualizer: CD

- **Neuer Stil „CD“:** Eine schillernde Scheibe schwebt über Wasser und spiegelt sich darin. Tore aus Licht tragen das Spektrum heran, jeder Bassschlag wirft Ringe ins Wasser. Die Noten liegen als Spuren auf der CD, der Laser liest sie genau auf ihrem Ton. Alle acht Takte dreht sie sich zwischen Regenbogen und bedruckter Seite mit dem Songtitel.

## Visualizer: Strichmännchen

- **Neuer Stil „Strichmännchen“:** Drei Figuren tanzen unter der Discokugel auf einer leuchtenden Tanzfläche, jeder Schritt sitzt auf dem Schlag. Zehn Tänze, von der Luftgitarre bis zur Drehung, wechseln alle zwei Takte: mal jeder für sich, mal alle gemeinsam. Laute Musik macht die Schritte größer, die Mitten bewegen den Mund.

## Visualizer: Reiter und anpassbare Breite

- Der Einstellbereich rechts hat jetzt die Reiter **Stil**, **Texte** und **Video**. Vollbild ist ein Symbol daneben.
- **Breite ziehen:** Der Trenner macht den Bereich breiter oder schmaler, breite Bereiche ordnen Felder und Farbwelten in mehr Spalten. Die Breite wird gemerkt und gilt auch im eigenen Fenster. Doppelklick stellt die übliche wieder her.
- **Video:** Als Bereich lassen sich der ganze Song, die Schleife oder ein Abschnitt wählen; das Ausblenden am Ende ist abschaltbar. „Projekt → Als Video exportieren …“ führt zu diesem Reiter.

## Visualizer: Video und Texteinblendung

- **Als Video exportieren:** speichert den Song als MP4 in Full HD (1920 × 1080, H.264 und AAC), mit dem gewählten Stil und dem Ton wie beim Audioexport. 30 oder 60 Bilder je Sekunde. Die Statusleiste zeigt Fortschritt und Restzeit, weiterarbeiten und abbrechen geht jederzeit. Zu finden im Visualizer und im Menü „Projekt“.
- **Text einblenden:** Titel, Interpret, Album und eine freie Zeile, mit sechs Animationen, sechs Schriften, drei Lagen und den Farben der Farbwelt. Am Anfang, am Anfang und Ende oder die ganze Zeit. Vorschau, Vollbild und Video zeigen dasselbe; jede Änderung führt den Text gleich vor.
- Den Film schreibt Windows selbst, auf der Grafikkarte, wenn sie es kann. Fehlt der Encoder (N-Editionen ohne „Media Feature Pack“), springt ein installiertes ffmpeg ein.
- Ein Abbruch oder Fehler lässt eine schon vorhandene Datei unberührt.
- Neue Schriften (SIL OFL): Inter, Playfair Display (als „AF Elegant“), Monoton, Press Start 2P, Caveat.

## Visualizer: 21 Stile

- **Achtzehn neue Stile:** Techno (Laserhalle), Rock (Verstärkerwand und Gitarrenhals), Hardrock (Feuer und Blitz), Industrial (Maschinenhalle), Klanggarten, Tiefsee, Kaleidoskop, Tinte und Papier, Umlaufbahnen, Nordlicht, Papiertheater, Schallplatte, Pixel-Held, Murmelbahn, Kirchenfenster, Feuerwerk und Klanggebirge.
- **Kassette:** Eine Compact Cassette schwebt räumlich über spiegelndem Boden, mit Neonkanten und Lichtreflexen. Die Noten laufen auf dem Tonband um sie herum, die Wickel wandern mit der Songposition, alle acht Takte dreht sie auf die andere Seite.
- Alle folgen den echten Noten und Schlägen des Songs, lassen sich in jeder Farbwelt zeigen und verzichten auf vollflächiges Blitzen.
- Das Mausrad blättert durch die Reihe der Stile.

## Visualizer, erste Etappe

- **Neuer Reiter „Visualizer“** ganz rechts (Strg+8): zeigt die gerade gespielte Musik als bewegtes Bild im Format 16:9.
- **Drei Stile:** „Neon-Klaviatur“ (Noten fliegen als Neonpunkte heran und bringen ihre Taste zum Leuchten), „Neonstadt“ und „Schriftplakat“ mit dem Songtitel. Dazu sechs Farbwelten und die Stärke der Reaktion. Die Wahl wird mit dem Song gespeichert.
- Die Bilder folgen den echten Noten der Spuren: Swing, Wirbel, Stumm und Solo wie bei der Wiedergabe. Songs nur aus Aufnahmen bewegen Spektrum und Schläge; die Tasten der Klaviatur bleiben dort dunkel.
- **Eigenes Fenster** wie beim Mixer (Strg+Umschalt+8), auch beide zugleich, und **Vollbild** (Doppelklick auf das Bild).
- Gezeichnet wird in einem eigenen Thread mit niedrigem Vorrang über die Grafikkarte. Ohne brauchbaren Treiber zeichnet der Prozessor kleiner und mit Pausen, damit die Musik Vorrang hat. Unsichtbar rechnet der Visualizer nicht.
- Neue Bibliothek: SkiaSharp (MIT). Neue Schrift: Anton (SIL OFL).

## Anspielen im Browser, große VST3-Dateien (WaveShell)

- **Anspielen im Browser:** Die Stop-Taste bleibt, solange das Instrument oder der Loop spielt. Vorher sprang sie oft sofort auf Play zurück. Nach drei Durchläufen endet das Anspielen von selbst; ein Instrument wiederholt dafür sein Motiv im Takt.
- Behoben: Wer sehr schnell stoppte, hörte den Klang trotzdem noch beginnen.
- **Dateien mit vielen Plugins (z. B. WaveShell von Waves):** Für die ganze Datei gab es bisher 30 Sekunden, danach war alles Gefundene verloren. Jetzt gibt es nur noch eine Grenze je Schritt: 5 Minuten für das Öffnen der Datei, 2 Minuten je Plugin. Die Anzeige zählt mit („WaveShell….vst3 37/412“).
- Stürzt ein Plugin beim Prüfen ab oder antwortet es nicht, fehlt nur dieses eine; die Prüfung geht mit dem nächsten weiter. Die Liste der Probleme nennt es.
- Fertig geprüfte Dateien stehen sofort im Browser, auch wenn eine große Datei noch läuft. Nach einem Abbruch macht die nächste Suche dort weiter.
- **Laden eines Plugins:** bis zu 10 Minuten statt 20 Sekunden, AF.MIXER bleibt dabei bedienbar. Ein Plugin, das noch lädt, lässt sich sofort entfernen. Auch die eigene Oberfläche und der erste Block danach bekommen mehr Zeit.

## Hinweis auf neue Versionen

- **Update-Hinweis:** AF.MIXER sieht beim Start auf GitHub nach, ob es eine neuere Version gibt. Dann erscheint in der Titelzeile „Update …“, und eine Karte zeigt die Änderungen und lädt das Setup im Browser. Sie öffnet sich nur einmal je Version von selbst.
- „Hilfe → Nach Updates suchen …“ sucht jederzeit. Ohne Internet bleibt der Start still.
- Abschalten lässt es sich in der Karte und in den Einstellungen. Es werden keine Daten über den Anwender mitgeschickt.

## Clip im Editor abspielen, neue Werkzeugleiste im Audio-Editor

- **Clip abspielen:** Piano-Roll, Drum-Editor und Audio-Editor haben links in der Werkzeugleiste „Clip abspielen / anhalten“ und „Clip wiederholen“. Der Clip spielt von vorn mit Klang und Effekten seiner Spur, während der Song steht. Position und Schleife des Songs bleiben unverändert.
- Änderungen an Noten und Audio sind sofort zu hören, ohne dass der Clip neu beginnt. Die Abspiellinie läuft im Editor mit.
- Startet der Song, hört der Clip auf. Umgekehrt hält „Clip abspielen“ den Song an.
- **Audio-Editor:** Statt breiter Textknöpfe gibt es gleich große Symbolknöpfe mit Tooltip. „Bereich als Schleife“ steht jetzt in der Bedienkarte.
- In Piano-Roll und Drum-Editor ersetzt „Clip wiederholen“ den Knopf für die Schleife des Songs. Die Song-Schleife bleibt im Transport und im Lineal.

## Bedienkarten in Piano-Roll, Drum-Editor und Audio-Editor

- **Bedienkarte statt Textmenü:** Ein Klick auf etwas Ausgewähltes oder ein kurzer Rechtsklick öffnet eine Karte mit Knöpfen, Schiebereglern und Befehlen. Sie bleibt beim Einstellen offen, Esc oder ein Klick daneben schließt sie. Jede Bewegung eines Reglers ist ein Rückgängig-Schritt.
  - **Noten:** Anschlag, Wahrscheinlichkeit, Tonhöhe, Länge, Wirbel; dazu Legato, Längen ans Raster, Überlappungen entfernen, Teilen, Zusammenfügen (Strg+J), Akkorde anschlagen, auf die Tonart ziehen, rückwärts. Sind mehrere Noten gewählt, bewegen sich alle zusammen und behalten ihre Unterschiede.
  - **Schläge:** Lautstärke, Wahrscheinlichkeit, Verschiebung, Panorama, Wirbel; dazu ein leiser Schlag davor.
  - **Audio-Bereich:** Pegel, Tonhöhe, Ein- und Ausblenden nur für die markierte Stelle; dazu rückwärts, normalisieren, an den Grenzen teilen, auf neue Spur kopieren, entfernen und aufrücken. Ohne Markierung gilt die Karte dem ganzen Clip.
- **Rechtsklick:** Ziehen mit der rechten Taste löscht Noten und Schläge, ein ganzer Zug ist ein Rückgängig-Schritt. Wer das alte Verhalten möchte, schaltet in den Einstellungen „Rechtsklick löscht sofort“ ein.
- **Kopieren, Ausschneiden, Einfügen** mit Strg+C, Strg+X und Strg+V: jetzt auch für Noten (auch in andere Clips und Spuren), für Audio-Bereiche und für den gewählten Clip im Arrangement.
- **Mehr Platz für Noten:** Die Werkzeugleiste der Piano-Roll ist einzeilig, Selteneres steht in den Menüs „Bearbeiten“ und „Ansicht“. Im niedrigen Dock blenden sich Song-Übersicht und Akkordspur aus; vorher waren dort in der Experten-Ansicht gar keine Noten zu sehen.
- Stumme Noten sind in der Piano-Roll blasser.
- „Bereich herausschneiden“ ist ein einziger Rückgängig-Schritt (vorher bis zu drei).
- Behoben: Nach dem Teilen eines Audio-Clips spielte der hintere Teil falsch, wenn der Clip Warp-Marker hatte, aus mehreren Takes zusammengesetzt war oder rückwärts lief.

## Audio-Editor und Piano-Roll: zwei Fehler behoben

- **Entf im Audio-Editor** wirkt auf das, was zu sehen ist: Es entfernt den markierten Bereich der Aufnahme. Vorher konnte es ausgewählte Noten des zuletzt geöffneten Noten-Clips löschen, obwohl dieser gar nicht zu sehen war. Auch Strg+A, Strg+D, Quantisieren und Transponieren lassen diesen Clip jetzt in Ruhe.
- **Schere:** Beide Hälften einer geteilten Note behalten Wahrscheinlichkeit, Panorama, Wirbel, Stummschaltung und Klangwerte.

## Vocoder

- **Synthesizer sprechen:** AF Poly und AF Mono haben ein Modul „Vocoder“ zwischen Klang und Ausgang, AF.Rack die Module „Stimme“ und „Vocoder“. 8 bis 40 Bänder, Formant, S-Laute, Klarheit, Breite, Einfrieren, drei Filterarten, drei Bandfolgen.
- **Vocoder als Effekt** für jede Spur, jeden Bus und den Master, mit sieben Presets und Live-Bild der Bänder.
- **Vier Stimmen zur Wahl:** ein Satz (zehn mitgelieferte, alle auf Englisch, oder selbst getippt und von Windows gesprochen), eine andere Spur, das **Mikrofon** oder eine Audiodatei. Das Mikrofon funktioniert in allen Varianten. „Auf eine Spur aufnehmen“ legt dafür gleich eine Spur an, damit die Stimme im Projekt und im Export bleibt.
- **AF Mono singt mit:** Die Tonhöhe folgt der Stimme und rastet auf der Tonart des Projekts ein, oder die gespielte Note übernimmt nur Vibrato und Schleifer.
- **Stimme als Modulation:** Pegel, S-Laute und Tonhöhe bewegen beliebige Regler, auch ohne Vocoder.
- 30 neue Klänge: 12 in AF Poly, 10 in AF Mono, 8 in AF.Rack.
- **Neuer Demo-Song „Stromkreis“** (d-Moll, 112 BPM): Elektropop, in dem AF Mono, AF Poly und AF.Rack sprechen und das Schlagzeug durch den Effekt eine Fläche formt.
- Neuer Hilfe-Artikel „Vocoder“.
- Das Routing zeigt, welche Spur durch welchen Vocoder spricht.
- Behoben: War die Plugin-Suche beim Start schneller fertig als das Projekt, brach sie ab und übernahm ihre Ergebnisse nicht.
- Nach einer Änderung am Projektaufbau bleibt im Instrumentfenster das gewählte Modul offen.

## Sechs neue Demo-Songs: Techno und Country

- **Techno:** „Schwerkraft“, „Sog“ und „Alarmstufe“ mit fast einer Minute Build-up, sparsamen Drops und einem Takt Stille davor. „Sog“ täuscht den Drop einmal an, in „Alarmstufe“ wird die Kick selbst zum Build-up.
- **Country:** „Sonntag auf der Veranda“, „Nachtzug“ und „Letzte Runde“ mit Klavier, Orgel und Fiddle. Die Akkorde verlassen die Tonart, etwa mit dem Refrain von „Letzte Runde“ eine kleine Terz höher.
- **„Spätvorstellung“:** Das durchlaufende Ride ist weg. Das Hi-Hat-Pedal trägt den Swing auf 2 und 4 und steht deutlich weiter vorn.
- Alle Demo-Songs nutzen im AF GMSynth die mitgelieferte Klangbank. Vorher spielten Streicher, Fiddle und Kontrabass unter Windows mit dem einfacheren Klangsatz des Systems.
- Behoben: Mit der mitgelieferten Klangbank blieb AF.MIXER beim Laden von Cello, Streichern und Okarina stehen, weil der Ogg-Vorbis-Dekoder in eine Endlosschleife lief.

## Zwei neue Demo-Songs: Klassik mit Elektronik

- **„Uhrwerk“** (d-Moll, 120 BPM): Klavier, Pizzicato und Violine laufen wie ein barockes Räderwerk, in der Mitte übernehmen Breakbeat, Synth-Bass und Arpeggio.
- **„Nachtgarten“** (Es-Dur, 72 BPM): romantisches Klavierstück mit Streichern, die ein Tremolo im Takt zerhackt; danach kommen Beat, tiefer Bass und Glocken dazu.

## Demo-Songs neu produziert

- Alle 17 Demo-Songs nutzen jetzt die eingebauten Effekte: Jede Spur hat eine eigene Kette, Hall und Echo passen zum Stil, und auf der Summe arbeiten Equalizer, Mehrband-Kompressor, Band-Sättigung und Limiter. Die Noten sind unverändert.
- **Automation zeigt, was damit geht:** Build-up vor dem Refrain, Echo-Würfe am Ende einer Phrase, Filter, die sich zum Refrain öffnen, ein Chopper im Breakdown von „Nachtfahrt“, ein Radio-Intro in „Regentag“.
- Der Klang ist voller: Die Bässe haben Obertöne und sind auch auf kleinen Boxen zu hören, die Höhen sind offener, die Refrains heben sich deutlicher ab. Die Songs liegen zwischen −15 und −12,6 LUFS (vorher −17 bis −14).

## Synth-Riffs

- Neue Loop-Kategorie **„Synth-Riffs“** mit 20 eigenen Riffs im Stil der Achtziger und Neunziger: Synth-Brass-Fanfaren, Synthpop, New Wave, Italo, House-Klavier, Trance, Funk-Clavinet, Acid, City-Pop und mehr. Jeder Riff bringt einen passenden Klang mit und folgt Tempo und Tonart des Projekts, in Dur und in Moll.
- Behoben: Zehn mitgelieferte Loops („Disco-Clav“, „Alberti-Figuren“, „Harfen-Glissando“, „Hard-Rock-Riff“ u. a.) spielten eine Quinte neben der Tonart des Projekts. Der Zwischenspeicher rechnet die Loops dafür einmal neu.

## Clips über die Zwischenablage

- Das Kontextmenü der Clips im Arrangement hat jetzt **Ausschneiden** und **Kopieren**, das Menü einer leeren Stelle **Einfügen**. So lassen sich Loops an eine andere Stelle oder auf eine andere Spur bringen, auch mehrmals hintereinander.
- Eingefügt wird an der angeklickten Stelle am Raster, direkt hinter einem Clip schließt der eingefügte bündig an. Audio-Clips passen nur auf Audiospuren, Noten-Clips nur auf Instrumentenspuren; sonst ist „Einfügen“ grau.
- Audiospuren zeigen damit auch auf einer leeren Stelle ein Kontextmenü.

## Menüs mit Acryl

- Unter **Windows 11** zeigen alle Kontextmenüs, das Hauptmenü, ihre Untermenüs und die aufgeklappten Auswahllisten den **Acryl-Effekt** des Systems: Der Hintergrund scheint weichgezeichnet durch, Ecken und Rand zeichnet Windows. Im hellen wie im dunklen Design.
- Menüs und Listen bleiben deckend unter Windows 10, bei hohem Kontrast und wenn „Transparenzeffekte“ in den Windows-Einstellungen ausgeschaltet sind.
- Behoben: War die Plugin-Suche beim Start sofort fertig, brach das Auffrischen der Menüs mit einem Fehler im Diagnoseprotokoll ab.
- Behoben: Auf der Karte „MIDI-Effekte“ war der Regler „Bereich“ rechts abgeschnitten.

## Symbole im Effektmenü

- „Effekt hinzufügen“ zeigt vor jedem Effekt ein **Symbol**, das sagt, was er tut: Pfeile, die zusammendrücken (Kompressor), ein Pfeil unter einer Decke (Limiter), ein Blitz (Distortion), eine Stimmgabel (Stimmgerät). Der Eintrag „Plugins“ trägt einen Stecker.
- 13 der vorhandenen Symbole sind neu gezeichnet, weil sie sich klein kaum unterschieden. Zugeklappte Effektkarten zeigen dieselben Symbole.

## Neuer Sequenzer: AF Rondo

- **AF Rondo** ist ein Ring-Sequenzer als eigene Clip-Art. Rechtsklick auf eine Instrumentenspur → „Neuer Rondo-Clip“, oder Strg+Umschalt+O. Ein passendes Startmuster spielt sofort.
- **Ringe:** Rhythmus, Tonhöhe, Stärke, Länge und Bewegung haben je eine eigene Schrittzahl (1 bis 64), Schrittlänge und Laufrichtung. Auf Schlagzeug-Spuren ist jeder Ring ein Klang, bis zu acht.
- **Bühne:** Schritte lassen sich beim Spielen direkt ziehen. Eine Leuchtlinie verbindet die Werte, die gerade zusammentreffen. „Abwickeln“ rollt die Ringe zu Zeilen auf.
- **Vier große Regler:** Dichte, Umfang, Überraschung und Schwung, auch per Automation und LFO.
- **Akkorde:** Die Töne folgen den Akkorden der anderen Spuren oder einer eigenen Folge. Ändert sich Akkord oder Tonart, bleibt die Form der Melodie.
- **Regeln als Sätze:** zum Beispiel „Wenn mitspielt: Kick → Platz machen“ oder „Jeden 4. Durchlauf am Ende → ein Wirbel“. Regeln hören auch auf andere Spuren.
- **Variationen und Stammbaum:** sechs Vorschläge von ähnlich bis wild, übernommen am Taktanfang. Jeder frühere Stand bleibt erreichbar; „Halten“ schützt einen Ring.
- **Vorschau** der nächsten Takte samt Zufall und Regeln. Derselbe Clip klingt bei jeder Wiedergabe und im Export gleich.
- **Letzte 4 Takte einfangen** legt das Gehörte als Noten-Clip in die Spur. „In Noten umwandeln“ macht den ganzen Clip zu normalen Noten.
- **Bewegung:** Ein Ring führt einen Klangregler des Instruments; den Griff einfach auf den Regler ziehen.
- **Mit Tasten spielen:** Gehaltene Tasten bestimmen die Töne, das Muster den Rhythmus.
- Rondo-Clips funktionieren im Arrangement, im Clip-Launcher, beim Teilen und Kürzen, beim MIDI- und Audio-Export. 21 Werksmuster, neues Beispielprojekt „Umlaufbahnen“.
- Rechtsklick auf eine leere Stelle einer Instrumentenspur öffnet jetzt ein Menü (Rondo-Clip, leerer Clip).
- Das Beispielprojekt „Umlaufbahnen“ zeigt die Namen der Rondo-Clips jetzt in der eingestellten Sprache.

## AF GMSynth: Schieberegler folgen dem Klang

- Nach einem Klangwechsel im geöffneten Fenster zeigten Hall, Chorus, Helligkeit, Einschwingen, Ausklang und Lautstärke noch den vorherigen Klang. Sie zeigen und stellen jetzt immer den aktuellen.

## Zwei langsame Balladen und eine neue Mischung für die Beispielprojekte

- **Winterlicht** (Klavierballade, D-Dur, 66 BPM) und **Briefe um Mitternacht** (Walzer im 3/4-Takt, a-Moll, 76 BPM), eigene Kompositionen unter Projekt → Beispielprojekte.
- Neue Mischung in zwölf Beispielen und im Demo-Projekt: Der Kick war oft fast so laut wie die ganze übrige Musik. Kick und Schlagzeug liegen jetzt etwa 6 bis 10 dB darunter, Flächen und Streicher haben mehr Raum.
- Im Demo-Projekt spielt AF Mono jetzt den Bass, die Melodie kommt in Akkorden aus AF Poly.

## Beispielprojekte: Melodien runder und harmonischer

- Die Leads drängten sich in den Vordergrund und klangen schrill. Sie spielen jetzt in mittlerer Lage (hohe Abschnitte eine Oktave tiefer), in Akkorden statt einzelner Töne, ohne oder mit sehr kurzem Gleiten und mit weicherem Filter. Betroffen: Morgenlicht, Groove-Küche, Neonherz, Kalte Fenster, Neonküste, Drehmoment, Glasfassade, Sperrstunde, Maschinenhalle und das Demo-Projekt; Vibraphon und Schlägel in Spätvorstellung und Regentag sind weicher.
- **AF Poly:** Die fünf Werksklänge mit Sync lagen 7 Cent zu hoch, weil Oszillator 2 mit Sync die Tonhöhe vorgibt und verstimmt war. Sie stimmen jetzt.

## Neues Beispielprojekt „Zugvögel“ mit AF Schwarm

- Vierzehntes Beispiel: „Zugvögel – Filmmusik“ (eigene Komposition, e-Moll, 104 BPM, 1:44 min), zu öffnen über Projekt → Beispielprojekte oder die Startseite.
- Fünf Spuren spielen AF Schwarm (Fläche, Streicher in Sechzehnteln, Chor, Blech, Melodie), dazu Klavier, Bass und große Trommeln.
- Die Automation des Reglers „Stimmen“ lässt den Schwarm von 3 auf 64 Stimmen wachsen und am Schluss wieder schrumpfen; vor jedem Refrain zieht „Spannung“ den Chor auseinander, auf der Eins landen alle auf dem Akkord.

## Neues Instrument: AF Schwarm

- **AF Schwarm** ist ein Schwarm aus bis zu 64 Stimmen in drei Schichten (Tief, Mitte, Hoch). Ein Akkord ist kein Anschlag, sondern ein Ziel: Jede Stimme fliegt auf ihrem eigenen Weg zum nächsten Akkordton. Ab einem Schlag Flugzeit landet der Schwarm beim Abspielen genau auf dem Schlag, auf Wunsch mit einem tiefen Einschlag.
- **Bühne:** Jeder Lichtpunkt ist eine klingende Stimme: Höhe = Tonhöhe, links und rechts = Stereoposition, Größe = Pegel. Mit gedrückter Maustaste ziehst du den ganzen Schwarm; losgelassen fliegt er zurück zum Akkord.
- Schein und Schweife der Bühne sehen bei jeder Bildrate gleich aus: heller Kern, farbiger Schein, ein Schweif entlang des Flugwegs. Die äußeren Stimmen stapeln sich nicht mehr am Rand.
- **Sechs Hauptregler:** Spannung (vom reinen Akkord zum Chaos), Größe, Licht, Puls (von der Fläche zum Rhythmus aus Achteln, Muster und Arpeggio), Druck und Stimmen. Diese und alle übrigen Drehregler, auch Flugzeit und Magnet, sind automatisierbar und mit LFO belegbar. Das Modulationsrad erhöht die Spannung, Aftertouch macht heller.
- **Stimmen** bestimmt, wie viele Stimmen klingen: 3 (je eine tief, mittel und hoch) bis 64. Schon drei Stimmen ergeben einen vollständigen Dreiklang, die Lautstärke bleibt etwa gleich, und beim Drehen blenden Stimmen weich ein und aus. Bisherige Klänge spielen weiter mit 64 Stimmen.
- **Melodien:** Eine einzelne Taste bündelt alle Stimmen auf einen Ton. Die **Akkordhilfe** macht aus jeder Taste einen Akkord.
- Je Schicht zehn Klangquellen: Synth, Streicher, Chor, Blech, Orgel, Glas, Puls, Glocken, Metall, Sync. Jede Stimme wandert dabei durch acht verwandte Wellen.
- 37 Werksklänge in sechs Gruppen, drei Klangbeispiele (Reise, Akkorde, Melodie), eigene Klänge unter Presets\Schwarm. AF Schwarm steht auch auf dem Spielplatz bereit.

## Audio-Editor: zusammengesetzte Takes werden richtig untersucht

- Bei einem Clip aus mehreren Takes (Ebene „Takes“) untersuchten **Timing**, **Tonhöhe** und **Spektrum** nur den aktiven Take. In den Bereichen der anderen Takes zog „Quantisieren“ deshalb an falschen Stellen, und Töne und Reparaturen landeten im falschen Take. Jetzt zählt die Aufnahme, die wirklich erklingt; jede Korrektur geht an den Take, der dort spielt.

## Aufnahme direkt nach einem Sprung beginnt an der richtigen Stelle

- Wer mit eingeschaltetem Vorlauf an eine andere Stelle sprang (z. B. an den Anfang) und sofort aufnahm, bekam den Clip an der alten Stelle, und auch die Wiedergabe startete dort. Jetzt zählt immer das Ziel des Sprungs.

## Loop-Aufnahme: kein leerer letzter Take mehr

- Wer eine Audio-Aufnahme in der Schleife kurz nach dem Schleifenanfang stoppte, bekam einen fast leeren letzten Take, der auch noch spielte: Der Clip war still. Angefangene Durchgänge unter einer halben Sekunde fallen jetzt weg; es spielt der letzte Take, der mindestens halb so lang ist wie der längste.

## Auswahlfelder und Portamento: Texte statt Platzhalter

- Zugeklappte Auswahlfelder zeigen jetzt den Namen der Auswahl. Im Master-Assistenten (Schritt 4: Ziel und Charakter) stand dort bisher der interne Datensatz („MasterTargetChoice { Key = …“).
- AF GMSynth: Portamento zeigt in Stellung 0 „Aus“ statt „[Common_Off]“.

## Ausgelagerter Mixer: Geräte-Kette und Automation im Mixer-Fenster

- Steht der Mixer im eigenen Fenster, liegen unter ihm die Reiter **Geräte-Kette** und **Automation**. Beide folgen dem gewählten Kanal: Spur, Bus oder Master. „Kette speichern“ steht rechts daneben.
- Unter dem Arrangement erscheint dann nur noch der **Editor des gewählten Clips** (Piano-Roll, Drum- oder Audio-Editor). Ohne gewählten Clip ist der Bereich ausgeblendet, das Arrangement bekommt die ganze Höhe. Das gilt in jeder Stufe, auch statt des einfachen Mix im Einstieg.
- Befehle und Tastenkürzel für Mixer, Geräte-Kette und Automation (Details) sowie „Automation zeigen“ an einem Regler holen das Mixer-Fenster mit dem passenden Reiter nach vorn. Nach dem Andocken sind die Reiter unter dem Arrangement wieder da.

## Mixer in eigenem Fenster

- Der **Mixer** lässt sich über das Symbol im Knopf „Mixer“ (Ansichtsleiste) in ein **eigenes Fenster** lösen, z. B. auf einen zweiten Bildschirm. Es zeigt Mixer, Mix-Check und darunter die Geräte-Kette; das Hauptfenster wechselt ins Arrangement. Auch über Ansicht → „Mixer in eigenem Fenster“ (Strg+Umschalt+2).
- Ausgelagert holt „Mixer“ das Fenster nach vorn, das Symbol daneben dockt es wieder an; Schließen des Fensters dockt ebenfalls an. Lage, Größe und Zustand werden gemerkt, das Fenster erscheint beim nächsten Start wieder.
- Leertaste, Computer-Tastatur und Tastenkürzel wirken auch im Mixer-Fenster – außer denen, die Clips und Noten im Hauptfenster ändern (z. B. Entf). Dialoge erscheinen über dem Fenster, aus dem sie geöffnet wurden.

## Vorausberechnung standardmäßig an

- Frisch installiert ist die **Vorausberechnung** (automatisches Einfrieren ruhender Spuren, ❄ im Spurkopf) jetzt eingeschaltet. Vorhandene Einstellungen bleiben, wie sie sind; ausschalten geht unter Einstellungen → Erweitert.

## Sample-Bibliothek: Klänge aus der VCSL laden

- Neue **Sample-Bibliothek**: Pakete der Versilian Community Sample Library (VCSL, CC0) lassen sich in der Ersteinrichtung (neuer Schritt „Klänge laden“) oder unter **Einstellungen › Sample-Bibliothek** laden, abbrechen und wieder entfernen. Geladen wird im Hintergrund von einem festen Stand des GitHub-Repositorys, vier Dateien gleichzeitig, jede gegen ihre Git-Prüfsumme geprüft; abgebrochene Ladevorgänge setzen fort.
- Fünf Pakete (zusammen etwa 2,2 GB): **Klaviere & Tasten** (Klavier, Flügel, Cembalo, TX81Z FM-Piano und Clavisynth), **Schlagzeug & Percussion** (Kits „Akustik-Kit (VCSL)“ und „Weltpercussion (VCSL)“ für AF Pads), **Mallets & Glocken** (Vibraphon weich/hart, Marimba, Xylophon, Glockenspiel, Röhrenglocken, Handglocken, Kalimba, Weingläser), **Orchester & Welt** (Konzert- und Volksharfe, Tenorsaxophon, Altblockflöte, Pfeifenorgel, Mundharmonika, Okarina, Đàn tranh, Strumstick) und **Konzertflügel (Steinway B)**.
- Geladene Klänge erscheinen sofort im Klang-Browser und in den Klangmenüs (AF Sampler: VCSL Keys, VCSL Mallets, VCSL Orchestral & World; AF Pads: VCSL Acoustic) – 24 Sampler-Klänge mit Anschlagsstufen und Round-Robin, auf −20 LUFS abgeglichen. Die Zuordnung der Töne ist je Instrument mit einer Tonhöhenerkennung geprüft (die meisten VCSL-Dateien zählen C3 = MIDI 60).
- Projekte speichern die Samples als Bibliothekspfad („afmixer-library:vcsl/…“) und klingen so auf jedem Rechner gleich, auf dem das Paket geladen ist.

## AF.Rack: Compressor

- Neues Modul **Compressor** (18 HP, Gruppe Effekte): Stereo-Kompressor nach dem Feed-Forward-Prinzip mit Seitenkette.
- Regler: **Ratio** von Aus über 4:1 und 8:1 bis Limit und weiter in die Überkompression (−1/4 … −1/1: laute Anschläge werden leiser als ihr Ausklang), **Schwelle** −30 bis +17 dBV, **Gain** Aus bis +20 dB, **Attack** 1–500 ms, **Release** 5 ms – 3,5 s, **SC-Filter** 10 Hz – 9 kHz mit Umschalter TP/HP (6 dB/Okt), Schalter **Warm** (röhrenartige weiche Sättigung) und **Bypass**; weiches Knie von 4 dB.
- Eingänge SC In (externe Seitenkette, sonst die Summe aus L und R), Gain, Atk, Rel, Cutoff (CV; Zeiten und Cutoff 1 V = Faktor 2), L und R (R folgt L, wenn frei); Ausgänge Env (Pegelreduktion, 0,5 V je dB), L und R.
- Mit Gain auf Aus ist das Modul stumm; die Gain-CV öffnet es dann wie einen Stereo-VCA (10 V = 0 dB).
- LCD mit Kennlinie, Schwelle, aktuellem Pegel als Punkt und Balken der Pegelreduktion („GR −4,2 dB“).

## AF.Rack: Techno-Presets mit dem Matrix-Sequenzer

- Neue Kategorie **AF.Rack · Techno** mit fünf Werks-Patches im Stil von Techno und Hardtrance der frühen bis Mitte der 90er, alle mit dem Matrix-Sequenzer (Betrieb Taste, Sechzehntel) und auf −20 LUFS abgeglichen:
  - **Acid-Matrix:** quietschende Acid-Linie über vier Takte (Kette A–D), resonantes Ladder-Filter mit langsamem LFO, kurzes punktiertes Echo.
  - **Trance-Akkordfolge:** Sechzehntel-Arpeggios über Am – F – C – G (Kette A–D), zwei verstimmte Sägezähne, punktiertes Achtel-Echo.
  - **Rave-Hoover:** zwei verstimmte Pulswellen mit schneller PWM und Tonhöhen-Einbruch je Schlag; die Oktave der Taste wählt den Rhythmus (Reihen-Modus Taste).
  - **Rollender Bass:** Hardtrance-Bass, der den Schlag für die Bassdrum frei lässt; Varianten per Oktave (schlicht, Oktavsprünge, Quinte, nur Offbeats).
  - **Dub-Akkorde:** Offbeat-Stabs durch einen Bandpass in ein langes Echo, Muster wechseln als Kette, ein sehr langsamer LFO bewegt den Bandpass.
- Das Werks-Archiv von AF.Rack umfasst damit 37 Patches.

## AF.Rack: Matrix-Sequenzer

- Neues Modul **Matrix-Sequenzer** (32 HP, Gruppe Sequenzer): vier Reihen A–D zu je 16 Schritten mit Tonhöhe (−12 bis +24 Halbtöne) und Gate; Länge (1–16), Richtung, Betrieb (Frei/Taste) und Takt wie beim Sequenzer mit acht Schritten.
- Reihen-Modi: **Manuell** (Wechsel gilt ab dem Ende der laufenden Reihe), **Kette A–B / A–C / A–D** (nach jedem Durchlauf die nächste Reihe), **CV** (Eingang „Reihe“, 0–10 V in vier Stufen) und **Taste** (die Oktave der gespielten Taste wählt die Reihe: C4 = A, C5 = B, C6 = C, C7 = D; transponiert wird nur innerhalb der Oktave).
- Eingänge Clock, Reset, Reihe, Weiter (Trigger springt zur nächsten Reihe); Ausgänge Ton, Gate, Ende (Trigger am Ende jedes Durchlaufs).
- Die 16 Regler und Gate-Tasten zeigen die bearbeitete Reihe; Reihen-Tasten A–D wählen sie (die spielende Reihe trägt eine grüne LED), „Folgen“ lässt die Ansicht der spielenden Reihe folgen. Rechtsklick auf eine Reihen-Taste: Reihe kopieren, einfügen, leeren – jeweils ein Rückgängig-Schritt.
- LCD mit der ganzen Matrix: Balken in Höhe der Tonhöhe, spielende Reihe hell, bearbeitete Reihe gestrichelt, Spielkopf als Spalte, Schritte hinter der Länge nur als Rahmen.

## AF.Rack: Miniaturen im Modul-Browser, Titel „S & H“ (17.12.2026)

- Der Modul-Browser zeigt jedes Modul als Miniatur: Feld in seiner Breite mit LCD, Reglern, Tasten, Buchsen und Ausgangsfeld an ihren Plätzen, in den Farben des Racks.
- Sample & Hold trägt auf der Frontplatte den Titel „S & H“ (der volle Name passte nicht); im Browser heißt es weiter „Sample & Hold“.

## AF.Rack: Optik wie die anderen Instrumente, Tastatur nur im Hauptfenster (17.12.2026)

- Das Rack nutzt jetzt die Gestaltung der übrigen Instrumente: Jede Reihe ist ein Gruppenfeld (wie der Hintergrund der Module von AF Saw/AF Poly), jedes Modul ein Feld wie „Stack A“ – das gewählte Modul mit Akzentrahmen auf zarter Akzentfläche.
- Regler sehen aus wie überall in AF.MIXER (Kappe mit Fase, Stellweg, Wert und Zeiger in der Akzentfarbe, bipolare Regler von der Mitte) und verhalten sich gleich: 180 Pixel für den ganzen Weg, Umschalt fünfmal feiner, Doppelklick Vorgabe, Mausrad und Pfeiltasten in 1-%-Schritten. Beschriftung über, Wert unter dem Regler.
- LCDs und Oszilloskop in den Farben der Displays (Akzentfarbe auf der Display-Fläche, im hellen Design „Papier“). Die Patchfelder der Ausgänge (z. B. Ton, Gate, Velo am MIDI-Modul) haben dieselbe Fläche wie die LCDs mit heller Schrift.
- Tasten, Schritte, LEDs, Hinweise und Platzhalter folgen dem Thema und der Akzentfarbe; alles wechselt mit hellem/dunklem Design.
- Das virtuelle Keyboard erscheint nur noch im Hauptfenster, nicht mehr zusätzlich unten in den Instrumentfenstern.

## AF.Rack: drei Reihen, Breite nach Fenster, größere Module, VCO mit Dreieck (17.12.2026)

- Das Rack hat immer drei Reihen. Ältere Patches mit einer vierten Reihe werden beim Laden umgestellt (die Module rücken an freie Stellen).
- Die Breite der Reihen richtet sich nach dem sichtbaren Bereich: Das Rack füllt den Platz neben dem Browser; liegen Module nach dem Verkleinern außerhalb, erscheinen Rollbalken (waagrecht und senkrecht). Doppelklick im Browser setzt ein Modul an die nächste freie Stelle im sichtbaren Bereich.
- Die Frontplatten sind um 50 % größer (Höhe und Breite), die Regler und Buchsen nur leicht – mehr Platz für Beschriftungen, LCDs und Oszilloskop.
- Die Leiste unter dem Rack (Tastatur, Belegung, Notizen) entfällt. Die Notizen des Patches stehen in der Kopfleiste hinter der CPU-Anzeige (nur lesen); bearbeitet werden sie beim Speichern auf der Seite „Klänge“ zusammen mit dem Namen.
- Kopfleiste: Patch-Auswahl, Speichern, Rückgängig/Wiederholen und + Reihe/− Reihe entfallen. Die CPU-Anzeige hat einen Balken: grün, ab 50 % Last rot.
- VCO: neuer Ausgang „Dreieck“. Das LCD zeigt die Wellen, die tatsächlich ausgeleitet werden, übereinander in der Farbe ihrer Kabel (Puls mit der eingestellten Pulsbreite).

## AF.Rack: 32 Werks-Patches mit Sequenzen (17.12.2026)

- AF.Rack hat 32 Werks-Patches mit Spielhinweisen im Notizfeld: 4 Grundlagen (Grundpatch, Zwei Oszillatoren, Filterfahrt, Makro-Patch), 14 Sequenzen, 5 Bässe, 5 Leads, 4 Perkussion & Effekte.
- Vorbild ist die elektronische Musik der späten 70er und frühen 80er: Berliner Sequenz, Phaedra-Drift, Rubycon-Puls, Stratosfear-Echo (Tangerine Dream), Oxygène-Arpeggio, Equinoxe-Sequenz, Oxygène-Lead, Weltraumwind (Jean-Michel Jarre), Autobahn-Bass, Trans-Europa, Zahlenwerk, Roboter-Bass (Kraftwerk), Münchner Puls (Giorgio Moroder), Nachtfahrt, Synthpop-Arpeggio u. a.
- Die Sequenzen laufen im Betrieb „Taste“: Eine gehaltene Taste startet die Folge bei Schritt 1 und transponiert sie; beim Loslassen endet sie. So sind sie in Clips, mit der MIDI-Tastatur und im Spielplatz spielbar.
- Alle Patches sind auf −20 LUFS abgeglichen (Spitzen unter −1 dBFS); Rauschen, Zufallsfolgen und Startphasen sind je Modul wiederholbar, damit ein Patch immer gleich klingt.
- Behoben (alle Instrumente): Wurde ein Werksklang bearbeitet, wanderte sein Pegelabgleich in den Klang, die Spur behielt ihn aber bis zum nächsten Laden zusätzlich – der Klang wurde nach der ersten Änderung um den Abgleich leiser bzw. lauter. Jetzt wechselt der Abgleich der Spur im selben Block wie die Klangparameter; auch „Mit Preset vergleichen“ hört beide Fassungen im richtigen Pegel.

## AF.Rack: modularer Synthesizer – Engine, Module und Editor (17.12.2026)

- Neues Instrument **AF.Rack** (12. eingebautes Instrument): ein monophoner modularer Synthesizer im Eurorack-Stil. Module einbauen, mit Kabeln verbinden, Regler drehen – nach dem Konzept „AF.Rack“ und dem UI-Entwurf.
- 20 Module: MIDI und Ausgang (fest), Makro, VCO (Sinus, Säge, Puls), Rauschen (weiß, rosa, rot), Ladder-VCF, Multimode-VCF, VCA, Mischer, Abschwächer, ADSR, LFO, Funktion (Anstieg/Abfall, Cycle, Slew), Clock, Sequenzer (8 Schritte, Betrieb „Taste“), Quantisierer, Sample & Hold, Wavefolder, Ringmodulator, Delay und Oszilloskop.
- Spannungsnormen wie im Eurorack: 1 V/Okt (0 V = C4, auf unter 1 Cent genau über acht Oktaven), Audio ±5 V, Ausgang ±10 V = 0 dBFS, Gates 0/10 V. Eingänge ohne Kabel nutzen ihre Normalverbindung (z. B. VCO 1V/Okt ← MIDI-Ton, Oszilloskop ← Ausgang).
- Engine: Der Patch wird außerhalb des Audio-Threads übersetzt (Tarjan) und als Ganzes getauscht; Rückkopplungen laufen Sample für Sample mit einem Sample Verzögerung. Zweifache Überabtastung, Regler in 5 ms geglättet, ungültige Werte werden zu Stille und setzen das Modul zurück.
- Aus AF Mono/Poly übernommen, damit die damals behobenen Fehler nicht auftreten: Puls gleichphasig zum Sägezahn, Oszillatoren mit versetzter Startphase, Mischer summiert analog mit weicher Sättigung, warmer Ladder-Drive mit Bassausgleich, weiche Ausgangsstufe (bis −4,4 dBFS unverändert, kein hartes Clipping), Pegelabgleich auf −20 LUFS, der beim Bearbeiten eines Werks-Patches in den Patch wandert.
- Editor im Instrumentfenster: Kopfleiste (Rack/Klänge, Patch-Auswahl, Rückgängig, Kabel-Deckkraft, „Normale zeigen“, Zoom, Reihen, CPU), Modul-Browser mit Suche (ziehen oder doppelklicken), das Rack mit 2 bis 4 Reihen zu 104 HP ohne Abstände und ohne Schrauben, LCD-Anzeigen, LEDs, Oszilloskop (Doppelklick vergrößert), Kabel reihum aus acht Farben (Rechtsklick: Farbe, Abziehen), Kontextmenüs, kleine Tastatur, Notizen.
- AF.Rack im Klang-Browser, auf der Instrumentkarte (Makro 1–4, Lautstärke), mit eigenen Patches (Presets\Rack) und auf dem Spielplatz.

## Spielplatz: Stop während der Aufnahme, Audio-Loops auf ganze Takte gedehnt (17.12.2026)

- Mikrofon-Looper: Während der Aufnahme heißt der Knopf „Stop“ statt „Record“.
- Ein Audio-Loop, der auf einen Audio-Körper gelegt wird, wird auf die nächste sinnvolle Taktlänge (1, 2, 4 oder 8 Takte) gekürzt oder verlängert – per Timestretching wie bei den Audio-Clips im Arrangement, ohne Stille am Ende und ohne Abschneiden. Beispiel: 120 BPM laut Name, aber 4,2 Takte lang → genau 4 Takte (Tempo der Datei 114,3 BPM). Der Hinweis „Länge geschätzt“ erscheint dafür nicht mehr, nur noch bei geschätztem Tempo.

## Spielplatz: Mikrofon-Looper neu gestaltet (16.12.2026)

- Der Play-Bereich eines Audio-Körpers folgt dem Entwurf „Play-Bereich Audio – Mikrofon-Looper“: oben Körper → Ziel-Platz, Länge 1/2/4/8 Takte und Runde/Position; darunter ein großer roter Knopf **Record** und die Pegelanzeige; darunter die Takte mit der Wellenform der Aufnahme; unten ein Hinweis, was als Nächstes zu tun ist, Leeren und SPEICHERN → Platz.
- Record an = Aufnahme: Jeder Takt, in den gesungen oder gespielt wird, wird an seinem Ende ersetzt (bei „Dazu“ überlagert), stille Takte bleiben – man kann durchsingen und sich so einen Loop über X Takte bauen. Record aus = der Loop spielt nur; ein gerade zu Ende gesungener Takt wird dabei noch übernommen.
- Drei Zustände: bereit (Record pulsiert, leere gestrichelte Takte mit Hinweis), Aufnahme (Record leuchtet mit Stopp-Quadrat, der laufende Takt ist rot umrandet mit „● wird aufgenommen“, die neue Wellenform wächst live, die alte steht blass darunter, gerade ersetzte Takte zeigen „neu“), fertig (Record nur umrandet, SPEICHERN pulsiert).
- Die Schwelle ist der weiße Strich auf der Pegelanzeige: mit der Maus ziehen oder mit den Pfeiltasten verschieben (−60 … −6 dB).
- Eingang und Latenz (mit „Messen“) liegen hinter dem Zahnrad; Ersetzen/Dazu und Mithören stehen klein rechts neben dem Pegel.

## Spielplatz: Mikrofon / Audio im Browser, Audiodateien aus dem Explorer (15.12.2026)

- Neuer Eintrag **„Mikrofon / Audio“** ganz oben in den Klängen des Spielplatz-Browsers: Auf die Bühne ziehen oder doppelklicken stellt einen leeren Audio-Körper auf, wählt ihn und öffnet den Play-Bereich mit der Mikrofon-Leiste. Im Arrangement ist der Eintrag nicht zu sehen.
- Audiodateien (WAV, MP3, FLAC, AIFF, OGG, M4A) lassen sich direkt aus dem Explorer auf die Bühne ziehen: auf freie Fläche als neuer Audio-Körper, auf einen Audio-Körper oder eine seiner Platz-Karten auf die freien Plätze. Mehrere Dateien landen nacheinander auf einem Körper. Die Dateien kommen dabei zu den eigenen Loops und stehen danach auch im Browser (liegen sie schon in einem Loop-Ordner, werden sie nicht kopiert).
- Dateien ohne Tempo im Namen: Das Tempo wird so geschätzt, dass die Datei genau 1, 2, 4 oder 8 Takte lang ist (nah am Tempo des Spielplatzes, 60–200 BPM). Die Platz-Karte zeigt weiter den Hinweis; im Reiter „Sequenz“ lässt sich das Tempo korrigieren.
- Dateinamen mit „Drum“, „Beat“, „Perc“, „Kick“, „Groove“ u. a. gelten als Schlagzeug: rhythmische Dehnung, keine Tonart.

## Spielplatz: Audio-Loops bearbeiten und mit dem Mikrofon aufnehmen (15.12.2026)

- Reiter „Sequenz“ eines Audio-Körpers: Wellenform der ganzen Datei mit dem Ausschnitt, den der Loop spielt; Start (in Sechzehnteln), Pegel, Tempo der Datei (korrigiert geschätzte Tempi), „Tonart folgen“ und Dehnung (Ausgewogen, Rhythmisch, Tonal, Tonband). Länge über die bekannten Takt-Knöpfe. Noten-Werkzeuge und Swing sind dort ausgeblendet.
- Mikrofon-Looper im Play-Bereich eines Audio-Körpers: Aufnahme scharf, Eingang (Mono oder Stereo-Paar), Pegelanzeige mit Schwellen-Strich, Schwelle (je Körper gespeichert), Mithören (Vorgabe aus), Ersetzen/Dazu, Latenz mit „Latenz messen“.
- Der Loop läuft endlos über 1, 2, 4 oder 8 Takte. Ein Takt, in den mindestens 30 ms über der Schwelle gespielt wurde, wird an seinem Ende ersetzt (oder bei „Dazu“ überlagert); der Nachklang geht weich in den nächsten Takt. Stille Takte bleiben, das Schloss schützt einen Takt, Takte und Loop lassen sich leeren. Die Aufnahme ist sofort zu hören und wird latenzkorrigiert ins Raster gelegt.
- SPEICHERN (oder Leertaste) schreibt die Aufnahme als WAV in den Audio-Ordner des Projekts und legt sie auf den gewählten freien Platz (Tonart des Spielplatzes, Dehnung Tonal); danach ist der Looper leer und das nächste freie Ziel gewählt.
- „Als Audio-Loop sichern“ bei Audio-Plätzen: Kopie bei den eigenen Loops, Name mit Tempo und Tonart, damit der Browser beides erkennt.
- Hinweis: Eine nicht gespeicherte Mikrofon-Aufnahme wird verworfen, wenn du den Körper wechselst oder Tempo bzw. Loop-Länge änderst.

## Spielplatz: Audio-Körper mit Audio-Loops aus dem Browser (Zwischenstand, 14.12.2026)

- Neuer Klangkörper-Typ **Audio-Körper**: acht Plätze mit Audio-Loops statt Noten; Start/Stopp, Lage, Lautstärke, Szenen und Energie wie bei den anderen Körpern. Im Kern zeigt eine kleine Welle, dass es ein Audio-Körper ist.
- Der Browser des Spielplatzes zeigt wieder Audio-Loops. Audio-Loop auf freie Bühnenfläche ziehen: neuer Audio-Körper, der Loop in Platz 1 setzt am nächsten Takt ein. Auf einen Audio-Körper oder seine Platz-Karte: nächster freier bzw. dieser Platz. Auf Instrument-Körper nicht möglich. Doppelklick: auf den gewählten Audio-Körper, sonst neuer Audio-Körper.
- Länge aus Dauer und Tempo der Datei (1, 2, 4 oder 8 Takte); bei geschätztem Tempo oder mehr als 3 % Abweichung zeigt die Platz-Karte einen Hinweis.
- Audio-Loops folgen dem Spielplatz-Tempo (Zeitdehnung im Hintergrund, rhythmisch für Drums, tonal sonst; während des Rechnens läuft die alte Fassung im Takt weiter) und auf Wunsch der Tonart (±6 Halbtöne). Gerechnete Fassungen liegen in einem Zwischenspeicher (höchstens 512 MB); die Engine hält nur die eingeschalteten Plätze.
- Beim Speichern werden Audio-Loops des Spielplatzes in den Audio-Ordner des Projekts kopiert.
- Zwischenstand: Einstellungen im Reiter Sequenz und das Einspielen per Mikrofon im Reiter Spielen folgen; dort steht für Audio-Körper vorerst ein Hinweis.

## Spielplatz: Loop-Aufnahme baut Takte neu auf, Absturz am Loop-Ende behoben, Alle starten startet alle (14.12.2026)

- Fehler behoben: Eine Note, die weniger als ein 64stel vor dem Loop-Ende angeschlagen wurde, ließ den Spielplatz abstürzen („'0,0625' cannot be greater than …“), z. B. beim Einspielen einer Kick.
- Neue Regel der Loop-Aufnahme: Läuft ein Takt durch, ohne dass gespielt wird, behält er seine Noten. Wird gespielt, während der Takt läuft, fliegen alle Noten aus dem Takt, die nicht in diesem Durchlauf gespielt wurden – auch beim Schlagzeug. So lässt sich jeder Takt immer wieder neu aufbauen. Geschützte Takte bleiben unberührt.
- „Alle starten“ startet jetzt alle Instrumente mit mindestens einem Loop; wo noch kein Platz gewählt war, wird wie beim Klick auf den Kern der erste Platz mit Loop gewählt.

## Spielplatz: Play-Bereich über die ganze Breite, ohne Bibliothek-Knopf (14.12.2026)

- Fehler behoben: Der Inhalt des Reiters „Spielen“ wurde links an den Rand gedrückt (und links abgeschnitten), weil er im Reiterbereich als angedocktes Element statt als füllender Inhalt lag. Beide Reiter-Inhalte liegen jetzt in einem gemeinsamen Raster und nutzen die ganze Breite.
- Der Knopf „Bibliothek“ im Hinweis auf der Bühne ist entfernt; der Browser im Spielplatz ist immer sichtbar (Breite weiter ziehbar).

## Spielplatz: Hinweis statt Instrumentenleiste, Start/Stopp und Tempo im Kopf (14.12.2026)

- Die Leiste mit den Instrumenten und „Alle starten/stoppen“ unten auf der Bühne ist entfernt. Stattdessen steht dort ein Hinweis, Klänge aus dem Browser auf die Bühne zu ziehen, mit dem Schalter „Bibliothek“ (Browser ein/aus).
- „Alle starten“ und „Alle stoppen“ stehen als Symbol-Knöpfe (▶ / ■) im Kopf vor „Letzte 60 s“.
- Das Tempo im Kopf lässt sich wie im Hauptfenster ändern: Klick öffnet die Tempo-Auswahl, das Mausrad ändert um 1 BPM (Umschalt: 0,1).

## Spielplatz: Play-Bereich mit Endlos-Loop-Aufnahme (14.12.2026)

- Der Play-Bereich nimmt jetzt in einen Endlos-Loop auf (ersetzt „Das war gut!“): Länge 1, 2, 4 oder 8 Takte; der Loop läuft im Takt-Raster immer wieder von vorn und klingt beim Spielen mit.
- Gespielte Noten ersetzen, was an dieser Stelle lag – ältere Noten, die die Stelle berühren, fallen ganz weg (beim Schlagzeug nur dasselbe Instrument; Akkorde bleiben zusammen). Wer nichts spielt, löscht nichts.
- Je Takt eine Kachel mit vereinfachter Notenansicht: der laufende Takt ist umrandet, der Abspielkopf wandert hindurch, frisch gespielte Noten leuchten, ältere sind gedeckt. Schloss schützt einen Takt, ✕ leert ihn; „Leeren“ leert alles.
- Zielauswahl: die acht Plätze des Klangkörpers; der erste freie pulsiert als Ziel, ein Klick wählt einen anderen freien Platz.
- SPEICHERN (Akzentfarbe, so groß wie die Akkord-Knöpfe, Leertaste) legt den Loop leicht ins Raster gezogen in den Ziel-Platz und schaltet ihn ein; danach beginnt ein leerer Loop. Jeder Klangkörper behält seine eigene Aufnahme; im Reiter Sequenz wird nicht aufgenommen.

## Spielplatz: Browser zeigt nur, was auf der Bühne funktioniert (13.12.2026)

- Solange der Spielplatz zu sehen ist, zeigt der Browser nur Klänge, die auf die Bühne können (eingebaute Instrumente ohne Sample-Dateien und Plugins), und nur Loops mit Noten (keine Audio-Loops). Trefferzahlen und das Auswahlfeld „Instrument“ richten sich danach; ein dort nicht verfügbarer Instrument-Filter springt auf „Alle“. Im Arrangement ist wieder alles da.
- Die Loop-Karte zeigt im Spielplatz statt „Einfügen“/„Neue Spur“ den Hinweis, den Loop auf einen Klangkörper zu ziehen; Umbenennen und Löschen eigener Loops bleiben.
- Doppelklick auf einen Loop legt ihn im Spielplatz auf den gewählten Klangkörper (passt er nicht oder ist keiner gewählt, sagt es die Statuszeile) und verändert keine Spur im Arrangement mehr.

## Spielplatz: Klänge im Browser, auf die Bühne ziehen (13.12.2026)

- Der Browser im Spielplatz hat jetzt zwei eigene Reiter „Klänge“ und „Loops“ (unabhängig vom Reiter des Browsers im Arrangement).
- Einen Klang auf die Bühne ziehen: Dort, wo er losgelassen wird, entsteht das passende Instrument mit genau diesem Klang (eigene Klänge mit ihren Klangdaten), benannt nach dem Klang und mit einem passenden ersten Loop. Doppelklick auf einen Klang stellt ihn ebenfalls auf die Bühne.
- Klänge von Sampler, dateibasierten Instrumenten und Plugins nimmt die Bühne nicht an (Mauszeiger „nicht erlaubt“).
- Im Spielplatz fehlen bei Klängen die Knöpfe „Auf Spur anwenden“/„Neue Spur“; ein Doppelklick ändert dort keine Spur im Arrangement mehr.

## Spielplatz: Szenenleiste mit Szenen-Karten (13.12.2026)

- Die Szenenleiste oben im Spielplatz ist neu gestaltet (Variante A), bei gleicher Höhe wie bisher: Jede Szene ist eine Karte mit Nummer (Taste 1–9), Name, Zustand und einer Besetzungsleiste in den Farben der Klangkörper (grau = spielt in der Szene nicht).
- Die laufende Szene ist gefüllt und zeigt am unteren Rand ihren Fortschritt (bis zum automatischen Weiterschalten, sonst durch die Akkordfolge); die vorgemerkte Szene pulsiert mit gestricheltem Rahmen bis zum Wechsel.
- „+ Szene merken“ steht direkt hinter den Karten; reicht der Platz nicht, werden alle Karten gleichmäßig schmaler.
- Rechts ein Transport-Block: Tempo, Tonart und Takt, die Akkordfolge als Chips (der laufende Akkord leuchtet) und die vier Schläge als Balken; daneben „Letzte 60 s“ und Aufnahme.

## Spielplatz: Piano-Roll ohne Drum-Namen, Browserbreite einstellbar (13.12.2026)

- Die Piano-Roll im Spielplatz zeigt bei melodischen Klangkörpern keine Drum-Namen mehr in der Klaviatur (Drums bearbeitet die Drum-Roll).
- Der Loop-Browser rechts lässt sich über eine Trennleiste in der Breite ziehen (220–640 px); die Breite wird mit dem Projekt gespeichert. Beim Ausblenden verschwindet auch die Trennleiste.

## Fix: Brummen nach 10–15 Minuten durch auseinanderlaufende Geräte-Uhren (13.12.2026)

- Ursache: Eingangs- und Ausgabegerät laufen mit eigenen Uhren. War der Eingang minimal langsamer, schrumpfte der Vorrat des Eingangspuffers, bis er nach einigen Minuten leer war; danach hatte jeder Block eine Lücke (Teilblock + Stille) – ein Brummen im Blocktakt auf allen Spuren mit Eingang, unabhängig vom Transport, bis zum Neustart.
- Der Puffer führt jetzt nach: liegt der Vorrat im Mittel deutlich unter bzw. über dem Soll, wird je Block ein einzelner Frame doppelt gelesen bzw. übersprungen (unhörbar). Nach einem Abriss füllt er sich erst wieder auf, statt dauerhaft Teilblöcke zu liefern.
- Test: Eingang 0,1 % zu langsam bzw. zu schnell, 15 Minuten – kein Block mit Lücke (vorher 1.348).

## Alle übrigen Beispiel-Songs umgebaut, Spiegelsaal-Melodie auf DX7-E-Piano (13.12.2026)

- Spiegelsaal: Melodie auf einem zweiten DX7-E-Piano (wärmer statt scharf) mit viel Hall und etwas Echo.
- Neonküste: Sequenzbass im Intro allein, Thema A mit wiederkehrendem lang–kurz–kurz-Motiv, Thema B mit fallendem Dreiklang, Mittelteil mit kurzen Rufen; DX7-Synth-Brass nur in Thema B; Arpeggio und Glocken entfernt.
- Drehmoment: Orchester-Hits als Erkennungszeichen, Stimme (singender Mono-Lead) mit Tonwiederholungen statt Oktavsprüngen; Chor-Stimmen, Gate-Akkorde und Gegenstimme entfernt.
- Glasfassade: rhythmisches Riff auf einem Clavinet-artigen Synth statt Square-Lead; die Marimba singt Thema B und die Bridge; Sequenz entfernt.
- Sperrstunde: Clavinet-Riff, Chor und Stimme bleiben, Stabs, Glitzer, E-Piano und Effekte entfernt, Stimme leiser.
- Maschinenhalle: Riff als Erkennungszeichen, Sync-Lead erst ab dem zweiten Refrain; Sequenz, Orgel und Atmosphäre entfernt.
- Morgenlicht: Klavier-Motiv in Intro und Schluss, neue Gesangslinie mit Tonwiederholungen; Spieluhr und Harfe entfernt.
- Nachtfahrt: synkopiertes House-Akkordriff als Erkennungszeichen (Intro gefiltert, Drops voll), Arpeggiator nur im Breakdown, LFO auf der Fläche, Lead durch eine gehaltene Linie im Breakdown ersetzt, Riser entfernt.
- Regentag: kurzes Mallet-Motiv wie ein Sample, Flöte mit langen Tönen im Refrain; Orgel entfernt.
- Groove-Küche: Clavinet, Bass, Bläser und Orgel nur im Refrain; E-Piano und Wah-Clav entfernt.
- Spätvorstellung: Vibraphon nur im Solo.

## Drei 80er-Songs neu geschrieben: weniger Spuren, Riffs, gesangliche Melodien (13.12.2026)

- Neonherz, Kalte Fenster und Spiegelsaal von Grund auf neu geschrieben, gebaut wie Lieder der Zeit statt wie Spielemusik: höchstens sechs Instrumente, und nicht alle spielen überall.
- Je Song ein Riff, das man wiedererkennt: synkopierter Bläser-Synth in Oktaven (Neonherz), Gitarre mit Chorus, Phaser und Echo um einen liegenden Ton (Kalte Fenster), DX7-E-Piano mit eigener Melodie (Spiegelsaal); es eröffnet, kommt zwischen den Abschnitten wieder und schließt.
- Melodien wie Gesangsstimmen: wiederkehrende Motive, Pausen zum Atmen, lange Schlusstöne, weiche Klänge (Vokal-Lead, Soft-Lead), leiser gemischt.
- Ballade mit bundlosem DX7-Bass und Saxofon-Solo in der Bridge; Arpeggiator, Glocken, Chor, Flügel und Orgel entfernt.

## Die acht 80er- und Industrial-Beispiele erweitert (12.12.2026)

- Neonherz (Synthpop): Chorus-E-Piano (AF Keys) nur in der zweiten Strophe, Juno-Celesta-Arpeggio im zweiten und letzten Refrain, Saw-Riser über die Bridge, Schimmer-Fläche eine Oktave höher am Ende.
- Kalte Fenster (New Wave): Farfisa-Combo-Orgel in Achteln im Refrain, gezupfte Juno-Gitarre in den Strophen, spektraler Schimmer (AF Wave) im Breakdown.
- Spiegelsaal (Ballade): Flügel (AF Keys) mit gebrochenen Akkorden in der zweiten Strophe und nach der Rückung, Gospel-Orgel in Bridge und letztem Refrain.
- Neonküste (TV-Thema): Tape-Lead (AF Mono) als Gegenstimme in der zweiten Strophe, Riser in der Bridge, Gate-Akkorde (AF Saw) im letzten Refrain.
- Drehmoment (Hi-NRG): Offbeat-Gate-Akkorde im Breakdown, Oktav-Lead als Gegenstimme im gerückten Schluss-Refrain.
- Glasfassade (Instrumental): gläserne Mono-Sequenz hebt die letzte Runde an.
- Sperrstunde (Nacht-Pop): Kristall-Pluck im zweiten und letzten Refrain, Phaser-E-Piano in zweiter Strophe und Breakdown, Abwärts-Effekt auf jedem Refrain-Anfang.
- Maschinenhalle (Industrial): Kathedralen-Orgel im Breakdown, Metall-Atem (AF Wave) in Intro und Schluss, im Shuffle.
- Test: jedes Beispiel nutzt mindestens vier verschiedene Instrumente.

## Beispiel-Songs und Instrument-Demo neu (12.12.2026)

- Pop, Elektronisch, Lo-Fi, Funk und Jazz komplett neu geschrieben: Schlagzeug als Kit von AF Pads je Stil (Pop, Deep House, Lo-Fi, Vintage Funk, Jazz) statt der alten Drum-Machine, alle Spuren ausgeschrieben statt vom Begleitmusiker.
- Grooves je Abschnitt mit Fills, Becken und Übergängen; Snare-Wirbel, Riser und Impacts vor den Drops; Ghost-Notes und Congas im Funk; Ride im Triolen-Swing und Walking Bass im Jazz; Swing im Lo-Fi.
- Neue Klänge: AF Keys (Suitcase, Phaser-Tine, Funk- und Wah-Clav, Kammerflügel), AF Organ (Jazz-Trio, Jazz-Funk, Lo-Fi), AF Poly mit Juno-Chorus (Streicher, Flöte, House-Akkorde, OB-X-Bläser), AF Wave (Harfe, Mallet, Riser), AF Saw, AF Mono, FM-Spieluhr.
- Neue Abschnitte: Pre-Chorus im Pop, längere Drops, Bridge im Lo-Fi, Breakdown im Funk, Vibraphon-Solo im Jazz.
- Instrument-Demo (Startprojekt, Menü „Demo“): Schlagzeug auf AF Pads mit Becken und Fills, dazu Juno-Streicher (AF Poly) und eine Glas-Fläche (AF Wave).
- Neue Begleitmuster (House-Offbeats, Clavinet-Sechzehntel, Charleston) und Bausteine (freie Schläge, Arpeggien, Walking Bass, Swing, Wirbel); Test: alle Klänge und Pads der Beispiele existieren, keine Drum-Machine mehr.

## Spielplatz: Loops neben der Sequenz, Länge wächst nicht mehr (12.12.2026)

- Reiter „Loops“ und „Sequenz“ zusammengelegt zu „Loops & Sequenz“: rechts neben Piano-Roll bzw. Drum-Editor die 8 Loops des Klangkörpers als schmale Karten (Ecken 5 px), darüber der Startmodus.
- Karte: Klick öffnet den Loop im Editor, ▶ im kleinen Ring startet/stoppt ihn (Ring zeigt die laufende Position), Strg+Klick startet nur diesen; Ziehen, Ablegen aus dem Browser und Rechtsklick wie bisher.
- Doppelklick auf einen Klangkörper der Bühne öffnet jetzt „Loops & Sequenz“.
- Fehler behoben: Eine Note am Ende des Loops verlängerte den Loop (z. B. von 2 auf 4 Takte). Die Länge ändert jetzt nur „Länge“; überstehende Noten werden am Loop-Ende gekürzt, Noten dahinter fallen weg.

## AF Poly: Chorus I/II/I+II nach dem Juno-106 (12.12.2026)

- Chorus I, II und I+II der Effekte (AF Poly und AF Saw) als Eimerketten-Modell des Juno-106 (MN3009, 256 Stufen) nach Messungen am Juno: I 0,513 Hz, II 0,863 Hz, Dreieck, 1,66–5,35 ms; I+II 9,75 Hz, fast Sinus, 3,3–3,7 ms, beide Kanäle gleich.
- Linearer Takt des Treibers (Verzögerung = Kehrwert, gebogene Kurve), rechte Kette gegenläufig.
- Filter vor und hinter der Kette (je 12 dB/Okt. bei 8 kHz), Halteverlust bei langsamem Takt (dumpfer bei langer Verzögerung), weiche Sättigung, leises Rauschen nur bei anliegendem Signal.
- Mischung wie am Juno: trocken plus Kette; 100 % = beide etwa gleich laut.
- Hilfetexte der Chorus-Karte ergänzt; Abgleich „juno60-martian-chord“ angepasst.

## Spielplatz: Drum-Editor in der Sequenz, Werkzeuge im Kopf (12.12.2026)

- Sequenz eines Schlagzeug-Klangkörpers zeigt jetzt den Drum-Editor wie im Arrangement (Zeilen, Swing, Wirbel, Stumm/Solo, Grooves); melodische Klangkörper behalten die Piano-Roll mit Akkord-Helfer.
- Rechte Spalte der Sequenz (Ring-Vorschau, Würfeln, Verschieben, Halbe/Doppelte Zeit, Folgt den Akkorden) entfernt; die Schaltflächen sitzen im Kopf direkt hinter „Länge 1 2 4 8 Takte“.
- Swing und „Folgt den Akkorden“ im Kopf nur bei Melodie; beim Schlagzeug gilt der Swing des Drum-Editors (50–75 % ↔ 0–½ Sechzehntel des Platzes).
- Solo im Drum-Editor wirkt auf den Platz (nicht gespeichert); Wirbel werden im Spielplatz jetzt als Wiederholungen gespielt.

## Spielplatz: Plätze wählen, starten, stoppen auf der Bühne (12.12.2026)

- Jeder Klangkörper auf der Bühne lässt sich jetzt direkt bedienen (Vorschlag A aus dem Entwurf):
  - **Kern = Start/Stopp:** ▶ startet das Instrument, ■ stoppt es – jeweils am nächsten Takt. Bis zum Einsatz läuft der Countdown um den Kern und das ▶ blinkt. Beim Stoppen bleibt die Platz-Auswahl erhalten; ohne gewählten Platz startet der erste belegte.
  - **Platz-Kranz:** Mit der Maus über einem Körper (oder bei gewähltem Körper) erscheint außen ein Kranz mit den Plätzen 1–8: gewählt = gefüllt mit hellem Rand, belegt = blass, leer = gestrichelt, wartend = blinkend im Akzent. Klick wählt oder ab, Strg+Klick nur diesen Platz, Doppelklick bearbeitet ihn (leer: zeichnen). Gestoppte Instrumente bleiben still, auch wenn Plätze gewählt werden.
  - Loops aus dem Browser lassen sich auf ein Segment ziehen (genau dieser Platz) oder auf den Körper (nächster freier).
- **Tastatur:** F9 startet oder stoppt den gewählten Körper, Umschalt+F9 stoppt alle.
- In der Leiste unter der Bühne: **Alle starten** und **Alle stoppen**.
- Szenen: gestoppte Instrumente werden nicht mitgemerkt; beim Start einer Szene werden ihre Instrumente gestartet. Der Zustand Gestartet/Gestoppt wird mit dem Projekt gespeichert (ältere Projekte: gestartet).

## Spielplatz: Sequenz in der Piano-Roll (12.12.2026)

- Der Reiter **Sequenz** im Spielplatz verwendet jetzt **dieselbe Piano-Roll wie die Instrumente im Arranger** – mit allen Funktionen und derselben Darstellung: Raster und Rasterweite, Zeichnen, Verschieben, Länge ändern, Anschlag, Quantisieren, Transponieren, Tonleiter-Sperre, Zoom und der **Akkord-Helfer** (Akkorde vorhören und einsetzen mit dem Klang des Klangkörpers).
- Die Piano-Roll arbeitet auf einer Kopie des Loops; jede abgeschlossene Bearbeitung geht in den Platz und klingt ab dem nächsten Durchlauf. Noten hinter dem Ende verlängern den Loop auf 2, 4 oder 8 Takte. Die Laufmarke zeigt die Stelle im laufenden Loop.
- Schlagzeug-Körper zeigen in den Zeilen die Namen der Klänge.
- Im Kopf bleiben Länge (1/2/4/8 Takte) und Swing, rechts Ring-Vorschau, Würfeln, Verschieben, Halbe/Doppelte Zeit und „Folgt den Akkorden“. Tastatur im Reiter Sequenz: Pfeil hoch/runter transponiert die Auswahl (mit Umschalt um eine Oktave), Entf löscht, Strg+A wählt alles, Strg+D verdoppelt, Strg+Z macht rückgängig.
- Technisch: Die Piano-Roll kann Clips ohne Spur bearbeiten (wie bisher die Clips des Clip-Launchers); Clips im Arrangement und im Clip-Launcher verhalten sich unverändert.

## Spielplatz nach Entwurf überarbeitet (12.12.2026)

- **Bühne wie im Entwurf:** Boden mit Lichtkegel und Tiefenlinien; jeder Klangkörper ist ein Kern mit pulsierendem Lichthof, jeder laufende Loop ein Ring mit 16 Perlen um den Kern, der weiße Punkt läuft im Takt auf dem äußeren Ring, ein wartender Loop zeigt den Countdown als Bogen. Gefüllter Kern = klingt, weißer Rand = gewählt. Die Leiste „Auf die Bühne ziehen“ schwebt unten in der Bühne; Instrumente lassen sich an die gewünschte Stelle ziehen.
- **Browser rechts im Spielplatz:** derselbe Browser wie im Arranger, aber nur mit den Loops („Bibliothek“ blendet ihn ein und aus). Loops mit Noten lassen sich auf einen Klangkörper ziehen und belegen dessen nächsten freien Platz (er setzt am nächsten Takt ein). Körper ohne freien Platz oder unpassende (Schlagzeug-Loop auf Melodie-Instrument und umgekehrt) sind beim Ziehen inaktiv; passende werden wie in den anderen Bereichen hervorgehoben. Die Loop-Auswahl im Reiter Loops ist entfallen.
- **Kontextmenü eines Klangkörpers:** Instrument zeigen (Name, Klang, Lautstärke, Stereo, Tiefe), Loop leeren (Untermenü mit den belegten Plätzen), Alle Loops leeren, Von der Bühne nehmen.
- **Reiter Loops wie im Entwurf:** Kopf „Fach von …“ mit Klang und Start-Wahl; 8 Karten mit Taste, Name, Zustand, Ring mit laufendem Punkt bzw. Countdown, Länge, Herkunft und Energieschwelle; leere Karten gestrichelt („Loop hierher ziehen“). Klick schaltet, Strg+Klick nur dieser, Doppelklick bearbeitet, Ziehen verschiebt (Strg kopiert), Loops aus dem Browser lassen sich auf eine Karte ziehen, Rechtsklick: Bearbeiten, Stumm, Energieschwelle, In Meine Loops sichern, Platz leeren.
- **Reiter Sequenz wie im Entwurf:** Titel mit Zustand „läuft · Änderungen klingen ab dem nächsten Durchlauf“, Länge 1/2/4/8 Takte und Swing im Kopf; Raster mit einer Oktave der Tonart (unten „Grundton“), Akkordtöne getönt, Taktstrich, runde Noten in der Farbe des Körpers; darunter die Bahnen Anschlag, Wahrscheinlichkeit und Gleiten („gleitet“); rechts die Ring-Vorschau („so erscheint er auf der Bühne“), Würfeln, Verschieben, Halbe/Doppelte Zeit und „Folgt den Akkorden“.
- **Energie wie im Entwurf:** breite Säule mit Griff, großer Prozentwert, −/+; „+“ kurz = +10 %, gehalten = Aufbau, loslassen = Drop.
- Der Bereich Spielen · Loops · Sequenz ist in der Höhe ziehbar; die Höhe wird mit dem Projekt gespeichert.
- „In Meine Loops sichern“ legt den Loop als MIDI-Datei in den Loop-Ordner des Browsers – er steht danach unter „Eigene“ in jedem Projekt.

## Deutsch: „Loop“ statt „Schleife“ (12.12.2026)

- Die deutsche Oberfläche verwendet durchgehend den Fachbegriff **Loop** statt „Schleife“: Transport, Lineal, Export, Punch, Clip- und Abschnittsmenü, Audio-Editor, AF Pads, Sampler, Hilfe und Spielplatz („Meine Loops“, Reiter „Loops · 8 Plätze“, „Loop-Ende“).
- Eigene Loops des Spielplatzes liegen jetzt im Ordner `%LOCALAPPDATA%\AF.MIXER\Spielplatz\Loops`.
- Unverändert bleibt nur die Rückkopplung im FM-Synth (dort ist ein Signalkreis gemeint, kein Loop).

## Neue Ansicht Spielplatz (12.12.2026)

- Neue dritte Ansicht **Spielplatz** neben Arrangement und Mixer (Ansichtsleiste, Menü Ansicht, Strg+7, Befehlssuche). Hier spielt man live mit eigenen Instrument-Instanzen – unabhängig von den Spuren des Projekts.
- **Bühne:** jeder Klangkörper ist ein leuchtender Kreis; Ziehen stellt ihn auf (links/rechts = Stereo, oben = hinten, leiser, mehr Hall), Mausrad = Lautstärke, die 8 Perlen um den Kreis sind seine Plätze mit laufendem Punkt im Takt. Neue Körper kommen aus der Leiste unter der Bühne (Schlagzeug & Pads, Drumcomputer, Bass & Lead, Tasten, Orgel, Poly-Synth, Wavetable, FM, Supersaw). Beim ersten Öffnen steht eine Startband mit zwei Szenen bereit – still, bis eine Szene gestartet wird.
- **Loops:** 8 Plätze je Körper, höchstens 3 laufen gleichzeitig; Ein- und Ausschalten zum nächsten Takt, in 2 Takten oder am Loop-Ende; Energieschwelle je Platz; Bibliothek mit passenden Werks-Loops und **Meine Loops** (projektübergreifend).
- **Sequenz:** Raster nur mit Tönen der Tonart (Schlagzeug: Klänge), 1–8 Takte, Swing, folgt den Akkorden, Bahnen Anschlag/Wahrscheinlichkeit/Gleiten, Würfeln, halbe/doppelte Zeit, Verschieben, Rückgängig; Pfeile + Enter auf der Tastatur.
- **Spielen:** Spielfläche nur in der Tonart (Maus oder Y … K), Akkordfolge, **Das war gut!** (Leertaste) macht aus den letzten 1/2/4 Takten einen Loop. Ein MIDI-Keyboard spielt im Spielplatz den gewählten Körper.
- **Szenen und Energie:** Szenen merken laufende Plätze, Energie und Aufstellung (Tasten 1–9, Enter = nächste), Übergang über mehrere Takte; Energie-Regler (Bild auf/ab), Halten = Aufbau, Loslassen = Drop.
- **Mitschnitt:** Strg+R nimmt die Summe ohne Latenz in die Audiospur „Spielplatz“ auf (wird angelegt); „Letzte 60 s sichern“ legt das zuletzt Gespielte als Clip hinten an diese Spur. Im Aufnahmefenster jeder Audiospur gibt es die neue Seite „Spielplatz“ (Summe oder einzelne Körper).
- Der Spielplatz wird mit dem Projekt gespeichert; nach einer neuen Spur (Neuaufbau der Engine) laufen die Loops im Takt weiter.

## Bisherigen Spielplatz entfernt (12.12.2026)

- Der bisherige Spielplatz (fertiges Jam-Set im Clip-Launcher, „Als Projekt behalten“, „Zurücksetzen“) ist entfernt: Eintrag im Projekt-Menü, Startziel „Einfach spielen“, Hinweisleiste über dem Arrangement, Befehlssuche und Texte.
- Der Name „Spielplatz / Playground“ ist für die neue Live-Ansicht reserviert (Konzept: AF.MIXER Spielplatz – Konzept).
- Der Clip-Launcher selbst bleibt unverändert und ist wie bisher in der Stufe Experte sichtbar.

## AF Poly: fetterer Analog-Klang bei P-5, JP-8 und OB-X (12.12.2026)

- Puls gleichphasig zum Sägezahn: Säge und Puls ergeben zusammen nicht mehr bloß einen gespiegelten Sägezahn, sondern den kräftigen Prophet-Mischklang (Grundton +9 dB; Säge auf Osz. 1 und Puls auf Osz. 2 löschen sich nicht mehr aus).
- Analoger Mixer: Oszillator-Pegel addieren sich (zweiter Oszillator +4 bis +6 dB), ein voller Oszillator bleibt sauber, darüber sättigt der Mixer weich. OB-X übersteuert am frühesten, JP-8 bleibt am saubersten.
- Filter-Drive macht dichter und lauter statt leiser und dumpfer: weicher Knick statt tanh über den ganzen Bereich, Ausgleich nur über die vierte Wurzel, leichte gerade Obertöne bei Curtis und SSM. Der Bass-Ausgleich der Resonanz liegt vor dem Knick, damit volle Resonanz begrenzt bleibt.
- +6 dB Pegel ins Filter (dahinter wieder ab): die Sättigung der Resonanz spielt hörbar mit.
- Gemeinsamer weicher Knick (AudioMath.SoftKnee, rational statt tanh) auch im AF Mono; die Rechenzeit von AF Poly ist dabei nicht gestiegen.
- Neue Klänge „Hohler Bass“ (P-5) und „Fettes Brass“ (OB-X); Pegelabgleich aller 132 Poly-Klänge neu gemessen (alle −20 LUFS).
- Das Modell JU-60 und die Juno-60-Klänge bleiben unverändert. Bestehende Projekte mit P-5-, JP-8- und OB-X-Klängen klingen dadurch anders.

## AF Mono: fetterer, tieferer Analog-Klang (11.12.2026)

- Sägezahn und Rechteck schwingen jetzt gleichphasig: zusammen verstärken sie den Grundton, statt ihn auszulöschen (Säge + Rechteck: Grundton von −15,8 auf −0,2 dBFS). Die drei Oszillatoren starten zudem mit leicht versetzter Phase.
- Analoger Mixer wie bei Grandmother und Model D: Oszillator-Pegel addieren sich, statt auf die Summe normiert zu werden; über einem vollen Oszillator sättigt der Mixer weich und fährt das Filter an. Mixer-Drive hebt den Pegel bis vierfach in diese Stufe.
- Filter-Drive: Übersteuern wird nur noch über die vierte statt die zweite Wurzel ausgeglichen und erzeugt ab Drive 1 leichte gerade Obertöne (nur AF Mono; AF Wave bleibt unverändert).
- Weiche Ausgangsstufe: bis −4,4 dBFS unverändert, darüber weich gegen 0 dBFS, kein hartes Clipping.
- Presets: Warmer Bass mit Dreieck eine statt zwei Oktaven tiefer (16 Hz waren unhörbar); neu „Fetter Bass“ (zwei Sägezähne 4 Cent auseinander) und „Gefahrener Bass“ (Säge + Rechteck in den übersteuerten Mixer). Pegelabgleich aller 66 AF-Mono-Klänge neu gemessen (alle wieder −20 LUFS).
- Bestehende Projekte mit AF Mono klingen dadurch anders (fetter); selbst bearbeitete AF-Mono-Klänge können lauter werden.

## Startseite: Leeres Projekt als Eintrag in der Liste (07.12.2026)

- „Leeres Projekt“ ist jetzt ein Eintrag in der Liste „Neues Projekt“ (unter „Einfach spielen“) – mit Symbol, Inhalt („Keine Spuren · 4/4 · 120 BPM“), Hilfe-Knopf und auf Wunsch mit Lernpfad, wie die anderen Ziele. Der Knopf „Leeres Projekt“ in der Fußzeile entfällt.
- Intern: neues Ziel StartGoal.Empty (Vorlage ohne Spuren); der eigene Startweg und seine Texte sind entfernt. Test in StartPageTests angepasst.
- Tests für den Windows-Build robuster: Der Vorausberechnungs-Test wartet Änderungen aus dem Hochfahren ab, bevor er „ohne Änderung keine Prüfsumme“ prüft; der CD-Import-Test schreibt echte (kurze) Dateien, damit das Nachladen der Audio-Clips im Hintergrund keine „Datei fehlt“-Meldung über die erwartete setzt.

## Version 1.2.0 (07.12.2026)

- Versionsnummer auf 1.2.0 angehoben (Directory.Build.props). Programm, Über-Dialog, Startbild, Installer und portable ZIP übernehmen sie von dort.
- Enthält seit 1.1.0 u. a.: Gitarren-Effekte (Overdrive, Distortion, Verstärker, Wah), Drum-Editor mit Auswahl, Zwischenablage und Spur-Befehlen, Dehnen und Stauchen von Audio-Clips im Arranger, „Leeres Projekt“ auf der Startseite, Hintergrundarbeit nur auf Wunsch (Diagnoseprotokoll, Vorausberechnung mit ❄ im Spurkopf), Wartehinweis bei längeren Aktionen.

## Vorausberechnung: Prüfen nur nach Änderungen, Freeze-Symbol, einstellbarer Abstand (06.12.2026)

- Eingeschaltete Vorausberechnung bremst nicht mehr: Bisher bildete sie zweimal je Sekunde für jede Spur eine Prüfsumme über alle Clips, Noten, Effekte und Automationen (JSON + SHA-256 im UI-Thread). Jetzt zählt jede Bearbeitung einen Änderungsstand hoch (zentral über die Stelle, die das Projekt als ungesichert markiert – Verlauf, Rückgängig, Mischpult, Routing, Tempo …). Ohne Änderung wird nichts serialisiert.
- Nach einer Änderung prüft die Vorausberechnung beim nächsten Bild (höchstens viermal je Sekunde) nur die vorausberechneten Spuren: Stimmt ihr Inhalt nicht mehr, spielen sie sofort wieder live. Ob eine Spur noch in Frage kommt (gewählt, aufnahmebereit, Launcher …), wird ebenso schnell geprüft – ohne Prüfsumme.
- Neue Kandidaten sucht eine Prüfrunde im einstellbaren Abstand: Einstellungen → Erweitert → Engine → „Prüfen alle“ (2 … 120 s, Voreinstellung 10 s). Prüfsummen bildet die Runde nur, wenn sich seit der letzten etwas geändert haben kann; vorausberechnete Spuren prüft sie zur Sicherheit immer mit. Eine Spur wird frühestens nach zwei Runden ohne Änderung vorausberechnet; vor dem Einsetzen der fertigen Fassung wird noch einmal verglichen.
- Spurkopf: ❄ vor dem Namen, solange die Spur aus ihrer vorausberechneten Fassung spielt (in allen Stufen), mit erklärender Hilfe; verschwindet, sobald die Spur wieder live spielt.
- Tests: AssistTests (neuer Test: keine Prüfsummen ohne Änderung, sofort live nach Änderung; Symbol).

## Startseite: Leeres Projekt (05.12.2026)

- Neuer Knopf „Leeres Projekt“ unten auf der Startseite (neben „Eigenes Projekt …“): startet sofort ohne Ziel und ohne Assistent mit einem Projekt ohne Spuren (120 BPM, 4/4, C-Dur, keine Abschnitte). Es liegt wie die Ziel-Projekte in einem eigenen Ordner im Arbeitsordner („Leeres Projekt“, „Leeres Projekt 2“ …), ist gleich gespeichert und steht in „Zuletzt verwendete“. Ein offenes Projekt mit Ordner wird vorher gesichert. Die Arrangement-Ansicht ist danach aktiv.
- Intern: CreateGoalProjectAsync und das leere Projekt teilen sich das Anlegen im Arbeitsordner. Test in StartPageTests.

## Audio-Clips dehnen und stauchen (05.12.2026)

- Im Arranger: Alt + Rand eines Audio-Clips ziehen – oder den neuen Griff oben rechts – dehnt bzw. staucht den Clip samt Audio, statt ihn zu kürzen. Rechter Rand: das Ende wandert; linker Rand (mit Alt): der Anfang wandert, das Ende bleibt. Rastet auf das Raster ein, Umschalt = frei. Der Mauszeiger zeigt dabei ↔.
- Anzeige während des Ziehens: Faktor („×1,25“), Länge vorher → nachher in Takten, Dehn-Art und ob die Tonhöhe bleibt; außerhalb ×0,5 … ×2 farbig mit Hinweis zur Klangqualität. Grenzen ×0,25 … ×4.
- Gedehnte Clips tragen das Kennzeichen „×1,25“ im Clip-Kopf; ein dünner Balken zeigt, solange die gedehnte Fassung im Hintergrund gerechnet wird (bis dahin spielt die alte). Die Wellenform zeigt die neue Länge sofort.
- Clip-Menü → „Dehnen“: halbe/doppelte Geschwindigkeit, auf ganze Takte anpassen (1, 2, 4, 8 … Takte), auf Loop-Bereich dehnen, Originallänge, Dehn-Art (Automatisch, Rhythmisch, Tonal, Band).
- Inspector → „Tempo & Dehnung“: Länge in Takten mit −/+, Faktor in Prozent eingeben, Schnellknöpfe, Quelltempo mit „Erkennen“ (Tempo-Erkennung; halbes/doppeltes Tempo wird zum Projekttempo hin korrigiert), „Klingt wie … BPM“, Dehn-Art.
- Technik: neuer Dehnfaktor je Clip (StretchFactor, gespeichert; ältere Projekte = ×1). Wiedergabe, Wellenform, Teilen und Kürzen rechnen mit dem Quelltempo samt Faktor; Warp-Marker, Blenden, Pegelkurve und Comp-Bereiche rücken beim Dehnen mit. Ein noch nicht gewarpter Clip folgt ab dem ersten Dehnen dem Projekttempo – vorher klingt nichts anders. Jede Geste und jeder Befehl ist ein Rückgängig-Schritt („Clip dehnen“).
- Tests: AudioClipStretchTests (14).

## Gleichzeitiges Speichern unter Windows (05.12.2026)

- Fehler behoben: Liefen zwei Speichervorgänge auf dieselbe Datei gleichzeitig (Speichern und automatisches Sichern), konnte unter Windows einer mit „Zugriff verweigert“ scheitern – beide ersetzten die Zieldatei im selben Moment. Das Ersetzen geschieht jetzt je Datei nacheinander und wird bei kurzzeitigen Sperren (Virenscanner, Sicherungsprogramm) einige Male wiederholt. Gefunden vom Windows-Build.
- Test: Der Pad-Regler-Test wartet unter Last länger auf das verzögerte Nachziehen.

## Drum-Editor: Auswahl, Zwischenablage und Spur-Befehle (05.12.2026)

- Auswahl: Umschalt+Ziehen zieht einen Rahmen, Umschalt+Klick nimmt einen Schlag auf oder heraus, Strg+Klick auf den Zeilenkopf wählt alle Schläge eines Sounds, Strg+A alles, Esc hebt auf. Neues Werkzeug „Auswählen“ (V) neben „Malen“ (B): dort genügt Ziehen bzw. Klicken. Ausgewählte Schläge haben einen Rahmen, die Fußzeile zählt sie.
- Verschieben: ausgewählte Schläge ziehen – waagerecht in Schritten, senkrecht in andere Sounds; Alt oder Strg kopiert. Eine gestrichelte Vorschau zeigt das Ziel (rot, wenn es das Raster verlassen würde). Strg+Pfeile verschieben um einen Schritt bzw. Sound. Feine Verschiebung, Anschlag, Wahrscheinlichkeit, Wirbel und Panorama bleiben erhalten; was am Ziel liegt, wird ersetzt.
- Zwischenablage: Strg+C/X/V, Strg+D dupliziert direkt dahinter (auf ganze Schläge gerundet, der Clip wächst bei Bedarf), Entf löscht die Auswahl. Einfügen an der Markierung; Schläge eines Sounds landen in der Zeile der Markierung, sonst behält jeder seinen Sound; die Markierung rückt weiter. Funktioniert auch zwischen Clips und Drum-Spuren. Knöpfe dafür in der Werkzeugleiste.
- Werte-Spur: Beginnt das Zeichnen auf einem ausgewählten Schlag, ändern sich alle ausgewählten gemeinsam (Anschlag, Wahrscheinlichkeit, Panorama relativ; Verschiebung und Wirbel gleich).
- Zeilenkopf (Rechtsklick): Alle Schläge auswählen, Schläge verschieben nach …, kopieren nach …, Tauschen mit …, um einen Schritt nach links/rechts drehen, Takt bis zum Ende wiederholen (dieser Sound), Alle Schläge entfernen. Zeilenkopf auf eine andere Zeile ziehen verschiebt (Strg: kopiert) die Schläge.
- „Takt wiederholen“ in der Werkzeugleiste: kopiert den Takt an der Markierung bis zum Clip-Ende (alle Sounds).
- Jede Aktion ist ein eigener, benannter Rückgängig-Schritt. Neu: DrumPatternEditing (Musteroperationen am Clip), 9 Tests.

## Hintergrundarbeit nur auf Wunsch (04.12.2026)

- Diagnoseprotokoll standardmäßig aus (Einstellungen → Erweitert → „Ausführliches Diagnoseprotokoll“). Es schrieb bisher bei jedem Programmstart ungefragt mit – im aufrufenden Thread, mit Dateizugriff und Größenprüfung je Zeile, auch im UI-Thread. Eingeschaltet sammelt es die Zeilen jetzt und schreibt sie im Hintergrund; Fehler und Abstürze werden weiterhin immer festgehalten.
- Bild-Takt: Die Zeitmessung je Schritt (15 Schritte, 60-mal je Sekunde, jeweils mit neuem Text) entfällt bei ausgeschaltetem Protokoll ganz; ebenso die Texte für jede Plugin-Anfrage.
- Vorausberechnung standardmäßig aus. Sie hat bisher zweimal je Sekunde für jede Spur alle Noten, Effekte und Automationen in JSON übersetzt und eine Prüfsumme gebildet – im UI-Thread – und im Hintergrund Spuren gerendert. Bestehende Einstellungen werden einmal umgestellt; wer sie wieder einschaltet, behält sie.
- Mix-Assistent rechnet nur, wenn seine Vorschläge zu sehen sind (Mixer, einfacher Mix) oder der Smart Doctor auf „Immer“ steht. Bisher lief beim Abspielen zweimal je Sekunde eine Spektralanalyse jeder Spur, und alle zwei Sekunden wurde die Vorschlagsliste neu aufgebaut – auch in der Arrangement-Ansicht.
- Kontexthilfe: Die Mausabfrage läuft mit niedriger Priorität und überspringt die Trefferprüfung, solange die Maus stillsteht.
- Smart Doctor prüft viermal statt zehnmal je Sekunde; der Coach-Pegeltest läuft ohne LINQ und nur, bis er einmal bestanden ist.

## Gitarren-Effekte: Overdrive, Distortion, Verstärker, Wah (04.12.2026)

- Neu in „Effekt hinzufügen“ (nach „Sättigung“): Overdrive, Distortion, Verstärker und Wah – jeweils mit Anzeige in der Karte, Vorlagen, Automation, LFO und MIDI-Lernen wie die übrigen Effekte.
- Overdrive: weich übersteuert mit betonten Mitten; Charakter Warm, Mitten oder Offen; Antrieb, Klang, Pegel, Mischung. Ohne Antrieb ein sauberer Booster. Vorlagen: Klassischer Mitten-Drive, Sauberer Booster, Warmer Blues, Crunchiger Rhythmus.
- Distortion: harte Verzerrung; Dioden Silizium, Germanium (unsymmetrisch, weicher) oder LED (später, härter); „Tiefen“ bestimmt, wie viel Bass vor der Verzerrung bleibt. Vorlagen: Rock, Straffer Metal, Vintage-Germanium, LED-Crunch.
- Verstärker: Modelle Clean, Crunch, Lead (zweistufig) und Bass; Gain, Bässe, Mitten, Höhen, Präsenz, Master; Box 1×12, 2×12, 4×12 oder Aus; Mikrofon (in der Anzeige zur Mitte oder zum Rand ziehen); kleiner Raum. Die Vorstufe gleicht ihren Pegel selbst aus – mehr Gain wird nicht einfach lauter. Vorlagen: Britischer Crunch, Clean Jazz, Lead-Solo, High-Gain-Rhythmus, Bassverstärker, Verstärker ohne Box.
- Wah: Steuerung per Pedal-Regler (automatisieren oder MIDI-Regler zuweisen), per Hüllkurve (Auto-Wah: der Anschlag öffnet das Filter) oder im Takt; Bereich Klassisch, Tief (Bass) oder Weit; Resonanz, Bewegung, Mischung. In der Anzeige den Punkt zur Seite ziehen bewegt das Pedal; bei Hüllkurve und Takt zeigt violett, wo das Filter gerade steht.
- Die Verzerrer arbeiten mit vierfacher Überabtastung (wenig Aliasing). Rechenlast von Wah + Overdrive + Verstärker hintereinander: rund 2–3 % eines Kerns.
- Abweichung vom Entwurf: Die Box „Eigene IR“ (eigene Impulsantwort laden) fehlt noch; stattdessen gibt es „Aus“, dann kann der Faltungshall dahinter eine Box-Impulsantwort übernehmen.

## ARA: alte Ergebnisse bleiben unter Windows nicht liegen (04.12.2026)

- Fehler behoben: Nach jeder Änderung in einem ARA-Plugin entsteht eine neue Ergebnisdatei, die vorige wird gelöscht. Unter Windows war die vorige oft noch einen Moment geöffnet (Wiedergabe und Wellenform wechseln gerade), das Löschen scheiterte still, und die Datei blieb für immer im Aufnahme- bzw. Audio-Ordner liegen. Jetzt wird es in diesem Fall im Hintergrund noch bis zu zehn Sekunden lang versucht.
- Test zur Lebensdauer des Hauptmodells wartet bis zu fünf Sekunden auf Hintergrundaufgaben, bevor er eine Festhaltung meldet (im Windows-Build sporadisch zu früh).

## „Bitte warten“ bei Spur löschen, Rückgängig und Neuaufbau (04.12.2026)

- Löschen einer Spur und alle anderen Schritte, die das Projekt neu aufbauen (Spur hinzufügen, Busse anlegen und löschen, Routing, Sidechain, MIDI-Import, Master-Assistent, gespeicherten Stand wiederherstellen), zeigen jetzt eine Anzeige „bitte warten“ über dem Hauptfenster. Ihr Titel nennt den Schritt („Spur löschen“), darunter steht, dass das Projekt neu aufgebaut wird; eine Linie in der Akzentfarbe läuft.
- Ebenso Rückgängig und Wiederholen („Rückgängig: Spur löschen“) sowie das Laden eines Projekts (neues Projekt, Beispiele, Vorlagen, Spielplatz) mit dem Projektnamen.
- Die Anzeige läuft in einem eigenen Thread mit eigener Nachrichtenschleife. Deshalb erscheint und bewegt sie sich auch, während das Hauptfenster beschäftigt ist und selbst nichts zeichnen kann. Schnelle Schritte (unter einer Viertelsekunde) zeigen nichts; erscheint sie, bleibt sie mindestens knapp eine halbe Sekunde stehen. Bei „Bewegung reduzieren“ steht die Linie still.
- Mehrere ineinander laufende Vorgänge (Spur löschen → Projekt neu aufbauen → Projekt laden) zeigen eine einzige Anzeige mit dem Titel des äußersten.

## Windows-Build: Tests laufen auch unter Windows durch (04.12.2026)

- Fehler behoben: Liefen zwei Speichervorgänge desselben Projekts gleichzeitig (etwa Speichern nach dem Projekt-Assistenten und automatisches Speichern), nutzten beide dieselbe temporäre Datei. Unter Windows scheiterte dann einer mit „Datei wird von einem anderen Prozess verwendet“, und die Statuszeile meldete „Speichern fehlgeschlagen“. Jetzt hat jeder Speichervorgang seine eigene temporäre Datei; scheitert einer, bleibt keine Datei liegen.
- Windows-Build: Tests, die Rechenzeit messen, laufen jetzt allein statt parallel zu anderen Tests. Auf dem Build-Rechner mit wenigen Kernen lagen sie sonst weit über ihrem Budget, obwohl die Instrumente selbst nicht langsamer waren. Weil die geteilten Build-Rechner von GitHub zudem langsamer sind als ein Arbeitsrechner, gelten die Rechenzeit-Grenzen dort doppelt so großzügig (Umgebungsvariable AFMIXER_CPU_BUDGET_FACTOR); lokal bleiben sie unverändert.
- Tests, die beim Aufräumen eine noch geöffnete Datei löschen wollten (unter Windows nicht erlaubt), warten jetzt, bis die Hintergrundaufgabe sie freigibt. Der Test des Rückblick-Puffers von AF Pads verzahnt Schreiben und Lesen fest, statt auf zufällige Abläufe zu hoffen.

## Windows-Build auf GitHub (04.12.2026)

- Neue GitHub Action „Windows-Build“ (.github/workflows/windows-build.yml): Bei jedem Push auf master und jedem Pull Request wird die ganze Lösung unter Windows gebaut – auch die WPF-Oberfläche und die Audio-Anbindung – und die Tests laufen. Die Testergebnisse liegen 14 Tage als Artefakt „testergebnisse“ bereit.
- Fehler behoben: Nach der Umstellung auf Version 1.1.0 erwartete ein Test in AboutInfoTests noch „AF.MIXER 0.1.0“ in der kopierten Versionsangabe.

## Menü Projekt: „Zuletzt verwendete“ (02.12.2026)

- Das Untermenü unter „Öffnen …“ heißt jetzt „Zuletzt verwendete“ (bisher „Zuletzt geöffnet“) und bietet bis zu zehn Projekte an, das neueste zuerst.
- Die Einträge sind nummeriert; die Ziffer öffnet das Projekt direkt (1–9, 0 für das zehnte).
- Gleichnamige Projekte tragen ihren Ordner dahinter. Unterstriche im Projektnamen werden nicht mehr verschluckt.
- Wie bisher: fehlende Dateien sind ausgegraut, „Liste leeren“ steht am Ende.

## Effekt-Kette: MIDI-Effekte stehen vor dem Instrument (02.12.2026)

- Reihenfolge der Karten einer Spur: MIDI-Effekte → Humanizer → Groove → Arpeggiator → Instrument → Modulatoren → Effekte. Bisher stand das Instrument ganz links, obwohl die MIDI-Effekte es spielen und nicht seinen Klang verändern.
- Am Klang ändert sich nichts: Die Verarbeitung lief schon in dieser Reihenfolge, nur die Anzeige war anders.

## Mixer: Bus-Kanalzüge lassen sich auswählen (02.12.2026)

- Fehler behoben: Ein Klick auf den Kanalzug eines Gruppenbusses wählte ihn nicht aus – die Effekt-Kette zeigte weiter die zuletzt gewählte Spur. Jetzt zeigt sie nach dem Klick die Effekte des Busses, wie bei Spuren, Hall/Echo und Master.
- Der gewählte Bus (Gruppe, Hall, Echo) ist im Mixer wie eine gewählte Spur markiert (Akzent-Rahmen).
- Im Arrangement wählt ein Klick auf den Kopf einer Bus-Zeile den Bus ebenfalls für die Effekt-Kette.

## Clip-Launcher: Clips zwischen Spuren und Launcher ziehen (02.12.2026)

- Clip aus einer Spur des Arrangements auf einen Slot des Clip-Launchers ziehen: Eine Kopie landet im Slot, der Clip bleibt im Arrangement. Der Slot unter der Maus leuchtet als Ziel auf, wenn er passt (Noten-Clips nur auf Instrument-Spuren, Audio-Clips nur auf Audiospuren).
- Belegten Slot in eine Spur ziehen: Die Spur zeigt den Clip als Phantom an der Stelle, an der er landet (rastet am Raster ein, Alt schaltet das Raster aus) – genau wie beim Ziehen aus dem Browser. Der Slot bleibt belegt.
- Belegten Slot auf einen anderen Slot ziehen kopiert den Clip dorthin.
- Ein Klick ohne Bewegung startet den Clip wie bisher; jede Ablage ist ein Rückgängig-Schritt.

## ASIO: Fehlermeldung nennt, welche Abtastraten der Treiber selbst angibt (02.12.2026)

- Hintergrund: Der Treiber „Realtek ASIO“ hat auf die Frage „kannst du diese Rate?“ für 44,1 kHz mit Nein geantwortet; die ASIO-Bibliothek startet einen Treiber dann nicht. Die 48 kHz in der Auswahl stammten nur aus seiner Angabe, womit er gerade läuft.
- Neu: Lehnt ein ASIO-Treiber die Abtastrate ab, nennt die Meldung jetzt, mit welcher Rate er nach eigener Angabe läuft und welche Raten er bestätigt („rates it accepts: …“ oder „none“).
- Neu: Bestätigt der Treiber keine der üblichen Raten, versucht AF.MIXER zuerst die Rate, mit der er nach eigener Angabe läuft (statt 44,1 kHz).
- Das behebt den Start mit diesem Treiber noch nicht – es liefert die Angaben, um die Ursache einzugrenzen.
- Nicht prüfbar von hier: der Teil liegt im Audio-Projekt, das nur unter Windows gebaut wird; er ist auf Schreibfehler geprüft, nicht ausgeführt.

## Mixer im Detailbereich: Hintergrund wie die Geräte-Kette (02.12.2026)

- Der Mixer im Detailbereich hat jetzt denselben Hintergrund wie die Geräte-Kette. Die Vollansicht des Mixers bleibt unverändert.
- Nicht prüfbar von hier: das Aussehen. Kanalzüge und Flächen im Mixer behalten ihre eigenen Farben; nur die Fläche dahinter ist geändert.

## ASIO: Treiber, die nur eine Abtastrate können, starten mit dieser (02.12.2026)

- Zur Einordnung: Die Abtastrate ist nicht fest eingebaut. In den Audio-Einstellungen steht „Abtastrate“ mit den Raten, die der Treiber meldet; „Automatisch“ nimmt die Rate, auf die der Treiber gerade eingestellt ist.
- Neu: Startet ein ASIO-Treiber mit der gewünschten Rate nicht, versucht AF.MIXER der Reihe nach die übrigen Raten – zuerst 44,1 und 48 kHz – statt gleich auf das Windows-Standardgerät auszuweichen. Das hilft bei Treibern, die nur 44,1 kHz können, aber 48 kHz als möglich melden.
- Die Statuszeile nennt dann die Rate, mit der der Treiber läuft. Erst wenn keine Rate geht, weicht AF.MIXER wie bisher auf das Standardgerät aus und meldet den Grund.
- Nicht prüfbar von hier: echte ASIO-Treiber. Getestet ist der Ablauf mit einem nachgestellten Treiber, der 48 kHz ablehnt.

## Arranger: Song-Angaben neben der Songübersicht; Browser: Plugins und eigene Ketten getrennt (02.12.2026)

- Arranger mit Songübersicht: Die Tasten links (Zoom, Clip-Launcher, Folgen) stehen jetzt unten, mittig auf Höhe der Zeitleiste. Darüber – auf Höhe der Übersicht – stehen der Titel des Songs, die Spuren nach Art („8 Spuren · Instrumente 5 · Schlagzeug 1 · Audio 2“) und Länge, Tempo, Taktart und Tonart.
- Ohne Songübersicht ist die Zelle wie bisher nur so hoch wie die Zeitleiste und zeigt nur die Tasten.
- Browser → Plugins: Oben steht jetzt eine Zweier-Wahl „Plugins“ / „Eigene Ketten“ mit Anzahl, so wie „Alle / Favoriten / Eigene“ bei den Klängen. Die Filter „Alle, Favoriten, Effekte, Instrumente“ stehen darunter und sind nur bei „Plugins“ zu sehen – „Alle“ meint damit eindeutig alle Plugins.
- Bei „Eigene Ketten“ entfallen Filter und Prüf-Stand; ein kurzer Satz sagt, woher die Ketten kommen. Zurück bei „Plugins“ gilt wieder der zuletzt gewählte Filter.
- Nicht prüfbar von hier: das Aussehen beider Änderungen (nur auf Schreibfehler und Bindungen geprüft). Das Bild aus der Nachricht ist hier nicht angekommen; der Umbau folgt der Beschreibung.

## AF GMSynth, Teil 3: MIDI-Import mit den Klängen der Datei, Bank-Dateien ablegen (01.12.2026)

- Neu beim MIDI-Import: die Frage „Welche Klänge?“ mit „Klänge der Datei beibehalten (AF GMSynth je Kanal)“ oder „AF-Instrumente zuordnen“ (wie bisher). Die letzte Wahl ist beim nächsten Mal vorgewählt; Abbrechen importiert nichts.
- „Klänge beibehalten“: je Kanal entsteht eine AF-GMSynth-Spur mit Programm und Bank der Datei; Kanal 10 wird ein Schlagzeug-Set. Lautstärke (Controller 7), Panorama (10), Hall (91), Chorus (93) und der Bend-Bereich (RPN 0) werden übernommen. Spuren ohne Namen heißen nach ihrem Klang.
- Programmwechsel mitten im Stück werden zur Automation „Klang“ der Spur (gehaltene Stufen).
- Bankwahl: gelesen wird, wie die Datei es ansagt – GS-Reset, „XG ein“, „GM2 ein“ oder „GM ein“ am Anfang der Datei; ohne Ansage wie GS. Steht im Projekt eine feste Lesart (Editor, Stufe Profi), bleiben die Werte der Datei unverändert in der Spur.
- MIDI-Export: AF-GMSynth-Spuren schreiben Bank (Controller 0) und Programm; bei Schlagzeug die Nummer des Sets.
- Bank-Dateien ablegen: eine `.dls`-Datei aus dem Browser oder dem Explorer wird zur Klangbank des Projekts, die Spur zum AF GMSynth. Eine `.sf2`- oder `.sf3`-Datei auf einer AF-GMSynth-Spur ebenso; auf anderen Spuren lädt sie wie bisher der Sampler. Der Browser zeigt jetzt auch `.sf3` und `.dls`.
- Abweichung vom Entwurf: Die Import-Frage ist eine einfache Auswahlliste, nicht der gezeichnete Dialog mit Kanal-Tabelle. Beim Ablegen einer SF2-Datei wird nicht gefragt, sondern nach der Spur entschieden.
- Bekannt: Ein Programmwechsel per Automation wirkt wenige Millisekunden verzögert; beim ersten Gebrauch eines Klangs einer SF3-Bank kommt das Auspacken der Samples dazu.

## AF GMSynth, Teil 2: Editor mit Klangliste, Klangbank, Betriebsart und Favoriten (01.12.2026)

- Neu: eigener Editor für AF GMSynth nach dem Entwurf – links die 16 Klanggruppen, „Schlagzeug-Sets“ und „Favoriten“; in der Mitte die Klänge mit Nummer und Name, Variationen eingerückt darunter; rechts die Formung mit Schiebereglern (Name und Wert über dem Regler).
- Klangbank im Kopf: Auswahl aus Windows-Klangsatz, mitgelieferter Bank und zuletzt geladenen Dateien; „Bank laden …“ für SF2, SF3 und DLS. Die Bank gilt für das ganze Projekt und wird im Projekt gespeichert. Fehlt eine Bank-Datei, steht ein Hinweis im Editor, und es spielt die Vorgabe.
- Betriebsart im Kopf: „Modern“ oder „Wie Windows“ (ab Stufe Standard).
- Klang wählen: ein Klick wählt und spielt kurz an (abschaltbar). Pfeile für vorherigen/nächsten Klang, „Anspielen“, Suchfeld über alle Klänge. Beim Klangwechsel im Editor bleibt die Formung (Hall, Helligkeit, Transponieren …) erhalten.
- Schlagzeug-Sets: unter der Liste stehen die Schlaginstrumente des Sets mit Note und Name zum Anspielen.
- Favoriten: Stern an jedem Klang; die Favoriten stehen in einer eigenen Gruppe und werden in den Programmeinstellungen gemerkt.
- Formung: Hall, Chorus, „Effekte des Mixers benutzen“ (Hall und Chorus des Geräts aus), Helligkeit, Anschwellen, Ausklang, Lautstärke, Transponieren, Bend-Bereich, Portamento. Die Regler der Karte und des Editors sind dieselben und automatisierbar.
- Profi: Feinstimmung, Bank MSB/LSB, Lesart der Bankwahl (dem Absender folgen, GS, XG, GM2), Stimmen je Spur (32–512), „Bank darüberlegen …“ mit Bank-Stapel (oberste Bank gewinnt; nach oben legen, entfernen).
- Stufen: Einsteiger sehen Klangwahl, Hall, Helligkeit und Lautstärke; Standard zusätzlich Bank laden, Betriebsart, Chorus und den Abschnitt „Klang“; Profi alles.
- Abweichung vom Entwurf: „Im Sampler öffnen“ und die Anzeige der gerade klingenden Stimmen fehlen noch. „Effekte des Mixers benutzen“ schaltet die Geräte-Effekte aus, legt aber keine Sends an.
- Nicht prüfbar von hier: das Aussehen der neuen Ansicht – sie ist nur auf Schreibfehler und Bindungen geprüft, nicht gerendert.

## AF GMSynth, Teil 1: Klangerzeugung, Klangbänke und mitgelieferte Bank (01.12.2026)

- Neu: Instrument „AF GMSynth“. Es spielt einen der 128 General-MIDI-Klänge oder ein Schlagzeug-Set aus einer Klangbank – so wie der MIDI-Synthesizer in Windows, aber mit wählbarer Bank, bis zu 512 Stimmen, sauberer Interpolation sowie Hall und Chorus. Im Klangmenü stehen die 128 Klänge in ihren 16 Gruppen, danach die Schlagzeug-Sets.
- Klangbank: Es gibt eine Bank für das ganze Projekt. Vorgabe ist der Klangsatz von Windows (`gm.dls`); AF.MIXER liest ihn nur aus dem Windows-Ordner und kopiert ihn nicht. Fehlt er, spielt die mitgelieferte freie Bank.
- Mitgeliefert: eine freie General-MIDI-Bank (`Sounds\GM\FluidR3Mono_GM.sf3`, MIT-Lizenz, 23 MB) – der Klangsatz, den MuseScore 3.2 mitbrachte. Die neuere „MuseScore_General“ aus dem Konzept liegt nicht auf GitHub und war von hier aus nicht zu laden; wer sie hat, kann sie später als eigene Bank laden.
- Formate: SoundFont 2 (`.sf2`), komprimierte SoundFonts (`.sf3`, Ogg Vorbis über NVorbis, MIT) und DLS (`.dls`). Der Sampler lädt jetzt ebenfalls `.sf3`.
- SoundFonts: zusätzlich gelesen werden Hall- und Chorus-Anteil, Vibrato und die zweite Hüllkurve (Filter, Tonhöhe). Eigene Modulatoren einer Datei werden nicht ausgewertet; es gelten die Standard-Modulatoren (Anschlag, Modulationsrad, Hall, Chorus).
- Regler auf der Geräte-Karte, alle automatisierbar: Hall, Chorus, Helligkeit, Ausklang, Anschwellen, Lautstärke und „Klang“ (Programm 1–128). Eine Automation auf „Klang“ ist ein Programmwechsel mitten im Stück.
- Betriebsarten (im Projekt gespeichert, Bedienung folgt in Teil 2): „Modern“ und „Wie Windows“ (32 Stimmen, gedeckter Klang wie bei 22 kHz, keine Effekte).
- Schlagzeug-Sets des AF GMSynth gelten überall als Schlagzeug: Namen der Schlaginstrumente in der Pianorolle, Kanal 10 beim MIDI-Export, keine Tonart-Hilfen. Der MIDI-Export schreibt das gewählte Programm.
- Noch nicht in diesem Teil: der eigene Editor (Bank laden, Klangliste, Betriebsart), der MIDI-Import „Klänge beibehalten“ und das Stapeln von Bänken. Bis dahin öffnet sich die allgemeine Reglerliste.
- Nicht prüfbar von hier: der echte Klangsatz von Windows. Der DLS-Leser ist mit selbst erzeugten DLS-Dateien getestet, die mitgelieferte Bank mit der echten Datei.

## Mixer: Effekt-Displays laufen auch unter dem Mixer (01.12.2026)

- Behoben: In der Mixer-Ansicht standen die Displays der Effekte in der Geräte-Kette still (z. B. der Graph des Limiters, Pegelreduktion, Spektrum, wandernde Punkte). Sie wurden nur erneuert, wenn die Geräte-Kette im Dock des Arrangements oder im eigenen Vollbild zu sehen war – die Geräte-Kette unter dem Mixer fehlte in dieser Bedingung.

## LFO im Mixer: Anzeige an den Reglern, Effektregler kehren zurück (01.12.2026)

- Neu: Führt ein LFO der Effekt-Kette einen Regler, zeigt der Regler den gerade klingenden Wert – wie bei den Reglern der Instrumente. Panorama und Sends im Mixer sowie die Drehregler der Effekte bekommen einen wandernden Punkt in der Modulationsfarbe mit feiner Spur zum eingestellten Wert; der Fader zeigt eine Marke am Schlitz. Der Regler selbst bleibt auf dem eingestellten Wert stehen.
- Die Anzeige verschwindet, sobald das Ziel entfernt, der LFO ausgeschaltet oder gelöscht wird.
- Behoben: Ein Effektregler, den ein LFO (oder eine Automationskurve) geführt hatte, blieb nach dem Entfernen des Ziels auf dem zuletzt gespielten Wert stehen. Er springt jetzt auf den eingestellten Wert zurück.
- Geprüft und mit Tests abgesichert: Nach dem Entfernen des Ziels „Lautstärke“ bzw. nach dem Löschen des LFO ist der Pegel der Spur wieder gleichmäßig; dasselbe gilt für Regler des Instruments. Der gemeldete Fehler ließ sich auf diesem Weg nicht nachstellen – siehe Prüfpunkte 4 und 5.

## Loops: Art und Stil beim Umbenennen zuweisen (01.12.2026)

- „Umbenennen …“ bei eigenen Loops fragt jetzt nach Name, Art (Schlagzeug, Bass, Tasten …) und Stil (Pop, House …). Danach finden die Filter „Art“ und „Stil“ auch eigene Loops; „Keine Angabe“ nimmt die Zuweisung zurück.
- Art und Stil lassen sich auch ändern, ohne den Namen zu ändern – auch bei einem Loop, der im Projekt verwendet wird (nur sein Name bleibt dann). Die Zuweisung wird in den Einstellungen gemerkt und zieht beim Umbenennen mit der Datei um.
- Die kurze Eingabe (Name) kann jetzt Auswahlfelder unter dem Textfeld zeigen.
- Tests: Der Test „keine Speicheranforderung auf dem Audio-Thread“ misst jetzt bis zu dreimal mit kurzer Pause. Mitten in einem großen Testlauf war der Code der Wiedergabe manchmal noch nicht fertig optimiert, und der Test schlug dann fehl, obwohl er allein bestand.

## Busse: zuordnen im Spurkopf, umbenennen, Farbe (01.12.2026)

- Kontextmenü des Spurkopfs im Arrangement: neues Untermenü „Einem Bus zuordnen“ mit „Neuer Bus“ (legt einen Bus an und leitet die Spur hinein), je vorhandenem Bus einem Eintrag (der aktuelle ist abgehakt) und „Kein Bus (Master)“.
- Kontextmenü eines Busses (Kanalzug im Mixer, Bus-Zeile im Arrangement): „Umbenennen …“ und „Farbe“ mit der Farbpalette der Spuren. Der neue Name erscheint überall (Mixer, Arrangement, Ziele der Spuren, Geräte-Kette); beides lässt sich rückgängig machen.
- Auch die Effekt-Busse (Hall, Echo und eigene) lassen sich über ihr Kontextmenü umbenennen; eine eigene Farbe haben sie nicht.

## Bildschirm-Keyboard: automatisch, alle Tasten beschriftet, Akkord-Spieler (01.12.2026)

- Findet AF.MIXER beim Start kein MIDI-Keyboard, ist das Bildschirm-Keyboard von Anfang an eingeblendet (es lässt sich wie bisher schließen; mit angeschlossenem MIDI-Keyboard bleibt es aus).
- Alle Tasten sind dezent beschriftet: weiße Tasten mit ihrem Namen (im Deutschen H und B), schwarze klein mit C♯, E♭ usw.; die C tragen weiter ihre Oktave, das mittlere C ist hervorgehoben. Bei sehr schmalen Tasten entfallen die Namen.
- Neu für Einsteiger: der Akkord-Spieler rechts neben der Klaviatur. Sieben Felder zeigen die Akkorde der Tonart des Projekts (Name, Stufe, Zifferntaste); der Grundakkord ist gerahmt. Ein gehaltenes Feld klingt, bis man loslässt – mit der Maus (auch gleitend) oder den Zifferntasten 1 bis 7.
- Schalter „Ein Finger“ (anfangs an): Jede Taste der Klaviatur spielt den passenden Akkord der Tonart auf diesem Ton statt eines einzelnen Tons, mit der Maus wie mit der Computer-Tastatur.
- Der Akkord-Spieler folgt der Tonart des Projekts und der Stufe; alles Gespielte wird wie bisher aufgenommen.

## Browser: neue Filter für Klänge und Loops (01.12.2026)

- Klänge und Loops: Statt der vielen Chips gibt es eine Dreier-Wahl „Alle · Favoriten · Eigene“ mit Trefferzahlen und darunter zwei Auswahlfelder nebeneinander. Die Filter lassen sich kombinieren (z. B. Favoriten eines Instruments).
- Klänge: Felder „Instrument“ und „Art“. Die Art (Bass, Lead, Fläche, Tasten, Orgel, Gezupft, Bläser & Streicher, Glocken & Mallets, Sequenz & Bewegung, Schlagzeug, Effekte, Klassiker, Sonstige) gilt über alle Instrumente hinweg und ergibt sich aus der Gruppe des Klangs in seinem Instrument; Klangbänke klassischer Geräte stehen unter „Klassiker“.
- Loops: Felder „Art“ und „Stil“ (Musikrichtung der mitgelieferten Loops; bisher nur über die Suche). „Einfügen als“ hat eine eigene beschriftete Reihe.
- Jeder Eintrag der Auswahlfelder zeigt, wie viele Treffer er mit den übrigen Filtern hätte; Einträge ohne Treffer stehen blass. Ein Feld, das einschränkt, ist in der Akzentfarbe gerahmt. Über der Liste stehen die Trefferzahl und – wenn ein Feld gesetzt ist – „Filter zurücksetzen“.
- Die Zeile eines Klangs zeigt Instrument und Art („AF Mono · Bass“); die Suche findet auch die Art.

## Browser: Ziehen zeigt die Ablageflächen (01.12.2026)

- Wird ein Eintrag aus dem Browser gezogen (Klang, Loop, Datei, Plugin, eigene Kette), tritt das ganze Fenster hinter einen dunklen Schleier zurück. Hell bleiben der Browser und alle Flächen, die den Eintrag annehmen: die Spurzeilen und der freie Bereich darunter (neue Spur), für Loops und Dateien die Slots des Launchers, für Plugins und Ketten die Ablagefläche in der Geräte-Kette.
- Jede Ablagefläche hat einen gestrichelten Rahmen in der Akzentfarbe; die Fläche unter dem Zeiger bekommt einen durchgezogenen Rahmen und eine leichte Tönung. Phantom-Clip und Einfügemarke erscheinen wie bisher.
- Die Darstellung liegt als Schicht über dem Fenster und endet beim Ablegen oder Abbrechen; am Ablegen selbst hat sich nichts geändert.

## Browser: Umbenennen, Ketten sofort sichtbar, „Kette speichern“ (01.12.2026)

- Eigene Loops und eigene Ketten lassen sich im Browser umbenennen (Knopf „Umbenennen …“ auf der Karte des gewählten Eintrags). Die Datei wird umbenannt; nichts wird überschrieben. Ein Loop, der im offenen Projekt verwendet wird, behält seinen Namen; ein Favorit bleibt Favorit.
- Behoben: Eine in den Browser gezogene Kette erschien erst nach einem Wechsel des Bereichs. Ursache war eine an der falschen Stelle stehende Zeile – die Liste erfuhr vom Speichern erst, nachdem einmal ein Plugin auf eine Spur gelegt worden war.
- Geräte-Kette im Dock: Statt „Vollbild“ steht im Kopf „Kette speichern“. Der Knopf speichert alle Effekte des gezeigten Kanals unter Plugins › „Eigene Ketten“, öffnet den Browser dort und wählt den neuen Eintrag. (Das Vollbild der Geräte-Kette bleibt über das Menü „Ansicht“ erreichbar.)
- Loops: Der Schalter „Passt zu …“ hatte ohne eigene Audio-Loops keine Wirkung, weil mitgelieferte Loops immer in der Projekttonart erklingen und deshalb alle passen. Er erscheint jetzt nur noch, wenn es eigene Audio-Loops gibt, die er aussortieren kann.

## Audio-Editor: Abschnitt „Clip“ heißt „Basiswerte“ (01.12.2026)

- Der zweite Abschnitt im linken Bereich des Audio-Editors heißt „Basiswerte“ statt „Clip“, damit in der Ebene „Clip“ nicht zweimal dieselbe Überschrift untereinander steht.

## Audio-Editor: linker Bereich als aufklappbare Abschnitte (01.12.2026)

- Linker Bereich des Audio-Editors neu aufgebaut (Entwurf „Variante B“): vier aufklappbare Abschnitte – die gewählte Ebene (in der Akzentfarbe getönt, wechselt mit der Wahl im Kopf), Clip, Wiedergabe und ARA-Plugin. Zugeklappt zeigt die Kopfzeile die wichtigsten Werte (z. B. Zahl der Töne, Pegel und Tonhöhe, „0 von 3 an“, Name des Plugins).
- Bei allen Schiebereglern stehen Beschriftung (links) und Wert (rechts) über dem Regler, der die volle Breite nutzt; Auswahlfelder haben ihre Beschriftung ebenfalls darüber. Dadurch werden keine Texte mehr abgeschnitten, und alle Regler beginnen an derselben Kante.
- Dateiname und Originaltempo stehen oben unter dem Namen des Clips; die Schalter (weiche Blenden, Projekttempo, rückwärts) haben den eigenen Abschnitt „Wiedergabe“.
- ARA-Plugin: Hauptknopf und Stand oben, darunter die beiden Schalter, zuletzt die seltenen Befehle (neu berechnen, neu starten, entfernen). In der Ebene „Plugin“ klappt der Abschnitt von selbst auf.
- Aufgeklappt sind anfangs Ebene und Clip; der Stand gilt für Dock und große Ansicht.

## Audio-Editor: Kopf, linker Bereich und Griffe überarbeitet (01.12.2026)

- Behoben: Im Kopf des Audio-Editors war das gewählte Werkzeug und die gewählte Ebene oft nicht hervorgehoben (z. B. „Plugin“ nach „Editor öffnen“). Ursache: Der Editor existiert zweimal im Fenster (Dock und große Ansicht), und beide teilten sich dieselben Optionsgruppen, sodass die eine Ansicht der anderen die Auswahl nahm.
- Werkzeuge Zeiger, Bereich, Schere und Pinsel haben Symbole wie in der Piano-Rolle (Name in der Hilfe und für Bildschirmleser).
- „Alleine hören“ ist so hoch wie die Schaltflächen daneben.
- Linker Bereich: von Anfang an breiter (288 statt 232 Pixel) und über einen Trenner in der Breite ziehbar (220 bis 560 Pixel); die Breite gilt für Dock und große Ansicht.
- ARA-Plugin: eigener eingelassener Block mit Überschrift; Stand und Schalter sind durch eine Linie abgesetzt.
- Ebene „Clip“: Die Blenden haben oben Dreiecke als Griffe (16 Pixel, mit größerer Fläche zum Greifen) statt der kleinen Quadrate; beim Ziehen sind sie gefüllt.
- Ebene „Pegel“: Über der Linie erscheint ein gefüllter Punkt genau dort, wo ein Klick einen neuen Punkt setzt (auf dem Raster, mit Alt frei).
- Ebene „Tonhöhe“: „Noten aus Audio“ heißt jetzt „Audio zu MIDI“ (auch im Hilfetext).

## ARA: Plugin-Oberfläche bleibt während der Wiedergabe bedienbar (01.12.2026)

- Bearbeiten im ARA-Plugin (z. B. Melodyne) während der Wiedergabe: Das Plugin erfährt die Abspielstelle jetzt etwa 25-mal je Sekunde statt in jedem Audio-Block (bisher über 100-mal je Sekunde). Jede neue Stelle ließ das Plugin seine Anzeige neu aufbauen, wodurch seine Oberfläche beim Ziehen von Noten ruckelte.
- Sprünge (Schleifenanfang, Klick in die Zeitleiste) und das Anhalten werden weiterhin sofort gemeldet.

## ARA: Editor-Instanz ohne laufende Wiedergabe, sicherer Hänger wird beendet (01.12.2026)

- Ursache eingegrenzt (Host-Protokoll): Bei laufender Wiedergabe blieb der Audio-Thread dauerhaft in einem Rechenaufruf der Editor-Instanz von Melodyne stehen; danach stand auch dessen Oberfläche.
- Die Editor-Instanz bekommt weiterhin die Stelle in der Aufnahme, aber nie mehr „Wiedergabe läuft“. Den Clip spielt AF.MIXER wie bisher selbst aus dem gerechneten Ergebnis; aus dem Plugin kommt nur das Anspielen beim Bearbeiten.
- Stehen Hauptthread und Audio-Thread des Plugins zugleich, beendet AF.MIXER den Plugin-Prozess selbst (Protokoll: „ended by AF.MIXER because it hung“). Ein offener Dialog im Plugin löst das nicht aus.

## ARA: Diagnose bei stehendem Plugin, Senden entkoppelt, „Plugin neu starten“ (01.12.2026)

- Plugin-Host schreibt Meldungen an AF.MIXER in einem eigenen Sende-Thread: Kein Aufruf aus dem Plugin und kein Schritt des Hauptthreads wartet mehr auf die Leitung.
- Eigenes Host-Protokoll `diagnose-host.txt` neben `diagnose.txt`, unabhängig von der Leitung: Stillstand des Hauptthreads (ab 2 s, wiederholt), Zustand des Sendens, Wünsche des Plugins (Transport, Neustart) und Betriebsart der ARA-Sitzung.
- AF.MIXER fragt das Plugin alle 2 s nach einem Lebenszeichen. Bleibt es zweimal aus, steht im Protokoll, ob der Audio-Thread noch läuft und welche Threads des Plugin-Prozesses rechnen oder warten; im Audio-Editor erscheint „Das Plugin antwortet nicht“.
- Neuer Knopf „Plugin neu starten“ im Bereich „ARA-Plugin“: beendet das Plugin auch dann, wenn es nicht mehr antwortet; Bearbeitung und Ergebnis bleiben.
- Protokollzeile beim Öffnen nennt Echtzeit an/aus und die Prozessnummer des Hosts.

## Plugin-Host: Stillstand mit Melodyne beim Mitlaufen in Echtzeit (30.11.2026)

- Nach Meldung: Melodyne blieb nach kurzer Zeit stehen, wenn während der Wiedergabe bearbeitet wurde – auch im eigenen Fenster. Der Stillstand lag im Plugin-Prozess (AF.Mixer.PluginHost).
- Gefundene Schwachstelle im Plugin-Host: Meldet ein Plugin eine geänderte Latenz, hat der Host das Plugin bisher sofort – noch mitten im Aufruf des Plugins – angehalten und neu gestartet und dabei ohne Zeitgrenze gewartet, bis der Audio-Thread das Rechnen verlassen hat. Hält das Plugin in diesem Moment eine Sperre, die auch sein Rechnen braucht, warten beide endlos aufeinander. Vor dem Mitlaufen in Echtzeit gab es bei ARA keinen laufenden Audio-Thread, deshalb trat das erst jetzt auf.
- Jetzt wird ein solcher Neustart nur vorgemerkt und ausgeführt, wenn das Plugin aus seinem Aufruf zurückgekehrt ist. Das Warten auf den Audio-Thread hat überall eine Zeitgrenze; gelingt es nicht, wird der Neustart ausgelassen und im Protokoll vermerkt. Das gilt für alle VST3-Plugins, nicht nur für ARA.
- Neuer Schalter „In Echtzeit mitlaufen“ im Bereich „ARA-Plugin“ (Voreinstellung: an). Ausgeschaltet arbeitet das Plugin wieder genau wie in der ersten, bestätigten ARA-Fassung: eine Instanz, die nur nach einer Änderung rechnet – ohne mitlaufende Abspielposition und ohne Anspielen. Das ist der sichere Ausweg, falls ein Plugin das Mitlaufen nicht verträgt.
- Wächter im Plugin-Host: Bleibt dessen Hauptthread länger als vier Sekunden stehen, steht im Protokoll, an welcher Stelle (im Plugin-Editor, in einem Befehl, beim Neustart …) und ob der Audio-Thread gerade im Plugin rechnet.

## Projekt öffnen: sichtbare Rückmeldung (30.11.2026)

- Beim Öffnen eines Projekts erscheint jetzt mittig über dem Hauptfenster eine kleine Anzeige „Projekt wird geöffnet“ mit dem Namen des Projekts und einer laufenden Linie in der Akzentfarbe. Der Mauszeiger zeigt „bitte warten“, die Statuszeile nennt das Projekt und meldet danach „Geöffnet: …“.
- Die Anzeige läuft – wie der Startbildschirm – in einem eigenen Thread: Die Linie bewegt sich auch, während AF.MIXER Instrumente, Plugins und Audio des Projekts aufbaut.
- Sie erscheint erst, wenn das Öffnen länger als eine Viertelsekunde dauert (kleine Projekte blitzen nicht auf), und bleibt dann mindestens kurz stehen. Mit „Bewegung reduzieren“ steht die Linie still.
- Gilt für alle Wege: Menü „Öffnen“, „Zuletzt geöffnet“, Startseite, Doppelklick auf eine Projektdatei bei laufendem Programm. Beim Programmstart zeigt weiterhin der Startbildschirm, dass geladen wird.
- Schlägt das Öffnen fehl, verschwindet die Anzeige, und die Statuszeile nennt den Grund.

## ARA im Dock: Hänger beim Bearbeiten während der Wiedergabe (30.11.2026)

- Behoben (nach Meldung): Wurde in Melodyne eine Note verschoben, während die Wiedergabe lief, blieb AF.MIXER stehen („Keine Rückmeldung“), der Ton lief weiter.
- Wahrscheinliche Ursache: Solange der Editor im Dock sitzt, hat AF.MIXER dessen Größe bei jedem Bildaufbau neu an den Plugin-Prozess gemeldet – beim Abspielen also laufend – und jedes Mal auf dessen Antwort gewartet. War das Plugin gerade beschäftigt (Note ziehen, Ergebnis rechnen), wartete die Oberfläche von AF.MIXER mit.
- Jetzt wartet die Oberfläche von AF.MIXER an keiner Stelle mehr auf den Plugin-Prozess: Die Größe wird nur noch gemeldet, wenn sie sich ändert, und ohne auf die Antwort zu warten; Einbetten und Schließen des Editors gehen als Aufträge ohne Warten hinaus.
- Der eingebettete Editor fragt bei Mausklicks nicht mehr beim Fenster von AF.MIXER nach.
- Vorsicht auf der Plugin-Seite: Während das Ergebnis gerechnet wird, pausiert das Mitlaufen in Echtzeit für diesen Moment (die Abspielposition im Plugin bleibt so lange stehen), damit Rechnen und Echtzeit nie gleichzeitig im selben Plugin laufen.
- Für die Fehlersuche stehen Beginn und Dauer jedes Rechnens im Protokoll (Zeilen mit „ARA“ in %LOCALAPPDATA%\AF.MIXER\diagnose.txt).

## Audio-Editor: Takes in Zeilen, Comping durch Ziehen (30.11.2026)

- Neue Ebene „Takes“ im Audio-Editor (erscheint, sobald ein Clip mehrere Takes hat): Alle Takes liegen untereinander, jeder in seiner Zeile mit eigener Wellenform und Namen. Was gerade spielt, ist in der Akzentfarbe getönt und kräftig, der Rest blass.
- Comping durch Ziehen: In einer Zeile über eine Strecke ziehen, und dort spielt dieser Take. Davor und danach bleibt alles, wie es war; gleiche Nachbarn verschmelzen. Die Stellen rasten auf das Raster, mit Alt frei.
- Klick in eine Zeile wählt den Take für den Abschnitt unter der Maus (zwischen zwei Wechseln), Doppelklick für den ganzen Clip. „Ein Take durchgehend“ hebt die Zusammenstellung auf.
- Jede Änderung ist ein Rückgängig-Schritt. Die bisherigen Befehle im Inspektor (Comp teilen, Bereich einem Take zuweisen) arbeiten an denselben Daten weiter.
- Unverändert: Die anderen Ebenen (Pegel, Tonhöhe, Reparaturen, ARA) arbeiten an dem Take, der bei den Clip-Werten gewählt ist; „Schreibe“ bleibt für zusammengesetzte Clips gesperrt.

## Audio-Editor: „Im Takt“, Dehn-Art, Tonhöhenkurve, Pinsel im Spektrum (30.11.2026)

- „Im Takt“ (neue Schaltfläche in der Werkzeugleiste des Audio-Editors): sucht die Anschläge der Aufnahme und rückt sie in einem Schritt auf das Sechzehntel-Raster des Stücks. Ein einzelner Rückgängig-Schritt; nachstellen lässt sich das Ergebnis in der Ebene „Timing“.
- Dehn-Art je Clip (Ebene „Timing“): „Automatisch“ (wie bisher), „Rhythmisch“ (kurze Fenster – Anschläge bleiben knackig), „Tonal“ (lange Fenster – gehaltene Töne bleiben ruhig) und „Wie Tonband“ (ohne Dehnen: schneller heißt höher). Wirkt, wenn der Clip dem Tempo folgt oder Marker hat.
- Ebene „Tonhöhe“: In jedem Ton-Balken liegt jetzt der feine Verlauf der Tonhöhe als Linie (Vibrato, Anschleifen). Er wandert mit, wenn der Ton korrigiert wird.
- Ebene „Spektrum“: neues Werkzeug „Pinsel“. Eine Störung übermalen – etwa ein Quietschen, das in der Tonhöhe wandert –, beim Loslassen wird das Übermalte abgeschwächt (Betrag wie beim Rahmen unter „Um“). „Pinselgröße“ stellt Höhe und Breite ein; die Spur wird beim Malen so dick gezeigt wie der Pinsel. Jeder Strich ist eine Reparatur und ein Rückgängig-Schritt.

## ARA: Editor im Dock und Mitlaufen in Echtzeit (30.11.2026)

- Der Editor eines ARA-Plugins (z. B. Melodyne) erscheint jetzt im Dock: im Audio-Editor an Stelle der Wellenform, als neue Ebene „Plugin“. „Mit Plugin bearbeiten“ bzw. „Editor öffnen“ wählt diese Ebene; die anderen Ebenen (Clip, Pegel, Timing, Tonhöhe, Spektrum) bleiben einen Klick entfernt, der Editor des Plugins bleibt dabei offen. „Editor schließen“ kehrt zur Wellenform zurück.
- Einstellbar: Im Bereich „ARA-Plugin“ gibt es den Schalter „Editor im Dock zeigen“ (Voreinstellung: an). Ausgeschaltet öffnet sich der Editor wie bisher in einem eigenen Fenster. Beim Umschalten wird ein offener Editor geschlossen und erscheint beim nächsten Öffnen am neuen Ort.
- Das Plugin läuft jetzt in Echtzeit mit: Die Abspielposition bewegt sich im Editor des Plugins, solange die Wiedergabe durch den Clip läuft – auch bei gedehnten Clips an der richtigen Stelle der Aufnahme. Bei angehaltener Wiedergabe folgt sie dem Abspielzeiger.
- Was der Editor des Plugins hören lässt – etwa das Anspielen einer Note beim Anklicken oder Ziehen –, ist jetzt zu hören (direkt auf dem Ausgang, mit einer Blocklänge Verzögerung).
- Unverändert: Im Mix spielt das gerechnete Ergebnis des Plugins; nach jeder Änderung wird es neu gerechnet. Reparaturen, Tonhöhe, Timing, Pegelkurve und Blenden wirken darauf.
- Technik: Zwei Instanzen des Plugins teilen sich das ARA-Dokument. Die eine trägt den Editor und rechnet in Echtzeit im Takt der Wiedergabe (alle Rollen, ohne Wiedergabe-Bereich – sie gibt nur aus, was der Editor hören lässt); die andere rechnet nicht in Echtzeit das Ergebnis (Rolle Wiedergabe). Das Editor-Fenster gehört weiter dem Plugin-Prozess und wird nur in die Oberfläche eingehängt: Stürzt das Plugin ab, läuft AF.MIXER weiter.
- Grenzen: Die Abspielposition im Plugin gilt für den gewählten Clip (bei Kopien und Teilen für den gewählten, sonst den ersten). Bei rückwärts gespielten Clips läuft sie nicht mit. Tastenkürzel gehen an das Plugin, solange der Mauszeiger zuletzt in seinem Editor geklickt hat.

## ARA: Clips mit einem ARA-Plugin bearbeiten (30.11.2026)

- Audio-Clips lassen sich mit einem ARA-Plugin (VST3, ARA 2 – z. B. Melodyne) bearbeiten. Im Audio-Editor gibt es dafür links unten den Bereich „ARA-Plugin“: Plugin wählen, „Mit Plugin bearbeiten“. Der Clip (genauer: die Aufnahme des aktiven Takes) wird an das Plugin gebunden, und dessen Editor öffnet sich in einem eigenen Fenster.
- Das Plugin sieht die ganze Aufnahme ohne Einspielen. Nach jeder Änderung rechnet es das Ergebnis; AF.MIXER spielt dieses Ergebnis an Stelle der Aufnahme. Das dauert je nach Länge einen Moment; die Statuszeile im Bereich „ARA-Plugin“ zeigt, was gerade läuft (Analyse, Rechnen).
- Die Aufnahme selbst bleibt unverändert. Der Stand des Plugins und die Datei mit dem Ergebnis werden mit dem Projekt gespeichert; nach dem Laden spielt das Ergebnis sofort, und „Editor öffnen“ setzt die Bearbeitung an derselben Stelle fort.
- Reparaturen, Tonhöhe, Timing, Pegelkurve, Pegel und Blenden wirken auf das Ergebnis des Plugins. Wellenform, Spektrum und Tonhöhen-Ebene zeigen das Ergebnis.
- „Neu rechnen“ rechnet das Ergebnis auf Wunsch sofort; beim Schließen des Editors wird geprüft, ob sich etwas geändert hat. „ARA entfernen“ (rückgängig machbar) spielt wieder die Aufnahme. „Schreibe“ macht das Ergebnis endgültig.
- Start, Stopp und Sprung im Editor des Plugins steuern den Transport von AF.MIXER.
- Das Plugin läuft wie alle Plugins in einem eigenen Prozess: Stürzt es ab, läuft AF.MIXER weiter, das letzte Ergebnis spielt weiter, und „Editor öffnen“ startet das Plugin mit dem letzten Stand neu.
- Kopien und Teile eines gebundenen Clips teilen sich dieselbe Bearbeitung.
- Grenzen dieser Fassung: Der Editor des Plugins ist ein eigenes Fenster, nicht im Dock. Gerechnet wird nach der Änderung, nicht in Echtzeit – deshalb läuft die Abspielposition im Editor des Plugins nicht mit, und das Anspielen einzelner Noten im Plugin ist nicht zu hören. Rückgängig für die Bearbeitung selbst bietet das Plugin in seinem Editor; Strg+Z in AF.MIXER nimmt nur Binden und Lösen zurück. Nur VST3, nur ARA 2.
- Technik: ARA-Host im Plugin-Prozess (Dokument mit einer Audioquelle, einer Bearbeitung und einem Wiedergabe-Bereich über die ganze Aufnahme; Instanz in den Rollen Wiedergabe, Bearbeitung und Ansicht; Rechnen im Offline-Modus). Strukturen nach ARA_API (Celemony, Apache-Lizenz 2.0).

## ARA, Stufe 1: Erkennung (29.11.2026)

- Erste Stufe der ARA-Unterstützung (ARA = das Plugin sieht die ganze Aufnahme statt nur des laufenden Signals, z. B. Melodyne): Bei der Plugin-Suche wird für jedes VST3-Plugin geprüft, ob es ARA anbietet. ARA-Plugins tragen im Plugin-Browser den Zusatz „· ARA“.
- Gelesen werden: unterstützte ARA-Generationen, Name, Hersteller, Version, was das Plugin aus dem Audio erkennen kann (Noten, Tempo, Tonart …) und was es bei der Wiedergabe selbst übernimmt (Dehnen, Blenden). Diese Angaben braucht die nächste Stufe.
- Die Plugin-Liste wird einmal neu geprüft (neuer Prüfstand), damit vorhandene Plugins die Kennzeichnung bekommen.
- Noch nicht enthalten: Clips mit einem ARA-Plugin bearbeiten. Das folgt in den Stufen 2 bis 4 (Clip binden und über das Plugin abspielen, Editor des Plugins im Dock, Stand im Projekt speichern).
- Grundlage: ARA_API von Celemony (Apache-Lizenz 2.0); Aufbau der Strukturen gegen die Original-Header geprüft.

## Audio-Editor, Schritt 5: Spektrum, Reparatur, „Schreibe“ (29.11.2026)

- Neue Ebene „Spektrum“ im Audio-Editor: die Aufnahme als Bild – Zeit von links nach rechts, Tonhöhe von unten (tief) nach oben (hoch), kräftige Farbe = laut. Die Farben folgen Akzentfarbe und Design (dunkel bzw. „Papier“).
- Abschwächen: Im Spektrum einen Rahmen aus Zeit und Tonhöhe ziehen und „Abschwächen“ wählen (−3 … −60 dB). Nur dieser Bereich wird leiser – etwa ein Husten, ein Quietschen oder ein Brummton.
- Reparaturen: „Knackser entfernen“, „Übersteuerung reparieren“ (abgeschnittene Spitzen werden wiederhergestellt) und „Rauschen mindern“ (das Rauschprofil wird aus den leisesten Stellen der Aufnahme gewonnen) – jeweils für den markierten Bereich, ohne Markierung für den ganzen Clip. Stärke einstellbar.
- Alle Reparaturen bleiben rückgängig: Sie werden beim Abspielen eingerechnet, nicht in die Datei geschrieben. „Letzte zurück“ und „Alle Reparaturen entfernen“; das Spektrum zeigt das Ergebnis.
- Neue Schaltfläche „Schreibe“ in der Werkzeugleiste des Audio-Editors: rechnet den Clip so, wie er klingt (Reparaturen, Tonhöhe, Timing, Pegelkurve), in eine neue Audiodatei und setzt den Clip darauf. Nach einer Rückfrage; danach ist der Verlauf leer – der Schritt lässt sich nicht rückgängig machen. Die ursprüngliche Datei bleibt auf der Festplatte; Pegel und Blenden des Clips bleiben einstellbar. Für Clips, die aus mehreren Takes zusammengesetzt sind, ist „Schreibe“ gesperrt.
- Reihenfolge der Verarbeitung: Reparaturen → Tonhöhe → Timing/Transponieren → Pegelkurve → Pegel und Blenden.

## Audio-Editor, Schritt 4: Tonhöhe (29.11.2026)

- Neue Ebene „Tonhöhe“ im Audio-Editor (für einstimmiges Material: Gesang, Bass, Solo-Instrument). Die Aufnahme wird im Hintergrund nach Tönen durchsucht; die Töne liegen als Balken auf einer Klaviatur, die Wellenform tritt zurück.
- Einen Ton nach oben oder unten ziehen korrigiert seine Tonhöhe – in Halbtönen, mit Alt fein (Cent). Die Länge bleibt gleich. Töne, die deutlich zwischen zwei Halbtönen liegen, sind rot; ein gestrichelter Umriss zeigt, wo ein korrigierter Ton vorher lag.
- Doppelklick auf einen Ton rastet ihn auf den nächsten Ton der Tonart des Stücks ein; „Auf Tonart einrasten“ macht das für alle Töne in einem Rückgängig-Schritt. „Tonhöhe zurücksetzen“ nimmt alle Korrekturen zurück.
- „Noten aus Audio“ legt einen MIDI-Clip mit den erkannten Tönen auf einer neuen Instrument-Spur an.
- Nichts wird in die Audiodatei geschrieben; jede Korrektur lässt sich rückgängig machen. Die Korrektur wirkt vor Timing und Transponieren und wird mit dem Projekt gespeichert.
- Technik: Tonhöhenerkennung (YIN, 10-ms-Schritte, 60–1100 Hz), Töne aus Pausen und Tonhöhensprüngen; Korrektur je Ton durch Dehnen und Neuabtasten des Abschnitts mit kurzen Überblendungen an den Rändern.

## Audio-Editor, Schritt 3: Timing (29.11.2026)

- **Neu: Ebene „Timing“** im Audio-Editor (Schalter „Clip | Pegel | Timing“).
- **Anschlagerkennung:** Die Aufnahme wird im Hintergrund nach Anschlägen durchsucht (Beginn von Tönen und Schlägen); sie erscheinen als kleine Dreiecke über der Wellenform. Regler „Empfindlichkeit“: niedrig = nur deutliche, hoch = auch leise.
- **Warp-Marker im Bild:** Doppelklick setzt einen Marker – auf dem nächsten Anschlag, wenn einer nah ist, sonst an der Stelle (rastet ein, mit Alt frei). Marker ziehen dehnt das Audio davor und staucht es dahinter (oder umgekehrt); Doppelklick auf einen Marker entfernt ihn. Gedehnte Abschnitte sind warm getönt, gestauchte kühl. Ein Zug ist ein Rückgängig-Schritt.
- **Quantisieren:** setzt auf jeden Anschlag einen Marker und zieht ihn zum Raster (1/4 … 1/32, auf den Takten des Stücks) – mit „Stärke“ 0 … 100 %.
- **An Anschlägen teilen:** schneidet den Clip in einen Clip je Anschlag.
- War „Tempo folgen“ aus, schalten Marker und Quantisieren es ein, ohne dass sich der Klang ändert.
- **Bild folgt Klang:** Die Wellenform (Editor und Arrangement) folgt jetzt den Warp-Markern; bisher wurde sie trotz Markern gleichmäßig gezeichnet.
- Nichts wird in die Audiodatei geschrieben.
- Noch offen aus dem Konzept: Takes untereinander mit Comping durch Ziehen (die Take-Auswahl steht in der linken Spalte), der Ein-Knopf-Befehl „Im Takt“ für Einsteiger (entspricht „Quantisieren“ mit 100 %), Marker-Vorschlag schon beim Überfahren mit der Maus, Wahl der Dehn-Art. „An Anschlägen teilen“ ist ein Rückgängig-Schritt je Schnitt.
- Technik: `TransientDetector` (Energie- und Änderungskurve, Schwelle über dem Umgebungsdurchschnitt), Marker-Methoden in `AudioClipEditorViewModel`, Timing-Teil in `AudioEditorViewModel` und `AudioEditorCanvas`.
- Tests: `TransientDetectorTests` (3), `AudioEditorTimingTests` (3).

## Audio-Editor, Schritt 2: Pegelkurve (29.11.2026)

- **Neu: Ebene „Pegel“** im Audio-Editor (Schalter „Clip | Pegel“ in der Werkzeugleiste): eine Kurve mit Punkten, die den Pegel über die Zeit anhebt oder absenkt – zusätzlich zum Clip-Pegel, von −36 bis +12 dB.
- **Bedienung:** Klick auf die Linie setzt einen Punkt und zieht ihn gleich weiter (ein Rückgängig-Schritt); Punkte ziehen (in 0,5-dB-Schritten, rastet am Raster ein, mit Alt frei, bleibt zwischen den Nachbarn); Doppelklick auf einen Punkt entfernt ihn. Der Wert steht beim Ziehen am Punkt, „0 dB“ ist als Bezugslinie eingezeichnet.
- **Bereich anheben/absenken:** Bereich markieren, dann „Bereich +1 dB“ / „Bereich −1 dB“ – nur diese Stelle ändert sich, mit kurzen Rampen an den Rändern. „Kurve löschen“ entfernt alle Punkte.
- **Bild und Klang stimmen überein:** Die Wellenform wächst und schrumpft sofort mit der Kurve – im Audio-Editor und im Arrangement. Die Wiedergabe rechnet die Kurve knisterfrei (alle 16 Frames genau, dazwischen gerade).
- In der Ebene „Clip“ bleibt eine vorhandene Kurve blass sichtbar. Beim Teilen eines Clips behalten beide Teile ihren Klang.
- Gespeichert wird die Kurve mit dem Projekt (neue Clip-Eigenschaft `GainPoints`); ältere Projekte öffnen unverändert. Die Audiodatei bleibt unberührt.
- Bekannt: Wird der Anfang eines Clips im Arrangement nach rechts gezogen, wandert die Kurve noch nicht mit.
- Technik: `GainPoint`, `GainEnvelope` (Wert, Teilen, Bereich versetzen), `GainEnvelopePlayback` (Wiedergabe), Erweiterungen in `AudioClipEditorViewModel`, `AudioEditorViewModel`, `AudioEditorCanvas`.
- Tests: `GainEnvelopeTests` (4).

## Audio-Editor, Schritt 1: Editor im Dock mit der Clip-Ebene (29.11.2026)

- **Neu: Audio-Editor.** Für Audio-Clips steht jetzt an der Stelle der Piano-Rolle ein eigener Editor (Dock und Vollbild); der Reiter heißt dann „Audio-Editor“. Doppelklick auf einen Audio-Clip öffnet ihn; bisher öffnete sich nur der Inspektor.
- **Arbeitsfläche:** Lineal mit den Takten des Stücks, darunter die große Wellenform (Spitzen blass, Effektivwert kräftig), Abspielposition, Markierung.
- **Direkt im Bild:** Blenden an Griffen oben in den Ecken (mit Kurve; die Wellenform wird darunter schmaler), Pegel an der gestrichelten Linie (senkrecht ziehen, in 0,5-dB-Schritten). Beides ist je ein Rückgängig-Schritt.
- **Werkzeuge:** Zeiger (Griffe ziehen, Klick setzt die Position, Ziehen markiert), Bereich (Ziehen markiert), Schere (Klick teilt). Einrasten am Raster des Stücks, mit Alt frei.
- **Befehle:** An Position teilen · Bereich herausschneiden (Stille) · Auf Bereich kürzen · Schleife auf Bereich (ohne Markierung: auf den Clip) · Allein hören (Solo der Spur) · Zoom −/+/↔, Strg+Mausrad zoomt um die Maus, Mausrad blättert, Doppelklick zeigt alles.
- **Linke Spalte:** dieselben Werte wie im Inspektor (Pegel, Blenden, weiche Blenden, Transponieren, Tempo folgen, Rückwärts, Normalisieren, Take). Der Inspektor bleibt unverändert.
- Nichts wird in die Audiodatei geschrieben; alles ist rückgängig. Im Audio-Editor gelten Löschen, Kopieren usw. dem Clip.
- Gegenüber dem Entwurf noch offen: getrennte Darstellung links/rechts (die Wellenform-Daten sind einkanalig), Anfang/Ende durch Ziehen der Clip-Kanten (dafür: „Auf Bereich kürzen“), Ebenen-Schalter (kommt mit der zweiten Ebene), „Herausschneiden“ und „Kürzen“ sind zwei bis drei Rückgängig-Schritte statt einem.
- Technik: `AudioEditorViewModel` (Ausschnitt, Auswahl, Werkzeug, Schneiden), `AudioEditorCanvas`, `AudioEditorView`; die Werte bleiben in `AudioClipEditorViewModel`.
- Tests: `AudioEditorTests` (5).

## Helles Design: Anzeigen als „Papier“ (29.11.2026)

- **Geändert:** Im hellen Design sind die Anzeigen (Transport, Klangnamen, Effekt- und Instrumentenbilder, Pegel, Analyse, Lautheit, Übersicht, Loop-Bilder) nicht mehr dunkel, sondern nach dem freigegebenen Entwurf „A · Papier“ gestaltet: cremeweißes, eingelassenes Feld (#FBF9F4 → #F1EEE7), dunkle Schrift (#23211D), Beschriftung #5C574F, Rasterlinien #DCD7CC.
- **Akzentfarbe:** In den hellen Anzeigen gilt für Kurven und Markierungen der dunkle Ton der Akzentfarbe (derselbe wie für akzentfarbene Schrift), damit sie auf dem Papier gut zu sehen sind; Schrift darauf ist weiß. Jede Akzentfarbe wird so behandelt.
- **Pegelfarben** in den Anzeigen für hellen Grund abgedunkelt (Grün #1E8E4E, Gelb #B36B00, Rot #C0362C), unbeleuchtete Segmente #E2DDD2; das Pegelfenster hat im hellen Design eine weiche statt einer schwarzen Kante.
- Das dunkle Design ist unverändert. Die hellen Anzeigen gehören fest zum hellen Design (keine eigene Einstellung).
- Technik: neue Farbdatei `Themes/Display.Light.xaml` (aus `Display.xaml` und `Colors.Light.xaml` erzeugt, gleiche Schlüssel); `DisplayScope.UseLightColors` tauscht die Farbdatei aller Anzeigen beim Wechsel des Farbschemas; `AccentPalette` mit Papier-Tönen; `Colors.Light.xaml` mit hellen Anzeige-Farben für selbst gezeichnete Elemente.
- Nicht prüfbar ohne laufendes Programm: einzelne selbst gezeichnete Bilder, die Helligkeit fest annehmen (z. B. Leuchteffekte), können auf Papier zu blass oder zu hart wirken – bitte beim Durchsehen melden.

## Startbildschirm und neues „Über AF.MIXER“ (29.11.2026)

- **Neu: Startbildschirm** (720 × 400), solange das Programm lädt: das Zeichen (fünf Balken auf der Akzent-Kachel), der Schriftzug „AF.MIXER“ mit dem Punkt in der Akzentfarbe, der Leitspruch „Let's make some noise...“ (in allen Sprachen gleich), unten „Wird geladen“, die Version und eine laufende Linie.
- **Bewegung:** Die Balken schwingen wie ein Pegel, hinter der Kachel pulsiert ein Leuchten, im Hintergrund wandern drei Wellenlinien. Mit „Bewegung reduzieren“ steht das Bild still.
- **Farbschema und Akzent:** Der Startbildschirm folgt dem eingestellten Farbschema (hell/dunkel) und der Akzentfarbe; die Sprache folgt den Einstellungen.
- Er läuft in einem eigenen Thread, damit die Bewegung beim Laden nicht stockt, bleibt mindestens 1,2 s stehen und schließt, sobald das Hauptfenster sein erstes Bild gezeigt hat. Ein Fehler im Startbildschirm verhindert den Start nicht (nur Protokoll); eine Fehlermeldung beim Start schließt ihn, damit sie nicht verdeckt wird.
- **„Über AF.MIXER“ (Hilfe-Menü) neu gestaltet:** oben dasselbe Markenbild (niedriger, ohne Ladezeile), darunter Beschreibung, ein Anzeigefeld mit Version, Lizenz, Audio und System, Lizenzhinweis, Bibliotheken und Copyright. Schaltflächen: „Lizenz“ (öffnet den Lizenztext), „Drittanbieter-Hinweise“, „Angaben kopieren“ (für Fehlermeldungen), „Schließen“.
- Lizenz und Drittanbieter-Hinweise werden jetzt bei jedem Build neben das Programm kopiert (bisher nur vom Installer).
- Abweichung vom Entwurf: Alle drei Wellenlinien sind in der Akzentfarbe (im Entwurf zwei davon violett und blau), damit das Bild der Akzentfarbe ganz folgt.
- Technik: `BrandHero` (zeichnet selbst, ohne Ressourcen der Anwendung), `BrandPalette`, `SplashScreenHost`, `AboutInfo`.
- Tests: `AboutInfoTests` (3).

## Browser: Vorhören bei Klängen vorn; Vorzähler/Vorlauf 1 Takt; Start in der Schleife; Mixer-Rand (29.11.2026)

- **Browser → Klänge:** Der Vorhör-Knopf steht jetzt wie bei den Loops als Erstes in der Zeile (gleiche Größe), zeigt beim Vorhören „Stopp“ in der Akzentfarbe.
- **Standardwerte:** Vorzähler und Vorlauf stehen bei neuen Installationen auf 1 Takt statt „aus“. Wer schon Einstellungen gespeichert hat, behält seine Werte (auch „aus“).
- **Wiedergabe mit Schleife:** Ist die Schleife eingeschaltet und steht die Position außerhalb, beginnt die Wiedergabe am Anfang der Schleife (Schaltfläche und Leertaste). Steht sie in der Schleife, geht es dort weiter; ohne Schleife bleibt alles wie bisher.
- **Mixer im Detailbereich:** Hall, Echo, Gruppenbusse und Master haben über dem Effekt-Feld jetzt denselben Abstand zum Farbstreifen wie die Spur-Kanäle (6 px) – vorher stieß das Feld oben an.
- Tests: `TransportDefaultsTests` (2).

## Fix: Tastenkürzel bei gedrücktem Alt erschienen nicht (29.11.2026)

- **Gemeldet:** Alt gedrückt halten zeigte keine Schilder; nur die Buchstaben der Menüleiste wurden unterstrichen.
- **Wahrscheinlichste Ursache:** Die Prüfung „ist die Schaltfläche wirklich zu sehen?“ wertete auch Schmuckschichten, die keine Maus annehmen (Glanz, Schatten), als Verdeckung – damit fiel jedes Schild weg. Jetzt zählt nur noch, was auch die Maus aufhalten würde. Verwirft die Prüfung trotzdem alles, erscheinen alle Schilder statt keiner.
- **Zusätzlich abgesichert:** Der Takt, der die Haltezeit misst, läuft mit normaler Priorität (die Bildwiederholung der Anzeigen kann ihn nicht mehr verdrängen); die Erkennung hängt nicht mehr am allerersten Tastendruck.
- **Mehr Schilder:** Auch Umschalter und Elemente, die ihr Kürzel über die Befehlskennung tragen (wie in den Super-Tipps), bekommen ein Schild – bisher nur Schaltflächen mit Command.
- Die unterstrichenen Buchstaben der Menüleiste bei Alt bleiben; das ist das übliche Windows-Verhalten.
- Prüfschritte unverändert: ABNAHME Abschnitt 104.

## Arrangement: Übersicht über das ganze Stück (29.11.2026)

- **Neu (Idee 1 der Vorschläge):** Über dem Taktlineal zeigt ein schmales, dunkles Fenster das ganze Stück im Kleinen: alle Clips aller Spuren als Balken in Spurfarbe, die Song-Abschnitte als Beschriftung, die Abspielposition. Ein Rahmen in Akzentfarbe markiert den sichtbaren Ausschnitt; außerhalb ist abgedunkelt.
- **Bedienung:** Rahmen ziehen = blättern · linken oder rechten Rand des Rahmens ziehen = zoomen (die andere Seite bleibt stehen) · Klick neben den Rahmen = dorthin springen · Doppelklick = alles zeigen.
- **Ein-/ausschaltbar:** Menü Ansicht → „Übersicht über das Stück“ (mit Häkchen; auch über die Befehlssuche). Standard: ein; die Wahl wird gemerkt.
- Die Übersicht prüft etwa dreimal pro Sekunde, ob sich Clips oder Abschnitte geändert haben, und zeichnet nur dann neu.
- Abweichung vom Entwurf: links neben der Übersicht steht kein eigener Erklärtext; die Bedienung steht im Super-Tipp.
- Technik: `ArrangementViewModel.CreateOverview/ScrollOverviewTo/SetOverviewRange`, `ArrangementOverviewView`, `MainViewModel.IsArrangementOverviewVisible`, `AppSettings.ShowArrangementOverview`.
- Tests: `ArrangementOverviewTests` (3).

## Loop-Browser: Bild und Vorhören in der Zeile (29.11.2026)

- **Neu (Idee 4 der Vorschläge):** Jede Zeile im Reiter „Loops“ zeigt rechts ein kleines Bild des Loops in einem dunklen Fenster: Noten als Balken (mitgelieferte Muster, eigene MIDI-Dateien) oder die Wellenform (eigene Audiodateien).
- Wellenformen eigener Dateien werden beim ersten Hinsehen im Hintergrund gelesen (höchstens zwei Dateien zugleich, je Datei einmal, ohne die Datei im Speicher zu behalten); bis dahin steht eine ruhige Mittellinie.
- **Vorhören ganz vorn:** Der Abspielknopf steht jetzt als Erstes in der Zeile. Beim Spielen zeigt er „Stopp“, und das Bild leuchtet in der Akzentfarbe.
- **Kennzeichen** vor der Infozeile: „MIDI“ (Loop hat Noten, passt auch auf Instrument-Spuren) oder „Audio“ (eigene Audiodatei).
- Nicht umgesetzt aus dem Entwurf: die mitlaufende Abspielposition im Bild (das Vorhören meldet keine Position; das Bild leuchtet stattdessen als Ganzes).
- Technik: `LoopThumbnail` (Noten/Spitzen 0 … 1), `LoopItemViewModel.Thumbnail/KindText`, `LoopThumbnailView`, `AudioSourceCache.Decode` (Lesen ohne Zwischenspeicher).
- Tests: `LoopThumbnailTests` (3).

## Tastenkürzel einblenden, solange Alt gedrückt ist (29.11.2026)

- **Neu (Idee 5 der Vorschläge):** Alt allein etwa eine Drittelsekunde gedrückt halten – an jeder sichtbaren Schaltfläche des Hauptfensters, deren Befehl ein Tastenkürzel hat, erscheint ein kleines Schild in der Akzentfarbe mit der Taste. Loslassen blendet die Schilder aus.
- Die Texte kommen aus der Befehlstabelle (`ShortcutTextFor`): umbelegte Tasten erscheinen sofort richtig, Sprache folgt der Oberfläche.
- Kürzel mit Alt, AltGr und Alt+Klick/Ziehen bleiben unberührt: jede andere Taste, ein Mausklick oder ein Fensterwechsel bricht ab. Waren die Schilder zu sehen, aktiviert das Loslassen nicht zusätzlich die Menüleiste; ein kurzer Alt-Tipp tut das wie bisher.
- Nur Schaltflächen, die wirklich zu sehen sind (nicht verdeckt, nicht aus einer Liste gerollt); Schilder überlappen sich nicht.
- **Einstellungen → Hinweise:** Schalter „Tastenkürzel einblenden, solange Alt gedrückt ist“ (Standard: ein).
- Technik: `ShortcutHintGesture` (Ablauf, ohne WPF, getestet), `ShortcutHintOverlay` (Zeichnung). Vorerst nur im Hauptfenster, nicht in Instrument- und Dialogfenstern.
- Tests: `ShortcutHintTests` (3).

## Mixer: Pegelanzeige ohne eigene Zahlen (29.11.2026)

- **Mixer, Kanalzüge:** Die Pegelanzeige neben dem Fader zeigt keine eigenen dB-Zahlen mehr – die Skala steht bereits links am Fader. Das Fenster ist dadurch 17 px schmaler und hat wieder Abstand zum rechten Rand des Kanalzugs. Gilt für alle Züge (Spuren, Gruppen, Sends, Master).
- Aufgeräumt: `MeterBridge.ScaleBrush` und die Zahlen-Zeichnung entfallen.

## AF Poly: Ebenen & Stimmen als Reiter der Seite „Klang“ (29.11.2026)

- **AF Poly, Seite „Klang“:** Neuer Reiter „Ebenen & Stimmen“ in der unteren Leiste (nach „Morph-Ecken“). Er enthält, was bisher unter dem Klang-Browser der Seite „Klänge“ stand: zweiten Klang dazunehmen/entfernen, Ebenen (Dual/Split, Trennpunkt, Balance) und Stimmenverwaltung (Stimmenzahl, im Experten-Modus die Stimmenvergabe).
- Der Reiter trägt einen Punkt, sobald ein zweiter Klang mitspielt.
- **Seite „Klänge“:** zeigt nur noch den Klang-Browser und nutzt die ganze Höhe.
- Tests: `PolyModulesTests.LayersAndVoices_AreATabOfTheSoundPage`.

## Startseite: Stufe wählen; Abspiel-Linie am unteren Rand; Ausgangs-Analyse als Karte (29.11.2026)

- **Startseite:** Oben rechts neben dem Schließen-Knopf sitzt jetzt derselbe Stufenschalter wie im Hauptfenster (Einsteiger · Standard · Experte). Ein Klick stellt alle Bereiche um, die Startseite zeigt sich sofort in der gewählten Stufe. Der Schalter folgt auch, wenn die Stufe im Hauptfenster geändert wird; sind die Bereiche unterschiedlich eingestellt, ist keine der drei Stufen markiert.
- **Clip-Launcher:** Die Abspiel-Linie lag teilweise über dem Clip-Namen. Ursache: Die Schaltflächen-Vorlage zentriert ihren Inhalt, der Inhalt war deshalb nur so hoch wie der Text. Neu: `ButtonContent.Fills` lässt den Inhalt die ganze Schaltfläche füllen – die Linie sitzt am unteren Rand, der Name bleibt mittig.
- **Instrumente (Beispielclips):** derselbe Fehler, dieselbe Korrektur.
- **Mixer, Ausgangs-Analyse:** Die Karte „Ausgang“ verhält sich jetzt wie ein Effekt in der Effektkette: Schalter oben; ausgeschaltet klappt sie zu einem schmalen Streifen mit senkrechter Beschriftung und Symbol am unteren Ende zusammen. Der bisherige „≋“-Knopf entfällt. Neues Symbol „analyzer“.
- Tests: `StartPageLevelTests` (2).

## Behoben: Tiefe-Schieber des LFO lässt sich nicht ziehen; Prüfung aller Schieberegler (29.11.2026)

- Behoben: Der Tiefe-Schieber eines LFO-Ziels ließ sich nicht mit der Maus ziehen und lief auf 0 % zurück. Ursache: Jeder Schritt beim Ziehen erzeugte die Zeile des Ziels – und damit den Schieber unter der Maus – neu. Die Zeilen bleiben jetzt bestehen, solange sich an der Liste der Ziele nichts ändert.
- LFO-Karte: etwas Abstand zwischen dem Namen des Ziels und seinem Schieber (der Knopf ragte in die Zeile darüber).
- Einstellungen: „Größe der Oberfläche“ und „Schriftgröße“ gelten erst beim Loslassen des Schiebers (der Wert daneben läuft beim Ziehen mit). Vorher konnte sich die Oberfläche mitten im Ziehen ändern und den Regler unter der Maus verschieben.

## Behoben: Schalter der Effekt-Geräte abgeschnitten; Layout der Seite „Klänge“ (29.11.2026)

- Behoben: Der Ein/Aus-Schalter im Kopf der neuen Effekt-Geräte war oben und unten abgeschnitten (der Kopf war zu niedrig).
- Behoben: Seite „Klänge“ der Instrumente im Layout-Modus. Speichern, Import, Meldung und Ordner-Anzeige sind jetzt ein Kasten – vorher blieb die Ordner-Anzeige beim Anordnen zurück und rutschte an eine andere Stelle, und der Speichern-Kasten wurde von seinem Rollbereich abgeschnitten, sobald sich die Fenstergröße änderte.
- Eine gespeicherte Anordnung, die Kästen kennt, die es so nicht mehr gibt, wird einmalig verworfen (Standard-Anordnung), statt alte und neue Kästen zu mischen.

## Behoben: Build-Fehler CS0122 (PolyChorus) (29.11.2026)

- Behoben: Build-Fehler CS0122 „PolyChorus is inaccessible“ in InstrumentEffectDisplays.cs – das Bild des Chorus griff auf eine interne Klasse zu. Tempo und Verzögerung je Modus stehen jetzt öffentlich an PolyChorusSettings.

## Instrumente: Effekte als Geräte wie in der Effekt-Kette (29.11.2026)

- AF Wave, AF Poly und AF Saw: Die Seite „Effekte“ zeigt die eingebauten Effekte jetzt als Geräte wie in der Effekt-Kette – Kopf mit Ein/Aus-Schalter, Display, Regler. Alle Geräte sind gleich groß und haben immer ein Display; es sind dieselben Bilder wie auf den Karten der Effekt-Kette, gespeist mit den Werten des Instruments.
- Neu: Schalter für den Chorus von AF Poly und AF Saw; eigenes Bild für den Mono-Bass von AF Saw.
- Die Geräte dieser Seite stehen fest nebeneinander (sie nehmen nicht mehr am freien Anordnen der Kästen teil).

## AF Wave: Wellen-Editor zeigt die Wellen dreidimensional (29.11.2026)

- AF Wave, Wellen-Editor: Das Feld „Welle“ zeigt die Tabelle jetzt dreidimensional als Stapel, die gewählte Welle hervorgehoben in der Akzentfarbe an ihrem Platz – dieselbe Darstellung wie im großen Bild des Oszillators. Ziehen, Mausrad und Pfeiltasten wählen dort eine andere Welle.

## Drag & Drop 8/9: Effekte und Ketten im Browser speichern (28.11.2026)

- Effekte lassen sich am Griff aus der Geräte-Kette in den Browser ziehen (Reiter „Plugins“) und werden mit allen Einstellungen gespeichert; mit Umschalt die ganze Kette der Spur. Die Kette der Spur bleibt, wie sie ist.
- Plugins-Reiter: neuer Chip „Eigene Ketten“. Die Einträge lassen sich auf Spuren ziehen, in die Geräte-Kette von Spur, Bus oder Master legen oder per Doppelklick an die gewählte Spur hängen; löschen mit Rückfrage.
- Dateien liegen im Arbeitsordner unter Presets\Effekte (.afchain).

## Drag & Drop 7/9: Klang einer Spur in den Browser ziehen (28.11.2026)

- Spurkopf in den Reiter „Klänge“ ziehen: Ein bearbeiteter Klang wird in der Bibliothek seines Instruments gespeichert, ein Werksklang als Favorit gemerkt. Die Spur bleibt an ihrem Platz.
- Browser → Klänge: neuer Chip „Eigene“ mit den eigenen Klängen aller Instrumente; sie lassen sich wie Werksklänge vorhören, auf Spuren ziehen und als neue Spur anlegen.

## Drag & Drop 6/9 und 9/9: Clips in den Browser ziehen (28.11.2026)

- Clips lassen sich aus dem Arrangement in den Browser ziehen (der Browser zeigt mit Rahmen und Hinweis, was passiert; der Clip bleibt an seinem Platz):
  - Loops-Reiter: als eigener Loop speichern, ohne Rückfrage. MIDI-Clips zusätzlich als MIDI-Loop mit ihren Noten.
  - Datei-Reiter: als Datei in den Ordner unter der Maus bzw. den geöffneten exportieren (Audio-Clip → WAV, MIDI-Clip → MIDI-Datei).
- „Als Loop speichern …“ legt bei MIDI-Clips jetzt ebenfalls die MIDI-Datei dazu.

## Drag & Drop 5/9: Loops in den Clip-Launcher ziehen (28.11.2026)

- Loops, Audiodateien und einspurige MIDI-Dateien lassen sich direkt in einen Slot des Clip-Launchers ziehen (Instrument-Spur: MIDI-Clip, Audiospur: Audio-Clip); der Ziel-Slot ist beim Ziehen umrandet.

## Drag & Drop 4/9: Ablegen zwischen zwei Spuren (28.11.2026)

- Klänge, Instrument-Plugins, Loops und Dateien lassen sich an der Kante einer Spurzeile ablegen: Eine Einfügemarke zeigt die Stelle, die neue Spur entsteht genau dort (im selben Gruppenbus wie die Nachbarspur) statt am Ende.

## Drag & Drop 2/9 und 3/9: Audio- und MIDI-Dateien an der Mausposition (28.11.2026)

- Audiodateien (Datei-Reiter, Explorer) lassen sich mit Phantom-Clip genau an die Mausposition einer Audiospur ziehen; MP3, FLAC und Co. auf freier Fläche ergeben eine neue Audiospur.
- Einspurige MIDI-Dateien landen genauso als MIDI-Clip auf einer Instrument-Spur (Phantom mit Noten); mehrspurige werden wie bisher als ganzes Stück importiert.
- Datei-Reiter zeigt auch Audio- und MIDI-Dateien.
- Behoben (aus Schritt 1): eigene MIDI-Loops ohne Schlagzeug ließen sich nicht lesen, weil ein nicht mehr vorhandenes Instrument gewählt wurde – sie spielen jetzt mit AF Keys.

## Drag & Drop 1/9: MIDI-Loops (28.11.2026)

- Loops lassen sich als MIDI einfügen: Auf einer Instrument-Spur wird ein Loop zum MIDI-Clip mit bearbeitbaren Noten in der Tonart des Projekts, auf einer Audiospur wie bisher zu Audio. Beim Ziehen zeigt das Phantom auf Instrument-Spuren die Noten.
- Loops-Reiter: Umschalter „Spur entscheidet | Audio | MIDI“ (kein eigener Reiter). „MIDI“ zeigt nur Loops mit Noten und fügt immer Noten ein – bei Bedarf auf einer neuen Instrument-Spur mit dem Instrument des Loops.
- MIDI-Dateien (.mid) in den Loop-Ordnern erscheinen als eigene MIDI-Loops (vorhören, einfügen, ziehen, löschen, Favorit).

## Loops per Drag & Drop auf Audiospuren, mit Phantom-Clip (28.11.2026)

- Loops lassen sich aus dem Browser auf eine Audiospur ziehen. Beim Ziehen zeigt die Spur unter der Maus den Loop als Phantom-Clip in echter Länge an der Zielstelle (am Raster, mit Alt frei); Audiospuren sind getönt, Instrument-Spuren gesperrt – dieselbe Darstellung wie beim Ziehen von Clips zwischen Spuren.
- Ablegen setzt den Loop genau an die gezeigte Stelle (Überlappungen werden überblendet); auf der freien Fläche entsteht eine neue Audiospur.
- Eigene Loop-Dateien: die Länge wird beim Ziehen nebenher gelesen, das Phantom passt sich an.

## Spurkopf: Pegel senkrecht, Schaltfläche „Instrument öffnen“ (28.11.2026)

- Spurkopf (Standard und Experte): Pegelanzeige jetzt senkrecht am Ende des Kopfes wie im Entwurf, leicht eingerückt.
- Neue Schaltfläche mit Klaviatur-Symbol neben M/S/Rec: wählt die Spur und öffnet ihr Instrument (nur bei Instrumentspuren).
- Dasselbe Klaviatur-Symbol ersetzt auf der Instrument-Karte der Geräte-Kette das bisherige Zeichen ⧉.

## AF Saw, Schritt 3: Werksklänge (28.11.2026)

- AF Saw: 64 neue Werksklänge, zusammen mit den vier bisherigen 68 in sieben Gruppen (Leads, Plucks, Pads, Bass, Chords & Stabs, Gate & Pump, FX). Alles eigene Klänge mit beschreibenden Namen; jeder mit Pad-Belegung und sechs Makros.
- Alle Werksklänge sind auf die gemeinsame Lautheit eingemessen; bei sehr kurzen Klängen ist der Abgleich begrenzt, damit die Spitze unter −3 dBFS bleibt (neuer Test misst Lautheit und Spitze jedes Klangs).
- Bässe mit Mono-Bass (Tiefton mittig), Gate-Klänge im Raster des Lieds.

## AF Saw, Schritt 2: Editor (28.11.2026)

- AF Saw hat jetzt seinen eigenen Editor im Instrumentfenster, aufgebaut wie der von AF Poly: Signalweg aus zehn Feldern (Stapel A, Stapel B, Sub · Rauschen, Filter, Filter-HK, Verstärker, Gate, Pumpen, Stimmen, Ausgang), Detailfeld mit Bild, Reglern und „Bewegt von“, Pad, Modulationsleiste (LFO 1/2, Mod-Hüllkurve, Makros, Spielhilfen, Matrix, Pad, Pad-Modus, Morph-Ecken). Seiten Effekte (Chorus, Delay, Hall, Mono-Bass) und Klänge (Browser, Stimmenzahl, Güte). Einsteiger: sechs große Regler, Stimmen, Pad.
- Gate: die 16 Schritte sind im Detailfeld direkt bedienbar (Klick, Ziehen, Tastatur); fertige Muster; der laufende Schritt leuchtet beim Spielen.
- Neues Bild „Fächer“ für die Stapel (je Welle ein Strich an ihrem Platz); Balkenbilder können einen Balken hervorheben.
- Eigene Klänge von AF Saw: Bibliothek unter Presets\Saw, Morph-Ecken, „Ecken behalten“, Vergleich mit dem Werksklang, Zurücksetzen.
- Abweichung vom Entwurf im Detailfeld der Stapel: „Pegel“ steht mit im Feld (sonst wäre Stapel B nicht einzuschalten), dafür sind Oktave und Halbton zu „Tonlage“ zusammengefasst; die Pulsbreite teilt sich den Platz mit der Phase. Das Gate hat keinen eigenen Schalter – „Aus“ steht in der Muster-Auswahl. So bleiben es zehn Plätze je Feld wie bei den anderen Instrumenten.

## AF Saw, Schritt 1: neuer Klangkern (28.11.2026)

- „Supersaw (EDM)“ heißt jetzt „AF Saw“ und hat einen neuen Klangkern: zwei Stapel mit je bis zu neun verstimmten Wellen (Sägezahn, Puls, Dreieck; Kennlinie klassisch, linear oder weit), Sub und Rauschen, Filter (Tiefpass 24/12 dB, Bandpass, Hochpass) mit Sättigung, drei Hüllkurven, zwei LFOs, Matrix mit 16 Plätzen, sechs Makros, Pad und Morph, MPE.
- Rhythmus im Instrument: Gate mit 16 Schritten (Länge, Glättung, Swing, Stereo; wirkt auf Lautstärke und/oder Filter) und Pumpen im Takt. Beides folgt bei laufender Wiedergabe der Stelle im Lied (neu: `ITransportAwareInstrument`).
- Effekte: Chorus, Delay, Hall, Mono-Bass. Güte „Sparsam“ (einfache) oder „Hoch“ (doppelte Abtastrate).
- Die vier bisherigen Klänge behalten Kennung und Einstellungen; gemessene Lautheit im Rahmen von 0,6 dB zum alten Kern. Alte Projekte und ihre Automation laufen weiter. Eigene Klänge werden wie bei AF Poly an der Spur gespeichert (`afsaw1:`).
- Schnellregler: Verstimmung, Weite, Helligkeit, Einsatz, Rhythmus, Raum, dazu die bisherigen.
- Behoben: Ein beendetes Hauptfenster-Modell blieb über ein statisches Plugin-Ereignis für immer im Speicher (fiel nur in der Testsuite auf).
- Der Editor (Signalweg, Detailfeld, Modulationsleiste) folgt im nächsten Schritt.

## Browser: Favoriten für Loops und Plugins (28.11.2026)

- Browser, Reiter „Loops“ und „Plugins“: Favoriten wie bei den Klängen – Stern in jeder Zeile, Chip „Favoriten“ über der Liste.
- Die Favoriten stehen in den Einstellungen (`FavoriteLoops`, `FavoritePlugins`) und gelten für alle Projekte. Mitgelieferte Loops merken sich über ihre Kennung, eigene über den Dateipfad, Plugins über ihren Schlüssel.

## Überblendung überlappender Audio-Clips: Anzeige und Steuerung im Clip (28.11.2026)

- Überlappen sich zwei Audio-Clips einer Spur, wurde schon bisher automatisch übergeblendet – jetzt ist das sichtbar und einstellbar: abgedunkelte Überlappung mit beiden Verläufen (früherer Clip weiß, späterer in Akzentfarbe).
- Steuerung direkt im Clip: zwei Griffe für Beginn und Ende der Blende innerhalb der Überlappung, dazwischen ein Knopf für den Verlauf (gleiche Leistung, S-Kurve, linear). Doppelklick auf einen Griff stellt zurück; Rechtsklick öffnet ein Menü; dieselben Einträge stehen im Clip-Menü („Überblendung am Anfang/Ende“).
- Neuer Verlauf „S-Kurve“.
- Modell: `AudioClipContent.CrossfadeCurve`, `CrossfadeInsetStartBeats`, `CrossfadeInsetEndBeats` (beim späteren Clip gespeichert); `ClipCrossfades` findet und berechnet Überblendungen für Anzeige und Wiedergabe nach derselben Regel.
- Wiedergabe: `AudioClipPlayback.FadeInDelayBeats` / `FadeOutLeadBeats` – außerhalb der Blende schweigt innerhalb der Überlappung der jeweils andere Clip. Ohne eigene Einstellung bleibt alles wie bisher.
- Beim Teilen eines Clips beginnt der hintere Teil mit der Standard-Überblendung.

## Zusammengeklappte Effekte: schmal, Name gedreht, Symbol (28.11.2026)

- Zusammengeklappte Effekte waren trotz schmalem Inhalt rund 200 px breit, weil die Karte eine Mindestbreite hatte. Die Mindestbreite entfällt im zusammengeklappten Zustand; die Karte ist jetzt 56 px breit (Schalter + 10 px je Seite).
- Der Name ist um 180° gedreht (von unten nach oben zu lesen).
- Neu: Symbol des Effekts unten auf der Karte (`controls:EffectGlyph`), als kleines dunkles Display; eigene Symbole für alle Audio-Effekte, MIDI-Effekte, Humanizer, Groove, Arpeggiator und Modulatoren. Der hervorgehobene Teil nutzt die Akzentfarbe.

## Schalter wie im Entwurf „Rille mit Knopf“ (28.11.2026)

- Ein/Aus-Schalter entsprechen jetzt dem Entwurf „Schalter · 1 Rille mit Knopf“: eingelassene Rille (34 × 12 px), eingeschaltet in der Akzentfarbe, runder Knopf (18 px) mit Verlauf, Lichtkante und Schatten wie beim Schieberegler. Gesamtgröße 36 × 18 px wie bisher.
- Der kleine Schalter im Aufnahmefenster nutzt dieselbe Form (28 × 16 px).
- Neue Farbe `Brush.Switch.On.Shade` (dunkel/hell).

## Schieberegler wie im Entwurf (28.11.2026)

- Waagerechte Schieberegler entsprechen jetzt dem Entwurf „Bedienelemente“ (Atelier): eingelassene Rille (6 px, Radius 3), Füllung in der Akzentfarbe, runder Knopf (18 px) mit Verlauf, Lichtkante und weichem Schatten. Die eckige Kappe mit Griffrillen entfällt.
- Eigene Farben `Brush.Slider.*` für dunkles und helles Design (Werte aus dem Entwurf).
- Knopf reagiert auf Zeiger und Ziehen; gesperrte Schieberegler sind blass.
- Gilt für alle Schieberegler ohne eigenen Stil sowie `Slider.Volume` und `Slider.Inspector`. Mixer-Fader und die Fader der Einstiegs-Ansicht sind nicht betroffen.

## Spuren per Ziehen umordnen (Arrangement und Mixer); schmalere zusammengeklappte Effekte (28.11.2026)

- Spuren lassen sich per Ziehen umordnen: im Arrangement am Spurkopf, im Mixer am Kanalzug. Ein Rückgängig-Schritt.
- Im Arrangement gehört der Ausgang zur Stelle: auf einen Gruppenbus oder zwischen dessen Spuren gezogen läuft die Spur in den Bus, herausgezogen dorthin, wohin die neuen Nachbarn laufen. Im Mixer ändert sich nur die Reihenfolge.
- Rückmeldung beim Ziehen: blasse Zeile bzw. blasser Kanalzug, Schild am Mauszeiger mit Farbe, Namen und – bei geändertem Ausgang – dem neuen Ziel, Einfüge-Marke (`controls:DropMark`) an der Ablagestelle, leuchtende Bus-Zeile beim Ablegen in den Bus, passender Mauszeiger, Mitrollen am Rand, Esc bricht ab.
- Ohne Maus: „Spur nach oben/unten“ im Menü des Spurkopfs.
- Geräte-Kette: zusammengeklappte Effekte sind schmaler (Schalterbreite plus 10 px je Seite).
- Tests: 9 neue (Reihenfolge, Rückgängig, Routing in den Bus und heraus, vor/hinter dem Bus, Mixer ohne Routing, Marken, Abbrechen, Menü).

## Geräte-Kette: ausgeschaltete Effekte sind zusammengeklappt (28.11.2026)

- Ausgeschaltete Karten der Geräte-Kette sind zusammengeklappt: 40 px breit, Schalter oben, Name hochkant. Einschalten klappt sie auf. Betrifft Audio-Effekte, MIDI-Effekte, Humanizer, Groove, Arpeggiator und Modulatoren.
- Zusammengeklappte Audio-Effekte lassen sich weiter am Namen umordnen und mit ✕ entfernen.
- Das Abdunkeln ausgeschalteter Effekt-Karten entfällt – die schmale Karte zeigt den Zustand.

## MIDI-Effekte: Humanizer, Groove, Strumming und Displays (28.11.2026)

- Neu in der Geräte-Kette von MIDI-Spuren: **Humanizer** (Zeit, Anschlag, Länge) und **Groove** (sechs Vorlagen: Achtel-Swing, Sechzehntel-Swing, Shuffle, Zurückgelehnt, Funk, Backbeat; Stärke und Betonung).
- **Strumming** in der Karte „MIDI-Effekte“: Abstand 0–120 ms, Richtung aufwärts, abwärts oder abwechselnd; wirkt auf Akkorde aus der Karte und aus Clips.
- Dahinter steht ein neuer Baustein `MidiTimingProcessor` zwischen MIDI-Effekten und Arpeggiator: verschiebt Töne nach hinten (in Echtzeit geht nur später), das Ende wandert mit, nichts bleibt hängen, ohne Allokation im Audio-Thread.
- Displays für alle MIDI-Effekte im Zeichensystem der Audio-Effekte: Klaviatur, Anschlagkurve und Strumming; Arpeggiator-Muster; Streufeld des Humanizers; Takt-Raster des Grooves. Sie zeigen ein Beispiel, solange nichts gespielt wird, und beim Spielen, was gerade passiert (neu gezeichnet nur bei Änderung).
- Audio-Effekte: Die Displays waren bis auf Hall und Faltungshall bereits live; diese beiden zeigen jetzt Ein- und Ausgangspegel beim Abspielen.
- Behoben nebenbei: Die Vorausberechnung einer Spur bemerkte Änderungen an den MIDI-Effekten und an der Tonart nicht (jetzt Teil des Schlüssels, zusammen mit Humanizer und Groove).
- Tests: 16 neue (Zeitverhalten, Längen, Raster, Zufallsgrenzen, keine Allokation, Karten mit Rückgängig, Speichern/Laden, Bilder, hörbarer Unterschied im Export).

## Akzentfarbe: Displays und gewählter Kanalzug folgen der Einstellung (28.11.2026)

- Die Schrift der dunklen Displays (Laufzeitanzeige, Anzeigefelder, Instrument-Displays) und ihre Beschriftungen und Ränder waren fest bernsteinfarben; sie werden jetzt aus der eingestellten Akzentfarbe abgeleitet.
- Ebenso die Fläche des gewählten Kanalzugs.
- Durchgesehen: alle übrigen festen Orange-/Gelbtöne in Farbdateien, Ansichten und gezeichneten Bedienelementen. Sie sind Spurfarben, Warnfarben oder Rückfallwerte, die die Stile mit der Akzentfarbe überschreiben.

## Mixer: Abstand über dem Effekt-Feld, Fader-Mulde ringsum eingelassen (28.11.2026)

- Detailansicht: Effekt-Feld mit Abstand nach oben.
- Fader: die helle Unterkante der Mulde entfällt; der Rahmen ist ringsum dunkel (oben kräftig, unten schwächer), dazu ein Innenschatten von oben.

## Behoben: Trenner zwischen den Bereichen ließen sich nicht mehr ziehen (28.11.2026)

- Ursache: Die neuen Schatten der Flächen ragen einige Pixel über deren Rand – genau dorthin, wo die schmalen Trenner liegen – und fingen dort die Maus ab. Der Schatten liegt jetzt in einer eigenen Schicht, die keine Maus annimmt, und wird nur noch außerhalb der Fläche gezeichnet.

## Korrekturen nach Bildschirmfotos: Knöpfe, Schatten, Kanalzüge (28.11.2026)

- Knöpfe: Stumm/Solo/Aufnahme, die Umschalter und die Transport-Knöpfe hatten keine eigene Fläche – der neue Schatten schien durch und machte sie grau. Alle neutralen Knöpfe teilen jetzt eine Kappe (Verlauf, Kontur, Lichtkante, kleiner Schatten); Zum Anfang, Stopp und Aufnahme sind Kacheln wie im Entwurf.
- Schatten: rechnet jetzt wie im Entwurf („0 2px 6px“, Glockenkurve, halbe Deckkraft an der Kante). Vorher lag fast die volle Deckkraft direkt an der Kante – das wirkte wie eine dunkle Kontur.
- Helles Design: Inseln oben etwas heller.
- Kanalzüge: keine Kontur mehr; „−0“ an der Fader-Skala und die Striche vor den Zahlen im Pegelfenster behoben.
- Kanalzüge verteilen die Höhe selbst: Fader-Grundlänge, dann Sends, Effekt-Steckplätze, Eingang, dann längerer Fader. Vorher verschwanden bei wenig Höhe die Steckplätze und die Send-Namen.
- Detailansicht: 104 statt 84 px breit, ohne Kopfzeile, Aufbau wie im Entwurf; Sends und Steckplätze nur, wenn das Dock hoch genug ist.
- Master: gleicher Rand wie die übrigen Kanalzüge (ein Stil-Auslöser hatte ihn in der Detailansicht entfernt).

## Mixer: neue Kanalzüge – Fader mit Mulde und Skala, Pegelfenster, Spitzenpegel (27.11.2026)

- Kanalzüge im Mixer und in der Detailansicht nach dem Entwurf neu gebaut (Spur, Gruppe, Return, VCA, Summe).
- Neuer Fader `controls:ChannelFader`: Mulde mit Skala, Kappe mit Griffrillen, Schatten und Mittellinie in der Spurfarbe; Wert-Blase beim Ziehen; Umschalt = fein; Tastatur und Bildschirmleser wie ein Schieberegler.
- Regelweg wie am Mischpult (`FaderLaw`): um 0 dB gespreizt. Der Wert bleibt in Dezibel – Projekte, Automation und Controller sind nicht betroffen.
- Neues Pegelfenster `controls:MeterBridge`: dunkel in beiden Designs, zwei LED-Ketten mit eigener dBFS-Skala, gehaltene Spitze, Übersteuerungs-Segment.
- Spitzenpegel je Kanal (`ChannelPeakHold`): höchste Spitze seit dem Zurücksetzen als Zahl, rot bei Übersteuerung, Klick setzt zurück. Der große rote Knopf an der Summe entfällt – die Zahl dort übernimmt das.
- Effekte stehen als Steckplätze oben im Kanalzug; Abschnitte mit gravierten Trennlinien; Namensschild in Spurfarbe unten; Anzeigefelder für Lautstärke, Spitze und Pan als kleine dunkle Displays.
- Im Vollbild folgt die Fader-Länge der Fensterhöhe (160–320 px).
- Abweichung vom Entwurf: Die Detailansicht behält die Send-Regler (im Entwurf fehlten sie) – sonst wären sie im Dock nicht mehr erreichbar.
- Nachtrag zu „Tiefe“: Eigenschafts-Elemente an den neuen Flächen heißen jetzt `controls:Plate.…` statt `Border.…`.
- Tests: Regelweg (Marken, Umkehrung, Verlauf), Skala des Pegelfensters, Spitzenpegel (halten, zurücksetzen, Übersteuerung, Text).

## Design „Atelier“: Tiefe wie im Entwurf – Schatten, Lichtkanten, Mulden (27.11.2026)

- Die Flächen haben jetzt die Tiefe aus dem Entwurf. Neu ist `controls:Plate` (ein Border mit gezeichnetem, weichem Schatten, Lichtkante oben und optionalem Verlauf über dem Inhalt). Der Schatten ist gezeichnet, kein Effekt: Text bleibt scharf, laufende Pegelanzeigen kosten nichts extra.
- Inseln des Hauptfensters (13 Bereiche), Kopfzeile und Leiste: Schatten, Lichtkante, leichter Verlauf.
- Karten und Abschnitte (117 Stellen: Kanalzüge, Geräte-Karten, Einstellungen, Browser, alle Instrument-Fenster): Verlauf statt einfarbiger Fläche, Lichtkante, Schatten.
- Erhabene Knöpfe und das gewählte Segment werfen einen kleinen Schatten.
- Segment-Leisten und Knopfgruppen sind Mulden (bisher erhaben), Text-, Such- und Auswahlfelder sind eingelassen (bisher erhaben), Displays haben eine kräftigere Kante.
- Spur-Kachel im Einstieg: gerundetes Quadrat mit Verlauf statt runder Scheibe.
- Neue Farbtafel „Tiefe“ in beiden Themen und in `design/tokens.json` (Gruppe `depth`); die alte Regel „kein Schatten nach außen“ ist gestrichen.

## Loop-Bibliothek: 232 Loops, mindestens 20 je Instrument (27.11.2026)

- 211 neue mitgelieferte Loops (zusammen 232). Jedes Instrument hat jetzt mindestens 20: AF Pads 58 (36 Schlagzeug, 22 Percussion), AF Mono 35, AF Keys 28, FM 28, AF Wave 26, AF Poly 25, AF Organ 23. AF Pads, AF Poly und AF Wave hatten bisher keine.
- 23 Musikrichtungen: Pop, Rock, Funk, Soul, Gospel, Jazz, Blues, Folk, Hip-Hop, Lo-Fi, Trap, House, Techno, Trance, Drum & Bass, Electro, Synthpop, Disco, Reggae, Latin, Klassik, Film, Ambient. Jedes Instrument deckt mindestens acht davon ab.
- Alle Muster sind eigene (Raster, Basslinien, Begleitungen, Arpeggios, Flächen, Melodien) und werden wie bisher in Tempo und Tonart des Projekts gerechnet; eigene Akkordfolgen je Stil für Dur und Moll, Swing bei Jazz, Blues, Funk und Hip-Hop.
- Browser: Musikrichtung und Instrument stehen unter dem Namen und sind durchsuchbar. Neue Kategorien „Orgel“ und „Sequenzen“.
- Die 21 bisherigen Loops bleiben mit ihren Kennungen erhalten.
- Die Loops stehen als Daten in `LoopLibrary.Factory.cs`, erzeugt aus `tools/gen_loops.py`.
- Tests: mindestens 20 Loops und 8 Musikrichtungen je Instrument, vorhandene Presets, Noten innerhalb von Loop und Tonart, keine Überlappungen bei AF Mono, jeder Loop wird gerechnet und klingt ohne Übersteuern.

## Arrangement: Clips von Spur zu Spur ziehen (27.11.2026)

- Neu: Clips lassen sich im Arrangement mit der Maus von Spur zu Spur ziehen – Audio-Clips auf Audiospuren, Noten-Clips auf Instrument-Spuren. Mit Strg wird kopiert statt verschoben (auch innerhalb derselben Spur).
- Während des Ziehens zeigen die Spuren, was geht: mögliche Ziele sind leicht in der Akzentfarbe getönt, die Spur unter der Maus ist kräftig umrandet und zeigt den Clip als gestrichelte Vorschau an der Zielstelle (beim Kopieren mit „+“), Spuren der falschen Art sind abgedunkelt und schraffiert, der Mauszeiger zeigt dort das Verbotszeichen.
- Der Clip bleibt während des Ziehens an seinem Platz und springt erst beim Loslassen. Das Verschieben über zwei Spuren ist ein Rückgängig-Schritt; Esc bricht ab.
- Das Verschieben innerhalb der Spur, das Ziehen an Anfang und Ende bleiben unverändert.
- Nicht enthalten: Automation, die einem Clip folgt, wandert beim Wechsel der Spur nicht mit (sie gehört zur Spur). Mehrere Clips gleichzeitig lassen sich so nicht ziehen.
- Nicht hier prüfbar: das Ziehen mit der Maus und die Darstellung in den Spuren.

## Klangbeispiele im Instrument-Fenster (27.11.2026)

- Neu: Im Kopf jedes Instrument-Fensters stehen drei Klangbeispiele. Ein Klick spielt eines in Schleife, noch ein Klick hält an; ein anderes Beispiel ersetzt das laufende. Der Knopf zeigt den Fortschritt als laufenden Balken wie im Clip-Starter.
- Die Beispiele spielen auf dem Instrument der Spur – mit den aktuellen Einstellungen und durch deren Effekte. Änderungen am Klang sind sofort zu hören. Der Song muss dafür nicht laufen; die Beispiele haben ein eigenes Tempo und sind sample-genau.
- Je Instrument-Art drei bewusst verschiedene, eigene Phrasen von rund 15 Sekunden:
  - AF Keys: Ballade, Groove, Läufe über vier Oktaven
  - AF Organ: Choral, Groove mit laufendem Bass, Solo
  - AF Mono: Basslauf, gebundene Lead-Linie, Sequenz
  - AF Poly und AF Wave: Fläche, Arpeggio, Stabs
  - FM-Synth: Akkorde (weich und laut im Wechsel), Glocken, Bass
  - AF Pads: Rock, Funk, Elektro
  - AF Sampler und Plugins: Akkorde, Melodie, Tonumfang
- Läuft gleichzeitig der Song, spielt die Spur beides. Bei AF Pads setzen die Beispiele die übliche Belegung voraus (Bassdrum auf C1, Snare auf D1, Hi-Hat auf Fis1); bei eigenen Kits mit anderer Belegung klingen sie entsprechend anders.
- Nicht hier prüfbar: das Aussehen der Knöpfe und wie die Beispiele mit jedem einzelnen Preset klingen.

## Design „Atelier“ 5/5: Clips, Drehregler, Blöcke (27.11.2026)

- Design „Atelier“, Schritt 5 von 5:
  - Clips im Arrangement sind plastisch wie die Bedienelemente (Verlauf über Kopfleiste und Fläche, Lichtkante oben); die mit dir abgestimmte Darstellung – Kopfleiste in Spurfarbe, gefüllte Wellenform, Griffe – bleibt.
  - Drehregler: Kappe eine Stufe heller als der Grund, mit weichem Schatten.
  - Blöcke der Zeitleisten, Schlagzeug-Zellen und Effektbilder mit den kleineren Rundungen.
- Damit ist das Design in allen fünf Schritten umgesetzt. Nicht hier prüfbar: das Aussehen am Bildschirm – ich konnte die Oberfläche weder bauen noch ansehen. Abschnitte 61 bis 65 der Abnahme führen durch die Prüfung.

## Design „Atelier“ 4/5: Menüs, Textfelder, Zieh-Elemente, Radien (27.11.2026)

- Design „Atelier“, Schritt 4 von 5:
  - Fix: Vier Kontextmenüs mit fest geschriebenen Einträgen (drei in AF Pads, eines im AF Sampler) und die Menüs aller Textfelder erschienen im Windows-Standard. Menüs, Menüeinträge und Trennlinien haben jetzt auch ohne eigenen Stil das Aussehen der Anwendung; Textfelder bekommen ein eigenes Menü (Ausschneiden, Kopieren, Einfügen, Alles auswählen).
  - Fix: Vier Textfelder, fünf Ankreuzfelder und eine Auswahl hatten keinen Stil und erschienen im Windows-Standard (AF Pads, Automation, Auswahl-Dialog, Einstellungen). Textfelder, Ankreuzfelder und Auswahlpunkte ohne eigenen Stil sehen jetzt aus wie alle anderen.
  - Zieh-Elemente: Etikett und Zähler beim Ziehen einer Modulation mit dunkler Schrift auf Violett; alle beim Ziehen gezeichneten Rahmen mit den kleineren Radien.
  - Radien: Auch die fest eingetragenen Rundungen in Ansichten und selbst gezeichneten Elementen sind auf das neue Maß gebracht (runde Avatare und Schalter bleiben rund).

## Design „Atelier“ 3/5: Inseln und Displays (27.11.2026)

- Design „Atelier“, Schritt 3 von 5:
  - Inseln: Die Bereiche des Hauptfensters sind einzelne Flächen mit leicht gerundeten Ecken auf dunklerem Grund. Die bisherigen Trennlinien sind die Abstände dazwischen – ziehen lässt sich dort wie bisher. Titelzeile, Ansichtsleiste und Fußzeile liegen auf dem Grund.
  - Displays: Die Transport-Anzeige, die Effektbilder, die Ausgangs-Analyse und die Wellen- und Kurvenbilder der Instrumente sind in beiden Themen dunkel mit Bernstein-Schrift. Technisch sieht ein Display dieselben Farbschlüssel mit eigenen Werten; die gewählte Akzentfarbe wirkt auch dort.
  - Menüs und Tooltips, die sich aus einem Display öffnen (Tempo, Taktart, Tonart), behalten die Farben des Themas.
- Vier Bilder sind im hellen Thema noch hell (FM-Hüllkurve zum Ziehen, Leslie, Überlappungs-Spektrum, Song-Wellenform der Stem-Trennung): Dort liegen Beschriftungen des Themas über dem Bild, das braucht einen eigenen Blick.
- Nicht hier prüfbar: Abstände und Rundungen am Bildschirm.

## Design „Atelier“ 2/5: Pegelanzeigen als LED-Kette (27.11.2026)

- Design „Atelier“, Schritt 2 von 5: Jede Pegelanzeige ist jetzt eine LED-Kette wie im Entwurf – ein gemeinsames Steuerelement für Spurköpfe, Inspektor, Mixer, einfachen Mix, Vollbild-Mixer und das Aufnahme-Fenster. Unbeleuchtete Segmente bleiben sichtbar; die gehaltene Spitze im Aufnahme-Fenster ist ein einzelnes helles Segment.
- Lautheit (Vollbild-Mixer) und Auslastung je Kern (Kopfleiste) verwenden dieselbe Kette.
- Fix: Mehrere Fortschrittsbalken hatten keinen eigenen Stil und erschienen im Windows-Standard (Master-Assistent, Latenzmessung, Stem-Trennung, Modell-Download, Ersteinrichtung). Alle Fortschrittsbalken haben jetzt ein einheitliches Aussehen, auch der „unbestimmte“.
- Der Export-Fortschritt in der Statuszeile ist ein Fortschrittsbalken statt einer Pegelanzeige.

## Design „Atelier“ 1/5: Farben, Radien, Akzent (27.11.2026)

- Neues Design „Atelier“, Schritt 1 von 5 – die Grundlage, auf der die nächsten Schritte aufbauen:
  - Farben beider Themen neu: dunkel warm und fast schwarz, hell Papierweiß auf warmgrauem Grund; Spurfarben und Statusfarben kräftiger. Warnfarbe ist jetzt Gelb, damit sie sich vom Bernstein-Akzent unterscheidet.
  - Akzentfarbe Bernstein als neue Vorgabe. Vorhandene Einstellungen werden einmal umgestellt; danach gilt wieder die eigene Wahl. Die bisherigen sechs Farben bleiben wählbar.
  - Schrift auf der Akzentfarbe richtet sich nach deren Helligkeit (dunkel auf Bernstein und Orange, sonst weiß). Schrift auf Spurfarben, Aufnahme-Rot und Status ist immer dunkel.
  - Radien deutlich kleiner als im Entwurf (2/3/4/5/6/7 px statt 3/5/8/10/14/18).
  - Plastik der Bedienelemente kräftiger (Lichtkante, Verlauf, eingelassene Bahnen).
  - Neue Farbrollen für die folgenden Schritte: Display (in beiden Themen dunkel mit Bernstein-Schrift) und unbeleuchtetes Pegel-Segment.
- Noch nicht in diesem Schritt: Pegelanzeigen als LED-Kette, Displays, Inseln mit Abstand, Menüs und Zieh-Elemente.
- Nicht hier prüfbar: das Aussehen selbst (die Oberfläche läuft nur unter Windows).

## Abhörschutz am Ausgang (27.11.2026)

- Neu: Abhörschutz am Ausgang zur Soundkarte (Einstellungen › Audio, „Lautsprecher und Ohren schützen“, als Vorgabe an). Er wirkt nur auf das, was du hörst – nicht auf Export, Einfrieren und Pegelanzeigen:
  - Unter 0 dBFS bleibt das Signal unverändert.
  - Spitzen über 0 dBFS werden zurückgeregelt statt hart abgeschnitten.
  - Bei extremem Pegel (über +12 dBFS, typisch für eine Rückkopplung oder ein fehlerhaftes Plugin) wird der Ausgang auf −12 dBFS gesenkt, bis sich das Signal eine Sekunde beruhigt hat; die Statuszeile meldet das.
  - Ungültige Werte aus einem Plugin (NaN, unendlich) werden zu Stille.
- Übersteuerung zeigen Pegelanzeigen und Smart Doctor weiterhin an. Die Audio-Diagnose zählt die Eingriffe des Schutzes.
- Der Schutz kostet keine Latenz (kein Vorgriff); dafür ist das Zurückregeln bei Spitzen nicht so sauber wie ein Limiter im Master.

## Schutz vor Drosselung und Ruhezustand (27.11.2026)

- AF.MIXER meldet Windows jetzt, dass der Prozess nicht gedrosselt werden soll: kein Effizienzmodus, keine Verlagerung auf Effizienzkerne und kein grober Zeitgeber, wenn das Fenster im Hintergrund oder minimiert ist.
- Während Wiedergabe, Aufnahme und Export geht der Rechner nicht von selbst in den Ruhezustand. Danach gilt wieder die Energieeinstellung von Windows. Der Bildschirm darf weiterhin ausgehen.
- Ob Windows die Einstellung angenommen hat, steht im Diagnoseprotokoll.
- Nicht hier prüfbar: beide Windows-Aufrufe laufen nur dort; lehnt Windows sie ab, verhält sich das Programm wie bisher.

## Mehrkern-Verarbeitung mit Audio-Vorrang (27.11.2026)

- Die Worker-Threads der Mehrkern-Verarbeitung melden sich jetzt bei Windows als Audio-Threads an („Pro Audio“), so wie der Thread des Treibers. Der Audio-Thread wartet in jedem Block auf sie – wurde bisher einer von einem anderen Programm verdrängt, kam der ganze Block zu spät.
- Export, Einfrieren und Vorausberechnung rechnen mit normaler statt höchster Priorität. Sie liefen bisher mit demselben Vorrang wie die Wiedergabe und konnten ihr Rechenzeit wegnehmen.
- Nicht hier prüfbar: die Anmeldung bei Windows selbst (läuft nur dort). Schlägt sie fehl, arbeiten die Worker wie bisher weiter.

## Speicherbereinigung für Echtzeit-Audio (27.11.2026)

- Die .NET-Speicherbereinigung läuft jetzt im Modus für anhaltend niedrige Latenz: Große Läufe arbeiten im Hintergrund und halten die Threads nur kurz an.
- Gemessen: Der Audio-Thread fordert beim Abspielen keinen Speicher an – geprüft mit allen 13 Beispielprojekten und ab jetzt durch einen Test abgesichert. Die Läufe der Speicherbereinigung entstehen also durch die Oberfläche, nicht durch die Tonberechnung.
- Die Lastanzeige je Kern legt nicht mehr bei jeder Aktualisierung einen neuen Puffer an.
- Nicht hier prüfbar: die Wirkung auf einem echten Rechner – dafür ist die Audio-Diagnose da (Zeile „Speicherbereinigung“ vor und nach diesem Stand vergleichen).

## Audio-Diagnose in den Einstellungen (27.11.2026)

- Neu: Einstellungen › Audio zeigt eine Audio-Diagnose, die zweimal je Sekunde aktualisiert wird:
  - Auslastung im Mittel und der schlechteste einzelne Block seit dem Zurücksetzen, dazu die Puffergröße in Millisekunden.
  - Aussetzer und – neu gemessen – verspätete Weckrufe: wie oft und wie lange Windows den Audio-Thread zu spät geweckt hat. Das ist die Ursache für Knackser bei niedriger Auslastung und war bisher unsichtbar.
  - Speicherbereinigung der .NET-Laufzeit: Anzahl der Läufe und Summe der Pausen.
  - Die teuersten Spuren mit ihrer Rechenzeit je Block (Instrument und Kanalzug zusammen).
  - „Zähler zurücksetzen“ beginnt eine neue Messung.
- Die Rechenlast in der Kopfleiste und der Aussetzer-Zähler bleiben unverändert.

## Neuer Effekt: Tremolo / Auto-Pan (27.11.2026)

- Neu in der Effekt-Kette: „Tremolo / Auto-Pan“.
  - Takt: Notenwerte von 1/32 bis 1/1 (mit Triolen und Punktierten), beim Abspielen fest am Raster – oder „Frei (Hz)“ von 0,1 bis 20 Hz.
  - Form: Sinus, Dreieck, Rechteck (Zerhacker), Säge ab (Trance-Gate), Säge auf (Anschwellen). „Glätten“ nimmt den Kanten das Knacken.
  - Stereo: 0 % = Tremolo, 100 % = Auto-Pan. Die Kennlinie hält dabei die Gesamtlautstärke gleich (kein Loch in der Mitte).
  - Art „Harmonisch“: Tiefen und Höhen bewegen sich gegenläufig, wie bei den Röhren-Tremolos der frühen 60er.
  - Sechs Presets; Bild auf der Karte mit ziehbaren Punkten für Tiefe und Stereo.
- Fix: Frequenzen unter 20 Hz wurden auf ganze Hertz gerundet angezeigt (Chorus- oder Phaser-Tempo 0,3 Hz stand als „0 Hz“ da). Jetzt mit Nachkommastellen.
- Nicht enthalten: In AF Pads und im AF Sampler (eigene Effekt-Plätze der Instrumente) steht das Tremolo noch nicht zur Wahl.

## ASIO: Änderung im Treiberfenster führt nicht mehr zum Absturz (27.11.2026)

- Fix: Wurde im Einstellfenster des ASIO-Treibers ein Wert geändert (Puffergröße, Abtastrate), konnte AF.MIXER abstürzen. Drei Ursachen im Code, alle behoben:
  - Der Neustart der Ausgabe nach der Änderung konnte mit einer treibereigenen Fehlerart scheitern, die nirgends abgefangen wurde. Solche Fehler werden jetzt einheitlich gemeldet und abgefangen (auch beim Abfragen der Abtastrate und beim Öffnen des Treiberfensters).
  - Lief der Treiber gerade nicht (in den Audio-Einstellungen gewählt, aber noch nicht übernommen), wurde er nur für den Aufruf des Fensters geöffnet und sofort wieder freigegeben – das Fenster blieb aber offen. Jetzt bleibt der Treiber offen und dieselbe Instanz wird beim Start der Ausgabe weiterverwendet.
  - Verlangt der Treiber einen Neustart, wird die Ausgabe jetzt sofort angehalten statt erst nach der kurzen Wartezeit – der Treiber baut in dem Moment seine Puffer um.
- Neu: Lässt sich der ASIO-Treiber nicht (wieder) starten, erscheint eine Meldung mit dem Grund, und AF.MIXER schaltet auf das Standardgerät von Windows (WASAPI) um. Die gespeicherte ASIO-Auswahl bleibt erhalten; beim nächsten Programmstart oder über die Audio-Einstellungen wird der Treiber wieder verwendet.
- Lässt sich das Treiberfenster nicht öffnen, steht der Grund unter der Pufferliste.
- Nicht hier prüfbar: das Verhalten mit einem echten ASIO-Treiber. Stürzt der Treiber selbst ab (Fehler in dessen eigener Programmbibliothek), kann AF.MIXER das nicht abfangen.

## Audio: kleine Puffer im geteilten Modus (27.11.2026)

- Neu: Im geteilten WASAPI-Modus (ohne „Exklusiv“) kann AF.MIXER jetzt den kleinsten Puffer nutzen, den Windows 10/11 für das Gerät anbietet (IAudioClient3). Andere Programme bleiben dabei hörbar – anders als bei ASIO oder im exklusiven Modus.
- Die Pufferliste zeigt dafür einen eigenen Eintrag „kleinster Windows-Puffer“ mit der tatsächlichen Größe. Größen zwischen diesem Wert und dem Standardtakt von Windows gibt es im geteilten Modus nicht; sie werden nicht mehr angeboten, weil Windows sie ohnehin auf den Standardtakt angehoben hat.
- Voraussetzung: Die Abtastrate des Projekts entspricht der in Windows eingestellten Rate des Geräts, und der Treiber unterstützt kleine Takte. Trifft das nicht zu, sagt der Hinweis unter der Liste, woran es liegt.
- Auch der Aufnahmeeingang verwendet dann den kleinen Takt, wenn seine Abtastrate passt.
- Lehnt Windows den kleinen Puffer beim Start ab, läuft die Ausgabe mit dem Standardpuffer weiter; der Grund steht im Diagnoseprotokoll.
- Nicht hier prüfbar: Ob und wie klein der Puffer wird, hängt vom Treiber ab (typisch 2–3 ms bei aktuellen Treibern, bei manchen älteren nur 10 ms).

## Plugins: Regler im Plugin-Fenster bremsen das Programm nicht mehr (27.11.2026)

- Fix: Sobald im Fenster eines Plugins (VST3/CLAP) ein Regler bewegt wurde, war AF.MIXER praktisch nicht mehr bedienbar.
- Ursache: Das Plugin meldet beim Ziehen hunderte Wertänderungen je Sekunde. Jede einzelne löste im Oberflächen-Thread eine volle Aktualisierung aus: alle Parameter des Instruments neu an die Engine, alle Regler-Objekte aufgefrischt (ein Plugin hat leicht über tausend), die Regler der Karte neu sortiert und neu aufgebaut, dazu je Meldung ein eigener Aufruf im Oberflächen-Thread und je Beschriftung eine Suche durch alle Parameter.
- Jetzt werden die Meldungen einmal je Bild abgeholt; je Parameter zählt nur der letzte Wert. Aktualisiert werden nur die betroffenen Regler, die Engine einmal je Bild.
- Die Regler „zuletzt bewegt“ auf der Karte behalten ihren Platz; die Karte baut ihre Regler nur neu auf, wenn ein neuer Parameter dazukommt – nicht bei jeder Bewegung.
- Meldet ein Plugin sehr viele Parameter auf einmal (Preset-Wechsel in seiner Oberfläche, mehr als 24), werden die Werte übernommen, aber nicht einzeln als Rückgängig-Schritt und nicht als „zuletzt bewegt“ geführt.
- Gemessen im Test (Plugin mit 2000 Parametern, 300 Meldungen je Bild): vorher 1–1,5 Sekunden Rechenzeit je Bild allein in der Logik, jetzt etwa 1 Millisekunde.

## Regler in Modulen mit Gruppen verlieren die Maus nicht mehr (27.11.2026)

- Fix: Regler in Modulen mit Gruppen-Reitern ließen sich nicht in einem Zug ziehen – z. B. „Abklingen“, „Stimmung“ und „Ton“ in AF Pads → Pads → Ebenen → Synth: Der Regler folgte der Maus nur ein Stück und blieb dann stehen.
- Ursache: Die Gruppe lieferte der Oberfläche bei jeder Wertänderung eine neue Liste ihrer Regler. Die Oberfläche baute daraufhin alle Regler der Gruppe neu auf; der Regler, der gerade gezogen wurde, verlor dabei die Maus. Jetzt bleibt es dieselbe Liste, solange sich die Auswahl nicht ändert.
- Gleiches Muster geprüft und behoben: Gruppen in allen Instrumenten mit Modul-Ansicht (u. a. AF Wave), Regler der Spielweise in AF Keys, Klang-Module im AF Sampler, Plätze der Modulations-Matrix und Ebenen-Marken in AF Pads.
- Die Änderung von gestern (Synth-Klang erst neu rechnen, wenn der Regler kurz ruht) bleibt; sie hält das Ziehen flüssig, war aber nicht die eigentliche Ursache.

## Mixer: Ausgangs-Analyse mit sechs Ansichten (26.11.2026)

- Im Mixer (Dock und Vollbild) steht ganz rechts neben dem Master die neue Ausgangs-Analyse: eine grafische Anzeige des Signals hinter den Master-Effekten – das, was an die Lautsprecher und in den Export geht.
- Sechs umschaltbare Ansichten: **Spektrum** (Kurve 20 Hz–20 kHz mit Spitzenhaltung), **Terzbänder** (30 Balken mit Spitzenhaltung), **Spektrogramm** (Spektrum über die Zeit), **Oszilloskop** (links und rechts, am Nulldurchgang gehalten), **Stereobild** (Goniometer mit Korrelation und Balance) und **Lautheit-Verlauf** (Momentan-Lautheit der letzten 30 Sekunden mit Ziel-Linie).
- Unter der Grafik stehen die Messwerte in Worten (lauteste Frequenz, Spitzenpegel, Korrelation und Balance bzw. M/S/I in LUFS).
- Einklappbar über den Knopf ≋ (eingeklappt und unsichtbar wird nichts gerechnet); Ansicht und Zustand werden gespeichert. Gemessen wird etwa 25-mal je Sekunde aus Ringpuffern, ohne Eingriff in den Audio-Thread.
- Technik: neuer Stereo-Ringpuffer am Master-Ausgang; das Spektrum wertet je Band das lauteste FFT-Fach aus, damit schmale Töne nicht zwischen Messpunkten verschwinden.

## AF Pads: Klangkarte mit Zoom und Verschieben (26.11.2026)

- Klangkarte: Zoom bis 12-fach über einen Regler unter der Karte oder das Mausrad (zoomt um den Mauszeiger). Die Punkte bleiben gleich groß und rücken auseinander – dicht liegende Klänge lassen sich einzeln treffen.
- Vergrößert: auf freier Fläche drücken und ziehen verschiebt den Ausschnitt (er bleibt in der Karte). „Ganze Karte“ zeigt wieder alles.
- Unverändert: Überstreichen spielt an, Klick legt aufs gewählte Pad, Drücken auf einem Punkt und Ziehen legt ihn auf ein Pad.

## AF Pads: Pads beim Mischen, Synth-Regler (26.11.2026)

- Mischen: Rechts stehen jetzt die Pads der Bank wie bei „Pads“ und „Zerlegen“ – Pad anspielen und die Einstellungen der Kanalzüge direkt hören.
- Fix: Die Regler „Abklingen“, „Stimmung“ und „Ton“ der Synth-Ebene (Pads → Ebenen → Synth) ließen sich mit der Maus nicht zuverlässig stellen. Ursache: Jede Mausbewegung rechnete den Synth-Klang sofort neu (für Instrument und Wellenform, gemessen 30–70 ms je Schritt), der Regler hinkte der Maus hinterher. Jetzt folgt der Regler sofort; Klang und Wellenform werden neu gerechnet, sobald der Regler kurz ruht (90 ms) – oder sofort beim nächsten Schlag auf ein Pad.
- Geprüft wurden alle Regler der Pad-Seite (Messung je Regler): Betroffen waren genau diese drei; „Dehnen“ der Datei-Ebenen rechnet ebenfalls neu und ist mit abgesichert. Alle übrigen Regler reagieren in 1–2 ms.

## Clip-Launcher-Knöpfe und Solo im Spurkopf (26.11.2026)

- Clip-Launcher: Ein belegter Knopf ist ganz in der Spurfarbe gefüllt und plastisch wie der leere Knopf (bisher eine halb durchsichtige Fläche); Schrift in Kontrastfarbe. Die Abspiel-Linie liegt am unteren Rand über die ganze Breite, hell auf dunkler Bahn – auf jeder Spurfarbe zu sehen.
- Solo im Spurkopf (alle Stufen): Einschalten schaltet das Solo aller anderen Spuren aus. Mit Strg+Klick bleiben die anderen (mehrere Spuren solo). Im Mixer bleibt Solo wie bisher.

## Eigene Loops löschen (26.11.2026)

- Browser → Loops: Bei einem gewählten eigenen Loop gibt es in der Karte „Löschen …“. Nach einer Rückfrage wird die Datei aus dem Loop-Ordner entfernt und der Loop verschwindet aus der Liste.
- Mitgelieferte Loops lassen sich nicht löschen. Ein Loop, der im offenen Projekt verwendet wird, bleibt (mit Hinweis), damit kein Clip seinen Klang verliert.

## Neues Beispielprojekt „Maschinenhalle“ (26.11.2026)

- Dreizehntes Beispiel: „Maschinenhalle – Industrial-Shuffle“ (eigene Komposition, cis-Moll, knapp zwei Minuten). Dunkel, wenig Pop, kaum Akkorde.
- Im Mittelpunkt stehen einstimmige Synth-Linien: ein bluesiges Riff mit der verminderten Quinte (trocken, kurzes Echo), ein knurrender Bass, eine pulsierende Sequenz, ein schreiender Sync-Lead mit langer absteigender Linie (alle drei aus AF Mono) und ein Maschinen-Drone; dazu harte FM-Akkorde nur auf den Akkordwechseln der Refrains.
- Groove: Werks-Kit „Industrial“ von AF Pads, Kick stampft auf jeder gefühlten Viertel, Clap und Snare auf 2 und 4, Metall auf den Synkopen.
- Notiert im halben Tempo (64 BPM, gefühlt 128); den Shuffle macht der Swing der Clips (67 %) – zum Nachsehen im Drum-Editor und in der Piano-Roll.
- Lautheit wie die übrigen Beispiele (gemessen −13,9 LUFS).

## Neues Beispielprojekt „Sperrstunde“ (26.11.2026)

- Zwölftes Beispiel: „Sperrstunde – Nacht-Pop der 80er“ (eigene Komposition, g-Moll, 106 BPM, knapp zweieinhalb Minuten).
- Stil: pulsierender Achtelbass, gedämpftes Clavinet-Riff mit Echo an der Stelle der Gitarre, große Gated Snare auf eigenem Mixer-Kanal, Streicher ab dem Vor-Refrain, Stabs im Refrain.
- Melodisch eigen: Im Refrain ruft der Chor (AF Wave) in stampfenden Vierteln, der Vokal-Lead antwortet mit langen hohen Tönen auf den Offbeats; die Strophe singt lange, vorgezogene Töne mit dorischer Farbe, der Vor-Refrain steigt in Vierteltriolen.
- Lautheit wie die übrigen Beispiele (gemessen −14,5 LUFS).

## Neues Beispielprojekt „Glasfassade“ (26.11.2026)

- Elftes Beispiel: „Glasfassade – Synth-Instrumental der 80er“ (eigene Komposition, c-Moll, 112 BPM, gut eineinhalb Minuten).
- Bewusst sparsam mit fünf Spuren, damit jedes Instrument für sich zu hören ist: trockener Drumcomputer mit Handclaps (kurzes Gate), synkopierter Juno-Bass, ein staccato gespielter Square-Lead mit Sprüngen und Pausen und leisem Slapback-Echo, eine Marimba, die in den Pausen antwortet und die Bridge allein spielt, und eine leise Fläche nur in Thema B, Bridge und Schluss.
- Lautheit wie die übrigen Beispiele (gemessen −14,9 LUFS).

## Neues Beispielprojekt „Drehmoment“ (26.11.2026)

- Zehntes Beispiel: „Drehmoment – Hi-NRG der 80er“ (eigene Komposition, h-Moll, 130 BPM, gut zwei Minuten; der letzte Refrain steht einen Ganzton höher in cis-Moll).
- Stil: Kick auf jedem Viertel, galoppierender Oktavbass in Sechzehnteln, offene Hi-Hat auf den Offbeats, Clap und Snare zusammen, Orchester-Hits vom DX7 (als Dreiklänge, die auch der Rückung folgen), Brass-Stabs auf den Offbeats, Streicher im Refrain, Synth-Stimmen im Breakdown, Tom-Fahrt vor der Rückung.
- Melodisch bewusst anders als die übrigen Beispiele: tiefe, rhythmische Strophe auf wiederholten Tönen mit phrygischer Farbe (C über h-Moll) und dem Leitton Ais, Oktavsprünge im Vor-Refrain, Refrain-Hook auf wiederholten Tönen im 3-3-2-Rhythmus der Sechzehntel mit Sprüngen in Akkordtönen.
- Lautheit wie die übrigen Beispiele (gemessen −14,5 LUFS).

## Neues Beispielprojekt „Neonküste“ (26.11.2026)

- Neuntes Beispiel: „Neonküste – TV-Thema der 80er“, ein Instrumental im Stil der Titelmusiken von Krimiserien der mittleren 80er (eigene Komposition, f-Moll, 122 BPM, rund zwei Minuten).
- Zu hören und zu entdecken: pausenloser Sechzehntel-Sequenzbass (Jupiter-8), Drumcomputer aus AF Pads mit harter Gated Snare auf eigenem Mixer-Kanal und Simmons-Fahrten mit Tonhöhen-Locks, OB-X-Brass-Stabs über den Akkord-MIDI-Effekt, pulsierendes Arpeggio, weite Fläche mit Phaser, Sync-Lead mit punktiertem Echo, DX7-Röhrenglocken, VCA-Gruppe „Synths“. Aufbau: Intro, Thema A, Thema B, Thema A, Thema B, Solo, Thema B, Schluss.
- Zu finden wie die anderen Beispiele auf der Startseite und im Menü; Lautheit wie die übrigen Beispiele (gemessen −14,8 LUFS).

## AF Pads: Grenzen beim Zerlegen ziehen (26.11.2026)

- In „Zerlegen“ lassen sich die Grenzen zwischen den Stücken mit der Maus verschieben: an der orangen Linie (Griff oben, Mauszeiger ↔) packen und ziehen; beim Loslassen gilt die neue Stelle. Ist die Art nicht „Manuell“, wird sie beim ersten Ziehen auf „Manuell“ umgestellt, die übrigen Grenzen bleiben, wo sie waren.
- Eine Grenze stoppt kurz vor ihren Nachbarn; die Grenze am Anfang bleibt fest. Bei Stücken aus einer Bibliothek sind die Grenzen fest.
- Klick ohne Ziehen wie bisher: setzt oder entfernt eine Grenze; ein Stück aus der Fläche auf ein Pad ziehen wie bisher.
- Fix: Klick in die Wellenform schaltet auf „Manuell“ um, die Einstellungen der vorherigen Art (z. B. Empfindlichkeit) blieben aber sichtbar – jetzt werden sie ausgeblendet.

## AF Pads: zerlegte Stücke zu leise (26.11.2026)

- Fix: Ein Stück aus „Zerlegen“ klang auf dem Pad viel leiser als beim Vorhören bzw. im Loop. Zwei Ursachen: Das Pad behielt Pegel und Klangformung seines bisherigen Klangs (Becken- und Hi-Hat-Pads der Kits liegen bei −6 bis −10 dB), und die Ausgangsreserve von AF Pads (etwa −10,5 dB) wurde nicht ausgeglichen.
- Jetzt klingt ein Stück auf dem Pad bei vollem Anschlag so laut wie im Loop: Die Ebene gleicht die Ausgangsreserve aus, Pegel, Panorama, Stimmung, Filter, Verzerrung und Bit-Tiefe des Pads gehen auf neutral (Choke-Gruppe und Mischpult-Weg bleiben). Gilt fürs Ziehen auf ein Pad, „Auf gewähltes Pad legen“, „Auf Pads legen“ (das Muster spielt den Loop jetzt in Originallautstärke nach), Vorschläge und Bibliotheks-Samples.

## Einstieg: Solo, Aufnahme und einfacher Mix (26.11.2026)

- Spurkopf im Einstieg: neben M jetzt auch S (Solo) und R (aufnahmebereit).
- Aufnahme im Einstieg: Aufnahme nimmt immer auf die gewählte Spur auf. Es ist höchstens eine Spur aufnahmebereit; R einschalten wählt die Spur, eine andere Spur wählen schaltet R der bisherigen aus (nicht während einer Aufnahme). Auch ohne R nimmt die Aufnahmetaste auf die gewählte Spur auf (Audiospur: wird automatisch bereit).
- Einfacher Mix: senkrechte Fader mit Stereo-Pegel je Spur (Doppelklick = 0 dB), darunter Wert, Bewertung, Stumm und Solo; Master ebenso mit Export. Viele Spuren: waagerecht blättern.
- Die Höhe des einfachen Mix ist mit der Trennlinie darüber ziehbar und wird getrennt von der Dock-Höhe gespeichert (Vorgabe 260, mindestens 170 Pixel).

## Clip als Loop speichern (26.11.2026)

- Neuer Eintrag „Als Loop speichern …“ im Kontextmenü jedes Clips. Ein Dialog fragt nach dem Namen (vorgeschlagen: Name des Clips).
- MIDI-Clips werden mit Instrument, MIDI-Effekten und allen aktiven Effekten der Spur gerechnet (ausgeschaltete wirken nicht); Lautstärke, Panorama, Sends und Automation der Spur bleiben außen vor. Audio-Clips klingen wie im Clip (Ausschnitt, Warp, Blenden, Clip-Lautstärke), ohne Spureffekte.
- Nahtlos wie die mitgelieferten Loops: Der Clip läuft zweimal, der zweite Durchgang wird gespeichert – Hall- und Release-Fahnen des Endes liegen am Anfang.
- Ziel: Ordner „Loops“ im Arbeitsordner, der automatisch als eigener Loop-Ordner eingetragen wird; der Loop-Browser liest danach neu ein. Dateiname „Name - 120 BPM - Am.wav“ (Schlagzeug ohne Tonart), bei gleichem Namen mit „(2)“.
- Loop-Browser: Eine Tonart hinter dem Tempo im Dateinamen hat Vorrang (das „E“ in „E-Piano“ wird nicht mehr als Tonart gelesen).

## Clip-Griffe an beiden Rändern (25.11.2026)

- Am gewählten Clip und am Clip unter der Maus erscheinen links und rechts schmale Griffe.
- Rechter Griff: Länge ändern (wie bisher, jetzt sichtbar). Linker Griff (neu): Anfang verschieben, das Ende bleibt stehen. MIDI-Noten rücken mit, Noten vor dem neuen Anfang fallen weg (Zurückziehen bringt sie wieder); bei Audio beginnt die Datei an der passenden Stelle, nach links höchstens bis zum Anfang der Aufnahme. Raster wie beim Verschieben, Alt = frei, Esc bricht ab, ein Rückgängig-Schritt.

## Clip-Darstellung im Arrangement (25.11.2026)

- Kopfleiste: Jeder Clip hat oben eine deckende Leiste in der Spurfarbe mit dem Namen (bei mehreren Takes mit Take); die Schrift ist automatisch hell oder dunkel, je nach Spurfarbe. Die Fläche darunter ist hell und ruhig, der Rahmen kräftiger.
- Gefüllte Wellenform mit Pegelkern: Audio-Clips zeigen die Spitzen als helle Hüllkurve und den Effektivpegel (RMS) als dunkleren Kern, um eine feine Mittellinie. Blenden bleiben als Linien sichtbar.
- MIDI-Clips: Die Deckkraft der Noten folgt der Anschlagstärke; rechts in der Kopfleiste steht der Tonumfang (z. B. „C4–C5“), wenn Platz ist.

## In Chops zerlegen (24.11.2026)

- Fix: „In Chops zerlegen …“ war immer ausgegraut. Aufnahmen sind im Projekt relativ zum Projektordner gespeichert („Audio/Take 1.wav“); die Prüfung hat diesen Pfad nicht aufgelöst und die Datei daher nie gefunden. Jetzt wird der Pfad wie bei der Wiedergabe aufgelöst.

- **Kontextmenü eines Audio-Clips › „In Chops zerlegen …“:** Ein kleiner Dialog fragt, welche Chops entstehen sollen (Gesang, Melodie, Bass, Drums – alle vorgewählt, mindestens einer). Nach OK trennt AF.MIXER die Aufnahme wie der AF Sampler (gleiches Modell, gleiche Stem-Einstellungen; einmal getrennte Dateien werden wiederverwendet) und legt je Chop eine Audiospur direkt unter der Spur des Clips an. Jede neue Spur hat einen Clip an derselben Stelle, gleich lang und gleich eingestellt (Ausschnitt, Warp, Blenden, Lautstärke, Transposition), Name „Spur – Melodie“ usw., Lautstärke und Panorama wie die Original-Spur. Die Original-Spur bleibt unverändert; alles ist ein Schritt im Verlauf.
- **Während der Trennung** zeigt die Statuszeile den Fortschritt; die Spuren erscheinen, sobald sie fertig ist. Läuft für dieselbe Datei schon eine Trennung (etwa im AF Sampler), wartet der Auftrag mit. Fehlt das Modell, öffnet sich wie im AF Sampler die Auswahl des Modells.
- **Neu im Dialogdienst:** Mehrfachauswahl mit Kästchen (`ShowMultiChoice`, Fenster `MultiChoiceWindow`).
- **Tests:** `ClipChopsTests` (Auswahl Melodie und Drums → zwei Spuren direkt darunter mit gleichem Clip auf den Stem-Dateien, Original unverändert, ein Rückgängig-Schritt; kein Eintrag bei MIDI-Clips).

## Absturz beim Laden im Instrument-Fenster (23.11.2026)

- **Behoben (Ursache gefunden, Stapelüberlauf):** Die Auswahl „Klang der Bibliothek“ im AF Sampler bekam nach jedem Laden eine neue Liste; die Auswahl setzt dabei ihren Index auf −1, der Setter machte daraus 0 und änderte den Klang – das erneuerte die Liste wieder, endlos (StackOverflowException in `SamplerParameters.Normalize`, ohne Fehlermeldung). Jetzt bleibt die Liste dieselbe, solange die Bibliothek bleibt, −1 und unveränderte Werte werden ignoriert, und `ChangeSound` läuft nie verschachtelt. Dieselbe Absicherung (−1 von einer Auswahl ist keine Wahl) gilt jetzt für alle Auswahlen mit Index in AF Pads (Art zu zerlegen, Raster, Effektart, Aufnahmequelle, Rückblick), im AF Sampler (Modulationsquelle und -ziel, Effektart), für Farbschema, Cue-Ausgang und Wavetable-Frame.
- **Vorsorge:** Ein Supertip schließt jetzt schon beim Drücken der Maus (vor dem Befehl) und hält keinen Verweis auf sein Element.
- **Nie mehr Absturz ohne Meldung:** Fehler im UI-Thread werden ins Diagnoseprotokoll (`%LOCALAPPDATA%\AF.MIXER\diagnose.txt`, mit Stapel) geschrieben und kurz gemeldet; AF.MIXER läuft weiter. Fehler in anderen Threads und unbeobachtete Aufgaben landen ebenfalls im Protokoll.
- **Tests:** `LoadWithOpenEditorTests` (Sound-Datei zweimal laden bei offenem Fenster; die Rückkopplung der Auswahl wird nachgestellt – auf dem alten Stand 201 Schreibvorgänge, jetzt keiner).

## Supertips: Korrektur (23.11.2026)

- **Dritte Korrektur – Abfrage statt Eingabe-Ereignisse:** Mit „Fix2“ erschienen an den meisten Stellen gar keine Tipps. Die Steuerung fragt die Maus jetzt alle 40 ms selbst ab (Element unter der Maus wie bei einem Klick, über gesperrten Elementen der sichtbare Baum) und hängt nicht mehr an Eingabe-Ereignissen, die Steuerelemente abfangen können. Gedrückte Maustaste schließt den Tipp und sperrt ihn bis zum nächsten Element. Fehler in der Steuerung werden abgefangen. Die ersten 60 Entscheidungen jeder Sitzung („tooltips: target …“, „show …“) stehen im Diagnoseprotokoll `%LOCALAPPDATA%\AF.MIXER\diagnose.txt`.

- **Zweite Korrektur – Anzeige ohne ToolTipService:** Im Instrument-Fenster und beim Wechsel zwischen Nachbarn (Einstieg → Standard → Experte) erschien der Tipp oft nicht oder verschwand bei der kleinsten Bewegung: Der ToolTipService von WPF und das Schließen beim Wechsel kamen sich in die Quere. Jetzt zeigt ContextHelp die Tipps selbst in einem eigenen Popup, das die Maus durchlässt (kein Steuerelement wird verdeckt, das Element darunter bleibt das Ziel); der ToolTipService ist ganz abgeschaltet. Bei jeder Mausbewegung wird das innerste Bedienelement bestimmt; wechselt es, schließt der Tipp und der neue folgt nach 0,09 s (erster nach 0,55 s). Nur gedrückte Maustasten (Ziehen) unterdrücken Tipps, nicht eine Mausaufnahme von Hover-Steuerelementen.

- **Behoben:** Seit „Anpassungen Schritt 5“ erschienen viele Tooltips nicht mehr (z. B. M, S und R im Spurkopf). Die eigene Anzeige-Steuerung ist wieder entfernt; Öffnen, Wartezeiten und Wechsel übernimmt wieder der ToolTipService von WPF, der das zuverlässig kann.
- **Geblieben ist, was neu war:** Jedes Bedienelement (Knopf, Schalter, Regler, Eingabefeld, Auswahl, Listen- und Menüeintrag, eigene Steuerelemente) bekommt beim Laden und beim ersten Betreten mit der Maus einen eigenen Super-Tooltip – auch ohne Hilfeschlüssel im XAML. Dadurch fällt kein Element mehr auf den Tooltip seines übergeordneten Elements zurück; Titel aus dem Element selbst, Beschreibung aus eigenem Hilfetext, Befehl oder Gruppe, zuletzt nach Art des Elements; Text-Tooltips aus XAML werden zu Super-Tooltips. Erreicht die Maus ein anderes Bedienelement (auch unter einem offenen Tooltip), schließt der alte sofort.

## Pad-Modus, Mischen in AF Pads, Choke-Gruppen (ab 23.11.2026)

**Schritt 1 – Reiter „Pad-Modus“ und Seite „Mischen“**
- **Neuer Reiter „Pad-Modus“** in AF Mono, AF Poly, AF Wave, FM-Synth, AF Keys und AF Organ (neben „Pad-Ziele“): Pad-Modus und Zurückfedern, im Experten-Modus die Physik. „Pad-Ziele“ zeigt nur noch die Achsen X, Y und Z mit ihren Zielen.
- **Physik:** immer zu sehen (Experte) und ausgegraut, solange sie aus ist. Zeile 1: Schalter, Fläche, Ränder, Anstoß bei Noten, „Anstoßen“; darunter die neun Regler in zwei statt drei Zeilen.
- **AF Pads › Mischen:** Die Pads fließen von links oben nach rechts unten und passen so ins Fenster, senkrecht blätternd (bisher eine Zeile über die Fensterbreite hinaus). Busse und Summe wie bisher, aber in einem eigenen Feld „Busse und Summe“, ebenfalls senkrecht blätternd.
- **Tests:** Reiterfolgen der sechs Instrumente angepasst.

**Schritt 2 – Choke-Gruppen**
- **Behoben:** Pads derselben Choke-Gruppe, die gleichzeitig angeschlagen werden (z. B. Kick und Hi-Hat auf demselben Schritt, nachdem die Kick in die Gruppe der Hi-Hats gelegt wurde), würgten sich gegenseitig ab – der zuerst verarbeitete Schlag blieb stumm. Schläge innerhalb von 5 ms gelten jetzt als gleichzeitig und klingen beide; ein späterer Schlag schneidet wie bisher ab (offene Hi-Hat).
- **Tests:** `AfPadsChokeTests` (4 Fälle: das abwürgende Pad klingt bei Schneiden und Ausblenden, gleichzeitige Schläge, Werks-Hi-Hats) und `ChokeGroupSetInTheEditor_PadsStillSound` (Choke-Gruppe im Editor setzen, dann über die Engine spielen).

## Anpassungen: Supertips, Statuszeile, neue Spuren, Ansichten (ab 23.11.2026)

**Schritt 1 – Ansichten und Inspektor**
- **Inspektor:** Breite mit der Maus ziehbar (200–520 px, Trennlinie rechts davon); die Breite bleibt gespeichert.
- **Gerätekette:** keine eigene Ansicht mehr in der Ansichtsleiste (Arrangement, Mixer, Editor, Automation, Routing); sie liegt in den Details der Spur unten. Strg+4 und das Menü „Ansicht“ zeigen sie dort.
- **Details der Spur:** Reiter „Routing“ entfällt (auch in der Symbolleiste links und im Menü); Alt+6 öffnet die Ansicht „Routing“. Der Reiter „Automation“ zeigt nur noch die Automation der im Arrangement oder Mixer gewählten Spur; alle Spuren zeigt die Ansicht „Automation“.
- **Tests:** `InspectorWidth_IsStoredAndClamped`, `DockAutomation_ShowsOnlyTheSelectedTrack`, angepasste Fälle für Gerätekette und Routing.

**Schritt 2 – Schleifen und Loops**
- **Kontextmenü eines Clips:** „Schleife über Clip“ setzt die Schleife genau auf Anfang und Ende des Clips und schaltet sie ein.
- **Kontextmenü eines Abschnitts (Lineal):** „Schleife über Abschnitt“.
- **Browser › Loops:** Der Chip „Passt zu …“ folgt jetzt sofort der Tonart des Projekts (auch beim Rückgängig machen); bisher blieb er auf der alten Tonart stehen. Er ist jetzt ein Schalter: eingeschaltet zeigt die Liste nur Loops in dieser Tonart (Schlagzeug passt immer). Auch die ♪-Kennzeichen der Loops folgen der neuen Tonart.
- **Tests:** `LoopKeyChip_FollowsTheProjectKey_AndFilters`, Schleife über Clip und Abschnitt.

**Schritt 3 – Neue Spuren und Ausgabegerät**
- **Neue Spur:** Jede neu hinzugefügte Spur wird gewählt und öffnet sofort ihr Fenster – das Instrument (bei Plugins mit dessen Oberfläche), bei Audiospuren das Fenster „Aufnahme“. Das gilt für „+ Spur“, das Menü, die Befehlspalette, den Plugin-Browser und Klänge, die auf eine freie Fläche gezogen werden.
- **Statuszeile:** rechts das aktuelle Ausgabegerät; ein Klick öffnet die Auswahl (bei WASAPI zuerst „Standardgerät von Windows“, darunter alle Geräte des Treibers, zuletzt „Audio-Einstellungen …“). Die Wahl gilt sofort, wird gespeichert, die übrigen Audio-Einstellungen bleiben. Die Liste wird bei jedem Öffnen neu ermittelt (auch alle anderen Auswahlknöpfe lesen ihr Menü jetzt beim Öffnen neu).
- **Tests:** `NewTrackAndOutputTests` (3 Fälle).

**Schritt 4 – Chops im Browser hörbar**
- **Browser › Klänge:** Die Werksklänge des AF Sampler mit Chops („Break-Chops 130“, „Soul-Song-Chops 86“) blieben beim Vorhören stumm: das Vorhör-Motiv lag ab C3, die Chops liegen ab C1. Jetzt spielen sie ihre Chops der Reihe nach (bis zu zwei Takte), so klingt der Song wie im Original.
- **Tests:** `SamplerChopPreviewTests` (3 Fälle; prüft auch, dass das alte Motiv stumm war).

**Schritt 5 – Supertips für jedes Bedienelement**
- **Neue Steuerung:** Die Tooltips von WPF (je Element, mit „sicherer Fläche“) sind ersetzt. Eine zentrale Steuerung verfolgt die Maus in allen Fenstern und Menüs und bestimmt bei jeder Bewegung das Bedienelement darunter: das innerste Steuerelement (Knopf, Schalter, Regler, Eingabefeld, Auswahl, Listen- und Menüeintrag, eigene Regler und Felder) – Teile einer Vorlage gehören zu ihrem Steuerelement – oder auf Beschriftungen und Flächen das innerste Element mit Hilfetext. Ein Element zeigt dadurch nie mehr den Tipp seines übergeordneten Elements.
- **Inhalt immer frisch und eigen:** Titel aus dem Element selbst (Titel, Name für Screenreader, Beschriftung, Kopf, erste Beschriftung im Knopf); Beschreibung aus eigener Beschreibung, eigenem Hilfetext oder dem Hilfetext des gebundenen Befehls, sonst aus der Gruppe („Taktart – …“), zuletzt eine Erklärung nach Art des Elements. So hat jedes Element einer Gruppe seinen eigenen Titel, und kein Bedienelement bleibt ohne Tipp. Gesperrte Elemente sagen „Gerade nicht verfügbar.“, Text-Tooltips aus XAML stehen als Hinweis darunter.
- **Anzeige:** erster Tipp nach 0,55 s, beim Wechsel zum Nachbarn nach 0,09 s; der Tipp nimmt keine Maus an (verdeckt den nächsten Knopf nicht), schließt sofort beim Verlassen, bei Klick, Taste, Mausrad und Ziehen und erst beim nächsten Element wieder auf; Trennlinien in Menüs und Bildlaufleisten haben keinen.
- **Texte:** 86 neue Hilfetexte (Einstellungen, Dialoge, Export, Ersteinrichtung, Projekt-Einstellungen, Hilfe-Center, Editoren, Pad-Menü …) für alle Bedienelemente, die bisher weder eigenen noch Gruppen-Text hatten. F1 nutzt dieselbe Bestimmung.
- **Prüfung:** `tools/check-tooltips.py` meldet Bedienelemente in XAML ohne eigenen oder Gruppen-Hilfetext (jetzt keine mehr).
- **Abnahme:** Abschnitt 32 in `docs/ABNAHME-WINDOWS.md` für alle zehn Anpassungen.

## Aufnahme-Fenster für Audiospuren (ab 23.11.2026)

Jede Audiospur bekommt ein eigenes Fenster „Aufnahme“, wie Instrumentspuren das Instrument-Fenster (Konzept „AF.MIXER – Aufnahme-Dialog für Audiospuren“, Leinwand „Aufnahme-Fenster für Audiospuren: zwei Vorschläge“). Entschieden: Entwurf A genau in seiner Optik, keine Online-Abfrage der CD-Titel, beim Einlesen einer CD standardmäßig hintereinander auf die Spur (auch Teilstücke), nur Windows 11 und neuer, die Lautstärke eines Programms im Windows-Mixer zählt bei der Aufnahme nicht mit.

**Schritt 1 – Quellenmodell und Fenster**
- **Quelle im Projekt** (`RecordingSourceDefinition` an der Spur): Art (Interface, Aufnahmegerät, Programm, gesamte Wiedergabe, alles außer AF.MIXER, Audio-CD), Kennung, Anzeigename, Summe Mono, Verstärkung, Phase, Rohsignal, Latenzausgleich, „Immer mithören“, CD-Titel und Bereich. Kanal, Stereo und Mithören beim Scharfschalten bleiben, wo sie waren. **Alte Projekte** öffnen unverändert und nehmen vom Interface auf.
- **Engine:** Jede weitere Quelle hat ihren eigenen Puffer, der fortlaufend umrechnet (kubisch interpoliert) und am Füllstand nachregelt, wenn ihre Uhr anders läuft (höchstens ±0,5 %); Spuren mit derselben Quelle teilen sich einen Strom. Die Spur summiert auf Wunsch zwei Kanäle zu Mono, verstärkt digital (−24 … +24 dB) und kehrt die Phase um. Aufnahmen verschieben jede Spur um die Latenz *ihrer* Quelle plus Latenzausgleich. „Probe“ nimmt fünf Sekunden auf, ohne Clip im Projekt.
- **Fenster „Aufnahme – Spur“** (nicht modal, eines je Spur, Entwurf A): Titelzeile 52 px mit Spur, Stufe und „Scharf“; links die Quellenart mit Anzahl (Eingänge, Mikrofone, Audio-CD, Anwendungen) und „Zuletzt auf dieser Spur“; in der Mitte die Quellen mit kleinem Pegel (Interface-Kanäle mono und als Paar, weitere Eingänge, Mikrofone mit Webcam- und Headset-Symbol, Programme mit „nur mit Ton“ und Suche, Laufwerke); rechts Kopf mit Format und Zustand, Kanal, Verstärkung, Mithören (Aus, Beim Scharfschalten, Immer) und Projekt-Rate, im Experten-Modus Phase, Rohsignal, Latenzausgleich, Puffer und Takt; Hinweise des Coaches mit Ursache und Lösung; unten der große Pegel mit Zielbereich (−18 … −6 dBFS), gehaltener Spitze, Urteil in Worten und „Probe 5 s“. Jede Wahl gilt sofort und lässt sich rückgängig machen; Ziehen an der Verstärkung ist ein Schritt.
- **Öffnen:** Kontextmenü der Spur und Eingangsmenü „Aufnahmequelle …“, Knopf „Quelle“ im Inspector, Menü Spur (Strg+Umschalt+R); wer eine Audiospur ohne Eingang scharf schaltet, bekommt das Fenster von selbst.
- **Design System:** neue Farben `status-error-text` und `status-error-soft` für Fehler-Chips.
- **Tests:** `RecordingSourceTests` (8 Fälle: Schlüssel und Kopien, Speichern und alte Projekte, Summe/Verstärkung/Phase einer weiteren Quelle, „Immer mithören“, Umrechnen 48 → 44,1 kHz mit 0,3 % schnellerer Uhr, Vorrat, Spitzen, Latenz je Quelle), `RecordingWindowTests` (14 Fälle: Fenster je Spur, Interface-Paar mit Rückgängig, Mikrofon mit Strom und „Zuletzt“, Verstärkung als ein Schritt, Mithören und Programme, Stufen, Urteil, Probe, Scharf ohne Eingang, fehlende Quelle, leere Seiten, Menüs, gemeinsame Ströme, Skala).

**Schritt 2 – Mehrere Geräte, Mikrofone, Webcams**
- **Aufnahmegeräte über WASAPI** (`RecordingSourceService` in der Audio-Schicht) laufen zusätzlich zum Interface und untereinander gleichzeitig; jedes mit eigenem Strom in der Abtastrate der Engine, den Rest gleicht der Puffer aus (Takt). Das Gerät, das schon als Interface-Eingang läuft, steht nicht ein zweites Mal in der Liste.
- **Sortiert nach Bauform:** Mikrofon, Headset und Hörer unter „Mikrofone“, Line, S/PDIF und Unbekanntes unter „Eingänge › Weitere Eingänge“. **Webcams** erkennt AF.MIXER an der gemeinsamen Gerätegruppe mit der Kamera (Container-ID), sonst am Namen; sie heißen „Webcam – Name“ und tragen das Kamera-Symbol. **Bluetooth-Headsets** bekommen den Hinweis, dass Windows dabei die Wiedergabe-Qualität senkt.
- **Abgezogen oder deaktiviert:** Geräte bleiben gedimmt in der Liste („Nicht angeschlossen“, „Deaktiviert“). Wird ein laufendes Gerät abgezogen, meldet die Spur „Quelle fehlt“; steckt man es wieder an, nimmt sie von selbst wieder auf (Gerätemeldungen von Windows).
- **Datenschutz:** Ist „Desktop-Apps Zugriff auf das Mikrofon erlauben“ aus, tragen die Geräte den Chip „Gesperrt“, das Fenster erklärt es und öffnet auf Knopfdruck die Mikrofon-Einstellung von Windows. Belegt ein anderes Programm ein Gerät exklusiv, sagt das Fenster auch das.
- **Rohsignal** (Experte): ohne Klangverbesserung von Windows, wenn der Treiber es anbietet (sonst gesperrt mit Grund); Format des Geräts (Abtastrate, Bittiefe, Kanäle) und gemessene Latenz stehen unter dem Namen.
- **Tests:** `RecordingWindowTests` um 3 Fälle (Wiederöffnen nach dem Abziehen, Sperre durch den Datenschutz, Anstecken eines Bluetooth-Headsets).

**Schritt 3 – Anwendungen**
- **Programmliste:** sichtbare Hauptfenster mit Titel und Programmen mit Tonsitzung, je Programmdatei ein Eintrag mit Name aus der Programmdatei („Google Chrome“), Fenstertitel und Anzahl der Fenster. Unterprozesse zählen zu ihrem Programm (ein Browser spielt Ton in einem Unterprozess). Der kleine Pegel kommt aus den Tonsitzungen von Windows (zehnmal je Sekunde, nur solange die Seite offen ist oder ein Programm aufgenommen wird); „nur mit Ton“ zeigt die Programme, die gerade spielen.
- **Aufnehmen:** ein Programm samt Unterprozessen über den Prozess-Loopback von Windows 11, „Alles außer AF.MIXER“ (derselbe Weg, AF.MIXER ausgeschlossen, also ohne Rückkopplung) und „Gesamte Windows-Wiedergabe“ (Loopback des Standardgeräts). Mithören ist für Programme aus.
- **Lautstärke zählt nicht mit:** Windows liefert den Ton nach der Lautstärke des Programms im Windows-Mixer; AF.MIXER gleicht sie fortlaufend aus (bis +40 dB), die Aufnahme bleibt gleich laut.
- **Zustände:** „Spielt nichts“ (keine Tonsitzung oder Stille), „Im Mixer stumm“ (Stummschaltung im Windows-Mixer), „Bleibt stumm“ (die Sitzung spielt hörbar, im Strom kommt nur Stille an: geschützter Inhalt), jeweils mit Erklärung. Wird das Programm beendet, meldet die Spur „Quelle beendet“ und nimmt wieder auf, sobald es erneut läuft.
- **Latenz:** Programme spielen nicht zu dem, was man aus AF.MIXER hört; ihre Aufnahmen werden deshalb nur um Aufnahme-Latenz und Puffer verschoben, nicht um die Ausgabe.
- **Tests:** `RecordingWindowTests` (Spielt nichts, Bleibt stumm, Quelle beendet und wieder da), `RecordingSourceTests` (Latenz der Programme).

**Schritt 4 – Audio-CD**
- **Laufwerke:** alle CD-, DVD- und Blu-ray-Laufwerke mit Hersteller und Modell und dem, was eingelegt ist: Audio-CD mit Titelzahl und Länge, Daten-Disc, Film-Disc (nicht unterstützt) oder leer. Eine eingelegte oder entnommene Disc meldet sich von selbst. Ein Laufwerk mit Audio-CD ist gleich gewählt; fehlt der CD-Text, steht „CD-Text fehlt“ daran.
- **Titeltabelle** (Entwurf A): Nummer, Name aus dem CD-Text (sonst „Titel 01“), Länge des gewählten Bereichs und Zustand („wartet“, „liest … 62 %“, „fertig“, „2 unsicher“, „abgebrochen“); Albumtitel und Interpret darüber. Eine Online-Abfrage der Namen gibt es nicht.
- **Titel einlesen:** digital und bitgenau über die Standardbefehle des Laufwerks, schneller als Echtzeit. Jeder Block wird zweimal gelesen (dazwischen ein Sektor weit weg, damit der Zwischenspeicher des Laufwerks nicht täuscht) und verglichen; weicht er ab, wird er bis zu „Wiederholungen“-mal neu gelesen, bis zwei Lesungen übereinstimmen, sonst zählt er als unsicher. Ergebnis: WAV mit 44,1 kHz und 16 Bit, unverändert (ohne Dither), im Ordner „Audio“ des Projekts; eine abgebrochene Datei bleibt nicht liegen. Unten Titel x / y, Geschwindigkeit, Fortschritt, Restzeit, „Abbrechen“ und „n Titel einlesen“.
- **Teilstücke:** Ein Klick auf einen Titel wählt ihn; „Bereich von … bis …“ (Minuten:Sekunden) liest nur diesen Ausschnitt.
- **Ziel:** Standard „Hintereinander“ auf diese Spur ab der Abspielposition, außerdem „Je Titel eine Spur“ und „Nur Ordner Audio“.
- **In Echtzeit:** Der gewählte Titel (ab der gewählten Zeit, bis zum gewählten Ende) wird Quelle der Spur; mit dem Start der Aufnahme beginnt er an der Abspielposition und läuft digital über einen Vorlesepuffer von vier Sekunden, im Takt der Engine; beenden lässt sich jederzeit. Der Pegel sagt bis dahin „Der Titel beginnt mit der Aufnahme.“
- **Experte:** Leseversatz des Laufwerks in Samples (Standard 0), Wiederholungen, Lesegeschwindigkeit (maximal, 8×, 4×).
- **Grenzen:** nur Audio-CDs (CD-DA); verschlüsselte Discs und Kopierschutz werden nicht umgangen – liefert das Laufwerk keine Daten, meldet AF.MIXER einen Fehler.
- **Tests:** `AudioCdTests` (6 Fälle: Inhaltsverzeichnis mit Enhanced CD, CD-Text über Paketgrenzen mit Tabulator, genauer Bereich mit Leseversatz, Wiederholen und unsichere Blöcke, Stille vor der Disc und Abbruch, Vorlesen und Wiedergabe in Echtzeit), `RecordingWindowTests` (4 Fälle: Einlesen hintereinander mit Teilstück, je Titel eine Spur, Echtzeit mit Bereich, Zeiten).

**Schritt 5 – Feinschliff und Abnahme**
- **Hilfe:** Alle Hilfetexte des Fensters (Quelle, Stufe, Pegel, Urteil, CD-Felder …) gehören zum Artikel „Aufnehmen“; der Artikel erklärt jetzt das Aufnahme-Fenster mit allen vier Quellenarten. F1 auf einer freien Stelle des Fensters öffnet die Erklärung des Fensters statt der Startseite.
- **Tastatur:** Wer mit Tab auf einen Knopf oder ein Kästchen geht, löst ihn mit der Leertaste aus (z. B. Titel ankreuzen); nach einem Mausklick bleibt die Leertaste Wiedergabe/Stopp.
- **Texte:** Anrede in den neuen deutschen Texten einheitlich klein („du“).
- **Behoben:** Build-Fehler CS0103 „PadWaveformView“ in `PadsEditorView.xaml.cs` (fehlendes `using AF.Mixer.App.Controls`, seit AF Pads Schritt 2).
- **Abnahme:** neuer Abschnitt 31 in `docs/ABNAHME-WINDOWS.md` (24 Prüfpunkte: Fenster und Interface, Mikrofone und Geräte, Anwendungen, Audio-CD, Barrierefreiheit).

## AF Pads: Zerlegen und Klangkarte mit Pads (21.11.2026)

Rückmeldung aus dem Test: Auf den Seiten „Zerlegen“ und „Klangkarte“ war nicht zu sehen, wie ein Stück oder Klang auf ein bestimmtes Pad kommt, und der Slicer lud aus Dateien nichts außer WAV.

**Schritt 1 – Laden im Slicer**
- **Behoben:** „Loop laden …“ bot SF2 und SFZ an, las aber nur WAV; bei allem anderen passierte nichts (die Meldung stand nur in der Statuszeile, beim Ziehen auf die Wellenform gab es gar keine). Jetzt heißt der Knopf „Datei laden …“ und lädt Audiodateien in allen Formaten der Audiospuren (WAV, AIFF, FLAC, MP3, Ogg …) sowie **SF2- und SFZ-Bibliotheken: je Sample ein Stück** (`PadsLibrarySlices`; Stereo-Paare der SF2 werden ein Stereo-Klang, Loslass-Zonen fallen weg, höchstens 64, nach Grundton geordnet). Bei einer SF2 mit mehreren Presets wählt eine Liste das Preset. Art, Tempo und Vorschläge entfallen für Bibliotheken; „Auf Pads legen“ legt jedes Sample als WAV im Klang-Ordner auf ein freies Pad. Was sich nicht lesen lässt, meldet sich mit dem Dateinamen.
- **Behoben:** Auch „Laden …“ auf der Seite Pads und das Ziehen auf ein Pad nahmen nur WAV (eine SF2 wurde still übergangen). Jetzt: Audiodateien in allen Formaten (mehrere auf einmal verteilen sich ab dem Pad), Ordner, SFZ-Kits und SF2 (die Samples ab dem Pad). Eine Datei, die AF Pads nicht laden kann, wird gemeldet. Eigene Ordner der Klangkarte nehmen ebenfalls alle Formate.
- **Tests:** `PadsSliceSourcesTests` (4 Fälle: SFZ im Slicer mit „Auf Pads legen“, SF2 und unlesbare Dateien, SF2 auf ein Pad und nicht ladbare Datei, Stereo-Paare, Loslass-Zonen und Aneinanderhängen).

**Schritt 2 – Pads im Slicer und in der Klangkarte, Ziehen und Ablegen**
- **Pads rechts daneben:** Die Seiten „Zerlegen“ und „Klangkarte“ zeigen rechts die 16 Pads der Bank (mit Bänken A–D, Aufnahme und Menü), wie auf der Seite Pads. Das Pad unter dem Zeiger leuchtet beim Ziehen.
- **Zerlegen:** Ein Stück lässt sich auf ein Pad ziehen – an seiner Nummer unter der Wellenform oder direkt aus der Wellenform (die Stücke tragen dort ihre Nummern). Es ersetzt den Klang des Pads (ein Rückgängig-Schritt), das Pad wird gewählt. Die Nummer zeigt, wo ein Stück schon liegt („→ A6“), auch nach Tauschen und Rückgängig. Ohne Maus: Rechtsklick bzw. Kontextmenü „Auf gewähltes Pad legen“. Bei einer Bibliothek trägt das Stück den Namen des Samples; ein zweites Ablegen nutzt dieselbe Datei.
- **Klangkarte:** Punkte auf ein Pad rechts ziehen; ein Klick legt den Klang wie bisher aufs gewählte Pad, das jetzt sichtbar ist (Name darunter).
- **Bänke:** Die Bank-Knöpfe folgen überall derselben Wahl (ohne gemeinsame Optionsgruppe, damit sich die drei Pad-Raster nicht gegenseitig abwählen).
- **Tests:** `PadsSliceSourcesTests` um das Ablegen erweitert (Stück auf ein bestimmtes Pad, Anzeige des Pads nach Tauschen und Rückgängig, Tastatur, Bibliothek ohne doppelte Datei, ungültige Ziele).

## AF Sampler: eigene Samples auf Tasten, Songs in Chops und Stems (ab 21.11.2026)

Der bisherige Sampler wird zum **AF Sampler** (Konzept „AF.MIXER – Sampler: Recherche und Konzept“, Leinwand „AF Sampler – Vorschläge für die Oberfläche“). Gewählt: Variante A „Wellenform oben“ für die Seite Sample, zwei Arten (Zonen, Chops), HTDemucs v4 als Standardmodell (nicht mitgeliefert, beim ersten Mal geladen), ONNX Runtime mit DirectML, Stems im Projektordner, 32 Chops in zwei Bänken.

**Schritt 1 – Daten und Engine**
- **Klang im Projekt** (`SamplerParameters`, gespeichert als `afsampler1:` in den Klangdaten der Spur): Art Zonen oder Chops, eigene Zonen, SF2/SFZ-Bibliothek, Song mit Tempo, Tonart und Stem-Ordner, bis zu 32 Chops, Tastatur-Modus, Mono/Poly, Hüllkurve der eigenen Zonen, Anschlag.
- **Alte Sampler-Spuren** laden unverändert: Ohne eigene Klangdaten spielt der AF Sampler die SF2-, SFZ- oder WAV-Datei der Spur wie bisher. Name im Katalog: „AF Sampler“.
- **Zonen:** Taste von–bis mit Grundton (die Tonhöhe folgt dem Abstand), Anschlag von–bis (Schichten), Feinstimmung, Pegel, Panorama, Schleife mit Überblendung, Ein- und Ausblenden, rückwärts, Wechselfolge, Gruppen zum Abwürgen und Zonen, die beim Loslassen erklingen.
- **Chops:** Ausschnitte eines Songs auf Tasten ab C1 (Chop 1 = C1 …), mit Tonart-Versatz, Pegel, Filter, Attack, Release, rückwärts, Halten oder Anstoßen. Jeder Chop spielt die für ihn und für den Song eingeschalteten Stems; fehlen die Stem-Dateien, spielt der Song und die Spur meldet „Die Stems dieses Songs fehlen“. Der Tastatur-Modus legt einen Chop zusätzlich chromatisch auf einen Tastenbereich.
- **Wiedergabe:** 64 Stimmen statt 48, Mono oder Poly, Schleifen-Überblendung gleicher Leistung, Hoch- und Bandpass neben dem Tiefpass, Anschlagskurven und Anschlags-Überblendungen.
- **Songs in jedem Format:** AIFF, FLAC, MP3 und andere über den Leser der Audiospuren (Media Foundation); auch Samples in SFZ-Bibliotheken dürfen jetzt FLAC sein.
- **SFZ erweitert:** `trigger=release`, `amp_velcurve_N`, `xfin_*`/`xfout_*`, `loop_crossfade`, `fil_type` (Tief-, Hoch-, Bandpass).
- **SFZ-Export** (`SamplerExporter`): eine .sfz-Datei mit einem WAV-Ordner daneben, je Zone der gespielte Ausschnitt; Chops so, wie sie klingen (Stems, rückwärts).
- **Tests:** `AfSamplerEngineTests` (14 Fälle: Speichern, alte Spuren, Tonhöhe über Tasten, Anschlagsschichten, Loslass-Zonen, Schleifen-Überblendung, rückwärts, Chops mit Stems, Stem-Schalter des Songs, Tastatur-Modus, fehlende Dateien und Stems, Mono, SFZ-Lesen, SFZ-Export, Lautstärke-Regler).

**Schritt 2 – Analyse**
- **Grundton je Sample** (`RootKeyDetector`): YIN über den eingeschwungenen Teil nach dem Anschlag, Median aller sicheren Messungen, mit Abweichung in Cent; bei mehrstimmigem Material die stärkste Tonklasse. Der Grundton aus dem WAV-„smpl“-Block hat Vorrang.
- **Tonart** (`KeyDetector`): Chromagramm 65 Hz – 2 kHz gegen die Profile der 24 Tonarten (Krumhansl–Kessler), mit Sicherheit; dazu der kleinste Halbtonschritt in die Projekttonart (Moll ↔ Dur über die Paralleltonart).
- **Tempo und Taktraster** (`TempoDetector`): Einsatz-Hüllkurve aus dem spektralen Fluss, Autokorrelation zwischen 60 und 200 BPM mit Vorliebe für 120, Lage der Schläge per Kamm und der Eins über die Bassdrum-Einsätze.
- **Chops finden** (`ChopFinder`): „Beste Stellen“ (starke Einsätze auf Schlägen, die Eins zählt doppelt, halbe Takte 1,4-fach, Wiederholungen mit gleichem Klangbild werden übersprungen), „Raster“ (1/16 bis 2 Takte ab der Abspielposition, auf das Schlagraster gesetzt), „Zufall“ (auf Schlägen, mit Startwert) und gleiche Teile.
- **Schleifenpunkte** (`LoopFinder`): steigende Nulldurchgänge im eingeschwungenen Teil, deren Umgebung vor Anfang und Ende am ähnlichsten klingt, mit empfohlener Überblendung.
- **Zonen verteilen** (`SamplerZoneMapper`), die Logik hinter den vier Ablageflächen: auf eine Taste (Schichten nach Pegel), über Tasten verteilen (Grundton erkennen, mittig, nach oben oder nach unten füllen, gleiche Grundtöne werden Anschlagsschichten), chromatisch ab einer Taste und nach Dateinamen („C#3“, „60“, „v100“, „pp“ … „ff“).
- **Song-Analyse** (`SamplerSongAnalysis`): Tempo, Eins und Tonart in den Song des Klangs übernehmen, Chops finden und eintragen.
- **Tests (Analyse):** `AfSamplerAnalysisTests` (10 Fälle mit erzeugten Signalen: Sinus, Obertöne, verstimmter Ton, Dur- und Moll-Kadenz, Schlagzeug-Muster mit 92 und 128 BPM, beste Stellen auf Schlag und Eins, Raster, Zufall, gleiche Teile, Schleife, drei Füllarten, Dateinamen, Datei- und Song-Analyse).

**Schritt 3 – Tonhöhe und Zeit**
- **Gleiche Länge auf jeder Taste** (`SamplerStretcher`): Phasenvocoder je Stimme (FFT 2048, vierfache Überlappung, links und rechts in einer komplexen FFT) mit Phasenkopplung an den Spitzen und Phasen-Neustart bei Einsätzen, danach Umrechnung auf die Tonhöhe. Weil das Sample vorliegt, liest er voraus: Der Klang beginnt ohne Versatz, Schläge bleiben an ihrer Stelle (gemessen: unter 10 ms).
- **Drei Spielweisen je Zone:** Repitch (wie bisher, höher = kürzer), Tempo halten, Projekttempo (folgt dem Tempo des Projekts, auch wenn es sich ändert – gilt ab dem nächsten Anschlag).
- **Chops** behalten ihre Länge bei Tonart-Versatz und Projekttonart (wie Serato) und folgen auf Wunsch dem Projekttempo; der Tastatur-Modus spielt standardmäßig mit gleicher Länge. Ohne Versatz und Tempoänderung wird direkt gelesen (genau gleich, ohne Rechenzeit).
- **Projekttonart:** neuer Wert `ProjectKeyShiftSemitones` im Song (kleinster Schritt, von der Oberfläche berechnet).
- **Schleifen mit gleicher Länge:** Halte-Schleife, Überblendung und Blenden wirken auch im Zeitdehner.
- **Rechenzeit:** Der Sampler legt 32 Zeitdehner beim Vorbereiten an (außerhalb des Audio-Threads); 16 gleichzeitig gedehnte Stimmen brauchen hier 17–20 % eines Kerns.
- **Tests:** `AfSamplerStretchTests` (7 Fälle: Quinte bei gleicher Länge, Repitch, Projekttempo, Klicks an derselben Stelle, Halte-Schleife, Chops mit Versatz und Projekttonart, Rechenzeit).

**Schritt 4 – Stems**
- **Modelle** (`StemModelCatalog`): HTDemucs v4 (Standard, ein Modell, etwa 170 MB) und HTDemucs FT (vier Spezialmodelle, etwa 4 × 320 MB, beste Qualität, vierfache Rechenzeit), beide als ONNX mit dem Eingang „mix“ (2 × 343 980 Werte bei 44,1 kHz) und dem Ausgang „stems“ (drums, bass, other, vocals). Dazu eine eigene ONNX-Datei mit derselben Schnittstelle. Die Modelle werden **nicht mitgeliefert**.
- **Laden der Modelle** (`StemModelStore`): beim ersten Gebrauch von Hugging Face in den Ordner `%LOCALAPPDATA%\AF.MIXER\Models`, mit Fortschritt, Prüfsumme (SHA-256 aus dem Verzeichnis des Modells) und Teildatei; eine falsche oder abgebrochene Datei wird nie als installiert angesehen. Entfernen gibt den Platz frei.
- **Trennung** (`StemSeparator`): Der Song wird auf 44,1 kHz gebracht, wie bei Demucs normalisiert (Mittelwert und Streuung des Mono-Signals), in Abschnitten von 7,8 s mit 25 % Überlappung und Dreiecks-Gewichten gerechnet und ohne Pegelsprünge wieder zusammengesetzt; die Stems kommen in der Abtastrate und Länge des Songs zurück. Fortschritt je Abschnitt, Abbruch jederzeit.
- **Helfer-Prozess** `AF.Mixer.StemsHost` (neues Projekt): ONNX Runtime 1.24.4 mit DirectML (jede Grafikkarte mit DirectX 12) und dem Prozessor als Rückfall – auch, wenn die Grafikkarte das Modell mitten im Song nicht rechnen kann. Eigener Prozess, damit der Speicherbedarf (bis 4 GB) und ein möglicher Absturz den Audio-Prozess nicht berühren; meldet Gerät, Fortschritt, Ende und Fehler zeilenweise (`StemHostMessage`). Die App startet ihn über `HostProcessStemBackend`; für Tests und Rechner ohne Helfer gibt es `InProcessStemBackend`.
- **Schon während der Trennung spielen:** Der Helfer schreibt fertige Abschnitte laufend in Teildateien (`*.part` und `progress.json`); Chops im fertigen Teil spielen bereits ihre Stems, Chops dahinter den Song. Am Ende vier WAV-Dateien (32 Bit Gleitkomma), die Teildateien werden gelöscht.
- **Ablage** (`StemFiles`): im Projektordner unter `Stems\<Song>-<Kennung>` (Standard), neben dem Song oder in einem gemeinsamen Zwischenspeicher. Die Kennung hängt an Pfad, Größe und Änderungszeit des Songs: Ein geänderter Song bekommt neue Stems.
- **Installer:** veröffentlicht den Stem-Helfer selbstständig neben AF.Mixer.exe und prüft, dass `onnxruntime.dll` und `DirectML.dll` dabei sind. Drittanbieter-Hinweise ergänzt (ONNX Runtime MIT, DirectML; Lizenzhinweis zu den Modellgewichten, der vor dem Laden angezeigt wird).
- **Tests:** `StemSeparationTests` (7 Fälle mit einem Ersatzmodell: Zusammensetzen über alle Abschnitte, 48-kHz-Song mit Fortschritt, Hintergrund-Trennung bis zum Spielen im Sampler und Abbruch ohne Reste, Teildateien während der Trennung, Ablageorte, Laden der Modelle mit richtiger und falscher Prüfsumme, Meldungen des Helfers). Der Helfer selbst und ONNX Runtime lassen sich hier nicht übersetzen (kein NuGet-Zugang); der Helfer wurde gegen eine Nachbildung der benutzten ONNX-Runtime-Schnittstelle übersetzt.
- **Behoben:** `WaveFileReader` im Helfer war mehrdeutig (hätte nicht übersetzt), Fortschritt kam ungeordnet über den Thread-Pool, Modellaufruf jetzt über die empfohlene OrtValue-Schnittstelle, Installer veröffentlicht den Helfer.

**Schritt 5 – Seite Sample mit Zonen, Stems in der Oberfläche**
- **Eigener Editor** im Instrument-Fenster (`SamplerEditorViewModel`, `SamplerEditorView`), Variante A „Wellenform oben“. Kopf: Art Zonen oder Chops, Name mit Kurzinfo („24 Zonen · 8 Grundtöne · 3 Schichten“, „SF2 · Grand Piano“), Poly/Mono mit Glide, Anschlag (fest, weich, normal, hart), laufende Stimmen.
- **Art Zonen:** oben die gewählte Zone mit Dateiinfo und Grundton, Wellenform mit ziehbarem Anfang und Ende und der Schleife (Punkte rasten im steigenden Nulldurchgang ein, Überblendung als Kreuz); Menü „Bearbeiten“: Schleife suchen, Grundton erkennen, abwechseln (Wechselfolge), verdoppeln, Datei ersetzen, zeigen, löschen, alle entfernen, als SFZ speichern. Rechts die Werte: Tasten (Notennamen wie C3, F#2, H3 oder Nummern), Anschlag mit Schichtname, Spielweise (Repitch, Tempo halten, Projekttempo), Schleife (Aus, Beim Halten, Dauernd); ab Standard Wechselfolge, Pegel und Panorama; Experte Feinstimmung, Blenden, Loslass-Zone, Rückwärts, Gruppen.
- **Ablageflächen:** Sobald Dateien über das Fenster gezogen werden (und solange noch nichts da ist), erscheinen „Auf diese Taste“, „Über Tasten verteilen“ (mittig, nach oben, nach unten), „Chromatisch ab hier“ und „Aus Dateinamen“, mit „12 Dateien · Klavier_*.wav“. Ordner liefern ihre Audiodateien, SF2/SFZ werden als Bibliothek geladen. Verteilen und Dateinamen ersetzen die Zonen, die anderen legen dazu; jedes Ablegen ist ein eigener Rückgängig-Schritt.
- **Raster Taste × Anschlag** (`SamplerZoneMapView`): Farbe je Grundton, lautere Schichten kräftiger, Grundtöne als Punkte auf den Tasten. Klick wählt und spielt (je höher, desto lauter), Kanten ziehen ändert Tasten- und Anschlagsbereich, die Zone ziehen verschiebt sie mit ihrem Grundton; Tasten spielen. Beim Ziehen von Dateien leuchtet die Taste unter der Maus auf und wird zur Zieltaste.
- **Bibliotheken:** SF2/SFZ zeigen ihre Zonen im Raster zum Ansehen, mit Auswahl des Klangs; eigene Samples ersetzen die Bibliothek.
- **Art Chops (vorerst Song und Stems):** Song laden oder hereinziehen – Tempo, Eins und Tonart werden erkannt, die besten 16 Stellen liegen als Chops ab C1. Projekttonart (kleinster Schritt, auch bei späterem Wechsel der Projekttonart) und Projekttempo zum Ein- und Ausschalten. Vier Stems mit Schalter (Umschalt+Klick: allein hören), „Stems trennen“ mit Fortschritt („Abschnitt 9 von 27 · Grafikkarte“, „Die ersten 1:15 sind schon spielbar“), Abbrechen; schon getrennte Stems werden ohne Rechnen übernommen. Pads, Werte je Chop und Tastatur-Modus folgen in Schritt 6.
- **Stem-Trennung in der App** (`StemService`): Modell bereitstellen, Trennung im Helfer starten, Fortschritt im UI-Thread; während der Trennung lädt die Spur die fertigen Abschnitte höchstens alle 4 s nach, am Ende sofort. Während einer Trennung meldet der Sampler keine fehlenden Stems mehr.
- **Dialog „Modell für Stems laden“** (`StemModelDialogViewModel`, `StemModelWindow`): HTDemucs v4 (166 MB), HTDemucs FT (1,26 GB), eigene ONNX-Datei; Herkunft und Lizenzvermerk mit Link, Rechengerät, Laden mit Fortschritt, Fehler bei falscher Prüfsumme.
- **Einstellungen › KI-Modelle** (`StemSettingsViewModel`): Modelle mit Zustand („Standard · geprüft“, „nicht geladen“), Größe und Laden, Entfernen oder Datei wählen; Rechnen auf Automatisch, Grafikkarte oder Prozessor; Stems im Projektordner, neben der Originaldatei oder im gemeinsamen Zwischenspeicher, mit belegtem Platz und „Aufräumen“; Hinweis zu den Rechten an fremden Aufnahmen. Gespeichert in den Programmeinstellungen (`Stems`).
- **Behoben:** Der Stem-Helfer konnte hängen bleiben, wenn ONNX Runtime viel auf die Fehlerausgabe schrieb (sie wird jetzt laufend gelesen); er rechnet mit niedrigerer Priorität als die Wiedergabe. Teildateien eines fehlenden Ordners zu löschen warf eine Ausnahme.
- **Tests:** `SamplerEditorTests` (18 Fälle: Editor öffnen, vier Ablageflächen mit Rückgängig, Werte und Schleife der Zone, Raster, Bibliothek, Song mit Projekttonart, Trennung im Hintergrund bis zum Spielen, fehlender Helfer und fehlendes Modell, Modell-Dialog mit richtiger und falscher Prüfsumme, Einstellungen, Notennamen).

**Schritt 6, Teil 1 – Chops: Pads, Werte je Chop, Finden, Tastatur-Modus**
- **Wellenform des Songs** (`SamplerSongWaveformView`): oben der ganze Song mit Strichen je Chop und dem gezeigten Ausschnitt (Klick oder Ziehen verschiebt ihn), darunter der Ausschnitt groß mit Taktraster und Taktnummern, die Stems übereinander in ihren Farben (wenn getrennt; ausgeschaltete fehlen), die Chops als farbige Bereiche mit Nummer. Klick auf einen Chop wählt und spielt ihn, Anfang und Ende lassen sich ziehen (auf 1/16 gerastet), Mausrad blättert, Strg+Mausrad zoomt.
- **Finden:** Beste Stellen, Raster (1/16 bis 2 Takte ab dem gewählten Chop), Zufall (jedes Mal neu) oder von Hand (Klick in die Wellenform legt einen Chop; liegt die Stelle in einem Chop, endet der dort); 8, 16 oder 32 Chops. „Neu finden“ ersetzt nur die Stellen, die Werte je Pad bleiben.
- **32 Pads in zwei Bänken** (2 × 8 je Bank): Nummer, Taste, Takt und Länge („Takt 17.1 · 1 Schlag“), Punkte der Stems, Farbstreifen; Klickhöhe als Anschlag, Aufleuchten beim Spielen (auch über MIDI), Ziehen tauscht, mit Strg kopiert, Rechtsklick leert. Leere Pads bleiben an ihrem Platz (neu: `IsEmpty` je Chop).
- **Werte des gewählten Chops:** sieben Regler (Tonart in Halbtönen, Tempo mit festen Stufen und „Projekt“ in der Mitte, Pegel, Filter mit „offen“, Resonanz, Attack, Release), Stems im Chop mit Erklärung („Gesang aus: nur die Begleitung“), Halten oder Anstoßen, rückwärts, Tastatur-Modus mit Grundton.
- **Tasten** (`SamplerChopKeysView`): die Chops in ihren Farben ab C1, der gewählte umrandet, der Bereich des Tastatur-Modus hinterlegt; Klick spielt.
- **Weiter verwenden:** Song oder einen Stem als neue Audiospur (im Projekttempo), als SFZ speichern, alle Chops entfernen.
- **Engine:** Der Sampler zählt Anschläge je Taste (`HitCount`) für das Aufleuchten.
- **Tests:** `SamplerChopsTests` (7 Fälle: Pads und Bänke, Regler mit Rückgängig, Tauschen, Kopieren und Leeren samt Tastatur-Modus, von Hand mit Raster und Kanten, Finden nach Raster, Zufall und Anzahl, Song als Audiospur, Anschläge in der Engine).

**Schritt 6, Teil 2 – Klang, Effekte, Klänge, Glide**
- **Vier Seiten** im Kopf des Editors: Sample (Zonen oder Chops), Klang, Effekte, Klänge.
- **Seite Klang – Signalweg** Quelle → Tonhöhe → Filter → Verstärker → Ausgang, jedes Modul mit Kurzinfo („Tiefpass · 632 Hz“, „A 1,0 ms · R 150 ms“); ein Klick zeigt darunter seine Regler. Quelle: Anschlagskurve. Tonhöhe: Transponieren (±24 HT), Feinstimmung, Glide (nur Mono), Bend-Bereich (Experte). Filter: aus, Tief-, Hoch-, Bandpass mit Cutoff, Resonanz, Drive, Hüllkurve (±6 Oktaven) mit Attack, Decay, Sustain, Release und Keytrack (Experte). Verstärker: Attack, Decay, Sustain, Release. Ausgang: Pegel und Panorama. Regler, die gerade nicht wirken, sind gedimmt; jedes Ziehen ist ein Rückgängig-Schritt. „Klang zurücksetzen“ stellt Tonhöhe, Filter und Ausgang auf neutral.
- **X/Y-Pad mit vier Morph-Ecken** (`SamplerMorphPadView`): „Übernehmen“ legt die jetzige Seite Klang in eine Ecke, sind alle vier belegt, mischt das Pad sie (Zahlen gemischt, Arten, Modulation und Effekte aus der nächsten Ecke); „Laden“ holt eine Ecke zum Bearbeiten zurück, × leert sie. Ziehen oder Pfeiltasten (Umschalt: grob).
- **Modulation:** LFO mit sechs Formen, Tempo in Hz oder im Songtempo (1/16 bis 4 Takte), Neustart je Note; Mod-Hüllkurve (Anstieg, Abfall); acht Zuweisungen Quelle → Ziel mit Stärke ±100 % (Anschlag, Zufall, Hüllkurve, LFO, Mod-Rad → Tonhöhe, Cutoff, Resonanz, Pegel, Panorama, Drive). Einsteiger sieht zwei, Standard vier, Experte acht. „+ Modulation“ legt „Hüllkurve → Cutoff“ an und schaltet den Filter ein.
- **Seite Effekte:** drei Plätze hintereinander mit den Effekten der Pads-Busse, Umgehen und allen Reglern des Effekts; die Effekte gehören zum Klang.
- **Seite Klänge:** eigene Klänge speichern und laden (`SamplerPresetLibrary`, Dokumente\AF.MIXER\Presets\Sampler, zieht mit dem Arbeitsordner um); sie stehen auch im Klangmenü der Spur. Die Samples bleiben, wo sie sind.
- **Engine** (`SamplerTone`): Tonhöhe, Filter mit Hüllkurve und Keytrack, Drive, Pegel und Panorama je Stimme in Blöcken zu 32 Samples, LFO, Mod-Hüllkurve, Modulation, Effektkette und Morph; ein neutraler Klang rechnet wie bisher ohne Mehraufwand.
- **Behoben:** Glide wirkte nicht (Mono spielt jetzt legato und gleitet von der alten zur neuen Tonhöhe). Die Klänge des Samplers ließen sich nicht als eigene Klänge speichern.
- **Tests:** `AfSamplerToneTests` (7 Fälle: Transponieren, Glide und Bend, Filter mit Hüllkurve und Hochpass, LFO und Anschlag → Cutoff, Drive, Delay-Ausklang, Morph und Speichern) und `SamplerToneEditorTests` (7 Fälle: Seiten und Module, Filter mit Rückgängig und Stufen, Tonhöhe, Verstärker und Ausgang, Modulation und LFO-Sync, Morph-Ecken, Effektplätze, eigene Klänge).

**Schritt 7 – Werksklänge und Abschluss**
- **18 Werksklänge** (`SamplerFactorySounds`), gesampelt aus den eigenen Instrumenten: Gesampelter Flügel und Tine-Piano (je zwei Anschlagsschichten), Clavinet, Jazz-Orgel (AF Keys, AF Organ); Juno-Streicher, Glas-Fläche, Aah-Chor (AF Poly, AF Wave; mit Schleife und Überblendung); Runder Bass, FM-Bass; Sync-Lead (Mono mit Glide), Synth-Brass (mit Filter-Hüllkurve); Vibraphon, Röhrenglocken, Marimba; Harfe, Koto. Dazu zwei **Werks-Songs** für die Art Chops: „Break-Chops 130“ (Breakbeat von AF Pads, 16 Chops zu 1/8) und „Soul-Song-Chops 86“ (Schlagzeug, Tine-Piano und Bass in a-Moll, 16 Chops zu einem Schlag).
- **Gerechnet statt mitgeliefert:** Die Samples entstehen beim ersten Gebrauch aus dem jeweiligen Preset (Ton halten, loslassen, Ausklang, Stille abgeschnitten) und liegen danach im Zwischenspeicher (Lokale Anwendungsdaten\AF.MIXER\Sampler\Factory). Projekte verweisen nur auf die Kennung (`afmixer-factory:…`), klingen also auf jedem Rechner gleich. Pegel wie die übrigen Werksklänge (−20 LUFS).
- **Im Programm:** Seite Klänge, Klang-Menü der Spur und Browser zeigen die Werksklänge nach Kategorien; ‹ › im Kopf blättert. Ein bearbeiteter Werksklang gilt als geändert („Zurücksetzen“ und Vergleich wie bei den anderen Instrumenten). Ein geladener Klang zeigt gleich seine erste Zone.
- **Werks-Song weiterverwenden:** „Stems trennen“ und „Als Audiospur“ legen den Song vorher als WAV im Projektordner unter „Samples“ ab; die Chops bleiben, wo sie sind.
- **Design-System:** Stem-Farben als eigene Tokens (`stem-vocals`, `stem-melody`, `stem-bass`, `stem-drums`, in beiden Themes als `Brush.Stem.*`), überall gleich verwendet; Maße `size-sampler-zone-map`, `size-sampler-chop-pad`, `size-sampler-morph-pad`.
- **Hilfe und Dokumentation:** Hilfe-Center, Artikel „Instrumente“, mit einem Abschnitt zum AF Sampler (auch die Hilfetexte der KI-Modelle führen dorthin); README; Abnahmeliste `docs/ABNAHME-WINDOWS.md`, Abschnitt 29 (24 Punkte: Zonen, Chops, Zeitdehnung, Stems mit Grafikkarte und Prozessor, Seiten Klang, Effekte und Klänge, Werksklänge, Leistung, Tastatur und Bildschirmleser).
- **Tests:** `SamplerFactorySoundsTests` (5 Fälle: Katalog mit lückenlosen Zonen, Rechnen in der richtigen Tonhöhe mit Zwischenspeicher, Spur mit Werksklang und Name, Werks-Songs mit Export, Pegel) und `SamplerFactoryEditorTests` (Laden im Editor, Bearbeiten, Zurücksetzen mit Rückgängig, Werks-Song).

## Morph-Ecken: Preset je Ecke und „Ecken behalten“ (21.11.2026)

Bisher ließen sich die vier Morph-Ecken nicht mit verschiedenen Presets belegen: Jedes neu geladene Preset ersetzte auch die Ecken, weil sie zum Klang gehören. Gewählt: Vorschlag A (Preset je Ecke) und B (Ecken behalten), Anordnung Vorschlag 2 (Ecken um ein kleines Pad). Gilt für AF Poly, AF Wave, AF Mono, FM-Synth, AF Keys und AF Organ.

**Schritt 1 – Logik**
- **Preset je Ecke:** Jede Ecke hat ein eigenes Preset-Feld (`MorphCornerPickerViewModel`): Liste aller Klänge des Instruments mit Suche und Kategorien wie auf der Seite „Klänge“; jede Wahl legt den Klang sofort in die Ecke, Esc stellt die Belegung von vor dem Öffnen zurück. ‹ › blättert in der Kategorie des Klangs in der Ecke (leere Ecke: Kategorie des Hauptklangs), mit Umlauf. Schnelle Wechsel ergeben einen Rückgängig-Schritt. Der Hauptklang bleibt unberührt.
- **Was in die Ecke kommt:** der Grundklang des Presets, ohne dessen eigene Ecken und Pad-Modus; die Ecke trägt den Namen des Presets und zeigt seine Kategorie. Die Liste markiert den Klang der Ecke („jetzt in der Ecke“) und Klänge, die schon in einer anderen Ecke liegen („auch links unten“).
- **Anteile:** Jede Ecke kennt ihren Anteil am Klang nach der Pad-Lage (bilinear, wie beim Überblenden), sobald alle vier belegt sind.
- **Ecken behalten:** neue Einstellung der Spur (`TrackDefinition.KeepsMorphCorners`, im Projekt gespeichert, anfangs aus). An: Jeder Presetwechsel – Seite „Klänge“, ‹ › im Kopf des Editors, Browser, Menü – ersetzt nur den Grundklang; Pad-Modus, Ecken und Pad-Lage bleiben. Rückgängig stellt den vorherigen Klang samt Ecken her.
- **Hinweise in der Statuszeile:** „Morph-Ecken ersetzt – Rückgängig holt sie zurück.“ (aus, Ecken waren belegt), „Grundklang „…“ geladen – im Morph-Modus klingen die Ecken.“ (an, alle vier belegt) und „Ecken behalten: Die Ecken von „…“ wurden nicht übernommen.“ (an, das Preset bringt eigene Ecken).

**Schritt 2 – Reiter nach Vorschlag 2**
- **Ecken wie auf dem Pad:** Der Reiter „Morph-Ecken“ zeigt die vier Ecken so angeordnet wie auf dem Pad (oben links oben und rechts oben, unten die unteren). Jede Ecke ist eine Karte: Name, Anteil am Klang, darunter ‹ Preset-Feld (Name · Kategorie) › · „Aktuellen übernehmen“ · ×.
- **Kleines Pad** in der Mitte (`MorphMiniPad`): Raster, die Lage des Pads als blauer Punkt, in jeder Ecke ein violetter Punkt, dessen Größe den Anteil zeigt; leere Ecken nur als Ring.
- **Liste hinter dem Feld:** Kategorien links, Suche und Klänge rechts, „Aktuellen Klang übernehmen“ oben; ✓ beim Klang der Ecke, rechts „auch links unten“ usw. Jede Wahl klingt sofort, Enter oder ein Klick daneben behält sie, Esc stellt die vorherige zurück.
- **Schalter „Ecken behalten“** rechts mit Erklärung je Stellung; ist er an, steht auch am Reiter ein Schloss.
- **Eine Vorlage für alle sechs Instrumente** (`SoundEditorResources.xaml`) statt sechs eigener; die Super-Tipps der Reiter nennen die neuen Möglichkeiten.
- **Tastatur:** Beim Öffnen steht der Cursor im Suchfeld – tippen sucht, ↑ ↓ wählt in der Liste (klingt sofort), Enter behält, Esc stellt zurück.

- **Tests:** `MorphCornerTests` (zehn Fälle: Liste, Esc, ein Rückgängig-Schritt, Hinweis „auch …“, Blättern mit Umlauf, Leeren, Anteile, Ecken behalten mit Hinweisen, Rückgängig und Speichern im Projekt, alle sechs Instrumente).

## Modulation ziehen: Nicht-Ziele treten zurück, Landeplätze (21.11.2026)

Gewählt: Vorschlag D · Landeplätze. Gilt in allen sieben Editoren (AF Poly, AF Wave, AF Mono, AF Organ, AF Keys, FM-Synth, AF Pads) und für alle ziehbaren Quellen (LFOs, Hüllkurven, Makros, Spielhilfen, Pad-Achsen).

**Schritt 1 – Ziele**
- **Mehr Ziele:** Die zwei Regler in jedem Feld der Signalweg-Leiste nehmen jetzt Quellen an (bisher nur die Regler im Detailfeld), ebenso die Regler der Modulationsleiste mit eigenem Ziel (AF Poly: Rate von LFO 1 und 2). Geprüft: Jeder Regler, dessen Parameter ein Modulationsziel des Instruments ist, ist überall ein Ziel. Ohne eigenen Regler bleiben nur Sammelziele, die mehrere Parameter bewegen (z. B. Tonhöhe aller Oszillatoren, Form aller Oszillatoren in AF Mono, Pegel aller Modulatoren im FM-Synth, Startpunkt in AF Pads) – sie sind weiter über die Matrix erreichbar.
- **Vorschau je Ziel:** Jedes Ziel sagt, was das Ablegen der gezogenen Quelle bewirkt – Startstärke (z. B. +50 %, Tonhöhe +12,5 % bzw. +25 %, FM-Tonhöhe +2 %) und ob die Quelle es schon bewegt. Die Startstärke ist dieselbe, die das Ablegen anlegt (jetzt an einer Stelle je Instrument).
- **Schon verbunden:** Ablegen auf einem Regler, den die Quelle schon bewegt, ist nicht mehr möglich (der Zeiger zeigt „nicht ablegen“), statt stillschweigend nichts zu tun. Ebenso bei Quellen, die das Ziel nicht annimmt (AF Keys und AF Organ nehmen nur Pad-Achsen, AF Pads nichts auf einem leeren Pad).
- **Felder und Gruppen als Zielgruppen:** Jedes Feld der Signalweg-Leiste und jede Gruppe im Detailfeld (AF Wave, AF Organ) kennt die Zahl ihrer Ziele für die gezogene Quelle („3 Ziele“) und lässt sich öffnen; AF Organ zählt Zugriegel-Gruppen, Combo-Regler und den Leslie-Schalter mit.
**Schritt 2 – Aussehen beim Ziehen**
- **Zurücktreten:** Sobald eine Quelle gezogen wird, tritt im ganzen Editor-Fenster alles, was sie nicht annehmen kann, auf 50 % zurück (in 120 ms; mit „Animationen reduzieren“ sofort) – Auswahlfelder, Schalter, Bilder, Kopf, Pad, Reiter, Listen, Texte, Regler ohne Ziel. Kästen und Felder mit eigener Fläche bleiben stehen, nur ihr Inhalt tritt zurück; so sieht man weiter, in welchem Modul man ist. Gesperrte Regler werden dabei noch blasser und bleiben unterscheidbar. Nichts ändert Größe oder Lage.
- **Landeplätze:** Jedes Ziel liegt auf einer violetten Fläche mit gestricheltem Rand (neue Tokens `modulation-soft` und `modulation-strong`, Hell und Dunkel).
- **Unter dem Zeiger:** Fläche kräftiger, Rand 2 px durchgezogen, die Startstärke erscheint gestrichelt auf dem Ring des Reglers, und ein Schild sagt, was das Loslassen anlegt („LFO 1 → Cutoff · +50 %“).
- **Schon verbunden:** Regler, die die Quelle schon bewegt, bleiben vorn, ohne Fläche; unter dem Zeiger: „LFO 1 → Cutoff · schon verbunden“, Ablegen geht nicht.
- **Quelle und Kopie:** Die gezogene Quelle bleibt sichtbar und ist gestrichelt umrandet; rechts unter dem Zeiger hängt eine Kopie („⠿ LFO 1“). Den im Entwurf vorgesehenen Zusatz „wird gezogen“ neben dem Chip gibt es nicht – in den Leisten stehen die Chips dicht an dicht, er hätte keinen festen Platz.
- **Ein und aus:** Loslassen, Esc oder Verlassen des Fensters bringt alles sofort zurück; kommt der Zeiger wieder, tritt es wieder zurück. Außerhalb der Ziele zeigt der Zeiger „nicht ablegen“.
- **Super-Tipp der Quellen** beschreibt das neue Verhalten; die feste Angabe „Stärke 50 %“ stimmte für FM-Synth und AF Pads nicht und ist entfallen.
- Technisch: `ModulationDragSession` (App) – Deckkraft als Animation, Flächen als Hintergrund der Ziele für die Dauer des Ziehens, Schild, Ring-Vorschau und Kopie auf einer Schicht über dem Fenster; keine Effekte.

**Schritt 3 – Felder öffnen sich beim Verweilen**
- **Felder mit Zielen:** Felder der Signalweg-Leiste, deren Modul Ziele für die gezogene Quelle hat, bleiben vorn, tragen einen gestrichelten violetten Rahmen (nicht das schon geöffnete) und oben rechts den Zähler („3 Ziele“). Felder ohne Ziele treten ganz zurück. Ebenso die Gruppen-Knöpfe im Detailfeld (AF Wave, AF Mono, AF Organ, AF Keys, FM-Synth, AF Pads), dort nur mit der Zahl.
- **Verweilen öffnet:** Eine halbe Sekunde mit der Quelle über einem Feld (nicht über einem seiner Regler) öffnet es im Detailfeld – der Rahmen wird dabei durchgezogen; danach zeigen die neuen Regler sofort ihre Landeflächen. So erreicht man jedes Ziel, ohne loszulassen.
- **Design System:** neue Komponente `ModulationDrop` (alle Zustände mit Maßen und Tokens), Tokens `modulation-soft` und `modulation-strong`, Verweise in `ModulationStrip` und im README.

- **Tests:** `ModulationDropTests` (elf Fälle, alle sieben Editoren: Vorschau gleich Ergebnis, danach „schon verbunden“, Zähler sinkt; gesperrte Regler, unpassende Quellen, leeres Pad; Zähler und Öffnen von Feldern und Gruppen; Schreibweise der Stärken).

## AF Poly: Juno-60 nachgebildet, 66 Werksklänge des Originals (21.11.2026)

Grundlage: 66 Aufnahmen der Juno-60-Werksklänge, die Schieberwerte der 56 Klänge aus Bank A und 167 Messaufnahmen eines echten Juno-60 (je ein Schieber in Stufen). Das Modell JU-60 wurde an den Messungen ausgerichtet und danach an den Aufnahmen der Klänge geprüft.

- **66 neue Klänge** in der Kategorie „AF Poly · Juno-60“ (AF Poly hat damit 130 Werksklänge): die 56 Klänge der Bank A nach den veröffentlichten Schieberwerten, dazu zehn Klänge der Bank B (Low Strings, Fanfare Brass, Clav II, Combo Organ II, Harmonica, Space Sweep, Funk Bass, Space Chime, Martian Chord, The Surge). Für Bank B gibt es keine Wertetabelle; diese zehn sind nach Gehör und Spektrum aus den Aufnahmen geschätzt. Die Datei „76 Space Sound 2“ ist im Original „Space Sound 3“ und heißt hier so.
- **Schieberwerte statt Reglerwerte:** `Juno60Patch` beschreibt einen Klang mit den Schiebern und Schaltern des Originals (0–10); `Juno60Calibration` rechnet sie in AF-Poly-Werte um – Hüllkurvenzeiten, LFO-Tempo, -Verzögerung und -Einblenden, Grenzfrequenz, Resonanz, Hüllkurven- und LFO-Tiefe, Pulsbreite, Sub- und Rauschpegel, Hochpass-Stufen, VCA-Pegel.
- **Oszillator und Mischer:** Puls gegenphasig zum Sägezahn wie im Original (Säge + Rechteck: Grundton 15,8 dB über der Oktave); die Quellen werden addiert statt gemittelt; Rauschen mit eigenem Tiefpass (rund 6 kHz) und bis zum Doppelten des bisherigen Pegels.
- **Filter:** Grenzfrequenz von 4 Hz bis 36 kHz (ganz offen jetzt wirklich offen: −1,6 dB bei 12 kHz statt früher gedeckelt bei 22 kHz); Aussteuerung vor dem Filter einstellbar; bei voller Resonanz schwingt das Filter sofort an (Percussive Sound, Whistle, Effect Sound), statt erst aus dem Rauschen heraus anzulaufen.
- **Hüllkurve:** Decay und Release mit einstellbarer Krümmung; der Juno-Verlauf zielt 2 % unter null und endet dann wirklich. Zeiten bis 60 s.
- **LFO:** eine gemeinsame Verzögerung für alle Stimmen wie im Original – sie beginnt mit der ersten Taste nach einer Pause, nicht mit jeder Note neu.
- **Chorus I, II und I+II** nach Messung: I und II 1,66–5,35 ms mit 0,51 bzw. 0,86 Hz, links und rechts gegenläufig; I+II 3,3–3,7 ms mit 9,75 Hz und mono; der Effektanteil läuft durch einen steilen Tiefpass bei 5 kHz und ist etwas lauter als das Direktsignal. Das ändert auch den Chorus der bisherigen Klänge leicht (dunkler, I+II nicht mehr breit).
- **In den Juno-Klängen:** acht Stimmen, Anschlagstärke wirkt nicht (das Original hat keine), Klänge mit LFO-Schalter „manuell“ bringen Vibrato bzw. Filterbewegung über das Modulationsrad.
- **Pegel:** alle 66 Klänge auf −20 LUFS abgeglichen (`PolyLevelTrims`); „Percussive Sound 1“ wegen seiner Spitzen 3 dB leiser.
- **Ohne Bedienelemente:** Puls-Phase, Mischer-Summe, Rausch-Tiefpass, Filter-Aussteuerung, Hüllkurven-Krümmung und gemeinsame LFO-Verzögerung sind Eigenschaften der Juno-Klänge und werden mit dem Klang gespeichert; im Editor gibt es dafür keine Regler. Wer einen anderen Modell-Knopf wählt, setzt sie zurück.
- **Übereinstimmung:** Pegel der Messreihen ±1,5 dB, Hüllkurven unter 1 dB, Tiefpass, Hochpass und Pulsbreite deckungsgleich. Im Spektrum der Klänge (Bänder 500 Hz bis 12,5 kHz) liegen Violin, Piano 1, Popcorn, Horn, Xylophone und Trumpet innerhalb 2–3 dB; Flute und Guitar sind oben 5–10 dB dunkler, Clarinet und Oboe 4–9 dB heller, Clavichord 2 oberhalb 8 kHz deutlich heller als die Aufnahme. Die Schieber-Kennlinie der Grenzfrequenz bleibt die größte Unsicherheit.
- **Quellen:** Schieberwerte Bank A aus dem Projekt junox (GPL-3.0), Messaufnahmen aus dem Projekt Juno60 (MIT), beide von Andy Harman; siehe `THIRD-PARTY-NOTICES.md`.
- **Tests:** `AfPolyJuno60Tests` (neun Tests: Umrechnung, Puls-Phase, Summe, Rauschen, Hüllkurve, LFO-Verzögerung, Selbstschwingung, Modellwechsel, alle Klänge klingen); Chorus I+II in `AfPolyModulationTests`. Drei Klänge mit Attack bzw. Release 9–10 sind in der Ausklang-Prüfung als gewollt vermerkt.

## Dezentes 3D für Bedienelemente: Stil E · Feine Kappe (21.11.2026)

Aus fünf Vorschlägen (Wölbung, Lichtkante, Erhaben und eingelassen, Weiches Licht, Feine Kappe) gewählt: Kappen wirken „gedreht, nicht gegossen“ – ohne Glanz, Metall oder Materialbilder. Kein Element ist größer geworden, alle Layouts passen weiter; Ränder und Fokusrahmen bleiben.

- **Drehregler:** schräger Verlauf auf der Kappe (Licht oben links) und eine schmale Fase aus hellem Innenring und dunkler Kante; unter 26 px nur die Kante. Ring, Wertebogen und Zeiger unverändert.
- **Fader:** Kappe mit Verlauf, Lichtkante und drei Griffrillen, Bahn eingelassen.
- **Waagerechte Schieber wie die Fader:** dieselbe Kappe quer (14 × 20 px, Rillen senkrecht) und dieselbe 4-px-Bahn statt des runden Knopfs; die Bahn bleibt bis zur Kappe in der Akzentfarbe gefüllt, damit der Wert ohne Skala lesbar ist. Höhe weiter 20 px.
- **Knöpfe:** kurzer Verlauf und 1 px Lichtkante in der Kontur – Hauptknopf, Wiedergabe und laufende Aufnahme kräftiger, Nebenknöpfe und Chips neutral; gedrückt sinkt ein Knopf ein. Text- und Symbolknöpfe bleiben flach.
- **Umschalter** (Stumm, Solo, Aufnahmebereit, Schleife, Metronom, Sync, Wippen, Modell-Kacheln): aus erhaben, an eingesunken.
- **Segment-Schalter, Auswahlfelder, Klapplisten:** das gewählte Segment und jedes Feld mit Verlauf und Lichtkante; der Schatten unter dem Segment entfällt.
- **Schalter:** Ein/Aus-Schalter und Hell · System · Dunkel mit eingelassener Bahn; Orgel-Zugriegel und Vibrato-Schalter mit Verlauf und Fase.
- **Tokens:** neue Gruppe `relief` in `design/tokens.json` (18 Tokens, als CSS-Verläufe und Kanten), daraus `Brush.Relief.*` für Hell und Dunkel. Die Verläufe liegen als Schicht über den Flächen – Akzentfarbe, Kontrast-Einstellung und Themenwechsel wirken weiter. Knöpfe wählen ihr Relief mit `controls:Relief.Kind`. Keine Effekte, nur Pinsel und Linien.
- **Behoben:** Drei Schieber hatten keinen Stil und zeigten den Windows-Standard (Mindestanschlag im MIDI-Effekt, Aufnahmeschwelle und Empfindlichkeit in AF Pads); jeder Schieber ohne eigenen Stil sieht jetzt aus wie die übrigen.

## Effekte in der Gerätekette mit Bild (21.11.2026)

Jeder eingebaute Effekt zeigt jetzt über seinen Reglern ein Bild: was die Einstellungen bewirken und beim Abspielen, was gerade passiert. Vorbilder sind Compressor, Saturator, Auto Filter und Echo von Ableton Live 12, FabFilter Pro-C (Kennlinie über dem Pegelverlauf) und Pro-R (Abklingen) sowie Logic ChromaVerb und Space Designer (Impulsantwort).

- **Bild 272 × 160 px** an derselben Stelle wie die Kurve des EQ (die jetzt ebenfalls 160 px hoch ist), Farben nur aus den Tokens, hell und dunkel:
  - **Kompressor:** Kennlinie mit weichem Knie, daneben der Verlauf – grau der Eingang, blau der Ausgang, orange die Pegelreduktion mit Zahl; ein Punkt zeigt, wo der Pegel auf der Kennlinie liegt.
  - **Gate, Limiter:** Pegelverlauf mit Schwelle bzw. Obergrenze, offene Stellen des Gates hinterlegt, Reduktion des Limiters oben.
  - **De-Esser:** Spektrum mit dem Bereich der S-Laute und dem gesenkten Ergebnis. **Multiband:** drei Bänder über der Frequenz mit Pegel, Schwelle und Reduktion je Band.
  - **Sättigung:** Kennlinie des Charakters bei diesem Antrieb, daneben ein Sinus davor und danach. **Filter:** Frequenzgang wie im Effekt (Zustandsvariablen-Filter), violett der Bereich des LFO und wo er gerade steht. **Phaser:** die sechs Kerben, wie sie gerade stehen. **Chorus/Flanger:** die pendelnde Verzögerung, links und rechts versetzt.
  - **Hall:** Direktschall, Vorverzögerung, erste Reflexionen, Fahne bis −60 dB, gestrichelt die Höhen. **Faltungshall:** die echte Impulsantwort des Raums. **Echo:** die Wiederholungen im Taktraster, Ping-Pong oben und unten.
  - **Pump:** die Lautstärke über einen Takt mit Abspielmarke. **Build-up:** Hochpass, Rauschen und Echo-Fahne über der Menge. **Stimmgerät:** Note groß, Skala von −50 bis +50 Cent (ersetzt die Zeile mit Balken).
- **Hauptwerte im Bild ziehen** (Schwelle, Verhältnis, Obergrenze, Frequenz und Resonanz, Antrieb, Vorverzögerung, Nachhall, Zeit und Rückkopplung, Tiefe und Erholung, Menge …): wirkt wie der Regler darunter, ein Zug ist ein Rückgängig-Schritt, Doppelklick setzt den Standard, die Achsen bleiben während eines Zugs stehen. Tastatur: Pfeile, Bild auf/ab, Entf.
- **Messung nur, wenn sichtbar:** Pegel, Pegelreduktion und Spektrum misst ein Effekt nur, solange seine Karte abgerufen wird; sonst keine zusätzliche Rechenzeit. Umgangene Effekte behalten ihr Bild, Live-Werte ruhen.
- **Alle Karten der Gerätekette in voller Höhe:** Instrument, MIDI-Effekte, Arpeggiator, Modulatoren, Effekte und „+“ nutzen die ganze Höhe des Docks; reicht sie nicht, scrollt die Karte selbst (Effekte mit festem Kopf).
- **Behoben:** Die Kurve des EQ mit Spektrum war nie zu sehen (das ViewModel suchte die Kennung „equalizer“, der EQ heißt „eq“). Das Ziehen eines EQ-Punkts legte pro Bewegung zwei Rückgängig-Schritte an; jetzt ist ein Zug ein Schritt.

## Auswahlfelder wie im Design System (21.11.2026)

- **Auswahlfeld (Dropdown) überall gleich:** Jede Wertauswahl ist jetzt ein gerahmtes Feld wie im Entwurf – Fläche `surface-raised`, Rahmen `border`, 26 px hoch, der Wert in `text-primary` (11 px, 500), das ▾ in `text-secondary`. Vorher stand der Wert grau und ohne Rahmen da („Sauber ▾“) und war kaum als Auswahl zu erkennen. Überfahren hebt den Rahmen hervor, bei offener Liste ist er blau (`accent`), wie bei den Klapplisten der Dialoge.
- **Wo:** Raster, Kopf-Auswahl und Pad-Kasten aller sieben Instrumente (AF Poly, AF Wave, AF Mono, AF Organ, AF Keys, FM-Synth, AF Pads), Vorlage des FM-Algorithmus und Tabelle von AF Wave, Gerätekarten (Auswahl-Parameter der Effekte wie Typ und Notenwert, Akkord, Arpeggiator, Modulator, Sidechain), Inspektor (Klang, MIDI- und Audio-Eingang, Ausgang, VCA, Takes), Mixer (Ausgang, VCA, Cue-Ausgang), Raster der Automation, Akkord-Stempel der Piano-Roll und Einstellungen (Mackie Control, Kürzel-Vorlage). Die Klapplisten der AF-Pads-Seiten (Effekt, Quelle, Rückblick, Loop, Zerlegen, Raster) haben dieselbe kompakte Form.
- **Bewusst ohne Feld:** Überschriften-Menüs (Klangname, Kanal, Klang im Instrument-Fenster), die Kopffelder Tempo, Taktart und Tonart, Aktionsmenüs („⋯“, „+ Effekt“) und die Auswahl in Zeilen, die schon gerahmt sind (Matrix, Pad-Ziele).
- **Behoben:** FM-Synth und AF Pads setzten im Detailfeld den Stil des Hinweises „Quelle auf einen Regler ziehen“ doppelt; Visual Studio meldete MC3024.

## Kompakte Oberfläche AF Pads, Modulation je Pad (21.11.2026)

AF Pads folgt AF Poly, AF Wave, AF Mono, AF Organ, AF Keys und dem FM-Synth: Variante B „Signalweg und Detail“ mit denselben Bausteinen. Vorbilder sind der Drum Sampler von Ableton (ein Gerät je Pad, knappe Hüllkurve und Filter), der Programm-Editor von Akai MPC 3 (Ebenen nach Anschlag, Mod-Matrix, Spielweisen wie Flam), NI Battery 4 (Zellen-Matrix mit Schnellzugriff, Ebenen-Mapping), Maschine 3 (Pads unten links beginnend, Bänke) und der Elektron Digitakt II (wenige Regler, LFOs je Spur).

- **Seite Pads ab Standard** mit vier festen Kästen; die Seiten Zerlegen, Mischen, Klangkarte und Kits bleiben:
  - **Signalweg des gewählten Pads:** acht Felder in der Reihenfolge des Signals – Spielen (Wiedergabe, Spielweise, Choke), Ebenen (Zahl und Ebenen-Wahl), Tonhöhe, Filter, Charakter (Drive, Bittiefe), Hüllkurve, Effekte (die zwei Plätze), Ausgang.
  - **Detailfeld:**
    - **Ebenen:** die Ebenen als Ziffern, die Wellenform mit Start und Ende zum Ziehen, die Anschlagskarte, Laden, Ähnlicher Klang, Auf Tonart stimmen; Pegel, Stimmung, Panorama, Dehnen und die Synth-Regler; Experte zusätzlich Anschlag ab/bis und die Gruppen Ebene · Synth.
    - **Hüllkurve:** Aus · AHD · ADSR im Kopf (jetzt schon in Standard), die Kurve zum Ziehen über dem Sample; Halten und Haltepegel teilen sich einen Platz.
    - **Spielen:** die Spielweise als Zeitstrahl und die Choke-Karte der Bank. **Filter** mit der Filterart im Kopf, **Ausgang** mit Stumm und Solo im Kopf, Ziel und Sends.
  - **Die 16 Pads der Bank** rechts statt des X/Y-Pads: Bänke A–D, Aufnehmen, Menü mit Datei, Ordner, Beispiel-Muster und neuem Kit; ein Streifen in der Farbe der Klangart, Choke-Partner leuchten türkis.
  - **Leiste:** Anschlag (mit den festen Reglern → Pegel und → Filter), Zufall, Mod-Hüllkurve, LFO, Kit (die vier Regler der Gerätekarte), Aufnahme, Matrix (Standard 4, Experte 8 Plätze je Pad).
- **Einsteiger** wie bisher: die 16 Pads der Bank A, die Wellenform und vier große Regler.
- **Modulation je Pad neu in der Engine:** bis zu acht Plätze Quelle → Ziel. Anschlag und Zufall wirken je Schlag, die Mod-Hüllkurve (Anstieg, Abklingen, Krümmung) und der LFO (sechs Formen, Hz oder Takt, Neustart oder frei laufend, Phase, Einblenden) laufend in Abschnitten von 32 Samples; Pegel und Panorama gleiten ohne Knacken. Ziele sind Tonhöhe (±24 HT), Start, Länge, Frequenz (±6 Okt), Resonanz, Drive, Pegel (±24 dB) und Panorama; Start und Länge werden beim Schlag gelesen. Pads ohne Modulation rechnen bitgleich wie bisher, Kits ohne Modulation bleiben so knapp gespeichert.
- **Inaktiv statt unsichtbar,** mit Grund und Lösung per Klick: Synth-Regler bei Sample-Ebenen („+ Synth-Ebene“, die neue Ebene wird gewählt), Dehnen bei Synth-Ebenen (Grund ohne Lösung), Anschlagsbereiche außer „Nach Anschlag“ („Ebenen-Wahl: Nach Anschlag“), Filter aus („Filter: Tiefpass“), Hüllkurve aus („Hüllkurve: AHD“), Ausklingen bei One-Shot („Wiedergabe: Gate“), Abwürgen ohne Gruppe („Choke: C1“), Ausblendzeit beim Abschneiden („Abwürgen: Ausblenden“), Flam-Zeit und Wirbel-Raster je nach Spielweise, alle klingenden Felder eines leeren Pads („+ Synth-Ebene“). LFO-Tempo und Takt teilen sich einen Platz.
- **Bewegung beim Spielen:** Regler, die eine Quelle bewegt, zeigen einen wandernden Punkt auf ihrem Ring (die jüngste Stimme des gewählten Pads).
- **Fenster:** öffnet in der Größe der übrigen kompakten Editoren (1280 × 860); wer die frühere Standardgröße nie geändert hat, bekommt sie einmal angepasst.

## Kompakte Oberfläche FM-Synth, Pad und Morph (21.11.2026)

Der FM-Synth folgt AF Poly, AF Wave, AF Mono, AF Organ und AF Keys: Variante B „Signalweg und Detail“ mit denselben Bausteinen. Vorbilder sind der Korg opsix (Operator-Mixer mit Ratio und Pegel je Operator, Operator-Modi), der Elektron Digitone II (wenige, gut klingende Regler), Arturias DX7 V (Hüllkurven zum Ziehen, Matrix), der Yamaha FM-X (acht Operatoren) und das Morph-Quadrat des FM8.

- **Seiten Klang / Klänge** statt Operatoren / Modulation / Klänge. Im Kopf stehen Klangname und Herkunft. Die Seite Klang hat vier feste Kästen und ist mindestens 1320 px breit:
  - **Signalweg:** elf Felder in der Reihenfolge des Signals – Algorithmus (Vorlage und Zahl der Träger, Stapel je Träger als Bild), **OP 1–8 als Operator-Mixer** (Ratio und Pegel, Etikett „Träger“ in Akzentfarbe oder „Mod“, die Welle unter ihrer Hüllkurve), Filter, Ausgang.
  - **Detailfeld:**
    - **Operator:** die DX7-Hüllkurve zum Ziehen (waagerecht die Rate, senkrecht der Pegel) und acht Regler – Pegel, Ratio, Fein, Verstimmen, Fest, Anschlag, Raten-Skalierung, Panorama; „Fest“ macht aus dem Platz Ratio den Regler Frequenz. Im Kopf An, Welle, die Rolle („Mod → OP 1“) und Solo. Experte: der Modus im Kopf (FM, Ring, Filter, Filter-FM, Falter) und die festen Gruppen Frequenz · Hüllkurve · Skalierung · Klang.
    - **Algorithmus:** Vorlage mit ◂ ▸ und Menü (DX7 1–32 und zwölf für acht Operatoren), Diagramm zum Anklicken, im Experten-Modus die Verschaltung 8 × 8; Rückkopplung mit Stärke, Von und Auf.
    - **Filter** (Typ im Kopf) und **Ausgang** mit Lautstärke, Transponieren, Anschlagkurve, Vintage und den Stimmen (Poly · Mono · Legato, Unisono, Glide, Bend, MPE); Experte: Gruppen Ausgang · Stimmen.
  - **Pad** – neu für den FM-Synth.
  - **Leiste** mit neun Reitern: Hüllkurven (Tonhöhe, Mod 1, Mod 2), LFO 1 (DX7), LFO 2, LFO 3 (Experte), Makros, Spielhilfen, Matrix (Standard 8, Experte 16 Plätze), Pad-Ziele, Morph-Ecken.
- **Einsteiger** sehen jetzt auch den FM-Editor: sieben große Regler der Gerätekarte (Helligkeit, Rückkopplung, Ausklang, Makro 1–4) und das Pad. Vorher gab es nur die Reglerliste.
- **Pad und Morph neu in der Engine:** Pad X, Y und Z sind Quellen der Matrix; Pad-Ziele entstehen, indem man eine Achse auf einen Regler zieht. Im Morph-Modus überblendet das Pad vier ganze Klänge in den Ecken (wie das Morph-Quadrat des FM8): Pegel, Raten, Filter und Tiefen fließend, Ratios, Wellen, Algorithmus und Rückkopplungsweg von der nächsten Ecke. Ältere Klänge laden unverändert.
- **Inaktiv statt unsichtbar,** mit Grund und Lösung per Klick: OP 7 und 8 in DX7-Vorlagen („Vorlage: zwei Viererstapel“), Operator aus („Operator an“), Modus ohne Eingang (Grund ohne Lösung), Modus-Stärke bei FM und Ring („Modus: Filter“), Skirt und Resonanz der Welle („Welle: Spektral …“), Filter aus („Filter: Tiefpass 24“), Rückkopplungsweg bei Stärke 0 („Stärke 3“), Unisono-Verstimmung und -Breite („Unisono 2 Stimmen“), Glide-Legato („Glide 50 ms“), MPE-Bend („MPE an“), Federn des Pads, Ziele von X und Y im Morph („Pad-Modus: Zuweisen“). Ratio/Frequenz und LFO-Tempo/Takt teilen sich je einen Platz.
- **Regler der Gerätekarte:** Die Rückkopplung ändert im Editor die Karte, solange dort ein Wert gesetzt ist; Helligkeit (Pegel der Modulatoren) und Ausklang (Release-Raten) rechnet der Editor heraus, damit klingt, was ein Regler zeigt. Ändert eine Aktion Klang und Karte zugleich, ist das ein Rückgängig-Schritt. Gespeichert wird, was klingt.
- **Bewegung beim Spielen:** Regler, die Automation, Pad oder Morph bewegen, zeigen einen wandernden Punkt auf ihrem Ring.
- **Fenster:** Es wächst einmal so weit, dass die Seite Klang passt; schmale Fenster scrollen waagerecht. Die alten Standard-Anordnungen der Seiten Operatoren und Modulation entfallen.

**Behoben:** Im Morph-Modus wirkten die Pad-X/Y-Ziele der nächstgelegenen Ecke zusätzlich zur Überblendung. Bedienelemente im Kopf des Detailfelds (alle Instrumente) zeigen jetzt nur die ihrer Stufe.

## Kompakte Oberfläche AF Keys (20.11.2026)

Die AF Keys folgen AF Poly, AF Wave, AF Mono und AF Organ: Variante B „Signalweg und Detail“ mit denselben Bausteinen. Vorbilder sind der Konzertflügel und das Klavier (wie beim Klaviertechniker), das Tine- und Reed-E-Piano mit Suitcase-Vari-Pan, das Clavinet D6 und das Cembalo.

- **Seiten Klang / Klänge** statt Piano / Technik / Effekte & Pad / Klänge. Im Kopf steht die **bearbeitete Schicht als Segment** A · B mit ihrem Modell; bei einem einzelnen Instrument heißt B „**B +**“ – ein Klick legt die zweite Schicht an (Layer) und wählt sie. Daneben die Spielweise („Einzeln“, „Layer“, „Split bei C4“). Die Seite Klang hat vier feste Kästen:
  - **Signalweg:** acht Module in der Reihenfolge des Klangs – Instrument, Mechanik, Resonanz, Geräusche, Preamp · EQ, Vari-Pan, Effekte, Raum. Instrument zeigt das Modell, die Mechanik je Modell ihre zwei Hauptregler oder die gedrückten Wippen, Effekte die eingeschalteten Effekte.
  - **Detailfeld:**
    - **Instrument:** Familie, Modelle der Familie und die Charakter-Voreinstellungen; Helligkeit, Ausklang, Breite, Pegel, Oktave.
    - **Mechanik folgt dem Modell:** Flügel und Klavier Deckel, Saitensteife, Chorsaiten mit dem Bild des Flügels von der Seite (der Deckel öffnet sich mit dem Regler); E-Piano Bell und Voicing mit Klangstab, Zinke und Tonabnehmer; Clavinet die vier Filter-Wippen Brilliant · Treble · Medium · Soft, Tonabnehmer und Dämpfer; Cembalo die vier Register 8′ I · 8′ II · 4′ · Laute. Der Regler „Härte“ entfällt – das ist die Helligkeit im Modul Instrument.
    - **Effekte** in einem Modul: Standard zeigt das Wesentliche, Experte die festen Gruppen Kompressor · Modulation · Delay.
  - **Pad**, kompakt.
  - **Leiste** mit fünf Reitern: Pad-Ziele, Morph-Ecken, **Tastatur** (Einzeln · Layer · Split, Split-Punkt, Balance, die Bereiche der Schichten über der Mini-Klaviatur), **Anschlag**, **Stimmung** (je Taste im Experten-Modus).
- Signalweg und Detail zeigen immer die Schicht im Kopf; Raum, Pad, Anschlag und Stimmung gelten für beide Schichten.
- **Inaktiv statt unsichtbar:**
  - Resonanz ist bei E-Piano und Clavinet gesperrt, Preamp · EQ bei Flügel, Klavier und Cembalo, Vari-Pan außer beim E-Piano – jeweils an ihrem Platz, mit Grund und der Lösung „Modell: Konzertflügel“ bzw. „Modell: Tine-Piano“ (setzt das Modell der Schicht, rückgängig zu machen). Beim Cembalo klingt nur das Gehäuse mit.
  - Weitere Sperren mit Lösung: „Kompressor an“, „Effekt: Chorus“, „Delay an“, „Spielweise: Split“/„Layer“ (Split-Punkt, Balance), „Kurve: Fest“, „Werckmeister III“ (Grundton), „Pad-Modus: Zuweisen“; das Pedalgeräusch beim Clavinet ohne Lösung (kein Haltepedal).
- **Pad-Ziele per Ziehen:** Pad X, Y oder Z aus dem Reiter Pad-Ziele auf einen Regler ziehen legt ein Pad-Ziel an (blau); der Ring des Ausklangs und des Vari-Pan-Tempos folgt der logarithmischen Skala.
- **Regler der Gerätekarte** (Helligkeit, Ausklang, Tremolo, Raum, Lautstärke, Balance) ändern im Editor die Karte, solange dort ein Wert gesetzt ist. Fehler behoben: Vorher änderten sie nur den Klang und waren dann nicht zu hören. Schicht B, die den Reglern der Karte um dieselbe Änderung folgt, klingt jetzt genau mit dem gezeigten Wert; Modellwahl und Charakter sind auch mit gesetzter Helligkeit zu hören.
- **Bewegung beim Spielen:** Regler, die Pad-Ziele, Morph oder Automation bewegen, zeigen einen wandernden Punkt in Pad-Blau; im Bild des Flügels zeigt eine gestrichelte Linie, wo der Deckel gerade klingt.
- **Fenster:** Es wächst einmal so weit, dass die Seite Klang passt; schmale Fenster scrollen waagerecht. Die alten Standard-Anordnungen der Seiten Piano, Technik und Effekte & Pad entfallen.

**Behoben, auch bei AF Organ:** Änderte eine Aktion Klang und Gerätekarte zugleich (Modellwahl, Charakter, Lösung einer Sperre), brauchte Rückgängig zwei Schritte und stellte nach dem ersten nur die Karte zurück. Jetzt ist es ein Schritt.

## Kompakte Oberfläche AF Organ, neue Pad-Ziele, zuverlässige Super-Tipps (20.11.2026)

Die AF Organ folgt AF Poly, AF Wave und AF Mono: Variante B „Signalweg und Detail“ mit denselben Bausteinen. Vorbilder sind die Tonrad-Orgel mit Leslie (B-3), die Vox Continental und die Farfisa Compact.

- **Seiten Klang / Klänge** statt Orgel / Leslie & Klang / Klänge. Im Kopf steht das **Modell als Segment** (Tonrad · Vox · Farfisa). Die Seite Klang hat vier feste Kästen:
  - **Signalweg:** sieben Module – Oberes Manual, Unteres Manual, Pedal, Perkussion, Vibrato, Vorstufe, Leslie. Manuale und Pedal zeigen ihre Zugriegel als Balken und die Registrierung, die Vorstufe Klick und Röhre, das Leslie seinen Zustand.
  - **Detailfeld:**
    - **Oberes Manual folgt dem Modell:** Tonrad mit 9 großen Zugriegeln und A/B, Vox mit 6 Zugriegeln (16′ 8′ 4′ IV ∿ ∧) und eigenem Vibrato, Farfisa mit 8 Wippschalter-Registern, Helligkeit, Booster und Vibrato.
    - Daneben die **Zugriegel-Gruppen** Fundament, Quinten, Oktaven, Glanz (Vox: Klangfarbe) als Ziele fürs Pad.
    - Das Vibrato zeigt den Drehschalter, das Leslie den Halbmond.
    - Im Kopf des Leslie stehen Aus · Langsam · Schnell (Experte: Bremse) und das Kabinett.
    - Die **Vorstufe** enthält jetzt auch den Federhall; im Experten-Modus hat sie die Gruppen Klang · Tonrad-Charakter, das Leslie die Gruppen Kabinett · Rotoren.
  - **Pad**, kompakt.
  - **Leiste** mit drei Reitern: Pad-Ziele, Morph-Registrierungen, **Tastatur**. Die Tastatur zeigt Modus und Split ab Standard, MIDI-Kanäle im Experten-Modus, ein Bild der Klaviatur mit den Bereichen und den festen Hinweis auf Mod-Rad (Leslie) und Schwellpedal (CC 11).
- **Inaktiv statt unsichtbar:**
  - Bei Vox und Farfisa bleiben Unteres Manual, Pedal, Perkussion, Vibrato und der Reiter Tastatur gesperrt an ihrem Platz, mit „nur Tonrad“ und der Lösung „Modell: Tonrad“.
  - Weitere Sperren mit Lösung: „Perkussion an“, „Perkussion leise/normal“, „Abklingen schnell/langsam“, „Auf C3 schalten“, „Vibrato leicht“, „Leslie langsam“, „Tastatur teilen“, „Geteilt mit Pedal“, „Pad-Modus: Zuweisen“ (Ziele von X und Y im Morph).
- **Regler der Gerätekarte** (Klick, Röhre, Schweller, Lautstärke, Perkussion, Leslie) ändern im Editor die Karte, solange dort ein Wert gesetzt ist. Fehler behoben: Vorher änderten sie nur den Klang und waren dann nicht zu hören.
- **Bewegung beim Spielen:**
  - Regler, die Pad-Ziele, Morph oder Automation bewegen, zeigen einen wandernden Punkt in Pad-Blau.
  - Der Schatten der Zugriegel folgt dem, was klingt – auch der Automation der Zugriegel.
- **Fenster:** Es wächst einmal so weit, dass die Seite Klang passt; schmale Fenster scrollen waagerecht. Die alten Standard-Anordnungen der Orgel entfallen, weil die Seite jetzt vier feste Kästen hat.

**Pad-Ziele neu (AF Poly, AF Wave, AF Mono, AF Organ):**
- Eine gemeinsame Vorlage für den Reiter:
  - Je Achse ein blauer Chip „Pad X/Y/Z“ zum Ziehen.
  - Darunter drei kompakte Zeilen (Ziel ▾, kleiner Regler, Wert); leere sind gedimmt.
  - Rechts, abgetrennt, die Pad-Einstellungen und die Physik.
- Den Chip auf einen Regler zu ziehen legt ein Pad-Ziel dieser Achse mit 50 % an; höchstens drei je Achse, sonst ein Hinweis.
  - AF Mono: ein Pad-Ziel; bei Tonhöhe ein Achtel.
  - AF Wave und AF Poly: ein Matrix-Platz mit der Achse.
  - AF Organ: auch auf Zugriegel-Gruppen und das Leslie.
- Fehler behoben: Bei AF Mono wirken im Morph-Modus die Ziele von X und Y nicht. Jetzt sind sie gesperrt, wie bei der Orgel.

**Super-Tipps zuverlässig:**
- Ursache: Seit .NET 6 hält WPF einen offenen Tooltip, solange die Maus in seiner „sicheren Fläche“ bleibt. Da unsere Tipps unter dem Element erscheinen, lagen sie oft über dem nächsten Regler – der alte Tipp blieb stehen, der neue kam nicht.
- Jetzt schließt ein Super-Tipp sofort, sobald die Maus ein anderes Element mit eigenem Tipp erreicht (auch ein inneres) oder ihr Element verlässt. Es ist immer höchstens einer offen.

- **Grenze:** AF Keys, der FM-Synth und AF Pads folgen in eigenen Schritten.

## Kompakte Oberfläche AF Mono (20.11.2026)

AF Mono folgt AF Poly und AF Wave: dieselbe Oberfläche nach Variante B „Signalweg und Detail“, mit denselben Bausteinen. Vorbild für die Reihenfolge ist das Model D, von links nach rechts: Oszillatoren, Mixer, Filter und Hüllkurven.

- **Seiten Klang / Klänge** statt Synth / Modulation / Klänge. Die Seite Klang hat vier feste Kästen:
  - **Signalweg:** neun Module – Osz 1, Osz 2, Osz 3, Mixer, Filter, Filter-Hüllkurve, Verstärker, Spielweise, Ausgang. Jedes zeigt ein Bild (Form-Morph der Oszillatoren, Pegel, Frequenzgang je Filtercharakter, Hüllkurven, Glide) und zwei Hauptregler.
  - **Detailfeld:** Im Experten-Modus stehen die Regler von Mixer und Filter in **festen Gruppen:** Quellen · Färbung bzw. Tiefpass · Charakter. Charakter und Steilheit stehen im Kopf des Filters. Die Beschreibung nennt Form und Fußlage („Säge · 8′“), Charakter und Steilheit oder das Glide.
  - **Pad**, kompakt.
  - **Modulationsleiste** mit sieben Reitern: LFO 1, LFO 2, **Mod-Mix · Rad** (wie beim Model D, dazu Osz 3 und Rauschen als eigene Quellen), Spielhilfen, **Busse** (im Experten-Modus **Matrix**), Pad-Ziele, Morph-Ecken.
- **Inaktiv statt unsichtbar,** mit Grund und Lösung per Klick, zum Beispiel:
  - „Sub auf 50 %“ (Sub-Art) und „Rauschen auf 30 %“ (Rauschfarbe)
  - „Charakter: Ladder“ (Steilheit, Dual), „Charakter: MS“ (Hochpass), „Charakter: Multimode“ (Übergang), „Dual: parallel stereo“ (Abstand)
  - „Form: Rechteck“ (Pulsbreite)
  - „Glide: immer“ und „Glide: immer, 80 ms“ (Glide-Kurve, „gleitet“)
  - „Zur Mitte zurückfedern“ (Federn des Pads)
- **„stumm“ statt Schloss:** Ein Oszillator mit Pegel 0 % bleibt bedienbar. Osz 3 moduliert weiter, Osz 1 treibt weiter die FM von Osz 2.
- **Busse und Matrix:** Im Standard-Modus zeigt der Reiter „Busse“ die zwei festen Busse. „+ Modulation“ und das Ziehen einer Quelle belegen nur diese beiden; sind sie voll, sagt es die Statuszeile. Der Experten-Modus zeigt als „Matrix“ alle zehn Plätze in zwei Spalten.
- **Farben der Quellengruppen** wie bei AF Wave: Hüllkurven bernstein, LFOs violett, Osz 3 · Rauschen · Mod-Mix petrol, Pad blau, Spielhilfen orange.
- **Pad-Ziele** erscheinen unter „Bewegt von“ und am Ring der Regler. Ein Klick öffnet den Reiter Pad-Ziele, × entfernt das Ziel.
- **Bewegung beim Spielen** wie bei AF Poly und AF Wave: Automation, Morph und Modulation der klingenden Note, in der Farbe der Quelle.
- **Fenster:** bleibt bei 1320 × 860. Es wächst einmal so weit, dass die Seite Klang passt, und schmale Fenster scrollen waagerecht.
- **Allgemein:** Die Bausteine haben dazu bekommen:
  - die Matrix: in jeder Stufe eigene gezeigte Plätze
  - die Reiter: einen Titel, der mit der Stufe wechselt
  - die Modulatoren: weitere Quellen zum Ziehen
  - die Module: einen Zustand im Feld („stumm“), ohne zu sperren
- **Grenze:** AF Organ, AF Keys, der FM-Synth und AF Pads folgen in eigenen Schritten.

## Kompakte Oberfläche AF Wave (20.11.2026)

AF Wave folgt AF Poly: dieselbe Oberfläche nach Variante B „Signalweg und Detail“, mit den Bausteinen von AF Poly. Was es bei AF Wave zusätzlich braucht (große Oszillatoren, vier Hüllkurven, vier LFOs, Schritte, 32 Matrix-Plätze), ist so eingebaut, dass die Zahl der Bedienelemente nur von der Stufe abhängt.

- **Seiten Klang / Effekte / Klänge**, im Experten-Modus dazu **Wellen** (der Wellen-Editor bleibt eine eigene Seite). Die Seite Klang hat vier feste Kästen:
  - **Signalweg:** neun Module – Osz. A, B, C, Sub · Rauschen, Filter 1, Filter 2, Verstärker (Hüllkurve 1), Stimmen, Ausgang – mit Bild und je zwei Hauptreglern.
  - **Detailfeld:** Der Oszillator zeigt den 3D-Wellenstapel mit Tabellenwahl (◂ ▾ ▸, Mausrad), im Experten-Modus dazu „Im Wellen-Editor öffnen“. Im Experten-Modus stehen seine 26 Regler in **vier festen Gruppen:** Welle · Warp · Unison · Tonhöhe und Phase. In Standard sind es sechs Regler ohne Gruppen. Ein Punkt an einer Gruppe zeigt, dass darin etwas moduliert wird.
  - **Pad**, kompakt.
  - **Modulationsleiste** mit elf Reitern: Hüllkurven 2–4, LFO 1–4 (gezeichnete Formen mit Vorlagen), Schritte, Makros (die acht Regler der Gerätekarte), Spielhilfen (mit MPE), Matrix, Pad-Ziele, Morph-Ecken. LFO 3/4, Hüllkurven 3/4 und die **Matrix nur im Experten-Modus**.
- **Inaktiv statt unsichtbar,** mit Grund und Lösung per Klick, zum Beispiel:
  - „Unison auf 2“, „Warp 2: FM“ (der Modulator wirkt nur bei FM, Ring und AM), „Phase: fest“, „Verhältnis-Modus aus“
  - „Filter 2 einschalten“, „Beide Filter einschalten“ (die Verschaltung braucht beide), „Typ: Multimode“ (Übergang)
  - „Sub einschalten“, „Auf Poly stellen“, „Drive einschalten“
- **Kopf des Detailfelds:** Ein/Aus, Filtertyp und Verschaltung werden nicht mitgesperrt; ein ausgeschaltetes Modul trägt im Signalweg ein Schloss.
- **Geteilte Plätze:** LFO-Rate oder Teilung, Delay-Zeit oder Takt, Oktave oder Verhältnis.
- **Farben der Quellengruppen** wie bisher: Hüllkurven bernstein, LFOs violett, Schritte petrol, Pad blau, Makros grün, Spielhilfen orange. Ringe, Punkte, Reiter, Ziehgriffe und Matrixzeilen tragen die Farbe der Quelle.
- **„+ Modulation“** nur im Experten-Modus (es braucht die Matrix); in Standard steht ein Hinweis, eine Quelle auf einen Regler zu ziehen. Die Matrix zeigt alle 32 Plätze als feste Zeilen in zwei Spalten.
- **Seite Effekte:** ausgeschaltete Effekte lassen ihre Regler gesperrt stehen; darunter die Zeile „Quellen“ zum Ziehen auf einen Effekt-Regler.
- **Bewegung beim Spielen** wie bei AF Poly, in der Farbe der Quelle. Dazu hebt der Schritt-Modulator den laufenden Schritt hervor, und im Wellenstapel zeigt ein Band den Weg einer modulierten Position.
- **Fenster** öffnet wie AF Poly in 1280 × 860; Fenster in der alten Standardgröße wachsen mit.
- **Grenze:** AF Mono, AF Organ, AF Keys, der FM-Synth und AF Pads folgen in eigenen Schritten.

## Kompakte Oberfläche AF Poly (20.11.2026)

AF Poly hatte so viele Bedienelemente, dass manches kaum benutzbar war, und je nach Klang kamen Regler hinzu oder fielen weg – im Layout-Modus ließ sich so nichts dauerhaft anordnen. Umgesetzt ist Vorschlag B „Signalweg und Detail“ (nach Arturia Pigments, Bitwig Polymer und Vital). Die Bausteine sind allgemein gehalten und werden danach auf die anderen Instrumente übertragen.

- **Inaktiv statt unsichtbar:** Was gerade nicht wirkt, bleibt an seinem Platz, gedimmt und gesperrt (Wert „—“). Der Super-Tipp nennt den Grund („Gerade ohne Wirkung: Das Delay ist aus.“). Ein Klick öffnet die Erklärung mit einer Lösung per Klick, zum Beispiel „Delay einschalten“, „Puls auf 50 %“, „Unison auf 2“ oder „Ebene B anlegen“; auch die Lösung ist rückgängig zu machen. Wo es keine sinnvolle Lösung gibt (nur ein Oszillator beim JU-60), sagt die Erklärung, was zu tun ist. Das gilt auch für ganze Module (Osz. 2 beim JU-60) und Reiter (Morph-Ecken außerhalb von Morph). Die Zahl der Bedienelemente hängt nur noch von der Stufe ab.
- **Seiten Klang / Effekte / Klänge.** Die Seite Klang hat vier feste Kästen:
  - **Signalweg:** neun Module mit Live-Bild (Wellenform, Frequenzgang, Hüllkurve, Pegel) und je zwei Hauptreglern.
  - **Detailfeld** fester Höhe für das gewählte Modul: großes Bild, alle Regler, „Bewegt von“, „+ Modulation“.
  - **Pad**, kompakt.
  - **Modulationsleiste** mit sieben Reitern: LFO 1/2, Makros, Spielhilfen, Matrix, Pad, Morph-Ecken.
- **Modulation per Ziehen:** LFOs, Hüllkurven, Makros und Spielhilfen auf einen Regler ziehen; ein violetter Ring und ein Punkt am Modul zeigen sie an. Der Super-Tipp nennt „Bewegt von: LFO 1 +50 %“. Die Matrix zeigt alle 16 Plätze als feste Zeilen.
- **Fenster:** wächst beim ersten Öffnen einmal auf die Seite Klang; schmale Fenster scrollen waagerecht, statt sich zusammenzuschieben.
- **Bewegung beim Spielen:** Regler, die Automation oder Modulation gerade bewegt, zeigen die klingende Stellung als wandernden Punkt auf ihrem Ring, mit einer feinen Spur vom eingestellten Wert aus. Das gilt für die Regler von AF Poly (Automation über die Schnellregler und die Modulation der zuletzt angeschlagenen Stimme) und für die Schnellregler aller Instrumente im Instrument-Fenster und in der Gerätekarte: Akzentfarbe für Automation, Modulationsfarbe für einen Modulator. Auch der Punkt im Pad folgt automatisierten Achsen. Nach dem letzten Ausschlag bleibt die Anzeige 0,8 Sekunden stehen, damit nichts flackert.
- **Nachgebessert:**
  - Die Matrix steht immer in drei Spalten; bisher standen die Plätze manchmal alle in einer Zeile, bis man die Fenstergröße änderte.
  - Das Fenster von AF Poly öffnet 40 Pixel breiter und höher (1280 × 860); Fenster, die noch in der alten Standardgröße stehen, wachsen mit.
  - Die Ziehgriffe der Quellen sind Rechtecke mit abgerundeten Ecken statt Pillen.
- **Grenze:** Die anderen Instrumente folgen in eigenen Schritten. Bis dahin blenden AF Mono, AF Wave, AF Organ, AF Keys, der FM-Synth und AF Pads unpassende Regler weiter aus; ihre Regler zeigen die Bewegung beim Spielen noch nicht (ihre Schnellregler schon).

## Etappe 17 – Assistenten (20.11.2026)

Fünf Hilfen, die Arbeit abnehmen oder den Einstieg erleichtern – nach dem Vorbild von iZotope Ozone und Logic Pro (Master-Assistent), Cubase und iZotope RX (Verlauf), REAPER (Projektstände), Ableton Live und Studio One (Start und Hilfe). Alle mit Super-Tipps, drei Bedienstufen, Englisch und Deutsch, hell und dunkel.

- **Verlauf als Zeitleiste** (Bearbeiten › Verlauf, Strg+H): jeder Schritt mit Uhrzeit, „Projekt geöffnet“ als fester Anfang, Sprung zu jedem Schritt in einem Zug. Strukturänderungen sind jetzt rückgängig zu machen: Spuren hinzufügen und löschen, MIDI-Import, Akkordspur, Loops als neue Spur, Plugin-Spuren, Busse, Ausgänge, Sidechain, Pads-Busse, Begleitmusiker, Mix-Vorschläge. Der Verlauf übersteht den Neuaufbau des Projekts (bisher wurde er dabei geleert).
- **Projekt-Zeitreise:** Jedes Speichern und automatische Speichern (jetzt alle 2 Minuten) legt einen Stand im Ordner „<Projekt>.backups“ ab. Ausgedünnt statt gelöscht: die neuesten 20, einer je Stunde für einen Tag, einer je Tag für 30 Tage, markierte für immer. Vorschau mit Mini-Übersicht und Unterschied zu jetzt, Wiederherstellen (selbst rückgängig zu machen), Als Kopie öffnen.
- **Master-Assistent** (Projekt › Master-Assistent, Mixer › Mastern …): Ziel (neun Plattformen von Spotify bis Club und CD oder ein Referenztrack), Charakter (Transparent, Sauber, Warm, Druck), Analyse der lautesten 30 Sekunden (Lautheit, True Peak, PLR, Breite, Klangbalance in 32 Bändern), Vorschlag als normale Geräte: EQ, Bus- oder Mehrband-Kompressor, Sättigung, Limiter, je Gerät mit Begründung. Der Limiter wird auf 0,3 LU genau eingemessen. Dazu Stärke 0–100 % und ein Vergleich Original / Gemastert / Referenz bei gleicher Lautheit. Übernehmen ist ein Rückgängig-Schritt.
- **F1-Hilfe und Hilfe-Center:** F1 erklärt das Bedienelement unter der Maus mit Titel, Kürzel, ausführlichem Text, passendem Artikel und verwandten Elementen. Das Hilfe-Center hat 15 Artikel von „Erste Schritte“ bis „Tastenkürzel“, „Zeig es mir“, „Lernpfad starten“ und eine Suche über Artikel, Hilfetexte und Befehle. Die Tastenübersicht liegt jetzt auf Umschalt+F1.
- **Spielplatz** (Projekt › Spielplatz): ein fertiges Jam-Set im Clip-Launcher (AF Pads, AF Poly, AF Wave; vier Szenen, a-Moll mit Skalen-Sperre, 110 BPM). Nichts muss gespeichert werden; „Als Projekt behalten“ macht daraus ein normales Projekt, „Zurücksetzen“ stellt es wieder her.
- **Startseite „Was möchtest du machen?“** beim Start (abschaltbar) und bei Projekt › Neu (Strg+N). Sechs Ziele verbinden Vorlage, Ansicht, Lernpfad und Hilfe-Artikel zu einem Klick:
  - Beat bauen (öffnet den Pads-Editor) und Song schreiben
  - Elektronische Musik
  - Aufnehmen (Gesang scharfgeschaltet, Metronom an)
  - Mischen und Mastern (fertige Spuren laden, Mixer)
  - Einfach spielen (Spielplatz)

  Daneben „Zuletzt geöffnet“ (zehn Projekte mit Datum, fehlende ausgegraut, auch als Menü) und die Beispiele. Im Einstieg große Kacheln mit „Weiterarbeiten“, im Experten eine kompakte Liste und auf Wunsch der Start direkt ins letzte Projekt. „Eigenes Projekt …“ (Strg+Umschalt+N) öffnet den Assistenten, jetzt auch mit den Vorlagen Aufnehmen und Mischen.
- **Geänderte Vorlagen:** Beats spielt die Drums mit AF Pads, Elektronisch nutzt AF Poly statt Supersaw.
- **Grenzen:**
  - Der Master-Assistent arbeitet mit Regeln und Messungen, nicht mit einem gelernten Modell. Er analysiert nur einen Ausschnitt (die lautesten 30 Sekunden).
  - Projektstände gibt es nur für Projekte mit Ordner (nicht für Beispiele und den Spielplatz).
  - „Mischen und Mastern“ übernimmt Spuren ohne Tempoerkennung: in Originallänge auf einem Projekt mit 120 BPM.
  - Die Hilfe-Artikel sind Text ohne Bilder.

## Etappe 16 – Instrumente (19.11.2026)

Drei neue eigene Instrumente nach denselben Grundsätzen wie AF Mono, AF Organ, AF Keys und der FM-Synth: Stärken der führenden Geräte und Programme übernommen, Einsteiger mit wenigen großen Reglern, ab Standard eigene Editoren mit Seiten, Super-Tipps auf Englisch und Deutsch, alle Werksklänge auf −20 LUFS abgeglichen.

- **AF Wave** (Wavetable-Synth nach Serum, Vital, Pigments und PPG): drei Oszillatoren mit Position, Unison bis 16, Sub und Rauschen; zwei Warp-Plätze je Oszillator (Biegen, Sync, Falten, FM/Ring/AM, Spektral-Warps); zwei Filter (Ladder, MS, Curtis, Multimode, Kamm, Formant, Disperser, Phaser) seriell, parallel oder stereo; vier Hüllkurven, vier LFOs (auch gezeichnet), 16-Schritt-Modulator, Matrix mit 32 Plätzen, MPE; Effekte; Pad mit Morph über vier Ecken und **Physik-Modus** (Kugel über Hügel oder Mulde – auch für AF Mono, AF Organ und AF Keys). Editor mit 3D-Wellenstapel, Modulation per Ziehen auf einen Regler und Wellen-Editor (Obertöne zeichnen, WAV-Wavetables, Tabellen aus Audio). **120 Wavetables, 64 Klänge.** Eigene Klänge in Presets\Wavetable.
- **AF Poly** (polyfoner Analog-Synth nach Prophet-5, Jupiter-8, OB-X und Juno-60): Modelle P-5, JP-8, OB-X, JU-60 mit eigenen Filtern (Curtis, SSM, OTA 12/24 dB, SEM stufenlos), Hüllkurvenform und Oszillator-Bauart; 16 Stimmen (8 oder 32) mit Vintage-Streuung je Stimme; Poly-Mod, Cross-Mod, Sync; Unison bis 16, Poly-Glide, Binaural, Ebenen A/B (Dual, Split); zwei LFOs mit Verzögerung, Matrix mit 16 Plätzen, MPE; Chorus I/II/I+II und Ensemble. Zweifache Überabtastung beim Spielen, vierfach beim Export. **64 Klänge**, eigene in Presets\Poly.
- **AF Pads** (Drum-Sampler nach MPC, Maschine, Battery, Ableton Drum Rack, Elektron und Ableton Simpler): 64 Pads in vier Bänken (Bank A nach General MIDI), bis zu acht Ebenen je Pad (Anschlag, reihum, zufällig, alle), Hüllkurve, Filter, Drive, Bitreduktion, Choke-Gruppen ohne Knacken; Import von WAV, Ordnern (Ebenen aus „_v1/_rr1“) und SFZ.
  - **Zerlegen:** Transienten, Raster, gleiche Teile oder manuell; Stücke auf Pads samt Muster-Clip, der den Loop nachspielt; Ausschnitte vorschlagen; „Auf Tonart stimmen“; Loops ans Projekttempo dehnen.
  - **Aufnahme aufs Pad:** Pegelschwelle mit 10 ms Vorlauf, **Rückblick** (die letzten 60 s von Eingang und Summe, auch ohne laufende Aufnahme), Resampling, automatisches Aufräumen.
  - **Mischen:** zwei Effekte je Pad, vier Busse mit drei Effekten und Sends, Summen-Effekt; jeder Bus wahlweise als **eigener Mixer-Kanal**; Stumm/Solo, Flam, Drag, Wirbel; **Parameter-Locks** je Note im Drum-Editor.
  - **Oberfläche:** Seiten Pads, Zerlegen, Mischen, Klangkarte, Kits; Klickhöhe als Anschlag; Ziehen von Dateien, Pads und Klängen; **Klangkarte** ordnet alle Klänge nach Ähnlichkeit, „Ähnlicher Klang“ tauscht eine Ebene.
  - **Werks-Inhalt, in AF.MIXER gerechnet:** 400 One-Shots (u. a. 808 auf allen zwölf Tönen), **48 Kits** in acht Kategorien (Hip-Hop, Trap, House, Techno, Electro & Breaks, Pop, Acoustic, FX), **24 Loops** von 80 bis 174 BPM, Beispiel-Muster je Kit. Eigene Kits in Presets\Pads.
- **Drei neue Beispielprojekte im Stil der mittleren 80er** (Projekt → Beispielprojekte), eigene Kompositionen, alles ausgeschrieben:
  - *Neonherz* (Synthpop, d-Moll, 118 BPM): Drumcomputer aus AF Pads mit Gated Reverb auf eigenem Mixer-Kanal und Simmons-artigen Tom-Fahrten (Tonhöhen-Locks), Juno-Bass in Oktav-Achteln, Juno-Fläche durch einen Phaser, Oberheim-Brass-Stabs aus dem Akkord-MIDI-Effekt, Arpeggio und Lead aus AF Wave, DX7-Röhrenglocken, VCA-Gruppe „Synths“.
  - *Kalte Fenster* (New Wave, e-Moll, 136 BPM): Kit „Rock-Raum“ mit Flams und Drags, ein 2/4-Takt vor jedem Refrain, Achtel-Bass und melodischer Hochbass, Zupf-Arpeggien mit Chorus und punktiertem Echo, OB-X-Streicher mit Phaser, Sync-Lead.
  - *Spiegelsaal* (Synth-Ballade, Es-Dur, 92 BPM): E-Piano und Bass vom DX7, Jupiter-Streicher, PPG-Chor, riesige Gated-Snare, Rückung nach E-Dur im letzten Refrain, Ritardando auf der Tempospur, Faltungshall.
- **Grenzen:** AF Wave liest WAV-Wavetables, aber keine Serum-Presets. AF Poly ahmt die Vorbilder nach, ist kein Schaltungsmodell einzelner Bauteile. AF Pads: die Kategorienamen der Kits sind englisch; sehr leise Geisternoten unter einer ausklingenden offenen Hi-Hat erkennt das Zerlegen nicht als eigene Schläge; Aufnahme aufs Pad aus einer Spur ist in der Engine vorhanden, im Editor wählbar sind Eingang und Summe.

## Etappe 15 – Steuerung (18.11.2026)

- **MIDI-Learn** (Taste „MIDI“ in der Transportleiste oder Strg+Umschalt+M): einschalten, einen Regler oder Schalter in AF.MIXER bedienen, dann einen Regler oder eine Taste am Controller – zugewiesen. Lernbar sind Lautstärke, Panorama und Sends von Spuren, Gruppen- und Return-Bussen und Master, alle Effektparameter sowie Stumm, Solo und Aufnahme der Spuren. Per Rechtsklick lassen sich auch **Befehle** (Start, Stopp, Aufnahme, Schleife, Rückgängig … – alle Befehle des Menüs) auf Controller-Tasten legen.
- Modi je Zuweisung (Rechtsklick auf „MIDI“): Absolut, **Abholen** (kein Wertsprung, greift erst beim Erreichen des aktuellen Werts), **Relativ** für Endlos-Drehregler (Zweierkomplement und Vorzeichenbit), Umschalten, Befehl auslösen. Zuweisungen werden mit dem Projekt gespeichert; zugewiesene Regler und Tasten spielen keine Noten mehr, alle anderen wie bisher.
- **Mackie Control** (Einstellungen → MIDI): Eingang und Ausgang eines Pults im MCU-Modus wählen. 8 Motorfader mit Display (Spurname, Lautstärke), V-Pots für Panorama (Druck = Mitte), Rec/Solo/Mute/Select je Kanal, Bank- und Channel-Tasten, Master-Fader, Play/Stop/Record/Spulen, Cycle, Click, Jog-Rad, Pfeile (Spurwahl), Undo, Save, Automationsmodus (Read/Write/Trim/Touch/Latch) sowie Leuchten, Pegelanzeige und Taktanzeige. Berührte Fader werden nicht nachgefahren.
- **Vorlagen für Tastenkürzel** (Einstellungen → Tastenkürzel → Vorlage): AF.MIXER, Ableton Live, Pro Tools, Logic Pro (Windows-Belegung, bei Logic Cmd = Strg). Kürzel, die eine Vorlage anders vergibt, wandern; eigene Änderungen bleiben danach wie gewohnt möglich.
- **Grenzen:** Kein HUI- und kein OSC-Protokoll; Mackie Control ohne Anmelde-Handshake (Pulte im MC-Modus wie X-Touch und iCON brauchen keinen) und ohne Plug-in-/Send-Modus der V-Pots. Umschalten per CC geht von Tastern aus (127 beim Drücken, 0 beim Loslassen). MIDI-Learn-Zuweisungen sind nicht rückgängig zu machen (Entfernen über das Menü).

## Etappe 14 – Mixer & Effekte (18.11.2026)

- **Sieben neue Effekte:** Gate (mit Halten und Hysterese), De-Esser (Linkwitz-Riley-Weiche, Abhören des Zischbands), Multiband-Kompressor (3 Bänder, phasenrichtig summiert), Phaser (6 Stufen, Stereo-LFO), **Faltungshall** (synthetische Impulsantworten Zimmer/Saal/Platte/Kammer, partitionierte FFT-Faltung, Nachhallzeit bis 6 s), **Stimmgerät** (Note, Frequenz und Cent-Anzeige in der Effektkarte, Kammerton 415–466 Hz, lautlos stimmen) und **Build-up** (ein Regler „Menge“ für Hochpass mit Resonanz, Rauschen und tempo-synchrones Ping-Pong-Echo). Alle mit Presets.
- **Pegelreduktion** wird jetzt bei allen dynamischen Effekten angezeigt (Kompressor, Limiter, Gate, De-Esser, Multiband).
- **VCA-Gruppen:** Ein VCA-Fader verschiebt die Lautstärke aller zugeordneten Spuren gemeinsam (auch automatisierte), ihre eigenen Fader bleiben stehen; Stumm schaltet die Gruppe stumm. Zuordnung im Mischpult unter „Ausgang“, im Inspektor oder über das Kontextmenü des VCA-Faders („Spuren“). VCA-Fader, Stumm und Zuordnungen sind rückgängig zu machen und werden gespeichert.
- **Build-up einfügen:** Rechtsklick ins Lineal → „Build-up bis Takt N“ (2/4/8/16 Takte) oder Menü Bearbeiten → „Build-up vor nächsten Abschnitt einfügen“. Legt den Build-up-Effekt (vor dem Limiter) auf den Master und automatisiert die Menge ansteigend bis zum Drop, am Drop zurück auf 0. Ein Rückgängig-Schritt.
- **MIDI-Effekte je Spur** (Karte vor dem Arpeggiator): Transponieren (±24 HT), Akkord (Dur, Moll, Power, Oktave, Sus4, Drei- und Vierklang der Tonart), Einrasten auf die Tonart des Projekts, Anschlagkurve, Zufall und Bereich. Wirkt auf Clips und Live-Spiel, ändert die Clips nicht; Loslassen beendet immer genau die erzeugten Noten. Folgt Tonartwechseln.
- **Grenzen:** Der Faltungshall nutzt nur eingebaute, synthetische Räume (noch kein Laden eigener Impulsantworten); seine kleinste Vorverzögerung ist ein Block (~11 ms bei 48 kHz). Wird Raum oder Nachhallzeit automatisiert, rechnet er die Antwort im Hintergrund neu und blendet um. VCA-Fader selbst sind noch nicht automatisierbar. MIDI-Effekte ändern nur Noten, keine Controller.

## Etappe 13 – Aufnahme & Audio (18.11.2026)

- **Vorzähler** (Rechtsklick auf die Aufnahmetaste oder Menü Transport): 1 oder 2 Takte Metronom vor dem Start, auch wenn das Metronom aus ist; Zählzeiten und Betonung nach der Taktart an der Startposition.
- **Vorlauf:** Die Wiedergabe beginnt 1 oder 2 Takte früher, aufgenommen wird erst ab der Position (bzw. dem Punch-In). Anschläge im Vorlauf werden nicht aufgenommen.
- **Punch-In/-Out** (Taste „P“ im Transport, Alt+P): aufgenommen wird nur im Punch-Bereich – rotes Band im Lineal, per Rechtsklick ins Lineal („Punch-In hier“, „Punch-Out hier“) oder aus der Schleife. Gilt für Audio (Sample-genau) und MIDI (gehaltene Noten enden am Punch-Out). Mit Schleife entsteht je Durchgang ein Take.
- **Nachträgliche Aufnahme** („Gerade Gespieltes übernehmen“, Umschalt+R): AF.MIXER merkt sich alles, was auf der ausgewählten Spur ohne Aufnahme gespielt wird. Die letzte Phrase wird zum Clip – an ihrer Stelle im Song, wenn er lief, sonst ab dem Takt der Abspielposition im Projekttempo.
- **Comping:** Im Inspektor eines Audio-Clips mit mehreren Takes „An Abspielposition teilen“ und je Bereich den Take wählen; die Bereiche werden mit 10 ms gleicher Leistung übergeblendet. Bereiche lassen sich wieder verbinden, „Comp aufheben“ kehrt zu einem Take zurück. Rückgängig zu machen.
- **Überblendungen:** Überlappende Audio-Clips derselben Spur blenden automatisch mit gleicher Leistung über. Blenden wahlweise „weich“ (gleiche Leistung) statt gerade.
- **Clip-Werkzeuge:** Rückwärts abspielen, Normalisieren auf −1 dBFS (setzt die Clip-Lautstärke), dazu wie bisher Lautstärke, Tonhöhe und Blenden.
- **Besseres Warp:** Gewarptes Audio folgt jetzt der Tempokarte auch innerhalb eines Clips (Tempowechsel und Rampen), in einem durchgehenden WSOLA-Durchgang ohne Nahtstellen. **Warp-Marker:** Abspielposition auf einen Schlag im Audio setzen und „Warp-Marker an Abspielposition“ – die Stelle rastet auf die nächste Sechzehntel ein. Gerechnete Fassungen werden zwischengespeichert.
- Aufnahmen und MIDI-Clips rechnen Positionen über die Tempokarte; MIDI-Aufnahmen enden auf Taktgrenzen der Taktartkarte.
- **Grenzen:** Eine eigene Effektkette je Clip gibt es noch nicht (Clip-Effekte sind Umkehren, Normalisieren, Lautstärke, Tonhöhe, Blenden). Warp-Marker werden über die Abspielposition gesetzt, noch nicht in einer Wellenform gezogen. WSOLA verschmiert harte Einsätze beim Dehnen um bis zu etwa 20 ms. Comps spielt der Clip-Launcher als aktiven Take.

## Etappe 12 – Export & Austausch (18.11.2026)

- **Neuer Export-Dialog** (Projekt → Exportieren, Strg+E): Format, Auflösung, Abtastrate bzw. Bitrate, Bereich, Lautheitsziel, Stems, Titel und Interpret, Ordner und Dateiname. Die Auswahl wird für das nächste Mal gemerkt.
- **Formate:** WAV (16/24 Bit, 32 Bit Float), **AIFF** (16/24 Bit), **FLAC** (16/24 Bit, eigener Encoder ohne Fremdbibliothek, mit MD5 und Titel/Interpret), **MP3** (über den Encoder von Windows; ohne ihn über ffmpeg), **Ogg Vorbis** und **Opus** (über ffmpeg – kostenlos, nicht mitgeliefert; Pfad im Dialog einstellbar, sonst wird ffmpeg im PATH gesucht). MP3 bekommt Titel und Interpret als ID3-Tag.
- **Bereiche:** ganzer Song, Schleife oder ein Song-Abschnitt, jeweils mit Ausklang.
- **Lautheit je Plattform:** Spotify, YouTube, Tidal (−14 LUFS, −1 dBTP), Amazon Music (−14 LUFS, −2 dBTP), Deezer (−15 LUFS), Apple Music und Podcast (−16 LUFS), Rundfunk nach EBU R 128 (−23 LUFS). AF.MIXER misst, hebt oder senkt den Pegel und begrenzt Spitzen zwischen den Samples; die Statuszeile nennt danach Lautheit und True Peak der Datei.
- **Stems:** jede Spur als eigene Datei (mit ihren Effekten und Sends, wahlweise mit Master-Effekten), gleich lang wie der Mix, nicht normalisiert.
- **MIDI-Dateien:** Projekt → „MIDI-Datei importieren …“ (Strg+Umschalt+I) oder .mid ins Arrangement ziehen: neue Spuren mit passenden eigenen Instrumenten (Klavier → AF Keys, Orgel → AF Organ, Bass und Lead → AF Mono, Flächen → Supersaw, Streicher/Bläser/Gitarre/Glocken → FM-Klänge, Kanal 10 → Drum-Machine); Tempo, Tempowechsel, Taktart und Tonart werden übernommen (bei vorhandenen Clips nach Rückfrage). Projekt → „Als MIDI-Datei exportieren …“ und Clip-Menü → „Als MIDI-Datei exportieren …“: Format 1 mit Tempo (Rampen als Stufen mit exakter Dauer), Taktart, Tonart, Programm, Lautstärke und Panorama.
- Grenzen: Der MIDI-Import ist nicht rückgängig zu machen (wie „Spur hinzufügen“); Controller und Pitch-Bend aus MIDI-Dateien werden noch nicht übernommen. Opus wird immer mit 48 kHz geschrieben.

## Etappe 11 – Tempo- und Taktartspur (18.11.2026)

- **Tempospur** im Arrangement (Kopfzeile → Tempo → „Tempospur anzeigen“, Rechtsklick ins Lineal oder automatisch, sobald es Tempowechsel gibt): Tempowechsel als Sprung oder als gleitender Übergang (Rampe), per Doppelklick einfügen, Punkte ziehen (Umschalt: nur Tempo, fein; Alt: ohne Raster), Doppelklick auf einen Punkt schaltet die Rampe, Entf löscht, Rechtsklick bietet Tempi, halbes und doppeltes Tempo. Links das Tempo des gewählten Punkts zum Eintippen. Alles rückgängig zu machen.
- **Taktartwechsel** ab jedem Takt (Rechtsklick ins Lineal → „Taktart ab Takt N“): 2/4 bis 12/8; Raster, Taktnummern, Metronom, Positionsanzeige („Takt.Schlag.Teil“) und Schleifenanzeige folgen. Die Taktart in der Kopfzeile ändert jetzt den Abschnitt an der Abspielposition, ohne das Projekt neu aufzubauen, und ist rückgängig zu machen.
- **Engine mit Tempokarte:** Wiedergabe, Springen, Schleifen, Noten, Automation, Arpeggiator, Sends, Metronom, temposynchrone Effekte (Filter-LFO, Pumpen) und Plugin-Transport (VST3/CLAP: Position, Tempo, Taktart) rechnen über die Tempokarte; Rampen exakt (geschlossene Formel statt Näherung). Export, Freeze und Loop-Rendern haben die richtige Länge. Ändert sich das Tempo während der Wiedergabe, bleibt die Wiedergabe auf ihrem Schlag.
- Kopfzeile: Tempo und Taktart zeigen den Wert an der Abspielposition; Zeit- und Songlänge-Anzeige berücksichtigen Tempowechsel. Ein Tempo aus der Kopfzeile ändert bei vorhandener Tempospur den Punkt, der an der Abspielposition gilt.
- **Hinweis zu x/8-Taktarten:** Ein „Schlag“ ist jetzt immer eine Viertelnote. Ein 6/8-Takt ist damit 3 Viertel lang (bisher wurde 6/8 wie 6/4 behandelt), das Metronom klickt Achtel. Projekte in 4/4, 3/4 usw. sind nicht betroffen.
- **Grenzen dieser Etappe:** Audio-Clips mit Tempo-Anpassung folgen dem Tempo an ihrem Anfang (Tempowechsel innerhalb eines Clips dehnen ihn nicht nach – kommt mit „Besseres Stretching“ in Etappe 13). Clip-Launcher, Piano-Roll und Drum-Editor nutzen ein gleichmäßiges Raster der Anfangstaktart.
- Ältere Projekte öffnen unverändert (keine Tempo- oder Taktartwechsel).

## Etappe 10 – Abnahme & Aufräumen (in Abnahme)

- **Alte Instrumente entfernt:** Der frühere Flügel (modal) und das frühere E-Piano sind samt Presets, Schnellreglern und Tests entfernt; AF Keys ersetzt beide. Ältere Projekte werden beim Öffnen weiterhin umgestellt (Klang, Schnellregler und deren Automation bleiben erhalten).
- Projektvorlagen, Demo-Projekt und „Leeres Projekt“ legen direkt AF-Keys-Spuren an (weiterhin „Flügel“ bzw. „E-Piano“ genannt). `RenderDemo` rendert das Demo dadurch mit AF Keys.
- **Setup im Release-Build:** Jeder Release-Build von `AF.Mixer.App` (Visual Studio oder `dotnet build -c Release`) veröffentlicht AF.MIXER selbstständig (mit .NET-Laufzeit, auch der Plugin-Host), packt eine portable ZIP-Datei und baut mit Inno Setup (Pfad in `INNOSETUP_ISCC`) das Setup: Deutsch/Englisch, ohne Administratorrechte, helles oder dunkles Design wie Windows, Dateizuordnung `.afmix`. ZIP und Setup entstehen nur nach Änderungen neu.
- **Icons und Bilder:** Programm-Icon nach dem Zeichen der Titelleiste (kleine Größen pixelgenau), eigenes Icon für `.afmix`-Projektdateien, Plugin-Fenster mit demselben Icon, Setup-Bilder hell und dunkel für alle DPI-Stufen, Logo in der README; alles aus `design/brand/generate_assets.py`.
- **Projekt per Doppelklick:** AF.MIXER öffnet eine beim Start übergebene `.afmix`-Datei; ist sie unlesbar, bleibt das aktuelle Projekt offen und die Statuszeile nennt den Grund.
- **Audio-Einstellungen (Befund 3.1/3.2):** Abtastrate und Puffergröße sind wählbar, jeweils mit „Automatisch“ (wie das Gerät) und der Dauer in Millisekunden. WASAPI geteilt (Windows rechnet abweichende Raten um, kleine Puffer über den Niedriglatenz-Modus von Windows) oder **exklusiv** (genaue Rate, kleinere Puffer); ASIO mit den Raten und Puffergrößen des Treibers. Der Dialog hat zwei Spalten und Hinweise zu Umrechnung, Untergrenze von Windows und Treibervorgabe.
- **Audio-Einstellungen werden gespeichert:** Treiber, Gerät, Eingang, Abtastrate, Puffer und Modus gelten nach dem Neustart wieder (bisher begann AF.MIXER immer mit dem Windows-Standardgerät).
- **ASIO über NAudio `AsioDevice`:** Ein- und Ausgänge im Duplex-Betrieb, vom Treiber gemeldete Latenzen für die Aufnahme, Neustart der Ausgabe nach Änderungen im Treiberfenster. Einstellungen → Audio zeigt die tatsächliche Puffergröße des Geräts statt der internen Blockgröße.
- README auf den aktuellen Stand gebracht, Verlauf in diese Datei verschoben, Abnahme-Checkliste für Windows: `docs/ABNAHME-WINDOWS.md`.

## Nach Etappe 9 – eigene Instrumente und Instrument-Fenster (17.–18.11.2026)

- **Instrument-Fenster** je Spur mit Preset-Navigation, Vergleich mit dem Preset, allen Reglern und angedockter Plugin-Oberfläche. **Layout-Modus** (Symbol in der Titelleiste): Kästen frei in Lage, Breite und Höhe (Raster 20 px), Anordnung je Instrument, Reiter und Stufe gespeichert, Standard wiederherstellbar.
- **Virtuelles Keyboard:** 88 Tasten, Pitch-Bend- und Modulationsrad, Oktave, Transponierung, Anschlag, Haltepedal, Alle-Noten-aus; die Computer-Tastatur spielt mit.
- **FM-Synth neu:** 8 Operatoren mit freier Matrix, Wellenformen, Operator-Modi, Überabtastung; Filter, LFO 2/3, Modulations-Hüllkurven, Modulationsmatrix, Ausdruck, MPE; eigener Editor; Werks-Bibliothek und 193 Voices aus acht DX7-ROM-Bänken; Makros 1–4 als Schnellregler.
- **AF Mono** (Analog-Mono-Synth): neuer Klangkern, Filtercharaktere MS, Curtis, Multimode und Dual-Ladder, Hüllkurven, LFOs, Modulation, Spielweise, Stereo, X/Y-Pad mit Morph, eigene Klänge, 64 Werksklänge in sechs Kategorien.
- **AF Organ:** Tonrad-Orgel mit zwei Manualen, Pedal, Leakage, Übersprechen, Kontaktprellen, Alterung, Perkussion, Deep-Chorus, Schwellpedal und Röhrenstufe; Leslie 122/147; Vox Continental und Farfisa Compact; Pad und Morph; Editor mit Zugriegeln und Leslie-Anzeige; 48 Werksklänge in sieben Kategorien.
- **AF Keys:** Flügel, Klavier, E-Pianos (Tine, Reed), Clavinet und Cembalo mit zwei Schichten, Pad und Effekten; Flügel an Einzeltönen eines Steinway Modell B abgestimmt, Hörposition von nah bis Saal; 31 Werksklänge. Ersetzt die früheren Instrumente Flügel und E-Piano.
- Arrangement: Gruppenbusse als Ordner, Clip-Kontextmenü, Spurköpfe in der Breite ziehbar, Song-Abschnitte im Experten-Modus; Clip-Launcher-Clips in Piano-Roll und Drum-Editor bearbeiten; Stereoposition je Schlag im Drum-Editor; wählbarer Arbeitsordner mit Umzug.
- Projekt-Assistent mit Arbeitsverzeichnis; Tempo, Taktart und Tonart in der Kopfzeile.

## Etappe 9 – Plugins mit Sandbox, Beispielprojekte, Vorausberechnung, Kopfhörer-Mix (16.11.2026)

### 9a – Vorausberechnung, Kopfhörer-Mix, Beispielprojekte, Klang-Optimierung

- **Fünf Beispielprojekte** (Projekt → Beispielprojekte, und im letzten Schritt der Ersteinrichtung): *Morgenlicht* (Pop, C-Dur, Abschnitte, Sends, Ausblenden per Master-Automation), *Nachtfahrt* (Elektronisch, a-Moll, Arpeggiator, LFO auf dem Cutoff, Sidechain-Pumpen, Hochpass-Aufbau per Effekt-Automation), *Regentag* (Lo-Fi, d-Moll, E-Piano durch Band-Sättigung, Filter und Chorus), *Groove-Küche* (Funk, e-Moll, Orgel-Stabs mit Leslie, FM-Bläser, komprimierte Drums), *Spätvorstellung* (Jazz-Orgeltrio im Swing, II–V–I, Plattenhall). Harmonie und Melodien sind ausgeschrieben, Schlagzeug, Bass und Flächen spielt der Begleitmusiker. Gemastert auf etwa −14 LUFS (Lo-Fi −16, Jazz −17), Spitze ≤ −0,3 dBFS.
- **Klang-Optimierung, gemessen** mit `RenderDemo --audit` (30 Werks-Presets, 48 kHz):
  - Pegelabgleich: Die Messphrase lag vorher zwischen −28,3 und −5,3 LUFS (23 dB Unterschied, das FM-E-Piano übersteuerte), jetzt alle bei −20 LUFS ±0,2 (Supersaw-Pluck −22,5, damit seine Spitze unter −3 dBFS bleibt). Eigene DX7-Voices und Sampler bleiben unverändert. Der Begleitmusiker und die Demos sind entsprechend neu abgemischt.
  - Rechenzeit (16 Stimmen, ein Kern, Vielfaches der Echtzeit): Flügel 5 → 22–28, E-Piano 6 → 25–27, Supersaw 7–8 → 9–12, FM 7–10 → 9–13. Ursache beim Flügel und E-Piano waren denormalisierte Zahlen im Ausklang; dazu SIMD für die Teiltöne des Flügels, Tabellen-Exponential und -tanh, zwischengespeicherte Filterkoeffizienten, Bitmasken für FM-Algorithmen.
  - Knacken beim Loslassen der Orgel: +7,2/+9,8 dB → +0,1/+2,3 dB (Jazz/Rock). Gleichanteil des FM-Synths: bis 0,0017 → 0.
- **Vorausberechnung** (Einstellungen → Erweitert): ruhende Spuren werden im Hintergrund vor dem Fader berechnet und aus dem Speicher gespielt; Experte sieht „Vorausberechnet: x von y Spuren“ in der Statusleiste.
- **Kopfhörer-Mix (Cue)** auf Ausgang 3/4 oder höher: Gesamtmischung oder eigene Mischung je Spur (Inspektor, Routing), Klick optional nur im Kopfhörer.
- **LFO und Automation auf Instrument-Reglern** (z. B. Cutoff): Rechtsklick auf einen Regler der Instrument-Karte.

### 9b – Plugins

- **Sandbox:** Jede Plugin-Instanz läuft in einem eigenen Prozess (`AF.Mixer.PluginHost`). Audio, Noten und Parameter gehen über gemeinsamen Speicher; das kostet einen Audioblock Latenz, der im Latenzausgleich steckt. Stürzt ein Plugin ab oder hängt es länger als 3 s, wird nur seine Spur stumm, der Smart Doctor meldet es, und das Plugin startet mit seinem letzten Zustand neu.
- **Prüfung:** Standardordner (`%CommonProgramFiles%\VST3`, `…\CLAP`, `%LocalAppData%\Programs\Common\…`) und eigene Ordner; jede neue oder geänderte Datei wird in einem eigenen Prozess geladen („142 VST3 · 12 CLAP geprüft …“). Abstürze und Hänger beim Prüfen landen in der Liste „Probleme“, AF.MIXER läuft weiter.
- **Browser → Plugins:** Suche, Filter Effekte/Instrumente, im Experten-Modus nach Hersteller gruppiert; Doppelklick, „+“ oder Ziehen auf eine Spur bzw. in die Geräte-Kette. Instrument-Plugins auch unter „Instrument hinzufügen → Plugins“.
- **Plugin-Karte:** Hersteller und Format, Rechenlast und Latenz, großer Knopf „Editor öffnen“ (eigenes Fenster aus dem Sandbox-Prozess, wird nach vorn geholt). **Keine Reglerflut:** auf der Karte stehen nur angeheftete, automatisierte/modulierte und die zuletzt im Plugin-Fenster bewegten Parameter (höchstens 16) – mit Automation und LFO (Rechtsklick, dort auch „Anheften“/„Von der Karte lösen“). Alle übrigen Parameter über die Suche (Treffer mit „Anheften“). Angeheftete Parameter werden im Projekt gespeichert. Nicht automatisierbare Platzhalter-Parameter (z. B. JUCEs 2048 „MIDI CC“) werden ausgeblendet.
- **Diagnose:** `%LOCALAPPDATA%\AF.MIXER\diagnose.txt` (bei jedem Start neu, höchstens 1 MB) protokolliert langsame Schritte des Bild-Takts und des Projektaufbaus, Start-Zeiten jedes Plugins, langsame Anfragen an die Sandbox und das Ergebnis von „Editor öffnen“ mit Grund.
- **Neues Projekt:** Assistent mit Name, Arbeitsverzeichnis (Projektdatei, „Audio“ für Aufnahmen und eingesammeltes Audio, „Export“), Tempo, Taktart, Tonart und Vorlage; alles später unter Projekt → Projekt-Einstellungen (Strg+Umschalt+P) änderbar. Tempo, Taktart und Tonart auch direkt in der Kopfzeile.
- **Clip-Launcher:** Slots per Rechtsklick belegen (ausgewählter Clip, Clip der Spur aus dem Arrangement, Noten des Loop-Bereichs); Szenen umbenennen (F2), füllen, duplizieren, einfügen, löschen; Spaltenbreite ziehbar. Noten-Clips per Doppelklick (oder „Im Editor bearbeiten“) in Piano-Roll bzw. Drum-Editor bearbeiten; im leeren Slot legt Doppelklick einen Takt an. Änderungen klingen im laufenden Clip sofort, Rückgängig wie gewohnt.
- **Arrangement:** Gruppenbusse erscheinen als auf- und zuklappbare Ordner, ihre Spuren eingerückt darunter (Return-Busse nur im Mixer). Rechtsklick auf einen Clip öffnet sein Kontextmenü (öffnen, duplizieren, teilen, in den Launcher kopieren, löschen). Spurköpfe und Dock-Höhe sind frei ziehbar.
- **Ablagefläche** „Ziehe ein Plugin hierher …“ in der Geräte-Kette, auch für .vst3/.clap-Dateien aus dem Explorer.
- **Einstellungen → Plugins:** Ordner, „Neue Plugins prüfen“, „Alle neu prüfen“, Prüfung beim Start, Probleme.
- Zustand der Plugins wird im Projekt gespeichert; fehlende Plugins werden übersprungen und gemeldet. Spuren mit Plugins werden nicht vorausberechnet (ihr innerer Zustand ist für AF.MIXER nicht sichtbar).
- Testplugins: `tests/native` (C/C++, gegen die MIT-Header in `third_party`), gebaut von den Tests, wenn ein C-Compiler da ist.

### Weitere Anpassungen

- Lernfortschritt des Coaches gehört jetzt zum Projekt (Lernpfad und erledigte Schritte werden mit dem Projekt gespeichert).
- Browser: Die Listen aller Reiter nutzen immer die volle Breite (unabhängig vom Umbruch der Kategorien).
- Routing: Knopf „Anordnen“ verteilt alle Elemente bestmöglich auf die sichtbare Fläche (Spalten über die Breite, Spuren nach Ziel-Bus sortiert, zu lange Spalten in Unterspalten); beim Öffnen der Ansicht passiert das automatisch.
- Der Reiter „Piano-Roll“ / „Drum-Editor“ (Kopfzeile, Dock, Leiste) erscheint nur, wenn ein Noten-Clip gewählt ist; die Auswahl bleibt nach Rückgängig erhalten.
- Instrument-Plugins (VST3/CLAP) auch unter „Spur hinzufügen“, „Instrument wechseln“ (Klang-Menü der Spur) und in der Befehlssuche, nach Hersteller. Bessere Erkennung von Instrumenten (Synth, Sampler, Generator); alte Prüfergebnisse werden einmal neu geprüft. Gefundene VST2-Plugins werden gemeldet (VST2 wird nicht geladen).
- Akkord-Helfer wie im UI-Konzept: aktueller Akkord mit kleiner Klaviatur (Akkordtöne auch in der Klaviatur der Piano-Roll hervorgehoben), „Was passt als Nächstes?“ mit Wirkung, Anhören und Einsetzen, Akkordfolge, Begleitung, Melodie-Tipp; Akkordspur als Kacheln je Takt mit hervorgehobenem aktuellem Akkord. Der Helfer ist jetzt in jeder Stufe zunächst offen.

### Drum-Editor

- Bei Clips auf Drum-Spuren steht statt der Piano-Roll der **Drum-Editor** (Vollbild und Dock; der Reiter heißt dann „Drum-Editor“). Er bearbeitet immer den ganzen Clip, lange Clips werden waagerecht geblättert.
- Eine Zeile je Sound (nur benutzte, weitere über „+ Sound aus dem Kit“), mit Anhören, Stumm (gespeichert) und Solo (nur solange der Clip offen ist).
- Schritt-Raster: Klick setzt, Ziehen malt, Klick auf einen gesetzten Schritt oder Rechtsklick löscht; Schrittweite 1/8 bis 1/32 und Triolen. Tastatur: Pfeile, Eingabe, 1–4, R, Entf.
- Unter dem Raster die Werte der gewählten Zeile: Lautstärke, Wahrscheinlichkeit, Verschiebung, Wirbel (Einstieg: nur Lautstärke).
- Neu im Modell: Wahrscheinlichkeit, Wirbel und Stumm je Note, Swing je Clip – wirken gleich in Wiedergabe, Launcher und Export (Wahrscheinlichkeit fest gewürfelt aus der Position).
- Groove-Helfer (immer sichtbar): sechs Stile mit je drei eigenen Vorlagen zum Anhören und Einsetzen, „Variation in jedem 2. Takt“, „Fill im letzten Schlag“, Tipp zum Stil.

### Oberflächen-Korrekturen nach Etappe 9b

- Bildlaufleisten überall im Farbschema (schmal, hell/dunkel), auch in Listen, Menüs und Textfeldern.
- Browser: alle Reiter gleich aufgebaut wie „Loops“ (Suche, Chips, Liste, Karte), immer eine Liste statt Baum. Im Reiter Dateien sind Unterordner Listeneinträge, der erste Eintrag führt eine Ebene höher. Einträge folgen der Breite des Browsers.
- Piano-Roll zeigt beim Öffnen den im Arrangement gewählten MIDI-Clip und folgt der Auswahl, solange sie sichtbar ist.
- Mixer: Kanalzug anklicken wählt die Spur (hervorgehoben); im Vollbild-Mixer steht darunter die Geräte-Kette der gewählten Spur, des Busses oder des Masters (Höhe ziehbar, ab Stufe Standard).

## Etappen 1–8 (15.–16.11.2026)

| Etappe | Inhalt |
| --- | --- |
| 8 | Begleitmusiker, Mix-Analyse mit Vorschlägen, Smart Doctor, Coach-Lernpfade; Latenzmessung, Kopfhörer-Erkennung |
| 7 | Audiospuren, WAV-Lesen, Resampling und Time-Stretch, Audio-Eingang, Aufnahme, Loop-Bibliothek, Clip-Launcher |
| 6 | Automation, LFO, Gruppenbusse, Sidechain und Latenzausgleich; Automation- und Routing-Ansicht |
| 5 | Effekte, Sends, EDM-Werkzeuge, WAV-Export; eigener Fensterrahmen, Hauptmenü, Super-Tooltips; Arbeitsplatz nach UI-Richtung A, Einstellungen, Bedienstufen, Befehlssuche, Mix-Check, automatisches Speichern |
| 4 | Instrumente: FM (DX7-SysEx), Drum-Machine, Orgel, E-Piano, Flügel, Sampler |
| 3 | Clip-Bearbeitung, Piano-Roll, Rückgängig, MIDI-Aufnahme, Metronom |
| 2 | Arrangement- und Mixer-Ansicht, Projektdateien, ASIO |
| 1 | Fundament, Audio-Engine, Mono-Synth, WPF-Grundgerüst |
