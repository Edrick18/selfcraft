using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using MetalData = Selfcraft.Core.Items.Metals;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> FirePages()
    {
        static ushort[] Variants(ushort first, int count) => [.. Enumerable.Range(first, count).Select(i => (ushort)i)];
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        static string Days(ushort id) => $"{Farming.ShelfLifeDays(id):0.#}";

        // ---------------- Feuerstelle ----------------
        var fuelRows = new List<string> { "Brennstoff|brennt (Sekunden)|wird bis (°C)" };
        ushort[] fuels =
        [
            ItemIds.Charcoal, ItemIds.Lignite, ItemIds.Coal, ItemIds.Anthracite, ItemIds.Coke, .. Trees.All.Select(t => t.Log).Distinct(), BlockIds.Planks, ItemIds.Board0,
            ItemIds.PeatPiece, ItemIds.Firewood, ItemIds.Stick, ItemIds.DryGrass, ItemIds.PlantFiber,
        ];
        foreach (ushort id in fuels)
            fuelRows.Add($"{NameOf(id)}|{FireRules.FuelSeconds(id):0}|{Heat.FuelTemperature(id):0}");
        var cookRows = new List<string> { "Aus|wird|ab °C|Sekunden je Stück" };
        foreach (ushort id in (ushort[])
                 [
                     ItemIds.RawMeat, ItemIds.RawPoultry, ItemIds.RawFillet, .. Content.RoastFishes.Examples, ItemIds.Egg, ItemIds.Wheat, ItemIds.Dough, ItemIds.Lime, ItemIds.Flint,
                 ])
        {
            var (output, temperature, seconds) = Cooking.Single(id);
            int per = Cooking.InputPer(id);
            cookRows.Add($"{(per > 1 ? $"{per} × " : "")}{NameOf(id)}|{NameOf(output)}|{temperature:0}|{seconds:0}");
        }

        // Einzeln braten oder Kochtopf: über Feuerholz, dieselben Zutaten
        double meatSeconds = Cooking.PieceSeconds(ItemIds.RawMeat, Heat.FuelTemperature(ItemIds.Firewood));
        var stew = Cooking.NourishmentOf(new ItemStack(Cooking.BowlMeal(MealKind.MeatStew), 1, 0, Cooking.Mix([ItemIds.RawMeat, ItemIds.RawMeat, ItemIds.Carrot, ItemIds.Carrot])));
        float alone = 2 * (ItemRegistry.Get(ItemIds.CookedMeat).Food!.Satiety + ItemRegistry.Get(ItemIds.Carrot).Food!.Satiety);

        yield return new LexiconPage("guide:feuerstelle", Fire, "Feuerstelle",
        [
            P.Heading("Bauen"),
            P.List(
                "Umschalt halten und mit Trockengras rechts oben auf einen festen Block klicken. Darüber muss Platz sein.",
                $"Dann {FireRules.FirepitWood}-mal mit Feuerholz rechts auf das Trockengras klicken. Das Holz liegt gleich als Brennstoff darin.",
                "Feuerholz: einen Stamm hinlegen, mit dem Beil in der Hand die rechte Taste halten. Jeder Hieb gibt ein Scheit."),
            P.Recipes(ItemIds.Firewood, ItemIds.FireDrill),
            P.Heading("Anzünden"),
            P.List(
                $"Feuerbohrer oder brennende Fackel in die Hand, auf die Feuerstelle blicken und die rechte Taste {FireRules.IgniteSecondsFire:0} Sekunden halten.",
                $"Der Feuerbohrer zündet nur mit {FireRules.FireDrillChance * 100:0} % Glück und nutzt sich bei jedem Versuch ab. Raucht es nur, versuch es noch einmal.",
                "Eine Fackel zündet immer.",
                "Ohne Brennstoff geht nichts."),
            P.Heading("Das Fenster"),
            P.List(
                "Rechtsklick öffnet die Feuerstelle: „Brennstoff“, „Garen“, „Fertig“ und vier Felder „Im Gefäß“.",
                "Ins Feld „Garen“ passt ein ganzer Stapel. Er gart von selbst Stück für Stück, das Fertige sammelt sich im Feld „Fertig“. Wird das Feuer doppelt so heiß wie nötig, geht es doppelt so schnell.",
                $"Ein {NameOf(ItemIds.Firewood)} reicht für {(int)(FireRules.FuelSeconds(ItemIds.Firewood) / meatSeconds)} Stück Fleisch. Im Fenster steht, für wie viele Stücke der Brennstoff noch reicht.",
                $"Für viele lohnt sich der Kochtopf. Er kocht bis zu {Cooking.MaxServings} Portionen auf einmal, und dieselben Zutaten machen darin satter: 2 Fleisch und 2 Möhren geben {stew.Satiety:0} Sättigung, einzeln gegessen {alone:0}.",
                "Umschalt + Rechtsklick von außen legt ein Stück Brennstoff oder ein Stück zum Garen hinein, ohne das Fenster zu öffnen.",
                "Auch Holzsachen, Rinde und Laub brennen: Kisten und Tische 35 Sekunden, Betten 40, Stühle 30, Türen 25, Fässer 20, Zäune und Laub 10, Fackeln 8. Sie werden nur mäßig heiß (600 °C)."),
            P.Table([.. cookRows]),
            P.Heading("Brennstoff"),
            P.Table([.. fuelRows]),
            P.List(
                "Der heißeste Brennstoff bestimmt, was gart: Kalk und Feuerstein brauchen Holzkohle, Koks oder eine der drei Kohlen aus dem Berg. Für Kalk reicht auch Torf.",
                "Liegt nichts zum Garen darin und das Feuer ist fast heiß, brennt der Brennstoff viermal langsamer.",
                $"Geht das Feuer aus, bleibt {FireRules.EmberHours:0} Spielstunden Glut: Neuer Brennstoff fängt dann von selbst Feuer. Danach musst du neu anzünden. Torf glimmt länger, {Peat.EmberHours:0} Stunden.",
                "Ausgebrannter Brennstoff hinterlässt manchmal Holzasche (am ehesten Stämme): ein Dünger.",
                "Regen löscht eine Feuerstelle unter freiem Himmel."),
            P.Heading("Wozu noch"),
            P.List(
                "Nah am Feuer wird dir warm.",
                "Eine unangezündete Fackel zündest du an, indem du sie in der Hand hältst und auf das brennende Feuer (oder eine brennende Fackel) 2 Sekunden die rechte Taste hältst: der ganze Stapel brennt."),
            P.See("guide:kochtopf", "guide:kochherde", "guide:backofen", "guide:brenngrube", "guide:licht", "guide:wetter", "guide:ackerbau",
                "guide:tiegel"),
        ],
        [
            BlockIds.Campfire, BlockIds.CampfireLit, BlockIds.CampfireEmbers, BlockIds.FirepitBuild, .. Variants(BlockIds.FirepitBuild1, 3),
            ItemIds.FireDrill, ItemIds.Firewood, ItemIds.CookedMeat, ItemIds.CookedPoultry, ItemIds.CookedEgg, ItemIds.Bread,
            ItemIds.RoastedGrain, ItemIds.CalcinedFlint,
        ]);

        // ---------------- Brenngrube und Meiler ----------------
        var kilnRows = new List<string> { "Brennstoff|brennt (Spielstunden)" };
        foreach (ushort id in new[] { ItemIds.Firewood, ItemIds.PeatPiece, ItemIds.Lignite, ItemIds.Coal, ItemIds.Charcoal, ItemIds.Coke })
            kilnRows.Add($"{NameOf(id)}|{FireRules.KilnHours(id):0}");
        var firedRows = new List<string> { "Roh|gebrannt" };
        foreach (ushort id in (ushort[])
                 [
                     ItemIds.RawBowl, ItemIds.RawCup, ItemIds.RawCookingPot, ItemIds.RawCrock, ItemIds.RawVessel, ItemIds.RawBrick, ItemIds.RawFireBrick,
                     ItemIds.RawRoofTile, ItemIds.RawCrucible, ItemIds.RawWashPan, ItemIds.RawOilLamp, ItemIds.RawFlowerPot, ItemIds.RawFlowerBowl, MetalData.RawMold(MoldShape.Ingot), .. Content.GlazeIds.RawTiles, .. Content.DecoRoofIds.Raw,
                 ])
            firedRows.Add($"{NameOf(id)}|{NameOf(FireRules.Fired(id))}");

        yield return new LexiconPage("guide:brenngrube", Fire, "Brenngrube und Meiler",
        [
            P.Heading("Brenngrube: Ton brennen"),
            P.List(
                "Grab ein Loch, einen Block tief. Alle vier Seiten und der Boden müssen fest und nicht brennbar sein (kein Holz, Laub oder Pflanzen), darüber Luft.",
                $"Stell die rohen Tonsachen mit Umschalt + Rechtsklick auf den Grubenboden. Platz: 4 kleine Stücke, 2 Barrenformen, 1 großes (Vorratsgefäß oder andere Form), {FireRules.KilnBatch(ItemIds.RawBrick)} Ziegel, {RoofingItems.TilesPerPit} Dachziegel oder {Content.GlazeIds.TilesPerPit} Fliesen. Liegt mehr auf dem Haufen, nimm erst etwas weg.",
                "Mit leerer Hand nimmt ein Rechtsklick das Letzte zurück.",
                $"Dann nacheinander mit Umschalt + Rechtsklick: {FireRules.KilnGrass} Trockengras (je {FireRules.KilnGrassStep}), {FireRules.KilnSticks} Stöcke (je {FireRules.KilnSticksStep}) und {FireRules.KilnFuel} Brennstoff ({FireRules.KilnFuelLarge} mit einem Vorratsgefäß), alles von einer Sorte. Anthrazit zündet dort nicht.",
                $"Anzünden: Feuerbohrer oder Fackel in der Hand, rechte Taste {FireRules.IgniteSecondsKiln:0} Sekunden halten.",
                "Warte, bis sie ausgebrannt ist. Ist die Grube am Ende offen (eine Seite weg), bleibt der Ton roh.",
                "Am besten zündest du sie abends an: Schlafen alle, brennt sie im Zeitraffer weiter."),
            P.Table([.. kilnRows]),
            P.Table([.. firedRows]),
            P.Heading("Meiler: Holzkohle"),
            P.List(
                $"Umschalt + Rechtsklick mit Feuerholz legt je {Piles.PerClick(false)} Scheite auf den Boden, mit Strg {Piles.PerClick(true)}, bis zu {FireRules.PileMax} in einen Stapel. Ist er voll, stapelst du darüber. Rechtsklick nimmt sie genauso zurück.",
                $"Am besten in einer Grube: Ist sie einen Block tiefer als das Holz, fehlt am Ende nur noch der Deckel. Stapel, die sich berühren, gehören zusammen, bis zu {FireRules.PitSize} Blöcke in jede Richtung. Lass zwischen ihnen keine Lücke.",
                $"Bau oben auf einen vollen Stapel eine Feuerstelle: Umschalt + Rechtsklick mit Trockengras, dann {FireRules.FirepitWood} Feuerholz.",
                $"Zünde sie an (rechte Taste {FireRules.IgniteSecondsFire:0} Sekunden mit Feuerbohrer oder Fackel). Dann hast du {FireRules.CoverSeconds:0} Sekunden, um jede freie Seite und auch die Feuerstelle mit Erde oder Stein abzudecken.",
                "Ist alles dicht, steigt nur noch Rauch aus dem Boden. Kommt irgendwo Luft an das Holz oder öffnest du ihn zu früh, verbrennt der ganze Meiler zu nichts, und offene Flammen schlagen heraus.",
                $"Nach {FireRules.CharcoalHours:0} Spielstunden liegt unten Holzkohle, der Rauch ist weg. Ein voller Stapel gibt {FireRules.CharcoalMin} bis {FireRules.CharcoalMax} Lagen, ein kleinerer entsprechend weniger. Trag sie mit der Schaufel ab: jede Lage ist ein Stück Holzkohle.",
                "Auch den Meiler zündest du am besten abends an. Deck ihn ab, bevor du schlafen gehst: Die Zeit dafür wird im Schlaf nicht länger, danach glimmt er im Zeitraffer weiter."),
            P.Text("Holzkohle brennt heißer als Holz und ist für Metall und Kalk nötig. In der Brenngrube entsteht sie nicht."),
            P.Heading("Wenn das Feuer übergreift"),
            P.List(
                $"Aus der brennenden Brenngrube fliegen Funken. Alles Brennbare bis {FireRules.EmberSide} Blöcke zur Seite und {FireRules.EmberUp} nach oben kann Feuer fangen. Halte dort Gras, Laub und Holz weg. Steht beim Anzünden etwas zu nah, sagt es dir der Chat.",
                "Aus einem Meiler, an den Luft kommt, schlagen Flammen. Ein dichter Meiler steckt nichts an, ebenso wenig Feuerstellen, Herde und Fackeln.",
                "Gras, Blumen, Laub und Holz brennen, auch Türen, Betten, Truhen und Wände aus Holz. Verbranntes ist weg. Was in einer Truhe oder einem Fass lag, fällt heraus.",
                "Erde, auch der Grasblock, Stein, Lehmflechtwerk, Betten aus Metall, Räderwerk, Förderbänder, Lagerleitungen und Stromgeräte brennen nicht.",
                $"Ein Brand wandert höchstens {FireRules.BlazeReach} Blöcke weit. Regen löscht ihn unter freiem Himmel, Wasser daneben sofort.",
                "Löschen: Rechtsklick mit einem Eimer Wasser löscht alle Flammen ringsum, der Eimer ist danach leer. Einzelne Flammen schlägst du mit der linken Taste aus oder deckst sie mit einem Block zu.",
                "Wer in den Flammen steht, verliert Leben. Schlafende weckt ein Brand in der Nähe."),
            P.See("guide:klopfen", "guide:feuerstelle", "guide:tiegel", "guide:oefen", "guide:bienenkorbofen", "guide:kochtopf", "guide:vorraete"),
        ],
        [
            BlockIds.PitKiln, BlockIds.PitKilnLit, BlockIds.KilnGrass, BlockIds.KilnSticks, BlockIds.GroundStorage, BlockIds.FirewoodPile,
            .. Variants(BlockIds.FirewoodPile1, 7), BlockIds.PitFire, BlockIds.CharcoalPitLit, BlockIds.CharcoalPile,
            .. Variants(BlockIds.CharcoalLayer, Charring.Layers), .. Variants(BlockIds.Blaze, Blazes.States), ItemIds.Charcoal, ItemIds.RawVessel,
            ItemIds.RawBrick, ItemIds.RawFireBrick, ItemIds.RawBowl, ItemIds.RawCup, ItemIds.RawCookingPot, ItemIds.RawCrock, ItemIds.Brick, ItemIds.FireBrick,
            ItemIds.RawRoofTile, .. Content.DecoRoofIds.Raw,
        ]);

        // ---------------- Bienenkorbofen ----------------
        (int Y, string With)[] layers =
        [
            (-1, "neun Feuerziegelroste in der Mitte, darunter je ein Haufen Brennstoff"), (0, "vorn die Ofentür, hinten und an den Seiten je eine Ofenklappe"),
            (1, "obere Türhälfte; innen frei oder Roste als Regal"), (2, "innen frei"), (3, "in der Mitte der Schlot"), (4, "in der Mitte der Schlot"),
        ];
        var layerRows = new List<string> { "Lage von unten|Mauern|dazu" };
        for (int i = 0; i < layers.Length; i++)
            layerRows.Add($"{i + 1}|{BeehiveKiln.Layout.Count(c => c.Y == layers[i].Y && c.What == BeehiveKiln.Cell.Wall)}|{layers[i].With}");
        var shadeRows = new List<string> { "offene Klappen|blauer Ton|roter Ton" };
        for (int open = 0; open < Selfcraft.Core.Content.OreIds.BlueClayBricks.Length; open++)
            shadeRows.Add($"{open}|{NameOf(Selfcraft.Core.Content.OreIds.BlueClayBricks[open])}|{NameOf(Selfcraft.Core.Content.OreIds.RedClayBricks[open])}");

        yield return new LexiconPage("guide:bienenkorbofen", Fire, "Bienenkorbofen",
        [
            P.Text("Ein großer Brennofen für viel Tonzeug auf einmal. Wie viele Klappen beim Fertigwerden offen stehen, gibt Ziegeln und Töpferware ihren Farbton."),
            P.Heading("So baust du ihn"),
            P.List(
                "Innen ist er drei mal drei Felder groß, die Ecken bleiben leer. Die Ofentür setzt du von außen mit Blick in den Ofen.",
                $"Er braucht {BeehiveKiln.WallCount} Feuerziegelmauern oder Schamottemauern, neun Feuerziegelroste, drei Koksofentüren als Ofenklappen und die Ofentür."),
            P.Table([.. layerRows]),
            P.Heading("So brennst du"),
            P.List(
                "Stell die rohe Ware mit Umschalt + Rechtsklick auf die Bodenroste. Mit Rosten in der dritten Lage gibt es eine zweite Etage.",
                $"Unter jeden Bodenrost gehören {BeehiveKiln.FuelPerSpot} Stück Feuerholz, Torf oder Kohle, als Haufen oder Holzstapel. So viele verbrennen je Rost.",
                $"Anzünden: Feuerbohrer oder Fackel an einen Bodenrost oder einen Haufen, rechte Taste {FireRules.IgniteSecondsFire:0} Sekunden halten. Dann die Ofentür schließen.",
                "Er brennt so lange wie die Brenngrube mit demselben Brennstoff. Steht die Tür offen, ruht der Brand.",
                "Rechtsklick auf eine Ofenklappe öffnet oder schließt sie. Umschalt + Rechtsklick auf die Ofentür sagt, wie es steht."),
            P.Table([.. shadeRows]),
            P.Text("Rohe Dachziegel färben sich wie die Ziegel; nur Klinker gibt es bei ihnen nicht, aus blauem Ton wird bei drei Klappen schwarz."),
            P.Heading("Farbige Töpferware"),
            P.Text("Schüsseln, Töpfe, Krüge, Vorratsgefäße, Blumentöpfe, Öllampen, Gießkannen, Tiegel und Gussformen nehmen im Bienenkorbofen eine von acht Farben an:"),
            P.Table(["offene Klappen|aus blauem Ton|aus rotem Ton", .. Enumerable.Range(0, 4).Select(open => $"{open}|{Clays.NameOf(Clays.InBeehive(false, open))}|{Clays.NameOf(Clays.InBeehive(true, open))}")]),
            P.Text("In der Brenngrube wird blauer Ton wie gewohnt dunkelbraun und roter erdorange. Feuerton bleibt in jedem Feuer hell. Jede Farbe taugt gleich viel; nur gleiche Farben stapeln sich."),
            P.Text("Glasiertes und Bemaltes macht niemand selbst: Handwerkshändler und Luxushändler verkaufen es, und in Ruinen steht manchmal ein Stück."),
            P.Text("Alles andere Tonzeug brennt darin wie in der Grube."),
            P.See("guide:brenngrube", "guide:oefen"),
        ],
        [
            Selfcraft.Core.Content.OreIds.KilnDoor, Selfcraft.Core.Content.OreIds.RawRedBrick, .. Selfcraft.Core.Content.OreIds.ColoredBricks,
            .. Variants(Selfcraft.Core.Content.OreIds.BrickWall0, Selfcraft.Core.Content.OreIds.ColoredBricks.Length),
        ]);

        // ---------------- Kochtopf und Ernährung ----------------
        var potRows = new List<string> { "Zutat|Sättigung je Portion|Nährgruppe" };
        potRows.AddRange(ItemRegistry.All.Where(d => Cooking.Value(d.Id) is not null)
            .Select(d => $"{d.Name}|{Cooking.Value(d.Id)!.Satiety:0}|{ItemRegistry.FoodGroupNames[(int)Cooking.Value(d.Id)!.Group]}"));

        yield return new LexiconPage("guide:kochtopf", Fire, "Kochtopf und Ernährung",
        [
            P.Heading("So kochst du"),
            P.List(
                "Kochtopf aus Ton formen und in der Brenngrube brennen.",
                "Den leeren Topf in das Feld „Garen“ einer Feuerstelle oder eines Herds legen (immer nur einen).",
                $"Zutaten in die vier Felder „Im Gefäß“: in jedem belegten Feld gleich viele Stück. Diese Zahl ist die Zahl der Portionen (höchstens {Cooking.MaxServings}).",
                "Wasser kommt im Eimer dazu, je Portion ein Liter. Von Honig, Zuckersirup oder Melasse braucht Marmelade 0,4 Liter je Portion, auf Brei und Fleischeintopf 0,2 Liter, jeweils aufgerundet. Was übrig ist, bleibt im Eimer.",
                $"Es muss mindestens {Cooking.PotMinTemperature:0} °C heiß sein; das Kochen dauert mindestens {Cooking.PotMinSeconds:0} Sekunden, je mehr, desto länger.",
                "Die Mahlzeit erscheint im Feld „Fertig“, das dafür leer sein muss.",
                $"Im Topf kochst du auch {ItemRegistry.Get(ItemIds.Potash).Name}, einen starken Dünger: ein Sylvin und {Cooking.PotashPerSylvite} Liter Wasser geben {Cooking.PotashPerSylvite}. Der Topf bleibt dabei stehen.",
                "Kerzen kochst du auch darin: je Kerze 1 Flachsfaser und dazu 3 Bienenwachs oder 2 Fett. Mit Fett wird es das billigere Talglicht, es leuchtet genauso."),
            P.Table(
                "Gericht|mindestens|dazu",
                "Fleischeintopf|2 Felder Fleisch oder Geflügel|Fleisch, Ei, Gemüse; 1 Feld Obst, 1 Eimer Honig",
                "Rührei|2 Felder Ei|Ei, Käse, Gemüse",
                "Brei|2 Felder Getreide|Getreide, Obst, Gemüse; 1 Eimer Honig",
                "Gemüseeintopf|2 Felder Gemüse|Gemüse",
                "Suppe|1 Eimer Wasser, 1 Feld Gemüse|Fleisch, Fisch oder Ei; Gemüse beliebig",
                "Kompott|1 Eimer Wasser, 1 Feld Obst, 1 Feld Süßes|ein zweites Feld Obst",
                "Marmelade|1 Feld Süßes, 2 Felder Obst|ein drittes Feld Obst"),
            P.Text("Süßes ist ein Eimer Honig, Zuckersirup oder Melasse oder je Portion ein Zucker. Es passt überall, wo in der Tabelle Honig steht."),
            P.Text("Zwei Felder dürfen dasselbe enthalten. Passt mehreres, gilt die obere Zeile. Suppe streckt wenig Gemüse mit Wasser, macht aber weniger satt als ein Eintopf aus vier Feldern. Meerwasser ist zu salzig. Milch kommt nicht in den Topf, aus ihr wird Käse. Sojabohnen und Erdnüsse zählen beim Kochen als Gemüse, für die Ernährung als Eiweiß. Pilze sind Gemüse; ein giftiger bleibt auch gekocht giftig."),
            P.Table([.. potRows]),
            .. Content.VariantPages.Pots(),
            P.Heading("Essen"),
            P.List(
                "Mit einer leeren Schüssel rechts auf den Herd oder die Feuerstelle mit der Mahlzeit klicken: eine Portion in die Schüssel. Am leeren Topf bleibt der Kochtopf zurück.",
                "Zum Essen die volle Schüssel in die Hand und die rechte Taste halten. Du isst nur, bis du satt bist. Der Rest bleibt in der Schüssel, wie viel, steht beim Namen. Ist sie leer, hast du die Schüssel wieder.",
                $"Eintöpfe und Suppe halten {Cooking.ShelfLifeDays(MealKind.MeatStew):0.#} Tage, Brei {Cooking.ShelfLifeDays(MealKind.Porridge):0.#}, Rührei {Cooking.ShelfLifeDays(MealKind.ScrambledEggs):0.#}, Marmelade {Cooking.ShelfLifeDays(MealKind.Jam):0.#}.",
                "Rohes Fleisch und Geflügel kann man nicht essen, rohes Fischfilet sättigt nur wenig. Allein gebraten machen sie satt, im Topf noch mehr."),
            P.Heading("Aufheben im Steintopf"),
            P.List(
                $"Form den Steintopf aus Ton und brenn ihn in der Brenngrube. Er fasst {Cooking.CrockServings} Portionen.",
                "Mit dem Steintopf in der Hand rechts auf den vollen Kochtopf klicken, im Feuer, im Herd oder abgestellt: Er füllt sich. Ist noch Platz darin, geht auch dasselbe Gericht aus einem zweiten Topf dazu. Tee kommt nicht hinein.",
                $"Zum Versiegeln stellst du ihn mit Umschalt + Rechtsklick ab und klickst mit einem {ItemRegistry.Get(ItemIds.Beeswax).Name} oder {ItemRegistry.Get(ItemIds.Tallow).Name} darauf. Was darin ist, hält dann {Cooking.SealedKeeps}-mal so lange: "
                + $"Eintopf {Farming.ShelfLifeDays(Cooking.CrockMeal(MealKind.MeatStew, seal: true)):0} Tage, Marmelade {Farming.ShelfLifeDays(Cooking.CrockMeal(MealKind.Jam, seal: true)):0}, im kühlen Keller noch länger.",
                "Mit der leeren Schüssel auf den abgestellten Steintopf klicken: eine Portion. Damit ist das Siegel gebrochen, und der Rest verdirbt wieder so schnell wie sonst.",
                "Das Schildchen vorn zeigt, was darin ist."),
            P.Recipes(ItemIds.RawCrock, ItemIds.Crock),
            P.Heading("Sättigung und Ernährung"),
            P.List(
                $"Die Sättigung geht bis {Vitals.MaxSatiety:0}. Auch satt kannst du essen, dann zählt nur der Nährwert. Aus der Schüssel isst du nur, bis du satt bist.",
                "Was am Verderben ist, sättigt und nährt immer weniger.",
                $"Jede Nährgruppe füllt sich für sich bis {Vitals.MaxNutrient:0} und gibt dann bis zu {Vitals.HealthPerNutrient:0.#} Leben mehr. Sie leert sich halb so schnell wie die Sättigung.",
                "Rennen und Kälte lassen dich schneller hungern, im Schlaf zehrst du weniger.",
                "Wie voll die Gruppen sind, zeigt das Charakterfenster (~character~)."),
            P.See("guide:charakter", "guide:feuerstelle", "guide:kochherde", "guide:backofen", "guide:vorraete", "guide:klopfen", "guide:brenngrube"),
        ],
        [
            ItemIds.CookingPot, ItemIds.Bowl, ItemIds.Crock, .. Content.VariantPages.PotIds,
            .. ItemRegistry.All.Where(d => Cooking.IsMeal(d.Id)).Select(d => d.Id),
        ]);

        // ---------------- Kochherde ----------------
        string[] epochs = ["", "Kupfer", "Bronze", "Eisen", "Mechanik", "Industrie", "Strom", "Moderne"];
        var stoveRows = new List<string> { "Herd|Epoche|Töpfe|Glut (Spielstunden)" };
        stoveRows.AddRange(Stoves.Kinds.Select(k => $"{k.Name}|{epochs[k.Epoch]}|{k.Pots}|{(k.HasFire ? $"{k.EmberHours:0}" : "–")}"));

        yield return new LexiconPage("guide:kochherde", Fire, "Kochherde",
        [
            P.Text("Ab der Kupferzeit gibt es je Epoche einen Herd. Jeder kann etwas Neues und behält, was die Vorgänger konnten. Tempo und Portionen (bis 6 je Topf) sind wie an der Feuerstelle, nur der Induktionsherd kocht doppelt so schnell. Gebacken wird nur im Lehmbackofen."),
            P.Table([.. stoveRows]),
            P.List(
                $"{Stoves.Kinds[0].Name}: Brennstoff hält {Stoves.Kinds[0].FuelLasts:0.#}-mal so lange wie in der Feuerstelle.",
                $"{Stoves.Kinds[1].Name}: zwei Töpfe zugleich bei gleichem Verbrauch.",
                $"{Stoves.Kinds[2].Name}: geschlossen, Regen löscht ihn nicht, die Glut hält das Essen warm, und er wärmt das ganze Haus.",
                $"{Stoves.Kinds[3].Name}: kocht an einer Welle von allein aus der Kiste daneben.",
                $"{Stoves.Kinds[4].Name}: kein eigenes Feuer; Hitze und Antrieb kommen als Dampf aus der Dampfmaschine.",
                $"{Stoves.Kinds[5].Name}: kein Feuer, kein Brennstoff und kein Rohr; ein Kabel genügt.",
                $"{Stoves.Kinds[6].Name}: sofort heiß, {Stoves.Kinds[6].CookSpeed:0}-mal so schnell, holt aus Vorräten bis {Stoves.Kinds[6].PantryReach} Blöcke weit und hält Fertiges warm und frisch, solange Strom anliegt."),
            P.Recipes([.. Stoves.Kinds.Select(k => k.First)]),
            P.Heading("Aufstellen und heizen"),
            P.List(
                "Auf festen Boden setzen; die Vorderseite zeigt zu dir. Rechtsklick öffnet. Abbauen gibt Herd und Inhalt.",
                "Brennstoff in „Brennstoff“, dann mit Feuerbohrer oder Fackel in der Hand 3 Sekunden die rechte Taste halten (nicht bei Dampfherd, Elektroherd und Induktionsherd).",
                "Er nimmt Stück für Stück aus dem Feld. Ohne etwas zum Garen und fast heiß brennt er viermal langsamer.",
                "Umschalt + Rechtsklick von außen legt ein Stück Brennstoff oder ein Stück zum Braten hinein.",
                "Nach dem Ausgehen bleibt Glut: Neuer Brennstoff fängt von selbst Feuer. Man sieht sie nur im Fenster.",
                $"Geschlossene Herde halten bei Glut {Stoves.EmberTemperature:0} °C; über 75 °C verdirbt darin nichts. Regen löscht nur die beiden offenen Herde."),
            P.Heading("Kochen"),
            P.List(
                "Wie an der Feuerstelle. Zwei Töpfe (ab dem Zweilochherd) haben eigene Felder („Topf A“, „Topf B“) und teilen sich das Feuer.",
                "Mit der leeren Schüssel schöpfst du erst aus Topf A, dann aus Topf B.",
                "Teig, rohe Pasteten, Kuchen und Keimkorn nimmt kein Herd an, Tiegel auch nicht."),
            P.Heading("Haus heizen"),
            P.Text($"Ab dem gemauerten Herd (Eisenzeit): Steht der Herd in einem geschlossenen Raum (höchstens {Rooms.MaxSize} Blöcke in jede Richtung) und brennt, glimmt, steht unter Dampf oder heizt mit Strom, heizt er den ganzen Raum und regelt ihn auf {Thermal.StoveTarget:0} °C."),
            P.Heading("Anschließen"),
            P.List(
                $"Bratenwender: die Welle an die Rückseite oder eine Seite (nicht vorn), er braucht {Mechanics.Demand(Stoves.Kinds[3].First)} Kraft. Ohne Kraft bedienst du ihn wie den gemauerten Herd.",
                $"Dampfherd: Wasserrohre von seiner Rückseite zum Speisewasserstutzen einer Dampfmaschine führen (oder ihn direkt daran stellen). Brennt sie und hat Wasser, ist er {Stoves.SteamTemperature:0} °C heiß und braucht weder Feuer noch Welle.",
                $"Elektroherd: ein Kabel an eine Seite. Er braucht {Electrics.StoveWattsPerPot:0} W je Topf, der kocht, der Induktionsherd {Stoves.Kinds[6].WattsPerPot:0} W, dafür nur halb so lange."),
            P.Heading("Von allein aus der Kiste"),
            P.List(
                "Truhe, Vorratsgefäß, Trichter oder Legenest direkt an einer der sechs Seiten.",
                $"Der Elektroherd braucht keine Kiste an der Seite: Er kocht mit Strom aus allen Truhen, Vorratsgefäßen, Kühlschränken und Gefriertruhen bis {Stoves.PantryReach} Blöcke weit, der Induktionsherd bis {Stoves.Kinds[6].PantryReach}.",
                "Koche einmal selbst. Danach merkt er sich je Topf Zutaten und Mengen, beim Feld „Garen“ das Bratgut.",
                "Er stellt die fertige Mahlzeit in die Kiste und holt leeren Kochtopf und Zutaten wieder heraus. Leg also leere Töpfe mit hinein.",
                "Der Bratenwender holt sich auch Brennstoff (heiß genug für das Gargut). Ist er ganz aus, zünde ihn einmal an.",
                "Fehlt etwas, wartet er; das Fenster sagt, worauf. Nimmst du Topf oder Bratgut selbst aus „Garen“, vergisst er es."),
            P.See("guide:feuerstelle", "guide:kochtopf", "guide:backofen", "guide:raeder", "guide:dampf", "guide:strom", "guide:wetter"),
        ],
        [.. Variants(BlockIds.StoveFrom, BlockIds.StoveEnd - BlockIds.StoveFrom), .. Variants(BlockIds.ElectricStove, Stoves.Kinds[5].Variants), .. Variants(Content.EpochIds.Induction, Stoves.Kinds[6].Variants)]);

        // ---------------- Backofen ----------------
        string toppings = string.Join(", ", ItemRegistry.All.Where(d => Sandwiches.IsTopping(d.Id)).Select(d => d.Name));
        string fillings = string.Join(", ", ItemRegistry.All.Where(d => Pies.IsFilling(d.Id)).Select(d => d.Name));

        yield return new LexiconPage("guide:backofen", Fire, "Backofen, Brot und Pasteten",
        [
            P.Heading("Der Lehmbackofen"),
            P.Text($"Er wird am Boden aus Feuerton geformt wie ein Topf ({Workpieces.Making(BlockIds.ClayOven).Single().Cost} Klumpen), danach stellst du ihn auf. Brennen musst du ihn nicht vorher."),
            P.Recipes(BlockIds.ClayOven),
            P.List(
                $"Rechtsklick legt hinein, was du in der Hand hast: ein Scheit, einen Teig, eine rohe Pastete, einen Kuchen oder bis zu {Baking.GrainPerSpot} Keimkörner, mit Strg fünfmal so viel. Die leere Hand nimmt je Klick einen Backplatz heraus, zuerst Fertiges, zuletzt das Holz.",
                $"Nur Feuerholz als Brennstoff, 2 bis {Baking.MaxWood} Scheite. Ein Scheit reicht nicht.",
                $"Anzünden: Feuerbohrer oder Fackel, rechte Taste {FireRules.IgniteSecondsFire:0} Sekunden.",
                $"Er heizt bis {Baking.MaxTemperature:0} °C. Gebacken wird erst, wenn das Feuer aus ist, in der Nachhitze ab {Baking.BakeTemperature:0} °C.",
                $"Jedes Scheit gibt {Baking.HoldHoursPerWood:0.#} Spielstunden Nachhitze, höchstens {Baking.MaxWood * Baking.HoldHoursPerWood:0.#}.",
                $"{Baking.Slots} Backplätze, ein Teig braucht {Baking.BakeSeconds:0} Sekunden bis zum fertigen Brot.",
                "Schau den Ofen an: Dann stehen Hitze, Restzeit, Backstand und Holz da."),
            P.Heading("Brot"),
            P.List(
                "Körner, Leinsamen, Sonnenblumenkerne oder geschälten Maniok in der Mühle zu Mehl mahlen: an der Handmühle oben auf dem Läuferstein die rechte Taste halten. Jedes Getreide gibt sein eigenes Mehl.",
                "Mehl und einen Eimer Wasser ins Raster: Je Mehl und Liter Wasser gibt es 1 Teig desselben Getreides, der Rest bleibt im Eimer. Meerwasser ist zu salzig.",
                $"Im Ofen wird der Teig erst halbgebacken, nach {Baking.BakeSeconds:0} Sekunden fertiges Brot, und bleibt es liegen, verkohlt es nach {Baking.BakeSeconds * Baking.BreadStage:0} weiteren Sekunden. Sieh also rechtzeitig nach.",
                $"Fertiges Dinkelbrot sättigt {Baking.LoafSatiety:0}, Reisbrot {Breads.PerfectSatiety(Breads.Rice):0}, Leinbrot {Breads.PerfectSatiety(Breads.Flax):0}; halbgebacken und verkohlt weniger. Halbgebackenes kann man später fertig backen.",
                $"Ein fertiges Brot auf den Boden oder einen Tisch legen und mit dem Messer schneiden: {Breads.Slices(Breads.Flax)} bis {Baking.SlicesPerLoaf} Scheiben zu je {Baking.SliceSatiety:0}.",
                "Ohne Ofen: Teig im Feld „Garen“ der Feuerstelle wird gleich verkohltes Brot."),
            P.Recipes(ItemIds.Dough, ItemIds.BreadSlice),
            P.Heading("Brotbrett: Sandwich"),
            P.List(
                "Rechtsklick mit einem Ding legt es auf das Brett, mit leerer Hand nimmst du alles herunter.",
                $"Erst eine Brotscheibe, dann bis zu {Sandwiches.MaxToppings} Beläge (oder Rührei aus der Schüssel), eine zweite Scheibe: Sandwich. Ohne sie: belegtes Brot.",
                "Zu Eintopf oder Suppe in der Schüssel legst du eine Scheibe ohne Belag dazu (+90 Getreide).",
                "Beläge: " + toppings + "."),
            P.Heading("Pastete"),
            P.List(
                $"{Pies.BaseDough} Teig auf das leere Brett, dann {Pies.Layers} Schichten aus je {Pies.PerLayer} gleichen Füllungen, als Deckel wahlweise noch 1 Teig.",
                "Mit leerer Hand nehmen und im Ofen backen.",
                "Füllungen: " + fillings + "."),
            P.Heading("Rührkuchen"),
            P.List(
                $"Auf das leere Brett: {Pies.CakeFlour} Mehl, dann ein Ei, zweimal Obst (Beeren oder Ananasscheiben) und zuletzt 1 Liter Milch aus dem Eimer.",
                "Mit leerer Hand nehmen und backen."),
            P.Heading("Anschneiden"),
            P.Text($"Gebackene Pasteten und Kuchen aufs Brett legen und mit dem Messer rechts klicken: {Pies.Pieces} Stücke (das Messer nutzt sich ab). Mit leerer Hand nimmst du den Rest."),
            P.Recipes(BlockIds.BreadBoard),
            P.See("guide:feuerstelle", "guide:kochtopf", "guide:vorraete", "guide:ackerbau", "guide:maschinen"),
        ],
        [
            .. Variants(BlockIds.ClayOven, 12), .. Variants(BlockIds.BreadBoard, 4), .. Breads.Flours, .. Breads.Doughs, .. Breads.PartBaked, .. Breads.Perfect, .. Breads.Charred,
            ItemIds.BreadSlice,
            ItemIds.Sandwich, ItemIds.OpenBread, ItemIds.RawPie, ItemIds.Pie, ItemIds.PieSlice, ItemIds.RawCake, ItemIds.Cake, ItemIds.CakeSlice,
        ]);

        foreach (var page in LarderPages()) yield return page; // Guides.Larder.cs

        // ---------------- Vorräte ----------------
        var shelfRows = new List<string> { "Essen|hält (Tage)" };
        foreach (ushort id in new[]
                 {
                     ItemIds.RawMeat, ItemIds.CookedMeat, ItemIds.CookedPoultry, ItemIds.RawFillet, ItemIds.FriedFillet, ItemIds.CookedEgg, ItemIds.Egg, ItemIds.Quark, ItemIds.Cheese,
                     ItemIds.Tallow, ItemIds.Berries, ItemIds.Cranberries, ItemIds.Grapes, ItemIds.Carrot, ItemIds.Onion, ItemIds.Turnip, ItemIds.Cabbage,
                     ItemIds.Parsnip, ItemIds.Fennel, ItemIds.CassavaRaw, ItemIds.Cassava, ItemIds.Pineapple, ItemIds.PineappleSlice,
                     ItemIds.Pumpkin, ItemIds.PumpkinSlice, ItemIds.Wheat, ItemIds.Soybean, ItemIds.Malt, ItemIds.Dough, ItemIds.SpeltPartBaked, ItemIds.Loaf,
                     ItemIds.BreadSlice, ItemIds.Bread, ItemIds.Sandwich, ItemIds.RawPie, ItemIds.Pie, ItemIds.PieSlice, ItemIds.RoastedGrain,
                 })
            shelfRows.Add($"{NameOf(id)}|{Days(id)}");
        var tempRows = new List<string> { "Temperatur (°C)|Verderben läuft mit" };
        foreach (int t in new[] { 0, 2, 5, 8, 10 })
            tempRows.Add($"{t}|{Farming.PerishRate(t) * 100:0} %");

        yield return new LexiconPage("guide:vorraete", Fire, "Vorräte und Verderben",
        [
            P.Text($"Essen verdirbt mit der Zeit. Beim Namen steht, wie lange es noch frisch ist. Ist die Frist um, wird daraus „{NameOf(ItemIds.Rot)}“; man braucht es für Dünger. Eine verdorbene Mahlzeit lässt Schüssel oder Topf zurück, ein Saft den Becher. Die Zahlen sind Spieltage. Auch manche Heilmittel verderben, andere nicht (Artikel Heilmittel und Verarzten)."),
            P.Table([.. shelfRows]),
            P.Heading("Kühl lagern"),
            P.Text($"Wie schnell Essen verdirbt, hängt nur von der Temperatur ab, im Gepäck wie in Truhen und Gefäßen: ab {Farming.PerishFullFrom:0} °C voll, darunter langsamer, bei 0 °C und darunter ist es gefroren und hält ewig. Das Fenster der Truhe zeigt die Temperatur dort."),
            P.Table([.. tempRows]),
            P.Text($"Die Stufen vom Keller bis zur Gefriertruhe, wenn es ringsum {Stainless.Degrees(Heat.Ambient)} hat:"),
            P.Table(ColdLadder()), // Guides.Icebox.cs
            P.Heading("Vorratsgefäß"),
            P.List(
                $"Aus Ton formen und brennen. Gemüse verdirbt darin mit {Farming.VesselFactor(ItemIds.Carrot) * 100:0} %, Getreide mit {Farming.VesselFactor(ItemIds.Wheat) * 100:0} % der Geschwindigkeit.",
                "Setzen wie einen Block, Rechtsklick öffnet es.",
                "Ein Standkorb aus Schilf ist schneller gemacht, hält Essen aber nicht länger frisch als eine Truhe."),
            P.Show(BlockIds.Vessel),
            P.Heading("Wachstuch"),
            P.Recipes(ItemIds.WaxCloth),
            P.List(
                $"Wachstuch und Essen allein ins Handwerksfeld legen: Bis zu {Wrapping.Pieces} gleiche Stücke werden eingewickelt, Brote, Pasteten und Kuchen einzeln.",
                $"Darin verdirbt alles nur mit {Wrapping.Rate * 100:0} % der Geschwindigkeit, im Gepäck genauso wie in der Truhe im Keller.",
                "Rechte Maustaste halten isst direkt daraus. Allein ins Handwerksfeld gelegt, wird es ausgepackt.",
                $"Ein Tuch hält {Wrapping.Uses}-mal, danach bleibt das Leinen. Verdirbt der Inhalt, bleibt es heil.",
                "Was in Schüssel, Topf oder Becher steckt, lässt sich nicht einwickeln."),
            P.Heading("Keller"),
            P.List(
                $"Ein kleiner, ganz geschlossener Raum: innen höchstens {Rooms.CellarSize} Blöcke in jede Richtung (oder eine Seite bis {Rooms.CellarLongSide} bei höchstens {Rooms.CellarMaxCells} freien Blöcken). Eine geschlossene Tür zählt als Wand.",
                $"Wände, Boden und Decke aus Stein, Erde, Ton oder Ziegeln kühlen; Holzwände und Fenster zum Himmel verschlechtern es.",
                $"Ringsum Stein und Erde hält er sich bei etwa {Farming.CellarTemperature:0} °C, schlechter gebaut wärmer, nie wärmer als draußen. Dann verdirbt Essen mit {Farming.PerishRate(Farming.CellarTemperature) * 100:0} %.",
                "Tief liegen muss er nicht, es zählen Größe, Wände und Dunkelheit. Im Winter friert aber nur ein in die Erde gegrabener Keller auch neben geheizten Räumen durch.",
                "Eis oder ein Klimagerät kühlen ihn weiter. Ein Feuer darin macht ihn zum geheizten Raum.",
                "Nur im Keller reift Käse."),
            P.Heading("Eistruhe und Eisschrank"),
            P.Text($"Beide haben ein Fach für Eis oder Schnee. Solange welches darin liegt, bleibt es innen kühl, ganz ohne Strom. Die Eistruhe baust du schon aus Brettern und Trockengras. Mehr dazu im Artikel über Eis und Schnee."),
            P.Show(BlockIds.IceChest, BlockIds.IceCabinet),
            P.Heading("Kühlschrank"),
            P.Text($"Mit Strom hält er {Farming.FridgeTemperature:0} °C, und Essen verdirbt darin nur mit {Farming.FridgeRate * 100:0} % der Geschwindigkeit. Käse reift darin nicht. Mehr dazu im Artikel über elektrische Geräte."),
            P.Text($"Die Gefriertruhe hält {Stainless.Degrees(Stainless.FreezerTemperature)}. Darin verdirbt Essen praktisch nicht mehr, ein ganzer Winter lässt sich einlagern. Mehr dazu im Artikel über Edelstahl."),
            P.Heading("Warm hält auch"),
            P.Text("In einer heißen Feuerstelle oder einem heißen Herd (über 75 °C) verdirbt nichts, solange jemand in der Nähe ist. Eier im Legenest verderben nicht."),
            P.See("guide:eis", "guide:kochtopf", "guide:herden", "guide:getraenke", "guide:lager", "guide:stromgeraete", "guide:wetter", "guide:ackerbau", "guide:heilen", "guide:trocknen", "guide:raeuchern", "guide:vorrat", "guide:raumwaerme"),
        ],
        [BlockIds.Vessel, ItemIds.Rot, ItemIds.WaxCloth, .. Enumerable.Range(ItemIds.WrappedFood, ItemIds.WrappedCakeSlice - ItemIds.WrappedFood + 1).Select(i => (ushort)i)]);
        yield return RoomHeatPage(); // Guides.RoomHeat.cs
        yield return RoomSmokePage(); // Guides.RoomSmoke.cs
        foreach (var page in DryPages()) yield return page; // Guides.Larder.Drying.cs
        foreach (var page in SmokePages()) yield return page; // Guides.Larder.Smoke.cs

        // ---------------- Getränke ----------------
        var drinkRows = new List<string> { "Getränk|entsteht aus|Alkohol" };
        foreach (var d in Drinks.All.Where(d => d.Cup != 0))
        {
            var source = Drinks.All.FirstOrDefault(o => o.Ferments == d.Liquid);
            string from = source is not null ? $"{source.Name} im Fass, {source.Hours / 24:0} Tage"
                : d.Distilled ? $"{Drinks.All.First(o => o.Distils == d.Liquid).Name} in der Destille"
                : $"{d.FruitCount} × {NameOf(d.Fruit)} in der Obstpresse{(d.FruitLiters > 1 ? $" geben {d.FruitLiters} Liter" : " je Liter")}";
            drinkRows.Add($"{d.Name}|{from}|{(d.Alcohol == 0 ? "–" : d.Distilled ? "stark" : "leicht")}");
        }

        yield return new LexiconPage("guide:getraenke", Fire, "Getränke",
        [
            P.Heading("Obstpresse"),
            P.Recipes(BlockIds.FruitPress),
            P.List(
                $"Rechtsklick mit Trauben, Beeren, Ananasscheiben, Honigwaben oder Leinsamen füllt den Korb (bis {Drinks.PressFruit}).",
                "Mit einem leeren Eimer (oder einem mit demselben Saft) rechts darauf klicken: Er kommt darunter.",
                $"Mit leerer Hand die rechte Taste {Drinks.PressSeconds:0} Sekunden halten: pressen. {Drinks.FruitPerPress} Früchte geben {Drinks.LitersPerPress} Liter, {Drinks.CombsPerLiter} Waben 1 Liter Honig und je Wabe 1 Bienenwachs, {StuffItems.GrainPerLiter} Leinsamen 1 Liter Leinöl für die Öllampe.",
                "Mit Becher rechts klicken schöpft Saft; Umschalt + Rechtsklick mit leerer Hand nimmt Eimer oder Früchte zurück.",
                $"Eine senkrechte Welle von oben ({PowerNet.HandGearDemand} Kraft) dreht die Spindel ohne Hand, sobald eine ganze Ladung im Korb liegt. Greifer und Trichter legen Früchte und leere Eimer nach und nehmen den vollen Eimer; Wachs fällt daneben."),
            P.Heading("Eimer, Becher und Fass"),
            P.List(
                $"Eimer: {Recipes.CostOf(ItemIds.Bucket)}. Er fasst {Barrels.BucketLiters} Liter. Mit dem leeren Eimer rechts auf Wasser füllt ihn.",
                "Umschalt + Rechtsklick stellt den Eimer mit allem, was darin ist, auf den Boden. Mit leerer Hand hebst du ihn auf.",
                "Wasser kippst du mit Strg + Rechtsklick auf den Boden aus, immer den ganzen Eimer. Ohne Strg bleibt es drin, andere Flüssigkeiten immer.",
                $"Ein voller Eimer Süßwasser wird dabei zu einer Quelle. Sie fließt bis zu {BlockIds.WaterFlowLevels} Blöcke weit, und zwischen zwei Quellen entsteht eine neue: So füllst du Gräben und bewässerst Felder.",
                "Mit dem leeren Eimer nimmst du die Quelle wieder mit. Flüsse bleiben, wie sie sind, und Seen und Meer füllen sich nach.",
                "Ein angebrochener Eimer und Meerwasser versickern nur. Mit Strg schöpfst du einen Liter, die Quelle bleibt.",
                $"Ein Fass fasst {Barrels.Liters} Liter einer Flüssigkeit. Eimer rechts darauf: hineingießen, leerer Eimer: herausschöpfen.",
                "Mit Strg schöpft und gießt der Eimer nur einen Liter: am Wasser, am Fass, an Tank, Siedepfanne und Destille.",
                "Fass und Eimer nehmen auch Eis und kühlen damit den Raum (Artikel Eis und Schnee).",
                "Tonbecher rechts auf ein Fass nimmt 1 Liter. Trinken: rechte Taste halten; der Becher bleibt dir."),
            P.Recipes(BlockIds.Barrel, ItemIds.Bucket),
            P.Heading("Im Fass"),
            P.List(
                "Das Fenster hat ein Feld „Zutat“ und eines für das Ergebnis. Löschkalk, Mörtel und Lake mischen sich sofort, alles andere braucht Zeit: Das Fenster sagt, was entsteht und wie lange es noch dauert. Gezählt wird nach dem Kalender, auch wenn du weg bist oder schläfst.",
                "Verbraucht wird erst am Ende. Wer nachlegt, wartet anteilig länger; fehlt etwas, hält der Ansatz an, bis es wieder reicht.",
                $"Saft wird nach {Drinks.WineHours / 24:0} Tagen Wein.",
                $"Keimkorn: 1 Liter Wasser je 4 Körner (Dinkel, Roggen, Reis oder Amaranth), {Barrels.After(Barrels.SproutHours)} sind sie gekeimt. Im heißen Backofen wird daraus Malz (bis {Baking.GrainPerSpot} je Platz).",
                $"Würze: 1 Malz je Liter Wasser, alles auf einmal, fertig {Barrels.After(Barrels.MashHours)}. Nach weiteren {Drinks.AleHours / 24:0} Tagen werden aus {Drinks.AleLiters} Litern Würze 1 Liter Bier.",
                $"Maische: Dinkel-, Roggen-, Reis-, Amaranth- oder Maniokmehl statt Malz, 1 je Liter Wasser. Sie gärt ebenso lange und ebenso knapp, jede zu ihrer eigenen Sorte.",
                $"Honig aus der Presse wird nach {Drinks.MeadHours / 24:0} Tagen 1 : 1 zu Met.",
                $"Mindestens {Dairy.CurdLiters} Liter Milch mit einem Stück Eingelegtem geben nach {Dairy.CurdHours:0} Stunden {Dairy.QuarkPerBatch} Quark.",
                $"Heilmittel: Wodka mit {HealingTinctures.HerbsPerLiter} Schafgarbe oder Lavendel je Liter wird {Barrels.After(HealingTinctures.SteepHours)} zu Kräutertinktur, aus 1 Liter werden {HealingTinctures.YieldPerLiter} (darum fasst das Fass nur {Barrels.CapacityOf(ItemIds.VodkaLiquid)} Liter Wodka). "
                + $"Mit {HealingTinctures.CombsPerLiter} Honigwaben je Liter, dann {HealingTinctures.LavenderPerLiter} Lavendel je Liter wird daraus {Barrels.After(HealingTinctures.SteepHours)} Heiltrank; ein Becher schöpft einen Liter (Artikel Heilmittel und Verarzten).",
                $"Verdorbenes in einem trockenen Fass wird {Barrels.After(StuffItems.CompostHours)} zu Kompost.",
                "Gießt du nach, beginnt die Gärzeit teilweise von vorn."),
            P.Table([.. drinkRows]),
            P.Heading("Destille"),
            P.Recipes(BlockIds.Still),
            P.List(
                "Auf eine Feuerstelle oder einen Kochherd setzen. Rechtsklick mit Eimer: Bier, Obstwein oder Met in den Kessel, Wasser in das Kühlfass.",
                $"Solange das Feuer darunter brennt oder der Herd heiß ist, destilliert sie: {Distilling.SecondsPerLiter:0} Sekunden je Liter. {Distilling.BeerPerSpirit} Liter geben 1 Liter: Bier Wodka, ein Obstwein seinen Obstbrand, Brotfruchtwein Brotfruchtwodka, Met Metbrand und jedes Mehlbier seinen eigenen Brand; ohne Kühlwasser nur halb so viel.",
                "Im Kessel und in der Vorlage steht immer nur eine Sorte. Für eine andere erst leeren.",
                "Mit Becher oder leerem Eimer holst du den Brand heraus. Rechtsklick mit leerer Hand zeigt den Stand."),
            P.Heading("Alkohol"),
            P.Text($"Alkohol steigt zu Kopf, die Sicht schwankt. Er verfliegt in bis zu {Vitals.SoberSeconds / 60:0} Minuten. Wodka und andere Brände sind stärker und nähren nicht, Met gibt nur Sättigung."),
            P.See("guide:bienen", "guide:heilen", "guide:ackerbau", "guide:herden", "guide:backofen", "guide:bauen", "guide:vorraete"),
        ],
        [
            .. Variants(BlockIds.FruitPress, 12), .. Variants(BlockIds.Still, 8), BlockIds.Barrel, ItemIds.Bucket, ItemIds.BucketWater,
            ItemIds.Cup, ItemIds.Grapes, BlockIds.GrapeVine, BlockIds.GrapeVineRipe, ItemIds.SoakedGrain, ItemIds.Malt,
            .. Drinks.All.Where(d => d.Cup != 0).Select(d => d.Cup),
            .. Drinks.All.Where(d => d.Liquid is not (ItemIds.HoneyLiquid or ItemIds.LinseedOil or Content.Orchard.OrchardItems.OliveOil) && !Content.PantryRules.IsLiquid(d.Liquid)).Select(d => d.Bucket),
        ]);

        // ---------------- Bienen ----------------
        yield return new LexiconPage("guide:bienen", Fire, "Bienen und Honig",
        [
            P.Heading("Wilde Stöcke"),
            P.Text($"In warmen, feuchten Wäldern hängen Bienenstöcke an Stämmen. Abbauen gibt {Bees.CombsPerHive} Waben; sie fallen auch, wenn der Stamm gefällt wird."),
            P.Heading("Bienenkorb"),
            P.Recipes(BlockIds.Skep),
            P.List(
                $"Korb bis {Bees.RangeH} Blöcke waagerecht und {Bees.RangeV} senkrecht neben ein Volk setzen (wilder Stock oder belegter Korb).",
                $"Er braucht mindestens {Bees.MinFlowers} Blumen in der Nähe, für jedes weitere Volk {Bees.FlowersPerColony} mehr. Dann zieht nach 1 bis 10 Tagen ein Schwarm ein, bei vielen Blumen schneller.",
                $"Ein belegter Korb ist nach {Bees.FillHours / 24:0} Tagen voll. Bei {Bees.SleepTemperature:0} °C und darunter ruhen die Bienen, bei {Bees.ResetTemperature:0} °C verlieren sie Fortschritt.",
                "Rechtsklick auf den Korb zeigt, wie es steht.",
                "Baust du einen belegten, noch nicht vollen Korb ab, nimmst du das Volk mit."),
            P.Heading("Ernten"),
            P.List(
                $"Vollen Korb abbauen: {Bees.CombsPerSkep} Waben und {Bees.ReedBackMin} bis {Bees.ReedBackMax} Schilfhalme. Der Korb ist danach weg.",
                $"Ohne Rauch jagt dich danach das ganze Volk, bis zu {Content.Thrown.ThrownKinds.BeeSeconds / 60:0} Minuten lang. Das gilt auch für wilde Stöcke; wie du es loswirst, steht auf der Seite „Imkern“.",
                "Aus Klotzbeute und Magazinbeute erntest du, ohne den Stock zu zerstören."),
            P.Heading("Honig und Wachs"),
            P.List(
                $"{Drinks.CombsPerLiter} Waben geben 1 Liter Honig und je Wabe 1 Bienenwachs: mit der Hand über einem Eimer am Boden ausgepresst ({CombPress.Seconds:0} Sekunden halten) oder in der Obstpresse.",
                "Honig gärt im Fass zu Met. Wachs füllt die Öllampe, wird im Kochtopf zu Kerzen und im Raster zu Wachsplatten für die Rähmchen."),
            P.See("guide:beuten", "guide:imkern", "guide:getraenke", "guide:licht", "guide:ackerbau"),
        ],
        [
            .. Variants(BlockIds.WildHive, 4), .. Variants(BlockIds.Skep, 12), ItemIds.Honeycomb, ItemIds.Beeswax, ItemIds.BucketHoney,
        ]);
        yield return HivePage(); // Guides.Hives.cs
        yield return ApiaryPage(); // Guides.Apiary.cs
        yield return AutoHivePage();
    }
}
