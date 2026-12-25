using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Probeschritt für den neuen Wald: wo Bäume stehen, wie groß sie sind, Lichtungen, Ränder und Haine in der echten Welt.</summary>
public partial class Probe
{
    /// <summary>
    /// Bilder in <c>wald_*.png</c>: Waldtal von oben, Waldboden im Kern, ein Riese, eine Lichtung vom Rand, Waldrand zur Wiese, Seeufer im
    /// Wald und die Grenze zweier Haine. Die Standpunkte sucht <see cref="ForestScenery"/>; das Protokoll nennt sie samt Blickrichtung, damit
    /// ein anderer Stand dieselben Orte fotografieren kann.
    /// </summary>
    private async Task ForestLook(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        int hx = (int)home.X, hz = (int)home.Z;
        s.SetInventoryOpen(false);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        await Seconds(0.5);

        foreach (var (at, what, name) in new[]
        {
            (ForestScenery.Valley(gen, hx, hz), "Waldtal von oben", "tal"), (ForestScenery.Floor(gen, hx, hz, giant: false), "Waldboden im Kern", "boden"),
            (ForestScenery.Floor(gen, hx, hz, giant: true), "Riese im Kern", "riese"), (ForestScenery.Clearing(gen, hx, hz), "Lichtung vom Rand", "lichtung"),
            (ForestScenery.Edge(gen, hx, hz), "Waldrand zur Wiese", "rand"), (ForestScenery.Shore(gen, hx, hz), "Seeufer im Wald", "ufer"),
            (ForestScenery.Groves(gen, hx, hz), "Grenze zweier Haine", "haine"),
        })
        {
            if (at is { } v) Note(FormattableString.Invariant($"Wald, {name}: {v.Feet.X} {v.Feet.Y} {v.Feet.Z} {v.Yaw:0.####} {v.Pitch:0.####} {v.Raised}"));
            await TravelTo(s, at, what, "wald_" + name);
        }

        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(3);
    }
}

/// <summary>Standpunkte im und am Wald, gesucht mit der Welterzeugung wie in <see cref="ProbeScenery"/>.</summary>
public static class ForestScenery
{
    private const int Range = 3000;
    private const double Eye = 1.6;

    /// <summary>Orte in Ringen um die Mitte, die nächsten zuerst.</summary>
    private static IEnumerable<(int X, int Z)> Around(int cx, int cz, int step)
    {
        for (int r = 0; r <= Range; r += step)
        for (int k = 0, n = System.Math.Max(1, (int)(r * System.Math.Tau / step / 2)); k < n; k++)
            yield return (cx + (int)(System.Math.Cos(k * System.Math.Tau / n) * r), cz + (int)(System.Math.Sin(k * System.Math.Tau / n) * r));
    }

    private static (double X, double Z) Ahead(double yaw) => (-System.Math.Sin(yaw), -System.Math.Cos(yaw));

    /// <summary>Wald oder eine Lichtung darin.</summary>
    private static bool Wooded(TerrainGenerator gen, int x, int z) => gen.Forest01(x, z) > 0.72 || gen.ClearingAt(x, z) > 0;

    /// <summary>Gewöhnliches trockenes Land ohne Bauwerk und Höhle, auf dem man stehen kann.</summary>
    private static bool Dry(TerrainGenerator gen, int x, int z) =>
        gen.GroundAt(x, z) is { Flooded: false } g && g.Height > WorldConstants.SeaLevel + 3 && !gen.IsCaveMouth(x, z) && gen.Structures.PlansNear(x, z, 16).Count == 0;

    /// <summary>Kein Stamm näher als <paramref name="gap"/> am Standpunkt und keiner dicht vor dem Auge.</summary>
    private static bool Free(TerrainGenerator gen, int x, int z, double yaw, int gap, int ahead)
    {
        var (ux, uz) = Ahead(yaw);
        foreach (var (tx, tz, _) in gen.TreesIn(x - ahead, z - ahead, x + ahead, z + ahead))
        {
            double dx = tx - x, dz = tz - z, along = dx * ux + dz * uz, beside = System.Math.Abs(dx * uz - dz * ux);
            if (dx * dx + dz * dz < gap * gap || along > 0 && along < ahead && beside < 1.8) return false;
        }
        return true;
    }

    /// <summary>Kein Stamm im Bildfeld näher als <paramref name="far"/> und keiner näher als 7 ringsum: so hängt keine Krone vor dem Auge.</summary>
    private static bool Clear(TerrainGenerator gen, int x, int z, double yaw, int far)
    {
        var (ux, uz) = Ahead(yaw);
        foreach (var (tx, tz, _) in gen.TreesIn(x - far, z - far, x + far, z + far))
        {
            double dx = tx - x, dz = tz - z, along = dx * ux + dz * uz, beside = System.Math.Abs(dx * uz - dz * ux), d = dx * dx + dz * dz;
            if (d < 49 || d < far * far && along > 0 && beside < along * 0.75 + 4) return false;
        }
        return true;
    }

    /// <summary>Hoch über dem Wald mit Blick über bewaldete Hänge: möglichst viel Wald und Höhenunterschied im Bild.</summary>
    public static Viewpoint? Valley(TerrainGenerator gen, int cx, int cz)
    {
        const int lift = 30;
        Viewpoint? best = null;
        double most = 0;
        foreach (var (x, z) in Around(cx, cz, 96))
        {
            if (!Dry(gen, x, z) || !Wooded(gen, x, z)) continue;
            int ground = gen.SurfaceHeight(x, z), eye = ground + lift;
            for (int d = 0; d < 12; d++)
            {
                double yaw = d * System.Math.Tau / 12;
                int seen = 0, wood = 0, low = int.MaxValue, high = int.MinValue;
                bool open = true;
                foreach (double side in new[] { -0.5, -0.25, 0, 0.25, 0.5 })
                for (int s = 16; s <= 160 && open; s += 12)
                {
                    var (ux, uz) = Ahead(yaw + side);
                    int px = x + (int)(ux * s), pz = z + (int)(uz * s), h = gen.SurfaceHeight(px, pz);
                    seen++;
                    if (Wooded(gen, px, pz) && !gen.GroundAt(px, pz).Flooded) wood++;
                    (low, high) = (System.Math.Min(low, h), System.Math.Max(high, h));
                    if (s < 60 && h + 14 > eye) open = false;
                }
                double score = wood / (double)seen * 100 + System.Math.Min(high - low, 60);
                if (!open || wood < seen * 0.85 || score <= most) continue;
                (best, most) = (new Viewpoint(new BlockPos(x, ground + 1 + lift, z), yaw, -0.32, true), score);
            }
        }
        return best;
    }

    /// <summary>Auf dem Boden mitten im Wald, Stämme ringsum und ein Weg nach vorn; auf Wunsch mit einem Riesen im Blick.</summary>
    public static Viewpoint? Floor(TerrainGenerator gen, int cx, int cz, bool giant)
    {
        foreach (var (x, z) in Around(cx, cz, 48))
        {
            if (!Dry(gen, x, z) || gen.Forest01(x, z) < 0.95) continue;
            int h = gen.SurfaceHeight(x, z);
            if (giant)
            {
                foreach (var (tx, tz, plan) in gen.TreesIn(x - 40, z - 40, x + 40, z + 40))
                {
                    if (plan.Size < TerrainGenerator.GiantSize || gen.Forest01(tx, tz) < 0.95) continue;
                    for (int d = 0; d < 24; d++)
                    {
                        double yaw = d * System.Math.Tau / 24;
                        var (ux, uz) = Ahead(yaw);
                        int px = tx - (int)(ux * 15), pz = tz - (int)(uz * 15), own = gen.SurfaceHeight(px, pz);
                        if (Dry(gen, px, pz) && System.Math.Abs(own - gen.SurfaceHeight(tx, tz)) <= 3 && Free(gen, px, pz, yaw, 3, 12))
                            return new Viewpoint(new BlockPos(px, own + 1, pz), yaw, 0.2);
                    }
                }
                continue;
            }
            for (int d = 0; d < 16; d++)
            {
                double yaw = d * System.Math.Tau / 16;
                var (ux, uz) = Ahead(yaw);
                bool level = true;
                for (int s = 4; s <= 32 && level; s += 4)
                    level = System.Math.Abs(gen.SurfaceHeight(x + (int)(ux * s), z + (int)(uz * s)) - h) <= 3 && gen.Forest01(x + (int)(ux * s), z + (int)(uz * s)) > 0.9;
                if (level && Free(gen, x, z, yaw, 3, 9)) return new Viewpoint(new BlockPos(x, h + 1, z), yaw, -0.02);
            }
        }
        return null;
    }

    /// <summary>Am Rand einer Lichtung mitten im Wald, Blick über die offene Stelle.</summary>
    public static Viewpoint? Clearing(TerrainGenerator gen, int cx, int cz)
    {
        foreach (var (mx, mz) in Around(cx, cz, 10).Where(p => gen.ClearingAt(p.X, p.Z) > 0.99))
        for (int d = 0; d < 16; d++)
        {
            double yaw = d * System.Math.Tau / 16;
            var (ux, uz) = Ahead(yaw);
            int back = 0;
            while (back < 30 && gen.ClearingAt(mx - (int)(ux * back), mz - (int)(uz * back)) > 0.6) back++;
            int x = mx - (int)(ux * back), z = mz - (int)(uz * back), h = gen.SurfaceHeight(x, z), open = 0;
            while (open < 40 && gen.ClearingAt(x + (int)(ux * (open + 3)), z + (int)(uz * (open + 3))) > 0.5) open++;
            if (open < 14 || !Dry(gen, x, z) || !Clear(gen, x, z, yaw, 12)) continue;
            // ringsum hoher Wald auf flachem Land, kein Wasser
            int trees = gen.TreesIn(mx - 34, mz - 34, mx + 34, mz + 34).Count(t => t.Plan.Size > 0.4);
            bool level = true;
            for (int k = 0; k < 24 && level; k++)
            {
                int far = 10 + k % 3 * 10, px = mx + (int)(System.Math.Cos(k * System.Math.PI / 12) * far), pz = mz + (int)(System.Math.Sin(k * System.Math.PI / 12) * far);
                level = gen.GroundAt(px, pz) is { Flooded: false } g && System.Math.Abs(g.Height - h) <= 4;
            }
            if (level && trees > 60) return new Viewpoint(new BlockPos(x, h + 2, z), yaw, -0.05, true);
        }
        return null;
    }

    /// <summary>Auf der Wiese (nicht in der Heide) mit Blick auf den Waldrand: vorn offen, dahinter wird der Wald dichter und höher.</summary>
    public static Viewpoint? Edge(TerrainGenerator gen, int cx, int cz)
    {
        foreach (var (x, z) in Around(cx, cz, 32))
        {
            if (!Dry(gen, x, z) || gen.Forest01(x, z) > 0.27 || gen.ZoneAt(x, z) != ClimateZone.Temperate) continue;
            int h = gen.SurfaceHeight(x, z);
            for (int d = 0; d < 16; d++)
            {
                double yaw = d * System.Math.Tau / 16;
                var (ux, uz) = Ahead(yaw);
                bool level = true;
                for (int s = 8; s <= 72 && level; s += 8) level = gen.GroundAt(x + (int)(ux * s), z + (int)(uz * s)) is { Flooded: false } g && g.Height - h is >= -10 and <= 3;
                if (!level || gen.Forest01(x + (int)(ux * 68), z + (int)(uz * 68)) < 0.8 || !Clear(gen, x, z, yaw, 24)) continue;
                int trees = gen.TreesIn(x - 72, z - 72, x + 72, z + 72).Count(t =>
                {
                    double along = (t.X - x) * ux + (t.Z - z) * uz, beside = System.Math.Abs((t.X - x) * uz - (t.Z - z) * ux);
                    return along is > 24 and < 72 && beside < along * 0.7;
                });
                if (trees > 45) return new Viewpoint(new BlockPos(x, h + 5, z), yaw, -0.02, true);
            }
        }
        return null;
    }

    /// <summary>An einem See im Wald, Blick über das Wasser auf das bewaldete andere Ufer.</summary>
    public static Viewpoint? Shore(TerrainGenerator gen, int cx, int cz) => ProbeScenery.Lakeside(gen, cx, cz, Range, l =>
    {
        int wood = 0;
        for (int k = 0; k < 16; k++)
            if (Wooded(gen, l.X + (int)(System.Math.Cos(k * System.Math.PI / 8) * (l.Radius + 14)), l.Z + (int)(System.Math.Sin(k * System.Math.PI / 8) * (l.Radius + 14)))) wood++;
        return !l.Rocky && l.Radius is > 9 and < 40 && wood >= 14;
    });

    /// <summary>Über dem Wald, wo links und rechts verschiedene Arten überwiegen.</summary>
    public static Viewpoint? Groves(TerrainGenerator gen, int cx, int cz)
    {
        const int lift = 26;
        foreach (var (x, z) in Around(cx, cz, 40))
        {
            if (!Dry(gen, x, z) || gen.Forest01(x, z) < 0.9) continue;
            int h = gen.SurfaceHeight(x, z);
            var trees = gen.TreesIn(x - 64, z - 64, x + 64, z + 64).Where(t => t.Plan.Size > 0.45).ToList();
            for (int d = 0; d < 8; d++)
            {
                var (ux, uz) = Ahead(d * System.Math.Tau / 8);
                (TreeKind Kind, double Share, int Count) Main(int side)
                {
                    var here = trees.Where(t => (t.X - x) * ux + (t.Z - z) * uz is > 14 and < 58 && ((t.Z - z) * ux - (t.X - x) * uz) * side is > 2 and < 34).ToList();
                    if (here.Count == 0) return default;
                    var top = here.GroupBy(t => t.Plan.Kind).OrderByDescending(g => g.Count()).First();
                    return (top.Key, top.Count() / (double)here.Count, here.Count);
                }
                var (left, right) = (Main(-1), Main(1));
                if (left.Count < 14 || right.Count < 14 || left.Kind == right.Kind || left.Share < 0.7 || right.Share < 0.7) continue;
                if (System.Math.Abs(gen.SurfaceHeight(x + (int)(ux * 40), z + (int)(uz * 40)) - h) <= 6)
                    return new Viewpoint(new BlockPos(x, h + 1 + lift, z), d * System.Math.Tau / 8, -0.5, true);
            }
        }
        return null;
    }
}
