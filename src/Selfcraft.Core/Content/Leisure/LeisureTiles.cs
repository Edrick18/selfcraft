using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die Kacheln des Pakets Leisure (gemalt in <c>TextureAtlas.Leisure.cs</c>). Symbole braucht es keine: Alles steht im Fach als sein Körper.</summary>
public static class LeisureTiles
{
    /// <summary>Mosaik am Beckenboden; Kupfer mit Grünspan, Bronze, Gusseisen; Eis der Brunnen und Figuren; festgedrückter Schnee.</summary>
    public const int Mosaic = 0, Copper = 1, Bronze = 2, Iron = 3, Ice = 4, Snow = 5;

    /// <summary>Hülsenpapier je Farbe der Sternsätze; Schnur mit Pulverseele; Büttenpapier.</summary>
    public const int Wrap = 6, Cord = Wrap + LeisureIds.Colors, Paper = Cord + 1;

    /// <summary>Haut von Frosch, Panzer von Flusskrebs und Strandkrabbe; Zifferblatt der Sonnenuhr; Perlmutt.</summary>
    public const int Frog = Paper + 1, Crayfish = Frog + 1, Crab = Frog + 2, Dial = Frog + 3, Shell = Frog + 4;

    public const int Count = Shell + 1;

    public static int Tile(int k) => BlockRegistry.TileLeisure0 + k;

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileLeisure0 && tile < BlockRegistry.TileLeisure0 + Count;
}
