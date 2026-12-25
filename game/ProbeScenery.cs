using System;
using System.Collections.Generic;
using System.Linq;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Ein Standpunkt für ein Foto: Füße, Blickrichtung und Neigung (Bogenmaß wie beim Spieler). <see cref="Raised"/>: in der Luft, die Probe
/// stellt einen Block darunter.
/// </summary>
public readonly record struct Viewpoint(BlockPos Feet, double Yaw, double Pitch, bool Raised = false);

/// <summary>
/// Sucht in der erzeugten Welt Standpunkte, von denen man eine Landschaft gut sieht. Rechnet nur mit der Welterzeugung, nicht mit
/// Koordinaten von Hand: die Fotos bleiben richtig, wenn sich die Erzeugung ändert.
/// </summary>
public static class ProbeScenery
{
    private const double Eye = 1.6;

    /// <summary>
    /// Der Standpunkt mit dem größten sichtbaren Höhenunterschied in einer Gegend, die <paramref name="fits"/> erfüllt; gesucht wird in
    /// Ringen um die Mitte. <paramref name="calm"/>: lieber sanftes Land statt Wände (Wüste, Heide, Ebene). <paramref name="lift"/>: so
    /// viele Blöcke über dem Boden, damit Bäume und Gras nicht im Bild stehen. <paramref name="sides"/>: Ordnet jede Stelle der Seite 1 oder 2
    /// einer Grenze zu (0: keine); gesucht ist dann der Blick, der von beiden Seiten viel zeigt.
    /// </summary>
    public static Viewpoint? Overlook(TerrainGenerator gen, int cx, int cz, int radius, Func<int, int, bool> fits, bool calm = false, int lift = 0,
        Func<int, int, int>? sides = null)
    {
        Viewpoint? best = null;
        double bestScore = double.MinValue;
        int found = 0;
        for (int r = 0; r <= radius && found < 60; r += 48)
        for (int k = 0, n = System.Math.Max(1, r / 8); k < n && found < 60; k++)
        {
            double a = k * System.Math.Tau / n;
            int x = cx + (int)(System.Math.Cos(a) * r), z = cz + (int)(System.Math.Sin(a) * r);
            var g = gen.GroundAt(x, z);
            if (g.Flooded || !fits(x, z) || !Open(gen, x, z, g.Height, lift > 0 ? 8 : 5)) continue;
            bool any = false;
            for (int d = 0; d < 16; d++)
            {
                double yaw = d * System.Math.Tau / 16;
                if (Look(gen, x, z, g.Height + 1 + lift + Eye, yaw, fits, calm, sides) is not { } view || view.Score <= bestScore) continue;
                (best, bestScore, any) = (new Viewpoint(new BlockPos(x, g.Height + 1 + lift, z), yaw, view.Pitch, lift > 0), view.Score, true);
            }
            if (any || bestScore > double.MinValue) found++;
        }
        return best;
    }

    /// <summary>Kein Baum und kein Buschwerk dicht um den Standpunkt, der Boden ringsum begehbar.</summary>
    private static bool Open(TerrainGenerator gen, int x, int z, int h, int reach = 5)
    {
        if (gen.IsCaveMouth(x, z) || gen.Structures.PlansNear(x, z, 12).Count > 0) return false;
        for (int dz = -reach; dz <= reach; dz++)
        for (int dx = -reach; dx <= reach; dx++)
        {
            int own = gen.SurfaceHeight(x + dx, z + dz);
            if (own > h + 2 && System.Math.Abs(dx) + System.Math.Abs(dz) < 9 || gen.HasTree(x + dx, z + dz, own)) return false;
        }
        return true;
    }

    /// <summary>Was in dieser Richtung zu sehen ist: Höhenspanne der sichtbaren Punkte zwischen 26 und 140 Blöcken, dazu die passende Neigung.</summary>
    private static (double Score, double Pitch)? Look(TerrainGenerator gen, int x, int z, double eye, double yaw, Func<int, int, bool> fits, bool calm,
        Func<int, int, int>? sides)
    {
        double low = double.MaxValue, high = double.MinValue, lowAngle = 0, highAngle = 0;
        int seen = 0, own = 0, trees = 0, one = 0, two = 0;
        foreach (double side in sides is null ? new[] { -0.45, 0, 0.45 } : [-0.45, -0.3, -0.15, 0, 0.15, 0.3, 0.45])
        {
            double ux = -System.Math.Sin(yaw + side), uz = -System.Math.Cos(yaw + side), top = double.MinValue;
            for (int s = 2; s <= 140; s += s < 14 ? 2 : 4)
            {
                int px = x + (int)(ux * s), pz = z + (int)(uz * s), h = gen.SurfaceHeight(px, pz);
                double angle = System.Math.Atan2(h + 1 - eye, s);
                if (s < 14)
                {
                    if (h + 1 > eye - 0.5) return null; // steht im Weg
                    if (gen.HasTree(px, pz, h)) return null;
                }
                if (s < 40 && gen.HasTree(px, pz, h)) trees++;
                if (angle < top) continue;
                top = angle;
                if (s < 26) continue;
                seen++;
                if (fits(px, pz)) own++;
                int where = sides?.Invoke(px, pz) ?? 0;
                if (where == 1) one++;
                if (where == 2) two++;
                if (h < low) (low, lowAngle) = (h, angle);
                if (h > high) (high, highAngle) = (h, angle);
            }
        }
        if (seen < 6 || own < seen * 0.6 || trees > (sides is null ? 4 : 9)) return null;
        if (sides is not null && System.Math.Min(one, two) < 6) return null;
        // kein Baum im Bildfeld, dessen Krone die Sicht verdeckt
        for (int s = 6; s < 24; s += 2)
        for (int w = -s * 2 / 3; w <= s * 2 / 3; w += 1)
        {
            int px = x + (int)(-System.Math.Sin(yaw) * s + System.Math.Cos(yaw) * w), pz = z + (int)(-System.Math.Cos(yaw) * s - System.Math.Sin(yaw) * w), h = gen.SurfaceHeight(px, pz);
            if (h + 8 > eye - s * 0.5 && gen.HasTree(px, pz, h)) return null;
        }
        double span = high - low;
        double score = (calm ? -System.Math.Abs(span - 8) + seen * 0.5 : System.Math.Min(span, 70)) - trees * 3;
        if (sides is not null) score = System.Math.Min(one, two) * 4 - trees;
        return (score, System.Math.Clamp((lowAngle + highAngle) / 2, -0.6, 0.35));
    }

    /// <summary>Am Fuß der höchsten steilen Wand der Gegend, die <paramref name="fits"/> erfüllt, mit freiem Blick auf sie.</summary>
    public static Viewpoint? Cliff(TerrainGenerator gen, int cx, int cz, int radius, Func<int, int, bool> fits)
    {
        Viewpoint? best = null;
        double bestScore = 9;
        for (int r = 0, found = 0; r <= radius && found < 40; r += 24)
        for (int k = 0, n = System.Math.Max(1, r / 6); k < n && found < 40; k++)
        {
            double a = k * System.Math.Tau / n;
            int x = cx + (int)(System.Math.Cos(a) * r), z = cz + (int)(System.Math.Sin(a) * r);
            if (!fits(x, z)) continue;
            int h = gen.SurfaceHeight(x, z);
            for (int d = -1; d <= 1; d++) // nur Wände nach Süden: Sie liegen in der Sonne
            {
                double yaw = d * System.Math.Tau / 8, ux = -System.Math.Sin(yaw), uz = -System.Math.Cos(yaw);
                int H(double s, double w) => gen.SurfaceHeight(x + (int)(ux * s - uz * w), z + (int)(uz * s + ux * w));
                // Wand auf voller Breite: hinten hoch, davor flach
                double rise = System.Math.Min(H(16, 0), System.Math.Min(H(16, -8), H(16, 8))) - h;
                if (rise <= bestScore || System.Math.Max(H(5, 0), H(9, 0)) > h + 2 || gen.GroundAt(x, z).Flooded || !Open(gen, x, z, h, 4)) continue;
                bool trees = false;
                for (int s = 4; s < 18 && !trees; s += 1)
                for (int w = -s / 2 - 2; w <= s / 2 + 2 && !trees; w++)
                {
                    int px = x + (int)(ux * s - uz * w), pz = z + (int)(uz * s + ux * w);
                    trees = gen.HasTree(px, pz, gen.SurfaceHeight(px, pz));
                }
                if (trees) continue;
                (best, bestScore) = (new Viewpoint(new BlockPos(x, h + 1, z), yaw, System.Math.Min(0.5, System.Math.Atan2(rise * 0.45 - Eye, 13))), rise);
                found++;
            }
        }
        return best;
    }

    /// <summary>Vor der Stelle mit den meisten losen Steinen im Gras, in flachem, offenem Land der Gegend, die <paramref name="fits"/> erfüllt.</summary>
    public static Viewpoint? LooseStones(TerrainGenerator gen, int cx, int cz, int radius, Func<int, int, bool> fits)
    {
        const int S = WorldConstants.ChunkSize;
        Viewpoint? best = null;
        int most = 0;
        for (int r = 0, found = 0; r <= radius && found < 40; r += 96)
        for (int k = 0, n = System.Math.Max(1, r / 32); k < n && found < 40; k++)
        {
            double a = k * System.Math.Tau / n;
            int x = (cx + (int)(System.Math.Cos(a) * r)) / S * S + 16, z = (cz + (int)(System.Math.Sin(a) * r)) / S * S + 16, h = gen.SurfaceHeight(x, z);
            if (!fits(x, z) || gen.GroundAt(x, z).Flooded || (h & 31) is < 5 or > 26 || !Open(gen, x, z, h, 6) || System.Math.Abs(gen.SurfaceHeight(x, z - 8) - h) > 2) continue;
            var chunk = gen.Generate(new BlockPos(x, h + 1, z).Chunk);
            int stones = 0;
            for (int dz = -8; dz <= -2; dz++)
            for (int dx = -4; dx <= 4; dx++)
                if (gen.SurfaceHeight(x + dx, z + dz) + 1 - (h & ~31) is var y and >= 0 and < S && Rocks.IsLoose(chunk.Get(16 + dx, y, 16 + dz))) stones++;
            if (stones == 0) continue;
            found++;
            if (stones > most) (best, most) = (new Viewpoint(new BlockPos(x, h + 1, z), 0, -0.55), stones);
        }
        return best;
    }

    /// <summary>Am Ufer des größten Sees in der Nähe, der <paramref name="fits"/> erfüllt, mit Blick über das Wasser.</summary>
    public static Viewpoint? Lakeside(TerrainGenerator gen, int cx, int cz, int range, Func<LakeSite, bool> fits)
    {
        foreach (var lake in gen.LakesNear(cx, cz, range).Where(fits).OrderByDescending(l => l.Radius).Take(12))
        for (int k = 0; k < 24; k++)
        {
            double yaw = k * System.Math.Tau / 24, ux = -System.Math.Sin(yaw), uz = -System.Math.Cos(yaw);
            for (int s = 3; s < lake.Radius * 3; s++) // von der Mitte rückwärts bis ans Land
            {
                int x = lake.X - (int)(ux * s), z = lake.Z - (int)(uz * s);
                var g = gen.GroundAt(x, z);
                if (g.Flooded) continue;
                int bx = x - (int)(ux * 4), bz = z - (int)(uz * 4), h = gen.SurfaceHeight(bx, bz);
                if (gen.GroundAt(bx, bz).Flooded || h < lake.Level || h > lake.Level + 5 || !Open(gen, bx, bz, h)) break;
                return new Viewpoint(new BlockPos(bx, h + 3, bz), yaw, -0.17 - (h - lake.Level) * 0.03, true); // über dem hohen Gras
            }
        }
        return null;
    }

    /// <summary>Frei vor dem nächsten Findling, der <paramref name="fits"/> erfüllt, mit der Sonne eher im Rücken.</summary>
    public static Viewpoint? Boulder(TerrainGenerator gen, int cx, int cz, int range, Func<DetailForm, bool> fits)
    {
        foreach (var form in gen.DetailsIn(cx - range, cz - range, cx + range, cz + range).Where(f => f.Kind == DetailKind.Boulder && fits(f))
            .OrderBy(f => System.Math.Abs(f.X - cx) + System.Math.Abs(f.Z - cz)).Take(200))
        {
            int foot = gen.SurfaceHeight(form.X, form.Z), away = form.Blocks.Max(b => System.Math.Max(System.Math.Abs(b.X - form.X), System.Math.Abs(b.Z - form.Z))) + 7;
            for (int k = 0; k < 12; k++)
            {
                double yaw = k * System.Math.Tau / 12, ux = -System.Math.Sin(yaw), uz = -System.Math.Cos(yaw);
                int x = form.X - (int)System.Math.Round(ux * away), z = form.Z - (int)System.Math.Round(uz * away), h = gen.SurfaceHeight(x, z);
                if (System.Math.Abs(h - foot) > 1 || gen.GroundAt(x, z).Flooded || !Open(gen, x, z, h) || !Open(gen, form.X, form.Z, foot, 7)) continue;
                return new Viewpoint(new BlockPos(x, h + 2, z), yaw, -0.16, true);
            }
        }
        return null;
    }

    /// <summary>Vor einem Höhleneingang am Hang oder am Rand eines Einsturztrichters; der mit den wenigsten Bäumen ringsum (Licht).</summary>
    public static Viewpoint? Entrance(TerrainGenerator gen, int cx, int cz, int range, bool sinkhole)
    {
        foreach (var e in gen.EntrancesNear(cx, cz, range).Where(e => e.Sinkhole == sinkhole)
            .OrderBy(e => System.Math.Abs(e.X - cx) + System.Math.Abs(e.Z - cz)).Take(40).OrderBy(e => Trees(e.X, e.Z)))
        for (int s = sinkhole ? 17 : 9; s >= (sinkhole ? 9 : 5); s--) // nah genug, dass hohes Gras das Tor nicht verdeckt
        {
            int x = e.X - (int)(e.InX * s), z = e.Z - (int)(e.InZ * s), h = gen.SurfaceHeight(x, z);
            if (!Clear(s)) continue;
            double yaw = System.Math.Atan2(-e.InX, -e.InZ), aim = sinkhole ? e.Y - 6 : e.Y + 1.5;
            int up = sinkhole ? 0 : 2; // über dem hohen Gras
            return new Viewpoint(new BlockPos(x, h + 1 + up, z), yaw, System.Math.Atan2(aim - (h + 1 + up + Eye), s), up > 0);

            bool Clear(int far)
            {
                if (gen.IsCaveMouth(x, z) || System.Math.Abs(h - e.Y) > 5) return false;
                for (int t = 0; t <= far; t++)
                for (int side = -2; side <= 2; side++)
                {
                    int px = x + (int)(e.InX * t - e.InZ * side), pz = z + (int)(e.InZ * t + e.InX * side), own = gen.SurfaceHeight(px, pz);
                    if (gen.HasTree(px, pz, own) || !sinkhole && t < far - 1 && own > System.Math.Max(h, e.Y) + 1) return false;
                }
                return true;
            }
        }
        return null;

        int Trees(int ex, int ez)
        {
            int trees = 0;
            for (int dz = -14; dz <= 14; dz++)
            for (int dx = -14; dx <= 14; dx++)
                if (gen.HasTree(ex + dx, ez + dz, gen.SurfaceHeight(ex + dx, ez + dz))) trees++;
            return trees;
        }
    }

    /// <summary>
    /// Der größte offene Raum unter Tage in der Nähe, mit Leuchtendem oder See (<paramref name="lake"/>): ein Standpunkt am Boden mit freiem Blick.
    /// </summary>
    public static Viewpoint? Hall(TerrainGenerator gen, int cx, int cz, int chunks, bool lake)
    {
        const int s = WorldConstants.ChunkSize;
        var made = new Dictionary<ChunkPos, Chunk>();
        ushort At(int x, int y, int z)
        {
            var p = new ChunkPos(x >> 5, y >> 5, z >> 5);
            if (!made.TryGetValue(p, out var c)) made[p] = c = gen.Generate(p);
            return c.Get(x & 31, y & 31, z & 31);
        }
        Viewpoint? best = null;
        double bestScore = 0;
        for (int gz = -chunks; gz <= chunks; gz++)
        for (int gx = -chunks; gx <= chunks; gx++)
        for (int j = 0; j < 125; j++)
        {
            int x = (cx & ~31) + gx * s + 3 + j % 5 * 6, z = (cz & ~31) + gz * s + 3 + j / 5 % 5 * 6, y = 24 + j / 25 * 14, roof = gen.SurfaceHeight(x, z);
            if (y > roof - 20 || At(x, y, z) != BlockIds.Air) continue;
            while (y > 10 && At(x, y - 1, z) == BlockIds.Air) y--;
            if (!BlockRegistry.IsSolid(At(x, y - 1, z)) || At(x, y + 1, z) != BlockIds.Air) continue;
            for (int d = 0; d < 12; d++)
            {
                double yaw = d * System.Math.Tau / 12;
                int open = 0, glow = 0, wet = 0;
                foreach (double side in new[] { -0.5, -0.25, 0, 0.25, 0.5 })
                foreach (double tilt in new[] { -0.35, -0.1, 0.2 })
                {
                    double ux = -System.Math.Sin(yaw + side), uz = -System.Math.Cos(yaw + side);
                    for (int t = 1; t < 30; t++)
                    {
                        ushort id = At(x + (int)(ux * t), (int)(y + Eye + tilt * t), z + (int)(uz * t));
                        if (id is BlockIds.GlowShroom or BlockIds.GlowThreads) glow++;
                        if (BlockRegistry.IsStillWater(id)) { wet++; break; }
                        if (BlockRegistry.IsSolid(id)) break;
                        open++;
                    }
                }
                double score = open + glow * 6 + (lake ? wet * 40 : -wet * 10);
                if (score <= bestScore || lake && wet < 2) continue;
                (best, bestScore) = (new Viewpoint(new BlockPos(x, y, z), yaw, -0.08), score);
            }
        }
        return best;
    }

    /// <summary>
    /// Plätze für Fackeln vor dem Betrachter: freier Boden im Blickfeld bis 24 Blöcke weit, bis 16 tiefer und 5 höher, mindestens
    /// 5 Blöcke auseinander, die nächsten zuerst.
    /// </summary>
    public static List<BlockPos> TorchSpots(IBlockAccess world, BlockPos feet, double yaw, int most = 14)
    {
        var spots = new List<BlockPos>();
        for (int far = 3; far <= 24 && spots.Count < most; far++)
        for (double turn = -0.9; turn <= 0.9 && spots.Count < most; turn += 0.15)
        {
            int x = feet.X - (int)System.Math.Round(System.Math.Sin(yaw + turn) * far), z = feet.Z - (int)System.Math.Round(System.Math.Cos(yaw + turn) * far);
            for (int y = feet.Y + 5; y >= feet.Y - 16; y--)
            {
                if (world.GetBlock(x, y, z) != BlockIds.Air || !BlockRegistry.IsOpaque(world.GetBlock(x, y - 1, z))) continue;
                var p = new BlockPos(x, y, z);
                if (spots.TrueForAll(o => (o.Center - p.Center).Length >= 5)) spots.Add(p);
                break;
            }
        }
        return spots;
    }

    /// <summary>Die nächste Breite (Z) mit dieser Jahreswärme: nach Süden wird es wärmer, nach Norden kälter.</summary>
    public static int Latitude(Climate climate, int hx, int hz, double mean)
    {
        int step = climate.MeanTemperature(hx, hz) < mean ? 500 : -500;
        for (int k = 0; k < 90; k++)
            if (step > 0 ? climate.MeanTemperature(hx, hz + k * step) >= mean : climate.MeanTemperature(hx, hz + k * step) <= mean) return hz + k * step;
        return hz + 90 * step;
    }
}
