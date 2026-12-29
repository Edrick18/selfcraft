using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Kennungen und Regeln des Teils „Glaze“ von Bauen und Deko (Vintage Story: Tonfliesen, Quarzglas, Rosen- und Rauchquarz, gefärbtes Leder
/// und Rosa). Gegenstände ab 24050, Blöcke ab 19090. Alle Kennungen sind Konstanten, damit Tabellen beim Start darauf zugreifen können.
/// </summary>
public static class GlazeIds
{
    private const int ItemBase = ItemIds.SecondRowFrom + (int)ContentId.Deco * ContentPacks.ItemsPerPack + 50;
    private const int BlockBase = BlockIds.ContentFrom + (int)ContentId.Deco * ContentPacks.BlocksPerPack + 90;

    // ---------------- Fliesen ----------------

    public const ushort RawTileBlue = ItemBase, RawTileRed = ItemBase + 1, RawTileFire = ItemBase + 2;

    /// <summary>Gebrannte Fliesen in der Reihenfolge von <see cref="TileKind"/>.</summary>
    public const ushort TileOrange = ItemBase + 3, TileBlue = ItemBase + 4, TileFire = ItemBase + 5, TileRed = ItemBase + 6, TileCentre = ItemBase + 7,
        TileCircle = ItemBase + 8;

    /// <summary>So viele verschiedene gebrannte Fliesen und Fliesenblöcke gibt es.</summary>
    public const int TileKinds = 6;

    public const ushort RoseQuartz = ItemBase + 9, SmokyQuartz = ItemBase + 10, PinkBath = ItemBase + 11, PinkBucket = ItemBase + 12, PinkLinen = ItemBase + 13;

    /// <summary>Aus den Amethystkristallen der Höhlen (Vintage Story): Der Rennofen macht daraus violettes Glas.</summary>
    public const ushort Amethyst = ItemBase + 14;

    /// <summary>Gefärbtes Leder: die neun Farben von <see cref="LeatherDyes"/>, dann Rosa.</summary>
    public const ushort LeatherFrom = ItemBase + 20;

    public const int LeatherKinds = 10;
    public const ushort PinkLeather = LeatherFrom + 9;

    // ---------------- Blöcke ----------------

    public const ushort TileBlockFrom = BlockBase;
    public const ushort QuartzGlass = BlockBase + 6, RoseGlass = BlockBase + 7, SmokyGlass = BlockBase + 8;

    /// <summary>Die sechs weiteren Glasfarben von Vintage Story: Grün und Violett kommen aus dem Rennofen, die übrigen nur vom Händler.</summary>
    public const ushort GreenGlass = BlockBase + 90, VioletGlass = BlockBase + 91, BlueGlass = BlockBase + 92, RedGlass = BlockBase + 93, YellowGlass = BlockBase + 94,
        BrownGlass = BlockBase + 95;

    public const int GlassKinds = 9;
    public const ushort RoseCrystal = BlockBase + 10, RoseCrystalHanging = BlockBase + 11, SmokyCrystal = BlockBase + 12, SmokyCrystalHanging = BlockBase + 13;

    public static readonly ushort[] RawTiles = [RawTileBlue, RawTileRed, RawTileFire];
    public static readonly ushort[] Tiles = [TileOrange, TileBlue, TileFire, TileRed, TileCentre, TileCircle];
    public static readonly ushort[] TileBlocks = [.. Enumerable.Range(0, TileKinds).Select(k => (ushort)(TileBlockFrom + k))];
    public static readonly ushort[] Glasses = [QuartzGlass, RoseGlass, SmokyGlass, GreenGlass, VioletGlass, BlueGlass, RedGlass, YellowGlass, BrownGlass];
    public static readonly ushort[] TraderGlasses = [BlueGlass, RedGlass, YellowGlass, BrownGlass];
    public static readonly ushort[] Crystals = [RoseCrystal, RoseCrystalHanging, SmokyCrystal, SmokyCrystalHanging];

    /// <summary>Die Farben des Leders außer Rosa: die von Vintage Story, ohne Braun (das ungefärbte Leder ist schon braun).</summary>
    public static readonly Dye[] LeatherDyes = [Dye.White, Dye.Red, Dye.Blue, Dye.Yellow, Dye.Green, Dye.Orange, Dye.Purple, Dye.Black, Dye.Gray];

    public static readonly ushort[] Leathers = [.. Enumerable.Range(0, LeatherKinds).Select(k => (ushort)(LeatherFrom + k))];

    // ---------------- Regeln ----------------

    public static bool IsTileItem(ushort id) => id is >= RawTileBlue and <= TileCircle || MoreTiles.IsItem(id);
    public static bool IsRawTile(ushort id) => id is >= RawTileBlue and <= RawTileFire;
    public static bool IsGlass(ushort id) => id is >= QuartzGlass and <= SmokyGlass or >= GreenGlass and <= BrownGlass;
    public static bool IsCrystal(ushort id) => id is >= RoseCrystal and <= SmokyCrystalHanging;
    public static bool IsHangingCrystal(ushort id) => id is RoseCrystalHanging or SmokyCrystalHanging;
    public static bool IsRoseCrystal(ushort id) => id is RoseCrystal or RoseCrystalHanging;
    public static bool IsPinkFluid(ushort id) => id is PinkBath or PinkBucket;
    public static bool IsDyedLeather(ushort id) => id >= LeatherFrom && id < LeatherFrom + LeatherKinds;

    /// <summary>Was eine Kristallgruppe hergibt.</summary>
    public static ushort QuartzOf(ushort crystal) => IsRoseCrystal(crystal) ? RoseQuartz : SmokyQuartz;

    /// <summary>Das gefärbte Leder in dieser Farbe; null bei Braun (dort nimmt man gewöhnliches Leder).</summary>
    public static ushort? LeatherOf(Dye dye) => System.Array.IndexOf(LeatherDyes, dye) is var k and >= 0 ? (ushort)(LeatherFrom + k) : null;

    /// <summary>Ton aus rotem Ton gibt die rote rohe Fliese (beide Tonsorten formen dieselbe Vorlage).</summary>
    public static ItemStack ByClay(ItemStack made, WorkKind kind) =>
        made.Id == RawTileBlue && kind == WorkKind.RedClay ? made with { Id = RawTileRed } : DecoRoofIds.ByClay(made, kind); // Dachziegel ebenso

    /// <summary>Was aus einer rohen Fliese in der Brenngrube wird (Vintage Story: rot wird erdorange, blau blau, Feuerton bleibt), sonst 0.</summary>
    public static ushort Fired(ushort raw) => raw switch
    {
        RawTileBlue => TileBlue,
        RawTileRed => TileOrange,
        RawTileFire => TileFire,
        _ => 0,
    };

    /// <summary>Vintage Story: In eine Brenngrube passen 32 rohe Fliesen.</summary>
    public const int TilesPerPit = 32;

    /// <summary>Vintage Story: Aus zwei Platten von 7 × 13 Würfeln werden vier Fliesen.</summary>
    public const int TilesFormed = 4;

    /// <summary>Vorlage beim Tonformen wie in Vintage Story: vier Platten, zwei mal zwei, eine Schicht hoch.</summary>
    public static bool FormCell(int x, int y) => x is <= 6 or >= 8 and <= 14 && y is >= 1 and <= 6 or >= 8 and <= 13;

    // ---------------- Mengen ----------------

    /// <summary>Vintage Story: acht Fliesen um einen Mörtel geben vier Fliesenblöcke.</summary>
    public const int TilesPerBlocks = 8, BlocksPerTiles = 4;

    /// <summary>Vintage Story: zwei Quarz und vier Stöcke geben einen Block Quarzglas.</summary>
    public const int QuartzPerGlass = 2, SticksPerGlass = 4;

    /// <summary>Vintage Story: Im Rennofen geben vier Quarz einer Sorte zwei Blöcke Glas; heiß genug für Quarz (1420 °C) wird nur er.</summary>
    public const int QuartzPerMelt = 4, GlassPerMelt = 2;

    /// <summary>Vintage Story: acht Olivin geben zwei Blöcke grünes Glas.</summary>
    public const int OlivinePerMelt = 8;

    public const double QuartzMelts = 1420;

    /// <summary>
    /// Woraus der Rennofen Glas schmilzt, in der Reihenfolge, in der er es sich nimmt: was, wie viel je Brennstück, welches Glas. Aus klarem Quarz wird
    /// wie in Vintage Story der gewöhnliche Glasblock, alles andere hat sein eigenes.
    /// </summary>
    public static readonly (ushort Input, int Count, ushort Glass)[] Melts =
    [
        (ItemIds.Quartz, QuartzPerMelt, Glazing.Block), (RoseQuartz, QuartzPerMelt, RoseGlass), (SmokyQuartz, QuartzPerMelt, SmokyGlass),
        (Amethyst, QuartzPerMelt, VioletGlass), (OreIds.Olivine, OlivinePerMelt, GreenGlass),
    ];

    /// <summary>Welches Glas der Rennofen daraus macht, sonst 0.</summary>
    public static ushort GlassFrom(ushort input) => System.Array.Find(Melts, m => m.Input == input).Glass;

    /// <summary>So viele davon gehen je Brennstück hinein, sonst 0.</summary>
    public static int PerMelt(ushort input) => System.Array.Find(Melts, m => m.Input == input).Count;

    /// <summary>
    /// Am Rennofen merkt sich <see cref="BlockContainer.Setting"/>, was brennt: 0 Luppen, 1 Meteoreisen, ab hier das Glas in der Reihenfolge von
    /// <see cref="Melts"/>.
    /// </summary>
    public const int FirstGlassSetting = 2;

    public static int SettingOf(ushort input) => FirstGlassSetting + System.Array.FindIndex(Melts, m => m.Input == input);

    public static ushort GlassOf(int setting) => Melts[setting - FirstGlassSetting].Glass;

    /// <summary>Wovon genug für einen Glasbrand im Rennofen liegt, sonst 0.</summary>
    public static ushort MeltFor(BlockContainer c) => Melts.FirstOrDefault(m => c.InputOf(m.Input) >= m.Count).Input;

    /// <summary>Vintage Story: ein Liter Wasser und eine Moosbeere geben ein Liter Rosa; Leder braucht fünf Liter Bad.</summary>
    public const int BerriesPerLiter = 1, LitersPerLeather = 5;

    /// <summary>Im Fass: Rosa aus Moosbeeren, damit gebeiztes Leinen und Leder; die neun anderen Bäder färben ebenfalls Leder.</summary>
    public static IEnumerable<Barrels.Recipe> BarrelRecipes() =>
    [
        new(ItemIds.WaterLiquid, ItemIds.Cranberries, BerriesPerLiter, PinkBath, 0, 1, 1, DyeItems.Hours),
        new(PinkBath, ItemIds.MordantLinen, 1, 0, PinkLinen, 1, DyeItems.LitersPerLinen, DyeItems.Hours),
        .. LeatherDyes.Select(d => new Barrels.Recipe(ItemIds.DyeBathOf(d), ItemIds.Leather, 1, 0, LeatherOf(d)!.Value, 1, LitersPerLeather, DyeItems.Hours)),
        new(PinkBath, ItemIds.Leather, 1, 0, PinkLeather, 1, LitersPerLeather, DyeItems.Hours),
    ];
}
