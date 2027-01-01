using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

namespace Selfcraft.Game;

/// <summary>Wege über Schluchten: Hängebrücke, Zugbrücke, Seilbahn, Wurfhaken, und alle Teile im Fach, in der Hand und am Boden.</summary>
public partial class Probe
{
    // ---------------- Helfer ----------------

    /// <summary>Mitspieler mit eigenem Körper, der jedes Bild mitläuft.</summary>
    private sealed class SpanMate(GameClient client) : IDisposable
    {
        public readonly GameClient Client = client;
        public readonly PlayerBody Body = new();
        public MoveInput Input;
        public bool Free;

        public void Step(double dt)
        {
            dt = Math.Min(0.1, dt);
            Client.Poll(_ => { });
            Client.GlideSpans(dt, []);
            if (Client.CarSeatOf(Client.PlayerId) is var (car, line, seat)) (Body.Position, Body.Velocity) = (car.Seat(line, car.D, seat), Vec3d.Zero);
            else if (!Free && Client.World.HasChunk(Body.Position.ToBlockPos().Chunk))
                for (double left = dt; left > 1e-9; left -= 1.0 / 60) Body.Step(Client.World, Input, Math.Min(left, 1.0 / 60));
            Client.SendMove(Body.Position, (float)Body.Yaw, 0);
        }

        public void Dispose() => Client.Dispose();
    }

    private async Task<SpanMate> SpanBernd(GameSession s, Vec3d at, double yaw)
    {
        var mate = new SpanMate(GameClient.Connect("127.0.0.1", s.Server!.Port, "Bernd", TimeSpan.FromSeconds(10)));
        (mate.Body.Position, mate.Body.Yaw, mate.Free) = (at, yaw, true);
        for (double t = 0; t < 1.2; t += GetProcessDeltaTime()) { await Frame(); mate.Client.Poll(_ => { }); }
        s.Client.SendChat(FormattableString.Invariant($"/tp {at.X} {at.Y} {at.Z} Bernd"));
        for (double t = 0; t < 1; t += GetProcessDeltaTime()) { await Frame(); mate.Client.Poll(_ => { }); }
        mate.Free = false;
        return mate;
    }

    /// <summary>So lange laufen lassen; wahr, sobald <paramref name="until"/> eintritt.</summary>
    private async Task<bool> SpanRun(double seconds, SpanMate? mate = null, Func<bool>? until = null, Action? each = null)
    {
        for (double t = 0; t < seconds; t += GetProcessDeltaTime())
        {
            await Frame();
            mate?.Step(GetProcessDeltaTime());
            each?.Invoke();
            if (until?.Invoke() == true) return true;
        }
        return until is null;
    }

    private async Task SpanClick(GameSession s, double hold = 0.1, bool sneak = false)
    {
        if (sneak) { HoldKey(Key.Shift, true); await Seconds(0.12); }
        GunMouse(MouseButton.Right, true);
        await Seconds(hold);
        GunMouse(MouseButton.Right, false);
        if (sneak) { await Seconds(0.05); HoldKey(Key.Shift, false); }
        await Seconds(0.25);
    }

    /// <summary>Freie Kamera, die der Szene folgt, während Mitspieler und Fahrzeuge laufen.</summary>
    private async Task SpanView(GameSession s, Func<(Vec3d From, Vec3d To)> aim, string name, float fov = 50, double settle = 0.5, SpanMate? mate = null, Action? each = null)
    {
        bool hud = s.Hud.Visible;
        s.Hud.Visible = false;
        await Closeup(s, () =>
        {
            mate?.Step(GetProcessDeltaTime());
            each?.Invoke();
            var (from, to) = aim();
            return (s.Renderer.ToLocal(from), s.Renderer.ToLocal(to));
        }, name, fov, settle);
        s.Hud.Visible = hud;
    }

    /// <summary>Wiese mit einer Schlucht quer durch: Ufer bis x = −<paramref name="half"/> und ab x = <paramref name="half"/>.</summary>
    private async Task<BlockPos> SpanGorge(GameSession s, int half, int deep = 9)
    {
        var feet = await SpeciesMeadow(s);
        var b = new List<(BlockPos, ushort)>();
        for (int z = -16; z <= 8; z++)
        for (int x = -half - 1; x <= half + 1; x++)
            for (int y = -deep - 1; y < 0; y++)
                if (Math.Abs(x) < half) b.Add((feet.Offset(x, y, z), y == -deep - 1 ? BlockIds.Gravel : y == -deep && Math.Abs(x) < half - 2 ? BlockIds.Water : BlockIds.Air));
                else if (y < -2) b.Add((feet.Offset(x, y, z), (x + z * 3 + y * 5) % 7 == 0 ? BlockIds.Granite : BlockIds.Stone));
        foreach (int z in (int[])[-17, 9])
            for (int x = -half; x <= half; x++)
            for (int y = -deep - 1; y < 0; y++) b.Add((feet.Offset(x, y, z), BlockIds.Stone));
        s.Server!.SetBlocks([.. b]);
        await Seconds(1.2);
        return feet;
    }

    private void SpanExpect(bool ok, string what)
    {
        if (ok) Note("gut: " + what); else Fail(what);
    }

    private static readonly ushort SpanCrowbar = Crowbars.Of(Metal.Iron);

    // ---------------- Hängebrücke ----------------

    private async Task SpansBridge(GameSession s)
    {
        var server = s.Server!;
        const int half = 7;
        var feet = await SpanGorge(s, half);
        Vec3d P(double x, double y, double z) => Spot(feet, x, y, z);
        // drei Ausführungen nebeneinander: Hanf mit einem Feld, Kette mit Eisenpfosten, Stahl zwei Felder breit
        (int Z, int Wide, ushort Post)[] rows = [(0, 2, SpanIds.Post), (-5, 2, SpanIds.IronPost), (-11, 3, SpanIds.IronPost)];
        server.SetBlocks([.. rows.SelectMany(r => new[] { (-half, 0), (-half, r.Wide), (half, 0), (half, r.Wide) }.Select(p => (feet.Offset(p.Item1, 0, r.Z + p.Item2), r.Post)))]);
        await Seconds(0.8);

        // die erste mit der Maus: Seil an den Pfosten, drüben an den anderen
        await HandTo(s, 0, new ItemStack(ItemIds.Rope, 16));
        LookFrom(s, P(-half - 1.4, 0, -0.8), P(-half, 0.6, 0));
        await Seconds(0.4);
        Shot("bruecke_01_pfosten");
        await SpanClick(s);
        SpanExpect(s.Client.SpanStart is not null, "das Seil ist am Pfosten angebunden");
        LookFrom(s, P(half + 2.2, 0, 1.2), P(half, 0.6, 0));
        await Seconds(0.5);
        SpanExpect(s.SpanView.GhostShown, "die Brücke ist im Voraus zu sehen");
        Shot("bruecke_02_vorschau");
        await SpanClick(s);
        await Until(() => s.Client.World.Spans.Bridges.Count == 1, 4, "gespannt");
        int id = s.Client.World.Spans.Bridges.First().Id;
        Footbridge First() => s.Client.World.Spans.Bridge(id)!;
        await SpanView(s, () => (P(0, 1.8, 9), P(0, -0.6, 1)), "bruecke_03_nur_seile", 62);

        // Bretter: eines einzeln, dann alle
        await HandTo(s, 0, new ItemStack(BlockIds.Planks, 40));
        LookFrom(s, P(-half - 0.6, 0, 1), P(-half + 1.6, -0.15, 1));
        await Seconds(0.4);
        SpanExpect(s.Player.AimedSpan is { Sort: SpanSort.Bridge }, "die leere Brücke ist im Blick");
        Shot("bruecke_04_brett_hinweis");
        await SpanClick(s);
        SpanExpect(First().Planks.Count(p => p != 0) == 1, "ein Brett liegt");
        await SpanClick(s, sneak: true);
        await Until(() => First().Planks.All(p => p != 0), 4, "alle Bretter liegen");

        // die beiden anderen über den Server, Bretter in verschiedenem Holz
        foreach (var (z, wide, _) in rows[1..])
        {
            byte make = (byte)(wide == 2 ? 1 : 2);
            var bridge = Footbridge.Between(900 + make, feet.Offset(-half, 0, z), feet.Offset(half, 0, z), make, p => SpanIds.IsPost(server.BlockForTest(p))).Bridge!;
            await PutSpan(s, bridge with { Planks = [.. Enumerable.Range(0, bridge.Boards).Select(k => (byte)(make == 1 ? k is 9 or 10 or 17 ? 0 : 1 + (k * 7 + k / 3) % 4 : 3))] });
        }
        await HandTo(s, 0, ItemStack.Empty);
        await SpanView(s, () => (P(-3, 3.4, 10), P(0.5, -1.2, -4)), "bruecke_05_alle_drei", 62, 1);
        await SpanView(s, () => (P(-half + 2.6, 1.3, 3.4), P(-half + 0.4, 0.3, 0.9)), "bruecke_06_hanf_nah", 46);
        await SpanView(s, () => (P(-half + 2.6, 1.3, -1.6), P(-half + 0.4, 0.3, -4)), "bruecke_07_kette_nah", 46);
        await SpanView(s, () => (P(-half + 2.8, 1.3, -6.6), P(-half + 0.4, 0.3, -9.6)), "bruecke_08_stahl_nah", 46);
        await SpanView(s, () => (P(-1.2, 1.5, -2.2), P(0.2, -0.8, -4)), "bruecke_09_luecken", 50);

        // hinübergehen, mit Blick nach vorn; die Brücke gibt nach
        LookFrom(s, P(-half - 2, 0, 1), P(half, 0.9, 1));
        await Seconds(0.3);
        double most = 0, jump = 0, low = 99, dt = 1, at = 0;
        Vec3d before = s.Client.SwayAt(s.Player.WorldPosition);
        HoldKey(Key.W, true);
        bool over = false, shot = false;
        over = await SpanRun(12, null, () => s.Player.WorldPosition.X > feet.X + 0.5 + half + 1, () =>
        {
            var now = s.Client.SwayAt(s.Player.WorldPosition);
            double was = dt, x = s.Player.WorldPosition.X - feet.X;
            dt = GetProcessDeltaTime();
            // das Bild zählt erst seit dem letzten Aufruf: die längere der beiden Bildzeiten gilt
            if (x > 2 - half && x < half - 1 && (now - before).Length / Math.Max(0.005, Math.Max(was, dt)) is var v && v > jump) (jump, at) = (v, x);
            most = Math.Max(most, now.Length);
            before = now;
            low = Math.Min(low, s.Player.WorldPosition.Y - feet.Y);
            if (!shot && s.Player.WorldPosition.X > feet.X) { shot = true; Shot("bruecke_10_mitten_darauf"); }
        });
        HoldKey(Key.W, false);
        Note($"Hängebrücke: schwankt bis {most:0.00} Blöcke, schnellste Bewegung {jump:0.00} Blöcke/s bei {at:0.0}, tiefster Punkt {low:0.00}");
        SpanExpect(over && low > -1.3, "zu Fuß hinüber");
        SpanExpect(most is > 0.03 and < 0.6 && jump < 1.5, "sie schwankt sanft");

        // Bernd geht, ein Schaf steht darauf, ein Karren wird gezogen
        int sheep = server.SpawnAnimalForTest(EntityKind.Sheep, 0, P(3, -0.2, 1.1), 8);
        using (var bernd = await SpanBernd(s, P(-half - 1, 0, 1), PlayerYaw(1, 0)))
        {
            bernd.Input = new MoveInput(1, 0, false, false, false);
            LookFrom(s, P(-half - 3, 0, 5), P(0, 0, 1));
            await SpanRun(1.9, bernd);
            await SpanView(s, () => (bernd.Body.Position + new Vec3d(2.6, 1.6, 3.4), bernd.Body.Position + new Vec3d(0.3, 0.5, 0)), "bruecke_11_bernd_geht", 50, 0.35, bernd);
            bernd.Input = default;
            await SpanRun(0.5, bernd);
            await SpanView(s, () => (P(2, 1.3, 5.2), P(2, -0.4, 1)), "bruecke_12_bernd_und_schaf", 56, 0.5, bernd);
        }
        server.RemoveCreatureForTest(sheep);
        await HandTo(s, 0, new ItemStack(ItemIds.Cart, 1));
        LookFrom(s, P(-half - 3.4, 0, -9.5), P(-half - 1.8, 0, -9.5));
        await Seconds(0.3);
        await SpanClick(s);
        await Until(() => server.Carts().Length == 1 && s.Client.Entities.Values.Any(e => e.Kind == EntityKind.Cart), 4, "der Karren steht");
        int cart = s.Client.Entities.Values.First(e => e.Kind == EntityKind.Cart).Id;
        LookFrom(s, P(-half + 0.4, 0.05, -9.5), P(half, 0.8, -9.5));
        s.Client.UseEntity(cart, shift: true);
        await Seconds(0.3);
        HoldKey(Key.W, true);
        await SpanRun(2.1);
        HoldKey(Key.W, false);
        await Seconds(0.4);
        Shot("bruecke_13_voraus");
        await SpanView(s, () => (P(-1.5, 2.1, -5.4), P(0, -0.1, -9.6)), "bruecke_14_karren", 56);
        HoldKey(Key.W, true);
        bool cartOver = await SpanRun(6, null, () => server.Carts() is [var c] && c.Position.X > feet.X + half + 0.5);
        HoldKey(Key.W, false);
        SpanExpect(cartOver, "der Karren kommt hinüber");
        server.RemoveCreatureForTest(cart);

        // ein Brett mit der Brechstange heraus, Anzeige oben
        await HandTo(s, 0, new ItemStack(SpanCrowbar, 1));
        LookFrom(s, P(-half - 0.4, 0, 1), P(-half + 1.8, -0.2, 1));
        await Seconds(0.4);
        Shot("bruecke_15_brechstange");
        await SpanClick(s);
        SpanExpect(First().Planks.Count(p => p == 0) == 1, "ein Brett ist heraus");
        await Seconds(0.3);
        Shot("bruecke_16_luecke");
        SpanExpect(s.SpanView.Drawn.Bridges == 3, "alle drei gezeichnet");
        ClearSpans(s);
        server.ClearInventoryForTest("Probe");
    }

    /// <summary>Alles Gespannte wieder fort, auch beim Spieler.</summary>
    private static void ClearSpans(GameSession s)
    {
        foreach (var (sort, id) in s.Server!.SpansForTest(sp =>
        {
            List<(SpanSort, int)> all = [.. sp.Cars.Select(c => (SpanSort.Car, c.Id)), .. sp.Cables.Select(c => (SpanSort.Cable, c.Id)), .. sp.Bridges.Select(b => (SpanSort.Bridge, b.Id)),
                .. sp.Flaps.Select(f => (SpanSort.Flap, f.Id)), .. sp.Hooks.Select(h => (SpanSort.Hook, h.Id))];
            foreach (var (what, which) in all)
                switch (what)
                {
                    case SpanSort.Car: sp.RemoveCar(which); break;
                    case SpanSort.Cable: sp.RemoveCable(which); break;
                    case SpanSort.Bridge: sp.RemoveBridge(which); break;
                    case SpanSort.Flap: sp.RemoveFlap(which); break;
                    default: sp.RemoveHook(which); break;
                }
            return all;
        }))
            s.Server!.TellSpanForTest(new SpanGoneMsg(sort, id));
    }

    private static double PlayerYaw(double x, double z) => Math.Atan2(-x, -z);

    /// <summary>Etwas Gespanntes, wie es der Server meldet, ohne es von Hand zu bauen.</summary>
    private async Task PutSpan(GameSession s, object what)
    {
        s.Server!.SpansForTest(sp =>
        {
            switch (what)
            {
                case Footbridge b: sp.Put(b); break;
                case Drawbridge f: sp.Put(f); break;
                case Cable c: sp.Put(c); break;
                case CableCar c: sp.Put(c); break;
                case HookRope h: sp.Put(h); break;
            }
            return 0;
        });
        Core.Net.ContentMsg msg = what switch
        {
            Footbridge b => new BridgeMsg(b), Drawbridge f => FlapMsg.Of(f), Cable c => new CableMsg(c), CableCar c => CarMsg.Of(c), HookRope h => new HookMsg(h), _ => throw new ArgumentException(null, nameof(what)),
        };
        s.Server!.TellSpanForTest(msg);
        await Seconds(0.15);
    }

    // ---------------- Zugbrücke ----------------

    private async Task SpansDraw(GameSession s)
    {
        var server = s.Server!;
        const int half = 3;
        var feet = await SpanGorge(s, half, 5);
        Vec3d P(double x, double y, double z) => Spot(feet, x, y, z);
        // Torhaus am Westufer: Mauer mit Durchgang, darin die Winde
        const int gate = -half - 1, z0 = -6;
        var b = new List<(BlockPos, ushort)>();
        for (int z = -5; z <= 5; z++)
        for (int y = 0; y <= 8; y++)
            if (Math.Abs(z) >= 2 || y > 6) b.Add((feet.Offset(gate, y, z0 + z), y == 8 && z % 2 == 0 ? BlockIds.Air : MoreRocks.Ashlar(1)));
        for (int z = -1; z <= 1; z++) b.Add((feet.Offset(-half, -1, z0 + z), SpanIds.Hinge + 1));
        foreach (int z in (int[])[-1, 1])
        {
            b.Add((feet.Offset(-half, 7, z0 + z), MoreRocks.Ashlar(1)));
            b.Add((feet.Offset(-half, 6, z0 + z), SpanIds.Pulley + 1));
        }
        BlockPos winch = feet.Offset(-half - 3, 0, z0 + 3);
        b.Add((winch, SpanIds.Winch + 3));
        server.SetBlocks([.. b]);
        await Seconds(0.8);

        await HandTo(s, 0, new ItemStack(BlockIds.Planks, 40));
        LookFrom(s, P(-half - 1.8, 0, z0), P(-half + 0.2, -0.1, z0));
        await Seconds(0.4);
        Shot("zug_01_scharnier");
        for (int k = 0; k < 2 * half - 1; k++)
        {
            await SpanClick(s);
            Aim(s, P(-half + 0.2, -0.1, z0));
        }
        SpanExpect(s.Client.World.Spans.Flaps.FirstOrDefault()?.Length == 2 * half - 1, "die Klappe reicht hinüber");
        if (s.Client.World.Spans.Flaps.FirstOrDefault() is not { } flap) return;
        await HandTo(s, 0, new ItemStack(SpanIds.Chain, 16));
        LookFrom(s, P(-half - 3, 0, z0 + 0.8), P(-half - 3, 0.5, z0 + 3));
        await Seconds(0.3);
        Shot("zug_02_winde");
        await SpanClick(s);
        LookFrom(s, P(-half - 1.8, 0, z0), P(-half, -0.1, z0 + 0.3));
        await Seconds(0.3);
        await SpanClick(s);
        SpanExpect(flap.Connected, "die Ketten hängen");
        await HandTo(s, 0, ItemStack.Empty);
        await SpanView(s, () => (P(5, 3.6, 2.5), P(-1.6, 1.6, z0)), "zug_03_unten", 58, 0.8);
        await SpanView(s, () => (P(0.3, 1.3, z0 + 3), P(-half + 1.2, -0.1, z0 + 1)), "zug_04_scharnier_nah", 50);
        await SpanView(s, () => (P(-half + 1.6, 6.2, z0 + 1.9), P(-half, 6.4, z0 + 1)), "zug_05_rolle_nah", 46);

        // kurbeln mit gehaltener Taste, dabei zusehen
        LookFrom(s, P(-half - 3, 0, z0 + 0.8), P(-half - 3, 0.5, z0 + 3));
        await Seconds(0.3);
        SpanExpect(s.Player.Target?.Block == winch, "die Winde ist im Blick");
        GunMouse(MouseButton.Right, true);
        double jump = 0, was = flap.Angle, last = 1;
        void Watch()
        {
            // ein Foto hält das Bild kurz an, danach holt sie das auf
            double dt = GetProcessDeltaTime();
            if (dt < 0.04 && last < 0.04) jump = Math.Max(jump, Math.Abs(flap.Angle - was));
            (was, last) = (flap.Angle, dt);
        }
        await SpanRun(2.6, null, null, Watch);
        Shot("zug_06_kurbeln");
        await SpanView(s, () => (P(5, 3.2, 2), P(-1.6, 2, z0)), "zug_07_halb", 58, 2, null, Watch);
        await SpanView(s, () => (P(-half - 4.6, 1.6, z0 + 1.2), P(-half - 3, 0.5, z0 + 3)), "zug_08_winde_dreht", 46, 0.5, null, Watch);
        bool up = await SpanRun(10, null, () => flap.Angle >= Drawbridge.Upright, Watch);
        GunMouse(MouseButton.Right, false);
        SpanExpect(up, "ganz aufgezogen");
        Note($"Zugbrücke: größter Schritt von Bild zu Bild {jump:0.000} rad");
        SpanExpect(jump < 0.035, "sie bewegt sich ohne Ruck");
        await SpanView(s, () => (P(5, 3, 1.5), P(-half, 2.6, z0)), "zug_09_oben", 58, 0.6);
        LookFrom(s, P(-half - 2.2, 0, z0), P(-half, 1.6, z0));
        await Seconds(0.5);
        Shot("zug_10_tor_zu");

        // mit der Welle: Motorersatz Wasserrad hinter der Winde, ein Klick senkt sie; Bernd steht im Weg und hält sie auf
        var wheel = winch.Offset(-2, 0, 0);
        var power = new Dictionary<BlockPos, ushort> { [winch.Offset(-1, 0, 0)] = BlockIds.Axle, [wheel] = BlockIds.WaterWheel };
        for (int dz = -4; dz <= 4; dz++)
        {
            power[wheel.Offset(0, -2, dz)] = BlockIds.Stone;
            power[wheel.Offset(0, -1, dz)] = BlockIds.Air; // die Rinne im Ufer
            power[wheel.Offset(-1, -1, dz)] = BlockIds.Stone;
            power[wheel.Offset(1, -1, dz)] = BlockIds.Stone;
        }
        (power[wheel.Offset(0, -1, -4)], power[wheel.Offset(0, -1, 4)], power[wheel.Offset(0, -1, -3)]) = (BlockIds.Stone, BlockIds.Stone, BlockIds.Water);
        server.SetBlocks([.. power.Select(x => (x.Key, x.Value))]);
        await Until(() => server.PowerAt(winch).Supply > 0, 20, "die Welle dreht sich");
        using (var bernd = await SpanBernd(s, P(1, -4.9, z0), PlayerYaw(-1, 0)))
        {
            // er steht unten im Graben und stört nicht; dann auf dem Ostufer, wo die Spitze aufsetzt
            LookFrom(s, P(-half - 3, 0, z0 + 0.8), P(-half - 3, 0.5, z0 + 3));
            await SpanRun(0.4, bernd);
            GunMouse(MouseButton.Right, true);
            await SpanRun(0.1, bernd);
            GunMouse(MouseButton.Right, false);
            SpanExpect(await SpanRun(4, bernd, () => flap.Angle < 1.1), "ein Klick genügt");
            await SpanView(s, () => (P(5.5, 2.6, 0), P(-1.4, 1.6, z0)), "zug_11_mit_welle", 58, 0.2, bernd);
            SpanExpect(await SpanRun(9, bernd, () => flap.Angle <= 0), "sie liegt wieder");
            s.Client.SendChat(FormattableString.Invariant($"/tp {P(0, 0, z0).X} {feet.Y + 0.05} {P(0, 0, z0).Z} Bernd"));
            bernd.Free = true;
            await SpanRun(0.6);
            (bernd.Body.Position, bernd.Body.Velocity, bernd.Free) = (P(0, 0.05, z0), Vec3d.Zero, false);
            await SpanRun(0.6, bernd);
            GunMouse(MouseButton.Right, true);
            await SpanRun(0.1, bernd);
            GunMouse(MouseButton.Right, false);
            await SpanRun(1.2, bernd);
            SpanExpect(flap.Angle < 0.02, "sie wartet, solange Bernd darauf steht");
            Shot("zug_12_wartet");
            await SpanView(s, () => (P(3.6, 2.2, z0 + 4), P(-0.8, 0.6, z0)), "zug_13_bernd_darauf", 52, 0.4, bernd);
        }
        ClearSpans(s);
        server.ClearInventoryForTest("Probe");
    }

    // ---------------- Seilbahn ----------------

    private async Task SpansCable(GameSession s)
    {
        var server = s.Server!;
        const int half = 6;
        var feet = await SpanGorge(s, half);
        Vec3d P(double x, double y, double z) => Spot(feet, x, y, z);
        // Strecke 1 (Stahl) bei z = −6: Antrieb links, Stütze in der Mitte auf einem Pfeiler, Umlenkstation rechts, alles auf Steinsockeln; die Ausleger zeigen nach Süden
        // Strecke 2 (Hanf) bei z = 2 hinab: hohe Stütze links, niedrige rechts
        BlockPos drive = feet.Offset(-11, 2, -8), middle = feet.Offset(0, 3, -8), turn = feet.Offset(11, 2, -8), high = feet.Offset(-10, 6, 0), low = feet.Offset(10, 2, 0);
        var b = new List<(BlockPos, ushort)> { (drive, SpanIds.Drive + 2), (middle, SpanIds.SteelSupport + 2), (turn, SpanIds.Turn + 2), (high, SpanIds.Support + 2), (low, SpanIds.Support + 2) };
        foreach (var (top, down) in new[] { (drive, 2), (turn, 2), (middle, 12), (high, 6), (low, 2) })
            for (int y = 1; y <= down; y++) b.Add((top.Offset(0, -y, 0), top == high || top == low ? BlockIds.Log : MoreRocks.Ashlar(1)));
        // ein Brett am Mast, von dem aus man das Seil anbindet; der Antrieb hat seine Welle im Norden
        b.Add((high.Offset(1, -2, 0), BlockIds.Planks));
        b.Add((high.Offset(2, -2, 0), BlockIds.Planks));
        b.Add((drive.Offset(0, 0, -1), BlockIds.AxleZ));
        var wheel = drive.Offset(0, 0, -2);
        b.Add((wheel, BlockIds.RotorFirst));
        for (int dx = -4; dx <= 4; dx++) // ein Gerinne unter dem Rad, das Wasser läuft noch nicht
        {
            b.Add((wheel.Offset(dx, -2, 0), BlockIds.Stone));
            b.Add((wheel.Offset(dx, -1, -1), BlockIds.Stone));
            b.Add((wheel.Offset(dx, -1, 1), BlockIds.Stone));
        }
        b.Add((wheel.Offset(-4, -1, 0), BlockIds.Stone));
        b.Add((wheel.Offset(4, -1, 0), BlockIds.Stone));
        server.SetBlocks([.. b]);
        await Seconds(0.8);

        // Hanfseil mit der Maus spannen
        await HandTo(s, 0, new ItemStack(ItemIds.Rope, 16));
        LookFrom(s, new Vec3d(high.X + 2.2, high.Y - 1, high.Z + 0.5), high.Center);
        s.Player.Body.Velocity = Vec3d.Zero;
        await Seconds(0.5);
        await SpanClick(s);
        SpanExpect(s.Client.SpanStart == high, "oben angebunden");
        LookFrom(s, P(10, 0, 2.2), low.Center);
        await Seconds(0.3);
        SpanExpect(s.SpanView.GhostShown, "das Tragseil ist im Voraus zu sehen");
        Shot("seil_01_vorschau");
        await SpanClick(s);
        await Until(() => s.Client.World.Spans.Cables.Count == 1, 4, "das Hanfseil hängt");
        int ids = 800;
        CableEnd End(BlockPos p) => CableEnd.Of(p, server.BlockForTest(p))!.Value;
        await PutSpan(s, new Cable(ids++, End(drive), End(middle), 2));
        await PutSpan(s, new Cable(ids++, End(middle), End(turn), 2));
        var hemp = s.Client.World.Spans.Cables.First(c => !c.IsSteel);
        await HandTo(s, 0, ItemStack.Empty);
        await SpanView(s, () => (P(-5, 5.5, 13), P(0, 2, -5)), "seil_02_uebersicht", 64, 0.8);
        await SpanView(s, () => (high.Center + new Vec3d(2.4, 0.6, 3.6), high.Center + new Vec3d(0, 0, 1)), "seil_03_stuetze_holz", 48);
        await SpanView(s, () => (middle.Center + new Vec3d(2.6, 0.9, 3.8), middle.Center + new Vec3d(0, 0, 1)), "seil_04_stuetze_stahl", 48);
        await SpanView(s, () => (drive.Center + new Vec3d(3, 0.9, 3.4), drive.Center + new Vec3d(0, -0.2, 0.8)), "seil_05_antrieb", 50);
        await SpanView(s, () => (turn.Center + new Vec3d(-3, 0.9, 3.4), turn.Center + new Vec3d(0, -0.2, 0.8)), "seil_06_umlenkstation", 50);

        // Laufrolle: selbst hinab, aus den Augen und von außen
        await HandTo(s, 0, new ItemStack(SpanIds.Trolley, 1));
        var start = hemp.Point(0.08);
        s.Player.Body.Position = start with { Y = start.Y - 2.1 };
        LookFrom(s, start with { Y = start.Y - 2.1 }, P(9, 1.5, 2));
        s.Player.Body.Velocity = Vec3d.Zero;
        await Frame();
        GunMouse(MouseButton.Right, true);
        await SpanRun(0.06);
        GunMouse(MouseButton.Right, false);
        await SpanRun(0.5);
        SpanExpect(s.Player.Body.Ride is not null, "an der Laufrolle eingehängt");
        Shot("seil_07_gleiten");
        await SpanView(s, () => (s.Player.WorldPosition + new Vec3d(2.2, 1.9, 3), s.Player.WorldPosition + new Vec3d(0, 1.3, 0)), "seil_08_gleiten_eigen", 52, 0.4);
        bool down2 = await SpanRun(12, null, () => s.Player.Body.Ride is null);
        await Seconds(0.5);
        SpanExpect(down2 && s.Player.WorldPosition.X > feet.X + half, $"drüben angekommen ({s.Player.WorldPosition.X - feet.X:0.0})");
        Shot("seil_09_angekommen");
        using (var bernd = await SpanBernd(s, start with { Y = start.Y - 2.15 }, PlayerYaw(1, 0)))
        {
            server.SetSlotForTest("Bernd", 0, new ItemStack(SpanIds.Trolley, 1));
            bernd.Free = true;
            await SpanRun(0.5, bernd);
            bernd.Client.SelectSlot(0);
            await SpanRun(0.3, bernd);
            bernd.Free = false;
            if (bernd.Client.World.Spans.CableInReach(bernd.Body.Position + new Vec3d(0, 1.9, 0), 2) is var (cable, t)) bernd.Body.HangOn(bernd.Client.World, cable, t);
            LookFrom(s, P(9, 0, 6), P(0, 3, 2));
            await SpanView(s, () => (bernd.Body.Position + new Vec3d(2, 1.8, 2.8), bernd.Body.Position + new Vec3d(0, 1.3, 0)), "seil_10_bernd_gleitet", 52, 1.1, bernd);
            SpanExpect(s.Others.OnTrolley.Any(), "Bernd hängt für andere am Seil");
            await SpanRun(8, bernd, () => bernd.Body.Ride is null);

            // Gondel: anhängen, einsteigen, zu zweit fahren
            await HandTo(s, 0, new ItemStack(SpanIds.Gondola, 1));
            LookFrom(s, drive.Center + new Vec3d(1.4, -2.5, 2.6), drive.Center);
            await Seconds(0.3);
            Shot("seil_11_gondel_hinweis");
            await SpanClick(s);
            await Until(() => s.Client.World.Spans.Cars.Count == 1, 4, "die Gondel hängt");
            var car = s.Client.World.Spans.Cars.First();
            CableLine Line() => s.Client.World.Spans.LineFrom(car.Home)!;
            await HandTo(s, 0, ItemStack.Empty);
            await SpanView(s, () => (car.Floor(Line()) + new Vec3d(2.2, 1.7, 3.1), car.Floor(Line()) + new Vec3d(0, 1.1, 0)), "seil_12_gondel_nah", 50, 0.6, bernd);
            await SpanView(s, () => (car.Floor(Line()) + new Vec3d(0.9, 3.2, 1.7), car.Floor(Line()) + new Vec3d(0, 2.3, 0)), "seil_13_laufwerk", 46, 0.4, bernd);
            LookFrom(s, car.Floor(Line()) with { Y = feet.Y } + new Vec3d(0.3, 0, 2.2), car.Floor(Line()) + new Vec3d(0, 0.9, 0));
            await SpanRun(0.4, bernd);
            SpanExpect(s.Player.AimedSpan is { Sort: SpanSort.Car }, "die Gondel ist im Blick");
            Shot("seil_14_einsteigen");
            await SpanClick(s);
            await Until(() => s.Player.InGondola, 3, "eingestiegen");
            s.Client.SendChat(FormattableString.Invariant($"/tp {car.Floor(Line()).X} {feet.Y} {car.Floor(Line()).Z + 1.6} Bernd"));
            bernd.Free = true;
            await SpanRun(0.6);
            bernd.Body.Position = car.Floor(Line()) with { Y = feet.Y } + new Vec3d(0, 0, 1.6);
            bernd.Client.SpanDo(SpanAct.Board, car.Id);
            await SpanRun(0.8, bernd);
            bernd.Free = false;
            SpanExpect(bernd.Client.CarSeatOf(bernd.Client.PlayerId) is not null, "Bernd sitzt gegenüber");
            await SpanRun(0.5, bernd);
            Shot("seil_15_in_der_gondel");
            // Kraft an die Welle, dann fährt sie flott
            server.SetBlocks((wheel.Offset(-3, -1, 0), BlockIds.Water));
            SpanExpect(await SpanRun(20, bernd, () => server.PowerAt(drive).Supply > 0), "die Welle dreht sich");
            await SpanClick(s);
            double most = 0, jump = 0, was = car.D;
            void Watch()
            {
                (most, jump) = (Math.Max(most, Math.Abs(car.Speed)), Math.Max(jump, Math.Abs(car.D - was)));
                was = car.D;
            }
            await SpanRun(3, bernd, null, Watch);
            Shot("seil_16_fahrt");
            await SpanView(s, () => (car.Floor(Line()) + new Vec3d(2.6, 1.5, 3.4), car.Floor(Line()) + new Vec3d(0, 1.1, 0)), "seil_17_fahrt_aussen", 50, 0.4, bernd, Watch);
            Note($"Gondel: bis {most:0.0} Blöcke/s, größter Schritt von Bild zu Bild {jump:0.00}");
            SpanExpect(jump < 0.7 && most > 2, "sie fährt flott und ohne Sprung");
            // schneller hinüber: den Rest überspringen
            server.SpansForTest(sp => sp.Cars.First().D = sp.LineFrom(car.Home)!.Length - 2.5);
            SpanExpect(await SpanRun(15, bernd, () => car.Docked(Line()) == 1), "sie legt an");
            HoldKey(Key.Shift, true);
            await SpanRun(0.15, bernd);
            HoldKey(Key.Shift, false);
            SpanExpect(await SpanRun(2, bernd, () => !s.Player.InGondola), "ausgestiegen");
            await SpanRun(0.6, bernd);
            Shot("seil_18_ausgestiegen");
            SpanExpect(Math.Abs(s.Player.WorldPosition.Y - feet.Y) < 0.1, "auf festem Boden");
        }
        // Lastkorb statt der Gondel, beladen
        int gondola = s.Client.World.Spans.Cars.First().Id;
        server.SpansForTest(sp => sp.RemoveCar(gondola));
        server.TellSpanForTest(new SpanGoneMsg(SpanSort.Car, gondola));
        var basket = new CableCar(ids++, CarKind.Basket, drive);
        foreach (var (k, item, n) in new[] { (0, ItemIds.IronOreChunk, 40), (1, BlockIds.Log, 12), (2, BlockIds.Stone, 30), (3, ItemIds.Coal, 20), (4, BlockIds.Planks, 64), (7, SpanIds.Chain, 3) }) basket.Cargo[k] = new ItemStack(item, n);
        await PutSpan(s, basket);
        var shown = s.Client.World.Spans.Cars.First();
        Vec3d Hangs() => shown.Floor(s.Client.World.Spans.LineFrom(shown.Home)!);
        await SpanView(s, () => (Hangs() + new Vec3d(1.2, 2.3, 1.7), Hangs() + new Vec3d(0, 0.5, 0)), "seil_19_lastkorb", 48, 0.6);
        LookFrom(s, Hangs() with { Y = feet.Y } + new Vec3d(0.3, 0, 2), Hangs() + new Vec3d(0, 0.5, 0));
        await Seconds(0.5);
        Shot("seil_20_lastkorb_blick");
        ClearSpans(s);
        server.ClearInventoryForTest("Probe");
    }

    // ---------------- Wurfhaken ----------------

    private async Task SpansHook(GameSession s)
    {
        var server = s.Server!;
        const int half = 6, deep = 7;
        var feet = await SpanGorge(s, half, deep);
        Vec3d P(double x, double y, double z) => Spot(feet, x, y, z);
        server.SetBlocks([.. from x in Enumerable.Range(-half + 1, 2 * half - 1) from z in Enumerable.Range(-16, 25) select (feet.Offset(x, -deep, z), BlockIds.Gravel)]);
        await HandTo(s, 0, new ItemStack(SpanIds.Grapple, 1));
        LookFrom(s, P(0, -deep + 1, -4), P(half, 1.3, -4));
        await Seconds(0.8);
        Shot("haken_01_in_der_hand");
        GunMouse(MouseButton.Right, true);
        await SpanRun(0.06);
        GunMouse(MouseButton.Right, false);
        await SpanRun(0.28);
        Shot("haken_02_im_flug");
        SpanExpect(await SpanRun(3, null, () => s.Client.World.Spans.Hooks.Count == 1), "er hält an der Kante");
        if (s.Client.World.Spans.Hooks.FirstOrDefault() is not { } hook) return;
        await Seconds(0.3);
        await SpanView(s, () => (hook.Line().From + new Vec3d(-1.5, 1.2, 1.3), hook.Line().From + new Vec3d(0.2, -0.1, 0)), "haken_03_an_der_kante", 46);
        await SpanView(s, () => (hook.Line().From + new Vec3d(-4.5, -1, 5), hook.Line().From + new Vec3d(0, -3, 0)), "haken_04_seil", 58);
        // hinaufklettern
        var foot = hook.Top.Center with { Y = feet.Y - deep + 1 };
        LookFrom(s, foot, foot + new Vec3d(1, 2.2, 0));
        HoldKey(Key.W, true);
        await SpanRun(1.5);
        Shot("haken_05_klettern");
        bool up = await SpanRun(10, null, () => s.Player.WorldPosition.Y >= feet.Y - 0.01);
        HoldKey(Key.W, false);
        SpanExpect(up, "oben");
        await Seconds(0.3);
        // Bernd hängt am Seil, von außen
        using (var bernd = await SpanBernd(s, foot, PlayerYaw(1, 0)))
        {
            bernd.Input = new MoveInput(1, 0, false, false, false);
            await SpanRun(1.6, bernd);
            await SpanView(s, () => (bernd.Body.Position + new Vec3d(-2.2, 1.6, 2.8), bernd.Body.Position + new Vec3d(0, 1, 0)), "haken_06_bernd_klettert", 52, 0.3, bernd);
            // wirft selbst: Haken in der Luft, das Seil bis zu seiner Hand
            bernd.Input = default;
            server.SetSlotForTest("Bernd", 0, new ItemStack(SpanIds.Grapple, 1));
            s.Client.SendChat(FormattableString.Invariant($"/tp {P(0, 0, 0).X} {feet.Y - deep + 1} {P(0, 0, 0).Z} Bernd"));
            bernd.Free = true;
            await SpanRun(0.7);
            (bernd.Body.Position, bernd.Free) = (P(0, -deep + 1, 0), false);
            bernd.Client.SelectSlot(0);
            await SpanRun(0.8, bernd);
            await SpanView(s, () => (bernd.Body.Position + new Vec3d(-1.6, 1.5, 2.3), bernd.Body.Position + new Vec3d(0.2, 1, 0)), "haken_07_bernd_haelt_ihn", 48, 0.4, bernd);
            bernd.Client.SpanDo(SpanAct.Throw, look: new Vec3d(0.72, 0.69, 0));
            await SpanView(s, () => (bernd.Body.Position + new Vec3d(-2.5, 2.2, 6.5), bernd.Body.Position + new Vec3d(2.6, 3, 0)), "haken_08_bernd_wirft", 62, 0.28, bernd);
            await SpanRun(2, bernd);
        }
        // oben an der Kante einholen
        await HandTo(s, 0, ItemStack.Empty);
        LookFrom(s, new Vec3d(hook.Edge.X + 1.6, feet.Y, hook.Edge.Z + 0.5), hook.Line().From + new Vec3d(0, 0.05, 0));
        await Seconds(0.4);
        SpanExpect(s.Player.AimedSpan is { Sort: SpanSort.Hook }, "der Haken ist im Blick");
        HoldKey(Key.Shift, true);
        await Seconds(0.2);
        Shot("haken_09_einholen");
        HoldKey(Key.Shift, false);
        int hung = s.Client.World.Spans.Hooks.Count;
        await SpanClick(s, sneak: true);
        await Seconds(0.3);
        SpanExpect(s.Client.World.Spans.Hooks.Count == hung - 1, "eingeholt");
        ClearSpans(s);
        server.ClearInventoryForTest("Probe");
    }

    // ---------------- Alle Teile ----------------

    private async Task SpansThings(GameSession s)
    {
        var server = s.Server!;
        ushort[] blocks = [SpanIds.Post, SpanIds.IronPost, SpanIds.Hinge, SpanIds.Pulley, SpanIds.Winch, SpanIds.Support, SpanIds.SteelSupport, SpanIds.Drive, SpanIds.Turn];
        ushort[] things = [SpanIds.Chain, SpanIds.SteelRope, SpanIds.Trolley, SpanIds.Gondola, SpanIds.Basket, SpanIds.Grapple];
        await SymbolPages("teile_symbole", "Spans", [.. blocks.Concat(things).Select(ItemRegistry.Get)]);
        var feet = await SpeciesMeadow(s);
        Vec3d P(double x, double y, double z) => Spot(feet, x, y, z);

        // in der Hand
        LookFrom(s, P(0, 0, 4), P(0, 1.2, -4));
        foreach (ushort id in things.Concat(blocks))
        {
            await HandTo(s, 0, new ItemStack(id, 1));
            await Seconds(0.9);
            Shot($"teile_hand_{id}");
        }
        // am Boden: fallen gelassen, zu zweit
        int k = 0;
        foreach (ushort id in things.Concat(blocks)) server.DropItemForTest(P(-3.5 + k % 8, 0.5, -4 + k++ / 8 * 1.4), new ItemStack(id, 1), 600);
        LookFrom(s, P(0, 0, 6), P(0, 0, -3));
        await Seconds(2);
        await SpanView(s, () => (P(-1.9, 1.3, -1.7), P(-1.9, 0.1, -3.6)), "teile_boden_1", 52);
        await SpanView(s, () => (P(1.9, 1.3, -1.7), P(1.9, 0.1, -3.6)), "teile_boden_2", 52);
        // hingestellt
        server.SetBlocks([.. things.Select((id, i) => (feet.Offset(0, 0, 30), BlockIds.Air)).Take(1), .. blocks.Select((id, i) => (feet.Offset(-12 + i * 3, 0, -12), (ushort)(SpanIds.FacingBase(id) != 0 ? id + 2 : id)))]);
        await Seconds(1);
        for (int i = 0; i < blocks.Length; i++)
        {
            var c = feet.Offset(-12 + i * 3, 0, -12).Center;
            await SpanView(s, () => (c + new Vec3d(1.3, 0.9, 2.2), c + new Vec3d(0, 0, i >= 5 ? 0.6 : 0)), $"teile_block_{blocks[i]}", i >= 5 ? 58 : 42, 0.3);
        }

        // Fach, Leiste und Lexikon bei kleinem Fenster und großer Schrift
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < things.Length + blocks.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(things.Concat(blocks).ElementAt(i), 1));
        var window = s.GetWindow();
        var was = window.Size;
        double ui = GameSettings.Options[GameOptions.UiScale];
        foreach (var (size, scale, tag) in new[] { (was, ui, "normal"), (new Vector2I(1280, 720), 1.25, "1280") })
        {
            window.Size = size;
            GameSettings.Set(GameOptions.UiScale, scale);
            await Seconds(0.8);
            s.SetInventoryOpen(true);
            await Seconds(0.6);
            Shot($"teile_fach_{tag}");
            s.SetInventoryOpen(false);
            foreach (string page in (string[])["haengebruecke", "zugbruecke", "seilbahn", "wurfhaken"])
            {
                s.OpenLexicon("guide:" + page);
                await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:" + page, 3, "Lexikon: " + page);
                await Seconds(0.7);
                if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
                Shot($"teile_lexikon_{page}_{tag}");
            }
            s.CloseLexicon();
            await Seconds(0.3);
        }
        window.Size = was;
        GameSettings.Set(GameOptions.UiScale, ui);
        await Seconds(0.5);
        server.ClearInventoryForTest("Probe");
    }
}
