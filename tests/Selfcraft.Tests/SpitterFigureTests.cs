using System.Numerics;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;

namespace Selfcraft.Tests;

/// <summary>Dornspucker: Maße, Gang auf vier Wurzeln ohne Rutschen, Aufblähen und Schuss, Schutz vor Licht und Welken.</summary>
public static class SpitterFigureTests
{
    private static readonly CreatureDef Def = Creatures.Get(EntityKind.Spitter);
    private static readonly Figure F = AnimalFigures.Of(EntityKind.Spitter)!;

    private static readonly Joint[] Feet = [Joint.FrontLeftFoot, Joint.FrontRightFoot, Joint.BackLeftFoot, Joint.BackRightFoot];

    /// <summary>Hüllblätter des Balgs, vorn, seitlich und hinten.</summary>
    private static readonly int[] Husks = Of(Joint.MidLeft, Joint.MidRight, Joint.WingLeft, Joint.WingRight, Joint.MidLeftLower, Joint.MidRightLower);

    private static readonly int[] Eyes = Of(Joint.Eyes), Thorn = Of(Joint.MidLeftFoot);

    /// <summary>Mitte der Maulöffnung an der stehenden Figur.</summary>
    private static readonly Vector3 Mouth = new(0, 1.04f, -0.31f);

    private static int[] Of(params Joint[] joints) => [.. Enumerable.Range(0, F.Positions.Length).Where(i => joints.Contains(F.Parts[i]))];

    private static Vector3 Middle(Vector3[] at, int[] points) => points.Aggregate(Vector3.Zero, (s, i) => s + at[i]) / points.Length;

    private static Vector3 At(AnimalPose pose, Joint joint, Vector3 point) => Vector3.Transform(point, F.Matrices(pose)[F.IndexOf(joint)]);

    private static Vector3[] FeetIn(AnimalPose pose) => [.. Feet.Select(j => At(pose, j, F.Gait.At(j)))];

    private static Vector3 MouthIn(AnimalPose pose) => At(pose, Joint.Head, Mouth);

    private static float Lowest(AnimalPose pose) => F.Posed(pose).Positions.Min(p => p.Y);

    private static float Furthest(Vector3[] a, Vector3[] b) => a.Zip(b).Max(x => (x.First - x.Second).Length());

    /// <summary>Breite des Balgs von Seite zu Seite.</summary>
    private static float Sac(AnimalPose pose)
    {
        var at = F.Posed(pose).Positions;
        return Husks.Max(i => at[i].X) - Husks.Min(i => at[i].X);
    }

    /// <summary>Der Rumpf passt zu dem, was der Server trifft, vorn auf Schusshöhe steckt der Dorn im Maul, vier Wurzeln reichen zum Boden.</summary>
    [Test]
    public static void MatchesItsBodyAndCarriesTheMouthWhereThornsStart()
    {
        Assert.True(F.Positions.Min(p => p.Y) is > -0.01f and < 0.01f, $"tiefster Punkt {F.Positions.Min(p => p.Y):0.000}");
        foreach (var foot in Feet)
        {
            var (tip, knee, hip) = (F.Gait.At(foot), F.Gait.At(foot - 4), F.Gait.At(foot - 8));
            Assert.True(tip.Y == 0, $"{foot} steht am Boden");
            // nur in einer senkrechten Ebene beugt sich das Bein richtig
            Assert.True(MathF.Abs(Vector3.Cross(knee - hip, tip - hip).Y) < 1e-3f, $"{foot}: Hüfte, Knie und Fuß liegen in einer senkrechten Ebene");
        }
        float wide = Husks.Max(i => MathF.Abs(F.Positions[i].X)), top = Of(Joint.Head).Max(i => F.Positions[i].Y);
        Assert.True(wide >= Def.HalfWidth * 0.8 && wide <= Def.HalfWidth * 1.2, $"Balg {wide:0.00} halb breit, Körper auf dem Server {Def.HalfWidth:0.00}");
        Assert.True(top >= Def.Height * 0.95 && top <= Def.Height * 1.1, $"{top:0.00} hoch, Körper auf dem Server {Def.Height:0.00}");
        float start = (float)Def.Height * 0.8f, tipAt = Thorn.Min(i => F.Positions[i].Z);
        Assert.True(MathF.Abs(Middle(F.Positions, Thorn).Y - start) < 0.03f && tipAt < -0.45f, $"Dorn in {Middle(F.Positions, Thorn).Y:0.00} Höhe, {-tipAt:0.00} vorn; der Schuss beginnt bei {start:0.00}");
        var pose = new AnimalPose();
        AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 3, 0, 1);
        Assert.True(MathF.Abs(MouthIn(pose).Y - start) < 0.08f, $"kampfbereit Maul in {MouthIn(pose).Y:0.00} Höhe");
        Assert.True(Eyes.Length == 4 * 24 && Eyes.All(i => F.Glow[i] == 1), "vier leuchtende Augen");
        Assert.True(Enumerable.Range(0, F.Glow.Length).Except(Eyes).All(i => F.Glow[i] < 0.7f), "der Balg schimmert schwächer als die Augen");
    }

    /// <summary>Überall geschlossen, alle Flächen zeigen nach außen, keine zwei liegen flimmernd in einer Ebene.</summary>
    [Test]
    public static void IsClosedAndFacesOutwards()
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
        Assert.True(open == 0, $"{open} offene Kanten von {edges.Count}");
        Assert.True(inward == 0, $"{inward} Dreiecke zeigen nach innen");
        Assert.True(F.Uv.All(uv => uv is { X: >= 0 and <= 1, Y: >= 0 and <= 1 }), "alle Bildstellen im Bild");
        Assert.True(F.Indices.Length / 3 is > 150 and <= 3400, $"{F.Indices.Length / 3} Dreiecke");
        var worst = AnimalFigureTests.WorstSharedPlane(F, F.Positions);
        Assert.True(worst.Area < 0.0006f, $"zwei Flächen in einer Ebene ({worst.Area:0.0000} Blöcke²): {worst.Where}");
    }

    /// <summary>
    /// Im Gehen und Rennen, im Dunkeln wie im Licht, wandert ein stehender Fuß genau so schnell nach hinten, wie der Dornspucker läuft, und nichts
    /// taucht in den Boden. Im Gehen tragen immer drei Wurzeln, in Eile zwei.
    /// </summary>
    [Test]
    public static void WalksWithoutSlipping()
    {
        const int Steps = 120;
        var pose = new AnimalPose();
        foreach (double speed in new[] { Def.WalkSpeed, 2.0, Def.RunSpeed })
        foreach (float pain in new[] { 0f, 1f })
        {
            string at = $"Tempo {speed:0.0}, Licht {pain}";
            float stride = AnimalMotion.StrideAt(F.Gait, speed), worst = 0, deep = 0;
            int standing = 0, fewest = 4;
            Vector3[]? before = null;
            for (int i = 0; i <= Steps; i++)
            {
                AnimalMotion.Set(pose, F.Gait, i / (double)Steps, speed, i * 0.01, 5, 0, 1 - pain, pain);
                deep = MathF.Min(deep, Lowest(pose));
                var feet = FeetIn(pose);
                fewest = Math.Min(fewest, feet.Count(p => p.Y < 0.004f));
                for (int k = 0; k < feet.Length && before is not null; k++)
                {
                    if (feet[k].Y > 0.0005f || before[k].Y > 0.0005f) continue;
                    standing++;
                    worst = MathF.Max(worst, MathF.Max(MathF.Abs((feet[k].Z - before[k].Z) * Steps - stride) / stride, MathF.Abs(feet[k].X - before[k].X) * Steps / stride));
                }
                before = feet;
            }
            float duty = AnimalMotion.SpitterDuty(AnimalMotion.Run(speed));
            Assert.True(standing > 4 * Steps * duty * 0.9f, $"{at}: Füße stehen {standing / (4f * Steps):0.00} der Zeit statt {duty:0.00}");
            Assert.True(worst < 0.03f, $"{at}: größtes Rutschen {worst:0.000}");
            Assert.True(deep > -0.015f, $"{at}: {deep:0.000} im Boden");
            Assert.True(fewest >= (speed == Def.WalkSpeed ? 3 : 2), $"{at}: nur {fewest} Füße am Boden");
        }
    }

    /// <summary>Stehend wiegt er sich und sieht sich um, der Balg atmet; die Füße rühren sich nicht.</summary>
    [Test]
    public static void SwaysAndBreathesOnStillFeet()
    {
        var pose = new AnimalPose();
        float look = 0, thin = 9, thick = 0, jump = 0;
        Vector3[]? before = null;
        for (double t = 0; t < 40; t += 0.05)
        {
            AnimalMotion.Set(pose, F.Gait, 0.3, 0, t, 5);
            Assert.True(FeetIn(pose).Zip(Feet).All(x => (x.First - F.Gait.At(x.Second)).Length() < 0.002f), $"Füße stehen still ({t:0.0} s)");
            look = MathF.Max(look, (MouthIn(pose) - Mouth).Length());
            (thin, thick) = (MathF.Min(thin, Sac(pose)), MathF.Max(thick, Sac(pose)));
            pose.Blink = 0; // das Lid schlägt schnell, der Rest nicht
            var at = F.Posed(pose).Positions;
            if (before is not null) jump = MathF.Max(jump, Furthest(at, before));
            before = at;
        }
        Assert.True(look > 0.08f, $"der Kopf bewegt sich nur um {look:0.00}");
        Assert.True(thick - thin is > 0.008f and < 0.08f, $"der Balg atmet um {thick - thin:0.000}");
        Assert.True(jump < 0.06f, $"ruhig: größte Bewegung in 0,05 s {jump:0.000}");
    }

    /// <summary>
    /// Schuss: Der Balg schwillt weit an und der Kopf geht zurück, beim Schuss schnellt das Maul auf Höhe des Dorns vor und der Balg fällt
    /// zusammen. Die Füße stehen, der Dorn ist danach weg und wächst nach; am Ende steht er wieder ruhig.
    /// </summary>
    [Test]
    public static void SwellsUpThenSpits()
    {
        const float Shot = AnimalMotion.SpitLead;
        var pose = new AnimalPose();
        void Go(float t, int side, double phase = 0, double speed = 0)
        {
            AnimalMotion.Set(pose, F.Gait, phase, speed, 0, 3, 0, 1);
            AnimalMotion.Strike(pose, F.Gait, t, side);
        }
        Assert.True(F.Gait.Strike == StrikeKind.Spit && Def.Damage > 0, "greift mit Dornen an");
        AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 3);
        float calm = Sac(pose);
        foreach (int side in new[] { -1, 1 })
        {
            Go(0, side);
            var (still, feet, mouth, ready) = (F.Posed(pose).Positions, FeetIn(pose), MouthIn(pose), Sac(pose));
            Assert.True(ready > calm + 0.08f, $"kampfbereit ist der Balg halb gefüllt: {ready:0.00} statt {calm:0.00}");
            Go(0.45f, side);
            Assert.True(Sac(pose) > calm * 1.4f, $"Seite {side}: Balg vor dem Schuss {Sac(pose):0.00} breit, in Ruhe {calm:0.00}");
            float back = 0;
            for (float t = 0; t < Shot; t += 0.02f)
            {
                Go(t, side);
                back = MathF.Max(back, MouthIn(pose).Z - mouth.Z);
            }
            Assert.True(back > 0.25f, $"Seite {side}: lehnt sich {back:0.00} zurück");
            Go(Shot, side);
            var shot = MouthIn(pose);
            Assert.True(mouth.Z - shot.Z > 0.3f && MathF.Abs(shot.Y - (float)Def.Height * 0.8f) < 0.08f, $"Seite {side}: Maul schnellt {mouth.Z - shot.Z:0.00} vor in {shot.Y:0.00} Höhe");
            Go(Shot + 0.1f, side);
            Assert.True(Sac(pose) < calm, $"Seite {side}: Balg nach dem Schuss {Sac(pose):0.00} breit, in Ruhe {calm:0.00}");
            var after = F.Posed(pose).Positions;
            Assert.True(Thorn.Min(i => after[i].Z) > MouthIn(pose).Z, $"Seite {side}: der Dorn ist weg");
            for (float t = 0; t < AnimalMotion.SpitSeconds; t += 0.02f)
            {
                Go(t, side);
                Assert.True(Lowest(pose) > -0.01f && Furthest(FeetIn(pose), feet) < 0.004f, $"Seite {side}: nach {t:0.00} s {Lowest(pose):0.000} im Boden, Füße rutschen {Furthest(FeetIn(pose), feet):0.000}");
            }
            Go(AnimalMotion.SpitSeconds - 0.04f, side);
            float left = Furthest(F.Posed(pose).Positions, still);
            Assert.True(left < 0.02f, $"Seite {side}: ohne Ruck zurück ({left:0.000})");
        }
        // im Laufen schießen drückt nichts in den Boden
        for (int i = 0; i < 60; i++)
        {
            Go(0.02f + i * 0.02f, 1, i / 9.0, Def.RunSpeed);
            Assert.True(Lowest(pose) > -0.02f, $"im Laufen {Lowest(pose):0.000} im Boden");
        }
    }

    /// <summary>
    /// Im Licht zieht er sich zusammen und schließt die Seitenblätter vor den zugekniffenen Augen; die Füße bleiben stehen. Mehr Licht, mehr Schutz,
    /// ohne Sprung. An Kampf denkt er dann nicht.
    /// </summary>
    [Test]
    public static void ClosesItsLeavesAgainstLight()
    {
        foreach (int seed in new[] { 4, 5 })
        {
            var pose = new AnimalPose();
            Vector3[] Lit(float pain, float alert = 0)
            {
                AnimalMotion.Set(pose, F.Gait, 0, 0, 1, seed, 0, alert, pain);
                return F.Posed(pose).Positions;
            }
            var before = Lit(0);
            float high = before.Max(p => p.Y), wide = Sac(pose), jump = 0;
            for (int i = 1; i <= 100; i++)
            {
                var at = Lit(i / 100f);
                jump = MathF.Max(jump, Furthest(at, before));
                before = at;
                Assert.True(at.Min(p => p.Y) > -0.01f && FeetIn(pose).Zip(Feet).All(x => (x.First - F.Gait.At(x.Second)).Length() < 0.002f), $"Füße stehen bei {i} % Licht");
            }
            Assert.True(jump < 0.04f, $"stufenlos: größter Sprung {jump:0.000}");
            Assert.True(before.Max(p => p.Y) < high - 0.12f && Sac(pose) < wide - 0.04f, $"zieht sich zusammen: {before.Max(p => p.Y):0.00} statt {high:0.00} hoch, Balg {Sac(pose):0.00} statt {wide:0.00}");
            Assert.True(pose.Blink is >= 0.7f and < 0.95f, $"Augen zu {pose.Blink:0.00}");
            // Vor jedem Auge liegt ein Blatt: vom Kopf aus gesehen davor, auf gleicher Höhe
            Matrix4x4.Invert(F.Matrices(pose)[F.IndexOf(Joint.Head)], out var home);
            var head = before.Select(p => Vector3.Transform(p, home)).ToArray();
            var leaves = Of(Joint.EarLeft, Joint.EarRight);
            foreach (int s in new[] { -1, 1 })
            {
                var eye = Middle(head, [.. Eyes.Where(i => F.Positions[i].X * s > 0)]);
                var near = leaves.Where(i => head[i].X * s is > 0 and < 0.2f && head[i].Z < eye.Z).ToArray();
                Assert.True(near.Length > 0 && near.Min(i => head[i].Y) < eye.Y && near.Max(i => head[i].Y) > eye.Y, $"Blatt vor dem Auge auf Seite {s}");
            }
            Assert.True(Furthest(Lit(1, 1), before) < 1e-4f, "im hellen Licht zählt die Kampfhaltung nicht");
        }
    }

    /// <summary>Ein Treffer reißt den Kopf herum, die Füße bleiben, wo sie sind.</summary>
    [Test]
    public static void FlinchesWithoutSlipping()
    {
        var pose = new AnimalPose();
        float moved = 0;
        for (float t = 0; t <= AnimalMotion.FlinchSeconds; t += 0.02f)
        {
            AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 3, 0, 1);
            var (feet, mouth) = (FeetIn(pose), MouthIn(pose));
            AnimalMotion.Flinch(pose, F.Gait, t, 1);
            Assert.True(Furthest(FeetIn(pose), feet) < 0.004f && Lowest(pose) > -0.01f, $"Füße stehen nach {t:0.00} s");
            moved = MathF.Max(moved, (MouthIn(pose) - mouth).Length());
        }
        Assert.True(moved > 0.08f, $"der Kopf ruckt {moved:0.00}");
    }

    /// <summary>Tod: Er beginnt im Stand, sinkt in sich zusammen, ohne umzukippen, und liegt am Ende flach auf dem Boden, nichts darunter.</summary>
    [Test]
    public static void WithersIntoAFlatHeap()
    {
        var pose = new AnimalPose();
        Vector3[] Dying(float p)
        {
            Assert.True(AnimalMotion.Fall(pose, F.Gait, p) == 0, "er kippt nicht um");
            return [.. F.Posed(pose).Positions.Select(x => x * pose.Squash)];
        }
        Assert.True(Furthest(Dying(0), F.Positions) < 0.002f && pose.Blink == 0, "beginnt im Stand");
        float jump = 0, last = 9;
        (float Y, Joint Part, int At) deep = (0, Joint.Body, 0);
        var trunk = Of(Joint.Body);
        var before = Dying(0);
        for (int i = 1; i <= 60; i++)
        {
            var at = Dying(i / 60f);
            int k = Enumerable.Range(0, at.Length).MinBy(n => at[n].Y);
            if (at[k].Y < deep.Y) deep = (at[k].Y, F.Parts[k], i);
            jump = MathF.Max(jump, Furthest(at, before));
            float y = Middle(at, trunk).Y;
            Assert.True(y < last + 0.02f, $"der Strunk steigt bei {i}/60 wieder ({y:0.00} nach {last:0.00})");
            (last, before) = (y, at);
        }
        Assert.True(deep.Y > -0.02f, $"{deep.Part} {deep.Y:0.000} im Boden bei {deep.At}/60");
        Assert.True(jump < 0.12f, $"größter Ruck {jump:0.00} Blöcke in einem Sechzigstel");
        Assert.True(before.Min(p => p.Y) > -0.005f, $"der Haufen liegt auf dem Boden, tiefster Punkt {before.Min(p => p.Y):0.000}");
        Assert.True(before.Max(p => p.Y) < 0.36f && before.Average(p => p.Y) < 0.15f, $"flach: höchster Punkt {before.Max(p => p.Y):0.00}, Mitte {before.Average(p => p.Y):0.00}");
        var middle = before.Aggregate(Vector3.Zero, (s, p) => s + p) / before.Length;
        Assert.True(MathF.Abs(middle.X) < 0.15f && MathF.Abs(middle.Z) < 0.25f, $"sinkt auf der Stelle zusammen, Mitte {middle.X:0.00} {middle.Z:0.00}");
        Assert.True(pose.Blink == 1, "die Augen sind zu");
        AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 3);
        Assert.True(pose.Squash == Vector3.One, "wer lebt, ist nicht gestaucht");
    }
}
