using Selfcraft.Core.Audio;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Trade;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Der weitere Zierat ab Kennung 50000: Gebeine, Strandgut, Laborgerät, Rohre und Tanks, Hausrat, Händlerauslagen; wo er liegt und wie weit er ragt.</summary>
public static class ClutterFindsTests
{
    private const int C = WorldConstants.WorldCenter;

    private static IEnumerable<int> New => Enumerable.Range(Clutter.FirstCount, Clutter.Count - Clutter.FirstCount);

    [Test]
    public static void TheSecondRangeFollowsTheFirst()
    {
        Assert.True(New.Count() >= 100, $"{New.Count()} neue Stücke");
        Assert.Equal((int)BlockIds.ClutterFrom, (int)Clutter.Make(0, false), "das erste Stück");
        Assert.Equal((int)BlockIds.ClutterMoreFrom, (int)Clutter.Make(Clutter.FirstCount, false), "das erste neue Stück");
        foreach (int i in Enumerable.Range(0, Clutter.Count))
            for (int k = 0; k < Clutter.PerPiece; k++)
            {
                ushort id = Clutter.Make(i, k >= 4, k & 3);
                Assert.True(Clutter.Is(id) && Clutter.IndexOf(id) == i && Clutter.IsRepaired(id) == k >= 4 && Clutter.FacingOf(id) == (k & 3), $"{id}: hin und zurück");
                Assert.True(i < Clutter.FirstCount || (i >= Clutter.DepthFirst ? id is >= BlockIds.ClutterDepthFrom and < BlockIds.ClutterDepthEnd : id is >= BlockIds.ClutterMoreFrom and < BlockIds.ClutterMoreEnd), $"{id}: im zweiten oder dritten Bereich");
            }
        Assert.Equal((int)BlockIds.ClutterDepthFrom, (int)Clutter.Make(Clutter.DepthFirst, false), "das erste Stück unter Tage");
        Assert.Equal("mine_cart", Clutter.All[Clutter.DepthFirst].Key, "und zwar die Lore");
        foreach (int last in new[] { Clutter.FirstCount - 1, Clutter.DepthFirst - 1, Clutter.Count - 1 }) Assert.True(!Clutter.Is((ushort)(Clutter.Make(last, true, 3) + 1)), "dahinter ist kein Zierat");
        Assert.True(!Clutter.Is((ushort)(BlockIds.ClutterMoreFrom - 1)) && !Clutter.Is((ushort)(BlockIds.ClutterDepthFrom - 1)), "davor ist kein Zierat");
    }

    /// <summary>Ein großes Stück bleibt in jeder Richtung in seinem Block und den Feldern, die es nennt, bis auf zwei Pixel.</summary>
    [Test]
    public static void BigPiecesStayInTheCellsTheyName()
    {
        var faults = new List<string>();
        foreach (int i in New)
        for (int facing = 0; facing < 4; facing++)
        {
            ushort id = Clutter.Make(i, true, facing);
            var cells = Clutter.ReachOf(id).Append((X: 0, Y: 0, Z: 0)).ToList();
            var m = new MeshData();
            Models.Emit(m, Models.Block(id)!, 0, 0, 0, 1, 0);
            for (int v = 0; v < m.VertexCount; v++)
            {
                float x = m.Positions[v * 3] * 16, y = m.Positions[v * 3 + 1] * 16, z = m.Positions[v * 3 + 2] * 16;
                if (x >= cells.Min(c => c.X) * 16 - 2.05f && x <= cells.Max(c => c.X) * 16 + 18.05f && z >= cells.Min(c => c.Z) * 16 - 2.05f && z <= cells.Max(c => c.Z) * 16 + 18.05f
                    && y >= -1.6f && y <= cells.Max(c => c.Y) * 16 + 18.05f) continue;
                faults.Add($"{Clutter.All[i].Name}, Richtung {facing}: ({x:0.0}, {y:0.0}, {z:0.0})");
                break;
            }
        }
        Assert.True(faults.Count == 0, string.Join("\n", faults));
        Assert.True(New.Count(i => Clutter.All[i].Over.Any) >= 15, "große Stücke");
    }

    /// <summary>In den Ruinen ragen große Stücke nur in Luft über festem Grund, und jedes liegt in einer Ruine, zu der es passt.</summary>
    [Test]
    public static void RuinsLeaveRoomAndHoldWhatSuitsThem()
    {
        var faults = new SortedSet<string>();
        int big = 0, loose = 0;
        foreach (var def in StructureRegistry.All)
        {
            var place = RuinClutter.PlaceOf(def.Key);
            Assert.True(place != ClutterPlace.Ruins, $"{def.Key} ist keinem Ort zugeordnet");
            for (int k = 0; k < 24; k++)
            {
                var gen = new TerrainGenerator(500 + k) { StructureDefs = [def] };
                var blocks = StructurePlan.Create(gen, def, C + 900 + k * 170, C - 700, k % 4).Build().Blocks;
                foreach (var (p, id) in blocks)
                {
                    if (Clutter.PieceOf(id) is not { } piece) continue;
                    if (piece.Spot is ClutterSpot.Floor or ClutterSpot.Lean && Falling.IsLoose(blocks.GetValueOrDefault(p.Offset(0, -1, 0))))
                    {
                        loose++; // Sand und Kies dürfen nicht unter dem Stück wegrutschen
                        foreach (var (sx, sz) in Falling.Sides)
                            if (Enumerable.Range(1, 2).All(d => blocks.TryGetValue(p.Offset(sx, -d, sz), out ushort beside) && !BlockRegistry.IsOpaque(beside))) faults.Add($"{def.Name}: {piece.Name} steht auf rutschendem Grund");
                    }
                    if ((piece.In & place) == 0) faults.Add($"{def.Name}: {piece.Name} passt nicht hierher");
                    foreach (var (x, y, z) in Clutter.ReachOf(id))
                    {
                        var q = p.Offset(x, y, z);
                        big++;
                        if (!blocks.TryGetValue(q, out ushort there) || there != BlockIds.Air) faults.Add($"{def.Name}: {piece.Name} ragt in {(blocks.ContainsKey(q) ? BlockRegistry.Get(there).Name : "Gelände")}");
                        if (y == 0 && !(blocks.TryGetValue(q.Offset(0, -1, 0), out ushort under) && BlockRegistry.IsOpaque(under))) faults.Add($"{def.Name}: {piece.Name} ragt über einen Abgrund");
                    }
                }
            }
        }
        Assert.True(faults.Count == 0, string.Join("\n", faults));
        Assert.True(loose > 20, $"nur {loose} Stücke auf Sand und Kies, der Test sagt nichts aus");
        Assert.True(big > 50, $"nur {big} überragte Felder, der Test sagt nichts aus");
    }

    /// <summary>
    /// Am Meer liegen Walgerippe, Bootswracks und einzelne Stücke, zusammen alles, was an den Strand gehört: auf Sand, morsch, alle Teile gleich hoch, und die
    /// Felder, in die sie ragen, sind geräumt.
    /// </summary>
    [Test]
    public static void BeachesHoldEveryBeachPiece()
    {
        var found = new HashSet<int>();
        var count = new Dictionary<DetailKind, int>();
        int[] wanted = [.. Enumerable.Range(0, Clutter.Count).Where(i => (Clutter.All[i].In & ClutterPlace.Beach) != 0)];
        int worlds = 0;
        foreach (long seed in new[] { 4711L, 1200474843721639755L, 99L, 7L, 12L, 2024L })
        {
            if (wanted.All(found.Contains)) break;
            worlds++;
            var gen = new TerrainGenerator(seed) { MeanTemperature = (_, _) => 10 };
            foreach (var form in gen.DetailsIn(C - 1500, C - 1500, C + 1500, C + 1500))
            {
                if (form.Kind is not (DetailKind.Whale or DetailKind.Shipwreck or DetailKind.Flotsam)) continue;
                count[form.Kind] = count.GetValueOrDefault(form.Kind) + 1;
                var at = form.Blocks.ToDictionary(b => (b.X, b.Y, b.Z), b => b.Id);
                foreach (var b in form.Blocks.Where(b => b.Id != BlockIds.Air))
                {
                    string what = $"{BlockRegistry.Get(b.Id).Name} bei ({b.X}, {b.Y}, {b.Z}), Startzahl {seed}";
                    Assert.True(Clutter.IsBrittle(b.Id) && (Clutter.PieceOf(b.Id)!.In & ClutterPlace.Beach) != 0, $"{what}: gehört nicht an den Strand");
                    Assert.Equal(BlockIds.Sand, gen.TopAt(b.X, b.Z), $"{what}: Boden");
                    Assert.True(b.Y == gen.SurfaceHeight(b.X, b.Z) + 1 && b.Y <= WorldConstants.SeaLevel + 3, $"{what}: Höhe");
                    foreach (var (x, y, z) in Clutter.ReachOf(b.Id)) Assert.True(at.ContainsKey((b.X + x, b.Y + y, b.Z + z)), $"{what}: ein überragtes Feld ist nicht geräumt");
                    found.Add(Clutter.IndexOf(b.Id));
                }
            }
        }
        Console.WriteLine($"    Strandfunde in {worlds} Welten auf je 3 × 3 km: {string.Join(", ", count.Select(c => $"{c.Key} {c.Value}"))}");
        var missing = wanted.Where(i => !found.Contains(i)).Select(i => Clutter.All[i].Name).ToList();
        Assert.True(missing.Count == 0, $"nie am Strand: {string.Join(", ", missing)}");
        Assert.Equal(3, count.Count, "Wale, Wracks und einzelne Stücke");
    }

    /// <summary>In der fertigen Welt steht ein Walgerippe samt geräumten Feldern so da wie in seiner Form, auch über Chunk-Grenzen.</summary>
    [Test]
    public static void AWhaleStandsWholeInTheWorld()
    {
        var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 10 };
        var forms = gen.DetailsIn(C - 1500, C - 1500, C + 1500, C + 1500).Where(f => f.Kind is DetailKind.Whale or DetailKind.Shipwreck).Take(12).ToList();
        Assert.True(forms.Count > 3, $"{forms.Count} große Funde");
        var chunks = new Dictionary<ChunkPos, Chunk>();
        foreach (var form in forms)
        foreach (var b in form.Blocks)
        {
            var pos = new BlockPos(b.X, b.Y, b.Z).Chunk;
            if (!chunks.TryGetValue(pos, out var chunk)) chunks[pos] = chunk = gen.Generate(pos);
            var o = pos.Origin;
            ushort there = chunk.Get(b.X - o.X, b.Y - o.Y, b.Z - o.Z);
            // unter einem überstehenden Knochen darf ein loser Stein liegen, aber nichts Festes
            if (b.Id == BlockIds.Air) Assert.True(!BlockRegistry.IsSolid(there), $"{form.Kind}: {BlockRegistry.Get(there).Name} in einem überragten Feld bei ({b.X}, {b.Y}, {b.Z})");
            else Assert.Equal(b.Id, there, $"{form.Kind} bei ({b.X}, {b.Y}, {b.Z})");
        }
    }

    /// <summary>Jeder Händler zeigt seine Auslagen in jeder Bauart des Lagers, und er verkauft sie auch.</summary>
    [Test]
    public static void EveryTraderShowsAndSellsHisWares()
    {
        var gen = new TerrainGenerator(77);
        var shown = new HashSet<string>();
        foreach (var kind in Enum.GetValues<TraderKind>())
        {
            string[] keys = Clutter.ShownBy(kind);
            Assert.True(keys.Take(2).All(k => k.StartsWith("ware_") && shown.Add(k)), $"{kind}: zwei eigene Auslagen");
            foreach (string key in keys.Take(2))
                Assert.True(TraderLists.Of(kind).Selling.Any(w => w.Item == Clutter.Item(key)), $"{kind} verkauft {key} nicht");
            foreach (var type in Enum.GetValues<CampType>())
            for (int look = 0; look < CampBuilds.Looks; look++)
            for (int turn = 0; turn < 4; turn++)
            {
                var blocks = StructurePlan.Create(gen, CampBuilds.Def(type, kind, look), C + 3000, C + 3000, turn).Build().Blocks;
                foreach (string key in keys)
                {
                    var (at, id) = blocks.FirstOrDefault(b => Clutter.PieceOf(b.Value)?.Key == key);
                    Assert.True(id != 0 && Clutter.IsRepaired(id), $"{type} {look}, {kind}: {key} fehlt");
                    Assert.True(blocks.TryGetValue(at.Offset(0, -1, 0), out ushort under) && BlockRegistry.IsOpaque(under), $"{type} {look}, {kind}: {key} steht auf nichts");
                    foreach (var (x, y, z) in Clutter.ReachOf(id))
                        Assert.True(blocks.TryGetValue(at.Offset(x, y, z), out ushort there) && !BlockRegistry.IsSolid(there), $"{type} {look}, {kind}: {key} hat keinen Platz");
                }
            }
        }
        Assert.Equal(Clutter.All.Count(p => p.Group == ClutterGroup.Wares), shown.Count, "jede Auslage hat ihren Händler");
    }

    [Test]
    public static void ItSoundsLikeWhatItIsMadeOf()
    {
        Assert.Equal(SoundGround.Metal, Sounds.Ground(Clutter.Item("tank_metal")), "Metalltank");
        Assert.Equal(SoundGround.Glass, Sounds.Ground(Clutter.Item("bottles")), "Flaschen");
        Assert.Equal(SoundGround.Cloth, Sounds.Ground(Clutter.Item("cushion_pile")), "Kissen");
        Assert.Equal(SoundGround.Wood, Sounds.Ground(Clutter.Item("crib")), "Krippe");
    }

    /// <summary>Ein großes Stück bleibt in der Hand, wo es in eine Wand stäche, und steht, wo Platz ist; auch der Schraubenschlüssel dreht es nicht in die Wand.</summary>
    [Test]
    public static void BigPiecesNeedRoomToStand()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var g = new BagServerTests.Game(dir);
            g.Fresh();
            int boiler = Clutter.Find("boiler_big");
            var at = g.Feet.Offset(-3, 0, 0);
            g.A.SendMove(g.A.StartPosition, 0, 0); // nach Norden: die Länge liegt von West nach Ost
            var wall = at.Offset(-1, 0, 0);
            g.Server.SetBlocks((wall, BlockIds.Planks));
            g.Wait(() => g.Block(wall) == BlockIds.Planks, "Wand");
            g.Set(0, new ItemStack(Clutter.Item("boiler_big"), 1));
            g.A.SelectSlot(0);
            g.A.RequestPlace(at, 2);
            g.Idle();
            Assert.Equal(1, g.A.Inventory[0].Count, "kein Platz: der Kessel bleibt in der Hand");
            Assert.True(!Clutter.Is(g.Server.BlockForTest(at)), "und steht nicht da");
            g.Server.SetBlocks((wall, BlockIds.Air));
            g.Wait(() => g.Block(wall) == BlockIds.Air, "Wand weg");
            g.A.RequestPlace(at, 2);
            g.Wait(() => Clutter.IndexOf(g.Block(at)) == boiler, "der Kessel steht");
            ushort stands = g.Block(at);
            g.Server.SetBlocks((at.Offset(0, 0, -1), BlockIds.Planks));
            g.Wait(() => g.Block(at.Offset(0, 0, -1)) == BlockIds.Planks, "Wand im Norden");
            g.Set(1, new ItemStack(ToolItems.Wrench, 1));
            g.A.SelectSlot(1);
            g.A.UseBlock(at);
            g.Idle();
            Assert.Equal(stands, g.Block(at), "nicht in die Wand gedreht");
        }
        finally
        {
            MechanicsTests.Cleanup(dir);
        }
    }
}
