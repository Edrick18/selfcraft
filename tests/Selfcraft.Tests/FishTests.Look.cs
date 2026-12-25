using System.Numerics;
using Selfcraft.Core.Figures;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static partial class FishTests
{
    // ---------------- Figuren und Bewegung ----------------

    [Test]
    public static void EveryKindHasItsOwnFigure()
    {
        var shapes = new HashSet<string>();
        foreach (var def in Fishes.All)
        {
            var f = FishFigures.Of(def.Kind);
            float length = (float)def.Length;
            float nose = f.Positions.Min(p => p.Z), tail = f.Positions.Max(p => p.Z), wide = f.Positions.Max(p => p.X), high = f.Positions.Max(p => p.Y) - f.Positions.Min(p => p.Y);
            Assert.True(nose < -0.48f * length && nose > -0.56f * length && tail > 0.46f * length && tail < 0.6f * length, $"{def.Name}: Länge {nose / length:0.00} bis {tail / length:0.00}");
            // Aal und Flunder sind flach, dafür ist die Flunder breit
            float least = FishWays.GaitOf(def.Kind) == FishGait.Tail ? 0.12f : 0.05f;
            Assert.True(high > least * length && high < 0.85f * length && wide > 0.04f * length && (!FishWays.IsFlat(def.Kind) || wide > 0.2f * length), $"{def.Name}: Höhe {high / length:0.00}, Breite {wide / length:0.00}");
            foreach (var joint in new[] { Joint.Body, Joint.Head, Joint.Jaw, Joint.Tail, Joint.TailTip, Joint.Beard, Joint.WingLeft, Joint.WingRight })
                Assert.True(f.Parts.Contains(joint), $"{def.Name}: Glied {joint}");
            // links und rechts gleich
            Assert.True(MathF.Abs(f.Positions.Max(p => p.X) + f.Positions.Min(p => p.X)) < 0.002f, $"{def.Name}: gleich breit nach beiden Seiten");
            Assert.True(f.Positions.Length < 3000 && f.TextureWidth <= 512, $"{def.Name}: {f.Positions.Length} Punkte, Bild {f.TextureWidth} × {f.TextureHeight}");
            Assert.True(shapes.Add(string.Join(",", f.Positions.Take(60).Select(p => (p / length).ToString("0.00")))), $"{def.Name}: eigene Form");
            // Rücken dunkler als Bauch
            float Bright(Func<Vector3, bool> up) => Enumerable.Range(0, f.Normals.Length).Where(i => f.Parts[i] == Joint.Body && up(f.Normals[i])).Average(i => (f.Average[i].X + f.Average[i].Y + f.Average[i].Z) / 3);
            Assert.True(Bright(n => n.Y > 0.9f) < Bright(n => n.Y < -0.9f), $"{def.Name}: Rücken dunkler als Bauch");
        }
    }

    /// <summary>
    /// Kein Flimmern, derselbe Weg wie bei den Tieren (<see cref="AnimalFigureTests"/>), aber strenger, weil Fische klein sind. Beim Schwimmen
    /// drehen sich die Glieder nur zur Seite: Deck- und Unterseiten bleiben in ihrer Ebene, deshalb werden sie auch gebogen geprüft.
    /// </summary>
    [Test]
    public static void NoTwoFacesOfAFishShareAPlane()
    {
        const float Most = 0.00006f; // ein Viertel eines Bildpunkts
        var bad = new List<string>();
        var pose = new AnimalPose();
        foreach (var def in Fishes.All)
        {
            var f = FishFigures.Of(def.Kind);
            var worst = AnimalFigureTests.WorstSharedPlane(f, f.Positions);
            for (int i = 0; i < 8; i++)
            {
                var gait = FishWays.GaitOf(def.Kind);
                FishMotion.Set(pose, i / 8.0, 4, i % 3 - 1, 0, 3, gait: gait);
                // Flächen, die beim Biegen ihre Richtung behalten: oben und unten, bei der Scholle, die auf und ab wellt, die Seiten
                var bent = AnimalFigureTests.WorstSharedPlane(f, f.Posed(pose).Item1, n => MathF.Abs(gait == FishGait.Flat ? n.X : n.Y) > 0.99f);
                if (bent.Area > worst.Area) worst = (bent.Area, $"gebogen ({i}): {bent.Where}");
            }
            if (worst.Area >= Most) bad.Add($"{def.Name} {worst.Area * 1e6f:0} mm² {worst.Where}");
        }
        Assert.True(bad.Count == 0, $"Flächen in einer Ebene: {string.Join("; ", bad)}");
    }

    [Test]
    public static void SwimmingBendsFromHeadToTail()
    {
        var pose = new AnimalPose();
        float Swing(Joint joint, double speed)
        {
            float most = 0;
            for (int i = 0; i < 60; i++)
            {
                FishMotion.Set(pose, i / 60.0, speed, 0, i / 60.0, 3);
                most = MathF.Max(most, MathF.Abs(pose[joint].Y));
            }
            return most;
        }
        Assert.True(Swing(Joint.Head, 3) < Swing(Joint.Tail, 3) && Swing(Joint.Tail, 3) < Swing(Joint.TailTip, 3) && Swing(Joint.TailTip, 3) < Swing(Joint.Beard, 3), "die Welle wächst zum Schwanz hin");
        Assert.True(Swing(Joint.Beard, 6) > 1.5f * Swing(Joint.Beard, 0), "schneller schlägt er weiter aus");
        Assert.True(FishMotion.Advance(0.35, 3, 1) > 2 * FishMotion.Advance(0.35, 0.3, 1), "und öfter");
        FishMotion.Set(pose, 0, 1, 2, 0, 3);
        float left = pose[Joint.Beard].Y;
        FishMotion.Set(pose, 0, 1, -2, 0, 3);
        Assert.True(left < 0 && pose[Joint.Beard].Y > left, "er krümmt sich in die Kurve");
        var (low, _) = FishMotion.Jump(0, 0.45);
        var (top, _) = FishMotion.Jump(0.5, 0.45);
        Assert.True(low == 0 && FishMotion.Jump(1, 0.45).Up < 1e-5f && top is > 0.4f and < 1.2f, $"Sprung {top}");
        Assert.True(FishMotion.Jump(0.05, 0.45).Pitch > 0.5f && FishMotion.Jump(0.95, 0.45).Pitch < -0.5f, "Nase hoch, dann hinunter");
    }
}
