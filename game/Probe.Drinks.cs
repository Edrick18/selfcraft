using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Getränke: mit echten Klicks Rebe und Obstpresse setzen, Trauben pflücken, pressen (rechte Taste halten), den Becher füllen,
/// ins Fass gießen und trinken; dann den Saft gären lassen, Wein schöpfen und trinken, bis das Bild schwankt; zuletzt Korn keimen
/// lassen, im Lehmbackofen zu Malz darren, Würze gären lassen und Bier schöpfen; dann die Destille auf die Feuerstelle setzen, Wasser und
/// Bier eingießen, Wodka brennen und trinken; schließlich Bienenkorb aufstellen, ein Volk einziehen und den Korb volllaufen lassen,
/// ernten, Waben pressen und den Honig zu Met gären lassen.
/// </summary>
public partial class Probe
{
    private async Task Drink(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var clear = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = -5; a <= 1; a++)
        for (int sd = -4; sd <= 4; sd++)
        {
            clear.Add((feet.Offset(a, -1, sd), BlockIds.Granite));
            for (int up = 0; up <= 3; up++) clear.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        var press = feet.Offset(-2, 0, 0);
        var vine = feet.Offset(-2, 0, 2);
        var barrel = feet.Offset(-2, 0, -2);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);

        // Blick auf einen Punkt in der Höhe dy über dem Boden des Blocks
        void Look(BlockPos at, double dy, Vec3d? from = null)
        {
            var from_ = from ?? stand;
            double x = at.X + 0.5 - from_.X, z = at.Z + 0.5 - from_.Z, y = at.Y + dy - (from_.Y + 1.62);
            s.Player.Body.Position = from_;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }

        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.GrapeVine, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(BlockIds.FruitPress, 1));
        server.SetSlotForTest("Probe", 2, new ItemStack(ItemIds.Grapes, 32));
        server.SetSlotForTest("Probe", 3, new ItemStack(ItemIds.Bucket, 1));
        server.SetSlotForTest("Probe", 4, new ItemStack(ItemIds.Cup, 3));
        await Seconds(1);

        int Carried(ushort id) => s.Client.Inventory.CountOf(id);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        (ItemStack Fruit, ItemStack Bucket, double Progress) Press() => server.PressForTest(press)!.Value;
        async Task Click(int slot, Func<bool> done, string what, double wait = 3)
        {
            s.Client.SelectSlot(slot);
            await Seconds(0.3);
            await RightClickOnce(sneak: false);
            await Until(done, wait, what);
        }

        // ---------------- Setzen und Pflücken ----------------
        Look(vine, 0);
        await Click(0, () => At(vine) == BlockIds.GrapeVine, "Rebe gepflanzt");
        Look(press, 0);
        await Click(1, () => Facings.Base(At(press)) == BlockIds.FruitPress, "Presse gesetzt");
        server.SetBlocks((vine, BlockIds.GrapeVineRipe));
        await Until(() => At(vine) == BlockIds.GrapeVineRipe, 3, "Trauben hängen");
        Look(vine, 0.6);
        await Seconds(1);
        Shot("116_rebe_trauben");
        Note("Blickziel: " + s.Hud.LookAtText);
        await Click(8, () => At(vine) == BlockIds.GrapeVine && Carried(ItemIds.Grapes) > 32, "gepflückt");
        Note($"Trauben: {Carried(ItemIds.Grapes)}");
        await Seconds(0.6);
        Shot("117_rebe_geerntet");

        // ---------------- Pressen ----------------
        Look(press, 0.6);
        await Click(2, () => Press().Fruit is { Id: ItemIds.Grapes, Count: >= 32 }, "Trauben im Korb");
        await Seconds(0.6);
        Shot("118_presse_trauben");
        await Click(3, () => Press().Bucket.Id == ItemIds.Bucket, "Eimer darunter");
        await Seconds(0.6);
        Shot("119_presse_eimer");
        Note("Blickziel: " + s.Hud.LookAtText);
        s.Client.SelectSlot(8);
        await Seconds(0.5);
        RightButton(true);
        await Until(() => Press().Progress > 0.72, 8, "die Spindel dreht sich");
        Shot("120_presse_dreht");
        await Until(() => Press().Bucket.Id == ItemIds.BucketGrapeJuice, 8, "Saft im Eimer");
        await Seconds(0.8);
        RightButton(false);
        await Seconds(0.6);
        if (Press().Bucket.Id != ItemIds.BucketGrapeJuice) Fail("Nach dem Pressen nimmt die gehaltene Taste den Eimer heraus");
        Note($"Gepresst: {Barrels.LitersIn(Press().Bucket)} l");
        Shot("121_presse_saft");

        // von nah und schräg
        Look(press, 0.45, new Vec3d(press.X + 2.0, feet.Y, press.Z + 1.7));
        await Seconds(1);
        Shot("122_presse_nah");
        Look(press, 0.6);
        await Seconds(0.4);

        await Click(4, () => Carried(ItemIds.CupGrapeJuice) == 1, "Becher aus dem Eimer gefüllt");
        await Click(8, () => Carried(ItemIds.BucketGrapeJuice) == 1, "Eimer genommen");

        // ---------------- Fass und Trinken ----------------
        server.SetBlocks((barrel, BlockIds.Barrel));
        await Until(() => At(barrel) == BlockIds.Barrel, 3, "Fass steht");
        var bucket = s.Client.Inventory.Snapshot().First(x => x.Id == ItemIds.BucketGrapeJuice);
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, bucket);
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Cup, 2));
        await Seconds(0.5);
        Look(barrel, 0.6);
        await Click(0, () => server.BarrelForTest(barrel)!.Value.Liquid.Id == ItemIds.GrapeJuiceLiquid, "ins Fass gegossen");
        await Click(1, () => Carried(ItemIds.CupGrapeJuice) == 1, "Becher vom Fass");

        s.Client.SendChat("/satt 100");
        await Until(() => s.Client.Stats is { Satiety: < 200 }, 3, "hungrig");
        s.Player.Body.Pitch = 0.5; // in die Luft: nur trinken
        int slot = Enumerable.Range(0, 9).First(i => s.Client.Inventory[i].Id == ItemIds.CupGrapeJuice);
        s.Client.SelectSlot(slot);
        await Seconds(0.4);
        RightButton(true);
        await Until(() => Carried(ItemIds.CupGrapeJuice) == 0, 6, "getrunken");
        RightButton(false);
        Note($"Sättigung nach dem Becher: {s.Client.Stats?.Satiety:0}");
        if (Carried(ItemIds.Cup) != 2) Fail($"Der Becher bleibt nicht: {Carried(ItemIds.Cup)}");

        // ---------------- Wein und Rausch ----------------
        server.PassDaysForTest(7.1);
        await Until(() => server.BarrelForTest(barrel)!.Value.Liquid.Id == ItemIds.GrapeWineLiquid, 3, "Wein im Fass");
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Cup, 1));
        await Seconds(0.5);
        Look(barrel, 0.6);
        await Click(0, () => Carried(ItemIds.CupGrapeWine) == 1, "Becher Wein vom Fass");
        await Seconds(0.6);
        Shot("124_fass_wein");
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.CupGrapeWine, 4));
        s.Client.SendChat("/satt 1500"); // auch satt kann man Wein trinken
        await Until(() => s.Client.Stats is { Satiety: > 1400 }, 3, "satt");
        s.Player.Body.Position = stand;
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0;
        s.Client.SelectSlot(0);
        await Seconds(0.4);
        RightButton(true);
        await Until(() => Carried(ItemIds.CupGrapeWine) == 0, 12, "vier Becher getrunken");
        RightButton(false);
        await Seconds(3);
        float drunk = s.Client.Stats?.Drunk ?? 0;
        Note($"Rausch nach vier Bechern: {drunk:0.00} {Selfcraft.Core.Client.InfoBoard.DrunkWord(drunk)}");
        if (drunk < 0.8f) Fail($"Vier Becher Wein steigen nicht zu Kopf: {drunk:0.00}");
        Shot("125_rausch_1");
        await Seconds(2.4);
        Shot("126_rausch_2");

        // ---------------- Bier ----------------
        var oven = feet.Offset(-2, 0, 4);
        var vat = feet.Offset(-2, 0, -4);
        server.SetBlocks((oven, Facings.Make(BlockIds.ClayOven, 3)), (vat, BlockIds.Barrel)); // Ofenöffnung zum Spieler
        await Until(() => At(vat) == BlockIds.Barrel && Facings.Base(At(oven)) == BlockIds.ClayOven, 3, "Ofen und Fass");
        (ItemStack Input, ItemStack Output, ItemStack Liquid) Vat() => server.BarrelForTest(vat)!.Value;
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, Barrels.Bucket(ItemIds.WaterLiquid, 10));
        await Seconds(0.5);
        Look(vat, 0.6);
        await Click(0, () => Vat().Liquid.Count == 10, "Wasser ins Fass");
        server.PutInContainerForTest(vat, Barrels.InputSlot, new ItemStack(ItemIds.Wheat, 8));
        await Seconds(0.5); // das Fass muss den Beginn gesehen haben
        server.PassDaysForTest(Barrels.SproutHours / 24 + 0.01);
        await Until(() => Vat().Output.Id == ItemIds.SoakedGrain, 3, "Keimkorn im Fass");

        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.SoakedGrain, 40));
        await Seconds(0.5);
        Look(oven, 0.4, new Vec3d(oven.X + 2.4, feet.Y, oven.Z + 0.5));
        s.Client.SelectSlot(0);
        await Seconds(0.4);
        await RightClickOnce(sneak: true);
        await RightClickOnce(sneak: true);
        ItemStack Spot(int i) => server.ContainerSlotsForTest(oven)[Baking.FirstSlot + i];
        await Until(() => Spot(0).Id == ItemIds.SoakedGrain && Spot(1).Id == ItemIds.SoakedGrain, 3, "Umschalt + Rechtsklick schiebt Keimkorn ein");
        await Seconds(0.8);
        Shot("127_ofen_keimkorn");
        server.HeatOvenForTest(oven);
        await Until(() => Spot(0).Id == ItemIds.Malt && Spot(1).Id == ItemIds.Malt, 70, "zu Malz gedarrt");
        await Seconds(1);
        Shot("128_ofen_malz");

        server.PutInContainerForTest(vat, Barrels.InputSlot, new ItemStack(ItemIds.Malt, 8));
        await Seconds(0.5);
        server.PassDaysForTest(Barrels.MashHours / 24 + 0.01);
        await Until(() => Vat().Liquid.Id == ItemIds.WortLiquid, 3, "Würze");
        await Seconds(0.5); // erst muss das Fass zu gären beginnen, sonst zählt es die Tage nicht mit
        server.PassDaysForTest(14.1);
        await Until(() => Vat().Liquid.Id == ItemIds.BeerLiquid, 3, "Bier");
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Cup, 1));
        await Seconds(0.5);
        s.Player.Body.Position = stand;
        Look(vat, 0.6);
        await Click(0, () => Carried(ItemIds.CupBeer) == 1, "Becher Bier vom Fass");
        await Seconds(0.6);
        Shot("129_fass_bier");

        // ---------------- Destille und Wodka ----------------
        server.SetBlocks((press, BlockIds.Air), (vine, BlockIds.Air), (barrel, BlockIds.Air), (oven, BlockIds.Air), (vat, BlockIds.Air));
        var fire = press;
        var still = fire.Offset(0, 1, 0);
        server.LightCampfireForTest(fire);
        await Until(() => At(fire) == BlockIds.CampfireLit, 3, "Feuerstelle brennt");
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.Still, 1));
        server.SetSlotForTest("Probe", 1, Barrels.Bucket(ItemIds.WaterLiquid, 10));
        for (int i = 2; i <= 4; i++) server.SetSlotForTest("Probe", i, Barrels.Bucket(ItemIds.BeerLiquid, 10));
        server.SetSlotForTest("Probe", 5, new ItemStack(ItemIds.Cup, 1));
        await Seconds(0.5);
        (ItemStack Kettle, ItemStack Cool, ItemStack Spirit) Parts() => server.StillForTest(still)!.Value;
        Look(fire, 0.25); // seitlich auf die Feuerstelle: die Destille kommt trotzdem obendrauf
        s.Client.SelectSlot(0);
        await Seconds(0.6);
        Shot("134_destille_hand");
        await Click(0, () => Facings.Base(At(still)) == BlockIds.Still, "Destille auf der Feuerstelle");
        Look(still, 0.3);
        await Click(1, () => Parts().Cool.Count == 10, "Wasser ins Kühlfass");
        for (int i = 2; i <= 4; i++) await Click(i, () => Carried(ItemIds.BucketBeer) == 4 - i, "Bier in den Kessel");
        await Until(() => Parts().Kettle.Count >= 29 && Facings.Base(At(still)) == BlockIds.StillBoiling, 3, "Kessel voll, sie brennt");
        await Seconds(2.5);
        Shot("130_destille_brennt");
        Note("Blickziel: " + s.Hud.LookAtText);
        Look(still, -0.3, new Vec3d(still.X + 2.3, feet.Y, still.Z + 2.1));
        await Seconds(1.5);
        Shot("131_destille_nah");
        server.AdvanceStillForTest(still, 600);
        await Until(() => Parts() is { Spirit.Count: 3, Kettle.IsEmpty: true }, 8, "drei Liter Wodka");
        await Seconds(1.5);
        Shot("132_destille_fertig");
        s.Player.Body.Position = stand;
        Look(still, 0.3);
        await Click(5, () => Carried(ItemIds.CupVodka) == 1, "Becher Wodka");
        await Seconds(0.6);
        Shot("133_destille_becher");
        float before = s.Client.Stats?.Drunk ?? 0;
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0;
        int cup = Enumerable.Range(0, 9).First(i => s.Client.Inventory[i].Id == ItemIds.CupVodka);
        s.Client.SelectSlot(cup);
        await Seconds(0.4);
        RightButton(true);
        await Until(() => Carried(ItemIds.CupVodka) == 0, 6, "Wodka getrunken");
        RightButton(false);
        await Seconds(0.5);
        Note($"Rausch vor und nach dem Wodka: {before:0.00} → {s.Client.Stats?.Drunk:0.00}");

        // alle Symbole nebeneinander
        server.ClearInventoryForTest("Probe");
        ushort[] icons =
        [
            BlockIds.GrapeVine, BlockIds.FruitPress, ItemIds.Grapes, ItemIds.RawCup, ItemIds.Cup, ItemIds.CupGrapeJuice, ItemIds.CupBerryJuice,
            ItemIds.CupPineappleJuice, ItemIds.BucketGrapeJuice, ItemIds.BucketBerryJuice, ItemIds.BucketPineappleJuice, ItemIds.CupGrapeWine,
            ItemIds.CupBerryWine, ItemIds.CupPineappleWine, ItemIds.BucketGrapeWine, ItemIds.BucketBerryWine, ItemIds.BucketPineappleWine,
            ItemIds.SoakedGrain, ItemIds.Malt, ItemIds.CupBeer, ItemIds.BucketWort, ItemIds.BucketBeer, BlockIds.Still, ItemIds.CupVodka,
            ItemIds.BucketVodka,
        ];
        for (int i = 0; i < icons.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(icons[i], 1, ItemRegistry.MaxStack(icons[i]) == 1 && i >= 8 ? 7 : 0));
        await Seconds(0.5);
        s.SetInventoryOpen(true);
        await Seconds(1);
        Shot("123_getraenke_inventar");
        s.SetInventoryOpen(false);
        server.SetBlocks((still, BlockIds.Air), (fire, BlockIds.Air));

        // ---------------- Bienen, Honig, Met ----------------
        var skep = feet.Offset(-3, 0, 2);
        var trunk = feet.Offset(-4, 0, 3);
        var hive = feet.Offset(-4, 2, 2);
        var garden = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int y = 0; y <= 3; y++) garden.Add((trunk.Offset(0, y, 0), BlockIds.Log));
        garden.Add((hive, (ushort)(BlockIds.WildHive + 2)));
        (int, int)[] spots = [(-5, -1), (-5, 0), (-5, 1), (-4, -1), (-4, 0), (-4, 1), (-5, -3), (-4, -3), (-1, 4), (0, 4), (-2, 4), (-5, -2)];
        for (int i = 0; i < spots.Length; i++)
            garden.Add((feet.Offset(spots[i].Item1, 0, spots[i].Item2), (ushort)(BlockIds.Flower0 + i % BlockIds.FlowerKinds)));
        server.SetBlocks([.. garden]);
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.Skep, 1));
        await Seconds(0.8);
        s.Player.Body.Position = stand;
        Look(skep, 0);
        await Click(0, () => Facings.Base(At(skep)) == BlockIds.Skep, "Bienenkorb aufgestellt");
        Look(skep, 0.3);
        await Click(8, () => true, "Korb angeschaut");
        Note("Korb: " + server.SkepForTest(skep)!.Value.Text);
        server.PassDaysForTest(10.1);
        server.SkepForTest(skep);
        await Until(() => Facings.Base(At(skep)) == BlockIds.SkepBees, 5, "das Volk zieht ein");
        Look(skep, 1.0);
        await Seconds(2);
        Shot("135_bienenkorb_volk");
        Look(skep, 0.5, new Vec3d(skep.X + 2.2, feet.Y, skep.Z + 0.6));
        await Seconds(1.5);
        Shot("141_bienen_nah");
        Look(hive, 0.5, new Vec3d(hive.X + 2.6, feet.Y, hive.Z - 1.4));
        await Seconds(1.5);
        Shot("136_wilder_stock");
        server.PassDaysForTest(7.1);
        server.SkepForTest(skep);
        await Until(() => Facings.Base(At(skep)) == BlockIds.SkepFull, 5, "der Korb ist voll");
        Look(skep, 0.3, new Vec3d(skep.X + 2.4, feet.Y, skep.Z + 0.5));
        await Seconds(1.5);
        Shot("137_bienenkorb_voll");
        Note("Blickziel: " + s.Hud.LookAtText);

        // ernten: die linke Taste halten, dann die Waben einsammeln
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(8);
        s.Player.Body.Position = stand;
        Look(skep, 0.3);
        await Seconds(0.5);
        LeftButton(true);
        await Until(() => At(skep) == BlockIds.Air, 8, "Korb abgebaut");
        LeftButton(false);
        s.Player.Body.Position = new Vec3d(skep.X + 0.5, feet.Y, skep.Z + 0.5);
        await Until(() => Carried(ItemIds.Honeycomb) >= 3, 6, "Waben eingesammelt");

        // Waben pressen, Honig ins Fass, Met
        server.SetBlocks((press, BlockIds.FruitPress), (barrel, BlockIds.Barrel));
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Honeycomb, 9));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Bucket, 1));
        server.SetSlotForTest("Probe", 2, new ItemStack(ItemIds.Cup, 1));
        await Seconds(0.8);
        s.Player.Body.Position = stand;
        Look(press, 0.6);
        await Click(0, () => Press().Fruit is { Id: ItemIds.Honeycomb, Count: 9 }, "Waben im Korb");
        await Click(1, () => Press().Bucket.Id == ItemIds.Bucket, "Eimer darunter");
        s.Client.SelectSlot(8);
        await Seconds(0.5);
        RightButton(true);
        await Until(() => Press().Bucket.Id == ItemIds.BucketHoney, 8, "Honig im Eimer");
        await Seconds(0.8);
        RightButton(false);
        await Seconds(0.6);
        Note($"Honig: {Press().Bucket.Data} l, Wachs dabei: {Carried(ItemIds.Beeswax)}");
        Shot("138_presse_honig");
        await Click(8, () => Carried(ItemIds.BucketHoney) == 1, "Honigeimer genommen");
        int honey = Enumerable.Range(0, 9).First(i => s.Client.Inventory[i].Id == ItemIds.BucketHoney);
        Look(barrel, 0.6);
        await Click(honey, () => server.BarrelForTest(barrel)!.Value.Liquid.Id == ItemIds.HoneyLiquid, "Honig ins Fass");
        await Seconds(0.5);
        server.PassDaysForTest(14.1);
        await Until(() => server.BarrelForTest(barrel)!.Value.Liquid.Id == ItemIds.MeadLiquid, 3, "Met");
        int empty = Enumerable.Range(0, 9).First(i => s.Client.Inventory[i].Id == ItemIds.Cup);
        await Click(empty, () => Carried(ItemIds.CupMead) == 1, "Becher Met vom Fass");
        await Seconds(0.6);
        Shot("139_fass_met");
        s.Client.SendChat("/satt 100");
        float sober = s.Client.Stats?.Drunk ?? 0;
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0;
        int meadCup = Enumerable.Range(0, 9).First(i => s.Client.Inventory[i].Id == ItemIds.CupMead);
        s.Client.SelectSlot(meadCup);
        await Seconds(0.6);
        RightButton(true);
        await Until(() => Carried(ItemIds.CupMead) == 0, 6, "Met getrunken");
        RightButton(false);
        await Seconds(0.5);
        Note($"Rausch vor und nach dem Met: {sober:0.00} → {s.Client.Stats?.Drunk:0.00}");

        server.ClearInventoryForTest("Probe");
        ushort[] beeIcons =
        [
            BlockIds.Skep, BlockIds.SkepBees, ItemIds.Honeycomb, ItemIds.Beeswax, ItemIds.BucketHoney, ItemIds.BucketMead, ItemIds.CupMead,
        ];
        for (int i = 0; i < beeIcons.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(beeIcons[i], 1, i is 4 or 5 ? 7 : 0));
        await Seconds(0.5);
        s.SetInventoryOpen(true);
        await Seconds(1);
        Shot("140_bienen_inventar");
        s.SetInventoryOpen(false);
        server.SetBlocks((press, BlockIds.Air), (barrel, BlockIds.Air), (hive, BlockIds.Air), (trunk, BlockIds.Air), (trunk.Offset(0, 1, 0), BlockIds.Air),
            (trunk.Offset(0, 2, 0), BlockIds.Air), (trunk.Offset(0, 3, 0), BlockIds.Air));
    }

    private static void LeftButton(bool pressed) =>
        Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Left, Pressed = pressed });
}
