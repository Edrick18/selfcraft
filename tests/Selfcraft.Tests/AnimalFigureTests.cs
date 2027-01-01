using System.Numerics;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Tierfiguren: geschlossene Körper, Füße am Boden, Maße passend zum Körper auf dem Server, Gang ohne Rutschen, Fressen am Boden.</summary>
public static class AnimalFigureTests
{
    private static readonly EntityKind[] Kinds =
        [EntityKind.Hare, EntityKind.Chicken, EntityKind.Deer, EntityKind.Wolf, EntityKind.Bear, EntityKind.Pig, EntityKind.Sheep, EntityKind.Goat, EntityKind.Cattle,
         EntityKind.Fox, EntityKind.Raccoon, EntityKind.Hyena, EntityKind.Gazelle, EntityKind.Wapiti, EntityKind.Dog, EntityKind.Cat, EntityKind.Mouse];

    private static IEnumerable<(string Name, EntityKind Kind, byte Variant, Figure Figure, byte Breed)> All()
    {
        foreach (var kind in Kinds)
            for (byte breed = 0; breed < Breeds.Count(kind); breed++)
                for (byte v = 0; v < AnimalFigures.Variants(kind); v++)
                {
                    var f = AnimalFigures.Of(kind, v, breed);
                    string name = Breeds.Count(kind) > 1 ? $"{Breeds.Name(kind, breed, v)} {v}" : $"{kind} {v}";
                    Assert.True(f is not null, $"{name}: Figur vorhanden");
                    yield return (name, kind, v, f!, breed);
                }
    }

    /// <summary>Tiere, Wassertiere und Monster.</summary>
    private static IEnumerable<(string Name, Figure Figure)> Everyone() =>
        All().Select(a => (a.Name, a.Figure)).Concat(Creatures.All.Where(c => c.Category == CreatureCategory.Monster || WaterCreatures.Is(c.Kind))
            .SelectMany(c => Enumerable.Range(0, AnimalFigures.Variants(c.Kind)).Select(v => ($"{c.Name} {v}", AnimalFigures.Of(c.Kind, (byte)v)!))));

    /// <summary>
    /// Die Bilder aller Figuren passen in das eine Sammelbild (<see cref="FigureSheet"/>), gleich wer zuerst erscheint, auch mit jedem Vlies, Geweih und Geschirr.
    /// Läuft es über, fehlt im Spiel das Tier, das als letztes dazukommt.
    /// </summary>
    [Test]
    public static void SheetHoldsEveryoneInAnyOrder()
    {
        const int width = FigureSheet.Width, height = FigureSheet.Height;
        static IEnumerable<byte> Stages(EntityKind kind) => Enumerable.Range(0, kind == EntityKind.Sheep ? 5 : 8).Select(i => (byte)(kind == EntityKind.Sheep ? Core.Content.Wool.Fleece.Woolly | i : i));
        var sizes = Everyone().Select(e => e.Figure).Concat(Enum.GetValues<FishKind>().Select(FishFigures.Of))
            .Concat(All().Select(a => AnimalFigures.HalterFor(a.Kind, a.Variant, a.Breed)?.Figure).OfType<Figure>())
            .Concat(All().Where(a => Core.Content.Animals.AntlerGrowth.Grows(a.Kind, a.Breed, a.Variant) || Core.Content.Wool.Fleece.Grows(a.Kind, a.Variant))
                .SelectMany(a => Stages(a.Kind).Select(s => AnimalFigures.AntlersFor(a.Kind, a.Variant, a.Breed, s)).Append(AnimalFigures.WithoutAntlers(a.Kind, a.Variant, a.Breed))).OfType<Figure>())
            .Concat(All().SelectMany(a => new[] { false, true }.Select(shorn => AnimalFigures.CollarFor(a.Kind, a.Variant, a.Breed, shorn)?.Figure)).OfType<Figure>())
            .Distinct().Select(f => (W: f.TextureWidth, H: f.TextureHeight)).ToArray();
        var rng = new Random(1);
        int worst = 0;
        for (int round = 0; round < 500; round++)
        {
            rng.Shuffle(sizes);
            var sheet = new FigureSheet();
            foreach (var (w, h) in sizes) Assert.True(sheet.Place(w, h) is not null, $"Platz für {w} × {h}");
            worst = Math.Max(worst, sheet.Bottom);
        }
        Console.WriteLine($"  Sammelbild: {sizes.Length} Figuren, höchstens {worst} von {height} Zeilen, dicht gepackt {sizes.Sum(s => s.W * s.H) / width}");
        Assert.True(sizes.All(s => s.W <= width) && worst <= height * 0.8, $"{worst} von {height} Zeilen belegt");
    }

    /// <summary>Kein Bild liegt auf einem anderen oder ragt hinaus, auch wenn es eng wird; ist nichts mehr frei, sagt es das.</summary>
    [Test]
    public static void SheetPlacesDoNotOverlap()
    {
        var rng = new Random(3);
        var (sheet, taken) = (new FigureSheet(), new List<(int X, int Y, int W, int H)>());
        for (int i = 0; i < 3000; i++)
        {
            var (w, h) = (rng.Next(8, 300), rng.Next(8, 260));
            if (sheet.Place(w, h) is not var (x, y)) continue;
            Assert.True(x >= 0 && y >= 0 && x + w <= FigureSheet.Width && y + h <= FigureSheet.Height, $"{w} × {h} bei {x}, {y} ragt hinaus");
            Assert.True(!taken.Any(t => x < t.X + t.W && t.X < x + w && y < t.Y + t.H && t.Y < y + h), $"{w} × {h} bei {x}, {y} liegt auf einem anderen");
            taken.Add((x, y, w, h));
        }
        Assert.True(taken.Count > 250 && sheet.Place(FigureSheet.Width, 300) is null && new FigureSheet().Place(FigureSheet.Width + 1, 8) is null, $"{taken.Count} liegen darin, dann ist es voll");
    }

    private static int[] VerticesOf(Figure f, params Joint[] joints) =>
        [.. Enumerable.Range(0, f.Positions.Length).Where(i => joints.Contains(f.Parts[i]))];

    /// <summary>Jede Kante gehört zu genau zwei Flächen (nirgends ein Loch), alle Flächen zeigen nach außen und haben ein Stück Bild.</summary>
    [Test]
    public static void AnimalsAreClosedAndFaceOutwards()
    {
        foreach (var (name, f) in Everyone())
        {
            static (int, int, int) Key(Vector3 p) => ((int)MathF.Round(p.X * 20000), (int)MathF.Round(p.Y * 20000), (int)MathF.Round(p.Z * 20000));
            var edges = new Dictionary<((int, int, int), (int, int, int)), int>();
            int inward = 0;
            for (int t = 0; t < f.Indices.Length; t += 3)
            {
                int[] c = [f.Indices[t], f.Indices[t + 1], f.Indices[t + 2]];
                var flat = Vector3.Cross(f.Positions[c[1]] - f.Positions[c[0]], f.Positions[c[2]] - f.Positions[c[0]]);
                // im Uhrzeigersinn: das Kreuzprodukt zeigt nach innen, die Richtung der Punkte nach außen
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
            Assert.True(open == 0, $"{name}: {open} offene Kanten von {edges.Count}");
            Assert.True(inward == 0, $"{name}: {inward} Dreiecke zeigen nach innen");
            Assert.True(f.Normals.All(n => MathF.Abs(n.Length() - 1) < 0.01f), $"{name}: Richtungen haben die Länge 1");
            Assert.True(f.Uv.All(uv => uv is { X: >= 0 and <= 1, Y: >= 0 and <= 1 }), $"{name}: alle Bildstellen im Bild");
            Assert.True(f.Pixels.Length == f.TextureWidth * f.TextureHeight * 3, $"{name}: Bildgröße");
            Assert.True(f.Indices.Length / 3 is > 150 and <= 3400, $"{name}: {f.Indices.Length / 3} Dreiecke");
        }
    }

    /// <summary>
    /// Kein Flimmern: Nirgends liegen zwei Flächen, die in dieselbe Richtung zeigen, übereinander in einer Ebene. Überlappende Quader brauchen
    /// deshalb leicht verschiedene Maße.
    /// </summary>
    [Test]
    public static void NoTwoFacesShareAPlane()
    {
        foreach (var (name, f) in Everyone())
        {
            var worst = WorstSharedPlane(f, f.Positions);
            Assert.True(worst.Area < 0.0006f, $"{name}: zwei Flächen in einer Ebene ({worst.Area:0.0000} Blöcke²): {worst.Where}");
        }
    }

    /// <summary>
    /// Die größte Fläche, die zwei gleich gerichtete Dreiecke einer Figur in derselben Ebene gemeinsam haben, und wo sie liegt.
    /// <paramref name="positions"/>: die Punkte in der Haltung, die geprüft wird; <paramref name="only"/> beschränkt auf Richtungen.
    /// </summary>
    internal static (float Area, string Where) WorstSharedPlane(Figure f, Vector3[] positions, Func<Vector3, bool>? only = null)
    {
        var tris = Enumerable.Range(0, f.Indices.Length / 3).Select(t =>
        {
            Vector3 a = positions[f.Indices[t * 3]], b = positions[f.Indices[t * 3 + 1]], c = positions[f.Indices[t * 3 + 2]];
            var n = Vector3.Cross(c - a, b - a);
            return (P: new[] { a, b, c }, N: n.Length() > 1e-9f ? Vector3.Normalize(n) : Vector3.Zero, Low: Vector3.Min(a, Vector3.Min(b, c)), High: Vector3.Max(a, Vector3.Max(b, c)), At: t);
        }).Where(t => t.N != Vector3.Zero && (only?.Invoke(t.N) ?? true)).ToArray();
        (float Area, string Where) worst = (0, "");
        for (int i = 0; i < tris.Length; i++)
        for (int k = i + 1; k < tris.Length; k++)
        {
            ref var a = ref tris[i];
            ref var b = ref tris[k];
            if (Vector3.Dot(a.N, b.N) < 0.9995f || a.Low.X > b.High.X + 0.002f || b.Low.X > a.High.X + 0.002f || a.Low.Y > b.High.Y || b.Low.Y > a.High.Y || a.Low.Z > b.High.Z || b.Low.Z > a.High.Z) continue;
            if (MathF.Abs(Vector3.Dot(a.N, b.P[0] - a.P[0])) > 0.002f) continue;
            float area = Shared(a.P, b.P, a.N);
            var at = (a.P[0] + a.P[1] + a.P[2]) / 3;
            if (area > worst.Area) worst = (area, $"{f.Parts[f.Indices[a.At * 3]]} und {f.Parts[f.Indices[b.At * 3]]} bei {at.X:0.00} {at.Y:0.00} {at.Z:0.00}, Richtung {a.N.X:0.0} {a.N.Y:0.0} {a.N.Z:0.0}");
        }
        return worst;

        // Fläche, die zwei Dreiecke in derselben Ebene gemeinsam haben: das eine an den Kanten des anderen beschneiden
        static float Shared(Vector3[] a, Vector3[] b, Vector3 n)
        {
            var poly = a.ToList();
            var middle = (b[0] + b[1] + b[2]) / 3;
            for (int e = 0; e < 3 && poly.Count > 2; e++)
            {
                var (from, to) = (b[e], b[(e + 1) % 3]);
                var inside = Vector3.Cross(n, to - from);
                if (Vector3.Dot(inside, middle - from) < 0) inside = -inside;
                var cut = new List<Vector3>();
                for (int i = 0; i < poly.Count; i++)
                {
                    var (p, q) = (poly[i], poly[(i + 1) % poly.Count]);
                    float dp = Vector3.Dot(inside, p - from), dq = Vector3.Dot(inside, q - from);
                    if (dp >= 0) cut.Add(p);
                    if (dp > 0 != dq > 0 && dp != dq) cut.Add(Vector3.Lerp(p, q, dp / (dp - dq)));
                }
                poly = cut;
            }
            float area = 0;
            for (int i = 2; i < poly.Count; i++) area += Vector3.Cross(poly[i - 1] - poly[0], poly[i] - poly[0]).Length() / 2;
            return area;
        }
    }

    /// <summary>In Schritt und Galopp streift kein Fuß durch den Boden: höchstens ein Dreißigstel der Beinlänge, das verschwindet im Gras.</summary>
    [Test]
    public static void FeetDoNotSinkIntoTheGround()
    {
        var pose = new AnimalPose();
        var all = All().Where(a => a.Figure.Gait.Kind == GaitKind.Walker).Select(a =>
        {
            (float Deep, string Where) worst = (0, "");
            foreach (double speed in new[] { 1.0, 1.6, 3.4, 5.5 })
            for (int i = 0; i < 40; i++)
            {
                AnimalMotion.Set(pose, a.Figure.Gait, i / 40.0, speed, 0, 3);
                var (at, _) = a.Figure.Posed(pose);
                int low = Enumerable.Range(0, at.Length).MinBy(k => at[k].Y);
                if (-at[low].Y > worst.Deep) worst = (-at[low].Y, $"{a.Figure.Parts[low]} bei Tempo {speed}, Umlauf {i / 40.0:0.00}");
            }
            return (a.Name, a.Figure.Gait.LegLength, worst.Deep, worst.Where);
        }).ToList();
        Assert.True(all.All(x => x.Deep < x.LegLength / 30), string.Join("; ", all.Where(x => x.Deep >= x.LegLength / 30).Select(x => $"{x.Name} {x.Deep:0.000} von {x.LegLength:0.00}: {x.Where}")));
    }

    /// <summary>Alle Füße stehen auf dem Boden, und der Körper passt zu dem, was der Server trifft (<see cref="CreatureDef"/>).</summary>
    [Test]
    public static void AnimalsStandOnTheGroundAndMatchTheirBodies()
    {
        foreach (var (name, kind, _, f, breed) in All())
        {
            var def = Breeds.Def(kind, breed);
            float size = AnimalFigures.Of(kind, Livestock.Male, breed)!.Scale; // so groß zeichnet das Spiel die Rasse; Junge haben auf dem Server denselben Körper
            float low = f.Positions.Min(p => p.Y);
            Assert.True(low is > -0.015f and < 0.015f, $"{name}: tiefster Punkt {low:0.000}");
            Joint[] feet = f.IndexOf(Joint.FrontLeftFoot) >= 0
                ? [Joint.FrontLeftFoot, Joint.FrontRightFoot, Joint.BackLeftFoot, Joint.BackRightFoot] : [Joint.BackLeftFoot, Joint.BackRightFoot];
            foreach (var foot in feet)
            {
                float at = VerticesOf(f, foot).Min(i => f.Positions[i].Y);
                Assert.True(at is > -0.02f and < 0.02f, $"{name}: {foot} steht auf {at:0.000}");
            }
            var body = VerticesOf(f, Joint.Body).Select(i => f.Positions[i]).ToList();
            float wide = body.Max(p => MathF.Abs(p.X)) * size, top = body.Max(p => p.Y) * size;
            Assert.True(wide <= def.HalfWidth * 1.15 && wide >= def.HalfWidth * 0.4, $"{name}: Rumpf {wide:0.00} breit, Körper auf dem Server {def.HalfWidth:0.00}");
            Assert.True(top >= def.Height * 0.55 && top <= def.Height * 1.25, $"{name}: Rücken {top:0.00} hoch, Körper auf dem Server {def.Height:0.00}");
            Assert.True(f.Parts.Distinct().All(j => f.IndexOf(j) >= 0), $"{name}: jedes benutzte Gelenk gibt es");
            foreach (var (joint, parent, _) in f.Joints)
                Assert.True(parent is not { } p || (f.IndexOf(p) is var at && at >= 0 && at < f.IndexOf(joint)), $"{name}: {joint} hängt an einem früheren Gelenk");
        }
    }

    /// <summary>Männchen, Weibchen und Junge sehen verschieden aus; Junge sind klein und haben im Verhältnis größere Köpfe.</summary>
    [Test]
    public static void VariantsLookDifferent()
    {
        foreach (var (kind, breed) in Kinds.Where(Livestock.Is).SelectMany(k => Enumerable.Range(0, Breeds.Count(k)).Select(b => (k, (byte)b))))
        {
            Figure F(byte v) => AnimalFigures.Of(kind, v, breed)!;
            float Head(Figure f)
            {
                var head = VerticesOf(f, Joint.Head).Select(i => f.Positions[i]).ToList();
                var body = VerticesOf(f, Joint.Body).Select(i => f.Positions[i]).ToList();
                // Hörner zählen nicht: Breite des Kopfs an den Augen
                float eye = VerticesOf(f, Joint.Eyes).Max(i => MathF.Abs(f.Positions[i].X));
                return head.Count == 0 ? 0 : eye / (body.Max(p => p.Z) - body.Min(p => p.Z));
            }
            var (cow, bull, calf) = (F(Livestock.Female), F(Livestock.Male), F(Livestock.Baby));
            Assert.True(!cow.Pixels.SequenceEqual(bull.Pixels), $"{kind}: Männchen und Weibchen unterscheiden sich");
            if (breed > 0) Assert.True(!bull.Pixels.SequenceEqual(AnimalFigures.Of(kind, Livestock.Male)!.Pixels), $"{Breeds.Name(kind, breed, Livestock.Male)}: sieht anders aus als die erste Rasse");
            Assert.True(calf.Scale < 0.7f * bull.Scale && Head(calf) > Head(cow) * 1.08f, $"{kind}: Jungtier klein mit großem Kopf ({Head(calf):0.000} zu {Head(cow):0.000})");
        }
        Assert.True(AnimalFigures.Of(EntityKind.Cart) is null, "der Karren hat seine eigene Darstellung");
        Assert.True(ReferenceEquals(AnimalFigures.Of(EntityKind.Deer), AnimalFigures.Of(EntityKind.Deer)), "jede Figur wird nur einmal gebaut");
    }

    /// <summary>
    /// Im Schritt und im Galopp bleibt ein Fuß, der steht, an seiner Stelle: Er wandert unter dem Körper genau so schnell nach hinten, wie das
    /// Tier läuft, und bleibt am Boden. Stehend rührt sich kein Bein.
    /// </summary>
    [Test]
    public static void FeetDoNotSlideAndStayOnTheGround()
    {
        (Joint, bool)[] feet = [(Joint.FrontLeftFoot, true), (Joint.BackLeftFoot, false), (Joint.FrontRightFoot, true), (Joint.BackRightFoot, false)];
        foreach (var (name, _, _, f, _) in All().Where(a => a.Figure.Gait.Kind == GaitKind.Walker))
        {
            var pose = new AnimalPose();
            foreach (double speed in new[] { 1.6, 6.0 })
            {
                float stride = AnimalMotion.StrideAt(f.Gait, speed), run = AnimalMotion.Run(speed), duty = 0.64f - 0.3f * run, walked = 0, worst = 0, deepest = 0;
                int standing = 0;
                foreach (var (joint, _) in feet)
                {
                    int at = f.IndexOf(joint);
                    var pivot = f.Joints[at].Pivot;
                    Vector3 Foot(double p)
                    {
                        AnimalMotion.Set(pose, f.Gait, p, speed, 0, 5);
                        return Vector3.Transform(pivot, f.Matrices(pose)[at]);
                    }
                    const int Steps = 80;
                    for (int i = 0; i < Steps; i++)
                    {
                        var (a, b) = (Foot(i / (double)Steps), Foot((i + 1) / (double)Steps));
                        deepest = MathF.Min(deepest, a.Y - pivot.Y);
                        if (MathF.Abs(a.Y - pivot.Y) > 0.012f * f.Gait.LegLength || b.Z <= a.Z) continue; // in der Luft
                        standing++;
                        float slip = MathF.Abs((b.Z - a.Z) * Steps - stride) / stride;
                        walked += slip;
                        worst = MathF.Max(worst, slip);
                    }
                }
                Assert.True(standing > 4 * 80 * duty * 0.6f, $"{name} bei {speed}: Füße stehen {standing / 320f:0.00} der Zeit");
                Assert.True(walked / standing < 0.12f, $"{name} bei {speed}: mittleres Rutschen {walked / standing:0.00}, größtes {worst:0.00}");
                Assert.True(deepest > -0.05f, $"{name} bei {speed}: Fußgelenk {deepest:0.000} zu tief");
                // die ganze Figur mit Zehen und Hufen
                float toes = 0;
                for (int i = 0; i < 40; i++)
                {
                    AnimalMotion.Set(pose, f.Gait, i / 40.0, speed, 0, 5);
                    toes = MathF.Min(toes, f.Posed(pose).Positions.Min(p => p.Y) * f.Scale);
                }
                Assert.True(toes > -0.045f, $"{name} bei {speed}: Zehen {toes:0.000} im Boden");
            }
            for (double t = 0; t < 60; t += 0.5)
            {
                AnimalMotion.Set(pose, f.Gait, 0.3, 0, t, 5);
                Assert.True(pose[Joint.FrontLeft] == Vector3.Zero && pose[Joint.BackRight] == Vector3.Zero && pose.Offset == Vector3.Zero, $"{name}: im Stehen stehen die Beine still");
            }
        }
    }

    /// <summary>
    /// Hoppeln und Hühnergang, vom Schleichen bis zur Flucht: Kein Teil des Tiers taucht in den Boden, ein stehender Fuß rutscht nicht. Der Hase
    /// fliegt in jedem Sprung, stößt sich hinten mit beiden Läufen zugleich ab und landet vorn zuerst; beim gehenden Huhn steht immer ein Fuß.
    /// </summary>
    [Test]
    public static void HoppersAndBirdsKeepTheirFeetOnTheGround()
    {
        const int Steps = 100;
        foreach (var (name, kind, _, f, _) in All().Where(a => a.Figure.Gait.Kind != GaitKind.Walker))
        {
            bool hopper = f.Gait.Kind == GaitKind.Hopper;
            Joint[] feet = hopper ? [Joint.BackLeftFoot, Joint.BackRightFoot, Joint.FrontLeftFoot, Joint.FrontRightFoot] : [Joint.BackLeftFoot, Joint.BackRightFoot];
            var parts = feet.Select(j => VerticesOf(f, j)).ToArray();
            var pose = new AnimalPose();
            var def = Creatures.Get(kind);
            foreach (double speed in new[] { 0.3, def.WalkSpeed, 2.6, 3.4, def.RunSpeed, def.RunSpeed / f.Scale })
            {
                float stride = AnimalMotion.StrideAt(f.Gait, speed), slip = 0;
                var (low, down) = (new float[Steps + 1][], new bool[Steps + 1][]);
                float[]? before = null;
                int standing = 0;
                for (int i = 0; i <= Steps; i++)
                {
                    AnimalMotion.Set(pose, f.Gait, i / (double)Steps, speed, i * 0.01, 5);
                    var (at, _) = f.Posed(pose);
                    float deepest = at.Min(p => p.Y);
                    Assert.True(deepest > -0.03f, $"{name} bei {speed:0.0}: {deepest:0.000} im Boden (Umlauf {i} %)");
                    low[i] = [.. parts.Select(v => v.Min(k => at[k].Y))];
                    down[i] = [.. low[i].Select(y => y < 0.012f)];
                    var along = parts.Select(v => v.Average(k => at[k].Z)).ToArray();
                    for (int k = 0; k < feet.Length && before is not null; k++)
                        if (down[i][k] && down[i - 1][k])
                        {
                            slip += MathF.Abs((along[k] - before[k]) * Steps - stride) / stride;
                            standing++;
                        }
                    before = along;
                }
                // ganz langsam wächst der Schritt erst an, da gleitet der Fuß noch etwas
                if (speed > 0.8) Assert.True(standing > 0 && slip / standing < 0.25f, $"{name} bei {speed:0.0}: mittleres Rutschen {slip / standing:0.00}");
                int flying = low.Count(y => y.Min() > 0.012f);
                if (!hopper)
                {
                    if (AnimalMotion.Run(speed) == 0) Assert.True(down.All(d => d[0] || d[1]), $"{name} bei {speed:0.0}: im Gehen steht immer mindestens ein Fuß");
                    continue;
                }
                if (speed < 0.8) continue;
                Assert.True(flying > 0.1 * Steps, $"{name} bei {speed:0.0}: fliegt nur {flying} % des Sprungs");
                Assert.True(low.All(y => MathF.Abs(y[0] - y[1]) < 0.001f), $"{name}: die Hinterläufe springen zusammen");
                int leave = Array.FindIndex(down, d => !d[0]), land = Array.FindIndex(down, leave, d => d.Any(x => x));
                Assert.True(land > leave && down[land][2] && !down[land][0], $"{name} bei {speed:0.0}: nach dem Abstoß ({leave} %) landet er vorn ({land} %)");
            }
        }
    }

    /// <summary>Beim Fressen kommt das Maul bis dicht über den Boden, ohne einzutauchen; Wolf und Bär fressen nicht vom Boden.</summary>
    [Test]
    public static void GrazingReachesTheGround()
    {
        foreach (var (name, kind, _, f, _) in All())
        {
            if (kind is EntityKind.Wolf or EntityKind.Bear or EntityKind.Fox or EntityKind.Hyena or EntityKind.Dog or EntityKind.Cat or EntityKind.Mouse)
            {
                Assert.True(f.Gait.Graze is null, $"{name} frisst nicht vom Boden");
                continue;
            }
            Assert.True(f.Gait.Graze is not null, $"{name} frisst vom Boden");
            var pose = new AnimalPose();
            var head = VerticesOf(f, Joint.Head, Joint.Jaw);
            float low = 9, high = 0;
            for (double t = 0; t < 60; t += 0.1)
            {
                AnimalMotion.Set(pose, f.Gait, 0, 0, t, 3);
                if (AnimalMotion.GrazeAt(t, 3) is > 0 and < 1) continue;
                var (at, _) = f.Posed(pose);
                float y = head.Min(i => at[i].Y);
                if (AnimalMotion.GrazeAt(t, 3) >= 1) low = MathF.Min(low, y);
                else high = MathF.Max(high, y);
            }
            Assert.True(low is > -0.03f and < 0.2f, $"{name}: Maul beim Fressen {low:0.00} über dem Boden");
            Assert.True(high > low + 0.05f, $"{name}: hebt den Kopf wieder ({high:0.00})");
        }
    }

    /// <summary>Tiere sehen sich um, blinzeln, zucken mit den Ohren und bewegen den Schwanz; im Galopp legen sie die Ohren an und strecken den Hals.</summary>
    [Test]
    public static void StandingAnimalsLookAlive()
    {
        var gait = AnimalFigures.Of(EntityKind.Deer)!.Gait;
        var pose = new AnimalPose();
        float look = 0, ear = 0, tail = 0, closed = 0;
        int n = 0;
        for (double t = 0; t < 200; t += 0.05, n++)
        {
            AnimalMotion.Set(pose, gait, 0, 0, t, 4);
            look = MathF.Max(look, MathF.Abs(pose[Joint.Head].Y + pose[Joint.Neck].Y));
            ear = MathF.Max(ear, MathF.Abs(pose[Joint.EarLeft].Y));
            tail = MathF.Max(tail, MathF.Abs(pose[Joint.Tail].Y));
            closed += pose.Blink;
        }
        Assert.True(look > 0.3f && ear > 0.3f && tail > 0.1f, $"umsehen {look:0.00}, Ohren {ear:0.00}, Schwanz {tail:0.00}");
        Assert.True(closed / n is > 0.005f and < 0.08f, $"die Augen sind {closed / n:P1} der Zeit zu");
        AnimalMotion.Set(pose, gait, 0.1, 7, 0, 4);
        Assert.True(pose[Joint.EarLeft].X > 0.2f && MathF.Abs(pose[Joint.Head].Y) < 0.01f, "im Galopp Ohren angelegt, Blick geradeaus");
        AnimalMotion.Lying(pose, gait);
        Assert.True(pose.Blink == 1, "ein Kadaver hat die Augen zu");
    }

    /// <summary>
    /// Angriff: Wer zuschlägt, holt aus und ist beim Treffer mit Maul, Hörnern oder Pranke weiter vorn als im Stehen. Die Hinterfüße bleiben am
    /// Boden, nichts taucht ein, und danach steht das Tier wieder ruhig. Hase und Huhn greifen nicht an.
    /// </summary>
    [Test]
    public static void StrikesReachForwardFromStandingFeet()
    {
        var pose = new AnimalPose();
        var wrong = new List<string>();
        foreach (var (name, kind, _, f, _) in All())
        {
            Assert.True(f.Gait.Strike != StrikeKind.None == Creatures.Get(kind).Damage > 0, $"{name}: Angriff genau dann, wenn die Art Schaden macht");
            if (f.Gait.Strike == StrikeKind.None) continue;
            Vector3[] At(float t, int side, float alert = 1)
            {
                AnimalMotion.Set(pose, f.Gait, 0, 0, 0, 3, 0, alert);
                AnimalMotion.Strike(pose, f.Gait, t, side);
                return f.Posed(pose).Positions;
            }
            var hind = VerticesOf(f, Joint.BackLeftFoot, Joint.BackRightFoot);
            float leg = f.Gait.LegLength, still = At(0, 1).Min(p => p.Z);
            foreach (int side in new[] { -1, 1 })
            {
                float reach = still - At(AnimalMotion.StrikeLead, side).Min(p => p.Z), back = At(0.13f, side).Min(p => p.Z) - still, high = 0, low = 0;
                for (float t = 0; t < AnimalMotion.StrikeSeconds; t += 0.02f)
                {
                    var at = At(t, side);
                    low = MathF.Min(low, at.Min(p => p.Y));
                    high = MathF.Max(high, hind.Min(i => at[i].Y));
                }
                if (reach < 0.18f * leg || low < -0.07f * leg || high > 0.06f * leg)
                    wrong.Add($"{name} Seite {side}: Vorstoß {reach / leg:0.00}, Ausholen {back / leg:0.00}, tiefster Punkt {low / leg:0.000}, Hinterfüße bis {high / leg:0.000} Beinlängen");
            }
            var (rest, end) = (At(0, 1), At(AnimalMotion.StrikeSeconds, 1));
            Assert.True(rest.Zip(end).All(x => (x.First - x.Second).Length() < 1e-4f), $"{name}: nach dem Schlag steht es wieder");
            var nearly = At(AnimalMotion.StrikeSeconds - 0.02f, 1);
            Assert.True(rest.Zip(nearly).Max(x => (x.First - x.Second).Length()) < 0.05f, $"{name}: ohne Ruck zurück");
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
        Assert.True(AnimalMotion.StrikeSeconds < 1.2f, "ein Angriff ist vorbei, bevor der nächste kommt");
    }

    /// <summary>
    /// Tod: Das Tier beginnt im Stehen, sackt zusammen, kippt auf die Seite und endet genau in der Haltung des Kadavers. Beim Kippen steigt der
    /// Rumpf nicht mehr, als eine Kiste seiner Breite über ihre Kante steigt, und kein Teil taucht tief in den Boden.
    /// </summary>
    [Test]
    public static void DyingAnimalsFallOverAndEndAsCarcass()
    {
        var pose = new AnimalPose();
        var wrong = new List<string>();
        foreach (var (name, kind, _, f, _) in All())
        {
            var body = VerticesOf(f, Joint.Body);
            float half = body.Max(i => MathF.Abs(f.Positions[i].X));
            var trunk = VerticesOf(f, Joint.Body, Joint.FrontLeft, Joint.FrontRight, Joint.BackLeft, Joint.BackRight, Joint.FrontLeftFoot, Joint.FrontRightFoot, Joint.BackLeftFoot, Joint.BackRightFoot);
            (Vector3[] At, float Roll) Fall(float p)
            {
                float roll = AnimalMotion.Fall(pose, f.Gait, p);
                var turn = Matrix4x4.CreateRotationZ(roll) * Matrix4x4.CreateTranslation(0, half * MathF.Sin(roll), 0);
                return ([.. f.Posed(pose).Positions.Select(x => Vector3.Transform(x, turn))], roll);
            }
            var (first, upright) = Fall(0);
            Assert.True(upright == 0 && first.Zip(f.Positions).All(x => (x.First - x.Second).Length() < 0.02f), $"{name}: beginnt im Stehen");
            float middle = body.Average(i => first[i].Y), rise = 0, deep = 0, low = middle, where = 0;
            for (int i = 1; i <= 50; i++)
            {
                var (at, _) = Fall(i / 50f);
                float y = body.Average(k => at[k].Y), under = trunk.Min(k => at[k].Y);
                if (i < 39) rise = MathF.Max(rise, y - low); // danach federt es kurz
                low = MathF.Min(low, y);
                if (under < deep) (deep, where) = (under, i / 50f);
            }
            Assert.True(low < middle * 0.8f, $"{name}: liegt am Ende tiefer ({low:0.00} statt {middle:0.00})");
            float before = body.Average(k => Fall(0.4f).At[k].Y), edge = MathF.Sqrt(before * before + half * half) - before;
            if (rise > edge + 0.06f * f.Gait.LegLength || deep < -0.25f * f.Gait.LegLength) wrong.Add($"{name}: steigt um {rise / f.Gait.LegLength:0.00} (Kante {edge / f.Gait.LegLength:0.00}), taucht {deep / f.Gait.LegLength:0.00} Beinlängen ein (bei {where:0.00})");
            float last = AnimalMotion.Fall(pose, f.Gait, 1);
            var end = f.Posed(pose).Positions;
            AnimalMotion.Lying(pose, f.Gait);
            Assert.True(last == MathF.PI / 2 && pose.Blink == 1 && end.Zip(f.Posed(pose).Positions).All(x => (x.First - x.Second).Length() < 1e-5f), $"{name}: endet als Kadaver");
            Assert.True(AnimalMotion.FallSeconds(f.Gait, f.Scale) is > 0.5f and < 1.1f, $"{name}: fällt {AnimalMotion.FallSeconds(f.Gait, f.Scale):0.00} s");
        }
        Assert.True(wrong.Count == 0, string.Join("; ", wrong));
    }

    /// <summary>Ein getroffenes Tier reißt den Kopf hoch und steht nach kurzer Zeit wieder wie vorher.</summary>
    [Test]
    public static void HitAnimalsFlinch()
    {
        var pose = new AnimalPose();
        foreach (var (name, _, _, f, _) in All())
        {
            Vector3 Head(float t)
            {
                AnimalMotion.Set(pose, f.Gait, 0, 0, 0, 3, 0, 1);
                AnimalMotion.Flinch(pose, f.Gait, t, 1);
                var at = f.Posed(pose).Positions;
                return VerticesOf(f, Joint.Head).Aggregate(Vector3.Zero, (s, i) => s + at[i]) / VerticesOf(f, Joint.Head).Length;
            }
            float moved = (Head(0.09f) - Head(0)).Length();
            Assert.True(moved > 0.05f * f.Gait.LegLength, $"{name}: Kopf bewegt sich {moved:0.000}");
            Assert.True((Head(AnimalMotion.FlinchSeconds) - Head(0)).Length() < 1e-4f, $"{name}: danach wieder ruhig");
        }
    }

    /// <summary>Ein Kadaver behält die Variante des Tiers: Ein erlegter Hirsch liegt mit Geweih da.</summary>
    [Test]
    public static void CarcassKeepsTheVariant()
    {
        foreach (byte v in new byte[] { 0, 1, 2, 3, 4 })
        foreach (bool butchered in new[] { false, true })
        {
            int packed = Remains.Pack(0.63, butchered, v);
            Assert.True(Remains.UnpackVariant(packed) == v && Remains.UnpackButchered(packed) == butchered && Math.Abs(Remains.UnpackNutrition(packed) - 0.63) < 1e-9,
                $"Variante {v}, ausgenommen {butchered} gehen übers Netz");
        }
    }
}
