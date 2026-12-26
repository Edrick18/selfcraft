namespace Selfcraft.Core.World;

/// <summary>
/// Hohes Gras als gezeichnete Büschel: Ein Bildpunkt ist überall genau 1/32 Block, wie bei den Blöcken daneben. Darum gibt es je Höhe eigene Zeichnungen, statt eine
/// zu strecken; was über einen Block hinausragt, steht auf einer zweiten Kachel. Gemalt in <c>TextureAtlas.Tufts.cs</c>, aufgestellt in <c>ChunkMesher.Tufts.cs</c>.
/// </summary>
public static class GrassTufts
{
    /// <summary>Höhen in Bildpunkten, von 0,59 bis 1,28 Blöcken; die letzten drei brauchen zwei Kacheln.</summary>
    public static readonly int[] Heights = [19, 22, 25, 28, 31, 34, 38, 41];

    /// <summary>So viele verschiedene Zeichnungen gibt es je Höhe; gespiegelt sind es doppelt so viele.</summary>
    public const int Drawings = 2;

    /// <summary>So viele Höhen kommen mit einer Kachel aus.</summary>
    private const int Low = 5;

    private const int PerDrawing = Low + 3 * 2;

    /// <summary>Halme, die um den Fuß flach am Boden liegen; so viele Zeichnungen, jede wird gedreht.</summary>
    public const int Feet = 2;

    public const int TileCount = Drawings * PerDrawing + Feet;

    public static bool IsTile(int tile) => tile >= BlockRegistry.TileTuft0 && tile < BlockRegistry.TileTuft0 + TileCount;

    /// <summary>Untere (0) oder obere (1) Kachel einer Zeichnung.</summary>
    public static int Tile(int drawing, int height, int part) => BlockRegistry.TileTuft0 + drawing * PerDrawing + (height < Low ? height : Low + (height - Low) * 2 + part);

    public static int FootTile(int k) => BlockRegistry.TileTuft0 + Drawings * PerDrawing + k;

    /// <summary>Umkehrung von <see cref="Tile"/> für das <paramref name="k"/>-te Bild der Gruppe.</summary>
    public static (int Drawing, int Height, int Part) Of(int k)
    {
        int d = k / PerDrawing, i = k % PerDrawing;
        return i < Low ? (d, i, 0) : (d, Low + (i - Low) / 2, (i - Low) % 2);
    }
}
