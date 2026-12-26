# Bau-Muster: wie Objekte und Mechaniken gebaut werden

Stand: Vintage-Treue 6. Dieses Muster gilt für jede neue oder überarbeitete Mechanik. Es legt fest, wie ein Objekt in der Welt
steht, wie es aussieht, wo sein Zustand liegt und wie es geprüft wird. So bleiben alle Mechaniken gleich gebaut, und eine spätere
Vereinfachung oder Automatisierung (Maschinen, Kochstellen) setzt auf dieselben Teile auf.

## Die Regeln und warum

1. **Ein Kernblock trägt die Logik.** Jedes Objekt hat genau einen Block, an dem Zustand, Inhalt und Verhalten hängen (in Vintage
   Story: Block mit BlockEntity). *Warum:* Server, Speichern und Netz arbeiten blockweise; ein Kern macht Abbauen, Fund und Inhalt
   eindeutig.
2. **Was man sieht, steckt in der Blockkennung; was man nicht sieht, im Behälter.** Ausrichtung, Ausbaustufe, Segelsätze, Scheite
   in der Feuerstelle: je Zustand eine eigene Kennung (wie Türen, Förderbänder, Feldfrüchte). Inhalt, Brennzeit, Fortschritt:
   Behälter (`BlockContainer`, `Setting`). *Warum:* Das Spiel kennt die Kennung sofort und zeichnet ohne eigene Nachricht; Speichern
   und alte Spielstände funktionieren ohne Zusatz.
   **Ausnahme seit Vintage-Treue 6:** Inhalt, der als Stück zu sehen ist (Ware am Boden und in der Brenngrube, Topf oder Tiegel auf
   der Feuerstelle), bleibt im Behälter. Der Server meldet ihn als Anzeige (`DisplayMsg`, alle paar Ticks mit dem zuletzt Gemeldeten
   verglichen), das Spiel zeichnet ihn mit `Models.Shown`. *Warum:* Vier Plätze mit jeder Ware ergäben zu viele Kennungen; Mengen
   wie beim Holzstapel (wenige Stufen) bleiben Kennungen.
3. **Formen bestehen aus Quadern im 1/16-Raster.** `Meshing.ModelBox` entspricht einem Element einer Vintage-Story-Form: von/bis in
   Pixeln (16 je Block), Drehpunkt, Drehung um X, Y, Z, Kachel je Seite (Stirnholz an den Enden). Pflanzen sind gekreuzte
   Flächen (`Cross`); Flammen zeichnet seit „Alles bewegt sich“ Teil 2 der Feuer-Zeichner bewegt (`Flames`). *Warum:* einheitlicher Maßstab und dieselben Kacheln wie die Blöcke; Maße lassen sich im Test prüfen.
4. **Feste Formen ins Chunk-Netz, bewegte Formen in einen eigenen Zeichner.** `RenderKind.Model` baut das Modell beim Chunk mit,
   samt Licht je Ecke wie bei vollen Blöcken (`ChunkMesher.ModelLight`; nie ein Licht für das ganze Modell, sonst leuchtet neben
   einer Fackel auch die abgewandte Seite). Bewegtes (`RenderKind.Rotor`, `RenderKind.Workpiece`) zeichnet das Spiel selbst: Netz einmal bauen, je Bild nur die
   Lage ändern. *Warum:* ein Chunk-Netz neu zu bauen ist teuer; eine Drehung kostet fast nichts.
5. **Große Objekte: Kernblock und Freiraum, keine Platzhalterblöcke**, wenn Vintage Story es so macht (Windrotor, Wasserrad). Was
   das Objekt überstreicht, muss frei sein (Luft, Wasser, Gras); der Server prüft das. Echte Bauwerke aus mehreren Blöcken
   (Rennofen mit Kamin, Zementationsofen) bestehen aus echten Blöcken, die der Kern prüft. *Warum:* so verhält es sich wie in
   Vintage Story (Segel brechen am Hindernis), und es gibt keine unsichtbaren Blöcke, die man abbauen oder verlieren kann.
6. **Regeln, die Server und Bild brauchen, liegen in Core als reine Funktionen über die Welt** (`IBlockAccess`), zum Beispiel
   `Rotors.Power` und `PowerNet` (welche Teile verbunden sind, wie schnell ein Netz dreht). *Warum:* Server und Spiel rechnen dasselbe und laufen nicht auseinander; die Drehgeschwindigkeit braucht keine
   Nachricht.
7. **Ausrichtung beim Setzen aus der Blickrichtung** (`Facings`, `Doors`, `Rotors.AxisFromFacing`). *Warum:* gleiche Bedienung
   überall; kein Drehwerkzeug nötig.
8. **Bauen in Stufen wie in Vintage Story:** Rechtsklick mit dem Material, jede Stufe ist zu sehen, Abbauen gibt das Teil und einen
   Großteil des Materials zurück (Wasserrad: etwa 80 %). *Warum:* der Spieler sieht den Fortschritt, und nichts geht verloren.
9. **Zahlen aus Vintage Story, wenn es welche nennt** (Quelle in `BAUPLAN.md`). Kraft: 20 kN in Vintage Story ≈ 3 Kraft hier.
   Nennt Vintage Story keine Zahl, ist der Wert vorläufig und steht in der Vorläufig-Liste. *Warum:* nachvollziehbar und später
   leicht anzugleichen.
10. **Geprüft wird dreifach:** ein Test für Maße (das Modell reicht genau so weit wie die Felder, die es braucht) und Zustände, ein
    Test für die Mechanik über Server und Spiel, ein Bild im Probelauf. *Warum:* Form, Verhalten und Aussehen können einzeln kaputtgehen.
11. **Texturen sind 32 × 32-Kacheln aus `TextureAtlas`**, neue Kacheln nur hinten anfügen. *Warum:* Kachelnummern stecken in
    Modellen und Spielständen.
12. **Jede Kachel hält den gemeinsamen Ton** (`TextureAtlas.Style.cs`, siehe „Eine Kachel zeichnen“). *Warum:* Ein greller oder glatter Block
    fällt neben den anderen heraus, auch wenn er für sich gut aussieht.

**Kein Vorbild in Vintage Story** (Dampfmaschine, Förderband, Sägewerk …): genauso bauen wie die Vintage-Story-Teile daneben
(Kernblock, Form aus Quadern, sichtbar bewegt, Kraft über die Achse) und in der Übersicht als „eigene Erfindung“ markieren.

## Eine Kachel zeichnen

Ziel ist der Ton von Vintage Story: erdig, gedämpft, handgemacht. Texturen zeichnet der Code selbst, nie aus fremden Dateien.

1. **Datei nach Stoff:** Holz, Mauern und Öfen, Gestein und Boden, Metall, Maschinen, Stoffe und Ton (`TextureAtlas.Style.Wood`, `.Wall`, `.Ore`,
   `.Metal`, `.Machines`, `.Cloth`). Die Kachel dort in den `switch` eintragen; `Styled` geht allen älteren Zeichnungen vor.
2. **Naturfarben wählen**, keine Signalfarben: Holz braun statt orange, Ziegel rostbraun statt tomatenrot, Fugen erdig statt weiß oder schwarz,
   Eisen und Stahl neutral grau. Farbstoffe stehen in `Dyes.Rgb`, Metallfarben in `ToolMaterials.All`.
   Den Rest erledigt `Earthy`: Sättigung über 20 % bleibt nur halb. Das Spiellicht verstärkt sie wieder (gemessen: aus 0,41 wird 0,66).
3. **Stück für Stück:** Jeder Stein und jedes Brett hat einen eigenen Ton und eine helle Kante oben links (`Course`, `Board`).
4. **Korn in voller Auflösung:** Maß ist Streuung der Helligkeit durch mittlere Helligkeit. Richtwerte: rau 0,14–0,25; glatt (polierter Stein, Lack,
   Leder) 0,08–0,14; Putz 0,05–0,08.
5. **Keine auffällige Einzelstelle** (Loch, Fleck, Astauge): Sie sitzt in jedem Block der Wand an derselben Stelle, gespiegelt wird ein Gesicht daraus.
6. **Farbe behält**, was leuchtet, was der Shader nach Klima färbt, Wasser, Schnee, Naturboden und alles, was wächst, gegessen oder getrunken wird
   (`KeepsItsColor`).
7. **Im Spiel ansehen:** Probeschritte `StyleWood`, `StyleWall`, `StyleOre`, `StyleMetal`, `StyleCloth` (Wand, Stufen, Nahaufnahme je Gruppe).

## Ein Fenster bauen

Ziel ist handgemacht statt glatt: Holz, Pergament, Schnur, Kreide. Alles malt der Code selbst.

1. **Aussehen nur aus `UiTheme`:** `Theme = UiTheme.Window` an jede Wurzel unter einem `CanvasLayer` (er unterbricht die Vererbung), auf Pergament
   `UiTheme.Paper`. Rahmen `Frame`, Schild `TitlePlate`, Blatt `Parchment`, Feld `Slot`, Vertiefung `Pit`. Keine `StyleBoxFlat`, keine festen Farben.
2. **Schrift:** `UiFont.Text` und `UiFont.Heading`, nie `ThemeDB.FallbackFont`. Auf hellem Holz dunkel eingebrannt (`UiTheme.Burn`), auf dunklem hell.
   Fehlt ein Zeichen, meldet es `LetteringTests.EveryUsedCharIsDrawn`; dann in `Lettering/LetterShapes.Signs.cs` eine Zeile ergänzen.
3. **Neue Fläche:** In `Core/Painting` auf einen `Sheet` malen (je Bildpunkt Stoff und Tonstufe 0–11, Farben kommen erst in `Rgba()` dazu). Zufall fest
   aus Größe und Startzahl. Dazu ein Eintrag in `PaintingTests`.
4. **Was sich dauernd ändert, nicht neu malen:** `PaintedBox` malt für genau ihre Größe. Balken nehmen `PaintedBar`, sie zeigen ein Stück fertig gemalter
   Farbe. Farbe über dem ganzen Bild (Tod, Schmerz, Schlaf) kommt aus `UiTheme.Veil`.
   Text ohne Brett über der Welt bekommt `UiTheme.OverWorld`, eine Farbe mit Bedeutung `UiTheme.Dyed` auf Kreide.
5. **Umbruchtexten eine feste Breite geben**, sonst legt Godot sie beim ersten Öffnen viel zu hoch an und das Bild stockt.
6. **Ansehen** in 1280 × 720 und 1920 × 1080: Nichts ragt hinaus, nichts ist abgeschnitten, keine Schrift ist kleiner als vorher.
7. **Jeden Knoten gleich einhängen**, auch wenn er erst später zu sehen ist (`Visible = false`). Godot gibt nur frei, was Eltern hat, und eine
   `+=`-Anmeldung an einem losen Knoten hält das Fenster und damit die ganze verlassene Welt im Speicher. Dasselbe gilt für Figuren und für statische
   Felder, die auf etwas aus der Welt zeigen: In `_ExitTree` leeren. Nachprüfen mit der Probestufe `WorldMemory`.

## Nichts erklären auf dem Bildschirm

Der Bildschirm zeigt nur, **was gerade ist** (Name, Fortschritt, „Braucht Spitzhacke“, „Aus – Brennstoff fehlt“), und kurze Absagen,
wenn ein Klick nichts tut. Keine Bedienhinweise, Legenden, Anleitungen im Chat, Erfolgsmeldungen, Toasts oder erklärenden Tooltips.
**Wie etwas geht**, steht in einem Artikel des Lexikons (`Core/Help/Guides.*.cs`); seine `About`-Liste nennt die Gegenstände, damit H
und „?“ dorthin führen. Die Seiten zu Gegenständen werden aus den Spieldaten erzeugt (`ItemPages.cs`). *Warum:* Der Nutzer will ein
aufgeräumtes Spiel, in dem man alles nachlesen kann wie in Vintage Story.

## Ablauf für eine Mechanik

1. Vintage Story nachlesen: Aufbau, Stufen, Werte, was im Weg sein darf. Quelle notieren.
2. Zustände festlegen: Welche sieht man (→ Kennungen), welche nicht (→ Behälter)?
3. Form aus Quadern in `Models` (fest) oder als Rotor (bewegt); Kacheln in `TextureAtlas`.
4. Regeln in Core als reine Funktion; Server ruft sie auf, das Spiel zeichnet danach.
5. Tests (Maße, Zustände, Mechanik), Probelauf-Bild, Lexikon-Artikel, `LIESMICH.md`, `BAUPLAN.md`, diese Übersicht.

**Tests über Server und Client:** Wer in der Welt des Clients nachsieht oder nach ihr Blöcke setzt, wartet erst, bis alle Chunks des
Bereichs beim Client sind, und nach dem Setzen auf jeden gesetzten Block, nicht nur auf einen. *Warum:* Chunks und Änderungen kommen
nacheinander an, unter Last später; `GameServer.SetBlocks` überspringt Blöcke in Chunks, die der Server noch nicht hat. Der
Baumfäll-Test fand deshalb manchmal 35 oder 45 statt 39 Blöcke.

## Neues Werkzeugmaterial

1. Wert in `Metal` anhängen (nie umnummerieren).
2. Zeile in `ToolMaterials.All` mit Namen, Werten, Farbe, `Style` und `FirstId` (nächster freier Block, ab 1450, je `ToolMaterials.PartCount` = 38 Nummern). Der Stil bestimmt die Umrisse; ein neuer Stil ist ein Wert in `ToolStyle` und je ein Raster in `Models.Smithed.cs`.
3. Quelle für den Barren bauen (Erz, Ofen oder Legierung); das ist die einzige Arbeit von Hand.
4. `MaterialTests` und Probelauf laufen lassen.

Ein neuer klopfbarer Stein der Steinzeit: Wert in `StoneAgeStuff` anhängen, Zeile in `StoneAgeMaterials.All` (Faktoren, Farben, `FirstId` = nächster freier Block, je 18 Nummern), dann von Hand nur den Fundort des Brockens bauen und ins Nachschlagewerk schreiben (`ItemCatalog`); bis dahin meldet `CraftingTests` „weder Rezept noch Fundort“.

## Übersicht je Mechanik

Stand: ✓ = nach dem Muster gebaut. *Kasten* = noch ein Quader mit Kacheln, die Form kommt nach diesem Muster nach.

### Feuer und Steinzeit

| Objekt | Aufbau in Vintage Story | Warum so | Stand hier | Nächster Schritt |
|---|---|---|---|---|
| Feuerstelle | Aschebett mit vier Scheiten; Bau sichtbar (Trockengras, Scheit für Scheit); Topf oder Tiegel steht sichtbar darauf | Man sieht Baufortschritt, Feuer und was gekocht wird | ✓ 3D-Modell (Vintage-Treue 4): Grasmatte, Scheite als Zelt, Aschebett, Flammen, Glut; ✓ Topf, Tiegel (mit Schmelze) und Fleisch am Spieß sichtbar (Vintage-Treue 6); ✓ Flammen, Glut, Funken und Rauch bewegt (Alles bewegt sich, Teil 2) | — |
| Lehmbackofen | Lehmkuppel mit Öffnung; Feuerholz brennt darin, dann backt die Restwärme | Feuer, Hitze und Brot sieht man | ✓ (Küche, Schritt 2): Kuppel auf Steinsockel, Flammen und Glut in der Mittelgasse, Teig und Laibe sichtbar; (Schritt 4) Pasteten und Kuchen roh und gebacken | Zwischenstufen beim Backen |
| Kochherd je Epoche | Kochen mit Topf über dem Feuer; bei uns je Epoche ein Herd als eigene Stufe | Material und Stufe erkennt man am Umriss, Töpfe sieht man | ✓ (Kochen je Epoche): fünf Herde vom Lehmherd bis zum Dampfherd, ein oder zwei Töpfe, Flammen oder Dampf, Töpfe und Bratgut sichtbar | Glut am Block sichtbar, Spieß dreht sich an der Welle |
| Brotbrett | (kein Vorbild) | Belegen soll man sehen | ✓ (Küche, Schritt 3): Brett mit Griff, Scheiben, Beläge je nach Art als Scheiben, Brocken oder Lagen; (Schritt 4) Pasteten schichten und mit dem Messer in Viertel schneiden | Messer auch für Brotlaib |
| Obstpresse | Korb mit Spindelpresse; der Saft läuft in ein Gefäß darunter | Man sieht Obst, Druck und Saft | ✓ (Getränke, Teil 1): Korb auf Beinen, Früchte am Rand sichtbar, Platte in drei Stellungen, Holzeimer mit Saft davor | Trester, gleichmäßige Plattenbewegung |
| Gärfass | Saft im versiegelten Fass wird nach 7 Tagen Wein | Warten lohnt sich | ✓ (Getränke, Teil 2): nach Kalender, Restzeit beim Anklicken, Rausch mit schwankendem Bild | Versiegeln, sichtbarer Deckel |
| Mälzen und Brauen | Mehl und Wasser gären 14 Tage versiegelt zu Bier (kein Malz) | Aus dem Feld wird ein Getränk | ✓ (Getränke, Teil 3): Keimkorn im Fass, Darren sichtbar im Lehmofen, Würze 14 Tage, 5 zu 1 | Schaum und Deckel am Fass |
| Destillieren | Kessel und Kühler über dem Feuer, 20 s je Liter, Kühlwasser, sonst geht die Hälfte verloren | Aus viel Bier wird wenig Starkes | ✓ (Getränke, Teil 4): Destille auf der Feuerstelle, Dampf und Tonkrug sichtbar, 10 zu 1 | Tropfen am Rohr, Geräusch |
| Bienenkorb | Wilde Stöcke in Bäumen; ein Volk zieht in den Strohkorb, das Flugloch leuchtet, wenn er voll ist | Man sieht Bienen und Stand ohne Fenster | ✓ (Getränke, Teil 5): Stock am Stamm, Strohkorb, schwirrende Bienen, gelbes Flugloch, Met aus Honig | — |
| Klotzbeute | (Wunsch des Nutzers) Ernten, ohne den Stock zu zerstören | Waben, Holz und Volk sieht man am Stock | ✓ (Bienenhaltung): ausgehöhlter Stamm in seiner Holzart, zwei Klappen, vier Waben einzeln sichtbar und einzeln zu schneiden | — |
| Magazinbeute, Rähmchen | (Wunsch des Nutzers) Rähmchen einzeln heraus und hinein | Am Rähmchen erkennt man, wie voll es ist, im Stock, in der Hand und im Fach | ✓ (Bienenhaltung): bis drei Magazine, acht Rähmchen je Magazin in sechs Zuständen, Deckel lehnt hinten, Bienen je nach Stärke | — |
| Honigschleuder | (Wunsch des Nutzers) Honig ohne Verlust der Wabe | Drehung, Honigstand und Eimer sind die Anzeige | ✓ (Bienenhaltung): Kupferkessel mit offenem Korb, Kurbel oder Welle, Honig im Kessel und Eimer | — |
| Rauchgerät, Imkerkleidung | (Entscheidung des Nutzers) Schutz vor Stichen | Rauchwolke am Stock; Schleier, Jacke und Handschuhe an der Figur | ✓ (Imkerei): Schleier als Netz, durch das man das Gesicht sieht, Handschuh in der Ich-Sicht | — |
| Automatikbeute | (Entscheidung des Nutzers) Ein Stock der Moderne, der von allein erntet | Waben, Bienen und Honigstand hinter Glas, der Eimer am Hahn füllt sich | ✓ (Imkerei): Kasten aus Edelstahl und Glas, acht Waben im selben Aussehen wie Rähmchen, Tank, Hahn, Lämpchen | — |
| Wachstuch | (Entscheidung des Nutzers) Essen unterwegs länger frisch halten | Was darin ist, schaut oben heraus | ✓ (Imkerei): Tuch mit Wabenmuster ringsum hochgeschlagen und verschnürt, das Essen in seiner eigenen Form darin | — |
| Bienenschwarm | (Entscheidung des Nutzers) Ein volles Volk teilt sich, der Schwarm lässt sich fangen | Traube aus Bienen unter dem Laub, sie summt | ✓ (Imkerei): hängende Traube mit einzelnen Bienen, rundum fliegende | — |
| Schlafplatz | (Wunsch des Nutzers) Schlafsack und Bett in Stufen, nachts, Zeitraffer wenn alle schlafen | Wärme und Wert sieht man an Stoff und Dicke | ✓ (Schlafen): Säcke aus Stroh, Pelz und Steppstoff und Betten, alle zwei Blöcke lang (Sack mit Kapuze, Kissen und rundem Fußende; Bett mit Pfosten und Kopfbrett, Federbett mit hohem Brett und Decke), vier Richtungen; Mitspieler liegen als Figur auf dem Rücken, Hinlegen, Atmen und Gähnen haben eigene Klänge; je Epoche zwei Säcke oder Hängematten und zwei Betten, darunter Truhenbett, Himmelbett und Stockbett für zwei | Doppelbett nebeneinander |
| Bogen und Speer | Einfacher Bogen mit Pfeilen aus geklopfter Spitze, Schaft und Feder; Speer werfen; halten zum Zielen, loslassen; Pfeile bleiben stecken und lassen sich einsammeln | Jagen auf Abstand, der Aufwand steckt in den Pfeilen | ✓ (Jagd, Teil 2): zwölf Bögen und Armbrüste über sechs Epochen, beim Spannen beide Hände, Sehne als V, Pfeil auf der Auflage; Armbrust mit Ladebewegung, Winde und Magazin; Metallpfeile, Bolzen, Speere und Wurfspieße; Geschosse wippen beim Einschlag; sieben eigene Klänge | Spannhaltung bei Mitspielern, Köcher |
| Nahkampf, Rüstung, Schild | Waffe schwingen, der Treffer sitzt mitten im Schwung; Schadensstufe gegen Schutzstufe; Rüstung schützt, wo sie sitzt, und kostet Tempo, Hunger und Ruhe beim Zielen; Schild mit Winkel und Zufall | Man trifft, was man im Schwung noch vor sich hat, auch durch Gras | ✓ (Kampf wie in Vintage Story): Schwung je Waffe, Fadenkreuz geht beim Zielen zusammen; Hieb, Stich und Wucht als eigene Zutat; Tiere holen sichtbar aus, man kann ausweichen | – |
| Schusswaffen | (kein Vorbild) | Laden, Zünden und Umbauen sieht man an der Waffe selbst | ✓ (Schusswaffen, Teil 1): sechs Vorderlader aus Lauf, Schaft und Anbauteilen, Holzart und Bauart sichtbar in Hand, Fach und bei Mitspielern; Laden mit Horn, Kugel und Ladestock; Blitz, Rauch und Leuchtspur; ✓ (Schusswaffen, Teil 2): dreizehn Waffen mit Patronen, Trommel, Kipplauf, Hebel, Kammerstängel, Pumpe und Magazin, leere Hülsen zum Aufheben, Visiere, Schalldämpfer, Lampe; Bauart auch an der Werkzeugwand | Patronengurt, Halfter |
| Waffenbank | (kein Vorbild) | Man sieht, wie weit das Stück ist und was noch fehlt | ✓ (Schusswaffen, Teil 1): Holzbank mit Schraubstock und Werkzeughalter; das Stück wächst auf der Platte, die wartenden Teile liegen an der Vorderkante, das Werkzeug arbeitet mit | Bögen und Armbrüste |
| Weinrebe | (kein Vorbild) | Reife erkennt man von Weitem | ✓ (Getränke, Teil 1): Pfahl mit Querholz, Laub, reif mit Trauben | Spalier über mehrere Blöcke |
| Brenngrube | Grube mit der Ware, darüber Gras, Stöcke, Brennstoff; jede Schicht sichtbar | Der Aufbau ist die Anleitung | ✓ (Vintage-Treue 6): Graswall, Stöcke, Feuerholz, brennend verkohlt mit bewegten Flammen und Rauch; die Ware steht darin | — |
| Feuerholzstapel, Meiler | Stapel wächst sichtbar mit der Menge (bis 32) | Menge ohne Fenster ablesbar | ✓ (Vintage-Treue 6): acht Stufen zu je vier Stück, eine Kennung je Stufe, zu sehen ist ein Scheit für zwei; man steht so hoch, wie sie liegen (`World/Bulk.cs`) | – |
| Tasche, Rucksack | vier Taschenplätze neben der Schnellleiste; der Inhalt bleibt in der Tasche, abgestellt ist sie ein Behälter | Platz muss man sich bauen, und man sieht ihn am Körper | ✓ (Taschen und Rucksäcke): elf Taschen, Nummer in `Extra`, Inhalt in `BagStore`; das ist das Muster für Gegenstände mit eigenem Inhalt | — |
| Behälterfenster | mehrere zugleich offen, verschiebbar, man geht dabei weiter; sie schließen sich beim Weggehen | Umpacken ohne Auf und Zu | ✓ (Taschen, Teil 2): bis zu vier einfache Behälter neben dem Inventar, Rad, Zahlentaste, Wegwerfen neben dem Fenster | Gepäck, Raster und Figur als eigene Fenster |
| Abgestelltes am Boden | fast alles lässt sich ablegen: gestapelt, geschüttet, einzeln, zu viert, an die Wand gelehnt | Ablage ohne Kiste, das Lager zeigt, was darin ist | ✓ (Vintage-Treue 6; Taschen, Teil 2; `GroundHeaps`): Haufen aus rund 150 Stoffen in elf Formen mit den Mengen aus Vintage Story, Langes zu zweit oder an der Wand, Kleines je Viertel, Lampen brennen | große Netze für Säcke und Ballen |
| Vorratsgefäß | bauchiges Tongefäß | erkennbar als Gefäß | ✓ (Alles bewegt sich, Teil 6): Fuß, achteckiger Bauch, Hals, Rand | — |
| Werkstück (Klopfen, Formen) | Voxel-Raster 16 × 16 je Schicht | genaues Arbeiten | ✓ eigener Zeichner aus Würfeln | — |
| Wildschwein, Wildschaf | eigene Modelle je Geschlecht und Alter (Hauer, Hörner, gestreifte Frischlinge) | Herde und Nachwuchs liest man am Bild ab | ✓ (Vintage-Treue 7): Klötzchenfiguren je Variante, Jungtiere halb so groß, Hirsch mit Geweih | Gangarten, Fressen sichtbar |
| Leiter | Holzleiter und Seilleiter; hineinlaufen klettert, Umschalt hinab; wächst am Ende weiter | Höhe ohne Treppe, der Weg ist sichtbar | ✓ (Leitern): Stock, Seil, Holz, Eisen als Modelle, unterschiedlich schnell, Halt-Regeln, Sturz abgefangen | Kletterhaltung bei Mitspielern |
| Lampe, Wandfackel | Fackel an der Wand; Kerzenhalter, Lampen und Laternen an Boden, Wand oder Decke | Licht dort, wo man es braucht; hält Monster fern | ✓ (Licht): elf Lampen von Kerze bis Gaslaterne und die Wandfackel, Halt nach angeklickter Seite, Flammen auf den Dochten, Symbole aus den Modellen | Lampen löschen und anzünden, Kerzen nachstecken, Glas (noch kein Material) |
| Legenest, Futtertrog | eigene Formen, Inhalt sichtbar | Eier und Futter ablesbar | ✓ Form (Alles bewegt sich, Teil 6): Brettkasten mit Stroh, Wanne auf vier Füßen | Inhalt sichtbar |

### Metall

| Objekt | Aufbau in Vintage Story | Warum so | Stand hier | Nächster Schritt |
|---|---|---|---|---|
| Werkzeugformen | je Metall Sense und Sichel, Spitzhacke und Keilhaue, Schwert verschiedener Bauart | Wahl nach Aufgabe, nicht nur nach Werkstoff | ✓ (Werkzeug-Varianten): je Werkzeug eine zweite Form mit eigener Fähigkeit und eigenem Körper (`ToolForms`, `ToolForm` in `ToolInfo`) | eigene Formen für die Mechanik |
| Erz | vier Güten je Lagerstätte, ergiebiges Erz glitzert stärker | Ergiebigkeit sieht man vor dem Abbau | ✓ (Vintage-Treue 7): Güte als eigener Block (`Ores`), Einsprengsel nach Güte, Güte im Namen | kristallisiertes Erz, Güte als eigene Zeile im Blickziel |
| Tiegel, Gussform | Gussform am Boden mit sichtbarem Füllstand; Tiegel auf der Feuerstelle | Gießen sieht man | ✓ Gussform als Tonform mit Mulde, gefüllt glühend (Alles bewegt sich, Teil 8); Tiegel auf der Feuerstelle als Modell mit Schmelze (Vintage-Treue 6) | Füllstand der Gussform als Modell |
| Rennofen mit Kamin | Ofen aus 8 Feuerziegeln, ein Kamin aus 4 darauf; ein Brand 10 Stunden | Bauwerk aus echten Blöcken | ✓ Struktur aus Blöcken, Feuerziegel, Brand wie VS (Vintage-Treue 6); ✓ Modell: runder Schacht mit Abstichloch, schmaler Kamin (Alles bewegt sich, Teil 6) | Abbrechen gibt Ziegel zurück |
| Zementationsofen | Bauwerk aus Ziegeln um die Kiste | Bauwerk | ✓ Struktur aus Blöcken | — |
| Hochofen | (in Vintage Story nicht vorhanden) Herd unten im Ring aus Feuerziegelmauer, Schacht darüber, Gebläse über die Mechanik, Abstich | Bauwerk aus echten Blöcken | ✓ (Hochofen-Weg B, Teil 2): Struktur aus Blöcken, Gebläse mit Düse, glühender Herd, Gichtflamme oben auf dem Schacht | Erz und Koks im Schacht sichtbar, flüssiges Roheisen am Abstich |
| Frischherd | (in Vintage Story nicht vorhanden) offener Herd mit Wind vom Gebläse | Block mit Flamme | ✓ (Hochofen-Weg B, Teil 3): Block mit Kohlebett, Flamme, Zielwahl im Fenster | Modell mit Rand und Luppe im Herd |
| Koksofen | hohler Würfel 3 × 3 × 3 aus Feuerziegeln, Koksofentür in einer Seite, Kohle liegt in der Mitte, Rauch steigt oben auf | Bauwerk, Fortschritt sichtbar | ✓ (Hochofen-Weg B, Teil 1): Struktur aus Blöcken, glühende Tür, Rauch aus der Mitte | Kohlehaufen sichtbar in der Mitte, Tür mit Richtung |
| Esse, Amboss | eigene Formen; Werkstück liegt sichtbar auf | Schmieden sieht man | Amboss ✓ Modell in vier Richtungen, Werkstück sichtbar und glühend (Amboss-Umbau A); Esse ✓ Modell mit Glutbett und Windloch (Alles bewegt sich, Teil 6) | Werkstück in der Esse sichtbar |

### Welt und Leben

| Objekt | Aufbau in Vintage Story | Warum so | Stand hier | Nächster Schritt |
|---|---|---|---|---|
| Baum | 15 Arten nach Klima, je Art Stamm, Laub, verzweigtes Laub, Samen; ganzer Baum fällt mit dem Beil | Der Wald zeigt das Klima | ✓ (Vintage-Treue 6 und 7): sieben Arten als Tabelle (`Trees.All`, `TreeDef`) nach Jahresmittel, eigene Formen als Lagen (`Trees.Shape`) und Kacheln | übrige Arten, Samen und verzweigtes Laub je Art, Regen als zweite Größe |
| Feldfrucht | Kreuzpflanze, 7 bis 9 Stufen, reif sichtbar | Wachsen ablesbar | Kreuzpflanze mit 4 Stufen je Art, zwölf Arten ganz aus `CropDef`, Wildwuchs mit Klima (`TerrainGenerator.WildCrops`) | mehr Stufen, Kürbis mit Ranke, Reis im Wasser |
| Kleidung | 12 Felder, Wärme nach Zustand, am Spieler sichtbar | Kälte ist eine Gefahr, Kleidung die Antwort | Wärme in den vier Rüstungsfeldern (Vintage-Treue 6), nicht am Spieler sichtbar | eigene Felder, Gerben, Modell |
| Harz, Rohrkolben, Lianen, Pilze | Harz sitzt als Klumpen an einem von hundert Kiefernstämmen und wächst nach; Rohrkolben lassen Stoppeln stehen, erst der zweite Schnitt holt die Wurzel | Was man braucht, sieht man in der Landschaft und kommt wieder her | ✓ (Stoffe aus der Natur): Stand steht in der Blockkennung (`WildStuffs`), das Harz liegt als Auflage auf der Rinde | Pilze nachwachsen lassen, Rohrkolben pflanzen |
| Gegenstand am Boden und in der Hand | Werkzeuge und Dinge aus ihren Pixeln mit Dicke ausgestanzt, Blöcke als kleines Modell; in der Hand sichtbar, holt beim Arbeiten aus | Man erkennt Dinge ohne Fenster | ✓ (Alles bewegt sich, Teil 7): ausgestanzt einen Pixel dick, Blöcke als Würfel oder Modell, Hand mit Ausholen | Hand und Arm bei anderen Spielern |

### Bauen und Einrichten

| Objekt | Aufbau in Vintage Story | Warum so | Stand hier | Nächster Schritt |
|---|---|---|---|---|
| Treppe, Halbblock | eigene Formen je Baustoff, auch kopfüber | Häuser ohne Kästen | ✓: 49 Baustoffe, Ecken von selbst, ohne Springen begehbar | Fachwerk und Dach meißeln |
| Verdichtete und gestampfte Erde | 6 Erde geben 6, 4 Erde und 2 Sand geben 6 helle; daraus gestampfte Erde mit mehreren Schichtmustern | Ein festes Haus am ersten Tag | ✓: zwei Stufen dunkel und hell, vier Muster, Holzstampfer am gesetzten Block, dazu Kalkerde aus dem Fass | — |
| Schornstein | eigener Schornsteinblock | Feuer im Haus braucht einen Abzug | ✓: Block mit rußigem Zug aus 36 Baustoffen, der erste aus verdichteter Erde, Kranz von selbst; gemeißelter Block und Schacht ziehen auch, der Rauch steigt aus der Mündung | — |
| Dach | Schrägen je Deckung mit Ecken und First | Die Deckung zeigt den Stand der Technik | ✓: sieben Deckungen von Erde bis Blech, Grate, Kehlen und Giebel aus den Nachbarn | günstigeres Ziegelmodell |
| Regal, Vitrine, Werkzeugwand | zeigen ihre Dinge als Modelle | Vorrat sehen statt suchen | ✓: Platz nach Blick, Regale wachsen zusammen | — |
| Schild | Text am Block, Farbe aus Kohle | Lager und Türen beschriften | ✓: vier Zeilen, Wand oder Pfosten | größere Schrift bei wenig Text |
| Stuhl, Tisch | Zierde | Eine Stube ist mehr als ein Lager | ✓: zwölf Möbel, Sitzen heilt schneller, Tische wachsen zusammen | — |
| Teppich, Bild, Topf | Zierde, Topf nimmt Pflanzen | Farbe im Haus | ✓: Motive aus gefärbtem Leinen, Töpfe mit Blumen | — |

### Kraft und Maschinen

| Objekt | Aufbau in Vintage Story | Warum so | Stand hier | Nächster Schritt |
|---|---|---|---|---|
| Wasserrad | kleines Rad als Kern, großes in Stufen darum gebaut; dreht nur mit Schaufeln in schnell fließendem Wasser | Wasserkraft braucht Strömung | ✓ (Vintage-Treue 4): 3 × 3 und 5 × 5 in drei Stufen, drehendes Modell | Werte aus Vintage Story, sobald bekannt |
| Windrotor | Holzrotor bis 5 Segelsätze, Eisenrotor bis 10; Segel brechen am Hindernis; Verwirbelung; Wind nach Höhe | Wind braucht Platz und Höhe | ✓ (Vintage-Treue 4): 5 × 5 und 9 × 9, drehendes Modell | Wetterwind statt mittlerem Wind |
| Achse | dünne Holzachse, leitet nur in Längsrichtung; dreht sichtbar | Kraftweg ist sichtbar und gerichtet | ✓ (Vintage-Treue 5): drei Richtungen, nur an den Enden verbunden, dreht; Widerstand 0,02 (Vintage-Treue 6) | Stützen |
| Winkelgetriebe | zwei Zahnräder im rechten Winkel, greift in die Achsen daneben | Ecken im Kraftweg | ✓ (Vintage-Treue 5): 12 Ausrichtungen, greift beim Setzen und richtet sich nach; ✓ Drehrichtung durchs Netz verfolgt (Alles bewegt sich, Teil 3) | — |
| Handmühle | Quern: Bodenstein, Läuferstein mit Griff; von Hand oder über eine Achse von oben oder unten | Mahlen sieht man, Steinzeit ohne Kraft | ✓ (Vintage-Treue 5/6): Modell mit drehendem Läuferstein, von Hand durch Halten, Mahlgut und Mengen wie VS, Blöcke daneben bremsen | — |
| Großes Zahnrad | waagerechtes Rad 3 × 3, Welle senkrecht, Rand greift in Achsen; Übersetzung 5,5 | schnelle Achsen aus langsamer Kraft | ✓ (Vintage-Treue 6): drehendes Modell, Übersetzung in beide Richtungen | Platzprüfung, Teilstücke |
| Verteilergetriebe | eigene Erfindung (in Vintage Story nicht vorhanden): Tellerrad über vier Seitenrädern im Holzgestell | Kraft ohne Übersetzung auf mehrere Maschinen verteilen | ✓ (Alles bewegt sich, Teil 3): sechs Anschlüsse, Drehsinn passend zum Modell | — |
| Bremse | Gestell um die Achse, Rechtsklick zieht an | Netz anhalten | ✓ (Vintage-Treue 6): Gestell mit Backen, hält sofort | allmählich abbremsen |
| Kupplung, Übertragung | Übertragung trennt die Achse, Kupplung daneben verbindet | Maschinen einzeln an- und abschalten | ✓ (Vintage-Treue 6): Kasten mit Ring, Hebel ±30° | Kupplung nach Richtung |
| Hammerwerk | Schwanzhammer: langer Stiel auf einem Lagerbock, Knebel auf der Achse hebt ihn, der Kopf fällt auf den Amboss | Bewegung zeigt Arbeit | ✓ (Alles bewegt sich, Teil 4): neben dem Amboss, Nockenwelle quer, Stiel hebt und fällt je Nocke, Schläge nach Drehzahl; ✓ Greifer, Band, Rutsche und Trichter beschicken und leeren den Amboss davor | — |
| Walzwerk | eigene Erfindung (in Vintage Story nicht vorhanden): Gerüst auf Ziegelsockel, zwei Walzen, Handrad, Zahnräder, Rollgang vorn und hinten | Glühendes verträgt keinen Umweg: Bänder, Greifer und viel Kraft lohnen sich | ✓ (Industrie): fünf Programme, fünf Stiche hin und her, das Stück wird sichtbar flacher und länger | — |
| Drehbank, Hülsenpresse | eigene Erfindung (in Vintage Story nicht vorhanden): Drehbank aus grünem Guss mit Riemen, Spindel und Meißelschlitten; Presse als schwarzer Ständer mit Schwungrad, Stempel und Matrize | Was man bauen kann, hängt an der Genauigkeit der Maschine; das Teil entsteht vor den Augen | ✓ (Werkzeugmaschinen): an der Welle, ohne Fenster bedient, das Werkstück wird mit jedem Durchgang schmaler oder tiefer, Späne fallen in die Wanne | Zahlen im Spiel prüfen |
| Fräsmaschine, Fertigungszentrum | eigene Erfindung (in Vintage Story nicht vorhanden): schwerer Tisch mit Schraubstock und drehendem Fräser; geschlossenes Gehäuse mit Fenster, Lampe und Bedienfeld | Genauer heißt schneller und sparsamer; nur das Fertigungszentrum macht Präzisionsteile | ✓ (Werkzeugmaschinen): mit Strom, Fenster mit Programmen als Bilder, Kanten und Nuten entstehen Abschnitt für Abschnitt | Zahlen im Spiel prüfen |
| Dampfkessel, Dampfleitung | eigene Erfindung (in Vintage Story nicht vorhanden) | Ein Feuer für viele Maschinen; der Druck ist am Manometer ablesbar | ✓ (Industrie): liegender Kessel über zwei Blöcke mit Feuertür, Manometer mit Zeiger, Schornstein und Ventil; gedämmte Leitung mit Flanschen und Bögen, Platten an der Wand | Zahlen im Spiel prüfen |
| Dampfhammer | eigene Erfindung (in Vintage Story nicht vorhanden) | Schmieden ohne Handgriff, für jede Vorlage | ✓ (Industrie): Ständer über dem Amboss, der Bär fällt sichtbar, Funken und Auspuff | Zahlen im Spiel prüfen |
| Heizkörper | eigene Erfindung (in Vintage Story nicht vorhanden) | Ein warmes Haus ohne Strom | ✓ (Industrie): sieben Glieder aus Guss, hängt oder steht, tickt leise | Zahlen im Spiel prüfen |
| Schnitzbock | eigene Erfindung (in Vintage Story nicht vorhanden): schräge Bank auf vier Beinen, ein Klemmholz hält den Stab, Trittbrett darunter | Bogenbau ohne Waffenbank, schon in der Steinzeit | ✓ (Bogenbau): vier Richtungen, nimmt nur frühe Baupläne | Zahlen im Spiel prüfen |
| Trichter, Rutsche | eigene Formen | Weg der Dinge ablesbar | ✓ (Alles bewegt sich, Teil 5): Trichter als Trichter, Rutsche mit schrägem Boden; ✓ (Schritt 6, Teil 2): Rutsche als schräge Rinne ohne Fächer, Dinge rutschen sichtbar darin hinab | — |
| Blasebalg | Bodenbrett, Lederbalg, Deckbrett, Düse zum Ofen | Luft fürs Feuer | ✓ (Alles bewegt sich, Teil 5): vier Richtungen, Düse beim Setzen zum Feuer, atmet neben brennendem Feuer | von Hand treten |
| Sägewerk, Drahtzieherei, Hochofen, Dampfmaschine, Pumpe, Rohre, Förderband, Greifer | eigene Erfindung (in Vintage Story nicht vorhanden) | — | ✓ Kraft nur hinten oder oben (Teil 3); ✓ Modelle mit bewegten Teilen (Teil 5): Sägeblatt, Ziehtrommel, Kolben, Schwungrad, Rollen, Greifarm; ✓ Rohre als runde Rohre mit Muffen nach Nachbarn (Teil 8); ✓ Förderband als Riemen um zwei Achsen mit laufenden Leisten, trägt Spieler (Schritt 6, Teil 1); ✓ Greifer als mechanischer Arm mit Klaue, greift auch lose Dinge (Schritt 6, Teil 3); ✓ Wasser nur an Anschlüssen (Auslauf der Pumpe, Stutzen der Dampfmaschine), Mengen in l/min, Rieselrohr mit Steigrohr und Strahlen (Schritt 6, Teil 4) | — |
| Gleise der Lorenbahn | eigene Erfindung (in Vintage Story nicht vorhanden): Schienen mit Fuß, Steg und Kopf auf Schwellen im Schotter, Nägel, Steigung als Damm aus Bruchstein und Balken | Weg der Dinge ablesbar, Erz und Kohle fahren heim | ✓ (Industrie): Bogen mit Gehrung ohne Lücken, Weiche mit beweglichen Zungen, Hebel mit Gewicht und Laterne, Haltetafel, Prellbock | — |
| Lore, Grubenlok | eigene Erfindung (in Vintage Story nicht vorhanden): Kippkasten aus genietetem Blech auf Achsen; kleine Dampflok mit liegendem Kessel, Wasserkästen, Führerstand und Fahrhebel | Ein Zug, der allein zwischen Grube und Hof pendelt; Ladung, Dampf und Fahrtrichtung sieht man ihm an | ✓ (Industrie): Räder und Treibstangen folgen der gerollten Strecke, Ladung als Haufen in ihrer Farbe, Kupplung mit Kette, Druckmesser, Wasserstand, Laterne, Rauch im Takt | — |

## Umgesetzt in Epoche 7 (Strom)

- **Netz als reine Rechnung:** `PowerGrid` kennt nur Blöcke, Quellen und Verbraucher und gibt zurück, was wo ankommt; der Server sammelt
  vorher ein und verteilt nachher. So lässt sich das Netz ohne Server prüfen, und ein neues Gerät ist nur eine Zahl in `Electrics`.
- **Zustand in der Kennung:** An ist die Kennung + 4. Licht, Modell, Klang und Anzeige folgen daraus, ohne eigene Nachricht.
- **Über das Ziel rechnen, nicht über den Auslöser:** Mehrere Türantriebe an einer Tür streiten nicht, weil einmal je Tür entschieden wird.
  Wer etwas von Hand stellt, geht vor; die Automatik übernimmt erst beim nächsten Anlass.
- **Dahinter statt davor:** Der verkleidete Konstruktionsblock ist wirklich der eingesetzte Block; nur ein Byte daneben merkt sich Rahmen
  und Kabel. Alles, was nach dem Block fragt, stimmt damit von selbst, und nur wer das Kabel sucht, muss das Byte kennen.
- **Suche ohne Leitung:** Das Funkbrett hängt seine Funde an die vorhandene Lagersuche an. Alles dahinter (Einlagern, Entnehmen,
  Herstellen) bleibt ein einziger Weg, und nichts wird doppelt gezählt.

## Umgesetzt im Kochen je Epoche

- **Familie als Tabelle:** Alle Herde teilen sich eine Behälterart (`ContainerKind.Stove`) und eine Feldbelegung; was einer kann, steht
  in `Stoves.Kinds`, und was er nicht hat, ist versteckt. Ein neuer Herd ist eine Zeile, ein Rezept und ein Modell.
- **Fähigkeit je Epoche statt besserer Zahlen:** `HeatsHouse` und `Automatic` gelten ab ihrer Epoche, so behält jede spätere Stufe das
  Frühere von selbst. `Steam` gilt dagegen nur für den Dampfherd: Mit dem Elektroherd kam eine Stufe danach, die
  keinen Dampf braucht.
- **Gemeinsame Kochstelle:** Feuerstelle und Herde rechnen mit derselben Funktion (`TickCookSpot`); Felder und Tempo kommen als
  Parameter.
- **Automatik getrennt vom Kochen:** Sie (`GameServer.StoveRange.cs`) füllt und leert nur Felder, gekocht wird wie von Hand. Nachgelegt
  wird alles oder nichts, erst an Abschriften der Kisten.
- **Glut im Behälter:** Sie ist der kalte Block mit Restzeit (`Timer`), keine eigene Kennung. Wer nach Wärme oder Anzünden fragt,
  schaut deshalb in den Behälter (`EmbersAt`).

## Umgesetzt in Schritt 7 (Meißeln)

- **Form gehört zum Chunk (Teil 1):** Was ein Block an Form hat und was sich nicht als Kennung zählen lässt (4096 Würfel), steht als
  Daten je Blockindex im Chunk (`Chunk.ShapeAt`), nicht in einer eigenen Liste des Servers. So reist es ohne eigene Wege mit dem Chunk
  in die Datei, ins Netz und in den Netzbau; ersetzt man den Block, ist die Form von selbst weg. Die Kennung sagt weiter, was der Block
  ist (gemeißelter Granit, Bau-Muster), die Form nur, welche Würfel stehen. Felder werden nie verändert, nur ersetzt.
- **Seiten einer Form statt Durchrechnen der Würfel (Teile 3 und 4):** Licht und Wasser bleiben auf Blockgröße. Für sie zählt aus der
  Form nur, über welche Seiten ein Hohlraum reicht (`Chiseled.OpenFaces` für Licht: Hohlraum mit zwei Seiten; `WetFaces` für Wasser:
  jede berührte Seite), je Form einmal berechnet und gemerkt. Die Ausbreitung fragt beim Weg über eine Seite nur dieses Bit ab; für
  alle anderen Blöcke sind alle Seiten offen, so rechnet sie dort wie vorher.
- **Zustand neben der Form (Teil 4):** Wasser im gemeißelten Block steht als zweite Tabelle je Blockindex im Chunk (`Chunk.WaterAt`),
  verschwindet mit der Form und reist mit ihr (Format 4, `ChiselShapeMsg.Water`). Die Kennung bleibt die des gemeißelten Blocks.

## Umgesetzt in Schritt 6 (Fördern und Rohre)

- **Teil an der Leitung statt eigener Block (Lagerbrett an der Leitung):** Was an einer Leitung sitzt (wie Terminals an Kabeln in
  Modpacks), ist die Leitung selbst mit einer eigenen Kennung je Teil und Seite (`StorageParts`); Netz und Fenster fragen weiter nur
  die Stufe. Abbauen nimmt erst das Teil ab. Lagerbrett, Lagerzugang und Lagermelder sitzen so an der Leitung; ihre Regeln
  liest der Server über `StorageParts.Base` als die des alten Blocks, nur was von der Seite abhängt (Vorrat), fragt die Seite.

- **Eine Rechnung für Bild, Server und Spieler (Teil 1, Förderband):** Was sich mit der Welle bewegt und etwas mitnimmt, leitet seine
  Geschwindigkeit nur aus der Drehzahl ab, in einer Regelklasse im Kern (`Belt`). Der Zeichner bewegt die Leisten damit, der Server die
  Gegenstände (`_spin` aus `PowerNet.Speeds` wie im Spiel), das Spiel den Spieler (`PlayerBody.Ground`). So läuft nie etwas schneller als
  das, was man sieht. Wiederkehrende Muster, die in eine Richtung laufen, sind `DriveKind.Run` mit ganzzahliger Wiederholung je Umdrehung.
- **Dinge sichtbar bewegen statt in Fächer stecken (Teil 2, Rutsche):** Wo etwas in der Wirklichkeit sichtbar wandert, bleibt es ein
  Gegenstand in der Welt und wird geführt (`ServerEntity.InChute`, die Fallrechnung ruht), statt in unsichtbare Fächer zu wandern. Die
  Form, auf der es liegt, steht einmal im Kern (`Chutes.Floor`); Modell und Server lesen sie, ein Test prüft, dass beide übereinstimmen.
- **Anschlüsse für Wasser wie für Kraft (Teil 4):** Was eine Leitung annimmt, steht einmal im Kern (`WaterNet.Ports`, wie
  `PowerNet.Ports`); Server, Zeichnen und Setzen fragen nur `Connects`. Ein sichtbarer Stutzen im Modell gehört an genau diese Seite,
  ein Test prüft beides zusammen.
- **Bewegte Teile mit halber Übersetzung (Teil 3, Greifarm):** Der Zeichner zählt den Wellenwinkel über zwei Umdrehungen, damit `Ratio` 0,5
  den ganzen Weg schafft; wer eine andere gebrochene Übersetzung braucht, muss den Umbruch mitprüfen.

## Umgesetzt im Hochofen-Weg B

- **Bauwerk mit Behälter in einem Randblock (Teil 1, Koksofen):** Der Behälter sitzt im Block, mit dem der Spieler umgeht (die Tür),
  nicht in einem unsichtbaren Kern. Die Form prüft der Server vom Behälter aus (`CokeOvenShape`: hohle Mitte suchen, fehlende Blöcke
  zählen und im Fenster nennen). Hängt eine Wirkung am Bauwerk statt am Block (Rauch oben aus der Mitte), rechnet eine eigene Funktion
  im Kern die Stelle aus der Welt aus (`Flames.CokeOvenSmoke`); `Flames.Of` bleibt eine reine Liste je Block.
- **Bauwerk mit Behälter im Kern und Zugang am Rand (Teil 2, Hochofen):** Liegt der Behälter innen (der Herd), führt ein eigener
  Randblock hinein (Abstich), so wie die Ofenklappe in die Zementierkiste: `UseHatch` und `Ignite` suchen vom Randblock aus den
  Nachbarn mit der passenden Behälterart. Eine Maschine, die nur für ein Bauwerk arbeitet (Gebläse), will Kraft über
  `WantsPower` nur, solange das Bauwerk sie braucht, und das Bauwerk fragt die Kraft am Maschinenblock ab (`RatioAt(blower)`).
  Wird ein alter Block umgedeutet (Hochofen → Gebläse), bleiben Kennung und Richtungsgruppe, damit alte Welten laden.
- **Neue Formen und Ersatzzutaten (Teil 3, Gusseisen):** Formen hinter den acht ersten (Amboss, Topf, Zahnrad, Rohr) stehen in einer
  Tabelle `Metals.ExtraMolds` mit ungebrannter und gebrannter Kennung; `RawMold`, `Mold`, `MoldOf`, `IsRawMold` und `FiredMold`
  lesen sie. Ein neues Metall nur zum Gießen (Gusseisen) bekommt einen Wert in `Metal` hinter den Barrenmetallen (`MetalCount`
  bleibt), damit es keine Barrenkennung braucht. Gleichwertige Zutaten laufen über eine Gruppe in `Recipes` (`AnyGear` wie `AnyLog`):
  `Accepts`, `Canonical`, `Variants` und `IngredientName` kennen sie, die Rezepte selbst bleiben unverändert.
- **Ziel im Fenster (Teil 3, Frischherd):** Eine Auswahl im Behälterfenster ist ein `SettingKey` mit Wert in `BlockContainer.Setting`,
  die Knöpfe stehen in `RefreshContainerExtras`; der Knopftext trägt die Beschriftung selbst (kein eigenes Etikett in der Reihe).

## Umgesetzt im Umbau „Alles bewegt sich“

- **Probelauf neben dem Spielen (Teil 1):** Maus nie direkt über `Input.MouseMode`, sondern über `MouseCapture`; Eingaben des
  Probelaufs tragen `MouseCapture.ProbeDevice`, jede Eingabe-Methode beginnt mit `if (!MouseCapture.Accepts(e)) return;`.
  Den Probelauf immer mit `start.ps1 -Probe -ProbeDir …` starten, nie Godot direkt; `-Only Schritt` für einzelne Schritte.
- **Bewegte Wirkung an einem Block (Teil 2):** Was sich bewegt, aber keine Form hat (Flammen, Glut, Rauch, Funken), steht als Liste
  im Kern (`Flames.Of`), damit Tests es prüfen können; das Spiel zeichnet es in einem eigenen Zeichner nach dem Muster des
  Rotor-Zeichners (Chunk geladen, entladen, Block geändert, Ursprung verschoben). Shader im Code als Zeichenkette, keine Texturdateien.
- **Maschine mit einem Anschluss (Teil 3):** Eine Maschine nimmt Kraft an genau einer Seite an (hinten oder oben) und reicht nichts
  weiter. Die Seite steht in `PowerNet.MachinePorts`; am Modell weicht der Körper dort zurück und ein Lager mit Wellenstummel zeigt sie
  (`Models.Machines`). Braucht eine Maschine mit vier Richtungen neue Kennungen, kommen sie ans Ende (`MachineFacings`) und überall wird
  `Facings.Base(id)` gefragt. Verteilt wird mit dem Verteilergetriebe, nicht über Maschinen.
- **Drehsinn statt Vorzeichen am Teil (Teil 3):** Jedes neue drehende Teil sagt in `PowerNet.PortSign`, wie es um den Pfeil jeder
  Anschlussseite dreht, und baut seine `SpinPart`s so, dass +Z zur Seite zeigt. Das Netz rechnet den Drehsinn (`Turning`), der
  Zeichner dreht danach. Ein Test prüft an jeder Verbindung „beide Seiten entgegengesetzt“; ein neues Zahnradteil muss das bestehen,
  und sein Modell muss so greifen, wie `PortSign` es sagt (Tellerrad oben → Seitenräder gegenläufig).
- **Bewegung aus dem Wellenwinkel (Teil 4):** Was sich nicht dreht, aber von einer Welle bewegt wird (Hammerstiel, später Kolben,
  Sägeblatt), bekommt eine reine Funktion im Kern (`HelveMotion.Lift(Winkel)`); das Spiel nimmt den Winkel aus dem Rotor-Zeichner,
  der Server zählt Arbeitstakte aus derselben Drehzahl (`PowerNet.Speeds`). So laufen Bild und Spielwirkung im selben Takt, und ein
  Test prüft die Funktion ohne Fenster. Modelle mit Richtung werden im lokalen Rahmen gebaut (+Z nach vorn) und mit `Lay` gelegt.
- **Feste Form statt Kasten (Teil 6):** Öfen, Behälter und Kleinteile stehen in `Models.Props.cs` (`PropBlock`), aus den Kacheln, die
  der Block schon hatte; der Auswahlkasten (`Box`) bleibt und ist die Obergrenze. Wo ein Zeichner etwas auf das Modell setzt (Glut,
  Lampenflamme), steht die Höhe als Konstante neben dem Modell (`ForgeBed`, `LampWick`), und `Flames` nimmt sie. Runde Körper sind zwei
  Kästen, einer um 45° gedreht. Ein Test prüft, dass alle Ecken, auch gedrehter Teile, im Block bleiben.
- **Gegenstände in 3D (Teil 7):** Die Form eines Gegenstands kommt aus dem Kern (`Models.Item`, `Models.LookOf`), damit ein Test
  sie ohne Fenster prüft; das Spiel baut daraus einmal je Gegenstand ein Netz (`ItemMeshes`) mit dem Block-Material. Licht je Stück
  kommt über den Shader (`instance uniform item_light`), nicht über neue Netze. Neue Dinge brauchen nichts weiter: ein Bild mit
  durchsichtigem Rand wird ausgestanzt, ein Block nimmt sein Modell. Modellteile mit Drehung, die mit `Lay` in eine Richtung gelegt
  werden, drehen ihren Drehpunkt und ihre Achse mit (vorher kippte das Rutschenbrett um die Blockecke; der Test prüft jetzt alle
  Ecken mit Drehung).
- **Kein Flimmern:** Modelle werden einfach aus Kästen gebaut, auch wenn Flächen zusammenfallen (runder Körper aus zwei Kästen,
  Kranzstücke, die überlappen); `Models.Separate` rückt solche Flächen beim Bauen um 0,1 px ein. Ein neuer Ort, an dem Modelle
  entstehen, muss durch `Separate` laufen, Teile, die getrennt gezeichnet werden, mit den Flächen der anderen (`FacesIn`).
  `FlickerTests` prüft alle Modelle am fertigen Netz. Was in den Nachbarblock ragt, ist dünner als das, worauf es trifft.
- **Form nach Nachbarn (Teil 8):** Was sich mit Nachbarn verbindet (Rohre, Leitungen, Zaun), ist `RenderKind.Pipe`: welche Seiten
  verbinden, sagt allein `BlockRegistry.PipeConnects`; daraus macht `Models.ConnectMask` eine Maske und `Models.Connected` ein Modell
  (zwischengespeichert je Block und Maske). Ein neuer verbindender Block braucht nur eine Zeile in `PipeConnects` und einen Fall in
  `Connected`. Der Test geht alle 64 Masken durch. Beschläge an einem Blatt am Blockrand (Tür) stehen nur zur Innenseite über.
- **Angetriebener Teil (Teil 5):** Neues Bewegtes an einer Maschine ist ein Eintrag in `Models.Driven` (Kästen, Art, Achse,
  Drehpunkt, Ausschlag, Übersetzung), kein eigener Code im Zeichner. Der feste Teil steht im Chunk-Netz, der bewegte nur im Zeichner;
  beide im selben lokalen Rahmen. Ein Test fährt jede Stellung ab und prüft, dass nichts aus dem Block ragt (das fand ein zu großes
  Sägeblatt, einen verkehrt klappenden Blasebalg und einen Kolben, der in die Achse darüber stieß). Was ohne Welle läuft (Blasebalg),
  bekommt im Zeichner eine eigene Geschwindigkeit aus seiner Umgebung.
- **Gegenstand in einer Hand (nach Teil 8):** Wo ein Gegenstand an einer Figur hängt, wird sein Griffpunkt im Bild genannt
  (Werkzeug: Stiel unten links, Flaches: unteres Ende, Block: Mitte) und genau auf die Hand gelegt, statt Winkel und Versatz
  durch Probieren zu suchen. Was andere Spieler sehen sollen, meldet der Server nur bei Änderung (`HeldSent`) und beim Beitreten.
  Im Probelauf tritt ein zweiter Spieler mit `GameClient.Connect` dem eingebauten Server bei; seine Nachrichten holt
  `GetTree().ProcessFrame` jedes Bild ab.
- **Licht prüfen (nach Teil 8):** Ob etwas zu hell oder zu dunkel wirkt, wird gemessen, nicht geschätzt: Der Probelauf `NightModels`
  stellt Modelle neben volle Blöcke, rechnet die Blockmitte mit `Camera3D.UnprojectPosition` auf das Bild und vergleicht, wie viel
  der Mittagshelligkeit um Mitternacht bleibt (frei, unter Dach, mit Fackel dahinter). So zeigte sich, dass der Fehler nur neben
  Lichtquellen auftrat. Ein Test vergleicht das Licht im Netz mit der Regel für volle Blöcke im selben Lichtfeld, nicht mit einem
  vollen Block an derselben Stelle (der hält selbst Licht auf).

## Umgesetzt im Amboss-Umbau

- **Amboss als Modell (Teil A):** Ein Block mit vier Richtungen, dessen erste Kennung schon vergeben war, bekommt eine kleine
  eigene Hilfe (`Anvils`) statt `Facings`; das Modell wird für Norden gebaut und mit `Anvils.TurnRect` gedreht. Was auf einem
  Block liegt und sich oft ändert (Würfel, Temperatur), meldet der Server über eine eigene Nachricht mit Vergleich, das Spiel
  zeichnet es in einem eigenen Zeichner, nicht im Chunk-Netz.
- **Nebenhand und Zange (Teil B):** Ein weiteres Feld am Spieler, das nicht vom Aufsammeln gefüllt werden soll, bekommt wie die
  Rüstung ein eigenes Feld in der Sitzung, ein Feld im Inventar-Paket, einen `SlotArea`-Wert und einen Eintrag in `PlayerData`;
  alles, was jede Sekunde am Spieler wirkt (Abkühlen, Abnutzung der Zange), hängt an `TickHeat`.
- **Heißes nehmen** (`Scorch` in `GameServer.Tongs.cs`): Eine neue Stelle, an der ein Spieler etwas an sich nimmt, gibt es ihm einfach; `Scorch` läuft nach
  jeder Nachricht und in jedem Takt und lässt Heißes ohne Zange fallen. Wer in der Welt mit dem Stück in der Hand hantiert, fragt `Gripped(s)` statt des
  gewählten Felds, dann geht es auch mit der Zange in der Haupthand.
- **Werte eines Werkzeugs** fragt man mit dem ganzen Stück (`ItemRegistry.Tool(ItemStack)`, `ItemRegistry.Durability(ItemStack)`), sonst geht das Härten
  verloren.
- **Arbeiten an einem Block in der Welt (Teil C):** Statt eines Fensters zielt das Spiel selbst auf Teile eines Blocks
  (`AnvilWork.Pick`, Strahl gegen ein kleines Raster, gegen die Blockrichtung zurückgedreht) und schickt nur die Aktion mit
  Position; der Server prüft Reichweite und meldet den neuen Stand sofort über die Block-Nachricht an alle. Ein Fenster bleibt
  nur für eine Auswahl (Vorlage), Moduswahl über ein kleines Tastenmenü (F), das Ziel zeigt der Zeichner als Umriss.
- **Stufen eines Blocks mit Richtung (Teil D):** Je Stufe vier neue Kennungen am Ende (`Make(Stufe, Richtung)`, `Tier`, `Facing`,
  `Base` für Gegenstand und Abbau-Ergebnis); die alte Kennung behält die höchste Stufe, damit alte Welten nichts verlieren.
  Eine Gussform mit eigener Kennung kommt ans Ende von `MoldShape`, bleibt aber außerhalb von `ShapeCount`.

## Umgesetzt in Vintage-Treue 7

- **Feldfrüchte und Baumarten (Teil 1):** Baumarten ganz als Daten (`TreeDef` in `Trees.All`: Kennungen, Klima, Gewicht, Stammlänge;
  die Form als Lagenliste je Art), damit eine neue Art nur eine Zeile, eine Lagenliste, drei Blöcke und drei Bilder braucht.
  Wer nach Stamm oder Laub fragt, fragt `Trees` (Regel 5), nie eine feste Kennung. Sechs Feldfrüchte nur über `CropDef`
  und eine Zeile Wildwuchs je Art.
- **Erzgüten und Waschpfanne (Teil 2):** Güte als eigener Block je Erz (`Ores.Block`, `Ores.Of`), nicht als Zusatzwert im
  Block: so bleibt der Chunk ein Feld aus Kennungen, und Abbau, Bild und Name hängen nur an der Kennung. Neue Blöcke immer
  am Ende von `Defs` anhängen (`BlockRegistry.Get` greift nach Kennung). Die Fundtabelle der Pfanne ist Daten (`Panning.Table`).
- **Herden und Nachwuchs (Teil 3):** Vermehrung als Daten (`LivestockDef`: Tragzeit, Wurf, Pause, Portionen, Wachsen, Futter, Klima),
  eine neue Art braucht nur eine Zeile, eine Zeile in `Creatures`, eine Herdenzusammensetzung und ein Modell. Varianten wie beim
  Huhn (Weibchen, Männchen, Jungtiere) in einem Byte, damit Speichern, Netz und Bild gleich bleiben. Herden über eine Kennung,
  nicht über Verweise zwischen Tieren (überlebt Laden und Entfernen einzelner Tiere).
- **Öllampe und Türen (Teil 4a):** Eine neue Tür ist nur ein weiterer Block mit 16 Zuständen (`DoorStates`) und eine Zeile in
  `Doors.IsDoor`/`Base`; neue Tonformen hinten an `Workpieces` anhängen, damit gespeicherte Werkstücke ihre Vorlage behalten.
- **Fass (Teil 4b):** Flüssigkeit als Gegenstand in einem versteckten Feld (Stückzahl = Liter): Speichern, Netz und Trichter
  bleiben unverändert. Fassrezepte sind Daten (`Barrels.All`); ein neues braucht nur eine Zeile.
- **Blasenstahl (Teil 4c):** Ein Zwischenstück, das am Amboss nur gereinigt wird, ist eine Schmiedevorlage mit eigenem
  Eingang (`FromBlister` wie `FromBloom`) und eigener Starthöhe; Mengen und Dauer des Ofens bleiben Regeln in `Smithing`.

## Umgesetzt in Vintage-Treue 6

- **Welt und Leben (Teil 4):** Baumarten als Daten (`TreeKind`, `Trees.Shape`, Klima über `TerrainGenerator.MeanTemperature`),
  Feldfrüchte ganz aus `CropDef` (Ernte, Mittel, Streuung; kein eigener Zweig je Art mehr nötig), Stämme als Rezeptgruppe
  (`Recipes.AnyLog`), Körpertemperatur als reine Regel in `Vitals` (Regel 5), der Server liefert nur Luft, Raum, Feuer und Kleidung.
- **Metall nach Vintage Story (Teil 3):** Feuerton als zweiter Formstoff (Regel 5: `Workpieces.IsClay` und `Material` statt fester
  Tonprüfung), Feuerziegel als eigener Ziegelstapel am Boden (Regel 3), Rennofen und Tiegel mit den Mengen und Zeiten aus Vintage Story
  als reine Regeln in `Smithing` und `Casting`.
- **Kraft vertiefen (Teil 2):** großes Zahnrad, Bremse, Übertragung und Kupplung nach dem Muster: Zustand und Richtung in der Kennung
  (Regel 2), Gestelle als Quader im Chunk-Netz, die Achsen darin drehen im Zeichner (Regeln 3 und 4), Übersetzung, Widerstand und
  Mühlen-Nachbarn als reine Regeln in `PowerNet` und `Mechanics` (Regel 5). Drehzahl je Teil statt je Netz (`PowerNet.Speeds`).
- **Anzeige statt Kennung für Stücke** (Ausnahme zu Regel 2): `GameServer.DisplayOf` sagt, was ein Behälter zeigt (Abgestelltes und
  Brenngrube: die vier Plätze; Feuerstelle: Topf, Tiegel oder was am Spieß steckt). Der Server vergleicht alle 5 Ticks, meldet
  Änderungen allen Spielern und schickt beim Betreten alles Gezeigte. Das Spiel zeichnet es im `DisplayRenderer` (Regel 4: eigenes
  Netz je Block, neu nur bei anderem Inhalt, Block oder Licht).
- **Stücke aus Quadern** (Regel 3): Topf, Tiegel, Schüssel, Waschpfanne, Gussform, Vorratsgefäß und Ziegel haben eigene Formen; roh
  grau (Tonkachel), gebrannt rötlich (`TileFiredClay`), gefüllt mit Mahlzeit oder Schmelze. Je Viertel ein Stück, große Stücke allein
  in der Mitte. Auf der Feuerstelle steht der Topf etwas größer oben auf dem Holzzelt.
- **Brenngrube in Schichten:** Graswall, Stöcke, vier Scheite, brennend verkohlt mit Flammen; die Ware steht darin und ragt heraus.
- **Feuerholzstapel nach Menge** (Regel 2): acht Kennungen, je vier Scheite eine Lage. Der Server zieht den Block nach, sobald sich
  die Menge ändert (`Piles.Block`).

## Umgesetzt in Vintage-Treue 5

- **Anschlüsse statt Berühren:** Jeder Kraftteil sagt, an welchen Seiten er Kraft annimmt (`PowerNet.Ports`): Achse an den Enden,
  Winkelgetriebe an zwei Seiten im rechten Winkel, Rad und Rotor entlang ihrer Achse, Handmühle oben und unten, eigene Maschinen
  ringsum (seit „Alles bewegt sich“ Teil 3 nur hinten oder oben). Verbunden ist, was an der gemeinsamen Seite beide Anschlüsse hat. *Warum:* So ist der Kraftweg wie in Vintage Story
  gerichtet und sichtbar, und Server und Spiel lesen ihn aus denselben Blöcken.
- **Ausrichtung als Kennung** (Regel 2): drei Achsen, zwölf Getriebe. Die Achse folgt dem Blick, das Getriebe den Nachbarn.
- **Alles Drehende in einem Zeichner** (Regel 4): Räder, Rotoren, Achsen, Getriebe und Läuferstein kommen aus `Models.Spinning`
  als Teile mit Richtung; ein Netz dreht mit einer Geschwindigkeit.
- **Handmühle:** fester Bodenstein im Chunk-Netz, drehender Läuferstein im Zeichner; Halten der rechten Maustaste oben mahlt von Hand.

## Umgesetzt in Vintage-Treue 4

- **Wasserrad:** Der Block ist die Nabe mit Achse X oder Z. Das kleine Rad reicht 1,5 Blöcke weit (3 × 3): 8 Speichen je Seite,
  12 Kranzstücke und 12 Schaufeln. Mit Brettern wird es in drei Stufen zum großen Rad ausgebaut (5 × 5): Speichen, Radkranz,
  Schaufeln. Es dreht nur, wenn Schaufelfelder des äußeren Rings in fließendem Wasser liegen, und steht still, wenn etwas Festes
  in seinem Feld ist.
- **Windrotor:** Ein Holzrotor nimmt bis zu 2 Segelsätze (5 × 5), ein großer Eisenrotor bis zu 4 Sätze großer Segel (9 × 9).
  Große Segel sind breiter und haben einen Randholm. Jeder Satz besteht aus 4 Segeln und verlängert die Flügel um einen Block.
  Die Kraft hängt von den Sätzen, vom mittleren Wind und von der Höhe ab. Der Rotor braucht freien Himmel, und ein zweiter Rotor
  in der Nähe halbiert seine Kraft. Ist etwas im Weg, brechen die Segel und fallen herunter.
- **Feuerstelle:** Grasmatte, dann ein Scheit nach dem anderen, bis vier Scheite ein Zelt bilden. Fertig liegt sie auf einem
  Aschebett. Brennend hat sie verkohlte Scheite und gekreuzte Flammen, als Glut ein glimmendes Bett mit Stummeln.
