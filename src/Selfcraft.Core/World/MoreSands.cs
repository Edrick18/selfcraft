using Selfcraft.Core.Content;

namespace Selfcraft.Core.World;

/// <summary>
/// Sand und Kies je Gestein (Vintage Story: sand-*, gravel-*): Er hat Farbe und Körner des Felsens, der darunter liegt. Der gewöhnliche Sand und Kies
/// (<see cref="BlockIds.Sand"/>, <see cref="BlockIds.Gravel"/>) bleibt für Aufgeschüttetes und wo Stein oder Travertin liegt. Alles, was Sand braucht
/// oder Sand erkennt, fragt <see cref="IsSand"/> und <see cref="IsGravel"/> und nimmt so jede Sorte.
/// </summary>
public static class MoreSands
{
    private const ushort Sand0 = BlockIds.MoreFrom + 200, Gravel0 = BlockIds.MoreFrom + 220;

    /// <summary>Feste Reihenfolge der Gesteine, nur hinten anfügen.</summary>
    public static readonly ushort[] Kinds =
    [
        BlockIds.Granite, BlockIds.Limestone, BlockIds.Sandstone, BlockIds.Slate, BlockIds.Basalt, Rocks.Gneiss, Rocks.Marble, Rocks.Andesite, Rocks.Chalk,
        Rocks.Conglomerate, Rocks.Claystone, OreIds.Chert, OreIds.Phyllite, OreIds.Peridotite, OreIds.BauxiteRock, MoreRocks.Shale,
    ];

    public const int Count = 16;

    private static readonly (string Key, string Of)[] Names =
    [
        ("granite", "Granit"), ("limestone", "Kalkstein"), ("sandstone", "Sandstein"), ("slate", "Schiefer"), ("basalt", "Basalt"), ("gneiss", "Gneis"),
        ("marble", "Marmor"), ("andesite", "Andesit"), ("chalk", "Kreide"), ("conglomerate", "Konglomerat"), ("claystone", "Tonstein"), ("chert", "Hornstein"),
        ("phyllite", "Phyllit"), ("peridotite", "Peridotit"), ("bauxite", "Bauxit"), ("shale", "Schieferton"),
    ];

    public static ushort Sand(int kind) => (ushort)(Sand0 + kind);
    public static ushort Gravel(int kind) => (ushort)(Gravel0 + kind);

    /// <summary>Sand jeder Sorte, auch der gewöhnliche. Steiniger Sand zählt nicht dazu, er zerfällt erst beim Abbauen.</summary>
    public static bool IsSand(ushort id) => id == BlockIds.Sand || id >= Sand0 && id < Sand0 + Count;

    /// <summary>Kies jeder Sorte, auch der gewöhnliche und der schmutzige (<see cref="MoreEarth"/>).</summary>
    public static bool IsGravel(ushort id) => id == BlockIds.Gravel || id >= Gravel0 && id < Gravel0 + Count || MoreEarth.IsDirtyGravel(id);

    /// <summary>Sauberer Kies, wie ihn Rezepte und Waschpfanne wollen.</summary>
    public static bool IsCleanGravel(ushort id) => id == BlockIds.Gravel || id >= Gravel0 && id < Gravel0 + Count;

    public static bool Is(ushort id) => id >= Sand0 && id < Gravel0 + Count && (id < Sand0 + Count || id >= Gravel0);

    /// <summary>Alle Sorten, der gewöhnliche zuerst.</summary>
    public static IEnumerable<ushort> Sands => [BlockIds.Sand, .. Enumerable.Range(0, Count).Select(Sand)];

    public static IEnumerable<ushort> Gravels => [BlockIds.Gravel, .. Enumerable.Range(0, Count).Select(Gravel)];

    /// <summary>Stelle des Gesteins in <see cref="Kinds"/>; −1: aus ihm gibt es keinen eigenen Sand.</summary>
    public static int KindOf(ushort rock) => System.Array.IndexOf(Kinds, rock);

    /// <summary>Gestein einer Sorte; 0 beim gewöhnlichen.</summary>
    public static ushort RockOf(ushort id) => !Is(id) ? (ushort)0 : Kinds[id < Gravel0 ? id - Sand0 : id - Gravel0];

    /// <summary>
    /// Der Boden <paramref name="id"/> in der Sorte <paramref name="kind"/>: Sand und Kies wechseln die Sorte; steiniger Sand ist gelb wie der gewöhnliche und
    /// passt nur zu hellem Gestein, über dunklem liegt dort dessen Kies. Alles andere bleibt.
    /// </summary>
    public static ushort Localized(ushort id, int kind) => kind < 0 ? id : id switch
    {
        BlockIds.Sand => Sand(kind),
        BlockIds.Gravel => Gravel(kind),
        BlockIds.StonySand when !Pale(kind) => Gravel(kind),
        _ => id,
    };

    /// <summary>So hell und gelblich, dass gewöhnlicher Sand daneben nicht auffällt?</summary>
    public static bool Pale(int kind) => Kinds[kind] is BlockIds.Limestone or BlockIds.Sandstone or Rocks.Conglomerate or Rocks.Chalk or Rocks.Marble or BlockIds.Granite;

    // ---------------- Kacheln und Blöcke ----------------

    public const int Looks = 3, TileCount = 2 * Count * Looks;

    public static int Tile(int kind, bool gravel) => MoreBlocks.Tile(MoreBlocks.TileSands + ((gravel ? Count : 0) + kind) * Looks);

    internal static IEnumerable<BlockDef> Defs()
    {
        for (int g = 0; g < 2; g++)
        for (int i = 0; i < Count; i++)
        {
            ushort id = g == 0 ? Sand(i) : Gravel(i);
            int tile = Tile(i, g == 1);
            yield return new BlockDef(id, (g == 0 ? "sand_" : "gravel_") + Names[i].Key, Names[i].Of + (g == 0 ? "sand" : "kies"), RenderKind.Opaque, true, g == 0 ? 0.5f : 0.7f, id, tile, tile, tile)
                { Material = BlockMaterial.Soil };
        }
    }

    internal static string? Source(ushort id) => !Is(id) ? null
        : id < Gravel0 ? $"Liegt an Ufern, am Grund und in Wüsten, wo {Names[id - Sand0].Of} der Fels ist. Taugt überall, wo Sand gebraucht wird"
        : $"Liegt in Flüssen, Seen, Höhlen und in der Tundra, wo {Names[id - Gravel0].Of} der Fels ist. Taugt überall, wo Kies gebraucht wird";
}
