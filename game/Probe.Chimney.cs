using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Schornsteine: zwei gleiche Häuser mit Feuerstelle, eines mit Schornstein und eines ohne; Schornsteine aus allen Baustoffen; die drei Bauarten von
/// außen, oben und unten. Dazu Halbblöcke, die der Spieler mit Umschalt frei aufstellt, und ein Schornstein, den er gleich auf den Herd setzt.
/// </summary>
public partial class Probe
{
    private async Task PutBlocks(GameSession s, Dictionary<BlockPos, ushort> b, string what)
    {
        s.Server!.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => b.All(p => s.Client.World.GetBlock(p.Key) == p.Value), 12, what);
        await Seconds(1);
    }

    private static int MaterialAt(ushort block) => Array.FindIndex(Shapes.Materials, m => m.Block == block);

    /// <summary>Stube mit Kamin, einmal mit Schornstein bis übers Dach und einmal ohne.</summary>
    private async Task ChimneyLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        ushort chimney = Shapes.Chimney(MaterialAt(BlockIds.BrickWall));
        int shingle = MaterialAt(BlockIds.WalnutPlanks);
        var b = new Dictionary<BlockPos, ushort>();
        const int Left = -11, Right = 3, Z0 = -13, Wide = 8, Mouth = 11;

        // Acht mal acht Blöcke, innen sechs mal sechs, drei hoch; der Kamin steht an der Giebelwand, der Schornstein ragt aus dem First
        void House(int x0, bool flue)
        {
            void Set(int x, int y, int z, ushort id) => b[P(x0 + x, y, Z0 + z)] = id;
            for (int x = 0; x < Wide; x++)
            for (int z = 0; z < Wide; z++)
            {
                bool wall = x is 0 or Wide - 1 || z is 0 or Wide - 1, post = x is 0 or Wide - 1 && z is 0 or Wide - 1;
                Set(x, -1, z, x is 1 or 2 && z is >= 2 and <= 4 ? BlockIds.DryStoneWall : BlockIds.Planks);
                for (int y = 0; y < 3; y++) Set(x, y, z, post ? BlockIds.Log : wall ? y == 0 ? BlockIds.DryStoneWall : BlockIds.PinePlanks : BlockIds.Air);
                Set(x, 3, z, BlockIds.Planks);
            }
            for (int i = 0; i < 5; i++) // Satteldach aus Treppen, der First läuft in X
                for (int x = -1; x <= Wide; x++)
                {
                    Set(x, 3 + i, i - 1, Shapes.Stair(shingle, 2));
                    Set(x, 3 + i, Wide - i, Shapes.Stair(shingle, 0));
                    if (x is 0 or Wide - 1)
                        for (int z = i; z < Wide - i && i > 0; z++) Set(x, 3 + i, z, BlockIds.PinePlanks);
                }
            for (int y = 0; y < 3; y++)
            {
                for (int z = 2; z <= 4; z++) Set(0, y, z, BlockIds.BrickWall);
                Set(1, y, 2, BlockIds.BrickWall);
                Set(1, y, 4, BlockIds.BrickWall);
            }
            Set(1, 0, 3, BlockIds.Campfire);
            for (int y = 2; y < (flue ? Mouth : 3); y++) Set(1, y, 3, flue ? chimney : BlockIds.BrickWall);
            Set(4, 1, 1, Lamps.WallTorch(BlockIds.Torch, 0));
            Set(5, 1, 6, Lamps.WallTorch(BlockIds.Torch, 2));
            Set(1, 0, 1, BlockIds.Chest);
            Set(3, 0, 7, Doors.Make(BlockIds.WoodDoor, 2, false, false));
            Set(3, 1, 7, Doors.Make(BlockIds.WoodDoor, 2, false, true));
        }
        House(Left, true);
        House(Right, false);
        await PutBlocks(s, b, "zwei Häuser stehen");
        server.AirTemperatureForTest = 4;

        BlockPos fireA = P(Left + 1, 0, Z0 + 3), fireB = P(Right + 1, 0, Z0 + 3), mouth = P(Left + 1, Mouth, Z0 + 3), roomA = P(Left + 3, 1, Z0 + 4), roomB = P(Right + 3, 1, Z0 + 4);
        s.Player.Teleport(V(0, 0, 0));
        await Seconds(0.5);
        foreach (var fire in new[] { fireA, fireB })
        {
            server.PutInContainerForTest(fire, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 32));
            server.LightForTest(fire);
        }
        await Until(() => s.Client.World.GetBlock(fireA) == BlockIds.CampfireLit && s.Client.World.GetBlock(fireB) == BlockIds.CampfireLit, 5, "beide Feuer brennen");
        await Until(() => s.FireView.MouthOf(fireA) == mouth, 5, "der Rauch kommt oben heraus");
        if (s.FireView.MouthOf(fireB) is { } wrong) Fail($"ohne Schornstein keine Mündung: {wrong}");
        // Frisch angezündet: Der Rauch bleibt unter der Decke, außen am Haus ist nichts davon zu sehen
        if (s.FireView.RoofOver(fireB) != 2 || s.FireView.RoofOver(fireA) != 0) Fail($"Decke über dem Feuer: {s.FireView.RoofOver(fireB)}, unter dem Schornstein {s.FireView.RoofOver(fireA)}");
        await BuildingShot(s, "kamin_06_ohne_schornstein_innen", V(Right + 4.4, 0, Z0 + 4.3), V(Right + 1, 1.3, Z0 + 3), 3);
        await BuildingShot(s, "kamin_07_ohne_schornstein_aussen", V(-2.4, 0, -7), V(Right, 2.6, Z0 + 3), 3);
        server.SetRoomSmokeForTest(roomB, 36 * 1.55); // so weit wäre es nach ein paar Minuten
        await Seconds(8);
        var (clear, thick) = (server.RoomSmokeForTest(roomA), server.RoomSmokeForTest(roomB));
        Note($"Mit Schornstein: {clear}; ohne: {thick}");
        if (clear is not { Smoke: 0, Flues: 1 }) Fail("die Stube mit Schornstein ist nicht klar");
        if (thick is not { Smoke: > 40, Flues: 0 }) Fail("die Stube ohne Schornstein ist nicht verraucht");
        await BuildingShot(s, "kamin_01_zwei_haeuser", V(-0.5, 0, 6), V(-0.5, 5.4, -9), 1.5);
        await BuildingShot(s, "kamin_02_haus_mit_rauch", V(-3, 0, 1), V(Left + 2.5, 7.4, Z0 + 3), 1.5);
        await BuildingShot(s, "kamin_03_innen_klar", V(Left + 5.6, 0, Z0 + 4.7), V(Left + 1, 1.3, Z0 + 3), 3);
        await BuildingShot(s, "kamin_05_am_kamin", V(Left + 3, 0, Z0 + 3.5), V(Left + 1, 1.3, Z0 + 3), 1);
        await BuildingShot(s, "kamin_04_innen_verraucht", V(Right + 5.6, 0, Z0 + 4.7), V(Right + 1, 1.3, Z0 + 3), 3);

        // Mündung zusetzen: Der Rauch bleibt im Haus, und die Fahne verschwindet, ohne dass jemand das Feuer anrührt
        s.Player.Teleport(V(0, 0, 0));
        server.SetBlocks((mouth, BlockIds.BrickWall));
        await Until(() => s.FireView.MouthOf(fireA) is null, 6, "zugesetzt, keine Fahne mehr");
        server.SetBlocks((mouth, BlockIds.Air));
        await Until(() => s.FireView.MouthOf(fireA) is not null, 6, "wieder offen");
        server.AirTemperatureForTest = null;
        await BuildingSite(s); // für den nächsten Schritt
    }

    /// <summary>Alle Baustoffe nebeneinander, dann die drei Bauarten von außen, von oben und von unten.</summary>
    private async Task ChimneyKinds(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        var b = new Dictionary<BlockPos, ushort>();
        for (int i = 0; i < Shapes.ChimneyMaterials.Length; i++)
        {
            int x = -9 + i % 10 * 2, z = -5 - i / 10 * 3, m = Shapes.ChimneyMaterials[i];
            b[P(x, 0, z)] = Shapes.Materials[m].Block;
            for (int y = 1; y <= 3 + i / 10; y++) b[P(x, y, z)] = Shapes.Chimney(m);
        }
        await PutBlocks(s, b, "alle Baustoffe stehen");
        await BuildingShot(s, "kamin_10_baustoffe", V(0, 1.2, 2.5), V(0, 2.4, -8), 1.2);
        await BuildingShot(s, "kamin_11_baustoffe_nah", V(-5, 1.2, -1.2), V(-5.6, 2.4, -6));

        // Unter jedem brennt ein Feuer: So sieht es in einem Dorf aus, und so viel darf es kosten
        s.Player.Teleport(V(0, 1.2, 4));
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0.2;
        await MeasureFps("Bildrate vor 30 kalten Schornsteinen", 3, _ => { });
        BlockPos[] stoves = [.. b.Keys.Where(p => p.Y == P(0, 0, 0).Y)];
        server.SetBlocks([.. stoves.Select(p => (p, BlockIds.Campfire))]);
        await Until(() => stoves.All(p => s.Client.World.GetBlock(p) == BlockIds.Campfire), 8, "Feuerstellen stehen");
        foreach (var p in stoves)
        {
            server.PutInContainerForTest(p, ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 8));
            server.LightForTest(p);
        }
        await Until(() => stoves.All(p => s.FireView.MouthOf(p) is not null), 10, "alle dreißig ziehen");
        await Seconds(5);
        await MeasureFps("Bildrate vor 30 rauchenden Schornsteinen", 3, _ => { });
        Note($"Rauch auf {s.FireView.SmokingForProbe()} (Fahnen, dichte Kerne)");
        if (s.FireView.SmokingForProbe() != (30, 10)) Fail("Die Grenze für dichten Rauch stimmt nicht");
        Shot("kamin_09_dreissig_feuer");

        // Schornstein, gemeißelter Zug und Schacht aus aufrechten Halbblöcken über je einem Feuer, dazu eine Mischung aus allen dreien
        s.Player.Teleport(V(0, 0, 0));
        await Seconds(0.3);
        await BuildingSite(s);
        b.Clear();
        int brick = MaterialAt(BlockIds.BrickWall), stone = MaterialAt((ushort)Masonry.Ashlar0);
        const int Z = -6;
        int[] at = [-6, -2, 2, 6];
        void Shaft(int x, int y, int material)
        {
            // die ganze Fläche liegt an der Zelle in der Mitte
            b[P(x, y, Z - 1)] = Shapes.Slab(material, 4);
            b[P(x, y, Z + 1)] = Shapes.Slab(material, 2);
            b[P(x - 1, y, Z)] = Shapes.Slab(material, 3);
            b[P(x + 1, y, Z)] = Shapes.Slab(material, 5);
        }
        foreach (int x in at)
        {
            b[P(x, 0, Z)] = BlockIds.Campfire;
            b[P(x, -1, Z)] = BlockIds.DryStoneWall;
        }
        for (int y = 2; y <= 5; y++)
        {
            b[P(at[0], y, Z)] = Shapes.Chimney(brick);
            Shaft(at[2], y, brick);
        }
        b[P(at[3], 2, Z)] = Shapes.Chimney(stone);
        Shaft(at[3], 4, stone);
        Shaft(at[3], 5, stone);
        await PutBlocks(s, b, "Bauarten stehen");
        var bits = Chiseled.Full();
        for (int y = 0; y < 16; y += 4)
            foreach (int x in new[] { 4, 8 })
            foreach (int z in new[] { 4, 8 }) Chiseled.Carve(bits, x, y, z, 4);
        for (int y = 2; y <= 5; y++) server.SetChiseledForTest(P(at[1], y, Z), BlockIds.BrickWall, bits);
        server.SetChiseledForTest(P(at[3], 3, Z), (ushort)Masonry.Ashlar0, bits);
        foreach (int x in at)
        {
            server.PutInContainerForTest(P(x, 0, Z), ContainerRules.FuelSlot, new ItemStack(ItemIds.Firewood, 32));
            server.LightForTest(P(x, 0, Z));
        }
        await Until(() => at.All(x => s.FireView.MouthOf(P(x, 0, Z)) == P(x, 6, Z)), 8, "alle vier Bauarten ziehen");
        await Seconds(5);
        await BuildingShot(s, "kamin_12_bauarten", V(0, 0, 3), V(0, 3.6, Z), 1.5);
        await BuildingShot(s, "kamin_13_schacht_und_mischung", V(4, 0, -0.5), V(4.2, 3.4, Z), 1);
        await BuildingShot(s, "kamin_14_gemeisselt", V(-3.6, 0, -1.5), V(-3.8, 3.4, Z), 1);

        // Von oben in den Zug, der Spieler steht auf einer Säule daneben; Feuer aus, damit kein Rauch davor steht
        b.Clear();
        foreach (int x in at)
        {
            b[P(x, 0, Z)] = BlockIds.DryStoneWall;
            for (int y = 0; y <= 5; y++) b[P(x, y, Z + 2)] = BlockIds.PinePlanks;
        }
        await PutBlocks(s, b, "Säulen stehen");
        await Seconds(5); // der letzte Rauch verzieht sich
        for (int i = 0; i < 4; i++) await BuildingShot(s, $"kamin_15_von_oben_{i + 1}", V(at[i], 6, Z + 1.75), V(at[i], 5.8, Z), 1);
        b.Clear();
        foreach (int x in at) b[P(x, 0, Z)] = BlockIds.Air;
        await PutBlocks(s, b, "frei zum Hineinsehen");
        await BuildingShot(s, "kamin_16_von_unten", V(at[0], 0, Z + 0.05), V(at[0], 3, Z), 1);
        await BuildingShot(s, "kamin_17_von_unten_mischung", V(at[3], 0, Z + 0.05), V(at[3], 3, Z), 1);
        await BuildingShot(s, "kamin_18_schraeg_von_unten", V(at[0], 0, Z + 1.1), V(at[0], 2.1, Z), 1);

        // ---------------- Hand, Fach und Lexikon ----------------
        ushort[] items = [Shapes.Chimney(brick), Shapes.Chimney(stone), Shapes.Chimney(MaterialAt(BlockIds.MudBrick)), Shapes.Chimney(MaterialAt(BlockIds.DryStoneWall)), Shapes.Chimney(MaterialAt(BlockIds.SlagBrick)), BlockIds.BrickWall];
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < items.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(items[i], 16));
        await Until(() => items.Select((id, i) => s.Client.Inventory[i].Id == id).All(ok => ok), 4, "Schornsteine im Gepäck");
        s.Client.SelectSlot(0);
        await BuildingShot(s, "kamin_20_hand", V(0, 0, 4), V(0, 1.4, -6), 1);
        s.SetInventoryOpen(true);
        s.InventoryScreen.SetSearch("schornstein");
        s.InventoryScreen.ShowRecipeOf(ItemCatalog.Shown(Shapes.Chimney(Shapes.ChimneyMaterials[0]), s.Client.Inventory));
        await Seconds(0.8);
        Shot("kamin_21_rezept");
        s.InventoryScreen.SetSearch("");
        s.InventoryScreen.ShowRecipeOf(0);
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        s.OpenLexicon(Selfcraft.Core.Help.Lexicon.HelpFor(Shapes.Chimney(brick)));
        await Seconds(0.8);
        Shot("kamin_22_lexikon");
        s.CloseLexicon();
        s.Player.Teleport(V(0, 0, 0));
        await Seconds(0.3);
    }

    /// <summary>Die Fahne über Herd, Esse, Kessel und Backofen bei Tag und Nacht; ein Feuer mitten im Raum unter der Decke, und was ein Loch darin ändert.</summary>
    private async Task ChimneyFires(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        const int Z = -7;
        ushort brick = Shapes.Chimney(MaterialAt(BlockIds.BrickWall));
        var stove = Stoves.Kinds.Last(k => k.HasFire && !k.Automatic);
        var b = new Dictionary<BlockPos, ushort>
        {
            [P(-9, 0, Z)] = Stoves.Make(stove, false, 0), [P(-3, 0, Z)] = BlockIds.Forge, [P(3, 0, Z)] = Steam.Boiler(0, rear: true, lit: false), [P(3, 0, Z + 1)] = Steam.Boiler(0, rear: false, lit: false), [P(9, 0, Z)] = BlockIds.ClayOven,
        };
        BlockPos[] fires = [P(-9, 0, Z), P(-3, 0, Z), P(3, 0, Z), P(9, 0, Z)];
        // jedes in einer Nische aus Ziegeln mit Decke, darauf der Schornstein; der Kessel braucht einen Block mehr für sein Rohr
        foreach (var f in fires)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                for (int y = 0; y < 3; y++) b[f.Offset(dx, y, -1)] = BlockIds.BrickWall;
                if (dx != 0) for (int y = 0; y < 3; y++) b[f.Offset(dx, y, 0)] = BlockIds.BrickWall;
                b[f.Offset(dx, 3, 0)] = b[f.Offset(dx, 3, -1)] = BlockIds.BrickWall;
            }
            for (int y = 3; y <= 5; y++) b[f.Offset(0, y, 0)] = brick;
        }
        await PutBlocks(s, b, "vier Feuerungen stehen");
        void Light(BlockPos at, ushort fuel)
        {
            server.PutInContainerForTest(at, ContainerRules.FuelSlot, new ItemStack(fuel, 32));
            server.LightForTest(at);
        }
        Light(fires[0], ItemIds.Firewood);
        Light(fires[1], ItemIds.Charcoal);
        Light(P(3, 0, Z + 1), ItemIds.Coal);
        Light(fires[3], ItemIds.Firewood);
        await Until(() => fires.All(f => s.FireView.MouthOf(f) == f.Offset(0, 6, 0)), 12, "alle vier rauchen oben: " + string.Join(", ", fires.Select(f => $"{BlockRegistry.Get(s.Client.World.GetBlock(f)).Key} {s.FireView.MouthOf(f)}")));
        await Seconds(5);
        await BuildingShot(s, "kamin_30_herd_esse_kessel_ofen", V(0, 0, 4), V(0, 4, Z), 1.5);
        await BuildingShot(s, "kamin_31_herd_und_esse", V(-6, 0, -2), V(-6, 3.4, Z), 1);
        await BuildingShot(s, "kamin_32_kessel", V(4.6, 0, -3), V(3, 3.2, Z), 1);
        s.Client.SendChat("/zeit 23");
        await Seconds(2);
        await BuildingShot(s, "kamin_33_nacht", V(0, 0, 4), V(0, 4, Z), 2);
        await BuildingShot(s, "kamin_34_nacht_nah", V(-6, 0, -2), V(-6, 3.8, Z), 1);
        s.Client.SendChat("/zeit 11");

        // ---------------- Mitten im Raum ----------------
        s.Player.Teleport(V(0, 0, 0));
        await Seconds(0.3);
        await BuildingSite(s);
        b.Clear();
        for (int x = -4; x <= 4; x++)
        for (int z = -10; z <= -3; z++)
        {
            b[P(x, -1, z)] = BlockIds.Planks;
            b[P(x, 3, z)] = BlockIds.Planks;
            for (int y = 0; y < 3; y++)
                if (x is -4 or 4 || z == -10) b[P(x, y, z)] = y == 0 ? BlockIds.DryStoneWall : BlockIds.PinePlanks;
        }
        var fire = P(0, 0, -7);
        b[fire] = BlockIds.Campfire;
        b[P(-3, 1, -7)] = Lamps.WallTorch(BlockIds.Torch, 3);
        b[P(3, 1, -7)] = Lamps.WallTorch(BlockIds.Torch, 1);
        await PutBlocks(s, b, "Halle mit offener Vorderseite steht");
        Light(fire, ItemIds.Firewood);
        await Until(() => s.FireView.RoofOver(fire) == 3, 5, "der Rauch endet an der Decke");
        await Seconds(4);
        await BuildingShot(s, "kamin_35_unter_der_decke", V(0, 0, -2.6), V(0, 1.7, -7), 2);
        await BuildingShot(s, "kamin_36_dach_von_oben", V(0, 4, -3.4), V(0, 4, -7), 2);
        // ein Loch in der Decke: Er steigt hinaus, sobald der Block fehlt; wieder zu, und er bleibt drinnen
        server.SetBlocks((fire.Offset(0, 3, 0), BlockIds.Air));
        await Until(() => s.FireView.RoofOver(fire) == 0, 1.5, "durch das Loch steigt er hinaus");
        await Seconds(4);
        await BuildingShot(s, "kamin_37_loch_im_dach", V(0, 4, -3.4), V(0, 4.6, -7), 2);
        s.Player.Teleport(V(0, 0, 0));
        server.SetBlocks((fire.Offset(0, 3, 0), BlockIds.Planks));
        await Until(() => s.FireView.RoofOver(fire) == 3, 1.5, "wieder zu");
        await Seconds(0.3);
    }

    /// <summary>Aufrechte Halbblöcke mit Maus und Umschalt: frei am Boden, bündig weiter, unter der Decke, an Truhe und Herd.</summary>
    private async Task UprightSlabs(GameSession s)
    {
        var server = s.Server!;
        var feet = await BuildingSite(s);
        BlockPos P(int x, int y, int z) => feet.Offset(x, y, z);
        ushort At(BlockPos p) => s.Client.World.GetBlock(p);
        Vec3d V(double x, double y, double z) => new(feet.X + 0.5 + x, feet.Y + y, feet.Z + 0.5 + z);
        void Shift(bool down) => Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Keycode = Key.Shift, ShiftPressed = down, Pressed = down });
        async Task Hold(ushort item)
        {
            server.ClearInventoryForTest("Probe");
            server.SetSlotForTest("Probe", 0, new ItemStack(item, 40));
            s.Client.SelectSlot(0);
            await Until(() => s.Client.Inventory[0].Id == item, 4, "in der Hand");
        }
        // Umschalt kommt im selben Bild wie der Klick: So muss auch der Server davon wissen
        async Task Click(string what, Vec3d from, Vec3d to, BlockPos at, ushort expected)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
            await Seconds(0.4);
            Shift(true);
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = true });
            await Seconds(0.1);
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = false });
            for (double t = 0; t < 3 && At(at) != expected; t += 0.1) await Seconds(0.1);
            Shift(false);
            if (At(at) != expected) Fail($"{what}: dort ist {BlockRegistry.Get(At(at)).Key} statt {BlockRegistry.Get(expected).Key}");
            if (s.InventoryScreen.IsOpen) { Fail($"{what}: ein Fenster ging auf"); s.InventoryScreen.Close(); }
            await Seconds(0.2);
        }

        int oak = 0, brick = MaterialAt(BlockIds.BrickWall);
        const int N = 2, E = 3, S = 4, W = 5;
        var stove = Stoves.Kinds.First(k => k.HasFire);
        await PutBlocks(s, new Dictionary<BlockPos, ushort>
        {
            [P(4, 0, -3)] = BlockIds.Chest, [P(6, 0, -3)] = Stoves.Make(stove, false, 2), [P(8, 0, -3)] = BlockIds.ClayOven,
            [P(-5, 2, -3)] = BlockIds.Planks, [P(-5, 2, -2)] = BlockIds.Planks,
        }, "Truhe, Herd und Decke stehen");
        await Hold(Shapes.Slab(oak));
        await Click("frei, Nordkante", V(0, 0, 0), V(0, 0, -2.4), P(0, 0, -2), Shapes.Slab(oak, N));
        await Click("frei, Südkante", V(-2, 0, 0), V(-2, 0, -1.62), P(-2, 0, -2), Shapes.Slab(oak, S));
        await Click("frei, Ostkante", V(1.9, 0, 0.4), V(2.42, 0, -2), P(2, 0, -2), Shapes.Slab(oak, E));
        await Click("frei, Westkante", V(-4, 0, 0.4), V(-4.42, 0, -2), P(-4, 0, -2), Shapes.Slab(oak, W));
        await Click("auf die innere Fläche: voll", V(-2, 0, -4), V(-2, 0.5, -2), P(-2, 0, -2), BlockIds.Planks);
        await Click("auf den Boden gegenüber: voll", V(-3.4, 0, 0.2), V(-3.75, 0, -2), P(-4, 0, -2), BlockIds.Planks);
        await Click("daneben bündig", V(1.6, 0, -1.2), V(0.5, 0.25, -2.3), P(1, 0, -2), Shapes.Slab(oak, N));
        await Click("darüber bündig", V(0, 0, -0.9), V(0, 1, -2.3), P(0, 1, -2), Shapes.Slab(oak, N));
        await Click("unter der Decke", V(-5, 0, -0.4), V(-5, 2, -1.62), P(-5, 1, -2), Shapes.Slab(oak, S));
        await Click("an der Truhe", V(4, 0, 0), V(4, 0.4, -2.55), P(4, 0, -2), Shapes.Slab(oak, N));
        await Click("am Herd", V(6, 0, 0), V(6, 0.4, -2.55), P(6, 0, -2), Shapes.Slab(oak, N));
        await Click("am Ofen", V(8, 0, 0), V(8, 0.4, -2.55), P(8, 0, -2), Shapes.Slab(oak, N));
        await Hold(Shapes.Chimney(brick));
        await Click("Schornstein auf den Herd", V(6, 0, -0.6), V(6, 0.98, -3), P(6, 1, -3), Shapes.Chimney(brick));
        await BuildingShot(s, "halb_01_selbst_gesetzt", V(1, 0, 3), V(1, 0.6, -2.5));
        server.ClearInventoryForTest("Probe");

        // Was damit geht: ein Pferch, ein Raumteiler mit Durchgang und ein Fenstersims
        s.Player.Teleport(V(0, 0, 0));
        await Seconds(0.3);
        await BuildingSite(s);
        int walnut = MaterialAt(BlockIds.WalnutPlanks), lime = MaterialAt((ushort)(Masonry.Ashlar0 + 4)), mud = MaterialAt(BlockIds.MudBrick);
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -7; x <= -3; x++)
            for (int y = 0; y < 3; y++)
                if (x != -5 || y == 2) b[P(x, y, -4)] = Shapes.Slab(walnut, N);
        for (int z = -8; z <= -5; z++)
            for (int y = 0; y < 3; y++) b[P(-2, y, z)] = Shapes.Slab(lime, W);
        for (int x = 1; x <= 6; x++)
        {
            b[P(x, 0, -7)] = Shapes.Slab(brick, N);
            if (x is 1 or 6) b[P(x, 1, -7)] = Shapes.Slab(brick, N);
        }
        for (int z = -6; z <= -4; z++) (b[P(1, 0, z)], b[P(6, 0, z)]) = (Shapes.Slab(mud, W), Shapes.Slab(mud, E));
        await PutBlocks(s, b, "dünne Mauern stehen");
        await BuildingShot(s, "halb_02_duenne_mauern", V(0, 0, 2), V(-0.5, 1, -6), 1);
        await BuildingShot(s, "halb_03_duenne_mauer_nah", V(-4, 0, -1.4), V(-3.4, 1.2, -5.5), 1);
    }
}
