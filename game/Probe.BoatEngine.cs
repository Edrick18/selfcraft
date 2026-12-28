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

namespace Selfcraft.Game;

/// <summary>Kessel heizen, Akkus laden, Scheinwerfer, mit Maus und Tasten wie der Spieler. ANTRIEB_TEIL: nur einzelne Teile (dampf, heizer, saeule, lampe, lexikon).</summary>
public partial class Probe
{
    private async Task BoatEngineLook(GameSession s)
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
        foreach (var old in server.BoatsForTest()) server.RemoveBoatForTest(old.Id); // von einem abgebrochenen Probelauf in derselben Welt
        await DigLake(s, feet);
        string only = OS.GetEnvironment("ANTRIEB_TEIL");
        bool Part(string name) => only.Length == 0 || only.Split(',').Contains(name);
        try
        {
            if (Part("dampf")) await StokeTheBoiler(s, feet);
            if (Part("heizer")) await StokerAboard(s, feet);
            if (Part("saeule")) await ChargeAtThePost(s, feet);
            if (Part("lampe")) await LampsAtNight(s, feet);
            if (Part("lexikon")) await EnginePages(s);
            if (only == "viele") await ManyEngines(s, feet); // dauert lange, darum nur auf Wunsch
        }
        finally
        {
            RightMouse(false);
            s.Player.ProbeInput = null;
        }
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/zeit 12");
    }

    private async Task<BoatView> EngineBoat(GameSession s, BlockPos feet, BoatKind kind, double x, double z, double yaw = 0)
    {
        double surface = feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
        int id = s.Server!.SpawnBoatForTest(kind, Spot(feet, x, 0, z) with { Y = surface }, yaw);
        await Until(() => s.Client.Boats.ContainsKey(id), 5, $"{Boats.Get(kind).Name} im See");
        return s.Client.Boats[id];
    }

    private async Task EngineBoatGone(GameSession s, BoatView boat)
    {
        s.Player.ProbeInput = default(MoveInput);
        s.Server!.RemoveBoatForTest(boat.Id);
        await Until(() => !s.Client.Boats.ContainsKey(boat.Id) && s.Client.Aboard?.Boat != boat, 4, "Boot weg");
    }

    private async Task TakeHelm(GameSession s, BoatView boat, double pitch)
    {
        s.Client.SelectSlot(7);
        await Seconds(0.2);
        s.Client.UseEntity(boat.Id);
        await Until(() => s.Client.Aboard is { Seat: 0 }, 5, "sitzt am Steuer");
        s.Player.Body.Yaw = boat.Yaw;
        s.Player.Body.Pitch = pitch;
        await Seconds(0.8);
    }

    private async Task StokeTheBoiler(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var before = new Dictionary<Sound, int>(s.Audio.Played);
        LookFrom(s, Spot(feet, 0.7, 0, -2.2), Spot(feet, 0.1, -0.1, -4.4));
        var boat = await EngineBoat(s, feet, BoatKind.Steamer, 0, -6.8);
        server.SetBoatFuelForTest(boat.Id, 0);
        await Until(() => boat.Fuel == 0 && boat.Power == 0, 4, "kalt und leer");
        await HandTo(s, 0, new ItemStack(ItemIds.Coal, 20));
        for (int i = 0; i < 6; i++) await Click();
        await Until(() => s.Client.Inventory[0].Count == 14 && boat.Fuel > 0.5, 4, "sechs Stück Kohle vom Ufer aus nachgelegt");
        Shot("antrieb_1_vom_ufer");
        await TakeHelm(s, boat, -0.42);
        Shot("antrieb_2_kalt");
        await Outside(s, boat, new Vec3d(2.6, 3.2, 3.4), new Vec3d(0, 0.3, 0.6), "antrieb_2_kalt_aussen");
        // anzünden: rechte Maustaste halten wie an jeder Feuerstelle
        await HandTo(s, 1, new ItemStack(BlockIds.Torch, 1));
        s.Player.Body.Pitch = -0.6;
        int strikes = s.Audio.PlayedCount(Sound.FlintStrike), ignited = s.Audio.PlayedCount(Sound.Ignite);
        RightMouse(true);
        await Seconds(1.5);
        if ((boat.Flags & BoatFlags.Lit) != 0) Fail("der Kessel brennt schon nach der halben Zeit");
        Shot("antrieb_3_anzuenden");
        await Until(() => (boat.Flags & BoatFlags.Lit) != 0, 3, "der Kessel brennt");
        RightMouse(false);
        if (s.Audio.PlayedCount(Sound.FlintStrike) <= strikes || s.Audio.PlayedCount(Sound.Ignite) <= ignited) Fail("das Anzünden ist nicht zu hören");
        if (s.Client.Inventory[1].Count != 1) Fail("die Fackel ist verbraucht");
        s.Client.SelectSlot(7);
        s.Player.Body.Pitch = -0.42;
        await Until(() => boat.Power > 0.45, 16, "der Druck steigt");
        Shot("antrieb_4_halber_druck");
        server.SetBoatFuelForTest(boat.Id, 0.9, steam: 1);
        await Until(() => boat.Power == 1, 3, "voller Druck");
        await Seconds(1.5);
        Shot("antrieb_5_voller_druck");
        s.Player.Body.Pitch = -0.85;
        await Seconds(0.3);
        Shot("antrieb_5_feuertuer");
        await Outside(s, boat, new Vec3d(2.6, 3.2, 3.4), new Vec3d(0, 0.3, 0.6), "antrieb_5_brennt_aussen");
        await Outside(s, boat, new Vec3d(9, 4, 5), new Vec3d(0, 1.8, 0), "antrieb_6_rauch_stand");
        s.Player.Body.Pitch = -0.15;
        var ride = await Drive(s, 3, () => Oars(1));
        Note($"Dampfboot: {ride.Way:0.0} Blöcke in 3 s, Tempo {boat.Speed:0.0}");
        s.Player.ProbeInput = Oars(1);
        await Outside(s, boat, new Vec3d(9, 4.5, 8), new Vec3d(0, 1.8, 3), "antrieb_6_rauch_fahrt");
        Sounded(s, before, Sound.LoopBoatSteam, Sound.LoopEmbers);
        if (ride.Way < 8) Fail( // mit der Stange wären es keine 7,2
            $"das Dampfboot kommt nur {ride.Way:0.0} Blöcke weit");
        await EngineBoatGone(s, boat);
    }

    private async Task StokerAboard(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        LookFrom(s, Spot(feet, 0, 0, -1.4), Spot(feet, 0, 0.2, -5));
        using var bernd = _boatMate = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        GetTree().ProcessFrame += PumpMate;
        try
        {
            var boat = await EngineBoat(s, feet, BoatKind.Steamer, 0, -6.8);
            await Until(() => bernd.Boats.ContainsKey(boat.Id), 8, "Bernd kennt das Boot");
            await TakeHelm(s, boat, -0.25);
            bernd.SendMove(Spot(feet, 1.4, 0, -1.6), 0, 0);
            bernd.UseEntity(boat.Id);
            await Until(() => bernd.Aboard is { Seat: 1 }, 5, "Bernd sitzt vorn");
            server.SetSlotForTest("Bernd", 0, new ItemStack(BlockIds.Log, 5)); // erst jetzt: Mit Holz in der Hand heizt der Klick
            bernd.SelectSlot(0);
            server.SetBoatFuelForTest(boat.Id, 0.25, steam: 1);
            await Until(() => bernd.Inventory[0].Count == 5 && boat.Fuel < 0.3, 4, "Bernd hat Holz");
            bernd.SendMove(boat.SeatAt(1), (float)boat.Yaw + 2.4f, -0.3f);
            await Drive(s, 1.5, () => Oars(1));
            s.Player.ProbeInput = Oars(1);
            await Outside(s, boat, new Vec3d(3.4, 2.8, 1.8), new Vec3d(-0.2, 0.7, -0.6), "antrieb_7_heizer_vorher");
            double had = boat.Fuel;
            for (int i = 0; i < 3; i++) { bernd.BoatAction(BoatAct.Use); await Seconds(0.15); }
            await Until(() => boat.Fuel > had + 0.1, 3, "Bernd hat nachgelegt");
            await Outside(s, boat, new Vec3d(3.4, 2.8, 1.8), new Vec3d(-0.2, 0.7, -0.6), "antrieb_7_heizer_nachher");
            Shot("antrieb_7_heizer_vom_steuer");
            Note($"Heizer: Vorrat {had:0.00} auf {boat.Fuel:0.00} in Fahrt mit Tempo {boat.Speed:0.0}");
            await EngineBoatGone(s, boat);
        }
        finally
        {
            GetTree().ProcessFrame -= PumpMate;
            _boatMate = null;
        }
    }

    private async Task ChargeAtThePost(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        LookFrom(s, Spot(feet, 0, 0, -1.4), Spot(feet, 3, 0.2, -6));
        BlockPos post = feet.Offset(4, 0, -6), a = post.Offset(0, -1, 0); // der Akku steckt im Steg, damit die Säule frei steht
        var pier = new List<(BlockPos, ushort)>();
        for (int z = -9; z <= -3; z++)
        for (int x = 4; x <= 5; x++) pier.Add((feet.Offset(x, -1, z), BlockIds.Planks));
        server.SetBlocks([.. pier]);
        server.SetBlocks((a, BlockIds.Battery), (post, (ushort)(BlockIds.ShorePost + 1)));
        await Until(() => ShorePower.Is(s.Client.World.GetBlock(post)) && s.Client.World.GetBlock(a) != BlockIds.Planks, 6, "die Säule steht");
        server.SetBatteryForTest(a, 1);
        await HandTo(s, 4, new ItemStack(BlockIds.ShorePost, 1));
        LookFrom(s, Spot(feet, 4.6, 0, -3.4), Spot(feet, 4, 0.5, -6));
        await Seconds(1);
        Shot("antrieb_8_saeule_gegenstand"); // in der Hand, im Feld und davor aufgestellt
        server.SetSlotForTest("Probe", 4, default);
        async Task Post(string state)
        {
            await Glance(s, Spot(feet, 5.5, 1.5, -4.2), Spot(feet, 4, 0.5, -6), $"antrieb_8_saeule_{state}_suedost");
            await Glance(s, Spot(feet, 2.4, 1.3, -7.4), Spot(feet, 4, 0.5, -6), $"antrieb_8_saeule_{state}_nordwest");
        }
        s.Player.Body.Position = Spot(feet, 0, 0, -1.4);
        await Post("frei");
        ShoreState State() => ShorePower.StateOf(s.Client.World.GetBlock(post));
        var boat = await EngineBoat(s, feet, BoatKind.Electric, 1.4, -6.4);
        server.SetBoatFuelForTest(boat.Id, 0);
        await Until(() => boat.Cable == post && s.Entities.CableCount == 1, 5, "das Kabel hängt am Boot");
        await Until(() => State() == ShoreState.Loading, 5, "sie lädt");
        double had = boat.Fuel;
        await Seconds(2.5);
        await Post("laedt");
        await Until(() => boat.Fuel > had, 8, "das Boot wird voller"); // gemeldet wird erst jedes Prozent
        await Outside(s, boat, new Vec3d(-1.6, 2.6, 5.2), new Vec3d(1.8, 0.5, 0.4), "antrieb_9_kabel");
        await Outside(s, boat, new Vec3d(1.6, 1.7, 3.6), new Vec3d(1.6, 0.6, 0.6), "antrieb_9_kabel_nah");
        await Outside(s, boat, new Vec3d(0.6, 1.9, -2.6), new Vec3d(2.4, 0.5, 0.6), "antrieb_9_saeule_nah");
        await TakeHelm(s, boat, -0.5);
        foreach (var (share, name) in ((double, string)[])[(0.95, "voll"), (0.55, "halb"), (0, "leer")])
        {
            if (share == 0) server.SetBlocks((post, BlockIds.Air)); // sonst lädt es gleich wieder
            server.SetBoatFuelForTest(boat.Id, share);
            await Until(() => Math.Abs(boat.Fuel - share) < 0.06, 4, "Ladestand");
            await Seconds(0.3);
            Shot($"antrieb_10_stand_{name}");
        }
        server.SetBlocks((post, (ushort)(BlockIds.ShorePost + 1)));
        await Until(() => boat.Cable == post, 5, "das Kabel hängt wieder");
        server.SetBoatFuelForTest(boat.Id, 1);
        await Until(() => State() == ShoreState.Full, 5, "voll");
        await Post("voll");
        s.Player.Body.Pitch = -0.2;
        await Drive(s, 2.5, () => Oars(1));
        if (boat.Cable is not null || s.Entities.CableCount != 0) Fail("das Kabel hängt noch, obwohl das Boot fährt");
        await Until(() => State() == ShoreState.Free, 4, "die Säule ist wieder frei");
        await EngineBoatGone(s, boat);
        LookFrom(s, Spot(feet, 0, 0, -1.4), Spot(feet, 0, 0.2, -5));
        boat = await EngineBoat(s, feet, BoatKind.Foil, 0, -6.4);
        server.SetBoatFuelForTest(boat.Id, 0.7);
        await TakeHelm(s, boat, -0.45);
        Shot("antrieb_10_stand_tragfluegel");
        await EngineBoatGone(s, boat);
    }

    private async Task LampsAtNight(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        s.Client.SendChat("/zeit 0");
        // hinter der Brücke quer zum See, damit das Ufer frei vor dem Bug liegt, rund 17 Blöcke weit
        foreach (var kind in (BoatKind[])[BoatKind.Steamer, BoatKind.Electric, BoatKind.Foil])
        {
            LookFrom(s, Spot(feet, 5, 0, -36), Spot(feet, 5, 0, -38));
            var lit = await EngineBoat(s, feet, kind, 6, -38, Math.PI / 2);
            server.SetBoatFuelForTest(lit.Id, 1);
            await TakeHelm(s, lit, -0.1);
            await Seconds(1.5);
            Shot($"antrieb_11_ufer_{kind}_ohne");
            await Tap(Key.L);
            await Until(() => (lit.Flags & BoatFlags.Lamp) != 0, 3, "der Scheinwerfer brennt");
            await Seconds(0.4);
            Shot($"antrieb_11_ufer_{kind}_licht");
            await Outside(s, lit, new Vec3d(7, 5, 6), new Vec3d(0, 0.2, -9), $"antrieb_12_ufer_{kind}_aussen");
            await EngineBoatGone(s, lit);
        }
        LookFrom(s, Spot(feet, 0, 0, -1.4), Spot(feet, 0, 0.2, -5));
        var boat = await EngineBoat(s, feet, BoatKind.Steamer, 0, -9);
        await TakeHelm(s, boat, -0.12);
        await Seconds(1.5);
        Shot("antrieb_11_nacht_ohne");
        await Tap(Key.L);
        await Until(() => (boat.Flags & BoatFlags.Lamp) != 0, 3, "der Scheinwerfer brennt");
        await Seconds(0.4);
        Shot("antrieb_11_nacht_licht");
        await Outside(s, boat, new Vec3d(8, 4.5, 2), new Vec3d(0, 0.2, -8), "antrieb_12_nacht_aussen");
        await Outside(s, boat, new Vec3d(-2.4, 2.6, -7), new Vec3d(0, 1, -2), "antrieb_12_nacht_bug");
        // ein zweites Boot leuchtet das Ufer an: Bernds
        using var bernd = _boatMate = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        GetTree().ProcessFrame += PumpMate;
        try
        {
            var other = await EngineBoat(s, feet, BoatKind.Electric, -3, -17, Math.PI / 2);
            await Until(() => bernd.Boats.ContainsKey(other.Id), 8, "Bernd kennt das Boot");
            bernd.SendMove(other.Position + new Vec3d(0, 0, 1.6), 0, 0);
            bernd.UseEntity(other.Id);
            await Until(() => bernd.Aboard is { Seat: 0 }, 5, "Bernd sitzt am Steuer");
            bernd.BoatAction(BoatAct.Lamp);
            await Until(() => (other.Flags & BoatFlags.Lamp) != 0, 3, "Bernds Scheinwerfer brennt");
            await Outside(s, other, new Vec3d(-5, 3.4, 5), new Vec3d(0, 0.3, -6), "antrieb_13_nacht_mitspieler");
            await EngineBoatGone(s, other);
        }
        finally
        {
            GetTree().ProcessFrame -= PumpMate;
            _boatMate = null;
        }
        foreach (int hour in (int[])[21, 12]) // abends leuchtet er voll, mittags darf er das Wasser nicht auswaschen
        {
            s.Client.SendChat($"/zeit {hour}");
            await Seconds(1.5);
            await Outside(s, boat, new Vec3d(8, 4.5, 2), new Vec3d(0, 0.2, -8), $"antrieb_14_licht_um_{hour}");
        }
        await Tap(Key.L);
        await Until(() => (boat.Flags & BoatFlags.Lamp) == 0, 3, "und geht wieder aus");
        await Outside(s, boat, new Vec3d(8, 4.5, 2), new Vec3d(0, 0.2, -8), "antrieb_14_ohne_um_12");
        await EngineBoatGone(s, boat);
        s.Client.SendChat("/zeit 11");
        await Seconds(0.5);
    }

    /// <summary>Ein Bild von einer festen Stelle der Welt aus.</summary>
    private async Task Glance(GameSession s, Vec3d from, Vec3d to, string name)
    {
        var camera = new Camera3D { Fov = 45, Near = 0.05f, Far = 600 };
        s.AddChild(camera);
        camera.Current = true;
        camera.LookAtFromPosition(s.Renderer.ToLocal(from), s.Renderer.ToLocal(to), Vector3.Up);
        await Seconds(0.3);
        Shot(name);
        s.Player.GetChildren().OfType<Camera3D>().First().Current = true;
        camera.QueueFree();
        await Frame();
    }

    /// <summary>Was 24 Boote mit Kessel und Akku kosten: die Hälfte fährt im Kreis, alle Kessel rauchen, alle Scheinwerfer brennen.</summary>
    private async Task ManyEngines(GameSession s, BlockPos feet)
    {
        await DigBay(s, feet);
        s.Player.Teleport(Spot(feet, 0, 0, 1));
        var camera = new Camera3D { Fov = 62, Near = 0.05f, Far = 600 };
        s.AddChild(camera);
        camera.Current = true;
        camera.LookAtFromPosition(s.Renderer.ToLocal(Spot(feet, 0, 7, 3)), s.Renderer.ToLocal(Spot(feet, 0, 0, -24)), Vector3.Up);
        await Seconds(4);
        BoatKind[] kinds = [BoatKind.Steamer, BoatKind.Electric, BoatKind.Foil];
        var fleet = new CrowdBoat[24];
        for (int i = 0; i < fleet.Length; i++) fleet[i] = new CrowdBoat(kinds[i % 3], Spot(feet, -30 + i % 6 * 12, 0, -10 - i / 6 * 13), i, i % 2 == 0 ? 3.5 : 0);
        double hear = 0;
        void Sail()
        {
            double now = Time.GetTicksUsec() / 1e6;
            if (now < hear) return;
            hear = now + CrowdHear;
            foreach (var b in fleet)
            {
                if (!s.Client.Boats.TryGetValue(b.Id, out var view)) continue;
                if ((view.Flags & BoatFlags.Lamp) == 0) view.Apply(new BoatStateMsg(b.Id, BoatFlags.Lit | BoatFlags.Lamp, (byte)view.Step, (ushort)view.Added, 1, 0.7f, 0, [int.MaxValue]));
                if (b.Radius <= 0) continue;
                double speed = view.Def.Speed * 0.6, spin = speed / b.Radius, yaw = b.Yaw + now * spin;
                var at = b.Middle + new Vec3d(Math.Cos(yaw) * b.Radius, 0, -Math.Sin(yaw) * b.Radius);
                view.Hear(new BoatMoveMsg(b.Id, at with { Y = view.Position.Y }, (float)Math.IEEERemainder(yaw, 2 * Math.PI), (float)speed, 0, (float)spin, 0, -0.4f));
            }
        }
        var still = fleet.Select(b => b with { Radius = 0 }).ToArray(); // gemeldet wird hier oben
        var sync = DisplayServer.WindowGetVsyncMode();
        DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), true);
        GetTree().ProcessFrame += Sail;
        try
        {
            for (int round = 1; round <= 2; round++)
            {
                Note($"Ohne Boote {round}: {await Weigh(s, [], 4)}");
                foreach (var b in fleet) b.Id = s.Server!.SpawnBoatForTest(b.Kind, b.Middle, b.Yaw);
                await Until(() => fleet.All(b => s.Client.Boats.ContainsKey(b.Id)), 5, "alle Boote sind in Sicht");
                await Weigh(s, still, 5);
                Note($"Mit 24 Kessel- und Akkubooten {round}: {await Weigh(s, still, 5)}");
                if (round == 1) Shot("antrieb_viele");
                foreach (var b in fleet) s.Server!.RemoveBoatForTest(b.Id);
                await Until(() => s.Client.Boats.Count == 0, 5, "alle Boote sind weg");
                await Seconds(0.5);
            }
        }
        finally
        {
            GetTree().ProcessFrame -= Sail;
            DisplayServer.WindowSetVsyncMode(sync);
            RenderingServer.ViewportSetMeasureRenderTime(GetViewport().GetViewportRid(), false);
            camera.QueueFree();
            s.Player.GetChildren().OfType<Camera3D>().First().Current = true;
        }
    }

    private async Task EnginePages(GameSession s)
    {
        s.OpenLexicon("guide:boote");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:boote", 3, "Lexikon: Boote");
        await Seconds(0.5);
        s.LexiconScreen.ScrollForProbe(1500);
        for (int page = 1; page <= 4; page++)
        {
            await Seconds(0.3);
            Shot($"antrieb_lexikon_{page}");
            if (!s.LexiconScreen.ScrollForProbe(560)) break;
        }
        await Tap(Key.H);
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
    }
}
