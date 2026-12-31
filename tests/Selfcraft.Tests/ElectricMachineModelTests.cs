using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>
/// Aussehen der Strom-Maschinen, -Geräte und Elektrowerkzeuge: Die Modelle bleiben im Block und passen zum Auswahlkasten, drehen richtig mit,
/// die Welle trifft die Achse des Nachbarn, der Läufer streift nirgends und flimmert in keiner Stellung, man sieht jedem Gerät an, ob es
/// läuft, und jedes hat sein eigenes Symbol.
/// </summary>
public static class ElectricMachineModelTests
{
    /// <summary>Die neun Geräte mit ihrer ersten Kennung und der Zahl ihrer Kennungen (vier Richtungen, die meisten aus und an).</summary>
    private static readonly (ushort First, int Count)[] Devices =
    [
        (BlockIds.Dynamo, 4), (BlockIds.SteamGenerator, 4), (BlockIds.ElectricMotor, 8), (BlockIds.DoorDrive, 8), (BlockIds.ElectricFurnace, 8),
        (BlockIds.Fridge, 8), (BlockIds.Charger, 8), (BlockIds.RadioBoard, 8), (BlockIds.ElectricStove, 8),
    ];

    private static IEnumerable<ushort> All() => Devices.SelectMany(d => Enumerable.Range(d.First, d.Count).Select(i => (ushort)i));

    private static IEnumerable<ushort> WithShaft() => All().Where(Electrics.HasShaft);

    private static string Name(ushort id) => $"{BlockRegistry.Get(id).Name} ({id}, Richtung {Facings.Of(id)})";

    [Test]
    public static void ModelsStayInTheBlockAndMatchTheirBox()
    {
        foreach (ushort id in All())
        {
            var corners = Models.Block(id)!.SelectMany(Corners).ToList();
            float[] lo = [corners.Min(c => c.X), corners.Min(c => c.Y), corners.Min(c => c.Z)], hi = [corners.Max(c => c.X), corners.Max(c => c.Y), corners.Max(c => c.Z)];
            Assert.True(lo.Min() >= -0.01f && hi.Max() <= 16.01f, $"{Name(id)}: bleibt im Block");
            var b = BlockRegistry.Get(id).Box;
            float[] from = [b.X0, b.Y0, b.Z0], to = [b.X1, b.Y1, b.Z1];
            for (int a = 0; a < 3; a++)
                Assert.True(MathF.Abs(lo[a] - from[a]) <= 1 && MathF.Abs(hi[a] - to[a]) <= 1,
                    $"{Name(id)}: Kasten passt zum Modell (Achse {a}: {lo[a]:0.0} bis {hi[a]:0.0}, Kasten {from[a]} bis {to[a]})");
        }
    }

    [Test]
    public static void EveryDeviceTurnsWithItsFacing()
    {
        foreach (var (first, count) in Devices)
        for (int n = 0; n < count; n++)
        {
            // gleicher Zustand, nach Norden: jeder Quader liegt nach der Drehung dort, wo ihn die Vierteldrehung hinbringt
            var north = Models.Block((ushort)(first + (n & ~3)))!;
            var turned = Models.Block((ushort)(first + n))!;
            Assert.Equal(north.Count, turned.Count, $"{Name((ushort)(first + n))}: gleich viele Teile");
            for (int i = 0; i < north.Count; i++)
            {
                var a = Center(north[i]);
                var c = Center(turned[i]);
                var (x, z) = Anvils.Turn(n & 3, a.X, a.Z);
                // gegen Flimmern rücken einzelne Flächen um Zehntel ein, je nach Richtung andere
                Assert.True(MathF.Abs(c.X - x) < 0.25f && MathF.Abs(c.Y - a.Y) < 0.25f && MathF.Abs(c.Z - z) < 0.25f,
                    $"{Name((ushort)(first + n))}: Teil {i} dreht mit ({c.X:0.0} {c.Y:0.0} {c.Z:0.0} statt {x:0.0} {a.Y:0.0} {z:0.0})");
            }
        }
    }

    [Test]
    public static void ShaftMeetsTheAxleBehindTheMachine()
    {
        Assert.Equal(16, WithShaft().Count(), "Dynamo, Dampfgenerator und Motor in vier Richtungen, der Motor aus und an");
        foreach (ushort id in WithShaft())
        {
            int dir = PowerNet.FacingDir(Facings.Of(id)), axis = PowerNet.AxisOf(dir);
            Assert.True(PowerNet.HasPort(id, dir) && PowerNet.Spins(id), $"{Name(id)}: Kraft hinten, dreht im Zeichner");
            var parts = Models.Spinning(id);
            Assert.True(parts.Count == 1 && parts[0].Dir == dir, $"{Name(id)}: ein Läufer, die Welle zeigt nach hinten");

            // im Rahmen der Blockmitte: das Ende der Welle und der Anfang der Achse im Nachbarblock sind dasselbe Quadrat
            float edge = (dir & 1) == 0 ? 8 : -8;
            ushort axle = axis == 0 ? BlockIds.Axle : BlockIds.AxleZ;
            var end = Square(Mesh(parts, 0), axis, edge);
            var start = Square(Mesh(Models.Spinning(axle), 0), axis, -edge);
            Assert.True(end is not null && start is not null, $"{Name(id)}: die Welle reicht bis an die Blockkante");
            for (int i = 0; i < 4; i++)
                Assert.True(MathF.Abs(end![i] - start![i]) < 0.15f, $"{Name(id)}: Welle und Achse auf gleicher Höhe und Mitte ({end[i]:0.00} statt {start[i]:0.00})");

            // und sie steckt dort in keinem festen Teil
            foreach (float at in new[] { 6f, 7f, 7.9f })
            {
                float[] p = [8, 8, 8];
                p[axis] += (dir & 1) == 0 ? at : -at;
                Assert.True(!Models.Block(id)!.Any(b => Inside(b, p[0], p[1], p[2], 0)), $"{Name(id)}: das Wellenende liegt frei");
            }
        }
        foreach (ushort id in All().Where(id => !Electrics.HasShaft(id)))
            Assert.Equal(0, Models.Spinning(id).Count, $"{Name(id)}: dreht nichts");
    }

    /// <summary>Läufer, Schwungscheibe und Lüfter drehen in jeder Stellung frei, bleiben im Block und flimmern nicht am Gehäuse.</summary>
    [Test]
    public static void RotorsRunFreeInsideTheirHousing()
    {
        foreach (ushort id in WithShaft().Where(id => Facings.Of(id) is 0 or 1))
        {
            var part = Models.Spinning(id)[0];
            var body = Models.Block(id)!;
            var fixedMesh = new MeshData();
            Models.Emit(fixedMesh, body, -0.5f, -0.5f, -0.5f, 1, 0);
            for (int step = 0; step < 24; step++)
            {
                var boxes = part.Boxes.Select(b => b.Spun(step * 15 + 1.5f)).ToList();
                foreach (var (box, at) in boxes.SelectMany((b, i) => Surface(b).Select(p => (i, p))))
                {
                    Assert.True(MathF.Abs(at.X) <= 8.01f && MathF.Abs(at.Y) <= 8.01f && MathF.Abs(at.Z) <= 8.01f, $"{Name(id)}: der Läufer bleibt im Block");
                    // Welle und Nabe laufen in den Lagern: die sind als volle Körper gebaut
                    if (at.X * at.X + at.Y * at.Y < 3 * 3) continue;
                    var (x, y, z) = Models.Turn(part.Dir, at);
                    int hit = body.ToList().FindIndex(b => Inside(b, x + 8, y + 8, z + 8, 0.05f));
                    Assert.True(hit < 0, $"{Name(id)}: Läuferteil {box} streift bei {step * 15}° das Gehäuseteil {hit}");
                }
                if (step % 3 != 0) continue;
                var m = new MeshData();
                Models.Emit(m, body, -0.5f, -0.5f, -0.5f, 1, 0);
                Models.Emit(m, boxes, 0, 0, 0, 1, 0, part.Dir);
                var labels = Enumerable.Range(0, m.VertexCount / 4).Select(q => q < fixedMesh.VertexCount / 4 ? $"fest {q / 6}" : $"dreht {q / 6 - body.Count}").ToList();
                var pairs = FlickerTests.Pairs(m, labels).Where(p => p.Contains("fest") && p.Contains("dreht")).ToList();
                Assert.True(pairs.Count == 0, $"{Name(id)}: flimmert bei {step * 15}°: {pairs.FirstOrDefault()}");
            }
        }
    }

    [Test]
    public static void OnAndOffLookDifferent()
    {
        foreach (var (first, count) in Devices)
        for (int facing = 0; facing < 4; facing++)
        {
            ushort off = (ushort)(first + facing);
            var dark = Models.Block(off)!;
            Assert.True(!dark.Any(b => Models.TileGlows(b.Tile)), $"{Name(off)}: ohne Strom leuchtet nichts");
            if (count == 4) continue; // Dynamo und Dampfgenerator zeigen es am Läufer
            ushort on = Electrics.With(off, true);
            Assert.True(on == off + 4 && Electrics.IsOn(on), $"{Name(off)}: Kennung an");
            var lit = Models.Block(on)!;
            // von vorn oder von oben sieht man eine leuchtende Fläche unverdeckt
            var (fx, fz) = facing switch { 0 => (0, 1), 1 => (-1, 0), 2 => (0, -1), _ => (1, 0) };
            bool seen = lit.Any(b => Models.TileGlows(b.Tile) && (Free(lit, b, fx, 0, fz) || Free(lit, b, 0, 1, 0)));
            Assert.True(seen, $"{Name(on)}: man sieht es leuchten");
            Assert.Equal(BlockRegistry.Get(off).ItemTile, BlockRegistry.Get(on).ItemTile, $"{Name(on)}: ein Gegenstand, ein Symbol");
        }
    }

    [Test]
    public static void EveryPictureIsItsOwn()
    {
        static int Full(byte[] rgba) => Enumerable.Range(0, rgba.Length / 4).Count(i => rgba[i * 4 + 3] >= 128);
        // Maschinen füllen ihr Feld; Werkzeuge sind schlank und liegen schräg darin, sie messen sich an der Eisenspitzhacke
        int pickaxe = Full(TextureAtlas.BuildTileRgba(ItemRegistry.Get(Metals.Tool(Metal.Iron, MetalTool.Pickaxe)).Tile));
        var pictures = new List<(string Name, byte[] Rgba)>();
        foreach (ushort id in Devices.Select(d => d.First).Concat([ItemIds.Coil, ItemIds.PowerDrill, ItemIds.Chainsaw]))
        {
            var def = ItemRegistry.Get(id);
            var rgba = TextureAtlas.BuildTileRgba(def.Tile);
            int full = Full(rgba), least = ElectricItems.IsPowered(id) ? pickaxe : 200;
            Assert.True(full > least && full < 32 * 32, $"{def.Name}: Symbol freigestellt und groß genug ({full} Punkte, mehr als {least})");
            if (ElectricItems.IsPowered(id))
            {
                // Umriss: Griff unten links, Schwert oder Bohrer reicht als schmaler Streifen bis in die Ecke oben rechts
                bool At(int x, int y) => rgba[(y * 32 + x) * 4 + 3] >= 128;
                var dots = (from y in Enumerable.Range(0, 32) from x in Enumerable.Range(0, 32) where At(x, y) select (X: x, Y: y)).ToList();
                Assert.True(dots.Any(d => d.X < 7 && d.Y > 24) && dots.Any(d => d.X > 26 && d.Y < 5), $"{def.Name}: füllt das Feld von Ecke zu Ecke");
                Assert.True(dots.Where(d => d.X - d.Y > 9).All(d => Math.Abs(d.X + d.Y - 31) <= 6), $"{def.Name}: vorn schmal");
            }
            foreach (var (other, picture) in pictures)
            {
                int differ = Enumerable.Range(0, rgba.Length / 4).Count(i => rgba[i * 4 + 3] >= 128 != picture[i * 4 + 3] >= 128
                    || rgba[i * 4 + 3] >= 128 && Math.Abs(rgba[i * 4] - picture[i * 4]) + Math.Abs(rgba[i * 4 + 1] - picture[i * 4 + 1]) + Math.Abs(rgba[i * 4 + 2] - picture[i * 4 + 2]) > 40);
                // ein Viertel des Feldes; belegen beide zusammen weniger (schlanke Werkzeuge), dann sechs Zehntel davon
                int covered = Enumerable.Range(0, rgba.Length / 4).Count(i => rgba[i * 4 + 3] >= 128 || picture[i * 4 + 3] >= 128);
                Assert.True(differ > Math.Min(250, covered * 0.6), $"{def.Name} und {other}: Symbole zu ähnlich ({differ} von {covered} Punkten)");
            }
            pictures.Add((def.Name, rgba));
        }
        // die Flächen der Maschinen decken: kein Loch, durch das man ins Modell sähe
        foreach (int tile in All().SelectMany(id => Models.Block(id)!.Concat(Models.Spinning(id).SelectMany(p => p.Boxes)))
                     .SelectMany(b => new[] { b.Tile, b.EndTile, b.TopTile }).Where(t => t >= 0).Distinct())
        {
            // was linien malt (Drähte, Messing, Glas …), prüfen dessen Tests
            if (tile >= BlockRegistry.TileElectric0 && !Painted(tile)) continue;
            var rgba = TextureAtlas.BuildTileRgba(tile);
            Assert.True(Enumerable.Range(0, rgba.Length / 4).All(i => rgba[i * 4 + 3] == 255), $"Kachel {tile}: deckt überall");
        }
    }

    /// <summary>Eine Kachel der Maschinen (nicht der Leitungen und Lampen)?</summary>
    private static bool Painted(int tile) => tile == Electrics.TileCoil || tile == Electrics.TileHousing || tile >= Electrics.TileEnamel && tile <= Electrics.TileSteelDark
        || tile >= Electrics.TileScreenOff && tile < Electrics.TileIcon0;

    /// <summary>Bohrhammer und Kettensäge liegen längs in der Faust: hinten der Bügelgriff um sie herum, nach vorn (+Y, oben ist −X) ein langes Werkzeug.</summary>
    [Test]
    public static void PowerToolsLieInTheFistAndPointForward()
    {
        foreach (ushort id in new[] { ItemIds.PowerDrill, ItemIds.Chainsaw })
        {
            var tool = ItemRegistry.Tool(id)!;
            string name = ItemRegistry.Get(id).Name;
            var upright = Models.Tool(id)!.Select(b => b.Spun(-Models.ToolTurn)).ToList();
            var points = upright.SelectMany(Corners).ToList();

            // die Faust ist etwa vier Pixel hoch und tief: hinter ihr ragt nichts heraus, in ihr steckt nur der Holm
            float back = points.Min(p => p.Y), tip = points.Max(p => p.Y);
            Assert.True(back > Models.ToolGrip - 1, $"{name}: hinter der Faust ragt nichts heraus ({back:0.0})");
            foreach (var b in upright.Where(b => Corners(b).Max(p => p.Y) > Models.ToolGrip + 1))
                Assert.True(!Inside(b, 0, Models.ToolGrip, 0, 0) && !Inside(b, 0, Models.ToolGrip + 1.6f, 0, 0), $"{name}: Platz für die Finger hinter dem Motor");
            // geschlossener Bügel: über und unter der Faust führt je ein Holm zum Motor
            foreach (float side in new[] { -1f, 1f })
                Assert.True(Enumerable.Range(10, 25).Any(h => upright.Any(b => Inside(b, side * h * 0.1f, -5.5f, 0, 0))), $"{name}: Bügel {(side < 0 ? "oben" : "unten")}");

            // schlank und lang: vorn ragt das Werkzeug mindestens so weit heraus, wie der Motor lang ist, und die Spitze ist schmal
            float front = Enumerable.Range(0, 200).Select(k => -4 + k * 0.1f).First(y => points.Where(p => p.Y > y).All(p => MathF.Abs(p.Z) < 0.85f));
            Assert.True(tip - front > front + 4, $"{name}: Schwert oder Bohrer ({tip - front:0.0}) länger als der Motor ({front + 4:0.0})");
            Assert.True(tip - back > 19, $"{name}: so lang wie die anderen Werkzeuge ({tip - back:0.0})");

            // in der Faust zeigt die Spitze nach vorn (−Z), zur Mitte und leicht nach oben, der Bügel steht aufrecht: Drehungen wie im Spiel
            Assert.True(Motion.Level(tool), $"{name}: liegt waagerecht");
            var hold = Motion.Hold(tool);
            var nose = Held(hold, 0, 1, 0);
            Assert.True(nose.Z < -0.8f && nose.X is < -0.2f and > -0.6f && nose.Y is > 0.05f and < 0.4f, $"{name}: zeigt nach vorn zum Fadenkreuz ({nose.X:0.00} {nose.Y:0.00} {nose.Z:0.00})");
            Assert.True(Held(hold, -1, 0, 0).Y > 0.9f, $"{name}: Oberseite oben");

            // bei der Arbeit setzt man an und bleibt dran, statt auszuholen; die Spitze steht dabei am Fadenkreuz und zittert nur wenig
            var style = Motion.StyleFor(tool);
            Assert.True(style == SwingStyle.Power, $"{name}: kein Hieb");
            for (float t = 0.25f; t <= 0.75f; t += 0.01f)
            {
                var at = TipOnScreen(hold, Motion.Hand(style, t, 0, 0, 0), tip);
                Assert.True(MathF.Abs(at.Right) < 0.04f && MathF.Abs(at.Up) < 0.06f && at.Away > 1.2f, $"{name}: Spitze am Ziel (Zeit {t:0.00}: {at.Right:0.00} {at.Up:0.00}, {at.Away:0.00} weit)");
            }
            Assert.True(TipOnScreen(hold, Motion.Hand(style, 0, 0, 0, 0), tip).Up < -0.15f, $"{name}: in Ruhe bleibt die Mitte frei");
        }
        Assert.Equal(2 + Selfcraft.Core.Content.EpochIds.Tools, ItemRegistry.All.Count(d => d.Tool is { } t && Motion.Level(t)), "nur die Elektrowerkzeuge");
    }

    /// <summary>Solange man arbeitet, bleiben Bohrhammer und Kettensäge am Ziel und rucken nicht; danach gehen sie in die Ruhe. Andere Werkzeuge schlagen weiter.</summary>
    [Test]
    public static void PowerToolsStayOnTheTargetWhileWorking()
    {
        const double step = 1 / 60.0 / 0.7;
        double cycle = 0;
        var before = Motion.Hand(SwingStyle.Power, 0, 0, 0, 0);
        float highest = -1, lowest = 1;
        for (int frame = 0; frame < 600; frame++)
        {
            cycle = Motion.Advance(SwingStyle.Power, cycle, step, true);
            var pose = Motion.Hand(SwingStyle.Power, (float)cycle, 0, 0, 0);
            Assert.True(MathF.Abs(pose.Z - before.Z) < 0.04f && MathF.Abs(pose.Y - before.Y) < 0.02f, $"kein Ruck (Bild {frame})");
            if (frame > 20)
            {
                Assert.True(pose.Z < -0.19f, $"bleibt angesetzt (Bild {frame}: {pose.Z:0.00})");
                (highest, lowest) = (Math.Max(highest, pose.Y), Math.Min(lowest, pose.Y));
            }
            before = pose;
        }
        Assert.True(highest - lowest is > 0.008f and < 0.02f, $"zittert dabei ({highest - lowest:0.000})");

        int rest = 0;
        while (cycle > 0 && rest < 100) { cycle = Motion.Advance(SwingStyle.Power, cycle, step, false); rest++; }
        Assert.True(cycle == 0 && rest < 35, $"losgelassen: nach {rest} Bildern in Ruhe");
        Assert.True(Motion.Advance(SwingStyle.Pick, 0.98, 0.05, true) is > 0.02 and < 0.04, "Spitzhacke: Schlag auf Schlag");
        Assert.True(Motion.Advance(SwingStyle.Pick, 0.98, 0.05, false) == 0, "Spitzhacke: der Schlag läuft zu Ende");
    }

    /// <summary>Eine Richtung des aufrechten Werkzeugs im Raum der Kamera (PlayerController.HandTransform: erst Yaw, dann Pitch, dann Roll).</summary>
    private static (float X, float Y, float Z) Held(HoldPose hold, float x, float y, float z)
    {
        const float deg = 180 / MathF.PI;
        (z, x) = Turn(z, x, hold.Yaw * deg);
        (y, z) = Turn(y, z, hold.Pitch * deg);
        (x, y) = Turn(x, y, hold.Roll * deg);
        return (x, y, z);
    }

    /// <summary>
    /// Wo die Spitze in der Ich-Sicht steht: rechts und oben der Bildmitte (je Block Entfernung) und wie weit weg. Maße des Arms wie in
    /// PlayerController (Schulter 0,4 | −0,52 | −0,12 mit 0,32 und 0,18 rad, Handgelenk 0,46 davor, Faust noch 0,04).
    /// </summary>
    private static (float Right, float Up, float Away) TipOnScreen(HoldPose hold, HandPose pose, float tip)
    {
        const float deg = 180 / MathF.PI;
        static (float X, float Y, float Z) Arm((float X, float Y, float Z) p, float pitch, float yaw, float roll, bool back)
        {
            var (x, y, z) = p;
            if (back)
            {
                (z, x) = Turn(z, x, -yaw * deg);
                (y, z) = Turn(y, z, -pitch * deg);
                return (x, y, z);
            }
            (x, y) = Turn(x, y, roll * deg);
            (y, z) = Turn(y, z, pitch * deg);
            (z, x) = Turn(z, x, yaw * deg);
            return (x, y, z);
        }
        float reach = (tip - Models.ToolGrip) / 16 * hold.Size;
        var nose = Held(hold, 0, reach, 0);
        var (hx, hy, hz) = Arm(nose, 0.32f, 0.18f, 0, true);            // im Rahmen des Handgelenks
        (hy, hz) = Turn(hy - 0.005f, hz - 0.04f, pose.Wrist * deg);
        var at = Arm((hx, hy, hz - 0.46f), 0.32f + pose.Pitch, 0.18f + pose.Yaw, pose.Roll, false);
        float away = 0.12f - pose.Z - at.Z;
        return ((0.4f + pose.X + at.X) / away, (-0.52f + pose.Y + at.Y) / away, away);
    }

    // ---------------- Hilfen ----------------

    private static MeshData Mesh(IReadOnlyList<SpinPart> parts, float shift)
    {
        var m = new MeshData();
        foreach (var p in parts) Models.Emit(m, p.Boxes, shift, shift, shift, 1, 0, p.Dir);
        return m;
    }

    /// <summary>Die Ecken in der Ebene <paramref name="at"/> (Pixel ab Blockmitte) quer zur Achse: kleinste und größte Werte, oder null.</summary>
    private static float[]? Square(MeshData m, int axis, float at)
    {
        int u = (axis + 1) % 3, v = (axis + 2) % 3;
        var hits = Enumerable.Range(0, m.VertexCount).Where(i => MathF.Abs(m.Positions[i * 3 + axis] * 16 - at) < 0.02f)
            .Select(i => (U: m.Positions[i * 3 + u] * 16, V: m.Positions[i * 3 + v] * 16)).ToList();
        return hits.Count == 0 ? null : [hits.Min(h => h.U), hits.Max(h => h.U), hits.Min(h => h.V), hits.Max(h => h.V)];
    }

    /// <summary>Ist die Mitte der Fläche dieses Quaders in Richtung (dx, dy, dz) bis zum Blockrand von keinem anderen verdeckt?</summary>
    private static bool Free(IReadOnlyList<ModelBox> all, ModelBox box, int dx, int dy, int dz)
    {
        var c = Center(box);
        for (float t = 0; t < 16; t += 0.1f)
        {
            float x = c.X + dx * t, y = c.Y + dy * t, z = c.Z + dz * t;
            if (Inside(box, x, y, z, 0)) continue;
            // Teile aus mehreren überkreuzten Quadern verdecken sich nicht, solange alle leuchten
            if (all.Any(b => !Models.TileGlows(b.Tile) && Inside(b, x, y, z, 0))) return false;
        }
        return true;
    }

    private static (float X, float Y, float Z) Center(ModelBox b)
    {
        var c = Corners(b).ToList();
        return (c.Average(p => p.X), c.Average(p => p.Y), c.Average(p => p.Z));
    }

    private static IEnumerable<(float X, float Y, float Z)> Corners(ModelBox b)
    {
        for (int c = 0; c < 8; c++)
            yield return Turned(b, (c & 1) == 0 ? b.X0 : b.X1, (c & 2) == 0 ? b.Y0 : b.Y1, (c & 4) == 0 ? b.Z0 : b.Z1);
    }

    /// <summary>Punkte auf den Kanten und Flächen eines Quaders, fünf je Richtung.</summary>
    private static IEnumerable<(float X, float Y, float Z)> Surface(ModelBox b)
    {
        for (int i = 0; i < 5; i++)
        for (int j = 0; j < 5; j++)
        for (int k = 0; k < 5; k++)
            if (i is 0 or 4 || j is 0 or 4 || k is 0 or 4)
                yield return Turned(b, b.X0 + (b.X1 - b.X0) * i / 4, b.Y0 + (b.Y1 - b.Y0) * j / 4, b.Z0 + (b.Z1 - b.Z0) * k / 4);
    }

    /// <summary>Ein Punkt eines Quaders nach dessen Drehung (erst um X, dann Y, dann Z).</summary>
    private static (float X, float Y, float Z) Turned(ModelBox b, float x, float y, float z)
    {
        x -= b.Ox; y -= b.Oy; z -= b.Oz;
        (y, z) = Turn(y, z, b.RotX);
        (z, x) = Turn(z, x, b.RotY);
        (x, y) = Turn(x, y, b.RotZ);
        return (x + b.Ox, y + b.Oy, z + b.Oz);
    }

    /// <summary>Liegt der Punkt im (gedrehten) Quader, mindestens <paramref name="inset"/> von seinen Seiten entfernt?</summary>
    private static bool Inside(ModelBox b, float x, float y, float z, float inset)
    {
        x -= b.Ox; y -= b.Oy; z -= b.Oz;
        (x, y) = Turn(x, y, -b.RotZ);
        (z, x) = Turn(z, x, -b.RotY);
        (y, z) = Turn(y, z, -b.RotX);
        x += b.Ox; y += b.Oy; z += b.Oz;
        return x >= b.X0 + inset && x <= b.X1 - inset && y >= b.Y0 + inset && y <= b.Y1 - inset && z >= b.Z0 + inset && z <= b.Z1 - inset;
    }

    private static (float, float) Turn(float a, float b, float degrees)
    {
        if (degrees == 0) return (a, b);
        float r = degrees * MathF.PI / 180, s = MathF.Sin(r), c = MathF.Cos(r);
        return (a * c - b * s, a * s + b * c);
    }
}
