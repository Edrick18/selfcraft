using Selfcraft.Core.Items;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Torf: 12000–12049, zwischen den Gruppen der Moderne und den Bauteilen (<see cref="Shapes"/>). Neues nur hinten anfügen.</summary>
    public const ushort PeatFrom = 12000, PeatEnd = PeatFrom + 50;

    /// <summary>Gestochener oder kahler Torf und der oberste Block eines Lagers, auf dem noch schütteres Gras steht.</summary>
    public const ushort Peat = PeatFrom, SparsePeat = PeatFrom + 1;

    public static bool IsPeat(ushort id) => id is Peat or SparsePeat;
}

/// <summary>
/// Torf (Wunsch des Nutzers), Vorbild Vintage Story: Aus dem Boden feuchter, kühler bis milder Gegenden sticht man Stücke, die heißer brennen als Feuerholz.
/// Wo er liegt, steht in <c>TerrainGenerator.Peat.cs</c>. Zahlen aus den Spieldaten 1.22 (<c>blocktypes/soil/peat.json</c>,
/// <c>itemtypes/resource/peatbrick.json</c>), wo nichts anderes dabeisteht.
/// </summary>
public static class Peat
{
    /// <summary>Stücke aus einem Block: im Mittel zwei, um eins gestreut, gleich mit welchem Werkzeug.</summary>
    public const double PiecesPerBlock = 2, PiecesSpread = 1;

    /// <summary>So lange und so heiß brennt ein Stück: eine Spur länger als Feuerholz und 200 °C heißer. Für Kupfer reicht es nicht.</summary>
    public const double BurnSeconds = 25, BurnTemperature = 900;

    /// <summary>So viele Spielstunden brennt eine Brenngrube mit Torf (Feuerholz 20).</summary>
    public const double KilnHours = 16;

    /// <summary>Fruchtbarkeit wie mittlere Erde (50 %): Setzlinge und Blumen wachsen darauf, ein Acker wird nicht daraus.</summary>
    public const int Tier = Soil.DefaultTier;

    // Ohne Vorbild, vom echten Torf (vorläufig von Claude): Er raucht stärker als Holz, seine Glut hält länger, und er schwelt lange

    /// <summary>So viel mal mehr raucht ein Feuer mit Torf im Raum (<see cref="RoomSmoke"/>).</summary>
    public const double SmokeTimes = 1.5;

    /// <summary>So viele Spielstunden hält die Glut einer Feuerstelle, in der zuletzt Torf brannte (sonst <see cref="FireRules.EmberHours"/>).</summary>
    public const double EmberHours = 6;

    /// <summary>So viele Spielstunden schwelt ein Stück in der Räucherpfanne (Feuerholz 4). Sein Rauch ist so gut wie der von Feuerholz.</summary>
    public const double SmolderHours = 6;

    /// <summary>Kacheln ab <see cref="BlockRegistry.TilePeat0"/>, gemalt in <c>TextureAtlas.Peat.cs</c>: kahl oben, Schnittwand, bewachsen oben und an der Seite, das gestochene Stück.</summary>
    public const int TileTop = 0, TileSide = 1, TileSparseTop = 2, TileSparseSide = 3, TilePiece = 4, TileCount = 5;

    public static int Tile(int k) => BlockRegistry.TilePeat0 + k;

    /// <summary>Gehört die Kachel zum Torf? Mit Obergrenze: Dahinter folgen andere Gruppen.</summary>
    public static bool IsTile(int tile) => tile >= BlockRegistry.TilePeat0 && tile < BlockRegistry.TilePeat0 + TileCount;
}

public static partial class BlockRegistry
{
    /// <summary>Ein Zehntel zäher als Erde (Vintage Story: Torf 2, Erde 1,8).</summary>
    private const float PeatHardness = 0.67f;

    private static IEnumerable<BlockDef> PeatBlocks() =>
    [
        new(BlockIds.Peat, "peat", "Torf", RenderKind.Opaque, true, PeatHardness, ItemIds.PeatPiece, Peat.Tile(Peat.TileTop), Peat.Tile(Peat.TileSide), Peat.Tile(Peat.TileTop))
            { Material = BlockMaterial.Soil },
        new(BlockIds.SparsePeat, "peat_sparse", "Bewachsener Torf", RenderKind.Opaque, true, PeatHardness, ItemIds.PeatPiece, Peat.Tile(Peat.TileSparseTop),
            Peat.Tile(Peat.TileSparseSide), Peat.Tile(Peat.TileTop)) { Material = BlockMaterial.Soil },
    ];
}
