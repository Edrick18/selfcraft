using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Symbole der Leitern: ihr Modell gerade von vorn gesehen, mit dunklem Rand unten und rechts.</summary>
public static partial class TextureAtlas
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (byte R, byte G, byte B, byte A)[]> LadderIcons = new();

    private static bool IsLadderIcon(int tile) => tile >= BlockRegistry.TileLadderIcon0 && tile < BlockRegistry.TileLadderIcon0 + Ladders.Kinds;

    private static (byte R, byte G, byte B, byte A)? LadderTexel(int tile, int x, int y) =>
        IsLadderIcon(tile) ? LadderIcons.GetOrAdd(tile, DrawLadderIcon)[y * TileSize + x] : null;

    /// <summary>Für das 16er-Raster: deckend, wenn einer der vier feinen Punkte deckt.</summary>
    private static (byte R, byte G, byte B, byte A)? LadderCoarse(int tile, int x, int y)
    {
        if (!IsLadderIcon(tile)) return null;
        var icon = LadderIcons.GetOrAdd(tile, DrawLadderIcon);
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var p = icon[(y * 2 + dy) * TileSize + x * 2 + dx];
            if (p.A >= 128) return p;
        }
        return Clear;
    }

    private static (byte R, byte G, byte B, byte A)[] DrawLadderIcon(int tile)
    {
        var boxes = Models.Block(Ladders.ItemOf((LadderKind)(tile - BlockRegistry.TileLadderIcon0)))!;
        var icon = new (byte R, byte G, byte B, byte A)[TileSize * TileSize];
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            float mx = (x + 0.5f) / 2, my = 16 - (y + 0.5f) / 2, front = float.MinValue;
            icon[y * TileSize + x] = Clear;
            foreach (var b in boxes)
            {
                // Dünnes mindestens zwei Pixel des Modells breit, und dunkle Stoffe aufgehellt, sonst geht es im Feld unter
                float grow = System.MathF.Max(0, 2 - (b.X1 - b.X0)) / 2;
                if (mx < b.X0 - grow || mx > b.X1 + grow || my < b.Y0 || my > b.Y1 || b.Z1 <= front) continue;
                front = b.Z1;
                var p = Drawn(b.Tile, x, y);
                double lift = b.Tile == BlockRegistry.TileLogSide || b.Tile == BlockRegistry.TileRotorWrought || b.Tile == BlockRegistry.TileTransIron ? 1.75 : 1;
                icon[y * TileSize + x] = Rgb(p.R * lift, p.G * lift, p.B * lift);
            }
        }

        var rim = new (byte R, byte G, byte B, byte A)[TileSize * TileSize];
        bool Empty(int x, int y) => x >= 0 && y >= 0 && x < TileSize && y < TileSize && icon[y * TileSize + x].A == 0;
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            var c = icon[y * TileSize + x];
            double light = Empty(x + 1, y) || Empty(x, y + 1) ? 0.6 : Empty(x - 1, y) || Empty(x, y - 1) ? 1.25 : 1.05;
            rim[y * TileSize + x] = c.A == 0 ? Clear : Rgb(c.R * light, c.G * light, c.B * light);
        }
        return rim;
    }
}
