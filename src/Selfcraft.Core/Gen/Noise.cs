namespace Selfcraft.Core.Gen;

/// <summary>Schnelle, deterministische Zufallswerte aus Koordinaten.</summary>
public static class Hashing
{
    public static ulong Mix(ulong z)
    {
        z += 0x9E3779B97F4A7C15UL;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    public static ulong Hash(long seed, int x, int y, int z)
    {
        ulong h = Mix((ulong)seed);
        h = Mix(h ^ (uint)x);
        h = Mix(h ^ ((ulong)(uint)y << 21));
        h = Mix(h ^ ((ulong)(uint)z << 42));
        return h;
    }

    /// <summary>Wert zwischen 0 (einschließlich) und 1 (ausschließlich).</summary>
    public static double Unit(long seed, int x, int y, int z) => (Hash(seed, x, y, z) >> 11) * (1.0 / (1UL << 53));
}

/// <summary>Verbessertes Perlin-Rauschen nach Ken Perlin (2002), mit Startzahl. Werte etwa zwischen -1 und 1.</summary>
public sealed class PerlinNoise
{
    private readonly int[] _p = new int[512];

    public PerlinNoise(long seed)
    {
        var perm = new int[256];
        for (int i = 0; i < 256; i++) perm[i] = i;
        ulong state = Hashing.Mix((ulong)seed);
        for (int i = 255; i > 0; i--)
        {
            state = Hashing.Mix(state);
            int j = (int)(state % (ulong)(i + 1));
            (perm[i], perm[j]) = (perm[j], perm[i]);
        }
        for (int i = 0; i < 512; i++) _p[i] = perm[i & 255];
    }

    public double Noise(double x, double y, double z)
    {
        double fx = System.Math.Floor(x), fy = System.Math.Floor(y), fz = System.Math.Floor(z);
        int xi = (int)((long)fx & 255), yi = (int)((long)fy & 255), zi = (int)((long)fz & 255);
        x -= fx; y -= fy; z -= fz;
        double u = Fade(x), v = Fade(y), w = Fade(z);
        var p = _p;
        int a = p[xi] + yi, aa = p[a] + zi, ab = p[a + 1] + zi;
        int b = p[xi + 1] + yi, ba = p[b] + zi, bb = p[b + 1] + zi;

        return Lerp(w,
            Lerp(v,
                Lerp(u, Grad(p[aa], x, y, z), Grad(p[ba], x - 1, y, z)),
                Lerp(u, Grad(p[ab], x, y - 1, z), Grad(p[bb], x - 1, y - 1, z))),
            Lerp(v,
                Lerp(u, Grad(p[aa + 1], x, y, z - 1), Grad(p[ba + 1], x - 1, y, z - 1)),
                Lerp(u, Grad(p[ab + 1], x, y - 1, z - 1), Grad(p[bb + 1], x - 1, y - 1, z - 1))));
    }

    public double Noise(double x, double z) => Noise(x, 0.5, z);

    /// <summary>Mehrere Lagen übereinander (fraktales Rauschen), normiert auf etwa -1 bis 1.</summary>
    public double Fbm(double x, double z, int octaves, double persistence = 0.5)
    {
        double sum = 0, amp = 1, freq = 1, norm = 0;
        for (int i = 0; i < octaves; i++)
        {
            sum += Noise(x * freq + i * 31.7, z * freq - i * 17.3) * amp;
            norm += amp;
            amp *= persistence;
            freq *= 2;
        }
        return sum / norm;
    }

    private static double Fade(double t) => t * t * t * (t * (t * 6 - 15) + 10);

    private static double Lerp(double t, double a, double b) => a + t * (b - a);

    private static double Grad(int hash, double x, double y, double z)
    {
        int h = hash & 15;
        double u = h < 8 ? x : y;
        double v = h < 4 ? y : (h == 12 || h == 14 ? x : z);
        return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
    }
}
