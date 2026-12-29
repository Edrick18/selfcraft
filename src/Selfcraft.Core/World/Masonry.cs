using Selfcraft.Core.Content;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>Muster eines Fachwerkblocks, in der Reihenfolge, in der ein Rechtsklick sie wechselt.</summary>
public enum TimberPattern : byte { Frame, BraceLeft, BraceRight, Cross, Rail }

/// <summary>
/// Bauen und Einrichten, Gruppe „Baustoffe“: Quader und polierter Stein je Gestein, Kalkputz je Farbe. Jeder Baustoff ist ein Paar aus
/// vollem Block und seiner gemeißelten Fassung gleich dahinter (wie der Schlackenstein, <see cref="Works"/>). Treppen und Halbblöcke
/// daraus stehen in <see cref="Shapes"/>. Ab Kennung <see cref="PairIds"/> das Fachwerk: je Füllung (Lehm, dann Putz in jeder Farbe) fünf Muster.
/// </summary>
public static class Masonry
{
    /// <summary>Platz für Paare aus vollem und gemeißeltem Block am Anfang der Gruppe.</summary>
    public const int PairIds = 64;

    /// <summary>
    /// Gesteine, aus denen es polierte Platten gibt: alle aus <see cref="World.Rocks.All"/>, dahinter die aus <see cref="MoreRocks"/>. Quader gibt es von
    /// den ersten <see cref="Ashlars"/>. Die Blöcke der ersten sechs stehen hier, die der übrigen in <see cref="World.Rocks"/>, <see cref="StoneRocks"/> und <see cref="MoreRocks"/>.
    /// </summary>
    public static readonly ushort[] Rocks = [.. World.Rocks.All, .. MoreRocks.All.Take(MoreRocks.Polishes)];

    /// <summary>So viele der <see cref="Rocks"/> gibt es auch als Quader.</summary>
    public const int Ashlars = World.Rocks.Count + MoreRocks.Ashlars;

    private static readonly string[] RockKeys = ["stone", "granite", "limestone", "sandstone", "slate", "basalt"];
    private static readonly string[] RockNames = ["Stein", "Granit", "Kalkstein", "Sandstein", "Schiefer", "Basalt"];

    public const ushort Ashlar0 = BlockIds.MasonryFrom, Polished0 = BlockIds.MasonryFrom + 12, Plaster0 = BlockIds.MasonryFrom + 24;

    /// <summary>Quadermauer aus dem Gestein an dieser Stelle von <see cref="Rocks"/>.</summary>
    public static ushort Ashlar(int rock) => rock >= World.Rocks.Count ? MoreRocks.Ashlar(rock - World.Rocks.Count) : rock >= World.Rocks.Grouped ? StoneRocks.Ashlar(rock - World.Rocks.Grouped) : (ushort)(rock < World.Rocks.Old ? Ashlar0 + rock * 2 : World.Rocks.Ashlar0 + (rock - World.Rocks.Old) * 2);

    public static ushort Polished(int rock) => rock >= World.Rocks.Count ? MoreRocks.Polished(rock - World.Rocks.Count) : rock >= World.Rocks.Grouped ? StoneRocks.Polished(rock - World.Rocks.Grouped) : (ushort)(rock < World.Rocks.Old ? Polished0 + rock * 2 : World.Rocks.Polished0 + (rock - World.Rocks.Old) * 2);

    /// <summary>Kachel der Quader und der polierten Platte aus dem Gestein an dieser Stelle von <see cref="Rocks"/>.</summary>
    public static int AshlarTile(int rock) => rock >= World.Rocks.Count ? MoreRocks.AshlarTile(rock - World.Rocks.Count) : rock >= World.Rocks.Grouped ? StoneRocks.AshlarTile(rock - World.Rocks.Grouped) : rock < World.Rocks.Old ? TileOf(TileAshlar0 + rock) : World.Rocks.Tile(World.Rocks.TileAshlar0 + rock - World.Rocks.Old);

    public static int PolishedTile(int rock) => rock >= World.Rocks.Count ? MoreRocks.PolishedTile(rock - World.Rocks.Count) : rock >= World.Rocks.Grouped ? StoneRocks.PolishedTile(rock - World.Rocks.Grouped) : rock < World.Rocks.Old ? TileOf(TilePolished0 + rock) : World.Rocks.Tile(World.Rocks.TilePolished0 + rock - World.Rocks.Old);

    /// <summary>Kalkputz in dieser Farbe; Weiß ist der ungefärbte.</summary>
    public static ushort Plaster(Dye dye) => (ushort)(Plaster0 + (int)dye * 2);

    // Kacheln der Gruppe: je Gestein und je Farbe eine, dahinter je Gestein zwei Abwandlungen (Variant), dann Balken in drei Abwandlungen, ihre Oberseite, Lehm und Holznagel
    public const int TileAshlar0 = 0, TilePolished0 = 6, TilePlaster0 = 12, TileAshlarMore = 22, TilePolishedMore = 34, TileTimber = 46, TileTimberTop = 49, TileLoam = 50, TilePeg = 51;

    private static int Local(int tile) => tile - Modern.Tile(ModernGroup.Masonry, 0);

    /// <summary>Kachel mit Abwandlungen je Stelle der Mauer: Quader und polierter Stein (beim Putz genügen Drehen und Spiegeln).</summary>
    private static bool IsRockTile(int tile) => Local(tile) is >= TileAshlar0 and < TilePlaster0;

    /// <summary>Kachel der Abwandlung 1 oder 2 zu einer Kachel der Gruppe; was keine hat, bleibt.</summary>
    public static int? Variant(int tile, int variant) =>
        !IsRockTile(tile) ? null : tile + (Local(tile) < TilePolished0 ? TileAshlarMore + Local(tile) * 2 : TilePolishedMore + (Local(tile) - TilePolished0) * 2) - Local(tile) + variant - 1;

    /// <summary>
    /// Wie der Flächenbau die Kachel je Block wenden darf (TextureAtlas.Orientation): Quader nur abwandeln (4), sonst passten die Fugen nicht aneinander; Platten mit Bändern
    /// oder Spaltlinien nur spiegeln, die übrigen und den Putz auch drehen.
    /// </summary>
    public static int? Turns(int tile) => Local(tile) switch
    {
        >= TileAshlar0 and < TilePolished0 => 4,
        TilePolished0 + 3 or TilePolished0 + 4 => 1,
        >= TilePolished0 and < TileAshlarMore => 2,
        _ => null,
    };

    public static readonly ModernKind[] Kinds =
    [
        .. Enumerable.Range(0, World.Rocks.Old).Select(i => Pair(Ashlar(i), "ashlar_" + RockKeys[i], "Quadermauer aus " + RockNames[i], 2.6f, TileAshlar0 + i)),
        .. Enumerable.Range(0, World.Rocks.Old).Select(i => Pair(Polished(i), "polished_" + RockKeys[i], "Polierter " + RockNames[i], 2.6f, TilePolished0 + i)),
        .. Dyes.All.Select(d => Pair(Plaster(d), "plaster_" + Dyes.Key(d), Dyes.Adjective(d) + "er Kalkputz", 1.4f, TilePlaster0 + (int)d)),
        Timbered(Timber(null), "timber_loam", "Fachwerk mit Lehm", TileLoam),
        .. Dyes.All.Select(d => Timbered(Timber(d), "timber_" + Dyes.Key(d), $"Fachwerk, {Dyes.Adjective(d).ToLowerInvariant()} verputzt", TilePlaster0 + (int)d)),
    ];

    /// <summary>Ein voller Block, dessen Seiten der Flächenbau aus Balken und Gefach baut. Nicht „bedienbar“, damit man ohne Umschalt weiterbauen kann; siehe <see cref="Reacts"/>.</summary>
    private static ModernKind Timbered(ushort first, string key, string name, int fill) => new(first, key, name)
    {
        Extra = Patterns, Render = RenderKind.Opaque, Interactable = false, Hardness = 1.8f, Material = BlockMaterial.Wood, Tile = fill,
        Tune = (def, _) => def with { TileTop = TileOf(TileTimberTop), TileBottom = TileOf(TileTimberTop) },
    };

    private static ModernKind Pair(ushort first, string key, string name, float hardness, int tile) => new(first, key, name)
    {
        Extra = 2, Render = RenderKind.Opaque, Interactable = false, Hardness = hardness, Material = BlockMaterial.Stone, Tile = tile,
        Tune = (def, n) => n == 0 ? def : def with { Key = "chiseled_" + key, Name = name + " (gemeißelt)", Render = RenderKind.Chiseled },
    };

    /// <summary>Alle vollen Blöcke der Paare dieser Gruppe, in der Reihenfolge ihrer Kennungen (für <see cref="Chiseled.Materials"/>: nur anhängen).</summary>
    public static IEnumerable<ushort> Pairs =>
        [.. Enumerable.Range(0, 6).Select(Ashlar), .. Enumerable.Range(0, 6).Select(Polished), .. Enumerable.Range(0, Dyes.Count).Select(i => Plaster((Dye)i))];

    /// <summary>Ist das die gemeißelte Fassung eines Baustoffs? Ihr Material ist die Kennung davor.</summary>
    public static bool IsCut(ushort id) => id >= BlockIds.MasonryFrom && id < Plaster0 + 2 * Dyes.Count && (id - BlockIds.MasonryFrom & 1) != 0;

    /// <summary>Aus welchem Gestein (Stelle in <see cref="Rocks"/>) die Quader oder Platten sind; auch gemeißelt.</summary>
    public static int? RockOf(ushort id) => id >= Ashlar0 && id < Plaster0 ? (id - Ashlar0) / 2 % World.Rocks.Old
        : id >= World.Rocks.Ashlar0 && id < World.Rocks.Polished0 + 2 * (World.Rocks.Grouped - World.Rocks.Old) ? World.Rocks.Old + (id - World.Rocks.Ashlar0) / 2 % (World.Rocks.Grouped - World.Rocks.Old)
        : StoneRocks.RockOf(id) ?? MoreRocks.RockOf(id);

    public static bool IsPolished(ushort id) => id >= Polished0 && id < Plaster0 || id >= World.Rocks.Polished0 && id < World.Rocks.Polished0 + 2 * (World.Rocks.Grouped - World.Rocks.Old) || StoneRocks.IsPolished(id) || MoreRocks.IsPolished(id);

    /// <summary>Farbe von vollem oder gemeißeltem Kalkputz.</summary>
    public static Dye? PlasterOf(ushort id) => id >= Plaster0 && id < Plaster0 + 2 * Dyes.Count ? (Dye)((id - Plaster0) / 2) : null;

    // ---------------- Fachwerk ----------------

    public const int Patterns = 5;
    public const ushort Timber0 = BlockIds.MasonryFrom + PairIds;

    /// <summary>Fachwerk mit verputztem Gefach in dieser Farbe, ohne Farbe mit Lehm.</summary>
    public static ushort Timber(Dye? plaster, TimberPattern pattern = TimberPattern.Frame) => (ushort)(Timber0 + (plaster is { } d ? (int)d + 1 : 0) * Patterns + (int)pattern);

    public static bool IsTimber(ushort id) => id >= Timber0 && id < Timber0 + (1 + Dyes.Count) * Patterns;

    public static TimberPattern PatternOf(ushort timber) => (TimberPattern)((timber - Timber0) % Patterns);

    /// <summary>Farbe des Putzes im Gefach; null: Lehm.</summary>
    public static Dye? TimberPlaster(ushort timber) => (timber - Timber0) / Patterns is var fill and > 0 ? (Dye)(fill - 1) : null;

    public static ushort WithPattern(ushort timber, TimberPattern pattern) => Timber(TimberPlaster(timber), pattern);

    public static ushort NextPattern(ushort timber) => WithPattern(timber, (TimberPattern)(((int)PatternOf(timber) + 1) % Patterns));

    /// <summary>Kachel des Gefachs, gezählt in der Gruppe.</summary>
    public static int TimberFillTile(ushort timber) => TimberPlaster(timber) is { } d ? TilePlaster0 + (int)d : TileLoam;

    // ---------------- Rechtsklick ----------------

    /// <summary>So viele Blöcke streicht ein Schälchen Farbe (vorläufig).</summary>
    public const int BlocksPerPaint = 4;

    /// <summary>
    /// Was aus dem Block wird, wenn man ihn in dieser Farbe streicht: Kalkputz (auch gemeißelter) wechselt die Farbe, Fachwerk die seines Gefachs, Lehm bekommt den ersten
    /// Anstrich. Null: Farbe hält hier nicht, oder er hat sie schon.
    /// </summary>
    public static ushort? Painted(ushort id, Dye dye)
    {
        if (PlasterOf(id) is { } plaster) return plaster == dye ? null : (ushort)(id + ((int)dye - (int)plaster) * 2);
        return IsTimber(id) && TimberPlaster(id) != dye ? Timber(dye, PatternOf(id)) : null;
    }

    /// <summary>Tut ein Rechtsklick mit diesem Gegenstand (0: leere Hand) hier etwas? Farbe streicht, leere Hand oder Hammer wechselt das Muster am Fachwerk.</summary>
    public static bool Reacts(ushort id, ushort held) =>
        DyeItems.IsPaint(held) ? Painted(id, DyeItems.DyeIn(held)) is not null : IsTimber(id) && (held == 0 || ItemRegistry.Tool(held)?.Kind == ToolKind.Hammer);

    public static int TileOf(int k) => Modern.Tile(ModernGroup.Masonry, k);
}
