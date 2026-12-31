using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Wo Bäume stehen und wie groß sie werden. Jede Stelle hat eine Wärme (0 bis 1): tief im Wald warm, am Rand und auf Lichtungen kühl, auf
/// Fels, im Wasser und an Höhleneingängen kalt. Ein Wurf je Säule macht aus gut jeder dritten einen Anwärter und ordnet sie zugleich: die
/// niedrigsten Würfe sind Riesen, dann kommen Sonnenlücken, gewöhnliche Bäume, zuletzt der Jungwuchs dazwischen. In dieser Reihenfolge wachsen
/// sie; ein Anwärter geht ein, wenn ein früherer Baum oder eine Lücke ihm zu nahe ist. Ein Raster gibt es nicht. Gerechnet wird rückwärts:
/// ob ein Baum steht, hängt nur an den früheren Anwärtern in seiner Nähe, deshalb kommt in jeder Reihenfolge der Chunks dasselbe heraus.
/// Alle Schwellen und Mengen sind vorläufige Werte von Claude, nach Karten und Ansichten eingestellt.
/// </summary>
public sealed partial class TerrainGenerator
{
    // ---------------- Waldrauschen und Lichtungen ----------------

    /// <summary>Unter diesem Waldrauschen steht kein Wald mehr, nur noch einzelne Bäume; ab dem zweiten ist er dicht, ab dem dritten Kern.</summary>
    public const double WoodsFrom = -0.25, WoodsFull = 0.22, WoodsCore = 0.5;

    /// <summary>
    /// Lichtungen: Kantenlänge der Felder, von denen jedes höchstens eine trägt, Anteil der Felder mit einer, Halbmesser von bis, Breite des
    /// ausgefransten Rands, Waldrauschen, ab dem die Mitte tief genug im Wald liegt, und das Waldrauschen auf der Lichtung (Wiese).
    /// </summary>
    public const int ClearingCell = 72;
    public const double ClearingShare = 0.45, ClearingMin = 6, ClearingMax = 12, ClearingRim = 5, ClearingWood = 0.28, ClearingNoise = -0.32;

    /// <summary>Waldrauschen ohne Lichtungen und ohne Klimazone.</summary>
    private double BaseWood(int x, int z) =>
        _forest.Noise(x / 260.0, z / 260.0) * 0.85 + _forest.Noise(x / 70.0, 55.5, z / 70.0) * 0.3
        + ForestBias + System.Math.Clamp(BaseMoisture(x, z), -1, 1) * ForestMoisture + Options.Forestation * 0.6;

    /// <summary>Waldrauschen mit Lichtungen, ohne Klimazone.</summary>
    private double Woodland(int x, int z)
    {
        double wood = BaseWood(x, z);
        if (wood <= ClearingNoise) return wood;
        double open = ClearingAt(x, z);
        return open <= 0 ? wood : wood + (ClearingNoise - wood) * open;
    }

    /// <summary>
    /// Wie sehr hier Lichtung ist: 1 auf der offenen Fläche, 0 im Wald. Eine Lichtung bleibt samt Rand in ihrem Feld, darum genügt der Blick in
    /// das eigene; ohne tiefen Wald ringsum gibt es keine.
    /// </summary>
    public double ClearingAt(int x, int z)
    {
        int cx = FloorDiv(x, ClearingCell), cz = FloorDiv(z, ClearingCell);
        if (Hashing.Unit(Seed + 8101, cx, 0, cz) >= ClearingShare) return 0;
        const double edge = ClearingMax + ClearingRim + ClearingFray;
        double mx = cx * ClearingCell + edge + Hashing.Unit(Seed + 8101, cx, 1, cz) * (ClearingCell - 2 * edge);
        double mz = cz * ClearingCell + edge + Hashing.Unit(Seed + 8101, cx, 2, cz) * (ClearingCell - 2 * edge);
        double dx = x - mx, dz = z - mz, far = dx * dx + dz * dz;
        if (far >= edge * edge) return 0;
        double radius = ClearingMin + Hashing.Unit(Seed + 8101, cx, 3, cz) * (ClearingMax - ClearingMin);
        // langgezogen statt kreisrund, mit Buchten
        double fray = Slanted(_detail, x, z, 11, 181.3) * 6 + Slanted(_detail, x, z, 4, 182.9) * 1.6;
        double shore = System.Math.Sqrt(far) - radius + System.Math.Clamp(fray, -ClearingFray, ClearingFray);
        if (shore >= ClearingRim || BaseWood((int)mx, (int)mz) < ClearingWood) return 0;
        return 1 - SmoothStep(0, ClearingRim, shore);
    }

    /// <summary>So weit weicht der Rand einer Lichtung höchstens vom Kreis ab.</summary>
    private const double ClearingFray = 4;

    // ---------------- Wärme ----------------

    /// <summary>
    /// Anwärter je Säule: Riesen, Sonnenlücken, gewöhnliche Bäume, Jungwuchs. Nur ein kleiner Teil davon findet im dichten Wald Platz; noch
    /// mehr machen ihn kaum dichter und kosten Zeit.
    /// </summary>
    public const double GiantSites = 0.001, GapSites = 0.03, TreeSites = 0.2, YoungSites = 0.15, AllSites = YoungFrom + YoungSites;

    /// <summary>Ab diesem Wurf ist ein Anwärter Jungwuchs.</summary>
    private const double YoungFrom = GiantSites + GapSites + TreeSites;

    /// <summary>So viel Wärme nehmen lichte Stellen im Wald höchstens weg (Flecken von etwa 20 Blöcken).</summary>
    public const double LightSpots = 0.25;

    /// <summary>Bäume je Säule in der Steppe unter dichtem Waldrauschen.</summary>
    public const double SteppeTrees = 0.004;

    /// <summary>Wärme für einzelne große Bäume auf der Wiese (etwa einer auf 100 × 100 Blöcken) und für Jungwuchs auf Lichtungen (keiner bis zwei).</summary>
    public const double LoneTrees = 0.32, ClearingTrees = 0.13;

    /// <summary>Wärme, die in lichtem Bestand diese Zahl von Bäumen je Säule ergibt (im dichten Wald nehmen sie einander den Platz).</summary>
    private static double WarmthFor(double treesPerColumn) => System.Math.Sqrt(treesPerColumn / (AllSites - GapSites));

    /// <summary>
    /// Wärme einer Stelle, 0 (kein Baum) bis 1 (dichter Wald): Waldrauschen, lichtere Flecken, Klimazone und Boden. Fällt sie auf
    /// <paramref name="least"/> oder darunter, ist das Ergebnis 0 und der Rest bleibt ungerechnet.
    /// </summary>
    public double WarmthAt(int x, int z, double least = 0)
    {
        double wood = Woodland(x, z);
        return WarmthAt(x, z, wood, GroundAt(x, z), Wooded(x, z, wood), least, out _, out _);
    }

    /// <summary>Wärme des Waldes allein, ohne Klimazone und Boden.</summary>
    private double Wooded(int x, int z, double wood)
    {
        if (wood <= WoodsFrom) return SinkWoods * SinkShade(x, z); // am Grund der Einsturztrichter stehen auch im offenen Land Bäume
        double light = SmoothStep(0.05, 0.4, Slanted(_forest, x, z, 24, 183.7));
        return (0.08 + 0.92 * SmoothStep(WoodsFrom, WoodsFull, wood)) * (1 - LightSpots * light);
    }

    private double WarmthAt(int x, int z, double wood, in Ground g, double warmth, double least, out double share, out double line)
    {
        (share, line) = (1, double.MaxValue);
        if (g.Height < Sea + 3 || g.Flooded) warmth = SwampTrees(x, z, g); // am Wasser wachsen nur im Sumpf Bäume
        if (warmth <= least) return 0;
        share = TreeShare(x, z, g.Height, out line);
        warmth *= share;
        if (warmth <= least || IsBareRock(x, z, g.Height, DropAt(x, z, g.Height)) || IsCaveMouth(x, z) || NearHotSpring(x, z)) return 0; // Teil 16: nicht auf offenem Fels
        return _structures.PlansNear(x, z, PlotClear).Count > 0 || TradeCampNear(x, z, PlotClear) is not null || OverhangNear(x, z, PlotClear) ? 0 : warmth;
    }

    /// <summary>Anteil der Bäume, den Klimazone und Steppe hier übrig lassen. Er bestimmt auch den Wuchs: Wer ihn braucht, fragt hier.</summary>
    /// <param name="line">Baumgrenze.</param>
    private double TreeShare(int x, int z, int h, out double line)
    {
        double share = ClimateTrees(x, z, h, out line);
        return IsSteppe(x, z) ? System.Math.Min(share, WarmthFor(SteppeTrees)) : share;
    }

    /// <summary>So viele Blöcke um den Grundriss eines Bauwerks wächst kein Baum.</summary>
    private const int PlotClear = 2;

    // ---------------- Größe ----------------

    /// <summary>Bis zu diesem Abstand vom Wasser bleiben Bäume kleiner, und so viele Blöcke unter der Baumgrenze beginnen sie sich zu ducken.</summary>
    public const int ShoreTrees = 12, TreeLineTrees = 45;

    /// <summary>Ab diesem Wuchs ist ein Baum ein Riese; darunter bleibt jeder gewöhnliche Baum.</summary>
    public const double GiantSize = 0.86;

    /// <summary>
    /// Wuchs eines Anwärters (0 junger Baum, 0,5 gewöhnlich, 1 Riese): tief im Wald groß, am Rand klein; am Ufer, unter der Baumgrenze und am
    /// Rand der Klimazonen geduckt. Einzelne Bäume auf der Wiese werden groß, aber keine Riesen.
    /// </summary>
    private float SizeAt(int x, int z, double roll, double wood, in Ground g, double share, double line)
    {
        double u = Hashing.Unit(Seed + 8102, x, 0, z), deep = SmoothStep(-0.1, WoodsCore, wood);
        if (InSwamp(x, z, g.Height)) return (float)(roll >= YoungFrom ? 0.12 + 0.2 * u : 0.3 + 0.36 * u); // sie sind das Wasser gewohnt
        double room = (0.35 + 0.65 * AwayFromWater(x, z, g)) * (0.3 + 0.7 * SmoothStep(0, TreeLineTrees, line - g.Height)) * (0.7 + 0.3 * share);
        double size = roll >= YoungFrom ? (0.32 * u * u + 0.14 * deep) * room
            : roll < GiantSites && room > 0.95 ? wood <= WoodsFrom ? 0.6 + 0.24 * u : GiantSize + 0.02 + (1 - GiantSize - 0.02) * u
            : (0.3 + 0.44 * deep + 0.22 * (u - 0.5)) * room;
        return (float)System.Math.Clamp(size, 0, 1);
    }

    /// <summary>0 am Wasser bis 1 ab <see cref="ShoreTrees"/> Blöcken Abstand (Meer, Fluss, See).</summary>
    private double AwayFromWater(int x, int z, in Ground g)
    {
        double away = ShoreTrees;
        if (LakeAt(x, z) is { } lake) away = System.Math.Clamp(Outside(lake, x, z) + Pushed(lake, x, z), 0, ShoreTrees);
        if (g.Height <= Sea + ShoreRise)
            foreach (int r in (ReadOnlySpan<int>)[5, ShoreTrees])
            {
                if (r - 3 >= away) break;
                int d = r * 7 / 10;
                if (WaterBeside(x, z, r) || GroundAt(x + d, z + d).Flooded || GroundAt(x - d, z + d).Flooded || GroundAt(x + d, z - d).Flooded || GroundAt(x - d, z - d).Flooded)
                    away = r - 3;
            }
        return System.Math.Clamp(RiverAt(x, z).Edge, 0, away) / ShoreTrees; // auch schmale Bäche, in jeder Höhe
    }

    /// <summary>Höher über dem Meer liegt kein Ufer von Meer oder breitem Fluss mehr in der Nähe (Bäche schon).</summary>
    private const int ShoreRise = 9;

    // ---------------- Baumarten ----------------

    /// <summary>
    /// Haine: mittlerer Abstand ihrer Mitten und wie weit ihre Grenzen verbogen sind; Anteil der zweiten Art unter großen Bäumen und im
    /// Jungwuchs; so weit streuen Jahresmittel (°C) und Regen (0 bis 255) je Baum, damit sich die Arten an Klimagrenzen mischen.
    /// </summary>
    public const int GroveSize = 44;
    public const double GroveWarp = 16, GroveSecond = 0.1, GroveUnder = 0.6, KindTemperature = 1.2, KindRain = 30;

    /// <summary>Haupt- und Nebenart des Hains als Zufallszahlen für <see cref="Trees.KindFor"/>: verschobene Punkte, deren Zellen verbogene Grenzen haben.</summary>
    private (double Main, double Second) GroveAt(int x, int z)
    {
        double px = x + GroveWarp * _detail.Noise(x / 31.0 + 51, 184.3, z / 31.0) + 5 * _detail.Noise(x / 9.0, 185.1, z / 9.0);
        double pz = z + GroveWarp * _detail.Noise(x / 31.0 - 91, 186.7, z / 31.0) + 5 * _detail.Noise(x / 9.0, 187.9, z / 9.0);
        int cx = (int)System.Math.Floor(px / GroveSize), cz = (int)System.Math.Floor(pz / GroveSize), bx = 0, bz = 0;
        double best = double.MaxValue;
        for (int j = cz - 1; j <= cz + 1; j++)
        for (int i = cx - 1; i <= cx + 1; i++)
        {
            double dx = (i + Hashing.Unit(Seed + 643, i, 0, j)) * GroveSize - px, dz = (j + Hashing.Unit(Seed + 643, i, 1, j)) * GroveSize - pz, d = dx * dx + dz * dz;
            if (d < best) (best, bx, bz) = (d, i, j);
        }
        double main = Hashing.Unit(Seed + 643, bx, 2, bz), second = main + 0.25 + 0.5 * Hashing.Unit(Seed + 643, bx, 3, bz);
        return (main, second - System.Math.Floor(second));
    }

    /// <summary>
    /// Baumart an einer Stelle nach dem Klima (Vintage-Treue 6, Teil 4; seit Vintage-Treue 8 mit dem Regen). Ein Hain hat eine Hauptart und
    /// eine Nebenart, die vor allem im Jungwuchs steht. Fragt man, wo kein Baum stehen kann, kommt die Hauptart heraus (liegende Stämme).
    /// </summary>
    public TreeKind TreeKindAt(int x, int z) => TreeKindAt(x, z, SurfaceHeight(x, z));

    /// <summary>Wie <see cref="TreeKindAt(int, int)"/> mit bekannter Höhe des Bodens.</summary>
    public TreeKind TreeKindAt(int x, int z, int h)
    {
        if (MeanTemperature is null) return TreeKind.Oak;
        if (InSwamp(x, z, h)) return SwampKind(MeanTemperature(x, z) + (Hashing.Unit(Seed + 641, x, 1, z) - 0.5) * KindTemperature * 3, h < Sea, Hashing.Unit(Seed + 641, x, 0, z));
        double roll = TreeRoll(x, z), share = roll >= AllSites ? 0 : roll >= YoungFrom ? GroveUnder : GroveSecond;
        var (main, second) = GroveAt(x, z);
        var (mean, rain) = TreeClimate(x, z, h, main);
        mean += (Hashing.Unit(Seed + 641, x, 1, z) - 0.5) * KindTemperature;
        rain += (Hashing.Unit(Seed + 641, x, 2, z) - 0.5) * KindRain;
        return Trees.KindFor(mean, System.Math.Clamp(rain, 0, 255), Hashing.Unit(Seed + 641, x, 0, z) < share ? second : main);
    }

    /// <summary>Der Baum an einer Stelle, an der einer steht (<see cref="HasTree"/>): Art, Wuchs und Würfel.</summary>
    public TreePlan TreePlanAt(int x, int z, int h)
    {
        var woods = WoodsAt(x >> 5, z >> 5);
        int i = woods.Find(x & 31, z & 31);
        if (i >= 0 && !IsGap(woods.Roll[i]) && System.Threading.Volatile.Read(ref woods.State[i]) > Barren) return woods.Plan(this, i);
        // Hier wächst nichts, oder der Speicher hat die Stelle vergessen: Es muss derselbe Baum herauskommen wie in Sprouts, sonst hinge seine Form daran, in
        // welcher Reihenfolge die Chunks entstehen
        double share = TreeShare(x, z, h, out double line);
        return PlanFor(x, z, h, TreeRoll(x, z), Woodland(x, z), GroundAt(x, z), share, line);
    }

    private TreePlan PlanFor(int x, int z, int h, double roll, double wood, in Ground g, double share, double line) =>
        new(TreeKindAt(x, z, h), SizeAt(x, z, roll, wood, g, share, line), DiceAt(x, z));

    private ulong DiceAt(int x, int z) => Hashing.Hash(Seed, x, 11, z);

    // ---------------- Platz ----------------

    /// <summary>
    /// Kein Baum braucht weniger Platz: so bleiben zwischen zwei Stämmen immer zwei Blöcke Weg, neben einem Stamm aus 2 × 2 Säulen mit dem
    /// zweiten Wert.
    /// </summary>
    public const double TrunkGap = 3, WideTrunkGap = 4.25;

    /// <summary>
    /// So weit müssen zwei Stämme mit diesem Platzbedarf auseinanderstehen: keiner steht in der Krone des anderen. Die Kronen selbst dürfen
    /// ineinandergreifen, sonst bliebe das Dach offen.
    /// </summary>
    public static double Spacing(double a, double b) => System.Math.Max(a, b);

    /// <summary>Platzbedarf dieses Baums zwischen dem Weg, der neben seinem Stamm bleiben muss, und <see cref="MostRoom"/>.</summary>
    public double RoomFor(TreePlan plan) => System.Math.Clamp(Footprint(plan), Trees.TrunkWidth(plan) > 1 ? WideTrunkGap : TrunkGap, MostRoom);

    /// <summary>Mehr Platz braucht kein Baum; größere Werte aus <see cref="Footprint"/> werden darauf gekürzt.</summary>
    private const double MostRoom = Trees.MaxReach;

    /// <summary>Platzbedarf eines Baums (Halbmesser in Blöcken). Prüfungen setzen hier eigene Werte ein.</summary>
    public Func<TreePlan, double> Footprint { get; init; } = Trees.Footprint;

    /// <summary>
    /// Sonnenlücken im dichten Wald: Stellen, die jede Krone frei lässt, damit Licht auf den Boden fällt. Sie wachsen in der Reihenfolge der
    /// Würfe gleich nach den Riesen mit, wie Bäume ohne Stamm: so weit liegen sie auseinander, so weit bleiben Kronen von ihrer Mitte weg
    /// (zusätzlich zum eigenen Halbmesser; daraus werden Lücken von zwei bis fünf Blöcken), und so viel Wärme braucht der Wald, damit er
    /// welche hat (lichter Wald ist hell genug). So gewollt: unter dem dichten Dach war es zu dunkel. Im Kern bleiben etwa vier Fünftel des
    /// Bodens überdeckt.
    /// </summary>
    public const double GapSpacing = 17, GapMin = 0.5, GapMax = 1.3, GapWarmth = 0.5;

    private static bool IsGap(double roll) => roll is >= GiantSites and < GiantSites + GapSites;

    /// <summary>Der Wurf einer Säule: unter <see cref="AllSites"/> ein Anwärter, und je niedriger, desto früher wächst er.</summary>
    private double TreeRoll(int x, int z) => Hashing.Unit(Seed, x, 7, z);

    // Zustand eines Anwärters: noch nicht gefragt, zu kalt, gekeimt (Plan steht fest), verdrängt, steht; eine Sonnenlücke bleibt offen
    private const byte Unknown = 0, Barren = 1, Sprouted = 2, Crowded = 3, Standing = 4, Open = 5;

    /// <summary>
    /// Alle Anwärter einer Chunk-Säule, Zeile für Zeile. Gerechnet wird erst, wonach jemand fragt. Zwei Threads dürfen zugleich fragen: beide
    /// tragen dasselbe ein, und der Zustand kommt immer zuletzt.
    /// </summary>
    private sealed class Woods
    {
        private readonly int _x0, _z0;
        public readonly ushort[] Rows = new ushort[S + 1]; // erster Anwärter jeder Zeile
        public readonly byte[] X, State;
        public readonly double[] Roll;
        private readonly TreeKind[] _kind;
        private readonly float[] _size;
        public readonly float[] Room;

        public Woods(TerrainGenerator gen, int cx, int cz)
        {
            (_x0, _z0) = (cx * S, cz * S);
            Span<double> rolls = stackalloc double[S * S];
            Span<byte> xs = stackalloc byte[S * S];
            int n = 0;
            for (int z = 0; z < S; z++)
            {
                for (int x = 0; x < S; x++)
                {
                    double roll = gen.TreeRoll(_x0 + x, _z0 + z);
                    if (roll < AllSites) (xs[n], rolls[n++]) = ((byte)x, roll);
                }
                Rows[z + 1] = (ushort)n;
            }
            (X, Roll) = (xs[..n].ToArray(), rolls[..n].ToArray());
            (State, _kind, _size, Room) = (new byte[n], new TreeKind[n], new float[n], new float[n]);
        }

        /// <summary>Nummer des Anwärters in dieser Säule (0 bis 31), oder −1.</summary>
        public int Find(int x, int z)
        {
            for (int i = Rows[z]; i < Rows[z + 1]; i++)
                if (X[i] == x) return i;
            return -1;
        }

        public (int X, int Z) Place(int i)
        {
            int z = 0;
            while (Rows[z + 1] <= i) z++;
            return (_x0 + X[i], _z0 + z);
        }

        public TreePlan Plan(TerrainGenerator gen, int i)
        {
            var (x, z) = Place(i);
            return new TreePlan(_kind[i], _size[i], gen.DiceAt(x, z));
        }

        public void Sprout(int i, TreePlan plan, double room)
        {
            (_kind[i], _size[i], Room[i]) = (plan.Kind, (float)plan.Size, (float)room);
            System.Threading.Volatile.Write(ref State[i], Sprouted);
        }
    }

    private readonly RecentCells<(int, int), Woods> _woods = new();

    private Woods WoodsAt(int cx, int cz) => _woods.TryGet((cx, cz), out var woods) ? woods : _woods.Keep((cx, cz), new Woods(this, cx, cz));

    /// <summary>Wächst an dieser Säule ein Baum? Hängt nur von Startzahl und Koordinaten ab.</summary>
    public bool HasTree(int x, int z, int surfaceHeight)
    {
        // zuerst der Wurf: er schließt fast zwei von drei Säulen aus und kostet am wenigsten
        if (surfaceHeight < Sea - SwampWade || TreeRoll(x, z) is var roll && (roll >= AllSites || IsGap(roll))) return false;
        var woods = WoodsAt(x >> 5, z >> 5);
        return Stands(woods, woods.Find(x & 31, z & 31), x, z);
    }

    /// <summary>Alle Bäume, deren Stamm in diesem Rechteck steht (Grenzen eingeschlossen), nach z und x geordnet je Chunk-Säule.</summary>
    public IEnumerable<(int X, int Z, TreePlan Plan)> TreesIn(int x0, int z0, int x1, int z1)
    {
        foreach (var (woods, i, x, z) in SitesIn(x0, z0, x1, z1))
            if (Stands(woods, i, x, z)) yield return (x, z, woods.Plan(this, i));
    }

    private IEnumerable<(Woods Woods, int I, int X, int Z)> SitesIn(int x0, int z0, int x1, int z1)
    {
        for (int cz = z0 >> 5; cz <= z1 >> 5; cz++)
        for (int cx = x0 >> 5; cx <= x1 >> 5; cx++)
        {
            var woods = WoodsAt(cx, cz);
            for (int z = System.Math.Max(z0, cz * S); z <= System.Math.Min(z1, cz * S + S - 1); z++)
            for (int i = woods.Rows[z & 31]; i < woods.Rows[(z & 31) + 1]; i++)
                if (cx * S + woods.X[i] is var x && x >= x0 && x <= x1) yield return (woods, i, x, z);
        }
    }

    /// <summary>Welche Säulen einer Chunk-Säule einen Baum tragen: je Zeile ein Bit je Säule.</summary>
    private uint[] TrunksAt(int cx, int cz)
    {
        if (_trunks.TryGet((cx, cz), out var rows)) return rows;
        rows = new uint[S];
        GroundTile(cx, cz); // gleich fast jeder Anwärter fragt nach seinem Boden
        foreach (var (woods, i, x, z) in SitesIn(cx * S, cz * S, cx * S + S - 1, cz * S + S - 1))
            if (Stands(woods, i, x, z)) rows[z & 31] |= 1u << (x & 31);
        return _trunks.Keep((cx, cz), rows);
    }

    /// <summary>Kann dieser Anwärter hier überhaupt wachsen? Legt dabei Art, Wuchs und Platzbedarf fest.</summary>
    private bool Sprouts(Woods woods, int i, int x, int z)
    {
        byte state = System.Threading.Volatile.Read(ref woods.State[i]);
        if (state != Unknown) return state != Barren;
        double roll = woods.Roll[i], wood = Woodland(x, z), warmth = Wooded(x, z, wood), deep = SmoothStep(0, WoodsCore, wood);
        if (IsGap(roll))
        {
            bool dense = WarmthAt(x, z, wood, GroundAt(x, z), warmth, GapWarmth, out _, out _) > 0;
            if (dense) woods.Sprout(i, default, GapMin + (GapMax - GapMin) * Hashing.Unit(Seed + 8104, x, 0, z));
            else System.Threading.Volatile.Write(ref woods.State[i], Barren);
            return dense;
        }
        bool giant = roll < GiantSites, young = roll >= YoungFrom;
        if (giant)
        {
            if (wood < WoodsCore) warmth = wood <= WoodsFrom && ClearingAt(x, z) <= 0 ? LoneTrees : 0; // tief im Wald oder ganz frei auf der Wiese
        }
        else if (young) warmth = System.Math.Max(warmth * (1 - 0.25 * deep), ClearingAt(x, z) > 0 ? ClearingTrees : 0);
        else warmth *= 0.6 + 0.4 * deep; // am Rand steht vor allem Jungwuchs
        // die Wärme im Quadrat ist der Anteil der Anwärter, die keimen
        var g = GroundAt(x, z);
        if (WarmthAt(x, z, wood, g, warmth, System.Math.Sqrt(Hashing.Unit(Seed + 8103, x, 0, z)), out double share, out double line) <= 0)
        {
            System.Threading.Volatile.Write(ref woods.State[i], Barren);
            return false;
        }
        var plan = PlanFor(x, z, g.Height, roll, wood, g, share, line);
        woods.Sprout(i, plan, RoomFor(plan));
        return true;
    }

    private bool Stands(Woods woods, int i, int x, int z) => Settled(woods, i, x, z) == Standing;

    /// <summary>Was aus diesem Anwärter geworden ist: <see cref="Barren"/>, <see cref="Crowded"/>, <see cref="Standing"/> oder <see cref="Open"/>.</summary>
    private byte Settled(Woods woods, int i, int x, int z)
    {
        byte state = System.Threading.Volatile.Read(ref woods.State[i]);
        if (state >= Crowded) return state;
        if (!Sprouts(woods, i, x, z)) return Barren;
        state = IsCrowded(woods, i, x, z) ? Crowded : IsGap(woods.Roll[i]) ? Open : Standing;
        System.Threading.Volatile.Write(ref woods.State[i], state);
        return state;
    }

    /// <summary>
    /// Ist ein früherer Baum oder eine Sonnenlücke zu nahe? Zuerst zählen die schon entschiedenen; erst wenn keiner davon im Weg steht, werden
    /// die offenen Anwärter gefragt, die gewöhnlichen Bäume vor dem Jungwuchs. Jede Frage geht an einen früheren Wurf, sie endet also.
    /// </summary>
    private bool IsCrowded(Woods woods, int i, int x, int z)
    {
        double roll = woods.Roll[i], room = woods.Room[i];
        bool gap = IsGap(roll);
        double most = gap ? System.Math.Max(GapSpacing, room + MostRoom) : System.Math.Max(MostRoom, room + GapMax);
        int reach = (int)most;
        for (int round = 0; round < 3; round++)
        for (int cz = z - reach >> 5; cz <= z + reach >> 5; cz++)
        for (int cx = x - reach >> 5; cx <= x + reach >> 5; cx++)
        {
            var near = WoodsAt(cx, cz);
            int z1 = System.Math.Min(z + reach, cz * S + S - 1);
            for (int nz = System.Math.Max(z - reach, cz * S); nz <= z1; nz++)
            for (int k = near.Rows[nz & 31]; k < near.Rows[(nz & 31) + 1]; k++)
            {
                if (near.Roll[k] >= roll) continue;
                int nx = cx * S + near.X[k], dx = nx - x, dz = nz - z, d = dx * dx + dz * dz;
                if (d >= most * most) continue;
                byte state = System.Threading.Volatile.Read(ref near.State[k]);
                // Die letzte Runde sieht alle an, auch die, die während der Fragen dieser Runden erst zum Stehen kamen
                if (state is Barren or Crowded || round == 0 && state < Standing || round == 1 && near.Roll[k] >= YoungFrom) continue;
                if (state == Unknown && !Sprouts(near, k, nx, nz)) continue;
                bool other = IsGap(near.Roll[k]);
                double apart = gap && other ? GapSpacing : gap || other ? room + near.Room[k] : Spacing(room, near.Room[k]);
                if (d < apart * apart && Settled(near, k, nx, nz) >= Standing) return true;
            }
        }
        return false;
    }

    // ---------------- Unter großen Bäumen und in der Sonne ----------------

    /// <summary>Die Riesen und die Sonnenlücken in und um eine Chunk-Säule.</summary>
    private readonly RecentCells<(int, int), (int X, int Z, double Room)[]> _giants = new(), _gaps = new();

    /// <summary>Bäume oder Lücken mit einem Wurf von bis, deren Stelle höchstens <paramref name="reach"/> außerhalb dieser Chunk-Säule liegt.</summary>
    private (int X, int Z, double Room)[] Around(RecentCells<(int, int), (int X, int Z, double Room)[]> cells, int x, int z, int reach, double from, double until)
    {
        var key = (x >> 5, z >> 5);
        if (cells.TryGet(key, out var known)) return known;
        var found = new List<(int, int, double)>();
        foreach (var (woods, i, gx, gz) in SitesIn(key.Item1 * S - reach, key.Item2 * S - reach, key.Item1 * S + S - 1 + reach, key.Item2 * S + S - 1 + reach))
            if (woods.Roll[i] >= from && woods.Roll[i] < until && Settled(woods, i, gx, gz) >= Standing) found.Add((gx, gz, woods.Room[i]));
        return cells.Keep(key, found.ToArray());
    }

    /// <summary>Wie sehr diese Säule in einer Sonnenlücke liegt, 0 bis 1 (<see cref="GapSpacing"/>): dort wachsen mehr Farn und Blumen.</summary>
    public double SunAt(int x, int z)
    {
        double most = 0;
        foreach (var (gx, gz, room) in Around(_gaps, x, z, (int)GapMax + 2, GiantSites, GiantSites + GapSites))
            most = System.Math.Max(most, 1 - SmoothStep(room, room + 1.5, System.Math.Sqrt((gx - x) * (gx - x) + (gz - z) * (gz - z))));
        return most;
    }

    /// <summary>So weit reicht der Schatten eines Riesen über seine Krone hinaus.</summary>
    private const int GiantMargin = 2;

    /// <summary>
    /// Wie sehr diese Säule unter einem Riesen liegt, 0 bis 1: dort liegt mehr Laub, dort wachsen Farn und Pilze. Riesen wachsen zuerst, die
    /// Frage braucht deshalb nur die wenigen Anwärter für Riesen.
    /// </summary>
    public double UnderGiant(int x, int z)
    {
        double most = 0;
        foreach (var (gx, gz, room) in Around(_giants, x, z, Trees.MaxReach + GiantMargin, 0, GiantSites))
        {
            double d = System.Math.Sqrt((gx - x) * (gx - x) + (gz - z) * (gz - z));
            most = System.Math.Max(most, 1 - SmoothStep(room * 0.55, room + GiantMargin, d));
        }
        return most;
    }

    // ---------------- Ton je Baum ----------------

    /// <summary>
    /// Grafik-Plan, Teil 30: Ton je Baum für die Säulen eines Chunks (32 × 32, Zeile für Zeile): 0 ohne Baum in der Nähe, sonst 1 bis 31
    /// nach dem Baum, in dessen Krone die Säule am ehesten liegt (Abstand im Verhältnis zum Platzbedarf), im Umkreis von
    /// <see cref="Trees.MaxReach"/> + 1 Blöcken. So trägt jede Krone einen eigenen Ton (Vintage Story: im Überblick hat jeder Baum seinen Ton,
    /// hier war das Kronendach ein Teppich in einer Farbe).
    /// </summary>
    public byte[] TreeTones(int cx, int cz)
    {
        const int reach = Trees.MaxReach + 1;
        int x0 = cx * S, z0 = cz * S;
        var tones = new byte[S * S];
        Span<float> best = stackalloc float[S * S];
        best.Fill(float.MaxValue);
        foreach (var (woods, i, tx, tz) in SitesIn(x0 - reach, z0 - reach, x0 + S - 1 + reach, z0 + S - 1 + reach))
        {
            if (!Stands(woods, i, tx, tz)) continue;
            byte tone = (byte)(1 + (int)(Hashing.Unit(Seed + 77, tx, 3, tz) * 30.999));
            float scale = 1 / (woods.Room[i] * woods.Room[i]);
            for (int z = System.Math.Max(0, tz - reach - z0); z <= System.Math.Min(S - 1, tz + reach - z0); z++)
            for (int x = System.Math.Max(0, tx - reach - x0); x <= System.Math.Min(S - 1, tx + reach - x0); x++)
            {
                int dx = x0 + x - tx, dz = z0 + z - tz, d = dx * dx + dz * dz;
                if (d > reach * reach || d * scale >= best[z * S + x]) continue;
                (best[z * S + x], tones[z * S + x]) = (d * scale, tone);
            }
        }
        return tones;
    }
}
