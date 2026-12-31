using Selfcraft.Core.Audio;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>Ein Fisch, wie ihn das Echolot vorfindet: Mitte und Länge in Blöcken.</summary>
public readonly record struct SounderFish(Vec3d At, double Length);

/// <summary>
/// Echo eines Fischs. <paramref name="Depth"/>: Weg des Schalls unter der Wasserfläche. Fährt das Boot über ihn hinweg, ist er erst länger, dann kürzer
/// und wieder länger, daraus wird auf dem Bild die Sichel. <paramref name="Strength"/>: 1 genau unter dem Boot, 0 am Rand des Kegels.
/// </summary>
public readonly record struct FishEcho(float Depth, float Length, float Strength, bool Shoal);

/// <summary>
/// Eine Messung. <paramref name="Ground"/>: Tiefe des Grunds, null außer Reichweite. <paramref name="Hard"/>: 0 weich (Schlamm, Erde) bis 1 hart (Fels).
/// <paramref name="Weeds"/>: wie dicht es dort bewachsen ist (0 bis 1).
/// </summary>
public sealed record Sounding(float? Ground, float Hard, float Weeds, FishEcho[] Fish);

/// <summary>
/// Echolot: ein Gerät, das man an ein Boot baut. Es zeigt am Steuer den Grund und die Fische darüber. Gemessen wird nur im Spiel aus dem, was es
/// ohnehin kennt; alles hier sind reine Funktionen. Alle Zahlen vorläufig.
/// </summary>
public static class Sounder
{
    /// <summary>Kacheln der Gruppe Hafen: Gehäuse, Gummi, Drehknopf, Bild (für den Gegenstand), dunkle Scheibe, Kabel, Bügel, Tasten, Geber.</summary>
    public const int TileCase = 24, TileTrim = 25, TileKnob = 26, TilePicture = 27, TileGlass = 28, TileCable = 29, TileBracket = 30, TileKeys = 31, TileCone = 32;

    /// <summary>So tief reicht es (Blöcke), und so oft misst es je Sekunde.</summary>
    public const int Range = 24;
    public const double PerSecond = 10;

    /// <summary>Halbmesser des Kegels an der Wasserfläche und wie viel er je Block Tiefe weiter wird; ein langer Fisch reicht mit seiner Länge weiter hinein.</summary>
    private const double ConeTop = 1.4, ConeSpread = 0.45, ConeLength = 0.5;

    /// <summary>Kleine Fische, von denen so viele andere so nahe sind, verschwimmen zu einer Wolke.</summary>
    private const int ShoalOthers = 3;
    private const double ShoalGap = 2.2, ShoalLength = 0.6;

    /// <summary>Ab diesem Boot passt es: Die kleineren haben keinen Steuerstand.</summary>
    public static BoatDef First => Boats.Get(BoatKind.Trawler);

    /// <summary>Hat dieses Boot einen Platz dafür?</summary>
    public static bool Fits(BoatDef def) => def.Kind >= First.Kind && def.Kind <= BoatKind.Foil; // im Schlauchboot ist kein Halt, unter dem Luftkissen kein Wasser am Geber

    /// <summary>Gehört dieser Gegenstand an dieses Boot, so wie es jetzt ist?</summary>
    public static bool Takes(BoatDef def, BoatFlags flags, ushort item) => item == ItemIds.Sounder && Fits(def) && (flags & BoatFlags.Sounder) == 0;

    /// <summary>Läuft es gerade? Nur, solange jemand an Bord ist.</summary>
    public static bool Runs(BoatFlags flags, int[] riders)
    {
        if ((flags & BoatFlags.Sounder) == 0) return false;
        foreach (int r in riders)
            if (r != 0) return true;
        return false;
    }

    /// <summary>Halbmesser des Kegels in dieser Tiefe für einen Fisch dieser Länge.</summary>
    public static double Reach(double depth, double length) => ConeTop + ConeSpread * depth + ConeLength * length;

    /// <summary>
    /// Eine Messung unter <paramref name="at"/> (Mitte des Boots in Höhe der Wasserlinie). Null, wenn da kein Wasser ist. Fische dürfen auch weiter weg
    /// sein; was nicht im Kegel ist, fällt weg.
    /// </summary>
    public static Sounding? Measure(IBlockAccess world, Vec3d at, IReadOnlyList<SounderFish> fish)
    {
        if (Waters.SurfaceAt(world, at.X, at.Y, at.Z) is not { } top) return null;
        int y = (int)System.Math.Floor(top);
        // Grund: zwischen den vier nächsten Säulen gemittelt, damit eine Stufe auf dem Bild ein Hang wird
        int x0 = (int)System.Math.Floor(at.X - 0.5), z0 = (int)System.Math.Floor(at.Z - 0.5);
        double fx = at.X - 0.5 - x0, fz = at.Z - 0.5 - z0, ground = 0, weeds = 0;
        for (int i = 0; i < 4; i++)
        {
            int x = x0 + (i & 1), z = z0 + (i >> 1);
            double share = ((i & 1) == 0 ? 1 - fx : fx) * (i >> 1 == 0 ? 1 - fz : fz);
            if (share <= 0) continue;
            ground += share * (Ground(world, x, y, z, top) ?? Range);
            weeds += share * Growth(world.GetBlock(x, y + 1, z));
        }
        int cx = (int)System.Math.Floor(at.X), cz = (int)System.Math.Floor(at.Z);
        bool found = Ground(world, cx, y, cz, top) is not null;
        float hard = found ? Hardness(world.GetBlock(cx, (int)System.Math.Floor(top - Ground(world, cx, y, cz, top)!.Value) - 1, cz)) : 0;

        List<FishEcho>? echoes = null;
        for (int i = 0; i < fish.Count; i++)
        {
            var f = fish[i];
            double depth = top - f.At.Y, dx = f.At.X - at.X, dz = f.At.Z - at.Z, side = System.Math.Sqrt(dx * dx + dz * dz), reach = Reach(depth, f.Length);
            if (depth <= 0 || depth > Range || side >= reach || found && depth > ground + 0.5) continue; // tiefer als der Grund: in einer Höhle darunter
            double edge = side / reach;
            (echoes ??= []).Add(new((float)System.Math.Sqrt(depth * depth + side * side), (float)f.Length, (float)(1 - edge * edge), InShoal(fish, i)));
        }
        return new Sounding(found ? (float)ground : null, hard, found ? (float)weeds : 0, echoes?.ToArray() ?? []);
    }

    private static bool InShoal(IReadOnlyList<SounderFish> fish, int i)
    {
        if (fish[i].Length > ShoalLength) return false;
        int near = 0;
        for (int k = 0; k < fish.Count; k++)
            if (k != i && fish[k].Length <= ShoalLength && (fish[k].At - fish[i].At).Length < ShoalGap && ++near >= ShoalOthers) return true;
        return false;
    }

    /// <summary>Tiefe des Grunds in dieser Säule unter der Fläche <paramref name="top"/>, deren oberster Wasserblock <paramref name="y"/> ist; null zu tief oder unbekannt.</summary>
    private static double? Ground(IBlockAccess world, int x, int y, int z, double top)
    {
        for (int k = 0; k <= Range; k++)
        {
            ushort id = world.GetBlock(x, y - k, z);
            if (BlockRegistry.IsLiquid(id)) continue;
            return id == BlockIds.Air && k > 0 || !world.IsLoaded(x, y - k, z) ? null : System.Math.Max(0, top - (y - k + 1));
        }
        return null;
    }

    /// <summary>Was über der Fläche steht oder schwimmt und mit Stängeln bis zum Grund reicht.</summary>
    private static double Growth(ushort above) => above == BlockIds.Pondweed || BlockIds.IsReed(above) || Waterlife.Emerges(above) ? 1 : above is BlockIds.WaterLily or BlockIds.WaterLilyBloom or BlockIds.YellowLily or BlockIds.WaterSoldier ? 0.4 : 0;

    /// <summary>Wie hart dieser Grund den Schall zurückwirft (0 bis 1).</summary>
    public static float Hardness(ushort ground) => Sounds.Ground(ground) switch
    {
        SoundGround.Stone or SoundGround.Metal or SoundGround.Glass or SoundGround.Ice => 1,
        SoundGround.Wood or SoundGround.Gravel => 0.75f,
        SoundGround.Sand => 0.45f,
        SoundGround.Dirt or SoundGround.Grass => 0.15f,
        _ => 0.1f,
    };
}
