using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Die Gruppe Natur in der Welt (<see cref="Nature"/>): Rinnsale, die aus Fels und Hang treten, hängende Flechten in feuchten Wäldern und die Auswahl der
/// weiteren Arten auf dem Riff. Alle Zahlen vorläufig (Claude), wo nicht anders vermerkt.
/// </summary>
public sealed partial class TerrainGenerator
{
    // ---------------- Riff ----------------

    /// <summary>Alle lebenden Farben je Wuchs, die ersten zwölf Korallen und die weiteren.</summary>
    private static readonly ushort[][] ReefKinds = [.. new[] { ReefForm.Staghorn, ReefForm.Brain, ReefForm.Fan, ReefForm.Plate, ReefForm.Tube, ReefForm.Shrub }.Select(form =>
        (ushort[])[.. form <= ReefForm.Plate ? Enumerable.Range(0, Waterlife.CoralColors).Select(c => Waterlife.Coral((CoralForm)(int)form, c)) : [], .. Nature.CoralsOf(form)])];

    /// <summary>Alle Seeanemonen und alle Schwämme des warmen Meeres.</summary>
    private static readonly ushort[] ReefAnemones = [BlockIds.SeaAnemone, .. Enumerable.Range(0, Nature.Anemones.Length).Select(i => (ushort)(BlockIds.MoreAnemone0 + i))],
        ReefSponges = [BlockIds.Sponge, BlockIds.TubeSponge, .. Enumerable.Range(0, 12).Select(i => (ushort)(BlockIds.MoreSponge0 + i))];

    /// <summary>So oft steht auf dem Riff ein bleiches Skelett.</summary>
    private const double DeadOnReef = 0.03;

    private static ushort PickOf(ushort[] kinds, double u) => kinds[System.Math.Min(kinds.Length - 1, (int)(u * kinds.Length))];

    /// <summary>Aufwuchs am Riff: in einer Kolonie eine Art und Farbe.</summary>
    private static ushort GrowthOf(double u) => (ushort)(BlockIds.ReefCrust0 + System.Math.Min(BlockIds.GrowthEnd - BlockIds.ReefCrust0 - 1, (int)(u * (BlockIds.GrowthEnd - BlockIds.ReefCrust0))));

    // ---------------- Teichbinse ----------------

    /// <summary>Hier steht am Ufer Teichbinse statt Schilf (Vintage Story, blockpatches: 3 bis 20 °C, Regen 0,2 bis 0,8, nicht im dichten Wald).</summary>
    private bool TuleHere(int x, int z, int h) =>
        MeanTemperature is { } mean && mean(x, z) is >= 3 and <= 20 && Rain(x, z, h) / 255 is >= 0.2 and <= 0.8
        && _forest.Noise(x / 27.0, 76.3, z / 27.0) + (Hashing.Unit(Seed + 5408, x, 0, z) - 0.5) * 0.12 > 0.06;

    // ---------------- Rinnsale ----------------

    /// <summary>In so vielen Chunk-Säulen sucht sich im regenreichen Land ein Rinnsal einen Weg; im Flachen findet es keinen.</summary>
    public const double RivuletShare = 0.4;

    private const int RivuletTries = 14, RivuletLongest = 18, RivuletFlat = 3, RivuletDrop = 3;

    /// <summary>Regen, ab dem Wasser aus dem Hang tritt, und ab dem es überall geschieht (0 bis 255); darunter und unter diesem Jahresmittel keines.</summary>
    private const double RivuletRainFrom = 70, RivuletRainFull = 150, RivuletTemperature = -1;

    private enum Rill : byte { Pool, Fall }

    /// <summary>
    /// Ein Rinnsal dieser Chunk-Säule, oder null. Es beginnt mit einer Quelle in einer Felswand oder am Hang und läuft Stufe um Stufe abwärts: Auf jeder
    /// Stufe steht eine Quelle im Boden, von der Kante fällt fließendes Wasser auf die nächste. So steht es genau, wie der Server es ausrechnen würde
    /// (<see cref="Settled"/>, <c>GameServer.WantedWaterLevel</c>): es breitet sich nirgends aus und versiegt nicht. Es bleibt ganz in seiner Chunk-Säule.
    /// </summary>
    private Dictionary<(int X, int Y, int Z), Rill>? RivuletIn(int x0, int z0, in GroundPatch ground)
    {
        int cx = FloorDiv(x0, S), cz = FloorDiv(z0, S);
        if (MeanTemperature is null || ground.Highest - ground.Lowest < RivuletDrop) return null;
        if (Hashing.Unit(Seed + 5830, cx, 0, cz) >= RivuletShare * SmoothStep(RivuletRainFrom, RivuletRainFull, Rain(x0 + S / 2, z0 + S / 2, Sea))) return null;
        if (_structures.PlansIn(x0, z0, x0 + S - 1, z0 + S - 1).Any() || TradeCampNear(x0 + S / 2, z0 + S / 2, S) is not null) return null;
        for (int i = 0; i < RivuletTries; i++)
        {
            int lx = 2 + (int)(Hashing.Unit(Seed + 5831, cx, i, cz) * (S - 4)), lz = 2 + (int)(Hashing.Unit(Seed + 5832, cx, i, cz) * (S - 4));
            if (Rivulet(x0, z0, lx, lz, i, ground) is { } found) return found;
        }
        return null;
    }

    private Dictionary<(int X, int Y, int Z), Rill>? Rivulet(int x0, int z0, int lx, int lz, int salt, in GroundPatch ground)
    {
        var g = ground[lx, lz];
        if (g.Flooded || g.Height <= Sea + 2 || MeanTemperature!(x0 + lx, z0 + lz) < RivuletTemperature) return null;
        double U(int n) => Hashing.Unit(Seed + 5833, x0 + lx, salt * 64 + n, z0 + lz);
        var cells = new Dictionary<(int, int, int), Rill>();
        var path = new List<(int X, int Z)> { (lx, lz) };
        int start = g.Height, flat = 0;
        // Aus der Wand: die Quelle sitzt im Fels, zwei Blöcke oder mehr über dem Fuß
        int y = g.Height;
        if (Lowest(ground, lx, lz) is var foot && g.Height - foot >= 3) y = foot + 2 + (int)(U(0) * (g.Height - foot - 2));
        while (true)
        {
            var (x, z) = path[^1];
            if (path.Count > RivuletLongest || !Free(x0 + x, z0 + z, x, z, ground)) return null;
            cells[(x, y, z)] = Rill.Pool;
            (int X, int Z)? next = null;
            int lower = 0;
            foreach (var (dx, dz) in RillSides)
            {
                if (path.Contains((x + dx, z + dz)) || ground.Height(x + dx, z + dz) >= y) continue;
                lower++;
                next = (x + dx, z + dz);
            }
            if (lower > 1) return null; // es liefe nach zwei Seiten
            if (lower == 0)
            {
                // eben: ein paar Blöcke weiter im Boden, sonst endet es hier in einer kleinen Lache
                if (flat++ >= RivuletFlat) break;
                int first = (int)(U(10 + path.Count) * 4);
                for (int k = 0; k < 4 && next is null; k++)
                {
                    var (dx, dz) = RillSides[(first + k) & 3];
                    if (!path.Contains((x + dx, z + dz)) && ground.Height(x + dx, z + dz) == y && Inside(x + dx, z + dz)) next = (x + dx, z + dz);
                }
                if (next is null) break;
                path.Add(next.Value);
                continue;
            }
            flat = 0;
            var (nx, nz) = next!.Value;
            if (!Inside(nx, nz)) return null;
            var there = ground[nx, nz];
            int land = System.Math.Max(there.Height, there.Water);
            for (int fy = y; fy > land; fy--) cells[(nx, fy, nz)] = Rill.Fall;
            if (there.Flooded) { y = land; break; } // in den See oder Fluss
            path.Add((nx, nz));
            y = there.Height;
        }
        return start - y >= RivuletDrop && Settled(cells, ground) ? cells : null;

        static bool Inside(int x, int z) => x is >= 1 and < S - 1 && z is >= 1 and < S - 1;
    }

    private static readonly (int X, int Z)[] RillSides = [(1, 0), (0, 1), (-1, 0), (0, -1)];

    private static int Lowest(in GroundPatch ground, int lx, int lz)
    {
        int low = int.MaxValue;
        foreach (var (dx, dz) in RillSides) low = System.Math.Min(low, ground.Height(lx + dx, lz + dz));
        return low;
    }

    private bool Free(int x, int z, int lx, int lz, in GroundPatch ground) => !ground.HasTree(lx, lz) && !IsCaveMouth(x, z) && !NearHotSpring(x, z);

    /// <summary>Bliebe alles so, wenn der Server es nachrechnete? Dieselbe Regel wie dort, auf dem bloßen Boden: jede Zelle und jede freie daneben.</summary>
    private static bool Settled(Dictionary<(int X, int Y, int Z), Rill> cells, in GroundPatch ground)
    {
        var land = ground;
        int Level(int x, int y, int z) => cells.TryGetValue((x, y, z), out var c) ? c == Rill.Pool ? 0 : 1 : land[x, z] is var g && y > g.Height && y <= g.Water ? 0 : -1;
        bool Open(int x, int y, int z) => Level(x, y, z) < 0 && y > land.Height(x, z);
        int Want(int x, int y, int z)
        {
            int best = int.MaxValue, sources = 0;
            foreach (var (dx, dz) in RillSides)
            {
                int level = Level(x + dx, y, z + dz);
                if (level < 0) continue;
                if (level == 0) sources++;
                else if (Open(x + dx, y - 1, z + dz) || Level(x + dx, y - 1, z + dz) >= 0) continue;
                best = System.Math.Min(best, level + 1);
            }
            if (sources >= 2 && !Open(x, y - 1, z)) return 0;
            return Level(x, y + 1, z) >= 0 ? 1 : best <= BlockIds.WaterFlowLevels ? best : -1;
        }
        foreach (var ((x, y, z), kind) in cells)
        {
            if (kind == Rill.Fall && Want(x, y, z) != 1) return false;
            if (kind == Rill.Pool && Open(x, y - 1, z)) return false;
            foreach (var (dx, dy, dz) in RillAround)
                if (Open(x + dx, y + dy, z + dz) && Want(x + dx, y + dy, z + dz) >= 0) return false;
        }
        return true;
    }

    private static readonly (int X, int Y, int Z)[] RillAround = [(1, 0, 0), (-1, 0, 0), (0, 0, 1), (0, 0, -1), (0, -1, 0)];

    /// <summary>Die Rinnsale eines Gebiets (Lage aller Quellen im Boden), für Tests und den Probelauf.</summary>
    public IReadOnlyList<(int X, int Y, int Z)> RivuletNear(int x, int z)
    {
        var pos = new ChunkPos(FloorDiv(x, S), 0, FloorDiv(z, S));
        var o = pos.Origin;
        return RivuletIn(o.X, o.Z, new GroundPatch(this, pos)) is { } found
            ? [.. found.Where(c => c.Value == Rill.Pool).Select(c => (o.X + c.Key.X, c.Key.Y, o.Z + c.Key.Z)).OrderByDescending(c => c.Item2)] : [];
    }

    private void PlaceRivulets(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (ground.Lowest > y0 + S || ground.Highest < y0 || RivuletIn(x0, z0, ground) is not { } cells) return;
        foreach (var ((x, y, z), kind) in cells)
        {
            int ly = y - y0;
            if (ly is >= 0 and < S) chunk.Set(x, ly, z, kind == Rill.Pool ? BlockIds.Water : BlockIds.WaterFlow1);
            // über dem Wasser steht nichts mehr, was Halt braucht
            if (ly + 1 is >= 0 and < S && !cells.ContainsKey((x, y + 1, z)) && BlockRegistry.Get(chunk.Get(x, ly + 1, z)) is { NeedsSupport: true }) chunk.Set(x, ly + 1, z, BlockIds.Air);
        }
    }

    // ---------------- Rinnsale in Höhlen ----------------

    /// <summary>So oft wird je Chunk unter der Erde nach einer Wand gesucht, aus der Wasser tropft.</summary>
    private const int SeepTries = 60;

    /// <summary>
    /// In Höhlen tritt Wasser aus der Wand und fällt in eine Lache am Boden. Alles liegt in einem Chunk: eine Quelle hinter genau einer offenen Seite,
    /// darunter der Fall und im Boden darunter noch eine Quelle.
    /// </summary>
    private void PlaceSeeps(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (MeanTemperature is null || y0 >= ground.Highest) return;
        for (int i = 0; i < SeepTries; i++)
        {
            int U(int n, int room) => (int)(Hashing.Unit(Seed + 5840 + n, x0 + i, y0, z0) * room);
            int x = 2 + U(0, S - 4), y = 4 + U(1, S - 6), z = 2 + U(2, S - 4);
            if (y0 + y > ground.Lowest - 6 || y0 + y < DeepLava + 12) continue;
            bool Rock(int rx, int ry, int rz) => BlockRegistry.IsRock(chunk.Get(rx, ry, rz));
            if (!Rock(x, y, z) || !Rock(x, y - 1, z) || !Rock(x, y + 1, z)) continue;
            int open = -1, solid = 0;
            for (int k = 0; k < 4; k++)
            {
                ushort beside = chunk.Get(x + RillSides[k].X, y, z + RillSides[k].Z);
                if (beside == BlockIds.Air) open = k;
                else if (BlockRegistry.IsOpaque(beside)) solid++;
            }
            if (open < 0 || solid != 3) continue;
            var (ax, az) = (x + RillSides[open].X, z + RillSides[open].Z);
            int floor = y - 1;
            while (floor > 1 && chunk.Get(ax, floor, az) == BlockIds.Air) floor--;
            if (y - floor < 3 || floor <= 1 || !Rock(ax, floor, az) || !Rock(ax, floor - 1, az)) continue;
            if (RillSides.Any(d => !BlockRegistry.IsOpaque(chunk.Get(ax + d.X, floor, az + d.Z)))) continue;
            chunk.Set(x, y, z, BlockIds.Water);
            for (int fy = y; fy > floor; fy--) chunk.Set(ax, fy, az, BlockIds.WaterFlow1);
            chunk.Set(ax, floor, az, BlockIds.Water);
            return;
        }
    }

    // ---------------- Hängende Flechten ----------------

    /// <summary>Unter so vielen Kronensäulen hängt mitten im Bestand eine Flechte.</summary>
    private const double LichenCover = 0.2;

    /// <summary>
    /// Bart- und Spitzenflechten hängen in feuchten, kühlen bis milden Wäldern unter dem Laub. In Vintage Story gibt es sie nur in gebauten Ruinen und an
    /// Mooren; hier hängen sie dort, wo sie in der Natur wachsen.
    /// </summary>
    private void PlaceLichens(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (MeanTemperature is null || ground.Highest + Trees.MaxHeight < y0 || ground.Lowest >= y0 + S) return;
        for (int lz = 0; lz < S; lz++)
        for (int lx = 0; lx < S; lx++)
        {
            int x = x0 + lx, z = z0 + lz;
            double r = Hashing.Unit(Seed + 5820, x, 0, z);
            if (r >= LichenCover) continue;
            double stand = Patch(x, z, 391.3);
            if (r >= Stand(stand, 0.45, LichenCover)) continue;
            int h = ground[lx, lz].Height;
            double mean = MeanTemperature(x, z), rain = Rain(x, z, h) / 255;
            bool beard = mean is >= -6 and <= 13 && rain >= 0.5, lace = mean is >= 6 and <= 20 && rain >= 0.55;
            if (!beard && !lace) continue;
            ushort id = beard && (!lace || Patch(x, z, 393.7) < 0.5) ? BlockIds.BeardLichen : BlockIds.LaceLichen;
            int lowest = System.Math.Max(0, h + 3 - y0);
            for (int ly = S - 2; ly >= lowest; ly--)
            {
                if (chunk.Get(lx, ly, lz) != BlockIds.Air || !Trees.IsLeaves(chunk.Get(lx, ly + 1, lz))) continue;
                int length = 1 + (int)(Hashing.Unit(Seed + 5821, x, ly, z) * 2.6);
                for (int k = 0; k < length && ly - k >= lowest && chunk.Get(lx, ly - k, lz) == BlockIds.Air; k++) chunk.Set(lx, ly - k, lz, id);
                break;
            }
        }
    }

    /// <summary>Zuletzt: Flechten nur in Luft, Rinnsale an Stelle von Boden und Fels.</summary>
    private void PlaceNature(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        PlaceLichens(chunk, x0, y0, z0, ground);
        PlaceRivulets(chunk, x0, y0, z0, ground);
        PlaceSeeps(chunk, x0, y0, z0, ground);
    }
}
