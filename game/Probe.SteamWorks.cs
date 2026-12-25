using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Industrie, Dampf: ein Kesselhaus mit Leitung, zwei Dampfmaschinen ohne eigenes Feuer, ein Dampfhammer über seinem Amboss und ein geheizter Raum.
/// Geprüft wird, was der Spieler sieht: Zeiger, Ventil, Bär, Funken; dazu Bilder von allen Seiten, die Fenster und das Lexikon.
/// </summary>
public partial class Probe
{
    private async Task SteamWorks(GameSession s)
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
        async Task Aim(Vec3d from, Vec3d to)
        {
            s.Player.Teleport(from);
            double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
            s.Player.Body.Yaw = MathF.Atan2((float)-x, (float)-z);
            s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
            await Seconds(0.3);
        }
        async Task Expect(Func<bool> ok, double seconds, string what)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (!ok() && DateTime.UtcNow < end) await Seconds(0.01);
            if (!ok()) Fail($"{what} (nach {seconds} s)");
        }

        server.AirTemperatureForTest = -4;
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 10");
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        // ---------------- Aufbau ----------------
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -17; x <= 14; x++)
        for (int z = -14; z <= 8; z++)
        {
            for (int y = -4; y <= -2; y++) b[P(x, y, z)] = BlockIds.Granite;
            b[P(x, -1, z)] = z > 2 || x is < -15 or > 11 || z < -12 ? Soil.Grass(2) : BlockIds.BrickWall;
            for (int y = 0; y <= 12; y++) b[P(x, y, z)] = BlockIds.Air;
        }
        ushort main = BlockIds.SteamMain;
        BlockPos boiler = P(-3, 0, -5), rear = P(-3, 0, -6), anvil = P(1, 0, -5), hammer = P(1, 1, -5);
        // Kessel mit Feuertür nach Süden; Speisewasser kommt hinten aus dem Boden
        b[boiler] = Steam.Boiler(0, rear: false, lit: false);
        b[rear] = Steam.Boiler(0, rear: true, lit: false);
        b[P(-3, -1, -6)] = BlockIds.Water;
        b[P(-3, 0, -7)] = b[P(-3, 0, -8)] = BlockIds.WaterPipe;
        // Vom Dom hinauf und nach Osten, dem Hammer aufs Haupt, weiter zu den Maschinen
        b[P(-3, 1, -5)] = b[P(-3, 2, -5)] = main;
        for (int x = -3; x <= 4; x++) b[P(x, 3, -5)] = main;
        for (int y = 0; y <= 2; y++) b[P(4, y, -5)] = main;
        for (int z = -4; z <= -1; z++) b[P(4, 0, z)] = main;
        ushort engine = Facings.Make(BlockIds.SteamEngine, 2);
        BlockPos[] engines = [P(5, 0, -4), P(5, 0, -1)];
        foreach (var e in engines) b[e] = engine;
        b[anvil] = Facings.Make(BlockIds.Anvil, 0);
        b[hammer] = BlockIds.SteamHammer;
        b[hammer.Offset(0, 1, 0)] = BlockIds.SteamHammerTop;
        // Raum im Westen: 6 × 3 × 5 Blöcke, zwei Heizkörper an der Ostwand, Fenster nach Süden
        for (int x = -14; x <= -7; x++)
        for (int z = -9; z <= -3; z++)
        for (int y = -1; y <= 3; y++)
            b[P(x, y, z)] = y is -1 or 3 || x is -14 or -7 || z is -9 or -3 ? (y == 1 && z == -3 && x is -11 or -10 ? Glazing.Pane : BlockIds.Planks) : BlockIds.Air;
        for (int x = -7; x <= -4; x++) b[P(x, 0, -6)] = main;
        BlockPos standing = P(-8, 0, -7), hanging = P(-8, 1, -5);
        b[P(-8, 0, -6)] = b[P(-8, 1, -6)] = main;
        b[standing] = Steam.RadiatorBlock(1, standing: true, warm: false);
        foreach (var (lx, lz) in ((int, int)[])[(-12, -8), (-9, -8), (-12, -4), (-9, -4)]) b[P(lx, 2, lz)] = Lamps.WallTorch(BlockIds.Torch, lz == -8 ? 0 : 2);
        b[P(-10, 0, -7)] = b[P(-10, 0, -5)] = BlockIds.OilLamp;
        b[P(-9, 0, -4)] = BlockIds.Chest;
        server.SetBlocks([.. b.Select(p => (p.Key, p.Value))]);
        await Until(() => At(hammer.Offset(0, 1, 0)) == BlockIds.SteamHammerTop && Steam.IsRadiator(At(standing)) && Steam.IsBoiler(At(rear)) && At(P(4, 0, -1)) == main, 15, "Kesselhaus steht");
        await Seconds(1.5);
        var view = s.SteamView;

        // ---------------- 1. Kalt ----------------
        await Picture("dampf_01_kalt_vorn", V(-3, 0, -2.6), V(-3, 0.6, -5), 1.0);
        if (view.GaugeAt(boiler) is not < 0.01) Fail($"Der Zeiger steht kalt nicht auf null: {view.GaugeAt(boiler)}");
        if (view.RamAt(hammer) is not > SteamHammerMotion.Travel - 0.1f) Fail($"Der Bär steht ohne Dampf nicht oben: {view.RamAt(hammer)}");

        // ---------------- 2. Unter Dampf ----------------
        server.PutInContainerForTest(boiler, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 60));
        server.LightForTest(boiler);
        await Expect(() => server.BoilerForTest(boiler).Pressure > 0.02, 15, "Der Kessel baut keinen Druck auf");
        server.SetPressureForTest(boiler, 0.62);
        await Expect(() => engines.All(e => Facings.Base(At(e)) == BlockIds.SteamEngineLit), 8, "Die Dampfmaschinen laufen nicht mit Dampf aus der Leitung");
        await Expect(() => Modern.IsOn(At(standing)), 8, "Der Heizkörper wird nicht warm");
        await Expect(() => Math.Abs((view.GaugeAt(boiler) ?? 0) - 0.62) < 0.05, 5, "Der Zeiger folgt dem Druck nicht");
        await Picture("dampf_02_kessel_vorn", V(-2.6, 0, -3.1), V(-3, 0.55, -5), 1.5);
        await Picture("dampf_03_kessel_seite", V(-0.6, 0, -4.4), V(-3, 0.7, -5.5));
        await Picture("dampf_04_kessel_hinten", V(-1.2, 0, -8.6), V(-3, 0.8, -6));
        await Picture("dampf_05_kessel_oben", V(-5.2, 1.6, -3.6), V(-3, 0.9, -5.8));
        await Picture("dampf_06_totale", V(2.5, 0, 3.4), V(-1, 1.6, -5), 1.0);
        await Picture("dampf_07_totale_ost", V(8.6, 0.6, -7.4), V(0, 1.2, -4), 1.0);

        // ---------------- 3. Das Ventil ----------------
        // Solange jemand Dampf nimmt, hält der Zugregler den Druck knapp unter voll. Erst ohne Abnehmer öffnet das Ventil: beide Leitungen vom Kessel trennen
        server.SetBlocks((P(-3, 1, -5), BlockIds.Air), (P(-4, 0, -6), BlockIds.Air));
        await Expect(() => engines.All(e => Facings.Base(At(e)) == BlockIds.SteamEngine), 8, "Ohne Leitung laufen die Dampfmaschinen weiter");
        await Aim(V(-0.4, 0, -3.2), V(-3, 1.7, -5.8));
        server.SetPressureForTest(boiler, 0.9999);
        await Expect(() => view.PlumeAt(boiler), 25, "Das Sicherheitsventil bläst nicht ab");
        await Seconds(0.9);
        Shot("dampf_08_ventil");
        Note($"Druck {server.BoilerForTest(boiler)}, Zeiger {view.GaugeAt(boiler):0.000}");
        await Expect(() => !view.PlumeAt(boiler), 25, "Das Sicherheitsventil schließt nicht wieder");
        server.SetPressureForTest(boiler, 0.8);
        server.SetBlocks((P(-3, 1, -5), main), (P(-4, 0, -6), main));

        // ---------------- 4. Der Dampfhammer ----------------
        var pick = Forging.For(Metals.Ingot(Metal.Iron)).Single(r => r.Output.Id == Metals.Tool(Metal.Iron, MetalTool.Pickaxe));
        server.SetContainerSettingForTest(anvil, pick.Id + 1, 0);
        void Piece() => server.PutInContainerForTest(anvil, ContainerRules.AnvilInputSlot, Heat.With(new ItemStack(ItemIds.Bloom, 1), 1250));
        await Picture("dampf_10_hammer_ruht", V(2.9, 0, -2.6), V(1, 1.3, -5));
        Piece();
        await Expect(() => s.Client.WorksRate(hammer) > 0, 6, "Der Dampfhammer bekommt keinen Dampf");
        async Task Moment(string name, bool down)
        {
            int before = s.SteamStrikes;
            await Expect(() => s.Client.WorksRate(hammer) > 0, 3, "Der Dampfhammer steht");
            if (down) await Expect(() => s.SteamStrikes > before, 4, "Der Bär schlägt nicht auf");
            else await Expect(() => view.RamAt(hammer) > SteamHammerMotion.Travel, 4, "Der Bär fährt nicht nach oben");
            if (down) await Seconds(0.04);
            Shot(name);
        }
        async Task Strike(Vec3d from, Vec3d to)
        {
            await Aim(from, to);
            if (s.Client.PieceOn(anvil) is null) Piece();
        }
        await Strike(V(2.6, 0, -3), V(1, 1.1, -5));
        await Moment("dampf_11_hammer_schlag", down: true);
        await Moment("dampf_12_hammer_oben", down: false);
        await Strike(V(1, 0, -3.2), V(1, 1.0, -5));
        await Moment("dampf_13_hammer_vorn", down: true);
        await Strike(V(-0.6, 0, -6.6), V(1, 1.4, -5));
        await Moment("dampf_14_hammer_hinten", down: true);
        await Strike(V(2.7, 0, -3.4), V(1, 2.5, -5));
        await Moment("dampf_15_hammer_kopf", down: false);
        Note($"Schläge des Dampfhammers: {s.SteamStrikes}");
        await Expect(() => server.ContainerSlotsForTest(anvil).Any(x => x.Id == Metals.Ingot(Metal.Iron)) || s.Client.PieceOn(anvil) is null, 20, "Aus der Luppe wird kein Barren");

        // ---------------- 5. Leitung ----------------
        await Picture("dampf_16_leitung_bogen", V(5.6, 1.2, -6.6), V(3.8, 2.5, -5));
        await Picture("dampf_17_leitung_boden", V(2.6, 0, -2.2), V(4, 0.4, -4.2));
        await Picture("dampf_18_maschinen", V(7.6, 0, 0.4), V(5, 0.6, -3));

        // ---------------- 6. Der geheizte Raum ----------------
        // Der Raum hat gut 80 Blöcke Luft: Einer allein macht ihn nur ein Stück wärmer, zwei bringen ihn auf 20 °C
        var middle = P(-11, 1, -6);
        var air = new HashSet<BlockPos>();
        int cells = Rooms.Find(s.Client.World, middle, air).Cells;
        double outside = server.AirTemperatureForTest!.Value, alone = Steam.RadiatorGoal(outside, cells, 1);
        if (Steam.RadiatorsFor(cells) != 2) Fail($"Der Raum hat {cells} Blöcke Luft, zwei Heizkörper sollten passen");
        await Expect(() => Math.Abs(server.ClimateAtForTest(middle).Air - alone) < 0.3, 90, $"Ein Heizkörper bringt den Raum nicht auf {alone:0.0} °C: {server.ClimateAtForTest(middle)}");
        Note($"Raum mit {cells} Blöcken Luft, draußen {outside} °C: ein Heizkörper macht {server.ClimateAtForTest(middle).Air:0.0} °C");
        server.SetBlocks((hanging, Steam.RadiatorBlock(1, standing: false, warm: false)));
        await Expect(() => Modern.IsOn(At(hanging)), 8, "Der zweite Heizkörper wird nicht warm");
        await Expect(() => server.ClimateAtForTest(middle).Air > Steam.RadiatorTarget - 0.1, 60, "Zwei Heizkörper bringen den Raum nicht auf 20 °C");
        Note($"zwei Heizkörper machen {server.ClimateAtForTest(middle).Air:0.0} °C");
        await Picture("dampf_20_raum", V(-12.4, 0, -4.6), V(-8, 0.8, -6.2), 1.4);
        var body = server.BodyForTest("Probe")!.Value;
        Note($"Gefühlt drinnen: {body.Felt:0.0} °C, davon {(body.NearHeat ? Selfcraft.Core.Server.Vitals.HeatBonus : 0):0} °C, weil der brennende Kessel keine {3 * Selfcraft.Core.Server.GameServer.HeatRange} Blöcke entfernt ist");
        await Picture("dampf_21_heizkoerper_steht", V(-9.3, 0, -7.6), V(-8.1, 0.45, -6.9), 0.8);
        await Picture("dampf_22_heizkoerper_haengt", V(-9.4, 0, -5.6), V(-8, 1.5, -5), 0.8);
        await Picture("dampf_25_heizkoerper_beide", V(-10.9, 0, -6), V(-8, 1.0, -6), 0.6);
        await Picture("dampf_23_wand_innen", V(-9.6, 0, -6), V(-7.5, 0.5, -6), 0.6);
        await Picture("dampf_24_wand_aussen", V(-5.2, 0, -4.4), V(-6.6, 0.5, -6), 0.6);

        // ---------------- 7. Fenster und Lexikon ----------------
        async Task Window(BlockPos p, ContainerKind kind, Vec3d from, string name)
        {
            await Aim(from, new Vec3d(p.X + 0.5, p.Y + 0.5, p.Z + 0.5));
            s.Client.UseBlock(p);
            await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { } c && c.Kind == kind, 4, $"Fenster: {name}");
            await Seconds(1.0);
            Note($"{name}: {s.Client.Container!.Info.Replace("\n", " / ")}");
            Shot($"dampf_fenster_{name}");
            s.SetInventoryOpen(false);
            await Seconds(0.3);
        }
        await Window(boiler, ContainerKind.SteamBoiler, V(-3, 0, -3), "kessel");
        await Window(hammer, ContainerKind.SteamHammer, V(1, 0, -3), "hammer");
        await Window(engines[0], ContainerKind.SteamEngine, V(6.8, 0, -3), "maschine");
        foreach (string page in (string[])["kesselhaus", "dampfhammer", "dampf"])
        {
            s.OpenLexicon("guide:" + page);
            await Until(() => s.LexiconScreen.IsOpen, 3, "Lexikon offen");
            await Seconds(0.5);
            Shot($"dampf_lexikon_{page}");
        }
        foreach (bool down in (bool[])[true, false])
            Godot.Input.ParseInputEvent(new Godot.InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Godot.Key.H, Keycode = Godot.Key.H, Pressed = down });
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");

        // ---------------- 8. In der Hand, nachts ----------------
        ushort[] held = [BlockIds.SteamBoiler, BlockIds.SteamMain, BlockIds.SteamHammer, BlockIds.Radiator];
        for (int i = 0; i < held.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(held[i], 1));
        await Seconds(0.4);
        for (int i = 0; i < held.Length; i++)
        {
            s.Client.SelectSlot(i);
            await Picture($"dampf_30_hand_{i}", V(-6, 0, 1), V(-6, 1, -4), 0.7);
        }
        s.Client.SendChat("/zeit 23");
        await Seconds(1);
        server.SetPressureForTest(boiler, 0.35);
        await Picture("dampf_40_nacht", V(-1.6, 0, -2.4), V(-3, 0.7, -5), 1.5);
        s.Client.SendChat("/zeit 10");
        server.AirTemperatureForTest = null;
        s.Player.Teleport(V(0, 0, 0));
        await Seconds(0.3);
    }
}
