# Zweite Umbauphase

Stand vom 15. Dezember 2026 auf `codex/analyze-and-optimize-game`. Ausgangspunkt war `ce9deb4`. Der [erste Bericht](REWORK_STATUS.md) bleibt als historisches Protokoll erhalten.

Der [Windows-Testbuild](Builds/PerfCheck/Cultivation.exe) vom 15. Dezember 2026 um 15:49 Uhr wurde ohne Buildfehler erstellt. Er liegt lokal und wird in Git ignoriert. In der [Lastmessung](Logs/perf/README.md) mit 300 Maschinen betrug die Bildzeit im Median 8,78 ms. Die Zahl der Batches liegt mit 3.124 im Hub und 5.693 in der Fabrik über dem Ziel von 1.500.

## Spielstand und Werkstatt

Vor den Änderungen wurden die lokalen Spielstände inklusive Vorgängerversionen separat gesichert. Tests laufen gegen temporäre Dateien. Die abschließende Leseprüfung des vorhandenen Spielstands in Universe (Qi Refinement IX) fand alle 60 Maschinen, alle 23 Rohrverbindungen, zehn Inventareinträge, die Rezeptauswahl, die Schnellleiste und die gespeicherten Maschinenbestände. Die Prüfung umfasst keine manuelle Fortsetzung des Spielstands.

| Paket | Umgesetzt | Grenzen |
| --- | --- | --- |
| R-0.1 | Projekt bleibt am bisherigen Ort. | Der geplante manuelle Umzug aus OneDrive steht aus. |
| R-0.2 | EssenceTest aus der Produktionsdatenbank entfernt, Testdaten isoliert, Rezeptdatei umbenannt und IDs erhalten. | Eine begründete Ausnahme für ein verborgenes Rezept bleibt. |
| R-0.3 | Ereignisse laufen auch nach Fehlern eines Empfängers weiter. Test für fehlerhafte Empfänger und allokationsfreie Auslieferung. | Fehler bleiben im Protokoll sichtbar. |
| R-1.1 | Gemeinsamer Fabriktakt, geteilte Chargenverarbeitung und Hintergrundbetrieb bei Reisen. Lagergrenzen, laufende Chargen, Qi, Fördermengen, Nachwachsen erschöpfter Erze, Transport und Filter werden berücksichtigt. | Die Abdeckung des Qi-Netzes bleibt im Hintergrund auf dem Stand bei der Abreise. Ältere Fabriken benötigen vor dem Hintergrundbetrieb einen Besuch. Keine Produktion bei geschlossenem Spiel. Der aktive Transport und das aktive Netz haben weiterhin eigene Adapterlogik. |
| R-1.2 | Sitzungsdienst mit Schreibberechtigung, Speicherregister und getrennte Bausteine für Spieler, Werkstatt und Schnellleiste. | Der Speicherdienst enthält weiterhin konkrete Spieltypen. |
| R-1.3–1.4 | Dienste und Szenenregister ersetzen globale Objektsuchen. UI verwendet Verträge. Sonne direkt zugewiesen. | Spieler, Kamera und UI sind weiter in Universe angelegt und werden bei regulärem Start von Boot übernommen. Der direkte Editorstart hat weiterhin einen eigenen Lebenszyklus. |
| R-1.5–1.7 | Ordner nach Domäne, acht Erzeugungsschritte, gekapselte Schadensrechnung, Schlagfolge und Momentum. Gegner und Anzeigen in Teilklassen gegliedert. Private Unity-Felder in den fünf Zielkomponenten. Pool für Projektile, kurzlebige Runen und Rohrvorschauen. | Bestehende Namensräume und einige beschreibbare Eigenschaften bleiben aus Kompatibilitätsgründen. Keine vollständige Umstellung auf separate Zustandsklassen, UXML-Vorlagen oder ein einziges Portal. Weitere lange Zeilen und große Klassen bleiben. |

Aktive Maschinen teilen sich pro Takt das verfügbare Qi. Bei Knappheit erhalten die aktiven Maschinen in der Reihenfolge ihrer Registrierung zuerst Zugriff. Der Rest steht den Werkstätten in den anderen Szenen zur Verfügung. Beim Verlassen einer älteren Werkstatt werden die Informationen für die Hintergrundproduktion erstmals gespeichert. Eine unvollständige oder unbekannte Konfiguration pausiert den betroffenen Standort. Aufträge für die Werkstatt erhalten noch keine Ereignisse über im Hintergrund fertiggestellte Produkte.

Die Modellprüfung erzeugt aus 7.200 geförderten Erzen nach einer Spielstunde 3.599 fertige Pillen. Die letzte Charge ist noch in Arbeit. Die Ergebnisse stimmen bei 30, 60 und 240 Bildern pro Sekunde mit dem einzelnen Stundenaufruf überein. Dieser Test prüft das Modell. Der eigenständige Reisetest prüft einen real platzierten Brecher und die Rückkehr aus der Grotte.

## Karte, Grafik und Dateien

| Paket | Ergebnis |
| --- | --- |
| R-2.1–2.2 | [Messungen und Vergleichsbilder](Logs/perf/README.md). Elf Gehäuse mit Anschlüssen lassen sich im Editor neu backen. Zwölf der 13 Maschinen verwenden in der höchsten Detailstufe höchstens vier aktive Renderer. Der Brecher verwendet sechs, davon vier für bewegliche Teile. |
| R-2.3 | Universe bleibt der Speicherschlüssel. Fünf additive Dateien werden gemeinsam geladen und zur Laufzeit wieder mit Universe vereint. Die Dateien dienen der Bearbeitung, es gibt kein entfernungsabhängiges Entladen ganzer Regionen. 346 Gruppen blenden kleine Details aus der Ferne aus, 270 statische Renderer sind für die Bündelung markiert. Kein vollständiger Bake der Verdeckungsberechnung. |
| R-2.4 | Nebel und Umgebungslicht folgen den Biomgewichten und dem Tagesverlauf. Die Grotte behält ihre Echtzeitbeleuchtung. Keine gebackenen APV-Szenarien für Tag und Nacht. |
| R-2.5 | Fünf ungenutzte Shader entfernt. 46 eigene Materialdateien tragen jetzt das Präfix `M_`. [Acht gestalterische Familien](ART_DIRECTION.md) mit unterschiedlichen Rendertechniken. Die 25 verbleibenden eigenen Shader einschließlich Charakteren meldeten in Unity keine Shaderfehler und den Kompatibilitätscode 0 für den ersten Subshader. Die Zahl der Programme liegt über acht. |
| R-3.1 | AllSkyFree entfernt. 234 referenzierte SoStylized-Dateien und die Dokumentation mit stabilen GUIDs übernommen. Die beiden Ordner schrumpften zusammen von rund 1.605 auf 667 MB. 16 verwendete Polytope-Dateien verhindern das Entfernen dieses Pakets. |
| R-3.2 | Maschinen, Biome, Audio und VFX vereinheitlicht, Audio-Erzeuger angepasst. Cube als Essenzknoten identifiziert. Alte Projektlisten und leere Ordner entfernt. Die direkte Abhängigkeit von `GrottoTerrain.asset` auf `Grotto_P_RockClassic1.prefab` wurde in Unity nachgewiesen. Der Felsen bleibt erhalten. |

Im Editor öffnet **Tools → Cultivation → Open complete valley** die vollständige Welt mit Universe als aktiver Szene. Der Parcours wird in der Werkstattdatei neu aufgebaut. Der Titelgenerator behält Boot als erste Szene. Beim Spielen lädt die Hauptszene sie automatisch. Das Menü **Tools → Cultivation → Rebuild workshop meshes** aktualisiert die Maschinen nach Änderungen an den Quellmodellen.

Charaktermodelle, Animationen, die geschützten Animationskomponenten und die Bibliothek von Kevin Iglesias blieben unverändert. Audio ist weiterhin synthetisch. Die visuelle und akustische Abnahme im regulären Spiel steht aus.


## Technische Kontrolle

- Die Hauptdatei von Universe ist von 7,06 auf 0,79 MB geschrumpft. Die größte der fünf Zusatzdateien umfasst 1,46 MB. Die Aufteilung erhält 596 Einträge mit `uniqueId` und 1.291 Prefab-Instanzen. Der Vergleich berücksichtigt mehrfach verwendete Referenzen. Die neu hinzugekommene Komponente `UniverseLayers` organisiert das Laden.
- Unity fand in zehn Szenen und 114 Projekt-Prefabs keine fehlenden Skripte oder defekten serialisierten Verweise. Alle vier vor dem zweiten Umbau gesicherten Spielstanddateien haben nach den Tests weiterhin dieselbe SHA-256-Prüfsumme wie ihre Sicherungen.
- 26 zusätzliche Laternen und je vier Stützen an vier Pavillons besitzen eigene feste Körper. Die Durchgänge bleiben frei. Die Kameramaske und die Einstellungen für zukünftige Navigationsberechnungen berücksichtigen nun die Ebene Environment. Die bestehende Navigationskarte wurde nicht erneut gebacken. Tor und Mauer haben separate Kollisionen in der Hauptszene. Die Felsmodelle verwenden weiterhin statische, teils nicht konvexe MeshCollider. Das vereinheitlichte Kollisionsschema für alle Umgebungsmodelle bleibt offen.
- [EditMode-Protokoll](ArtSource/Playtests/Tests-EditMode.xml) und [PlayMode-Protokoll](ArtSource/Playtests/Tests-PlayMode.xml) enthalten die Tests und Laufzeiten. 245 von 245 EditMode-Tests und 101 von 101 PlayMode-Tests bestanden. Der vollständige PlayMode-Lauf erfolgte vor der Ergänzung der Pfosten und der Kameramaske. Der vollständige EditMode-Lauf schließt diese Änderungen ein. Der anschließende [PlayMode-Test für die Szenenwechsel](ArtSource/Playtests/Tests-ValleyTravel.xml) bestätigte den Weg vom Titel ins Tal, durch beide Nebenwelten und zurück zum Titel einschließlich Spieler, Kamera und UI. Die Tests laufen in Unity. Das Programm für Windows wurde separat gebaut und für die Lastmessung gestartet.
- Die Quelltextprüfung fand außerhalb des Editorordners und der generierten Eingabeklasse 235 Zeilen mit mehr als 140 Zeichen. Vier Dateien überschreiten 450 Zeilen. Teilklassen können zusammengenommen deutlich länger sein. Es gibt keine allgemeine Längensperre in CI.
- Die Menütests überwachen die Abhängigkeiten im Ordner `Presentation/UI`. Sie garantieren keine vollständige Trennung sämtlicher Darstellungsklassen. Die bisherigen Namensräume werden nicht gegen die neue Ordnerstruktur geprüft.

## Manuelle Abnahme

Für eine neue Partie einen freien Speicherplatz verwenden. Der [lokale Windows-Testbuild](Builds/PerfCheck/Cultivation.exe) benötigt die übrigen Dateien im selben Verzeichnis und verwendet beim normalen Start die regulären Spielstände.

1. Einen Brecher mit Erz und Qi versorgen. Während der Verarbeitung in die Grotte gehen und später die Ausgabemenge und das verbliebene Qi vergleichen. Dieselbe Strecke mit vollem Ausgabefach und unterbrochener Versorgung ausprobieren.
2. In der Grotte speichern, zum Titel zurückkehren, fortsetzen und ins Tal reisen. Auf Rückkehrpunkt, Inventar, Schnellleiste, Maschinen und Rohre achten. Eine alte Fabrik für den Hintergrundbetrieb zuerst einmal besuchen.
3. Vom Tor zu den Pavillons laufen und die Kamera an Pfosten und Bäumen drehen. Prüfen, ob Vegetation oder Steine beim Annähern sichtbar aufspringen und ob die Karte alle Ziele zeigt.
4. Bei Tageswechsel und in der Grotte Licht, Nebel, Flüssigkeiten und Maschinenanzeigen beurteilen. Schritte, Umgebungsgeräusche und Produktionsgeräusche mit den Lautstärkereglern prüfen.
