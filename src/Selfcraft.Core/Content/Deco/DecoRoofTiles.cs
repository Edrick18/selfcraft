using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>
/// Die Kacheln der Deckungen aus dem Paket Deko (Nummern innerhalb ihrer Gruppe, gemalt in TextureAtlas.DecoRoofs.cs): je Ziegelfarbe die
/// Deckung mit zwei Abwandlungen, die Kante, die Unterseite und der Firstziegel, dann Bambus und das verwitterte Stroh.
/// </summary>
public static class DecoRoofTiles
{
    /// <summary>Je Farbe: <see cref="Cover"/> und die beiden Abwandlungen davon, Kante, Unterseite und Firstziegel.</summary>
    public const int PerColor = 6, Cover = 0, Edge = 3, Under = 4, Cap = 5;

    public const int Culm = 7 * PerColor, CulmEnd = Culm + 1, CulmUnder = Culm + 2;

    public const int AgedStraw = CulmUnder + 1, AgedEnds = AgedStraw + 1, AgedFringe = AgedStraw + 2, AgedUnder = AgedStraw + 3;

    public const int Count = AgedUnder + 1;

    /// <summary>Die Farbtöne in der Reihenfolge von <see cref="DecoRoofIds.Colored"/>, so wie die Ziegel gleichen Namens.</summary>
    public static readonly (int R, int G, int B)[] Colors =
        [(70, 65, 66), (126, 82, 56), (224, 212, 184), (204, 170, 106), (134, 132, 128), (198, 116, 56), (190, 146, 102)];

    /// <summary>Kachel im Atlas zur Nummer <paramref name="k"/> dieser Gruppe.</summary>
    public static int Tile(int k) => DecoPack.RoofTileOf(k);

    /// <summary>Die Kachel der Deckung einer Dachart des Pakets.</summary>
    public static int Of(RoofKind kind) => Tile(kind switch
    {
        RoofKind.Bamboo => Culm,
        RoofKind.AgedThatch => AgedStraw,
        _ => Color(kind) * PerColor + Cover,
    });

    /// <summary>Welche Farbe eine Ziegeldachart (außer dem roten) hat.</summary>
    public static int Color(RoofKind kind) => kind - RoofKind.TileBlack;
}
