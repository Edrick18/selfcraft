using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;
using FenceRules = Selfcraft.Core.World.Fences;
using GateRules = Selfcraft.Core.World.Gates;

namespace Selfcraft.Game;

/// <summary>
/// Zäune und Zauntore: alle Bauarten in einer Reihe, je Bauart Ecke, Kreuzung, Tor und Doppeltor zu und offen, alle Hölzer, ein Pferch mit Tieren, gestapelte
/// Steinzäune, zuletzt die Bilder in Hand, Gepäck und Lexikon.
/// </summary>
public partial class Probe
{
    private async Task FenceRows(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        void Look(Vec3d from, Vec3d to)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        async Task Picture(string name, Vec3d from, Vec3d to, double wait = 0.8)
        {
            Look(from, to);
            await Seconds(wait);
            Shot(name);
        }
        async Task Expect(Func<bool> ok, double seconds, string what)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (!ok() && DateTime.UtcNow < end) await Seconds(0.05);
            if (!ok()) Fail($"{what} (nach {seconds} s)");
        }
        // Die Bühne: eine Wiese mit dem, was darauf steht; was vorher dort stand, ist weg
        async Task Stage(Dictionary<BlockPos, ushort> parts)
        {
            var b = new Dictionary<BlockPos, ushort>();
            for (int x = -16; x <= 16; x++)
            for (int z = -14; z <= 8; z++)
            {
                b[P(x, -2, z)] = BlockIds.Granite;
                b[P(x, -1, z)] = Soil.Grass(2);
                for (int y = 0; y <= 4; y++) b[P(x, y, z)] = BlockIds.Air;
            }
            foreach (var (p, id) in parts) b[p] = id;
            server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
            await Until(() => parts.All(p => At(p.Key) == p.Value), 10, "Zäune stehen");
            await Seconds(0.6);
        }

        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        (string Name, ushort Fence)[] kinds = [("flecht", BlockIds.WattleFence), ("brett", BlockIds.BoardFence), ("grob", BlockIds.RoughFence), ("bambus", BlockIds.BambooFence), ("stein", BlockIds.StoneFence), ("eisen", BlockIds.IronFence)];

        // ---------------- 1. Alle in einer Reihe ----------------
        var row = new Dictionary<BlockPos, ushort>();
        for (int k = 0; k < kinds.Length; k++)
            for (int x = 0; x < 5; x++)
                row[P(-15 + k * 5 + x, 0, -5)] = x == 2 && FenceRules.GateOf(kinds[k].Fence) is not 0 and var gate ? GateRules.FenceGate(0, false, item: gate) : kinds[k].Fence;
        await Stage(row);
        await Picture("zaun_01_alle", V(0, 0, 6), V(0, 0.4, -5), 1.5);
        await Picture("zaun_02_alle_links", V(-8, 0, 0.5), V(-8.5, 0.4, -5));
        await Picture("zaun_03_alle_rechts", V(7, 0, 0.5), V(7.5, 0.4, -5));

        // ---------------- 2. Je Bauart: Ecke, Kreuzung, Tor und Doppeltor ----------------
        foreach (var (name, fence) in kinds)
        {
            var parts = new Dictionary<BlockPos, ushort>();
            for (int x = -6; x <= 6; x++) parts[P(x, 0, -5)] = fence;
            foreach (int z in new[] { -4, -3, -2 }) parts[P(-6, 0, z)] = fence; // Ecke
            foreach (int z in new[] { -7, -6, -4, -3 }) parts[P(5, 0, z)] = fence; // Kreuzung
            ushort gate = FenceRules.GateOf(fence);
            BlockPos single = P(-3, 0, -5), left = P(0, 0, -5), right = P(1, 0, -5);
            if (gate != 0) (parts[single], parts[left], parts[right]) = (GateRules.FenceGate(0, false, item: gate), GateRules.FenceGate(0, false, item: gate), GateRules.FenceGate(0, false, true, gate));
            else for (int x = -3; x <= 1; x++) parts[P(x, 1, -5)] = fence; // Steinzaun: ein Stück doppelt so hoch
            await Stage(parts);
            await Picture($"zaun_1_{name}_zu", V(-0.5, 0, 0.6), V(-0.5, 0.3, -5));
            await Picture($"zaun_2_{name}_ecke", V(-3.6, 0, -2.4), V(-6, 0.3, -4.6));
            await Picture($"zaun_3_{name}_kreuzung", V(3, 0, -2.6), V(5.2, 0.3, -5));
            if (gate == 0) continue;
            await Picture($"zaun_4_{name}_tor_nah", V(-2.6, 0, -2.7), V(-3, 0.3, -5));
            s.Client.UseBlock(single);
            await Expect(() => GateRules.IsOpen(At(single)), 2, $"{name}: das Tor geht nicht auf");
            await Seconds(0.3);
            Shot($"zaun_5_{name}_tor_nah_offen");
            await Picture($"zaun_6_{name}_doppeltor", V(0.9, 0, -2.3), V(0.5, 0.3, -5));
            s.Client.UseBlock(right);
            await Expect(() => GateRules.IsOpen(At(left)) && GateRules.IsOpen(At(right)), 2, $"{name}: das Doppeltor geht nicht mit beiden Flügeln auf");
            await Seconds(0.3);
            Shot($"zaun_7_{name}_doppeltor_offen");
            await Picture($"zaun_8_{name}_offen", V(-0.5, 0, 0.6), V(-0.5, 0.3, -5));
            s.Client.UseBlock(left);
            await Expect(() => !GateRules.IsOpen(At(left)) && !GateRules.IsOpen(At(right)), 2, $"{name}: das Doppeltor geht nicht zu");
        }

        // ---------------- 3. Alle Hölzer ----------------
        var woods = new Dictionary<BlockPos, ushort>();
        for (int w = 0; w < FenceRules.BoardWoods; w++)
            for (int x = 0; x < 2; x++) woods[P(-12 + w * 2 + x, 0, -6)] = (ushort)(BlockIds.BoardFence + w);
        for (int w = 0; w < FenceRules.RoughWoods; w++)
            for (int x = 0; x < 2; x++) woods[P(-10 + w * 2 + x, 0, -3)] = (ushort)(BlockIds.RoughFence + w);
        await Stage(woods);
        await Picture("zaun_30_grob_hoelzer_links", V(-5, 0, 0), V(-5, 0.4, -3));
        await Picture("zaun_31_grob_hoelzer_rechts", V(5, 0, 0), V(5, 0.4, -3));
        foreach (var p in woods.Keys.Where(p => p.Z == feet.Z - 3).ToList()) woods.Remove(p);
        for (int w = 0; w < FenceRules.BoardWoods; w++) woods[P(-12 + w * 2, 0, -9)] = GateRules.FenceGate(0, false, item: (ushort)(BlockIds.BoardGate + w * GateRules.FenceGateStates));
        await Stage(woods);
        await Picture("zaun_32_brett_hoelzer_links", V(-6, 0, -2.2), V(-6, 0.4, -6));
        await Picture("zaun_33_brett_hoelzer_rechts", V(6, 0, -2.2), V(6, 0.4, -6));

        // ---------------- 4. Pferch mit Tieren; Zaun an Mauer und Tür ----------------
        var pen = new Dictionary<BlockPos, ushort>();
        for (int x = -5; x <= 5; x++)
        for (int z = -11; z <= -4; z++)
            if (x is -5 or 5 || z is -11 or -4)
                pen[P(x, 0, z)] = x == -5 ? BlockIds.WattleFence : z == -11 ? (ushort)(BlockIds.BoardFence + 1) : x == 5 ? BlockIds.BambooFence : (ushort)(BlockIds.RoughFence + 2);
        BlockPos wingA = P(-1, 0, -4), wingB = P(0, 0, -4);
        ushort pine = FenceRules.GateOf(BlockIds.RoughFence + 2);
        (pen[wingA], pen[wingB]) = (GateRules.FenceGate(0, false, item: pine), GateRules.FenceGate(0, false, true, pine));
        for (int x = 8; x <= 13; x++)
        for (int y = 0; y <= 2; y++) pen[P(x, y, -8)] = BlockIds.BrickWall;
        (pen[P(10, 0, -8)], pen[P(10, 1, -8)]) = (Doors.Make(BlockIds.WoodDoor, 0, false, false), Doors.Make(BlockIds.WoodDoor, 0, false, true));
        pen[P(6, 0, -8)] = pen[P(7, 0, -8)] = BlockIds.BoardFence;
        await Stage(pen);
        var kept = new List<int>();
        foreach (var (kind, x, z) in new[] { (EntityKind.Sheep, -3, -8), (EntityKind.Goat, 0, -9), (EntityKind.Pig, 2, -7), (EntityKind.Chicken, 3, -9), (EntityKind.Chicken, -2, -6) })
            kept.Add(server.SpawnAnimalForTest(kind, 0, V(x, 0, z)));
        await Picture("zaun_40_pferch", V(1.5, 0, 0.4), V(0, 0.3, -7), 2);
        await Picture("zaun_41_an_der_mauer", V(8, 0, -4), V(8.4, 0.8, -8));
        // Ein Tier läuft zum Zaun: Von hier aus treibt es der Schreck, hinaus kommt keins
        await Seconds(8);
        await Picture("zaun_42_pferch_spaeter", V(3.5, 0, -1), V(-0.5, 0.2, -7.5), 0.6);
        var inside = s.Client.Entities.Values.Count(e => e.Kind is EntityKind.Sheep or EntityKind.Goat or EntityKind.Pig or EntityKind.Chicken
            && e.Position.X > feet.X - 5 && e.Position.X < feet.X + 6 && e.Position.Z > feet.Z - 11 && e.Position.Z < feet.Z - 3);
        if (inside < kept.Count) Fail($"Nur {inside} von {kept.Count} Tieren sind noch im Pferch");
        foreach (int id in kept) server.RemoveCreatureForTest(id);

        // ---------------- 5. Hand, Gepäck und Lexikon ----------------
        ushort[] items = [BlockIds.WattleFence, BlockIds.BoardFence, BlockIds.RoughFence, BlockIds.BambooFence, BlockIds.StoneFence, BlockIds.IronFence, .. FenceRules.AllGates.Where(g => ItemCatalog.EntryOf(g) == g)];
        ushort[] all = [.. items, .. FenceRules.All.Concat(FenceRules.AllGates).Where(i => !items.Contains(i))];
        await Stage(new());
        // hinter der Schnellleiste liegen die Taschenplätze, die nehmen keine Zäune
        int Slot(int i) => i < Inventory.HotbarSize ? i : i + Inventory.BagSlots;
        for (int i = 0; i < Math.Min(all.Length, 36); i++) server.SetSlotForTest("Probe", Slot(i), new ItemStack(all[i], 64 - i));
        await Until(() => Enumerable.Range(0, 9).All(i => s.Client.Inventory[i].Id == all[i]), 4, "Zäune im Gepäck");
        Look(V(0, 0, 4), V(0, 1, -8));
        for (int i = 0; i < 9; i++)
        {
            s.Client.SelectSlot(i);
            await Seconds(0.7);
            Shot($"zaun_50_hand_{i + 1}");
        }
        s.SetInventoryOpen(true);
        s.InventoryScreen.SetSearch("zaun");
        s.InventoryScreen.ShowRecipeOf(BlockIds.BoardFence);
        await Seconds(0.9);
        Shot("zaun_60_gepaeck_zaun");
        s.InventoryScreen.SetSearch("gatter");
        s.InventoryScreen.ShowRecipeOf(BlockIds.RoughGate);
        await Seconds(0.6);
        Shot("zaun_61_gepaeck_gatter");
        s.InventoryScreen.SetSearch("tor");
        s.InventoryScreen.ShowRecipeOf(BlockIds.IronGate);
        await Seconds(0.6);
        Shot("zaun_62_gepaeck_tor");
        s.InventoryScreen.SetSearch("");
        s.InventoryScreen.ShowRecipeOf(0);
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        s.OpenLexicon("guide:bauen");
        await Seconds(0.8);
        Shot("zaun_63_lexikon");
        s.OpenLexicon(Selfcraft.Core.Help.Lexicon.ItemPageId(BlockIds.BoardGate));
        await Seconds(0.8);
        Shot("zaun_64_seite");
        s.CloseLexicon();
        await Seconds(0.3);
        server.ClearInventoryForTest("Probe");
    }

    /// <summary>
    /// Kurz: ein Pferch mit Tieren und Doppeltor, davor der Mitspieler „Bernd“ mit Zaun und Tor in der Hand, dann im Gepäck die Suche nach „zaun“, eine Seite,
    /// deren Text das Ding erklärt (Futtertrog), und eine mit einem Fundort in der Welt (Stock).
    /// </summary>
    private async Task FencePen(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        async Task Picture(string name, Vec3d from, Vec3d to, double wait = 0.8)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
            await Seconds(wait);
            Shot(name);
        }

        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -12; x <= 12; x++)
        for (int z = -14; z <= 6; z++)
        {
            (b[P(x, -2, z)], b[P(x, -1, z)]) = (BlockIds.Granite, Soil.Grass(2));
            for (int y = 0; y <= 4; y++) b[P(x, y, z)] = BlockIds.Air;
            if (x is >= -5 and <= 5 && z is >= -11 and <= -4 && (x is -5 or 5 || z is -11 or -4))
                b[P(x, 0, z)] = x == -5 ? BlockIds.BambooFence : x == 5 ? BlockIds.StoneFence : z == -11 ? BlockIds.RoughFence : BlockIds.BoardFence;
        }
        BlockPos left = P(-1, 0, -4), right = P(0, 0, -4);
        (b[left], b[right]) = (GateRules.FenceGate(0, false, item: BlockIds.BoardGate), GateRules.FenceGate(0, false, true, BlockIds.BoardGate));
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => b.All(p => At(p.Key) == p.Value), 10, "der Pferch steht");

        // ---------------- Pferch und Doppeltor ----------------
        var kept = new List<int>();
        foreach (var (kind, x, z) in new[] { (EntityKind.Sheep, -3, -8), (EntityKind.Goat, 0, -9), (EntityKind.Pig, 2, -7), (EntityKind.Chicken, 3, -9), (EntityKind.Chicken, -2, -6) })
            kept.Add(server.SpawnAnimalForTest(kind, 0, V(x, 0, z)));
        await Picture("pferch_01_zu", V(1.5, 0, 0.4), V(0, 0.3, -7), 8);
        int inside = s.Client.Entities.Values.Count(e => e.Kind is EntityKind.Sheep or EntityKind.Goat or EntityKind.Pig or EntityKind.Chicken
            && e.Position.X > feet.X - 5 && e.Position.X < feet.X + 6 && e.Position.Z > feet.Z - 11 && e.Position.Z < feet.Z - 3);
        Note($"{inside} von {kept.Count} Tieren im Pferch");
        if (inside < kept.Count) Fail($"Nur {inside} von {kept.Count} Tieren sind noch im Pferch");
        s.Client.UseBlock(right);
        await Until(() => GateRules.IsOpen(At(left)) && GateRules.IsOpen(At(right)), 2, "beide Flügel gehen auf");
        await Picture("pferch_02_offen", V(1.5, 0, 0.4), V(0, 0.3, -7), 0.5);
        s.Client.UseBlock(left);
        await Until(() => !GateRules.IsOpen(At(left)) && !GateRules.IsOpen(At(right)), 2, "beide Flügel gehen zu");
        await Picture("pferch_03_wieder_zu", V(1.5, 0, 0.4), V(0, 0.3, -7), 0.5);

        // ---------------- Zaun und Tor in der Hand eines Mitspielers ----------------
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            void PollBernd() => bernd.Poll(_ => { });
            GetTree().ProcessFrame += PollBernd;
            try
            {
                await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
                Vec3d spot = V(0, 0, 0), from = bernd.StartPosition;
                for (int k = 1; k <= 20; k++)
                {
                    bernd.SendMove(from + (spot - from) * (k / 20.0), MathF.PI, 0); // Blick nach +Z, zur Kamera
                    await Seconds(0.05);
                }
                bernd.SelectSlot(0);
                foreach (var (name, id) in new[] { ("bretterzaun", BlockIds.BoardFence), ("brettertor", BlockIds.BoardGate), ("eisenzaun", BlockIds.IronFence), ("steinzaun", BlockIds.StoneFence) })
                {
                    server.SetSlotForTest("Bernd", 0, new ItemStack(id, 8));
                    await Until(() => s.Others.HeldShown(bernd.PlayerId).Main == id, 3, $"Bernd zeigt {name}");
                    await Picture($"pferch_1_mitspieler_{name}_vorn", V(-0.5, 0, 2.4), V(0, 1, 0));
                    await Picture($"pferch_2_mitspieler_{name}_seite", V(-2.2, 0, 0.9), V(0, 1, 0.2));
                }
            }
            finally
            {
                GetTree().ProcessFrame -= PollBernd;
            }
        }
        await Until(() => s.Others.Count == 0, 5, "Bernd ist gegangen");
        foreach (int id in kept) server.RemoveCreatureForTest(id);

        // ---------------- Gepäck ----------------
        s.SetInventoryOpen(true);
        foreach (var (name, search, id) in new[] { ("zaun", "zaun", BlockIds.BoardFence), ("trog", "trog", BlockIds.Trough), ("stock", "stock", ItemIds.Stick) })
        {
            s.InventoryScreen.SetSearch(search);
            s.InventoryScreen.ShowRecipeOf(id);
            await Seconds(0.8);
            Shot($"pferch_3_gepaeck_{name}");
        }
        s.InventoryScreen.SetSearch("");
        s.InventoryScreen.ShowRecipeOf(0);
        s.SetInventoryOpen(false);
        await Seconds(0.3);
    }
}
