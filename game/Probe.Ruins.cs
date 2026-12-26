using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Ruinen und Bauwerke: jedes Bauwerk aus <see cref="StructureRegistry.All"/> kommt auf einen ebenen Platz aus Gras (Fläche 2 · Halbmesser + 16
/// Blöcke) und wird von vorn, von der Seite, von hinten und von oben fotografiert (<c>ruinen_&lt;Schlüssel&gt;_vorn</c>, <c>_seite</c>, <c>_hinten</c>,
/// <c>_oben</c>), dann von innen mit einer Fackel in der Hand (<c>_innen</c>); gibt es eine alte Truhe, wird sie geöffnet (sie muss gefüllt sein und
/// danach eine gewöhnliche Truhe sein) und das Fenster fotografiert (<c>_truhe</c>). Bei mehr als zwölf Bauwerken entfällt das Bild von hinten, so bleiben
/// es höchstens fünf je Bauwerk. Danach wird der Platz geräumt. Am Ende kommt ein kurzer Teil „echte Erzeugung“: ein Bauwerk, das die Welt selbst im
/// Abstand von 400 bis 600 Blöcken zum Start geplant hat, wird besucht (<c>ruinen_echt_&lt;Schlüssel&gt;</c>). Gibt es keine Bauwerke, geschieht nichts.
/// </summary>
public partial class Probe
{
    /// <summary>Bei mehr Bauwerken als diesen entfällt das Bild von hinten.</summary>
    private const int RuinsManyStructures = 12;

    private Task RuinsLook(GameSession s) => RuinsLook(s, [.. StructureRegistry.All]);

    /// <summary>Nur der verfallene Stollen mit den Resten seiner Gleise.</summary>
    private Task RuinsMine(GameSession s) => RuinsLook(s, [.. StructureRegistry.All.Where(d => d.Key == "mine_entrance")]);

    private async Task RuinsLook(GameSession s, StructureDef[] defs)
    {
        var server = s.Server!;
        var client = s.Client;
        if (defs.Length == 0)
        {
            Note("Ruinen: die Liste der Bauwerke ist leer, nichts zu fotografieren");
            return;
        }
        var home = s.Player.WorldPosition;
        var feet = home.ToBlockPos();

        // heller Tag, Leben voll, nichts in der Hand außer einer Fackel im ersten Feld (für die Bilder von innen)
        s.SetInventoryOpen(false);
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(BlockIds.Torch, 1));
        client.SendChat("/heilen");
        client.SendChat("/wetter klar");
        client.SendChat("/zeit 12");
        await RuinsWait(() => client.Inventory[0].Id == BlockIds.Torch, 3);
        client.SelectSlot(8);
        server.RemoveCreaturesNearForTest(home, 60);

        // der Platz liegt 70 Blöcke östlich des Starts, im geladenen Gebiet
        int stageX = feet.X + 70, stageZ = feet.Z;
        bool fewer = defs.Length > RuinsManyStructures;
        int done = 0;
        foreach (var def in defs)
        {
            await RuinsOne(s, def, stageX, stageZ, fewer);
            done++;
        }
        Note($"Ruinen: {done} Bauwerke auf dem Platz bei {stageX - feet.X:+0;-0}, {stageZ - feet.Z:+0;-0} vom Start fotografiert{(fewer ? " (ohne Bild von hinten)" : "")}");

        client.SelectSlot(8);
    }

    /// <summary>Ein Bauwerk: Platz ebnen, hineinsetzen, ansehen, Truhe öffnen, räumen.</summary>
    private async Task RuinsOne(GameSession s, StructureDef def, int cx, int cz, bool fewer)
    {
        var server = s.Server!;
        var client = s.Client;
        var gen = server.Generator;
        int r = def.Radius, half = r + 8;
        string name = $"{def.Name} ({def.Key})";
        int g = StructurePlan.Create(gen, def, cx, cz, 0).GroundY;
        var temporary = new List<BlockPos>(); // schwebende Standblöcke für die Bilder von oben

        // zuerst auf den natürlichen Boden vor dem Platz (der Platz wird gleich umgebaut), damit die Chunks da sind
        int outside = cz + half + 4;
        await RuinsStand(s, new Vec3d(cx + 0.5, Math.Max(gen.SurfaceHeight(cx, outside), WorldConstants.SeaLevel) + 1.01, outside + 0.5));
        var changes = RuinsPlatform(client, cx, cz, half, g, def.Down + 1, def.Up + 16);
        if (changes.Count > 0) server.SetBlocks([.. changes]);

        if (server.PlaceStructureForTest(def.Key, cx, cz, 0) is not { } placed)
        {
            Fail($"Ruinen {name}: der Server kennt die Art nicht");
            return;
        }
        var build = placed.Build;

        // der Bau muss im Spiel ankommen: drei Blöcke aus ihm (Anfang, Mitte, Ende) sichtbar
        var solid = build.Blocks.Where(b => b.Value != BlockIds.Air).Select(b => (Pos: b.Key, Id: b.Value)).ToList();
        if (solid.Count == 0)
        {
            Fail($"Ruinen {name}: der Bau hat keinen Block");
            return;
        }
        var check = new[] { solid[0], solid[solid.Count / 2], solid[^1] };
        bool arrived = await RuinsWait(() => check.All(c => client.World.GetBlock(c.Pos) == c.Id), 30);
        Note($"Ruinen {name}: {build.Blocks.Count} Blöcke, {build.Chests.Count} Truhen, {build.Markers.Count} Markierungen, Boden bei Höhe {g}, {changes.Count} Blöcke für den Platz");
        if (!arrived) Fail($"Ruinen {name}: der Bau kam nach 30 s nicht im Spiel an");
        else
        {
            double d = r + 7;
            var look = new Vec3d(cx + 0.5, g + Math.Max(3, def.Up / 2.0), cz + 0.5);
            async Task View(string suffix, Vec3d at, bool floating = false)
            {
                if (floating)
                {
                    var floor = new BlockPos((int)Math.Floor(at.X), (int)Math.Floor(at.Y) - 1, (int)Math.Floor(at.Z));
                    server.SetBlocks((floor, BlockIds.Stone));
                    temporary.Add(floor);
                    await RuinsWait(() => client.World.GetBlock(floor) == BlockIds.Stone, 10);
                }
                await RuinsStand(s, at);
                RuinsAim(s, at, floating ? new Vec3d(cx + 0.5, g + 1, cz + 0.5) : look);
                await RuinsSettle(s);
                Shot($"ruinen_{def.Key}_{suffix}");
            }

            double ground = g + 1.01;
            await View("vorn", new Vec3d(cx + 0.5, ground, cz + 0.5 + d));
            await View("seite", new Vec3d(cx + 0.5 + d, ground, cz + 0.5));
            if (!fewer) await View("hinten", new Vec3d(cx + 0.5, ground, cz + 0.5 - d));
            await View("oben", new Vec3d(cx + 0.5, g + def.Up + 10.01, cz + 0.5 + d * 0.6), floating: true);

            // von innen: in der Mitte (oder an einer Spawn-Stelle), mit der Fackel in der Hand
            var heart = build.Markers.FirstOrDefault(m => m.Kind == MarkerKind.Center);
            if (heart == default) heart = build.Markers.FirstOrDefault(m => m.Kind == MarkerKind.Spawn);
            if (heart == default) Note($"Ruinen {name}: keine Markierung, kein Bild von innen");
            else if (RuinsFindStand(client, heart.Pos, 4) is not { } inside) Note($"Ruinen {name}: kein freier Platz in der Mitte, kein Bild von innen");
            else
            {
                var at = new Vec3d(inside.X + 0.5, inside.Y, inside.Z + 0.5);
                client.SelectSlot(0);
                await RuinsStand(s, at);
                if (build.Chests.Count > 0 && (build.Chests[0].Pos.Center - at).Length < 14) RuinsAim(s, at, build.Chests[0].Pos.Center);
                else
                {
                    var (dx, dz) = new[] { (0, -1), (1, 0), (0, 1), (-1, 0) }.OrderByDescending(v => RuinsFree(client, inside, v.Item1, v.Item2)).First();
                    RuinsAim(s, at, new Vec3d(at.X + dx * 10, at.Y + 1.6, at.Z + dz * 10));
                }
                await RuinsSettle(s);
                Shot($"ruinen_{def.Key}_innen");
                client.SelectSlot(8);
            }

            // die alte Truhe: öffnen, gefüllt, danach eine gewöhnliche Truhe
            if (build.Chests.Count > 0)
            {
                var chest = build.Chests[0];
                var beside = RuinsFindStand(client, chest.Pos, 3, p => Math.Abs(p.X - chest.Pos.X) + Math.Abs(p.Z - chest.Pos.Z) is >= 1 and <= 3);
                if (beside is null) Note($"Ruinen {name}: kein Platz neben der Truhe bei {chest.Pos}");
                else
                {
                    var at = new Vec3d(beside.Value.X + 0.5, beside.Value.Y, beside.Value.Z + 0.5);
                    client.SelectSlot(8);
                    await RuinsStand(s, at);
                    RuinsAim(s, at, chest.Pos.Center);
                    await Seconds(0.3);
                    client.UseBlock(chest.Pos);
                    if (!await RuinsWait(() => client.Container is { Kind: ContainerKind.Chest }, 5)) Fail($"Ruinen {name}: die alte Truhe bei {chest.Pos} ließ sich nicht öffnen");
                    else
                    {
                        var slots = client.Container!.Slots;
                        if (!slots.Any(x => !x.IsEmpty)) Fail($"Ruinen {name}: die alte Truhe bei {chest.Pos} war beim Öffnen leer");
                        else Note($"Ruinen {name}: alte Truhe gefüllt mit {string.Join(", ", slots.Where(x => !x.IsEmpty).Take(6).Select(x => $"{x.Count} {ItemRegistry.Get(x.Id).Name}"))}{(slots.Count(x => !x.IsEmpty) > 6 ? ", …" : "")}");
                        await RuinsWait(() => s.InventoryScreen.IsOpen, 3);
                        await Seconds(0.6);
                        Shot($"ruinen_{def.Key}_truhe");
                        if (!await RuinsWait(() => client.World.GetBlock(chest.Pos) == BlockIds.Chest, 3))
                            Fail($"Ruinen {name}: die geöffnete alte Truhe ist keine gewöhnliche Truhe geworden (Block {client.World.GetBlock(chest.Pos)})");
                        s.SetInventoryOpen(false);
                        await Seconds(0.3);
                    }
                }
            }

            // alte Gleise: mit der Fackel davor, sie liegen im Stollen unter der Erde
            var rails = build.Blocks.Where(b => Wrecks.Is(b.Value, WreckKind.Rail)).Select(b => b.Key).OrderByDescending(p => p.Z).ToList();
            if (rails.Count > 0 && RuinsFindStand(client, rails[0].Offset(0, 1, 1), 2) is { } before)
            {
                var at = new Vec3d(before.X + 0.5, before.Y, before.Z + 0.5);
                client.SelectSlot(0);
                await RuinsStand(s, at);
                RuinsAim(s, at, rails[^1].Center);
                await RuinsSettle(s);
                Shot($"ruinen_{def.Key}_gleise");
                Note($"Ruinen {name}: {rails.Count} alte Gleise");
            }
        }

        // räumen: auf festen Boden zurück, dann Bau und Standblöcke weg (Boden wird Gras, was darunter lag Erde)
        client.SelectSlot(8);
        await RuinsStand(s, new Vec3d(cx + 0.5, g + 1.01, cz + 0.5 + half - 1));
        var clear = build.Blocks.Keys.Select(p => (p, p.Y > g ? BlockIds.Air : p.Y == g ? BlockIds.Grass : BlockIds.Dirt)).ToList();
        clear.AddRange(temporary.Select(p => (p, BlockIds.Air)));
        server.SetBlocks([.. clear]);
        client.SendChat("/heilen");
        await Seconds(0.5);
    }

    /// <summary>
    /// Echte Erzeugung: Bauwerke, die die Welt selbst im Abstand von 400 bis 600 Blöcken zum Start geplant hat (die nächsten, zwei verschiedene
    /// Arten wenn möglich); der Spieler steht auf einem Block in der Höhe der Mitte des Bauwerks und schaut es an. Gibt es keines, bleibt es bei der Notiz.
    /// </summary>
    /// <summary>Bauwerke der echten Welterzeugung: bis zu fünf verschiedene Arten (aus allen Epochen), im Gelände mit Bäumen, bei Tag.</summary>
    private async Task RuinsRealLook(GameSession s)
    {
        var client = s.Client;
        var home = s.Player.WorldPosition;
        s.SetInventoryOpen(false);
        client.SendChat("/heilen");
        client.SendChat("/wetter klar");
        client.SendChat("/zeit 12");
        await Seconds(0.5);
        await RuinsReal(s, home);
        client.SelectSlot(8);
    }

    private async Task RuinsReal(GameSession s, Vec3d home)
    {
        var server = s.Server!;
        var client = s.Client;
        var gen = server.Generator;
        double mid = WorldConstants.WorldCenter;
        int cell = StructureGrid.CellSize, lo = (int)((mid - 1800) / cell), hi = (int)((mid + 1800) / cell);
        var nearest = new Dictionary<string, (StructurePlan Plan, double Distance)>();
        for (int cz = lo; cz <= hi; cz++)
        for (int cx = lo; cx <= hi; cx++)
        {
            if (gen.Structures.PlanOfCell(cx, cz) is not { } plan) continue;
            double distance = Math.Sqrt((plan.X - mid) * (plan.X - mid) + (plan.Z - mid) * (plan.Z - mid));
            if (!nearest.TryGetValue(plan.Def.Key, out var have) || distance < have.Distance) nearest[plan.Def.Key] = (plan, distance);
        }
        // von jeder Art die nächste, dann fünf über die Epochen verteilt
        var all = nearest.Values.OrderBy(v => v.Plan.Def.Epoch).ThenBy(v => v.Distance).ToList();
        var pick = new List<(StructurePlan Plan, double Distance, double FromHome)>();
        for (int i = 0; i < Math.Min(5, all.Count); i++)
        {
            var v = all[all.Count <= 5 ? i : i * (all.Count - 1) / 4];
            pick.Add((v.Plan, v.Distance, 0));
        }
        if (pick.Count == 0)
        {
            Note("Ruinen, echte Erzeugung: die Welt hat im Umkreis von 1800 Blöcken kein Bauwerk geplant");
            return;
        }

        var used = new HashSet<string>();
        foreach (var (plan, distance, _) in pick)
        {
            var def = plan.Def;
            string name = $"{def.Name} ({def.Key})", shot = "ruinen_echt_" + def.Key;
            if (!used.Add(shot)) shot += "_2";
            Note($"Ruinen, echte Erzeugung: {name} bei {plan.X - mid:+0;-0}, {plan.Z - mid:+0;-0} vom Start (Abstand {distance:0}), Drehung {plan.Rotation}");

            // erst auf den natürlichen Boden südlich davon (damit die Chunks erzeugt werden), dann auf einen Block in halber Höhe
            int dist = def.Radius + 14, z = plan.Z + dist;
            await RuinsStand(s, new Vec3d(plan.X + 0.5, gen.SurfaceHeight(plan.X, z) + 1.01, z + 0.5));
            var solid = plan.Build().Blocks.Where(b => b.Value != BlockIds.Air).Select(b => (Pos: b.Key, Id: b.Value)).ToList();
            var check = solid.Count == 0 ? [] : new[] { solid[0], solid[solid.Count / 2], solid[^1] };
            if (!await RuinsWait(() => check.All(c => client.World.GetBlock(c.Pos) == c.Id), 30))
            {
                Fail($"Ruinen, echte Erzeugung: {name} kam nach 30 s nicht im Spiel an");
                continue;
            }
            // erst vom Boden aus (Augenhöhe, mitten ins Bauwerk gezielt), dann von einem Block darüber
            RuinsAim(s, new Vec3d(plan.X + 0.5, gen.SurfaceHeight(plan.X, z) + 1.01, z + 0.5), new Vec3d(plan.X + 0.5, plan.GroundY + Math.Max(3, def.Up / 3.0), plan.Z + 0.5));
            await RuinsSettle(s);
            Shot(shot + "_boden");
            var floor = new BlockPos(plan.X, plan.GroundY + def.Up + 6, z + 8);
            server.SetBlocks((floor, BlockIds.Stone));
            await RuinsWait(() => client.World.GetBlock(floor) == BlockIds.Stone, 10);
            var at = new Vec3d(floor.X + 0.5, floor.Y + 1.01, floor.Z + 0.5);
            await RuinsStand(s, at);
            RuinsAim(s, at, new Vec3d(plan.X + 0.5, plan.GroundY + Math.Max(3, def.Up / 2.0), plan.Z + 0.5));
            await RuinsSettle(s);
            Shot(shot);
            await RuinsStand(s, new Vec3d(plan.X + 0.5, gen.SurfaceHeight(plan.X, z) + 1.01, z + 0.5));
            server.SetBlocks((floor, BlockIds.Air));
            await Seconds(0.3);
        }

        // zurück zum Start
        await RuinsStand(s, home);
        client.SendChat("/heilen");
    }

    // ---------------- Hilfen ----------------

    /// <summary>Wartet, bis die Bedingung gilt; gibt zurück, ob sie in der Zeit galt (anders als <c>Until</c> bricht das den Lauf nicht ab).</summary>
    private async Task<bool> RuinsWait(Func<bool> condition, double seconds)
    {
        var end = DateTime.UtcNow.AddSeconds(seconds);
        while (!condition())
        {
            if (DateTime.UtcNow > end) return false;
            await Frame();
        }
        return true;
    }

    /// <summary>Den Spieler per Befehl an eine Stelle setzen (auch weit weg) und warten, bis er da ist und der Chunk gezeichnet wird.</summary>
    private async Task RuinsStand(GameSession s, Vec3d at)
    {
        s.Client.SendChat(FormattableString.Invariant($"/tp {at.X} {at.Y} {at.Z}"));
        if (!await RuinsWait(() => (s.Player.WorldPosition - at).Length < 2.5, 8)) Note($"Ruinen: der Spieler kam nicht bei {at} an (ist bei {s.Player.WorldPosition})");
        var chunk = at.ToBlockPos().Chunk;
        await RuinsWait(() => s.Renderer.IsMeshed(chunk) || s.Client.World.HasChunk(chunk) && s.Renderer.DirtyCount == 0, 30);
        await Seconds(0.2);
    }

    /// <summary>Blickrichtung von <paramref name="from"/> (Füße) auf einen Punkt (Augenhöhe 1,62 wie in <c>LookFrom</c>).</summary>
    private static void RuinsAim(GameSession s, Vec3d from, Vec3d to)
    {
        double x = to.X - from.X, y = to.Y - (from.Y + 1.62), z = to.Z - from.Z;
        s.Player.Body.Yaw = Math.Atan2(-x, -z);
        s.Player.Body.Pitch = Math.Atan2(y, Math.Sqrt(x * x + z * z));
    }

    /// <summary>Warten, bis die Chunks gezeichnet sind (höchstens 8 s) und noch einen Augenblick, damit Fackellicht und Schatten da sind.</summary>
    private async Task RuinsSettle(GameSession s)
    {
        await RuinsWait(() => s.Renderer.DirtyCount == 0, 8);
        await Seconds(0.7);
    }

    /// <summary>
    /// Was der Platz für ein Bauwerk ändern muss, damit er eben ist: bis <paramref name="up"/> Blöcke über dem Boden nur Luft, der Boden selbst Gras,
    /// darunter bis <paramref name="down"/> Blöcke keine Löcher (Erde). Nur was anders ist, steht in der Liste.
    /// </summary>
    private static List<(BlockPos, ushort)> RuinsPlatform(GameClient client, int cx, int cz, int half, int ground, int down, int up)
    {
        var changes = new List<(BlockPos, ushort)>();
        for (int z = cz - half; z <= cz + half; z++)
        for (int x = cx - half; x <= cx + half; x++)
        {
            for (int y = ground + 1; y <= ground + up; y++)
                if (client.World.GetBlock(new BlockPos(x, y, z)) != BlockIds.Air) changes.Add((new BlockPos(x, y, z), BlockIds.Air));
            if (client.World.GetBlock(new BlockPos(x, ground, z)) != BlockIds.Grass) changes.Add((new BlockPos(x, ground, z), BlockIds.Grass));
            for (int y = ground - 1; y >= ground - down; y--)
                if (!BlockRegistry.IsSolid(client.World.GetBlock(new BlockPos(x, y, z)))) changes.Add((new BlockPos(x, y, z), BlockIds.Dirt));
        }
        return changes;
    }

    /// <summary>Kann man hier stehen: Platz für Füße und Kopf, Boden darunter?</summary>
    private static bool RuinsStandable(GameClient client, BlockPos p) =>
        !BlockRegistry.IsSolid(client.World.GetBlock(p)) && !BlockRegistry.IsSolid(client.World.GetBlock(p.Offset(0, 1, 0)))
        && BlockRegistry.IsSolid(client.World.GetBlock(p.Offset(0, -1, 0)));

    /// <summary>Der nächste Standplatz um eine Stelle (bis <paramref name="radius"/> Blöcke seitlich, drei Blöcke hoch und tief), oder nichts.</summary>
    private static BlockPos? RuinsFindStand(GameClient client, BlockPos near, int radius, Func<BlockPos, bool>? ok = null)
    {
        BlockPos? best = null;
        double bestDistance = double.MaxValue;
        for (int dy = -3; dy <= 3; dy++)
        for (int dz = -radius; dz <= radius; dz++)
        for (int dx = -radius; dx <= radius; dx++)
        {
            var p = near.Offset(dx, dy, dz);
            if (!RuinsStandable(client, p) || ok is not null && !ok(p)) continue;
            double distance = dx * dx + dz * dz + dy * dy * 4;
            if (distance < bestDistance) { bestDistance = distance; best = p; }
        }
        return best;
    }

    /// <summary>Wie viele Blöcke man von hier in diese Richtung (in Augenhöhe) sehen kann, höchstens 20.</summary>
    private static int RuinsFree(GameClient client, BlockPos from, int dx, int dz)
    {
        int n = 0;
        while (n < 20 && !BlockRegistry.IsSolid(client.World.GetBlock(from.Offset(dx * (n + 1), 1, dz * (n + 1))))) n++;
        return n;
    }
}
