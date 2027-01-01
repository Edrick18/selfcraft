using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Gruppe „Ausführungen“ (Content/Variants): <c>VariantThings</c> zeigt Symbole, alles am Boden und in der Hand, <c>VariantBernd</c> dasselbe bei einem anderen und die Taschen
/// am Leib, <c>VariantRooms</c> die Blöcke aus der Nähe und in Bewegung, <c>VariantWork</c> kochen, gießen, pumpen, heizen, angeln, <c>VariantTexts</c> die Artikel.
/// </summary>
public partial class Probe
{
    private static ushort[] VariantList => [.. VariantItems.Defs().Select(d => d.Id), .. VariantIds.Blocks];

    private static ItemStack VariantStack(ushort id) => WaterCans.IsFull(id) ? new ItemStack(id, 1, WaterCans.Capacity(id)) : new ItemStack(id, 1);

    private static ItemStack VariantMeal(int pot) => Cookware.In(new ItemStack(Cooking.PotMeal(pot == 2 ? MealKind.Porridge : MealKind.MeatStew), 1, 6), Cookware.All[pot].Mark);

    private async Task VariantThings(GameSession s)
    {
        var server = s.Server!;
        var feet = await WardrobeStage(s);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Position = stand;
        var things = VariantList.Select(VariantStack).Concat(Enumerable.Range(0, 3).Select(VariantMeal)).ToArray();
        server.ClearInventoryForTest("Probe");
        WearPacks(s);
        await Until(() => Room(s).Length >= things.Length, 5, "Platz im Gepäck");
        var room = Room(s);
        for (int i = 0; i < things.Length; i++) server.SetSlotForTest("Probe", room[i], things[i]);
        await Until(() => s.Client.Inventory.CountOf(things[^1].Id) >= 1, 5, "im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(1.5);
        Shot("ausf_symbole");
        s.SetInventoryOpen(false);
        await Seconds(0.2);
        server.ClearInventoryForTest("Probe");

        LookFrom(s, stand, new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 2));
        s.Hud.Visible = false;
        for (int page = 0; page * 12 < things.Length; page++)
        {
            foreach (var (stack, i) in things.Skip(page * 12).Take(12).Select((x, i) => (x, i)))
                server.DropItemForTest(new Vec3d(feet.X + 0.5 + (i % 6 - 2.5) * 0.6, feet.Y + 0.3, feet.Z - 2.2 - i / 6 * 0.9), stack);
            await Seconds(1);
            await FurnishShot(s, new Vec3d(feet.X + 0.5, feet.Y + 1.5, feet.Z - 0.6), new Vec3d(feet.X + 0.5, feet.Y + 0.15, feet.Z - 2.7), $"ausf_boden_{page}", 52, 0.4);
            server.ClearItemsForTest();
        }
        s.Hud.Visible = true;
        LookFrom(s, stand, new Vec3d(feet.X + 0.5, feet.Y + 1.3, feet.Z - 3));
        foreach (var (stack, i) in things.Select((x, i) => (x, i)))
        {
            await HandTo(s, 0, stack);
            Shot($"ausf_hand_{i:00}_{ItemRegistry.Get(stack.Id).Key}");
        }
        server.ClearInventoryForTest("Probe");
    }

    private async Task VariantBernd(GameSession s)
    {
        var server = s.Server!;
        var feet = await WardrobeStage(s);
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        using var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
            Vec3d spot = At(feet, 0, 0, -3), from = bernd.StartPosition;
            int steps = 10 + (int)(spot - from).Length;
            for (int k = 1; k <= steps; k++)
            {
                bernd.SendMove(from + (spot - from) * (k / (double)steps), MathF.PI * 0.75f, 0);
                await Seconds(0.05);
            }
            foreach (ushort bag in VariantItems.Defs().Select(d => d.Id).Where(VariantIds.IsBag)) // am Leib, von beiden Seiten
            {
                server.WearBagForTest("Bernd", 0, bag);
                await Until(() => s.Others.BagsShown(bernd.PlayerId) is [var on, ..] && on == bag, 5, "Bernd trägt " + ItemRegistry.Get(bag).Name);
                await Seconds(0.3);
                foreach (int side in (int[])[1, -1])
                    await Closeup(s, () => (s.Renderer.ToLocal(At(feet, side * 1.5, 1.6, -3 + side * 1.9)), s.Renderer.ToLocal(At(feet, 0, 0.95, -3))), $"ausf_leib_{ItemRegistry.Get(bag).Key}_{(side > 0 ? "a" : "b")}", 48, 0.2);
            }
            server.WearBagForTest("Bernd", 0, 0);
            bernd.SelectSlot(0);
            foreach (ushort id in VariantList.Where(i => !WaterCans.IsFull(i)))
            {
                server.SetSlotForTest("Bernd", 0, VariantStack(id));
                await Until(() => s.Others.HeldShown(bernd.PlayerId).Main == id, 4, "Bernd hält " + ItemRegistry.Get(id).Name);
                await Seconds(0.3);
                await Closeup(s, () => (s.Renderer.ToLocal(At(feet, 0.9, 1.5, -1.5)), s.Renderer.ToLocal(At(feet, 0, 1.0, -3))), $"ausf_bernd_{ItemRegistry.Get(id).Key}", 48, 0.2);
            }
        }
        finally { GetTree().ProcessFrame -= PollBernd; }
        bernd.Dispose();
        await Until(() => s.Others.Count == 0, 5, "Bernd ist wieder weg");
    }

    private async Task VariantRooms(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 10, 4);
        BlockPos Pos(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        async Task Near(int x, string name, double high = 0.5, double back = 1.9, int z = 0)
        {
            await FurnishShot(s, Eye(x + 1.5, high + 0.9, z + back), Eye(x + 0.5, high, z + 0.5), $"ausf_{name}_a", 46, 0.4);
            await FurnishShot(s, Eye(x - 0.3, high + 0.35, z + back - 0.1), Eye(x + 0.5, high, z + 0.5), $"ausf_{name}_b", 46, 0.3);
        }

        // Lager und Wärme; kühl, damit der Heizlüfter läuft
        server.AirTemperatureForTest = 8;
        ushort lit = Stoves.Lit(VariantIds.Brazier);
        ushort[] first = [VariantIds.Amphora, VariantIds.BoundChest, VariantIds.DrawerCabinet, VariantIds.Locker, VariantIds.Brazier, lit, VariantIds.FanHeater, Modern.With(VariantIds.FanHeater, true)];
        await ClutterSet(s, [.. first.Select((id, i) => (Pos(-8 + i * 2), id)), (Pos(8, 1), VariantIds.Thermometer), (Pos(8), BlockIds.Chest), (Pos(7), BlockIds.Battery)], "erste Reihe");
        server.SetBatteryForTest(Pos(7), 0.9);
        await Until(() => Modern.IsOn(s.Client.World.GetBlock(Pos(6))), 40, "der Heizlüfter springt an");
        await FurnishShot(s, Eye(0.5, 2.6, 8.5), Eye(0.5, 0.5, 0.5), "ausf_reihe_1", 74, 1.2);
        string[] names = ["amphore", "truhe", "schubladen", "spind", "becken", "becken_an", "heizluefter", "heizluefter_an"];
        for (int i = 0; i < names.Length; i++) await Near(-8 + i * 2, names[i]);
        await Near(8, "thermometer", 1.5, 1.4);
        server.AirTemperatureForTest = null;
        await ClutterSet(s, [.. from x in Enumerable.Range(-8, 17) from up in new[] { 0, 1 } select (Pos(x, up), BlockIds.Air)], "abräumen");

        // Möbel, Pumpe, Wetterfahne; Sitze schauen zum Betrachter
        ushort[] second = [(ushort)(VariantIds.FoldingStool + 2), (ushort)(VariantIds.RockingChair + 2), (ushort)(VariantIds.BarStool + 2), (ushort)(VariantIds.BeanBag + 2), VariantIds.TripodTable, VariantIds.GlassTable,
            VariantIds.HandPump, VariantIds.WeatherVane];
        await ClutterSet(s, [.. second.Select((id, i) => (Pos(-8 + i * 2), id))], "zweite Reihe");
        await FurnishShot(s, Eye(0.5, 2.6, 8.5), Eye(0.5, 0.5, 0.5), "ausf_reihe_2", 74, 1.2);
        names = ["scherenstuhl", "schaukelstuhl", "barhocker", "sitzsack", "dreifuss", "glastisch", "pumpe", "fahne"];
        for (int i = 0; i < names.Length; i++) await Near(-8 + i * 2, names[i]);
        if (s.Variants.Count < 3) Fail($"nur {s.Variants.Count} bewegte Stücke");
        Note($"Wetterfahne {s.Variants.PoseAt(Pos(6)):0} Grad, Wind {Mathf.RadToDeg((float)s.Client.Wind.Yaw):0} Grad");

        // im Schaukelstuhl sitzen, aufstehen: Er schwingt nach
        await RuinsStand(s, Eye(-5.5, 0.01, 2.5));
        s.Client.UseBlock(Pos(-6));
        await Until(() => s.Client.OwnSeat is not null, 5, "sitzt im Schaukelstuhl");
        await Seconds(2);
        LookFrom(s, s.Player.WorldPosition, Eye(-5.5, 0.9, 5));
        await Seconds(0.3);
        Shot("ausf_schaukel_ich");
        await FurnishShot(s, Eye(-3.6, 1.6, 2.6), Eye(-5.5, 0.8, 0.5), "ausf_schaukel_sitzt", 56, 0.3);
        double low = 99, high = -99;
        for (int i = 0; i < 40; i++)
        {
            double pose = s.Variants.PoseAt(Pos(-6)) ?? 0;
            (low, high) = (Math.Min(low, pose), Math.Max(high, pose));
            await Seconds(0.08);
        }
        if (high - low < 1) Fail($"der Schaukelstuhl wippt nicht: {low:0.0} bis {high:0.0}");
        s.Client.StandUp(2);
        await Until(() => s.Client.OwnSeat is null, 5, "steht wieder");
        await Seconds(0.5);
        Note($"Schaukelstuhl beim Sitzen {low:0.0} bis {high:0.0} Grad, nach dem Aufstehen {s.Variants.PoseAt(Pos(-6)):0.0}");
        await FurnishShot(s, Eye(-4, 0.9, 1.2), Eye(-5.5, 0.5, 0.5), "ausf_schaukel_schwingt", 50, 0.1);

        // die vier Taschen stehen am Boden
        await ClutterSet(s, [.. from x in Enumerable.Range(-8, 17) select (Pos(x), BlockIds.Air)], "abräumen");
        await ClutterSet(s, [.. Bags.More.Select((b, i) => (Pos(-3 + i * 2), b.Block))], "Taschen");
        await FurnishShot(s, Eye(0.5, 1.5, 4), Eye(0.5, 0.3, 0.5), "ausf_taschen", 60, 1);
        for (int i = 0; i < 4; i++) await Near(-3 + i * 2, Bags.More[i].Key, 0.35, 1.5);
        s.Hud.Visible = true;
    }

    private async Task VariantWork(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 48, 8, 4);
        BlockPos Pos(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        await ClutterSet(s, [.. from x in Enumerable.Range(-8, 17) from z in Enumerable.Range(0, 8) from d in Enumerable.Range(2, 2) select (Pos(x, -d, z), BlockIds.Dirt),
            .. from x in Enumerable.Range(-8, 17) from z in Enumerable.Range(0, 8) select (Pos(x, -1, z), x >= 3 && x <= 5 && z >= 2 && z <= 4 ? BlockIds.Farmland : BlockIds.Grass)], "Erde");

        // drei Töpfe über dem Feuer
        ushort brazier = VariantIds.Brazier;
        BlockPos[] fires = [Pos(-6), Pos(-4), Pos(-2)];
        await ClutterSet(s, [.. fires.Select(f => (f, brazier))], "Kohlebecken");
        for (int i = 0; i < 3; i++)
        {
            server.PutInContainerForTest(fires[i], Stoves.FuelSlot, new ItemStack(ItemIds.Charcoal, 16));
            server.PutInContainerForTest(fires[i], Stoves.PotInputA, new ItemStack(Cookware.All[i].Id, 1));
            for (int k = 0; k < 4; k++) server.PutInContainerForTest(fires[i], Stoves.ContentFirstA + k, new ItemStack(k < 2 ? ItemIds.RawMeat : ItemIds.Carrot, 4));
        }
        await RuinsStand(s, Eye(-3.5, 0.01, 3));
        foreach (var f in fires) server.IgniteForTest(f);
        await Until(() => fires.All(f => Stoves.IsLit(s.Client.World.GetBlock(f))), 4, "brennt");
        await Seconds(1.5);
        await FurnishShot(s, Eye(-3.5, 1.7, 3.2), Eye(-3.5, 0.6, 0.5), "ausf_toepfe", 56, 0.6);
        for (int i = 0; i < 3; i++) await FurnishShot(s, Eye(-6 + i * 2 + 1.1, 1.5, 1.7), Eye(-6 + i * 2 + 0.5, 0.75, 0.5), $"ausf_topf_{i}", 46, 0.3);
        s.Hud.Visible = true;
        s.Client.UseBlock(fires[1]);
        await Until(() => s.Client.Container is not null, 4, "das Fenster");
        await Seconds(0.6);
        Shot("ausf_becken_fenster");
        s.SetInventoryOpen(false);
        await Seconds(0.3);

        // Pumpe, Kannen und Drucksprüher
        await ClutterSet(s, [(Pos(0), VariantIds.HandPump)], "Pumpe");
        await RuinsStand(s, Eye(0.5, 0.01, 2.6));
        LookFrom(s, Eye(0.5, 0.01, 2.6), Eye(0.5, 0.8, 0.5));
        await HandTo(s, 0, new ItemStack(ItemIds.Bucket, 1));
        for (int i = 0; i < 30 && s.Client.Inventory[0].Id == ItemIds.Bucket; i++) { s.Client.UseBlock(Pos(0)); await Seconds(0.25); }
        await Until(() => s.Client.Inventory[0].Id == ItemIds.BucketWater, 4, "der Eimer ist voll");
        await Seconds(0.8); // kein Zug mehr unterwegs, sonst füllt er den nächsten Eimer, bevor man ihn leer sieht
        double most = 0;
        await HandTo(s, 0, new ItemStack(ItemIds.Bucket, 1));
        s.Client.UseBlock(Pos(0));
        for (int i = 0; i < 25; i++)
        {
            most = Math.Max(most, Math.Abs(s.Variants.PoseAt(Pos(0)) ?? 0));
            if (i == 12) Shot("ausf_pumpe_zieht");
            await Seconds(0.06);
        }
        if (most < 8) Fail($"der Schwengel bewegt sich kaum: {most:0.0} Grad");
        Note($"Schwengel bis {most:0} Grad");
        await HandTo(s, 0, new ItemStack(ItemIds.Bucket, 1));
        s.Client.UseBlock(Pos(0));
        await Seconds(0.45);
        await FurnishShot(s, Eye(2.1, 1.1, 1.9), Eye(0.5, 0.6, 0.5), "ausf_pumpe_strahl", 50, 0.15);
        s.Hud.Visible = true;
        await RuinsStand(s, Eye(4.5, 0.01, 6.4));
        LookFrom(s, Eye(4.5, 0.01, 6.4), Eye(4.5, -0.1, 3.5));
        foreach (ushort can in new[] { VariantIds.CopperCanFull, VariantIds.TinCanFull, VariantIds.SprayerFull })
        {
            await HandTo(s, 0, VariantStack(can));
            RightMouse(true);
            await Seconds(1.2);
            Shot($"ausf_giessen_{ItemRegistry.Get(can).Key}");
            RightMouse(false);
            await Seconds(0.3);
        }
        server.ClearInventoryForTest("Probe");
    }

    /// <summary>Die vier Ruten beim Angeln: auswerfen, warten, drillen, dazu dasselbe von der Seite.</summary>
    private async Task VariantRods(GameSession s)
    {
        var server = s.Server!;
        var feet = await AnglingPond(s);
        foreach (var rod in Angling.More)
        {
            string key = ItemRegistry.Get(rod.Item).Key;
            LookFrom(s, Spot(feet, 0, 0, -0.2), Spot(feet, 0.4, -0.9, -9));
            server.SetOffHandForTest("Probe", new ItemStack(ItemIds.Worm, 3));
            await HandTo(s, 0, new ItemStack(rod.Item, 1));
            RightMouse(true);
            await Seconds(0.8 * Math.Min(1, 18 / rod.Line)); // der Teich ist klein: Was weiter wirft, holt kürzer aus
            RightMouse(false);
            await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Waiting, 8, rod.Name + ": der Köder liegt");
            await Seconds(1.2);
            Shot($"ausf_angeln_{key}_wartet");
            await Hook(s, "Probe", FishKind.Perch, 1);
            RightMouse(true);
            await Until(() => LineOf(s, "Probe").Phase is FishingPhase.Fight or FishingPhase.None, 3, rod.Name + ": Anschlag");
            await Seconds(0.5);
            Shot($"ausf_angeln_{key}_drill");
            await Until(() => LineOf(s, "Probe").Phase == FishingPhase.None, 25, rod.Name + ": der Barsch ist da");
            RightMouse(false);
            await Seconds(0.4);
            if (!Enumerable.Range(0, Inventory.HotbarSize).Any(i => s.Client.Inventory[i] is { IsEmpty: false } got && got.Id != rod.Item)) Note($"{rod.Name}: kein Fisch in der Schnellleiste");
            server.ClearInventoryForTest("Probe");
            await Seconds(0.3);
        }
    }

    private async Task VariantTexts(GameSession s)
    {
        s.SetInventoryOpen(false);
        var book = s.LexiconScreen;
        foreach (string page in new[] { "guide:kochtopf", "guide:lager", "guide:giesskanne", "guide:moebel", "guide:raumwaerme", "guide:gartenwasser", "guide:angeln", "guide:taschen" })
        {
            if (Core.Help.Lexicon.Find(page) is null) { Fail(page + " fehlt"); continue; }
            book.Open(page);
            await Until(() => book.IsOpen && book.PageId == page, 3, page);
            await InAllSizes("ausf_" + page[6..], () => null);
            if (book.Overflow() is { } problem) Fail($"{page}: {problem}");
            for (int i = 1; i <= 7 && book.ScrollForProbe(600); i++)
            {
                await Seconds(0.25);
                Shot($"ausf_{page[6..]}_seite{i}");
            }
        }
        book.Close();
        await Seconds(0.3);
    }
}
