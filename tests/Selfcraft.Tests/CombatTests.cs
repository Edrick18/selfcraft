using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Kampf: Rüstung der Tiere, Monster und Spieler (je Schadensart), Schadensstufen der Waffen und Geschosse, Treffer am Server, Anzeige.</summary>
public static class CombatTests
{
    private static bool Close(float a, float b) => System.Math.Abs(a - b) < 0.001f;

    /// <summary>Verletzte Tiere erholen sich langsam: Bis man nachsieht, ist ein Hauch schon wieder da.</summary>
    private static bool Took(float lost, float expected) => lost < expected + 0.001f && lost > expected - 0.02f;

    private static float Through(float damage, int level, EntityKind kind, DamageType type) => Combat.Through(damage, level, Creatures.Get(kind), type);

    /// <summary>Was die Waffe durchbringt; ihre Schadensart folgt aus Bauform und Art.</summary>
    private static float Through(ToolInfo tool, EntityKind kind) => Through(tool.Damage, tool.Blow.Level, kind, DamageTypes.Of(tool));

    /// <summary>Was das Geschoss durchbringt, bei Pfeil und Bolzen mit dem Schaden der Waffe; seine Schadensart folgt aus der Art (Breitspitze Hieb, sonst Stich).</summary>
    private static float Through(ushort ammo, EntityKind kind, ushort from = 0)
    {
        var shot = Hunting.Of(ammo)!;
        return Through(Hunting.Damage(shot, Hunting.LauncherOf(from)), shot.Level, kind, DamageTypes.Of(Hunting.ProjectileOf(ammo)!.Kind));
    }

    /// <summary>Von Hand gerechnet nach der Regel aus Vintage Story: je Stufe bis zur Schutzstufe 0,1 Abzug und 3 % weniger, darüber 0,2 und 15 %.</summary>
    [Test]
    public static void ArmorFormula()
    {
        Assert.True(Close(Combat.Through(10, 9, new Guard(0)), 10), "ohne Rüstung alles");
        Assert.True(Close(Combat.Through(10, 0, new Guard(0.4)), 6), "40 % Rüstung halten 40 % ab");
        var plate = new Guard(0.8, 1, 2);
        Assert.True(Close(Combat.Through(5, 0, plate), 0.8f), "(5 − 1) × 0,2");
        Assert.True(Close(Combat.Through(5, 2, plate), 1.0386f), "(5 − 0,8) × (1 − 0,8 × 0,97²)");
        Assert.True(Close(Combat.Through(5, 3, plate), 1.5848f), "(5 − 0,6) × (1 − 0,8 × 0,97² × 0,85)");
        Assert.True(Close(Combat.Through(5, 3, plate with { Beyond = 0.5 }), 1.3061f), "Platte gibt darüber nur halb so schnell nach: (5 − 0,7) × (1 − 0,8 × 0,97² × 0,925)");
        Assert.True(Combat.Through(0.9, 0, plate) == 0, "ein kleiner Biss kommt gar nicht durch");
        Assert.True(Combat.Through(5, 30, plate) is > 4.9f and <= 5, "gegen eine sehr hohe Stufe hilft sie fast nichts mehr, der Abzug wird aber nie zum Zuschlag");
        Assert.True(Close(Combat.Through(5, 0, plate with { Rest = 1.35 }), 1.08f) && Close((float)(plate with { Rest = 1.35 }).Holds, 0.73f), "schwach gegen diese Art: ein Drittel mehr vom Rest");
        for (int level = 1; level < 12; level++)
            Assert.True(Combat.Through(5, level, plate) > Combat.Through(5, level - 1, plate), "jede Stufe bringt mehr durch");
    }

    [Test]
    public static void CreaturesHaveTheirArmor()
    {
        var armor = new (EntityKind Kind, float Armor)[]
        {
            (EntityKind.Hare, 0), (EntityKind.Chicken, 0), (EntityKind.Deer, 0.05f), (EntityKind.Wolf, 0.1f), (EntityKind.Goat, 0.1f),
            (EntityKind.Sheep, 0.15f), (EntityKind.Cattle, 0.2f), (EntityKind.Mudwalker, 0.28f), (EntityKind.Pig, 0.3f), (EntityKind.Bear, 0.4f), (EntityKind.Crawler, 0.5f),
            (EntityKind.Spitter, 0.15f), (EntityKind.Scurrier, 0.05f), (EntityKind.Hulk, 0.57f),
            (EntityKind.Crayfish, 0.1f), (EntityKind.ShoreCrab, 0.1f), (EntityKind.Frog, 0), (EntityKind.Duck, 0), (EntityKind.Jellyfish, 0),
            (EntityKind.Dolphin, 0.1f), (EntityKind.Seal, 0.15f), (EntityKind.SeaTurtle, 0.4f), (EntityKind.Ray, 0), (EntityKind.Octopus, 0), (EntityKind.ReefShark, 0.15f), (EntityKind.Whale, 0.3f),
            (EntityKind.Gull, 0), (EntityKind.Heron, 0),
            (EntityKind.Fox, 0), (EntityKind.Raccoon, 0), (EntityKind.Hyena, 0.1f), (EntityKind.Gazelle, 0), (EntityKind.Wapiti, 0.05f),
            (EntityKind.Bogmaw, 0.3f), (EntityKind.Duneplow, 0.4f), (EntityKind.Rimestilt, 0.2f), (EntityKind.Stumpling, 0.35f), (EntityKind.Palegill, 0.1f), (EntityKind.Urnback, 0.7f),
            (EntityKind.Dog, 0), (EntityKind.Cat, 0), (EntityKind.Mouse, 0),
        };
        foreach (var (kind, value) in armor) Assert.Equal(value, Creatures.Get(kind).Armor, Creatures.Get(kind).Name);
        Assert.Equal(Creatures.All.Count, armor.Length, "jede Art ist geprüft");
    }

    [Test]
    public static void ProjectilesPierceByKindAndMetal()
    {
        var expected = new (ushort Item, float Damage, int Level)[]
        {
            (ItemIds.StoneArrow, -0.75f, 0), (ItemIds.FlintArrow, -0.5f, 1), (ItemIds.CopperArrow, 0, 2), (ItemIds.BronzeArrow, 1, 3),
            (ItemIds.IronArrow, 2, 6), (ItemIds.SteelArrow, 2.5f, 5), // Eisen: vierkantiger Dorn
            (Hunting.BroadheadOf(Metal.Copper), 1, 1), (Hunting.BroadheadOf(Metal.Steel), 3.5f, 4),
            (ItemIds.IronBolt, 2.25f, 6), (ItemIds.SteelBolt, 3, 7),
            (ItemIds.StoneSpear, 3, 1), (ItemIds.FlintSpear, 4, 1), (Hunting.SpearOf(Metal.Copper), 5, 3), (Hunting.SpearOf(Metal.Iron), 6.8f, 5),
            (Hunting.JavelinOf(Metal.Copper), 3.75f, 2), (Hunting.JavelinOf(Metal.Steel), 5.4f, 5),
        };
        foreach (var (item, damage, level) in expected)
            Assert.True(Hunting.Of(item) is { } s && Close(s.Damage, damage) && s.Level == level, $"{ItemRegistry.Get(item).Name}: {Hunting.Of(item)!.Damage}, Stufe {Hunting.Of(item)!.Level}");
        // Pfeil und Bolzen geben zum Schaden der Waffe nur einen Zuschlag
        Assert.True(Close(Hunting.Damage(Hunting.Of(ItemIds.FlintArrow)!, Hunting.LauncherOf(ItemIds.SimpleBow)), 2.5f), "einfacher Bogen 3, Feuersteinpfeil −0,5");
        Assert.True(Close(Hunting.Damage(Hunting.Of(ItemIds.SteelBolt)!, Hunting.LauncherOf(ItemIds.SteelCrossbow)), 11.5f), "Stahlarmbrust 8,5, Stahlbolzen +3");
    }

    /// <summary>Die Nahkampfwerte von dort, wo es die Waffe in Vintage Story gibt: Schaden je Metall, Schadensstufe, Reichweite, Schwung und Treffer.</summary>
    [Test]
    public static void MeleeNumbersComeFromVintageStory()
    {
        foreach (var (tool, damages, level, blow) in new[]
                 {
                     (MetalTool.Sword, new[] { 3.75f, 4.5f, 5, 5.25f }, 0, (2.5, 0.77, 0.27)),
                     (MetalTool.Axe, new[] { 2, 2.75f, 3, 4 }, 0, (2, 0.69, 0.45)),
                     (MetalTool.Hammer, new[] { 1.25f, 1.75f, 2.25f, 2.5f }, 1, (1.5, 0.75, 0.44)),
                     (MetalTool.Pickaxe, new[] { 1.25f, 1.75f, 2.25f, 2.5f }, 1, (1.5, 0.5, 0.27)),
                 })
            foreach (var (metal, i) in ArmorParts.Metals_.Select((m, i) => (m, i)))
            {
                var t = ItemRegistry.Tool(Metals.Tool(metal, tool))!;
                Assert.True(Close(t.Damage, damages[i]) && t.Blow == new Blow(2 + i + level, blow.Item1, blow.Item2, blow.Item3), $"{Metals.Name(metal)}, {tool}: {t.Damage}, {t.Blow}");
            }
        Assert.True(ItemRegistry.FistDamage == 0.5f && Blow.Fist == new Blow(0, 1.5, 0.56, 0.25), "die leere Hand");
    }

    [Test]
    public static void BodkinBeatsABroadheadAgainstABear()
    {
        // Der Dorn sticht, der Jagdpfeil haut. Ohne Panzer trifft der Jagdpfeil härter; am Bären verliert er mehr, dort ist der Dorn besser
        ushort bodkin = ItemIds.IronArrow, broad = Hunting.BroadheadOf(Metal.Iron), bow = ItemIds.SimpleBow;
        Assert.True(Close(Through(broad, EntityKind.Hare, bow) - Through(bodkin, EntityKind.Hare, bow), 1), "am Hasen 1 mehr");
        float free = Through(bodkin, EntityKind.Hare, bow), wide = Through(broad, EntityKind.Hare, bow);
        Assert.True(Through(bodkin, EntityKind.Bear, bow) / free > 0.8f, "der Dorn verliert am Bären unter 20 %");
        Assert.True(Through(broad, EntityKind.Bear, bow) / wide < 0.7f, "der Jagdpfeil fast ein Drittel");
        Assert.True(Through(bodkin, EntityKind.Bear, bow) > Through(broad, EntityKind.Bear, bow), "am Bären ist der Dorn vorn");
    }

    [Test]
    public static void BluntWeaponsBreakACrawler()
    {
        ToolInfo sword = ItemRegistry.Tool(Metals.Tool(Metal.Iron, MetalTool.Sword))!, hammer = ItemRegistry.Tool(Metals.Tool(Metal.Iron, MetalTool.Hammer))!;
        ToolInfo sledge = ItemRegistry.Tool(ToolForms.Of(Metal.Iron, ToolForm.Sledge))!, mace = ItemRegistry.Tool(ToolForms.Of(Metal.Iron, ToolForm.Mace))!;
        double PerSecond(ToolInfo t, EntityKind kind) => Through(t, kind) / t.Blow.Seconds;
        foreach (var heavy in new[] { sledge, mace })
        {
            Assert.True(sword.Damage > heavy.Damage, "auf dem Papier trifft das Schwert härter");
            Assert.True(Through(heavy, EntityKind.Crawler) > Through(sword, EntityKind.Crawler), $"{heavy.Form}: durch den Steinpanzer kommt je Schlag mehr");
            Assert.True(Through(sword, EntityKind.Hare) > Through(heavy, EntityKind.Hare), "ohne Rüstung bleibt das Schwert vorn");
        }
        Assert.True(PerSecond(mace, EntityKind.Crawler) > PerSecond(sword, EntityKind.Crawler) && PerSecond(mace, EntityKind.Hulk) > 1.5 * PerSecond(sword, EntityKind.Hulk),
            "der Streitkolben ist gegen Stein auch auf die Dauer die bessere Waffe");
        Assert.True(Through(hammer, EntityKind.Crawler) / hammer.Damage > Through(sword, EntityKind.Crawler) / sword.Damage + 0.2f,
            "auch der Schmiedehammer verliert weniger als das Schwert, ist aber Werkzeug und keine Waffe");
    }

    /// <summary>So viele Schläge braucht es, nachgerechnet; „ein Hammer bricht ihn auf“ gilt auch für den Schmiedehammer.</summary>
    private static readonly (EntityKind Kind, ushort Weapon, int Blows)[] Needed =
    [
        (EntityKind.Hulk, ToolForms.Of(Metal.Iron, ToolForm.Sledge), 6), (EntityKind.Hulk, Metals.Tool(Metal.Iron, MetalTool.Hammer), 10),
        (EntityKind.Hulk, ToolForms.Of(Metal.Iron, ToolForm.Mace), 5), (EntityKind.Hulk, Metals.Tool(Metal.Iron, MetalTool.Sword), 10),
        (EntityKind.Mudwalker, Metals.Tool(Metal.Copper, MetalTool.Sword), 4), (EntityKind.Mudwalker, ItemIds.FlintSpear, 5),
        (EntityKind.Mudwalker, Metals.Tool(Metal.Iron, MetalTool.Sword), 3), (EntityKind.Crawler, Metals.Tool(Metal.Iron, MetalTool.Hammer), 3),
    ];

    [Test]
    public static void SoManyBlowsBringAMonsterDown()
    {
        foreach (var (kind, weapon, blows) in Needed)
        {
            float through = Through(ItemRegistry.Tool(weapon)!, kind);
            Assert.Equal(blows, (int)System.Math.Ceiling(Creatures.Get(kind).Health / through), $"{Creatures.Get(kind).Name}, {ItemRegistry.Get(weapon).Name} (je Schlag {through:0.00})");
        }
    }

    /// <summary>Dasselbe am echten Server: der Erzrücken unter dem Vorschlaghammer und der Schlickgänger unter dem Kupferschwert.</summary>
    [Test]
    public static void TheServerNeedsTheSameNumberOfBlows() => MonsterLightTests.Run(h =>
    {
        foreach (var (kind, weapon, blows) in new[] { Needed[0], Needed[4] })
        {
            h.Clear();
            h.Hold(weapon);
            int id = h.Spawn(kind, 2, 0), hits = 0;
            float left = Creatures.Get(kind).Health;
            long next = 0;
            int pause = (int)System.Math.Ceiling((ItemRegistry.Tool(weapon)!.Blow.Seconds + 0.2) * GameServer.TicksPerSecond);
            h.Until(() =>
            {
                float now = h.Server.AnimalForTest(id)?.Health ?? 0;
                if (now < left) (left, hits) = (now, hits + 1);
                if (left <= 0) return true;
                if (h.Server.TickForTest < next) return false;
                h.Server.SetHealthForTest("Anna", 100);
                h.Server.MoveAnimalForTest(id, h.At(2, 0)); // der Rückstoß trägt es sonst aus der Reichweite
                h.A.Attack(id);
                next = h.Server.TickForTest + pause;
                return false;
            }, $"{Creatures.Get(kind).Name} fällt", 60000);
            Assert.Equal(blows, hits, $"{Creatures.Get(kind).Name}, {ItemRegistry.Get(weapon).Name}");
        }
    });

    [Test]
    public static void ArmorAndPenetrationAreShown()
    {
        ushort sword = Metals.Tool(Metal.Iron, MetalTool.Sword);
        ushort pike = ToolForms.Of(Metal.Iron, ToolForm.Pike);
        foreach (var (item, text) in new[]
                 {
                     (sword, "Schaden 5, Schadensstufe 4, Hieb"), (pike, "Schadensstufe 6, Stich"), (ItemIds.IronArrow, "Schaden +2, Schadensstufe 6, Stich"),
                     (Metals.Tool(Metal.Iron, MetalTool.Hammer), "Schadensstufe 5, Wucht"),
                     (Hunting.BroadheadOf(Metal.Iron), ", Hieb"), // Breitspitzen hauen
                     (ItemIds.FlintSpear, "; geworfen: Schaden 4, Schadensstufe 1, Stich"),
                 })
            Assert.True(ItemRegistry.Describe(new ItemStack(item, 1)).Contains(text), ItemRegistry.Describe(new ItemStack(item, 1)));
        Assert.True(ItemCatalog.OtherUses(sword).Contains("Im Nahkampf: Schaden") && ItemCatalog.OtherUses(sword).Contains("Schadensstufe 4, Hieb"),
            "Nachschlagewerk: Schwert");
        Assert.True(ItemCatalog.OtherUses(ItemIds.IronArrow).Contains("Verschossen (zum Schaden von Bogen oder Armbrust): Schaden +2, Schadensstufe 6, Stich"), "Nachschlagewerk: Pfeil");
        Assert.True(ItemCatalog.OtherUses(ItemIds.FlintSpear).Contains("Im Nahkampf: Schaden") && ItemCatalog.OtherUses(ItemIds.FlintSpear).Contains("Geworfen: Schaden 4, Schadensstufe 1, Stich"),
            "Nachschlagewerk: Speer im Nahkampf und geworfen");
        Assert.True(ItemCatalog.OtherUses(Hunting.BroadheadOf(Metal.Iron)).Contains(", Hieb"), "Nachschlagewerk: Breitspitze haut");
        Assert.True(!ItemCatalog.OtherUses(ItemIds.Stick).Contains("Schadensstufe"), "ein Stock ist keine Waffe");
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

        /// <summary>Wieder volles Leben, und die Unverwundbarkeit nach dem letzten Treffer ist vorbei.</summary>
        public void Recover()
        {
            client.SendChat("/heilen");
            Assert.Eventually(() => client.Stats is { } s && s.Health >= s.MaxHealth - 0.01f, pump, "geheilt");
            Wait(Combat.GraceSeconds + 0.1);
        }

        /// <summary>Ein Angriff auf Anna wie von einem Tier zwei Blöcke vor ihr; gibt zurück, was er gekostet hat (0: nichts).</summary>
        public float Struck(float amount, DamageType type = DamageType.Slash, int level = 0)
        {
            float before = client.Stats!.Health;
            server.AttackPlayerForTest("Anna", amount, Spot(3), type, level);
            Wait(0.3);
            return before - client.Stats!.Health;
        }

        public void Block(int dx, int dy, int dz, ushort id)
        {
            var at = feet.Offset(dx, dy, dz);
            server.SetBlocks((at, id));
            Assert.Eventually(() => client.World.GetBlock(at) == id, pump, "Block steht");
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
            server.NoShotBreakForTest = server.NoSpreadForTest = true;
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
        // Streitkolben gegen Stein und Schlamm (der Kolben zerbricht den Stein, das Schwert schneidet den Schlamm)
        ushort sword = Metals.Tool(Metal.Iron, MetalTool.Sword), mace = ToolForms.Of(Metal.Iron, ToolForm.Mace);
        var hits = new (EntityKind Kind, ushort Weapon)[]
        {
            (EntityKind.Pig, 0), (EntityKind.Bear, sword),
            (EntityKind.Crawler, ToolForms.Of(Metal.Iron, ToolForm.Sledge)), (EntityKind.Crawler, mace), (EntityKind.Crawler, sword),
            (EntityKind.Mudwalker, sword), (EntityKind.Mudwalker, mace),
        };
        var lostBy = new Dictionary<(EntityKind, ushort), float>();
        int slot = 0;
        foreach (var (kind, weapon) in hits)
        {
            f.Hold(slot++, weapon);
            var tool = ItemRegistry.Tool(weapon);
            // die Schadensart der Waffe in der Hand bestimmt, welche Rüstung des Tiers zählt
            float expected = Through(tool?.Damage ?? ItemRegistry.FistDamage, tool?.Blow.Level ?? 0, kind, DamageTypes.Of(tool));
            int id = f.Spawn(kind, 1.5);
            float before = f.Health(id);
            f.Server.MoveAnimalForTest(id, f.Spot(1.5));
            f.A.Attack(id);
            float lost = f.Lost(id, before);
            Assert.True(Took(lost, expected), $"{Creatures.Get(kind).Name}: {expected:0.00} erwartet, {lost:0.00} verloren");
            lostBy[(kind, weapon)] = lost;
            f.Server.RemoveCreatureForTest(id);
            f.Wait((tool?.Blow ?? Blow.Fist).Seconds + 0.1); // bis man wieder ausholen kann
        }
        Assert.True(lostBy[(EntityKind.Crawler, mace)] > lostBy[(EntityKind.Crawler, sword)], "der Streitkolben macht dem Klüftling mehr zu schaffen als das Schwert");
        Assert.True(lostBy[(EntityKind.Mudwalker, sword)] > lostBy[(EntityKind.Mudwalker, mace)], "das Schwert macht dem Schlickgänger mehr zu schaffen als der Streitkolben");
    });

    /// <summary>Ein Angriff, den der Server ablehnen muss, und derselbe, sobald er gilt.</summary>
    [Test]
    public static void ServerChecksReachAndSight() => Run(f =>
    {
        ushort sword = Metals.Tool(Metal.Iron, MetalTool.Sword);
        f.Hold(0, sword);
        double reach = ItemRegistry.Tool(sword)!.Blow.Reach, half = Creatures.Get(EntityKind.Wolf).HalfWidth;
        int id = f.Spawn(EntityKind.Wolf, 5);
        bool Hits(double distance, Action? prepare = null)
        {
            prepare?.Invoke();
            f.Wait(0.8);
            float before = f.Health(id);
            f.Server.MoveAnimalForTest(id, f.Spot(distance));
            f.A.Attack(id);
            f.Wait(0.4);
            return f.Health(id) < before;
        }
        Assert.True(!Hits(reach + half + 0.7), "zu weit weg");
        Assert.True(Hits(reach + half), "gerade noch in Reichweite, gemessen bis zum Rand des Körpers");

        void Column(ushort id) { for (int dy = 0; dy < 3; dy++) for (int dz = -1; dz <= 1; dz++) f.Block(1, dy, dz, id); }
        Assert.True(!Hits(2, () => Column(BlockIds.Stone)), "durch eine Mauer schlägt niemand");
        Assert.True(Hits(2, () => Column(BlockIds.TallGrass)), "Hohes Gras hält den Hieb nicht auf");
    });

    [Test]
    public static void FistReachesAHareOneStepDown() => Run(f =>
    {
        // eine Stufe tiefer, dicht vor den Füßen, mit gedrücktem Umschalt
        for (int dx = 1; dx <= 2; dx++) for (int dz = -1; dz <= 1; dz++) { f.Block(dx, -2, dz, BlockIds.Stone); f.Block(dx, -1, dz, BlockIds.Air); }
        int hare = f.Spawn(EntityKind.Hare, 1);
        f.A.SendMove(f.A.StartPosition, -(float)System.Math.PI / 2, -1, true);
        f.Wait(0.3);
        float before = f.Health(hare);
        f.Server.MoveAnimalForTest(hare, f.Spot(0.9) + new Vec3d(0, -1, 0));
        f.A.Attack(hare);
        Assert.True(Close(f.Lost(hare, before), ItemRegistry.FistDamage), "die bloße Hand trifft ihn");
    });

    [Test]
    public static void ArrowsFlyThroughTallGrass() => Run(f =>
    {
        for (int dy = 0; dy < 2; dy++) for (int dz = -1; dz <= 1; dz++) { f.Block(2, dy, dz, BlockIds.TallGrass); f.Block(3, dy, dz, BlockIds.Fern); }
        int pig = f.Spawn(EntityKind.Pig, 5);
        f.Hold(0, ItemIds.SimpleBow);
        f.Server.SetSlotForTest("Anna", 1, new ItemStack(ItemIds.FlintArrow, 1));
        f.Until(() => f.A.Inventory[1].Id == ItemIds.FlintArrow, "Pfeil im Gepäck");
        float lost = f.Shoot(pig, 5, Hunting.Of(ItemIds.FlintArrow)!);
        Assert.True(Close(lost, Through(ItemIds.FlintArrow, EntityKind.Pig, ItemIds.SimpleBow)), $"{lost:0.00} Leben hinter zwei Reihen Gras und Farn");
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
        foreach (var (kind, item, avg, least, most, block) in ((EntityKind, ushort, double, int, int, ushort)[])
                 [
                     (EntityKind.Mudwalker, ItemIds.ClayBall, 2.5, 2, 3, BlockIds.Clay), (EntityKind.Mudwalker, ItemIds.LimoniteChunk, 0.1, 0, 1, Minerals.Block(OreVariant.Limonite, OreGrade.Medium)),
                     (EntityKind.Crawler, ItemIds.Flint, 1.5, 1, 2, BlockIds.FlintVein), (EntityKind.Crawler, ItemIds.Quartz, 0.2, 0, 1, Glazing.QuartzVein),
                     (EntityKind.Spitter, ItemIds.Thorn, 3, 2, 4, BlockIds.Air), // Dornen und Knochen gibt kein Block her
                     (EntityKind.Scurrier, ItemIds.Bone, 0.5, 0, 1, BlockIds.Air), (EntityKind.Scurrier, ItemIds.Saltpeter, 0.3, 0, 1, BlockIds.SaltpeterOre),
                     (EntityKind.Hulk, ItemIds.IronOreChunk, 2.5, 2, 3, BlockIds.IronOre), (EntityKind.Hulk, ItemIds.Coal, 0.9, 0, 1, BlockIds.CoalOre),
                     (EntityKind.Scurrier, Core.Content.Thrown.ThrownItems.BoneArrow, 0.3, 0, 1, BlockIds.Air), // Knochenpfeile wachsen auch in keinem Block
                     (EntityKind.Stumpling, ItemIds.Stick, 2, 1, 3, BlockIds.Air), (EntityKind.Urnback, ItemIds.ClayBall, 1.5, 1, 2, BlockIds.Clay),
                     .. Monsters.Where(c => MonsterLoot.StuffOf(c.Kind) != ItemIds.Thorn).Select(c => // der eigene Stoff jeder Art: höchstens zwei, den gibt kein Block her
                         c.Drops.Single(d => d.Item == MonsterLoot.StuffOf(c.Kind)) is { Avg: > 1 } ? (c.Kind, MonsterLoot.StuffOf(c.Kind), 1.5, 1, 2, BlockIds.Air)
                             : (c.Kind, MonsterLoot.StuffOf(c.Kind), c.Drops.Single(d => d.Item == MonsterLoot.StuffOf(c.Kind)).Avg, c.Kind == EntityKind.Hulk ? 1 : 0, 1, BlockIds.Air)),
                     .. Monsters.Select(c => (c.Kind, MonsterLoot.TrophyOf(c.Kind), MonsterLoot.TrophyChance, 0, 1, BlockIds.Air)),
                 ])
        {
            string what = $"{Creatures.Get(kind).Name}, {ItemRegistry.Get(item).Name}";
            var drop = Creatures.Get(kind).Drops.Single(d => d.Item == item);
            var rolls = Enumerable.Range(0, 20000).Select(_ => BlockDrops.Amount(rng, drop.Avg, drop.Var)).ToList();
            Assert.True(System.Math.Abs(rolls.Average() - avg) < 0.03 && rolls.Min() == least && rolls.Max() == most, $"{what}: im Mittel {rolls.Average():0.00}, {rolls.Min()} bis {rolls.Max()}");
            Assert.True(block == BlockIds.Air || drop.Avg < Mined(block, item) + 0.05, $"{what}: {drop.Avg} je Monster, {Mined(block, item):0.00} je Block");
            string source = ItemCatalog.Source(item);
            Assert.True(source.Contains("Beute von Monstern: ", StringComparison.Ordinal) && source.Contains($"{Creatures.Get(kind).Name} ({(most > 1 ? $"{least} bis {most}" : $"{avg * 100:0} %")})", StringComparison.Ordinal)
                        && (item == ItemIds.Bone || !source.Contains("Kadaver")), $"{what}: {source}");
        }
        Assert.Equal(33, Monsters.Sum(c => c.Drops.Length), "alle Beutestücke der Monster geprüft");
    }

    [Test]
    public static void MonstersDropTheirLootWhenAPlayerKillsThem() => Run(f =>
    {
        const double Away = 3; // weiter weg, als man Liegendes aufsammelt
        ushort axe = ToolForms.Of(Metal.Steel, ToolForm.GreatAxe);
        f.Hold(0, axe);
        foreach (var (kind, item, least, most) in new[] { (EntityKind.Mudwalker, ItemIds.ClayBall, 2, 3), (EntityKind.Crawler, ItemIds.Flint, 1, 2) })
            for (int i = 0; i < 3; i++)
            {
                int before = f.Lying(item), id = f.Spawn(kind, Away);
                for (int hit = 0; hit < 3 && f.Server.AnimalForTest(id) is { Health: > 0 }; hit++)
                {
                    f.Server.MoveAnimalForTest(id, f.Spot(Away));
                    f.A.Attack(id);
                    f.Wait(ItemRegistry.Tool(axe)!.Blow.Seconds + 0.1); // bis man wieder ausholen kann
                }
                f.Until(() => !f.A.Entities.ContainsKey(id) && f.Lying(item) > before, $"{Creatures.Get(kind).Name}: erlegt, {ItemRegistry.Get(item).Name} am Boden");
                int fell = f.Lying(item) - before;
                Assert.True(fell >= least && fell <= most, $"{Creatures.Get(kind).Name}: {fell} {ItemRegistry.Get(item).Name}");
            }

        // auch der Pfeil eines Spielers tötet
        f.Hold(1, ItemIds.CompoundBow);
        ushort arrow = Hunting.BroadheadOf(Metal.Steel);
        f.Server.SetSlotForTest("Anna", 2, new ItemStack(arrow, 2));
        f.Until(() => f.A.Inventory[2].Id == arrow, "Pfeile im Gepäck");
        int flint = f.Lying(ItemIds.Flint), shot = f.Spawn(EntityKind.Crawler, 4);
        f.Loose(shot, 4, Hunting.Of(arrow)!); // der erste trifft und tötet: Von 10 kommen durch den Steinpanzer 5,2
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
            float lost = f.Shoot(bear, 4, shot), expected = Through(arrow, EntityKind.Bear, ItemIds.SimpleBow);
            Assert.True(Took(lost, expected), $"{ItemRegistry.Get(arrow).Name}: {expected:0.00} erwartet, {lost:0.00} verloren");
            f.Wait(0.8);
        }
        f.Server.RemoveCreatureForTest(bear);

        int crawler = f.Spawn(EntityKind.Crawler, 4);
        f.Hold(2, ItemIds.FlintSpear);
        var spear = Hunting.Of(ItemIds.FlintSpear)!;
        float thrown = f.Shoot(crawler, 4, spear), through = Through(ItemIds.FlintSpear, EntityKind.Crawler);
        Assert.True(Took(thrown, through), $"Speerwurf: {through:0.00} erwartet, {thrown:0.00} verloren");
        Assert.True(Close(through, Through(spear.Damage, spear.Level, EntityKind.Crawler, DamageType.Pierce)), "der Speer sticht");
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

    /// <summary>Statt zu würfeln trifft jeder Angriff den Körper, und zwar vorn auf die Brust.</summary>
    private const double ToTheChest = 0.3;

    /// <summary>Was von diesem Angriff durchkommt, wenn er die Brust trifft (wie der Server es rechnet).</summary>
    private static float Taken(Dictionary<ArmorPiece, ItemStack[]> set, float amount, DamageType type, int level = 0) =>
        Combat.Through(amount, level, ArmorParts.GuardAt(set[ArmorPiece.Chest], ArmorSpot.Chest, type));

    [Test]
    public static void ArmorHoldsTheTypesItIsBuiltFor() => Run(f =>
    {
        const float Amount = 8;
        f.Server.LuckForTest = ToTheChest;
        var outfits = new (string Name, Dictionary<ArmorPiece, ItemStack[]> Set)[]
        {
            ("Kette", Outfit(ArmorForm.Chain, ArmorStuff.Iron)),
            ("Brigantine", Outfit(ArmorForm.Brigandine, ArmorStuff.Iron)),
            ("Polster", Outfit(null, ArmorStuff.Linen)),
            ("Leder", Outfit(ArmorForm.Leather, ArmorStuff.Leather)),
        };
        var taken = new Dictionary<string, Dictionary<DamageType, float>>();
        foreach (var (name, set) in outfits)
        {
            foreach (var (zone, parts) in set) f.Server.SetArmorBuildForTest("Anna", zone, parts);
            taken[name] = new Dictionary<DamageType, float>();
            foreach (var type in DamageTypes.All)
            {
                f.Recover();
                float got = f.Struck(Amount, type), expected = Taken(set, Amount, type);
                Assert.True(System.Math.Abs(got - expected) < 0.05f, $"{name} gegen {DamageTypes.Name(type)}: {expected:0.000} erwartet, {got:0.000} verloren");
                taken[name][type] = got;
            }
        }
        // von Hand: Eisenkette hält 84 % ab, Abzug 1,3, gegen Hieb kommen vom Rest 60 % durch
        Assert.True(System.Math.Abs(taken["Kette"][DamageType.Slash] - (8 - 1.3f) * 0.16f * 0.6f) < 0.05f, $"Kette gegen Hieb: {taken["Kette"][DamageType.Slash]:0.00}");
        Assert.True(taken["Kette"][DamageType.Slash] < taken["Kette"][DamageType.Pierce], "Kette: Hieb schadet weniger als Stich");
        Assert.True(taken["Brigantine"][DamageType.Pierce] < taken["Brigantine"][DamageType.Slash], "Brigantine: Stich schadet weniger als Hieb");
        foreach (string name in new[] { "Polster", "Leder" })
        {
            var t = taken[name];
            Assert.True(t[DamageType.Blunt] < t[DamageType.Slash] && t[DamageType.Blunt] < t[DamageType.Pierce], $"{name}: Wucht schadet am wenigsten");
        }
    });

    /// <summary>Rüstung schützt nur, wo sie sitzt: Mit dem Helm allein geht jeder Schlag auf den Körper ganz durch.</summary>
    [Test]
    public static void AnEmptySpotIsNotProtected() => Run(f =>
    {
        f.Server.SetArmorBuildForTest("Anna", ArmorPiece.Helmet, Outfit(ArmorForm.Chain, ArmorStuff.Iron)[ArmorPiece.Helmet]);
        foreach (var (luck, amount) in new[] { (ToTheChest, 5f), (0.1, 5f), (0.9, 5f) }) // Brust, Kopf, Beine
        {
            f.Server.LuckForTest = luck;
            f.Recover();
            float got = f.Struck(amount);
            if (ArmorParts.HitZone(luck) == ArmorPiece.Helmet) Assert.True(got is > 0.1f and < 1, $"am Kopf hält der Helm: {got:0.00}");
            else Assert.True(System.Math.Abs(got - amount) < 0.05f, $"{ArmorParts.HitZone(luck)}: {got:0.00} statt {amount}");
        }
    });

    [Test]
    public static void AfterAHitOneIsBrieflyInvulnerable() => Run(f =>
    {
        f.Recover();
        float before = f.A.Stats!.Health;
        for (int i = 0; i < 3; i++) f.Server.AttackPlayerForTest("Anna", 2, f.Spot(3)); // ein Rudel beißt zugleich
        f.Server.HurtPlayerForTest("Anna", 1); // der Fall geht hindurch
        f.Wait(0.3);
        float lost = before - f.A.Stats!.Health;
        Assert.True(System.Math.Abs(lost - 3) < 0.05f, $"ein Biss und der Sturz: {lost:0.00} statt 3");
        f.Wait(0.4);
        Assert.True(System.Math.Abs(f.Struck(2) - 2) < 0.05f, "eine halbe Sekunde später zählt der nächste");

        // was nicht schadet, macht auch nicht unverwundbar
        f.Recover();
        before = f.A.Stats!.Health;
        f.Server.AttackPlayerForTest("Anna", Combat.GraceFrom / 2, f.Spot(3));
        f.Server.AttackPlayerForTest("Anna", 2, f.Spot(3));
        f.Wait(0.3);
        Assert.True(before - f.A.Stats!.Health > 1.95f, "nach einem Kratzer trifft der nächste voll");
    });

    [Test]
    public static void CreatureBitesCarryTheirTypeToThePlayersArmor() => Run(f =>
    {
        // Ein Wolf beißt (Stich), ein Bär haut (Hieb): die Kette hält Hiebe, aber nicht Stiche. Die Tiere beißen wirklich zu, der Weg
        // geht also durch das Verhalten der Tiere und nicht nur durch die Prüfhilfe.
        f.Server.LuckForTest = ToTheChest;
        var chain = Outfit(ArmorForm.Chain, ArmorStuff.Iron);
        foreach (var (zone, parts) in chain) f.Server.SetArmorBuildForTest("Anna", zone, parts);

        foreach (var kind in new[] { EntityKind.Wolf, EntityKind.Bear })
        {
            f.Recover();
            var def = Creatures.Get(kind);
            float before = f.A.Stats!.Health;
            int id = f.Server.SpawnWildForTest(kind, f.Spot(1.4));
            f.Server.SetFedForTest(id, 0.1); // ein satter Bär droht und täuscht meist nur an
            f.Until(() => f.A.Stats!.Health < before - 0.05f, $"{def.Name} beißt zu");
            f.Server.RemoveCreatureForTest(id); // nur ein Biss, bevor der zweite kommt
            float got = before - f.A.Stats!.Health, expected = Taken(chain, def.Damage, def.Attack, def.Level);
            float wrong = Taken(chain, def.Damage, def.Attack == DamageType.Slash ? DamageType.Pierce : DamageType.Slash, def.Level);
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
