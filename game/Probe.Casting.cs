using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Umbau Schritt 2 im Probelauf: Kupfer im Tiegel auf der Feuerstelle schmelzen, in zwei Formen am Boden gießen, herausnehmen.</summary>
public partial class Probe
{
    private async Task CrucibleAndCasting(GameSession s)
    {
        var server = s.Server!;
        await ClearHotbar(s);
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);
        ushort pickMold = Metals.Mold(MoldShape.Pickaxe), ingotMold = Metals.Mold(MoldShape.Ingot);
        int Count(ushort id) => s.Client.Inventory.CountOf(id);
        var given = new[] { ItemIds.Crucible, ItemIds.CopperNugget, ItemIds.Charcoal, ItemIds.FireDrill, pickMold, ingotMold };
        var before = given.ToDictionary(id => id, Count);
        foreach (var cmd in new[] { "crucible 1", "copper_nugget 40", "charcoal 4", "fire_drill 1", "mold_pickaxe 1", "mold_ingot 1" })
            s.Client.SendChat("/gib " + cmd);
        await Until(() => given.All(id => Count(id) > before[id]), 3, "Tiegel, Kupfer, Holzkohle und Formen bekommen");
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.WoodTongs, 1)); // den vollen Tiegel trägt man nur mit der Zange

        // Ebener Granitboden vor dem Spieler: Feuerstelle in der Mitte, links und rechts davor Platz für die Formen
        var feet = s.Player.WorldPosition.ToBlockPos();
        var build = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int dz = -4; dz <= -1; dz++)
        for (int dx = -2; dx <= 2; dx++)
        {
            build.Add((feet.Offset(dx, -1, dz), BlockIds.Granite));
            for (int dy = 0; dy <= 2; dy++) build.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
        }
        var fire = feet.Offset(0, 0, -3);
        build.Add((fire, BlockIds.Campfire));
        server.SetBlocks(build.ToArray());
        await Until(() => s.Client.World.GetBlock(fire) == BlockIds.Campfire, 3, "Feuerstelle steht");
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.55;

        s.Client.UseBlock(fire);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Campfire, 3, "Feuerstelle offen");
        foreach (var id in new[] { ItemIds.Charcoal, ItemIds.Crucible, ItemIds.CopperNugget })
        {
            int had = Count(id);
            s.Client.ClickSlot(SlotArea.Inventory, Slot(id), 2);
            await Until(() => Count(id) < had, 3, ItemRegistry.Get(id).Name + " in die Feuerstelle");
        }
        await HoldIgnite(s, fire);
        await Until(() => s.Client.Container is { Lit: true }, 3, "Feuer brennt");
        await Seconds(1.0);
        Note($"Feuerstelle angezündet: {s.Client.Container!.Info}");
        // Aufheizen dauert eine gute Minute; im Probelauf gleich auf 1250 °C
        server.SetFireTemperatureForTest(fire, 1250);
        await Until(() => s.Client.Container?.Info.Contains("geschmolzen") == true, 5, "Kupfer beginnt zu schmelzen");
        await Seconds(2.0);
        Note($"Tiegel: {s.Client.Container!.Info}");
        Shot("54_tiegel_feuer");
        // Vintage-Treue 6, Teil 3: 30 s je 20 Brocken, hier 40 Brocken
        await Until(() => s.Client.Container?.Slots[ContainerRules.VesselSlot(s.Client.Container.Kind)].Id == ItemIds.CrucibleMolten, 75, "Kupfer geschmolzen");
        Note($"Geschmolzen: {s.Client.Container!.Info}");

        // Zwei Formen abstellen: Spitzhacke links, Barren rechts
        s.SetInventoryOpen(false);
        await Seconds(0.2);
        var pickSpot = feet.Offset(-1, 0, -2);
        var ingotSpot = feet.Offset(1, 0, -2);
        foreach (var (mold, spot) in new[] { (pickMold, pickSpot), (ingotMold, ingotSpot) })
        {
            s.Client.SelectSlot(Slot(mold));
            await Seconds(0.1);
            s.Client.UseBlock(spot.Offset(0, -1, 0));
            await Until(() => s.Client.World.GetBlock(spot) == BlockIds.CastingMold, 3, ItemRegistry.Get(mold).Name + " steht am Boden");
        }

        // Tiegel aus dem Feuer nehmen und gießen: je 100 Einheiten in die Spitzhacke und in den Barren
        s.Client.UseBlock(fire);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Campfire, 3, "Feuerstelle wieder offen");
        s.Client.ClickSlot(SlotArea.Container, ContainerRules.VesselSlot(ContainerKind.Campfire), 2);
        await Until(() => Slot(ItemIds.CrucibleMolten) >= 0, 3, "heißer Tiegel in der Hand");
        s.SetInventoryOpen(false);
        s.Client.SelectSlot(Slot(ItemIds.CrucibleMolten));
        await Seconds(0.2);
        s.Client.UseBlock(pickSpot);
        await Until(() => server.MoldAt(pickSpot).Units == Casting.CastUnits(MoldShape.Pickaxe), 3, "in die Spitzhackenform gegossen");
        s.Client.UseBlock(ingotSpot);
        // Kupfer aus der Waschpfanne vom Anfang kann mit im Tiegel sein: dann bleibt ein Rest darin
        await Until(() => server.MoldAt(ingotSpot).Units == Casting.CastUnits(MoldShape.Ingot) && Count(ItemIds.Crucible) + Count(ItemIds.CrucibleMolten) > 0, 3,
            "in die Barrenform gegossen");
        await Until(() => s.Client.World.GetBlock(pickSpot) == BlockIds.CastingMoldHot && s.Client.World.GetBlock(ingotSpot) == BlockIds.CastingMoldHot, 3,
            "beide Formen glühen");
        s.Player.Body.Pitch = -0.85;
        await Seconds(0.6);
        Note($"Formen: Spitzhacke {server.MoldAt(pickSpot).Temperature:0} °C, Barren {server.MoldAt(ingotSpot).Temperature:0} °C");
        Shot("55_giessen");

        // Erstarren lassen und herausnehmen
        await Until(() => server.MoldAt(pickSpot).Temperature < Heat.MeltPoint(Metal.Copper) && server.MoldAt(ingotSpot).Temperature < Heat.MeltPoint(Metal.Copper),
            30, "Kupfer erstarrt");
        server.SetFireTemperatureForTest(pickSpot, 190); // herausnehmen geht erst unter 200 °C
        server.SetFireTemperatureForTest(ingotSpot, 190);
        int picksBefore = Count(Metals.Tool(Metal.Copper, MetalTool.Pickaxe)), ingotsBefore = Count(Metals.Ingot(Metal.Copper));
        s.Client.SendChat("/gib stick 1"); // der Stiel der Spitzhacke
        await Until(() => Count(ItemIds.Stick) > 0, 3, "ein Stock");
        s.Client.SelectSlot(Slot(ItemIds.FireDrill));
        await Seconds(0.1);
        s.Client.UseBlock(pickSpot);
        s.Client.UseBlock(ingotSpot);
        ushort pick = Metals.Tool(Metal.Copper, MetalTool.Pickaxe), ingot = Metals.Ingot(Metal.Copper);
        await Until(() => Count(pick) > picksBefore && Count(ingot) > ingotsBefore, 3, "Spitzhacke und Barren herausgenommen");
        var hot = s.Client.Inventory.Snapshot().Where(x => x.Id == ingot).OrderByDescending(x => x.Data).First();
        Note($"Herausgenommen: {ItemRegistry.Describe(hot)}, {ItemRegistry.Describe(s.Client.Inventory.Snapshot().First(x => x.Id == pick))}");
        if (hot.Data < Heat.ColdBelow) Fail("Der Barren kommt nicht heiß aus der Form");
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        Shot("56_gegossen");
        s.SetInventoryOpen(false);

        // Aufräumen: Feuer und Formen weg
        server.SetBlocks((fire, BlockIds.Air), (pickSpot, BlockIds.Air), (ingotSpot, BlockIds.Air));
        server.SetOffHandForTest("Probe", ItemStack.Empty);
        s.Player.Body.Pitch = 0;
        await Seconds(0.5);
    }
}
