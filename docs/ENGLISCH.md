# Englisch in Selfcraft

Deutsch ist die Quelle. Der deutsche Text ist der Schlüssel, die englische Fassung steht in `src/Selfcraft.Core/Language/en/`. Übersetzt wird erst beim Zeigen, im Netz und in den Spielständen bleibt alles deutsch.

## So sieht eine Datei aus

```
# {0} s.Name
{0} ist beigetreten.
	{0!} has joined.
Block
	=
```

- Der deutsche Text steht am Zeilenanfang und wird nie geändert. Darunter, mit einem Tabulator eingerückt, steht der englische. `=` heißt: im Englischen genauso.
- Fehlt die englische Zeile, zeigt das Spiel den deutschen Text.
- `#` sagt, was in den Lücken steckt. Diese Zeilen schreibt das Werkzeug.
- `Selfcraft.Texts` meldet je Datei, was fehlt und was überzählig ist. Mit `schreiben` trägt es neue Texte ein und nimmt verschwundene heraus.

| Lücke | Bedeutung |
|---|---|
| `{0}` | Wert, wird selbst übersetzt und mitten im Satz klein geschrieben |
| `{0!}` | Wert bleibt, wie er ist: Namen von Spielern, Welten, Markern |
| `{0?day\|days}` | Einzahl oder Mehrzahl nach der Zahl in Lücke 0 |
| `{0:a}` | Wert mit „a“ oder „an“ davor |
| `{0@Waffe}` | Wert in diesem Sinn, siehe unten |

Die Lücken dürfen im Englischen in anderer Reihenfolge stehen. Jede deutsche Lücke muss vorkommen. Eine Lücke darf leer sein. `\n` steht für einen Umbruch mitten im Satz.

`von_hand.txt` schreibt niemand außer uns. Darin steht, was das Werkzeug nicht finden kann:

- Wörter mit zwei Bedeutungen, der Sinn in eckigen Klammern: `Visier [Waffe]` = Sights, sonst Visor. Der Sinn ist entweder ein Stichwort, das die Stelle mitgibt (`Speech.Sense(knopf, "Waffe")`, `Lang.Say(text, "Waffe")`, `{0@Waffe}`), oder die Seite im Lexikon (`Visier [guide:umbauen]`).
- Ganze Kopfzeilen von Tabellen, in denen ein Wort etwas anderes heißt als sonst: `Tier|Kraft` = Animal|Shaft power.
- Bausteine von Namen, die der Code zusammensetzt: `kurzer`, `-Rabenschnabel`, und die Kennwörter der Regeln.

`keine_texte.txt` nimmt aus, was das Werkzeug fälschlich für Text hält.

## Neue Texte im Code

Einfach deutsch schreiben. Beschriftungen, Knöpfe und Hinweise von Godot übersetzen sich selbst. `Lang.Say` braucht nur, wer selbst zeichnet, misst, sucht oder sortiert. Was Spieler geschrieben haben (Namen, Schilder, Chat), bekommt `Speech.Own`. Danach `Selfcraft.Texts schreiben` laufen lassen und die neuen Texte übersetzen; `LanguageTests` meldet, was fehlt.

## Regeln

1. Amerikanische Schreibweise wie in Vintage Story (color, liter, gray, armor, mold, plow, aluminum, sulfur), metrische Einheiten, Uhrzeit mit 24 Stunden.
2. Namen und Überschriften: nur das erste Wort groß („Copper pickaxe“, nicht „Copper Pickaxe“).
3. Den Spieler mit „you“ ansprechen, Anweisungen im Imperativ. Kurze Sätze, keine Ausrufezeichen, wo im Deutschen keine sind.
4. Zahlen im Text selbst umschreiben: 1,5 wird 1.5 und 12.000 wird 12,000. Zahlen in Lücken wandelt das Spiel um.
5. Anführungszeichen „so“ werden “so”. Knöpfe und Befehle heißen im Satz genau wie auf dem Knopf.
6. Tasten: Umschalt = Shift, Strg = Ctrl, Leertaste = Space, Rechtsklick = right-click, Mausrad = mouse wheel.
7. Gewöhnliche englische Wörter nehmen. Wo es für eine Sache nur ein Kunstwort aus einem anderen Spiel gibt, beschreiben.
8. Unbekannte Pilze: Der englische Text verrät nicht mehr als der deutsche. Kein „toadstool“, kein „edible“, kein „poisonous“, wo im Deutschen nichts davon steht.
9. Ein Wort, eine Übersetzung: Steht es unten in der Liste, gilt die Liste.

## Wörterliste

### Welt und Spiel

| Deutsch | Englisch | Anmerkung |
|---|---|---|
| Welt, Spielstand | world, save | |
| Lexikon | Lexicon | Name des Fensters |
| Schnellleiste | hotbar | |
| Nebenhand | off hand | |
| Herstellraster | crafting grid | |
| Herstellen, Herstellung | craft, crafting | |
| Vorlage | pattern | beim Schmieden und Töpfern |
| Muster | pattern | Verzierung; „design“, wo beides zusammentrifft |
| Feld (im Inventar) | slot | |
| Feld (Acker) | field | |
| Stapel | stack | |
| Stufe (Werkzeug) | tier | |
| Stufe (Ausbau, Wachstum) | stage | |
| Epoche | age | Stone Age, Copper Age, Bronze Age, Iron Age, Industrial Age, Modern Age |
| Haltbarkeit (Werkzeug) | durability | |
| Haltbarkeit (Essen) | shelf life | |
| Sättigung | satiety | |
| Leben | health | „life“, wo Leben gezählt werden |
| Schaden, Schutz | damage, protection | |
| Hieb, Stich, Wucht | slash, pierce, blunt | Schadensarten |
| Abbauen | break | „mine“ bei Erz und Stein, „dig“ bei Erde |
| Setzen, Aufstellen | place | |
| Fernland | distant land | |
| Bildrate | frame rate | |
| Marker | marker | |
| Regel | rule | |
| Ruine | ruin | |

### Boden, Stein, Erz

| Deutsch | Englisch |
|---|---|
| Erde, Lehm, Ton | soil, clay, clay |
| Verdichtete Erde, Gestampfte Erde | packed earth, rammed earth |
| Kies, Geröll | gravel, rubble |
| Fels, Gestein, Grundfels | rock, rock, bedrock |
| Bruchstein, Quader | rubble stone, ashlar |
| Kalkstein, Kreide, Sandstein, Tonstein | limestone, chalk, sandstone, claystone |
| Schiefer, Gneis, Granit, Basalt, Andesit | slate, gneiss, granite, basalt, andesite |
| Feuerstein | flint |
| Kupferkies, Malachit | chalcopyrite, malachite |
| Zinnstein, Zinkblende, Bleiglanz | cassiterite, sphalerite, galena |
| Weißbleierz, Wismutglanz | cerussite, bismuthinite |
| Hämatit, Limonit, Magnetit, Pyrit | hematite, limonite, magnetite, pyrite |
| Schwefel, Salpeter, Phosphorit | sulfur, saltpeter, phosphorite |
| Torf, Braunkohle, Steinkohle, Anthrazit | peat, lignite, hard coal, anthracite |
| Holzkohle, Koks | charcoal, coke |
| Branntkalk, Löschkalk, Kalkputz, Mörtel | quicklime, slaked lime, lime plaster, mortar |
| Brocken, Klumpen, Erzklumpen | chunk, lump, ore lump |
| Goldnugget | gold nugget |
| Schlacke | slag |

### Metall und Werkstatt

| Deutsch | Englisch | Anmerkung |
|---|---|---|
| Kupfer, Zinn, Zink, Wismut, Blei | copper, tin, zinc, bismuth, lead | |
| Messing, Bronze, Eisen, Stahl, Edelstahl | brass, bronze, iron, steel, stainless steel | |
| Roheisen, Blasenstahl, Luppe | pig iron, blister steel, bloom | |
| Barren, Blech, Platte, Draht | ingot, sheet, plate, wire | |
| Rohling | blank | |
| Amboss, Esse, Blasebalg, Gebläse | anvil, forge, bellows, blower | |
| Rennofen, Hochofen, Koksofen, Zementationsofen | bloomery, blast furnace, coke oven, cementation furnace | |
| Schmelzofen, Elektroofen | smelting furnace, electric furnace | |
| Tiegel, Gussform, Zange | crucible, mold, tongs | |
| Brenngrube | pit kiln | |
| Meiler | charcoal mound | |
| Spitzhacke, Beil, Schaufel, Hacke, Sense | pickaxe, axe, shovel, hoe, scythe | |
| Hammer, Meißel, Säge, Feile, Bohrer | hammer, chisel, saw, file, drill | |
| Schlägel, Klöpfel | mallet, beater | |
| Drehbank, Fräsmaschine, Fertigungszentrum | lathe, milling machine, machining center | |
| Walzwerk, Hammerwerk, Pochwerk, Dampfhammer | rolling mill, trip hammer, stamp mill, steam hammer | |
| Drahtzieherei, Hülsenpresse | wire-drawing bench, case press | |

### Kraft und Strom

| Deutsch | Englisch |
|---|---|
| Kraft (auf der Welle) | shaft power, kurz power |
| Welle, Achse | shaft, axle |
| Zahnrad, Kupplung, Bremse, Getriebe | gear, clutch, brake, gearbox |
| Wasserrad, Windrotor, Segel, Göpel | water wheel, wind rotor, sail, horse mill |
| Strom, Leitung, Freileitung, Strommast | power, line, overhead line, power pole |
| Kabel, Isolator, Umspanner | cable, insulator, transformer |
| Akku, Ladestation, Ladesäule | battery, charging station, charging post |
| Dampfkessel, Dampfmaschine, Dampfleitung | boiler, steam engine, steam pipe |
| Trichter, Rutsche, Förderband, Greifer | hopper, chute, conveyor belt, grabber |
| Platine, Funkbrett, Bohrkopf | circuit board, radio board, drill head |
| Schiene, Gleis, Lore, Prellbock | rail, track, mine cart, buffer stop |

### Haus und Vorrat

| Deutsch | Englisch | Anmerkung |
|---|---|---|
| Feuerstelle, Herd, Lehmbackofen | campfire, stove, clay oven | |
| Frischherd | finery hearth | macht Eisen, kein Küchenherd |
| Truhe, Kiste, Fass, Eimer, Korb | chest, crate, barrel, bucket, basket | |
| Vorratsgefäß, Steintopf, Kochtopf | storage jar, stoneware crock, cooking pot | |
| Lagerhaus, Lagerzugang, Lagerleitung, Lagermelder | warehouse, storage access, storage line, storage sensor | |
| Eistruhe, Kühlschrank, Gefriertruhe | ice chest, fridge, freezer | |
| Regal, Schrank, Hocker, Tisch, Bett | shelf, cabinet, stool, table, bed | |
| Fackel, Fackelhalter, Kerze, Laterne | torch, torch holder, candle, lantern | |
| Dachschräge, First, Schornstein | roof slope, ridge, chimney | |
| Tür, Falltür, Fallgatter, Rolltor, Gatter | door, trapdoor, portcullis, roller gate, gate | |
| Fachwerk, Lehmflechtwerk, Stampflehm | timber frame, wattle and daub, cob | |
| Schild (zum Beschriften), Schild (Waffe) | sign, shield | gleiches deutsches Wort |
| Bank (Möbel), Waffenbank | bench, gunsmith's bench | |

### Kleidung und Waffen

| Deutsch | Englisch |
|---|---|
| Rüstung, Rüstungsständer, Helm, Polster | armor, armor stand, helmet, padding |
| Schadensstufe, Schutzstufe, Abzug der Rüstung | damage tier, protection tier, flat reduction |
| Geschoss, Zuschlag eines Geschosses | projectile, bonus |
| Raubtier, ausholen, drohen (Tiere) | predator, wind up, threaten |
| Kette, Schuppen, Lamellen, Brigantine | mail, scale, lamellar, brigandine |
| Bogen, Armbrust, Pfeil, Bolzen, Sehne, Köcher | bow, crossbow, arrow, bolt, bowstring, quiver |
| Lauf, Schaft, Verschluss, Visier, Magazin | barrel, stock, action, sights, magazine |
| Lunte, Luntenschloss, Patrone, Hülse, Schrot | match cord, matchlock, cartridge, case, shot |
| Rohfell, Fell, Leder, Gerbbrühe | raw hide, pelt, leather, tanning liquor |
| Flachs, Zwirn, Leinen, Wachstuch | flax, twine, linen, waxed cloth |
| Halfter | halter |

### Essen und Pflanzen

| Deutsch | Englisch |
|---|---|
| Acker, Saatgut, Ernte, Dünger, Beregner | farmland, seeds, harvest, fertilizer, sprinkler |
| Dinkel, Roggen, Reis, Amarant, Maniok | spelt, rye, rice, amaranth, cassava |
| Möhre, Rübe, Pastinake, Kohl, Kürbis | carrot, turnip, parsnip, cabbage, pumpkin |
| Schafgarbe, Lavendel, Süßholz, Fenchel | yarrow, lavender, licorice, fennel |
| Trockengras, Schilf, Rohrkolben, Segge | dry grass, reed, cattail, sedge |
| Mehl, Teig, Brot, Pastete, Eintopf | flour, dough, bread, pie, stew |
| Quark, Käse, Milch, Lake, Pökeln | curd, cheese, milk, brine, curing |
| Räuchergestell, Trockengestell | smoking rack, drying rack |
| Obstpresse, Destille, Siedepfanne | fruit press, still, boiling pan |
| Bienenkorb, Klotzbeute, Magazinbeute | skep, log hive, box hive |
| Rähmchen, Wabe, Volk, Honigschleuder | frame, comb, colony, honey extractor |
| Heilmittel, Umschlag, Verband | remedy, poultice, bandage |

### Tiere

| Deutsch | Englisch |
|---|---|
| Auerochse, Stier, Kuh, Kalb | aurochs, bull, cow, calf |
| Keiler, Bache, Frischling | boar, sow, piglet |
| Widder, Mutterschaf, Lamm | ram, ewe, lamb |
| Bock, Ziege, Zicklein | billy goat, goat, kid |
| Hirsch, Reh, Kitz | stag, roe deer, fawn |
| Rothirsch, Hirschkuh, Elch, Rentier | red deer stag, red deer hind, moose, reindeer |
| Dickhornschaf, Mufflon | bighorn sheep, mouflon |
| Steinbock, Schraubenziege, Schneeziege | ibex, markhor, mountain goat |
| Wisent, Bison, Warzenschwein | wisent, bison, warthog |
| Feldhase, Schneehase, Wildkaninchen | brown hare, mountain hare, wild rabbit |
| Grauwolf, Polarwolf, Steppenwolf | gray wolf, arctic wolf, steppe wolf |
| Hahn, Henne, Küken | rooster, hen, chick |
| Rotauge, Barsch, Hecht, Elritze, Forelle | roach, perch, pike, minnow, trout |
| Huscher, Dornspucker, Klüftling, Schlickgänger | Skitterer, Thorn spitter, Cragling, Mire walker |

### Bäume

| Deutsch | Englisch |
|---|---|
| Eiche, Birke, Kiefer, Lärche, Ahorn | oak, birch, pine, larch, maple |
| Akazie, Ebenholz, Purpurherz, Kapok | acacia, ebony, purpleheart, kapok |
| Mammutbaum, Sumpfzypresse, Mittelmeerzypresse | redwood, bald cypress, Mediterranean cypress |
| Stamm, Bretter, Laub, Nadeln, Setzling | log, planks, leaves, needles, sapling |
