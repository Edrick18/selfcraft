using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Items
{
    /// <summary>Flächen der Pilzzucht (<c>Models.ShroomFarm.cs</c>), hinter allen anderen Kacheln. Neues nur hinten anfügen.</summary>
    public static class ShroomTiles
    {
        /// <summary>Lose Brut; Stroh von oben und von der Seite, trocken und nass; dasselbe mit dünnem und mit dichtem Geflecht.</summary>
        public const int SpawnLump = 0, Straw = 1, StrawSide = 2, StrawWet = 3, StrawWetSide = 4, WebThin = 5, WebThinSide = 6, WebThick = 7, WebThickSide = 8;

        /// <summary>Kompost mit Mist, dasselbe durchwachsen, die Deckerde und die Deckerde, durch die das Geflecht bricht; reines Geflecht.</summary>
        public const int Mix = 9, MixWeb = 10, Casing = 11, CasingWeb = 12, Fuzz = 13;

        /// <summary>Trocken: feines Geflecht auf Stroh, Kompost mit Mist, Deckerde ohne und mit Geflecht.</summary>
        public const int WebThinDry = 14, WebThinDrySide = 15, MixDry = 16, CasingDry = 17, CasingWebDry = 18;

        /// <summary>Zuchtsack: Späne und Stroh hinter Folie, beide mit dem ersten Geflecht, dann halb und ganz durchwachsen, und die leere Folie des zugebundenen Endes.</summary>
        public const int BagChips = 19, BagStraw = 20, BagChipsWeb = 21, BagStrawWeb = 22, BagChipsHalf = 23, BagStrawHalf = 24, BagWhite = 25, Film = 26;

        public const int Count = Film + 1;

        /// <summary>Wand des Zuchtsacks, je Füllung und Geflecht (<see cref="GrowBags.WebOf"/>).</summary>
        public static int Bag(bool straw, int web) => web >= 3 ? BagWhite : BagChips + web * 2 + (straw ? 1 : 0);

        /// <summary>Strohbeet von oben und von der Seite, je Geflecht (<see cref="ShroomBeds.Webs"/>) und Nässe.</summary>
        public static (int Top, int Side) Bed(int web, bool wet)
        {
            var (top, side) = web switch { < 2 => wet ? (StrawWet, StrawWetSide) : (Straw, StrawSide), 2 => wet ? (WebThin, WebThinSide) : (WebThinDry, WebThinDrySide), _ => (WebThick, WebThickSide) };
            return (Tile(top), Tile(side));
        }

        public static int Tile(int k) => BlockRegistry.TileShroomFarm0 + k;

        public static bool Is(int tile) => tile >= BlockRegistry.TileShroomFarm0 && tile < BlockRegistry.TileShroomFarm0 + Count;
    }
}

namespace Selfcraft.Core.Meshing
{
    using Selfcraft.Core.Items;

    public static partial class TextureAtlas
    {
        private static readonly System.Lazy<Texel[]>[] ShroomSheets = [.. Enumerable.Range(0, ShroomTiles.Count).Select(k => new System.Lazy<Texel[]>(() => PaintShroomTile(k)))];

        private static Texel ShroomFarmTexel(int k, int x, int y) => ShroomSheets[k].Value[y * TileSize + x];

        private static Texel[] PaintShroomTile(int k)
        {
            var s = new ShroomSheet(14100 + k * 50);
            switch (k)
            {
                case ShroomTiles.SpawnLump:
                    s.Straw(ShroomSheet.Damp, 130, lying: false);
                    s.Web(5, 4.6);
                    break;
                case ShroomTiles.Straw or ShroomTiles.StrawSide:
                    s.Straw(ShroomSheet.Dry, 130, lying: k == ShroomTiles.StrawSide);
                    break;
                case ShroomTiles.StrawWet or ShroomTiles.StrawWetSide:
                    s.Straw(ShroomSheet.Wet, 130, lying: k == ShroomTiles.StrawWetSide);
                    break;
                case ShroomTiles.WebThin or ShroomTiles.WebThinSide:
                    s.Straw(ShroomSheet.Wet, 130, lying: k == ShroomTiles.WebThinSide);
                    s.Web(5, 3);
                    break;
                case ShroomTiles.WebThinDry or ShroomTiles.WebThinDrySide:
                    s.Straw(ShroomSheet.Dry, 130, lying: k == ShroomTiles.WebThinDrySide);
                    s.Web(5, 3);
                    break;
                case ShroomTiles.WebThick or ShroomTiles.WebThickSide:
                    s.Straw(ShroomSheet.Damp, 130, lying: k == ShroomTiles.WebThickSide);
                    s.Web(6, 6.2);
                    break;
                case ShroomTiles.Mix or ShroomTiles.MixWeb:
                    s.Earth((74, 54, 36), 22, 0.10);
                    s.Straw(ShroomSheet.Wet, 16, lying: false);
                    if (k == ShroomTiles.MixWeb) s.Web(6, 5);
                    break;
                case ShroomTiles.MixDry:
                    s.Earth((104, 80, 56), 22, 0.10);
                    s.Straw(ShroomSheet.Damp, 16, lying: false);
                    break;
                case ShroomTiles.Casing or ShroomTiles.CasingWeb or ShroomTiles.CasingDry or ShroomTiles.CasingWebDry:
                    s.Earth(k is ShroomTiles.Casing or ShroomTiles.CasingWeb ? (78, 56, 38) : (124, 94, 66), 26, 0.05);
                    if (k is ShroomTiles.CasingWeb or ShroomTiles.CasingWebDry) s.Web(4, 2.8);
                    break;
                case ShroomTiles.BagChips or ShroomTiles.BagChipsWeb or ShroomTiles.BagChipsHalf:
                    s.Chips(70);
                    if (k == ShroomTiles.BagChipsWeb) s.Web(4, 2.8);
                    if (k == ShroomTiles.BagChipsHalf) s.Web(5, 5);
                    s.Foil(0.10);
                    break;
                case ShroomTiles.BagStraw or ShroomTiles.BagStrawWeb or ShroomTiles.BagStrawHalf:
                    s.Straw(ShroomSheet.Damp, 130, lying: false);
                    if (k == ShroomTiles.BagStrawWeb) s.Web(4, 2.8);
                    if (k == ShroomTiles.BagStrawHalf) s.Web(5, 5);
                    s.Foil(0.10);
                    break;
                case ShroomTiles.BagWhite:
                    s.Fluff();
                    s.Foil(0.06);
                    break;
                case ShroomTiles.Film:
                    s.Fluff();
                    s.Foil(0.75);
                    break;
                default:
                    s.Fluff();
                    break;
            }
            return s.Pixels;
        }

        /// <summary>Ein Blatt, auf das Halme, Krume und Pilzfäden gezeichnet werden; was über den Rand läuft, kommt gegenüber wieder herein, darum schließt die Kachel ohne Naht an.</summary>
        private sealed class ShroomSheet(int seed)
        {
            /// <summary>Halme, wie sie liegen: goldgelb und trocken, dunkel vor Nässe, und dazwischen.</summary>
            public static readonly (int R, int G, int B) Dry = (212, 184, 116), Wet = (150, 118, 66), Damp = (182, 152, 94);

            private readonly double[] _r = new double[TileSize * TileSize], _g = new double[TileSize * TileSize], _b = new double[TileSize * TileSize];
            private int _rolls;

            public Texel[] Pixels => [.. Enumerable.Range(0, TileSize * TileSize).Select(i => Rgb(_r[i], _g[i], _b[i]))];

            private double Roll() => Hashing.Unit(seed, _rolls++, 5, 3);

            private void Set(int x, int y, double r, double g, double b, double t = 1)
            {
                int i = Wrap(y, TileSize) * TileSize + Wrap(x, TileSize);
                (_r[i], _g[i], _b[i]) = (_r[i] + (r - _r[i]) * t, _g[i] + (g - _g[i]) * t, _b[i] + (b - _b[i]) * t);
            }

            /// <summary>Krume: grobe und feine Körner, dazwischen dunkle Fugen und ein paar helle Bröckchen.</summary>
            public void Earth((int R, int G, int B) c, double rough, double crumbs)
            {
                for (int y = 0; y < TileSize; y++)
                for (int x = 0; x < TileSize; x++)
                {
                    var cell = Cells(seed + 7, x + 0.5, y + 0.5, 4);
                    double v = Fbm(seed, x + 0.5, y + 0.5, 8) * rough + (Hashing.Unit(seed + 8, cell.Id, 0, 1) - 0.5) * rough * 1.4;
                    if (cell.D2 - cell.D1 < 0.8) v -= rough * 0.8;
                    if (Hashing.Unit(seed + 9, cell.Id, 0, 2) < crumbs) v += 34;
                    Set(x, y, c.R + v, c.G + v * 0.9, c.B + v * 0.75);
                }
            }

            /// <summary>Halme übereinander, jeder einen Bildpunkt dick mit einem Schatten daneben: oben kreuz und quer, an der Seite (<paramref name="lying"/>) in flachen Lagen.</summary>
            public void Straw((int R, int G, int B) c, int stalks, bool lying)
            {
                if (_r[0] == 0)
                    for (int y = 0; y < TileSize; y++)
                    for (int x = 0; x < TileSize; x++)
                    {
                        double v = Hashing.Unit(seed + 1, x, y, 4) * 14;
                        Set(x, y, c.R * 0.55 + v, c.G * 0.52 + v, c.B * 0.50 + v * 0.7);
                    }
                for (int n = 0; n < stalks; n++)
                {
                    double depth = 0.72 + 0.32 * n / stalks, tint = (Roll() - 0.5) * 34, angle = lying ? (Roll() - 0.5) * 0.5 : Roll() * System.Math.PI;
                    double x = Roll() * TileSize, y = Roll() * TileSize, dx = System.Math.Cos(angle), dy = System.Math.Sin(angle);
                    int length = 8 + (int)(Roll() * 15), knot = Roll() < 0.3 ? 3 + (int)(Roll() * length) : -1; // der Halmknoten
                    bool steep = System.Math.Abs(dy) > System.Math.Abs(dx);
                    for (int i = 0; i < length; i++)
                    {
                        double light = tint + (Hashing.Unit(seed + 2, n, i, 0) - 0.5) * 10 + (i == knot ? -30 : i == 0 || i == length - 1 ? 12 : 0);
                        int px = (int)System.Math.Floor(x + dx * i), py = (int)System.Math.Floor(y + dy * i);
                        Set(px, py, c.R * depth + light, c.G * depth + light * 0.93, c.B * depth + light * 0.72);
                        Shade(px + (steep ? 1 : 0), py + (steep ? 0 : 1), 0.84);
                    }
                }
            }

            /// <summary>Holzspäne: kurze, kantige Splitter, zwei Bildpunkte breit, jeder in seinem Ton und mit einem Schatten darunter.</summary>
            public void Chips(int count)
            {
                for (int y = 0; y < TileSize; y++)
                for (int x = 0; x < TileSize; x++)
                {
                    double v = Hashing.Unit(seed + 3, x, y, 4) * 12;
                    Set(x, y, 84 + v, 58 + v, 36 + v * 0.8);
                }
                for (int n = 0; n < count; n++)
                {
                    double depth = 0.74 + 0.3 * n / count, tone = Roll(), angle = Roll() * System.Math.PI, dx = System.Math.Cos(angle), dy = System.Math.Sin(angle), x = Roll() * TileSize, y = Roll() * TileSize;
                    var c = tone < 0.45 ? (R: 206, G: 160, B: 104) : tone < 0.8 ? (R: 176, G: 128, B: 78) : (R: 134, G: 92, B: 56);
                    int length = 4 + (int)(Roll() * 5);
                    bool steep = System.Math.Abs(dy) > System.Math.Abs(dx);
                    for (int i = 0; i < length; i++)
                    for (int w = 0; w < 3; w++)
                    {
                        int px = (int)System.Math.Floor(x + dx * i) + (steep ? w : 0), py = (int)System.Math.Floor(y + dy * i) + (steep ? 0 : w);
                        if (w == 2) Shade(px, py, 0.80);
                        else
                        {
                            double light = (w == 0 ? 10 : -6) + (Hashing.Unit(seed + 4, n, i, w) - 0.5) * 12;
                            Set(px, py, c.R * depth + light, c.G * depth + light * 0.9, c.B * depth + light * 0.7);
                        }
                    }
                }
            }

            /// <summary>Folie darüber: Falten von oben nach unten, die einen dunkler, die anderen mit einem hellen Glanz. <paramref name="haze"/> ist, wie sehr sie selbst zu sehen ist.</summary>
            public void Foil(double haze)
            {
                for (int y = 0; y < TileSize; y++)
                for (int x = 0; x < TileSize; x++)
                {
                    double way = x + 0.5 + Fbm(seed + 30, 0.5, y + 0.5, 8) * 5, fold = Fbm(seed + 31, way, y * 0.12 + 0.5, 6);
                    Set(x, y, 188, 200, 206, haze);
                    if (fold < -0.18) Shade(x, y, 1 + System.Math.Max(-0.16, (fold + 0.18) * 0.7));
                    else if (fold > 0.26) Set(x, y, 244, 249, 252, System.Math.Min(0.55, (fold - 0.26) * 3.2));
                }
            }

            private void Shade(int x, int y, double by)
            {
                int i = Wrap(y, TileSize) * TileSize + Wrap(x, TileSize);
                (_r[i], _g[i], _b[i]) = (_r[i] * by, _g[i] * by, _b[i] * by);
            }

            /// <summary>
            /// Pilzgeflecht: weiße Flecken, von deren Rand feine Fäden ausgehen. Je größer sie sind (<paramref name="size"/>, Halbmesser in Bildpunkten), desto mehr wachsen sie zusammen, bis
            /// nur noch Lücken bleiben.
            /// </summary>
            public void Web(int patches, double size)
            {
                var spots = new List<(double X, double Y, double R)>();
                for (int n = 0; n < patches; n++)
                {
                    var best = (X: 0.0, Y: 0.0, Far: -1.0);
                    for (int t = 0; t < 12; t++) // von zwölf Plätzen der, der am weitesten von den anderen weg ist
                    {
                        double x = Roll() * TileSize, y = Roll() * TileSize, far = spots.Count == 0 ? 1 : spots.Min(s => Apart(x, s.X) * Apart(x, s.X) + Apart(y, s.Y) * Apart(y, s.Y));
                        if (far > best.Far) best = (x, y, far);
                    }
                    spots.Add((best.X, best.Y, size * (0.7 + Roll() * 0.6)));
                }
                foreach (var s in spots)
                    for (int k = 0; k < 6; k++)
                    {
                        double angle = (k + Roll() * 0.8) * System.Math.Tau / 6;
                        Thread(s.X + System.Math.Cos(angle) * s.R * 0.7, s.Y + System.Math.Sin(angle) * s.R * 0.7, angle, 3 + (int)(Roll() * size * 1.5), 0.6);
                    }
                for (int y = 0; y < TileSize; y++)
                for (int x = 0; x < TileSize; x++)
                {
                    double soft = Fbm(seed + 20, x + 0.5, y + 0.5, 4), wide = Fbm(seed + 21, x + 0.5, y + 0.5, 4), near = 0;
                    foreach (var s in spots)
                    {
                        double dx = Apart(x + 0.5 + soft * 3, s.X), dy = Apart(y + 0.5 + wide * 3, s.Y);
                        near += System.Math.Exp(-(dx * dx + dy * dy) / (s.R * s.R) * 1.6); // zwei Flecken nebeneinander füllen auch, was dazwischenliegt
                    }
                    double edge = near - 0.36 + Fbm(seed + 22, x + 0.5, y + 0.5, 4) * 0.25 + (Hashing.Unit(seed + 23, x, y, 6) - 0.5) * 0.10;
                    if (edge > 0) Fluff(x, y, System.Math.Min(1, edge * 2.2), System.Math.Min(0.94, 0.35 + edge * 4));
                }
            }

            /// <summary>Geschlossener, flaumiger Belag über die ganze Fläche.</summary>
            public void Fluff()
            {
                for (int y = 0; y < TileSize; y++)
                for (int x = 0; x < TileSize; x++)
                    Fluff(x, y, 0.7, 1);
            }

            private void Fluff(int x, int y, double thick, double t)
            {
                double v = thick * 14 - 10 + Fbm(seed + 24, x + 0.5, y + 0.5, 4) * 8 + (Hashing.Unit(seed + 25, x, y, 7) - 0.5) * 5;
                Set(x, y, 228 + v, 224 + v, 212 + v, t);
            }

            /// <summary>Abstand auf einer Achse, über den Rand der Kachel hinweg.</summary>
            private static double Apart(double a, double b)
            {
                double d = System.Math.Abs(a - b) % TileSize;
                return System.Math.Min(d, TileSize - d);
            }

            private void Thread(double x, double y, double angle, int length, double strength)
            {
                for (int i = 0; i < length; i++)
                {
                    double t = strength * (1 - 0.5 * i / length), v = Roll() * 14;
                    Set((int)System.Math.Floor(x), (int)System.Math.Floor(y), 234 + v, 230 + v, 216 + v, t);
                    angle += (Roll() - 0.5) * 0.9;
                    x += System.Math.Cos(angle);
                    y += System.Math.Sin(angle);
                    if (length > 7 && i > 2 && Roll() < 0.14) Thread(x, y, angle + (Roll() < 0.5 ? 0.9 : -0.9), length / 2, strength * 0.85);
                }
            }
        }
    }
}
