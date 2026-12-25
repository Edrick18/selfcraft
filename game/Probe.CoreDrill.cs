using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Handbohrer: mit der Maus hingestellt, Bohrkopf eingesetzt, gedreht (die Stange dreht sich und sinkt), der Kern wächst in der Kiste und
/// stimmt mit dem Boden überein, das Kernfenster, Mitnehmen und Ansehen in der Hand.
/// </summary>
public partial class Probe
{
    private async Task CoreDrill(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        var foot = feet.Offset(0, 0, -3);

        void Turn(Vec3d to)
        {
            var from = s.Player.WorldPosition;
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
        }
        async Task Look(Vec3d from, Vec3d to, double wait = 0.6)
        {
            s.Player.Teleport(from);
            await Seconds(0.15);
            Turn(to);
            await Seconds(wait);
        }
        async Task Click(double seconds = 0.08)
        {
            RightMouse(true);
            await Seconds(seconds);
            RightMouse(false);
            await Seconds(0.25);
        }

        // Wiese und darunter ein Boden, in dem alles vorkommt; so weiß der Lauf, was der Kern zeigen muss
        ushort dirt = Soil.Dirt(Soil.DefaultTier);
        ushort[] ground =
        [
            Soil.Grass(2), dirt, dirt, BlockIds.Gravel, BlockIds.Sandstone, BlockIds.Sandstone, BlockIds.Sandstone, BlockIds.Stone, BlockIds.Stone, BlockIds.CoalOre, BlockIds.CoalOre,
            BlockIds.Stone, BlockIds.Air, BlockIds.Air, BlockIds.Air, BlockIds.Slate, BlockIds.Slate, BlockIds.IronOre, BlockIds.IronOre, BlockIds.Slate, BlockIds.Granite, BlockIds.Water,
            BlockIds.Granite, BlockIds.Granite,
        ];
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -9; x <= 9; x++)
        for (int z = -12; z <= 9; z++)
        {
            b[feet.Offset(x, -1, z)] = Soil.Grass(2);
            for (int y = 0; y <= 6; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
        }
        for (int x = -1; x <= 1; x++)
        for (int z = -1; z <= 1; z++)
        for (int i = 0; i < ground.Length; i++)
            b[foot.Offset(x, -1 - i, z)] = ground[i] == BlockIds.Air && (x, z) != (0, 0) ? BlockIds.Stone : ground[i];
        server.SetBlocks([.. b.Select(x => (x.Key, x.Value))]);
        await Until(() => s.Client.World.GetBlock(foot.Offset(0, -18, 0)) == BlockIds.IronOre, 10, "der Boden liegt");

        // ---------------- Hinstellen, Kopf einsetzen ----------------
        await Look(Spot(feet, 0, 0, -0.6), foot.Center + new Vec3d(0, -0.5, 0));
        await HandTo(s, 0, new ItemStack(BlockIds.CoreDrill, 1));
        s.Client.SelectSlot(0);
        await Seconds(0.8);
        Shot("bohrer_01_in_der_hand");
        await Click();
        await Until(() => s.Client.World.GetBlock(foot) is var id && Prospecting.IsDrill(id) && s.Client.Drills.ContainsKey(foot), 4, "der Handbohrer steht");
        if (!Prospecting.IsDrillTop(s.Client.World.GetBlock(foot.Offset(0, 1, 0)))) Fail("Die obere Hälfte fehlt");
        Note("Blickziel leer: " + s.Hud.LookAtText);
        await Look(Spot(foot, 1.35, 0, 1.75), foot.Center + new Vec3d(0, 0.3, 0));
        Shot("bohrer_02_leer");
        await HandTo(s, 0, new ItemStack(ItemIds.IronDrillBit, 1));
        await Seconds(0.6);
        Shot("bohrer_03_bohrkopf_in_der_hand");
        await Click();
        await Until(() => s.Client.Drills[foot].Bit == ItemIds.IronDrillBit, 3, "der Bohrkopf steckt");
        await HandTo(s, 0, new ItemStack(ItemIds.DrillRod, 2));
        await Seconds(0.6);
        Shot("bohrer_04_stange_in_der_hand");
        await Click();
        await Until(() => s.Client.Drills[foot].Rods == 1, 3, "die Verlängerungsstange steckt");
        server.ClearInventoryForTest("Probe");
        await Seconds(0.8);
        Shot("bohrer_05_bereit");

        // ---------------- Drehen ----------------
        RightMouse(true);
        await Seconds(0.75);
        if (s.Player.DrillingAt != foot) Fail("Halten der rechten Maustaste dreht nicht");
        var first = s.DrillView.PoseAt(foot);
        Shot("bohrer_06_drehen");
        await Seconds(0.3);
        var second = s.DrillView.PoseAt(foot);
        Note($"Drehung {first?.Angle:0.00} → {second?.Angle:0.00}, Griff {first?.Drop:0.0} → {second?.Drop:0.0} Bildpunkte tief");
        if (first is null || second is null || first.Value.Angle == second.Value.Angle) Fail("Die Stange dreht sich nicht");
        await Until(() => s.Client.Drills[foot].Layers.Length >= 6, 14, "sechs Schichten");
        Shot("bohrer_07_sechs_schichten");
        RightMouse(false);
        await Seconds(0.5);
        int rest = s.Client.Drills[foot].Layers.Length;
        await Seconds(1.2);
        if (s.Client.Drills[foot].Layers.Length != rest) Fail("Nach dem Loslassen bohrt er weiter");
        var begin = DateTime.UtcNow;
        RightMouse(true);
        await Until(() => s.Client.Drills[foot].Layers.Length >= ground.Length, 60, "das Loch ist 24 Blöcke tief");
        Note($"{ground.Length - rest} Schichten in {(DateTime.UtcNow - begin).TotalSeconds:0.0} s, Tempo {Engine.GetFramesPerSecond():0} Bilder je Sekunde");
        RightMouse(false);
        await Seconds(0.4);
        Note("Blickziel am Ende: " + s.Hud.LookAtText);
        var got = s.Client.Drills[foot].Layers;
        for (int i = 0; i < ground.Length; i++)
            if (got[i] != Prospecting.LayerOf(ground[i])) Fail($"Schicht {i + 1}: {got[i]} statt {ground[i]}");

        // ---------------- Kern in der Kiste ----------------
        await Look(Spot(foot, 0.75, 0, 1.5), foot.Center + new Vec3d(0, -0.3, 0.2), 1.2);
        Shot("bohrer_08_kern_in_der_kiste");
        await Look(Spot(foot, 0, 0, 1.15), foot.Center + new Vec3d(0, -0.42, 0.3), 0.8);
        Shot("bohrer_09_kern_nah");
        await Look(Spot(foot, -1.5, 0, -1.3), foot.Center + new Vec3d(0, 0.1, 0), 0.8);
        Shot("bohrer_10_von_hinten");

        // ---------------- Kernfenster ----------------
        await Look(Spot(foot, 0.3, 0, 1.8), foot.Center);
        await Click();
        await Until(() => s.CoreScreen.IsOpen, 3, "kurzer Klick zeigt den Kern");
        await Seconds(0.6);
        Shot("bohrer_11_kernfenster");
        s.CoreScreen.Take();
        await Until(() => s.Client.Inventory[0].Id == ItemIds.DrillCore, 3, "Bohrkern mitgenommen");
        if (s.Client.CoreAt(foot) is not null) Fail("Der Kern liegt noch in der Kiste");
        Note("Bohrkern: " + ItemRegistry.Describe(s.Client.Inventory[0]));
        await Look(Spot(foot, 1.35, 0, 1.75), foot.Center + new Vec3d(0, 0.3, 0), 0.9);
        Shot("bohrer_12_kern_in_der_hand");
        s.Player.Body.Pitch = 0.6; // in den Himmel: dort öffnet der Klick nichts anderes
        await Seconds(0.3);
        await Click();
        await Until(() => s.CoreScreen.IsOpen && s.CoreScreen.Core is { } c && c.Layers.SequenceEqual(got), 3, "der Bohrkern in der Hand zeigt denselben Kern");
        await Tap(Key.Escape);
        await Seconds(0.3);
        if (s.CoreScreen.IsOpen) Fail("Esc schließt das Kernfenster nicht");

        // ---------------- Tiefes Loch im Stollen ----------------
        var deep = foot.Offset(4, 0, 0);
        server.SetDrillForTest(deep, 1, new ItemStack(ItemIds.SteelDrillBit, 1), Prospecting.MaxRods, 0);
        await Look(Spot(deep, 1.9, 0, 1.5), deep.Center + new Vec3d(0, 0.3, 0), 1);
        Shot("bohrer_13_vier_stangen");
        server.SetDrillForTest(deep, 1, new ItemStack(ItemIds.SteelDrillBit, 1), Prospecting.MaxRods, Prospecting.MaxDrillReach);
        await Until(() => s.Client.Drills[deep].Layers.Length == Prospecting.MaxDrillReach, 3, $"ein Loch von {Prospecting.MaxDrillReach} Blöcken");
        server.ClearInventoryForTest("Probe");
        await Seconds(0.6);
        s.ShowCore(s.Client.CoreAt(deep)!, deep);
        await Seconds(0.6);
        Shot("bohrer_14_langer_kern");
        s.CoreScreen.RequestClose();
        await Seconds(0.3);
        await Look(Spot(deep, 0.2, 0, 0.95), deep.Center + new Vec3d(-0.2, -0.45, 0), 0.8);
        Shot("bohrer_15_volle_kiste");

        // ---------------- Lexikon ----------------
        s.OpenLexicon("guide:bohrkern");
        await Seconds(0.8);
        Shot("bohrer_16_lexikon");
        s.CloseLexicon();
        MouseCapture.Capture();
        await Seconds(0.3);

        // Abbauen: Kopf und Stange fallen zu Boden, wer hingeht, hebt sie auf. Die Probewelt bleibt von Lauf zu Lauf stehen, darum vorher das Gepäck leeren.
        await Look(Spot(foot, 0.3, 0, 1.8), foot.Center);
        server.ClearInventoryForTest("Probe");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.DrillRod) == 0, 3, "leeres Gepäck");
        s.Client.RequestBreak(foot);
        await Until(() => s.Client.World.GetBlock(foot.Offset(0, 1, 0)) == BlockIds.Air && !s.Client.Drills.ContainsKey(foot), 3, "der Bohrer ist abgebaut");
        s.Player.Teleport(Spot(foot, 0, 0, 0));
        await Until(() => new[] { BlockIds.CoreDrill, ItemIds.IronDrillBit, ItemIds.DrillRod }.All(id => s.Client.Inventory.CountOf(id) == 1), 6, "Bohrer, Kopf und Stange sind zurück");
        server.ClearInventoryForTest("Probe");
        server.SetDrillForTest(deep, 1, ItemStack.Empty, 0, 0);
        server.SetBlocks([(deep, BlockIds.Air), (deep.Offset(0, 1, 0), BlockIds.Air)]);
        await Look(Spot(feet, 0, 0, 0), Spot(feet, 0, 1.6, -5));
    }
}
