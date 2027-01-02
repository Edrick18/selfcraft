using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Höhe des Landes: Kontinente, Hügel, Berge, Flüsse, Stufen und Simse.</summary>
public sealed partial class TerrainGenerator
{
    // ---------------- Höhe ----------------

    /// <summary>Teil 16: Hügelland, Berge und Stufen (Werte vorläufig von Claude, nach Höhenkarten eingestellt).</summary>
    public const double HillExtra = 26, MountainBase = 22, MountainRidge = 68, TerraceStep = 7, CragHeight = 14;

    /// <summary>
    /// Höhe ohne Flüsse und Sumpf. Grafik-Plan, Teil 16 (nach dem Vergleich mit Vintage Story war das Land fast flach: 0,5 % mehr als
    /// 30 Blöcke über dem Meer): im Landesinnern Hügelland je nach Gegend stärker, in manchen Gegenden Bergrücken (gratiges Rauschen),
    /// und stellenweise Stufen, deren Kanten als Felswände stehen bleiben.
    /// </summary>
    private double RawHeight(int x, int z) => RawHeight(x, z, out _);

    /// <summary>Wie oben; <paramref name="ledges"/> sagt, wie stark hier die Simse der Berge gelten (0 in Formen mit eigenen Wänden).</summary>
    private double RawHeight(int x, int z, out double ledges) => ClimateHeight(x, z, BareRelief(x, z, out ledges));

    /// <summary>Wie <see cref="RawHeight(int, int, out double)"/>, aber ohne Dünen: hängt nicht vom Klima ab (danach richten sich die Flüsse).</summary>
    private double BareRelief(int x, int z, out double ledges)
    {
        double height = ReliefHeight(x, z, out ledges);
        // Teil 16: knapp über dem Meer steigt das Land steiler an (die ersten 6 Blöcke × 1,8), damit statt weiter Sandebenen
        // nur ein schmaler Strand bleibt
        double e = height - Sea;
        if (e > 0) height = Sea + (e < CoastRise ? e * CoastSteepness : CoastRise * CoastSteepness + e - CoastRise);
        // die höchsten Gipfel laufen weich gegen eine Grenze aus (vorher schnitt die Welthöhe sie flach ab)
        double over = height - Sea - PeakSoft;
        if (over > 0) height = Sea + PeakSoft + PeakRoom * (1 - System.Math.Exp(-over / PeakRoom));
        return height;
    }

    /// <summary>Ab dieser Höhe über dem Meer werden Gipfel gestaucht, höchstens um so viel ragen sie darüber (darüber bleibt Platz für Bäume und Bauten).</summary>
    public const double PeakSoft = 98, PeakRoom = 21;

    /// <summary>Teil 16: wie steil das Land über dem Meer ansteigt.</summary>
    public const double CoastRise = 6, CoastSteepness = 1.8;

    /// <summary>
    /// Teil 16: ab diesem Höhenunterschied zum Nachbarn liegt der Fels offen. Grafik-Plan, Teil 36: 3 statt 2, an zweiblockhohen Stufen
    /// standen sonst dunkle Felsklötze mitten im Gras (siebter Vergleich); Felswände und steile Hänge bleiben felsig.
    /// </summary>
    public const int BareDrop = 3;

    // Kontinente (Wunsch des Nutzers: große Landmassen mit Seen und Flüssen, dazwischen Meere, zusammen rund 40 % Wasser; vorher 15 % und
    // Land und Meer in Flecken von ein bis drei Kilometern). Ein sehr weites Rauschen sagt, wo Land und wo Meer ist, ein feineres buchtet die
    // Küste aus und wellt das Land dahinter wie bisher. Zahlen von Claude, eingestellt über ganze Welten.

    /// <summary>Weite der Kontinente und des feineren Rauschens (Blöcke); Kontinente sind etwa zehn bis zwanzig Kilometer breit.</summary>
    public const double ContinentSize = 6500, ContinentDetail = 1500;

    /// <summary>Wie stark das feine Rauschen die Küste verschiebt, wo sie im weiten liegt (tiefer: mehr Land) und wie breit der Übergang ist.</summary>
    private const double CoastWander = 0.12, CoastAt = -0.105, CoastWide = 0.08;

    /// <summary>
    /// Landesinneres: Grundwert an der Küste, Anstieg zur Mitte des Kontinents (damit Flüsse hinausfinden) und Anteil des feinen Rauschens; wo es
    /// tief genug fällt, liegt ein großer See auf Meereshöhe.
    /// </summary>
    private const double LandBase = -0.03, LandRise = 0.14, LandWaves = 0.9;

    /// <summary>Meer: Grundwert am Schelf, weiter draußen um so viel tiefer, und Anteil des feinen Rauschens.</summary>
    private const double SeaBase = -0.6, SeaFall = 0.32, SeaWaves = 0.3;

    /// <summary>Unter diesem Wert von <see cref="Continent"/> steht meistens Wasser auf Meereshöhe.</summary>
    private const double SeaContinent = -0.22;

    /// <summary>Wie weit im Land (über 0) oder im Meer (unter etwa −0,22) diese Stelle liegt: Danach richten sich Höhe, Landformen und Flüsse. Billig.</summary>
    private double Continent(int x, int z) => ContinentAt(x, z, _continentX, _continentZ);

    private double ContinentAt(int x, int z, double shiftX, double shiftZ)
    {
        double fine = _continent.Fbm(x / ContinentDetail, z / ContinentDetail, 3);
        double wide = ContinentSize * Options.ContinentScale; // Welteinstellung „Kontinente“, gewöhnlich 1
        double reach = _continent.Fbm(x / wide + shiftX, z / wide + shiftZ, 3, 0.45) + fine * CoastWander - CoastAt + Options.LandShift * 0.25;
        double land = SmoothStep(-CoastWide, CoastWide, reach);
        double inner = land > 0 ? LandBase + LandRise * System.Math.Clamp(reach / 0.3, 0, 1) + fine * LandWaves : 0;
        double outer = land < 1 ? SeaBase - SeaFall * System.Math.Clamp(-reach / 0.4, 0, 1) + fine * SeaWaves : 0;
        return outer + (inner - outer) * land;
    }

    /// <summary>Um so viel sind die Kontinente dieser Welt verschoben (in <see cref="ContinentSize"/>).</summary>
    private readonly double _continentX, _continentZ;

    /// <summary>In diesem Umkreis um die Weltmitte liegt Festland, und spätestens in diesem irgendwo ein Meer (Blöcke).</summary>
    private const int MiddleLand = 1600, MiddleSea = 5000;

    /// <summary>
    /// Legt die Kontinente so, dass die Weltmitte, wo jeder anfängt, auf dem Festland liegt und ein Meer in Reichweite ist: probiert Lagen durch,
    /// bis eine passt (im Mittel ein halbes Dutzend). Hängt nur von der Startzahl ab.
    /// </summary>
    private (double X, double Z) PlaceContinents()
    {
        const int middle = WorldConstants.WorldCenter;
        (double X, double Z) best = default;
        double most = -1;
        for (int k = 0; k < 200; k++)
        {
            ulong h = Hashing.Hash(Seed + 2601, k, 0, 0);
            (double X, double Z) at = ((h & 0xFFFF) / 256.0, (h >> 16 & 0xFFFF) / 256.0);
            if (ContinentAt(middle, middle, at.X, at.Z) < LandBase) continue;
            double land = LandAround(middle, middle, 0, MiddleLand, at.X, at.Z);
            if (land > 0.92 && LandAround(middle, middle, MiddleLand, MiddleSea, at.X, at.Z) < 0.85) return at;
            if (land > most) (best, most) = (at, land);
        }
        return best;
    }

    /// <summary>Anteil des Landes an 48 Stellen zwischen zwei Umkreisen; fragt nur die Kontinente, kostet also fast nichts.</summary>
    private double LandAround(int x, int z, int from, int to, double shiftX, double shiftZ)
    {
        const int rings = 4, spokes = 12;
        int land = 0;
        for (int ring = 1; ring <= rings; ring++)
        for (int i = 0; i < spokes; i++)
        {
            double angle = (i + ring * 0.5) * System.Math.Tau / spokes, r = from + ring * ((to - from) / (double)rings);
            if (ContinentAt(x + (int)(System.Math.Cos(angle) * r), z + (int)(System.Math.Sin(angle) * r), shiftX, shiftZ) >= SeaContinent) land++;
        }
        return land / (double)(rings * spokes);
    }

    /// <summary>Gehört diese Stelle zu einem Kontinent oder zum Meer (und den großen Seen auf Meereshöhe)? Der grobe Umriss, ohne Hügel und Flüsse; billig.</summary>
    public bool IsSeaCountry(int x, int z) => Continent(x, z) < SeaContinent;

    /// <summary>Gewöhnliches Relief und darüber die Landschaftsform der Gegend; wo sie ganz gilt, wird das gewöhnliche Relief nicht gebraucht.</summary>
    private double ReliefHeight(int x, int z, out double ledges)
    {
        ledges = 1;
        double c = Continent(x, z);
        double inland = FormInland(c);
        if (inland <= 0) return c < ChainSea + 0.1 ? WithPillars(x, z, WithIslands(x, z, CommonRelief(x, z, c))) : CommonRelief(x, z, c); // draußen im Meer liegen Inselketten und Felspfeiler
        var (kind, weight) = FormRegion(x, z);
        weight *= inland;
        var (hx, hz) = Tousled(x, z, inland); // Felswände brechen in Quadern (Chunky), die übrigen Hänge so
        bool walls = kind is LandformKind.Mesa or LandformKind.Canyon or LandformKind.Karst or LandformKind.Needles;
        double common = weight >= 1 ? 0 : CommonRelief(hx, hz, hx == x && hz == z ? c : Continent(hx, hz));
        return weight <= 0 ? common : Landform(walls ? x : hx, walls ? z : hz, common, kind, weight, out ledges);
    }

    /// <summary>
    /// Gebirge liegen in Zügen: halbe Breite des Kerns, bis dahin reicht das Vorland, um so viel wandert der Rand hin und her (Blöcke). Der Zug
    /// folgt der Nulllinie eines weiten Rauschens; ein zweites sagt, wo er anfängt und aufhört, ein drittes legt Pässe hinein.
    /// </summary>
    private const double RangeCore = 70, RangeFoot = 400, RangeWander = 110, RangePass = 0.62;

    /// <summary>Wie sehr hier Berggegend ist (0 bis 1): auf der Achse eines Gebirgszugs 1, im Vorland abnehmend, auf einem Pass dazwischen.</summary>
    private double MountainRegion(int x, int z)
    {
        if (Options.Mountains <= -1) return 0; // Welteinstellung „Gebirge“: keine
        double there = SmoothStep(-0.16 - Options.Mountains, 0.14 - Options.Mountains, _form.At(x, z, 1500, 100));
        if (there <= 0) return 0;
        double line = _form.At(x, z, 1900, 101, out double gx, out double gz);
        double away = System.Math.Abs(line) / System.Math.Max(System.Math.Sqrt(gx * gx + gz * gz), 0.00035);
        if (away >= RangeFoot + RangeWander) return 0;
        away += _form.At(x, z, 330, 102) * RangeWander;
        double range = 1 - SmoothStep(RangeCore, RangeFoot, away);
        if (range <= 0) return 0;
        return there * range * (1 - RangePass * SmoothStep(0.22, 0.6, _form.At(x, z, 380, 103)));
    }

    /// <summary>
    /// Wie sehr hier Gebirge ist (0 bis 1), samt den Gegenden mit Hochgebirge; im Meer 0. Billig (gut ein Dutzend Rauschwerte), für alles, was
    /// sich an Gebirgszüge halten soll, etwa Erzfelder.
    /// </summary>
    public double MountainAt(int x, int z)
    {
        double inland = FormInland(Continent(x, z));
        if (inland <= 0) return 0;
        double range = MountainRegion(x, z);
        var (kind, weight) = FormRegion(x, z);
        if (kind == LandformKind.Alpine) range += (1 - range) * weight;
        return range * inland;
    }

    /// <summary>Gewöhnliches Land: Hügel, Bergrücken und Stufen; <paramref name="c"/> ist der Wert des Kontinentrauschens.</summary>
    private double CommonRelief(int x, int z, double c)
    {
        double h = _hills.Fbm(x / 220.0, z / 220.0, 4);
        double d = _detail.Noise(x / 24.0, z / 24.0);
        double baseHeight = Sea + 8 + c * 38;
        double hillAmplitude = 10 + System.Math.Max(0, c) * 34;
        double height = baseHeight + h * hillAmplitude + d * 2.5;

        // Landesinneres: an der Küste 0, weiter drin 1
        double inland = SmoothStep(-0.2, 0.05, c);
        if (inland <= 0) return height;
        // Hügelland: eigene Hügel, je nach Gegend stärker
        double hillRegion = SmoothStep(-0.25, 0.3, _relief.Noise(x / 700.0, 1.7, z / 700.0));
        double hills = (_relief.Fbm(x / 150.0, z / 150.0, 4) + 0.15) * HillExtra * (0.5 + 0.5 * hillRegion);
        // Berge: Grate aus gefaltetem Rauschen, nur in Berggegenden
        double mountainRegion = MountainRegion(x, z);
        double mountains = 0;
        if (mountainRegion > 0)
        {
            double ridge = 1 - System.Math.Abs(_relief.Fbm(x / 260.0 + 40.5, z / 260.0 - 12.25, 4) * 1.6);
            ridge = System.Math.Clamp(ridge, 0, 1);
            mountains = mountainRegion * (MountainBase + MountainRidge * ridge * ridge * ridge);
            // Felsnasen: zerklüftete Buckel auf den Graten, damit Berge felsig statt glatt wirken
            double crag = _relief.Noise(x / 14.0, 9.1, z / 14.0) + Block(x, z, 5, 92) * 0.16;
            mountains += mountainRegion * System.Math.Max(0, crag) * CragHeight * (0.3 + ridge);
        }
        height += (hills + mountains) * inland;

        // Stufen: oberhalb von 6 Blöcken über dem Meer in manchen Gegenden flache Absätze mit steilen Kanten
        double above = height - Sea;
        double terrace = SmoothStep(-0.1, 0.25, _relief.Noise(x / 320.0, 3.3, z / 320.0)) * SmoothStep(6, 16, above) * inland;
        if (terrace > 0)
        {
            double k = TerraceStep, f = above / k - System.Math.Floor(above / k);
            double stepped = (System.Math.Floor(above / k) + System.Math.Pow(f, 6)) * k;
            height = Sea + above + (stepped - above) * terrace * 0.9 * Unbroken(x, z);
        }
        return height;
    }

    /// <summary>Ab dieser Höhe über dem Meer liegt der Fels offen, im Hochgebirge schon um so viel tiefer.</summary>
    public const double BareHeight = 80, AlpineBare = 24;

    /// <summary>
    /// Teil 16: Liegt an dieser Säule der Fels offen (Felswand, steiler Hang, Gipfel)? <paramref name="drop"/> ist der größte
    /// Höhenunterschied zu den vier Nachbarn.
    /// </summary>
    public bool IsBareRock(int x, int z, int h, int drop)
    {
        if (h <= Sea + 2) return false;
        if (drop >= BareDrop) return !GrassyRim(x, z, h);
        if (h < Sea + BareHeight - AlpineBare - 26) return false;
        // Im Hochgebirge beginnt der Fels tiefer, sonst wären die Grate bis oben bewaldet und nicht als Grate zu erkennen
        var (form, weight) = FormRegion(x, z);
        double alpine = form == LandformKind.Alpine ? weight : 0;
        // Teil 22: hoch oben liegt der Fels offen, nur auf ganz flachen Absätzen hält sich noch Gras (bis 30 Blöcke höher)
        double high = h - Sea - BareHeight + AlpineBare * alpine - _detail.Noise(x / 30.0, 7.7, z / 30.0) * 10;
        return high > 0 && (drop >= 1 || high > 30) || drop >= 2 && high > -16 * alpine;
    }

    /// <summary>Teil 16: größter Höhenunterschied einer Säule zu ihren vier Nachbarn.</summary>
    public int DropAt(int x, int z, int h) =>
        System.Math.Max(System.Math.Max(h - SurfaceHeight(x + 1, z), h - SurfaceHeight(x - 1, z)),
                        System.Math.Max(h - SurfaceHeight(x, z + 1), h - SurfaceHeight(x, z - 1)));

    /// <summary>Rechnet den Boden einer Säule (Höhe und Wasserspiegel); gelesen wird er über <see cref="GroundAt"/>.</summary>
    private Ground ComputeGround(int x, int z)
    {
        double height = DryHeight(x, z, out int water);
        Lakes(x, z, ref height, ref water);
        return MakeGround(height, water);
    }

    private static Ground MakeGround(double height, int water) =>
        new((short)System.Math.Clamp((int)System.Math.Round(height), 4, WorldConstants.WorldHeight - 24), (short)water);

    /// <summary>
    /// Boden einer Säule, als gäbe es keine Seen im Land. Für weit verstreute Stichproben, die Seen ohnehin ausschließen: jede käme sonst in
    /// ein neues Gitterfeld, dessen Seen erst gesucht werden müssten.
    /// </summary>
    public Ground GroundWithoutLakes(int x, int z) => MakeGround(DryHeight(x, z, out int water), water);

    /// <summary>
    /// Höhe des Landes mit Flüssen, Sumpf und Simsen, aber ohne Seen im Land. Hängt nur von der Säule selbst ab: Seen dürfen damit ihre
    /// ganze Umgebung abtasten, ohne sich gegenseitig zu brauchen.
    /// </summary>
    private double DryHeight(int x, int z) => DryHeight(x, z, out _);

    /// <summary>Wie oben; <paramref name="water"/>: Höhe des obersten Wasserblocks, Meereshöhe oder am Bach und im Einsturztrichter dessen Spiegel.</summary>
    private double DryHeight(int x, int z, out int water)
    {
        var near = SlopeTileAt(FloorDiv(x, MarkCell), FloorDiv(z, MarkCell));
        double height = DryNatural(x, z, out water, near: near);
        if (SinkholeAt(x, z) is { } hole) return Sunk(x, z, hole, height, ref water);
        return SlopeMarkAt(x, z, near.Site) is { } mark ? Marked(x, z, mark, height, ref water) : height;
    }

    /// <summary>Wie <see cref="DryHeight(int, int, out int)"/>, aber ohne Einsturztrichter und Merkmale am Hang: Danach suchen sie sich ihren Platz.</summary>
    /// <param name="banks">Mit Absätzen am Hang (<see cref="Banked"/>) und Frostboden; ohne sie ist es billiger und gut genug für die Steigung und für weite Sicht.</param>
    /// <param name="dunes">Mit Dünen; ohne sie, um zu fragen, ob sie dort überhaupt liegen können (<see cref="DuneFlat"/>).</param>
    private double DryNatural(int x, int z, out int water, bool banks = true, bool dunes = true, SlopeTile? near = null)
    {
        double height = dunes ? RawHeight(x, z, out double ledges) : BareRelief(x, z, out ledges), raw = height, form = 1 - ledges;
        ledges *= ledges; // zum Rand einer Landform hin: deren Wände haben eigene Absätze, zweierlei Stufen übereinander ergäben Kessel
        var river = RiverAt(x, z);
        water = Sea;
        if (river.Edge < 0 && (river.Level > Sea || height > Sea - 4))
        {
            water = river.Level;
            double bed = river.Level - RiverDepth(river);
            return river.Level > Sea ? bed : System.Math.Min(height, bed);
        }
        if (height > river.Level + 1 && RiverValley(x, z, river, height, out double low))
        {
            height = low;
            // wo ein Fluss eine Hochfläche durchschneidet, bekommen die Talwände Simse, sonst wären sie glatte Rampen
            if (form > 0) ledges = System.Math.Max(ledges, SmoothStep(2, 10, raw - height));
        }

        // Sumpf: flaches Land knapp über dem Wasser, dazwischen Tümpel
        if (height > Sea - 3 && height < Sea + 7)
        {
            double f = Wetness(x, z) * System.Math.Clamp((Sea + 7 - height) / 4, 0, 1);
            if (f > 0) f *= 1 - MarshAt(x, z); // große Sümpfe haben ihre eigenen Tümpel und Wasserarme
            if (f > 0)
            {
                double target = _swamp.Noise(x / 9.0, 4.4, z / 9.0) > 0.22 ? Sea - 1 : Sea + 1;
                height += (target - height) * f;
            }
        }
        double bold = 0; // so weit prägen die Simse des Hochlands den Hang schon
        if (ledges > 0) height = Ledges(x, z, height, raw, ledges, form, out bold);
        if (banks && river.Edge > BankRiver)
        {
            height = Banked(x, z, height, (1 - bold) * SmoothStep(BankRiver, BankRiverFull, river.Edge), near, out double mean);
            height += FrostHeave(x, z, height, mean);
        }
        if (river.High) RiverBank(x, z, river, ref height, ref water);
        return height;
    }

    /// <summary>
    /// Wo Stufen und Simse durchgehen (1) und wo sie auf einige Blöcke zu einem Hang verfallen (0): durch diese Breschen kommt man zu Fuß
    /// hinauf und aus Mulden wieder heraus. Ganz verschwinden die Kessel im gewöhnlichen Land damit nicht (etwa einer je Quadratkilometer).
    /// </summary>
    private double Unbroken(int x, int z) => 1 - SmoothStep(0.12, 0.4, _form.At(x, z, 48, 6));

    /// <summary>Teil 22: Höhe der Simse (Mittel; je Gegend ± 2) und ab welcher Höhe über dem Meer das Land sie bekommt (vorläufig von Claude).</summary>
    public const double LedgeStep = 7, LedgeFrom = 20, LedgeFull = 40;

    /// <summary>
    /// Grafik-Plan, Teil 22 (dritter Vergleich mit Vintage Story: Berghänge und Talwände waren glatte Rampen ohne Simse): in hohem Land
    /// treppt sich der Hang in Felsbänder mit flachen Absätzen. Die Absätze liegen nicht auf einer Höhenlinie, sondern wandern und
    /// brechen ab (Rauschen auf der Stufenhöhe). Auf flachem Land ändert es kaum etwas, an steilen Hängen entstehen Wände mit Simsen,
    /// auf denen Gras wächst.
    /// </summary>
    /// <param name="strength">So stark gelten sie hier: in ihren Breschen und darunter nicht.</param>
    private double Ledges(int x, int z, double height, double raw, double share, double form, out double strength)
    {
        strength = share * SmoothStep(LedgeFrom, LedgeFull, raw - Sea) * SmoothStep(Sea + 4, Sea + 10, height);
        if (strength <= 0) return height;
        strength *= Unbroken(x, z);
        double k = (LedgeStep + _relief.Noise(x / 150.0, 12.7, z / 150.0) * 2.5) * (1 + 0.8 * form); // in Tafelland höhere Wände, breitere Absätze
        double jitter = _relief.Noise(x / 45.0, 13.9, z / 45.0) * k * 0.6 + _detail.Noise(x / 9.0, 14.3, z / 9.0) * 1.2;
        // der Fels bricht in Quadern: Auf jedem liegt die Kante etwas höher oder tiefer, die Absätze selbst bleiben eben (Tafeln haben schon ihre eigenen, siehe Chunky)
        double crag = Crag(x, z, 94) * 1.7 * (1 - form);
        height += crag;
        // die Stufen sind ungleich hoch: eine Welle streckt und staucht sie, sonst läge am Hang Absatz über Absatz im selben Abstand
        double m = (height - Sea + jitter) / k, uneven = m + 0.2 * System.Math.Sin(m * 2.3 + 0.7), f = uneven - System.Math.Floor(uneven);
        double sink = (f - f * f * f * f) * k / (1 + 0.46 * System.Math.Cos(m * 2.3 + 0.7));
        return height - crag * (1 - strength * 0.9) - sink * strength * 0.9;
    }
}
