using System.Numerics;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Geschirr am Göpel: Es passt jedem Zugtier und liegt in jeder Haltung am Fell.</summary>
public static class GinCollarTests
{
    /// <summary>Größter Abstand der Unterseite eines Riemens zum Fell in Blöcken, so wie beim Halfter; darüber stünde er sichtbar ab.</summary>
    private const float Loose = 0.021f;

    private static IEnumerable<(EntityKind Kind, byte Variant, byte Breed)> Pullers =>
        Enum.GetValues<EntityKind>().SelectMany(k => Enumerable.Range(0, Breeds.Count(k)).SelectMany(r => Enumerable.Range(0, 4).Select(v => (k, (byte)v, (byte)r)))).Where(a => Draft.Strength(a.k, a.Item2) > 0);

    [Test]
    public static void EveryDraftAnimalHasACollar()
    {
        Assert.True(Pullers.Count() >= 8, $"nur {Pullers.Count()} Zugtiere");
        foreach (var (kind, variant, breed) in Pullers)
        {
            var (animal, fit) = (AnimalFigures.Of(kind, variant, breed)!, AnimalFigures.CollarFor(kind, variant, breed)!);
            Assert.True(animal.Joints.SequenceEqual(fit.Figure.Joints) && animal.Scale == fit.Figure.Scale, $"{kind} {variant} Rasse {breed}: Geschirr und Tier brauchen dieselben Gelenke");
            Assert.True(fit.Figure.Parts.All(p => p == Joint.Body), $"{kind} {variant} Rasse {breed}: das Geschirr hängt am Rumpf");
            Assert.True(fit.Figure.Indices.Length / 3 < 900, $"{kind} {variant} Rasse {breed}: {fit.Figure.Indices.Length / 3} Dreiecke");
            Assert.True(fit.Ring.X > 0.1f && fit.Ring.Z < 0 && fit.Ring.Y > animal.Gait.At(Joint.FrontLeftLower).Y, $"{kind} {variant} Rasse {breed}: Ring bei {fit.Ring}");
        }
        Assert.True(AnimalFigures.CollarFor(EntityKind.Goat, 2) is null, "Zicklein ziehen nicht");
    }

    /// <summary>
    /// Kein Riemen steht ab, weder über Widerrist und Rücken noch unter dem Bauch: beim Stehen, beim Fressen und in jedem Teil eines Schritts,
    /// auch wenn die Schulterblätter darunter gleiten. Und sie stecken nicht im Fell, von außen bleiben sie zu sehen.
    /// </summary>
    [Test]
    public static void StrapsLieOnTheCoatInEveryPose()
    {
        var pose = new AnimalPose();
        var wrong = new List<string>();
        foreach (var (kind, variant, breed) in Pullers)
        {
            var (animal, fit) = (AnimalFigures.Of(kind, variant, breed)!, AnimalFigures.CollarFor(kind, variant, breed)!);
            var (loosest, loose, hidden) = (0f, "", "");
            foreach (var (name, set) in Poses(pose, animal.Gait))
            {
                set();
                var coat = Boxes(animal, animal.Posed(pose), Joint.Body, Joint.Neck, Joint.FrontLeft, Joint.FrontRight).ToArray();
                float worst = 0;
                int seen = 0, faces = 0;
                var where = Vector3.Zero;
                var leather = Boxes(fit.Figure, fit.Figure.Posed(pose)).Take(fit.Straps).ToArray();
                foreach (var box in leather)
                {
                    // entlang des Riemens, in der Mitte seiner Unterseite: die Fläche, die zum Tier zeigt, liegt ihm am nächsten.
                    // An den Knicken steckt ein Stück im nächsten, dort gibt es keine Unterseite
                    var best = (Far: float.MaxValue, At: Vector3.Zero);
                    foreach (var face in box.Where(f => f.Length > 0.03f))
                    {
                        float far = 0;
                        var at = Vector3.Zero;
                        for (int i = 0; i <= 12; i++)
                        {
                            var p = face.Middle + face.Along * ((i / 12f - 0.5f) * 0.94f);
                            float d = coat.Min(b => Distance(b, p));
                            if (d > far && d > 0 && leather.Any(b => b != box && Distance(b, p) == 0)) continue;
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
                if (worst > loosest) (loosest, loose) = (worst, $"{name}: ein Riemen steht {worst:0.000} ab bei {where.X:0.00} {where.Y:0.00} {where.Z:0.00}");
                if (seen < faces * 0.6) hidden = $"{name}: nur {seen} von {faces} Riemenflächen sind zu sehen";
            }
            if (loosest > Loose) wrong.Add($"{kind} {variant} Rasse {breed} {loose}");
            if (hidden != "") wrong.Add($"{kind} {variant} Rasse {breed} {hidden}");
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    private static IEnumerable<(string Name, Action Set)> Poses(AnimalPose pose, Gait gait)
    {
        double still = 0, graze = 0;
        while (AnimalMotion.GrazeAt(still, 3) > 0) still += 0.05;
        while (AnimalMotion.GrazeAt(graze, 3) < 1) graze += 0.05;
        yield return ("im Stehen", () => AnimalMotion.Set(pose, gait, 0, 0, still, 3));
        yield return ("beim Fressen", () => AnimalMotion.Set(pose, gait, 0, 0, graze + 0.5, 3));
        for (int i = 0; i < 12; i++)
        {
            double phase = (i + 0.5) / 12; // zwischen den Lagen, aus denen das Geschirr entsteht
            yield return ($"im Schritt {phase:0.00}", () => AnimalMotion.Set(pose, gait, phase, Draft.GinPace, 0, 3));
        }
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
            if (Vector3.Dot(p - side.Middle, side.Normal) is > 0 and var over) sum += over * over;
        return MathF.Sqrt(sum);
    }
}
