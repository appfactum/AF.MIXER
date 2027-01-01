# Oberfläche mit Avalonia (Zweig `avalonia`)

Versuch: dieselbe Windows-Version, gezeichnet mit Avalonia 12 statt WPF. Motor, Klang, Plugins und ViewModels sind unverändert.

## Aufbau

| Teil | Aufgabe |
| --- | --- |
| `src/AF.Mixer.Wpf` | Bildet auf Avalonia nach, was die Oberfläche von WPF erwartet: Auslöser, Zeichenbefehle, Maus und Tastatur, Ziehen und Ablegen, Dialoge, Zeilenhöhen, Beschneiden. |
| `src/AF.Mixer.App` | Die Oberfläche. Alle `.axaml`-Dateien außer `App.axaml` sind erzeugt und werden nicht von Hand geändert. |
| `tools/avalonia/convert_xaml.py` | Wandelt die WPF-XAML-Dateien von `master` um (beliebig oft): `python3 tools/avalonia/convert_xaml.py <WPF-Ordner AF.Mixer.App> src/AF.Mixer.App` |
| `tools/avalonia/drive.ps1` | Bedient das Programm mit Maus und Tastatur und hält jeden Schritt als Bild fest. |
| `.github/workflows/avalonia.yml` | Baut bei jedem Push beide Fassungen und legt die Bilder im Zweig `readme-bilder` ab. |
| `tests/AF.Mixer.App.Snapshots` | Zeichnet Fenster ohne Bildschirm in Bilddateien. |

## Bekannte Unterschiede

- Einen Stift als Mauszeiger gibt es in Avalonia nicht; dort steht das Fadenkreuz.
- Freie Ansagen an Bildschirmleser laufen über den Hilfetext des Elements.
- Der Größenrand des Fensters liegt wie bei Windows üblich unsichtbar 8 Punkte außerhalb.
- Startbildschirm und Warteanzeige sind einfache Windows-Fenster, weil Avalonia nur einen Oberflächen-Thread kennt.

## Noch nicht geprüft

Ton und Wiedergabe, Aufnahme, Fenster von VST3- und CLAP-Plugins, mehrere Bildschirme, Skalierung über 100 %, Ziehen aus
dem Explorer, Bildschirmleser und das Setup.
