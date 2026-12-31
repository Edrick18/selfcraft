# Musik: selbst komponiert und berechnet

Alle neun Stücke sind für dieses Spiel geschrieben und vollständig gerechnet (schwingende Saiten, Flötenrohr, Bogenstrich, Klangstäbe, Trommelfell und Raum als Modelle, Python mit numpy). Keine fremden Aufnahmen, keine bekannten Melodien, keine Bearbeitungen, nichts heruntergeladen. Urheber: das Projekt selbst, keine fremde Lizenz.

Jede Datei hat 44.100 Hz, zwei Spuren und −20 LUFS über das ganze Stück (BS.1770, beide Spuren zusammen). Wie laut sie im Spiel ist, steht allein in `Music.Level`. Der Dateiname sagt, wann das Stück gespielt wird; Titel zeigt das Spiel nicht.

Programm: `E:\selfcraft_tmp\klang\musik\rechnen.py` mit den Noten in `stuecke.py` und den Instrumenten in `instrumente.py`.

| Datei | Titel | Herkunft | Datum | Länge (s) | LUFS | Tonart | Besetzung |
|---|---|---|---|---|---|---|---|
| Morning.ogg | Erster Rauch | eigene Komposition und Berechnung | 2026-12-25 | 167,2 | −20,0 | D-dorisch | Leier, Holzflöte, Klangsteine, tiefe Streichstimme, wenige Trommelschläge |
| Noon.ogg | Lichte Stämme | eigene Komposition und Berechnung | 2026-12-25 | 133,7 | −20,0 | G-Dur | Holzstäbe hoch und tief, Leier, Flöte |
| Evening.ogg | Glut | eigene Komposition und Berechnung | 2026-12-25 | 158,4 | −20,0 | a-Moll | gezupfte Laute, tiefes Streichinstrument, Flöte, vier Trommelschläge |
| Night.ogg | Nachtwasser | eigene Komposition und Berechnung | 2026-12-25 | 158,6 | −20,0 | Fis-phrygisch | Klangsteine, Streichinstrument, tiefe Flöte, wenig Leier |
| Rain.ogg | Grauer Regen | eigene Komposition und Berechnung | 2026-12-25 | 153,7 | −20,0 | c-Moll | Leier als Tropfen, Streichmelodie, Flöte, tiefe Holzstäbe |
| Journey.ogg | Weiter Weg | eigene Komposition und Berechnung | 2026-12-25 | 149,3 | −20,0 | A-mixolydisch | Hackbrett, Laute, Flöte, Streicher, Rahmentrommel, Samenrassel |
| Cave.ogg | Tropfstein | eigene Komposition und Berechnung | 2026-12-31 | 165,0 | −20,0 | e-Moll | Klangsteine als Tropfen, tiefe Streichstimme, tiefe Flöte, wenig Leier |
| Halls.ogg | Alte Stufen | eigene Komposition und Berechnung | 2026-12-31 | 150,6 | −20,0 | d-Moll | Laute über einem schreitenden Bass (D, C, B, A), Flöte, Streicher, tiefe Holzstäbe |
| Deep.ogg | Unter dem Berg | eigene Komposition und Berechnung | 2026-12-31 | 158,7 | −20,0 | h-Moll | tiefe Streichmelodie, ferne Flöte, Klangsteine, Leier, leise Trommelschläge |

Cave, Halls und Deep (für Höhlen, für Anlagen und Keller, für die Tiefe) hat noch niemand gehört: Geprüft sind Notentext, Lautheit, Spitzen, stille Enden und Tonvorrat, alles im Bereich der ersten sechs.

Das Programm, das die Stücke berechnet, liegt in `music/quellen/rechner/` (Python mit numpy, ffmpeg zum Schreiben der Ogg-Dateien). Es kommt nicht ins Spielpaket.
