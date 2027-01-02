using Selfcraft.Core.Entities;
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
                $"Eine Säge zerlegt Bretterblöcke, Treppen und Halbblöcke wieder in Bretter. {Boards.PerBlock} gleiche Bretter im Quadrat sind ein Bretterblock.",
                "Schließt du das Inventar, kommt alles aus dem Raster ins Gepäck zurück."),
            P.Heading("Rezepte nachschlagen"),
            P.List(
                "Rechts im Inventar steht die Liste aller Gegenstände mit Suchfeld.",
                "Linksklick zeigt, wie man etwas herstellt. Rechtsklick zeigt, wofür man es braucht. Mit dem Mausrad blätterst du.",
                "„Ins Raster legen“ holt die Zutaten hinein. Was fehlt, ist rot. An einem Lagerbrett nimmt der Knopf aus dem Lager. Solange ein Block geöffnet ist, geht er nicht."),
            P.Heading("Stämme hinlegen, spalten, sägen und schälen"),
            P.List(
                "Rechtsklick auf den Boden stellt einen Stamm aufrecht hin. Mit Umschalt legst du ihn hin, längs zu deiner Blickrichtung. An eine Wand gesetzt ragt er waagerecht heraus.",
                "Feuerholz: Beil in die Hand, auf den Stamm sehen und die rechte Taste halten. Jeder Hieb gibt ein Scheit, der Stamm wird dabei kleiner.",
                $"Ein Stamm gibt {LogWork.Firewood(BlockIds.Log)} Scheite; Kapok, Purpurherz und Ebenholz geben {LogWork.Firewood(BlockIds.KapokLog)}. Das kostet das Beil einen Punkt Haltbarkeit je Stamm. Besseres Werkzeug spaltet schneller.",
                $"Bretter: genauso mit einer Säge. Sie schneidet ein Brett nach dem anderen ab, {Boards.PerLog} aus jedem Stamm, in der Farbe seines Holzes. Eine Handsäge gibt es ab der Kupferzeit.",
                $"Schälen: mit einem Messer, {LogWork.PeelSeconds:0} Sekunden je Stamm. Danach bleibt er geschält liegen und gibt noch genauso viel Feuerholz oder Bretter. Bei Eiche und Akazie fallen dazu {Tanning.BarkPerLog} Stück Rinde zum Gerben ab.",
                "Halte die Taste und schwenk zum nächsten Stamm. Hörst du mittendrin auf, bleibt der Rest liegen. Baust du ihn ab, bekommst du, was noch in ihm steckt.",
                "Über dem Stamm muss frei sein. Ein aufrechter Stamm, der auf oder neben einem anderen steht, gehört zu einem Bau und bleibt heil.",
                "Umgestürzte Stämme im Wald lassen sich genauso bearbeiten, wo sie liegen. Einen gewachsenen Baum musst du erst fällen."),
            P.Heading("Am Boden bearbeiten"),
            P.List(
                "Manches machst du nicht im Raster, sondern dort, wo es liegt. Leg das Stück mit Umschalt und Rechtsklick auf den Boden oder einen Tisch, nimm das Werkzeug und halte die rechte Maustaste.",
                "Am Stück selbst siehst du, wie weit es ist. Das Ergebnis liegt an derselben Stelle, Brocken springen daneben. Liegt noch etwas da, geht es von selbst damit weiter.",
                $"Waben presst du über einem Holzeimer aus: Eimer auf den Boden stellen, mindestens {CombPress.Combs} Waben in die Hand und die rechte Taste halten. Sie geben einen Liter Honig, das Wachs bleibt dir."),
            P.Table(
                "Was|in der Hand|Ergebnis",
                "Erzklumpen, Erzkristall (auf Stein, Mauerwerk oder Metall)|Hammer, Klöpfel oder Schlägel|Brocken",
                "Fisch|Messer|Filets und Gräten",
                $"Fertiges Brot|Messer|2 bis {Baking.SlicesPerLoaf} Scheiben",
                $"Leinen|{GroundWork.For(ItemIds.Linen)!.HeldCount} Quark, dazu {GroundWork.For(ItemIds.Linen)!.AddedCount} Salz im Gepäck|{GroundWork.For(ItemIds.Linen)!.Output.Count} Laibe frischer Käse, das Leinen bleibt",
                $"{ItemRegistry.Get(ItemIds.SoakedHide).Name}|Messer|{ItemRegistry.Get(ItemIds.ScrapedHide).Name}"),
            P.Heading("Einige Grundrezepte"),
            P.Recipes(ItemIds.Cordage, ItemIds.Firewood, ItemIds.FireDrill, Boards.SawOf(Metal.Copper), ItemIds.Board0, BlockIds.Planks, ItemIds.Linen),
            P.Heading("Abbauen mit dem richtigen Werkzeug"),
            P.Table(
                "Material|Werkzeug",
                "Stein, Erz|Spitzhacke",
                "Holz|Beil",
                "Erde, Sand, Kies, Ton|Schaufel",
                "Pflanzen|Messer",
                "Laub|Beil oder Schere"),
            P.List(
                "Mit dem passenden Werkzeug geht es viel schneller. Steht beim Anschauen „Mindestens …“, geht es nur damit: Alles Schwächere prallt ab, und der Block bleibt stehen.",
                "Gestein braucht mindestens eine Spitzhacke aus Kupfer, Eisenerze und Steinkohle eine aus Bronze.",
                "Ohne Spitzhacke gräbst du dich nicht durch Fels. Nimm in Höhlen etwas Erde mit, dann baust du dir jederzeit eine Treppe hinaus.",
                "Ein Werkzeug hält nur eine bestimmte Zahl von Schlägen; die Zahl steht beim Namen. Jeder abgebaute Block kostet einen Punkt, auch ein Grasbüschel und auch mit dem falschen Werkzeug. Ist die Zahl aufgebraucht, zerbricht es."),
            P.Heading("Bäume fällen"),
            P.List(
                "Ab dem Stamm, den du abbaust, fällt der Baum ganz: Triff ihn unten, dann bleibt nichts stehen. Triffst du einen Ast, fällt nur der Ast.",
                "Mit dem Beil gibt jeder Stamm sein Holz und kostet einen Punkt Haltbarkeit. Ohne Beil dauert es viel länger, und es gibt kein Holz.",
                "Je größer der Baum, desto länger dauert es. Nachbarbäume bleiben stehen.",
                "Das Laub verschwindet gleich danach und gibt Stöcke und Samen, als hättest du es abgebaut.",
                "Das Handbeil schlägt einen einzelnen Stamm heraus, der Baum bleibt stehen. Selbst gesetzte Stämme fallen nie mit."),
            P.See("guide:werkzeuge", "guide:klopfen", "guide:erze", "guide:amboss", "guide:lager"),
        ], [ItemIds.Cordage, ItemIds.FlaxFibers, ItemIds.Linen, BlockIds.Planks, .. Boards.All]);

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
                "Du brauchst zwei Steine: Einer liegt am Boden und wird beim Wählen verbraucht, mit dem zweiten in der Hand schlägst du. Er bleibt ganz.",
                "Welcher Stein in der Hand liegt, ist egal: Feuerstein und Steinbrocken schlagen beide.",
                "Halte die linke Taste gedrückt, das schlägt Würfel für Würfel ab. Ist unter dem Fadenkreuz nichts mehr zu tun, trifft der Schlag von selbst die nächste Stelle.",
                "Orange heißt: muss weg. Der helle Umriss zeigt die Form, die übrig bleibt. Ihr geschieht nichts, verhauen kannst du nichts.",
                "Schlag am Umriss entlang. Was nicht mehr an der Form hängt, fällt von selbst ab, so sparst du viele Schläge.",
                "F am Stein öffnet die Wahl zwischen „Von Hand“ und „Von selbst“ (auch mit 1 und 2). Von selbst sitzt jeder Schlag, gleich wohin du am Stein schaust, es geht aber ruhig voran. Selbst zielen ist schneller.",
                "Das Spiel merkt sich die Wahl."),
            P.Table([.. knapRows]),
            P.Heading("Ton formen"),
            P.List(
                $"Die Vorlage kostet beim Wählen nichts. Der Ton kommt beim Setzen aus der Hand: ein Klumpen gibt {Workpieces.VoxelsPerClay} Würfel.",
                "Rechtsklick setzt Ton, Linksklick nimmt ihn weg. Beides geht nur in der markierten Schicht: der untersten, die noch nicht stimmt. Stimmt sie, geht es eine höher weiter.",
                "Was in der Schicht noch fehlt, schimmert gelb; was zu viel ist, rot. Der Rahmen zeigt, was der Klick trifft.",
                "Setzen kannst du nur im Rechteck um die Form der Schicht, nicht weit daneben.",
                "F am Ton öffnet die Wahl, wie du formst (dort auch mit 1 bis 5).",
                "Ist der Ton in der Hand aus, nimm neuen in die Hand und mach weiter.",
                "Schüsseln, Töpfe, Steintöpfe, Tiegel und Blumentöpfe formst du auch zu viert auf einmal, Barrenformen zu zweit. Der Ton ist je Stück derselbe.",
                "Was fertig ist, steht am Boden so da, wie du es geformt hast: gleich groß, roh und gebrannt.",
                "Hebst du das Stück auf, bekommst du den Ton in ganzen Klumpen zurück."),
            P.Table(
                "Modus|Wirkung",
                "1×1, 2×2, 3×3|so breit setzt und nimmt der Pinsel",
                "Schicht übernehmen|Rechtsklick setzt bis zu 4 Würfel der Schicht darunter, soweit sie in das Rechteck passt, Linksklick nimmt 2 × 2 weg",
                "Von selbst|eine Maustaste gedrückt halten: Was falsch liegt, kommt weg, was fehlt, kommt dazu"),
            P.Text("Von selbst kostet es genauso viel Ton, geht aber ruhig voran: Selbst zu setzen und Schichten zu übernehmen ist schneller. Das Spiel merkt sich „Von selbst“."),
            P.Table([.. clayRows]),
            P.Heading("Woher der Ton kommt"),
            P.List(
                "Blauer Ton liegt am Ufer und unter dem Meeresspiegel, roter Ton in Flecken unter der Grasnarbe (nicht in Wüste und Kälte). Ein Block gibt 4 bis 5 Klumpen, beide formt man gleich.",
                "Feuerton braucht man für Feuerziegel und den Backofen. Er entsteht aus Tonklumpen und Feuersteinmehl; fertig liegt er als Feuertonerde in hellen Nestern in Sand und Kies aus Bauxit. Auch Geschirr und Gussformen lassen sich daraus formen.",
                "Der Ton entscheidet über die Farbe der gebrannten Ware, im Bienenkorbofen auch die Klappen (siehe Bienenkorbofen)."),
            P.Recipes(ItemIds.FireClay),
            P.Text("Bogenholz schnitzt du auf dieselbe Weise, aber mit einem Messer in der Hand (siehe Bogenbau)."),
            P.Text("Geformtes ist noch roh: Es muss in der Brenngrube gebrannt werden. Geklopfte Köpfe legst du im Raster über einen Stock."),
            P.See("guide:brenngrube", "guide:bienenkorbofen", "guide:bogenbau", "guide:herstellen", "guide:werkzeuge", "guide:tiegel", "guide:bauen", "guide:licht", "guide:erze"),
        ],
        [
            ItemIds.Flint, ItemIds.StoneChunk, ItemIds.ClayBall, ItemIds.RedClayBall, ItemIds.FireClay, BlockIds.Clay, BlockIds.RedClay,
            BlockIds.FlintVein, BlockIds.WorkSpot,
            .. new[] { WorkKind.Knapping, WorkKind.StoneKnapping }.SelectMany(Workpieces.For).Select(r => r.Output.Id)
                .Where(id => ItemRegistry.Tool(id) is null && Hunting.ProjectileOf(id) is null && !ItemRegistry.Get(id).Key.Contains("arrowhead")),
        ]);

        string chiselStuff = string.Join(", ", Chiseled.Materials.Except(Masonry.Pairs).Except(LaidLogs.Blocks).Except(MoreCuts.Materials).Where(m => !Rocks.Pairs.Contains(m) || Rocks.Is(m)).Select(m => ItemRegistry.Get(m).Name)) + ", Quadermauern, polierter Stein und Kalkputz jeder Art";

        yield return new LexiconPage("guide:meisseln", Craft, "Meißeln",
        [
            P.Text("Mit Meißel und Hammer nimmst du kleine Würfel aus einem Block heraus: für Stufen, Ornamente und Figuren."),
            P.Heading("So geht es"),
            P.List(
                "Meißel in die Hand, Hammer (oder Klöpfel oder Schlägel) in die Nebenhand. Die Taste X tauscht das gewählte Feld mit der Nebenhand.",
                $"Blicke auf den Block und klicke links. F wählt die Breite des Würfels: {string.Join(", ", Chiseled.Widths)} (von {Chiseled.Size} je Block).",
                "Jeder Schlag nutzt den Meißel um einen Punkt ab, jeder dritte auch den Hammer (beim schweren Meißel jeder sechste).",
                "Ist der letzte Würfel weg, ist der Block weg. Was darauf keinen Halt mehr hat, fällt herunter.",
                "Herausgeschlagene Würfel geben nichts. Baust du den gemeißelten Block ab, bekommst du einen ganzen Block seines Materials. Passt der Rest in einen Halbblock oder eine Treppe, bekommst du nur dieses Teil.",
                "Treppen und Halbblöcke lassen sich auch meißeln: Du fängst mit ihrer Form an.",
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
            P.Heading("Zäune und Zauntore"),
            P.List(
                "Ein Zaun hält Tiere und Menschen auf: Niemand springt darüber, auch du nicht. Wer von oben auf ihn fällt, rutscht herunter. Drahtzäune und Weidezäune haben eigene Regeln.",
                "Alle Zäune und Zauntore verbinden sich untereinander, mit Türen und mit Wänden.",
                "Den Flechtzaun flichtst du aus Stöcken. Für den groben Zaun genügen Stämme und ein Beil, für den Bretterzaun brauchst du eine Säge, für den Eisenzaun einen Amboss.",
                "Setzt du Steinzäune übereinander, wird daraus eine schmale Mauer; die Decksteine liegen nur obenauf.",
                "Zu jedem Zaun außer dem Steinzaun gibt es ein Tor. Es richtet sich nach dem Zaun daneben und geht von dir weg auf. Rechtsklick öffnet und schließt es.",
                "Setzt du zwei gleiche Tore nebeneinander, wird daraus ein Doppeltor: Die Angeln sitzen außen, und beide Flügel gehen zusammen."),
            P.Recipes(BlockIds.WattleFence, BlockIds.FenceGate, BlockIds.RoughFence, BlockIds.RoughGate, BlockIds.BoardFence, BlockIds.BoardGate, BlockIds.BambooFence, BlockIds.BambooGate,
                BlockIds.StoneFence, BlockIds.IronFence, BlockIds.IronGate),
            P.Show(BlockIds.WattleFence, BlockIds.RoughFence, BlockIds.BoardFence, BlockIds.BambooFence, BlockIds.StoneFence, BlockIds.IronFence),
            P.Heading("Lehmflechtwerk"),
            P.List(
                "Nimm Lehmputz in die Hand und klick rechts auf einen Flechtzaun: beim ersten Mal 6 Stück, dann zweimal je 1.",
                "Du musst die nötige Zahl in der Hand haben."),
            P.Recipes(ItemIds.Daub),
            P.Show(BlockIds.WattleDaub),
            P.Heading("Lehm und Steine"),
            P.Recipes(BlockIds.MudBrick, BlockIds.MudBrickDark, BlockIds.Cob, BlockIds.DryStoneWall),
            P.Text("Lehmziegel bröckeln beim Abbauen: im Mittel kommen nur etwa 85 von 100 zurück. Am billigsten baust du mit festgedrückter Erde (siehe Bauen mit Erde)."),
            P.Heading("Mörtel und Ziegelmauern"),
            P.List(
                $"Kalkstein, Kreide oder Marmor in der Mühle zu Kalk mahlen (von Hand oder mit Kraft): {Mechanics.LimePerBlock} je Block.",
                "Kalk in der Feuerstelle brennen: 2 Kalk geben 1 Branntkalk. Dafür braucht es 825 °C, also Torf, Holzkohle, Koks oder eine Kohle aus dem Berg.",
                "Branntkalk in das Feld „Zutat“ eines Fasses mit Wasser: 1 je Liter gibt 1 Liter Löschkalk.",
                "Dann Sand hinein: 1 Sand je Liter Löschkalk gibt 4 Mörtel.",
                "Ziegel und Feuerziegel legst du im Raster: vier Klumpen Ton oder Feuerton im Quadrat geben einen rohen Ziegel; gebrannt werden sie in der Brenngrube.",
                "Schlackenstein gießt du aus der Schlacke des Hochofens; er mauert sich wie Ziegel und lässt sich meißeln."),
            P.Recipes(ItemIds.RawBrick, ItemIds.RawFireBrick, BlockIds.BrickWall, BlockIds.FireBrickWall, BlockIds.SlagBrick),
            P.Heading("Türen"),
            P.List(
                "Eine Tür braucht zwei freie Blöcke übereinander und festen Boden. Rechtsklick öffnet und schließt sie.",
                $"Die einfache Tür fällt bei jedem Öffnen oder Schließen mit {Doors.CrudeFallChance * 100:0} % aus den Angeln und liegt dann als Gegenstand da.",
                "Ein Hebel öffnet und schließt alle Türen und Tore direkt um sich herum.",
                "Holztür, Falltür (beide auch mit Fenster), Holzleiter, Kiste, Schrank, Regale, Geweihhalterung und Galionsfigur gibt es in jedem Holz: Bretter oder Stämme einer Sorte geben diese Sorte, gemischte geben Eiche.",
                "Mit Strom öffnet ein Türantrieb sie von allein (siehe Elektrische Lampen und Geräte)."),
            P.Recipes(BlockIds.CrudeDoor, BlockIds.WoodDoor, BlockIds.IronDoor, Content.JoineryIds.BarDoor, Content.FurnishIds.WindowDoor, Content.HandIds.PaneDoor),
            P.Heading("Große Holztore"),
            P.Text("Ein großes Tor ist ein einziger Flügel über mehrere Blöcke, mit Brettern und Nägeln in jedem Holz gebaut: hohe Tür (1 × 3) und Tore mit 2 × 2, 2 × 3 und 2 × 4 Blöcken."),
            P.List(
                "Zum Setzen muss das ganze Tor Platz haben und auf festem Boden stehen. Es belegt das angeklickte Feld und die Felder rechts davon und darüber.",
                "Rechtsklick auf eine beliebige Stelle öffnet und schließt es, ein Hebel daneben und ein Türantrieb auch.",
                "Offen steht der Flügel an der Angelseite. Bei 2 Blöcken Breite ragt er einen Block nach vorn: Ist dort etwas, geht das Tor nicht auf.",
                "Zu geht es nur, wenn niemand in der Öffnung steht.",
                "Abbauen oder Sprengen an einer Stelle nimmt das ganze Tor mit und gibt ein Tor zurück.",
                "Setzt du ein gleich großes Tor rechts neben ein vorhandenes, hängt seine Angel rechts: Beide Flügel gehen dann zusammen auf."),
            P.Recipes(BigGates.Item(0, GateSize.Tall), BigGates.Item(0, GateSize.Square), BigGates.Item(0, GateSize.Barn), BigGates.Item(0, GateSize.Great)),
            P.Show(BigGates.Item(0, GateSize.Tall), BigGates.Item(0, GateSize.Barn)),
            P.Heading("Falltüren und Tore"),
            P.Text("Rechtsklick öffnet und schließt sie, ein Hebel daneben und ein Türantrieb auch. Zu gehen sie nur, wenn niemand im Weg steht."),
            P.List(
                "Eine Falltür braucht keinen Halt. An eine Wand gesetzt liegt sie oben im Block, bündig mit dem Fußboden darüber, und klappt nach unten an diese Wand. Auf einen Block gesetzt liegt sie unten.",
                "Über einer Leiter kletterst du durch die offene Falltür hinauf und hinab. Von oben mit Schleichen über den Rand, dann hältst du dich an der Leiter fest.",
                $"Fallgatter und Rolltor baust du aus einzelnen Blöcken. Was in einer Ebene zusammenhängt, ist ein Tor, höchstens {Gates.MaxWidth} Blöcke breit und {Gates.MaxHeight} hoch.",
                "Setz zuerst die unterste Reihe auf den Boden. Rechtsklick mit weiteren Torblöcken auf das Tor setzt sie oben darauf.",
                "Ein Hubtor hebt sich Reihe für Reihe von unten nach oben und senkt sich von oben nach unten. Kommt jemand dazwischen, geht es wieder auf.",
                "Ein offenes Tor schließt du an seinen Schienen am Rand oder oben am Kasten.",
                "Falltür und Rolltor schließen einen Raum oder Keller ab wie eine Tür. Durch Fallgatter und Zauntore zieht es hindurch."),
            P.Recipes(BlockIds.WoodHatch, Content.HandIds.PaneHatch, BlockIds.IronHatch, Content.JoineryIds.BarHatch, BlockIds.Portcullis, BlockIds.RollGate),
            P.Show(BlockIds.WoodHatch, BlockIds.Portcullis, BlockIds.RollGate),
            P.See("guide:erdbau", "guide:meisseln", "guide:brenngrube", "guide:getraenke", "guide:maschinen", "guide:leitern", "guide:licht", "guide:drahtzaun"),
        ],
        [
            ItemIds.Daub, ItemIds.Lime, ItemIds.Quicklime, ItemIds.Mortar, BlockIds.Limestone, BlockIds.WattleFence, BlockIds.DaubWattleRaw,
            BlockIds.DaubWattleCracked, BlockIds.WattleDaub, BlockIds.MudBrick, BlockIds.MudBrickDark, BlockIds.Cob, BlockIds.DryStoneWall,
            BlockIds.BrickWall, BlockIds.FireBrickWall, BlockIds.SlagBrick,
            .. Variants(BlockIds.CrudeDoor, Doors.States), .. Variants(BlockIds.WoodDoor, Doors.States), .. Variants(BlockIds.IronDoor, Doors.States),
            .. Enumerable.Range(0, BigGates.Woods).SelectMany(w => Enumerable.Range(0, BigGates.Sizes).Select(k => BigGates.Item(w, (GateSize)k))), // große Holztore
            .. Variants(Content.JoineryIds.BarDoor, Doors.States), .. Variants(Content.FurnishIds.WindowDoor, Doors.States), .. Variants(Content.JoineryIds.BarHatch, Gates.HatchStates),
            .. Variants(Content.HandIds.PaneDoor, Content.HandIds.Woods * Doors.States), .. Variants(Content.HandIds.PaneHatch, Content.HandIds.Woods * Gates.HatchStates),
            .. Variants(BlockIds.GatesFrom, BlockIds.GatesEnd - BlockIds.GatesFrom),
            .. Variants(BlockIds.FencesFrom, BlockIds.FencesEnd - BlockIds.FencesFrom), .. Variants(BlockIds.FenceGateRight, BlockIds.FenceGatesEnd - BlockIds.FenceGateRight),
        ]);

        // ---------------- Leder gerben ----------------
        var tanSpots = Enum.GetValues<ArmorSpot>().Where(s => !ArmorParts.OnHelm(s));
        int setLeather = tanSpots.Sum(Tanning.LeatherFor), setLiters = setLeather * Tanning.LitersPerHide;
        const double hideDays = (Tanning.LimeHours + Tanning.WeakHours + Tanning.StrongHours) / 24;
        string Bath(ushort liquid) => $"{Tanning.LitersPerHide} l {Barrels.LiquidName(liquid)}";
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        static string Lasts(double hours) => hours < 24 ? $"{hours:0} Stunden" : hours == 24 ? "1 Tag" : $"{hours / 24:0.#} Tage";
        var tanRows = new[]
        {
            "Schritt|Je Haut|Dauer|Ergebnis",
            $"Einweichen (Fass)|{Bath(ItemIds.LimeWater)}|{Lasts(Tanning.LimeHours)}|{NameOf(ItemIds.SoakedHide)}",
            $"Schaben (Boden)|Messer|{Tanning.ScrapeSeconds:0} Sekunden|{NameOf(ItemIds.ScrapedHide)}",
            $"Angerben (Fass)|{Bath(ItemIds.WeakTan)}|{Lasts(Tanning.WeakHours)}|{NameOf(ItemIds.TannedHide)}",
            $"Ausgerben (Fass)|{Bath(ItemIds.TanLiquid)}|{Lasts(Tanning.StrongHours)}|{NameOf(ItemIds.Leather)}",
        };

        yield return new LexiconPage("guide:gerben", Craft, "Leder gerben",
        [
            P.Text($"Rohfell ist noch kein Leder. Erst müssen die Haare herunter, dann zieht der Gerbstoff aus Eichenrinde in die Haut. Das dauert gut {hideDays:0} Spieltage. Die Fässer arbeiten auch, wenn du weg bist oder schläfst."),
            P.Table(tanRows),
            P.Heading("Schritt 1: Einweichen"),
            P.List(
                $"Kalkwasser: Leg {NameOf(ItemIds.Lime)} in das Feld „Zutat“ eines Fasses mit Wasser, 1 je Liter. Oder mische Löschkalk mit gleich viel Wasser: Gieß einen Eimer Löschkalk in ein Fass mit höchstens {Barrels.BucketLiters} Litern Wasser, oder umgekehrt. Es muss für alles im Fass reichen. Für ein volles Fass mischst du ein paarmal und gießt um.",
                $"Leg Rohfell hinein, {Tanning.LitersPerHide} Liter je Stück. Der Kalk löst die Haare.",
                "Rohfell gibt es beim Ausnehmen von Kadavern."),
            P.Heading("Schritt 2: Schaben"),
            P.List("Leg die eingeweichte Haut auf den Boden, nimm ein Messer und halte die rechte Maustaste. Haare und Fett gehen ab."),
            P.Heading("Schritt 3: Gerbbrühe ansetzen"),
            P.List(
                $"Ein Fass aufstellen und mit dem Holzeimer Wasser hineingießen (ein Eimer fasst {Barrels.BucketLiters} Liter, das Fass {Barrels.Liters}).",
                $"Eichenrinde ins Feld „Zutat“: ein Stück je {Tanning.LitersPerBark} Liter. Leg einen Eichen- oder Akazienstamm hin, nimm ein Messer und halte die rechte Maustaste: Er gibt {Tanning.BarkPerLog} Stück und bleibt geschält liegen. Eichensamen (Eicheln) gehen auch, {Tanning.AcornsPerLiter} je Liter; sie fallen selten aus dem Laub.",
                $"Es muss für das ganze Wasser reichen. Nach {Lasts(Tanning.BrewHours)} ist es schwache Gerbbrühe.",
                $"Starke Brühe: in die schwache noch einmal so viel Rinde oder Eicheln, wieder {Lasts(Tanning.BrewHours)}.",
                "Setz die Brühe an, solange die Häute im Kalk liegen, dann wartest du nur einmal."),
            P.Heading("Schritt 4: Gerben"),
            P.List(
                $"Geschabte Häute zuerst in die schwache Brühe, danach in die starke, je {Tanning.LitersPerHide} Liter. Käme die Haut gleich in die starke, ginge sie außen zu und bliebe innen roh.",
                "Übrige Brühe schöpfst du mit dem leeren Holzeimer heraus und gießt sie in ein anderes Fass.",
                $"Ein Fass nimmt {Barrels.Liters / Tanning.LitersPerHide} Häute auf einmal."),
            P.Text($"Ein voller Satz Lederrüstung ({setLeather} Leder) braucht {setLeather} Rohfelle, {setLiters} Liter von jedem Bad, zusammen {3 * ((setLiters + Tanning.LitersPerBark - 1) / Tanning.LitersPerBark)} Stück Rinde oder {3 * setLiters * Tanning.AcornsPerLiter} Eicheln, dazu Zwirn."),
            P.Recipes(ItemIds.OakBark, ItemIds.SoakedHide, ItemIds.ScrapedHide, ItemIds.TannedHide, ItemIds.Leather),
            P.Heading("Was man mit Leder macht"),
            P.List(
                "Lederteile: die einfachste äußere Bauart der Rüstung, ganz ohne Metall (siehe Rüstung bauen).",
                "Lederteile flickt man am Rüstungsständer mit Leder.",
                "Auch Kette, Brigantine, Platten- und Schuppenhelm sowie die besseren Taschen brauchen Leder."),
            P.See("guide:ruestung", "guide:kadaver", "guide:schaden", "guide:herstellen", "guide:bauen"),
        ],
        [ItemIds.Leather, .. Tanning.BodyIds]);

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
        // „5 + 8 Leder“: erst der Hauptstoff, dann was außer Zwirn noch dazugehört, für ein Teil oder den ganzen Satz
        static string Goods(ushort main, params ushort[] parts) => string.Join(" + ", parts
            .SelectMany(p => Recipes.All.First(x => x.Output.Id == p).Inputs).Where(i => i != main && i != ItemIds.Cordage).Distinct()
            .Select(i => $"{parts.Sum(p => Of(p, i))} {ItemRegistry.Get(i).Name}").Prepend($"{parts.Sum(p => Of(p, main))}"));

        var spotRows = spots.Select(s => $"{ArmorParts.SpotName(s)}|{ArmorRules.SlotName((int)ArmorParts.Zone(s))}|{ArmorParts.Coverage(s) * 100:0} %")
            .Prepend("Stelle|Zone|Anteil an der Zone").ToArray();
        var stuffRows = Enum.GetValues<ArmorStuff>().Where(x => x is not (ArmorStuff.Bone or ArmorStuff.Leather or ArmorStuff.Wood) && !ArmorParts.IsBear(x) && !ArmorParts.IsLate(x)).Select(stuff => // Holz, Bär: guide:kleidung
        {
            string At(ArmorForm form) => ArmorParts.Exists(ArmorSpot.Chest, form, stuff) ? $"{ArmorParts.Protection(form, stuff) * 100:0} %" : "–";
            var any = ArmorParts.Exists(ArmorSpot.Chest, ArmorForm.Padding, stuff) ? ArmorForm.Padding : ArmorForm.Plate;
            return $"{ArmorParts.StuffName(stuff)}|{At(ArmorForm.Padding)}|{At(ArmorForm.Chain)}|{At(ArmorForm.Plate)}|{ArmorParts.GuardOf(any, stuff).Level}|{WearRules.Lasts(ArmorParts.Durability(any, stuff))}";
        }).Prepend("Material|Polster|Kette|Platte|Schutzstufe|Treffer je Teil").ToArray();

        // die äußeren Bauarten; die Haltbarkeit hängt am Metall, das Verhältnis zur Platte ist für jedes gleich
        var iron = ArmorStuff.Iron;
        var outerRows = ArmorParts.OuterForms.Select(form =>
        {
            string guard = string.Join(" / ", ArmorParts.ShownMetals.Select(m => $"{ArmorParts.Protection(form, ArmorParts.StuffOf(m)) * 100:0}"));
            string flat = string.Join(" / ", ArmorParts.ShownMetals.Select(m => $"{ArmorParts.GuardOf(form, ArmorParts.StuffOf(m)).Flat:0.##}"));
            string under = ArmorParts.OverMail(form, ArmorSpot.Chest) ? "Polster und Kette (Schultern, Knie: Polster)" : "Polster";
            return $"{ArmorParts.FormName(form)}|{guard} %|{flat}|{ArmorParts.LoadOf(form) * 100:0} %|"
                + $"{ArmorParts.Durability(form, iron) * 100 / ArmorParts.Durability(ArmorForm.Plate, iron)} %|{under}";
        }).Prepend($"Bauart|Schutz ({string.Join(" / ", ArmorParts.ShownMetals.Select(MetalData.Name))})|Abzug|bremst|Haltbarkeit (Platte 100 %)|braucht darunter").ToArray();

        // was ein voller Satz seinen Träger kostet
        var bandage = ItemRegistry.All.Where(d => d.Heal is not null).OrderBy(d => d.Heal!.UseSeconds).ElementAt(ItemRegistry.All.Count(d => d.Heal is not null) / 2);
        var burdenRows = new[] { ArmorForm.Leather, ArmorForm.Chain }.Concat(ArmorParts.OuterForms.OrderBy(ArmorParts.LoadOf)).Select(form =>
        {
            var b = ArmorParts.BurdenOf(form);
            return $"{ArmorParts.FormName(form)}|{b.Walk * 100:0} %|{(b.Hunger > 0 ? $"+{b.Hunger * 100:0.#} %" : "–")}|{Aiming.Best(-b.Aim) * 100:0.#} %|{Healing.UseSeconds(bandage.Heal!, b.Heal):0.#} s";
        }).Prepend($"Voller Satz|langsamer|Hunger|beste Genauigkeit|{bandage.Name} anwenden").ToArray();

        // Kosten je Stelle und für den ganzen Satz, mit Kupfer; die letzte Zeile rechnet in Barren
        ushort ring = ArmorParts.ChainRings(Metal.Copper), sheet = Forging.Plate(Metal.Copper), platelet = ArmorParts.Platelets(Metal.Copper);
        int sheetIngots = Forging.All.First(r => r.Output.Id == sheet).Ingots;
        ushort[] mail = [.. spots.Select(CopperMail)], plates = [.. spots.Select(CopperPlates)], padding = [.. spots.Select(Linen)];
        ushort[] scales = Copper(spots, ArmorForm.Scale), lamellae = Copper(spots, ArmorForm.Lamellar), coat = Copper(spots, ArmorForm.Brigandine);
        static int All(ushort item, ushort[] parts) => parts.Sum(p => Of(p, item));
        string[] costRows =
        [
            "Stelle|Polster: Leinen|Kette: Bund Ringe|Platte: Bleche",
            .. spots.Select((s, i) => $"{ArmorParts.SpotName(s)}|{Goods(ItemIds.Linen, padding[i])}|{Goods(ring, mail[i])}|{Goods(sheet, plates[i])}"),
            $"Voller Satz|{Goods(ItemIds.Linen, padding)}|{Goods(ring, mail)}|{Goods(sheet, plates)}",
            $"Barren|–|{All(ring, mail) * Forging.IngotsPerChainRings}|{All(sheet, plates) * sheetIngots}",
        ];
        string[] plateletRows =
        [
            "Stelle|Schuppen: Plättchen|Lamellen: Plättchen|Brigantine: Bleche",
            .. spots.Select((s, i) => $"{ArmorParts.SpotName(s)}|{Goods(platelet, scales[i])}|{Goods(platelet, lamellae[i])}|{Goods(sheet, coat[i])}"),
            $"Voller Satz|{Goods(platelet, scales)}|{Goods(platelet, lamellae)}|{Goods(sheet, coat)}",
            $"Barren|{All(platelet, scales) / Forging.PlateletsPerIngot}|{All(platelet, lamellae) / Forging.PlateletsPerIngot}|{All(sheet, coat) * sheetIngots}",
        ];
        // Leder: Kosten je Stelle (aus den Rezepten) und die Werte der Bauart
        var leatherRows = spots.Select(s => $"{ArmorParts.SpotName(s)}|{Of(LeatherPart(s), ItemIds.Leather)}|{Of(LeatherPart(s), ItemIds.Cordage)}")
            .Prepend("Stelle|Leder|Zwirn").Append($"Voller Satz|{spots.Sum(s => Of(LeatherPart(s), ItemIds.Leather))}|{spots.Sum(s => Of(LeatherPart(s), ItemIds.Cordage))}").ToArray();
        string leatherWeak = DamageTypes.Name(DamageTypes.All.OrderBy(t => ArmorParts.Resist(ArmorForm.Leather, t)).First());
        // wogegen eine Bauart hält, in Prozent des Durchschnitts der Bauart
        ArmorForm[] resistForms = [ArmorForm.Padding, ArmorForm.Chain, ArmorForm.Plate, ArmorForm.Scale, ArmorForm.Lamellar, ArmorForm.Brigandine, ArmorForm.Leather];
        var resistRows = resistForms.Select(f => $"{ArmorParts.FormName(f)}|" + string.Join("|", DamageTypes.All.Select(t => $"{ArmorParts.Resist(f, t) * 100:0} %")))
            .Prepend("Bauart hält gegen|Hieb|Stich|Wucht").ToArray();
        float chainLoad = ArmorParts.LoadOf(ArmorForm.Chain) * 100;
        ushort[] visors = [.. ArmorParts.AllMetals.Select(m => ArmorParts.Id(ArmorSpot.Visor, ArmorForm.Visor, ArmorParts.StuffOf(m)))];
        ushort[] crests = [.. new[] { ArmorStuff.Linen, ArmorStuff.Fur, ArmorStuff.Bone }.Select(x => ArmorParts.Id(ArmorSpot.Crest, ArmorForm.Crest, x))];
        string visorDurability = string.Join(" / ", visors.Select(v => $"{WearRules.Lasts(ArmorParts.Info(v)!.Durability)}"));
        float visorLoad = ArmorParts.PieceLoad([new ItemStack(visors[0], 1)], ArmorPiece.Helmet) * 100;

        yield return new LexiconPage("guide:ruestung", Craft, "Rüstung bauen",
        [
            P.Text("Rüstung wird Stück für Stück am Rüstungsständer zusammengesteckt: acht Stellen, an jeder bis zu drei Schichten, am Helm dazu Visier und Helmzier, jedes Teil aus seinem eigenen Material. Die Teile einer Zone (Kopf, Körper, Beine) verbindet man mit Nähzeug zu einem Stück, das man anzieht."),
            P.Heading("Stellen"),
            P.Table(spotRows),
            P.Text($"Man muss nicht alles belegen, aber jeder Treffer geht auf eine Stelle, und nur was dort sitzt, hält ihn auf. Den Kopf treffen {MetalData.PieceShare(ArmorPiece.Helmet) * 100:0} %, den Körper {MetalData.PieceShare(ArmorPiece.Chest) * 100:0} % und die Beine {MetalData.PieceShare(ArmorPiece.Legs) * 100:0} % aller Schläge."),
            P.Heading("Schichten"),
            P.List(
                "Polster (Leinen oder Fell) liegt innen. Es wärmt, bremst nicht und schützt wenig.",
                $"Kette aus einem von neun Metallen braucht das Polster darunter. Rundum bremst sie um {chainLoad:0} %.",
                "Außen liegt eine Bauart nach Wahl: Platte, Schuppen, Lamellen oder Brigantine, oder Leder aus gegerbten Fellen ganz ohne Metall. Silber und Gold sind zu weich dafür, aus ihnen gibt es nur Kette und Platte; Lamellen gibt es nicht aus Meteoreisen. Form und Material sind unabhängig.",
                "Die Bauart bestimmt vor allem, wie viel die Rüstung abhält und wie sehr sie bremst, das Metall die Schutzstufe und die Haltbarkeit. Jedes Teil darf aus einem anderen sein."),
            P.Table(stuffRows),
            P.Text($"Die Prozente gelten für einen Treffer auf dieses Teil. Es zählt immer die beste heile Schicht an der Stelle. Unter Platte und Schuppen steckt die Kette schon in deren Zahl, unter Lamellen, Brigantine und Leder hält sie noch {ArmorParts.SecondLayer * 100:0} % vom Rest ab."),
            P.Heading("Was ein Treffer kostet"),
            P.List(
                "Zuerst geht der Abzug der Rüstung vom Schaden ab, vom Rest hält sie ihren Anteil ab. Kleine Bisse kommen an gutem Metall gar nicht durch.",
                $"Jede Waffe und jedes Tier hat eine Schadensstufe. Je Stufe verliert die Rüstung {Combat.FlatWithin:0.#} vom Abzug und {Combat.ShareWithin * 100:0} % ihres Anteils, für jede Stufe über ihrer Schutzstufe aber {Combat.FlatBeyond:0.#} und {Combat.ShareBeyond * 100:0} %. Platte verliert darüber nur halb so viel, Leder immer."),
            P.Heading("Äußere Bauarten"),
            P.Table(outerRows),
            P.List(
                "Platte schützt am meisten und bremst am meisten. Außer an Schultern und Knien braucht sie die Kette darunter.",
                "Schuppen brauchen selbst das wenigste Metall und halten am längsten, wiegen aber viel. Sie liegen wie die Platte über der Kette.",
                "Lamellen sind Plättchen, mit Riemen aus Rohfell verschnürt: die leichteste äußere Bauart aus Metall, sie hält aber am wenigsten ab.",
                "Brigantine ist Blech zwischen zwei Lagen Leder: Sie hält Stiche am besten aus, nutzt sich aber am schnellsten ab."),
            P.Heading("Was Rüstung kostet"),
            P.Table(burdenRows),
            P.Text("Wer nur einen Teil trägt, spürt auch nur einen Teil davon. Schwere Rüstung lässt dich außerdem langsamer zur Ruhe kommen, wenn du mit Bogen, Armbrust oder Speer zielst. Ein Verband heilt in Rüstung so viel wie ohne, er dauert nur länger."),
            P.Heading("Leder"),
            P.Text($"Leder ist die einfachste äußere Bauart: kein Metall, nur gegerbtes Leder (siehe Leder gerben) und Zwirn. Es liegt wie Lamellen und Brigantine auf dem Polster und braucht keine Kette. Es hält {ArmorParts.Protection(ArmorForm.Leather, ArmorStuff.Leather) * 100:0} % ab (weniger als jedes Metall), bremst nur {ArmorParts.LoadOf(ArmorForm.Leather) * 100:0} % (am wenigsten aller Bauarten) und hält {WearRules.Lasts(ArmorParts.Durability(ArmorForm.Leather, ArmorStuff.Leather))} Treffer. Am schwächsten ist es gegen {leatherWeak}."),
            P.Table(leatherRows),
            P.Heading("Wogegen eine Bauart hält"),
            P.Text("Jede Bauart hält Hieb, Stich und Wucht verschieden gut aus (siehe Schadensarten). Über 100 % kommt von dem, was sie durchlässt, entsprechend weniger an, darunter mehr: bei 120 % ein Fünftel weniger, bei 80 % ein Fünftel mehr. Der Durchschnitt der drei ist immer genau 100 %, der Schutz aus den Tabellen oben gilt also im Mittel."),
            P.Table(resistRows),
            P.Heading("Visier und Helmzier"),
            P.List(
                "Beide brauchen einen Helm am Ständer (jede äußere Bauart) und haben je ein eigenes Feld.",
                $"Visier (aus jedem Rüstungsmetall): deckt das Gesicht. Von jedem Treffer am Kopf kommt {ArmorParts.VisorHolds * 100:0} % weniger durch. Es bremst um {visorLoad:0.#} % und hält {visorDurability} Treffer. Ohne Visier trifft ein Schlag aufs Gesicht den Helm.",
                "Helmzier (Leinen, Fell oder Knochen): reiner Schmuck, schützt nicht, wiegt nichts und nutzt sich nicht ab."),
            P.Heading("Geschneidertes Polster"),
            P.Text($"Aus Steppleinen näht man ein feineres Polster: wie das aus Leinen, aber statt des einen Zwirns liegt Nähzeug im Raster. Es hält {ArmorParts.Protection(ArmorForm.Padding, ArmorStuff.Tailored) * 100:0} % statt {ArmorParts.Protection(ArmorForm.Padding, ArmorStuff.Linen) * 100:0} % ab und nimmt die Farbe des Leinens an, aus dem es genäht ist. Zwölf gibt es: ungefärbt, die zehn Farben und Rosa. Fertig genäht färbt man es im Fass wie ein Leinenkleid, nur nicht in Rosa."),
            P.Show([.. spots.Select(x => ArmorParts.Id(x, ArmorForm.Padding, ArmorStuff.Tailored))]),
            P.Recipes([.. spots.Take(2).Select(x => ArmorParts.Id(x, ArmorForm.Padding, ArmorStuff.Tailored))]),
            P.Heading("Teile herstellen"),
            P.List(
                "Rüstung ist teuer. Fang mit einem Teil an, statt auf den ganzen Satz zu sparen: Jede Stelle schützt für sich.",
                "Polster und Platten: im Raster zwei Felder Flachszwirn (Bänder und Riemen) und ein Feld mit Leinen, Rohfell oder Blechen. Wie die drei Felder liegen, sagt die Stelle, bei Polster und Platte gleich. Der Plattenhelm hat statt des einen Zwirns ein Lederfutter.",
                "Kettenteile: Kettenringe, in jedes Feld ein Bund, in der Form des Teils. In ein Feld kommt Leder als Unterlage, nur die Kettenhaube braucht keines.",
                "Schuppen, Lamellen und Brigantine liegen im Raster wie Polster und Platte der Stelle, nur mit anderem Inhalt. Schuppen: ins einzelne Feld (dort, wo sonst Stoff oder Blech liegt) Leinen, am Helm Leder, in die beiden anderen Plättchen. Lamellen: ins einzelne Feld Rohfell, in die beiden anderen Plättchen. Brigantine: ins einzelne Feld Bleche, in die beiden anderen Leder.",
                "Leder: wie Polster und Platte der Stelle, ins einzelne Feld das Leder (die Menge steht in der Tabelle bei Leder), in die beiden anderen je ein Zwirn.",
                "Visier: ein Blech über Flachszwirn. Helmzier: zwei Leinen, Rohfell oder Knochen in einem Feld, darunter zwei Felder Flachszwirn.",
                $"Kettenringe und Metallplättchen schmiedet man am Amboss, ein Bund Ringe und ein Blech brauchen je {Forging.IngotsPerChainRings} Barren, ein Barren gibt {Forging.PlateletsPerIngot} Bund Plättchen. Alle drei schlägt auch das Hammerwerk."),
            P.Table(costRows),
            P.Table(plateletRows),
            P.Text($"Die Zahlen sind die Mengen für das ganze Rezept, auf die Felder verteilt wie oben beschrieben, ohne den Zwirn. Ein Rohfell ist nur eine kleine Haut: Aus Rohfell braucht ein Polster {Recipes.PeltsPerLinen}-mal so viele Stücke wie aus Leinen."),
            P.Recipes([.. ArmorParts.AllMetals.Select(ArmorParts.ChainRings), .. ArmorParts.PlateletMetals.Select(ArmorParts.Platelets)]),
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
                "Anziehen: im Inventar Umschalt + Klick, oder im Charakterfenster (~character~) ins Rüstungsfeld legen.",
                "Zerlegen: das Stück am Ständer ins Feld „Zerlegen“ legen oder mit ihm in der Hand auf den Ständer rechtsklicken, dann stecken die Teile wieder einzeln darauf. Die Felder dieser Stellen müssen dafür frei sein."),
            P.Heading("Flicken"),
            P.List(
                "Der Knopf „Flicken“ im Fenster des Ständers bessert die abgenutzten Teile aus, die darauf stecken. Dafür braucht man Nähzeug und im Inventar das Material des Teils.",
                "Polster: Leinen oder Rohfell. Kette: Kettenringe. Platte, Brigantine und Visier: Bleche. Schuppen und Lamellen: Plättchen. Leder: Leder. Bei Metallteilen immer vom selben Metall.",
                "Jedes Stück Material gibt die halbe Haltbarkeit des Teils zurück; auch kaputte Teile werden so wieder ganz."),
            P.Heading("Schutz und Verschleiß"),
            P.List(
                "Rüstung schützt nur gegen Tiere und Monster.",
                "Ein Treffer geht auf Kopf (20 %), Körper (50 %) oder Beine (30 %) und dort auf eine Stelle. Nur deren Teile nutzen sich ab: das äußerste um 4, das darunter um 2, das innerste um 1.",
                "Ein kaputtes Teil bleibt im Stück und bremst weiter, schützt und wärmt aber nicht mehr. Zum Flicken oder Austauschen das Stück am Ständer zerlegen.",
                "Ein einzelnes abgenutztes Teil flickst du auch im Herstellraster: Teil und Material hineinlegen, ohne Nähzeug.",
                "Helme, Brustpanzer und Beinschienen aus alten Spielständen zählen als voller Satz aus Leinenpolster, Kette und Platte ihres Metalls. Herstellen kann man sie nicht mehr."),
            P.See("guide:spaete_ruestung", "guide:schaden", "guide:gerben", "guide:kampf", "guide:heilen", "guide:ruinen", "guide:amboss", "guide:herstellen", "guide:wetter"),
        ],
        [
            BlockIds.ArmorStand, ItemIds.SewingKit, ItemIds.HeadArmor, ItemIds.BodyArmor, ItemIds.LegArmor,
            .. ArmorParts.AllMetals.Select(ArmorParts.ChainRings), .. ArmorParts.PlateletMetals.Select(ArmorParts.Platelets),
            .. Enumerable.Range(0, ArmorParts.Count).Select(ArmorParts.IdAt),
        ]);

        foreach (var page in DamagePages()) yield return page; // Schadensarten (Guides.Damage.cs)
        foreach (var page in RuinPages()) yield return page; // Ruinen und Bauwerke (Guides.Ruins.cs)
    }
}
