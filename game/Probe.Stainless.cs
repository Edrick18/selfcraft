using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Moderne, Edelstahl: Gefriertruhe neben dem Kühlschrank, Tank neben dem Fass, Wand mit Treppen, Speiseeis. Bernd macht die Truhe auf, damit man den
/// Deckel, den Reif, die Ware und den Dunst ohne Fenster davor sieht.
/// </summary>
public partial class Probe
{
    private async Task StainlessLook(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        async Task Aim(Vec3d from, Vec3d to, double wait = 0.5)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
            await Seconds(wait);
        }
        async Task Picture(string name, Vec3d from, Vec3d to, double wait = 0.8)
        {
            await Aim(from, to, wait);
            Shot(name);
        }
        Task Near(string name, Vec3d from, Vec3d to, float fov = 42, double settle = 0.3) => Closeup(s, () => (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to)), name, fov, settle);

        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        // ---------------- Aufbau: Küche und Milchkammer unter freiem Himmel, dahinter eine Mauer ----------------
        var b = new Dictionary<BlockPos, ushort>();
        ushort stone = Masonry.Ashlar0;
        for (int x = -11; x <= 16; x++)
        for (int z = -9; z <= 6; z++)
        {
            for (int y = -4; y <= -2; y++) b[P(x, y, z)] = BlockIds.Granite;
            b[P(x, -1, z)] = z is >= -5 and <= -2 ? stone : Soil.Grass(2);
            for (int y = 0; y <= 9; y++) b[P(x, y, z)] = BlockIds.Air;
        }
        for (int x = -9; x <= 6; x++)
        for (int y = 0; y <= 2; y++) b[P(x, y, -6)] = x is -9 or 6 ? BlockIds.Log : BlockIds.BrickWall;
        BlockPos fridge = P(-5, 0, -5), freezer = P(-3, 0, -5), warm = P(-8, 0, -3), milk = P(0, 0, -5), juice = P(1, 0, -5), empty = P(5, 0, -5), barrel = P(3, 0, -5);
        b[fridge] = Facings.Make(BlockIds.Fridge, 0);
        b[freezer] = Stainless.FreezerBlock(0, false);
        b[freezer.Offset(1, 0, 0)] = Stainless.FreezerBlock(0, true);
        b[warm] = Stainless.FreezerBlock(3, false); // Rücken nach Westen, ohne Strom
        b[Stainless.FreezerOther(warm, Stainless.FreezerBlock(3, false))] = Stainless.FreezerBlock(3, true);
        b[P(-3, -1, -5)] = b[P(-5, -1, -5)] = BlockIds.Battery;
        foreach (var t in (BlockPos[])[milk, juice, empty])
        {
            b[t] = BlockIds.Tank;
            b[t.Offset(0, 1, 0)] = BlockIds.TankTop;
        }
        b[barrel] = BlockIds.Barrel;
        // Wand: eine Ecke aus vollen Blöcken, davor Treppe, Halbblöcke und ein gemeißelter Block, daneben Eisen- und Steinmauern zum Vergleich
        ushort wall = BlockIds.StainlessWall;
        int metal = Array.FindIndex(Shapes.Materials, m => m.Block == wall);
        for (int x = 9; x <= 13; x++)
        for (int y = 0; y <= 2; y++) b[P(x, y, -5)] = wall;
        for (int z = -4; z <= -2; z++)
        for (int y = 0; y <= 2; y++) b[P(13, y, z)] = wall;
        b[P(9, 0, -4)] = Shapes.Stair(metal);
        b[P(10, 0, -4)] = Shapes.Stair(metal);
        b[P(11, 0, -4)] = Shapes.Slab(metal);
        for (int y = 0; y <= 2; y++) b[P(8, y, -5)] = stone;
        // Regal mit allen Gegenständen
        BlockPos shelf = P(-8, 0, 1), shelf2 = P(-7, 0, 1), shelf3 = P(-6, 0, 1);
        foreach (var p in (BlockPos[])[shelf, shelf2, shelf3]) b[p] = (ushort)(Shelves.Board + 4);
        for (int x = -9; x <= -5; x++) b[P(x, 0, 0)] = b[P(x, 1, 0)] = BlockIds.Planks;
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => Stainless.IsFreezer(At(freezer)) && Stainless.IsTankTop(At(empty.Offset(0, 1, 0))) && At(P(13, 2, -2)) == wall && Shelves.IsShelf(At(shelf3)), 15, "Küche steht");
        var bits = Chiseled.Full();
        for (int x = 3; x < 13; x++)
        for (int y = 3; y < 13; y++)
        for (int z = 11; z < 16; z++)
            if (Math.Abs(x - 7.5) + Math.Abs(y - 7.5) < 6) bits[Chiseled.Index(x, y, z) >> 3] &= (byte)~(1 << (Chiseled.Index(x, y, z) & 7));
        server.SetChiseledForTest(P(12, 0, -4), wall, bits);
        foreach (var p in (BlockPos[])[P(-3, -1, -5), P(-5, -1, -5)]) server.SetBatteryForTest(p, 1);
        ItemStack I(ushort id, int count = 1) => new(id, count);
        ItemStack[] goods =
        [
            I(ItemIds.RawMeat, 8), I(ItemIds.Bread, 4), I(ItemIds.RawPoultry, 4), I(ItemIds.IceCream0), I(ItemIds.Carrot, 12), I(ItemIds.Berries, 20), I(ItemIds.Cheese, 2),
            I(ItemIds.IceCream0 + 2), I(ItemIds.Onion, 9),
        ];
        for (int i = 0; i < goods.Length; i++)
        {
            server.PutInContainerForTest(freezer, i, goods[i]);
            server.PutInContainerForTest(warm, i, goods[i]);
            server.PutInContainerForTest(fridge, i, goods[i]);
        }
        server.PutInContainerForTest(milk, 0, I(ItemIds.MilkLiquid, 230));
        server.PutInContainerForTest(juice, 0, I(ItemIds.BerryJuiceLiquid, 335));
        server.PutInContainerForTest(barrel, Barrels.LiquidSlot, I(ItemIds.MilkLiquid, 30));
        ushort[] things = [.. IceCream.Mixes, ItemIds.Ferrochrome, ItemIds.StainlessIngot, .. IceCream.Ices, ItemIds.StainlessSheet, Metals.Ingot(Metal.Steel), Forging.Plate(Metal.Steel), Metals.Ingot(Metal.Iron), ItemIds.Chromite];
        for (int i = 0; i < things.Length; i++) server.PutInContainerForTest(i < 6 ? shelf : i < 12 ? shelf2 : shelf3, i % 6, I(things[i]));
        await Until(() => Modern.IsOn(At(freezer)) && Modern.IsOn(At(freezer.Offset(1, 0, 0))), 10, "die Truhe bekommt Strom über die linke Hälfte");
        if (Modern.IsOn(At(warm))) Fail("Die Truhe ohne Kabel zeigt Strom");
        server.SetFreezerForTest(freezer, Stainless.FreezerTemperature);
        server.SetFreezerForTest(warm, 17);
        await Until(() => s.Client.Displays.TryGetValue(freezer, out var d) && Stainless.View(d).Degrees == -18, 6, "alle sehen −18 °C");
        await Seconds(1.5);

        // ---------------- Geschlossen, neben dem Kühlschrank ----------------
        await Picture("edel_01_neben_kuehlschrank", V(-3.2, 0, -2.6), V(-3.4, 0.5, -5), 1.2);
        await Picture("edel_02_truhe_schraeg", V(-0.7, 0, -3.1), V(-2.6, 0.45, -5));
        await Near("edel_03_thermometer", V(-1.7, 1.0, -3.7), V(-1.9, 0.45, -4.6), 40, 0.8);
        await Aim(V(-1.8, 0, -3.2), V(-1.9, 0.5, -5));
        await Until(() => s.Hud.LookAtText.Contains("−18 °C"), 4, "beim Anschauen der rechten Hälfte steht die Temperatur");
        Note("Blickziel Truhe: " + s.Hud.LookAtText.Replace("\n", " / "));
        await Aim(V(-6, 0, -3), V(-8, 0.4, -3));
        await Seconds(0.3);
        Note("Blickziel ohne Strom: " + s.Hud.LookAtText.Replace("\n", " / "));
        if (!s.Hud.LookAtText.Contains("kein Strom")) Fail("Bei der Truhe ohne Strom steht das nicht");

        // ---------------- Offen: Bernd steht hinter der Mauer und schaut hinein ----------------
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            void PollBernd() => bernd.Poll(_ => { });
            GetTree().ProcessFrame += PollBernd;
            try
            {
                async Task Send(Vec3d to)
                {
                    s.Client.SendChat(FormattableString.Invariant($"/tp {to.X} {to.Y} {to.Z} Bernd"));
                    await Seconds(0.5);
                    bernd.SendMove(to, 0, 0);
                    await Until(() => server.PositionForTest("Bernd") is { } p && (p - to).Length < 1.2, 5, "Bernd steht an seinem Platz");
                }
                await Send(V(-2.5, 0, -8));
                bernd.UseBlock(freezer);
                await Until(() => bernd.Container is { Kind: ContainerKind.Freezer }, 5, "Bernd schaut in die Truhe");
                await Until(() => s.StainlessView.LidAt(freezer) is > 0.2f, 3, "der Deckel geht auf");
                await Near("edel_10_geht_auf", V(-1.0, 1.7, -2.7), V(-2.6, 0.6, -5), 50, 0.05);
                await Until(() => s.StainlessView.LidAt(freezer) == 1 && s.StainlessView.MistAt(freezer), 3, "der Deckel ist offen, Dunst sinkt heraus");
                await Seconds(1.6);
                await Picture("edel_11_offen_vorn", V(-2.5, 0, -2.7), V(-2.5, 0.75, -5), 1.0);
                await Picture("edel_12_offen_hinein", V(-2.5, 0, -3.75), V(-2.5, 0.2, -5));
                await Near("edel_13_reif_und_ware", V(-1.7, 1.75, -4.1), V(-2.9, 0.35, -5.1), 55);
                await Near("edel_14_dunst", V(-0.2, 0.9, -2.9), V(-2.5, 0.6, -4.7), 45);
                await Near("edel_15_deckel_seite", V(-0.7, 1.5, -3.2), V(-2.4, 0.9, -5), 55);
                bernd.CloseInventory();
                await Until(() => s.StainlessView.LidAt(freezer) == 0 && !s.StainlessView.MistAt(freezer), 4, "der Deckel fällt zu");
                await Send(V(-10, 0, -3.5));
                bernd.UseBlock(warm);
                await Until(() => s.StainlessView.LidAt(warm) == 1, 5, "auch die warme Truhe geht auf");
                await Seconds(0.5);
                if (s.StainlessView.MistAt(warm)) Fail("Aus der warmen Truhe kommt Dunst");
                await Picture("edel_16_warm_offen", V(-6.1, 0, -3.4), V(-8, 0.4, -3.5));
                bernd.CloseInventory();
                await Seconds(0.8);
            }
            finally { GetTree().ProcessFrame -= PollBernd; }
        }

        // ---------------- Tank und Fass ----------------
        await Picture("edel_20_tanks_und_fass", V(2.4, 0, -1.6), V(2.2, 0.9, -5), 1.0);
        await Picture("edel_21_tank_vorn", V(0.5, 0, -3.1), V(0.4, 0.95, -5));
        await Near("edel_22_standrohr_und_hahn", V(0.4, 0.9, -3.9), V(0.2, 0.75, -4.7), 50);
        await Near("edel_24_hahn", V(1.0, 0.75, -3.6), V(0.15, 0.3, -4.6), 45);
        await Near("edel_23_tank_oben", V(0.3, 3.1, -3.8), V(0.4, 1.8, -5), 50);
        await Aim(V(0.1, 0, -3.2), V(0, 1.5, -5));
        await Seconds(0.3);
        Note("Blickziel Tank: " + s.Hud.LookAtText.Replace("\n", " / "));
        if (!s.Hud.LookAtText.Contains("230 l Milch")) Fail("Am Tank steht nicht, was darin ist");
        server.SetSlotForTest("Probe", 0, Barrels.Bucket(ItemIds.MilkLiquid, Barrels.BucketLiters));
        s.Client.SelectSlot(0);
        await Seconds(0.3);
        s.Client.UseBlock(milk.Offset(0, 1, 0));
        await Until(() => s.Client.Displays.TryGetValue(milk, out var d) && d[0].Count == 230 + Barrels.BucketLiters && s.Client.Inventory[0].Id == ItemIds.Bucket, 4, "ein Eimer Milch im Tank");
        server.SetSlotForTest("Probe", 0, ItemStack.Empty);

        // ---------------- Wand ----------------
        await Picture("edel_30_wand", V(10.2, 0, -0.6), V(11, 1.1, -5), 1.0);
        await Picture("edel_31_wand_nah", V(9.9, 0, -2.6), V(10.4, 1.5, -5));
        await Near("edel_33_niete", V(10.4, 1.7, -3.4), V(10.4, 1.5, -4.5), 45);
        await Picture("edel_32_treppe_und_gemeisselt", V(11.2, 0, -1.9), V(11.2, 0.3, -4.2));

        // ---------------- Gegenstände ----------------
        await Picture("edel_40_regal", V(-6.6, 0, 3.1), V(-7, 0.45, 1), 1.0);
        await Near("edel_41_eis", V(-8, 0.95, 2.1), V(-8, 0.35, 0.9), 40);
        await Near("edel_42_eis_und_barren", V(-7, 0.95, 2.1), V(-7, 0.35, 0.9), 40);
        await Near("edel_43_blech_neben_stahl", V(-6, 0.95, 2.1), V(-6, 0.35, 0.9), 40);
        ushort[] held = [ItemIds.IceCream0, ItemIds.StainlessSheet, ItemIds.StainlessIngot, ItemIds.Ferrochrome, BlockIds.Freezer, BlockIds.Tank, wall];
        for (int i = 0; i < held.Length; i++) server.SetSlotForTest("Probe", i, I(held[i]));
        await Until(() => s.Client.Inventory[held.Length - 1].Id == wall, 4, "alles im Gepäck");
        for (int i = 0; i < held.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Picture($"edel_50_hand_{i}", V(-1, 0, 1.5), V(-1, 1.1, -5), 0.7);
        }

        // ---------------- Fenster und Lexikon ----------------
        int at = 10;
        foreach (ushort id in things.Concat([Shapes.Stair(metal), Shapes.Slab(metal)])) server.SetSlotForTest("Probe", at++, I(id));
        async Task Window(BlockPos p, ContainerKind kind, Vec3d from, string name)
        {
            await Aim(from, new Vec3d(p.X + 0.5, p.Y + 0.5, p.Z + 0.5));
            s.Client.UseBlock(p);
            await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { } c && c.Kind == kind, 4, $"Fenster: {name}");
            await Seconds(1.0);
            Note($"{name}: {s.Client.Container!.Info.Replace("\n", " / ")}");
            Shot($"edel_fenster_{name}");
            s.SetInventoryOpen(false);
            await Seconds(0.4);
        }
        await Window(freezer.Offset(1, 0, 0), ContainerKind.Freezer, V(-2.4, 0, -3), "gefriertruhe");
        await Window(fridge, ContainerKind.Fridge, V(-5, 0, -3), "kuehlschrank");
        s.OpenLexicon("guide:edelstahl");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:edelstahl", 3, "Lexikon offen");
        await Seconds(0.8);
        Shot("edel_lexikon");
        s.OpenLexicon($"item:{ItemIds.StainlessIngot}");
        await Seconds(0.8);
        Shot("edel_lexikon_barren");
        s.OpenLexicon($"item:{ItemIds.IceCream0}");
        await Seconds(0.8);
        Shot("edel_lexikon_eis");
        foreach (bool down in (bool[])[true, false])
            Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.H, Keycode = Key.H, Pressed = down });
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");

        // ---------------- Hinstellen und Abbauen von Hand ----------------
        await Aim(V(3, 0, 2.5), V(3, 0, 0.5));
        s.Client.SelectSlot(4);
        await Seconds(0.3);
        s.Client.RequestPlace(P(3, 0, 1));
        await Until(() => Stainless.IsFreezerLeft(At(P(3, 0, 1))) && Stainless.IsFreezerRight(At(P(4, 0, 1))), 4, "selbst hingestellt, die rechte Hälfte daneben");
        await Picture("edel_60_selbst_gesetzt", V(3.4, 0, 3.6), V(3.5, 0.4, 1));
        s.Client.RequestBreak(P(4, 0, 1));
        await Until(() => At(P(3, 0, 1)) == BlockIds.Air && At(P(4, 0, 1)) == BlockIds.Air, 6, "mit einer Hälfte geht die andere");

        // ---------------- Abends ----------------
        s.Client.SendChat("/zeit 21");
        server.SetSlotForTest("Probe", 0, ItemStack.Empty);
        s.Client.SelectSlot(0);
        await Seconds(1.2);
        await Picture("edel_70_nacht", V(-2, 0, -2.4), V(-2.2, 0.6, -5), 1.0);
        s.Client.SendChat("/zeit 10");
    }
}
