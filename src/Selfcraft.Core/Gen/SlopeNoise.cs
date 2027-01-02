namespace Selfcraft.Core.Gen;

/// <summary>
/// Flaches Gradientenrauschen mit seiner Steigung. Aus Wert und Steigung lässt sich abschätzen, wie viele Blöcke eine Höhenlinie des
/// Rauschens entfernt ist: so werden Felswände und Schluchten überall gleich steil und breit, egal wie flach das Rauschen dort gerade
/// verläuft (mit dem Wert allein liefen sie stellenweise zu weiten Rampen aus). Zweidimensional und dadurch halb so teuer wie
/// <see cref="PerlinNoise"/>. Werte etwa zwischen −1 und 1.
/// </summary>
public sealed class SlopeNoise
{
    private const int Directions = 32; // so viele Richtungen, damit keine Himmelsrichtung bevorzugt aussieht
    private const double Scale = 1.45;

    private static readonly double[] DirX = [.. Enumerable.Range(0, Directions).Select(i => System.Math.Cos((i + 0.5) * System.Math.Tau / Directions))];
    private static readonly double[] DirZ = [.. Enumerable.Range(0, Directions).Select(i => System.Math.Sin((i + 0.5) * System.Math.Tau / Directions))];

    private readonly byte[] _p = new byte[512];

    public SlopeNoise(long seed)
    {
        for (int i = 0; i < 256; i++) _p[i] = (byte)i;
        ulong state = Hashing.Mix((ulong)seed);
        for (int i = 255; i > 0; i--)
        {
            state = Hashing.Mix(state);
            int j = (int)(state % (ulong)(i + 1));
            (_p[i], _p[j]) = (_p[j], _p[i]);
        }
        for (int i = 0; i < 256; i++) _p[i + 256] = _p[i];
    }

    /// <summary>
    /// Wert an der Weltstelle (x, z) bei Wellenlänge <paramref name="size"/> in Blöcken. <paramref name="salt"/> (0 bis 255) wählt eine
    /// von 256 unabhängigen Lagen.
    /// </summary>
    public double At(double x, double z, double size, int salt)
    {
        // dieselben Schritte wie unten ohne die Ableitungen: Die Höhe einer Säule fragt gut zwei Dutzend Mal danach
        double inv = 1 / size;
        x *= inv;
        z *= inv;
        double fx = System.Math.Floor(x), fz = System.Math.Floor(z);
        int xi = (int)(long)fx & 255, zi = (int)(long)fz & 255;
        x -= fx;
        z -= fz;
        var p = _p;
        int a = p[p[xi] + salt], b = p[p[(xi + 1) & 255] + salt];
        int g00 = p[a + zi] & (Directions - 1), g01 = p[a + ((zi + 1) & 255)] & (Directions - 1);
        int g10 = p[b + zi] & (Directions - 1), g11 = p[b + ((zi + 1) & 255)] & (Directions - 1);
        double v00 = DirX[g00] * x + DirZ[g00] * z, v10 = DirX[g10] * (x - 1) + DirZ[g10] * z;
        double v01 = DirX[g01] * x + DirZ[g01] * (z - 1), v11 = DirX[g11] * (x - 1) + DirZ[g11] * (z - 1);
        double u = x * x * x * (x * (x * 6 - 15) + 10), w = z * z * z * (z * (z * 6 - 15) + 10);
        double top = v00 + (v10 - v00) * u, bottom = v01 + (v11 - v01) * u;
        return (top + (bottom - top) * w) * Scale;
    }

    /// <summary>Wie oben, dazu die Änderung des Werts je Block nach x und z.</summary>
    public double At(double x, double z, double size, int salt, out double slopeX, out double slopeZ)
    {
        double inv = 1 / size;
        x *= inv;
        z *= inv;
        double fx = System.Math.Floor(x), fz = System.Math.Floor(z);
        int xi = (int)(long)fx & 255, zi = (int)(long)fz & 255;
        x -= fx;
        z -= fz;
        var p = _p;
        int a = p[p[xi] + salt], b = p[p[(xi + 1) & 255] + salt];
        int g00 = p[a + zi] & (Directions - 1), g01 = p[a + ((zi + 1) & 255)] & (Directions - 1);
        int g10 = p[b + zi] & (Directions - 1), g11 = p[b + ((zi + 1) & 255)] & (Directions - 1);
        double v00 = DirX[g00] * x + DirZ[g00] * z, v10 = DirX[g10] * (x - 1) + DirZ[g10] * z;
        double v01 = DirX[g01] * x + DirZ[g01] * (z - 1), v11 = DirX[g11] * (x - 1) + DirZ[g11] * (z - 1);
        double u = x * x * x * (x * (x * 6 - 15) + 10), w = z * z * z * (z * (z * 6 - 15) + 10);
        double du = 30 * x * x * (x * (x - 2) + 1), dw = 30 * z * z * (z * (z - 2) + 1);
        double top = v00 + (v10 - v00) * u, bottom = v01 + (v11 - v01) * u;
        double k = Scale * inv;
        double gx0 = DirX[g00] + (DirX[g10] - DirX[g00]) * u, gx1 = DirX[g01] + (DirX[g11] - DirX[g01]) * u;
        double gz0 = DirZ[g00] + (DirZ[g10] - DirZ[g00]) * u, gz1 = DirZ[g01] + (DirZ[g11] - DirZ[g01]) * u;
        slopeX = (gx0 + (gx1 - gx0) * w + ((v10 - v00) + ((v11 - v01) - (v10 - v00)) * w) * du) * k;
        slopeZ = (gz0 + (gz1 - gz0) * w + (bottom - top) * dw) * k;
        return (top + (bottom - top) * w) * Scale;
    }
}
