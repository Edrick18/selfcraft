using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Großen im Meer und die Vögel am Wasser: Jede Art ist überall bekannt, bleibt, wo sie hingehört, und benimmt sich wie sie selbst.</summary>
public static partial class WaterCreatureTests
{
    /// <summary>Wer eine Art anhängt und eine Stelle vergisst, merkt es hier: Kennung, Werte, Gewässer, Figur, Stimme oder Schweigen, Fischgegenstand.</summary>
    [Test]
    public static void EveryNewKindIsKnownEverywhere()
    {
        // alles ab dem Krebs ist ein Wassertier, außer den Landtieren und Schmetterlingen des Pakets Wildlife (ab 70) und den Haustieren (52 bis 54) und den Monstern
        var kinds = Enum.GetValues<EntityKind>().Where(k => k >= EntityKind.Crayfish && !Core.Content.NewAnimals.Is(k) && !Core.Entities.Pets.IsOurs(k) && Creatures.TryGet(k)?.Category != CreatureCategory.Monster && k != EntityKind.Butterfly).ToList();
        var last = kinds.Max();
        Assert.Equal(last, WaterCreatures.Last, "WaterCreatures.Last ist die letzte Kennung der Wassertiere");
        Assert.Equal(last - EntityKind.Crayfish + 1, WaterCreatures.Homes.Length, "zu jeder ein Gewässer");
        foreach (var kind in kinds)
        {
            Assert.True(WaterCreatures.Is(kind) && Creatures.IsCreature(kind), $"{kind}: ein Wassertier");
            var def = Creatures.TryGet(kind) ?? throw new InvalidOperationException($"{kind} hat keine Werte");
            Assert.True(Creatures.Find(def.Name) == def, $"{def.Name}: beim Namen zu rufen");
            var figure = AnimalFigures.Of(kind) ?? throw new InvalidOperationException($"{def.Name} hat keine Figur");
            Assert.True(figure.Gait.Kind != GaitKind.Walker, $"{def.Name}: eigene Bewegung statt der eines Landtiers");
        }
        Assert.Equal(Enum.GetValues<FishKind>().Length, Fishes.All.Length, "zu jeder Fischart Werte");
        foreach (var kind in Enum.GetValues<FishKind>())
        {
            var def = Fishes.Get(kind);
            Assert.Equal(kind, def.Kind, "Reihenfolge der Fische");
            ushort item = Fishes.ItemOf(kind);
            Assert.True(FishItems.All.Contains(item) && Fishes.OfItem(item) == def && ItemRegistry.Known(item), $"{def.Name}: Gegenstand");
            Assert.True(FishFigures.Of(kind) is not null, $"{def.Name}: Figur");
        }
    }

    /// <summary>Leben des Tiers auf dem Server, 0, wenn es fort ist.</summary>
    private static float Health(Shore w, int id)
    {
        float health = 0;
        w.Server.TickWaterCreaturesForTest(1, (all, _) => health = all.FirstOrDefault(a => a.Id == id)?.Health ?? 0);
        return health;
    }

    // ---------------- Im Wasser ----------------

    /// <summary>Alle Großen bleiben im Becken: Sie verlassen das Wasser nicht (nur der Delfin springt), stecken nirgends fest und kommen herum.</summary>
    [Test]
    public static void TheBigOnesKeepToTheWater()
    {
        using var w = new Shore();
        var pool = w.Pool(8, 24);
        w.Go(new Vec3d(pool.X - 3, pool.Y + 40, pool.Z - 3));
        double top = pool.Y + 7 + BlockRegistry.LiquidHeight(BlockIds.Water);
        var middle = new Vec3d(pool.X + 12.5, pool.Y + 7, pool.Z + 12.5);
        foreach (var kind in (EntityKind[])[EntityKind.Dolphin, EntityKind.SeaTurtle, EntityKind.Ray, EntityKind.Octopus, EntityKind.ReefShark, EntityKind.Whale])
        {
            w.Server.RemoveWaterCreaturesForTest();
            Assert.True(w.Server.SpawnWaterCreaturesForTest(kind, middle, 1) == 1, $"{kind} gesetzt");
            var from = new Vec3d();
            double far = 0, high = double.MinValue, low = double.MaxValue, still = 0, longest = 0, turned = 0;
            Vec3d? last = null;
            float yaw = 0;
            string wrong = "";
            w.Server.TickWaterCreaturesForTest(20 * 240, (all, world) =>
            {
                if (all.Length != 1) { wrong = "verschwunden"; return; }
                var a = all[0];
                if (last is not { } before) (from, before, yaw) = (a.At, a.At, a.Yaw);
                if (a.At.X < pool.X || a.At.X > pool.X + 24 || a.At.Z < pool.Z || a.At.Z > pool.Z + 24) wrong = $"draußen bei {a.At}";
                turned = System.Math.Max(turned, System.Math.Abs(System.Math.IEEERemainder(a.Yaw - yaw, System.Math.Tau)) * GameServer.TicksPerSecond);
                still = (a.At - before).Length < 0.004 ? still + 1 / (double)GameServer.TicksPerSecond : 0;
                longest = System.Math.Max(longest, still);
                (far, high, low) = (System.Math.Max(far, (a.At - from).Length), System.Math.Max(high, a.At.Y), System.Math.Min(low, a.At.Y));
                (last, yaw) = (a.At, a.Yaw);
            });
            string name = Creatures.Get(kind).Name;
            Assert.True(wrong == "", $"{name}: {wrong}");
            Assert.True(far > 4, $"{name} kommt herum: {far:0.0} Blöcke");
            Assert.True(low > pool.Y - 0.05, $"{name} bleibt über dem Grund: {low - pool.Y:0.00}");
            if (kind == EntityKind.Dolphin) Assert.True(high > top + 0.3 && high < top + 3, $"der Delfin springt: bis {high - top:0.0} über die Fläche");
            else Assert.True(high < top - 0.1, $"{name} bleibt unter der Fläche: {high - top:0.00}");
            if (kind is EntityKind.SeaTurtle or EntityKind.Whale) Assert.True(high > top - WaterCreatures.Draft(kind) - 0.3, $"{name} kommt zum Atmen hoch: {high - top:0.00}");
            if (kind is EntityKind.Ray or EntityKind.Octopus) Assert.True(high < pool.Y + 2.2, $"{name} hält sich an den Grund: bis {high - pool.Y:0.0} darüber");
            if (kind is EntityKind.Dolphin or EntityKind.ReefShark or EntityKind.Whale) Assert.True(longest < 4, $"{name} steht nie lange still: {longest:0.0} s");
            Assert.True(turned < 4, $"{name} dreht weich: {turned:0.0} Rad je Sekunde");
        }
    }

    /// <summary>Delfine begleiten ein fahrendes Dampfboot dicht am Bug, schwimmen aber nicht durch Rumpf und Schaufelräder.</summary>
    [Test]
    public static void DolphinsKeepClearOfTheHull()
    {
        const int Wide = 40;
        const double Round = 11, Speed = 3, Wheels = 0.6; // so weit stehen die Schaufelräder über
        using var w = new Shore();
        var pool = w.Pool(6, Wide);
        w.Go(new Vec3d(pool.X - 3, pool.Y + 40, pool.Z - 3));
        double top = pool.Y + 5 + BlockRegistry.LiquidHeight(BlockIds.Water);
        var middle = new Vec3d(pool.X + Wide / 2.0, pool.Y + 5, pool.Z + Wide / 2.0);
        var def = Boats.Get(BoatKind.Steamer);
        int boat = w.Server.SpawnBoatForTest(BoatKind.Steamer, middle + new Vec3d(Round, 1, 0), 0);
        int tick = 0, inside = 0, near = 0, seen = 0;
        // Zwölfmal kommen neue herbei, von allen Seiten und auch dicht am Boot
        for (int round = 0; round < 12; round++)
        {
            w.Server.RemoveWaterCreaturesForTest();
            double from = tick * Speed / Round / GameServer.TicksPerSecond + round * 0.5 - 2.5;
            Assert.True(w.Server.SpawnWaterCreaturesForTest(EntityKind.Dolphin, middle + new Vec3d(System.Math.Cos(from), 0, System.Math.Sin(from)) * (5 + round % 3 * 4), 4) >= 2, "Delfine gesetzt");
            int start = tick;
            w.Server.TickWaterCreaturesForTest(20 * 20, (all, _) =>
            {
                double turn = ++tick * Speed / Round / GameServer.TicksPerSecond;
                Vec3d out_ = new(System.Math.Cos(turn), 0, System.Math.Sin(turn)), ahead = new(-out_.Z, 0, out_.X);
                var at = middle + out_ * Round;
                at = at with { Y = top - def.Draft };
                w.Server.SailForTest(boat, at, System.Math.Atan2(-ahead.X, -ahead.Z), Speed);
                foreach (var a in all)
                {
                    seen++;
                    if (tick > start + 20 * 8 && (a.At - at).Length < 9) near++;
                    // Schnauze, Mitte und Schwanz
                    if (a.At.Y + Creatures.Get(a.Kind).Height > at.Y + 0.1 && new[] { -1.0, 0, 1 }.Any(k =>
                    {
                        var off = a.At + new Vec3d(-System.Math.Sin(a.Yaw), 0, -System.Math.Cos(a.Yaw)) * k - at;
                        return System.Math.Abs(off.X * ahead.X + off.Z * ahead.Z) < def.HalfLength && System.Math.Abs(off.X * out_.X + off.Z * out_.Z) < def.HalfWidth + Wheels;
                    })) inside++;
                }
            });
        }
        near = near * 20 / 12; // gezählt nach den ersten acht Sekunden
        Assert.True(near > seen * 0.6, $"sie bleiben beim Boot: {near * 100.0 / seen:0} % der Zeit");
        Assert.True(inside < seen * 0.04, $"im Rumpf: {inside * 100.0 / seen:0.0} % der Zeit");
    }

    /// <summary>Der Hai lässt einen in Ruhe. Wer ihn schlägt, wird gebissen; wo das Kämpfen abgestellt ist, flieht er stattdessen.</summary>
    [Test]
    public static void TheSharkBitesOnlyWhenAttacked()
    {
        foreach (var hostility in (CreatureHostility[])[CreatureHostility.Passive, CreatureHostility.Off])
        {
            using var w = new Shore(hostility);
            var pool = w.Pool(6, 14);
            var middle = new Vec3d(pool.X + 7.5, pool.Y + 5, pool.Z + 7.5);
            w.Go(new Vec3d(pool.X + 7.5, pool.Y + 3.5, pool.Z + 7.5));
            w.Until(() => w.Anna.Stats is not null, "Werte da");
            Assert.Equal(1, w.Server.SpawnWaterCreaturesForTest(EntityKind.ReefShark, middle + new Vec3d(3, 0, 0), 1), "Hai gesetzt");
            w.Until(() => w.All(EntityKind.ReefShark).Length == 1, "beim Spieler angekommen");
            float before = w.Anna.Stats!.Health;
            w.Wait(4);
            Assert.True(w.Anna.Stats!.Health >= before, "friedlich, solange ihn niemand angreift");
            int id = w.All(EntityKind.ReefShark)[0].Id;
            var next = DateTime.UtcNow;
            bool Struck()
            {
                if (w.All(EntityKind.ReefShark) is not [var shark]) return false;
                if (DateTime.UtcNow < next) return false;
                next = DateTime.UtcNow.AddSeconds(0.6);
                var inward = (middle - shark.Position) with { Y = 0 }; // zur Beckenmitte hin: Neben der Wand stünde sie sonst im Stein
                w.Anna.SendMove(shark.Position + inward * (1.2 / System.Math.Max(1.2, inward.Length)), 0, 0);
                w.Anna.Attack(id);
                return false;
            }
            float full = Health(w, id);
            w.Until(() => Struck() || Health(w, id) < full, "der Schlag trifft");
            before = w.Anna.Stats!.Health;
            if (hostility == CreatureHostility.Passive) w.Until(() => w.Anna.Stats!.Health < before, "er beißt zurück", 20000);
            else
            {
                w.Wait(6);
                Assert.True(w.Anna.Stats!.Health >= before, "abgestellt: Er flieht nur");
            }
        }
    }

    /// <summary>Kommt jemand der Krake zu nahe, stößt sie Tinte aus und schießt davon.</summary>
    [Test]
    public static void TheOctopusHidesBehindInk()
    {
        using var w = new Shore();
        var pool = w.Pool(5, 16);
        Assert.Equal(1, w.Server.SpawnWaterCreaturesForTest(EntityKind.Octopus, new Vec3d(pool.X + 8.5, pool.Y + 4, pool.Z + 8.5), 1), "Krake gesetzt");
        w.Until(() => w.All(EntityKind.Octopus).Length == 1, "beim Spieler angekommen");
        w.Server.HurryWaterCreaturesForTest(EntityKind.Octopus);
        var at = w.All(EntityKind.Octopus)[0].Position;
        w.Go(at + new Vec3d(1.2, 0.3, 0));
        w.Until(() => w.Heard.Any(s => s.Sound == Sound.InkPuff), "Tinte", 10000);
        w.Until(() => w.All(EntityKind.Octopus) is [var o] && (o.Position - at).Length > 2.5, "sie ist davon", 10000);
    }

    /// <summary>Eine Robbe am Strand gleitet ins Wasser, wenn jemand kommt, und liegt später wieder oben.</summary>
    [Test]
    public static void SealsSlideIntoTheWaterAndComeBack()
    {
        using var w = new Shore();
        var pool = w.Pool(4, 16, BlockIds.Sand);
        double land = pool.Y + 4;
        Assert.Equal(1, w.Server.SpawnWaterCreaturesForTest(EntityKind.Seal, new Vec3d(pool.X - 1.5, land, pool.Z + 8.5), 1), "Robbe gesetzt");
        w.Until(() => w.All(EntityKind.Seal).Length == 1, "beim Spieler angekommen");
        w.Go(new Vec3d(pool.X + 40, land + 30, pool.Z + 8));
        w.Until(() => w.Server.PositionForTest("Anna") is { } p && p.Y > land + 20, "Anna ist fort");
        bool ashore = true;
        w.Server.TickWaterCreaturesForTest(20 * 10, (all, _) => ashore &= all[0].At.Y > land - 0.05);
        Assert.True(ashore, "ungestört bleibt sie liegen");
        w.Go(w.All(EntityKind.Seal)[0].Position + new Vec3d(0, 0.1, 1.5));
        w.Until(() => w.All(EntityKind.Seal) is [var s] && s.Position.Y < land - 0.3, "sie ist im Wasser", 20000);
        w.Go(new Vec3d(pool.X + 40, land + 30, pool.Z + 8));
        w.Until(() => w.Server.PositionForTest("Anna") is { } p && p.Y > land + 20, "Anna ist fort");
        bool back = false;
        w.Server.TickWaterCreaturesForTest(20 * 420, (all, _) => back |= all is [var s] && s.At.Y > land - 0.05 && s.Mood == "Rest");
        Assert.True(back, "sie liegt wieder am Strand");
    }

    // ---------------- Vögel ----------------

    /// <summary>Verliert eine ruhende Möwe den Boden, breitet sie die Flügel aus und fällt nicht wie ein Stein.</summary>
    [Test]
    public static void AGullWithoutGroundTakesWing()
    {
        using var w = new Shore();
        var pool = w.Pool(3, 12, BlockIds.Sand, air: 6);
        w.Go(new Vec3d(pool.X + 6, pool.Y + 60, pool.Z + 6));
        w.Until(() => w.Server.PositionForTest("Anna") is { } p && p.Y > pool.Y + 50, "Anna ist hoch oben");
        Assert.True(w.Server.SpawnWaterCreaturesForTest(EntityKind.Gull, new Vec3d(pool.X + 6.5, pool.Y + 2, pool.Z + 6.5), 4) >= 1, "Möwen gesetzt");
        GameServer.WaterCreatureView? resting = null;
        for (int i = 0; i < 400 && resting is null; i++)
            w.Server.TickWaterCreaturesForTest(40, (all, _) => resting = all.FirstOrDefault(g => g.Mood == "Rest" && System.Math.Abs(g.At.Y - pool.Y - 3) < 0.01));
        Assert.True(resting is not null, "eine ruht auf dem Sand");
        var under = resting!.At.ToBlockPos();
        w.Server.SetBlocks([.. from x in Enumerable.Range(-1, 3) from z in Enumerable.Range(-1, 3) from y in Enumerable.Range(1, 3) select (under.Offset(x, -y, z), BlockIds.Air)]);
        double low = resting.At.Y;
        string mood = "";
        w.Server.TickWaterCreaturesForTest(40, (all, _) =>
        {
            if (all.FirstOrDefault(g => g.Id == resting.Id) is { } g) (low, mood) = (System.Math.Min(low, g.At.Y), g.Mood);
        });
        Assert.True(mood != "Rest" && low > resting.At.Y - 1, $"sie fliegt ({mood}) und sackt höchstens {resting.At.Y - low:0.0} Blöcke ab");
    }

    /// <summary>Möwen kreisen über dem Wasser, stoßen hinab, ruhen auf Wellen oder Strand und fliegen auf, wenn jemand kommt.</summary>
    [Test]
    public static void GullsCircleRestAndTakeOff()
    {
        using var w = new Shore();
        var pool = w.Pool(3, 24, BlockIds.Sand, air: 6);
        double top = pool.Y + 2 + BlockRegistry.LiquidHeight(BlockIds.Water);
        w.Go(new Vec3d(pool.X + 12, pool.Y + 60, pool.Z + 12));
        w.Until(() => w.Server.PositionForTest("Anna") is { } p && p.Y > pool.Y + 50, "Anna ist hoch oben");
        Assert.True(w.Server.SpawnWaterCreaturesForTest(EntityKind.Gull, new Vec3d(pool.X + 12.5, pool.Y + 2, pool.Z + 12.5), 3) >= 2, "Möwen gesetzt");
        var moods = new Dictionary<string, int>();
        double far = 0, high = 0, fastest = 0;
        int flying = 0, all_ = 0;
        var last = new Dictionary<int, Vec3d>();
        w.Server.TickWaterCreaturesForTest(20 * 300, (all, world) =>
        {
            foreach (var g in all)
            {
                all_++;
                moods[g.Mood] = moods.GetValueOrDefault(g.Mood) + 1;
                if (g.At.Y > top + 2) flying++;
                far = System.Math.Max(far, System.Math.Max(System.Math.Abs(g.At.X - pool.X - 12), System.Math.Abs(g.At.Z - pool.Z - 12)));
                high = System.Math.Max(high, g.At.Y - top);
                if (last.TryGetValue(g.Id, out var from)) fastest = System.Math.Max(fastest, (g.At - from).Length * GameServer.TicksPerSecond);
                last[g.Id] = g.At;
            }
        });
        string seen = string.Join(", ", moods.Select(m => $"{m.Key} {m.Value}"));
        Assert.True(moods.ContainsKey("Roam") && moods.ContainsKey("Rest") && moods.ContainsKey("Swoop") && moods.ContainsKey("Land"), $"alles kommt vor: {seen}; höchstens {far:0} Blöcke fort, {high:0} hoch");
        Assert.True(flying > all_ * 0.35, $"meist in der Luft: {flying} von {all_} ({seen})");
        Assert.True(far < 60 && high < 30 && fastest < 11, $"höchstens {far:0} Blöcke fort, {high:0} hoch, {fastest:0.0} Blöcke je Sekunde");

        // Ruhende fliegen auf
        Vec3d? spot = null;
        for (int i = 0; i < 40 && spot is null; i++) w.Server.TickWaterCreaturesForTest(60, (all, _) => spot = all.FirstOrDefault(g => g.Mood == "Rest")?.At);
        Assert.True(spot is not null, "eine ruht");
        w.Go(spot!.Value + new Vec3d(1.5, 0.1, 0));
        w.Until(() => w.All(EntityKind.Gull).Length > 0 && w.All(EntityKind.Gull).All(g => (g.Position - spot.Value).Length > 2.5), "aufgeflogen", 20000);
    }

    /// <summary>Der Reiher steht am Ufer, stößt nach Fischen und fliegt an ein anderes Ufer, wenn jemand kommt.</summary>
    [Test]
    public static void TheHeronStandsStillAndFliesToAnotherShore()
    {
        using var w = new Shore();
        var pool = w.Pool(3, 24, air: 12);
        double land = pool.Y + 3;
        w.Go(new Vec3d(pool.X + 12, pool.Y + 60, pool.Z + 12));
        w.Until(() => w.Server.PositionForTest("Anna") is { } p && p.Y > pool.Y + 50, "Anna ist hoch oben");
        Assert.Equal(1, w.Server.SpawnWaterCreaturesForTest(EntityKind.Heron, new Vec3d(pool.X - 0.5, land, pool.Z + 12.5), 1), "Reiher gesetzt");
        int still = 0, all_ = 0;
        Vec3d? last = null;
        w.Server.TickWaterCreaturesForTest(20 * 80, (all, _) =>
        {
            all_++;
            if (last is { } l && (all[0].At - l).Length < 0.002) still++;
            last = all[0].At;
        });
        Assert.True(last is { } at && System.Math.Abs(at.Y - land) < 0.1 && still > all_ * 0.55, $"meist steht er still am Ufer: {still} von {all_}, bei {last}");
        w.Go(last!.Value + new Vec3d(-2, 0.1, 0));
        w.Until(() => w.All(EntityKind.Heron) is [var h] && h.Position.Y > land + 1.5, "er fliegt auf", 20000);
        w.Go(new Vec3d(pool.X + 12, pool.Y + 60, pool.Z + 12));
        bool down = false;
        w.Until(() => w.Server.PositionForTest("Anna") is { } p && p.Y > pool.Y + 50, "Anna ist wieder oben");
        Vec3d end = default;
        w.Server.TickWaterCreaturesForTest(20 * 60, (all, _) =>
        {
            if (all is not [var h] || down) return;
            (down, end) = (h.Mood == "Rest", h.At);
        });
        Assert.True(down && (end - last.Value).Length > 8, $"er steht an einem anderen Ufer: {end} statt {last}");
    }
}
