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

/// <summary>Schaustücke des Pakets Joinery: geschälte Stämme, alte Bretter, Kerzenbund, Netze, Vitrine, Gitter, Farne, Stocklage und Pfähle.</summary>
public partial class Probe
{
    private async Task JoineryLook(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos().Offset(0, 8, 0); // hoch genug, dass nichts in die Bilder ragt

        async Task Clear()
        {
            server.SetBlocks([.. from x in Enumerable.Range(-10, 21) from z in Enumerable.Range(-9, 17) from up in Enumerable.Range(-1, 7)
                select (feet.Offset(x, up, z), up < 0 ? BlockIds.Granite : BlockIds.Air)]);
            await Seconds(0.6);
        }
        await Clear();
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 6.5);
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.2;
        await Seconds(1.0);

        Vec3d At(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        async Task Look(Vec3d from, Vec3d to, string name, float fov = 50, double settle = 0.5)
        {
            s.Hud.Visible = false;
            await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), name, fov, settle);
            s.Hud.Visible = true;
        }
        async Task Put(params (BlockPos At, ushort Id)[] blocks)
        {
            server.SetBlocks(blocks);
            await Until(() => blocks.All(b => s.Client.World.GetBlock(b.At) == b.Id), 8, "alles steht da");
            await Seconds(0.8);
        }

        // ---- geschälte Stämme: stehend hinten, liegend davor ----
        var peeled = LaidLogs.PeeledItems;
        await Put([.. peeled.SelectMany((id, i) => new[]
        {
            (feet.Offset(-6 + i, 0, -3), id), (feet.Offset(-6 + i, 1, -3), id), (feet.Offset(-6 + i, 0, -1), LaidLogs.Laid(id, LaidLogs.AlongZ)),
        })]);
        await Look(At(-0.5, 3.6, 6.5), At(-0.5, 0.5, -2), "stamm_alle", 52);
        await Look(At(-4, 2.0, 1.6), At(-4, 0.6, -2), "stamm_links", 55);
        await Look(At(2.5, 2.0, 1.6), At(2.5, 0.6, -2), "stamm_rechts", 55);
        await Clear();

        // ---- alte und verbrannte Bretter neben Eichenbrettern ----
        ushort[] planks =
        [
            BlockIds.Planks, JoineryIds.AgedPlanks, JoineryIds.VeryAgedPlanks, JoineryIds.ScorchedNarrowPlanks, JoineryIds.CharredNarrowPlanks,
            JoineryIds.BlackenedPlanks, JoineryIds.CharredPlanks,
        ];
        await Put([.. from i in Enumerable.Range(0, planks.Length) from x in Enumerable.Range(0, 2) from up in Enumerable.Range(0, 2)
            select (feet.Offset(-7 + i * 2 + x, up, -2), planks[i])]);
        await Look(At(-0.5, 1.6, 8), At(-0.5, 1.0, -2), "bretter_alle", 52);
        await Look(At(-4.5, 1.4, 2.0), At(-4.5, 1.0, -2), "bretter_alt", 55);
        await Look(At(2.5, 1.4, 2.0), At(2.5, 1.0, -2), "bretter_verbrannt", 55);
        await Clear();

        // ---- Kerzen: eine bis neun ----
        var candles = Enumerable.Range(1, 9).Select(n => (feet.Offset(-5 + n, 0, -1 - (n % 2)), Lamps.Bunch(n))).ToArray();
        await Put(candles);
        await Look(At(0, 2.4, 2.6), At(0, 0.1, -1.4), "kerzen_alle", 52);
        await Look(At(-2.6, 1.0, 0.8), At(-2.6, 0.15, -1.5), "kerzen_wenige", 42);
        await Look(At(2.6, 1.0, 0.8), At(2.6, 0.15, -1.5), "kerzen_viele", 42);
        s.Client.SendChat("/zeit 0");
        await Seconds(2.5);
        await Look(At(0, 3.0, 3.4), At(0, 0.1, -1.4), "kerzen_nacht", 55, 1.0);
        s.Client.SendChat("/zeit 11");
        await Clear();

        // ---- Spinnennetze in einer Ecke ----
        await Put([.. from x in Enumerable.Range(-3, 7) from up in Enumerable.Range(0, 3) select (feet.Offset(x, up, -4), BlockIds.Granite)]);
        await Put([.. from z in Enumerable.Range(-3, 3) from up in Enumerable.Range(0, 3) select (feet.Offset(-3, up, z), BlockIds.Granite)]);
        await Put((feet.Offset(-2, 2, -3), JoineryIds.Cobweb), (feet.Offset(-2, 1, -3), JoineryIds.Cobweb), (feet.Offset(-1, 2, -3), JoineryIds.Cobweb),
            (feet.Offset(1, 0, -3), JoineryIds.Cobweb), (feet.Offset(2, 1, -3), JoineryIds.Cobweb));
        await Look(At(1.0, 1.8, 1.8), At(-0.8, 1.2, -3), "netz_ecke", 55);
        await Look(At(-1.0, 2.0, -0.8), At(-2, 1.9, -3), "netz_nah", 50);
        await Clear();

        // ---- hohe Vitrinen in vier Richtungen, daneben die flache ----
        var cases = Enumerable.Range(0, 4).Select(f => (At: feet.Offset(-3 + f * 2, 0, -2), Id: (ushort)(JoineryIds.TallCase + f))).ToArray();
        await Put([.. cases.Select(c => (c.At, c.Id))]);
        ItemStack[] shown = [new(ItemIds.Flint, 1), new(Metals.Ingot(Metal.Copper), 1), new(BlockIds.Flower0, 1), new(ItemIds.Bone, 1)];
        server.HoldForTest(() =>
        {
            foreach (var c in cases)
                for (int k = 0; k < shown.Length; k++) server.PutInContainerForTest(c.At, k, shown[k]);
        });
        await Seconds(1.0);
        await Look(At(0, 1.9, 2.8), At(0, 0.4, -2), "vitrine_vier", 50);
        await Look(At(-3, 1.4, -0.3), At(-3, 0.45, -2), "vitrine_nah_0", 45);
        await Look(At(1, 1.4, -0.3), At(1, 0.45, -2), "vitrine_nah_2", 45);
        await Look(At(2.2, 1.3, -0.6), At(1.2, 0.5, -2), "vitrine_schraeg", 45);
        await Clear();

        // ---- Gittertür und Gitterfalltür, daneben die eiserne Tür ----
        (BlockPos, ushort)[] Door(int x, ushort baseId, bool open) =>
            [(feet.Offset(x, 0, -2), Doors.Make(baseId, 0, open, false)), (feet.Offset(x, 1, -2), Doors.Make(baseId, 0, open, true))];
        await Put([.. Door(-4, BlockIds.IronDoor, false), .. Door(-2, JoineryIds.BarDoor, false), .. Door(0, JoineryIds.BarDoor, true),
            (feet.Offset(2, 0, -2), Core.World.Gates.Hatch(JoineryIds.BarHatch, 0, false, false)), (feet.Offset(4, 0, -2), Core.World.Gates.Hatch(JoineryIds.BarHatch, 0, true, false)),
            (feet.Offset(3, 0, -2), Core.World.Gates.Hatch(JoineryIds.BarHatch, 1, false, false))]);
        await Look(At(0, 2.3, 3.0), At(0, 0.6, -2), "gitter_alle", 55);
        await Look(At(-1.3, 1.5, 0.8), At(-1.6, 0.9, -2), "gitter_tuer", 50);
        await Look(At(3, 1.4, 0.2), At(3, 0.1, -2), "gitter_klappe", 45);
        await Clear();

        // ---- Farne auf Gras und im Topf ----
        ushort[] ferns = [BlockIds.Fern, JoineryIds.CinnamonFern, JoineryIds.DeerFern, JoineryIds.HartsTongue];
        await Put([.. from x in Enumerable.Range(-6, 13) from z in Enumerable.Range(-4, 4) select (feet.Offset(x, -1, z), BlockIds.Grass)]);
        await Put([.. ferns.SelectMany((f, i) => new[] { (feet.Offset(-4 + i * 2, 0, -3), f), (feet.Offset(-4 + i * 2, 0, -1), f) })]);
        await Look(At(-1, 2.0, 2.4), At(-1, 0.3, -2), "farne_alle", 55);
        await Look(At(-4, 1.0, 0.6), At(-4, 0.3, -1), "farn_adler", 45);
        await Look(At(-2, 1.0, 0.6), At(-2, 0.3, -1), "farn_zimt", 45);
        await Look(At(0, 1.0, 0.6), At(0, 0.3, -1), "farn_hirsch", 45);
        await Look(At(2, 1.0, 0.6), At(2, 0.3, -1), "farn_zunge", 45);
        await Clear();

        // ---- Stocklage und angespitzte Pfähle ----
        var sticks = Enumerable.Range(0, 3).SelectMany(x => new[] { (feet.Offset(-5 + x, 0, -3), JoineryIds.StickLayer), (feet.Offset(-5 + x, 0, -2), JoineryIds.StickLayer) });
        var stakes = Enumerable.Range(0, 4).Select(x => (feet.Offset(0 + x, 0, -2), (ushort)(JoineryIds.Stakes + 2)));
        await Put([.. sticks, .. stakes, (feet.Offset(-1, 0, -1), (ushort)(JoineryIds.StickLayer + 1)), (feet.Offset(5, 0, -2), (ushort)(JoineryIds.Stakes + 1))]);
        await Look(At(0, 2.2, 3.0), At(0, 0.3, -2), "pfahl_alle", 55);
        await Look(At(-3.4, 1.7, 0.4), At(-4, 0.05, -2.4), "stocklage", 48);
        await Look(At(3.6, 1.5, 0.4), At(1.5, 0.3, -2), "pfaehle_nah", 50);
        await Look(At(5.6, 1.0, -2), At(1.5, 0.4, -2), "pfaehle_seite", 45);
        await Clear();

        // ---- im Fach und in der Hand ----
        ushort[] held =
        [
            JoineryIds.TallCase, JoineryIds.BarDoor, JoineryIds.BarHatch, JoineryIds.Cobweb, JoineryIds.CinnamonFern, JoineryIds.DeerFern,
            JoineryIds.HartsTongue, JoineryIds.StickLayer, JoineryIds.Stakes, JoineryIds.CharredPlanks, JoineryIds.AgedPlanks, LaidLogs.PeeledItems[2],
        ];
        server.ClearInventoryForTest("Probe");
        ushort[] pack = [.. held, .. LaidLogs.PeeledItems, BlockIds.Fern, BlockIds.BarrelCactus, Lamps.Candle, JoineryIds.VeryAgedPlanks,
            JoineryIds.ScorchedNarrowPlanks, JoineryIds.CharredNarrowPlanks, JoineryIds.BlackenedPlanks];
        var slots = pack.Distinct().ToArray();
        for (int i = 0; i < slots.Length && i < 40; i++) // zwischen Schnellleiste und Gepäck liegen die vier Taschenfächer
            server.SetSlotForTest("Probe", i < Inventory.HotbarSize ? i : i + Inventory.BagSlots, new ItemStack(slots[i], 1));
        await Seconds(0.8);
        s.SetInventoryOpen(true);
        await Seconds(1.2);
        Shot("fach");
        s.SetInventoryOpen(false);
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.1;
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < held.Length; i++)
        {
            await Holding(s, new ItemStack(held[i], 1), 0, 0.7);
            Shot($"hand_{i:00}");
        }
        server.ClearInventoryForTest("Probe");
        Note("Schaustücke fertig");
    }
}
