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
using Selfcraft.Core.World;
using Selfcraft.Game.World;

namespace Selfcraft.Game;

/// <summary>
/// Angeln im Bild: ein ganzer Fang mit der Maus aus eigener Sicht, derselbe bei einem Mitspieler von außen, ein Riss, dazu die Reuse leer, mit Köder
/// und voll. ANGEL_TEIL nennt beim Bauen einzelne Teile (selbst, andere, riss, gross, reuse, dinge, boot); leer: alles.
/// </summary>
public partial class Probe
{
    private const int PondNorth = -16, PondSouth = -2, PondWide = 9;

    /// <summary>Gräbt den Teich im Norden und stellt den Spieler ans Ufer.</summary>
    private async Task<BlockPos> AnglingPond(GameSession s)
    {
        var server = s.Server!;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSatietyForTest("Probe", 1400);
        s.Client.SendChat("/heilen");
        s.Client.SendChat("/wetter klar");
        var feet = s.Player.WorldPosition.ToBlockPos();
        server.RemoveCreaturesNearForTest(s.Player.WorldPosition, 60);

        // Teich im Norden: Ufer aus Gras und Sand, flache Buchten, in der Mitte vier tief, Schilf am Rand
        var b = new Dictionary<BlockPos, ushort>();
        for (int x = -16; x <= 16; x++)
        for (int z = -22; z <= 10; z++)
        {
            for (int y = 0; y <= 9; y++) b[feet.Offset(x, y, z)] = BlockIds.Air;
            double off = Math.Max(Math.Abs(x) - PondWide, Math.Max(PondNorth - z, z - PondSouth)); // unter 0: im Teich
            int deep = off > 0 ? 0 : off > -1 ? 1 : off > -2 ? 2 : off > -4 ? 3 : 4;
            for (int y = -7; y <= -2; y++) b[feet.Offset(x, y, z)] = y < -5 ? BlockIds.Granite : Soil.Dirt(2);
            b[feet.Offset(x, -1, z)] = Soil.Grass(2);
            for (int y = 1; y <= deep; y++) b[feet.Offset(x, -y, z)] = BlockIds.Water;
            if (deep > 0) b[feet.Offset(x, -deep - 1, z)] = BlockIds.Sand;
            else if (off <= 1) b[feet.Offset(x, -1, z)] = (x * 7 + z * 3) % 5 == 0 ? BlockIds.Sand : Soil.Grass(2);
        }
        foreach (var (x, z) in ((int, int)[])[(-8, -4), (-9, -6), (-8, -9), (9, -8), (8, -13), (9, -12), (-5, -16), (-3, -16), (4, -16), (7, -3)]) b[feet.Offset(x, -1, z)] = BlockIds.Reed;
        server.SetBlocks([.. b.Where(x => BlockRegistry.Exists(x.Value)).Select(x => (x.Key, x.Value))]);
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, -4, -9)) == BlockIds.Water, 10, "der Teich steht");
        s.Client.SendChat("/zeit 9");
        LookFrom(s, Spot(feet, 0, 0, 0), Spot(feet, 0, -0.9, -9));
        await Seconds(1.5);
        return feet;
    }

    private async Task AnglingLook(GameSession s)
    {
        var server = s.Server!;
        var feet = await AnglingPond(s);
        string only = OS.GetEnvironment("ANGEL_TEIL");
        bool Part(string name) => only.Length == 0 || only.Contains(name);
        if (Part("selbst")) await AnglingOwn(s, feet);
        if (Part("riss")) await AnglingSnap(s, feet);
        if (Part("gross")) await AnglingBig(s, feet);
        if (Part("andere")) await AnglingOthers(s, feet);
        if (Part("reuse")) await AnglingTrap(s, feet);
        if (Part("dinge")) await AnglingThings(s, feet);
        if (Part("boot")) await AnglingAboard(s, feet); // Probe.AnglingBoat.cs
        server.ClearInventoryForTest("Probe");
        s.Client.SendChat("/zeit 12");
    }

    /// <summary>Phase der Schnur auf dem Server, None ohne Schnur.</summary>
    private static (FishingPhase Phase, float Tension, Vec3d Bobber, int Fish, BaitKind Bait, double Stamina, bool Surging, bool Returning) LineOf(GameSession s, string name) =>
        s.Server!.LineForTest(name) ?? (FishingPhase.None, 0, default, 0, BaitKind.None, 1, false, false);

    /// <summary>Einen Fisch neben den Köder setzen und ihn beißen lassen; bei jeder Phase wird <paramref name="look"/> gefragt.</summary>
    private async Task Hook(GameSession s, string name, FishKind kind, double size, Func<FishingPhase, Task>? look = null)
    {
        s.Server!.RemoveFishesForTest(); // sonst nimmt einer von vorhin den Köder
        var at = LineOf(s, name).Bobber;
        int fish = s.Server.SpawnFishForTest(kind, at + new Vec3d(1.2, -1.3, -1.4), size);
        await Seconds(0.3);
        if (!s.Server.LureForTest(name, fish)) Fail($"der Fisch {fish} lässt sich nicht locken: {LineOf(s, name).Phase}, am Köder ist {LineOf(s, name).Fish}");
        var last = FishingPhase.Waiting;
        var end = DateTime.UtcNow.AddSeconds(25);
        while (last != FishingPhase.Bite)
        {
            if (DateTime.UtcNow > end) throw new Exception("der Fisch beißt nicht");
            await Frame();
            var now = s.Client.Fishing.Values.FirstOrDefault(m => m.Phase is FishingPhase.Nibble or FishingPhase.Bite)?.Phase ?? FishingPhase.Waiting;
            if (now == last) continue;
            last = now;
            if (look is not null) await look(now);
        }
    }

    private async Task AnglingOwn(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        LookFrom(s, Spot(feet, 0, 0, -0.2), Spot(feet, 0.4, -0.9, -9));
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.Worm, 3));
        await HandTo(s, 0, new ItemStack(ItemIds.StickRod, 1));
        await Seconds(0.6);
        Shot("angel_1_ruhe");

        RightMouse(true);
        await Seconds(1);
        Shot("angel_2_ausgeholt");
        if (!s.Player.RodShown.Drawing || s.Player.RodShown.Lean > 0) Fail($"die Rute geht nicht nach hinten ({s.Player.RodShown.Lean:0.00})");
        RightMouse(false);
        float nearest = 99;
        void Watch() // nichts fliegt dem Spieler vor die Augen
        {
            if (s.AnglingShown.Drawn(s.Client.PlayerId) is { } shown) nearest = Math.Min(nearest, (shown.At - GetViewport().GetCamera3D().GlobalPosition).Length());
        }
        GetTree().ProcessFrame += Watch;
        try
        {
            await Seconds(0.1);
            Shot("angel_3_wurf");
            await Seconds(0.12);
            Shot("angel_3b_wurf");
            await Seconds(0.2);
            Shot("angel_4_flug");
            await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Waiting, 6, "der Schwimmer liegt");
        }
        finally { GetTree().ProcessFrame -= Watch; }
        Note($"Wurf: Schwimmer nie näher als {nearest:0.0} Blöcke");
        if (nearest < 2) Fail($"der Schwimmer kommt beim Wurf zu nahe ({nearest:0.00})");
        await Seconds(0.12);
        Shot("angel_5_platsch");
        if (Ripples.Count == 0) Fail("keine Ringe auf dem Wasser");
        await Seconds(1.6);
        Shot("angel_6_wartet");
        var idle = s.AnglingShown.Shown(s.Client.PlayerId);
        if (idle is not { Sag: > 0.3 }) Fail($"die Schnur hängt nicht durch ({idle})");
        if (s.Client.OffHand.Count != 2) Fail("der Wurm kommt nicht aus der Nebenhand");
        // der Schwimmer aus der Nähe
        await AnglingNear(s, "angel_7_schwimmer", 1.6);

        double dive = 0;
        int nibbled = 0;
        await Hook(s, "Probe", FishKind.Carp, 1.1, async phase =>
        {
            if (phase == FishingPhase.Nibble && nibbled++ == 0)
            {
                await Seconds(0.18);
                Shot("angel_8_zupft");
            }
            if (phase != FishingPhase.Bite) return;
            await Seconds(0.3);
            dive = s.AnglingShown.Shown(s.Client.PlayerId)?.Dip ?? 0;
            Shot("angel_9_biss");
        });
        if (nibbled == 0) Fail("er hat nicht gezupft");
        if (dive > -0.35) Fail($"der Schwimmer taucht nicht ab ({dive:0.00})");
        RightMouse(true);
        await Seconds(0.12);
        Shot("angel_10_anschlag");
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Fight, 3, "er hängt");
        await FightOwn(s);
        Note($"Klänge: {string.Join(", ", new[] { Sound.RodSwing, Sound.LineWhir, Sound.BobberPlop, Sound.BobberNibble, Sound.BobberDive, Sound.RodCreak, Sound.LineSing, Sound.FishFlap }.Select(x => $"{x} {s.Audio.PlayedCount(x)}"))}");
        foreach (var x in new[] { Sound.RodSwing, Sound.LineWhir, Sound.BobberPlop, Sound.BobberNibble, Sound.BobberDive, Sound.RodCreak, Sound.FishFlap })
            if (s.Audio.PlayedCount(x) == 0) Fail($"{x} ist nicht zu hören");
        await Until(() => s.Client.Inventory.CountOf(Fishes.ItemOf(FishKind.Carp)) == 1, 2, "der Karpfen ist im Gepäck");
        await Seconds(0.8);
        Shot("angel_16_danach");
    }

    /// <summary>Den eigenen Schwimmer aus der Nähe ansehen und zurück.</summary>
    private async Task AnglingNear(GameSession s, string name, double away)
    {
        if (s.AnglingShown.Shown(s.Client.PlayerId) is not { } shown) { Fail("kein Schwimmer zu sehen"); return; }
        var camera = new Camera3D { Fov = 50 };
        AddChild(camera);
        var old = GetViewport().GetCamera3D();
        var at = s.Renderer.ToLocal(shown.At);
        camera.GlobalPosition = at + new Vector3(0.7f, 0.42f, 0.8f).Normalized() * (float)away;
        camera.LookAt(at + new Vector3(0, 0.08f, 0));
        camera.Current = true;
        await Seconds(0.15);
        Shot(name);
        if (old is not null) old.Current = true;
        camera.QueueFree();
        await Seconds(0.1);
    }

    /// <summary>Den Karpfen richtig spielen: einholen, beim Schub nachgeben. Unterwegs die Bilder.</summary>
    private async Task FightOwn(GameSession s)
    {
        bool down = true, taut = false, loose = false, near = false;
        double bent = 0;
        var end = DateTime.UtcNow.AddSeconds(70);
        DateTime start = DateTime.UtcNow, eased = start;
        int frames = 0;
        while (LineOf(s, "Probe") is { Phase: FishingPhase.Fight } l)
        {
            if (DateTime.UtcNow > end) { Fail("der Kampf nimmt kein Ende"); break; }
            if (!taut && l.Tension > 0.72 && (DateTime.UtcNow - start).TotalSeconds > 1.5)
            {
                taut = true;
                await Frame();
                bent = s.Player.RodShown.Bent;
                Shot("angel_11_drill");
            }
            bool want = !(l.Surging && l.Tension > 0.5 || l.Tension > 0.85);
            if (want != down)
            {
                RightMouse(down = want);
                eased = DateTime.UtcNow;
            }
            if (!loose && taut && !down && (DateTime.UtcNow - eased).TotalSeconds > 0.3)
            {
                loose = true;
                Shot("angel_12_nachgeben");
            }
            if (loose && !near && l.Stamina < 0.35 && (l.Bobber - s.Player.WorldPosition).Length < 5)
            {
                near = true;
                Shot("angel_13_muede");
            }
            if (++frames % 90 == 0) Note($"  {(DateTime.UtcNow - start).TotalSeconds:0} s: Zug {l.Tension:0.00}, Kraft {l.Stamina:0.00}, Schub {l.Surging}, Biegung {s.Player.RodShown.Bent:0}°");
            await Frame();
        }
        RightMouse(false);
        if (LineOf(s, "Probe").Phase != FishingPhase.Landed) { Fail($"nicht gelandet, sondern {LineOf(s, "Probe").Phase}"); return; }
        Note($"Kampf {(DateTime.UtcNow - start).TotalSeconds:0} s, Rute bis {bent:0}° gebogen");
        if (taut && bent < 25) Fail($"die Rute biegt sich kaum ({bent:0}°)");
        await Seconds(0.35);
        Shot("angel_14_landen");
        await Seconds(0.55);
        Shot("angel_15_zappelt");
        CheckCatch(s, "Karpfen");
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.None, 4, "die Schnur ist drin");
    }

    /// <summary>Der eigene Fang hängt im Bild und nimmt höchstens ein Viertel der Höhe ein.</summary>
    private void CheckCatch(GameSession s, string what)
    {
        var eye = GetViewport().GetCamera3D();
        if (s.AnglingShown.Drawn(s.Client.PlayerId) is not { Fish: > 0 } shown) { Fail($"{what}: kein Fang an der Schnur"); return; }
        var way = shown.At - eye.GlobalPosition;
        float share = shown.Fish / (2 * Mathf.Tan(Mathf.DegToRad(eye.Fov) / 2) * way.Dot(-eye.GlobalBasis.Z));
        Note($"{what}: {shown.Fish:0.00} Blöcke lang, {way.Length():0.0} entfernt, {share:P0} der Bildhöhe");
        if (share > 0.25f || !eye.IsPositionInFrustum(shown.At)) Fail($"{what}: hängt nicht gut im Bild ({share:P0})");
    }

    private async Task AnglingSnap(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        LookFrom(s, Spot(feet, 0, 0, -0.2), Spot(feet, -0.6, -0.9, -9));
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.RawMeat, 2));
        await HandTo(s, 0, new ItemStack(ItemIds.StickRod, 1));
        RightMouse(true);
        await Seconds(0.95);
        RightMouse(false);
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Waiting, 6, "der Schwimmer liegt");
        await Hook(s, "Probe", FishKind.Catfish, 1.3);
        RightMouse(true);
        float most = 0;
        bool shot = false;
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Fight, 3, "der Wels hängt");
        await Until(() =>
        {
            var l = LineOf(s, "Probe");
            most = Math.Max(most, l.Tension);
            if (!shot && l.Tension > 0.92) { shot = true; Shot("angel_17_wels"); }
            return l.Phase != FishingPhase.Fight;
        }, 60, "die Schnur reißt");
        await Seconds(0.05);
        Shot("angel_18_riss");
        RightMouse(false);
        if (s.Audio.PlayedCount(Sound.LineSnap) == 0) Fail("der Riss ist nicht zu hören");
        Note($"Wels: Zug bis {most:0.00}, singende Schnur {s.Audio.PlayedCount(Sound.LineSing)}-mal");
        await Seconds(0.8);
    }

    /// <summary>Ein großer Hecht, schon müde: Auch er hängt ganz im Bild.</summary>
    private async Task AnglingBig(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        LookFrom(s, Spot(feet, 0, 0, -0.2), Spot(feet, 0.4, -0.9, -9));
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.RawMeat, 2));
        await HandTo(s, 0, new ItemStack(ItemIds.StickRod, 1));
        await Seconds(0.4);
        RightMouse(true);
        await Seconds(0.6);
        RightMouse(false);
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Waiting, 6, "der Schwimmer liegt");
        await Hook(s, "Probe", FishKind.Pike, 1.3);
        RightMouse(true);
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Fight, 3, "der Hecht hängt");
        server.TireFishForTest("Probe", 0.02);
        await Until(() => LineOf(s, "Probe").Phase != FishingPhase.Fight, 30, "der Hecht kommt heran");
        RightMouse(false);
        if (LineOf(s, "Probe").Phase != FishingPhase.Landed) { Fail($"Hecht nicht gelandet, sondern {LineOf(s, "Probe").Phase}"); return; }
        await Seconds(0.9);
        Shot("angel_19_hecht");
        CheckCatch(s, "Hecht");
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.None, 4, "die Schnur ist drin");
        await Seconds(0.5);
    }

    private async Task AnglingOthers(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        await HandTo(s, 4, ItemStack.Empty);
        LookFrom(s, Spot(feet, 4.6, 0, 1.6), Spot(feet, 0, 0.6, -3.4));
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
            server.SetSlotForTest("Bernd", 0, new ItemStack(ItemIds.StickRod, 1));
            server.SetOffHandForTest("Bernd", new ItemStack(ItemIds.Worm, 5));
            await Until(() => bernd.Inventory[0].Id == ItemIds.StickRod && s.Others.HeldShown(bernd.PlayerId).Main == ItemIds.StickRod, 4, "Bernd hält die Angel");
            await Seconds(1.2);
            Shot("angel_20_mitspieler_ruhe");
            bernd.Cast(0, -0.3, 0.8);
            await Seconds(0.25);
            Shot("angel_21_mitspieler_wurf");
            await Until(() => LineOf(s, "Bernd").Phase == FishingPhase.Waiting, 6, "Bernds Schwimmer liegt");
            await Seconds(1.2);
            Shot("angel_22_mitspieler_wartet");
            await Hook(s, "Bernd", FishKind.Carp, 1);
            bernd.Reel(ReelInput.Pull);
            await Until(() => LineOf(s, "Bernd").Phase == FishingPhase.Fight, 3, "bei Bernd hängt er");
            bool shot = false;
            var last = ReelInput.Pull;
            float bent = 0;
            var end = DateTime.UtcNow.AddSeconds(70);
            while (LineOf(s, "Bernd") is { Phase: FishingPhase.Fight } l && DateTime.UtcNow < end)
            {
                bent = Math.Max(bent, s.Others.RodBent(bernd.PlayerId));
                if (!shot && l.Tension > 0.7)
                {
                    shot = true;
                    await Seconds(0.12);
                    Shot("angel_23_mitspieler_drill");
                }
                var want = l.Surging && l.Tension > 0.5 || l.Tension > 0.85 ? ReelInput.Slack : ReelInput.Pull;
                if (want != last) bernd.Reel(last = want);
                await Frame();
            }
            if (bent < 25) Fail($"Bernds Rute biegt sich kaum ({bent:0}°)");
            if (LineOf(s, "Bernd").Phase == FishingPhase.Landed)
            {
                await Seconds(0.6);
                Shot("angel_24_mitspieler_landet");
            }
            else Fail($"Bernd hat ihn nicht gelandet ({LineOf(s, "Bernd").Phase})");
            await Seconds(1.2);
        }
        finally
        {
            GetTree().ProcessFrame -= PollBernd;
            bernd.Dispose();
        }
        await Until(() => s.Others.Count == 0, 6, "Bernd ist gegangen");
    }

    private async Task AnglingTrap(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        await HandTo(s, 4, ItemStack.Empty);
        // vier in einer flachen Bucht nebeneinander, dazu eine trocken in der Hand
        TrapFill[] fills = [TrapFill.Empty, TrapFill.Baited, TrapFill.Some, TrapFill.Full];
        var at = fills.Select((_, i) => feet.Offset(-3 + i * 2, -1, -2)).ToArray();
        server.SetBlocks([.. at.Select((p, i) => (p, Angling.WithFill((ushort)(BlockIds.FishTrap + (i == 3 ? 1 : 2)), fills[i])))]);
        await Until(() => Angling.IsTrap(s.Client.World.GetBlock(at[3])), 4, "die Reusen stehen");
        LookFrom(s, Spot(feet, 0, 0, 0.3), Spot(feet, 0, -0.9, -2.2));
        await Seconds(1);
        Shot("angel_30_reusen");
        LookFrom(s, Spot(feet, 2.2, 0, -0.7), Spot(feet, 3, -0.7, -2));
        await Seconds(0.5);
        Shot("angel_31_reuse_voll");
        LookFrom(s, Spot(feet, -2.4, 0, -0.7), Spot(feet, -3, -0.7, -2));
        await Seconds(0.5);
        Shot("angel_32_reuse_leer");
        // unter Wasser, wo man sie wirklich ansieht
        var camera = new Camera3D { Fov = 55 };
        AddChild(camera);
        var old = GetViewport().GetCamera3D();
        foreach (var (i, name) in ((int, string)[])[(0, "angel_33_reuse_leer_nah"), (3, "angel_34_reuse_voll_nah")])
        {
            var p = s.Renderer.ToLocal(at[i].Center);
            camera.GlobalPosition = p + new Vector3(0.75f, 0.95f, -1.1f);
            camera.LookAt(p + new Vector3(0, -0.1f, 0));
            camera.Current = true;
            await Seconds(0.3);
            Shot(name);
        }
        if (old is not null) old.Current = true;
        camera.QueueFree();
        LookFrom(s, Spot(feet, 0, 0, 0.3), Spot(feet, 0, 0.4, -9));
        await HandTo(s, 0, new ItemStack(BlockIds.FishTrap, 1));
        Shot("angel_35_reuse_hand");
    }

    /// <summary>Angel, Wurm und Reuse in der Hand, am Boden und als Symbol.</summary>
    private async Task AnglingThings(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        LookFrom(s, Spot(feet, 0, 0, 5), Spot(feet, 0, 0, 2.6));
        await HandTo(s, 0, new ItemStack(ItemIds.Worm, 5));
        server.SetSlotForTest("Probe", 1, new ItemStack(ItemIds.StickRod, 1));
        server.SetSlotForTest("Probe", 2, new ItemStack(BlockIds.FishTrap, 2));
        foreach (var (item, x) in ((ushort, double)[])[(ItemIds.StickRod, -1), (ItemIds.Worm, 0), (BlockIds.FishTrap, 1)]) server.DropItemForTest(Spot(feet, x, 0.4, 2.4), new ItemStack(item, 1));
        await Seconds(1);
        Shot("angel_36_dinge");
        s.SetInventoryOpen(true);
        await Seconds(0.5);
        Shot("angel_37_inventar");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
    }
}
