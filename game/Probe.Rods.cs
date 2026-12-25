using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Die besseren Ruten und der Blinker, mit der Maus wie der Spieler: nebeneinander und in der Hand, Blinker mit folgendem Fisch, Rollenrute im Kampf,
/// Grundrute mit Glöckchen, vom Boot aus und beim Mitspieler. RUTEN_TEIL nennt beim Bauen einzelne Teile (dinge, blinker, rolle, grund, boot,
/// mit, lexikon); leer: alles.
/// </summary>
public partial class Probe
{
    private async Task RodsLook(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);
        await DigRodLake(s, feet);
        s.Client.SendChat("/zeit 9");
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, -0.9, -9));
        await Seconds(1.5);

        string only = OS.GetEnvironment("RUTEN_TEIL");
        bool Part(string name) => only.Length == 0 || only.Split(',').Contains(name);
        if (Part("dinge")) await RodThings(s, feet);
        if (Part("blinker")) await SpinnerRun(s, feet);
        if (Part("rolle")) await ReelFight(s, feet);
        if (Part("grund")) await GroundFishing(s, feet);
        if (Part("boot")) await RodsAboard(s, feet);
        if (Part("mit")) await RodsOfOthers(s, feet);
        if (Part("lexikon")) await RodPages(s);
        RightMouse(false);
        s.Player.ProbeInput = null;
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/zeit 12");
    }

    /// <summary>Ein länglicher See im Norden, am Ufer flach, dann fünf tief.</summary>
    private async Task DigRodLake(GameSession s, BlockPos feet)
    {
        const int wide = 11, north = -34, south = -2;
        for (int z0 = north - 4; z0 <= 8; z0 += 6)
        {
            var b = new List<(BlockPos, ushort)>();
            for (int z = z0; z < Math.Min(z0 + 6, 9); z++)
            for (int x = -wide - 5; x <= wide + 5; x++)
            {
                double off = Math.Max(Math.Abs(x) - wide, Math.Max(north - z, z - south)); // unter 0: im See
                int deep = off > 0 ? 0 : off > -1 ? 1 : off > -2 ? 2 : off > -4 ? 4 : 5;
                for (int y = -8; y <= 12; y++)
                    b.Add((feet.Offset(x, y, z), y >= 0 ? BlockIds.Air : y >= -deep ? BlockIds.Water : deep > 0 && y == -deep - 1 ? ((x * 5 + z * 3) % 7 == 0 ? BlockIds.Gravel : BlockIds.Sand)
                        : y == -1 ? Soil.Grass(2) : Soil.Dirt(2)));
            }
            s.Server!.SetBlocks([.. b]);
            await Seconds(0.2);
        }
        foreach (var (x, z) in ((int, int)[])[(-10, -4), (-11, -7), (10, -6), (11, -10), (-11, -14), (9, -2), (-7, -2)]) s.Server!.SetBlocks((feet.Offset(x, -1, z), BlockIds.Reed));
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, -5, -30)) == BlockIds.Water, 15, "der See steht");
    }

    /// <summary>Von irgendwo hinsehen; <paramref name="aim"/> sagt in jedem Bild neu, von wo und wohin.</summary>
    private async Task Closeup(GameSession s, Func<(Vector3 From, Vector3 To)> aim, string name, float fov = 45, double settle = 0.25)
    {
        var camera = new Camera3D { Fov = fov, Near = 0.03f, Far = 600 };
        AddChild(camera);
        var old = GetViewport().GetCamera3D();
        camera.Current = true;
        double end = Time.GetTicksUsec() / 1e6 + settle;
        do
        {
            var (from, to) = aim();
            camera.LookAtFromPosition(from, to, Vector3.Up);
            await Frame();
        } while (Time.GetTicksUsec() / 1e6 < end);
        Shot(name);
        if (old is not null) old.Current = true;
        camera.QueueFree();
        await Frame();
    }

    // ---------------- Dinge ----------------

    private async Task RodThings(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        LookFrom(s, Spot(feet, 0, 0, 6), Spot(feet, 0, 0.4, 2.4));
        await HandTo(s, 0, ItemStack.Empty);

        // Alle vier aufrecht nebeneinander, so wie sie in der Hand gezeichnet werden
        var rods = Angling.Rods.Select((r, i) =>
        {
            var rig = new RodRig(r);
            AddChild(rig);
            rig.GlobalPosition = s.Renderer.ToLocal(Spot(feet, -1.35 + i * 0.9, 0.5, 2.6));
            rig.RotationDegrees = new Vector3(0, 62, 0);
            rig.SetHeldLight(1);
            rig.Pose(0.01);
            return rig;
        }).ToArray();
        Vector3 At(double x, double y, double z) => s.Renderer.ToLocal(Spot(feet, x, y, z));
        await Closeup(s, () => (At(0, 1.7, 6.1), At(0, 1.5, 2.6)), "rute_01_nebeneinander");
        await Closeup(s, () => (At(0, 1.05, 3.9), At(0, 0.75, 2.6)), "rute_02_griffe", 60);
        await Closeup(s, () => (At(0.8, 1.15, 3.35), At(0.5, 0.75, 2.6)), "rute_03_rolle", 40);
        await Closeup(s, () => (rods[3].Tip + new Vector3(0.45f, 0.12f, 0.75f), rods[3].Tip + new Vector3(0, -0.12f, 0)), "rute_04_gloeckchen", 40);
        await Closeup(s, () => (rods[1].Tip + new Vector3(0.4f, 0, 0.9f), rods[1].Tip + new Vector3(0, -0.4f, 0)), "rute_05_ringe", 40);
        foreach (var rig in rods) rig.QueueFree();

        // Am Boden
        ushort[] items = [.. Angling.Rods.Select(r => r.Item), ItemIds.CopperSpinner, ItemIds.BronzeSpinner];
        for (int i = 0; i < items.Length; i++) server.DropItemForTest(Spot(feet, -2 + i * 0.8, 0.3, 3), new ItemStack(items[i], 1));
        await Seconds(1.2);
        await Closeup(s, () => (At(0, 1.7, 5.2), At(0, 0.1, 3)), "rute_06_am_boden", 52);

        // In der Hand, im Gepäck als Symbol
        LookFrom(s, Spot(feet, 0, 0, 0.2), Spot(feet, 0.4, -0.6, -9));
        for (int i = 0; i < items.Length; i++)
        {
            server.SetSlotForTest("Probe", i, new ItemStack(items[i], 1));
            await Until(() => s.Client.Inventory[i].Id == items[i], 4, "im Gepäck");
            s.Client.SelectSlot(i);
            await Seconds(0.8);
            Shot($"rute_1{i}_hand");
        }
        s.SetInventoryOpen(true);
        await Seconds(0.6);
        Shot("rute_17_inventar");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        server.ClearInventoryForTest("Probe");
    }

    // ---------------- Blinker ----------------

    /// <summary>Mit der Maus auswerfen und warten, bis Schwimmer, Blinker oder Blei im Wasser ist.</summary>
    private async Task Throw(GameSession s, double hold)
    {
        RightMouse(true);
        await Seconds(hold);
        RightMouse(false);
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Waiting, 6, "im Wasser");
    }

    /// <summary>Ein Fisch neben den Köder, der ihn bemerkt.</summary>
    private int Tempt(GameSession s, string name, FishKind kind, double size, Vec3d off)
    {
        s.Server!.RemoveFishesForTest();
        int fish = s.Server.SpawnFishForTest(kind, LineOf(s, name).Bobber + off, size);
        if (!s.Server.LureForTest(name, fish)) Fail($"{name}: {Fishes.Get(kind).Name} lässt sich nicht locken ({LineOf(s, name).Phase})");
        return fish;
    }

    private async Task SpinnerRun(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        LookFrom(s, Spot(feet, 0, 0, -0.2), Spot(feet, 0.3, -0.9, -8));
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.CopperSpinner, 1));
        await HandTo(s, 0, new ItemStack(ItemIds.RingRod, 1));
        await Seconds(0.4);
        Shot("rute_20_blinker_bereit");
        await Throw(s, 0.95);
        await Seconds(0.4);
        Shot("rute_21_blinker_sinkt");

        bool work = false, down = false;
        double cycle = 0, flash = 0;
        void Work() // in Zügen: kurz einholen, kurz lassen
        {
            flash = Math.Max(flash, s.AnglingShown.Works(s.Client.PlayerId)?.Flash ?? 0);
            if (!work) return;
            cycle = (cycle + GetProcessDeltaTime()) % 1.05;
            if (cycle < 0.6 != down) RightMouse(down = !down);
        }
        GetTree().ProcessFrame += Work;
        try
        {
            bool bit = false;
            int fish = 0;
            for (int cast = 0; cast < 5 && !bit; cast++)
            {
                if (cast > 0)
                {
                    work = false;
                    RightMouse(down = false);
                    s.Client.Reel(ReelInput.Stop);
                    await Until(() => LineOf(s, "Probe").Phase == FishingPhase.None && s.Client.OffHand.Id == ItemIds.CopperSpinner, 8, "der Blinker ist wieder da");
                    await Seconds(0.4);
                    await Throw(s, 0.95);
                }
                fish = Tempt(s, "Probe", FishKind.Pike, 1.0, new Vec3d(0.5, -1.0, -2.2));
                RightMouse(down = true); // erst stetig: Er zieht nach, ohne ihn einzuholen
                await Until(() => server.FishesForTest().Any(f => f.Id == fish && (f.At - LineOf(s, "Probe").Bobber).Length < 1.9) || LineOf(s, "Probe").Fish == 0, 6, "der Hecht zieht nach");
                if (cast == 0)
                {
                    Shot("rute_22_blinker_folgt");
                    var seen = Vector3.Zero;
                    bool InWater()
                    {
                        if (LineOf(s, "Probe").Phase != FishingPhase.Waiting || s.AnglingShown.Drawn(s.Client.PlayerId) is not { } shown) return false;
                        seen = shown.At;
                        return true;
                    }
                    (Vector3, Vector3) Side(float up)
                    {
                        InWater();
                        return (seen + new Vector3(2.0f, up, -0.5f), seen + new Vector3(0, -0.05f, -0.75f));
                    }
                    // Ohne Blinker im Wasser stünde die Kamera im Nichts
                    foreach (var (up, name, fov) in new[] { (0.2f, "rute_23_blinker_unter_wasser", 60f), (3.2f, "rute_24_blinker_von_oben", 45f) })
                    {
                        if (InWater()) await Closeup(s, () => Side(up), name, fov, 0.12);
                        if (!InWater()) Fail($"{name}: kein Blinker im Wasser ({LineOf(s, "Probe").Phase})");
                    }
                }
                Note($"stetig geholt: {LineOf(s, "Probe").Phase}, Verfolger {(server.FishesForTest().FirstOrDefault(f => f.Id == fish) is { } follower ? (follower.At - LineOf(s, "Probe").Bobber).Length : -1):0.0} Blöcke dahinter");
                if (LineOf(s, "Probe").Phase is FishingPhase.Bite or FishingPhase.Fight) Fail("er beißt, obwohl stur gekurbelt wird");
                if (LineOf(s, "Probe").Phase == FishingPhase.None) Fail("eingeholt, ehe er nah genug war");
                (work, cycle) = (true, 0.6);
                await Until(() => LineOf(s, "Probe") is { Phase: not FishingPhase.Waiting } or { Fish: 0 }, 12, "er packt zu oder dreht ab");
                bit = LineOf(s, "Probe").Phase is FishingPhase.Bite or FishingPhase.Fight;
            }
            work = false;
            Note($"Blinker: blitzt bis {flash:0.00}");
            if (flash < 0.5) Fail($"der Blinker blitzt kaum ({flash:0.00})");
            if (!bit) { Fail("der Hecht nimmt den Blinker nicht"); return; }
        }
        finally
        {
            GetTree().ProcessFrame -= Work;
            RightMouse(false);
        }
        RightMouse(true);
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Fight, 3, "der Hecht hängt");
        await PlayRod(s, "Probe", RightMouse, 0.5, () => { Shot("rute_25_blinker_kampf"); return Task.CompletedTask; });
        await Seconds(0.9);
        Shot("rute_26_blinker_hecht");
        CheckCatch(s, "Hecht am Blinker");
        await Until(() => s.Client.OffHand is { Id: ItemIds.CopperSpinner, Count: 1 }, 5, "der Blinker ist wieder in der Nebenhand");
        await Seconds(0.5);
    }

    /// <summary>Den Kampf mit der Rolle spielen: einholen, im Schub laufen lassen. <paramref name="drill"/> einmal, sobald der Zug beim Einholen über <paramref name="from"/> steigt.</summary>
    private async Task PlayRod(GameSession s, string name, Action<bool> pull, double from, Func<Task> drill)
    {
        bool down = true, shown = false;
        void Play()
        {
            if (LineOf(s, name) is not { Phase: FishingPhase.Fight } l) return;
            bool slips = s.Server!.FightForTest(name) is { Slipping: true };
            bool want = !(l.Surging && l.Tension > 0.5 || l.Tension > 0.85 || slips);
            if (want != down) pull(down = want);
        }
        var start = DateTime.UtcNow;
        GetTree().ProcessFrame += Play;
        try
        {
            while (LineOf(s, name) is { Phase: FishingPhase.Fight } l && (DateTime.UtcNow - start).TotalSeconds < 90)
            {
                if (!shown && down && l.Tension > from && (DateTime.UtcNow - start).TotalSeconds > 0.8)
                {
                    shown = true;
                    await drill();
                }
                await Frame();
            }
        }
        finally { GetTree().ProcessFrame -= Play; }
        pull(false);
        var end = LineOf(s, name).Phase;
        Note($"{name}: Kampf {(DateTime.UtcNow - start).TotalSeconds:0} s, dann {end}");
        if (end != FishingPhase.Landed) Fail($"{name} hat ihn nicht gelandet ({end})");
        if (!shown) Fail($"{name}: der Zug stieg nie über {from:0.0}");
    }

    // ---------------- Rollenrute ----------------

    private async Task ReelFight(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        LookFrom(s, Spot(feet, 0, 0, -0.2), Spot(feet, 0.4, -0.9, -9));
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.RawMeat, 2));
        await HandTo(s, 0, new ItemStack(ItemIds.GearRod, 1));
        await Throw(s, 0.75);
        await Seconds(1);
        Shot("rute_30_rolle_wartet");
        var rod = s.Player.Rod!;
        double wound = rod.Wound, cranked = rod.Cranked;
        int clicks = s.Audio.PlayedCount(Sound.ReelClick), brakes = s.Audio.PlayedCount(Sound.ReelBrake);
        RightMouse(true); // ein Stück einholen: Die Kurbel dreht
        await Seconds(1);
        RightMouse(false);
        Note($"eingeholt: Spule {rod.Wound - wound:0.0}, Kurbel {rod.Cranked - cranked:0.0} Blöcke, {s.Audio.PlayedCount(Sound.ReelClick) - clicks} Klicks");
        if (rod.Cranked - cranked < 0.5 || rod.Wound - wound < 0.5) Fail("Kurbel oder Spule drehen beim Einholen nicht");
        if (s.Audio.PlayedCount(Sound.ReelClick) == clicks) Fail("die Zahnräder klicken nicht");

        await Hook(s, "Probe", FishKind.Catfish, 1.25);
        RightMouse(true);
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Fight, 3, "der Wels hängt");
        RightMouse(false);
        bool slipped = false;
        double before = 0, run = 0, handle = 0;
        // festhalten, bis die Bremse läuft
        await Until(() => server.FightForTest("Probe") is { Slipping: true } && s.AnglingShown.Works(s.Client.PlayerId) is { Running: > 0.8 }, 12, "die Bremse gibt Schnur");
        (before, handle) = (rod.Wound, rod.Cranked);
        slipped = true;
        Shot("rute_31_rolle_bremse");
        await Closeup(s, () => (rod.GlobalPosition + rod.GlobalBasis * new Vector3(0.9f, 0.25f, 0.45f), rod.GlobalPosition + rod.GlobalBasis * new Vector3(0, 0.1f, 0)), "rute_32_rolle_nah", 45, 0.1);
        await Seconds(0.3);
        run = before - rod.Wound;
        Note($"Bremse: Spule {run:0.0} Blöcke rückwärts, Kurbel {rod.Cranked - handle:0.0}, Surren {s.Audio.PlayedCount(Sound.ReelBrake) - brakes}-mal, Zug {LineOf(s, "Probe").Tension:0.00}");
        if (!slipped || run < 0.15) Fail("die Spule läuft nicht rückwärts");
        if (s.Audio.PlayedCount(Sound.ReelBrake) == brakes) Fail("die Bremse surrt nicht");
        await PlayRod(s, "Probe", RightMouse, 0.45, () => { Shot("rute_33_rolle_drill"); return Task.CompletedTask; });
        await Seconds(0.9);
        Shot("rute_34_rolle_wels");
        CheckCatch(s, "Wels an der Rollenrute");
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.None, 5, "die Schnur ist drin");
        await Seconds(0.5);
    }

    // ---------------- Grundrute ----------------

    private async Task GroundFishing(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        LookFrom(s, Spot(feet, 0, 0, -0.2), Spot(feet, 0.4, -0.9, -8));
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.RawMeat, 2));
        await HandTo(s, 0, new ItemStack(ItemIds.LedgerRod, 1));
        await Seconds(0.4);
        Shot("rute_40_grund_bereit");
        await Throw(s, 0.6);
        await Seconds(0.25);
        Shot("rute_41_grund_sinkt");
        await Until(() => LineOf(s, "Probe").Bobber.Y < feet.Y - 4.7, 8, "das Blei liegt am Grund");
        await Seconds(1);
        Shot("rute_42_grund_wartet");
        Vector3 Sinker() => s.AnglingShown.Drawn(s.Client.PlayerId)?.At ?? Vector3.Zero;
        await Closeup(s, () => (Sinker() + new Vector3(0.8f, 0.45f, 0.9f), Sinker() + new Vector3(0, 0.08f, 0)), "rute_43_blei_am_grund", 45);
        await Closeup(s, () => (Sinker() + new Vector3(7, 3.0f, 3.5f), Sinker() + new Vector3(0, 2.4f, 3.5f)), "rute_44_schnur_zum_grund", 60);

        int soft = s.Audio.PlayedCount(Sound.BellSoft), loud = s.Audio.PlayedCount(Sound.BellLoud);
        var rod = s.Player.Rod!;
        Tempt(s, "Probe", FishKind.Catfish, 1.4, new Vec3d(-2.2, 1.0, -0.6));
        double calm = 0, wild = 0;
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Nibble, 25, "er zupft");
        await Seconds(0.12);
        calm = rod.Swinging;
        Shot("rute_45_grund_zupft");
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Bite, 25, "er beißt");
        await Seconds(0.12);
        wild = rod.Swinging;
        Shot("rute_46_grund_biss");
        Note($"Glöckchen: beim Zupfen {calm:0.00}, beim Biss {wild:0.00}; leise {s.Audio.PlayedCount(Sound.BellSoft) - soft}-mal, laut {s.Audio.PlayedCount(Sound.BellLoud) - loud}-mal");
        if (calm < 0.1 || wild < 0.6) Fail("das Glöckchen schwingt nicht");
        if (s.Audio.PlayedCount(Sound.BellSoft) == soft || s.Audio.PlayedCount(Sound.BellLoud) == loud) Fail("das Glöckchen läutet nicht");
        RightMouse(true);
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Fight, 3, "der Wels hängt");
        await PlayRod(s, "Probe", RightMouse, 0.45, async () =>
        {
            Shot("rute_47_grund_drill");
            await Closeup(s, () => (Sinker() + new Vector3(2.6f, 0.9f, 1.2f), Sinker() + new Vector3(0, 0, -0.4f)), "rute_48_wels_unter_wasser", 60, 0.15);
        });
        await Seconds(0.9);
        Shot("rute_49_grund_wels");
        CheckCatch(s, "großer Wels");
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.None, 5, "die Schnur ist drin");
        await Seconds(0.5);
    }

    // ---------------- Vom Boot aus ----------------

    private async Task RodsAboard(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var boat = await Launch(s, feet, BoatKind.RowBoat, -4.4);
        s.Client.UseEntity(boat.Id);
        await Until(() => s.Client.Aboard is { Seat: 0 }, 5, "sitzt am Riemen");
        s.Player.ProbeInput = Oars(1);
        await Seconds(1.6);
        s.Player.ProbeInput = default(Selfcraft.Core.Physics.MoveInput);
        await Until(() => Math.Abs(boat.Speed) < 0.05, 12, "das Boot ist ausgelaufen");
        try
        {
            server.SetOffHandForTest("Probe", new ItemStack(ItemIds.RawMeat, 2));
            await HandTo(s, 0, new ItemStack(ItemIds.LedgerRod, 1));
            (s.Player.Body.Yaw, s.Player.Body.Pitch) = (boat.Yaw + 0.5, -0.4);
            await Seconds(0.5);
            await Throw(s, 0.35);
            await Until(() => LineOf(s, "Probe").Bobber.Y < feet.Y - 4.6, 8, "das Blei liegt am Grund");
            await Seconds(0.6);
            Shot("rute_50_boot_grund");
            Vector3 Sinker() => s.AnglingShown.Drawn(s.Client.PlayerId)?.At ?? Vector3.Zero;
            var hull = s.Renderer.ToLocal(boat.Position);
            await Closeup(s, () => (hull + new Vector3(7.5f, 1.3f, 2), (hull + Sinker()) / 2 + new Vector3(0, 0.4f, 0)), "rute_51_boot_grund_aussen", 60);
            Tempt(s, "Probe", FishKind.Catfish, 1.1, new Vec3d(-1.8, 1.0, -0.6));
            await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Bite, 30, "er beißt");
            RightMouse(true);
            await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Fight, 3, "er hängt");
            await PlayRod(s, "Probe", RightMouse, 0.4, () => { Shot("rute_52_boot_drill"); return Task.CompletedTask; });
            await Seconds(0.9);
            Shot("rute_53_boot_wels");
            CheckCatch(s, "Wels im Boot");
            CheckOut(s, s.Client.PlayerId, "Wels im Boot");
            await Until(() => LineOf(s, "Probe").Phase == FishingPhase.None, 5, "die Schnur ist drin");

            // der Blinker, über die Seite geworfen und in Zügen bis an die Bordwand
            server.SetOffHandForTest("Probe", new ItemStack(ItemIds.BronzeSpinner, 1));
            await HandTo(s, 0, new ItemStack(ItemIds.GearRod, 1));
            server.RemoveFishesForTest();
            (s.Player.Body.Yaw, s.Player.Body.Pitch) = (boat.Yaw + Math.PI / 2, -0.4);
            await Seconds(0.5);
            await Throw(s, 0.45);
            await Seconds(0.8);
            await Watched(s, boat, s.Client.PlayerId, "Blinker vom Boot", async () =>
            {
                RightMouse(true);
                await Seconds(0.8);
                Shot("rute_54_boot_blinker");
                await Until(() => LineOf(s, "Probe").Phase is FishingPhase.Flying or FishingPhase.None, 15, "bis an die Bordwand eingeholt");
                RightMouse(false);
            });
            await Until(() => s.Client.OffHand is { Id: ItemIds.BronzeSpinner, Count: 1 }, 5, "der Blinker ist wieder da");
        }
        finally
        {
            RightMouse(false);
            s.Player.ProbeInput = null;
        }
        await Sink(s, boat);
    }

    /// <summary>Von einem großen Fang sieht man Kopf, Rücken und den größten Teil des Körpers über dem Wasser.</summary>
    private void CheckOut(GameSession s, int player, string what)
    {
        if (s.AnglingShown.CatchOut(player) is not { } share) { Fail($"{what}: kein Fang an der Schnur"); return; }
        Note($"{what}: {share:P0} über dem Wasser");
        if (share < 0.7f) Fail($"{what}: hängt zu tief im Wasser ({share:P0})");
    }

    // ---------------- Mitspieler ----------------

    private async Task RodsOfOthers(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        await HandTo(s, 4, ItemStack.Empty);
        LookFrom(s, Spot(feet, 4.4, 0, 1.4), Spot(feet, 0, 0.8, -2.4));
        var bernd = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void PollBernd() => bernd.Poll(_ => { });
        GetTree().ProcessFrame += PollBernd;
        try
        {
            await Until(() => s.Others.Count == 1, 5, "Bernd ist zu sehen");
            var spot = Spot(feet, 0, 0, -0.2);
            var from = bernd.StartPosition;
            for (int k = 1; k <= 12; k++)
            {
                bernd.SendMove(from + (spot - from) * (k / 12.0), 0, -0.35f);
                await Seconds(0.05);
            }
            foreach (var (item, name) in ((ushort, string)[])[(ItemIds.RingRod, "ringrute"), (ItemIds.LedgerRod, "grundrute"), (ItemIds.GearRod, "rollenrute")])
            {
                server.SetSlotForTest("Bernd", 0, new ItemStack(item, 1));
                await Until(() => s.Others.HeldShown(bernd.PlayerId).Main == item, 4, $"Bernd hält die {name}");
                await Seconds(0.9);
                Shot($"rute_60_mit_{name}");
            }
            server.SetOffHandForTest("Bernd", new ItemStack(ItemIds.RawMeat, 5));
            await Until(() => bernd.OffHand.Id == ItemIds.RawMeat, 4, "Bernd hat Köder");
            bernd.Cast(0, -0.3, 0.6);
            await Until(() => LineOf(s, "Bernd").Phase == FishingPhase.Waiting, 6, "Bernds Schwimmer liegt");
            await Seconds(0.8);
            await Hook(s, "Bernd", FishKind.Catfish, 1.2);
            int surred = s.Audio.PlayedCount(Sound.ReelBrake);
            bernd.Reel(ReelInput.Pull);
            await Until(() => LineOf(s, "Bernd").Phase == FishingPhase.Fight, 3, "bei Bernd hängt er");
            bernd.Reel(ReelInput.Rest);
            await Until(() => s.AnglingShown.Works(bernd.PlayerId) is { Running: > 0.8 }, 12, "bei Bernd läuft Schnur ab");
            Shot("rute_61_mit_bremse");
            var hand = s.Renderer.ToLocal(Spot(feet, 0.2, 1.1, -0.6));
            await Closeup(s, () => (hand + new Vector3(1.5f, 0.35f, 0.3f), hand), "rute_62_mit_rolle_nah", 45);
            float bent = 0;
            await PlayRod(s, "Bernd", on => bernd.Reel(on ? ReelInput.Pull : ReelInput.Rest), 0.45, async () =>
            {
                await Seconds(0.1);
                bent = s.Others.RodBent(bernd.PlayerId);
                Shot("rute_63_mit_drill");
            });
            Note($"Bernds Rute {bent:0}° gebogen, wir hören das Surren {s.Audio.PlayedCount(Sound.ReelBrake) - surred}-mal");
            if (bent < 12) Fail($"Bernds Rute biegt sich kaum ({bent:0}°)");
            if (s.Audio.PlayedCount(Sound.ReelBrake) == surred) Fail("Bernds Bremse ist nicht zu hören");
            await Seconds(0.9); // wie in der eigenen Sicht: Er ist an die Rute geschwungen
            Shot("rute_64_mit_landet");
            CheckOut(s, bernd.PlayerId, "Bernds Wels");
            await Seconds(1.2);

            // und Bernd im Boot
            var boat = await Launch(s, feet, BoatKind.RowBoat, -5);
            await Until(() => bernd.Boats.ContainsKey(boat.Id), 8, "Bernd kennt das Boot");
            bernd.SendMove(Spot(feet, 1.4, 0, -1.6), 0, 0);
            bernd.UseEntity(boat.Id);
            await Until(() => bernd.Aboard is { Seat: 0 }, 5, "Bernd sitzt am Riemen");
            await Seconds(1);
            bernd.Cast(boat.Yaw, -0.3, 0.5);
            await Until(() => LineOf(s, "Bernd").Phase == FishingPhase.Waiting, 6, "Bernds Schwimmer liegt");
            await Seconds(0.8);
            await Hook(s, "Bernd", FishKind.Catfish, 1.1);
            bernd.Reel(ReelInput.Pull);
            await Until(() => LineOf(s, "Bernd").Phase == FishingPhase.Fight, 3, "bei Bernd hängt er im Boot");
            await PlayRod(s, "Bernd", on => bernd.Reel(on ? ReelInput.Pull : ReelInput.Rest), 0.4, () => Task.CompletedTask);
            await Seconds(0.65);
            await Outside(s, boat, new(4.2, 1.7, -0.4), new(0, 0.6, -1.4), "rute_65_mit_boot_landet");
            CheckOut(s, bernd.PlayerId, "Bernds Wels im Boot");
            await Until(() => LineOf(s, "Bernd").Phase == FishingPhase.None, 4, "Bernds Schnur ist drin");
            await Sink(s, boat);
        }
        finally
        {
            GetTree().ProcessFrame -= PollBernd;
            bernd.Dispose();
        }
        await Until(() => s.Others.Count == 0, 6, "Bernd ist gegangen");
    }

    // ---------------- Lexikon ----------------

    private async Task RodPages(GameSession s)
    {
        s.OpenLexicon("guide:angeln");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:angeln", 3, "Lexikon: Angeln");
        await Seconds(0.5);
        for (int i = 0; i < 8; i++)
        {
            Shot($"rute_7{i}_lexikon");
            if (!s.LexiconScreen.ScrollForProbe(560)) break;
            await Seconds(0.2);
        }
        s.OpenLexicon($"item:{ItemIds.CopperSpinner}");
        await Seconds(0.5);
        Shot("rute_79_lexikon_blinker");
        await Tap(Key.H);
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
    }
}
