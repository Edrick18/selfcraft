using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Schritt 6, Fördern und Rohre. Förderband: eine Dampfmaschine treibt eine Reihe Bänder nach Osten; Gegenstände fahren darauf, der Spieler
/// stellt sich auf das Band und wird mitgenommen. Rutsche: drei Rutschen als Treppe unter einem Trichter, Feuerstein rutscht hinab in eine Truhe.
/// Greifer: Am Ende eines Bands hebt der Arm, was ankommt, in eine Truhe.
/// </summary>
public partial class Probe
{
    private async Task ConveyorBelt(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -10; a <= -1; a++)
        for (int sd = -4; sd <= 5; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 5; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        // Dampfmaschine nördlich an der Bandrolle am Anfang (Rückseite nach Süden zur Welle der Rolle), Wasser darunter; dahinter fünf Bänder
        // nach Osten: nur die Rolle nimmt Kraft an, die ganze Bahn läuft mit
        var engine = At(-9, -1);
        var build = new List<(BlockPos, ushort)> { (engine, Facings.Make(BlockIds.SteamEngine, 2)), (engine.Offset(0, -1, 0), BlockIds.Water),
            (At(-9, 0), Facings.Make(BlockIds.BeltRoller, 1)) };
        for (int a = -8; a <= -4; a++) build.Add((At(a, 0), Facings.Make(BlockIds.Conveyor, 1)));
        server.SetBlocks([.. build]);
        await Until(() => build.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 3, "Bänder und Dampfmaschine stehen");
        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 16));
        server.LightForTest(engine);
        var first = At(-9, 0);
        await Until(() => s.RotorView.BeltSpeedAt(At(-5, 0)) is > 1, 6, "Bahn läuft (das letzte Band dreht mit der Rolle am Anfang)");
        float spin = s.RotorView.BeltSpeedAt(At(-5, 0))!.Value;
        Note($"Drehzahl am Band {spin:0.00}/s, Riemen {Belt.Speed(spin):0.00} Blöcke/s");

        // Gegenstände auf das Band legen (sie liegen auf der oberen Bahn, 13 Pixel hoch), dann von schräg oben fotografieren
        server.DropItemForTest(new Vec3d(first.X + 0.5, first.Y + 1.05, first.Z + 0.5), new ItemStack(BlockIds.Log, 1));
        server.DropItemForTest(new Vec3d(first.X + 1.5, first.Y + 1.05, first.Z + 0.5), new ItemStack(ItemIds.CopperIngot, 1));
        var stand = At(-5, 3);
        var pillar = Enumerable.Range(0, 3).Select(i => (stand.Offset(0, i, 0), BlockIds.Stone)).ToArray();
        server.SetBlocks(pillar);
        await Until(() => s.Client.World.GetBlock(stand.Offset(0, 2, 0)) == BlockIds.Stone, 3, "Kamerasäule");
        s.Player.Body.Position = new Vec3d(stand.X + 0.5, stand.Y + 3, stand.Z + 0.5);
        await AimAt(s, At(-7, 0), 8, 12, 8);
        await Seconds(1.2);
        Shot("166_foerderband");

        // nah an der Seite: die Schlaufe mit Lederkante und Leisten, an der Bandrolle die Scheibe
        server.SetBlocks([.. pillar.Select(p => (p.Item1, BlockIds.Air))]);
        s.Player.Body.Position = new Vec3d(At(-6, 2).X + 0.5, feet.Y, At(-6, 2).Z + 0.2);
        await AimAt(s, At(-6, 0), 8, 6, 14);
        await Seconds(0.8);
        Shot("167_foerderband_nah");

        // mitfahren: der Riemen reicht bis 13 Pixel (mehr als die halbe Stufe, die man ohne Sprung nimmt), der Spieler fällt von oben darauf; eine Sekunde stehen bleiben
        var onBelt = new Vec3d(At(-8, 0).X + 0.5, feet.Y + 1, At(-8, 0).Z + 0.5);
        s.Player.Body.Position = onBelt;
        s.Player.Body.Velocity = Vec3d.Zero;
        s.Player.Body.Yaw = -Math.PI / 2; // nach Osten, in Laufrichtung
        s.Player.Body.Pitch = -0.35;
        await Seconds(0.3);
        double x0 = s.Player.Body.Position.X;
        await Seconds(1.0);
        double moved = s.Player.Body.Position.X - x0;
        Note($"Spieler auf dem Band: {moved:0.00} Blöcke in 1 s (Riemen {Belt.Speed(spin):0.00})");
        if (moved < Belt.Speed(spin) * 0.7 || Math.Abs(s.Player.Body.Position.Z - onBelt.Z) > 0.05) Fail("Band trägt den Spieler nicht richtig");
        Shot("168_auf_dem_band");
        await Until(() => s.Player.Body.Position.X > At(-4, 0).X + 1, 6, "Spieler bis ans Ende getragen");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }

    /// <summary>
    /// Band als Schräge: eine Bahn aus Bandrolle unten, vier steigenden Bändern und Bandrolle oben (45 Grad), die untere Rolle treibt eine Dampfmaschine.
    /// Ein Stamm fährt hinauf in die Truhe oben; der Spieler wird auf der Schräge mitgenommen (nach vorn und nach oben).
    /// </summary>
    private async Task BeltSlope(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -10; a <= -1; a++)
        for (int sd = -4; sd <= 5; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 6; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        var engine = At(-9, -1);
        var chest = At(-3, 0, 5);
        var build = new List<(BlockPos, ushort)> { (engine, Facings.Make(BlockIds.SteamEngine, 2)), (engine.Offset(0, -1, 0), BlockIds.Water),
            (At(-9, 0), Facings.Make(BlockIds.BeltRoller, 1)), (At(-4, 0, 5), Facings.Make(BlockIds.BeltRoller, 1)), (chest, BlockIds.Chest) };
        for (int i = 1; i <= 4; i++) build.Add((At(-9 + i, 0, i), Facings.Make(BlockIds.ConveyorUp, 1)));
        for (int up = 0; up <= 4; up++) build.Add((At(-4, 0, up), BlockIds.Stone));
        for (int up = 0; up <= 4; up++) build.Add((At(-3, 0, up), BlockIds.Stone));
        server.SetBlocks([.. build]);
        await Until(() => build.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 3, "Schräge, Rollen, Truhe und Dampfmaschine stehen");
        server.PutInContainerForTest(engine, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 16));
        server.LightForTest(engine);
        await Until(() => s.RotorView.BeltSpeedAt(At(-5, 0, 4)) is > 1, 6, "Schräge läuft (das letzte Band dreht mit der unteren Rolle)");
        float spin = s.RotorView.BeltSpeedAt(At(-5, 0, 4))!.Value;
        Note($"Schräge: Drehzahl {spin:0.00}/s, Riemen {Belt.Speed(spin):0.00} Blöcke/s");

        // Überblick von der Seite und schräg von oben
        var first = At(-9, 0);
        server.DropItemForTest(new Vec3d(first.X + 0.5, first.Y + 1.05, first.Z + 0.5), new ItemStack(BlockIds.Log, 1));
        var stand = At(-6, 4);
        var pillar = Enumerable.Range(0, 5).Select(i => (stand.Offset(0, i, 0), BlockIds.Stone)).ToArray();
        server.SetBlocks(pillar);
        await Until(() => s.Client.World.GetBlock(stand.Offset(0, 4, 0)) == BlockIds.Stone, 3, "Kamerasäule");
        s.Player.Body.Position = new Vec3d(stand.X + 0.5, stand.Y + 5, stand.Z + 0.5);
        await AimAt(s, At(-6, 0, 2), 8, 8, 8);
        await Seconds(0.6);
        Shot("290_schraege_seite");
        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5); // vorher herunter, sonst fällt man von der Säule
        s.Player.Body.Velocity = Vec3d.Zero;
        server.SetBlocks([.. pillar.Select(p => (p.Item1, BlockIds.Air))]);

        // der Stamm fährt hinauf und landet in der Truhe
        bool arrived() => server.ContainerSlotsForTest(chest).Any(c => !c.IsEmpty && c.Id == BlockIds.Log);
        await Until(arrived, 15, "Stamm fährt die Schräge hinauf und liegt in der Truhe oben");

        // der Spieler fällt auf die zweite Schrägzelle und wird mitgenommen: nach vorn und nach oben
        var cell = At(-7, 0, 2);
        s.Player.Body.Position = new Vec3d(cell.X + 0.5, cell.Y + 2.2, cell.Z + 0.5);
        s.Player.Body.Velocity = Vec3d.Zero;
        s.Player.Body.Yaw = -Math.PI / 2;
        s.Player.Body.Pitch = -0.2;
        await Seconds(0.4);
        var p0 = s.Player.Body.Position;
        await Seconds(0.8);
        var p1 = s.Player.Body.Position;
        Note($"Spieler auf der Schräge: vor {p1.X - p0.X:0.00}, hinauf {p1.Y - p0.Y:0.00} Blöcke in 0,8 s (Riemen {Belt.Speed(spin):0.00})");
        if (p1.X - p0.X < 0.3 || p1.Y - p0.Y < 0.2 || Math.Abs(p1.Z - p0.Z) > 0.1) Fail("Schräge trägt den Spieler nicht nach vorn und oben");
        Shot("291_auf_der_schraege");
        await Until(() => s.Player.Body.Position.Y > At(-4, 0, 5).Y + 0.7, 8, "Spieler bis auf die obere Rolle getragen");
        Shot("292_oben_an_der_schraege");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }

    private async Task GrabberArm(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -10; a <= -1; a++)
        for (int sd = -4; sd <= 5; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 5; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        // Was frühere Schritte liegen ließen (das Förderband davor wirft Stamm und Barren am Ende ab), zählt nicht mit
        int Loose() => server.LooseItemCount(BlockIds.Log) + server.LooseItemCount(ItemIds.CopperIngot);
        int leftBefore = Loose();

        // Dampfmaschine → Bandrolle und drei Bänder nach Osten → Greifer am Ende (nach Osten) → Truhe; den Greifer treibt eine zweite Dampfmaschine
        // zwei Blöcke südlich über drei Winkelgetriebe von oben (Wasser jeweils im Boden unter der Maschine)
        var engine = At(-9, -1);
        var grabber = At(-5, 0);
        var chest = At(-4, 0);
        var engine2 = At(-5, 2);
        var build = new List<(BlockPos, ushort)>
        {
            (engine, Facings.Make(BlockIds.SteamEngine, 2)), (engine.Offset(0, -1, 0), BlockIds.Water),
            (grabber, Facings.Make(BlockIds.Grabber, 1)), (chest, BlockIds.Chest),
            (engine2, Facings.Make(BlockIds.SteamEngine, 0)), (engine2.Offset(0, -1, 0), BlockIds.Water),
            (At(-5, 1), PowerNet.Gear(4, 2)), (At(-5, 1, 1), PowerNet.Gear(3, 5)), (At(-5, 0, 1), PowerNet.Gear(4, 3)),
        };
        build.Add((At(-9, 0), Facings.Make(BlockIds.BeltRoller, 1))); // die Rolle am Anfang nimmt die Kraft von der Dampfmaschine, die Bänder dahinter laufen mit
        for (int a = -8; a <= -6; a++) build.Add((At(a, 0), Facings.Make(BlockIds.Conveyor, 1)));
        server.SetBlocks([.. build]);
        await Until(() => build.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 3, "Band, Greifer und Dampfmaschinen stehen");
        foreach (var e in new[] { engine, engine2 })
        {
            server.PutInContainerForTest(e, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 16));
            server.LightForTest(e);
        }
        await Until(() => server.PowerAt(grabber) is { Supply: > 0, Ratio: > 0.99 } && s.RotorView.SpeedAt(grabber) is > 1, 6, "Greifer hat Kraft und dreht");

        var first = At(-9, 0);
        for (int i = 0; i < 4; i++)
            server.DropItemForTest(new Vec3d(first.X + 0.3 + i * 0.45, first.Y + 1.05, first.Z + 0.5), new ItemStack(i % 2 == 0 ? BlockIds.Log : ItemIds.CopperIngot, 1));

        // nah von Norden (die Getriebe stehen südlich): Bandende, Arm und Truhe
        var stand = At(-5, -2);
        var pillar = Enumerable.Range(0, 1).Select(i => (stand.Offset(0, i, 0), BlockIds.Stone)).ToArray();
        server.SetBlocks(pillar);
        await Until(() => s.Client.World.GetBlock(stand) == BlockIds.Stone, 3, "Kamerasäule");
        s.Player.Body.Position = new Vec3d(stand.X + 0.5, stand.Y + 1, stand.Z + 0.5);
        await AimAt(s, grabber, 8, 4, 8);
        // auf eine Stellung warten, in der der Arm nach hinten zum Band greift
        await Until(() => s.RotorView.DrivenAt(grabber) is > 70, 6, "Arm greift nach hinten");
        Note($"Arm: {s.RotorView.DrivenAt(grabber):0}° (hinten +90, vorn −90)");
        Shot("171_greifer_hinten");
        await Until(() => s.RotorView.DrivenAt(grabber) is < -70, 6, "Arm legt vorn ab");
        Note($"Arm: {s.RotorView.DrivenAt(grabber):0}°");
        Shot("172_greifer_vorn");

        int Count(ushort id) => server.ContainerSlotsForTest(chest).Where(x => x.Id == id).Sum(x => x.Count);
        await Seconds(3);
        Note($"Truhe: {Count(BlockIds.Log)} Stämme, {Count(ItemIds.CopperIngot)} Barren; lose: " + string.Join(", ", s.Client.Entities.Values
            .Where(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item).Select(e => $"{e.ItemId}×{e.Count} ({e.Position.X - feet.X:0.00}, {e.Position.Y - feet.Y:0.00}, {e.Position.Z - feet.Z:0.00})")));
        await Until(() => Count(BlockIds.Log) == 2 && Count(ItemIds.CopperIngot) == 2, 15, "der Arm hebt alles vom Band in die Truhe");
        if (Loose() > leftBefore) Fail("es liegt noch etwas herum");
        server.SetBlocks([.. pillar.Select(p => (p.Item1, BlockIds.Air))]);

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }

    /// <summary>
    /// Schritt 6, Teil 4: Wasserrohre mit Anschlüssen und Mengen. Eine Dampfmaschine über Wasser treibt von oben die Pumpe; deren Auslauf
    /// gibt nach Osten in drei Rohre, an deren Ende eine zweite Dampfmaschine (ohne Wasser daneben) am Speisewasserstutzen hängt; vom
    /// mittleren Rohr gehen fünf Rieselrohre nach Norden. 60 l/min reichen für die Dampfmaschine (20) und vier Rieselrohre (je 10), das
    /// fernste bleibt trocken.
    /// </summary>
    private async Task WaterPipes(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -10; a <= -1; a++)
        for (int sd = -6; sd <= 4; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 5; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        var engineA = At(-9, 2);
        var pump = At(-9, 0);
        var engineB = At(-5, 0);
        var irrigators = Enumerable.Range(1, 5).Select(k => At(-7, -k)).ToArray();
        var build = new List<(BlockPos, ushort)>
        {
            (engineA, Facings.Make(BlockIds.SteamEngine, 0)), (engineA.Offset(0, -1, 0), BlockIds.Water),
            (At(-9, 1), PowerNet.Gear(4, 2)), (At(-9, 1, 1), PowerNet.Gear(3, 5)), (At(-9, 0, 1), PowerNet.Gear(4, 3)),
            (pump, Facings.Make(BlockIds.Pump, 1)), (pump.Offset(0, -1, 0), BlockIds.Water),
            (At(-8, 0), BlockIds.WaterPipe), (At(-7, 0), BlockIds.WaterPipe), (At(-6, 0), BlockIds.WaterPipe),
            (engineB, Facings.Make(BlockIds.SteamEngine, 2)),
        };
        build.AddRange(irrigators.Select(p => (p, BlockIds.Irrigator)));
        server.SetBlocks([.. build]);
        await Until(() => build.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 3, "Pumpe, Rohre, Dampfmaschinen und Rieselrohre stehen");
        foreach (var e in new[] { engineA, engineB })
        {
            server.PutInContainerForTest(e, ContainerRules.FuelSlot, new ItemStack(ItemIds.Coal, 16));
            server.LightForTest(e);
        }
        await Until(() => server.PowerAt(pump) is { Ratio: > 0.99 } && server.WaterAt(pump) is { Supply: > 59 }, 6, "Pumpe hat volle Kraft und fördert 60 l/min");
        await Until(() => server.PowerAt(engineB).Supply == Mechanics.SteamEnginePower, 5, "zweite Dampfmaschine bekommt Wasser über die Rohre und läuft");
        await Until(() => irrigators.Take(4).All(p => s.Client.World.GetBlock(p) == BlockIds.IrrigatorWet) && s.Client.World.GetBlock(irrigators[4]) == BlockIds.Irrigator,
            5, "vier Rieselrohre nass, das fernste trocken");
        var share = server.WaterAt(pump)!.Value;
        Note($"Wassernetz: {share.Supply:0} l/min gefördert, {share.Demand:0} l/min gebraucht; Dampfmaschine: {server.WaterAt(engineB)?.Got:0} l/min, fernstes Rieselrohr: {server.WaterAt(irrigators[4])?.Got:0} l/min");
        if (share.Demand != 70) Fail("Abnehmer brauchen nicht 70 l/min");

        // von Nordosten schräg oben: Pumpe mit Antrieb, Rohre, zweite Dampfmaschine, die Reihe Rieselrohre
        var stand = At(-3, -5);
        var pillar = Enumerable.Range(0, 3).Select(i => (stand.Offset(0, i, 0), BlockIds.Stone)).ToArray();
        server.SetBlocks(pillar);
        await Until(() => s.Client.World.GetBlock(stand.Offset(0, 2, 0)) == BlockIds.Stone, 3, "Kamerasäule");
        s.Player.Body.Position = new Vec3d(stand.X + 0.5, stand.Y + 3, stand.Z + 0.5);
        await AimAt(s, At(-7, -1), 8, 0, 8);
        await Seconds(1.5);
        Shot("173_wassernetz");
        server.SetBlocks([.. pillar.Select(p => (p.Item1, BlockIds.Air))]);

        // nah und etwas von oben: nasse Rieselrohre mit Strahlen, das fernste trocken
        var step = At(-5, -4);
        server.SetBlocks((step, BlockIds.Stone));
        await Until(() => s.Client.World.GetBlock(step) == BlockIds.Stone, 3, "Tritt");
        s.Player.Body.Position = new Vec3d(step.X + 0.5, step.Y + 1, step.Z + 0.5);
        await AimAt(s, irrigators[3], 8, 0, 8);
        await Seconds(1.2);
        Shot("174_rieselrohre");
        server.SetBlocks((step, BlockIds.Air));

        // Fenster der Pumpe: Menge im Netz
        s.Player.Body.Position = new Vec3d(At(-8, -1).X + 0.5, feet.Y, At(-8, -1).Z + 0.5);
        await AimAt(s, pump, 8, 8, 8);
        await Seconds(0.3);
        s.Client.UseBlock(pump);
        await Until(() => s.Client.Container?.Kind == ContainerKind.Pump, 3, "Pumpe öffnet ihr Fenster");
        await Seconds(0.6);
        string info = s.Client.Container!.Info;
        Note("Pumpe: " + info.Replace("\n", " / "));
        if (!info.Contains("fördert 60 l/min") || !info.Contains("70 l/min")) Fail("Pumpenfenster zeigt die Mengen nicht");
        Shot("175_pumpe_fenster");
        s.SetInventoryOpen(false);

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }

    /// <summary>
    /// Lagerbrett an der Leitung (wie ein Terminal am Kabel): eine Lagerleitung vor dem Spieler mit einer Truhe am Ende. Das Lagerbrett
    /// steckt der Spieler selbst mit Rechtsklick an die Seite der Leitung, Lagerbuch, Lagerkontor und Lagerhaus sitzen an weiteren Seiten
    /// (eines oben). Nah und von schräg oben, dann das Lagerhaus-Fenster über die Platte geöffnet.
    /// </summary>
    private async Task StorageBoardOnPipe(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -8; a <= -1; a++)
        for (int sd = -4; sd <= 4; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        // Leitung quer vor dem Spieler (Westen), eine Lage über dem Boden auf Pfosten, am Ende eine Truhe auf dem Boden
        var pipes = Enumerable.Range(-2, 4).Select(sd => At(-4, sd, 1)).ToArray();
        var chest = At(-4, 2);
        var build = new List<(BlockPos, ushort)> { (At(-4, 2, 1), BlockIds.StoragePipe), (chest, BlockIds.Chest) };
        build.AddRange(pipes.Select(p => (p, BlockIds.StoragePipe)));
        build.AddRange(pipes.Select(p => (p.Offset(0, -1, 0), BlockIds.Stone)));
        server.SetBlocks([.. build]);
        await Until(() => build.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 3, "Leitung und Truhe");
        server.PutInContainerForTest(chest, 0, new ItemStack(BlockIds.Log, 32));
        server.PutInContainerForTest(chest, 1, new ItemStack(ItemIds.Flint, 20));
        server.PutInContainerForTest(chest, 2, new ItemStack(ItemIds.Berries, 12));

        // das Lagerbrett selbst anstecken: Ostseite (zum Spieler)
        s.Client.SendChat("/gib storage_board 1");
        await Until(() => s.Client.Inventory.CountOf(BlockIds.Terminal1) == 1, 3, "Lagerbrett bekommen");
        s.Client.SelectSlot(Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == BlockIds.Terminal1));
        s.Player.Body.Position = new Vec3d(At(-2, -2).X + 0.5, feet.Y, At(-2, -2).Z + 0.5);
        await AimAt(s, pipes[0], 16, 8, 8);
        await Seconds(0.5);
        Shot("176_lagerbrett_in_der_hand");
        s.Client.AttachToPipe(pipes[0], 0);
        await Until(() => s.Client.World.GetBlock(pipes[0]) == StorageParts.Make(1, 0), 3, "Lagerbrett sitzt an der Leitung");
        var more = new[] { (pipes[1], StorageParts.Make(2, 0)), (pipes[2], StorageParts.Make(3, 2)), (pipes[3], StorageParts.Make(4, 0)) };
        server.SetBlocks(more);
        await Until(() => more.All(m => s.Client.World.GetBlock(m.Item1) == m.Item2), 3, "Lagerbuch, Lagerkontor (oben), Lagerhaus");

        // von schräg oben vor der Leitung
        s.Player.Body.Position = new Vec3d(At(-1, 0).X + 0.5, feet.Y + 1, At(-1, 0).Z + 0.5);
        await AimAt(s, pipes[1], 16, 6, 16);
        await Seconds(1.2);
        Shot("177_lagerbretter_an_der_leitung");

        // nah: Lagerbrett und Lagerbuch
        s.Player.Body.Position = new Vec3d(At(-2, -1).X + 0.5, feet.Y, At(-2, -1).Z + 0.5);
        await AimAt(s, pipes[0], 16, 8, 16);
        await Seconds(1);
        Shot("178_lagerbrett_nah");

        // über die Platte öffnen: das Lager mit der Truhe
        s.Player.Body.Position = new Vec3d(At(-2, 1).X + 0.5, feet.Y, At(-2, 1).Z + 0.5);
        await AimAt(s, pipes[3], 16, 8, 8);
        s.Client.UseBlock(pipes[3]);
        await Until(() => s.Client.Terminal is { Tier: 4, Chests: 1 } t && t.Entries.Length >= 3 && s.InventoryScreen.IsOpen, 3, "Lagerhaus an der Leitung offen");
        await Seconds(0.5);
        Note($"Lagerhaus an der Leitung: {s.Client.Terminal!.Entries.Length} Sorten aus {s.Client.Terminal.Chests} Truhe");
        Shot("179_lagerhaus_fenster");
        s.SetInventoryOpen(false);
        await Seconds(0.3);

        // Abbauen nimmt erst die Platte ab
        s.Client.RequestBreak(pipes[1]);
        await Until(() => s.Client.World.GetBlock(pipes[1]) == BlockIds.StoragePipe, 3, "Lagerbuch ab, Leitung bleibt");

        // Lagerzugang selbst anstecken (an die freie Leitung), Lagermelder an die Leitung über der Truhe; er schlägt bei Beeren an
        s.Client.SendChat("/gib storage_port 1");
        await Until(() => s.Client.Inventory.CountOf(BlockIds.StoragePort) == 1, 3, "Lagerzugang bekommen");
        s.Client.SelectSlot(Array.FindIndex(s.Client.Inventory.Snapshot(), x => x.Id == BlockIds.StoragePort));
        s.Player.Body.Position = new Vec3d(At(-2, -1).X + 0.5, feet.Y, At(-2, -1).Z + 0.5);
        await AimAt(s, pipes[1], 16, 8, 8);
        await Seconds(0.3);
        s.Client.AttachToPipe(pipes[1], 0);
        await Until(() => s.Client.World.GetBlock(pipes[1]) == StorageParts.MakeFor(BlockIds.StoragePort, 0), 3, "Lagerzugang sitzt an der Leitung");
        var alarm = At(-4, 2, 1);
        server.SetBlocks((alarm, StorageParts.MakeFor(BlockIds.StorageAlarm, 0)));
        await Until(() => s.Client.World.GetBlock(alarm) == StorageParts.MakeFor(BlockIds.StorageAlarm, 0), 3, "Lagermelder an der Leitung");
        server.SetContainerSettingForTest(alarm, ItemIds.Berries, 100);
        await Until(() => s.Client.World.GetBlock(alarm) == StorageParts.MakeFor(BlockIds.StorageAlarmOn, 0), 4, "Lagermelder an der Leitung leuchtet");
        s.Player.Body.Position = new Vec3d(At(-1, 0).X + 0.5, feet.Y + 1, At(-1, 0).Z + 0.5);
        await AimAt(s, pipes[2], 16, 6, 8);
        await Seconds(1);
        Shot("180_zugang_und_melder_an_der_leitung");

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }

    private async Task ChuteSlide(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -10; a <= -1; a++)
        for (int sd = -4; sd <= 5; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 7; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        // Truhe → Trichter → drei Rutschen als Treppe nach Osten → Truhe eine Stufe unter der letzten
        ushort east = Facings.Make(BlockIds.Chute, 1);
        var source = At(-8, 0, 5);
        var chest = At(-5, 0, 0);
        var build = new List<(BlockPos, ushort)>
        {
            (source, BlockIds.Chest), (At(-8, 0, 4), BlockIds.Hopper), (At(-8, 0, 3), east), (At(-7, 0, 2), east), (At(-6, 0, 1), east), (chest, BlockIds.Chest),
        };
        for (int up = 0; up <= 2; up++) build.Add((At(-8, 0, up), BlockIds.Planks)); // Stützen
        build.Add((At(-7, 0, 1), BlockIds.Planks));
        build.Add((At(-7, 0, 0), BlockIds.Planks));
        build.Add((At(-6, 0, 0), BlockIds.Planks));
        server.SetBlocks([.. build]);
        await Until(() => build.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 3, "Rutschen stehen");
        // Was frühere Schritte liegen ließen (die Fabrik wirft Feuerstein ab), zählt nicht mit
        int leftBefore = server.LooseItemCount(ItemIds.Flint);
        Note($"Feuerstein vor den Rutschen lose: {leftBefore}");
        server.PutInContainerForTest(source, 0, new ItemStack(ItemIds.Flint, 12));

        // von der Seite (Süden): Feuerstein rutscht die Treppe hinab
        var stand = At(-6, 4);
        var pillar = Enumerable.Range(0, 2).Select(i => (stand.Offset(0, i, 0), BlockIds.Stone)).ToArray();
        server.SetBlocks(pillar);
        await Until(() => s.Client.World.GetBlock(stand.Offset(0, 1, 0)) == BlockIds.Stone, 3, "Kamerasäule");
        s.Player.Body.Position = new Vec3d(stand.X + 0.5, stand.Y + 2, stand.Z + 0.5);
        await AimAt(s, At(-7, 0, 2), 8, 6, 8);
        await Until(() => s.Client.Entities.Values.Count(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == ItemIds.Flint) >= 3, 6,
            "mehrere Feuersteine in den Rutschen");
        await Seconds(0.4);
        var inChutes = s.Client.Entities.Values.Where(e => e.Kind == Selfcraft.Core.Entities.EntityKind.Item && e.ItemId == ItemIds.Flint).ToList();
        Note("Feuerstein in den Rutschen: " + string.Join(", ", inChutes.Select(e => $"({e.Position.X - feet.X:0.00}, {e.Position.Y - feet.Y:0.00})")));
        Shot("169_rutschen");

        // nah von schräg oben auf die mittlere Rutsche (eigene Säule zwei Blöcke südlich)
        var near = At(-7, 2);
        var pillar2 = Enumerable.Range(0, 3).Select(i => (near.Offset(0, i, 0), BlockIds.Stone)).ToArray();
        server.SetBlocks(pillar2);
        await Until(() => s.Client.World.GetBlock(near.Offset(0, 2, 0)) == BlockIds.Stone, 3, "zweite Kamerasäule");
        s.Player.Body.Position = new Vec3d(near.X + 0.5, near.Y + 3, near.Z + 0.5);
        await AimAt(s, At(-7, 0, 2), 8, 6, 8);
        await Seconds(0.6);
        Shot("170_rutsche_nah");

        await Until(() => server.ContainerSlotsForTest(chest).Where(x => x.Id == ItemIds.Flint).Sum(x => x.Count) == 12, 15, "alle 12 Feuersteine unten in der Truhe");
        if (server.LooseItemCount(ItemIds.Flint) > leftBefore) Fail("Feuerstein liegt noch herum");
        server.SetBlocks([.. pillar.Concat(pillar2).Select(p => (p.Item1, BlockIds.Air))]);

        s.Player.Body.Position = new Vec3d(feet.X + 0.5, feet.Y, feet.Z + 0.5);
        s.Player.Body.Pitch = 0;
        s.Player.Body.Yaw = 0;
        await Seconds(0.3);
    }
}
