using Selfcraft.Core.Content.Chemistry;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Grid = Selfcraft.Core.Items.Recipes;
using T = Selfcraft.Core.Content.LateTiles;

namespace Selfcraft.Core.Content;

/// <summary>Gegenstände, Rezepte und Kurztexte der Gruppe „Zweite Ausführungen“ (<see cref="LateIds"/>). Mengen und Werte vorläufig (Entwurf von Claude).</summary>
public static class LateItems
{
    public static IEnumerable<ItemDef> Defs() =>
    [
        .. ArmorParts.PartDefs(i => LateIds.IsArmor(ArmorParts.IdAt(i))),
        .. LateWeapons.Defs(),
        // Strom: Die Infusion kostet wenig, wirkt langsam und lange und holt Unterkühlte zurück. Moderne: der Autoinjektor geht durch jede Rüstung (docs/Heilmittel-Zahlen.md)
        new(LateIds.Infusion, "infusion", "Infusion", T.Tile(T.Fluid), Heal: new HealInfo(Instant: 3.5f, Over: 7.5f, Seconds: 30, UseSeconds: 2.6f, Warmth: 4, Epoch: Epoch.Electric)),
        new(LateIds.Injector, "auto_injector", "Autoinjektor", T.Tile(T.Injector),
            Heal: new HealInfo(Instant: 4.5f, Over: 5.5f, Seconds: 14, UseSeconds: 1.5f, Uses: 4, Epoch: Epoch.Modern) { ThroughArmor = true }),
        new(LateIds.RubberBoat, "rubber_boat", "Schlauchboot", T.Tile(T.Hypalon)),
        new(LateIds.Hovercraft, "keel_hovercraft", "Rahmen (Luftkissenboot)", T.Tile(T.Titan)),
        new(LateIds.TitanWhite, "titanium_white", "Titanweiß", T.Tile(T.White)),
        new(LateIds.TitanSponge, "titanium_sponge", "Titanschwamm", T.Tile(T.Sponge)),
        new(LateIds.TitanSheet, "titanium_sheet", "Titanblech", T.Tile(T.Titan)),
        new(LateIds.NickelSteel, "nickel_steel_plate", "Nickelstahlblech", T.Tile(T.NickelSteel)),
        .. LateJewels.All.Select((j, i) => new ItemDef((ushort)(LateIds.Jewels + i), j.Key, j.Name, T.Tile(LateJewels.Surface(j.Main)))),
        new(LateIds.DriedJelly, "dried_jelly", "Getrocknete Qualle", T.Tile(T.DriedJelly), new FoodInfo(DriedJellySatiety, FoodGroup.Protein)),
        new(LateIds.Bearing, "bearing_shell", "Lagerschale", T.Tile(T.LeadBronze)),
        new(LateIds.Fitting, "tap_fitting", "Armatur", T.Tile(T.Nickel)),
    ];

    /// <summary>Getrocknet ist von der Qualle nicht viel übrig: wenig mehr als vom Tang.</summary>
    public const float DriedJellySatiety = 60;

    /// <summary>Fast alles an ihr ist Wasser: Sie hängt länger als Tang.</summary>
    public const double JellyDryHours = 24;

    // ---------------- Stapel ----------------

    public static IEnumerable<(int Size, ushort[] Items)> StackRows() =>
    [
        // die Betten stehen mit allen anderen in der Tabelle, die Boote auch
        (1, [.. Enumerable.Range(LateIds.Jewels, LateIds.JewelCount).Select(i => (ushort)i)]),
        (16, [LateIds.Infusion, LateIds.ShroomLantern, LateIds.Cutlery, LateIds.Goblet, LateIds.Candlestick, LateIds.Vase]),
    ];

    public static IEnumerable<ushort> WholeStacks() =>
    [
        LateIds.TitanWhite, LateIds.TitanSponge, LateIds.TitanSheet, LateIds.NickelSteel, LateIds.DriedJelly, LateIds.Bearing, LateIds.Fitting, LateIds.GlowPaint,
    ];

    // ---------------- Rezepte ----------------

    /// <summary>So viele Schüsseln Farbe gibt ein Titanweiß; Knochenmehl, Kalk und Margeriten geben je zwei Stück vier (<see cref="DyeItems.PerPigment"/>).</summary>
    public const int PaintPerWhite = 8;

    /// <summary>So lange löst Schwefelsäure den Ilmenit auf (Spielstunden).</summary>
    public const double WhiteHours = 12;

    /// <summary>Stahlbarren je Nickelbarren, und so viel Ilmenit und Schwamm frisst der Elektroofen je Stück.</summary>
    public const int SteelPerNickel = 3, IlmenitePerSponge = 2, SpongePerSheet = 2;

    private static Recipe R(int id, ushort output, int count, string shape, params (ushort Item, int Count)[] parts) =>
        new(LateIds.FirstRecipe + id, new ItemStack(output, count), [.. parts.Select(p => p.Item)]) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

    private static Recipe R(int id, ushort output, int count, ToolKind tool, string shape, params (ushort Item, int Count)[] parts) =>
        new(LateIds.FirstRecipe + id, new ItemStack(output, count), [.. parts.Select(p => p.Item)], tool) { Shape = shape, Amounts = [.. parts.Select(p => p.Count)] };

    public static IEnumerable<Recipe> Recipes()
    {
        const ToolKind hammer = ToolKind.Hammer;
        ushort nickel = OreIds.NickelIngot, cupro = OreIds.CupronickelIngot, electrum = OreIds.ElectrumIngot, lead = OreIds.MolybdochalkosIngot, rubber = EpochIds.Rubber,
            linen = ItemIds.Linen, glass = ItemIds.Glass, coil = ItemIds.Coil, pack = EpochIds.BatteryPack, chip = ItemIds.ControlBoard,
            motor = BlockIds.ElectricMotor, board = Grid.AnyBoard, leather = ItemIds.Leather, titan = LateIds.TitanSheet, membrane = EpochIds.Membrane;

        // Teile
        yield return R(0, LateIds.Bearing, 4, hammer, "T/#", (lead, 1));
        yield return R(1, LateIds.Fitting, 2, hammer, "T#", (nickel, 1));
        yield return R(2, LateIds.Fitting, 2, hammer, "T#", (cupro, 1));

        // Geschirr und Zierde
        yield return R(5, LateIds.Cutlery, 4, hammer, "T#/#_", (cupro, 1), (ItemIds.StainlessSheet, 1));
        yield return R(6, LateIds.Cutlery, 2, hammer, "T_/##", (cupro, 1), (cupro, 1));
        yield return R(7, LateIds.Goblet, 1, hammer, "T#/_#", (OreIds.Peridot, 1), (electrum, 1));
        yield return R(8, LateIds.Candlestick, 1, hammer, "#T#/_#_", (Candle, 1), (Candle, 1), (lead, 1));
        yield return R(9, LateIds.Vase, 1, hammer, "#T#/_#_", (lead, 1), (lead, 1), (lead, 1));

        // Schmuck
        yield return R(12, LateJewels.Watch, 1, "_#_/###/_#_", (glass, 1), (leather, 1), (Grid.AnyGear, 1), (leather, 1), (nickel, 1));
        yield return R(13, (ushort)(LateIds.Jewels + 1), 1, hammer, "T#/_#", (OreIds.Emerald, 1), (electrum, 1));
        yield return R(14, (ushort)(LateIds.Jewels + 2), 1, hammer, "#T/#_", (nickel, 1), (OreIds.Peridot, 2));
        yield return R(15, (ushort)(LateIds.Jewels + 3), 1, hammer, "_T_/###", (electrum, 1), (OreIds.Emerald, 1), (electrum, 1));

        // Leuchtpilz und Weiß
        yield return R(18, LateIds.ShroomLantern, 2, "#/#/#", (nickel, 1), (BlockIds.GlowShroom, 2), (glass, 1));
        yield return R(19, LateIds.GlowPaint, 4, "##/#_", (BlockIds.GlowShroom, 2), (ItemIds.Resin, 1), (ItemIds.DyeOf(Dye.White), 1));
        yield return R(20, LateIds.GlowPaint, 8, "##/#_", (BlockIds.GlowShroom, 2), (ItemIds.Resin, 1), (LateIds.TitanWhite, 1));
        yield return R(21, ItemIds.DyeOf(Dye.White), PaintPerWhite, "##", (LateIds.TitanWhite, 1), (Grid.AnyClay, 1));

        // Betten und Lager
        yield return R(24, LateIds.MassageBed, 1, "###/###/###", (linen, 4), (rubber, 2), (linen, 4), (coil, 1), (motor, 1), (coil, 1), (board, 4), (LateIds.Bearing, 2), (board, 4));
        yield return R(25, LateIds.Capsule, 1, "###/###/###", (titan, 2), (glass, 4), (titan, 2), (membrane, 2), (linen, 4), (membrane, 2), (LateIds.TitanWhite, 1), (chip, 1), (motor, 1));
        yield return R(26, LateIds.AirMattress, 1, "###/###", (linen, 1), (linen, 2), (linen, 1), (rubber, 2), (rubber, 2), (rubber, 2));
        yield return R(27, LateIds.BivouacTent, 1, "_#_/###/#_#", (membrane, 2), (membrane, 2), (titan, 1), (membrane, 2), (ItemIds.Cordage, 2), (ItemIds.Cordage, 2));

        // Heilmittel
        yield return R(30, LateIds.Infusion, 2, "_#_/###/_#_", (glass, 1), (ItemIds.Salt, 1), (ItemIds.HerbYarrow, 6), (ItemIds.Honeycomb, 1), (rubber, 1));
        yield return R(31, LateIds.Injector, 1, "#/#/#", (ItemIds.SteelTube, 1), (ItemIds.HerbYarrow, 8), (ItemIds.SterileBandage, 4));

        // Waffen
        yield return R(34, LateIds.StunBaton, 1, "_#/##/#_", (LateIds.NickelSteel, 1), (coil, 2), (pack, 1), (rubber, 1));
        yield return R(35, LateIds.Machete, 1, hammer, "_#/T#/#_", (LateIds.NickelSteel, 1), (LateIds.NickelSteel, 1), (rubber, 1));
        yield return R(36, LateIds.FoldingSpade, 1, hammer, "_#/T#/#_", (titan, 2), (LateIds.NickelSteel, 1), (rubber, 1));
        yield return R(37, LateIds.TitanAxe, 1, hammer, "##/T#/#_", (titan, 1), (titan, 1), (EpochIds.Aramid, 1), (rubber, 1));

        // Boote
        yield return R(40, LateIds.RubberBoat, 1, "#_#/###/###", (ItemIds.Paddle, 1), (ItemIds.Paddle, 1), (rubber, 3), (linen, 4), (rubber, 3), (rubber, 2), (board, 4), (rubber, 2));
        yield return R(41, LateIds.Hovercraft, 1, "__#/###", (titan, 1), (titan, 2), (chip, 1), (titan, 2));

        // Rüstung: jede Stelle hat ihre eigene Anordnung, wie bei den anderen späten
        for (int s = 0; s < ArmorParts.BodySpots; s++)
        {
            int n = SpotCost[s];
            string shape = (ArmorSpot)s switch
            {
                ArmorSpot.Helm => "_T/#_/#_", ArmorSpot.Chest => "#T/#_", ArmorSpot.Shoulders => "#_#/_T_", ArmorSpot.UpperArms => "#T#", ArmorSpot.Forearms => "T/#/#",
                ArmorSpot.Thighs => "_T_/#_#", ArmorSpot.Knees => "##/T_", _ => "#_/#_/T_",
            };
            var suit = (ArmorSpot)s switch { ArmorSpot.Helm => (cupro, 2), ArmorSpot.Shoulders => (cupro, 1), _ => (rubber, n) };
            yield return R(50 + s, (ushort)(LateIds.DivingSuit + s), 1, (ArmorSpot)s is ArmorSpot.Helm or ArmorSpot.Shoulders ? hammer : ToolKind.Needle, shape,
                suit, (ArmorSpot)s == ArmorSpot.Helm ? (glass, 2) : (linen, 1));
            yield return R(60 + s, (ushort)(LateIds.TitanArmor + s), 1, hammer, shape, (titan, n), (EpochIds.Aramid, 1));
        }

        // Armaturen für Küche und Bad: statt eines Wasserrohrs, bei der Wanne auch statt der Messingbleche
        ushort sheet = ItemIds.StainlessSheet, ceramic = HouseIds.Ceramic;
        static ushort It(HousePart part, int style = 0) => HouseIds.Make(part, style);
        for (int f = 0; f < HouseIds.Fronts; f++)
            yield return R(80 + f, It(HousePart.Sink, f), 1, "#/#/#", (LateIds.Fitting, 1), (It(HousePart.Base, f), 1), (sheet, 1));
        for (int c = 0; c < HouseIds.Ceramics.Length; c++)
        {
            ushort glaze = HousePack.GlazeOf(c);
            yield return R(100 + c, It(HousePart.Basin, c), 1, "_#_/###", (LateIds.Fitting, 1), (ceramic, 1), (glaze, 1), (ceramic, 1));
            yield return R(110 + c, It(HousePart.Tub, c), 1, "_#_/###/_#_", (LateIds.Fitting, 1), (ceramic, 4), (glaze, 1), (ceramic, 4), (LateIds.Fitting, 1));
        }

        // Lagerschalen: läuft die Welle in Bleibronze, kommt sie mit weniger Eisen und ohne Achse aus
        yield return R(120, motor, 1, "##/##", (coil, 2), (LateIds.Bearing, 2), (ItemIds.IronPlate, 1), (Grid.AnyGear, 1));
        yield return R(121, ItemIds.MineCart, 1, "###/#_#", (ItemIds.IronPlate, 2), (ItemIds.IronPlate, 2), (ItemIds.IronPlate, 2), (LateIds.Bearing, 2), (LateIds.Bearing, 2));
    }

    private static readonly int[] SpotCost = [2, 4, 2, 1, 1, 2, 1, 2];

    private static ushort Candle => Lamps.ByKey("candle").First;

    /// <summary>Titanweiß wie im Sulfatverfahren: Schwefelsäure löst den Ilmenit, das Eisen bleibt in der Lauge.</summary>
    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
        [new(ChemistryItems.AcidLiquid, OreIds.Ilmenite, 2, 0, LateIds.TitanWhite, 2, Hours: WhiteHours)];

    public static IEnumerable<MachineRecipe> MachineRecipes() =>
    [
        new(ContainerKind.ElectricFurnace, ItemIds.SteelPlate, LateIds.NickelSteel, SteelPerNickel, 20, SteelPerNickel, Extra: OreIds.NickelIngot, ExtraCount: 1),
        new(ContainerKind.ElectricFurnace, OreIds.Ilmenite, LateIds.TitanSponge, 1, 24, IlmenitePerSponge, Extra: ItemIds.Coke, ExtraCount: 1),
        new(ContainerKind.ElectricFurnace, LateIds.TitanSponge, LateIds.TitanSheet, 1, 30, SpongePerSheet, Extra: EpochIds.Flux, ExtraCount: 1),
    ];

    // ---------------- Texte ----------------

    /// <summary>Kurztext der Blöcke im Nachschlagewerk.</summary>
    public static string Help(ushort id) => id switch
    {
        LateIds.MassageBed => $"Mit Strom ({LateBlocks.MassageWatts:0} W, solange jemand liegt) rollen die Walzen im Polster. Darauf schläfst du schon ein, wenn du nur etwas müde bist, "
                              + $"und wirst um {(LateBlocks.MassageRest - 1) * 100:0} % schneller munter. Ohne Strom ist es ein gewöhnliches Bett.",
        LateIds.Capsule => $"Schließt sich über dir. Unter der Haube weckt dich kein Monster, und auch in seiner Nähe schläfst du ein. Mit Strom ({LateBlocks.CapsuleWatts:0} W) hält sie "
                           + $"{LateBlocks.CapsuleClimate:0} °C, egal wie kalt oder heiß es draußen ist. Regen und Schnee bleiben draußen.",
        LateIds.AirMattress => "Schnell hingelegt und wieder eingepackt. Sie liegt auch auf stillem Wasser: So schläfst du mitten auf dem See, wo kein Monster hinkommt.",
        LateIds.BivouacTent => "Ein Schlafplatz mit eigenem Dach. Darin bleibst du bei Regen und Schnee trocken und schläfst unter freiem Himmel ein, auch wenn es draußen friert.",
        LateIds.ShroomLantern => "Leuchtpilze unter Glas. Das Licht ist schwach und blau, brennt aber ohne Öl, Strom oder Luft, auch unter Wasser.",
        LateIds.GlowPaint => "Farbe aus Leuchtpilzen: Rechtsklick auf eine Wand, einen Boden oder eine Decke malt einen leuchtenden Fleck. So findest du den Weg aus der Höhle. "
                             + "Ein Schlag kratzt ihn wieder ab.",
        LateIds.Cutlery => "Teller, Messer, Gabel und Löffel aus Kupfernickel. Das Metall sieht aus wie Silber und läuft nicht an.",
        LateIds.Goblet => "Ein Pokal aus Elektrum mit Peridoten am Kelch.",
        LateIds.Candlestick => "Drei Arme mit Kerzen. Rechtsklick zündet sie an und löscht sie wieder.",
        LateIds.Vase => "Aus Bleibronze gegossen und außen graviert.",
        _ => "",
    };

    public static string? Source(ushort id) => id switch
    {
        LateIds.TitanWhite => $"Ilmenit in einem Fass mit Schwefelsäure: je Liter zwei Stück, nach {WhiteHours:0} Stunden",
        LateIds.TitanSponge => $"Aus {IlmenitePerSponge} Ilmenit und einem Koks im Elektroofen. Heraus kommt poröses Metall",
        LateIds.TitanSheet => $"Aus {SpongePerSheet} Titanschwamm und einem Flussmittel im Elektroofen umgeschmolzen und ausgewalzt",
        LateIds.NickelSteel => $"Aus {SteelPerNickel} Stahlblechen und einem Nickelbarren im Elektroofen. Zäher als Stahl",
        LateIds.DriedJelly => $"Qualle auf dem Trockengestell, {JellyDryHours:0} Stunden bei gutem Wetter",
        BlockIds.GlowShroom => "Leuchtet blau an den Wänden und auf dem Boden der Pilzhöhlen; mit der Hand pflücken",
        _ => null,
    };

    public static string? Uses(ushort id) => id switch
    {
        LateIds.TitanWhite => $"Mit Ton angerührt gibt ein Stück {PaintPerWhite} weiße Farben. Auch für Leuchtfarbe und die Hülle der Schlafkapsel",
        LateIds.TitanSheet => "Leicht wie Aluminium und fest wie Stahl: für Titanrüstung, Beil, Klappspaten, Schlafkapsel und Luftkissenboot",
        LateIds.NickelSteel => "Bleibt auch bei Frost zäh: für Machete, Klappspaten und Schlagstock",
        LateIds.Bearing => "Die weiche Bleibronze schmiert sich selbst: für Elektromotor und Lore ohne Achse, Massagebett und Luftkissenboot",
        LateIds.Fitting => "Hahn für Spüle, Waschbecken und Badewanne",
        LateIds.RubberBoat => BoatItems.Help(id),
        LateIds.Hovercraft => BoatItems.Help(id),
        LateJewels.Watch => "In der Hand oder am Handgelenk zeigt sie dir die Uhrzeit, auch wenn die Info-Tafel ausgeschaltet ist",
        _ when LateIds.IsJewel(id) => "Reine Zierde",
        LateIds.Infusion => "Wirkt langsam, aber lange, und wärmt einen Unterkühlten gleich wieder auf",
        LateIds.Injector => "Geht durch jede Rüstung: Auch in voller Platte dauert das Anlegen nicht länger. Verdirbt nie",
        BlockIds.GlowShroom => "Für Pilzleuchten und Leuchtfarbe",
        ItemIds.Jelly => "Auf dem Trockengestell wird sie essbar",
        OreIds.NickelIngot => "Für Akkublöcke, Nickelstahl, Armaturen, Armbanduhr und Peridotkette",
        OreIds.CupronickelIngot => "Für Besteck, Armaturen, den Taucherhelm und die Spule im Induktionsherd",
        OreIds.ElectrumIngot => "Für Pokal, Armreif und Diadem",
        OreIds.MolybdochalkosIngot => "Kupfer mit viel Blei: weich und leicht zu gießen. Für Lagerschalen, Kerzenleuchter und Vasen",
        OreIds.Emerald => "Zum Fassen in Brosche, Armreif und Diadem",
        OreIds.Peridot => "Färbt Glas im Elektroofen zu Schweißglas. Auch für Kette und Pokal",
        OreIds.Ilmenite => "Titanerz: im Fass mit Schwefelsäure zu Titanweiß, im Elektroofen zu Titan",
        _ => null,
    };
}
