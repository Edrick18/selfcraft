using System.Numerics;

namespace Selfcraft.Core.Figures;

/// <summary>Malkasten für Fell, Federn und Horn: Farben mischen, Rauschen, Haarstriche.</summary>
public static class Coat
{
    /// <summary>Farbe aus einer Zahl wie 0x8A5A32.</summary>
    public static Vector3 Rgb(int hex) => new((hex >> 16 & 255) / 255f, (hex >> 8 & 255) / 255f, (hex & 255) / 255f);

    public static Vector3 Mix(Vector3 a, Vector3 b, float t) => Vector3.Lerp(a, b, System.Math.Clamp(t, 0, 1));

    /// <summary>Weicher Übergang von 0 bei <paramref name="from"/> nach 1 bei <paramref name="to"/>, auch absteigend.</summary>
    public static float Step(float from, float to, float v)
    {
        float t = System.Math.Clamp((v - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }

    /// <summary>Zufall 0 bis 1 zu drei ganzen Zahlen, immer derselbe.</summary>
    public static float Hash(int x, int y, int z)
    {
        uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791);
        h ^= h >> 13;
        h *= 0x5bd1e995;
        h ^= h >> 15;
        h *= 0x27d4eb2d;
        h ^= h >> 13;
        return (h & 0xFFFFFF) / (float)0x1000000;
    }

    private static int Cell(float v) => (int)MathF.Floor(v);

    /// <summary>Weiches Rauschen 0 bis 1; <paramref name="scale"/> Flecken je Block.</summary>
    public static float Noise(Vector3 p, float scale, int seed = 0)
    {
        p = p * scale + new Vector3(seed * 17.3f, seed * 5.7f, seed * 31.1f);
        int x = Cell(p.X), y = Cell(p.Y), z = Cell(p.Z);
        float fx = Ease(p.X - x), fy = Ease(p.Y - y), fz = Ease(p.Z - z);
        float Line(int dy, int dz) => Hash(x, y + dy, z + dz) * (1 - fx) + Hash(x + 1, y + dy, z + dz) * fx;
        return (Line(0, 0) * (1 - fy) + Line(1, 0) * fy) * (1 - fz) + (Line(0, 1) * (1 - fy) + Line(1, 1) * fy) * fz;
        static float Ease(float t) => t * t * (3 - 2 * t);
    }

    /// <summary>
    /// Fell für kantige Figuren: Bildpunkt für Bildpunkt leicht verschieden hell, dazu kurze Striche in Richtung <paramref name="flow"/> und
    /// große matte Flecken. <paramref name="strength"/> 0 (glatt) bis etwa 1,5 (zottig).
    /// </summary>
    public static Vector3 Pelt(Vector3 color, Vector3 p, Vector3 normal, Vector3 flow, float strength = 1)
    {
        var across = Vector3.Cross(normal, flow);
        across = across.LengthSquared() < 1e-6f ? Vector3.UnitX : Vector3.Normalize(across);
        int column = Cell(Vector3.Dot(p, across) * 32 + 0.37f);
        float along = Vector3.Dot(p, Vector3.Normalize(flow)) * 32;
        float dot = Hash(column, Cell(along), 5), stroke = Hash(column, Cell(along / 4 + Hash(column, 1, 2) * 4), 7), patch = Noise(p, 6, 3);
        return color * (1 + strength * ((dot - 0.5f) * 0.16f + (stroke - 0.5f) * 0.2f + (patch - 0.5f) * 0.16f));
    }

    /// <summary>
    /// Helle Haarsträhnen in Richtung <paramref name="flow"/>, für sehr dunkles Fell, auf dem das Rauschen von <see cref="Pelt"/> nicht zu sehen
    /// ist. <paramref name="share"/>: Anteil der Striche, die hell werden.
    /// </summary>
    public static Vector3 Strands(Vector3 color, Vector3 light, Vector3 p, Vector3 normal, Vector3 flow, float share = 0.3f)
    {
        var across = Vector3.Cross(normal, flow);
        across = across.LengthSquared() < 1e-6f ? Vector3.UnitX : Vector3.Normalize(across);
        int column = Cell(Vector3.Dot(p, across) * 32 + 0.37f);
        float along = Vector3.Dot(p, Vector3.Normalize(flow)) * 32;
        float stroke = Hash(column, Cell(along / 3 + Hash(column, 3, 4) * 3), 11);
        return stroke > 1 - share ? Mix(color, light, 0.3f + 0.7f * (stroke - (1 - share)) / share) : color;
    }

    /// <summary>Feine Körnung ohne Richtung: Haut, Horn, Hufe.</summary>
    public static Vector3 Grain(Vector3 color, Vector3 p, float strength = 0.12f) =>
        color * (1 + strength * (Hash(Cell(p.X * 40), Cell(p.Y * 40), Cell(p.Z * 40)) - 0.5f) * 2);
}
