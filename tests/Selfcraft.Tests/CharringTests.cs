using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Game = Selfcraft.Tests.SleepWorkTests.Game;

namespace Selfcraft.Tests;

/// <summary>Meiler wie in Vintage Story: Feuerstelle auf dem Stapel, abdecken, Holzkohle Lage für Lage abschaufeln.</summary>
public static class CharringTests
{
    private static void Give(Game g, string what, ushort id, int count)
    {
        g.Anna.SendChat("/gib " + what);
        g.Wait(() => g.Anna.Inventory.CountOf(id) >= count, what);
    }

    private static void Hold(Game g, ushort id)
    {
        int slot = Enumerable.Range(0, Inventory.HotbarSize).First(i => g.Anna.Inventory[i].Id == id);
        g.Anna.SelectSlot(slot);
        g.Wait(() => g.Anna.Inventory.Selected == slot, "in der Hand");
    }

    /// <summary>Holzkohle, die Anna hat oder die am Boden liegt.</summary>
    private static int Coal(Game g) => g.Anna.Inventory.CountOf(ItemIds.Charcoal)
        + g.Anna.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == ItemIds.Charcoal).Sum(e => e.Count);

    /// <summary>Volle Stapel an diesen Stellen, auf dem ersten eine Feuerstelle mit Holz.</summary>
    private static void Stack(Game g, params BlockPos[] piles)
    {
        g.Build([.. piles.Select(p => (p, BlockIds.FirewoodPile)), (piles[0].Offset(0, 1, 0), BlockIds.Campfire)]);
        foreach (var p in piles) g.Put(p, 0, ItemIds.Firewood, FireRules.PileMax);
        g.Put(piles[0].Offset(0, 1, 0), ContainerRules.FuelSlot, ItemIds.Firewood, FireRules.FirepitWood);
    }

    private static ushort At(Game g, BlockPos p) => g.Anna.World.GetBlock(p);

    [Test]
    public static void StackFireCoverAndShovel()
    {
        using var g = new Game();
        BlockPos pile = g.P(2, -2, 0), fire = g.P(2, -1, 0), lid = g.P(2, 0, 0);
        g.Build((pile, BlockIds.Air), (fire, BlockIds.Air));
        Give(g, "firewood 40", ItemIds.Firewood, 40);
        Give(g, "dry_grass 4", ItemIds.DryGrass, 4);
        Give(g, "torch 1", BlockIds.Torch, 1);
        Give(g, "flint_shovel", ItemIds.FlintShovel, 1);

        Hold(g, ItemIds.Firewood);
        g.Anna.UseBlock(pile.Offset(0, -1, 0), sneak: true);
        for (int i = 1; i < 15; i++) g.Anna.UseBlock(pile, sneak: true);
        g.Wait(() => g.Count(pile, ItemIds.Firewood) == 30, "30 Scheite, je Klick zwei");
        Hold(g, ItemIds.DryGrass);
        g.Anna.UseBlock(pile, sneak: true);
        Thread.Sleep(150);
        g.Pump();
        Assert.True(At(g, fire) == BlockIds.Air && g.Anna.Inventory.CountOf(ItemIds.DryGrass) == 4, "auf einem angebrochenen Stapel steht keine Feuerstelle");
        Hold(g, ItemIds.Firewood);
        g.Anna.UseBlock(pile, sneak: true);
        g.Wait(() => At(g, pile) == BlockIds.FirewoodPile, "voller Stapel");

        // Die Fackel am Stapel zündet nichts an, das macht die Feuerstelle
        Hold(g, BlockIds.Torch);
        g.Anna.Ignite(pile, false);
        g.Anna.Ignite(pile, true);
        Thread.Sleep(150);
        g.Pump();
        Assert.True(At(g, pile) == BlockIds.FirewoodPile, "der Stapel selbst lässt sich nicht anzünden");

        Hold(g, ItemIds.DryGrass);
        g.Anna.UseBlock(pile, sneak: true);
        g.Wait(() => At(g, fire) == BlockIds.FirepitBuild, "Feuerstelle im Bau auf dem Stapel");
        Hold(g, ItemIds.Firewood);
        for (int i = 0; i < 4; i++) g.Anna.UseBlock(fire);
        g.Wait(() => At(g, fire) == BlockIds.Campfire, "Feuerstelle fertig");
        Hold(g, BlockIds.Torch);
        g.Anna.Ignite(fire, false);
        g.Anna.Ignite(fire, true);
        g.Wait(() => At(g, fire) == BlockIds.PitFire && At(g, pile) == BlockIds.CharcoalPitLit, "Feuer obenauf, der Stapel glimmt");
        g.Build((lid, BlockIds.Stone));
        g.Server.SetProgressForTest(pile, 0.9999, timer: 0);
        g.Wait(() => Charring.IsCoal(At(g, pile)) && At(g, fire) == BlockIds.Air, "Holzkohle in Lagen, die Feuerstelle ist verbrannt");
        int layers = Charring.LayersOf(At(g, pile));
        Assert.True(layers is >= FireRules.CharcoalMin and <= FireRules.CharcoalMax, $"{layers} Lagen aus einem vollen Stapel");
        Assert.True(At(g, lid) == BlockIds.Stone, "der Deckel bleibt");

        // Mit der Schaufel: je Schlag eine Lage und ein Stück
        g.Build((lid, BlockIds.Air));
        Hold(g, ItemIds.FlintShovel);
        for (int left = layers - 1; left >= 0; left--)
        {
            g.Anna.RequestBreak(pile);
            g.Wait(() => At(g, pile) == Charring.Block(left), $"noch {left} Lagen");
            g.Wait(() => Coal(g) == layers - left, $"{layers - left} Stück Holzkohle");
        }
        Assert.True(At(g, pile) == BlockIds.Air, "alles abgetragen");
        g.Wait(() => g.Anna.Inventory[g.Anna.Inventory.Selected].Data == layers, "die Schaufel nutzt sich je Lage ab");
    }

    [Test]
    public static void AnyGapBurnsTheWholePit()
    {
        using var g = new Game();
        BlockPos a = g.P(3, -2, 0), b = g.P(4, -2, 0), c = g.P(5, -2, 0), fire = a.Offset(0, 1, 0);
        Stack(g, a, b, c);
        g.Build((fire.Offset(0, 1, 0), BlockIds.Stone), (c.Offset(0, 1, 0), BlockIds.Air), (c.Offset(0, 1, 0), Lamps.ByKey("copper_lamp").First));
        g.Server.IgniteForTest(fire);
        g.Wait(() => new[] { a, b, c }.All(p => At(g, p) == BlockIds.CharcoalPitLit), "alle drei glimmen");
        foreach (var p in new[] { a, b, c }) g.Server.SetProgressForTest(p, 0.5, timer: 0);
        g.Wait(() => new[] { a, b, c, fire, c.Offset(0, 1, 0) }.All(p => At(g, p) == BlockIds.Air), "über dem dritten fehlt der Deckel: alles verbrennt, Feuerstelle und Lampe mit");
        Assert.Equal(0, Coal(g), "keine Holzkohle");
    }

    [Test]
    public static void UncoveredFireLetsAirIn()
    {
        using var g = new Game();
        BlockPos pile = g.P(3, -2, 0), fire = g.P(3, -1, 0);
        Stack(g, pile);
        g.Server.IgniteForTest(fire);
        g.Wait(() => At(g, pile) == BlockIds.CharcoalPitLit && At(g, fire) == BlockIds.PitFire, "brennt");
        g.Server.SetProgressForTest(pile, 0.5, timer: 0);
        g.Wait(() => At(g, pile) == BlockIds.Air && At(g, fire) == BlockIds.Air, "ohne Deckel über der Feuerstelle verbrennt der Stapel");
    }

    [Test]
    public static void BigPitFinishesTogetherAndSettles()
    {
        using var g = new Game();
        var piles = (from y in new[] { -1, 0 } from x in new[] { 4, 5 } from z in new[] { 0, 1 } select g.P(x, y, z)).Reverse().ToArray();
        // Zwei Lagen hoch und halb über dem Boden, ringsum und oben Stein; die Feuerstelle steht auf dem ersten Stapel der oberen Lage
        g.Build([.. from y in new[] { -1, 0, 1, 2 } from x in Enumerable.Range(3, 4) from z in Enumerable.Range(-1, 4) select (g.P(x, y, z), BlockIds.Stone)]);
        Stack(g, piles);
        var fire = piles[0].Offset(0, 1, 0);
        g.Server.IgniteForTest(fire);
        g.Wait(() => piles.All(p => At(g, p) == BlockIds.CharcoalPitLit), "alle acht glimmen");
        foreach (var p in piles.Skip(1)) g.Server.SetProgressForTest(p, 0.99, timer: 0);
        g.Server.SetProgressForTest(piles[0], 0.9999, timer: 0);
        g.Wait(() => piles.All(p => At(g, p) == BlockIds.Air || Charring.IsCoal(At(g, p))) && At(g, fire) == BlockIds.Air, "alle werden zugleich fertig");
        int sum = 0;
        foreach (var top in piles.Take(4))
        {
            int up = Charring.LayersOf(At(g, top)), down = Charring.LayersOf(At(g, top.Offset(0, -1, 0)));
            Assert.True(up == 0 || down == Charring.Layers, $"die Kohle liegt unten: {down} und darüber {up}");
            sum += up + down;
        }
        Assert.True(sum is >= 8 * FireRules.CharcoalMin and <= 8 * FireRules.CharcoalMax, $"{sum} Holzkohle aus acht Stapeln");
    }

    [Test]
    public static void DiggingTakesTheTopLayerFirst()
    {
        using var g = new Game();
        BlockPos low = g.P(3, 0, 0), high = g.P(3, 1, 0);
        g.Build((low, Charring.Block(8)), (high, Charring.Block(2)));
        for (int i = 1; i <= 3; i++)
        {
            g.Anna.RequestBreak(low);
            int left = i;
            g.Wait(() => Charring.LayersOf(At(g, low)) + Charring.LayersOf(At(g, high)) == 10 - left, $"{i}. Schlag");
            Assert.Equal(i <= 2 ? 8 : 7, Charring.LayersOf(At(g, low)), $"unten nach dem {i}. Schlag");
        }
        g.Wait(() => Coal(g) == 3, "drei Stück, auch mit der Hand");
        // Wird der Boden darunter weggenommen, fällt der ganze Haufen
        g.Build((high, Charring.Block(4)), (low, Charring.Block(8)));
        Grip.Pickaxe(g.Server, g.Anna, g.Pump);
        g.Anna.RequestBreak(low.Offset(0, -1, 0));
        g.Wait(() => At(g, low) == BlockIds.Air && At(g, high) == BlockIds.Air && Coal(g) == 15, "zwölf Lagen fallen als Holzkohle herunter");
    }

    /// <summary>Man steht auf der obersten Lage, nicht auf der Oberkante des Blocks, und steigt im Gehen auf bis zu vier Lagen.</summary>
    [Test]
    public static void FeetStandOnTheTopLayer()
    {
        using var g = new Game();
        BlockPos coal = g.P(3, 0, 0), wood = g.P(5, 0, 0);
        g.Build((coal, Charring.Block(3)), (wood, Piles.Block(8)));
        g.Put(wood, 0, ItemIds.Firewood, 8);
        foreach (var (pos, height) in new[] { (coal, 6), (wood, 4) })
        {
            var feet = new Vec3d(pos.X + 0.5, pos.Y + height / 16.0 + 0.001, pos.Z + 0.5);
            Assert.True(!PlayerBody.Collides(g.Anna.World, feet), $"Platz über {height} Pixeln");
            Assert.True(PlayerBody.Collides(g.Anna.World, feet with { Y = feet.Y - 0.01 }), $"fest bis {height} Pixel");
        }
    }

    [Test]
    public static void PitIsElevenBlocksWideAtMost()
    {
        using var g = new Game();
        var row = Enumerable.Range(0, 13).Select(i => g.P(1 + i, 0, 3)).ToArray();
        Stack(g, row);
        g.Server.IgniteForTest(row[0].Offset(0, 1, 0));
        g.Wait(() => At(g, row[FireRules.PitSize - 1]) == BlockIds.CharcoalPitLit, "der elfte glimmt");
        Assert.True(row.Take(FireRules.PitSize).All(p => At(g, p) == BlockIds.CharcoalPitLit), "elf in einer Reihe glimmen");
        Assert.True(row.Skip(FireRules.PitSize).All(p => At(g, p) == BlockIds.FirewoodPile), "der zwölfte und dreizehnte bleiben Holz");
    }

    [Test]
    public static void TakingWoodDropsTheFirepit()
    {
        using var g = new Game();
        BlockPos pile = g.P(2, 0, 0), fire = g.P(2, 1, 0);
        Stack(g, pile);
        g.Anna.SelectSlot(Enumerable.Range(0, Inventory.HotbarSize).First(i => g.Anna.Inventory[i].IsEmpty));
        g.Pump();
        g.Anna.UseBlock(pile);
        g.Wait(() => At(g, fire) == BlockIds.Air, "die Feuerstelle steht nur auf einem vollen Stapel");
        g.Wait(() => g.Anna.Inventory.CountOf(ItemIds.Firewood)
                     + g.Anna.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == ItemIds.Firewood).Sum(e => e.Count) == 6, "zwei genommen, und ihr Holz kommt zurück");
    }

    [Test]
    public static void OldHeapBecomesLayers()
    {
        using var g = new Game();
        BlockPos heap = g.P(3, 0, 0), ruin = g.P(5, 0, 0);
        g.Build((heap, BlockIds.CharcoalPile), (ruin, BlockIds.CharcoalPile));
        g.Put(heap, 0, ItemIds.Charcoal, 5);
        g.Wait(() => At(g, heap) == Charring.Block(5), "ein fertiger Meiler aus einem alten Spielstand: fünf Lagen");
        Assert.True(At(g, ruin) == BlockIds.CharcoalPile, "verkohlte Reste in alten Bauten bleiben");
    }

    [Test]
    public static void SmokeRisesAboveTheCover()
    {
        var blocks = new Dictionary<BlockPos, ushort>();
        ushort At(BlockPos p) => blocks.GetValueOrDefault(p, BlockIds.Air);
        BlockPos low = new(0, 0, 0), up = new(0, 1, 0), fire = new(0, 2, 0), lid = new(0, 3, 0);
        blocks[low] = blocks[up] = BlockIds.CharcoalPitLit;
        blocks[fire] = BlockIds.PitFire;
        Assert.True(Flames.PitSmoke(At, low) is null, "der untere Stapel raucht nicht eigens");
        Assert.True(Flames.PitSmoke(At, up) is null, "das offene Feuer raucht selbst");
        blocks[lid] = BlockIds.Dirt;
        Assert.True(Flames.PitSmoke(At, up) is { Y: 48, Look: FireLook.Smoke }, "über dem Deckel");
        blocks[fire] = BlockIds.Dirt;
        Assert.True(Flames.PitSmoke(At, up) is { Y: 48 }, "ohne Feuerstelle auch");
    }

    [Test]
    public static void CokeBurnsInTheKiln()
    {
        Assert.True(FireRules.IsKilnFuel(ItemIds.Coke) && FireRules.KilnHours(ItemIds.Coke) == 10, "Koks brennt zehn Spielstunden");
        Assert.True(GameServer.IgniteSeconds(BlockIds.FirewoodPile) == 0 && GameServer.IgniteSeconds(BlockIds.Campfire) > 0, "gezündet wird die Feuerstelle, nicht der Stapel");
    }
}
