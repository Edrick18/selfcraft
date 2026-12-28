using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

public partial class Probe
{
    /// <summary>Die späteren Fische als Schaustücke, die Wildblumen auf der Wiese, im Topf und in der Hand, beide als Gegenstände.</summary>
    private async Task SpeciesLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await SpeciesMeadow(s);

        await SpeciesFishBoards(s, feet);
        await SpeciesFlowers(s, feet);
        await SpeciesItems(s, feet);
        await SpeciesPages(s);
        server.ClearInventoryForTest("Probe");
        s.Player.Body.Position = Spot(feet, 0, 0, 0);
    }

    /// <summary>Freie Wiese um den Spieler, Mittag bei klarem Wetter, leeres Inventar; gibt die Füße zurück.</summary>
    private async Task<BlockPos> SpeciesMeadow(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 12");
        s.Client.SelectSlot(8);
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -14; x <= 14; x++)
        for (int z = -16; z <= 8; z++)
        {
            for (int y = 0; y <= 9; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
            b[feet.Offset(x, -1, z)] = Soil.Grass(2);
            b[feet.Offset(x, -2, z)] = Soil.Dirt(2);
        }
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(14, 9, 8)) == BlockIds.Air && s.Client.World.GetBlock(feet.Offset(0, -1, -16)) == Soil.Grass(2), 10, "die Wiese steht");
        server.RemoveFishesForTest();
        await Seconds(1.5);
        return feet;
    }

    /// <summary>Jede Fischart und jede Blume einzeln aus der Nähe, zum Vergleichen von Form und Zeichnung.</summary>
    private async Task SpeciesClose(GameSession s)
    {
        var server = s.Server!;
        var feet = await SpeciesMeadow(s);

        // Fische gleich lang gezogen vor einer hellen Wand
        var wall = new List<(BlockPos, ushort)>();
        for (int x = -6; x <= 6; x++)
        for (int y = 0; y <= 6; y++) wall.Add((feet.Offset(x, y, -7), SnowLayers.SnowBlock));
        server.SetBlocks([.. wall]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(6, 6, -7)) == SnowLayers.SnowBlock, 5, "die Wand steht");
        await Seconds(1);
        foreach (var def in Fishes.All)
        {
            var rig = new FishRig(def.Kind, (float)(1.9 / def.Length));
            s.AddChild(rig.Node);
            var at = Spot(feet, 0, 2.5, -4);
            double time = 0;
            await Still(s, Spot(feet, 0, 2.2, -1.9), at, 0.35, () =>
            {
                double delta = GetProcessDeltaTime();
                time += delta;
                rig.Node.Position = s.Renderer.ToLocal(at);
                rig.Node.Rotation = new Vector3(0, -MathF.PI / 2, 0);
                rig.Animate(0.8, 0, 0, 1, delta, time, 0, 1);
                rig.SetLight(1, 0, false, 1);
            });
            Shot($"arten_nah_fisch_{def.Kind}");
            rig.Node.QueueFree();
            await Frame();
        }
        server.SetBlocks([.. wall.Select(w => (w.Item1, BlockIds.Air))]);

        // Blumen: die sechs alten zum Vergleich, dann die neuen, je eine vor der Nase
        var spot = feet.Offset(0, 0, -3);
        ushort[] flowers = [.. Enumerable.Range(0, BlockIds.FlowerKinds).Select(i => (ushort)(BlockIds.Flower0 + i)), .. WildFlowers.All.Select(f => f.Id)];
        foreach (ushort id in flowers)
        {
            server.SetBlocks([(spot, id)]);
            await Until(() => s.Client.World.GetBlock(spot) == id, 5, "die Blume steht");
            await Still(s, Spot(feet, 0, -0.45, -1.75), Spot(feet, 0, 0.35, -3), 0.5);
            Shot($"arten_nah_blume_{id}");
        }
        server.SetBlocks([(spot, BlockIds.Air)]);
    }

    /// <summary>Die Handbuchseiten, mit dem Ende der Fischseite, wo die neuen Sätze stehen.</summary>
    private async Task SpeciesPages(GameSession s)
    {
        foreach (var (page, name) in new[] { ("guide:wildblumen", "blumen"), ("guide:fische", "fische") })
        {
            s.LexiconScreen.Open(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, "Lexikon: " + page);
            await Seconds(0.8);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            for (int i = 0; i <= 3; i++)
            {
                s.LexiconScreen.ScrollForProbe(i * 620);
                await Seconds(0.4);
                Shot($"arten_07_lexikon_{name}_{i}");
            }
            s.LexiconScreen.Close();
            await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
        }
    }

    /// <summary>Je acht Arten von der Seite, in zwei Spalten.</summary>
    private async Task SpeciesFishBoards(GameSession s, BlockPos feet)
    {
        var kinds = Fishes.All.Skip(Fishes.LateFrom).Select(f => f.Kind).ToArray();
        for (int page = 0; page * 8 < kinds.Length; page++)
        {
            var rigs = new List<(FishRig Rig, Vec3d At)>();
            var part = kinds.Skip(page * 8).Take(8).ToArray();
            for (int i = 0; i < part.Length; i++)
            {
                var rig = new FishRig(part[i], 1);
                s.AddChild(rig.Node);
                rigs.Add((rig, Spot(feet, i % 2 == 0 ? -0.85 : 0.85, 3.35 - i / 2 * 0.55, -4)));
            }
            double time = 0;
            await Still(s, Spot(feet, 0, 0.9, -1.75), Spot(feet, 0, 2.52, -4), 1.0, () =>
            {
                double delta = GetProcessDeltaTime();
                time += delta;
                for (int i = 0; i < rigs.Count; i++)
                {
                    var (rig, at) = rigs[i];
                    rig.Node.Position = s.Renderer.ToLocal(at);
                    rig.Node.Rotation = new Vector3(0, -MathF.PI / 2, 0);
                    rig.Animate(0.8, 0, 0, 1, delta, time, i, 1);
                    rig.SetLight(1, 0, false, 1);
                }
            });
            Shot($"arten_01_fische_{page + 1}_" + string.Join("-", part.Select(k => k.ToString()[..Math.Min(5, k.ToString().Length)].ToLowerInvariant())));
            foreach (var (rig, _) in rigs) rig.Node.QueueFree();
            await Frame();
        }
    }

    private async Task SpeciesFlowers(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        // Drei Reihen zu sieben, einzeln zum Vergleichen
        var row = WildFlowers.All.Select((f, i) => (feet.Offset(-6 + i % 7 * 2, 0, -5 - i / 7 * 2), f.Id)).ToList();
        server.SetBlocks([.. row]);
        await Until(() => s.Client.World.GetBlock(row[^1].Item1) == row[^1].Id, 5, "die Blumen stehen");
        await Seconds(1);
        for (int k = 0; k < 3; k++)
        {
            // je Reihe nah, von vorn
            double z = -5 - k * 2;
            await Still(s, Spot(feet, -3, -0.2, z + 2.6), Spot(feet, -3, 0.35, z), 0.8);
            Shot($"arten_02_blumen_reihe{k + 1}_links");
            await Still(s, Spot(feet, 3, -0.2, z + 2.6), Spot(feet, 3, 0.35, z), 0.8);
            Shot($"arten_02_blumen_reihe{k + 1}_rechts");
        }
        await Still(s, Spot(feet, 0, 2.0, 0.5), Spot(feet, 0, 0.3, -7), 1.0);
        Shot("arten_03_blumen_alle");

        // In Töpfen
        ushort[] potted = [WildFlowers.Catmint, WildFlowers.Edelweiss, WildFlowers.Mallow, WildFlowers.LilyOfTheValley, WildFlowers.BlueLupine, WildFlowers.Daffodil];
        server.SetBlocks([.. potted.Select((_, i) => (feet.Offset(-5 + i * 2, 0, -12), Decor.FlowerPot))]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(5, 0, -12)) == Decor.FlowerPot, 5, "die Töpfe stehen");
        for (int i = 0; i < potted.Length; i++) server.PutInContainerForTest(feet.Offset(-5 + i * 2, 0, -12), 0, new ItemStack(potted[i], 1));
        await Seconds(1.5);
        await Still(s, Spot(feet, 0, -0.1, -8.4), Spot(feet, 0, 0.35, -12), 1.0);
        Shot("arten_04_toepfe");
        server.SetBlocks([.. row.Select(r => (r.Item1, BlockIds.Air)), .. Enumerable.Range(0, potted.Length).Select(i => (feet.Offset(-5 + i * 2, 0, -12), BlockIds.Air))]);
    }

    private async Task SpeciesItems(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        s.Player.Body.Position = Spot(feet, 0, 0, 0);
        s.Player.Body.Velocity = Vec3d.Zero;
        int[] room = Room(s);
        ushort[] all = [.. Fishes.All.Skip(Fishes.LateFrom).Select(f => f.Item), .. WildFlowers.All.Select(f => f.Id)];
        int fit = room.Length;
        for (int page = 0; page * fit < all.Length; page++)
        {
            server.ClearInventoryForTest("Probe");
            var part = all.Skip(page * fit).Take(fit).ToArray();
            for (int i = 0; i < part.Length; i++) server.SetSlotForTest("Probe", room[i], new ItemStack(part[i], 1));
            await Until(() => s.Client.Inventory[room[part.Length - 1]].Id == part[^1], 5, "die Sachen liegen im Inventar");
            s.SetInventoryOpen(true);
            await Seconds(1);
            Shot($"arten_05_symbole_{page + 1}");
            s.SetInventoryOpen(false);
        }
        server.ClearInventoryForTest("Probe");

        s.Client.SelectSlot(0);
        var (eye, look) = (Spot(feet, 0, 0, 0), Spot(feet, 0, 1.3, -6));
        foreach (var (item, name) in (new (ushort, string)[] { (Fishes.ItemOf(FishKind.Sturgeon), "stoer"), (Fishes.ItemOf(FishKind.Porcupinefish), "igelfisch"),
                     (WildFlowers.PurpleLupine, "lupine"), (WildFlowers.Forgetmenot, "vergissmeinnicht"), (WildFlowers.Daffodil, "osterglocke"), (WildFlowers.GhostPipe, "geisterpfeife") }))
        {
            server.SetSlotForTest("Probe", 0, new ItemStack(item, 1));
            await Until(() => s.Client.Inventory[0].Id == item, 3, name + " in der Hand");
            await Still(s, eye, look, 0.8);
            Shot("arten_06_hand_" + name);
        }
        server.ClearInventoryForTest("Probe");
        s.Client.SelectSlot(8);
    }
}
