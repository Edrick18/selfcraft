using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Wo ein Wrack liegt: auf dem Grund, am Strand oder festgefroren auf der Eisdecke, die es nach oben gedrückt hat.</summary>
public enum WreckSeat : byte { SeaFloor, Beach, Ice }

/// <summary>Eine Schiffsart: Maße in Achteln eines Blocks (<see cref="Sculpt"/>), Länge von Heck bis Bug.</summary>
public sealed record ShipForm(string Key, string Name, Epoch Epoch, int Length, int HalfBeam, int Deck, string About)
{
    /// <summary>So hoch steht die Bordwand über dem Deck, und so viel höher ist der Rumpf an den Enden.</summary>
    public int Rail { get; init; } = 6;
    public int Sheer { get; init; } = 6;

    /// <summary>Rumpf überlappend beplankt (Klinker), aus Blech, hinten spitz statt mit flachem Spiegel.</summary>
    public bool Clinker { get; init; }
    public bool Iron { get; init; }
    public bool Pointed { get; init; }

    /// <summary>Völligkeit: klein ist ein flacher Boden mit steilen Seiten.</summary>
    public double Fullness { get; init; } = 0.4;

    /// <summary>Länge der Kajüte vom Heck aus (0: keine) und Masten als Anteil der Länge.</summary>
    public int Cabin { get; init; }
    public double[] Masts { get; init; } = [];
    public int MastHigh { get; init; } = 60;
    public double MastThick { get; init; } = 2.4;

    /// <summary>Die Luke im Deck beginnt bei diesem Anteil der Länge; 0: offenes Boot.</summary>
    public double Hatch { get; init; }

    /// <summary>Halbe Kantenlänge des Bauplans in Blöcken.</summary>
    public int Radius => (Length + 7) / 16 + 4;
}

/// <summary>
/// Begehbare Schiffswracks: fünf Schiffsarten von der Steinzeit bis zur Industrie, Planke für Planke gebaut, dann zerbrochen, auf die Seite gelegt und auf den Grund
/// gesetzt (Meeresboden, Strand, Packeis). Ein Rumpf ist im Plan längs der X-Achse gebaut, der Bug zeigt nach Osten. Zahlen vorläufig.
/// </summary>
public static class ShipWrecks
{
    public const string Prefix = "wreck_";

    private const byte Plank = 1, Frame = 2, Decking = 3, Spar = 4, Sail = 5, Iron = 6, Clay = 7, Cargo = 8;

    public static readonly ShipForm[] Forms =
    [
        new("wreck_boat", "Wrack eines Fischerboots", Epoch.Stone, 88, 17, 7, "Ein kleines offenes Boot mit Ruderbänken, zerschlagen am Ufer oder auf dem Grund. Unter der Heckbank liegt manchmal noch etwas.")
            { Clinker = true, Pointed = true, Rail = 8, Sheer = 9, Fullness = 0.5, Masts = [0.56], MastHigh = 34, MastThick = 1.6 },
        new("wreck_coaster", "Wrack eines Küstenseglers", Epoch.Bronze, 150, 27, 19, "Ein Lastensegler aus der Bronzezeit. In seinem Bauch liegen noch die Krüge der letzten Ladung.")
            { Clinker = true, Pointed = true, Rail = 6, Sheer = 15, Fullness = 0.42, Masts = [0.52], MastHigh = 62, Hatch = 0.3 },
        new("wreck_cog", "Wrack einer Kogge", Epoch.Iron, 190, 33, 23, "Ein bauchiges Handelsschiff mit Achterkastell. Man geht durch die aufgerissene Bordwand in den Laderaum und über die Treppe hinauf in die Kajüte.")
            { Clinker = true, Rail = 8, Sheer = 9, Fullness = 0.3, Cabin = 52, Masts = [0.55], MastHigh = 84, MastThick = 3.2, Hatch = 0.66 },
        new("wreck_galleon", "Wrack einer Galeone", Epoch.Mechanics, 252, 38, 25, "Ein großes Segelschiff mit drei Masten, hohem Heck und breitem Laderaum. In der Kapitänskajüte steht die bessere Kiste.")
            { Rail = 9, Sheer = 12, Fullness = 0.3, Cabin = 70, Masts = [0.34, 0.58, 0.82], MastHigh = 96, MastThick = 3.4, Hatch = 0.44 },
        new("wreck_steamer", "Wrack eines Frachtdampfers", Epoch.Industry, 284, 38, 27, "Ein eiserner Dampfer aus genieteten Platten: Kesselraum, Laderaum, Brücke und ein umgestürzter Schornstein.")
            { Iron = true, Rail = 7, Sheer = 8, Fullness = 0.2, Cabin = 0, Masts = [0.84], MastHigh = 56, MastThick = 2.4, Hatch = 0.68 },
    ];

    public static readonly StructureDef[] Defs = [.. Forms.Select(f => new StructureDef(f.Key, f.Name, f.Epoch, f.Radius, _ => { }) { About = f.About, Plain = true, Bare = true, Calm = true })];

    public static bool Is(string key) => key.StartsWith(Prefix, StringComparison.Ordinal);

    /// <summary>Das Schiff, das in dieser Epoche gesunken ist; die Kupferzeit fährt mit beiden Booten der Nachbarn.</summary>
    public static int FormFor(Epoch epoch, double roll) => epoch switch { Epoch.Stone => 0, Epoch.Copper => roll < 0.5 ? 0 : 1, Epoch.Bronze => 1, Epoch.Iron => 2, Epoch.Mechanics => 3, _ => 4 };

    public static StructureDef DefFor(int form, Epoch epoch, WreckSeat seat) => Defs[form] with
    {
        Epoch = epoch, Up = seat == WreckSeat.Ice ? 30 : 22, Down = 8, Build = c => Build(c, Forms[form], seat),
    };

    // ---------------- Der heile Rumpf ----------------

    /// <summary>Ein Schiff auf dem Stapel: Würfel (x von 0 am Heck, y vom Kiel, z von der Mitte) und die Stellen für Kisten.</summary>
    private sealed class Hull
    {
        public readonly ShipForm Form;
        private readonly Func<int, int, int, int, double> _roll;
        private readonly int _l, _high, _wide;
        private readonly byte[] _cells;
        private readonly int[] _half; // halbe Breite je (x, y), −1 außerhalb

        public readonly List<(int X, int Y, int Z, bool Rich)> Chests = [];

        public const int Before = 10; // so weit ragt Ruder oder Steven über die Enden

        public Hull(ShipForm form, Func<int, int, int, int, double> roll)
        {
            (Form, _roll, _l) = (form, roll, form.Length);
            _high = form.Deck + form.MastHigh + 12;
            _wide = form.HalfBeam + 4;
            _cells = new byte[(_l + 2 * Before) * _high * 2 * _wide];
            _half = new int[_l * Side];
            for (int y = 0; y < Side; y++)
            for (int x = 0; x < _l; x++) _half[y * _l + x] = HalfAt(x, y);
        }

        private int Side => Form.Deck + 70;

        private double Keel(double t)
        {
            double bow = System.Math.Max(0, (t - 0.84) / 0.16), stern = Form.Pointed ? System.Math.Max(0, (0.16 - t) / 0.16) : System.Math.Max(0, (0.1 - t) / 0.1) * 0.5;
            return Form.Deck * 0.8 * (bow * bow + stern * stern);
        }

        /// <summary>Oberkante der Bordwand.</summary>
        public int Gunwale(int x)
        {
            double t = x / (double)_l, far = (t - 0.5) * 2;
            return Form.Deck + Form.Rail + (int)(Form.Sheer * System.Math.Pow(System.Math.Abs(far), 2.4)) + (x < Form.Cabin ? CabinHigh : 0);
        }

        public const int CabinHigh = 19;

        private int HalfAt(int x, int y)
        {
            if (Form.Clinker) y = y / 4 * 4 + 2; // jede Planke steht über der nächsten vor
            double t = (x + 0.5) / _l, keel = Keel(t);
            if (y < keel) return -1;
            double bow = System.Math.Max(0, (t - 0.58) / 0.42), stern = System.Math.Max(0, (0.3 - t) / 0.3);
            double plan = System.Math.Pow(System.Math.Max(0, 1 - System.Math.Pow(bow, Form.Iron ? 2.8 : 2.2)), 0.62);
            plan *= Form.Pointed ? System.Math.Pow(System.Math.Max(0, 1 - System.Math.Pow(stern, 2.3)), 0.6) : 1 - 0.3 * stern * stern;
            double up = System.Math.Clamp((y - keel + 0.6) / (Form.Deck + 2 - keel * 0.5), 0, 1);
            double half = Form.HalfBeam * plan * System.Math.Pow(up, Form.Fullness);
            if (y > Form.Deck) half *= Form.Iron ? 1 : 1 - (y - Form.Deck) * 0.0032; // oben leicht eingezogen
            return (int)System.Math.Round(half);
        }

        public int Half(int x, int y) => x < 0 || x >= _l || y < 0 || y >= Side ? -1 : _half[y * _l + x];

        private int At(int x, int y, int z) =>
            x < -Before || x >= _l + Before || y < 0 || y >= _high || z < -_wide || z >= _wide ? -1 : (y * 2 * _wide + z + _wide) * (_l + 2 * Before) + x + Before;

        public byte this[int x, int y, int z]
        {
            get => At(x, y, z) is >= 0 and var i ? _cells[i] : (byte)0;
            set { if (At(x, y, z) is >= 0 and var i) _cells[i] = value; }
        }

        /// <summary>Alle Würfel der Reihe nach.</summary>
        public void Each(Action<int, int, int, byte> visit)
        {
            int n = 0;
            for (int y = 0; y < _high; y++)
            for (int z = -_wide; z < _wide; z++)
            for (int x = -Before; x < _l + Before; x++, n++)
                if (_cells[n] != 0) visit(x, y, z, _cells[n]);
        }

        private double Roll(int a, int b, int c, int salt) => _roll(a, b, c, salt);

        private void Box(int x0, int y0, int z0, int x1, int y1, int z1, byte stuff)
        {
            for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++)
            for (int x = x0; x <= x1; x++) this[x, y, z] = stuff;
        }

        /// <summary>Spant alle zehn Achtel.</summary>
        private const int Ribs = 10;

        private const int FloorY = 4;

        public void Build()
        {
            Shell();
            Frames();
            Stems();
            Floor();
            if (Form.Hatch > 0) Deck(); else Thwarts();
            if (Form.Cabin > 0) Cabin();
            if (Form.Iron) Engine();
            Load();
            foreach (double at in Form.Masts) Mast((int)(at * _l), at == Form.Masts[^1] ? 9 : 5);
        }

        private byte Skin => Form.Iron ? Iron : Plank;

        private void Shell()
        {
            for (int x = 0; x < _l; x++)
            {
                int top = Gunwale(x);
                for (int y = 0; y <= top; y++)
                {
                    int half = Half(x, y);
                    if (half < 0) continue;
                    // so dick, dass auch unten und an den Enden keine Ritze bleibt
                    int inner = System.Math.Min(half - 1, System.Math.Min(Half(x, y - 1), System.Math.Min(Half(x - 1, y), Half(x + 1, y))));
                    if (x == 0 && !Form.Pointed) inner = -1; // der Spiegel
                    int strake = y / (Form.Iron ? 8 : 4), run = Form.Iron ? 24 : 20, board = (x + strake * 7) / run;
                    for (int side = 0; side < 2; side++)
                    {
                        // fehlende Planken: unten selten, oben oft, und in Flecken; Blech hält länger
                        double high = y / (double)(Form.Deck + Form.Rail), patch = Roll(x / 44, side, strake / 3, 21), miss = (Form.Iron ? 0.05 : 0.07) + 0.2 * high * high + (patch < 0.24 ? 0.4 : 0);
                        bool gone = y >= 3 && Roll(board, strake, side, 22) < miss * (x < Form.Cabin ? 0.5 : 1);
                        bool rail = y >= top - 1;
                        if (gone && !(rail && Roll(x / 30, side, 0, 23) < 0.55)) continue;
                        for (int k = System.Math.Max(inner, -1) + 1; k <= half; k++) this[x, y, side == 0 ? k : -1 - k] = rail ? Frame : Skin;
                    }
                }
            }
        }

        private void Frames()
        {
            for (int x = 6; x < _l - 4; x += Ribs)
                for (int side = 0; side < 2; side++)
                {
                    int top = Gunwale(x) - 1 - (Roll(x, side, 1, 24) < 0.3 ? (int)(Roll(x, side, 2, 24) * 12) : 0), last = -1;
                    for (int y = 1; y <= top; y++)
                    {
                        int half = Half(x, y);
                        if (half < 0) continue;
                        int from = System.Math.Max(0, System.Math.Min(half - 3, last));
                        last = half;
                        for (int w = 0; w < 2; w++)
                            for (int k = from; k < System.Math.Min(half, Half(x + w, y)); k++)
                                if (this[x + w, y, side == 0 ? k : -1 - k] == 0) this[x + w, y, side == 0 ? k : -1 - k] = Form.Iron ? Iron : Frame;
                    }
                }
        }

        private void Stems()
        {
            byte stuff = Form.Iron ? Iron : Frame;
            for (int x = 0; x < _l; x++)
            {
                int keel = (int)Keel((x + 0.5) / _l);
                Box(x, System.Math.Max(0, keel - 1), -1, x, keel + 1, 0, stuff);
            }
            int bow = Gunwale(_l - 1) + (Form.Iron ? 0 : 5);
            for (int y = (int)Keel(0.99); y <= bow; y++) Box(_l - 1, y, -1, _l + (y > Form.Deck ? 1 : 0), y, 0, stuff);
            if (Form.Pointed) for (int y = (int)Keel(0.01); y <= Gunwale(0) + 6; y++) Box(-2, y, -1, 0, y, 0, stuff);
            else // Ruder am Spiegel, beim Dampfer dazu die Schraube
            {
                Box(-5, 1, -1, -1, Form.Deck - 2, 0, Form.Iron ? Iron : Plank);
                Box(-2, 1, -1, -1, Form.Deck + 5, 0, stuff);
                if (Form.Iron)
                    for (int k = -7; k <= 7; k++)
                    {
                        this[-7, 8 + k, k / 4] = this[-6, 8 + k, k / 4 + 1] = Iron;
                        this[-7, 8 + k / 4, k] = this[-6, 8 + k / 4 + 1, k] = Iron;
                    }
            }
        }

        private void Floor()
        {
            if (Form.Hatch <= 0) return;
            for (int x = 14; x < _l - 26; x++)
            {
                int half = Half(x, FloorY) - 1;
                for (int z = -half - 1; z <= half; z++)
                    if (Roll((x + (z + 99) / 4 * 9) / 26, (z + 99) / 4, 0, 25) > 0.13 && this[x, FloorY, z] == 0) this[x, FloorY, z] = Decking;
            }
        }

        private (int From, int To) HatchAt => ((int)(Form.Hatch * _l), (int)(Form.Hatch * _l) + 24);

        private void Deck()
        {
            var (from, to) = HatchAt;
            int y = Form.Deck;
            for (int x = Form.Pointed ? 8 : 1; x < _l - 8; x++)
            {
                int half = Half(x, y) - 1;
                bool rib = x % Ribs is 6 or 7;
                for (int z = -half - 1; z <= half; z++)
                {
                    bool hatch = x >= from && x <= to && z is >= -7 and < 7;
                    if (hatch) continue;
                    if (rib && z % 31 != 0) { this[x, y - 1, z] = this[x, y - 2, z] = Form.Iron ? Iron : Frame; }
                    double patch = Roll(x / 30, (z + 90) / 15, 3, 26);
                    if (Roll((x + (z + 99) / 3 * 11) / 28, (z + 99) / 3, 1, 27) < (patch < 0.2 ? 0.62 : 0.06)) continue; // eingebrochene Dielen
                    this[x, y, z] = Decking;
                }
                // Süll um die Luke
                if (x >= from - 1 && x <= to + 1)
                    for (int h = 1; h <= 2; h++)
                    {
                        this[x, y + h, -8] = this[x, y + h, 7] = Frame;
                        if (x == from - 1 || x == to + 1) for (int z = -8; z <= 7; z++) this[x, y + h, z] = Frame;
                    }
            }
            // Treppe in den Laderaum: eine Stufe ist drei Achtel hoch, das steigt man ohne Springen
            int steps = (y - FloorY) / 3;
            for (int i = 0; i < steps; i++)
            {
                int x = to - 2 - i * 3, h = y - 1 - i * 3;
                Box(x - 2, h, -4, x, h, 3, Decking);
                this[x, h - 1, -5] = this[x, h - 1, 4] = this[x - 1, h - 1, -5] = this[x - 1, h - 1, 4] = this[x - 2, h - 2, -5] = this[x - 2, h - 2, 4] = Frame;
            }
        }

        private void Thwarts()
        {
            for (int x = 16; x < _l - 18; x += 14)
            {
                int half = Half(x, Form.Deck + 2) - 1;
                if (Roll(x, 4, 4, 28) < 0.2) continue;
                Box(x, Form.Deck + 2, -half - 1, x + 3, Form.Deck + 2, half, Decking);
            }
            Chests.Add((11, 4, 0, false));
        }

        /// <summary>Achterkastell: Wände sind der höhere Rumpf, vorn ein Schott mit Tür, hinten Fenster, darüber ein Dach mit Geländer.</summary>
        private void Cabin()
        {
            int y = Form.Deck, end = Form.Cabin, roof = y + CabinHigh;
            int across = Half(end - 1, y + 4);
            for (int h = 1; h < CabinHigh; h++)
            for (int z = -across - 1; z <= across; z++)
            {
                bool door = z is >= -5 and < 5 && h <= 16, window = z is >= 9 and < 15 or >= -15 and < -9 && h is >= 8 and <= 13;
                if (door || window && h is >= 8 and <= 13) continue;
                this[end - 1, y + h, z] = (z + 90) % 12 == 0 || h == CabinHigh - 1 ? Frame : Plank;
            }
            for (int h = 0; h <= 16; h++) this[end - 1, y + h + 1, -6] = this[end - 1, y + h + 1, 5] = Frame;
            // Fensterreihe im Spiegel, mit Kreuzen
            int back = Half(0, y + 9);
            for (int z = -back + 3; z <= back - 4; z++)
            for (int h = 7; h <= 14; h++)
            {
                int w = (z + 96) % 10;
                if (w is 0 or 1) continue;
                this[0, y + h, z] = w == 5 || h == 10 ? Frame : (byte)0;
                this[1, y + h, z] = 0;
            }
            for (int x = 14; x < end - 12; x += 20) // und je Seite
                for (int h = 8; h <= 13; h++)
                for (int w = 0; w < 7; w++)
                    for (int k = -4; k <= 1; k++)
                    {
                        int half = Half(x + w, y + h);
                        this[x + w, y + h, half + k] = this[x + w, y + h, -1 - half - k] = 0;
                    }
            for (int x = 0; x < end + 3; x++) // Dach, steht vorn etwas über
            {
                int half = Half(System.Math.Min(x, end - 1), roof) - (x < end ? 1 : 0);
                for (int z = -half - 1; z <= half; z++)
                {
                    if (x % Ribs is 6 or 7) this[x, roof - 1, z] = Frame;
                    if (Roll((x + (z + 99) / 3 * 11) / 24, (z + 99) / 3, 2, 29) > 0.17) this[x, roof, z] = Decking;
                }
            }
            // Einrichtung: Koje, Tisch, Hocker, Regal
            int side = Half(18, y + 3) - 2;
            Box(6, y + 1, side - 9, 21, y + 3, side - 1, Plank);
            Box(7, y + 4, side - 8, 20, y + 4, side - 2, Sail);
            Box(6, y + 4, side - 9, 6, y + 7, side - 1, Frame);
            int mid = end / 2 + 4;
            Box(mid, y + 7, -5, mid + 11, y + 7, 4, Frame);
            foreach (int lx in new[] { mid + 1, mid + 9 }) { Box(lx, y + 1, -4, lx + 1, y + 6, -3, Frame); Box(lx, y + 1, 2, lx + 1, y + 6, 3, Frame); }
            Box(mid + 3, y + 1, 7, mid + 6, y + 4, 10, Cargo);
            int shelf = -Half(end - 12, y + 3) + 1;
            for (int h = 4; h <= 14; h += 5) Box(end - 20, y + h, shelf, end - 7, y + h, shelf + 3, Decking);
            Box(end - 20, y + 1, shelf, end - 20, y + 15, shelf + 3, Frame);
            Box(end - 7, y + 1, shelf, end - 7, y + 15, shelf + 3, Frame);
            Chests.Add((9, y + 1, -side / 2 - 2, true));
        }

        /// <summary>Dampfer: Kessel mit Feuertüren im Bauch, Maschine, Brücke auf dem Deck, Schornstein daneben gestürzt.</summary>
        private void Engine()
        {
            int y = Form.Deck, from = _l * 34 / 100;
            for (int x = from; x < from + 44; x++) // der Kessel liegt längs
            for (int dy = -9; dy <= 9; dy++)
            for (int dz = -9; dz <= 9; dz++)
            {
                double r = System.Math.Sqrt(dy * dy + dz * dz);
                bool end = x == from || x == from + 43;
                if (r > 9.3 || !end && r < 7.6 || end && r < 8 && dz is >= -2 and <= 2 && dy is >= -6 and <= -2) continue;
                if (r > 8.4 && (x - from) % 11 != 0 && !end) continue; // Ringe um den Kessel
                this[x, 15 + dy, dz] = Iron;
            }
            Box(from + 4, 5, -8, from + 7, 7, 7, Iron);
            Box(from + 34, 5, -8, from + 37, 7, 7, Iron);
            int back = from - 24; // Maschine: Zylinder, Gestell, Schwungrad
            Box(back, 5, -8, back + 14, 6, 7, Iron);
            foreach (int z in new[] { -6, 3 })
            {
                Box(back + 2, 7, z, back + 3, 14, z + 3, Iron);
                Box(back + 9, 7, z, back + 10, 14, z + 3, Iron);
                Box(back + 1, 15, z, back + 11, 21, z + 3, Iron);
            }
            for (int dy = -7; dy <= 7; dy++)
            for (int dx = -7; dx <= 7; dx++)
                if (System.Math.Sqrt(dx * dx + dy * dy) is > 5.2 and < 7.5 || dx == 0 && System.Math.Abs(dy) < 6 || dy == 0 && System.Math.Abs(dx) < 6) this[back + 6 + dx, 13 + dy, 0] = Iron;
            // Brücke: ein Deckshaus mit Fensterband, Tür nach vorn
            int b0 = from + 50, b1 = b0 + 34, half = Form.HalfBeam - 12;
            for (int h = 1; h <= 18; h++)
            for (int x = b0; x <= b1; x++)
            for (int z = -half; z <= half; z++)
            {
                bool wall = x == b0 || x == b1 || z == -half || z == half;
                if (!wall) continue;
                bool pane = h is >= 9 and <= 14 && (x == b0 || x == b1 ? (z + 96) % 9 > 1 : (x - b0) % 9 > 1);
                bool door = x == b0 && z is >= -5 and < 5 && h <= 16;
                if (pane || door || Roll((x + z) / 12, h / 8, x == b0 ? 1 : 2, 30) < 0.1) continue;
                this[x, y + h, z] = Iron;
            }
            for (int x = b0 - 3; x <= b1 + 3; x++)
            for (int z = -half - 3; z <= half + 3; z++)
                if (Roll(x / 12, (z + 80) / 10, 5, 31) > 0.16) this[x, y + 19, z] = Iron;
            Box(b1 - 7, y + 1, -2, b1 - 5, y + 7, 1, Iron); // Steuerstand
            for (int a = 0; a < 24; a++) this[b1 - 9, y + 9 + (int)System.Math.Round(System.Math.Sin(a * 0.262) * 4.4), (int)System.Math.Round(System.Math.Cos(a * 0.262) * 4.4)] = Frame;
            Chests.Add((b0 + 9, y + 1, half - 7, true));
            // der Stumpf des Schornsteins; der Rest liegt quer über dem Deck
            int fx = from + 20;
            for (int h = -3; h < 24; h++)
            for (int dx = -7; dx <= 7; dx++)
            for (int dz = -7; dz <= 7; dz++)
                if (System.Math.Sqrt(dx * dx + dz * dz) is > 5.6 and < 7.2 && h < 15 + Roll(dx / 3, dz / 3, 0, 32) * 10) this[fx + dx, y + h, dz] = Iron;
        }

        private void Mast(int x, int stump)
        {
            double r = Form.MastThick;
            int broken = (int)(Form.MastHigh * (0.34 + Roll(x, 0, 0, 33) * 0.5)), reach = (int)r + 1;
            if (x < Form.Cabin) broken = System.Math.Max(broken, CabinHigh + 14);
            for (int y = 2; y < Form.Deck + broken; y++)
            for (int dz = -reach; dz < reach; dz++)
            for (int dx = -reach; dx < reach; dx++)
                if ((dx + 0.5) * (dx + 0.5) + (dz + 0.5) * (dz + 0.5) <= r * r && y < Form.Deck + broken - Roll(dx, dz, x, 34) * stump) this[x + dx, y, dz] = Spar;
            if (broken > Form.MastHigh * 0.6 && Form.MastHigh > 70) // Mastkorb
                for (int dz = -7; dz < 7; dz++)
                for (int dx = -7; dx < 7; dx++)
                {
                    double d = System.Math.Sqrt((dx + 0.5) * (dx + 0.5) + (dz + 0.5) * (dz + 0.5));
                    int y = Form.Deck + (int)(Form.MastHigh * 0.56);
                    if (d < 7 && d > r) this[x + dx, y, dz] = Decking;
                    if (d is < 7 and > 5.8) this[x + dx, y + 1, dz] = this[x + dx, y + 2, dz] = Frame;
                }
        }

        /// <summary>Ladung der Zeit: Krüge in Reihen, Fässer, Kisten; dazwischen die Kisten mit Beute.</summary>
        private void Load()
        {
            if (Form.Hatch <= 0) return;
            var (from, to) = HatchAt;
            int floor = FloorY + 1;
            for (int x = 22; x < _l - 46; x += 11)
            for (int z = -24; z <= 24; z += 9)
            {
                if (x > from - 12 && x < to + 8 && System.Math.Abs(z) < 12 || System.Math.Abs(z) < 6) continue; // die Treppe und ein Gang in der Mitte bleiben frei
                if (Form.Iron && x > _l * 22 / 100 && x < _l * 52 / 100) continue; // dort stehen Kessel und Maschine
                if (Half(x - 4, floor + 1) < System.Math.Abs(z) + 6 || Half(x + 5, floor + 1) < System.Math.Abs(z) + 6 || Roll(x, 1, z, 35) < 0.34) continue;
                double kind = Roll(x, 2, z, 35);
                if (Form.Epoch <= Epoch.Bronze) Jar(x, floor, z);
                else if (kind < 0.5) Barrel(x, floor, z, 1);
                else Crate(x, floor, z, kind > 0.8);
            }
            Chests.Add((_l * 2 / 3 < from ? _l * 2 / 3 : (int)(_l * 0.64), floor, -13, false));
            if (Form.Length > 180) Chests.Add((_l * 3 / 10 < Form.Cabin ? 30 : _l * 2 / 10, floor, 12, false));
        }

        private static readonly double[] JarShape = [1.2, 2, 2.9, 3.4, 3.6, 3.4, 2.7, 1.7, 1.2, 1.2, 1.9], BarrelShape = [3.1, 3.5, 3.9, 4.1, 4.1, 4.1, 3.9, 3.5, 3.1];

        private void Jar(int cx, int y, int cz) => Turned(cx, y, cz, JarShape, Clay, Roll(cx, 3, cz, 35) < 0.3 ? 7 : 11);

        private void Barrel(int cx, int y, int cz, int _) => Turned(cx, y, cz, BarrelShape, Cargo, 9);

        private void Turned(int cx, int y, int cz, double[] shape, byte stuff, int keep)
        {
            for (int h = 0; h < System.Math.Min(shape.Length, keep); h++)
            for (int dz = -5; dz < 5; dz++)
            for (int dx = -5; dx < 5; dx++)
                if ((dx + 0.5) * (dx + 0.5) + (dz + 0.5) * (dz + 0.5) <= shape[h] * shape[h]) this[cx + dx, y + h, cz + dz] = stuff;
        }

        private void Crate(int cx, int y, int cz, bool two)
        {
            for (int s = 0; s < (two ? 2 : 1); s++)
            {
                int y0 = y + s * 7, shift = s;
                for (int h = 0; h < 7; h++)
                for (int dz = -4; dz < 3; dz++)
                for (int dx = -4; dx < 3; dx++)
                {
                    int edges = (h is 0 or 6 ? 1 : 0) + (dx is -4 or 2 ? 1 : 0) + (dz is -4 or 2 ? 1 : 0);
                    if (edges > 0 && (edges > 1 || (h + dx + 40) % 3 != 0)) this[cx + dx + shift, y0 + h, cz + dz] = Cargo;
                }
            }
        }
    }

    // ---------------- Wrack: brechen, legen, setzen ----------------

    /// <summary>Eine Hälfte des Schiffs: von x bis x, Neigung zur Seite und der Länge nach, Versatz.</summary>
    private readonly record struct Piece(int From, int To, double Lean, double Pitch, double Yaw, int ShiftX, int ShiftY, int ShiftZ)
    {
        public (int X, int Y, int Z) Lay(int x, int y, int z, int middle)
        {
            // drei Scherungen drehen auf dem Raster, ohne Lücken zu reißen
            double a = System.Math.Tan(Lean / 2), b = System.Math.Sin(Lean);
            int z1 = z - (int)System.Math.Floor(a * y + 0.5), y1 = y + (int)System.Math.Floor(b * z1 + 0.5), z2 = z1 - (int)System.Math.Floor(a * y1 + 0.5), px = x - middle;
            return (px + ShiftX, y1 + (int)System.Math.Floor(Pitch * px + 0.5) + ShiftY, z2 + (int)System.Math.Floor(Yaw * px + 0.5) + ShiftZ);
        }
    }

    private static void Build(StructureContext c, ShipForm form, WreckSeat seat)
    {
        double R(int salt) => c.Roll(0, 0, 0, 100 + salt);
        var hull = new Hull(form, (a, b, d, salt) => c.Roll(a, b, d, 200 + salt));
        hull.Build();
        int middle = form.Length / 2, reach = c.Radius;

        // Bruch: eine gezackte Lücke irgendwo mittschiffs; das kleine Boot hat nur ein Loch
        bool split = form.Hatch > 0 && R(1) < (seat == WreckSeat.Ice ? 0.45 : 0.8);
        int cut = (int)(form.Length * (0.46 + R(2) * 0.16));
        if (form.Cabin > 0) cut = System.Math.Max(cut, form.Cabin + 30);
        double lean = (R(3) < 0.5 ? -1 : 1) * (form.Hatch > 0 ? 0.05 + R(4) * 0.15 : 0.1 + R(4) * 0.22);
        int sink = form.Hatch <= 0 ? seat == WreckSeat.Ice ? 4 : 2 : seat == WreckSeat.Ice ? 6 : 5 + (int)(R(5) * 4);
        var pieces = new List<Piece>();
        if (split)
        {
            pieces.Add(Seat(0, cut - 4, lean, 0, -6, 0));
            double other = lean * 0.3 - System.Math.Sign(lean) * (0.04 + R(6) * 0.16);
            pieces.Add(Seat(cut + 4, form.Length, other, (R(7) - 0.5) * 0.16, 8, (int)((R(8) - 0.5) * 22)));
        }
        else pieces.Add(Seat(0, form.Length, lean, 0, 0, 0));

        Piece Seat(int from, int to, double tilt, double yaw, int dx, int dz)
        {
            // der Kiel folgt dem Boden: die Neigung aus der Höhe unter beiden Enden, dann so tief, dass er überall aufliegt
            int Under(int x) => seat == WreckSeat.Ice ? IceTop(c) : c.Ground(Fit((x - middle + dx) >> 3), Fit((int)(yaw * (x - middle) + dz) >> 3)) * 8 + 8;
            int a = from + (to - from) / 6, b = to - (to - from) / 6;
            double pitch = System.Math.Clamp((Under(b) - Under(a)) / (double)(b - a), -0.14, 0.14);
            double down = double.MaxValue;
            for (int x = from + 8; x < to - 8; x += 8) down = System.Math.Min(down, Under(x) - pitch * (x - middle));
            return new Piece(from, to, tilt, pitch, yaw, dx, (int)down - sink, dz);
        }
        int Fit(int v) => System.Math.Clamp(v, -reach, reach);

        var sculpt = new Sculpt();
        hull.Each((x, y, z, stuff) =>
        {
            foreach (var p in pieces)
            {
                int rag = (int)(c.Roll(y / 4, z / 5, 1, 231) * 15);
                if (x < p.From - (p.From == 0 ? Hull.Before : rag - 6) || x > p.To + (p.To == form.Length ? Hull.Before : rag - 8)) continue;
                var (px, py, pz) = p.Lay(x, y, z, middle);
                sculpt.Put(px, py, pz, stuff);
                break;
            }
        });
        if (form.Hatch > 0) Fallen(c, form, seat, sculpt, pieces[^1], middle);

        Settle(c, form, seat, sculpt, hull, pieces, middle, split ? cut : -1);
    }

    /// <summary>Oberseite der Eisdecke in Achteln über dem Boden des Bauplans.</summary>
    private static int IceTop(StructureContext c) => (WorldConstants.SeaLevel - c.GroundY) * 8 + 8;

    /// <summary>Der abgebrochene Mast liegt quer über der Bordwand, daran Rahe und ein Rest Segel; beim Dampfer der Schornstein.</summary>
    private static void Fallen(StructureContext c, ShipForm form, WreckSeat seat, Sculpt s, Piece on, int middle)
    {
        int side = on.Lean > 0 ? -1 : 1; // nach der tieferen Seite
        int x0 = form.Iron ? form.Length * 42 / 100 : (int)(form.Masts[^1] * form.Length) - 10;
        x0 = System.Math.Clamp(x0, on.From + 12, on.To - 30);
        var a = on.Lay(x0, form.Deck + 4, -side * 6, middle);
        int out0 = side * (form.HalfBeam + 30);
        int gx = System.Math.Clamp((a.X + 34) >> 3, -c.Radius, c.Radius), gz = System.Math.Clamp(out0 >> 3, -c.Radius, c.Radius), ground = seat == WreckSeat.Ice ? IceTop(c) : c.Ground(gx, gz) * 8 + 8;
        var b = (X: a.X + 34.0, Y: ground + 1.0, Z: (double)(a.Z + out0 + side * 6));
        if (form.Iron)
        {
            for (int k = 0; k < 2; k++) s.Rod((a.X, a.Y + 7, a.Z), (b.X, b.Y + 4, b.Z), k == 0 ? 6.6 : 5, k == 0 ? Iron : (byte)0);
            return;
        }
        s.Rod((a.X, a.Y + 1, a.Z), b, form.MastThick * 0.85, Spar);
        // die Rahe quer zum Mast, das Segel hängt herunter
        double t = 0.72, mx = a.X + (b.X - a.X) * t, my = a.Y + 1 + (b.Y - a.Y - 1) * t, mz = a.Z + (b.Z - a.Z) * t;
        int yard = System.Math.Min(34, form.Length / 6);
        s.Rod((mx - yard, my + 2, mz - side * 9), (mx + yard, my + 4, mz + side * 9), 1.4, Spar);
        for (int i = -yard + 3; i < yard - 2; i++)
        {
            int long0 = 5 + (int)(c.Roll(i / 5, 0, 7, 240) * 14);
            for (int h = 0; h < long0; h++)
            {
                double wave = System.Math.Sin(i * 0.35 + h * 0.3) * 1.2;
                if (c.Roll(i / 3, h / 3, 8, 241) < 0.16) continue;
                int x = (int)(mx + i), y = (int)(my + 2 - h), z = (int)(mz + i * side * 9.0 / yard + wave + side * 2);
                if (s.Get(x, y, z) == 0) s.Put(x, y, z, Sail);
            }
        }
    }

    /// <summary>So weit um den Rumpf wächst kein Tang.</summary>
    private const int Scoured = 3;

    private static void Settle(StructureContext c, ShipForm form, WreckSeat seat, Sculpt s, Hull hull, List<Piece> pieces, int middle, int cut)
    {
        int reach = c.Radius;
        var gen = c.Gen;
        int groundY = c.GroundY;
        var columns = new Dictionary<(int X, int Z), (int Ground, int Water)>();
        (int Ground, int Water) Column(int x, int z)
        {
            if (columns.TryGetValue((x, z), out var known)) return known;
            var (wx, wz) = c.World(x, z);
            var g = gen.GroundAt(wx, wz);
            return columns[(x, z)] = (g.Height - groundY, g.Flooded ? g.Water - groundY : int.MinValue);
        }
        int Floor(int x, int z) => seat == WreckSeat.Ice ? IceTop(c) / 8 - 1 : Column(x, z).Ground; // worauf das Schiff liegt
        // Kisten: ein freies Feld über dem Boden, darunter eine ganze Planke, damit sie steht
        var chests = new List<(int X, int Y, int Z, bool Rich)>();
        foreach (var (x, y, z, rich) in hull.Chests)
        {
            var piece = pieces[0];
            foreach (var p in pieces) if (x >= p.From && x <= p.To) piece = p;
            if (cut >= 0 && System.Math.Abs(x - cut) < 14) continue;
            var (px, py, pz) = piece.Lay(x, y + 2, z, middle);
            int bx = px >> 3, by = py >> 3, bz = pz >> 3;
            if (System.Math.Abs(bx) > reach || System.Math.Abs(bz) > reach) continue;
            by = System.Math.Max(by, Floor(bx, bz) + 1);
            if (chests.Any(k => System.Math.Abs(k.X - bx) + System.Math.Abs(k.Z - bz) < 2)) continue;
            chests.Add((bx, by, bz, rich));
            s.Drop(bx, by, bz);
            if (by - 1 > Floor(bx, bz)) s.Box(bx * 8, by * 8 - 8, bz * 8, bx * 8 + 7, by * 8 - 1, bz * 8 + 7, Plank);
        }

        bool Inside(int x, int z) => System.Math.Abs(x) <= reach && System.Math.Abs(z) <= reach;
        bool Wet(int x, int y, int z) => y <= Column(x, z).Water;
        ushort Look(int x, int y, int z, byte stuff)
        {
            if (!Inside(x, z) || y <= Column(x, z).Ground) return 0; // im Boden steckt es im Sand
            double patch = (c.Roll(x >> 1, y >> 1, z >> 1, 250) + c.Roll(x, y, z, 251)) / 2;
            bool wet = Wet(x, y, z), cold = seat == WreckSeat.Ice && !wet;
            return stuff switch
            {
                Plank => cold && patch > 0.36 ? RelicIds.IcyPlanks : wet && patch > 0.44 ? RelicIds.GrownPlanks : RelicIds.ShipPlanks,
                Decking => cold && patch > 0.3 ? RelicIds.IcyPlanks : wet && patch > 0.52 ? RelicIds.GrownPlanks : RelicIds.ShipPlanks,
                Iron => wet && patch > 0.44 ? RelicIds.GrownPlate : RelicIds.RustPlate,
                Sail => RelicIds.Canvas,
                Clay => RelicIds.Terracotta,
                _ => RelicIds.ShipFrame,
            };
        }

        // Was vom Bruch übrig in der Luft hinge (Mastspitzen, Plankenreste), ist längst fort
        s.DropLoose((x, _, z) => Inside(x, z), (x, y, z) => y <= Floor(x >> 3, z >> 3) * 8 + 8);
        var lowest = new Dictionary<(int X, int Z), int>();
        foreach (var ((x, y, z), _) in s.Blocks)
            if (Inside(x, z) && y > Column(x, z).Ground && (!lowest.TryGetValue((x, z), out int low) || y < low)) lowest[(x, z)] = y;
        var scoured = new HashSet<(int, int)>();
        // Gras am Strand und Tang im Rumpf weichen dem Schiff; im Packeis bleibt die Eisdecke, wo keine Bordwand steht
        var highest = new Dictionary<(int X, int Z), int>();
        foreach (var ((x, y, z), _) in s.Blocks)
            if (Inside(x, z) && (!highest.TryGetValue((x, z), out int top) || y > top)) highest[(x, z)] = y;
        foreach (var ((x, z), top) in highest)
        {
            var (ground, water) = Column(x, z);
            for (int y = System.Math.Max(ground + 1, lowest.GetValueOrDefault((x, z), int.MaxValue)); y <= top; y++)
                if (y < water || y == water && seat != WreckSeat.Ice) c.Set(x, y, z, BlockIds.Water);
                else if (y > water) c.Clear(x, y, z);
        }
        // Rings um den Rumpf hat die Strömung den Grund freigespült: Ein Tangwald verdeckt das Schiff sonst ganz
        if (seat != WreckSeat.Ice) foreach (var ((x, z), _) in highest)
            for (int dz = -Scoured; dz <= Scoured; dz++)
            for (int dx = -Scoured; dx <= Scoured; dx++)
            {
                int px = x + dx, pz = z + dz, away = dx * dx + dz * dz;
                if (away > Scoured * Scoured || !Inside(px, pz) || highest.ContainsKey((px, pz)) || away > 5 && c.Roll(px, 0, pz, 253) < 0.5 || !scoured.Add((px, pz))) continue;
                var (ground, water) = Column(px, pz);
                for (int y = ground + 1; y < water; y++) c.Set(px, y, pz, BlockIds.Water);
            }
        s.Flush(c, Look, Wet);

        foreach (var (x, y, z, rich) in chests)
        {
            if (!Wet(x, y, z)) { c.Chest(x, y, z, rich); continue; }
            c.Set(x, y, z, (ushort)(RelicIds.SeaChest + c.WorldFacing((int)(c.Roll(x, y, z, 252) * 4))));
        }
        Overgrow(c, s, Column, Inside, chests);
        c.Marker(0, 1, 0, MarkerKind.Center);
    }

    private static readonly ushort[] ColdGrowth = [BlockIds.AlgaeTurf, BlockIds.AlgaeTurf, BlockIds.SeaAnemone, BlockIds.MusselBed, BlockIds.Starfish, BlockIds.SoftCoral],
        WarmGrowth = [BlockIds.AlgaeTurf, BlockIds.SeaAnemone, BlockIds.TubeSponge, BlockIds.FanWorms, BlockIds.Coral0, BlockIds.TableCoral];

    /// <summary>Was sich auf Deck, Kisten und Trümmern angesiedelt hat: nur auf Blöcken, deren Oberseite fast ganz steht.</summary>
    private static void Overgrow(StructureContext c, Sculpt s, Func<int, int, (int Ground, int Water)> column, Func<int, int, bool> inside, List<(int X, int Y, int Z, bool Rich)> chests)
    {
        var (wx, wz) = c.World(0, 0);
        bool warm = c.Gen.ZoneAt(wx, wz) is ClimateZone.Savanna or ClimateZone.Desert;
        var kinds = warm ? WarmGrowth : ColdGrowth;
        foreach (var ((x, y, z), cells) in s.Blocks)
        {
            if (!inside(x, z) || y < column(x, z).Ground || y + 1 >= column(x, z).Water || s.Blocks.ContainsKey((x, y + 1, z)) || chests.Any(k => k.X == x && k.Z == z)) continue;
            if (Sculpt.TopShare(cells) < 0.8 || c.Roll(x, y, z, 260) > 0.2) continue;
            c.Set(x, y + 1, z, kinds[(int)(c.Roll(x, y, z, 261) * kinds.Length)]);
        }
    }
}
