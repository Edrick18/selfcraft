using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Kampf: Rüstung der Tiere und Monster (je Schadensart), Durchdringung der Waffen und Geschosse, Anzeige.</summary>
public static class CombatTests
{
    private static bool Close(float a, float b) => System.Math.Abs(a - b) < 0.001f;

    private static float Through(float damage, float penetration, EntityKind kind, DamageType type) =>
        Combat.ThroughArmor(damage, Creatures.Get(kind).ArmorAgainst(type), penetration);

    /// <summary>Was die Waffe durchbringt; ihre Schadensart folgt aus Bauform und Art.</summary>
    private static float Through(ToolInfo tool, EntityKind kind) => Through(tool.Damage, tool.Penetration, kind, DamageTypes.Of(tool));

    private static float Through(Hunting.ShotInfo shot, EntityKind kind, DamageType type) => Through(shot.Damage, shot.Penetration, kind, type);

    /// <summary>Was das Geschoss durchbringt; seine Schadensart folgt aus der Art (Breitspitze Hieb, sonst Stich).</summary>
    private static float Through(ushort ammo, EntityKind kind) =>
        Through(Hunting.Of(ammo)!, kind, DamageTypes.Of(Hunting.ProjectileOf(ammo)!.Kind));

    [Test]
    public static void ArmorFormula()
    {
        Assert.True(Close(Combat.ThroughArmor(10, 0, 0), 10), "ohne Rüstung alles");
        Assert.True(Close(Combat.ThroughArmor(10, 0.4f, 0), 6), "40 % Rüstung halten 40 % ab");
        Assert.True(Close(Combat.ThroughArmor(10, 0.4f, 0.5f), 8), "halbe Durchdringung: nur noch 20 %");
        Assert.True(Close(Combat.ThroughArmor(10, 0.4f, 1), 10), "volle Durchdringung übergeht sie");
    }

    [Test]
    public static void CreaturesHaveTheirArmor()
    {
        var armor = new (EntityKind Kind, float Armor)[]
        {
            (EntityKind.Hare, 0), (EntityKind.Chicken, 0), (EntityKind.Deer, 0.05f), (EntityKind.Wolf, 0.1f), (EntityKind.Goat, 0.1f),
            (EntityKind.Sheep, 0.15f), (EntityKind.Cattle, 0.2f), (EntityKind.Mudwalker, 0.25f), (EntityKind.Pig, 0.3f), (EntityKind.Bear, 0.4f), (EntityKind.Crawler, 0.5f),
            (EntityKind.Spitter, 0.15f), (EntityKind.Scurrier, 0.05f), (EntityKind.Hulk, 0.6f),
            (EntityKind.Crayfish, 0.1f), (EntityKind.ShoreCrab, 0.1f), (EntityKind.Frog, 0), (EntityKind.Duck, 0), (EntityKind.Jellyfish, 0),
            (EntityKind.Dolphin, 0.1f), (EntityKind.Seal, 0.15f), (EntityKind.SeaTurtle, 0.4f), (EntityKind.Ray, 0), (EntityKind.Octopus, 0), (EntityKind.ReefShark, 0.15f), (EntityKind.Whale, 0.3f),
            (EntityKind.Gull, 0), (EntityKind.Heron, 0),
        };
        foreach (var (kind, value) in armor) Assert.Equal(value, Creatures.Get(kind).Armor, Creatures.Get(kind).Name);
        Assert.Equal(Creatures.All.Count, armor.Length, "jede Art ist geprüft");
    }

    [Test]
    public static void ProjectilesPierceByKindAndMetal()
    {
        var expected = new (ushort Item, float Penetration)[]
        {
            (ItemIds.FlintArrow, 0.15f), (ItemIds.StoneArrow, 0.1f), (ItemIds.CopperArrow, 0.2f), (ItemIds.BronzeArrow, 0.23f),
            (ItemIds.IronArrow, 0.52f), (ItemIds.SteelArrow, 0.32f), // Eisen: vierkantiger Dorn
            (Hunting.BroadheadOf(Metal.Copper), 0.05f), (Hunting.BroadheadOf(Metal.Steel), 0.17f),
            (ItemIds.IronBolt, 0.52f), (ItemIds.SteelBolt, 0.57f),
            (ItemIds.FlintSpear, 0.35f), (ItemIds.StoneSpear, 0.35f), (Hunting.SpearOf(Metal.Iron), 0.42f),
            (Hunting.JavelinOf(Metal.Copper), 0.3f), (Hunting.JavelinOf(Metal.Steel), 0.42f),
        };
        foreach (var (item, value) in expected)
            Assert.True(Close(Hunting.Of(item)!.Penetration, value), $"{ItemRegistry.Get(item).Name}: {Hunting.Of(item)!.Penetration}");
        Assert.True(Hunting.Projectiles.All(p => p.Shot.Penetration is > 0 and <= 0.9f), "jedes Geschoss durchdringt, höchstens 90 %");
    }

    [Test]
    public static void BodkinLosesFarLessThanABroadheadAgainstABear()
    {
        // Der Dorn sticht, der Jagdpfeil haut: der Bär hält Hiebe etwas besser aus als Stiche, der Vorsprung des Jagdpfeils schrumpft also noch etwas mehr
        ushort bodkinId = ItemIds.IronArrow, broadId = Hunting.BroadheadOf(Metal.Iron);
        var bodkin = Hunting.Of(bodkinId)!;
        var broad = Hunting.Of(broadId)!;
        Assert.True(Through(bodkinId, EntityKind.Bear) / bodkin.Damage > 0.8f, "der Dorn verliert am Bären unter 20 %");
        Assert.True(Through(broadId, EntityKind.Bear) / broad.Damage < 0.66f, "der Jagdpfeil über ein Drittel");
        // Der Vorsprung des Jagdpfeils schrumpft von 2,5 ohne Rüstung auf unter 1 am Bären (ganz aufgeholt wird er nicht)
        Assert.True(Close(Through(broadId, EntityKind.Hare) - Through(bodkinId, EntityKind.Hare), 2.5f), "am Hasen 2,5 mehr");
        Assert.True(Through(broadId, EntityKind.Bear) - Through(bodkinId, EntityKind.Bear) is > 0 and < 1, "am Bären weniger als 1 mehr");
    }

    [Test]
    public static void SledgeBeatsSwordAgainstACrawler()
    {
        ToolInfo sword = ItemRegistry.Tool(Metals.Tool(Metal.Iron, MetalTool.Sword))!;
        ToolInfo hammer = ItemRegistry.Tool(Metals.Tool(Metal.Iron, MetalTool.Hammer))!;
        ToolInfo sledge = ItemRegistry.Tool(ToolForms.Of(Metal.Iron, ToolForm.Sledge))!;
        Assert.True(sword.Damage > sledge.Damage, "auf dem Papier trifft das Schwert härter");
        Assert.True(Through(sledge, EntityKind.Crawler) > Through(sword, EntityKind.Crawler), "durch den Steinpanzer kommt der Vorschlaghammer weiter");
        Assert.True(Through(sword, EntityKind.Hare) > Through(sledge, EntityKind.Hare), "ohne Rüstung bleibt das Schwert vorn");
        Assert.True(Through(hammer, EntityKind.Crawler) / hammer.Damage > Through(sword, EntityKind.Crawler) / sword.Damage,
            "auch der Schmiedehammer verliert weniger als das Schwert");
    }

    [Test]
    public static void ArmorAndPenetrationAreShown()
    {
        ushort sword = Metals.Tool(Metal.Iron, MetalTool.Sword);
        ushort pike = ToolForms.Of(Metal.Iron, ToolForm.Pike);
        foreach (var (item, text) in new[]
                 {
                     (sword, "Durchdringung 22 %, Hieb"), (pike, "Durchdringung 57 %, Stich"), (ItemIds.IronArrow, "Durchdringung 52 %, Stich"),
                     (Metals.Tool(Metal.Iron, MetalTool.Hammer), "Durchdringung 52 %, Wucht"),
                     (Hunting.BroadheadOf(Metal.Iron), ", Hieb"), // Breitspitzen hauen
                     (ItemIds.FlintSpear, "; geworfen: Schaden 6, Durchdringung 35 %, Stich"),
                 })
            Assert.True(ItemRegistry.Describe(new ItemStack(item, 1)).Contains(text), ItemRegistry.Describe(new ItemStack(item, 1)));
        Assert.True(ItemCatalog.OtherUses(sword).Contains("Im Nahkampf: Schaden") && ItemCatalog.OtherUses(sword).Contains("Durchdringung 22 %, Hieb"),
            "Nachschlagewerk: Schwert");
        Assert.True(ItemCatalog.OtherUses(ItemIds.IronArrow).Contains("Durchdringung 52 %, Stich"), "Nachschlagewerk: Pfeil");
        Assert.True(ItemCatalog.OtherUses(ItemIds.FlintSpear).Contains("Im Nahkampf: Schaden") && ItemCatalog.OtherUses(ItemIds.FlintSpear).Contains("Geworfen, voll ausgeholt: Schaden 6, Durchdringung 35 %, Stich"),
            "Nachschlagewerk: Speer im Nahkampf und geworfen");
        Assert.True(ItemCatalog.OtherUses(Hunting.BroadheadOf(Metal.Iron)).Contains(", Hieb"), "Nachschlagewerk: Breitspitze haut");
        Assert.True(!ItemCatalog.OtherUses(ItemIds.Stick).Contains("Durchdringung"), "ein Stock ist keine Waffe");
        string hide = ItemCatalog.Source(ItemIds.Hide);
        Assert.True(hide.Contains("Bär (Rüstung 40 %)") && hide.Contains("Hase,"), hide);
    }

    // ---------------- Am Server ----------------

    private sealed class Field(GameServer server, GameClient client, BlockPos feet, Action pump)
    {
        public GameServer Server => server;
        public GameClient A => client;

        public void Hold(int slot, ushort item)
        {
            if (item != 0) server.SetSlotForTest("Anna", slot, new ItemStack(item, 1));
            Assert.Eventually(() => client.Inventory[slot].Id == item, pump, "im Feld");
            client.SelectSlot(slot);
        }

        public void Wait(double seconds)
        {
            var until = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < until) { pump(); Thread.Sleep(10); }
        }

        public void Until(Func<bool> condition, string what, int timeoutMs = 15000) => Assert.Eventually(condition, pump, what, timeoutMs);

        public int Spawn(EntityKind kind, double distance)
        {
            int id = server.SpawnWildForTest(kind, Spot(distance));
            Assert.Eventually(() => client.Entities.ContainsKey(id), pump, "zu sehen");
            return id;
        }

        public Vec3d Spot(double distance) => new(feet.X + 0.5 + distance, feet.Y, feet.Z + 0.5);

        public float Health(int id) => server.AnimalForTest(id)!.Value.Health;

        /// <summary>Wartet auf den Treffer und gibt zurück, wie viel Leben er gekostet hat.</summary>
        public float Lost(int id, float before)
        {
            Assert.Eventually(() => server.AnimalForTest(id) is { } now && now.Health < before, pump, "getroffen");
            return before - Health(id);
        }

        /// <summary>Schießt auf das Tier und gibt zurück, wie viel Leben es gekostet hat.</summary>
        public float Shoot(int id, double distance, Hunting.ShotInfo shot)
        {
            float before = Health(id);
            Loose(id, distance, shot);
            return Lost(id, before);
        }

        /// <summary>Spannen oder ausholen, dann mit Vorhalt für den Fall auf das Tier an der Stelle schießen.</summary>
        public void Loose(int id, double distance, Hunting.ShotInfo shot)
        {
            client.Shoot(false, -System.Math.PI / 2, 0);
            Wait(1.1);
            var spot = Spot(distance);
            server.MoveAnimalForTest(id, spot);
            var eye = client.StartPosition + new Vec3d(0, 1.52, 0);
            var d = spot + new Vec3d(0, Creatures.Get(client.Entities[id].Kind).Height / 2, 0) - eye;
            double flat = System.Math.Sqrt(d.X * d.X + d.Z * d.Z);
            double fall = 0.5 * shot.Gravity * flat * flat / (shot.Speed * shot.Speed);
            client.Shoot(true, System.Math.Atan2(-d.X, -d.Z), System.Math.Atan2(d.Y + fall, flat));
        }

        /// <summary>So viele Stücke davon liegen am Boden.</summary>
        public int Lying(ushort item) => client.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == item).Sum(e => e.Count);
    }

    private static void Run(Action<Field> body, WorldSettings? settings = null)
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
                Admins = ["Anna"], SpawnCreatures = false,
                // die Tiere sollen nur stillhalten, nicht beißen
                Settings = settings ?? new WorldSettings { CreatureStrength = 0, CreatureHostility = CreatureHostility.Off },
            });
            server.Start();
            server.NoShotBreakForTest = true;
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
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
            body(new Field(server, a, feet, Pump));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { /* der Server hält vielleicht noch eine Datei */ }
        }
    }

    [Test]
    public static void ServerAppliesArmorToHits() => Run(f =>
    {
        // Faust gegen die Schwarte, Schwert gegen den Bären, Vorschlaghammer und Streitkolben gegen den Steinpanzer, dazu Schwert und
        // Schmiedehammer gegen Stein und Schlamm (der Hammer zerbricht den Stein, das Schwert schneidet den Schlamm)
        ushort sword = Metals.Tool(Metal.Iron, MetalTool.Sword), hammer = Metals.Tool(Metal.Iron, MetalTool.Hammer);
        var hits = new (EntityKind Kind, ushort Weapon)[]
        {
            (EntityKind.Pig, 0), (EntityKind.Bear, sword),
            (EntityKind.Crawler, ToolForms.Of(Metal.Iron, ToolForm.Sledge)), (EntityKind.Crawler, ToolForms.Of(Metal.Iron, ToolForm.Mace)),
            (EntityKind.Crawler, hammer), (EntityKind.Crawler, sword),
            (EntityKind.Mudwalker, sword), (EntityKind.Mudwalker, hammer),
        };
        var lostBy = new Dictionary<(EntityKind, ushort), float>();
        int slot = 0;
        foreach (var (kind, weapon) in hits)
        {
            f.Hold(slot++, weapon);
            var tool = ItemRegistry.Tool(weapon);
            // die Schadensart der Waffe in der Hand bestimmt, welche Rüstung des Tiers zählt
            float expected = Through(tool?.Damage ?? ItemRegistry.FistDamage, tool?.Penetration ?? 0, kind, DamageTypes.Of(tool));
            int id = f.Spawn(kind, 1.5);
            float before = f.Health(id);
            f.Server.MoveAnimalForTest(id, f.Spot(1.5));
            f.A.Attack(id);
            float lost = f.Lost(id, before);
            Assert.True(Close(lost, expected), $"{Creatures.Get(kind).Name}: {expected:0.00} erwartet, {lost:0.00} verloren");
            lostBy[(kind, weapon)] = lost;
            f.Server.RemoveCreatureForTest(id);
            f.Wait(1.0); // bis man wieder ausholen kann
        }
        Assert.True(lostBy[(EntityKind.Crawler, hammer)] > lostBy[(EntityKind.Crawler, sword)], "der Hammer macht dem Klüftling mehr zu schaffen als das Schwert");
        Assert.True(lostBy[(EntityKind.Mudwalker, sword)] > lostBy[(EntityKind.Mudwalker, hammer)], "das Schwert macht dem Schlickgänger mehr zu schaffen als der Hammer");
    });

    // ---------------- Beute der Monster ----------------

    private static readonly CreatureDef[] Monsters = [.. Creatures.All.Where(c => c.Category == CreatureCategory.Monster)];

    /// <summary>Was die Monster fallen lassen, ist ein kleiner Lohn: nie mehr, als ein abgebauter Block davon hergibt. Und jeder erfährt, woher es kommt.</summary>
    [Test]
    public static void MonsterLootIsASmallReward()
    {
        var rng = new Random(7);
        double Mined(ushort block, ushort item)
        {
            var tool = ItemRegistry.Tool(Metals.Tool(Metal.Steel, BlockRegistry.Get(block).Material == BlockMaterial.Soil ? MetalTool.Shovel : MetalTool.Pickaxe));
            // Ein Erzblock gibt einen Klumpen: Es zählt, was der Hammer daraus macht
            return Enumerable.Range(0, 20000).Average(_ => BlockDrops.Roll(block, tool, rng).Select(s => OreLumps.Is(s.Id) ? OreLumps.Chunks(s.Id) : s).Where(s => s.Id == item).Sum(s => s.Count));
        }
        foreach (var (kind, item, avg, least, most, block) in new[]
                 {
                     (EntityKind.Mudwalker, ItemIds.ClayBall, 2.5, 2, 3, BlockIds.Clay), (EntityKind.Mudwalker, ItemIds.LimoniteChunk, 0.1, 0, 1, Minerals.Block(OreVariant.Limonite, OreGrade.Medium)),
                     (EntityKind.Crawler, ItemIds.Flint, 1.5, 1, 2, BlockIds.FlintVein), (EntityKind.Crawler, ItemIds.Quartz, 0.2, 0, 1, Glazing.QuartzVein),
                     (EntityKind.Spitter, ItemIds.Thorn, 3, 2, 4, BlockIds.Air), // Dornen und Knochen gibt kein Block her
                     (EntityKind.Scurrier, ItemIds.Bone, 0.5, 0, 1, BlockIds.Air), (EntityKind.Scurrier, ItemIds.Saltpeter, 0.3, 0, 1, BlockIds.SaltpeterOre),
                     (EntityKind.Hulk, ItemIds.IronOreChunk, 2.5, 2, 3, BlockIds.IronOre), (EntityKind.Hulk, ItemIds.Coal, 0.9, 0, 1, BlockIds.CoalOre),
                 })
        {
            string what = $"{Creatures.Get(kind).Name}, {ItemRegistry.Get(item).Name}";
            var drop = Creatures.Get(kind).Drops.Single(d => d.Item == item);
            var rolls = Enumerable.Range(0, 20000).Select(_ => BlockDrops.Amount(rng, drop.Avg, drop.Var)).ToList();
            Assert.True(System.Math.Abs(rolls.Average() - avg) < 0.03 && rolls.Min() == least && rolls.Max() == most, $"{what}: im Mittel {rolls.Average():0.00}, {rolls.Min()} bis {rolls.Max()}");
            Assert.True(block == BlockIds.Air || drop.Avg < Mined(block, item) + 0.05, $"{what}: {drop.Avg} je Monster, {Mined(block, item):0.00} je Block");
            string source = ItemCatalog.Source(item);
            Assert.True(source.Contains("Beute von Monstern: ", StringComparison.Ordinal) && source.Contains($"{Creatures.Get(kind).Name} ({(least > 0 ? $"{least} bis {most}" : $"{avg * 100:0} %")})", StringComparison.Ordinal)
                        && (item == ItemIds.Bone || !source.Contains("Kadaver")), $"{what}: {source}");
        }
        Assert.Equal(9, Monsters.Sum(c => c.Drops.Length), "alle Beutestücke der Monster geprüft");
    }

    [Test]
    public static void MonstersDropTheirLootWhenAPlayerKillsThem() => Run(f =>
    {
        const double Away = 3; // weiter weg, als man Liegendes aufsammelt
        f.Hold(0, ToolForms.Of(Metal.Steel, ToolForm.GreatAxe)); // ein Schlag genügt für beide
        foreach (var (kind, item, least, most) in new[] { (EntityKind.Mudwalker, ItemIds.ClayBall, 2, 3), (EntityKind.Crawler, ItemIds.Flint, 1, 2) })
            for (int i = 0; i < 4; i++)
            {
                int before = f.Lying(item), id = f.Spawn(kind, Away);
                f.Server.MoveAnimalForTest(id, f.Spot(Away));
                f.A.Attack(id);
                f.Until(() => !f.A.Entities.ContainsKey(id) && f.Lying(item) > before, $"{Creatures.Get(kind).Name}: erlegt, {ItemRegistry.Get(item).Name} am Boden");
                f.Wait(1.1); // bis man wieder ausholen kann
                int fell = f.Lying(item) - before;
                Assert.True(fell >= least && fell <= most, $"{Creatures.Get(kind).Name}: {fell} {ItemRegistry.Get(item).Name}");
            }

        // auch der Pfeil eines Spielers tötet
        f.Hold(1, ItemIds.CompoundBow);
        ushort arrow = Hunting.BroadheadOf(Metal.Steel);
        f.Server.SetSlotForTest("Anna", 2, new ItemStack(arrow, 1));
        f.Until(() => f.A.Inventory[2].Id == arrow, "Pfeil im Gepäck");
        int flint = f.Lying(ItemIds.Flint), shot = f.Spawn(EntityKind.Crawler, 4);
        f.Loose(shot, 4, Hunting.Of(arrow)!);
        f.Until(() => !f.A.Entities.ContainsKey(shot) && f.Lying(ItemIds.Flint) > flint, "vom Pfeil erlegt, Feuerstein am Boden");
        Assert.True(!f.A.Entities.Values.Any(e => Remains.Is(e.Kind)), "kein Kadaver, keine Knochen");
    });

    /// <summary>Im Tageslicht zerfallen oder von selbst verschwunden: Davon hat niemand etwas.</summary>
    [Test]
    public static void MonstersThatVanishLeaveNothing() => Run(f =>
    {
        f.A.SendChat("/zeit 12");
        f.Until(() => System.Math.Abs(f.A.Calendar.HourOfDay - 12) < 0.2, "Mittag");
        int[] mud = [f.Spawn(EntityKind.Mudwalker, 3), f.Spawn(EntityKind.Mudwalker, 5), f.Spawn(EntityKind.Mudwalker, 7)];
        int crawler = f.Spawn(EntityKind.Crawler, 6);
        f.Server.SpawnAnimalsForTest(250); // je Sekunde zerfällt jeder zwanzigste
        f.Until(() => !mud.Any(f.A.Entities.ContainsKey), "die Schlickgänger sind im Tageslicht zerfallen");
        Assert.True(f.A.Entities.ContainsKey(crawler), "der Klüftling nicht");
        f.Server.KeepPredatorsAwayForTest = true;
        f.Server.SpawnAnimalsForTest(1);
        f.Until(() => !f.A.Entities.ContainsKey(crawler), "der Klüftling ist verschwunden");
        f.Wait(0.5);
        foreach (var drop in Monsters.SelectMany(c => c.Drops))
            Assert.Equal(0, f.Lying(drop.Item), $"{ItemRegistry.Get(drop.Item).Name} am Boden");
    }, new WorldSettings { CreatureStrength = 0, CreatureHostility = CreatureHostility.Passive, GraceDays = 100000 });

    [Test]
    public static void ServerAppliesArmorToArrowsAndSpears() => Run(f =>
    {
        // Nadel- und Jagdpfeil aus dem einfachen Bogen auf den Bären (Stich und Hieb), ein Speerwurf auf den Klüftling (Stich)
        int bear = f.Spawn(EntityKind.Bear, 4);
        f.Hold(0, ItemIds.SimpleBow);
        foreach (ushort arrow in new[] { ItemIds.IronArrow, Hunting.BroadheadOf(Metal.Iron) })
        {
            f.Server.SetSlotForTest("Anna", 1, new ItemStack(arrow, 1));
            Assert.Eventually(() => f.A.Inventory[1].Id == arrow, () => f.Wait(0.01), "Pfeil im Gepäck");
            var shot = Hunting.Of(arrow)!;
            float lost = f.Shoot(bear, 4, shot), expected = Through(arrow, EntityKind.Bear);
            Assert.True(Close(lost, expected), $"{ItemRegistry.Get(arrow).Name}: {expected:0.00} erwartet, {lost:0.00} verloren");
            f.Wait(0.8);
        }
        f.Server.RemoveCreatureForTest(bear);

        int crawler = f.Spawn(EntityKind.Crawler, 4);
        f.Hold(2, ItemIds.FlintSpear);
        var spear = Hunting.Of(ItemIds.FlintSpear)!;
        float thrown = f.Shoot(crawler, 4, spear), through = Through(ItemIds.FlintSpear, EntityKind.Crawler);
        Assert.True(Close(thrown, through), $"Speerwurf: {through:0.00} erwartet, {thrown:0.00} verloren");
        Assert.True(Close(through, Through(spear.Damage, spear.Penetration, EntityKind.Crawler, DamageType.Pierce)), "der Speer sticht");
    });

    // ---------------- Der Spieler als Ziel ----------------

    /// <summary>Ein Rüstungssatz aus Polster und einer Außenschicht auf Kopf, Körper und Beinen; leer für „nur Polster“ ohne Außenschicht.</summary>
    private static Dictionary<ArmorPiece, ItemStack[]> Outfit(ArmorForm? outer, ArmorStuff stuff)
    {
        var set = new Dictionary<ArmorPiece, ItemStack[]>();
        foreach (var zone in new[] { ArmorPiece.Helmet, ArmorPiece.Chest, ArmorPiece.Legs })
        {
            var parts = new List<ItemStack>();
            foreach (var spot in ArmorParts.SpotsOf(zone).Where(s => !ArmorParts.OnHelm(s)))
            {
                parts.Add(new ItemStack(ArmorParts.Id(spot, ArmorForm.Padding, ArmorStuff.Linen), 1));
                if (outer is { } form) parts.Add(new ItemStack(ArmorParts.Id(spot, form, stuff), 1));
            }
            set[zone] = [.. parts];
        }
        return set;
    }

    /// <summary>Wie viel einer solchen Rüstung von einem Angriff dieser Art abgehalten wird (wie der Server es rechnet).</summary>
    private static float Held(Dictionary<ArmorPiece, ItemStack[]> set, DamageType type) =>
        System.Math.Min(ArmorRules.MaxProtection, set.Sum(kv => ArmorParts.PieceProtection(kv.Value, kv.Key, type)));

    [Test]
    public static void ArmorHoldsTheTypesItIsBuiltFor() => Run(f =>
    {
        // Jeder Satz wird angezogen; ein Angriff von 0,8 Schaden je Art (klein genug, dass Anna die zwölf Treffer übersteht)
        const float Amount = 0.8f;
        var outfits = new (string Name, Dictionary<ArmorPiece, ItemStack[]> Set)[]
        {
            ("Kette", Outfit(ArmorForm.Chain, ArmorStuff.Iron)),
            ("Brigantine", Outfit(ArmorForm.Brigandine, ArmorStuff.Iron)),
            ("Polster", Outfit(null, ArmorStuff.Linen)),
            ("Leder", Outfit(ArmorForm.Leather, ArmorStuff.Leather)),
        };
        var from = f.Spot(3);
        float Taken(DamageType type)
        {
            float before = f.A.Stats!.Health;
            f.Server.AttackPlayerForTest("Anna", Amount, from, type);
            f.Until(() => f.A.Stats!.Health < before - 0.01f, "Angriff kommt an");
            return before - f.A.Stats!.Health;
        }
        var taken = new Dictionary<string, Dictionary<DamageType, float>>();
        foreach (var (name, set) in outfits)
        {
            foreach (var (zone, parts) in set) f.Server.SetArmorBuildForTest("Anna", zone, parts);
            taken[name] = new Dictionary<DamageType, float>();
            foreach (var type in DamageTypes.All)
            {
                float got = Taken(type), expected = Amount * (1 - Held(set, type));
                Assert.True(System.Math.Abs(got - expected) < 0.02f, $"{name} gegen {DamageTypes.Name(type)}: {expected:0.000} erwartet, {got:0.000} verloren");
                taken[name][type] = got;
            }
        }
        Assert.True(taken["Kette"][DamageType.Slash] < taken["Kette"][DamageType.Pierce], "Kette: Hieb schadet weniger als Stich");
        Assert.True(taken["Brigantine"][DamageType.Pierce] < taken["Brigantine"][DamageType.Slash], "Brigantine: Stich schadet weniger als Hieb");
        foreach (string name in new[] { "Polster", "Leder" })
        {
            var t = taken[name];
            Assert.True(t[DamageType.Blunt] < t[DamageType.Slash] && t[DamageType.Blunt] < t[DamageType.Pierce], $"{name}: Wucht schadet am wenigsten");
        }
    });

    [Test]
    public static void CreatureBitesCarryTheirTypeToThePlayersArmor() => Run(f =>
    {
        // Ein Wolf beißt (Stich), ein Bär haut (Hieb): die Kette hält Hiebe, aber nicht Stiche. Die Tiere beißen wirklich zu, der Weg
        // geht also durch das Verhalten der Tiere und nicht nur durch die Prüfhilfe.
        var chain = Outfit(ArmorForm.Chain, ArmorStuff.Iron);
        foreach (var (zone, parts) in chain) f.Server.SetArmorBuildForTest("Anna", zone, parts);
        Assert.True(Held(chain, DamageType.Slash) > Held(chain, DamageType.Pierce) + 0.05f, "die Kette hält Hiebe deutlich besser als Stiche");

        foreach (var kind in new[] { EntityKind.Wolf, EntityKind.Bear })
        {
            var def = Creatures.Get(kind);
            float before = f.A.Stats!.Health;
            int id = f.Server.SpawnWildForTest(kind, f.Spot(1.4));
            f.Until(() => f.A.Stats!.Health < before - 0.05f, $"{def.Name} beißt zu");
            f.Server.RemoveCreatureForTest(id); // nur ein Biss, bevor der zweite kommt
            float got = before - f.A.Stats!.Health, expected = def.Damage * (1 - Held(chain, def.Attack));
            float wrong = def.Damage * (1 - Held(chain, def.Attack == DamageType.Slash ? DamageType.Pierce : DamageType.Slash));
            Assert.True(System.Math.Abs(got - expected) < 0.05f, $"{def.Name} ({DamageTypes.Name(def.Attack)}): {expected:0.00} erwartet, {got:0.00} verloren");
            Assert.True(System.Math.Abs(got - wrong) > 0.1f, $"{def.Name}: nicht mit der falschen Art gerechnet");
            f.Wait(0.5);
        }
    }, new WorldSettings { CreatureStrength = 1, CreatureHostility = CreatureHostility.Aggressive });

    [Test]
    public static void NonCreatureDamageIgnoresArmor() => Run(f =>
    {
        // Wie bisher mindert Rüstung nur Angriffe von Tieren: ein Sturz oder ein Bienenstich kommt voll an
        foreach (var (zone, parts) in Outfit(ArmorForm.Plate, ArmorStuff.Steel)) f.Server.SetArmorBuildForTest("Anna", zone, parts);
        float before = f.A.Stats!.Health;
        f.Server.HurtPlayerForTest("Anna", 1.5f);
        f.Until(() => f.A.Stats!.Health < before - 0.05f, "Sturz kommt an");
        Assert.True(System.Math.Abs(before - f.A.Stats!.Health - 1.5f) < 0.02f, $"{before - f.A.Stats!.Health:0.000} statt 1,5");
    });
}
