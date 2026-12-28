using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Probelauf des Pakets „Reiten und Fallen“: die Fallen (Schritt „Fallen“), Zähmen und Reiten (Schritt „Reiten“), Medaillon, Sozius-Sitz, Laterne und
/// Knochenflöte (Schritt „Reiterzeug“) und die Obstbrände (Schritt „Brand“).
/// </summary>
public partial class Probe
{
    partial void RidingSteps(List<(string Step, Func<GameSession, Task> Run)> steps)
    {
        steps.Add(("Fallen", TrapsLook));
        steps.Add(("Reiten", RidingLook));
        steps.Add(("Reiterzeug", RidingExtrasLook));
        steps.Add(("Brand", BrandyLook));
    }

    private static void LookAt(GameSession s, Vec3d at)
    {
        var d = at - s.Player.Body.Eye;
        s.Player.Body.Yaw = Math.Atan2(-d.X, -d.Z);
        s.Player.Body.Pitch = Math.Asin(d.Y / d.Length);
    }

    /// <summary>Ebene Wiese von −X bis +X und von −Z bis +Z um die Füße, darüber Luft, keine Tiere.</summary>
    private async Task<BlockPos> Paddock(GameSession s, int x, int before, int behind)
    {
        var server = s.Server!;
        s.Client.SendChat("/zeit 11");
        s.Client.SendChat("/wetter klar");
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        var feet = s.Player.WorldPosition.ToBlockPos();
        var stage = new List<(BlockPos, ushort)>();
        for (int dx = -x; dx <= x; dx++)
        for (int dz = -before; dz <= behind; dz++)
        {
            stage.Add((feet.Offset(dx, -2, dz), BlockIds.Dirt));
            stage.Add((feet.Offset(dx, -1, dz), Soil.Grass(2)));
            for (int up = 0; up <= 7; up++) stage.Add((feet.Offset(dx, up, dz), BlockIds.Air));
        }
        server.SetBlocks([.. stage]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(x, -1, behind)) == Soil.Grass(2), 10, "die Koppel steht");
        server.RemoveCreaturesNearForTest(feet.Center, 40);
        await Seconds(1);
        return feet;
    }

    private async Task TrapsLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 9, 6, 20);
        BlockPos At(int side, int ahead) => feet.Offset(side, 0, ahead);
        void Stand(double side, double ahead, double up = 0) => s.Player.Body.Position = new Vec3d(feet.X + 0.5 + side, feet.Y + up, feet.Z + 0.5 + ahead);
        Vec3d Spot(double side, double ahead, double up) => new(feet.X + 0.5 + side, feet.Y + up, feet.Z + 0.5 + ahead);

        // alle acht Zustände: vorne die Körbe, dahinter die Kisten (leer, beködert, voll, kaputt von rechts nach links)
        foreach (var (trap, ahead) in new[] { (TrapKind.Basket, 3), (TrapKind.Crate, 5) })
        {
            server.SetBlocks([(At(-3, ahead), Traps.EmptyOf(trap)), (At(-1, ahead), Traps.Block(trap, Traps.Baited)),
                (At(1, ahead), Traps.EmptyOf(trap)), (At(3, ahead), Traps.Block(trap, Traps.Broken))]);
            server.BaitForTest(At(-1, ahead), ItemIds.Carrot);
            int animal = trap == TrapKind.Basket
                ? server.SpawnChickenForTest(At(1, ahead).Center, Chickens.Chick)
                : server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Baby, At(1, ahead).Center);
            server.CatchForTest(At(1, ahead), animal);
            await Until(() => Traps.IsFull(s.Client.World.GetBlock(At(1, ahead))), 5, $"volle Falle {trap}");
        }
        server.SetBlocks([(feet, BlockIds.Granite), (feet.Offset(0, 1, 0), BlockIds.Granite)]);
        await Seconds(0.3);
        Stand(0, 0, 2);
        await Seconds(0.6);
        LookAt(s, Spot(0, 4, 0.2));
        await Seconds(1);
        Shot("falle_1_reihe");
        server.SetBlocks([(feet, BlockIds.Air), (feet.Offset(0, 1, 0), BlockIds.Air)]);
        await Seconds(0.3);
        foreach (var (name, side, ahead) in new[] { ("falle_2_korb_offen", -1.0, 3.0), ("falle_2_korb_voll", 1.0, 3.0), ("falle_2_korb_kaputt", 3.0, 3.0), ("falle_3_kiste_offen", -1.0, 5.0), ("falle_3_kiste_voll", 1.0, 5.0), ("falle_3_kiste_kaputt", 3.0, 5.0) })
        {
            Stand(side + 0.7, ahead - 1.7);
            await Seconds(0.4);
            LookAt(s, Spot(side, ahead, 0.35));
            await Seconds(0.6);
            Shot(name);
        }

        // ein Wapitikalb kommt von selbst: Kiste mit Möhre, weit genug weg stehen
        var crate = At(-5, 11);
        server.SetBlocks([(crate, Traps.Block(TrapKind.Crate, Traps.Baited))]);
        server.BaitForTest(crate, ItemIds.Carrot);
        Stand(-3.5, 4.3);
        await Seconds(0.3);
        LookAt(s, Spot(-4.3, 12, 0.4));
        server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Baby, At(1, 16).Center);
        var from = DateTime.UtcNow;
        bool seen = false;
        while (server.SnareForTest(crate) is not { Prisoner: > 0 })
        {
            if ((DateTime.UtcNow - from).TotalSeconds > 150) throw new Exception("das Kalb ist nach 150 s nicht in der Kiste");
            if (server.SnareForTest(crate) is null) // nur den Köder gefressen
            {
                server.SetBlocks([(crate, Traps.Block(TrapKind.Crate, Traps.Baited))]);
                server.BaitForTest(crate, ItemIds.Carrot);
                Note("Falle: der Köder war weg, nachgelegt");
            }
            else if (!seen && server.SnareForTest(crate) is { Coming: > 0 })
            {
                await Seconds(3);
                Shot("falle_4_angelockt");
                seen = true;
            }
            await Seconds(0.2);
        }
        Note($"Falle: gefangen nach {(DateTime.UtcNow - from).TotalSeconds:0} s");
        await Seconds(0.8);
        Shot("falle_5_gefangen");

        // mit echtem Klick aufnehmen und anderswo freilassen
        server.ClearInventoryForTest("Probe"); // vom ersten Loch lag noch Erde herum
        Stand(-5, 9);
        await Seconds(0.5);
        s.Client.SelectSlot(0);
        await Until(() => s.Client.Inventory.SelectedStack.IsEmpty, 5, "leere Hand");
        LookAt(s, Spot(-5, 11, 0.4));
        await Seconds(0.5);
        await Click();
        await Until(() => Traps.IsFull(s.Client.Inventory.SelectedStack.Id), 5, "die volle Falle in der Hand");
        LookAt(s, Spot(-4, 13, 0));
        await Seconds(1);
        Shot("falle_6_getragen");
        LookAt(s, Spot(-5, 11.5, -0.02));
        await Seconds(0.4);
        await Click();
        await Until(() => s.Client.Inventory.SelectedStack.Id == Traps.EmptyOf(TrapKind.Crate), 5, "leere Falle zurück");
        await Seconds(0.8);
        Shot("falle_7_freigelassen");
        if (server.AnimalsOfKindForTest(EntityKind.Wapiti).Length == 0) Fail("Nach dem Freilassen ist kein Kalb da");

        // Sinnbilder im Inventar
        ushort[] icons = [Traps.EmptyOf(TrapKind.Basket), Traps.EmptyOf(TrapKind.Crate), Traps.FullOf(TrapKind.Basket, 0), Traps.FullOf(TrapKind.Basket, 3), Traps.FullOf(TrapKind.Crate, 4), Traps.FullOf(TrapKind.Crate, 17)];
        for (int i = 0; i < icons.Length; i++) server.SetSlotForTest("Probe", i + 1, new ItemStack(icons[i], 1));
        await Until(() => s.Client.Inventory[icons.Length].Id == icons[^1], 5, "Fallen im Inventar");
        s.SetInventoryOpen(true);
        await Seconds(1);
        Shot("falle_8_inventar");
        s.SetInventoryOpen(false);

        s.LexiconScreen.Open("guide:fallen");
        await Seconds(0.8);
        Shot("falle_9_lexikon");
        if (s.LexiconScreen.PageId != "guide:fallen") Fail("Lexikonseite Fallen fehlt");
        if (s.LexiconScreen.Overflow() is { } problem) Fail($"Lexikon Fallen: {problem}");
        s.LexiconScreen.Close();
        await Seconds(0.3);
    }

    private async Task RidingExtrasLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 11, 16, 12);
        Vec3d Spot(double side, double ahead, double up) => new(feet.X + 0.5 + side, feet.Y + up, feet.Z + 0.5 + ahead);
        void Stand(Vec3d at) => s.Player.Body.Position = at;
        Vec3d Beast(int id) => server.AnimalPositionForTest(id) ?? throw new Exception("das Reittier ist weg");
        (Vec3d Ahead, Vec3d Right) Frame3(int id)
        {
            double yaw = s.Client.Entities[id].Yaw;
            return (new Vec3d(-Math.Sin(yaw), 0, -Math.Cos(yaw)), new Vec3d(Math.Cos(yaw), 0, -Math.Sin(yaw)));
        }
        async Task LookFromSide(int id, double side, double ahead, string shot, double atAhead = 0, double atUp = 1.1)
        {
            var (front, right) = Frame3(id);
            Stand(Beast(id) + right * side + front * ahead);
            await Seconds(0.5);
            LookAt(s, Beast(id) + front * atAhead + new Vec3d(0, atUp, 0));
            await Seconds(0.6);
            Shot(shot);
        }
        async Task Use(int id, int slot, Func<bool> done, string what)
        {
            var (_, right) = Frame3(id);
            Stand(Beast(id) + right * 2.2);
            s.Client.SelectSlot(slot);
            await Seconds(0.4);
            LookAt(s, Beast(id) + new Vec3d(0, 1.0, 0));
            await Seconds(0.3);
            await Click();
            await Until(done, 5, what);
        }

        int deer = server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Female, Spot(0, -4, 0));
        server.MakeMountForTest(deer, Tack.Saddle | Tack.Bridle | Tack.Tamed);
        await Until(() => s.Client.Entities.ContainsKey(deer) && s.Entities.TackShown(deer) != Tack.None, 5, "das Reittier mit Sattel");

        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(Tacks.Pillion, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(Tacks.Medal(3), 1));
        server.SetSlotForTest("Probe", 2, new ItemStack(Lamps.ByKey("iron_lantern").First, 1));
        server.SetSlotForTest("Probe", 3, new ItemStack(Tacks.Flute, 1));
        await Until(() => s.Client.Inventory[3].Id == Tacks.Flute, 5, "Zeug im Inventar");
        await Use(deer, 0, () => (server.MountForTest(deer)!.Value.Tack & Tack.Pillion) != 0, "Sozius-Sitz angelegt");

        // zu zweit: Bernd lenkt, die Probe sitzt hinten
        var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        var carla = default(GameClient);
        var drive = default(MountInput);
        ulong before = Time.GetTicksMsec();
        void Poll()
        {
            bernd.Poll(_ => { });
            carla?.Poll(_ => { });
            ulong now = Time.GetTicksMsec();
            bernd.Ride(drive, Math.Min(0.1, (now - before) / 1000.0));
            before = now;
        }
        async Task Join(GameClient who, string name)
        {
            var near = Beast(deer) + new Vec3d(1.6, 0, 0);
            server.RunCommand($"/tp {(int)Math.Floor(near.X)} {feet.Y} {(int)Math.Floor(near.Z)} {name}");
            await Until(() => who.Entities.ContainsKey(deer), 8, $"{name} sieht das Tier");
            await Seconds(1);
        }
        GetTree().ProcessFrame += Poll;
        try
        {
            await Join(bernd, "Bernd");
            bernd.UseMount(deer, false);
            await Until(() => bernd.MountId == deer, 5, "Bernd lenkt");
            s.Client.SelectSlot(8);
            var (_, right) = Frame3(deer);
            Stand(Beast(deer) + right * 2.0);
            await Seconds(0.6);
            LookAt(s, Beast(deer) + new Vec3d(0, 1.0, 0));
            await Seconds(0.3);
            await Click();
            await Until(() => s.Client.PillionId == deer, 5, "hinten aufgesessen");
            await Seconds(1);
            s.Player.Body.Yaw = bernd.MountBody.Yaw;
            s.Player.Body.Pitch = -0.4;
            await Seconds(0.4);
            Shot("zeug_1_sozius_blick");
            drive = new MountInput(1, 0.6f, false, false);
            await Seconds(1.2);
            s.Player.Body.Pitch = -0.05; // geradeaus: am Vordermann vorbei
            Shot("zeug_1_sozius_im_trab");
            drive = default;
            await Seconds(1);
            s.Client.LeaveMount();
            await Until(() => s.Client.PillionId == 0, 5, "hinten abgestiegen");

            carla = GameClient.Connect("127.0.0.1", server.Port, "Carla", TimeSpan.FromSeconds(10));
            await Join(carla, "Carla");
            carla.UseMount(deer, false);
            await Until(() => carla.PillionId == deer, 5, "Carla sitzt hinten");
            server.MoveAnimalForTest(deer, Spot(0, -3, 0));
            await Seconds(1);
            await LookFromSide(deer, 3.4, 0, "zeug_2_zu_zweit_seite", atUp: 1.3);
            await LookFromSide(deer, 2.4, -2.6, "zeug_2_zu_zweit_hinten", atUp: 1.3);
            carla.LeaveMount();
            bernd.LeaveMount();
            await Seconds(0.8);
        }
        finally
        {
            GetTree().ProcessFrame -= Poll;
            bernd.Dispose();
            carla?.Dispose();
        }

        // Medaillon und Laterne mit echtem Klick, dann von allen Seiten
        server.MoveAnimalForTest(deer, Spot(0, -4, 0));
        await Seconds(1);
        await Use(deer, 1, () => (server.MountForTest(deer)!.Value.Tack & Tack.Medallion) != 0, "Medaillon angelegt");
        await Use(deer, 2, () => (server.MountForTest(deer)!.Value.Tack & Tack.Lantern) != 0, "Laterne angelegt");
        s.Client.SelectSlot(8);
        await Seconds(1);
        await LookFromSide(deer, 3.0, 0, "zeug_3_seite");
        await LookFromSide(deer, 0.5, 2.0, "zeug_3_stirn", atAhead: 0.9, atUp: 1.65);
        await LookFromSide(deer, 1.4, 1.9, "zeug_3_hals", atAhead: 0.7, atUp: 1.4);
        await LookFromSide(deer, 1.8, -2.0, "zeug_3_hinten");
        s.Client.SendChat("/zeit 23");
        await Seconds(2);
        await LookFromSide(deer, 4.0, 2.5, "zeug_4_nacht_laterne", atUp: 0.6);
        s.Client.SendChat("/zeit 11");
        await Seconds(1);

        // Karte: groß, klein, und am Rand der kleinen
        server.MoveAnimalForTest(deer, Spot(8, -12, 0));
        Stand(Spot(0, 4, 0));
        s.Player.Body.Yaw = 0;
        await Until(() => s.Client.MountMark is { } m && Math.Abs(m.X - (feet.X + 8.5)) < 2, 8, "Zeichen auf der Karte");
        s.SetMapOpen(true);
        await Seconds(2);
        Shot("zeug_5_karte");
        s.SetMapOpen(false);
        bool mini = s.MiniMap.Shown;
        s.MiniMap.Shown = true;
        await Seconds(1.5);
        Shot("zeug_5_minikarte");
        server.MoveAnimalForTest(deer, Spot(150, -90, 0));
        await Until(() => s.Client.MountMark is { } m && m.X > feet.X + 100, 8, "weit weg");
        await Seconds(1);
        Shot("zeug_5_minikarte_rand");
        s.MiniMap.Shown = mini;

        // Flöte: mit echtem Klick blasen, es kommt gelaufen
        server.MoveAnimalForTest(deer, Spot(0, -14, 0));
        Stand(Spot(0, 2, 0));
        s.Client.SelectSlot(3);
        await Seconds(1);
        LookAt(s, Beast(deer) + new Vec3d(0, 1.0, 0));
        await Seconds(0.4);
        Shot("zeug_6_floete_vorher");
        await Click();
        await Until(() => (Beast(deer) - s.Player.Body.Position).Length < Mounts.CallStop + 1, 30, "das Tier kommt zur Flöte");
        await Seconds(0.8);
        LookAt(s, Beast(deer) + new Vec3d(0, 1.0, 0));
        await Seconds(0.3);
        Shot("zeug_6_floete_da");

        // Sinnbilder, Fenster am Tier und Lexikon
        server.ClearInventoryForTest("Probe");
        ushort[] icons = [Tacks.Medal(0), Tacks.Medal(1), Tacks.Medal(2), Tacks.Medal(3), Tacks.Flute, Tacks.Pillion, Tacks.SturdyPillion, Tacks.Saddle];
        for (int i = 0; i < icons.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(icons[i], 1));
        await Until(() => s.Client.Inventory[icons.Length - 1].Id == icons[^1], 5, "Sinnbilder im Inventar");
        s.Client.SelectSlot(8);
        s.Client.UseMount(deer, true);
        await Until(() => s.Client.Container is { Kind: ContainerKind.SaddleBags }, 5, "Sattelzeug offen");
        await Seconds(1);
        Shot("zeug_7_fenster");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        s.LexiconScreen.Open("guide:reiten");
        await Seconds(0.8);
        if (s.LexiconScreen.Overflow() is { } problem) Fail($"Lexikon Reiten: {problem}");
        s.LexiconScreen.ScrollForProbe(430);
        await Seconds(0.5);
        Shot("zeug_8_lexikon_1");
        s.LexiconScreen.ScrollForProbe(430);
        await Seconds(0.5);
        Shot("zeug_8_lexikon_2");
        s.LexiconScreen.Close();
        await Seconds(0.3);
    }

    /// <summary>Die Obstbrände: ein Apfelbrand aus der Destille, dazu alle Becher und Eimer.</summary>
    private async Task BrandyLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 6, 8, 6);
        var fire = feet.Offset(0, 0, -2);
        var still = fire.Offset(0, 1, 0);
        ushort wine = Selfcraft.Core.Content.Orchard.OrchardItems.WineLiquid(0);
        server.LightCampfireForTest(fire);
        await Until(() => s.Client.World.GetBlock(fire) == BlockIds.CampfireLit, 5, "Feuer brennt");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.Still, 1));
        server.SetSlotForTest("Probe", 1, Barrels.Bucket(ItemIds.WaterLiquid, 10));
        server.SetSlotForTest("Probe", 2, Barrels.Bucket(wine, 10));
        server.SetSlotForTest("Probe", 3, new ItemStack(ItemIds.Cup, 1));
        await Until(() => s.Client.Inventory[3].Id == ItemIds.Cup, 5, "Zeug für die Destille");
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        async Task Press(int slot, BlockPos at, double up, Func<bool> done, string what)
        {
            s.Client.SelectSlot(slot);
            await Seconds(0.4);
            LookAt(s, new Vec3d(at.X + 0.5, at.Y + up, at.Z + 0.5));
            await Seconds(0.4);
            await Click();
            await Until(done, 5, what);
        }
        await Press(0, fire, 0.25, () => Facings.Base(s.Client.World.GetBlock(still)) == BlockIds.Still, "Destille auf der Feuerstelle");
        await Press(1, still, 0.3, () => server.StillForTest(still)!.Value.Cool.Count == 10, "Kühlwasser");
        await Press(2, still, 0.3, () => !server.StillForTest(still)!.Value.Kettle.IsEmpty, "Apfelwein im Kessel");
        server.AdvanceStillForTest(still, 600);
        await Until(() => server.StillForTest(still)!.Value is { Spirit.Count: 1, Kettle.IsEmpty: true }, 8, "ein Liter Apfelbrand");
        await Seconds(1);
        s.Client.SelectSlot(8);
        s.Player.Body.Position = new Vec3d(feet.X + 1.8, feet.Y, feet.Z - 0.6);
        await Seconds(0.4);
        LookAt(s, new Vec3d(still.X + 0.5, still.Y + 0.3, still.Z + 0.5));
        await Seconds(1);
        Shot("brand_1_destille");

        server.ClearInventoryForTest("Probe");
        var icons = Enumerable.Range(0, 12).Select(Selfcraft.Core.Content.Orchard.OrchardItems.BrandyCup)
            .Concat(Enumerable.Range(0, 12).Select(Selfcraft.Core.Content.Orchard.OrchardItems.BrandyBucket)).ToArray();
        for (int i = 0; i < icons.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(icons[i], 1, ItemRegistry.MaxStack(icons[i]) == 1 ? 10 : 0));
        await Until(() => s.Client.Inventory[icons.Length - 1].Id == icons[^1], 5, "Brände im Inventar");
        s.SetInventoryOpen(true);
        await Seconds(1);
        Shot("brand_2_becher_eimer");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
    }

    private async Task RidingLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 11, 16, 12);
        Vec3d Spot(double side, double ahead, double up) => new(feet.X + 0.5 + side, feet.Y + up, feet.Z + 0.5 + ahead);
        void Stand(Vec3d at) => s.Player.Body.Position = at;
        Vec3d Beast(int id) => server.AnimalPositionForTest(id) ?? throw new Exception("das Reittier ist weg");
        // neben dem Tier: seine rechte Seite und seine Blickrichtung
        (Vec3d Ahead, Vec3d Right) Frame3(int id)
        {
            double yaw = s.Client.Entities[id].Yaw;
            return (new Vec3d(-Math.Sin(yaw), 0, -Math.Cos(yaw)), new Vec3d(Math.Cos(yaw), 0, -Math.Sin(yaw)));
        }
        async Task LookFromSide(int id, double side, double ahead, string shot)
        {
            var (front, right) = Frame3(id);
            var at = Beast(id);
            Stand(at + right * side + front * ahead);
            await Seconds(0.5);
            LookAt(s, Beast(id) + new Vec3d(0, 1.0, 0));
            await Seconds(0.5);
            Shot(shot);
        }

        // ein Wapitikalb wird mit Futter groß
        Stand(Spot(-1, 0, 0));
        await Seconds(0.3);
        int deer = server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Baby, Spot(1, -4, 0));
        server.FeedCalfForTest(deer, Mounts.TamePortions - 1);
        await Until(() => s.Client.Entities.ContainsKey(deer), 5, "das Kalb ist zu sehen");
        server.DropItemForTest(Beast(deer) + new Vec3d(0.7, 0.2, 0), new ItemStack(ItemIds.Carrot, 1));
        LookAt(s, Beast(deer) + new Vec3d(0, 0.5, 0));
        await Until(() => server.MountForTest(deer) is not null, 30, "das Kalb wird groß");
        await Seconds(1);
        LookAt(s, Beast(deer) + new Vec3d(0, 1.0, 0));
        await Seconds(0.5);
        Shot("reiten_1_ausgewachsen");

        // Sattel, Taschen und Zaumzeug mit echtem Klick anlegen
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(Tacks.Saddle, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(Tacks.Saddlebags, 1));
        server.SetSlotForTest("Probe", 2, new ItemStack(Tacks.Bridle, 1));
        await Until(() => s.Client.Inventory[2].Id == Tacks.Bridle, 5, "Sattelzeug im Inventar");
        var want = new[] { Tack.Saddle, Tack.Saddle | Tack.Bags, Tack.Saddle | Tack.Bags | Tack.Bridle };
        for (int slot = 0; slot < 3; slot++)
        {
            var (front, right) = Frame3(deer);
            Stand(Beast(deer) + right * 2.2);
            s.Client.SelectSlot(slot);
            await Seconds(0.4);
            LookAt(s, Beast(deer) + new Vec3d(0, 1.0, 0));
            await Seconds(0.3);
            await Click();
            await Until(() => server.MountForTest(deer)?.Tack == want[slot], 5, $"angelegt: {want[slot]}");
        }
        s.Client.SelectSlot(8);
        await Until(() => s.Renderer is not null && s.Entities.TackShown(deer) == want[2], 5, "Sattelzeug zu sehen");
        await LookFromSide(deer, 3.2, 0, "reiten_2_seite");
        await LookFromSide(deer, -2.2, 2.0, "reiten_2_schraeg_vorn");
        await LookFromSide(deer, 1.6, -2.4, "reiten_2_schraeg_hinten");

        // halb zahm: es geht durch und wirft ab
        await LookFromSide(deer, 2.2, 0, "reiten_3_vor_dem_aufsitzen");
        await Click();
        await Until(() => s.Client.MountId == deer, 5, "aufgesessen");
        await Seconds(1.2);
        s.Player.Body.Yaw = s.Client.MountBody.Yaw;
        s.Player.Body.Pitch = -0.45;
        await Seconds(0.3);
        Shot("reiten_3_einreiten");
        if (!s.Client.MountWild) Fail("Das halb zahme Tier geht nicht durch");
        await Until(() => s.Client.MountId == 0, 20, "abgeworfen");
        server.RunCommand($"/tp {feet.X} {feet.Y} {feet.Z} Probe"); // der Ritt kann weit geführt haben
        await Until(() => (s.Player.Body.Position - feet.Center).Length < 3, 8, "zurück auf der Koppel");

        // zahm: aufsitzen, Blick aus dem Sattel
        server.MakeMountForTest(deer, Tack.Saddle | Tack.Bridle | Tack.Bags | Tack.Tamed);
        server.MoveAnimalForTest(deer, Spot(0, -3, 0));
        Stand(Spot(0, -0.6, 0));
        await Seconds(1);
        LookAt(s, Beast(deer) + new Vec3d(0, 1.0, 0));
        await Seconds(0.3);
        await Click();
        await Until(() => s.Client.MountId == deer, 5, "aufgesessen (zahm)");
        await Seconds(0.6);
        s.Client.MountBody.Yaw = 0;
        await Seconds(0.6);
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.55;
        await Seconds(0.6);
        Shot("reiten_4_im_sattel");
        s.Player.Body.Pitch = -0.1;
        await Seconds(0.4);
        Shot("reiten_4_blick_voraus");
        s.Client.LeaveMount();
        await Until(() => s.Client.MountId == 0, 5, "abgestiegen");

        // ein Mitspieler reitet
        int second = server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Male, Spot(-3, -8, 0));
        server.MakeMountForTest(second, Tack.Saddle | Tack.Bridle | Tack.Tamed);
        var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        var drive = default(MountInput);
        ulong before = Time.GetTicksMsec();
        void PollBernd()
        {
            bernd.Poll(_ => { });
            ulong now = Time.GetTicksMsec();
            bernd.Ride(drive, Math.Min(0.1, (now - before) / 1000.0));
            before = now;
        }
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 8, "Bernd ist zu sehen");
            var near = Beast(second) + new Vec3d(1.6, 0, 0);
            server.RunCommand($"/tp {(int)Math.Floor(near.X)} {feet.Y} {(int)Math.Floor(near.Z)} Bernd");
            await Until(() => bernd.Entities.ContainsKey(second), 8, "Bernd sieht den Hirsch");
            await Seconds(1);
            bernd.UseMount(second, false);
            await Until(() => bernd.MountId == second, 5, "Bernd sitzt auf");
            await Seconds(1.2);
            await LookFromSide(second, 3.2, 0.3, "reiten_5_mitspieler_seite");
            await LookFromSide(second, 2.0, 2.6, "reiten_5_mitspieler_vorn");
            Stand(Spot(2, -1, 0));
            drive = new MountInput(1, 1, false, false);
            await Seconds(1.6);
            LookAt(s, Beast(second) + new Vec3d(0, 1.2, 0));
            await Seconds(0.15);
            Shot("reiten_5_mitspieler_trabt");
            drive = default;
            bernd.LeaveMount();
            await Seconds(0.5);
        }
        finally
        {
            GetTree().ProcessFrame -= PollBernd;
            bernd.Dispose();
        }

        // Tempo und Nachladen: eine lange Bahn hoch über dem Land, im Galopp
        const int Long = 300;
        var start = feet.Offset(0, 30, 0);
        var road = new List<(BlockPos, ushort)>();
        for (int dz = -Long; dz <= 4; dz++)
        for (int dx = -3; dx <= 3; dx++)
        {
            road.Add((start.Offset(dx, -1, dz), BlockIds.Planks));
            for (int up = 0; up <= 4; up++) road.Add((start.Offset(dx, up, dz), BlockIds.Air)); // die Bahn läuft durch den Berg
        }
        server.SetBlocks([.. road]);
        server.RunCommand($"/tp {start.X} {start.Y} {start.Z + 2} Probe");
        await Until(() => s.Client.World.GetBlock(start.Offset(0, -1, 0)) == BlockIds.Planks && s.Player.Body.Position.Y > feet.Y + 25, 15, "oben auf der Bahn");
        await Seconds(2);
        int racer = server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Male, start.Center with { Y = start.Y });
        server.MakeMountForTest(racer, Tack.Saddle | Tack.Bridle | Tack.Bags | Tack.Tamed);
        await Until(() => s.Client.MountStates.ContainsKey(racer) && s.Client.Entities.ContainsKey(racer), 5, "das Reittier oben");
        await Seconds(0.5);
        s.Client.UseMount(racer, false);
        await Until(() => s.Client.MountId == racer, 5, "aufgesessen auf der Bahn");
        await Seconds(0.3);
        var mount = s.Client.MountBody;
        mount.Yaw = 0;
        await Seconds(0.3);
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.12;
        double ahead = double.MaxValue, loaded = double.MaxValue;
        int mostDirty = 0;
        void Watch()
        {
            // so weit voraus ist das Land ohne Lücke geladen und gebaut
            double built = 0, known = 0;
            for (int d = 0; d <= 160; d += 8)
            {
                var chunk = (mount.Position + new Vec3d(0, -1, -d)).ToBlockPos().Chunk;
                if (known == d && s.Client.World.HasChunk(chunk)) known = d + 8;
                if (built == d && s.Renderer.IsMeshed(chunk)) built = d + 8;
            }
            (ahead, loaded) = (Math.Min(ahead, built), Math.Min(loaded, known));
            mostDirty = Math.Max(mostDirty, s.Renderer.DirtyCount);
        }
        async Task<double> Speed(bool gallop, double seconds, string? shot)
        {
            s.Player.ProbeInput = new MoveInput(1, 0, false, gallop, false);
            await Seconds(1.6); // anreiten
            double z = mount.Position.Z;
            ulong t = Time.GetTicksMsec();
            await Seconds(seconds / 2);
            if (shot is not null) Shot(shot);
            await Seconds(seconds / 2);
            return (z - mount.Position.Z) / ((Time.GetTicksMsec() - t) / 1000.0);
        }
        double trot = await Speed(false, 3, null);
        GetTree().ProcessFrame += Watch;
        double fast = await Speed(true, 18, "reiten_6_galopp");
        GetTree().ProcessFrame -= Watch;
        s.Player.ProbeInput = default(MoveInput);
        await Until(() => Math.Abs(mount.Speed) < 0.1, 5, "angehalten");
        s.Player.ProbeInput = null;
        Note($"Reiten: Trab {trot:0.0}, Galopp {fast:0.0} Blöcke je Sekunde (zu Fuß 4,3, Rennen 6,2); im Galopp voraus immer geladen bis {loaded:0} und gebaut bis {ahead:0} Blöcke (Sichtweite {s.Client.ViewDistance} Chunks), höchstens {mostDirty} Netze in der Schlange");
        if (fast < 10 || fast > 11.3) Fail($"Galopp {fast:0.0} statt etwa 11");
        if (ahead < 32) Fail($"Im Galopp war voraus nur bis {ahead:0} Blöcke gebaut");
        if (server.AnimalPositionForTest(racer) is not { } there || Math.Abs(there.Z - mount.Position.Z) > 2) Fail("Der Server ist dem Ritt nicht gefolgt");

        // Satteltaschen
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Carrot, 40));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.Stick, 30));
        server.SetSlotForTest("Probe", 2, new ItemStack(BlockIds.Planks, 64));
        await Until(() => s.Client.Inventory[2].Id == BlockIds.Planks, 5, "Ladung im Inventar");
        s.Client.UseMount(racer, true);
        await Until(() => s.Client.Container is { Kind: ContainerKind.SaddleBags }, 5, "Sattelzeug offen");
        for (int slot = 0; slot < 3; slot++) s.Client.ClickSlot(SlotArea.Inventory, slot, 2);
        await Seconds(1);
        Shot("reiten_7_taschen");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        s.Client.LeaveMount();
        await Until(() => s.Client.MountId == 0, 5, "am Ende abgestiegen");

        // Sinnbilder und Lexikon
        server.ClearInventoryForTest("Probe");
        ushort[] icons = [Tacks.Saddle, Tacks.Bridle, Tacks.Saddlebags];
        for (int i = 0; i < icons.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(icons[i], 1));
        await Until(() => s.Client.Inventory[2].Id == Tacks.Saddlebags, 5, "Sattelzeug im Inventar");
        s.SetInventoryOpen(true);
        await Seconds(1);
        Shot("reiten_8_sinnbilder");
        s.SetInventoryOpen(false);
        s.LexiconScreen.Open("guide:reiten");
        await Seconds(0.8);
        Shot("reiten_9_lexikon");
        if (s.LexiconScreen.PageId != "guide:reiten") Fail("Lexikonseite Reiten fehlt");
        if (s.LexiconScreen.Overflow() is { } problem) Fail($"Lexikon Reiten: {problem}");
        s.LexiconScreen.Close();
        await Seconds(0.3);
    }
}
