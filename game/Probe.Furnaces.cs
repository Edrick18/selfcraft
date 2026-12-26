using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Umbau Schritt 4 im Probelauf: Rennofen mit Kamin, Zementationsofen aus Feuerziegelmauern mit Ofenklappe.</summary>
public partial class Probe
{
    private async Task FurnaceStructures(GameSession s)
    {
        var server = s.Server!;
        await ClearHotbar(s);
        int Count(ushort id) => s.Client.Inventory.CountOf(id);
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);
        ushort iron = Metals.Ingot(Metal.Iron), steel = Metals.Ingot(Metal.Steel), hammer = Metals.Tool(Metal.Copper, MetalTool.Hammer);
        var given = new[] { iron, ItemIds.Charcoal, ItemIds.FireDrill, ItemIds.IronOreChunk, hammer };
        var before = given.ToDictionary(id => id, Count);
        foreach (var cmd in new[] { "iron_ingot 2", "charcoal 14", "fire_drill 1", "iron_ore_chunk 40", "copper_hammer 1" })
            s.Client.SendChat("/gib " + cmd);
        await Until(() => given.All(id => Count(id) > before[id]), 3, "Eisen, Holzkohle, Erz und Feuerbohrer bekommen");

        // Granitboden; links der Rennofen mit Kamin, rechts der Zementationsofen mit Klappe nach vorn
        var feet = s.Player.WorldPosition.ToBlockPos();
        var build = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int dz = -7; dz <= -1; dz++)
        for (int dx = -3; dx <= 4; dx++)
        {
            build.Add((feet.Offset(dx, -1, dz), BlockIds.Granite));
            for (int dy = 0; dy <= 3; dy++) build.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
        }
        var bloomery = feet.Offset(-2, 0, -4);
        build.Add((bloomery, BlockIds.Bloomery));
        build.Add((bloomery.Offset(0, 1, 0), BlockIds.BloomeryChimney));
        var core = feet.Offset(2, 0, -5);
        var hatch = core.Offset(0, 0, 1);
        for (int dz = -1; dz <= 1; dz++)
        for (int dx = -1; dx <= 1; dx++)
        {
            build.Add((core.Offset(dx, 1, dz), BlockIds.FireBrickWall));
            if (dx != 0 || dz != 0) build.Add((core.Offset(dx, 0, dz), BlockIds.FireBrickWall));
        }
        build.Add((core, BlockIds.CementationFurnace));
        build.Add((hatch, BlockIds.FurnaceHatch));
        var anvil = feet.Offset(0, 0, -2);
        build.Add((anvil, BlockIds.Anvil));
        server.SetBlocks(build.ToArray());
        await Until(() => s.Client.World.GetBlock(hatch) == BlockIds.FurnaceHatch && s.Client.World.GetBlock(bloomery.Offset(0, 1, 0)) == BlockIds.BloomeryChimney,
            3, "Öfen stehen");
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.25;

        // Rennofen: Erz und Holzkohle hinein, anzünden – mit Kamin zieht er
        s.Client.SelectSlot(Slot(ItemIds.IronOreChunk));
        await Seconds(0.2);
        for (int i = 0; i < 30 && Slot(ItemIds.IronOreChunk) >= 0; i++)
        {
            s.Client.UseBlock(bloomery, many: true);
            await Seconds(0.08);
        }
        s.Client.SelectSlot(Slot(ItemIds.Charcoal));
        await Seconds(0.2);
        for (int i = 0; i < HearthView.FullCoal; i++) s.Client.UseBlock(bloomery);
        await Until(() => server.ContainerSlotsForTest(bloomery) is { } laid && laid[ContainerRules.FuelSlot].Count == HearthView.FullCoal && !laid[ContainerRules.InputSlot].IsEmpty, 3, "Erz und Holzkohle im Rennofen");
        await Seconds(0.4);
        Note("Rennofen: " + HearthView.BloomeryText(s.Client.Displays.GetValueOrDefault(bloomery)).Replace("\n", " / "));
        await HoldIgnite(s, bloomery);
        await Until(() => s.Client.World.GetBlock(bloomery) == BlockIds.BloomeryLit, 3, "Rennofen brennt mit Kamin");

        // Zementationsofen über die Klappe öffnen und füllen: Brennstoff, Packkohle (5 für 2 Barren), zwei Eisenbarren
        s.Client.SelectSlot(Slot(iron));
        await Seconds(0.1);
        s.Client.UseBlock(hatch);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Cementation, 3, "Klappe öffnet die Zementierkiste");
        int coal = Slot(ItemIds.Charcoal);
        s.Client.ClickSlot(SlotArea.Inventory, coal, 0);
        await Seconds(0.1);
        s.Client.ClickSlot(SlotArea.Container, ContainerRules.FuelSlot, 1);
        s.Client.ClickSlot(SlotArea.Container, ContainerRules.FuelSlot, 1);
        for (int i = 0; i < Smithing.CementPackNeeded(2); i++) s.Client.ClickSlot(SlotArea.Container, ContainerRules.CementPackSlot, 1);
        s.Client.ClickSlot(SlotArea.Inventory, coal, 0);
        await Until(() => s.Client.Container!.Slots[ContainerRules.CementPackSlot].Count == 5, 3, "Packkohle liegt drin");
        s.Client.ClickSlot(SlotArea.Inventory, Slot(iron), 2);
        await Until(() => s.Client.Container!.Slots[ContainerRules.CementIronFirst].Id == iron, 3, "Eisen eingepackt");
        s.SetInventoryOpen(false);
        await HoldIgnite(s, hatch);
        await Until(() => s.Client.World.GetBlock(core) == BlockIds.CementationFurnaceLit, 3, "Zementationsofen brennt");
        server.SetCementationForTest(core, 1150, 0.4); // statt aufzuheizen und 60 Stunden zu warten
        await Seconds(1.2);
        Shot("60_rennofen_zementationsofen");

        s.Client.SelectSlot(Slot(iron) is var none && none < 0 ? 0 : none);
        s.Client.UseBlock(hatch);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Cementation, 3, "Zementierkiste wieder offen");
        await Seconds(0.5);
        Note($"Zementationsofen: {s.Client.Container!.Info}");
        Shot("61_zementierkiste");
        server.SetCementationForTest(core, 1150, 0.9999);
        await Until(() => s.Client.Container?.Slots[ContainerRules.CementIronFirst].Id == ItemIds.BlisterSteel, 10, "Eisen wurde zu Blasenstahl");
        Note($"Zementationsofen fertig: {ItemRegistry.Describe(s.Client.Container!.Slots[ContainerRules.CementIronFirst])}, "
             + $"Packkohle übrig: {s.Client.Container.Slots[ContainerRules.CementPackSlot].Count}");
        Shot("110_blasenstahl_fertig");

        // Vintage-Treue 7, Teil 4c: glühenden Blasenstahl herausnehmen und am Amboss zu Stahl ausschmieden
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.SteelTongs, 1)); // Glühendes hält nur, wer eine Zange hat
        await Until(() => s.Client.OffHand.Id == ItemIds.SteelTongs, 3, "Zange in der Nebenhand");
        s.Client.ClickSlot(SlotArea.Container, ContainerRules.CementIronFirst, 2);
        await Until(() => Count(ItemIds.BlisterSteel) == 2, 3, "Blasenstahl im Inventar");
        s.SetInventoryOpen(false);
        await Seconds(0.2);
        s.Player.Body.Pitch = -0.6;
        s.Client.SelectSlot(Slot(ItemIds.BlisterSteel));
        await Seconds(0.1);
        s.Client.UseBlock(anvil);
        await Until(() => s.AnvilPicker.IsOpen && s.Client.Smith is { Item.Id: ItemIds.BlisterSteel }, 3, "Blasenstahl auf dem Amboss");
        s.AnvilPicker.Choose(Forging.For(ItemIds.BlisterSteel).Single().Id);
        await Until(() => s.Client.PieceOn(anvil) is not null && !s.AnvilPicker.IsOpen, 3, "Vorlage Stahlbarren gewählt");
        s.Client.SelectSlot(Slot(hammer));
        s.Player.SmithMode = SmithMode.Split;
        await Seconds(0.5);
        Note($"Blasenstahl auf dem Amboss: {s.Client.PieceOn(anvil)!.SlagCount} Würfel Schlacke (lila), {s.Client.PieceOn(anvil)!.Wrong()} falsch");
        Shot("111_blasenstahl_amboss");
        int steelBefore = Count(steel);
        foreach (var m in SmithSolver.Plan(s.Client.PieceOn(anvil)!)) s.Client.SmithMove(anvil, m);
        await Until(() => Count(steel) > steelBefore && s.AnvilView.VoxelsAt(anvil) == 0, 5, "Stahlbarren aus Blasenstahl");
        Note($"Ausgeschmiedet: {ItemRegistry.Describe(s.Client.Inventory.Snapshot().First(x => x.Id == steel))}");

        // Aufräumen (auch das Inventar: Hammer, Barren und Holzkohle füllten sonst den Rucksack)
        server.ClearInventoryForTest("Probe");
        var clear = build.Select(b => (b.Item1, b.Item1.Y < feet.Y ? b.Item2 : BlockIds.Air)).ToArray();
        server.SetBlocks(clear);
        s.Player.Body.Pitch = 0;
        await Seconds(0.5);
    }
}
