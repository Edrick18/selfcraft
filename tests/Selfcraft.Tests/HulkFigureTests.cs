using System.Numerics;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;

namespace Selfcraft.Tests;

/// <summary>Erzrücken: geschlossener Körper, Maße, schwerer Schritt ohne Rutschen, Aufbäumen und Stampfen, Schutz vor Licht, Zusammenbruch zum Haufen.</summary>
public static class HulkFigureTests
{
    private static readonly Figure F = AnimalFigures.Of(EntityKind.Hulk)!;
    private static readonly CreatureDef Def = Creatures.Get(EntityKind.Hulk);

    /// <summary>Vorn links und rechts, hinten links und rechts.</summary>
    private static readonly Joint[] Feet = [Joint.FrontLeftFoot, Joint.FrontRightFoot, Joint.BackLeftFoot, Joint.BackRightFoot];

    /// <summary>Die Brocken des Grats.</summary>
    private static readonly Joint[] Ridge = [Joint.MidLeft, Joint.MidRight, Joint.MidLeftFoot, Joint.Tail];

    /// <summary>Wo die vier Fußgelenke in dieser Haltung sind.</summary>
    private static Vector3[] FeetIn(AnimalPose pose)
    {
        var m = F.Matrices(pose);
        return [.. Feet.Select(j => Vector3.Transform(F.Joints[F.IndexOf(j)].Pivot, m[F.IndexOf(j)]))];
    }

    private static int[] Of(params Joint[] joints) => [.. Enumerable.Range(0, F.Positions.Length).Where(i => joints.Contains(F.Parts[i]))];

    private static Vector3 Middle(Vector3[] at, params Joint[] joints) => Of(joints) is var all ? all.Aggregate(Vector3.Zero, (s, i) => s + at[i]) / all.Length : default;

    private static float Apart(Vector3[] a, Vector3[] b) => a.Zip(b).Max(x => (x.First - x.Second).Length());

    /// <summary>Tiefster Punkt und woran er hängt.</summary>
    private static (float Y, Joint Part) Deepest(Vector3[] at)
    {
        int i = Enumerable.Range(0, at.Length).MinBy(k => at[k].Y);
        return (at[i].Y, F.Parts[i]);
    }

    /// <summary>Jede Kante gehört zu genau zwei Flächen, alle zeigen nach außen, keine zwei liegen flimmernd in einer Ebene.</summary>
    [Test]
    public static void HulkIsClosedAndFacesOutwards()
    {
        static (int, int, int) Key(Vector3 p) => ((int)MathF.Round(p.X * 20000), (int)MathF.Round(p.Y * 20000), (int)MathF.Round(p.Z * 20000));
        var edges = new Dictionary<((int, int, int), (int, int, int)), int>();
        int inward = 0;
        for (int t = 0; t < F.Indices.Length; t += 3)
        {
            int[] c = [F.Indices[t], F.Indices[t + 1], F.Indices[t + 2]];
            var flat = Vector3.Cross(F.Positions[c[1]] - F.Positions[c[0]], F.Positions[c[2]] - F.Positions[c[0]]);
            if (Vector3.Dot(flat, F.Normals[c[0]]) > 0) inward++;
            for (int k = 0; k < 3; k++)
            {
                var (a, b) = (Key(F.Positions[c[k]]), Key(F.Positions[c[(k + 1) % 3]]));
                var edge = a.CompareTo(b) < 0 ? (a, b) : (b, a);
                edges[edge] = edges.GetValueOrDefault(edge) + 1;
            }
        }
        Assert.True(edges.All(e => e.Value % 2 == 0), $"{edges.Count(e => e.Value % 2 != 0)} offene Kanten von {edges.Count}");
        Assert.True(inward == 0, $"{inward} Dreiecke zeigen nach innen");
        Assert.True(F.Indices.Length / 3 is > 150 and <= 3400, $"{F.Indices.Length / 3} Dreiecke");
        var worst = AnimalFigureTests.WorstSharedPlane(F, F.Positions);
        Assert.True(worst.Area < 0.0006f, $"zwei Flächen in einer Ebene ({worst.Area:0.0000} Blöcke²): {worst.Where}");
    }

    /// <summary>
    /// Der Leib passt zu dem, was der Server trifft, vorn höher als hinten; alle vier Füße stehen am Boden, die Augen liegen tief unter der Stirn und
    /// leuchten, die Spalten schimmern nur.
    /// </summary>
    [Test]
    public static void HulkStandsOnFourLegsAndMatchesItsBody()
    {
        foreach (var foot in Feet)
            Assert.True(Of(foot).Min(i => F.Positions[i].Y) is > -0.015f and < 0.015f, $"{foot} steht auf {Of(foot).Min(i => F.Positions[i].Y):0.000}");
        Assert.True(Deepest(F.Positions).Y > -0.015f, "nichts im Boden");
        float wide = F.Positions.Max(p => MathF.Abs(p.X)), top = F.Positions.Max(p => p.Y);
        Assert.True(wide >= Def.HalfWidth && wide <= Def.HalfWidth * 1.2, $"{wide:0.00} halb breit, Körper auf dem Server {Def.HalfWidth:0.00}");
        Assert.True(top >= Def.Height && top <= Def.Height * 1.25, $"mit Grat {top:0.00} hoch, Körper auf dem Server {Def.Height:0.00}");
        float front = Of(Joint.WingLeft, Joint.Body).Max(i => F.Positions[i].Y), back = Of(Joint.MidRightFoot).Max(i => F.Positions[i].Y);
        Assert.True(front > back + 0.2f, $"vorn {front:0.00}, hinten {back:0.00} hoch");
        var (eyes, brow) = (Middle(F.Positions, Joint.Eyes), Of(Joint.Neck).Min(i => F.Positions[i].Z));
        Assert.True(eyes.Y < Def.Height * 0.55 && brow < eyes.Z - 0.1f, $"Augen {eyes.Y:0.00} hoch, die Stirn ragt {eyes.Z - brow:0.00} darüber hinaus");
        Assert.True(Of(Joint.Eyes).All(i => F.Glow[i] == 1) && F.Glow.Any(g => g is > 0 and < 0.5f) && F.Glow.Count(g => g > 0) < F.Glow.Length / 8, "Augen leuchten, Spalten schimmern");
    }

    /// <summary>
    /// Im Gehen und Rennen, auch auf der Flucht aus dem Licht, wandert ein stehender Fuß genau so schnell unter dem Leib nach hinten, wie der
    /// Erzrücken läuft; nichts taucht in den Boden, und immer tragen mindestens drei Füße.
    /// </summary>
    [Test]
    public static void TrudgingFeetDoNotSlide()
    {
        const int Steps = 120;
        var pose = new AnimalPose();
        foreach (double speed in new[] { Def.WalkSpeed, 1.8, Def.RunSpeed })
        foreach (float pain in new[] { 0f, 1f })
        {
            float stride = AnimalMotion.StrideAt(F.Gait, speed), worst = 0, high = 0;
            (float Y, Joint Part) deep = (0, Joint.Body);
            int standing = 0, fewest = 4;
            Vector3[]? before = null;
            for (int i = 0; i <= Steps; i++)
            {
                AnimalMotion.Set(pose, F.Gait, i / (double)Steps, speed, i * 0.01, 5, 0, 0, pain);
                if (Deepest(F.Posed(pose).Positions) is var d && d.Y < deep.Y) deep = d;
                var at = FeetIn(pose);
                bool Down(Vector3[] feet, int k) => feet[k].Y < F.Gait.At(Feet[k]).Y + 0.0005f;
                fewest = Math.Min(fewest, Enumerable.Range(0, 4).Count(k => Down(at, k)));
                for (int k = 0; k < 4; k++)
                {
                    high = MathF.Max(high, at[k].Y - F.Gait.At(Feet[k]).Y);
                    if (before is null || !Down(at, k) || !Down(before, k)) continue;
                    standing++;
                    worst = MathF.Max(worst, MathF.Max(MathF.Abs((at[k].Z - before[k].Z) * Steps - stride) / stride, MathF.Abs(at[k].X - before[k].X) * Steps / stride));
                }
                before = at;
            }
            string who = $"Tempo {speed:0.0}, Licht {pain}";
            Assert.True(standing > 4 * Steps * AnimalMotion.HulkDuty * 0.9f, $"{who}: Füße stehen {standing / (4f * Steps):0.00} der Zeit");
            Assert.True(worst < 0.03f, $"{who}: größtes Rutschen {worst:0.000}");
            Assert.True(deep.Y > -0.02f, $"{who}: {deep.Part} {deep.Y:0.000} im Boden");
            Assert.True(fewest >= 3 && high > 0.08f, $"{who}: mindestens {fewest} Füße am Boden, höchster Schritt {high:0.00}");
        }
    }

    /// <summary>Stehend atmet er, sieht sich um und scharrt ab und zu mit einem Vorderfuß; die anderen drei stehen still. Kampfbereit senkt er Stirn und Vorderleib.</summary>
    [Test]
    public static void StandingHulkIsCalm()
    {
        var pose = new AnimalPose();
        float look = 0, up = 0, drag = 0, still = 0, jump = 0;
        var ridge = new List<float>();
        Vector3[]? before = null;
        for (double t = 0; t < 40; t += 0.05)
        {
            AnimalMotion.Set(pose, F.Gait, 0.3, 0, t, 4);
            var (at, feet) = (F.Posed(pose).Positions, FeetIn(pose));
            for (int k = 1; k < 4; k++) still = MathF.Max(still, (feet[k] - F.Gait.At(Feet[k])).Length());
            var scrape = feet[0] - F.Gait.At(Feet[0]);
            (up, drag) = (MathF.Max(up, scrape.Y), MathF.Max(drag, MathF.Abs(scrape.Z)));
            look = MathF.Max(look, MathF.Abs(pose[Joint.Neck].Y));
            ridge.Add(Middle(at, Ridge).Y);
            if (before is not null) jump = MathF.Max(jump, Apart(at, before));
            before = at;
            Assert.True(Deepest(at).Y > -0.015f, $"nichts im Boden ({t:0.0} s)");
        }
        Assert.True(still < 0.002f, $"drei Füße stehen, größter Versatz {still:0.000}");
        Assert.True(up is > 0.03f and < 0.1f && drag is > 0.08f and < 0.25f && look > 0.15f, $"scharrt {up:0.00} hoch und {drag:0.00} weit, sieht sich um {look:0.00}");
        Assert.True(ridge.Max() - ridge.Min() is > 0.008f and < 0.05f, $"der Grat hebt sich um {ridge.Max() - ridge.Min():0.000}");
        Assert.True(jump < 0.06f, $"ruhig: größter Ruck {jump:0.000} in 0,05 s");

        Vector3[] At(float alert)
        {
            AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 4, 0, alert);
            return F.Posed(pose).Positions;
        }
        float Brow(Vector3[] at) => Of(Joint.Neck).Min(i => at[i].Y);
        float drop = Brow(At(0)) - Brow(At(1));
        Assert.True(drop > 0.1f && FeetIn(pose).Zip(Feet).All(x => (x.First - F.Gait.At(x.Second)).Length() < 0.002f), $"kampfbereit senkt sich die Stirn um {drop:0.00}, alle Füße stehen");
    }

    /// <summary>
    /// Stampfen: Beim langen Ausholen steht er hoch aufgerichtet, beide Vorderfüße weit über dem Boden. Genau bei <see cref="AnimalMotion.QuakeLead"/>
    /// sind sie wieder unten, der Leib staucht sich darüber; hinten rutscht nichts, und er kommt ohne Ruck zurück in den Stand.
    /// </summary>
    [Test]
    public static void HulkRearsUpAndStomps()
    {
        var pose = new AnimalPose();
        Vector3[] At(float t, int side, double speed = 0, double phase = 0)
        {
            AnimalMotion.Set(pose, F.Gait, phase, speed, 0, 3, 0, 1);
            AnimalMotion.Strike(pose, F.Gait, t, side);
            return F.Posed(pose).Positions;
        }
        Assert.True(F.Gait.Strike == StrikeKind.Quake && AnimalMotion.TimesOf(F.Gait.Strike).Lead == AnimalMotion.QuakeLead, "stampft");
        foreach (int side in new[] { -1, 1 })
        {
            var stand = At(0, side);
            var still = FeetIn(pose);
            float slide = 0, jump = 0, warned = 0;
            (float Y, Joint Part) deep = (0, Joint.Body);
            var before = stand;
            for (float t = 0; t < AnimalMotion.QuakeSeconds; t += 0.01f)
            {
                var at = At(t, side);
                var feet = FeetIn(pose);
                for (int k = t < AnimalMotion.QuakeLead ? 2 : 0; k < 4; k++) slide = MathF.Max(slide, (feet[k] - still[k]).Length());
                if (feet[0].Y > 0.45f && feet[1].Y > 0.45f) warned += 0.01f;
                if (Deepest(at) is var d && d.Y < deep.Y) deep = d;
                if (t > AnimalMotion.QuakeLead + 0.2f) jump = MathF.Max(jump, Apart(at, before));
                before = at;
            }
            var top = At(0.55f, side);
            var up = FeetIn(pose);
            Assert.True(up[0].Y > 0.7f && up[1].Y > 0.7f, $"Seite {side}: Vorderfüße {up[0].Y:0.00} und {up[1].Y:0.00} hoch");
            Assert.True(warned > 0.35f, $"Seite {side}: die Warnung steht {warned:0.00} s");
            Assert.True(Middle(top, Joint.Eyes).Y > Middle(stand, Joint.Eyes).Y + 0.6f && top.Max(p => p.Y) > 1.95f, $"Seite {side}: Augen auf {Middle(top, Joint.Eyes).Y:0.00}, {top.Max(p => p.Y):0.00} hoch aufgerichtet");
            At(AnimalMotion.QuakeLead - 0.04f, side);
            Assert.True(FeetIn(pose)[0].Y > still[0].Y + 0.1f, $"Seite {side}: kurz vorher noch in der Luft");
            At(AnimalMotion.QuakeLead, side);
            Assert.True(FeetIn(pose).Zip(still).All(x => (x.First - x.Second).Length() < 0.004f), $"Seite {side}: beim Aufschlag stehen die Füße");
            float crush = Middle(stand, Joint.Body).Y - Middle(At(AnimalMotion.QuakeLead + 0.1f, side), Joint.Body).Y;
            Assert.True(crush > 0.08f, $"Seite {side}: der Leib staucht sich um {crush:0.00}");
            Assert.True(slide < 0.004f, $"Seite {side}: Füße rutschen {slide:0.000}");
            Assert.True(deep.Y > -0.03f, $"Seite {side}: {deep.Part} {deep.Y:0.000} im Boden");
            Assert.True(jump < 0.03f && Apart(At(AnimalMotion.QuakeSeconds - 0.02f, side), stand) < 0.01f, $"Seite {side}: ohne Ruck zurück, größter Sprung {jump:0.000} in 0,01 s");
        }
        // Er bleibt dafür mitten im Lauf stehen: Auch dabei drückt nichts in den Boden
        for (int start = 0; start < 20; start++)
        {
            double phase = start / 20.0;
            for (float t = 0.02f; t < AnimalMotion.QuakeSeconds; t += 0.02f)
            {
                double speed = Def.RunSpeed * Math.Exp(-9 * t);
                phase += AnimalMotion.Advance(F.Gait, speed, 0.02);
                var (y, part) = Deepest(At(t, 1, speed, phase));
                Assert.True(y > -0.03f, $"aus dem Lauf (Umlauf {start / 20f:0.00}, {t:0.00} s): {part} {y:0.000} im Boden");
            }
        }
    }

    /// <summary>
    /// Im Licht kauert er sich hin, zieht den Kopf unter die Stirn und kneift die Augen zu; die Füße bleiben stehen. Je heller, desto mehr, ohne
    /// Sprung. Kampfbereit ist er dann nicht.
    /// </summary>
    [Test]
    public static void LightMakesTheHulkCower()
    {
        var pose = new AnimalPose();
        foreach (int seed in new[] { 4, 5 })
        {
            Vector3[] At(float pain, float alert = 0)
            {
                AnimalMotion.Set(pose, F.Gait, 0, 0, 1, seed, 0, alert, pain);
                return F.Posed(pose).Positions;
            }
            var dark = At(0);
            var (before, feet) = (dark, FeetIn(pose));
            float jump = 0;
            for (int i = 1; i <= 50; i++)
            {
                var at = At(i / 50f);
                jump = MathF.Max(jump, Apart(at, before));
                before = at;
                Assert.True(Deepest(at).Y > -0.015f, $"bei {i * 2} % Licht {Deepest(at)} im Boden");
                var now = FeetIn(pose);
                for (int k = 0; k < 4; k++)
                    if (k != (seed & 1)) Assert.True((now[k] - feet[k]).Length() < 0.002f, $"{Feet[k]} steht bei {i * 2} % Licht"); // der andere scharrt gerade noch
            }
            Assert.True(jump < 0.03f, $"stufenlos: größter Sprung {jump:0.000}");
            Assert.True(FeetIn(pose).Zip(Feet).All(x => (x.First - F.Gait.At(x.Second)).Length() < 0.002f), "im hellen Licht stehen alle vier Füße an ihrem Platz");
            Assert.True(before.Max(p => p.Y) < dark.Max(p => p.Y) - 0.18f, $"duckt sich von {dark.Max(p => p.Y):0.00} auf {before.Max(p => p.Y):0.00}");
            float Hidden(Vector3[] at) => Middle(at, Joint.Eyes).Z - Of(Joint.Neck).Min(i => at[i].Z);
            Assert.True(Hidden(before) > Hidden(dark) + 0.08f && pose.Blink is >= 0.7f and < 1, $"Augen {Hidden(before):0.00} statt {Hidden(dark):0.00} unter der Stirn, zu {pose.Blink:0.00}");
            Assert.True(Apart(At(1, 1), before) < 1e-4f, "im hellen Licht zählt die Kampfhaltung nicht");
        }
    }

    /// <summary>Unter einem Treffer zuckt er, ohne dass ein Fuß vom Fleck kommt.</summary>
    [Test]
    public static void HitHulkKeepsItsFeet()
    {
        var pose = new AnimalPose();
        foreach (float alert in new[] { 0f, 1f })
        {
            float moved = 0;
            for (float t = 0; t <= AnimalMotion.FlinchSeconds; t += 0.02f)
            {
                AnimalMotion.Set(pose, F.Gait, 0, 0, 0, 3, 0, alert);
                var (feet, eyes) = (FeetIn(pose), Middle(F.Posed(pose).Positions, Joint.Eyes));
                AnimalMotion.Flinch(pose, F.Gait, t, 1);
                Assert.True(FeetIn(pose).Zip(feet).All(x => (x.First - x.Second).Length() < 0.004f), $"Füße stehen nach {t:0.00} s");
                Assert.True(Deepest(F.Posed(pose).Positions).Y > -0.02f, $"nichts im Boden nach {t:0.00} s");
                moved = MathF.Max(moved, (Middle(F.Posed(pose).Positions, Joint.Eyes) - eyes).Length());
            }
            Assert.True(moved > 0.05f, $"der Kopf zuckt {moved:0.00}");
        }
    }

    /// <summary>
    /// Tod: Er beginnt im Stand, die Beine geben nacheinander nach, der Leib schlägt auf, und der Rücken bricht auseinander. Übrig bleibt ein
    /// niedriger, breiter Haufen; nur der Kern versinkt ganz.
    /// </summary>
    [Test]
    public static void DyingHulkCollapsesIntoAHeap()
    {
        var pose = new AnimalPose();
        Vector3[] At(float p)
        {
            Assert.True(AnimalMotion.Fall(pose, F.Gait, p) == 0, "er kippt nicht zur Seite");
            return F.Posed(pose).Positions;
        }
        Assert.True(Apart(At(0), F.Positions) < 0.002f && pose.Blink == 0, "beginnt im Stand");
        Assert.True(AnimalMotion.FallSeconds(F.Gait, 1) is > 1 and < 1.5f, "schwer, aber nicht langsam");
        float jump = 0, lean = 0;
        var before = At(0);
        for (int i = 1; i <= 72; i++)
        {
            var at = At(i / 72f);
            jump = MathF.Max(jump, Apart(at, before));
            lean = MathF.Max(lean, MathF.Abs(pose[Joint.Body].Z));
            if (i == 14) Assert.True(Middle(at, Joint.FrontLeft).Y < Middle(at, Joint.FrontRight).Y - 0.05f, "vorn links gibt zuerst nach");
            before = at;
        }
        Assert.True(jump < 0.15f && lean < 0.3f, $"größter Ruck {jump:0.00} Blöcke in einem Sechzigstel, Neigung {lean:0.00}");
        var end = At(1);
        Assert.True(end.Max(p => p.Y) < 0.7f && end.Max(p => p.Y) > 0.35f, $"der Haufen ist {end.Max(p => p.Y):0.00} hoch");
        Assert.True(Of(Joint.Body).Max(i => end[i].Y) < 0.05f, "vom Kern mit seinem Licht ist nichts mehr zu sehen");
        float Wide(Vector3[] at) => at.Max(p => p.X) - at.Min(p => p.X);
        Assert.True(Wide(end) > Wide(F.Positions) + 0.6f, $"{Wide(end):0.00} breit, vorher {Wide(F.Positions):0.00}");
        foreach (var part in F.Parts.Distinct().Where(j => j != Joint.Body))
            Assert.True(Of(part) is var all && all.Max(i => end[i].Y) > 0.02f && all.Min(i => end[i].Y) is > -0.5f and < 0.35f, $"{part} liegt am Boden: {all.Min(i => end[i].Y):0.00} bis {all.Max(i => end[i].Y):0.00}");
        Assert.True(pose.Blink == 1, "die Augen sind zu");
    }
}
