using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using MetalData = Selfcraft.Core.Items.Metals;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> CraftPages()
    {
        static ushort[] Variants(ushort first, int count) => [.. Enumerable.Range(first, count).Select(i => (ushort)i)];

        yield return new LexiconPage("guide:herstellen", Craft, "Herstellen im Raster und Werkzeuge",
        [
            P.Heading("Im Raster herstellen"),
            P.List(
                "E öffnet das Inventar mit dem Raster aus 3 × 3 Feldern.",
                "Leg die Zutaten in der Form des Rezepts hinein. Die Form darf im Raster verschoben und gespiegelt liegen.",
                "Manche Felder brauchen mehr als ein Stück; das Rezept zeigt die Zahl.",
                "Klick auf das Ergebnis: einmal herstellen. Umschalt + Klick: so oft, wie es geht (höchstens 64).",
                "Werkzeuge im Raster (etwa Messer oder Beil) werden nicht verbraucht, nutzen sich aber je Herstellung um einen Punkt ab.",
                "Bretter behalten die Holzart des ersten Stamms.",
                "Schließt du das Inventar, kommt alles aus dem Raster ins Gepäck zurück."),
            P.Heading("Rezepte nachschlagen"),
            P.List(
                "Rechts im Inventar steht die Liste aller Gegenstände mit Suchfeld.",
                "Linksklick zeigt, wie man etwas herstellt. Rechtsklick zeigt, wofür man es braucht. Mit dem Mausrad blätterst du.",
                "„Ins Raster legen“ holt die Zutaten hinein. Was fehlt, ist rot. An einem Lagerbrett nimmt der Knopf aus dem Lager. Solange ein Block geöffnet ist, geht er nicht."),
            P.Heading("Einige Grundrezepte"),
            P.Recipes(ItemIds.Cordage, ItemIds.Firewood, ItemIds.FireDrill, BlockIds.Planks, ItemIds.Linen),
            P.Heading("Abbauen mit dem richtigen Werkzeug"),
            P.Table(
                "Material|Werkzeug",
                "Stein, Erz|Spitzhacke",
                "Holz|Beil",
                "Erde, Sand, Kies, Ton|Schaufel",
                "Laub, Pflanzen|Messer"),
            P.List(
                "Mit dem passenden Werkzeug geht es viel schneller. Steht beim Anschauen „Mindestens …“, geht es nur damit: Alles Schwächere prallt ab, und der Block bleibt stehen.",
                "Gestein braucht mindestens eine Spitzhacke aus Kupfer, Eisenerze und Steinkohle eine aus Bronze.",
                "Ohne Spitzhacke gräbst du dich nicht durch Fels. Nimm in Höhlen etwas Erde mit, dann baust du dir jederzeit eine Treppe hinaus.",
                "Ein Werkzeug hält nur eine bestimmte Zahl von Schlägen; die Zahl steht beim Namen. Ist sie aufgebraucht, zerbricht es."),
            P.Heading("Bäume fällen"),
            P.List(
                "Ab dem Stamm, den du abbaust, fällt der Baum ganz: Triff ihn unten, dann bleibt nichts stehen. Triffst du einen Ast, fällt nur der Ast.",
                "Mit dem Beil gibt jeder Stamm sein Holz und kostet einen Punkt Haltbarkeit. Ohne Beil dauert es viel länger, und es gibt kein Holz.",
                "Je größer der Baum, desto länger dauert es. Nachbarbäume bleiben stehen.",
                "Das Laub verschwindet gleich danach und gibt Stöcke und Samen, als hättest du es abgebaut.",
                "Das Handbeil schlägt einen einzelnen Stamm heraus, der Baum bleibt stehen. Selbst gesetzte Stämme fallen nie mit."),
            P.See("guide:werkzeuge", "guide:klopfen", "guide:erze", "guide:amboss", "guide:lager"),
        ], [ItemIds.Cordage, ItemIds.FlaxFibers, ItemIds.Linen, BlockIds.Planks]);

        var metals = ToolMaterials.All.Select(m => m.Metal).ToList();
        var metalRows = new List<string> { "Werkstoff|Spitzhacke hält|Tempo|Schaden Schwert" };
        metalRows.AddRange(metals.Select(m =>
            $"{MetalData.Name(m)}|{WearRules.Lasts(MetalData.Durability(m, MetalTool.Pickaxe))}|{MetalData.ToolInfoOf(m, MetalTool.Pickaxe).Speed:0.#}|{MetalData.ToolInfoOf(m, MetalTool.Sword).Damage:0.#}"));

        string IngotsFor(ToolForm form) =>
            Forging.All.FirstOrDefault(r => r.Output.Id == ToolForms.Of(Metal.Bronze, form)) is { Ingots: > 0 } r ? $"{r.Ingots}" : "–";
        var formRows = new List<string> { "Zweite Form|statt|Barren" };
        foreach (var (form, name, instead) in new[]
                 {
                     (ToolForm.Hatchet, "Handbeil", "Beil"), (ToolForm.Mattock, "Keilhaue", "Spitzhacke"),
                     (ToolForm.BroadShovel, "Breitschaufel", "Schaufel"), (ToolForm.Karst, "Karst", "Hacke"),
                     (ToolForm.Cleaver, "Hackmesser", "Messer"), (ToolForm.Longsword, "Langschwert", "Schwert"),
                     (ToolForm.Sledge, "Vorschlaghammer", "Hammer"), (ToolForm.Sickle, "Sichel", "Sense"),
                 })
            formRows.Add($"{name}|{instead}|{IngotsFor(form)}");

        ushort[] stoneTools =
        [
            ItemIds.WoodClub, ItemIds.StoneClub, ItemIds.WoodMallet, ItemIds.StoneMallet, ItemIds.FlintSickle, ItemIds.BoneSickle,
        ];

        yield return new LexiconPage("guide:werkzeuge", Craft, "Werkzeugformen und Werkstoffe",
        [
            P.Text("Werkzeuge gibt es aus Feuerstein, Stein, Knochen und Holz und später aus Metall. Fast jedes hat eine zweite Form, die etwas anderes kann."),
            P.Heading("Steinzeit"),
            P.List(
                "Messer, Beil, Schaufel, Hacke und Speer: Kopf klopfen und im Raster über einen Stock legen.",
                "Messer und Beil gehen auch mit einem Knochen als Stiel und halten dann länger.",
                "Feuerstein hält besser als Stein. Eine Spitzhacke und einen Meißel aus Stein gibt es nicht, beide beginnen mit Kupfer."),
            P.Recipes(ItemIds.FlintKnife, ItemIds.FlintAxe, ItemIds.FlintShovel, ItemIds.FlintHoe),
            P.Heading("Keulen, Klöpfel und Sicheln"),
            P.Recipes(stoneTools),
            P.List(
                "Keulen sind billige Schlagwaffen.",
                "Klöpfel und Schlägel taugen zum Meißeln. Schmieden kann man nur mit einem Hammer aus Metall.",
                "Die Sichel aus Stein bringt beim Ernten ein Viertel mehr Ertrag, die aus Metall die Hälfte mehr, und aus hohem Gras zwei Trockengras statt eins."),
            P.Heading("Metall"),
            P.Text("Kupfer, Bronze, Eisen und Stahl schmiedet man am Amboss (oder gießt sie). Je besser das Metall, desto schneller und haltbarer:"),
            P.Table([.. metalRows]),
            P.Heading("Zweite Formen aus Metall"),
            P.Text("Sie stehen in der Vorlagenwahl am Amboss und lassen sich nur schmieden, nicht gießen:"),
            P.Table([.. formRows]),
            P.List([.. ToolForms.MetalForms.Select(f => ToolForms.Note(ToolForms.Of(Metal.Iron, f)))]),
            P.List(
                "Schwere Zange: hält dreimal so lange. Schwerer Meißel: hält doppelt so lange und schont den Hammer. Beide kosten zwei Barren."),
            P.Heading("Maschinenzeit"),
            P.Recipes(ItemIds.CrankSaw, ItemIds.BreastDrill),
            P.List(
                ToolForms.Note(ItemIds.CrankSaw),
                ToolForms.Note(ItemIds.BreastDrill)),
            P.Text("Bohrhammer und Kettensäge arbeiten mit Strom (siehe Elektrische Lampen und Geräte)."),
            P.See("guide:herstellen", "guide:klopfen", "guide:amboss", "guide:haerten", "guide:tiegel", "guide:stromgeraete", "guide:kampf", "guide:jagd"),
        ],
        [
            .. ItemRegistry.All.Where(d => d.Tool is { } t && !ToolForms.WarForms.Contains(t.Form) && t.Form != ToolForm.Mallet
                                           && t.Form != ToolForm.Longsword && !ElectricItems.IsPowered(d.Id) // stehen bei den Stromgeräten
                                           && t.Kind is ToolKind.Pickaxe or ToolKind.Axe or ToolKind.Shovel or ToolKind.Knife or ToolKind.Hoe
                                               or ToolKind.Scythe).Select(d => d.Id),
            ItemIds.WoodClub, ItemIds.StoneClub,
        ]);

        var knapRows = new List<string> { "Vorlage|Stück|kostet" };
        foreach (var kind in new[] { WorkKind.Knapping, WorkKind.StoneKnapping })
            knapRows.AddRange(Workpieces.For(kind).Select(r =>
                $"{ItemRegistry.Get(r.Output.Id).Name}|{r.Output.Count}|{r.Cost} {ItemRegistry.Get(Workpieces.Material(kind)).Name}"));
        var clayRows = new List<string> { "Vorlage|Stück|Ton (Klumpen)" };
        clayRows.AddRange(Workpieces.For(WorkKind.Clay).Select(r => $"{ItemRegistry.Get(r.Output.Id).Name}|{r.Output.Count}|{r.Cost}"));
        clayRows.AddRange(Workpieces.For(WorkKind.FireClay).Select(r =>
            $"{ItemRegistry.Get(r.Output.Id).Name} (aus Feuerton)|{r.Output.Count}|{r.Cost}"));

        yield return new LexiconPage("guide:klopfen", Craft, "Klopfen und Formen",
        [
            P.Text("Steine klopfen und Ton formen geschieht nicht im Raster, sondern auf dem Boden, Würfel für Würfel."),
            P.Heading("Ein Werkstück hinlegen"),
            P.List(
                "Nimm Feuerstein, einen Steinbrocken oder einen Tonklumpen in die Hand und klicke rechts oben auf einen festen, ganzen Block. Darüber muss Platz sein.",
                "Wähle die Vorlage. Hast du noch keine gewählt, öffnet ein weiterer Rechtsklick auf das Stück die Auswahl erneut.",
                "Umschalt halten und mit der linken Taste gedrückt halten hebt das Werkstück wieder auf.",
                "Das Werkstück bleibt liegen, bis du weitermachst. Fertiges landet im Gepäck."),
            P.Heading("Feuerstein und Stein klopfen"),
            P.List(
                "Die Vorlage kostet das Material sofort beim Wählen.",
                "Mit der linken Taste Würfel abschlagen; gedrückt halten wiederholt den Schlag.",
                "Die hellen Würfel müssen weg, die dunklen sind die Vorlage.",
                "Triffst du einen dunklen Würfel, zerspringt der Stein und das Material ist verloren.",
                "F am Stein wechselt zwischen „von Hand“ und „von selbst“. Von selbst hältst du nur die linke Taste gedrückt: Jeder Schlag sitzt, es geht aber ruhig voran.",
                "Welche Art gewählt ist, steht oben beim Anschauen. Das Spiel merkt sie sich."),
            P.Table([.. knapRows]),
            P.Heading("Ton formen"),
            P.List(
                $"Die Vorlage kostet beim Wählen nichts. Der Ton kommt beim Setzen aus der Hand: ein Klumpen gibt {Workpieces.VoxelsPerClay} Würfel.",
                "Schicht für Schicht: Rechtsklick setzt einen Würfel an die anvisierte Seite, Linksklick nimmt ihn weg.",
                "Was in der Schicht noch fehlt, schimmert gelb; was zu viel ist, rot.",
                "F wechselt den Pinsel: 1 × 1, 2 × 2, 3 × 3 und „Schicht darunter übernehmen“.",
                "Ist der Ton in der Hand aus, nimm neuen in die Hand und mach weiter.",
                "Hebst du das Stück auf, bekommst du den Ton in ganzen Klumpen zurück."),
            P.Table([.. clayRows]),
            P.Heading("Woher der Ton kommt"),
            P.List(
                "Blauer Ton liegt am Ufer und unter dem Meeresspiegel, roter Ton in Flecken unter der Grasnarbe (nicht in Wüste und Kälte). Ein Block gibt 4 bis 5 Klumpen, beide formt man gleich.",
                "Feuerton braucht man für Feuerziegel und den Backofen. Er entsteht aus Tonklumpen und Feuersteinmehl."),
            P.Recipes(ItemIds.FireClay),
            P.Text("Bogenholz schnitzt du auf dieselbe Weise, aber mit einem Messer in der Hand (siehe Bogenbau)."),
            P.Text("Geformtes ist noch roh: Es muss in der Brenngrube gebrannt werden. Geklopfte Köpfe legst du im Raster über einen Stock."),
            P.See("guide:brenngrube", "guide:bogenbau", "guide:herstellen", "guide:werkzeuge", "guide:tiegel", "guide:bauen", "guide:licht", "guide:erze"),
        ],
        [
            ItemIds.Flint, ItemIds.StoneChunk, ItemIds.ClayBall, ItemIds.RedClayBall, ItemIds.FireClay, BlockIds.Clay, BlockIds.RedClay,
            BlockIds.FlintVein, BlockIds.WorkSpot,
            .. new[] { WorkKind.Knapping, WorkKind.StoneKnapping }.SelectMany(Workpieces.For).Select(r => r.Output.Id)
                .Where(id => ItemRegistry.Tool(id) is null && Hunting.ProjectileOf(id) is null && !ItemRegistry.Get(id).Key.Contains("arrowhead")),
        ]);

        string chiselStuff = string.Join(", ", Chiseled.Materials.Except(Masonry.Pairs).Where(m => !Rocks.Pairs.Contains(m) || Rocks.Is(m)).Select(m => ItemRegistry.Get(m).Name)) + ", Quadermauern, polierter Stein und Kalkputz jeder Art";

        yield return new LexiconPage("guide:meisseln", Craft, "Meißeln",
        [
            P.Text("Mit Meißel und Hammer nimmst du kleine Würfel aus einem Block heraus: für Stufen, Ornamente und Figuren."),
            P.Heading("So geht es"),
            P.List(
                "Meißel in die Hand, Hammer (oder Klöpfel oder Schlägel) in die Nebenhand. Die Taste X tauscht das gewählte Feld mit der Nebenhand.",
                $"Blicke auf den Block und klicke links. F wählt die Breite des Würfels: {string.Join(", ", Chiseled.Widths)} (von {Chiseled.Size} je Block).",
                "Jeder Schlag nutzt den Meißel um einen Punkt ab, jeder dritte auch den Hammer (beim schweren Meißel jeder sechste).",
                "Ist der letzte Würfel weg, ist der Block weg. Was darauf keinen Halt mehr hat, fällt herunter.",
                "Herausgeschlagene Würfel geben nichts. Baust du den gemeißelten Block ab, bekommst du einen ganzen Block seines Materials.",
                "Halbe Stufen kann man ohne Sprung hinaufgehen.",
                "Eine gemeißelte Wand schließt Raum und Keller weiter ab, solange kein Loch ganz hindurchgeht."),
            P.Heading("Was sich meißeln lässt"),
            P.Text(chiselStuff + ". Dazu der offene Konstruktionsblock: Was man danach einsetzt, nimmt seine Form an."),
            P.Heading("Werkzeug"),
            P.Text("Meißel gibt es ab Kupfer, man schmiedet sie am Amboss aus einem Barren (schwere aus zwei)."),
            P.Recipes(ItemIds.WoodMallet, ItemIds.StoneMallet),
            P.See("guide:amboss", "guide:werkzeuge", "guide:bauen"),
        ],
        [
            .. ItemRegistry.All.Where(d => d.Tool is { } t && (t.Kind == ToolKind.Chisel || t.Form == ToolForm.Mallet)).Select(d => d.Id),
            .. BlockRegistry.All.Where(b => Chiseled.Is(b.Id) && b.Id != BlockIds.Construct).Select(b => b.Id),
        ]);

        yield return new LexiconPage("guide:bauen", Craft, "Lehm, Mauern und Türen",
        [
            P.Heading("Blöcke setzen"),
            P.List(
                "Rechtsklick setzt den Block aus der Hand an die anvisierte Seite. Er braucht einen Nachbarblock.",
                "An Truhen, Türen und Stationen baust du mit gehaltener Umschalt-Taste; sonst öffnet der Klick sie."),
            P.Heading("Flechtzaun und Lehmflechtwerk"),
            P.List(
                "Ein Flechtzaun hält Tiere auf: Sie springen nicht darüber.",
                "Für eine Wand aus Lehmflechtwerk Lehmputz in die Hand nehmen und rechts auf den Zaun klicken: beim ersten Mal 6 Stück, dann zweimal je 1.",
                "Du musst die nötige Zahl in der Hand haben."),
            P.Recipes(BlockIds.WattleFence, ItemIds.Daub),
            P.Show(BlockIds.WattleFence, BlockIds.WattleDaub),
            P.Heading("Lehm und Steine"),
            P.Recipes(BlockIds.MudBrick, BlockIds.MudBrickDark, BlockIds.Cob, BlockIds.DryStoneWall),
            P.Text("Lehmziegel bröckeln beim Abbauen: im Mittel kommen nur etwa 85 von 100 zurück. Am billigsten baust du mit festgedrückter Erde (siehe Bauen mit Erde)."),
            P.Heading("Mörtel und Ziegelmauern"),
            P.List(
                "Kalkstein, Kreide oder Marmor in der Mühle zu Kalk mahlen (von Hand oder mit Kraft).",
                "Kalk in der Feuerstelle brennen: 2 Kalk geben 1 Branntkalk. Dafür braucht es 825 °C, also Holzkohle, Koks oder eine Kohle aus dem Berg.",
                "Branntkalk in das Feld „Zutat“ eines Fasses mit Wasser: 4 je Liter geben 1 Liter Löschkalk.",
                "Dann Sand hinein: 4 Sand je Liter Löschkalk geben 8 Mörtel.",
                "Ziegel und Feuerziegel formst du aus Ton und brennst sie in der Brenngrube.",
                "Schlackenstein gießt du aus der Schlacke des Hochofens; er mauert sich wie Ziegel und lässt sich meißeln."),
            P.Recipes(BlockIds.BrickWall, BlockIds.FireBrickWall, BlockIds.SlagBrick),
            P.Heading("Türen"),
            P.List(
                "Eine Tür braucht zwei freie Blöcke übereinander und festen Boden. Rechtsklick öffnet und schließt sie.",
                $"Die einfache Brettertür fällt bei jedem Öffnen oder Schließen mit {Doors.CrudeFallChance * 100:0} % aus den Angeln und liegt dann als Gegenstand da.",
                "Ein Hebel öffnet und schließt alle Türen und Tore direkt um sich herum.",
                "Mit Strom öffnet ein Türantrieb sie von allein (siehe Elektrische Lampen und Geräte)."),
            P.Recipes(BlockIds.CrudeDoor, BlockIds.WoodDoor, BlockIds.IronDoor),
            P.Heading("Falltüren und Tore"),
            P.Text("Rechtsklick öffnet und schließt sie, ein Hebel daneben und ein Türantrieb auch. Zu gehen sie nur, wenn niemand im Weg steht."),
            P.List(
                "Eine Falltür braucht keinen Halt. An eine Wand gesetzt liegt sie oben im Block, bündig mit dem Fußboden darüber, und klappt nach unten an diese Wand. Auf einen Block gesetzt liegt sie unten.",
                "Über einer Leiter kletterst du durch die offene Falltür hinauf und hinab. Von oben mit Schleichen über den Rand, dann hältst du dich an der Leiter fest.",
                "Das Gatter gehört in den Flechtzaun: Es richtet sich nach ihm und hält Tiere geschlossen genauso auf. Wer hineingeht, sollte es hinter sich schließen.",
                $"Fallgatter und Rolltor baust du aus einzelnen Blöcken. Was in einer Ebene zusammenhängt, ist ein Tor, höchstens {Gates.MaxWidth} Blöcke breit und {Gates.MaxHeight} hoch.",
                "Setz zuerst die unterste Reihe auf den Boden. Rechtsklick mit weiteren Torblöcken auf das Tor setzt sie oben darauf.",
                "Ein Hubtor hebt sich Reihe für Reihe von unten nach oben und senkt sich von oben nach unten. Kommt jemand dazwischen, geht es wieder auf.",
                "Ein offenes Tor schließt du an seinen Schienen am Rand oder oben am Kasten.",
                "Falltür und Rolltor schließen einen Raum oder Keller ab wie eine Tür. Durch Fallgatter und Gatter zieht es hindurch."),
            P.Recipes(BlockIds.WoodHatch, BlockIds.IronHatch, BlockIds.FenceGate, BlockIds.Portcullis, BlockIds.RollGate),
            P.Show(BlockIds.WoodHatch, BlockIds.FenceGate, BlockIds.Portcullis, BlockIds.RollGate),
            P.See("guide:erdbau", "guide:meisseln", "guide:brenngrube", "guide:getraenke", "guide:maschinen", "guide:leitern", "guide:licht"),
        ],
        [
            ItemIds.Daub, ItemIds.Lime, ItemIds.Quicklime, ItemIds.Mortar, BlockIds.Limestone, BlockIds.WattleFence, BlockIds.DaubWattleRaw,
            BlockIds.DaubWattleCracked, BlockIds.WattleDaub, BlockIds.MudBrick, BlockIds.MudBrickDark, BlockIds.Cob, BlockIds.DryStoneWall,
            BlockIds.BrickWall, BlockIds.FireBrickWall, BlockIds.SlagBrick,
            .. Variants(BlockIds.CrudeDoor, Doors.States), .. Variants(BlockIds.WoodDoor, Doors.States), .. Variants(BlockIds.IronDoor, Doors.States),
            .. Variants(BlockIds.GatesFrom, BlockIds.GatesEnd - BlockIds.GatesFrom),
        ]);

        // ---------------- Leder gerben ----------------
        var brew = Barrels.For(ItemIds.WaterLiquid, ItemIds.OakSeed)!;
        var tanning = Barrels.For(ItemIds.TanLiquid, ItemIds.Hide)!;
        var tanSpots = Enum.GetValues<ArmorSpot>().Where(s => !ArmorParts.OnHelm(s));
        int setLeather = tanSpots.Sum(Tanning.LeatherFor), setLiters = (setLeather + Tanning.HidesPerLiter - 1) / Tanning.HidesPerLiter;
        var tanRows = new[]
        {
            "Schritt|Flüssigkeit im Fass|Zutat je Liter|Ergebnis je Liter",
            $"Gerbbrühe ansetzen|{Barrels.LiquidName(brew.Liquid)}|{brew.ItemsPerLiter} {ItemRegistry.Get(brew.Item).Name}|{brew.OutPerLiter} l {Barrels.LiquidName(brew.OutLiquid)}",
            $"Rohfell gerben|{Barrels.LiquidName(tanning.Liquid)}|{tanning.ItemsPerLiter} {ItemRegistry.Get(tanning.Item).Name}|{tanning.OutPerLiter} {ItemRegistry.Get(tanning.OutItem).Name}",
        };

        yield return new LexiconPage("guide:gerben", Craft, "Leder gerben",
        [
            P.Text("Rohfell ist noch kein Leder: Es ist weich und fault. Gegerbt wird im Fass, in zwei Schritten, die beide sofort geschehen. Aus dem Leder werden die Lederteile der Rüstung."),
            P.Heading("Schritt 1: Gerbbrühe ansetzen"),
            P.List(
                $"Ein Fass aufstellen und mit dem Holzeimer Wasser hineingießen (ein Eimer fasst {Barrels.BucketLiters} Liter, das Fass {Barrels.Liters}).",
                $"Eichensamen (die Eicheln) ins Feld „Zutat“ legen: {brew.ItemsPerLiter} je Liter. Sie müssen für das ganze Wasser im Fass reichen, sonst geschieht nichts. Dann wird alles Wasser auf einmal zu Gerbbrühe.",
                "Eichensamen fallen selten aus dem Laub, beim verzweigten Laub etwas öfter. Wer viel gerben will, setzt die Brühe am besten auf Vorrat an."),
            P.Heading("Schritt 2: Rohfell gerben"),
            P.List(
                $"Rohfell ins Feld „Zutat“ des Fasses mit Gerbbrühe legen: {tanning.ItemsPerLiter} je Liter. Das Leder liegt sofort im Feld „Fertig“, die Brühe ist verbraucht.",
                "Was von der Brühe übrig bleibt, schöpft man mit dem leeren Holzeimer heraus (Eimer mit Gerbbrühe) und gießt es in ein anderes Fass.",
                "Rohfell gibt es beim Ausnehmen von Kadavern."),
            P.Table(tanRows),
            P.Text($"Für einen vollen Satz Lederrüstung ({setLeather} Leder) braucht man so {setLiters} Liter Gerbbrühe: {setLiters * brew.ItemsPerLiter} Eichensamen und {setLeather * tanning.ItemsPerLiter / tanning.OutPerLiter} Rohfelle, dazu Zwirn."),
            P.Recipes(ItemIds.Leather),
            P.Heading("Was man mit Leder macht"),
            P.List(
                "Lederteile: die einfachste äußere Bauart der Rüstung, ganz ohne Metall (siehe Rüstung bauen).",
                "Lederteile flickt man am Rüstungsständer mit Leder."),
            P.See("guide:ruestung", "guide:kadaver", "guide:schaden", "guide:herstellen", "guide:bauen"),
        ],
        [ItemIds.Leather]);

        // ---------------- Rüstungs-Baukasten ----------------
        var spots = Enum.GetValues<ArmorSpot>().Where(s => !ArmorParts.OnHelm(s)).ToArray();
        static ushort LeatherPart(ArmorSpot s) => ArmorParts.Id(s, ArmorForm.Leather, ArmorStuff.Leather);
        static ushort Linen(ArmorSpot s) => ArmorParts.Id(s, ArmorForm.Padding, ArmorStuff.Linen);
        static ushort CopperMail(ArmorSpot s) => ArmorParts.Id(s, ArmorForm.Chain, ArmorStuff.Copper);
        static ushort CopperPlates(ArmorSpot s) => ArmorParts.Id(s, ArmorForm.Plate, ArmorStuff.Copper);
        static ushort[] Copper(ArmorSpot[] at, ArmorForm form) => [.. at.Select(s => ArmorParts.Id(s, form, ArmorStuff.Copper))];
        // so viel von dieser Zutat will das Rezept
        static int Of(ushort part, ushort item)
        {
            var r = Recipes.All.First(x => x.Output.Id == part);
            return Enumerable.Range(0, r.Inputs.Length).Where(i => r.Inputs[i] == item).Sum(r.Amount);
        }
        // was außer dem Zwirn ins Raster muss
        static int Needs(ushort part)
        {
            var r = Recipes.All.First(x => x.Output.Id == part);
            return Enumerable.Range(0, r.Inputs.Length).Where(i => r.Inputs[i] != ItemIds.Cordage).Sum(r.Amount);
        }
        // „Plättchen + zweite Zutat“ eines Kupferteils
        static string Mix(ArmorSpot s, ArmorForm form, ushort other)
        {
            ushort part = ArmorParts.Id(s, form, ArmorStuff.Copper);
            return $"{Of(part, ArmorParts.Platelets(Metal.Copper))} + {Of(part, other)}";
        }

        var spotRows = spots.Select(s => $"{ArmorParts.SpotName(s)}|{ArmorRules.SlotName((int)ArmorParts.Zone(s))}|{ArmorParts.Coverage(s) * 100:0} %")
            .Prepend("Stelle|Zone|Anteil an der Zone").ToArray();
        var stuffRows = Enum.GetValues<ArmorStuff>().Where(x => x is not (ArmorStuff.Bone or ArmorStuff.Leather)).Select(stuff =>
        {
            string At(ArmorForm form) => ArmorParts.Exists(ArmorSpot.Chest, form, stuff) ? $"{ArmorParts.Protection(form, stuff) * 100:0} %" : "–";
            var any = ArmorParts.Exists(ArmorSpot.Chest, ArmorForm.Padding, stuff) ? ArmorForm.Padding : ArmorForm.Plate;
            return $"{ArmorParts.StuffName(stuff)}|{At(ArmorForm.Padding)}|{At(ArmorForm.Chain)}|{At(ArmorForm.Plate)}|{WearRules.Lasts(ArmorParts.Durability(any, stuff))}";
        }).Prepend("Material|Polster|Kette|Platte|Treffer je Teil").ToArray();

        // die äußeren Bauarten; die Haltbarkeit hängt am Metall, das Verhältnis zur Platte ist für jedes gleich
        var iron = ArmorStuff.Iron;
        var outerRows = ArmorParts.OuterForms.Select(form =>
        {
            string guard = string.Join(" / ", ArmorParts.Metals_.Select(m => $"{ArmorParts.Protection(form, ArmorParts.StuffOf(m)) * 100:0}"));
            string under = form == ArmorForm.Plate ? "Polster und Kette (Schultern, Knie: Polster)" : "Polster";
            return $"{ArmorParts.FormName(form)}|{guard} %|{ArmorParts.LoadOf(form) * 100:0} %|"
                + $"{ArmorParts.Durability(form, iron) * 100 / ArmorParts.Durability(ArmorForm.Plate, iron)} %|{under}";
        }).Prepend($"Bauart|Schutz ({string.Join(" / ", ArmorParts.Metals_.Select(MetalData.Name))})|bremst|Haltbarkeit (Platte 100 %)|braucht darunter").ToArray();

        var costRows = spots.Select(s => $"{ArmorParts.SpotName(s)}|{Needs(Linen(s))}|{Needs(CopperMail(s))}|{Needs(CopperPlates(s))}")
            .Prepend("Stelle|Polster: Leinen oder Rohfell|Kette: Bund Ringe|Platte: Bleche").ToArray();
        var plateletRows = spots.Select(s => $"{ArmorParts.SpotName(s)}|{Mix(s, ArmorForm.Scale, ItemIds.Linen)}|"
                + $"{Mix(s, ArmorForm.Lamellar, ItemIds.Cordage)}|{Mix(s, ArmorForm.Brigandine, ItemIds.Linen)}")
            .Prepend("Stelle|Schuppen: Plättchen + Leinen|Lamellen: Plättchen + Zwirn|Brigantine: Plättchen + Leinen").ToArray();
        // Leder: Kosten je Stelle (aus den Rezepten) und die Werte der Bauart
        var leatherRows = spots.Select(s => $"{ArmorParts.SpotName(s)}|{Of(LeatherPart(s), ItemIds.Leather)}|{Of(LeatherPart(s), ItemIds.Cordage)}")
            .Prepend("Stelle|Leder|Zwirn").Append($"Voller Satz|{spots.Sum(s => Of(LeatherPart(s), ItemIds.Leather))}|{spots.Sum(s => Of(LeatherPart(s), ItemIds.Cordage))}").ToArray();
        string leatherWeak = DamageTypes.Name(DamageTypes.All.OrderBy(t => ArmorParts.Resist(ArmorForm.Leather, t)).First());
        // wogegen eine Bauart hält, in Prozent des Durchschnitts der Bauart
        ArmorForm[] resistForms = [ArmorForm.Padding, ArmorForm.Chain, ArmorForm.Plate, ArmorForm.Scale, ArmorForm.Lamellar, ArmorForm.Brigandine, ArmorForm.Leather];
        var resistRows = resistForms.Select(f => $"{ArmorParts.FormName(f)}|" + string.Join("|", DamageTypes.All.Select(t => $"{ArmorParts.Resist(f, t) * 100:0} %")))
            .Prepend("Bauart hält gegen|Hieb|Stich|Wucht").ToArray();
        float chainLoad = ArmorParts.LoadOf(ArmorForm.Chain) * 100;
        ushort[] visors = [.. ArmorParts.Metals_.Select(m => ArmorParts.Id(ArmorSpot.Visor, ArmorForm.Visor, ArmorParts.StuffOf(m)))];
        ushort[] crests = [.. new[] { ArmorStuff.Linen, ArmorStuff.Fur, ArmorStuff.Bone }.Select(x => ArmorParts.Id(ArmorSpot.Crest, ArmorForm.Crest, x))];
        string visorDurability = string.Join(" / ", visors.Select(v => $"{WearRules.Lasts(ArmorParts.Info(v)!.Durability)}"));
        // was ein Visier am ganzen Körper ausmacht (es deckt nur einen Teil des Kopfes)
        string visorGuard = string.Join(" / ", visors.Select(v => $"{ArmorParts.PieceProtection([new ItemStack(v, 1)], ArmorPiece.Helmet) * 100:0.#}"));
        float visorLoad = ArmorParts.PieceLoad([new ItemStack(visors[0], 1)], ArmorPiece.Helmet) * 100;

        yield return new LexiconPage("guide:ruestung", Craft, "Rüstung bauen",
        [
            P.Text("Rüstung wird Stück für Stück am Rüstungsständer zusammengesteckt: acht Stellen, an jeder bis zu drei Schichten, am Helm dazu Visier und Helmzier, jedes Teil aus seinem eigenen Material. Die Teile einer Zone (Kopf, Körper, Beine) verbindet man mit Nähzeug zu einem Stück, das man anzieht."),
            P.Heading("Stellen"),
            P.Table(spotRows),
            P.Text($"Man muss nicht alles belegen, jede leere Stelle fehlt aber dem Schutz. Am ganzen Körper zählt der Kopf {MetalData.PieceShare(ArmorPiece.Helmet) * 100:0} %, der Körper {MetalData.PieceShare(ArmorPiece.Chest) * 100:0} % und die Beine {MetalData.PieceShare(ArmorPiece.Legs) * 100:0} %."),
            P.Heading("Schichten"),
            P.List(
                "Polster (Leinen oder Fell) liegt innen. Es wärmt, bremst nicht und schützt wenig.",
                $"Kette (Kupfer, Bronze, Eisen oder Stahl) braucht das Polster darunter. Rundum bremst sie um {chainLoad:0} %.",
                "Außen liegt eine Bauart nach Wahl: Platte, Schuppen, Lamellen oder Brigantine, jede aus allen vier Metallen, oder Leder aus gegerbten Fellen ganz ohne Metall. Form und Material sind unabhängig.",
                "Die Bauart bestimmt, wie sehr die Rüstung bremst, das Material Schutz und Haltbarkeit. Jedes Teil darf aus einem anderen sein."),
            P.Table(stuffRows),
            P.Text("Die Prozente gelten für eine Schicht, die den ganzen Körper bedeckt; die Schichten zählen zusammen."),
            P.Heading("Äußere Bauarten"),
            P.Table(outerRows),
            P.List(
                "Platte schützt am meisten und bremst am meisten. Außer an Schultern und Knien braucht sie die Kette darunter.",
                "Schuppen brauchen kaum Stoff (ein Leinen, keinen Zwirn) und halten am längsten, wiegen aber viel.",
                "Lamellen liegen in der Mitte: Plättchen, mit viel Flachszwirn verschnürt, nach der Platte der beste Schutz bei mittlerem Gewicht.",
                "Brigantine ist Leinen über Plättchen: am leichtesten und mit dem wenigsten Metall, schützt und hält aber am wenigsten."),
            P.Heading("Leder"),
            P.Text($"Leder ist die einfachste äußere Bauart: kein Metall, nur gegerbtes Leder (siehe Leder gerben) und Zwirn. Es liegt wie Schuppen und Brigantine auf dem Polster und braucht keine Kette. Ein voller Satz schützt {ArmorParts.Protection(ArmorForm.Leather, ArmorStuff.Leather) * 100:0} % (weniger als jedes Metall), bremst nur {ArmorParts.LoadOf(ArmorForm.Leather) * 100:0} % (am wenigsten aller Bauarten) und hält {WearRules.Lasts(ArmorParts.Durability(ArmorForm.Leather, ArmorStuff.Leather))} Treffer. Am schwächsten ist es gegen {leatherWeak}."),
            P.Table(leatherRows),
            P.Heading("Wogegen eine Bauart hält"),
            P.Text("Jede Bauart hält Hieb, Stich und Wucht verschieden gut aus (siehe Schadensarten). Die Zahlen sind Prozent des Durchschnitts der Bauart: über 100 % hält sie die Art besser aus, darunter schlechter. Der Durchschnitt der drei ist immer genau 100 %, der Schutz aus den Tabellen oben gilt also im Mittel; es verschiebt sich nur, wogegen er gilt."),
            P.Table(resistRows),
            P.Text("Das Visier hält wie die Platte, die Helmzier schützt nicht. Die Schichten eines Stücks zählen zusammen, jede mit ihrem eigenen Faktor: Polster unter der Kette fängt zum Beispiel Wucht ab, gegen die Kette schwach ist."),
            P.Heading("Visier und Helmzier"),
            P.List(
                "Beide brauchen einen Helm am Ständer (jede äußere Bauart) und haben je ein eigenes Feld.",
                $"Visier (Kupfer, Bronze, Eisen oder Stahl): deckt das Gesicht und zählt {ArmorParts.Coverage(ArmorSpot.Visor) * 100:0} % der Kopfzone obendrauf. Am ganzen Körper schützt es {visorGuard} % und bremst um {visorLoad:0.#} %, es hält {visorDurability} Treffer. Ohne Visier trifft ein Schlag aufs Gesicht den Helm.",
                "Helmzier (Leinen, Fell oder Knochen): reiner Schmuck, schützt nicht, wiegt nichts und nutzt sich nicht ab."),
            P.Heading("Teile herstellen"),
            P.List(
                "Polster und Platten: im Raster zwei Felder Flachszwirn (Bänder und Riemen) und ein Feld mit Leinen, Rohfell oder Blechen. Wie die drei Felder liegen, sagt die Stelle, bei Polster und Platte gleich.",
                "Kettenteile: nur Kettenringe, in jedes Feld ein Bund, in der Form des Teils.",
                "Schuppen, Lamellen und Brigantine liegen im Raster wie Polster und Platte der Stelle, nur mit anderem Inhalt. Schuppen: ins einzelne Feld (dort, wo sonst Stoff oder Blech liegt) Leinen, in die beiden anderen Plättchen. Lamellen: ins einzelne Feld Plättchen, in die beiden anderen Flachszwirn. Brigantine: ins einzelne Feld Plättchen, in die beiden anderen Leinen.",
                "Leder: wie Polster und Platte der Stelle, ins einzelne Feld das Leder (die Menge steht in der Tabelle bei Leder), in die beiden anderen je ein Zwirn.",
                "Visier: ein Blech über Flachszwirn. Helmzier: zwei Leinen, Rohfell oder Knochen in einem Feld, darunter zwei Felder Flachszwirn.",
                $"Kettenringe und Metallplättchen schmiedet man am Amboss, ein Barren gibt {Forging.ChainRingsPerIngot} Bund Ringe oder {Forging.PlateletsPerIngot} Bund Plättchen. Bleche brauchen zwei Barren. Alle drei schlägt auch das Hammerwerk."),
            P.Table(costRows),
            P.Table(plateletRows),
            P.Text("Die Zahlen sind die Mengen für das ganze Rezept, auf die Felder verteilt wie oben beschrieben."),
            P.Recipes([.. ArmorParts.Metals_.Select(ArmorParts.ChainRings), .. ArmorParts.Metals_.Select(ArmorParts.Platelets)]),
            P.Text("Die Rezepte, hier mit Leinen und Kupfer; Fell und die anderen Metalle gehen genauso."),
            P.Recipes([.. spots.Select(Linen)]),
            P.Recipes([.. spots.Select(CopperMail)]),
            P.Recipes([.. spots.Select(CopperPlates)]),
            P.Recipes(Copper(spots, ArmorForm.Scale)),
            P.Recipes(Copper(spots, ArmorForm.Lamellar)),
            P.Recipes(Copper(spots, ArmorForm.Brigandine)),
            P.Recipes([.. spots.Select(LeatherPart)]),
            P.Recipes([visors[0], .. crests]),
            P.Heading("Am Rüstungsständer"),
            P.Recipes(BlockIds.ArmorStand, ItemIds.SewingKit),
            P.List(
                "Den Ständer auf festen Boden setzen, er ist zwei Blöcke hoch.",
                "Rechtsklick mit einem Teil in der Hand steckt es auf. Ohne Teil öffnet der Rechtsklick das Fenster: je Stelle ein Feld für Polster, Kette und außen, am Kopf dazu Visier und Zier.",
                "Aufgebaut wird von innen nach außen, abgenommen von außen nach innen: Was etwas über sich hat, lässt sich nicht herausziehen. Vor dem Helm kommen Visier und Zier herunter.",
                "Mit Nähzeug verbindet man die Teile einer Zone zu einem Stück (Kopfrüstung, Körperrüstung, Beinrüstung). Dabei nutzt sich das Nähzeug ab.",
                "Anziehen: Umschalt + Klick oder ins Rüstungsfeld.",
                "Zerlegen: das Stück am Ständer ins Feld „Zerlegen“ legen oder mit ihm in der Hand auf den Ständer rechtsklicken, dann stecken die Teile wieder einzeln darauf. Die Felder dieser Stellen müssen dafür frei sein."),
            P.Heading("Flicken"),
            P.List(
                "Der Knopf „Flicken“ im Fenster des Ständers bessert die abgenutzten Teile aus, die darauf stecken. Dafür braucht man Nähzeug und im Inventar das Material des Teils.",
                "Polster: Leinen oder Rohfell. Kette: Kettenringe. Platte und Visier: Bleche. Schuppen, Lamellen und Brigantine: Plättchen. Leder: Leder. Bei Metallteilen immer vom selben Metall.",
                "Jedes Stück Material gibt die halbe Haltbarkeit des Teils zurück; auch kaputte Teile werden so wieder ganz."),
            P.Heading("Schutz und Verschleiß"),
            P.List(
                $"Rüstung schützt nur gegen Tiere und Monster, höchstens {ArmorRules.MaxProtection * 100:0} %.",
                "Ein Treffer geht auf Kopf (20 %), Körper (50 %) oder Beine (30 %) und dort auf eine Stelle. Nur deren Teile nutzen sich ab: das äußerste um 4, das darunter um 2, das innerste um 1.",
                "Ein kaputtes Teil bleibt im Stück und bremst weiter, schützt und wärmt aber nicht mehr. Zum Flicken oder Austauschen das Stück am Ständer zerlegen.",
                "Helme, Brustpanzer und Beinschienen aus alten Spielständen zählen als voller Satz aus Leinenpolster, Kette und Platte ihres Metalls. Herstellen kann man sie nicht mehr."),
            P.See("guide:schaden", "guide:gerben", "guide:kampf", "guide:heilen", "guide:ruinen", "guide:amboss", "guide:herstellen", "guide:wetter"),
        ],
        [
            BlockIds.ArmorStand, ItemIds.SewingKit, ItemIds.HeadArmor, ItemIds.BodyArmor, ItemIds.LegArmor,
            .. ArmorParts.Metals_.Select(ArmorParts.ChainRings), .. ArmorParts.Metals_.Select(ArmorParts.Platelets),
            .. Enumerable.Range(0, ArmorParts.Count).Select(ArmorParts.IdAt),
        ]);

        foreach (var page in DamagePages()) yield return page; // Schadensarten (Guides.Damage.cs)
        foreach (var page in RuinPages()) yield return page; // Ruinen und Bauwerke (Guides.Ruins.cs)
    }
}
