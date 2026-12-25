using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Betten je Epoche: die Stoffe und die Symbole (das ganze Modell schräg von vorn oben gesehen).</summary>
public static partial class TextureAtlas
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (byte R, byte G, byte B, byte A)[]> SleepIcons = new();

    private static (byte R, byte G, byte B, byte A)? SleepEpochTexel(int tile, int x, int y)
    {
        if (tile >= BlockRegistry.TileSleepIcon0 && tile < BlockRegistry.TileSleepIcon0 + Sleeping.NewSpots)
            return SleepIcons.GetOrAdd(tile, DrawSleepIcon)[y * TileSize + x];
        return tile >= BlockRegistry.TileClothLinen && tile <= BlockRegistry.TileClothTicking ? BedCloth(tile, x, y) : LampTexel(tile, x, y);
    }

    /// <summary>Für das 16er-Raster: deckend, wenn einer der vier feinen Punkte deckt.</summary>
    private static (byte R, byte G, byte B, byte A)? SleepEpochCoarse(int tile, int x, int y)
    {
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            if (SleepEpochTexel(tile, x * 2 + dx, y * 2 + dy) is not { } p) return null;
            if (p.A >= 128) return p;
        }
        return Clear;
    }

    /// <summary>Das ganze Modell als Symbol: von schräg vorn oben, je Bildpunkt der vorderste getroffene Quader.</summary>
    private static (byte R, byte G, byte B, byte A)[] DrawSleepIcon(int tile) =>
        DrawSleepView(Sleeping.Spots[5 + tile - BlockRegistry.TileSleepIcon0], TileSize);

    private static (byte R, byte G, byte B, byte A)[] DrawSleepView(SleepSpot spot, int size) => DrawModelView(Models.SleepWhole(spot), size);

    /// <summary>Quader eines Modells von schräg vorn oben, als Symbol; <paramref name="flames"/> bekommen eine kleine Flamme.</summary>
    private static (byte R, byte G, byte B, byte A)[] DrawModelView(IReadOnlyList<ModelBox> boxes, int size, IReadOnlyList<FireSpot>? flames = null)
    {

        // Kamera: Blickrichtung d, dazu rechts und oben in der Bildebene
        var d = Unit(-0.74f, -0.56f, -0.62f);
        var right = Unit(-d.Z, 0, d.X);
        var up = Unit(right.Y * d.Z - right.Z * d.Y, right.Z * d.X - right.X * d.Z, right.X * d.Y - right.Y * d.X);
        float left = float.MaxValue, rightMost = float.MinValue, low = float.MaxValue, high = float.MinValue;
        foreach (var b in boxes)
            for (int i = 0; i < 8; i++)
            {
                float px = (i & 1) == 0 ? b.X0 : b.X1, py = (i & 2) == 0 ? b.Y0 : b.Y1, pz = (i & 4) == 0 ? b.Z0 : b.Z1;
                float u = px * right.X + py * right.Y + pz * right.Z, v = px * up.X + py * up.Y + pz * up.Z;
                left = System.MathF.Min(left, u); rightMost = System.MathF.Max(rightMost, u);
                low = System.MathF.Min(low, v); high = System.MathF.Max(high, v);
            }
        foreach (var f in flames ?? []) // Platz für die Flamme über dem Docht
        {
            float v = f.X * up.X + (f.Y + f.Height) * up.Y + f.Z * up.Z;
            high = System.MathF.Max(high, v);
        }
        float scale = (size - 2) / System.MathF.Max(rightMost - left, high - low);
        float cu = (left + rightMost) / 2, cv = (low + high) / 2, thin = 1.1f / scale;

        var icon = new (byte R, byte G, byte B, byte A)[size * size];
        System.Span<float> o = stackalloc float[3], way = [d.X, d.Y, d.Z], lo = stackalloc float[3], hi = stackalloc float[3];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = cu + (x + 0.5f - size / 2f) / scale, v = cv - (y + 0.5f - size / 2f) / scale;
            o[0] = right.X * u + up.X * v - d.X * 100;
            o[1] = right.Y * u + up.Y * v - d.Y * 100;
            o[2] = right.Z * u + up.Z * v - d.Z * 100;
            float nearest = float.MaxValue;
            icon[y * size + x] = Clear;
            foreach (var b in boxes)
            {
                // Dünnes (Seile, Rohre) mindestens gut einen Bildpunkt dick, sonst fehlt es im Symbol
                float gx = System.MathF.Max(0, thin - (b.X1 - b.X0)) / 2, gy = System.MathF.Max(0, thin - (b.Y1 - b.Y0)) / 2, gz = System.MathF.Max(0, thin - (b.Z1 - b.Z0)) / 2;
                lo[0] = b.X0 - gx; lo[1] = b.Y0 - gy; lo[2] = b.Z0 - gz;
                hi[0] = b.X1 + gx; hi[1] = b.Y1 + gy; hi[2] = b.Z1 + gz;
                float enter = float.MinValue, leave = float.MaxValue;
                int face = 0;
                for (int i = 0; i < 3; i++)
                {
                    float a = (lo[i] - o[i]) / way[i], z = (hi[i] - o[i]) / way[i];
                    if (a > z) (a, z) = (z, a);
                    if (a > enter) { enter = a; face = i; }
                    leave = System.MathF.Min(leave, z);
                }
                if (enter > leave || enter >= nearest) continue;
                nearest = enter;
                float hx = o[0] + way[0] * enter, hy = o[1] + way[1] * enter, hz = o[2] + way[2] * enter;
                var (tu, tv) = face == 0 ? (hz, 16 - hy) : face == 1 ? (hx, hz) : (hx, 16 - hy);
                var p = Drawn(b.Tile, Wrap(tu * 2), Wrap(tv * 2));
                double light = face == 1 ? 1.12 : face == 0 ? 0.86 : 0.68; // oben hell, die Seiten dunkler
                icon[y * size + x] = Rgb(p.R * light, p.G * light, p.B * light);
            }
        }

        foreach (var f in flames ?? [])
        {
            // Tropfenform: unten rund, oben spitz, innen hell
            float fy = f.Y + f.Height / 2;
            float u = f.X * right.X + fy * right.Y + f.Z * right.Z, v = f.X * up.X + fy * up.Y + f.Z * up.Z;
            float px = size / 2f + (u - cu) * scale, py = size / 2f - (v - cv) * scale;
            float half = System.MathF.Max(2.5f, f.Height / 2 * scale), wide = half * 0.62f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dy = (y + 0.5f - py) / half, dx = (x + 0.5f - px) / (wide * (dy < 0 ? 1 + dy * 0.8f : 1));
                if (System.MathF.Abs(dy) > 1 || dx * dx + dy * dy > 1.05f) continue;
                icon[y * size + x] = dx * dx + (dy - 0.3f) * (dy - 0.3f) < 0.22f ? Rgb(255, 246, 196) : Rgb(255, 162 + (1 - dy) * 20, 40);
            }
        }

        var rim = new (byte R, byte G, byte B, byte A)[size * size];
        bool Empty(int px, int py) => px >= 0 && py >= 0 && px < size && py < size && icon[py * size + px].A == 0;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            var c = icon[y * size + x];
            double light = Empty(x + 1, y) || Empty(x, y + 1) ? 0.62 : Empty(x - 1, y) || Empty(x, y - 1) ? 1.2 : 1;
            rim[y * size + x] = c.A == 0 ? Clear : Rgb(c.R * light, c.G * light, c.B * light);
        }
        return rim;
    }

    private static (float X, float Y, float Z) Unit(float x, float y, float z)
    {
        float len = System.MathF.Sqrt(x * x + y * y + z * z);
        return (x / len, y / len, z / len);
    }
}
