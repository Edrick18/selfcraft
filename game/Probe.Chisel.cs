using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Umbau Schritt 7, Teil 1: Meißeln. Eine Reihe aus Granit, Brettern, Eichenstamm, Ziegelmauer und Stein vor dem Spieler. Meißel in der
/// Hand, Hammer in der Nebenhand: erst echte Schläge über das Zielen (Rahmen um den Würfel, Breite 4 und 1), dann Formen: Treppe aus
/// Granit, Fenster in den Brettern, achteckiger Pfeiler aus dem Stamm, Bogen in der Mauer, feine Rille im Stein.
/// </summary>
public partial class Probe
{
    private async Task Chiseling(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -8; a <= -1; a++)
        for (int sd = -5; sd <= 5; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 4; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        // Reihe quer vor dem Spieler (Westen): je Material ein Block auf dem Boden
        ushort[] materials = [BlockIds.Granite, BlockIds.Planks, BlockIds.Log, BlockIds.BrickWall, BlockIds.Stone];
        var row = materials.Select((m, i) => (Pos: At(-4, -4 + 2 * i), Id: m)).ToArray();
        server.SetBlocks([.. row.Select(r => (r.Pos, r.Id))]);
        await Until(() => row.All(r => s.Client.World.GetBlock(r.Pos) == r.Id), 3, "Reihe zum Meißeln");

        // Meißel und Hammer: der Hammer kommt mit X in die Nebenhand
        ushort chisel = Chisels.Of(Metal.Copper), hammer = Metals.Tool(Metal.Copper, MetalTool.Hammer);
        server.SetSlotForTest("Probe", 0, new ItemStack(chisel, 1));
        server.SetSlotForTest("Probe", 1, new ItemStack(hammer, 1));
        await Until(() => s.Client.Inventory[0].Id == chisel && s.Client.Inventory[1].Id == hammer, 3, "Meißel und Hammer");
        s.Client.SelectSlot(1);
        await Seconds(0.2);
        s.Client.SwapHands();
        await Until(() => s.Client.OffHand.Id == hammer, 3, "Hammer in der Nebenhand");
        s.Client.SelectSlot(0);
        await Seconds(0.2);

        // Zielen mit Breite 4 auf die Oberseite des Granits: Rahmen um das Viertel, dann echte Schläge über das Zielen
        var granite = row[0].Pos;
        s.Player.Body.Position = new Vec3d(At(-2, -4).X + 0.5, feet.Y, At(-2, -4).Z + 0.5);
        s.Player.ChiselWidth = 4;
        await AimAt(s, granite, 14, 16, 2);
        await Until(() => s.Player.ChiselTarget is not null, 2, "Würfel im Blick");
        await Seconds(0.4);
        Shot("181_meissel_zielrahmen");
        s.Player.StrikeChisel();
        await Until(() => s.Client.World.ShapeAt(granite) is { } g && Chiseled.Count(g) == Chiseled.Cells - 64, 3, "erster Schlag über das Zielen");
        await AimAt(s, granite, 10, 16, 2);
        s.Player.StrikeChisel();
        await Until(() => s.Client.World.ShapeAt(granite) is { } g && Chiseled.Count(g) == Chiseled.Cells - 128, 3, "zweiter Schlag");
        Note($"Granit nach zwei Schlägen (4 breit): {Chiseled.Count(s.Client.World.ShapeAt(granite)!)} von {Chiseled.Cells} Würfeln, Block {BlockRegistry.Get(s.Client.World.GetBlock(granite)).Name}");
        await Seconds(0.4);
        Shot("182_zwei_schlaege");

        // Formen über den Server (schneller als einzeln zielen): Treppe, Fenster, Pfeiler, Bogen, Rille
        void Cut(BlockPos p, int x, int y, int z, int w) => s.Client.Chisel(p, x, y, z, w);
        // in die Mitte der Reihe, damit alle Blöcke in Reichweite sind
        s.Player.Body.Position = new Vec3d(At(-2, 0).X + 0.5, feet.Y, At(-2, 0).Z + 0.5);
        await Seconds(0.4);
        // Granit: Treppe in drei Stufen zur Spielerseite (+X) hin
        for (int z = 0; z < 16; z += 4)
        {
            for (int y = 4; y < 16; y += 4) Cut(granite, 12, y, z, 4);
            for (int y = 8; y < 16; y += 4) Cut(granite, 8, y, z, 4);
            Cut(granite, 4, 12, z, 4);
        }
        // Bretter: Fenster 8 × 8 mitten durch (von Osten nach Westen)
        var planks = row[1].Pos;
        for (int x = 0; x < 16; x += 4)
        for (int y = 4; y < 12; y += 4)
        for (int z = 4; z < 12; z += 4)
            Cut(planks, x, y, z, 4);
        // Stamm: achteckiger Pfeiler (die vier Ecken 4 × 4 durch die ganze Höhe)
        var log = row[2].Pos;
        foreach (var (x, z) in new[] { (0, 0), (12, 0), (0, 12), (12, 12) })
            for (int y = 0; y < 16; y += 4) Cut(log, x, y, z, 4);
        // Ziegelmauer: Durchgang 8 breit, 8 hoch (von Osten nach Westen, zum Spieler hin), oben in der Mitte etwas höher
        var brick = row[3].Pos;
        for (int z = 4; z < 12; z += 4)
        for (int y = 0; y < 8; y += 4)
        for (int x = 0; x < 16; x += 4)
            Cut(brick, x, y, z, 4);
        for (int x = 0; x < 16; x += 2)
        {
            Cut(brick, x, 8, 6, 2);
            Cut(brick, x, 8, 8, 2);
        }
        // Stein: schräge Rille, ein Würfel breit, oben
        var stone = row[4].Pos;
        for (int i = 0; i < 16; i++) Cut(stone, i, 15, i, 1);
        await Until(() => s.Client.World.ShapeAt(stone) is { } st && Chiseled.Count(st) == Chiseled.Cells - 16
            && s.Client.World.ShapeAt(log) is { } lg && Chiseled.Count(lg) == Chiseled.Cells - 1024
            && s.Client.World.ShapeAt(brick) is { } br && Chiseled.Count(br) == Chiseled.Cells - 1024 - 128, 5, "alle Formen");
        foreach (var (pos, id) in row)
            Note($"{BlockRegistry.Get(s.Client.World.GetBlock(pos)).Name}: {Chiseled.Count(s.Client.World.ShapeAt(pos)!)} Würfel");

        // Überblick von schräg oben, dann nah an Treppe und Fenster, dann durch den Bogen
        s.Player.Body.Position = new Vec3d(At(-1, 0).X + 0.5, feet.Y + 1, At(-1, 0).Z + 0.5);
        await AimAt(s, row[2].Pos, 8, 8, 8);
        await Seconds(1.2);
        Shot("183_gemeisselte_reihe");

        s.Player.Body.Position = new Vec3d(At(-2, -3).X + 0.2, feet.Y, At(-2, -3).Z + 0.5);
        await AimAt(s, granite, 8, 8, 8);
        await Seconds(1);
        Shot("184_treppe_und_fenster");

        s.Player.Body.Position = new Vec3d(At(-1, 2).X + 0.5, feet.Y - 0.6, At(-1, 2).Z + 0.5);
        await AimAt(s, brick, 8, 5, 8);
        await Seconds(1);
        Shot("185_bogen");

        s.Player.Body.Position = new Vec3d(At(-3, 4).X + 0.5, feet.Y + 0.6, At(-3, 4).Z + 0.5);
        await AimAt(s, stone, 8, 16, 8);
        await Seconds(1);
        Shot("186_rille_im_stein");
        s.Player.ChiselWidth = 1;
    }
}

/// <summary>
/// Umbau Schritt 7, Teil 2: Gehen und Zielen nach der Form. Eine Ziegelmauer mit gemeißeltem Durchgang (0,75 breit, 1,81 hoch), dahinter
/// eine Treppe aus halben Stufen auf zwei Blöcke Höhe. Die Figur läuft mit echter Eingabe hindurch und hinauf; der Blick geht durch den
/// Durchgang, der Rahmen sitzt um die stehenden Würfel des Sturzes.
/// </summary>
public partial class Probe
{
    private async Task WalkThroughChiseled(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -11; a <= -1; a++)
        for (int sd = -3; sd <= 3; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 5; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);

        // Mauer quer (Nord–Süd) bei 4 Blöcken voraus, zwei hoch; in der Mitte Durchgang; dahinter die Treppe aus halben Stufen
        var build = new List<(BlockPos, ushort)>();
        for (int sd = -3; sd <= 3; sd++)
        for (int up = 0; up <= 2; up++)
            build.Add((At(-4, sd, up), BlockIds.BrickWall));
        foreach (var p in new[] { At(-7, 0), At(-8, 0), At(-9, 0), At(-9, 0, 1), At(-10, 0), At(-10, 0, 1) })
            build.Add((p, BlockIds.Stone));
        foreach (var p in new[] { At(-6, 0), At(-8, 0, 1) }) build.Add((p, BlockIds.Stone)); // werden halbe Stufen
        server.SetBlocks([.. build]);
        await Until(() => build.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 3, "Mauer und Treppe");

        // Formen fertig gesetzt (das Meißeln selbst prüft Teil 1; hier geht es ums Gehen und Zielen)
        static byte[] Shape(Func<int, int, int, bool> keep)
        {
            var bits = new byte[Chiseled.Bytes];
            for (int y = 0; y < 16; y++)
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++)
                if (keep(x, y, z)) bits[Chiseled.Index(x, y, z) >> 3] |= (byte)(1 << (Chiseled.Index(x, y, z) & 7));
            return bits;
        }
        var door = At(-4, 0);
        var lintel = At(-4, 0, 1);
        // Durchgang z 2..13 (12 Würfel = 0,75 breit), unten ganz offen, oben 13 Schichten (1 + 13/16 = 1,81 hoch)
        server.SetChiseledForTest(door, BlockIds.BrickWall, Shape((_, _, z) => z < 2 || z >= 14));
        server.SetChiseledForTest(lintel, BlockIds.BrickWall, Shape((_, y, z) => z < 2 || z >= 14 || y >= 13));
        foreach (var half in new[] { At(-6, 0), At(-8, 0, 1) })
            server.SetChiseledForTest(half, BlockIds.Stone, Shape((_, y, _) => y < 8));
        await Until(() => s.Client.World.ShapeAt(door) is { } d && Chiseled.Count(d) == Chiseled.Cells - 12 * 16 * 16
            && s.Client.World.ShapeAt(lintel) is { } l && Chiseled.Count(l) == Chiseled.Cells - 12 * 16 * 13
            && s.Client.World.ShapeAt(At(-8, 0, 1)) is { } h && Chiseled.Count(h) == Chiseled.Cells / 2, 8, "Durchgang und halbe Stufen");

        // Blick von vorn durch den Durchgang: das Ziel liegt dahinter, nicht in der Mauer
        s.Player.Body.Position = new Vec3d(At(-1, 0).X + 0.5, feet.Y, At(-1, 0).Z + 0.5);
        s.Player.Body.Yaw = Math.PI / 2;
        s.Player.Body.Pitch = -0.12;
        await Seconds(1.2);
        Note($"Blick durch den Durchgang: Ziel {s.Player.Target?.Block} ({(s.Player.Target is { } t0 ? BlockRegistry.Get(s.Client.World.GetBlock(t0.Block)).Name : "nichts")}), Mauer bei {door}");
        if (s.Player.Target is { } t1 && (t1.Block == door || t1.Block == lintel)) throw new Exception("Der Blick bleibt in der Mauer hängen.");
        Shot("187_durchgang_und_treppe");

        // Laufen mit echter Eingabe: durch den Durchgang, die halben Stufen hinauf bis oben
        s.Client.SelectSlot(2);
        double topY = feet.Y + 2;
        s.Player.ProbeInput = new Selfcraft.Core.Physics.MoveInput(1, 0, false, false, false);
        double passedAt = double.NaN;
        var t0w = DateTime.Now;
        while ((DateTime.Now - t0w).TotalSeconds < 10)
        {
            s.Player.Body.Yaw = Math.PI / 2;
            var p = s.Player.Body.Position;
            if (double.IsNaN(passedAt) && p.X < door.X) passedAt = p.Y;
            if (p.X < At(-10, 0).X + 0.8 && Math.Abs(p.Y - topY) < 0.02) break;
            await Seconds(0.05);
        }
        s.Player.ProbeInput = null;
        var end = s.Player.Body.Position;
        Note($"Durch den Durchgang auf Höhe {passedAt - feet.Y:0.00}, oben angekommen bei {end.X - feet.X:0.00} / {end.Y - feet.Y:0.00} (Blöcke voraus / hoch)");
        if (Math.Abs(end.Y - topY) > 0.02) throw new Exception($"Nicht die Treppe hinauf: Höhe {end.Y - feet.Y:0.00}");

        // von oben zurück: Treppe und Durchgang
        s.Player.Body.Yaw = -Math.PI / 2;
        s.Player.Body.Pitch = -0.45;
        await Seconds(1.2);
        Shot("188_oben_auf_der_treppe");

        // Rahmen um die stehenden Würfel des Sturzes
        s.Player.Body.Position = new Vec3d(At(-2, 1).X + 0.5, feet.Y, At(-2, 1).Z + 0.5);
        await AimAt(s, lintel, 0, 15, 8);
        await Seconds(0.8);
        Note($"Blick auf den Sturz: Ziel {s.Player.Target?.Block}, Seite {s.Player.Target?.NormalX}/{s.Player.Target?.NormalY}/{s.Player.Target?.NormalZ}");
        Shot("189_rahmen_um_den_sturz");
    }
}

/// <summary>
/// Umbau Schritt 7, Teil 3: Licht nach der Form. Ein geschlossener Steinraum, in Wand und Dach je ein gemeißelter Block: erst nur mit Rillen
/// außen (der Raum bleibt dunkel), dann mit Fenster und Oberlicht (Licht fällt hinein). Danach Rillen und Kerben aus der Nähe mit Schatten
/// (Vergleich zu Foto 186).
/// </summary>
public partial class Probe
{
    private async Task LightThroughChiseled(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        static byte[] Shape(Func<int, int, int, bool> keep)
        {
            var bits = new byte[Chiseled.Bytes];
            for (int y = 0; y < 16; y++)
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++)
                if (keep(x, y, z)) bits[Chiseled.Index(x, y, z) >> 3] |= (byte)(1 << (Chiseled.Index(x, y, z) & 7));
            return bits;
        }

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -11; a <= -1; a++)
        for (int sd = -5; sd <= 4; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 6; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        // Steinraum: Hülle a −9..−5, seitlich −2..2, hoch 0..4; innen a −8..−6, seitlich −1..1, hoch 1..3
        var hut = new List<(BlockPos, ushort)>();
        for (int a = -9; a <= -5; a++)
        for (int sd = -2; sd <= 2; sd++)
        for (int up = 0; up <= 4; up++)
            hut.Add((At(a, sd, up), a is > -9 and < -5 && sd is > -2 and < 2 && up is > 0 and < 4 ? BlockIds.Air : BlockIds.Stone));
        // Rillen-Reihe draußen
        foreach (int sd in new[] { -4, -3, -2 }) hut.Add((At(-2, sd), BlockIds.Stone));
        server.SetBlocks([.. hut]);
        await Until(() => hut.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 3, "Steinraum");

        var wall = At(-5, 0, 2);   // Wand zum Spieler hin (senkrecht zu X)
        var roof = At(-7, 1, 4);   // Dach
        var pit = Shape((x, y, z) => !(x >= 14 && y is >= 4 and < 12 && z is >= 4 and < 12)); // Kerbe nur außen (+X, zum Spieler hin)
        var pitTop = Shape((x, y, z) => !(y >= 14 && x is >= 4 and < 12 && z is >= 4 and < 12));
        var window = Shape((_, y, z) => !(y is >= 4 and < 12 && z is >= 4 and < 12));
        var shaft = Shape((x, _, z) => !(x is >= 4 and < 12 && z is >= 4 and < 12));
        server.SetChiseledForTest(wall, BlockIds.Stone, pit);
        server.SetChiseledForTest(roof, BlockIds.Stone, pitTop);
        await Until(() => s.Client.World.ShapeAt(wall) == null ? false : Chiseled.OpenFaces(s.Client.World.ShapeAt(wall)!) == 0
            && s.Client.World.ShapeAt(roof) is { } r && Chiseled.OpenFaces(r) == 0, 3, "dichte Kerben");

        var under = At(-7, 1, 1);     // unter dem Oberlicht
        var inside = At(-6, 0, 2);    // hinter dem Fenster
        string Light() => $"unter dem Oberlicht {LightRegion.At(s.Client.World, under.X, under.Y, under.Z).Sky}, hinter dem Fenster {LightRegion.At(s.Client.World, inside.X, inside.Y, inside.Z).Sky}";

        // drinnen stehen, Blick auf die Fensterwand und den Boden davor
        s.Player.Body.Position = new Vec3d(At(-8, -1).X + 0.5, feet.Y + 1, At(-8, -1).Z + 0.5);
        await AimAt(s, At(-6, 0, 0), 8, 16, 8);
        await Seconds(1.5);
        Note($"Raum mit dichten Kerben: Himmelslicht {Light()}");
        if (LightRegion.At(s.Client.World, inside.X, inside.Y, inside.Z).Sky != 0) throw new Exception("Licht durch eine dichte Kerbe.");
        Shot("190_raum_dicht");

        server.SetChiseledForTest(wall, BlockIds.Stone, window);
        server.SetChiseledForTest(roof, BlockIds.Stone, shaft);
        await Until(() => s.Client.World.ShapeAt(wall) is { } w && Chiseled.OpenFaces(w) != 0
            && s.Client.World.ShapeAt(roof) is { } r && Chiseled.OpenFaces(r) != 0, 3, "Fenster und Oberlicht");
        await Seconds(1.5);
        Note($"Raum mit Fenster und Oberlicht: Himmelslicht {Light()}");
        if (LightRegion.At(s.Client.World, inside.X, inside.Y, inside.Z).Sky == 0 || LightRegion.At(s.Client.World, under.X, under.Y, under.Z).Sky == 0)
            throw new Exception("Kein Licht durch Fenster oder Oberlicht.");
        Shot("191_raum_mit_fenster_und_oberlicht");

        // Rillen und Kerben aus der Nähe: schräge Rille wie in Foto 186, gerade Rille mit Eckkerbe, Kreuz zwei tief
        server.SetChiseledForTest(At(-2, -3), BlockIds.Stone, Shape((x, y, z) => !(y == 15 && x == z)));
        server.SetChiseledForTest(At(-2, -4), BlockIds.Stone, Shape((x, y, z) => !(y == 15 && x == 7) && !(x >= 12 && z >= 12 && y >= 12)));
        server.SetChiseledForTest(At(-2, -2), BlockIds.Stone, Shape((x, y, z) => !(y >= 14 && (x is 7 or 8 || z is 7 or 8))));
        await Until(() => new[] { At(-2, -4), At(-2, -3), At(-2, -2) }.All(p => s.Client.World.ShapeAt(p) is not null), 3, "Rillen");
        s.Player.Body.Position = new Vec3d(At(-1, -3).X + 0.5, feet.Y + 0.6, At(-1, -3).Z + 0.5);
        await AimAt(s, At(-2, -3), 8, 16, 8);
        await Seconds(1.2);
        Shot("192_rillen_mit_schatten");
    }
}

/// <summary>
/// Umbau Schritt 7, Teil 4: Wasser nach der Form. Eine gemeißelte Rinne aus vier Steinblöcken (12 Würfel tief, 8 breit) führt Wasser von einer
/// Quelle weg, das Ende ist zu; Blick von zwei Steinsäulen hinein (das Becken, das sich von oben füllt, prüft der Server-Test).
/// </summary>
public partial class Probe
{
    private async Task WaterInChiseled(GameSession s)
    {
        var server = s.Server!;
        var feet = s.Player.WorldPosition.ToBlockPos();
        BlockPos At(int ahead, int side, int up = 0) => feet.Offset(ahead, up, side);
        static byte[] Shape(Func<int, int, int, bool> keep)
        {
            var bits = new byte[Chiseled.Bytes];
            for (int y = 0; y < 16; y++)
            for (int z = 0; z < 16; z++)
            for (int x = 0; x < 16; x++)
                if (keep(x, y, z)) bits[Chiseled.Index(x, y, z) >> 3] |= (byte)(1 << (Chiseled.Index(x, y, z) & 7));
            return bits;
        }

        var clear = new List<(BlockPos, ushort)>();
        for (int a = -10; a <= -1; a++)
        for (int sd = -4; sd <= 4; sd++)
        {
            clear.Add((At(a, sd, -1), BlockIds.Granite));
            for (int up = 0; up <= 6; up++) clear.Add((At(a, sd, up), BlockIds.Air));
        }
        server.SetBlocks([.. clear]);
        // Sockel, Quelle hinten in einer Fassung, Becken mit Quelle darüber
        var build = new List<(BlockPos, ushort)>();
        for (int a = -8; a <= -3; a++) build.Add((At(a, 0, 0), BlockIds.Stone));
        build.Add((At(-8, 0, 1), BlockIds.Stone));
        build.Add((At(-7, 1, 1), BlockIds.Stone));
        build.Add((At(-7, -1, 1), BlockIds.Stone));
        foreach (int a in new[] { -2, -4 }) { build.Add((At(a, -2, 0), BlockIds.Stone)); build.Add((At(a, -2, 1), BlockIds.Stone)); } // Standplätze
        server.SetBlocks([.. build]);
        await Until(() => build.All(b => s.Client.World.GetBlock(b.Item1) == b.Item2), 3, "Sockel");

        var channel = Shape((_, y, z) => y < 4 || z < 4 || z >= 12);
        var end = Shape((x, y, z) => y < 4 || z < 4 || z >= 12 || x >= 12); // Ende zu (zum Spieler hin)
        for (int a = -6; a <= -4; a++) server.SetChiseledForTest(At(a, 0, 1), BlockIds.Stone, channel);
        server.SetChiseledForTest(At(-3, 0, 1), BlockIds.Stone, end);
        await Until(() => s.Client.World.ShapeAt(At(-3, 0, 1)) is not null, 3, "Rinne");
        server.SetBlocks((At(-7, 0, 1), BlockIds.Water));
        await Until(() => s.Client.World.ShapeWaterAt(At(-3, 0, 1)) >= 0, 10, "Wasser bis ans Ende der Rinne");
        await Seconds(1);
        Note("Wasser in der Rinne: " + string.Join(", ", Enumerable.Range(3, 4).Select(i => s.Client.World.ShapeWaterAt(At(-i, 0, 1)))) +
             $" (Stufen vom Ende zur Quelle), vor dem Ende {BlockRegistry.Get(s.Client.World.GetBlock(At(-2, 0, 1))).Name}");
        if (s.Client.World.GetBlock(At(-2, 0, 1)) != BlockIds.Air) throw new Exception("Wasser läuft aus dem geschlossenen Ende.");

        s.Player.Body.Position = new Vec3d(At(-2, -2).X + 0.5, feet.Y + 2, At(-2, -2).Z + 0.5);
        await AimAt(s, At(-5, 0, 1), 8, 4, 8);
        await Seconds(1.5);
        Shot("193_rinne_mit_wasser");

        s.Player.Body.Position = new Vec3d(At(-4, -2).X + 0.5, feet.Y + 2, At(-4, -2).Z + 0.5);
        await AimAt(s, At(-4, 0, 1), 8, 4, 8);
        await Seconds(1.2);
        Shot("194_rinne_von_oben");
    }
}
