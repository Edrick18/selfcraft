using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

// Wildnis, Gruppe Klimazonen: Kacheln ab BlockRegistry.TileClimate0
public static partial class TextureAtlas
{
    /// <summary>
    /// Wie der Flächenbau eine Kachel der Gruppe wenden darf (siehe <see cref="Orientation"/>): Böden von oben drehen und spiegeln, Seiten mit
    /// einer Narbe nur spiegeln.
    /// </summary>
    private static int ClimateOrientation(int k) => (ClimateTile)k switch
    {
        ClimateTile.FirnTop or ClimateTile.IceTop or ClimateTile.SnowyIceTop or ClimateTile.StonySand or ClimateTile.CrackedTop or ClimateTile.HeathTop
            or ClimateTile.MossTop or ClimateTile.LichenTop or ClimateTile.DryTurfTop => 2,
        ClimateTile.FirnSide or ClimateTile.IceSide or ClimateTile.CrackedSide or ClimateTile.HeathSide or ClimateTile.MossSide or ClimateTile.LichenSide
            or ClimateTile.DryTurfSide => 1,
        _ => 0,
    };

    /// <summary>Kachel <paramref name="k"/> der Gruppe (0 bis <see cref="BlockRegistry.ClimateTiles"/> − 1) an der Stelle (x, y) im 32er-Raster.</summary>
    private static Texel? ClimateTexel(int k, int x, int y)
    {
        double px = x + 0.5, py = y + 0.5;
        int seed = 88000 + k * 131;
        switch ((ClimateTile)k)
        {
            case ClimateTile.FirnTop: return FirnHi(seed, px, py, 0);
            case ClimateTile.FirnSide: return FirnHi(seed, px, py, 1);
            case ClimateTile.IceTop: return IceHi(seed, px, py);
            case ClimateTile.IceSide: return IceSideHi(seed, px, py);
            case ClimateTile.SnowyIceTop:
            {
                // Schnee in Wehen auf dem Eis, dazwischen schaut es blau durch
                double edge = System.Math.Clamp((Fbm(seed + 9, px, py, 16) + 0.55) / 0.45, 0.45, 1);
                var snow = FirnHi(seed + 1, px, py, 0);
                var ice = IceHi(seed, px, py);
                return Rgb(ice.R + (snow.R - ice.R) * edge, ice.G + (snow.G - ice.G) * edge, ice.B + (snow.B - ice.B) * edge);
            }
            case ClimateTile.StonySand: return StonySandHi(seed, px, py);
            case ClimateTile.CrackedTop: return CrackedHi(seed, px, py);
            case ClimateTile.CrackedSide:
            {
                var soil = SoilHi(seed, px, py, DryEarth, 0);
                double top = System.Math.Clamp((5 + Value(seed + 1, px, 0, 8) * 3 - py) / 3, 0, 1); // oben ausgebleicht
                return Rgb(soil.Item1 * 0.86 + top * 26, soil.Item2 * 0.84 + top * 24, soil.Item3 * 0.82 + top * 18);
            }
            case ClimateTile.HeathTop: return HeathSoilHi(seed, px, py);
            case ClimateTile.HeathSide: return TurfSide(seed, px, py, HeathSoilHi, 5);
            case ClimateTile.MossTop: return MossGroundHi(seed, px, py);
            case ClimateTile.MossSide: return TurfSide(seed, px, py, MossGroundHi, 8);
            case ClimateTile.LichenTop: return LichenGroundHi(seed, px, py);
            case ClimateTile.LichenSide: return TurfSide(seed, px, py, LichenGroundHi, 6);
            case ClimateTile.DryTurfTop: return DryTurfHi(seed, px, py);
            case ClimateTile.DryTurfSide: return TurfSide(seed, px, py, DryTurfHi, 7);

            case ClimateTile.CactusSkin: return CactusSkinHi(seed, px, py);
            case ClimateTile.CactusCap:
            {
                double light = Fbm(seed, px, py, 8) * 10;
                bool wool = Hashing.Unit(seed, x / 2, y / 2, 5) < 0.12;
                return wool ? Rgb(196 + light, 190 + light, 150 + light) : Rgb(112 + light, 138 + light, 90 + light * 0.8);
            }
            case ClimateTile.CactusFlower:
            {
                double light = Value(seed, px, py, 4) * 12 + (32 - py) * 0.7;
                return Rgb(222 + light, 190 + light * 0.8, 92 + light);
            }
            case ClimateTile.PearPad:
            {
                // Dornenpolster im Rautenmuster auf glattem, matt grünem Glied
                double light = Fbm(seed, px, py, 16) * 14 + (16 - py) * 0.35;
                int row = y / 4, col = (x + (row & 1) * 3) / 6;
                double dx = px - (col * 6 - (row & 1) * 3 + 3), dy = py - (row * 4 + 2);
                double d = dx * dx + dy * dy;
                if (d < 0.6) return Rgb(196, 192, 150);
                if (d < 2.6) return Rgb(96 + light, 118 + light, 78 + light * 0.7);
                return Rgb(126 + light, 150 + light, 104 + light * 0.8);
            }
            case ClimateTile.PearFruit:
            {
                double light = Fbm(seed, px, py, 8) * 12 - (py - 16) * 0.8;
                return Rgb(168 + light, 44 + light * 0.4, 66 + light * 0.5);
            }

            case ClimateTile.DryShrub: return DryShrubHi(seed, px, py);
            case ClimateTile.DryGrass: return Blades(seed, px, py, count: 17, minHeight: 11, maxHeight: 30, (176, 158, 110), seedHeads: 0);
            case ClimateTile.SavannaGrass: return SavannaGrassHi(seed, px, py);
            case ClimateTile.SilverGrass: return Blades(seed, px, py, count: 22, minHeight: 12, maxHeight: 31, (146, 152, 116), seedHeads: 0.3);
            case ClimateTile.CottonGrass: return CottonGrassHi(seed, px, py);
            case ClimateTile.Heather: return HeatherHi(seed, px, py);
            case ClimateTile.HeatherTop: return HeatherTopHi(seed, px, py);
            case ClimateTile.Broom: return BroomHi(seed, px, py);
            case ClimateTile.DwarfShrub: return DwarfShrubHi(seed, px, py, top: false);
            case ClimateTile.DwarfShrubTop: return DwarfShrubHi(seed, px, py, top: true);
            case ClimateTile.LichenTuft: return LichenTuftHi(seed, px, py);
            default: return null;
        }
    }

    // ---------------- Schnee und Eis ----------------

    /// <summary>Firn: alter, verharschter Schnee mit vom Wind geriffelter Oberfläche; an der Seite dünne graublaue Lagen.</summary>
    private static Texel FirnHi(int seed, double x, double y, double layers)
    {
        double h(double a, double b) => Fbm(seed, a, b, 16) * 0.75 + System.Math.Sin((b + Fbm(seed + 2, a, b, 16) * 6) * System.Math.PI / 8) * 0.12;
        double light = Relief(h, x, y) * 16 + h(x, y) * 8;
        double glint = Hashing.Unit(seed, (int)x, (int)y, 5) < 0.02 ? 14 : 0;
        double blue = System.Math.Max(0, -h(x, y)) * 14;
        if (layers > 0)
        {
            double band = System.Math.Sin((y + Value(seed + 7, x, y, 16) * 2.5) * System.Math.PI / 4);
            blue += layers * System.Math.Max(0, band - 0.55) * 26;
        }
        return Rgb(214 + light - blue + glint, 221 + light - blue * 0.55 + glint, 232 + light + glint);
    }

    /// <summary>
    /// Eis von oben: dunkles Wasser scheint durch (große weiche Flecken), darin helle Sprünge mit einem trüben Saum und Schnüre kleiner
    /// Luftblasen. Der Block ist undurchsichtig; die Tiefe kommt allein aus der Zeichnung.
    /// </summary>
    private static Texel IceHi(int seed, double x, double y)
    {
        double deep = Fbm(seed, x, y, 16);
        double r = 76 + deep * 24, g = 102 + deep * 22, b = 110 + deep * 18; // 0.44: dunkles Eis, unter dem das Wasser steht (vorher grell hellblau: 118 | 162 | 190)
        double wx = x + Fbm(seed + 3, x, y, 16) * 5, wy = y + Fbm(seed + 4, x, y, 16) * 5;
        var (d1, d2, id, _, _) = Cells(seed + 5, wx, wy, 16);
        double gap = d2 - d1;
        double plate = (Hashing.Unit(seed, id, 0, 6) - 0.5) * 5;
        // Sprünge laufen nur stellenweise und klingen aus, sonst sähe die Fläche wie Glasmosaik aus
        double open = System.Math.Clamp((Value(seed + 6, x, y, 16) - 0.05) / 0.4, 0, 1);
        double crack = gap < 0.6 ? 46 : gap < 2.8 ? (2.8 - gap) / 2.2 * 18 : 0;
        r += crack * open; g += crack * open * 0.8; b += crack * open * 0.55;
        double bubble = Hashing.Unit(seed, (int)x, (int)y, 7) < 0.03 && Value(seed + 8, x, y, 8) > 0 ? 34 : 0;
        double sheen = (Hashing.Unit(seed, (int)x, (int)y, 9) - 0.5) * 4;
        return Rgb(r + plate + bubble + sheen, g + plate + bubble + sheen, b + plate * 0.6 + bubble * 0.6 + sheen);
    }

    /// <summary>Eis von der Seite: oben hell und trüb, nach unten klar und dunkler, mit senkrechten Schlieren.</summary>
    private static Texel IceSideHi(int seed, double x, double y)
    {
        double t = y / TileSize, streak = Value(seed, x, y * 0.25, 4) * 8 + Fbm(seed + 1, x, y, 16) * 12;
        double crack = System.Math.Abs(x - 9 - Value(seed + 2, 0, y, 8) * 5) < 0.6 && y > 6 && y < 27 ? 40 : 0;
        return Rgb(140 - t * 62 + streak + crack, 172 - t * 58 + streak + crack * 0.8, 182 - t * 56 + streak * 0.7 + crack * 0.5);
    }

    // ---------------- Böden ----------------

    private static readonly (int R, int G, int B) DryEarth = (150, 116, 80);

    /// <summary>Wüstenpflaster: Sand wie nebenan, darauf vom Wind freigeblasene Steine in Ocker, Rotbraun und Grau.</summary>
    private static Texel StonySandHi(int seed, double x, double y)
    {
        var (d1, _, id, cx, cy) = Cells(seed, x, y, 8);
        double size = 0.9 + Hashing.Unit(seed, id, 0, 2) * 2.4, wobble = Value(seed + 1, x, y, 2) * 0.35;
        double shadowDist = System.Math.Sqrt((x - cx - 0.9) * (x - cx - 0.9) + (y - cy - 0.9) * (y - cy - 0.9));
        if (Hashing.Unit(seed, id, 0, 3) < 0.8 && d1 + wobble < size)
        {
            double k = Hashing.Unit(seed, id, 0, 4), light = ((cx - x) + (cy - y)) * 9 / size + Value(seed + 5, x, y, 2) * 6;
            (int, int, int) c = k < 0.35 ? (168, 148, 116) : k < 0.6 ? (146, 122, 100) : k < 0.85 ? (154, 146, 132) : (122, 110, 98);
            return Tone(c, light);
        }
        double shade = Hashing.Unit(seed, id, 0, 3) < 0.8 && shadowDist + wobble < size ? -30 : 0;
        double grit = Hashing.Unit(seed, (int)x, (int)y, 6), speck = grit < 0.07 ? -30 : grit > 0.95 ? 14 : 0;
        double grain = (Hashing.Unit(seed, (int)x, (int)y, 7) - 0.5) * 12 + Fbm(seed + 9, x, y, 16) * 12;
        return Tone((190, 174, 138), grain + speck + shade);
    }

    /// <summary>Rissige Erde: ausgetrocknete Schollen mit hochgebogenem, hellem Rand und dunklen Spalten.</summary>
    private static Texel CrackedHi(int seed, double x, double y)
    {
        double wx = x + Fbm(seed + 8, x, y, 8) * 2.2, wy = y + Fbm(seed + 9, x, y, 8) * 2.2;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 8);
        double gap = d2 - d1, tone = (Hashing.Unit(seed, id, 0, 2) - 0.5) * 16 + Fbm(seed + 5, x, y, 16) * 12;
        if (gap < 0.75) return Tone(DryEarth, -46 + tone * 0.5);
        double rim = gap < 2 ? 9 : 0, light = ((cx - wx) + (cy - wy)) * 1.4;
        double grain = (Hashing.Unit(seed, (int)x, (int)y, 6) - 0.5) * 9;
        return Tone((DryEarth.R + 14, DryEarth.G + 14, DryEarth.B + 12), tone + rim + light + grain);
    }

    /// <summary>Heideboden: dunkler, sandiger Humus mit hellen Quarzkörnern, abgefallenen Nadeln und verstreuten lila Blüten.</summary>
    private static Texel HeathSoilHi(int seed, double x, double y)
    {
        var soil = SoilHi(seed, x, y, (98, 82, 70), 0);
        double k = Hashing.Unit(seed, (int)x, (int)y, 40), patch = Fbm(seed + 41, x, y, 16);
        if (k < 0.05 + System.Math.Max(0, patch) * 0.2) return Rgb(132 + patch * 20, 104, 130 + patch * 16);  // Blüten
        if (k > 0.965) return Rgb(150, 136, 114);                                                            // Sand
        if (k > 0.84) return Rgb(84, 88, 50);                                                                 // Grün am Boden
        return soil;
    }

    /// <summary>Moosboden: weiche, ineinanderlaufende Polster in Olivgrün, Gelbgrün und Rostrot.</summary>
    private static Texel MossGroundHi(int seed, double x, double y)
    {
        double wx = x + Fbm(seed + 8, x, y, 8) * 3, wy = y + Fbm(seed + 9, x, y, 8) * 3;
        var (d1, _, _, cx, cy) = Cells(seed, wx, wy, 4);
        double light = ((cx - wx) + (cy - wy)) * 2.6 - d1 * 3 + Fbm(seed + 3, x, y, 16) * 10 + (Hashing.Unit(seed, (int)x, (int)y, 6) - 0.5) * 14;
        // Farbflächen gehen weich ineinander über: oliv, gelbgrün in den Mulden, rostbraun auf trockenen Buckeln
        // Zum Rand hin verschwinden sie: die Abwandlungen teilen sich den Rand, eine Farbe dort zöge ein Gitter über die ganze Fläche
        double rim = System.Math.Clamp((System.Math.Min(System.Math.Min(x, 32 - x), System.Math.Min(y, 32 - y)) - 1) / 7, 0, 1);
        double kind = Fbm(seed + 21, x, y, 16) * rim + (Hashing.Unit(seed, (int)x, (int)y, 23) - 0.5) * 0.12;
        double yellow = System.Math.Clamp((kind - 0.08) / 0.2, 0, 1), rust = System.Math.Clamp((-kind - 0.34) / 0.2, 0, 1) * 0.6;
        double r = 104 + yellow * 18 + rust * 20, g = 112 + yellow * 10 - rust * 16, b = 62 + yellow * 4 - rust * 2;
        return Rgb(r + light + 4, g + light + 4, b + light * 0.8 + 4);
    }

    /// <summary>Flechtenboden: blasse, krause Rentierflechte in Ballen auf dunklem Grund, dazwischen Kies und rötliche Zwerge.</summary>
    private static Texel LichenGroundHi(int seed, double x, double y)
    {
        double wx = x + Fbm(seed + 8, x, y, 8) * 2.5, wy = y + Fbm(seed + 9, x, y, 8) * 2.5;
        var (d1, d2, id, cx, cy) = Cells(seed, wx, wy, 4);
        double fuzz = (Hashing.Unit(seed, (int)x, (int)y, 6) - 0.5) * 15; // ruhig, sonst läge über dem Land ein Tarnmuster
        double kind = Hashing.Unit(seed, id, 0, 2);
        // Lücken nur, wo ein Ballen fehlt: rundum gezogene Fugen sähen wie Pflaster aus
        if (kind > 0.86 || d2 - d1 < 0.5 && kind > 0.55) return Rgb(146 + fuzz, 140 + fuzz, 108 + fuzz * 0.8);
        double light = ((cx - wx) + (cy - wy)) * 2 + fuzz + Fbm(seed + 11, x, y, 16) * 9;
        return kind < 0.6 ? Rgb(163 + light, 162 + light, 131 + light) : Rgb(152 + light, 150 + light, 112 + light * 0.9);
    }

    /// <summary>Dürrer Grasboden: gezeichnet wie die Grasnarbe, aber strohgelb mit letzten olivgrünen Halmen und Erde, die durchscheint.</summary>
    private static Texel DryTurfHi(int seed, double x, double y)
    {
        var c = GrassTop(seed, x, y);
        double light = c.Item2 - 124, bare = Fbm(seed + 21, x, y, 8), k = Hashing.Unit(seed, (int)x, (int)y, 22);
        if (bare > 0.34 && light < 6) return Tone(DryEarth, light * 0.8 + 6);
        return k < 0.14 ? Rgb(134 + light, 134 + light, 74 + light * 0.6) : Rgb(174 + light, 157 + light, 107 + light * 0.75);
    }

    /// <summary>Seite eines bewachsenen Bodens: oben die Narbe mit gezackter Kante (<paramref name="depth"/> Pixel), darunter Erde.</summary>
    private static Texel TurfSide(int seed, double x, double y, System.Func<int, double, double, Texel> turf, double depth)
    {
        double edge = depth + Value(seed, x, 0, 8) * 2.5 + Value(seed + 1, x, 0, 4) * 1.5 + (Hashing.Unit(seed, (int)x, 0, 2) - 0.5) * 2.5;
        if (y < edge)
        {
            var c = turf(seed, x, y);
            double k = 0.96 - y / edge * 0.22;
            return Rgb(c.R * k, c.G * k, c.B * k);
        }
        var soil = SoilHi(seed + 5, x, y, SoilColor(0), 0);
        double shadow = y - edge < 1.5 ? 0.65 : 1;
        return Rgb(soil.Item1 * shadow, soil.Item2 * shadow, soil.Item3 * shadow);
    }

    // ---------------- Pflanzen ----------------

    /// <summary>Kaktushaut: senkrechte Rippen mit hellem Grat und dunkler Furche, auf dem Grat in Abständen helle Dornenbüschel.</summary>
    private static Texel CactusSkinHi(int seed, double x, double y)
    {
        const double rib = 8;
        double phase = x / rib - System.Math.Floor(x / rib), ridge = System.Math.Cos((phase - 0.5) * System.Math.PI * 2);   // 1 auf dem Grat
        int k = (int)(x / rib);
        double tuft = (y + k % 2 * 4) % 8 - 4, side = (phase - 0.5) * rib; // auf jeder zweiten Rippe versetzt
        if (System.Math.Abs(tuft) + System.Math.Abs(side) < 1.05) return Rgb(178, 178, 136);
        if (System.Math.Abs(System.Math.Abs(side) - System.Math.Abs(tuft)) < 0.5 && System.Math.Abs(side) < 2.2) return Rgb(136, 150, 108); // einzelne Dornen, schräg abstehend
        double light = ridge * 17 + Fbm(seed + 1, x, y, 16) * 10 + (Hashing.Unit(seed, (int)x, (int)y, 5) - 0.5) * 5;
        return Rgb(108 + light, 134 + light, 88 + light * 0.8);
    }

    /// <summary>Dürrer Strauch: verzweigte, graubraune Äste vom Fuß aus, an den Spitzen wenige fahle Blättchen.</summary>
    private static Texel DryShrubHi(int seed, double x, double y)
    {
        double best = double.MaxValue, tone = 0;
        bool leaf = false;
        void Branch(double x0, double y0, double angle, double length, double width, int depth, int id)
        {
            double bend = (Hashing.Unit(seed, id, 1, 20) - 0.5) * 0.7, x1 = x0 + System.Math.Cos(angle) * length, y1 = y0 - System.Math.Sin(angle) * length;
            double t = System.Math.Clamp(((x - x0) * (x1 - x0) + (y - y0) * (y1 - y0)) / (length * length), 0, 1);
            double dx = x0 + (x1 - x0) * t - x, dy = y0 + (y1 - y0) * t - y, d = System.Math.Sqrt(dx * dx + dy * dy) - width * (1 - t * 0.35);
            if (d < best) { best = d; tone = (Hashing.Unit(seed, id, 2, 20) - 0.5) * 26 - depth * 4 + (dx > 0 ? 8 : -8); }
            if (depth == 3)
            {
                double lx = x1 - x, ly = y1 - y;
                if (Hashing.Unit(seed, id, 3, 20) < 0.5 && lx * lx + ly * ly < 1.6) leaf = true;
                return;
            }
            int forks = depth == 0 ? 2 : 2 + (Hashing.Unit(seed, id, 4, 20) < 0.35 ? 1 : 0);
            for (int k = 0; k < forks; k++)
                Branch(x1, y1, angle + bend + (k - (forks - 1) / 2.0) * (0.75 + Hashing.Unit(seed, id * 4 + k, 5, 20) * 0.35), length * (0.62 + Hashing.Unit(seed, id * 4 + k, 6, 20) * 0.22),
                    width * 0.68, depth + 1, id * 4 + k + 1);
        }
        for (int stem = 0; stem < 4; stem++) Branch(16 + (stem - 1.5) * 1.2, 32, 1.57 - (stem - 1.5) * 0.5, 9.5 - System.Math.Abs(stem - 1.5), 0.95, 0, stem + 1);
        if (leaf) return Rgb(158, 146, 92);
        return best < 0.05 ? Rgb(126 + tone, 104 + tone, 80 + tone * 0.8) : Clear;
    }

    /// <summary>Savannengras: hohe, strohgelbe Halme mit überhängenden, rötlichen Rispen, am Fuß ein dichter Schopf.</summary>
    private static Texel SavannaGrassHi(int seed, double x, double y)
    {
        double up = 32 - y;
        const int stalks = 8;
        for (int k = 0; k < stalks; k++)
        {
            double h = 20 + Hashing.Unit(seed, k, 0, 60) * 11.5, t = up / h;
            if (t > 1) continue;
            double x0 = 4 + (k + Hashing.Unit(seed, k, 1, 60)) / stalks * 24, lean = (Hashing.Unit(seed, k, 2, 60) - 0.5) * 11, bx = x0 + lean * t * t;
            double dx = System.Math.Abs(x - bx), tone = (Hashing.Unit(seed, k, 3, 60) - 0.5) * 22;
            if (t > 0.72)
            {
                double plume = 1.3 * System.Math.Sin((t - 0.72) / 0.28 * System.Math.PI) + 0.3;
                if (dx < plume && Hashing.Unit(seed, (int)x, (int)y, 61) < 0.68) return Rgb(202 + tone, 176 + tone, 124 + tone * 0.8);
            }
            if (dx < 0.55) return Rgb(202 + tone - (1 - t) * 20, 180 + tone - (1 - t) * 18, 108 + tone * 0.7);
        }
        return up > 20 ? Clear : Blades(seed + 7, x, y, count: 11, minHeight: 7, maxHeight: 20, (196, 172, 100));
    }

    /// <summary>Wollgras: dünne, rötlich grüne Halme mit weißen Wollschöpfen.</summary>
    private static Texel CottonGrassHi(int seed, double x, double y)
    {
        for (int k = 0; k < 6; k++)
        {
            double h = 17 + Hashing.Unit(seed, k, 0, 60) * 12, x0 = 5 + (k + Hashing.Unit(seed, k, 1, 60)) / 6 * 22, lean = (Hashing.Unit(seed, k, 2, 60) - 0.5) * 8;
            double hx = x0 + lean, hy = 32 - h, dx = (x - hx) / 2.3, dy = (y - hy) / 2.7, d = dx * dx + dy * dy + Value(seed + 3, x, y, 2) * 0.35;
            if (d < 1) return Tone((226, 224, 214), -(y - hy) * 5 - System.Math.Max(0, x - hx) * 5);
            double t = (32 - y) / h;
            if (t < 1 && System.Math.Abs(x - (x0 + lean * t * t)) < 0.5) return Rgb(120 + t * 20, 112, 66);
        }
        return 32 - y > 15 ? Clear : Blades(seed + 7, x, y, count: 18, minHeight: 5, maxHeight: 14, (128, 126, 66));
    }

    /// <summary>Heidekraut von der Seite: aufrechte Zweige, unten dunkelgrün und holzig, oben dicht mit kleinen lila Glöckchen besetzt.</summary>
    private static Texel HeatherHi(int seed, double x, double y)
    {
        double up = 32 - y;
        for (int k = 0; k < 15; k++)
        {
            double h = 14 + Hashing.Unit(seed, k, 0, 60) * 17, t = up / h;
            if (t > 1) continue;
            double x0 = 6 + (k + Hashing.Unit(seed, k, 1, 60)) / 15 * 20, lean = (x0 - 16) * 0.55 + (Hashing.Unit(seed, k, 2, 60) - 0.5) * 5;
            double dx = System.Math.Abs(x - (x0 + lean * t)), tone = (Hashing.Unit(seed, k, 3, 60) - 0.5) * 24 + (Hashing.Unit(seed, (int)x, (int)y, 62) - 0.5) * 26;
            if (t > 0.42 && dx < 1.7 * (1.05 - t * 0.6) && Hashing.Unit(seed, (int)x, (int)y, 61) < 0.82) return Rgb(148 + tone, 110 + tone * 0.7, 144 + tone);
            if (t <= 0.5 && dx < 1.2 && Hashing.Unit(seed, (int)x, (int)y, 63) < 0.7) return Rgb(76 + tone * 0.5, 84 + tone * 0.5, 48 + tone * 0.3);
            if (dx < 0.5) return Rgb(92 + tone * 0.4, 70 + tone * 0.4, 54);
        }
        return Clear;
    }

    /// <summary>Heidekraut von oben: dichte lila Blütenstände mit grünen Lücken, am Rand ausgefranst.</summary>
    private static Texel HeatherTopHi(int seed, double x, double y)
    {
        double ex = (x - 16) / 15, ey = (y - 16) / 15;
        if (ex * ex + ey * ey + Fbm(seed + 5, x, y, 8) * 0.9 > 0.85) return Clear;
        var (d1, d2, id, cx, cy) = Cells(seed, x, y, 4);
        double k = Hashing.Unit(seed, id, 0, 31);
        if (k < 0.2) return Clear;
        double lit = ((cx - x) + (cy - y)) * 6 + (Hashing.Unit(seed, (int)x, (int)y, 32) - 0.5) * 22;
        if (d2 - d1 < 0.5) return Rgb(74, 66, 52);
        return k < 0.36 ? Rgb(92 + lit * 0.6, 98 + lit * 0.7, 56 + lit * 0.4) : k < 0.8 ? Rgb(144 + lit, 106 + lit * 0.7, 139 + lit) : Rgb(168 + lit, 134 + lit * 0.8, 162 + lit);
    }

    /// <summary>Ginster: viele dünne grüne Ruten, die aus dem Fuß auffächern, oben mit gelben Schmetterlingsblüten.</summary>
    private static Texel BroomHi(int seed, double x, double y)
    {
        double up = 32 - y;
        Texel found = Clear;
        for (int k = 0; k < 17; k++)
        {
            double h = 18 + Hashing.Unit(seed, k, 0, 60) * 13, t = up / h;
            if (t > 1) continue;
            double fan = (k + 0.5) / 17 * 2 - 1, bx = 16 + fan * 3 + fan * 11.5 * t + System.Math.Sin(t * 5 + k) * 0.6, dx = System.Math.Abs(x - bx);
            if (t > 0.45)
            {
                // Blüten zu beiden Seiten der Rute
                int step = (int)(up / 2.1);
                double fy = up / 2.1 - step - 0.5, fx = dx - 0.7;
                if (Hashing.Unit(seed, k * 40 + step, 0, 64) < 0.12 + t * 0.34 && fx * fx + fy * fy * 3 < 1.1)
                    return Rgb(208 + fy * 24, 178 + fy * 26, 74 + (Hashing.Unit(seed, (int)x, (int)y, 65) - 0.5) * 24);
            }
            if (dx < 0.55 && found.A == 0) { double tone = (Hashing.Unit(seed, k, 3, 60) - 0.5) * 22 + t * 12; found = Rgb(84 + tone, 110 + tone, 52 + tone * 0.6); }
        }
        return found;
    }

    /// <summary>
    /// Zwergstrauch der Tundra (Zwergbirke, Krähenbeere): kleine runde Blätter in Oliv und Rostrot dicht am Boden, dazwischen dunkle Beeren.
    /// </summary>
    private static Texel DwarfShrubHi(int seed, double x, double y, bool top)
    {
        double ex = (x - 16) / 15, ey = top ? (y - 16) / 15 : (y - 24) / 19;
        double edge = ex * ex + ey * ey + Fbm(seed + 5, x, y, 8) * 0.6;
        if (edge > 0.95) return Clear;
        var (d1, d2, id, cx, cy) = Cells(seed, x + Fbm(seed + 8, x, y, 8) * 2, y + Fbm(seed + 9, x, y, 8) * 2, 4);
        double k = Hashing.Unit(seed, id, 0, 31), lit = ((cx - x) + (cy - y)) * 6 + (Hashing.Unit(seed, (int)x, (int)y, 32) - 0.5) * 12;
        if (k < 0.16) return Clear;
        if (k > 0.93 && d1 < 1.6) return Rgb(52 + lit, 36 + lit * 0.6, 58 + lit);
        if (d2 - d1 < 0.45) return Rgb(66, 50, 36);
        return k < 0.56 ? Rgb(106 + lit, 108 + lit, 62 + lit * 0.6) : k < 0.8 ? Rgb(140 + lit, 98 + lit * 0.8, 66 + lit * 0.6) : Rgb(158 + lit, 122 + lit * 0.8, 76 + lit * 0.6);
    }

    /// <summary>Rentierflechte: kleine, krause, blassgraue Ballen aus verästelten Zweiglein.</summary>
    private static Texel LichenTuftHi(int seed, double x, double y)
    {
        double ex = (x - 16) / 14, ey = (y - 30) / 26;
        if (ex * ex + ey * ey + Fbm(seed + 5, x, y, 8) * 0.55 > 0.9) return Clear;
        double lace = Value(seed + 1, x, y, 4) * 0.6 + Value(seed + 2, x, y, 2) * 0.6;
        if (lace < -0.28) return y > 24 ? Rgb(120, 116, 92) : Clear;
        double lit = lace * 26 + (24 - y) * 0.8;
        return Rgb(186 + lit, 188 + lit, 160 + lit);
    }
}
