using System.Numerics;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;

namespace Selfcraft.Tests;

/// <summary>Die sechs Monster der Gegenden: geschlossene Körper, Gang ohne Rutschen, flüssiges Ausholen, Schutz vor Licht und ein Tod, der flach endet.</summary>
public static class NewMonsterFigureTests
{
    private static readonly EntityKind[] Kinds = [.. NewMonsters.Defs.Select(d => d.Kind)];

    /// <summary>Diese Gelenke ragen über den Körper hinaus, den der Server trifft: Fühler, Kiemen, Schwänze, Zweige und Zungen.</summary>
    private static readonly Joint[] Loose = [Joint.EarLeft, Joint.EarRight, Joint.TailTip, Joint.WingLeft, Joint.WingRight, Joint.Eyes, Joint.Beard];

    private static Figure Of(EntityKind kind) => AnimalFigures.Of(kind)!;

    private static Joint[] Feet(Figure f) => f.Gait.Kind == GaitKind.Duneplow
        ? [Joint.FrontLeftFoot, Joint.FrontRightFoot, Joint.MidLeftFoot, Joint.MidRightFoot, Joint.BackLeftFoot, Joint.BackRightFoot]
        : [Joint.FrontLeftFoot, Joint.FrontRightFoot, Joint.BackLeftFoot, Joint.BackRightFoot];

    private static float Apart(Vector3[] a, Vector3[] b) => a.Zip(b).Max(x => (x.First - x.Second).Length());

    private static Vector3[] At(Figure f, Action<AnimalPose> set)
    {
        var pose = new AnimalPose();
        set(pose);
        return f.Posed(pose).Positions;
    }

    private static void Rest(AnimalPose pose, Figure f) => AnimalMotion.Set(pose, f.Gait, 0, 0, 0, 3);

    private static (float Y, Joint Part) Deepest(Figure f, Vector3[] at)
    {
        int i = Enumerable.Range(0, at.Length).MinBy(k => at[k].Y);
        return (at[i].Y, f.Parts[i]);
    }

    [Test]
    public static void AllSixAreClosedAndFaceOutwards()
    {
        static (int, int, int) Key(Vector3 p) => ((int)MathF.Round(p.X * 20000), (int)MathF.Round(p.Y * 20000), (int)MathF.Round(p.Z * 20000));
        var wrong = new List<string>();
        foreach (var kind in Kinds)
        {
            var f = Of(kind);
            var edges = new Dictionary<((int, int, int), (int, int, int)), int>();
            int inward = 0;
            for (int t = 0; t < f.Indices.Length; t += 3)
            {
                int[] c = [f.Indices[t], f.Indices[t + 1], f.Indices[t + 2]];
                var flat = Vector3.Cross(f.Positions[c[1]] - f.Positions[c[0]], f.Positions[c[2]] - f.Positions[c[0]]);
                if (flat.Length() > 1e-8f && Vector3.Dot(flat, f.Normals[c[0]] + f.Normals[c[1]] + f.Normals[c[2]]) > 0) inward++;
                for (int k = 0; k < 3; k++)
                {
                    var (a, b) = (Key(f.Positions[c[k]]), Key(f.Positions[c[(k + 1) % 3]]));
                    if (a == b) continue;
                    var edge = a.CompareTo(b) < 0 ? (a, b) : (b, a);
                    edges[edge] = edges.GetValueOrDefault(edge) + 1;
                }
            }
            int open = edges.Count(e => e.Value % 2 != 0);
            if (open > 0 || inward > 0) wrong.Add($"{kind}: {open} offene Kanten, {inward} Dreiecke nach innen");
            if (f.Indices.Length / 3 is < 150 or > 3400) wrong.Add($"{kind}: {f.Indices.Length / 3} Dreiecke");
            var shared = AnimalFigureTests.WorstSharedPlane(f, f.Positions);
            if (shared.Area >= 0.0006f) wrong.Add($"{kind}: zwei Flächen in einer Ebene ({shared.Area:0.0000}): {shared.Where}");
        }
        Assert.True(wrong.Count == 0, string.Join(" | ", wrong));
    }

    /// <summary>Leib und Kopf passen zu dem, was der Server trifft; alle Füße stehen auf dem Boden, und nachts leuchten nur die Augen (beim Blindkiemer die Kiemen).</summary>
    [Test]
    public static void AllSixMatchTheirBodies()
    {
        var wrong = new List<string>();
        foreach (var kind in Kinds)
        {
            var (f, def) = (Of(kind), Creatures.Get(kind));
            var at = At(f, p => Rest(p, f));
            foreach (var foot in Feet(f))
            {
                var sole = Enumerable.Range(0, at.Length).Where(i => f.Parts[i] == foot).ToList();
                if (sole.Count == 0) sole = [.. Enumerable.Range(0, at.Length).Where(i => (int)f.Parts[i] == (int)foot - (foot is Joint.MidLeftFoot or Joint.MidRightFoot ? 2 : 4))]; // Bein und Fuß in einem Stück
                float y = sole.Min(i => at[i].Y);
                if (y is < -0.006f or > 0.012f) wrong.Add($"{kind}: {foot} steht auf {y:0.000}");
            }
            if (Deepest(f, at) is { Y: < -0.006f } low) wrong.Add($"{kind}: {low} im Boden");
            var solid = Enumerable.Range(0, at.Length).Where(i => !Loose.Contains(f.Parts[i])).ToList();
            float top = solid.Max(i => at[i].Y);
            if (top < def.Height * 0.8 || top > def.Height * 1.15) wrong.Add($"{kind}: {top:0.00} hoch, auf dem Server {def.Height:0.00}");
            // Die Beine spreizen sich über den Leib hinaus; er selbst füllt den Körper des Servers
            var trunk = solid.Where(i => f.Parts[i] is Joint.Body or Joint.Neck or Joint.Head or Joint.Tail or Joint.Jaw).ToList();
            float wide = trunk.Max(i => MathF.Abs(f.Positions[i].X));
            if (wide > def.HalfWidth * 1.15 || solid.Max(i => MathF.Abs(f.Positions[i].X)) < def.HalfWidth * 0.75) wrong.Add($"{kind}: Leib {wide:0.00} halb breit, auf dem Server {def.HalfWidth:0.00}");
            int eyes = Enumerable.Range(0, at.Length).Count(i => f.Glow[i] > 0.3f && f.Parts[i] == Joint.Eyes), else_ = Enumerable.Range(0, at.Length).Count(i => f.Glow[i] > 0.3f && f.Parts[i] != Joint.Eyes);
            if (kind == EntityKind.Palegill ? eyes != 0 || else_ == 0 : eyes == 0 || else_ != 0) wrong.Add($"{kind}: {eyes} leuchtende Punkte an den Augen, {else_} sonst");
        }
        Assert.True(wrong.Count == 0, string.Join(" | ", wrong));
    }

    /// <summary>Im Gehen und Rennen rutscht kein stehender Fuß, nichts versinkt, und zwischen zwei Bildern springt nichts.</summary>
    [Test]
    public static void AllSixWalkWithoutSlipping()
    {
        var wrong = new List<string>();
        foreach (var kind in Kinds)
        {
            var (f, def) = (Of(kind), Creatures.Get(kind));
            foreach (double speed in new[] { def.WalkSpeed, def.RunSpeed })
            {
                const int steps = 60;
                float stride = AnimalMotion.StrideAt(f.Gait, speed), slip = 0, jump = 0;
                var low = (Y: 1f, Part: Joint.Body);
                Vector3[]? before = null, soles = null;
                for (int k = 0; k <= steps; k++)
                {
                    var pose = new AnimalPose();
                    AnimalMotion.Set(pose, f.Gait, k / (double)steps, speed, 2 + k * stride / steps / speed, 3);
                    var at = f.Posed(pose).Positions;
                    var m = f.Matrices(pose);
                    Vector3[] now = [.. Feet(f).Select(j => Vector3.Transform(f.Gait.At(j), m[f.IndexOf(j)]))];
                    if (Deepest(f, at) is var d && d.Y < low.Y) low = d;
                    if (soles != null)
                        for (int i = 0; i < now.Length; i++)
                        {
                            float ground = f.Gait.At(Feet(f)[i]).Y + 0.004f;
                            if (now[i].Y < ground && soles[i].Y < ground) slip = MathF.Max(slip, MathF.Abs(now[i].Z - soles[i].Z - stride / steps));
                        }
                    if (before != null) jump = MathF.Max(jump, Apart(before, at));
                    (before, soles) = (at, now);
                }
                if (slip > 0.012f) wrong.Add($"{kind} bei {speed}: Füße rutschen {slip:0.000} je Bild");
                if (low.Y < -0.03f) wrong.Add($"{kind} bei {speed}: {low} im Boden");
                if (jump > 0.32f) wrong.Add($"{kind} bei {speed}: springt {jump:0.00} zwischen zwei Bildern");
            }
        }
        Assert.True(wrong.Count == 0, string.Join(" | ", wrong));
    }

    /// <summary>Das Ausholen dauert so lange, wie der Server wartet, ist deutlich zu sehen und fließt; am Ende steht das Wesen wieder wie vorher.</summary>
    [Test]
    public static void AllSixWindUpBeforeTheyStrike()
    {
        var wrong = new List<string>();
        foreach (var kind in Kinds)
        {
            var (f, def) = (Of(kind), Creatures.Get(kind));
            var (lead, seconds) = AnimalMotion.TimesOf(f.Gait.Strike);
            if (MathF.Abs(lead - (float)def.StrikeLead) > 0.001f) wrong.Add($"{kind}: holt {lead} s aus, der Server wartet {def.StrikeLead} s");
            if (lead < 0.45f) wrong.Add($"{kind}: Ausholen von {lead} s sieht man nicht kommen");
            if (def.StrikePause < seconds) wrong.Add($"{kind}: nächster Schlag, bevor der letzte zu Ende ist");
            foreach (int side in new[] { -1, 1 })
            {
                var still = At(f, p => Rest(p, f));
                Vector3[] Strike(float t) => At(f, p => { Rest(p, f); AnimalMotion.Strike(p, f.Gait, t, side); });
                float seen = Apart(still, Strike(lead * 0.55f)), fastest = 0, when = 0, low = 0;
                string deep = "";
                // Die Zunge schießt vor: Sie darf schneller sein als der Rest
                bool Counts(int i) => kind != EntityKind.Bogmaw || f.Parts[i] is not (Joint.Beard or Joint.MidLeft or Joint.MidRight or Joint.MidLeftLower);
                int[] part = [.. Enumerable.Range(0, still.Length).Where(Counts)];
                var before = Strike(0);
                for (float t = 0.01f; t <= seconds + 0.02f; t += 0.01f)
                {
                    var at = Strike(t);
                    float d = part.Max(i => (at[i] - before[i]).Length());
                    if (d > fastest) (fastest, when) = (d, t);
                    if (Deepest(f, at) is var d2 && d2.Y < low) (low, deep) = (d2.Y, $"{d2.Part} bei {t:0.00}");
                    before = at;
                }
                if (seen < 0.15f) wrong.Add($"{kind}: beim Ausholen bewegt sich nur {seen:0.00}");
                if (fastest > (kind is EntityKind.Rimestilt or EntityKind.Stumpling ? 0.25f : 0.16f)) // Spieß und Äste fahren fast zwei Blöcke weit herab
                    wrong.Add($"{kind}: springt {fastest:0.00} in 0,01 s bei {when:0.00}");
                if (Apart(still, Strike(seconds + 0.05f)) > 0.02f) wrong.Add($"{kind}: steht nach dem Schlag anders da");
                if (low < -0.12f) wrong.Add($"{kind}: schlägt {low:0.00} tief in den Boden ({deep})");
            }
        }
        Assert.True(wrong.Count == 0, string.Join(" | ", wrong));
    }

    /// <summary>Im Licht duckt es sich und kneift die Augen zu; ein Treffer lässt es zucken, ohne dass die Füße rutschen.</summary>
    [Test]
    public static void AllSixCowerFromLightAndFlinch()
    {
        var wrong = new List<string>();
        foreach (var kind in Kinds)
        {
            var f = Of(kind);
            var pose = new AnimalPose();
            AnimalMotion.Set(pose, f.Gait, 0, 0, 0, 3, pain: 1);
            var still = At(f, p => Rest(p, f));
            if (Deepest(f, f.Posed(pose).Positions) is { Y: < -0.03f } deep) wrong.Add($"{kind}: duckt sich in den Boden {deep}");
            var cower = f.Posed(pose).Positions;
            if (pose.Blink < 0.7f && kind != EntityKind.Palegill) wrong.Add($"{kind}: Augen im Licht offen ({pose.Blink:0.00})");
            if (Apart(still, cower) < 0.05f) wrong.Add($"{kind}: duckt sich nicht");
            for (float t = 0.05f; t < 0.4f; t += 0.05f)
            {
                var hurt = new AnimalPose();
                Rest(hurt, f);
                AnimalMotion.Flinch(hurt, f.Gait, t, 1);
                var (a, b) = (f.Matrices(hurt), f.Gait);
                foreach (var foot in Feet(f))
                    if ((Vector3.Transform(b.At(foot), a[f.IndexOf(foot)]) - b.At(foot)).Length() is > 0.05f and var off) { wrong.Add($"{kind}: {foot} rutscht beim Zucken {off:0.00}"); break; }
            }
        }
        Assert.True(wrong.Count == 0, string.Join(" | ", wrong.Distinct()));
    }

    [Test]
    public static void AllSixDieSmoothlyAndEndFlat()
    {
        var wrong = new List<string>();
        foreach (var kind in Kinds)
        {
            var f = Of(kind);
            float seconds = AnimalMotion.FallSeconds(f.Gait, 1), fastest = 0;
            var still = At(f, p => Rest(p, f));
            var pose = new AnimalPose();
            Vector3[] Fall(float p)
            {
                pose = new AnimalPose();
                Rest(pose, f);
                AnimalMotion.Fall(pose, f.Gait, p);
                return f.Posed(pose).Positions;
            }
            var before = Fall(0);
            for (float p = 1 / (60 * seconds); p < 1; p += 1 / (60 * seconds))
            {
                var at = Fall(p);
                fastest = MathF.Max(fastest, Apart(before, at));
                before = at;
            }
            var end = Fall(1);
            if (fastest > 0.14f) wrong.Add($"{kind}: springt beim Fallen {fastest:0.00} je Bild");
            if (Deepest(f, end) is { Y: < -0.06f or > 0.05f } low) wrong.Add($"{kind}: liegt bei {low}");
            float top = end.Average(v => v.Y), stood = still.Average(v => v.Y);
            if (top > stood * 0.92f && kind != EntityKind.Duneplow) // er liegt auf dem Rücken
                wrong.Add($"{kind}: Mitte {top:0.00} statt {stood:0.00}, es sinkt nicht zusammen");
            if (pose.Blink < 0.95f && kind != EntityKind.Palegill) wrong.Add($"{kind}: Augen offen");
        }
        Assert.True(wrong.Count == 0, string.Join(" | ", wrong));
    }

    /// <summary>Verstecke: Der Urnenkriecher ist ganz in seiner Urne, der Borkenwicht steht mit offenen Zweigen still, und keiner springt hinein.</summary>
    [Test]
    public static void HidingFlowsAndTheUrnSwallowsEverything()
    {
        var wrong = new List<string>();
        foreach (var kind in Kinds)
        {
            var f = Of(kind);
            foreach (var mood in new[] { Mood.Stalk, Mood.Threat, Mood.Alert })
            {
                var mix = new MoodMix();
                var before = At(f, p => Rest(p, f));
                float fastest = 0;
                for (int k = 0; k < 40; k++)
                {
                    mix.Towards(mood, 1 / 60.0);
                    var at = At(f, p => { Rest(p, f); AnimalMotion.Moods(p, f.Gait, mix, 0, 0, 3); });
                    fastest = MathF.Max(fastest, Apart(before, at));
                    before = at;
                }
                if (fastest > 0.13f) wrong.Add($"{kind} {mood}: springt {fastest:0.00} je Bild");
            }
        }
        var urn = Of(EntityKind.Urnback);
        var pose = new AnimalPose();
        Rest(pose, urn);
        AnimalMotion.Moods(pose, urn.Gait, MoodMix.Full(Mood.Stalk), 0, 0, 3);
        var hidden = urn.Posed(pose).Positions;
        var pot = Enumerable.Range(0, hidden.Length).Where(i => urn.Parts[i] == Joint.Tail).Select(i => hidden[i]).ToList();
        var (min, max) = (pot.Aggregate(Vector3.Min), pot.Aggregate(Vector3.Max));
        var (lo, hi) = (min - new Vector3(0.01f), max + new Vector3(0.01f));
        int outside = Enumerable.Range(0, hidden.Length).Count(i => Vector3.Clamp(hidden[i], lo, hi) != hidden[i]);
        if (outside > 0) wrong.Add($"{outside} Punkte des Urnenkriechers schauen aus der Urne");
        if (min.Y is < -0.02f or > 0.03f) wrong.Add($"die Urne steht auf {min.Y:0.00}");
        Assert.True(wrong.Count == 0, string.Join(" | ", wrong));
    }
}
