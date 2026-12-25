using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>Bilder im Inventar: Rucksack, Schnellleiste, Gegenstandsliste, Blickziel und Lexikon zeigen Blöcke und Gegenstände als Körper; vier Blöcke mit Zutat auch in der Hand.</summary>
public partial class Probe
{
    private async Task BlockPictures(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        ushort[] pack =
        [
            BlockIds.Stone, BlockIds.Planks, BlockIds.SlagBrick, BlockIds.Chest, BlockIds.Torch, ItemIds.StickRod, BlockIds.Log, BlockIds.Leaves, Glazing.Block,
            BlockIds.Dirt, BlockIds.Sand, BlockIds.Gravel, BlockIds.Bloomery, BlockIds.Anvil, BlockIds.WoodDoor, BlockIds.TripHammer, BlockIds.SkepBees, BlockIds.Windmill,
            BlockIds.BrickWall, BlockIds.IronOre, BlockIds.CoalOre, BlockIds.Barrel, BlockIds.Millstone, BlockIds.DryRack, ItemIds.Wheat, ItemIds.CookedMeat, ItemIds.WoodTongs,
        ];
        for (int i = 0; i < pack.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(pack[i], ItemRegistry.Get(pack[i]).MaxStack > 1 ? 8 : 1));
        await Until(() => s.Client.Inventory.CountOf(BlockIds.DryRack) > 0, 5, "der Rucksack ist gefüllt");
        await Seconds(0.6);
        Shot("block_1_leiste");

        var clock = System.Diagnostics.Stopwatch.StartNew();
        s.SetInventoryOpen(true);
        long opened = clock.ElapsedMilliseconds;
        await Seconds(0.8);
        Shot("block_2_rucksack");
        foreach (var (word, name) in ((string, string)[])[("bretter", "bretter"), ("erz", "erz"), ("glas", "glas"), ("lampe", "lampe"), ("topf", "topf"), ("samen", "samen"),
            ("barren", "barren"), ("polster", "polster"), ("kupfer", "kupfer"), ("fell", "fell"), ("becher", "becher")])
        {
            s.InventoryScreen.SearchForProbe(word);
            await Seconds(0.5);
            Shot($"block_3_liste_{name}");
        }
        s.InventoryScreen.SearchForProbe("");
        ushort[] things =
        [
            ItemIds.CookedMeat, ItemIds.Wheat, ItemIds.PotMeal0, ItemIds.PotMeal0 + 1, ItemIds.PotMeal0 + 2, ItemIds.PotMeal0 + 3, ItemIds.HerbTeaPot, ItemIds.BowlMeal0, ItemIds.BowlMeal0 + 1,
            ItemIds.StickRod, ItemIds.Leather, ItemIds.LinenShirt, ItemIds.FurCoat, ItemIds.StrawHat, ItemIds.LinenHood, ItemIds.FurBoots, ItemIds.HealingDraught, ItemIds.WoundSalve,
            ArmorParts.Id(ArmorSpot.UpperArms, ArmorForm.Plate, ArmorStuff.Iron), ArmorParts.Id(ArmorSpot.Forearms, ArmorForm.Plate, ArmorStuff.Iron), ArmorParts.Id(ArmorSpot.Thighs, ArmorForm.Plate, ArmorStuff.Iron),
            ArmorParts.Id(ArmorSpot.Shins, ArmorForm.Plate, ArmorStuff.Iron), ArmorParts.Id(ArmorSpot.Helm, ArmorForm.Plate, ArmorStuff.Iron), ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Iron),
            ItemIds.Shield0, ItemIds.Cup, ItemIds.FlintPowder,
        ];
        for (int i = 0; i < things.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(things[i], ItemRegistry.Get(things[i]).MaxStack > 1 ? 8 : 1));
        await Until(() => s.Client.Inventory.CountOf(ItemIds.FlintPowder) > 0, 5, "der Rucksack ist voll Gegenstände");
        await Seconds(0.6);
        Shot("block_2_gegenstaende");
        s.SetInventoryOpen(false);

        // In der Hand dieselbe Form wie im Fach
        ushort duct = ItemCatalog.Listed.First(d => Electrics.PartOf(d.Id) == ElectricPart.Duct).Id;
        foreach (var (id, name) in ((ushort, string)[])[(BlockIds.TripHammer, "hammerwerk"), (BlockIds.OilLamp, "oellampe"), (BlockIds.SkepBees, "bienenkorb"), (duct, "durchfuehrung"), (ItemIds.HerbTeaPot, "teetopf")])
        {
            server.SetSlotForTest("Probe", 0, new ItemStack(id, 1));
            s.Client.SelectSlot(0);
            await Until(() => s.Client.Inventory.CountOf(id) > 0, 5, $"{name} ist im Rucksack");
            await Seconds(0.7);
            Shot($"block_6_hand_{name}");
        }
        Note($"Rucksack zum ersten Mal geöffnet in {opened} ms");
        if (opened > 250) Fail($"Blockbilder: der Rucksack öffnet erst nach {opened} ms");

        // Angeschaute Blöcke: das Bild am Blickziel ist das aus dem Rucksack
        var at = s.Player.WorldPosition.ToBlockPos().Offset(0, 0, -3);
        ushort turned = Facings.Make(BlockIds.ClayOven, 2);
        if (BlockMaterials.Icon(turned) != BlockMaterials.Icon(BlockIds.ClayOven)) Fail("Blockbilder: der gedrehte Lehmbackofen hat ein anderes Bild als der im Rucksack");
        if (BlockMaterials.Icon(BlockIds.Stone)!.GetWidth() <= BlockMaterials.Icon(ItemIds.StickRod)!.GetWidth()) Fail("Blockbilder: Stein hat noch das flache Bild");
        if (BlockMaterials.Icon(ItemIds.CookedMeat)!.GetWidth() <= BlockMaterials.Icon(ItemIds.StickRod)!.GetWidth()) Fail("Blockbilder: das Fleisch hat noch das flache Bild");
        server.SetBlocks((at.Offset(0, -1, 0), BlockIds.Stone), (at, turned), (at.Offset(0, 1, 0), BlockIds.Air), (at.Offset(0, 0, 1), BlockIds.Air), (at.Offset(0, 1, 1), BlockIds.Air));
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.4;
        await Until(() => s.Hud.LookAtText.Contains("Lehmbackofen"), 5, "der Backofen ist im Blick");
        await Seconds(0.4);
        Shot("block_4_blickziel");
        s.OpenLexicon($"item:{BlockIds.Bloomery}");
        await Seconds(0.8);
        Shot("block_5_lexikon");
        s.CloseLexicon();
        server.SetBlocks((at, BlockIds.Air));
        server.ClearInventoryForTest("Probe");
    }
}
