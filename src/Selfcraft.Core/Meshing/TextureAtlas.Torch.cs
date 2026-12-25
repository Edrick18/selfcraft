using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Die Kacheln der Fackel (Ast, Strohbündel, Schnur, Glut, Asche, Flamme) und ihre Symbole, ab <see cref="BlockRegistry.TileTorchStick"/>.</summary>
public static partial class TextureAtlas
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (byte R, byte G, byte B, byte A)[]> TorchIcons = new();

    private static (byte R, byte G, byte B, byte A)? TorchTexel(int tile, int x, int y)
    {
        int i = tile - BlockRegistry.TileTorchStick;
        if (i < 0 || i >= BlockRegistry.TorchTiles) return null;
        if (tile >= BlockRegistry.TileTorchIcon && tile <= BlockRegistry.TileTorchBurnedIcon) return TorchIcons.GetOrAdd(tile, DrawTorchIcon)[y * TileSize + x];
        const int seed = 5501;
        double n = Hashing.Unit(seed, x, y, 1) - 0.5;
        if (tile == BlockRegistry.TileTorchStick) // Rinde: senkrechte Streifen und Astlöcher
        {
            double streak = (Hashing.Unit(seed, x, y / 9, 2) - 0.5) * 34 + n * 14;
            if (Hashing.Unit(seed, x / 2, y / 3, 3) < 0.05) streak -= 30;
            return Rgb(112 + streak, 80 + streak * 0.8, 46 + streak * 0.6);
        }
        if (tile == BlockRegistry.TileTorchStraw) // Trockengras: senkrechte Halme, dazwischen Schatten
        {
            double blade = Hashing.Unit(seed, x, (y + x * 5) / 11, 4);
            double light = (blade - 0.5) * 60 + n * 12 - (blade < 0.18 ? 34 : 0);
            return Rgb(194 + light, 164 + light * 0.9, 90 + light * 0.55);
        }
        if (tile == BlockRegistry.TileTorchCord) // gedrehte Schnur
        {
            double twist = (x + y * 2) % 8 < 4 ? 14 : -18;
            return Rgb(120 + twist + n * 14, 90 + twist + n * 12, 56 + twist * 0.7 + n * 8);
        }
        if (tile == BlockRegistry.TileTorchEmber) // glühende Halme, senkrecht, dazwischen verkohlte
        {
            double blade = Hashing.Unit(seed, x, (y + x * 3) / 16, 5);
            if (blade < 0.2) return Rgb(106 + n * 18, 52 + n * 12, 24);
            double warm = blade < 0.62 ? 0 : 1;
            return Rgb(228 + warm * 26 + n * 14, 108 + warm * 56 + n * 18, 26 + warm * 20);
        }
        if (tile == BlockRegistry.TileTorchFlame) // unten hellgelb, zur Spitze orange
        {
            var (r, g, b) = y < 2 ? (255, 122, 30) : y < 4 ? (255, 166, 44) : y < 6 ? (255, 206, 78) : (255, 238, 164);
            return Rgb(r, g + n * 16, b + n * 16);
        }
        // Asche und Kohle
        if (Hashing.Unit(seed, x / 2, y / 2, 6) < 0.14) return Rgb(128 + n * 30, 120 + n * 30, 112 + n * 30);
        return Rgb(40 + n * 20, 35 + n * 18, 32 + n * 16);
    }

    /// <summary>Für das 16er-Raster: der feine Punkt oben links.</summary>
    private static (byte R, byte G, byte B, byte A)? TorchCoarse(int tile, int x, int y)
    {
        if (tile < BlockRegistry.TileTorchStick || tile >= BlockRegistry.TileTorchStick + BlockRegistry.TorchTiles) return null;
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var p = TorchTexel(tile, x * 2 + dx, y * 2 + dy)!.Value;
            if (p.A >= 128) return p;
        }
        return Clear;
    }

    private static (byte R, byte G, byte B, byte A)[] DrawTorchIcon(int tile) =>
        DrawRayIcon(Models.TorchIconParts(tile == BlockRegistry.TileTorchIcon ? BlockIds.Torch
            : tile == BlockRegistry.TileTorchUnlitIcon ? BlockIds.TorchUnlit : BlockIds.TorchBurnedOut), (0.55f, 0.3f, 0.78f), 1.2f);
}
