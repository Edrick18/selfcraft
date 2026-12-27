using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Water (4): die Gießkanne, an den Regeln und am laufenden Server.</summary>
public static class WateringCanTests
{
    [Test]
    public static void TheCanIsClayware()
    {
        var clay = Workpieces.Making(WaterCans.Raw).Single();
        Assert.True(clay.Cost is >= 8 and <= 14, $"{clay.Cost} Klumpen Ton");
        Assert.Equal(WaterCans.Empty, FireRules.Fired(WaterCans.Raw), "gebrannt in der Grube");
        Assert.Equal((1, 1), FireRules.GroundLayout(WaterCans.Raw), "je Block eine");
        foreach (ushort id in new[] { WaterCans.Raw, WaterCans.Empty, WaterCans.Full })
            Assert.True(!Models.IsExtruded(id), $"{ItemRegistry.Get(id).Name}: eigene Form");
        Assert.Equal(1, ItemRegistry.MaxStack(WaterCans.Full), "voll einzeln");
        Assert.Equal("Gießkanne mit Wasser (noch 32 s)", ItemRegistry.Describe(WaterCans.Filled()), "Name mit Rest");
        Assert.Equal(WaterCans.Empty, WaterCans.Poured(new ItemStack(WaterCans.Full, 1, 3), 3).Id, "leer gegossen");
    }

    [Test]
    public static void TheCanIsFilledAndWaters()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var water = g.Feet.Offset(-2, -1, 0);
        var field = g.Feet.Offset(2, -1, 0);
        var next = field.Offset(0, 0, 1);
        g.Server.SetBlocks((water, BlockIds.Water), (field, BlockIds.Farmland), (next, BlockIds.Farmland));
        g.Wait(() => g.Block(next) == BlockIds.Farmland && g.Block(water) == BlockIds.Water, "Acker und Wasser");
        g.Server.SetMoistureForTest(field, 0);
        g.Server.SetMoistureForTest(next, 0);
        g.Set(0, new ItemStack(WaterCans.Empty, 1));
        g.A.SelectSlot(0);
        g.A.UseBlock(water);
        g.Wait(() => g.A.Inventory[0] == WaterCans.Filled(), "am Wasser gefüllt");
        for (int i = 0; i < 12; i++)
        {
            g.A.UseBlock(field);
            g.Idle(250);
        }
        double wet = g.Server.SoilDetailsAt(field)!.Value.Moisture, side = g.Server.SoilDetailsAt(next)!.Value.Moisture;
        Assert.True(wet > 0.9, $"Feld unter dem Blick: {wet:0.00}");
        Assert.True(side > 0.2 && side < wet, $"das Feld daneben langsamer: {side:0.00}");
        Assert.True(g.A.Inventory[0] is { Id: WaterCans.Full, Data: > 0 and < WaterCans.FullTenths - 20 }, $"Wasser verbraucht: {g.A.Inventory[0].Data}");

        // Die letzten Tropfen: danach ist die Kanne leer
        g.Set(0, new ItemStack(WaterCans.Full, 1, 2));
        var fire = g.Feet.Offset(2, 0, -2);
        g.Server.BlazeAtForTest(fire);
        g.Wait(() => Blazes.Is(g.Block(fire)), "Flamme");
        g.A.UseBlock(fire.Offset(0, -1, 0));
        g.Wait(() => !Blazes.Is(g.Block(fire)), "gelöscht");
        g.Wait(() => g.A.Inventory[0].Id == WaterCans.Empty, "leer");
    }
}
