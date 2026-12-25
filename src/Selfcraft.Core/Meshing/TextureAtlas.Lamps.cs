using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Lampen: das Wachs der Kerzen und die Symbole (das Modell schräg von vorn oben, mit Flamme).</summary>
public static partial class TextureAtlas
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (byte R, byte G, byte B, byte A)[]> LampIcons = new();

    private static (byte R, byte G, byte B, byte A)? LampTexel(int tile, int x, int y)
    {
        if (tile >= BlockRegistry.TileLampIcon0 && tile < BlockRegistry.TileLampIcon0 + BlockRegistry.LampIcons)
            return LampIcons.GetOrAdd(tile, DrawLampIcon)[y * TileSize + x];
        // Flamme am Gegenstand: gleichmäßig warmes Gelb (die kleinen Quader sehen nur wenige Punkte der Kachel)
        if (tile == BlockRegistry.TileLampFlame) return Rgb(255, 224 - y * 2, 105);
        if (tile != BlockRegistry.TileWax) return null;
        // Cremefarbenes Wachs mit weichen Flecken und senkrechten Tropfspuren
        double n = Hashing.Unit(tile * 4111, x, y, 1) * 2 - 1;
        double soft = Hashing.Unit(tile * 4111, x / 4, y / 6, 2) * 2 - 1;
        double run = Hashing.Unit(tile * 4111, x / 2, y / 9, 3) > 0.82 ? 12 : 0;
        return Rgb(232 + n * 4 + soft * 8 + run, 216 + n * 4 + soft * 8 + run, 168 + n * 4 + soft * 9 + run * 0.6);
    }

    private static (byte R, byte G, byte B, byte A)[] DrawLampIcon(int tile)
    {
        var kind = Lamps.Kinds[tile - BlockRegistry.TileLampIcon0];
        var icon = DrawModelView(Models.LampWhole(kind), TileSize, Models.LampWholeFlames(kind));
        if (kind.Epoch < 5) return icon;
        // Der dunkle Stahl der Industrielampen verschwände auf den dunklen Feldern: im Symbol heller
        static byte Up(byte c) => (byte)System.Math.Min(255, c * 2 + 24);
        return [.. icon.Select(p => p.A == 0 ? p : (Up(p.R), Up(p.G), Up(p.B), p.A))];
    }
}
