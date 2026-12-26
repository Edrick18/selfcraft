using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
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
        "3|Bronze|Hämatit, Limonit, Magnetit, Steinkohle, Anthrazit, Bleierze, Pyrit",
        "4|Eisen|Golderz",
        "5|Stahl|Chromerz",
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
            P.Heading("Laufen"),
            P.Table(
                "Taste|Wirkung",
                "W A S D|laufen",
                "Maus|umschauen",
                "Leertaste|springen; im Wasser aufsteigen",
                "Strg halten|rennen",
                "Umschalt halten|schleichen (man fällt nicht von Kanten); mit einem Schild in der Nebenhand: blocken"),
            P.List(
                $"Gehen {PlayerBody.WalkSpeed * pace:0.#}, Rennen {PlayerBody.SprintSpeed * pace:0.#}, Schleichen {PlayerBody.SneakSpeed * pace:0.#} Blöcke je Sekunde. Im Wasser bist du nur gut halb so schnell.",
                "Halbe Stufen steigst du ohne Sprung. Auf ganze Blöcke musst du springen.",
                "Aus dem Wasser ans Ufer: Leertaste halten und gegen die Kante laufen.",
                $"Ein Sturz tiefer als {Vitals.SafeFallDistance:0.#} Blöcke tut weh: Jeder Block darüber kostet {Vitals.FallDamagePerBlock:0.#} Leben, und Rüstung hilft nicht. Wasser und Leitern fangen dich ab.",
                "Leitern: dagegenlaufen oder Leertaste zum Klettern, Umschalt zum Hinabsteigen."),
            P.Heading("Maus"),
            P.Table(
                "Taste|Wirkung",
                "Linke Taste halten|Block abbauen; was herausfällt, sammelst du beim Darüberlaufen ein",
                "Linksklick auf Tier oder Monster|schlagen",
                "Linke Taste am Werkstück, am Amboss, mit Meißel|klopfen, formen, schmieden, meißeln",
                "Rechtsklick|Block setzen; Tür, Truhe oder Station öffnen; Gegenstand benutzen; Trauben pflücken",
                "Rechte Taste halten|reife Beeren pflücken, mit dem Messer Stecklinge schneiden, essen und trinken, sich oder andere Spieler verarzten, anzünden, Kadaver ausnehmen, melken, Waschpfanne auswaschen, Handmühle drehen, Obst pressen, Bogen spannen, Schusswaffe laden und anlegen",
                "Mausrad|Feld der Schnellleiste wählen"),
            P.Text("Abbauen und Bauen reichen etwa 5 Blöcke weit."),
            P.Heading("Schleichen und Rechtsklick"),
            P.Text("Mit gehaltener Umschalt-Taste tut der Rechtsklick etwas anderes:"),
            P.List(
                "Eichensamen auf Erde: pflanzen.",
                "Trockengras oben auf festen Boden: eine Feuerstelle beginnen.",
                "Feuerholz oben auf festen Boden: einen Holzstapel anlegen.",
                "Töpferware, Kochtopf und fast alles andere, was kein Block ist, auf den Boden: abstellen, bis zu vier je Block, dort, wohin du zeigst. Rechtsklick nimmt es wieder auf.",
                "Was sich stapeln lässt (Barren, Ziegel, Stöcke, Leder, Steine, Kohle, Erz …), auf den Boden: einen Haufen beginnen. Mit Strg legst und nimmst du mehr auf einmal, siehe Haufen und Ablagen am Boden.",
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
                "1 bis 9 und 0, Mausrad|Feld der Schnellleiste wählen (0 ist das zehnte)",
                "Strg+1 bis 4|einen Taschenplatz wählen, um die Tasche hinzustellen oder wegzuwerfen",
                "E|Inventar und Herstellen; E oder Esc schließt",
                "Q|einen Gegenstand wegwerfen; Strg+Q den ganzen Stapel",
                "X|gewähltes Feld der Schnellleiste mit der Nebenhand tauschen",
                "F|am Werkstück (Ton, Stein, Bogenholz) und mit dem Hammer am Amboss: wählen, wie du arbeitest; mit Meißel: Würfelbreite; mit einer Schusswaffe: umbauen; sonst: Stirnlampe an oder aus",
                "R halten|Schusswaffe laden; mit Umschalt: entladen",
                "B|Schusswaffe: Einzelschuss oder Dauerfeuer, wenn sie beides kann",
                "V|Waffenlampe an oder aus",
                "N|einen Marker auf die Karte setzen: auf das, was du anschaust, sonst dort, wo du stehst",
                "H|dieses Lexikon",
                "M|große Karte; M oder Esc schließt",
                "F6|kleine Karte oben rechts an oder aus",
                "T oder Enter|Chat",
                "/|Chat gleich für einen Befehl öffnen",
                "Esc|Pause; schließt offene Fenster",
                "F3|Angaben wie Bildrate und Position"),
            P.Heading("Das Lexikon"),
            P.Text("H öffnet es. Zeigt die Maus im Inventar auf einen Gegenstand oder blickst du auf einen Block, kommt gleich die passende Seite, sonst die zuletzt gelesene. H oder Esc schließt es. Es gibt auch den Knopf „Lexikon“ im Pausenmenü und ein „?“ in den Fenstern der Stationen."),
            P.Heading("Im Inventar"),
            P.Table(
                "Aktion|Wirkung",
                "Linksklick|Stapel nehmen oder ablegen",
                "Rechtsklick|halben Stapel nehmen; einzeln ablegen",
                "Umschalt + Linksklick|schnell verschieben: Rüstung anlegen, zwischen Schnellleiste und Taschen, in Truhen und Stationen",
                "Klick auf einen Taschenplatz|Tasche einstecken, tauschen oder samt Inhalt herausnehmen",
                "Mit gehaltener Taste über Felder ziehen|links gleichmäßig verteilen, rechts je ein Stück ablegen",
                "Mausrad über einem Feld|ein Stück hinüber (nach oben) oder herüber (nach unten): zwischen Gepäck und offenem Behälter; hängt etwas am Mauszeiger, eins aufnehmen oder ablegen",
                "1 bis 9 und 0 über einem Feld|mit diesem Platz der Schnellleiste tauschen",
                "Q über einem Feld|ein Stück wegwerfen; Strg+Q den Stapel",
                "Klick neben die Fenster|wegwerfen, was am Mauszeiger hängt; Rechtsklick wirft ein Stück",
                "Rechtsklick auf eine Truhe oder Tasche hinter den Fenstern|daneben öffnen, bis zu vier; noch ein Klick schließt sie",
                "Am Titelbrett ziehen|das Fenster verschieben; es merkt sich seinen Platz",
                "Gegenstandsliste rechts|Linksklick: Rezept; Rechtsklick: Verwendung; Mausrad: blättern"),
            P.Text("Bei offenem Inventar kannst du weitergehen. Behälter, von denen du dich entfernst, schließen sich. Solange Behälter daneben offen sind, macht ihnen die Gegenstandsliste Platz."),
            P.Heading("Im Schlaf"),
            P.Text("Jede Bewegungstaste und jeder Mausklick weckt dich."),
            P.See("guide:erste-tage", "guide:einstellungen", "guide:taschen", "guide:karte", "guide:herstellen", "guide:schlafen", "guide:leitern"),
        ], []);

        yield return new LexiconPage("guide:erste-tage", Start, "Die ersten Tage",
        [
            P.Text("Vom leeren Gepäck zu Werkzeug, Feuer und Essen. Die Reihenfolge ist ein Vorschlag."),
            P.Heading("1. Sammeln"),
            P.List(
                "Im Wald liegen lose Stöcke, an vielen Stellen lose Steine und loser Feuerstein. Mit der linken Taste abbauen und darüberlaufen.",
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
                "Welt starten, Esc drücken und „Für andere öffnen“ wählen. Die angezeigte Adresse gibst du weiter.",
                "Im selben Netz reicht die Adresse. Über das Internet braucht dein Router eine Portweiterleitung (TCP, Anschluss 42424).",
                "Fragt Windows, ob das Spiel ins Netz darf, erlaube es."),
            P.Heading("Beitreten"),
            P.List(
                "Im Hauptmenü „Mehrspieler“ wählen, die Adresse eingeben (etwa 192.168.1.20 oder 192.168.1.20:42424) und „Beitreten“.",
                "Der Name hat 1 bis 16 Zeichen: Buchstaben ohne Umlaute, Ziffern, _ und -.",
                "Bis zu 8 Spieler in einer Welt. Spiel und Server brauchen dieselbe Version."),
            P.Heading("Eigener Server"),
            P.Text("Das Serverprogramm läuft ohne Spielfenster. Beim ersten Start legt es server-data\\serverconfig.json an (Weltname, Startzahl, Anschluss, Spielerzahl, größte Sichtweite, Speicherabstand, Admins). In seiner Konsole gehen list, save, status, stop, help sowie zeit, gib und sag."),
            P.Heading("Chat"),
            P.Text("T oder Enter öffnet den Chat, „/“ gleich für einen Befehl."),
            P.Heading("Befehle für alle"),
            P.Table(
                "Befehl|Wirkung",
                "/hilfe|zeigt die Befehle",
                "/wer|wer gerade spielt",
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
                "/wetter klar, regen, gewitter, schnee oder natur|Wetter festlegen oder wieder freigeben",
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
                "/sag <Text>|Durchsage an alle"),
            P.See("guide:regeln", "guide:steuerung"),
        ], []);
    }
}
