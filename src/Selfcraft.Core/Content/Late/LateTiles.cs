using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Kacheln der Gruppe „Zweite Ausführungen“: erst die Stoffe (gemalt in <c>TextureAtlas.Late.cs</c>), dahinter Symbole nur für Waffen und Rüstung.
/// Alles andere zeigt im Inventar seinen Körper.
/// </summary>
public static class LateTiles
{
    // Metalle und Steine
    public const int NickelSteel = 0, Titan = 1, TitanBlue = 2, Nickel = 3, Cupronickel = 4, Electrum = 5, LeadBronze = 6, Emerald = 7, Peridot = 8, Sponge = 9, White = 10;

    // Leuchtpilz
    public const int Glow = 11, Jar = 12;

    // Uhr
    public const int Dial = 13;

    // Betten
    public const int Padding = 14, PaddingLit = 15, CapsuleShell = 16, CapsuleGlass = 17, Flock = 18, Tent = 19, TentInner = 20, Screen = 21;

    // Heilmittel
    public const int Fluid = 22, Label = 23, Injector = 24;

    // Boote
    public const int Hypalon = 25, HypalonGrey = 26, Skirt = 27, Hull = 28;

    // Rüstung und Essen
    public const int Diving = 29, DivingSeam = 30, Porthole = 31, DriedJelly = 32;

    /// <summary>So viele Stoffe; dahinter liegen die Symbole.</summary>
    public const int Surfaces = 33;

    /// <summary>Dinge mit gemaltem Symbol. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Icons = [.. Enumerable.Range(LateIds.FirstItem, LateIds.ArmorCount + 4).Select(i => (ushort)i)];

    public static readonly int Count = Surfaces + Icons.Length;

    public static int Tile(int k) => BlockRegistry.TileLate0 + k;

    public static int Icon(ushort item) => Tile(Surfaces + Array.IndexOf(Icons, item));

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileLate0 && tile < BlockRegistry.TileLate0 + Count;

    /// <summary>Kacheln, die selbst leuchten.</summary>
    public static bool Glows(int tile) => tile - BlockRegistry.TileLate0 is Glow or PaddingLit or Screen;
}
