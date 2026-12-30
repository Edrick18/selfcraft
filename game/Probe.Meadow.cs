using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

public partial class Probe
{
    /// <summary>Gruppe Wiese: Kräuter in der Welt, Bündel unter der Decke, Töpfe.</summary>
    private async Task MeadowHerbs(GameSession s)
    {
        var server = s.Server!;
        var feet = await SpeciesMeadow(s);
        var row = Herbs.All.Select((f, i) => (feet.Offset(-6 + i % 7 * 2, 0, -5 - i / 7 * 2), f.Id)).ToList();
        server.SetBlocks([.. row]);
        await Until(() => s.Client.World.GetBlock(row[^1].Item1) == row[^1].Id, 5, "die Kräuter stehen");
        await Seconds(1);
        for (int k = 0; k < 3; k++)
        {
            double z = -5 - k * 2;
            await Still(s, Spot(feet, -3.4, -0.3, z + 2.3), Spot(feet, -3.4, 0.35, z), 0.8);
            Shot($"wiese_01_kraeuter_reihe{k + 1}_links");
            await Still(s, Spot(feet, 3.4, -0.3, z + 2.3), Spot(feet, 3.4, 0.35, z), 0.8);
            Shot($"wiese_01_kraeuter_reihe{k + 1}_rechts");
        }
        server.SetBlocks([.. row.Select(r => (r.Item1, BlockIds.Air))]);

        // Bündel unter einer Decke aus Brettern: vorn frisch, dahinter getrocknet
        var hung = new List<(BlockPos, ushort)>();
        for (int x = -6; x <= 5; x++)
        for (int z = -9; z <= -5; z++) hung.Add((feet.Offset(x, 3, z), BlockIds.Planks));
        for (int i = 0; i < 11; i++)
        {
            hung.Add((feet.Offset(-5 + i, 2, -5), HerbBundles.Fresh(i)));
            hung.Add((feet.Offset(-5 + i, 2, -8), HerbBundles.Dried(i)));
        }
        server.SetBlocks([.. hung]);
        await Until(() => s.Client.World.GetBlock(hung[^1].Item1) == hung[^1].Item2, 5, "die Bündel hängen");
        await Seconds(1);
        foreach (var (z, what) in new[] { (-5, "frisch"), (-8, "trocken") })
        {
            await Still(s, Spot(feet, -2.5, 0.4, z + 2.9), Spot(feet, -2.5, 2.3, z), 0.8);
            Shot($"wiese_02_buendel_{what}_links");
            await Still(s, Spot(feet, 3, 0.4, z + 2.9), Spot(feet, 3, 2.3, z), 0.8);
            Shot($"wiese_02_buendel_{what}_rechts");
        }
        server.SetBlocks([.. hung.Select(h => (h.Item1, BlockIds.Air))]);

        ushort[] potted = [Herbs.Foxglove, Herbs.Rosemary, Herbs.Saffron, Herbs.Borage, Herbs.Angelica, Herbs.Bellflower];
        server.SetBlocks([.. potted.Select((_, i) => (feet.Offset(-5 + i * 2, 0, -12), Decor.FlowerPot))]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(5, 0, -12)) == Decor.FlowerPot, 5, "die Töpfe stehen");
        for (int i = 0; i < potted.Length; i++) server.PutInContainerForTest(feet.Offset(-5 + i * 2, 0, -12), 0, new ItemStack(potted[i], 1));
        await Seconds(1.5);
        await Still(s, Spot(feet, 0, -0.1, -8.4), Spot(feet, 0, 0.35, -12), 1.0);
        Shot("wiese_03_toepfe");
        server.SetBlocks([.. Enumerable.Range(0, potted.Length).Select(i => (feet.Offset(-5 + i * 2, 0, -12), BlockIds.Air))]);
    }

    /// <summary>Butterfass leer, beim Stampfen und mit Butter auf dem Deckel; Brechstange am Stützbalken.</summary>
    private async Task MeadowChurn(GameSession s)
    {
        var server = s.Server!;
        var feet = await SpeciesMeadow(s);
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(8);
        BlockPos churn = feet.Offset(0, 0, -3), full = feet.Offset(2, 0, -3);
        server.SetBlocks((churn, BlockIds.Churn), (full, BlockIds.Churn), (feet.Offset(-2, 0, -3), BlockIds.Barrel));
        await Until(() => s.Client.World.GetBlock(churn) == BlockIds.Churn, 5, "das Butterfass steht");
        server.SetChurnForTest(churn, 10, 0, 20);
        server.SetChurnForTest(full, 0, 9);
        await Until(() => s.Client.Displays.ContainsKey(full), 5, "die Butter liegt auf dem Deckel");
        await Still(s, Spot(feet, 0.6, 0, -0.6), Spot(feet, 0.6, 0.5, -3), 1);
        Shot("wiese_10_butterfass");
        await Still(s, Spot(feet, 0, 0, -1), Spot(feet, 0, 0.6, -3), 0.5);
        GunMouse(MouseButton.Right, true);
        double high = 0;
        for (int i = 0; i < 6; i++)
        {
            await Seconds(0.27);
            high = System.Math.Max(high, s.Churns.LiftAt(churn) ?? 0);
            if (i is 2 or 3 or 4) Shot($"wiese_11_stampfen_{i}");
        }
        GunMouse(MouseButton.Right, false);
        if (high < 1) Fail($"Butterfass: der Stößel bewegt sich nicht ({high:0.0})");
        server.SetBlocks((churn, BlockIds.Air), (full, BlockIds.Air), (feet.Offset(-2, 0, -3), BlockIds.Air));
    }

    /// <summary>Waldboden: die acht Stufen nebeneinander, dann Laub- und Nadelwald nah, von oben und aus der Ferne.</summary>
    private async Task MeadowFloor(GameSession s)
    {
        var server = s.Server!;
        var feet = await SpeciesMeadow(s);
        var laid = new List<(BlockPos, ushort)>();
        for (int k = 0; k < 8; k++)
        for (int x = 0; x < 2; x++)
        for (int z = 0; z < 3; z++) laid.Add((feet.Offset(-8 + k * 2 + x, -1, -4 - z), (ushort)(BlockIds.ForestFloor0 + k)));
        var before = laid.Select(l => (l.Item1, s.Client.World.GetBlock(l.Item1))).ToArray();
        server.SetBlocks([.. laid]);
        await Seconds(1.5);
        await Still(s, Spot(feet, -4, 1.4, -0.4), Spot(feet, -4, -0.5, -5), 1);
        Shot("wiese_20_boden_laub");
        await Still(s, Spot(feet, 4, 1.4, -0.4), Spot(feet, 4, -0.5, -5), 1);
        Shot("wiese_20_boden_nadeln");
        server.SetBlocks(before);

        var gen = server.Generator;
        var home = s.Player.WorldPosition;
        int hx = (int)home.X, hz = (int)home.Z;
        s.Client.SendChat("/zeit 11");
        foreach (var (at, name) in new[]
        {
            (ForestScenery.Floor(gen, hx, hz, giant: false), "boden"), (ForestScenery.Edge(gen, hx, hz), "rand"), (ForestScenery.Clearing(gen, hx, hz), "lichtung"),
            (ForestScenery.Groves(gen, hx, hz), "haine"), (ForestScenery.Valley(gen, hx, hz), "tal"),
        })
            await TravelTo(s, at, "Waldboden, " + name, "wiese_21_" + name);
        s.Client.SendChat($"/tp {home.X} {home.Y + 0.2} {home.Z}".Replace(',', '.'));
        await Seconds(3);
    }

    /// <summary>Alles aus der Gruppe Wiese als Symbol, am Boden und in der Hand, dazu die Lexikonseiten.</summary>
    private async Task MeadowThings(GameSession s)
    {
        var server = s.Server!;
        var feet = await SpeciesMeadow(s);
        s.Player.Body.Position = Spot(feet, 0, 0, 0);
        s.Player.Body.Velocity = Vec3d.Zero;
        int[] room = Room(s);
        ushort[] all = [.. ItemCatalog.Listed.Where(d => Meadow.Is(d.Id) || MeadowItems.Is(d.Id)).Select(d => d.Id)];
        for (int page = 0; page * room.Length < all.Length; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = all.Skip(page * room.Length).Take(room.Length).ToArray();
            for (int i = 0; i < part.Length; i++) server.SetSlotForTest("Probe", room[i], new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory[room[part.Length - 1]].Id == part[^1], 5, "die Sachen liegen im Inventar");
            s.SetInventoryOpen(true);
            await Seconds(1);
            Shot($"wiese_05_symbole_{page + 1}");
            s.SetInventoryOpen(false);
        }
        server.ClearInventoryForTest("Probe");

        s.Client.SelectSlot(0);
        ushort[] held = [Herbs.Foxglove, Herbs.Chamomile, HerbBundles.Fresh(1), HerbBundles.Dried(1), .. all.Where(MeadowItems.Is)];
        foreach (ushort item in held)
        {
            server.SetSlotForTest("Probe", 0, new ItemStack(item, 1));
            await Until(() => s.Client.Inventory[0].Id == item, 3, "in der Hand");
            await Still(s, Spot(feet, 0, 0, 0), Spot(feet, 0, 1.3, -6), 0.6);
            Shot($"wiese_06_hand_{ItemRegistry.Get(item).Key}");
        }
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(8);

        foreach (var page in MeadowPages.All())
        {
            s.LexiconScreen.Open(page.Id);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page.Id, 3, "Lexikon: " + page.Id);
            await Seconds(0.8);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            for (int i = 0; i <= 2; i++)
            {
                s.LexiconScreen.ScrollForProbe(i * 620);
                await Seconds(0.4);
                Shot($"wiese_07_{page.Id[6..]}_{i}");
            }
            s.LexiconScreen.Close();
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        }
    }
}
