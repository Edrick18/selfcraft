using System.Numerics;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Kein Eis im Boot: Platten und Splitter am Bug bleiben über ihre ganze Bewegung außerhalb der Bordwand.</summary>
public static class BowIceTests
{
    private static readonly BoatDef Steamer = Boats.Get(BoatKind.Steamer);

    /// <summary>So weit wandert der Umriss, wenn der Bug auf dem Eis steigt und das Boot sich neigt (Blöcke, längs und quer).</summary>
    private const float Nods = 0.1f, Leans = 0.03f;

    private static List<Vector3> Corners(IReadOnlyList<ModelBox> boxes)
    {
        var m = new MeshData();
        Models.Emit(m, boxes, 0, 0, 0, 1, 0);
        return [.. Enumerable.Range(0, m.VertexCount).Select(i => new Vector3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]))];
    }

    /// <summary>Wie weit steckt diese Stelle (Rahmen des Boots) im Rumpf, bei jeder Neigung? Unter null: draußen.</summary>
    private static float Inside(Vector3 p)
    {
        float worst = float.MinValue;
        foreach (float nod in (float[])[-Nods, 0, Nods]) worst = MathF.Max(worst, BowIce.Edge(Steamer, p.Z + nod) + Leans - MathF.Abs(p.X));
        return BowIce.Edge(Steamer, p.Z - Nods) + BowIce.Edge(Steamer, p.Z) + BowIce.Edge(Steamer, p.Z + Nods) == 0 ? -1 : worst;
    }

    /// <summary>Der gerechnete Umriss umfasst wirklich, was man vom Rumpf vor den Schaufelrädern sieht.</summary>
    [Test]
    public static void TheOutlineHoldsTheWholeForeship()
    {
        var fore = Corners(Models.Boat(BoatKind.Steamer).Boxes(BoatMover.Hull)).Where(p => p.Z < -1.65f && p.Y > 0.3f).ToList();
        Assert.True(fore.Count > 500, "das Vorschiff hat Bretter");
        var worst = fore.OrderByDescending(p => MathF.Abs(p.X) - BowIce.ClearOf(Steamer, p.Z)).First();
        Assert.True(MathF.Abs(worst.X) <= BowIce.ClearOf(Steamer, worst.Z), $"bei {worst} ist der Rumpf breiter als sein Umriss ({BowIce.ClearOf(Steamer, worst.Z):0.00})");
        for (float z = -3.2f; z < -1.65f; z += 0.1f)
            Assert.True(BowIce.Edge(Steamer, z) - fore.Where(p => MathF.Abs(p.Z - z) < 0.35f).Max(p => MathF.Abs(p.X)) < 0.25f, $"aber nicht viel schmaler, sonst stünden die Platten in der Luft ({z:0.0})");
    }

    /// <summary>
    /// Jede Ecke jeder Platte und die Strecken dazwischen, in jedem Bild: voraus und achteraus, langsam und schnell, geradeaus und in der Kurve, auf
    /// beiden Seiten, mit vielen und mit wenigen Bildern je Sekunde.
    /// </summary>
    [Test]
    public static void NoCornerOfASlabEverEntersTheHull()
    {
        var shapes = Enumerable.Range(0, Models.IceSlabs).Select(v => Corners(Models.IceSlab(v, false))).ToArray();
        int seen = 0;
        float widest = 0;
        for (int seed = 0; seed < 240; seed++)
        {
            var rng = new Random(seed);
            int side = seed % 2 == 0 ? 1 : -1, way = seed % 5 == 4 ? -1 : 1;
            float speed = way * ((float[])[0.3f, 1.5f, 3, 5, 8])[seed % 5 == 4 ? 1 : seed / 2 % 5], turn = ((float[])[0, 0.5f, -0.5f])[seed / 10 % 3], dt = seed % 3 == 0 ? 0.05f : 1 / 144f;
            var at = new Vector3(20 * (float)rng.NextDouble(), 3, -7);
            float yaw = (float)rng.NextDouble() * 7, high = 0;
            var slab = new BowSlab();
            slab.Rise(Steamer, at, yaw, side, way, rng);
            while (!slab.Done)
            {
                if (slab.Step(dt, Steamer, at, yaw) is { } p)
                {
                    seen++;
                    Vector3 right = new(MathF.Cos(yaw), 0, -MathF.Sin(yaw)), back = new(MathF.Sin(yaw), 0, MathF.Cos(yaw));
                    Vector3 InBoat(Vector3 v)
                    {
                        var off = p.At + p.X * v.X + p.Y * v.Y + p.Z * v.Z - at;
                        return new Vector3(Vector3.Dot(off, right), off.Y, Vector3.Dot(off, back));
                    }
                    var corners = shapes[slab.Variant];
                    for (int i = 0; i < corners.Count; i++)
                    {
                        Vector3 a = InBoat(corners[i]), b = InBoat(corners[i % 4 == 3 ? i - 3 : i + 1]);
                        high = MathF.Max(high, a.Y - (float)Steamer.Draft);
                        for (int k = 0; k < 4; k++)
                        {
                            var q = Vector3.Lerp(a, b, k / 4f);
                            float depth = Inside(q);
                            Assert.True(depth <= 0, $"Lauf {seed}: Platte {slab.Variant} steckt {depth:0.000} im Rumpf, bei {q}, Tempo {speed}, Drehung {turn}");
                            Assert.True(q.X * side > 0, $"Lauf {seed}: Platte {slab.Variant} ist auf die andere Seite geraten ({q})");
                        }
                        if (turn == 0 && MathF.Abs(a.Z) < Steamer.HalfLength) widest = MathF.Max(widest, MathF.Abs(a.X));
                    }
                }
                at += new Vector3(-MathF.Sin(yaw), 0, -MathF.Cos(yaw)) * speed * dt; // voraus ist −Z
                yaw += turn * dt;
            }
            if (MathF.Abs(speed) is > 1 and < 4) Assert.True(high > 0.35f, $"Lauf {seed}: sie stellt sich sichtbar auf ({high:0.00})");
        }
        Assert.True(seen > 10000 && widest < 3.2f, $"fährt es geradeaus, bleiben sie dicht am Boot ({widest:0.0} Blöcke neben der Mitte, {seen} Bilder)");
    }

    /// <summary>Splitter und Tropfen fliegen außen, auch wenn das Boot nach dem Bruch schneller wird.</summary>
    [Test]
    public static void SplintersStayOutsideToo()
    {
        for (int seed = 0; seed < 30; seed++)
        {
            var rng = new Random(seed);
            var sim = new ParticleSim(seed);
            int way = seed % 5 == 4 ? -1 : 1;
            float speed = way * (0.5f + seed % 4), pull = way * 1.5f, sea = (float)Steamer.Draft;
            for (int i = 0; i < 120; i++)
            {
                var f = BowIce.Splinter(Steamer, i % 2 == 0 ? 1 : -1, way, 1, rng);
                sim.Add(new Particle { Kind = i % 3 == 0 ? ParticleKind.Drop : ParticleKind.Chip, X = f.At.X, Y = f.At.Y - sea, Z = f.At.Z, Vx = f.Speed.X, Vy = f.Speed.Y, Vz = f.Speed.Z - speed, Life = f.Life, Size = f.Size });
            }
            float z = 0;
            for (int step = 0; sim.Count > 0; step++)
            {
                Assert.True(step < 200, "sie verschwinden bald");
                foreach (var p in sim.Items)
                {
                    float depth = Inside(new Vector3((float)p.X, (float)p.Y + sea, (float)p.Z - z));
                    Assert.True(depth + p.Size / 2 <= 0, $"Lauf {seed}: ein Splitter ist {depth:0.00} im Rumpf ({p.X:0.00}, {p.Z - z:0.00}) nach {p.Age:0.00} s");
                }
                sim.Update(1 / 60f, (_, y, _) => y < 0, (_, _, _) => false, 0.5f, 0.2f); // ringsum festes Eis: Splitter bleiben darauf liegen
                speed += pull / 60;
                z -= speed / 60;
            }
        }
    }
}
