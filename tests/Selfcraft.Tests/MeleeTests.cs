using Selfcraft.Core.Entities;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Kampf wie in Vintage Story, die Regeln ohne Server: Schwung, Reichweite, Sicht und Zielen.</summary>
public static class MeleeTests
{
    private const ushort Sword = 1, Axe = 2; // nur zum Unterscheiden
    private static readonly Blow Slow = new(1, 2.5, 1.0, 0.4);

    /// <summary>Lässt den Schwung laufen und schreibt auf, wann (Sekunden) er anfängt und trifft.</summary>
    private static (List<double> Starts, List<double> Hits) Play(Swing swing, double seconds, Func<double, bool> held, Func<double, bool>? aims = null,
        Action<double>? each = null, double dt = 1 / 60.0, ushort item = Sword, Blow? blow = null)
    {
        List<double> starts = [], hits = [];
        int frames = (int)System.Math.Round(seconds / dt);
        for (int i = 0; i < frames; i++)
        {
            double t = i * dt;
            each?.Invoke(t);
            var (start, hit) = swing.Tick(dt, held(t), aims?.Invoke(t) ?? true, item, blow ?? Slow);
            if (start) starts.Add(t);
            if (hit) hits.Add(t);
        }
        return (starts, hits);
    }

    [Test]
    public static void AClickHitsOnceInTheMiddleOfTheSwing()
    {
        var swing = new Swing();
        swing.Press(Sword);
        var (starts, hits) = Play(swing, 3, held: _ => false); // sofort wieder losgelassen
        Assert.True(starts.Count == 1 && hits.Count == 1, $"{starts.Count} Schwünge, {hits.Count} Treffer");
        Assert.True(System.Math.Abs(hits[0] - Slow.Hit) < 0.03, $"getroffen nach {hits[0]:0.00} s statt beim Klick");
        Assert.True(swing.Blow is null, "danach ist Ruhe");
    }

    [Test]
    public static void AClickDuringASwingIsNeverLost()
    {
        // zu jedem Zeitpunkt des ersten Schwungs noch ein kurzer Klick: Der zweite folgt immer, und zwar gleich nach dem ersten
        for (double at = 0.02; at < 1; at += 0.07)
        {
            var swing = new Swing();
            swing.Press(Sword);
            bool clicked = false;
            var (starts, hits) = Play(swing, 4, _ => false, each: t =>
            {
                if (clicked || t < at) return;
                clicked = true;
                swing.Press(Sword);
            });
            Assert.True(starts.Count == 2 && hits.Count == 2, $"Klick nach {at:0.00} s: {starts.Count} Schwünge");
            Assert.True(System.Math.Abs(starts[1] - Slow.Seconds) < 0.04, $"Klick nach {at:0.00} s: der zweite beginnt nach {starts[1]:0.00} s");
        }
    }

    [Test]
    public static void HoldingRepeatsAtThePaceOfTheWeapon()
    {
        foreach (double dt in new[] { 1 / 144.0, 1 / 60.0, 0.1, 0.24 }) // auch bei sehr wenigen Bildern bleibt der Takt
        {
            var swing = new Swing();
            swing.Press(Sword);
            var (_, hits) = Play(swing, 10, _ => true, dt: dt);
            Assert.True(hits.Count is 9 or 10, $"{1 / dt:0} Bilder je Sekunde: {hits.Count} Treffer in 10 s, erwartet 10");
        }
    }

    [Test]
    public static void HoldingOnABlockDigsInsteadOfSwinging()
    {
        var swing = new Swing();
        // ohne Klick auf ein Tier (die Taste baut gerade ab) schlägt auch eines nicht zu, das ins Bild läuft
        Assert.True(Play(swing, 2, _ => true).Hits.Count == 0, "wer abbaut, schlägt kein Huhn, das vorbeiläuft");
        // im Kampf: Weicht das Tier kurz aus dem Blick, ruht die Waffe, und mit gehaltener Taste geht es weiter
        swing.Press(Sword);
        var (_, hits) = Play(swing, 6, _ => true, aims: t => t is < 1.5 or > 4);
        Assert.True(hits.Count == 4 && hits[1] < 2 && hits[2] > 4, string.Join(" ", hits.Select(h => $"{h:0.00}")));
    }

    [Test]
    public static void AnotherWeaponBreaksTheSwingOff()
    {
        var swing = new Swing();
        swing.Press(Sword);
        Play(swing, 0.2, _ => false);
        Assert.True(Play(swing, 2, _ => false, item: Axe).Hits.Count == 0, "gewechselt: Der Hieb trifft nicht mehr");
        swing.Press(Sword);
        Play(swing, 0.2, _ => false);
        swing.Press(Axe); // gewechselt und im selben Bild geklickt
        Assert.Equal(1, Play(swing, 2, _ => false, item: Axe).Hits.Count, "der Klick mit der neuen Waffe zählt");
    }

    [Test]
    public static void AfterAShotTheClickWaits()
    {
        var swing = new Swing();
        swing.Rest(0.9); // so lange nimmt der Server nach dem Schuss keinen Angriff an
        swing.Press(Sword);
        var hits = Play(swing, 3, _ => false).Hits;
        Assert.True(hits.Count == 1 && hits[0] is >= 0.88 and < 1, "er trifft, sobald der Server ihn gelten lässt");
    }

    [Test]
    public static void ThePictureHitsWhenTheBlowHits()
    {
        foreach (var d in ItemRegistry.All)
        {
            if (d.Tool is not { } tool) continue;
            var style = Motion.StyleFor(tool);
            var blow = tool.Blow;
            Assert.True(blow.Hit > 0 && blow.Hit < blow.Seconds && blow.Seconds >= Combat.GraceSeconds, $"{d.Name}: Schwung {blow}");
            Assert.True(Motion.At(style, 0, blow) == 0 && System.Math.Abs(Motion.At(style, blow.Hit, blow) - Motion.Beats(style).Hit) < 1e-6
                        && Motion.At(style, blow.Seconds, blow) > 0.999, $"{d.Name}: Ausholen, Treffer, Ruhe");
            double last = 0;
            for (double t = 0; t <= blow.Seconds; t += 0.01)
            {
                double now = Motion.At(style, t, blow);
                Assert.True(now >= last && now <= 1, $"{d.Name}: läuft rückwärts bei {t:0.00} s");
                last = now;
            }
        }
    }

    // ---------------- Reichweite und Sicht ----------------

    /// <summary>Ebener Boden bei y = 0, dazu einzelne Blöcke.</summary>
    private sealed class Field(params (BlockPos At, ushort Id)[] extra) : IBlockAccess
    {
        public bool IsLoaded(int x, int y, int z) => true;
        public ushort GetBlock(int x, int y, int z)
        {
            foreach (var (at, id) in extra) if (at.X == x && at.Y == y && at.Z == z) return id;
            return y < 0 ? BlockIds.Stone : BlockIds.Air;
        }
    }

    private static readonly Vec3d Feet = new(0.5, 0, 0.5), Eye = Feet + new Vec3d(0, PlayerBody.EyeHeight, 0);

    private static double Gap(EntityKind kind, double away, double lower = 0)
    {
        var def = Creatures.Get(kind);
        return Melee.Gap(Feet, Eye.Y, Feet + new Vec3d(away, -lower, 0), def.HalfWidth, def.Height);
    }

    [Test]
    public static void ReachIsMeasuredToTheEdgeOfTheBody()
    {
        var wolf = Creatures.Get(EntityKind.Wolf);
        Assert.True(System.Math.Abs(Gap(EntityKind.Wolf, 2) - (2 - wolf.HalfWidth)) < 1e-9, "auf gleicher Höhe der waagerechte Abstand bis zum Fell");
        double Reach(ushort id) => ItemRegistry.Tool(id)!.Blow.Reach;
        ushort sword = Metals.Tool(Metal.Iron, MetalTool.Sword), axe = Metals.Tool(Metal.Iron, MetalTool.Axe);
        Assert.True(Blow.Fist.Reach == 1.5 && Reach(axe) == 2 && Reach(sword) == 2.5 && Reach(ItemIds.FlintSpear) == 3.5, "Hand 1,5, Beil 2, Schwert 2,5, Speer 3,5 wie in Vintage Story");
        Assert.True(Reach(ToolForms.Of(Metal.Iron, ToolForm.Pike)) > Reach(ItemIds.FlintSpear), "die Pike am weitesten");
    }

    /// <summary>Ein kleines Tier vor den Füßen trifft man mit der bloßen Hand, auch eine Stufe tiefer. Die Augen bleiben beim Schleichen auf ihrer Höhe.</summary>
    [Test]
    public static void SmallAnimalsAtTheFeetAreInReach()
    {
        foreach (var def in Creatures.All.Where(c => c.Height < 1))
        {
            double away = PlayerBody.HalfWidth + def.HalfWidth + 0.1; // dicht vor den Füßen
            Assert.True(Gap(def.Kind, away) < Blow.Fist.Reach, $"{def.Name} vor den Füßen: {Gap(def.Kind, away):0.00}");
            Assert.True(Gap(def.Kind, away, lower: 1) < Blow.Fist.Reach, $"{def.Name} eine Stufe tiefer: {Gap(def.Kind, away, 1):0.00}");
            Assert.True(Gap(def.Kind, away, lower: 3) > Blow.Fist.Reach, $"{def.Name} in der Grube: außer Reichweite");
        }
    }

    [Test]
    public static void WallsStopABlowAndGrassDoesNot()
    {
        var wolf = Creatures.Get(EntityKind.Wolf);
        var at = Feet + new Vec3d(2, 0, 0);
        bool Sees(IBlockAccess world) => Melee.Sees(world, Eye, new Vec3d(1, 0, 0), at, wolf.HalfWidth, wolf.Height);
        (BlockPos, ushort)[] Wall(ushort id, int height) => [.. from y in Enumerable.Range(0, height) from z in Enumerable.Range(-2, 5) select (new BlockPos(1, y, z), id)];
        Assert.True(Sees(new Field()), "freies Feld");
        Assert.True(!Sees(new Field(Wall(BlockIds.Stone, 3))), "hinter der Mauer");
        Assert.True(!Sees(new Field(Wall(BlockIds.Stone, 1))), "ein Wolf dicht hinter einer Mauer von einem Block ist ganz verdeckt");
        Assert.True(Melee.Sees(new Field(Wall(BlockIds.Stone, 1)), Eye, new Vec3d(1, 0, 0), at, 0.6, 1.4), "der Kopf eines Bären ragt darüber");
        foreach (ushort plant in new[] { BlockIds.TallGrass, BlockIds.Fern, BlockIds.Reed, BlockIds.BerryBush })
            Assert.True(Sees(new Field(Wall(plant, 3))), $"durch {BlockRegistry.Get(plant).Name} hindurch");
    }

    // ---------------- Zielen ----------------

    private static bool Close(double a, double b) => System.Math.Abs(a - b) < 1e-6;

    [Test]
    public static void AimGrowsAndTheWeaponAndArmorSetTheBest()
    {
        var calm = new Aiming();
        Assert.True(Close(Aiming.Best(), 0.925) && Close(Aiming.Best(0.5), 0.95), "beste Genauigkeit: 92,5 %, mit einer guten Armbrust 95 %");
        Assert.True(Close(Aiming.Best(-0.3), 1 - 0.075 / 0.7), "in Platte 89,3 %");
        Assert.True(Close(calm.Accuracy(0.2), 0.34) && Close(calm.Accuracy(0.2, pace: 0.4), 0.136), "1,7 je Sekunde, in Platte 40 % davon");
        Assert.True(Close(calm.Accuracy(0.7), 0.925), "nach gut einer halben Sekunde ist sie voll");
        Assert.True(Enumerable.Range(0, 100).All(i => calm.Accuracy(0.75 + i * 0.05) is > 0.91 and <= 0.925), "danach wackelt man nur wenig");
    }

    [Test]
    public static void WalkingAndRunningSpoilTheAim()
    {
        var aim = new Aiming();
        void Move(double seconds, bool moves, bool runs) { for (int i = 0; i < seconds * 20; i++) aim.Tick(0.05, moves, runs); }
        Move(2, moves: true, runs: false);
        Assert.True(Close(aim.Accuracy(0.7), 0.725), $"im Gehen 20 Punkte weniger: {aim.Accuracy(0.7)}");
        Move(2, moves: true, runs: true);
        Assert.True(Close(aim.Accuracy(0.7), 0.425), $"im Rennen noch 30 weniger: {aim.Accuracy(0.7)}");
        Assert.True(aim.Accuracy(0.7, bonus: 0.5) > aim.Accuracy(0.7) + 0.1, "eine gute Waffe verzeiht mehr");
        Move(0.2, moves: false, runs: false);
        Assert.True(aim.Accuracy(0.7) is > 0.5 and < 0.925, "nach dem Stehenbleiben braucht es einen Moment");
        Move(0.5, moves: false, runs: false);
        Assert.True(Close(aim.Accuracy(0.7), 0.925), "dann ist man wieder ruhig");

        Assert.True(!Aiming.Moves(0) && Aiming.Moves(PlayerBody.SneakSpeed) && !Aiming.Runs(PlayerBody.WalkSpeed, 1) && Aiming.Runs(PlayerBody.SprintSpeed, 1), "stehen, schleichen, gehen, rennen");
        Assert.True(Aiming.Runs(PlayerBody.SprintSpeed * 0.58, 0.58), "auch in Platte ist Rennen Rennen");
    }

    [Test]
    public static void TheShotLandsInsideTheMarks()
    {
        var rng = new Random(5);
        foreach (double accuracy in new[] { 0, 0.5, 0.925, 1 })
        {
            double most = Aiming.Angle(accuracy), widest = 0;
            for (int i = 0; i < 2000; i++)
            {
                var (yaw, pitch) = Aiming.Scatter(1, 0.1, accuracy, rng);
                widest = System.Math.Max(widest, System.Math.Max(System.Math.Abs(yaw - 1), System.Math.Abs(pitch - 0.1)));
            }
            Assert.True(widest <= most + 1e-9 && widest >= most * 0.9, $"Genauigkeit {accuracy}: bis {widest:0.000} daneben, das Fadenkreuz zeigt {most:0.000}");
        }
    }

    [Test]
    public static void ALoadedCrossbowIsAlreadyAimed()
    {
        var aim = new Aiming();
        var crossbow = Hunting.LauncherOf(ItemIds.Crossbow)!;
        var bow = Hunting.LauncherOf(ItemIds.LongBow)!;
        Assert.True(Close(aim.Of(crossbow, 0, default), Aiming.Best(crossbow.Accuracy)), "sie schießt beim Klick, so genau, wie sie kann");
        Assert.True(aim.Of(bow, 0.1, default) < 0.2 && Close(aim.Of(bow, 0.7, default), Aiming.Best(bow.Accuracy)), "den Bogen muss man erst spannen");
        var plate = ArmorParts.BurdenOf(ArmorForm.Plate);
        Assert.True(aim.Of(bow, 0.3, plate) < aim.Of(bow, 0.3, default) - 0.2 && aim.Of(crossbow, 0, plate) < aim.Of(crossbow, 0, default), "Platte stört beides");
    }
}
