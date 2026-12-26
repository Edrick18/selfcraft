using System.Numerics;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;

namespace Selfcraft.Tests;

/// <summary>Haltung nach der Stimmung: Man sieht sie dem Tier an, die Füße bleiben am Boden, und nichts taucht hinein.</summary>
public static class MoodPoseTests
{
    private static readonly (string Name, Figure Figure)[] Walkers =
    [
        .. Breeds.Of(EntityKind.Bear).SelectMany(b => new byte[] { 0, 1, 2 }.Select(v => (Breeds.Name(b.Kind, b.Id, v), AnimalFigures.Of(b.Kind, v, b.Id)!))),
        .. new byte[] { 0, 1, 2 }.Select(v => (Livestock.Name(EntityKind.Wolf, v), AnimalFigures.Of(EntityKind.Wolf, v)!)),
    ];

    private static Vector3[] Posed(Figure f, Mood mood, double time, double speed = 0, double phase = 0)
    {
        var pose = new AnimalPose();
        AnimalMotion.Set(pose, f.Gait, phase, speed, time, 3);
        AnimalMotion.Moods(pose, f.Gait, MoodMix.Full(mood), speed, time, 3);
        return f.Posed(pose).Positions;
    }

    private static float Low(Figure f, Vector3[] at, params Joint[] parts) => Enumerable.Range(0, at.Length).Where(i => parts.Length == 0 || parts.Contains(f.Parts[i])).Min(i => at[i].Y);

    private static float High(Figure f, Vector3[] at, params Joint[] parts) => Enumerable.Range(0, at.Length).Where(i => parts.Contains(f.Parts[i])).Max(i => at[i].Y);

    [Test]
    public static void MoodsKeepTheFeetOnTheGround()
    {
        foreach (var (name, f) in Walkers)
            foreach (var mood in Enum.GetValues<Mood>())
                for (double t = 0; t < 24; t += 0.37)
                {
                    var at = Posed(f, mood, t);
                    foreach (var foot in new[] { Joint.BackLeftFoot, Joint.BackRightFoot })
                        Assert.True(Low(f, at, foot) is > -0.05f and < 0.05f, $"{name}, {mood}: {foot} bei {Low(f, at, foot):0.000}");
                    if (mood == Mood.Threat && f.Gait.Strike == StrikeKind.Paw) continue;
                    foreach (var foot in new[] { Joint.FrontLeftFoot, Joint.FrontRightFoot })
                        Assert.True(Low(f, at, foot) is > -0.05f and < 0.05f, $"{name}, {mood}: {foot} bei {Low(f, at, foot):0.000}");
                    // Haare am Bauch und an der Kehle legen sich im Liegen um, sonst taucht nichts ein
                    if (mood != Mood.Rest) Assert.True(Low(f, at) > -0.05f, $"{name}, {mood}: {Low(f, at):0.000} im Boden");
                    Assert.True(Low(f, at, Joint.Head, Joint.Jaw) > -0.05f, $"{name}, {mood}: der Kopf {Low(f, at, Joint.Head, Joint.Jaw):0.000} im Boden");
                }
    }

    [Test]
    public static void ThreateningBearsRiseAndTheRestDuck()
    {
        foreach (var (name, f) in Walkers)
        {
            float stand = High(f, Posed(f, Mood.Calm, 0), Joint.Head), body = High(f, f.Positions, Joint.Body);
            float alert = High(f, Posed(f, Mood.Alert, 0), Joint.Head), stalk = High(f, Posed(f, Mood.Stalk, 0), Joint.Head), threat = High(f, Posed(f, Mood.Threat, 0), Joint.Head);
            Assert.True(alert > stand + 0.05f, $"{name}: aufmerksam mit hohem Kopf ({alert:0.00} statt {stand:0.00})");
            Assert.True(stalk < stand - 0.05f && High(f, Posed(f, Mood.Stalk, 0), Joint.Body) < body - 0.04f, $"{name}: duckt sich beim Anpirschen ({stalk:0.00} statt {stand:0.00})");
            if (f.Gait.Strike == StrikeKind.Paw) Assert.True(threat > 1.45f * body, $"{name}: richtet sich auf ({threat:0.00}, Rücken im Stehen {body:0.00})");
            else Assert.True(threat < stand - 0.03f, $"{name}: droht mit tiefem Kopf ({threat:0.00} statt {stand:0.00})");
            // Wer losrennt, steht wieder auf allen vieren
            Assert.True(High(f, Posed(f, Mood.Threat, 0, speed: 5), Joint.Body) < body * 1.25f, $"{name}: rennt auf vier Beinen");
            Assert.True(High(f, Posed(f, Mood.Rest, 0), Joint.Body) < body - 0.3f * f.Gait.LegLength, $"{name}: liegt auf dem Bauch");
        }
    }

    [Test]
    public static void EatingReachesTheCarcass()
    {
        foreach (var (name, f) in Walkers)
        {
            var mouth = Enumerable.Range(0, 200).Select(i => Low(f, Posed(f, Mood.Graze, i * 0.11), Joint.Head, Joint.Jaw)).ToList();
            Assert.True(mouth.Min() is > -0.04f and < 0.14f, $"{name}: Maul {mouth.Min():0.00} über dem Boden");
            Assert.True(mouth.Max() > mouth.Min() + 0.25f, $"{name}: sieht zwischendurch auf ({mouth.Max():0.00})");
        }
    }

    /// <summary>Von einer Stimmung zur anderen gleitet das Tier; nichts springt.</summary>
    [Test]
    public static void MoodsBlend()
    {
        var f = AnimalFigures.Of(EntityKind.Bear, Livestock.Male)!;
        var mix = new MoodMix();
        var pose = new AnimalPose();
        Vector3[]? before = null;
        float worst = 0;
        for (int i = 0; i < 600; i++)
        {
            double t = i / 60.0;
            mix.Towards(t < 1 ? Mood.Calm : t < 4 ? Mood.Threat : t < 6 ? Mood.Graze : t < 9 ? Mood.Rest : Mood.Alert, 1 / 60.0);
            AnimalMotion.Set(pose, f.Gait, 0, 0, t, 3);
            AnimalMotion.Moods(pose, f.Gait, mix, 0, t, 3);
            var at = f.Posed(pose).Positions;
            if (before is not null) worst = MathF.Max(worst, Enumerable.Range(0, at.Length).Max(k => (at[k] - before[k]).Length()));
            before = at;
        }
        Assert.True(worst < 0.16f, $"größter Sprung in einem Bild {worst:0.000} Blöcke");
    }
}
