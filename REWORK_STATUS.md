# Umbau des Kultivierungsspiels

Der aktuelle Prüfstand und die Änderungen seit diesem Bericht stehen in der [zweiten Umbauphase](REWORK_2.md).

Stand 15. Dezember 2026 auf `codex/analyze-and-optimize-game`. Der Ausgangspunkt ist mit `pre-rework` markiert. Das Projekt bleibt im bestehenden OneDrive-Ordner. Der historische Git-Verlauf wurde nicht umgeschrieben.

## Wichtiger Vorfall bei der Prüfung

Beim Beenden eines fehlgeschlagenen PlayMode-Durchlaufs am 15. Dezember um 13:22 Uhr hat ein noch aktiver Speicherdienst nach Freigabe des temporären Testpfads in Platz 1 geschrieben. Die Testszene war als Spielwelt unbrauchbar. Ich habe diese Testdatei separat aufbewahrt und den lesbaren Stand aus der Datei `valley-qa.json` von 09:40 Uhr in Platz 1 zurückkopiert. Unity konnte die Datei lesen und den Inhalt im neuen Format erneut einlesen. Sie enthält Universe, Qi Refinement IX, zehn Inventareinträge und 60 Gebäude. Eine separate Kopie heißt `valley-qa-0940-recovery.json` im lokalen Spielstandordner. Die Sicherung ist älter als der letzte Stand um 09:57 Uhr. Die jüngste Fassung konnte ich nicht wiederherstellen. Der genaue Unterschied ist unbekannt. Spielstände sind nicht im Repository enthalten.

Die Tests verwenden jetzt zusätzlich ein übergreifendes temporäres Verzeichnis. Ein alter Speicherdienst verliert beim Wechsel des Testpfads seine Schreibberechtigung. Der neue Test `LateQuitFromAnExpiredTestCannotOverwriteAnotherSlot` löst genau diesen Fall aus. Beim vollständigen erneuten Testlauf blieb die Prüfsumme der wiederhergestellten Datei unverändert. Die geladenen Datenverzeichnisse in Universe konnten alle 60 Maschinen, alle zehn Inventareinträge, die Rezeptauswahl, die Schnellleiste und die Maschinenbestände zuordnen. Alle 23 Rohrverbindungen hatten gültige Verweise. Das ist eine Leseprüfung und keine gespielte Fortsetzung.

Im regulären Spiel bleibt beim Ersetzen einer Datei der vorherige Stand mit der Endung `.previous` erhalten. Beim absichtlichen Löschen eines Spielstands wird auch diese vorherige Fassung entfernt.

## Spiel starten

Der lokale [Windows-Testbuild](Builds/PerfCheck/Cultivation.exe) wurde am 15. Dezember 2026 um 13:51 Uhr mit null Buildfehlern erstellt. Die EXE braucht die übrigen Dateien im selben Ordner. Der Build ist ein Development Player und wird nicht in Git abgelegt. Das Spiel verwendet die üblichen Speicherplätze. Für einen frischen Test bitte einen freien Platz wählen. Die Messungen in Logs/perf stammen aus einem früheren Entwicklungsbuild vor den letzten Änderungen an Speicherzugriff und Bewegung.

In Unity 6000.3.8f1 die Szene [Boot](Assets/_Project/Scenes/Boot.unity) öffnen und Play drücken. Die Hauptwelt heißt Universe. Der direkte Einstieg über Universe dient weiter zum Bearbeiten. Für den kompletten Ablauf mit Titelbildschirm, Sitzungswechsel, Pool und beiden Reichen ist Boot maßgeblich.

## Was bereits zusammen funktioniert und was fehlt

| Paket | Eingebaut und überprüfbar | Noch offen oder abweichend |
| --- | --- | --- |
| 0 | LFS für Binärquellen, Git-Bereinigung, relative Pfade, Textserialisierung, getrenntes NavMesh und Ausgangsmessung in [Logs/baseline](Logs/baseline) | Verlagerung der laufenden Arbeitskopie aus OneDrive und optionale Konvertierung alter Git-Historie |
| 1 | Bereinigung, stabile Speicherkennungen, Ordner und Pakete. [Umzugsliste](ASSET_MOVES.md) und [Konventionen](CONVENTIONS.md) | 13 eindeutige Maschinentypen nach dem Zusammenführen. Weiterhin referenzierte Testdaten und Landschaften bleiben erhalten |
| 2.1–2.3 | Neue Assemblies, typisierte Ereignisse, Zustandswechsel, Aktionsgruppen, Texteingabefokus und Gamepad | Ein Teil der bestehenden UI greift weiter direkt auf Spielsysteme zu |
| 2.4–2.7 | Additive Szenen, eine Spielerinstanz, registrierte Dienste, versionierte Speicherblöcke, wiederverwendbare Objekte und vorgeladene Darstellungsdaten | Einige statische Zugriffe, Objektsuchen und ältere Komponenten verbleiben. Der erste Weltstart übernimmt die vorhandenen Spieler-, Kamera- und UI-Objekte |
| 3 | Kollisionsmatrix, separate Interaktion und Kollision für Werkstatt und Erz, kinematische Bewegung, Stufen und bewegte Plattformen | Nicht jedes Dekorationsmodell ist einzeln geprüft |
| 4.1–4.2 | [Blender-Arbeitsdatei](ArtSource/AlchemistAtelier/AlchemistStudio.blend), neu angepasste Übergänge an Kragen, Schultern und Taille, gebundene Haarspitzen, Importvorlagen und Avatarprüfung | Bestehendes Originalmodell weiterverwendet. Keine vollständige Neutopologie, kein neuer kompletter Texturbake, keine Abnahme jedes zukünftigen Imports |
| 4.3–4.6 | Sieben Bewegungen aus der vorhandenen Bibliothek auf das Alchemisten-Rig übertragen. Fußkontaktkurven, Schrittfrequenz, Oberkörper, getrennte Haarsträhnen, vier Robenbahnen und ereignisgesteuerter PlayerAnimator | Sonderaktionen, Richtungswechsel, vollständiger Schichtenaufbau, Rigging-IK und quantitative Rutschprüfung fehlen teilweise. Bestehende Feder- und Stoffkomponenten bleiben aktiv. Kein Nachweis für durchgehend kollisionsfreie Kleidung |
| 4.7 | Humanoide Gegner und ihre vorhandenen Bewegungen bleiben nutzbar | Wolf und Schlange brauchen native Clips samt Generic-Rig. Bestehende Bewegungslogik bleibt bis zum Ersatz |
| 5.1 | 10-Hz-Fabriktakt, Fortschritt, Transport, Qi-Netz mit zwischengespeicherter Erreichbarkeit. Verbrauch wird auch bei kurzen und angebrochenen Takten nach tatsächlicher Arbeitszeit berechnet | Keine vollständige Nachberechnung entladener Fabriken. Das Netz verwendet Breitensuche |
| 5.2–5.5 | Basis-Prefab mit 13 Varianten, Bauvorschau, Abriss, Bauzustände, Maschinenanzeigen, Antriebe, Geräusche und gepoolte Effekte. Produktionsübersicht für 17 Pillen | Die Antriebe nutzen die modellierten Drehpunkte mit einem gemeinsamen Takt. Keine individuellen Animator-Controller für Maschinen |
| 6.1–6.3 | [Gestaltungsregeln](ART_DIRECTION.md), Tageslicht, HDR, Biomfarben, Reflexionsproben und [Grotte mit Blender-Pflasterung](ArtSource/Moonwell/Moonwell.blend) | Mehr als acht eigene Shader. Keine vollständige indirekte Lichtberechnung mit APV oder gebackenen Lichtproben. Bildfreigabe steht aus |
| 6.4 | 6 Werkstatt- und 16 weitere Partikelvorlagen. Treffer, Landung, Sprint, Meditation, Erz und andere Effekte über die [Effektbibliothek](Assets/_Project/Settings/VfxLibrary.asset) | Leitungen und einige nicht partikelbasierte Runen nutzen weiterhin eigene Darstellungswege. Kein vollständiger Austausch aller Spezialeffekte |
| 6.5 | [Mixer](Assets/_Project/Audio/AM_Main.mixer) mit fünf Mischungen, Gesprächsabsenkung, drei Reglern, vier Klanglandschaften, Oberflächenwechsel und höchstens acht räumlichen Produktionsschleifen innerhalb 25 m | Klangmaterial ist vorläufig. Schritte erkennen benannte Physikmaterialien und dominante Terrain-Layer. Andere Flächen nutzen den Standardschritt |
| 6.6 | Drei Bewohner teilen sich Kesseldienst, Meditation und Rundgang. Zeitplan, NavMesh-Wege, Übungshof, gemeinsamer Wind und Grasreaktion | Bewohner verwenden vorhandene Modelle und Posen. Kistentragen, neue Tiere und vollständige Routinen in allen Biomen fehlen. Während eines Dienstwechsels sind die Bewohner unterwegs |
| 6.7 | Detailstufen für 13 Maschinen und 546 Essenzen, gestaffelte Anzeigen und [Messung mit 300 Produktionsmaschinen](Logs/perf/README.md) | Das Ziel von 1.500 Batches wurde verfehlt. Flächendeckende LODs, Verdeckungsberechnung und Aufteilung der Hauptwelt in Teilszenen stehen aus |

## Technische Nachprüfung

Am 15. Dezember 2026 bestanden [221 von 221 Editor-Tests](ArtSource/Playtests/Tests-EditMode.xml) und [98 von 98 Spielmodus-Tests](ArtSource/Playtests/Tests-PlayMode.xml). Es gab keine übersprungenen Tests. Die erneute Prüfung aller fünf Spielszenen mit 4.458 Objekten fand keine fehlenden Skripte oder defekten serialisierten Objektverweise an den untersuchten Komponenten. Die Tests bestätigen keinen vollständigen manuellen Durchlauf.

Die Figurenprüfung testet unter anderem den Winkel der vorderen Säume über 75 Bildschritte in drei Geschwindigkeiten. Die Robe richtet sich an Schwerkraft und Beinbewegung aus. Beim Abrollen folgt der hintere Saum auch der Wade. Der Test misst die Ausrichtung der Knochen. Bei einem hoch angezogenen Fuß sind weiterhin Überschneidungen mit dem Stiefel möglich. Die Haarsträhnen folgen getrennten Bahnen und bekommen bei höherem Tempo eine gemeinsame Grundrichtung hinter den Schultern.

Der integrierte Videoexport hat den Editor zum Absturz gebracht. Die Arbeitsszene Universe war vor dem Export gespeichert. Die wiederhergestellte Sicherung enthielt nur den Unity-Testläufer. Eine lokale Kopie liegt unter `Library/CrashedTestBackup`. Für die Vorschau werden die Bilder jetzt einzeln gerendert und außerhalb von Unity zusammengefügt.


Eine Quelltextsuche über 194 Laufzeitdateien ohne generierte Eingabeklasse, Entwicklungswerkzeuge und Editorcode fand keine direkten Aufrufe von Resources.Load, Keyboard.current, Mouse.current oder namensbasierten Animator-Methoden SetBool, SetTrigger und Play. In 20 Dateien sind noch 39 Zeilen mit globalen Objektsuchen vorhanden. 230 Zeilen sind länger als 140 Zeichen. Unter Assets/_Project liegen 30 Shader- und Shader-Graph-Dateien einschließlich älterer Varianten. Das Ziel von höchstens acht ist offen. Die drei benannten Mixerparameter müssen über die öffentliche AudioMixer-Schnittstelle als Zeichenfolgen angesprochen werden.

[Messbericht und Vergleichsbilder](Logs/perf/README.md) dokumentieren die Windows-Lasttests. Die Kameraansicht wurde abseits des Bildschirms gerendert. Das deckt weder die echte Kameraführung noch die Bedienung und Tonwiedergabe ab. Die kumulierten Messergebnisse werden nicht als Beleg für einen manuellen Spieldurchlauf verwendet.

## Benötigte Animationen und Tonquellen

Für das neue Set fehlen eigens aufgenommene oder von Hand animierte Clips für Lotussitz mit Übergang, Alchemie, Pilleneinnahme, Erzabbau, Qi-Sprung, Durchbruch, Interaktion, Anlaufen, Anhalten und 180-Grad-Wende. Auch diagonale Varianten, Kampfreaktionen, Wolf und Schlange brauchen eine abschließende Auswahl und Anpassung. Bestehende Aktionsclips bleiben verfügbar. Es wurden keine neuen Ersatzclips für diese Lücken generiert oder Lizenzen gekauft.

Als Platzhalter zu behandeln sind die 22 Klänge in [Audio/SFX](Assets/_Project/Audio/SFX), das Titelthema, die im Spiel erzeugten Zithertöne und die zehn neuen Klangdateien in [Audio/Soundscape](Assets/_Project/Audio/Soundscape). Die neuen Klänge wurden synthetisiert. Ridge, Canopy, Shore und Hollow bilden die Umgebung ab. Kiln, Mill und Still laufen während der Produktion. StepRock, StepLeaf und StepWood ergänzen den Standardschritt. Die Quellen können in [Soundscape](Assets/_Project/Audio/Soundscape.asset) gewechselt werden. Der [Generator](ArtSource/Audio/BuildSoundscape.py) erzeugt die zehn WAV-Dateien erneut und überschreibt gleichnamige Dateien.

## Blender und Unity

[AlchemistStudio.blend](ArtSource/AlchemistAtelier/AlchemistStudio.blend) wurde in Blender 5.2 separat gespeichert. Sie öffnet mit dem Rig, dem detaillierten Modell und den neuen Stoffteilen. Die mittlere und die ferne Stufe sind als eigene Sammlungen ausgeblendet. In der Datei stecken die 4096er Farbtextur und die 2048er Normalmap. Das [Porträt](ArtSource/Playtests/Review/Portrait.png) zeigt das Licht der Blender-Szene und die Ruhepose. Der dort abgeschwächte Normalmap-Effekt betrifft diese Arbeitsdatei. Unity verwendet eigene Materialien und Beleuchtung. Die Bibliothek AlchemistFitting.blend bleibt separat erhalten.

Die [Gewichtsprüfung](ArtSource/AlchemistAtelier/FittingReview.json) fand in keinem der vier Teilmodelle einen ungebundenen Punkt. Pro Punkt liegen maximal drei positive Knochengewichte vor. Die Nahstufe enthält 51.794 Dreiecke plus 1.704 für die Ergänzungen. Das liegt über dem Ziel von 18.000–30.000. Die mittlere Stufe liegt mit 24.291 plus 1.704 innerhalb des Zielbereichs. Der Hals und die Übergänge der hellen Kragenbänder, die kantigen Schulterkappen sowie Finger und Stoffkanten brauchen bei Nahaufnahmen weitere gestalterische Arbeit.

## Ansichten aus Unity

- [Bewegungsvorschau als MP4](ArtSource/Playtests/Review/AlchemistMotion.mp4) mit je drei Sekunden Gehen, Laufen und Sprinten aus Unity. Sie zeigt die drei Clips samt Haar- und Robenbewegung vor einfarbigem Hintergrund. Die zusätzliche native Cloth-Simulation, Übergänge des Controllers, Bodenkontakt und Spielsituation sind hier ausgeblendet.
- [Früherer Vergleich in drei Bewegungsphasen](ArtSource/Playtests/Review/Locomotion.png)
- [Ausgangslicht](ArtSource/Playtests/Review/BaseLight.png), [überarbeitete Beleuchtung](ArtSource/Playtests/Review/Moonwell.png) und [zwei Ansichten der Grotte](ArtSource/Playtests/Review/Grotto.png)
- [Kessel und Übungshof](ArtSource/Playtests/Review/Workshop.png)

Die Bilder zeigen Abtastungen im Unity-Editor. Sie belegen weder das Verhalten der nativen Stoffsimulation über längere Zeit noch die Spielbarkeit einer kompletten Sitzung.

## Manuelle Abnahme

1. Im Titelbildschirm ein eigenes Testspiel starten. Nach Pause und Dialog den Mauszeiger, die Eingabe in Suchfeldern und die Rückkehr zur Steuerung prüfen.
2. Die Kamera im Stand, beim Sprint, beim Abbremsen, bei einer Kehrtwende und nach einem Sprung um den Alchemisten drehen. Dabei besonders auf Stirn, Taille, Armbeugen, getrennte Haarspitzen und die Innenseiten der Robe achten. Auf Rampen und Treppen die Füße von der Seite beobachten.
3. Am Werkstatttisch und am Übungshof einen Dienstwechsel beobachten. Eine Produktionskette bauen, kurz vom Strom trennen, wieder versorgen, speichern und neu laden. Den Abstand zu Maschinen verändern und die drei Lautstärkeregler testen.
4. Über beide Portale reisen, zurückkehren und prüfen, ob Kamera, Figuren, Inventar und Maschinen erhalten bleiben. Nach der Rückkehr zum Titel ein zweites Spiel starten.
5. Die Grotte, das Tal bei Tag und Nacht, die Seen sowie die Oberflächenklänge auf Stein und Gras auf dem Zielgerät beurteilen. Für die optische Freigabe sind insbesondere Kontrast, Stoffkontakt und Schrittgeräusche entscheidend.
