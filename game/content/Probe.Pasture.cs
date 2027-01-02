using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;
using Ids = Selfcraft.Core.Content.Animals.PastureIds;

namespace Selfcraft.Game;

/// <summary>Probelauf der Draht- und Weidezäune (Content/Animals/Pasture): alle Arten eben, am Hang, mit Ecken und Toren („ZaunBilder“), Geräte, Schild, Gegenstände und Tiere („ZaunStrom“).</summary>
public partial class Probe
{
    private void PastureSteps(List<(string Step, Func<GameSession, Task> Run)> steps)
    {
        steps.Add(("ZaunBilder", PastureLooks));
        steps.Add(("ZaunStrom", PastureLife));
        steps.Add(("ZaunBuch", PastureBook));
    }

    private async Task PastureLooks(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 14, 14, 16);
        Vector3 Local(double x, double y, double z) => s.Renderer.ToLocal(new Vec3d(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z));
        foreach (var (wire, steel, name) in new[]
                 {
                     (WireKind.Plain, false, "draht"), (WireKind.Mesh, true, "maschen"), (WireKind.Barbed, false, "stachel"), (WireKind.Strand, false, "litze"),
                     (WireKind.Plain, true, "draht_stahl"), (WireKind.Mesh, false, "maschen_holz"), (WireKind.Barbed, true, "stachel_stahl"), (WireKind.Strand, true, "litze_stahl"),
                 })
        {
            ushort fence = Ids.Fence(wire, steel), gate = Ids.Gate(wire, steel);
            var stage = new List<(BlockPos, ushort)>();
            for (int x = -8; x <= 8; x++)
            for (int z = 0; z <= 9; z++)
            for (int y = 0; y <= 5; y++) stage.Add((feet.Offset(x, y, z), BlockIds.Air));
            void Put(int x, int y, int z, ushort id) => stage.Add((feet.Offset(x, y, z), id));
            // vorn eine Reihe mit Tor und Ecke, rechts hinauf über drei Stufen
            for (int x = -7; x <= 1; x++) Put(x, 0, 4, x == -3 ? Core.World.Gates.FenceGate(0, false, item: gate) : x == 0 ? Core.World.Gates.FenceGate(0, true, item: gate) : fence);
            for (int z = 5; z <= 8; z++) Put(-7, 0, z, fence);
            for (int k = 0; k < 4; k++)
            {
                for (int y = 0; y < k; y++) Put(2 + k, y, 4, y == k - 1 ? Soil.Grass(2) : Soil.Dirt(2));
                for (int y = 0; y < k; y++) for (int z = 5; z <= 6; z++) Put(2 + k, y, z, y == k - 1 ? Soil.Grass(2) : Soil.Dirt(2));
                Put(2 + k, k, 4, fence);
            }
            server.SetBlocks([.. stage]);
            await Until(() => s.Client.World.GetBlock(feet.Offset(5, 3, 4)) == fence, 5, "der Zaun steht");
            s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 9);
            await Seconds(0.8);
            await Closeup(s, () => (Local(-1, 2.6, -3.2), Local(-1, 1, 4)), $"zaun_{name}_1_reihe", 70, 0.8);
            await Closeup(s, () => (Local(-5.3, 1.2, 2.5), Local(-7, 0.6, 4.3)), $"zaun_{name}_2_ecke", 45, 0.5);
            await Closeup(s, () => (Local(-4.4, 0.95, 2.9), Local(-4.5, 0.6, 4)), $"zaun_{name}_3_nah", 50, 0.5);
            await Closeup(s, () => (Local(3.6, 2.6, 0.2), Local(3.6, 1.9, 4)), $"zaun_{name}_4_hang", 60, 0.5);
            await Closeup(s, () => (Local(-3, 1.3, 2.3), Local(-3, 0.6, 4)), $"zaun_{name}_5_tor", 50, 0.5);
            await Closeup(s, () => (Local(-0.6, 1.5, 1.9), Local(0, 0.5, 4)), $"zaun_{name}_6_tor_offen", 55, 0.5);
            if (wire == WireKind.Strand) await Closeup(s, () => (Local(0.3, 0.9, 2.9), Local(-0.3, 0.3, 4)), $"zaun_{name}_7_griff_liegt", 45, 0.5);
        }
    }

    /// <summary>Das Nachschlagewerk, groß und bei 1280 × 720.</summary>
    private async Task PastureBook(GameSession s)
    {
        var window = s.GetWindow();
        var old = window.Size;
        foreach (var (size, name) in new[] { (old, "gross"), (new Vector2I(1280, 720), "1280") })
        {
            window.Size = size;
            await Seconds(0.5);
            foreach (string page in new[] { "guide:drahtzaun", "guide:weidezaun" })
            {
                s.OpenLexicon(page);
                await Seconds(1.2);
                Shot($"buch_{name}_{page[6..]}");
                if (s.LexiconScreen.ScrollForProbe(620)) { await Seconds(0.3); Shot($"buch_{name}_{page[6..]}_2"); }
            }
            s.CloseLexicon();
        }
        window.Size = old;
        await Seconds(0.3);
    }

    private async Task PastureLife(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 14, 14, 16);
        Vector3 Local(double x, double y, double z) => s.Renderer.ToLocal(new Vec3d(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z));
        ushort strand = Ids.Fence(WireKind.Strand, false), signed = Ids.WithSign(strand, true);
        var stage = new List<(BlockPos, ushort)>();
        void Put(int x, int y, int z, ushort id) => stage.Add((feet.Offset(x, y, z), id));
        for (int x = -4; x <= 4; x++) foreach (int z in new[] { 2, 9 }) Put(x, 0, z, x == 1 && z == 2 ? signed : x == 3 && z == 2 ? Core.World.Gates.FenceGate(0, false, item: Ids.Gate(WireKind.Strand, false)) : strand);
        for (int z = 3; z <= 8; z++) foreach (int x in new[] { -4, 4 }) Put(x, 0, z, strand);
        Put(-2, 0, 1, (ushort)(Ids.Energizer + 2));
        Put(-3, 0, 1, BlockIds.Battery);
        Put(0, 0, 1, (ushort)(Ids.SolarEnergizer + 2));
        Put(5, 0, 1, Ids.SolarEnergizer); // allein
        Put(6, 0, 1, (ushort)(Ids.Energizer + 1));
        server.SetBlocks([.. stage]);
        server.SetBatteryForTest(feet.Offset(-3, 0, 1), 1);
        await Until(() => Modern.IsOn(s.Client.World.GetBlock(feet.Offset(-2, 0, 1))) && Modern.IsOn(s.Client.World.GetBlock(feet.Offset(0, 0, 1))), 8, "beide Geräte ticken");
        s.Player.Body.Position = new Vec3d(feet.X + 0.5 - 7, feet.Y, feet.Z - 8);
        await Seconds(0.5);
        await Closeup(s, () => (Local(-1, 2.2, -2.6), Local(-0.5, 0.7, 3)), "strom_1_weide", 70, 0.6);
        await Closeup(s, () => (Local(-1.6, 1.1, -0.4), Local(-2, 0.55, 1.2)), "strom_2_geraet", 45, 0.4);
        await Closeup(s, () => (Local(0.5, 1.5, -0.5), Local(0, 0.6, 1.2)), "strom_3_solar", 45, 0.4);
        await Closeup(s, () => (Local(-1.1, 1.2, 2.9), Local(-2, 0.5, 1)), "strom_4_geraet_hinten", 50, 0.4);
        await Closeup(s, () => (Local(1, 0.95, 0.7), Local(1, 0.65, 2)), "strom_5_schild", 45, 0.4);
        await Closeup(s, () => (Local(3, 1.1, 0.5), Local(3, 0.6, 2)), "strom_6_griff", 50, 0.4);
        await Closeup(s, () => (Local(5.7, 1.3, -0.9), Local(5.6, 0.5, 1)), "strom_7_einzeln", 50, 0.4);
        // alle vier Richtungen, von vorn
        server.SetBlocks([.. Enumerable.Range(0, 4).SelectMany(d => new[] { (feet.Offset(-9 + d * 2, 0, -3), (ushort)(Ids.Energizer + d)), (feet.Offset(-9 + d * 2, 0, -5), (ushort)(Ids.SolarEnergizer + 4 + d)) })]);
        await Seconds(0.8);
        foreach (var (d, x, z) in new[] { (0, 0.0, 1.5), (1, -1.5, 0.0), (2, 0.0, -1.5), (3, 1.5, 0.0) })
            await Closeup(s, () => (Local(-9 + d * 2 + x, 1.1, -3 + z), Local(-9 + d * 2, 0.6, -3)), $"strom_7_richtung_{d}", 50, 0.3);

        // eine Kuh läuft an die Litze und lernt daraus
        int cow = server.SpawnAnimalForTest(EntityKind.Cattle, Livestock.Female, new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 5.5), 3, 0, 0);
        await Until(() => s.Client.Entities.ContainsKey(cow), 5, "die Kuh");
        for (int go = 0; go < 30 && server.LessonForTest(cow) < 0.4; go++)
        {
            server.PanicForTest([(cow, server.PositionForTest(cow)!.Value + new Vec3d(-1, 0, 0))]);
            await Seconds(0.4);
        }
        Note($"Kuh am Weidezaun: gelernt {server.LessonForTest(cow):0.00}");
        if (server.LessonForTest(cow) < 0.4) Fail("die Kuh hat keinen Schlag bekommen");
        await Closeup(s, () => (Local(0, 3.2, -2.5), Local(1.5, 0.7, 5)), "strom_8_kuh", 65, 1);

        // mit echten Klicks: ablesen und das Schild anhängen
        async Task Hand(ItemStack stack)
        {
            server.SetSlotForTest("Probe", 0, stack);
            await Until(() => stack.IsEmpty ? s.Client.Inventory[0].IsEmpty : s.Client.Inventory[0].Id == stack.Id, 4, "im Fach");
            s.Client.SelectSlot(0);
            await Seconds(0.3);
        }
        s.Player.Body.Position = new Vec3d(feet.X + 0.5 - 1, feet.Y, feet.Z - 1);
        await Hand(new ItemStack(Ids.Sign, 3));
        await Seconds(0.5);
        LookAt(s, new Vec3d(feet.X + 0.5 - 1, feet.Y + 0.75, feet.Z + 2.5));
        await Seconds(0.3);
        await Click();
        await Until(() => s.Client.World.GetBlock(feet.Offset(-1, 0, 2)) == signed, 4, "das Schild hängt");
        LookAt(s, new Vec3d(feet.X + 0.5 - 2, feet.Y + 0.5, feet.Z + 1.45));
        await Seconds(0.3);
        await Click();
        await Seconds(0.6);
        Shot("strom_9_ablesen");
        foreach (var (item, name) in new[] { (Ids.BarbedWire, "stacheldraht"), (Ids.MeshRoll, "maschendraht"), (Ids.Fence(WireKind.Mesh, true), "zaun"), (Ids.SolarEnergizer, "solar"), (Ids.Sign, "schild") })
        {
            await Hand(new ItemStack(item, 1));
            LookAt(s, new Vec3d(feet.X - 8, feet.Y + 1.2, feet.Z - 4));
            await Seconds(0.6);
            Shot($"hand_{name}");
        }
        server.RemoveCreaturesNearForTest(feet.Center, 60);
        ushort[] things = [Ids.Wire, Ids.MeshRoll, Ids.BarbedWire, Ids.Tape, Ids.Knob, Ids.Sign, .. Ids.FenceItems, .. Ids.GateItems, Ids.Energizer, Ids.SolarEnergizer];
        await FormsGround(s, "zaun_boden", things);
        await Icons(s, "zaun_symbole", things);
    }
}
