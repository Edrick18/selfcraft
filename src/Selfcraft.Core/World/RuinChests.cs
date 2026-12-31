using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

/// <summary>
/// Alte Truhen in Bauwerken der Welt: zwölf Blöcke (je Epoche eine gewöhnliche und eine reiche, <see cref="BlockIds.RuinChestFrom"/>).
/// Sie sehen verwittert aus, tragen die Güte ihrer Beute in der Kennung und werden beim ersten Öffnen (oder Zerschlagen) gefüllt;
/// beim Öffnen wird sie zur gewöhnlichen Truhe (<see cref="BlockIds.Chest"/>), die ihren Inhalt behält.
/// </summary>
public static class RuinChests
{
    public const int EpochCount = 6, Count = EpochCount * 2;

    /// <summary>Die Epochen, aus denen es Bauwerke und alte Truhen gibt. Strom und Moderne sind zu jung für Ruinen.</summary>
    public static IEnumerable<Epoch> Epochs => Enum.GetValues<Epoch>().Take(EpochCount);

    public static bool Is(ushort id) => id >= BlockIds.RuinChestFrom && id < BlockIds.RuinChestFrom + Count;

    /// <summary>Die Truhe dieser Epoche. Weit draußen reicht die Epoche über die letzte mit Truhen hinaus: Dort steht die jüngste.</summary>
    public static ushort Id(Epoch epoch, bool rich) => (ushort)(BlockIds.RuinChestFrom + System.Math.Min((int)epoch, EpochCount - 1) * 2 + (rich ? 1 : 0));

    public static Epoch EpochOf(ushort id) => (Epoch)((id - BlockIds.RuinChestFrom) / 2);

    public static bool RichOf(ushort id) => (id - BlockIds.RuinChestFrom) % 2 == 1;

    // ---------------- Aussehen: vier Kacheln je Epoche, dahinter ein Symbol je Block (TextureAtlas.RuinChests.cs) ----------------

    public const int TilesPerEpoch = 4;

    /// <summary>Wandbohlen der Epoche (bei Stein gespaltene Stämme, bei der Industrie Stahlblech).</summary>
    public static int WallTile(Epoch epoch) => BlockRegistry.TileRuin0 + (int)epoch * TilesPerEpoch;

    public static int LidTile(Epoch epoch) => WallTile(epoch) + 1;

    /// <summary>Das Band: Fell, Kupfer, Bronze, Eisen, genietetes Eisen, Stahlwinkel.</summary>
    public static int BandTile(Epoch epoch) => WallTile(epoch) + 2;

    /// <summary>Der blanke Beschlag der reichen Truhe (Knochenplatte, Messing, Gold, Siegel, Zahnrad, Stern).</summary>
    public static int FittingTile(Epoch epoch) => WallTile(epoch) + 3;

    public static int IconTile(ushort id) => BlockRegistry.TileRuinIcon0 + (id - BlockIds.RuinChestFrom);

    // ---------------- Nachschlagewerk ----------------

    /// <summary>Die eine Alte Truhe, die im Nachschlagewerk eine Seite hat (Steinzeit, gewöhnlich); alle zwölf führen dorthin.</summary>
    public const ushort PageItem = BlockIds.RuinChestFrom;

    public static string EpochName(Epoch epoch) => epoch switch
    {
        Epoch.Stone => "Steinzeit",
        Epoch.Copper => "Kupferzeit",
        Epoch.Bronze => "Bronzezeit",
        Epoch.Iron => "Eisenzeit",
        Epoch.Mechanics => "Zeit der Mechanik",
        Epoch.Electric => "Zeit des Stroms",
        Epoch.Modern => "Moderne",
        _ => "Industriezeit",
    };
}
