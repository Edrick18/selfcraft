# Heilmittel: Zahlen und Preise im Abgleich

Alle Zahlen sind vorläufig, von Claude gesetzt. Die Tests in `tests/Selfcraft.Tests/HealingBalanceTests.cs` halten die Maßstäbe unten fest und vergleichen die erste Tabelle mit dem Spiel.

## Gegenzahlen aus dem Spiel

- **Leben:** Grundleben 15, jede volle Nährstoffgruppe gibt 2,5 dazu, höchstens 27,5. Natürliche Heilung 1 Punkt je 30 s (0,033/s), kostet 5 Sättigung je Punkt; im Bett 1,2- bis 2-mal so schnell. Ein Heilmittel spart also Zeit: 5 Leben sind 150 s Warten.
- **Schaden:** Tiere und Monster schlagen alle 1,2 s zu: Bär 5 (4,2/s), Reh 4 (3,3/s), Wildschwein, Ziege, Schlickgänger 2,5 bis 3 (2,1 bis 2,5/s), Wolf 2,5, Klüftling 1,5. Fall: 0,8 je Block über 3,5 (zehn Blöcke 5,2). Hunger 0,3 und Kälte 0,2 je 10 s, Ertrinken 1/s.
- **Waffen:** Faust 1, Steinzeit 3 bis 4 (Keule, Speer), Schwert Kupfer 5, Bronze 6, Eisen 7,5, Stahl 9; Hieb alle 0,4 s. Ein Bär kostet mit dem Kupferschwert ohne Rüstung etwa 15 Leben (Schätzung).
- **Rüstung** (ganzer Satz, hält so viel vom Schaden ab): Kupfer 0,2, Bronze 0,32, Eisen 0,48, Stahl 0,62, höchstens 0,8. Später kommt also weniger Schaden an, die Heilmittel werden dadurch eher stärker; die Preise wachsen mit.
- **Essen:** Fleisch gebraten 280, Brot 300, Sättigung höchstens 1500. Essen ist billig gegen Zeit, deshalb zählt bei der Heilung die Zeit, nicht die Sättigung.

## Die Mittel

Leben in den ersten 10 s (eine Anwendung) und Leben/s in Dauerfolge (20 s lang ohne Pause) sind mit den echten Lebenswerten gerechnet. Aufwand: Punkte je Anwendung (Pflanze vom Feld 1; Leinen 4, Wachs und Wabe je 2, Talg 1,5, Eisenblech 8, Stahlblech 10, Glas 2, Becher Wodka 12, Kräuter 0,2). Ein Liter Wodka gibt zwei Becher Tinktur (oder Trank), der Wodka zählt je Becher also 6; Honig und Lavendel kommen je Liter, also je Becher.

| Mittel | Epoche | sofort | über Zeit | in s | Anwendung s | gesamt | 10 s | Dauer /s | Aufwand | Zutaten |
|---|---|---|---|---|---|---|---|---|---|---|
| Kräuterumschlag | Steinzeit | 2 | 3 | 20 | 2,5 | 5 | 3,1 | 1,1 | 0,5 | 4 Schafgarbe (oder 3 und 1 Lavendel) und 2 Schilfhalme geben 2 |
| Leinenverband | Kupferzeit | 3 | 3,5 | 16 | 2,3 | 6,5 | 4,7 | 1,8 | 1 | 1 Leinen gibt 4, mit dem Messer geschnitten |
| Heilkräutertee | Kupferzeit | 0 | 5 | 30 | 1,5 | 5 | 1,4 | 0,4 | 0,4 | 2 Kräuter, 1 l Wasser; wärmt um 1,5 °C |
| Kamillentee | Kupferzeit | 0 | 6 | 48 | 1,5 | 6 | 1,1 | 0,3 | 0,4 | 2 Kamille, 1 l Wasser; wärmt um 1,5 °C |
| Minztee | Kupferzeit | 0 | 5 | 16 | 1,5 | 5 | 2,7 | 0,8 | 0,4 | 2 Minze, 1 l Wasser; wärmt um 0,5 °C |
| Hustentee | Kupferzeit | 0 | 5 | 45 | 1,5 | 5 | 1,0 | 0,3 | 0,4 | 2 Thymian, Salbei, Huflattich oder Andorn, 1 l Wasser; wärmt um 3 °C |
| Wundsalbe | Bronzezeit | 2 | 6 | 30 | 3 | 8 | 3,4 | 1,0 | 3,7 | Schüssel (bleibt), Talg, Schafgarbe, Wachs |
| Honigverband | Bronzezeit | 3,5 | 4 | 15 | 2,1 | 7,5 | 5,6 | 2,3 | 3 | Leinenverband, Honigwabe |
| Kräutertinktur | Bronzezeit | 3,5 | 4 | 14 | 1,8 | 7,5 | 5,8 | 2,7 | 6,2 | 1 l Wodka und 2 Kräuter geben 2 Becher; Rausch 0,08 |
| Gewachster Verband | Eisenzeit | 4 | 5,5 | 14 | 1,9 | 9,5 | 7,2 | 2,9 | 10,5 | 2 Leinen, Wachs, Nähzeug (nutzt sich ab) |
| Heiltrank | Eisenzeit | 3,5 | 5,5 | 22 | 1,8 | 9 | 5,6 | 2,5 | 10,8 | Tinktur, 2 Waben (oder 1 l Honig), 3 Lavendel je l (je Becher); 1 l Wodka gibt 2 Becher; Rausch 0,04 |
| Verbandskasten | Mechanik | 4,5 | 6,5 | 14 | 1,8 | 11 | 8,3 | 3,4 | 11,5 | Eisenblech, 8 Gewachste Verbände; 8 Anwendungen |
| Steriler Verband | Industrie | 5 | 7,5 | 14 | 1,7 | 12,5 | 9,5 | 3,7 | 16,5 | 2 Gewachste Verbände, 1 Becher Wodka geben 2 |
| Kühlkompresse | Strom | 6,3 | 7,5 | 14 | 2,1 | 13,8 | 10,5 | 3,7 | 19,3 | 6 Schafgarbe, 2 Honigwaben, 2 Lavendel und 2 Sterile Verbände geben 2 Gelkompressen; 3 Stunden im Kühlschrank mit Strom |
| Infusion | Strom | 3,5 | 7,5 | 30 | 2,6 | 11 | 5,4 | 1,6 | 3,6 | Glas, Salz, 6 Schafgarbe, Honigwabe und Gummi geben 2; wärmt um 4 °C |
| Sprühverband | Moderne | 7 | 7,5 | 14 | 2,3 | 14,5 | 11,1 | 3,7 | 19,8 | Glas, Stahlblech, 4 Bienenwachs, 6 Sterile Verbände; 6 Anwendungen |
| Autoinjektor | Moderne | 4,5 | 5,5 | 14 | 1,5 | 10 | 7,8 | 3,8 | 19,4 | Stahlrohr, 8 Schafgarbe, 4 Sterile Verbände; 4 Anwendungen, geht durch jede Rüstung |

Konstanten: Vorratsgrenze 15 (vorher 20), Pause 0,8 s (unverändert).

## Maßstäbe (alle als Tests)

1. **Jede Epoche heilt klar mehr:** das beste Mittel je Epoche hat mindestens 1 und 10 % mehr Gesamtheilung (5, 6,5, 8, 9,5, 11, 12,5, 13,8) und schafft in 10 s mindestens 10 % mehr als das der Epoche davor. Die reine Verbandsreihe wächst um gut 1,5 je Zeit, der Sofortteil um 0,5, die Anwendung wird kürzer. **Die Moderne ist davon ausgenommen:** Unter dem Grundleben (15) bleibt nach dem Strom kein ganzer Schritt mehr. Der Sprühverband heilt nur etwas mehr als die Kompresse (14,5), sein Nutzen ist ein anderer: Er verdirbt nie, reicht für sechs Anwendungen, und sein Nebel hilft allen Mitspielern im Umkreis von 3 Blöcken zugleich.
2. **Kein Wundermittel:** keine Anwendung heilt das Grundleben (15) voll, sofort höchstens die Hälfte des Grundlebens und höchstens die Hälfte der eigenen Wirkung; der Rest braucht Zeit und gibt dem Gegner Raum. In Dauerfolge heilt keines schneller als der stärkste Gegner ohne Rüstung zuschlägt (Bär, 4,2/s; der Sterile Verband kommt auf 3,7).
3. **Vorrat und Pause:** Vorratsgrenze = Grundleben; zwei der stärksten Anwendungen (7,5 über Zeit) passen ganz hinein, drei nicht. Zwölf Anwendungen hintereinander kommen nur zu 63 bis 91 % an, wer wartet, bekommt alles. Die Pause (0,8 s) ist kürzer als jede Anwendung (kürzeste 1,5 s), bremst also ehrliches Halten der Taste nicht, und mehr als die halbe kürzeste Anwendung, damit eine selbst geschickte Nachricht nicht mehr als doppelt so schnell ist.
4. **Preise:** der Aufwand je Anwendung wächst entlang der Verbandsreihe (0,5, 1, 3, 10,5, 11,5, 16,5). Der Kasten ist je Anwendung nicht billiger als der Gewachste Verband, aus dem er besteht (11,5 gegen 10,5), und heilt mehr. Der Umschlag ist der billigste Verband. Tee, Tinktur und Trank heilen mit ihrem Zusatz etwas weniger als der beste reine Verband ihrer Zeit (Tee 5 von 6,5, Tinktur 7,5 von 8, Trank 9 von 9,5). Die Tinktur (6,2) kostet nicht mehr als der Gewachste Verband (10,5), der Trank (10,8) mehr als die Tinktur und weniger als der teuerste Verband, der Sterile (16,5). Je Lebenspunkt: Tinktur 0,83, Honigverband 0,80, Gewachster Verband 1,11, Trank 1,20, Steriler Verband 1,32.
5. **Beute:** alte Truhen geben in jeder Epoche nur einfache Mittel (Umschlag, Leinenverband, in reichen selten Honigverband und Wundsalbe), im Mittel höchstens 4 Leben je gewöhnlicher und 10 je reicher Truhe. Früher wuchs das mit der Epoche (bis 33 Leben) und ersparte die Heilkunst der Zeit.

## Was geändert wurde und warum (alt, neu)

- **Leinenverband** 3+2 in 10 s (5) → 3+3,5 in 16 s (6,5): vorher nicht besser als der Umschlag.
- **Tee** 6 in 40 s → 5 in 30 s: war stärker als der Verband seiner Zeit; er soll mit Wärme etwas schwächer sein.
- **Wundsalbe** 2+8 (10) → 2+6 (8): war so stark wie der Gewachste Verband der nächsten Zeit.
- **Honigverband** 4+4 in 20 s → 3,5+4 in 15 s, **Kräutertinktur** 4+4 in 15 s in 1,2 s → 3,5+4 in 14 s in 1,8 s: die Tinktur heilte mit 3,3/s sofort schneller als jeder Verband der Zeit.
- **Gewachster Verband** 5+5 → 4+5,5 in 14 s, **Heiltrank** 6+8 in 30 s (14) → 3,5+5,5 in 22 s (9): der Trank war stärker als der Verbandskasten der nächsten Zeit.
- **Verbandskasten** 6+6 → 4,5+6,5, **Steriler Verband** 8+8 in 20 s (16, mehr als das Grundleben, 5,3 Leben/s in Dauerfolge) → 5+7,5 in 14 s (12,5, 3,7/s).
- **Steriler Verband, Rezept:** 2 Gewachste Verbände und 1 Becher Wodka geben 2 (vorher 1 und 1): ein Liter Wodka sind 50 Malz und 200 s Destille, der Preis stieg sonst auf das Doppelte des Kastens.
- **Tinktur und Trank, Preis:** ein Liter Wodka gibt zwei Becher statt einen (Fassrezept: aus 1 l Wodka mit 2 Kräutern werden 2 l Tinktur; Honig und Lavendel bleiben je Liter, also je Becher). Aufwand Tinktur 12,4 → 6,2, Trank 19 → 12,8; die Wirkung bleibt. Danach (vom Nutzer bestellt) braucht der Trank nur noch zwei statt drei Waben je Liter: 12,8 → 10,8. Weil das Ergebnis ins Fass passen muss, fasst es vom Wodka nur noch 25 l (sonst 50), und der Honig aus dem Eimer reicht weiter nur für höchstens 10 l Tinktur.
- **Leinenverband, Rezept:** 2 Leinen für 2 → 1 Leinen und Messer für 4, wie in Vintage Story; Aufwand 4 → 1, der Honigverband darüber 6 → 3. **Umschlag, Rezept:** 3 Schafgarbe und Trockengras für 1 → 4 Schafgarbe und 2 Schilfhalme für 2; Aufwand 0,7 → 0,5.
- **Vorratsgrenze** 20 → 15; **Beute:** Gewichte und Mengen der Heilmittel in Bronze- bis Mechanik-Truhen angehoben (die Eisenzeit lag unter der Bronzezeit); später mit den neuen Beutetabellen wieder auf einfache Mittel gesenkt.

## Bewusst offen

- **Der Trank liegt mit 10,8 Punkten (1,20 je Lebenspunkt) knapp über dem Gewachsten Verband seiner Zeit** (10,5 Punkte, 1,11) und unter dem Sterilen (1,32). Gerechnet ist der Weg über die Waben. Mit gepresstem Honig (1 l je Liter, also drei Waben) kostet er 12,8, dafür bleiben drei Bienenwachs (6 Punkte) übrig. Die Tinktur ist mit 6,2 (0,83 je Lebenspunkt) doppelt so teuer wie der Honigverband (3), seit der Leinenverband weniger Leinen braucht. Der Rausch von beiden ist im Spiel nur ein Nachteil.
- **Die Aufwandspunkte** sind grobe Schätzungen (Pflanzen vom Feld, Zeit an der Destille); sie bestimmen nur die Reihenfolge der Preise, nicht die Wirkung.
- **Mischung langsamer und schneller Mittel:** Die Wirkzeit richtet sich nach der längsten Anwendung, ein Tee (30 s) streckt also auch die Heilung eines gleichzeitig angelegten Verbands.
- **Nichts davon wurde im Spiel erprobt**, nur gerechnet und in Tests geprüft.
