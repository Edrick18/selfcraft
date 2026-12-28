using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Bauen und Deko: Travertin und Tuff (Vintage Story, <c>worldproperties/block/rockwithdeposit</c>), die letzten beiden in <see cref="Rocks.All"/>
/// (ab <see cref="Rocks.Grouped"/>). Ihre Blöcke stehen im Bereich des Pakets (19000–19019) und nicht in der Gruppe <see cref="ModernGroup.Rocks"/>;
/// <see cref="Rocks"/>, <see cref="Masonry"/> und die Findlinge fragen hier nach.
/// </summary>
public static class StoneRocks
{
    public const int Count = 2;

    /// <summary>Erste Kennung; dieselbe wie <see cref="ContentPack.FirstBlock"/> des Pakets (ein Test prüft es).</summary>
    public const ushort First = 19000;

    /// <summary>Je voller Block gleich dahinter seine gemeißelte Fassung.</summary>
    public const ushort Travertine = First, Tuff = First + 2;

    /// <summary>Findlinge je kahl und bemoost, Geröll, lose Steine, Quader und polierte Platten (je mit gemeißelter Fassung).</summary>
    public const ushort Erratic0 = First + 4, Rubble0 = First + 8, Loose0 = First + 10, Ashlar0 = First + 12, Polished0 = First + 16, End = First + 20;

    public static readonly string[] Keys = ["travertine", "tuff"];
    public static readonly string[] Names = ["Travertin", "Tuff"];

    public static ushort Rock(int i) => (ushort)(First + 2 * i);
    public static ushort Erratic(int i, bool mossy) => (ushort)(Erratic0 + 2 * i + (mossy ? 1 : 0));
    public static ushort Rubble(int i) => (ushort)(Rubble0 + i);
    public static ushort Loose(int i) => (ushort)(Loose0 + i);
    public static ushort Ashlar(int i) => (ushort)(Ashlar0 + 2 * i);
    public static ushort Polished(int i) => (ushort)(Polished0 + 2 * i);

    public static bool IsRaw(ushort id) => id is Travertine or Tuff;

    public static bool IsCut(ushort id) => (id >= First && id < Erratic0 || id >= Ashlar0 && id < End) && (id - First) % 2 != 0;

    public static bool IsErratic(ushort id) => id >= Erratic0 && id < Rubble0;
    public static bool IsRubble(ushort id) => id >= Rubble0 && id < Loose0;
    public static bool IsLoose(ushort id) => id >= Loose0 && id < Ashlar0;

    /// <summary>Volle Blöcke mit gemeißelter Fassung, für <see cref="Chiseled.Materials"/> (nur anhängen).</summary>
    public static IEnumerable<ushort> Pairs => [Travertine, Tuff, Ashlar(0), Ashlar(1), Polished(0), Polished(1)];

    /// <summary>Stelle des Gesteins in <see cref="Rocks.All"/>, wenn der Block Quader oder polierte Platte daraus ist; auch gemeißelt.</summary>
    public static int? RockOf(ushort id) => id >= Ashlar0 && id < End ? Rocks.Grouped + (id - Ashlar0) / 2 % Count : null;

    public static bool IsPolished(ushort id) => id >= Polished0 && id < End;

    // ---------------- Kacheln (die ersten des Pakets) ----------------

    // je Gestein: roh (und zwei Abwandlungen), fleckig in Höhlen, Quader und polierte Platte (je zwei Abwandlungen),
    // Moos an der Seite, oben und verwittert (je drei Abwandlungen: [Art][Abwandlung][Gestein]); dahinter die Metallblöcke
    public const int TileRaw0 = 0, TileRawMore = 2, TileStain0 = 6, TileAshlar0 = 8, TileAshlarMore = 10, TilePolished0 = 14, TilePolishedMore = 16,
        TileMoss0 = 20, TileMossEnd = TileMoss0 + 3 * 3 * Count;

    /// <summary>Kachel des Pakets an der Stelle <paramref name="k"/>.</summary>
    public static int Tile(int k) => BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Deco) + k;

    public static int RawTile(int i) => Tile(TileRaw0 + i);
    public static int StainTile(int i) => Tile(TileStain0 + i);
    public static int AshlarTile(int i) => Tile(TileAshlar0 + i);
    public static int PolishedTile(int i) => Tile(TilePolished0 + i);
    public static int MossTile(int i, bool top) => Tile(TileMoss0 + (top ? 3 * Count : 0) + i);
    public static int WeatheredTile(int i, int variant) => Tile(TileMoss0 + 2 * 3 * Count + variant * Count + i);

    /// <summary>Abwandlung 1 oder 2 einer Kachel des Pakets; null: keine Kachel des Pakets.</summary>
    public static int? Variant(int tile, int variant)
    {
        int k = tile - Tile(0);
        if (k < 0 || k >= StoneMetals.TileEnd) return null;
        int more = k < TileRawMore ? TileRawMore + k * Count
            : k >= TileAshlar0 && k < TileAshlarMore ? TileAshlarMore + (k - TileAshlar0) * Count
            : k >= TilePolished0 && k < TilePolishedMore ? TilePolishedMore + (k - TilePolished0) * Count : -1;
        if (more >= 0) return Tile(more + variant - 1);
        bool moss = k >= TileMoss0 && k < TileMossEnd && (k - TileMoss0) % (3 * Count) < Count; // die erste Abwandlung
        return moss ? tile + variant * Count : tile;
    }

    /// <summary>Wie der Flächenbau die Kachel wenden darf (<see cref="Rocks.Turns"/>): Travertin ist gebändert und bleibt liegen.</summary>
    public static int? Turns(int tile)
    {
        int k = tile - Tile(0);
        if (k < 0 || k >= StoneMetals.TileEnd) return null;
        if (k >= TileMossEnd) return 0; // Metallblöcke
        if (k >= TileMoss0)
            return ((k - TileMoss0) / (3 * Count)) switch { 0 => 1, 1 => 2, _ => k % Count == 0 ? 1 : 5 };
        bool travertine = k % Count == 0;
        return k switch
        {
            < TileAshlar0 => travertine ? 1 : 5,
            < TilePolished0 => 4,
            _ => travertine ? 1 : 2,
        };
    }

    /// <summary>Rohes Gestein, Moos und Metall behalten ihre Farbe (<see cref="Rocks.KeepsColor"/>).</summary>
    public static bool KeepsColor(int tile) => tile - Tile(0) is var k && (k >= 0 && k < TileStain0 || k >= TileMoss0 && k < StoneMetals.TileEnd);
}
