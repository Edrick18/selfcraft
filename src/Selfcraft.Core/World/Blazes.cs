using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Feuer (siehe World/Blazes.cs): am Boden, dann an dem Block, den es verbrennt, in den sechs Richtungen von <see cref="Blazes.Sides"/>.</summary>
    public const ushort Blaze = CharringFrom + 9;
}

/// <summary>
/// Übergreifendes Feuer wie in Vintage Story: Eine offene Brenngrube und ein undichter Meiler stecken Brennbares in der Nähe an. Die Flamme
/// steht in einem freien Block neben dem Holz, das sie verbrennt; Gras und Blumen brennen an ihrer eigenen Stelle. Ist die Zeit um, ist der
/// brennende Block weg. Der Ablauf steht in GameServer.Blazes.cs, die Zahlen in <see cref="FireRules"/>.
/// </summary>
public static class Blazes
{
    public const int States = 7;

    /// <summary>Richtungen von der Flamme zum brennenden Block, Zustand 1 bis 6.</summary>
    public static readonly (int X, int Y, int Z)[] Sides = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];

    /// <summary>Block der Gruppe „Meiler“ (<see cref="Charring.Kinds"/>).</summary>
    public static readonly ModernKind Kind = new(BlockIds.Blaze, "blaze", "Feuer")
    {
        Extra = States, Interactable = false, Solid = false, Hardness = 0.15f, Material = BlockMaterial.None, Light = 14,
        Tune = (def, _) => def with
        {
            Drop = BlockIds.Air, Replaceable = true,
            TileTop = BlockRegistry.TileCampfireLit, TileSide = BlockRegistry.TileCampfireLit, TileBottom = BlockRegistry.TileCampfireLit,
        },
    };

    public static bool Is(ushort id) => id is >= BlockIds.Blaze and < BlockIds.Blaze + States;

    /// <summary>Der Block, den die Flamme an <paramref name="pos"/> verbrennt; null, wenn sie auf der Stelle brennt.</summary>
    public static BlockPos? FuelOf(BlockPos pos, ushort blaze)
    {
        int side = blaze - BlockIds.Blaze - 1;
        return Is(blaze) && side >= 0 ? pos.Offset(Sides[side].X, Sides[side].Y, Sides[side].Z) : null;
    }

    /// <summary>Die Flamme, deren brennender Block in Richtung <paramref name="side"/> (Stelle in <see cref="Sides"/>) liegt.</summary>
    public static ushort Beside(int side) => (ushort)(BlockIds.Blaze + 1 + side);

    /// <summary>
    /// So viele Sekunden brennt der Block, bis er weg ist; 0 = brennt nicht. Es brennen Pflanzen, Laub und Holz samt Türen, Truhen und Betten.
    /// Verschont bleiben Nasses, Pilze (wie in Vintage Story), Lehmflechtwerk, Feuerstellen, Metallbetten, Räderwerk, Förderbänder, Lagertechnik und alles am Strom.
    /// </summary>
    public static double BurnSeconds(ushort id)
    {
        var def = BlockRegistry.Get(id);
        if (!def.Breakable || def.Material is not (BlockMaterial.Wood or BlockMaterial.Plant or BlockMaterial.Leaves) || Spared(id)) return 0;
        if (def.Material == BlockMaterial.Leaves) return FireRules.LeavesBurnSeconds;
        if (BurnsInPlace(id)) return FireRules.PlantBurnSeconds;
        return Trees.IsAnyLog(id) || Piles.Is(id) ? FireRules.LogBurnSeconds : FireRules.WoodBurnSeconds;
    }

    public static bool Burnable(ushort id) => BurnSeconds(id) > 0;

    /// <summary>Gras, Blumen, Feldfrüchte: Die Flamme nimmt gleich ihren Platz ein.</summary>
    public static bool BurnsInPlace(ushort id)
    {
        if (Mushrooms.Is(id)) return false; // sie brennen nicht, also nimmt auch keine Flamme ihren Platz
        var def = BlockRegistry.Get(id);
        return def.Material == BlockMaterial.Plant && !def.Solid && !Sleeping.Is(id) && !Ladders.Is(id);
    }

    private static bool Spared(ushort id)
    {
        if (BlockIds.IsCactus(id) || Content.FloraIds.Stings(id) || BlockIds.IsReed(id) || id is BlockIds.WaterLily or BlockIds.WaterLilyBloom or BlockIds.Pondweed || Mushrooms.Is(id)) return true;
        if (Nature.IsWet(id) || Content.SkyIds.IsFlotsam(id) || Content.RelicIds.IsSeaChest(id)) return true; // steht im Wasser
        if (Content.LeisureIds.Is(id)) return true; // Paket Leisure: Feuerwerk geht nur an der Lunte los
        if (Content.PantryIds.IsGear(id)) return !Content.PantryIds.Is(id, Content.PantryGear.FermentBox); // Paket Pantry: Metall und Ton
        if (Content.DyeingIds.IsWork(id)) return Content.DyeingIds.IsKettle(id); // Paket Dyeing: der Kessel ist aus Kupfer, alles andere aus Holz; was darin liegt, fällt heraus
        if (Content.PreserveIds.Is(id)) return true; // Paket Preserves: alles aus Metall
        if (Content.GameIds.Is(id)) return Content.GameIds.IsPowered(id); // Paket Games: alles aus Holz und Stroh, nur die Maschine mit Motor ist aus Stahl
        if (id is BlockIds.WattleDaub or BlockIds.Lever or BlockIds.LeverOn or BlockIds.Clutch or BlockIds.ClutchEngaged or BlockIds.Construct || Metalwork.IsBellows(id) || Facings.Base(id) is BlockIds.Chute) return true;
        if (MachineFacings.Base(id) is >= BlockIds.StoragePipe and <= BlockIds.OutputChest || StorageParts.Is(id)) return true;
        if (Sleeping.Of(id) is { Key: "bronze_couch" or "iron_bunk" or "iron_bunk_upper" or "spring_bed" }) return true; // Betten aus Metall
        if (Content.Wool.WoolIds.Is(id)) return Content.Wool.WoolIds.Of(id).Kind.HasShaft; // Paket Wool: Spinnrad und Webstühle sind aus Holz, die Maschinen aus Eisen
        if (Content.PipeIds.Is(id)) return !Content.PipeIds.IsStation(id); // Paket Pipeline: nur die Stationen sind aus Holz
        if (Content.MusicIds.Is(id)) return false; // Paket Music: Holz, auch der Plattenspieler mit Motor
        if (Content.KilnIds.IsWorks(id) || Content.KilnIds.IsMold(id)) return !Content.KilnIds.IsPart(id, Content.KilnPart.BronzeWheel) && !(Content.KilnIds.IsMold(id) && !Content.KilnIds.IsIronMold(id)); // Paket Kiln: nur die Fußscheibe und die Holzformen brennen
        if (Content.HearthIds.IsStove(id)) return true; // Paket Hearth: gemauert; Parkett brennt
        if (Mechanics.IsMechanical(id) && !PowerNet.HandGear(id) || Belt.IsLane(id) || Electrics.Is(id) || Gates.IsMetal(id) || Fences.IsMetal(id)) return true;
        if (Furniture.Is(id)) return false; // Holzmöbel brennen, auch der Schreibtisch mit seinem Inhalt
        if (Masonry.IsTimber(id)) return false; // Fachwerk: die Balken brennen
        if (WeaponBench.Is(id)) return false; // eine Werkbank aus Holz; was darauf liegt, fällt heraus
        if (Content.VariantBlocks.Burns(id)) return false;
        if (Modern.Is(id) && Modern.GroupOf(id) is not (ModernGroup.Glazing or ModernGroup.Larder or ModernGroup.Decor or ModernGroup.Shelves or ModernGroup.Ice or ModernGroup.Hives)) return true;
        return ContainerRules.KindOf(id) switch
        {
            ContainerKind.None or ContainerKind.Chest or ContainerKind.LargeChest or ContainerKind.Crate or ContainerKind.MoldRack or ContainerKind.ReedBasket or ContainerKind.Barrel or ContainerKind.Henbox or ContainerKind.Trough or ContainerKind.BreadBoard
                or ContainerKind.FruitPress or ContainerKind.Skep or ContainerKind.BedChest or ContainerKind.Desk or ContainerKind.ArmorStand or ContainerKind.SmokeRack or ContainerKind.DryRack or ContainerKind.Planter
                or ContainerKind.Shelf or ContainerKind.ToolWall or ContainerKind.Showcase or ContainerKind.Cupboard or ContainerKind.Sign or ContainerKind.IceChest or ContainerKind.IceCabinet or ContainerKind.Bucket
                or ContainerKind.LogHive or ContainerKind.MagazineHive or ContainerKind.StrawBed or ContainerKind.ShroomBox or ContainerKind.NotchedLog or ContainerKind.BookShelf or ContainerKind.ScrollRack
                or ContainerKind.LargeTrough or ContainerKind.Dummy or ContainerKind.Gomoku or ContainerKind.Churn or ContainerKind.HouseCabinet or ContainerKind.HouseSmallCabinet or ContainerKind.HouseDisplay or Content.StudioIds.WorksKind or Content.StudioIds.WallKind => false,
            ContainerKind.FirewoodPile => id == BlockIds.CharcoalPitLit,
            _ => true,
        };
    }

    /// <summary>Löscht dieser Gegenstand in der Hand ein Feuer?</summary>
    public static bool Douses(ushort item) => item == ItemIds.BucketWater;

    /// <summary>Brennt es an dieser Stelle oder gleich daneben? Dorthin geht ein Eimer Wasser.</summary>
    public static bool Near(IBlockAccess world, BlockPos pos)
    {
        for (int dy = -1; dy <= 1; dy++)
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
            if (Is(world.GetBlock(pos.X + dx, pos.Y + dy, pos.Z + dz))) return true;
        return false;
    }
}
