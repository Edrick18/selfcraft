using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Maschinen neu bauen, Dampf: Kacheln für Dampfmaschine, Pumpe, Blasebalg, Wasserrohre und Rieselrohr (32er-Raster) und deren Symbole,
/// schräg von vorn aus denselben Quadern gezeichnet wie der Block. Alle Muster laufen in Perioden von 16 Bildpunkten (acht Blockpixeln)
/// und sind zu sich selbst gedreht gleich: Die Kacheln liegen nach Blockpixeln auf den Modellen, die Maschinen werden aber in vier
/// Richtungen gestellt, und die Drehteile haben ihren Ursprung in der Blockmitte; so passen Blechstöße, Nieten und Falten überall.
/// </summary>
public static partial class TextureAtlas
{
    private static bool SteamIs(int tile) => tile >= BlockRegistry.TileSteam0 && tile < BlockRegistry.TileSteamEnd;

    /// <summary>Gezeichnete Kacheln der Dampfmaschinen (und das neue Kupfer der Wasserrohre); null für alle anderen.</summary>
    private static (byte R, byte G, byte B, byte A)? SteamTexel(int tile, int px, int py)
    {
        if (tile == BlockRegistry.TileWaterPipe) return Hammered(tile * 211, px, py, Hashing.Unit(tile * 211, px, py, 1) * 2 - 1, (198, 112, 64));
        if (!SteamIs(tile)) return null;
        if (tile >= BlockRegistry.TileSteamIcon0) return SteamIconCache.GetOrAdd(tile, SteamDrawIcon)[py * TileSize + px];
        double x = px + 0.5, y = py + 0.5;
        int seed = tile * 211;
        double n = Hashing.Unit(seed, px, py, 1) * 2 - 1;
        switch (tile)
        {
            case BlockRegistry.TileSteamPlate:
                return SteamPlate(seed, px, py, n);
            case BlockRegistry.TileSteamBrass:
            {
                // gebürstetes Messing: ein heller Streifen läuft schräg über die Fläche, dazu feine Schleifspuren
                double light = Fbm(seed, x, y, 8) * 9 + n * 3 + System.Math.Sin((x + y) * System.Math.PI / 8) * 12
                    + (Hashing.Unit(seed, px / 3, py, 3) - 0.5) * 10 + (Hashing.Unit(seed, px, py / 3, 4) - 0.5) * 8;
                return Tone((204, 158, 62), light);
            }
            case BlockRegistry.TileSteamBrassWet:
            {
                // nasses Messing: dunkler, mit hellen Tropfen und blauen Rinnsalen
                double light = Fbm(seed, x, y, 8) * 9 + n * 3 - 18 + System.Math.Sin((x + y) * System.Math.PI / 8) * 8;
                double drop = Hashing.Unit(seed, px, py, 5);
                if (drop < 0.035) return Rgb(190 + n * 10, 222 + n * 8, 248);
                if (drop < 0.075) return Rgb(98, 138, 178 + n * 10);
                return Tone((190, 146, 58), light);
            }
            case BlockRegistry.TileSteamCast:
            {
                // Gusseisen: dunkel, narbig, mit helleren Graten
                double light = Fbm(seed, x, y, 8) * 8 + n * 4;
                if (Hashing.Unit(seed, px, py, 6) < 0.05) light -= 14;
                if (Hashing.Unit(seed, px, py, 7) < 0.03) light += 18;
                return Tone((86, 88, 98), light);
            }
            case BlockRegistry.TileSteamSoot:
            {
                // Schornsteinblech: rußschwarz, nach oben verbrannt grau, mit Rostflecken
                double light = Fbm(seed, x, y, 8) * 8 + n * 4;
                var c = Tone((66, 60, 58), light);
                if (Fbm(seed + 9, x, y, 8) > 0.45 && Hashing.Unit(seed, px, py, 8) < 0.5) return Rgb(88 + n * 8, 52 + n * 6, 34);
                return c;
            }
            case BlockRegistry.TileSteamFlange:
                return SteamFlange(seed, px, py, n);
            case BlockRegistry.TileSteamGasket:
            {
                // Dichtring: schwarzer Gummi mit feinen Rippen
                int rib = (px + py) % 4;
                return Tone((34, 34, 38), n * 4 + (rib == 0 ? 10 : rib == 2 ? -6 : 0));
            }
            case BlockRegistry.TileSteamLeather:
            {
                // Balgleder: Falten alle vier Bildpunkte (an der Kante dunkel, darüber ein heller Wulst), dazu Narben und Naht
                int my = py & 3;
                double fold = my == 0 ? -34 : my == 1 ? 4 : my == 2 ? 20 : -2;
                double grain = (Hashing.Unit(seed, px / 2, py / 2, 9) - 0.5) * 12 + Fbm(seed, x, y, 8) * 8 + n * 3;
                if (my == 0 && px % 4 < 2) fold -= 10; // Stiche in der Falte
                return Tone((106, 68, 40), fold + grain);
            }
            case BlockRegistry.TileSteamDial:
            {
                double dx = x - 16, dy = y - 16, d = System.Math.Sqrt(dx * dx + dy * dy);
                return Tone((234, 228, 206), n * 3 - d * 0.4);
            }
            case BlockRegistry.TileSteamRose:
            case BlockRegistry.TileSteamRoseWet:
                return SteamRose(seed, px, py, n, tile == BlockRegistry.TileSteamRoseWet);
            default:
                return Clear;
        }
    }

    /// <summary>Für das 16er-Raster: ein Punkt aus dem 32er-Bild; Symbole deckend, wenn einer der vier deckt.</summary>
    private static (byte R, byte G, byte B, byte A)? SteamCoarse(int tile, int x, int y)
    {
        if (tile != BlockRegistry.TileWaterPipe && !SteamIs(tile)) return null;
        if (tile < BlockRegistry.TileSteamIcon0) return SteamTexel(tile, x * 2 + 1, y * 2 + 1);
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var p = SteamTexel(tile, x * 2 + dx, y * 2 + dy)!.Value;
            if (p.A >= 128) return p;
        }
        return Clear;
    }

    /// <summary>
    /// Kesselblech: dunkles grünliches Eisen in Blechen von acht Blockpixeln. An den Stößen liegen Laschen (sechs Bildpunkte breit,
    /// links und oben hell, rechts und unten im Schatten) mit je einer Reihe Nieten; das Muster ist in beiden Richtungen gleich.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) SteamPlate(int seed, int px, int py, double n)
    {
        double x = px + 0.5, y = py + 0.5;
        int mx = px & 15, my = py & 15;
        double light = Fbm(seed, x, y, 16) * 7 + n * 3.5;
        if (mx < 6 || my < 6) light += 6;
        if (mx == 0 || my == 0) light += 14;                                 // helle Oberkante der Lasche
        if (mx == 6 && my >= 6 || my == 6 && mx >= 6) light -= 24;           // Schatten unter der Lasche
        if (mx == 15 || my == 15) light -= 8;
        double RivetAt(double cx, double cy)
        {
            double dx = x - (px - mx) - cx, dy = y - (py - my) - cy, d = System.Math.Sqrt(dx * dx + dy * dy);
            if (d < 1.15) return 24 - (dx + dy) * 14;
            return d < 1.9 ? -12 + System.Math.Max(0, dx + dy) * 6 : 0;
        }
        for (int k = 0; k < 4; k++)
        {
            light += RivetAt(3, 2 + 4 * k);
            if (k != 0) light += RivetAt(2 + 4 * k, 3);
        }
        return Tone((70, 108, 92), light);
    }

    /// <summary>
    /// Flansch: Eisenplatte mit vier Schraubenköpfen (sechskantig, hell im Licht, dunkel am Rand). Von den flachen Seiten der Flansche sieht
    /// man nur die Mitte der Kachel (Pixel 10 bis 21), von den schmalen die Ränder; deshalb ist der Rand schlichtes Eisen.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) SteamFlange(int seed, int px, int py, double n)
    {
        double x = px + 0.5, y = py + 0.5;
        double light = Fbm(seed, x, y, 8) * 7 + n * 4;
        if (px is 9 or 22 || py is 9 or 22) light -= 22; // Rand der Platte
        if (px is 10 or 21 && py is >= 10 and <= 21 || py is 10 or 21 && px is >= 10 and <= 21) light += 14;
        foreach (var (bx, by) in new[] { (13.0, 13.0), (19.0, 13.0), (13.0, 19.0), (19.0, 19.0) })
        {
            double dx = x - bx, dy = y - by, d = System.Math.Sqrt(dx * dx + dy * dy);
            if (d < 1.5) light += 30 - (dx + dy) * 12;
            else if (d < 2.3) light -= 22;
        }
        return Tone((98, 96, 102), light);
    }

    /// <summary>
    /// Brause des Rieselrohrs von oben: Messingscheibe mit Rille, einem Kranz Löcher (trocken dunkel, nass blau mit Glanz) und einer
    /// Mittelschraube.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) SteamRose(int seed, int px, int py, double n, bool wet)
    {
        double x = px + 0.5, y = py + 0.5, dx = x - 16, dy = y - 16, d = System.Math.Sqrt(dx * dx + dy * dy);
        double light = Fbm(seed, x, y, 8) * 7 + n * 3 + 4 - (dx + dy) * 0.5;
        if (d is > 5.6 and < 6.6) light -= 26; // Rille um die Scheibe
        for (int k = 0; k < 8; k++)
        {
            double a = k * System.Math.PI / 4 + System.Math.PI / 8, hx = 16 + System.Math.Cos(a) * 3.1, hy = 16 + System.Math.Sin(a) * 3.1;
            double hd = System.Math.Sqrt((x - hx) * (x - hx) + (y - hy) * (y - hy));
            if (hd < 0.95) return wet ? Rgb(120 + (hd < 0.5 ? 90 : 0), 176 + (hd < 0.5 ? 60 : 0), 238) : Rgb(26, 20, 16);
        }
        if (d < 1.5) light += 26 - (dx + dy) * 10; // Mittelschraube
        else if (d < 2.1) light -= 20;
        return wet ? Tone((188, 142, 56), light - 14) : Tone((204, 158, 62), light);
    }

    // ---------------- Symbole aus den Modellen ----------------

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (byte R, byte G, byte B, byte A)[]> SteamIconCache = new();

    /// <summary>
    /// Zeichnet ein Symbol: die Quader der Maschine (fester Körper, drehende und bewegte Teile in Ruhe) schräg von vorn rechts oben
    /// gesehen, ein Sehstrahl je Bildpunkt, jede Fläche mit ihrer Kachel; der Rand unten und rechts dunkel wie bei den Werkzeugsymbolen.
    /// </summary>
    private static (byte R, byte G, byte B, byte A)[] SteamDrawIcon(int tile)
    {
        var boxes = Models.SteamIconShape(tile - BlockRegistry.TileSteamIcon0);
        var icon = new (byte R, byte G, byte B, byte A)[TileSize * TileSize];

        var eye = Unit3((0.45f, 0.52f, 0.73f));
        var dir = (X: -eye.X, Y: -eye.Y, Z: -eye.Z);
        var right = Unit3((-dir.Z, 0, dir.X));
        var up = (X: right.Y * dir.Z - right.Z * dir.Y, Y: right.Z * dir.X - right.X * dir.Z, Z: right.X * dir.Y - right.Y * dir.X);

        float left = float.MaxValue, rightMost = float.MinValue, low = float.MaxValue, high = float.MinValue;
        foreach (var b in boxes)
            for (int c = 0; c < 8; c++)
            {
                var p = Models.RotatePoint(b, (c & 1) == 0 ? b.X0 : b.X1, (c & 2) == 0 ? b.Y0 : b.Y1, (c & 4) == 0 ? b.Z0 : b.Z1);
                float h = p.X * right.X + p.Y * right.Y + p.Z * right.Z, v = p.X * up.X + p.Y * up.Y + p.Z * up.Z;
                left = System.MathF.Min(left, h); rightMost = System.MathF.Max(rightMost, h);
                low = System.MathF.Min(low, v); high = System.MathF.Max(high, v);
            }
        float scale = (TileSize - 1) / System.MathF.Max(rightMost - left, high - low);
        float midH = (left + rightMost) / 2, midV = (low + high) / 2;

        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            float h = midH + (x + 0.5f - TileSize / 2f) / scale, v = midV - (y + 0.5f - TileSize / 2f) / scale;
            var origin = (X: right.X * h + up.X * v + eye.X * 100, Y: right.Y * h + up.Y * v + eye.Y * 100, Z: right.Z * h + up.Z * v + eye.Z * 100);
            float nearest = float.MaxValue;
            icon[y * TileSize + x] = Clear;
            foreach (var b in boxes)
                if (!b.Cross && Models.Hit(b, origin, dir) is { } hit && hit.Distance < nearest)
                {
                    nearest = hit.Distance;
                    var color = Drawn(hit.Tile, Wrap((int)System.MathF.Floor(hit.U * TileSize), TileSize),
                        Wrap((int)System.MathF.Floor(hit.V * TileSize), TileSize));
                    float light = Models.TileGlows(hit.Tile) ? 1.05f : hit.Normal.Y > 0.7f ? 1.14f : System.MathF.Abs(hit.Normal.Z) > 0.7f ? 0.96f : 0.68f;
                    icon[y * TileSize + x] = Rgb(color.R * light, color.G * light, color.B * light);
                }
        }

        var rim = new (byte R, byte G, byte B, byte A)[TileSize * TileSize];
        bool Empty(int x, int y) => x < 0 || y < 0 || x >= TileSize || y >= TileSize || icon[y * TileSize + x].A == 0;
        for (int y = 0; y < TileSize; y++)
        for (int x = 0; x < TileSize; x++)
        {
            var c = icon[y * TileSize + x];
            double light = Empty(x + 1, y) || Empty(x, y + 1) ? 0.6 : Empty(x - 1, y) || Empty(x, y - 1) ? 1.2 : 1;
            rim[y * TileSize + x] = c.A == 0 ? Clear : Rgb(c.R * light, c.G * light, c.B * light);
        }
        return rim;
    }
}
