using Selfcraft.Core.Content.Forage;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

// Paket Forage: Termitenhügel im warmen, trockenen Land, morsche Stämme und Stümpfe im Wald, Schösslinge am Fuß der Bambushaine. Nur in freie Zellen (Luft
// oder Gras) auf festem Boden; sonst bleibt die Welt, wie sie war.
public sealed partial class TerrainGenerator
{
    /// <summary>Für den Vergleich in Tests abschaltbar.</summary>
    public bool Foraging { get; init; } = true;

    private const int MoundSalt = 0x4640, RottenSalt = 0x4650, ShootSalt = 0x4660;

    /// <summary>
    /// Vintage Story (blockpatches, termitemound): 22–37 °C, Regen 0,25–0,39, Fruchtbarkeit höchstens 0,55; je Chunk-Säule selten ein paar Hügel, sehr selten
    /// ein ganzes Feld.
    /// </summary>
    private const double MoundColdest = 22, MoundWarmest = 37, MoundDriest = 0.25 * 255, MoundWettest = 0.39 * 255;

    private bool ApplyForage(Chunk chunk)
    {
        if (!Foraging || MeanTemperature is null) return false; // ohne Klima (Tests, Werkzeuge) bleibt die Welt wie sie ist
        bool placed = ApplyRotten(chunk);
        placed |= ApplyMounds(chunk);
        placed |= ApplyShoots(chunk);
        return placed;
    }

    /// <summary>Höhe und Boden, wenn hier in der Wildnis etwas liegen kann.</summary>
    private (int Ground, ushort Top)? ForageGround(int x, int z)
    {
        var g = GroundAt(x, z);
        int h = g.Height;
        if (h <= Sea + 1 || g.Flooded || g.Water > h || NearStart(x, z, StartClear)) return null;
        var finished = FinishedGroundAt(x, z);
        if (finished.Height != h) return null;
        int drop = DropAt(x, z, h);
        if (drop > 1 || IsCaveMouth(x, z) || _structures.PlansNear(x, z, 3).Count > 0 || TradeCampNear(x, z, 3) is not null || OverhangNear(x, z, 1) || DeadWoodAt(x, z)) return null;
        return (h, SurfaceOf(x, z, finished, drop).Top);
    }

    private bool ForageSet(Chunk chunk, int x, int y, int z, ushort block)
    {
        var o = chunk.Pos.Origin;
        int lx = x - o.X, ly = y - o.Y, lz = z - o.Z;
        if ((uint)lx >= S || (uint)ly >= S || (uint)lz >= S) return false;
        ushort here = chunk.Get(lx, ly, lz);
        if (here != BlockIds.Air && here != BlockIds.TallGrass && here != BlockIds.SavannaGrass && here != BlockIds.DryGrassTuft) return false;
        if (ly > 0 && !BlockRegistry.IsSolid(chunk.Get(lx, ly - 1, lz))) return false; // etwa über einem Höhleneingang
        foreach (var form in DetailsIn(x, z, x, z))
            if (form.Covers(x, z)) return false;
        chunk.Set(lx, ly, lz, block);
        return true;
    }

    private static bool InColumn(in ChunkPos chunk, int x, int z) => x >> 5 == chunk.X && z >> 5 == chunk.Z;

    // ---------------- Termitenhügel ----------------

    private bool ApplyMounds(Chunk chunk)
    {
        bool placed = false;
        for (int kz = chunk.Pos.Z - 1; kz <= chunk.Pos.Z + 1; kz++)
        for (int kx = chunk.Pos.X - 1; kx <= chunk.Pos.X + 1; kx++)
        {
            var rng = new Random(unchecked((int)Hashing.Hash(Seed, kx, MoundSalt, kz)));
            bool warm = false, asked = false;
            foreach (bool large in new[] { false, true })
            {
                double roll = rng.NextDouble();
                int count, spread;
                if (roll < 0.005) (count, spread) = (System.Math.Max(1, 15 + rng.Next(-20, 21)), 25); // ein Termitenfeld
                else if (roll < 0.105) (count, spread) = (1 + (int)(4 * System.Math.Pow(rng.NextDouble(), 2)), 10);
                else continue;
                int ax = kx * S + rng.Next(S), az = kz * S + rng.Next(S);
                for (int i = 0; i < count; i++)
                {
                    int x = ax + rng.Next(-spread, spread + 1), z = az + rng.Next(-spread, spread + 1);
                    if (!InColumn(chunk.Pos, x, z)) continue;
                    if (!asked) (warm, asked) = (MoundCountry(kx * S + S / 2, kz * S + S / 2, loose: true), true);
                    if (warm) placed |= PlaceMound(chunk, x, z, large);
                }
            }
        }
        return placed;
    }

    /// <summary>Liegt hier Termitenland? <paramref name="loose"/>: grob für eine ganze Säule.</summary>
    private bool MoundCountry(int x, int z, bool loose)
    {
        int h = GroundAt(x, z).Height;
        double mean = MeanAt(x, z, h), rain = Rain(x, z, h);
        return loose
            ? mean >= MoundColdest - 4 && mean <= MoundWarmest + 4 && rain >= MoundDriest - 25 && rain <= MoundWettest + 25
            : mean >= MoundColdest && mean <= MoundWarmest && rain >= MoundDriest && rain <= MoundWettest;
    }

    private bool PlaceMound(Chunk chunk, int x, int z, bool large)
    {
        if (ForageGround(x, z) is not var (h, top) || !MoundCountry(x, z, loose: false)) return false;
        bool sandy = top is BlockIds.Sand or BlockIds.StonySand;
        if (!sandy && !Soil.IsGrass(top) && !Soil.IsDirt(top) && top is not (BlockIds.DryTurf or BlockIds.CrackedEarth)) return false;
        if (Soil.Fertility(top) > 0.55) return false;
        return ForageSet(chunk, x, h + 1, z, ForageIds.Mound(sandy, large));
    }

    // ---------------- Morsche Stämme ----------------

    private bool ApplyRotten(Chunk chunk)
    {
        bool placed = false;
        for (int kz = chunk.Pos.Z - 1; kz <= chunk.Pos.Z + 1; kz++)
        for (int kx = chunk.Pos.X - 1; kx <= chunk.Pos.X + 1; kx++)
        {
            var rng = new Random(unchecked((int)Hashing.Hash(Seed, kx, RottenSalt, kz)));
            for (int attempt = 0; attempt < 2; attempt++)
            {
                double roll = rng.NextDouble(), shape = rng.NextDouble();
                int x = kx * S + rng.Next(S), z = kz * S + rng.Next(S), length = shape < 0.35 ? 1 : 2 + rng.Next(2);
                bool stump = shape < 0.35, alongX = rng.Next(2) == 0;
                if (roll >= 0.12) continue;
                // alle Blöcke des Stamms müssen in der Nähe der Säule liegen, sonst lohnt das Fragen nicht
                bool here = false;
                for (int i = 0; i < length; i++) here |= InColumn(chunk.Pos, x + (alongX ? i : 0), z + (alongX ? 0 : i));
                if (!here || !RottenWoods(x, z, out int ground)) continue;
                bool flat = true;
                for (int i = 1; i < length && flat; i++)
                    flat = ForageGround(x + (alongX ? i : 0), z + (alongX ? 0 : i)) is var (h, top) && h == ground && Soil.CanPlant(top);
                if (!flat) continue;
                ushort block = stump ? ForageIds.RottenStump : alongX ? ForageIds.RottenLogX : ForageIds.RottenLogZ;
                for (int i = 0; i < length; i++)
                    placed |= ForageSet(chunk, x + (alongX ? i : 0), ground + 1, z + (alongX ? 0 : i), block);
            }
        }
        return placed;
    }

    private bool RottenWoods(int x, int z, out int ground)
    {
        ground = 0;
        if (Forest01(x, z) < 0.55 || ForageGround(x, z) is not var (h, top) || !Soil.CanPlant(top)) return false;
        double mean = MeanAt(x, z, h), rain = Rain(x, z, h) / 255;
        ground = h;
        return mean is >= -2 and <= 30 && rain >= 0.35;
    }

    // ---------------- Bambusschösslinge ----------------

    /// <summary>So weit vom Stamm stehen die Schösslinge höchstens.</summary>
    private const int ShootReach = 3;

    private bool ApplyShoots(Chunk chunk)
    {
        var o = chunk.Pos.Origin;
        bool placed = false;
        foreach (var (tx, tz, plan) in TreesIn(o.X - ShootReach, o.Z - ShootReach, o.X + S - 1 + ShootReach, o.Z + S - 1 + ShootReach))
        {
            if (plan.Kind is not (TreeKind.GreenBamboo or TreeKind.BrownBamboo)) continue;
            var rng = new Random(unchecked((int)Hashing.Hash(Seed, tx, ShootSalt, tz)));
            double roll = rng.NextDouble();
            int count = roll < 0.3 ? 1 : roll < 0.4 ? 2 : 0;
            for (int i = 0; i < count; i++)
            {
                int x = tx + rng.Next(-ShootReach, ShootReach + 1), z = tz + rng.Next(-ShootReach, ShootReach + 1);
                if (!InColumn(chunk.Pos, x, z) || ForageGround(x, z) is not var (h, top) || !Soil.CanPlant(top)) continue;
                placed |= ForageSet(chunk, x, h + 1, z, plan.Kind == TreeKind.GreenBamboo ? ForageIds.ShootGreen : ForageIds.ShootBrown);
            }
        }
        return placed;
    }
}
