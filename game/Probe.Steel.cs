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

/// <summary>
/// Paket Steel: <c>SteelThings</c> zeigt Symbole, alles am Boden, in der Hand und die Lexikonseiten, <c>SteelWork</c> Puddelofen, Konverter, Kokillen und das
/// Supraleiterkabel bei der Arbeit, von der leeren Anlage bis zum fertigen Barren.
/// </summary>
public partial class Probe
{
    private static readonly ushort[] SteelItems = [SteelIds.Firebox, SteelIds.Hearth, SteelIds.Flue, SteelIds.Stand, SteelIds.Vessel, SteelIds.Mold, SteelIds.Cable, SteelIds.Rabble, SteelIds.EmptyLadle, SteelIds.FullLadle];

    private static ItemStack SteelStack(ushort id) => id == SteelIds.FullLadle ? Ladle.Full(Ladle.Capacity, 1400) : new ItemStack(id, 1);

    private async Task SteelThings(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 9, 14, 6);
        var stand = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Position = stand;
        for (int i = 0; i < SteelItems.Length; i++) server.SetSlotForTest("Probe", i, SteelStack(SteelItems[i]));
        await Until(() => s.Client.Inventory[SteelItems.Length - 1].Id == SteelItems[^1], 5, "alles im Gepäck");
        s.SetInventoryOpen(true);
        await Seconds(1.2);
        Shot("stahl_01_symbole");
        s.SetInventoryOpen(false);

        LookFrom(s, stand, new Vec3d(feet.X + 0.5, feet.Y, feet.Z - 2));
        foreach (var (id, i) in SteelItems.Select((id, i) => (id, i)))
            server.DropItemForTest(new Vec3d(feet.X + 0.5 + (i % 5 - 2) * 0.75, feet.Y + 0.3, feet.Z - 2.2 - i / 5 * 0.9), SteelStack(id));
        await Seconds(1);
        await Closeup(s, () => (s.Renderer.ToLocal(new Vec3d(feet.X + 0.5, feet.Y + 1.9, feet.Z - 0.4)), s.Renderer.ToLocal(new Vec3d(feet.X + 0.5, feet.Y + 0.1, feet.Z - 2.8))), "stahl_02_boden", 44, 0.4);
        server.ClearItemsForTest();
        server.ClearInventoryForTest("Probe");

        LookFrom(s, stand, new Vec3d(feet.X + 0.5, feet.Y + 1.3, feet.Z - 3));
        foreach (var id in SteelItems)
        {
            await HandTo(s, 0, SteelStack(id));
            Shot($"stahl_hand_{ItemRegistry.Get(id).Key}");
        }
        server.ClearInventoryForTest("Probe");

        var window = GetWindow();
        var whole = window.Size;
        foreach (var (size, ui) in new (Vector2I, double)[] { (whole, 1), (new(1280, 720), 1), (new(1920, 1080), 1.5) })
        {
            window.Size = size;
            GameSettings.Set(Selfcraft.Core.Client.GameOptions.UiScale, ui);
            await Seconds(0.8);
            foreach (string page in new[] { "guide:puddelofen", "guide:konverter", "guide:supraleiter", $"item:{SteelIds.Vessel}", $"item:{SteelIds.Hearth}" })
            {
                s.LexiconScreen.Open(page);
                await Seconds(0.6);
                string name = $"stahl_lex_{page.Replace(':', '_')}_{size.X}_{ui * 100:0}";
                Shot(name);
                if (s.LexiconScreen.ScrollForProbe(700))
                {
                    await Seconds(0.3);
                    Shot(name + "_unten");
                }
                if (s.LexiconScreen.Overflow() is { } problem) Fail($"Lexikon {page} bei {size.X}: {problem}");
                s.LexiconScreen.Close();
                await Seconds(0.2);
            }
        }
        window.Size = whole;
        GameSettings.Set(Selfcraft.Core.Client.GameOptions.UiScale, 1);
        await Seconds(0.3);
    }

    private async Task SteelWork(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 11, 26, 12);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        async Task Look(Vec3d from, Vec3d to, double wait = 0.6)
        {
            LookFrom(s, new Vec3d(feet.X + from.X, feet.Y + from.Y, feet.Z + from.Z), new Vec3d(feet.X + to.X, feet.Y + to.Y, feet.Z + to.Z));
            await Seconds(wait);
        }

        var b = new List<(BlockPos, ushort)>();
        for (int x = -9; x <= 9; x++)
            for (int z = -14; z <= 1; z++) b.Add((P(x, -1, z), BlockIds.Granite));
        BlockPos hearth = P(-4, 0, -4), vessel = P(4, 0, -4), blower = P(2, 0, -4), engine = P(1, 0, -4);
        void Oven(BlockPos at, int f)
        {
            var (dx, dz) = Facings.Dir(f + 1 & 3);
            b.AddRange([(at.Offset(-dx, 0, -dz), (ushort)(SteelIds.Firebox + f)), (at, (ushort)(SteelIds.Hearth + f)), (at.Offset(dx, 0, dz), (ushort)(SteelIds.Flue + f))]);
            for (int y = 1; y <= 4; y++) b.Add((at.Offset(dx, y, dz), Shapes.Chimney(Shapes.ChimneyMaterials[0])));
        }
        void Pear(BlockPos at, int f)
        {
            var (dx, dz) = Converting.Axis(f);
            foreach (int k in (int[])[-1, 1]) b.AddRange([(at.Offset(dx * k, 0, dz * k), (ushort)(SteelIds.Stand + f)), (at.Offset(dx * k, 1, dz * k), (ushort)(SteelIds.StandTop + f))]);
            b.AddRange([(at, (ushort)(SteelIds.Vessel + f)), (at.Offset(0, 1, 0), (ushort)(SteelIds.VesselTop + f))]);
        }
        Oven(hearth, 0);
        Pear(vessel, 0);
        for (int i = -1; i <= 1; i++) b.Add((vessel.Offset(i, 0, 1), SteelIds.Mold));
        foreach (var (x, z) in ((int, int)[])[(-1, 0), (1, 0), (0, -1), (0, 1)]) b.Add((engine.Offset(x, -1, z), BlockIds.Granite));
        b.AddRange([(engine.Offset(0, -2, 0), BlockIds.Granite), (engine.Offset(0, -1, 0), BlockIds.Water), (engine, Facings.Make(BlockIds.SteamEngine, 1)), (blower, Facings.Make(BlockIds.BlastFurnace, 3))]);
        b.AddRange([(vessel.Offset(2, 0, 0), BlockIds.SteamMain), (vessel.Offset(3, 0, 0), BlockIds.SteamMain), (vessel.Offset(3, 1, 0), BlockIds.SteamMain)]);
        // Rückseite: alles noch einmal, quer gestellt
        Oven(P(-6, 0, -11), 1);
        Pear(P(5, 0, -11), 3);
        // Kabel aller Arten nebeneinander über Boden und Wand, mit Schalter und Lampe
        for (int k = 0; k < Cables.Kinds.Length; k++)
        {
            for (int z = -10; z <= -8; z++) b.Add((P(-2 + k, 0, z), Cables.Make(Cables.Kinds[k], 3)));
            b.AddRange([(P(-2 + k, 0, -11), BlockIds.Planks), (P(-2 + k, 1, -11), BlockIds.Planks), (P(-2 + k, 1, -10), Cables.Make(Cables.Kinds[k], 5))]);
        }
        server.SetBlocks([.. b]);
        await Until(() => SteelIds.IsVessel(s.Client.World.GetBlock(vessel)) && Rolling.MillTop > 0 && SteelIds.IsMold(s.Client.World.GetBlock(vessel.Offset(1, 0, 1))), 10, "die Anlage steht");
        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 60));
        server.LightForTest(engine);
        await Until(() => server.PowerAt(blower).Supply == Mechanics.SteamEnginePower && s.Steel.Count >= 10 && s.Client.Displays.ContainsKey(vessel), 20, "Gebläse hat Kraft, alles wird gezeichnet");
        s.Client.SelectSlot(8);

        // ---------------- Kalt, von allen Seiten ----------------
        await Look(new(0.5, 0, 3), new(0.5, 1, -4));
        Shot("stahl_10_uebersicht");
        s.Hud.Visible = false;
        await Look(new(-3.5, 0, -0.8), new(-3.5, 0.7, -4));
        Shot("stahl_11_ofen_vorn");
        await Look(new(-6.6, 0, -1.4), new(-3.8, 0.6, -3.8));
        Shot("stahl_12_ofen_schraeg");
        await Look(new(-2.6, 0, -6.6), new(-3.6, 0.8, -3.6));
        Shot("stahl_13_ofen_hinten");
        await Look(new(4.5, 0, -0.4), new(4.5, 0.9, -4));
        Shot("stahl_14_konverter_vorn");
        await Look(new(7.4, 0, -1.4), new(4.6, 0.9, -3.6));
        Shot("stahl_15_konverter_schraeg");
        await Look(new(2.6, 0, -6.8), new(4.5, 1, -3.5));
        Shot("stahl_16_konverter_hinten");
        await Look(new(5.5, 0, -7.4), new(5.5, 0.9, -11));
        Shot("stahl_17_quer");
        await Look(new(-5.5, 0, -7.4), new(-5.5, 0.9, -10.5));
        Shot("stahl_18_ofen_quer");
        await Look(new(0.5, 0.6, -6.4), new(0, 0.2, -10));
        Shot("stahl_19_kabel");
        await Look(new(1.4, -0.5, -7.6), new(1.4, 0.3, -10));
        Shot("stahl_19_kabel_nah");
        s.Hud.Visible = true;

        // ---------------- Puddeln ----------------
        await Look(new(-3.5, 0, -1), new(-3.5, 0.5, -4), 0.3);
        await HandTo(s, 0, new ItemStack(ItemIds.Coal, 20));
        s.Client.UseBlock(hearth);
        await Until(() => server.ContainerSlotsForTest(hearth)[Puddling.FuelSlot].Count == 20, 4, "Kohle liegt darin");
        await HandTo(s, 0, new ItemStack(ItemIds.PigIron, 16));
        s.Client.UseBlock(hearth);
        await Until(() => server.ContainerSlotsForTest(hearth)[Puddling.PigSlot].Count == 16, 4, "Roheisen auch");
        await Seconds(4);
        Shot("stahl_20_beschickt");
        Note("Beschickt: " + s.Hud.LookAtText.Replace("\n", " / "));
        await HandTo(s, 0, new ItemStack(BlockIds.Torch, 1));
        s.Client.Ignite(hearth, false);
        await Seconds(3.2);
        s.Client.Ignite(hearth, true);
        await Until(() => server.SteelForTest(hearth)!.Value.Lit, 4, "brennt");
        server.SetSteelForTest(hearth, 1330, 8, progress: 0.4, phase: (int)PuddleStep.Melting);
        await Seconds(3);
        Shot("stahl_21_schmilzt");
        server.SetSteelForTest(hearth, 1330, 8, progress: 0, phase: (int)PuddleStep.Boiling);
        await HandTo(s, 0, new ItemStack(SteelIds.Rabble, 1));
        await Seconds(1.5);
        Shot("stahl_22_kocht");
        Note("Kocht: " + s.Hud.LookAtText.Replace("\n", " / "));
        bool stirs = false;
        var until = DateTime.UtcNow.AddSeconds(45);
        int shots = 0;
        double next = 1.2;
        var began = DateTime.UtcNow;
        while (server.SteelForTest(hearth) is { Phase: (int)PuddleStep.Boiling } && DateTime.UtcNow < until)
        {
            s.Client.Grind(hearth);
            await Seconds(0.2);
            stirs |= s.Steel.DoorAt(hearth) > 0.9f;
            if (shots < 6 && (DateTime.UtcNow - began).TotalSeconds > next)
            {
                Shot($"stahl_23_ruehren_{shots++}");
                next += shots < 3 ? 0.4 : 7;
            }
        }
        Note($"Gerührt in {(DateTime.UtcNow - began).TotalSeconds:0.0} s");
        if (!stirs) Fail("Beim Rühren geht die Tür nicht auf");
        await Until(() => server.ContainerSlotsForTest(hearth)[Puddling.BloomSlot].Count > 0, 5, "Luppen");
        await Seconds(1.5);
        Shot("stahl_24_luppen");
        s.Hud.Visible = false;
        await Look(new(-7.4, 0, 0.6), new(-3.6, 1.6, -4));
        Shot("stahl_25_ofen_brennt");
        await Look(new(-9, 0, 6), new(-3, 4, -4), 4);
        Shot("stahl_26_schornstein");
        s.Hud.Visible = true;

        // ---------------- Blasen ----------------
        s.Client.SelectSlot(8);
        server.SetSteelForTest(vessel, 1400, 40);
        await Look(new(4.5, 0, 0.4), new(4.5, 1.1, -4), 1.5);
        Shot("stahl_30_voll");
        Note("Voll: " + s.Hud.LookAtText.Replace("\n", " / "));
        s.Client.UseBlock(vessel.Offset(1, 0, 0));
        await Seconds(0.7);
        Shot("stahl_31_schwenkt");
        await Until(() => s.Steel.TiltAt(vessel) is < 1, 8, "aufgerichtet");
        foreach (var (share, name) in new[] { (0.02, "32_funken"), (0.3, "33_steigt"), (0.6, "34_weisse_flamme"), (0.955, "35_faellt_zusammen"), (1.25, "36_ueberblasen") })
        {
            server.SetSteelForTest(vessel, 1550, 40, progress: share, phase: 1);
            await Seconds(2.2);
            Shot($"stahl_{name}");
            Note($"{share}: " + s.Hud.LookAtText.Replace("\n", " / "));
        }
        s.Client.SendChat("/zeit 23");
        server.SetSteelForTest(vessel, 1550, 40, progress: 0.2, phase: 1);
        s.Hud.Visible = false;
        await Look(new(7.5, 0, 2), new(4.2, 1.6, -4), 2.5);
        Shot("stahl_37_nacht");
        s.Client.SendChat("/zeit 11");
        s.Hud.Visible = true;
        await Look(new(5.6, 0.4, -0.6), new(4.4, 0.8, -3.4), 0.6);
        server.SetSteelForTest(vessel, 1650, 40, progress: 1, phase: 1);
        await Seconds(0.6);
        s.Client.UseBlock(vessel.Offset(1, 0, 0));
        await Until(() => server.SteelForTest(vessel) is { Phase: 0, Setting2: > 0 }, 4, "umgelegt");
        await Until(() => s.Steel.TiltAt(vessel) is > 89, 8, "gießt");
        await Seconds(0.4);
        Shot("stahl_38_giesst_1");
        await Seconds(3);
        Shot("stahl_38_giesst_2");
        await Until(() => server.SteelForTest(vessel) is { Setting2: 0 } || Enumerable.Range(-1, 3).Sum(i => server.SteelForTest(vessel.Offset(i, 0, 1)) is { } m ? m.Setting + m.Slots[0].Count : 0) == 36, 30, "alles in den Kokillen");
        await Look(new(4.5, 0.6, -0.9), new(4.5, 0.2, -3), 1.2);
        Shot("stahl_39_kokillen_fluessig");
        for (int i = -1; i <= 1; i++) server.SetSteelForTest(vessel.Offset(i, 0, 1), 1402, 0, 12);
        await Seconds(2);
        Shot("stahl_40_kokillen_erstarrt");
        Note("Kokille: " + s.Hud.LookAtText.Replace("\n", " / "));
        for (int i = -1; i <= 1; i++) server.SetSteelForTest(vessel.Offset(i, 0, 1), 1402, 0, 0);
        for (int i = -1; i <= 1; i++) server.PutInContainerForTest(vessel.Offset(i, 0, 1), 0, Heat.With(new ItemStack(Metals.Ingot(Metal.Steel), i == 1 ? 5 : 12), i == -1 ? 850 : 20));
        await Seconds(2);
        Shot("stahl_41_kokillen_kalt");
        if (!s.Hud.LookAtText.Contains("Stahl")) Fail("Die Kokille sagt nicht, was darin ist");
    }

    /// <summary>Der Fertiger beschickt Ziehbank, Elektroofen und Walzwerk; die Aufträge sagen im Lagerfenster, was steht.</summary>
    private async Task SteelStore(GameSession s)
    {
        var server = s.Server!;
        var feet = await Paddock(s, 11, 14, 8);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z - 5);
        ushort Turned(ushort machine, int port) => Enumerable.Range(0, 4).Select(f => Facings.Make(machine, f)).First(id => PowerNet.HasPort(id, port));
        BlockPos board = P(1, 1, 0), crafter = P(2, 0, 0), chest = P(2, 1, 0), oven = P(3, 0, 0), battery = P(1, 0, 0), drawer = P(-5, 0, 1), rolls = P(-8, 0, 0);
        var b = new List<(BlockPos, ushort)>
        {
            (battery, BlockIds.Battery), (P(0, 0, 0), Cells.Drive), (crafter, Cells.Crafter), (board, BlockIds.Terminal3), (chest, BlockIds.Chest), (oven, BlockIds.ElectricFurnace),
            (P(-7, 0, 0), BlockIds.Axle), (P(-6, 0, 0), BlockIds.Axle), (P(-5, 0, 0), BlockIds.Distributor), (P(-4, 0, 0), Turned(BlockIds.Sawmill, 1)), (drawer, Turned(BlockIds.WireDrawer, 5)),
            (rolls, (ushort)(Rolling.Mill + 2)), (rolls.Offset(0, 1, 0), (ushort)(Rolling.MillTop + 2)), (P(-5, 1, 1), BlockIds.StoragePipe),
        };
        for (int x = 1; x <= 3; x++) b.Add((P(x, 0, -1), Cables.Make(Cables.Kinds[3], 3)));
        for (int x = 0; x >= -7; x--) b.Add((P(x, 1, 0), BlockIds.StoragePipe));
        server.SetBlocks([.. b]);
        await Until(() => Cells.IsCrafter(s.Client.World.GetBlock(crafter)), 8, "das Werk steht");
        server.SetBatteryForTest(battery, 1);
        await Until(() => Modern.IsOn(s.Client.World.GetBlock(crafter)), 8, "der Fertiger hat Strom");
        ushort copper = Metals.Ingot(Metal.Copper), iron = Metals.Ingot(Metal.Iron);
        server.PutInContainerForTest(chest, 0, new ItemStack(copper, 16));
        server.PutInContainerForTest(chest, 1, new ItemStack(iron, 12));
        server.OrderForTest(crafter, ItemIds.CopperWire, 12);
        server.OrderForTest(crafter, ItemIds.IronPlate, 6);
        server.OrderForTest(crafter, ItemIds.SteelPlate, 2);
        await Until(() => server.StoreMachinesForTest().Length == 2, 20, "zwei Maschinen sind beschickt");
        server.SetBatteryForTest(battery, 1);
        LookFrom(s, new Vec3d(feet.X - 2, feet.Y, feet.Z + 1), new Vec3d(feet.X - 2, feet.Y + 0.6, feet.Z - 5));
        await Seconds(1);
        Shot("stahl_50_werk");
        LookFrom(s, new Vec3d(feet.X + 1.5, feet.Y, feet.Z - 1.6), new Vec3d(feet.X + 1.5, feet.Y + 1.4, feet.Z - 5));
        var window = GetWindow();
        var whole = window.Size;
        int tongue = (int)GameSettings.Options[Selfcraft.Core.Client.GameOptions.Language];
        await Until(() => server.OrdersForTest().Any(o => o.Info.Contains("steht: keine Kraft")), 60, "ein Auftrag nennt die stehende Maschine");
        foreach (var (size, ui, language) in new (Vector2I, double, int)[] { (whole, 1, 0), (new(1280, 720), 1, 0), (new(1920, 1080), 1.5, 0), (new(1280, 720), 1, 1) })
        {
            window.Size = size;
            GameSettings.Set(Selfcraft.Core.Client.GameOptions.UiScale, ui);
            GameSettings.Set(Selfcraft.Core.Client.GameOptions.Language, language);
            await Seconds(0.8);
            s.Client.UseBlock(board);
            await Until(() => s.Client.Terminal is not null && s.InventoryScreen.IsOpen, 5, "Lagerfenster");
            s.InventoryScreen.ShowCraftable(true);
            await Until(() => s.Client.Crafting.Orders.Length >= 3, 6, "die Aufträge stehen in der Liste");
            await Seconds(1.2);
            Shot($"stahl_51_auftraege_{size.X}_{ui * 100:0}_{(language == 0 ? "de" : "en")}");
            foreach (var o in s.Client.Crafting.Orders) Note($"Auftrag: {ItemRegistry.Get(o.Item).Name} {o.Have}/{o.Wanted} {o.Info}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        GameSettings.Set(Selfcraft.Core.Client.GameOptions.Language, tongue);
        GameSettings.Set(Selfcraft.Core.Client.GameOptions.UiScale, 1);
        window.Size = whole;
    }
}
