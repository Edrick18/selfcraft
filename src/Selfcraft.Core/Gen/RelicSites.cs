using System.Collections.Concurrent;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Schiffswracks und Tempelruinen: ein eigenes Raster neben den Bauwerken (<see cref="StructureGrid"/>) und großen Orten (<see cref="StructureSites"/>), die beide
/// unverändert bleiben. Je Zelle höchstens ein Fund, der in ihr bleibt und dem anderen ausweicht; alles Übrige im Gelände (Bäume, Höhlen, Lager) weicht ihm aus wie jedem
/// Bauwerk. Alles folgt aus Startzahl und Lage. Ohne Klima (Tests, Werkzeuge) gibt es keine. Die Zahlen sind vorläufig.
/// </summary>
public sealed class RelicSites
{
    public const int CellSize = 256, SpawnClear = 130, TempleClear = 260, Margin = 3;

    /// <summary>Anteil der Zellen am Meer mit einem Wrack und der übrigen mit einem Tempel, sofern sich ein Platz findet.</summary>
    public const double WreckShare = 0.62, NearWreckShare = 0.95, TempleShare = 0.34;

    /// <summary>So viel Höhenunterschied darf der Grund unter einem Wrack haben, längs und quer, und unter einem Tempel.</summary>
    private const int Along = 6, Across = 3, TempleSlope = 4;

    private const int Sea = WorldConstants.SeaLevel;

    private readonly TerrainGenerator _gen;
    private readonly StructureGrid _grid;
    private readonly ConcurrentDictionary<(int, int), Lazy<StructurePlan?>> _cells = new();

    internal RelicSites(TerrainGenerator gen, StructureGrid grid) => (_gen, _grid) = (gen, grid);

    private bool Off => _gen.MeanTemperature is null || !_gen.Relics;

    public StructurePlan? PlanOfCell(int cx, int cz) => Off ? null : _cells.GetOrAdd((cx, cz), k => new Lazy<StructurePlan?>(() => Compute(k.Item1, k.Item2))).Value;

    internal void PlansIn(int x0, int z0, int x1, int z1, List<StructurePlan> into)
    {
        if (Off) return;
        for (int cz = z0 >> 8; cz <= z1 >> 8; cz++)
        for (int cx = x0 >> 8; cx <= x1 >> 8; cx++)
            if (PlanOfCell(cx, cz) is { } p && p.Overlaps(x0, z0, x1, z1)) into.Add(p);
    }

    private StructurePlan? Compute(int cx, int cz)
    {
        long salt = _gen.Seed ^ 0x5E11C5;
        double U(int k) => Hashing.Unit(salt, cx, k, cz);
        int x0 = cx * CellSize, z0 = cz * CellSize;
        double dx = x0 + CellSize / 2.0 - WorldConstants.WorldCenter, dz = z0 + CellSize / 2.0 - WorldConstants.WorldCenter, far = System.Math.Sqrt(dx * dx + dz * dz);
        if (far + CellSize < SpawnClear) return null;
        double pos = StructureGrid.EpochPosition(far, U(1)) + (U(2) - 0.5) * 0.9;
        var sailed = (Epoch)System.Math.Clamp((int)System.Math.Floor(pos), 0, (int)Epoch.Industry);
        if (U(3) < (sailed <= Epoch.Copper ? NearWreckShare : WreckShare) && Wreck(sailed) is { } wreck) return wreck; // nah am Start gibt es wenige Felder, dort öfter
        if (U(4) >= TempleShare) return null;
        var epoch = (Epoch)System.Math.Clamp((int)System.Math.Floor(pos), (int)Epoch.Stone, (int)Epoch.Mechanics);
        for (int i = 0; i < 5; i++)
        {
            int r = TempleStructures.Defs.Max(d => d.Radius);
            var (x, z) = Spot(200 + i, r);
            if (!Clear(x, z, r, TempleClear) || !Open(x, z) || new SiteSearch(_gen, cx >> 1, cz >> 1).Level(x, z, r, TempleSlope) is not { } ground || Taken(x, z, r) || !Even(x, z, r, ground)) continue;
            return StructurePlan.At(_gen, TempleStructures.DefFor(_gen.ZoneAt(x, z), epoch, _gen, x, z), x, z, ground, (int)(U(5) * 4), Hashing.Hash(salt, cx, 6, cz).GetHashCode());
        }
        return null;

        (int X, int Z) Spot(int k, int r)
        {
            int room = CellSize - 2 * (r + Margin);
            return (x0 + r + Margin + (int)(U(k) * room), z0 + r + Margin + (int)(U(k + 50) * room));
        }

        StructurePlan? Wreck(Epoch epoch)
        {
            int kind = ShipWrecks.FormFor(epoch, U(7)), r = ShipWrecks.Forms[kind].Radius, rotation = (int)(U(8) * 4);
            var wet = new List<(int X, int Z)>();
            var dry = new List<(int X, int Z)>();
            for (int i = 0; i < 10; i++)
            {
                var at = Spot(20 + i, r);
                var g = _gen.GroundWithoutLakes(at.X, at.Z);
                if (g.Flooded && g.Water == Sea) wet.Add(at); else if (!g.Flooded) dry.Add(at);
                if (i == 4 && wet.Count == 0) return null; // mitten im Land
            }
            if (wet.Count == 0) return null;
            bool beach = U(9) < 0.5 && dry.Count > 0;
            for (int i = 0; beach && i < 4; i++)
            {
                // zwischen einer Stelle im Meer und einer an Land liegt irgendwo die Küste
                var (a, b) = (wet[(int)(U(30 + i) * wet.Count)], dry[(int)(U(34 + i) * dry.Count)]);
                for (int k = 0; k < 8; k++)
                {
                    var mid = ((a.X + b.X) / 2, (a.Z + b.Z) / 2);
                    if (_gen.GroundWithoutLakes(mid.Item1, mid.Item2) is { Flooded: true, Water: Sea }) a = mid; else b = mid;
                }
                int inland = System.Math.Abs(dry[0].X - a.X) >= System.Math.Abs(dry[0].Z - a.Z) ? dry[0].X > a.X ? 0 : 2 : dry[0].Z > a.Z ? 1 : 3;
                foreach (int turn in new[] { inland, (inland + 1) & 3 })
                    if (Seat(a.X, a.Z, turn, WreckSeat.Beach) is { } plan) return plan;
            }
            foreach (var (x, z) in wet.Take(6))
                for (int turn = 0; turn < 2; turn++)
                    if (Seat(x, z, rotation + turn, WreckSeat.SeaFloor) is { } plan) return plan;
            return null;

            StructurePlan? Seat(int x, int z, int turn, WreckSeat seat)
            {
                var form = ShipWrecks.Forms[kind];
                int hl = form.Length / 16, hb = form.HalfBeam / 8 + 1;
                if (x - r < x0 + Margin || z - r < z0 + Margin || x + r >= x0 + CellSize - Margin || z + r >= z0 + CellSize - Margin || !Clear(x, z, r, SpawnClear)) return null;
                var (ux, uz) = (turn & 3) switch { 0 => (1, 0), 1 => (0, 1), 2 => (-1, 0), _ => (0, -1) };
                Span<int> keel = stackalloc int[5];
                int wetEnds = 0, low = int.MaxValue, high = 0;
                for (int i = 0; i < 5; i++)
                {
                    int px = x + ux * hl * (i - 2) / 2, pz = z + uz * hl * (i - 2) / 2;
                    var g = _gen.GroundWithoutLakes(px, pz);
                    if (g.Flooded && g.Water != Sea) return null;
                    if (g.Flooded) wetEnds++;
                    keel[i] = g.Height;
                    (low, high) = (System.Math.Min(low, g.Height), System.Math.Max(high, g.Height));
                    foreach (int s in new[] { -hb, hb })
                        if (System.Math.Abs(_gen.GroundWithoutLakes(px - uz * s, pz + ux * s).Height - g.Height) > Across) return null;
                }
                if (high - low > Along) return null;
                int ground = keel[2];
                if (seat == WreckSeat.Beach)
                {
                    if (wetEnds is 0 or 5 || high > Sea + 4 || low < Sea - 6 || ground < Sea - 3) return null;
                    for (int i = 0; i < 5; i += 4) // auf Sand oder Kies, nicht in der Wiese
                        if (keel[i] >= Sea && _gen.TopAt(x + ux * hl * (i - 2) / 2, z + uz * hl * (i - 2) / 2) is var top && !MoreSands.IsSand(top) && !MoreSands.IsGravel(top)) return null;
                }
                else
                {
                    if (wetEnds < 5 || high > Sea - (kind == 0 ? 3 : 5)) return null;
                    if (_gen.SeaFreezes(x, z)) // im Packeis steckt das Schiff, wenn es auf Grund sitzt
                    {
                        if (high <= Sea - 8 && ground < Sea - 9) seat = WreckSeat.SeaFloor; else seat = WreckSeat.Ice;
                    }
                }
                if (_gen.RiverAt(x, z).Edge < hl + 6 && seat == WreckSeat.Beach || !Open(x, z) || Taken(x, z, r)) return null;
                return StructurePlan.At(_gen, ShipWrecks.DefFor(kind, epoch, seat), x, z, ground, turn, Hashing.Hash(salt, cx, 10, cz).GetHashCode());
            }
        }
    }

    private bool Clear(int x, int z, int r, int from)
    {
        double dx = System.Math.Max(0, System.Math.Abs(x - WorldConstants.WorldCenter) - r), dz = System.Math.Max(0, System.Math.Abs(z - WorldConstants.WorldCenter) - r);
        return dx * dx + dz * dz >= (double)from * from && _gen.InWorld(x - r, z - r) && _gen.InWorld(x + r, z + r);
    }

    /// <summary>Nicht zwischen Felsnadeln, im großen Sumpf, oder am Einsturzloch, wie alle Bauwerke; überhängender Fels weicht selbst aus.</summary>
    private bool Open(int x, int z) => !_gen.NeedlesAt(x, z) && _gen.MarshAt(x, z) <= 0.5 && !_gen.SinkholeNear(x, z, TerrainGenerator.SinkSites);

    /// <summary>Die Suche nach ebenem Grund tastet nur grob ab: Hier darf auch kein einzelner Felsturm und keine Schlucht dazwischen liegen.</summary>
    private bool Even(int x, int z, int r, int ground)
    {
        for (int dz = -r; dz <= r; dz += 3)
        for (int dx = -r; dx <= r; dx += 3)
            if (System.Math.Abs(_gen.SurfaceHeight(x + dx, z + dz) - ground) > TempleSlope + 2) return false;
        return true;
    }

    /// <summary>Steht hier schon ein Bauwerk oder ein Teil eines großen Orts?</summary>
    private bool Taken(int x, int z, int r) => _grid.BuiltIn(x - r - 4, z - r - 4, x + r + 4, z + r + 4).Count > 0;
}
