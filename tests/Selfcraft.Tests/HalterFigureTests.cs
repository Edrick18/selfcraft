using System.Numerics;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Das Halfter am Kopf: Es passt zu jeder Art, die eines trägt, sitzt außen auf dem Fell und bewegt sich mit dem Kopf.</summary>
public static class HalterFigureTests
{
    private static IEnumerable<(EntityKind Kind, byte Variant, byte Breed)> All =>
        Enum.GetValues<EntityKind>().SelectMany(k => Enumerable.Range(0, Breeds.Count(k)).SelectMany(r => Enumerable.Range(0, 4).Select(v => (k, (byte)v, (byte)r))));

    /// <summary>Größter Abstand eines Riemens zum Fell in Blöcken, samt seiner Dicke; darüber stünde er sichtbar ab.</summary>
    private const float Loose = 0.021f;

    [Test]
    public static void EveryDraftAnimalHasAHalterAtItsHead()
    {
        foreach (var (kind, variant, breed) in All)
        {
            var fit = AnimalFigures.HalterFor(kind, variant, breed);
            Assert.Equal(Draft.Strength(kind, variant) > 0, fit is not null, $"Halfter für {kind} {variant} Rasse {breed}");
            if (fit is null) continue;
            var (animal, halter) = (AnimalFigures.Of(kind, variant, breed)!, fit.Figure);
            Assert.True(animal.Joints.SequenceEqual(halter.Joints) && animal.Scale == halter.Scale, $"{kind} {variant} Rasse {breed}: Halfter und Tier brauchen dieselben Gelenke");
            Assert.True(halter.Indices.Length / 3 < 600, $"{kind} {variant} Rasse {breed}: {halter.Indices.Length / 3} Dreiecke");

            // der Ring fürs Seil hängt vorn unter dem Kiefer
            float head = animal.Gait.At(Joint.Head).Z - animal.Gait.At(Joint.Eyes).Z;
            Assert.True(fit.Ring.X == 0 && fit.Ring.Z < animal.Gait.At(Joint.Eyes).Z + 0.1f * head, $"{kind} {variant} Rasse {breed}: Ring bei {fit.Ring}");
            Assert.True(fit.Ring.Y < animal.Gait.At(Joint.Jaw).Y - 0.3f * head, $"{kind} {variant} Rasse {breed}: Ring bei {fit.Ring}, Kiefer bei {animal.Gait.At(Joint.Jaw)}");
        }
    }

    /// <summary>
    /// Die Riemen liegen überall auf dem Fell, im Stehen, beim Grasen, im Schritt und im Lauf: Kein Punkt eines Riemens ist weiter als
    /// <see cref="Loose"/> vom nächsten Quader an Kopf und Hals weg, und von außen bleibt das Halfter zu sehen.
    /// </summary>
    [Test]
    public static void StrapsLieOnTheCoatInEveryPose()
    {
        var pose = new AnimalPose();
        var wrong = new List<string>();
        foreach (var (kind, variant, breed) in All)
        {
            if (AnimalFigures.HalterFor(kind, variant, breed) is not { } fit) continue;
            var animal = AnimalFigures.Of(kind, variant, breed)!;
            var gait = animal.Gait;
            foreach (var (name, set) in Poses(pose, gait))
            {
                set();
                var (skin, strap) = (animal.Posed(pose), fit.Figure.Posed(pose));
                var coat = Boxes(animal, skin, Joint.Head, Joint.Jaw, Joint.Neck, Joint.Body).ToArray();
                float worst = 0;
                int seen = 0, faces = 0;
                var where = Vector3.Zero;
                foreach (var box in Boxes(fit.Figure, strap).Take(fit.Straps))
                {
                    // entlang des Riemens, in der Mitte seiner Unterseite: die Fläche, die zum Tier zeigt, liegt ihm am nächsten
                    var best = (Far: float.MaxValue, At: Vector3.Zero);
                    foreach (var face in box.Where(f => f.Length > 0.03f))
                    {
                        float far = 0;
                        var at = Vector3.Zero;
                        for (int i = 0; i <= 8; i++)
                        {
                            var p = face.Middle + face.Along * ((i / 8f - 0.5f) * 0.94f);
                            float d = coat.Min(b => Distance(b, p));
                            if (d > far) (far, at) = (d, p);
                        }
                        if (far < best.Far) best = (far, at);
                    }
                    if (best.Far < float.MaxValue && best.Far > worst) (worst, where) = (best.Far, best.At);
                    foreach (var face in box.Where(f => f.Length > 0.03f))
                    {
                        faces++;
                        if (coat.All(b => Distance(b, face.Middle) > 0.001f)) seen++;
                    }
                }
                if (worst > Loose) wrong.Add($"{kind} {variant} Rasse {breed} {name}: ein Riemen steht {worst:0.000} ab bei {where.X:0.00} {where.Y:0.00} {where.Z:0.00}");
                if (seen < faces * 0.4) wrong.Add($"{kind} {variant} Rasse {breed} {name}: nur {seen} von {faces} Riemenflächen sind zu sehen");
            }
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    private static IEnumerable<(string Name, Action Set)> Poses(AnimalPose pose, Gait gait)
    {
        double still = 0, graze = 0;
        while (AnimalMotion.GrazeAt(still, 3) > 0) still += 0.05;
        while (AnimalMotion.GrazeAt(graze, 3) < 1) graze += 0.05;
        yield return ("im Stehen", () => AnimalMotion.Set(pose, gait, 0, 0, still, 3));
        yield return ("beim Grasen", () => AnimalMotion.Set(pose, gait, 0, 0, graze + 0.5, 3));
        yield return ("im Schritt", () => AnimalMotion.Set(pose, gait, 0.3, 1.5, 0, 3));
        yield return ("im Lauf", () => AnimalMotion.Set(pose, gait, 0.3, 5, 0, 3));
    }

    private readonly record struct Side(Vector3 Middle, Vector3 Normal, Vector3 Along, float Length);

    /// <summary>Die Quader einer Figur in einer Haltung: je sechs Flächen mit Mitte, Richtung nach außen und längerer Kante.</summary>
    private static IEnumerable<Side[]> Boxes(Figure f, (Vector3[] Positions, Vector3[] Normals) at, params Joint[] joints)
    {
        for (int first = 0; first + 24 <= f.Positions.Length; first += 24)
            if (joints.Length == 0 || joints.Contains(f.Parts[first]))
                yield return [.. Enumerable.Range(0, 6).Select(k =>
                {
                    int i = first + k * 4;
                    var (u, v) = (at.Positions[i + 1] - at.Positions[i], at.Positions[i + 3] - at.Positions[i]);
                    var along = u.Length() > v.Length() ? u : v;
                    return new Side((at.Positions[i] + at.Positions[i + 2]) / 2, Vector3.Normalize(at.Normals[i]), along, along.Length());
                })];
    }

    /// <summary>Abstand eines Punkts zu einem Quader; 0, wenn er darin steckt.</summary>
    private static float Distance(Side[] box, Vector3 p)
    {
        float sum = 0;
        foreach (var side in box)
            if (Vector3.Dot(p - side.Middle, side.Normal) is > 0 and var out1) sum += out1 * out1;
        return MathF.Sqrt(sum);
    }
}
