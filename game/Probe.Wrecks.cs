using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Trümmer der Ruinen (<see cref="Wrecks"/>): jedes Stück für sich auf einem Grasplatz, nah (<c>truemmer_&lt;Schlüssel&gt;_nah</c>) und aus fünf Blöcken neben
/// dem heilen Vorbild (<c>_fern</c>), dann in den Bauwerken von innen (<c>truemmer_in_&lt;Bauwerk&gt;_&lt;Schlüssel&gt;</c>). Dazu prüft die Probe, dass Rechtsklick
/// kein Fenster öffnet.
/// </summary>
public partial class Probe
{
    /// <summary>Die ersten drei, die der Leitung vorgelegt werden.</summary>
    private Task WrecksFirst(GameSession s) => WrecksStage(s, [WreckKind.SteamEngine, WreckKind.Barrel, WreckKind.Millstone]);

    private Task WrecksMachines(GameSession s) => WrecksStage(s, [WreckKind.Sawmill, WreckKind.WireDrawer, WreckKind.Axle, WreckKind.Gear, WreckKind.LargeGear, WreckKind.WaterWheel, WreckKind.WindHub]);

    private Task WrecksSmall(GameSession s) => WrecksStage(s, [WreckKind.Conveyor, WreckKind.Pipe, WreckKind.Rail, WreckKind.Forge, WreckKind.ClayOven, WreckKind.AnvilBlock]);

    /// <summary>Das heile Vorbild, das im Bild aus fünf Blöcken daneben steht.</summary>
    private static ushort WreckTwin(WreckKind kind) => kind switch
    {
        WreckKind.SteamEngine => Facings.Make(BlockIds.SteamEngine, 0),
        WreckKind.Sawmill => Facings.Make(BlockIds.Sawmill, 0),
        WreckKind.WireDrawer => Facings.Make(BlockIds.WireDrawer, 0),
        WreckKind.Millstone => BlockIds.Millstone,
        WreckKind.Axle => PowerNet.Axle(0),
        WreckKind.Gear => PowerNet.Gear(5, 2),
        WreckKind.LargeGear => BlockIds.LargeGear,
        WreckKind.WaterWheel => Rotors.Make(RotorKind.WaterLarge, 1, 2),
        WreckKind.WindHub => Rotors.Make(RotorKind.WindSmall, 1, 1),
        WreckKind.Conveyor => Facings.Make(BlockIds.Conveyor, 1),
        WreckKind.Pipe => BlockIds.WaterPipe,
        WreckKind.Rail => (ushort)(Rails.Rail + 1),
        WreckKind.Barrel => BlockIds.Barrel,
        WreckKind.Forge => BlockIds.Forge,
        WreckKind.ClayOven => Facings.Make(BlockIds.ClayOven, 0),
        _ => Anvils.Make(Anvils.Copper, 1),
    };

    private async Task WrecksStage(GameSession s, WreckKind[] kinds)
    {
        var server = s.Server!;
        var client = s.Client;
        var home = s.Player.WorldPosition;
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        client.SendChat("/heilen");
        client.SendChat("/wetter klar");
        client.SendChat("/zeit 10");
        client.SelectSlot(8);
        server.RemoveCreaturesNearForTest(home, 60);
        int cx = home.ToBlockPos().X + 40, cz = home.ToBlockPos().Z;
        await RuinsStand(s, new Vec3d(cx + 0.5, Math.Max(server.Generator.SurfaceHeight(cx, cz + 12), WorldConstants.SeaLevel) + 1.01, cz + 12.5));
        int g = server.Generator.SurfaceHeight(cx, cz);
        var changes = RuinsPlatform(client, cx, cz, 11, g, 3, 14);
        if (changes.Count > 0) server.SetBlocks([.. changes]);

        foreach (var kind in kinds)
        {
            var e = Wrecks.All[(int)kind];
            // große Räder brauchen Höhe, Wellen und Rohre liegen zu dritt nebeneinander, damit man alle Fassungen sieht
            int lift = kind is WreckKind.WaterWheel or WreckKind.WindHub ? 3 : 1;
            var put = new List<(BlockPos At, ushort Id)>();
            int turn = kind == WreckKind.WaterWheel ? 1 : 0; // das Rad von der Fläche
            for (int look = 0; look < e.Looks; look++)
                put.Add((new BlockPos(cx + look * 2 - (e.Looks - 1), g + lift, cz), Wrecks.Make(kind, turn, look)));
            if (kind is WreckKind.Axle or WreckKind.Pipe) put.Add((new BlockPos(cx + e.Looks + 1, g + 1, cz), Wrecks.Make(kind, 1, 1))); // auch einmal senkrecht
            if (kind is WreckKind.WaterWheel or WreckKind.WindHub or WreckKind.Gear) put.Add((new BlockPos(cx + 6, g + lift, cz), Wrecks.Make(kind, 1 - turn)));
            int twin = kind is WreckKind.WaterWheel or WreckKind.WindHub or WreckKind.LargeGear ? 5 : 3;
            put.Add((new BlockPos(cx - e.Looks - twin + 1, g + lift, cz), WreckTwin(kind)));
            server.SetBlocks([.. put]);
            if (!await RuinsWait(() => put.All(p => client.World.GetBlock(p.At) == p.Id), 10)) Fail($"Trümmer {e.Key}: kam nicht im Spiel an");

            foreach (var (pos, id) in put.Take(e.Looks))
            {
                double back = lift > 1 ? 4.4 : kind == WreckKind.LargeGear ? 3 : 1.9;
                var near = new Vec3d(pos.X + (lift > 1 ? 1.5 : 0.1), g + 1.01, pos.Z + 0.5 + back);
                await RuinsStand(s, near);
                RuinsAim(s, near, new Vec3d(pos.X + 0.5, pos.Y + 0.35, pos.Z + 0.5));
                await RuinsSettle(s);
                Shot($"truemmer_{e.Key}_{Wrecks.LookOf(id)}_nah");
                // Rechtsklick tut nichts
                client.UseBlock(pos);
                await Seconds(0.4);
                if (client.Container is not null || s.InventoryScreen.IsOpen) { Fail($"Trümmer {e.Key}: Rechtsklick öffnet ein Fenster"); s.SetInventoryOpen(false); }
            }
            if (lift == 1 && kind != WreckKind.LargeGear)
            {
                var side = new Vec3d(put[0].At.X - 1.2, g + 1.01, cz - 1.2); // von hinten
                await RuinsStand(s, side);
                RuinsAim(s, side, put[0].At.Center);
                await RuinsSettle(s);
                Shot($"truemmer_{e.Key}_hinten");
            }
            var far = new Vec3d(cx + 0.5 - (lift > 1 ? 1 : 0.5), g + 1.01, cz + 0.5 + (lift > 1 || kind == WreckKind.LargeGear ? 8 : 5));
            await RuinsStand(s, far);
            RuinsAim(s, far, new Vec3d(cx - 0.5, g + lift + 0.6, cz + 0.5));
            await RuinsSettle(s);
            Shot($"truemmer_{e.Key}_fern");
            Note($"Trümmer {e.Name}: {e.Count} Kennungen, {Meshes(put[0].Id)} Quader");
            server.SetBlocks([.. put.Select(p => (p.At, BlockIds.Air))]);
            await Seconds(0.2);
        }
        await RuinsStand(s, home);

        static int Meshes(ushort id) => Selfcraft.Core.Meshing.Models.Block(id)?.Count ?? 0;
    }

    /// <summary>In den Bauwerken: jede Art Trümmer einmal so, wie man sie dort findet, vom nächsten Platz mit freiem Blick, eine Fackel in der Hand.</summary>
    private Task WrecksInside(GameSession s) => WrecksIn(s, ["factory_ruin", "mill_ruin", "windmill_ruin", "smelting_site", "smithy_ruin", "castle_ruin"]);

    /// <summary>Nur die Bauwerke mit Wellen und Rohren: Dort hängt am ehesten etwas in der Luft.</summary>
    private Task WrecksHeld(GameSession s) => WrecksIn(s, ["factory_ruin", "mill_ruin", "water_tower"]);

    /// <summary>Die übrigen Bauwerke mit Trümmern.</summary>
    private Task WrecksElsewhere(GameSession s) => WrecksIn(s, ["water_tower", "mine_entrance", "wattle_hut", "granary", "homestead", "watchtower"]);

    private async Task WrecksIn(GameSession s, string[] keys)
    {
        var server = s.Server!;
        var client = s.Client;
        var gen = server.Generator;
        var home = s.Player.WorldPosition;
        var feet = home.ToBlockPos();
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.Torch, 1));
        client.SendChat("/heilen");
        client.SendChat("/wetter klar");
        client.SendChat("/zeit 12");
        client.SelectSlot(0);
        int cx = feet.X + 70, cz = feet.Z;
        foreach (string key in keys)
        {
            var def = StructureRegistry.All.First(d => d.Key == key);
            int half = def.Radius + 8, g = StructurePlan.Create(gen, def, cx, cz, 0).GroundY;
            await RuinsStand(s, new Vec3d(cx + 0.5, Math.Max(gen.SurfaceHeight(cx, cz + half + 4), WorldConstants.SeaLevel) + 1.01, cz + half + 4.5));
            var changes = RuinsPlatform(client, cx, cz, half, g, def.Down + 1, def.Up + 8);
            if (changes.Count > 0) server.SetBlocks([.. changes]);
            if (server.PlaceStructureForTest(key, cx, cz, 0) is not { } placed) { Fail($"Trümmer in {key}: der Server kennt die Art nicht"); continue; }
            var build = placed.Build;
            var wrecks = build.Blocks.Where(b => Wrecks.Is(b.Value)).ToList();
            if (wrecks.Count == 0) { Fail($"Trümmer in {def.Name}: keine gefunden"); continue; }
            await RuinsWait(() => wrecks.All(w => client.World.GetBlock(w.Key) == w.Value), 30);
            server.RemoveCreaturesNearForTest(new Vec3d(cx, g, cz), 60);
            Note($"Trümmer in {def.Name}: {string.Join(", ", wrecks.GroupBy(w => Wrecks.EntryOf(w.Value)!.Name).Select(x => $"{x.Count()} × {x.Key}"))}");
            foreach (var group in wrecks.GroupBy(w => Wrecks.EntryOf(w.Value)!.Kind))
            {
                var e = Wrecks.All[(int)group.Key];
                (BlockPos Stand, BlockPos At)? best = null;
                double off = double.MaxValue;
                foreach (var (at, _) in group)
                    for (int dy = -3; dy <= 3; dy++)
                    for (int dz = -5; dz <= 5; dz++)
                    for (int dx = -5; dx <= 5; dx++)
                    {
                        var p = at.Offset(dx, dy, dz);
                        double away = Math.Sqrt(dx * dx + dz * dz);
                        if (away < 1.8 || Math.Abs(away - 3.2) + Math.Abs(dy) * 0.5 >= off || !RuinsStandable(client, p)) continue;
                        var eye = new Vec3d(p.X + 0.5, p.Y + 1.62, p.Z + 0.5);
                        if (VoxelRaycast.Cast(client.World, eye, at.Center - eye, 9, BlockRegistry.IsSolid) is { } hit && hit.Block != at) continue;
                        off = Math.Abs(away - 3.2) + Math.Abs(dy) * 0.5;
                        best = (p, at);
                    }
                if (best is not { } view) { Note($"Trümmer in {def.Name}: kein freier Blick auf {e.Name}"); continue; }
                var stand = new Vec3d(view.Stand.X + 0.5, view.Stand.Y + 0.01, view.Stand.Z + 0.5);
                await RuinsStand(s, stand);
                RuinsAim(s, stand, view.At.Center);
                await RuinsSettle(s);
                Shot($"truemmer_in_{key}_{e.Key}");
            }
            // Übersicht: der Platz im Haus, von dem aus man die meisten Arten auf einmal sieht
            (BlockPos Stand, Vec3d Look, double Worth)? wide = null;
            foreach (var p in build.Blocks.Keys.SelectMany(b => new[] { b, b.Offset(0, 1, 0) }).Distinct())
            {
                if (!RuinsStandable(client, p)) continue;
                var eye = new Vec3d(p.X + 0.5, p.Y + 1.62, p.Z + 0.5);
                var seen = wrecks.Where(w => (w.Key.Center - eye) is var d && d.Length is > 1.9 and < 11
                    && (VoxelRaycast.Cast(client.World, eye, d, 12, BlockRegistry.IsSolid) is not { } hit || hit.Block == w.Key)).ToList();
                foreach (var mid in seen)
                {
                    var ahead = (mid.Key.Center - eye).Normalized();
                    var inView = seen.Where(w => (w.Key.Center - eye).Normalized() is var to && to.X * ahead.X + to.Y * ahead.Y + to.Z * ahead.Z > 0.8).ToList();
                    double worth = inView.Select(w => Wrecks.EntryOf(w.Value)!.Kind).Distinct().Count() * 4 + Math.Min(inView.Count, 12) - Math.Abs(ahead.Y) * 6;
                    if (wide is null || worth > wide.Value.Worth) wide = (p, mid.Key.Center, worth);
                }
            }
            if (wide is { } over)
            {
                var stand = new Vec3d(over.Stand.X + 0.5, over.Stand.Y + 0.01, over.Stand.Z + 0.5);
                await RuinsStand(s, stand);
                RuinsAim(s, stand, over.Look);
                await RuinsSettle(s);
                Shot($"truemmer_in_{key}_uebersicht");
            }
            await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 0.5 + half - 1));
            server.SetBlocks([.. build.Blocks.Keys.Select(p => (p, p.Y > g ? BlockIds.Air : p.Y == g ? BlockIds.Grass : BlockIds.Dirt))]);
            client.SendChat("/heilen");
            await Seconds(0.5);
        }
        client.SelectSlot(8);
        await RuinsStand(s, home);
    }
}
