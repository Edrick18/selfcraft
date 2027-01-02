using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> MetalPages()
    {
        static string N(ushort id) => ItemRegistry.Get(id).Name;
        static string Degrees(double t) => $"{t:0} °C";
        static string Rock(params ushort[] rocks) => string.Join(", ", rocks.Select(N));

        // ---------------- Erze und Waschpfanne ----------------
        var grades = new[] { OreGrade.Poor, OreGrade.Medium, OreGrade.Rich, OreGrade.Bountiful };
        string Yield(int kind, OreVariant variant = OreVariant.Common) => string.Join(" / ", grades.Select(g => Ores.Nuggets(Ores.Block(kind, g, variant))));
        ushort[] oreBlocks = [.. new[] { 0, 1, 2, Ores.Lead, Ores.Pyrite }.SelectMany(k => grades.Select(g => Ores.Block(k, g))),
            .. new[] { OreVariant.Malachite, OreVariant.Limonite, OreVariant.Magnetite, OreVariant.Cerussite }.SelectMany(v => grades.Select(g => Minerals.Block(v, g))),
            Minerals.ZincOre, Minerals.BismuthOre, Minerals.LigniteOre, Minerals.AnthraciteOre, Minerals.LooseMalachite, Minerals.LooseLimonite, Minerals.LooseLignite,
            Minerals.LooseZinc, Minerals.LooseBismuth, Minerals.LooseMagnetite, Minerals.ChromiteOre, Minerals.SulfurCrust, Minerals.LoosePyrite, Minerals.LooseCerussite];
        // was die Pfanne findet, je nachdem, was die Körner danach zeigen: keine, wenige, viele
        byte[] Same(int level) => [.. Enumerable.Repeat((byte)level, OreScan.Kinds.Length)];
        double PanChance(ushort item, int level) => Panning.Chances(Same(level)).Where(c => c.Item == item).Sum(c => c.Chance);
        string PanRange(ushort item, int from, int to) => PanChance(item, from) is var lo && PanChance(item, to) is var hi && hi > lo
            ? $"{lo * 100:0.##} bis {hi * 100:0.##} %" : lo < 0.001 ? lo > 0 ? "fast nie" : "nie" : $"{lo * 100:0.##} %";
        var panRows = Panning.Chances(Same(OreTraces.MaxLevel)).OrderByDescending(t => t.Chance)
            .Select(t => $"{N(t.Item)}|{PanRange(t.Item, 0, 0)}|{PanRange(t.Item, 1, Panning.MuchFrom - 1)}|{PanRange(t.Item, Panning.MuchFrom, OreTraces.MaxLevel)}")
            .Prepend("Fund je Durchgang|keine Körner|wenige Körner|viele Körner").ToArray();

        yield return new LexiconPage("guide:erze", Metals, "Erze und Waschpfanne",
            [
                LexiconPart.Text("Metall steckt in Erz: Kupfer, Zinn und Eisen, dazu Zink und Wismut für Bronze ohne Zinn, Blei für Kugeln und Chrom für Edelstahl. Außerdem gibt es drei Kohlen, Schwefel für Schießpulver sowie Salpeter und Phosphorit als Dünger; auch Salpeter gehört ins Pulver."),
                LexiconPart.Heading("Welches Erz gibt welches Metall"),
                LexiconPart.Table(
                    "Erz|sieht aus|liegt in|gibt",
                    $"{N(BlockIds.CopperOre)}|messinggelb, grün angelaufen|jedem anderen Gestein|Kupfer",
                    $"Malachit|grüne, gebänderte Krusten|{Rock(BlockIds.Limestone, Rocks.Chalk, Rocks.Marble)}|Kupfer",
                    $"{N(BlockIds.IronOre)}|rostrot|{Rock(BlockIds.Granite, Rocks.Gneiss)}|Eisen",
                    $"Limonit|ocker, erdig|{Rock(BlockIds.Sandstone, BlockIds.Limestone, BlockIds.Slate)}|Eisen",
                    $"Magnetit|schwarze, glänzende Körner|{Rock(BlockIds.Basalt, Rocks.Andesite, Rocks.Marble)}|Eisen",
                    $"{N(BlockIds.TinOre)}|dunkle Körner|{Rock(BlockIds.Granite, Rocks.Gneiss)}|Zinn",
                    $"{N(ItemIds.Sphalerite)}|honigbraun, glänzend|{Rock(BlockIds.Limestone, BlockIds.Slate, Rocks.Marble)}|Zink",
                    $"{N(ItemIds.Bismuthinite)}|silbrige Nadeln, bunt angelaufen|{Rock(BlockIds.Granite, BlockIds.Basalt)}|Wismut",
                    $"{N(Minerals.ChromiteOre)}|schwarze Körner in dünnen Bändern|{Rock(Rocks.Gneiss, BlockIds.Basalt, Rocks.Andesite)}, nur tief|Chrom",
                    $"Bleiglanz|bleigraue, spiegelnde Würfel|{Rock(BlockIds.Limestone, BlockIds.Slate)}, tief|Blei",
                    $"Weißbleierz|weiße, seidige Stängel in rostiger Erde|{Rock(BlockIds.Limestone, BlockIds.Slate, BlockIds.Sandstone, Rocks.Chalk)}, dicht unter dem Gras|Blei",
                    $"Pyrit|blassgoldene, gestreifte Würfel|{Rock(BlockIds.Slate)}, nahe der Kohle|Schwefel (im Tiegel)",
                    $"{N(Minerals.SulfurCrust)}|matte, gelbe Kruste|{Rock(BlockIds.Basalt, Rocks.Andesite)}, an Höhlenwänden|Schwefel"),
                LexiconPart.Text($"Jeder Kupferbrocken gibt gleich viel Kupfer, jeder Eisenerzbrocken gleich viel Eisen und jeder Bleierzbrocken gleich viel Blei, egal aus welchem Erz. Man kann sie in jedem Ofen, im Tiegel und in jedem Rezept mischen. Ein Brocken enthält {Casting.UnitsPerNugget} Einheiten Metall, ein Barren {Casting.UnitsPerIngot}."),
                LexiconPart.Heading("Erz finden"),
                LexiconPart.List(
                    "Lose Brocken auf Gras oder Sand kann man einfach aufheben. Dicht darunter liegt das Vorkommen, aus dem sie stammen.",
                    "Flache Vorkommen dicht unter dem Gras gibt es von jedem Metall außer Chrom und von Braunkohle. Für Werkzeug und Rüstung reichen sie aus.",
                    "In den Erzfeldern liegt tief im Berg mehr auf einmal: Dort sind die Lager groß. Man muss sie nicht suchen, aber es lohnt sich.",
                    $"Auch anderswo lohnt sich die Tiefe. Mehr als {TerrainGenerator.DeepTop} Blöcke unter dem Gras stecken viele kleine Lager von Kupfer, Zinn, Zink, Wismut und Kohle: Linsen, Flöze und Gänge, kleiner als die in den Erzfeldern. "
                    + "Von oben verrät sie nichts, weder Brocken noch Waschpfanne noch Hammerprobe. Ein tiefer Schacht oder Stollen trifft sie; der Handbohrer, das Abklopfen und der Erzscanner finden sie.",
                    "Manche Gegenden sind reich an diesen kleinen Lagern, andere leer. Hast du eines gefunden, liegen in der Nähe oft noch mehr davon.",
                    "Je tiefer ein Lager liegt, desto reicher ist sein Erz oft.",
                    "Kohle liegt in flachen Flözen: Braunkohle oben, Steinkohle darunter, Anthrazit am tiefsten.",
                    $"Chromerz liegt nur tief, meist {TerrainGenerator.ChromiteShallow} bis {TerrainGenerator.ChromiteDeep} Blöcke unter dem Gras: flache Lagen, wenige Blöcke dick, oft zwei oder drei nah beieinander. Lose Brocken gibt es davon nicht.",
                    $"Blei: Dicht unter dem Gras, bis etwa {TerrainGenerator.LeadWeathered} Blöcke tief, ist es zu Weißbleierz verwittert. Darunter ist es Bleiglanz, und davon liegt viel mehr beieinander.",
                    "Schwefel: Schau in Höhlen nach gelben Krusten an Wand und Decke. In Vulkanland sitzen sie überall im Basalt, anderswo in dunklen Schloten, die der Gang anschneidet.",
                    "Pyrit begleitet die Kohle. Neben jedem kleinen Kohlennest liegen auch Pyritbrocken im Gras, und zu jedem Flöz gehört eine Linse im Schiefer wenige Blöcke darüber oder darunter. Mit Gold hat er nichts zu tun, auch wenn er glänzt.",
                    $"In Erzfeldern liegen viele Lager eines Erzes beieinander, auch große in der Tiefe. Sie verraten sich dem, der danach sucht, bis zu {OreTraces.FieldReach[^1]} Blöcke weit: in der Steinzeit in der Waschpfanne (weiter unten), ab der Kupferzeit unter dem Geologenhammer. "
                    + "In der Moderne zeigt der Erzscanner, in welcher Richtung es liegt."),
                LexiconPart.Heading("Abbauen"),
                LexiconPart.Text("Stein und Erz geben nur mit einer passenden Spitzhacke etwas her. Jeder Erzblock gibt einen Klumpen, jeder vierte im Mittel zwei. Die Erze haben Gütestufen (arm, mittel, reich, ergiebig; silberhaltiger Bleiglanz nur arm und mittel): je besser das Erz, desto größer der Klumpen. Quarz mit Silber, Nickel-, Ilmenit- und Rhodochrositerz geben bei besserer Güte mehr Brocken."),
                LexiconPart.Table(
                    "Block|braucht mindestens|gibt",
                    $"{N(BlockIds.CopperOre)}, Malachit|Kupferspitzhacke|1 Klumpen für {Yield(0)} Brocken",
                    $"{N(BlockIds.TinOre)}|Kupferspitzhacke|1 Klumpen für {Yield(1)} Brocken",
                    $"Limonit|Bronzespitzhacke|1 Klumpen für {Yield(2, OreVariant.Limonite)} Brocken",
                    $"{N(BlockIds.IronOre)}|Bronzespitzhacke|1 Klumpen für {Yield(2)} Brocken",
                    $"Magnetit|Bronzespitzhacke|1 Klumpen für {Yield(2, OreVariant.Magnetite)} Brocken",
                    $"{N(ItemIds.Sphalerite)}|Kupferspitzhacke|1 Klumpen für {MineralItems.Yields(Minerals.ZincOre)} Brocken",
                    $"{N(ItemIds.Bismuthinite)}|Kupferspitzhacke|1 Klumpen für {MineralItems.Yields(Minerals.BismuthOre)} Brocken",
                    $"{N(Minerals.ChromiteOre)}|Stahlspitzhacke|1 Klumpen für {MineralItems.Yields(Minerals.ChromiteOre)} Brocken",
                    "Braunkohle|Kupferspitzhacke|1, manchmal 2",
                    "Steinkohle, Anthrazit|Bronzespitzhacke|1, manchmal 2",
                    $"Bleiglanz|Kupferspitzhacke|1 Klumpen für {Yield(Ores.Lead)} Brocken",
                    $"Weißbleierz|Bronzespitzhacke|1 Klumpen für {Yield(Ores.Lead)} Brocken",
                    $"Pyrit|Bronzespitzhacke|1 Klumpen für {Yield(Ores.Pyrite)} Brocken",
                    "Phosphorit, Schwefelkruste|Kupferspitzhacke|1, manchmal 2",
                    "Salpeter|Kupferspitzhacke|nur jeder zweite Block eines"),
                LexiconPart.Text($"Selten (1 von {1 / CrystalOres.Chance:0} Blöcken Kupfer-, Zinn- oder Eisenerz) liegt ein Erzkristall dabei. Er enthält viel mehr Metall als ein Klumpen."),
                LexiconPart.Heading("Klumpen zerschlagen"),
                LexiconPart.List(
                    "Klumpen und Erzkristalle nimmt kein Tiegel und kein Ofen. Erst zerschlagen, dann schmelzen.",
                    "Leg Klumpen mit Umschalt und Rechtsklick auf harten Boden: Stein, Mauerwerk oder Metall. Auf Erde und Holz geben sie nur nach.",
                    "Hammer in die Hand und die rechte Maustaste halten: Der Klumpen reißt auf und zerfällt in Brocken seiner Sorte, dann kommt der nächste dran. Ein Holzklöpfel oder Steinschlägel reicht. Mit Eisen, Stahl und dem Vorschlaghammer genügt ein Schlag.",
                    "Jeder Klumpen nutzt den Hammer einmal ab.",
                    "Das Pochwerk zerstößt Klumpen von allein (siehe Maschinen)."),
                LexiconPart.Recipes(ItemIds.WoodMallet, ItemIds.StoneMallet),
                LexiconPart.Text($"Brocken von Kupfer, Zinn, Zink, Wismut und Blei kommen in den Tiegel, die von Eisen in den Rennofen oder Hochofen. Pyritbrocken kommen allein in den Tiegel: {Casting.PyritePerSulfur} geben auf der Feuerstelle ab {Casting.SulfurFrom:0} °C einen {N(ItemIds.Sulfur)}, der Tiegel bleibt."),
                LexiconPart.Heading("Die drei Kohlen"),
                LexiconPart.Table([
                    "Kohle|so heiß|brennt|taugt für",
                    .. new (ushort Id, string Use)[]
                    {
                        (ItemIds.Lignite, "Herd, Esse, Brenngrube, Koksofen, Kessel, Lok und Dampfboot"),
                        (ItemIds.Coal, "dasselbe, dazu Rennofen und Zementationsofen"),
                        (ItemIds.Anthracite, "Herd, Esse, Rennofen, Kessel, Lok und Dampfboot, dazu Hochofen, Frischherd und Zementationsofen"),
                    }.Select(c => $"{N(c.Id)}|{Degrees(Heat.FuelTemperature(c.Id))}|{FireRules.FuelSeconds(c.Id):0} s|{c.Use}")]),
                LexiconPart.Text("Koks gibt es aus Steinkohle und, etwas weniger, aus Braunkohle. Die Esse brennt mit Holzkohle, Koks und allen drei Kohlen, der Rennofen nicht mit Braunkohle: Sie ist dafür nicht heiß genug."),
                LexiconPart.Heading("Waschpfanne"),
                LexiconPart.List(
                    "Die Waschpfanne schnitzt man mit dem Messer aus einem Stamm.",
                    "Rechtsklick mit der leeren Pfanne auf Sand oder Kies (darüber muss Luft sein) füllt sie. Der Block verschwindet dabei.",
                    "Dann ins Wasser stellen (Füße im Wasser genügen) und die rechte Maustaste gedrückt halten.",
                    $"Eine Füllung reicht für {Panning.Passes} Durchgänge zu je {Panning.Seconds:0} Sekunden. Jeder kostet {Panning.SatietyPerPass:0} Sättigung und bringt höchstens einen Fund.",
                    "Die Pfanne nutzt sich nicht ab."),
                LexiconPart.Heading("Was die Körner verraten"),
                LexiconPart.Text("Die Pfanne merkt sich, wo der Sand herkam; waschen kannst du ihn, wo Wasser ist. Nach dem letzten Durchgang liegen am Boden der leeren Pfanne die schweren Körner aus diesem Sand, "
                    + "bis du sie neu füllst. Ihre Farbe sagt, welches Erz dort in der Gegend liegt:"),
                LexiconPart.Table("Körner|Erz", "grün|Kupfer", "stumpf schwarz|Zinn", "rostrot|Eisen", "schwarz und glänzend|Kohle", "gelb|Gold", "honigbraun|Zink", "silbrig|Wismut",
                    "blaugrau|Blei", "schwarz mit grünem Schimmer|Chrom"),
                LexiconPart.List(
                    $"Wenige Körner: Ein Erzfeld ist höchstens {OreTraces.FieldReach[^1]} Blöcke entfernt, oder du stehst schon darin. Viele Körner: Ein Lager ist höchstens {OreTraces.Reach[OreTraces.MaxLevel - Panning.MuchFrom]} Blöcke entfernt.",
                    $"Ein Nest unter dem Gras zeigt sich erst ab {OreTraces.NestReach[^1]} Blöcken, Gold ab {OreTraces.Reach[^1]}.",
                    $"Mehr als {Panning.MaxGrainKinds} Sorten zeigt die Pfanne nicht, die schwächsten gehen unter, zuallererst Chrom, dann Blei. Salpeter, Schwefel und Phosphorit schwimmen fort.",
                    "Von Blei und Chrom siehst du nur die Körner. Brocken wäschst du nie aus, die gibt es nur aus dem Boden.",
                    "Wasch Sand von mehreren Stellen und geh dorthin, wo die Körner mehr werden.",
                    $"Ein Fluss bringt Körner von oben mit, bis zu {OreTraces.StreamReach} Blöcke weit. Geh dem Wasser entgegen: Werden sie plötzlich weniger, bist du am Lager vorbei.",
                    "Je näher das Lager, desto mehr Erz ist auch im Sand. Kupfer findest du überall, wenn auch langsam:"),
                LexiconPart.Table(panRows),
                LexiconPart.Recipes(ItemIds.WashPan),
                LexiconPart.See("guide:geologenhammer", "guide:bohrkern", "guide:tiegel", "guide:oefen", "guide:hochofen", "guide:brenngrube", "guide:erzscanner", "guide:marker"),
            ],
            [
                ItemIds.CopperNugget, ItemIds.Cassiterite, ItemIds.IronOreChunk, ItemIds.Coal, .. MineralItems.Ids, ItemIds.WashPan, ItemIds.WashPanSand, ItemIds.WashPanGravel,
                ItemIds.RawWashPan, .. oreBlocks, BlockIds.CoalOre, BlockIds.LooseCopper, BlockIds.LooseTin, BlockIds.LooseIron,
            ]);

        foreach (var page in CoreDrillPages()) yield return page; // Guides.CoreDrill.cs
        yield return GeoHammerPage(); // Guides.Prospect.Hammer.cs

        // ---------------- Tiegel und Gießen ----------------
        var shapes = Enum.GetValues<MoldShape>();
        var molds = shapes.SelectMany(s => new[] { Items.Metals.Mold(s), Items.Metals.RawMold(s) }).ToArray();
        var fuelRows = new (string Name, ushort Fuel)[]
        {
            (N(ItemIds.Anthracite), ItemIds.Anthracite), (N(ItemIds.Coke), ItemIds.Coke), (N(ItemIds.Charcoal), ItemIds.Charcoal), (N(ItemIds.Coal), ItemIds.Coal),
            (N(ItemIds.Lignite), ItemIds.Lignite),
            (N(ItemIds.PeatPiece), ItemIds.PeatPiece), ("Stamm (jede Baumart, Bambus 700 °C)", BlockIds.Log), ($"{N(ItemIds.Firewood)}, {N(ItemIds.Stick)}", ItemIds.Firewood),
            ("Bretterblock (jede Holzart)", BlockIds.Planks), ("Brett (jede Holzart)", ItemIds.Board0), ($"{N(ItemIds.DryGrass)}, {N(ItemIds.PlantFiber)}", ItemIds.DryGrass),
        }.Select(f => $"{f.Name}|{Degrees(Heat.FuelTemperature(f.Fuel))}").Prepend("Brennstoff der Feuerstelle|so heiß").ToArray();

        yield return new LexiconPage("guide:tiegel", Metals, "Tiegel und Gießen",
            [
                LexiconPart.Text("Im Tiegel schmilzt man Kupfer und Zinn, mischt Bronze und gießt daraus Barren, Werkzeuge und die ersten Ambosse. Tiegel und Gussformen formt man aus Ton und brennt sie in der Brenngrube."),
                LexiconPart.Heading("Schmelzen"),
                LexiconPart.List(
                    "Den Tiegel auf der Feuerstelle in das Feld „Garen“ stellen oder in der Esse in das Feld „Tiegel“.",
                    "Erz oder Barren in die Felder „Im Gefäß“ (Feuerstelle) oder „Im Tiegel“ (Esse) legen.",
                    "Die Esse brennt mit Holzkohle, Koks oder Kohle und wird heißer als die Feuerstelle. Mit einem Blasebalg noch heißer, solange er bläst.",
                    $"Das Schmelzen dauert {Casting.MeltSeconds(Casting.UnitsPerIngot):0} Sekunden je Barren, mindestens {Casting.MeltSeconds(1):0} Sekunden.",
                    $"In den Tiegel passen {Casting.CrucibleCapacity} Einheiten."),
                LexiconPart.Table(
                    "Metall|schmilzt ab",
                    $"Zinn|{Degrees(Heat.MeltPoint(Metal.Tin))}",
                    $"Blei|{Degrees(Heat.MeltPoint(Metal.Lead))}",
                    $"Bronze|{Degrees(Heat.MeltPoint(Metal.Bronze))}",
                    $"Gold|{Degrees(Heat.MeltPoint(Metal.Gold))}",
                    $"Kupfer|{Degrees(Heat.MeltPoint(Metal.Copper))}",
                    $"Gusseisen (Roheisen)|{Degrees(Heat.MeltPoint(Metal.CastIron))}",
                    $"Glas (Glasgemenge)|{Degrees(Heat.MeltPoint(Metal.Glass))}"),
                LexiconPart.Table(fuelRows),
                LexiconPart.Text($"Die Esse bringt {Heat.ForgeBonus:0} °C dazu, ein Blasebalg weitere {Heat.BellowsBonus:0} °C. Zinn und Blei schmelzen über jedem Holzfeuer, Kupfer braucht Kohle; mit Braunkohle geht es gerade noch, aber langsam."),
                LexiconPart.Heading("Was in den Tiegel darf"),
                LexiconPart.List(
                    $"Kupferbrocken (Kupferkies und Malachit), Zinnstein, Zinkblende und Wismutglanz (je {Casting.UnitsPerNugget} Einheiten). Klumpen erst zerschlagen.",
                    $"Kupfer-, Zinn- und Bronzebarren (je {Casting.UnitsPerIngot}).",
                    $"Bleiglanz, Weißbleierz (je {Casting.UnitsPerNugget}) und Bleibarren, aber nur Blei mit Blei.",
                    "Alte Kupfer- und Bronzewerkzeuge: je nach Abnutzung die Hälfte bis alles von ihrem Metall.",
                    $"Messingbarren (je {Casting.UnitsPerIngot}) und Späne aus Kupfer, Bronze, Messing und Gusseisen (je {Casting.UnitsPerNugget}).",
                    "Roheisen, aber nur allein.",
                    $"Pyritbrocken, ebenfalls allein und nur auf der Feuerstelle: {Casting.PyritePerSulfur} geben einen Schwefel.",
                    $"Golderzbrocken (je {GlazingItems.GoldOreUnits}), Goldnuggets (je {GlazingItems.NuggetUnits}) und Goldbarren, aber nur Gold mit Gold.",
                    $"Glasgemenge (je {GlazingItems.BatchUnits}), nur allein und nur in der Esse heiß genug."),
                LexiconPart.Heading("Bronze mischen"),
                LexiconPart.Text("Zinn gibt Bronze, Zink mit Wismut gibt Wismutbronze:"),
                LexiconPart.Table(
                    "Bronze aus|Anteile|für einen Barren",
                    $"Kupfer und Zinn|{Items.Metals.BronzeTinMin * 100:0} bis {Items.Metals.BronzeTinMax * 100:0} % Zinn|18 Kupferbrocken, 2 Zinnsteine",
                    $"Kupfer, Zink und Wismut|{Items.Metals.BronzeZincMin * 100:0} bis {Items.Metals.BronzeZincMax * 100:0} % Zink, {Items.Metals.BronzeBismuthMin * 100:0} bis {Items.Metals.BronzeBismuthMax * 100:0} % Wismut"
                    + $"|{Casting.BismuthBronzeCopper} Kupferbrocken, {Casting.BismuthBronzeZinc} Zinkblende, {Casting.BismuthBronzeBismuth} Wismutglanz"),
                LexiconPart.Text($"Die Mischung braucht die Hitze des Kupfers ({Degrees(Heat.MeltPoint(Metal.Copper))}). Zinkblende oder Wismutglanz allein geben eigene Barren, zusammen ohne Kupfer geht es nicht. Barren, Bleche und Nägel aus Wismutbronze taugen im Raster auch, wo Bronze verlangt ist."),
                LexiconPart.Heading("Messing mischen"),
                LexiconPart.Text(MachiningItems.BrassNote + " Gebraucht wird es für Hülsen und feine Teile (siehe Genau arbeiten)."),
                LexiconPart.Heading("Gießen"),
                LexiconPart.List(
                    "Die gebrannte Gussform mit Rechtsklick auf festen, ebenen Boden mit Platz darüber stellen.",
                    "Mit dem Tiegel voll flüssigem Metall in der Hand Rechtsklick auf die Form: Sie füllt sich, der Rest bleibt im Tiegel.",
                    $"Ist das Metall unter {Casting.TakeOutBelow:0} °C abgekühlt, ohne Tiegel in der Hand Rechtsklick: Du nimmst das Stück heraus. So warm trägt man es auch ohne Zange. Das Abkühlen dauert gut eine Minute, im Regen weniger.",
                    "Rechtsklick ohne Tiegel zeigt auch, wie voll die Form ist.",
                    "Gussformen halten beliebig viele Güsse. Nur die Ambossform zerbricht, wenn du den Amboss herausnimmst.",
                    "Gieße unter einem Dach: Kommt Regen oder Wasser an eine Form mit flüssigem Metall, zerspringt sie. Ein Teil des Metalls ist dann verloren, der Rest liegt als Metallbruch da.",
                    "Zerschlägt man eine Form mit fertigem, erstarrtem Guss, fällt das Stück heraus. Halb volle oder noch flüssige Formen verlieren ihren Inhalt."),
                LexiconPart.Table(
                    "Form|braucht|Metall und Ergebnis",
                    $"Barren|{Casting.UnitsPerMold}|Kupfer, Zinn, Blei, Bronze, Gold: Barren. Gusseisen: Roheisen",
                    $"Spitzhacke, Beil, Schaufel, Hacke, Messer, Schwert, Hammer|{Casting.UnitsPerMold}|Kupfer, Bronze: der Kopf",
                    $"Prospektierhacke|{Casting.UnitsPerMold}|Kupfer, die Bronzen, Gold, Silber: der Kopf",
                    $"Geologenhammer|{Casting.UnitsPerMold}|Kupfer, Bronze, Wismutbronze: der Kopf",
                    $"Plättchen|{Casting.UnitsPerMold}|Kupfer, Bronze, Wismutbronze: {Forging.PlateletsPerIngot} Bund Metallplättchen",
                    $"Stielhammerkopf|{Casting.HelveHeadUnits}|die drei Bronzen: der Kopf des Hammerwerks",
                    $"Amboss|{Casting.AnvilUnits}|Kupfer, Bronze: der Amboss",
                    $"Glocke|{Casting.BellUnits}|die drei Bronzen: der Glockenkörper",
                    $"Topf, Zahnrad, Rohr|{Casting.UnitsPerMold}|nur Gusseisen",
                    $"Scheibe|{Casting.UnitsPerMold}|nur Glas"),
                LexiconPart.Text("Aus dem Gusseisenrohr macht man im Herstellraster zwei Wasserrohre."),
                LexiconPart.Heading("Wenn es nicht klappt"),
                LexiconPart.List(
                    "Ohne Tiegel schmilzt nichts.",
                    "Das Feuer ist zu kalt: Holzkohle nehmen.",
                    "Das Metall im Tiegel ist erstarrt: den Tiegel zurück ins Feuer stellen.",
                    "Zinn lässt sich nur zu Barren gießen. Gusseisen taugt nicht für Werkzeuge.",
                    "In eine angefangene Form kann kein anderes Metall dazu."),
                LexiconPart.Heading("Schmelzofen aus alten Welten"),
                LexiconPart.Text("Den alten Schmelzofen gibt es nur noch in alten Spielständen. Man füllt Holzkohle, Kupfer- oder Zinnbrocken (oder Barren zum Umgießen) und eine gebrannte Gussform ein und zündet mit dem Feuerbohrer an. Kupfer und Zinn zusammen ergeben Bronze, ein Blasebalg daneben macht ihn doppelt so schnell."),
                LexiconPart.Recipes(ItemIds.Crucible, Items.Metals.Mold(MoldShape.Ingot), BlockIds.Bellows),
                LexiconPart.See("guide:amboss", "guide:erze", "guide:hochofen", "guide:feuerstelle", "guide:brenngrube"),
            ],
            [
                ItemIds.Crucible, ItemIds.CrucibleMolten, ItemIds.RawCrucible, BlockIds.CastingMold, BlockIds.Smelter, .. molds,
                Items.Metals.Ingot(Metal.Copper), Items.Metals.Ingot(Metal.Tin), Items.Metals.Ingot(Metal.Bronze),
                ItemIds.CastIronGear, ItemIds.CastIronPipe,
            ]);

        // ---------------- Schmieden am Amboss ----------------
        var tongs = new[] { ItemIds.WoodTongs, ItemIds.BoneTongs, Tongs.Of(Metal.Copper), Tongs.Of(Metal.Bronze), Tongs.Of(Metal.Iron), ItemIds.SteelTongs };
        var tongsRows = tongs.Select(t => $"{N(t)}|{WearRules.Lasts(ItemRegistry.Get(t).Durability)} Sekunden").Prepend("Zange|hält heißes Metall").ToArray();

        yield return new LexiconPage("guide:amboss", Metals, "Schmieden am Amboss",
            [
                LexiconPart.Text("Am Amboss schmiedet man glühende Barren, Luppen und Blasenstahl zu Werkzeugen, Klingen, Blech und Waffen. Heiß gemacht wird das Metall in der Esse."),
                LexiconPart.Heading("Ambosse"),
                LexiconPart.Table(
                    "Amboss|schmiedet|entsteht",
                    $"{N(BlockIds.CopperAnvil)}|Kupfer, Bronze|aus Kupfer gegossen ({Casting.AnvilUnits} Einheiten)",
                    $"{N(BlockIds.BronzeAnvil)}|Kupfer, Bronze, Eisen|aus Bronze gegossen ({Casting.AnvilUnits} Einheiten)",
                    $"{N(Content.OreIds.BismuthAnvil)}|Kupfer, Bronze, Eisen|aus Wismutbronze gegossen ({Casting.AnvilUnits} Einheiten)",
                    $"{N(Content.OreIds.BlackAnvil)}|Kupfer, Bronze, Eisen|aus Schwarzbronze gegossen ({Casting.AnvilUnits} Einheiten)",
                    $"{N(BlockIds.Anvil)}|auch Stahl und Blasenstahl|Unter- und Oberteil am Bronzeamboss schmieden (je 5 Eisenbarren), mit Pottasche oder 2 Holzasche und dem Hammer im Herstellraster verschweißen",
                    $"{N(Content.OreIds.MeteorAnvil)}|auch Stahl und Blasenstahl|wie der Eisenamboss aus zwei Teilen Meteoreisen, am Eisenamboss geschmiedet",
                    $"{N(Content.OreIds.SteelAnvil)}|auch Stahl und Blasenstahl|wie der Eisenamboss aus zwei Teilen Stahl, am Eisenamboss geschmiedet"),
                LexiconPart.Text("Der Amboss stellt sich quer zu deinem Blick auf, das Horn zeigt nach rechts."),
                LexiconPart.Heading("Esse"),
                LexiconPart.List(
                    "Rechtsklick öffnet die Esse. Brennstoff ist Holzkohle, Koks, Braunkohle, Steinkohle oder Anthrazit.",
                    $"Ohne Fenster geht es mit Umschalt und Rechtsklick: Brennstoff nachlegen (mit Strg {HandFed.Many}), einen Barren, eine Luppe oder ein Werkstück in die Glut legen, mit leerer Hand das Stück herausnehmen.",
                    "Anzünden: Feuerbohrer oder brennende Fackel in die Hand und die rechte Maustaste auf der Esse gedrückt halten.",
                    "Der Feuerbohrer zündet nur in einem von vier Versuchen und nutzt sich dabei ab. Die Fackel klappt immer.",
                    "Regen löscht die Esse unter freiem Himmel. Stell sie unter ein Dach.",
                    "Barren, Luppen und angefangene Stücke ins Feld „Erhitzen“ legen.",
                    $"Greifer und Trichter holen das Stück wieder heraus, sobald es durchgeglüht ist (höchstens {Forging.GlowedThroughWithin:0} °C unter der Glut).",
                    "Ein Blasebalg an einer Seite der Esse macht sie heißer und bringt sie doppelt so schnell auf Hitze. Beim Setzen dreht er die Düse selbst zum Feuer.",
                    "Den einfachen und den kleinen Blasebalg tritt man: leere Hand, rechte Taste halten. Ein paar Stöße reichen für eine Weile.",
                    "Der große hängt an einer Welle und bläst von selbst. Mehr dazu auf der Seite „Blasebälge“."),
                LexiconPart.Table(
                    "Metall|schmiedbar ab",
                    $"Kupfer|{Degrees(Forging.WorkableFrom(Metal.Copper))}",
                    $"Bronze|{Degrees(Forging.WorkableFrom(Metal.Bronze))}",
                    $"Eisen|{Degrees(Forging.WorkableFrom(Metal.Iron))}",
                    $"Stahl|{Degrees(Forging.WorkableFrom(Metal.Steel))}"),
                LexiconPart.Heading("Heißes Metall und Zange"),
                LexiconPart.Text($"Was heißer als {Tongs.HotFrom:0} °C ist, trägst du nur mit einer Zange in der Hand oder in der Nebenhand: Barren, Luppen, angefangene Stücke, Gewalztes, den vollen Tiegel und frisches Werkzeug. Ohne Zange verbrennst du dich daran und lässt es sofort fallen."),
                LexiconPart.List(
                    $"Ein Griff mit bloßen Händen kostet {Tongs.BurnPerGrip:0.#} Leben, auch wenn es mehrere Stapel sind. Er allein tötet dich nicht.",
                    $"Alles Heiße fällt vor dir zu Boden, der Rest bleibt im Gepäck. Nach {Tongs.DropRest:0.#} Sekunden lässt es sich wieder aufheben; wer dann noch danebensteht, verbrennt sich noch einmal.",
                    "Die Taste X tauscht das gewählte Feld mit der Nebenhand.",
                    "Eine Zange genügt für alles Heiße, das du bei dir trägst. Solange du etwas davon trägst, nutzt sie sich ab. Zerbricht sie oder legst du sie weg, fällt es dir aus der Hand.",
                    "Mit der Zange Rechtsklick auf die Esse: Das Metall aus der anderen Hand kommt ins Feld „Erhitzen“, oder du nimmst das heiße Stück in die leere andere Hand. Ohne Zange öffnet sich nur das Fenster.",
                    "Wer im Wasser steht, verbrennt sich nicht: Es ist gleich kalt.",
                    "Greifer, Trichter, Förderbänder und Lager fassen Heißes ohne Zange an."),
                LexiconPart.Table(tongsRows),
                LexiconPart.Heading("Abkühlen"),
                LexiconPart.List(
                    "Ins Wasser geworfen ist ein Stück nach ein bis zwei Sekunden kalt.",
                    $"Rechtsklick mit dem heißen Stück auf Wasser oder auf eine Holzrinne, die Wasser führt, kühlt es sofort. Ebenso auf {N(BlockIds.Barrel)} oder {N(BlockIds.Tank)} mit Wasser, das kostet einen Liter.",
                    "Wer im Wasser steht, kühlt das Stück in der Hand mit.",
                    $"In Regen und Schneefall kühlt alles {Heat.RainFactor:0}-mal so schnell ab, auf Schnee und Eis {Heat.SnowFactor:0}-mal.",
                    "Im vollen Tiegel erstarrt das Metall. Es bleibt darin und schmilzt im Feuer wieder.",
                    "Barren, Luppen und Schmiedestücke kühlen über 200 °C schnell ab (in gut zwei Minuten auf die Hälfte), darunter um ein Grad je Sekunde.",
                    "Orange glühende Köpfe und Klingen aus Eisen und Stahl werden im Wasser hart, siehe „Härten“."),
                LexiconPart.Heading("Schmieden"),
                LexiconPart.List(
                    "Glühendes Metall in der Hand, Rechtsklick auf den leeren Amboss: Es liegt darauf, und du wählst die Vorlage. Die Liste zeigt, wie viele Würfel und Barren sie braucht.",
                    "Linksklick mit einem Metallhammer schlägt auf den anvisierten Würfel. Hältst du die Taste, schlägt der Hammer im Takt weiter.",
                    "Mit dem Hammer auf den Amboss blicken und F drücken öffnet die Modus-Wahl (dort auch mit den Zifferntasten).",
                    "Rechtsklick mit dem Hammer dreht das Stück um 90 Grad, geduckt andersherum. Die Vorlage dreht sich mit.",
                    "Rechtsklick mit einem glühenden Barren desselben Metalls legt Material nach: bis zu zwei Würfel auf jedes Feld in der Mitte, wo noch Platz ist. Zu Luppe und Blasenstahl passt kein Barren.",
                    "Rechtsklick mit leerer Hand nimmt das Stück herunter. Es behält seine Form, man legt es später wieder auf und schmiedet weiter.",
                    "Die grünen Marken zeigen, wo Metall fehlt, die lila, wo zu viel ist. Stimmt jeder Würfel in allen Schichten, bekommst du das fertige Stück. Ohne Zange bleibt es heiß auf dem Amboss liegen.",
                    "Zu kaltes Metall nimmt keinen Schlag an: zurück in die Esse.",
                    "Luppen und Blasenstahl haben Schlacke. Sie geht nur durch Trennen ab.",
                    "Von Werkzeug und Waffen entsteht am Amboss und in der Gussform nur der Kopf. Im Raster setzt du ihn auf einen Stock. Zange und Meißel sind gleich fertig.",
                    "Jeder Schlag auf einen Würfel kostet den Hammer 1 Haltbarkeit, auch wenn sich nichts bewegt. Schlägst du das letzte Metall weg, ist das Stück verloren."),
                LexiconPart.Table(
                    "Modus|Wirkung",
                    "Schwerer Schlag|das Metall rund um den getroffenen Würfel sinkt in Lücken daneben oder spritzt auseinander. In der untersten Schicht bewirkt er nichts",
                    "Stauchen hoch, rechts, runter, links|schiebt den getroffenen Würfel, vom Blick aus gesehen, in diese Richtung",
                    "Trennen|schlägt den getroffenen Würfel weg, bei Schlacke auch die Schlacke rundherum (3 × 3)",
                    "Von selbst|linke Taste gedrückt halten, jeder Schlag trifft die richtige Stelle"),
                LexiconPart.Text("Stauchen geht nur, wenn auf dem Würfel nichts liegt. Über der untersten Schicht rutscht er auf gleicher Höhe weiter, wenn darunter etwas liegt, klettert auf den Nachbarn, wenn hinter ihm frei ist, oder fällt ein oder zwei Felder weiter hinunter. In der untersten Schicht kann er nur auf einen Nachbarn hinauf, und nur, wenn hinter ihm nichts liegt."),
                LexiconPart.Text("Von selbst geht es ruhig voran, langsamer als im Hammerwerk. Glühende Barren aus dem Gepäck legt der Schmied selbst nach, wenn Metall fehlt. Wird das Stück zu kalt, musst du es wie sonst in die Esse bringen. Das Spiel merkt sich die Wahl."),
                LexiconPart.Text($"Schmieden kann man Spitzhacke, Beil, Schaufel, Hacke, Messer, Schwert, Hammer, Sense, Speerklinge, Pfeilspitzen ({Forging.ArrowheadsPerIngot} aus einem Barren), Blech (2 Barren), Kettenringe (ein Bund aus {Forging.IngotsPerChainRings} Barren), Metallplättchen ({Forging.PlateletsPerIngot} Bund aus einem Barren), Meißel, Zange, Kriegswaffen und die Sonderformen Handbeil, Keilhaue, Breitschaufel, Karst, Hackmesser, Langschwert, Vorschlaghammer und Sichel. Aus Luppen entsteht so ein Eisenbarren, aus Blasenstahl ein Stahlbarren. Das Hammerwerk übernimmt Barren aus Luppe und Blasenstahl sowie Blech, Kettenringe und Metallplättchen."),
                LexiconPart.Recipes(BlockIds.Forge, BlockIds.Bellows, BlockIds.Anvil, ItemIds.WoodTongs, ItemIds.BoneTongs),
                LexiconPart.See("guide:blasebalg", "guide:haerten", "guide:tiegel", "guide:oefen", "guide:maschinen", "guide:herstellen", "guide:steuerung"),
            ],
            [
                BlockIds.Forge, BlockIds.Bellows, .. Selfcraft.Core.World.Anvils.Kinds.Select(k => k.First), .. tongs,
                Items.Metals.Ingot(Metal.Iron), Items.Metals.Ingot(Metal.Steel),
            ]);

        yield return HardeningGuide(); // Guides.Hardening.cs

        // ---------------- Rennofen, Zementationsofen, Koksofen ----------------
        yield return new LexiconPage("guide:oefen", Metals, "Rennofen, Zementationsofen und Koksofen",
            [
                LexiconPart.Text("Drei gemauerte Öfen: Der Rennofen macht aus Eisenerz Luppen, der Zementationsofen aus Eisen Blasenstahl, der Koksofen aus Kohle Koks. Alle zündet man mit Feuerbohrer oder brennender Fackel an (rechte Maustaste halten)."),
                LexiconPart.Heading("Feuerziegel und Mörtel"),
                LexiconPart.List(
                    "Feuerstein auf der Feuerstelle über Kohle brennen (ab 1000 °C, Holz ist zu kalt), den gebrannten Feuerstein in der Handmühle zu Feuersteinmehl mahlen.",
                    "8 Tonklumpen und 1 Feuersteinmehl ergeben 8 Feuerton. Daraus auf dem Boden Feuerziegel formen (4 je Form) und in der Brenngrube brennen.",
                    $"Kalkstein, Kreide oder Marmor in der Handmühle zu Kalk mahlen ({Mechanics.LimePerBlock} je Block), 2 Kalk über Torf oder Kohle (ab 825 °C) zu 1 Branntkalk brennen.",
                    "Ins Fass mit Wasser 1 Branntkalk je Liter legen: Löschkalk. Dann 1 Sand je Liter Löschkalk dazu: 4 Mörtel."),
                LexiconPart.Recipes(ItemIds.FireClay, ItemIds.FireBrick, ItemIds.Mortar, BlockIds.BrickWall, BlockIds.FireBrickWall),

                LexiconPart.Heading("Rennofen: Eisen"),
                LexiconPart.List(
                    "Den Rennofen hinstellen und genau einen Rennofen-Kamin direkt oben auf ihn setzen. Ohne Kamin zieht er nicht.",
                    $"Rechtsklick legt hinein, was du in der Hand hast: Eisenerzbrocken, die Sorten auch gemischt, und Brennstoff: Holzkohle, Koks, Steinkohle oder Anthrazit (Braunkohle ist nicht heiß genug). Mit Strg sind es {HandFed.Many} auf einmal.",
                    "Mit Feuerbohrer oder Fackel anzünden.",
                    $"Je Luppe {Smithing.OrePerBloom} Eisenerzbrocken und 1 Stück Brennstoff, höchstens {Smithing.MaxBlooms} Luppen je Brand. Mehr als {HearthView.FullOre} Brocken und {HearthView.FullCoal} Stück Brennstoff nimmt er nicht.",
                    $"Ein Brand dauert {Smithing.BloomHours:0} Spielstunden. Erz und Brennstoff werden beim Anzünden genommen, nachlegen geht nicht. Wie lange es noch dauert, steht da, wenn du ihn anschaust.",
                    $"Statt Erz nimmt er auch Quarz einer Sorte: Je {Content.GlazeIds.QuartzPerMelt} Quarz und 1 Stück Brennstoff werden {Content.GlazeIds.GlassPerMelt} Blöcke Glas.",
                    $"Amethyst gibt so violettes Glas ({Content.GlazeIds.QuartzPerMelt} Stück je Brennstück), Olivin grünes ({Content.GlazeIds.OlivinePerMelt} Stück).",
                    "Die leere Hand nimmt zuerst die Luppen, dann übriges Erz und Kohle. Die Luppen sind heiß: mit Zange nehmen, in der Esse erhitzen und am Bronze- oder Eisenamboss (oder im Hammerwerk) zum Eisenbarren schmieden."),
                LexiconPart.Recipes(BlockIds.Bloomery, BlockIds.BloomeryChimney),

                LexiconPart.Heading("Zementationsofen: Stahl"),
                LexiconPart.Text("Eine gemauerte Kammer, in der zwei Steinsärge auf Rosten stehen; unter jeder Sarghälfte brennt ein Kohlehaufen. So baut man ihn, "
                    + "Schicht für Schicht, jede Schicht Reihe für Reihe von hinten zur Tür: M Feuerziegelmauer, R Feuerziegelrost, S Steinsarg, D Deckel, T Eisentür, "
                    + "o frei (Luft), – beliebig."),
                LexiconPart.Table("Schicht|Reihen",
                    "unter den Särgen|–MMM– / MRRRM / MRRRM / MMMMM / –MMM–",
                    "Särge|–MMM– / MoSoM / MoSoM / MoooM / –MTM–",
                    "Deckel|–MMM– / MoDoM / MoDoM / MoooM / –MTM–",
                    "Decke|––M–– / –M–M– / –MoM– / –M–M– / ––M––",
                    "Schornstein (zweimal)|––––– / ––M–– / –MoM– / ––M–– / –––––"),
                LexiconPart.List(
                    $"Das sind {CoffinFurnace.WallCount} Feuerziegelmauern, 6 Roste, 2 Särge, 2 Deckel und eine Eisentür. Gewöhnliche Ziegel halten die Hitze nicht aus.",
                    "Steinsarg: 3 Blöcke Andesit, Granit, Basalt oder Peridotit, mit Hammer und Meißel. Deckel: 1 solcher Block und 1 Kalk. Roste: 6 Feuerziegel und 1 Mörtel geben 3.",
                    $"Füllen: Rechtsklick auf einen Sarg öffnet beide. Holzkohle oder Koks zum Einpacken und bis zu {Smithing.CementCharge} Eisenbarren hineinlegen, dann beide Deckel auflegen.",
                    "Zum Einpacken je 2 Barren 5 Holzkohle oder Koks (aufgerundet), verbraucht wird davon nur je 4 Barren 1 Stück.",
                    "Kohle: zwei Blöcke unter jeder Sarghälfte, also unter dem Rost, eine Grube graben und Holzkohle, Steinkohle, Koks oder Anthrazit als Haufen hineinlegen (Umschalt + Rechtsklick).",
                    "Anzünden: Feuerbohrer oder Fackel an jeden der beiden Haufen halten, und die Tür schließen.",
                    $"Ab {Smithing.CementMinTemperature:0} °C zieht das Eisen {Smithing.CementHours:0} Spielstunden lang Kohlenstoff. Ein voller Haufen reicht rund einen Tag, dann nachlegen und wieder anzünden; die Deckel bleiben drauf.",
                    "Geht das Feuer aus, bleibt der Fortschritt. Ändert man die Zahl der Barren, beginnt es von vorn. Ganz aus Schamottemauern hält die Kohle 10, 20 oder 30 % länger.",
                    "Heraus kommt Blasenstahl: die Deckel abbauen und den Sarg öffnen. Am Eisenamboss oder im Hammerwerk ausschmieden: Stahlbarren."),
                LexiconPart.Recipes(Content.OreIds.StoneCoffin, Content.OreIds.StoneCoffinLid, Content.OreIds.FireGrating),

                LexiconPart.Heading("Koksofen: Koks"),
                LexiconPart.List(
                    "Bau: ein Würfel aus 3 × 3 × 3 Feuerziegelmauern mit leerer Mitte. In der Mitte einer Seite, auf halber Höhe, sitzt statt einer Mauer die Koksofentür (25 Mauern und 1 Tür).",
                    "Steinkohle oder Braunkohle in die Tür legen (Rechtsklick; Anthrazit gibt keinen Koks), dann die Tür mit Feuerbohrer oder Fackel anzünden.",
                    $"Je {Smithing.CokeCoalPerBatch} Steinkohle werden {Smithing.CokePerBatch(ItemIds.Coal)} Koks, je {Smithing.CokeCoalPerBatch} Braunkohle {Smithing.CokePerBatch(ItemIds.Lignite)}. Ein Brand dauert {Smithing.CokeHours:0} Spielstunden.",
                    $"Der Ofen brennt danach von allein weiter, solange noch {Smithing.CokeCoalPerBatch} Kohle darin liegen und der Koks Platz hat. Sonst geht er aus; weniger bleibt liegen.",
                    "Nachlegen kann man jederzeit, auch mit Greifer oder Trichter: Die neue Kohle kommt mit dem nächsten Brand dran. Was man herausnimmt, fehlt dem laufenden Brand.",
                    "Koks brennt heißer als Holzkohle und ist der Brennstoff für den Hochofen. Wer Anthrazit findet, kommt dort auch ohne Koks aus."),
                LexiconPart.Recipes(BlockIds.CokeOvenDoor),
                LexiconPart.See("guide:amboss", "guide:hochofen", "guide:brenngrube", "guide:erze", "guide:maschinen"),
            ],
            [
                BlockIds.Bloomery, BlockIds.BloomeryChimney, ItemIds.Bloom, Content.OreIds.StoneCoffin, Content.OreIds.StoneCoffinLid, Content.OreIds.FireGrating,
                ItemIds.BlisterSteel, BlockIds.CokeOvenDoor, ItemIds.Coke,
            ]);

        // ---------------- Hochofen und Frischherd ----------------
        double blastShare = (Mechanics.BlastWorkTemperature - Heat.FuelTemperature(ItemIds.Coke)) / Mechanics.BlowerHeat;

        yield return new LexiconPage("guide:hochofen", Metals, "Hochofen und Frischherd",
            [
                LexiconPart.Text("Der Hochofen schmilzt Eisenerz zu Roheisen (für Gusseisen und zum Frischen) und Schlacke. Der Frischherd macht aus Roheisen Schmiedeeisen oder Stahl. Beide brauchen ein Gebläse, das an ein Kraftnetz angeschlossen ist."),
                LexiconPart.Heading("Gebläse"),
                LexiconPart.List(
                    "Das Gebläse steht neben dem Herd, auf gleicher Höhe, mit der Düse zum Herd. Die Kraft kommt nur über die Rückseite, also vom Herd weg.",
                    "Am einfachsten setzt man zuerst die Achse außen an die Stelle dahinter und dann das Gebläse: Beim Setzen dreht es seine Rückseite selbst zur Achse.",
                    $"Es braucht {Mechanics.Demand(BlockIds.BlastFurnace)} Kraft. Nur wenn der Herd brennt und Erz (oder Roheisen) da ist, zieht es Kraft."),
                LexiconPart.Heading("Hochofen bauen"),
                LexiconPart.List(
                    "Unten in der Mitte: der Hochofen-Herd.",
                    "Ringsum auf gleicher Höhe (8 Felder): an einer Seite der Abstich, an einer anderen das Gebläse, die übrigen 6 Felder Feuerziegelmauern.",
                    "Darüber zwei Lagen Schacht: je 8 Feuerziegelmauern um ein leeres Feld in der Mitte.",
                    "Zusammen 22 Feuerziegelmauern. Abstich und Gebläse stehen an einer Seite, nicht an einer Ecke."),
                LexiconPart.Heading("Hochofen bedienen"),
                LexiconPart.List(
                    "Rechtsklick auf den Abstich öffnet den Herd: Koks oder Anthrazit, Eisenerzbrocken (die Sorten auch gemischt) und Zuschlag (Kalkstein, Kreide, Marmor, Kalk oder Branntkalk) hineinlegen.",
                    "Anzünden: Feuerbohrer oder Fackel an den Abstich halten.",
                    $"Koks allein bringt {Degrees(Heat.FuelTemperature(ItemIds.Coke))}, das Gebläse bis {Mechanics.BlowerHeat:0} °C dazu. Geschmolzen wird ab {Degrees(Mechanics.BlastWorkTemperature)}, also braucht das Gebläse mindestens {blastShare * 100:0} % seiner Kraft.",
                    $"Je {Mechanics.OrePerBlastIngot} Erzbrocken ein Roheisen und eine Schlacke, bei voller Kraft in {Mechanics.BlastSeconds:0} Sekunden. Ein Zuschlag reicht für {Mechanics.OrePerFlux} Roheisen.",
                    $"Koks verbrennt nach und nach, etwa {FireRules.FuelSeconds(ItemIds.Coke):0} Sekunden je Stück, Anthrazit {FireRules.FuelSeconds(ItemIds.Anthracite):0}. Geht der Brennstoff aus, muss man neu anzünden.",
                    "Stimmt am Bauwerk etwas nicht, sagt das Fenster, was fehlt."),
                LexiconPart.Heading("Schlacke verwenden"),
                LexiconPart.List(
                    $"Das Feld „Schlacke“ fasst {ItemRegistry.MaxStack(ItemIds.Slag)} Stück. Ist es voll, arbeitet der Hochofen weiter; die überzählige Schlacke läuft ab und ist weg.",
                    $"In der Mühle wird Schlacke zu Thomasmehl, einem Dünger: Phosphor +{Nutrients.Effect(ItemIds.ThomasMeal)![0].Amount:0} für den Acker.",
                    $"{WorksItems.SlagPerCast} Schlacke und ein Mörtel geben {WorksItems.BricksPerCast} Schlackenstein, einen dunklen, leicht glasigen Mauerstein für Hallen und Schornsteine."),
                LexiconPart.Recipes(BlockIds.SlagBrick),
                LexiconPart.Show(BlockIds.SlagBrick),
                LexiconPart.Heading("Frischherd"),
                LexiconPart.List(
                    "Der Frischherd braucht nur ein Gebläse daneben, die Düse zum Herd.",
                    "Holzkohle, Koks oder Anthrazit und Roheisen hineinlegen, im Fenster das Ziel wählen und anzünden.",
                    $"Er arbeitet ab {Degrees(Mechanics.FineryWorkTemperature)}, mit Gebläse: Holzkohle allein bringt {Degrees(Heat.FuelTemperature(ItemIds.Charcoal))}, Koks {Degrees(Heat.FuelTemperature(ItemIds.Coke))}."),
                LexiconPart.Table(
                    "Ziel|je Roheisen bei voller Kraft|ergibt",
                    $"Schmiedeeisen (Vorgabe)|{Mechanics.FineryIronSeconds:0} s|Eisenluppe: am Amboss oder im Hammerwerk zum Eisenbarren",
                    $"Stahl|{Mechanics.FinerySteelSeconds:0} s|Blasenstahl: am Eisenamboss oder im Hammerwerk zum Stahlbarren"),
                LexiconPart.Text("Wer das Ziel während des Frischens ändert, beginnt das angefangene Stück neu."),
                LexiconPart.Recipes(BlockIds.BlastHearth, BlockIds.TapHole, BlockIds.BlastFurnace, BlockIds.FineryForge),
                LexiconPart.See("guide:oefen", "guide:tiegel", "guide:raeder", "guide:maschinen", "guide:amboss", "guide:ackerbau"),
            ],
            [BlockIds.BlastHearth, BlockIds.BlastFurnace, BlockIds.TapHole, BlockIds.FineryForge, ItemIds.PigIron, ItemIds.Slag, ItemIds.ThomasMeal, BlockIds.SlagBrick]);
    }
}
