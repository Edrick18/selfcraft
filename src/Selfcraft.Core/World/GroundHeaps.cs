using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>Wie ein Haufen aufgeschichtet ist (<c>Models.EmitGoods</c>).</summary>
public enum PileShape : byte
{
    None,

    /// <summary>Barren und Torf: acht je Lage, die nächste Lage quer darüber.</summary>
    Bars,

    /// <summary>Ziegel: sechs je Lage, die nächste Lage quer darüber.</summary>
    Bricks,

    /// <summary>Bretter: vier lange je Lage, die nächste Lage quer darüber.</summary>
    Boards,

    /// <summary>Stangen, Stöcke und Halme: dünne nebeneinander, die nächste Lage quer darüber.</summary>
    Poles,

    /// <summary>Dicke Rohre: vier nebeneinander.</summary>
    Pipes,

    /// <summary>Flaches übereinander: Leder, Tuch, Blech, Glas.</summary>
    Sheets,

    /// <summary>Stränge, Rollen und weiche Stücke: vier oder sechs je Lage.</summary>
    Coils,

    /// <summary>Kleine Platten: zwei Reihen zu vier, dachziegelartig.</summary>
    Tiles,

    /// <summary>Kohle: große Brocken, zwei je Stück.</summary>
    Coals,

    /// <summary>Brocken, Steine und Zahnräder: durcheinander geschüttet.</summary>
    Lumps,

    /// <summary>Erz, Pulver und Kleinteile: Jedes Stück liegt für sich, lose auf dem Boden verstreut.</summary>
    Loose,
}

/// <summary>
/// Eine Zeile der Tabelle „Stoff → Haufen“: wie er aussieht, wie viele Stück er fasst und wie viele ein Klick legt oder nimmt, einfach und mit Strg.
/// </summary>
public sealed record PileKind(PileShape Shape, int Size, int Click, int Many, params ushort[] Items)
{
    /// <summary>So hoch ist der volle Haufen, in Achteln des Blocks. Nur auf einem, der den Block ganz füllt, liegt noch etwas.</summary>
    public int Tall { get; init; } = GroundPiles.Stages;

    /// <summary>So viele Stücke liegen in einer Lage, wo die Form es offen lässt (Stangen, Stränge).</summary>
    public int Row { get; init; } = 4;

    /// <summary>So viele Stück stehen für eines, das man sieht: Bambus legt man zu zweit.</summary>
    public int Each { get; init; } = 1;
}

/// <summary>Die Tabelle „Stoff → Haufen“ zu <see cref="GroundPiles"/>.</summary>
public static class GroundHeaps
{
    /// <summary>
    /// Zahlen aus Vintage Story, Eigenes wie sein nächster Verwandter. Wie viel in ein Feld des Rucksacks passt, ist eine andere Zahl (<see cref="StackSizes"/>). Ein
    /// neuer Stoff ist eine Zeile oder ein Name darin; was in keiner steht, liegt einzeln in seinem Viertel.
    /// </summary>
    public static readonly PileKind[] All =
    [
        new(PileShape.Bars, GroundPiles.Bars, 1, 4, [.. System.Enum.GetValues<Metal>().Select(Metals.Ingot).Where(i => i != 0).Distinct(), ItemIds.BlisterSteel, ItemIds.PigIron]),
        new(PileShape.Bricks, 24, 1, 4, ItemIds.RawBrick, ItemIds.Brick, ItemIds.RawFireBrick, ItemIds.FireBrick,
            Content.OreIds.RawRedBrick, Content.OreIds.CreamBrick, Content.OreIds.GrayBrick, Content.OreIds.BlackBrick, Content.OreIds.ClinkerBrick,
            Content.OreIds.TanBrick, Content.OreIds.OrangeBrick, Content.OreIds.BrownBrick, Content.HouseIds.RawCeramic, Content.HouseIds.Ceramic),
        new(PileShape.Bars, 32, 1, 4, ItemIds.PeatPiece),
        new(PileShape.Boards, 48, 1, 4, [.. Items.Boards.All]),
        new(PileShape.Tiles, 64, 1, 16, [ItemIds.RawRoofTile, ItemIds.RoofTile, ItemIds.WoodShingle, .. Content.DecoRoofIds.All]),
        new(PileShape.Tiles, 64, 4, 16, ItemIds.SlatePlate),
        new(PileShape.Tiles, 64, 1, 16, [.. Content.GlazeIds.RawTiles, .. MoreTiles.Items]) { Row = 2 }, // 7 × 6 groß: je Lage zwei mal zwei
        new(PileShape.Poles, 42, 2, 14, ItemIds.Stick) { Tall = 6, Row = 7 },
        new(PileShape.Poles, 50, 2, 10, ItemIds.BambooStakes) { Row = 5, Each = 2 },
        new(PileShape.Poles, 50, 1, 10, ItemIds.Bone) { Tall = 6, Row = 8 },
        new(PileShape.Poles, 30, 3, 10, ItemIds.ReedStalk) { Tall = 4, Row = 6 },
        new(PileShape.Poles, 32, 1, 8, ItemIds.SteelRod, ItemIds.RailProfile, ItemIds.SteelTube, ItemIds.DrillRod) { Tall = 4, Row = 8 },
        new(PileShape.Poles, 30, 1, 6, ItemIds.PlantFiber, ItemIds.FlaxFibers) { Tall = 5, Row = 6 },
        new(PileShape.Pipes, 16, 1, 4, ItemIds.CastIronPipe),
        new(PileShape.Sheets, 16, 1, 4, [ItemIds.Leather, .. Content.GlazeIds.Leathers]),
        new(PileShape.Sheets, 18, 1, 3, [ItemIds.Linen, .. Dyes.All.Select(ItemIds.LinenOf), ItemIds.MordantLinen, ItemIds.Sailcloth, ItemIds.WaxSheet, Content.GlazeIds.PinkLinen, .. Content.Shades.Extra.Skip(1).Select(Content.DyeingIds.LinenOf), Content.DyeingIds.SilkCloth]),
        new(PileShape.Sheets, 16, 1, 4, ItemIds.CopperPlate, ItemIds.BronzePlate, ItemIds.IronPlate, ItemIds.SteelPlate, ItemIds.BrassSheet, ItemIds.StainlessSheet, ItemIds.BoilerPlate, ItemIds.Glass),
        new(PileShape.Sheets, 8, 1, 4, ItemIds.Sail) { Tall = 7 },
        new(PileShape.Sheets, 5, 1, 4, ItemIds.LargeSail) { Tall = 7 },
        new(PileShape.Coils, 17, 1, 6, ItemIds.Cordage, ItemIds.SyntheticFiber, ItemIds.CopperWire, ItemIds.GoldWire, Content.DyeingIds.SilkThread) { Tall = 7, Row = 6 },
        new(PileShape.Coils, 12, 1, 4, ItemIds.Beeswax) { Tall = 4 },
        new(PileShape.Coils, 24, 1, 6, ItemIds.Tallow) { Tall = 5, Row = 6 },
        new(PileShape.Coils, 8, 1, 4, ItemIds.Honeycomb) { Tall = 3 },
        new(PileShape.Coals, GroundPiles.Coals, 2, 2, ItemIds.Charcoal, ItemIds.Coke, ItemIds.Lignite, ItemIds.Coal, ItemIds.Anthracite),
        new(PileShape.Lumps, 64, 2, 16, ItemIds.StoneChunk, ItemIds.Flint, ItemIds.CalcinedFlint) { Tall = 7 },
        new(PileShape.Lumps, 64, 1, 8, ItemIds.Gear, ItemIds.CastIronGear) { Tall = 7 },
        new(PileShape.Loose, Scattered, 1, 4,
        [
            // Erz und was daraus wird; Klumpen und Kristallerz kommen über Ores dazu
            ItemIds.CopperNugget, ItemIds.Cassiterite, ItemIds.IronOreChunk, ItemIds.MalachiteChunk, ItemIds.LimoniteChunk, ItemIds.MagnetiteChunk, ItemIds.Sphalerite, ItemIds.Bismuthinite,
            ItemIds.Chromite, ItemIds.Pyrite, ItemIds.Galena, ItemIds.Cerussite, ItemIds.GoldOre, ItemIds.GoldNugget, ItemIds.Quartz, ItemIds.Phosphorite, ItemIds.Sulfur, ItemIds.SaltLump,
            ItemIds.Slag, ItemIds.Ferrochrome, ItemIds.Silicon, Content.GlazeIds.RoseQuartz, Content.GlazeIds.SmokyQuartz, Content.GlazeIds.Amethyst,
            // Pulver
            ItemIds.BoneMeal, ItemIds.WoodAsh, ItemIds.Potash, ItemIds.Fertilizer, ItemIds.Lime, ItemIds.Quicklime, ItemIds.FlintPowder, ItemIds.ThomasMeal, ItemIds.Salt, ItemIds.Saltpeter,
            ItemIds.GlassBatch, ItemIds.Mortar, ItemIds.Daub, ItemIds.PowderMix, ItemIds.Gunpowder, ItemIds.Propellant, .. MachiningItems.Swarfs.Select(s => s.Swarf),
            // Weiches und Kleinteile
            ItemIds.ClayBall, ItemIds.RedClayBall, ItemIds.FireClay, ItemIds.Manure, ItemIds.Rot, ItemIds.IceLump, ItemIds.Snow, ItemIds.Resin, ItemIds.Feather, ItemIds.Screws,
            .. Nails.NailMetals.Select(Nails.Of),
        ]),
    ];

    /// <summary>So viele Stück liegen höchstens lose in einem Block.</summary>
    public const int Scattered = 12;

    private static readonly PileKind Ores = new(PileShape.Loose, Scattered, 1, 4); // Klumpen und Kristallerz: je Erz und Güte ein eigener Gegenstand

    /// <summary>
    /// Ein Haufen aus einer alten Welt, wie es ihn heute nicht mehr gibt: Er bleibt geschüttet liegen und lässt sich abtragen, bis das Übrige so liegt wie heute. Dazu kommt
    /// nichts mehr.
    /// </summary>
    internal static readonly PileKind Old = new(PileShape.Lumps, 64, 1, 8);

    /// <summary>Davon gab es früher Haufen; heute liegt je Viertel oder je Block eins.</summary>
    private static readonly HashSet<ushort> Once =
    [
        ItemIds.Flour, ItemIds.Wheat, ItemIds.RoastedGrain, ItemIds.Rye, ItemIds.Amaranth, ItemIds.Rice, ItemIds.SoakedGrain, ItemIds.Malt, ItemIds.FlaxGrain, ItemIds.Soybean, ItemIds.Sunflower,
        ItemIds.Peanut, ItemIds.Hide, .. GroundPiles.Staves,
        .. ArmorParts.AllMetals.Select(ArmorParts.ChainRings), .. ArmorParts.PlateletMetals.Select(ArmorParts.Platelets),
    ];

    private static readonly Dictionary<ushort, PileKind> ByItem = All.SelectMany(h => h.Items.Select(i => (i, h))).ToDictionary(p => p.i, p => p.h);

    /// <summary>Der Haufen, den dieser Gegenstand bildet; null, wenn er einzeln liegt.</summary>
    public static PileKind? Of(ushort item) =>
        ByItem.TryGetValue(item, out var heap) ? heap : OreLumps.Is(item) || CrystalOres.Is(item) ? Ores : null;

    /// <summary>Der Haufen, als der so viele Stück daliegen, auch wenn es mehr sind, als heute zusammenkommen.</summary>
    public static PileKind? Of(ushort item, int count) =>
        Of(item) is { } heap ? heap.Shape == PileShape.Loose && count > heap.Size ? Old : heap : count > 1 && Once.Contains(item) ? Old : null;

    /// <summary>
    /// Wo das <paramref name="n"/>-te lose Stück liegt (Pixel im Block) und wie es gedreht ist. Das nächste kommt nie gleich daneben, so sehen auch drei verstreut aus.
    /// </summary>
    public static (float X, float Z, float Turn) Place(ushort item, int n)
    {
        int cell = Cells[n % Scattered];
        float Off(int salt) => (float)Gen.Hashing.Unit(5131, item, n, salt) - 0.5f;
        return (2.4f + cell % 4 * 3.73f + Off(1) * 1.1f, 2.8f + cell / 4 * 5.2f + Off(2) * 1.6f, Off(3) * 360);
    }

    private static readonly int[] Cells = [5, 10, 0, 7, 9, 2, 4, 11, 1, 8, 3, 6]; // vier mal drei Stellen
}
