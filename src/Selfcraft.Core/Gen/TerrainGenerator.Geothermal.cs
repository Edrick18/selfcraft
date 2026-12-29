using System.Collections.Concurrent;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using ModeBlocks = Selfcraft.Core.Content.Modes.ModeBlocks;

namespace Selfcraft.Core.Gen;

/// <summary>
/// Erdwärme wie in Vintage Story (Welteinstellung „geologicActivity“): tief unten füllt Lava die Höhlen, in unruhigen Gegenden reicht sie höher,
/// und dort liegen heiße Quellen mit Sinter und Bakterienmatten am Rand. Ohne Erdwärme (<see cref="WorldGenOptions.Geology"/> = 0) entsteht nichts davon,
/// und die Welt ist Block für Block wie ohne dieses Stück.
/// </summary>
public sealed partial class TerrainGenerator
{
    /// <summary>Gegenden dieser Seitenlänge können unruhig sein.</summary>
    public const int HotCell = 384;

    /// <summary>Überall reicht die Lava bis hierher, in unruhigen Gegenden höher (je mehr Erdwärme, desto mehr).</summary>
    public const int DeepLava = 9, HotLavaBase = 14, HotLavaPerActivity = 100;

    /// <summary>So viel unter dem Boden bleibt frei: Lava gibt es nur tief im Fels.</summary>
    private const int LavaRoof = 8;

    /// <summary>Eine unruhige Gegend: Mitte und Halbmesser.</summary>
    public readonly record struct HotRegion(int X, int Z, int Radius);

    /// <summary>Eine heiße Quelle: Mitte, Höhe der Wasserfläche und Halbmesser des Beckens.</summary>
    public readonly record struct HotSpring(int X, int Y, int Z, int Radius);

    private const int SpringRim = 2, SpringTries = 60, SpringsMost = 3, SpringApart = 14;

    private readonly ConcurrentDictionary<(int, int), HotSpring[]> _springs = new();

    private bool Geothermal => Options.Geology > 0;

    /// <summary>Die unruhige Gegend dieses Feldes, oder null.</summary>
    public HotRegion? HotRegionIn(int cellX, int cellZ)
    {
        if (!Geothermal || Hashing.Unit(Seed + 4100, cellX, 0, cellZ) >= System.Math.Min(1, Options.Geology * 2.5)) return null;
        int radius = 60 + (int)(Hashing.Unit(Seed + 4101, cellX, 0, cellZ) * 60);
        int x = cellX * HotCell + radius + (int)(Hashing.Unit(Seed + 4102, cellX, 0, cellZ) * (HotCell - 2 * radius));
        int z = cellZ * HotCell + radius + (int)(Hashing.Unit(Seed + 4103, cellX, 0, cellZ) * (HotCell - 2 * radius));
        return new HotRegion(x, z, radius);
    }

    /// <summary>Höchste Stelle, bis zu der in dieser Säule Lava steht, 0 ohne Erdwärme.</summary>
    public int LavaTopAt(int x, int z)
    {
        if (!Geothermal) return 0;
        if (HotRegionIn(FloorDiv(x, HotCell), FloorDiv(z, HotCell)) is not { } hot) return DeepLava;
        double away = System.Math.Sqrt((double)(x - hot.X) * (x - hot.X) + (double)(z - hot.Z) * (z - hot.Z));
        double near = 1 - SmoothStep(hot.Radius * 0.6, hot.Radius, away);
        double high = HotLavaBase + Options.Geology * HotLavaPerActivity;
        return (int)System.Math.Round(DeepLava + (high - DeepLava) * near);
    }

    /// <summary>Die heißen Quellen einer unruhigen Gegend; hängt nur von Startzahl und Gelände ab, nicht davon, welcher Chunk zuerst kommt.</summary>
    public IReadOnlyList<HotSpring> SpringsOf(int cellX, int cellZ) => _springs.GetOrAdd((cellX, cellZ), key => FindSprings(key.Item1, key.Item2));

    private HotSpring[] FindSprings(int cellX, int cellZ)
    {
        if (HotRegionIn(cellX, cellZ) is not { } hot) return [];
        var found = new List<HotSpring>();
        for (int i = 0; i < SpringTries && found.Count < SpringsMost; i++)
        {
            double angle = Hashing.Unit(Seed + 4110, cellX, i, cellZ) * System.Math.Tau, far = System.Math.Sqrt(Hashing.Unit(Seed + 4111, cellX, i, cellZ)) * hot.Radius * 0.8;
            int x = hot.X + (int)(System.Math.Cos(angle) * far), z = hot.Z + (int)(System.Math.Sin(angle) * far);
            int r = 2 + (int)(Hashing.Unit(Seed + 4112, cellX, i, cellZ) * 2);
            if (found.Any(s => System.Math.Abs(s.X - x) + System.Math.Abs(s.Z - z) < SpringApart)) continue;
            if (FlatFor(x, z, r) is { } y) found.Add(new HotSpring(x, y, z, r));
        }
        return [.. found];
    }

    /// <summary>Liegt das Land hier eben genug für ein Becken? Innen überall gleich hoch, am Rand höchstens einen Block höher.</summary>
    private int? FlatFor(int x, int z, int r)
    {
        var mid = GroundAt(x, z);
        if (mid.Flooded || mid.Height <= Sea + 1) return null;
        int reach = r + SpringRim;
        for (int dz = -reach; dz <= reach; dz++)
        for (int dx = -reach; dx <= reach; dx++)
        {
            double d = System.Math.Sqrt(dx * dx + dz * dz);
            if (d > reach) continue;
            var g = GroundAt(x + dx, z + dz);
            if (g.Flooded || g.Height < mid.Height || g.Height > mid.Height + (d <= r + 0.5 ? 0 : 1)) return null;
        }
        return mid.Height;
    }

    /// <summary>
    /// Liegt eine heiße Quelle höchstens so nah? Der Startpunkt hält Abstand zu ihnen; die Quellen selbst fragen nicht nach dem Start,
    /// denn die Suche nach dem Start fragt nach Bäumen und damit nach den Quellen.
    /// </summary>
    private bool SpringWithin(int x, int z, int range)
    {
        if (!Geothermal) return false;
        for (int cz = FloorDiv(z - range, HotCell); cz <= FloorDiv(z + range, HotCell); cz++)
        for (int cx = FloorDiv(x - range, HotCell); cx <= FloorDiv(x + range, HotCell); cx++)
            if (HotRegionIn(cx, cz) is not null && SpringsOf(cx, cz).Any(s => (long)(x - s.X) * (x - s.X) + (long)(z - s.Z) * (z - s.Z) <= (long)range * range)) return true;
        return false;
    }

    /// <summary>Steht oder liegt hier das Becken einer heißen Quelle samt Rand? Dort wächst kein Baum.</summary>
    public bool NearHotSpring(int x, int z)
    {
        if (!Geothermal) return false;
        int cellX = FloorDiv(x, HotCell), cellZ = FloorDiv(z, HotCell);
        if (HotRegionIn(cellX, cellZ) is null) return false;
        foreach (var s in SpringsOf(cellX, cellZ))
        {
            int reach = s.Radius + SpringRim + 1;
            if ((x - s.X) * (x - s.X) + (z - s.Z) * (z - s.Z) <= reach * reach) return true;
        }
        return false;
    }

    /// <summary>Becken, Rand und Lava eines Chunks; zuletzt, damit alles andere bleibt, wie es war.</summary>
    private void PlaceGeothermal(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        if (!Geothermal) return;
        PlaceSprings(chunk, x0, y0, z0, ground);
        PlaceLava(chunk, x0, y0, z0, ground);
    }

    private void PlaceSprings(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        // Gegenden liegen ganz in ihrem Feld (samt Rand), also reicht das Feld der Säule
        int cellX = FloorDiv(x0, HotCell), cellZ = FloorDiv(z0, HotCell);
        foreach (var s in SpringsOf(cellX, cellZ))
        {
            int reach = s.Radius + SpringRim;
            if (s.Y - 2 >= y0 + S || s.Y + 2 < y0) continue;
            // nicht in Ruinen und Händlerlagern: Sie stünden sonst in kochendem Wasser
            if (_structures.PlansNear(s.X, s.Z, reach + 1).Count > 0 || TradeCampNear(s.X, s.Z, reach + 1) is not null) continue;
            for (int z = System.Math.Max(z0, s.Z - reach); z <= System.Math.Min(z0 + S - 1, s.Z + reach); z++)
            for (int x = System.Math.Max(x0, s.X - reach); x <= System.Math.Min(x0 + S - 1, s.X + reach); x++)
            {
                double d = System.Math.Sqrt((x - s.X) * (x - s.X) + (z - s.Z) * (z - s.Z));
                if (d > reach) continue;
                if (d <= s.Radius + 0.3)
                {
                    bool deep = d <= s.Radius - 1.2;
                    Put(chunk, x - x0, s.Y - y0, z - z0, ModeBlocks.HotWater);
                    Put(chunk, x - x0, s.Y - 1 - y0, z - z0, deep ? ModeBlocks.HotWater : ModeBlocks.Sinter);
                    Put(chunk, x - x0, s.Y - 2 - y0, z - z0, ModeBlocks.Sinter);
                    Clear(chunk, x - x0, s.Y + 1 - y0, z - z0);
                }
                else
                {
                    int h = ground[x - x0, z - z0].Height;
                    // Sinter, darauf die Matten nach der Wärme des Wassers: innen gelb, außen grün (Vintage Story: hotspringbacteria)
                    double cool = (d - s.Radius - 0.3) / (SpringRim - 0.3) + (Hashing.Unit(Seed + 4121, x, 0, z) - 0.5) * 0.3, bare = Hashing.Unit(Seed + 4120, x, 0, z);
                    ushort top = bare < 0.3 ? ModeBlocks.Sinter : bare < 0.38 ? ModeBlocks.Mat : Nature.Mat(System.Math.Clamp((int)(cool * 4), 0, 3));
                    Put(chunk, x - x0, h - y0, z - z0, top);
                    if (h == s.Y) Put(chunk, x - x0, h - 1 - y0, z - z0, ModeBlocks.Sinter);
                    Clear(chunk, x - x0, h + 1 - y0, z - z0);
                }
            }
        }

        static void Put(Chunk chunk, int lx, int ly, int lz, ushort id)
        {
            if (ly >= 0 && ly < S) chunk.Set(lx, ly, lz, id);
        }

        static void Clear(Chunk chunk, int lx, int ly, int lz)
        {
            if (ly >= 0 && ly < S && chunk.Get(lx, ly, lz) is var id && id != BlockIds.Air && !BlockRegistry.Get(id).Solid) chunk.Set(lx, ly, lz, BlockIds.Air);
        }
    }

    private void PlaceLava(Chunk chunk, int x0, int y0, int z0, in GroundPatch ground)
    {
        int most = (int)(HotLavaBase + Options.Geology * HotLavaPerActivity) + 1;
        if (y0 > System.Math.Max(DeepLava, most)) return;
        for (int lz = 0; lz < S; lz++)
        for (int lx = 0; lx < S; lx++)
        {
            int top = System.Math.Min(LavaTopAt(x0 + lx, z0 + lz), ground[lx, lz].Height - LavaRoof);
            for (int ly = System.Math.Max(0, 6 - y0); ly < S && y0 + ly <= top; ly++)
            {
                ushort id = chunk.Get(lx, ly, lz);
                if (id == BlockIds.Air || !BlockRegistry.Get(id).Solid && !BlockRegistry.IsLiquid(id)) chunk.Set(lx, ly, lz, ModeBlocks.Lava);
            }
        }
    }
}
