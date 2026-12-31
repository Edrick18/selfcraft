using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Symbole des Rüstungs-Baukastens ab <see cref="BlockRegistry.TileArmorPart0"/>, in voller Feinheit (32 × 32) gezeichnet: je Stelle
/// ein eigener Umriss, die Schicht und die Bauart am Stoff zu erkennen (gestepptes Leinen oder Fell mit hellem Pelzrand, Kettenringe,
/// glatte Platte, überlappende runde Schuppen, senkrecht geschnürte Lamellen, Brigantine als Leinen mit Nietköpfen), dazu Visier,
/// die drei Helmzieren und die Metallplättchen; die Metalle an Farbe und Verarbeitung (Kupfer gehämmert mit Grünspan, Bronze gegossen mit Zierrand, Eisen dunkel mit Rost und vielen
/// Nieten, Stahl blank mit Glanzstreifen). Das 16er-Raster (für den Gegenstand in der Hand) ist die auf die Hälfte verkleinerte Zeichnung.
/// </summary>
public static partial class TextureAtlas
{
    private static (byte R, byte G, byte B, byte A)? ArmorCoarse(int tile, int x, int y)
    {
        if (tile < BlockRegistry.TileArmorPart0) return null;
        if (tile > BlockRegistry.TileLeather) return TanCoarse(tile, x, y); // Gerbbrühe und Eimer (TextureAtlas.Leather.cs)
        // Kettenteile: gemittelt würde das Geflecht zu einer glatten Fläche; im Wechsel das hellste und das dunkelste Feld behalten.
        // Ebenso verblassten die Fugen der Lamellen und die Niete der Brigantine: dort zählt, was stark absticht, zur Hälfte mit.
        ArmorForm? form = tile < BlockRegistry.TileArmorPiece0 ? ArmorParts.Info(ArmorParts.IdAt(tile - BlockRegistry.TileArmorPart0))!.Form : null;
        bool mail = form == ArmorForm.Chain;
        int r = 0, g = 0, b = 0, n = 0, pick = -1;
        (byte R, byte G, byte B, byte A) picked = default, darkest = default, brightest = default;
        for (int dy = 0; dy < 2; dy++)
        for (int dx = 0; dx < 2; dx++)
        {
            var p = ArmorTexel(tile, x * 2 + dx, y * 2 + dy)!.Value;
            if (p.A == 0) continue;
            r += p.R; g += p.G; b += p.B; n++;
            int bright = p.R + p.G + p.B;
            if (n == 1 || bright < darkest.R + darkest.G + darkest.B) darkest = p;
            if (n == 1 || bright > brightest.R + brightest.G + brightest.B) brightest = p;
            if (pick < 0 || ((x + y) % 2 == 0 ? bright > pick : bright < pick)) (pick, picked) = (bright, p);
        }
        if (n < 2) return ((byte)0, (byte)0, (byte)0, (byte)0);
        if (mail) return picked;
        double mean = (r + g + b) / (double)n;
        (byte R, byte G, byte B, byte A) average = ((byte)(r / n), (byte)(g / n), (byte)(b / n), (byte)255);
        if (form == ArmorForm.Lamellar && darkest.R + darkest.G + darkest.B < mean * 0.65) return Halfway(average, darkest);
        if (form == ArmorForm.Brigandine && brightest.R + brightest.G + brightest.B > mean + 90) return Halfway(average, brightest);
        return average;
    }

    private static (byte R, byte G, byte B, byte A) Halfway((byte R, byte G, byte B, byte A) a, (byte R, byte G, byte B, byte A) b) =>
        ((byte)((a.R + b.R) / 2), (byte)((a.G + b.G) / 2), (byte)((a.B + b.B) / 2), 255);

    private static (byte R, byte G, byte B, byte A)? ArmorTexel(int tile, int px, int py)
    {
        if (tile < BlockRegistry.TileArmorPart0) return null;
        if (tile > BlockRegistry.TileLeather) return TanCoarse(tile, px / 2, py / 2); // Gerbbrühe und Eimer: die 16er-Zeichnung, vergrößert
        if (tile == BlockRegistry.TileLeather) return LeatherItemTexel(px, py);
        if (tile < BlockRegistry.TileArmorPiece0)
            return ArmorPartTexel(ArmorParts.Info(ArmorParts.IdAt(tile - BlockRegistry.TileArmorPart0))!, px, py);
        if (tile >= BlockRegistry.TilePlatelets0) return PlateletsTexel(ArmorParts.PlateletMetals[tile - BlockRegistry.TilePlatelets0], px, py);
        if (tile < BlockRegistry.TileChainRings0) return AssembledTexel((ArmorPiece)(tile - BlockRegistry.TileArmorPiece0), px, py);
        if (tile < BlockRegistry.TileSewingKit) return ChainRingsTexel(ArmorParts.AllMetals[tile - BlockRegistry.TileChainRings0], px, py);
        if (tile == BlockRegistry.TileSewingKit) return SewingKitTexel(px, py);
        return StandTexel(px, py);
    }

    // ---------------- Umrisse ----------------

    /// <summary>Was an einer Stelle des Umrisses liegt: der Werkstoff, eine dunkle Öffnung, Schnur oder ein Band (Helmrand, Gürtel).</summary>
    private enum ArmorBit { Body, Opening, Cord, Trim }

    private static bool InEllipse(double x, double y, double cx, double cy, double rx, double ry)
    {
        double dx = (x - cx) / rx, dy = (y - cy) / ry;
        return dx * dx + dy * dy <= 1;
    }

    /// <summary>Liegt der Punkt im Vieleck? Ecken als x0, y0, x1, y1, …</summary>
    private static bool InPolygon(double x, double y, ReadOnlySpan<double> p)
    {
        bool inside = false;
        for (int i = 0, j = p.Length - 2; i < p.Length; j = i, i += 2)
            if (p[i + 1] > y != p[j + 1] > y && x < (p[j] - p[i]) * (y - p[i + 1]) / (p[j + 1] - p[i + 1]) + p[i])
                inside = !inside;
        return inside;
    }

    /// <summary>
    /// Der Umriss eines Teils an der Stelle (<paramref name="x"/>, <paramref name="y"/>), null außerhalb. U läuft quer über das Stück
    /// (−1 links, 1 rechts), V von oben nach unten. Was es zweimal gibt, ist links beschrieben und gespiegelt.
    /// </summary>
    private static (ArmorBit Bit, double U, double V)? SpotShape(ArmorSpot spot, ArmorLayer layer, double x, double y)
    {
        bool right = x > 16;
        double m = right ? 32 - x : x;
        (ArmorBit, double, double)? Limb(double centre, double half, double top, double bottom, ArmorBit bit = ArmorBit.Body) =>
            (bit, (x - (right ? 32 - centre : centre)) / half, (y - top) / (bottom - top));
        (ArmorBit, double, double)? Mid(double top, double bottom, ArmorBit bit = ArmorBit.Body) => (bit, (x - 16) / 11, (y - top) / (bottom - top));

        switch (spot)
        {
            case ArmorSpot.Helm when layer == ArmorLayer.Outer:
            {
                // Helm mit Kamm, Stirnrand, Augenschlitzen und Nasenschutz
                if (y is >= 14 and < 16.5 && m >= 3.5) return Mid(14, 16.5, ArmorBit.Trim);
                bool crest = y is >= 1.5 and < 5 && m >= 14.5;
                bool dome = y < 14 && InEllipse(x, y, 16, 14, 10.5, 11);
                bool cheeks = y >= 16.5 && y < 27 - System.Math.Max(0, 10 - m) * 1.1 && m >= 5.5;
                if (!crest && !dome && !cheeks) return null;
                if (y is >= 17.5 and < 20 && m is >= 8 and < 14.6) return Mid(3, 27, ArmorBit.Opening);
                return Mid(3, 27);
            }
            case ArmorSpot.Helm:
            {
                // Haube mit Gesichtsausschnitt und Kragen; die Polsterhaube hat Kinnbänder, die Kettenhaube einen weiten Kragen
                bool chain = layer == ArmorLayer.Chain;
                double hem = chain ? 29 : 26;
                bool dome = y < 14 && InEllipse(x, y, 16, 14, 10.5, 11);
                bool walls = y >= 14 && y < 22 && m >= 5.5;
                bool collar = y >= 22 && y < hem && m >= 5.5 - (y - 22) * (chain ? 0.7 : 0.5) && (!chain || y < hem - 1.5 || (int)x % 3 != 0);
                if (!chain && y >= hem && y < 31 && System.Math.Abs(m - 13.5) < 0.9) return Mid(hem, 31, ArmorBit.Cord);
                if (!dome && !walls && !collar) return null;
                if (InEllipse(x, y, 16, 16, 5.6, 6.8)) return Mid(9, 23, ArmorBit.Opening);
                return Mid(3, hem);
            }
            case ArmorSpot.Chest:
                return InPolygon(x, y, [6, 4.5, 11, 3, 13, 6.5, 16, 7.5, 19, 6.5, 21, 3, 26, 4.5, 28, 9.5, 24, 13, 24, 22, 26.5, 29,
                    5.5, 29, 8, 22, 8, 13, 4, 9.5]) ? Mid(3, 29) : null;
            case ArmorSpot.Shoulders:
            {
                // zwei Kuppeln mit zwei Folgen darunter, dazwischen ein Band
                if (m > 15.2) return layer != ArmorLayer.Outer && y is >= 15 and < 17 ? Mid(15, 17, ArmorBit.Cord) : null;
                bool dome = y < 20 && InEllipse(m, y, 8.5, 20, 7.5, 12);
                bool lame1 = y is >= 20 and < 23.5 && m >= 1.8;
                bool lame2 = y is >= 23.5 and < 26.5 && m >= 3.2 && m < 14;
                return dome || lame1 || lame2 ? Limb(8.5, 7.5, 8, 26.5) : null;
            }
            case ArmorSpot.UpperArms:
                return InPolygon(m, y, [4.5, 9, 6.5, 6, 11.5, 5.5, 14, 8, 12.5, 25.5, 5.5, 26]) ? Limb(9.25, 4.6, 5.5, 26) : null;
            case ArmorSpot.Forearms:
            {
                // nach unten schmal zum Handgelenk, beide zusammen ein V
                if (!InPolygon(m, y, [0.5, 6, 5, 3, 13, 5, 14.5, 24, 15.5, 29, 8.5, 29.5, 8.8, 24])) return null;
                double centre = 7 + (y - 4) * 0.19, half = 6 - (y - 4) * 0.11;
                return (ArmorBit.Body, (m - centre) / half * (right ? -1 : 1), (y - 3) / 26.5);
            }
            case ArmorSpot.Thighs:
            {
                // ein Gürtel, daran zwei Riemen und die beiden Platten
                if (y is >= 2.5 and < 6.5) return m >= 3 ? Mid(2.5, 6.5, ArmorBit.Trim) : null;
                if (y is >= 6.5 and < 8.5) return m is >= 8 and < 10.5 ? Mid(6.5, 8.5, ArmorBit.Cord) : null;
                return InPolygon(m, y, [2.5, 8.5, 14.8, 8.5, 14.5, 18, 13, 29.5, 7, 29.5, 3.5, 20]) ? Limb(9, 6, 8.5, 29.5) : null;
            }
            case ArmorSpot.Knees:
            {
                // zwei runde Kacheln mit Flügel nach außen und Band dazwischen
                if (m > 15.2) return y is >= 15 and < 17.5 ? Mid(15, 17.5, ArmorBit.Cord) : null;
                bool cop = InEllipse(m, y, 9, 16, 6.4, 7.6);
                bool wing = InPolygon(m, y, [4, 10, 0.5, 16, 4, 22]);
                return cop || wing ? Limb(9, 6.6, 8.5, 23.5) : null;
            }
            default:
                // Beinschienen: oben die Wade breit, unten schmal mit Stulpe
                return InPolygon(m, y, [5.5, 2.5, 12, 2.5, 14, 10, 12, 20, 11.5, 25.5, 13.5, 30, 4, 30, 6, 25.5, 4.5, 20, 3, 10])
                    ? Limb(8.75, 5.2, 2.5, 30) : null;
        }
    }

    // ---------------- Werkstoffe ----------------

    /// <summary>
    /// Farbe an einem Punkt eines Umrisses. <paramref name="depth"/>: 1 am Rand, 2 oder 3 entsprechend weiter innen, 4 in der Fläche.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) ArmorStuffPixel(ArmorLayer layer, ArmorStuff stuff, int px, int py, double u, double v, int depth)
    {
        double n = Hashing.Unit(8101 + (int)stuff * 17 + (int)layer, px, py, 1) * 2 - 1;
        double light = (0.45 - v) * 24 - u * 18;
        switch (layer)
        {
            case ArmorLayer.Padding when stuff == ArmorStuff.Tailored: return TailoredCloth(0, depth == 1, px, py);
            case ArmorLayer.Padding when stuff == ArmorStuff.Linen:
            {
                if (depth == 1) return Rgb(142 + n * 6, 124 + n * 6, 94 + n * 4);
                // gesteppt: schräge Nähte, dazwischen Polster mit hellerer Mitte
                bool seam = (px + py) % 6 == 0 || (px - py + 64) % 6 == 0;
                bool puff = (px + py) % 6 == 3 && (px - py + 64) % 6 is >= 2 and <= 4;
                double tone = light + n * 5 + (seam ? -42 : puff ? 16 : 0);
                return Rgb(216 + tone, 204 + tone, 172 + tone);
            }
            case ArmorLayer.Padding:
            {
                // Fell: kurze Strähnen, oben und unten heller Pelzrand
                double strand = Hashing.Unit(751, px, (py + px % 3) / 3, 0);
                double tone = light + n * 9 + (strand < 0.32 ? -30 : strand > 0.72 ? 22 : 0) - (depth == 1 ? 34 : 0);
                return v < 0.15 || v > 0.84 ? Rgb(214 + tone, 196 + tone, 158 + tone) : Rgb(134 + tone, 94 + tone * 0.85, 56 + tone * 0.7);
            }
            case ArmorLayer.Chain:
            {
                var c = ArmorTone(ArmorParts.MetalOf(stuff)!.Value);
                // Ringgeflecht: je Ring 4 × 3 Punkte, jede zweite Reihe um einen halben Ring versetzt
                int row = py / 3, sx = px + row % 2 * 2, col = sx % 4, line = py % 3;
                bool ring = line == 1 ? col is 0 or 3 : col is 1 or 2;
                double cell = Hashing.Unit(8201 + (int)stuff, sx / 4, row, 2);
                if (!ring || depth == 1)
                {
                    double dark = depth == 1 && ring ? 0.62 : 0.34;
                    return Rgb(c.R * dark + light * 0.2, c.G * dark + light * 0.2, c.B * dark + light * 0.2);
                }
                double shade = light * 0.8 + n * 6 + (line == 0 ? 38 : line == 2 ? -4 : 14);
                if (stuff == ArmorStuff.Copper && cell < 0.09) return Rgb(100 + shade * 0.5, 156 + shade * 0.5, 120 + shade * 0.5); // Grünspan
                if (stuff == ArmorStuff.Iron && cell < 0.11) return Rgb(152 + shade * 0.5, 84 + shade * 0.4, 50 + shade * 0.3);    // Rost
                if (stuff == ArmorStuff.Steel && line == 0 && cell < 0.3) shade += 46;                                             // blanke Ringe
                if (stuff == ArmorStuff.Bronze && v > 0.8) return Rgb(226 + shade, 190 + shade, 100 + shade * 0.6);                // goldener Saum
                if (stuff == ArmorStuff.BismuthBronze && v > 0.8) return Rgb(208 + shade, 182 + shade, 176 + shade * 0.8);         // blass rötlicher Saum (Wismut)
                return Rgb(c.R + shade, c.G + shade, c.B + shade);
            }
            default:
            {
                var c = ArmorTone(ArmorParts.MetalOf(stuff)!.Value);
                if (depth == 1) return Rgb(c.R * 0.42, c.G * 0.42, c.B * 0.42);
                // gewölbt: hell links der Mitte, dunkel zum Rand
                double h = u + 0.35;
                double tone = 30 - h * h * 46 + (0.45 - v) * 28 + n * 3 + (depth == 2 ? 12 : 0);
                switch (stuff)
                {
                    case ArmorStuff.Copper: // getrieben: Hammerschläge und Grünspan
                        if (Hashing.Unit(8301, px / 4, py / 4, 3) < 0.6) tone += px % 4 == 1 && py % 4 == 1 ? -34 : px % 4 == 2 && py % 4 == 2 ? 26 : 0;
                        if (v > 0.55 && Hashing.Unit(8302, px / 2, py / 2, 4) < 0.1) return Rgb(98 + tone * 0.4, 152 + tone * 0.4, 118 + tone * 0.4);
                        break;
                    case ArmorStuff.Bronze: // gegossen: erhabener Rand
                        if (depth == 2) tone += 30;
                        else if (depth == 3) tone -= 34;
                        break;
                    case ArmorStuff.BismuthBronze: // gegossen wie Bronze, dazu kantige, rötlich schimmernde Kristallflecken
                        if (depth == 2) tone += 26;
                        else if (depth == 3) tone -= 28;
                        if (Hashing.Unit(8304, (px + py) / 4, (px - py + 64) / 4, 7) < 0.16) return Rgb(182 + tone, 150 + tone, 150 + tone * 0.9);
                        break;
                    case ArmorStuff.Iron: // geschmiedet: dunkel, matt, Rostflecken
                        tone = tone * 0.7 - 22 + n * 7;
                        if (Hashing.Unit(8303, px / 2, py / 2, 5) < 0.08) return Rgb(146 + tone * 0.5, 82 + tone * 0.4, 52 + tone * 0.3);
                        break;
                    case ArmorStuff.BlackBronze or ArmorStuff.MeteoricIron or ArmorStuff.Silver or ArmorStuff.Gold: // TextureAtlas.Metalwork.cs
                        return WorkedLater(stuff, px, py, tone, depth);
                    default: // Stahl: blank, schräge Glanzstreifen
                        tone += 16 + ((px + py) % 14 is 0 or 1 ? 40 : (px + py) % 14 == 2 ? 18 : 0);
                        break;
                }
                return Rgb(c.R + tone, c.G + tone, c.B + tone);
            }
        }
    }

    /// <summary>Wie tief ein Punkt im Umriss liegt: 1 bis 3 nahe am Rand, 4 weiter innen.</summary>
    private static int Depth(Func<double, double, bool> inside, double x, double y)
    {
        for (int d = 1; d <= 3; d++)
            if (!inside(x - d, y) || !inside(x + d, y) || !inside(x, y - d) || !inside(x, y + d)) return d;
        return 4;
    }

    /// <summary>Niet: zwei mal zwei helle Punkte mit Schatten darunter.</summary>
    private static (byte R, byte G, byte B, byte A)? Rivet((int R, int G, int B) c, int px, int py, int rx, int ry)
    {
        if (px == rx && py == ry) return Rgb(c.R + 80, c.G + 80, c.B + 80);
        if (px == rx + 1 && py == ry || px == rx && py == ry + 1) return Rgb(c.R + 34, c.G + 34, c.B + 34);
        if (px == rx + 1 && py == ry + 1 || py == ry + 2 && (px == rx || px == rx + 1)) return Rgb(c.R * 0.45, c.G * 0.45, c.B * 0.45);
        return null;
    }

    /// <summary>Fugen (Höhe in Punkten) und Niete (linke Hälfte) der Platten je Stelle.</summary>
    private static (double[] Lines, (int X, int Y)[] Rivets) PlateDetails(ArmorSpot spot) => spot switch
    {
        ArmorSpot.Helm => ([], [(6, 14), (12, 14)]),
        ArmorSpot.Chest => ([21.5, 25], [(8, 7), (10, 18)]),
        ArmorSpot.Shoulders => ([20.5, 23.5], [(5, 17), (11, 17)]),
        ArmorSpot.UpperArms => ([12.5, 19.5], [(7, 8), (9, 22)]),
        ArmorSpot.Forearms => ([9.5, 23.5], [(5, 6), (10, 25)]),
        ArmorSpot.Thighs => ([15.5, 21.5], [(5, 10), (11, 10)]),
        ArmorSpot.Knees => ([], [(8, 14)]),
        _ => ([7.5, 24.5], [(6, 4), (10, 4), (7, 26), (9, 26)]),
    };

    private static (byte R, byte G, byte B, byte A) ArmorPartTexel(ArmorPartInfo part, int px, int py)
    {
        if (part.Form == ArmorForm.Pelt || part.Stuff == ArmorStuff.Wood) return ClothingPartTexel(part, px, py); // Content/Clothing
        switch (part.Form)
        {
            case ArmorForm.Visor: return VisorTexel(part.Stuff, px, py);
            case ArmorForm.Crest: return CrestTexel(part.Stuff, px, py);
            case ArmorForm.Scale or ArmorForm.Lamellar or ArmorForm.Brigandine: return OuterFormTexel(part, px, py);
            case ArmorForm.Leather: return LeatherPartTexel(part.Spot, px, py); // TextureAtlas.Leather.cs
        }
        double x = px + 0.5, y = py + 0.5;
        bool Inside(double a, double b) => SpotShape(part.Spot, part.Layer, a, b) is { Bit: ArmorBit.Body or ArmorBit.Opening or ArmorBit.Trim };
        if (SpotShape(part.Spot, part.Layer, x, y) is not { } at)
        {
            // Fell franst am Rand aus
            bool fuzz = part.Stuff == ArmorStuff.Fur && Hashing.Unit(8401, px, py, 6) < 0.45
                        && (Inside(x - 1, y) || Inside(x + 1, y) || Inside(x, y - 1) || Inside(x, y + 1));
            return fuzz ? Rgb(104, 76, 48) : Clear;
        }
        var metal = ArmorParts.MetalOf(part.Stuff);
        switch (at.Bit)
        {
            case ArmorBit.Cord:
                return (px + py) % 3 == 0 ? Rgb(112, 80, 46) : Rgb(168, 130, 80);
            case ArmorBit.Opening:
                return part.Layer == ArmorLayer.Outer ? Rgb(30, 26, 30)
                    : InEllipse(x, y, 16, 16, 4.4, 5.6) ? Rgb(52, 40, 34) : Shaded(ArmorStuffPixel(part.Layer, part.Stuff, px, py, at.U, at.V, 4), 0.62);
            case ArmorBit.Trim when part.Spot == ArmorSpot.Thighs:
                return BeltTexel(metal, px, py);
        }
        if (part.Layer == ArmorLayer.Outer)
        {
            var c = ArmorTone(metal!.Value);
            var (lines, rivets) = PlateDetails(part.Spot);
            int mx = x > 16 ? 31 - px : px; // Niete und Flügel gespiegelt
            if (at.Bit == ArmorBit.Trim) // Helmrand
                foreach (var (rx, ry) in rivets)
                    if (Rivet(c, mx, py, rx, ry) is { } onBrim) return onBrim;
            if (at.Bit == ArmorBit.Trim) return Tone(c, y < 15 ? 36 : y > 15.8 ? -52 : -4);
            int depth = Depth(Inside, x, y);
            if (depth > 1)
            {
                foreach (var (rx, ry) in rivets)
                    if (part.Spot != ArmorSpot.Knees && Rivet(c, mx, py, rx, ry) is { } rivet) return rivet;
                foreach (double line in lines)
                {
                    if (y >= line - 0.5 && y < line + 0.5) return Tone(c, -62);
                    if (y >= line + 0.5 && y < line + 1.5) return Tone(c, 38);
                }
                double mid = x - 16, m = x > 16 ? 32 - x : x;
                if (part.Spot == ArmorSpot.Chest && y < 21 && System.Math.Abs(mid) < 1) return Tone(c, mid < 0 ? 46 : -44); // Grat
                if (part.Spot == ArmorSpot.Helm && y < 14 && System.Math.Abs(mid) < 1) return Tone(c, mid < 0 ? 46 : -44);  // Kamm
                if (part.Spot == ArmorSpot.Shins && y is > 9 and < 23 && System.Math.Abs(m - 8.5) < 0.6) return Tone(c, 46); // Schienbeingrat
                if (part.Spot == ArmorSpot.Knees)
                {
                    // Buckel in der Mitte, darum eine Kehle
                    double dx = m - 9, dy = y - 16, d = System.Math.Sqrt(dx * dx + dy * dy);
                    double side = (x > 16 ? -dx : dx) + dy; // Licht von links oben
                    if (d < 2.4) return Tone(c, 40 - side * 16);
                    if (d is >= 3.4 and < 4.6) return Tone(c, -54);
                }
            }
            return ArmorStuffPixel(part.Layer, part.Stuff, px, py, at.U, at.V, depth);
        }
        int near = Depth(Inside, x, y);
        // Wams: vorn geschnürt; das Kettenhemd hat einen gezackten Saum
        if (part is { Spot: ArmorSpot.Chest, Layer: ArmorLayer.Padding } && y > 8 && near > 1)
        {
            if (System.Math.Abs(x - 16) < 2.5 && py % 5 == 1) return Rgb(120, 86, 50);
            if (px == 16) return Rgb(96, 74, 50);
        }
        if (part is { Spot: ArmorSpot.Chest, Layer: ArmorLayer.Chain } && y > 27 && px % 4 >= 2) return Clear;
        var pixel = ArmorStuffPixel(part.Layer, part.Stuff, px, py, at.U, at.V, near);
        // Damit die Stelle auch ohne Platte zu erkennen ist: Folgen an den Schultern, ein Rund am Knie, Bindebänder an Arm und Wade
        double half = x > 16 ? 32 - x : x;
        switch (part.Spot)
        {
            case ArmorSpot.Shoulders when y is >= 19.5 and < 20.5 || y is >= 23 and < 24:
                return Shaded(pixel, 0.6);
            case ArmorSpot.Knees when System.Math.Sqrt((half - 9) * (half - 9) + (y - 16) * (y - 16)) is >= 3.4 and < 4.6:
                return Shaded(pixel, 0.6);
            case ArmorSpot.UpperArms or ArmorSpot.Forearms or ArmorSpot.Shins
                when part.Layer == ArmorLayer.Padding && near > 1 && (py == 10 || py == (part.Spot == ArmorSpot.Forearms ? 24 : 22)):
                return px % 3 == 0 ? Rgb(112, 80, 46) : Rgb(160, 122, 74);
            default:
                return pixel;
        }
    }

    private static (byte R, byte G, byte B, byte A) Shaded((byte R, byte G, byte B, byte A) c, double k) => Rgb(c.R * k, c.G * k, c.B * k);

    /// <summary>Gürtel aus Leder mit Schnalle über den Schenkelteilen.</summary>
    private static (byte R, byte G, byte B, byte A) BeltTexel(Metal? metal, int px, int py)
    {
        if (px is >= 14 and <= 17 && py is >= 3 and <= 5)
            return px is 15 or 16 && py == 4 ? Rgb(70, 46, 28) : metal is { } m ? Tone(ArmorTone(m), 30) : Rgb(196, 168, 110);
        return Rgb(py == 2 ? 138 : py == 6 ? 82 : 112, py == 2 ? 92 : py == 6 ? 52 : 70, py == 2 ? 56 : py == 6 ? 32 : 44);
    }

    // ---------------- Schuppen, Lamellen, Brigantine ----------------

    /// <summary>
    /// Umriss einer Stelle für Schuppen, Lamellen und Brigantine: wie bei der Platte, nur der Kopf ist statt des Helms mit Sehschlitzen
    /// eine offene Kappe mit Stirnband und Wangenklappen.
    /// </summary>
    private static (ArmorBit Bit, double U, double V)? OuterShape(ArmorSpot spot, double x, double y)
    {
        if (spot != ArmorSpot.Helm) return SpotShape(spot, ArmorLayer.Outer, x, y);
        double m = x > 16 ? 32 - x : x, u = (x - 16) / 11, v = (y - 3) / 25;
        if (y is >= 14 and < 17 && m >= 4) return (ArmorBit.Trim, u, v);
        if (y < 14 && InEllipse(x, y, 16, 14, 11, 11) || y is >= 1.5 and < 4 && m >= 14.5) return (ArmorBit.Body, u, v);
        if (y is >= 17 and < 28 && m >= 5 && m < 11.5 - System.Math.Max(0, y - 23) * 0.9) return (ArmorBit.Body, u, v);
        return y is >= 17 and < 24 && m >= 11 ? (ArmorBit.Opening, u, v) : null;
    }

    private static (byte R, byte G, byte B, byte A) OuterFormTexel(ArmorPartInfo part, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        if (OuterShape(part.Spot, x, y) is not { } at) return Clear;
        bool Inside(double a, double b) => OuterShape(part.Spot, a, b) is { Bit: ArmorBit.Body or ArmorBit.Opening or ArmorBit.Trim };
        var c = ArmorTone(ArmorParts.MetalOf(part.Stuff)!.Value);
        switch (at.Bit)
        {
            case ArmorBit.Cord:
                return (px + py) % 3 == 0 ? Rgb(112, 80, 46) : Rgb(168, 130, 80);
            case ArmorBit.Opening:
                return Rgb(36, 30, 32);
            case ArmorBit.Trim when part.Spot == ArmorSpot.Thighs:
                return BeltTexel(ArmorParts.MetalOf(part.Stuff), px, py);
            case ArmorBit.Trim: // Stirnband der Kappe, mit Nieten
                if (py == 15 && px % 5 == 1) return Tone(c, 74);
                return Worked(part.Stuff, px, py, y < 15 ? 34 : y > 16 ? -54 : -6);
        }
        int depth = Depth(Inside, x, y);
        double light = (0.45 - at.V) * 26 - at.U * 18;
        return part.Form switch
        {
            ArmorForm.Scale => ScaleTexel(part.Stuff, px, py, depth, light),
            ArmorForm.Lamellar => LamellaTexel(part.Stuff, px, py, depth, light),
            _ => BrigandineTexel(part, px, py, depth, light, Inside),
        };
    }

    /// <summary>Metall in der Verarbeitung seines Werkstoffs (wie bei den Platten): Grünspan, gegossen warm, Rost und matt, blank.</summary>
    private static (byte R, byte G, byte B, byte A) Worked(ArmorStuff stuff, int px, int py, double tone)
    {
        var c = ArmorTone(ArmorParts.MetalOf(stuff)!.Value);
        switch (stuff)
        {
            case ArmorStuff.Copper:
                if (Hashing.Unit(8701, px / 2, py / 2, 12) < 0.07) return Rgb(98 + tone * 0.4, 156 + tone * 0.4, 120 + tone * 0.4);
                break;
            case ArmorStuff.Bronze:
                tone += 4;
                break;
            case ArmorStuff.BismuthBronze:
                if (Hashing.Unit(8704, (px + py) / 3, (px - py + 64) / 3, 14) < 0.14) return Rgb(182 + tone, 150 + tone, 150 + tone * 0.9);
                break;
            case ArmorStuff.Iron:
                if (Hashing.Unit(8703, px / 2, py / 2, 13) < 0.08) return Rgb(146 + tone * 0.5, 82 + tone * 0.4, 52 + tone * 0.3);
                tone = tone * 0.75 - 24;
                break;
            case ArmorStuff.BlackBronze or ArmorStuff.MeteoricIron or ArmorStuff.Silver or ArmorStuff.Gold: // TextureAtlas.Metalwork.cs
                return WorkedLater(stuff, px, py, tone, 4);
            default:
                tone += 18 + ((px + py) % 14 is 0 or 1 ? 38 : 0);
                break;
        }
        return Rgb(c.R + tone, c.G + tone, c.B + tone);
    }

    /// <summary>Liegt der Punkt in einer Schuppe der Reihe <paramref name="row"/>? Oben gerade, unten rund.</summary>
    private static bool InScale(int row, int px, int py, out double dx)
    {
        int off = (row & 1) * 3, col = (int)System.Math.Floor((px - 13 + off) / 6.0);
        dx = px + 0.5 - (16 + col * 6 - off);
        double down = py + 0.5 - (row * 4 + 1);
        return down >= 0 && (down <= 2.5 || dx * dx + (down - 2.5) * (down - 2.5) <= 3.4 * 3.4);
    }

    /// <summary>Überlappende runde Schuppen, Reihe um Reihe um eine halbe versetzt; die obere liegt auf der unteren.</summary>
    private static (byte R, byte G, byte B, byte A) ScaleTexel(ArmorStuff stuff, int px, int py, int depth, double light)
    {
        var c = ArmorTone(ArmorParts.MetalOf(stuff)!.Value);
        int row = (py + 1) / 4 - 2; // die oberste Reihe, die hierher reichen kann
        double dx = 0;
        while (row < (py + 1) / 4 && !InScale(row, px, py, out dx)) row++;
        InScale(row, px, py, out dx);
        bool rim = !InScale(row, px, py + 1, out _); // unterer runder Rand
        if (rim || depth == 1) return Rgb(c.R * 0.34, c.G * 0.34, c.B * 0.34);
        double tone = light - dx * 7;
        if (InScale(row - 1, px, py - 1, out _)) tone -= 34;       // im Schatten der Schuppe darüber
        else if (!InScale(row, px, py + 2, out _)) tone += 36;     // Glanz vor dem Rand
        else if (System.Math.Abs(dx) > 2) tone -= 26;              // Fuge zur Nachbarschuppe
        return Worked(stuff, px, py, tone);
    }

    /// <summary>Senkrechte schmale Lamellen in Reihen, oben gerundet und quer mit Flachszwirn verschnürt.</summary>
    private static (byte R, byte G, byte B, byte A) LamellaTexel(ArmorStuff stuff, int px, int py, int depth, double light)
    {
        var c = ArmorTone(ArmorParts.MetalOf(stuff)!.Value);
        int lx = (px + 2) % 4, ly = (py + 6) % 9; // lx 0 ist die Fuge, ly 0 die Kante zur Reihe darüber
        if (ly == 5 && depth > 1) return lx is 0 or 1 ? Rgb(226, 204, 150) : lx == 2 ? Rgb(134, 98, 58) : Worked(stuff, px, py, light - 20);
        if (lx == 0 || ly == 0 || depth == 1) return Rgb(c.R * 0.34, c.G * 0.34, c.B * 0.34);
        double tone = light + (lx == 1 ? 30 : lx == 3 ? -24 : 4);
        if (ly == 1) tone += lx == 2 ? 28 : -34; // runde Oberkante
        if (ly == 2 && lx == 2) tone -= 66;     // Schnürloch
        return Worked(stuff, px, py, tone);
    }

    /// <summary>
    /// Brigantine: kräftiges Leinen, unter dem die Plättchen liegen; außen sieht man ihre Nietköpfe in Reihen und am unteren Saum die
    /// Kanten der Plättchen.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) BrigandineTexel(ArmorPartInfo part, int px, int py, int depth, double light,
        Func<double, double, bool> inside)
    {
        double x = px + 0.5, y = py + 0.5, n = Hashing.Unit(8711, px, py, 14) * 2 - 1;
        var c = ArmorTone(ArmorParts.MetalOf(part.Stuff)!.Value);
        if (depth == 1) return Rgb(92 + n * 5, 78 + n * 4, 56 + n * 3);
        // unten schauen die Plättchen unter dem Stoff hervor
        if (!inside(x, y + 3)) return px % 4 == 3 || inside(x, y + 2) && !inside(x, y + 3) && inside(x, y + 2.5)
            ? Rgb(c.R * 0.45, c.G * 0.45, c.B * 0.45) : Worked(part.Stuff, px, py, light + (inside(x, y + 2) ? 26 : -8));
        // Nietköpfe: Spalten alle vier, Reihen alle fünf Punkte, links und rechts gespiegelt
        int mx = x > 16 ? 31 - px : px;
        int rx = mx / 4 * 4 + 1, ry = (py + 1) / 5 * 5 + 1;
        int sx = x > 16 ? 31 - rx - 1 : rx; // links oben im Bild
        if (inside(sx, ry) && inside(sx + 3, ry) && inside(sx, ry + 3) && inside(sx + 3, ry + 3))
        {
            int ox = px - sx, oy = py - ry;
            if (ox is 0 or 1 && oy is 0 or 1) return Worked(part.Stuff, px, py, ox == 0 && oy == 0 ? 84 : ox == 1 && oy == 1 ? -18 : 34);
            if (ox is 1 or 2 && oy is 1 or 2) return Rgb(58, 44, 32); // Schatten
        }
        double tone = light * 0.7 + n * 5 + (px % 2 == 0 && py % 2 == 0 ? 10 : px % 2 == 1 && py % 2 == 1 ? -14 : 0); // Leinenbindung
        if (part.Spot == ArmorSpot.Chest && px is 15 or 16) tone += px == 15 ? -36 : 22; // Verschluss vorn
        return Rgb(168 + tone, 150 + tone, 116 + tone * 0.9);
    }

    // ---------------- Visier und Helmzier ----------------

    /// <summary>Visier: eine gewölbte Gesichtsplatte mit zwei Sehschlitzen, Atemlöchern und einem Drehniet an jeder Seite.</summary>
    private static (byte R, byte G, byte B, byte A) VisorTexel(ArmorStuff stuff, int px, int py)
    {
        static bool Face(double x, double y) => InPolygon(x, y, [6, 6, 16, 4, 26, 6, 27, 16, 23, 23, 16, 29, 9, 23, 5, 16]);
        static bool Hinge(double x, double y) => InEllipse(x, y, x < 16 ? 4.5 : 27.5, 11, 3.2, 3.2);
        double x = px + 0.5, y = py + 0.5, side = System.Math.Abs(x - 16);
        var c = ArmorTone(ArmorParts.MetalOf(stuff)!.Value);
        if (Hinge(x, y))
        {
            double hx = x - (x < 16 ? 4.5 : 27.5), hy = y - 11, d = hx * hx + hy * hy;
            return d > 6 ? Rgb(c.R * 0.4, c.G * 0.4, c.B * 0.4) : Worked(stuff, px, py, d < 1.5 ? 56 - (hx + hy) * 20 : -30);
        }
        if (!Face(x, y)) return Clear;
        if (y is >= 11.5 and < 14.5 && side is >= 2 and < 8.5) return Rgb(24, 20, 24);
        if (y is >= 14.5 and < 15.5 && side is >= 2 and < 8.5) return Worked(stuff, px, py, 46); // Kante unter dem Schlitz
        if (y is >= 18 and < 25 && side is >= 2 and < 6.5 && px % 3 == 0 && py % 3 == 0) return Rgb(24, 20, 24);
        int depth = Depth(Face, x, y);
        if (depth == 2 || y is >= 8 and < 9) return Worked(stuff, px, py, y < 16 ? 30 : -26); // Randleiste und Stirnkante
        if (depth > 1 && side < 1) return Worked(stuff, px, py, x < 16 ? 50 : -42);        // Grat
        return ArmorStuffPixel(ArmorLayer.Outer, stuff, px, py, (x - 16) / 11, (y - 4) / 25, depth);
    }

    /// <summary>Abstand zu einem Streckenzug und wie weit entlang (0 am Anfang, 1 am Ende).</summary>
    private static (double Distance, double Along) Strand(int px, int py, ReadOnlySpan<double> p)
    {
        double best = double.MaxValue, along = 0;
        for (int i = 0; i + 3 < p.Length; i += 2)
        {
            double d = Seg(px, py, p[i], p[i + 1], p[i + 2], p[i + 3]);
            if (d >= best) continue;
            double dx = p[i + 2] - p[i], dy = p[i + 3] - p[i + 1];
            double t = System.Math.Clamp(((px + 0.5 - p[i]) * dx + (py + 0.5 - p[i + 1]) * dy) / (dx * dx + dy * dy), 0, 1);
            (best, along) = (d, (i / 2 + t) / (p.Length / 2 - 1));
        }
        return (best, along);
    }

    /// <summary>
    /// Die drei Helmzieren: Leinen als wehendes Tuch mit zwei Schwalbenschwänzen, Fell als Bürstenkamm, Knochen als zwei Hörner. Alle
    /// sind unten mit Flachszwirn gebunden.
    /// </summary>
    private static (byte R, byte G, byte B, byte A) CrestTexel(ArmorStuff stuff, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        // die Bindung: beim Tuch ein enger Wickel, beim Kamm und den Hörnern ein breites Band
        bool band = stuff == ArmorStuff.Linen ? y is >= 22 and < 29 && x is >= 6 and < 14
            : stuff == ArmorStuff.Fur ? y is >= 23 and < 28 && x is >= 2 and < 30 : y is >= 23 and < 29 && x is >= 7 and < 25;
        if (band)
        {
            int wrap = (px + py) % 4;
            bool edge = y >= (stuff == ArmorStuff.Fur ? 27 : 28) || y < (stuff == ArmorStuff.Linen ? 23 : 24);
            return edge ? Rgb(84, 60, 36) : wrap == 0 ? Rgb(112, 80, 46) : wrap == 1 ? Rgb(202, 166, 110) : Rgb(168, 130, 80);
        }
        switch (stuff)
        {
            case ArmorStuff.Linen:
            {
                static bool Cloth(double a, double b) =>
                    InPolygon(a, b, [7, 23, 6, 12, 10, 6, 16, 4, 22, 6, 30, 2, 26, 8.5, 30, 13, 22, 13.5, 16, 11, 13, 14, 13, 23])
                    || InPolygon(a, b, [12, 14, 18, 14.5, 24, 18, 30, 17, 26, 22, 29, 28, 21, 24, 17, 20, 12, 21]);
                if (!Cloth(x, y)) return Clear;
                int depth = Depth(Cloth, x, y);
                if (depth == 1) return Rgb(128, 110, 80);
                double fold = System.Math.Sin(x * 0.62 + y * 0.28) * 22; // Falten im Wind
                double tone = fold + (px % 2 == 0 && py % 2 == 0 ? 6 : px % 2 == 1 && py % 2 == 1 ? -10 : 0);
                if (depth == 2 && (px + py) % 3 == 0) tone -= 46; // Saumstiche
                return Rgb(212 + tone, 198 + tone, 162 + tone * 0.9);
            }
            case ArmorStuff.Fur:
            {
                if (y >= 23) return Clear;
                double dx = x - 16, dy = y - 24, outer = dx * dx / (14.0 * 14) + dy * dy / (20.0 * 20), inner = dx * dx / 36 + dy * dy / 64;
                double strand = Hashing.Unit(8721, (int)(System.Math.Atan2(dy, dx) * 15), 0, 15);
                if (inner < 1 || outer > 1 + (strand - 0.6) * 0.3) return Clear;
                double tone = (strand < 0.35 ? -28 : strand > 0.7 ? 20 : 0) + (Hashing.Unit(8722, px, py, 16) - 0.5) * 18 - dx;
                if (inner < 1.35) return Rgb(84 + tone, 56 + tone * 0.8, 34 + tone * 0.6);
                return outer > 0.72 ? Rgb(212 + tone, 192 + tone, 152 + tone) : Rgb(140 + tone, 98 + tone * 0.85, 58 + tone * 0.7);
            }
            default:
            {
                double mx = x > 16 ? 31 - px : px;
                var (d, t) = Strand((int)mx, py, [11, 24, 5, 19, 3, 12, 6, 6, 11, 2]);
                double half = 3.6 - t * 3;
                if (d > half) return Clear;
                double tone = -(x - 16) * 1.2 + (Hashing.Unit(8723, px, py, 17) - 0.5) * 14 + (t < 0.6 && (int)(t * 22) % 3 == 0 ? -38 : 0);
                if (d > half - 0.9 && half > 1.2) return Rgb(120 + tone, 104 + tone, 76 + tone);
                return Rgb(230 + tone, 218 + tone, 186 + tone);
            }
        }
    }

    // ---------------- Metallplättchen ----------------

    /// <summary>Ein Bund Plättchen: fünf kleine, unten runde Bleche mit je zwei Löchern, mit Zwirn zusammengebunden.</summary>
    private static (byte R, byte G, byte B, byte A) PlateletsTexel(Metal metal, int px, int py)
    {
        static bool Blank(double x, double y) => x is >= 0 and < 11 && y >= 0 && (y < 8 || InEllipse(x, y, 5.5, 8, 5.5, 4.5) && y < 13);
        double cx = px + 0.5, cy = py + 0.5;
        if (Seg(px, py, 14, 13, 24, 27) <= 0.9 || Seg(px, py, 18, 13, 14, 25) <= 0.9)
            return (px + py) % 3 == 0 ? Rgb(112, 80, 46) : Rgb(202, 166, 110);
        var c = ArmorTone(metal);
        (int X, int Y)[] blanks = [(3, 2), (18, 3), (1, 15), (19, 17), (10, 9)];
        for (int i = blanks.Length - 1; i >= 0; i--) // das letzte liegt oben
        {
            double x = cx - blanks[i].X, y = cy - blanks[i].Y;
            if (!Blank(x, y)) continue;
            if (!Blank(x - 1, y) || !Blank(x + 1, y) || !Blank(x, y - 1) || !Blank(x, y + 1)) return Rgb(c.R * 0.34, c.G * 0.34, c.B * 0.34);
            if (y is >= 2 and < 4 && (x is >= 2 and < 4 || x is >= 7 and < 9)) return Rgb(30, 24, 24); // Löcher
            double tone = (5.5 - x) * 5 + (5 - y) * 3 + (!Blank(x - 2, y) || !Blank(x, y - 2) ? 30 : 0);
            return Worked(ArmorParts.StuffOf(metal), px, py, tone);
        }
        return Clear;
    }

    // ---------------- Zusammengebaute Stücke ----------------

    /// <summary>Alle drei Schichten übereinander: unten schaut das Polster hervor, darüber die Kette, obenauf die Platten.</summary>
    private static (byte R, byte G, byte B, byte A) AssembledTexel(ArmorPiece zone, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5, m = x > 16 ? 32 - x : x;
        (byte, byte, byte, byte) Plate(double centre, double half, double top, double bottom, Func<double, double, bool> inside)
        {
            double mid = x > 16 && centre != 16 ? 32 - centre : centre;
            return ArmorStuffPixel(ArmorLayer.Outer, ArmorStuff.Steel, px, py, (x - mid) / half, (y - top) / (bottom - top), Depth(inside, x, y));
        }
        (byte, byte, byte, byte) Mail(Func<double, double, bool> inside) =>
            ArmorStuffPixel(ArmorLayer.Chain, ArmorStuff.Iron, px, py, (x - 16) / 14, y / 32, Depth(inside, x, y));
        (byte, byte, byte, byte) Cloth(Func<double, double, bool> inside) =>
            ArmorStuffPixel(ArmorLayer.Padding, ArmorStuff.Linen, px, py, (x - 16) / 14, y / 32, Depth(inside, x, y));
        static double Mirror(double a) => a > 16 ? 32 - a : a;

        switch (zone)
        {
            case ArmorPiece.Helmet:
            {
                Func<double, double, bool> helm = (a, b) => b < 14 && InEllipse(a, b, 16, 14, 10.5, 11) || b is >= 1.5 and < 5 && Mirror(a) >= 14.5
                                                            || b is >= 14 and < 17 && Mirror(a) >= 3.5;
                Func<double, double, bool> hood = (a, b) => b is >= 14 and < 25 && Mirror(a) >= 5.5 - System.Math.Max(0, b - 20) * 0.5;
                Func<double, double, bool> padding = (a, b) => b is >= 25 and < 30 && Mirror(a) >= 4;
                if (helm(x, y))
                {
                    if (y >= 14 && y < 17) return Tone(ArmorTone(Metal.Steel), y < 15 ? 36 : y > 16 ? -56 : -8);
                    if (y < 14 && System.Math.Abs(x - 16) < 1) return Tone(ArmorTone(Metal.Steel), x < 16 ? 52 : -40);
                    return Plate(16, 11, 2, 17, helm);
                }
                if (hood(x, y))
                {
                    if (y < 23 && m is >= 14.8) return Tone(ArmorTone(Metal.Steel), x < 16 ? 30 : -30); // Nasenschutz
                    return InEllipse(x, y, 16, 18, 5.6, 6) ? Rgb(48, 36, 30) : Mail((a, b) => hood(a, b) || helm(a, b) || padding(a, b));
                }
                return padding(x, y) ? Cloth((a, b) => padding(a, b) || hood(a, b)) : Clear;
            }
            case ArmorPiece.Chest:
            {
                Func<double, double, bool> pauldron = (a, b) => b < 12.5 && InEllipse(Mirror(a), b, 6.5, 12.5, 5.5, 8);
                Func<double, double, bool> breast = (a, b) => InPolygon(a, b, [9, 4.5, 12, 4, 16, 7.5, 20, 4, 23, 4.5, 24.5, 12, 22.5, 20, 16, 23, 9.5, 20, 7.5, 12]);
                Func<double, double, bool> shirt = (a, b) => InPolygon(a, b, [8, 6, 24, 6, 23.5, 16, 25, 27, 7, 27, 8.5, 16])
                                                             || InPolygon(Mirror(a), b, [8, 8, 2, 12, 1.5, 20, 6, 21, 9, 15]);
                Func<double, double, bool> hem = (a, b) => b is >= 27 and < 30 && Mirror(a) >= 6.5;
                if (pauldron(x, y)) return Plate(6.5, 5.5, 4.5, 12.5, pauldron);
                if (breast(x, y))
                {
                    if (y > 8 && System.Math.Abs(x - 16) < 1) return Tone(ArmorTone(Metal.Steel), x < 16 ? 52 : -40);
                    return Plate(16, 9, 4, 23, breast);
                }
                if (shirt(x, y)) return Mail((a, b) => shirt(a, b) || breast(a, b) || hem(a, b));
                return hem(x, y) ? Cloth((a, b) => hem(a, b) || shirt(a, b)) : Clear;
            }
            default:
            {
                Func<double, double, bool> thigh = (a, b) => InPolygon(Mirror(a), b, [4, 8, 13.8, 8, 13, 15.5, 5.5, 15.5]);
                Func<double, double, bool> knee = (a, b) => InEllipse(Mirror(a), b, 9.3, 18.5, 4.6, 3.8);
                Func<double, double, bool> greave = (a, b) => InPolygon(Mirror(a), b, [5.5, 22, 13.5, 22, 12, 28, 6.5, 28]);
                Func<double, double, bool> legs = (a, b) => InPolygon(Mirror(a), b, [3, 6, 15.5, 6, 14.5, 16, 13, 28, 5.5, 28, 4, 18]);
                Func<double, double, bool> feet = (a, b) => b is >= 28 and < 31 && Mirror(a) is >= 4.5 and < 14;
                if (y is >= 2 and < 6)
                {
                    if (m < 3) return Clear;
                    if (px is >= 14 and <= 17 && py is >= 3 and <= 4) return Tone(ArmorTone(Metal.Steel), 30);
                    return Rgb(py == 2 ? 138 : py == 5 ? 82 : 112, py == 2 ? 92 : py == 5 ? 52 : 70, py == 2 ? 56 : py == 5 ? 32 : 44);
                }
                if (knee(x, y)) return Plate(9.3, 4.6, 14.7, 22.3, knee);
                if (thigh(x, y)) return Plate(9.3, 5, 8, 15.5, thigh);
                if (greave(x, y)) return Plate(9.3, 4.2, 22, 28, greave);
                if (legs(x, y)) return Mail((a, b) => legs(a, b) || feet(a, b));
                return feet(x, y) ? Cloth((a, b) => feet(a, b) || legs(a, b)) : Clear;
            }
        }
    }

    // ---------------- Kettenringe, Nähzeug, Ständer ----------------

    /// <summary>Ein Bund Ringe: fünf ineinander gelegte Drahtringe, mit Zwirn zusammengebunden.</summary>
    private static (byte R, byte G, byte B, byte A) ChainRingsTexel(Metal metal, int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        if (Seg(px, py, 13, 22, 20, 15) <= 1.1) return (px + py) % 3 == 0 ? Rgb(112, 80, 46) : Rgb(176, 140, 88);
        var c = ArmorTone(metal);
        (double X, double Y)[] rings = [(10, 10), (21, 9), (8.5, 21), (22.5, 20.5), (15.5, 17)];
        for (int i = rings.Length - 1; i >= 0; i--) // der letzte liegt oben
        {
            double dx = x - rings[i].X, dy = y - rings[i].Y, d = System.Math.Sqrt(dx * dx + dy * dy);
            if (d < 3 || d > 6.6) continue;
            if (d < 3.8 || d > 5.8) return Rgb(c.R * 0.42, c.G * 0.42, c.B * 0.42);
            double tone = -(dx + dy) * 7 + (Hashing.Unit(8501 + (int)metal, px, py, 7) - 0.5) * 12;
            if (metal == Metal.Copper && Hashing.Unit(8502, px / 2, py / 2, 8) < 0.07) return Rgb(100, 156, 120);
            if (metal == Metal.Iron && Hashing.Unit(8503, px / 2, py / 2, 9) < 0.1) return Rgb(150, 84, 52);
            if (metal == Metal.Steel && dx + dy < -5.5) tone += 40;
            return Rgb(c.R + tone, c.G + tone, c.B + tone);
        }
        return Clear;
    }

    /// <summary>Nähzeug: eine Knochennadel, der Zwirn durch ihr Öhr und ein Knäuel.</summary>
    private static (byte R, byte G, byte B, byte A) SewingKitTexel(int px, int py)
    {
        double x = px + 0.5, y = py + 0.5;
        // Nadel: zur Spitze unten links schmal
        double needle = Seg(px, py, 4, 26, 22, 6), along = System.Math.Clamp((x - 4) / 18, 0, 1);
        if (needle <= 0.5 + along * 1.4) return needle < 0.6 ? Rgb(246, 238, 214) : Rgb(188, 172, 138);
        double ex = x - 23, ey = y - 5, eye = System.Math.Sqrt(ex * ex + ey * ey);
        if (eye <= 3.2) return eye < 1.2 ? Clear : ex + ey < 0 ? Rgb(246, 238, 214) : Rgb(188, 172, 138);
        ReadOnlySpan<double> thread = [24, 5, 29, 7, 29, 12, 24, 15, 19, 14, 15, 18, 17, 23, 22, 23];
        for (int i = 0; i + 3 < thread.Length; i += 2)
            if (Seg(px, py, thread[i], thread[i + 1], thread[i + 2], thread[i + 3]) <= 0.8) return Rgb(196, 162, 104);
        double bx = x - 22.5, by = y - 24, ball = bx * bx / 42 + by * by / 34;
        if (ball > 1) return Clear;
        double tone = -(bx + by) * 4 + ((px * 2 + py * 3) % 7 < 2 ? -30 : 0) - (ball > 0.72 ? 26 : 0);
        return Rgb(176 + tone, 140 + tone, 88 + tone * 0.8);
    }

    /// <summary>Rüstungsständer aus Holz: Kopfholz, Schulterstange, Hüftholz und ein Fuß.</summary>
    private static (byte R, byte G, byte B, byte A) StandTexel(int px, int py)
    {
        static bool Wood(double x, double y) =>
            InEllipse(x, y, 16, 5, 3.6, 3.4)
            || x is >= 14.5 and < 17.5 && y is >= 7 and < 27
            || y is >= 10 and < 13 && x is >= 5 and < 27
            || y is >= 13 and < 16 && x is >= 5 and < 7.5
            || y is >= 13 and < 16 && x is >= 24.5 and < 27
            || y is >= 19 and < 21.5 && x is >= 10 and < 22
            || InPolygon(x, y, [10, 26, 22, 26, 27, 31, 5, 31]);

        double px2 = px + 0.5, py2 = py + 0.5;
        if (!Wood(px2, py2)) return Clear;
        int depth = Depth(Wood, px2, py2);
        bool upright = px is >= 14 and <= 17;
        double grain = Hashing.Unit(8601, upright ? px : px / 4, upright ? py / 4 : py, 10) < 0.3 ? -20 : 0;
        double tone = grain + (depth == 1 ? -44 : 0) + (upright ? (16 - px2) * 9 : 0) + (Hashing.Unit(8602, px, py, 11) - 0.5) * 12;
        return Rgb(162 + tone, 120 + tone, 74 + tone * 0.8);
    }
}
