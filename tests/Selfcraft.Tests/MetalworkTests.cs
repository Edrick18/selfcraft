using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.Time;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Gruppe Metall: Blasebälge, Metallbruch im Spiel, geschneidertes Polster in zwölf Farben, Gussformen im Regen, Dinge aus den späteren Metallen.</summary>
public static class MetalworkTests
{
    private static string N(ushort id) => ItemRegistry.Get(id).Name;

    private static ItemStack[] Grid(params (int Slot, ushort Id, int Count)[] laid)
    {
        var grid = new ItemStack[9];
        foreach (var (slot, id, count) in laid) grid[slot] = new ItemStack(id, count);
        return grid;
    }

    // ---------------- Blasebälge ----------------

    [Test]
    public static void ThreeBellows()
    {
        ushort[] all = [BlockIds.Bellows, BlockIds.SmallBellows, BlockIds.LargeBellows];
        Assert.Equal("Einfacher Blasebalg, Kleiner Blasebalg, Großer Blasebalg", string.Join(", ", all.Select(N)), "Namen");
        foreach (ushort bellows in all)
        {
            Assert.True(Recipes.All.Any(r => r.Output.Id == bellows), $"{N(bellows)}: Rezept");
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == bellows), $"{N(bellows)}: in der Liste");
            for (int f = 0; f < 4; f++)
            {
                ushort id = Facings.Make(bellows, f);
                string name = $"{N(bellows)} nach {Facings.Name(f)}";
                Assert.True(Facings.Base(id) == bellows && Facings.Of(id) == f && BlockRegistry.Get(id).Drop == bellows, $"{name}: Richtung und Beute");
                Assert.Equal(bellows == BlockIds.LargeBellows ? ContainerKind.None : ContainerKind.Bellows, ContainerRules.KindOf(id), $"{name}: merkt sich Stöße");
                Assert.True(f == 0 || !ItemCatalog.Listed.Any(d => d.Id == id), $"{name}: nicht in der Liste");
                var body = Models.Block(id)!;
                Assert.True(body.Count > 8 && body.All(b => System.MathF.Min(b.X0, System.MathF.Min(b.Y0, b.Z0)) >= -0.01f && System.MathF.Max(b.X1, System.MathF.Max(b.Y1, b.Z1)) <= 16.01f), $"{name}: im Block");
                var (dx, _, dz) = PowerNet.Dirs[PowerNet.FacingDir(f)];
                Assert.True(body.Any(b => (dx + dz > 0 ? dx != 0 ? b.X1 : b.Z1 : 16 - (dx != 0 ? b.X0 : b.Z0)) > 15.9f), $"{name}: Düse reicht an den Ofen");
                Assert.True(Models.Driven(id) is [{ Kind: DriveKind.Breathe, Amount: > 8 } lid] && lid.Dir == PowerNet.FacingDir(f), $"{name}: der Deckel klappt");
                Assert.Equal(PowerNet.Step(new BlockPos(3, 3, 3), PowerNet.FacingDir(f)), Metalwork.Blown(new BlockPos(3, 3, 3), id), $"{name}: bläst nach vorn");
                bool large = bellows == BlockIds.LargeBellows;
                Assert.Equal(large, Mechanics.IsMechanical(id), $"{name}: an der Welle");
                Assert.Equal(large ? 3 << Metalwork.ShaftDir(id) : 0, PowerNet.Ports(id), $"{name}: Anschlüsse quer zur Düse");
                Assert.Equal(!large, Metalwork.IsHandBellows(id), $"{name}: mit dem Fuß");
            }
        }
    }

    [Test]
    public static void BellowsBlowOnlyWhenTrodden()
    {
        Play((server, a, at, pump) =>
        {
            var forge = at(0, 0);
            var crude = at(-1, 0);
            var small = at(1, 0);
            var wrong = at(0, -1);
            server.SetBlocks((forge, BlockIds.Forge), (crude, Facings.Make(BlockIds.Bellows, 1)), (small, Facings.Make(BlockIds.SmallBellows, 3)), (wrong, Facings.Make(BlockIds.SmallBellows, 0)));
            Assert.Eventually(() => a.World.GetBlock(wrong) == Facings.Make(BlockIds.SmallBellows, 0), pump, "steht");
            Assert.True(!server.IsBlownForTest(forge), "ein Blasebalg daneben allein hilft nicht");
            server.TreadBellowsForTest(wrong, 5);
            Assert.True(!server.IsBlownForTest(forge), "die Düse muss zur Esse zeigen");
            server.TreadBellowsForTest(small, 1);
            Assert.True(server.IsBlownForTest(forge), "ein Stoß gibt Wind");
            Assert.Eventually(() => !server.IsBlownForTest(forge), pump, "der Vorrat geht aus", timeoutMs: 20000);

            // der einfache nutzt sich ab, behält es beim Abbauen und reißt am Ende
            server.TreadBellowsForTest(crude, 100);
            Assert.True(server.IsBlownForTest(forge), "der einfache bläst auch");
            Assert.Eventually(() => a.Displays.TryGetValue(crude, out var shown) && Blowing.View(shown).Strokes == 100, pump, "man sieht ihm die Stöße an");
            server.TreadBellowsForTest(crude, Blowing.CrudeStrokes - 101);
            Assert.True(Metalwork.IsCrudeBellows(a.World.GetBlock(crude)), "beim vorletzten Stoß hält er noch");
            server.TreadBellowsForTest(crude, 1);
            Assert.Eventually(() => a.World.GetBlock(crude) == BlockIds.Air, pump, "nach 500 Stößen reißt er");
            Assert.True(!server.LyingForTest().Any(l => Metalwork.IsBellows(l.Item.Id)), "und ist weg");
        });
    }

    [Test]
    public static void LargeBellowsRunOnTheShaft()
    {
        Play((server, a, at, pump) =>
        {
            var bellows = at(0, 0).Offset(0, 5, 0); // hoch genug für die Flügel
            var forge = bellows.Offset(1, 0, 0);
            var axle = bellows.Offset(0, 0, 1);
            Rotors.HeldWind = 1;
            server.SetBlocks((bellows, Facings.Make(BlockIds.LargeBellows, 1)), (forge, BlockIds.Forge), (axle, BlockIds.AxleZ));
            Assert.Eventually(() => a.World.GetBlock(axle) == BlockIds.AxleZ, pump, "steht");
            Assert.True(!server.IsBlownForTest(forge), "ohne Kraft kein Wind");
            server.TreadBellowsForTest(bellows, 5);
            Assert.True(!server.IsBlownForTest(forge), "treten lässt er sich nicht");
            server.SetBlocks((axle.Offset(0, 0, 1), Rotors.Make(RotorKind.WindSmall, 1, 2)));
            Assert.Eventually(() => server.PowerAt(bellows) is { Ratio: > 0 }, pump, $"der Windrotor treibt ihn ({server.PowerAt(bellows)})");
            Assert.Eventually(() => server.IsBlownForTest(forge), pump, $"und er bläst von selbst ({server.PowerAt(bellows)})");
        });
        Rotors.HeldWind = null;
    }

    // ---------------- Gussform ----------------

    [Test]
    public static void WetMoldShatters()
    {
        Assert.Equal(14, Casting.BitsAfterShatter(100, 0), "aus einem Barren mindestens 14 Stück Bruch");
        for (int units = 5; units <= 900; units += 5)
            Assert.True(Casting.BitsAfterShatter(units, 0.999) * Casting.UnitsPerNugget < units, $"{units} Einheiten: es geht immer etwas verloren");
        Play((server, a, at, pump) =>
        {
            server.WeatherForce = WeatherForce.Clear;
            BlockPos dry = at(0, 0), full = at(2, 0), cold = at(-2, 0), roofed = at(0, 2);
            void Fill(BlockPos p, double temperature)
            {
                server.SetBlocks((p, BlockIds.CastingMold));
                server.PutInContainerForTest(p, 0, new ItemStack(Metals.Mold(MoldShape.Ingot), 1));
                server.SetContainerSettingForTest(p, (int)Metal.Copper + 1, 100);
                server.SetFireTemperatureForTest(p, temperature);
            }
            Fill(dry, 1300);
            server.SetBlocks((roofed.Offset(0, 2, 0), BlockIds.Planks));
            pump();
            Thread.Sleep(1500);
            Assert.True(server.MoldAt(dry) is { Units: 100 }, "im Trockenen bleibt sie ganz");
            Fill(full, 1300);
            Fill(cold, 300);
            Fill(roofed, 1300);
            server.ClearLyingForTest();
            server.WeatherForce = WeatherForce.Rain;
            Assert.Eventually(() => a.World.GetBlock(full) == BlockIds.Air, pump, "im Regen zerspringt die volle Form", timeoutMs: 15000);
            Assert.True(server.MoldAt(cold) is { Units: 100 }, "mit erstarrtem Metall nicht");
            Assert.True(server.MoldAt(roofed) is { Units: 100 }, "unter dem Dach nicht");
            var lying = server.LyingForTest().Select(l => l.Item).ToList();
            int bits = lying.Where(i => i.Id == MetalItems.Bits(Metal.Copper)).Sum(i => i.Count) + a.Inventory.CountOf(MetalItems.Bits(Metal.Copper));
            Assert.True(bits is >= 14 and <= 32, $"ein Teil liegt als Bruch da ({bits})");
            Assert.True(!lying.Any(i => Metals.MoldOf(i.Id) is not null), "die Form ist hin");
            server.WeatherForce = WeatherForce.Clear;
            Fill(full, 1300);
            server.SetBlocks((full.Offset(1, 0, 0), BlockIds.Water));
            Assert.Eventually(() => a.World.GetBlock(full) != BlockIds.CastingMold && a.World.GetBlock(full) != BlockIds.CastingMoldHot, pump, "Wasser daneben tut dasselbe", timeoutMs: 15000);
        });
    }

    // ---------------- Metallbruch ----------------

    [Test]
    public static void ChiselMakesBits()
    {
        ushort chisel = ItemRegistry.All.First(d => d.Tool?.Kind == ToolKind.Chisel).Id;
        foreach (var (item, metal, bits) in MetalItems.Scrappable())
        {
            var made = Recipes.Match(Grid((1, chisel, 1), (4, item, 1)));
            Assert.True(made is not null && made.Output.Id == MetalItems.Bits(metal) && made.Output.Count == bits, $"{N(item)}: {bits} Stück Bruch, nicht {(made is null ? "nichts" : $"{made.Output.Count} {N(made.Output.Id)}")}");
        }
        foreach (var (anvil, metal) in MetalItems.AnvilsOf)
            Assert.True(Recipes.Match(Grid((1, chisel, 1), (4, anvil, 1)))?.Output is { Count: MetalItems.IngotsPerAnvil } o && o.Id == Metals.Ingot(metal), $"{N(anvil)}: acht Barren");
        Assert.Equal(20, MetalItems.BitsPerIngot, "wie in Vintage Story");
        foreach (var m in Enum.GetValues<Metal>().Where(m => MetalItems.Bits(m) != 0))
        {
            ushort id = MetalItems.Bits(m);
            Assert.Equal(m, MetalItems.BitsMetal(id)!.Value, "hin und zurück");
            Assert.True(Metals.Ingot(m) != 0 && ItemRegistry.MaxStack(id) >= 64, $"{N(id)}: Stapel");
            var full = new List<ItemStack> { new(id, 20) };
            bool melts = Casting.Mix(full) is { Ok: true, Units: 100 } mix && mix.Metal == m;
            Assert.Equal(MetalItems.MeltsInCrucible(m), melts, $"{N(id)}: im Tiegel");
            if (!melts) Assert.True(MetalItems.BloomeryScrap.Contains(id) || ItemCatalog.Processes().Any(p => p.Station == ContainerKind.ElectricFurnace && p.Input == id), $"{N(id)}: ein anderer Ofen nimmt es");
        }
    }

    // ---------------- Die späteren Metalle ----------------

    [Test]
    public static void LaterMetalsHaveTheirThings()
    {
        foreach (var m in MetalItems.ArmorMetals)
        {
            string name = Metals.Name(m);
            foreach (string tool in new[] { "Säge", "Schere", "Schraubenschlüssel", "Meißel" })
                Assert.True(ItemRegistry.All.Any(d => d.Tool is not null && d.Name.Contains(tool, StringComparison.OrdinalIgnoreCase) && d.Name.Contains(name, StringComparison.OrdinalIgnoreCase)
                    && (Recipes.All.Any(r => r.Output.Id == d.Id) || Forging.All.Any(r => r.Output.Id == d.Id))), $"{tool} aus {name}");
            foreach (var size in Enum.GetValues<ShieldSize>())
                Assert.True(Recipes.All.Any(r => r.Output.Id == Shields.Of(m, size)), $"{size} aus {name}");
            foreach (var form in Enum.GetValues<ArmorForm>().Where(f => ArmorParts.Exists(ArmorSpot.Chest, f, ArmorParts.StuffOf(m))))
                for (int s = 0; s < ArmorParts.BodySpots; s++)
                    Assert.True(Recipes.All.Any(r => r.Output.Id == ArmorParts.Id((ArmorSpot)s, form, ArmorParts.StuffOf(m))), $"{form} {(ArmorSpot)s} aus {name}");
            Assert.True(Forging.All.Any(r => r.Output.Id == ArmorParts.ChainRings(m)), $"Kettenringe aus {name}");
        }
        Assert.True(!ArmorParts.PlateletMetals.Contains(Metal.Silver) && !ArmorParts.PlateletMetals.Contains(Metal.Gold), "Silber und Gold nur als Kette und Platte");
        Assert.True((int)ArmorStuff.BlackBronze == 20 && (int)ArmorStuff.Tailored == 24, "feste Zahlen 20 bis 29");
    }

    // ---------------- Geschneidertes Polster ----------------

    [Test]
    public static void TailoredPaddingInTwelveColors()
    {
        ushort chest = ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Padding, ArmorStuff.Tailored);
        var set = Wardrobe.TailoredSet(chest).ToList();
        Assert.Equal(12, set.Select(s => ItemRegistry.Describe(s)).Distinct().Count(), "zwölf Namen");
        Assert.Equal(12, set.Select(s => string.Join(",", Models.Item(s, null).Layers)).Distinct().Count(), "zwölf Bilder");
        Assert.True(ArmorParts.GuardOf(ArmorForm.Padding, ArmorStuff.Tailored).Share > ArmorParts.GuardOf(ArmorForm.Padding, ArmorStuff.Linen).Share, "schützt etwas besser als einfaches Leinen");
        foreach (var (linen, hue) in Dyes.All.Select(d => (ItemIds.LinenOf(d), 1 + (int)d)).Append((ItemIds.Linen, 0)).Append((GlazeIds.PinkLinen, 1 + (int)Wardrobe.Pink)))
            for (int s = 0; s < ArmorParts.BodySpots; s++)
            {
                ushort part = ArmorParts.Id((ArmorSpot)s, ArmorForm.Padding, ArmorStuff.Tailored);
                var recipe = Recipes.All.Single(r => r.Output.Id == part && r.Inputs.Any(i => Recipes.Variants(i, false).Contains(linen)));
                var laid = recipe.Inputs.Select((want, i) => new ItemStack(Recipes.Variants(want, false).Contains(linen) ? linen : want, recipe.Amount(i))).ToArray();
                var made = Wardrobe.Crafted(recipe.Output, laid);
                Assert.Equal(hue, (int)made.Hue, $"{N(part)} aus {N(linen)}");
            }
        // beim Flicken und im Rüstungsbuch bleibt die Farbe
        var worn = set[2] with { Data = 50 };
        Assert.Equal(worn.Hue, ArmorParts.Repaired(worn, 1).Hue, "geflickt");
        using var memory = new MemoryStream();
        using (var w = new BinaryWriter(memory, System.Text.Encoding.UTF8, true)) new ArmorBuildMsg(7, [worn]).Write(w);
        memory.Position = 0;
        Assert.Equal(worn, ArmorBuildMsg.Read(new BinaryReader(memory)).Parts[0], "im Netz");
        var (id, dye) = Wardrobe.FromLook(Wardrobe.LookOf(set[^1]));
        Assert.True(id == chest && dye == Wardrobe.Pink && Wardrobe.LookOf(set[^1]) < Wardrobe.EndLook, "Rosa als Aussehen");
    }

    // ---------------- Hilfen ----------------

    /// <summary>Eine leere Bühne aus Stein neben Anna; <c>at(x, z)</c> gibt die Stelle darauf.</summary>
    private static void Play(Action<GameServer, GameClient, Func<int, int, BlockPos>, Action> act)
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback, ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, FireSpeed = 1,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var middle = a.StartPosition.ToBlockPos().Offset(0, 6, 0);
            Assert.Eventually(() => a.World.HasChunk(middle.Chunk) && a.World.HasChunk(middle.Offset(0, -2, 0).Chunk), Pump, "Chunk");
            var stage = new List<(BlockPos, ushort)>();
            for (int x = -4; x <= 4; x++)
            for (int z = -4; z <= 4; z++)
            for (int y = -1; y <= 14; y++) stage.Add((middle.Offset(x, y, z), y < 0 ? BlockIds.Stone : BlockIds.Air));
            server.SetBlocks([.. stage]);
            Assert.Eventually(() => a.World.GetBlock(middle.Offset(4, -1, 4)) == BlockIds.Stone, Pump, "Bühne");
            act(server, a, (x, z) => middle.Offset(x, 0, z), Pump);
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch (IOException) { }
        }
    }
}
