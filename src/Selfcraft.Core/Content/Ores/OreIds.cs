using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Kennungen des Pakets Erze (docs/BEREICHE.md). Sie stecken in Spielständen: nie umsortieren, nur anhängen.</summary>
public static class OreIds
{
    private const int FirstItem = ItemIds.SecondRowFrom + (int)ContentId.Ores * ContentPacks.ItemsPerPack;
    private const int FirstBlock = BlockIds.ContentFrom + (int)ContentId.Ores * ContentPacks.BlocksPerPack;

    // ---------------- Brocken und Kristalle ----------------

    public const ushort SilverNugget = FirstItem, NickelNugget = FirstItem + 1, Ilmenite = FirstItem + 2, Rhodochrosite = FirstItem + 3, Cinnabar = FirstItem + 4,
        Lapis = FirstItem + 5, Olivine = FirstItem + 6, Bauxite = FirstItem + 7, Sylvite = FirstItem + 8, Graphite = FirstItem + 9, Corundum = FirstItem + 10,
        Fluorite = FirstItem + 11, Diamond = FirstItem + 12, Emerald = FirstItem + 13, Peridot = FirstItem + 14, MeteorChunk = FirstItem + 15;

    // ---------------- Barren der Legierungen und Metalle ohne Werkzeug ----------------

    public const ushort NickelIngot = FirstItem + 20, ElectrumIngot = FirstItem + 21, CupronickelIngot = FirstItem + 22, MolybdochalkosIngot = FirstItem + 23,
        SilverSolder = FirstItem + 24, LeadSolder = FirstItem + 25,
        ZincIngot = FirstItem + 26, BismuthIngot = FirstItem + 27;

    // ---------------- Schamotte ----------------

    public const ushort RawRefractory0 = FirstItem + 30, Refractory0 = FirstItem + 33; // je Stufe 1 bis 3
    public const int RefractoryTiers = 3;

    public static ushort RawRefractory(int tier) => (ushort)(RawRefractory0 + tier - 1);

    public static ushort Refractory(int tier) => (ushort)(Refractory0 + tier - 1);

    // ---------------- Prospektierhacken ----------------

    public const ushort Pick0 = FirstItem + 40;

    // ---------------- Rüstung aus Wismutbronze (die Teile des Baukastens, <see cref="ArmorParts"/>) ----------------

    public const ushort BismuthArmor0 = FirstItem + 112, BismuthChainRings = FirstItem + 153, BismuthPlatelets = FirstItem + 154; // 41 Teile ab 112

    /// <summary>Schilde (Buckler, Rundschild, Turmschild), Sägeblatt und Säge aus Wismutbronze.</summary>
    public const ushort BismuthShield0 = FirstItem + 163, BismuthSawBlade = FirstItem + 166, BismuthSaw = FirstItem + 167;

    /// <summary>Unter- und Oberteil des Eisenambosses (Vintage Story: am Bronzeamboss geschmiedet, dann verschweißt).</summary>
    public const ushort IronAnvilBase = FirstItem + 60, IronAnvilTop = FirstItem + 61;

    /// <summary>Unter- und Oberteil der Ambosse aus Meteoreisen und Stahl.</summary>
    public const ushort MeteorAnvilBase = FirstItem + 62, MeteorAnvilTop = FirstItem + 63, SteelAnvilBase = FirstItem + 64, SteelAnvilTop = FirstItem + 65;

    /// <summary>Die Gussformen des Pakets (<see cref="MoldShape"/>): ungebrannt ab <see cref="RawMold0"/>, gebrannt ab <see cref="FiredMold0"/>.</summary>
    public static readonly MoldShape[] MoldShapes = [MoldShape.Platelets, MoldShape.ProspectingPick, MoldShape.GeoHammer, MoldShape.HelveHead];
    public const ushort RawMold0 = FirstItem + 168, FiredMold0 = FirstItem + 172;

    // ---------------- Bienenkorbofen (<see cref="BeehiveKiln"/>) ----------------

    /// <summary>Die Ziegel in den Farbtönen des Ofens und der rohe Ziegel aus rotem Ton.</summary>
    public const ushort CreamBrick = FirstItem + 155, GrayBrick = FirstItem + 156, BlackBrick = FirstItem + 157, ClinkerBrick = FirstItem + 158,
        TanBrick = FirstItem + 159, OrangeBrick = FirstItem + 160, BrownBrick = FirstItem + 161, RawRedBrick = FirstItem + 162;

    /// <summary>Die Farbtöne in der Reihenfolge der Kennungen und Kacheln.</summary>
    public static readonly ushort[] ColoredBricks = [CreamBrick, GrayBrick, BlackBrick, ClinkerBrick, TanBrick, OrangeBrick, BrownBrick];

    /// <summary>Aus blauem Ton bei 0 bis 3 offenen Klappen.</summary>
    public static readonly ushort[] BlueClayBricks = [CreamBrick, GrayBrick, BlackBrick, ClinkerBrick];

    /// <summary>Aus rotem Ton bei 0 bis 3 offenen Klappen; rot ist der gewöhnliche Ziegel.</summary>
    public static readonly ushort[] RedClayBricks = [TanBrick, OrangeBrick, ItemIds.Brick, BrownBrick];

    public static bool IsKilnBrick(ushort id) => id >= CreamBrick && id <= RawRedBrick;

    /// <summary>Stielhammerköpfe, je Metall einer: der Kopf für das Hammerwerk.</summary>
    public const ushort HelveHead0 = FirstItem + 100;
    public static readonly Metal[] HelveMetals = [Metal.Bronze, Metal.BismuthBronze, Metal.BlackBronze, Metal.Iron, Metal.MeteoricIron, Metal.Steel];

    public static ushort HelveHead(Metal m) => (ushort)(HelveHead0 + System.Array.IndexOf(HelveMetals, m));

    public static Metal? HelveMetal(ushort id) => id >= HelveHead0 && id < HelveHead0 + HelveMetals.Length ? HelveMetals[id - HelveHead0] : null;

    /// <summary>Ambosse aus Wismutbronze, Schwarzbronze, Meteoreisen und Stahl (<see cref="Anvils"/>): je vier Blöcke, einer je Richtung.</summary>
    public const ushort BismuthAnvil = FirstBlock + 150, BlackAnvil = FirstBlock + 154, MeteorAnvil = FirstBlock + 158, SteelAnvil = FirstBlock + 162;

    /// <summary>Arme, reiche und ergiebige Klumpen von Zinkblende, Wismutglanz und Chromit (je drei, <see cref="GradedOres"/>).</summary>
    public const ushort GradedLump0 = FirstItem + 70;

    /// <summary>
    /// Klumpen von Quarz mit Silber, silberhaltigem Bleiglanz, Nickel-, Ilmenit- und Rhodochrositerz (je vier Güten, arm bis ergiebig;
    /// der Bleiglanz hat nur arm und mittel, seine zwei Plätze dahinter bleiben leer).
    /// </summary>
    public const ushort MineralLump0 = FirstItem + 80;

    /// <summary>Zementationsofen wie in Vintage Story (<see cref="CoffinFurnace"/>): Steinsarg, glühend, sein Deckel und der Rost.</summary>
    public const ushort StoneCoffin = FirstBlock + 140, StoneCoffinLit = FirstBlock + 141, StoneCoffinLid = FirstBlock + 142, FireGrating = FirstBlock + 143;

    /// <summary>Die Ofentür des Bienenkorbofens (16 Zustände wie jede Tür), die offene Ofenklappe (kalt und glühend) und die Mauern aus den bunten Ziegeln.</summary>
    public const ushort KilnDoor = FirstBlock + 170, OpenHatch = FirstBlock + 186, OpenHatchLit = FirstBlock + 187, BrickWall0 = FirstBlock + 190;

    /// <summary>Die Mauer zum Farbton <paramref name="color"/> (<see cref="ColoredBricks"/>).</summary>
    public static ushort BrickWall(int color) => (ushort)(BrickWall0 + color);

    public static bool IsColoredWall(ushort block) => block >= BrickWall0 && block < BrickWall0 + ColoredBricks.Length;

    /// <summary>Die Erze von <see cref="GradedOres"/> in den drei anderen Güten.</summary>
    public const ushort Graded0 = FirstBlock + 100;

    /// <summary>Metall je Hacke, in der Reihenfolge der Kennungen.</summary>
    public static readonly Metal[] PickMetals = [Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel, Metal.Gold, Metal.Silver, Metal.BlackBronze, Metal.MeteoricIron, Metal.BismuthBronze];

    public static ushort Pick(Metal m) => (ushort)(Pick0 + System.Array.IndexOf(PickMetals, m));

    public static Metal? PickMetal(ushort id) => id >= Pick0 && id < Pick0 + PickMetals.Length ? PickMetals[id - Pick0] : null;

    /// <summary>Die Werkzeugart der Prospektierhacke (Paket-Bereich der Werkzeugarten, 84 bis 87).</summary>
    public const ToolKind ProspectingPick = (ToolKind)84;

    /// <summary>Der rohe Obsidianbrocken; die Teile daraus folgen im selben Block (<see cref="StoneAgeMaterials"/>).</summary>
    public const ushort ObsidianChunk = 1603;

    // ---------------- Gesteine ----------------

    public const ushort Chert = FirstBlock, Phyllite = FirstBlock + 1, Peridotite = FirstBlock + 2, BauxiteRock = FirstBlock + 3, Kimberlite = FirstBlock + 4,
        Suevite = FirstBlock + 5, RedMarble = FirstBlock + 6, GreenMarble = FirstBlock + 7, ObsidianRock = FirstBlock + 8;

    /// <summary>Ist das eines der neuen Gesteine, in denen Erz stehen kann (<see cref="BlockRegistry.IsRock"/>)? Obsidian ist keins.</summary>
    public static bool IsRock(ushort block) => block >= Chert && block <= GreenMarble;

    // ---------------- Erze ----------------

    public const ushort SilverQuartz = FirstBlock + 20, SilverGalena = FirstBlock + 21, NickelOre = FirstBlock + 22, IlmeniteOre = FirstBlock + 23,
        RhodochrositeOre = FirstBlock + 24, CinnabarOre = FirstBlock + 25, LapisOre = FirstBlock + 26, OlivineOre = FirstBlock + 27, SylviteOre = FirstBlock + 28,
        GraphiteOre = FirstBlock + 29, CorundumOre = FirstBlock + 30, FluoriteOre = FirstBlock + 31, DiamondOre = FirstBlock + 32, EmeraldOre = FirstBlock + 33,
        PeridotOre = FirstBlock + 34, Meteorite = FirstBlock + 35;

    public static bool IsOreBlock(ushort block) => GradedOres.BaseOf(block) is var ore && ore >= SilverQuartz && ore <= Meteorite;

    // ---------------- Lose Stücke und Ofenwände ----------------

    public const ushort LooseObsidian = FirstBlock + 40;

    public const ushort Wall0 = FirstBlock + 50; // je Stufe 1 bis 3

    public static ushort Wall(int tier) => (ushort)(Wall0 + tier - 1);

    /// <summary>Stufe einer Schamottemauer (1 bis 3), 0 sonst.</summary>
    public static int WallTier(ushort block) => block >= Wall0 && block < Wall0 + RefractoryTiers ? block - Wall0 + 1 : 0;

    /// <summary>Gilt diese Wand als Feuerziegelmauer in Koksofen, Hochofen und Zementationsofen?</summary>
    public static bool IsFurnaceWall(ushort block) => block == BlockIds.FireBrickWall || WallTier(block) > 0;

    /// <summary>So viel länger hält der Brennstoff je Stufe in einem Ofen ganz aus Schamotte (die schwächste Wand zählt).</summary>
    public static double FuelBonus(int tier) => 1 + 0.1 * tier;
}
