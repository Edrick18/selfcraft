using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Jagd: Bogen, Pfeile und Speerwurf, Treffer an Tieren und Wänden, Aufsammeln, Haltbarkeit.</summary>
public static class HuntTests
{
    /// <summary>Blickrichtung nach +X (Osten).</summary>
    internal const double East = -System.Math.PI / 2;

    internal sealed class Field(GameServer server, GameClient client, BlockPos feet, Action pump, List<ClientEvent> events)
    {
        public GameServer Server => server;
        public GameClient A => client;
        public BlockPos Feet => feet;
        public Action Pump => pump;
        public List<ClientEvent> Events => events;

        public void Give(int slot, ushort item, int count = 1)
        {
            server.SetSlotForTest("Anna", slot, new ItemStack(item, count));
            Assert.Eventually(() => client.Inventory[slot].Id == item && client.Inventory[slot].Count == count, pump, "im Feld");
        }

        public int Count(ushort item) => client.Inventory.CountOf(item);

        public ClientEntity[] Shots() => client.Entities.Values.Where(e => e.Kind == EntityKind.Projectile).ToArray();

        /// <summary>Spannen, <paramref name="hold"/> Sekunden halten, loslassen.</summary>
        public void Shoot(double yaw, double pitch, double hold = 1.1)
        {
            client.Shoot(false, yaw, pitch);
            Wait(hold);
            client.Shoot(true, yaw, pitch);
        }

        public void Wait(double seconds)
        {
            var until = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < until) { pump(); Thread.Sleep(10); }
        }

        /// <summary>Eine Wand aus Stein quer zur Schussrichtung, <paramref name="distance"/> Blöcke östlich.</summary>
        public void Wall(int distance, ushort block)
        {
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -2; dz <= 2; dz++)
            for (int dy = 0; dy <= 3; dy++) blocks.Add((feet.Offset(distance, dy, dz), block));
            server.SetBlocks([.. blocks]);
            Assert.Eventually(() => client.World.GetBlock(feet.Offset(distance, 1, 0)) == block, pump, "Wand");
        }
    }

    internal static void Run(Action<Field> body)
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
                Admins = ["Anna"], SpawnCreatures = false,
            });
            server.Start();
            server.NoShotBreakForTest = server.NoSpreadForTest = true;
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            var events = new List<ClientEvent>();
            void Pump() => a.Poll(events.Add);
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var blocks = new List<(BlockPos, ushort)>();
            for (int dz = -4; dz <= 4; dz++)
            for (int dx = -4; dx <= 12; dx++)
            {
                blocks.Add((feet.Offset(dx, -1, dz), BlockIds.Stone));
                for (int dy = 0; dy <= 4; dy++) blocks.Add((feet.Offset(dx, dy, dz), BlockIds.Air));
            }
            server.SetBlocks([.. blocks]);
            Assert.Eventually(() => a.World.GetBlock(feet.Offset(12, 0, 4)) == BlockIds.Air && a.World.GetBlock(feet.Offset(0, -1, 0)) == BlockIds.Stone, Pump, "Boden steht");
            server.AirTemperatureForTest = 10;
            body(new Field(server, a, feet, Pump, events));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }

    [Test]
    public static void RecipesShapesAndModels()
    {
        Assert.True(Recipes.All.Single(r => r.Output.Id == ItemIds.SimpleBow).Inputs.SequenceEqual([ItemIds.ShapedStave, ItemIds.FlaxString]), "Bogen aus geschnitztem Stab und Sehne (BowyerTests)");
        foreach (var (recipe, arrow, head) in new[] { (166, ItemIds.FlintArrow, ItemIds.FlintArrowhead), (167, ItemIds.StoneArrow, ItemIds.StoneArrowhead) })
        {
            var r = Recipes.Get(recipe)!;
            Assert.Equal(arrow, r.Output.Id, "Pfeil");
            Assert.True(r.Inputs.SequenceEqual(new[] { head, ItemIds.Stick, ItemIds.Feather }), "Spitze, Schaft, Feder");
        }
        foreach (var (kind, head) in new[] { (WorkKind.Knapping, ItemIds.FlintArrowhead), (WorkKind.StoneKnapping, ItemIds.StoneArrowhead) })
        {
            var piece = Workpieces.For(kind).Single(w => w.Output.Id == head);
            Assert.Equal(6, piece.Output.Count, "sechs Pfeilspitzen je Stein");
        }
        foreach (var id in new[] { ItemIds.FlintArrowhead, ItemIds.StoneArrowhead, ItemIds.FlintArrow, ItemIds.StoneArrow, ItemIds.SimpleBow })
        {
            Assert.True(!Models.Item(id).IsEmpty, $"Form von {ItemRegistry.Get(id).Name}");
            var icon = TextureAtlas.BuildGridRgba(ItemRegistry.Get(id).Tile);
            Assert.True(Enumerable.Range(0, icon.Length / 4).Any(i => icon[i * 4 + 3] >= 128), $"Bild von {ItemRegistry.Get(id).Name}");
        }
        foreach (var id in new[] { ItemIds.FlintArrow, ItemIds.StoneArrow, ItemIds.FlintSpear, ItemIds.StoneSpear })
        {
            Assert.True(!Models.Projectile(id).IsEmpty, "Geschoss im Flug");
            // Pfeile bringen nur einen Zuschlag zum Bogen mit, bei Stein und Feuerstein einen Abzug; aus dem schwächsten Bogen bleibt Schaden übrig
            var shot = Hunting.ProjectileOf(id)!;
            Assert.True(shot.Shot.Speed > 0 && Hunting.Damage(shot.Shot, Hunting.AddsToBow(shot.Kind) ? Hunting.LauncherOf(ItemIds.SimpleBow) : null) >= 2, $"Werte: {ItemRegistry.Get(id).Name}");
        }
        Assert.True(Hunting.IsRanged(ItemIds.SimpleBow) && Hunting.IsRanged(ItemIds.FlintSpear) && !Hunting.IsRanged(ItemIds.FlintKnife), "nur Bogen und Speer");
        Assert.True(Hunting.IsRanged(ItemIds.Crossbow) && Hunting.IsRanged(ItemIds.SteelJavelin), "auch Armbrust und Wurfspieß");
    }

    [Test]
    public static void EveryEpochHasSeveralVariants()
    {
        foreach (var epoch in Enum.GetValues<Epoch>())
        {
            if (epoch >= Epoch.Electric) // Strom und Moderne: je eine Waffe, die etwas kann, was keine frühere kann (OutfitTests)
            {
                var own = Hunting.Launchers.Single(l => l.Epoch == epoch && !GunState.Has(l.Item)); // die Schusswaffen prüfen GunBuildTests und CartridgeTests
                var shot = Hunting.Projectiles.Single(p => p.Epoch == epoch && !p.Shot.Bullet);
                Assert.True(own.Powered && Hunting.Fits(own, shot.Item) && (shot.Shot.Line > 0 || shot.Shot.Sleep > 0), $"{epoch}: Akku, eigenes Geschoss, eigenes Verhalten");
                continue;
            }
            Assert.True(Hunting.Launchers.Count(l => l.Epoch == epoch) >= 2, $"{epoch}: mindestens zwei Bögen oder Armbrüste");
            if (epoch != Epoch.Mechanics) // die Mechanik schießt mit den Pfeilen und Bolzen der Eisenzeit
                Assert.True(Hunting.Projectiles.Count(p => p.Epoch == epoch) >= 2, $"{epoch}: mindestens zwei Geschosse");
        }
        var made = Recipes.All.Select(r => r.Output.Id).Concat(Forging.All.Select(f => f.Output.Id))
            .Concat(new[] { WorkKind.Knapping, WorkKind.StoneKnapping }.SelectMany(Workpieces.For).Select(w => w.Output.Id)).Concat(WeaponBench.Plans.Select(p => p.Output))
            .Concat(ItemCatalog.Processes().Select(p => p.Output)).ToHashSet(); // dazu alles von der Waffenbank und aus der Gussform
        foreach (var l in Hunting.Launchers)
        {
            var def = ItemRegistry.Get(l.Item);
            Assert.True(def.Tool is { } t && t.Kind == (l.Crossbow ? ToolKind.Crossbow : ToolKind.Bow) && t.Durability == l.Durability, $"{def.Name}: Werkzeug");
            Assert.True(made.Contains(l.Item), $"{def.Name}: herstellbar");
            foreach (bool loaded in new[] { false, true })
                Assert.True(!Models.LauncherMesh(l.Item, 1, loaded).IsEmpty, $"{def.Name}: Form beim Spannen");
        }
        foreach (var p in Hunting.Projectiles)
        {
            Assert.True(made.Contains(p.Item) || Creatures.All.Any(c => c.Drops.Any(d => d.Item == p.Item)), $"{ItemRegistry.Get(p.Item).Name}: herstellbar oder Beute");
            Assert.True(!Models.Projectile(p.Item).IsEmpty, $"{ItemRegistry.Get(p.Item).Name}: fliegt sichtbar");
        }
        foreach (var m in Metals.ToolMetals) Assert.True(made.Contains(Hunting.Arrowhead(m)), $"Spitze aus {Metals.Name(m)} vom Amboss");
        var items = Hunting.Launchers.Select(l => l.Item).Concat(Hunting.Projectiles.Select(p => p.Item))
            .Concat(Metals.ToolMetals.Select(Hunting.Arrowhead)).ToList();
        Assert.Equal(items.Count, items.Select(i => ItemRegistry.Get(i).Name).Distinct().Count(), "jeder heißt anders");
        foreach (var id in items)
        {
            var icon = TextureAtlas.BuildGridRgba(ItemRegistry.Get(id).Tile);
            Assert.True(Enumerable.Range(0, icon.Length / 4).Count(i => icon[i * 4 + 3] >= 128) >= 12, $"{ItemRegistry.Get(id).Name}: Bild");
            Assert.True(!Models.Item(id).IsEmpty, $"{ItemRegistry.Get(id).Name}: Form");
        }
    }

    [Test]
    public static void BetterGearHitsHarder()
    {
        var arrow = Hunting.Of(ItemIds.FlintArrow)!;
        var simple = Hunting.LauncherOf(ItemIds.SimpleBow);
        var longbow = Hunting.LauncherOf(ItemIds.LongBow);
        Assert.True(Hunting.Damage(arrow, longbow) > Hunting.Damage(arrow, simple), "Langbogen trifft härter");
        Assert.True(Hunting.Speed(arrow, 1, longbow) > Hunting.Speed(arrow, 1, simple), "und schießt weiter");
        Assert.True(longbow!.Draw > simple!.Draw, "dafür spannt er länger");
        Assert.True(Hunting.LauncherOf(ItemIds.WinchCrossbow)!.Power > Hunting.LauncherOf(ItemIds.Crossbow)!.Power, "Winde schlägt härter");
        // je Metall mehr Schaden
        foreach (var of in new Func<Metal, ushort>[] { Hunting.ArrowOf, Hunting.BroadheadOf, Hunting.SpearOf, Hunting.JavelinOf })
        {
            var damage = ToolMaterials.Classic.Select(m => Hunting.Of(of(m))!.Damage).ToList();
            Assert.True(damage.SequenceEqual(damage.OrderBy(d => d)) && damage.Distinct().Count() == damage.Count, "besseres Metall, mehr Schaden");
        }
    }

    [Test]
    public static void CrossbowLoadsThenShootsOnClick() => Run(f =>
    {
        f.Give(0, ItemIds.Crossbow);
        f.Give(1, ItemIds.IronBolt, 3);
        f.A.SelectSlot(0);
        f.Wall(8, BlockIds.Planks);
        f.Shoot(East, 0.03, hold: 1.0); // zu kurz: nicht geladen
        f.Wait(0.4);
        Assert.True(Hunting.Loaded(f.A.Inventory[0]).Count == 0 && f.Count(ItemIds.IronBolt) == 3 && f.Shots().Length == 0, "noch nicht geladen");

        f.Shoot(East, 0.03, hold: 2.4);
        Assert.Eventually(() => Hunting.Loaded(f.A.Inventory[0]) == (ItemIds.IronBolt, 1) && f.Count(ItemIds.IronBolt) == 2, f.Pump, "ein Bolzen liegt auf");
        Assert.True(ItemRegistry.Describe(f.A.Inventory[0], 0).Contains("Eisenbolzen"), "die Beschreibung nennt ihn");
        f.Wait(0.3);
        Assert.True(f.Shots().Length == 0, "Laden schießt nicht");

        f.Shoot(East, 0.03, hold: 0);
        Assert.Eventually(() => f.Shots() is [{ ItemId: ItemIds.IronBolt }] && f.A.Inventory[0] is { Data: 1, Extra: 0 }, f.Pump, "Klick schießt ihn ab");
    });

    [Test]
    public static void RepeatingCrossbowHoldsFiveBolts() => Run(f =>
    {
        f.Give(0, ItemIds.RepeatingCrossbow);
        f.Give(1, ItemIds.IronBolt, 7);
        f.A.SelectSlot(0);
        f.Wall(10, BlockIds.Planks);
        f.Shoot(East, 0.05, hold: 3.2);
        Assert.Eventually(() => Hunting.Loaded(f.A.Inventory[0]).Count == 5 && f.Count(ItemIds.IronBolt) == 2, f.Pump, "fünf im Magazin");
        for (int i = 0; i < 6; i++) // der sechste Klick findet nichts mehr und lädt auch nicht so schnell
        {
            f.Shoot(East, 0.05, hold: 0);
            f.Wait(0.75);
        }
        Assert.Eventually(() => f.A.Inventory[0] is { Data: 5, Extra: 0 }, f.Pump, "fünf Schüsse");
        Assert.True(f.Count(ItemIds.IronBolt) == 2, "die übrigen bleiben im Gepäck");
    });

    [Test]
    public static void CrossbowWithoutBoltsSaysSo() => Run(f =>
    {
        f.Give(0, ItemIds.SteelCrossbow);
        f.Give(1, ItemIds.FlintArrow, 5); // Pfeile passen nicht
        f.A.SelectSlot(0);
        f.Shoot(East, 0, hold: 0.1);
        Assert.Eventually(() => f.Events.Any(e => e is ClientEvent.Chat c && c.Text.Contains("keine Bolzen")), f.Pump, "Hinweis");
        Assert.True(f.Count(ItemIds.FlintArrow) == 5 && f.Shots().Length == 0, "nichts verschossen");
    });

    [Test]
    public static void ShootMessageAndAim()
    {
        foreach (IMessage m in new IMessage[] { new ShootMsg(false, 0, 0), new ShootMsg(true, 1.25f, -0.5f) })
            Assert.Equal(m, Protocol.Decode(Protocol.Encode(m).AsSpan(4)), "Nachricht hin und zurück");
        var east = Hunting.Direction(East, 0);
        Assert.True(System.Math.Abs(east.X - 1) < 1e-6 && System.Math.Abs(east.Z) < 1e-6, "Blick nach Osten");
        Assert.True(Hunting.Direction(0, System.Math.PI / 2).Y > 0.999, "Blick nach oben");
        foreach (double pitch in new[] { -1.4, -0.3, 0, 0.7, 1.5 })
            Assert.True(System.Math.Abs(Hunting.UnpackPitch(Hunting.PackPitch(pitch)) - pitch) < 1e-3, "Neigung übersteht die Meldung");
        Assert.True(Hunting.Speed(Hunting.Of(ItemIds.FlintArrow)!, 0.5) < Hunting.Speed(Hunting.Of(ItemIds.FlintArrow)!, 1), "halb gespannt ist langsamer");
    }

    [Test]
    public static void ArrowSticksInTheWallAndFallsWithIt() => Run(f =>
    {
        f.Give(0, ItemIds.SimpleBow);
        f.Give(1, ItemIds.FlintArrow, 3);
        f.A.SelectSlot(0);
        f.Wall(8, BlockIds.Planks);
        f.Shoot(East, 0.03);
        Assert.Eventually(() => f.Count(ItemIds.FlintArrow) == 2, f.Pump, "ein Pfeil weniger");
        double wallX = f.Feet.X + 8;
        Assert.Eventually(() => f.Shots() is [{ } s] && System.Math.Abs(s.Position.X - wallX) < 0.3, f.Pump, "er steckt in der Wand");
        f.Wait(0.3); // der fliegende Pfeil ist kurz vor der Wand schon nah, beim Einschlag wird er neu gemeldet
        var stuck = f.Shots()[0];
        Assert.Equal(ItemIds.FlintArrow, stuck.ItemId, "Feuersteinpfeil");
        f.Wait(0.8);
        Assert.True(f.Shots() is [{ } still] && still.Id == stuck.Id && (still.Position - stuck.Position).Length < 0.01, "er bleibt, wo er ist");
        Assert.Eventually(() => f.A.Inventory[0].Data == 1, f.Pump, "der Bogen nutzt sich ab");
        f.Wall(8, BlockIds.Air);
        Assert.Eventually(() => f.Shots().Length == 0 && f.A.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == ItemIds.FlintArrow), f.Pump,
            "ohne Wand fällt er als Pfeil herunter");
    });

    [Test]
    public static void ArrowNearbyIsPickedUpAgain() => Run(f =>
    {
        f.Give(0, ItemIds.SimpleBow);
        f.Give(1, ItemIds.StoneArrow, 2);
        f.A.SelectSlot(0);
        f.Shoot(East, -1.15); // vor die eigenen Füße
        Assert.Eventually(() => f.Count(ItemIds.StoneArrow) == 1, f.Pump, "abgeschossen");
        Assert.Eventually(() => f.Count(ItemIds.StoneArrow) == 2 && f.Shots().Length == 0, f.Pump, "und wieder aufgesammelt");
    });

    [Test]
    public static void ArrowHurtsAnAnimal() => Run(f =>
    {
        f.Give(0, ItemIds.SimpleBow);
        f.Give(1, ItemIds.FlintArrow, 2);
        f.A.SelectSlot(0);
        var at = f.Feet.Offset(5, 0, 0);
        int sheep = f.Server.SpawnAnimalForTest(EntityKind.Sheep, Livestock.Male, new Vec3d(at.X + 0.5, at.Y, at.Z + 0.5), generation: 5); // zahm: Ein wildes liefe schon beim Spannen weg
        Assert.Eventually(() => f.A.Entities.ContainsKey(sheep), f.Pump, "Schaf zu sehen");
        float before = f.Server.AnimalForTest(sheep)!.Value.Health;
        f.A.Shoot(false, East, 0);
        f.Wait(1.1);
        // auf das Schaf zielen, wo es jetzt steht (es läuft vielleicht), mit etwas Vorhalt für den Fall
        var target = f.A.Entities[sheep].Position + new Vec3d(0, 0.75, 0);
        var eye = f.A.StartPosition + new Vec3d(0, 1.52, 0);
        var d = target - eye;
        double flat = System.Math.Sqrt(d.X * d.X + d.Z * d.Z);
        f.A.Shoot(true, System.Math.Atan2(-d.X, -d.Z), System.Math.Atan2(d.Y + 0.12, flat));
        Assert.Eventually(() => f.Server.AnimalForTest(sheep) is { } now && now.Health < before, f.Pump, "getroffen");
        float after = f.Server.AnimalForTest(sheep)!.Value.Health;
        // einfacher Bogen 3, Feuersteinpfeil −0,5; der Pfeil sticht, und die Wolle (15 %) hält Stiche schlecht ab (Faktor 0,7, also 10,5 %). Seine
        // Schadensstufe 1 nimmt ihr davon noch 3 %, es kommen 2,5 × (1 − 0,105 × 0,97) Schaden an
        Assert.True(System.Math.Abs(before - after - 2.245) < 0.01, $"2,25 Schaden durch die Wolle, waren {before - after}");
        Assert.Eventually(() => f.A.Entities.Values.Any(e => e.Kind == EntityKind.Item && e.ItemId == ItemIds.FlintArrow) || f.Count(ItemIds.FlintArrow) == 2, f.Pump,
            "der Pfeil liegt beim Tier");
    });

    /// <summary>Wer kaum gespannt hat, trifft irgendwohin, wer steht und zielt, dorthin, wohin er schaut. Die Zahlen prüfen die MeleeTests.</summary>
    [Test]
    public static void AimingDecidesWhereTheArrowGoes() => Run(f =>
    {
        f.Server.NoSpreadForTest = false;
        f.Give(0, ItemIds.LongBow);
        f.Give(1, ItemIds.FlintArrow, 24);
        f.A.SelectSlot(0);
        f.Wall(10, BlockIds.Planks);
        double Widest(double hold, int shots)
        {
            double most = 0;
            for (int i = 0; i < shots; i++)
            {
                f.Shoot(East, 0.1, hold);
                f.Wait(0.55);
                foreach (var s in f.Shots()) most = System.Math.Max(most, System.Math.Abs(s.Position.Z - (f.Feet.Z + 0.5)));
                foreach (var s in f.Shots()) f.Server.RemoveCreatureForTest(s.Id);
            }
            return most;
        }
        // Langbogen: 94,2 % genau, höchstens 0,022 Rad daneben, auf 9,5 Blöcken also 0,21; Pfeile stecken etwas verstreut in der Wand
        double aimed = Widest(1.0, 8);
        Assert.True(aimed < 0.3, $"gezielt höchstens 0,2 Blöcke daneben, waren {aimed:0.00}");
    });

    [Test]
    public static void ThrownSpearWearsAndComesBack() => Run(f =>
    {
        f.Give(0, ItemIds.FlintSpear);
        f.A.SelectSlot(0);
        f.Shoot(East, -1.15, hold: 0.8);
        Assert.Eventually(() => f.A.Inventory[0].Id == ItemIds.FlintSpear && f.A.Inventory[0].Data == 1, f.Pump,
            "geworfen, aufgesammelt, einmal abgenutzt");
    });

    [Test]
    public static void NoArrowsNoShotAndShortDrawDoesNothing() => Run(f =>
    {
        f.Give(0, ItemIds.SimpleBow);
        f.A.SelectSlot(0);
        f.Shoot(East, 0);
        Assert.Eventually(() => f.Events.Any(e => e is ClientEvent.Chat c && c.Text.Contains("keine Pfeile")), f.Pump, "Hinweis");
        f.Wait(0.3);
        Assert.True(f.Shots().Length == 0 && f.A.Inventory[0].Data == 0, "nichts geschossen");

        f.Give(1, ItemIds.FlintArrow, 2);
        f.Shoot(East, 0, hold: 0.05);
        f.Wait(0.5);
        Assert.True(f.Shots().Length == 0 && f.Count(ItemIds.FlintArrow) == 2, "zu kurz gespannt: nichts");
    });

    // ---------------- Fadenkreuz: blass, bis etwas losfliegt ----------------

    private static void ReadyExactlyFrom(ItemStack held, double from)
    {
        string name = ItemRegistry.Get(held.Id).Name;
        Assert.True(!Hunting.Ready(held, from - 0.01, 0) && Hunting.Ready(held, from, 0), $"{name}: blass bis {from:0.00} s, dann voll");
        Assert.True(!Hunting.Ready(held, from + 1, 0.01), $"{name}: blass in der Pause nach dem Schuss");
    }

    /// <summary>Kurz vor der Grenze ist das Fadenkreuz blass und nichts fliegt, kurz danach ist es voll und der Schuss geht los.</summary>
    private static void FliesOnlyWhenReady(Field f, ushort item, ushort ammo)
    {
        string name = ItemRegistry.Get(item).Name;
        double from = Hunting.MinDraw(item), early = from - 0.2, late = from + 0.05; // der Server rechnet zwei Schritte für die Leitung dazu
        f.Wait(0.7); // die Pause nach dem letzten Schuss
        int had = f.Count(ammo);
        Assert.True(!Hunting.Ready(f.A.Inventory[0], early, 0), $"{name}: nach {early:0.00} s blass");
        f.Shoot(East, 0.03, early);
        f.Wait(0.3);
        Assert.True(f.Count(ammo) == had, $"{name}: nach {early:0.00} s fliegt nichts");
        Assert.True(Hunting.Ready(f.A.Inventory[0], late, 0), $"{name}: nach {late:0.00} s voll");
        f.Shoot(East, 0.03, late);
        Assert.Eventually(() => f.Count(ammo) == had - 1, f.Pump, $"{name}: nach {late:0.00} s fliegt er");
    }

    [Test]
    public static void EveryBowShootsOnceTheCrosshairIsFull() => Run(f =>
    {
        var bows = Hunting.Launchers.Where(l => !l.Crossbow).ToList();
        Assert.True(bows.Count == 8, $"alle Bögen: {bows.Count}");
        f.A.SelectSlot(0);
        f.Wall(8, BlockIds.Planks);
        f.Give(1, ItemIds.FlintArrow, 20);
        foreach (var bow in bows)
        {
            ReadyExactlyFrom(new ItemStack(bow.Item, 1), bow.Draw * Hunting.BowMinShare);
            Assert.True(Bowyer.Tuned(Bowyer.Strung(new ItemStack(bow.Item, 1), sinew: true), wet: true)!.MinDraw == bow.MinDraw, "Holz, Sehne und Regen ändern daran nichts");
            f.Give(0, bow.Item);
            FliesOnlyWhenReady(f, bow.Item, ItemIds.FlintArrow);
        }
    });

    [Test]
    public static void ASpearFliesOnceTheCrosshairIsFull() => Run(f =>
    {
        f.A.SelectSlot(0);
        f.Wall(8, BlockIds.Planks);
        ReadyExactlyFrom(new ItemStack(ItemIds.FlintSpear, 1), Hunting.SpearMinDraw);
        f.Give(0, ItemIds.FlintSpear);
        FliesOnlyWhenReady(f, ItemIds.FlintSpear, ItemIds.FlintSpear);
        ReadyExactlyFrom(new ItemStack(ItemIds.SteelJavelin, 1), Hunting.JavelinMinDraw);
        f.Give(0, ItemIds.SteelJavelin);
        FliesOnlyWhenReady(f, ItemIds.SteelJavelin, ItemIds.SteelJavelin);

        // gleich den nächsten: Der Wurfspieß ist schneller ausgeholt, als die Pause dauert
        f.Give(0, ItemIds.SteelJavelin);
        f.Give(2, ItemIds.SteelJavelin);
        f.Wait(0.7);
        f.Shoot(East, 0.03, 0.4);
        f.A.SelectSlot(2);
        f.Shoot(East, 0.03, Hunting.JavelinMinDraw);
        Assert.True(!Hunting.Ready(f.A.Inventory[0], Hunting.JavelinMinDraw, 0.1), "in der Pause blass");
        f.Wait(0.3);
        Assert.True(f.A.Inventory[0].IsEmpty && f.Count(ItemIds.SteelJavelin) == 1, "der erste ist weg, der zweite noch da");
    });

    [Test]
    public static void ALoadedCrossbowIsReadyAfterItsPause() => Run(f =>
    {
        foreach (var bow in Hunting.Launchers.Where(l => l.Crossbow && l.Gun is null))
        {
            var empty = new ItemStack(bow.Item, 1);
            var loaded = Hunting.WithLoad(empty, ItemIds.IronBolt, bow.Magazine);
            string name = ItemRegistry.Get(bow.Item).Name;
            Assert.True(!Hunting.Ready(empty, 9, 0), $"{name}: ungeladen schießt sie nicht");
            Assert.True(Hunting.Ready(loaded, 0, 0) && !Hunting.Ready(loaded, 0, 0.01), $"{name}: geladen sofort, außer in der Pause");
            if (bow.Powered) Assert.True(!Hunting.Ready(loaded with { Data = bow.Durability }, 0, 0), $"{name}: nicht mit leerem Akku");
        }
        f.Server.SetSlotForTest("Anna", 0, Hunting.WithLoad(new ItemStack(ItemIds.RepeatingCrossbow, 1), ItemIds.IronBolt, 5));
        Assert.Eventually(() => Hunting.Loaded(f.A.Inventory[0]).Count == 5, f.Pump, "geladen in der Hand");
        f.A.SelectSlot(0);
        f.Wait(0.3);
        f.Shoot(East, 0.05, hold: 0);
        Assert.Eventually(() => Hunting.Loaded(f.A.Inventory[0]).Count == 4, f.Pump, "der erste");
        f.Shoot(East, 0.05, hold: 0);
        f.Wait(0.3);
        Assert.True(Hunting.Loaded(f.A.Inventory[0]).Count == 4, "gleich danach, noch blass, fliegt keiner");
        f.Wait(0.4);
        f.Shoot(East, 0.05, hold: 0);
        Assert.Eventually(() => Hunting.Loaded(f.A.Inventory[0]).Count == 3, f.Pump, "nach der Pause der zweite");
    });
}
