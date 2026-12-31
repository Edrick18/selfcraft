using System.Numerics;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Ladesäule (<see cref="ShorePower"/>) und das Kabel zum Boot.</summary>
public static partial class Models
{
    private static bool ShoreGlows(int tile) => tile == Harbor.TileOf(ShorePower.TileLampLoading) || tile == Harbor.TileOf(ShorePower.TileLampFull);

    private static IReadOnlyList<ModelBox> ShorePostBlock(ushort id) => EstateLaid(Modern.FacingOf(id), ShorePost(ShorePower.StateOf(id)));

    private static IReadOnlyList<ModelBox> ShorePostSmall => field ??= [.. ShorePost(ShoreState.Loading)];

    /// <summary>
    /// Säule mit der Rückseite im Norden: gegossener Fuß, Blechgehäuse mit Eckleisten, vorn Klappe mit Steckdose, oben unter dem Dach ein
    /// Leuchtring, den man von allen Seiten sieht. An der Seite hängt das Kabel in Schlingen am Haken, solange kein Boot daran ist.
    /// </summary>
    private static List<ModelBox> ShorePost(ShoreState state)
    {
        int body = Harbor.TileOf(ShorePower.TileCase), trim = Harbor.TileOf(ShorePower.TileTrim), foot = Harbor.TileOf(ShorePower.TileFoot),
            cable = Harbor.TileOf(ShorePower.TileCable), socket = Harbor.TileOf(ShorePower.TileSocket), brass = Electrics.TileBrass,
            lamp = Harbor.TileOf(state switch { ShoreState.Loading => ShorePower.TileLampLoading, ShoreState.Full => ShorePower.TileLampFull, _ => ShorePower.TileLampFree });
        var l = new List<ModelBox>
        {
            new(3.6f, 0, 3.6f, 12.4f, 1, 12.4f, foot), new(4.3f, 1, 4.3f, 11.7f, 1.9f, 11.7f, foot),
            new(4.9f, 1.9f, 4.9f, 11.1f, 11.6f, 11.1f, body),
            // Leuchtring zwischen Gehäuse und Dach
            new(5.3f, 11.6f, 5.3f, 10.7f, 13.4f, 10.7f, lamp),
            new(4.4f, 13.4f, 4.4f, 11.6f, 14.3f, 11.6f, trim), new(5.4f, 14.3f, 5.4f, 10.6f, 14.9f, 10.6f, body),
            // Kabeltülle: hier geht es zum Boot
            new(7, 14.9f, 7, 9, 15.6f, 9, brass), new(7.4f, 15.6f, 7.4f, 8.6f, 16, 8.6f, cable),
            // Klappe mit Steckdose
            new(5.8f, 5.4f, 11.1f, 10.2f, 10.8f, 11.4f, trim),
            new(6.4f, 6, 11.4f, 9.6f, 9.2f, 11.7f, socket),
            new(6.1f, 9.4f, 11.4f, 9.9f, 10.2f, 12.3f, trim), // Regenleiste über der Dose
            new(6.4f, 2.8f, 11.1f, 9.6f, 4.4f, 11.3f, foot),
        };
        foreach (float x in (float[])[4.7f, 10.5f])
        foreach (float z in (float[])[4.7f, 10.5f])
        {
            l.Add(new(x, 1.9f, z, x + 0.8f, 11.4f, z + 0.8f, trim));             // Eckleiste
            l.Add(new(x + 0.15f, 11.4f, z + 0.15f, x + 0.65f, 13.5f, z + 0.65f, trim)); // Stab vor dem Leuchtring
        }
        foreach (float x in (float[])[3.9f, 11.5f])
        foreach (float z in (float[])[3.9f, 11.5f]) l.Add(new(x, 0.9f, z, x + 0.6f, 1.5f, z + 0.6f, brass)); // Ankerschrauben
        // Haken und Kabel auf der rechten Seite
        l.Add(new(11.1f, 9.4f, 7.5f, 13.4f, 10.1f, 8.5f, brass));
        l.Add(new(12.9f, 10.1f, 7.5f, 13.4f, 10.9f, 8.5f, brass));
        if (state != ShoreState.Free)
        {
            foreach (float side in (float[])[-1, 1]) l.Add(new(11.2f, 2.6f, 8 + side * 1 - 0.2f, 11.7f, 9.4f, 8 + side * 1 + 0.2f, trim)); // leere Halterung
            return l;
        }
        for (int k = 0; k < 2; k++) // zwei Schlingen, jede ein eckiger Ring
        {
            float x = 11.35f + k * 0.85f, half = 2.6f - k * 0.35f, top = 10.6f + k * 0.1f, low = 3 + k * 0.7f, t = 0.7f;
            l.Add(new(x, top - t, 8 - half + 0.5f, x + t, top, 8 + half - 0.5f, cable));
            l.Add(new(x, low, 8 - half + 0.5f, x + t, low + t, 8 + half - 0.5f, cable));
            foreach (int s in (int[])[-1, 1])
            {
                float z = 8 + s * (half - t / 2);
                l.Add(new(x, low + 1, z - t / 2, x + t, top - 1, z + t / 2, cable));
                l.Add(new(x + 0.05f, top - 1.35f, z - t / 2, x + t - 0.05f, top - 0.2f, z + t / 2, cable, RotX: s * 40, Ox: x, Oy: top - 0.8f, Oz: z - s * 0.2f));
                l.Add(new(x + 0.05f, low + 0.2f, z - t / 2, x + t - 0.05f, low + 1.35f, z + t / 2, cable, RotX: -s * 40, Ox: x, Oy: low + 0.8f, Oz: z - s * 0.2f));
            }
        }
        return l;
    }

    // ---------------- Kabel zum Boot ----------------

    /// <summary>Halbe Dicke des Ladekabels (Blöcke) und in so vielen Stücken biegt es sich über die Dachkante und hängt dann durch.</summary>
    private const float ShoreCableHalf = 0.5f / 16;
    private const int ShoreBendSteps = 3, ShoreCableSteps = 10;

    /// <summary>So weit läuft das Kabel oben auf der Säule waagerecht, bis es frei über die Dachkante fällt (Blöcke).</summary>
    private const double ShoreLip = 0.4;

    /// <summary>
    /// Steckdose des Boots auf der Seite <paramref name="side"/> (1 rechts, −1 links) in Pixeln; Boote ohne Akku haben keine.
    /// </summary>
    public static Vector3 ShoreSocket(BoatKind kind, int side) => kind == BoatKind.Hover ? new(side * 15.4f, 15, 23) : kind == BoatKind.Foil ? new(side * 10.6f, 15.2f, 30.6f) : new(side * 12.9f, 14.4f, 25.2f);

    /// <summary>Das Kabel von der Säule zum Boot. Es läuft erst über das Dach hinaus (<see cref="ShoreLip"/>), ist länger als der Weg und hängt darum durch, je näher das Boot liegt, desto mehr.</summary>
    public static void EmitShoreCable(MeshData m, Vec3d from, Vec3d to, BlockPos origin, Func<Vec3d, (float Sky, float Block)> light)
    {
        var ahead = new Vec3d(to.X - from.X, 0, to.Z - from.Z);
        double away = ahead.Length;
        var lip = away < 0.01 ? from : from + ahead * (System.Math.Min(ShoreLip, away) / away);
        double sag = 0.22 + 0.9 / (1 + (to - lip).Length);
        const double Bent = 0.1; // ab hier hängt es frei
        EmitWire(m, from, to, origin, light, Harbor.TileOf(ShorePower.TileCable), ShoreCableHalf, ShoreCableHalf, ShoreBendSteps + ShoreCableSteps, t =>
        {
            double at = t * (ShoreBendSteps + ShoreCableSteps), u = at / ShoreBendSteps;
            return u >= 1 ? Hang(Bent + (1 - Bent) * (at - ShoreBendSteps) / ShoreCableSteps)
                : from * ((1 - u) * (1 - u)) + lip * (2 * u * (1 - u)) + Hang(Bent) * (u * u);
        });

        Vec3d Hang(double k) => lip + (to - lip) * k - new Vec3d(0, 4 * sag * k * (1 - k), 0);
    }
}
