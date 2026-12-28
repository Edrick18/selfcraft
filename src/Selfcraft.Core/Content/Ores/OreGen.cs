using System.Collections.Concurrent;
using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using static System.Math;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Ein Nest eines Erzes oder Flecks eines Gesteins: Mitte, halbe Ausdehnung quer und hoch, Anteil der ersetzten Blöcke. Ein Schlot
/// (<see cref="Pipe"/>) steht senkrecht und ist überall gleich dick.
/// </summary>
public readonly record struct OrePocket(ushort Block, int X, int Y, int Z, double RadiusH, double RadiusV, double Share, int Salt, bool Pipe = false);

/// <summary>Ein Einschlagkrater mit Meteoriten: Mitte, Halbmesser, Tiefe und wie viele Meteoritenblöcke darin liegen.</summary>
public readonly record struct OreCrater(int X, int Z, int Radius, int Depth, int Meteorites, int Salt);

/// <summary>
/// Die Erze und Gesteine des Pakets Ores (Verteilung nach Vintage Story, auf unsere Tiefen umgerechnet). Sie kommen zuallerletzt in den Chunk und
/// ersetzen nur Gestein (beim Krater auch Boden und Bewuchs), alles andere bleibt Block für Block, wie es war. Jede Art hat ihr eigenes Raster: in
/// jeder Masche mit einer gewissen Chance ein Nest, dessen Mitte in einem passenden Gestein liegt.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Liegen in dieser Welt die Erze und Gesteine des Pakets Ores (Tests vergleichen damit)?</summary>
    public bool OreContent { get; init; } = true;

    private sealed record OreSpec(ushort Block, int Cell, double Chance, int Shallow, int Deep, double MinH, double MaxH, double MinV, double MaxV, double Share,
        ushort[] Hosts);

    private const ushort Phyll = OreIds.Phyllite, Perid = OreIds.Peridotite, Kimb = OreIds.Kimberlite;

    private static readonly ushort[] Sediments = [BlockIds.Limestone, BlockIds.Sandstone, Rocks.Claystone, Rocks.Chalk, Rocks.Conglomerate];

    /// <summary>Die neuen Gesteine, in dieser Reihenfolge in den Chunk: spätere überschreiben frühere.</summary>
    private static readonly OreSpec[] RockSpecs =
    [
        new(OreIds.Chert, 48, 0.4, 4, 40, 4, 8, 1, 2.5, 1, [BlockIds.Limestone, Rocks.Chalk]),
        new(OreIds.Phyllite, 96, 0.55, 3, 60, 10, 18, 4, 8, 1, [BlockIds.Slate, Rocks.Gneiss]),
        new(OreIds.Peridotite, 96, 0.45, 35, 90, 7, 12, 4, 7, 1, [BlockIds.Basalt, Rocks.Gneiss, BlockIds.Stone, Rocks.Andesite]),
        new(OreIds.BauxiteRock, 64, 0.5, 3, 10, 5, 9, 1.5, 3, 1, [BlockIds.Limestone, Rocks.Claystone, BlockIds.Sandstone]),
        new(OreIds.RedMarble, 96, 0.3, 5, 50, 5, 9, 2, 4, 1, [BlockIds.Slate, Rocks.Marble]),
        new(OreIds.GreenMarble, 96, 0.3, 5, 50, 5, 9, 2, 4, 1, [BlockIds.Slate, Rocks.Marble]),
        new(OreIds.ObsidianRock, 32, 0.5, 2, 12, 3, 5, 1, 2, 1, [BlockIds.Basalt]),
    ];

    private static readonly OreSpec KimberlitePipes = new(OreIds.Kimberlite, 224, 0.4, 10, 20, 2.2, 3.6, 0, 0, 1, []);

    private static readonly OreSpec[] VeinSpecs =
    [
        new(OreIds.SilverQuartz, 72, 0.5, 15, 80, 2, 3.5, 1, 2, 0.55, [BlockIds.Granite, Rocks.Gneiss, Rocks.Andesite, BlockIds.Stone, BlockIds.Basalt]),
        new(OreIds.SilverGalena, 72, 0.4, 10, 55, 2, 3.5, 1, 2, 0.55, [BlockIds.Limestone, BlockIds.Slate, BlockIds.Sandstone, Rocks.Chalk, Rocks.Marble, Phyll, Rocks.Claystone]),
        new(OreIds.NickelOre, 96, 0.55, 35, 90, 2, 4, 1, 2.5, 0.55, [Rocks.Andesite, BlockIds.Granite, BlockIds.Basalt, Perid, BlockIds.Stone]),
        new(OreIds.IlmeniteOre, 96, 0.4, 30, 90, 2, 3.5, 1, 2, 0.55, [Rocks.Andesite, BlockIds.Granite, BlockIds.Basalt, Perid, Phyll, BlockIds.Slate, Kimb]),
        new(OreIds.RhodochrositeOre, 96, 0.4, 15, 60, 2, 3, 1, 2, 0.55, [.. Sediments, Phyll, BlockIds.Slate]),
        new(OreIds.CinnabarOre, 96, 0.35, 40, 90, 1.5, 3, 1, 2, 0.55, [Rocks.Andesite, BlockIds.Granite, BlockIds.Basalt, Perid, Phyll, BlockIds.Slate]),
        new(OreIds.LapisOre, 96, 0.35, 15, 60, 1.5, 3, 1, 1.5, 0.55, [BlockIds.Limestone, Rocks.Marble, OreIds.RedMarble, OreIds.GreenMarble]),
        new(OreIds.SylviteOre, 96, 0.4, 15, 55, 2, 3.5, 1, 2, 0.6, Sediments),
        new(OreIds.GraphiteOre, 80, 0.4, 15, 70, 2, 3.5, 1, 2, 0.55, [Phyll, BlockIds.Slate, Rocks.Marble, Rocks.Gneiss]),
        new(OreIds.CorundumOre, 96, 0.3, 25, 75, 1.5, 2.5, 1, 1.2, 0.5, [Rocks.Marble, Perid, Phyll, BlockIds.Slate, Rocks.Gneiss]),
        new(OreIds.FluoriteOre, 96, 0.35, 15, 60, 2, 3, 1, 1.5, 0.55, Sediments),
        new(OreIds.EmeraldOre, 112, 0.25, 30, 80, 1, 2, 1, 1, 0.4, [BlockIds.Basalt, Perid, Rocks.Claystone, BlockIds.Limestone, Phyll, BlockIds.Slate]),
    ];

    private const int CraterCell = 384, CraterMargin = 24, SpawnFree = 128;

    private readonly ConcurrentDictionary<(int Spec, int Cx, int Cz), OrePocket?> _rockPockets = new(), _veinPockets = new();
    private readonly ConcurrentDictionary<(int Cx, int Cz), OreCrater?> _craters = new();

    // ---------------- Planen ----------------

    /// <summary>Das Nest der Art in dieser Masche, oder null: Mitte in einem passenden Gestein, sonst nichts.</summary>
    private OrePocket? PocketIn(OreSpec spec, int index, ConcurrentDictionary<(int, int, int), OrePocket?> memo, int cx, int cz) =>
        memo.GetOrAdd((index, cx, cz), _ => PlanPocket(spec, index, cx, cz));

    private OrePocket? PlanPocket(OreSpec spec, int index, int cx, int cz)
    {
        var dice = new Dice(Hashing.Hash(Seed + 8100 + spec.Block, cx, index, cz));
        if (dice.Next() >= spec.Chance) return null;
        for (int n = 0; n < 4; n++)
        {
            int x = cx * spec.Cell + (int)(dice.Next() * spec.Cell), z = cz * spec.Cell + (int)(dice.Next() * spec.Cell);
            int top = GroundWithoutLakes(x, z).Height;
            int y = top - (spec.Shallow + (int)(dice.Next() * (spec.Deep - spec.Shallow + 1)));
            if (y < 6) continue;
            var rocks = ColumnAt(x, z, top);
            if (Array.IndexOf(spec.Hosts, rocks.At(y, out _)) < 0) continue;
            // Die Güte aus eigenem Würfel: Lage und Größe der Nester bleiben, wie sie waren
            ushort block = GradedOres.Block(spec.Block, Ores.DepositGrade(Hashing.Unit(Seed + 8200 + spec.Block, cx, index, cz)));
            return new OrePocket(block, x, y, z, spec.MinH + dice.Next() * (spec.MaxH - spec.MinH), spec.MinV + dice.Next() * (spec.MaxV - spec.MinV),
                spec.Share, spec.Block * 16 + index);
        }
        return null;
    }

    /// <summary>Kimberlit: ein enger Schlot von knapp unter der Oberfläche bis in die Tiefe, mit ein paar Diamanten darin.</summary>
    private OrePocket? PipeIn(int cx, int cz) => _rockPockets.GetOrAdd((-1, cx, cz), _ =>
    {
        var spec = KimberlitePipes;
        var dice = new Dice(Hashing.Hash(Seed + 8100 + spec.Block, cx, 0, cz));
        if (dice.Next() >= spec.Chance) return null;
        int x = cx * spec.Cell + (int)(dice.Next() * spec.Cell), z = cz * spec.Cell + (int)(dice.Next() * spec.Cell);
        int top = GroundWithoutLakes(x, z).Height - (spec.Shallow + (int)(dice.Next() * (spec.Deep - spec.Shallow + 1)));
        const int bottom = 5;
        if (top < bottom + 20) return null;
        int half = (top - bottom) / 2;
        return new OrePocket(spec.Block, x, bottom + half, z, spec.MinH + dice.Next() * (spec.MaxH - spec.MinH), half, 1, spec.Block * 16, Pipe: true);
    });

    /// <summary>Was in diesem Fleck Peridotit oder Schlot steckt: Olivin, selten Peridot und Diamant.</summary>
    private IEnumerable<OrePocket> Inside(OrePocket host)
    {
        var dice = new Dice(Hashing.Hash(Seed + 8300, host.X, host.Y, host.Z));
        OrePocket Pocket(ushort block, double r, double v, double share, int k, double spread)
        {
            double turn = dice.Next() * PI * 2, far = dice.Next() * host.RadiusH * spread;
            double up = (dice.Next() * 2 - 1) * host.RadiusV * 0.8;
            return new OrePocket(block, host.X + (int)Round(Cos(turn) * far), host.Y + (int)Round(up), host.Z + (int)Round(Sin(turn) * far), r, v, share, block * 16 + k);
        }
        if (host.Block == OreIds.Peridotite)
        {
            for (int k = 0; k < 4; k++) yield return Pocket(OreIds.OlivineOre, 1.8 + dice.Next() * 1.4, 1 + dice.Next(), 0.55, k, 0.7);
            if (dice.Next() < 0.5) yield return Pocket(OreIds.PeridotOre, 1.2, 1, 0.5, 9, 0.5);
        }
        else if (host.Block == OreIds.Kimberlite)
            for (int k = 0; k < 7; k++) yield return Pocket(OreIds.DiamondOre, 1.2, 1.2, 0.5, k, 0.6);
    }

    private static int Cells(int a, int cell) => a >= 0 ? a / cell : (a - cell + 1) / cell;

    private IEnumerable<OrePocket> PocketsAround(OreSpec spec, int index, ConcurrentDictionary<(int, int, int), OrePocket?> memo, int x0, int z0, int x1, int z1)
    {
        int reach = (int)Ceiling(spec.MaxH) + 2;
        for (int cz = Cells(z0 - reach, spec.Cell); cz <= Cells(z1 + reach, spec.Cell); cz++)
        for (int cx = Cells(x0 - reach, spec.Cell); cx <= Cells(x1 + reach, spec.Cell); cx++)
            if (PocketIn(spec, index, memo, cx, cz) is { } p) yield return p;
    }

    /// <summary>Die neuen Gesteine, deren Flecken in dieses Rechteck reichen können (Schlote eingeschlossen).</summary>
    private IEnumerable<OrePocket> RockPocketsIn(int x0, int z0, int x1, int z1)
    {
        for (int i = 0; i < RockSpecs.Length; i++)
            foreach (var p in PocketsAround(RockSpecs[i], i, _rockPockets, x0, z0, x1, z1)) yield return p;
        int reach = (int)Ceiling(KimberlitePipes.MaxH) + 2;
        for (int cz = Cells(z0 - reach, KimberlitePipes.Cell); cz <= Cells(z1 + reach, KimberlitePipes.Cell); cz++)
        for (int cx = Cells(x0 - reach, KimberlitePipes.Cell); cx <= Cells(x1 + reach, KimberlitePipes.Cell); cx++)
            if (PipeIn(cx, cz) is { } pipe) yield return pipe;
    }

    /// <summary>
    /// Die Nester dieses Erzes, deren Mitte höchstens <paramref name="radius"/> Blöcke waagrecht entfernt liegt (für die Prospektierung): die eigenen
    /// Raster und, was in Peridotit und Kimberlit steckt.
    /// </summary>
    public IEnumerable<OrePocket> OrePocketsNear(ushort block, int x, int z, int radius)
    {
        if (!OreContent) yield break;
        bool Near(in OrePocket p) => (long)(p.X - x) * (p.X - x) + (long)(p.Z - z) * (p.Z - z) <= (long)radius * radius;
        for (int i = 0; i < VeinSpecs.Length; i++)
        {
            if (VeinSpecs[i].Block != block) continue;
            foreach (var p in PocketsAround(VeinSpecs[i], i, _veinPockets, x - radius, z - radius, x + radius, z + radius))
                if (Near(p)) yield return p;
        }
        if (block is OreIds.OlivineOre or OreIds.PeridotOre or OreIds.DiamondOre)
            foreach (var host in RockPocketsIn(x - radius - 32, z - radius - 32, x + radius + 32, z + radius + 32))
                foreach (var p in Inside(host))
                    if (p.Block == block && Near(p)) yield return p;
    }

    /// <summary>Die Gesteinsflecken in der Nähe (für Tests und Proben).</summary>
    public IEnumerable<OrePocket> RockPocketsNear(ushort block, int x, int z, int radius)
    {
        bool Near(OrePocket p) => (long)(p.X - x) * (p.X - x) + (long)(p.Z - z) * (p.Z - z) <= (long)radius * radius;
        if (block == OreIds.Kimberlite)
            return RockPocketsIn(x - radius, z - radius, x + radius, z + radius).Where(p => p.Block == block && Near(p));
        int i = Array.FindIndex(RockSpecs, s => s.Block == block); // nur das Raster dieses Gesteins: die anderen kosten sonst mit
        return i < 0 ? [] : PocketsAround(RockSpecs[i], i, _rockPockets, x - radius, z - radius, x + radius, z + radius).Where(Near);
    }

    /// <summary>Die Einschlagkrater, deren Mitte höchstens <paramref name="radius"/> Blöcke entfernt liegt.</summary>
    public IEnumerable<OreCrater> CratersNear(int x, int z, int radius)
    {
        if (!OreContent) yield break;
        for (int cz = Cells(z - radius, CraterCell); cz <= Cells(z + radius, CraterCell); cz++)
        for (int cx = Cells(x - radius, CraterCell); cx <= Cells(x + radius, CraterCell); cx++)
            if (CraterIn(cx, cz) is { } c && (long)(c.X - x) * (c.X - x) + (long)(c.Z - z) * (c.Z - z) <= (long)radius * radius) yield return c;
    }

    private OreCrater? CraterIn(int cx, int cz) => _craters.GetOrAdd((cx, cz), _ => PlanCrater(cx, cz));

    private OreCrater? PlanCrater(int cx, int cz)
    {
        var dice = new Dice(Hashing.Hash(Seed + 8500, cx, 0, cz));
        if (dice.Next() >= 0.5) return null;
        int x = cx * CraterCell + CraterMargin + (int)(dice.Next() * (CraterCell - 2 * CraterMargin));
        int z = cz * CraterCell + CraterMargin + (int)(dice.Next() * (CraterCell - 2 * CraterMargin));
        long ax = x - WorldConstants.WorldCenter, az = z - WorldConstants.WorldCenter;
        if (ax * ax + az * az < SpawnFree * SpawnFree) return null; // nicht am Anfang der Welt
        int radius = 5 + (int)(dice.Next() * 4), depth = 2 + (int)(dice.Next() * 2), count = 3 + (int)(dice.Next() * 6);
        int lowest = int.MaxValue, highest = int.MinValue;
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            var g = GroundAt(x + dx * (radius + 2), z + dz * (radius + 2));
            if (g.Flooded || g.Height <= Sea) return null;
            lowest = Min(lowest, g.Height);
            highest = Max(highest, g.Height);
        }
        if (highest - lowest > 3) return null;
        if (_structures.PlansIn(x - radius - 6, z - radius - 6, x + radius + 6, z + radius + 6).Count > 0) return null;
        if (TradeCampsWithin(x, z, radius + 24).Any()) return null;
        return new OreCrater(x, z, radius, depth, count, (int)(dice.Next() * 100000));
    }

    // ---------------- In den Chunk ----------------

    private void PlaceOres(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (!OreContent) return;
        int x1 = x0 + S - 1, z1 = z0 + S - 1;
        var rocks = RockPocketsIn(x0, z0, x1, z1).ToList();
        foreach (var p in rocks) FillPocket(chunk, x0, y0, z0, p, p.Block == OreIds.Kimberlite ? null : RockSpecs.First(s => s.Block == p.Block).Hosts);
        // zuerst, was in Peridotit und Schloten steckt, auch wenn deren Mitte woanders liegt
        foreach (var host in RockPocketsIn(x0 - 32, z0 - 32, x1 + 32, z1 + 32))
        {
            if (host.Block is not (OreIds.Peridotite or OreIds.Kimberlite)) continue;
            foreach (var p in Inside(host)) FillPocket(chunk, x0, y0, z0, p, [host.Block]);
        }
        for (int i = 0; i < VeinSpecs.Length; i++)
            foreach (var p in PocketsAround(VeinSpecs[i], i, _veinPockets, x0, z0, x1, z1))
                FillPocket(chunk, x0, y0, z0, p, VeinSpecs[i].Hosts);
        PlaceObsidianPebbles(chunk, x0, y0, z0, ground, rocks);
        PlaceCraters(chunk, x0, y0, z0, ground);
    }

    /// <summary>Ersetzt nur Gestein der Wirte (null: jedes Gestein); der Rand ist rau.</summary>
    private void FillPocket(Chunk chunk, int x0, int y0, int z0, in OrePocket p, ushort[]? hosts)
    {
        int rh = (int)Ceiling(p.RadiusH) + 1, rv = (int)Ceiling(p.RadiusV) + 1;
        if (p.Y + rv < y0 || p.Y - rv >= y0 + S) return;
        for (int z = Max(z0, p.Z - rh); z <= Min(z0 + S - 1, p.Z + rh); z++)
        for (int x = Max(x0, p.X - rh); x <= Min(x0 + S - 1, p.X + rh); x++)
        {
            double dx = (x - p.X) / p.RadiusH, dz = (z - p.Z) / p.RadiusH;
            if (dx * dx + dz * dz > 1.8) continue;
            for (int y = Max(y0, p.Y - rv); y <= Min(y0 + S - 1, p.Y + rv); y++)
            {
                double dy = p.Pipe ? (Abs(y - p.Y) > p.RadiusV ? 2 : 0) : (y - p.Y) / p.RadiusV;
                if (dx * dx + dy * dy + dz * dz > 1 + (Hashing.Unit(Seed + p.Salt, x, y, z) - 0.5) * 0.7) continue;
                if (p.Share < 1 && Hashing.Unit(Seed + p.Salt + 1, x, y, z) >= p.Share) continue;
                ushort here = chunk.Get(x - x0, y - y0, z - z0);
                if (hosts is null ? BlockRegistry.IsRock(here) : Array.IndexOf(hosts, here) >= 0) chunk.Set(x - x0, y - y0, z - z0, p.Block);
            }
        }
    }

    /// <summary>Wo Obsidian dicht unter der Oberfläche liegt, liegen Brocken davon obenauf (nur in freie Luft auf festem Boden).</summary>
    private void PlaceObsidianPebbles(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground, List<OrePocket> rocks)
    {
        foreach (var p in rocks)
        {
            if (p.Block != OreIds.ObsidianRock) continue;
            int reach = (int)Ceiling(p.RadiusH);
            for (int z = Max(z0, p.Z - reach); z <= Min(z0 + S - 1, p.Z + reach); z++)
            for (int x = Max(x0, p.X - reach); x <= Min(x0 + S - 1, p.X + reach); x++)
            {
                int h = ground[x - x0, z - z0].Height, y = h + 1;
                if (y <= y0 || y >= y0 + S || h - p.Y > 9 || ground[x - x0, z - z0].Flooded || Hashing.Unit(Seed + 8601, x, p.Y, z) >= 0.07) continue;
                if (chunk.Get(x - x0, y - y0, z - z0) != BlockIds.Air || !BlockRegistry.Get(chunk.Get(x - x0, y - 1 - y0, z - z0)).Opaque) continue;
                chunk.Set(x - x0, y - y0, z - z0, OreIds.LooseObsidian);
            }
        }
    }

    /// <summary>
    /// Flache Schüssel mit Trümmerstein, darin die Meteoritenblöcke, ohne Bäume darüber. Was in diesem Chunk liegt, wird von der Säule aus
    /// gerechnet, so passen Stücke über Chunk-Grenzen zusammen.
    /// </summary>
    private void PlaceCraters(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        for (int cz = Cells(z0 - 16, CraterCell); cz <= Cells(z0 + S + 15, CraterCell); cz++)
        for (int cx = Cells(x0 - 16, CraterCell); cx <= Cells(x0 + S + 15, CraterCell); cx++)
        {
            if (CraterIn(cx, cz) is not { } c) continue;
            int reach = c.Radius + 2;
            for (int z = Max(z0, c.Z - reach); z <= Min(z0 + S - 1, c.Z + reach); z++)
            for (int x = Max(x0, c.X - reach); x <= Min(x0 + S - 1, c.X + reach); x++)
            {
                double d = Sqrt((x - c.X) * (x - c.X) + (z - c.Z) * (z - c.Z));
                int lx = x - x0, lz = z - z0, h = ground[lx, lz].Height;
                double inside = d / c.Radius;
                int bowl = inside < 1 ? (int)Round(c.Depth * (1 - inside * inside)) : 0, floor = h - bowl;
                // Bäume und Büsche weg, auch ein Stück über den Rand
                for (int y = Max(y0, floor + 1); y <= Min(y0 + S - 1, h + Trees.MaxHeight); y++)
                {
                    ushort b = chunk.Get(lx, y - y0, lz);
                    if (b == BlockIds.Air) continue;
                    if (d <= c.Radius || y > h && (Trees.IsLog(b) || Trees.IsLeaves(b))) chunk.Set(lx, y - y0, lz, BlockIds.Air);
                }
                if (d > c.Radius) continue;
                for (int y = Max(y0, floor - 1); y <= Min(y0 + S - 1, floor); y++)
                    if (chunk.Get(lx, y - y0, lz) is not (BlockIds.Air or BlockIds.Bedrock)) chunk.Set(lx, y - y0, lz, OreIds.Suevite);
                if (Meteorite(c, x, z) is { } above && floor + above >= y0 && floor + above < y0 + S) chunk.Set(lx, floor + above - y0, lz, OreIds.Meteorite);
            }
        }
    }

    /// <summary>Liegt in dieser Säule ein Meteoritenblock? Dann so hoch über (0) oder auf dem Kraterboden (1).</summary>
    private static int? Meteorite(in OreCrater c, int x, int z)
    {
        var dice = new Dice(Hashing.Hash(c.Salt, c.X, 1, c.Z));
        for (int k = 0; k < c.Meteorites; k++)
        {
            double turn = dice.Next() * PI * 2, far = k == 0 ? 0 : 0.5 + dice.Next() * 2;
            int mx = c.X + (int)Round(Cos(turn) * far), mz = c.Z + (int)Round(Sin(turn) * far), up = k % 3 == 1 ? 1 : 0;
            if (mx == x && mz == z) return up;
        }
        return null;
    }
}
