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
/// Industrie: Lore und Grubenlok. Ein Rundkurs mit Hügel, Weiche, Stichgleis und Haltegleis unter einem Trichter; gesetzt, geschoben, bestiegen und gefahren wird mit Maus
/// und Tasten wie im Spiel. Gemessen wird, ob die Räder so weit rollen, wie das Fahrzeug fährt, ob die Abstände bleiben und ob das Bild ruhig gleitet.
/// </summary>
public partial class Probe
{
    // Rundkurs um die Füße: Süden vor dem Spieler, im Norden zwei Blöcke hinauf
    private const int LoopWest = -13, LoopEast = 13, LoopNorth = -17, LoopSouth = -4, LoopHalt = 2, LoopPoints = -5, SidingEnd = -14;

    private async Task RailWagons(GameSession s)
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
        await LayLoop(s, feet);

        string only = OS.GetEnvironment("LORE_TEIL"); // beim Bauen nur ein Teil, leer: alles
        bool Part(string name) => only.Length == 0 || only.Split(',').Contains(name);
        if (Part("hand")) await CartByHand(s, feet);
        if (Part("nah")) await WagonsUpClose(s, feet);
        if (Part("kreis")) await TrainRound(s, feet);
        if (Part("fahrer")) await DriveLoco(s, feet);
        if (Part("mit")) await RideWithMate(s, feet);
        if (Part("lexikon")) await WagonPages(s);
        s.Player.ProbeInput = null;
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/zeit 12");
    }

    /// <summary>Wiese, Rundkurs, Weiche mit Stichgleis bis zum Prellbock, Haltegleis mit Truhe und Trichter darüber.</summary>
    private async Task LayLoop(GameSession s, BlockPos feet)
    {
        for (int z0 = LoopNorth - 6; z0 <= 6; z0 += 8)
        {
            var b = new List<(BlockPos, ushort)>();
            for (int z = z0; z < Math.Min(z0 + 8, 7); z++)
            for (int x = LoopWest - 5; x <= LoopEast + 5; x++)
            for (int y = -3; y <= 12; y++)
                b.Add((feet.Offset(x, y, z), y >= 0 ? BlockIds.Air : y == -1 ? Soil.Grass(2) : BlockIds.Dirt));
            s.Server!.SetBlocks([.. b]);
            await Seconds(0.15);
        }
        const int N = 0, E = 1, S = 2, W = 3;
        ushort z_ = Rails.Straight(N), x_ = Rails.Straight(E), upEast = Rails.Slope(E), upWest = Rails.Slope(W);
        var rails = new List<(BlockPos, ushort)>();
        for (int x = LoopWest + 1; x < LoopEast; x++)
        {
            rails.Add((feet.Offset(x, 0, LoopSouth), x == LoopHalt ? (ushort)(Rails.Halt + 1) : x == LoopPoints ? Rails.Points(E, right: true) : x_));
            int up = Math.Min(2, Math.Min(x + 8, 9 - x)); // −8 und −7 hinauf, 7 und 8 hinunter
            bool climbs = x is -8 or -7, falls = x is 8 or 7;
            int y = climbs ? x + 8 : falls ? 8 - x : Math.Max(0, up);
            for (int k = 0; k < y; k++) rails.Add((feet.Offset(x, k, LoopNorth), k == y - 1 ? Soil.Grass(2) : BlockIds.Dirt));
            rails.Add((feet.Offset(x, y, LoopNorth), climbs ? upEast : falls ? upWest : x_));
        }
        for (int z = LoopNorth + 1; z < LoopSouth; z++) rails.AddRange([(feet.Offset(LoopWest, 0, z), z_), (feet.Offset(LoopEast, 0, z), z_)]);
        rails.AddRange([(feet.Offset(LoopWest, 0, LoopNorth), Rails.Curve(E, S)), (feet.Offset(LoopEast, 0, LoopNorth), Rails.Curve(S, W)), (feet.Offset(LoopEast, 0, LoopSouth), Rails.Curve(W, N)), (feet.Offset(LoopWest, 0, LoopSouth), Rails.Curve(N, E))]);
        for (int z = SidingEnd + 1; z < LoopSouth; z++) rails.Add((feet.Offset(LoopPoints, 0, z), z_));
        rails.Add((feet.Offset(LoopPoints, 0, SidingEnd), (ushort)(Rails.Buffer + S)));
        // Ladestelle: zwei Pfosten, Bühne, Trichter und Truhe
        for (int y = 0; y <= 1; y++) rails.AddRange([(feet.Offset(LoopHalt, y, LoopSouth - 1), BlockIds.Planks), (feet.Offset(LoopHalt - 1, y, LoopSouth - 1), BlockIds.Planks)]);
        rails.AddRange([(feet.Offset(LoopHalt, 1, LoopSouth), BlockIds.Hopper), (feet.Offset(LoopHalt, 2, LoopSouth), BlockIds.Chest)]);
        s.Server!.SetBlocks([.. rails]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(LoopWest, 0, LoopSouth)) == Rails.Curve(N, E) && s.Client.World.GetBlock(feet.Offset(0, 2, LoopNorth)) == x_, 15, "der Rundkurs liegt");
        _points = feet.Offset(LoopPoints, 0, LoopSouth);
        await Seconds(1.5);
    }

    private static void HoldKey(Key key, bool pressed) =>
        Godot.Input.ParseInputEvent(new InputEventKey { Device = MouseCapture.ProbeDevice, PhysicalKeycode = key, Keycode = key, Pressed = pressed });

    private async Task ShiftClick()
    {
        HoldKey(Key.Shift, true);
        await Seconds(0.1);
        await Click();
        HoldKey(Key.Shift, false);
        await Seconds(0.15);
    }

    /// <summary>Ein Bild von außen: Stelle und Blickpunkt im Rahmen des Fahrzeugs (rechts, hoch über dem Gleisbett, nach hinten).</summary>
    private async Task WagonShot(GameSession s, WagonView wagon, Vec3d from, Vec3d to, string name, float fov = 50, double wait = 0.3)
    {
        var own = s.Player.GetChildren().OfType<Camera3D>().First();
        var camera = Aside(s, own, fov);
        double end = Time.GetTicksUsec() / 1e6 + wait;
        do
        {
            camera.LookAtFromPosition(s.Renderer.ToLocal(wagon.ToWorld(from)), s.Renderer.ToLocal(wagon.ToWorld(to)), Vector3.Up);
            await Frame();
        }
        while (Time.GetTicksUsec() / 1e6 < end);
        Shot(name);
        Back(own, camera);
        await Frame();
    }

    /// <summary>Kamera neben dem Spieler. Was er in der Hand hält, hängt an seiner eigenen und schwebte sonst im Bild: Es ist so lange unsichtbar.</summary>
    private static Camera3D Aside(GameSession s, Camera3D own, float fov)
    {
        var camera = new Camera3D { Fov = fov, Near = 0.03f, Far = 600 };
        s.AddChild(camera);
        camera.Current = true;
        own.Visible = false;
        return camera;
    }

    private static void Back(Camera3D own, Camera3D camera)
    {
        own.Visible = true;
        own.Current = true;
        camera.QueueFree();
    }

    private async Task ClearWagons(GameSession s)
    {
        foreach (var w in s.Server!.WagonsForTest()) s.Server.RemoveWagonForTest(w.Id);
        await Until(() => s.Client.Wagons.Count == 0, 5, "alle Fahrzeuge weg");
        // die Weiche wieder geradeaus
        if (s.Client.World.GetBlock(_points) is var id && Track.SwitchOf(id).Set) s.Server.SetBlocks((_points, Rails.Thrown(id)));
        await Until(() => !Track.SwitchOf(s.Client.World.GetBlock(_points)).Set, 5, "Weiche geradeaus");
    }

    private BlockPos _points;

    // ---------------- Von Hand ----------------

    /// <summary>Lore setzen, anschieben, öffnen, einsteigen, aussteigen, aufheben; alles mit der Maus.</summary>
    private async Task CartByHand(GameSession s, BlockPos feet)
    {
        var quiet = new Dictionary<Sound, int>(s.Audio.Played);
        var rail = Spot(feet, -5, 0.1, LoopSouth);
        LookFrom(s, Spot(feet, -5, 0, LoopSouth + 2.4), rail);
        await HandTo(s, 0, new ItemStack(ItemIds.MineCart, 1));
        await Seconds(0.4);
        Shot("lore_hand_1_in_der_hand");
        await Click();
        await Until(() => s.Client.Wagons.Count == 1, 4, "die Lore steht auf dem Gleis");
        var cart = s.Client.Wagons.Values.First();
        await Seconds(0.8);
        Shot("lore_hand_2_gesetzt");
        // dagegenlaufen: Sie rollt an und rollt aus
        LookFrom(s, Spot(feet, -7.2, 0, LoopSouth), Spot(feet, 0, 0.8, LoopSouth));
        var from = cart.Position;
        s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
        await Seconds(1.4);
        s.Player.ProbeInput = default(MoveInput);
        double fast = Math.Abs(cart.Speed), apart = (cart.Position - s.Player.WorldPosition).Length;
        await Seconds(4);
        double went = (cart.Position - from).Length;
        Note($"Lore geschoben: {went:0.0} Blöcke weit, beim Loslassen {fast:0.0} Blöcke/s, Abstand zum Spieler {apart:0.00}");
        if (went < 1) Fail("die Lore rollt nicht, wenn man dagegenläuft");
        if (apart < cart.Def.HalfLength + PlayerBody.HalfWidth - 0.08) Fail("der Spieler steckt in der Lore");
        // öffnen und füllen
        LookFrom(s, cart.Position + new Vec3d(0, 0, 1.7), cart.Position + new Vec3d(0, 0.5, 0));
        await HandTo(s, 1, new ItemStack(ItemIds.Stick, 1));
        FillWagon(s, cart.Id, new ItemStack(ItemIds.Coal, 40), new ItemStack(ItemIds.Coal, 24));
        await Click();
        await Until(() => s.InventoryScreen.IsOpen, 4, "das Fenster der Lore geht auf");
        await Seconds(0.5);
        Shot("lore_hand_3_fenster");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        await ShiftClick();
        await Seconds(0.4);
        if (s.Client.Riding is not null) Fail("in die beladene Lore darf niemand steigen");
        FillWagon(s, cart.Id);
        await Seconds(0.3);
        LookFrom(s, cart.Position + new Vec3d(0, 0, 1.7), cart.Position + new Vec3d(0, 0.5, 0));
        await ShiftClick();
        await Until(() => s.Client.Riding is not null, 4, "sitzt in der Lore");
        s.Player.Body.Yaw = cart.Yaw;
        s.Player.Body.Pitch = -0.5;
        await Seconds(0.6);
        Shot("lore_hand_4_sitzen");
        s.Player.ProbeInput = new MoveInput(0, 0, false, false, true);
        await Until(() => s.Client.Riding is null, 4, "ausgestiegen");
        s.Player.ProbeInput = default(MoveInput);
        await Seconds(0.5);
        LookFrom(s, cart.Position + new Vec3d(0, 0, 1.7), cart.Position + new Vec3d(0, 0.5, 0));
        await Seconds(0.2);
        s.Client.Attack(cart.Id);
        await Until(() => s.Client.Wagons.Count == 0, 4, "die leere Lore ist aufgehoben");
        Rattled(s, quiet, Sound.LoopRail);
    }

    private static double WheelOf(GameSession s, int id) => s.Entities.WagonRigOf(id)?.WheelAngle ?? 0;

    private static void FillWagon(GameSession s, int id, params ItemStack[] stacks) => s.Server!.LoadWagonForTest(id, stacks);

    /// <summary>Klänge der Lorenbahn seit <paramref name="before"/>.</summary>
    private void Rattled(GameSession s, Dictionary<Sound, int> before, params Sound[] wanted)
    {
        Note("Klänge: " + string.Join(", ", s.Audio.Played.Where(p => p.Value > before.GetValueOrDefault(p.Key)).Select(p => $"{p.Key} {p.Value - before.GetValueOrDefault(p.Key)}")));
        foreach (var sound in wanted)
            if (s.Audio.PlayedCount(sound) <= before.GetValueOrDefault(sound)) Fail($"{sound} war nicht zu hören");
    }

    // ---------------- Nahbilder ----------------

    private async Task WagonsUpClose(GameSession s, BlockPos feet)
    {
        LookFrom(s, Spot(feet, 0, 0, 4), Spot(feet, 0, 1, 10)); // aus dem Bild
        var server = s.Server!;
        int loco = server.SpawnWagonForTest(WagonKind.Loco, feet.Offset(-6, 0, LoopSouth), 3), cart = server.SpawnWagonForTest(WagonKind.Cart, feet.Offset(-3, 0, LoopSouth), 3);
        await Until(() => s.Client.Wagons.Count == 2, 4, "Lok und Lore stehen");
        var (l, c) = (s.Client.Wagons[loco], s.Client.Wagons[cart]);
        await Seconds(1);
        (string Name, Vec3d From)[] sides =
        [
            ("vorn", new(0.5, 0.75, -2.1)), ("links", new(-2.1, 0.7, -0.2)), ("rechts", new(2.1, 0.7, 0.2)), ("hinten", new(-0.5, 0.95, 2.1)), ("oben", new(0.6, 2.2, 0.7)), ("tief", new(1.3, 0.15, -1.3)),
        ];
        foreach (var (name, from) in sides) await WagonShot(s, l, from, new Vec3d(0, 0.45, 0), $"lore_nah_lok_{name}", wait: 0.15);
        await WagonShot(s, l, new Vec3d(0, 1.5, 1.1), new Vec3d(0, 0.6, 0), "lore_nah_lok_stand", 60, 0.15);
        foreach (var (name, from) in sides) await WagonShot(s, c, from * 0.85, new Vec3d(0, 0.45, 0), $"lore_nah_lore_{name}", wait: 0.15);
        FillWagon(s, cart, [.. Enumerable.Repeat(new ItemStack(ItemIds.Coal, 64), 12)]);
        await Seconds(0.5);
        await WagonShot(s, c, new Vec3d(1.1, 1.5, -1.2), new Vec3d(0, 0.6, 0), "lore_nah_lore_voll");
        s.Client.SendChat("/zeit 23");
        await Seconds(1.2);
        await WagonShot(s, l, new Vec3d(2.6, 1.3, -3.4), new Vec3d(0, 0.3, -1.2), "lore_nah_lok_nacht", 60, 0.5);
        s.Client.SendChat("/zeit 11");
        await ClearWagons(s);
    }

    // ---------------- Rundkurs ----------------

    /// <summary>Lok und drei Loren aufs südliche Gleis, nach Westen gewandt, gekuppelt.</summary>
    private async Task<WagonView[]> MakeTrain(GameSession s, BlockPos feet, int x)
    {
        var server = s.Server!;
        var ids = new List<int> { server.SpawnWagonForTest(WagonKind.Loco, feet.Offset(x, 0, LoopSouth), 3) };
        double at = x + 0.5 + Wagons.Loco.Reach + Wagons.Cart.Reach; // dicht an dicht dahinter
        for (int i = 1; i <= 3; i++, at += 2 * Wagons.Cart.Reach)
        {
            int cell = (int)Math.Floor(at);
            ids.Add(server.SpawnWagonForTest(WagonKind.Cart, feet.Offset(cell, 0, LoopSouth), 3, at: cell + 1 - at));
            if (!server.CoupleForTest(ids[i - 1], -1)) Fail($"Lore {i} lässt sich nicht kuppeln");
        }
        await Until(() => ids.All(id => s.Client.Wagons.ContainsKey(id)), 4, "der Zug steht");
        await Seconds(0.8);
        int trains = server.WagonsForTest().Select(w => w.Train).Distinct().Count();
        if (trains != 1) Fail($"der Zug besteht aus {trains} Teilen");
        return [.. ids.Select(id => s.Client.Wagons[id])];
    }

    private async Task TrainRound(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var quiet = new Dictionary<Sound, int>(s.Audio.Played);
        LookFrom(s, Spot(feet, 0, 0, 2), Spot(feet, 0, 1, -8));
        var train = await MakeTrain(s, feet, -8);
        FillWagon(s, train[1].Id, [.. Enumerable.Repeat(new ItemStack(ItemIds.Coal, 64), 11)]);
        FillWagon(s, train[2].Id, [.. Enumerable.Repeat(new ItemStack(ItemIds.IronOreChunk, 64), 6)]);
        await Seconds(0.4);
        await WagonShot(s, train[1], new Vec3d(4.2, 1.8, -2.5), new Vec3d(0, 0.4, 0.6), "lore_zug_1_steht");
        await WagonShot(s, train[1], new Vec3d(4.4, 0.7, 0.2), new Vec3d(0, 0.5, 0.2), "lore_zug_1b_seite");
        await WagonShot(s, train[0], new Vec3d(-0.9, 1.0, -3), new Vec3d(0, 0.5, 0), "lore_zug_1c_vorn");
        server.SetLeverForTest(train[0].Id, 1);

        // Jedes Bild messen: Weg, Räder, Abstände, Ruckeln
        var way = new double[4];
        var wheel = new double[4];
        var at = train.Select(w => w.Position).ToArray();
        var turned = train.Select(w => WheelOf(s, w.Id)).ToArray();
        double worst = 0, gapLow = 9, gapHigh = 0, high = 0, top = 0, stood = 0;
        int frames = 0;
        void Measure()
        {
            frames++;
            for (int i = 0; i < train.Length; i++)
            {
                var w = train[i];
                double step = (w.Position - at[i]).Length, angle = WheelOf(s, w.Id);
                double roll = Math.Abs(angle - turned[i]) * w.Def.WheelRadius;
                way[i] += step;
                wheel[i] += roll;
                worst = Math.Max(worst, Math.Abs(step - roll));
                (at[i], turned[i]) = (w.Position, angle);
                high = Math.Max(high, w.Position.Y - feet.Y);
                if (i > 0)
                {
                    double gap = (w.Position - train[i - 1].Position).Length;
                    if (i > 1) (gapLow, gapHigh) = (Math.Min(gapLow, gap), Math.Max(gapHigh, gap));
                }
            }
            top = Math.Max(top, Math.Abs(train[0].Speed));
            if (Math.Abs(train[0].Speed) < 0.01) stood += GetProcessDeltaTime();
        }
        async Task Roll(Func<bool> until, double seconds, string what)
        {
            await Until(() => { Measure(); return until(); }, seconds, what);
        }
        double X(int i) => train[i].Position.X - feet.X - 0.5;
        double Z(int i) => train[i].Position.Z - feet.Z - 0.5;
        async Task Snap(int i, Vec3d from, Vec3d to, string name)
        {
            var own = s.Player.GetChildren().OfType<Camera3D>().First();
            var camera = Aside(s, own, 55);
            for (int k = 0; k < 6; k++)
            {
                camera.LookAtFromPosition(s.Renderer.ToLocal(train[i].ToWorld(from)), s.Renderer.ToLocal(train[i].ToWorld(to)), Vector3.Up);
                await Frame();
                Measure();
            }
            Shot(name);
            Back(own, camera);
        }

        // was während der Handgriffe gefahren wurde, zählt nicht in die Messung
        async Task Resume()
        {
            await Frame();
            for (int i = 0; i < train.Length; i++) (at[i], turned[i]) = (train[i].Position, WheelOf(s, train[i].Id));
        }

        // Fahrt im Uhrzeigersinn: Westbogen, Westseite, Hügel, Ostseite, Halt
        await Roll(() => Z(0) < LoopSouth - 2 && Z(3) > LoopSouth - 1.5, 20, "der Zug fährt in den Bogen");
        await Snap(1, new Vec3d(3.6, 2.4, 1), new Vec3d(0, 0.3, 0.3), "lore_zug_2_bogen");
        await Roll(() => X(0) > -6.6 && Z(0) < LoopNorth + 0.5, 30, "der Zug fährt den Hügel hinauf");
        await Snap(1, new Vec3d(3.4, 1.1, 0.4), new Vec3d(0, 0.4, 0), "lore_zug_3_steigung");
        await Snap(0, new Vec3d(-1.6, 1.3, -2.2), new Vec3d(0, 0.5, 0.4), "lore_zug_4_steigung_vorn");
        await Roll(() => X(2) > 7.3 && Z(2) < LoopNorth + 0.5, 30, "der Zug fährt den Hügel hinunter");
        await Snap(2, new Vec3d(3.2, 1.1, 0), new Vec3d(0, 0.3, 0), "lore_zug_5_gefaelle");
        // Haltegleis: Jedes Fahrzeug hält unter dem Trichter
        await Roll(() => Z(0) > LoopSouth - 0.4 && Math.Abs(train[0].Speed) < 0.02, 40, "der Zug hält am Haltegleis");
        await Snap(0, new Vec3d(-3.4, 1.5, -1.2), new Vec3d(0, 0.8, 0), "lore_zug_6a_lok_im_halt");
        await Roll(() => Math.Abs(train[0].Speed) > 0.3, 20, "nach der Lok kommt die erste Lore an die Reihe");
        await Roll(() => Math.Abs(train[0].Speed) < 0.02, 20, "die erste Lore steht unter dem Trichter");
        if (Math.Abs(X(1) - LoopHalt) > 0.3) Fail($"die erste Lore hält bei {X(1):0.0} statt am Trichter");
        float had = train[1].Fill;
        server.PutInContainerForTest(feet.Offset(LoopHalt, 2, LoopSouth), 0, new ItemStack(ItemIds.Coal, 24));
        await Roll(() => train[1].Fill > had, 20, "die erste Lore wird beladen");
        await Snap(1, new Vec3d(-3.2, 1.2, -1.4), new Vec3d(0, 0.6, 0), "lore_zug_6_laden");
        double held = Time.GetTicksUsec() / 1e6;
        await Roll(() => Math.Abs(train[0].Speed) > 0.3, 90, "der Zug fährt nach dem Beladen von selbst weiter");
        held = Time.GetTicksUsec() / 1e6 - held;
        LookFrom(s, Spot(feet, 0, 0, 1.5), Spot(feet, 1, 0.8, LoopSouth));
        await Seconds(0.1);
        Shot("lore_zug_7_vom_bahnsteig");
        await Roll(() => Math.Abs(train[0].Speed) < 0.02, 20, "die zweite Lore hält auch");
        if (server.ContainerSlotsForTest(feet.Offset(LoopHalt, 2, LoopSouth)).Any(k => !k.IsEmpty)) Fail("in der Truhe liegt noch Kohle");
        // Weiche umlegen: Der Zug fährt ins Stichgleis und kehrt am Prellbock um
        var points = _points;
        await Roll(() => X(3) < LoopHalt + 2 && X(0) < LoopPoints - 2 || Z(0) < LoopNorth + 0.5, 90, "der Zug ist an der Weiche vorbei");
        await Roll(() => !server.WagonsForTest().Any(w => Math.Abs(w.Position.X - points.X - 0.5) < 1.5 && Math.Abs(w.Position.Z - points.Z - 0.5) < 1.5), 60, "die Weiche ist frei");
        LookFrom(s, Spot(feet, LoopPoints, 0, LoopSouth + 2.2), Spot(feet, LoopPoints, 0.1, LoopSouth));
        await HandTo(s, 0, ItemStack.Empty);
        await Click();
        await Until(() => Track.SwitchOf(s.Client.World.GetBlock(points)).Set, 4, "die Weiche liegt auf Abzweig");
        LookFrom(s, Spot(feet, -9, 0, LoopSouth + 2.5), Spot(feet, LoopPoints, 0.4, LoopSouth - 2));
        await Resume();
        await Roll(() => Math.Abs(X(1) - LoopPoints) < 0.4 && Z(1) < LoopSouth - 1 && Z(3) > LoopSouth - 0.6, 120, "der Zug fährt über die Weiche ins Stichgleis");
        await Snap(1, new Vec3d(-2.6, 2.2, 3.4), new Vec3d(0, 0.2, 0.8), "lore_zug_8_weiche");
        await Roll(() => Math.Abs(train[0].Speed) < 0.02 && Z(0) < SidingEnd + 1.6, 30, "er hält am Prellbock");
        await Snap(0, new Vec3d(-2.4, 1.2, -1.6), new Vec3d(0, 0.4, 0), "lore_zug_9_prellbock");
        await Roll(() => Z(0) > SidingEnd + 4 && train[0].Lever < 0, 20, "und kehrt von selbst um");
        for (int i = 0; i < 4; i++) Note($"Fahrzeug {i}: gefahren {way[i]:0.00} Blöcke, Räder gerollt {wheel[i]:0.00} Blöcke");
        Note($"größte Abweichung in einem Bild {worst * 1000:0.0} mm, Abstand der Loren (Luftlinie, quer über den Bogen 1,14) {gapLow:0.00} bis {gapHigh:0.00}, höchster Punkt {high:0.00}, Höchsttempo {top:0.0}, {frames} Bilder, geladen in {held:0} s");
        for (int i = 0; i < 4; i++)
            if (Math.Abs(way[i] - wheel[i]) > way[i] * 0.02 + 0.02) Fail($"Fahrzeug {i}: Räder rollen {wheel[i]:0.00} statt {way[i]:0.00} Blöcke");
        if (gapHigh > 1.41 || gapLow < 1.13) Fail($"der Abstand der Loren schwankt: {gapLow:0.00} bis {gapHigh:0.00}");
        if (high < 1.9) Fail("der Zug war nicht oben auf dem Hügel");
        Rattled(s, quiet, Sound.LoopRail, Sound.RailJoint, Sound.LocoChuff, Sound.LocoWhistle);
        await ClearWagons(s);
    }

    // ---------------- Fahrer und Mitfahrer ----------------

    private async Task DriveLoco(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var quiet = new Dictionary<Sound, int>(s.Audio.Played);
        int id = server.SpawnWagonForTest(WagonKind.Loco, feet.Offset(-5, 0, LoopSouth), 3, steam: false);
        int cart = server.SpawnWagonForTest(WagonKind.Cart, feet.Offset(-3, 0, LoopSouth), 3);
        await Until(() => s.Client.Wagons.Count == 2, 4, "Lok und Lore stehen");
        var loco = s.Client.Wagons[id];
        async Task Face(Vec3d from, Vec3d at)
        {
            LookFrom(s, loco.ToWorld(from) with { Y = feet.Y }, loco.ToWorld(at));
            await Seconds(0.25);
        }
        // Brennstoff, Wasser und Feuer mit der Hand
        await Face(new Vec3d(-1.7, 0, 0.1), new Vec3d(0, 0.5, 0.1));
        await HandTo(s, 0, new ItemStack(ItemIds.Coal, 20));
        await Click();
        await Until(() => loco.Fuel > 0, 4, "Kohle liegt im Feuerraum");
        for (int i = 0; i < 3; i++)
        {
            await HandTo(s, 1, new ItemStack(ItemIds.BucketWater, 1));
            float was = loco.Water;
            await Click();
            await Until(() => loco.Water > was, 4, "Wasser im Tank");
        }
        await Seconds(0.3);
        Shot("lore_lok_1_kalt");
        await HandTo(s, 2, new ItemStack(BlockIds.Torch, 1));
        RightMouse(true);
        await Until(() => loco.Lit, 8, "die Lok ist angezündet");
        RightMouse(false);
        await Seconds(0.4);
        await HandTo(s, 3, ItemStack.Empty);
        // Fenster
        await Click();
        await Until(() => s.InventoryScreen.IsOpen, 4, "das Fenster der Lok geht auf");
        await Seconds(0.6);
        Shot("lore_lok_2_fenster");
        s.SetInventoryOpen(false);
        await Until(() => loco.Steam > 0.6f, 40, "die Lok hat Dampf");
        // kuppeln mit einem Klick auf die Kupplung
        await Face(new Vec3d(1.3, 0, 1.0), new Vec3d(0, 0.3, loco.Def.Reach - 0.06));
        Note($"Blick auf die Kupplung: {s.Player.WagonState(loco)}");
        Shot("lore_lok_3_kupplung");
        await Click();
        await Until(() => (loco.Flags & WagonFlags.CoupledBack) != 0, 4, "gekuppelt");
        await Seconds(0.4);
        await Face(new Vec3d(-1.7, 0, 0.6), new Vec3d(0, 0.5, 0.2));
        await ShiftClick();
        await Until(() => s.Client.Riding?.Id == id, 4, "steht auf der Lok");
        s.Player.Body.Yaw = loco.Yaw;
        s.Player.Body.Pitch = -0.32;
        await Seconds(0.8);
        Shot("lore_lok_4_stand");
        double way = 0, off = 0, jerk = 0, turn = 0;
        var at = loco.Position;
        double look = s.Player.Body.Yaw - loco.Yaw;
        s.Player.ProbeInput = new MoveInput(1, 0, false, false, false);
        async Task Ride(double seconds, string? shot = null, double when = 0)
        {
            double begin = Time.GetTicksUsec() / 1e6, now = begin;
            while (now - begin < seconds)
            {
                double before = now, speed = Math.Abs(loco.Speed);
                await Frame();
                now = Time.GetTicksUsec() / 1e6;
                double step = (loco.Position - at).Length;
                at = loco.Position;
                way += step;
                off = Math.Max(off, (s.Player.WorldPosition - loco.Seat).Length);
                if (now - before < 0.05) jerk = Math.Max(jerk, Math.Abs(Math.Abs(loco.Speed) - speed));
                turn = Math.Max(turn, Math.Abs(Math.IEEERemainder(s.Player.Body.Yaw - loco.Yaw - look, 2 * Math.PI)));
                if (shot is not null && now - begin > when) { Shot(shot); shot = null; }
            }
        }
        await Ride(2.6, "lore_lok_5_fahrt", 1.4);
        Note($"Dampf {loco.Steam:0.00}, Tempo {loco.Speed:0.0}");
        s.Player.Body.Pitch = -0.2;
        await Ride(3.4, "lore_lok_6_hinauf", 2.2);
        await Ride(3);
        Shot("lore_lok_7_oben");
        Note($"Lok gefahren: {way:0.0} Blöcke, Spieler höchstens {off:0.000} neben dem Stand, Blick bis {turn:0.000} daneben, Tempo springt höchstens um {jerk:0.00}");
        if (way < 15) Fail("die Lok kommt mit Fahrer nicht vom Fleck");
        if (off > 0.05) Fail("der Fahrer steht neben seinem Platz");
        if (turn > 0.02) Fail("der Blick dreht nicht mit der Lok");
        // zurück, dann aussteigen
        s.Player.ProbeInput = new MoveInput(-1, 0, false, false, false);
        await Seconds(3.5);
        if (loco.Speed > -0.5) Fail($"die Lok fährt nicht zurück (Tempo {loco.Speed:0.0})");
        s.Player.ProbeInput = default(MoveInput);
        await Seconds(2.5);
        s.Player.ProbeInput = new MoveInput(0, 0, false, false, true);
        await Until(() => s.Client.Riding is null, 4, "abgestiegen");
        s.Player.ProbeInput = default(MoveInput);
        await Seconds(0.6);
        Rattled(s, quiet, Sound.LocoChuff, Sound.WagonCouple, Sound.LoopRail);
        _ = cart;
        await ClearWagons(s);
    }

    /// <summary>Bernd fährt die Lok, wir sitzen in der ersten Lore und sehen ihm zu.</summary>
    private async Task RideWithMate(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        LookFrom(s, Spot(feet, -5, 0, -2), Spot(feet, -5, 0.5, LoopSouth));
        using var bernd = _boatMate = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        GetTree().ProcessFrame += PumpMate;
        GetTree().ProcessFrame += PumpWagons;
        try
        {
            var train = await MakeTrain(s, feet, -8);
            await Until(() => bernd.Wagons.Count == 4, 8, "Bernd sieht den Zug");
            var beside = train[0].ToWorld(new Vec3d(-1.6, 0, 0.4)) with { Y = feet.Y };
            double far = (beside - bernd.StartPosition).Length;
            Note($"Bernd kommt {far:0} Blöcke entfernt an");
            for (int step = 1, steps = (int)Math.Ceiling(far / 30); step <= steps; step++) // in Schritten: Der Server nimmt keinen Sprung über 40 Blöcke an
                bernd.SendMove(bernd.StartPosition + (beside - bernd.StartPosition) * ((double)step / steps), 0, 0);
            await Seconds(0.3);
            bernd.UseEntity(train[0].Id, true);
            await Until(() => bernd.Riding?.Id == train[0].Id, 5, "Bernd steht auf der Lok");
            LookFrom(s, train[1].ToWorld(new Vec3d(-1.6, 0, 0)) with { Y = feet.Y }, train[1].ToWorld(new Vec3d(0, 0.5, 0)));
            await Seconds(0.3);
            await ShiftClick();
            await Until(() => s.Client.Riding?.Id == train[1].Id, 5, "und wir sitzen in der ersten Lore");
            s.Player.Body.Yaw = train[1].Yaw;
            s.Player.Body.Pitch = -0.1;
            await Seconds(0.8);
            Shot("lore_mit_1_hinter_bernd");
            foreach (var (name, pitch) in new[] { ("lore_mit_1b_knie", -0.6), ("lore_mit_1c_knie_steil", -1.1) }) // ohne Trichter darüber
            {
                s.Player.Body.Pitch = pitch;
                await Seconds(0.4);
                Shot(name);
            }
            s.Player.Body.Pitch = -0.1;
            await WagonShot(s, train[0], new Vec3d(-2.3, 1.5, -0.6), new Vec3d(0, 0.9, 0.3), "lore_mit_2_bernd_links");
            await WagonShot(s, train[0], new Vec3d(2.1, 1.7, 0.9), new Vec3d(0, 0.8, 0.2), "lore_mit_3_bernd_rechts");
            _mateDrive = 1;
            await Seconds(4.2);
            Shot("lore_mit_4_fahrt");
            await WagonShot(s, train[0], new Vec3d(2.6, 1.9, -2.4), new Vec3d(0, 0.7, 0.9), "lore_mit_5_aussen", wait: 0.1);
            double apart = 0;
            for (int i = 0; i < 240; i++)
            {
                await Frame();
                for (int k = 0; k < 4; k++)
                    if (bernd.Wagons.TryGetValue(train[k].Id, out var his)) apart = Math.Max(apart, (his.Position - train[k].Position).Length);
            }
            Note($"beide sehen denselben Zug, höchstens {apart:0.00} Blöcke auseinander");
            if (apart > 0.6) Fail("die beiden Spieler sehen den Zug an verschiedenen Stellen");
            Shot("lore_mit_6_huegel");
            _mateDrive = 0;
            await Seconds(3);
            // Bernd setzt sich in eine Lore
            bernd.LeaveWagon();
            await Until(() => bernd.Riding is null, 4, "Bernd steigt ab");
            bernd.SendMove(train[2].ToWorld(new Vec3d(-1.6, 0, 0)), 0, 0);
            await Seconds(0.4);
            bernd.UseEntity(train[2].Id, true);
            await Until(() => bernd.Riding?.Id == train[2].Id, 5, "Bernd sitzt in der zweiten Lore");
            await Seconds(0.8);
            await WagonShot(s, train[2], new Vec3d(-2.2, 1.7, -1.4), new Vec3d(0, 0.7, 0), "lore_mit_7_bernd_in_der_lore");
            await WagonShot(s, train[2], new Vec3d(1.2, 2.2, 1.6), new Vec3d(0, 0.6, 0), "lore_mit_8_von_hinten");
        }
        finally
        {
            _mateDrive = 0;
            GetTree().ProcessFrame -= PumpWagons;
            GetTree().ProcessFrame -= PumpMate;
            _boatMate = null;
        }
        await Seconds(0.5);
        await ClearWagons(s);
    }

    private int _mateDrive;

    private void PumpWagons()
    {
        if (_boatMate is null) return;
        _boatMate.DriveWagon(_mateDrive);
        _boatMate.GlideWagons(Math.Min(GetProcessDeltaTime(), 0.5)); // wie im Spiel (PlayerController.LongestFrame), sonst verlöre er in jedem langen Bild Strecke
    }

    private async Task WagonPages(GameSession s)
    {
        if (Core.Help.Lexicon.Find("guide:lorenbahn") is null)
        {
            Note("Lexikon: Der Artikel „Lorenbahn“ kommt mit den Gleisen.");
            return;
        }
        s.OpenLexicon("guide:lorenbahn");
        await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:lorenbahn", 3, "Lexikon: Lorenbahn");
        await Seconds(0.5);
        Shot("lore_lexikon");
        await Tap(Key.H);
        await Until(() => !s.LexiconScreen.IsOpen, 3, "Lexikon zu");
    }
}
