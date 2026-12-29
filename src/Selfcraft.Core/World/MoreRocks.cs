using Selfcraft.Core.Content;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Die Gesteine neben <see cref="Rocks.All"/>: die acht aus dem Paket Erze, dazu Schieferton und Schlackegestein (Vintage Story: shale, scoria). Hier steht,
/// was ihnen dort fehlte: Findlinge, Geröll, lose Steine, Quader und polierte Platten. Hinter den bearbeiteten und den beiden neuen Gesteinen steht
/// wie überall die gemeißelte Fassung. Kennungen ab <see cref="BlockIds.MoreFrom"/>, nie umnummerieren.
/// </summary>
public static class MoreRocks
{
    public const ushort Shale = BlockIds.MoreFrom, Scoria = BlockIds.MoreFrom + 2;

    private const ushort Erratic0 = BlockIds.MoreFrom + 10, Rubble0 = BlockIds.MoreFrom + 30, Loose0 = BlockIds.MoreFrom + 40,
        Ashlar0 = BlockIds.MoreFrom + 60, Polished0 = BlockIds.MoreFrom + 80;

    /// <summary>
    /// Feste Reihenfolge: erst die mit Quadern und Platten (<see cref="Ashlars"/>), dann die, die es wie in Vintage Story nur poliert gibt
    /// (<see cref="Polishes"/>), zuletzt Schlackegestein, das sich nicht bearbeiten lässt.
    /// </summary>
    public static readonly ushort[] All = [OreIds.Chert, OreIds.Phyllite, OreIds.Peridotite, OreIds.BauxiteRock, OreIds.Suevite, Shale,
        OreIds.Kimberlite, OreIds.RedMarble, OreIds.GreenMarble, Scoria];

    public const int Count = 10, Ashlars = 6, Polishes = 9;

    /// <summary>Stelle des Schiefertons in <see cref="All"/>.</summary>
    public const int ShaleAt = 5, ScoriaAt = 9;

    private static readonly (string Key, string Name, string Of, string Rubble, float Hardness)[] Names =
    [
        ("chert", "Hornstein", "Hornstein", "Hornsteingeröll", 2.2f), ("phyllite", "Phyllit", "Phyllit", "Phyllitgeröll", 1.8f),
        ("peridotite", "Peridotit", "Peridotit", "Peridotitgeröll", 2.6f), ("bauxite", "Bauxit", "Bauxit", "Bauxitgeröll", 1.8f),
        ("suevite", "Suevit", "Suevit", "Suevitgeröll", 2.0f), ("shale", "Schieferton", "Schieferton", "Schiefertongeröll", 1.5f),
        ("kimberlite", "Kimberlit", "Kimberlit", "Kimberlitgeröll", 2.6f), ("red_marble", "Roter Marmor", "rotem Marmor", "Geröll aus rotem Marmor", 2.0f),
        ("green_marble", "Grüner Marmor", "grünem Marmor", "Geröll aus grünem Marmor", 2.0f), ("scoria", "Schlackegestein", "Schlackegestein", "Schlackegeröll", 1.6f),
    ];

    /// <summary>Name nach „aus“ („Quadermauer aus rotem Marmor“).</summary>
    public static string Of(int i) => Names[i].Of;

    public static string Name(int i) => Names[i].Name;

    /// <summary>Stelle eines Gesteins in <see cref="All"/>, sonst −1.</summary>
    public static int IndexOf(ushort rock) => System.Array.IndexOf(All, rock);

    public static bool Is(ushort id) => id is Shale or Scoria;

    public static ushort Erratic(int i, bool mossy) => (ushort)(Erratic0 + 2 * i + (mossy ? 1 : 0));
    public static ushort Rubble(int i) => (ushort)(Rubble0 + i);
    public static ushort Loose(int i) => (ushort)(Loose0 + i);
    public static ushort Ashlar(int i) => (ushort)(Ashlar0 + 2 * i);
    public static ushort Polished(int i) => (ushort)(Polished0 + 2 * i);

    public static bool IsErratic(ushort id) => id >= Erratic0 && id < Erratic0 + 2 * Count;
    public static bool IsRubble(ushort id) => id >= Rubble0 && id < Rubble0 + Count;
    public static bool IsLoose(ushort id) => id >= Loose0 && id < Loose0 + Count;
    public static bool IsPolished(ushort id) => id >= Polished0 && id < Polished0 + 2 * Polishes;
    private static bool IsAshlar(ushort id) => id >= Ashlar0 && id < Ashlar0 + 2 * Ashlars;

    /// <summary>Stelle in <see cref="All"/> von Findling, Geröll, losen Steinen, Quadern oder Platten; −1 für alles andere.</summary>
    public static int RockIn(ushort id) => IsErratic(id) ? (id - Erratic0) / 2 : IsRubble(id) ? id - Rubble0 : IsLoose(id) ? id - Loose0
        : IsAshlar(id) ? (id - Ashlar0) / 2 : IsPolished(id) ? (id - Polished0) / 2 : -1;

    /// <summary>Quader oder polierte Platte, auch gemeißelt: Stelle des Gesteins in <see cref="Masonry.Rocks"/>.</summary>
    public static int? RockOf(ushort id) => IsAshlar(id) || IsPolished(id) ? Rocks.Count + RockIn(id) : null;

    public static bool IsCut(ushort id) => id is Shale + 1 or Scoria + 1 || (IsAshlar(id) || IsPolished(id)) && id % 2 == 1;

    /// <summary>Alle vollen Blöcke mit gemeißelter Fassung, für <see cref="Chiseled.Materials"/> (nur anhängen).</summary>
    public static IEnumerable<ushort> Pairs => [Shale, Scoria, .. Enumerable.Range(0, Ashlars).Select(Ashlar), .. Enumerable.Range(0, Polishes).Select(Polished)];

    // ---------------- Kacheln ----------------

    /// <summary>Jedes Bild mit drei Abwandlungen hintereinander, zuletzt die fleckigen für Höhlen (je nur eins).</summary>
    public const int Looks = 3;

    private const int TileRaw = 0, TileAshlar = TileRaw + 2, TilePolished = TileAshlar + Ashlars, TileShaleWalls = TilePolished + Polishes, TileOld = TileShaleWalls + 3,
        TileMossSide = TileOld + 3 * Ashlars, TileMossTop = TileMossSide + Count, TileBare = TileMossTop + Count, TileLooks = TileBare + Count;

    public const int TileStain = TileLooks * Looks, TileCount = TileStain + Count;

    private static int Tile(int k) => MoreBlocks.Tile(MoreBlocks.TileRocks + k);

    public static int RawTile(int i) => i == ShaleAt ? Tile(TileRaw * Looks) : i == ScoriaAt ? Tile((TileRaw + 1) * Looks) : BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Ores) + OreTiles.Rock0 + All[i] - OreIds.Chert;
    public static int AshlarTile(int i) => Tile((TileAshlar + i) * Looks);
    public static int PolishedTile(int i) => Tile((TilePolished + i) * Looks);

    /// <summary>Trockenmauer (0), Bruchstein (1) und Fächerpflaster (2) aus Schieferton.</summary>
    public static int ShaleWallTile(int kind) => Tile((TileShaleWalls + kind) * Looks);

    /// <summary>Rissige (0) und verwitterte Quader (1), verwitterte Platte (2).</summary>
    public static int OldTile(int kind, int i) => Tile((TileOld + kind * Ashlars + i) * Looks);

    public static int MossTile(int i, bool top) => Tile(((top ? TileMossTop : TileMossSide) + i) * Looks);
    public static int WeatheredTile(int i, int variant) => Tile((TileBare + i) * Looks + variant);
    public static int StainTile(int i) => Tile(TileStain + i);

    /// <summary>Gebändertes Gestein bleibt liegen: Phyllit und Schieferton.</summary>
    private static bool Bedded(int i) => i is 1 or ShaleAt;

    /// <summary>Wie der Flächenbau die Kachel <paramref name="k"/> der Gruppe wenden darf (TextureAtlas.Orientation).</summary>
    internal static int Turns(int k)
    {
        if (k >= TileStain) return Bedded(k - TileStain) ? 1 : 5;
        k /= Looks;
        return k switch
        {
            TileRaw => 1,
            < TileAshlar => 5,
            < TilePolished => 4,
            < TileShaleWalls => Bedded(k - TilePolished) ? 1 : 2,
            < TileOld + 2 * Ashlars => 4,
            < TileMossSide => Bedded(k - TileOld - 2 * Ashlars) ? 1 : 2,
            < TileMossTop => 1,
            < TileBare => 2,
            _ => Bedded(k - TileBare) ? 1 : 5,
        };
    }

    /// <summary>Rohes Gestein, Moos und die Mauern aus schon gedämpften Steinen behalten ihre Farbe (TextureAtlas.KeepsItsColor).</summary>
    internal static bool KeepsColor(int k) => k < TileAshlar * Looks || k >= TileShaleWalls * Looks && k < TileOld * Looks || k >= TileMossSide * Looks && k < TileStain;

    /// <summary>Was die Kachel <paramref name="k"/> zeigt: Art, Gestein (Stelle in <see cref="All"/>) und Abwandlung.</summary>
    internal static (Look Kind, int Rock, int Variant) LookOf(int k)
    {
        if (k >= TileStain) return (Look.Stain, k - TileStain, 0);
        int v = k % Looks;
        k /= Looks;
        return k switch
        {
            < TileAshlar => (Look.Raw, k == 0 ? ShaleAt : ScoriaAt, v),
            < TilePolished => (Look.Ashlar, k - TileAshlar, v),
            < TileShaleWalls => (Look.Polished, k - TilePolished, v),
            < TileOld => (Look.Dry + (k - TileShaleWalls), ShaleAt, v),
            < TileMossSide => (Look.Cracked + (k - TileOld) / Ashlars, (k - TileOld) % Ashlars, v),
            _ => (Look.MossSide + (k - TileMossSide) / Count, (k - TileMossSide) % Count, v),
        };
    }

    internal enum Look { Raw, Ashlar, Polished, Dry, Cobble, Fan, Cracked, Aged, AgedPolished, MossSide, MossTop, Bare, Stain }

    // ---------------- Blöcke ----------------

    internal static IEnumerable<BlockDef> Defs()
    {
        static BlockDef Full(ushort id, string key, string name, float hard, int tile) => new(id, key, name, RenderKind.Opaque, true, hard, id, tile, tile, tile)
            { Material = BlockMaterial.Stone };
        static IEnumerable<BlockDef> Pair(BlockDef full) => [full, full with
        {
            Id = (ushort)(full.Id + 1), Key = "chiseled_" + full.Key, Name = full.Name + " (gemeißelt)", Render = RenderKind.Chiseled,
        }];

        foreach (int i in (int[])[ShaleAt, ScoriaAt])
            foreach (var def in Pair(Full(All[i], Names[i].Key, Names[i].Name, Names[i].Hardness, RawTile(i)) with { NeedsTool = true, MinTier = BlockRegistry.RockTier }))
                yield return def;
        for (int i = 0; i < Count; i++)
            foreach (bool mossy in (bool[])[false, true]) // wie die anderen Findlinge: mit der Spitzhacke ein Block Gestein
                yield return Full(Erratic(i, mossy), $"erratic_{Names[i].Key}{(mossy ? "_mossy" : "")}", $"{(mossy ? "Bemooster Findling" : "Findling")} aus {Names[i].Of}",
                    Names[i].Hardness, RawTile(i)) with { Drop = All[i] == OreIds.BauxiteRock ? OreIds.Bauxite : All[i], NeedsTool = true, MinTier = BlockRegistry.RockTier };
        for (int i = 0; i < Count; i++)
            yield return new BlockDef(Rubble(i), "rubble_" + Names[i].Key, Names[i].Rubble, RenderKind.Model, false, 0.3f, ItemIds.StoneChunk, RawTile(i), RawTile(i), RawTile(i))
                { Material = BlockMaterial.Stone, NeedsSupport = true, Box = (1, 0, 1, 15, 5, 15) };
        for (int i = 0; i < Count; i++)
            yield return new BlockDef(Loose(i), "loose_stones_" + Names[i].Key, "Lose Steine aus " + Names[i].Of, RenderKind.Pebble, false, 0.05f, ItemIds.StoneChunk,
                RawTile(i), RawTile(i), RawTile(i)) { NeedsSupport = true };
        for (int i = 0; i < Ashlars; i++)
            foreach (var def in Pair(Full(Ashlar(i), "ashlar_" + Names[i].Key, "Quadermauer aus " + Names[i].Of, 2.6f, AshlarTile(i)))) yield return def;
        for (int i = 0; i < Polishes; i++)
            foreach (var def in Pair(Full(Polished(i), "polished_" + Names[i].Key, "Polierter " + Names[i].Name.Replace("Roter", "roter").Replace("Grüner", "grüner"), 2.6f, PolishedTile(i)))) yield return def;
    }

    // ---------------- Rezepte und Texte ----------------

    /// <summary>Rezepte ab <see cref="MoreBlocks.FirstRecipe"/>: 0–8 polieren, 10–15 Quader, 20–29 Steinanker.</summary>
    internal static IEnumerable<Recipe> Recipes()
    {
        for (int i = 0; i < Polishes; i++)
        {
            var polish = MasonryItems.Polish(MoreBlocks.FirstRecipe + i, Rocks.Count + i);
            // Aus Bauxitgestein bricht nie ein ganzer Block, dort sind es zwei Bauxit (wie in Paket Masonry)
            yield return All[i] == OreIds.BauxiteRock ? polish with { Inputs = [OreIds.Bauxite], Amounts = [2] } : polish;
        }
        for (int i = 0; i < Ashlars; i++) yield return MasonryItems.Cut(MoreBlocks.FirstRecipe + 10 + i, Rocks.Count + i);
        for (int i = 0; i < Count; i++) // jedes Gestein gibt den Steinanker
            if (All[i] != OreIds.BauxiteRock) yield return Content.Thrown.ThrownItems.AnchorRecipe(MoreBlocks.FirstRecipe + 20 + i, All[i]);
    }

    /// <summary>Wo man es findet und was es ist.</summary>
    internal static string? Source(ushort id) => id switch
    {
        Shale => "Schieferton abbauen: dunkel, olivgrau und in dünne Blätter gespalten, in weiten Lagen im Tonstein, Schiefer, Kalkstein und Sandstein. Braucht eine Kupferspitzhacke",
        Scoria => "Schlackegestein abbauen: rostrote, löchrige Lava im Basalt und Andesit der Vulkanländer. Braucht eine Kupferspitzhacke. Lässt sich nicht schleifen, aber meißeln",
        _ => RockOf(id) is not null && !IsCut(id) ? MasonryItems.Help(id) : null,
    };
}
