using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Feldmaschinen: <c>FieldThings</c> zeigt alle neuen Dinge als Schaustück, Symbol, in der Hand und am Boden, <c>FieldTeams</c> Sämaschine und Mähmaschine hinter der
/// Kuh, <c>FieldWorks</c> Dreschmaschine, Feldwinde, Obstpresse und Butterfass an der Welle und die Destille auf dem Herd.
/// </summary>
public partial class Probe
{
    private static readonly ushort[] FieldBlocks = [BlockIds.Thresher, BlockIds.FieldWinch, BlockIds.RopeSheave];

    /// <summary>Ein Bild mit eigener Kamera, sie folgt dem Gezeigten.</summary>
    private async Task FieldFilm(GameSession s, string name, Func<(Vec3d From, Vec3d To)> view, double seconds = 0.3)
    {
        var camera = new Camera3D { Fov = 48, Near = 0.05f, Far = 600 };
        var own = s.Player.GetChildren().OfType<Camera3D>().First();
        own.Visible = false;
        s.AddChild(camera);
        camera.Current = true;
        for (double t = 0; t < seconds; t += GetProcessDeltaTime())
        {
            var (from, to) = view();
            camera.LookAtFromPosition(s.Renderer.ToLocal(from), s.Renderer.ToLocal(to), Vector3.Up);
            await Frame();
        }
        Shot(name);
        own.Visible = own.Current = true;
        camera.QueueFree();
        await Frame();
    }

    private static Vec3d MidOf(BlockPos p, double x = 0, double y = 0.5, double z = 0) => new(p.X + 0.5 + x, p.Y + y, p.Z + 0.5 + z);

    // ---------------- Schaustücke, Symbole, Hand ----------------

    private async Task FieldThings(GameSession s)
    {
        var server = s.Server!;
        var feet = await SpeciesMeadow(s);
        s.Player.Body.Position = Spot(feet, 0, 0, 0);
        ushort[] things = [.. FieldBlocks, FieldItems.Drill, FieldItems.Reaper, .. FieldItems.Sheaves];
        int[] room = Room(s);
        for (int i = 0; i < things.Length; i++) server.SetSlotForTest("Probe", room[i], new ItemStack(things[i], ItemRegistry.MaxStack(things[i]) > 1 ? 5 : 1));
        await Until(() => s.Client.Inventory[room[things.Length - 1]].Id == things[^1], 5, "die Sachen liegen im Inventar");
        s.SetInventoryOpen(true);
        await Seconds(1);
        await InAllSizes("feld_01_symbole", () => null);
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");

        // In vier Richtungen nebeneinander, von vorn und hinten
        for (int k = 0; k < FieldBlocks.Length; k++)
        {
            ushort kind = FieldBlocks[k];
            server.SetBlocks([.. Enumerable.Range(0, 4).Select(f => (feet.Offset(f * 2 - 3, 0, -4), Facings.Make(kind, f)))]);
            await Until(() => s.Client.World.GetBlock(feet.Offset(3, 0, -4)) == Facings.Make(kind, 3), 4, "steht");
            await FieldFilm(s, $"feld_02_{BlockRegistry.Get(kind).Name}_reihe", () => (Spot(feet, 0, 2.6, 0.6), Spot(feet, 0, 0.4, -4)), 0.6);
            await FieldFilm(s, $"feld_02_{BlockRegistry.Get(kind).Name}_nah_a", () => (Spot(feet, -4.3, 1.4, -2.3), Spot(feet, -3, 0.45, -4)));
            await FieldFilm(s, $"feld_02_{BlockRegistry.Get(kind).Name}_nah_b", () => (Spot(feet, -1.9, 1.3, -5.7), Spot(feet, -3, 0.45, -4)));
        }
        server.SetBlocks([.. Enumerable.Range(0, 4).Select(f => (feet.Offset(f * 2 - 3, 0, -4), BlockIds.Air))]);

        s.Client.SelectSlot(0);
        foreach (ushort item in things)
        {
            server.SetSlotForTest("Probe", 0, new ItemStack(item, 1));
            await Until(() => s.Client.Inventory[0].Id == item, 3, "in der Hand");
            await Still(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 1.3, -6), 0.6);
            Shot($"feld_03_hand_{ItemRegistry.Get(item).Name}");
        }
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(8);
        for (int i = 0; i < things.Length; i++) server.DropItemForTest(Spot(feet, (i % 5 - 2) * 0.9, 0.4, -2.4 - i / 5 * 0.9), new ItemStack(things[i], 1), 60);
        await Seconds(1.2);
        await FieldFilm(s, "feld_04_am_boden", () => (Spot(feet, 0, 2.2, -0.3), Spot(feet, 0, 0, -2.9)));
        server.ClearItemsForTest();

        const string page = "guide:feldmaschinen";
        s.LexiconScreen.Open(page);
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, "Lexikon");
        await Seconds(0.8);
        if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
        for (int i = 0; i < 4; i++)
        {
            s.LexiconScreen.ScrollForProbe(i * 620);
            await Seconds(0.4);
            Shot($"feld_05_lexikon_{i}");
        }
        await InAllSizes("feld_05_lexikon", () => null);
        s.LexiconScreen.Close();
    }

    // ---------------- Hinter der Kuh ----------------

    private async Task FieldTeams(GameSession s)
    {
        var server = s.Server!;
        var feet = await SpeciesMeadow(s);
        s.Client.SendChat("/zeit 10");
        server.AirTemperatureForTest = 20;
        server.SetBlocks([.. from x in Enumerable.Range(-6, 13) from z in Enumerable.Range(-15, 13) select (feet.Offset(x, -1, z), BlockIds.Farmland)]);
        Vec3d Beast(int id) => s.Client.Entities[id].Position;
        int cow = server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, Spot(feet, 0.5, 0, -2), 3);
        server.HarnessForTest(cow);
        await Until(() => s.Client.Entities.GetValueOrDefault(cow)?.Harness is { On: true }, 4, "die Kuh trägt ihr Halfter");
        s.Client.SelectSlot(0);

        async Task Use()
        {
            for (int i = 0; i < 60 && s.Player.TargetCreature != cow; i++)
            {
                var at = Beast(cow);
                s.Player.Teleport(at + new Vec3d(0, 0, 2.4));
                LookFrom(s, at + new Vec3d(0, 0, 2.4), at + new Vec3d(0, 0.7, 0));
                await Seconds(0.1);
            }
            if (s.Player.TargetCreature != cow) Fail("die Kuh ist nicht im Blick");
            RightMouse(true);
            await Seconds(0.1);
            RightMouse(false);
            await Seconds(0.4);
        }
        async Task Line(string name, double x, Func<bool> done)
        {
            server.MoveAnimalForTest(cow, Spot(feet, x, 0, -1.6));
            s.Player.Teleport(Spot(feet, x, 0, 2));
            s.Player.Body.Yaw = 0;
            s.Player.Body.Pitch = -0.35;
            await Seconds(0.6);
            if (s.Client.Entities[cow].Harness is not { } led || led.LedBy != s.Client.PlayerId) // das Seil ist beim Versetzen abgerissen: wieder aufnehmen
            {
                await Use();
                s.Player.Body.Yaw = 0;
                s.Player.Body.Pitch = -0.35;
            }
            s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
            try
            {
                await Until(() => s.Player.WorldPosition.Z < feet.Z - 4, 15, "auf der Bahn");
                Shot(name + "_blick");
                s.Player.Body.Pitch = -0.75;
                await Seconds(0.15);
                Shot(name + "_blick_hinab");
                s.Player.Body.Pitch = -0.35;
                if (s.Player.Gripping < 1) Fail("Die Hände liegen nicht am Griff");
                Vec3d Gear() => s.Entities.PlowSeen(cow)?.At ?? Beast(cow);
                await FieldFilm(s, name + "_seite", () => (Beast(cow) + new Vec3d(5.2, 2.2, 2.6), Beast(cow) + new Vec3d(0, 0.5, 1.4)));
                await FieldFilm(s, name + "_nah_a", () => (Gear() + new Vec3d(2.3, 1.5, 1.5), Gear() + new Vec3d(0, 0.35, 0)));
                await FieldFilm(s, name + "_nah_b", () => (Gear() + new Vec3d(-2.0, 1.5, -1.9), Gear() + new Vec3d(0, 0.35, 0)));
                await Until(() => s.Player.WorldPosition.Z < feet.Z - 11, 15, "am Ende");
            }
            finally { s.Player.ProbeInput = null; }
            await Seconds(0.4);
            await FieldFilm(s, name + "_danach", () => (Spot(feet, 6, 6, 2), Spot(feet, 0, 0, -8)), 0.5);
            if (!done()) Fail(name + ": Arbeit nicht getan");
        }

        int Count(Func<ushort, bool> what) => (from x in Enumerable.Range(-6, 13) from z in Enumerable.Range(-15, 13) select s.Client.World.GetBlock(feet.Offset(x, 0, z))).Count(what);
        await HandTo(s, 0, new ItemStack(FieldItems.Drill, 1));
        await Use();
        await Until(() => s.Client.Entities[cow].Harness is { Work: DraftWork.Drill }, 3, "die Sämaschine hängt");
        await HandTo(s, 0, new ItemStack(Farming.Wheat.Seed, 60));
        await Use();
        await Until(() => s.Client.Entities[cow].FieldLoad.Count == 60, 3, "der Kasten ist voll");
        await Line("feld_10_saemaschine", 0.0, () => Count(b => Farming.CropOf(b) == Farming.Wheat) >= 24);
        Note($"gesät: {Count(b => Farming.CropOf(b) == Farming.Wheat)} Felder, im Kasten noch {s.Client.Entities[cow].FieldLoad.Count}");
        server.ClearInventoryForTest("Probe");
        await Seconds(0.3);
        await Use(); // gibt Maschine und Saatgut zurück
        await Seconds(0.3);
        if (s.Client.Entities[cow].Harness is not { Work: DraftWork.None }) Fail("die Sämaschine hängt noch an der Kuh");
        server.ClearInventoryForTest("Probe");

        server.SetBlocks([.. from x in Enumerable.Range(-6, 13) from z in Enumerable.Range(-12, 9) select (feet.Offset(x, 0, z), x < -1 ? Farming.Rye.RipeStage : Farming.Wheat.RipeStage)]);
        await Until(() => Farming.CropOf(s.Client.World.GetBlock(feet.Offset(6, 0, -4))) == Farming.Wheat, 5, "das Feld ist reif");
        await HandTo(s, 0, new ItemStack(FieldItems.Reaper, 1));
        await Use();
        await Until(() => s.Client.Entities[cow].Harness is { Work: DraftWork.Reaper }, 3, "die Mähmaschine hängt");
        int before = Count(b => Farming.CropOf(b) is not null);
        await Line("feld_11_maehmaschine", 1.0, () => before - Count(b => Farming.CropOf(b) is not null) >= 20);
        Note($"gemäht: {before - Count(b => Farming.CropOf(b) is not null)} Felder, auf dem Tisch {s.Client.Entities[cow].FieldLoad.Count}");
        var lying = s.Client.Entities.Values.Where(e => e.Kind == EntityKind.Item && FieldItems.CropOf(e.ItemId) is not null).ToList();
        Note($"Bündel am Boden: {string.Join(", ", lying.Select(e => e.Count))}");
        if (lying.Count > 0) await FieldFilm(s, "feld_12_buendel", () => (lying[0].Position + new Vec3d(1.2, 1.2, 1.5), lying[0].Position));
        server.AirTemperatureForTest = null;
        server.RemoveCreatureForTest(cow);
        server.ClearItemsForTest();
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(8);
    }

    // ---------------- An der Welle ----------------

    private async Task FieldWorks(GameSession s)
    {
        var server = s.Server!;
        var feet = (await SpeciesMeadow(s)).Offset(0, 14, 0);
        Rotors.HeldWind = 1;
        BlockPos At(int x, int z, int y = 0) => feet.Offset(x, y, z);
        BlockPos thresher = At(-8, -3), winch = At(-1, -10), sheave = At(-1, 0), press = At(5, -3), churn = At(9, -3), stove = At(12, -3), still = At(12, -3, 1);
        ushort south = Facings.Make(BlockIds.FieldWinch, 2);
        var put = new Dictionary<BlockPos, ushort>();
        for (int x = -9; x <= 14; x++) // unter den Windrädern bleibt es frei
        for (int z = -13; z <= 4; z++)
            if (x is not (4 or 6) && !(z == -5 && x > 4)) put[At(x, z, -1)] = Math.Abs(x + 1) <= 3 && z is > -10 and < 0 ? BlockIds.Farmland : BlockIds.Planks;
        for (int x = -4; x <= 2; x++)
        for (int z = -9; z < 0; z++) put[At(x, z)] = Farming.Wheat.RipeStage;
        put[thresher] = Facings.Make(BlockIds.Thresher, 0);
        put[thresher.Offset(-1, 0, 0)] = BlockIds.Axle;
        put[thresher.Offset(-2, 0, 0)] = Rotors.Make(RotorKind.WindSmall, 0, Rotors.SmallSailSets);
        put[winch] = south;
        put[sheave] = Facings.Make(BlockIds.RopeSheave, 0);
        for (int k = 1; k <= 4; k++) put[winch.Offset(k, 0, 0)] = BlockIds.Axle;
        put[winch.Offset(5, 0, 0)] = Rotors.Make(RotorKind.WindLarge, 0, 2);
        put[press] = BlockIds.FruitPress;
        put[press.Offset(0, 1, 0)] = BlockIds.AxleY;
        put[press.Offset(0, 2, 0)] = BlockIds.Distributor;
        put[press.Offset(1, 2, 0)] = Rotors.Make(RotorKind.WindSmall, 0, Rotors.SmallSailSets);
        put[churn] = BlockIds.Churn;
        put[churn.Offset(0, 0, -1)] = BlockIds.AxleZ;
        put[churn.Offset(0, 0, -2)] = Rotors.Make(RotorKind.WindSmall, 1, Rotors.SmallSailSets);
        put[stove] = Stoves.Kinds[0].First;
        put[still] = BlockIds.Still;
        server.SetBlocks([.. put.Select(p => (p.Key, p.Value))]);
        await Until(() => put.All(p => s.Client.World.GetBlock(p.Key) == p.Value), 8, "alles steht");
        server.PutInContainerForTest(thresher, FieldMachines.SheafSlot, new ItemStack(FieldItems.Sheaf(0), 30));
        server.PutInContainerForTest(press, Drinks.BucketSlot, new ItemStack(ItemIds.Bucket, 1));
        server.PutInContainerForTest(press, 0, new ItemStack(ItemIds.Grapes, 64));
        server.SetChurnForTest(churn, Churning.Liters);
        server.PutInContainerForTest(still, Distilling.KettleSlot, new ItemStack(ItemIds.BeerLiquid, 10));
        server.PutInContainerForTest(still, Distilling.CoolSlot, new ItemStack(ItemIds.WaterLiquid, 10));
        server.PutInContainerForTest(stove, Stoves.FuelSlot, new ItemStack(BlockIds.Log, 8));
        server.LightForTest(stove);
        s.Hud.Visible = false;
        s.Player.Teleport(Spot(feet, 0, 0, 2));
        await Seconds(1.5);
        Note($"Kraft: Dreschmaschine {server.PowerAt(thresher)}, Winde {server.PowerAt(winch)}, Presse {server.PowerAt(press)}, Butterfass {server.PowerAt(churn)}");
        foreach (var (pos, name) in new[] { (thresher, "Dreschmaschine"), (winch, "Winde"), (press, "Presse"), (churn, "Butterfass") })
            if (server.PowerAt(pos).Supply <= 0) Fail($"{name} hat keine Kraft");

        for (int k = 0; k < 3; k++) await FieldFilm(s, $"feld_20_dreschen_vorn_{k}", () => (MidOf(thresher, 1.5, 1.5, 1.9), MidOf(thresher, 0, 0.45)), 0.4);
        await FieldFilm(s, "feld_20_dreschen_hinten", () => (MidOf(thresher, 1.3, 1.3, -1.8), MidOf(thresher, 0, 0.4)));
        await FieldFilm(s, "feld_20_dreschen_kurbel", () => (MidOf(thresher, 1.9, 0.9, 0.4), MidOf(thresher, 0, 0.45)));
        await FieldFilm(s, "feld_21_presse", () => (MidOf(press, -1.9, 1.5, 2.3), MidOf(press, 0, 0.8)));
        for (int k = 0; k < 3; k++) await FieldFilm(s, $"feld_22_butterfass_{k}", () => (MidOf(churn, 1.5, 1.2, 1.5), MidOf(churn, 0, 0.6)), 0.35);
        await FieldFilm(s, "feld_23_destille_auf_dem_herd", () => (MidOf(stove, 1.6, 1.9, 2.4), MidOf(stove, 0, 0.9)));
        for (int k = 1; k < Stoves.Kinds.Length; k += 2) // auch auf dem breiten und auf dem elektrischen Herd stehen die Beine auf etwas
        {
            var spot = At(9 + k, 1);
            server.SetBlocks((spot, Stoves.Kinds[k].First), (spot.Offset(0, 1, 0), BlockIds.Still));
            await Until(() => s.Client.World.GetBlock(spot.Offset(0, 1, 0)) == BlockIds.Still, 4, "Destille auf dem Herd");
            await FieldFilm(s, $"feld_23_destille_{Stoves.Kinds[k].Key}", () => (MidOf(spot, 1.6, 1.9, 2.4), MidOf(spot, 0, 0.9)));
        }
        if (Facings.Base(s.Client.World.GetBlock(still)) != BlockIds.StillBoiling) Fail("die Destille auf dem Herd brennt nicht mit");

        // Feldwinde: warten, einhängen, hinaus, zurück
        await FieldFilm(s, "feld_24_winde_leer", () => (MidOf(winch, 2.2, 1.9, 2.4), MidOf(winch, 0, 0.4)));
        server.PutInContainerForTest(winch, FieldMachines.MowerSlot, new ItemStack(FieldItems.Reaper, 1));
        await Until(() => s.Winches.MowerAt(winch) is > 2.5, 20, "die Mähmaschine fährt los");
        Vec3d Mower() => MidOf(winch, 0, 0.3, s.Winches.MowerAt(winch) ?? 1);
        await FieldFilm(s, "feld_25_hinaus_a", () => (Mower() + new Vec3d(3.2, 2.4, 2.6), Mower()));
        await FieldFilm(s, "feld_25_hinaus_b", () => (Mower() + new Vec3d(-1.8, 1.6, -2.4), Mower()));
        await FieldFilm(s, "feld_25_hinaus_uebersicht", () => (MidOf(winch, 7, 6, 11), MidOf(winch, 0, 0, 4.5)));
        await Until(() => server.ContainerSlotsForTest(winch).Where(x => FieldItems.CropOf(x.Id) is not null).Sum(x => x.Count) >= 20, 60, "zwanzig Garben im Gestell");
        await FieldFilm(s, "feld_26_winde_gestell", () => (MidOf(winch, 2.2, 1.7, 1.9), MidOf(winch, 0, 0.45)));
        await FieldFilm(s, "feld_26_winde_hinten", () => (MidOf(winch, -1.7, 1.6, -1.9), MidOf(winch, 0, 0.45)));
        await Until(() => server.ContainerSlotsForTest(winch).Where(x => FieldItems.CropOf(x.Id) is not null).Sum(x => x.Count) >= 24, 60, "der Streifen ist gemäht");
        await FieldFilm(s, "feld_26_umlenkrolle", () => (MidOf(sheave, 1.5, 1.2, -1.6), MidOf(sheave, 0, 0.35)));
        s.Hud.Visible = true;
        await Still(s, MidOf(winch, 1.6, 0, 2.6), MidOf(winch, 0, 0.5), 0.6);
        Shot("feld_27_winde_infofeld");
        await Still(s, MidOf(thresher, 0, 0, 2.1), MidOf(thresher, 0, 0.7), 0.6);
        Shot("feld_28_dreschmaschine_infofeld");
        Rotors.HeldWind = SteadyWind;

        // Von Hand: Garben auflegen, die Kurbel halten
        var alone = At(-8, 2);
        server.SetBlocks((alone, Facings.Make(BlockIds.Thresher, 0)));
        server.PutInContainerForTest(alone, FieldMachines.SheafSlot, new ItemStack(FieldItems.Sheaf(1), 6));
        s.Client.SelectSlot(8);
        await Still(s, MidOf(alone, 0, 0, 1.9), MidOf(alone, 0, 0.75), 0.8);
        RightMouse(true);
        await Still(s, MidOf(alone, 0, 0, 1.9), MidOf(alone, 0, 0.75), 3);
        Shot("feld_29_an_der_kurbel");
        RightMouse(false);
        int left = server.ContainerSlotsForTest(alone)[FieldMachines.SheafSlot].Count;
        Note($"an der Kurbel: {6 - left} von 6 Garben gedroschen");
        if (left is 6) Fail("mit gehaltener Taste drischt nichts");
    }
}
