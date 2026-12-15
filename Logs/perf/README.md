# Lastmessung unter Windows

15. Dezember 2026, Unity 6000.3.8f1, Development Player, Ryzen 5 3600, GeForce RTX 3070. Jeder Durchgang verwendet eine eigene temporäre Speicherdatei. Die Zahlen beschreiben einen synthetischen Lastfall und keine gespielte Kampagne.

## Methode

`ValidationProfile` startet nur mit dem Argument `--validation-profile <Ausgabeverzeichnis>`. Es lädt Boot, Titel und Universe. Eine Kopie der Kamera rendert aus einer festen erhöhten Position in ein Bild mit 1920 × 1080 Pixeln. Die versteckte Anwendung nutzt kein VSync. Der erste Versuch mit einer versteckten Bildschirmausgabe erzeugte schwarze Bilder und wurde verworfen. Die erfolgreichen Messungen mit expliziter Kamera sind separat gespeichert. Die Messung erfasst weder das normale Fenster mit HUD noch eine GPU-Zeitreihe.

Die Kamera blickt 15 Sekunden auf den Hub und nach einer Aufwärmphase 15 Sekunden auf 150 Brecher und 150 Öfen. Hinzu kommen 150 Qi-Verteiler und 150 Rohrverbindungen. Materialien und Qi werden für den Test nachgefüllt. Alle 300 Produktionsmaschinen sind versorgt, davon verarbeiten am letzten Messpunkt 150 eine Charge. Die künstlich erzeugte Anordnung ignoriert Hindernisse und Gelände. Sie wird nicht in die Spielwelt übernommen.

Der Unity-Profiler erfasst Hauptthread, Batches, Speicher und Allokationen. Der Zeitmesser am Fabriktakt misst die Dauer von FactorySimulation.Advance inklusive der registrierten Knoten. Die Spalte Takt enthält nur Bilder mit mindestens einem Produktionsschritt. Das Verschieben der Lampen- und Effektaktualisierung in den gemeinsamen Darstellungstakt entlastet den Simulationsabschnitt. Die Kosten der Darstellung bleiben Teil der gesamten Bildzeit.

| Messung | Bildzeit Median / p95 in ms | Takt Median / p95 in ms | Batches Median |
| --- | ---: | ---: | ---: |
| [Hub vor Detailstufen](rendered/empty-hub.md) | 5,92 / 7,57 | – | 3.584 |
| [Fabrik vor Detailstufen](rendered/factory-300-machines.md) | 12,54 / 18,77 | 1,16 / 2,53 | 5.871 |
| [Hub mit Detailstufen](lod/empty-hub.md) | 5,86 / 7,14 | – | 3.457 |
| [Fabrik mit Detailstufen](lod/factory-300-machines.md) | 13,80 / 20,73 | 0,68 / 1,65 | 5.686 |
| [Hub nach Korrekturen](final/empty-hub.md) | 5,53 / 6,78 | – | 3.451 |
| [Fabrik nach Korrekturen](final/factory-300-machines.md) | 9,23 / 10,72 | 0,33 / 0,85 | 5.579 |

## Einordnung

Das Ziel von 1.500 Batches im Hub ist verfehlt. Der letzte Lauf liegt beim 95. Perzentil unter 16,67 ms pro Bild und unter 1 ms pro Taktbild. Die Ergebnisse garantieren keine durchgängigen 60 Bilder pro Sekunde. Eine weitere Messreihe unter gleichen Bedingungen mit Bewegung, vollem HUD und sichtbarem Fenster ist erforderlich. Die früheren Läufe überschnitten sich teilweise mit Arbeit im Editor, der letzte lief ohne parallele Editorarbeiten. Ein Performancegewinn pro Einzeländerung lässt sich daraus nicht ableiten.

Der zweite Durchgang ergänzt die Detailstufen und verteilt Statusanzeigen. Der letzte Durchgang blendet die Qi-Netzansicht außerhalb von Bau- und Geistersicht aus und korrigiert die Partikeltransparenz. Die Vergleichsbilder zeigen [vorher](rendered/factory-300-machines.png) und [nachher](final/factory-300-machines.png). [Der normale Hub](final/empty-hub.png) enthält die drei neuen Bewohner ohne die zusätzliche Testfabrik.

Die größten verbleibenden Baustellen sind die vielen Renderaufrufe der Weltgeometrie und der Maschinen sowie die gemessenen Speicherallokationen. Vor einer weiteren Reduktion der Sichtweite sollten die Batches nach Material, Schattenpass und Objektgruppe im Frame Debugger getrennt betrachtet werden.
