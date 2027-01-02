using Selfcraft.Core.Entities;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Kein Tier bleibt an einem Ort hängen, aus dem es ruhig nicht mehr herauskommt; im Pferch bleibt es trotzdem.</summary>
public static class StrayingTests
{
    private static readonly EntityKind[] Kinds = [EntityKind.Cattle, EntityKind.Deer, EntityKind.Pig, EntityKind.Goat, EntityKind.Sheep, EntityKind.Hare, EntityKind.Chicken, EntityKind.Wolf, EntityKind.Bear];

    private static byte Adult(EntityKind kind) => kind switch { EntityKind.Chicken => Chickens.Hen, EntityKind.Hare => 0, _ => Livestock.Female };

    /// <summary>Umherstreifend steigt jedes Tier eine Stufe hinauf: In einer Mulde, einen Block tief, bleibt keines.</summary>
    [Test]
    public static void CalmAnimalsClimbOutOfAHollow() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-38, -38));
        f.Server.FillForTest(f.Feet.Offset(-2, -1, -2), f.Feet.Offset(2, -1, 2), BlockIds.Air);
        foreach (var kind in Kinds)
        {
            f.Server.RemoveCreaturesNearForTest(f.At(0, 0), 200);
            int id = f.Put(kind, Adult(kind), 0, 0, fed: 0.9);
            f.Run(1);
            Assert.True(f.Beast(id).At.Y < f.Feet.Y - 0.5, $"{kind} steht in der Mulde");
            double after = f.Run(300, _ => f.Beast(id).At.Y > f.Feet.Y - 0.1);
            Assert.True(after < 300, $"{kind} ist nach fünf Minuten noch in der Mulde");
        }
    });

    /// <summary>Steht die Herde hinter einer Wand, läuft es nicht immer wieder dagegen, sondern sucht einen Weg daran vorbei.</summary>
    [Test]
    public static void AWallBetweenItAndItsHerdDoesNotHoldIt() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-38, -38));
        // Ein Winkel, offen nach Westen und Süden; die Herde steht nordöstlich davon und kann nicht fort
        f.Server.FillForTest(f.Feet.Offset(-3, 0, -1), f.Feet.Offset(1, 2, -1), BlockIds.Stone);
        f.Server.FillForTest(f.Feet.Offset(1, 0, -1), f.Feet.Offset(1, 2, 3), BlockIds.Stone);
        for (int d = -2; d <= 2; d++)
            foreach (var (x, z) in new[] { (d, -2), (d, 2), (-2, d), (2, d) }) f.Server.FillForTest(f.Feet.Offset(x + 12, 0, z - 12), f.Feet.Offset(x + 12, 0, z - 12), BlockIds.WattleFence);
        int lost = f.Put(EntityKind.Deer, Livestock.Female, 0, 0, herd: 77);
        for (int k = 0; k < 3; k++) f.Put(EntityKind.Deer, Livestock.Female, 11 + k, -12, herd: 77);
        double after = f.Run(600, _ => f.Beast(lost).At is var at && (at.X > f.Feet.X + 2 || at.Z < f.Feet.Z - 1));
        Assert.True(after < 600, $"nach zehn Minuten steht es noch im Winkel ({f.Beast(lost).At - f.At(0, 0)})");
    });

    /// <summary>
    /// Ein Spieltag: Wilde Tiere auf einem Absatz drei Blöcke über dem Boden sind danach unten und unverletzt, ein zahmes wartet auf seinen Menschen. Im
    /// Pferch bleiben alle, auch wenn innen eine Stufe am Zaun steht und jemand sie herumjagt.
    /// </summary>
    [Test]
    public static void StrandedAnimalsGetDownWithinADayAndPensHold() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-38, -38));
        EntityKind[] wild = [EntityKind.Deer, EntityKind.Cattle, EntityKind.Hare, EntityKind.Wolf, EntityKind.Pig];
        var ledges = new List<(EntityKind Kind, int Id)>();
        for (int k = 0; k <= wild.Length; k++)
        {
            int x = -25 + 10 * k;
            f.Server.FillForTest(f.Feet.Offset(x - 1, 0, -21), f.Feet.Offset(x + 1, 2, -19), BlockIds.Stone);
            var kind = k < wild.Length ? wild[k] : EntityKind.Sheep;
            ledges.Add((kind, f.Server.SpawnAnimalForTest(kind, Adult(kind), f.At(x, -20, 3), k < wild.Length ? 0 : 4)));
            f.Server.SetFedForTest(ledges[k].Id, 0.9);
        }
        for (int d = -6; d <= 6; d++)
            foreach (var (x, z) in new[] { (d, -6), (d, 6), (-6, d), (6, d) }) f.Server.FillForTest(f.Feet.Offset(x, 0, z + 15), f.Feet.Offset(x, 0, z + 15), BlockIds.WattleFence);
        f.Server.FillForTest(f.Feet.Offset(-5, 0, 17), f.Feet.Offset(5, 0, 20), BlockIds.Stone); // die Stufe am Zaun
        f.Server.FillForTest(f.Feet.Offset(3, 0, 10), f.Feet.Offset(5, 0, 16), BlockIds.Stone);
        var penned = Kinds.Where(k => k is not (EntityKind.Wolf or EntityKind.Bear)).SelectMany(k => new[] { 0, 4 }.Select(g => (Kind: k, Id: f.Put(k, Adult(k), -2, 12, generation: g)))).ToList();

        float whole = ledges.Sum(a => f.Beast(a.Id).Health);
        var down = new double[ledges.Count];
        bool climbed = false;
        f.Run(f.Server.SecondsPerDayForTest, t =>
        {
            for (int k = 0; k < down.Length; k++)
                if (down[k] == 0 && f.Beast(ledges[k].Id).At.Y < f.Feet.Y + 0.5) down[k] = t;
            climbed |= penned.Any(a => f.Beast(a.Id).At.Y > f.Feet.Y + 0.9);
            return false;
        });
        f.Run(120, t => { f.Walk(f.At(System.Math.Sin(t * 1.1) * 5, 15 + System.Math.Cos(t * 1.7) * 5, 1.1)); return false; });
        Console.WriteLine($"  Absatz: unten nach {string.Join(", ", ledges.Zip(down, (a, t) => $"{a.Kind} {t:0} s"))}");
        for (int k = 0; k < wild.Length; k++) Assert.True(down[k] > 0, $"{wild[k]} ist nach einem Tag noch oben");
        Assert.True(down[^1] == 0, "das zahme Schaf bleibt, wo man es hingestellt hat");
        Assert.True(ledges.Sum(a => f.Beast(a.Id).Health) == whole, "keines tut sich dabei weh");
        var gone = penned.Where(a => f.Beast(a.Id).At is var at && (System.Math.Abs(at.X - f.At(0, 0).X) > 6 || System.Math.Abs(at.Z - f.At(0, 15).Z) > 6)).ToList();
        Assert.True(climbed && gone.Count == 0, $"auf der Stufe waren sie ({climbed}), aber über den Zaun: {string.Join(", ", gone.Select(a => a.Kind))}");
    });

    /// <summary>
    /// In Panik gegen den Zaun: Jede Zaunart und jedes geschlossene Tor hält alle Tiere jeder Rasse und jeden Alters, von innen wie von außen, auch wenn
    /// ringsum Blöcke, halbe Stufen oder beides aufeinander daran stehen und Schläge sie dagegen schleudern. Eine Mauer von zwei Blöcken hält sie ohne
    /// Schläge ebenso.
    /// </summary>
    [Test]
    public static void NoPanicCarriesAnyBreedOverAFence() => BeastTests.Run(f =>
    {
        // Friedhofszäune sind in jedem Gestein gleich gebaut; durch Spanndraht, Stacheldraht und stromlose Litze kommt manches Tier mit Absicht (PastureTests)
        ushort[] fences = [.. Fences.All.Where(id => !Graves.IsFence(id) || Graves.RockOf(id) == 0), .. Fences.AllGates];
        fences = [.. fences.Where(id => !Core.Content.Animals.PastureRules.IsSparse(id))];
        Assert.True(fences.All(Gates.HoldsAnimals), "alle halten Tiere");
        f.Walk(f.At(-38, -38));
        void Set(int x, int up, int z, ushort id) => f.Server.FillForTest(f.Feet.Offset(x, up, z), f.Feet.Offset(x, up, z), id);
        ushort slab = Shapes.Slab(0);
        string[] pens = ["ohne Stufe", "Blöcke daran", "halbe Stufen daran", "halbe Stufen auf Blöcken", "Mauer aus zwei Blöcken"];
        int cell = 0;
        var animals = new List<(int Pen, bool Inside, string Name, int Id)>();
        var rng = new Random(3);
        for (int p = 0; p < pens.Length; p++)
        {
            int cx = -24 + 12 * p;
            for (int x = -4; x <= 4; x++)
            for (int z = -4; z <= 4; z++)
            {
                int ring = System.Math.Max(System.Math.Abs(x), System.Math.Abs(z));
                if (ring == 3 && p < 4) Set(cx + x, 0, z, fences[cell++ % fences.Length]);
                else if (ring == 3) { Set(cx + x, 0, z, BlockIds.Stone); Set(cx + x, 1, z, BlockIds.Stone); }
                else if (ring is 2 or 4 && p is 1 or 3) { Set(cx + x, 0, z, BlockIds.Stone); if (p == 3 && ((x + z) & 1) == 0) Set(cx + x, 1, z, slab); }
                else if (ring is 2 or 4 && p == 2) Set(cx + x, 0, z, slab);
            }
            foreach (var kind in Kinds)
                for (byte breed = 0; breed < Breeds.Count(kind); breed++)
                    foreach (byte variant in new[] { Livestock.Female, Livestock.Male, Livestock.Baby })
                        foreach (var (inside, generation) in new[] { (true, 0), (true, 4), (false, 0) })
                        {
                            double turn = rng.NextDouble() * System.Math.Tau;
                            var at = inside ? f.At(cx, 0) : f.At(cx + System.Math.Cos(turn) * 6.5, System.Math.Sin(turn) * 6.5, 1);
                            animals.Add((p, inside, $"{kind} {breed}/{variant}{(generation > 0 ? " zahm" : "")}", f.Server.SpawnAnimalForTest(kind, variant, at, generation, 0, breed)));
                        }
        }
        Assert.True(cell >= fences.Length, "jede Art kommt vor");
        var over = new HashSet<string>();
        f.Run(120, t =>
        {
            if (t % 1 != 0) return false;
            var scares = new List<(int, Vec3d)>();
            foreach (var a in animals)
            {
                if (!f.Lives(a.Id)) continue;
                var at = f.Beast(a.Id).At;
                var way = at - f.At(-24 + 12 * a.Pen, 0);
                double off = System.Math.Max(System.Math.Abs(way.X), System.Math.Abs(way.Z)), turn = rng.NextDouble() * System.Math.Tau;
                if (a.Inside ? off > 3.5 : off < 2.5) over.Add($"{pens[a.Pen]}: {a.Name} {(a.Inside ? "hinaus" : "hinein")}");
                scares.Add((a.Id, a.Inside ? at + new Vec3d(System.Math.Cos(turn), 0, System.Math.Sin(turn)) : at + new Vec3d(way.X, 0, way.Z)));
            }
            var wall = animals.Where(a => a.Pen == 4).Select(a => a.Id).ToHashSet();
            f.Server.PanicForTest(scares.Where(s => wall.Contains(s.Item1)));
            f.Server.PanicForTest(scares.Where(s => !wall.Contains(s.Item1)), blow: t % 3 == 0 ? 6 : 0);
            return false;
        });
        Assert.True(over.Count == 0, $"{over.Count} von {animals.Count} kamen hinüber: {string.Join(", ", over.Order().Take(12))}");
    });

    /// <summary>
    /// Nur Landtiere hält der Zaun so hoch auf: Monster springen vom Block daneben hinüber wie immer, Vögel fliegen darüber und Frösche hüpfen. Über einen
    /// Steg gehen auch Tiere, ob er aus Blöcken oder halben Stufen ist, einen Block breit oder mehr. Der Ochse vor Karren oder Pflug hat denselben Körper.
    /// </summary>
    [Test]
    public static void OnlyLandAnimalsStayPennedAndBridgesWork() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-38, -38));
        void Row(int x, int up, int z0, int z1, ushort id) => f.Server.FillForTest(f.Feet.Offset(x, up, z0), f.Feet.Offset(x, up, z1), id);
        double Comes(EntityKind kind, double z, double up, bool flies = false) => f.Server.WayOfForTest(kind, f.At(-3, z, up), new Vec3d(1, 0, 0), flies).X - f.At(0, 0).X;
        Row(0, 0, -20, 20, BlockIds.StoneFence);
        for (int up = 0; up < 2; up++)
            for (int x = -4; x < 0; x++) { if (up == 0) Row(x, up, -20, 20, BlockIds.Stone); else Row(x, up, 6, 20, BlockIds.Stone); } // im Süden zwei hoch
        EntityKind[] land = [.. Kinds], monsters = [EntityKind.Mudwalker, EntityKind.Crawler, EntityKind.Spitter, EntityKind.Scurrier], birds = [EntityKind.Gull, EntityKind.Heron, EntityKind.Duck, EntityKind.Frog];
        foreach (var kind in land)
            foreach (double z in new[] { 0.0, 10 })
                Assert.True(Comes(kind, z, z > 5 ? 2 : 1) < -0.5, $"{kind} bleibt auf seiner Seite, {(z > 5 ? "zwei Blöcke" : "ein Block")} neben dem Zaun");
        foreach (var kind in monsters) Assert.True(Comes(kind, 0, 1) > 1, $"{kind} springt vom Block hinüber");
        foreach (var kind in birds) Assert.True(Comes(kind, 0, 2.2, flies: true) > 5, $"{kind} fliegt darüber");

        // Stege aus halben Stufen (Füße auf 2,5) und aus Blöcken (auf 3), einen, zwei und fünf Blöcke breit, begangen in der Mitte und am Rand
        f.Server.FillForTest(f.Feet.Offset(-4, 1, 6), f.Feet.Offset(-1, 1, 20), BlockIds.Air);
        foreach (var (slab, wide, z) in new[] { (true, 1, -19), (true, 2, -15), (true, 5, -10), (false, 1, -2), (false, 2, 3), (false, 5, 9) })
        {
            for (int x = -5; x <= 12; x++) Row(x, 2, z, z + wide - 1, slab ? Shapes.Slab(0) : BlockIds.Stone);
            foreach (var kind in land)
                foreach (double at in new[] { z + (wide - 1) / 2.0, z - 0.45, z + wide - 0.55 })
                    Assert.True(Comes(kind, at, slab ? 2.5 : 3) > 5, $"{kind} geht über den Steg, {wide} breit, {(slab ? "halbe Stufen" : "Blöcke")}, {at - z:0.00} vom Anfang");
        }
    });

    /// <summary>Am Hang über einem Zaun hängt kein Tier in der Luft, und fällt eines auf den Zaun, kommt es herunter, auch ein zahmes.</summary>
    [Test]
    public static void NobodyHangsAboveAFence() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-38, -38));
        f.Server.FillForTest(f.Feet.Offset(-5, 0, -5), f.Feet.Offset(5, 2, 5), BlockIds.Stone); // drei hoch, der Zaun gleich am Fuß
        for (int d = -6; d <= 6; d++)
            foreach (var (x, z) in new[] { (d, -6), (d, 6), (-6, d), (6, d) }) f.Server.FillForTest(f.Feet.Offset(x, 0, z), f.Feet.Offset(x, 0, z), BlockIds.WattleFence);
        f.Server.FillForTest(f.Feet.Offset(-20, 0, 20), f.Feet.Offset(20, 0, 20), BlockIds.WattleFence);
        var hill = Kinds.Select(k => (Kind: k, Id: f.Server.SpawnAnimalForTest(k, Adult(k), f.At(0, 0, 3)))).ToList();
        var fallen = Kinds.Select((k, i) => (Kind: k, Id: f.Server.SpawnAnimalForTest(k, Adult(k), f.At(-16 + 4 * i, 20, 6), 4))).ToList();
        var rng = new Random(4);
        var held = new Dictionary<int, (Vec3d At, int Ticks)>();
        var down = new double[fallen.Count];
        f.Run(60, t =>
        {
            for (int k = 0; k < down.Length; k++)
                if (down[k] == 0 && f.Beast(fallen[k].Id).At.Y < f.Feet.Y + 0.5) down[k] = t;
            if (t % 1 == 0)
                f.Server.PanicForTest([.. hill.Select(a => { double turn = rng.NextDouble() * System.Math.Tau; return (a.Id, f.Beast(a.Id).At + new Vec3d(System.Math.Cos(turn), 0, System.Math.Sin(turn))); })], blow: t % 3 == 0 ? 6 : 0);
            foreach (var (kind, id) in hill)
            {
                var at = f.Beast(id).At;
                var (was, ticks) = held.GetValueOrDefault(id, (at, 0));
                double up = at.Y - f.Feet.Y;
                bool onGround = up is < 0.01 or > 2.99 and < 3.01 or > 1.99 and < 2.01; // Boden, Hügel oder oben auf dem Zaun
                held[id] = (at, !onGround && System.Math.Abs(at.Y - was.Y) < 0.001 ? ticks + 1 : 0);
                Assert.True(held[id].Ticks < 5, $"{kind} hängt {up:0.00} über dem Boden");
            }
            return false;
        });
        for (int k = 0; k < down.Length; k++) Assert.True(down[k] is > 0 and < 15, $"{fallen[k].Kind} kommt erst nach {down[k]:0} s vom Zaun (0: gar nicht)"); // spätestens mit dem zweiten Ziel
    });

    /// <summary>Fünf Blöcke tief springt ein Reh nur, wenn der Verfolger direkt dahinter ist.</summary>
    [Test]
    public static void OnlyThePressedJumpDeep() => BeastTests.Run(f =>
    {
        f.Server.FillForTest(f.Feet.Offset(-6, 0, -4), f.Feet.Offset(6, 4, 4), BlockIds.Stone);
        int far = 0, close = 0;
        for (int round = 0; round < 12; round++)
        {
            bool follows = round % 2 == 1;
            f.Server.RemoveCreaturesNearForTest(f.At(0, 0), 200);
            f.Walk(f.At(-30, 0));
            int deer = f.Server.SpawnAnimalForTest(EntityKind.Deer, Livestock.Female, f.At(0, 0, 5));
            f.Run(0.5);
            f.Run(4, t =>
            {
                var at = f.Beast(deer).At - f.At(0, 0);
                if (t < 0.5 || follows) f.Walk(f.At(at.X - 2, at.Z + System.Math.Sin(t * 12), 5)); // rennt dicht dahinter
                else f.Walk(f.At(-30, 0));
                return at.Y < 4.5;
            });
            if (f.Beast(deer).At.Y < f.Feet.Y + 4.5) { if (follows) close++; else far++; }
        }
        Assert.True(far == 0 && close >= 4, $"von je sechs: gejagt springen {close}, ohne Verfolger {far}");
    });

    /// <summary>In einer Grube und auf einer Felsnadel erscheint kein Tier, auf freiem Feld, in einer Mulde und am Wasser schon.</summary>
    [Test]
    public static void NoAnimalAppearsWhereItCannotGetAway() => BeastTests.Run(f =>
    {
        bool Away(int x, int z, int up = 0) => f.Server.GetsAwayForTest(f.Feet.Offset(x, up, z));
        f.Server.FillForTest(f.Feet.Offset(-22, -2, -2), f.Feet.Offset(-18, -1, 2), BlockIds.Air); // zwei tief
        f.Server.FillForTest(f.Feet.Offset(-2, -1, -2), f.Feet.Offset(2, -1, 2), BlockIds.Air); // eins tief
        f.Server.FillForTest(f.Feet.Offset(18, 0, -2), f.Feet.Offset(22, 1, 2), BlockIds.Stone); // zwei hoch
        Assert.True(Away(10, 10) && Away(0, 0, -1) && Away(0, 0, 2), "freies Feld und flache Mulde");
        Assert.True(!Away(-20, 0, -2) && !Away(-20, 0, 1) && !Away(20, 0, 2), "Grube, auch wenn die Herde erst hineinfällt, und Felsnadel");
        f.Server.FillForTest(f.Feet.Offset(-18, -2, 0), f.Feet.Offset(-18, -2, 0), BlockIds.Stone); // eine Stufe hinaus
        Assert.True(Away(-20, 0, -2), "über eine Stufe geht es hinaus");
    });

    /// <summary>Hungrig und keine Beute weit und breit: Das Rudel zieht weiter, beisammen. Satt bleibt es in der Gegend.</summary>
    [Test]
    public static void HungryHuntersWithoutPreyMoveOn() => BeastTests.Run(f =>
    {
        f.Walk(f.At(-38, -38));
        double Farthest(double fed)
        {
            f.Server.RemoveCreaturesNearForTest(f.At(0, 0), 300);
            int[] pack = [.. Enumerable.Range(0, 3).Select(k => f.Put(EntityKind.Wolf, Livestock.Female, k * 2, 0, fed: fed, herd: 78))];
            double far = 0;
            f.Run(Hunger.Patience + 100, _ => { far = System.Math.Max(far, pack.Where(f.Lives).Min(id => (f.Beast(id).At - f.At(0, 0)).Length)); return false; });
            return far;
        }
        // Beides streut (gemessen 41 ± 5 und 21 ± 8), deshalb je sechs Runden; bei gut 45 Blöcken endet hier das geladene Land
        double hungry = Enumerable.Range(0, 6).Average(_ => Farthest(0.1)), sated = Enumerable.Range(0, 6).Average(_ => Farthest(0.95));
        Assert.True(hungry > 32 && sated < 32, $"hungrig kommt das ganze Rudel {hungry:0} Blöcke weit, satt {sated:0}");
    });
}
