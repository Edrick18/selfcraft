using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Schilde: einen Holzrundschild herstellen und in die Nebenhand nehmen, alle Schilde im Inventar, jeden Werkstoff in Ruhe und beim
/// Blocken (Umschalt), mit der Hellebarde bleibt er unten, ein Angriff von vorn und von hinten, und der Mitspieler mit Schild.
/// </summary>
public partial class Probe
{
    private async Task ShieldBlocking(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        var clear = new List<(BlockPos, ushort)>();
        for (int a = -6; a <= 1; a++)
        for (int sd = -5; sd <= 5; sd++)
        {
            clear.Add((feet.Offset(a, -1, sd), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) clear.Add((feet.Offset(a, up, sd), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        var home = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Position = home;
        s.Player.Body.Yaw = MathF.PI / 2; // nach Westen (−X)
        s.Player.Body.Pitch = -0.1;
        server.ClearInventoryForTest("Probe");
        await Seconds(0.5);

        // Herstellen: Holzrundschild aus Brettern, Stock und Fell
        ushort round = Shields.Of(null, ShieldSize.Round);
        server.SetSlotForTest("Probe", 2, new ItemStack(ItemIds.Board0, 5));
        server.SetSlotForTest("Probe", 3, new ItemStack(ItemIds.Stick, 1));
        server.SetSlotForTest("Probe", 4, new ItemStack(ItemIds.Hide, 2));
        await Until(() => s.Client.Inventory[4].Id == ItemIds.Hide, 3, "Zutaten für den Schild");
        s.SetInventoryOpen(true);
        s.Client.FillRecipe(ItemCatalog.RecipesFor(round).First().Id);
        await Until(() => s.Client.GridRecipe?.Output.Id == round, 3, "Schildrezept eingelegt");
        await Seconds(0.4);
        Shot("170_schild_herstellen");
        s.Client.ClickSlot(SlotArea.Output, 0, 2);
        await Until(() => s.Client.Inventory.CountOf(round) == 1, 3, "Schild hergestellt");
        s.SetInventoryOpen(false);

        // mit X in die Nebenhand, die Anzeige unten zeigt ihn
        int slot = Enumerable.Range(0, s.Client.Inventory.Size).First(i => s.Client.Inventory[i].Id == round);
        if (slot >= Inventory.HotbarSize)
        {
            server.SetSlotForTest("Probe", slot, ItemStack.Empty);
            server.SetSlotForTest("Probe", 1, new ItemStack(round, 1));
            slot = 1;
            await Until(() => s.Client.Inventory[1].Id == round, 3, "Schild in der Schnellleiste");
        }
        s.Client.SelectSlot(slot);
        await Until(() => s.Player.HeldShown == round, 3, "Schild in der Haupthand");
        await Seconds(0.6);
        Shot("171_schild_haupthand");
        s.Client.SwapHands();
        await Until(() => s.Client.OffHand.Id == round && s.Hud.OffHandShows(round), 3, "Schild in der Nebenhand");

        // alle Schilde nebeneinander im Inventar
        server.ClearInventoryForTest("Probe");
        int n = 0;
        foreach (var metal in Shields.Stuffs)
        foreach (var size in Shields.Sizes)
            server.SetSlotForTest("Probe", n++, new ItemStack(Shields.Of(metal, size), 1));
        await Until(() => s.Client.Inventory[n - 1].Id == Shields.Of(Metal.Steel, ShieldSize.Tower), 3, "alle Schilde im Inventar");
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        Shot("172_schilde_inventar");
        s.SetInventoryOpen(false);

        async Task Carry(ushort shield, ushort weapon)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(weapon, 1));
            server.SetSlotForTest("Probe", 1, new ItemStack(shield, 1));
            await Until(() => s.Client.Inventory[0].Id == weapon && s.Client.Inventory[1].Id == shield, 3, "Waffe und Schild im Fach");
            s.Client.SelectSlot(1);
            await Until(() => s.Client.Inventory.Selected == 1, 3, "Fach des Schilds gewählt");
            s.Client.SwapHands();
            await Until(() => s.Client.OffHand.Id == shield, 3, "Schild in der Nebenhand");
            s.Client.SelectSlot(0);
            await Until(() => s.Player.HeldShown == weapon && s.Player.OffShown == shield, 3, "Waffe rechts, Schild links");
        }

        var block = new MoveInput(0, 0, false, false, Sneak: true);
        ushort sword = Metals.Tool(Metal.Iron, MetalTool.Sword);
        (Metal? Metal, ShieldSize Size, string Name)[] shown =
        [
            (null, ShieldSize.Round, "holz_rund"),
            (Metal.Copper, ShieldSize.Buckler, "kupfer_buckler"),
            (Metal.Bronze, ShieldSize.Round, "bronze_rund"),
            (Metal.Iron, ShieldSize.Tower, "eisen_turm"),
            (Metal.Steel, ShieldSize.Round, "stahl_rund"),
        ];
        foreach (var (metal, size, name) in shown)
        {
            await Carry(Shields.Of(metal, size), sword);
            await Seconds(0.6);
            Shot($"173_schild_{name}_ruhe");
            s.Player.ProbeInput = block;
            await Until(() => s.Player.Blocking && s.Player.GuardShown > 0.99f, 3, "Schild zum Blocken gehoben");
            await Seconds(0.3);
            Shot($"174_schild_{name}_blocken");
            s.Player.ProbeInput = null;
            await Until(() => s.Player.GuardShown < 0.01f, 3, "Schild wieder unten");
        }

        // Eine Waffe für beide Hände: der Schild bleibt unten
        await Carry(Shields.Of(Metal.Iron, ShieldSize.Round), ToolForms.Of(Metal.Iron, ToolForm.Halberd));
        s.Player.ProbeInput = block;
        await Seconds(0.8);
        if (s.Player.Blocking || s.Player.GuardShown > 0.01f) Fail("Mit der Hellebarde wird geblockt");
        Shot("175_schild_mit_hellebarde");
        s.Player.ProbeInput = null;

        // Angriff von vorn (Westen) und von hinten: Den von vorn fängt der Turmschild ganz ab, zu hören ist nur er; den von hinten gar nicht
        await Carry(Shields.Of(Metal.Steel, ShieldSize.Tower), sword);
        s.Player.ProbeInput = block;
        await Until(() => s.Player.GuardShown > 0.99f, 3, "Turmschild gehoben");
        await Seconds(0.4);
        const float strike = 4; // klein: der Spieler hat nur um die 15 Leben
        server.LuckForTest = 0; // sonst entgeht dem erhobenen Schild jeder zehnte Angriff
        float whole = s.Client.Stats!.Health;
        int rang = s.Audio.PlayedCount(Sound.ShieldMetal);
        server.AttackPlayerForTest("Probe", strike, home + new Vec3d(-2, 0, 0));
        await Until(() => s.Audio.PlayedCount(Sound.ShieldMetal) > rang, 3, "der Schild klingt");
        Shot("176_schild_getroffen");
        await Seconds(0.3);
        float front = whole - s.Client.Stats!.Health;
        server.AttackPlayerForTest("Probe", strike, home + new Vec3d(2, 0, 0));
        await Until(() => s.Client.Stats!.Health < whole - 0.5f, 3, "der Angriff von hinten kam an");
        float back = whole - s.Client.Stats!.Health;
        server.LuckForTest = null;
        Note($"Angriff mit {strike}: von vorn {front:0.0}, von hinten {back:0.0}");
        if (front > 0.01f || back < strike - 0.1f) Fail("Der Schild fängt den Angriff von vorn nicht ab (oder auch den von hinten)");
        s.Player.ProbeInput = null;

        // Mitspieler Bernd mit Rundschild, erst in Ruhe, dann blockend, von vorn und von der Seite
        using var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
            var spot = new Vec3d(feet.X - 3 + 0.5, feet.Y, feet.Z + 0.5);
            var from = bernd.StartPosition;
            for (int k = 1; k <= 10; k++)
            {
                bernd.SendMove(from + (spot - from) * (k / 10.0), -MathF.PI / 2, 0); // Blick zur Kamera (+X)
                await Seconds(0.05);
            }
            server.ClearInventoryForTest("Bernd");
            ushort shield = Shields.Of(Metal.Bronze, ShieldSize.Round);
            server.SetSlotForTest("Bernd", 0, new ItemStack(sword, 1));
            server.SetSlotForTest("Bernd", 1, new ItemStack(shield, 1));
            await Until(() => bernd.Inventory[1].Id == shield, 3, "Bernd hat den Schild");
            bernd.SelectSlot(1);
            bernd.SwapHands();
            await Until(() => bernd.OffHand.Id == shield, 3, "Schild in Bernds Nebenhand");
            bernd.SelectSlot(0);
            await Until(() => s.Others.HeldShown(bernd.PlayerId) == (sword, shield), 3, "Figur zeigt Schwert und Schild");
            s.Player.Body.Position = home + new Vec3d(0, 0.2, 0);
            await Seconds(0.8);
            Shot("177_mitspieler_schild_ruhe");
            bernd.SendMove(spot, -MathF.PI / 2, 0, sneak: true);
            await Until(() => s.Others.GuardShown(bernd.PlayerId), 3, "Figur hebt den Schild");
            await Seconds(0.8);
            Shot("178_mitspieler_blockt_vorn");
            s.Player.Body.Position = new Vec3d(spot.X + 0.3, feet.Y + 0.3, spot.Z + 2.6);
            s.Player.Body.Yaw = 0;
            await Seconds(0.8);
            Shot("179_mitspieler_blockt_seite");
        }
        finally
        {
            GetTree().ProcessFrame -= PollBernd;
        }
        bernd.Dispose();
        await Until(() => s.Others.Count == 0, 5, "Bernd ist gegangen");

        server.ClearInventoryForTest("Probe");
        await Until(() => s.Player.OffShown == 0, 3, "linke Hand wieder weg");
        s.Player.Body.Position = home;
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
