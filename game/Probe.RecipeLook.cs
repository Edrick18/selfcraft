using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Angeglichene Rezepte: Matte, Strohdach, Standkorb, Esse und Blasebalg im Raster herstellen (Bild vom Raster), dann alles in einer Hütte der
/// Steinzeit, gebaut ohne ein einziges Brett. Dazu die Reuse aus Schilf im Wasser und neue Vorlagen auf dem Amboss.
/// </summary>
public partial class Probe
{
    private async Task RecipeLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        var client = s.Client;

        // Was im Gepäck liegt, ohne die vier Tragegestelle auf den Taschenplätzen: Die trägt der Probespieler immer
        ItemStack[] Carried() => [.. Room(s).Select(i => client.Inventory[i]).Where(x => !x.IsEmpty)];

        // ---------------- Im Raster: genau die Zutaten geben, einlegen, herausnehmen ----------------
        async Task Make(string name, int recipe, bool toolStays = false)
        {
            var r = Recipes.Get(recipe)!;
            server.ClearInventoryForTest("Probe");
            await Until(() => Carried().Length == 0, 4, "leeres Gepäck");
            int slot = 0;
            foreach (var part in r.Inputs.Select((id, i) => (Id: Recipes.IsGroup(id) ? Recipes.Variants(id).First() : id, N: r.Amount(i))).GroupBy(x => x.Id))
                server.SetSlotForTest("Probe", slot++, new ItemStack(part.Key, part.Sum(x => x.N)));
            if (r.Tool != ToolKind.None) server.SetSlotForTest("Probe", slot++, new ItemStack(Recipes.ExampleTool(r.Tool), 1));
            await Until(() => Carried().Length == slot, 4, $"{name}: Zutaten");
            s.SetInventoryOpen(true);
            client.FillRecipe(recipe);
            await Until(() => client.GridRecipe?.Id == recipe, 4, $"{name}: Rezept {recipe} eingelegt");
            await Seconds(0.5);
            Shot($"raster_{name}");
            client.ClickSlot(SlotArea.Output, 0, 2);
            await Until(() => client.Inventory.CountOf(r.Output.Id) == r.Output.Count, 4, $"{name}: {r.Output.Count} Stück hergestellt");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
            int rest = Carried().Where(x => x.Id != r.Output.Id).Sum(x => x.Count);
            if (rest != (r.Tool != ToolKind.None ? 1 : 0)) Fail($"{name}: Zutaten übrig ({rest})");
            Note($"{name}: {r.InputText} → {r.Output.Count} × {ItemRegistry.Get(r.Output.Id).Name}");
        }

        await Make("matte", 2350);
        await Make("strohdach", RoofingItems.RoofRecipes);
        await Make("strohfirst", RoofingItems.RoofRecipes + 1);
        await Make("standkorb", 3652);
        await Make("esse", 41);
        await Make("blasebalg", 35);
        await Make("reuse", 1581);
        await Make("leinentasche", 3403);
        await Make("handmuehle", 50);
        await Make("kettenhemd", 800 + ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Chain, ArmorStuff.Iron) - ItemIds.ArmorPart0);
        await Make("plattenhelm", 800 + ArmorParts.Id(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Iron) - ItemIds.ArmorPart0);
        await Make("brigantine", 900 + ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Brigandine, ArmorStuff.Iron) - ItemIds.ArmorPart1);
        server.ClearInventoryForTest("Probe");

        // ---------------- Hütte: Pfosten aus Stämmen, Flechtwand mit Lehm, Strohdach; vorn offen ----------------
        var b = new Dictionary<BlockPos, ushort>();
        const int x0 = -4, x1 = 4, z0 = -10, z1 = -4;
        for (int x = x0; x <= x1; x++)
        for (int z = z0; z <= z1; z++)
        {
            b[P(x, -1, z)] = BlockIds.Dirt;
            bool ex = x is x0 or x1, ez = z is z0 or z1;
            if (z == z1 && !ex) continue;
            if (ex || ez) for (int y = 0; y < 3; y++) b[P(x, y, z)] = ex && ez ? BlockIds.Log : BlockIds.WattleDaub;
        }
        for (int a = z0, e = z1, y = 3; a <= e; a++, e--, y++)
        {
            for (int x = x0; x <= x1; x++)
                if (a == e) b[P(x, y, a)] = Roofs.Ridge(RoofKind.Thatch, 0);
                else (b[P(x, y, a)], b[P(x, y, e)]) = (Roofs.Slope(RoofKind.Thatch, 2), Roofs.Slope(RoofKind.Thatch, 0));
            for (int z = a + 1; z < e; z++) b[P(x0, y, z)] = b[P(x1, y, z)] = BlockIds.WattleDaub;
        }
        for (int x = -2; x <= 1; x++)
        for (int z = -8; z <= -6; z++) b[P(x, 0, z)] = Decor.ReedMat;
        var basket = P(-3, 0, -8);
        b[basket] = BlockIds.ReedBasket;
        b[P(-3, 0, -7)] = BlockIds.ReedBasket;
        // dasselbe draußen im Hellen
        for (int x = 11; x <= 13; x++)
        for (int z = -4; z <= -3; z++) b[P(x, 0, z)] = Decor.ReedMat;
        b[P(11, 0, -5)] = b[P(13, 0, -5)] = BlockIds.ReedBasket;
        // Esse und Blasebalg stehen draußen vor der Hütte: Drinnen finge das Stroh Feuer
        var forge = P(7, 0, -6);
        for (int x = 5; x <= 9; x++)
        for (int z = -8; z <= -4; z++) b[P(x, -1, z)] = BlockIds.Granite;
        b[forge] = BlockIds.Forge;
        b[P(8, 0, -6)] = BlockIds.Bellows;
        // Wasserloch mit der Reuse
        for (int x = -10; x <= -7; x++)
        for (int z = -7; z <= -4; z++) (b[P(x, -1, z)], b[P(x, -2, z)]) = (BlockIds.Water, BlockIds.Sand);
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => client.World.GetBlock(forge) == BlockIds.Forge && client.World.GetBlock(basket) == BlockIds.ReedBasket, 5, "Hütte steht");
        await Seconds(2);
        await BuildingShot(s, "huette_vorn", V(3, 0, 4), V(0.5, 2.2, -7), 1.5);
        await HighShot(s, "strohdach_oben", V(6, 7, 0), V(0, 4, -7), 1.2);
        await BuildingShot(s, "matte_und_korb", V(0.5, 0, -4.6), V(-1.6, 0.1, -8));
        await BuildingShot(s, "standkorb_nah", V(-1.4, 0, -6.4), V(-3, 0.3, -7.6));
        await BuildingShot(s, "matte_und_korb_draussen", V(12.5, 0, -1), V(12.5, 0.1, -4.5));
        await BuildingShot(s, "esse_blasebalg", V(6.2, 0, -3.2), V(7.6, 0.5, -6));

        // Der Standkorb nimmt etwas auf
        server.PutInContainerForTest(basket, 0, new ItemStack(ItemIds.Berries, 12));
        server.PutInContainerForTest(basket, 1, new ItemStack(ItemIds.ReedStalk, 24));
        s.Player.Teleport(V(-1.6, 0, -7.6));
        await Seconds(0.4);
        client.UseBlock(basket);
        await Until(() => client.Container?.Kind == ContainerKind.ReedBasket, 4, "Standkorb offen");
        if (client.Container?.Slots.Length != ReedBaskets.Slots) Fail($"Standkorb: {client.Container?.Slots.Length} Felder");
        await Seconds(0.4);
        Shot("standkorb_offen");
        s.SetInventoryOpen(false);

        // Esse mit Blasebalg brennt
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Charcoal, 8));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.FireDrill, 1));
        s.Player.Teleport(V(6.4, 0, -4));
        await Until(() => client.Inventory[1].Id == ItemIds.FireDrill, 4, "Holzkohle und Feuerbohrer");
        await Seconds(0.4); // bis der Server weiß, dass man an der Esse steht
        client.UseBlock(forge);
        await Until(() => client.Container?.Kind == ContainerKind.Forge, 4, "Esse offen");
        client.ClickSlot(SlotArea.Inventory, 0, 2);
        await Until(() => client.Inventory.CountOf(ItemIds.Charcoal) < 8, 4, "Holzkohle in der Esse");
        await HoldIgnite(s, forge);
        await Until(() => client.Container is { Lit: true }, 6, "Esse brennt");
        await Seconds(1);
        Shot("esse_fenster");
        s.SetInventoryOpen(false);
        await BuildingShot(s, "esse_brennt", V(6.2, 0, -3.2), V(7.6, 0.5, -6), 1.5);

        // Reuse: der Reif vorn ist aus Schilf
        var trap = P(-8, -1, -6);
        server.SetBlocks([(trap, BlockIds.FishTrap)]);
        await Seconds(1.2);
        await BuildingShot(s, "reuse", V(-7.6, 0, -3), V(-8, -0.9, -6));

        // ---------------- Amboss: die Vorlagen aus einem Barren ----------------
        ushort cu = Metals.Ingot(Metal.Copper);
        var picks = new[] { Metals.Tool(Metal.Copper, MetalTool.Pickaxe), Metals.Tool(Metal.Copper, MetalTool.Axe), Metals.Tool(Metal.Copper, MetalTool.Sword), Metals.Tool(Metal.Copper, MetalTool.Hammer), Hunting.Arrowhead(Metal.Copper) };
        var anvils = picks.Select((_, i) => P(-4 + 2 * i, 0, 2)).ToArray();
        server.SetBlocks([.. anvils.Select(a => (a, BlockIds.CopperAnvil))]);
        await Until(() => anvils.All(a => client.World.GetBlock(a) == BlockIds.CopperAnvil), 4, "Ambosse");
        for (int i = 0; i < picks.Length; i++)
        {
            var r = Forging.For(cu).Single(x => x.Output.Id == picks[i]);
            if (r.Ingots != 1) Fail($"{r.Name}: {r.Ingots} Barren");
            server.PutInContainerForTest(anvils[i], ContainerRules.AnvilInputSlot, Heat.With(new ItemStack(cu, 1), 1050));
            s.Player.Teleport(V(-4 + 2 * i, 0, 4));
            await Seconds(0.3);
            client.SmithAction(SmithActionKind.Select, anvils[i], recipe: r.Id);
            await Until(() => client.PieceOn(anvils[i])?.Recipe == r.Id, 4, $"Vorlage {r.Name}");
        }
        server.ClearInventoryForTest("Probe");
        await BuildingShot(s, "amboss_vorlagen", V(-1, 0.6, 4.6), V(-1, 0.6, 1.6), 1.2);
        // von selbst fertig schlagen; ohne Stock bleibt das Beil liegen, mit Stock kommt es herunter
        server.SetSlotForTest("Probe", 0, new ItemStack(Metals.Tool(Metal.Bronze, MetalTool.Hammer), 1));
        server.SetSlotForTest("Probe", Inventory.HotbarSize - 1, ItemStack.Empty);
        s.Player.Teleport(V(-2, 0, 3.6));
        client.SelectSlot(0);
        await Seconds(0.4);
        var axe = anvils[1];
        foreach (var m in SmithSolver.Plan(client.PieceOn(axe)!)) client.SmithMove(axe, m);
        await Until(() => server.ContainerSlotsForTest(axe)[ContainerRules.AnvilInputSlot].Id == picks[1], 15, "Beil fertig, es liegt noch auf dem Amboss");
        await BuildingShot(s, "beil_ohne_stiel", V(-2, 0, 3.6), V(-2, 0.8, 2));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Stick, 1));
        server.PutInContainerForTest(axe, ContainerRules.AnvilInputSlot, new ItemStack(picks[1], 1)); // kalt, damit es ohne Zange geht
        await Until(() => client.Inventory.CountOf(ItemIds.Stick) == 1, 4, "ein Stock");
        client.SelectSlot(3);
        await Seconds(0.3);
        client.UseBlock(axe);
        await Until(() => client.Inventory.CountOf(picks[1]) == 1 && client.Inventory.CountOf(ItemIds.Stick) == 0, 4, "Beil mit Stiel im Gepäck, der Stock ist verbraucht");
        await Seconds(0.3);
        Shot("beil_mit_stiel");
        server.ClearInventoryForTest("Probe");
    }
}
