using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Bauplatz für verfallene Bauwerke (Steinzeit, Kupferzeit): man baut erst "heil" in einen Zwischenspeicher, lässt dann verwittern
/// (<see cref="Weather"/>), und was nicht mehr am Boden hängt, stürzt ein (<see cref="Collapse"/>, danach fällt Schutt, <see cref="Rubble"/>).
/// Gras und Ranken wachsen darüber (<see cref="Overgrow"/>), und <see cref="Commit"/> schreibt das Ergebnis in den Bauplan. So kann kein Block
/// frei in der Luft stehen, gleich was der Zufall wegnimmt. Aller Zufall ist ortsgebunden (<see cref="StructureContext.Roll"/>), jeder Chunk
/// baut also dasselbe. Koordinaten wie im <see cref="StructureContext"/>: Planungskoordinaten, y = 0 ist der Boden in der Mitte.
/// </summary>
public sealed class RuinSite
{
    private readonly StructureContext _c;
    private readonly int _r, _n;
    private readonly int[] _floor; // Höhe des obersten Bodenblocks je Säule im Grundriss (nach dem Ebnen)
    private readonly Dictionary<(int X, int Y, int Z), ushort> _b = new();
    private readonly HashSet<(int, int, int)> _free = new(); // Zellen, die der Plan frei hält (Wege, Türen, Truhenplätze)
    private readonly HashSet<(int, int, int)> _keep = new(); // Blöcke, die nicht verwittern
    private readonly List<(int X, int Y, int Z, ushort Id)> _fallen = [];
    private readonly List<(int X, int Y, int Z, bool Rich)> _chests = [];
    private readonly List<(int X, int Y, int Z, MarkerKind Kind)> _markers = [];

    public RuinSite(StructureContext c)
    {
        _c = c;
        _r = c.Radius;
        _n = 2 * _r + 1;
        _floor = new int[_n * _n];
        for (int z = -_r; z <= _r; z++)
        for (int x = -_r; x <= _r; x++) _floor[(z + _r) * _n + x + _r] = c.Ground(x, z);
    }

    public StructureContext C => _c;
    public int Radius => _r;

    public bool Inside(int x, int z) => x >= -_r && x <= _r && z >= -_r && z <= _r;

    /// <summary>Höhe des obersten Bodenblocks in dieser Säule (nach dem Ebnen), außerhalb des Grundrisses das Gelände.</summary>
    public int Floor(int x, int z) => Inside(x, z) ? _floor[(z + _r) * _n + x + _r] : _c.Ground(x, z);

    // ---------------- Gelände ----------------

    /// <summary>
    /// Ebnet ein Quadrat bis <paramref name="half"/> (wie <see cref="StructureContext.Pad"/>) und legt außen herum bis zum Halbmesser einen
    /// sanften Rand, der vom flachen Boden zum Gelände hinüberführt (keine Kante).
    /// </summary>
    public void Level(int half, ushort top = BlockIds.Grass)
    {
        _c.Pad(-half, -half, half, half, top);
        int band = _r - half;
        for (int z = -_r; z <= _r; z++)
        for (int x = -_r; x <= _r; x++)
        {
            int d = System.Math.Max(System.Math.Abs(x), System.Math.Abs(z));
            int i = (z + _r) * _n + x + _r;
            if (d <= half) { _floor[i] = 0; continue; }
            int h = _c.Ground(x, z);
            int t = (int)System.Math.Round(h * (double)(d - half) / (band + 1));
            _floor[i] = t;
            if (t == h) continue;
            for (int y = t + 1; y <= System.Math.Max(h, t) + 16; y++) _c.Set(x, y, z, BlockIds.Air);
            for (int y = h + 1; y < t; y++) _c.Set(x, y, z, BlockIds.Dirt);
            _c.Set(x, t, z, _c.PlotTop(x, z, top));
        }
    }

    /// <summary>Wie <see cref="StructureContext.Foundation"/>, aber in den Zwischenspeicher.</summary>
    public void Foundation(int x, int z, ushort id, int maxDepth = 12)
    {
        int bottom = System.Math.Max(_c.Ground(x, z), -maxDepth);
        for (int y = -1; y >= bottom; y--) Put(x, y, z, id);
    }

    // ---------------- Blöcke setzen ----------------

    public void Put(int x, int y, int z, ushort id) => _b[(x, y, z)] = id;

    public void PutChance(double p, int x, int y, int z, ushort id, int salt = 0)
    {
        if (_c.Chance(p, x, y, z, salt)) Put(x, y, z, id);
    }

    public void Box(int x0, int y0, int z0, int x1, int y1, int z1, ushort id)
    {
        for (int y = System.Math.Min(y0, y1); y <= System.Math.Max(y0, y1); y++)
        for (int z = System.Math.Min(z0, z1); z <= System.Math.Max(z0, z1); z++)
        for (int x = System.Math.Min(x0, x1); x <= System.Math.Max(x0, x1); x++) Put(x, y, z, id);
    }

    /// <summary>Vier Wände um das Rechteck (ohne Boden und Decke).</summary>
    public void Walls(int x0, int z0, int x1, int z1, int y0, int y1, ushort id)
    {
        int ax = System.Math.Min(x0, x1), bx = System.Math.Max(x0, x1), az = System.Math.Min(z0, z1), bz = System.Math.Max(z0, z1);
        for (int y = y0; y <= y1; y++)
        for (int z = az; z <= bz; z++)
        for (int x = ax; x <= bx; x++)
            if (x == ax || x == bx || z == az || z == bz) Put(x, y, z, id);
    }

    /// <summary>Eine Säule von y0 bis y1.</summary>
    public void Column(int x, int z, int y0, int y1, ushort id) => Box(x, y0, z, x, y1, z, id);

    /// <summary>Runde Scheibe mit Halbmesser r (Bruchteile erlaubt) in der Höhe y.</summary>
    public void Disc(double cx, double cz, double r, int y, ushort id)
    {
        int ir = (int)System.Math.Ceiling(r);
        for (int z = (int)System.Math.Round(cz) - ir; z <= (int)System.Math.Round(cz) + ir; z++)
        for (int x = (int)System.Math.Round(cx) - ir; x <= (int)System.Math.Round(cx) + ir; x++)
            if ((x - cx) * (x - cx) + (z - cz) * (z - cz) <= r * r) Put(x, y, z, id);
    }

    /// <summary>Räumt den Quader aus (Luft) und hält ihn frei: Schutt, Gras und Ranken kommen dort nicht hin.</summary>
    public void Open(int x0, int y0, int z0, int x1, int y1, int z1)
    {
        for (int y = System.Math.Min(y0, y1); y <= System.Math.Max(y0, y1); y++)
        for (int z = System.Math.Min(z0, z1); z <= System.Math.Max(z0, z1); z++)
        for (int x = System.Math.Min(x0, x1); x <= System.Math.Max(x0, x1); x++)
        {
            Put(x, y, z, BlockIds.Air);
            _free.Add((x, y, z));
        }
    }

    /// <summary>Hält den Quader frei von selbst gesetztem Schutt, Gras und Ranken, ohne etwas auszuräumen.</summary>
    public void Reserve(int x0, int y0, int z0, int x1, int y1, int z1)
    {
        for (int y = System.Math.Min(y0, y1); y <= System.Math.Max(y0, y1); y++)
        for (int z = System.Math.Min(z0, z1); z <= System.Math.Max(z0, z1); z++)
        for (int x = System.Math.Min(x0, x1); x <= System.Math.Max(x0, x1); x++) _free.Add((x, y, z));
    }

    /// <summary>Diese Blöcke verwittern nicht (Stufen und Plätze, die sicher bleiben sollen).</summary>
    public void Keep(int x0, int y0, int z0, int x1, int y1, int z1)
    {
        for (int y = System.Math.Min(y0, y1); y <= System.Math.Max(y0, y1); y++)
        for (int z = System.Math.Min(z0, z1); z <= System.Math.Max(z0, z1); z++)
        for (int x = System.Math.Min(x0, x1); x <= System.Math.Max(x0, x1); x++) _keep.Add((x, y, z));
    }

    public void Chest(int x, int y, int z, bool rich = false)
    {
        Put(x, y, z, RuinChests.Id(_c.Epoch, rich));
        _chests.Add((x, y, z, rich));
        _free.Add((x, y, z));
        _keep.Add((x, y, z));
    }

    /// <summary>Merkt eine Stelle für den Server. Ein Spawn-Platz hält seine Zelle und die darüber frei.</summary>
    public void Marker(int x, int y, int z, MarkerKind kind)
    {
        _markers.Add((x, y, z, kind));
        if (kind != MarkerKind.Spawn) return;
        _free.Add((x, y, z));
        _free.Add((x, y + 1, z));
    }

    /// <summary>Leiter an einer Wand; <paramref name="facing"/> zeigt im Plan zur Wand (0 Norden, 1 Osten, 2 Süden, 3 Westen).</summary>
    public ushort Ladder(LadderKind kind, int facing) => Ladders.Make(kind, _c.WorldFacing(facing));

    // ---------------- Abfragen ----------------

    public ushort Get(int x, int y, int z) =>
        _b.TryGetValue((x, y, z), out var id) ? id : y <= Floor(x, z) ? BlockIds.Stone : BlockIds.Air;

    public bool Solid(int x, int y, int z) => BlockRegistry.IsSolid(Get(x, y, z));

    public bool Opaque(int x, int y, int z) => BlockRegistry.IsOpaque(Get(x, y, z));

    /// <summary>Ist die Zelle leer (Luft, nichts darin) und nicht dem Plan vorbehalten?</summary>
    private bool Vacant(int x, int y, int z) => Get(x, y, z) == BlockIds.Air && !_free.Contains((x, y, z)) && Inside(x, z);

    /// <summary>Weicher Zufall von 0 bis 1 über die Fläche (Wert-Rauschen), <paramref name="scale"/> Blöcke je Welle.</summary>
    public double Noise(double x, double z, double scale, int salt = 5)
    {
        double fx = x / scale, fz = z / scale;
        int ix = (int)System.Math.Floor(fx), iz = (int)System.Math.Floor(fz);
        double tx = fx - ix, tz = fz - iz;
        tx = tx * tx * (3 - 2 * tx);
        tz = tz * tz * (3 - 2 * tz);
        double a = _c.Roll(ix, 77, iz, salt), b = _c.Roll(ix + 1, 77, iz, salt), c = _c.Roll(ix, 77, iz + 1, salt), d = _c.Roll(ix + 1, 77, iz + 1, salt);
        return (a + (b - a) * tx) * (1 - tz) + (c + (d - c) * tx) * tz;
    }

    // ---------------- Verfall ----------------

    private List<KeyValuePair<(int X, int Y, int Z), ushort>> Sorted() =>
        _b.OrderBy(k => k.Key.Y).ThenBy(k => k.Key.Z).ThenBy(k => k.Key.X).ToList();

    /// <summary>
    /// Lässt verwittern: jeder Block über dem Boden (außer Truhen und den mit <see cref="Keep"/> geschützten) fällt mit der
    /// Wahrscheinlichkeit weg, die <paramref name="chance"/> für ihn nennt. An seiner Stelle steht dann <paramref name="behind"/>
    /// (etwa Erde hinter einer Wand im Hügel), sonst Luft.
    /// </summary>
    public void Weather(Func<int, int, int, ushort, double> chance, int salt = 11, ushort behind = BlockIds.Air)
    {
        foreach (var (k, id) in Sorted())
        {
            if (id == BlockIds.Air || RuinChests.Is(id) || _keep.Contains(k) || k.Y <= Floor(k.X, k.Z)) continue;
            double p = chance(k.X, k.Y, k.Z, id);
            if (p <= 0 || _c.Roll(k.X, k.Y, k.Z, salt) >= p) continue;
            if (BlockRegistry.IsSolid(id)) _fallen.Add((k.X, k.Y, k.Z, id));
            if (behind == BlockIds.Air) _b.Remove(k);
            else _b[k] = behind;
        }
    }

    /// <summary>Was keinen Halt mehr nach unten oder zur Seite zum Boden hat, stürzt ein (feste Blöcke, über die Nachbarn verbunden).</summary>
    public void Collapse()
    {
        var solid = new HashSet<(int X, int Y, int Z)>();
        foreach (var (k, id) in _b)
            if (BlockRegistry.IsSolid(id)) solid.Add(k);
        var held = new HashSet<(int X, int Y, int Z)>();
        var queue = new Queue<(int X, int Y, int Z)>();
        foreach (var k in solid)
            if (k.Y <= Floor(k.X, k.Z) || !_b.ContainsKey((k.X, k.Y - 1, k.Z)) && k.Y - 1 <= Floor(k.X, k.Z))
            {
                held.Add(k);
                queue.Enqueue(k);
            }
        ReadOnlySpan<(int, int, int)> around = [(1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1)];
        while (queue.Count > 0)
        {
            var k = queue.Dequeue();
            foreach (var (dx, dy, dz) in around)
            {
                var n = (k.X + dx, k.Y + dy, k.Z + dz);
                if (solid.Contains(n) && held.Add(n)) queue.Enqueue(n);
            }
        }
        foreach (var k in solid.OrderBy(k => k.Y).ThenBy(k => k.Z).ThenBy(k => k.X))
            if (!held.Contains(k))
            {
                _fallen.Add((k.X, k.Y, k.Z, _b[k]));
                _b.Remove(k);
            }
    }

    /// <summary>
    /// Schutt am Fuß: von den heruntergefallenen Blöcken landet mit der Wahrscheinlichkeit <paramref name="p"/> einer in der Nähe auf dem
    /// Boden, als loser Brocken (<paramref name="pebble"/>) oder, mit <paramref name="asBlock"/>, als ganzer Block seiner Art.
    /// </summary>
    public void Rubble(double p, ushort pebble = BlockIds.LooseStones, double asBlock = 0.3, int salt = 31)
    {
        foreach (var (x, y, z, id) in _fallen.OrderBy(f => f.Y).ThenBy(f => f.Z).ThenBy(f => f.X).ToList())
        {
            if (!_c.Chance(p, x, y, z, salt)) continue;
            int lx = x + (int)(_c.Roll(x, y, z, salt + 1) * 3) - 1, lz = z + (int)(_c.Roll(x, y, z, salt + 2) * 3) - 1;
            if (!Inside(lx, lz)) continue;
            int fy = Floor(lx, lz) + 1;
            bool block = _c.Chance(asBlock, x, y, z, salt + 3);
            // der erste freie Platz darüber (höchstens zwei Blöcke hoch geschüttet)
            for (int h = 0; h < 2; h++)
            {
                if (!Vacant(lx, fy + h, lz)) continue;
                if (block && BlockRegistry.IsSolid(id) && Solid(lx, fy + h - 1, lz)) Put(lx, fy + h, lz, id);
                else if (Opaque(lx, fy + h - 1, lz)) Put(lx, fy + h, lz, pebble);
                break;
            }
        }
    }

    /// <summary>
    /// Ein Haufen (Schutt, Schlacke, Abraum): rund, bis zu <paramref name="h"/> Blöcke hoch, der Rand unregelmäßig. <paramref name="pick"/> wählt den
    /// Block an einer Stelle (x, y, z). Der Haufen steht auf dem Boden und füllt nur leere Zellen.
    /// </summary>
    public void Heap(double cx, double cz, double r, int h, Func<int, int, int, ushort> pick, int salt = 61)
    {
        int ir = (int)System.Math.Ceiling(r), mx = (int)System.Math.Round(cx), mz = (int)System.Math.Round(cz);
        for (int z = mz - ir; z <= mz + ir; z++)
        for (int x = mx - ir; x <= mx + ir; x++)
        {
            if (!Inside(x, z)) continue;
            double d = System.Math.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz)) / r;
            if (d >= 1) continue;
            int top = (int)System.Math.Round(h * (1 - d * d) * (0.7 + 0.6 * _c.Roll(x, 3, z, salt)));
            for (int y = 1; y <= top; y++)
            {
                int wy = Floor(x, z) + y;
                if (Vacant(x, wy, z)) Put(x, wy, z, pick(x, y, z));
            }
        }
    }

    /// <summary>Streut lose Dinge oder Pflanzen auf den Boden im Rechteck (wo noch nichts steht).</summary>
    public void Scatter(int x0, int z0, int x1, int z1, ushort id, double p, int salt = 51)
    {
        for (int z = System.Math.Min(z0, z1); z <= System.Math.Max(z0, z1); z++)
        for (int x = System.Math.Min(x0, x1); x <= System.Math.Max(x0, x1); x++)
        {
            if (!Inside(x, z)) continue;
            int y = Floor(x, z) + 1;
            if (Vacant(x, y, z) && Opaque(x, y - 1, z) && _c.Roll(x, y, z, salt) < p) Put(x, y, z, id);
        }
    }

    /// <summary>Höhe des obersten festen Blocks in dieser Säule (der Boden oder ein Haufen darauf).</summary>
    public int Top(int x, int z)
    {
        int f = Floor(x, z);
        for (int y = f + 14; y > f; y--)
            if (_b.TryGetValue((x, y, z), out var id) && BlockRegistry.IsSolid(id)) return y;
        return f;
    }

    /// <summary>Wie <see cref="Scatter"/>, aber obenauf: auf Haufen, Dächern und Mauerkronen (zum Beispiel Erzbrocken auf einem Steinhaufen).</summary>
    public void Sprinkle(int x0, int z0, int x1, int z1, ushort id, double p, int salt = 71)
    {
        for (int z = System.Math.Min(z0, z1); z <= System.Math.Max(z0, z1); z++)
        for (int x = System.Math.Min(x0, x1); x <= System.Math.Max(x0, x1); x++)
        {
            if (!Inside(x, z)) continue;
            int y = Top(x, z) + 1;
            if (Vacant(x, y, z) && Opaque(x, y - 1, z) && _c.Roll(x, y, z, salt) < p) Put(x, y, z, id);
        }
    }

    /// <summary>
    /// Bewuchs: auf Erde, Gras und Lehm (<paramref name="soil"/>) wächst hohes Gras, an hohen Wänden hängen Ranken (bis zu drei Blöcke lang).
    /// </summary>
    public void Overgrow(double grass, double vine, Func<ushort, bool>? soil = null, int salt = 41)
    {
        soil ??= id => id is BlockIds.Dirt or BlockIds.Grass or BlockIds.Cob;
        foreach (var (k, id) in Sorted())
        {
            if (!BlockRegistry.IsSolid(id) || k.Y <= Floor(k.X, k.Z)) continue;
            if (grass > 0 && soil(id) && Vacant(k.X, k.Y + 1, k.Z) && _c.Roll(k.X, k.Y, k.Z, salt) < grass) Put(k.X, k.Y + 1, k.Z, BlockIds.TallGrass);
            if (vine <= 0 || k.Y < 2) continue;
            for (int f = 0; f < 4; f++)
            {
                var (dx, dz) = Facings.Dir(f);
                if (_c.Roll(k.X, k.Y, k.Z, salt + 1 + f) >= vine) continue;
                for (int len = 0, y = k.Y; len < 3; len++, y--)
                {
                    int vx = k.X + dx, vz = k.Z + dz;
                    if (!Vacant(vx, y, vz) || !Solid(k.X, y, k.Z)) break;
                    Put(vx, y, vz, BlockIds.Vine);
                    if (_c.Roll(vx, y, vz, salt + 9) < 0.45) break;
                }
            }
        }
    }

    // ---------------- Übergabe ----------------

    /// <summary>
    /// Schreibt alles in den Bauplan. Vorher fliegt heraus, was keinen Halt hat: Pflanzen und lose Brocken brauchen einen vollen Block
    /// darunter, Leitern eine Wand dahinter, Ranken irgendeinen festen Nachbarn.
    /// </summary>
    public void Commit()
    {
        // ein Spawn-Platz bleibt begehbar, auch wenn ein späterer Schritt des Plans einen Block hineingesetzt hat
        foreach (var (x, y, z, kind) in _markers)
        {
            if (kind != MarkerKind.Spawn) continue;
            if (Solid(x, y, z)) Put(x, y, z, BlockIds.Air);
            if (Solid(x, y + 1, z)) Put(x, y + 1, z, BlockIds.Air);
        }
        foreach (var (k, id) in Sorted())
        {
            if (id == BlockIds.Air) continue;
            if (BlockRegistry.IsSolid(id) && !BlockRegistry.Get(id).NeedsSupport) continue;
            bool ok;
            if (Ladders.Is(id))
            {
                var (dx, dz) = Facings.Dir((Ladders.Facing(id) - _c.Rotation) & 3);
                ok = Solid(k.X + dx, k.Y, k.Z + dz);
            }
            else if (id == BlockIds.Vine)
                ok = Solid(k.X + 1, k.Y, k.Z) || Solid(k.X - 1, k.Y, k.Z) || Solid(k.X, k.Y, k.Z + 1) || Solid(k.X, k.Y, k.Z - 1) || Solid(k.X, k.Y + 1, k.Z);
            else if (BlockRegistry.Get(id).NeedsSupport) ok = Opaque(k.X, k.Y - 1, k.Z);
            else ok = true;
            if (!ok) _b.Remove(k);
        }
        foreach (var (k, id) in Sorted()) _c.Set(k.X, k.Y, k.Z, id);
        foreach (var (x, y, z, rich) in _chests)
            if (_b.TryGetValue((x, y, z), out var id) && RuinChests.Is(id)) _c.Chest(x, y, z, rich);
        foreach (var (x, y, z, kind) in _markers) _c.Marker(x, y, z, kind);
    }
}
