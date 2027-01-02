using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die Kacheln des Pakets Kiln (gemalt in TextureAtlas.Glassworks.cs). Die Reihenfolge ist frei, sie steckt in keinem Spielstand.</summary>
public static class GlassworksTiles
{
    /// <summary>Polierter Marmor; glühendes Glas von dunkelrot bis hell orange (<see cref="Glassworks.Glow"/> 1 bis 3); verrußter Ziegel; nasser, geriefter Ton je Tonart.</summary>
    public const int Marble = 0, Hot = 1, Soot = 4, Slip = 5;

    /// <summary>Geblasenes Glas je Farbe: die dünne Wand und der dichtere Rand und Boden.</summary>
    public const int Wall = 8, Rim = Wall + KilnIds.Colors, Count = Rim + KilnIds.Colors;

    public static int Tile(int k) => BlockRegistry.TileKilnware0 + k;

    public static int WallOf(int color) => Tile(Wall + (color is > 0 and < KilnIds.Colors ? color : 0));

    public static int RimOf(int color) => Tile(Rim + (color is > 0 and < KilnIds.Colors ? color : 0));

    public static int SlipOf(WorkKind clay) => Tile(Slip + (clay switch { WorkKind.RedClay => 1, WorkKind.FireClay => 2, _ => 0 }));

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileKilnware0 && tile < BlockRegistry.TileKilnware0 + Count;

    public static bool IsGlass(int tile) => tile >= BlockRegistry.TileKilnware0 + Wall && tile < BlockRegistry.TileKilnware0 + Count;

    public static bool Glows(int tile) => tile >= BlockRegistry.TileKilnware0 + Hot && tile < BlockRegistry.TileKilnware0 + Soot;
}
