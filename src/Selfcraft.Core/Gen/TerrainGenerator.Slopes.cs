using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Was einen Hang unterbricht: Hangrutsch, Felsnase, Geröllfeld, Rinne; in der Tundra auf flachem Grund eine nasse und eine verschneite Mulde.</summary>
public enum SlopeMarkKind : byte { Slide, Spur, Rubble, Gully, Pool, SnowHollow }

/// <summary>Ein Merkmal am Hang: Mitte, Richtung hangabwärts (Länge 1), Steigung, Höhe in der Mitte, halbe Länge hangabwärts, halbe Breite und Tiefe (bei der Felsnase Höhe über dem Hang).</summary>
public sealed record SlopeMark(SlopeMarkKind Kind, int X, int Z, double DownX, double DownZ, double Steep, double Height, double Long, double Wide, double Deep);

/// <summary>
/// Hänge: Eine gleichmäßige Steigung gäbe im Blockraster eine Treppe aus lauter einen Block hohen, gleich tiefen Stufen. Darum wechseln breite Absätze mit Kanten von zwei bis sechs Blöcken
/// (<see cref="Banked"/>), dazwischen bleiben Breschen, in denen man ohne Graben hinaufkommt, und einzelne Merkmale (<see cref="SlopeMark"/>) brechen den Hang im Großen.
/// </summary>
public sealed partial class TerrainGenerator
{
    // ---------------- Absätze und Kanten ----------------

    /// <summary>
    /// Höhen der Stufen von unten nach oben, danach von vorn (vorläufig): bewachsene von zwei Blöcken und Kanten ab vier, an denen Erde und Fels offen liegen. Dazwischen nichts, denn an einer
    /// Kante, die mal zwei, mal drei Blöcke misst, stehen einzelne Felspfosten im Gras.
    /// </summary>
    private static readonly double[] BankSteps = [2, 5, 2, 4.5, 6.5, 2, 5, 2.2, 6, 2];
    private static readonly double BankPeriod = BankSteps.Sum();

    /// <summary>Ab dieser Höhe über dem Meer beginnen die Absätze, ab der zweiten gelten sie ganz; am Fluss ab diesem Abstand vom Rand.</summary>
    private const double BankFrom = 2, BankFull = 6, BankRiver = 3, BankRiverFull = 12;

    /// <summary>
    /// So viel seltener sind in einer Landform die Felskanten und die bewachsenen Kanten von zwei Blöcken: Rundhügel bleiben ohne Wände, Tafelberge haben eigene Stufen und kaum Platz für
    /// weitere, ohne dass Kessel entstehen.
    /// </summary>
    private static (double Rock, double Green) BankForm(LandformKind kind) => kind switch
    {
        LandformKind.Common or LandformKind.Alpine => (0, 0), // im Hochgebirge sind die Absätze stattdessen niedriger
        LandformKind.Rolling => (1.2, 0),
        LandformKind.Plain => (1.2, 0.4),
        LandformKind.Canyon => (0.4, 0),
        _ => (0.9, 0.9),
    };

    /// <summary>Ab dieser Steigung (Blöcke je Block) beginnen die Absätze, ab der zweiten gelten sie ganz: Ebenen und sanftes Land bleiben, wie sie sind.</summary>
    private const double BankGentle = 0.13, BankSteep = 0.28;

    /// <summary>
    /// Wo die Kanten hart sind (1) und wo der Hang durchbricht (0). Die Breschen sind Streifen von rund zehn Blöcken alle zwanzig bis dreißig: Dort folgt auf jeden Tritt eine kurze Treppe
    /// aus einzelnen Blöcken statt einer Kante, und es geht zu Fuß hinauf.
    /// </summary>
    /// <param name="fine">Feines Rauschen, das die Ränder ausfranst.</param>
    /// <param name="broad">Das weite Rauschen, nach dem die Absätze wandern: An seiner Nulllinie liegt eine zweite Schar von Breschen quer zur ersten, sonst endete mancher Weg am nächsten Absatz.</param>
    /// <param name="rare">So viel seltener als im gewöhnlichen Land (<see cref="BankForm"/>), für hohe und für niedrige Kanten.</param>
    private (double Rock, double Green) BankHolds(int x, int z, double fine, double broad, (double Rock, double Green) rare)
    {
        double strip = System.Math.Abs(_form.At(x, z, 52, 180) + fine * 0.18), cross = SmoothStep(0.018, 0.05, System.Math.Abs(broad + fine * 0.14));
        return (SmoothStep(0.028, 0.063, strip - rare.Rock * 0.35) * cross, SmoothStep(0.028, 0.063, strip - rare.Green * 0.35) * cross);
    }

    /// <summary>Zieht die Höhe auf Absätze, nur am Hang. Im Mittel wird das Land dadurch weder höher noch tiefer.</summary>
    /// <param name="mean">Jahresmittel der Gegend, sehr warm, wo die Frage nicht lohnt.</param>
    /// <param name="near">Das Stück Land um die Säule, wenn es schon bekannt ist.</param>
    private double Banked(int x, int z, double height, double share, SlopeTile? near, out double mean)
    {
        mean = 99;
        if (height <= Sea + BankFrom) return height;
        // die Werte springen von Feld zu Feld: an einer vom Rauschen verschobenen Stelle gelesen, sonst stünden deren Ränder als gerade Kanten im Land
        double fine = _form.At(x, z, 13, 183);
        var land = SlopeFieldAt(x + (int)(fine * 12), z - (int)(fine * 12), near);
        if (MeanTemperature is not null) mean = land.Mean;
        if ((share *= land.Banks * SmoothStep(Sea + BankFrom, Sea + BankFull, height)) <= 0) return height;
        // Firn glättet die Stufen
        if (Sea + SnowLine(mean) is var line && height > line - 8 && (share *= 1 - SmoothStep(line - 8, line + 4, height)) <= 0) return height;
        // im Großen wandern die Absätze am Hang auf und ab, im Kleinen bricht ihre Kante in Brocken
        double broad = _form.At(x, z, 61, 182), wander = broad * 4.5 + fine * 1.1;
        var (rock, green) = BankHolds(x, z, fine, broad, (land.Rock, land.Green));
        if (rock > 0) wander += Block(x, z, 5, 184) * 0.4 * rock; // in den Breschen nicht: Dort stünde sonst mancher Quader als Pfosten im Gras
        double m = height + wander, up = m - System.Math.Floor(m / BankPeriod) * BankPeriod;
        int i = 0;
        while (up >= BankSteps[i]) up -= BankSteps[i++];
        double k = BankSteps[i], f = up / k, soft = f + (f * f * f - f) * land.Soft, hard = f * f;
        double holds = k > 3 ? rock * SmoothStep(3.6, 4.2, k * share) : green; // lieber keine Kante als eine, die mal zwei, mal drei Blöcke misst
        hard *= hard;
        hard *= hard;
        hard *= hard;
        // abgezogen wird auch das Mittel der Kurve: f³ liegt im Mittel um 1/4 unter der Geraden, f¹⁶ um 15/34
        double low = 0.25 * land.Soft;
        return height - (f - soft - (hard - soft) * holds - low - (15 / 34.0 - low) * holds) * k * share;
    }

    /// <summary>
    /// Rinnen und Rücken: Im Abstand von einigen Dutzend Blöcken greift der Hang vor und zurück. So weit (Blöcke) ist die Stelle verschoben, deren Höhe gilt; wo das Rauschen durch null geht,
    /// knickt die Verschiebung, und im Hang steht eine Kerbe statt einer Welle.
    /// </summary>
    private double Furrowed(int x, int z, int salt) => (System.Math.Abs(_form.At(x, z, 47, salt)) - 0.3) * 20;

    // ---------------- Felder ----------------

    /// <summary>Was am Hang nur langsam wechselt, je Feld von <see cref="SlopeCell"/> Blöcken: wie sehr Absätze gelten, wie selten Felskanten und bewachsene Kanten sind, wie weit die Kurve in den Breschen gebogen sein darf, ohne dass eine Kante entsteht, das Jahresmittel und wie flach es für Dünen ist (1 = eben genug, 0 = zu steil).</summary>
    private readonly record struct SlopeField(float Banks, float Rock, float Green, float Soft, float Mean, float Flat);

    /// <summary>Bis zu dieser Höhe über dem Meer können in einem Feld noch Dünen liegen, auch wenn seine Ecke schon darüber steht.</summary>
    private const double DuneTop = DuneCeiling + 26;

    private const int SlopeCell = 16, SlopeCells = MarkCell / SlopeCell;

    /// <summary>Ein Stück Land von <see cref="MarkCell"/> Blöcken: sein Merkmal und seine Felder, jedes erst gerechnet, wenn jemand danach fragt.</summary>
    private sealed class SlopeTile(int cx, int cz, MarkSite site)
    {
        public readonly int Cx = cx, Cz = cz;
        public readonly MarkSite Site = site;
        public readonly object?[] Fields = new object?[SlopeCells * SlopeCells]; // SlopeField, verpackt: So schreibt ein zweiter Thread nie halbe Werte
    }

    private readonly RecentCells<(int, int), SlopeTile> _slopeTiles = new(4096);
    private readonly RecentCells<(int, int), SlopeNode> _slopeNodes = new(8192);

    private SlopeTile SlopeTileAt(int cx, int cz) => _slopeTiles.TryGet((cx, cz), out var known) ? known : _slopeTiles.Keep((cx, cz), new SlopeTile(cx, cz, PlaceMark(cx, cz)));

    private SlopeField SlopeFieldAt(int x, int z, SlopeTile? near)
    {
        int tx = FloorDiv(x, MarkCell), tz = FloorDiv(z, MarkCell);
        var tile = near is not null && near.Cx == tx && near.Cz == tz ? near : SlopeTileAt(tx, tz);
        int cx = FloorDiv(x, SlopeCell), cz = FloorDiv(z, SlopeCell);
        ref object? field = ref tile.Fields[(cz & SlopeCells - 1) * SlopeCells + (cx & SlopeCells - 1)];
        return (SlopeField)(Volatile.Read(ref field) ?? (field = MakeSlopeField(cx, cz)));
    }

    /// <summary>Steigung eines Felds aus der Höhe ohne Absätze an seinen Ecken, dazu, was Dünen dort von den Absätzen übrig lassen und wie selten die Landform harte Kanten macht.</summary>
    private SlopeField MakeSlopeField(int cx, int cz)
    {
        var (a, b, c, d) = (SlopeNodeAt(cx, cz), SlopeNodeAt(cx + 1, cz), SlopeNodeAt(cx, cz + 1), SlopeNodeAt(cx + 1, cz + 1));
        double gx = (b.Height - a.Height + d.Height - c.Height) / (2 * SlopeCell), gz = (c.Height - a.Height + d.Height - b.Height) / (2 * SlopeCell);
        double steep = System.Math.Sqrt(gx * gx + gz * gz), banks = SmoothStep(BankGentle, BankSteep, steep) * System.Math.Min(System.Math.Min(a.Banks, b.Banks), System.Math.Min(c.Banks, d.Banks));
        double flat = 1 - SmoothStep(DuneGentle, DuneSteep, steep), dune = System.Math.Max(System.Math.Max(a.Dune, b.Dune), System.Math.Max(c.Dune, d.Dune));
        banks *= 1 - SmoothStep(0, 0.06, dune * flat); // Sand hielte an Kanten nicht
        // f³ steigt am Ende dreimal so steil wie der Hang: so viel davon, dass es ungefähr ein Block je Block bleibt
        return new((float)banks, (a.Rock + b.Rock + c.Rock + d.Rock) / 4, (a.Green + b.Green + c.Green + d.Green) / 4, (float)System.Math.Clamp((1 / System.Math.Max(steep, 0.1) - 0.7) / 2, 0, 1), (a.Mean + b.Mean + c.Mean + d.Mean) / 4, (float)flat);
    }

    /// <summary>Bis zu dieser Steigung des Lands liegt Sand in voller Höhe, ab der zweiten gar nicht mehr: Am steilen Hang hielte sich keine Düne.</summary>
    private const double DuneGentle = 0.3, DuneSteep = 0.45;

    /// <summary>Wie eben das Land für eine Düne ist (0 bis 1), weich zwischen den Feldern; im zu steilen Feld selbst überall null, denn dort stehen die Kanten.</summary>
    private double DuneFlat(int x, int z)
    {
        double u = (x + 0.5) / SlopeCell - 0.5, v = (z + 0.5) / SlopeCell - 0.5;
        int cx = (int)System.Math.Floor(u), cz = (int)System.Math.Floor(v);
        (u, v) = (u - cx, v - cz);
        double At(int i, int k) => SlopeFieldAt((cx + i) * SlopeCell, (cz + k) * SlopeCell, null).Flat;
        return System.Math.Max(0, ((At(0, 0) * (1 - u) + At(1, 0) * u) * (1 - v) + (At(0, 1) * (1 - u) + At(1, 1) * u) * v) * 2 - 1);
    }

    private readonly record struct SlopeNode(float Height, float Banks, float Rock, float Green, float Mean, float Dune);

    private SlopeNode SlopeNodeAt(int cx, int cz)
    {
        if (_slopeNodes.TryGet((cx, cz), out var known)) return known;
        int x = cx * SlopeCell, z = cz * SlopeCell;
        double height = DryNatural(x, z, out _, banks: false, dunes: false);
        var (kind, weight) = LandformAt(x, z);
        var (rock, green) = BankForm(kind);
        // Türme und Nadeln haben ihre eigene Form, und im Hochgebirge staute ein Absatz quer in der Mulde einen Kessel
        double share = kind is LandformKind.Karst or LandformKind.Needles ? 1 - weight : kind is LandformKind.Alpine ? 1 - 0.7 * weight : 1, mean = 0, dune = 0;
        if (MeanTemperature is not null)
        {
            (mean, double dry) = Zone(x, z);
            if (dry > DuneFrom) dune = DuneField(x, z, dry) * (1 - SmoothStep(Sea + DuneTop, Sea + DuneTop + 12, height));
        }
        return _slopeNodes.Keep((cx, cz), new((float)height, (float)share, (float)(weight * rock), (float)(weight * green), (float)mean, (float)dune));
    }

    // ---------------- Frostboden ----------------

    /// <summary>In so viel der Tundra hebt der Frost den Boden: Bülten (Buckel von zwei, drei Blöcken Breite) und Ringwälle um die Frostpolygone, jedes in eigenen Feldern.</summary>
    private const double HummockField = 0.02, PolygonField = 0.2;

    /// <summary>Was der Frost dem Boden der Tundra dazugibt: nirgends mehr als einen Block, man geht darüber hinweg.</summary>
    private double FrostHeave(int x, int z, double height, double mean)
    {
        if (mean >= TundraFrom || height < Sea + 2.5) return 0;
        double cold = SmoothStep(TundraFrom, TundraFull, mean);
        if (cold <= 0.3) return 0;
        double field = _form.At(x, z, 88, 195);
        if (field > HummockField) return Block(x, z, 3, 197) > 0.85 - 0.75 * SmoothStep(HummockField, 0.4, field) * cold ? 0.9 : 0;
        return field < -PolygonField && StoneRing(x, z) ? 0.8 : 0;
    }

    // ---------------- Merkmale ----------------

    /// <summary>Kantenlänge der Felder, von denen jedes höchstens ein Merkmal trägt, wie viele es versuchen, und so weit reicht es höchstens von seiner Mitte.</summary>
    private const int MarkCell = 64;
    private const double MarkShare = 0.9, MarkReach = 30;

    /// <summary>Platz für ein Merkmal: Mitte und Reichweite kommen aus Würfen allein; ob und was dort liegt, wird erst gerechnet, wenn jemand nach einer Säule darin fragt.</summary>
    private sealed class MarkSite(int x, int z, double size, double reach)
    {
        public readonly int X = x, Z = z;
        public readonly double Size = size, Reach = reach;
        private SlopeMark? _mark;
        private volatile bool _known;

        /// <summary>Das Merkmal; fragen zwei zugleich, rechnen beide dasselbe.</summary>
        public SlopeMark? Mark(TerrainGenerator gen)
        {
            if (_known) return _mark;
            _mark = gen.FindSlopeMark(this);
            _known = true;
            return _mark;
        }
    }

    private MarkSite PlaceMark(int cx, int cz)
    {
        double Roll(int k) => Hashing.Unit(Seed + 9761, cx, k, cz);
        double size = Roll(0), reach = Roll(1) < MarkShare ? MarkReach - 13 + 13 * size : 0;
        int room = MarkCell - 2 * (int)System.Math.Ceiling(MarkReach - 13 + 13 * size);
        return new(cx * MarkCell + (MarkCell - room) / 2 + (int)(Roll(2) * room), cz * MarkCell + (MarkCell - room) / 2 + (int)(Roll(3) * room), size, reach);
    }

    /// <summary>Das Merkmal, das diese Säule berührt, null ohne.</summary>
    public SlopeMark? SlopeMarkAt(int x, int z) => SlopeMarkAt(x, z, MarkOf(FloorDiv(x, MarkCell), FloorDiv(z, MarkCell)));

    private SlopeMark? SlopeMarkAt(int x, int z, MarkSite site)
    {
        double dx = x - site.X, dz = z - site.Z;
        return dx * dx + dz * dz < site.Reach * site.Reach ? site.Mark(this) : null;
    }

    /// <summary>Liegt höchstens <paramref name="range"/> Blöcke entfernt eine nasse Mulde? Seen halten Abstand: Ihre Böschung könnte deren Ufer anschneiden.</summary>
    private bool PoolNear(int x, int z, int range)
    {
        if (MeanTemperature is null || Zone(x, z).Mean > TundraFrom) return false;
        for (int cz = FloorDiv(z - range, MarkCell); cz <= FloorDiv(z + range, MarkCell); cz++)
        for (int cx = FloorDiv(x - range, MarkCell); cx <= FloorDiv(x + range, MarkCell); cx++)
            if (MarkOf(cx, cz) is { Reach: > 0 } site && System.Math.Abs(site.X - x) < range + site.Reach && System.Math.Abs(site.Z - z) < range + site.Reach && site.Mark(this) is { Kind: SlopeMarkKind.Pool }) return true;
        return false;
    }

    private MarkSite MarkOf(int cx, int cz) => SlopeTileAt(cx, cz).Site;

    private SlopeMark? FindSlopeMark(MarkSite site)
    {
        const int probe = 7;
        int x = site.X, z = site.Z;
        double size = site.Size, kind = Hashing.Unit(Seed + 9762, x, 1, z), broad = Hashing.Unit(Seed + 9762, x, 2, z);
        if (RiverValue(x, z) < RiverClear + site.Reach * 0.5 || SinkholeNear(x, z, (int)MarkReach)) return null;
        double h = DryNatural(x, z, out _);
        if (h < Sea + 6 || MeanTemperature is not null && Zone(x, z).Dry is > DuneFrom and var dry && h < Sea + DuneTop && DuneField(x, z, dry) * DuneFlat(x, z) > 0) return null; // nicht im Sand
        double east = DryNatural(x + probe, z, out _), west = DryNatural(x - probe, z, out _), south = DryNatural(x, z + probe, out _), north = DryNatural(x, z - probe, out _);
        double gx = (west - east) / (2 * probe), gz = (north - south) / (2 * probe), steep = System.Math.Sqrt(gx * gx + gz * gz);
        bool cold = MeanTemperature is not null && Zone(x, z).Mean < (TundraFrom + TundraFull) / 2;
        if (steep < 0.14)
        {
            double low = System.Math.Min(h, System.Math.Min(System.Math.Min(east, west), System.Math.Min(south, north))), high = System.Math.Max(h, System.Math.Max(System.Math.Max(east, west), System.Math.Max(south, north)));
            if (!cold || high - low > 3 || kind > 0.85 || IsSwamp(x, z, (int)h)) return null;
            return new(kind < 0.45 ? SlopeMarkKind.Pool : SlopeMarkKind.SnowHollow, x, z, 1, 0, steep, System.Math.Floor(low), 5 + size * 6, (5 + size * 6) * (0.6 + 0.4 * broad), 1.2 + size);
        }
        if (steep > 1.7) return null;
        var (ux, uz) = (gx / steep, gz / steep);
        if (steep < 0.3) return cold || kind < 0.3 ? new(SlopeMarkKind.Rubble, x, z, ux, uz, steep, h, 10 + size * 11, 6 + broad * 7, 1) : null;
        if (cold && kind < 0.35 || kind >= 0.86) return new(SlopeMarkKind.Rubble, x, z, ux, uz, steep, h, 10 + size * 12, 6 + broad * 8, 1);
        if (kind < 0.32 && steep < 1.1) return new(SlopeMarkKind.Slide, x, z, ux, uz, steep, h, 12 + size * 11, 7 + broad * 6, 2.6 + size * 2);
        if (kind < 0.6 || steep <= 0.4)
        {
            double reach = 15 + size * 12;
            return new(SlopeMarkKind.Gully, x, z, ux, uz, steep, h, reach, 2.6 + broad * 2.2, System.Math.Min(2 + size * 1.6, steep * reach * 0.25)); // flacher als der Hang fällt, sonst läge unten eine Grube
        }
        return new(SlopeMarkKind.Spur, x, z, ux, uz, steep, h, System.Math.Min(9, 4.5 / steep + size * 3), 5 + broad * 5, 0);
    }

    /// <summary>Lage im Merkmal: hangabwärts und quer dazu, beides gebogen und ausgefranst, damit kein Oval im Hang liegt.</summary>
    private (double Down, double Side) InMark(int x, int z, SlopeMark mark)
    {
        double dx = x - mark.X, dz = z - mark.Z, wave = _form.At(x, z, 19, 185) * 3.5, nick = _form.At(x, z, 7, 186) * 1.3;
        return (dx * mark.DownX + dz * mark.DownZ + nick, dz * mark.DownX - dx * mark.DownZ + wave + nick);
    }

    /// <summary>Höhe des Hangs mit seinem Merkmal; <paramref name="water"/> wird nur in der nassen Mulde anders.</summary>
    private double Marked(int x, int z, SlopeMark mark, double height, ref int water)
    {
        var (down, side) = InMark(x, z, mark);
        double t = down / mark.Long, s = System.Math.Abs(side) / mark.Wide;
        switch (mark.Kind)
        {
            case SlopeMarkKind.Slide:
            {
                // oben die Abrisskante, darunter die flachere, bucklige Rutschmasse, unten ihr Wulst
                double wide = s / (0.75 + 0.35 * SmoothStep(-1, 0.6, t));
                if (wide >= 1 || t <= -1 || t >= 1) return height;
                double body = t < 0.62 ? Mix(-mark.Deep, mark.Deep * 0.55, (t + 1) / 1.62) : mark.Deep * 0.55 * (1 - (t - 0.62) / 0.38);
                return height + (body + Block(x, z, 4, 186) * 0.7) * (1 - wide * wide * wide * wide);
            }
            case SlopeMarkKind.Gully:
            {
                double w = s / (0.7 + 0.5 * SmoothStep(-1, 1, t));
                if (w >= 1 || t <= -1 || t >= 1) return height;
                return height - mark.Deep * (1 - w * w) * SmoothStep(-1, -0.6, t) * (1 - SmoothStep(0.55, 1, t));
            }
            case SlopeMarkKind.Spur:
            {
                // ein Felskopf, der eben aus dem Hang steht: oben flach, vorn und an den Seiten bricht er in Quadern ab
                if (t < -0.2 || t + Crag(x, z, 188) * 0.3 > 0.9 || s + Crag(x, z, 190) * 0.25 + 0.35 * System.Math.Max(0, t) > 0.95) return height;
                return System.Math.Max(height, mark.Height + 0.6 + Block(x, z, 5, 192) * 0.6);
            }
            case SlopeMarkKind.Rubble:
                return RubbleAt(t, s) > 0.25 && Block(x, z, 2, 193) * 0.6 + Block(x, z, 3, 194) * 0.6 > 0.62 ? height + 1 : height;
            default:
            {
                double d = System.Math.Sqrt(t * t + s * s), rim = (d - 1) * System.Math.Min(mark.Long, mark.Wide);
                if (rim >= HollowRim + 4) return height;
                if (mark.Kind == SlopeMarkKind.SnowHollow) return rim >= 0 ? height : System.Math.Min(height, mark.Height - mark.Deep * System.Math.Min(1, -rim / 2));
                // das Ufer liegt nie unter dem Spiegel: Wasser der Erzeugung fließt nicht, es stünde sonst an Luft
                if (rim < HollowRim) water = (int)mark.Height;
                if (rim >= 0) return System.Math.Max(height, mark.Height - System.Math.Max(0, rim - HollowRim));
                return mark.Height - 1 - System.Math.Min(mark.Deep, -rim * 0.5);
            }
        }
    }

    /// <summary>So breit ist der Saum um eine nasse Mulde, der nie unter ihrem Spiegel liegt; breiter als jeder Sprung des Umrisses von Säule zu Säule.</summary>
    private const double HollowRim = 3.5;

    /// <summary>Wie dicht das Geröll hier liegt: in der Mitte des Felds 1, am Rand 0.</summary>
    private static double RubbleAt(double t, double s) => System.Math.Clamp(1.25 - System.Math.Sqrt(t * t + s * s) * 1.25, 0, 1);

    /// <summary>In einer Mulde hält sich der Schnee so viele Blöcke unter der Schneegrenze des freien Lands.</summary>
    private const double HollowSnow = 20;

    /// <summary>Liegt in einer Mulde auf dieser Höhe Schnee (im Mittel des Jahres)?</summary>
    private bool SnowLies(int x, int z, int h) => IsFirn(h + (int)HollowSnow, Zone(x, z).Mean, Fray(x, z));

    // ---------------- Boden ----------------

    /// <summary>Boden in einem Merkmal: im Rutsch offene Erde und Kies, in der Rinne Kies, im Geröllfeld Kies und Stein, in der Mulde Schlamm oder Schnee.</summary>
    private void MarkGround(int x, int z, int h, int drop, ref ushort top, ref ushort under, ref int deep, bool firn)
    {
        if (!Soil.IsGrass(top) && top is not (BlockIds.MossGround or BlockIds.LichenGround or BlockIds.Gravel) || SlopeMarkAt(x, z) is not { } mark) return;
        var (down, side) = InMark(x, z, mark);
        double t = down / mark.Long, s = System.Math.Abs(side) / mark.Wide, patch = Patch(x, z, 231.4), grain = Hashing.Unit(Seed + 9763, x, 0, z);
        switch (mark.Kind)
        {
            case SlopeMarkKind.Slide when t is > -1 and < 0.8 && s < 1:
                double open = (1 - s * s) * (1 - SmoothStep(-0.2, 0.8, t));
                if (patch > open * 0.9) return;
                top = grain < 0.25 + 0.4 * (1 - patch) * SmoothStep(-0.5, 0.4, t) ? BlockIds.Gravel : Soil.Dirt(SoilTier(x, z, h));
                break;
            case SlopeMarkKind.Gully when t is > -0.8 and < 0.95 && s < 0.55 && patch < 0.62:
                top = BlockIds.Gravel;
                break;
            case SlopeMarkKind.Rubble when RubbleAt(t, s) is > 0 and var thick && patch < 0.2 + thick * 0.75:
                (top, under) = (grain < 0.35 + 0.3 * thick || drop > 0 ? BlockIds.Stone : BlockIds.Gravel, BlockIds.Gravel);
                break;
            case SlopeMarkKind.Pool when t * t + s * s < 1.1:
                top = under = patch < 0.5 ? BlockIds.Gravel : Soil.Dirt(2);
                break;
            case SlopeMarkKind.SnowHollow when firn && t * t + s * s < 0.8 + patch * 0.3 && SnowLies(x, z, h):
                (top, under, deep) = (BlockIds.Firn, BlockIds.Firn, 1);
                break;
        }
    }
}
