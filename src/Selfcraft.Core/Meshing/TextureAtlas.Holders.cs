using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Fackelhalter: die Symbole (der leere Halter, wie er an der Wand hängt, schräg von vorn rechts oben) und die zwei eigenen
/// Werkstoffkacheln, blankes Zinn und Rost (Kacheln ab <see cref="TorchHolders.TileIcon0"/>).
/// </summary>
public static partial class TextureAtlas
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (byte R, byte G, byte B, byte A)[]> HolderIcons = new();

    private static (byte R, byte G, byte B, byte A)? HolderTexel(int tile, int x, int y)
    {
        if (tile < TorchHolders.TileIcon0 || tile > TorchHolders.TileIron) return null;
        if (tile < TorchHolders.TileTin) return HolderIcons.GetOrAdd(tile, DrawHolderIcon)[y * TileSize + x];
        if (tile == TorchHolders.TileTin) return Tin32(x, y);
        if (tile == TorchHolders.TileRust) return Rust32(x, y);
        if (tile == TorchHolders.TileIron) return Iron32(x, y);
        return Sheet32(tile == TorchHolders.TileCopper ? Items.Metal.Copper : Items.Metal.Bronze, x, y);
    }

    /// <summary>Für das 16er-Raster: deckend, wenn einer der vier feinen Punkte deckt.</summary>
    private static (byte R, byte G, byte B, byte A)? HolderCoarse(int tile, int x, int y)
    {
        if (tile < TorchHolders.TileIcon0 || tile > TorchHolders.TileIron) return null;
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var p = HolderTexel(tile, x * 2 + dx, y * 2 + dy)!.Value;
            if (p.A >= 128) return p;
        }
        return Clear;
    }

    /// <summary>Blankes Zinn: hell, silberweiß und spiegelnd, mit weichen schrägen Glanzbahnen, dunkleren Spiegelungen und feinen Kratzern.</summary>
    private static (byte R, byte G, byte B, byte A) Tin32(int x, int y)
    {
        const int seed = 5107;
        double light = (Hashing.Unit(seed, x, y, 1) - 0.5) * 7 + Fbm(seed, x + 0.5, y + 0.5, 16) * 14;
        light += ((x + y) % 16) switch { 3 => 26, 4 or 5 => 50, 6 => 22, 9 => -18, 10 or 11 or 12 => -44, 13 => -18, _ => 0 };
        if (Hashing.Unit(seed, x / 2, y, 2) < 0.025) light -= 24;
        double blue = light < -20 ? 8 : 0; // in den dunklen Spiegelungen kühl
        return Rgb(190 + light - blue, 195 + light, 204 + light + blue);
    }

    /// <summary>Glattes, getriebenes Blech aus Kupfer oder Bronze: ruhige Fläche mit breiten, weichen Glanzbahnen.</summary>
    private static (byte R, byte G, byte B, byte A) Sheet32(Items.Metal metal, int x, int y)
    {
        var c = MetalColor(metal);
        double light = (Hashing.Unit(5303, x, y, 1) - 0.5) * 5 + Fbm(5304, x + 0.5, y + 0.5, 16) * 8;
        light += ((x + y) % 16) switch { 3 => 14, 4 or 5 => 30, 6 => 12, 10 or 11 => -22, 9 or 12 => -10, _ => -2 };
        return Rgb(c.R * 0.94 + light, c.G * 0.94 + light * 0.85, c.B * 0.94 + light * 0.7);
    }

    /// <summary>Blank geschmiedetes Eisen: helles Grau mit sichtbaren Hammerschlägen, damit sich der Halter von der Wand abhebt.</summary>
    private static (byte R, byte G, byte B, byte A) Iron32(int x, int y)
    {
        var (_, _, _, dx, dy) = Facet(5401, x, y, 10);
        double light = (Hashing.Unit(5402, x, y, 1) - 0.5) * 7 + System.Math.Clamp((-dx - dy) / 6, -1, 1) * 18;
        light += ((x + y) % 16) switch { 4 or 5 => 28, 10 => -16, _ => 0 };
        return Rgb(162 + light, 166 + light, 178 + light);
    }

    /// <summary>Verrostetes Eisen: dunkles Metall, darüber braune und orange Rostnester, Narben und abgeplatzte Schuppen.</summary>
    private static (byte R, byte G, byte B, byte A) Rust32(int x, int y)
    {
        const int seed = 5209;
        double n = (Hashing.Unit(seed, x, y, 1) - 0.5) * 12;
        double patch = Fbm(seed + 1, x + 0.5, y + 0.5, 8), flake = Fbm(seed + 5, x + 0.5, y + 0.5, 4);
        if (Hashing.Unit(seed, x, y, 2) < 0.025) return Rgb(62 + n * 0.5, 46 + n * 0.4, 38 + n * 0.3); // Lochfraß
        if (flake > 0.62) return Rgb(164 + n, 98 + n * 0.8, 50 + n * 0.5);                           // frischer, heller Rost
        if (patch > 0.02) return Rgb(142 + n + patch * 30, 74 + n * 0.7 + patch * 16, 40 + n * 0.5);
        if (patch > -0.2) return Rgb(102 + n, 64 + n * 0.8, 46 + n * 0.6);
        return Rgb(74 + n, 66 + n, 64 + n);                                                           // das Eisen darunter
    }

    private static (byte R, byte G, byte B, byte A)[] DrawHolderIcon(int tile) =>
        DrawRayIcon(Models.Block(TorchHolders.Kinds[tile - TorchHolders.TileIcon0].First)!, (0.66f, 0.4f, 0.62f), 1.25f);
}
