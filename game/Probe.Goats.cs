using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Vintage-Treue 8, Teil 2 im Probelauf: vor dem Spieler eine Wiese mit einem Ziegenpferch (Trog mit Möhren). Eine zahme Ziege
/// frisst sich satt, wird trächtig, wirft ein Zicklein und wird mit dem Eimer gemolken (rechte Maustaste halten). Dahinter ein
/// Wolfsgehege, in dem eine Wölfin Welpen wirft, und eine Rehherde mit Kitzen.
/// </summary>
public partial class Probe
{
    private async Task GoatsAndPups(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var stage = new System.Collections.Generic.List<(BlockPos, ushort)>();
        for (int a = 3; a <= 40; a++)
        for (int sd = -16; sd <= 16; sd++)
        {
            stage.Add((At(a, sd, -1), Soil.Grass(2)));
            for (int up = 0; up <= 8; up++) stage.Add((At(a, sd, up), BlockIds.Air));
        }
        void Fence(int a0, int a1, int s0, int s1)
        {
            for (int a = a0; a <= a1; a++)
            for (int sd = s0; sd <= s1; sd++)
                if (a == a0 || a == a1 || sd == s0 || sd == s1) stage.Add((At(a, sd), BlockIds.WattleFence));
        }
        Fence(8, 18, -6, 4);   // Ziegenpferch
        Fence(30, 38, -6, 2);  // Wolfsgehege
        var trough = At(17, -1);
        stage.Add((trough, BlockIds.Trough));
        server.SetBlocks([.. stage]);
        await Until(() => s.Client.World.GetBlock(trough) == BlockIds.Trough, 3, "Wiese, Pferch und Gehege");
        server.PutInContainerForTest(trough, 0, new ItemStack(ItemIds.Carrot, 8));
        server.RemoveCreaturesNearForTest(At(20, 0).Center, 30);

        string Herd(int[] ids) => string.Join(", ", ids.Select(id => server.AnimalForTest(id)).Where(x => x is not null)
            .GroupBy(x => Livestock.Name(x!.Value.Kind, x.Value.Variant)).Select(g => $"{g.Count()} {g.Key}"));

        // Ziegen: eine wilde Herde und ein zahmes Paar (Generation 3) im Pferch
        var goats = server.SpawnHerdForTest(EntityKind.Goat, At(13, -1).Center);
        Note($"Ziegenherde: {Herd(goats)}");
        int nanny = server.SpawnAnimalForTest(EntityKind.Goat, Livestock.Female, At(14, 1).Center, generation: 3);
        int billy = server.SpawnAnimalForTest(EntityKind.Goat, Livestock.Male, At(15, 2).Center, generation: 3);
        server.SetLivestockForTest(nanny, portions: 9);
        await Until(() => server.AnimalForTest(nanny) is { PregnantHours: > 0 }, 25, "Ziege trächtig");
        Note($"Ziege trächtig: wirft in {server.AnimalForTest(nanny)!.Value.PregnantHours / 24:0.0} Tagen");
        int before = server.AnimalsOfKindForTest(EntityKind.Goat).Length;
        server.SetLivestockForTest(nanny, pregnantInHours: 0);
        await Until(() => server.AnimalsOfKindForTest(EntityKind.Goat).Length > before, 3, "Zicklein geboren");
        await Seconds(0.3);
        var kids = server.AnimalsOfKindForTest(EntityKind.Goat).Except(goats).Where(id => id != nanny && id != billy)
            .Select(id => server.AnimalForTest(id)!.Value).ToList();
        Note($"Geworfen: {kids.Count} Zicklein, Generation {string.Join("/", kids.Select(k => k.Generation))}, Leben {string.Join("/", kids.Select(k => k.Health))}");
        if (kids.Count != 1 || kids[0].Generation != 4) Fail("nicht genau ein Zicklein der Generation 4");

        // Wölfe: Rudel im Gehege, eine Wölfin frisst Fleisch vom Boden und wirft Welpen
        server.KeepPredatorsAwayForTest = false;
        server.DropItemForTest(At(32, -4).Center, new ItemStack(ItemIds.RawMeat, 12)); // für das übrige Rudel
        await Seconds(0.3);
        var pack = server.SpawnHerdForTest(EntityKind.Wolf, At(34, -2).Center);
        Note($"Wolfsrudel: {Herd(pack)}");
        int she = pack.First(id => server.AnimalForTest(id) is { Variant: Livestock.Female });
        server.SetLivestockForTest(she, portions: 2);
        server.SetFodderForTest(she, nutrition: 0.6); // wilde Tiere kommen auch mager zur Welt, und magere werden nicht trächtig
        // Die Wölfin bekommt ein eigenes Stück, sonst drängt sich das ganze Rudel um den einen Haufen
        server.MoveAnimalForTest(she, At(36, 0).Center with { Y = At(36, 0).Y });
        server.DropItemForTest(At(36, 0).Center, new ItemStack(ItemIds.RawMeat, 2));
        await Until(() => server.AnimalForTest(she) is { PregnantHours: > 0 }, 25, "Wölfin trächtig");
        Note($"Wölfin trächtig: wirft in {server.AnimalForTest(she)!.Value.PregnantHours / 24:0.0} Tagen");
        int wolves = server.AnimalsOfKindForTest(EntityKind.Wolf).Length;
        server.SetLivestockForTest(she, pregnantInHours: 0);
        await Until(() => server.AnimalsOfKindForTest(EntityKind.Wolf).Length > wolves, 3, "Welpen geboren");
        await Seconds(0.3);
        int pupHerd = server.AnimalForTest(she)!.Value.Herd;
        var pups = server.AnimalsOfKindForTest(EntityKind.Wolf).Select(id => server.AnimalForTest(id)!.Value)
            .Where(w => w.Herd == pupHerd && w.Generation == 1).ToList();
        Note($"Geworfen: {pups.Count} Welpen, Leben {string.Join("/", pups.Select(p => p.Health))}");
        if (pups.Count is < 1 or > 2) Fail("nicht 1 bis 2 Welpen");

        // Rehe mit Kitzen auf der Wiese
        var deer = server.SpawnHerdForTest(EntityKind.Deer, At(26, 11).Center);
        int fawn = server.SpawnAnimalForTest(EntityKind.Deer, Livestock.BabyFemale, At(25, 12).Center);
        Note($"Rehherde: {Herd(deer)} und ein Kitz mit {server.AnimalForTest(fawn)!.Value.Health} Leben");

        // Eine Säule trägt die Kamera
        async Task Pillar(BlockPos foot, int height, ushort id)
        {
            server.SetBlocks([.. Enumerable.Range(0, height).Select(i => (foot.Offset(0, i, 0), id))]);
            await Until(() => s.Client.World.GetBlock(foot.Offset(0, height - 1, 0)) == id, 3, "Kamerasäule");
        }
        var cam = At(6, -1);
        await Pillar(cam, 5, BlockIds.Stone);
        s.Player.Body.Position = new Vec3d(cam.X + 0.5, cam.Y + 5, cam.Z + 0.5);
        await AimAt(s, At(13, -1, -1), 8, 16, 8);
        await Seconds(0.8);
        Shot("199_ziegen_pferch");

        var den = At(27, -2);
        await Pillar(cam, 5, BlockIds.Air);
        await Pillar(den, 4, BlockIds.Stone);
        s.Player.Body.Position = new Vec3d(den.X + 0.5, den.Y + 4, den.Z + 0.5);
        await AimAt(s, At(34, -2, -1), 8, 16, 8);
        await Seconds(0.8);
        Shot("200_wolfsrudel_welpen");
        await Pillar(den, 4, BlockIds.Air);
        server.KeepPredatorsAwayForTest = true;
        // Das Rudel hat gefressen und gilt damit als zahm, „Raubtiere fernhalten“ lässt es also stehen. Es soll nicht mehr
        // im Bild herumlaufen, wenn die Ziege gemolken wird.
        foreach (int id in server.AnimalsOfKindForTest(EntityKind.Wolf)) server.RemoveCreatureForTest(id);

        var meadow = At(20, 12);
        await Pillar(meadow, 3, BlockIds.Stone);
        s.Player.Body.Position = new Vec3d(meadow.X + 0.5, meadow.Y + 3, meadow.Z + 0.5);
        var herdPos = deer.Concat([fawn]).Select(id => s.Client.Entities.TryGetValue(id, out var e) ? e.Position : (Vec3d?)null).Where(p => p is not null).ToList();
        var look = herdPos.Count > 0 ? new Vec3d(herdPos.Average(p => p!.Value.X), herdPos.Average(p => p!.Value.Y), herdPos.Average(p => p!.Value.Z)) : At(26, 11).Center;
        await AimAt(s, look.ToBlockPos(), 8, 8, 8);
        await Seconds(0.6);
        Shot("201_rehe_kitze");
        await Pillar(meadow, 3, BlockIds.Air);

        // Melken: Eimer in die Hand, vor die Ziege stellen, rechte Maustaste halten
        // Erst leeren, abwarten, dann den Eimer geben: vom Fass-Schritt liegt schon einer da. Wäre die Wartebedingung damit
        // sofort erfüllt, käme das Inventar erst nach der Wahl des Feldes an und brächte die alte Wahl zurück
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.Bucket) == 0, 3, "Inventar leer");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Bucket, 1));
        await Until(() => s.Client.Inventory[0].Id == ItemIds.Bucket, 3, "Eimer bekommen");
        s.Client.SelectSlot(0);
        var stand = At(11, -3);
        var spot = At(13, -3);
        s.Player.Body.Position = new Vec3d(stand.X + 0.5, stand.Y, stand.Z + 0.5);
        // Ein kleiner Stand aus Flechtzaun hält die Ziege still (vorne offen zum Spieler)
        server.SetBlocks([(spot.Offset(1, 0, 0), BlockIds.WattleFence), (spot.Offset(0, 0, -1), BlockIds.WattleFence), (spot.Offset(0, 0, 1), BlockIds.WattleFence),
                          (spot.Offset(1, 0, -1), BlockIds.WattleFence), (spot.Offset(1, 0, 1), BlockIds.WattleFence),
                          (spot.Offset(-1, 0, -1), BlockIds.WattleFence), (spot.Offset(-1, 0, 1), BlockIds.WattleFence)]);
        await Until(() => s.Client.World.GetBlock(spot.Offset(1, 0, 0)) == BlockIds.WattleFence, 3, "Melkstand");
        // Auch die übrigen Ziegen könnten sich dazwischenstellen
        foreach (int id in server.AnimalsOfKindForTest(EntityKind.Goat).Where(id => id != nanny)) server.RemoveCreatureForTest(id);
        server.MoveAnimalForTest(nanny, spot.Center with { Y = spot.Y });
        await Seconds(1.0);
        await AimAt(s, spot, 8, 9, 8);
        await Until(() => s.Player.TargetCreature == nanny, 3, "Blick auf die Ziege");
        Note("Blickziel: " + s.Hud.LookAtText);
        Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = true });
        var seen = new System.Collections.Generic.List<string>();
        for (int i = 0; i < 16; i++)
        {
            await Seconds(0.1);
            seen.Add($"{s.Player.TargetCreature?.ToString() ?? "-"}:{s.Player.ButcherProgress:0.00}");
        }
        Note("Ziel und Fortschritt: " + string.Join(" ", seen));
        Note($"Melken: Fortschritt {s.Player.ButcherProgress:0.00} nach 1,6 s");
        if (s.Player.ButcherProgress <= 0.2) Fail("Halten der rechten Maustaste melkt nicht");
        Shot("202_melken");
        for (int i = 0; i < 24 && s.Client.Inventory.CountOf(ItemIds.BucketMilk) == 0; i++) await Seconds(0.1);
        Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = false });
        await Until(() => s.Client.Inventory.CountOf(ItemIds.BucketMilk) == 1, 3, "Eimer mit Milch");
        int milk = Room(s).First(i => s.Client.Inventory[i].Id == ItemIds.BucketMilk);
        Note($"Gemolken: {s.Client.Inventory[milk].Data} l Milch");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
