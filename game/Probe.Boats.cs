using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Boote im Spiel: setzen, bauen, einsteigen, fahren, aussteigen, alles mit Maus und Tasten wie der Spieler. Gemessen werden Strecke, Sitz und ob das
/// Bild ruhig gleitet. Bernd fährt mit und rudert dann selbst.
/// </summary>
public partial class Probe
{
    private const int LakeWest = -13, LakeEast = 13, LakeNorth = -52, LakeSouth = -3, LakeDeep = 5, BridgeAt = -26;

    private GameClient? _boatMate;
    private HelmWish _mateWish;
    private ulong _mateTicks;

    private async Task BoatsLook(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 80);
        await DigLake(s, feet);

        string only = OS.GetEnvironment("BOOT_TEIL"); // beim Bauen nur ein Teil, leer: alles
        bool Part(string name) => only.Length == 0 || only.Split(',').Contains(name);
        if (Part("floss")) await RaftRide(s, feet);
        if (Part("ruder")) await RowboatRide(s, feet);
        if (Part("mit")) await RideTogether(s, feet);
        if (Part("segel")) await SailRide(s, feet);
        if (Part("motor")) await EngineRides(s, feet);
        if (Part("lexikon")) await BoatPages(s);
        s.Player.ProbeInput = null;
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/zeit 12");
    }

    /// <summary>Die drei Seiten im Lexikon: Boote, Angeln, Fische.</summary>
    private async Task BoatPages(GameSession s)
    {
        foreach (string page in (string[])["boote", "angeln", "fische"])
        {
            s.OpenLexicon("guide:" + page);
            await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:" + page, 3, $"Lexikon: {page}");
            await Seconds(0.5);
            Shot($"boot_lexikon_{page}");
        }
        foreach (bool down in (bool[])[true, false])
            Godot.Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = Key.H, Keycode = Key.H, Pressed = down });
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
    }

    /// <summary>Ein See mit gezacktem Ufer und einer niedrigen Brücke.</summary>
    private async Task DigLake(GameSession s, BlockPos feet)
    {
        static int Edge(int along) => (int)Math.Round(1.6 * Math.Sin(along * 0.7) + 1.2 * Math.Sin(along * 0.31 + 1));
        for (int z0 = LakeNorth - 6; z0 <= 6; z0 += 8)
        {
            var b = new List<(BlockPos, ushort)>();
            for (int z = z0; z < Math.Min(z0 + 8, 7); z++)
            for (int x = LakeWest - 8; x <= LakeEast + 8; x++)
            {
                bool wet = x >= LakeWest + Edge(z) && x <= LakeEast + Edge(z + 9) && z >= LakeNorth && z <= LakeSouth;
                b.Add((feet.Offset(x, -LakeDeep - 2, z), BlockIds.Granite));
                b.Add((feet.Offset(x, -LakeDeep - 1, z), BlockIds.Sand));
                for (int y = -LakeDeep; y <= -1; y++) b.Add((feet.Offset(x, y, z), wet ? BlockIds.Water : y == -1 ? Soil.Grass(2) : BlockIds.Dirt));
                bool bridge = z is BridgeAt or BridgeAt - 1;
                for (int y = 0; y <= 14; y++) b.Add((feet.Offset(x, y, z), bridge && y == 1 ? BlockIds.Planks : BlockIds.Air));
            }
            s.Server!.SetBlocks([.. b]);
            await Seconds(0.2);
        }
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, -1, LakeNorth)) == BlockIds.Water && s.Client.World.GetBlock(feet.Offset(0, 1, BridgeAt)) == BlockIds.Planks, 15, "der See steht");
        await Seconds(2);
    }

    private static MoveInput Oars(double forward, double turn = 0, bool hard = false) => new(forward, turn, false, hard, false);

    private async Task Click()
    {
        RightMouse(true);
        await Seconds(0.06);
        RightMouse(false);
        await Seconds(0.12);
    }

    /// <summary>Fahren und dabei in jedem Bild messen: Weg, Abstand vom Sitz und ob die Augen in einem Block stecken.</summary>
    private async Task<(double Way, double Off, bool Blind)> Drive(GameSession s, double seconds, Func<MoveInput>? keys = null, Action? each = null)
    {
        var boat = s.Client.Aboard!.Value.Boat;
        double way = 0, off = 0, left = seconds, last = Time.GetTicksUsec() / 1e6;
        bool blind = false;
        var at = boat.Position;
        while (left > 0)
        {
            if (keys is not null) s.Player.ProbeInput = keys();
            await Frame();
            double now = Time.GetTicksUsec() / 1e6, dt = Math.Max(now - last, 1e-4);
            last = now;
            left -= dt;
            if (s.Client.Aboard is not { } on) break;
            double step = (boat.Position - at).Length;
            at = boat.Position;
            way += step;
            off = Math.Max(off, (s.Player.WorldPosition - on.Boat.SeatAt(on.Seat)).Length);
            blind |= BlockRegistry.IsSolid(s.Client.World.GetBlock(s.Player.Body.Eye.ToBlockPos()));
            each?.Invoke();
        }
        return (way, off, blind);
    }

    /// <summary>Steuert auf eine Stelle zu, mit ganzen Tastendrücken wie der Spieler.</summary>
    private static MoveInput Toward(GameSession s, Vec3d goal, bool hard = false)
    {
        var boat = s.Client.Aboard!.Value.Boat;
        double want = Math.Atan2(-(goal.X - boat.Position.X), -(goal.Z - boat.Position.Z));
        double miss = Math.IEEERemainder(want - boat.Yaw, 2 * Math.PI);
        return Oars(Math.Abs(miss) > 1.2 ? 0 : 1, miss > 0.12 ? -1 : miss < -0.12 ? 1 : 0, hard);
    }

    /// <summary>Ein Bild von außen: Stelle und Blickpunkt im Rahmen des Boots (rechts, hoch über dem Wasser, nach hinten).</summary>
    private async Task Outside(GameSession s, BoatView boat, Vec3d from, Vec3d to, string name)
    {
        var camera = new Camera3D { Fov = 55, Near = 0.05f, Far = 600 };
        s.AddChild(camera);
        camera.Current = true;
        var own = s.Player.GetChildren().OfType<Camera3D>().First();
        void Aim()
        {
            Vec3d At(Vec3d p) => Boats.ToWorld(boat.Position, boat.Yaw, p with { Y = p.Y + boat.Def.Draft });
            camera.LookAtFromPosition(s.Renderer.ToLocal(At(from)), s.Renderer.ToLocal(At(to)), Vector3.Up);
        }
        double end = Time.GetTicksUsec() / 1e6 + 0.35;
        while (Time.GetTicksUsec() / 1e6 < end) { Aim(); await Frame(); }
        Shot(name);
        own.Current = true;
        camera.QueueFree();
        await Frame();
    }

    private void PumpMate()
    {
        ulong now = Time.GetTicksUsec();
        double dt = Math.Min((now - _mateTicks) / 1e6, 0.1);
        _mateTicks = now;
        if (_boatMate is null) return;
        _boatMate.Poll(_ => { });
        _boatMate.Drive(_mateWish, dt);
        _boatMate.GlideBoats(dt);
    }

    /// <summary>Diese Klänge müssen seit <paramref name="before"/> dazugekommen sein.</summary>
    private void Sounded(GameSession s, Dictionary<Sound, int> before, params Sound[] wanted)
    {
        Note("Klänge: " + string.Join(", ", s.Audio.Played.Where(p => p.Key >= Sound.OarStroke && p.Value > before.GetValueOrDefault(p.Key)).Select(p => $"{p.Key} {p.Value - before.GetValueOrDefault(p.Key)}")));
        foreach (var sound in wanted)
            if (s.Audio.PlayedCount(sound) <= before.GetValueOrDefault(sound)) Fail($"{sound} war nicht zu hören");
    }

    private async Task Leave(GameSession s, BlockPos feet, bool ashore, string who)
    {
        s.Player.ProbeInput = default(MoveInput);
        await Seconds(0.1);
        s.Player.ProbeInput = new MoveInput(0, 0, false, false, true);
        await Until(() => s.Client.Aboard is null, 4, $"{who}: ausgestiegen");
        s.Player.ProbeInput = default(MoveInput);
        await Seconds(0.8);
        var at = s.Player.WorldPosition;
        bool dry = !BlockRegistry.IsLiquid(s.Client.World.GetBlock(at.ToBlockPos()));
        Note($"{who}: nach dem Aussteigen bei {at.X - feet.X:0.0}, {at.Y - feet.Y:0.0}, {at.Z - feet.Z:0.0}, {(dry ? "an Land" : "im Wasser")}");
        if (dry != ashore) Fail($"{who}: sollte {(ashore ? "am Ufer stehen" : "neben dem Boot schwimmen")}");
    }

    private async Task RaftRide(GameSession s, BlockPos feet)
    {
        var quiet = new Dictionary<Sound, int>(s.Audio.Played);
        LookFrom(s, Spot(feet, 0, 0, -1.4), Spot(feet, 0, -0.1, -4.6));
        await HandTo(s, 0, new ItemStack(ItemIds.Raft, 1));
        await Click();
        await Until(() => s.Client.Boats.Count == 1, 4, "das Floß schwimmt");
        var raft = s.Client.Boats.Values.First();
        await Seconds(0.6);
        Shot("boot_floss_1_gesetzt");
        LookFrom(s, Spot(feet, 0, 0, -1.4), raft.Position + new Vec3d(0, 0.2, 0));
        await HandTo(s, 1, new ItemStack(ItemIds.Paddle, 1));
        await Click();
        await Until(() => s.Client.Aboard is { Seat: 0 }, 4, "sitzt auf dem Floß");
        s.Player.Body.Yaw = raft.Yaw;
        s.Player.Body.Pitch = -0.25;
        await Seconds(0.8);
        Shot("boot_floss_2_sitzen");
        var goal = Spot(feet, 0, 0, -20);
        var (way, off, _) = await Drive(s, 7, () => Toward(s, goal));
        Note($"Floß: {way:0.0} Blöcke in 7 s, Tempo {raft.Speed:0.0}, Spieler höchstens {off:0.00} neben dem Platz");
        if (way < 11) Fail($"das Floß kommt nur {way:0.0} Blöcke weit");
        if (off > 0.2) Fail($"der Spieler sitzt {off:0.00} neben seinem Platz");
        double turned = Math.IEEERemainder(s.Player.Body.Yaw - raft.Yaw, 2 * Math.PI);
        if (Math.Abs(turned) > 0.02) Fail($"der Blick dreht nicht mit dem Floß ({turned:0.00})");
        Shot("boot_floss_3_fahrt");
        await Outside(s, raft, new Vec3d(3.2, 1.7, -2.6), new Vec3d(0, 0.6, 0), "boot_floss_4_aussen");
        var server = s.Server!.BoatsForTest().Single();
        if ((server.Position - raft.Position).Length > 1) Fail($"Server und Spiel sind sich über das Floß nicht einig ({(server.Position - raft.Position).Length:0.0})");
        Sounded(s, quiet, Sound.PaddleStroke, Sound.LoopHull);
        await Leave(s, feet, ashore: false, "Floß");
        Shot("boot_floss_5_im_wasser");
        s.Server.RemoveBoatForTest(raft.Id);
        await Until(() => s.Client.Boats.Count == 0, 4, "Floß weg");
    }

    private async Task RowboatRide(GameSession s, BlockPos feet)
    {
        var quiet = new Dictionary<Sound, int>(s.Audio.Played);
        LookFrom(s, Spot(feet, 0, 0, -1.4), Spot(feet, 0, -0.1, -4.4));
        await HandTo(s, 0, new ItemStack(ItemIds.RowBoatKeel, 1));
        await Click();
        await Until(() => s.Client.Boats.Count == 1, 4, "der Kiel schwimmt");
        var boat = s.Client.Boats.Values.First();
        LookFrom(s, Spot(feet, 0, 0, -1.4), boat.Position + new Vec3d(0, 0.3, 0));
        await Seconds(0.4);
        Shot("boot_ruder_1_kiel");
        foreach (var (step, i) in boat.Def.Steps.Select((x, i) => (x, i)))
        {
            await HandTo(s, 1, new ItemStack(step.Item == Recipes.AnyPlanks ? BlockIds.Planks : step.Item, step.Count));
            await Click();
            await Until(() => boat.Step == i + 1, 4, $"{step.Name} sind dran");
        }
        Shot("boot_ruder_2_fertig");
        s.Server!.ClearInventoryForTest("Probe");
        await Seconds(0.3);
        await Click();
        await Until(() => s.Client.Aboard is { Seat: 0 }, 4, "sitzt im Ruderboot");
        s.Player.Body.Yaw = boat.Yaw;
        s.Player.Body.Pitch = -0.3;
        await Seconds(0.8);
        Shot("boot_ruder_3_sitzen");
        // unter der niedrigen Brücke hindurch bis ans andere Ende
        var goal = Spot(feet, 0, 0, LakeNorth + 5);
        int shots = 0;
        s.Player.Body.Pitch = -0.1;
        var ride = await Drive(s, 13, () => Toward(s, goal), () =>
        {
            double z = boat.Position.Z - feet.Z;
            if (shots == 0 && z < BridgeAt + 6) { shots++; Shot("boot_ruder_4_vor_der_bruecke"); }
            else if (shots == 1 && z < BridgeAt + 0.4) { shots++; Shot("boot_ruder_5_unter_der_bruecke"); }
        });
        Note($"Ruderboot: {ride.Way:0.0} Blöcke in 13 s, Spieler höchstens {ride.Off:0.00} neben dem Platz, jetzt bei z {boat.Position.Z - feet.Z:0.0}");
        if (ride.Way < 35 || shots < 2) Fail($"das Ruderboot kommt nur {ride.Way:0.0} Blöcke weit");
        if (ride.Off > 0.2) Fail($"der Spieler sitzt {ride.Off:0.00} neben seinem Platz");
        if (ride.Blind) Fail("unter der Brücke stecken die Augen im Holz");
        await Outside(s, boat, new Vec3d(3.6, 1.9, -3.0), new Vec3d(0, 0.5, 0), "boot_ruder_6_aussen");
        // Platz wechseln mit C
        await Tap(Key.C);
        await Until(() => s.Client.Aboard is { Seat: 1 }, 4, "auf dem zweiten Platz");
        await Seconds(0.5);
        Shot("boot_ruder_6c_hinten");
        await Tap(Key.C);
        await Until(() => s.Client.Aboard is { Seat: 0 }, 4, "wieder am Riemen");
        // ans Westufer und an Land
        var shore = Spot(feet, LakeWest - 6, 0, LakeNorth + 14);
        await Drive(s, 8, () => Toward(s, shore));
        s.Player.ProbeInput = default(MoveInput);
        await Seconds(1);
        s.Player.Body.Yaw = Math.PI / 2; // nach Westen, zum Ufer
        Note($"Ruderboot am Ufer: Tempo {boat.Speed:0.0} bei x {boat.Position.X - feet.X:0.0}");
        Shot("boot_ruder_7_am_ufer");
        Sounded(s, quiet, Sound.BoatHammer, Sound.OarStroke, Sound.LoopHull, Sound.HullKnock, Sound.HullCreak);
        await Leave(s, feet, ashore: true, "Ruderboot");
        Shot("boot_ruder_8_an_land");
        s.Server.RemoveBoatForTest(boat.Id);
        await Until(() => s.Client.Boats.Count == 0, 4, "Ruderboot weg");
    }

    private async Task RideTogether(GameSession s, BlockPos feet)
    {
        LookFrom(s, Spot(feet, 0, 0, -1.4), Spot(feet, 0, 0.2, -5));
        var server = s.Server!;
        using var bernd = _boatMate = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        GetTree().ProcessFrame += PumpMate; // Bernds Spiel läuft in jedem Bild mit
        try
        {
            double surface = feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
            int id = server.SpawnBoatForTest(BoatKind.RowBoat, Spot(feet, 0, 0, -4.5) with { Y = surface }, 0);
            await Until(() => s.Client.Boats.ContainsKey(id) && bernd.Boats.ContainsKey(id), 8, "beide kennen das Boot");
            bernd.SendMove(Spot(feet, 1.4, 0, -1.6), 0, 0);
            bernd.UseEntity(id);
            await Until(() => bernd.Aboard is { Seat: 0 }, 5, "Bernd sitzt am Riemen");
            s.Client.UseEntity(id);
            await Until(() => s.Client.Aboard is { Seat: 1 }, 5, "und wir dahinter");
            var boat = s.Client.Boats[id];
            s.Player.Body.Yaw = boat.Yaw;
            s.Player.Body.Pitch = -0.2;
            var quiet = new Dictionary<Sound, int>(s.Audio.Played);
            _mateWish = new HelmWish(1, 0);
            await Drive(s, 3);
            Sounded(s, quiet, Sound.OarStroke, Sound.LoopHull); // Bernd rudert, wir hören es
            Shot("boot_mit_1_fahrgast");
            // gleitet das fremde Boot im Bild? Weg je Bild gegen das gemeldete Tempo, nach derselben Uhr, mit der das Spiel rechnet
            await Seconds(1);
            double worst = 0, over = 0, longest = 0, end = Time.GetTicksUsec() / 1e6 + 3, dt = s.GetProcessDeltaTime();
            var at = boat.Position;
            while (Time.GetTicksUsec() / 1e6 < end)
            {
                await Frame();
                double step = (boat.Position - at).Length;
                at = boat.Position;
                double want = Math.Abs(boat.Speed) * dt, off = Math.Abs(step - want);
                worst = Math.Max(worst, off);
                over = Math.Max(over, off - want * 0.25); // in einem langen Bild ist auch der Weg länger
                longest = Math.Max(longest, dt);
                dt = s.GetProcessDeltaTime(); // gehört schon zum Bild, das jetzt erst gerechnet wird
            }
            Note($"Mitfahren: Tempo {boat.Speed:0.0}, größter Ruck im Bild {worst:0.000} Blöcke, längstes Bild {longest * 1000:0} ms");
            if (boat.Speed < 3) Fail($"Bernd rudert nur mit {boat.Speed:0.0}");
            if (over > 0.03) Fail($"das Boot ruckt im Bild um {worst:0.000} Blöcke");
            await Outside(s, boat, new Vec3d(3.4, 1.8, -2.8), new Vec3d(0, 0.5, 0.3), "boot_mit_2_aussen");
            _mateWish = default;
            await Leave(s, feet, ashore: false, "Fahrgast");
            server.RemoveBoatForTest(id);
            await Until(() => s.Client.Boats.Count == 0, 4, "Boot weg");
        }
        finally
        {
            GetTree().ProcessFrame -= PumpMate;
            _boatMate = null;
            _mateWish = default;
        }
    }

    private async Task SailRide(GameSession s, BlockPos feet)
    {
        double surface = feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
        int id = s.Server!.SpawnBoatForTest(BoatKind.SailBoat, Spot(feet, 0, 0, -6.5) with { Y = surface }, 0);
        LookFrom(s, Spot(feet, 0, 0, -1.4), Spot(feet, 0, 0.2, -5));
        await Until(() => s.Client.Boats.ContainsKey(id), 5, "Segelboot");
        var boat = s.Client.Boats[id];
        s.Client.UseEntity(id);
        await Until(() => s.Client.Aboard is { Seat: 0 }, 5, "sitzt am Ruder");
        var quiet = new Dictionary<Sound, int>(s.Audio.Played);
        s.Player.Body.Yaw = boat.Yaw;
        s.Player.Body.Pitch = -0.1;
        s.Player.ProbeInput = new MoveInput(0, 0, true, false, false); // Leertaste
        await Until(() => (boat.Flags & BoatFlags.Sail) != 0, 3, "Segel gesetzt");
        s.Player.ProbeInput = default(MoveInput);
        var wind = s.Client.Wind;
        var ride = await Drive(s, 5);
        double push = Winds.SailPush(wind.From(boat.Yaw), wind.Strength);
        Note($"Segelboot: Wind {wind.Strength:0.00} unter {wind.From(boat.Yaw) * 180 / Math.PI:0}° (Schub {push:0.00}), {ride.Way:0.0} Blöcke in 5 s ohne Taste, Tempo {boat.Speed:0.0}");
        if (push > 0.4 && ride.Way < 5) Fail($"das Segelboot kommt nur {ride.Way:0.0} Blöcke weit");
        var gras = BlockMaterials.WindVelocity.Normalized();
        var (wx, wz) = s.Client.Wind.Toward;
        if (gras.X * wx + gras.Y * wz < 0.99) Fail("Gras und Segel sehen verschiedenen Wind");
        await Outside(s, boat, new Vec3d(5.5, 3.2, -4.5), new Vec3d(0, 1.2, 0), "boot_segel_1_aussen");
        Sounded(s, quiet, Sound.SailSet, Sound.LoopHull);
        await Tap(Key.R); // Laderaum im Sitzen
        await Until(() => s.InventoryScreen.IsOpen && s.Client.Container is { Kind: ContainerKind.BoatHold, Slots.Length: 12 }, 4, "der Laderaum ist offen");
        await Seconds(0.4);
        Shot("boot_segel_2_laderaum");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        s.Server.RemoveBoatForTest(id);
        await Until(() => s.Client.Boats.Count == 0 && s.Client.Aboard is null, 4, "Boot weg, ausgestiegen");
    }

    /// <summary>Dampf und Akku: Sie fahren, und man hört sie, auch wenn niemand mehr rudert.</summary>
    private async Task EngineRides(GameSession s, BlockPos feet)
    {
        double surface = feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
        foreach (var (kind, seconds, loops) in new (BoatKind, double, Sound[])[] { (BoatKind.Steamer, 4, [Sound.LoopBoatSteam]), (BoatKind.Foil, 3.5, [Sound.LoopBoatMotor, Sound.LoopFoils]) })
        {
            LookFrom(s, Spot(feet, 0, 0, -1.4), Spot(feet, 0, 0.2, -5));
            int id = s.Server!.SpawnBoatForTest(kind, Spot(feet, 0, 0, -6.8) with { Y = surface }, 0);
            await Until(() => s.Client.Boats.ContainsKey(id), 5, "Boot im See");
            var quiet = new Dictionary<Sound, int>(s.Audio.Played);
            s.Client.UseEntity(id);
            await Until(() => s.Client.Aboard is { Seat: 0 }, 5, "sitzt am Steuer");
            var boat = s.Client.Boats[id];
            var ride = await Drive(s, seconds, () => Oars(1));
            Note($"{boat.Def.Name}: {ride.Way:0.0} Blöcke in {seconds:0.0} s, Tempo {boat.Speed:0.0}");
            if (ride.Way < 10) Fail($"{boat.Def.Name} kommt nur {ride.Way:0.0} Blöcke weit");
            Sounded(s, quiet, [.. loops, Sound.LoopHull]);
            s.Player.ProbeInput = default(MoveInput);
            s.Server.RemoveBoatForTest(id);
            await Until(() => s.Client.Boats.Count == 0 && s.Client.Aboard is null, 4, "Boot weg");
        }
    }
}
