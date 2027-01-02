using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Lampen je Epoche und Wandfackel: Tabelle, Rezepte, Modelle, Symbole, Setzen an Boden, Wand und Decke, Herunterfallen.</summary>
public static class LampTests
{
    /// <summary>Blickrichtung und Seiten wie in <see cref="StorageParts.FaceOf"/>: die Westseite einer Wand im Osten, die Unterseite einer Decke.</summary>
    private const float LookEast = -MathF.PI / 2;
    private const int West = 1, Top = 2, Under = 3;

    [Test]
    public static void EveryAgeHasTwoLampsAndTheBetterOneShinesBrighter()
    {
        Assert.Equal(1, Lamps.Kinds.Count(k => k.Epoch == 0), "Steinzeit: die Kerze (Fackel, Feuerstelle und Öllampe gab es schon)");
        for (int epoch = 1; epoch <= 5; epoch++)
        {
            var pair = Lamps.Kinds.Where(k => k.Epoch == epoch).ToArray();
            Assert.Equal(2, pair.Length, $"Epoche {epoch}: zwei Lampen");
            Assert.True(pair[1].Light > pair[0].Light || pair[0].Light == 15, $"{pair[1].Name} leuchtet heller als {pair[0].Name}"); // die Skala endet bei 15
        }
        Assert.True(Lamps.Kinds.All(k => k.Light <= 15 && (k.Light > 7 || k.Key == "candle")), "jede Lampe außer der schwachen Kerze hält Monster fern (die erscheinen bis Licht 7)");
        Assert.True(Lamps.Kinds.Select(k => k.Name).Distinct().Count() == Lamps.Kinds.Length, "Namen sind eindeutig");

        var ids = new List<int>();
        foreach (var kind in Lamps.Kinds)
            for (int n = 0; n < kind.Variants; n++)
            {
                ushort id = (ushort)(kind.First + n);
                ids.Add(id);
                var def = BlockRegistry.Get(id);
                var (mount, facing, top) = Lamps.Placement(id);
                Assert.True(Lamps.Of(id) == kind && Lamps.Make(kind, mount, facing, top) == id, $"{kind.Name} {n}: Tabelle");
                Assert.True(def.Render == RenderKind.Model && def.Name == kind.Name && def.Drop == kind.First && !def.Solid, $"{kind.Name} {n}: Block");
                Assert.Equal(mount == Mount.Floor && !top, def.NeedsSupport, $"{kind.Name} {n}: braucht Boden");
                Assert.Equal(kind.Tall && !top || kind.Key == "chandelier" ? (byte)0 : kind.Light, def.LightEmission, $"{kind.Name} {n}: Licht"); // der Radleuchter ist leer
                Assert.Equal(n == 0, ItemCatalog.Listed.Any(d => d.Id == id), $"{kind.Name} {n}: im Verzeichnis");
            }
        Assert.True(ids.SequenceEqual(Enumerable.Range(BlockIds.LampFrom, BlockIds.LampEnd - BlockIds.LampFrom)), "die Lampen-Kennungen sind lückenlos");
        Assert.Equal((int)BlockIds.SleepEnd, (int)BlockIds.TorchWall, "die Wandfackel schließt an die Betten an");
        for (ushort id = BlockIds.TorchWall; id < BlockIds.LampFrom; id++)
        {
            ushort state = Lamps.TorchState(id);
            Assert.True(state != 0 && Lamps.WallTorch(state, Lamps.TorchFacing(id)) == id && !ItemCatalog.Listed.Any(d => d.Id == id), $"Wandfackel {id}");
        }
        Assert.True(Lamps.TorchState(BlockIds.LampFrom) == 0 && !Lamps.IsWallTorch(BlockIds.LampFrom), "die Grenzen stimmen");
        Assert.True(Lamps.Kinds.All(k => ItemCatalog.Source(k.First).Contains($"Licht {k.Light}")), "jede Lampe wird erklärt");
    }

    [Test]
    public static void RecipesModelsFlamesAndIcons()
    {
        foreach (var kind in Lamps.Kinds)
        {
            bool Blown(Recipe r) => r.Id is >= Selfcraft.Core.Content.KilnIds.FirstRecipe and < Selfcraft.Core.Content.KilnIds.FirstRecipe + Selfcraft.Core.Content.KilnIds.Recipes; // neben dem alten Weg einer mit geblasenem Lampenglas
            Assert.Equal(kind.Key is "iron_lantern" or "clockwork_lamp" or "miner_lamp" ? 1 : 0, Recipes.All.Count(r => r.Output.Id == kind.First && Blown(r)), $"{kind.Name}: Rezept mit Lampenglas");
            var recipes = Recipes.All.Where(r => r.Output.Id == kind.First && !Blown(r)).ToArray();
            Assert.Equal(kind.Key == "candle" ? 0 : kind.Key == "iron_lantern" ? 2 : 1, recipes.Length, $"{kind.Name}: Rezepte (Kerzen kocht man im Topf; die Laterne mit Glas oder Quarz)");
            Assert.True(recipes.All(r => r.Inputs.All(ItemRegistry.Exists) && r.Inputs.Length <= 9), $"{kind.Name}: Zutaten");
            Assert.True(kind.Epoch == 0 || kind.Key == "chandelier" || recipes[0].Inputs.Contains(Lamps.ByKey("candle").First), $"{kind.Name}: braucht Kerzen"); // in den Radleuchter steckt man sie

            var icon = TextureAtlas.BuildGridRgba(BlockRegistry.Get(kind.First).ItemTile);
            int covered = 0;
            for (int i = 3; i < icon.Length; i += 4)
                if (icon[i] >= 128) covered++;
            Assert.True(covered > 15, $"{kind.Name}: Symbol ({covered} Punkte)");
            Assert.True(Models.Item(kind.First).VertexCount > 0, $"{kind.Name}: Gegenstand");

            for (int n = 0; n < kind.Variants; n++)
            {
                ushort id = (ushort)(kind.First + n);
                var boxes = Models.Block(id);
                Assert.True(boxes is { Count: > 0 } && boxes.All(b => b.X0 >= -0.01 && b.X1 <= 16.01 && b.Y0 >= -0.01 && b.Y1 <= 16.01 && b.Z0 >= -0.01 && b.Z1 <= 16.01),
                    $"{kind.Name} {n}: Modell bleibt im Block");
                var flames = Flames.Of(id);
                bool post = kind.Tall && !Lamps.Placement(id).Top;
                Assert.True(post || kind.Key == "chandelier" ? flames.Count == 0 : flames.Count > 0, $"{kind.Name} {n}: Flamme"); // der leere Radleuchter brennt nicht
                // Jede Flamme sitzt dicht über einem Docht desselben Modells
                Assert.True(flames.All(f => boxes!.Any(b => f.X >= b.X0 - 0.5 && f.X <= b.X1 + 0.5 && f.Z >= b.Z0 - 0.5 && f.Z <= b.Z1 + 0.5 && System.Math.Abs(b.Y1 - f.Y) < 0.35)),
                    $"{kind.Name} {n}: Flamme auf dem Docht");
                Assert.Equal(Sound.None, Sounds.Spot(id), $"{kind.Name} {n}: still");
            }
        }
        for (int n = 1; n <= Lamps.MaxCandles; n++) // der Radleuchter mit Kerzen: je Kerze eine Flamme auf ihrem Docht
        {
            ushort id = Lamps.WithCandles(n);
            var boxes = Models.Block(id)!;
            var flames = Flames.Of(id);
            Assert.Equal(n, flames.Count, $"Radleuchter mit {n} Kerzen: Flammen");
            Assert.True(boxes.All(b => b.X0 >= -0.01 && b.X1 <= 16.01 && b.Y0 >= -0.01 && b.Y1 <= 16.01 && b.Z0 >= -0.01 && b.Z1 <= 16.01)
                        && flames.All(f => boxes.Any(b => f.X >= b.X0 - 0.5 && f.X <= b.X1 + 0.5 && f.Z >= b.Z0 - 0.5 && f.Z <= b.Z1 + 0.5 && System.Math.Abs(b.Y1 - f.Y) < 0.35)),
                $"Radleuchter mit {n} Kerzen: Modell und Flamme auf dem Docht");
        }
        foreach (ushort torch in new[] { BlockIds.Torch, BlockIds.TorchUnlit, BlockIds.TorchBurnedOut })
            for (int f = 0; f < 4; f++)
            {
                ushort id = Lamps.WallTorch(torch, f);
                Assert.Equal(torch == BlockIds.Torch ? 1 : 0, Flames.Of(id).Count, $"Wandfackel {f}: Flamme nur, wenn sie brennt");
                Assert.Equal(torch == BlockIds.Torch ? (byte)14 : (byte)0, BlockRegistry.Get(id).LightEmission, $"Wandfackel {f}: Licht");
                if (torch != BlockIds.Torch) continue;
                var (dx, dz) = Facings.Dir(f);
                var flame = Flames.Of(id)[0];
                Assert.True((flame.X - 8) * dx + (flame.Z - 8) * dz > 1, $"Wandfackel {f}: an der Wandseite");
            }
    }

    // ---------------- Auf dem Server ----------------

    internal sealed class Rig : IDisposable
    {
        public readonly string Dir = MechanicsTests.TempDir();
        public readonly GameServer Server;
        public readonly GameClient Client;
        public readonly BlockPos O;
        public readonly List<string> Chats = new();

        public Rig(Func<string, ServerOptions>? options = null)
        {
            Server = new GameServer((options ?? MechanicsTests.Options)(Dir));
            Server.Start();
            Client = GameClient.Connect("127.0.0.1", Server.Port, "Anna", TimeSpan.FromSeconds(10));
            O = MechanicsTests.Area(Client, Pump).Offset(0, 0, 2);
        }

        public void Pump() => Client.Poll(e => { if (e is ClientEvent.Chat c) Chats.Add(c.Text); });

        public BlockPos At(int x, int y = 0, int z = 0) => O.Offset(x, y, z);

        public ushort Block(BlockPos p) => Client.World.GetBlock(p);

        public void Build(params (BlockPos Pos, ushort Id)[] parts)
        {
            Assert.Eventually(() => parts.All(p => Client.World.HasChunk(p.Pos.Chunk)), Pump, "Chunks geladen");
            Server.SetBlocks(parts);
            Assert.Eventually(() => parts.All(p => Block(p.Pos) == p.Id), Pump, "Bauteile stehen beim Spieler");
        }

        /// <summary>Anna steht am Ursprung, blickt nach Osten und hält <paramref name="count"/> Stück.</summary>
        public void Hold(ushort item, int count)
        {
            Server.ClearInventoryForTest("Anna");
            Server.SetSlotForTest("Anna", 0, new ItemStack(item, count));
            Client.SelectSlot(0);
            Stand();
            Assert.Eventually(() => Client.Inventory[0].Id == item && Client.Inventory[0].Count == count, Pump, "in der Hand");
        }

        /// <summary>Anna steht am Ursprung und blickt nach Osten.</summary>
        public void Stand(bool sneak = false) => Client.SendMove(new Vec3d(O.X + 0.5, O.Y, O.Z + 0.5), LookEast, 0, sneak);

        public void Place(BlockPos p, int face, ushort expected, string what)
        {
            Client.RequestPlace(p, face);
            Assert.Eventually(() => Block(p) == expected, Pump, what);
        }

        /// <summary>Wie viele davon liegen oder stecken: nichts darf verschwinden oder sich verdoppeln.</summary>
        public int Total(ushort item) => Server.LooseItemCount(item) + Client.Inventory.CountOf(item);

        /// <summary>Dasselbe, nachdem Aufsammeln und Nachrichten eine Weile Zeit hatten.</summary>
        public int Settled(ushort item)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            void Wait(double until) { while (sw.Elapsed.TotalSeconds < until) { Pump(); Thread.Sleep(10); } }
            Wait(0.7);
            // Was gerade aufgehoben wird, liegt beim Server nicht mehr und steht beim Spieler noch nicht im Gepäck: noch einmal zählen, bis es stimmt
            int now = Total(item);
            for (int was = now + 1; was != now && sw.Elapsed.TotalSeconds < 5;)
            {
                was = now;
                Wait(sw.Elapsed.TotalSeconds + 0.2);
                now = Total(item);
            }
            return now;
        }

        public void Dispose()
        {
            Client.Dispose();
            Server.Dispose();
            try { Directory.Delete(Dir, recursive: true); } catch { /* egal */ }
        }
    }

    [Test]
    public static void ChandelierTakesCandlesAndGivesThemBack()
    {
        using var rig = new Rig();
        ushort empty = Lamps.ByKey("chandelier").First, candle = Lamps.ByKey("candle").First;
        var spot = rig.At(2, 1);
        rig.Build((rig.At(2, -1), BlockIds.Stone), (rig.At(2, 2), BlockIds.Stone), (spot, empty));
        Assert.Equal((byte)0, BlockRegistry.Get(empty).LightEmission, "leer dunkel");
        rig.Hold(candle, 10);
        for (int n = 1; n <= Lamps.MaxCandles; n++)
        {
            int count = n;
            rig.Client.UseBlock(spot);
            Assert.Eventually(() => rig.Block(spot) == Lamps.WithCandles(count) && rig.Client.Inventory.CountOf(candle) == 10 - count, rig.Pump, $"Kerze {count} steckt");
            var def = BlockRegistry.Get(Lamps.WithCandles(n));
            Assert.True(def.LightEmission == System.Math.Min(15, 8 + n) && def.Drop == empty && !ItemCatalog.Listed.Any(d => d.Id == def.Id) && Lamps.Of(def.Id)!.Key == "chandelier", $"{n} Kerzen: Licht {def.LightEmission}");
        }
        rig.Client.UseBlock(spot);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("voll")), rig.Pump, "mehr als acht passen nicht");
        Assert.Equal(2, rig.Client.Inventory.CountOf(candle), "die übrigen bleiben in der Hand");
        rig.Client.RequestBreak(spot);
        Assert.Eventually(() => rig.Block(spot) == BlockIds.Air, rig.Pump, "abgebaut");
        Assert.Equal(10, rig.Settled(candle), "alle Kerzen wieder da");
        Assert.Equal(1, rig.Total(empty), "und der leere Leuchter");
    }

    [Test]
    public static void TorchesStandOnTheFloorOrStickToTheWall()
    {
        using var rig = new Rig();
        // Boden in x = 0…3, eine Wand bei x = 3
        rig.Build((rig.At(0, -1), BlockIds.Stone), (rig.At(1, -1), BlockIds.Stone), (rig.At(2, -1), BlockIds.Stone), (rig.At(3, -1), BlockIds.Stone),
            (rig.At(3), BlockIds.Stone), (rig.At(3, 1), BlockIds.Stone));
        rig.Hold(BlockIds.Torch, 4);
        rig.Place(rig.At(2), West, Lamps.WallTorch(BlockIds.Torch, 1), "an die angeklickte Wand im Osten, obwohl darunter Boden ist");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(rig.At(2)) is > 47 and <= 48, "brennt auch an der Wand 48 Stunden");
        rig.Place(rig.At(1), Top, BlockIds.Torch, "auf den Boden");
        rig.Place(rig.At(2, 1), -1, Lamps.WallTorch(BlockIds.Torch, 1), "ohne Boden sucht sie sich die Wand");
        Assert.Eventually(() => rig.Client.Inventory[0].Count == 1, rig.Pump, "drei verbraucht");

        // Abbrennen an der Wand
        rig.Server.SetBlockTimerForTest(rig.At(2), 0);
        Assert.Eventually(() => rig.Block(rig.At(2)) == Lamps.WallTorch(BlockIds.TorchBurnedOut, 1), rig.Pump, "abgebrannt, bleibt an der Wand", timeoutMs: 5000);

        // Wand weg: beide fallen, die abgebrannte als unangezündete
        rig.Client.SendMove(new Vec3d(rig.O.X - 3.5, rig.O.Y, rig.O.Z + 0.5), LookEast, 0);
        rig.Server.SetBlocks((rig.At(3), BlockIds.Air), (rig.At(3, 1), BlockIds.Air));
        Assert.Eventually(() => rig.Block(rig.At(2)) == BlockIds.Air && rig.Block(rig.At(2, 1)) == BlockIds.Air, rig.Pump, "ohne Wand heruntergefallen");
        Assert.Eventually(() => rig.Total(BlockIds.Torch) == 2 && rig.Total(BlockIds.TorchUnlit) == 1, rig.Pump,
            "eine aus der Hand, eine von der Wand, die abgebrannte unangezündet");
    }

    [Test]
    public static void AnUnlitWallTorchCanBeLit()
    {
        using var rig = new Rig();
        rig.Build((rig.At(2, -1), BlockIds.Stone), (rig.At(3), BlockIds.Stone));
        rig.Hold(BlockIds.TorchUnlit, 1);
        ushort unlit = Lamps.WallTorch(BlockIds.TorchUnlit, 1);
        rig.Place(rig.At(2), West, unlit, "unangezündet an der Wand");
        rig.Hold(BlockIds.Torch, 1);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        rig.Client.Ignite(rig.At(2), false);
        while (sw.Elapsed.TotalSeconds < 1.3) { rig.Pump(); Thread.Sleep(10); }
        rig.Client.Ignite(rig.At(2), true);
        Assert.Eventually(() => rig.Block(rig.At(2)) == Lamps.WallTorch(BlockIds.Torch, 1), rig.Pump, "mit der brennenden Fackel angezündet");
        Assert.True(rig.Server.BlockTimerHoursLeftForTest(rig.At(2)) is > 47, "brennt jetzt 48 Stunden");
    }

    [Test]
    public static void LampsGoWhereTheyHold()
    {
        using var rig = new Rig();
        rig.Build((rig.At(0, -1), BlockIds.Stone), (rig.At(1, -1), BlockIds.Stone), (rig.At(2, -1), BlockIds.Stone), (rig.At(3), BlockIds.Stone),
            (rig.At(1, 3), BlockIds.Stone));
        var copper = Lamps.ByKey("copper_lamp");
        rig.Hold(copper.First, 2);
        rig.Place(rig.At(1, 2), Under, Lamps.Make(copper, Mount.Ceiling), "unter die Decke");
        rig.Place(rig.At(1), Top, Lamps.Make(copper, Mount.Floor), "auf den Boden");

        var sconce = Lamps.ByKey("sconce");
        rig.Hold(sconce.First, 2);
        rig.Client.RequestPlace(rig.At(0), Top);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("Wandleuchter") && c.Contains("Wand")), rig.Pump, "der Server sagt, warum nicht");
        Assert.True(rig.Block(rig.At(0)) == BlockIds.Air && rig.Client.Inventory[0].Count == 2, "nichts gesetzt, nichts verbraucht");
        rig.Place(rig.At(2), West, Lamps.Make(sconce, Mount.Wall, 1), "an die Wand");

        // Decke, Wand und Boden weg: jede Lampe fällt und gibt sich her
        rig.Client.SendMove(new Vec3d(rig.O.X - 3.5, rig.O.Y, rig.O.Z + 0.5), LookEast, 0);
        rig.Server.SetBlocks((rig.At(1, 3), BlockIds.Air), (rig.At(3), BlockIds.Air));
        Assert.Eventually(() => rig.Block(rig.At(1, 2)) == BlockIds.Air && rig.Block(rig.At(2)) == BlockIds.Air, rig.Pump, "ohne Halt heruntergefallen");
        Assert.Eventually(() => rig.Total(sconce.First) == 2 && rig.Server.LooseItemCount(copper.First) == 1, rig.Pump, "nichts geht verloren");
        Assert.Equal(Lamps.Make(copper, Mount.Floor), rig.Block(rig.At(1)), "die stehende bleibt");

        // Abbauen gibt den Gegenstand, egal wie sie angebracht war
        rig.Client.RequestBreak(rig.At(1));
        Assert.Eventually(() => rig.Block(rig.At(1)) == BlockIds.Air && rig.Server.LooseItemCount(copper.First) == 2, rig.Pump, "abgebaut");
    }

    [Test]
    public static void TheStreetLampIsTwoBlocksAndOneItem()
    {
        using var rig = new Rig();
        rig.Build((rig.At(1, -1), BlockIds.Stone), (rig.At(2, -1), BlockIds.Stone), (rig.At(2, 1), BlockIds.Stone));
        var street = Lamps.ByKey("street_lamp");
        ushort post = Lamps.Make(street, Mount.Floor), head = Lamps.Make(street, Mount.Floor, top: true);
        rig.Hold(street.First, 3);
        // Über dem zweiten Platz ist ein Block: dort passt sie nicht hin
        rig.Client.RequestPlace(rig.At(2), Top);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("zwei freie Blöcke")), rig.Pump, "braucht Höhe");
        rig.Place(rig.At(1), Top, post, "Mast");
        Assert.Eventually(() => rig.Block(rig.At(1, 1)) == head && rig.Client.Inventory[0].Count == 2, rig.Pump, "Kopf darüber, eine verbraucht");

        // Kopf abbauen: beide weg, genau eine Lampe
        rig.Client.RequestBreak(rig.At(1, 1));
        Assert.Eventually(() => rig.Block(rig.At(1)) == BlockIds.Air && rig.Block(rig.At(1, 1)) == BlockIds.Air, rig.Pump, "beide Teile weg");
        Assert.Eventually(() => rig.Total(street.First) == 3, rig.Pump, "eine Lampe zurück");

        rig.Server.ClearLyingForTest(); // die erste Lampe kann noch am Boden liegen und käme sonst zu den zweien dazu
        rig.Hold(street.First, 2);
        rig.Place(rig.At(1), Top, post, "Mast");
        int before = rig.Settled(street.First);
        rig.Client.RequestBreak(rig.At(1));
        Assert.Eventually(() => rig.Block(rig.At(1, 1)) == BlockIds.Air, rig.Pump, "Mast abgebaut: Kopf geht mit");
        Assert.Equal(before + 1, rig.Settled(street.First), "Mast abgebaut: genau eine Lampe zurück");

        rig.Place(rig.At(1), Top, post, "Mast");
        Assert.Eventually(() => rig.Block(rig.At(1, 1)) == head, rig.Pump, "Kopf");
        before = rig.Settled(street.First);
        Grip.Pickaxe(rig.Server, rig.Client, rig.Pump);
        rig.Client.RequestBreak(rig.At(1, -1));
        Assert.Eventually(() => rig.Block(rig.At(1)) == BlockIds.Air && rig.Block(rig.At(1, 1)) == BlockIds.Air, rig.Pump, "Boden abgebaut: beide Teile fallen");
        Assert.Equal(before + 1, rig.Settled(street.First), "Boden abgebaut: genau eine Lampe zurück");
    }

    [Test]
    public static void TheStreetLampNeverDoubles()
    {
        using var rig = new Rig();
        var street = Lamps.ByKey("street_lamp");
        ushort post = Lamps.Make(street, Mount.Floor), head = Lamps.Make(street, Mount.Floor, top: true);
        rig.Build((rig.At(1, -1), BlockIds.Stone), (rig.At(1), post), (rig.At(1, 1), head),
            (rig.At(2, -1), BlockIds.Stone), (rig.At(2), post), (rig.At(2, 1), head));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();

        // Ohne Warten dazwischen: beide Nachrichten kommen im selben Server-Takt an
        rig.Client.RequestBreak(rig.At(1));
        rig.Client.RequestBreak(rig.At(1, 1));
        Assert.Eventually(() => rig.Block(rig.At(1)) == BlockIds.Air && rig.Block(rig.At(1, 1)) == BlockIds.Air, rig.Pump, "beide Teile weg");
        Assert.Equal(1, rig.Settled(street.First), "Mast und Kopf zugleich: eine Lampe");

        rig.Client.RequestBreak(rig.At(2, -1));
        rig.Client.RequestBreak(rig.At(2, 1));
        Assert.Eventually(() => rig.Block(rig.At(2)) == BlockIds.Air && rig.Block(rig.At(2, 1)) == BlockIds.Air, rig.Pump, "beide Teile weg");
        Assert.Equal(2, rig.Settled(street.First), "Boden und Kopf zugleich: eine weitere Lampe");
    }

    [Test]
    public static void TheWashPanDoesNotSwallowALamp()
    {
        using var rig = new Rig();
        rig.Server.Info.Settings.FallingBlocks = false; // der Boden hängt hier in der Luft
        var copper = Lamps.ByKey("copper_lamp");
        var street = Lamps.ByKey("street_lamp");
        rig.Build((rig.At(1, -1), BlockIds.Sand), (rig.At(1), Lamps.Make(copper, Mount.Floor)),
            (rig.At(2, -1), BlockIds.Sand), (rig.At(2), BlockIds.Torch),
            (rig.At(3, -1), BlockIds.Gravel), (rig.At(3), Lamps.Make(street, Mount.Floor)), (rig.At(3, 1), Lamps.Make(street, Mount.Floor, top: true)));

        foreach (var (x, filled, item) in new[] { (1, ItemIds.WashPanSand, copper.First), (2, ItemIds.WashPanSand, BlockIds.Torch), (3, ItemIds.WashPanGravel, street.First) })
        {
            rig.Hold(ItemIds.WashPan, 1);
            rig.Client.UseBlock(rig.At(x, -1));
            if (item == street.First) rig.Client.RequestBreak(rig.At(x, 1)); // im selben Takt am Kopf: trotzdem nur eine Lampe
            Assert.Eventually(() => rig.Client.Inventory.CountOf(filled) == 1 && rig.Block(rig.At(x, -1)) == BlockIds.Air
                                    && rig.Block(rig.At(x)) == BlockIds.Air && rig.Block(rig.At(x, 1)) == BlockIds.Air, rig.Pump, $"Pfanne {x} gefüllt, Platz darüber leer");
            Assert.Equal(1, rig.Settled(item), $"Pfanne {x}: die Leuchte fällt als Gegenstand herunter, genau einmal");
        }
    }

    [Test]
    public static void LampsFallWithDecayingLeaves()
    {
        using var rig = new Rig();
        var street = Lamps.ByKey("street_lamp");
        rig.Build((rig.At(1, -1), BlockIds.Leaves), (rig.At(1), BlockIds.Torch),
            (rig.At(2, -1), BlockIds.Leaves), (rig.At(2), Lamps.Make(street, Mount.Floor)), (rig.At(2, 1), Lamps.Make(street, Mount.Floor, top: true)),
            (rig.At(3, -1), BlockIds.Log));
        rig.Server.ClearInventoryForTest("Anna");
        rig.Stand();

        Grip.Axe(rig.Server, rig.Client, rig.Pump);
        rig.Client.RequestBreak(rig.At(3, -1)); // das letzte Holz: das Laub verschwindet und gibt nichts her
        Assert.Eventually(() => rig.Block(rig.At(1, -1)) == BlockIds.Air && rig.Block(rig.At(2, -1)) == BlockIds.Air, rig.Pump, "Laub zerfallen", timeoutMs: 30000);
        Assert.Eventually(() => rig.Block(rig.At(1)) == BlockIds.Air && rig.Block(rig.At(2)) == BlockIds.Air && rig.Block(rig.At(2, 1)) == BlockIds.Air, rig.Pump,
            "nichts schwebt", timeoutMs: 3000);
        Assert.Equal(1, rig.Settled(BlockIds.Torch), "die Fackel fällt mit");
        Assert.Equal(1, rig.Settled(street.First), "die Gaslaterne fällt mit, genau einmal");
    }

    [Test]
    public static void NothingHangsOnDoorsOrBesideFences()
    {
        using var rig = new Rig();
        rig.Build((rig.At(2, -1), BlockIds.Stone), (rig.At(3, -1), BlockIds.Stone), (rig.At(3), BlockIds.WattleFence));
        var sconce = Lamps.ByKey("sconce"); // hängt nur an Wänden
        rig.Hold(sconce.First, 1);
        foreach (ushort support in new ushort[] { BlockIds.WattleFence, BlockIds.WoodDoor })
        {
            rig.Server.SetBlocks((rig.At(3), support));
            Assert.Eventually(() => rig.Block(rig.At(3)) == support, rig.Pump, "Stütze steht");
            rig.Chats.Clear();
            rig.Client.RequestPlace(rig.At(2), West);
            Assert.Eventually(() => rig.Chats.Any(c => c.Contains("Wandleuchter")), rig.Pump, $"{BlockRegistry.Get(support).Name}: trägt keine Wandlampe");
            Assert.True(rig.Block(rig.At(2)) == BlockIds.Air && rig.Client.Inventory[0].Count == 1, "nichts gesetzt, nichts verbraucht");
        }
    }

    [Test]
    public static void LampsAreNoRoofAndSayHowFarTheyReach()
    {
        for (ushort id = BlockIds.LampFrom; id < BlockIds.LampEnd; id++)
            Assert.True(!Selfcraft.Core.Time.Weather.StopsRain(id), $"{BlockRegistry.Get(id).Name}: hält keinen Regen ab");

        var street = Lamps.ByKey("street_lamp");
        Assert.Equal(6, street.SafeRadius, "die Flamme sitzt einen Block höher");
        Assert.True(Lamps.ByKey("candle").Light == 7 && Lamps.ByKey("candle").SafeRadius == 0 && Lamps.ByKey("iron_lantern").Light > BlockRegistry.Get(BlockIds.Torch).LightEmission,
            "Kerze schwach, Laterne heller als die Fackel (Vintage Story)");
        string text = ItemCatalog.Source(street.First);
        Assert.True(text.Contains("Steht zwei Blöcke hoch auf dem Boden") && text.Contains("6 Blöcken") && !text.Contains(" oder "), text);
        Assert.Equal(SoundGround.Metal, Sounds.Ground(street.First), "Stahl klingt nach Metall");

        foreach (var kind in Lamps.Kinds)
        {
            var (lo, hi) = Models.LampBounds(kind.First);
            Assert.True(lo.X >= 0 && lo.Y >= 0 && lo.Z >= 0 && hi.X <= 16 && hi.Y <= 16 && hi.Z <= 16 && hi.Y > lo.Y, $"{kind.Name}: Umriss im Block");
        }
    }
}
