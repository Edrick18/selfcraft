using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wurfsachen: Rezepte, Schleuder, Schneebälle, Bienengranate, Strohpuppe, Steinanker und Webleinen.</summary>
public static class ThrownTests
{
    private static void Center(HuntTests.Field f)
    {
        var at = new Vec3d(f.Feet.X + 0.5, f.Feet.Y, f.Feet.Z + 0.5);
        f.A.SendMove(at, 0, 0);
        Assert.Eventually(() => (f.Server.PositionForTest("Anna")!.Value - at).Length < 0.05, f.Pump, "steht mittig");
    }

    /// <summary>Eine Strohpuppe vier Blöcke östlich aufstellen.</summary>
    private static int Dummy(HuntTests.Field f, int slot = 8)
    {
        f.Give(slot, ThrownItems.StrawDummy);
        f.A.SelectSlot(slot);
        f.A.SendContent(new PlaceDummyMsg(f.Feet.Offset(4, -1, 0)));
        Assert.Eventually(() => f.A.Entities.Values.Any(e => e.Kind == ThrownKinds.Dummy) && f.A.Inventory[slot].IsEmpty, f.Pump, "die Puppe steht");
        return f.A.Entities.Values.First(e => e.Kind == ThrownKinds.Dummy).Id;
    }

    [Test]
    public static void RecipesAndRanged()
    {
        foreach (var id in new[] { ThrownItems.Sling, ThrownItems.BeenadeOpen, ThrownItems.Snowball, ThrownItems.StoneSnowball, ThrownItems.SnowGrenade, ThrownItems.StrawDummy,
                     ThrownItems.StoneAnchor, ThrownItems.Ratlines })
            Assert.True(Recipes.All.Any(r => r.Output.Id == id), $"Rezept: {ItemRegistry.Get(id).Name}");
        Assert.True(Rocks.All.Concat(MoreRocks.All.Where(r => r != Selfcraft.Core.Content.OreIds.BauxiteRock)).All(rock => Recipes.All.Any(r => r.Output.Id == ThrownItems.StoneAnchor && r.Inputs.Contains(rock))), "jedes Gestein gibt den Anker");
        foreach (var id in new[] { ThrownItems.Sling, ThrownItems.Snowball, ThrownItems.StoneSnowball, ThrownItems.Beenade, ThrownItems.SnowGrenade })
            Assert.True(Hunting.IsRanged(id) && Hunting.Of(id) is not null, $"wird geworfen: {ItemRegistry.Get(id).Name}");
        Assert.True(!Hunting.IsRanged(ThrownItems.StrawDummy) && !Hunting.IsRanged(ThrownItems.BeenadeOpen), "Puppe und leere Granate nicht");
        Assert.True(Melting.Is(ThrownItems.Snowball), "Schneebälle schmelzen");
        Assert.True(!Creatures.IsCreature(ThrownKinds.Dummy), "die Puppe ist kein Tier");
    }

    [Test]
    public static void SnowballsAndSlingHitTheDummy() => HuntTests.Run(f =>
    {
        Center(f);
        int dummy = Dummy(f);
        f.Give(0, ThrownItems.StoneSnowball, 2);
        f.A.SelectSlot(0);
        f.Shoot(HuntTests.East, 0.02, 1.0);
        Assert.Eventually(() => f.Server.DummyHealthForTest(dummy) == ThrownKinds.DummyHealth - 1 && f.Count(ThrownItems.StoneSnowball) == 1, f.Pump, "der Stein im Schneeball tut ein bisschen weh");

        f.Give(1, ThrownItems.Sling);
        f.A.SelectSlot(1);
        f.Shoot(HuntTests.East, 0.02, 1.2);
        Assert.Eventually(() => f.Events.OfType<ClientEvent.Chat>().Any(c => c.Text.Contains("Keine Steine")), f.Pump, "ohne Steine geht nichts");
        f.Give(2, ItemIds.StoneChunk, 3);
        f.Shoot(HuntTests.East, 0.02, 1.2);
        Assert.Eventually(() => f.Server.DummyHealthForTest(dummy) == ThrownKinds.DummyHealth - 1 - 2.5f && f.Count(ItemIds.StoneChunk) == 2, f.Pump, "der Schleuderstein trifft");
    });

    [Test]
    public static void SnowballsHitOtherPlayersLikeInVintageStory() => HuntTests.Run(f =>
    {
        Center(f);
        using var b = GameClient.Connect("127.0.0.1", f.Server.Port, "Bert", TimeSpan.FromSeconds(10));
        var got = new List<ClientEvent>();
        void Both() { f.Pump(); b.Poll(got.Add); }
        var there = new Vec3d(f.Feet.X + 4.5, f.Feet.Y, f.Feet.Z + 0.5);
        Assert.Eventually(() => f.Server.PositionForTest("Bert") is not null, Both, "Bert ist da");
        b.SendMove(there, 0, 0);
        Assert.Eventually(() => (f.Server.PositionForTest("Bert")!.Value - there).Length < 0.05, Both, "Bert steht vier Blöcke östlich");
        float bert = f.Server.HealthForTest("Bert"), anna = f.Server.HealthForTest("Anna");

        f.Give(0, ThrownItems.Snowball);
        f.A.SelectSlot(0);
        f.Shoot(HuntTests.East, 0.02, 1.0);
        Assert.Eventually(() => got.OfType<ClientEvent.Knockback>().Any(), Both, "der Schneeball schubst");
        Assert.Equal(bert, f.Server.HealthForTest("Bert"), "tut aber nicht weh");

        got.Clear();
        f.Give(0, ThrownItems.StoneSnowball);
        f.Shoot(HuntTests.East, 0.02, 1.0);
        Assert.Eventually(() => f.Server.HealthForTest("Bert") < bert, Both, "der mit Stein tut etwas weh");
        Assert.Equal(anna, f.Server.HealthForTest("Anna"), "wer wirft, trifft sich nicht selbst");
    });

    [Test]
    public static void TheDummyIsPackedUpWithSneak() => HuntTests.Run(f =>
    {
        Center(f);
        int dummy = Dummy(f);
        f.A.Attack(dummy);
        f.A.SendContent(new TakeDummyMsg(dummy));
        Assert.Eventually(() => f.A.Entities.Values.All(e => e.Kind != ThrownKinds.Dummy) && f.Count(ThrownItems.StrawDummy) == 1, f.Pump, "wieder im Gepäck");
    });

    [Test]
    public static void BeesAreCaughtAndLetLoose() => HuntTests.Run(f =>
    {
        Center(f);
        var skep = f.Feet.Offset(2, 0, 0);
        f.Server.SetBlocks((skep, BlockIds.SkepBees));
        Assert.Eventually(() => f.A.World.GetBlock(skep) == BlockIds.SkepBees, f.Pump, "Korb mit Volk");
        f.Give(0, ThrownItems.BeenadeOpen);
        f.A.SelectSlot(0);
        f.A.UseBlock(skep);
        Assert.Eventually(() => f.A.World.GetBlock(skep) == BlockIds.Skep && f.Count(ThrownItems.Beenade) == 1, f.Pump, "die Bienen sind in der Granate");

        f.Server.SetBlocks((skep, BlockIds.Air));
        f.Wall(8, BlockIds.Stone);
        float before = f.Server.HealthForTest("Anna");
        int slot = Enumerable.Range(0, f.A.Inventory.Size).First(i => f.A.Inventory[i].Id == ThrownItems.Beenade);
        f.A.SelectSlot(slot);
        f.Shoot(HuntTests.East, 0.05, 1.0);
        Assert.Eventually(() => f.A.Entities.Values.Any(e => e.Kind == ThrownKinds.BeeMob), f.Pump, "das Volk ist los");
        Assert.Eventually(() => f.Server.HealthForTest("Anna") < before, f.Pump, "und sticht", 30000);
        var bees = f.A.Entities.Values.First(e => e.Kind == ThrownKinds.BeeMob);
        Assert.Eventually(() =>
        {
            if (f.A.Entities.ContainsKey(bees.Id)) f.A.Attack(bees.Id);
            return !f.A.Entities.Values.Any(e => e.Kind == ThrownKinds.BeeMob);
        }, f.Pump, "ein Schlag vertreibt es", 30000);
    });

    [Test]
    public static void TheDummyStaysAfterARestart()
    {
        string dir;
        using (var g = new BoatServerTests.Game(keep: true))
        {
            dir = g.Dir;
            g.Hold(new ItemStack(ThrownItems.StrawDummy, 1));
            g.A.SendContent(new PlaceDummyMsg(g.Feet.Offset(2, -1, 0)));
            g.Until(() => g.A.Entities.Values.Any(e => e.Kind == ThrownKinds.Dummy), "die Puppe steht");
        }
        using var again = new BoatServerTests.Game(dir: dir);
        again.Until(() => again.A.Entities.Values.Any(e => e.Kind == ThrownKinds.Dummy), "sie steht noch");
    }

    [Test]
    public static void AnchorAndRatlinesOnTheSailboat()
    {
        using var g = new BoatServerTests.Game();
        g.Stand();
        int id = g.Spawn(BoatKind.SailBoat);
        g.Hold(new ItemStack(ThrownItems.StoneAnchor, 1));
        g.A.UseEntity(id);
        g.Until(() => (g.Boat().Flags & BoatFlags.Anchor) != 0 && g.A.Inventory[0].IsEmpty, "der Anker hängt");

        // ohne Webleinen geht es reihum durch das Steuer und die vier Bänke, die ein neues Boot hat
        g.Hold(ItemStack.Empty, 1);
        g.Board(id);
        var seats = new HashSet<int>();
        for (int i = 0; i < 6; i++)
        {
            g.A.BoatAction(BoatAct.NextSeat);
            g.Ticks(3);
            int seat = Array.IndexOf(g.Boat().Riders, g.A.PlayerId);
            Assert.True(seat >= 0 && !Boats.Get(BoatKind.SailBoat).IsCrow(seat), "nie in den Mast");
            seats.Add(seat);
        }
        Assert.Equal(Boats.Get(BoatKind.SailBoat).SeatsAtFirst, seats.Count, "jeder Platz kommt dran");
        g.A.BoatAction(BoatAct.Leave);
        g.Until(() => g.A.Aboard is null, "ausgestiegen");

        g.Stand();
        g.Hold(new ItemStack(ThrownItems.Ratlines, 1));
        g.A.UseEntity(id);
        g.Until(() => (g.Boat().Flags & BoatFlags.Ratlines) != 0 && g.A.Inventory[0].IsEmpty, "die Webleinen sind an");
        g.Hold(ItemStack.Empty, 1);
        g.Board(id);
        bool crow = false;
        for (int i = 0; i < 6 && !crow; i++)
        {
            g.A.BoatAction(BoatAct.NextSeat);
            g.Ticks(3);
            crow = Boats.Get(BoatKind.SailBoat).IsCrow(Array.IndexOf(g.Boat().Riders, g.A.PlayerId));
        }
        Assert.True(crow, "oben im Mast");
        Assert.True(g.Server.PositionForTest("Anna")!.Value.Y > g.Surface + 3, "hoch über dem Wasser");

        // Am Anker treibt das leere Boot nicht weiter
        g.A.BoatAction(BoatAct.Leave);
        g.Until(() => g.A.Aboard is null, "ausgestiegen");
        g.Ticks(20);
        var at = g.Boat().Position;
        g.Ticks(40);
        Assert.True((g.Boat().Position - at).Length < 0.05, "es liegt fest");
    }
}
