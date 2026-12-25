# Musik: selbst komponiert und berechnet

Alle sechs Stücke sind für dieses Spiel geschrieben und vollständig gerechnet (schwingende Saiten, Flötenrohr, Bogenstrich, Klangstäbe, Trommelfell und Raum als Modelle, Python mit numpy). Keine fremden Aufnahmen, keine bekannten Melodien, keine Bearbeitungen, nichts heruntergeladen. Urheber: das Projekt selbst, keine fremde Lizenz.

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

Das Programm, das die Stücke berechnet, liegt in `music/quellen/rechner/` (Python mit numpy, ffmpeg zum Schreiben der Ogg-Dateien). Es kommt nicht ins Spielpaket.
