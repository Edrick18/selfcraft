using Selfcraft.Core.Gen;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kacheln von Rutsche, Trichter und Greifer, gleich in 32 × 32 gezeichnet: geteertes Eichenholz quer und hochkant, helles Kiefernholz für
/// die Rinne, der blankgerutschte Rinnenboden (Maserung längs oder quer zur Kachel, je nach Richtung der Rutsche), Trichterdauben,
/// das dunkle Innere des Trichters, geschmiedetes Eisen und Gusseisen mit Flanschen und Schrauben. Dahinter die Symbole der drei
/// Maschinen, schräg von vorn aus ihren Quadern gezeichnet. Die Modelle stehen in Models.Hand.cs.
/// </summary>
public static partial class TextureAtlas
{
    private static bool IsHandTile(int tile) => tile >= BlockRegistry.TileHand0 && tile < BlockRegistry.TileHandEnd;

    /// <summary>Fein gezeichnete Kachel von Rutsche, Trichter oder Greifer, oder null für alle anderen.</summary>
    private static (byte R, byte G, byte B, byte A)? HandTexel(int tile, int x, int y)
    {
        if (!IsHandTile(tile)) return null;
        if (tile >= BlockRegistry.TileHandIcon0) return HandIcons.GetOrAdd(tile, DrawHandIcon)[y * TileSize + x];
        double n = Hashing.Unit(tile * 6151, x, y, 1) * 2 - 1;
        switch (tile)
        {
            case BlockRegistry.TileHandBeam: return Timber32(6101, x, y, (124, 90, 56));
            case BlockRegistry.TileHandBeamUp: return Timber32(6101, y, x, (116, 84, 52));
            case BlockRegistry.TileHandPine: return Timber32(6111, x, y, (200, 160, 104));
            case BlockRegistry.TileHandFloor: return HandFloor(y, x, n);   // Maserung läuft nach unten (Rinne nach Norden oder Süden)
            case BlockRegistry.TileHandFloorX: return HandFloor(x, y, n);  // Maserung läuft nach rechts (Rinne nach Osten oder Westen)
            case BlockRegistry.TileHandStaves: return HandStaves(x, y);
            case BlockRegistry.TileHandFunnelIn:
            {
                double v = Fbm(6141, x + 0.5, y + 0.5, 8) * 14 + n * 5 - (Hashing.Unit(6142, x, y, 3) < 0.07 ? 16 : 0);
                return Rgb(60 + v, 44 + v * 0.8, 30 + v * 0.6);
            }
            case BlockRegistry.TileHandIron: return HandIron(x, y);
            case BlockRegistry.TileHandCast: return HandCast(x, y, n);
            default: return null;
        }
    }

    /// <summary>Für das 16er-Raster (<see cref="Pixel"/>): ein Punkt aus dem 32er-Bild; Symbole deckend, wenn einer deckt.</summary>
    private static (byte R, byte G, byte B, byte A)? HandCoarse(int tile, int x, int y)
    {
        if (!IsHandTile(tile)) return null;
        if (tile < BlockRegistry.TileHandIcon0) return HandTexel(tile, x * 2 + 1, y * 2 + 1);
        foreach (var (dx, dy) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            var p = HandTexel(tile, x * 2 + dx, y * 2 + dy)!.Value;
            if (p.A >= 128) return p;
        }
        return Clear;
    }

    private static (byte R, byte G, byte B, byte A) HandTone((byte R, byte G, byte B, byte A) c, double delta) => Rgb(c.R + delta, c.G + delta, c.B + delta);

    /// <summary>
    /// Boden der Rinne: Bretter, die Maserung läuft in <paramref name="along"/> (längs der Rinne); zwei Fugen teilen den Boden in drei
    /// Bretter, in der Mitte ist das Holz blankgerutscht und heller, dazu feine Schleifspuren.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) HandFloor(int along, int across, double n)
    {
        if (across is 12 or 20) return Rgb(66 + n * 5, 46 + n * 4, 28 + n * 3);
        var c = Timber32(6121, along, across, (178, 138, 88));
        double centre = System.Math.Exp(-System.Math.Pow((across - 16) / 5.5, 2));
        double scuff = Hashing.Unit(6122, along / 5, across, 2) < 0.1 ? 12 : 0;
        double edge = across is 13 or 21 ? 10 : across is 11 or 19 ? -10 : 0;
        return HandTone(c, centre * 16 + scuff + edge + n * 3);
    }

    /// <summary>Trichterdauben: senkrecht, je vier Pixel (acht Bildpunkte) breit, jede mit eigenem Ton, dunkler Fuge und heller Kante.</summary>
    private static (byte R, byte G, byte B, byte A) HandStaves(int x, int y)
    {
        int stave = x / 8, col = x % 8;
        double n = Hashing.Unit(6133, x, y, 1) * 2 - 1;
        if (col == 0) return Rgb(52 + n * 5, 34 + n * 4, 20 + n * 3);
        var c = Timber32(6131, y, x, (176, 132, 82));
        double tone = (Hashing.Unit(6132, stave, 0, 1) - 0.5) * 24 + (col == 1 ? 12 : col == 7 ? -10 : 0);
        return HandTone(c, tone);
    }

    /// <summary>Geschmiedetes Eisen: blaugrau, flache Hammerschläge, feine Kratzer, hier und da Flugrost.</summary>
    private static (byte R, byte G, byte B, byte A) HandIron(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        var cell = Cells(6151, px, py, 8);
        double v = (Hashing.Unit(6152, cell.Id, 0, 1) - 0.5) * 8 + (cell.D2 - cell.D1 < 0.9 ? -4 : 0)
            + System.Math.Clamp((cell.Cx - px + (cell.Cy - py)) * 0.8, -4, 4) + (Hashing.Unit(6153, x, y, 1) - 0.5) * 6;
        if ((x * 3 + y) % 17 == 0 && Hashing.Unit(6155, x, y / 6, 2) < 0.35) v += 14; // Kratzer
        if (Fbm(6154, px, py, 8) > 0.55 && Hashing.Unit(6156, x, y, 1) < 0.6) return Rgb(98 + v, 66 + v * 0.7, 46 + v * 0.5);
        return Rgb(72 + v, 75 + v, 86 + v);
    }

    /// <summary>Gusseisen der Getriebetrommel: dunkel, leicht körnig, mit Sandlöchern, einzelnen blanken Schleifstellen und weichem Glanz.</summary>
    private static (byte R, byte G, byte B, byte A) HandCast(int x, int y, double n)
    {
        double px = x + 0.5, py = y + 0.5;
        double v = Fbm(6161, px, py, 16) * 14 + n * 5;
        if (Hashing.Unit(6162, x, y, 2) < 0.05) v -= 22;                                          // Lunker
        if (Hashing.Unit(6163, x / 3, y / 2, 3) < 0.06) v += 16;                                  // blank geschliffen
        return Rgb(60 + v, 62 + v, 72 + v);
    }

    // ---------------- Symbole aus den Modellen ----------------

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, (byte R, byte G, byte B, byte A)[]> HandIcons = new();

    /// <summary>Welcher Block in welchem Symbol steht: Rutsche und Greifer nach Osten, der Trichter ohne Richtung.</summary>
    private static ushort HandIconBlock(int tile) => (tile - BlockRegistry.TileHandIcon0) switch
    {
        0 => Facings.Make(BlockIds.Chute, 1),
        1 => BlockIds.Hopper,
        _ => Facings.Make(BlockIds.Grabber, 1),
    };

    /// <summary>
    /// Zeichnet das Symbol aus den Quadern der Maschine, schräg von vorn rechts oben gesehen (ein Sehstrahl je Bildpunkt), jede Fläche mit
    /// ihrer Kachel, der Rand unten und rechts dunkel wie bei den Öfen.
    /// </summary>
    private static (byte R, byte G, byte B, byte A)[] DrawHandIcon(int tile)
    {
        var boxes = Models.HandIconShape(HandIconBlock(tile));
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
                    float light = hit.Normal.Y > 0.7f ? 1.14f : System.MathF.Abs(hit.Normal.Z) > 0.7f ? 0.96f : 0.68f;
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
