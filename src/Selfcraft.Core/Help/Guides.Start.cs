using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Players;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    /// <summary>Werkzeugstufen: Material und was man damit zum ersten Mal abbauen kann (geprüft in <c>BlockInfoTests</c>).</summary>
    public static readonly string[] ToolTiers =
    [
        "Stufe|Material|Neu damit",
        "1|Stein, Feuerstein|Stämme (Beil)",
        "2|Kupfer|alle Gesteine und die Erze darin (Spitzhacke)",
        "3|Bronze|Hämatit, Limonit, Magnetit, Steinkohle, Anthrazit, Bleierze, Pyrit, Borax, Quarz mit Silber, Zinnobererz, Olivingestein, Graphitgestein, Flussspatgestein, Peridotgestein",
        "4|Eisen|Golderz, Nickelerz, Rhodochrositgestein, Diamantgestein, Smaragdgestein, Meteorit",
        "5|Stahl|Chromerz, Ilmeniterz",
    ];

    /// <summary>Sekunden je Stoff und Werkzeug, gerechnet wie im Spiel (<see cref="BlockDrops.BreakSeconds"/>).</summary>
    public static string[] DigTimes()
    {
        string Row(string name, ushort block, ushort stone, MetalTool tool)
        {
            var def = BlockRegistry.Get(block);
            string Took(ushort item)
            {
                double s = BlockDrops.BreakSeconds(def, item == 0 ? null : ItemRegistry.Tool(item));
                return double.IsInfinity(s) ? "–" : s.ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("de-DE")) + " s";
            }
            var metals = new[] { Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel }.Select(m => Took(Items.Metals.Tool(m, tool)));
            return string.Join("|", new[] { name, Took(0), stone == 0 ? "–" : Took(stone) }.Concat(metals));
        }
        return
        [
            "Stoff|Hand|Stein|Kupfer|Bronze|Eisen|Stahl",
            Row("Sand (Schaufel)", BlockIds.Sand, ItemIds.StoneShovel, MetalTool.Shovel),
            Row("Erde (Schaufel)", BlockIds.Dirt, ItemIds.StoneShovel, MetalTool.Shovel),
            Row("Kies (Schaufel)", BlockIds.Gravel, ItemIds.StoneShovel, MetalTool.Shovel),
            Row("Ton (Schaufel)", BlockIds.Clay, ItemIds.StoneShovel, MetalTool.Shovel),
            Row("Stamm (Beil)", BlockIds.Log, ItemIds.StoneAxe, MetalTool.Axe),
            Row("Kreide (Spitzhacke)", Rocks.Chalk, 0, MetalTool.Pickaxe),
            Row("Kalkstein (Spitzhacke)", BlockIds.Limestone, 0, MetalTool.Pickaxe),
            Row("Granit (Spitzhacke)", BlockIds.Granite, 0, MetalTool.Pickaxe),
            Row("Basalt (Spitzhacke)", BlockIds.Basalt, 0, MetalTool.Pickaxe),
            Row("Kupferkies (Spitzhacke)", BlockIds.CopperOre, 0, MetalTool.Pickaxe),
            Row("Hämatit (Spitzhacke)", BlockIds.IronOre, 0, MetalTool.Pickaxe),
        ];
    }

    private static IEnumerable<LexiconPage> StartPages()
    {
        double pace = WorldRules.WalkPace(Rules);
        string blade = ItemRegistry.Get(ItemRegistry.Head(FlintHead.Blade)).Name;
        string axeHead = ItemRegistry.Get(ItemRegistry.Head(FlintHead.Axe)).Name;

        yield return new LexiconPage("guide:steuerung", Start, "Steuerung",
        [
            P.Text("Alle Tasten auf einen Blick. Was ein Klick tut, hängt davon ab, was du in der Hand hast und worauf du blickst."),
            P.Text("In den Einstellungen unter „Tasten“ legst du sie um. Hier steht, was gerade gilt."),
            P.Text("Mit einem Gamepad stehen hier seine Knöpfe; was sie in Fenstern tun, sagt die Seite „Gamepad“."),
            P.Heading("Laufen"),
            P.Table(
                "Taste|Wirkung",
                "~forward~ ~left~ ~back~ ~right~|laufen",
                "Maus|umschauen",
                "~jump~|springen; im Wasser aufsteigen",
                "~sprint~ halten|rennen",
                "~sneak~ halten|schleichen (man fällt nicht von Kanten); mit einem Schild in der Nebenhand: blocken",
                "~sit~|auf den Boden setzen und wieder aufstehen; wer losläuft, steht auch auf"),
            P.List(
                $"Gehen {PlayerBody.WalkSpeed * pace:0.#}, Rennen {PlayerBody.SprintSpeed * pace:0.#}, Schleichen {PlayerBody.SneakSpeed * pace:0.#} Blöcke je Sekunde. Im Wasser bist du nur gut halb so schnell.",
                "Halbe Stufen steigst du ohne Sprung. Auf ganze Blöcke musst du springen.",
                "Aus dem Wasser ans Ufer: ~jump~ halten und gegen die Kante laufen.",
                $"Ein Sturz tiefer als {Vitals.SafeFallDistance:0.#} Blöcke tut weh: Jeder Block darüber kostet {Vitals.FallDamagePerBlock:0.#} Leben, und Rüstung hilft nicht. Wasser und Leitern fangen dich ab.",
                "Leitern: dagegenlaufen oder ~jump~ zum Klettern, ~sneak~ zum Hinabsteigen.",
                "Mit „Rennen per Antippen“ (Einstellungen, „Steuerung“) reicht ein Tipp auf ~sprint~: Du rennst, bis du stehen bleibst oder noch einmal tippst. „Schleichen per Antippen“ macht dasselbe mit ~sneak~."),
            P.Heading("Maus"),
            P.Table(
                "Taste|Wirkung",
                "~attack~ halten|Block abbauen; was herausfällt, sammelst du beim Darüberlaufen ein",
                "~attack~ auf Tier oder Monster|schlagen",
                "~attack~ am Werkstück, am Amboss, mit Meißel|klopfen, formen, schmieden, meißeln",
                "~use~|Block setzen; Tür, Truhe oder Station öffnen; Gegenstand benutzen; Trauben pflücken",
                "~use~ halten|reife Beeren pflücken, mit dem Messer Stecklinge schneiden, essen und trinken, sich oder andere Spieler verarzten, anzünden, Kadaver ausnehmen, melken, Waschpfanne auswaschen, Handmühle drehen, Obst pressen, Bogen spannen, Schusswaffe laden und anlegen",
                "~wheel~|Feld der Schnellleiste wählen"),
            P.Text("Abbauen und Bauen reichen etwa 5 Blöcke weit."),
            P.Text("Hältst du beim Benutzen zugleich die Taste zum Rennen (~sprint~), legst oder nimmst du mehr auf einmal; der Eimer schöpft und füllt dann nur einen Liter. Auf den Boden gießt er nur mit dieser Taste, und dann alles."),
            P.Heading("Schleichen und Rechtsklick"),
            P.Text("Beim Schleichen (~sneak~ halten) wirkt Benutzen (~use~) anders:"),
            P.List(
                "Eichensamen auf Erde: pflanzen.",
                "Trockengras oben auf festen Boden: eine Feuerstelle beginnen.",
                "Feuerholz oben auf festen Boden: einen Holzstapel anlegen.",
                "Töpferware, Kochtopf und fast alles andere, was kein Block ist, auf den Boden: abstellen, bis zu vier je Block, dort, wohin du zeigst. Rechtsklick nimmt es wieder auf.",
                "Was sich stapeln lässt (Barren, Ziegel, Stöcke, Leder, Steine, Kohle, Erz …), auf den Boden: einen Haufen beginnen. Mit ~sprint~ legst und nimmst du mehr auf einmal, siehe Haufen und Ablagen am Boden.",
                "Werkzeug, Waffe, Schild oder Angel an die Seite eines Blocks: anlehnen.",
                "Tasche oder Rucksack auf den Boden: abstellen. An einer stehenden Tasche mit leerer Hand: samt Inhalt aufnehmen.",
                "An Feuerstelle, Herd, Brenngrube oder Holzstapel mit etwas in der Hand: hineinlegen statt öffnen.",
                "An der Esse mit Holzkohle oder einem Stück Metall: hineinlegen; mit leerer Hand das Stück herausnehmen.",
                "An der Obstpresse mit leerer Hand: Eimer oder Früchte herausnehmen.",
                "Sonst an Truhen, Türen und Stationen: den Block aus der Hand daneben setzen, statt zu öffnen.",
                "Auf einen Karren: anspannen oder abspannen."),
            P.Heading("Tasten"),
            P.Table(
                "Taste|Wirkung",
                "~slots~, ~wheel~|Feld der Schnellleiste wählen (~slot10~ ist das zehnte)",
                "~bags~|einen Taschenplatz wählen, um die Tasche hinzustellen oder wegzuwerfen",
                "~inventory~|Inventar und Herstellen; ~inventory~ oder Esc schließt",
                "~character~|Charakterfenster; ~character~ oder Esc schließt",
                "~drop~|einen Gegenstand wegwerfen; ~dropstack~ den ganzen Stapel",
                "~swaphands~|gewähltes Feld der Schnellleiste mit der Nebenhand tauschen",
                "~toolmode~|am Werkstück (Ton, Stein, Bogenholz) und mit dem Hammer am Amboss: wählen, wie du arbeitest; mit Meißel: Würfelbreite; mit einer Schusswaffe: umbauen; vor dem Regal: das Stück drehen",
                "~headlamp~|Stirnlampe an oder aus",
                "~reload~ halten|Schusswaffe laden",
                "~unload~|Schusswaffe entladen",
                "~firemode~|Schusswaffe: Einzelschuss oder Dauerfeuer, wenn sie beides kann",
                "~gunlamp~|Waffenlampe an oder aus",
                "~mark~|einen Marker auf die Karte setzen: auf das, was du anschaust, sonst dort, wo du stehst",
                "~lexicon~|dieses Lexikon",
                "~macros~|das Fenster für Makros",
                "~map~|große Karte; ~map~ oder Esc schließt",
                "~minimap~|kleine Karte oben rechts an oder aus",
                "~infoboard~|Info-Tafel an oder aus",
                "~chat~ oder ~chatalt~|Chat",
                "~chatwindow~|Chat auf und zu",
                "~command~|Chat gleich für einen Befehl öffnen",
                "~clientcommand~|Chat für einen Befehl, der auf deinem Rechner bleibt",
                "~flymode~, ~flyslower~, ~flyfaster~|im Kreativmodus: Flugart wechseln, langsamer, schneller (Seite „Kreativmodus“)",
                "Esc|Pause; schließt offene Fenster"),
            P.Heading("Ansicht und Bild"),
            P.Table(
                "Taste|Wirkung",
                "~camera~|Kamera durchschalten: aus den Augen, von außen, von oben",
                "~zoomin~ ~zoomout~|in der Außenansicht näher heran und weiter weg",
                "~hideui~|Oberfläche aus- und einblenden",
                "~coordinates~|Koordinaten und Himmelsrichtung, wenn die Welt sie erlaubt",
                "~blockinfo~|Angaben zu dem, was du anschaust",
                "~hints~|unter dem Fadenkreuz steht, was die Tasten hier tun; ab Werk aus",
                "~debug~|Anzeigedaten wie Bildrate und Position",
                "~fullscreen~|Vollbild oder Fenster",
                "~screenshot~|Bildschirmfoto in deinen Bilderordner unter „Selfcraft“",
                "~bigscreenshot~|Foto in doppelter Auflösung, ohne die Oberfläche",
                "~photomode~|Fotomodus, siehe dort"),
            P.Text("Außen steht die Kamera nie in einem Block: Ist hinter dir eine Wand, rückt sie heran. Gezielt wird weiter auf das, was das Fadenkreuz zeigt; was die Figur nicht sieht oder nicht erreicht, bleibt außen vor. Von oben hebst und senkst du mit der Maus nur, wohin du zielst."),
            P.Heading("Freier Mauszeiger"),
            P.Text("Solange du ~mousefree~ hältst, ist der Mauszeiger frei und die Kamera steht still. Alles zielt dann auf den Zeiger statt auf die Bildmitte; die Reichweite bleibt gleich. Laufen kannst du weiter."),
            P.List(
                "Einen einzelnen Würfel am Werkstück, am Amboss oder mit dem Meißel anklicken; mit gehaltener Taste über mehrere ziehen.",
                "Abbauen, setzen und benutzen, auch Behälter, Türen, Hebel, Maschinen und Tiere.",
                "Dinge genau dorthin ablegen, wohin der Zeiger weist, und einzeln wieder aufnehmen.",
                "Ein Feld der Schnellleiste anklicken wählt es. Ein Klick auf das gewählte Feld oder die Nebenhand nimmt den Stapel an den Zeiger, der nächste legt ihn ab; ein Klick in die Welt wirft ihn weg.",
                "Ein Klick auf die kleine Karte öffnet die große."),
            P.Heading("Befehle mit Punkt"),
            P.Text("Was mit einem Punkt beginnt, bleibt auf deinem Rechner und geht nicht an die Welt."),
            P.Table(
                "Befehl|Wirkung",
                ".hilfe|diese Befehle aufzählen",
                ".leeren|den Chatverlauf leeren",
                ".makro|deine Makros nennen; mit einem Namen dahinter eines ausführen"),
            P.Heading("Makros"),
            P.Text("~macros~ öffnet das Fenster. Ein Makro hat einen Namen, eine Taste und Befehle, einen je Zeile. Ein Druck auf die Taste schickt die Zeilen nacheinander ab, als hättest du sie in den Chat getippt: Befehle mit / an die Welt, Befehle mit Punkt an deinen Rechner, alles andere als Nachricht. Makros gehören zu dir, nicht zur Welt."),
            P.Heading("Das Lexikon"),
            P.Text("~lexicon~ öffnet es. Zeigt die Maus im Inventar auf einen Gegenstand oder blickst du auf einen Block, kommt gleich die passende Seite, sonst die zuletzt gelesene. ~lexicon~ oder Esc schließt es. Es gibt auch den Knopf „Lexikon“ im Pausenmenü und ein „?“ in den Fenstern der Stationen."),
            P.Heading("Im Inventar"),
            P.Table(
                "Aktion|Wirkung",
                "Linksklick|Stapel nehmen oder ablegen",
                "Rechtsklick|halben Stapel nehmen; einzeln ablegen",
                "Umschalt + Linksklick|schnell verschieben: Rüstung anlegen, Schild in die Nebenhand, zwischen Schnellleiste und Taschen, in Truhen und Stationen",
                "Umschalt halten und ziehen|jedes überfahrene Feld schnell verschieben",
                "Doppelklick|alles Gleiche aus Gepäck und offenem Behälter an den Mauszeiger sammeln, bis der Stapel voll ist",
                "Umschalt + Doppelklick|alles Gleiche auf die andere Seite: zwischen Behälter und Gepäck, ohne Behälter zwischen Schnellleiste und Taschen",
                "~sort~ über einem Feld, Knopf „Sortieren“|Taschen oder Behälter ordnen; die Schnellleiste bleibt, wie sie ist",
                "Knopf „Alles nehmen“|den offenen Behälter ins Gepäck leeren, soweit es passt",
                "Knopf „Gleiches einlagern“|aus den Taschen hineinlegen, wovon schon etwas darin liegt",
                "~swaphands~ über einem Feld|mit der Nebenhand tauschen",
                "~repeatrecipe~|das zuletzt benutzte Rezept wieder ins Raster legen; mit Umschalt so viele Portionen wie möglich",
                "Umschalt + „Ins Raster legen“|so viele Portionen wie möglich einlegen",
                "Klick auf einen Taschenplatz|Tasche einstecken, tauschen oder samt Inhalt herausnehmen",
                "Mit gehaltener Taste über Felder ziehen|links gleichmäßig verteilen, rechts je ein Stück ablegen",
                "Mausrad über einem Feld|ein Stück hinüber (nach oben) oder herüber (nach unten): zwischen Gepäck und offenem Behälter; hängt etwas am Mauszeiger, eins aufnehmen oder ablegen",
                "~slots~ über einem Feld|mit diesem Platz der Schnellleiste tauschen",
                "~drop~ über einem Feld|ein Stück wegwerfen; ~dropstack~ den Stapel",
                "Klick neben die Fenster|wegwerfen, was am Mauszeiger hängt; Rechtsklick wirft ein Stück",
                "Rechtsklick auf eine Truhe oder Tasche hinter den Fenstern|daneben öffnen, bis zu vier; noch ein Klick schließt sie",
                "Am Titelbrett ziehen|das Fenster verschieben; es merkt sich seinen Platz",
                "Gegenstandsliste rechts|Linksklick: Rezept; Rechtsklick: Verwendung; Mausrad: blättern; „Nur Herstellbares“ zeigt, wofür du alles hast"),
            P.Heading("Nachrücken und Block holen"),
            P.List(
                "Geht durch Bauen, Essen, Säen oder Schießen aus, was du in der Hand hast, oder zerbricht das Werkzeug, rückt Ersatz aus den Taschen nach. Werfen, Ablegen und Umräumen holt nichts nach. Abschalten lässt es sich in den Einstellungen unter „Steuerung“.",
                "~pickblock~ auf einen Block: Du nimmst ihn in die Hand, wenn du so einen in der Schnellleiste oder in den Taschen hast.",
                "Wer ~drop~ gedrückt hält, wirft weiter, Stück für Stück."),
            P.Text("Bei offenem Inventar kannst du weitergehen. Behälter, von denen du dich entfernst, schließen sich. Solange Behälter daneben offen sind, macht ihnen die Gegenstandsliste Platz."),
            P.Heading("Im Schlaf"),
            P.Text("Jede Bewegungstaste und jeder Mausklick weckt dich."),
            P.See("guide:erste-tage", "guide:gamepad", "guide:charakter", "guide:einstellungen", "guide:taschen", "guide:karte", "guide:herstellen", "guide:schlafen", "guide:leitern"),
        ], []);

        yield return new LexiconPage("guide:charakter", Start, "Charakter",
        [
            P.Text("~character~ öffnet das Charakterfenster: deine Figur mit dem, was sie trägt, und daneben, wie es dir geht. Es steht für sich oder neben dem Inventar (~inventory~); sind beide offen, ziehst du Stücke von einem ins andere. Im Boot öffnet die Taste es nur, solange schon ein Fenster offen ist."),
            P.Heading("Ausrüstung"),
            P.List(
                "Links der Figur liegen Rüstung (Kopf, Körper, Beine) und Nebenhand, rechts Stirnlampe und Kleidung. Mit gehaltener linker Taste drehst du die Figur.",
                "Anziehen: das Stück in sein Feld legen oder im Inventar mit Umschalt + Klick. Ausziehen: herausnehmen oder Umschalt + Klick.",
                "Unter der Figur steht, was die Rüstung abhält und wie sie wärmt. Was sie kostet, siehst du rechts an Lauftempo, Verbandsdauer, Hungerrate und Treffsicherheit."),
            P.Heading("Körperwerte"),
            P.Table(
                "Wert|Bedeutung",
                "Leben|jetzt und höchstens; abwechslungsreiches Essen hebt den Höchstwert",
                $"Sättigung|bis {Vitals.MaxSatiety:0}; ist sie leer, verlierst du Leben",
                $"Körpertemperatur|gesund sind {Vitals.NormalBodyTemperature:0} °C; zu kalt oder zu heiß kostet erst Tempo, dann das Leben",
                "Wohlfühlbereich|in dieser Luft fühlst du dich mit deiner Kleidung wohl",
                "Nässe|von trocken bis durchnässt; Regen und Schwimmen machen nass, und wer nass ist, friert",
                "Lauftempo|100 % ohne Last; schwere Rüstung macht langsamer",
                "Wundheilung|wie schnell Wunden von selbst heilen: 100 % im Stehen, mehr im Sitzen und im Bett, 0 % mit leerem Magen",
                "Verbandsdauer|wie lange du beim Verbinden hältst: 100 % ohne Rüstung, mit Rüstung länger",
                "Hungerrate|wie stark du gerade zehrst: Rüstung, Sitzen, Schlafen, Eis und harter Winter; Laufen und Rennen kommen dazu",
                "Treffsicherheit|mit Bogen, Armbrust und Wurfspeer; Rüstung nimmt davon",
                "Zieltempo|wie schnell das Fadenkreuz beim Spannen zusammengeht"),
            P.Heading("Ernährung"),
            P.Text($"Fünf Balken für {string.Join(", ", CharacterSheet.Groups.Select(g => ItemRegistry.FoodGroupNames[(int)g]))}. Jeder volle Balken gibt {Vitals.HealthPerNutrient:0.#} Leben dazu."),
            P.Heading("Unten"),
            P.Text("Datum, Lufttemperatur draußen und wie oft es in dieser Gegend regnet oder schneit, von „sehr selten“ bis „sehr häufig“."),
            P.See("guide:steuerung", "guide:ruestung", "guide:wetter", "guide:kochtopf", "guide:heilen"),
        ], []);

        yield return new LexiconPage("guide:erste-tage", Start, "Die ersten Tage",
        [
            P.Text("Vom leeren Gepäck zu Werkzeug, Feuer und Essen. Die Reihenfolge ist ein Vorschlag."),
            P.Heading("1. Sammeln"),
            P.List(
                "Im Wald liegen lose Stöcke, an vielen Stellen lose Steine und loser Feuerstein. Die rechte Taste hebt sie auf.",
                "Reife Beeren: rechte Maustaste auf den Strauch halten."),
            P.Show(ItemIds.Stick, ItemIds.Flint, ItemIds.StoneChunk, ItemIds.Berries),
            P.Heading("2. Messer und Beil"),
            P.List(
                $"Nimm Feuerstein (oder einen Steinbrocken) in die Hand und klicke rechts oben auf festen Boden. Wähle die Vorlage „{blade}“ (beim Stein die entsprechende) und schlage mit Linksklick die hellen Würfel ab.",
                $"Klopfe genauso einen Beilkopf (Vorlage „{axeHead}“).",
                "Öffne das Inventar (E) und lege im Raster den Kopf über einen Stock."),
            P.Recipes(ItemIds.FlintKnife, ItemIds.FlintAxe),
            P.Heading("3. Gras und Holz"),
            P.List(
                "Hohes Gras mit dem Messer schneiden gibt Trockengras. Der Stummel wächst nach.",
                "Mit dem Beil unten in den Stamm: Der Baum fällt ab dort ganz. Jeder Stamm kostet einen Punkt Haltbarkeit.",
                "Stamm und Beil im Raster ergeben 4 Feuerholz."),
            P.Heading("4. Ein Korb"),
            P.Text($"Du hast nur {Inventory.HotbarSize} Felder. Flicht dir früh einen Handkorb aus zehn Schilfhalmen vom Ufer, nimm ihn im Inventar (E) und lege ihn in einen der vier Taschenplätze."),
            P.Text($"Was im Lager bleiben soll, kommt in einen {ItemRegistry.Get(BlockIds.ReedBasket).Name}: {ReedBaskets.Stalks} Schilfhalme, {ReedBaskets.Slots} Felder, ganz ohne Säge und Feuer."),
            P.Recipes(ItemIds.Basket, BlockIds.ReedBasket),
            P.Heading("5. Feuer"),
            P.List(
                "Umschalt + Rechtsklick mit Trockengras oben auf festen Boden.",
                $"Dann {FireRules.FirepitWood}-mal Rechtsklick mit Feuerholz darauf.",
                "Feuerbohrer bauen (1 Trockengras, 2 Stöcke), in die Hand nehmen, auf die Feuerstelle blicken und die rechte Taste halten, bis es brennt."),
            P.Recipes(ItemIds.FireDrill),
            P.Heading("6. Essen"),
            P.Text("Zum Essen den Gegenstand in die Hand nehmen und die rechte Taste halten. Beeren gehen roh. Fleisch brätst du auf der Feuerstelle: Tiere jagst du mit Speer, Keule oder Bogen, den Kadaver nimmst du mit dem Messer aus."),
            P.Text($"Was du nicht gleich brauchst, hängst du roh an ein {ItemRegistry.Get(BlockIds.DryRack).Name}. Dort trocknet es ohne Feuer und hält dann {Farming.ShelfLifeDays(ItemIds.DriedMeat):0} Tage statt {Farming.ShelfLifeDays(ItemIds.RawMeat):0.#}."),
            P.Recipes(BlockIds.DryRack),
            P.Heading("7. Die Nacht"),
            P.List(
                "Im Dunkeln kommen Monster. Eine Fackel baust du aus 2 Trockengras über einem Stock. Mit der unangezündeten Fackel in der Hand hältst du am Feuer die rechte Taste.",
                "Mit einem Schlafplatz überspringst du die Nacht.",
                "Du beginnst in Unterwäsche. Gegen Kälte helfen die Nähe zum Feuer und Kleidung, zuerst aus Trockengras, später aus Leinen und Fell."),
            P.Heading("8. Wie es weitergeht"),
            P.List(
                "Ton formen und in der Brenngrube brennen: Schüssel, Kochtopf, Vorratsgefäß.",
                "Samen sammeln und einen Acker anlegen.",
                "Kupferbrocken suchen, schmelzen, gießen und am Amboss schmieden."),
            P.Heading("Welches Werkzeug?"),
            P.Text("Schaust du einen Block an, steht oben, womit du ihn mindestens abbaust: grün, wenn das Werkzeug in deiner Hand reicht, rot, wenn nicht. Ein Werkzeug höherer Stufe geht immer auch und ist schneller."),
            P.Table(ToolTiers),
            P.Text("Wie lange ein Block hält, hängt vom Stoff ab. Sand und Erde gehen leicht, Kies und Ton sind zäh, Fels braucht Geduld. Jedes bessere Metall spart Zeit:"),
            P.Table(DigTimes()),
            P.Heading("Leben, Hunger, Tod"),
            P.List(
                $"Du hast {Rules.PlayerHealth:0} Leben. Jede der fünf Nährstoffgruppen ({string.Join(", ", ItemRegistry.FoodGroupNames)}) gibt bis zu {Vitals.HealthPerNutrient:0.#} Leben dazu, wenn du abwechslungsreich isst.",
                $"Die Sättigung geht bis {Vitals.MaxSatiety:0}. Laufen, Rennen und Kälte zehren mehr. Ist sie leer, verlierst du langsam Leben.",
                "Solange du nicht hungerst, heilst du langsam; das kostet etwas Sättigung. Verbände und andere Heilmittel heilen schneller: in die Hand nehmen und die rechte Taste halten.",
                $"Unter Wasser reicht die Luft etwa {Rules.LungCapacityMs / 1000} Sekunden, danach ertrinkst du.",
                $"Stirbst du, bleibt dein Gepäck liegen ({Rules.DroppedItemsSeconds / 60} Minuten lang, gefüllte Taschen, bis du sie holst). Mit „Wiederbeleben“ stehst du an deinem Bett auf, sonst am Startpunkt. Die Einstellungen der Welt können das ändern."),
            P.See("guide:klopfen", "guide:herstellen", "guide:taschen", "guide:feuerstelle", "guide:kadaver", "guide:trocknen", "guide:schlafen", "guide:wetter",
                "guide:heilen", "guide:brenngrube", "guide:ackerbau", "guide:erze"),
        ], [ItemIds.Stick, ItemIds.DryGrass, BlockIds.LooseSticks, BlockIds.LooseFlint, BlockIds.LooseStones, BlockIds.TallGrass,
            BlockIds.TallGrassCut]);

        yield return new LexiconPage("guide:mehrspieler", Start, "Zusammen spielen und Befehle",
        [
            P.Heading("Die eigene Welt öffnen"),
            P.List(
                "Welt starten, Esc drücken und „Fürs Heimnetz öffnen“ oder „Fürs Internet öffnen“ wählen. Das Spiel fragt nach und bietet an, ein Passwort zu setzen.",
                "Heimnetz: Bei allen im selben Netz steht die Welt unter „Mehrspieler“ von selbst in der Liste. Sonst hilft die angezeigte Adresse.",
                "Internet: Das Spiel richtet im Router selbst eine Portfreigabe ein (UPnP, TCP, Anschluss 42424) und zeigt die Adresse, die du weitergibst. Beim Schließen der Welt und beim Beenden nimmt es die Freigabe wieder weg.",
                "Fragt Windows, ob das Spiel ins Netz darf, erlaube es."),
            P.Heading("Wenn aus dem Internet niemand hereinkommt"),
            P.List(
                "Kein UPnP-Gerät oder Freigabe abgelehnt: Schalte UPnP im Router ein oder lege dort selbst eine Portfreigabe auf deinen Rechner an (TCP, Anschluss 42424).",
                "Der Router hat selbst nur eine private Adresse: Er hängt hinter einem weiteren Router, oder dein Anbieter gibt mehreren Kunden dieselbe Adresse. Im ersten Fall muss auch der äußere Router freigeben, im zweiten hilft nur eine eigene öffentliche Adresse vom Anbieter.",
                "Stürzt das Spiel ab oder geht der Rechner aus, bleibt die Freigabe im Router stehen. Dort kann man sie löschen."),
            P.Heading("Passwort"),
            P.List(
                "Ohne Passwort kann jeder beitreten, der die Adresse kennt. Setze eins, wenn die Welt im Internet steht.",
                "Das Spiel speichert es nicht, und es geht nie selbst über das Netz. Sonst ist die Verbindung nicht verschlüsselt.",
                "Nach fünf falschen Versuchen muss eine Adresse warten, mit jedem weiteren länger."),
            P.Heading("Beitreten"),
            P.List(
                "Im Hauptmenü „Mehrspieler“ wählen, die Adresse eingeben (etwa 192.168.1.20 oder 192.168.1.20:42424) und „Beitreten“. Verlangt die Welt ein Passwort, fragt das Spiel danach.",
                "„Hinzufügen“ merkt sich einen Server mit Namen und Adresse. Die Liste zeigt, ob er erreichbar ist, wie viele gerade spielen, ob er ein Passwort verlangt, seine Version und wie lange eine Antwort braucht. Doppelklick tritt bei.",
                "Wer die Liste ansieht, erfährt von einer Welt nur diese Angaben, nie die Namen der Spieler. Eine Welt, die nicht geöffnet ist, antwortet gar nicht.",
                "Der Name hat 1 bis 16 Zeichen: Buchstaben ohne Umlaute, Ziffern, _ und -.",
                "Bis zu 16 Spieler in einer Welt. Spiel und Server brauchen dieselbe Version."),
            P.Heading("Eigener Server"),
            P.Text("Das Serverprogramm läuft ohne Spielfenster. Es liegt dem Spiel bei: Im Ordner „Server“ startet es ein Doppelklick auf „Server starten“, daneben liegt eine Anleitung. Beim ersten Start legt es serverconfig.json an und wartet, bis du sie angesehen hast. Darin stehen Weltname, Startzahl, Anschluss, Spielerzahl, Admins und alle Regeln der Welt mit Erklärung, dazu eine Vorlage wie beim Erstellen einer Welt. Was sich im Spiel ändern lässt, gilt auch später bei jedem Start so, wie es in der Datei steht; alles andere steht mit der Welt fest."),
            P.Text("„Password“ setzt ein Passwort zum Beitreten (leer: keins); in der Datei steht es im Klartext. In seiner Konsole gehen list, save, status, stop, help sowie zeit, gib, sag, regel, kick, ban, unban und whitelist."),
            P.Text("Für Spieler aus dem Internet braucht auch er eine Portfreigabe im Router. Die legt er nicht selbst an."),
            P.Heading("Chat"),
            P.Text("T oder Enter öffnet den Chat, „/“ gleich für einen Befehl. Eine Nachricht mit /pm sieht nur der andere; sie steht bei euch beiden in eigener Farbe."),
            P.List(
                "Bei offenem Chat blättern Mausrad, Bild auf und Bild ab durch das, was früher geschrieben wurde.",
                "Pfeil hoch holt deine letzten Eingaben zurück ins Feld, Pfeil runter geht wieder nach vorn."),
            P.Heading("Wer da ist, und was man sich zeigt"),
            P.List(
                "P halten zeigt alle Spieler mit Rolle, Ping und den Gruppen, in denen ihr beide seid.",
                "J halten öffnet das Rad der Gesten: in eine Richtung zeigen und loslassen. Kurz angetippt bleibt es offen, dann gehen auch Klick und Zifferntasten. Wer dich sieht, sieht auch die Geste. Laufen, Schlagen und Benutzen beenden sie.",
                "Marker lassen sich verschicken und mit einer Gruppe teilen: siehe Seite „Marker und Erzproben“."),
            P.Heading("Befehle für alle"),
            P.Table(
                "Befehl|Wirkung",
                "/hilfe|zeigt die Befehle",
                "/wer|wer gerade spielt",
                "/pm <Spieler> <Text>|schreibt nur ihm",
                "/r <Text>|antwortet dem, mit dem du zuletzt privat geschrieben hast",
                $"/geste <Name>|{string.Join(", ", Gestures.All.Select(g => g.Name))}",
                "/zeit|Datum, Uhrzeit und Jahreszeit",
                "/temperatur|Temperatur, wo du stehst",
                "/regel|welche Regeln dieser Welt anders sind als gewöhnlich",
                "/regel <Name>|was bei dieser Regel gilt und was zur Wahl steht",
                "/leben|wie viele Leben jeder noch hat, wenn sie begrenzt sind",
                "/karte|ob es in dieser Welt eine Karte gibt und wie sie aussieht",
                "/feuer|ob Feuer in dieser Welt übergreift",
                "/rezepte|alle Rezepte des Rasters im Chat (im Inventar ist es übersichtlicher)"),
            P.Heading("Befehle für Admins"),
            P.Text("In deiner eigenen Welt bist du Admin, Gäste nicht. Beim eigenen Server stehen die Admins in serverconfig.json."),
            P.Table(
                "Befehl|Wirkung",
                "/zeit <0–23 oder tag, mittag, abend, nacht>|Uhrzeit stellen",
                "/monat <1–12>|Monat stellen",
                "/wetter klar, regen, gewitter, hagel, nebel, sandsturm, polarlicht oder natur|Wetter festlegen oder wieder freigeben",
                "/gib <Ding> [Anzahl] [Spieler]|Gegenstände geben",
                "/heilen [Spieler]|voll heilen",
                "/satt [Wert] [Spieler]|Sättigung setzen",
                "/schaden <Menge> [Spieler]|Schaden zufügen",
                "/tp <x> <y> <z> [Spieler]|an eine Stelle versetzen",
                "/tier <Art> [Anzahl]|Tiere oder Monster erscheinen lassen",
                "/regel <Name> <Stufe>|eine Regel der Welt ändern, etwa /regel hunger 0,5",
                "/leben <Zahl> [Spieler]|jemandem so viele Leben geben; wer keines mehr hatte, kann wieder aufstehen",
                "/karte an oder aus|Karte für alle erlauben oder verbieten",
                "/karte farbig oder pergament|Aussehen der Karte für alle",
                "/feuer an oder aus|Feuer greift auf Brennbares über oder nicht; aus löscht auch, was gerade brennt",
                "/sag <Text>|Durchsage an alle",
                "/gamemode kreativ oder überleben [Spieler]|Spielmodus wechseln (Seite „Kreativmodus“)"),
            P.See("guide:verwaltung", "guide:schutz", "guide:marker", "guide:regeln", "guide:steuerung", "guide:kreativ"),
        ], []);
    }
}
