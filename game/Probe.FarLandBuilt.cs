using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Client;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Math;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>Fernland: was Spieler bauen und roden, aus 400 und 900 Blöcken Entfernung, mit und ohne geladene Chunks und nach einem Neustart des Servers.</summary>
public partial class Probe
{
    private const int ClearHalf = 30, TowerHigh = 34;

    /// <summary>Gibt die Sitzung zurück, die nach dem Neustart läuft.</summary>
    private async Task<GameSession> FarLandBuilt(GameSession s)
    {
        var gen = s.Server!.Generator;
        var home = s.Player.WorldPosition;
        ClearDay(s);
        if (s.Client.Calendar.Month != GameCalendar.StartMonth) s.Client.SendChat($"/monat {GameCalendar.StartMonth + 1}"); // ein früherer Schritt kann im Winter aufgehört haben
        GameSettings.Set(GameOptions.Clouds, 0);
        GameSettings.Set(GameOptions.Sway, 0);
        if (Crowded(gen, (int)home.X, (int)home.Z) is not { } wood) throw new Exception("kein Wald in der Nähe");
        int level = gen.GroundAt(wood.X, wood.Z).Height;
        var middle = new Vec3d(wood.X, level + 8, wood.Z);
        var ways = Enumerable.Range(0, 16).Select(i => i * Math.PI / 8).ToList();
        // Von der Seite, von der man die Stelle über dem niedrigsten Land sieht
        double way = ways.MinBy(a => Enumerable.Range(3, 88).Max(i => gen.GroundAt(wood.X + (int)(Math.Sin(a) * i * 10), wood.Z + (int)(Math.Cos(a) * i * 10)).Height - level - i * 10 * 0.17));
        Vec3d Eye(int away) => new(Math.Floor(wood.X + Math.Sin(way) * away) + 0.5, level + away * 0.2, Math.Floor(wood.Z + Math.Cos(way) * away) + 0.5);
        Note($"Fernland, Bauten: Wald bei {wood}, Boden {level}, gesehen aus Richtung {way:0.00}");
        // Haus links, Turm rechts in der Rodung, der zweite Turm entsteht erst später daneben im Wald. Alles steht in der hinteren Hälfte: Die Bäume am vorderen
        // Rand verdecken auch beim Blick von oben gut zwanzig Blöcke
        (int X, int Z) Beside(double right, double nearer = -10) =>
            ((int)Math.Round(wood.X + Math.Cos(way) * right + Math.Sin(way) * nearer), (int)Math.Round(wood.Z - Math.Sin(way) * right + Math.Cos(way) * nearer));
        var (house, tower, late, bare) = (Beside(-16), Beside(16), Beside(52), Beside(0));

        var layers = new List<CanvasLayer>();
        Camera3D? camera = null;
        var before = new Dictionary<string, Image>();

        GameSettings.Set(GameOptions.ViewDistance, 16);
        await ReachFar(s, Eye(400));
        before["echt"] = await Take(400, "vorher_echt", null);
        before["fern"] = await Take(400, "vorher_fern", 8);
        await ReachFar(s, Eye(900));
        before["weit"] = await Take(900, "vorher_weit", null);

        // ---------------- Bauen, wie ein Spieler: an Ort und Stelle ----------------
        await ReachPlace(s, middle with { Y = level + 40 });
        var fell = new List<(BlockPos, ushort)>();
        for (int z = wood.Z - ClearHalf; z < wood.Z + ClearHalf; z++)
        for (int x = wood.X - ClearHalf; x < wood.X + ClearHalf; x++)
        for (int y = gen.GroundAt(x, z).Height + 1; y < Math.Min(255, level + 60); y++)
            if (s.Client.World.GetBlock(new BlockPos(x, y, z)) is var id && (Trees.IsLeaves(id) || Trees.IsLog(id))) fell.Add((new BlockPos(x, y, z), BlockIds.Air));
        // Auf dem Spielstand eines früheren Laufs steht hier schon alles, und jeder Vergleich mit vorher zeigte zweimal dasselbe
        if (fell.Count < 2000) throw new Exception($"nur {fell.Count} Blöcke zu fällen: Die Probe braucht einen frischen Spielstand (Ordner saves der Probe löschen)");
        s.Server.SetBlocks([.. fell]);
        int houseFoot = Foot(house, 8), towerFoot = Foot(tower, 5);
        s.Server.SetBlocks([.. Walls(house, 8, houseFoot, 8, BlockIds.MudBrick, BlockIds.Planks)]);
        s.Server.SetBlocks([.. Walls(tower, 4, towerFoot, TowerHigh, BlockIds.BrickWall, BlockIds.BrickWall)]);
        Note($"Fernland, Bauten: {fell.Count} Blöcke Wald gerodet, Haus bei {house} auf {houseFoot}, Turm bei {tower} auf {towerFoot}, {TowerHigh} hoch");
        var spot = new BlockPos(tower.X, towerFoot + TowerHigh, tower.Z);
        await Until(() => s.Client.World.GetBlock(spot) == BlockIds.BrickWall, 10, "der Turm steht");

        // ---------------- 400 Blöcke, Chunks geladen: echt gegen Fernland im selben Augenblick ----------------
        await ReachFar(s, Eye(400));
        s.Server.SetBlocks([((middle with { Y = level + 40 }).ToBlockPos().Offset(0, -1, 0), BlockIds.Air)]); // darauf stand die Figur beim Bauen
        await Seconds(7); // Änderungen gehen gebündelt hinaus
        await Until(() => s.FarLand.Settled && s.Renderer.UnfinishedForTest == 0, 60, "Fernland vollständig");
        var real = await Take(400, "400_echt", null);
        var far = await Take(400, "400_fern_geladen", 8);
        Same("400 Blöcke, geladen", real, far);

        // ---------------- 400 Blöcke, Chunks entladen ----------------
        GameSettings.Set(GameOptions.ViewDistance, 8);
        await Until(() => s.Client.ViewDistance == 8 && s.Server.BlockForTest(spot) == BlockIds.Air, 60, "der Server hat den Turm entladen");
        await Until(() => s.FarLand.Settled && s.Renderer.UnfinishedForTest == 0, 60, "Fernland vollständig");
        var gone = await Take(400, "400_fern_entladen", null);
        Same("400 Blöcke, entladen", real, gone);

        // ---------------- 900 Blöcke: entladen, dann ein zweiter Turm, während der Spieler zusieht ----------------
        await ReachFar(s, Eye(900));
        var wide = await Take(900, "900_fern_entladen", null);
        Stands("900 Blöcke, entladen", wide, tower, towerFoot);
        Changed900("900 Blöcke, entladen", wide);
        int lateFoot = Foot(late, 5);
        s.Server.BuildForTest(Walls(late, 4, lateFoot, TowerHigh, BlockIds.BrickWall, BlockIds.BrickWall));
        ulong from = Time.GetTicksMsec();
        int built = s.FarLand.BuiltForTest;
        await Until(() => s.FarLand.BuiltForTest > built, 30, "die Kachel mit dem zweiten Turm kommt neu");
        await Until(() => s.FarLand.Settled, 30, "Fernland vollständig");
        Note($"Fernland, Bauten: Der zweite Turm steht nach {(Time.GetTicksMsec() - from) / 1000.0:0.0} s im Fernland, {s.FarLand.BuiltForTest - built} Kacheln neu; Chunk "
            + (s.Server.BlockForTest(new BlockPos(late.X, lateFoot + TowerHigh, late.Z)) == BlockIds.Air ? "schon entladen" : "noch geladen"));
        var two = await Take(900, "900_fern_geladen", null);
        Stands("900 Blöcke, zweiter Turm", two, late, lateFoot);

        // ---------------- Neustart: Niemand war seitdem dort ----------------
        Leave();
        LeaveForMenu();
        await Until(() => _main.Menu!.Scene.IsShown, 20, "Hauptmenü");
        _main.StartLocal("probe", "Probewelt", null, "Probe");
        s = _main.Session!;
        await Until(() => s.Loaded, 60, "die Welt ist wieder geladen");
        ClearDay(s);
        await ReachFar(s, Eye(900));
        var again = await Take(900, "900_neustart", null);
        Stands("900 Blöcke nach dem Neustart", again, tower, towerFoot);
        Stands("900 Blöcke nach dem Neustart, zweiter Turm", again, late, lateFoot);
        Changed900("900 Blöcke nach dem Neustart", again);
        await ReachFar(s, Eye(400));
        if (s.Server!.BlockForTest(spot) != BlockIds.Air) Fail("Nach dem Neustart sollte der Turm entladen sein");
        Same("400 Blöcke nach dem Neustart", real, await Take(400, "400_neustart", null));
        Leave();
        await ReachPlace(s, home);
        return s;

        int Foot((int X, int Z) at, int half) =>
            Enumerable.Range(-half, 2 * half + 1).Max(dx => Enumerable.Range(-half, 2 * half + 1).Max(dz => gen.GroundAt(at.X + dx, at.Z + dz).Height));

        // Wände und Dach über einem Sockel, der bis auf den Boden reicht
        IEnumerable<(BlockPos, ushort)> Walls((int X, int Z) at, int half, int foot, int high, ushort wall, ushort roof)
        {
            for (int dz = -half; dz <= half; dz++)
            for (int dx = -half; dx <= half; dx++)
            {
                bool edge = Math.Abs(dx) == half || Math.Abs(dz) == half;
                for (int y = gen.GroundAt(at.X + dx, at.Z + dz).Height; y < foot + high; y++)
                    if (edge || y <= foot) yield return (new BlockPos(at.X + dx, y, at.Z + dz), wall);
                yield return (new BlockPos(at.X + dx, foot + high, at.Z + dz), roof);
            }
        }

        // Zwei Bilder: mit der gewohnten Brennweite und durch ein Fernrohr. Das zweite kommt zurück
        async Task<Image> Take(int away, string name, int? chunks)
        {
            if (camera is null)
            {
                camera = new Camera3D { Far = 9000, Near = 1 };
                s.AddChild(camera);
                layers = [.. AllBelow(s).OfType<CanvasLayer>().Where(l => l.Visible)];
                layers.ForEach(l => l.Visible = false);
            }
            if (Math.Abs(s.Client.Calendar.HourOfDay - 11) > 1) // alle Bilder im selben Licht
            {
                s.Client.SendChat("/zeit 11");
                await Until(() => Math.Abs(s.Client.Calendar.HourOfDay - 11) < 1, 10, "es ist wieder elf Uhr");
            }
            var eye = Eye(away) with { Y = level + away * 0.6 }; // über der Figur und steil genug, um in die Rodung zu sehen
            var to = middle - eye;
            camera.Rotation = new Vector3((float)Math.Atan2(to.Y, Math.Sqrt(to.X * to.X + to.Z * to.Z)), (float)Math.Atan2(-to.X, -to.Z), 0);
            camera.Position = s.Renderer.ToLocal(eye);
            camera.Current = true;
            var here = Eye(away).ToBlockPos().Chunk;
            s.FarLand.RealOnlyForTest = chunks is { } c ? (here.X, here.Z, c) : null;
            await Frame();
            await Until(() => s.FarLand.Settled && s.Renderer.UnfinishedForTest == 0, 60, $"{name}: alles gebaut");
            camera.Fov = 70;
            await Picture();
            Shot("bau_" + name + "_weit");
            camera.Fov = Lens(away);
            var picture = await Picture();
            Shot("bau_" + name);
            s.FarLand.RealOnlyForTest = null;
            return picture;
        }

        void Leave()
        {
            layers.ForEach(l => l.Visible = true);
            camera?.QueueFree();
            camera = null;
        }

        // Wo ein Ort im Bild des Fernrohrs liegt; die Kamera steht noch dort
        Vector2 At(double x, double y, double z) => camera!.UnprojectPosition(s.Renderer.ToLocal(new Vec3d(x, y, z)));

        // So viele Punkte hat ein Block in dieser Entfernung
        float Block() => At(wood.X + Math.Cos(way) * 10, level, wood.Z - Math.Sin(way) * 10).DistanceTo(At(wood.X, level, wood.Z)) / 10;

        // Turm: Wo beginnt er oben, wie breit ist er unter der Dachkante, und welche Farbe hat die Wand? Es geht von der Wand aus nach oben, solange die Zeilen
        // auf fast ganzer Breite zu ihr und dann zum Dach gehören. Was sich nur gegen vorher verändert hat, kann auch der gefällte Wald dahinter sein
        (int Top, double Wide, double Middle, Color Color) Tower(Image picture, Image without, (int X, int Z) at, int foot)
        {
            float block = Block();
            var edge = At(at.X + 0.5 + Math.Sin(way) * 4.5, foot + TowerHigh + 1, at.Z + 0.5 + Math.Cos(way) * 4.5); // Dachkante auf der Seite zum Betrachter
            int mid = (int)edge.X, row = (int)(edge.Y + block * 4), first = row;
            Color Front(Image i) => Mean(i, mid - (int)(block * 2), row - (int)block, mid + (int)(block * 2), row + (int)block);
            Color Rows(int from, int to) => Mean(picture, mid - (int)(block * 3), from, mid + (int)(block * 3), to);
            void Climb(Color like) { while (first > 2 && Off(Rows(first - 3, first + 1), like) < Alike) first--; }
            var wall = Front(picture);
            Climb(wall);
            if (first > edge.Y - block * 3) // sonst ist das Dach so hell wie die Wand, und es ging schon bis nach oben
            {
                var roof = Rows((int)(first - block * 1.5), (int)(first - block * 0.5));
                first -= (int)block;
                Climb(roof);
            }
            if (Off(wall, Front(without)) < Plain) first = -1; // dort sieht es aus wie vorher
            int left = mid, right = mid;
            bool Wall(int x) => Off(Mean(picture, x, row - (int)block, x, row + (int)block), wall) < Plain;
            while (left > 0 && Wall(left - 1)) left--;
            while (right < picture.GetWidth() - 1 && Wall(right + 1)) right++;
            return (first, (right - left + 1) / block, (left + right) / 2.0, wall);
        }

        // Der Turm allein, gemessen an dem, was gebaut wurde: neun Blöcke breit und so hoch, wie er ist
        void Stands(string what, Image picture, (int X, int Z) at, int foot)
        {
            var t = Tower(picture, before["weit"], at, foot);
            var top = At(at.X + 0.5 - Math.Sin(way) * 4.5, foot + TowerHigh + 1, at.Z + 0.5 - Math.Cos(way) * 4.5); // die hintere Dachkante liegt im Bild am höchsten
            Note($"Fernland, Bauten, {what}: Turm oben bei {t.Top} (gebaut {top.Y:0}), {t.Wide:0.0} Blöcke breit, Mitte {t.Middle:0} (gebaut {top.X:0}), ein Block hat {Block():0.0} Punkte, Farbe {Tell(t.Color)}");
            if (t.Top < 0 || Math.Abs(t.Top - top.Y) > 4 * Block()) Fail($"{what}: Der Turm ist nicht so hoch, wie er gebaut ist");
            if (t.Wide is < 6 or > 13 || Math.Abs(t.Middle - top.X) > 4 * Block()) Fail($"{what}: Der Turm ist nicht so breit oder steht nicht dort, wie er gebaut ist");
        }

        // Haus (Dach) und Rodung (freier Boden dazwischen), je ein Feld mitten darauf
        IEnumerable<(string Name, Color One, Color Without, Color Two, Color TwoWithout)> Fields(Image one, Image without, Image two, Image twoWithout)
        {
            float block = Block();
            foreach (var (name, at, y) in new[] { ("Haus", house, houseFoot + 9.0), ("Rodung", bare, gen.GroundAt(bare.X, bare.Z).Height + 1.0) })
            {
                var p = At(at.X + 0.5, y, at.Z + 0.5);
                Color Here(Image i) => Mean(i, (int)(p.X - 4 * block), (int)(p.Y - 2 * block), (int)(p.X + 4 * block), (int)(p.Y + 2 * block));
                yield return (name, Here(one), Here(without), Here(two), Here(twoWithout));
            }
        }

        // Aus 900 Blöcken gibt es kein echtes Bild zum Vergleich: Haus und Rodung müssen sich von dem Wald abheben, der vorher dort stand
        void Changed900(string what, Image picture)
        {
            foreach (var f in Fields(picture, before["weit"], picture, before["weit"]))
            {
                Note($"   {f.Name}: fern {Tell(f.One)}, vorher {Tell(f.Without)}");
                if (Off(f.One, f.Without) < Plain) Fail($"{what}: {f.Name} ist nicht zu sehen");
            }
        }

        // Dieselbe Ansicht echt und als Fernland. Was sich echt nicht von vorher unterscheidet, ist verdeckt und beweist nichts
        void Same(string what, Image one, Image two)
        {
            float block = Block();
            var (a, b) = (Tower(one, before["echt"], tower, towerFoot), Tower(two, before["fern"], tower, towerFoot));
            Note($"Fernland, Bauten, {what}: Turm echt oben {a.Top}, {a.Wide:0.0} breit, Mitte {a.Middle:0}, {Tell(a.Color)}; fern oben {b.Top}, {b.Wide:0.0} breit, Mitte {b.Middle:0}, {Tell(b.Color)}; ein Block hat {block:0.0} Punkte");
            if (a.Wide is < 7 or > 11) Fail($"{what}: Die Probe misst den echten Turm falsch");
            if (a.Top < 0 || b.Top < 0 || Math.Abs(a.Top - b.Top) > 3 * block) Fail($"{what}: Der Turm ist im Fernland anders hoch");
            if (Math.Abs(a.Wide - b.Wide) > 3 || Math.Abs(a.Middle - b.Middle) > 3 * block) Fail($"{what}: Der Turm ist im Fernland anders breit oder steht woanders");
            if (Off(a.Color, b.Color) > Alike) Fail($"{what}: Der Turm hat im Fernland eine andere Farbe");
            foreach (var f in Fields(one, before["echt"], two, before["fern"]))
            {
                Note($"   {f.Name}: echt {Tell(f.One)}, vorher {Tell(f.Without)}; fern {Tell(f.Two)}, vorher {Tell(f.TwoWithout)}");
                if (Off(f.One, f.Without) < Plain) Fail($"{what}: {f.Name} ist auch echt nicht zu sehen, die Probe beweist nichts");
                if (Off(f.Two, f.TwoWithout) < Plain) Fail($"{what}: {f.Name} fehlt im Fernland");
                if (Off(f.One, f.Two) > Alike) Fail($"{what}: {f.Name} hat im Fernland eine andere Farbe");
            }
        }
    }

    /// <summary>Ab diesem Farbunterschied (Kanal, 0 bis 1) hebt sich etwas ab, und bis zu diesem gilt es als gleich gefärbt.</summary>
    private const float Plain = 0.025f, Alike = 0.08f;

    /// <summary>Bildwinkel des Fernrohrs: Aus jeder Entfernung ist etwa gleich viel Land im Bild.</summary>
    private static float Lens(int away) => (float)(2 * Math.Atan(45.0 / away) * 180 / Math.PI);

    /// <summary>Größter Unterschied zweier Farben in einem der drei Kanäle.</summary>
    private static float Off(Color a, Color b) => Math.Max(Math.Abs(a.R - b.R), Math.Max(Math.Abs(a.G - b.G), Math.Abs(a.B - b.B)));

    private static Color Mean(Image picture, int x0, int y0, int x1, int y1)
    {
        var (sum, n) = (Vector3.Zero, 0);
        for (int y = Math.Max(0, y0); y <= Math.Min(picture.GetHeight() - 1, y1); y++)
        for (int x = Math.Max(0, x0); x <= Math.Min(picture.GetWidth() - 1, x1); x++)
        {
            var c = picture.GetPixel(x, y);
            sum += new Vector3(c.R, c.G, c.B);
            n++;
        }
        return n == 0 ? Colors.Black : new Color(sum.X / n, sum.Y / n, sum.Z / n);
    }

    private static string Tell(Color c) => $"({c.R:0.00}, {c.G:0.00}, {c.B:0.00})";
}
