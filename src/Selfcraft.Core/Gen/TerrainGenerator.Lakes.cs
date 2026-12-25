using Selfcraft.Core.World;

namespace Selfcraft.Core.Gen;

/// <summary>Seen und Teiche im Land über Meereshöhe: Becken, Böschung, Wall und Grund. Wo sie liegen, sucht <c>TerrainGenerator.LakeSites.cs</c>.</summary>
public sealed partial class TerrainGenerator
{
    /// <summary>
    /// So tief unter dem Spiegel eines Sees gibt es weder unter ihm noch in seinem Ufer Höhlen: das Wasser der Welterzeugung fließt nicht,
    /// ein Gang bis an den See ließe es als Wand in der Luft stehen.
    /// </summary>
    private const int LakeSeal = LakeDeepest + 5;

    /// <summary>
    /// Legt einen See in das Land: ändert Höhe (Becken, Damm am Rand) und Wasserspiegel. Kein Wasserblock über dem Meer darf an Luft grenzen,
    /// denn das Wasser der Welterzeugung fließt nicht. Das sichert die Form selbst, ohne die Nachbarn zu fragen: wer nicht geflutet ist und
    /// höchstens <see cref="LakeRim"/> Blöcke außerhalb des Umrisses liegt, ist mindestens so hoch wie der Spiegel.
    /// </summary>
    private void Lakes(int x, int z, ref double height, ref int water, bool ponds = true)
    {
        if (LakeAt(x, z, ponds) is not { } lake) return;
        double s = Outside(lake, x, z);
        if (s >= lake.Skirt) return;
        double shore = s + Pushed(lake, x, z), level = lake.Level;
        if (shore < 0)
        {
            // Die Insel ist ein flacher Buckel, der aus dem Grund wächst, kein stehen gebliebener Klotz
            double island = OnIsland(lake, x, z), bed = level - Depth(lake, x, z, -shore);
            height = island > 0 ? System.Math.Max(bed, level - 1 + island * 0.55 + _detail.Noise(x / 5.0, 64.1, z / 5.0))
                : System.Math.Max(bed, level - 1 + island * 0.6);
            water = lake.Level;
            return;
        }

        // Böschung: vom Ufer weg steigt das Land höchstens so steil an, bis es die alte Höhe erreicht
        double steep = _detail.Noise(x / 17.0, 60.7, z / 17.0) + 0.5 * _detail.Noise(x / 6.0, 61.3, z / 6.0);
        double grade = lake.Rocky ? System.Math.Max(0.5, 1.5 + steep * 1.6) : System.Math.Max(0.16, 0.42 + steep * 0.42);
        double bank = System.Math.Min(height, level + shore * grade + shore * shore * (lake.Rocky ? 0.12 : 0.035));
        // Wall: auf der Talseite hält ein niedriger Rücken das Wasser und läuft breit aus
        double crest = level + System.Math.Clamp(0.35 + steep, 0, 1.3);
        double shaped = System.Math.Max(bank, s <= LakeRim ? crest : crest - (s - LakeRim) * DamSlope);
        if (s <= LakeRim)
        {
            height = shaped;
            water = lake.Level;
            return;
        }
        // zum Rand der Böschung und des Gitterfeldes hin läuft alles in das alte Land aus
        int cell = lake.Radius > PondMaxRadius ? LakeCell : PondCell;
        int ex = x - FloorDiv(x, cell) * cell, ez = z - FloorDiv(z, cell) * cell;
        int seam = System.Math.Min(System.Math.Min(ex, cell - 1 - ex), System.Math.Min(ez, cell - 1 - ez));
        double keep = (1 - SmoothStep(LakeRim + (lake.Skirt - LakeRim) * 0.5, lake.Skirt, s)) * SmoothStep(0, LakeSeam, seam);
        height += (shaped - height) * keep;
    }

    /// <summary>Gefälle, mit dem ein Wall auf der Landseite ausläuft.</summary>
    private const double DamSlope = 0.3;

    /// <summary>
    /// Wassertiefe <paramref name="inward"/> Blöcke vom Ufer: an flachen Seiten ein breiter Saum von einem Block (dort wächst Schilf),
    /// an steilen fällt der Grund rasch ab.
    /// </summary>
    private double Depth(Lake lake, int x, int z, double inward)
    {
        double scale = System.Math.Max(9, lake.Radius * 0.7);
        double side = System.Math.Clamp(0.5 + 1.1 * _detail.Noise(x / scale, lake.Slice + 0.71, z / scale), 0, 1);
        double fall = lake.Radius < 9 ? 0.85 + 0.5 * side : 0.13 + 0.75 * side * side;
        if (lake.Rocky) fall *= 1.6;
        double depth = lake.Depth * (1 - System.Math.Exp(-inward * fall / lake.Depth * 1.15));
        if (depth > 2) depth += _detail.Noise(x / 7.0, 62.9, z / 7.0) * System.Math.Min(1.2, depth * 0.2);
        return System.Math.Clamp(depth, 0, LakeDeepest);
    }

    /// <summary>Bis zu dieser Wassertiefe liegt Ton offen im Seegrund.</summary>
    private const int LakeClayDepth = 5;

    /// <summary>Höchstens so viele Blöcke breit wird ein Strand am See.</summary>
    private const double LakeBeach = 3.5;

    /// <summary>
    /// Grund und Ufer eines Sees im Land (<paramref name="water"/> liegt über dem Meer). Im Flachen Sand, Kies, Erde und Ton in Flecken,
    /// in der Tiefe Schlamm (Erde) und Kies; am Ufer schmale Strände, dazwischen Gras bis ans Wasser. Teiche sind eher schlammig, große Seen
    /// eher sandig, Bergseen haben Kies und offenen Fels.
    /// </summary>
    private void LakeGround(int x, int z, int h, int water, ref ushort top, ref ushort under)
    {
        if (LakeAt(x, z) is not { } lake) return;
        int depth = water - h;
        double patch = _detail.Noise(x / 13.0, lake.Slice + 0.13, z / 13.0) + 0.45 * _detail.Noise(x / 5.0, 63.3, z / 5.0);
        double grain = Hashing.Unit(Seed + 5303, x, 0, z);
        if (depth <= 0)
        {
            // Strand in Buchten, sonst bleibt, was dort liegt (Gras, Fels)
            double wide = LakeBeach * SmoothStep(lake.Rocky ? -0.35 : 0.02, 0.45, patch) * (lake.Radius < PondMaxRadius ? 0.5 : 1);
            if (depth < -1) return;
            double off = Outside(lake, x, z) + Pushed(lake, x, z);
            if ((off < 0 ? -2 * depth : off) + grain * 0.8 > wide) return; // auf der Insel zählt die Höhe statt des Abstands
            top = under = lake.Rocky || patch > 0.42 ? BlockIds.Gravel : BlockIds.Sand;
            return;
        }
        ushort mud = Soil.Dirt(depth > 3 ? 3 : 2);
        if (lake.Rocky)
        {
            top = under = patch < -0.38 ? BlockIds.Stone : depth > 6 && patch > 0.3 ? mud : BlockIds.Gravel;
            return;
        }
        // Ton nach der Regel des Landes: blauer liegt nur bis zur Meereslinie, höher ist er rot und braucht Regen und Milde
        bool clay = depth <= LakeClayDepth && patch < 0 && h > Sea + 1 && ClayAt(x, z) && Rain(x, z, h) / 255 >= RedClayMinRain
                    && (MeanTemperature is not { } t || t(x, z) >= RedClayMinTemperature);
        double sandy = patch + (lake.Radius - 14) * 0.006 - System.Math.Max(0, depth - 3) * 0.12 + (grain - 0.5) * 0.12;
        top = under = clay ? BlockIds.RedClay : sandy > 0.05 ? BlockIds.Sand : sandy > -0.12 ? BlockIds.Gravel : mud;
    }
}
