using Selfcraft.Core.Content;

namespace Selfcraft.Core.World;

/// <summary>
/// Weitere Kristalle in Höhlen (Vintage Story: crystal-*): Zu den gewöhnlichen Gruppen kommen je Art ein großer Kristall, eine große Gruppe und kleine
/// Kristalle, dazu Olivin. Anders als die gewöhnlichen Gruppen, die in Stücke zerfallen, nimmt man diese im Ganzen mit und stellt oder hängt sie auf.
/// </summary>
public static class MoreCrystals
{
    private const ushort First = BlockIds.MoreFrom + 500;

    public const int Quartz = 0, Rose = 1, Smoky = 2, Amethyst = 3, Olivine = 4, Types = 5;

    /// <summary>Die gewöhnliche Gruppe (nur Olivin, die anderen gab es schon), ein großer Kristall, eine große Gruppe, kleine.</summary>
    public const int Cluster = 0, Large = 1, Big = 2, Small = 3, Forms = 4;

    public static ushort Id(int type, int form, bool hanging) => (ushort)(First + type * 8 + form * 2 + (hanging ? 1 : 0));

    public static bool Is(ushort id) => id >= First && id < First + Types * 8 && ((id - First) % 8 >= 2 || id - First >= Olivine * 8);

    public static int TypeOf(ushort id) => (id - First) / 8;
    public static int FormOf(ushort id) => (id - First) % 8 / 2;
    public static bool Hangs(ushort id) => Is(id) && (id - First) % 2 == 1;

    /// <summary>Als Gegenstand gibt es nur die stehende Fassung.</summary>
    public static ushort ItemOf(ushort id) => Hangs(id) ? (ushort)(id - 1) : id;

    /// <summary>An eine Decke gesetzt hängt der Kristall.</summary>
    public static ushort Placed(ushort id, bool ceiling) => Is(id) ? (ushort)(ItemOf(id) + (ceiling ? 1 : 0)) : id;

    /// <summary>Die Art einer der gewöhnlichen Gruppen.</summary>
    private static int KindOf(ushort cluster) => cluster is BlockIds.Amethyst or BlockIds.AmethystHanging ? Amethyst
        : GlazeIds.IsRoseCrystal(cluster) ? Rose : GlazeIds.IsCrystal(cluster) ? Smoky : Quartz;

    /// <summary>In einem Nest steht an manchen Stellen statt der gewöhnlichen Gruppe eine andere Form (<paramref name="roll"/> 0 bis 1).</summary>
    public static ushort Grown(ushort cluster, bool hanging, double roll)
    {
        int form = roll < 0.05 ? Large : roll < 0.15 ? Big : roll < 0.35 ? Small : Cluster;
        return form == Cluster ? cluster : Id(KindOf(cluster), form, hanging);
    }

    // ---------------- Kacheln und Blöcke ----------------

    /// <summary>Nur der Olivin braucht ein eigenes Bild.</summary>
    public const int TileCount = 1;

    public static int Tile(int type) => type switch
    {
        Rose or Smoky => DecoPack.CrystalTile(type == Rose ? GlazeIds.RoseCrystal : GlazeIds.SmokyCrystal),
        Amethyst => BlockRegistry.TileCrystalAmethyst,
        Olivine => MoreBlocks.Tile(MoreBlocks.TileCrystal),
        _ => BlockRegistry.TileCrystalQuartz,
    };

    /// <summary>Die Flächen aller Arten: durchscheinend gezeichnet, mit hellen Kanten (<c>BlockMaterials.Glass</c>).</summary>
    public static int[] AllTiles => [.. Enumerable.Range(0, Types).Select(Tile)];

    private static readonly (string Key, string Name)[] Names =
        [("quartz", "Quarz"), ("rose_quartz", "Rosenquarz"), ("smoky_quartz", "Rauchquarz"), ("amethyst", "Amethyst"), ("olivine", "Olivin")];

    private static string NameOf(int type, int form) => form switch
    {
        Large => $"Großer {Names[type].Name}kristall",
        Big => $"Große {Names[type].Name}gruppe",
        Small => $"Kleine {Names[type].Name}kristalle",
        _ => $"{Names[type].Name}kristalle",
    };

    internal static IEnumerable<BlockDef> Defs()
    {
        string[] forms = ["cluster", "large", "big_cluster", "small"];
        (byte Side, byte Tall)[] size = [(2, 12), (4, 16), (1, 15), (3, 6)];
        for (int type = 0; type < Types; type++)
        for (int form = type == Olivine ? 0 : 1; form < Forms; form++)
        for (int hang = 0; hang < 2; hang++)
        {
            int tile = Tile(type);
            var (side, tall) = size[form];
            byte far = (byte)(16 - side);
            yield return new BlockDef(Id(type, form, hang == 1), $"crystal_{Names[type].Key}_{forms[form]}{(hang == 1 ? "_hanging" : "")}", NameOf(type, form), RenderKind.Model, false,
                form == Small ? 0.4f : 0.6f, Id(type, form, false), tile, tile, tile)
            {
                Material = BlockMaterial.Stone, LightEmission = BlockRegistry.CrystalLight,
                Box = hang == 1 ? (side, (byte)(16 - tall), side, far, (byte)16, far) : (side, (byte)0, side, far, tall, far),
            };
        }
    }

    internal static string? Source(ushort id) => !Is(id) ? null
        : TypeOf(id) == Olivine ? "Wächst tief in Höhlen, wo Basalt oder Peridotit der Fels ist; bleibt beim Abbauen ganz. Man stellt ihn auf oder hängt ihn an die Decke"
        : "Wächst tief in Höhlen zwischen den gewöhnlichen Kristallen; bleibt beim Abbauen ganz. Man stellt ihn auf oder hängt ihn an die Decke";
}
