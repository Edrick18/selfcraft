using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>Wie ein Haufen aufgeschichtet ist (<c>Models.EmitGoods</c>).</summary>
public enum PileShape : byte
{
    None,

    /// <summary>Barren und Ziegel: acht je Lage, die nächste Lage quer darüber.</summary>
    Bars,

    /// <summary>Bretter: vier lange je Lage, die nächste Lage quer darüber.</summary>
    Boards,

    /// <summary>Stangen, Stöcke und Halme: acht dünne nebeneinander, die nächste Lage quer darüber.</summary>
    Poles,

    /// <summary>Dicke Rohre: vier nebeneinander.</summary>
    Pipes,

    /// <summary>Flaches übereinander: Leder, Tuch, Blech, Glas.</summary>
    Sheets,

    /// <summary>Stränge und Rollen: vier je Lage.</summary>
    Coils,

    /// <summary>Kleine Platten: zwei Reihen zu vier, dachziegelartig.</summary>
    Tiles,

    /// <summary>Kohle: vier große Brocken je Lage.</summary>
    Coals,

    /// <summary>Brocken, Steine und Kleinteile: durcheinander geschüttet.</summary>
    Lumps,

    /// <summary>Mehl, Körner und Pulver: ein Kegel.</summary>
    Grit,

    /// <summary>Kettenringe, Schrauben, Federn: ein Kegel, auf dem die obersten Stücke einzeln liegen.</summary>
    Trinkets,
}

/// <summary>
/// Eine Zeile der Tabelle „Stoff → Haufen“: wie er aussieht, wie viele Stück er fasst und wie viele ein Klick legt oder nimmt, einfach und mit Strg.
/// </summary>
public sealed record PileKind(PileShape Shape, int Size, int Click, int Many, params ushort[] Items);

/// <summary>Die Tabelle „Stoff → Haufen“ zu <see cref="GroundPiles"/>.</summary>
public static class GroundHeaps
{
    /// <summary>
    /// Zahlen nach dem Vorbild, wo es eigene Haufen dafür hat; die Größe reicht hier meist für einen ganzen Stapel. Ein neuer Stoff ist eine Zeile
    /// oder ein Name darin.
    /// </summary>
    public static readonly PileKind[] All =
    [
        new(PileShape.Bars, GroundPiles.Bars, 1, 8, [.. System.Enum.GetValues<Metal>().Select(Metals.Ingot).Where(i => i != 0).Distinct(), ItemIds.BlisterSteel, ItemIds.PigIron]),
        new(PileShape.Bars, 64, 1, 8, ItemIds.RawBrick, ItemIds.Brick, ItemIds.RawFireBrick, ItemIds.FireBrick),
        new(PileShape.Bars, 32, 1, 4, ItemIds.PeatPiece),
        new(PileShape.Boards, 48, 1, 4, [.. Trees.AllPlanks.Select((_, wood) => (ushort)(ItemIds.Board0 + wood))]),
        new(PileShape.Tiles, 64, 1, 16, ItemIds.RawRoofTile, ItemIds.RoofTile, ItemIds.WoodShingle, ItemIds.SlatePlate),
        new(PileShape.Poles, 64, 2, 16, ItemIds.Stick, ItemIds.BambooStakes),
        new(PileShape.Poles, 64, 1, 8, ItemIds.Bone),
        new(PileShape.Poles, 64, 4, 16, ItemIds.ReedStalk),
        new(PileShape.Poles, 64, 1, 8, ItemIds.SteelRod, ItemIds.RailProfile, ItemIds.SteelTube, ItemIds.DrillRod),
        new(PileShape.Pipes, 16, 1, 4, ItemIds.BowStave, ItemIds.ShapedStave, ItemIds.SeasonedStave, ItemIds.GreenFlatStave, ItemIds.FlatStave, ItemIds.GreenLongStave, ItemIds.LongStave),
        new(PileShape.Pipes, 16, 1, 4, ItemIds.CastIronPipe),
        new(PileShape.Sheets, 32, 1, 4, [ItemIds.Leather, ItemIds.Linen, .. Dyes.All.Select(ItemIds.LinenOf), ItemIds.Sailcloth, ItemIds.WaxSheet]),
        new(PileShape.Sheets, 32, 1, 4, ItemIds.CopperPlate, ItemIds.BronzePlate, ItemIds.IronPlate, ItemIds.SteelPlate, ItemIds.BrassSheet, ItemIds.StainlessSheet, ItemIds.BoilerPlate, ItemIds.Glass),
        new(PileShape.Sheets, 16, 1, 4, ItemIds.Hide),
        new(PileShape.Sheets, 8, 1, 4, ItemIds.Sail, ItemIds.LargeSail),
        new(PileShape.Pipes, 32, 1, 4, ItemIds.PlantFiber, ItemIds.FlaxFibers),
        new(PileShape.Coils, 32, 1, 4, ItemIds.Cordage, ItemIds.SyntheticFiber, ItemIds.CopperWire, ItemIds.GoldWire),
        new(PileShape.Coils, 16, 1, 4, ItemIds.Beeswax, ItemIds.Tallow, ItemIds.Honeycomb),
        new(PileShape.Coals, GroundPiles.Coals, 1, 4, ItemIds.Charcoal, ItemIds.Coke, ItemIds.Lignite, ItemIds.Coal, ItemIds.Anthracite),
        new(PileShape.Lumps, 64, 2, 16, ItemIds.StoneChunk, ItemIds.Flint, ItemIds.CalcinedFlint),
        new(PileShape.Lumps, 64, 1, 8, ItemIds.CopperNugget, ItemIds.Cassiterite, ItemIds.IronOreChunk, ItemIds.MalachiteChunk, ItemIds.LimoniteChunk, ItemIds.MagnetiteChunk, ItemIds.Sphalerite,
            ItemIds.Bismuthinite, ItemIds.Chromite, ItemIds.Pyrite, ItemIds.Galena, ItemIds.Cerussite, ItemIds.GoldOre, ItemIds.GoldNugget, ItemIds.Quartz, ItemIds.Phosphorite, ItemIds.Sulfur,
            ItemIds.SaltLump, ItemIds.Slag, ItemIds.Ferrochrome, ItemIds.Silicon),
        new(PileShape.Lumps, 64, 1, 8, ItemIds.ClayBall, ItemIds.RedClayBall, ItemIds.FireClay, ItemIds.Manure, ItemIds.Rot),
        new(PileShape.Lumps, 32, 1, 8, ItemIds.IceLump),
        new(PileShape.Lumps, 64, 1, 8, [ItemIds.Gear, ItemIds.CastIronGear, .. ArmorParts.Metals_.Select(ArmorParts.Platelets)]),
        new(PileShape.Trinkets, 64, 1, 8, [ItemIds.Screws, ItemIds.Feather, .. ArmorParts.Metals_.Select(ArmorParts.ChainRings)]),
        new(PileShape.Grit, 64, 1, 8, ItemIds.Flour, ItemIds.BoneMeal, ItemIds.WoodAsh, ItemIds.Potash, ItemIds.Fertilizer, ItemIds.Lime, ItemIds.Quicklime, ItemIds.FlintPowder, ItemIds.ThomasMeal,
            ItemIds.Salt, ItemIds.Saltpeter, ItemIds.GlassBatch, ItemIds.Mortar, ItemIds.Daub, ItemIds.PowderMix, ItemIds.Gunpowder, ItemIds.Propellant),
        new(PileShape.Grit, 32, 1, 8, ItemIds.Snow),
        new(PileShape.Grit, 64, 1, 8, [.. MachiningItems.Swarfs.Select(s => s.Swarf)]),
        new(PileShape.Grit, 64, 1, 8, ItemIds.Wheat, ItemIds.RoastedGrain, ItemIds.Rye, ItemIds.Amaranth, ItemIds.Rice, ItemIds.SoakedGrain, ItemIds.Malt, ItemIds.FlaxGrain, ItemIds.Soybean,
            ItemIds.Sunflower, ItemIds.Peanut),
    ];

    private static readonly PileKind Ores = new(PileShape.Lumps, 64, 1, 8); // Klumpen und Kristallerz: je Erz und Güte ein eigener Gegenstand

    private static readonly Dictionary<ushort, PileKind> ByItem = All.SelectMany(h => h.Items.Select(i => (i, h))).ToDictionary(p => p.i, p => p.h);

    /// <summary>Der Haufen, den dieser Gegenstand bildet; null, wenn er einzeln liegt.</summary>
    public static PileKind? Of(ushort item) =>
        ByItem.TryGetValue(item, out var heap) ? heap : OreLumps.Is(item) || CrystalOres.Is(item) ? Ores : null;
}
