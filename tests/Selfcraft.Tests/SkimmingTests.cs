using Selfcraft.Core.Content;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Schlittschuhe und Ski: Schwung, Bögen, Bremsen, Gefälle, Felle, Sturz, Haltung, und dass sie im Schuhfeld liegen.</summary>
public static class SkimmingTests
{
    private const double Dt = 1.0 / 60;

    private static double Speed(PlayerBody b) => (b.Velocity with { Y = 0 }).Length;

    private static PlayerBody Body(ushort gear, Vec3d at, double yaw = SpanSite.East) => new() { Position = at, Yaw = yaw, Gear = gear };

    private static void Run(PlayerBody b, ChunkMap map, double seconds, MoveInput input = default)
    {
        for (double t = 0; t < seconds; t += Dt) b.Step(map, input, Dt);
    }

    private static readonly MoveInput Ahead = new(1, 0, false, false, false), Back = new(-1, 0, false, false, false), Tuck = new(0, 0, false, true, false);

    private static ChunkMap Flat(ushort ground)
    {
        var map = SpanSite.Empty(3);
        SpanSite.Fill(map, -90, 20, -20, 90, 20, 20, ground);
        return map;
    }

    /// <summary>Hang nach Osten hinab, ein Block je <paramref name="per"/> Blöcke, oben und unten eben.</summary>
    private static ChunkMap Hill(int per, ushort ground = SnowLayers.SnowBlock)
    {
        var map = SpanSite.Empty(3);
        for (int x = -90; x <= 90; x++) SpanSite.Fill(map, x, 10, -6, x, Math.Clamp(60 - (x + 70) / per, 12, 60), 6, ground);
        return map;
    }

    [Test]
    public static void SkatesGlideOnIceAndStumbleElsewhere()
    {
        var ice = Flat(BlockIds.Ice);
        double TopOf(ushort gear)
        {
            var b = Body(gear, new(-80, 21, 0.5));
            Run(b, ice, 6, Ahead);
            return Speed(b);
        }
        double bone = TopOf(TravelIds.BoneSkates), iron = TopOf(TravelIds.IronSkates);
        Assert.True(bone is > 5.5 and < 7.5 && iron is > 8 and < 10, $"Knochen {bone:0.0}, Eisen {iron:0.0}");
        var skater = Body(TravelIds.IronSkates, new(-80, 21, 0.5));
        Run(skater, ice, 5, Ahead);
        double at = skater.Position.X;
        Run(skater, ice, 3);
        Assert.True(skater.Skims && Speed(skater) > 6 && skater.Position.X - at > 20, $"gleitet weiter: {Speed(skater):0.0}");
        Run(skater, ice, 1.5, Back);
        Assert.True(Speed(skater) < 1.6, $"gebremst: {Speed(skater):0.0}");
        var stone = Body(TravelIds.IronSkates, new(-80, 21, 0.5));
        Run(stone, Flat(BlockIds.Stone), 2, Ahead);
        Assert.True(Speed(stone) < PlayerBody.WalkSpeed * 0.5 && !stone.Skims, "auf Stein stakst man");
    }

    [Test]
    public static void TheLookBendsTheWayAndSteelTurnsTighter()
    {
        var ice = Flat(BlockIds.Ice);
        double TurnAfter(ushort gear)
        {
            var b = Body(gear, new(-60, 21, 0.5));
            Run(b, ice, 5, Ahead);
            double was = Speed(b);
            b.Yaw = SpanSite.East + 1.2; // nach links, Richtung −Z
            Run(b, ice, 0.3, default);
            Assert.True(Speed(b) < was, "der Bogen kostet Tempo");
            return Math.Atan2(-b.Velocity.Z, b.Velocity.X);
        }
        double bone = TurnAfter(TravelIds.BoneSkates), iron = TurnAfter(TravelIds.IronSkates);
        Assert.True(bone is > 0.2 and < 1 && iron > bone + 0.2, $"Knochen {bone:0.00}, Eisen {iron:0.00}");
    }

    [Test]
    public static void SkisRunDownhillFasterThanAnyoneAndBrake()
    {
        var hill = Hill(3);
        double Fastest(ushort gear, MoveInput input)
        {
            var b = Body(gear, new(-72, 61, 0.5));
            double best = 0;
            for (double t = 0; t < 14 && b.Position.X < 60; t += Dt)
            {
                b.Step(hill, b.Position.X < -68 ? Ahead : input, Dt);
                best = Math.Max(best, Speed(b));
            }
            Assert.True(b.Tumble <= 0, "ohne Sturz");
            return best;
        }
        double wood = Fastest(TravelIds.WoodSkis, default), steel = Fastest(TravelIds.SteelSkis, default), tuck = Fastest(TravelIds.SteelSkis, Tuck), skins = Fastest(TravelIds.SteelSkisSkins, default), plough = Fastest(TravelIds.SteelSkis, Back);
        Assert.True(wood is > 10 and < 17 && steel > wood + 1 && tuck > steel && skins < 9.5 && plough < 6, $"Holz {wood:0.0}, Stahl {steel:0.0}, Hocke {tuck:0.0}, Felle {skins:0.0}, Pflug {plough:0.0}");
    }

    [Test]
    public static void SkinsClimbWholeStepsAndBareSkisDoNot()
    {
        var hill = Hill(2);
        PlayerBody Up(ushort gear)
        {
            var b = Body(gear, new(20.5, 16, 0.5), SpanSite.West);
            while (!PlayerBody.Collides(hill, b.Position with { Y = b.Position.Y - 0.1 })) b.Position = b.Position with { Y = b.Position.Y - 0.1 };
            Run(b, hill, 10, Ahead);
            return b;
        }
        PlayerBody with = Up(TravelIds.WoodSkisSkins), without = Up(TravelIds.WoodSkis);
        Assert.True(with.Position.Y > without.Position.Y + 6 && Speed(with) > 1.5, $"mit Fellen {with.Position.Y:0}, ohne {without.Position.Y:0}");
        Run(with, hill, 2);
        Assert.True(Speed(with) < 0.3, "und rutscht nicht zurück");
    }

    [Test]
    public static void DeepSnowDoesNotSlowSkis()
    {
        var map = Flat(BlockIds.Dirt);
        SpanSite.Fill(map, -90, 21, -20, 90, 21, 20, SnowLayers.Block(6));
        PlayerBody ski = Body(TravelIds.WoodSkis, new(-60, 21.5, 0.5)), boots = Body(0, new(-60, 21.5, 0.5));
        ski.Poles = true;
        Run(ski, map, 5, Ahead);
        Run(boots, map, 5, Ahead);
        Assert.True(Speed(ski) > Speed(boots) * 1.6, $"Ski {Speed(ski):0.0}, Stiefel {Speed(boots):0.0}");
        Assert.True(Skimming.Above(map, ski.Position) is > 0.2 and < 0.9, "sie stehen auf dem Schnee, nicht darin");
    }

    [Test]
    public static void AWallAtSpeedIsASpill()
    {
        var ice = Flat(BlockIds.Ice);
        SpanSite.Fill(ice, 0, 21, -20, 0, 24, 20, BlockIds.Stone);
        var fast = Body(TravelIds.IronSkates, new(-50, 21, 0.5));
        double hit = 0;
        for (double t = 0; t < 12 && hit == 0; t += Dt)
        {
            fast.Step(ice, Ahead, Dt);
            hit = fast.TakeSpill();
        }
        Assert.True(hit > Skimming.SpillFrom && fast.Tumble > 1 && fast.TakeSpill() == 0, $"Sturz mit {hit:0.0}, einmal gemeldet");
        Run(fast, ice, 1, Ahead);
        Assert.True(Speed(fast) < 0.6, "er liegt noch");
        Run(fast, ice, 2, new MoveInput(-1, 0, false, false, false));
        Assert.True(fast.Position.X < -0.5, "und kommt wieder weg");
        var slow = Body(TravelIds.BoneSkates, new(-2, 21, 0.5));
        Run(slow, ice, 3, Ahead);
        Assert.Equal(0.0, slow.TakeSpill(), "langsam dagegen ist kein Sturz");
        Assert.True(Skimming.FallOf(13) < 3.5 && Skimming.FallOf(24) is > 6 and < 10, "milde, aber bei vollem Tempo spürbar");
    }

    [Test]
    public static void GearGoesOnTheFeetAndPosesStayInReach()
    {
        foreach (var d in ItemRegistry.All.Where(d => TravelIds.IsGear(d.Id)))
        {
            Assert.Equal(TravelIds.FeetSlot, ArmorRules.SlotOf(d.Id), d.Name);
            Assert.True(d.Armor is { Warmth: > 0, Protection: 0 } && Skimming.Of(d.Id) is not null, $"{d.Name}: wärmt und gleitet");
            foreach (double speed in (double[])[0, 4, 12, 22])
            foreach (float push in (float[])[0, 1])
            foreach (float brake in (float[])[0, 1])
            foreach (float fallen in (float[])[0, 0.5f, 1])
                for (float stride = 0; stride < 1; stride += 0.1f)
                {
                    var p = TravelMotion.Pose(new SkimState(d.Id, speed, 1, stride, push, brake, fallen, true));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        var hand = (side > 0 ? p.HandRight : p.HandLeft)!.Value;
                        float sin = MathF.Sin(p.Lean), cos = MathF.Cos(p.Lean);
                        var shoulder = new System.Numerics.Vector3(side * BoatMotion.ShoulderSide, p.HipHeight + BoatMotion.ShoulderAboveHip * cos, -BoatMotion.ShoulderAboveHip * sin);
                        Assert.True((hand - shoulder).Length() < BoatMotion.ArmReach + 0.06f, $"{d.Name}: Hand {(hand - shoulder).Length():0.00} bei Tempo {speed}, Takt {stride:0.0}, Schub {push}, Bremse {brake}, liegt {fallen}");
                        var foot = side > 0 ? p.FootRight : p.FootLeft;
                        Assert.True((foot - new System.Numerics.Vector3(side * 0.12f, p.HipHeight, 0)).Length() < 0.84f, $"{d.Name}: Fuß bei Takt {stride:0.0}");
                    }
                }
        }
    }
}
