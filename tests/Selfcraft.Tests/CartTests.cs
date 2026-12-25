using System.Numerics;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Karren: seine Form und wie die Räder rollen.</summary>
public static class CartTests
{
    private static MeshData Mesh(params (IReadOnlyList<ModelBox> Boxes, Vector3 At)[] parts)
    {
        var m = new MeshData();
        foreach (var (boxes, at) in parts) Models.Emit(m, boxes, at.X, at.Y, at.Z, 1, 0);
        return m;
    }

    private static readonly Vector3 LeftWheel = new(-(float)Draft.CartTrack, Models.CartWheelRadius, Models.CartAxleBack), RightWheel = LeftWheel with { X = -LeftWheel.X };

    /// <summary>Wie oft eine Gerade durch das Netz geht, und wo: Wege ab <paramref name="from"/> in Vielfachen von <paramref name="along"/>.</summary>
    private static List<float> Hits(MeshData m, Vector3 from, Vector3 along)
    {
        var hits = new List<float>();
        Vector3 P(int i) => new(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]);
        for (int i = 0; i < m.Indices.Count; i += 3)
        {
            Vector3 a = P(m.Indices[i]), e1 = P(m.Indices[i + 1]) - a, e2 = P(m.Indices[i + 2]) - a, h = Vector3.Cross(along, e2);
            float det = Vector3.Dot(e1, h);
            if (MathF.Abs(det) < 1e-9f) continue;
            var s = (from - a) / det;
            float u = Vector3.Dot(s, h);
            var q = Vector3.Cross(s, e1);
            float v = Vector3.Dot(along, q);
            if (u >= 0 && v >= 0 && u + v <= 1) hits.Add(Vector3.Dot(e2, q));
        }
        return hits;
    }

    /// <summary>Ein Umfang Weg ist eine Umdrehung, rückwärts andersherum; in der Kurve rollt das äußere Rad weiter, beim Drehen beide gegeneinander.</summary>
    [Test]
    public static void WheelsRollOffTheWayTheyGo()
    {
        const double r = Models.CartWheelRadius, back = Models.CartAxleBack;
        foreach (double yaw in new[] { 0, 0.7, 2.9, -1.6 })
        {
            Vec3d at = new(100.3, 64, -40.8), way = Draft.Ahead(yaw) * (2 * Math.PI * r), right = new(Math.Cos(yaw), 0, -Math.Sin(yaw));
            foreach (int side in new[] { -1, 1 })
            {
                double Roll(Vec3d to, double yawTo) => Draft.WheelRoll(at, yaw, to, yawTo, side, r, back);
                Assert.True(Math.Abs(Roll(at + way, yaw) - 2 * Math.PI) < 1e-6, $"vorwärts eine Umdrehung: {Roll(at + way, yaw)}");
                Assert.True(Math.Abs(Roll(at - way, yaw) + 2 * Math.PI) < 1e-6, $"rückwärts eine zurück: {Roll(at - way, yaw)}");
                Assert.True(Math.Abs(Roll(at + right, yaw)) < 1e-6, "quer geschoben rollt nichts");
                // auf der Stelle nach links (der Winkel wächst): das rechte Rad vor, das linke zurück, je Bogen mal Spur
                Assert.True(Math.Abs(Roll(at, yaw + 0.1) - side * 0.1 * Draft.CartTrack / r) < 1e-3, $"auf der Stelle gedreht, Seite {side}: {Roll(at, yaw + 0.1)}");
                Assert.True(Math.Abs(Roll(at, yaw + 2 * Math.PI)) < 1e-6, "eine volle Drehung im Winkel ist keine Bewegung");
            }
        }

        // ein Viertelkreis nach links um 3 Blöcke, in kleinen Schritten: Jedes Rad läuft seinen eigenen Kreis ab
        double left = 0, rightRoll = 0;
        Vec3d On(double yaw) => new(3 * Math.Cos(yaw), 0, -3 * Math.Sin(yaw));
        for (int i = 0; i < 90; i++)
        {
            double a = i * Math.PI / 180, b = (i + 1) * Math.PI / 180;
            left += Draft.WheelRoll(On(a), a, On(b), b, -1, r, back);
            rightRoll += Draft.WheelRoll(On(a), a, On(b), b, 1, r, back);
        }
        Assert.True(Math.Abs(left * r - (3 - Draft.CartTrack) * Math.PI / 2) < 0.02, $"innen {left * r:0.00} Blöcke");
        Assert.True(Math.Abs(rightRoll * r - (3 + Draft.CartTrack) * Math.PI / 2) < 0.02, $"außen {rightRoll * r:0.00} Blöcke");
    }

    /// <summary>Das Rad ist rund und voll, steht auf dem Boden und eiert nicht; seine Bretter sieht man von beiden Seiten.</summary>
    [Test]
    public static void WheelsAreRoundDiscsOfThreeBoards()
    {
        var wheel = Mesh((Models.CartWheel, Vector3.Zero));
        const float r = Models.CartWheelRadius;
        for (int k = 0; k < 64; k++)
        {
            float a = (k + 0.37f) * MathF.Tau / 64;
            var out1 = new Vector3(0, MathF.Cos(a), MathF.Sin(a));
            float reach = Enumerable.Range(0, wheel.VertexCount).Max(i => Vector3.Dot(out1, new Vector3(wheel.Positions[i * 3], wheel.Positions[i * 3 + 1], wheel.Positions[i * 3 + 2])));
            Assert.True(Math.Abs(reach - r) < r * 0.03f, $"Halbmesser bei {k * 360 / 64}°: {reach * 16:0.00} statt {r * 16:0.00} Bildpunkte");
            for (float at = 0.05f; at < 0.95f; at += 0.09f)
                Assert.True(Hits(wheel, out1 * (at * r) - Vector3.UnitX, Vector3.UnitX).Count >= 2, $"im Rad ist bei {k * 360 / 64}° und {at:0.00} kein Loch");
        }
        // drei Bretter mit Fugen dazwischen: jede Stufe des Rands gehört zu einem davon
        var boards = Models.CartWheel.Where(b => b.Grain == 1).ToList();
        int strips = 1 + boards.OrderBy(b => b.Z0).Zip(boards.OrderBy(b => b.Z0).Skip(1), (a, b) => b.Z0 - a.Z1).Count(gap => gap > 0.08f);
        Assert.True(strips == 3, $"drei Bretter, nicht {strips}");
    }

    /// <summary>
    /// Der Karren ist so groß wie der alte, steht mit den Rädern auf dem Boden, sein Kasten ist dicht, und die Zugwaage hängt vorn an der
    /// Deichsel. Was der Shader an Gras wegschneidet, passt zum Kasten.
    /// </summary>
    [Test]
    public static void CartKeepsItsSizeAndItsFloorIsClosed()
    {
        var body = Mesh((Models.CartBody, Vector3.Zero));
        var all = Mesh((Models.CartBody, Vector3.Zero), (Models.CartWheel, LeftWheel), (Models.CartWheel, RightWheel));
        float Most(int axis, float sign) => Enumerable.Range(0, all.VertexCount).Max(i => all.Positions[i * 3 + axis] * sign);
        Assert.True(Most(0, 1) < 0.57f && Most(0, -1) < 0.57f, $"nicht breiter als bisher (0,55): {Most(0, 1):0.00}");
        Assert.True(Math.Abs(Most(1, -1)) < 0.012f, $"er steht auf dem Boden: {-Most(1, -1):0.000}");
        Assert.True(Most(1, 1) is > 0.7f and < 0.8f, $"Oberkante {Most(1, 1):0.00}");
        Assert.True(Most(2, 1) < 0.56f && Math.Abs(Most(2, -1) - 1.2f) < 0.03f, $"hinten {Most(2, 1):0.00}, die Deichsel reicht 1,2 nach vorn: {Most(2, -1):0.00}");
        Assert.True(Math.Abs(Models.CartPoleUp - 0.4f) < 0.01f && Math.Abs(Models.CartPoleAhead - 1.17f) < 0.01f, "die Zugwaage sitzt am Ende der Deichsel");

        // eng genug, um auch in die Fugen zwischen den Brettern zu treffen
        for (float x = -Models.CartHalfWidth + 0.03f; x < Models.CartHalfWidth - 0.02f; x += 0.0041f)
        for (float z = -Models.CartHalfLength + 0.05f; z < Models.CartHalfLength - 0.04f; z += 0.093f)
        {
            var hits = Hits(body, new Vector3(x, 2, z), -Vector3.UnitY);
            Assert.True(hits.Any(h => 2 - h > Models.CartFloorUnder), $"im Boden ist bei {x * 16:0.0} {z * 16:0.0} ein Loch");
        }
        foreach (float y in new[] { 0.42f, 0.5f, 0.555f, 0.6f, 0.66f })
            for (float t = -0.9f; t < 0.95f; t += 0.13f)
            {
                Assert.True(Hits(body, new Vector3(0, y, t * 0.45f), new Vector3(1, 0, 0)).Any(h => h is > 0 and < 0.45f), $"Seitenwand dicht bei Höhe {y} und {t}");
                Assert.True(Hits(body, new Vector3(t * 0.35f, y, 0), new Vector3(0, 0, -1)).Any(h => h is > 0 and < 0.55f), $"Stirnwand dicht bei Höhe {y} und {t}");
            }
        // innen ist er leer: Zwischen Boden und Rand steht in der Mitte nichts
        Assert.True(Hits(body, new Vector3(0, 1.5f, 0.1f), -Vector3.UnitY).Where(h => h > 0).Min() > 1.5f - 0.42f, "der Kasten ist offen und innen leer");
    }

    [Test]
    public static void CartAndPlowDoNotFlicker()
    {
        foreach (var (name, parts) in new (string, (IReadOnlyList<ModelBox>, Vector3)[])[]
                 {
                     ("Karren", [(Models.CartBody, Vector3.Zero), (Models.CartWheel, LeftWheel), (Models.CartWheel, RightWheel), (Models.CartBar, new Vector3(0, Models.CartPoleUp, -Models.CartPoleAhead))]),
                     ("Pflug", [(Models.PlowParts, Vector3.Zero)]),
                 })
        {
            var labels = parts.SelectMany((p, k) => p.Item1.SelectMany((_, b) => Enumerable.Repeat($"Teil {k} #{b}", 6))).ToList();
            var pairs = FlickerTests.Pairs(Mesh(parts), labels).ToList();
            Assert.True(pairs.Count == 0, $"{name}: {pairs.Count} Paare, {string.Join("; ", pairs.Take(4))}");
        }
    }
}
