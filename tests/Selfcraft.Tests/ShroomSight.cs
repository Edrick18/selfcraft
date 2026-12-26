using System.Numerics;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Wie ein Pilz aus fünf Blöcken aussieht: Jede Gruppe wird klein gezeichnet, so grob, wie sie dort im Bild steht. Verglichen werden die Farben (wie viel von welcher) und der Umriss,
/// über alle Gruppen und aus vier Richtungen gemittelt.
/// </summary>
internal sealed class ShroomSight
{
    /// <summary>Bildpunkte je Block: bei 1080 Zeilen und 70° sind es aus fünf Blöcken rund 150, hier genügt ein Viertel davon.</summary>
    public const int PerBlock = 38, W = 64, H = 56;
    private const int Bins = 12;

    private readonly double[] _colors = new double[Bins * Bins * Bins], _shape = new double[W * H];
    public double Share { get; private set; }

    public ShroomSight(Mushroom kind)
    {
        int looks = 0;
        for (int variant = 0; variant < Models.MushroomPatches; variant++)
        for (int turn = 0; turn < (kind.OnTrunk ? 2 : 4); turn++, looks++)
        {
            var (color, seen) = Draw(kind, variant, kind.OnTrunk ? turn * 50 - 25 : turn * 90 + 20);
            int all = seen.Count(s => s);
            for (int i = 0; i < seen.Length; i++)
            {
                if (!seen[i]) continue;
                _shape[i]++;
                Spread(Lab(color[i]), 1.0 / all);
            }
        }
        for (int i = 0; i < _shape.Length; i++) _shape[i] /= looks;
        for (int i = 0; i < _colors.Length; i++) _colors[i] /= looks;
        Share = _shape.Sum() / (PerBlock * PerBlock);
    }

    /// <summary>0 = gleich, 1 = kein Bildpunkt gemeinsam.</summary>
    public static (double Color, double Shape) Apart(ShroomSight a, ShroomSight b)
    {
        double same = 0, both = 0, any = 0;
        for (int i = 0; i < a._colors.Length; i++) same += Math.Min(a._colors[i], b._colors[i]);
        for (int i = 0; i < a._shape.Length; i++) (both, any) = (both + Math.Min(a._shape[i], b._shape[i]), any + Math.Max(a._shape[i], b._shape[i]));
        return (1 - same, 1 - both / any);
    }

    /// <summary>Verteilt einen Bildpunkt weich auf die Farbfächer: Helligkeit in Schritten von 12, die beiden Farbachsen von 11.</summary>
    private void Spread((double L, double A, double B) c, double weight)
    {
        double l = c.L / 12, a = c.A / 11 + Bins / 2.0 - 2, b = c.B / 11 + Bins / 2.0 - 2;
        for (int i = 0; i < 8; i++)
        {
            int x = (int)Math.Floor(l) + (i & 1), y = (int)Math.Floor(a) + (i >> 1 & 1), z = (int)Math.Floor(b) + (i >> 2);
            double part = (1 - Math.Abs(l - x)) * (1 - Math.Abs(a - y)) * (1 - Math.Abs(b - z));
            _colors[Math.Clamp(x, 0, Bins - 1) * Bins * Bins + Math.Clamp(y, 0, Bins - 1) * Bins + Math.Clamp(z, 0, Bins - 1)] += part * weight;
        }
    }

    private static (double L, double A, double B) Lab(Vector3 c)
    {
        static double Line(double v) => v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        static double F(double t) => t > 0.008856 ? Math.Cbrt(t) : 7.787 * t + 16.0 / 116;
        double r = Line(c.X), g = Line(c.Y), b = Line(c.Z);
        double x = F((0.4124 * r + 0.3576 * g + 0.1805 * b) / 0.9505), y = F(0.2126 * r + 0.7152 * g + 0.0722 * b), z = F((0.0193 * r + 0.1192 * g + 0.9505 * b) / 1.089);
        return (116 * y - 16, 500 * (x - y), 200 * (y - z));
    }

    /// <summary>Zeichnet eine Gruppe aus fünf Blöcken, von schräg oben wie aus Augenhöhe.</summary>
    public static (Vector3[] Color, bool[] Seen) Draw(Mushroom kind, int variant, float turn)
    {
        const int fine = 3, w = W * fine, h = H * fine;
        var mesh = new MeshData();
        int side = Enumerable.Range(0, 4).First(f => Facings.Dir(f) == (0, -1));
        Models.EmitMushroom(mesh, (ushort)(kind.Id + (kind.OnTrunk ? side : 0)), variant, -0.5f, 0, -0.5f, (_, _, _, _, _, _) => (1, 0));
        float yaw = turn * MathF.PI / 180, pitch = 0.3f;
        var eye = new Vector3(0, kind.OnTrunk ? 0.5f : 0.3f, kind.OnTrunk ? -0.3f : 0) + new Vector3(MathF.Sin(yaw) * MathF.Cos(pitch), MathF.Sin(pitch), MathF.Cos(yaw) * MathF.Cos(pitch)) * 5;
        var ahead = Vector3.Normalize(new Vector3(0, kind.OnTrunk ? 0.5f : 0.3f, kind.OnTrunk ? -0.3f : 0) - eye);
        var right = Vector3.Normalize(Vector3.Cross(ahead, Vector3.UnitY));
        var up = Vector3.Cross(right, ahead);
        var sun = Vector3.Normalize(new Vector3(0.45f, 0.8f, 0.5f));
        var depth = new float[w * h];
        Array.Fill(depth, float.MaxValue);
        var paint = new Vector3[w * h];
        for (int i = 0; i < mesh.Indices.Count; i += 3)
        {
            int a = mesh.Indices[i], b = mesh.Indices[i + 1], c = mesh.Indices[i + 2];
            Vector3 View(int v)
            {
                var p = new Vector3(mesh.Positions[v * 3], mesh.Positions[v * 3 + 1], mesh.Positions[v * 3 + 2]) - eye;
                float z = Vector3.Dot(p, ahead);
                return new(w / 2f + Vector3.Dot(p, right) / z * 5 * PerBlock * fine, h / 2f - Vector3.Dot(p, up) / z * 5 * PerBlock * fine, z);
            }
            var (pa, pb, pc) = (View(a), View(b), View(c));
            float area = (pb.X - pa.X) * (pc.Y - pa.Y) - (pc.X - pa.X) * (pb.Y - pa.Y);
            if (MathF.Abs(area) < 1e-4f) continue;
            var normal = new Vector3(mesh.Normals[a * 3], mesh.Normals[a * 3 + 1], mesh.Normals[a * 3 + 2]);
            float light = 0.62f + 0.48f * MathF.Max(0, Vector3.Dot(normal, sun));
            byte[] tile = Tile((int)mesh.Layers[a]);
            int size = (int)MathF.Sqrt(tile.Length / 4);
            for (int y = (int)MathF.Max(0, MathF.Min(pa.Y, MathF.Min(pb.Y, pc.Y))); y <= MathF.Min(h - 1, MathF.Max(pa.Y, MathF.Max(pb.Y, pc.Y))); y++)
            for (int x = (int)MathF.Max(0, MathF.Min(pa.X, MathF.Min(pb.X, pc.X))); x <= MathF.Min(w - 1, MathF.Max(pa.X, MathF.Max(pb.X, pc.X))); x++)
            {
                float wb = ((x + 0.5f - pa.X) * (pc.Y - pa.Y) - (pc.X - pa.X) * (y + 0.5f - pa.Y)) / area, wc = ((pb.X - pa.X) * (y + 0.5f - pa.Y) - (x + 0.5f - pa.X) * (pb.Y - pa.Y)) / area, wa = 1 - wb - wc;
                if (wa < 0 || wb < 0 || wc < 0) continue;
                float z = wa * pa.Z + wb * pb.Z + wc * pc.Z; // aus dieser Entfernung reicht das
                if (z >= depth[y * w + x]) continue;
                float u = wa * mesh.Uvs[a * 2] + wb * mesh.Uvs[b * 2] + wc * mesh.Uvs[c * 2], v = wa * mesh.Uvs[a * 2 + 1] + wb * mesh.Uvs[b * 2 + 1] + wc * mesh.Uvs[c * 2 + 1];
                int at = (Math.Clamp((int)((v - MathF.Floor(v)) * size), 0, size - 1) * size + Math.Clamp((int)((u - MathF.Floor(u)) * size), 0, size - 1)) * 4;
                depth[y * w + x] = z;
                paint[y * w + x] = new Vector3(tile[at], tile[at + 1], tile[at + 2]) / 255 * light;
            }
        }
        var color = new Vector3[W * H];
        var seen = new bool[W * H];
        for (int y = 0; y < H; y++)
        for (int x = 0; x < W; x++)
        {
            int n = 0;
            for (int j = 0; j < fine * fine; j++)
                if ((y * fine + j / fine) * w + x * fine + j % fine is var p && depth[p] < float.MaxValue) (n, color[y * W + x]) = (n + 1, color[y * W + x] + paint[p]);
            if (seen[y * W + x] = n * 2 > fine * fine) color[y * W + x] /= n;
        }
        return (color, seen);
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<int, byte[]> Tiles = new();
    private static byte[] Tile(int layer) => Tiles.GetOrAdd(layer, TextureAtlas.BuildTileRgba);
}
