using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Die Kacheln des Pakets Games (gemalt in <c>TextureAtlas.Games.cs</c>).</summary>
public static class GameTiles
{
    /// <summary>Hölzer der Figuren und Bretter: heller Ahorn, dunkle Grenadille, helles und dunkles Furnier, Nussbaum des Rahmens.</summary>
    public const int Maple = 0, Ebony = 1, Light = 2, Dark = 3, Walnut = 4;

    /// <summary>Filz; Leder der Spitzen, rot und hell; Bein der Würfel.</summary>
    public const int Felt = 5, Red = 6, Cream = 7, Bone = 8;

    /// <summary>Gewickeltes Stroh der Scheibe, Strohbund von der Seite; Farben der Ringe; Stirnholz.</summary>
    public const int Coil = 9, Straw = 10, RingWhite = 11, RingBlack = 12, RingBlue = 13, RingRed = 14, RingGold = 15, EndGrain = 16;

    /// <summary>Bahn aus schmalen Dielen, Kunstharz der Kugel, Lack der Kegel, ihr roter Ring, Gummi des Fangs, Schiefer der Tafel, Schnur.</summary>
    public const int Boards = 17, Resin = 18, PinWood = 19, PinRed = 20, Rubber = 21, Slate = 22, Cord = 23;

    public const int Count = 24;

    public static int Tile(int k) => BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Games) + k;

    public static bool IsTile(int tile) => tile >= Tile(0) && tile < Tile(Count);
}
