using System.Numerics;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;

namespace Selfcraft.Tests;

/// <summary>Klüftling: sechs Füße am Boden, Krabbeln ohne Rutschen, Hieb mit den Sicheln, Zerfall in Platten.</summary>
public static class CrawlerFigureTests
{
    private static readonly Figure F = AnimalFigures.Of(EntityKind.Crawler)!;

    private static readonly Joint[] Feet = [Joint.FrontLeftFoot, Joint.FrontRightFoot, Joint.MidLeftFoot, Joint.MidRightFoot, Joint.BackLeftFoot, Joint.BackRightFoot];

    /// <summary>Wo die sechs Fußspitzen in dieser Haltung sind.</summary>
    private static Vector3[] FeetIn(AnimalPose pose)
    {
        var m = F.Matrices(pose);
        return [.. Feet.Select(j => Vector3.Transform(F.Joints[F.IndexOf(j)].Pivot, m[F.IndexOf(j)]))];
    }

    private static float Lowest(AnimalPose pose) => F.Posed(pose).Positions.Min(p => p.Y);

    private static IEnumerable<int> Of(params Joint[] joints) => Enumerable.Range(0, F.Positions.Length).Where(i => joints.Contains(F.Parts[i]));

    /// <summary>Der Rumpf passt zu dem, was der Server trifft, alle sechs Beine reichen zum Boden, die drei Augen leuchten.</summary>
    [Test]
    public static void CrawlerStandsOnSixLegsAndMatchesItsBody()
    {
        var def = Creatures.Get(EntityKind.Crawler);
        Assert.True(F.Positions.Min(p => p.Y) is > -0.015f and < 0.015f, $"tiefster Punkt {F.Positions.Min(p => p.Y):0.000}");
        foreach (var foot in Feet)
        {
            var (tip, hip, knee) = (F.Gait.At(foot), F.Gait.At(foot switch { >= Joint.MidLeftFoot => foot - 4, _ => foot - 8 }), F.Gait.At(foot >= Joint.MidLeftFoot ? foot - 2 : foot - 4));
            Assert.True(tip.Y == 0, $"{foot} steht am Boden");
            // nur in einer senkrechten Ebene beugt sich das Bein richtig
            Assert.True(MathF.Abs(Vector3.Cross(knee - hip, tip - hip).Y) < 1e-4f, $"{foot}: Hüfte, Knie und Fuß liegen in einer senkrechten Ebene");
            float low = F.Positions.Where(p => new Vector2(p.X - tip.X, p.Z - tip.Z).Length() < 0.06f).Min(p => p.Y);
            Assert.True(low is > -0.015f and < 0.015f, $"{foot}: die Spitze endet bei {low:0.000}");
        }
        var shell = Of(Joint.Body, Joint.WingLeft, Joint.WingRight, Joint.Tail).Select(i => F.Positions[i]).ToList();
        float wide = shell.Max(p => MathF.Abs(p.X)), top = shell.Max(p => p.Y);
        Assert.True(wide >= def.HalfWidth * 0.8 && wide <= def.HalfWidth * 1.2, $"Panzer {wide:0.00} halb breit, Körper auf dem Server {def.HalfWidth:0.00}");
        Assert.True(top >= def.Height * 0.8 && top <= def.Height * 1.2, $"Rücken {top:0.00} hoch, Körper auf dem Server {def.Height:0.00}");
        Assert.True(F.Positions.Max(p => MathF.Abs(p.X)) < 0.8f, "die Beine greifen nicht zu weit aus");
        Assert.True(Of(Joint.Eyes).Count() == 3 * 24 && Of(Joint.Eyes).All(i => F.Glow[i] == 1), "drei leuchtende Augen");
        Assert.True(F.Glow.Any(g => g is > 0 and < 0.5f) && F.Glow.Count(g => g > 0) < F.Glow.Length / 8, "die Spalte schimmert nur schwach");
    }

    /// <summary>
    /// Im Gehen und Rennen wandert ein stehender Fuß genau so schnell unter dem Körper nach hinten, wie der Klüftling läuft, und kein Teil taucht in
    /// den Boden. Im Gehen stehen immer mindestens drei Füße.
    /// </summary>
    [Test]
    public static void CrawlingFeetDoNotSlide()
    {
        const int Steps = 120;
        var pose = new AnimalPose();
        var def = Creatures.Get(EntityKind.Crawler);
        foreach (double speed in new[] { def.WalkSpeed, 3.6, def.RunSpeed })
        {
            float stride = AnimalMotion.StrideAt(F.Gait, speed), worst = 0, deep = 0;
            int standing = 0, fewest = 6;
            Vector3[]? before = null;
            for (int i = 0; i <= Steps; i++)
            {
                AnimalMotion.Set(pose, F.Gait, i / (double)Steps, speed, i * 0.01, 5);
                deep = MathF.Min(deep, Lowest(pose));
                var at = FeetIn(pose);
                fewest = Math.Min(fewest, at.Count(p => p.Y < 0.004f));
                for (int k = 0; k < at.Length && before is not null; k++)
                {
                    if (at[k].Y > 0.0005f || before[k].Y > 0.0005f) continue;
                    standing++;
                    worst = MathF.Max(worst, MathF.Max(MathF.Abs((at[k].Z - before[k].Z) * Steps - stride) / stride, MathF.Abs(at[k].X - before[k].X) * Steps / stride));
                }
                before = at;
            }
            float duty = AnimalMotion.CrawlerDuty(AnimalMotion.Run(speed));
            Assert.True(standing > 6 * Steps * duty * 0.9f, $"bei {speed:0.0}: Füße stehen {standing / (6f * Steps):0.00} der Zeit statt {duty:0.00}");
            Assert.True(worst < 0.03f, $"bei {speed:0.0}: größtes Rutschen {worst:0.000}");
            Assert.True(deep > -0.015f, $"bei {speed:0.0}: {deep:0.000} im Boden");
            if (speed == def.WalkSpeed) Assert.True(fewest >= 3, $"bei {speed:0.0}: nur {fewest} Füße am Boden");
        }
    }

    /// <summary>Stehend bleiben fünf Füße still, ein vorderer tippt ab und zu auf; der Kopf sieht sich um, kampfbereit öffnen sich die Zangen.</summary>
    [Test]
    public static void StandingCrawlerIsCalm()
    {
        var pose = new AnimalPose();
        float look = 0, tap = 0;
        for (double t = 0; t < 60; t += 0.05)
        {
            AnimalMotion.Set(pose, F.Gait, 0.3, 0, t, 4);
            var at = FeetIn(pose);
            for (int k = 0; k < Feet.Length; k++)
                if (k != 0) Assert.True((at[k] - F.Gait.At(Feet[k])).Length() < 0.002f, $"{Feet[k]} steht still ({t:0.0} s)");
            tap = MathF.Max(tap, at[0].Y);
            look = MathF.Max(look, MathF.Abs(pose[Joint.Neck].Y));
            Assert.True(Lowest(pose) > -0.015f, $"nichts im Boden ({t:0.0} s)");
        }
        Assert.True(look > 0.15f && tap is > 0.05f and < 0.15f, $"umsehen {look:0.00}, auftippen {tap:0.00}");
        AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 4, 0, 1);
        Assert.True(pose[Joint.EarLeft].Y > 0.2f && pose[Joint.EarRight].Y < -0.2f && pose[Joint.Body].X > 0.08f, "kampfbereit: Zangen offen, vorn angehoben");
        Assert.True(FeetIn(pose).Zip(Feet).All(x => (x.First - F.Gait.At(x.Second)).Length() < 0.002f), "kampfbereit stehen alle Füße");
    }

    /// <summary>Hieb: Beide Sicheln gehen erst hoch über den Rücken und treffen dann weit vorn; Mitte und hinten stehen, danach ist alles wie vorher.</summary>
    [Test]
    public static void CrawlerHacksForwardWithBothSickles()
    {
        var pose = new AnimalPose();
        Vector3[] At(float t, int side, double phase = 0, double speed = 0)
        {
            AnimalMotion.Set(pose, F.Gait, phase, speed, 0, 3, 0, 1);
            AnimalMotion.Strike(pose, F.Gait, t, side);
            return FeetIn(pose);
        }
        Assert.True(F.Gait.Strike == StrikeKind.Hack && Creatures.Get(EntityKind.Crawler).Damage > 0, "greift mit den Sicheln an");
        foreach (int side in new[] { -1, 1 })
        {
            var still = At(0, side);
            var (up, hit) = (At(0.14f, side), At(AnimalMotion.StrikeLead, side));
            for (int k = 0; k < 2; k++)
            {
                Assert.True(up[k].Y > 0.6f, $"Seite {side}: {Feet[k]} holt nur bis {up[k].Y:0.00} aus");
                Assert.True(still[k].Z - hit[k].Z > 0.25f && hit[k].Y < 0.2f, $"Seite {side}: {Feet[k]} trifft {still[k].Z - hit[k].Z:0.00} weiter vorn in Höhe {hit[k].Y:0.00}");
            }
            for (float t = 0; t < AnimalMotion.StrikeSeconds; t += 0.02f)
            {
                var at = At(t, side);
                Assert.True(Lowest(pose) > -0.02f, $"Seite {side}: nach {t:0.00} s {Lowest(pose):0.000} im Boden");
                for (int k = 2; k < Feet.Length; k++) Assert.True((at[k] - still[k]).Length() < 0.004f, $"Seite {side}: {Feet[k]} rutscht um {(at[k] - still[k]).Length():0.000}");
            }
            AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 3, 0, 1);
            var rest = F.Posed(pose).Positions;
            AnimalMotion.Strike(pose, F.Gait, AnimalMotion.StrikeSeconds - 0.06f, side);
            float left = rest.Zip(F.Posed(pose).Positions).Max(x => (x.First - x.Second).Length());
            Assert.True(left < 0.02f, $"Seite {side}: ohne Ruck zurück ({left:0.000})");
        }
        // im Laufen zuschlagen drückt nichts in den Boden
        for (int i = 0; i < 40; i++)
        {
            At(0.02f + i * 0.02f, 1, i / 9.0, 5.2);
            Assert.True(Lowest(pose) > -0.03f, $"im Laufen {Lowest(pose):0.000} im Boden");
        }
    }

    /// <summary>
    /// Im Licht duckt er sich an den Boden, kneift die Augen zu und hält eine Sichel vor den Kopf; die anderen fünf Füße stehen. Je heller, desto
    /// mehr, ohne Sprung. Auf der Flucht laufen die Beine normal, er duckt sich nur. Kampfbereit ist er im Licht nicht.
    /// </summary>
    [Test]
    public static void LightMakesTheCrawlerCower()
    {
        var pose = new AnimalPose();
        float Top(Vector3[] at) => Of(Joint.WingLeft, Joint.WingRight).Max(i => at[i].Y);
        foreach (int seed in new[] { 4, 5 })
        {
            int guard = seed & 1;
            AnimalMotion.Set(pose, F.Gait, 0, 0, 1, seed);
            var before = F.Posed(pose).Positions;
            float dark = Top(before), jump = 0;
            for (int i = 1; i <= 50; i++)
            {
                AnimalMotion.Set(pose, F.Gait, 0, 0, 1, seed, 0, 0, i / 50f);
                var at = F.Posed(pose).Positions;
                jump = MathF.Max(jump, at.Zip(before).Max(x => (x.First - x.Second).Length()));
                before = at;
                Assert.True(at.Min(p => p.Y) > -0.015f, $"bei {i * 2} % Licht {at.Min(p => p.Y):0.000} im Boden");
                var feet = FeetIn(pose);
                for (int k = 0; k < Feet.Length; k++)
                    if (k != guard) Assert.True(MathF.Abs(feet[k].Y) < 0.002f, $"{Feet[k]} steht bei {i * 2} % Licht");
            }
            Assert.True(jump < 0.06f, $"stufenlos: größter Sprung {jump:0.000}");
            Assert.True(Top(before) < dark - 0.09f, $"duckt sich von {dark:0.00} auf {Top(before):0.00}");
            Assert.True(pose.Blink is >= 0.7f and < 0.9f, $"Augen zu {pose.Blink:0.00}");
            // Die Klinge liegt vor den Augen: näher an der Mitte und weiter vorn als der Kopf
            var eyes = Of(Joint.Eyes).Aggregate(Vector3.Zero, (s, i) => s + before[i]) / Of(Joint.Eyes).Count();
            var shield = Of(guard == 0 ? Joint.FrontLeftLower : Joint.FrontRightLower).Select(i => before[i]).ToList();
            Assert.True(shield.Any(p => MathF.Abs(p.X - eyes.X) < 0.06f && p.Z < eyes.Z && MathF.Abs(p.Y - eyes.Y) < 0.08f), $"Sichel {guard} vor den Augen bei {eyes.Y:0.00} {eyes.Z:0.00}");
            AnimalMotion.Set(pose, F.Gait, 0, 0, 1, seed, 0, 1, 1);
            Assert.True(F.Posed(pose).Positions.Zip(before).All(x => (x.First - x.Second).Length() < 1e-4f), "im hellen Licht zählt die Kampfhaltung nicht");
        }
        for (int i = 0; i < 40; i++)
        {
            AnimalMotion.Set(pose, F.Gait, i / 40.0, 5.2, i * 0.01, 5);
            var (feet, high) = (FeetIn(pose), Top(F.Posed(pose).Positions));
            AnimalMotion.Set(pose, F.Gait, i / 40.0, 5.2, i * 0.01, 5, 0, 0, 1);
            Assert.True(FeetIn(pose).Zip(feet).All(x => (x.First - x.Second).Length() < 0.004f), $"auf der Flucht laufen die Beine normal (Umlauf {i / 40f:0.00})");
            Assert.True(Top(F.Posed(pose).Positions) < high - 0.05f && pose.Blink >= 0.7f && Lowest(pose) > -0.02f, $"auf der Flucht geduckt, tiefster Punkt {Lowest(pose):0.000}");
        }
    }

    /// <summary>Unter einem Treffer zuckt er, ohne dass ein Fuß vom Fleck kommt.</summary>
    [Test]
    public static void HitCrawlerKeepsItsFeet()
    {
        var pose = new AnimalPose();
        float moved = 0;
        for (float t = 0; t <= AnimalMotion.FlinchSeconds; t += 0.02f)
        {
            AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 3, 0, 1);
            var (feet, head) = (FeetIn(pose), pose[Joint.Neck]);
            AnimalMotion.Flinch(pose, F.Gait, t, 1);
            Assert.True(FeetIn(pose).Zip(feet).All(x => (x.First - x.Second).Length() < 0.004f), $"Füße stehen nach {t:0.00} s");
            Assert.True(Lowest(pose) > -0.02f, $"nichts im Boden nach {t:0.00} s");
            moved = MathF.Max(moved, (pose[Joint.Neck] - head).Length());
        }
        Assert.True(moved > 0.2f, $"der Kopf ruckt {moved:0.00}");
    }

    /// <summary>Tod: Er beginnt im Stehen, der Leib schlägt auf, Platten und Glieder liegen am Ende auseinander flach am Boden, die Augen sind zu.</summary>
    [Test]
    public static void DyingCrawlerFallsApart()
    {
        var pose = new AnimalPose();
        Vector3[] At(float p)
        {
            Assert.True(AnimalMotion.Fall(pose, F.Gait, p) == 0, "er kippt nicht zur Seite");
            return F.Posed(pose).Positions;
        }
        Assert.True(At(0).Zip(F.Positions).All(x => (x.First - x.Second).Length() < 0.002f) && pose.Blink == 0, "beginnt im Stehen");
        float jump = 0;
        var deep = new SortedDictionary<Joint, float>();
        var before = At(0);
        for (int i = 1; i <= 60; i++)
        {
            var at = At(i / 60f);
            for (int k = 0; k < at.Length; k++)
                if (at[k].Y < MathF.Min(F.Parts[k] == Joint.Body ? -0.14f : -0.05f, deep.GetValueOrDefault(F.Parts[k]))) deep[F.Parts[k]] = at[k].Y;
            jump = MathF.Max(jump, at.Zip(before).Max(x => (x.First - x.Second).Length()));
            before = at;
        }
        Assert.True(deep.Count == 0, $"im Boden: {string.Join(", ", deep.Select(d => $"{d.Key} {d.Value:0.000}"))}");
        Assert.True(jump < 0.12f, $"größter Ruck {jump:0.00} Blöcke in einem Sechzigstel");
        float Gap(Vector3[] at) => Of(Joint.WingRight).Min(i => at[i].X) - Of(Joint.WingLeft).Max(i => at[i].X);
        var end = At(1);
        Assert.True(Gap(end) > Gap(F.Positions) + 0.15f, $"die Hälften liegen {Gap(end):0.00} auseinander, vorher {Gap(F.Positions):0.00}");
        float high = end.Max(p => p.Y);
        Assert.True(high < 0.45f && end.Average(p => p.Y) < F.Positions.Average(p => p.Y) * 0.6f, $"liegt flach: höchster Punkt {high:0.00}, Mitte {end.Average(p => p.Y):0.00}");
        Assert.True(pose.Blink == 1, "die Augen sind zu");
    }
}
