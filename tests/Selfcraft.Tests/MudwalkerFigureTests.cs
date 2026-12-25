using System.Numerics;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;

namespace Selfcraft.Tests;

/// <summary>Schlickgänger: Maße, Schlurfen ohne Rutschen, Schlag mit dem Arm, Schutz vor Licht und Zerfließen.</summary>
public static class MudwalkerFigureTests
{
    private static readonly CreatureDef Def = Creatures.Get(EntityKind.Mudwalker);
    private static readonly Figure Mud = AnimalFigures.Of(EntityKind.Mudwalker)!;
    private static readonly int[] Left = Of(Joint.BackLeftFoot), Right = Of(Joint.BackRightFoot), Eyes = Of(Joint.Eyes);

    private static int[] Of(params Joint[] joints) => [.. Enumerable.Range(0, Mud.Positions.Length).Where(i => joints.Contains(Mud.Parts[i]))];

    private static Vector3 Middle(Vector3[] at, int[] points) => points.Aggregate(Vector3.Zero, (s, i) => s + at[i]) / points.Length;

    /// <summary>Tiefster Punkt der Figur und woran er hängt.</summary>
    private static (float Y, Joint Part) Deepest(Vector3[] at)
    {
        int i = Enumerable.Range(0, at.Length).MinBy(k => at[k].Y);
        return (at[i].Y, Mud.Parts[i]);
    }

    private static float Low(Vector3[] at, int[] points) => points.Min(i => at[i].Y);

    [Test]
    public static void StandsStoopedOnTwoFeetAndMatchesItsBody()
    {
        var pose = new AnimalPose();
        AnimalMotion.Set(pose, Mud.Gait, 0, 0, 0, 3);
        var at = Mud.Posed(pose).Positions;
        Assert.True(MathF.Abs(Low(at, Left)) < 0.01f && MathF.Abs(Low(at, Right)) < 0.01f, $"Füße auf {Low(at, Left):0.000} und {Low(at, Right):0.000}");
        Assert.True(at.Min(p => p.Y) > -0.01f, "nichts im Boden");
        var body = Of(Joint.Body);
        float wide = body.Max(i => MathF.Abs(Mud.Positions[i].X)), top = body.Max(i => at[i].Y);
        Assert.True(wide <= Def.HalfWidth * 1.35 && wide > Def.HalfWidth * 0.8, $"Rumpf mit Pilzen {wide:0.00} halb breit");
        Assert.True(top > Def.Height * 0.95 && top < Def.Height * 1.15, $"{top:0.00} hoch, Körper auf dem Server {Def.Height}");
        var eyes = Middle(at, Eyes);
        Assert.True(eyes.Y > Def.Height * 0.7 && eyes.Y < top - 0.2f && eyes.Z < -0.4f, $"Kopf tief vor dem Buckel: Augen {eyes.Y:0.00} hoch, {-eyes.Z:0.00} vorn");
        Assert.True(Eyes.All(i => Mud.Glow[i] == 1) && Mud.Glow.Count(g => g > 0) == Eyes.Length, "nur die Augen leuchten");
    }

    /// <summary>Im Schlurfen und Rennen bleibt der stehende Fuß, wo er ist, und kein Teil taucht in den Boden; im Gehen steht immer ein Fuß.</summary>
    [Test]
    public static void ShamblesWithoutSlipping()
    {
        const int Steps = 100;
        var pose = new AnimalPose();
        foreach (double speed in new[] { 0.9, Def.WalkSpeed, 2.6, Def.RunSpeed })
        foreach (float pain in new[] { 0f, 1f })
        {
            float stride = AnimalMotion.StrideAt(Mud.Gait, speed), slip = 0;
            (float Y, Joint Part) deepest = (0, Joint.Body);
            int standing = 0, flying = 0;
            Vector3[]? before = null;
            for (int i = 0; i <= Steps; i++)
            {
                AnimalMotion.Set(pose, Mud.Gait, i / (double)Steps, speed, i * 0.01, 5, 0, 1 - pain, pain);
                var at = Mud.Posed(pose).Positions;
                if (Deepest(at) is var d && d.Y < deepest.Y) deepest = d;
                bool any = false;
                foreach (var foot in new[] { Left, Right })
                {
                    if (Low(at, foot) > 0.004f) continue;
                    any = true;
                    if (before is null || Low(before, foot) > 0.004f) continue;
                    slip += MathF.Abs((Middle(at, foot).Z - Middle(before, foot).Z) * Steps - stride) / stride;
                    standing++;
                }
                if (!any) flying++;
                before = at;
            }
            Assert.True(deepest.Y > -0.03f, $"Tempo {speed}, Licht {pain}: {deepest.Part} {deepest.Y:0.000} im Boden");
            Assert.True(standing > 0 && slip / standing < 0.06f, $"Tempo {speed}, Licht {pain}: mittleres Rutschen {slip / standing:0.00}");
            if (AnimalMotion.Run(speed) == 0) Assert.True(flying == 0, $"Tempo {speed}: {flying} % ohne stehenden Fuß");
        }
    }

    /// <summary>Stehend wankt er und sieht sich um, die Füße rühren sich nicht.</summary>
    [Test]
    public static void SwaysOnStillFeet()
    {
        var pose = new AnimalPose();
        AnimalMotion.Set(pose, Mud.Gait, 0, 0, 0, 5);
        var first = Mud.Posed(pose).Positions;
        float moved = 0, look = 0;
        for (double t = 0; t < 40; t += 0.25)
        {
            AnimalMotion.Set(pose, Mud.Gait, 0.3, 0, t, 5);
            var at = Mud.Posed(pose).Positions;
            foreach (int i in Left.Concat(Right)) moved = MathF.Max(moved, (at[i] - first[i]).Length());
            look = MathF.Max(look, (Middle(at, Eyes) - Middle(first, Eyes)).Length());
        }
        Assert.True(moved < 0.002f, $"Füße rutschen im Stehen um {moved:0.0000}");
        Assert.True(look > 0.1f, $"Kopf bewegt sich nur um {look:0.00}");
    }

    /// <summary>Schlag: Die Faust geht über den Kopf und trifft beim Treffer weit vorn; die Füße bleiben stehen, danach steht er wieder ruhig.</summary>
    [Test]
    public static void SlamsAnArmDownFromOverhead()
    {
        var pose = new AnimalPose();
        foreach (int side in new[] { -1, 1 })
        {
            Vector3[] At(float t)
            {
                AnimalMotion.Set(pose, Mud.Gait, 0, 0, 0, 3, 0, 1);
                AnimalMotion.Strike(pose, Mud.Gait, t, side);
                return Mud.Posed(pose).Positions;
            }
            var fist = Of(side < 0 ? Joint.FrontLeftFoot : Joint.FrontRightFoot);
            var still = At(0);
            float high = 0, slide = 0;
            (float Y, Joint Part, float T) low = (0, Joint.Body, 0);
            for (float t = 0; t < AnimalMotion.StrikeSeconds; t += 0.02f)
            {
                var at = At(t);
                if (t < AnimalMotion.StrikeLead) high = MathF.Max(high, Middle(at, fist).Y);
                if (Deepest(at) is var d && d.Y < low.Y) low = (d.Y, d.Part, t);
                foreach (int i in Left.Concat(Right)) slide = MathF.Max(slide, (at[i] - still[i]).Length());
            }
            var hit = At(AnimalMotion.StrikeLead);
            Assert.True(high > Def.Height, $"Seite {side}: Faust nur {high:0.00} hoch");
            Assert.True(hit.Min(p => p.Z) < -1.2f && Middle(hit, fist).Y is > 0.6f and < 1.6f, $"Seite {side}: trifft {-hit.Min(p => p.Z):0.00} vorn in {Middle(hit, fist).Y:0.00} Höhe");
            Assert.True(low.Y > -0.03f && slide < 0.03f, $"Seite {side}: tiefster Punkt {low.Y:0.000} ({low.Part} bei {low.T:0.00} s), Füße rutschen {slide:0.000}");
            Assert.True(still.Zip(At(AnimalMotion.StrikeSeconds)).All(x => (x.First - x.Second).Length() < 1e-4f), "nach dem Schlag steht er wieder");
            Assert.True(still.Zip(At(AnimalMotion.StrikeSeconds - 0.02f)).Max(x => (x.First - x.Second).Length()) < 0.06f, "ohne Ruck zurück");
        }
    }

    /// <summary>
    /// Im Licht krümmt er sich, wendet den Kopf ab, kneift die Augen zu und hält einen Arm davor; die Füße bleiben stehen. Mehr Licht, mehr Schutz,
    /// ohne Sprung.
    /// </summary>
    [Test]
    public static void ShieldsItsEyesFromLight()
    {
        foreach (int seed in new[] { 4, 5 })
        {
            var pose = new AnimalPose();
            Vector3[] At(float pain, float alert = 0)
            {
                AnimalMotion.Set(pose, Mud.Gait, 0, 0, 0, seed, 0, alert, pain);
                return Mud.Posed(pose).Positions;
            }
            var (dark, light) = (At(0), At(1));
            float blink = pose.Blink;
            Assert.True(blink > 0.7f, $"Augen zu {blink:0.00}");
            Assert.True(light.Max(p => p.Y) < dark.Max(p => p.Y) - 0.1f, "krümmt sich");
            float Shield(Vector3[] at, Joint arm) => (Middle(at, Of(arm)) - Middle(at, Eyes)).Length();
            var arms = new[] { Joint.FrontLeftLower, Joint.FrontRightLower };
            float near = arms.Min(a => Shield(light, a)), before = arms.Min(a => Shield(dark, a));
            Assert.True(near < 0.42f && before > 0.6f, $"Arm vor den Augen: {near:0.00} statt {before:0.00} entfernt");
            var arm = arms.MinBy(a => Shield(light, a));
            Assert.True(Middle(light, Of(arm)).Z < Middle(light, Eyes).Z, "der Arm ist vor den Augen, nicht dahinter");
            Assert.True(Left.Concat(Right).All(i => (light[i] - dark[i]).Length() < 0.01f) && light.Min(p => p.Y) > -0.03f, "Füße bleiben am Boden stehen");
            for (int i = 1; i <= 100; i++)
            {
                float jump = At(i / 100f).Zip(At((i - 1) / 100f)).Max(x => (x.First - x.Second).Length());
                Assert.True(jump < 0.05f, $"Sprung um {jump:0.00} bei Licht {i / 100f:0.00}");
            }
            Assert.True(At(1, 1).Zip(light).All(x => (x.First - x.Second).Length() < 1e-4f), "im hellen Licht denkt er nicht an Kampf");
        }
    }

    /// <summary>Ein Treffer reißt den Kopf herum, die Füße bleiben am Boden.</summary>
    [Test]
    public static void FlinchesWithoutSlipping()
    {
        var pose = new AnimalPose();
        Vector3[] At(float t)
        {
            AnimalMotion.Set(pose, Mud.Gait, 0, 0, 0, 3, 0, 1);
            AnimalMotion.Flinch(pose, Mud.Gait, t, 1);
            return Mud.Posed(pose).Positions;
        }
        var (still, hit) = (At(0), At(0.09f));
        Assert.True((Middle(hit, Eyes) - Middle(still, Eyes)).Length() > 0.05f, "der Kopf zuckt");
        Assert.True(Left.Concat(Right).All(i => (hit[i] - still[i]).Length() < 0.005f), "die Füße stehen");
        Assert.True((Middle(At(AnimalMotion.FlinchSeconds), Eyes) - Middle(still, Eyes)).Length() < 1e-4f, "danach wieder ruhig");
    }

    /// <summary>Tod: beginnt im Stehen, sinkt nur noch und endet als flache, breite Pfütze mit geschlossenen Augen.</summary>
    [Test]
    public static void MeltsIntoAPuddle()
    {
        var pose = new AnimalPose();
        Vector3[] At(float p)
        {
            float roll = AnimalMotion.Fall(pose, Mud.Gait, p);
            Assert.True(roll == 0, "er kippt nicht um");
            return [.. Mud.Posed(pose).Positions.Select(x => x * pose.Squash)];
        }
        AnimalMotion.Set(pose, Mud.Gait, 0, 0, 0, 3);
        var still = Mud.Posed(pose).Positions;
        var trunk = Of(Joint.Body);
        Assert.True((Middle(At(0), trunk) - Middle(still, trunk)).Length() < 0.05f, "beginnt im Stehen");
        float last = 9, deep = 0;
        for (int i = 0; i <= 50; i++)
        {
            var at = At(i / 50f);
            float y = Middle(at, trunk).Y;
            Assert.True(y < last + 0.03f, $"steigt bei {i * 2} % wieder ({y:0.00} nach {last:0.00})");
            last = y;
            deep = MathF.Min(deep, at.Min(p => p.Y));
        }
        var end = At(1);
        float Width(Vector3[] at) => at.Max(p => p.X) - at.Min(p => p.X);
        Assert.True(end.Max(p => p.Y) < 0.16f && Width(end) > Width(still) * 1.4f, $"Pfütze {end.Max(p => p.Y):0.00} hoch, {Width(end):0.00} breit");
        Assert.True(deep > -0.12f, $"taucht {deep:0.00} in den Boden");
        Assert.True(pose.Blink == 1, "die Augen sind zu");
        AnimalMotion.Set(pose, Mud.Gait, 0, 0, 0, 3);
        Assert.True(pose.Squash == Vector3.One, "wer lebt, ist nicht gestaucht");
    }
}
