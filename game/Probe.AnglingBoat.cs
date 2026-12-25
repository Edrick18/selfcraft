using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Angeln vom Boot aus (ANGEL_TEIL=boot): selbst am Riemen nach dem Rudern, Bernd am Riemen von außen gesehen, als Fahrgast hinter ihm und vom Floß.
/// In jedem Bild wird geprüft, dass Rute und Schnur über der Bordwand bleiben, der Schwimmer nicht im Boot liegt und die Riemen ruhen.
/// </summary>
public partial class Probe
{
    private async Task AnglingAboard(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        // der Teich wird nach Norden zum See
        for (int from = -44; from < PondNorth + 5; from += 9)
        {
            var b = new List<(BlockPos, ushort)>();
            for (int z = from; z < Math.Min(from + 9, PondNorth + 5); z++)
            for (int x = -PondWide - 5; x <= PondWide + 5; x++)
            {
                bool wet = Math.Abs(x) <= PondWide && z > -43;
                for (int y = -6; y <= 12; y++) b.Add((feet.Offset(x, y, z), y >= 0 ? BlockIds.Air : wet && y >= -4 ? BlockIds.Water : y == -1 ? Soil.Grass(2) : y == -5 ? BlockIds.Sand : Soil.Dirt(2)));
            }
            server.SetBlocks([.. b]);
            await Seconds(0.2);
        }
        await Until(() => s.Client.World.GetBlock(feet.Offset(0, -1, -42)) == BlockIds.Water, 15, "der See steht");
        await Seconds(1.5);
        try
        {
            await AboardAtTheOars(s, feet);
            await AboardWithBernd(s, feet);
            await AboardTheRaft(s, feet);
        }
        finally
        {
            s.Player.ProbeInput = null;
            RightMouse(false);
        }
    }

    private static Vector3? RodTipOf(GameSession s, int id) => id == s.Client.PlayerId ? s.Player.RodTip : s.Others.RodTipAt(id);

    private async Task<BoatView> Launch(GameSession s, BlockPos feet, BoatKind kind, double z)
    {
        double surface = feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
        LookFrom(s, Spot(feet, 0, 0, -1.2), Spot(feet, 0, 0.2, -5));
        int id = s.Server!.SpawnBoatForTest(kind, Spot(feet, 0, 0, z) with { Y = surface }, 0);
        await Until(() => s.Client.Boats.ContainsKey(id), 5, "das Boot schwimmt");
        await Until(() => s.Server.PositionForTest("Probe") is { } p && (p - Spot(feet, 0, 0, -1.2)).Length < 0.5, 5, "wir stehen am Ufer"); // eben noch im anderen Boot
        return s.Client.Boats[id];
    }

    private async Task Sink(GameSession s, BoatView boat)
    {
        s.Server!.RemoveBoatForTest(boat.Id);
        await Until(() => !s.Client.Boats.ContainsKey(boat.Id) && s.Client.Aboard is null, 4, "das Boot ist weg");
        await Seconds(0.3);
    }

    /// <summary>Mit der Maus auswerfen, voraus über den Bug, und warten, bis der Schwimmer liegt.</summary>
    private async Task CastAboard(GameSession s, BoatView boat, double aside, string? shot = null)
    {
        s.Player.Body.Yaw = boat.Yaw + aside;
        s.Player.Body.Pitch = -0.28;
        await Seconds(0.5);
        RightMouse(true);
        await Seconds(0.8);
        if (!s.Player.RodShown.Drawing) Fail("im Boot holt die Rute nicht aus");
        if (shot is not null) Shot(shot);
        RightMouse(false);
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Waiting, 6, "der Schwimmer liegt neben dem Boot auf dem Wasser");
        await Seconds(1.2);
    }

    /// <summary>
    /// Passt auf, solange <paramref name="run"/> läuft: Wie tief kommen Rutenspitze und Schnur im Umriss des Rumpfs unter die Bordkante, wie weit
    /// sind Schwimmer und Rumpf auseinander, bewegen sich die Riemen?
    /// </summary>
    private async Task Watched(GameSession s, BoatView boat, int angler, string who, Func<Task> run)
    {
        double below = 0, gap = 99, stroke = boat.Stroke, rowed = 0;
        void Look()
        {
            if (s.AnglingShown.Drawn(angler) is not { } shown || RodTipOf(s, angler) is not { } tip) return;
            Vec3d World(Vector3 p) => new(p.X + s.Renderer.Origin.X, p.Y + s.Renderer.Origin.Y, p.Z + s.Renderer.Origin.Z);
            Vec3d from = World(tip), to = World(shown.At);
            for (int i = 0; i <= 20; i++)
            {
                var p = Boats.ToBoat(boat.Position, boat.Yaw, from + (to - from) * (i / 20.0));
                if (Math.Abs(p.X) < boat.Def.HalfWidth && Math.Abs(p.Z) < boat.Def.HalfLength) below = Math.Max(below, boat.Def.Height - p.Y);
            }
            if (s.Client.Fishing.TryGetValue(angler, out var m) && m.Phase is FishingPhase.Waiting or FishingPhase.Nibble or FishingPhase.Bite or FishingPhase.Fight)
            {
                var p = Boats.ToBoat(boat.Position, boat.Yaw, to);
                gap = Math.Min(gap, Math.Max(Math.Abs(p.X) - boat.Def.HalfWidth, Math.Abs(p.Z) - boat.Def.HalfLength));
            }
            rowed = Math.Max(rowed, Math.Abs(boat.Stroke - stroke));
        }
        GetTree().ProcessFrame += Look;
        try { await run(); }
        finally { GetTree().ProcessFrame -= Look; }
        Note($"{who}: Schwimmer nie näher als {gap:0.00} an der Bordwand, Schnur {below:0.00} unter der Bordkante, Riemen {rowed:0.000} bewegt, Boot {boat.Speed:0.00} schnell");
        if (gap < 0) Fail($"{who}: der Schwimmer steckt im Rumpf");
        if (below > 0.05) Fail($"{who}: Rute oder Schnur geht {below:0.00} tief durch die Bordwand");
        if (rowed > 0.001) Fail($"{who}: die Riemen gehen, obwohl er angelt");
    }

    /// <summary>Den Fisch richtig spielen; <paramref name="drill"/> wird einmal gerufen, wenn sich die Rute biegt, das Spielen geht dabei weiter.</summary>
    private async Task PlayAboard(GameSession s, string name, Action<bool> pull, Func<Task> drill)
    {
        bool down = true, shown = false;
        void Play()
        {
            if (LineOf(s, name) is not { Phase: FishingPhase.Fight } l) return;
            bool want = !(l.Surging && l.Tension > 0.5 || l.Tension > 0.85);
            if (want != down) pull(down = want);
        }
        var start = DateTime.UtcNow;
        GetTree().ProcessFrame += Play;
        try
        {
            while (LineOf(s, name) is { Phase: FishingPhase.Fight } l && (DateTime.UtcNow - start).TotalSeconds < 70)
            {
                if (!shown && l.Tension > 0.55 && (DateTime.UtcNow - start).TotalSeconds > 1.2)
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
        if (!shown) Fail($"{name}: die Schnur war nie straff");
    }

    private async Task AboardAtTheOars(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        var boat = await Launch(s, feet, BoatKind.RowBoat, -4.4);
        s.Client.UseEntity(boat.Id);
        await Until(() => s.Client.Aboard is { Seat: 0 }, 5, "sitzt am Riemen");
        server.SetOffHandForTest("Probe", new ItemStack(ItemIds.Worm, 3));
        await HandTo(s, 0, new ItemStack(ItemIds.StickRod, 1));
        s.Player.Body.Yaw = boat.Yaw;
        s.Player.Body.Pitch = -0.28;
        s.Player.ProbeInput = Oars(1);
        await Seconds(1.1);
        Shot("angel_40_boot_rudert");
        if (s.Player.RodTip is not null) Fail("beim Rudern hängt die Rute im Bild");
        s.Player.ProbeInput = default(MoveInput);
        await Until(() => Math.Abs(boat.Speed) < 0.05, 12, "das Boot ist ausgelaufen");
        Shot("angel_41_boot_ruht");
        if (s.Player.RodTip is null) Fail("nach dem Rudern ist die Rute nicht wieder in der Hand");
        await CastAboard(s, boat, 0, "angel_42_boot_ausgeholt");
        Shot("angel_43_boot_wartet");
        await Watched(s, boat, s.Client.PlayerId, "am Riemen", async () =>
        {
            s.Player.ProbeInput = Oars(1); // wer jetzt W drückt, rudert nicht
            await Seconds(0.8);
            s.Player.ProbeInput = default(MoveInput);
            await Hook(s, "Probe", FishKind.Perch, 1.2);
            await Seconds(0.25);
            Shot("angel_44_boot_biss");
            RightMouse(true);
            await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Fight, 3, "er hängt");
            await PlayAboard(s, "Probe", RightMouse, () => { Shot("angel_45_boot_drill"); return Task.CompletedTask; });
        });
        await Seconds(0.9);
        Shot("angel_46_boot_landet");
        CheckCatch(s, "Barsch im Boot");
        await Until(() => s.Client.Inventory.CountOf(Fishes.ItemOf(FishKind.Perch)) == 1, 4, "der Barsch ist im Gepäck");
        // zur Seite über die Bordwand
        await CastAboard(s, boat, Math.PI / 2);
        Shot("angel_47_boot_zur_seite");
        await Watched(s, boat, s.Client.PlayerId, "über die Seite eingeholt", async () =>
        {
            RightMouse(true);
            await Until(() => LineOf(s, "Probe").Phase is FishingPhase.Flying or FishingPhase.None, 12, "bis an die Bordwand eingeholt");
            RightMouse(false);
        });
        await Until(() => LineOf(s, "Probe").Phase == FishingPhase.None, 4, "die Schnur ist drin");
        await Sink(s, boat);
    }

    private async Task AboardWithBernd(GameSession s, BlockPos feet)
    {
        var server = s.Server!;
        await HandTo(s, 0, ItemStack.Empty);
        var boat = await Launch(s, feet, BoatKind.RowBoat, -5);
        var bernd = _boatMate = GameClient.Connect("127.0.0.1", server.Port, "Bernd", TimeSpan.FromSeconds(10));
        GetTree().ProcessFrame += PumpMate;
        try
        {
            await Until(() => bernd.Boats.ContainsKey(boat.Id), 8, "Bernd kennt das Boot");
            bernd.SendMove(Spot(feet, 1.4, 0, -1.6), 0, 0);
            bernd.UseEntity(boat.Id);
            await Until(() => bernd.Aboard is { Seat: 0 }, 5, "Bernd sitzt am Riemen");
            server.SetSlotForTest("Bernd", 0, new ItemStack(ItemIds.StickRod, 1));
            server.SetOffHandForTest("Bernd", new ItemStack(ItemIds.Worm, 5));
            await Until(() => bernd.Inventory[0].Id == ItemIds.StickRod && s.Others.HeldShown(bernd.PlayerId).Main == ItemIds.StickRod, 4, "Bernd hält die Angel");
            await Seconds(1);
            bernd.Cast(boat.Yaw, -0.3, 0.8);
            await Until(() => LineOf(s, "Bernd").Phase == FishingPhase.Waiting, 6, "Bernds Schwimmer liegt");
            await Seconds(1.2);
            if (RodTipOf(s, bernd.PlayerId) is null) Fail("Bernds Rute ist nicht zu sehen");
            Vec3d side = new(4.2, 1.7, -0.4), middle = new(0, 0.6, -1.4);
            await Outside(s, boat, side, middle, "angel_50_boot_aussen_wartet");
            await Watched(s, boat, bernd.PlayerId, "Bernd am Riemen", async () =>
            {
                await Hook(s, "Bernd", FishKind.Carp, 1);
                bernd.Reel(ReelInput.Pull);
                await Until(() => LineOf(s, "Bernd").Phase == FishingPhase.Fight, 3, "bei Bernd hängt er");
                await PlayAboard(s, "Bernd", on => bernd.Reel(on ? ReelInput.Pull : ReelInput.Slack), () => Outside(s, boat, side, middle, "angel_51_boot_aussen_drill"));
            });
            await Seconds(0.3);
            await Outside(s, boat, side, middle, "angel_52_boot_aussen_landet");
            await Until(() => LineOf(s, "Bernd").Phase == FishingPhase.None, 4, "Bernds Schnur ist drin");
            bernd.Reel(ReelInput.Rest);

            // als Fahrgast hinter ihm
            server.SetSlotForTest("Bernd", 0, ItemStack.Empty);
            s.Client.UseEntity(boat.Id);
            await Until(() => s.Client.Aboard is { Seat: 1 }, 5, "wir sitzen hinter Bernd");
            server.SetOffHandForTest("Probe", new ItemStack(ItemIds.Worm, 3));
            await HandTo(s, 0, new ItemStack(ItemIds.StickRod, 1));
            await CastAboard(s, boat, 0.5, "angel_53_fahrgast_ausgeholt");
            Shot("angel_54_fahrgast_wartet");
            await Watched(s, boat, s.Client.PlayerId, "Fahrgast", async () =>
            {
                await Hook(s, "Probe", FishKind.Trout, 1);
                RightMouse(true);
                await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Fight, 3, "beim Fahrgast hängt er");
                await PlayAboard(s, "Probe", RightMouse, () => { Shot("angel_55_fahrgast_drill"); return Task.CompletedTask; });
            });
            await Seconds(0.9);
            Shot("angel_56_fahrgast_landet");
            CheckCatch(s, "Forelle im Boot");
            await Until(() => s.Client.Inventory.CountOf(Fishes.ItemOf(FishKind.Trout)) == 1, 4, "die Forelle ist im Gepäck");

            // Bernd rudert ein Stück hinaus, dann noch einmal, während unsere Schnur draußen ist
            _mateWish = new HelmWish(1, 0);
            await Seconds(1.2);
            _mateWish = default;
            await Until(() => Math.Abs(boat.Speed) < 0.05, 12, "das Boot ist ausgelaufen");
            await CastAboard(s, boat, Math.PI * 0.75);
            var start = boat.Position;
            _mateWish = new HelmWish(1, 0);
            await Seconds(1.6);
            Shot("angel_57_boot_faehrt_weg");
            await Until(() => LineOf(s, "Probe").Phase == FishingPhase.None && s.Client.Fishing.Count == 0, 10, "die Schnur ist eingeholt");
            Note($"Bernd ist {(boat.Position - start).Length:0.0} Blöcke gerudert, dann war die Schnur drin");
            _mateWish = default;
            await Until(() => s.Client.OffHand is { Id: ItemIds.Worm, Count: 2 }, 3, "der Wurm ist wieder in der Hand");
            await Seconds(0.5);
            Shot("angel_58_boot_danach");
            await Sink(s, boat);
        }
        finally
        {
            GetTree().ProcessFrame -= PumpMate;
            bernd.Dispose();
            _boatMate = null;
            _mateWish = default;
        }
        await Until(() => s.Others.Count == 0, 6, "Bernd ist gegangen");
    }

    private async Task AboardTheRaft(GameSession s, BlockPos feet)
    {
        var raft = await Launch(s, feet, BoatKind.Raft, -5);
        s.Client.UseEntity(raft.Id);
        await Until(() => s.Client.Aboard is { Seat: 0 }, 5, "sitzt auf dem Floß");
        s.Server!.SetOffHandForTest("Probe", new ItemStack(ItemIds.Worm, 3));
        await HandTo(s, 0, new ItemStack(ItemIds.StickRod, 1));
        await CastAboard(s, raft, -0.3);
        Shot("angel_60_floss_wartet");
        await Watched(s, raft, s.Client.PlayerId, "auf dem Floß", async () =>
        {
            await Hook(s, "Probe", FishKind.Carp, 1);
            RightMouse(true);
            await Until(() => LineOf(s, "Probe").Phase == FishingPhase.Fight, 3, "er hängt");
            await PlayAboard(s, "Probe", RightMouse, () => { Shot("angel_61_floss_drill"); return Task.CompletedTask; });
        });
        await Seconds(0.9);
        Shot("angel_62_floss_landet");
        CheckCatch(s, "Karpfen auf dem Floß");
        await Until(() => s.Client.Inventory.CountOf(Fishes.ItemOf(FishKind.Carp)) == 1, 4, "der Karpfen ist im Gepäck");
        await Sink(s, raft);
    }
}
