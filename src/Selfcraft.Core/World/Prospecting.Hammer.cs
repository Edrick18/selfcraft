using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Was der Fels beim Abklopfen antwortet: Je näher das Erz, desto heller und länger klingt er.</summary>
public enum TapTone : byte
{
    Dull,  // dumpf: nichts in Reichweite
    Faint, // ein Nachhall: irgendwo in Reichweite
    Ring,  // klingt: nah
    Sing,  // singt: gleich dahinter
}

/// <summary>
/// Geologenhammer (Kupferzeit). Er kann zweierlei: aus drei Gesteinsproben sagen, wie viel Erz unter der Gegend liegt (<see cref="OreTraces"/>),
/// und den Fels abklopfen, um Erz in der Nähe zu hören (die echten Blöcke). Server und Spiel rechnen mit denselben Regeln. Zahlen vorläufig
/// (Entwurf von Claude).
/// </summary>
public static partial class Prospecting
{
    // ---------------- Drei Proben ----------------

    /// <summary>So viele Proben ergeben ein Ergebnis; es gilt für die Mitte der Stellen.</summary>
    public const int HammerSamples = 3;

    /// <summary>So weit müssen die Proben waagrecht auseinander liegen, und so weit dürfen sie höchstens von der ersten entfernt sein (Blöcke).</summary>
    public const int SampleGap = 6, SampleSpread = 40;

    /// <summary>So lange wartet eine angefangene Reihe auf die nächste Probe (Sekunden), danach gilt sie nicht mehr.</summary>
    public const double SampleWait = 300;

    /// <summary>Pausen zwischen zwei Schlägen (Sekunden): eine Probe abschlagen, abklopfen.</summary>
    public const double StrikePause = 0.6, TapPause = 0.8;

    /// <summary>Ist diese Probe zu nah an einer der bisherigen? Es zählt nur der waagrechte Abstand: Tiefer im selben Schacht erfährt man nichts Neues.</summary>
    public static bool TooClose(IEnumerable<BlockPos> samples, BlockPos at) => samples.Any(p => Apart(p, at.X, at.Z) < SampleGap);

    /// <summary>Gehört eine Probe an dieser Stelle noch zu der Reihe, die bei <paramref name="first"/> begann?</summary>
    public static bool InSpread(BlockPos first, double x, double z) => Apart(first, x, z) <= SampleSpread;

    private static double Apart(BlockPos a, double x, double z) => System.Math.Sqrt((a.X - x) * (a.X - x) + (a.Z - z) * (a.Z - z));

    /// <summary>
    /// Ist der Spieler noch in der Gegend seiner ersten Probe? Etwas weiter als die Proben selbst liegen dürfen, damit ein Umweg um einen Berg oder
    /// durch einen Gang die Reihe nicht kostet.
    /// </summary>
    public static bool StaysNear(BlockPos first, Vec3d player) => Apart(first, player.X, player.Z) <= SampleSpread + 24;

    /// <summary>Wo der Hammer trifft: die Mitte der Seite (<see cref="StorageParts.FaceOf"/>), ein wenig vor dem Fels.</summary>
    public static Vec3d HitPoint(BlockPos pos, int face)
    {
        var (nx, ny, nz) = PowerNet.Dirs[face];
        return pos.Center + new Vec3d(nx, ny, nz) * HitLift;
    }

    private const double HitLift = 0.53;

    /// <summary>Welcher Block zu einem Treffer (<see cref="HitPoint"/>) gehört und wohin seine Seite zeigt: Das Spiel lässt dort Splitter fliegen.</summary>
    public static (BlockPos Block, int Nx, int Ny, int Nz) HitBlock(Vec3d point)
    {
        for (int face = 0; face < 6; face++)
        {
            var (nx, ny, nz) = PowerNet.Dirs[face];
            var center = point - new Vec3d(nx, ny, nz) * HitLift;
            var block = center.ToBlockPos();
            if ((block.Center - center).Length < 0.01) return (block, nx, ny, nz);
        }
        return (point.ToBlockPos(), 0, 1, 0);
    }

    /// <summary>Die Mitte der Proben: Für sie gilt das Ergebnis.</summary>
    public static (int X, int Z) Middle(IReadOnlyCollection<BlockPos> samples) =>
        ((int)System.Math.Round(samples.Average(p => (double)p.X)), (int)System.Math.Round(samples.Average(p => (double)p.Z)));

    // ---------------- Abklopfen ----------------

    /// <summary>Bis zu diesen Abständen (Blöcke) singt und klingt der Fels; darüber, bis zur Reichweite des Hammers, hallt er nur nach.</summary>
    public const int SingRange = 2, RingRange = 4;

    /// <summary>So weit hört dieser Hammer in den Fels: besseres Metall trägt weiter.</summary>
    public static int TapRange(Metal metal) => metal switch
    {
        Metal.Copper => 6,
        Metal.Bronze or Metal.BismuthBronze => 8,
        Metal.Iron => 10,
        _ => 12,
    };

    /// <summary>Woran man mit dem Hammer schlägt: Fels und Erz, wie sie gewachsen sind (nichts Behauenes, nichts Gemauertes).</summary>
    public static bool IsHammerRock(ushort block) => ElectricItems.Drills(block);

    /// <summary>Abstand (Blöcke) zum nächsten Erz rund um diese Stelle, höchstens <paramref name="range"/>, oder null.</summary>
    public static double? NearestOre(IBlockAccess world, BlockPos at, int range)
    {
        int best = int.MaxValue;
        for (int dy = -range; dy <= range; dy++)
        for (int dz = -range; dz <= range; dz++)
        for (int dx = -range; dx <= range; dx++)
        {
            int d = dx * dx + dy * dy + dz * dz;
            if (d < best && d <= range * range && OreScan.KindOf(world.GetBlock(at.X + dx, at.Y + dy, at.Z + dz)) >= 0) best = d;
        }
        return best == int.MaxValue ? null : System.Math.Sqrt(best);
    }

    public static TapTone ToneAt(double? distance) => distance switch
    {
        null => TapTone.Dull,
        <= SingRange => TapTone.Sing,
        <= RingRange => TapTone.Ring,
        _ => TapTone.Faint,
    };

    // ---------------- Anzeige ----------------

    /// <summary>Der Gegenstand, dessen Bild auf dem Zettel für ein Erz steht (<see cref="OreScan.Kinds"/>).</summary>
    public static ushort HammerSign(int ore) => ore switch
    {
        OreScan.Copper => ItemIds.CopperNugget,
        OreScan.Tin => ItemIds.Cassiterite,
        OreScan.Iron => ItemIds.IronOreChunk,
        OreScan.Coal => ItemIds.Coal,
        OreScan.Saltpeter => ItemIds.Saltpeter,
        OreScan.Phosphorite => ItemIds.Phosphorite,
        OreScan.Salt => ItemIds.SaltLump,
        OreScan.Zinc => ItemIds.Sphalerite,
        OreScan.Bismuth => ItemIds.Bismuthinite,
        OreScan.Chrome => ItemIds.Chromite,
        OreScan.Sulfur => ItemIds.Sulfur,
        OreScan.Lead => ItemIds.Galena,
        OreScan.Silver => Content.OreIds.SilverNugget,
        OreScan.Nickel => Content.OreIds.NickelNugget,
        _ => ItemIds.GoldNugget,
    };
}
