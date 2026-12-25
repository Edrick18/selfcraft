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
/// Kühlen ohne Strom: Eis hacken und Schnee schaufeln, Fass und Eimer mit Eis vom frischen Eis bis zum Wasser, ein kühler Raum, Eistruhe und Eisschrank zu und offen neben Truhe, Fass und Kühlschrank.
/// Bernd macht sie auf, damit man ohne Fenster davor hineinsieht.
/// </summary>
public partial class Probe
{
    private async Task IceboxLook(GameSession s)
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
        ItemStack I(ushort id, int count = 1) => new(id, count);
        string Look() => s.Hud.LookAtText.Replace("\n", " / ");

        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        // ---------------- Aufbau: Vorratsecke vor einer Mauer, dahinter Teich und Schnee ----------------
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -12; x <= 12; x++)
        for (int z = -9; z <= 12; z++)
        {
            for (int y = -4; y <= -2; y++) b[P(x, y, z)] = BlockIds.Granite;
            b[P(x, -1, z)] = z is >= -5 and <= -2 ? BlockIds.Planks : Soil.Grass(2);
            for (int y = 0; y <= 9; y++) b[P(x, y, z)] = BlockIds.Air;
        }
        for (int x = -10; x <= 10; x++)
        for (int y = 0; y <= 2; y++) b[P(x, y, -6)] = x is -10 or 0 or 10 ? BlockIds.Log : BlockIds.BrickWall;
        BlockPos plain = P(-8, 0, -5), chest = P(-7, 0, -5), barrel = P(-6, 0, -5), pail = P(-5, 0, -5), bare = P(-3, 0, -5), cabinet = P(3, 0, -5), empty = P(5, 0, -5), fridge = P(2, 0, -5);
        b[plain] = BlockIds.Chest;
        b[barrel] = BlockIds.Barrel;
        b[chest] = b[bare] = BlockIds.IceChest;
        b[pail] = BlockIds.StandingBucket;
        b[fridge] = Facings.Make(BlockIds.Fridge, 0);
        b[cabinet] = b[empty] = BlockIds.IceCabinet;
        b[cabinet.Offset(0, 1, 0)] = b[empty.Offset(0, 1, 0)] = BlockIds.IceCabinetTop;
        BlockPos side = P(-10, 0, -2), sideCabinet = P(10, 0, -2); // quer gestellt
        b[side] = (ushort)(BlockIds.IceChest + 3);
        b[sideCabinet] = (ushort)(BlockIds.IceCabinet + 1);
        b[sideCabinet.Offset(0, 1, 0)] = (ushort)(BlockIds.IceCabinetTop + 1);
        // Fass und Eimer: leer, frisches Eis, halb geschmolzen, gleich geschmolzen, nur Wasser, Schnee
        BlockPos[] tubs = [.. Enumerable.Range(0, 6).Select(i => P(-3 + i, 0, 1))], pails = [.. Enumerable.Range(0, 6).Select(i => P(-3 + i, 0, 2))];
        foreach (var p in tubs) b[p] = BlockIds.Barrel;
        foreach (var p in pails) b[p] = BlockIds.StandingBucket;
        for (int x = -9; x <= -5; x++) // Teich
        for (int z = 5; z <= 9; z++)
        {
            b[P(x, -2, z)] = BlockIds.Water;
            b[P(x, -1, z)] = z == 9 ? IceFloes.Make(x % 2 == 0) : x == -5 ? BlockIds.SnowyIce : BlockIds.Ice;
        }
        for (int x = 1; x <= 9; x++) // Schnee und Firn
        for (int z = 5; z <= 10; z++)
        {
            if (z >= 9) b[P(x, 0, z)] = b[P(x, -1, z)] = BlockIds.Firn;
            else b[P(x, 0, z)] = BlockIds.SnowLayer;
        }
        BlockPos shelf = P(-9, 0, 1);
        b[shelf] = (ushort)(Shelves.Board + 4);
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => Icebox.IsChest(At(chest)) && Icebox.IsCabinetTop(At(empty.Offset(0, 1, 0))) && At(pails[5]) == BlockIds.StandingBucket && At(P(9, 0, 8)) == BlockIds.SnowLayer, 15, "Vorratsecke steht");
        ItemStack[] goods = [I(ItemIds.RawMeat, 8), I(ItemIds.Bread, 4), I(ItemIds.Carrot, 12), I(ItemIds.Berries, 20), I(ItemIds.Cheese, 2), I(ItemIds.RawPoultry, 4), I(ItemIds.Onion, 9), I(ItemIds.Bread, 2), I(ItemIds.RawMeat, 2)];
        for (int i = 0; i < goods.Length; i++)
            foreach (var p in (BlockPos[])[chest, bare, side, cabinet, empty, sideCabinet])
                if (p != empty || i < 3) server.PutInContainerForTest(p, i, goods[i]);
        server.PutInContainerForTest(chest, Icebox.ChestSlots, I(ItemIds.IceLump, 28));
        server.PutInContainerForTest(side, Icebox.ChestSlots, I(ItemIds.Snow, 20));
        server.PutInContainerForTest(cabinet, Icebox.CabinetSlots, I(ItemIds.IceLump, 24));
        server.PutInContainerForTest(sideCabinet, Icebox.CabinetSlots, I(ItemIds.Snow, 12));
        void Fill(BlockPos at, IceVessels.Vessel v, double water, double ice, double snow = 0)
        {
            int Of(double part) => (int)Math.Round(part * v.Size);
            if (water > 0) server.PutInContainerForTest(at, v.Liquid, I(ItemIds.WaterLiquid, Of(water)));
            if (ice > 0) server.PutInContainerForTest(at, v.Ice, I(ItemIds.IceLump, Of(ice)));
            if (snow > 0) server.PutInContainerForTest(at, v.Snow, I(ItemIds.Snow, Of(snow)));
        }
        foreach (var (row, v) in new[] { (tubs, IceVessels.Barrel), (pails, IceVessels.Bucket) })
        {
            Fill(row[1], v, 0, 1);
            Fill(row[2], v, 0.5, 0.5);
            Fill(row[3], v, 0.8, 0.2);
            Fill(row[4], v, 1, 0);
            Fill(row[5], v, 0.1, 0.2, 0.6);
        }
        Fill(barrel, IceVessels.Barrel, 0.6, 0.24);
        Fill(pail, IceVessels.Bucket, 0.3, 0.6);
        ItemStack iced = IceVessels.Pack([I(ItemIds.WaterLiquid, 3), I(ItemIds.IceLump, 6), ItemStack.Empty], 0);
        ItemStack[] things = [I(ItemIds.IceLump, 4), I(ItemIds.Snow, 4), iced, I(BlockIds.IceChest), I(BlockIds.IceCabinet), I(ItemIds.Bucket)];
        for (int i = 0; i < things.Length; i++) server.PutInContainerForTest(shelf, i, things[i]);
        foreach (var p in (BlockPos[])[chest, cabinet, barrel, pail]) Note($"Luft an {p}: {server.StoreClimateAt(p)?.Temperature:0.0} °C");
        await Until(() => s.Client.Displays.TryGetValue(chest, out var d) && Icebox.View(d).Kind == Icebox.HasLumps, 6, "alle sehen das Eis");
        await Seconds(1.5);

        // ---------------- Geschlossen ----------------
        await Picture("eis_01_truhe_eistruhe_fass_eimer", V(-6.6, 0, -2.2), V(-6.6, 0.45, -5), 1.2);
        await Picture("eis_02_eistruhe_schraeg", V(-5.6, 0, -3.3), V(-7, 0.4, -5));
        await Near("eis_03_eistruhe_nah", V(-5.9, 1.05, -3.6), V(-7, 0.4, -5), 45);
        await Picture("eis_04_eisschrank_neben_kuehlschrank", V(3.4, 0, -2.0), V(3.4, 0.9, -5));
        await Near("eis_05_eisschrank_nah", V(4.4, 1.5, -3.2), V(3, 0.95, -5), 50);
        await Aim(V(-7, 0, -3), V(-7, 0.4, -5));
        await Until(() => Look().Contains("Eis reicht noch"), 4, "beim Anschauen der Eistruhe steht die Restzeit");
        Note("Blickziel Eistruhe: " + Look());
        Shot("eis_06_infofeld_eistruhe");
        await Aim(V(3, 0, -3), V(3, 1.4, -5));
        await Until(() => Look().Contains("Eis reicht noch"), 4, "auch an der oberen Hälfte des Eisschranks");
        Note("Blickziel Eisschrank oben: " + Look());
        await Aim(V(-3, 0, -3), V(-3, 0.4, -5));
        await Until(() => Look().Contains("Kein Eis"), 4, "ohne Eis steht das da");
        Note("Blickziel ohne Eis: " + Look());

        // ---------------- Offen ----------------
        using (var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10)))
        {
            void PollBernd() => bernd.Poll(_ => { });
            GetTree().ProcessFrame += PollBernd;
            try
            {
                async Task Open(BlockPos p, Vec3d from)
                {
                    bernd.CloseInventory();
                    s.Client.SendChat(FormattableString.Invariant($"/tp {from.X} {from.Y} {from.Z} Bernd"));
                    await Seconds(0.5);
                    bernd.SendMove(from, 0, 0);
                    await Until(() => server.PositionForTest("Bernd") is { } at && (at - from).Length < 1.2, 5, "Bernd steht an seinem Platz");
                    bernd.UseBlock(p);
                    await Until(() => bernd.Container is { } c && c.Pos == p, 5, "Bernd schaut hinein");
                    await Until(() => s.IceboxView.LidAt(p) == 1, 4, "es steht offen");
                    await Seconds(0.4);
                }
                await Open(chest, V(-7, 0, -8));
                await Picture("eis_10_eistruhe_offen", V(-7, 0, -3.4), V(-7, 0.35, -5));
                await Near("eis_11_eistruhe_hinein", V(-6.3, 1.7, -4.1), V(-7, 0.3, -5.05), 55);
                await Near("eis_12_eistruhe_seite", V(-5.3, 1.35, -3.5), V(-7, 0.7, -5), 50);
                await Open(bare, V(-3, 0, -8));
                await Near("eis_13_eistruhe_ohne_eis", V(-2.4, 1.7, -4.0), V(-3, 0.3, -5.05), 55);
                await Open(side, V(-12, 0, -2));
                await Near("eis_14_eistruhe_quer_schnee", V(-8.9, 1.7, -2.6), V(-10, 0.3, -2), 55);
                await Open(cabinet, V(3, 0, -8));
                await Picture("eis_20_eisschrank_offen", V(3.2, 0, -2.5), V(3.1, 0.9, -5));
                await Near("eis_21_eisschrank_eisfach", V(3.3, 1.75, -3.5), V(3, 1.55, -5), 45);
                await Near("eis_22_eisschrank_vorraete", V(3.4, 1.2, -3.2), V(3, 0.7, -5), 45);
                await Near("eis_23_eisschrank_seite", V(4.9, 1.6, -3.2), V(3.1, 1, -5), 55);
                await Open(sideCabinet, V(12, 0, -2));
                await Near("eis_24_eisschrank_quer_schnee", V(7.9, 1.6, -2.3), V(10, 1, -2), 55);
                bernd.CloseInventory();
                await Until(() => s.IceboxView.LidAt(sideCabinet) == 0, 4, "die Türen fallen zu");
            }
            finally { GetTree().ProcessFrame -= PollBernd; }
        }

        // ---------------- Fass und Eimer mit Eis ----------------
        string[] states = ["leer", "frisch", "halb", "gleich_geschmolzen", "wasser", "schnee"];
        await Picture("eis_30_faesser_und_eimer", V(-0.5, 0.9, 4.6), V(-0.5, 0.3, 1.4), 1.0);
        await Near("eis_30_von_oben", V(-0.5, 4.2, 3.6), V(-0.5, 0.3, 1.5), 60);
        for (int i = 0; i < states.Length; i++)
        {
            await Near($"eis_31_fass_{i}_{states[i]}", V(-3 + i + 0.35, 2.0, 2.0), V(-3 + i, 0.75, 1), 50);
            await Near($"eis_32_eimer_{i}_{states[i]}", V(-3 + i + 0.2, 1.25, 2.75), V(-3 + i, 0.3, 2), 45);
        }
        // Umschalt und Rechtsklick mit leerer Hand, wie am Rechner: das Fenster, das Eis bleibt darin
        await Aim(V(-1, 0, -1), V(-1, 0.85, 1), 0.8);
        void Press(bool down)
        {
            Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.Shift, Keycode = Key.Shift, ShiftPressed = down, Pressed = down });
            Input.ParseInputEvent(new InputEventMouseButton { Device = MouseCapture.ProbeDevice, ButtonIndex = MouseButton.Right, Pressed = down });
        }
        int iced0 = server.IceVesselForTest(tubs[2])!.Value.Lumps;
        Press(true);
        await Seconds(0.15);
        Press(false);
        await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { Kind: ContainerKind.Barrel } c && c.Pos == tubs[2], 4, "Umschalt und leere Hand öffnen das Fass mit Eis");
        await Seconds(0.6);
        if (server.IceVesselForTest(tubs[2])!.Value.Lumps < iced0 - 1) Fail("das Eis ist nicht mehr im Fass");
        Shot("eis_35_fenster_mit_umschalt");
        s.SetInventoryOpen(false);
        await Seconds(0.4);

        async Task Reads(BlockPos at, Vec3d from, Vec3d to, params string[] parts)
        {
            await Aim(from, to);
            await Until(() => parts.All(Look().Contains), 4, $"im Infofeld steht „{string.Join("“ und „", parts)}“: {Look()}");
            Note($"Blickziel {At(at)}: {Look()}");
        }
        await Reads(tubs[2], V(-1, 0, -1), V(-1, 0.85, 1), " Eis · ", " l Wasser · ", "reicht noch");
        Shot("eis_33_infofeld_fass");
        await Reads(tubs[4], V(1, 0, -1), V(1, 0.85, 1), "50 l Wasser");
        await Reads(pails[2], V(-1, 0, 4), V(-1, 0.25, 2), " Eis · ", " l Wasser · ", "reicht noch");
        Shot("eis_34_infofeld_eimer");
        await Reads(pails[4], V(1, 0, 4), V(1, 0.25, 2), "10 l Wasser");

        // ---------------- Eis hacken und Schnee schaufeln ----------------
        ushort pick = ItemRegistry.All.First(i => i.Tool is { Kind: ToolKind.Pickaxe }).Id, shovel = ItemRegistry.All.Where(i => i.Tool?.Kind == ToolKind.Shovel).OrderBy(i => i.Tool!.Tier).First().Id;
        server.SetSlotForTest("Probe", 0, I(pick));
        server.SetSlotForTest("Probe", 1, I(shovel));
        await Until(() => s.Client.Inventory[1].Id == shovel, 4, "Werkzeug im Gepäck");
        s.Client.SelectSlot(0);
        await Picture("eis_40_teich", V(-7, 0, 2.2), V(-7, -0.5, 6.5), 1.0);
        Note("Blickziel Eis: " + Look());
        foreach (var p in (BlockPos[])[P(-7, -1, 6), P(-6, -1, 6), P(-5, -1, 7)]) s.Client.RequestBreak(p);
        await Until(() => At(P(-7, -1, 6)) == BlockIds.Water && At(P(-6, -1, 6)) == BlockIds.Water, 6, "das Loch ist Wasser");
        await Seconds(1.0);
        Shot("eis_41_gehackt");
        await Near("eis_42_klumpen", V(-6.6, 1.3, 4.0), V(-6.5, -0.1, 6), 50);
        server.SetBlocks([(P(-7, -1, 5), BlockIds.Granite), (P(-7, 0, 5), BlockIds.Ice)]); // Eis auf festem Boden
        await Until(() => At(P(-7, 0, 5)) == BlockIds.Ice, 4, "Eisblock liegt");
        s.Client.RequestBreak(P(-7, 0, 5));
        await Seconds(1.0);
        await Near("eis_43_klumpen_am_boden", V(-6.4, 0.9, 3.7), V(-7, 0.1, 5), 45);
        await Aim(V(-6, 0, 10.4), V(-6, -0.75, 9), 0.6);
        Note("Blickziel Scholle: " + Look());
        Shot("eis_44_scholle");
        s.Client.SelectSlot(1);
        await Picture("eis_45_schnee", V(4, 0, 2.6), V(4, 0, 6), 1.0);
        Note("Blickziel Schnee: " + Look());
        foreach (var p in (BlockPos[])[P(3, 0, 5), P(4, 0, 5), P(5, 0, 5), P(4, 0, 6)]) s.Client.RequestBreak(p);
        await Until(() => At(P(4, 0, 6)) == BlockIds.Air, 5, "Schnee ist weg");
        await Seconds(0.8);
        await Near("eis_46_schnee_geschaufelt", V(4.6, 1.3, 3.4), V(4, 0, 5.4), 50);
        s.Player.Teleport(V(4, 0, 7));
        await Seconds(0.4);
        s.Client.RequestBreak(P(4, 0, 9));
        await Until(() => At(P(4, 0, 9)) == BlockIds.Air, 5, "Firn ist weg");
        await Seconds(0.8);
        await Near("eis_47_firn", V(4.9, 1.2, 7.2), V(4, 0.1, 8.8), 50);
        await Seconds(0.8);
        Note($"aufgehoben: {Enumerable.Range(0, s.Client.Inventory.Size).Sum(i => s.Client.Inventory[i].Id == ItemIds.Snow ? s.Client.Inventory[i].Count : 0)} Schnee");

        // ---------------- Gegenstände, Fenster, Lexikon ----------------
        // Von Hand: Eis in den Eimer, ihn aufheben und woanders hinstellen
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, I(ItemIds.IceLump, 20));
        await Until(() => s.Client.Inventory[0].Id == ItemIds.IceLump, 4, "Eis in der Hand");
        s.Client.SelectSlot(0);
        await Aim(V(-3, 0, 4), V(-3, 0.25, 2));
        s.Client.UseBlock(pails[0], sneak: true);
        await Until(() => s.Client.Inventory[0].Count == 10 && server.IceVesselForTest(pails[0]) is { Lumps: 10 }, 4, "zehn Klumpen passen in den Eimer");
        server.SetSlotForTest("Probe", 0, ItemStack.Empty);
        await Until(() => s.Client.Inventory[0].IsEmpty, 4, "leere Hand");
        s.Client.UseBlock(pails[0]);
        await Until(() => s.Client.Inventory[0].Id == ItemIds.IceBucket && At(pails[0]) == BlockIds.Air, 4, "aufgehoben");
        await Picture("eis_48_eimer_in_der_hand", V(-3, 0, 4), V(-2.4, 0.9, 1), 0.7);
        s.Client.UseBlock(P(-3, -1, 3), sneak: true);
        await Until(() => At(P(-3, 0, 3)) == BlockIds.StandingBucket && s.Client.Inventory[0].IsEmpty, 4, "wieder hingestellt");
        await Picture("eis_49_eimer_hingestellt", V(-3.6, 0, 4.6), V(-3, 0.3, 3), 1.0);

        await Picture("eis_50_regal", V(-9, 0, 2.8), V(-9, 0.45, 1), 1.0);
        await Near("eis_51_regal_nah", V(-9, 1.1, 2.6), V(-9, 0.45, 0.9), 48);
        server.ClearInventoryForTest("Probe");
        ItemStack[] held = [I(ItemIds.IceLump, 12), I(ItemIds.Snow, 12), iced, I(BlockIds.IceChest), I(BlockIds.IceCabinet)];
        for (int i = 0; i < held.Length; i++) server.SetSlotForTest("Probe", i, held[i]);
        await Until(() => s.Client.Inventory[held.Length - 1].Id == BlockIds.IceCabinet, 4, "alles im Gepäck");
        for (int i = 0; i < held.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Picture($"eis_52_hand_{i}", V(0, 0, 4), V(0, 0.9, 1), 0.7);
        }
        async Task Window(BlockPos p, ContainerKind kind, Vec3d from, string name)
        {
            await Aim(from, new Vec3d(p.X + 0.5, p.Y + 0.4, p.Z + 0.5));
            s.Client.UseBlock(p);
            await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { } c && c.Kind == kind, 4, $"Fenster: {name}");
            await Seconds(1.0);
            Note($"{name}: {s.Client.Container!.Info.Replace("\n", " / ")}");
            Shot($"eis_fenster_{name}");
            s.SetInventoryOpen(false);
            await Seconds(0.4);
        }
        await Window(chest, ContainerKind.IceChest, V(-7, 0, -3), "eistruhe");
        await Window(bare, ContainerKind.IceChest, V(-3, 0, -3), "ohne_eis");
        await Window(cabinet, ContainerKind.IceCabinet, V(3, 0, -3), "eisschrank");
        await Window(tubs[2], ContainerKind.Barrel, V(-1, 0, -1), "fass_mit_eis");
        await Window(tubs[4], ContainerKind.Barrel, V(1, 0, -1), "fass_mit_wasser");
        await Window(plain, ContainerKind.Chest, V(-8, 0, -3), "truhe");
        foreach (var (page, name) in new[] { ("guide:eis", "eis"), ("guide:raumwaerme", "raumwaerme"), ($"item:{ItemIds.Bucket}", "eimer"), ($"item:{ItemIds.IceLump}", "klumpen"), ($"item:{BlockIds.IceChest}", "eistruhe") })
        {
            s.OpenLexicon(page);
            await Until(() => s.LexiconScreen.IsOpen, 3, "Lexikon offen");
            await Seconds(0.8);
            Shot($"eis_lexikon_{name}");
        }
        foreach (var (page, title, name) in new[] { ("guide:eis", "Fass und Eimer mit Eis", "eis_gefaesse"), ("guide:raumwaerme", "Mit Eis kühlen", "raum_kuehlen"), ("guide:eis", "Ein Eiskeller für den Sommer", "eis_keller"), ("guide:vorraete", "Kühl lagern", "vorraete_stufen") })
        {
            s.OpenLexicon(page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == page, 3, "Lexikon offen");
            await Seconds(0.4);
            var (scroll, head) = s.LexiconScreen.FindChildren("*", nameof(ScrollContainer), true, false).OfType<ScrollContainer>()
                .Select(c => (Scroll: c, Head: c.FindChildren("*", nameof(Label), true, false).OfType<Label>().LastOrDefault(l => l.Text == title))).LastOrDefault(x => x.Head is not null); // links steht das Verzeichnis
            if (head is null) Fail($"die Überschrift „{title}“ fehlt");
            else scroll.ScrollVertical = (int)(head.GlobalPosition.Y - scroll.GlobalPosition.Y) + scroll.ScrollVertical - 40;
            await Seconds(0.4);
            Shot($"eis_lexikon_{name}");
        }
        foreach (bool down in (bool[])[true, false])
            Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.H, Keycode = Key.H, Pressed = down });
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");

        // ---------------- Hinstellen und Abbauen von Hand, abends ----------------
        await Aim(V(8, 0, 2.5), V(8, 0, 0.5));
        s.Client.SelectSlot(4);
        await Seconds(0.3);
        s.Client.RequestPlace(P(8, 0, 1));
        await Until(() => Icebox.IsCabinet(At(P(8, 0, 1))) && Icebox.IsCabinetTop(At(P(8, 1, 1))), 4, "selbst hingestellt, die obere Hälfte darüber");
        await Picture("eis_60_selbst_gesetzt", V(8.6, 0, 3.6), V(8, 0.8, 1));
        s.Client.RequestBreak(P(8, 1, 1));
        await Until(() => At(P(8, 0, 1)) == BlockIds.Air && At(P(8, 1, 1)) == BlockIds.Air, 6, "mit einer Hälfte geht die andere");
        s.Client.SendChat("/zeit 21");
        await Seconds(1.2);
        await Picture("eis_70_nacht", V(-6.4, 0, -2.4), V(-6.6, 0.5, -5), 1.0);
        s.Client.SendChat("/zeit 10");
    }
}
