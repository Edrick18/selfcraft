using System.Numerics;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Hund, Katze und Maus als Figur: jede Rasse anders, jede Haltung auf dem Boden, das Halsband am Hals, die graue Schnauze im Alter.</summary>
public static class PetFigureTests
{
    private static readonly EntityKind[] Kinds = [EntityKind.Dog, EntityKind.Cat];

    private static IEnumerable<(string Name, EntityKind Kind, byte Variant, byte Breed, Figure Figure)> All() =>
        Kinds.SelectMany(k => Enumerable.Range(0, Breeds.Count(k)).SelectMany(b => Enumerable.Range(0, 4).Select(v => (Breeds.Name(k, (byte)b, (byte)v), k, (byte)v, (byte)b, AnimalFigures.Of(k, (byte)v, (byte)b)!))));

    private static Vector3[] Posed(Figure f, EntityKind kind, byte variant, PetPose what, double t, float happy = 0, int seed = 3)
    {
        var pose = new AnimalPose();
        AnimalMotion.Set(pose, f.Gait, 0, 0, t, seed);
        AnimalMotion.Pet(pose, f.Gait, what, kind == EntityKind.Cat, Livestock.IsYoung(variant), happy, 0, t, t, seed);
        return f.Posed(pose).Positions;
    }

    private static float Low(Figure f, Vector3[] at, params Joint[] parts) => Enumerable.Range(0, at.Length).Where(i => parts.Length == 0 || parts.Contains(f.Parts[i])).Min(i => at[i].Y);
    private static float High(Figure f, Vector3[] at, params Joint[] parts) => Enumerable.Range(0, at.Length).Where(i => parts.Contains(f.Parts[i])).Max(i => at[i].Y);

    [Test]
    public static void EveryBreedIsItsOwnAnimal()
    {
        foreach (var kind in Kinds)
        {
            Assert.True(Breeds.Count(kind) >= 4, $"{kind}: mindestens vier Rassen");
            var figures = Enumerable.Range(0, Breeds.Count(kind)).Select(b => AnimalFigures.Of(kind, Livestock.Male, (byte)b)!).ToArray();
            for (int a = 0; a < figures.Length; a++)
                for (int b = a + 1; b < figures.Length; b++)
                    Assert.True(!figures[a].Pixels.SequenceEqual(figures[b].Pixels), $"{kind} {a} und {b} sehen gleich aus");
        }
        // vier Hunde mit verschiedenem Bau, nicht nur anderem Fell
        var shapes = new[] { Breeds.HerdDog, Breeds.HuntDog, Breeds.GuardDog, Breeds.SledDog }.Select(b => AnimalFigures.Of(EntityKind.Dog, Livestock.Male, b)!).ToArray();
        for (int a = 0; a < shapes.Length; a++)
            for (int b = a + 1; b < shapes.Length; b++) Assert.True(!shapes[a].Positions.SequenceEqual(shapes[b].Positions), $"Hunde {a} und {b}: derselbe Bau");
    }

    /// <summary>In jeder Haltung, zu jeder Zeit und auf beiden Seiten: Nichts steckt im Boden, und es schwebt auch nicht.</summary>
    [Test]
    public static void NoPoseSinksOrFloats()
    {
        var wrong = new List<string>();
        foreach (var (name, kind, variant, breed, f) in All())
            foreach (var what in Enum.GetValues<PetPose>())
                for (int seed = 2; seed <= 3; seed++)
                {
                    float deep = 0, high = 0;
                    for (double t = 0; t < 12; t += 0.29)
                    {
                        float low = Low(f, Posed(f, kind, variant, what, t, seed == 2 ? 1 : 0, seed));
                        (deep, high) = (Math.Min(deep, low), Math.Max(high, low));
                    }
                    if (deep < -0.06f || high > 0.05f) wrong.Add($"{name} {variant} {what}: {deep:0.000} bis {high:0.000}");
                }
        Assert.True(wrong.Count == 0, $"{wrong.Count}: {string.Join("; ", wrong.Take(24))}");
    }

    [Test]
    public static void PosesLookLikeWhatTheyAre()
    {
        foreach (var (name, kind, variant, breed, f) in All())
        {
            float Body(PetPose p) => High(f, Posed(f, kind, variant, p, 1), Joint.Body);
            float Eyes(PetPose p, double t = 1) => High(f, Posed(f, kind, variant, p, t), Joint.Eyes);
            float leg = f.Gait.LegLength * f.Scale, stand = Body(PetPose.None);
            Assert.True(Body(PetPose.Lie) < stand - 0.4f * leg, $"{name}: liegt");
            Assert.True(Eyes(PetPose.Sleep) < Eyes(PetPose.Lie) - 0.1f * leg, $"{name}: legt zum Schlafen den Kopf ab");
            Assert.True(Eyes(PetPose.Sit) > Eyes(PetPose.Lie) + 0.2f * leg, $"{name}: sitzt höher, als es liegt");
            var sit = Posed(f, kind, variant, PetPose.Sit, 1);
            Assert.True(Low(f, sit, Joint.BackLeftFoot) is > -0.05f and < 0.06f && Low(f, sit, Joint.FrontLeftFoot) is > -0.05f and < 0.05f, $"{name}: sitzt auf allen vier Pfoten");
            if (kind == EntityKind.Dog)
            {
                var point = Posed(f, kind, variant, PetPose.Point, 1);
                Assert.True(Math.Max(Low(f, point, Joint.FrontLeftFoot), Low(f, point, Joint.FrontRightFoot)) > 0.06f * f.Scale, $"{name}: hebt beim Vorstehen einen Lauf");
                float still = Posed(f, kind, variant, PetPose.None, 1).Zip(Posed(f, kind, variant, PetPose.None, 1.1)).Max(p => (p.First - p.Second).Length());
                float wags = Posed(f, kind, variant, PetPose.None, 1, 1).Zip(Posed(f, kind, variant, PetPose.None, 1.1, 1)).Max(p => (p.First - p.Second).Length());
                Assert.True(wags > still + 0.05f * f.Scale, $"{name}: wedelt ({wags:0.00} statt {still:0.00})");
            }
            else Assert.True(High(f, Posed(f, kind, variant, PetPose.None, 1, 1), Joint.TailTip) > stand + 0.1f * f.Scale, $"{name}: trägt den Schwanz hoch, wenn sie sich freut");
        }
    }

    /// <summary>Das Halsband hängt am selben Gerüst, liegt am Hals an und ist von außen zu sehen; im Alter ändert sich nur das Fell.</summary>
    [Test]
    public static void CollarsFitAndOldOnesTurnGrey()
    {
        foreach (var (name, kind, variant, breed, f) in All())
        {
            var collar = AnimalFigures.PetCollar(kind, variant, breed, 0);
            Assert.True(collar.Joints.SequenceEqual(f.Joints) && collar.Scale == f.Scale, $"{name}: Halsband und Tier brauchen dieselben Gelenke");
            Assert.True(collar.Parts.All(p => p == Joint.Neck) && collar.Indices.Length / 3 is > 40 and < 200, $"{name}: nur der Hals, {collar.Indices.Length / 3} Dreiecke");
            // Breite und Höhe des Bandes gegen den Hals und den Rumpf
            float band = collar.Positions.Max(p => p.X), body = f.Positions.Where((_, i) => f.Parts[i] is Joint.Body or Joint.Neck).Max(p => p.X);
            Assert.True(band < body * 1.35f && band > body * 0.35f, $"{name}: Halsband {band:0.000} breit, der Körper {body:0.000}");
            var old = AnimalFigures.OldPet(kind, variant, breed);
            Assert.True(old.Positions.SequenceEqual(f.Positions) && !old.Pixels.SequenceEqual(f.Pixels), $"{name}: im Alter grau, sonst gleich");
        }
        var red = AnimalFigures.PetCollar(EntityKind.Dog, Livestock.Male, 0, 1 + (int)Dye.Red);
        Assert.True(!red.Pixels.SequenceEqual(AnimalFigures.PetCollar(EntityKind.Dog, Livestock.Male, 0, 1 + (int)Dye.Blue).Pixels), "gefärbte Bänder");
    }

    /// <summary>Alle Tiere, alt und jung, dazu achtzig verschiedene Halsbänder passen neben allem anderen ins Sammelbild.</summary>
    [Test]
    public static void OldPetsAndCollarsFitOnTheSheet()
    {
        var sheet = new FigureSheet();
        var sizes = All().SelectMany(a => new[] { a.Figure, AnimalFigures.OldPet(a.Kind, a.Variant, a.Breed) })
            .Concat(All().Take(40).SelectMany(a => new[] { 0, 2 }.Select(h => AnimalFigures.PetCollar(a.Kind, a.Variant, a.Breed, h)))).ToArray();
        foreach (var f in sizes) Assert.True(sheet.Place(f.TextureWidth, f.TextureHeight) is not null, "Platz");
        Console.WriteLine($"  Haustiere: {sizes.Length} Figuren belegen {sheet.Bottom} von {FigureSheet.Height} Zeilen");
        Assert.True(sheet.Bottom < FigureSheet.Height * 0.3, $"{sheet.Bottom} Zeilen");
    }
}
