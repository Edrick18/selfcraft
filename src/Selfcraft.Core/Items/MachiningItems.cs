using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Werkzeugmaschinen, 3720–3759
    public const ushort MachiningItemsFrom = ModernItemsFrom + 35 * ModernGroupItems;

    /// <summary>Halbzeug und Bauteile: Stahlstange, Messing als Barren und Blech, Schrauben, das Präzisionsteil (nur Güte 5).</summary>
    public const ushort SteelRod = MachiningItemsFrom, BrassIngot = MachiningItemsFrom + 1, BrassSheet = MachiningItemsFrom + 2, Screws = MachiningItemsFrom + 3,
        PrecisionPart = MachiningItemsFrom + 4;

    /// <summary>Späne je Metall, alle wieder einschmelzbar.</summary>
    public const ushort SwarfCopper = MachiningItemsFrom + 5, SwarfBronze = MachiningItemsFrom + 6, SwarfBrass = MachiningItemsFrom + 7, SwarfCastIron = MachiningItemsFrom + 8,
        SwarfIron = MachiningItemsFrom + 9, SwarfSteel = MachiningItemsFrom + 10, SwarfStainless = MachiningItemsFrom + 11;
}

/// <summary>
/// Werkzeugmaschinen (<see cref="Machining"/>): Gegenstände (3720–3759), was die Maschinen von Haus aus können (Bearbeitungsrezepte 1–99), Rezepte der
/// Werkbank (3200–3249) und Kurztexte. Alle Zahlen sind vorläufig (Claude).
/// </summary>
public static class MachiningItems
{
    /// <summary>Alle Gegenstände der Gruppe, die keine Blöcke sind. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids =
    [
        ItemIds.SteelRod, ItemIds.BrassIngot, ItemIds.BrassSheet, ItemIds.Screws, ItemIds.PrecisionPart, ItemIds.SwarfCopper, ItemIds.SwarfBronze, ItemIds.SwarfBrass,
        ItemIds.SwarfCastIron, ItemIds.SwarfIron, ItemIds.SwarfSteel, ItemIds.SwarfStainless,
    ];

    /// <summary>Alle Späne mit dem, was aus ihnen wieder wird.</summary>
    public static readonly (ushort Swarf, ushort Ingot)[] Swarfs =
    [
        (ItemIds.SwarfCopper, Metals.Ingot(Metal.Copper)), (ItemIds.SwarfBronze, Metals.Ingot(Metal.Bronze)), (ItemIds.SwarfBrass, ItemIds.BrassIngot),
        (ItemIds.SwarfCastIron, ItemIds.PigIron), (ItemIds.SwarfIron, Metals.Ingot(Metal.Iron)), (ItemIds.SwarfSteel, Metals.Ingot(Metal.Steel)),
        (ItemIds.SwarfStainless, ItemIds.StainlessIngot),
    ];

    /// <summary>So viele Späne geben wieder einen Barren.</summary>
    public const int SwarfPerIngot = Casting.UnitsPerIngot / Casting.UnitsPerNugget;

    public static bool IsSwarf(ushort id) => id >= ItemIds.SwarfCopper && id <= ItemIds.SwarfStainless;

    public static IEnumerable<ItemDef> Defs()
    {
        static ItemDef Def(ushort id, string key, string name) => new(id, key, name, Modern.IconTile(id));
        yield return Def(ItemIds.SteelRod, "steel_rod", "Stahlstange");
        yield return Def(ItemIds.BrassIngot, "brass_ingot", "Messingbarren");
        yield return Def(ItemIds.BrassSheet, "brass_sheet", "Messingblech");
        yield return Def(ItemIds.Screws, "screws", "Schrauben");
        yield return Def(ItemIds.PrecisionPart, "precision_part", "Präzisionsteil");
        yield return Def(ItemIds.SwarfCopper, "copper_swarf", "Kupferspäne");
        yield return Def(ItemIds.SwarfBronze, "bronze_swarf", "Bronzespäne");
        yield return Def(ItemIds.SwarfBrass, "brass_swarf", "Messingspäne");
        yield return Def(ItemIds.SwarfCastIron, "cast_iron_swarf", "Gusseisenspäne");
        yield return Def(ItemIds.SwarfIron, "iron_swarf", "Eisenspäne");
        yield return Def(ItemIds.SwarfSteel, "steel_swarf", "Stahlspäne");
        yield return Def(ItemIds.SwarfStainless, "stainless_swarf", "Edelstahlspäne");
    }

    // ---------------- Schmelzen ----------------

    /// <summary>Was ein Stück im Tiegel hergibt: Messing, und die Späne der Metalle, die dort schmelzen. Eisen und Stahl wollen Elektroofen oder Amboss.</summary>
    public static int MeltUnits(ushort id, out Metal metal)
    {
        metal = id switch { ItemIds.SwarfCopper => Metal.Copper, ItemIds.SwarfBronze => Metal.Bronze, ItemIds.SwarfCastIron => Metal.CastIron, _ => Metal.Brass };
        return id switch
        {
            ItemIds.BrassIngot => Casting.UnitsPerIngot,
            ItemIds.SwarfCopper or ItemIds.SwarfBronze or ItemIds.SwarfBrass or ItemIds.SwarfCastIron => Casting.UnitsPerNugget,
            _ => 0,
        };
    }

    /// <summary>Elektroofen: Späne aus Eisen, Stahl und Edelstahl, die für den Tiegel zu heiß schmelzen; Teil von <see cref="Mechanics.Recipes"/>.</summary>
    public static IEnumerable<MachineRecipe> MachineRecipes() =>
        new[] { ItemIds.SwarfIron, ItemIds.SwarfSteel, ItemIds.SwarfStainless }.Select(s =>
            new MachineRecipe(ContainerKind.ElectricFurnace, s, Swarfs.First(x => x.Swarf == s).Ingot, 1, 15, SwarfPerIngot));

    // ---------------- Werkbank ----------------

    /// <summary>
    /// Die Maschinen bauen aufeinander auf: Die Drehbank entsteht aus dem, was Amboss, Guss und Walzwerk hergeben, die Fräsmaschine braucht schon Stangen und
    /// Schrauben, das Fertigungszentrum dazu Steuerplatinen. Dahinter genauere Wege zu Motor, Dampfmaschine und Fertiger (die alten bleiben) und das Bündeln
    /// von Eisen- und Stahlspänen, die am Amboss wieder zu Barren werden.
    /// </summary>
    public static IEnumerable<Recipe> Recipes()
    {
        static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
            new(id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

        ushort iron = Metals.Ingot(Metal.Iron), steel = Metals.Ingot(Metal.Steel), plate = ItemIds.IronPlate, steelPlate = ItemIds.SteelPlate, gear = ItemIds.CastIronGear;
        yield return R(3200, BlockIds.Lathe, 1, "###/###/###", (gear, 3), (steel, 2), (ItemIds.Leather, 1), (iron, 3), (BlockIds.Axle, 1), (iron, 3), (plate, 2), (iron, 2), (plate, 2));
        yield return R(3201, BlockIds.CasePress, 1, "###/###/###", (gear, 3), (plate, 2), (gear, 1), (iron, 3), (steel, 4), (iron, 3), (ItemIds.Brick, 4), (BlockIds.Axle, 1), (ItemIds.Brick, 4));
        yield return R(3202, BlockIds.MillingMachine, 1, "###/###/###", (steelPlate, 2), (BlockIds.ElectricMotor, 1), (steelPlate, 2), (ItemIds.Screws, 8), (ItemIds.SteelRod, 4),
            (ItemIds.Screws, 8), (iron, 4), (gear, 3), (iron, 4));
        yield return R(3203, BlockIds.MachiningCenter, 1, "###/###/###", (steelPlate, 4), (ItemIds.Glass, 2), (steelPlate, 4), (ItemIds.ControlBoard, 2), (BlockIds.ElectricMotor, 2),
            (ItemIds.SteelRod, 8), (ItemIds.Screws, 16), (steel, 6), (ItemIds.Screws, 16));
        yield return R(3204, BlockIds.ElectricMotor, 2, "###/##", (ItemIds.Coil, 3), (ItemIds.SteelRod, 1), (ItemIds.Screws, 4), (plate, 3), (gear, 1));
        yield return R(3205, BlockIds.SteamEngine, 1, "###/##", (ItemIds.BoilerPlate, 1), (ItemIds.SteelTube, 1), (ItemIds.Screws, 4), (ItemIds.Brick, 2), (ItemIds.SteelRod, 1));
        yield return R(3206, Cells.Crafter, 1, "##/##", (steelPlate, 2), (ItemIds.ControlBoard, 1), (BlockIds.ElectricMotor, 1), (ItemIds.PrecisionPart, 1));
        yield return R(3207, ItemIds.Bloom, 1, "#", (ItemIds.SwarfIron, SwarfPerIngot));
        yield return R(3208, ItemIds.BlisterSteel, 1, "#", (ItemIds.SwarfSteel, SwarfPerIngot));
    }

    // ---------------- Nachschlagen ----------------

    /// <summary>Messing im Tiegel und je Bearbeitungsrezept ein Eintrag bei der einfachsten Maschine, die es kann.</summary>
    public static IEnumerable<ProcessRecipe> Processes()
    {
        ushort mold = Metals.Mold(MoldShape.Ingot);
        foreach (var (part, count) in new[] { (ItemIds.CopperNugget, Casting.BrassCopper), (ItemIds.Sphalerite, Casting.BrassZinc) })
            yield return new ProcessRecipe(ContainerKind.Casting, part, ItemIds.BrassIngot, count, 1, mold, BrassNote);
        foreach (var (swarf, ingot) in Swarfs)
            if (MeltUnits(swarf, out _) > 0)
                yield return new ProcessRecipe(ContainerKind.Casting, swarf, ingot, SwarfPerIngot, 1, mold, $"{SwarfPerIngot} Späne im Tiegel geben wieder einen Barren.");
        foreach (var job in Machining.All)
        {
            var tools = Machining.Tools.Where(t => Machining.Can(t.Tool, job)).ToArray();
            var first = tools[0];
            string note = $"Programm „{job.Name}“, {first.Name}: {Machining.Seconds(first.Tool, job):0.#} s je Stück bei voller Leistung{Left(first.Tool)}.";
            foreach (var better in tools.Skip(1))
                note += $" {better.Name}: {Machining.Seconds(better.Tool, job):0.#} s{Left(better.Tool)}.";
            string Left(MachineTool t) => Machining.Rest(t, job) is > 0 and var rest ? $", {rest / job.BlankCount} % vom Rohling bleiben übrig" : "";
            if (job.Parts.Length > 1) note += $" Dazu {string.Join(" und ", job.Parts.Skip(1).Select(p => MachineTools.Amount(p.Count, p.Item)))}.";
            yield return new ProcessRecipe(MachineTools.KindOf(first.Tool), job.Blank, job.Output, job.BlankCount, job.Count, Note: note,
                Extra: job.Parts.Length > 0 ? job.Parts[0].Item : (ushort)0, ExtraCount: job.Parts.Length > 0 ? job.Parts[0].Count : 0);
        }
    }

    /// <summary>Messing in Zahlen, für Lexikon und Rezeptanzeige.</summary>
    public static string BrassNote =>
        $"Messing: {Casting.BrassCopper} Kupferbrocken und {Casting.BrassZinc} Zinkblende zusammen in den Tiegel ({Metals.BrassZincMin * 100:0} bis {Metals.BrassZincMax * 100:0} % Zink), "
        + "ohne Zinn und Wismut. Mit dem heißen Tiegel in die Gussform (Barren) gießen.";

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id)
    {
        if (MachineTools.ToolOf(id) is { } tool)
        {
            var info = Machining.Info(tool);
            string size = (MachineTools.Wide(tool), MachineTools.High(tool)) switch { (2, 1) => "zwei Blöcke breit", (1, 2) => "zwei Blöcke hoch", _ => "zwei Blöcke breit und hoch" };
            string drive = MachineTools.IsElectric(tool) ? $"braucht bei der Arbeit {MachineTools.Watts(tool, true):0} W" : $"braucht {MachineTools.Demand(id)} Kraft über eine Welle";
            return tool switch
            {
                MachineTool.Lathe => "Spannt eine Stange ein und dreht sie schlank: Stangen, Schrauben, Achsen, Rohre",
                MachineTool.CasePress => "Zieht Blech mit jedem Hub tiefer, zu Bechern und Hülsen",
                MachineTool.MillingMachine => "Fräst einen Block Schicht um Schicht zu Zahnrädern, Getrieben und Werkzeugköpfen",
                _ => "Dreht und fräst im geschlossenen Gehäuse, schneller und sparsamer als jede andere Maschine, und nur es macht Präzisionsteile",
            } + $". Güte {(int)info.Grade}, {size}, {drive}";
        }
        return id switch
        {
            ItemIds.SteelRod => $"Walzwerk, Programm „{Rolling.Name(RollProgram.Rod)}“: {Rolling.RodsPerIngot} aus einem Stahlbarren; an der Drehbank {Machining.Job(1)!.Count}. Rohling für Schrauben und Präzisionsteile",
            ItemIds.BrassIngot => $"{BrassNote} Für den Amboss ist es zu brüchig, es kommt glühend ins Walzwerk",
            ItemIds.BrassSheet => $"Aus dem Walzwerk, Programm „{Rolling.Name(RollProgram.Sheet)}“: eines aus einem Messingbarren. Weich genug für die Hülsenpresse",
            ItemIds.Screws => "An der Drehbank aus einer Stahlstange. Halten Maschinen zusammen",
            ItemIds.PrecisionPart => "Auf ein Haar genau, nur das Fertigungszentrum macht es: aus einer Stahlstange und Messingblech",
            ItemIds.SwarfIron or ItemIds.SwarfSteel =>
                $"Abfall der Werkzeugmaschinen. {SwarfPerIngot} Stück geben im Elektroofen einen Barren; ohne Strom zu {(id == ItemIds.SwarfIron ? "einer Luppe" : "Blasenstahl")} bündeln und am Amboss ausschmieden",
            ItemIds.SwarfStainless => $"Abfall der Werkzeugmaschinen. {SwarfPerIngot} Stück geben im Elektroofen einen Barren",
            _ when IsSwarf(id) => $"Abfall der Werkzeugmaschinen. {SwarfPerIngot} Stück geben im Tiegel einen Barren",
            _ => "",
        };
    }

    // ---------------- Bearbeiten ----------------

    /// <summary>
    /// Die Programme, die jeder brauchen kann: Halbzeug und Bauteile, dazu vorhandene Teile, die auf der Maschine schneller gehen oder weniger kosten als
    /// auf dem alten Weg (der bleibt). Neue nur mit neuer Nummer anhängen.
    /// </summary>
    public static IEnumerable<MachiningJob> Jobs()
    {
        ushort steel = Metals.Ingot(Metal.Steel), wire = ItemIds.CopperWire;
        // ---- drehen
        yield return new(1, "Stahlstange", MachiningOp.Turn, MachiningGrade.Shaft, 8, steel, ItemIds.SteelRod) { Count = 2, Swarf = 4, Profile = [0.55f] };
        yield return new(2, "Schrauben", MachiningOp.Turn, MachiningGrade.Shaft, 8, ItemIds.SteelRod, ItemIds.Screws)
            { Count = 8, Profile = [0.95f, 0.45f, 0.45f, 0.45f, 0.95f, 0.45f, 0.45f, 0.45f] };
        yield return new(3, "Achsen", MachiningOp.Turn, MachiningGrade.Shaft, 10, Items.Recipes.AnyLog, BlockIds.Axle) { Count = 4, Profile = [0.45f] };
        yield return new(4, "Gusseisenrohr", MachiningOp.Turn, MachiningGrade.Shaft, 12, ItemIds.PigIron, ItemIds.CastIronPipe)
            { Count = 2, Swarf = 4, Profile = [0.85f, 0.6f, 0.6f, 0.6f, 0.6f, 0.85f] };
        // ---- pressen
        yield return new(10, "Wasserrohr", MachiningOp.Press, MachiningGrade.Shaft, 5, ItemIds.CopperPlate, BlockIds.WaterPipe) { Count = 4, Swarf = 1, Profile = [0.4f] };
        yield return new(11, "Glühlampen", MachiningOp.Press, MachiningGrade.Shaft, 6, ItemIds.BrassSheet, ElectricLamps.Kinds[0].First)
            { Count = 4, Parts = [(ItemIds.Quartz, 1), (wire, 1)], Swarf = 1, Profile = [0.35f] };
        yield return new(12, "Spulen", MachiningOp.Press, MachiningGrade.Shaft, 6, ItemIds.IronPlate, ItemIds.Coil) { Count = 2, Parts = [(wire, 6)], Swarf = 1, Profile = [0.5f] };
        // ---- fräsen
        yield return new(20, "Gusseisenzahnrad", MachiningOp.Mill, MachiningGrade.Mill, 14, ItemIds.PigIron, ItemIds.CastIronGear)
            { Count = 2, Swarf = 4, Profile = [0.4f, 0.8f, 0.4f, 0.8f, 0.4f, 0.8f, 0.4f, 0.8f] };
        yield return new(21, "Winkelgetriebe", MachiningOp.Mill, MachiningGrade.Mill, 12, Items.Recipes.AnyLog, BlockIds.AngledGear)
            { Count = 2, Parts = [(ItemIds.Tallow, 1)], Profile = [0.35f, 0.7f, 1, 1, 0.7f, 0.35f] };
        yield return new(22, "Stahlspitzhacke", MachiningOp.Mill, MachiningGrade.Mill, 14, steel, Metals.Tool(Metal.Steel, MetalTool.Pickaxe))
            { Parts = [(ItemIds.Stick, 1)], Swarf = 5, Profile = [0.2f, 0.35f, 0.55f, 0.9f, 0.9f, 0.55f, 0.35f, 0.2f] };
        yield return new(23, "Stahlbeil", MachiningOp.Mill, MachiningGrade.Mill, 14, steel, Metals.Tool(Metal.Steel, MetalTool.Axe))
            { Parts = [(ItemIds.Stick, 1)], Swarf = 5, Profile = [0.9f, 0.9f, 0.7f, 0.55f, 0.4f, 0.25f] };
        // ---- nur im Fertigungszentrum
        yield return new(30, "Präzisionsteil", MachiningOp.Turn | MachiningOp.Mill, MachiningGrade.Center, 16, ItemIds.SteelRod, ItemIds.PrecisionPart)
            { Parts = [(ItemIds.BrassSheet, 1)], Count = 2, Swarf = 2, Profile = [0.5f, 0.85f, 0.35f, 0.85f, 0.6f, 0.3f] };
    }

    /// <summary>Welche Späne von diesem Rohling fallen; 0 für alles, was kein Metall ist.</summary>
    public static ushort SwarfOf(ushort blank) => blank switch
    {
        ItemIds.PigIron => ItemIds.SwarfCastIron,
        ItemIds.SteelRod or ItemIds.SteelTube or ItemIds.BlisterSteel => ItemIds.SwarfSteel,
        ItemIds.BoilerPlate or ItemIds.RailProfile or ItemIds.BarrelBlank or ItemIds.ShortBarrelBlank => ItemIds.SwarfIron,
        ItemIds.StainlessSheet or ItemIds.StainlessIngot => ItemIds.SwarfStainless,
        ItemIds.BrassIngot or ItemIds.BrassSheet => ItemIds.SwarfBrass,
        _ => (Metals.IngotMetal(blank) ?? (ToolMaterials.Of(blank) is (var m, MaterialPart.Plate) ? m : null)) switch
        {
            Metal.Copper => ItemIds.SwarfCopper,
            Metal.Bronze or Metal.BismuthBronze => ItemIds.SwarfBronze,
            Metal.Iron => ItemIds.SwarfIron,
            Metal.Steel => ItemIds.SwarfSteel,
            _ => 0,
        },
    };
}
