using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

public partial class Probe
{
    /// <summary>Fische im Bild: alle Arten, unter Wasser und von oben, Schwarm, Flucht, Ringe und Sprung, an Land, als Gegenstände.</summary>
    private async Task FishesLook(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        s.Client.SelectSlot(8);
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        // Ein Teich in der Wiese, sechs Blöcke tief, mit Ufer und unebenem Grund
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -17; x <= 17; x++)
        for (int z = -30; z <= 6; z++)
        {
            for (int y = 0; y <= 9; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
            bool pond = x is >= -12 and <= 12 && z is >= -26 and <= -2;
            int edge = Math.Min(Math.Min(x + 12, 12 - x), Math.Min(z + 26, -2 - z));
            int bed = pond ? -Math.Min(6, 3 + edge) - ((x * 7 + z * 13 & 7) == 0 ? 0 : 1) : 0;
            for (int y = -9; y <= -1; y++)
                b[feet.Offset(x, y, z)] = pond && y > bed ? BlockIds.Water : y == -1 ? Soil.Grass(2) : pond && y == bed ? ((x + z * 3 & 5) == 0 ? BlockIds.Gravel : BlockIds.Sand) : Soil.Dirt(2);
        }
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, -1, -14)) == BlockIds.Water && s.Client.World.GetBlock(feet.Offset(12, 9, 6)) == BlockIds.Air, 10, "der Teich steht");
        server.RemoveFishesForTest();
        await Seconds(1.5);

        string only = OS.GetEnvironment("FISCH_TEIL"); // beim Bauen nur ein Teil, leer: alles
        bool Part(string name) => only.Length == 0 || only.Contains(name);
        if (Part("arten")) await FishKinds(s, feet);
        if (Part("schwarm")) await FishShoal(s, feet);
        if (Part("sprung")) await FishRises(s, feet);
        if (Part("land")) await FishAshore(s, feet);
        if (Part("dinge")) await FishThings(s, feet);
        if (Part("speer")) await FishSpear(s, feet); // Probe.FishSpear.cs
        server.RemoveFishesForTest();
        server.ClearInventoryForTest("Probe");
        s.Player.Body.Position = Spot(feet, 0, 0, 0);
        s.Client.SendChat("/zeit 12");
    }

    /// <summary>Die Kamera bleibt so lange genau hier, auch im Wasser.</summary>
    private async Task Still(GameSession s, Vec3d from, Vec3d to, double seconds, Action? each = null)
    {
        for (double t = 0; t < seconds; t += GetProcessDeltaTime())
        {
            LookFrom(s, from, to);
            s.Player.Body.Velocity = Vec3d.Zero;
            each?.Invoke();
            await Frame();
        }
    }

    // ---------------- Arten ----------------

    private async Task FishKinds(GameSession s, BlockPos feet)
    {
        // Zuerst als Schaustücke an der Luft, damit Form und Farbe zu beurteilen sind
        await FishBoard(s, feet, "",
        [
            (FishKind.Perch, -1.9, 3.0), (FishKind.Trout, -1.2, 3.0), (FishKind.Herring, -0.5, 3.0), (FishKind.CaveFish, 0, 3.0), (FishKind.Carp, 0.75, 3.0),
            (FishKind.Pike, -1.6, 2.45), (FishKind.Salmon, -0.4, 2.45), (FishKind.Cod, 0.75, 2.45), (FishKind.Catfish, -0.9, 1.8), (FishKind.Perch, 0.6, 1.8),
        ]);
        await FishBoard(s, feet, "_neu",
        [
            (FishKind.Minnow, -1.9, 3.0), (FishKind.Roach, -1.4, 3.0), (FishKind.Butterflyfish, -0.8, 3.0), (FishKind.Anemonefish, -0.3, 3.0), (FishKind.Surgeonfish, 0.2, 3.0), (FishKind.Parrotfish, 0.85, 3.0),
            (FishKind.Mackerel, -1.6, 2.45), (FishKind.Flounder, -0.9, 2.45), (FishKind.Eel, 0.35, 2.45), (FishKind.Tuna, -0.5, 1.85),
        ]);

        // Im Wasser, wie man sie beim Tauchen und vom Ufer sieht: sie halten still wie vor einem Köder
        await FishLine(s, feet, "",
        [
            (FishKind.Perch, -2.4, -2.2), (FishKind.Trout, -1.5, -2.2), (FishKind.Herring, -0.7, -2.2), (FishKind.CaveFish, 0, -2.2), (FishKind.Carp, 0.9, -2.2),
            (FishKind.Pike, -2, -3.1), (FishKind.Salmon, -0.5, -3.1), (FishKind.Cod, 1, -3.1), (FishKind.Catfish, -0.9, -3.9),
        ]);
        await FishLine(s, feet, "_neu",
        [
            (FishKind.Minnow, -2.4, -2.2), (FishKind.Roach, -1.8, -2.2), (FishKind.Butterflyfish, -1.1, -2.2), (FishKind.Anemonefish, -0.6, -2.2), (FishKind.Surgeonfish, 0, -2.2), (FishKind.Parrotfish, 0.8, -2.2),
            (FishKind.Mackerel, -1.8, -3.1), (FishKind.Tuna, -0.2, -3.1), (FishKind.Eel, 1.2, -3.1), (FishKind.Flounder, -0.9, -3.9),
        ]);
    }

    /// <summary>Schaustücke an der Luft: von der Seite, schräg und nah.</summary>
    private async Task FishBoard(GameSession s, BlockPos feet, string name, (FishKind Kind, double X, double Y)[] board)
    {
        var rigs = new List<(FishRig Rig, Vec3d At, double Turn)>();
        foreach (var (kind, x, y) in board)
        {
            var rig = new FishRig(kind, 1);
            s.AddChild(rig.Node);
            rigs.Add((rig, Spot(feet, x, y, 2), 0));
        }
        double time = 0;
        void Show(double yaw, double pitch = 0)
        {
            double delta = GetProcessDeltaTime();
            time += delta;
            for (int i = 0; i < rigs.Count; i++)
            {
                var (rig, at, _) = rigs[i];
                rig.Node.Position = s.Renderer.ToLocal(at);
                rig.Node.Rotation = new Vector3((float)pitch, (float)yaw, 0);
                rig.Animate(0.8, 0, 0, 1, delta, time, i, 1);
                rig.SetLight(1, 0, false, 1);
            }
        }
        var eye = Spot(feet, -0.45, 0.85, 4.1);
        await Still(s, eye, Spot(feet, -0.45, 2.4, 2), 1.5, () => Show(-Math.PI / 2));
        Shot($"fische_01_arten{name}_seite");
        await Still(s, eye, Spot(feet, -0.45, 2.4, 2), 0.6, () => Show(-Math.PI / 2 + 0.9 + Math.PI / 2));
        Shot($"fische_02_arten{name}_schraeg");
        await Still(s, Spot(feet, -0.45, 2.75, 3.0), Spot(feet, -0.45, 2.4, 1.9), 0.6, () => Show(-Math.PI / 2, 0));
        Shot($"fische_03_arten{name}_nah");
        foreach (var (rig, _, _) in rigs) rig.Node.QueueFree();
    }

    private async Task FishLine(GameSession s, BlockPos feet, string name, (FishKind Kind, double X, double Y)[] line)
    {
        var server = s.Server!;
        server.RemoveFishesForTest();
        foreach (var (kind, x, y) in line)
        {
            var at = Spot(feet, x, y, -14);
            server.LureFishForTest(server.SpawnFishForTest(kind, at, 1, 0, -MathF.PI / 2), s.Client.PlayerId, at, 0.2, hooked: false);
        }
        await Still(s, Spot(feet, -0.6, -4.7, -10.8), Spot(feet, -0.6, -3, -14), 2.5);
        Shot($"fische_04_arten{name}_tauchend");
        await Still(s, Spot(feet, -0.8, -3.9, -12.2), Spot(feet, -0.8, -2.4, -14), 0.8);
        Shot($"fische_06_nah{name}_im_wasser");
        await Still(s, Spot(feet, -0.6, 1.4, -11.6), Spot(feet, -0.6, -1, -14), 1.5);
        Shot($"fische_05_arten{name}_von_oben");
        server.RemoveFishesForTest();
    }

    // ---------------- Schwarm und Flucht ----------------

    /// <summary>
    /// Eine Stelle für die Füße, von der aus das Ziel im Wasser frei zu sehen ist: Der ganze Körper steht im Wasser und nichts Festes dazwischen.
    /// Die Augen sind auf Höhe von <paramref name="eye"/> über dem Ziel.
    /// </summary>
    private static Vec3d? OpenWater(GameSession s, Vec3d target, double dist, double eye)
    {
        bool Wet(Vec3d p) => s.Client.World.GetBlock(p.ToBlockPos()) == BlockIds.Water;
        for (int i = 0; i < 24; i++)
        {
            double a = i * Math.Tau / 24;
            var feet = target + new Vec3d(Math.Cos(a) * dist, eye - 1.62, Math.Sin(a) * dist);
            bool free = true;
            foreach (double h in new[] { 0.05, 0.9, 1.75 })
            foreach (var (x, z) in new[] { (0.45, 0.45), (-0.45, 0.45), (0.45, -0.45), (-0.45, -0.45) })
                free &= Wet(feet + new Vec3d(x, h, z));
            var head = feet + new Vec3d(0, 1.62, 0);
            for (double t = 0; t < 1 && free; t += 0.05) free &= Wet(head + (target - head) * t);
            if (free) return feet;
        }
        return null;
    }

    private async Task FishShoal(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        server.RemoveFishesForTest();
        // Ein Steg vom Ufer hinaus, darauf steht der Spieler
        var pier = new List<(BlockPos, ushort)>();
        for (int z = -9; z <= -1; z++)
        for (int x = -1; x <= 0; x++) pier.Add((feet.Offset(x, 0, z), BlockIds.Planks));
        for (int y = -7; y <= -1; y++) pier.Add((feet.Offset(-1, y, -9), BlockIds.Log));
        server.SetBlocks([.. pier]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, 0, -9)) == BlockIds.Planks, 5, "der Steg steht");
        var stand = Spot(feet, -0.5, 1, -8.6);
        s.Player.Body.Position = stand;
        for (int i = 0; i < 9; i++) server.SpawnFishForTest(FishKind.Herring, Spot(feet, 3 + i % 3 * 0.5, -2.5, -14 + i / 3 * 0.5), 1, 901);
        for (int i = 0; i < 5; i++) server.SpawnFishForTest(FishKind.Perch, Spot(feet, -5 + i % 3 * 0.5, -2.7, -15 + i / 3 * 0.5), 1.1, 902);
        for (int i = 0; i < 2; i++) server.SpawnFishForTest(FishKind.Carp, Spot(feet, -7 + i, -2.5, -10), 1.2, 903);
        server.SpawnFishForTest(FishKind.Pike, Spot(feet, 7, -2.5, -20), 1.1);
        server.SpawnFishForTest(FishKind.Catfish, Spot(feet, 0, -4, -19), 1);
        Vec3d Middle(int shoal)
        {
            var mates = server.FishesForTest().Where(f => f.Shoal == shoal).ToArray();
            return mates.Aggregate(Vec3d.Zero, (sum, f) => sum + f.At) * (1.0 / mates.Length);
        }
        // Sie schwimmen, wie sie wollen. Der Blick über den Teich folgt keinem Fisch
        await Still(s, stand, Spot(feet, 0, -1, -15), 14);
        Shot("fische_15_teich_vom_steg");
        double nearBy = 99;
        async Task Await(int shoal, double within)
        {
            for (int i = 0; i < 80; i++)
            {
                nearBy = (Middle(shoal) - stand).Length;
                if (nearBy < within) break;
                await Still(s, stand, Middle(shoal), 0.5);
            }
            await Still(s, stand, Middle(shoal), 0.3);
        }
        await Await(901, 6.5);
        Shot("fische_10_schwarm_vom_steg");
        Note($"Schwarm vom Steg: {nearBy:0.0} Blöcke weit, {feet.Y - Middle(901).Y:0.0} unter dem Ufer");
        await Await(902, 7);
        Shot("fische_16_barsche_vom_steg");
        await Still(s, Spot(feet, 4, 0, -1.2), Middle(901), 0.6);
        Shot("fische_11_schwarm_vom_ufer");

        // Unter Wasser, weit genug weg, dass sie ruhig bleiben
        s.Player.Body.Position = stand;
        await Await(901, 9);
        Vec3d? Dive() => OpenWater(s, Middle(901), 5.2, -0.6) ?? OpenWater(s, Middle(901), 4, -0.6); // dicht am Steg oder Ufer ist nur näher Platz
        for (int i = 0; i < 60 && Dive() is null; i++) await Still(s, stand, Middle(901), 0.5);
        if (Dive() is not { } dive) { Fail("keine freie Stelle zum Tauchen"); return; }
        await Still(s, dive, Middle(901), 0.7);
        Shot("fische_12_schwarm_tauchend");

        // Mitten hinein: der Schwarm stiebt auseinander und davon
        var mid = Middle(901);
        var into = new Vec3d(mid.X, dive.Y, mid.Z);
        double Nearest() => server.FishesForTest().Min(f => (f.At - (s.Player.WorldPosition with { Y = Math.Clamp(f.At.Y, s.Player.WorldPosition.Y, s.Player.WorldPosition.Y + 1.6) })).Length);
        bool shot = false;
        for (double t = 0; t < 1; t += GetProcessDeltaTime() / 0.8)
        {
            LookFrom(s, dive + (into - dive) * t, mid + (into - dive).Normalized() * 3);
            s.Player.Body.Velocity = Vec3d.Zero;
            if (t > 0.55 && !shot) Shot("fische_13_flucht");
            shot |= t > 0.55;
            await Frame();
        }
        await Still(s, into, mid + (into - dive).Normalized() * 3, 1.5);
        Shot("fische_14_flucht_danach");
        double near = Nearest();
        if (near < 2.5) Fail($"der Schwarm ist nicht geflohen: {near:0.0} Blöcke");
        Note($"Anderthalb Sekunden nach dem Hineintauchen ist der nächste Fisch {near:0.0} Blöcke weg; Fische kosten {server.FishCostForTest():0.000} ms je Takt");
        server.RemoveFishesForTest();
        s.Player.Body.Position = Spot(feet, 0, 0, 0);
        server.SetBlocks([.. pier.Select(b => (b.Item1, b.Item1.Y < feet.Y ? BlockIds.Water : BlockIds.Air))]);
    }

    // ---------------- Oberfläche ----------------

    private async Task FishRises(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        server.RemoveFishesForTest();
        var (eye, look) = (Spot(feet, 0.4, 0, -1.2), Spot(feet, 0, -0.4, -5.5));
        int id = server.SpawnFishForTest(FishKind.Trout, Spot(feet, 0, -1.6, -5.5), 1.2, 0, -MathF.PI / 2);
        server.LureFishForTest(id, s.Client.PlayerId, Spot(feet, 0, -1.6, -5.5), 0.2, hooked: false);
        await Still(s, eye, look, 1);
        int rings = s.Audio.PlayedCount(Sound.FishRing), jumps = s.Audio.PlayedCount(Sound.FishJump);
        server.RiseFishForTest(id, jump: false);
        await Still(s, eye, look, 0.8);
        Shot("fische_20_ringe");
        await Still(s, eye, look, 0.7);
        Shot("fische_21_ringe_weiter");
        if (s.Audio.PlayedCount(Sound.FishRing) <= rings) Fail("die Ringe sind nicht zu hören");
        await Still(s, eye, look, 1.5);
        server.RiseFishForTest(id, jump: true);
        await Until(() => s.Entities.IsJumping(id), 3, "der Fisch springt");
        await Still(s, eye, look, 0.42);
        Shot("fische_22_sprung_auf");
        await Still(s, eye, look, 0.2);
        Shot("fische_23_sprung_oben");
        await Still(s, eye, look, 0.5);
        Shot("fische_24_platsch");
        if (s.Audio.PlayedCount(Sound.FishJump) <= jumps) Fail("der Sprung ist nicht zu hören");
        server.RemoveFishesForTest();
    }

    // ---------------- An Land ----------------

    private async Task FishAshore(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        server.RemoveFishesForTest();
        int id = server.SpawnFishForTest(FishKind.Pike, Spot(feet, 0, 0.4, 2), 1.1);
        var (eye, look) = (Spot(feet, 0.2, 0, 4.2), Spot(feet, 0, 0.1, 2));
        await Still(s, eye, look, 1.6);
        Shot("fische_30_an_land");
        await Still(s, eye, look, 0.5);
        Shot("fische_31_an_land_zappelt");
        await Until(() => server.FishesForTest().All(f => f.Id != id), 8, "er verendet");
        await Until(() => s.Client.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == Fishes.ItemOf(FishKind.Pike)), 3, "er liegt als Gegenstand da");
        await Still(s, eye, look, 0.6);
        Shot("fische_32_liegt");
    }

    // ---------------- Gegenstände und Essen ----------------

    /// <summary>Ganze Fische, Filets und Gräten: Symbole, in der Hand, am Boden, auf dem Brett, im Ofen und in der Pfanne.</summary>
    private async Task FishThings(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        server.RemoveFishesForTest();
        s.Player.Body.Position = Spot(feet, 0, 0, 3);
        s.Player.Body.Velocity = Vec3d.Zero;
        int[] room = Room(s);
        for (int i = 0; i < FishItems.Ids.Length; i++) server.SetSlotForTest("Probe", room[Inventory.HotbarSize + i], new ItemStack(FishItems.Ids[i], 1, 0, Fishes.OfItem(FishItems.Ids[i]) is null ? 0 : i % 4));
        s.SetInventoryOpen(true);
        await Seconds(1);
        Shot("fische_40_symbole");
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");

        (ushort Item, string Name)[] hand =
        [
            .. Fishes.All.Select(f => (f.Item, f.Kind.ToString().ToLowerInvariant())),
            (ItemIds.RawFillet, "filet_roh"), (ItemIds.FriedFillet, "filet_gebraten"), (ItemIds.FishBones, "graeten"),
        ];
        s.Client.SelectSlot(0);
        var (eye, look) = (Spot(feet, 0, 0, 3), Spot(feet, 0, 1.3, 8));
        foreach (var (item, name) in hand)
        {
            server.SetSlotForTest("Probe", 0, new ItemStack(item, 1));
            await Until(() => s.Client.Inventory[0].Id == item, 3, name + " in der Hand");
            await Still(s, eye, look, 0.8);
            Shot("fische_41_hand_" + name);
        }
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(8);

        // Auf dem Brett in verschiedenen Richtungen, daneben Fischbrot, dahinter Ofen und Herd
        var table = feet.Offset(-3, 0, 4);
        FishKind[] laid = [FishKind.Carp, FishKind.Pike, FishKind.Perch, FishKind.Salmon, FishKind.Catfish];
        var b = new List<(BlockPos, ushort)>();
        for (int i = 0; i < 6; i++)
        {
            b.Add((table.Offset(i, 0, 0), BlockIds.Planks));
            b.Add((table.Offset(i, 1, 0), Facings.Make(BlockIds.BreadBoard, i % 4)));
        }
        server.SetBlocks([.. b]);
        await Until(() => s.Client.World.GetBlock(table.Offset(5, 1, 0)) != BlockIds.Air, 5, "die Bretter stehen");
        for (int i = 0; i < laid.Length; i++) server.PutInContainerForTest(table.Offset(i, 1, 0), 0, new ItemStack(Fishes.ItemOf(laid[i]), 1));
        server.PutInContainerForTest(table.Offset(5, 1, 0), Sandwiches.BaseSlot, new ItemStack(ItemIds.BreadSlice, 1));
        server.PutInContainerForTest(table.Offset(5, 1, 0), Sandwiches.FirstTopping, new ItemStack(ItemIds.FriedFillet, 1));
        await Seconds(1);
        await Still(s, Spot(feet, -1.8, 0.7, 5.6), Spot(feet, -1.8, 1.0, 4), 0.8);
        Shot("fische_50_auf_dem_brett");
        await Still(s, Spot(feet, 0.4, 0.7, 5.6), Spot(feet, 0.6, 1.0, 4), 0.8);
        Shot("fische_51_auf_dem_brett_rechts");

        // Hingeworfen
        for (int i = 0; i < FishItems.Ids.Length; i++) server.DropItemForTest(Spot(feet, -2.4 + i % 6 * 0.8, 0.3, 1 - i / 6 * 0.9), new ItemStack(FishItems.Ids[i], 1));
        await Still(s, Spot(feet, -0.4, 0.4, 3.2), Spot(feet, -0.4, 0, 0.6), 1.2);
        Shot("fische_52_am_boden");

        // Im Lehmbackofen: vorn roh, dahinter gebraten
        var oven = feet.Offset(4, 0, 2);
        server.SetBlocks((oven, Facings.Make(BlockIds.ClayOven, 2)));
        await Until(() => s.Client.World.GetBlock(oven) != BlockIds.Air, 5, "der Ofen steht");
        server.PutInContainerForTest(oven, Baking.FirstSlot, new ItemStack(ItemIds.RawFillet, 4));
        server.PutInContainerForTest(oven, Baking.FirstSlot + 1, new ItemStack(ItemIds.FriedFillet, 3));
        await Seconds(1);
        await Still(s, Spot(feet, 4, -0.7, 3.4), Spot(feet, 4, 0.45, 2), 0.8);
        Shot("fische_53_im_ofen");
        await Still(s, Spot(feet, 4, -0.7, 0.6), Spot(feet, 4, 0.45, 2), 0.8);
        Shot("fische_54_im_ofen_andere_seite");
    }
}
