using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Mahlzeiten: Suppe kocht im Fenster der Feuerstelle, Steintöpfe werden gefüllt, abgestellt, mit Bienenwachs versiegelt und wieder geöffnet, aus der
/// Schüssel isst man nur, bis man satt ist; dazu Bilder in der Hand, im Rucksack und im Lexikon.
/// </summary>
public partial class Probe
{
    private async Task MealsLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var clear = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int x = -2; x <= 8; x++)
        for (int z = -2; z <= 8; z++)
        {
            clear.Add((feet.Offset(x, -1, z), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) clear.Add((feet.Offset(x, up, z), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        ItemStack S(ushort id, int count = 1, int data = 0, int extra = 0) => new(id, count, data, extra);
        const int now = 5_000_000; // Frist weit in der Zukunft, damit beim Knipsen nichts verdirbt
        ItemStack Crock(MealKind k, int servings, bool seal = false) => S(Cooking.CrockMeal(k, seal), 1, now & ~7 | servings, k switch
        {
            MealKind.Jam => Cooking.Mix([ItemIds.Berries, ItemIds.Grapes, ItemIds.BucketHoney]),
            MealKind.Soup => Cooking.Mix([ItemIds.Cabbage, ItemIds.RawMeat]),
            MealKind.MeatStew => Cooking.Mix([ItemIds.RawMeat, ItemIds.RawMeat, ItemIds.Carrot]),
            _ => 0,
        });

        // ---------------- Suppe kochen ----------------
        var fire = feet.Offset(2, 0, 2);
        server.SetBlocks((fire, BlockIds.CampfireLit));
        await Until(() => s.Client.World.GetBlock(fire) == BlockIds.CampfireLit, 3, "Feuerstelle brennt");
        server.ClearInventoryForTest("Probe");
        server.PutInContainerForTest(fire, ContainerRules.FuelSlot, S(ItemIds.Coal, 8));
        server.PutInContainerForTest(fire, ContainerRules.InputSlot, S(ItemIds.CookingPot));
        server.PutInContainerForTest(fire, Casting.ContentFirst, S(ItemIds.Cabbage, 6));
        server.PutInContainerForTest(fire, Casting.ContentFirst + 1, S(ItemIds.RawMeat, 6));
        server.PutInContainerForTest(fire, Casting.ContentFirst + 2, Barrels.Bucket(ItemIds.WaterLiquid, 8));
        server.LightForTest(fire);
        LookFrom(s, new Vec3d(fire.X + 0.5, feet.Y, fire.Z + 2.2), new Vec3d(fire.X + 0.5, feet.Y + 0.4, fire.Z + 0.5));
        await Seconds(0.5);
        s.Client.UseBlock(fire);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Campfire, 3, "Fenster der Feuerstelle");
        await Seconds(1);
        Note("Suppe: " + s.Client.Container!.Info);
        Shot("mahl_01_suppe_kocht");
        server.SetFurnaceTemperatureForTest(fire, 500); // Aufheizen und langes Köcheln abkürzen
        server.SetProgressForTest(fire, 0.95);
        await Until(() => s.Client.Container?.Slots[ContainerRules.OutputSlot].Id == ItemIds.PotSoup, 30, "Suppe gekocht");
        await Seconds(0.5);
        if (s.Client.Container!.Slots[Casting.ContentFirst + 2] is not { Id: ItemIds.BucketWater, Data: 2 }) Fail("Wassereimer: nicht 2 l übrig");
        Note("Fertig: " + ItemRegistry.Describe(s.Client.Container.Slots[ContainerRules.OutputSlot]));
        Shot("mahl_02_suppe_fertig");
        s.SetInventoryOpen(false);

        // ---------------- Steintopf füllen, abstellen, versiegeln, öffnen ----------------
        await HandTo(s, 0, S(ItemIds.Crock));
        s.Client.UseBlock(fire);
        ushort open = Cooking.CrockMeal(MealKind.Soup), shut = Cooking.CrockMeal(MealKind.Soup, seal: true);
        await Until(() => s.Client.Inventory[0].Id == open, 3, "Steintopf gefüllt");
        await Seconds(0.6);
        Note("In der Hand: " + ItemRegistry.Describe(s.Client.Inventory[0]));
        Shot("mahl_03_gefuellt");
        var spot = feet.Offset(4, 0, 2);
        s.Client.UseBlock(spot.Offset(0, -1, 0), sneak: true);
        await Until(() => s.Client.World.GetBlock(spot) == BlockIds.GroundStorage && s.DisplayView.PartsAt(spot) > 0, 3, "abgestellt");
        LookFrom(s, new Vec3d(spot.X + 0.3, feet.Y, spot.Z + 1.6), new Vec3d(spot.X + 0.25, feet.Y + 0.2, spot.Z + 0.25));
        await Seconds(0.7);
        Shot("mahl_04_abgestellt");
        await HandTo(s, 0, S(ItemIds.Beeswax, 3));
        s.Client.UseBlock(spot);
        await Until(() => server.ContainerSlotsForTest(spot).Any(x => x.Id == shut), 3, "versiegelt");
        await Seconds(0.7);
        Shot("mahl_05_versiegelt");
        await HandTo(s, 0, S(ItemIds.Bowl));
        s.Client.UseBlock(spot);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.BowlSoup) == 1 && server.ContainerSlotsForTest(spot).Any(x => x.Id == open && Cooking.Servings(x) == 3), 3, "geöffnet und geschöpft");

        // ---------------- Essen, bis man satt ist ----------------
        int at = Enumerable.Range(0, Inventory.HotbarSize).First(i => s.Client.Inventory[i].Id == ItemIds.BowlSoup);
        s.Client.SelectSlot(at);
        s.Client.SendChat("/satt 1300");
        await Until(() => s.Client.Stats is { Satiety: > 1250 and < 1301 }, 3, "fast satt");
        s.Client.Eat();
        await Until(() => Cooking.EatenOf(s.Client.Inventory[at]) > 0, 3, "ein Rest bleibt in der Schüssel");
        Note("Rest: " + ItemRegistry.Describe(s.Client.Inventory[at]));
        await Seconds(0.5);
        Shot("mahl_06_rest");

        // ---------------- Alle Steintöpfe am Boden ----------------
        BlockPos a = feet.Offset(4, 0, 5), b = feet.Offset(5, 0, 5), c = feet.Offset(6, 0, 5);
        server.SetBlocks((spot, BlockIds.Air), (a, BlockIds.GroundStorage), (b, BlockIds.GroundStorage), (c, BlockIds.GroundStorage));
        await Until(() => s.Client.World.GetBlock(c) == BlockIds.GroundStorage, 3, "drei Plätze");
        ItemStack[][] ground =
        [
            [S(ItemIds.RawCrock), S(ItemIds.Crock), Crock(MealKind.MeatStew, 4), Crock(MealKind.VegetableStew, 4)],
            [Crock(MealKind.Porridge, 4), Crock(MealKind.ScrambledEggs, 4), Crock(MealKind.Soup, 4), Crock(MealKind.Jam, 4)],
            [S(ItemIds.PotSoup, 1, now & ~7 | 4), S(ItemIds.PotJam, 1, now & ~7 | 4), Crock(MealKind.Soup, 4, true), Crock(MealKind.Jam, 4, true)],
        ];
        BlockPos[] places = [a, b, c];
        for (int i = 0; i < 3; i++)
            for (int k = 0; k < 4; k++) server.PutInContainerForTest(places[i], k, ground[i][k]);
        await Until(() => places.All(p => s.DisplayView.PartsAt(p) > 20), 4, "alle stehen da");
        server.ClearInventoryForTest("Probe");
        LookFrom(s, new Vec3d(b.X + 0.5, feet.Y + 0.1, b.Z + 2.3), new Vec3d(b.X + 0.5, feet.Y + 0.15, b.Z + 0.5));
        await Seconds(1.2);
        Shot("mahl_10_am_boden");
        LookFrom(s, new Vec3d(c.X + 0.5, feet.Y - 0.6, c.Z + 1.5), new Vec3d(c.X + 0.4, feet.Y + 0.2, c.Z + 0.5));
        await Seconds(0.8);
        Shot("mahl_11_am_boden_nah");

        // ---------------- In der Hand ----------------
        LookFrom(s, new Vec3d(feet.X + 3.5, feet.Y, feet.Z + 1.5), new Vec3d(feet.X + 3.5, feet.Y + 1.2, feet.Z - 6));
        foreach (var (stack, name) in new[]
                 {
                     (S(ItemIds.Crock), "steintopf"), (Crock(MealKind.Jam, 4), "steintopf_marmelade"), (Crock(MealKind.MeatStew, 4, true), "versiegelt"),
                     (S(ItemIds.BowlSoup, 1, now), "schuessel_suppe"), (S(ItemIds.BowlJam, 1, now), "schuessel_marmelade"), (S(ItemIds.PotJam, 1, now & ~7 | 4), "topf_marmelade"),
                 })
        {
            await HandTo(s, 0, stack);
            await Seconds(0.6);
            Shot("mahl_20_hand_" + name);
        }

        // ---------------- Rucksack und Lexikon ----------------
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < MealItems.Ids.Length; i++)
        {
            ushort id = MealItems.Ids[i];
            server.SetSlotForTest("Probe", i, S(id, 1, Cooking.HoldsServings(id) ? now & ~7 | 4 : Cooking.IsBowlMeal(id) ? now : 0));
        }
        await Seconds(0.4);
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("mahl_30_rucksack");
        s.SetInventoryOpen(false);
        s.OpenLexicon("guide:kochtopf");
        await Seconds(0.9);
        Shot("mahl_31_lexikon");
        for (int page = 2; page <= 5 && s.LexiconScreen.ScrollForProbe(620); page++)
        {
            await Seconds(0.4);
            Shot($"mahl_31_lexikon_{page}");
        }
        s.OpenLexicon($"item:{Cooking.CrockMeal(MealKind.Jam, seal: true)}");
        await Seconds(0.7);
        Shot("mahl_32_versiegelt");
        s.CloseLexicon();
        MouseCapture.Capture();
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/satt");
        server.SetBlocks([(fire, BlockIds.Air), .. places.Select(p => (p, BlockIds.Air))]);
        LookFrom(s, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5), new Vec3d(feet.X + 0.5, feet.Y + 1.6, feet.Z - 5));
        await Seconds(0.3);
    }
}
