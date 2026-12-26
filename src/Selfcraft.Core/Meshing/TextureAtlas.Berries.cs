using Selfcraft.Core.Gen;
using Selfcraft.Core.World;
using Texel = (byte R, byte G, byte B, byte A);
using Tone = (double R, double G, double B);

namespace Selfcraft.Core.Meshing;

/// <summary>Blattform einer Beerenart.</summary>
public enum BerryLeaf : byte { Oval, Tiny, Clover, Round, Palm, Maple, Lance }

/// <summary>Fruchtform einer Beerenart.</summary>
public enum BerryFruit : byte { Balls, Pair, Cone, Crown, Knobbed, String, Whorl }

/// <summary>Farben und Formen einer Beerenart, nur zum Zeichnen.</summary>
public sealed record BerryLook(BerryLeaf Leaf, (double R, double G, double B) Green, (double R, double G, double B) Twig, BerryFruit Fruit,
    (double R, double G, double B) Ripe, (double R, double G, double B) Unripe, (double R, double G, double B) Petal, (double R, double G, double B) Heart)
{
    /// <summary>Glanzpunkt der reifen Beere. Dunkle Früchte brauchen einen hellen, blauvioletten, sonst gehen sie im dunklen Laub unter; ohne Angabe ist er ein hellerer Ton der Frucht.</summary>
    public (double R, double G, double B)? Shine { get; init; }

    /// <summary>In der Reihenfolge von <see cref="BerryBushes.Kinds"/>.</summary>
    public static readonly BerryLook[] All =
    [
        new(BerryLeaf.Oval, (56, 106, 62), (98, 86, 68), BerryFruit.Balls, (66, 80, 156), (150, 176, 108), (244, 206, 218), (214, 140, 160)) { Shine = (156, 168, 232) }, // Heidelbeere
        new(BerryLeaf.Tiny, (78, 130, 58), (104, 82, 64), BerryFruit.Pair, (158, 22, 36), (178, 192, 112), (238, 158, 184), (190, 90, 120)), // Moosbeere
        new(BerryLeaf.Clover, (92, 156, 54), (120, 150, 70), BerryFruit.Cone, (214, 36, 34), (206, 216, 150), (246, 246, 240), (236, 198, 60)), // Erdbeere
        new(BerryLeaf.Round, (76, 116, 62), (108, 122, 64), BerryFruit.Crown, (240, 154, 44), (166, 182, 92), (248, 248, 244), (226, 214, 130)), // Moltebeere
        new(BerryLeaf.Palm, (66, 118, 48), (106, 80, 70), BerryFruit.Knobbed, (54, 34, 66), (156, 172, 92), (244, 232, 238), (206, 196, 130)) { Shine = (152, 128, 204) }, // Brombeere
        new(BerryLeaf.Palm, (88, 144, 62), (122, 104, 80), BerryFruit.Knobbed, (196, 34, 62), (196, 202, 140), (242, 242, 232), (196, 204, 120)), // Himbeere
        new(BerryLeaf.Maple, (62, 112, 50), (106, 86, 64), BerryFruit.String, (42, 32, 54), (140, 170, 90), (206, 142, 172), (150, 82, 110)) { Shine = (136, 126, 200) }, // Schwarze Johannisbeere
        new(BerryLeaf.Maple, (90, 150, 60), (112, 94, 72), BerryFruit.String, (222, 28, 32), (166, 190, 104), (222, 226, 96), (176, 180, 60)), // Rote Johannisbeere
        new(BerryLeaf.Maple, (76, 126, 62), (120, 104, 80), BerryFruit.String, (250, 240, 198), (150, 184, 96), (204, 222, 140), (164, 186, 90)), // Weiße Johannisbeere
        new(BerryLeaf.Lance, (78, 134, 56), (128, 108, 78), BerryFruit.Whorl, (186, 66, 204), (164, 190, 118), (234, 172, 226), (252, 226, 244)), // Schönfrucht
    ];

    public static BerryLook Of(BerryKind kind) => All[kind.Index];
}

/// <summary>Zweige, Laub, Blüten und Früchte der Beerensträucher (<see cref="BerryTiles"/>): Punkt für Punkt gewachsen und gestempelt, ein Bildpunkt ist am Strauch 1/32 Block.</summary>
public static partial class TextureAtlas
{
    private static readonly System.Lazy<Texel[]>[] BerrySheets = [.. Enumerable.Range(0, BerryTiles.Count).Select(k => new System.Lazy<Texel[]>(() => PaintBerries(k)))];

    private static Texel BerryTexel(int k, int x, int y) => BerrySheets[k].Value[y * TileSize + x];

    private static Texel[] PaintBerries(int k)
    {
        if (k >= BerryTiles.Skins)
        {
            var skins = new BerrySheet(16000);
            skins.Skins();
            return skins.Pixels;
        }
        bool small = k >= BerryTiles.Sheets;
        var (index, drawing, coat) = small ? (k - BerryTiles.Sheets, 4, BushCoat.Leaves) : BerryTiles.Read(k);
        var kind = BerryBushes.Kinds[index];
        var sheet = new BerrySheet(15100 + index * 97 + drawing * 13); // jedes Kleid derselben Zeichnung würfelt gleich: dieselben Zweige, dieselben Blätter
        const int half = TileSize / 2;
        if (small)
        {
            sheet.Bush(kind, new(0, 0, TileSize, BerryTiles.YoungRows), BushForm.Young, coat);
            for (int i = 0; i < 2; i++) sheet.Bush(kind, new(i * half, BerryTiles.YoungRows, half, TileSize - BerryTiles.YoungRows), BushForm.Cutting, coat);
        }
        else if (kind.Size == BushSize.Low || drawing == 2)
            for (int i = 0; i < 2; i++) sheet.Bush(kind, new(0, i * half, TileSize, half), BushForm.Spray, coat);
        else sheet.Bush(kind, new(0, 0, TileSize, TileSize), drawing == 3 ? BushForm.Bough : BushForm.Upright, coat);
        sheet.FillGaps();
        return sheet.Pixels;
    }

    /// <summary>Was auf ein Feld gemalt wird: ein aufrechter Busch, ein niedriger Zweig, eine überhängende Ranke, ein Jungstrauch oder ein Steckling.</summary>
    private enum BushForm { Upright, Spray, Bough, Young, Cutting }

    /// <summary>Feld einer Kachel, in dem gerade gemalt wird.</summary>
    private readonly record struct Plot(int X, int Y, int W, int H);

    /// <summary>
    /// Blattformen als Stempel, einmal nach rechts und einmal schräg nach oben zeigend; die übrigen sechs Richtungen sind gedreht. Der Fuß des Blatts sitzt links in der Mitte
    /// beziehungsweise unten links.
    /// </summary>
    private static readonly Dictionary<BerryLeaf, (string[] Right, string[] Slant)> LeafStamps = new()
    {
        [BerryLeaf.Oval] = (["##.", "###"], [".##", "##.", "#.."]),
        [BerryLeaf.Tiny] = (["##"], [".#", "##"]),
        [BerryLeaf.Palm] = (["..#..", ".###.", "#####", ".##.."], ["..##", ".###", "###.", "##.."]),
        [BerryLeaf.Maple] = ([".#.#.", "#####", "####.", ".#.#."], ["..#.#", ".####", "####.", "####.", "#..#."]),
        [BerryLeaf.Lance] = (["..###.", "######", ".###.."], ["...##", "..###", ".###.", "###..", "#...."]),
        [BerryLeaf.Clover] = ([".##..", ".###.", "#.###", ".###.", ".##.."], [".##..", ".####", "..###", ".#.##", "#...."]),
        [BerryLeaf.Round] = ([".###.", "####.", "#####", "####.", ".##.."], ["..##.", ".####", "#####", "####.", "#.#.."]),
    };

    /// <summary>
    /// Wuchs einer Zeichnung: Zahl der Triebe, wie breit sie aus dem Boden kommen (Bildpunkte), wie weit sie sich fächern und wie stark sie sich neigen (Bogenmaß), ihre Länge,
    /// alle wie viele Bildpunkte ein Seitenzweig abgeht und wie lang er ist, ab welchem Anteil des Triebs Laub sitzt und wie viele dunkle Blätter dahinter liegen.
    /// </summary>
    private sealed record BushHabit(int Shoots, double Foot, double Fan, double Bend, double Length, double Every, double Side, double Bare, double Behind);

    private static BushHabit HabitOf(BerryKind kind, BushForm form)
    {
        var fruit = BerryLook.Of(kind).Fruit;
        var habit = kind.Size switch
        {
            BushSize.Low => fruit switch
            {
                BerryFruit.Pair => new BushHabit(6, 8, 1.2, 0.2, 17, 3.2, 3.4, 0.1, 0.45),
                BerryFruit.Cone => new BushHabit(6, 2, 1.0, 0.15, 13, 20, 0, 0.9, 0.3),
                _ => new BushHabit(6, 4, 0.95, 0.1, 12.5, 20, 0, 0.9, 0.5),
            },
            BushSize.Medium => fruit == BerryFruit.Knobbed ? new BushHabit(6, 5, 0.55, 0.35, 29, 4.6, 6, 0.2, 0.4)
                : fruit == BerryFruit.Balls ? new BushHabit(8, 5, 0.85, 0.2, 27, 3.2, 5.5, 0.14, 0.5)
                : new BushHabit(7, 5, 0.8, 0.2, 27, 4.8, 6, 0.18, 0.4),
            _ => fruit == BerryFruit.Whorl ? new BushHabit(6, 5, 0.75, 0.5, 29, 5, 4, 0.16, 0.35) : new BushHabit(6, 5, 0.8, 0.5, 29, 4.6, 6.5, 0.18, 0.4),
        };
        return form switch
        {
            BushForm.Spray when kind.Size != BushSize.Low => habit with { Shoots = 6, Foot = 9, Fan = 1.2, Length = 16, Bare = 0.05, Side = habit.Side * 0.7 },
            BushForm.Young => habit with { Shoots = System.Math.Max(4, habit.Shoots - 2), Foot = 3, Length = habit.Length * (kind.Size == BushSize.Low ? 0.72 : 0.62), Side = habit.Side * 0.7, Behind = habit.Behind * 0.6 },
            BushForm.Cutting => habit with { Shoots = kind.Size == BushSize.Low ? 3 : 1, Foot = 0.5, Fan = kind.Size == BushSize.Low ? 0.7 : 0.1, Length = 9.5, Every = 3, Side = 2.4, Bare = 0.35, Behind = 0.2 },
            _ => habit,
        };
    }

    /// <summary>Ein Blatt Papier von 32 × 32 Punkten für Zweige und Früchte.</summary>
    private sealed class BerrySheet(int seed)
    {
        public Texel[] Pixels { get; } = new Texel[TileSize * TileSize];
        private int _rolls;
        private Plot _plot = new(0, 0, TileSize, TileSize);

        private double Roll() => Hashing.Unit(seed, _rolls++, 0, 0);
        private double Grain(int x, int y, int k) => Hashing.Unit(seed, x, y, k) - 0.5;

        /// <summary>Ein Bildpunkt, gezählt von der Ecke des Felds. Der Rand des Felds bleibt frei, sonst endete Laub dort in einer geraden Kante; unten darf es stehen.</summary>
        private void Dot(int x, int y, Tone c, double light)
        {
            if (x < 1 || y < 1 || x >= _plot.W - 1 || y >= _plot.H) return;
            double k = System.Math.Max(0.2, 1 + light / 100);
            Pixels[(_plot.Y + y) * TileSize + _plot.X + x] = Rgb(c.R * k, c.G * k, c.B * k);
        }

        /// <summary>Eine Stelle am Zweig, an der ein Blatt oder eine Frucht sitzen kann: wo, wohin der Zweig zeigt, auf welcher Seite, und ob es seine Spitze ist.</summary>
        private readonly record struct Bud(double X, double Y, double Angle, int Side, bool Tip);

        /// <summary>
        /// Malt eine Zeichnung: Triebe wachsen vom unteren Rand, verzweigen sich und tragen Blätter. Dunkle Blätter liegen hinten, dann kommen die Zweige, dann helle Blätter,
        /// zuletzt Blüten oder Früchte. Alles würfelt vor den Früchten gleich, darum passen die Kleider einer Zeichnung genau aufeinander.
        /// </summary>
        public void Bush(BerryKind kind, Plot plot, BushForm form, BushCoat coat)
        {
            _plot = plot;
            _rolls = plot.Y * TileSize * 64 + plot.X * 64; // das zweite Feld einer Kachel würfelt gleich, auch wenn im ersten Früchte dazugekommen sind
            var look = BerryLook.Of(kind);
            var habit = HabitOf(kind, form);
            var buds = new List<Bud>();
            var wood = new List<(int X, int Y, double Light)>();
            bool herb = look.Leaf is BerryLeaf.Clover or BerryLeaf.Round; // Stauden: Blattstiele statt Zweige

            // Umriss: ein runder Busch, dessen Rand je Richtung etwas weiter oder enger ist; hinaus wächst kein Zweig. Neben ihm bleibt Platz für ein Blatt, sonst schnitte der Rand
            // des Felds die Blätter in einer geraden Kante ab
            double low = plot.H * 0.55, spare = form is not (BushForm.Upright or BushForm.Spray) ? 3 : look.Leaf == BerryLeaf.Maple ? 6 : 4.5;
            bool Inside(double x, double y)
            {
                if (x < 2 || x > plot.W - 3 || y < 2) return false;
                double dx = (x - plot.W / 2.0) / (plot.W / 2.0 - spare), dy = y < low ? (y - low) / (low - spare / 2) : (y - low) / (plot.H - low) * 0.6;
                int sector = (int)System.Math.Floor(System.Math.Atan2(dy, dx) * 4.5);
                return dx * dx + dy * dy < 0.56 + 0.52 * Hashing.Unit(seed, sector, plot.Y, 7);
            }

            // Zweig aus einzelnen Punkten; er merkt sich, wo Blätter sitzen
            (double X, double Y, double Angle) Grow(double x, double y, double angle, double bend, double length, double bare, double every, double light, Action<double, double, double, int>? fork)
            {
                double next = length * bare + Roll() * every;
                int side = Roll() < 0.5 ? 1 : -1;
                for (double t = 0; t < length; t++)
                {
                    if (form is BushForm.Bough or BushForm.Cutting ? x < 1.5 || x > plot.W - 2.5 || y < 1.5 : !Inside(x, y)) break;
                    wood.Add(((int)x, (int)y, light + (t < 3 ? -14 : 0)));
                    if (t >= next)
                    {
                        if (fork is null) buds.Add(new(x, y, angle, side, false));
                        else fork(x, y, angle, side);
                        (side, next) = (-side, next + every * (0.75 + 0.5 * Roll()));
                    }
                    angle += bend * angle / length + (Roll() - 0.5) * 0.12;
                    x += System.Math.Sin(angle);
                    y -= System.Math.Cos(angle);
                }
                buds.Add(new(x, y, angle, side, true));
                return (x, y, angle);
            }

            void Fork(double x, double y, double angle, int side)
            {
                buds.Add(new(x, y, angle, -side, false));
                Grow(x, y, angle + side * (0.6 + 0.5 * Roll()), 0.1, habit.Side * (0.7 + 0.6 * Roll()), 0.35, 2.8, -8, null);
            }

            if (form == BushForm.Bough) // eine Ranke vom inneren Rand, die ansteigt und nach außen überhängt, und eine kürzere darunter
                for (int i = 0; i < 2; i++)
                {
                    double x = 1.6 + i * 2, y = 31 - i * 3, turn = i == 0 ? 0.12 : 0.75, bend = i == 0 ? 2.5 : 1.7, angle = turn, length = i == 0 ? 46 : 28, next = 5;
                    int side = 1;
                    for (double t = 0; t < length && x < plot.W - 2.5 && y < plot.H - 1.5 && y > 1.5; t++)
                    {
                        wood.Add(((int)x, (int)y, 0));
                        if (t >= next)
                        {
                            Fork(x, y, angle, side);
                            (side, next) = (-side, next + habit.Every * (0.7 + 0.5 * Roll()));
                        }
                        angle = turn + bend * System.Math.Pow(t / length, 1.7) + (Roll() - 0.5) * 0.2; // erst steil, zum Ende hin immer flacher und dann hinab
                        x += System.Math.Sin(angle);
                        y -= System.Math.Cos(angle);
                    }
                    buds.Add(new(x, y, angle, side, true));
                }
            else
                for (int i = 0; i < habit.Shoots; i++)
                {
                    double t = habit.Shoots == 1 ? 0 : (i + 0.5 + (Roll() - 0.5) * 0.6) / habit.Shoots * 2 - 1;
                    double length = habit.Length * (1 - 0.16 * t * t) * (0.86 + 0.24 * Roll());
                    Grow(plot.W / 2.0 + t * habit.Foot, plot.H - 1, t * habit.Fan, habit.Bend, length, habit.Bare, habit.Every, 4, herb ? null : Fork);
                }

            double Height(double y) => ((plot.H - 1) * 0.5 - y) / plot.H * 30; // oben heller, unten dunkler
            void Wood()
            {
                foreach (var (x, y, light) in wood) Dot(x, y, look.Twig, light + Grain(x, y, 3) * 26);
            }

            if (coat == BushCoat.Bare)
            {
                Wood();
                if (herb || kind.Size == BushSize.Low) // Stauden und Zwergsträucher behalten welkes Laub
                    foreach (var b in buds)
                        if (herb ? b.Tip || Roll() < 0.4 : Roll() < 0.22) Leaf(look.Leaf, b.X, b.Y, b.Angle + b.Side * 0.8, Withered[(int)(Roll() * Withered.Length)], -14 + Height(b.Y) + (Roll() - 0.5) * 20);
                return;
            }

            // hinten im Schatten
            var back = buds.Where(b => !b.Tip).ToArray();
            foreach (var b in back)
                if (Roll() < habit.Behind) Leaf(look.Leaf, b.X + (Roll() - 0.5) * 5, b.Y + (Roll() - 0.5) * 5, Roll() * System.Math.Tau, look.Green, -46 + Height(b.Y) * 0.5 + (Roll() - 0.5) * 14);
            Wood();
            // vorn im Licht, die unteren zuerst
            foreach (var b in buds.OrderByDescending(b => b.Y))
            {
                double angle = b.Angle + (b.Tip ? 0 : b.Side * (0.7 + 0.5 * Roll())), light = Height(b.Y) + (Roll() - 0.5) * 12 + (Roll() is var r && r < 0.3 ? 17 : r < 0.62 ? 0 : -21);
                double warm = (Roll() - 0.5) * 0.24;
                if (!b.Tip && Roll() < 0.2) continue; // hier und da eine Lücke
                Leaf(look.Leaf, b.X, b.Y, angle, (look.Green.R * (1 + warm), look.Green.G, look.Green.B * (1 - warm)), light);
            }
            if (coat == BushCoat.Leaves) return;
            Bear(look, buds, form, coat);
        }

        private static readonly Tone[] Withered = [(134, 82, 50), (150, 96, 56), (112, 62, 46)];

        /// <summary>Stempelt ein Blatt mit dem Fuß bei (x, y) in die Richtung <paramref name="angle"/> (0 nach oben, im Uhrzeigersinn): oben fällt Licht darauf, unten ist es dunkel.</summary>
        private void Leaf(BerryLeaf leaf, double x, double y, double angle, Tone c, double light)
        {
            int way = (int)System.Math.Round(angle / (System.Math.PI / 4)) & 7; // 0 oben, 1 oben rechts, 2 rechts …
            var (right, slant) = LeafStamps[leaf];
            var stamp = (way & 1) == 1 ? slant : right;
            int turns = ((way & 1) == 1 ? way - 1 : way - 2) / 2 & 3, h = stamp.Length, w = stamp[0].Length;
            int fx = 0, fy = (way & 1) == 1 ? h - 1 : h / 2;
            var dots = new List<(int X, int Y)>();
            for (int r = 0; r < h; r++)
                for (int q = 0; q < w; q++)
                    if (stamp[r][q] == '#')
                    {
                        var (dx, dy) = (q - fx, r - fy);
                        for (int t = 0; t < turns; t++) (dx, dy) = (-dy, dx);
                        dots.Add((dx, dy));
                    }
            int top = dots.Min(d => d.Y), rows = System.Math.Max(1, dots.Max(d => d.Y) - top);
            foreach (var (dx, dy) in dots)
                Dot((int)x + dx, (int)y + dy, c, light + 11 - 24.0 * (dy - top) / rows + Grain((int)x + dx, (int)y + dy, 5) * 8);
        }

        /// <summary>So viele Blüten oder Früchte trägt eine aufrechte Zeichnung; niedrige Zweige tragen die Hälfte.</summary>
        private const int Bears = 17;

        /// <summary>Verteilt Blüten oder Früchte über die Zeichnung: jede sitzt an einem Zweig oder Blatt, außen und oben mehr als innen, mit Abstand zueinander.</summary>
        private void Bear(BerryLook look, List<Bud> buds, BushForm form, BushCoat coat)
        {
            var set = new List<(double X, double Y)>();
            var (stamps, tone, spread) = FruitStamps(look, coat);
            int most = form is BushForm.Upright or BushForm.Bough ? Bears : Bears / 2;
            if (look.Fruit == BerryFruit.Whorl) most = most * 2 / 3;
            if (look.Fruit is BerryFruit.Crown or BerryFruit.Cone) most = look.Fruit == BerryFruit.Crown ? 7 : 5;
            double Worth(Bud b) => Roll() * 0.7 + (b.Tip ? 0.12 : 0) + System.Math.Min(1, System.Math.Abs(b.X - _plot.W / 2.0) / (_plot.W / 2.0)) * 0.3 + (1 - b.Y / _plot.H) * 0.15;
            foreach (var (b, _) in buds.Select(b => (b, Worth: Worth(b))).OrderByDescending(b => b.Worth))
            {
                if (set.Count >= most) break;
                var stamp = stamps[(int)(Roll() * stamps.Length)];
                int h = stamp.Length, w = stamp[0].Length, x = (int)b.X - w / 2, y = (int)b.Y - (look.Fruit == BerryFruit.Crown ? h - 1 : 0);
                if (x < 1 || y < 1 || x + w > _plot.W - 1 || y + h > _plot.H - 1) continue;
                if (set.Any(o => System.Math.Abs(o.X - x) < spread && System.Math.Abs(o.Y - y) < spread)) continue;
                set.Add((x, y));
                for (int r = 0; r < h; r++)
                    for (int q = 0; q < w; q++)
                    {
                        char sign = stamp[r][q];
                        if (sign == '.') continue;
                        var (c, light) = sign switch
                        {
                            '*' => (coat == BushCoat.Ripe && look.Shine is { } shine ? shine : (tone.R * 0.7 + 74, tone.G * 0.7 + 74, tone.B * 0.7 + 74), 0.0),
                            '+' => (tone, 18),
                            '-' => (tone, -30),
                            's' => (Stalk, 0),
                            't' => (look.Twig, 0),
                            'k' => (coat == BushCoat.Blossom ? look.Heart : (232, 180, 96), 0),
                            'q' => (tone, -14),
                            _ => (tone, 0),
                        };
                        Dot(x + q, y + r, c, light);
                    }
            }
        }

        private static readonly Tone Stalk = (96, 122, 56);

        /// <summary>
        /// Stempel der Blüten und Früchte: * Glanz, + hell, o Farbe, - Schatten, k Kern oder Blütenmitte, q Blütenblatt im Schatten, s Stiel, t Zweig. Eine einzelne Beere misst
        /// zwei mal zwei Bildpunkte, Him-, Brom- und Moltebeeren etwas mehr.
        /// </summary>
        private static (string[][] Stamps, Tone Tone, int Spread) FruitStamps(BerryLook look, BushCoat coat) => coat == BushCoat.Blossom
            ? look.Fruit switch
            {
                BerryFruit.Balls or BerryFruit.Pair => ([["pp", "pq"], ["pp", "qk"]], look.Petal, 3),
                BerryFruit.String => ([["s.", "pk", "qp", "p."], [".s", "pp", "kq", ".p"]], look.Petal, 4),
                BerryFruit.Whorl => ([["pp.pp", "kptpk", ".q.q."], ["pk.p.", "pptpp", ".q.kp"]], look.Petal, 5),
                BerryFruit.Crown => ([[".p.", "pkp", ".q.", ".s."], ["pp.", "pkp", ".pq", ".s."]], look.Petal, 4),
                _ => ([[".p.", "pkp", ".q."], ["pp.", "pkp", ".pq"]], look.Petal, 4),
            }
            : (look.Fruit switch
            {
                BerryFruit.Balls => [["*o", "o-"], ["o*", "-o"], ["*o.", "o-*", ".o-"]],
                BerryFruit.Pair => [["*o", "o-"], ["+o", "o-"]],
                BerryFruit.Cone => [["sss", "+oo", "oko", ".-."], ["ss.", "+oo", "ok-", ".-."]],
                BerryFruit.Crown => [[".+.", "*oo", "oo-", ".s.", ".s."], ["+o.", "*oo", "oo-", ".s.", ".s."]],
                BerryFruit.Knobbed => [["*oo", "oo-", ".-."], ["+oo", "o*-", ".o-"], ["*o", "oo", "o-"]],
                BerryFruit.String => [[".s", "*o", "o-*", ".oo", "*-.", ".o."], ["s.", "*o.", "o*o", ".o-", ".*o", ".-."]],
                _ => [["*o.*o", "o-to-", ".*oo.", ".o-o."], [".*o..", "*ot*o", "o-*o-", "..o-."]],
            }, coat == BushCoat.Unripe ? look.Unripe : look.Ripe, look.Fruit switch { BerryFruit.Balls => 3, BerryFruit.Pair => 4, BerryFruit.Whorl => 5, _ => 4 });

        /// <summary>
        /// Zum Schluss bekommen durchsichtige Bildpunkte die mittlere Farbe der Kachel. Sonst mischen die kleineren Bildstufen Schwarz hinein, und Flächen, die man fast von
        /// der Kante sieht, werden zu dunklen Strichen.
        /// </summary>
        public void FillGaps()
        {
            double r = 0, g = 0, b = 0, n = 0;
            foreach (var p in Pixels) if (p.A > 127) { r += p.R; g += p.G; b += p.B; n++; }
            if (n == 0) return;
            Texel mean = ((byte)(r / n), (byte)(g / n), (byte)(b / n), (byte)0);
            for (int i = 0; i < Pixels.Length; i++) if (Pixels[i].A <= 127) Pixels[i] = mean;
        }

        /// <summary>Farbfelder für die Beeren und Stecklinge als Gegenstand (<see cref="BerryTiles.SkinLeaf"/>).</summary>
        public void Skins()
        {
            for (int k = 0; k < 16; k++)
            {
                Tone c = k < 10 ? BerryLook.All[k].Ripe : k switch { BerryTiles.SkinLeaf => (92, 138, 58), BerryTiles.SkinDark => (70, 108, 46), BerryTiles.SkinTwig => (116, 92, 66), BerryTiles.SkinFig => (198, 62, 78), _ => (206, 190, 144) };
                for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++)
                    Fill(k % 4 * 8 + x, k / 4 * 8 + y, c, (k < 10 ? 10 - (x + y) * 1.6 : 4) + Grain(k * 8 + x, y, 9) * (k < 10 ? 12 : 22) + (k == BerryTiles.SkinTwig && x % 3 == 1 ? -14 : 0));
            }
        }

        private void Fill(int x, int y, Tone c, double light)
        {
            double k = 1 + light / 100;
            Pixels[y * TileSize + x] = Rgb(c.R * k, c.G * k, c.B * k);
        }
    }
}
