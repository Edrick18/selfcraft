using System.Net;
using System.Numerics;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Echolot: anbauen und wiederbekommen, die Messung als reine Funktion, das Bild und ob man es vom Steuer aus sieht.</summary>
public static class SounderTests
{
    private const int Sea = 60;
    private static readonly BoatKind[] Helms = [BoatKind.Trawler, BoatKind.Steamer, BoatKind.Electric, BoatKind.Foil];

    /// <summary>Wasser bis zum Grund bei <paramref name="depth"/> Blöcken Tiefe (je Säule), darüber Luft.</summary>
    private sealed class Water(Func<int, int, int> depth, ushort ground = BlockIds.Stone, ushort above = BlockIds.Air) : IBlockAccess
    {
        public ushort GetBlock(int x, int y, int z) => y == Sea ? above : y > Sea ? BlockIds.Air : y >= Sea - depth(x, z) ? BlockIds.Water : ground;
        public bool IsLoaded(int x, int y, int z) => true;
    }

    private static readonly double Top = Sea - 1 + BlockRegistry.LiquidHeight(BlockIds.Water);
    private static Vec3d Boat(double x = 0.5, double z = 0.5) => new(x, Top - 0.1, z);
    private static SounderFish Fish(double length, double depth, double x = 0.5, double z = 0.5) => new(new Vec3d(x, Top - depth, z), length);
    private static double Deep(int blocks) => Top - (Sea - blocks);

    // ---------------- Messen ----------------

    [Test]
    public static void TheGroundIsMeasuredInBlocks()
    {
        foreach (int blocks in (int[])[1, 5, 13, 23])
        {
            var s = Sounder.Measure(new Water((_, _) => blocks), Boat(3.2, -7.9), []);
            Assert.True(s?.Ground is { } g && System.Math.Abs(g - Deep(blocks)) < 0.01, $"{blocks} Blöcke Wasser: gemessen {s?.Ground}");
        }
        Assert.True(Sounder.Measure(new Water((_, _) => 40), Boat(), [])!.Ground is null, "tiefer, als es reicht");
        Assert.True(Sounder.Measure(new Water((_, _) => 0), Boat(), []) is null, "ohne Wasser nichts");
        // eine Stufe von vier auf acht wird ein Hang, ohne Sprünge
        var step = new Water((x, _) => x < 0 ? 4 : 8);
        float last = (float)Deep(4);
        for (double x = -1; x <= 1; x += 0.05)
        {
            float now = Sounder.Measure(step, Boat(x), [])!.Ground!.Value;
            Assert.True(now >= last - 0.001f && now - last < 0.25f, $"bei {x:0.00}: {now:0.00} nach {last:0.00}");
            last = now;
        }
        Assert.True(System.Math.Abs(last - Deep(8)) < 0.01, "und kommt unten an");
    }

    [Test]
    public static void RockIsHardAndMudIsSoft()
    {
        float On(ushort ground) => Sounder.Measure(new Water((_, _) => 6, ground), Boat(), [])!.Hard;
        Assert.True(On(BlockIds.Stone) > On(BlockIds.Gravel) && On(BlockIds.Gravel) > On(BlockIds.Sand) && On(BlockIds.Sand) > On(BlockIds.Clay), "Fels, Kies, Sand, Ton");
        Assert.True(Sounder.Measure(new Water((_, _) => 4, BlockIds.Clay, BlockIds.Pondweed), Boat(), [])!.Weeds > 0.9, "unter Laichkraut ist es bewachsen");
        Assert.True(Sounder.Measure(new Water((_, _) => 4, BlockIds.Clay), Boat(), [])!.Weeds == 0, "sonst nicht");
    }

    [Test]
    public static void OnlyWhatSwimsInTheConeEchoes()
    {
        var lake = new Water((_, _) => 12);
        FishEcho[] Echoes(params SounderFish[] fish) => Sounder.Measure(lake, Boat(), fish)!.Fish;
        Assert.True(Echoes(Fish(0.6, 5)) is [{ Shoal: false, Strength: > 0.99f } e] && System.Math.Abs(e.Depth - 5) < 0.01, "genau darunter");
        Assert.Equal(0, Echoes(Fish(0.6, 5, x: 7)).Length, "weit daneben");
        Assert.True(Echoes(Fish(0.6, 1, x: 4)).Length == 0 && Echoes(Fish(0.6, 10, x: 4)).Length == 1, "unten ist der Kegel weiter als oben");
        Assert.True(Echoes(Fish(0.3, 5, x: 4.6)).Length == 0 && Echoes(Fish(1.3, 5, x: 4.6)).Length == 1, "ein großer Fisch fällt eher auf");
        Assert.True(Echoes(Fish(0.6, -0.4)).Length == 0 && Echoes(Fish(0.6, 14)).Length == 0, "nichts über dem Wasser und nichts unter dem Grund");
        // fährt das Boot über ihn hinweg, kommt der Schall erst von weiter, dann von näher, dann wieder von weiter
        var past = Enumerable.Range(-50, 101).Select(k => Sounder.Measure(lake, Boat(0.5 + k * 0.1), [Fish(0.6, 5)])!.Fish).Where(f => f.Length == 1).Select(f => f[0]).ToArray();
        int mid = Array.FindIndex(past, f => f.Depth == past.Min(p => p.Depth));
        Assert.True(past.Length > 20 && past[0].Depth > past[mid].Depth + 0.3 && past[^1].Depth > past[mid].Depth + 0.3 && System.Math.Abs(mid - past.Length / 2) <= 1, "daraus wird eine Sichel");
        Assert.True(past[0].Strength < 0.2 && past[^1].Strength < 0.2, "die an den Enden dünn ausläuft");
    }

    [Test]
    public static void ManySmallFishTogetherAreAShoal()
    {
        var lake = new Water((_, _) => 12);
        SounderFish[] Group(int n, double length, double gap) => [.. Enumerable.Range(0, n).Select(i => Fish(length, 5 + i % 2 * 0.3, 0.5 + (i - n / 2.0) * gap))];
        Assert.True(Sounder.Measure(lake, Boat(), Group(5, 0.3, 0.4))!.Fish is { Length: 5 } f && f.All(e => e.Shoal), "fünf Heringe dicht beieinander");
        Assert.True(Sounder.Measure(lake, Boat(), Group(2, 0.3, 0.4))!.Fish.All(e => !e.Shoal), "zwei sind kein Schwarm");
        Assert.True(Sounder.Measure(lake, Boat(), Group(5, 0.8, 0.4))!.Fish.All(e => !e.Shoal), "große Fische sieht man einzeln");
        // auch wer am Rand des Kegels allein darin ist, gehört noch dazu
        Assert.True(Sounder.Measure(lake, Boat(-4), Group(5, 0.3, 0.4))!.Fish is { Length: >= 1 and < 5 } edge && edge.All(e => e.Shoal), "am Rand der Wolke");
    }

    // ---------------- Bild ----------------

    private static Sounding Flat(double ground, float hard = 1, params FishEcho[] fish) => new((float)ground, hard, 0, fish);

    private static SounderScreen.Dot[] Column(Sounding? s, double scale, long tick = 5)
    {
        var dots = new SounderScreen.Dot[SounderScreen.Rows];
        SounderScreen.Paint(s, scale, tick, dots);
        return dots;
    }

    private static int Light(SounderScreen.Dot d) => d.R + d.G + d.B;

    [Test]
    public static void EachMeasurementWritesOneColumn()
    {
        var screen = new SounderScreen();
        for (int i = 0; i < SounderScreen.Columns * 2 + 7; i++)
        {
            var before = (byte[])screen.Pixels.Clone();
            int column = screen.Oldest;
            bool all = screen.Add(Flat(4 + System.Math.Sin(i * 0.2)));
            Assert.True(!all, "bei gleichem Maßstab wird nicht alles neu gezeichnet");
            for (int k = 0; k < before.Length; k++)
                if (before[k] != screen.Pixels[k]) Assert.Equal(column, k / 3 % SounderScreen.Columns, $"Messung {i}: geänderte Spalte");
        }
        Assert.True(screen.Add(Flat(7)) && screen.Scale == 9, "wird es tiefer, wechselt der Maßstab");
        Assert.True(!screen.Add(Flat(4.5)) && screen.Scale == 9, "aber nicht gleich zurück");
        for (int i = 2; i < SounderScreen.Columns; i++) Assert.True(!screen.Add(Flat(3)) && screen.Scale == 9, "solange der tiefe Grund noch im Bild steht, bleibt er es");
        int more = 0;
        while (screen.Scale > 6 && more++ < 3) screen.Add(Flat(3));
        Assert.True(more is 1 or 2, "erst danach rückt es näher");
        Assert.True(screen.Add(new Sounding(null, 0, 0, [])) && screen.Scale == Sounder.Range, "ohne Grund das Ganze");
        Assert.True(!screen.Add(null) && screen.Scale == Sounder.Range, "ohne Wasser bleibt es, wie es ist");
        for (double ground = 0.5; ground <= Sounder.Range; ground += 0.1)
            foreach (double scale in SounderScreen.Scales)
            {
                double fit = SounderScreen.Fit(ground, scale);
                Assert.True(ground <= fit && SounderScreen.Fit(ground, fit) == fit, $"Grund bei {ground:0.0} steht im Bild ({fit})");
            }
    }

    [Test]
    public static void ThePictureShowsGroundAndFish()
    {
        foreach (double scale in SounderScreen.Scales)
        {
            double ground = scale * 0.8;
            var plain = Column(Flat(ground), scale);
            int row = (int)System.Math.Round(SounderScreen.RowOf(ground, scale));
            int brightest = Array.FindIndex(plain, 3, d => Light(d) > 450);
            Assert.True(System.Math.Abs(brightest - row) <= 1, $"Maßstab {scale}: Grundlinie in Zeile {brightest}, erwartet {row}");
            int Changed(Sounding s) => Column(s, scale).Zip(plain).Count(p => p.First != p.Second);
            double Of(double length, float strength = 1) => Changed(Flat(ground, 1, new FishEcho((float)(scale * 0.4), (float)length, strength, false)));
            Assert.True(Of(0.25) >= 1 && Of(1.3) > Of(0.6) && Of(0.6) >= Of(0.25) && Of(1.3) > Of(1.3, 0.1f), $"Maßstab {scale}: große Fische sind dicker, am Rand dünner ({Of(0.25)}, {Of(0.6)}, {Of(1.3)})");
            Assert.True(Of(1.3) < SounderScreen.Rows / 3, $"Maßstab {scale}: und verdecken nicht alles");
        }
        int Band(float hard) => Column(Flat(3, hard), 6).Skip((int)SounderScreen.RowOf(3, 6) - 1).Count(d => Light(d) > 300);
        Assert.True(Band(1) >= Band(0.15f) + 3 && Band(0.15f) >= 1, $"Fels ist ein breites Band, Schlamm ein Strich ({Band(1)} und {Band(0.15f)} Zeilen)");
        // eine Wolke ist ein Gesprenkel, keine Fläche und keine Sichel
        var herring = Enumerable.Range(0, 5).Select(i => new FishEcho(2 + i * 0.15f, 0.3f, 0.6f, true)).ToArray();
        int dots = 0, rows = 0;
        for (int tick = 0; tick < 40; tick++)
        {
            var with = Column(Flat(5, 1, herring), 6, tick);
            var without = Column(Flat(5), 6, tick);
            for (int r = (int)SounderScreen.RowOf(1.7, 6); r <= SounderScreen.RowOf(2.9, 6); r++, rows++)
                if (with[r] != without[r]) dots++;
        }
        Assert.True(dots > rows * 0.3 && dots < rows * 0.97, $"{dots * 100 / rows} % der Punkte einer Wolke sind gesetzt");
    }

    // ---------------- Gerät ----------------

    private static Vector3[] Corners(ModelBox b)
    {
        var m = new MeshData();
        Models.Emit(m, [b with { Hide = 0 }], 0, 0, 0, 1, 0);
        return [.. Enumerable.Range(0, m.VertexCount).Select(i => new Vector3(m.Positions[i * 3], m.Positions[i * 3 + 1], m.Positions[i * 3 + 2]) * 16)];
    }

    /// <summary>Trifft die Strecke von <paramref name="a"/> nach <paramref name="b"/> den (gedrehten) Quader? Geprüft an allen Flächen, Glas hat sie doppelt.</summary>
    private static bool Hits(Vector3[] box, Vector3 a, Vector3 b)
    {
        float enter = 0, leave = 1;
        for (int f = 0; f < box.Length / 4; f++)
        {
            Vector3 p = box[f * 4], n = Vector3.Normalize(Vector3.Cross(box[f * 4 + 1] - p, box[f * 4 + 2] - p)), inside = box.Aggregate(Vector3.Zero, (s, v) => s + v) / box.Length;
            if (Vector3.Dot(n, inside - p) > 0) n = -n;
            float da = Vector3.Dot(a - p, n), db = Vector3.Dot(b - p, n);
            if (da > 0 && db > 0) return false;
            if (da > 0) enter = MathF.Max(enter, da / (da - db));
            else if (db > 0) leave = MathF.Min(leave, da / (da - db));
        }
        return enter < leave;
    }

    [Test]
    public static void TheHelmsmanSeesTheScreen()
    {
        foreach (var kind in Helms)
        {
            var def = Boats.Get(kind);
            var form = Models.Boat(kind);
            var eye = Models.HelmsmanEye(def);
            var at = Models.SounderAt(kind);
            Vector3 way = eye - at.At, face = at.Turn(Vector3.UnitZ);
            float turned = MathF.Acos(Vector3.Dot(Vector3.Normalize(way), face)) * 180 / MathF.PI, wide = 2 * MathF.Atan(Models.SounderWide / 2 / way.Length()) * 180 / MathF.PI;
            Assert.True(turned < 22, $"{def.Name}: die Scheibe schaut {turned:0} Grad an den Augen vorbei");
            Assert.True(wide > 24, $"{def.Name}: sie füllt nur {wide:0} Grad");
            float down = MathF.Atan2(-(at.At - eye).Y, -(at.At - eye).Z) * 180 / MathF.PI;
            Assert.True(down is > 5 and < 32, $"{def.Name}: der Blick geht {down:0} Grad nach unten");
            var solid = form.Movers.Where(m => !Models.IsCloth(m) && m is not (BoatMover.Boom or BoatMover.Furled or BoatMover.Sheet or BoatMover.NetOut or BoatMover.JibFurled))
                .SelectMany(m => form.Boxes(m).Select(b => (Mover: m, Box: Corners(b).Select(c => c + form.Pivot(m)).ToArray()))).ToArray();
            var own = Models.SounderIn(kind).Select(Corners).ToArray();
            for (int i = 0; i <= 4; i++)
            for (int k = 0; k <= 4; k++)
            {
                var spot = at.At + at.Turn(new Vector3((i / 4f - 0.5f) * Models.SounderWide * 0.98f, (k / 4f - 0.5f) * Models.SounderHigh * 0.98f, 0.1f));
                foreach (var (mover, box) in solid) Assert.True(!Hits(box, eye, spot), $"{def.Name}: {mover} verdeckt die Scheibe bei {i}, {k} (Quader um {box[0]})");
                foreach (var box in own) Assert.True(!Hits(box, eye, spot), $"{def.Name}: das Gerät verdeckt seine eigene Scheibe bei {i}, {k} (Quader um {box[0]})");
            }
            // der Kasten steckt nirgends im Boot, nur der Fuß steht darauf
            var hull = solid.Where(s => s.Mover is BoatMover.Hull or BoatMover.Helm).ToArray();
            foreach (var box in own.Where(b => b.Min(c => c.Y) > at.At.Y - 3.9f))
                foreach (var (mover, other) in hull)
                    for (int e = 0; e < 24; e++)
                        Assert.True(!Hits(other, box[e], box[e % 4 == 3 ? e - 3 : e + 1]), $"{def.Name}: das Gerät steckt in {mover} (Quader um {other[0]}, Kante bei {box[e]})");
        }
    }

    /// <summary>Weder das Achterstag noch, bei gerefftem Segel, die Schot hängen dem Steuermann vor den Augen, auch wenn der Baum ein wenig schwingt.</summary>
    [Test]
    public static void NoRopeHangsInFrontOfTheHelmsman()
    {
        foreach (var kind in (BoatKind[])[BoatKind.SailBoat, BoatKind.Trawler])
        {
            var eye = Models.HelmsmanEye(Boats.Get(kind));
            var hull = Models.Boat(kind).Boxes(BoatMover.Hull).Select(Corners).ToArray();
            for (int yaw = -24; yaw <= 24; yaw++)
                for (int pitch = -14; pitch <= 30; pitch++)
                {
                    var way = Vector3.Transform(-Vector3.UnitZ, Quaternion.CreateFromYawPitchRoll(yaw * MathF.PI / 180, pitch * MathF.PI / 180, 0));
                    foreach (var box in hull) Assert.True(!Hits(box, eye, eye + way * 12), $"{Boats.Get(kind).Name}: gleich vor den Augen ist etwas ({yaw}, {pitch} Grad, Quader um {box[0]})");
                }
            foreach (float sway in (float[])[-0.05f, 0, 0.05f])
            {
                var (deck, boom) = Models.SheetLine(kind, Models.BoomStowed + sway);
                for (int i = 0; i <= 40; i++)
                {
                    var p = Vector3.Lerp(deck, boom, i / 40f) - eye;
                    if (p.Z > 0) continue; // hinter ihm
                    float aside = MathF.Atan2(-p.X, -p.Z) * 180 / MathF.PI;
                    Assert.True(p.Length() > 8 && aside > 18, $"{Boats.Get(kind).Name}: die Schot steht {aside:0} Grad links vom Bug, {p.Length():0} px vor den Augen");
                }
            }
        }
    }

    [Test]
    public static void TheDeviceDoesNotFlicker()
    {
        var found = new List<string>();
        void Look(string name, IReadOnlyList<ModelBox> boxes, IReadOnlyList<ModelBox>? beside = null)
        {
            var m = new MeshData();
            var labels = new List<string>();
            foreach (var (group, what) in new[] { (boxes, "Gerät"), (beside ?? [], "Rumpf") })
                for (int i = 0; i < group.Count; i++)
                {
                    int before = m.VertexCount / 4;
                    Models.Emit(m, [group[i]], 0, 0, 0, 1, 0);
                    for (int q = m.VertexCount / 4 - before; q > 0; q--) labels.Add($"{what} #{i}");
                }
            foreach (string hit in FlickerTests.Pairs(m, labels, labels.Count(l => l[0] == 'G'))) found.Add($"{name}: {hit}");
        }
        foreach (var kind in Helms) Look(Boats.Get(kind).Name, Models.SounderIn(kind), Models.Boat(kind).Boxes(BoatMover.Hull));
        Look("Gegenstand", Models.ModernItem(ItemIds.Sounder));
        Assert.True(found.Count == 0, $"{found.Count} Paare flimmernder Flächen: {string.Join("; ", found.Take(8))}");
        var points = Models.ModernItem(ItemIds.Sounder).SelectMany(Corners).ToArray();
        Assert.True(points.All(p => MathF.Min(p.X, MathF.Min(p.Y, p.Z)) > -1 && MathF.Max(p.X, MathF.Max(p.Y, p.Z)) < 17), "der Gegenstand passt in seinen Block");
    }

    [Test]
    public static void ItPingsNowAndThenWhileSomeoneIsAboard()
    {
        var boat = new BoatView(1, BoatKind.Trawler, default, 0);
        var noise = new BoatNoise(boat, new Random(1));
        int Pings(BoatFlags flags, int[] riders)
        {
            boat.Apply(new BoatStateMsg(1, flags, (byte)boat.Def.Steps.Length, 0, 1, 0, 0, riders));
            int n = 0;
            for (int i = 0; i < 1200; i++) noise.Step(new Wind(), 1 / 60.0, (sound, _, _) => n += sound == Sound.SounderPing ? 1 : 0);
            return n;
        }
        Assert.Equal(0, Pings(BoatFlags.None, [7, 0, 0, 0]), "ohne Gerät");
        Assert.Equal(0, Pings(BoatFlags.Sounder, [0, 0, 0, 0]), "wenn niemand an Bord ist");
        int heard = Pings(BoatFlags.Sounder, [0, 9, 0, 0]);
        Assert.True(heard is >= 7 and <= 10, $"in 20 Sekunden {heard} mal");
    }

    // ---------------- Anbauen ----------------

    [Test]
    public static void ItFitsEveryBoatWithAHelmOnce()
    {
        foreach (var def in Boats.All)
        {
            Assert.Equal(Helms.Contains(def.Kind), Sounder.Takes(def, BoatFlags.None, ItemIds.Sounder), def.Name);
            Assert.True(!Sounder.Takes(def, BoatFlags.Sounder | BoatFlags.Lit, ItemIds.Sounder) && !Sounder.Takes(def, BoatFlags.None, ItemIds.CircuitBoard), $"{def.Name}: nur eines, und nur das");
        }
    }

    /// <summary>Anna an einem gebauten See, 13 breit, ringsum Stein.</summary>
    private sealed class Game : IDisposable
    {
        public readonly GameServer Server;
        public readonly GameClient A;
        public readonly BlockPos Feet;

        public Game(string dir, BlockPos? feet = null)
        {
            Server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Echolot", Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false,
            });
            Server.Start();
            A = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            Feet = feet ?? A.StartPosition.ToBlockPos();
            Until(() => A.World.HasChunk(Feet.Chunk) && Server.PositionForTest("Anna") is not null, "Chunk");
            if (feet is not null) return;
            Server.SetBlocks([.. from x in Enumerable.Range(-8, 17) from z in Enumerable.Range(-24, 28) from y in Enumerable.Range(-7, 12)
                                 select (Feet.Offset(x, y, z), y >= 0 ? BlockIds.Air : System.Math.Abs(x) <= 6 && z is <= -3 and >= -22 && y > -7 ? BlockIds.Water : BlockIds.Stone)]);
            Server.AirTemperatureForTest = 15;
            Until(() => A.World.GetBlock(Feet.Offset(6, -1, -22)) == BlockIds.Water, "der See steht");
        }

        public Vec3d On(double x, double z) => new(Feet.X + 0.5 + x, Feet.Y - 1 + BlockRegistry.LiquidHeight(BlockIds.Water), Feet.Z + 0.5 + z);
        public void Until(Func<bool> done, string what) => Assert.Eventually(done, () => A.Poll(_ => { }), what, 20000);

        public void Ticks(int n)
        {
            long end = Server.TickForTest + n;
            Until(() => Server.TickForTest >= end, $"{n} Takte");
        }

        public int Launch(BoatKind kind, double z)
        {
            int id = Server.SpawnBoatForTest(kind, On(0, z), System.Math.PI / 2);
            Until(() => A.Boats.TryGetValue(id, out var b) && b.Finished, $"{kind} schwimmt");
            Stand(z);
            return id;
        }

        /// <summary>Neben das Boot stellen; wo Anna genau ist, spielt für den Klick keine Rolle, nur ob sie hinreicht.</summary>
        public void Stand(double z)
        {
            var at = On(0, z) + new Vec3d(0, 0.1, 1.9);
            Server.SetBlocks([(at.ToBlockPos().Offset(0, -1, 0), BlockIds.Planks)]);
            A.SendChat($"/tp {at.X} {at.Y + 1} {at.Z}".Replace(',', '.'));
            Until(() => (Server.PositionForTest("Anna")!.Value - at).Length < 2.5, "am Boot");
            Ticks(10);
        }

        public void Hold(ushort item, int count)
        {
            Server.SetSlotForTest("Anna", 0, new ItemStack(item, count));
            Until(() => Assert.Placed(A.Inventory[0], new ItemStack(item, count)), "in der Hand");
            A.SelectSlot(0);
            Ticks(3);
        }

        public bool Fitted(int id) => (A.Boats[id].Flags & BoatFlags.Sounder) != 0;
        public int Count(ushort item) => Enumerable.Range(0, A.Inventory.Size).Sum(i => A.Inventory[i].Id == item ? A.Inventory[i].Count : 0);

        public void Dispose()
        {
            A.Dispose();
            Server.Dispose();
        }
    }

    [Test]
    public static void ItIsFittedKeptAndGivenBack()
    {
        string dir = MechanicsTests.TempDir();
        BlockPos feet;
        try
        {
            using (var g = new Game(dir))
            {
                feet = g.Feet;
                // Ein Ruderboot nimmt es nicht: Der Klick lässt einsteigen
                int row = g.Launch(BoatKind.RowBoat, -7);
                g.Hold(ItemIds.Sounder, 1);
                g.A.UseEntity(row);
                g.Until(() => g.A.Aboard?.Boat.Id == row, "eingestiegen");
                g.A.BoatAction(BoatAct.Use);
                g.Ticks(6);
                Assert.True(!g.Fitted(row) && g.A.Inventory[0].Id == ItemIds.Sounder, "am Ruderboot bleibt es in der Hand");
                g.A.BoatAction(BoatAct.Leave);
                g.Until(() => g.A.Aboard is null, "ausgestiegen");
                g.Server.RemoveBoatForTest(row);

                // vom Ufer aus an den Kutter, dabei steigt man nicht ein
                int cutter = g.Launch(BoatKind.Trawler, -7);
                g.Hold(ItemIds.Sounder, 1);
                g.A.UseEntity(cutter);
                g.Until(() => g.Fitted(cutter) && g.A.Inventory[0].IsEmpty, "angebaut");
                Assert.True(g.A.Aboard is null, "und man steht noch am Ufer");
                g.Hold(ItemIds.Sounder, 1);
                g.A.UseEntity(cutter);
                g.Until(() => g.A.Aboard?.Boat.Id == cutter, "ein zweites passt nicht, der Klick lässt einsteigen");
                g.A.BoatAction(BoatAct.Use);
                g.Ticks(6);
                Assert.Equal(1, g.Count(ItemIds.Sounder), "das zweite bleibt in der Hand");
                Assert.True(Sounder.Runs(g.A.Boats[cutter].Flags, g.A.Boats[cutter].Riders), "mit Anna an Bord läuft es");

                // das Spiel misst selbst: sechs Blöcke tief, harter Grund
                var boat = g.A.Boats[cutter];
                var s = Sounder.Measure(g.A.World, boat.Position with { Y = boat.Position.Y + boat.Def.Draft - 0.1 }, []);
                Assert.True(s?.Ground is > 5.5f and < 6 && s.Hard == 1, $"gemessen {s?.Ground:0.00}, hart {s?.Hard}");
                g.A.BoatAction(BoatAct.Leave);
                g.Until(() => g.A.Aboard is null, "ausgestiegen");

                // vom Platz aus ans Elektroboot
                int electric = g.Launch(BoatKind.Electric, -15);
                g.Server.SetSlotForTest("Anna", 0, default);
                g.Until(() => g.A.Inventory[0].IsEmpty, "leere Hand");
                g.A.UseEntity(electric);
                g.Until(() => g.A.Aboard?.Boat.Id == electric, "eingestiegen");
                g.Hold(ItemIds.Sounder, 1);
                g.A.BoatAction(BoatAct.Use);
                g.Until(() => g.Fitted(electric) && g.A.Inventory[0].IsEmpty, "vom Platz aus angebaut");
                g.A.BoatAction(BoatAct.Leave);
                g.Until(() => g.A.Aboard is null, "ausgestiegen");
            }
            using (var g = new Game(dir, feet))
            {
                g.Until(() => g.A.Boats.Count == 2, "beide Boote sind wieder da");
                Assert.True(g.A.Boats.Values.All(b => (b.Flags & BoatFlags.Sounder) != 0), "mit ihrem Echolot");
                int cutter = g.Server.BoatsForTest().Single(b => b.Kind == BoatKind.Trawler).Id;
                g.Server.ClearInventoryForTest("Anna");
                g.Stand(-7);
                g.Hold(ItemIds.CrankSaw, 1);
                g.A.Attack(cutter);
                g.Until(() => g.Server.BoatsForTest().Length == 1, "zersägt");
                g.Until(() => g.Count(ItemIds.Sounder) == 1 && g.Count(ItemIds.TrawlerKeel) == 1, "das Echolot kommt zurück");
            }
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
