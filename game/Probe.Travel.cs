using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;
using Selfcraft.Game.Player;

namespace Selfcraft.Game;

/// <summary>Paket Travel: Heißluftballon, Schlittschuhe und Ski, und alle Teile im Fach, in der Hand und am Boden. Läufe ab 12400.</summary>
public partial class Probe
{
    /// <summary>Mitspieler mit eigenem Körper, der jedes Bild mitläuft, auch im Korb und auf Ski.</summary>
    private sealed class TravelMate(GameClient client) : IDisposable
    {
        public readonly GameClient Client = client;
        public readonly PlayerBody Body = new();
        public MoveInput Input;
        public bool Free = true;

        public void Step(double dt)
        {
            dt = Math.Min(0.1, dt);
            Client.Poll(_ => { });
            Client.GlideBalloons(dt);
            ushort feet = Client.Armor[TravelIds.FeetSlot].Id;
            (Body.Gear, Body.Poles) = (TravelIds.IsGear(feet) ? feet : (ushort)0, Client.Inventory.SelectedStack.Id == TravelIds.Poles);
            if (Client.BalloonSeatOf(Client.PlayerId) is var (b, seat)) (Body.Position, Body.Velocity) = (b.SeatAt(seat), Vec3d.Zero);
            else if (!Free && Client.World.HasChunk(Body.Position.ToBlockPos().Chunk))
                for (double left = dt; left > 1e-9; left -= 1.0 / 60) Body.Step(Client.World, Input, Math.Min(left, 1.0 / 60));
            if (Body.TakeSpill() is > 0 and var hard) Client.SendContent(new SpillMsg(Client.PlayerId, (float)hard));
            Client.SendMove(Body.Position, (float)Body.Yaw, 0);
        }

        public void Dispose() => Client.Dispose();
    }

    private async Task<TravelMate> TravelBernd(GameSession s, Vec3d at, double yaw)
    {
        var mate = new TravelMate(GameClient.Connect("127.0.0.1", s.Server!.Port, "Bernd", TimeSpan.FromSeconds(10)));
        (mate.Body.Position, mate.Body.Yaw) = (at, yaw);
        for (double t = 0; t < 1.2; t += GetProcessDeltaTime()) { await Frame(); mate.Client.Poll(_ => { }); }
        s.Client.SendChat(FormattableString.Invariant($"/tp {at.X} {at.Y} {at.Z} Bernd"));
        for (double t = 0; t < 1; t += GetProcessDeltaTime()) { await Frame(); mate.Client.Poll(_ => { }); }
        mate.Free = false;
        return mate;
    }

    private async Task<bool> TravelRun(double seconds, TravelMate? mate = null, Func<bool>? until = null, Action? each = null)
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

    private Task TravelView(GameSession s, Func<(Vec3d From, Vec3d To)> aim, string name, float fov = 50, double settle = 0.5, TravelMate? mate = null) =>
        SpanView(s, aim, name, fov, settle, null, () => mate?.Step(GetProcessDeltaTime()));

    /// <summary>Großer ebener Platz um die Füße.</summary>
    private async Task<BlockPos> TravelField(GameSession s, int wide, int high, Func<int, int, ushort> ground)
    {
        var feet = await SpeciesMeadow(s);
        for (int x = -wide; x <= wide; x += 16) // in Streifen, sonst wird die Nachricht zu groß
        {
            var b = new List<(BlockPos, ushort)>();
            for (int i = x; i < Math.Min(x + 16, wide + 1); i++)
            for (int z = -wide; z <= wide; z++)
            {
                for (int y = 0; y <= high; y++) if (s.Client.World.GetBlock(feet.Offset(i, y, z)) != BlockIds.Air) b.Add((feet.Offset(i, y, z), BlockIds.Air));
                b.Add((feet.Offset(i, -1, z), ground(i, z)));
                b.Add((feet.Offset(i, -2, z), Soil.Dirt(2)));
            }
            s.Server!.SetBlocks([.. b]);
            await Seconds(0.25);
        }
        await Seconds(1.5);
        return feet;
    }

    // ---------------- Heißluftballon ----------------

    private async Task TravelBalloon(GameSession s)
    {
        var server = s.Server!;
        var feet = await TravelField(s, 22, 26, (_, _) => Soil.Grass(2));
        Vec3d P(double x, double y, double z) => Spot(feet, x, y, z);
        Balloon One() => s.Client.Balloons.First();

        // aufbauen mit der Maus
        await HandTo(s, 0, new ItemStack(TravelIds.Basket, 1));
        LookFrom(s, P(0, 0, 0), P(0, 0, -3));
        await Seconds(0.4);
        Shot("ballon_01_korb_setzen");
        await SpanClick(s);
        await Until(() => s.Client.Balloons.Count == 1, 4, "der Korb steht");
        int id = One().Id;
        LookFrom(s, One().Position + new Vec3d(0, 0, 2.3), One().Position + new Vec3d(0, 0.7, 0));
        await TravelView(s, () => (One().Position + new Vec3d(1.5, 1.7, 2.1), One().Position + new Vec3d(0, 0.5, 0)), "ballon_02_korb_nah", 46);
        foreach (ushort part in (ushort[])[TravelIds.Burner, TravelIds.SilkEnvelope, TravelIds.Sandbag, TravelIds.Sandbag, TravelIds.Sandbag, TravelIds.Anchor, ItemIds.Coal, ItemIds.Coal, ItemIds.Coal, ItemIds.Coal])
        {
            await HandTo(s, 0, new ItemStack(part, 1));
            await Seconds(0.15);
            if (part == TravelIds.Burner) { SpanExpect(s.Player.AimedBalloon is not null, "der Korb ist im Blick"); Shot("ballon_03_anbringen"); }
            await SpanClick(s);
            await Until(() => s.Client.Inventory[0].IsEmpty, 3, ItemRegistry.Get(part).Name + " angebracht");
        }
        server.BalloonsForTest(all => (all[id].Base, all[id].Trim, all[id].Pattern, all[id].Fuel) = ((byte)(1 + (int)Dye.Red), 0, EnvelopePattern.Gores, 240));
        await TravelView(s, () => (One().Position + new Vec3d(-1.9, 3.4, 2.6), One().Position + new Vec3d(0, 2.1, 0)), "ballon_04_brenner_nah", 46);
        await TravelView(s, () => (One().Position + new Vec3d(-9, 5, -3), One().Position + new Vec3d(0, 0.6, 5)), "ballon_05_schlaff", 60);

        // füllen: die Hülle richtet sich auf
        await HandTo(s, 0, ItemStack.Empty);
        LookFrom(s, One().Position + new Vec3d(0, 0, 2.1), One().Position + new Vec3d(0, 0.9, 0));
        await Seconds(0.3);
        await SpanClick(s);
        await Until(() => s.Player.InBalloon, 3, "eingestiegen");
        s.Player.Body.Yaw = One().Yaw + Math.PI; // zur Hülle hin
        HoldKey(Key.Space, true);
        foreach (var (fill, name) in new[] { (0.25, "ballon_06_fuellen_25"), (0.5, "ballon_07_fuellen_50"), (0.72, "ballon_08_fuellen_72"), (0.88, "ballon_09_fuellen_88") })
        {
            await Until(() => One().Fill >= fill, 16, $"zu {fill:0.00} gefüllt");
            await TravelView(s, () => (One().Position + new Vec3d(-13, 6.5, -5), One().Position + new Vec3d(0, 3.4, 3.5)), name, 60, 0.1);
        }
        Shot("ballon_10_ich_beim_fuellen");
        await Until(() => One().Fill >= 1, 10, "voll");
        await TravelView(s, () => (One().Position + new Vec3d(-15, 4, -9), One().Position + new Vec3d(0, 6.4, 0)), "ballon_11_steht", 60, 0.2);
        using var bernd = await TravelBernd(s, One().Position + new Vec3d(1.6, 0, 0), SpanSiteYaw(-1, 0));
        bernd.Client.BalloonDo(BalloonAct.Board, id);
        await TravelRun(1.5, bernd);
        SpanExpect(s.Client.BalloonSeatOf(bernd.Client.PlayerId) is not null, "Bernd fährt mit");
        bernd.Body.Yaw = One().Yaw + 2.4;
        await Lift(5);
        HoldKey(Key.Space, false);
        server.BalloonsForTest(all => all[id].Heat = all[id].FloatHeat - 1);
        await TravelRun(0.4, bernd);
        HoldKey(Key.F, true); await TravelRun(0.1, bernd); HoldKey(Key.F, false);
        SpanExpect(await TravelRun(2, bernd, () => One().Moored is not null), $"Anker liegt, Höhe {One().Position.Y - feet.Y:0.0}");
        await TravelView(s, () => (One().Position + new Vec3d(-8, -1, 8), One().Position + new Vec3d(2, -2, 0)), "ballon_19_anker", 65, 3, bernd);
        await TravelRun(4, bernd);
        HoldKey(Key.F, true); await TravelRun(0.1, bernd); HoldKey(Key.F, false);
        SpanExpect(await TravelRun(2, bernd, () => One().Moored is null), "Anker eingeholt");
        HoldKey(Key.Space, true);
        await TravelRun(1.5, bernd);
        await TravelView(s, () => (One().Position + new Vec3d(2.6, 2.1, 3.1), One().Position + new Vec3d(0, 1.5, 0)), "ballon_12_zwei_im_korb", 50, 0.5, bernd);
        s.Player.CycleView();
        await TravelRun(0.5, bernd);
        Shot("ballon_13_von_aussen");
        await TravelView(s, () => (One().Position + new Vec3d(2.4, 2.3, 2.9), One().Position + new Vec3d(0, 1.5, 0)), "ballon_14_beide_figuren", 50, 0.5, bernd);
        s.Player.CycleView(); s.Player.CycleView();
        await TravelRun(0.3, bernd);
        s.Player.Body.Pitch = -0.1;
        await TravelRun(0.2, bernd);
        Shot("ballon_15_ich_beim_heizen");
        await TravelView(s, () => (One().Position + new Vec3d(1.5, 1.6, 1.3), One().Position + new Vec3d(0.1, 5.5, 0)), "ballon_16_blick_hinauf", 75, 0.3, bernd);
        HoldKey(Key.Space, false);
        await TravelRun(0.4, bernd);
        s.Player.Body.Pitch = -0.35;
        await TravelRun(0.6, bernd);
        Shot("ballon_17_schweben_anzeige");
        await TravelView(s, () => (One().Position + new Vec3d(-22, 2, 20), One().Position + new Vec3d(0, 6, 0)), "ballon_18_fahrt_fern", 55, 0.4, bernd);

        // Ballast, Muster
        int bags = One().Bags;
        HoldKey(Key.R, true); await TravelRun(0.1, bernd); HoldKey(Key.R, false);
        SpanExpect(await TravelRun(2, bernd, () => One().Bags == bags - 1), "ein Sandsack ist ab");
        byte[] hues = [(byte)(1 + (int)Dye.Blue), 0, (byte)(1 + (int)Dye.Green), (byte)(1 + (int)Dye.Yellow), (byte)(1 + (int)Dye.Purple), 0, (byte)(1 + (int)Dye.Orange), (byte)(1 + (int)Dye.White)];
        for (int i = 0; i < Balloon.Patterns; i++)
        {
            server.BalloonsForTest(all => (all[id].Pattern, all[id].Base, all[id].Trim) = ((EnvelopePattern)i, hues[i], hues[(i + 3) % 8]));
            await TravelRun(0.7, bernd);
            await TravelView(s, () => (One().Position + new Vec3d(-13, 7, 11), One().Position + new Vec3d(0, 7.5, 0)), $"ballon_20_muster_{(EnvelopePattern)i}", 55, 0.1, bernd);
        }
        // nachts heizen
        s.Client.SendChat("/zeit 23");
        HoldKey(Key.Space, true);
        await TravelRun(1.5, bernd);
        await TravelView(s, () => (One().Position + new Vec3d(-15, 5, 12), One().Position + new Vec3d(0, 6, 0)), "ballon_21_nachts", 60, 0.5, bernd);
        HoldKey(Key.Space, false);
        s.Client.SendChat("/zeit 12");

        // aussteigen geht in der Luft nicht, mit dem Ventil landen
        HoldKey(Key.Shift, true); await TravelRun(0.15, bernd); HoldKey(Key.Shift, false);
        await TravelRun(0.5, bernd);
        SpanExpect(s.Player.InBalloon, "in der Luft bleibt man im Korb");
        server.BalloonsForTest(all => all[id].Moored = null);
        HoldKey(Key.S, true);
        bool down = await TravelRun(70, bernd, () => One().Grounded || server.BalloonsForTest(all => all[id].Grounded));
        HoldKey(Key.S, false);
        SpanExpect(down, $"gelandet bei {One().Position}");
        await TravelView(s, () => (One().Position + new Vec3d(-9, 9, -13), One().Position + new Vec3d(0, 4, 0)), "ballon_22_gelandet", 60, 0.4, bernd);
        HoldKey(Key.Shift, true); await TravelRun(0.15, bernd); HoldKey(Key.Shift, false);
        SpanExpect(await TravelRun(3, bernd, () => !s.Player.InBalloon), "ausgestiegen");
        async Task Lift(double up)
        {
            double from = One().Position.Y;
            SpanExpect(await TravelRun(30, bernd, () => One().Position.Y > from + up), "er steigt");
        }
    }

    private static double SpanSiteYaw(double x, double z) => Math.Atan2(-x, -z);

    // ---------------- Ski und Schlittschuhe ----------------

    private async Task TravelSkis(GameSession s)
    {
        var server = s.Server!;
        // Hang nach Osten: Schnee auf ganzen Stufen, unten ein zugefrorener Teich
        var feet = await SpeciesMeadow(s);
        int Top(int x) => x < -18 ? 12 : x < 18 ? 12 - (x + 18) / 3 : 0;
        for (int x0 = -30; x0 <= 62; x0 += 8)
        {
            var b = new List<(BlockPos, ushort)>();
            for (int x = x0; x < x0 + 8; x++)
            for (int z = -14; z <= 14; z++)
            {
                int high = Top(x);
                bool pond = x is >= 30 and <= 58 && Math.Abs(z) <= 11;
                for (int y = -3; y <= 24; y++)
                    b.Add((feet.Offset(x, y, z), y < high - 2 ? BlockIds.Dirt : y < high ? pond ? BlockIds.Ice : SnowLayers.SnowBlock : y == high && !pond ? SnowLayers.Block(x < 18 ? 3 : 2) : BlockIds.Air));
            }
            server.SetBlocks([.. b]);
            await Seconds(0.3);
        }
        server.SetBlocks((feet.Offset(40, 0, 6), BlockIds.Granite), (feet.Offset(40, 1, 6), BlockIds.Granite), (feet.Offset(40, 0, 7), BlockIds.Granite));
        await Seconds(2);
        Vec3d P(double x, double y, double z) => Spot(feet, x, y, z);
        var body = s.Player.Body;
        Vec3d Me() => body.Position;
        double East = SpanSiteYaw(1, 0);
        async Task Far(double x, double z, double yaw) // der Server glaubt höchstens vierzig Blöcke auf einmal
        {
            Place((body.Position.X - feet.X + x) / 2, z, yaw);
            await Seconds(0.3);
            Place(x, z, yaw);
        }
        void Place(double x, double z, double yaw) { body.Position = P(x, Top((int)x) + 0.3, z); body.Velocity = Vec3d.Zero; body.Yaw = yaw; body.Pitch = -0.2; }

        server.SetArmorForTest("Probe", TravelIds.FeetSlot, TravelIds.SteelSkis);
        await HandTo(s, 0, new ItemStack(TravelIds.Poles, 1));
        Place(-26, 0, East);
        await Seconds(0.8);
        body.Pitch = -0.9;
        await Seconds(0.2);
        Shot("ski_01_ich_stehe");
        body.Pitch = -0.2;
        s.Player.CycleView();
        HoldKey(Key.W, true);
        await TravelRun(1.3);
        await TravelView(s, () => (Me() + new Vec3d(1.6, 1.5, 2.6), Me() + new Vec3d(0, 0.9, 0)), "ski_02_schieben", 46, 0.25);
        await TravelView(s, () => (Me() + new Vec3d(1.6, 1.5, 2.6), Me() + new Vec3d(0, 0.9, 0)), "ski_03_schieben_2", 46, 0.4);
        await TravelRun(6, null, () => Me().X > feet.X - 4);
        HoldKey(Key.W, false);
        double top = (body.Velocity with { Y = 0 }).Length;
        await TravelView(s, () => (Me() + new Vec3d(2.4, 1.3, 2.4), Me() + new Vec3d(0, 0.8, 0)), "ski_04_abfahrt", 46, 0.15);
        Shot("ski_05_abfahrt_von_hinten");
        body.Yaw = East + 0.9;
        await TravelRun(0.22);
        await TravelView(s, () => (Me() + new Vec3d(3.4, 1.2, 0.4), Me() + new Vec3d(0, 0.8, 0)), "ski_06_bogen", 46, 0.05);
        body.Yaw = East - 0.1;
        await TravelRun(0.5);
        HoldKey(Key.S, true);
        await TravelRun(0.3);
        await TravelView(s, () => (Me() + new Vec3d(3, 1.5, 1.2), Me() + new Vec3d(0, 0.7, 0)), "ski_07_bremsen", 46, 0.05);
        await TravelRun(2);
        HoldKey(Key.S, false);
        Note($"Ski: {top:0.0} Blöcke je Sekunde am Hang, Spuren {s.Tracks.Count}");
        SpanExpect(top > 6 && s.Tracks.Count > 2, "Fahrt und Spuren");
        await TravelView(s, () => (P(24, 7, 9), P(-6, 5, 0)), "ski_08_spuren_am_hang", 55, 0.4);
        await TravelView(s, () => (P(-16, 14.6, 2.2), P(-20.5, 12, 0)), "ski_09_spur_nah", 46, 0.3);

        // Ich-Sicht bergab
        s.Player.CycleView(); s.Player.CycleView();
        await Far(-20, 3, East);
        HoldKey(Key.W, true);
        await TravelRun(1.8);
        HoldKey(Key.W, false);
        HoldKey(Key.Ctrl, true);
        await TravelRun(1.1);
        Shot("ski_10_ich_bergab");
        HoldKey(Key.Ctrl, false);

        // Felle: mit der Taste aufziehen, hinauf
        server.SetSlotForTest("Probe", 5, new ItemStack(TravelIds.Skins, 1));
        await Far(16, -4, SpanSiteYaw(-1, 0));
        await Seconds(0.6);
        HoldKey(Key.F, true); await Seconds(0.1); HoldKey(Key.F, false);
        await Until(() => s.Client.Armor[TravelIds.FeetSlot].Id == TravelIds.SteelSkisSkins, 3, "Felle aufgezogen");
        s.Player.CycleView();
        double low = Me().Y;
        HoldKey(Key.W, true);
        await TravelRun(3);
        await TravelView(s, () => (Me() + new Vec3d(0.9, 1.9, 2.8), Me() + new Vec3d(0, 0.7, 0)), "ski_11_mit_fellen_bergauf", 46, 0.2);
        await TravelRun(4);
        HoldKey(Key.W, false);
        SpanExpect(Me().Y > low + 5, $"mit Fellen {Me().Y - low:0} Blöcke hinauf");

        // Schlittschuhe
        server.SetArmorForTest("Probe", TravelIds.FeetSlot, TravelIds.IronSkates);
        await HandTo(s, 0, ItemStack.Empty);
        await Far(32, 2, East);
        await Seconds(0.8);
        HoldKey(Key.W, true);
        await TravelRun(1.3);
        await TravelView(s, () => (Me() + new Vec3d(1.7, 1.3, 2.5), Me() + new Vec3d(0, 0.9, 0)), "eis_01_laufen", 46, 0.2);
        await TravelView(s, () => (Me() + new Vec3d(1.7, 1.3, 2.5), Me() + new Vec3d(0, 0.9, 0)), "eis_02_laufen_2", 46, 0.45);
        for (double t = 0; t < 2.2; t += GetProcessDeltaTime()) { body.Yaw += 1.7 * GetProcessDeltaTime(); await Frame(); }
        await TravelView(s, () => (Me() + new Vec3d(-2, 1.3, 2.2), Me() + new Vec3d(0, 0.8, 0)), "eis_03_bogen", 46, 0.05);
        HoldKey(Key.W, false);
        await TravelView(s, () => (P(44, 9, 12), P(44, 0, 0)), "eis_04_spuren", 55, 0.6);
        // Sturz am Stein
        Place(31.5, 6.4, East);
        await Seconds(0.3);
        HoldKey(Key.W, true);
        bool fell = await TravelRun(5, null, () => body.Tumble > 0);
        HoldKey(Key.W, false);
        SpanExpect(fell, "gestürzt");
        await TravelView(s, () => (Me() + new Vec3d(-1.8, 1.3, -2.2), Me() + new Vec3d(0, 0.5, 0)), "eis_05_sturz", 46, 0.5);
        await TravelRun(1.5);
        SpanExpect(body.Tumble <= 0 && !s.Client.IsDead, "und wieder auf den Beinen");
        s.Player.CycleView(); s.Player.CycleView();
        Place(33, -3, East);
        HoldKey(Key.W, true);
        await TravelRun(1.6);
        body.Pitch = -0.75;
        await TravelRun(0.1);
        Shot("eis_06_ich_laufe");
        HoldKey(Key.W, false);

        // Bernd fährt, gesehen von außen
        using var bernd = await TravelBernd(s, P(-24, 12.4, 3), East);
        server.SetArmorForTest("Bernd", TravelIds.FeetSlot, TravelIds.WoodSkis);
        server.SetSlotForTest("Bernd", bernd.Client.Inventory.Selected, new ItemStack(TravelIds.Poles, 1));
        await Far(-6, 9, SpanSiteYaw(0, -1));
        await TravelRun(1.2, bernd);
        bernd.Input = new MoveInput(1, 0, false, false, false);
        await TravelRun(1.5, bernd);
        Vec3d Him() => bernd.Body.Position;
        await TravelView(s, () => (Him() + new Vec3d(1.8, 1.4, 2.6), Him() + new Vec3d(0, 0.9, 0)), "ski_12_bernd_schiebt", 46, 0.3, bernd);
        await TravelRun(8, bernd, () => Him().X > feet.X - 2);
        bernd.Input = default;
        await TravelView(s, () => (Him() + new Vec3d(2.4, 1.3, 2.4), Him() + new Vec3d(0, 0.8, 0)), "ski_13_bernd_faehrt", 46, 0.3, bernd);
        server.SetArmorForTest("Probe", TravelIds.FeetSlot, 0);
    }

    // ---------------- Alle Teile ----------------

    private async Task TravelThings(GameSession s)
    {
        var server = s.Server!;
        ushort[] things = [.. ItemRegistry.All.Where(d => TravelIds.IsItem(d.Id)).Select(d => d.Id)];
        await SymbolPages("reise_symbole", "Travel", [.. things.Select(ItemRegistry.Get)]);
        var feet = await SpeciesMeadow(s);
        Vec3d P(double x, double y, double z) => Spot(feet, x, y, z);
        LookFrom(s, P(0, 0, 4), P(0, 1.2, -4));
        foreach (ushort id in things)
        {
            await HandTo(s, 0, new ItemStack(id, 1));
            await Seconds(0.9);
            Shot($"reise_hand_{id}");
        }
        int k = 0;
        foreach (ushort id in things) server.DropItemForTest(P(-3.5 + k % 7, 0.5, -4 + k++ / 7 * 1.6), new ItemStack(id, 1), 600);
        LookFrom(s, P(0, 0, 6), P(0, 0, -3));
        await Seconds(2);
        await TravelView(s, () => (P(-1.9, 1.3, -1.3), P(-1.9, 0.1, -3.4)), "reise_boden_1", 52);
        await TravelView(s, () => (P(1.6, 1.3, -1.3), P(1.6, 0.1, -3.4)), "reise_boden_2", 52);
        // angezogen, von vorn und der Seite
        foreach (ushort id in (ushort[])[TravelIds.BoneSkates, TravelIds.IronSkates, TravelIds.WoodSkis, TravelIds.SteelSkisSkins])
        {
            server.SetArmorForTest("Probe", TravelIds.FeetSlot, id);
            s.Player.CycleView();
            await Seconds(0.6);
            await TravelView(s, () => (s.Player.WorldPosition + new Vec3d(1.3, 0.8, -1.5), s.Player.WorldPosition + new Vec3d(0, 0.2, 0)), $"reise_fuss_{id}", 46, 0.3);
            s.Player.CycleView(); s.Player.CycleView();
        }
        server.SetArmorForTest("Probe", TravelIds.FeetSlot, 0);

        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < things.Length; i++) server.SetSlotForTest("Probe", i, new ItemStack(things[i], 1));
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
            Shot($"reise_fach_{tag}");
            s.SetInventoryOpen(false);
            foreach (string page in (string[])["ballon", "schlittschuhe", "ski"])
            {
                s.OpenLexicon("guide:" + page);
                await Until(() => s.LexiconScreen.IsOpen && s.LexiconScreen.PageId == "guide:" + page, 3, "Lexikon: " + page);
                await Seconds(0.7);
                if (s.LexiconScreen.Overflow() is { } over) Fail("Lexikon: " + over);
                Shot($"reise_lexikon_{page}_{tag}");
            }
            s.CloseLexicon();
            await Seconds(0.3);
        }
        window.Size = was;
        GameSettings.Set(GameOptions.UiScale, ui);
    }

    // ---------------- Weitsicht und Nachladen ----------------

    /// <summary>Mit Rückenwind über Land: Wie weit man sieht, wie ruhig die Bilder kommen und ob das Land rechtzeitig da ist.</summary>
    private async Task TravelFar(GameSession s)
    {
        var server = s.Server!;
        var start = s.Player.WorldPosition;
        s.Client.SendChat("/wetter klar");
        s.Client.SendChat("/zeit 11");
        var before = new[] { GameOptions.ViewDistance, GameOptions.FarLand }.Select(o => (o, GameSettings.Options[o])).ToArray();
        GameSettings.Set(GameOptions.ViewDistance, 12);
        GameSettings.Set(GameOptions.FarLand, 1024);
        await HandTo(s, 0, new ItemStack(TravelIds.Basket, 1));
        var at = start.ToBlockPos().Offset(0, 0, -3);
        server.SetBlocks([.. from x in Enumerable.Range(-2, 5) from z in Enumerable.Range(-2, 5) from y in Enumerable.Range(-1, 22) select (at.Offset(x, y, z), y < 0 ? BlockIds.Stone : BlockIds.Air)]);
        await Seconds(1);
        var others = s.Client.Balloons.Select(o => o.Id).ToHashSet(); // von einem früheren Ablauf kann noch einer dastehen
        s.Client.BalloonDo(BalloonAct.Place, at: at.Center - new Vec3d(0, 0.5, 0));
        await Until(() => s.Client.Balloons.Any(o => !others.Contains(o.Id)), 4, "der Korb steht");
        var b = s.Client.Balloons.First(o => !others.Contains(o.Id));
        server.BalloonsForTest(all =>
        {
            var o = all[b.Id];
            (o.Burner, o.Cloth, o.Base, o.Pattern, o.Fuel, o.Fill, o.Heat) = (true, (byte)2, (byte)(1 + (int)Dye.Blue), EnvelopePattern.Spiral, 240, 1, 90);
            return 0;
        });
        s.Client.BalloonDo(BalloonAct.Board, b.Id);
        await Until(() => s.Player.InBalloon, 3, "eingestiegen");
        await HandTo(s, 0, ItemStack.Empty);
        HoldKey(Key.Space, true);
        bool high = await TravelRun(60, null, () => b.Position.Y > start.Y + 62);
        HoldKey(Key.Space, false);
        SpanExpect(high, $"oben auf {b.Position.Y:0}");
        s.Player.Body.Yaw = HighWind.At(s.Client.Wind, b.Position.Y).Yaw;
        s.Player.Body.Pitch = -0.22;
        await Seconds(2);
        Shot("weit_01_voraus");
        var from = b.Position;
        double worst = 0, sum = 0, jump = 0, previous = 0;
        int frames = 0, missing = 0, slow = 0;
        var last = s.Player.WorldPosition;
        ulong tick = Time.GetTicksUsec();
        await TravelRun(45, null, null, () =>
        {
            ulong now = Time.GetTicksUsec();
            double ms = (now - tick) / 1000.0;
            tick = now;
            bool counts = frames++ > 2; // davor steckt noch das Foto in der Zeit
            if (counts) { worst = Math.Max(worst, ms); sum += ms; if (ms > 50) slow++; }
            var here = s.Player.WorldPosition;
            if (counts) jump = Math.Max(jump, (here - last).Length - 16 * Math.Max(ms, previous) / 1000); // die Dauer eines langen Bildes steckt erst im Schritt des nächsten
            previous = ms;
            last = here;
            var ahead = here + s.Player.Body.LookDirection with { Y = 0 } * 40;
            if (!s.Client.World.HasChunk(ahead.ToBlockPos().Chunk)) missing++;
        });
        double way = ((b.Position - from) with { Y = 0 }).Length;
        Note($"Fahrt: {way:0} Blöcke in 45 s, Bilder im Mittel {sum / Math.Max(1, frames - 3):0.0} ms, längstes {worst:0} ms, über 50 ms {slow} von {frames}, Land 40 voraus fehlte in {missing} Bildern, größter Ruck {jump:0.00}");
        SpanExpect(way > 60 && jump < 0.6, "ruhige Fahrt");
        Shot("weit_02_nach_der_fahrt");
        s.Player.Body.Pitch = -1.1;
        await Seconds(0.5);
        Shot("weit_03_hinunter");
        // kleines Fenster, große Schrift, mit Tastenhilfe
        var window = s.GetWindow();
        var (was, ui, hints) = (window.Size, GameSettings.Options[GameOptions.UiScale], GameSettings.HintsShown);
        window.Size = new Vector2I(1280, 720);
        GameSettings.Set(GameOptions.UiScale, 1.25);
        GameSettings.HintsShown = true;
        s.Player.Body.Pitch = -0.2;
        await Seconds(1);
        Shot("weit_05_anzeige_1280");
        window.Size = was;
        GameSettings.Set(GameOptions.UiScale, ui);
        GameSettings.HintsShown = hints;
        await Seconds(0.5);
        await TravelView(s, () => (b.Position + new Vec3d(-20, 8, 26), b.Position + new Vec3d(0, 4, 0)), "weit_04_ballon_ueber_land", 60, 1);
        foreach (var (o, v) in before) GameSettings.Set(o, v);
    }
}
