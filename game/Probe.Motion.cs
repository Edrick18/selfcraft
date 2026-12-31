using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Umbau „Alles bewegt sich“ im Probelauf. Teil 2: eine Reihe brennender Blöcke bei Tag und bei Nacht; zwei Bilder kurz
/// hintereinander zeigen, ob sich die Flammen bewegen. Teil 3: Maschinen mit Wellenstummel an der Anschlussseite und ein Strang,
/// in dem der Drehsinn an jeder Verbindung stimmen muss.
/// </summary>
public partial class Probe
{
    private async Task FireAnimated(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -7; a <= -2; a++)
        for (int sd = -6; sd <= 6; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        ushort[] row =
        [
            BlockIds.CampfireLit, BlockIds.CampfireEmbers, BlockIds.PitKilnLit, BlockIds.Torch, BlockIds.OilLamp,
            BlockIds.ForgeLit, BlockIds.BloomeryLit, BlockIds.SmelterLit, BlockIds.BlastHearthLit,
        ];
        // zwei Reihen hintereinander, damit alles ins Bild passt
        var placed = row.Select((id, i) => (i < 5 ? At(-4, -4 + i * 2) : At(-6, -4 + (i - 5) * 2 + 1), id)).ToArray();
        server.SetBlocks(placed);
        await Until(() => placed.All(p => s.Client.World.GetBlock(p.Item1) == p.id), 3, "Feuerreihe steht");
        await Until(() => s.FireView.Count >= row.Length, 3, "alle Feuer werden gezeichnet");
        Note($"Feuer gezeichnet: {s.FireView.Count}");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y + 1.5, feet.Z + 0.5);
        s.Player.Body.Yaw = MathF.PI / 2; // nach Westen (−X)
        s.Player.Body.Pitch = -0.42;

        s.Client.SendChat("/zeit 12");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 12) < 0.2, 3, "Zeit auf 12 Uhr");
        await Seconds(1.5);
        Shot("120_feuer_tag");

        s.Client.SendChat("/zeit 22");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 22) < 0.2, 3, "Zeit auf 22 Uhr");
        await Seconds(1.5);
        var first = GetViewport().GetTexture().GetImage();
        Shot("121_feuer_nacht");
        await Seconds(0.25);
        var second = GetViewport().GetTexture().GetImage();
        double changed = ChangedShare(first, second);
        Note($"Feuer bewegt sich: {changed:P1} der Bildpunkte anders nach 0,25 s");
        if (changed < 0.002) Fail("Feuer steht still");

        // nah an die Feuerstelle
        s.Player.Body.Position = new Vec3d(feet.X - 2.2, feet.Y + 0.6, feet.Z - 3.5);
        s.Player.Body.Pitch = -0.5;
        await Seconds(0.6);
        Shot("122_feuerstelle_nah");

        s.Client.SendChat("/zeit 12");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 12) < 0.2, 3, "Zeit zurück auf 12 Uhr");
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }

    private async Task MachinePorts(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -8; a <= -2; a++)
        for (int sd = -6; sd <= 6; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        // Hintere Reihe: Maschinen in verschiedenen Richtungen, ohne Kraft; der Stummel zeigt die Anschlussseite
        var show = new (BlockPos Pos, ushort Id)[]
        {
            (At(-7, -5), Facings.Make(BlockIds.Sawmill, 0)), (At(-7, -3), Facings.Make(BlockIds.WireDrawer, 2)),
            (At(-7, -1), Facings.Make(BlockIds.BlastFurnace, 1)), (At(-7, 1), Facings.Make(BlockIds.SteamEngine, 0)),
            (At(-7, 3), BlockIds.Pump), (At(-7, 5), Facings.Make(BlockIds.Grabber, 1)),
        };
        // Vorn ein Strang: Dampfmaschine (Rückseite Süden) → zwei Achsen → Verteilergetriebe; nach Westen zwei Achsen und ein Winkelgetriebe
        // nach Süden ins Sägewerk (Rückseite Norden), nach Süden eine Achse in die Drahtzieherei (Rückseite Norden)
        var engine = At(-3, -5);
        var chain = new (BlockPos Pos, ushort Id)[]
        {
            (engine, Facings.Make(BlockIds.SteamEngine, 2)), (At(-3, -4), BlockIds.AxleZ), (At(-3, -3), BlockIds.AxleZ),
            (At(-3, -2), BlockIds.Distributor), (At(-4, -2), BlockIds.Axle), (At(-5, -2), BlockIds.Axle), (At(-6, -2), PowerNet.Gear(0, 4)),
            (At(-6, -1), BlockIds.AxleZ), (At(-6, 0), Facings.Make(BlockIds.Sawmill, 0)),
            (At(-3, -1), BlockIds.AxleZ), (At(-3, 0), Facings.Make(BlockIds.WireDrawer, 0)),
        };
        server.SetBlocks([.. show, .. chain, (At(-3, -5, -1), BlockIds.Water)]);
        await Until(() => show.Concat(chain).All(p => s.Client.World.GetBlock(p.Pos) == p.Id), 3, "Maschinen stehen");
        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 8));
        server.LightForTest(engine);
        await Until(() => s.Client.World.GetBlock(engine) == Facings.Make(BlockIds.SteamEngineLit, 2), 3, "Dampfmaschine brennt und behält ihre Richtung");
        var saw = At(-6, 0);
        var drawer = At(-3, 0);
        await Until(() => server.PowerAt(saw).Supply == Mechanics.SteamEnginePower && s.RotorView.SpeedAt(saw) > 0 && s.RotorView.SpeedAt(drawer) > 0, 5,
            "Sägewerk und Drahtzieherei bekommen Kraft von hinten");
        if (server.PowerAt(saw).Demand > 2 * (Mechanics.Demand(BlockIds.Sawmill) + Mechanics.Demand(BlockIds.WireDrawer)) + 1)
            Fail("Verteilergetriebe übersetzt");
        if (show.Any(p => server.PowerAt(p.Pos).Supply > 0)) Fail("eine Maschine ohne Anschluss bekommt Kraft");

        // Drehsinn: an jeder Verbindung drehen beide Seiten um den Pfeil ihres Anschlusses entgegengesetzt (eine Welle)
        var turns = new List<string>();
        foreach (var (p, id) in chain)
        foreach (var (q, qid) in chain)
        for (int d = 0; d < 6; d += 2)
        {
            if (PowerNet.Step(p, d) != q || !PowerNet.Links(id, d, qid)) continue;
            int? here = s.RotorView.TurnAt(p, d), there = s.RotorView.TurnAt(q, PowerNet.Opposite(d));
            turns.Add($"{here}/{there}");
            if (here is null || there is null || here != -there) Fail($"Drehsinn passt nicht zwischen {p} und {q}");
        }
        if (s.RotorView.TurnAt(At(-3, -4), 4) != s.RotorView.TurnAt(At(-3, -3), 4) || s.RotorView.TurnAt(At(-4, -2), 1) != s.RotorView.TurnAt(At(-5, -2), 1))
            Fail("Achsen einer Reihe drehen verschieden");
        Note("Drehsinn an den Verbindungen: " + string.Join(", ", turns));

        s.Player.Body.Position = new Vec3d(feet.X + 3.0, feet.Y + 3.5, feet.Z + 0.5);
        s.Player.Body.Yaw = MathF.PI / 2; // nach Westen (−X)
        s.Player.Body.Pitch = -0.5;
        await Seconds(1.2);
        Shot("123_maschinen_anschluesse");

        // nah an das Verteilergetriebe, dahinter Sägewerk und Drahtzieherei
        s.Player.Body.Position = new Vec3d(feet.X - 0.4, feet.Y + 1.2, feet.Z - 1.5);
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -0.6;
        await Seconds(0.8);
        Note("Blickziel: " + s.Hud.LookAtText);
        Shot("124_verteilergetriebe");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }

    /// <summary>
    /// Teil 5: Eine Dampfmaschine treibt über zwei Verteilergetriebe Sägewerk, Drahtzieherei, Förderband, Pumpe und Greifer; daneben ein
    /// Blasebalg an einer brennenden Esse. Alle bewegten Teile laufen, zwei Bilder kurz nacheinander unterscheiden sich.
    /// </summary>
    private async Task MachinesMoving(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -8; a <= -1; a++)
        for (int sd = -6; sd <= 6; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        var engine = At(-3, -5);
        var saw = At(-3, -1);
        var drawer = At(-5, -3);
        var conveyor = At(-2, -3);
        var pump = At(-6, -3);
        var grabber = At(-1, -3);
        var bellows = At(-6, 2);
        var parts = new (BlockPos Pos, ushort Id)[]
        {
            (engine, Facings.Make(BlockIds.SteamEngine, 2)), (At(-3, -4), BlockIds.AxleZ), (At(-3, -3), BlockIds.Distributor),
            // unten: nach Süden ins Sägewerk, nach Westen in die Drahtzieherei, nach Osten ins Förderband
            (At(-3, -2), BlockIds.AxleZ), (saw, Facings.Make(BlockIds.Sawmill, 0)),
            (At(-4, -3), BlockIds.Axle), (drawer, Facings.Make(BlockIds.WireDrawer, 1)),
            (conveyor, Facings.Make(BlockIds.BeltRoller, 0)), // Bandrolle: nimmt die Kraft von der Seite an (Welle quer zur Bahn)
            // oben ein zweites Verteilergetriebe: nach Westen über ein Winkelgetriebe in die Pumpe, nach Osten in den Greifer
            (At(-3, -3, 1), BlockIds.Distributor), (At(-4, -3, 1), BlockIds.Axle), (At(-5, -3, 1), BlockIds.Axle), (At(-6, -3, 1), PowerNet.Gear(0, 3)),
            (pump, BlockIds.Pump), (At(-2, -3, 1), BlockIds.Axle), (At(-1, -3, 1), PowerNet.Gear(1, 3)), (grabber, Facings.Make(BlockIds.Grabber, 2)),
            // Esse mit Blasebalg
            (At(-6, 1), BlockIds.ForgeLit), (bellows, Facings.Make(BlockIds.Bellows, 0)), // Düse nach Norden in die Esse
        };
        server.SetBlocks([.. parts, (At(-3, -5, -1), BlockIds.Water)]);
        await Until(() => parts.All(p => s.Client.World.GetBlock(p.Pos) == p.Id), 3, "Maschinen stehen");
        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 8));
        server.LightForTest(engine);
        await Until(() => s.Client.World.GetBlock(engine) == Facings.Make(BlockIds.SteamEngineLit, 2), 3, "Dampfmaschine brennt");
        var moving = new[] { saw, drawer, conveyor, pump, grabber, engine };
        bool Trod() // den Blasebalg tritt jemand, von selbst bläst nur der große
        {
            server.TreadBellowsForTest(bellows, 0);
            return true;
        }
        await Until(() => Trod() && moving.All(p => s.RotorView.SpeedAt(p) > 0) && s.RotorView.SpeedAt(bellows) > 0, 5, "alle Maschinen und der Blasebalg laufen");

        var before = moving.Append(bellows).Select(p => s.RotorView.DrivenAt(p)).ToArray();
        Trod();
        await Seconds(0.3);
        var after = moving.Append(bellows).Select(p => s.RotorView.DrivenAt(p)).ToArray();
        var names = new[] { "Säge", "Drahtzieher", "Förderband", "Pumpe", "Greifer", "Dampfmaschine", "Blasebalg" };
        for (int i = 0; i < names.Length; i++)
        {
            Note($"{names[i]}: {before[i]:0.0} → {after[i]:0.0}");
            if (before[i] is null || after[i] is null || Math.Abs(after[i]!.Value - before[i]!.Value) < 0.01f) Fail($"{names[i]} bewegt sich nicht");
        }

        s.Player.Body.Position = new Vec3d(feet.X + 2.0, feet.Y + 3.2, feet.Z - 0.5);
        s.Player.Body.Yaw = MathF.PI / 2; // nach Westen (−X)
        s.Player.Body.Pitch = -0.55;
        await Seconds(1.2);
        var first = GetViewport().GetTexture().GetImage();
        Shot("127_maschinen_bewegt");
        await Seconds(0.3);
        double changed = ChangedShare(first, GetViewport().GetTexture().GetImage());
        Note($"Maschinen bewegen sich: {changed:P1} der Bildpunkte anders nach 0,3 s");
        if (changed < 0.002) Fail("Bild steht still");

        // nah: Sägewerk und Drahtzieherei von Süden
        s.Player.Body.Position = new Vec3d(feet.X - 3.0, feet.Y + 1.6, feet.Z + 1.6);
        s.Player.Body.Yaw = 0.35f; // nach Norden, leicht nach Westen
        s.Player.Body.Pitch = -0.45;
        await Seconds(0.8);
        Shot("128_saege_drahtzieher_nah");

        // nah: Pumpe, Förderband und Greifer von Norden
        s.Player.Body.Position = new Vec3d(feet.X - 3.0, feet.Y + 2.4, feet.Z - 6.2);
        s.Player.Body.Yaw = MathF.PI; // nach Süden
        s.Player.Body.Pitch = -0.5;
        await Seconds(0.8);
        Shot("129_pumpe_greifer_nah");

        // nah: Blasebalg an der Esse
        s.Player.Body.Position = new Vec3d(feet.X - 4.0, feet.Y + 1.4, feet.Z + 2.6);
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -0.5;
        await Seconds(0.6);
        Shot("130_blasebalg_nah");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }

    /// <summary>
    /// Teil 6: Öfen, Behälter und Kleinteile als Modelle in zwei Reihen: hinten Esse (brennend, mit Blasebalg), Rennofen mit Kamin,
    /// Schmelzofen, Fass, Vorratsgefäß; vorn drei Truhen, Legenest, Futtertrog, Öllampe, Hebel aus und an, Rieselrohr, Lagermelder.
    /// </summary>
    private async Task PropsShowcase(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -8; a <= -1; a++)
        for (int sd = -7; sd <= 7; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        var props = new (BlockPos Pos, ushort Id)[]
        {
            (At(-6, -6), BlockIds.ForgeLit), (At(-6, -5), Facings.Make(BlockIds.Bellows, 3)), (At(-6, -3), BlockIds.BloomeryLit),
            (At(-6, -3, 1), BlockIds.BloomeryChimney), (At(-6, -1), BlockIds.Forge), (At(-6, 1), BlockIds.SmelterLit), (At(-6, 3), BlockIds.Smelter),
            (At(-6, 5), BlockIds.Barrel), (At(-6, 6), BlockIds.Vessel),
            (At(-3, -6), BlockIds.Chest), (At(-3, -5), BlockIds.InputChest), (At(-3, -4), BlockIds.OutputChest), (At(-3, -2), BlockIds.Henbox),
            (At(-3, 0), BlockIds.Trough), (At(-3, 2), BlockIds.OilLamp), (At(-3, 3), BlockIds.Lever), (At(-3, 4), BlockIds.LeverOn),
            (At(-3, 5), BlockIds.IrrigatorWet), (At(-3, 6), BlockIds.StorageAlarmOn),
        };
        server.SetBlocks(props);
        await Until(() => props.All(p => s.Client.World.GetBlock(p.Pos) == p.Id), 3, "Modelle stehen");
        await Seconds(0.5);
        foreach (var (p, id) in props)
            if (Selfcraft.Core.Meshing.Models.Block(id) is not { Count: >= 2 }) Fail($"{BlockRegistry.Get(id).Name} ist kein Modell");

        s.Player.Body.Position = new Vec3d(feet.X + 1.5, feet.Y + 2.6, feet.Z + 0.5);
        s.Player.Body.Yaw = MathF.PI / 2; // nach Westen (−X)
        s.Player.Body.Pitch = -0.45;
        await Seconds(1.2);
        Shot("131_oefen_behaelter");

        // nah: Öfen
        s.Player.Body.Position = new Vec3d(feet.X - 3.2, feet.Y + 1.8, feet.Z - 1.5);
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -0.35;
        await Seconds(0.8);
        Shot("132_oefen_nah");

        // nah: Kleinteile
        s.Player.Body.Position = new Vec3d(feet.X - 0.8, feet.Y + 1.2, feet.Z + 3.5);
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -0.5;
        await Seconds(0.8);
        Shot("133_kleinteile_nah");

        // Nacht: Glut, Lampe und Feuer leuchten im Modell
        s.Client.SendChat("/zeit 22");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 22) < 0.2, 3, "Zeit auf 22 Uhr");
        s.Player.Body.Position = new Vec3d(feet.X + 1.5, feet.Y + 2.6, feet.Z + 0.5);
        s.Player.Body.Pitch = -0.45;
        await Seconds(1.5);
        Shot("134_oefen_nacht");
        s.Client.SendChat("/zeit 12");
        await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 12) < 0.2, 3, "Zeit zurück auf 12 Uhr");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }

    /// <summary>
    /// Teil 8: die letzten Kästen als Modelle. Gussformen, Zementierkisten, Lagerschränke und Lagerzugang mit Leitung zur Truhe;
    /// ein Wasserrohr mit Abzweig nach oben; ein Flechtzaun mit Ecke, Tür und Mauer; eine offene Eisentür und eine einfache Tür.
    /// </summary>
    private async Task LastBoxes(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -8; a <= -1; a++)
        for (int sd = -7; sd <= 7; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        ushort Door(ushort kind, int facing, bool open, bool upper) => Doors.Make(kind, facing, open, upper);
        var fence = At(-3, 1);
        var parts = new (BlockPos Pos, ushort Id)[]
        {
            (At(-6, -6), BlockIds.CastingMold), (At(-6, -5), BlockIds.CastingMoldHot),
            (At(-6, -3), BlockIds.CementationFurnace), (At(-6, -2), BlockIds.CementationFurnaceLit),
            (At(-6, 0), BlockIds.Terminal1), (At(-6, 1), BlockIds.Terminal2), (At(-6, 2), BlockIds.Terminal3), (At(-6, 3), BlockIds.Terminal4),
            (At(-6, 5), BlockIds.StoragePort), (At(-5, 5), BlockIds.StoragePipe), (At(-4, 5), BlockIds.StoragePipe), (At(-4, 6), BlockIds.Chest),
            (At(-3, -6), BlockIds.WaterPipe), (At(-3, -5), BlockIds.WaterPipe), (At(-3, -4), BlockIds.WaterPipe), (At(-3, -3), BlockIds.WaterPipe),
            (At(-3, -4, 1), BlockIds.WaterPipe), (At(-3, -4, 2), BlockIds.WaterPipe),
            (At(-3, 0), BlockIds.WattleFence), (fence, BlockIds.WattleFence), (At(-3, 2), BlockIds.WattleFence),
            (At(-3, 3), Door(BlockIds.WoodDoor, 1, false, false)), (At(-3, 3, 1), Door(BlockIds.WoodDoor, 1, false, true)),
            (At(-3, 4), BlockIds.WattleFence), (At(-3, 5), BlockIds.BrickWall), (At(-2, 0), BlockIds.WattleFence), (At(-1, 0), BlockIds.WattleFence),
            (At(-1, -6), Door(BlockIds.IronDoor, 2, true, false)), (At(-1, -6, 1), Door(BlockIds.IronDoor, 2, true, true)),
            (At(-1, -4), Door(BlockIds.CrudeDoor, 2, false, false)), (At(-1, -4, 1), Door(BlockIds.CrudeDoor, 2, false, true)),
        };
        server.SetBlocks(parts);
        await Until(() => parts.All(p => s.Client.World.GetBlock(p.Pos) == p.Id), 3, "Teile stehen");
        await Seconds(0.5);
        foreach (var (p, id) in parts)
        {
            var def = BlockRegistry.Get(id);
            if (def.Render == RenderKind.Box) Fail($"{def.Name} ist noch ein Kasten");
            if (def.Render == RenderKind.Model && Selfcraft.Core.Meshing.Models.Block(id) is not { Count: >= 2 }) Fail($"{def.Name} ist kein Modell");
        }
        int mask = Selfcraft.Core.Meshing.Models.ConnectMask(BlockIds.WattleFence, (dx, dy, dz) => s.Client.World.GetBlock(fence.Offset(dx, dy, dz)));
        if ((mask & 0b110011) != 0b110000) Fail($"Flechtzaun in der Reihe verbindet sich falsch (Maske {mask})");
        Note($"Zaun in der Reihe: Maske {mask}");

        s.Player.Body.Position = new Vec3d(feet.X + 1.5, feet.Y + 2.6, feet.Z + 0.5);
        s.Player.Body.Yaw = MathF.PI / 2; // nach Westen (−X)
        s.Player.Body.Pitch = -0.45;
        await Seconds(1.2);
        Shot("139_letzte_kaesten");

        // nah: Gussformen, Zementierkisten, Lagerschränke
        s.Player.Body.Position = new Vec3d(feet.X - 3.6, feet.Y + 1.7, feet.Z - 1.5);
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -0.35;
        await Seconds(0.8);
        Shot("140_formen_schraenke_nah");

        // nah: Zaun mit Tür und Mauer, Lagerleitung
        s.Player.Body.Position = new Vec3d(feet.X + 0.2, feet.Y + 1.9, feet.Z + 3.0);
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -0.3;
        await Seconds(0.8);
        Shot("141_zaun_tuer_leitung");

        // nah: Wasserrohr, offene Eisentür, einfache Tür
        s.Player.Body.Position = new Vec3d(feet.X + 1.2, feet.Y + 1.9, feet.Z - 4.5);
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -0.3;
        await Seconds(0.8);
        Shot("142_rohr_tueren");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }

    /// <summary>
    /// Flimmern: Wasserräder, Windrotor, Handmühle, Winkelgetriebe, Verteilergetriebe und runde Körper (Fass, Rennofen, Gefäß) nah und
    /// schräg, wo vorher Flächen in einer Ebene lagen (Kranz, Schaufeln, Läuferstein, Zahnrad, Deckel).
    /// </summary>
    private async Task NoFlicker(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -12; a <= -1; a++)
        for (int sd = -9; sd <= 9; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 7; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        var parts = new (BlockPos Pos, ushort Id)[]
        {
            (At(-7, -5, 2), Rotors.Make(RotorKind.WaterSmall, 0, 0)),
            (At(-10, 2, 3), Rotors.Make(RotorKind.WaterLarge, 0, Rotors.LargeWheelStages)),
            (At(-7, 7, 2), Rotors.Make(RotorKind.WindSmall, 0, 1)), (At(-6, 7, 2), BlockIds.Axle),
            (At(-3, -3), BlockIds.Millstone), (At(-3, -1), PowerNet.Gear(0, 4)), (At(-3, 0), BlockIds.Distributor),
            (At(-3, 2), BlockIds.Barrel), (At(-3, 3), BlockIds.Bloomery), (At(-3, 4), BlockIds.Vessel),
        };
        server.SetBlocks(parts);
        await Until(() => parts.All(p => s.Client.World.GetBlock(p.Pos) == p.Id), 3, "Teile stehen");
        await Seconds(0.8);

        s.Player.Body.Position = new Vec3d(feet.X + 1.5, feet.Y + 3.2, feet.Z + 0.5);
        s.Player.Body.Yaw = MathF.PI / 2; // nach Westen (−X)
        s.Player.Body.Pitch = -0.3;
        await Seconds(1.2);
        Shot("143_flimmern_uebersicht");

        // nah und schräg: Handmühle, Winkelgetriebe, Verteilergetriebe
        s.Player.Body.Position = new Vec3d(feet.X - 1.4, feet.Y + 1.3, feet.Z - 0.6);
        s.Player.Body.Yaw = MathF.PI / 2 + 0.35f;
        s.Player.Body.Pitch = -0.55;
        await Seconds(0.8);
        Shot("144_muehle_getriebe_nah");

        // nah: Kranz und Schaufeln des kleinen Wasserrads
        s.Player.Body.Position = new Vec3d(feet.X - 4.2, feet.Y + 2.4, feet.Z - 3.2);
        s.Player.Body.Yaw = MathF.PI / 2 + 0.5f;
        s.Player.Body.Pitch = -0.1;
        await Seconds(0.8);
        Shot("145_wasserrad_nah");

        // von oben: Deckel von Fass, Rennofen und Gefäß
        s.Player.Body.Position = new Vec3d(feet.X - 1.2, feet.Y + 2.6, feet.Z + 3.2);
        s.Player.Body.Yaw = MathF.PI / 2;
        s.Player.Body.Pitch = -1.0;
        await Seconds(0.8);
        Shot("146_deckel_von_oben");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }

    /// <summary>
    /// Teil 7: Gegenstände in 3D. Am Boden liegen Werkzeug, Barren, Körner, Fackel, Bretter (Würfel) und eine Truhe (Modell); in der
    /// Hand erst die Spitzhacke in Ruhe, dann beim Ausholen, dann ein Block.
    /// </summary>
    private async Task ItemsIn3D(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -6; a <= 1; a++)
        for (int sd = -4; sd <= 4; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 3; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        await Seconds(0.3);

        ushort[] items = [ItemIds.FlintAxe, ItemIds.CopperIngot, ItemIds.Wheat, BlockIds.Torch, BlockIds.Planks, BlockIds.Chest];
        for (int i = 0; i < items.Length; i++)
            server.DropItemForTest(new Vec3d(feet.X - 2.5, feet.Y + 0.2, feet.Z - 2.5 + i), new ItemStack(items[i], i == 2 ? 5 : 1));
        await Until(() => items.All(id => s.Client.Entities.Values.Any(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == id)), 3,
            "Gegenstände liegen");

        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.FlintAxe, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(BlockIds.Planks, 10));
        // erst das Inventar abwarten: es trägt das gemerkte Fach des Servers (aus früheren Schritten) und überschriebe sonst die Wahl
        await Until(() => s.Client.Inventory[0].Id == ItemIds.FlintAxe && s.Client.Inventory[1].Id == BlockIds.Planks, 3, "Beil und Bretter im Inventar");
        s.Client.SelectSlot(0);
        await Until(() => s.Player.HeldShown == ItemIds.FlintAxe, 3, "Beil in der Hand");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Yaw = MathF.PI / 2; // nach Westen (−X)
        s.Player.Body.Pitch = -0.6;
        await Seconds(1.2);
        Shot("135_gegenstaende_boden");
        Note($"liegend: {string.Join(", ", items.Select(id => $"{ItemRegistry.Get(id).Name} {Selfcraft.Core.Meshing.Models.LookOf(id)}"))}");

        s.Player.Body.Pitch = -0.1;
        await Seconds(0.5);
        Shot("136_hand_ruhe");
        s.Player.SwingHand();
        await Until(() => s.Player.HeldSwing > 0.7, 1, "Hand holt aus");
        Shot("137_hand_schlag");
        await Until(() => s.Player.HeldSwing == 0, 2, "Hand wieder in Ruhe");

        s.Client.SelectSlot(1);
        await Until(() => s.Player.HeldShown == BlockIds.Planks, 3, "Bretter in der Hand");
        await Seconds(0.5);
        Shot("138_hand_block");

        s.Client.SelectSlot(0);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }

    /// <summary>Anteil der Bildpunkte, die sich zwischen zwei gleich großen Bildern deutlich unterscheiden.</summary>
    private static double ChangedShare(Image a, Image b)
    {
        if (a.GetFormat() != b.GetFormat()) b.Convert(a.GetFormat());
        byte[] x = a.GetData(), y = b.GetData();
        int step = a.GetFormat() == Image.Format.Rgba8 ? 4 : 3, n = Math.Min(x.Length, y.Length) / step, diff = 0;
        for (int i = 0; i < n; i++)
        {
            int o = i * step;
            if (Math.Abs(x[o] - y[o]) + Math.Abs(x[o + 1] - y[o + 1]) + Math.Abs(x[o + 2] - y[o + 2]) > 30) diff++;
        }
        return n == 0 ? 0 : (double)diff / n;
    }
}
