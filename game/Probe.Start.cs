using System;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Umbau Schritt 1 im Probelauf: Feuerstein klopfen, Ton formen, Waschpfanne, dann ein Rundgang zu Fluss, Sumpf und Kupferbrocken.</summary>
public partial class Probe
{
    private async Task StartWithoutPickaxe(GameSession s)
    {
        var server = s.Server!;
        await ClearHotbar(s);
        s.Client.SendChat("/gib feuerstein 3");
        s.Client.SendChat("/gib clay_ball 40");
        s.Client.SendChat("/gib wash_pan 1");
        await Until(() => s.Client.Inventory.CountOf(ItemIds.WashPan) == 1 && s.Client.Inventory.CountOf(ItemIds.ClayBall) == 40, 3, "Feuerstein, Ton und Pfanne bekommen");
        int Slot(ushort id) => Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == id);

        // Unterlage aus Granit vor dem Spieler
        var feet = s.Player.WorldPosition.ToBlockPos();
        var ground = feet.Offset(0, -1, -2);
        server.SetBlocks((ground, BlockIds.Granite), (ground.Offset(0, 1, 0), BlockIds.Air), (ground.Offset(0, 2, 0), BlockIds.Air));
        await Until(() => s.Client.World.GetBlock(ground) == BlockIds.Granite, 3, "Granit liegt");
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.6;

        // Feuerstein klopfen: Werkstück oben auf den Granit legen, Vorlage wählen, in der Welt Würfel abschlagen
        var spot = ground.Offset(0, 1, 0);
        Workpiece? Piece() => s.Client.Workpieces.TryGetValue(spot, out var w) ? w : null;
        s.Client.SelectSlot(Slot(ItemIds.Flint));
        await Seconds(0.1);
        s.Client.UseBlock(ground);
        await Until(() => s.WorkScreen.IsOpen && Piece() is { Kind: WorkKind.Knapping, Recipe: -1 } && s.Client.World.GetBlock(spot) == BlockIds.WorkSpot, 3,
            "Feuerstein liegt am Boden, Vorlagen offen");
        await Seconds(0.5);
        Shot("47_klopfen_vorlagen");
        var axe = Workpieces.Making(ItemRegistry.Head(FlintHead.Axe)).Single();
        s.WorkScreen.Choose(axe.Id);
        await Until(() => Piece()?.Recipe == axe.Id && !s.WorkScreen.IsOpen, 3, "Beilkopf gewählt");
        var start = Piece()!;
        var extra = Enumerable.Range(0, 256).Select(i => (X: i % 16, Y: i / 16)).Where(c => start.At(c.X, c.Y, 0) && !axe.At(c.X, c.Y, 0)).ToList();
        // ein echter Klick: auf den ersten überzähligen Würfel zielen
        var first = extra[0];
        await AimAt(s, spot, first.X + 0.5, 1, first.Y + 0.5);
        Note($"Ziel am Werkstück: {s.Player.WorkTarget?.ToString() ?? $"keines; Blick trifft {(s.Player.Target is { } seen ? $"{BlockRegistry.Get(s.Client.World.GetBlock(seen.Block)).Name} bei {seen.Block}" : "nichts")}, Lebewesen {s.Player.TargetCreature}, Werkstück bei {spot} ({BlockRegistry.Get(s.Client.World.GetBlock(spot)).Name}), Auge {s.Player.Body.Eye}"}");
        s.Player.WorkClick(right: false);
        await Until(() => Piece() is { } p && !p.At(first.X, first.Y, 0), 3, "Linksklick in der Welt schlägt den anvisierten Würfel ab");
        foreach (var c in extra.Skip(1).Take(extra.Count / 2)) s.Client.WorkAction(spot, WorkActionKind.Remove, c.X, c.Y, 0, 1);
        await Seconds(0.4);
        await AimAt(s, spot, 8, 1, 8);
        await Seconds(0.3);
        Note($"Klopfen: {Piece()?.Wrong()} von {extra.Count} Würfeln noch wegzuschlagen");
        Shot("48_klopfen");
        foreach (var c in extra.Skip(1 + extra.Count / 2)) s.Client.WorkAction(spot, WorkActionKind.Remove, c.X, c.Y, 0, 1);
        await Until(() => Piece() is null && s.Client.World.GetBlock(spot) == BlockIds.Air && s.Client.Inventory.CountOf(ItemRegistry.Head(FlintHead.Axe)) == 1, 4,
            "Beilkopf geklopft, Werkstück weg");

        // Ton formen: Vorratsgefäß, Schicht für Schicht am Boden
        s.Client.SelectSlot(Slot(ItemIds.ClayBall));
        await Seconds(0.1);
        s.Client.UseBlock(ground);
        await Until(() => s.WorkScreen.IsOpen && Piece() is { Kind: WorkKind.Clay }, 3, "Ton liegt am Boden, Vorlagen offen");
        var vessel = Workpieces.Making(ItemIds.RawVessel).Single();
        s.WorkScreen.Choose(vessel.Id);
        await Until(() => Piece()?.Recipe == vessel.Id, 3, "Gefäß gewählt");
        for (int y = 0; y < 16; y++)
        for (int x = 0; x < 16; x++)
            if (vessel.At(x, y, 0)) s.Client.WorkAction(spot, WorkActionKind.Add, x, y, 0, 1);
        for (int i = 0; i < 64; i++) s.Client.WorkAction(spot, WorkActionKind.CopyLayer, c: 1); // je Klick höchstens 4 Würfel
        for (int y = 0; y < 16; y++)
        for (int x = 0; x < 16; x++)
            if (vessel.At(x, y, 0) && !vessel.At(x, y, 1)) s.Client.WorkAction(spot, WorkActionKind.Remove, x, y, 1, 1);
        for (int y = 0; y < 16; y += 2)
        for (int x = 0; x < 16; x++)
            if (vessel.At(x, y, 2)) s.Client.WorkAction(spot, WorkActionKind.Add, x, y, 2, 1);
        s.Client.WorkAction(spot, WorkActionKind.Add, 7, 7, 2, 1); // ein Würfel zu viel: rot
        await Until(() => Piece() is { } p && p.At(7, 7, 2) && p.CurrentLayer() == 2, 3, "zwei Schichten geformt");
        // ein echter Klick: auf einen Würfel schauen, der in der dritten Schicht noch fehlt
        var (ax, ay) = Enumerable.Range(0, 256).Select(i => (X: i % 16, Y: i / 16)).First(c => c.Y % 2 == 1 && vessel.At(c.X, c.Y, 2) && vessel.At(c.X, c.Y, 1));
        s.Player.ClayMode = WorkMode.ClayOne;
        await AimAt(s, spot, ax + 0.5, 3, ay + 0.5);
        Note($"Ziel am Ton: {s.Player.WorkTarget}");
        s.Player.WorkClick(right: true);
        await Until(() => Piece() is { } p && p.At(ax, ay, 2), 3, "Rechtsklick setzt Ton, wohin man schaut");
        await AimAt(s, spot, 8, 2, 8);
        await Seconds(0.4);
        Note($"Formen: noch {Piece()?.Wrong()} Würfel falsch, Schicht {Piece()!.CurrentLayer() + 1}");
        Shot("49_ton_formen");
        s.Client.WorkAction(spot, WorkActionKind.Remove, 7, 7, 2, 1);
        for (int l = 2; l < vessel.Layers; l++)
        for (int y = 0; y < 16; y++)
        for (int x = 0; x < 16; x++)
            if (vessel.At(x, y, l)) s.Client.WorkAction(spot, WorkActionKind.Add, x, y, l, 1);
        await Until(() => Piece() is null && s.Client.Inventory.CountOf(ItemIds.RawVessel) == 1, 4, "Gefäß geformt");
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = -0.6;

        // Waschpfanne: Sand aufnehmen, im Wasser auswaschen
        server.SetBlocks((ground, BlockIds.Sand));
        await Until(() => s.Client.World.GetBlock(ground) == BlockIds.Sand, 3, "Sand liegt");
        s.Client.SelectSlot(Slot(ItemIds.WashPan));
        await Seconds(0.1);
        s.Client.UseBlock(ground);
        await Until(() => s.Client.Inventory.CountOf(ItemIds.WashPanSand) == 1, 3, "Pfanne mit Sand gefüllt");
        server.SetBlocks((feet, BlockIds.Water));
        await Until(() => s.Client.World.GetBlock(feet) == BlockIds.Water, 3, "Wasser an den Füßen");
        s.Player.Body.Pitch = -0.9;
        ushort[] finds = [.. Panning.Table.Select(t => t.Item)];
        var before = finds.Select(id => s.Client.Inventory.CountOf(id)).ToArray();
        s.Client.Pan(false);
        await Seconds(1.0);
        Shot("50_waschpfanne");
        await Seconds(Panning.Seconds - 0.8);
        s.Client.Pan(true);
        // Vintage-Treue 7, Teil 2: ein Durchgang, danach ist noch Sand für sieben weitere in der Pfanne
        await Until(() => Array.Find(s.Client.Inventory.Snapshot(), x => x.Id == ItemIds.WashPanSand) is { Data: 1 }, 3, "ein Durchgang ausgewaschen");
        var got = finds.Select((id, i) => (Name: ItemRegistry.Get(id).Name, N: s.Client.Inventory.CountOf(id) - before[i])).Where(f => f.N > 0).ToList();
        Note($"Waschpfanne, ein Durchgang: {(got.Count == 0 ? "nichts" : string.Join(", ", got.Select(f => $"{f.N} {f.Name}")))}; noch {Panning.Passes - 1} Durchgänge in der Pfanne");
        server.SetBlocks((feet, BlockIds.Air), (ground, BlockIds.Granite));
        await Seconds(1.0);

        // Rundgang: Fluss, Sumpf, lose Kupferbrocken über einer Lagerstätte
        var gen = server.Generator;
        var home = s.Player.WorldPosition;
        (int X, int Z)? Find(Func<int, int, bool> ok)
        {
            for (int r = 16; r < 2500; r += 16)
            for (int i = 0; i < 32; i++)
            {
                double a = i * Math.PI / 16;
                int x = feet.X + (int)(Math.Cos(a) * r), z = feet.Z + (int)(Math.Sin(a) * r);
                if (ok(x, z)) return (x, z);
            }
            return null;
        }
        async Task Visit(string what, int x, int z, double pitch, string shot, int lookX, int lookZ)
        {
            int h = gen.SurfaceHeight(x, z);
            var pos = new Vec3d(x + 0.5, Math.Max(h + 1, WorldConstants.SeaLevel + 1) + 0.01, z + 0.5);
            s.Client.SendChat(FormattableString.Invariant($"/tp {pos.X} {pos.Y} {pos.Z}"));
            s.Player.Body.Yaw = Math.Atan2(-(lookX - x), -(lookZ - z));
            s.Player.Body.Pitch = pitch;
            await Until(() => s.Renderer.IsMeshed(pos.ToBlockPos().Chunk), 25, what + " geladen");
            await Seconds(3.5);
            Shot(shot);
            var at = s.Player.WorldPosition;
            Note($"{what}: Spieler bei Höhe {at.Y:0.0} (Ziel {pos.Y:0.0}), Leben {s.Client.Stats?.Health:0.0}");
        }

        if (Find((x, z) => gen.IsRiver(x, z)) is { } river)
        {
            // ans Ufer stellen und auf den Fluss schauen
            var bank = Enumerable.Range(1, 80).SelectMany(d => new[] { (river.X + d, river.Z), (river.X - d, river.Z), (river.X, river.Z + d), (river.X, river.Z - d) })
                .FirstOrDefault(p => gen.SurfaceHeight(p.Item1, p.Item2) >= WorldConstants.SeaLevel && !gen.IsRiver(p.Item1, p.Item2));
            if (bank == default) bank = (river.X + 6, river.Z);
            Note($"Fluss bei {river.X - feet.X:+0;-0}, {river.Z - feet.Z:+0;-0} vom Start");
            await Visit("Fluss", bank.Item1, bank.Item2, -0.25, "51_fluss", river.X, river.Z);
        }
        else Fail("Kein Fluss in der Nähe gefunden");

        if (Find((x, z) => gen.IsSwamp(x, z, gen.SurfaceHeight(x, z))) is { } swamp)
        {
            Note($"Sumpf bei {swamp.X - feet.X:+0;-0}, {swamp.Z - feet.Z:+0;-0} vom Start");
            await Visit("Sumpf", swamp.X, swamp.Z, -0.3, "52_sumpf", swamp.X + 10, swamp.Z + 10);
        }
        else Fail("Kein Sumpf in der Nähe gefunden");

        var copper = gen.DepositsNear(feet.X, feet.Z, 600)
            .Where(d => d is { Kind: DepositKind.Copper, Nest: true })
            .OrderBy(d => Math.Abs(d.X - feet.X) + Math.Abs(d.Z - feet.Z)).FirstOrDefault();
        if (copper.RadiusH > 0)
        {
            await Visit("Kupferlagerstätte", copper.X + 4, copper.Z + 4, -0.75, "53_kupferbrocken", copper.X, copper.Z);
            int hints = 0;
            for (int dz = -12; dz <= 12; dz++)
            for (int dx = -12; dx <= 12; dx++)
            {
                int h = gen.SurfaceHeight(copper.X + dx, copper.Z + dz);
                if (s.Client.World.GetBlock(new BlockPos(copper.X + dx, h + 1, copper.Z + dz)) == copper.Hint) hints++;
            }
            Note($"Kupferlagerstätte {gen.SurfaceHeight(copper.X, copper.Z) - copper.Y} Blöcke tief, {copper.X - feet.X:+0;-0}, {copper.Z - feet.Z:+0;-0} vom Start: {hints} lose Kupferbrocken darüber");
            if (hints == 0) Fail("Keine losen Kupferbrocken über der Lagerstätte");
        }
        else Fail("Keine flache Kupferlagerstätte in der Nähe");

        s.Client.SendChat(FormattableString.Invariant($"/tp {home.X} {home.Y} {home.Z}"));
        s.Player.Body.Yaw = 0;
        s.Player.Body.Pitch = 0;
        await Until(() => s.Renderer.IsMeshed(home.ToBlockPos().Chunk), 25, "zurück am Start");
        await Seconds(1.0);
        Note(s.HurtLog.Count == 0 ? "Schaden im ganzen Probelauf: keiner" : "Schaden im ganzen Probelauf: " + string.Join(", ", s.HurtLog));
    }

    /// <summary>Kamera auf einen Punkt im Werkstück-Block richten (Würfelkoordinaten: x, Schicht, y in Sechzehnteln).</summary>
    private async Task AimAt(GameSession s, BlockPos block, double x, double layer, double y)
    {
        var eye = s.Player.Body.Eye;
        double dx = block.X + x / 16 - eye.X, dy = block.Y + layer / 16 - eye.Y, dz = block.Z + y / 16 - eye.Z;
        double len = Math.Sqrt(dx * dx + dy * dy + dz * dz);
        s.Player.Body.Pitch = Math.Asin(dy / len);
        s.Player.Body.Yaw = Math.Atan2(-dx, -dz);
        await Seconds(0.15);
    }
}
