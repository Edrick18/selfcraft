using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die Kacheln des Pakets Steel: erst die Stoffe (gemalt in <c>TextureAtlas.Steel.cs</c>), dahinter die Symbole, gezeichnet aus den Körpern der Dinge. Ziegel, Ruß und Glut kommen von den Öfen.</summary>
public static class SteelTiles
{
    /// <summary>Mantel und Muffe des Supraleiterkabels; genietetes Kesselblech, Reifen und Auskleidung der Birne.</summary>
    public const int Sheath = 0, SheathBand = 1, Shell = 2, Band = 3, Lining = 4;

    /// <summary>Grauguss, blank bearbeitetes Eisen, verzunderter Guss der Kokillen.</summary>
    public const int Cast = 5, Machined = 6, MoldIron = 7;

    /// <summary>Flüssiges Roheisen, flüssiger Stahl, Schlackenkruste auf dem Bad.</summary>
    public const int Pig = 8, Steel = 9, Crust = 10;

    /// <summary>So viele Stoffe; dahinter liegen die Symbole.</summary>
    public const int Surfaces = 11;

    /// <summary>Dinge, deren Symbol ihr Körper ist. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Icons =
    [
        SteelIds.Cable, SteelIds.Firebox, SteelIds.Hearth, SteelIds.Flue, SteelIds.Stand, SteelIds.Vessel, SteelIds.Mold, SteelIds.Rabble, SteelIds.EmptyLadle, SteelIds.FullLadle,
    ];

    public static readonly int Count = Surfaces + Icons.Length;

    public static int Tile(int k) => BlockRegistry.TileSteel0 + k;

    /// <summary>Kachel des Symbols.</summary>
    public static int Icon(ushort item) => Tile(Surfaces + Array.IndexOf(Icons, item));

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileSteel0 && tile < BlockRegistry.TileSteel0 + Count;

    /// <summary>Flüssiges Metall leuchtet selbst.</summary>
    public static bool Glows(int tile) => tile == Tile(Pig) || tile == Tile(Steel);
}
