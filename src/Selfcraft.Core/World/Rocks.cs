using Selfcraft.Core.Content;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Gruppe „Gestein“: die sechs neuen Gesteine neben den sechs alten (Stein, Granit, Kalkstein, Sandstein, Schiefer, Basalt), je als Paar
/// aus vollem Block und seiner gemeißelten Fassung gleich dahinter (wie <see cref="Works"/>). Wo welches liegt, steht in
/// <see cref="Gen.GeoProvince"/> und der Gesteinserzeugung. Kennungen ab <see cref="BlockIds.RocksFrom"/>:
/// 0–11 Gesteine, 12–23 Findlinge der neuen (kahl, bemoost), 24–29 ihr Geröll, 33–43 lose Steine je Gestein (die aus Stein sind <see cref="BlockIds.LooseStones"/>), 48–59 Quader, 60–71 polierte Platten.
/// Die Gesteine ab <see cref="Grouped"/> (Travertin, Tuff) stehen mit ihren Blöcken im Inhaltspaket (<see cref="StoneRocks"/>).
/// </summary>
public static class Rocks
{
    public const ushort Gneiss = BlockIds.RocksFrom, Marble = BlockIds.RocksFrom + 2, Andesite = BlockIds.RocksFrom + 4,
        Chalk = BlockIds.RocksFrom + 6, Conglomerate = BlockIds.RocksFrom + 8, Claystone = BlockIds.RocksFrom + 10;

    public const ushort Erratic0 = BlockIds.RocksFrom + 12, Rubble0 = BlockIds.RocksFrom + 24, Loose0 = BlockIds.RocksFrom + 32,
        Ashlar0 = BlockIds.RocksFrom + 48, Polished0 = BlockIds.RocksFrom + 60;

    /// <summary>Alle Gesteine in fester Reihenfolge, die alten zuerst wie in <see cref="Masonry.Rocks"/>. Nur hinten anfügen.</summary>
    public static readonly ushort[] All = [BlockIds.Stone, BlockIds.Granite, BlockIds.Limestone, BlockIds.Sandstone, BlockIds.Slate, BlockIds.Basalt,
        Gneiss, Marble, Andesite, Chalk, Conglomerate, Claystone, StoneRocks.Travertine, StoneRocks.Tuff];

    /// <summary>Zahl aller Gesteine, Zahl der alten, deren Blöcke außerhalb dieser Gruppe stehen, und wie viele bis zum letzten der Gruppe reichen.</summary>
    public const int Count = 14, Old = 6, Grouped = 12;

    // Kacheln der Gruppe, je neues Gestein: roh (und zwei Abwandlungen), fleckig in Höhlen, Quader und polierte Platte (je zwei Abwandlungen)
    public const int TileRock0 = 0, TileRockMore = 6, TileStain0 = 18, TileAshlar0 = 24, TileAshlarMore = 30, TilePolished0 = 42, TilePolishedMore = 48, TileEnd = 60;

    private static readonly (string Key, string Name, string Rubble, float Hardness)[] New =
    [
        ("gneiss", "Gneis", "Gneisgeröll", 2.4f), ("marble", "Marmor", "Marmorgeröll", 2.0f), ("andesite", "Andesit", "Andesitgeröll", 2.4f),
        ("chalk", "Kreidefels", "Kreidegeröll", 1.3f), ("conglomerate", "Konglomerat", "Konglomeratgeröll", 1.7f), ("claystone", "Tonstein", "Tonsteingeröll", 1.4f),
    ];

    private static readonly string[] OldKeys = ["stone", "granite", "limestone", "sandstone", "slate", "basalt"];
    private static readonly string[] OldNames = ["Stein", "Granit", "Kalkstein", "Sandstein", "Schiefer", "Basalt"];

    public static readonly ModernKind[] Kinds =
    [
        .. Enumerable.Range(0, New.Length).Select(i => Pair((ushort)(Gneiss + 2 * i), New[i].Key, New[i].Name, New[i].Hardness, TileRock0 + i) with { Tune = (def, n) => n == 0
            ? def with { NeedsTool = true, MinTier = BlockRegistry.RockTier } : Cut(def, New[i].Key, New[i].Name) }),
        .. Enumerable.Range(0, 2 * New.Length).Select(i => Erratic(i / 2, i % 2 == 1)),
        .. Enumerable.Range(0, New.Length).Select(Rubble),
        .. Enumerable.Range(1, Grouped - 1).Select(Lying),
        .. Enumerable.Range(0, New.Length).Select(i => Pair((ushort)(Ashlar0 + 2 * i), "ashlar_" + New[i].Key, "Quadermauer aus " + New[i].Name, 2.6f, TileAshlar0 + i)),
        .. Enumerable.Range(0, New.Length).Select(i => Pair((ushort)(Polished0 + 2 * i), "polished_" + New[i].Key,
            (New[i].Key == "conglomerate" ? "Poliertes " : "Polierter ") + New[i].Name, 2.6f, TilePolished0 + i)),
    ];

    private static BlockDef Cut(BlockDef def, string key, string name) => def with { Key = "chiseled_" + key, Name = name + " (gemeißelt)", Render = RenderKind.Chiseled };

    private static ModernKind Pair(ushort first, string key, string name, float hardness, int tile) => new(first, key, name)
    {
        Extra = 2, Render = RenderKind.Opaque, Interactable = false, Hardness = hardness, Material = BlockMaterial.Stone, Tile = tile,
        Tune = (def, n) => n == 0 ? def : Cut(def, key, name),
    };

    /// <summary>Findling wie die alten (<see cref="BlockIds.Erratic0"/>): verwittert, gibt mit der Spitzhacke einen Block seines Gesteins.</summary>
    private static ModernKind Erratic(int rock, bool mossy) => new((ushort)(Erratic0 + 2 * rock + (mossy ? 1 : 0)), $"erratic_{New[rock].Key}{(mossy ? "_mossy" : "")}",
        $"{(mossy ? "Bemooster Findling" : "Findling")} aus {New[rock].Name}")
    {
        Render = RenderKind.Opaque, Interactable = false, Hardness = New[rock].Hardness, Material = BlockMaterial.Stone, Tile = TileRock0 + rock,
        Tune = (def, _) => def with { Drop = (ushort)(Gneiss + 2 * rock), NeedsTool = true, MinTier = BlockRegistry.RockTier },
    };

    /// <summary>Geröll wie das alte (<see cref="BlockIds.Rubble0"/>).</summary>
    private static ModernKind Rubble(int rock) => new((ushort)(Rubble0 + rock), "rubble_" + New[rock].Key, New[rock].Rubble)
    {
        Solid = false, Interactable = false, Hardness = 0.3f, Material = BlockMaterial.Stone, Tile = TileRock0 + rock, Box = _ => (1, 0, 1, 15, 5, 15),
        Tune = (def, _) => def with { Drop = ItemIds.StoneChunk, NeedsSupport = true },
    };

    /// <summary>Lose Steine aus dem Gestein an dieser Stelle von <see cref="All"/>; in allem anderen wie <see cref="BlockIds.LooseStones"/>.</summary>
    private static ModernKind Lying(int rock) => new((ushort)(Loose0 + rock), "loose_stones_" + (rock < Old ? OldKeys[rock] : New[rock - Old].Key),
        "Lose Steine aus " + (rock < Old ? OldNames[rock] : New[rock - Old].Name))
    {
        Render = RenderKind.Pebble, Solid = false, Interactable = false, Hardness = 0.05f, Material = BlockMaterial.None, Tile = TileRock0,
        Tune = (def, _) =>
        {
            int tile = rock < Old ? BlockRegistry.StainedRockTiles[System.Array.IndexOf(BlockRegistry.StainedRocks, All[rock])] : Tile(TileRock0 + rock - Old);
            return def with { Drop = ItemIds.StoneChunk, NeedsSupport = true, TileTop = tile, TileSide = tile, TileBottom = tile };
        },
    };

    /// <summary>Ist das eines der neuen Gesteine (voller Block)? Alle zusammen: <see cref="BlockRegistry.IsRock"/>.</summary>
    public static bool Is(ushort id) => id >= Gneiss && id <= Claystone && (id - Gneiss & 1) == 0 || StoneRocks.IsRaw(id);

    /// <summary>Ist das die gemeißelte Fassung eines neuen Gesteins, seiner Quader oder Platten? Ihr Material ist die Kennung davor.</summary>
    public static bool IsCut(ushort id) => (id >= Gneiss && id < Erratic0 || id >= Ashlar0 && id < Polished0 + 2 * (Grouped - Old)) && (id - Gneiss & 1) != 0 || StoneRocks.IsCut(id) || MoreRocks.IsCut(id);

    /// <summary>Alle vollen Blöcke mit gemeißelter Fassung, für <see cref="Chiseled.Materials"/> (nur anhängen).</summary>
    public static IEnumerable<ushort> Pairs => ((ushort[])[Gneiss, Ashlar0, Polished0]).SelectMany(first => Enumerable.Range(0, Grouped - Old).Select(i => (ushort)(first + 2 * i)));

    public static bool IsErratic(ushort id) => id >= Erratic0 && id < Rubble0 || StoneRocks.IsErratic(id) || MoreRocks.IsErratic(id);

    public static bool IsRubble(ushort id) => id >= Rubble0 && id < Rubble0 + Grouped - Old || StoneRocks.IsRubble(id) || MoreRocks.IsRubble(id);

    /// <summary>Lose Steine eines bestimmten Gesteins; die gewöhnlichen aus Stein sind <see cref="BlockIds.LooseStones"/> und zählen hier nicht.</summary>
    public static bool IsLoose(ushort id) => id > Loose0 && id < Loose0 + Grouped || StoneRocks.IsLoose(id) || MoreRocks.IsLoose(id);

    /// <summary>Lose Steine aus diesem Gestein; was kein Gestein ist, gibt die gewöhnlichen.</summary>
    public static ushort LooseOf(ushort rock) => MoreRocks.IndexOf(rock) is var more and >= 0 ? MoreRocks.Loose(more) : System.Array.IndexOf(All, rock) is var i and > 0 ? i < Grouped ? (ushort)(Loose0 + i) : StoneRocks.Loose(i - Grouped) : BlockIds.LooseStones;

    /// <summary>Gestein loser Steine; die gewöhnlichen sind aus Stein.</summary>
    public static ushort RockOfLoose(ushort id) => MoreRocks.IsLoose(id) ? MoreRocks.All[MoreRocks.RockIn(id)] : StoneRocks.IsLoose(id) ? All[Grouped + id - StoneRocks.Loose0] : IsLoose(id) ? All[id - Loose0] : BlockIds.Stone;

    /// <summary>Liegt nur in der Welt herum und ist selbst kein Gegenstand: Findlinge, Geröll, lose Steine.</summary>
    public static bool IsWorldOnly(ushort id) => IsErratic(id) || IsRubble(id) || IsLoose(id);

    /// <summary>In diesen Gesteinen stecken gleich unter der Erde Feuersteinadern.</summary>
    public static bool HoldsFlint(ushort rock) => rock is BlockIds.Sandstone or BlockIds.Slate or BlockIds.Limestone or Chalk;

    /// <summary>Kalkgestein: lässt sich in der Mühle zu Kalk mahlen und dient dem Hochofen als Zuschlag.</summary>
    public static bool IsLime(ushort rock) => rock is BlockIds.Limestone or Chalk or Marble;

    // ---------------- Kacheln ----------------

    /// <summary>Oberfläche der Gruppe (0–63).</summary>
    internal static int Tile(int k) => Modern.Tile(ModernGroup.Rocks, k);

    /// <summary>Kachel der Abwandlung 1 oder 2; null: keine Kachel der Gruppe oder ohne Abwandlungen.</summary>
    public static int? Variant(int tile, int variant)
    {
        if (StoneRocks.Variant(tile, variant) is { } stone) return stone;
        if (tile >= BlockRegistry.TileRockMoss0) return tile < BlockRegistry.TileRockMossEnd ? tile + variant * (Grouped - Old) : null;
        int k = tile - Tile(0), more = k switch { < 0 => -1, < TileRockMore => TileRockMore, >= TileAshlar0 and < TileAshlarMore => TileAshlarMore, >= TilePolished0 and < TilePolishedMore => TilePolishedMore, _ => -1 };
        return more < 0 ? null : tile - k + more + k % (Grouped - Old) * 2 + variant - 1;
    }

    /// <summary>Wie der Flächenbau die Kachel je Block wenden darf (TextureAtlas.Orientation): Gebändertes liegt waagerecht, Quader wechseln nur das Bild.</summary>
    public static int? Turns(int tile)
    {
        if (StoneRocks.Turns(tile) is { } stone) return stone;
        int k = tile - Tile(0), rock = k % (Grouped - Old);
        bool layered = rock is 0 or 5; // Gneis und Tonstein
        if (tile >= BlockRegistry.TileRockMoss0 && tile < BlockRegistry.TileRockMossEnd)
            return ((tile - BlockRegistry.TileRockMoss0) / (BlockRegistry.MossVariants * (Grouped - Old))) switch { 0 => 1, 1 => 2, _ => (tile - BlockRegistry.TileRockMoss0) % (Grouped - Old) is 0 or 5 ? 1 : 5 };
        return k switch
        {
            < 0 or >= TileEnd => null,
            < TileRockMore or >= TileStain0 and < TileAshlar0 => layered ? 1 : 5,
            >= TileAshlar0 and < TileAshlarMore => 4,
            >= TilePolished0 and < TilePolishedMore => layered ? 1 : 2,
            _ => 0,
        };
    }

    /// <summary>Rohes Gestein behält seine Farbe wie der übrige Naturboden (TextureAtlas.KeepsItsColor).</summary>
    public static bool KeepsColor(int tile) => tile >= BlockRegistry.TileRockMoss0 && tile < BlockRegistry.TileRockMossEnd || tile - Tile(0) is >= TileRock0 and < TileStain0 || StoneRocks.KeepsColor(tile);

    // ---------------- Rezepte und Texte ----------------

    public static IEnumerable<Recipe> Recipes()
    {
        // Quader und polierter Stein wie aus den alten Gesteinen (MasonryItems)
        for (int i = Old; i < Grouped; i++)
        {
            yield return MasonryItems.Polish(2656 + i - Old, i);
            yield return MasonryItems.Cut(2650 + i - Old, i);
        }
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        Gneiss => "Gneis abbauen: helle und dunkle Bänder, liegt mit dem Granit tief unter allen Schichten, in Schild und Hochgebirge bis obenhin. Braucht eine Kupferspitzhacke",
        Marble => "Marmor abbauen: weiß mit grauen Schlieren, zwischen verkipptem Schiefer im Faltengürtel und als Linse im Gneis. Braucht eine Kupferspitzhacke; die Mühle macht Kalk daraus",
        Andesite => "Andesit abbauen: grau mit hellen Kristallen, unter dem Basalt der Vulkanländer. Braucht eine Kupferspitzhacke",
        Chalk => "Kreidefels abbauen: weich und fast weiß, in Schichten der Tafel und der Becken, oft mit Feuerstein. Braucht eine Kupferspitzhacke; die Mühle macht Kalk daraus",
        Conglomerate => "Konglomerat abbauen: gerundete Kiesel, zu Fels verkittet, meist unten in den Schichten von Becken und Tafel. Braucht eine Kupferspitzhacke",
        Claystone => "Tonstein abbauen: rotbraun und dünn geschichtet, in Becken, unter der Tafel und zwischen alten Lavaströmen. Braucht eine Kupferspitzhacke",
        _ => Masonry.RockOf(id) is not null ? MasonryItems.Help(id) : "",
    };
}

public static partial class BlockRegistry
{
    /// <summary>
    /// Kachel zu einem Gestein, Stelle <paramref name="rock"/> in <see cref="StainedRocks"/>: fleckig in Höhlen, unter freiem Himmel verwittert (in
    /// <see cref="MossVariants"/> Abwandlungen) oder bemoost, oben oder an der Seite. Die ersten sechs stehen an ihren alten Stellen, die neuen bei ihrer Gruppe.
    /// </summary>
    public static int StainTile(int rock) => rock >= Rocks.Count ? MoreRocks.StainTile(rock - Rocks.Count) : rock < Rocks.Old ? TileStain0 + rock : rock < Rocks.Grouped ? Rocks.Tile(Rocks.TileStain0 + rock - Rocks.Old) : StoneRocks.StainTile(rock - Rocks.Grouped);

    public static int WeatheredTile(int rock, int variant = 0) => rock >= Rocks.Count ? MoreRocks.WeatheredTile(rock - Rocks.Count, variant) : rock >= Rocks.Grouped ? StoneRocks.WeatheredTile(rock - Rocks.Grouped, variant)
        : variant * 6 + (rock < Rocks.Old ? TileWeathered0 + rock : TileRockMoss0 + 2 * 6 * MossVariants + rock - Rocks.Old);

    public static int MossTile(int rock, bool top) => rock >= Rocks.Count ? MoreRocks.MossTile(rock - Rocks.Count, top) : rock >= Rocks.Grouped ? StoneRocks.MossTile(rock - Rocks.Grouped, top) : rock < Rocks.Old ? (top ? TileMossTop0 : TileMossSide0) + rock : TileRockMoss0 + (top ? 6 * MossVariants : 0) + rock - Rocks.Old;
}
