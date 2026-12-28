using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

public static class ShieldTests
{
    private static IEnumerable<(Metal? Metal, ShieldSize Size, ushort Id)> All() =>
        from metal in Shields.Stuffs
        from size in Shields.Sizes
        select (metal, size, Shields.Of(metal, size));

    [Test]
    public static void EighteenShields()
    {
        var shields = All().ToList();
        Assert.Equal(18, shields.Count, "drei Größen aus sechs Werkstoffen");
        Assert.Equal(18, shields.Select(s => s.Id).Distinct().Count(), "eigene Kennungen");
        foreach (var (metal, size, id) in shields)
        {
            var def = ItemRegistry.Get(id);
            var info = ItemRegistry.Shield(id)!;
            Assert.True(info.Metal == metal && info.Size == size && def.MaxStack == 1 && def.Durability == info.Durability, def.Name);
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), $"{def.Name} im Nachschlagewerk");
            string uses = ItemCatalog.OtherUses(id);
            Assert.True(uses.Contains($"Fängt von vorn {info.Flat:0.#} Schaden je Schlag ab (Umschalt halten), von einem Geschoss {info.FlatShot:0.#}") && uses.Contains($"hält {info.Durability}"), uses);
            Assert.True(ItemRegistry.Describe(new ItemStack(id, 1, 3)).Contains($"{info.Durability - 3}/{info.Durability}"), "Zustand mit Haltbarkeit");
            Assert.True(Models.Shield(id) is { Count: > 10 } && !Models.Item(id).IsEmpty, $"{def.Name} hat einen Körper");
        }

        // größer deckt mehr ab, hält länger, bremst stärker und ist größer zu sehen
        foreach (var metal in Shields.Stuffs)
        {
            var sizes = Shields.Sizes.Select(s => ItemRegistry.Shield(Shields.Of(metal, s))!).ToList();
            Assert.True(sizes[0].Flat < sizes[1].Flat && sizes[1].Flat < sizes[2].Flat && sizes[0].FlatShot < sizes[2].FlatShot, "fängt je Größe mehr ab");
            Assert.True(sizes[0].Durability < sizes[1].Durability && sizes[1].Durability < sizes[2].Durability, "Haltbarkeit je Größe");
            Assert.True(sizes[0].Walk > sizes[1].Walk && sizes[1].Walk > sizes[2].Walk, "Tempo je Größe");
            var high = Shields.Sizes.Select(s => Models.Shield(Shields.Of(metal, s))!)
                .Select(b => b.Where(x => x.RotZ == 0).Max(x => x.Y1) - b.Where(x => x.RotZ == 0).Min(x => x.Y0)).ToList();
            Assert.True(high[0] < high[1] && high[1] < high[2], $"Höhe {string.Join(" ", high)}");
        }

        // jedes Inventarbild ist gemalt und sieht anders aus
        var icons = shields.Select(s =>
        {
            int tile = ItemRegistry.Get(s.Id).Tile;
            var pixels = new System.Text.StringBuilder();
            int solid = 0;
            for (int y = 0; y < TextureAtlas.TileSize; y++)
            for (int x = 0; x < TextureAtlas.TileSize; x++)
            {
                var p = TextureAtlas.PixelHi(tile, x, y);
                Assert.True(p != (255, 0, 255, 255), "Magenta im Bild");
                if (p.A >= 128) solid++;
                pixels.Append(p);
            }
            Assert.True(solid > 150, $"Bild zu leer ({solid})");
            return pixels.ToString();
        }).ToList();
        Assert.Equal(18, icons.Distinct().Count(), "achtzehn verschiedene Bilder");
    }

    [Test]
    public static void RecipesInTheGrid()
    {
        Recipes.CheckDistinct();
        foreach (var (metal, size, id) in All())
        {
            // Der Holzbuckler hat als einziger zwei Wege: aus Stöcken und Rohrkolben oder aus Stöcken und Bambus geflochten (Paket Forage)
            var recipes = ItemCatalog.RecipesFor(id).ToList();
            Assert.Equal(metal is null && size == ShieldSize.Buckler ? 2 : 1, recipes.Count, $"Rezepte für {ItemRegistry.Get(id).Name}");
            var recipe = recipes[0];
            if (metal is null && size == ShieldSize.Buckler)
            {
                // schon in der Steinzeit, wie der Behelfsschild in Vintage Story: ohne Werkzeug und Bretter
                Assert.True(recipe.Tool == ToolKind.None && recipe.Inputs.Count(i => i == ItemIds.Stick) == 6 && recipe.Inputs.Count(i => i == ItemIds.ReedStalk) == 3, $"Holzbuckler: {recipe.InputText}");
                continue;
            }
            var grid = Enumerable.Range(0, Recipes.GridSize)
                .Select(i => i < recipe.Inputs.Length ? new ItemStack(recipe.Inputs[i], 1) : ItemStack.Empty).ToArray();
            Assert.Equal(id, Recipes.Match(grid)?.Output.Id ?? 0, $"Rezept {ItemRegistry.Get(id).Name}");
            if (metal is { } m)
                Assert.True(recipe.Inputs.All(i => i == Forging.Plate(m) || i == Metals.Ingot(m) || i == Recipes.AnyBoard) && recipe.Inputs.Count(i => i == Metals.Ingot(m)) == 2,
                    $"Buckel und Reif (zwei Barren), dazu Bretter oder Bleche: {recipe.InputText}");
            else
                Assert.True(recipe.Inputs.All(i => i == Recipes.AnyBoard || i == ItemIds.Stick || i == ItemIds.Hide) && recipe.Inputs.Contains(Recipes.AnyBoard),
                    $"Holz: {recipe.InputText}");
        }
        foreach (var metal in Shields.Stuffs)
        {
            if (metal is not { } m) continue;
            var cost = Shields.Sizes.Select(s => ItemCatalog.RecipesFor(Shields.Of(metal, s)).First().Inputs.Sum(i => i == Forging.Plate(m) ? 2 : i == Metals.Ingot(m) ? 1 : 0)).ToList();
            Assert.True(cost[0] < cost[1] && cost[1] < cost[2], "größer kostet mehr Metall");
        }
    }

    [Test]
    public static void BlockingNeedsShiftShieldAndAFreeHand()
    {
        ushort shield = Shields.Of(Metal.Iron, ShieldSize.Round), sword = Metals.Tool(Metal.Iron, MetalTool.Sword);
        Assert.True(Shields.Blocking(true, shield, sword) is not null && Shields.Blocking(true, shield, 0) is not null
                    && Shields.Blocking(true, shield, BlockIds.Torch) is not null, "Schwert, leere Hand, Fackel");
        Assert.True(Shields.Blocking(false, shield, sword) is null, "ohne Umschalt nicht");
        Assert.True(Shields.Blocking(true, BlockIds.Torch, sword) is null && Shields.Blocking(true, 0, sword) is null, "ohne Schild nicht");
        Assert.True(Shields.Blocking(true, shield, ToolForms.Of(Metal.Iron, ToolForm.Mace)) is not null, "Streitkolben ist einhändig");
        foreach (var form in new[] { ToolForm.Halberd, ToolForm.GreatAxe, ToolForm.Pike })
            Assert.True(Shields.Blocking(true, shield, ToolForms.Of(Metal.Iron, form)) is null, $"{form} braucht beide Hände");
        Assert.True(Shields.Blocking(true, shield, ItemIds.SimpleBow) is null && Shields.Blocking(true, shield, ItemIds.Crossbow) is null,
            "Bogen und Armbrust auch");
    }

    /// <summary>Winkel, Zufall und Werte wie in Vintage Story (WearableStats.applyShieldProtection; shield.json).</summary>
    [Test]
    public static void ShieldsCoverAConeInFront()
    {
        // Blick nach −Z; Angreifer im Winkel daneben, Höhe in Grad
        static bool Covers(double aside, double above = 0, double look = 0)
        {
            double a = aside * System.Math.PI / 180, h = above * System.Math.PI / 180;
            return Shields.Covers(0, look * System.Math.PI / 180, new Vec3d(System.Math.Sin(a) * System.Math.Cos(h), System.Math.Sin(h), -System.Math.Cos(a) * System.Math.Cos(h)));
        }
        Assert.True(Covers(0) && Covers(59) && Covers(-59) && !Covers(61) && !Covers(180), "60° zu jeder Seite");
        Assert.True(Covers(30, above: 60) && !Covers(0, above: 80) && Covers(0, above: 80, look: 60) && Covers(180, above: 80, look: 85), "von steil oben nur, wer hinaufsieht");

        var iron = ItemRegistry.Shield(Shields.Of(Metal.Iron, ShieldSize.Round))!;
        Assert.True(iron.Flat == 5 && iron.FlatShot == 10, "runder Eisenschild: 5 Schaden je Schlag, 10 vom Geschoss");
        float Average(bool raised, bool shot) => (float)Enumerable.Range(0, 1000).Average(i => Shields.Catches(iron, raised, shot, i / 1000.0));
        Assert.True(System.Math.Abs(Average(true, false) - 4.5) < 0.01 && System.Math.Abs(Average(false, false) - 1) < 0.01 && System.Math.Abs(Average(true, true) - 10) < 0.01
                    && System.Math.Abs(Average(false, true) - 2) < 0.01, "erhoben 9 von 10 Schlägen und jedes Geschoss, hängend jeden fünften Angriff");
    }

    [Test]
    public static void MessagesCarrySneakAndBlocking()
    {
        foreach (IMessage m in new IMessage[] { new MoveMsg(new Vec3d(1, 2, 3), 1.5f, -0.25f, true), new PlayerHeldMsg(2, 7, 8, true) })
            Assert.Equal(m, Protocol.Decode(Protocol.Encode(m).AsSpan(4)), $"Nachricht {m.Type}");
    }

    [Test]
    public static void ShiftSlowsOnlyAsMuchAsTheShieldSays()
    {
        double Walked(double guard)
        {
            var body = new Selfcraft.Core.Physics.PlayerBody { Position = new Vec3d(0.5, 100, 0.5) };
            var world = new ChunkMap();
            world.PutChunk(new Chunk(new BlockPos(0, 100, 0).Chunk)); // nur Luft, aber geladen
            body.Step(world, new Selfcraft.Core.Physics.MoveInput(1, 0, false, false, Sneak: true, Guard: guard), 0.05);
            return System.Math.Abs(body.Velocity.Z);
        }
        double free = Walked(1), tower = Walked(ItemRegistry.Shield(Shields.Of(null, ShieldSize.Tower))!.Walk);
        Assert.True(free > 0 && System.Math.Abs(tower / free - 0.6) < 0.01, $"Turmschild: {tower} statt {free}");
    }

    [Test]
    public static void ServerBlocksFromTheFrontOnly()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
                ViewDistance = 2, SpawnCreatures = false, Admins = ["Anna"],
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            using var b = GameClient.Connect("127.0.0.1", server.Port, "Bert", TimeSpan.FromSeconds(10));
            var chat = new List<string>();
            void Pump()
            {
                a.Poll(e => { if (e is ClientEvent.Chat c) chat.Add(c.Text); });
                b.Poll(_ => { });
            }
            Assert.Eventually(() => a.Stats is not null, Pump, "Werte");

            ushort shield = Shields.Of(Metal.Bronze, ShieldSize.Round), sword = Metals.Tool(Metal.Iron, MetalTool.Sword),
                halberd = ToolForms.Of(Metal.Iron, ToolForm.Halberd);
            const float Blow = 6;
            float caught = ItemRegistry.Shield(shield)!.Flat, flat = Blow - caught;
            Assert.True(caught == 4.5f && ItemRegistry.Shield(shield)!.FlatShot == 7, "runder Bronzeschild");
            server.SetSlotForTest("Anna", 0, new ItemStack(sword, 1));
            server.SetSlotForTest("Anna", 1, new ItemStack(shield, 1));
            server.SetSlotForTest("Anna", 2, new ItemStack(halberd, 1));
            Assert.Eventually(() => a.Inventory[1].Id == shield && a.Inventory[2].Id == halberd, Pump, "ausgerüstet");
            a.SelectSlot(1);
            a.SwapHands();
            a.SelectSlot(0);
            Assert.Eventually(() => a.OffHand.Id == shield && b.OthersHeld.TryGetValue(a.PlayerId, out var h) && h == (sword, shield), Pump,
                "Schild in der Nebenhand");

            // Blick nach −Z (Yaw 0); Umschalt an oder aus, und warten, bis der Mitspieler es sieht
            var at = a.StartPosition;
            void Sneak(bool sneak, bool blocks)
            {
                a.SendMove(at, 0, 0, sneak);
                Assert.Eventually(() => b.OthersBlocking.Contains(a.PlayerId) == blocks, Pump, blocks ? "blockt" : "blockt nicht");
            }
            // Angriff aus einer Richtung (Grad von vorn), gibt zurück, was ankam; vorher wieder heil und nicht mehr unverwundbar
            float Hit(double degrees, bool shot = false)
            {
                a.SendChat("/heilen");
                Assert.Eventually(() => a.Stats!.Health >= a.Stats.MaxHealth - 0.01f, Pump, "geheilt");
                Wait(0.6);
                float before = a.Stats!.Health;
                double r = degrees * System.Math.PI / 180;
                server.AttackPlayerForTest("Anna", Blow, at + new Vec3d(3 * System.Math.Sin(r), 0, -3 * System.Math.Cos(r)), shot: shot);
                Wait(0.3);
                return before - a.Stats!.Health;
            }
            void Wait(double seconds)
            {
                var until = DateTime.UtcNow.AddSeconds(seconds);
                while (DateTime.UtcNow < until) { Pump(); Thread.Sleep(10); }
            }
            void Expect(float expected, float got, string what) => Assert.True(System.Math.Abs(expected - got) < 0.1f, $"{what}: {got:0.00} statt {expected:0.00}");
            void Worn(int points, string what) => Assert.Eventually(() => a.OffHand.Data == points, Pump, what);

            Sneak(false, blocks: false);
            server.LuckForTest = 0.5; // erhoben erwischt er den Schlag, hängend nicht
            Expect(Blow, Hit(0), "ohne Umschalt");
            Worn(1, "auch am hängenden Arm streift ihn jeder Schlag von vorn");
            server.LuckForTest = 0.1;
            Expect(flat, Hit(0), "manchmal fängt er auch hängend");
            Worn(2, "abgenutzt");

            server.LuckForTest = 0.5;
            Sneak(true, blocks: true);
            Expect(flat, Hit(0), "von vorn");
            Expect(flat, Hit(55), "schräg von der Seite");
            Worn(4, "je Schlag einmal");
            Expect(Blow, Hit(65), "zu weit seitlich");
            Expect(Blow, Hit(180), "von hinten");
            Worn(4, "was er nicht deckt, nutzt ihn nicht ab");
            Expect(0, Hit(0, shot: true), "ein Geschoss fängt er ganz");
            server.LuckForTest = 0.95;
            Expect(Blow, Hit(0), "jeder zehnte Schlag geht daran vorbei");
            Worn(6, "beide haben ihn gestreift");
            server.LuckForTest = 0.5;

            a.SelectSlot(2);
            Assert.Eventually(() => !b.OthersBlocking.Contains(a.PlayerId), Pump, "mit der Hellebarde nicht");
            server.LuckForTest = 0.1;
            Expect(Blow, Hit(0), "beide Hände an der Hellebarde: auch kein hängender Schild");
            Worn(6, "und er bekommt nichts ab");
            server.LuckForTest = 0.5;
            a.SelectSlot(0);
            Assert.Eventually(() => b.OthersBlocking.Contains(a.PlayerId), Pump, "wieder mit dem Schwert");
            Sneak(false, blocks: false);
            Expect(Blow, Hit(0), "Umschalt losgelassen");

            // fast verbraucht: der nächste geblockte Schlag zerbricht ihn
            a.SwapHands();
            Assert.Eventually(() => a.OffHand.Id == sword, Pump, "Schild zurück in die Schnellleiste");
            server.SetSlotForTest("Anna", 0, new ItemStack(shield, 1, ItemRegistry.Shield(shield)!.Durability - 1));
            Assert.Eventually(() => a.Inventory[0].Id == shield, Pump, "abgenutzter Schild");
            a.SwapHands();
            Assert.Eventually(() => a.OffHand.Id == shield && a.Inventory[0].Id == sword, Pump, "wieder in der Nebenhand");
            Sneak(true, blocks: true);
            Expect(flat, Hit(0), "der letzte Schlag zählt noch");
            Assert.Eventually(() => a.OffHand.IsEmpty && chat.Any(t => t == $"{ItemRegistry.Get(shield).Name} ist zerbrochen."), Pump, "zerbrochen");
            Assert.Eventually(() => !b.OthersBlocking.Contains(a.PlayerId), Pump, "ohne Schild kein Blocken");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
        }
    }
}
