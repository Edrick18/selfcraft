using Selfcraft.Core.Content.Forage;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Client;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Kleinigkeiten aus der Vergleichsliste: Stinkköder, primitiver Pfeil, Knochenpfeil und die Archimedische Schraube.</summary>
public static class KleinesTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static ItemStack Water(int liters = 10) => Barrels.Bucket(ItemIds.WaterLiquid, liters);

    // ---------------- Stinkköder ----------------

    [Test]
    public static void StinkBaitCooksFromWaterFennelAndOneBase()
    {
        (ushort Base, ushort Bait, int Yield)[] made =
        [
            (Breads.Doughs[0], ForageIds.StinkDough, 3), (Breads.Doughs[1], ForageIds.StinkDough, 3), (ItemIds.RawMeat, ForageIds.StinkMeat, 4),
            (ItemIds.CookedMeat, ForageIds.StinkMeat, 4), (ItemIds.RawPoultry, ForageIds.StinkPoultry, 4), (ItemIds.CookedBushmeat, ForageIds.StinkBushmeat, 3),
            (ItemIds.FriedFillet, ForageIds.StinkFish, 3),
        ];
        foreach (var (basis, bait, yield) in made)
        foreach (ushort spice in new[] { ItemIds.Fennel, ItemIds.Licorice })
        {
            var pot = Cooking.Evaluate([Water(), S(spice, 2), S(basis, 2), ItemStack.Empty]);
            Assert.True(pot.Product.Id == bait && pot.Product.Count == 2 * yield && pot.Servings == 2 && pot.Meal is null,
                $"{ItemRegistry.Get(basis).Name} mit {ItemRegistry.Get(spice).Name}: {pot.Problem}");
            Assert.True(Cooking.IsIngredient(basis) && Cooking.IsPotProduct(bait), "darf in den Topf, kommt daneben");
        }
    }

    [Test]
    public static void StinkBaitLeavesSoupAndTeaAlone()
    {
        Assert.Equal(MealKindName(Cooking.Evaluate([Water(), S(ItemIds.Fennel, 2), S(ItemIds.Carrot, 2)])), "Soup", "Fenchel und Möhre bleiben Suppe");
        Assert.Equal(MealKindName(Cooking.Evaluate([Water(), S(ItemIds.Licorice, 2)])), "HerbTea", "Süßholz allein bleibt Tee");
        Assert.True(!Cooking.Evaluate([Water(), S(ItemIds.Fennel, 2), S(ItemIds.RawMeat, 3)]).Cooks, "ungleiche Stückzahlen");
        Assert.True(!Cooking.Evaluate([Water(1), S(ItemIds.Fennel, 2), S(ItemIds.RawMeat, 2)]).Cooks, "zu wenig Wasser");
    }

    private static string MealKindName(Cooking.PotResult r) => r.Meal?.ToString() ?? r.Problem;

    [Test]
    public static void StinkBaitLuresFishAndRots()
    {
        Assert.Equal(Angling.BaitOf(ForageIds.StinkDough), BaitKind.StinkDough, "Teig");
        foreach (var bait in new[] { ForageIds.StinkMeat, ForageIds.StinkPoultry, ForageIds.StinkBushmeat, ForageIds.StinkFish })
            Assert.Equal(Angling.BaitOf(bait), BaitKind.StinkMeat, "Fleisch und Fisch");
        var pike = Fishes.All.Single(f => f.Kind == FishKind.Pike);
        var carp = Fishes.All.Single(f => f.Kind == FishKind.Carp);
        var tuna = Fishes.All.Single(f => f.Kind == FishKind.Tuna);
        Assert.True(Angling.Likes(carp, BaitKind.StinkMeat) && Angling.Likes(carp, BaitKind.StinkDough), "Karpfen nimmt beide");
        Assert.True(Angling.Likes(pike, BaitKind.StinkMeat) && !Angling.Likes(pike, BaitKind.StinkDough), "Hecht nur den aus Fleisch");
        Assert.True(!Angling.Likes(tuna, BaitKind.StinkMeat) && !Angling.Likes(tuna, BaitKind.StinkDough), "Thunfisch keinen");
        Assert.True(Angling.FitsTrap(ForageIds.StinkFish), "auch in die Reuse");
        Assert.True(Farming.Perish(ForageIds.StinkMeat) is { FreshHours: 36 }, "verdirbt");
        foreach (var bait in new[] { ForageIds.StinkDough, ForageIds.StinkMeat, ForageIds.StinkFish })
        {
            Assert.Equal(ItemRegistry.MaxStack(bait), 64, "Stapel");
            Assert.True(!Models.Item(bait).IsEmpty, $"{ItemRegistry.Get(bait).Name}: Form");
        }
    }

    // ---------------- Pfeile ----------------

    [Test]
    public static void CrudeAndBoneArrowsShootLikeArrows()
    {
        var bow = Hunting.LauncherOf(ItemIds.SimpleBow)!;
        foreach (ushort id in new[] { ThrownItems.CrudeArrow, ThrownItems.BoneArrow })
        {
            Assert.True(Hunting.IsArrow(id) && Hunting.Fits(bow, id), "ein Pfeil");
            Assert.True(!Models.Projectile(id).IsEmpty && !Models.Item(id).IsEmpty, "Form");
        }
        float crude = Hunting.Damage(Hunting.Of(ThrownItems.CrudeArrow)!, bow), flint = Hunting.Damage(Hunting.Of(ItemIds.FlintArrow)!, bow),
            bone = Hunting.Damage(Hunting.Of(ThrownItems.BoneArrow)!, bow);
        Assert.True(crude < flint && bone > flint, $"primitiv {crude} < Feuerstein {flint} < Knochen {bone}");
        Assert.True(Recipes.All.Any(r => r.Output.Id == ThrownItems.CrudeArrow && r.Inputs.SequenceEqual([ItemIds.FlintArrowhead, ItemIds.Stick])), "Spitze über Stock");
        Assert.True(Creatures.All.Single(c => c.Kind == EntityKind.Scurrier).Drops.Any(d => d.Item == ThrownItems.BoneArrow), "der Knochenpfeil kommt vom Huscher");
    }

    // ---------------- Archimedische Schraube ----------------

    [Test]
    public static void ScrewLiftIsBuiltAndTurns()
    {
        Assert.True(ContainerRules.KindOf(ScrewLift.Straight) == ContainerKind.ScrewLift && ContainerRules.SlotCount(ContainerKind.ScrewLift) == 1, "ein Feld");
        for (int f = 0; f < 4; f++)
        {
            ushort id = (ushort)(ScrewLift.Ported + f);
            Assert.True(Facings.Base(id) == ScrewLift.Ported && Facings.Of(id) == f && PowerNet.Ports(id) == 0b001100 && Mechanics.IsMechanical(id), "Anschluss dreht mit");
            Assert.True(!Models.Spinning(id).Any(p => p.Boxes.Count == 0) && Models.Spinning(id).Count == 1, "die Welle dreht");
        }
        var at = new BlockPos(0, 0, 0);
        Assert.True(ScrewLift.Takes(ScrewLift.Straight, at, at.Offset(0, -1, 0)) && !ScrewLift.Takes(ScrewLift.Straight, at, at.Offset(1, 0, 0))
            && !ScrewLift.Takes(ScrewLift.Straight, at, at.Offset(0, 1, 0)), "die gerade nimmt nur von unten");
        ushort east = (ushort)(ScrewLift.Ported + 1);
        Assert.True(ScrewLift.Takes(east, at, at.Offset(1, 0, 0)) && !ScrewLift.Takes(east, at, at.Offset(-1, 0, 0)), "mit Anschluss auch von dessen Seite");
        foreach (ushort plate in new[] { ItemIds.CopperPlate, ItemIds.BronzePlate, ItemIds.IronPlate, ItemIds.SteelPlate })
        foreach (ushort made in new[] { ScrewLift.Straight, ScrewLift.Ported })
            Assert.True(Recipes.All.Any(r => r.Output.Id == made && r.Inputs.SequenceEqual([plate, BlockIds.Chute])), $"{ItemRegistry.Get(plate).Name} und Rutsche");
        Assert.True(!Models.Item(ScrewLift.Straight).IsEmpty && !Models.Item(ScrewLift.Ported).IsEmpty, "Bild im Inventar");
    }

    [Test]
    public static void ScrewLiftsCarryUpAndOutTheSide()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos idle;
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                var o = MechanicsTests.Area(a, Pump);
                int Count(BlockPos p, ushort id) => server.ContainerSlotsForTest(p).Where(s => !s.IsEmpty && s.Id == id).Sum(s => s.Count);

                // Stein, Trichter, gerade Schraube, Schraube mit Anschluss nach Osten an eine Truhe, die Kraft von oben (Winkelgetriebe und Windrad)
                var source = o.Offset(1, 0, 0);
                var low = source.Offset(0, 1, 0);
                var high = source.Offset(0, 2, 0);
                var chest = high.Offset(1, 0, 0);
                ushort east = (ushort)(ScrewLift.Ported + 1);
                server.SetBlocks((source.Offset(0, -1, 0), BlockIds.Stone), (source, BlockIds.Hopper), (low, ScrewLift.Straight), (high, east), (chest, BlockIds.Chest),
                    (high.Offset(0, 1, 0), PowerNet.Gear(3, 4)), (high.Offset(0, 1, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)));
                Assert.Eventually(() => a.World.GetBlock(high) == east, Pump, "Schrauben stehen");
                server.PutInContainerForTest(source, 0, new ItemStack(ItemIds.Flint, 4));
                Assert.Eventually(() => Count(chest, ItemIds.Flint) == 4, Pump, "aus dem Trichter zwei Schrauben hinauf und zur Seite in die Truhe", 30000);
                Assert.Equal(0, Count(source, ItemIds.Flint), "der Trichter holt sich nichts zurück");

                // auch was lose darunter liegt
                server.SetBlocks((source, BlockIds.Air));
                Assert.Eventually(() => a.World.GetBlock(source) == BlockIds.Air, Pump, "Trichter weg");
                server.DropItemForTest(new Vec3d(source.X + 0.5, source.Y + 0.3, source.Z + 0.5), new ItemStack(ItemIds.Stick, 2));
                Assert.Eventually(() => Count(chest, ItemIds.Stick) == 2, Pump, "lose Stöcke von unten", 30000);

                // ohne Kraft steht sie; ein Trichter von oben kommt nicht hinein
                idle = o.Offset(4, 0, 0);
                server.SetBlocks((idle.Offset(0, -1, 0), BlockIds.Stone), (idle, ScrewLift.Straight), (idle.Offset(0, 1, 0), BlockIds.Hopper));
                Assert.Eventually(() => a.World.GetBlock(idle) == ScrewLift.Straight, Pump, "Schraube ohne Kraft steht");
                server.PutInContainerForTest(idle.Offset(0, 1, 0), 0, new ItemStack(ItemIds.Flint, 1));
                Thread.Sleep(900);
                Assert.True(Count(idle, ItemIds.Flint) == 0 && Count(idle.Offset(0, 1, 0), ItemIds.Flint) == 1, "nimmt nicht von oben");
                server.SetBlocks((idle.Offset(0, 1, 0), BlockIds.Air));
                server.PutInContainerForTest(idle, 0, new ItemStack(ItemIds.Flint, 1));
                Assert.Eventually(() => Count(idle, ItemIds.Flint) == 1, Pump, "ein Stück wartet darin");
            }
            using var again = new GameServer(MechanicsTests.Options(dir));
            again.Start();
            using var b = GameClient.Connect("127.0.0.1", again.Port, "Anna", TimeSpan.FromSeconds(10));
            Assert.Eventually(() => b.World.HasChunk(idle.Chunk), () => b.Poll(_ => { }), "Chunk geladen");
            Assert.Eventually(() => again.ContainerSlotsForTest(idle) is [{ Id: ItemIds.Flint, Count: 1 }], () => b.Poll(_ => { }), "nach dem Neustart noch darin");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
