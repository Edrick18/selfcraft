using System.Numerics;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;

namespace Selfcraft.Tests;

/// <summary>Huscher: geschlossener Körper, Trippeln und Sätze ohne Rutschen, nervöses Stehen, Biss, Schutz vor Licht und Zerstieben.</summary>
public static class ScurrierFigureTests
{
    private static readonly CreatureDef Def = Creatures.Get(EntityKind.Scurrier);
    private static readonly Figure F = AnimalFigures.Of(EntityKind.Scurrier)!;
    private static readonly Joint[] Feet = [Joint.BackLeftFoot, Joint.BackRightFoot];
    private static readonly int[] Eyes = Of(Joint.Eyes), Soles = Of(Feet);

    private static int[] Of(params Joint[] joints) => [.. Enumerable.Range(0, F.Positions.Length).Where(i => joints.Contains(F.Parts[i]))];

    private static Vector3 Middle(Vector3[] at, int[] points) => points.Aggregate(Vector3.Zero, (s, i) => s + at[i]) / points.Length;

    /// <summary>Tiefster Punkt der Figur und woran er hängt.</summary>
    private static (float Y, Joint Part) Deepest(Vector3[] at)
    {
        int i = Enumerable.Range(0, at.Length).MinBy(k => at[k].Y);
        return (at[i].Y, F.Parts[i]);
    }

    /// <summary>Wo die beiden Krallenspitzen sind, auf denen er steht.</summary>
    private static Vector3[] Toes(AnimalPose pose)
    {
        var m = F.Matrices(pose);
        return [.. Feet.Select(j => Vector3.Transform(F.Gait.At(j) - AnimalMotion.ScurrierHock, m[F.IndexOf(j)]))];
    }

    private static float Apart(Vector3[] a, Vector3[] b) => a.Zip(b).Max(x => (x.First - x.Second).Length());

    /// <summary>Jede Kante gehört zu genau zwei Flächen, alle zeigen nach außen, und nirgends flimmern zwei in einer Ebene.</summary>
    [Test]
    public static void ScurrierIsClosedAndFacesOutwards()
    {
        static (int, int, int) Key(Vector3 p) => ((int)MathF.Round(p.X * 20000), (int)MathF.Round(p.Y * 20000), (int)MathF.Round(p.Z * 20000));
        var edges = new Dictionary<((int, int, int), (int, int, int)), int>();
        int inward = 0;
        for (int t = 0; t < F.Indices.Length; t += 3)
        {
            int[] c = [F.Indices[t], F.Indices[t + 1], F.Indices[t + 2]];
            var flat = Vector3.Cross(F.Positions[c[1]] - F.Positions[c[0]], F.Positions[c[2]] - F.Positions[c[0]]);
            if (flat.Length() > 1e-8f && Vector3.Dot(flat, F.Normals[c[0]] + F.Normals[c[1]] + F.Normals[c[2]]) > 0) inward++;
            for (int k = 0; k < 3; k++)
            {
                var (a, b) = (Key(F.Positions[c[k]]), Key(F.Positions[c[(k + 1) % 3]]));
                if (a == b) continue;
                var edge = a.CompareTo(b) < 0 ? (a, b) : (b, a);
                edges[edge] = edges.GetValueOrDefault(edge) + 1;
            }
        }
        int open = edges.Count(e => e.Value % 2 != 0);
        Assert.True(open == 0 && inward == 0, $"{open} offene Kanten von {edges.Count}, {inward} Dreiecke zeigen nach innen");
        Assert.True(F.Indices.Length / 3 is > 150 and <= 3400, $"{F.Indices.Length / 3} Dreiecke");
        var shared = AnimalFigureTests.WorstSharedPlane(F, F.Positions);
        Assert.True(shared.Area < 0.0006f, $"zwei Flächen in einer Ebene ({shared.Area:0.0000} Blöcke²): {shared.Where}");
    }

    /// <summary>Leib und Kopf passen zu dem, was der Server trifft; er steht auf zwei Füßen, der Leib hängt zwischen den Beinen, nur die Augen leuchten.</summary>
    [Test]
    public static void ScurrierMatchesItsBody()
    {
        var pose = new AnimalPose();
        AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 3);
        var at = F.Posed(pose).Positions;
        foreach (var foot in Feet) Assert.True(Of(foot).Min(i => at[i].Y) is > -0.005f and < 0.01f, $"{foot} steht auf {Of(foot).Min(i => at[i].Y):0.000}");
        Assert.True(Deepest(at).Y > -0.005f, $"{Deepest(at)} im Boden");
        // Lauscher und Schwanz ragen darüber hinaus
        var solid = Enumerable.Range(0, at.Length).Where(i => F.Parts[i] is not (Joint.EarLeft or Joint.EarRight or Joint.Tail or Joint.TailTip)).ToList();
        float top = solid.Max(i => at[i].Y), wide = solid.Max(i => MathF.Abs(F.Positions[i].X)), front = -solid.Min(i => at[i].Z);
        Assert.True(top >= Def.Height * 0.8 && top <= Def.Height * 1.1, $"{top:0.00} hoch, Körper auf dem Server {Def.Height:0.00}");
        Assert.True(wide >= Def.HalfWidth * 0.75 && wide <= Def.HalfWidth * 1.1, $"{wide:0.00} halb breit, Körper auf dem Server {Def.HalfWidth:0.00}");
        Assert.True(front < Def.HalfWidth + 0.4, $"die Schnauze ragt {front:0.00} vor");
        float leg = Of(Joint.BackLeft).Max(i => at[i].Y), belly = Of(Joint.Body).Min(i => at[i].Y);
        Assert.True(leg > at[Of(Joint.Body).MaxBy(i => at[i].Y)].Y - 0.08f && belly > 0.12f, $"Keulen {leg:0.00} hoch, Bauch bei {belly:0.00}");
        Assert.True(Eyes.All(i => F.Glow[i] == 1) && F.Glow.Count(g => g > 0) == Eyes.Length && Eyes.Length == 2 * 24, "zwei leuchtende Augen, sonst nichts");
        Assert.True(F.Gait.Strike == StrikeKind.Pounce, "er springt zum Biss");
    }

    /// <summary>
    /// Im Trippeln und in den Sätzen bleibt eine stehende Kralle, wo sie ist, und kein Teil taucht in den Boden. Im Gehen steht immer ein Fuß, im
    /// Rennen fliegt er die meiste Zeit. Der Kopf hält Höhe und Richtung.
    /// </summary>
    [Test]
    public static void ScurryingFeetDoNotSlide()
    {
        const int Steps = 160;
        var pose = new AnimalPose();
        foreach (double speed in new[] { Def.WalkSpeed, 3.4, Def.RunSpeed * 0.6, Def.RunSpeed })
        foreach (float pain in new[] { 0f, 1f })
        {
            string at = $"Tempo {speed:0.0}, Licht {pain}";
            float stride = AnimalMotion.StrideAt(F.Gait, speed), worst = 0, eyesLow = 9, eyesHigh = 0, turned = 0;
            (float Y, Joint Part) deepest = (0, Joint.Body);
            int standing = 0, flying = 0;
            Vector3[]? before = null;
            for (int i = 0; i <= Steps; i++)
            {
                AnimalMotion.Set(pose, F.Gait, i / (double)Steps, speed, i * 0.01, 5, 0, 0, pain);
                var points = F.Posed(pose).Positions;
                if (Deepest(points) is var d && d.Y < deepest.Y) deepest = d;
                var eyes = Middle(points, Eyes);
                (eyesLow, eyesHigh) = (MathF.Min(eyesLow, eyes.Y), MathF.Max(eyesHigh, eyes.Y));
                turned = MathF.Max(turned, MathF.Abs(pose[Joint.Body].Y + pose[Joint.Neck].Y + pose[Joint.Head].Y));
                var toes = Toes(pose);
                if (toes.All(t => t.Y > 0.004f)) flying++;
                for (int k = 0; k < toes.Length && before is not null; k++)
                {
                    if (toes[k].Y > 0.0005f || before[k].Y > 0.0005f) continue;
                    standing++;
                    worst = MathF.Max(worst, MathF.Max(MathF.Abs((toes[k].Z - before[k].Z) * Steps - stride) / stride, MathF.Abs(toes[k].X - before[k].X) * Steps / stride));
                }
                before = toes;
            }
            float run = AnimalMotion.Run(speed), duty = AnimalMotion.ScurrierDuty(run);
            Assert.True(standing > 2 * Steps * duty * 0.9f, $"{at}: Füße stehen {standing / (2f * Steps):0.00} der Zeit statt {duty:0.00}");
            Assert.True(worst < 0.03f, $"{at}: größtes Rutschen {worst:0.000}");
            Assert.True(deepest.Y > -0.015f, $"{at}: {deepest.Part} {deepest.Y:0.000} im Boden");
            if (run == 0) Assert.True(flying == 0, $"{at}: {flying} Mal ohne stehenden Fuß");
            if (run == 1) Assert.True(flying > Steps * 0.45f, $"{at}: nur {flying / (float)Steps:0.00} der Zeit im Flug");
            Assert.True(eyesHigh - eyesLow < 0.08f, $"{at}: der Kopf wippt um {eyesHigh - eyesLow:0.000}");
            if (pain == 0) Assert.True(turned < 0.02f, $"{at}: der Kopf dreht sich um {turned:0.00} vom Ziel weg");
        }
    }

    /// <summary>Stehend rühren sich die Füße nicht, aber der Kopf ruckt herum und kommt nie lange zur Ruhe. Kampfbereit kauert er mit angelegten Lauschern.</summary>
    [Test]
    public static void StandingScurrierIsNervous()
    {
        const double Step = 0.02;
        var pose = new AnimalPose();
        AnimalMotion.Set(pose, F.Gait, 0.3, 0, 0, 4);
        var (first, before) = (F.Posed(pose).Positions, F.Posed(pose).Positions);
        float look = 0, slide = 0, still = 0, longest = 0, fastest = 0;
        for (double t = Step; t < 30; t += Step)
        {
            AnimalMotion.Set(pose, F.Gait, 0.3, 0, t, 4);
            var at = F.Posed(pose).Positions;
            slide = MathF.Max(slide, Soles.Max(i => (at[i] - first[i]).Length()));
            Assert.True(Deepest(at).Y > -0.01f, $"{Deepest(at)} im Boden ({t:0.00} s)");
            float moved = (Middle(at, Eyes) - Middle(before, Eyes)).Length();
            look = MathF.Max(look, (Middle(at, Eyes) - Middle(first, Eyes)).Length());
            fastest = MathF.Max(fastest, moved);
            still = moved < 0.003f ? still + (float)Step : 0;
            longest = MathF.Max(longest, still);
            before = at;
        }
        Assert.True(slide < 0.002f, $"Füße rutschen im Stehen um {slide:0.0000}");
        Assert.True(look > 0.08f && fastest is > 0.01f and < 0.09f, $"Kopf bewegt sich um {look:0.00}, in einem Fünfzigstel höchstens {fastest:0.000}");
        Assert.True(longest < 1.5f, $"er sitzt {longest:0.0} s still");

        AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 4);
        var (calm, ears) = (F.Posed(pose).Positions, pose[Joint.EarLeft].X);
        AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 4, 0, 1);
        var alert = F.Posed(pose).Positions;
        Assert.True(Middle(alert, Of(Joint.Body)).Y < Middle(calm, Of(Joint.Body)).Y - 0.03f && Soles.All(i => (alert[i] - calm[i]).Length() < 0.002f), "kampfbereit kauert er auf stehenden Füßen");
        Assert.True(pose[Joint.EarLeft].X > ears + 0.5f && pose[Joint.Jaw].X is < -0.1f and > -0.4f, "Lauscher angelegt, das Maul einen Spalt offen");
        Assert.True(Deepest(alert).Y > -0.01f, $"{Deepest(alert)} im Boden");
    }

    /// <summary>Biss: Er schnellt mit offenem Maul weit vor, schnappt beim Treffer zu und ist sofort wieder zurück; danach steht er ohne Ruck wie vorher.</summary>
    [Test]
    public static void ScurrierPouncesAndSnapsBack()
    {
        var pose = new AnimalPose();
        foreach (int side in new[] { -1, 1 })
        {
            Vector3[] At(float t, double phase = 0, double speed = 0)
            {
                AnimalMotion.Set(pose, F.Gait, phase, speed, 0, 3, 0, 1);
                AnimalMotion.Strike(pose, F.Gait, t, side);
                return F.Posed(pose).Positions;
            }
            var still = At(0);
            var before = still;
            float jaw = pose[Joint.Jaw].X, open = 0, lifted = 0, jump = 0;
            for (float t = 0.01f; t < AnimalMotion.StrikeSeconds; t += 0.01f)
            {
                var at = At(t);
                if (t < AnimalMotion.StrikeLead) open = MathF.Min(open, pose[Joint.Jaw].X);
                Assert.True(Deepest(at).Y > -0.015f, $"Seite {side}: nach {t:0.00} s {Deepest(at)} im Boden");
                Assert.True(MathF.Abs(pose.Offset.Z) < 0.45f, $"der Leib bleibt nahe bei seinem Platz ({pose.Offset.Z:0.00})");
                lifted = MathF.Max(lifted, Soles.Min(i => at[i].Y));
                jump = MathF.Max(jump, Apart(at, before));
                before = at;
            }
            var hit = At(AnimalMotion.StrikeLead);
            float reach = still.Min(p => p.Z) - hit.Min(p => p.Z);
            Assert.True(reach > 0.3f && -hit.Min(p => p.Z) < Def.AttackRange, $"Seite {side}: beißt {reach:0.00} weiter vorn");
            Assert.True(open < jaw - 0.6f && pose[Joint.Jaw].X > open + 0.5f, $"Seite {side}: Maul {open:0.00} offen, beim Treffer {pose[Joint.Jaw].X:0.00}");
            Assert.True(lifted is > 0.01f and < 0.12f, $"Seite {side}: die Füße heben {lifted:0.00} ab");
            Assert.True(still.Min(p => p.Z) - At(0.55f).Min(p => p.Z) < 0.03f, $"Seite {side}: nach 0,3 s ist er wieder zurück");
            Assert.True(jump < 0.13f, $"Seite {side}: größter Ruck {jump:0.00} in einem Hundertstel");
            Assert.True(Apart(still, At(AnimalMotion.StrikeSeconds - 0.02f)) < 0.02f && Apart(still, At(AnimalMotion.StrikeSeconds)) < 1e-4f, $"Seite {side}: ohne Ruck vorbei");
            // im Rennen zubeißen drückt nichts in den Boden
            for (int i = 0; i < 90; i++)
            {
                var at = At(0.01f + i * 0.01f, i / 25.0, Def.RunSpeed);
                Assert.True(Deepest(at).Y > -0.03f, $"im Rennen {Deepest(at)} im Boden");
            }
        }
    }

    /// <summary>
    /// Im Licht macht er sich klein, dreht den Kopf weg und hält die Krallen vor die zugekniffenen Augen; die Füße stehen. Je heller, desto mehr,
    /// ohne Sprung. Kampfbereit ist er dann nicht.
    /// </summary>
    [Test]
    public static void ScurrierShieldsItsEyesFromLight()
    {
        foreach (int seed in new[] { 4, 5 })
        {
            var pose = new AnimalPose();
            Vector3[] At(float pain, float alert = 0)
            {
                AnimalMotion.Set(pose, F.Gait, 0, 0, 1, seed, 0, alert, pain);
                return F.Posed(pose).Positions;
            }
            var dark = At(0);
            var before = dark;
            for (int i = 1; i <= 100; i++)
            {
                var at = At(i / 100f);
                Assert.True(Apart(at, before) < 0.05f, $"Sprung um {Apart(at, before):0.000} bei Licht {i / 100f:0.00}");
                Assert.True(Soles.All(k => (at[k] - dark[k]).Length() < 0.002f), $"Füße stehen bei Licht {i / 100f:0.00}");
                Assert.True(Deepest(at).Y > -0.01f, $"{Deepest(at)} im Boden bei Licht {i / 100f:0.00}");
                before = at;
            }
            var light = At(1);
            float turned = pose[Joint.Body].Y + pose[Joint.Neck].Y + pose[Joint.Head].Y;
            Assert.True(pose.Blink > 0.7f && MathF.Abs(turned) > 0.4f && pose[Joint.Jaw].X > -0.02f, $"Augen zu {pose.Blink:0.00}, Kopf um {turned:0.00} weg, Maul zu");
            Assert.True(light.Max(p => p.Y) < dark.Max(p => p.Y) - 0.15f && Middle(light, Of(Joint.Body)).Y < Middle(dark, Of(Joint.Body)).Y - 0.05f, "macht sich klein");
            foreach (var (hand, sign) in new[] { (Joint.FrontLeftFoot, -1), (Joint.FrontRightFoot, 1) })
            {
                int[] eye = [.. Eyes.Where(i => F.Positions[i].X * sign > 0)];
                float near = (Middle(light, Of(hand)) - Middle(light, eye)).Length(), was = (Middle(dark, Of(hand)) - Middle(dark, eye)).Length();
                Assert.True(near < 0.09f && was > 0.15f, $"{hand} vor dem Auge: {near:0.00} statt {was:0.00} entfernt");
            }
            Assert.True(Apart(At(1, 1), light) < 1e-4f, "im hellen Licht denkt er nicht an Kampf");
        }
    }

    /// <summary>Ein Treffer reißt den Kopf herum, die Füße bleiben am Boden.</summary>
    [Test]
    public static void HitScurrierKeepsItsFeet()
    {
        var pose = new AnimalPose();
        Vector3[] At(float t)
        {
            AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 3, 0, 1);
            AnimalMotion.Flinch(pose, F.Gait, t, 1);
            return F.Posed(pose).Positions;
        }
        var still = At(0);
        float moved = 0;
        for (float t = 0.02f; t < AnimalMotion.FlinchSeconds; t += 0.02f)
        {
            var at = At(t);
            moved = MathF.Max(moved, (Middle(at, Eyes) - Middle(still, Eyes)).Length());
            Assert.True(Soles.All(i => (at[i] - still[i]).Length() < 0.004f) && Deepest(at).Y > -0.02f, $"Füße stehen nach {t:0.00} s, tiefster Punkt {Deepest(at)}");
        }
        Assert.True(moved > 0.04f, $"der Kopf zuckt um {moved:0.00}");
    }

    /// <summary>Tod: beginnt im Stehen, sinkt zusammen, überschlägt sich nicht und endet als flaches Häufchen mit erloschenen Augen.</summary>
    [Test]
    public static void DyingScurrierScattersIntoAHeap()
    {
        var pose = new AnimalPose();
        Vector3[] At(float p)
        {
            Assert.True(AnimalMotion.Fall(pose, F.Gait, p) == 0, "er kippt nicht um");
            return [.. F.Posed(pose).Positions.Select(x => x * pose.Squash)];
        }
        AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 3);
        var still = F.Posed(pose).Positions;
        var trunk = Of(Joint.Body);
        var before = At(0);
        Assert.True(Middle(before, trunk) is var m && (m - Middle(still, trunk)).Length() < 0.03f && Soles.All(i => (before[i] - still[i]).Length() < 0.002f) && pose.Blink == 0, "beginnt im Stehen");
        float last = 9, jump = 0;
        (float Y, Joint Part) deepest = (0, Joint.Body);
        for (int i = 1; i <= 60; i++)
        {
            var at = At(i / 60f);
            float y = Middle(at, trunk).Y;
            Assert.True(y < last + 0.005f, $"der Leib steigt bei {i / 60f:0.00} wieder");
            last = y;
            if (Deepest(at) is var d && d.Y < deepest.Y) deepest = d;
            jump = MathF.Max(jump, Apart(at, before));
            before = at;
        }
        Assert.True(deepest.Y > -0.05f, $"{deepest.Part} taucht {deepest.Y:0.000} in den Boden");
        Assert.True(jump < 0.08f, $"größter Ruck {jump:0.00} in einem Sechzigstel");
        float high = before.Max(p => p.Y);
        Assert.True(high < 0.16f && before.Average(p => p.Y) < still.Average(p => p.Y) * 0.35f, $"liegt flach: höchster Punkt {high:0.00}, Mitte {before.Average(p => p.Y):0.00}");
        Assert.True(pose.Blink == 1, "die Augen sind zu");
        Assert.True(AnimalMotion.FallSeconds(F.Gait, 1) is > 0.3f and < 0.7f, "er fällt schnell");
        AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 3);
        Assert.True(pose.Squash == Vector3.One, "wer lebt, ist nicht gestaucht");
    }
}
