using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Zeichenfläche für die Bauwerke der Bronze- und Eisenzeit: ein Bauwerk zeichnet erst auf diese Fläche (Blöcke, Truhen, Halter, Leitern),
/// darf dabei nachlesen, was schon steht (Wände, Boden, freie Wege), und gibt am Ende alles auf einmal ans Werkzeug (<see cref="Flush"/>).
/// Vorher räumt <see cref="Flush"/> auf: feste Blöcke, die an nichts hängen, fallen weg; Pflanzen, Leitern, Halter und Ranken ohne Halt auch.
/// Koordinaten sind wie im Werkzeug (Mitte (0, 0), y = 0 ist der Boden), nur mit einer festen Verschiebung (<see cref="Shift"/>), damit ein
/// Bauwerk in eigenen Maßen gezeichnet werden kann, ohne dass es aus der Mitte rutscht. Zufall nur ortsgebunden (<see cref="Roll"/>).
/// </summary>
internal sealed class BronzeIronCanvas
{
    private const ushort None = ushort.MaxValue;

    private readonly StructureContext _c;
    private readonly int _r, _w, _down, _high;
    private readonly ushort[] _cells;
    private readonly int[] _ground, _natural;
    private readonly bool[] _reserved, _graded;
    private readonly List<(int X, int Y, int Z, bool Rich)> _chests = [];
    private int _sx, _sz;

    public BronzeIronCanvas(StructureContext c, int up, int down)
    {
        _c = c;
        _r = c.Radius;
        _w = 2 * _r + 1;
        _down = down;
        _high = up + down + 1;
        _cells = new ushort[_w * _w * _high];
        Array.Fill(_cells, None);
        _ground = new int[_w * _w];
        _natural = new int[_w * _w];
        _reserved = new bool[_w * _w];
        _graded = new bool[_w * _w];
        for (int z = -_r; z <= _r; z++)
        for (int x = -_r; x <= _r; x++) _ground[Col(x, z)] = _natural[Col(x, z)] = c.Ground(x, z);
    }

    /// <summary>Verschiebt alle folgenden Koordinaten (eigene Maße des Bauwerks → Planungskoordinaten).</summary>
    public void Shift(int x, int z)
    {
        _sx = x;
        _sz = z;
    }

    public int Rotation => _c.Rotation;

    // ---------------- Lesen ----------------

    private int Col(int px, int pz) => (pz + _r) * _w + (px + _r);

    private int Idx(int px, int py, int pz) =>
        (uint)(px + _r) >= (uint)_w || (uint)(pz + _r) >= (uint)_w || py < -_down || py >= _high - _down ? -1 : ((py + _down) * _w + (pz + _r)) * _w + (px + _r);

    /// <summary>Höhe des Bodens in dieser Säule, nach dem Ebnen.</summary>
    public int Ground(int x, int z) => InColumns(x + _sx, z + _sz) ? _ground[Col(x + _sx, z + _sz)] : 0;

    /// <summary>Höhe des gewachsenen Geländes vor dem Ebnen.</summary>
    public int Natural(int x, int z) => InColumns(x + _sx, z + _sz) ? _natural[Col(x + _sx, z + _sz)] : 0;

    private bool InColumns(int px, int pz) => (uint)(px + _r) < (uint)_w && (uint)(pz + _r) < (uint)_w;

    /// <summary>Der gesetzte Block oder <c>null</c>, wenn hier nichts gesetzt ist.</summary>
    public ushort? Get(int x, int y, int z)
    {
        int i = Idx(x + _sx, y, z + _sz);
        return i < 0 || _cells[i] == None ? null : _cells[i];
    }

    private bool NaturalSolid(int px, int py, int pz)
    {
        if (py < -_down) return true;
        int i = Idx(px, py, pz);
        return i >= 0 && _cells[i] == None && py <= _ground[Col(px, pz)];
    }

    private bool SolidP(int px, int py, int pz)
    {
        int i = Idx(px, py, pz);
        if (i < 0) return py < -_down || InColumns(px, pz) && py <= _ground[Col(px, pz)];
        return _cells[i] == None ? py <= _ground[Col(px, pz)] : BlockRegistry.IsSolid(_cells[i]);
    }

    /// <summary>Ist hier etwas Festes (gesetzt oder gewachsener Boden)?</summary>
    public bool Solid(int x, int y, int z) => SolidP(x + _sx, y, z + _sz);

    /// <summary>Ist der Platz frei (Luft oder nichts gesetzt über dem Boden)?</summary>
    public bool Empty(int x, int y, int z)
    {
        int px = x + _sx, pz = z + _sz, i = Idx(px, y, pz);
        if (i < 0) return false;
        return _cells[i] == None ? y > _ground[Col(px, pz)] : _cells[i] == BlockIds.Air;
    }

    /// <summary>Oberster fester Block der Säule (gesetzt oder Boden), von oben gesucht.</summary>
    public int TopY(int x, int z)
    {
        int px = x + _sx, pz = z + _sz;
        if (!InColumns(px, pz)) return 0;
        for (int y = _high - _down - 1; y > _ground[Col(px, pz)]; y--)
        {
            int i = Idx(px, y, pz);
            if (i >= 0 && _cells[i] != None && BlockRegistry.IsSolid(_cells[i])) return y;
        }
        return _ground[Col(px, pz)];
    }

    // ---------------- Zufall ----------------

    public double Roll(int x, int y, int z, int salt = 0) => _c.Roll(x, y, z, salt);

    public bool Chance(double p, int x, int y, int z, int salt = 0) => _c.Chance(p, x, y, z, salt);

    /// <summary>Welcher von mehreren Blöcken an dieser Stelle (gleich verteilt).</summary>
    public ushort Pick(int x, int y, int z, int salt, params ushort[] ids) => ids[(int)(Roll(x, y, z, salt) * ids.Length) % ids.Length];

    /// <summary>
    /// Weiches Rauschen von 0 bis 1 über die Fläche (Zellen von <paramref name="cell"/> Blöcken), gestreckt, damit es oft nahe 0 und 1 liegt:
    /// Schäden und Bewuchs sitzen in Flecken statt wie Streusel.
    /// </summary>
    public double Wear(int x, int z, int salt, int cell = 3)
    {
        double fx = (double)x / cell, fz = (double)z / cell;
        int ix = (int)System.Math.Floor(fx), iz = (int)System.Math.Floor(fz);
        double tx = fx - ix, tz = fz - iz;
        tx = tx * tx * (3 - 2 * tx);
        tz = tz * tz * (3 - 2 * tz);
        double a = Roll(ix, 77, iz, salt), b = Roll(ix + 1, 77, iz, salt), c = Roll(ix, 77, iz + 1, salt), d = Roll(ix + 1, 77, iz + 1, salt);
        double v = (a + (b - a) * tx) * (1 - tz) + (c + (d - c) * tx) * tz;
        return System.Math.Clamp((v - 0.5) * 1.8 + 0.5, 0, 1);
    }

    // ---------------- Schreiben ----------------

    public void Set(int x, int y, int z, ushort id)
    {
        int i = Idx(x + _sx, y, z + _sz);
        if (i >= 0) _cells[i] = id;
    }

    public void SetChance(double p, int x, int y, int z, ushort id)
    {
        if (Chance(p, x, y, z)) Set(x, y, z, id);
    }

    /// <summary>Setzt nur, wo noch frei ist.</summary>
    public void SetIfEmpty(int x, int y, int z, ushort id)
    {
        if (Empty(x, y, z)) Set(x, y, z, id);
    }

    public void Fill(int x0, int y0, int z0, int x1, int y1, int z1, ushort id)
    {
        for (int y = System.Math.Min(y0, y1); y <= System.Math.Max(y0, y1); y++)
        for (int z = System.Math.Min(z0, z1); z <= System.Math.Max(z0, z1); z++)
        for (int x = System.Math.Min(x0, x1); x <= System.Math.Max(x0, x1); x++) Set(x, y, z, id);
    }

    public void Clear(int x0, int y0, int z0, int x1, int y1, int z1) => Fill(x0, y0, z0, x1, y1, z1, BlockIds.Air);

    /// <summary>Vier Wände um das Rechteck von y0 bis y1 (ohne Boden und Decke).</summary>
    public void Walls(int x0, int z0, int x1, int z1, int y0, int y1, ushort id)
    {
        int ax = System.Math.Min(x0, x1), bx = System.Math.Max(x0, x1), az = System.Math.Min(z0, z1), bz = System.Math.Max(z0, z1);
        for (int y = y0; y <= y1; y++)
        for (int z = az; z <= bz; z++)
        for (int x = ax; x <= bx; x++)
            if (x == ax || x == bx || z == az || z == bz) Set(x, y, z, id);
    }

    /// <summary>Die Zellen des Rings (Wand) um (cx, cz) mit Halbmesser r, wie <see cref="StructureContext.Ring"/>.</summary>
    public static bool OnRing(int x, int z, int r)
    {
        int d = x * x + z * z;
        return d <= r * r + r / 2 && d > (r - 1) * (r - 1) + (r - 1) / 2;
    }

    /// <summary>Die Zellen der Scheibe, wie <see cref="StructureContext.Disc"/>.</summary>
    public static bool InDisc(int x, int z, int r) => x * x + z * z <= r * r + r / 2;

    // ---------------- Gelände ----------------

    /// <summary>Abstand außerhalb eines Rechtecks (0 darin), in Blöcken (Höchstmaß).</summary>
    public static Func<int, int, double> Rect(int x0, int z0, int x1, int z1) =>
        (x, z) => System.Math.Max(0, System.Math.Max(System.Math.Max(x0 - x, x - x1), System.Math.Max(z0 - z, z - z1)));

    /// <summary>Abstand außerhalb eines Kreises (0 darin), in Blöcken.</summary>
    public static Func<int, int, double> Round(int cx, int cz, double r) =>
        (x, z) => System.Math.Max(0, System.Math.Sqrt((double)(x - cx) * (x - cx) + (double)(z - cz) * (z - cz)) - r);

    /// <summary>
    /// Ebnet ein Gebiet (innen: Boden bei y = 0, was darüber steht und wächst, auch Bäume, wird abgeräumt) und glättet den Rand auf
    /// <paramref name="skirt"/> Blöcke zum Gelände hin: so bleibt der Rand eine Böschung mit Stufen von höchstens einem Block, die man hinaufgeht.
    /// </summary>
    public void Terrace(Func<int, int, double> outside, int skirt, ushort top = BlockIds.Grass, int clear = 22)
    {
        for (int z = -_r; z <= _r; z++)
        for (int x = -_r; x <= _r; x++)
        {
            double f = outside(x - _sx, z - _sz);
            if (f > skirt) continue;
            int h = _natural[Col(x, z)];
            int target = f <= 0 ? 0 : (int)System.Math.Round(h * (f / (skirt + 1)));
            if (f > 0 && target == h) continue;
            for (int y = target + 1; y <= System.Math.Max(h, target) + clear; y++) _c.Set(x, y, z, BlockIds.Air);
            for (int y = System.Math.Max(h + 1, -_down); y < target; y++) _c.Set(x, y, z, BlockIds.Dirt);
            _c.Set(x, target, z, _c.PlotTop(x, z, top)); // in der Wüste Sand statt Rasen
            _ground[Col(x, z)] = target;
            _graded[Col(x, z)] = top == BlockIds.Grass;
        }
    }

    /// <summary>Gründet eine Säule: von y = −1 abwärts bis zum gewachsenen Gelände (höchstens <paramref name="maxDepth"/> tief).</summary>
    public void Found(int x, int z, ushort id, int maxDepth = 8)
    {
        for (int y = -1; y >= System.Math.Max(Natural(x, z), -System.Math.Min(maxDepth, _down)); y--) Set(x, y, z, id);
    }

    /// <summary>Hält die Säulen frei von Schutt, Gras und Ranken (Wege, Eingänge).</summary>
    public void Reserve(int x0, int z0, int x1, int z1)
    {
        for (int z = System.Math.Min(z0, z1); z <= System.Math.Max(z0, z1); z++)
        for (int x = System.Math.Min(x0, x1); x <= System.Math.Max(x0, x1); x++)
            if (InColumns(x + _sx, z + _sz)) _reserved[Col(x + _sx, z + _sz)] = true;
    }

    private bool Reserved(int x, int z) => InColumns(x + _sx, z + _sz) && _reserved[Col(x + _sx, z + _sz)];

    // ---------------- Verfall ----------------

    /// <summary>
    /// Eine Mauersäule von y0 aufwärts, höchstens <paramref name="h"/> hoch, nach dem Verfall niedriger (<paramref name="ruin"/> 0 = heil,
    /// 1 = stark zerfallen; Schäden sitzen in Flecken). Ein Teil der Blöcke ist <paramref name="alt"/> (verwittert). Gibt die Höhe zurück.
    /// </summary>
    public int WallColumn(int x, int z, int y0, int h, ushort main, ushort alt, double ruin, int salt, double altChance = 0.18)
    {
        double w = Wear(x, z, salt) * 0.75 + Roll(x, 5, z, salt + 1) * 0.25;
        int keep = System.Math.Clamp(h - (int)(ruin * w * (h + 0.99)), 0, h);
        for (int i = 0; i < keep; i++) Set(x, y0 + i, z, Roll(x, y0 + i, z, salt + 2) < altChance ? alt : main);
        return keep;
    }

    /// <summary>Ein Block liegt in der Säule obenauf: ein Stein oder loser Schutt (nur, wo frei und nicht freizuhalten).</summary>
    public void Rubble(int x, int z, double p, ushort block, int salt = 0)
    {
        if (Reserved(x, z) || !Chance(p, x, 3, z, salt + 41)) return;
        int top = TopY(x, z);
        if (!Empty(x, top + 1, z)) return;
        Set(x, top + 1, z, Roll(x, 4, z, salt + 42) < 0.45 ? block : BlockIds.LooseStones);
    }

    /// <summary>Wie <see cref="Rubble"/>, aber in einer bestimmten Höhe (etwa auf einem Boden im Haus).</summary>
    public void Debris(int x, int y, int z, double p, ushort block, int salt = 0)
    {
        if (Reserved(x, z) || !Chance(p, x, y, z, salt + 43) || !Empty(x, y, z) || !Solid(x, y - 1, z)) return;
        Set(x, y, z, Roll(x, y, z, salt + 44) < 0.4 ? block : BlockIds.LooseStones);
    }

    /// <summary>Bewuchs am Boden und auf Mauerkronen: Gras, Farn, Gebüsch, Blumen, Pilze.</summary>
    public void Grow(int x, int y, int z, double p, int salt = 0)
    {
        if (!InColumns(x + _sx, z + _sz) || Reserved(x, z) || !Empty(x, y, z) || !Solid(x, y - 1, z) || Roll(x, y, z, salt + 31) >= p) return;
        ushort below = Get(x, y - 1, z) ?? (_graded[Col(x + _sx, z + _sz)] ? BlockIds.Grass : BlockIds.Air);
        if (!(below is BlockIds.Grass or BlockIds.Dirt or BlockIds.Clay or BlockIds.Cob || MoreSands.IsSand(below) || MoreSands.IsGravel(below) || BlockRegistry.IsRock(below))) return;
        double r = Roll(x, y, z, salt + 32);
        ushort id = r < 0.5 ? BlockIds.TallGrass : r < 0.65 ? BlockIds.Fern : r < 0.77 ? BlockIds.Shrub
            : r < 0.96 ? (ushort)(BlockIds.Flower0 + (int)(Roll(x, y, z, salt + 33) * 6)) : (ushort)(BlockIds.Mushroom0 + (int)(Roll(x, y, z, salt + 34) * 2));
        Set(x, y, z, id);
    }

    /// <summary>Streut Bewuchs über eine Fläche in Bodenhöhe.</summary>
    public void GrowArea(int x0, int z0, int x1, int z1, double p, int salt = 0)
    {
        for (int z = System.Math.Min(z0, z1); z <= System.Math.Max(z0, z1); z++)
        for (int x = System.Math.Min(x0, x1); x <= System.Math.Max(x0, x1); x++) Grow(x, TopY(x, z) + 1, z, p, salt);
    }

    private static bool IsWall(ushort id) =>
        BlockRegistry.IsRock(id) || Trees.IsPlacedLog(id) || Trees.IsPlanks(id)
        || id is BlockIds.DryStoneWall or BlockIds.BrickWall or BlockIds.FireBrickWall or BlockIds.MudBrick or BlockIds.MudBrickDark
            or BlockIds.WattleDaub or BlockIds.DaubWattleCracked or BlockIds.Cob;

    /// <summary>
    /// Ranken an den Wänden: in Flecken (<paramref name="patch"/> = ab welchem Rauschwert), hängend von oben, fangen irgendwo an und
    /// reißen irgendwo ab. Nur an Mauern, nie auf freigehaltenen Säulen.
    /// </summary>
    public void Vines(int salt, double patch = 0.7, double start = 0.16, double cont = 0.78)
    {
        for (int z = -_r - _sz; z <= _r - _sz; z++)
        for (int x = -_r - _sx; x <= _r - _sx; x++)
        {
            if (Reserved(x, z) || Wear(x, z, salt, 4) < patch) continue;
            for (int y = _high - _down - 1; y >= 1; y--)
            {
                if (!Empty(x, y, z) || !(Get(x - 1, y, z) is { } a && IsWall(a) || Get(x + 1, y, z) is { } b && IsWall(b)
                    || Get(x, y, z - 1) is { } c && IsWall(c) || Get(x, y, z + 1) is { } d && IsWall(d))) continue;
                bool above = Get(x, y + 1, z) == BlockIds.Vine;
                if (above ? Roll(x, y, z, salt + 4) < cont : Roll(x, y, z, salt + 5) < start) Set(x, y, z, BlockIds.Vine);
            }
        }
    }

    /// <summary>Laubbüschel auf Mauerkronen: wo die Mauer oben frei liegt, in Flecken.</summary>
    public void Tufts(int salt, ushort leaves, double patch = 0.6, double p = 0.5)
    {
        for (int z = -_r - _sz; z <= _r - _sz; z++)
        for (int x = -_r - _sx; x <= _r - _sx; x++)
        {
            if (Reserved(x, z) || Wear(x, z, salt, 4) < patch) continue;
            int top = TopY(x, z);
            if (top < 2 || Get(x, top, z) is not { } id || !IsWall(id) || !Empty(x, top + 1, z) || Roll(x, top, z, salt + 6) >= p) continue;
            Set(x, top + 1, z, leaves);
        }
    }

    // ---------------- besondere Blöcke ----------------

    public void Chest(int x, int y, int z, bool rich = false)
    {
        Set(x, y, z, RuinChests.Id(_c.Epoch, rich));
        _chests.Add((x + _sx, y, z + _sz, rich));
        Reserve(x, z, x, z); // kein Schutt und kein Bewuchs auf der Truhe
    }

    /// <summary>Alter Fackelhalter an der Wand; <paramref name="facing"/> zeigt zur Wand (im Plan: 0 Norden, 1 Osten, 2 Süden, 3 Westen).</summary>
    public void Holder(int x, int y, int z, int facing, bool lit = true) =>
        Set(x, y, z, TorchHolders.Make(TorchHolders.Old, lit ? HolderState.Lit : HolderState.Unlit, _c.WorldFacing(facing)));

    /// <summary>Alter Halter an der nächsten Wand (die Zelle muss frei sein); ohne Wand daneben passiert nichts. Gibt zurück, ob er hängt.</summary>
    public bool HolderOnWall(int x, int y, int z, bool lit = true)
    {
        if (!Empty(x, y, z)) return false;
        for (int f = 0; f < 4; f++)
        {
            var (dx, dz) = Facings.Dir(f);
            if (Get(x + dx, y, z + dz) is { } w && IsWall(w))
            {
                Holder(x, y, z, f, lit);
                return true;
            }
        }
        return false;
    }

    /// <summary>Eine Leiter von y0 bis y1 (beide eingeschlossen) in der Säule; <paramref name="facing"/> zeigt zur Wand dahinter.</summary>
    public void Ladder(int x, int y0, int y1, int z, int facing, LadderKind kind)
    {
        for (int y = y0; y <= y1; y++) Set(x, y, z, Ladders.Make(kind, _c.WorldFacing(facing)));
    }

    /// <summary>Eine Marke für den Server. Wo Bewohner auftauchen (Spawn), bleiben Füße und Kopf frei und die Säule ohne Schutt.</summary>
    public void Marker(int x, int y, int z, MarkerKind kind)
    {
        if (kind == MarkerKind.Spawn)
        {
            Clear(x, y, z, x, y + 1, z);
            Reserve(x, z, x, z);
        }
        _c.Marker(x + _sx, y, z + _sz, kind);
    }

    // ---------------- Abschluss ----------------

    /// <summary>Räumt auf und gibt alles ans Werkzeug.</summary>
    public void Flush()
    {
        Prune();
        for (int y = -_down; y < _high - _down; y++)
        for (int z = -_r; z <= _r; z++)
        for (int x = -_r; x <= _r; x++)
        {
            ushort id = _cells[Idx(x, y, z)];
            if (id != None) _c.Set(x, y, z, id);
        }
        foreach (var (x, y, z, rich) in _chests)
            if (_cells[Idx(x, y, z)] == RuinChests.Id(_c.Epoch, rich)) _c.Chest(x, y, z, rich);
    }

    private void Prune()
    {
        var keep = new bool[_cells.Length];
        var open = new Stack<(int X, int Y, int Z)>();
        for (int y = -_down; y < _high - _down; y++)
        for (int z = -_r; z <= _r; z++)
        for (int x = -_r; x <= _r; x++)
        {
            int i = Idx(x, y, z);
            if (_cells[i] == None || !BlockRegistry.IsSolid(_cells[i]) || keep[i]) continue;
            if (NaturalSolid(x, y - 1, z) || NaturalSolid(x, y + 1, z) || NaturalSolid(x - 1, y, z) || NaturalSolid(x + 1, y, z) || NaturalSolid(x, y, z - 1) || NaturalSolid(x, y, z + 1))
            {
                keep[i] = true;
                open.Push((x, y, z));
            }
        }
        int[] dx = [1, -1, 0, 0, 0, 0], dy = [0, 0, 1, -1, 0, 0], dz = [0, 0, 0, 0, 1, -1];
        while (open.Count > 0)
        {
            var (x, y, z) = open.Pop();
            for (int k = 0; k < 6; k++)
            {
                int j = Idx(x + dx[k], y + dy[k], z + dz[k]);
                if (j >= 0 && !keep[j] && _cells[j] != None && BlockRegistry.IsSolid(_cells[j]))
                {
                    keep[j] = true;
                    open.Push((x + dx[k], y + dy[k], z + dz[k]));
                }
            }
        }
        for (int i = 0; i < _cells.Length; i++)
            if (_cells[i] != None && !keep[i] && BlockRegistry.IsSolid(_cells[i])) _cells[i] = BlockIds.Air;

        // Blöcke, die einen Halt brauchen: von unten nach oben (Ranken von oben nach unten)
        for (int y = -_down; y < _high - _down; y++)
        for (int z = -_r; z <= _r; z++)
        for (int x = -_r; x <= _r; x++)
        {
            int i = Idx(x, y, z);
            ushort id = _cells[i];
            if (id == None || id == BlockIds.Air || BlockRegistry.IsSolid(id) || id == BlockIds.Vine) continue;
            bool held;
            if (Ladders.Is(id)) held = WallBehind(x, y, z, Ladders.Facing(id));
            else if (TorchHolders.Is(id)) held = WallBehind(x, y, z, TorchHolders.FacingOf(id));
            else if (BlockRegistry.Get(id).NeedsSupport) held = SolidP(x, y - 1, z);
            else continue;
            if (!held) _cells[i] = BlockIds.Air;
        }
        for (int y = _high - _down - 1; y >= -_down; y--)
        for (int z = -_r; z <= _r; z++)
        for (int x = -_r; x <= _r; x++)
        {
            int i = Idx(x, y, z);
            if (_cells[i] != BlockIds.Vine) continue;
            int up = Idx(x, y + 1, z);
            bool held = SolidP(x, y + 1, z) || up >= 0 && _cells[up] == BlockIds.Vine
                || SolidP(x - 1, y, z) || SolidP(x + 1, y, z) || SolidP(x, y, z - 1) || SolidP(x, y, z + 1);
            if (!held) _cells[i] = BlockIds.Air;
        }
    }

    /// <summary>Steht in der Richtung (im Welt-Sinn des Blocks) hinter der Zelle etwas Festes?</summary>
    private bool WallBehind(int px, int py, int pz, int worldFacing)
    {
        var (dx, dz) = Facings.Dir((worldFacing - _c.Rotation) & 3);
        return SolidP(px + dx, py, pz + dz);
    }
}
