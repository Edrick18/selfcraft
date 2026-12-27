using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Chemistry;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Probelauf des Pakets Chemistry (Schritt „Chemie“): Gestein und Brocken, die neuen Gegenstände, der Kochtopf, die festen Satteltaschen und das Lexikon.</summary>
public partial class Probe
{
    partial void ChemistrySteps(List<(string Step, Func<GameSession, Task> Run)> steps) => steps.Add(("Chemie", ChemistryLook));

    private async Task ChemistryLook(GameSession s)
    {
        var server = s.Server!;
        int first = ContentPacks.Of(ContentId.Chemistry).FirstProbe;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -9; x <= 9; x++)
        for (int z = -12; z <= 5; z++)
        {
            b[feet.Offset(x, -2, z)] = BlockIds.Granite;
            b[feet.Offset(x, -1, z)] = BlockIds.Planks;
            for (int y = 0; y <= 6; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
        }
        for (int x = -3; x <= 0; x++)
        for (int y = 0; y <= 1; y++) b[feet.Offset(x, y, -5)] = x is -3 or 0 ? BlockIds.Limestone : x == -2 ? ChemistryBlocks.BoraxOre : ChemistryBlocks.AlumOre;
        b[feet.Offset(1, 0, -4)] = ChemistryBlocks.LooseBorax;
        b[feet.Offset(2, 0, -4)] = ChemistryBlocks.LooseAlum;
        var fire = feet.Offset(3, 0, -2);
        b[fire.Offset(0, -1, 0)] = BlockIds.Granite;
        b[fire] = BlockIds.CampfireLit;
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => s.Client.World.GetBlock(fire) == BlockIds.CampfireLit, 10, "Bühne der Chemie");
        await Seconds(1);
        Vec3d Spot(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        LookAt(s, Spot(-0.3, 0.3, -4.5));
        await Seconds(0.6);
        Shot($"{first}_1_gestein");

        // Kochtopf: Schwefelsäure ansetzen, mit einem leeren Eimer für das Ergebnis
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 20));
        server.PutInContainerForTest(fire, ContainerRules.InputSlot, new ItemStack(ItemIds.CookingPot, 1));
        ItemStack[] inside = [new(ItemIds.BucketWater, 1, 5), new(ItemIds.Saltpeter, 2), new(ChemistryItems.SulfurPowder, 4), new(ItemIds.Bucket, 1)];
        for (int i = 0; i < inside.Length; i++) server.PutInContainerForTest(fire, Casting.ContentFirst + i, inside[i]);
        server.SetFireTemperatureForTest(fire, 500);
        LookAt(s, fire.Center);
        await Seconds(0.4);
        s.Client.UseBlock(fire);
        await Until(() => s.InventoryScreen.IsOpen && s.Client.Container?.Kind == ContainerKind.Campfire, 5, "Feuerstelle offen");
        await Until(() => s.Client.Container!.Info.Contains("Schwefelsäure"), 5, "der Topf erkennt die Säure");
        await Seconds(0.5);
        Note($"Chemie: {s.Client.Container!.Info}");
        CheckWindow("Kochtopf Chemie", s.InventoryScreen);
        Shot($"{first}_2_kochtopf");
        server.SetProgressForTest(fire, 0.97);
        await Until(() => s.Client.Container?.Slots[ContainerRules.OutputSlot] is { Id: ChemistryItems.BucketAcid }, 8, "ein Eimer Schwefelsäure neben dem Topf");
        await Seconds(0.5);
        Shot($"{first}_3_kochtopf_fertig");
        s.SetInventoryOpen(false);
        await Seconds(0.3);

        // die neuen Gegenstände: am Boden und im Gepäck
        ushort[] all =
        [
            ChemistryItems.SturdyLeather, ChemistryItems.ChromeHide, ChemistryItems.SaltedHide, ChemistryItems.OiledHide, ChemistryItems.Pelt, ChemistryItems.SulfurPowder,
            ChemistryItems.CrushedChromite, ChemistryItems.Borax, ChemistryItems.BoraxPowder, ChemistryItems.Alum, ChemistryItems.CrushedAlum, ChemistryItems.SturdySaddlebags,
            ChemistryItems.BucketAcid, ChemistryItems.BucketChromium, ChemistryItems.BucketBorax, ChemistryItems.BucketAlum, ItemIds.SturdyBackpack, ItemIds.SturdyOreBag,
        ];
        s.Player.Body.Position = Spot(0, 0, 3);
        for (int i = 0; i < 12; i++) server.DropItemForTest(Spot(-2.5 + i % 6, 0.2, -1.5 + i / 6 * 1.0), new ItemStack(all[i], 1));
        await Seconds(1.2);
        await Closeup(s, () => (s.Renderer.ToLocal(Spot(0, 2.2, 1.4)), s.Renderer.ToLocal(Spot(0, 0.1, -1.1))), $"{first}_4_am_boden", 55, 0.4);
        server.ClearInventoryForTest("Probe");
        server.WearBagForTest("Probe", 0, ItemIds.SyntheticPack);
        for (int i = 0; i < all.Length; i++)
            server.SetSlotForTest("Probe", i < Inventory.HotbarSize ? i : Inventory.FirstContent + i - Inventory.HotbarSize, new ItemStack(all[i], 1, all[i] >= ChemistryItems.BucketAcid && all[i] <= ChemistryItems.BucketAlum ? 10 : 0));
        await Until(() => s.Client.Inventory[Inventory.FirstContent + all.Length - 1 - Inventory.HotbarSize].Id == ItemIds.SturdyOreBag, 5, "alles im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(1);
        Shot($"{first}_5_gepaeck");
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");

        // Größtes Gepäck: vier feste Erztaschen, auch im kleinsten Fenster
        for (int i = 0; i < Inventory.BagSlots; i++) server.WearBagForTest("Probe", i, ItemIds.SturdyOreBag);
        await Until(() => s.Client.Inventory.Size == Inventory.FirstContent + Inventory.BagSlots * Bags.MostSlots, 5, "vier feste Erztaschen");
        var window = GetWindow();
        var whole = window.Size;
        window.Size = RuleScreens[0];
        await Seconds(0.6);
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        CheckWindow("größtes Gepäck", s.InventoryScreen);
        Shot($"{first}_5b_vier_erztaschen");
        s.SetInventoryOpen(false);
        window.Size = whole;
        server.ClearInventoryForTest("Probe");
        await Seconds(0.3);

        // feste Satteltaschen am Wapiti und ihr Fenster mit 20 Feldern
        s.Player.Body.Position = Spot(0, 0, 3);
        await Seconds(0.3);
        int deer = server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Male, Spot(-4, 0, 1));
        server.MakeMountForTest(deer, Tack.Saddle | Tack.Bridle | Tack.Bags | Tack.SturdyBags | Tack.Tamed);
        await Until(() => s.Client.Entities.ContainsKey(deer) && s.Entities.TackShown(deer) == (Tack.Saddle | Tack.Bridle | Tack.Bags | Tack.SturdyBags), 8, "der gesattelte Wapiti");
        var beast = server.AnimalPositionForTest(deer)!.Value;
        s.Player.Body.Position = new Vec3d(beast.X + 3.2, feet.Y, beast.Z + 0.8);
        await Seconds(0.8);
        beast = server.AnimalPositionForTest(deer)!.Value;
        LookAt(s, beast + new Vec3d(0, 1.1, 0));
        await Seconds(0.4);
        Shot($"{first}_6_wapiti");
        s.Client.UseMount(deer, true);
        await Until(() => s.InventoryScreen.IsOpen && s.Client.Container?.Kind == ContainerKind.SaddleBags, 5, "das Sattelzeug-Fenster");
        await Seconds(0.8);
        CheckWindow("Sattelzeug mit festen Taschen", s.InventoryScreen);
        Shot($"{first}_7_sattelzeug");
        s.SetInventoryOpen(false);
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        s.LexiconScreen.Open("guide:chemie");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:chemie", 3, "Lexikonseite Chemie");
        await Seconds(0.8);
        if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon Chemie: " + over);
        Shot($"{first}_8_lexikon");
        s.LexiconScreen.Close();
        await Seconds(0.3);
    }
}
