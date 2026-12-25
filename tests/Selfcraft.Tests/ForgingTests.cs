using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Umbau Schritt 3: Schmieden mit Würfeln am Amboss.</summary>
public static class ForgingTests
{
    [Test]
    public static void SmithRulesRecipesAndSolver()
    {
        // Vorlagen: jede passt auf den Amboss, braucht so viele Barren wie ihr Volumen, und der Löser schafft sie
        foreach (var r in Forging.All)
        {
            Assert.True(r.Heights.Length == Forging.Size * Forging.Size && r.Heights.All(h => h <= Forging.MaxHeight), $"{r.Name}: Höhen gültig");
            if (!r.FromBloom && !r.FromBlister)
                Assert.True(r.Ingots >= 1 && r.Volume <= r.Ingots * Forging.VoxelsPerIngot && r.Volume > (r.Ingots - 1) * Forging.VoxelsPerIngot,
                    $"{r.Name}: {r.Volume} Würfel passen zu {r.Ingots} Barren");
            var start = SmithPiece.Start(r, 99);
            var moves = SmithSolver.Plan(start);
            var p = start.Copy();
            foreach (var m in moves) Assert.True(m.AddIngot ? p.AddIngot() : p.Apply(m.Mode, m.X, m.Y, m.Dir), $"{r.Name}: jeder Zug wirkt");
            Assert.True(p.Matches(), $"{r.Name}: in {moves.Count} Zügen fertig");
            Assert.Equal(System.Math.Max(0, r.Ingots - 1), moves.Count(m => m.AddIngot), $"{r.Name}: so viele Barren nachgelegt");
            Console.WriteLine($"        {r.Name}: {r.Volume} Würfel, {moves.Count} Züge");
        }
        ushort cu = Metals.Ingot(Metal.Copper);
        // dazu je Werkzeug eine zweite Form, die schwere Zange und der schwere Meißel (Werkzeug-Varianten), die Kriegswaffen, der Geologenhammer, das Sägeblatt und die Nägel
        Assert.Equal(Metals.ToolCount + 11 + ToolForms.MetalForms.Length + 2 + ToolForms.WarForms.Length, Forging.For(cu).Count(),
            "aus Kupfer: sieben Werkzeuge, ein Blech, die Sense, die Zange, der Meißel, Pfeilspitzen, ein Speer, Kettenringe, Plättchen, die zweiten Formen, die Kriegswaffen, der Geologenhammer, das Sägeblatt und die Nägel");
        Assert.True(!Forging.For(Metals.Ingot(Metal.Tin)).Any() && !Forging.IsSmithable(Metals.Ingot(Metal.Tin)), "Zinn schmiedet man nicht");
        Assert.True(Forging.For(ItemIds.Bloom).Single().Output.Id == Metals.Ingot(Metal.Iron), "aus der Luppe wird ein Eisenbarren");
        Assert.True(Forging.For(ItemIds.BlisterSteel).Single().Output.Id == Metals.Ingot(Metal.Steel), "aus Blasenstahl wird ein Stahlbarren");
        Assert.True(!Forging.For(Metals.Ingot(Metal.Steel)).Any(r => r.FromBlister), "Stahlbarren-Vorlagen brauchen keinen Blasenstahl");
        Assert.True(Forging.WorkableFrom(Metal.Copper) is > 500 and < 600 && Forging.WorkableFrom(Metal.Iron) > Forging.WorkableFrom(Metal.Bronze),
            "schmiedbar ab der Hälfte des Schmelzpunkts");

        // Werkzeuge des Hammers
        var pick = Forging.For(cu).First(r => r.Output.Id == Metals.Tool(Metal.Copper, MetalTool.Pickaxe));
        var piece = SmithPiece.Start(pick, 1);
        Assert.Equal(Forging.VoxelsPerIngot, piece.Volume, "ein Barren sind 42 Würfel");
        Assert.True(piece.Apply(SmithMode.Hit, 8, 7, 0), "Schlagen in die Mitte des Barrens streckt");
        Assert.Equal(Forging.VoxelsPerIngot, piece.Volume, "Schlagen verliert kein Metall");
        Assert.True(Enumerable.Range(0, 256).Any(i => piece.Heights[i] == 1), "danach gibt es flachere Stellen");
        var flat = new SmithPiece(pick.Id, new byte[AnvilWork.Count]);
        flat.Voxels[AnvilWork.Index(8, 8, 0)] = AnvilWork.Metal;
        Assert.True(!flat.Apply(SmithMode.Hit, 8, 8, 0), "ein einzelner flacher Würfel lässt sich nicht weiter strecken");
        Assert.True(flat.Apply(SmithMode.Upset, 8, 8, 1) && flat.Height(9, 8) == 1 && flat.Height(8, 8) == 0, "Stauchen schiebt nach rechts");
        Assert.True(flat.Apply(SmithMode.Split, 9, 8, 0) && flat.Volume == 0, "Trennen schlägt ab");
        Assert.True(!flat.Apply(SmithMode.Split, 9, 8, 0), "wo nichts ist, ist nichts zu trennen");
        var full = SmithPiece.Start(pick, 1);
        Assert.True(full.AddIngot() && full.AddIngot() && !full.AddIngot(), "auf die Mitte passen drei Barren übereinander");

        // Schmiedestück: Kennung und Temperatur in einer Zahl, Abkühlen behält die Kennung
        ushort item = Forging.PieceItem(Metal.Bronze);
        var stack = new ItemStack(item, 1, Forging.PackPiece(12345, 880));
        Assert.True(Forging.PieceId(stack) == 12345 && Heat.Of(stack) == 880 && Forging.PieceMetal(item) == Metal.Bronze, "Packen und Entpacken");
        for (int i = 0; i < 900; i++) Heat.Cool(ref stack, 1);
        Assert.True(Forging.PieceId(stack) == 12345 && Heat.Of(stack) == Heat.Ambient, "kalt, aber noch dasselbe Stück");
        var warm = stack;
        Assert.True(Heat.Toward(ref warm, 1300, 5, Heat.ChargeTau) && Heat.Of(warm) > Heat.Of(stack) && Forging.PieceId(warm) == 12345, "die Esse heizt es wieder auf");
        var bloom = Heat.With(new ItemStack(ItemIds.Bloom, 1), 900);
        Assert.True(Heat.Of(bloom) == 900 && ItemRegistry.Describe(bloom).Contains("glüht"), "auch die Luppe glüht");

        // Rüstungsplatten und Eisentür aus Blechen, Blech aus Barren; keine zwei Rasterrezepte mit denselben Zutaten
        Recipes.CheckDistinct();
        var breast = ItemCatalog.RecipesFor(ArmorParts.Id(ArmorSpot.Chest, ArmorForm.Plate, ArmorStuff.Steel)).Single();
        Assert.Equal(5, Enumerable.Range(0, breast.Inputs.Length).Where(i => breast.Inputs[i] == ItemIds.SteelPlate).Sum(breast.Amount),
            "Brustplatte aus fünf Stahlblechen");
        Assert.True(ItemCatalog.RecipesFor(BlockIds.IronDoor).Single().Inputs.All(i => i == ItemIds.IronPlate), "Eisentür aus Eisenblech");
        Assert.True(Metals.CastResult(MoldShape.Anvil, Metal.Copper) == BlockIds.CopperAnvil, "Kupferamboss aus der Ambossform");
        Assert.True(!Mechanics.Recipes.Any(r => r.Machine == ContainerKind.TripHammer), "das Hammerwerk ist kein Behälter mehr (Teil E)");
        Assert.True(Forging.For(cu).Single(r => r.Output.Id == ItemIds.CopperPlate).Ingots == 2, "Blech aus zwei Barren wie in Vintage Story");
        Assert.True(ItemCatalog.ProcessesFor(Metals.Tool(Metal.Iron, MetalTool.Pickaxe)).Any(p => p.Station == ContainerKind.Anvil), "die Liste erklärt das Schmieden");
        // Die üblichen Werkzeuge brauchen einen Barren; einen Stiel bekommt alles außer Zange und Meißel
        foreach (var m in new[] { Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel })
        foreach (var t in Enum.GetValues<MetalTool>())
        {
            ushort made = Metals.Tool(m, t);
            Assert.Equal(1, Forging.For(Metals.Ingot(m)).First(r => r.Output.Id == made).Ingots, $"{ItemRegistry.Get(made).Name}: Barren");
            Assert.True(Forging.NeedsHandle(made), $"{ItemRegistry.Get(made).Name}: Stiel");
        }
        Assert.True(!Forging.NeedsHandle(Chisels.Of(Metal.Iron)) && !Forging.NeedsHandle(ItemIds.SteelTongs) && !Forging.NeedsHandle(ItemIds.IronPlate) && !Forging.NeedsHandle(Hunting.Arrowhead(Metal.Iron))
            && !Forging.NeedsHandle(Metals.Ingot(Metal.Iron)), "Meißel, Zange, Blech, Pfeilspitze und Barren ohne Stiel");
        Assert.True(!ItemCatalog.Listed.Any(d => Forging.IsPiece(d.Id)), "angefangene Stücke stehen nicht in der Liste");
        Assert.True(ContainerRules.Accepts(ContainerKind.Forge, ContainerRules.ForgeHeatSlot, cu)
                    && ContainerRules.Accepts(ContainerKind.Forge, ContainerRules.ForgeHeatSlot, ItemIds.Bloom)
                    && !ContainerRules.Accepts(ContainerKind.Forge, ContainerRules.ForgeHeatSlot, ItemIds.CopperNugget), "Feld „Erhitzen“ in der Esse");
    }

    /// <summary>
    /// Vorschau auf den Schlag und Umriss der Vorlage: Trennen nimmt den angezielten Würfel, Stauchen den obersten samt Zielplatz,
    /// Schlagen die neun Säulen um den Treffer; der Umriss zeigt nur Außenkanten und Knicke.
    /// </summary>
    [Test]
    public static void StrikeMarksAndOutline()
    {
        var v = new byte[AnvilWork.Count];
        for (int y = 7; y <= 8; y++)
        for (int x = 4; x <= 6; x++)
        for (int l = 0; l < 2; l++)
            v[AnvilWork.Index(x, y, l)] = AnvilWork.Metal;
        v[AnvilWork.Index(15, 3, 0)] = AnvilWork.Metal;

        Assert.True(AnvilMarks.Strike(v, SmithMode.Hit, 0, 0, 0, 1) is null, "keine Vorschau, wo nichts liegt");
        Assert.Equal(new StrikeMark(5, 7, 0, 1, 1, null, true), AnvilMarks.Strike(v, SmithMode.Split, 5, 7, 0, 1)!.Value, "Trennen: der angezielte Würfel");
        Assert.Equal(1, AnvilMarks.Strike(v, SmithMode.Split, 5, 7, -1, 1)!.Value.Layer, "Trennen ohne Schicht: der oberste");
        Assert.Equal(new StrikeMark(6, 7, 1, 1, 1, (7, 7, 0), true), AnvilMarks.Strike(v, SmithMode.Upset, 6, 7, 0, 1)!.Value,
            "Stauchen zum Horn: oberster Würfel auf den Boden daneben");
        var edge = AnvilMarks.Strike(v, SmithMode.Upset, 15, 3, 0, 1)!.Value;
        Assert.True(!edge.Works && edge.Target is null, "Stauchen über den Rand des Amboss wirkt nicht");
        Assert.Equal(new StrikeMark(4, 6, 1, 3, 3, null, true), AnvilMarks.Strike(v, SmithMode.Hit, 5, 7, 1, 1)!.Value, "Schlagen: neun Säulen");
        var thin = AnvilMarks.Strike(v, SmithMode.Hit, 15, 3, 0, 1)!.Value;
        Assert.True(!thin.Works && thin.SizeX == 2 && thin.SizeY == 3, "flaches Metall gibt nicht nach; am Rand beschnitten");
        // die Vorschau ändert das Stück nicht
        Assert.Equal(13, v.Count(c => c != AnvilWork.Empty), "Würfel unverändert");

        Assert.Equal(12, AnvilMarks.Outline((x, y, l) => x == 3 && y == 3 && l == 0).Count, "Umriss eines Würfels: zwölf Kanten");
        Assert.Equal(16, AnvilMarks.Outline((x, y, l) => x is 3 or 4 && y == 3 && l == 0).Count, "zwei Würfel: keine Linie mitten auf der Fläche");

        var slab = new byte[AnvilWork.Count];
        for (int y = 4; y < 8; y++)
        for (int x = 4; x < 8; x++) slab[AnvilWork.Index(x, y, 0)] = AnvilWork.Metal;
        int inner = AnvilMarks.HeatOffset(slab, 6, 6, 1), side = AnvilMarks.HeatOffset(slab, 4, 6, 1), corner = AnvilMarks.HeatOffset(slab, 4, 4, 1);
        Assert.True(inner > side && side > corner, $"innen heißer als an Kante und Ecke ({inner}, {side}, {corner})");
    }

    [Test]
    public static void HeatForgeShapeMattockAcrossRestart()
    {
        string dir = TempDir();
        BlockPos forge, anvil;
        ushort cu = Metals.Ingot(Metal.Copper), hammer = Metals.Tool(Metal.Copper, MetalTool.Hammer), mattock = ToolForms.Of(Metal.Copper, ToolForm.Mattock); // braucht zwei Barren
        var recipe = Forging.For(cu).First(r => r.Output.Id == mattock);
        SmithPiece expected;
        try
        {
            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
                var feet = a.StartPosition.ToBlockPos();
                Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
                server.SetOffHandForTest("Anna", new ItemStack(ItemIds.SteelTongs, 1)); // Heißes trägt man nur mit der Zange
                forge = FreeSpots(a.World, feet).First();
                anvil = forge.Offset(0, 1, 0);
                server.SetBlockForTest(forge, BlockIds.Forge);
                server.SetBlockForTest(anvil, BlockIds.Anvil);
                Assert.Eventually(() => a.World.GetBlock(anvil) == BlockIds.Anvil, Pump, "Esse und Amboss stehen");
                Give(a, cu, 3);
                Give(a, ItemIds.Charcoal, 8);
                Give(a, ItemIds.FireDrill, 1);
                Give(a, hammer, 1);
                Assert.Eventually(() => a.Inventory.CountOf(hammer) == 1 && a.Inventory.CountOf(cu) == 3, Pump, "alles bekommen");

                // Kalt auf den Amboss: ein Stück entsteht, aber der Hammer wirkt nicht
                a.SelectSlot(SlotOf(cu));
                Pump();
                a.UseBlock(anvil);
                Assert.Eventually(() => a.Smith is { Item.Id: var id } && id == cu, Pump, "kalter Barren auf dem Amboss");
                a.SmithAction(SmithActionKind.Select, anvil, recipe: recipe.Id);
                Assert.Eventually(() => a.PieceOn(anvil) is not null && Forging.IsPiece(a.Anvils[anvil].Item.Id), Pump, "Vorlage gewählt, Schmiedestück entstanden");
                Assert.True(!Hot(a, anvil), "kalt ist es nicht schmiedbar");
                a.SelectSlot(SlotOf(hammer));
                Pump();
                a.SmithAction(SmithActionKind.Hammer, anvil, 8, 7, SmithMode.Hit);
                Thread.Sleep(300);
                Pump();
                Assert.Equal(Forging.VoxelsPerIngot / Forging.IngotHeight, server.SmithPieceAt(anvil)!.Heights.Count(h => h == 2), "kalt bewegt sich kein Würfel");
                Assert.Equal(0, a.Inventory[a.Inventory.Selected].Data, "und der Hammer nutzt sich nicht ab");
                a.SmithAction(SmithActionKind.TakeOff, anvil);
                Assert.Eventually(() => a.Smith is null && a.Inventory.Snapshot().Any(s => Forging.IsPiece(s.Id)), Pump, "Stück vom Amboss genommen");

                // Esse anzünden, Stück und zwei Barren im Feld „Erhitzen“ aufheizen (das Stück braucht ein Feld für sich)
                a.UseBlock(forge);
                Assert.Eventually(() => a.Container?.Kind == ContainerKind.Forge, Pump, "Esse offen");
                a.ClickSlot(SlotArea.Inventory, SlotOf(ItemIds.Charcoal), 2);
                Assert.Eventually(() => a.Container!.Slots[ContainerRules.FuelSlot].Id == ItemIds.Charcoal, Pump, "Holzkohle in der Esse");
                a.SelectSlot(SlotOf(ItemIds.FireDrill));
                Pump();
                a.Ignite(forge, false);
                a.Ignite(forge, true);
                Assert.Eventually(() => a.World.GetBlock(forge) == BlockIds.ForgeLit, Pump, "Esse brennt");
                int pieceSlot = Array.FindIndex(a.Inventory.Snapshot(), s => Forging.IsPiece(s.Id));
                a.ClickSlot(SlotArea.Inventory, pieceSlot, 2);
                Assert.Eventually(() => Forging.IsPiece(a.Container!.Slots[ContainerRules.ForgeHeatSlot].Id), Pump, "Stück in der Glut, nicht im Tiegelfeld");
                Assert.Eventually(() => Heat.Of(a.Container!.Slots[ContainerRules.ForgeHeatSlot]) > 1000, Pump, "Stück glüht", timeoutMs: 30000);
                a.ClickSlot(SlotArea.Container, ContainerRules.ForgeHeatSlot, 2);
                Assert.Eventually(() => a.Inventory.Snapshot().Any(s => Forging.IsPiece(s.Id)), Pump, "glühendes Stück zurück");
                a.ClickSlot(SlotArea.Inventory, SlotOf(cu), 2);
                Assert.Eventually(() => a.Container!.Slots[ContainerRules.ForgeHeatSlot] is { Count: 2 } s && s.Id == cu, Pump, "zwei Barren in der Glut");
                Assert.Eventually(() => Heat.Of(a.Container!.Slots[ContainerRules.ForgeHeatSlot]) > 1000, Pump, "Barren glühen", timeoutMs: 30000);
                a.ClickSlot(SlotArea.Container, ContainerRules.ForgeHeatSlot, 2);
                Assert.Eventually(() => a.Inventory.CountOf(cu) == 2, Pump, "glühende Barren im Inventar");
                a.CloseInventory();

                // Auflegen, Barren nachlegen und die erste Hälfte schmieden
                a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), s => Forging.IsPiece(s.Id)));
                Pump();
                a.UseBlock(anvil);
                Assert.Eventually(() => a.PieceOn(anvil) is not null && Hot(a, anvil), Pump, "glühendes Stück auf dem Amboss");
                var plan = SmithSolver.Plan(a.PieceOn(anvil)!);
                Assert.True(plan[0].AddIngot && plan.Count(m => m.AddIngot) == 1, "die Keilhaue braucht einen zweiten Barren");
                int half = plan.Count / 2, blows = plan.Take(half).Count(m => !m.AddIngot);
                expected = a.PieceOn(anvil)!.Copy();
                a.SelectSlot(SlotOf(hammer));
                Pump();
                foreach (var m in plan.Take(half))
                {
                    a.SmithMove(anvil, m);
                    Assert.True(m.AddIngot ? expected.AddIngot() : expected.Apply(m.Mode, m.X, m.Y, m.Dir, m.Layer), "Zug am Vergleichsstück");
                }
                Assert.Eventually(() => a.PieceOn(anvil) is { } p && p.Voxels.SequenceEqual(expected.Voxels), Pump, "der Server hat dasselbe Stück");
                Assert.Equal(1, a.Inventory.CountOf(cu), "ein Barren nachgelegt");
                Assert.Eventually(() => a.Inventory[a.Inventory.Selected].Data == blows / Forging.BlowsPerWear, Pump, "Hammer nutzt sich bei jedem dritten Schlag ab");
                a.SmithAction(SmithActionKind.TakeOff, anvil);
                Assert.Eventually(() => a.Smith is null && a.Inventory.Snapshot().Any(s => Forging.IsPiece(s.Id)), Pump, "halbfertiges Stück eingesteckt");
                Assert.Equal(1, server.SmithPieceCount, "der Server merkt sich das angefangene Stück");
                Thread.Sleep(100);
            }

            // Nach dem Neustart: wieder heiß machen, auflegen und fertig schmieden
            using (var server = new GameServer(Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                int SlotOf(ushort id) => Array.FindIndex(a.Inventory.Snapshot(), s => s.Id == id);
                Assert.Eventually(() => a.World.HasChunk(anvil.Chunk) && a.Inventory.Snapshot().Any(s => Forging.IsPiece(s.Id)), Pump, "Welt und Stück da");
                Assert.Equal(1, server.SmithPieceCount, "Stück nach dem Neustart noch bekannt");
                server.SetFireTemperatureForTest(forge, 1300);
                a.UseBlock(forge);
                Assert.Eventually(() => a.Container?.Kind == ContainerKind.Forge, Pump, "Esse offen");
                a.ClickSlot(SlotArea.Inventory, Array.FindIndex(a.Inventory.Snapshot(), s => Forging.IsPiece(s.Id)), 2);
                Assert.Eventually(() => Heat.Of(a.Container!.Slots[ContainerRules.ForgeHeatSlot]) > 800, Pump, "Stück glüht wieder", timeoutMs: 30000);
                a.ClickSlot(SlotArea.Container, ContainerRules.ForgeHeatSlot, 2);
                Assert.Eventually(() => a.Inventory.Snapshot().Any(s => Forging.IsPiece(s.Id)), Pump, "Stück zurück");
                a.CloseInventory();
                a.SelectSlot(Array.FindIndex(a.Inventory.Snapshot(), s => Forging.IsPiece(s.Id)));
                Pump();
                a.UseBlock(anvil);
                Assert.Eventually(() => a.PieceOn(anvil) is not null && Hot(a, anvil), Pump, "wieder auf dem Amboss");
                Assert.True(a.PieceOn(anvil)!.Voxels.SequenceEqual(expected.Voxels) && a.PieceOn(anvil)!.Recipe == recipe.Id, "derselbe Stand wie vor dem Neustart");
                var rest = SmithSolver.Plan(a.PieceOn(anvil)!);
                Assert.True(rest.Count > 0 && rest.All(m => !m.AddIngot), "Rest ohne Nachlegen");
                a.SelectSlot(SlotOf(hammer));
                Pump();
                foreach (var m in rest) a.SmithMove(anvil, m);
                // Ohne Stock für den Stiel bleibt das fertige Stück auf dem Amboss, auch wenn man danach greift; mit Stock kommt es herunter
                Assert.Eventually(() => a.Anvils.TryGetValue(anvil, out var v) && v.Item.Id == mattock, Pump, "Kupferkeilhaue geschmiedet, ohne Stiel liegt sie noch da");
                a.UseBlock(anvil);
                Thread.Sleep(300);
                Pump();
                Assert.True(a.Inventory.CountOf(mattock) == 0 && server.LooseItemCount(mattock) == 0 && a.Anvils[anvil].Item.Id == mattock, "ohne Stock geht nichts verloren");
                Give(a, ItemIds.Stick, 2);
                Assert.Eventually(() => a.Inventory.CountOf(ItemIds.Stick) == 2, Pump, "zwei Stöcke");
                a.UseBlock(anvil);
                Assert.Eventually(() => a.Inventory.CountOf(mattock) == 1 && a.Inventory.CountOf(ItemIds.Stick) == 1 && !a.Anvils.ContainsKey(anvil) && a.Smith is null, Pump,
                    "mit Stiel im Gepäck, ein Stock verbraucht");
                Assert.True(!a.Inventory.Snapshot().Any(s => Forging.IsPiece(s.Id)) && server.SmithPieceCount == 0, "das Stück ist aufgebraucht");
            }
        }
        finally { Cleanup(dir); }
    }

    /// <summary>Ist das Stück auf dem Amboss heiß genug zum Schmieden (wie der Spieler es sieht)?</summary>
    private static bool Hot(GameClient a, BlockPos anvil) =>
        a.Anvils.TryGetValue(anvil, out var v) && Forging.SmithMetal(v.Item.Id) is { } m && Heat.Of(v.Item) >= Forging.WorkableFrom(m);

    private static string TempDir() => Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);

    private static void Cleanup(string dir)
    {
        try { Directory.Delete(dir, recursive: true); } catch { /* egal */ }
    }

    private static ServerOptions Options(string dir) => new()
    {
        WorldDirectory = dir, WorldName = "Testwelt", Seed = 4711, Port = 0, BindAddress = IPAddress.Loopback,
        ViewDistance = 2, Admins = ["Anna"], SpawnCreatures = false, QuickIgnite = true, FireSpeed = 10,
    };

    private static void Give(GameClient a, ushort id, int count) => a.SendChat($"/gib {ItemRegistry.Get(id).Key} {count}");

    private static IEnumerable<BlockPos> FreeSpots(ChunkMap world, BlockPos feet)
    {
        for (int r = 2; r <= 3; r++)
        for (int dz = -r; dz <= r; dz++)
        for (int dx = -r; dx <= r; dx++)
        {
            if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dz)) != r || (dx + dz) % 2 != 0) continue;
            for (int dy = -2; dy <= 2; dy++)
            {
                var p = feet.Offset(dx, dy, dz);
                if (world.GetBlock(p) == BlockIds.Air && world.GetBlock(p.Offset(0, 1, 0)) == BlockIds.Air
                    && BlockRegistry.IsOpaque(world.GetBlock(p.Offset(0, -1, 0))))
                {
                    yield return p;
                    break;
                }
            }
        }
    }
}
