using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);
using Rgb3 = (double R, double G, double B);

namespace Selfcraft.Core.Meshing;

// Kacheln der Gruppe Natur (World/Nature.Blocks.cs), nach denselben Regeln wie die Wasserwelt: matt, eher dunkel, feine Zeichnung
public static partial class TextureAtlas
{
    /// <summary>Bleiches Skelett, ein wenig grau und gelblich.</summary>
    private static readonly Rgb3 Bleached = (200, 195, 180);

    /// <summary>
    /// Kachel der Gruppe in voller Feinheit, null für alle anderen. Verzweigtes Laub ist das gewöhnliche Laub seiner Art mit mehr und dickeren Zweigen.
    /// </summary>
    private static Texel? NatureTexel(int tile, int x, int y)
    {
        if (!Nature.IsTile(tile)) return null;
        int k = tile - BlockRegistry.TileNature0;
        if (k >= Nature.TileBranchy) return BranchyTwig(k, x, y) ?? Drawn(PlainLeafTile(k), x, y);
        return NaturePaint(k, x, y);
    }

    /// <summary>Dasselbe für die grobe Grundzeichnung (16 × 16), aus der die mittlere Farbe des Laubs kommt.</summary>
    private static Texel? NatureCoarse(int tile, int x, int y)
    {
        if (!Nature.IsTile(tile)) return null;
        int k = tile - BlockRegistry.TileNature0;
        return k >= Nature.TileBranchy ? k - Nature.TileBranchy < Nature.BranchyKinds.Length ? Pixel(PlainLeafTile(k), x, y) : Clear : NaturePaint(k, x * 2, y * 2);
    }

    private static int PlainLeafTile(int k) => BlockRegistry.Get(Trees.Def(Nature.BranchyKinds[System.Math.Min(k - Nature.TileBranchy, Nature.BranchyKinds.Length - 1)]).Leaves).TileSide;

    /// <summary>Zweige quer über das Laub, zum Ansatz hin dicker, mit heller Oberkante; null, wo keiner liegt.</summary>
    private static Texel? BranchyTwig(int k, int x, int y)
    {
        var twigs = BranchyTwigs.GetOrAdd(k, key =>
        {
            var list = new List<Twig>();
            for (int i = 0; i < 3; i++)
            {
                double x0 = Hashing.Unit(7600 + key, i, 0, 0) * 32, y0 = 4 + Hashing.Unit(7600 + key, i, 1, 0) * 24, turn = Hashing.Unit(7600 + key, i, 2, 0) * System.Math.Tau, long_ = 15 + 7 * Hashing.Unit(7600 + key, i, 3, 0);
                double x1 = x0 + System.Math.Cos(turn) * long_, y1 = y0 + System.Math.Sin(turn) * long_;
                list.Add(new(x0, y0, x1, y1, 1.35, 0));
                for (int f = 0; f < 2; f++)
                {
                    double at = 0.4 + 0.3 * f, side = turn + (f == 0 ? 0.8 : -0.75), bx = x0 + (x1 - x0) * at, by = y0 + (y1 - y0) * at;
                    list.Add(new(bx, by, bx + System.Math.Cos(side) * 7, by + System.Math.Sin(side) * 7, 0.75, 1));
                }
            }
            return [.. list];
        });
        double best = double.MaxValue;
        Twig at = default;
        for (int ox = -1; ox <= 1; ox++) // die Kachel wiederholt sich: Zweige gehen über den Rand
        for (int oy = -1; oy <= 1; oy++)
            if (Nearest(twigs, x + 0.5 + ox * TileSize, y + 0.5 + oy * TileSize) is var (off, twig) && off < best) (best, at) = (off, twig);
        if (best > 0) return null;
        return Tone((88, 68, 46), (at.Level == 0 ? -4 : 6) + (best < -0.6 ? 12 : -8) + (Hashing.Unit(7601 + k, x, y, 0) - 0.5) * 16);
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, Twig[]> BranchyTwigs = new();

    private static Texel NaturePaint(int k, int x, int y)
    {
        switch (k)
        {
            case Nature.TileMilfoil: return Milfoil(k, x, y, (74, 98, 58), 4, 9, 0.5, false);
            case Nature.TileMilfoil + 1: return Milfoil(k, x, y, (92, 108, 62), 4, 9, 0.5, true, spike: true);
            case Nature.TileMilfoil + 2: return Milfoil(k, x, y, (62, 90, 66), 5.33, 12, 0.25, false);
            case Nature.TileMilfoil + 3: return Milfoil(k, x, y, (74, 102, 70), 5.33, 12, 0.25, true);
            case Nature.TileMilfoil + 4: return Milfoil(k, x, y, (112, 142, 84), 4, 13, 0.9, false);
            case Nature.TileMilfoil + 5: return Milfoil(k, x, y, (130, 158, 98), 4, 13, 0.9, true);
            case Nature.TileSeaLace: return Streaked(200, x, y, (112, 92, 52), 26);
            case Nature.TileIrishMoss: return MossLobes(x, y);
            case Nature.TileEelgrass: return Ribbons(204, x, y, (160, 146, 70), 7, 1.25, 0.3);
            case Nature.TileEelgrass + 1: return Ribbons(205, x, y, (164, 106, 58), 7, 1.25, 0.3);
            case Nature.TileEelgrass + 2: return Ribbons(206, x, y, (138, 64, 56), 7, 1.25, 0.3);
            case >= Nature.TileCoral and < Nature.TileDead:
            {
                var coral = Nature.Corals[k - Nature.TileCoral];
                return ReefTexel(210 + k, coral.Form, coral.Rgb, x, y);
            }
            case >= Nature.TileDead and < Nature.TileSponge: return DeadTexel(k, (ReefForm)(k - Nature.TileDead), x, y);
            case >= Nature.TileSponge and < Nature.TileSponge + 4: return Pitted(250 + k, x, y, Nature.SpongeColours[k - Nature.TileSponge].Rgb, 0.2);
            case >= Nature.TileSponge + 4 and < Nature.TileArms:
            {
                // glatte Haut: weiche Flecken, nur wenige feine Poren
                var c = Nature.SpongeColours[k - Nature.TileSponge - 4].Rgb;
                return WaterTone((c.R + 8, c.G + 6, c.B + 6), (Fbm(6700 + k, x, y, 16) - 0.5) * 36 + WaterGrit(250 + k, x, y, 7) - (Hashing.Unit(6701 + k, x, y, 0) < 0.035 ? 30 : 0));
            }
            case >= Nature.TileArms and < Nature.TileFoot: return AnemoneArms(k - Nature.TileArms, x, y);
            case >= Nature.TileFoot and < Nature.TileCrust: return Streaked(280 + k, x, y, Nature.Anemones[k - Nature.TileFoot].Foot, 18);
            case >= Nature.TileCrust and < Nature.TileRibbon: return CrustTexel(k, x, y, Nature.CrustColours[k - Nature.TileCrust].Rgb);
            case >= Nature.TileRibbon and < Nature.TileFringe: return RibbonTexel(k, x, y, Nature.RibbonColours[k - Nature.TileRibbon].Rgb);
            case >= Nature.TileFringe and < Nature.TileShroom: return FringeTexel(k, x, y, Nature.FringeColours[k - Nature.TileFringe].Rgb);
            case >= Nature.TileShroom and < Nature.TileWormFan: return ShroomGills(k, x, y, Nature.ShroomColours[k - Nature.TileShroom].Rgb);
            case Nature.TileWormFan: return WormPlume(x, y, (196, 176, 150), (150, 74, 60));
            case Nature.TileWormRed: return WormPlume(x, y, (150, 44, 44), (184, 84, 74));
            case Nature.TileWormTube: return Streaked(300, x, y, (176, 164, 140), 26);
            case >= Nature.TileRock and < Nature.TileCobble: return ReefRockTexel(k, x, y, Nature.RockColours[k - Nature.TileRock].Rgb);
            case Nature.TileCobble: return CoralRubble(x, y);
            case >= Nature.TileMat and < Nature.TileLichen: return MatTexel(k - Nature.TileMat, x, y);
            case Nature.TileLichen or Nature.TileLichen + 1: return BeardStrands(x, y, k == Nature.TileLichen + 1);
            case Nature.TileLichen + 2 or Nature.TileLichen + 3: return LaceNet(x, y, k == Nature.TileLichen + 3);
            case Nature.TileHaySide: return OldHaySide(x, y);
            case Nature.TileHayEnd: return OldHayEnd(x, y);
            case Nature.TileHide: return DriedHide(x, y);
            case Nature.TileOldBone: return Streaked(310, x, y, (188, 174, 146), 26);
            case Nature.TileTuleStalk: return Rgb3Tone((104, 124, 66), (Value(6811, x * 2, y, 8) - 0.5) * 20 + (y > 24 ? (y - 24) * -2.4 : 0) + (Hashing.Unit(6812, x, y, 0) - 0.5) * 9);
            case Nature.TileTuleSpike: return Rgb3Tone((116, 92, 64), ((x + y) % 4 < 2 ? 12 : -12) + (Hashing.Unit(6813, x, y, 0) - 0.5) * 24);
            case Nature.TileTuleRoot: return Rgb3Tone((112, 84, 56), (Fbm(6814, x, y, 8) - 0.5) * 50 + (y % 9 == 0 ? -20 : 0) + (Hashing.Unit(6815, x, y, 0) - 0.5) * 14);
            case Nature.TileThatch: return Rgb3Tone((186, 168, 106), (Value(6816, x, y * 3, 4) - 0.5) * 44 + (Hashing.Unit(6817, x, y / 6, 0) < 0.12 ? -28 : 0) + (Hashing.Unit(6818, x, y, 0) - 0.5) * 12);
            case Nature.TileBracelet: return Content.ShelfArt.JewelIcon(Content.DecoJewels.Coral, x, y);
            default: return Clear;
        }
    }

    private static Texel Rgb3Tone(Rgb3 c, double v) => Rgb(c.R + v, c.G + v, c.B + v * 0.8);

    // ---------------- Kräuter ----------------

    /// <summary>
    /// Tausendblatt: Quirle gefiederter Blätter um den Stängel, je <paramref name="every"/> Bildpunkte einer (32 teilt sich ganz, so passen die Stücke
    /// übereinander). <paramref name="open"/>: wie weit die Fiedern stehen. Die Spitze läuft aus, beim ährigen steht darin die rötliche Blütenähre.
    /// </summary>
    private static Texel Milfoil(int k, int x, int y, Rgb3 c, double every, double reach, double open, bool tip, bool spike = false)
    {
        double px = x + 0.5, py = y + 0.5, stem = 16 + 1.3 * System.Math.Sin(py * System.Math.Tau / TileSize), dx = System.Math.Abs(px - stem);
        if (spike && y < 11)
        {
            if (dx < 1.6 - 0.6 * System.Math.Max(0, 3 - y) / 3 && y > 0) return WaterTone((146, 92, 78), ((y + (int)px) % 3 == 0 ? -20 : 8) + WaterGrit(k, x, y, 16));
            return Clear;
        }
        double size = tip ? System.Math.Clamp((py + 3) / 22, 0.2, 1) : 1, wide = reach * size;
        double step = (py + dx * 0.62 + 64 * every) % every; // die Blätter zeigen nach oben
        if (dx < 0.75) return tip && py < 2 ? Clear : WaterTone((c.R + 26, c.G - 6, c.B - 6), WaterGrit(k, x, y, 12));
        if (dx > wide) return Clear;
        bool rib = step < 0.95, leaflet = ((int)(dx * 1.02) & 1) == 0 && step < every * (0.45 + 0.35 * open) * (1.1 - 0.7 * dx / wide);
        if (!rib && !leaflet) return Clear;
        return WaterTone(c, (rib ? -6 : 8) + 18 * dx / wide - 8 + WaterGrit(k, x, y, 14));
    }

    /// <summary>Knorpeltang: flache, mehrfach gegabelte Lappen, oben breit und gekräuselt.</summary>
    private static Texel MossLobes(int x, int y)
    {
        var (off, at) = Nearest(IrishTwigs.Value, x + 0.5, y + 0.5);
        double wide = at.Level * 0.55; // die Lappen werden nach oben breiter statt schmaler
        if (off > wide) return Clear;
        return WaterTone((118 + at.Level * 6, 58 + at.Level * 12, 58 + at.Level * 4), (off > wide - 0.8 ? 16 : -6) + WaterGrit(203, x, y, 14));
    }

    private static readonly System.Lazy<Twig[]> IrishTwigs = new(() => Grown(6484, 4, 4, 9, 0.78, 0.44, 0.9));
    private static readonly System.Lazy<Twig[]> LaceTwigs = new(() => Grown(6485, 3, 6, 7.5, 0.88, 0.3, 0.75));

    // ---------------- Korallen ----------------

    private static Texel ReefTexel(int k, ReefForm form, Rgb3 c, int x, int y)
    {
        switch (form)
        {
            case ReefForm.Tube: // Ringe um die Röhre, dazwischen feine Längsrillen
            {
                double ring = System.Math.Sin((y + 1.2 * Value(6702 + k, x, y, 8)) * System.Math.Tau / 5.33);
                return WaterTone(c, ring * 12 + (x % 3 == 0 ? -9 : 3) + (y < 3 ? 22 : 0) + WaterGrit(k, x, y, 12));
            }
            case ReefForm.Shrub: // rau, mit hellen Polypen und hellen Enden
                return WaterTone(c, (Fbm(6703 + k, x, y, 8) - 0.5) * 34 + (Hashing.Unit(6704 + k, x / 2, y / 2, 0) < 0.2 ? 24 : 0) + (y < 5 ? (5 - y) * 7 : 0) + WaterGrit(k, x, y, 12));
            default: return CoralTexel(k, (CoralForm)System.Math.Min((int)form, 3), c, x, y);
        }
    }

    /// <summary>Totes Skelett: bleich, die Zeichnung der lebenden Koralle noch zu ahnen, in Vertiefungen grünlich.</summary>
    private static Texel DeadTexel(int k, ReefForm form, int x, int y)
    {
        var t = form >= ReefForm.Table ? Pitted(320 + k, x, y, Bleached, 0.18) : ReefTexel(320 + k, form, Bleached, x, y);
        if (t.A == 0) return t;
        double stain = System.Math.Max(0, Fbm(6705, x, y, 16) - 0.56) * 160;
        return Rgb(t.R - stain, t.G - stain * 0.75, t.B - stain);
    }

    private static Texel AnemoneArms(int which, int x, int y)
    {
        var (key, _, arm, tipColour, _) = Nature.Anemones[which];
        bool striped = key.StartsWith("stripe");
        double px = x + 0.5, rise = TileSize - y - 0.5;
        for (int i = 0; i < 11; i++)
        {
            double u = Hashing.Unit(6731 + which, i, 0, 0), high = 21 + 10 * Hashing.Unit(6731 + which, i, 1, 0) - System.Math.Abs(i - 5) * 1.6;
            if (rise > high) continue;
            double t = rise / TileSize, at = 16 + (i - 5) * (1.1 + 1.9 * t) + 1.3 * System.Math.Sin(rise * 0.4 + u * 6) * t;
            if (System.Math.Abs(px - at) > 0.85) continue;
            double tip = System.Math.Clamp((rise - high + 5) / 5, 0, 1);
            if (striped && (int)(rise / 3) % 2 == 1) tip = 0.85;
            return WaterTone((arm.R + (tipColour.R - arm.R) * tip, arm.G + (tipColour.G - arm.G) * tip, arm.B + (tipColour.B - arm.B) * tip), (u - 0.5) * 18 + WaterGrit(270, x, y, 10));
        }
        return Clear;
    }

    /// <summary>Kruste: kleine sternförmige Kelche auf glattem Grund.</summary>
    private static Texel CrustTexel(int k, int x, int y, Rgb3 c)
    {
        int cx = x / 4, cy = y / 4;
        double ox = x % 4 - 1.5 - (cy & 1), oy = y % 4 - 1.5, d = System.Math.Sqrt(ox * ox + oy * oy);
        bool cup = Hashing.Unit(6710 + k, cx, cy, 0) < 0.72;
        return WaterTone(c, (Fbm(6711 + k, x, y, 16) - 0.5) * 34 + (cup ? d < 0.9 ? -24 : d < 1.9 ? 14 : 0 : 0) + WaterGrit(330 + k, x, y, 10));
    }

    /// <summary>Rüschen: senkrecht gerippt, der obere Saum hell.</summary>
    private static Texel RibbonTexel(int k, int x, int y, Rgb3 c) =>
        WaterTone(c, (x % 4 < 1 ? -14 : x % 4 == 2 ? 10 : 0) + (y < 4 ? 30 - y * 5 : 0) - y * 0.7 + (Fbm(6712 + k, x, y, 8) - 0.5) * 20 + WaterGrit(330 + k, x, y, 9));

    private static Texel FringeTexel(int k, int x, int y, Rgb3 c)
    {
        double px = x + 0.5, rise = TileSize - y - 0.5;
        for (int i = 0; i < 9; i++)
        {
            double u = Hashing.Unit(6713 + k, i, 0, 0), high = 18 + 13 * Hashing.Unit(6713 + k, i, 1, 0), t = rise / TileSize;
            if (rise > high) continue;
            double at = 16 + (i - 4) * (1.4 + 2 * t) + System.Math.Sin(rise * 0.5 + u * 7) * t * 1.4, d = System.Math.Abs(px - at);
            bool hair = d < 2.4 && (rise + d * -0.9 + 40) % 4 < 1.1; // kurze Fiederchen nach oben
            if (d > 0.7 && !hair) continue;
            return WaterTone(c, 34 * t - 18 + (hair && d > 0.7 ? 10 : 0) + (u - 0.5) * 16 + WaterGrit(330 + k, x, y, 10));
        }
        return Clear;
    }

    /// <summary>Hut der Pilzkoralle: Lamellen, die von der Mitte ausstrahlen.</summary>
    private static Texel ShroomGills(int k, int x, int y, Rgb3 c)
    {
        double dx = x - 15.5, dy = y - 15.5, d = System.Math.Sqrt(dx * dx + dy * dy), a = System.Math.Atan2(dy, dx);
        return WaterTone(c, System.Math.Sin(a * 22) * System.Math.Min(1, d / 7) * 15 + (d < 3 ? -18 : 0) + (d > 13 ? 12 : 0) + (Fbm(6714 + k, x, y, 8) - 0.5) * 16 + WaterGrit(330 + k, x, y, 8));
    }

    /// <summary>Federkranz eines Wurms: Strahlen vom Ansatz unten in der Mitte, gebändert.</summary>
    private static Texel WormPlume(int x, int y, Rgb3 c, Rgb3 band)
    {
        double dx = x + 0.5 - 16, rise = TileSize - y - 0.5, d = System.Math.Sqrt(dx * dx + rise * rise), a = System.Math.Atan2(dx, rise);
        if (System.Math.Abs(a) > 1.15 || d > 29 - 3 * System.Math.Abs(a)) return Clear;
        double ray = (a + 1.2) * 7.5, off = System.Math.Abs(ray - System.Math.Floor(ray) - 0.5) / 7.5 * d;
        if (off > 0.55 + d * 0.022 && d > 6) return Clear;
        return WaterTone((int)(d / 5) % 2 == 1 ? band : c, d * 0.7 - 12 + WaterGrit(340, x, y, 12));
    }

    /// <summary>Korallenfels in den drei weiteren Farben: gezeichnet wie der erste, die eigene Farbe in vier Tönen, dazwischen einzelne Flecken in Ocker und Altrosa.</summary>
    private static Texel ReefRockTexel(int k, int x, int y, Rgb3 c) => ReefCrusts(k, x, y, (pick, kind) =>
        pick < 0.09 ? (150, 128, 90) : pick < 0.16 ? (146, 106, 98)
        : kind < 0.3 ? c : kind < 0.55 ? (c.R + 14, c.G + 12, c.B + 10) : kind < 0.8 ? (c.R - 14, c.G - 12, c.B - 12) : (c.R * 0.8 + 24, c.G * 0.8 + 30, c.B * 0.8 + 20));

    /// <summary>
    /// Bruchstein aus Korallenstücken: rundliche Brocken in den Farben des Riffs, jeder mit Kelchen, in hellem Lehm. Die Kachel setzt sich ringsum fort.
    /// </summary>
    private static Texel CoralRubble(int x, int y)
    {
        double px = x + 0.5, py = y + 0.5, near = 99, next = 99;
        int stone = 0;
        for (int cx = -1; cx <= 4; cx++)
        for (int cy = -1; cy <= 4; cy++)
        {
            int n = (cx & 3) + (cy & 3) * 4;
            double sx = (cx + 0.5 + 0.55 * (Hashing.Unit(6730, n, 0, 0) - 0.5) + 0.25 * (cy & 1)) * 8, sy = (cy + 0.5 + 0.55 * (Hashing.Unit(6730, n, 1, 0) - 0.5)) * 8;
            double d = System.Math.Sqrt((px - sx) * (px - sx) * 0.8 + (py - sy) * (py - sy) * 1.15);
            if (d < near) (next, near, stone) = (near, d, n); else if (d < next) next = d;
        }
        double edge = next - near;
        if (edge < 1.1) return Rgb3Tone((168, 150, 122), (Hashing.Unit(6732, x, y, 0) - 0.5) * 20 - 26 + edge * 14);
        Rgb3[] colours = [(170, 128, 118), (168, 146, 104), (128, 106, 134), (134, 108, 82), (120, 134, 100), (108, 122, 144), (196, 188, 170)];
        var c = colours[(int)(Hashing.Unit(6733, stone, 0, 0) * colours.Length)];
        bool cup = (x + stone) % 3 == 1 && (y + stone / 3) % 3 == 1 && Hashing.Unit(6734, x, y, 0) < 0.7;
        return Rgb3Tone(c, System.Math.Min(edge, 4) * 5 - 14 + (cup ? -26 : 0) + (Hashing.Unit(6735, x, y, 0) - 0.5) * 16);
    }

    // ---------------- An Land ----------------

    /// <summary>
    /// Bakterienmatte: ein schleimiger Belag in weichen Flecken, der zur nächsten Farbe hin verläuft, mit schmalen Falten und hellen Kalkkörnern; die
    /// kühleren sind dunkler. Matt, denn das Licht im Spiel zieht die Farben noch an.
    /// </summary>
    private static Texel MatTexel(int step, int x, int y)
    {
        Rgb3 c = Nature.Mats[step].Rgb, next = step < 3 ? Nature.Mats[step + 1].Rgb : (58, 74, 46);
        double t = System.Math.Clamp(Cloud(6742 + step, x, y, 16) * 2.4 - 0.95, 0, 1) * 0.6, crease = System.Math.Abs(Soft(6740 + step, x, y, 16) + 0.35 * Soft(6741 + step, x, y, 8) - 0.68);
        double v = (Cloud(6745 + step, x, y, 8) - 0.5) * 30 + (crease < 0.018 ? -20 : crease < 0.045 ? 8 : 0) + (Hashing.Unit(6743 + step, x, y, 0) - 0.5) * 12;
        if (Hashing.Unit(6744 + step, x / 2, y / 2, 0) < 0.03) v += 18;
        double r = c.R + (next.R - c.R) * t, g = c.G + (next.G - c.G) * t, b = c.B + (next.B - c.B) * t, grey = (r + g + b) / 3;
        return Rgb3Tone((r + (grey - r) * 0.34, g + (grey - g) * 0.34, b + (grey - b) * 0.34), v - 6);
    }

    /// <summary>Bartflechte: viele feine, graugrüne Fäden, die sich nach unten verzweigen; am Ende verschieden lang.</summary>
    private static Texel BeardStrands(int x, int y, bool end)
    {
        double px = x + 0.5, py = y + 0.5;
        for (int i = 0; i < 12; i++)
        {
            double u = Hashing.Unit(6750, i, 0, 0), low = end ? 13 + 19 * Hashing.Unit(6751, i, 0, 0) : 99;
            if (py > low) continue;
            double at = (i + 0.5) * TileSize / 12.0 + 1.5 * System.Math.Sin(py * System.Math.Tau / TileSize * (1 + i % 2) + u * 6.3), d = System.Math.Abs(px - at);
            if (end) d /= System.Math.Clamp((low - py) / 9, 0.35, 1);
            bool hair = d < 2.2 && (py - d * 0.8 + i * 1.7 + 32) % 4 < 0.9;
            if (d > 0.72 && !hair) continue;
            return Rgb3Tone((146, 158, 122), (u - 0.5) * 34 + (hair && d > 0.72 ? -12 : 4) + (Hashing.Unit(6752, x, y, 0) - 0.5) * 14);
        }
        return Clear;
    }

    /// <summary>Spitzenflechte: ein hängendes Netz mit Maschen wie Klöppelspitze.</summary>
    private static Texel LaceNet(int x, int y, bool end)
    {
        double px = x + 0.5 + 1.3 * System.Math.Sin((y + 0.5) * System.Math.Tau / TileSize), py = y + 0.5;
        // zwei gekreuzte Scharen von Fäden, 32 teilt sich ganz
        double wave = 1.4 * System.Math.Sin(px * System.Math.Tau / 16), a = (px + py + wave + 64) % 5.333, b = (px - py + wave + 64) % 5.333;
        bool thread = a < 1.15 || b < 1.15;
        double side = System.Math.Abs(x + 0.5 - 16), low = 32 - 6 * System.Math.Abs(System.Math.Sin(px * 0.42)) - side * 0.5;
        if (side > 15 - (end ? py * 0.12 : 0) || end && py > low || !thread || Hashing.Unit(6760, (int)(px / 4), y / 4, end ? 1 : 0) < 0.12) return Clear;
        return Rgb3Tone((168, 176, 142), (a < 1.15 && b < 1.15 ? 16 : -4) + (Hashing.Unit(6761, x, y, 0) - 0.5) * 16);
    }

    /// <summary>Altes Heu: ausgeblichen, graubraun, mit dunklen, modrigen Stellen und losen Halmen.</summary>
    private static Texel OldHaySide(int x, int y)
    {
        double shift = Hashing.Unit(6770, x, 0, 0) * 11, tone = Hashing.Unit(6771, x, (int)((y + shift) / 9), 0), rot = System.Math.Max(0, Fbm(6772, x, y, 16) - 0.52) * 210;
        double v = (tone - 0.5) * 56 + (Hashing.Unit(6773, x, y, 0) - 0.5) * 12;
        double cross = (x * 0.55 + y + 6 * Hashing.Unit(6774, x / 12, y / 11, 0)) % 11;
        if (cross < 0.8 && Hashing.Unit(6775, x / 9, y / 8, 0) < 0.5) v += 26;
        return Rgb3Tone((142, 132, 106), v - rot);
    }

    /// <summary>Die Schnittseite: Halmenden dicht an dicht, verschieden dick und verschoben, die meisten hohl und zerdrückt.</summary>
    private static Texel OldHayEnd(int x, int y)
    {
        var (d1, d2, id, _, _) = Cells(6776, x, y, 4);
        double tone = Hashing.Unit(6777, id, 0, 0), rot = System.Math.Max(0, Fbm(6779, x, y, 16) - 0.45) * 170;
        double v = (tone - 0.5) * 46 + (d2 - d1 < 0.55 ? -20 : 0) + (d1 < 0.75 && tone > 0.55 ? -30 : 0) + (Hashing.Unit(6778, x, y, 0) - 0.5) * 12;
        return Rgb3Tone((142, 132, 106), v - rot);
    }

    /// <summary>Vertrocknete Haut: ledrig, in Falten gezogen, mit Rissen und fahlen Stellen.</summary>
    private static Texel DriedHide(int x, int y)
    {
        double fold = System.Math.Sin((x * 0.35 + Value(6780, x, y, 8) * 5) * 1.6), crack = System.Math.Abs(Value(6781, x, y, 8) - 0.5);
        return Rgb3Tone((104, 92, 78), fold * 9 + (Fbm(6782, x, y, 16) - 0.5) * 40 + (crack < 0.025 ? -34 : 0) + (Hashing.Unit(6783, x, y, 0) - 0.5) * 14);
    }
}
