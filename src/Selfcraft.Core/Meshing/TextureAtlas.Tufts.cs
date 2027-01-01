using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Büschel hohen Grases (<see cref="GrassTufts"/>), Halm für Halm gezeichnet: einen Bildpunkt breit, unten hier und da zwei, leicht gebogen und verschieden lang, dazwischen
/// Lücken. Gefüllt sind am Fuß rund 60 von 100 Bildpunkten, auf halber Höhe ein gutes Drittel, oben ein Zehntel. Der Ton ist im Mittel der des Grasbodens
/// (<see cref="BlockRegistry.TileGrassTop"/>), am Fuß dunkel, wo sich die Halme gegenseitig Licht nehmen, zur Spitze hell. Die zweite Zeichnung trägt Rispen und Ähren.
/// </summary>
public static partial class TextureAtlas
{
    /// <summary>
    /// Im Bild für die Grafikkarte (<see cref="TuftLevels"/>) sagt die Deckkraft der Halme, wie früh sie im Herbst strohig werden: von <see cref="TuftGreenest"/>, das bleibt
    /// grün, bis 255, das wird zuerst reif. Alles darüber deckt voll.
    /// </summary>
    public const int TuftGreenest = 140;

    /// <summary>So viel vom Weg zur Spitze und so viele der Halme (Anteil) sind mitten im Herbst reif.</summary>
    public const float TuftRipens = 0.4f;

    private static readonly System.Lazy<TuftSheet[]> TuftSheets = new(() =>
    [
        .. Enumerable.Range(0, GrassTufts.Drawings * GrassTufts.Heights.Length).Select(i => new TuftSheet(24000 + i * 8, GrassTufts.Heights[i % GrassTufts.Heights.Length], 2).Draw()),
        .. Enumerable.Range(0, GrassTufts.Feet).Select(i => new TuftSheet(24400 + i * 8, TileSize, 1).DrawFoot()),
    ]);

    /// <summary>Blatt und Teil (0 unten) der <paramref name="k"/>-ten Kachel.</summary>
    private static (int Sheet, int Part) TuftPlace(int k)
    {
        int foot = k - (GrassTufts.TileCount - GrassTufts.Feet);
        if (foot >= 0) return (GrassTufts.Drawings * GrassTufts.Heights.Length + foot, 0);
        var (drawing, height, part) = GrassTufts.Of(k);
        return (drawing * GrassTufts.Heights.Length + height, part);
    }

    private static Texel TuftTexel(int k, int x, int y)
    {
        var (sheet, part) = TuftPlace(k);
        return TuftSheets.Value[sheet].Px[((part + 1) * TileSize - 1 - y) * TileSize + x];
    }

    /// <summary>
    /// Eine Kachel der Büschel mit allen kleineren Bildstufen hintereinander, für die Grafikkarte. Gemittelt gingen in der Ferne die lückigen Spitzen verloren, und der
    /// dichte Fuß wüchse zu; ab dort läge die Wiese auf einmal glatt da. Darum bleibt hier in jeder Zeile jeder Stufe so viel gefüllt, wie es im vollen Bild ist.
    /// </summary>
    public static byte[] TuftLevels(int tile)
    {
        var (sheet, part) = TuftPlace(tile - BlockRegistry.TileTuft0);
        var data = new List<byte>(TileSize * TileSize * 6);
        for (int level = 0, size = TileSize; size > 0; level++, size >>= 1)
        {
            // Wo eine Zeile weniger als einen ganzen Punkt füllt, trägt sie ihn der nächsten zu; womit das anfängt, ist je Blatt anders, im Mittel stimmt es dann
            var px = TuftSheets.Value[sheet].Level(level, ((sheet * 5 + level * 3) % 16 + 0.5) / 16);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var (r, g, b, a) = px[((part + 1) * size - 1 - y) * size + x];
                data.AddRange([r, g, b, a]);
            }
        }
        return [.. data];
    }

    /// <summary>Ein Blatt, eine Kachel breit und <paramref name="tiles"/> hoch; Zeile 0 ist der Boden.</summary>
    private sealed class TuftSheet(int seed, int height, int tiles)
    {
        private static readonly (double R, double G, double B) Green = (76, 131, 47), Straw = (114, 114, 88), Ear = (124, 126, 82);

        /// <summary>Die zweite Zeichnung jeder Höhe: Jeder fünfte lange Halm trägt eine Rispe.</summary>
        private readonly bool _eared = seed is >= 24000 + 8 * 8 and < 24400;

        public readonly Texel[] Px = new Texel[TileSize * tiles * TileSize];

        /// <summary>Wie früh ein Bildpunkt im Herbst reif wird, 0–1.</summary>
        private readonly float[] _ripe = new float[TileSize * tiles * TileSize];

        private int _rolls;

        private double Roll() => Hashing.Unit(seed, _rolls++, 0, 0);

        public TuftSheet Draw()
        {
            const int low = 11;
            int tall = 13 + height / 8;
            // Ein Teil der kurzen Halme steht hinter, der Rest vor den langen
            for (int i = 0; i < low / 2; i++) Blade(2 + 28 * Roll(), Roll() * 3, 3 + Roll() * height * 0.22, 0.2, bend: 0.5);
            // Die langen stehen ungefähr gleich weit auseinander, aber in bunter Reihenfolge hintereinander
            foreach (var (place, k) in Enumerable.Range(0, tall).OrderBy(i => Hashing.Unit(seed, i, 1, 0)).Select((place, k) => (place, k)))
            {
                bool longest = k == tall / 3 || k == 2 * tall / 3; // sie geben dem Büschel seine Höhe
                double foot = 2.5 + 27 * (place + Roll()) / tall, length = height * (0.42 + 0.58 * Roll()) * (1 - 0.25 * System.Math.Abs(foot - 16) / 14);
                double start = System.Math.Pow(Roll(), 1.5) * 4, droop = Roll() < 0.12 ? 1.9 : 1, wide = Roll() < 0.3 ? 0.4 : 0;
                int straw = Roll() < 0.1 ? 1 + (int)(Roll() * 3) : 0;
                Blade(longest ? 16 + (foot - 16) * 0.6 : foot, start, longest ? height * 1.03 : length, k / (tall - 1.0), (longest ? 0.4 : 1) * droop, wide, straw, Hashing.Unit(seed, k, 2, 0), ear: _eared && (longest || k % 5 == 1 && length > height * 0.6) ? 3 + height / 9 : 0);
            }
            for (int i = low / 2; i < low; i++) Blade(2 + 28 * Roll(), Roll() * 2, 3 + Roll() * height * 0.22, 0.9, bend: 0.5);
            return Fill();
        }

        /// <summary>Kurze Halme, die um die Mitte herum am Boden liegen, nach außen weniger.</summary>
        public TuftSheet DrawFoot()
        {
            for (int i = 0; i < 44; i++)
            {
                double angle = Roll() * System.Math.Tau, from = 1 + Roll() * 7, length = 2 + Roll() * 4, light = 0.82 + 0.14 * from / 8 + (Roll() - 0.5) * 0.14;
                for (double d = from; d < from + length; d += 0.5)
                    Dot((int)System.Math.Floor(16 + System.Math.Cos(angle) * d), (int)System.Math.Floor(16 + System.Math.Sin(angle) * d), light, Green, 0);
            }
            return Fill();
        }

        /// <summary>Was durchsichtig bleibt, bekommt die mittlere Farbe.</summary>
        private TuftSheet Fill()
        {
            var mean = Mean(Px, 0, 0, TileSize, Px.Length / TileSize, TileSize).Color;
            for (int i = 0; i < Px.Length; i++)
                if (Px[i].A == 0) Px[i] = mean with { A = 0 };
            return this;
        }

        private static (Texel Color, int Count) Mean(Texel[] px, int x0, int y0, int wide, int high, int row)
        {
            int r = 0, g = 0, b = 0, n = 0;
            for (int y = y0; y < y0 + high; y++)
            for (int x = x0; x < x0 + wide; x++)
                if (px[y * row + x] is { A: > 0 } c) (r, g, b, n) = (r + c.R, g + c.G, b + c.B, n + 1);
            if (n == 0) return default;
            Texel mean = ((byte)(r / n), (byte)(g / n), (byte)(b / n), 255);
            return (mean, n);
        }

        /// <summary>Das Blatt in einer kleineren Bildstufe: Jede Zeile füllt so viele Punkte, wie es im vollen Bild sind, die vollsten zuerst.</summary>
        /// <param name="owed">Was die unterste Zeile schon an Füllung mitbekommt, 0–1 Punkt.</param>
        public Texel[] Level(int level, double owed)
        {
            int cell = 1 << level, wide = TileSize >> level, high = Px.Length / TileSize >> level;
            var small = new Texel[wide * high];
            var empty = Px.First(c => c.A == 0);
            var row = new (Texel Color, int Count)[wide];
            for (int y = 0; y < high; y++)
            {
                for (int x = 0; x < wide; x++)
                {
                    row[x] = Mean(Px, x * cell, y * cell, cell, cell, TileSize);
                    owed += row[x].Count / (double)(cell * cell);
                    small[y * wide + x] = empty;
                }
                // Was auf einem gefüllten Punkt steht, hat Vorrang, sonst zerfielen die Halme in schwebende Punkte
                bool Filled(int x) => y > 0 && x >= 0 && x < wide && small[(y - 1) * wide + x].A > 0;
                double Worth(int x) => row[x].Count / (double)(cell * cell) + (Filled(x) ? 0.6 : Filled(x - 1) || Filled(x + 1) ? 0.3 : 0) + 0.05 * Hashing.Unit(seed, x, y, 3 + level);
                foreach (int x in Enumerable.Range(0, wide).Where(x => row[x].Count > 0).OrderByDescending(Worth).Take((int)owed))
                {
                    owed--;
                    small[y * wide + x] = row[x].Color with { A = (byte)(TuftGreenest + (255 - TuftGreenest) * Ripe(x * cell, y * cell, cell)) };
                }
            }
            return small;
        }

        /// <summary>Die Reife irgendeines gefüllten Bildpunkts im Feld: Gemittelt würde in der Ferne kein Halm mehr richtig reif.</summary>
        private float Ripe(int x0, int y0, int cell)
        {
            int start = (int)(Hashing.Unit(seed, x0, y0, 9) * cell * cell);
            for (int i = 0; i < cell * cell; i++)
            {
                int k = (start + i) % (cell * cell), at = (y0 + k / cell) * TileSize + x0 + k % cell;
                if (Px[at].A > 0) return _ripe[at];
            }
            return 0;
        }

        /// <param name="depth">0 ganz hinten im Büschel und eine Spur dunkler, 1 ganz vorn.</param>
        /// <param name="wide">Bis zu diesem Anteil der Länge ist der Halm zwei Bildpunkte breit.</param>
        /// <param name="straw">So viele Bildpunkte der Spitze sind das ganze Jahr reif.</param>
        /// <param name="early">Wie früh der Halm im Herbst reif wird, 0–1; er wird es von der Spitze her.</param>
        private void Blade(double foot, double start, double length, double depth, double bend, double wide = 0, int straw = 0, double early = 0, int ear = 0)
        {
            double outward = (foot - 16) / 13, lean = outward * 0.1 + (Roll() - 0.5) * 0.16, curve = (outward * 0.45 + (Roll() - 0.5) * 0.55) * bend;
            double tone = 0.86 + (Roll() - 0.5) * 0.16 - (1 - depth) * 0.05;
            var path = new List<(int X, int Y, double T)>();
            double x = foot, y = start;
            for (double s = 0; s < length && y < height; s += 0.2)
            {
                double t = s / length, angle = lean + curve * 1.5 * System.Math.Pow(t, 1.8);
                var at = (X: (int)System.Math.Floor(x), Y: (int)System.Math.Floor(y), t);
                if (path.Count == 0 || path[^1].X != at.X || path[^1].Y != at.Y) path.Add(at);
                (x, y) = (x + System.Math.Sin(angle) * 0.2, y + System.Math.Cos(angle) * 0.2);
            }
            // Ecken aus der Linie nehmen: Schräg laufen die Punkte über die Spitze weiter, sonst sähe der Halm dort doppelt so dick aus
            for (int i = 1; i < path.Count - 1;)
            {
                var (a, b, c) = (path[i - 1], path[i], path[i + 1]);
                bool corner = System.Math.Abs(a.X - c.X) == 1 && System.Math.Abs(a.Y - c.Y) == 1 && System.Math.Abs(a.X - b.X) + System.Math.Abs(a.Y - b.Y) == 1;
                if (corner) path.RemoveAt(i);
                else i++;
            }
            for (int i = 0; i < path.Count; i++)
            {
                var (px, py, t) = path[i];
                double up = System.Math.Min(1, py / (height * 0.9));
                double light = tone - 0.2 * (1 - up) * (1 - up) + 0.14 * t + 0.24 * up;
                float ripe = (float)System.Math.Min(early, 0.35 + 0.65 * t);
                Dot(px, py, light, i >= path.Count - straw ? Straw : Green, ripe);
                if (t < wide) Dot(px + 1, py, light - 0.05, Green, ripe);
                // Rispe: kurze Ährchen wechseln links und rechts am Halm ab, zur Spitze schmaler
                int left = path.Count - 1 - i;
                if (left >= ear || t < 0.5) continue;
                Dot(px, py, light * (left % 2 == 0 ? 0.96 : 0.84), Ear, 0.98f);
                if (left > 0 && left < ear - 1 && left % 2 == 1) Dot(px + (left / 2 % 2 == 0 ? 1 : -1), py, light * 0.9, Ear, 0.98f);
            }
        }

        private void Dot(int x, int y, double light, (double R, double G, double B) c, float ripe)
        {
            if (x < 0 || y < 0 || x >= TileSize || y >= height) return;
            light = System.Math.Round(light / 0.05) * 0.05; // wenige feste Töne, wie von Hand gemalt
            Px[y * TileSize + x] = Rgb(c.R * light, c.G * light, c.B * light);
            _ripe[y * TileSize + x] = System.Math.Min(ripe, 0.98f);
        }
    }
}
