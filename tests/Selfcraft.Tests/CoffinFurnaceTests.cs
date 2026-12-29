using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Der Zementationsofen wie in Vintage Story: Steinsärge auf Rosten, Kammer aus Feuerziegeln, Kohlehaufen darunter.</summary>
public static class CoffinFurnaceTests
{
    [Test]
    public static void RecipesAndCounts()
    {
        Assert.Equal(53, CoffinFurnace.WallCount, "wie in Vintage Story");
        Assert.Equal(6, CoffinFurnace.Layout.Count(c => c.What == CoffinFurnace.Cell.Grating), "sechs Roste");
        Assert.Equal(CoffinFurnace.Layout.Length, CoffinFurnace.Layout.Select(c => (c.X, c.Y, c.Z)).Distinct().Count(), "jede Stelle einmal");
        foreach (var (output, count, inputs) in new (ushort, int, int)[] { (OreIds.StoneCoffin, 1, 3), (OreIds.StoneCoffinLid, 1, 2), (OreIds.FireGrating, 3, 7) })
        {
            var recipes = Recipes.All.Where(r => r.Output.Id == output).ToList();
            Assert.True(recipes.Count == (output == OreIds.FireGrating ? 1 : 4) && recipes.All(r => r.Output.Count == count && r.Inputs.Length == inputs),
                $"{ItemRegistry.Get(output).Name}: je Gesteinsart ein Rezept");
        }
        Assert.True(!Recipes.All.Any(r => r.Output.Id is BlockIds.CementationFurnace or BlockIds.FurnaceHatch), "die alte Zementierkiste baut man nicht mehr");
        Assert.True(ItemCatalog.ProcessesUsing(Metals.Ingot(Metal.Iron)).Any(p => p.Station == ContainerKind.Coffin && p.Output == ItemIds.BlisterSteel), "Lexikon: Blasenstahl aus dem Sarg");
    }

    [Test]
    public static void TwoCoffinsInTheirChamberMakeBlisterSteel()
    {
        using var g = new BagServerTests.Game(settings: new WorldSettings { DayLengthMinutes = 1 });
        var frame = new CoffinFurnace.Frame(g.Feet.Offset(1, 0, 0), 0, 1); // Anna steht in der Kammer neben den Särgen (sonst sähe sie sie nicht)
        var blocks = new List<(BlockPos, ushort)> { (frame.Origin, OreIds.StoneCoffin), (frame.Other, OreIds.StoneCoffin) };
        foreach (var (x, y, z, what) in CoffinFurnace.Layout)
        {
            if (what == CoffinFurnace.Cell.Lid) continue; // die Deckel kommen nach dem Füllen
            blocks.Add((frame.At(x, y, z), what switch
            {
                CoffinFurnace.Cell.Wall => BlockIds.FireBrickWall,
                CoffinFurnace.Cell.Door => Doors.Make(BlockIds.IronDoor, 0, false, false),
                CoffinFurnace.Cell.DoorTop => Doors.Make(BlockIds.IronDoor, 0, false, true),
                CoffinFurnace.Cell.Grating => OreIds.FireGrating,
                _ => BlockIds.Air,
            }));
        }
        g.Server.SetBlocks([.. blocks]);
        // Unter Last kommen die Blöcke in mehreren Meldungen an: auf die ganze Kammer warten, nicht auf zwei Felder
        g.Wait(() => g.Block(frame.Other) == OreIds.StoneCoffin && CoffinFurnace.Missing(g.Block, frame) == new CoffinFurnace.Gaps(0, 0, 0, 0, 2), "Ofen gebaut");

        Assert.Equal(new CoffinFurnace.Gaps(0, 0, 0, 0, 2), CoffinFurnace.Missing(g.Block, frame), "nur die Deckel fehlen");
        var core = CoffinFurnace.Core(g.Block, frame.Origin);
        var far = core == frame.Origin ? frame.Other : frame.Origin;
        Assert.Equal(core, CoffinFurnace.Core(g.Block, far), "beide Hälften meinen denselben Behälter");
        string Info() => g.Server.FurnaceInfoForTest(core) ?? "";
        Assert.True(Info().Contains("2 Steinsargdeckel"), $"die Anzeige nennt, was fehlt: {Info()}");

        // Füllen über die andere Hälfte: 16 Barren, 40 Holzkohle zum Einpacken
        ushort iron = Metals.Ingot(Metal.Iron);
        g.A.UseBlock(far);
        g.Wait(() => g.A.Container is { Kind: ContainerKind.Coffin }, "der Sarg hat ein Fenster");
        Assert.True(!g.A.Container!.Gauges.Incomplete, "beim Füllen fehlen nur die Deckel");
        g.A.CloseInventory();
        g.Server.PutInContainerForTest(core, ContainerRules.CementPackSlot, new ItemStack(ItemIds.Charcoal, 40));
        for (int i = 0; i < ContainerRules.CementIronSlots; i++) g.Server.PutInContainerForTest(core, ContainerRules.CementIronFirst + i, new ItemStack(iron, 4));
        Assert.True(!ContainerRules.Accepts(ContainerKind.Coffin, ContainerRules.FuelSlot, ItemIds.Charcoal), "geheizt wird von unten, nicht aus einem Feld");

        // Deckel aus der Hand auflegen
        g.Server.SetSlotForTest("Anna", 0, new ItemStack(OreIds.StoneCoffinLid, 2));
        g.A.SelectSlot(0);
        g.Wait(() => g.A.Inventory[0] is { Id: OreIds.StoneCoffinLid, Count: 2 }, "Deckel in der Hand");
        g.A.UseBlock(frame.Origin);
        g.Wait(() => g.Block(frame.At(0, 1, 0)) == OreIds.StoneCoffinLid, "erster Deckel liegt");
        g.A.UseBlock(frame.Other);
        g.Wait(() => g.Block(frame.At(0, 1, 1)) == OreIds.StoneCoffinLid, "zweiter Deckel liegt");
        Assert.Equal(0, CoffinFurnace.Missing(g.Block, frame).Total, "der Ofen steht");
        Assert.True(Info().Contains("Bereit"), Info());
        g.A.UseBlock(frame.Origin);
        g.Idle();
        Assert.True(g.A.Container is null, "unter den Deckeln kommt man an nichts heran");

        // Je ein Kohlehaufen zwei Blöcke unter jeder Hälfte, unter dem Rost
        BlockPos[] piles = [core.Offset(0, -2, 0), far.Offset(0, -2, 0)];
        g.Server.SetBlocks([.. piles.Select(p => (p, (ushort)(GroundPiles.From + 1)))]);
        g.Wait(() => piles.All(p => GroundPiles.IsPlace(g.Block(p))), "Haufen liegen");
        foreach (var p in piles) g.Server.PutInContainerForTest(p, 0, new ItemStack(ItemIds.Charcoal, 2));
        Assert.True(GameServer.IgniteSecondsAt(g.Block, piles[0], ItemIds.FireDrill) > 0, "den Haufen kann man anzünden");
        Assert.Equal(0.0, GameServer.IgniteSecondsAt(g.Block, piles[0], ItemIds.WoodMallet), "nicht mit dem Klöpfel");

        g.Server.IgniteForTest(piles[0]);
        g.Wait(() => g.Block(core) == OreIds.StoneCoffinLit, "die erste Hälfte glüht");
        Assert.True(g.Block(far) == OreIds.StoneCoffin && Info().Contains("anderen Sarghälfte"), Info());
        g.Server.IgniteForTest(piles[1]);
        g.Wait(() => g.Block(far) == OreIds.StoneCoffinLit, "die zweite auch");
        Assert.True(g.Server.ContainerSlotsForTest(piles[0]) is [{ Count: 1 }, ..], "ein Stück Kohle ist schon genommen");

        // 160 Stunden abwarten wäre zu lang: fast fertig und heiß setzen
        g.Server.SetCementationForTest(core, 1200, 0.999);
        g.Wait(() => g.Server.ContainerSlotsForTest(core)[ContainerRules.CementIronFirst].Id == ItemIds.BlisterSteel, "aus Eisen wird Blasenstahl", 20000);
        var slots = g.Server.ContainerSlotsForTest(core);
        Assert.True(Enumerable.Range(ContainerRules.CementIronFirst, ContainerRules.CementIronSlots).All(i => slots[i] is { Id: ItemIds.BlisterSteel, Count: 4 }), "alle sechzehn");
        Assert.True(slots[ContainerRules.CementPackSlot] is { Id: ItemIds.Charcoal, Count: 36 }, "je 4 Barren ein Stück Packkohle");

        // Die Haufen brennen ab, dann geht der Ofen aus
        g.Wait(() => g.Block(core) == OreIds.StoneCoffin && g.Block(far) == OreIds.StoneCoffin, "ausgebrannt", 30000);
        Assert.True(piles.All(p => g.Block(p) == BlockIds.Air), "die Haufen sind verbrannt");
    }
}
