using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

// Am Reittier (Content/Animals/Holders.cs): die beiden Halter vorn an den Schultern und die Bettrolle hinten. Was im Halter steckt, zeigt das Spiel als seinen
// gewöhnlichen Körper; hier entstehen Brustgurt, Köcherschlaufen und Haken.
public static partial class AnimalFigures
{
    /// <summary>Was auf einer Seite hängt: nichts, etwas mit Stiel oder ein Topf.</summary>
    public enum HolderLoad : byte { None, Tool, Pot }

    private static readonly ConcurrentDictionary<(EntityKind Kind, byte Variant, HolderLoad Right, HolderLoad Left), Figure> HolderFigures = new();
    private static readonly ConcurrentDictionary<(EntityKind Kind, byte Variant, ushort Bed), Figure> BedrollFigures = new();
    private static readonly ConcurrentDictionary<(EntityKind Kind, byte Variant), (Vector3 At, float Out)> HolderSpots = new();

    /// <summary>Wo vorn am Rumpf der Gurt mit den Haltern liegt, vor den Knien des Reiters (Bauplan der Figur).</summary>
    private const float HolderZ = Mounts.SaddleZ - 0.27f;

    /// <summary>So weit neigt sich ein Stiel im Halter mit dem oberen Ende nach vorn (Bogenmaß).</summary>
    public const float HolderLean = 0.42f;

    /// <summary>Mitte des rechten Halters in Blöcken vom Boden zwischen den Füßen aus (links gespiegelt); <c>Out</c>: Außenseite des Rumpfs dort.</summary>
    public static (Vector3 At, float Out) HolderSpot(EntityKind kind, byte variant) => HolderSpots.GetOrAdd((kind, variant), k =>
    {
        var (deer, _, _) = OnDeer(k.Kind, k.Variant);
        float top = (float)(Mounts.Back(k.Kind, k.Variant, HolderZ).Top / deer.Scale);
        float side = Flank(Girth(deer, HolderZ, 0.06f), top - 0.2f);
        return (new Vector3(side + 0.05f, top - 0.2f, HolderZ) * deer.Scale, side * deer.Scale);
    });

    public static Figure HolderFor(EntityKind kind, byte variant, HolderLoad right, HolderLoad left) => HolderFigures.GetOrAdd((kind, variant, right, left), k =>
    {
        var (deer, b, _) = OnDeer(k.Kind, k.Variant);
        float top = (float)(Mounts.Back(k.Kind, k.Variant, HolderZ).Top / deer.Scale);
        var hull = Girth(deer, HolderZ, 0.06f);
        var (leather, dark, iron) = (Cloth(0x9A6235, 0.16f), Cloth(0x50321C, 0.14f), Cloth(0xB9A36A, 0.1f));
        Drape(b, hull, HolderZ, 0.03f, -1, 0.012f, 0.012f, dark);           // Gurt um die Brust
        Drape(b, hull, HolderZ, 0.05f, top - 0.1f, 0.02f, 0.014f, leather); // Polster auf dem Widerrist
        foreach (var (s, load) in ((int, HolderLoad)[])[(1, k.Right), (-1, k.Left)])
        {
            float x = Flank(hull, top - 0.2f);
            if (load == HolderLoad.Tool)
            {
                // eine Lederplatte mit zwei Schlaufen, geneigt wie der Stiel
                var along = new Vector3(0, MathF.Cos(HolderLean), -MathF.Sin(HolderLean));
                var across = new Vector3(0, MathF.Sin(HolderLean), MathF.Cos(HolderLean));
                var mid = new Vector3(0, top - 0.2f, HolderZ);
                b.Cuboid(Joint.Body, mid + Vector3.UnitX * (s * (x + 0.02f)), Vector3.UnitX * 0.007f, along * 0.15f, across * 0.045f, leather);
                foreach (float y in (float[])[-0.1f, 0.09f])
                {
                    var at = mid + along * y;
                    b.Cuboid(Joint.Body, at + Vector3.UnitX * (s * (x + 0.084f)), Vector3.UnitX * 0.006f, along * 0.018f, across * 0.042f, dark);
                    foreach (int q in (int[])[-1, 1])
                        b.Cuboid(Joint.Body, at + across * (q * 0.042f) + Vector3.UnitX * (s * (x + 0.055f)), Vector3.UnitX * 0.034f, along * 0.0175f, across * 0.006f, dark);
                    b.Cuboid(Joint.Body, at + Vector3.UnitX * (s * (x + 0.092f)), Vector3.UnitX * 0.005f, along * 0.011f, across * 0.012f, iron); // Schnalle
                }
            }
            else if (load == HolderLoad.Pot)
            {
                // ein Haken am Gurt, darunter das Netz aus Riemen, das den Topf hält
                b.Box(Joint.Body, new(s * (x + 0.03f), top - 0.085f, HolderZ), new(0.05f, 0.05f, 0.06f), leather);
                b.Box(Joint.Body, new(s * (x + 0.075f), top - 0.1f, HolderZ), new(0.09f, 0.014f, 0.018f), iron);
                b.Box(Joint.Body, new(s * (x + 0.113f), top - 0.08f, HolderZ), new(0.014f, 0.04f, 0.018f), iron);
                foreach (int q in (int[])[-1, 1])
                    b.Box(Joint.Body, new(s * (x + 0.095f), top - 0.155f, HolderZ + q * 0.045f), new(0.012f, 0.13f, 0.012f), dark, pitch: q * 0.55f);
            }
        }
        return b.Build(deer.Gait, deer.Scale);
    });

    /// <summary>Diese Bettrolle quer hinter dem Sattel, mit zwei Riemen festgeschnallt; die Farben kommen vom Schlafsack.</summary>
    public static Figure BedrollFor(EntityKind kind, byte variant, ushort bed) => BedrollFigures.GetOrAdd((kind, variant, bed), k =>
    {
        const float Z = Mounts.SaddleZ + 0.33f;
        var (deer, b, _) = OnDeer(k.Kind, k.Variant);
        float top = (float)(Mounts.Back(k.Kind, k.Variant, Z).Top / deer.Scale);
        // die zwei größten Farben des Schlafsacks: außen seine Hülle, innen (an den Stirnseiten) sein Futter
        var tiles = (Meshing.Models.Block(k.Bed) ?? []).GroupBy(p => p.Tile)
            .OrderByDescending(g => g.Sum(p => System.Math.Abs((p.X1 - p.X0) * (p.Z1 - p.Z0)))).Select(g => g.Key).ToList();
        var cover = tiles.Count > 0 ? Sheet(tiles[0]) : Cloth(0x8A6B45, 0.16f);
        var lining = tiles.Count > 1 ? Sheet(tiles[1]) : Cloth(0xCDBB95, 0.14f);
        var (dark, iron) = (Cloth(0x50321C, 0.14f), Cloth(0xB9A36A, 0.1f));
        const float R = 0.088f, Half = 0.27f;
        var mid = new Vector3(0, top + R * 0.86f, Z);
        void Roll(Vector3 at, float radius, float half, Paint paint, float turn = 0)
        {
            // ein Achteck aus zwei gekreuzten Paaren, jedes eine Spur schmaler: so liegen keine Stirnflächen übereinander
            float flat = radius * 0.4142f;
            for (int i = 0; i < 4; i++)
            {
                float a = turn + i * MathF.PI / 4;
                Vector3 u = new(0, MathF.Cos(a), MathF.Sin(a)), v = new(0, -MathF.Sin(a), MathF.Cos(a));
                b.Cuboid(Joint.Body, at, Vector3.UnitX * (half - i * 0.0025f), u * radius, v * flat, paint);
            }
        }
        Roll(mid, R, Half, cover);
        Roll(mid + new Vector3(0, 0.004f, 0), R * 0.7f, Half + 0.007f, lining, 0.2f);  // die Lagen an der Stirnseite
        Roll(mid + new Vector3(0, 0.008f, 0.004f), R * 0.42f, Half + 0.013f, cover, 0.4f);
        Roll(mid + new Vector3(0, 0.01f, 0.004f), R * 0.17f, Half + 0.018f, lining, 0.1f);
        b.Box(Joint.Body, mid + new Vector3(0, -0.02f, R * 0.93f), new(2 * Half - 0.03f, 0.1f, 0.018f), cover, pitch: -0.35f); // das lose Ende der Decke
        foreach (int s in (int[])[-1, 1])
        {
            Roll(mid + new Vector3(s * 0.15f, 0, 0), R + 0.007f, 0.016f, dark);
            b.Box(Joint.Body, mid + new Vector3(s * 0.15f, R + 0.008f, -0.02f), new(0.026f, 0.012f, 0.03f), iron);
        }
        Drape(b, Girth(deer, Z, 0.05f), Z, 0.016f, top - 0.2f, 0.01f, 0.01f, dark);    // Riemen über die Kruppe
        return b.Build(deer.Gait, deer.Scale);
    });
}
