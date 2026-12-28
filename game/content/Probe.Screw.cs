using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Forage;
using Selfcraft.Core.Content.Thrown;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Probelauf (Schritt „Schraube“): Archimedische Schraube beim Fördern, die neuen Pfeile und Stinkköder, das Lexikon.</summary>
public partial class Probe
{
    private async Task ScrewLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 9, 6, 18);
        BlockPos At(int side, int up, int ahead) => feet.Offset(side, up, ahead);
        Vec3d Spot(double side, double ahead, double up) => new(feet.X + 0.5 + side, feet.Y + up, feet.Z + 0.5 + ahead);
        async Task Near(string name, Vec3d from, Vec3d to, float fov = 50) =>
            await Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), name, fov, 0.6);

        // Turm: Truhe, gerade Schraube, Schraube mit Anschluss nach Osten an eine Truhe, die Kraft von oben
        ushort east = (ushort)(ScrewLift.Ported + 1);
        server.SetBlocks((At(0, 0, 6), BlockIds.Chest), (At(0, 1, 6), ScrewLift.Straight), (At(0, 2, 6), east), (At(1, 0, 6), BlockIds.Stone),
            (At(1, 1, 6), BlockIds.Stone), (At(1, 2, 6), BlockIds.Chest), (At(0, 3, 6), PowerNet.Gear(3, 4)), (At(0, 3, 7), Rotors.Make(RotorKind.WindSmall, 1, 2)));
        // daneben alle fünf Formen einzeln
        server.SetBlocks((At(-7, 0, 4), ScrewLift.Straight), (At(-6, 0, 4), ScrewLift.Ported), (At(-5, 0, 4), east),
            (At(-4, 0, 4), (ushort)(ScrewLift.Ported + 2)), (At(-3, 0, 4), (ushort)(ScrewLift.Ported + 3)));
        await Until(() => s.Client.World.GetBlock(At(-3, 0, 4)) == ScrewLift.Ported + 3, 5, "die Schrauben stehen");
        server.PutInContainerForTest(At(0, 0, 6), 0, new ItemStack(ItemIds.Flint, 40));
        s.Hud.Visible = false;
        s.Player.Body.Position = Spot(0, 0, 0);
        await Seconds(3);
        await Near("7401_schraubenturm", Spot(2.6, 1.6, 3.2), Spot(0.3, 6, 1.8), 62);
        await Near("7402_schraubenturm_vorn", Spot(0.4, 2.8, 2.0), Spot(0.3, 6, 1.6), 55);
        await Near("7403_schraube_nah", Spot(-0.9, 4.6, 2.2), Spot(0, 6, 1.6), 50);
        await Near("7404_schraube_nah_spaeter", Spot(-0.9, 4.6, 2.2), Spot(0, 6, 1.6), 50);
        await Near("7405_formen", Spot(-5, 1.4, 2.2), Spot(-5, 4, 0.4), 62);
        await Near("7406_formen_hinten", Spot(-5, 6.6, 2.0), Spot(-5, 4, 0.4), 62);
        await Until(() => server.ContainerSlotsForTest(At(1, 2, 6)).Any(x => x.Id == ItemIds.Flint), 20, "Feuersteine kommen oben in der Truhe an");

        // Holzwand: beide neuen Pfeile verschießen
        var wall = new List<(BlockPos, ushort)>();
        for (int dx = 3; dx <= 8; dx++)
        for (int up = 0; up <= 3; up++) wall.Add((At(dx, up, 8), BlockIds.Planks));
        server.SetBlocks([.. wall]);
        await Seconds(1);
        s.Hud.Visible = true;
        foreach (var (arrow, side) in new[] { (ThrownItems.CrudeArrow, 4.3), (ThrownItems.BoneArrow, 6.3) })
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.SimpleBow, 1));
            server.SetSlotForTest("Probe", 1, new ItemStack(arrow, 24));
            s.Client.SelectSlot(0);
            s.Player.Body.Position = Spot(side, 3.5, 0);
            await Seconds(0.6);
            for (int i = 0; i < 5; i++)
            {
                LookAt(s, Spot(side - 0.4 + i * 0.2, 7.5, 1.1 + 0.25 * (i % 3)));
                await Seconds(0.2);
                double yaw = s.Player.Body.Yaw, pitch = s.Player.Body.Pitch + 0.02;
                s.Client.Shoot(false, yaw, pitch);
                await Seconds(1.3);
                s.Client.Shoot(true, yaw, pitch);
                await Seconds(0.8);
            }
        }
        s.Hud.Visible = false;
        s.Player.Body.Position = Spot(2, 2, 0);
        await Seconds(0.5);
        await Near("7407_pfeile_in_der_wand", Spot(3.2, 5.6, 2.0), Spot(5.6, 7.6, 1.2), 55);
        // und lose am Boden
        server.DropItemForTest(Spot(2.7, 5, 0.3), new ItemStack(ThrownItems.CrudeArrow, 1));
        server.DropItemForTest(Spot(3.5, 5, 0.3), new ItemStack(ThrownItems.BoneArrow, 1));
        server.DropItemForTest(Spot(4.3, 5, 0.3), new ItemStack(ForageIds.StinkMeat, 1));
        await Seconds(1.5);
        await Near("7408_lose", Spot(3.5, 3.6, 1.2), Spot(3.5, 5, 0.2), 45);
        s.Hud.Visible = true;

        // Gepäck und Hand
        server.ClearInventoryForTest("Probe");
        ushort[] shown =
        [
            ScrewLift.Straight, ScrewLift.Ported, ThrownItems.CrudeArrow, ThrownItems.BoneArrow, ItemIds.FlintArrow, ForageIds.StinkDough, ForageIds.StinkMeat,
            ForageIds.StinkPoultry, ForageIds.StinkBushmeat, ForageIds.StinkFish,
        ];
        for (int i = 0; i < shown.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(shown[i], 8));
        await Until(() => s.Client.Inventory[9].Id == ForageIds.StinkFish, 3, "alles im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(0.8);
        Shot("7409_gepaeck");
        s.SetInventoryOpen(false);
        LookFrom(s, Spot(0, 0, 0), Spot(0, -5, 1.4));
        foreach (var (name, slot) in new[] { ("7410_schraube", 0), ("7411_primitiver_pfeil", 2), ("7412_knochenpfeil", 3), ("7413_stinkkoeder", 6) })
        {
            s.Client.SelectSlot(slot);
            await Seconds(0.8);
            Shot($"{name}_in_der_hand");
        }

        foreach (var (page, name) in new[] { ("guide:foerdern", "7414_lexikon_foerdern"), ("guide:kaese_insekten_bambus", "7415_lexikon_koeder") })
        {
            s.LexiconScreen.Open(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, "Lexikonseite " + page);
            await Seconds(0.6);
            if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
            s.LexiconScreen.ScrollForProbe(100000);
            await Seconds(0.4);
            Shot(name);
            s.LexiconScreen.Close();
        }
        server.ClearInventoryForTest("Probe");
    }
}
