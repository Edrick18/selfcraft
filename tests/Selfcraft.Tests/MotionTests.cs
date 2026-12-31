using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Umbau „Alles bewegt sich“: Feuer, Kraftanschlüsse, Hammerwerk, Maschinen und Gegenstände als bewegte Modelle.</summary>
public static class MotionTests
{
    /// <summary>Teil 2: Jeder brennende Block hat bewegtes Feuer, kein gelöschter; im Chunk-Netz stehen keine starren Flammen mehr.</summary>
    [Test]
    public static void FireIsAnimated()
    {
        ushort[] burning =
        [
            BlockIds.CampfireLit, BlockIds.CampfireEmbers, BlockIds.PitKilnLit, BlockIds.Torch, BlockIds.OilLamp, BlockIds.ForgeLit,
            BlockIds.BloomeryLit, BlockIds.SmelterLit, BlockIds.BlastHearthLit, BlockIds.SteamEngineLit, BlockIds.CementationFurnaceLit,
            BlockIds.CharcoalPitLit, BlockIds.FineryForgeLit,
        ];
        ushort[] cold =
        [
            BlockIds.Campfire, BlockIds.PitKiln, BlockIds.TorchUnlit, BlockIds.TorchBurnedOut, BlockIds.Forge, BlockIds.Bloomery,
            BlockIds.Smelter, BlockIds.BlastFurnace, BlockIds.BlastFurnaceLit, BlockIds.BlastHearth, BlockIds.FineryForge, BlockIds.SteamEngine, BlockIds.CementationFurnace, BlockIds.FirepitBuild,
        ];
        foreach (ushort id in burning)
        {
            var spots = Flames.Of(id);
            Assert.True(spots.Count > 0, $"{BlockRegistry.Get(id).Name} brennt sichtbar");
            foreach (var f in spots)
                Assert.True(f.X is >= 0 and <= 16 && f.Y is >= 0 and <= 16 && f.Z is >= 0 and <= 16 && f.Width > 0,
                    $"{BlockRegistry.Get(id).Name}: Feuer sitzt im Block");
        }
        foreach (ushort id in cold) Assert.True(!Flames.Burns(id), $"{BlockRegistry.Get(id).Name} brennt nicht");
        Assert.True(Flames.Of(BlockIds.CampfireLit)[0].Smoke && !Flames.Of(BlockIds.Torch)[0].Smoke, "Feuerstelle raucht, Fackel nicht");

        foreach (var def in BlockRegistry.All)
            if (def.Render == RenderKind.Model && Models.Block(def.Id) is { } boxes)
                Assert.True(boxes.All(b => b.Tile != BlockRegistry.TileFlame), $"{def.Name}: keine starren Flammen im Modell");
    }

    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = new();
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z));
        public bool IsLoaded(int x, int y, int z) => true;
    }

    /// <summary>
    /// Teil 3: Sägewerk, Drahtzieherei, Hochofen und Dampfmaschine in vier Richtungen mit Kraft nur von hinten; Pumpe und Greifer von
    /// oben, Förderband an den Seiten; beim Setzen dreht sich die Maschine zur Achse; die Drehrichtung passt an jeder Verbindung.
    /// </summary>
    [Test]
    public static void PowerPortsAndTurning()
    {
        Assert.Equal(BlockIds.Distributor - 1, (int)MachineFacings.Last, "neue Richtungen liegen vor dem Verteilergetriebe");
        foreach (ushort b in MachineFacings.Bases)
        for (int f = 0; f < 4; f++)
        {
            ushort id = Facings.Make(b, f);
            string name = $"{BlockRegistry.Get(b).Name} nach {Facings.Name(f)}";
            Assert.Equal(b, Facings.Base(id), $"{name}: Grundkennung");
            Assert.Equal(f, Facings.Of(id), $"{name}: Richtung");
            Assert.Equal(1 << PowerNet.FacingDir(f), PowerNet.Ports(id), $"{name}: Kraft nur von hinten");
            Assert.Equal(ContainerRules.KindOf(b), ContainerRules.KindOf(id), $"{name}: gleicher Behälter");
            Assert.Equal(BlockRegistry.Get(b).Drop, BlockRegistry.Get(id).Drop, $"{name}: gibt beim Abbauen dasselbe");
            Assert.True(Mechanics.IsMechanical(id) && PowerNet.Spins(id), $"{name}: gehört zum Kraftnetz und hat einen drehenden Stummel");
            var body = Models.Block(id);
            Assert.True(body is { Count: > 1 } && body.All(x => x.X0 >= 0 && x.X1 <= 16 && x.Y0 >= 0 && x.Y1 <= 16 && x.Z0 >= 0 && x.Z1 <= 16),
                $"{name}: Körper mit Lager im Block");
            var spin = Models.Spinning(id);
            Assert.True(spin.Count == 1 && spin[0].Dir == PowerNet.FacingDir(f), $"{name}: Stummel an der Rückseite");
            if (f > 0) Assert.True(!ItemCatalog.Listed.Any(d => d.Id == id), $"{name}: nicht in der Liste");
        }
        Assert.Equal(Facings.Make(BlockIds.SteamEngineLit, 2), MachineFacings.Make(BlockIds.SteamEngineLit, 2), "brennende Dampfmaschine mit Richtung");
        Assert.True(Mechanics.IsSource(Facings.Make(BlockIds.SteamEngineLit, 3)), "Dampfmaschine nach Westen gibt Kraft");
        Assert.Equal(0b000100, PowerNet.Ports(BlockIds.Pump), "Pumpe von oben");
        for (int f = 0; f < 4; f++)
        {
            Assert.Equal(0b000100, PowerNet.Ports(Facings.Make(BlockIds.Grabber, f)), "Greifer von oben");
            Assert.Equal(0, PowerNet.Ports(Facings.Make(BlockIds.Conveyor, f)), "Band ohne Anschluss: es läuft mit der Rolle seiner Bahn");
            Assert.Equal(f % 2 == 0 ? 0b000011 : 0b110000, PowerNet.Ports(Facings.Make(BlockIds.BeltRoller, f)), "Bandrolle: Welle seitlich, quer zur Bahn");
        }

        // Achse Ost–West östlich eines Sägewerks: nur das nach Osten gerichtete Sägewerk greift
        Assert.True(PowerNet.Links(BlockIds.Axle, 1, Facings.Make(BlockIds.Sawmill, 1)), "Rückseite an der Achse");
        Assert.True(!PowerNet.Links(BlockIds.Axle, 1, Facings.Make(BlockIds.Sawmill, 0)), "Seite des Sägewerks greift nicht");
        var w = new Blocks();
        var at = new BlockPos(10, 0, 10);
        w.Map[at.Offset(1, 0, 0)] = BlockIds.Axle;
        Assert.Equal(Facings.Make(BlockIds.Sawmill, 1), PowerNet.MachineFor(w, at, BlockIds.Sawmill, 0), "dreht sich beim Setzen zur Achse");
        Assert.Equal(Facings.Make(BlockIds.WireDrawer, 2), PowerNet.MachineFor(new Blocks(), at, BlockIds.WireDrawer, 2), "ohne Achse vom Spieler weg");

        // Strang: Dampfmaschine (Rückseite Osten) – drei Achsen – Winkelgetriebe – zwei Achsen nach Süden – Sägewerk (Rückseite Norden)
        w = new Blocks();
        w.Map[new BlockPos(0, 0, 0)] = Facings.Make(BlockIds.SteamEngineLit, 1);
        for (int x = 1; x <= 3; x++) w.Map[new BlockPos(x, 0, 0)] = BlockIds.Axle;
        w.Map[new BlockPos(4, 0, 0)] = PowerNet.Gear(1, 4);
        w.Map[new BlockPos(4, 0, 1)] = BlockIds.AxleZ;
        w.Map[new BlockPos(4, 0, 2)] = BlockIds.AxleZ;
        w.Map[new BlockPos(4, 0, 3)] = Facings.Make(BlockIds.Sawmill, 0);
        var net = PowerNet.Network(w, new BlockPos(0, 0, 0), new HashSet<BlockPos>());
        Assert.Equal(w.Map.Count, net.Count, "alles in einem Netz");
        var Sigma = CheckTurning(w, net);
        Assert.True(Sigma(new BlockPos(1, 0, 0), 0) == Sigma(new BlockPos(3, 0, 0), 0), "alle Achsen der Reihe drehen gleich");
        Assert.True(Sigma(new BlockPos(4, 0, 1), 4) == Sigma(new BlockPos(4, 0, 2), 4), "auch hinter dem Getriebe");
    }

    /// <summary>Prüft an jeder Verbindung eines Netzes, dass beide Seiten um die Pfeile ihrer Anschlüsse entgegengesetzt drehen.</summary>
    private static Func<BlockPos, int, int> CheckTurning(Blocks w, List<BlockPos> net)
    {
        var turn = PowerNet.Turning(w, net);
        int Sigma(BlockPos p, int d) => turn[p] * PowerNet.PortSign(w.GetBlock(p.X, p.Y, p.Z), d);
        foreach (var p in net)
        for (int d = 0; d < 6; d++)
        {
            ushort id = w.GetBlock(p.X, p.Y, p.Z);
            var q = PowerNet.Step(p, d);
            if (!w.Map.ContainsKey(q) || !PowerNet.Links(id, d, w.GetBlock(q.X, q.Y, q.Z))) continue;
            Assert.Equal(-Sigma(p, d), Sigma(q, PowerNet.Opposite(d)), $"Drehsinn an der Verbindung {p} → {q}");
        }
        return Sigma;
    }

    /// <summary>
    /// Teil 4: Hammerwerk neben dem Amboss in vier Richtungen; die Nockenwelle läuft quer zum Stiel und nimmt an beiden Enden Kraft an;
    /// beim Setzen dreht sich der Kopf zum Amboss; der Stiel hebt sich je Nocke und fällt schnell; die Schläge folgen der Drehzahl.
    /// </summary>
    [Test]
    public static void HelveHammer()
    {
        Assert.Equal(MachineFacings.HammerFirst, (ushort)(BlockIds.Distributor + 1), "Hammerwerk-Richtungen nach dem Verteilergetriebe");
        Assert.Equal(MachineFacings.BellowsFirst, (ushort)(MachineFacings.HammerFirst + 3), "danach die Blasebalg-Richtungen (Teil 5)");
        var at = new BlockPos(5, 0, 5);
        for (int f = 0; f < 4; f++)
        {
            ushort id = Facings.Make(BlockIds.TripHammer, f);
            string name = $"Hammerwerk nach {Facings.Name(f)}";
            Assert.True(PowerNet.IsHammer(id) && !PowerNet.BackDriven(id) && Facings.Of(id) == f, $"{name}: Richtung");
            int shaft = PowerNet.HammerShaftDir(id);
            Assert.True(PowerNet.AxisOf(shaft) != PowerNet.AxisOf(PowerNet.FacingDir(f)) && PowerNet.AxisOf(shaft) != 1, $"{name}: Welle quer zum Stiel");
            Assert.Equal(3 << shaft, PowerNet.Ports(id), $"{name}: Kraft an beiden Enden der Welle");
            Assert.Equal(PowerNet.Step(at, PowerNet.FacingDir(f)), PowerNet.HammerAnvil(at, id), $"{name}: Amboss vor dem Kopf");
            Assert.Equal(ContainerRules.KindOf(BlockIds.TripHammer), ContainerRules.KindOf(id), $"{name}: gleicher Behälter");
            Assert.Equal(BlockIds.TripHammer, BlockRegistry.Get(id).Drop, $"{name}: gibt das Hammerwerk");
            var spin = Models.Spinning(id);
            Assert.True(spin.Count == 1 && spin[0].Dir == shaft, $"{name}: Nockenwelle dreht");
            var frame = Models.Block(id);
            Assert.True(frame is { Count: > 3 } && frame.All(x => x.X0 >= 0 && x.X1 <= 16 && x.Y0 >= 0 && x.Y1 <= 16 && x.Z0 >= 0 && x.Z1 <= 16) && frame.Min(x => x.Y0) == 0,
                $"{name}: Gestell im Block");
            if (f > 0) Assert.True(!ItemCatalog.Listed.Any(d => d.Id == id), $"{name}: nicht in der Liste");
            var w = new Blocks();
            w.Map[PowerNet.Step(at, PowerNet.FacingDir(f))] = BlockIds.BronzeAnvil;
            Assert.Equal(id, PowerNet.HammerFor(w, at, (f + 1) & 3), $"{name}: dreht sich beim Setzen zum Amboss");
        }
        Assert.Equal(Facings.Make(BlockIds.TripHammer, 2), PowerNet.HammerFor(new Blocks(), at, 2), "ohne Amboss vom Spieler weg");

        // Stiel: Kopf liegt knapp über der Ambossbahn mitten über dem Amboss, Drehbolzen hinten
        var head = Models.Helve.MinBy(b => b.Y0); // die Schlagfläche, der tiefste Teil
        Assert.True(head.Y0 + 8 == Models.HelveHeadBottom && Models.HelveHeadBottom > Anvils.Top && head.Z0 < 16 && head.Z1 > 16,
            "Kopf über der Mitte des Ambosses, knapp über der Bahn");
        // Amboss-Umbau, Teil G: sieht aus wie ein Schwanzhammer
        var helm = Models.Helve.MaxBy(b => b.Z1 - b.Z0);
        Assert.True(helm.X1 - helm.X0 >= 4 && head.Y0 <= helm.Y0 - 2, "dicker Stiel, der Kopf hängt darunter");
        Assert.True(Models.Helve.Where(b => b.Z1 > 16).All(b => b.X1 - b.X0 <= 7), "Kopf schmaler als der Amboss");
        Assert.True(Models.HammerHead.Max(b => b.Y1) > 16 && Models.Driven(BlockIds.TripHammer) is [_, { Kind: DriveKind.Fixed } top]
                    && Drive.Value(top, 1.7f) == 0, "Säulen und Prellbalken stehen still über dem Block");
        Assert.True(Models.HelvePivot.Z < 0 && Models.Helve.Max(b => b.Z1) > 16, "Drehbolzen hinten, Stiel reicht über den Amboss");

        // Teil G: der Kopf fällt, bis er aufliegt: auf der leeren Bahn tiefer als auf einem Stück, auf einem hohen gar nicht
        var voxels = new byte[AnvilWork.Count];
        float empty = Models.HelveDrop(voxels);
        voxels[AnvilWork.Index(8, 8, 0)] = AnvilWork.Metal;
        float sheet = Models.HelveDrop(voxels);
        voxels[AnvilWork.Index(8, 8, 3)] = AnvilWork.Metal;
        Assert.True(empty > sheet && sheet > 0 && Models.HelveDrop(voxels) == 0 && Models.HelveDrop([]) == empty, $"Aufliegen ({empty:0.0}°, {sheet:0.0}°)");
        float gapPixels = MathF.Sin(empty * MathF.PI / 180) * (16 - Models.HelvePivot.Z);
        Assert.True(MathF.Abs(gapPixels - (Models.HelveHeadBottom - Anvils.Top)) < 0.1f, $"und zwar genau bis auf die Bahn ({gapPixels:0.00} Pixel)");

        // Bewegung: je Nocke einmal heben und fallen
        float period = 2 * MathF.PI / HelveMotion.Cams;
        Assert.True(HelveMotion.Lift(0) == 0 && HelveMotion.Lift(period) < 0.01f, "liegt zu Beginn jeder Nocke auf");
        float last = -1;
        for (int i = 0; i < 20; i++)
        {
            float lift = HelveMotion.Lift(period * HelveMotion.RiseShare * i / 20);
            Assert.True(lift > last, "hebt sich gleichmäßig");
            last = lift;
        }
        Assert.True(HelveMotion.Lift(period * (HelveMotion.RiseShare - 0.01f)) > 0.95f, "fast ganz oben, bevor die Nocke abgleitet");
        Assert.True(HelveMotion.Lift(period * (HelveMotion.RiseShare + HelveMotion.FallShare + 0.01f)) == 0, "schnell gefallen");
        Assert.True(MathF.Abs(HelveMotion.Tilt(period * (HelveMotion.RiseShare - 0.001f)) - HelveMotion.MaxTilt) < 0.1f, "größter Ausschlag");
        // Amboss-Umbau, Teil G: die Schlagzahl springt genau beim Aufschlag, auch über den Umbruch nach zwei Umdrehungen
        float land = period * (HelveMotion.RiseShare + HelveMotion.FallShare);
        int jumps = 0, was = HelveMotion.Beat(0);
        for (float angle = 0; angle < MathF.PI * 8; angle += 0.01f)
        {
            int now = HelveMotion.Beat(angle % (MathF.PI * 4));
            if (now == was) continue;
            float over = (angle - land) % period;
            Assert.True(over >= -0.001f && over < 0.02f && HelveMotion.Lift(angle) == 0, "Schlagzahl springt, wenn der Kopf aufschlägt");
            was = now;
            jumps++;
        }
        Assert.Equal(16, jumps, "vier Schläge je Umdrehung");

        double steam = HelveMotion.StrikesPerSecond(PowerNet.SteamSpin);
        Assert.True(steam is > 1.4 and < 1.6, $"an der Dampfmaschine rund 1,5 Schläge je Sekunde ({steam:0.00})");
        Assert.True(System.Math.Abs(HelveMotion.StrikesPerSecond(2 * PowerNet.SteamSpin) - 2 * steam) < 1e-9 && HelveMotion.StrikesPerSecond(0) == 0,
            "doppelte Drehzahl, doppelt so viele Schläge; steht die Welle, schlägt nichts");

        // Zwei Hammerwerke an einer Welle (wie die Knebel in Vintage Story): ein Netz, Drehsinn passt
        var net = new Blocks();
        net.Map[new BlockPos(0, 0, 0)] = Facings.Make(BlockIds.SteamEngineLit, 3);
        net.Map[new BlockPos(-1, 0, 0)] = BlockIds.Axle;
        net.Map[new BlockPos(-2, 0, 0)] = BlockIds.TripHammer;
        net.Map[new BlockPos(-3, 0, 0)] = Facings.Make(BlockIds.TripHammer, 2);
        var nodes = PowerNet.Network(net, new BlockPos(0, 0, 0), new HashSet<BlockPos>());
        Assert.Equal(4, nodes.Count, "beide Hammerwerke an der Welle");
        CheckTurning(net, nodes);
    }

    /// <summary>
    /// Teil 5: Jede Maschine ist ein Modell in ihrer Richtung und hat Teile, die von der Welle bewegt werden (Sägeblatt, Trommel, Kolben,
    /// Schwungrad, Rollen, Greifarm, Blasebalg). Bei jeder Stellung bleiben sie im Block; Kolben gleiten hin und zurück, Spins drehen voll.
    /// </summary>
    [Test]
    public static void MachinesMove()
    {
        ushort[] facing = [BlockIds.Sawmill, BlockIds.WireDrawer, BlockIds.SteamEngine, BlockIds.SteamEngineLit, BlockIds.Conveyor, BlockIds.BeltRoller, BlockIds.Grabber];
        foreach (ushort b in facing)
        for (int f = 0; f < 4; f++)
        {
            ushort id = Facings.Make(b, f);
            string name = $"{BlockRegistry.Get(b).Name} nach {Facings.Name(f)}";
            Assert.Equal(RenderKind.Model, BlockRegistry.Get(id).Render, $"{name}: Modell");
            var body = Models.Block(id);
            Assert.True(body is { Count: > 2 } && body.All(BoxInside), $"{name}: Gehäuse im Block, auch schräge Teile (Teil 7: Lay dreht den Drehpunkt mit)");
            var parts = Models.Driven(id);
            Assert.True(parts.Count > 0, $"{name}: bewegte Teile");
            foreach (var part in parts)
            {
                Assert.Equal(PowerNet.FacingDir(Facings.Of(id)), part.Dir, $"{name}: Teil mit der Maschine gedreht");
                for (int k = 0; k < 16; k++)
                    Assert.True(Inside(part, k * MathF.PI / 4), $"{name}: Teil bleibt im Block (Stellung {k})");
            }
        }
        // Blasebalg: vier Richtungen (358–360 fest, danach folgen seit Hochofen-Weg B weitere Blöcke), Düse zum Feuer, atmet mit
        Assert.True(Enumerable.Range(1, 3).All(f => BlockRegistry.Get((ushort)(MachineFacings.BellowsFirst + f - 1)).Key == $"bellows_{f}"),
            "Blasebalg-Richtungen auf 358–360");
        var spot = new BlockPos(5, 0, 5);
        for (int f = 0; f < 4; f++)
        {
            ushort id = Facings.Make(BlockIds.Bellows, f);
            string name = $"Blasebalg nach {Facings.Name(f)}";
            Assert.True(Facings.Base(id) == BlockIds.Bellows && Facings.Of(id) == f && BlockRegistry.Get(id).Drop == BlockIds.Bellows, $"{name}: Richtung, gibt den Blasebalg");
            Assert.True(!PowerNet.BackDriven(id) && !Mechanics.IsMechanical(id), $"{name}: ohne Kraftanschluss");
            Assert.True(Models.Driven(id) is [{ Kind: DriveKind.Breathe } lidPart] && lidPart.Dir == PowerNet.FacingDir(f), $"{name}: Deckel mit gedreht");
            var (dx, _, dz) = PowerNet.Dirs[PowerNet.FacingDir(f)];
            var nozzle = Models.Block(id)!.MaxBy(b => (b.X0 + b.X1 - 16) * dx + (b.Z0 + b.Z1 - 16) * dz); // das vorderste Teil
            Assert.True((nozzle.X0 + nozzle.X1) / 2 - 8 is var nx && (nozzle.Z0 + nozzle.Z1) / 2 - 8 is var nz && nx * dx + nz * dz > 5, $"{name}: Düse vorn");
            var w = new Blocks();
            w.Map[PowerNet.Step(spot, PowerNet.FacingDir(f))] = BlockIds.Forge;
            Assert.Equal(id, PowerNet.BellowsFor(w, spot, (f + 2) & 3), $"{name}: Düse beim Setzen zur Esse");
            if (f > 0) Assert.True(!ItemCatalog.Listed.Any(d => d.Id == id), $"{name}: nicht in der Liste");
        }
        for (int f = 0; f < 4; f++)
        {
            Assert.True(Models.Block(Facings.Make(BlockIds.Chute, f))!.All(BoxInside), $"Rutsche nach {Facings.Name(f)}: schräger Boden im Block");
            // Schritt 6: der Boden im Bild liegt dort, wo der Server die Gegenstände rutschen lässt (Chutes.Floor), hinten hoch, vorn tief
            var floor = Models.Block(Facings.Make(BlockIds.Chute, f))![0];
            var (fx, fz) = Facings.Dir(f);
            var corners = (from x in new[] { floor.X0, floor.X1 } from y in new[] { floor.Y0, floor.Y1 } from z in new[] { floor.Z0, floor.Z1 }
                           select Turned(floor, x, y, z) into c select (Along: ((c.X - 8) * fx + (c.Z - 8) * fz) / 16, c.Y)).ToList();
            var high = corners.MaxBy(c => c.Y);
            var front = corners.Where(c => c.Along > 0.4f).MaxBy(c => c.Y);
            Assert.True(high.Along < -0.4f && MathF.Abs(high.Y / 16 - (float)Chutes.Floor(high.Along)) < 0.02f
                        && MathF.Abs(front.Y / 16 - (float)Chutes.Floor(front.Along)) < 0.02f,
                $"Rutsche nach {Facings.Name(f)}: Boden hinten {high.Y:0.0} px, vorn {front.Y:0.0} px wie Chutes.Floor");
        }
        foreach (ushort id in new[] { BlockIds.BlastFurnace, BlockIds.BlastFurnaceLit, BlockIds.Hopper, BlockIds.Chute, BlockIds.Bellows })
        {
            Assert.Equal(RenderKind.Model, BlockRegistry.Get(id).Render, $"{BlockRegistry.Get(id).Name}: Modell");
            Assert.True(Models.Block(id) is { Count: > 2 }, $"{BlockRegistry.Get(id).Name}: aus mehreren Teilen");
        }

        // Bewegungsformen (die Pumpe wird von oben angetrieben; seit Schritt 6, Teil 4 zeigt ihr Auslauf in ihre Richtung)
        for (int f = 0; f < 4; f++)
        {
            ushort pf = Facings.Make(BlockIds.Pump, f);
            Assert.True(Facings.Has(pf) && Facings.Base(pf) == BlockIds.Pump && Facings.Of(pf) == f && ContainerRules.KindOf(pf) == ContainerKind.Pump
                && Models.Driven(pf).All(x => x.Dir == PowerNet.FacingDir(f) && Inside(x, 0) && Inside(x, MathF.PI)), $"Pumpe {f}: Richtung, Kolben im Block");
            Assert.True(Models.Block(pf)!.All(BoxInside) && Models.Block(pf)!.Any(b => b.Tile == BlockRegistry.TileWaterPipe && Touches(b, PowerNet.FacingDir(f))), $"Pumpe {f}: Auslauf reicht an die Blockkante");
            ushort ef = Facings.Make(BlockIds.SteamEngine, f);
            Assert.True(Models.Block(ef)!.Any(b => b.Tile == BlockRegistry.TileWaterPipe && Touches(b, WaterNet.FeedDir(ef))), $"Dampfmaschine {f}: Stutzen an der Speisewasserseite");
        }
        var piston = Models.Driven(BlockIds.Pump)[0];
        Assert.True(piston.Kind == DriveKind.Slide && Drive.Value(piston, 0) == 0 && MathF.Abs(Drive.Value(piston, MathF.PI) - piston.Amount) < 1e-4f
            && Drive.Value(piston, 2 * MathF.PI) < 1e-4f, "Pumpenkolben: unten, oben, wieder unten je Umdrehung");
        // Förderband als Bahn: das Band hat nur Leisten (oben vorwärts, unten zurück), die Rolle dazu die Scheiben; Leisten laufen durch, so schnell
        // wie der Rand der Scheiben und wie Gegenstände und Spieler mitfahren
        var beltParts = Models.Driven(BlockIds.Conveyor);
        Assert.True(beltParts.Count == 2 && beltParts.All(x => x.Kind == DriveKind.Run) && Models.Spinning(BlockIds.Conveyor).Count == 0, "Band: nur Leisten (oben und unten), keine Scheiben und keine Welle");
        var cleats = beltParts.Single(x => x.Axis.Z > 0);
        var cleatsBack = beltParts.Single(x => x.Axis.Z < 0);
        var rollerParts = Models.Driven(BlockIds.BeltRoller, BandPath.FlatThrough); // die Rolle zwischen zwei Bändern; ohne Nachbarn läuft der Riemen ganz um die Trommel (nur die Scheiben)
        Assert.True(Models.Driven(BlockIds.BeltRoller).Count(x => x.Kind == DriveKind.Run) == 0 && Models.Driven(BlockIds.BeltRoller).Count(x => x.Kind == DriveKind.Spin) == 1, "Rolle allein: nur die Scheiben");
        var rollers = rollerParts.Where(x => x.Kind == DriveKind.Spin).ToList();
        float perTurn = 2 * MathF.PI / Belt.CleatsPerTurn;
        Assert.True(Drive.Value(cleats, 0) == 0 && MathF.Abs(Drive.Value(cleats, perTurn / 2) - Belt.CleatPitch / 2) < 1e-3f
            && Drive.Value(cleats, 2 * MathF.PI) < 1e-3f, "Leisten laufen eine Teilung je Leiste weiter und schließen nach einer Umdrehung glatt an");
        Assert.True(MathF.Abs(Drive.Value(cleats, 0.01f) / 0.01f / 16 - (float)Belt.Speed(1)) < 1e-3f, "Leisten so schnell wie Belt.Speed");
        Assert.True(MathF.Abs(Drive.Value(cleatsBack, 0.01f) - Drive.Value(cleats, 0.01f)) < 1e-6f && cleatsBack.Axis == (0, 0, -1), "unten gleich schnell, aber zurück");
        Assert.True(rollerParts.Count(x => x.Kind == DriveKind.Run) == 2 && rollers.Count == 1
            && rollers.All(x => MathF.Abs(x.Ratio * Belt.RollerRadius / 16 - (float)Belt.Speed(1)) < 1e-4f && !Drive.Signed(x, BlockIds.BeltRoller)),
            "Rolle: Leisten oben und unten und die Scheiben, deren Rand so schnell läuft wie der Riemen, immer in Pfeilrichtung");
        var shaft = Models.Spinning(BlockIds.BeltRoller);
        Assert.True(shaft.Count == 1 && shaft[0].Dir == 0 && Models.Spinning(Facings.Make(BlockIds.BeltRoller, 1))[0].Dir == 4,
            "Rolle: eine Welle quer zur Bahn (nach Norden oder Süden Ost–West, nach Osten oder Westen Nord–Süd)");
        Assert.True(MathF.Abs((float)Belt.Speed(PowerNet.SteamSpin) - 1.72f) < 0.01f, "mit der Dampfmaschine gut 1,7 Blöcke je Sekunde");
        var blade = Models.Driven(BlockIds.Sawmill)[0];
        Assert.True(Drive.Signed(blade, BlockIds.Sawmill), "das Sägeblatt dreht mit dem Drehsinn des Netzes");
        Assert.True(blade.Kind == DriveKind.Spin && blade.Ratio > 1 && MathF.Abs(Drive.Value(blade, 2 * MathF.PI) - 360 * blade.Ratio) < 0.01f,
            "Sägeblatt dreht schneller als die Welle");
        var arm = Models.Driven(BlockIds.Grabber)[0];
        Assert.True(arm.Kind == DriveKind.Swing && MathF.Abs(Drive.Value(arm, MathF.PI) - arm.Amount) < 1e-3f && MathF.Abs(Drive.Value(arm, 3 * MathF.PI) + arm.Amount) < 1e-3f,
            "Greifarm schwenkt nach beiden Seiten");
        // Schritt 6: mechanischer Arm; die Klaue (letzter Teil) zeigt bei +Ausschlag nach hinten (wo er nimmt), bei −Ausschlag nach vorn
        var claw = arm.Boxes[^1];
        float ClawZ(float degrees)
        {
            float t = degrees * MathF.PI / 180, cx = (claw.X0 + claw.X1) / 2, cz = (claw.Z0 + claw.Z1) / 2;
            return -cx * MathF.Sin(t) + cz * MathF.Cos(t);
        }
        Assert.True(arm.Amount == 90 && arm.Boxes.Count >= 6 && ClawZ(arm.Amount) < -5 && ClawZ(-arm.Amount) > 5,
            $"Arm mit Klaue greift hinten ({ClawZ(arm.Amount):0.0}) und legt vorn ab ({ClawZ(-arm.Amount):0.0})");
        var lid = Models.Driven(BlockIds.Bellows)[0];
        Assert.True(lid.Kind == DriveKind.Breathe && Drive.Value(lid, 0) == 0 && MathF.Abs(Drive.Value(lid, MathF.PI)) > 8, "Blasebalg öffnet und schließt");
        var hammer = Models.Driven(BlockIds.TripHammer)[0];
        Assert.True(hammer.Kind == DriveKind.Helve && MathF.Abs(Drive.Value(hammer, 0.3f) + HelveMotion.Tilt(0.3f)) < 1e-5f, "Hammerstiel wie in Teil 4");
        Assert.True(Models.Driven(BlockIds.Axle).Count == 0 && Models.Driven(BlockIds.Stone).Count == 0, "Achsen und Steine bewegen nichts");

        // Rauch der Dampfmaschine kommt aus dem Schornstein, der sich mit der Maschine dreht
        var spots = Enumerable.Range(0, 4).Select(f => Flames.Of(Facings.Make(BlockIds.SteamEngineLit, f))[0]).ToList();
        Assert.True(spots.All(s => s.Look == FireLook.Smoke && s.Y == 16) && spots.Select(s => (s.X, s.Z)).Distinct().Count() == 4,
            "Rauch über dem Schornstein, je Richtung woanders");
    }

    /// <summary>
    /// Schritt 6: Wer auf einem laufenden Förderband steht, fährt mit, so schnell wie der Riemen bei dieser Drehzahl läuft; am Ende des
    /// Bands bleibt er auf dem Boden davor stehen. Ohne Drehzahl trägt das Band nicht, gegen die Laufrichtung kommt man langsamer voran.
    /// </summary>
    [Test]
    public static void ConveyorCarriesPlayers()
    {
        // Das Band ist eine Schlaufe auf Wellenhöhe (Oberfläche Belt.Surface = 13/16): der Boden ist darunter, am Ende tritt man auf ihn hinab
        var w = new Blocks();
        for (int x = -4; x <= 8; x++)
        for (int z = -2; z <= 2; z++)
            w.Map[new BlockPos(x, -1, z)] = BlockIds.Stone;
        for (int x = 0; x < 4; x++) w.Map[new BlockPos(x, 0, 0)] = Facings.Make(BlockIds.Conveyor, 1); // nach Osten
        float spin = PowerNet.SteamSpin;
        PlayerBody Body(double x) => new() { Position = new Vec3d(x, Belt.Surface, 0.5), Ground = p => Belt.Carry(w.GetBlock(p.X, p.Y, p.Z), spin) };
        void Run(PlayerBody b, double seconds, MoveInput input)
        {
            for (int i = 0; i < seconds * 60; i++) b.Step(w, input, 1.0 / 60);
        }
        var idle = new MoveInput(0, 0, false, false, false);

        var rider = Body(0.5);
        Run(rider, 1, idle);
        Assert.True(MathF.Abs((float)(rider.Position.X - 0.5 - Belt.Speed(spin))) < 0.05f && rider.Position.Z == 0.5 && MathF.Abs((float)(rider.Position.Y - Belt.Surface)) < 1e-3f,
            $"eine Sekunde mitgefahren: {rider.Position.X - 0.5:0.00} Blöcke (Riemen {Belt.Speed(spin):0.00})");
        Run(rider, 4, idle);
        Assert.True(rider.Position.X is > 3.95 and < 4.1, $"am Ende auf dem Boden davor stehen geblieben (x = {rider.Position.X:0.00})");

        spin = 0;
        var still = Body(0.5);
        Run(still, 1, idle);
        Assert.Equal(0.5, still.Position.X, "steht das Band, bleibt man stehen");

        spin = PowerNet.SteamSpin;
        var against = new PlayerBody { Position = new Vec3d(3.5, Belt.Surface, 0.5), Yaw = MathF.PI / 2, Ground = rider.Ground };
        var free = new PlayerBody { Position = new Vec3d(3.5, 0, 1.5), Yaw = MathF.PI / 2 };
        var walk = new MoveInput(1, 0, false, false, false);
        Run(against, 0.5, walk);
        Run(free, 0.5, walk);
        double a = 3.5 - against.Position.X, f = 3.5 - free.Position.X;
        Assert.True(a > 0 && MathF.Abs((float)(f - a - Belt.Speed(spin) * 0.5)) < 0.05f, $"gegen das Band: {a:0.00} statt {f:0.00} Blöcke in einer halben Sekunde");

        // Auftreten: der Riemen liegt bei 13/16, mehr als die halbe Stufe, die man ohne Sprung nimmt; ohne Sprung bleibt man davor stehen, mit
        // Sprung steht man oben und wird getragen
        var walker = new PlayerBody { Position = new Vec3d(-1.5, 0, 0.5), Yaw = -MathF.PI / 2, Ground = rider.Ground };
        Run(walker, 0.6, new MoveInput(1, 0, false, false, false));
        Assert.True(walker.Position.X < 0 && walker.Position.Y == 0, $"ohne Sprung nicht auf das Band gestiegen (x = {walker.Position.X:0.00}, y = {walker.Position.Y:0.00})");
        var climber = new PlayerBody { Position = new Vec3d(-1.5, 0, 0.5), Yaw = -MathF.PI / 2, Ground = rider.Ground };
        bool up = false;
        for (int i = 0; i < 60 && !up; i++)
        {
            climber.Step(w, new MoveInput(1, 0, i < 24, false, false), 1.0 / 60);
            up = climber.Position.X > 0.2 && climber.Position.X < 3.5 && MathF.Abs((float)(climber.Position.Y - Belt.Surface)) < 1e-3f;
        }
        Assert.True(up, $"mit Sprung auf das Band gestiegen (x = {climber.Position.X:0.00}, y = {climber.Position.Y:0.00})");
    }

    /// <summary>
    /// Teil 6: Öfen, Behälter und Kleinteile sind Modelle aus mehreren Teilen, die im Block bleiben (auch gedrehte Teile); Glut und
    /// Lampenflamme sitzen dort, wo das Modell Bett und Docht hat; der Hebel kippt je nach Stellung anders.
    /// </summary>
    [Test]
    public static void PropsAreModels()
    {
        ushort[] props =
        [
            BlockIds.Forge, BlockIds.ForgeLit, BlockIds.Bloomery, BlockIds.BloomeryLit, BlockIds.BloomeryChimney, BlockIds.Smelter, BlockIds.SmelterLit,
            BlockIds.Chest, BlockIds.InputChest, BlockIds.OutputChest, BlockIds.Barrel, BlockIds.Vessel, BlockIds.OilLamp, BlockIds.Lever,
            BlockIds.LeverOn, BlockIds.Henbox, BlockIds.Trough, BlockIds.StorageAlarm, BlockIds.StorageAlarmOn,
        ];
        foreach (ushort id in props)
        {
            var def = BlockRegistry.Get(id);
            Assert.Equal(RenderKind.Model, def.Render, $"{def.Name}: Modell");
            var boxes = Models.Block(id);
            Assert.True(boxes is { Count: >= 2 }, $"{def.Name}: aus mehreren Teilen");
            foreach (var b in boxes!) Assert.True(BoxInside(b), $"{def.Name}: Teil bei ({b.X0}, {b.Y0}, {b.Z0}) bleibt im Block");
            Assert.True(boxes!.Min(b => b.Y0) == 0, $"{def.Name}: steht auf dem Boden");
            var (x0, y0, z0, x1, y1, z1) = def.Box;
            Assert.True(boxes!.Max(b => b.Y1) <= y1 + 0.01f, $"{def.Name}: nicht höher als der Auswahlkasten");
        }
        var embers = Flames.Of(BlockIds.ForgeLit)[0];
        Assert.True(embers.Look == FireLook.Embers && embers.Y == Models.ForgeBed
            && Models.Block(BlockIds.ForgeLit)!.Any(b => b.Y1 == Models.ForgeBed && b.TopTile == BlockRegistry.TileForgeLit), "Glut liegt im glühenden Bett der Esse");
        Assert.True(Models.Block(BlockIds.Forge)!.All(b => b.TopTile != BlockRegistry.TileForgeLit), "kalte Esse glüht nicht");
        Assert.True(Flames.Of(BlockIds.OilLamp)[0].Y == Models.LampWick && Models.Block(BlockIds.OilLamp)!.Max(b => b.Y1) == Models.LampWick,
            "Flamme auf dem Docht der Öllampe");
        float Tilt(ushort id) => Models.Block(id)!.Single(b => b.Tile == BlockRegistry.TileLogSide).RotX;
        Assert.True(Tilt(BlockIds.Lever) < 0 && Tilt(BlockIds.LeverOn) > 0, "Hebel kippt aus nach Norden, an nach Süden");
    }

    /// <summary>Alles bewegt sich, Teil 8: kein Block ist mehr ein bloßer Kasten; Rohre und Zaun richten sich nach den Nachbarn.</summary>
    [Test]
    public static void RestAreModels()
    {
        Assert.True(BlockRegistry.All.All(d => d.Render != RenderKind.Box), "kein Block wird mehr als bloßer Kasten gezeichnet");
        var ids = new List<ushort>
        {
            BlockIds.CementationFurnace, BlockIds.CementationFurnaceLit,
            BlockIds.Terminal1, BlockIds.Terminal2, BlockIds.Terminal3, BlockIds.Terminal4, BlockIds.StoragePort,
        };
        foreach (ushort door in new[] { BlockIds.WoodDoor, BlockIds.IronDoor, BlockIds.CrudeDoor })
            for (int i = 0; i < Doors.States; i++) ids.Add((ushort)(door + i));
        foreach (ushort id in ids)
        {
            var def = BlockRegistry.Get(id);
            Assert.Equal(RenderKind.Model, def.Render, $"{def.Name} ({id}): Modell");
            var boxes = Models.Block(id);
            Assert.True(boxes is { Count: >= 2 }, $"{def.Name} ({id}): aus mehreren Teilen");
            foreach (var b in boxes!) Assert.True(BoxInside(b), $"{def.Name} ({id}): Teil bei ({b.X0}, {b.Y0}, {b.Z0}) bleibt im Block");
        }
        // Türen: Blatt wie bisher, unten ein Griff auf Griffhöhe, oben keiner
        foreach (ushort door in new[] { BlockIds.WoodDoor, BlockIds.IronDoor, BlockIds.CrudeDoor })
        for (int i = 0; i < Doors.States; i++)
        {
            ushort id = (ushort)(door + i);
            var boxes = Models.Block(id)!;
            var (x0, y0, z0, x1, y1, z1) = Doors.Box(Doors.Facing(id), Doors.IsOpen(id));
            var leaf = boxes[0]; // am Blockrand tritt es ein Haar zurück, dort liegen die Beschläge
            Assert.True(leaf.Tile == BlockRegistry.Get(id).TileSide && System.Math.Abs(leaf.X0 - x0) < 0.1f && leaf.Y0 == y0 && System.Math.Abs(leaf.Z0 - z0) < 0.1f
                        && System.Math.Abs(leaf.X1 - x1) < 0.1f && leaf.Y1 == y1 && System.Math.Abs(leaf.Z1 - z1) < 0.1f, $"Tür {id}: Blatt wie der Auswahlkasten");
            bool handle = boxes.Skip(1).Any(b => b.Y0 < Models.DoorHandleY && b.Y1 > Models.DoorHandleY);
            Assert.True(handle != Doors.IsUpper(id), $"Tür {id}: Griff nur an der unteren Hälfte");
        }
        // Welche Gussform da steht und was darin ist, meldet der Server: Sie sieht aus wie das Werkstück, heißes Metall glüht, erstarrtes nicht
        var mold = new ItemStack(Metals.Mold(MoldShape.Pickaxe), 1);
        ushort head = Casting.Result(MoldShape.Pickaxe, Metal.Copper);
        bool Glows(params ItemStack[] items) => Models.Shown(BlockIds.CastingMoldHot, items) is { Count: >= 2 } b && b.All(BoxInside) && b.Any(p => Models.TileGlows(p.Tile));
        Assert.True(Glows(mold, Heat.With(new ItemStack(head, Casting.FullForm), 1000)) && !Glows(mold, new ItemStack(head, Casting.FullForm)) && !Glows(mold), "nur heißes Metall in der Gussform glüht");
        float Level(int count) => Models.Shown(BlockIds.CastingMold, [mold, new ItemStack(head, count)]).Where(p => p.Tile == ToolMaterials.EdgeTile(Metal.Copper)).Max(p => p.Y1);
        Assert.True(Level(4) < Level(Casting.FullForm) - 0.5f, "man sieht, wie voll sie ist");

        // Rohre, Leitung, Zaun: jede Nachbarschaft bleibt im Block
        foreach (ushort id in new[] { BlockIds.WaterPipe, BlockIds.StoragePipe, BlockIds.WattleFence })
        {
            Assert.Equal(RenderKind.Pipe, BlockRegistry.Get(id).Render, $"{id}: nach Nachbarn");
            for (int mask = 0; mask < 64; mask++)
                foreach (var b in Models.Connected(id, mask))
                    Assert.True(BoxInside(b), $"{id} Maske {mask}: Teil bei ({b.X0}, {b.Y0}, {b.Z0}) bleibt im Block");
            Assert.Equal(ItemLook.Model, Models.LookOf(id), $"{id}: als Gegenstand in 3D");
            Assert.True(Models.Item(id).VertexCount > 0, $"{id}: Gegenstandsform");
        }
        // Schritt 6, Teil 4: Rieselrohr als Leitung mit Kopf, Tüllen und (nass) Strahlen; Steigrohr nur, wenn ein Rohr kommt
        foreach (ushort id in new[] { BlockIds.Irrigator, BlockIds.IrrigatorWet })
        foreach (int mask in new[] { 0, 0b000100, 0b000001, 0b110011 | 0b000100 })
        {
            var boxes = Models.Connected(id, mask);
            Assert.True(boxes.All(BoxInside) && boxes.Min(b => b.Y0) == 0, $"Rieselrohr {id}/{mask}: im Block, steht auf dem Boden");
            bool jets = boxes.Any(b => b.Tile == BlockRegistry.TileWaterJet), riser = boxes.Any(b => b.Tile == BlockRegistry.TileWaterPipe);
            Assert.True(jets == (id == BlockIds.IrrigatorWet) && riser == (mask != 0), $"Rieselrohr {id}/{mask}: Strahlen nur nass, Rohr nur mit Anschluss");
        }
        Assert.Equal(RenderKind.Pipe, BlockRegistry.Get(BlockIds.Irrigator).Render, "Rieselrohr richtet sich nach den Rohren");
        // Teile an der Leitung: jedes Teil (vier Lagerbretter, Lagerzugang, Lagermelder aus und an) an jeder Seite bleibt im Block, seine
        // Stirn (Fächer, Pfeilkasten, Glocke) liegt an seiner Seite
        Assert.Equal(StorageParts.First + 7 * 6 - 1, (int)StorageParts.Last, "sieben Teile je sechs Seiten");
        foreach (ushort kind in StorageParts.Parts)
        for (int face = 0; face < 6; face++)
        foreach (int mask in new[] { 0, 0b111111 })
        {
            ushort part = StorageParts.MakeFor(kind, face);
            var boxes = Models.Connected(part, mask);
            int front = BlockRegistry.Get(kind).TileSide;
            Assert.True(StorageParts.Attached(part) == kind && StorageParts.Face(part) == face && BlockRegistry.Exists(part) && boxes.All(BoxInside)
                && boxes.Any(b => b.Tile == front)
                && boxes.Where(b => b.Tile == front).Any(b => Touches(b with { X0 = b.X0 - 0.6f, Y0 = b.Y0 - 0.6f, Z0 = b.Z0 - 0.6f, X1 = b.X1 + 0.6f, Y1 = b.Y1 + 0.6f, Z1 = b.Z1 + 0.6f }, face)),
                $"{BlockRegistry.Get(part).Name} an Seite {face}/{mask}: im Block, Stirn außen");
        }
        foreach (ushort item in new[] { BlockIds.Terminal1, BlockIds.StoragePort, BlockIds.StorageAlarm })
            Assert.True(StorageParts.Attachable(item) && Models.LookOf(item) == ItemLook.Model && Models.Item(item).VertexCount > 0, $"{BlockRegistry.Get(item).Name} als Gegenstand: das Teil");
        Assert.True(!StorageParts.Attachable(BlockIds.StorageAlarmOn) && StorageParts.ItemOf(StorageParts.MakeFor(BlockIds.StorageAlarmOn, 3)) == BlockIds.StorageAlarm
            && StorageParts.With(StorageParts.MakeFor(BlockIds.StorageAlarm, 3), BlockIds.StorageAlarmOn) == StorageParts.MakeFor(BlockIds.StorageAlarmOn, 3)
            && BlockRegistry.Get(StorageParts.MakeFor(BlockIds.StorageAlarmOn, 0)).LightEmission > 0, "Lagermelder: an und aus an derselben Seite, leuchtet, gibt den Lagermelder");
        Assert.True(Models.Block(BlockIds.Irrigator) is { Count: >= 6 }, "Rieselrohr als Gegenstand: Kopf und Tüllen");
        Assert.Equal(10, Models.Connected(BlockIds.WaterPipe, 0b000011).Count, "gerades Rohr: zwei Stücke mit Muffe, Dichtring und Flansch, kein Knoten");
        Assert.Equal(17, Models.Connected(BlockIds.WaterPipe, 0b000111).Count, "Abzweig: drei Stücke und ein Knoten (zwei Quader)");
        Assert.Equal(1, Models.Connected(BlockIds.WattleFence, 0).Count, "Zaun allein: nur der Pfosten");
        Assert.Equal(1, Models.Connected(BlockIds.WattleFence, 0b001100).Count, "Zaun verbindet nicht nach oben und unten");
        Assert.Equal(9, Models.Connected(BlockIds.WattleFence, 0b110011).Count, "Zaun mit vier Feldern");
        Assert.True(BlockRegistry.PipeConnects(BlockIds.WattleFence, BlockIds.WattleFence) && BlockRegistry.PipeConnects(BlockIds.WattleFence, BlockIds.BrickWall)
            && BlockRegistry.PipeConnects(BlockIds.WattleFence, BlockIds.WoodDoor) && !BlockRegistry.PipeConnects(BlockIds.WattleFence, BlockIds.Air),
            "Zaun verbindet sich mit Zaun, Mauer und Tür");
        Assert.True(Rooms.IsWall(BlockIds.WattleFence), "Zaun schließt weiter Räume ab");
    }

    /// <summary>Alle Ecken eines festen Kastens (mit seiner eigenen Drehung) innerhalb des Blocks?</summary>
    /// <summary>Ecke eines Modellkastens nach seiner Drehung (Pixel im Block), wie der Zeichner sie setzt.</summary>
    private static (float X, float Y, float Z) Turned(ModelBox b, float x, float y, float z)
    {
        float px = x - b.Ox, py = y - b.Oy, pz = z - b.Oz;
        float a = b.RotX * MathF.PI / 180;
        (py, pz) = (py * MathF.Cos(a) - pz * MathF.Sin(a), py * MathF.Sin(a) + pz * MathF.Cos(a));
        a = b.RotY * MathF.PI / 180;
        (px, pz) = (px * MathF.Cos(a) + pz * MathF.Sin(a), -px * MathF.Sin(a) + pz * MathF.Cos(a));
        a = b.RotZ * MathF.PI / 180;
        (px, py) = (px * MathF.Cos(a) - py * MathF.Sin(a), px * MathF.Sin(a) + py * MathF.Cos(a));
        return (px + b.Ox, py + b.Oy, pz + b.Oz);
    }

    /// <summary>Reicht der (ungedrehte) Kasten an die Blockkante in PowerNet-Richtung <paramref name="dir"/>?</summary>
    private static bool Touches(ModelBox b, int dir) => dir switch
    {
        0 => b.X1 >= 15.95f, 1 => b.X0 <= 0.05f, 2 => b.Y1 >= 15.95f, 3 => b.Y0 <= 0.05f, 4 => b.Z1 >= 15.95f, _ => b.Z0 <= 0.05f,
    };

    private static bool BoxInside(ModelBox b)
    {
        foreach (float x in new[] { b.X0, b.X1 })
        foreach (float y in new[] { b.Y0, b.Y1 })
        foreach (float z in new[] { b.Z0, b.Z1 })
        {
            float px = x - b.Ox, py = y - b.Oy, pz = z - b.Oz;
            float a = b.RotX * MathF.PI / 180;
            (py, pz) = (py * MathF.Cos(a) - pz * MathF.Sin(a), py * MathF.Sin(a) + pz * MathF.Cos(a));
            a = b.RotY * MathF.PI / 180;
            (px, pz) = (px * MathF.Cos(a) + pz * MathF.Sin(a), -px * MathF.Sin(a) + pz * MathF.Cos(a));
            a = b.RotZ * MathF.PI / 180;
            (px, py) = (px * MathF.Cos(a) - py * MathF.Sin(a), px * MathF.Sin(a) + py * MathF.Cos(a));
            float qx = px + b.Ox, qy = py + b.Oy, qz = pz + b.Oz;
            if (qx < -0.05f || qx > 16.05f || qy < -0.05f || qy > 16.05f || qz < -0.05f || qz > 16.05f) return false;
        }
        return true;
    }

    /// <summary>
    /// Teil 7: Jeder Gegenstand hat eine 3D-Form um den Mittelpunkt: Blöcke als Modell oder Würfel, alles andere aus den Pixeln
    /// seines Bildes ausgestanzt, einen Pixel dick, mit Rändern nur an deckenden Pixeln.
    /// </summary>
    [Test]
    public static void ItemsIn3D()
    {
        Assert.Equal(ItemLook.Cube, Models.LookOf(BlockIds.Planks), "Bretter als Würfel");
        Assert.Equal(ItemLook.Model, Models.LookOf(BlockIds.Chest), "Truhe als Modell");
        Assert.Equal(ItemLook.Model, Models.LookOf(BlockIds.Torch), "Fackel als Modell");
        Assert.Equal(ItemLook.Flat, Models.LookOf(Metals.Tool(Metal.Copper, MetalTool.Pickaxe)), "Spitzhacke flach (eigene Form, siehe ToolInHandTests)");
        Assert.Equal(24, Models.Item(BlockIds.Planks).VertexCount, "Würfel: sechs Seiten");

        // Geschmiedete Köpfe sind so lang wie ihre Vorlage und sitzen am Stiel, der durch die Mitte geht: Hacke und Beil ragen nach einer Seite weiter
        // hinaus, am weitesten das 15 Würfel lange Sensenblatt
        static float Most(ushort id) => GunState.Has(id) || Selfcraft.Core.Content.GlazeIds.IsTileItem(id) ? 0.75f // Fliesen so groß, wie geformt (über Eck)
            : Selfcraft.Core.Content.ToolHeads.ToolOf(id) is var of and not 0 ? System.MathF.Max(0.8f, Most(of)) // ein Kopf allein: im Maß seines Werkzeugs, um die Mitte
            : ItemRegistry.Get(id).Tool?.Kind switch
        {
            ToolKind.Scythe => 0.95f,
            ToolKind.Hoe or ToolKind.Axe or ToolKind.Pickaxe or Selfcraft.Core.Content.OreIds.ProspectingPick => 0.75f,
            _ when MoreCrystals.Is(id) || id == Selfcraft.Core.Content.LateIds.FoldingSpade => 0.62f, // Kristallgruppen: schräge Spitzen; Klappspaten: breiter Dreiecksgriff
            var kind when kind == Crowbars.Kind => 0.75f, // Gruppe Wiese: lang wie ein Hackenstiel
            _ => 0.6f,
        };
        var tooBig = new List<string>(); // alle auf einmal nennen, nicht nur den ersten
        foreach (var item in ItemRegistry.All)
        {
            var m = Models.Item(item.Id);
            Assert.True(!m.IsEmpty, $"{item.Name}: hat eine Form");
            float far = m.Positions.Max(MathF.Abs);
            if (far > Most(item.Id)) tooBig.Add($"{item.Name} ({far:0.00})");
        }
        Assert.True(tooBig.Count == 0, $"um den Mittelpunkt, etwa einen Block groß (schräge Teile ragen wenig hinaus, höchstens 0,6, lange Schusswaffen, Fliesen, Hacken, Beile und Spitzhacken 0,75, Sensen 0,95): {string.Join(", ", tooBig)}");

        // ausgestanzt (die Feldfrucht-Stufe, die nie Gegenstand wird und darum keine Form hat): dünn, und so viele Randflächen, wie deckende Pixel an durchsichtige grenzen
        var extruded = ItemRegistry.All.First(d => Models.IsExtruded(d.Id) && d.Name.StartsWith("Flachs"));
        var pick = Models.Item(extruded.Id);
        var zs = Enumerable.Range(0, pick.VertexCount).Select(i => pick.Positions[i * 3 + 2]).ToList();
        Assert.True(MathF.Abs(zs.Max() - zs.Min() - Models.ItemThickness / 16) < 1e-4f, "einen Pixel dick");
        var rgba = TextureAtlas.BuildGridRgba(extruded.Tile);
        bool Solid(int x, int y) => x is >= 0 and < 16 && y is >= 0 and < 16 && rgba[(y * 16 + x) * 4 + 3] >= 128;
        int edges = 0;
        for (int y = 0; y < 16; y++)
        for (int x = 0; x < 16; x++)
            if (Solid(x, y)) edges += (Solid(x - 1, y) ? 0 : 1) + (Solid(x + 1, y) ? 0 : 1) + (Solid(x, y - 1) ? 0 : 1) + (Solid(x, y + 1) ? 0 : 1);
        Assert.True(edges > 8, "das ausgestanzte Bild hat Ränder");
        Assert.Equal((2 + edges) * 4, pick.VertexCount, "Vorder- und Rückseite und je Rand eine Fläche");
    }

    /// <summary>Alle Ecken der Kästen eines bewegten Teils bei diesem Wellenwinkel innerhalb des Blocks (mit etwas Spiel)?</summary>
    private static bool Inside(DrivenPart part, float angle)
    {
        float v = Drive.Value(part, angle);
        var (ax, ay, az) = Models.Turn(part.Dir, part.Axis);
        var (px, py, pz) = Models.Turn(part.Dir, part.Pivot);
        float n = MathF.Sqrt(ax * ax + ay * ay + az * az);
        (ax, ay, az) = (ax / n, ay / n, az / n);
        float t = v * MathF.PI / 180, c = MathF.Cos(t), s = MathF.Sin(t);
        foreach (var b in part.Boxes)
        foreach (float x in new[] { b.X0, b.X1 })
        foreach (float y in new[] { b.Y0, b.Y1 })
        foreach (float z in new[] { b.Z0, b.Z1 })
        {
            var (qx, qy, qz) = Models.Turn(part.Dir, (x, y, z));
            if (part.Kind is DriveKind.Slide or DriveKind.Run) (qx, qy, qz) = (qx + ax * v, qy + ay * v, qz + az * v);
            else
            {
                // Rodrigues: um die Achse durch den Drehpunkt drehen
                float rx = qx - px, ry = qy - py, rz = qz - pz;
                float dot = ax * rx + ay * ry + az * rz;
                float cx = ay * rz - az * ry, cy = az * rx - ax * rz, cz = ax * ry - ay * rx;
                (qx, qy, qz) = (px + rx * c + cx * s + ax * dot * (1 - c), py + ry * c + cy * s + ay * dot * (1 - c), pz + rz * c + cz * s + az * dot * (1 - c));
            }
            if (MathF.Abs(qx) > 8.6f || MathF.Abs(qy) > 8.6f || MathF.Abs(qz) > 8.6f) return false;
        }
        return true;
    }

    /// <summary>
    /// Teil 3: Das Verteilergetriebe gibt die Kraft ohne Übersetzung an alle sechs Seiten weiter; eine Dampfmaschine treibt darüber vier
    /// Maschinen mit Rückseiten-Anschluss und oben eine Pumpe. Drehsinn, Modell, Rezept und Bild passen.
    /// </summary>
    [Test]
    public static void DistributorSplitsEvenly()
    {
        ushort id = BlockIds.Distributor;
        Assert.Equal(MachineFacings.Last + 1, (int)id, "Verteilergetriebe nach den Maschinen-Richtungen");
        Assert.Equal(0b111111, PowerNet.Ports(id), "alle sechs Seiten");
        Assert.True(Mechanics.IsMechanical(id) && !Mechanics.IsTicked(id) && PowerNet.Spins(id), "Teil des Kraftnetzes, dreht, braucht keinen Takt");
        Assert.True(Recipes.All.Any(r => r.Id == 128 && r.Output.Id == id), "Rezept 128");
        Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), "in der Liste");
        Assert.Equal(BlockRegistry.TileDistributorItem, BlockRegistry.Get(id).ItemTile, "eigenes Bild");
        Assert.True(Models.Block(id) is { Count: > 4 }, "Gestell");
        var spin = Models.Spinning(id);
        Assert.Equal(5, spin.Count, "Tellerrad und vier Seitenräder");
        Assert.True(spin.Select(p => p.Dir).OrderBy(d => d).SequenceEqual([0, 1, 2, 4, 5]), "Seitenräder an den vier Seiten, Tellerrad oben");

        // Dampfmaschine (Rückseite Westen) → Verteilergetriebe; daran Sägewerk, Drahtzieherei, Hochofen ringsum, oben Pumpe über Winkelgetriebe
        var w = new Blocks();
        var hub = new BlockPos(0, 0, 0);
        w.Map[hub] = id;
        w.Map[new BlockPos(1, 0, 0)] = Facings.Make(BlockIds.SteamEngineLit, 3);
        w.Map[new BlockPos(-1, 0, 0)] = Facings.Make(BlockIds.Sawmill, 1);
        w.Map[new BlockPos(0, 0, 1)] = Facings.Make(BlockIds.WireDrawer, 0);
        w.Map[new BlockPos(0, 0, -1)] = Facings.Make(BlockIds.BlastFurnace, 2);
        w.Map[new BlockPos(0, 1, 0)] = BlockIds.Distributor;
        w.Map[new BlockPos(0, 2, 0)] = BlockIds.AxleY;
        w.Map[new BlockPos(0, 3, 0)] = PowerNet.Gear(3, 0);
        w.Map[new BlockPos(1, 3, 0)] = PowerNet.Gear(1, 3);
        w.Map[new BlockPos(1, 2, 0)] = BlockIds.Pump;
        var net = PowerNet.Network(w, hub, new HashSet<BlockPos>());
        Assert.Equal(w.Map.Count, net.Count, "alles in einem Netz");
        var factors = PowerNet.Factors(w, net);
        Assert.True(net.All(p => MathF.Abs(factors[p] - 1) < 1e-5f), "keine Übersetzung");
        var sigma = CheckTurning(w, net);
        Assert.Equal(sigma(new BlockPos(-1, 0, 0), 0), sigma(new BlockPos(0, 0, 1), 5), "die Seitenräder drehen gleich um ihre Pfeile");
        Assert.Equal(sigma(hub, 2), -sigma(hub, 0), "Seitenrad gegenläufig zur oberen Welle (Tellerrad oben)");
    }
}
