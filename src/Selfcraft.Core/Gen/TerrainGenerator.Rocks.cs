using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Gestein einer Säule vom Boden bis zum Grundfels: die Folge des Großraums (<see cref="Successions"/>), verkippt und gefaltet, mit schrägen,
/// verzahnten Grenzen, Gängen und Linsen. Erze und Lagerstätten stehen in TerrainGenerator.Deposits.cs.
/// </summary>
public sealed partial class TerrainGenerator
{
    // ---------------- Grenzen im Fels ----------------

    /// <summary>Ab dieser Höhe über dem Meer kommt im Gebirge der Granitkern zutage (gewöhnlich; Grenze je Stelle um bis zu 13 Blöcke verbogen).</summary>
    public const double CoreHeight = 50;

    /// <summary>Um so viel später steigt der Kern in Becken und Faltengürtel auf: Dort sind auch hohe Gipfel oft aus Schichten.</summary>
    private const double BasinCore = 34, FoldCore = 45;

    /// <summary>
    /// Zu den Flanken hin taucht der Kern ab: ab so vielen Blöcken unter seiner Höhe sehr steil, dafür wird er nach unten um den zweiten Wert je
    /// Block breiter. Der dritte ist die Verzahnung am Rand, unter dem vierten spielt er unter den Schichten keine Rolle mehr.
    /// </summary>
    private const double CoreFlank = 30, CoreSpread = 0.36, CoreFray = 10, CoreGone = 57;

    /// <summary>In dieser Höhe liegt die Grenze zweier Großräume dort, wo <see cref="GeologyAt"/> sie nennt.</summary>
    public const int GeoLevel = Sea + 12;

    /// <summary>
    /// Wie die Grenzen einfallen, je Großraum: je Block nach oben kommt seine Grenze einem anderen um die Hälfte des Unterschieds ihrer beiden
    /// Zahlen entgegen. Lava und Becken liegen wie Schüsseln auf ihren Nachbarn, der Schild wird nach unten breiter.
    /// </summary>
    private static readonly double[] GeoLean = [0.2, -1.4, 1.1, -0.6, 1.9];

    /// <summary>Gewicht der Verzahnung je Großraum; an einer Grenze zählt der Unterschied, deshalb hat keiner denselben Wert.</summary>
    private static readonly double[] GeoTeeth = [0, 1, -0.5, 0.5, -1];

    /// <summary>
    /// Verzahnung: Buchten, kleine Zacken und Zungen des einen Gesteins im anderen (als Unterschied zweier Wege, also etwa das Doppelte in
    /// Blöcken). Nur im Streifen der Zungen wird das räumliche Rauschen gerechnet.
    /// </summary>
    private const double ContactBays = 42, ContactNotches = 15, ContactFray = 22;

    /// <summary>
    /// Raster in Blöcken, auf dem alles gerechnet wird, was sich nur langsam ändert (Großräume, Verkippung, Falten); dazwischen wird gemittelt.
    /// Es liegt fest in der Welt, also rechnet jeder Chunk dasselbe.
    /// </summary>
    private const int GeoStep = 8;

    /// <summary>
    /// Lose Steine aus dem Gestein, das in dieser Säule auf der Höhe <paramref name="y"/> liegt: Was am Boden liegt, zeigt den Fels darunter.
    /// </summary>
    private ushort LooseFrom(ref RockColumns? rocks, int x, int z, int surface, int y)
    {
        ColumnsOf(ref rocks, x, z).Enter(x, z, surface);
        return Rocks.LooseOf(rocks!.At(y, out _));
    }

    /// <summary>Die Gesteinssäulen des Chunks, in dem diese Säule steht; beim ersten Mal gerechnet.</summary>
    private RockColumns ColumnsOf(ref RockColumns? rocks, int x, int z)
    {
        int x0 = FloorDiv(x, S) * S, z0 = FloorDiv(z, S) * S;
        return rocks ??= new RockColumns(this, x0, z0, x0 + S - 1, z0 + S - 1);
    }

    /// <summary>So viele Blöcke unter dem Boden zählt das Gestein für das, was auf ihm liegt: gleich unter der Erde.</summary>
    private const int UnderSoil = 4;

    /// <summary>
    /// Gesteinsprovinz einer Säule, wie sie gleich unter dem Boden ansteht. In der Tiefe kann es ein anderes Gestein sein, denn die Grenzen
    /// liegen schräg, und unter allen Schichten folgt das Grundgebirge.
    /// </summary>
    public Province ProvinceAt(int x, int z, int surface)
    {
        var rocks = new RockColumns(this, x, z, x, z, bodies: false);
        rocks.Enter(x, z, surface);
        return rocks.ProvinceAt(surface - 4);
    }

    // ---------------- Bänke ----------------

    /// <summary>Teil 22: wie weit die Schichten über 250 Blöcke auf und ab gehen (vorläufig von Claude).</summary>
    public const double StrataDip = 18;

    /// <summary>In Gebirgen und im Faltengürtel sind die Schichten zusätzlich verkippt und gefaltet: Höhe der weiten und der engen Falten in Blöcken.</summary>
    public const double FoldWide = 46, FoldTight = 12;

    /// <summary>Das Grundgebirge ist überall gefaltet, unabhängig von den Schichten darüber: Höhe seiner weiten und engen Falten.</summary>
    private const double BaseWide = 34, BaseTight = 10;

    /// <summary>Verschobene Höhen, für die <see cref="Beds"/> die Bänke kennt.</summary>
    private const int BedLowest = -192, BedCount = 768;

    /// <summary>
    /// Teil 22: Nummer der Bank je Höhe, für jede mittlere Dicke. Bänke sind nicht gleich dick: die Höhe wird gestaucht und gestreckt, so dass
    /// dünne (zwei Drittel der mittleren Dicke) und dicke (das Doppelte) wechseln.
    /// </summary>
    private static readonly short[][] Beds = [.. Enumerable.Range(0, 20).Select(thick => thick == 0 ? [] : Enumerable.Range(0, BedCount).Select(i =>
    {
        double y = (i + BedLowest) * 5.0 / thick;
        return (short)System.Math.Floor((y + 1.2 * System.Math.Sin(y * 0.42 + 1.3)) / 5.0);
    }).ToArray())];

    /// <summary>Lage in der Bank, −0,5 (Unterkante) bis 0,5 (Oberkante), zu <see cref="Beds"/>.</summary>
    private static readonly float[][] BedPlace = [.. Beds.Select(beds =>
    {
        var place = new float[beds.Length];
        for (int from = 0, to; from < beds.Length; from = to)
        {
            for (to = from + 1; to < beds.Length && beds[to] == beds[from]; to++) { }
            for (int i = from; i < to; i++) place[i] = (i + 0.5f - from) / (to - from) - 0.5f;
        }
        return place;
    })];

    /// <summary>Stelle der obersten Höhe derselben Bank, zu <see cref="Beds"/>.</summary>
    private static readonly short[][] BedTop = [.. Beds.Select(beds =>
    {
        var top = new short[beds.Length];
        for (int i = beds.Length - 1; i >= 0; i--) top[i] = i < beds.Length - 1 && beds[i + 1] == beds[i] ? top[i + 1] : (short)i;
        return top;
    })];

    /// <summary>
    /// So stark hängt die Wahl des Gesteins an der Lage in der Bank: Wo eines aufhört, läuft es als langer Keil aus, statt senkrecht
    /// abgeschnitten zu sein.
    /// </summary>
    private const double Wedge = 0.3;

    /// <summary>Gang: schmales, steil stehendes Band aus anderem Gestein, <paramref name="Half"/> Blöcke lang nach beiden Seiten.</summary>
    private readonly record struct Dike(double X, double Z, double Ux, double Uz, double Half, double Width, double Lean, int Top, ushort Rock);

    /// <summary>Linse: flacher Körper aus anderem Gestein; <paramref name="Roll"/> wählt es passend zur Umgebung.</summary>
    private readonly record struct Lens(double X, double Y, double Z, double RadiusH, double RadiusV, double Roll);

    /// <summary>
    /// Gänge: Kantenlänge ihres Rasters und Anteil der Felder mit einem je Großraum. Linsen ebenso, je Feld und je <see cref="LensLayer"/>
    /// Blöcke Höhe.
    /// </summary>
    public const int DikeCell = 208, LensCell = 72, LensLayer = 40;
    public const double LensShare = 0.3;
    private static readonly double[] DikeShare = [0.4, 0.55, 0.3, 0.6, 0.75];

    /// <summary>Woraus die Gänge eines Großraums sind: Basalt bis zur ersten Zahl, Andesit bis zur zweiten, sonst Granit.</summary>
    private static readonly (double Basalt, double Andesite)[] DikeRocks = [(0.6, 0.75), (0.7, 0.85), (0.6, 0.8), (0.25, 0.4), (0.45, 0.9)];

    /// <summary>
    /// Gestein ohne Erz, Säule für Säule: hält, was für einen Chunk (Raster der langsamen Werte, Gänge und Linsen in der Nähe) und für die laufende
    /// Säule (Grenzen, angeschnittene Gänge und Linsen) einmal gerechnet wird, und das Gestein, solange es nach oben gleich bleibt.
    /// </summary>
    private sealed class RockColumns
    {
        private readonly TerrainGenerator _gen;
        private readonly List<Dike> _dikes = [];
        private readonly List<Lens> _lenses = [];
        private readonly List<(int From, int To, ushort Rock, double Roll)> _bodies = []; // Rock 0: Linse, das Gestein folgt aus Roll

        // Werte je Rasterpunkt: zuerst die Wege zu den Großräumen, dann Gegend, Neigung der Grenzen, Gewicht von Tafelberg, Karst und allen Formen
        // aus Schichtgestein, Abstand zu deren Rand, Höhe des Gebirgskerns, Verkippung, Falten und ihr Anteil, Falten des Grundgebirges, Wellen der Folgen
        private const int Region = GeoKinds, Lean = 6, Mesa = 7, Karst = 8, Walls = 9, Inside = 10, Core = 11, Plain = 12, Folds = 13, Share = 14,
            Steep = 15, Wave = 16, Channels = 17;

        private readonly double[] _grid, _here = new double[Channels]; // _here: an der laufenden Säule
        private readonly int _gridX, _gridZ, _gridWide;
        private readonly int _sure = -1; // der einzige Großraum des ganzen Rasters

        private readonly double[] _lean = new double[GeoKinds]; // Änderung der Wege je Block Höhe
        private int _only;       // der einzige Großraum der Säule, −1: Grenze in der Nähe
        private double _beds;    // Schichtgestein der Tafelberge, Schluchten und des Karsts gilt über dieser Höhe
        private int _coreKind;   // für diesen Großraum gelten die beiden Höhen: unter der ersten sicher Kern, über der zweiten sicher keiner
        private double _coreLow, _coreHigh;

        private int _x, _z, _surface;
        private double _reference, _level; // gedachte Oberfläche, von der die Folgen zählen; um so viel liegen sie hier höher

        private Sequence? _sequence;
        private int _bank;
        private double _bankValue, _wedge;
        private bool _seam;

        // Bis zu dieser Höhe bleibt es bei demselben Gestein
        private int _runFrom, _runTo;
        private ushort _runRock;
        private Province _runProvince;

        public RockColumns(TerrainGenerator gen, int x0, int z0, int x1, int z1, bool bodies = true)
        {
            _gen = gen;
            (_gridX, _gridZ) = (FloorDiv(x0, GeoStep), FloorDiv(z0, GeoStep));
            _gridWide = FloorDiv(x1, GeoStep) - _gridX + 2;
            int deep = FloorDiv(z1, GeoStep) - _gridZ + 2;
            _grid = new double[_gridWide * deep * Channels];
            for (int j = 0; j < deep; j++)
            for (int i = 0; i < _gridWide; i++)
            {
                var at = _grid.AsSpan((j * _gridWide + i) * Channels, Channels);
                Sample((_gridX + i) * GeoStep, (_gridZ + j) * GeoStep, at);
                // Liegt an allen Punkten derselbe Großraum mit weitem Abstand zu den anderen vorn, dann auch überall dazwischen
                SetLean(at);
                int low = Lowest(at, 0, ContactPlay), only = low >= 0 && Lowest(at, WorldConstants.WorldHeight, ContactPlay) == low ? low : -1;
                _sure = i + j == 0 || only == _sure ? only : -1;
            }
            if (bodies) FindBodies(x0, z0, x1, z1);
        }

        /// <summary>Rechnet alle Werte an einem Rasterpunkt.</summary>
        private void Sample(int x, int z, Span<double> at)
        {
            var form = _gen._form;
            _gen.GeoDistances(x, z, at[..GeoKinds]);
            at[Region] = form.At(x, z, 850, 115);
            at[Lean] = System.Math.Clamp(form.At(x, z, 480, 92), -1, 1);
            var (kind, weight) = _gen.LandformAt(x, z);
            double alpine = kind == LandformKind.Alpine ? weight : 0;
            at[Mesa] = kind == LandformKind.Mesa ? weight : 0;
            at[Karst] = kind == LandformKind.Karst ? weight : 0;
            double walls = at[Walls] = kind is LandformKind.Mesa or LandformKind.Canyon or LandformKind.Karst ? weight : 0;
            at[Inside] = (0.5 - System.Math.Sin(System.Math.Asin(1 - 2 * walls) / 3)) * _gen.FormBlend; // Umkehrung von SmoothStep
            // Tafelberge, Schluchten und Karst haben keinen Kern, manche Hochgebirge sind Kalk- und Schieferberge
            at[Core] = Sea + CoreHeight + form.At(x, z, 78, 94) * 10 + walls * 90;
            if (alpine > 0) at[Core] += alpine * 75 * SmoothStep(-0.25, -0.05, form.At(x, z, 1300, 93));
            // Grafik-Plan, Teil 22: Schichten fallen über weite Strecken schräg ein und wellen sich im Kleinen (vorher nur ± 7 auf 90 Blöcke,
            // an Felswänden wirkten sie dadurch waagrecht wie eine Torte)
            at[Plain] = form.At(x, z, 250, 116) * StrataDip + form.At(x, z, 90, 117) * 6 + form.At(x, z, 30, 118) * 2;
            at[Folds] = form.At(x, z, 230, 96) * FoldWide + form.At(x, z, 74, 97) * FoldTight;
            at[Share] = alpine + (1 - alpine) * _gen.MountainRegion(x, z);
            at[Steep] = form.At(x, z, 210, 119) * BaseWide + form.At(x, z, 68, 120) * BaseTight;
            at[Wave] = form.At(x, z, 140, 121) * 8;
        }

        private void FindBodies(int x0, int z0, int x1, int z1)
        {
            const int dikeReach = 150, lensReach = 20;
            Span<double> far = stackalloc double[GeoKinds];
            for (int iz = FloorDiv(z0 - dikeReach, DikeCell); iz <= FloorDiv(z1 + dikeReach, DikeCell); iz++)
            for (int ix = FloorDiv(x0 - dikeReach, DikeCell); ix <= FloorDiv(x1 + dikeReach, DikeCell); ix++)
            {
                ulong h = Hashing.Hash(_gen.Seed + 2005, ix, 0, iz);
                double R(int shift) => ((h >> shift) & 0x3FF) / 1024.0;
                double turn = R(30) * System.Math.PI, lean = (0.06 + R(50) * 0.22) * ((h >> 60 & 1) == 0 ? 1 : -1);
                var d = new Dike((ix + R(10)) * DikeCell, (iz + R(20)) * DikeCell, System.Math.Cos(turn), System.Math.Sin(turn),
                    35 + R(40) * 70, 0, lean, R(20) < 0.7 ? int.MaxValue : Sea - 25 + (int)(R(10) * 40), 0);
                double mx = (x0 + x1) / 2.0 - d.X, mz = (z0 + z1) / 2.0 - d.Z, room = (x1 - x0 + z1 - z0) / 2.0 + 45;
                if (System.Math.Abs(mx * d.Ux + mz * d.Uz) >= d.Half + room || System.Math.Abs(mz * d.Ux - mx * d.Uz) >= room) continue;
                _gen.GeoDistances((int)d.X, (int)d.Z, far);
                int kind = Nearest(far);
                if (R(0) >= DikeShare[kind]) continue;
                double stuff = (h >> 61) / 8.0 + R(20) / 8; // mit R(20): drei Bits allein wären zu grob
                _dikes.Add(d with
                {
                    Width = 0.9 + R(0) / DikeShare[kind] * 1.7,
                    Rock = stuff < DikeRocks[kind].Basalt ? BlockIds.Basalt : stuff < DikeRocks[kind].Andesite ? Rocks.Andesite : BlockIds.Granite,
                });
            }
            for (int iz = FloorDiv(z0 - lensReach, LensCell); iz <= FloorDiv(z1 + lensReach, LensCell); iz++)
            for (int ix = FloorDiv(x0 - lensReach, LensCell); ix <= FloorDiv(x1 + lensReach, LensCell); ix++)
            for (int iy = 0; iy * LensLayer < WorldConstants.WorldHeight - 40; iy++)
            {
                ulong h = Hashing.Hash(_gen.Seed + 2006, ix, iy, iz);
                double R(int shift) => ((h >> shift) & 0x3FF) / 1024.0;
                if (R(0) >= LensShare) continue;
                _lenses.Add(new Lens((ix + R(10)) * LensCell, (iy + R(20)) * LensLayer, (iz + R(30)) * LensCell, 6 + R(40) * 10, 1.6 + R(50) * 3, R(0) / LensShare));
            }
        }

        private static int Nearest(ReadOnlySpan<double> far)
        {
            int near = 0;
            for (int k = 1; k < far.Length; k++)
                if (far[k] < far[near]) near = k;
            return near;
        }

        /// <summary>Geht zur Säule (x, z), deren oberster fester Block auf <paramref name="surface"/> liegt.</summary>
        public void Enter(int x, int z, int surface)
        {
            (_x, _z, _surface, _sequence, _coreKind, _runTo) = (x, z, surface, null, -1, int.MinValue);
            int at = ((FloorDiv(z, GeoStep) - _gridZ) * _gridWide + FloorDiv(x, GeoStep) - _gridX) * Channels, down = _gridWide * Channels;
            double u = (x & GeoStep - 1) / (double)GeoStep, v = (z & GeoStep - 1) / (double)GeoStep;
            double a = (1 - u) * (1 - v), b = u * (1 - v), c = (1 - u) * v, d = u * v;
            ReadOnlySpan<double> g00 = _grid.AsSpan(at, Channels), g10 = _grid.AsSpan(at + Channels, Channels), g01 = _grid.AsSpan(at + down, Channels), g11 = _grid.AsSpan(at + down + Channels, Channels);
            for (int k = 0; k < _here.Length; k++) _here[k] = g00[k] * a + g10[k] * b + g01[k] * c + g11[k] * d;

            // Die gedachte Oberfläche folgt dem Land nur wenig, in Tafelbergen, Schluchten und Karst gar nicht: an Felswänden soll man die Schichten
            // bis zum Fuß sehen. Die Folgen machen die Verkippung ein Stück weit mit und wellen sich selbst.
            _reference = Sea + 14 + 0.25 * (1 - _here[Walls]) * (surface - Sea - 14);
            _level = System.Math.Clamp(Tilt(_here[Share]) * 0.3, -30, 30) + _here[Wave];
            EnterContacts();
            _bodies.Clear();
            foreach (var dike in _dikes) Cut(dike);
            foreach (var lens in _lenses) Cut(lens);
        }

        /// <summary>Um wie viel die Schichten an dieser Säule verschoben sind, bei diesem Anteil der Falten.</summary>
        private double Tilt(double folded) => _here[Plain] + folded * _here[Folds];

        /// <summary>Um wie viel die Schichten an dieser Säule verschoben sind (<paramref name="fold"/>: im Faltengürtel); flache Lagerstätten folgen ihnen.</summary>
        public double Shift(bool fold) => Tilt(fold ? 1 : _here[Share]);

        // ---------------- Großraum ----------------

        /// <summary>Höchstens so weit verschieben Buchten, Zacken und Zungen eine Grenze.</summary>
        private const double ContactPlay = 2 * (ContactBays + ContactNotches + ContactFray);

        private void SetLean(ReadOnlySpan<double> at)
        {
            for (int k = 0; k < GeoKinds; k++) _lean[k] = -GeoLean[k] * (1 + 0.5 * at[Lean]);
        }

        /// <summary>Kann eine Grenze diese Säule schneiden, und wo liegt sie?</summary>
        private void EnterContacts()
        {
            _only = _sure;
            if (_only < 0)
            {
                SetLean(_here);
                _only = Lowest(_here, 0, ContactPlay);
                if (_only >= 0 && Lowest(_here, WorldConstants.WorldHeight, ContactPlay) != _only) _only = -1; // dazwischen ändern sich die Wege gleichmäßig
                if (_only < 0)
                {
                    double fray = _gen._form.At(_x, _z, 66, 90) * ContactBays + _gen._form.At(_x, _z, 19, 91) * ContactNotches;
                    for (int k = 0; k < GeoKinds; k++) _here[k] += GeoTeeth[k] * fray;
                }
            }
            // Schichtgestein der Landformen: über einer schrägen Fläche, die an ihrem Rand beginnt
            double inside = _here[Inside];
            _beds = inside < 0.01 ? double.PositiveInfinity : inside >= _gen.FormBlend - 0.5 ? double.NegativeInfinity : GeoLevel + 45 - inside + _gen._form.At(_x, _z, 19, 91) * 6;
        }

        /// <summary>Der nächste Großraum auf der Höhe <paramref name="y"/>, wenn alle anderen um mehr als <paramref name="play"/> weiter weg sind, sonst −1.</summary>
        private int Lowest(ReadOnlySpan<double> far, int y, double play)
        {
            int near = -1;
            double best = double.MaxValue, second = double.MaxValue;
            for (int k = 0; k < GeoKinds; k++)
            {
                double e = far[k] + _lean[k] * (y - GeoLevel);
                if (e < best) (near, second, best) = (k, best, e);
                else if (e < second) second = e;
            }
            return second - best > play ? near : -1;
        }

        /// <summary>Zunge auf dieser Höhe, −1 bis 1: So weit greift hier das eine Gestein ins andere.</summary>
        private double Tongue(int y) => System.Math.Clamp(_gen._strata.Noise(_x / 23.0, y / 5.0 + 51.3, _z / 23.0) * 1.7, -1, 1);

        /// <summary>
        /// Großraum auf der Höhe <paramref name="y"/>. In Tafelbergen, Schluchten und Karst liegt statt Granit und Basalt Schichtgestein.
        /// <paramref name="sure"/>: Es ist in der ganzen Säule derselbe.
        /// </summary>
        private GeoProvince KindAt(int y, out bool sure)
        {
            int kind = _only;
            sure = kind >= 0;
            if (kind < 0 && (kind = Lowest(_here, y, 2 * ContactFray)) < 0)
            {
                double tongue = Tongue(y) * ContactFray, best = double.MaxValue;
                for (int k = 0; k < GeoKinds; k++)
                {
                    double e = _here[k] + _lean[k] * (y - GeoLevel) + GeoTeeth[k] * tongue;
                    if (e < best) (kind, best) = (k, e);
                }
            }
            if ((GeoProvince)kind is not (GeoProvince.Shield or GeoProvince.Volcanic) || y <= _beds - 8) return (GeoProvince)kind;
            sure &= double.IsInfinity(_beds);
            return y > _beds + 8 || y > _beds + Tongue(y) * 8 ? GeoProvince.Platform : (GeoProvince)kind;
        }

        // ---------------- Kern der Gebirge ----------------

        /// <summary>
        /// Steckt hier unter Schichten oder Lava der Kern eines Gebirges? Hohes Land besteht bis an den Boden aus ihm, an den Flanken liegt eine
        /// Decke darüber, die nach unten hin immer dicker wird; der Rand verzahnt sich. <paramref name="top"/>: So weit nach oben gilt dasselbe.
        /// </summary>
        private bool InCore(GeoProvince kind, int y, ref int top)
        {
            if (_coreKind != (int)kind)
            {
                _coreKind = (int)kind;
                double below = _here[Core] + (kind switch { GeoProvince.Fold => FoldCore, GeoProvince.Basin => BasinCore, _ => 0 }) - _surface;
                (_coreLow, _coreHigh) = (_surface - CoreCover(below + CoreFray), _surface - CoreCover(below - CoreFray));
            }
            if (y >= _coreHigh) return false;
            if (y >= _coreLow)
            {
                top = y;
                return y < (_coreLow + _coreHigh + (_coreHigh - System.Math.Max(_coreLow, 0)) * Tongue(y)) / 2;
            }
            top = System.Math.Min(top, (int)System.Math.Ceiling(_coreLow) - 1);
            return true;
        }

        /// <summary>
        /// So viele Blöcke liegt der Kern unter dem Boden, wenn das Land <paramref name="below"/> Blöcke unter seiner Höhe bleibt: Lösung von
        /// Decke = 2 b / (1 − b / <see cref="CoreFlank"/>) mit b = below − <see cref="CoreSpread"/> × Decke.
        /// </summary>
        private static double CoreCover(double below)
        {
            if (below <= 0) return below * 3;
            if (below >= CoreGone) return 1000;
            const double curve = CoreSpread / CoreFlank;
            double p = 1 - below / CoreFlank + 2 * CoreSpread;
            return (System.Math.Sqrt(p * p + 8 * curve * below) - p) / (2 * curve);
        }

        // ---------------- Folge und Bank ----------------

        /// <summary>Welche Folge auf der Höhe <paramref name="y"/> liegt und bis zu welcher Höhe <paramref name="top"/> mindestens.</summary>
        private Sequence SequenceAt(int y, out int top)
        {
            var kind = KindAt(y, out bool sure);
            var folds = Successions[(int)kind];
            double zero = _reference + _level;
            int i = 0;
            while (zero - y > folds[i].Bottom) i++;
            top = sure ? i == 0 ? int.MaxValue : (int)System.Math.Ceiling(zero - folds[i - 1].Bottom) - 1 : y;
            // Kern des Gebirges: Granit und Gneis, im Vulkan Andesit
            if (folds[i].Beds.Province == Province.Granite || kind == GeoProvince.Volcanic && i > 0 || !InCore(kind, y, ref top)) return folds[i].Beds;
            return kind == GeoProvince.Volcanic ? folds[1].Beds : GneissBeds;
        }

        private void Cut(in Dike d)
        {
            double dx = _x - d.X, dz = _z - d.Z, along = (dx * d.Ux + dz * d.Uz) / d.Half;
            if (along is <= -1 or >= 1) return;
            double across = dz * d.Ux - dx * d.Uz + _gen._form.At(_x, _z, 44, 98) * 3.5, width = d.Width * System.Math.Sqrt(1 - along * along);
            // |across + Lean × (y − Meer)| < width, nach y aufgelöst
            double a = (-width - across) / d.Lean, b = (width - across) / d.Lean;
            int from = Sea + (int)System.Math.Ceiling(System.Math.Min(a, b)), to = System.Math.Min(d.Top, Sea + (int)System.Math.Floor(System.Math.Max(a, b)));
            if (to >= from) _bodies.Add((from, to, d.Rock, 0));
        }

        private void Cut(in Lens l)
        {
            double dx = _x - l.X, dz = _z - l.Z, r = (dx * dx + dz * dz) / (l.RadiusH * l.RadiusH);
            if (r >= 1.2) return;
            r += _gen._form.At(_x, _z, 11, 99) * 0.22;
            if (r >= 1) return;
            double half = l.RadiusV * System.Math.Sqrt(1 - r), mid = l.Y - Tilt(_here[Share]) * 0.5; // liegt etwa so schräg wie die Schichten
            _bodies.Add(((int)System.Math.Ceiling(mid - half), (int)System.Math.Floor(mid + half), 0, l.Roll));
        }

        /// <summary>Provinz auf der Höhe <paramref name="y"/>, ohne nach Gängen und Linsen zu sehen.</summary>
        public Province ProvinceAt(int y) => SequenceAt(y, out _).Province;

        /// <summary>Gestein der Säule auf der Höhe <paramref name="y"/> und die Provinz, zu der es gehört. Am schnellsten von unten nach oben.</summary>
        public ushort At(int y, out Province province)
        {
            if (y < _runFrom || y > _runTo) Find(y);
            province = _runProvince;
            ushort rock = _runRock;
            foreach (var (from, to, body, roll) in _bodies)
                if (y >= from && y <= to)
                    return body == 0 ? LensRock(rock, roll) : body != rock ? body : rock == BlockIds.Granite ? BlockIds.Basalt : BlockIds.Granite;
            return rock;
        }

        /// <summary>Sucht das Gestein auf der Höhe <paramref name="y"/> und wie weit es nach oben reicht.</summary>
        private void Find(int y)
        {
            var beds = SequenceAt(y, out int top);
            int thick = beds.Thick, shift = (int)System.Math.Floor(beds.Steep ? _here[Steep] : Tilt(beds.Province == Province.Fold ? 1 : _here[Share])) - BedLowest;
            int at = System.Math.Clamp(y + shift, 2, BedCount - 1), band = Beds[thick][at];
            if (band != _bank || !ReferenceEquals(beds, _sequence))
            {
                (_bank, _sequence) = (band, beds);
                // Teil 22: das Gestein einer Bank wechselt schon nach 100 bis 200 Blöcken (vorher 420), Bänder laufen aus und setzen neu ein
                int salt = band * 59 + beds.Salt * 23;
                double v = _gen._form.At(_x, _z, beds.Wide, salt & 255) + ((band & 1) == 0 ? beds.Turn : -beds.Turn);
                if (thick < 12) v += _gen._form.At(_x, _z, 45, salt + 101 & 255) * 0.3;
                // Tafelberge sind überwiegend aus Sandstein, Karst überwiegend aus Kalkstein, gleich in welcher Gegend
                if (beds.Province == Province.Sediment) v = (v + _here[Region] * beds.Region * (1 - _here[Mesa] - _here[Karst])) * (1 - 0.4 * _here[Mesa]) + 0.34 * _here[Karst];
                else v += _here[Region] * beds.Region;
                _bankValue = v;
                _wedge = (salt & 4) == 0 ? Wedge : -Wedge;
                _seam = beds.Seam != 0 && _gen._form.At(_x, _z, 70, salt + 47 & 255) > -0.12;
            }
            (_runFrom, _runTo, _runProvince) = (y, y, beds.Province);
            if (_seam && Beds[thick][at - 2] != band) { _runRock = beds.Seam; return; }
            _runRock = beds.Pick(_bankValue + _wedge * BedPlace[thick][at]);
            // Das Gestein ändert sich in der Bank höchstens in einer Richtung: ist es an ihrer Oberkante dasselbe, dann auch dazwischen
            int last = System.Math.Min(BedTop[thick][at] - at, top - y);
            if (last > 0 && beds.Pick(_bankValue + _wedge * BedPlace[thick][at + last]) == _runRock) _runTo = y + last;
        }

        private static ushort LensRock(ushort host, double roll) => host switch
        {
            BlockIds.Granite => roll < 0.5 ? Rocks.Andesite : BlockIds.Basalt,
            Rocks.Gneiss => roll < 0.6 ? Rocks.Marble : BlockIds.Granite,
            Rocks.Marble => roll < 0.5 ? BlockIds.Slate : Rocks.Gneiss,
            Rocks.Andesite => roll < 0.5 ? BlockIds.Basalt : Rocks.Conglomerate,
            BlockIds.Basalt => Rocks.Andesite,
            BlockIds.Limestone => roll < 0.35 ? BlockIds.Sandstone : roll < 0.7 ? BlockIds.Slate : Rocks.Chalk,
            BlockIds.Sandstone => roll < 0.4 ? Rocks.Conglomerate : roll < 0.7 ? BlockIds.Limestone : BlockIds.Slate,
            BlockIds.Slate => roll < 0.5 ? BlockIds.Limestone : BlockIds.Sandstone,
            Rocks.Claystone => roll < 0.5 ? BlockIds.Sandstone : BlockIds.Limestone,
            Rocks.Chalk => roll < 0.5 ? Rocks.Claystone : BlockIds.Limestone,
            _ => BlockIds.Sandstone,
        };
    }

    /// <summary>
    /// Gestein ohne Erz an einer Stelle: das Wirtsgestein, nach dem sich die Lagerstätten richten. Rechnet eine ganze Säule vor, also für
    /// Planungen je Lager gedacht, nicht je Block.
    /// </summary>
    public ushort HostRock(int x, int y, int z)
    {
        var rocks = new RockColumns(this, x, z, x, z);
        rocks.Enter(x, z, SurfaceHeight(x, z));
        return rocks.At(y, out _);
    }

    /// <summary>
    /// Feuersteinader unter dieser Säule in Tiefe 4 oder 5 (die oberste Gesteinsschicht)? Vintage Story (deposits/rock/flint.json):
    /// 1,5 Versuche je Chunk, Halbmesser 3,5 ± 2, direkt unter der Oberfläche. Ob dort Schichtgestein liegt, prüft der Aufrufer.
    /// </summary>
    public bool FlintVeinAt(int x, int z, int depth)
    {
        if (depth is < 4 or > 5) return false;
        int cx0 = FloorDiv(x, 32), cz0 = FloorDiv(z, 32);
        for (int cz = cz0 - 1; cz <= cz0 + 1; cz++)
        for (int cx = cx0 - 1; cx <= cx0 + 1; cx++)
        for (int k = 0; k < 2; k++)
        {
            if (k == 1 && Hashing.Unit(Seed + 601, cx, 0, cz) >= 0.5) continue;
            double vx = cx * 32 + Hashing.Unit(Seed + 602 + k, cx, 1, cz) * 32;
            double vz = cz * 32 + Hashing.Unit(Seed + 603 + k, cx, 2, cz) * 32;
            double rad = 1.5 + Hashing.Unit(Seed + 604 + k, cx, 3, cz) * 4;
            if (depth == 5) rad -= 1; // unten schmaler
            double dx = x + 0.5 - vx, dz = z + 0.5 - vz;
            double edge = Hashing.Unit(Seed + 605, x, depth, z) * 0.8;
            if (dx * dx + dz * dz < (rad - edge) * (rad - edge)) return true;
        }
        return false;
    }
}
