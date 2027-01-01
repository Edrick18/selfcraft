# Bereiche für die Inhaltspakete

Stand: Protokoll 97. Jedes Paket hat eine Nummer n (`ContentId`, nie umnummerieren) und eine eigene Heimat. Die Bereiche rechnet `ContentPack` aus n; wer ein Paket baut, nimmt `FirstItem`, `FirstBlock` und so fort statt fester Zahlen.
Die Baulisten sind `items.md` und `mechaniken.md` in `E:\selfcraft_tmp\vergleich\` (außerhalb des Repos).

## Vergabetabelle

| n | Paket | Gegenstände | Blöcke | Kacheln | Nachrichten | Rezepte | Proben | Dateien |
|---|---|---|---|---|---|---|---|---|
| 0 | Handel (`Trade`) | 20000–20199 | 15000–15199 | `TileCount` | 248 / 0 | 10000–10199 | 5000–5099 | `Content/Trade/`, `game/content/Trade*.cs`, `en/pakete/trade.txt` |
| 1 | Reiten und Fallen (`Riding`) | 20200–20399 | 15200–15399 | `TileCount` | 248 / 1 | 10200–10399 | 5100–5199 | `Content/Riding/`, `game/content/Riding*.cs`, `en/pakete/riding.txt` |
| 2 | Tierarten (`Wildlife`) | 20400–20599 | 15400–15599 | `TileCount` | 248 / 2 | 10400–10599 | 5200–5299 | `Content/Wildlife/`, `game/content/Wildlife*.cs`, `en/pakete/wildlife.txt` |
| 3 | Werkzeuge (`Tools`) | 20600–20799 | 15600–15799 | `TileCount` | 248 / 3 | 10600–10799 | 5300–5399 | `Content/Tools/`, `game/content/Tools*.cs`, `en/pakete/tools.txt` |
| 4 | Wasser und Acker (`Water`) | 20800–20999 | 15800–15999 | `TileCount` | 248 / 4 | 10800–10999 | 5400–5499 | `Content/Water/`, `game/content/Water*.cs`, `en/pakete/water.txt` |
| 5 | Obstgarten (`Orchard`) | 21000–21199 | 16000–16199 | `TileCount` | 248 / 5 | 11000–11199 | 5500–5599 | `Content/Orchard/`, `game/content/Orchard*.cs`, `en/pakete/orchard.txt` |
| 6 | Erze, Metalle, Gestein (`Ores`) | 21200–21399 | 16200–16399 | `TileCount` | 248 / 6 | 11200–11399 | 5600–5699 | `Content/Ores/`, `game/content/Ores*.cs`, `en/pakete/ores.txt` |
| 7 | Chromleder und Chemie (`Chemistry`) | 21400–21599 | 16400–16599 | `TileCount` | 248 / 7 | 11400–11599 | 5700–5799 | `Content/Chemistry/`, `game/content/Chemistry*.cs`, `en/pakete/chemistry.txt` |
| 8 | Sprengen (`Blasting`) | 21600–21799 | 16600–16799 | `TileCount` | 248 / 8 | 11600–11799 | 5800–5899 | `Content/Blasting/`, `game/content/Blasting*.cs`, `en/pakete/blasting.txt` |
| 9 | Kleidung und Rüstung, auch Abnutzung der Kleidung (`Clothing`) | 21800–21999 | 16800–16999 | `TileCount` | 248 / 9 | 11800–11999 | 5900–5999 | `Content/Clothing/`, `game/content/Clothing*.cs`, `en/pakete/clothing.txt` |
| 10 | Wetter und Wege (`Weather`) | 22000–22199 | 17000–17199 | `TileCount` | 248 / 10 | 12000–12199 | 6000–6099 | `Content/Weather/`, `game/content/Weather*.cs`, `en/pakete/weather.txt` |
| 11 | Lager (`Chests`) | 22200–22399 | 17200–17399 | `TileCount` | 248 / 11 | 12200–12399 | 6100–6199 | `Content/Chests/`, `game/content/Chests*.cs`, `en/pakete/chests.txt` |
| 12 | Käse, Insekten, Bambus (`Forage`) | 22400–22599 | 17400–17599 | `TileCount` | 248 / 12 | 12400–12599 | 6200–6299 | `Content/Forage/`, `game/content/Forage*.cs`, `en/pakete/forage.txt` |
| 13 | Schreiben (`Writing`) | 22600–22799 | 17600–17799 | `TileCount` | 248 / 13 | 12600–12799 | 6300–6399 | `Content/Writing/`, `game/content/Writing*.cs`, `en/pakete/writing.txt` |
| 14 | Wurfwaffen und Fahrt (`Thrown`) | 22800–22999 | 17800–17999 | `TileCount` | 248 / 14 | 12800–12999 | 6400–6499 | `Content/Thrown/`, `game/content/Thrown*.cs`, `en/pakete/thrown.txt` |
| 15 | Schutz und Mehrspieler (`Protection`) | 23000–23199 | 18000–18199 | `TileCount` | 248 / 15 | 13000–13199 | 6500–6599 | `Content/Protection/`, `game/content/Protection*.cs`, `en/pakete/protection.txt` |
| 16 | Entdecken (`Explore`) | 23200–23399 | 18200–18399 | `TileCount` | 248 / 16 | 13200–13399 | 6600–6699 | `Content/Explore/`, `game/content/Explore*.cs`, `en/pakete/explore.txt` |
| 17 | **gesperrt** (früher Klassen, `Classes`) | 23400–23599 | 18400–18599 | keine | 248 / 17 | 13400–13599 | 6700–6799 | `Content/Classes/` (leere Hülle) |
| 18 | Welt und Modi (`Modes`) | 23600–23799 | 18600–18799 | `TileCount` | 248 / 18 | 13600–13799 | 6800–6899 | `Content/Modes/`, `game/content/Modes*.cs`, `en/pakete/modes.txt` |
| 19 | Werkzeugköpfe (`Heads`) | 23800–23999 | 18800–18999 (ungenutzt) | keine | 248 / 19 | 13800–13999 | 6900–6999 | `Content/Heads/`, `en/pakete/heads.txt` |
| 20 | Bauen und Deko (`Deco`) | 24000–24199 | 19000–19199 | `TileCount` | 248 / 20 | 14000–14199 | 7000–7099 | `Content/Deco/`, `en/pakete/deco.txt` |
| 21 | Mauerwerk (`Masonry`) | keine (dort liegt der Kern) | 19200–19399 | `TileCount` | 248 / 21 | 16000–16199 | 7100–7199 | `Content/Masonry/`, `en/pakete/masonry.txt` |
| 22 | Holz- und Naturzier (`Joinery`) | keine (dort liegt der Kern) | 19400–19599 | `TileCount` | 248 / 22 | 16200–16399 | 7200–7299 | `Content/Joinery/`, `en/pakete/joinery.txt` |
| 23 | Pflanzen und Funde (`Flora`) | keine | 19600–19799 | `TileCount` | 248 / 23 | 16400–16599 | 7300–7399 | `Content/Flora/`, `en/pakete/flora.txt` |
| 24 | Holzbau und Wandschmuck (`Timberwork`) | keine | 19800–19999 | `TileCount` | 248 / 24 | 16600–16799 | 7400–7499 | `Content/Timberwork/`, `en/pakete/timberwork.txt` |

Zahlen der Aufzählungen, falls ein Paket neue Werte braucht (immer mit ausdrücklicher Zahl eintragen):

| n | Paket | EntityKind | ContainerKind | ToolKind | Sound |
|---|---|---|---|---|---|
| 0 | `Trade` | 50–59 | 199–201 | 60–63 | 1000–1019 |
| 1 | `Riding` | 60–69 | 202–204 | 64–67 | 1020–1039 |
| 2 | `Wildlife` | 70–79 | 205–207 | 68–71 | 1040–1059 |
| 3 | `Tools` | 80–89 | 208–210 | 72–75 | 1060–1079 |
| 4 | `Water` | 90–99 | 211–213 | 76–79 | 1080–1099 |
| 5 | `Orchard` | 100–109 | 214–216 | 80–83 | 1100–1119 |
| 6 | `Ores` | 110–119 | 217–219 | 84–87 | 1120–1139 |
| 7 | `Chemistry` | 120–129 | 220–222 | 88–91 | 1140–1159 |
| 8 | `Blasting` | 130–139 | 223–225 | 92–95 | 1160–1179 |
| 9 | `Clothing` | 140–149 | 226–228 | 96–99 | 1180–1199 |
| 10 | `Weather` | 150–159 | 229–231 | 100–103 | 1200–1219 |
| 11 | `Chests` | 160–169 | 232–234 | 104–107 | 1220–1239 |
| 12 | `Forage` | 170–179 | 235–237 | 108–111 | 1240–1259 |
| 13 | `Writing` | 180–189 | 238–240 | 112–115 | 1260–1279 |
| 14 | `Thrown` | 190–199 | 241–243 | 116–119 | 1280–1299 |
| 15 | `Protection` | 200–209 | 244–246 | 120–123 | 1300–1319 |
| 16 | `Explore` | 210–219 | 247–249 | 124–127 | 1320–1339 |
| 17 | `Classes` (gesperrt) | 220–229 | 250–252 | 128–131 | 1340–1359 |
| 18 | `Modes` | 230–239 | 253–255 | 132–135 | 1360–1379 |

## Inhalt je Paket

| Paket | Inhalt | Bauliste |
|---|---|---|
| `Trade` | Handel: Händler, Münzen, Auktionshaus, Schatzkarten | mechaniken A, items 14.1 |
| `Riding` | Reiten und Fallen | mechaniken B, items 7.1–7.9 |
| `Wildlife` | Tierarten: Fuchs, Waschbär, Hyäne, Gazelle, Wapiti | mechaniken L |
| `Tools` | Werkzeuge: Schere, Schraubenschlüssel, Schleifstein, Brecheisen, Wurmgrunzstock | items 1.2–1.4, 1.8; mechaniken 1.22 |
| `Water` | Wasser und Acker: Wasser versetzen, Gießkanne, Wild frisst die Felder | mechaniken C, items 1.1 |
| `Orchard` | Obstgarten: Obstbäume, Stecklinge, Veredeln, Oliven | mechaniken D, items 5.1, 5.2, 6.1 |
| `Ores` | Erze, Metalle, Gestein: Silber, Legierungen, Meteoreisen, Schamotte, Nahsuche | mechaniken G, items 8.1, 8.4–8.7, 8.11–8.13, 8.16–8.21 |
| `Chemistry` | Chromleder und Chemie: Schwefelsäure, robustes Leder, Borax, Alaun, Häute salzen | items 8.2, 8.3, 8.14, 8.15; mechaniken 2.9 |
| `Blasting` | Sprengen: Sprengpulver und Bomben | items 2.1, 2.2; mechaniken 1.11 |
| `Clothing` | Kleidung und Rüstung, auch Abnutzung der Kleidung | items 3.1, 3.2, 4.1–4.4; mechaniken 2.4 |
| `Weather` | Wetter und Wege: Nässe, Schneeschichten, Schneeschaufel, Wege | mechaniken E, items 1.9 |
| `Chests` | Lager: große Truhe, Kiste, Krug, Formenständer | items 9.1–9.4 |
| `Forage` | Käse, Insekten, Bambus | items 5.3–5.6 |
| `Writing` | Schreiben: Sieb, Pergament, Tinte, Buch, Wegweiser | items 1.5, 8.8–8.10, 14.2; mechaniken 1.20 |
| `Thrown` | Wurfwaffen und Fahrt: Schleuder, Bienengranate, Schneeball, Strohpuppe, Steinanker, Webleinen | items 2.3–2.5, 12.2, 12.3, 14.3; mechaniken 1.18 |
| `Protection` | Schutz und Mehrspieler: Verstärken, Schloss, Land, Verwaltung | mechaniken H, items 1.6, 1.7 |
| `Explore` | Entdecken: unterirdische Anlagen, Translokatoren, Gleiter, Beutekrüge | mechaniken I, items 12.1 |
| `Classes` | leer, gesperrt (siehe unten) | keine |
| `Modes` | Welt und Modi: Kreativ, Zuschauen, Welteinstellungen, Lava, Blitzableiter | mechaniken K, items 13.1 |
| `Heads` | Werkzeugköpfe aus Gussform und Amboss, im Raster mit Stock zum Werkzeug | keine |

**Rezepte des Kerns:** 4100–4199 sind die Angleichungen an Vintage Story (bisher bis 4117 und 4120–4159 für Treppen und Halbblöcke aus dem Baustoff, `ShapeItems.FirstDirectRecipe`; 4160–4165 Teig je Getreide, 4170–4175 Brot in Scheiben schneiden). Rezept 9003: Eisenamboss mit Holzasche statt Pottasche.

**Gegenstände des Kerns oberhalb der Pakete:** 24300–24399 gehören den Essensfunden (`Items/FareItems.cs`): 24300 Pökelgeflügel, 24301–24303 Raubtierfleisch (roh, gebraten, gepökelt), 24304 eingelegte Sojabohnen. 24305–24335 Mehl, Teig und Brot je Getreide (`Items/Breads.cs`). 24336–24337 Krüge mit Saft und Gegorenem. 24338 ausgelassenes Fett.

**Teil Öfen (Wismutbronze, Ambosse, Gussformen, Bienenkorbofen):** Kern-Gegenstände 24500–24564 (Werkstoffe und Werkzeugköpfe aus Wismutbronze; 24598 nur als Schmiederezeptnummer) und 2764, Kern-Rezepte 14300–14370, Metall 22, Rüstungsstoff 12, Formarten 14–17. In `Ores`: Gegenstände 21248, 21262–21265 (Ambosshälften aus Meteoreisen und Stahl), 21300–21305 (Stielhammerköpfe), 21312–21354 und 21363–21367 (Wismutbronze), 21355–21362 (Ziegel des Bienenkorbofens), 21368–21375 (Gussformen); Blöcke 16350–16365 (Ambosse), 16370–16385 (Ofentür), 16386–16387 (offene Ofenklappe, kalt und glühend), 16390–16396 (Ziegelmauern); Rezepte 11270–11310, 11320–11323, 11330–11333, 11340–11349; Behälterart 217 (Bienenkorbofen). In `Protection`: 23005 und 23014, in `Tools`: 20604 und 20614 (Wismutbronze). Alle anderen Nummern sind unverändert, das Netzprotokoll bleibt 114.

**Kern im Paketbereich:** Die Blöcke 18100–18109 sind das kleine Wasserrad im Bau (`Rotors.SmallStages`); Paket Schutz liefert sie nur, weil die Nummern in seinem Bereich liegen. 18110–18117 sind der Radleuchter mit ein bis acht Kerzen (`Lamps.ChandelierLitFrom`).

## Gesperrt

**Kern im Bereich von Paket 17:** Die Blöcke 18400–18417 sind die Windrotoren mit mehr Segelsätzen (`BlockIds.SailFirst`, Holz 3–5, Eisen 5–10); die leere `ClassesPack` liefert sie nur, weil die Nummern in ihrem Bereich liegen.

**Paket 17 (`Classes`)** hielt die Figurenklassen (Protokoll 106 bis 110). Sie sind ausgebaut (Protokoll 111), weil der Nutzer keine Klassen will. Nummer und Bereiche oben werden **nicht neu vergeben**: Die Gegenstände 23400 (Wächterklinge) und 23401 (Wächterschild) und die Rezepte 13400–13405 können in alten Spielständen oder Programmen stehen. Beim Laden fallen die beiden Gegenstände weg, die gespeicherte Klasse wird nicht gelesen. Die leere `ClassesPack` bleibt, weil die Paketliste nach `ContentId` zählt.

## Die Bereiche

- **Holzsorten:** Möbel in den elf Hölzern neben Eiche liegen in 30000–32767 (`World/WoodVariants.cs`, vergeben bis 30978). Jede Familie hat dort einen festen Anfang und je Holz so viele Kennungen wie Zustände; die Anfänge ändern sich nie. Deren Rezepte: 30000–30649 (`Items/Recipes.Woods.cs`). Dieselben Möbel aus alten und uralten Brettern stehen in 40800–40967, der Holzweg daraus in 40968–40969.
- **Ruinen-Zierat:** Blöcke 34000–35999 (`World/Clutter.cs`), je Stück acht Kennungen (morsch und wiederhergestellt, je vier Richtungen); vergeben bis 34959. Über 32768: Er zählt deshalb weder auf der Karte noch im Fernland (dort trägt das oberste Bit etwas anderes).
- **Weitere Baustoffe (Stein, Erde, Holz):** Blöcke 40000–41999 (`World/MoreBlocks.cs`, `BlockIds.MoreFrom`): Schieferton, Schlackegestein, Sand und Kies je Gestein, Quader und polierte Steine, Fliesen, Kristalle, alte und verbrannte Bretter, geschnitzte Säulen, ab 40800 Türen, Leitern und Regale aus alten Brettern (frei ab 40970). Gegenstände 25000–25299 (vergeben bis 25009), Rezepte 40000–40999.
- **Bretterdächer, Keramik, Laternen, Roste:** Blöcke 46000–47999: 46000–46511 zweiter Dachbereich (`BlockIds.Roofs2From`, Platz für 32 Arten, 13 belegt), 46512–46719 farbige Keramik (`World/Clays.cs`), 46720–47025 Laternen (`World/Lanterns.cs`), 47026–47028 Schamotteroste (`World/Gratings.cs`), 47040–47351 kleine Laternen (13 Metalle mal vier Futter, `Lanterns.SmallFirst`), ab 47352 frei (47029–47039 ungenutzt). Gegenstände 25900–26199 und Behälter 122–129 vorgemerkt, noch unbenutzt; Rezepte 43000–43999, belegt bis 43128 und 43130–43233 (kleine Laternen). Kleines Geschirr trägt seine Farbe am Stapel (`ItemStack.Hue`).
- **Paket `Furnish` (25, Einrichtung und Metall):** Blöcke 42000–43999 (`Content/Furnish/FurnishIds.cs`: 42000 Stirnrad, 42010 großer Futtertrog, 42020 beschriftete Truhe, 42030 Gold- und Eulentruhe, 42050 Schneiderpuppen, 42070 Gomoku, 42080 Metalltafeln, 42140 Eisentür mit Fenster, 42160 Messing-Fackelhalter, 42200 Schrotthaufen, ab 42300 Gemälde und Wandteppiche mit fester Nummer je Bild in `Hangings.cs`), Gegenstände 25300–25599, Rezepte 41000–41999, Behälterarten 78–85 (vergeben bis 81), Proben 8500–8599.
- **Wandschmuck und Spuren:** Blöcke 48000–49599 (`World/CarvedLogs.cs`: 48000–48575 geschnitzte Stämme, 16 Muster Platz je Holz mal drei Achsen, davon 10 belegt; ab 48576 frei), Gegenstände 26900–27099 (`Items/OverlayItems.cs`, vergeben bis 26929), Rezepte 45000–45499 (vergeben bis 45029), Proben 9000–9099. Keine Behälterart. Die Auflagen selbst sind keine Blöcke: Sie stehen je Chunk neben den Blöcken (`World/Overlays.cs`, `Chunk.SetOverlay`), gespeichert als Bildnummer. Neue Bilder deshalb nur hinten anhängen. Alles gehört zum Paket `Timberwork` (`TimberworkPack.Walls.cs`, Nachrichten 0–3).
- **Natur:** Blöcke 44000–45999 (`World/Nature.cs`): 44000–44199 steht im Wasser und zählt über `Waterlife.Is` zur Wasserwelt, ab 44200 steht an Land, 44300–44313 verzweigtes Laub je Baumart. Gegenstände 25600–25899 und Rezepte 42000–42999 (`Items/NatureItems.cs`), Behälterart 66–69 (ungenutzt), Proben 8600–8699. Alles gehört zum Paket `Flora` (`Content/Flora/FloraPack.Nature.cs`); die Kacheln liegen hinter den Baublöcken (`BlockRegistry.TileNature0`).
- **Garderobe:** Gegenstände 26200–26899 (`Content/Clothing/Wardrobe.cs`: Stücke ab 26200 in der Reihenfolge der Tabelle, Anstecker aus Faltern ab 26400 plus Art), Rezepte 44000–44999 (ab 44500 die Falter-Anstecker), Proben 8900–8999. Keine Blöcke, keine Behälterart. Die Farbe eines Leinenkleids steht in `ItemStack.Hue`. 38800–39999 sind Aussehen-Kennungen: So meldet der Server ein gefärbtes getragenes Stück an die Mitspieler (`Wardrobe.LookOf`); dort liegt weder ein Gegenstand noch ein Block. Gehört zum Paket `Clothing`.
- **Paket `Homeware` (26, Textilien, Schilde und Einrichtung):** Blöcke 52000–54999 (`Content/Homeware/HomeIds.cs`: 52000 weitere Wandteppiche, 52400 Bildteppiche, 52600 Rautenteppiche, 52620 Läufer, 52650 Vorhänge, 52750 Sitzkissen, 52770 Polsterhocker, 52800 Geländer, 53100 Fensterläden, 53500 Blumenkästen), Gegenstände 27300–27599 (Satteldecken, 27320 Schilde, 27450 Trageseile), Rezepte 46000–46999, Proben ab 9200. Über 32768: Sie zählen nicht auf der Karte und im Fernland. Blumenkästen sind Behälter der Art `Planter`; die Behälterarten 243–245 sind reserviert und frei. Trageseile sind keine Blöcke, sie stehen im Spielstand des Pakets (`Ropes.cs`).
- **Paket `Garden` (29, Baustoffe und Garten):** Blöcke 59000–60999 (`Content/Garden/GardenIds.cs`: 59000 dritter Formenbereich für Treppen und Halbblöcke aus Beton und Asphalt, Platz für 32 Stoffe, 23 belegt, `Shapes.Third`; 59512 Beton glatt, mit Schalungsfugen, frisch, 59545 Schalung, 59568 Asphalt, 59600 Glas- und Schiebetüren, 59700 Jalousien, 59760 Hecken, 59820 Rankgitter, 60060 Pergola, 60240 Brunnen, 60250 Regentonne, 60260 Rinnen und Fallrohre, 60290 Möbel, 60330 Sonnenschirme, 60380 Grill, 60390 Briefkästen, ab 60430 frei), Gegenstände 28200–28399 (Rohmehl, Klinker, Zement, Straßenfarbe, 28220 Jungpflanzen), Rezepte 49000–49999 (ab 49800 Treppen und Halbblöcke, `ShapeItems.FirstRecipe3`), Behälter 205–208 (Grill, Briefkasten, Regentonne, Brunnen; 209 und 210 frei), Proben ab 9700. Vollblöcke, Treppen und Halbblöcke zählen auf der Karte und im Fernland. Straßenmarkierungen sind Auflagen (`OverlayGroup.Road`).
- **Paket `Epochs` (30, späte Epochen: Gummiband, Induktionsherd, Akkugeräte, drei Rüstungen, moderne Kleidung):** Blöcke 61000–61499 (`Content/Epochs/EpochIds.cs`: 61000 Gummiförderband mit Rolle und Schrägen, 61020 Induktionsherd), Gegenstände 28400–28799 (28400 Werkstoffe, 28430 Akkugeräte, 28450 Rüstungsteile, ab 28600 Kleidung), Rezepte 50000–50999, Behälterarten 211–216 (reserviert, keine vergeben), Proben 9800–9899. `ArmorForm` und `ArmorStuff` 30–39 gehören ebenfalls dazu (vergeben 30–32). Die Blöcke liegen über 32768 und zählen nicht auf der Karte und im Fernland. Kacheln stehen am Ende des Atlas (`BlockRegistry.TileEpoch0`).
- **Zweite Ausführungen (0.40, Gruppe am Paket `Epochs`):** Blöcke 51500–51699 (`Content/Late/LateIds.cs`: 51500 Massagebett, 51516 Schlafkapsel, 51548 Luftmatratze, 51556 Biwakzelt, 51564 Pilzleuchte, 51565 Leuchtfarbe, 51572 Gedeck, 51576 Pokal, 51577 Kerzenleuchter, 51579 Vase; vergeben bis 51579), Gegenstände 29880–29939 (vergeben bis 29916, dazwischen 29912 und 29913 frei), Rezepte 54600–54799, Proben 11050–11099. `ArmorForm.Diving`/`Titan`, `ArmorStuff.DiveRubber`/`Titanium`, `BoatKind` 8 und 9 und der Klang 1180 gehören dazu, ebenso `ModernGroup.Late` (63). Behälterarten keine.
- **Paket `Steel` (33, Puddelofen, Konverter, Supraleiterkabel):** Blöcke 51300–51499 (`Content/Steel/SteelIds.cs`: 51300 Supraleiterkabel, sechs Seiten; 51310 Feuerung, 51318 Herd, 51326 Fuchs des Puddelofens, je vier Richtungen, +4 brennt; 51340 Lagerbock, 51350 Konverter, 51370 Kokille; ab 51378 frei; der Bereich liegt in der Lücke des Zierats), Gegenstände 29750–29799 (Rührhaken, Gießpfanne leer und voll; vergeben bis 29752; aus dem ungenutzten Rest der Friedhöfe), Rezepte 54400–54499 (vergeben bis 54408), Behälterarten 237–239, Klänge 1120–1123, Proben 11000–11049 (`game/Probe.Steel.cs`). Kacheln am Ende des Atlas (`BlockRegistry.TileSteel0`). Im Spielstand des Pakets stehen außerdem die laufenden Aufträge des Fertigers an Maschinen (`Server/GameServer.Cells.Machines.cs`).
- **Bauwerkzeuge und Schadensprotokoll (Gruppe am Paket `Modes`):** Gegenstände 23700–23749 (`Content/Modes/BuildTools/PoleItems.cs`: 23700 Fluchtstab; vergeben bis 23700), Rezepte 13700–13749 (ungenutzt), Nachrichten 5–9 des Pakets (`BuildMessages.cs`), Proben 11350–11399 (`BauLook`, `BauFenster` in `game/content/Probe.Modes.Build.cs`). Keine Blöcke. Der Ordner heißt `BuildTools`, weil `.gitignore` jedes `build/` ausnimmt. Vorlagen (`.scbau`) liegen beim Spieler unter `user://templates`.
- **Friedhof und alte Orte:** Blöcke 49200–49599 (`World/Graves.cs`: Grabsteine, Steinkreuze, Grabplatten, Steinbänke, Zaunpfeiler und Friedhofszaun je Gestein bis 49460, ab 49464 Holz- und Eisenkreuz, Kranz, Grablicht, Urne, vergeben bis 49478; in den Lücken 49461–49463 und ab 49479 frei), Gegenstände 29700–29799 (nicht gebraucht), Rezepte 53700–53799 (vergeben bis 53786), Proben 10400–10499 (`game/Probe.Sites.cs`). Alles hängt am Paket `Masonry` (`MasonryPack.Graves.cs`). Keine Behälterart, keine Kachel. Die Blöcke liegen über 32767 und zählen deshalb nicht auf der Karte und im Fernland. Die großen Orte plant `Gen/StructureSites.cs`.
- **Wiese:** Blöcke 55000–56999 (`World/Meadow.cs`): 55000–55018 Kräuter, 55040/55070 Kräuterbündel frisch und getrocknet, 55100–55107 Waldboden, 55200 Butterfass, 55300–55311 Aufzug (Schiene, Rufschalter, Winde, je vier Richtungen). Gegenstände 27600–27899 (`Items/MeadowItems.cs`, vergeben bis 27640), Rezepte 47000–47499, Behälterart 246 (247–249 frei), Klänge 1060/1061, Proben 9300–9399. Alles gehört zum Paket `Flora` (`Content/Flora/FloraPack.Meadow.cs`, Nachrichten 0–2 für den Aufzug); die Kacheln beginnen bei `BlockRegistry.TileMeadow0`.
- **Metall:** Blöcke 61500–61999 (`World/Metalwork.cs`): 61500 kleiner, 61504 großer Blasebalg, je vier Richtungen. Gegenstände 28800–29099 (`Items/MetalItems.cs`): 28800 Rüstung aus Schwarzbronze, 28850 Meteoreisen, 28890 Silber, 28910 Gold, 28930 Kettenringe, 28934 Plättchen, 28940 Schilde, 28955 Sägeblätter, 28960 Sägen, 28970 Metallbruch (21 Metalle), 29000 geschneidertes Polster (Farbe in `ItemStack.Hue`, 11 = Rosa). Rezepte 51000–51999 (ab 51200 Metallbruch), Behälterart 247 (248/249 frei), `ArmorStuff` 20–29 (vergeben bis 24), Proben 9900–9999. Texte, Stapel und Lexikon hängen am Paket `Ores` (`Content/Ores/OresPack.Metal.cs`).
- **Gegenstände:** Die zweite Reihe liegt in 20000–29999 (`ItemIds.SecondRowFrom`). Die erste (1000–3999) ist fast voll und bleibt, wie sie ist. Unter 32768, weil manche Stellen Kennungen in Bits packen. `Ores` nutzt für die Werkzeugteile seiner neuen Metalle und für Obsidian den vorgesehenen Materialbereich 1451–1620 (außerhalb seines Paketbereichs).
- **In `Ores` seit dem Abgleich mit Vintage Story (Ton und Metall):** Gegenstände 21226/21227 (Zink- und Wismutbarren), 21260/21261 (Unter- und Oberteil des Eisenambosses), 21270–21278 (Klumpen von Zinkblende, Wismutglanz und Chromit: arm, reich, ergiebig); Blöcke 16300–16323 (`GradedOres`: acht Erze zu je arm, reich, ergiebig; 16313/16314 bleiben leer). Rezeptnummern 2727–2735 (Klumpen zerschlagen, Bereich der Gruppe „Erze“). Dazu Gegenstände 21280–21299 (`OreIds.MineralLump0`: Klumpen von Quarz mit Silber, silberhaltigem Bleiglanz, Nickel-, Ilmenit- und Rhodochrositerz je arm bis ergiebig; 21286/21287 bleiben leer) mit den Rezeptnummern 11250–11269. Zementationsofen: Blöcke 16340–16343 (Steinsarg, glühender Steinsarg, Deckel, Feuerziegelrost), Rezeptnummern 11210–11218, Behälterart 64 (`ContainerKind.Coffin`).
- **Blöcke:** 15000–19999 (`BlockIds.ContentFrom`), hinter den Zäunen. Karte und Fernland packen ein Bit neben die Kennung, deshalb auch hier unter 32768.
- **Blöcke des Grundspiels zwischen Zäunen (bis 14899) und Paketen:** 14900–14911 sind Truhe, Annahmetruhe, Ausgabetruhe und Futtertrog in den drei weiteren Richtungen (`MachineFacings.StorageFirst`). 14912–14916: die Öllampe aus Ton an der Wand (vier Richtungen) und unter der Decke (`Lamps.OilWall`).
- **Kacheln:** ohne feste Nummern. Ein Paket nennt `TileCount`, `FirstTile` vergibt der Start hinter dem Ruinen-Zierat (der hinter den Trümmern liegt). Kachelnummern stehen in keinem Spielstand und gehen nicht über das Netz, also kostet ein leeres Paket nichts und zwei Pakete können sich nicht überschneiden.
- **Nachrichten:** alle über `MessageType.Content` (248): Paketbyte, Unterart (0–255, je Paket ab 0), Inhalt. Ein Paket leitet von `ContentMsg` ab und liest in `ContentPack.ReadMessage`; `MessageType`, `Protocol.Read` und die Protokollversion bleiben unberührt.
- **Rezepte:** 10000–13999; über das Netz gehen sie als zwei Byte.
- **Proben:** Nummern der Probelauf-Fotos („5000_…“). Schritte meldet das Paket in `<Name>Steps` an.
- **Behobene Mängel (0.35):** keine neuen Kennungen, nur Proben 9400–9499 (`game/Probe.Mend.cs`: `MendWoods`, `MendMounts`, `MendHot`, `MendTrain`, `MendPick`, `MendGlacier`).
- **Weiterer Zierat (Gebeine, Strandgut, Technik, Hausrat, Händlerauslagen):** Blöcke 50000–50999 (`World/Clutter.Finds.cs`, `BlockIds.ClutterMoreFrom`), Fortsetzung des Ruinen-Zierats ab dem 121. Stück, ebenfalls je Stück acht Kennungen; voll vergeben. Kacheln `TileFinds0` (45, `TextureAtlas.ClutterFinds.cs`). Reserviert, aber noch frei: Gegenstände 27100–27299, Rezepte 45500–45999, Behälterart 240–242. Proben 9100–9199 (`FindsShow`, `FindsItems`, `FindsPlaces`).
- **Unter Tage (0.38):** Blöcke 49600–49999 (`World/Clutter.Depths.cs`, `BlockIds.ClutterDepthFrom`), dritter Bereich des Ruinen-Zierats für Bergwerk, Katakomben, Keller und Händlerlager, je Stück acht Kennungen; vergeben bis 49743 (18 Stücke). Reserviert, aber noch frei: Rezepte 53800–53899. Neue Anlagen: `Content/Explore/TerrainGenerator.Works*.cs`; ihre Raumarten (`SiteRoomKind`) und Fassungen der Händlerlager (`CampBuilds.Looks`) stehen in keinem Spielstand. Musikstücke `Tune.Cave`, `Halls`, `Deep` hinten angefügt. Proben 10500–10599 (`DepthsSites`, `DepthsMusic`, `DepthsCamps`).
- **Paket `Handcraft` (27, Bauen und Handwerk):** Blöcke 62500–64999 (`Content/Handcraft/HandIds.cs`: 62600 gemeißelte Fassungen, Platz für 520, 63120 Ziegelverbände, 63224 Handmühlen, 63504 Fenstertüren, 63712 Fensterfalltüren, 63920 Schrankteile; frei 62500–62599, 63280–63503 und ab 64960), Gegenstände 29300–29499 (29300 freie Stützbalken, 29320/29340 Schranktüren, 29360 Lederbezug, 29361 Papyruswurzel, 29362 Bratfische, 29370 Getränke aus Mehl und Met), Rezepte 52500–53499 (52500 Ziegelverbände, 52760 Schrank, Türen und Falltüren je Holz, 52870 Stützbalken, 52900 Kleinkram). Kacheln `TileWork0` (137, `TextureAtlas.Handcraft.cs`). Behälterart 230–231 vorgemerkt, noch nicht gebraucht (227–229 hat das Paket Wool). Eigene Nachrichten: freie Stützbalken und Schriftfarben der Schilder. Ab 65000 liegen nur die Bildnummern der Imkerei (`HiveLooks`, bis 65511). Proben 10100–10199 (`HandCabinets`, `HandDoors`, `HandWalls`, `HandCuts`, `HandBeams`, `HandItems`). Über 32768: Sie zählen nicht auf der Karte und im Fernland.
- **Paket `House` (28; Küche, Bad, Wohnen, Lampen):** Blöcke 57000–58999 (`Content/House/HouseIds.cs`), vergeben bis 58126, abgeschaltete elektrische Lampen 58240–58259, von Hand gelöschte Lampen mit Flamme 58260–58986 (`SnuffedLamps`, neue Bereiche nur hinten anfügen). Gegenstände 27900–28199, vergeben bis 27901. Rezepte 48000–48999, vergeben bis 48248. Behälterart 240–245. Kacheln ab `TileHouse0`. Proben 9600–9699 (`game/Probe.Rooms.cs`: `HouseKitchen`, `HouseBath`, `HouseLiving`, `HouseLamps`, `HouseSorts`, `HouseItems`).
- **Paket `Wool` (32, vom Schaf zum Tuch; 0.40):** Blöcke 51000–51199 (`Content/Wool/WoolIds.cs`, je Gerät Felder mal vier Richtungen; vergeben 51000–51083: Spinnrad, Gewichtswebstuhl, Trittwebstuhl, Kardier-, Spinnmaschine, Maschinenwebstuhl, Walkmühle), neue Geräte nur hinten anfügen. Gegenstände 29650–29699, vergeben bis 29659; Wollkleider 26432–26499 (dritte Tabelle der Garderobe, `WoolClothes.All`), vergeben bis 26437. Rezepte 54100–54299 (54100 Kleider, 54140 Werkzeug und Geräte, 54160 fürs Haus). Behälterarten 227–229 (Spinnrad, Webstuhl, Maschinen; 232–234 waren schon vergeben). Werkzeugart 188 (Stricknadeln). Kacheln `TileWool0` (`TextureAtlas.Wool.cs`). Nachrichten 0 (Arbeit in der Hand) und 1 (Decke auf dem Bett). Farbe von Garn und Tuch steht in `ItemStack.Hue`. Proben 10900–10949 (`game/Probe.Wool.cs`: `WoolSheep`, `WoolRoom`, `WoolThings`, `WoolWear`, `WoolBook`).
- **Paket `Herdbook` (34, Tierrassen; 0.41):** Gegenstände 29980–29999 (`Content/Herdbook/HerdbookPack.cs`), vergeben 29980 (rohe Trophäe) und 29981 (Trophäe; Art, Rasse und Geschlecht in `ItemStack.Extra`). Rezepte 54900–54949, keins vergeben. Keine Blöcke. Klänge 1660–1667 (`BearVoices.cs`). Proben 11200–11249 (`game/Probe.Herdbook.cs`). Felle und Eier brauchen keine eigenen Kennungen: Ihre Rasse steht in `ItemStack.Hue` (`BreedMarks.Coats`, nur hinten anfügen).
- **Paket `Animals` (31, Tiere und Boote):** Gegenstände 29100–29299 (`Content/Animals/AnimalIds.cs`: 29100–29111 abgeworfene Geweihe, 29120 Bootsbank, 29121 Anbindepfosten), Rezepte 52000–52499 (vergeben 52000/52001 und ab 52010 die der Haustiere), Proben 10000–10099, Blöcke 62000–62499. Haustiere (`Content/Animals/Pets`, `PetIds.cs`): Blöcke 62000–62199, vergeben 62000 Körbchen, 62004–62007 Hundehütte, 62008–62011 Napf, 62012–62023 Mausefalle; 62200–62499 frei. Gegenstände 29130–29199, vergeben 29130 Halsband, 29131 Leckerli, 29132 Hundepfeife. Rezepte 52010–52199, vergeben bis 52017. `EntityKind` 52–56: 52 Hund, 53 Katze, 54 Maus, 55/56 frei. Klänge 1620–1626. Proben 11400–11449 (`game/content/Probe.Pets.cs`: `HundBilder`, `KatzeBilder`, `HaustierHaltung`, `HaustierDinge`, `HaustierLeben`, `HundArbeit`, `MausNacht`, `HaustierKauf`). Nachrichten 0–9 (6–9 Haustiere). Behälterarten 218–225 vorgemerkt, keine vergeben: Truhe, Kiste und Korb an Bord behalten ihre eigene. Ladung an Bord hat nur auf dem Server Kennungen unter null (`GameServer.BoatFit.cs`).
- **Landschaft und abgestorbene Bäume:** Blöcke 48700–49199 (`World/DeadWood.cs`), vergeben bis 48825: 48700 stehende Stämme (je Holz mit Rinde, kahl, bemoost), 48740 Äste, 48770 liegende kahle Stämme, 48800 Stümpfe, 48820 trockener Stamm in drei Lagen und angefangen. Gegenstände 29600–29609 (`Items/DeadWoodItems.cs`): 29600 trockenes Feuerholz. Rezepte 53600–53699: 53600 spalten, 53601 sägen (nur für das Nachschlagewerk). Kacheln `TileLand0`, 18 belegt. Proben 10300–10399 (`game/Probe.Land38.cs`: `LandShow`, `LandPlaces`).
- **Winter, Vieh, Bienen (0.39):** Gegenstände 29610–29649 (`Content/Riding/Curb.cs`): 29610 Zaumzeug mit Kandare; sie gehören zum Paket `Riding`. Rezepte 54000–54099: 54000. Proben 10800–10849 (`game/Probe.Winter.cs`).
- **Feldmaschinen (0.40):** Blöcke 51200–51299 (`World/FieldMachines.cs`): 51200 Dreschmaschine, 51204 Feldwinde, 51208 Umlenkrolle, je vier Richtungen. Gegenstände 29700–29749 (`Items/FieldItems.cs`): 29700 Sämaschine, 29701 Mähmaschine, ab 29710 die Garben je Halmfrucht. Rezepte 54300–54399, Behälterarten 235 (Dreschmaschine) und 236 (Feldwinde), Klänge 1090–1093 (`Audio/Synth.Fields.cs`). Sie gehören zum Paket `Water` (Nachricht `FieldLoadMsg`, Unterart 0). Proben 10950–10999 (`game/Probe.FieldMachines.cs`).
- **Landschaft (0.41):** Blöcke 51800–51999 (`World/SinkPlants.cs`): 51800 Frauenhaarfarn, 51801 Mondviole; sie gehören zum Paket `Flora`, ihre Kacheln stehen hinten in `FloraArt`. Reserviert, aber noch frei: Gegenstände 29940–29979, Rezepte 54800–54899. Einsturztrichter `Gen/TerrainGenerator.Sinkholes.cs` (Rauschkanäle 170–172, Startzahl + 9741 und 9742), Felspfeiler `Gen/TerrainGenerator.SeaPillars.cs` (173–175, Startzahl + 9761), Baumhaus der Händler `Content/Trade/TradeCamps.Treehouse.cs` (`CampType.Treehouse`). Weltregel „landschaftsgroesse“. Proben 11150–11199 (`LandFarOpen`, `LandHoles`, `LandRocks`, `LandTreehouse` in `game/Probe.Welt41.cs`).
- **Monster der Gegenden und Monsterbeute (0.41):** Arten `EntityKind` 46–51 (`Entities/NewMonsters.cs`), Klänge 1043–1057 (`Audio/Synth.NewMonsters.cs`). Gegenstände 29800–29879 (`Content/Wildlife/MonsterLoot.cs`): 29800–29809 Stoffe, 29820–29827 Geräte und Mittel, 29840–29850 Trophäen (Reihenfolge `MonsterLoot.Kinds`, nur hinten anfügen). Blöcke 51700–51799, vergeben bis 51702: Dornenstreu, gebundener Sand, Lockurne. Rezepte 54500–54599, vergeben bis 54510. Alles gehört zum Paket `Wildlife`, dort Nachricht 0 (`UseLootMsg`) und die Kacheln hinter den Schmetterlingen. Proben 11100–11149 (`game/Probe.NewMonsters.cs`).

## So baut man ein Paket

Nur eigene Dateien anfassen:

1. `src/Selfcraft.Core/Content/<Name>/<Name>Pack.cs`: überschreiben, was gebraucht wird: `Items`, `Blocks`, `Recipes`, `StackRows`/`WholeStacks` (ohne Zeile meckert `StackSizeTests`), `Perish`, `Source`/`Explains`/`Uses`, `Pages`, `TileCount`/`Texel`, `ItemForm`/`BlockModel`, `ReadMessage`/`Receive`/`Apply`, `Tick`, `UseBlock`, `PlayerJoined`/`PlayerLeaves`/`PlayerDied`, `SaveWorld`/`LoadWorld`, `SavePlayer`/`LoadPlayer`.
2. Ausführliches als `partial class GameServer`, `Lexicon`, `Models` … in weiteren Dateien desselben Ordners; die Paketklasse reicht durch.
3. Spielseite in `game/content/<Name>.cs`: `partial void <Name>News` (Nachricht angekommen), `<Name>Click` (rechte Taste), `<Name>Steps` (Probelauf). Angemeldet sind sie in `game/content/ContentHooks.cs`.
4. Übersetzungen erzeugt `Selfcraft.Texts schreiben`; alles aus dem Paketordner landet in `Language/en/pakete/<name>.txt`.
5. Tests in eigene Dateien `tests/Selfcraft.Tests/<Name>Tests.cs`.

`Blocks()` läuft, während die Blockliste entsteht: darin weder `ItemRegistry` noch `BlockRegistry.Get` benutzen.

## Regeln für Haken und Kennwörter

- **Kennwörter** (Gegenstände und Blöcke) sind einmalig im ganzen Spiel. Lagen und Zustände eines Blocks heißen `name_1`, `name_2`. Doppelte Block-Kennwörter brechen den Start ab.
- **`PlayerJoined`** kommt bei jedem Beitritt, auch ohne Spielstand, nach `LoadPlayer`.
- **`PlayerLeaves`** kommt beim Verlassen und beim Herunterfahren, bevor Raster und Mauszeiger zurückgelegt und gespeichert wird: Hier gibt ein Paket zurück, was es dem Spieler abgenommen hat.
- **`PlayerDied`** kommt, bevor etwas fallen gelassen wird; was das Paket hier ins Inventar legt, folgt der Todesregel der Welt.
- **Wirft** `SaveWorld`, `SavePlayer` oder einer der drei Spieler-Haken, wird das gemeldet; alles andere läuft weiter, und das Paket behält seinen letzten gespeicherten Stand. `LoadWorld`, `LoadPlayer`, `Tick`, `UseBlock` und `Receive` sind nicht so abgesichert.

## Was trotzdem gemeinsam bleibt

Diese Stellen haben keinen Haken. Wer sie braucht, ändert nur die eigene Zeile:

- neue Werte in `EntityKind`, `ContainerKind`, `ToolKind`, `Sound` (Zahlen oben) und die Tabellen dazu (`Creatures`, `ContainerRules`, Klänge)
- Weltentstehung (`Gen/`): `Trade`, `Orchard`, `Ores`, `Explore` und `Modes` greifen dort ein; ihre Zweige nacheinander zusammenführen
- Anbau (`Farming.PlantedBy` und die Feldfrüchte), Kochen (`Cooking`, `Pies`), Rüstungsteile (`ArmorParts`), Metalle (`Metals`)
- Welteinstellungen (`WorldSettings`, `WorldRules`) und Befehle

## Abhängigkeiten zwischen Paketen

- `Riding`: die Kastenfalle fängt auch den Fuchs, den Wapiti liefert `Wildlife`; Satteltaschen „fest“ brauchen das robuste Leder aus `Chemistry`; der Kauf beim Händler braucht `Trade`.
- `Trade`: Silbermünzen brauchen das Silber aus `Ores`.
- `Writing`: Pergament braucht Schere (`Tools`) oder Sieb (eigenes).
- `Protection`: zwei Verstärkungsstufen brauchen Silber und Schwarzbronze aus `Ores`.
- Die Gießkanne baut `Water`, nicht `Tools`; die Schneeschaufel `Weather`; der Gleiter `Explore`; der Blitzableiter `Modes`.

## Nachrichten des Kerns: Zusammen spielen

60–69 (zum Server) und 180–189 (vom Server) gehören `Net/TogetherMessages.cs`: Abfrage ohne Beitritt, Spielerliste, Privatnachrichten, Gesten, geteilte Marker. Das Paket der Heimnetz-Suche (`Net/LanBeacon.cs`, UDP) hat ein eigenes Format und keine Nachrichtennummer.
