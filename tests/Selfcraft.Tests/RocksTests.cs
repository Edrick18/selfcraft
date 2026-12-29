using System.Collections.Concurrent;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Maps;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Gestein: die Schichtfolge der fünf Großräume bis zum Grundfels, die zwölf Gesteine und was aus ihnen auf dem Boden liegt.</summary>
public static class RocksTests
{
    private const int S = WorldConstants.ChunkSize, C = WorldConstants.WorldCenter, Sea = WorldConstants.SeaLevel;
    private static readonly long[] Seeds = [4711, 777, 20261224];

    /// <summary>Land ohne Bauwerke: Was hier steht, hat allein das Gelände gemacht.</summary>
    private static TerrainGenerator Wild(long seed) => new(seed) { StructureDefs = [], StoneBeds = false }; // die Linsen aus Travertin, Tuff und Schieferton prüfen StoneDecoTests und MoreRocksTests

    private static string Name(ushort id) => BlockRegistry.Get(id).Name;

    private static bool IsBasement(ushort id) => id is BlockIds.Granite or Rocks.Gneiss;

    private static bool IsLayered(ushort id) => id is BlockIds.Sandstone or BlockIds.Limestone or BlockIds.Slate or Rocks.Chalk or Rocks.Claystone or Rocks.Conglomerate;

    /// <summary>Säulen mitten in einem Großraum, gewöhnliches Land unter dem Bergkern: Gestein von vier Blöcken unter dem Boden abwärts.</summary>
    private static readonly Lazy<Dictionary<GeoProvince, List<ushort[]>>> Columns = new(() =>
    {
        var all = new ConcurrentBag<(GeoProvince, ushort[])>();
        foreach (long seed in Seeds)
        {
            var gen = Wild(seed);
            Parallel.For(0, 60 * 60, i =>
            {
                int x = C - 9000 + i % 60 * 300, z = C - 9000 + i / 60 * 300;
                var (kind, weight, _) = gen.GeologyAt(x, z);
                var g = gen.GroundAt(x, z);
                if (weight < 0.95 || g.Height < Sea || g.Height > Sea + 25 || gen.LandformAt(x, z).Weight > 0) return;
                all.Add((kind, [.. Enumerable.Range(4, g.Height - 8).Select(d => gen.HostRock(x, g.Height - d, z))]));
            });
        }
        return all.GroupBy(a => a.Item1).ToDictionary(g => g.Key, g => g.Select(a => a.Item2).ToList());
    });

    /// <summary>Anteil der Gesteine, auf die <paramref name="what"/> zutrifft, zwischen zwei Tiefen unter dem Boden.</summary>
    private static double Share(GeoProvince kind, int from, int to, Func<ushort, bool> what)
    {
        var ids = Columns.Value[kind].SelectMany(c => c.Skip(from - 4).Take(to - from)).ToList();
        return ids.Count(what) / (double)ids.Count;
    }

    [Test]
    public static void EachRegionHasItsOwnOrderDownToTheBottom()
    {
        foreach (var kind in Enum.GetValues<GeoProvince>()) Assert.True(Columns.Value[kind].Count > 60, $"{kind}: {Columns.Value[kind].Count} Säulen");
        foreach (var (kind, columns) in Columns.Value)
            Console.WriteLine($"    {kind}, 4 bis 20 Blöcke tief: " + string.Join(", ", columns.SelectMany(c => c.Take(16)).GroupBy(r => r).OrderByDescending(g => g.Count()).Select(g => $"{Name(g.Key)} {g.Count() / 16.0 / columns.Count:P0}")));
        void Is(string what, double share, double least) => Assert.True(share >= least, $"{what}: {share:P0}, soll mindestens {least:P0}");
        Is("Tafel oben Schichten", Share(GeoProvince.Platform, 4, 18, IsLayered), 0.9);
        Is("Tafel tief Gneis und Granit", Share(GeoProvince.Platform, 65, 95, IsBasement), 0.75);
        Is("Schild oben Granit und Gneis", Share(GeoProvince.Shield, 4, 20, IsBasement), 0.9);
        Is("Schild tief Granit und Gneis", Share(GeoProvince.Shield, 40, 95, IsBasement), 0.75);
        Is("Becken bis weit hinab Schichten", Share(GeoProvince.Basin, 4, 50, IsLayered), 0.9);
        Is("Faltengürtel Schiefer und Marmor", Share(GeoProvince.Fold, 4, 30, id => id is BlockIds.Slate or Rocks.Marble or BlockIds.Limestone), 0.85);
        Is("Vulkanland oben Basalt", Share(GeoProvince.Volcanic, 4, 14, id => id == BlockIds.Basalt), 0.6);
        Is("Vulkanland darunter Andesit und Basalt", Share(GeoProvince.Volcanic, 25, 50, id => id is BlockIds.Basalt or Rocks.Andesite), 0.7);
        Assert.True(Share(GeoProvince.Volcanic, 25, 50, id => id == Rocks.Andesite) > Share(GeoProvince.Volcanic, 4, 14, id => id == Rocks.Andesite) + 0.2, "Andesit liegt unter dem Basalt");
        // Lexikon: bis hierhin reicht im Mittel, was auf dem Grundgebirge liegt
        foreach (var kind in new[] { GeoProvince.Platform, GeoProvince.Basin })
        {
            int told = TerrainGenerator.BasementDepth(kind);
            var first = Columns.Value[kind].Select(c => Array.FindIndex(c, IsBasement)).Select(d => d < 0 ? 999 : d + 4).Order().ToList();
            int middle = first[first.Count / 2];
            Console.WriteLine($"    {kind}: Grundgebirge in der Mitte bei {middle} (10 % {first[first.Count / 10]}, 90 % {first[first.Count * 9 / 10]}), das Lexikon sagt {told}");
            Assert.True(Math.Abs(middle - told) <= 12, $"{kind}: das Lexikon nennt {told} Blöcke, die Mitte liegt bei {middle}");
        }
        Assert.Equal(0, TerrainGenerator.BasementDepth(GeoProvince.Shield), "im Schild liegt nichts darüber");
    }

    [Test]
    public static void DiggingDownKeepsShowingSomethingNew()
    {
        foreach (var (kind, columns) in Columns.Value)
        {
            double meters = 0, runs = 0, kinds = 0, longest = 0;
            foreach (var c in columns)
            {
                int run = 1, most = 1;
                for (int i = 1; i < c.Length; i++)
                {
                    run = c[i] == c[i - 1] ? run + 1 : 1;
                    most = Math.Max(most, run);
                    if (run == 1) runs++;
                }
                meters += c.Length;
                kinds += c.Distinct().Count();
                longest += most;
            }
            double each = meters / runs;
            Console.WriteLine($"    {kind}: alle {each:0.0} Blöcke ein anderes Gestein, {kinds / columns.Count:0.0} Gesteine je Säule, längste Strecke im Mittel {longest / columns.Count:0}");
            Assert.True(each is > 3 and < 15, $"{kind}: alle {each:0.0} Blöcke etwas Neues");
            Assert.True(kinds / columns.Count >= 2.5 && longest / columns.Count <= 30, $"{kind}: {kinds / columns.Count:0.0} Gesteine, längste Strecke {longest / columns.Count:0}");
        }
    }

    [Test]
    public static void NamelessStoneIsGoneFromNature()
    {
        foreach (long seed in Seeds.Take(2))
        {
            var gen = Wild(seed);
            var seen = new ConcurrentDictionary<ushort, int>();
            Parallel.For(0, 49, i =>
            {
                for (int y = 0; y < 5; y++)
                {
                    var chunk = gen.Generate(new ChunkPos((C >> 5) + (i % 7 - 3) * 23, y, (C >> 5) + (i / 7 - 3) * 23));
                    for (int k = 0; k < S * S * S; k++) seen.AddOrUpdate(chunk.Get(k % S, k / S / S, k / S % S), 1, (_, n) => n + 1);
                }
            });
            foreach (ushort id in new[] { BlockIds.Stone, BlockIds.LooseStones, BlockIds.ErraticOf(BlockIds.Stone, false), BlockIds.ErraticOf(BlockIds.Stone, true), BlockIds.RubbleOf(BlockIds.Stone) })
                Assert.True(!seen.ContainsKey(id), $"{Name(id)} liegt noch in der Welt ({seen.GetValueOrDefault(id)}, Startzahl {seed})");
            foreach (ushort rock in Rocks.All.Take(Rocks.Grouped).Skip(1)) Assert.True(seen.ContainsKey(rock), $"{Name(rock)} fehlt in der Stichprobe (Startzahl {seed})"); // Linsengesteine: StoneDecoTests
        }
    }

    [Test]
    public static void BordersRunWithoutAJump()
    {
        // Das Gewicht ändert sich stetig, und der Großraum wechselt nur dort, wo es fast null ist
        int borders = 0;
        foreach (long seed in Seeds)
        {
            var gen = Wild(seed);
            for (int line = 0; line < 6; line++)
            {
                var last = gen.GeologyAt(C - 6000, C + line * 1100);
                for (int x = C - 5999; x < C + 6000; x++)
                {
                    var here = gen.GeologyAt(x, C + line * 1100);
                    Assert.True(Math.Abs(here.Weight - last.Weight) < 0.03, $"Gewicht springt bei {x}: {last.Weight:0.000} auf {here.Weight:0.000} ({seed})");
                    if (here.Kind != last.Kind)
                    {
                        borders++;
                        Assert.True(here.Weight < 0.01 && last.Weight < 0.01, $"Grenze bei {x} mitten im Großraum ({seed})");
                    }
                    last = here;
                }
            }
        }
        Assert.True(borders > 40, $"{borders} Grenzen gesehen");
    }

    [Test]
    public static void BordersLeanAndInterlock()
    {
        // Quer über eine Grenze: Je Höhe steht der erste Block des Nachbarn an einer anderen Stelle, und Zungen greifen ineinander
        int seen = 0, flat = 0;
        foreach (long seed in Seeds)
        for (int line = 0; line < 30; line++)
        {
            var gen = Wild(seed);
            int z = C - 6000 + line * 400;
            for (int x = C - 6000; x < C + 6000; x += 16)
            {
                var a = gen.GeologyAt(x, z);
                var b = gen.GeologyAt(x + 16, z);
                if (a.Kind == b.Kind || !(a.Kind is GeoProvince.Shield && b.Kind is GeoProvince.Platform or GeoProvince.Basin || b.Kind is GeoProvince.Shield && a.Kind is GeoProvince.Platform or GeoProvince.Basin)) continue;
                int top = Enumerable.Range(-6, 13).Min(i => gen.SurfaceHeight(x + i * 16, z)) - 6;
                if (top < Sea - 5 || Enumerable.Range(-6, 13).Any(i => gen.LandformAt(x + i * 16, z).Weight > 0 || gen.SurfaceHeight(x + i * 16, z) > Sea + 30)) continue;
                var edge = new List<int>();
                for (int y = top; y > top - 26; y -= 2)
                {
                    var side = Enumerable.Range(-90, 180).Select(d => IsLayered(gen.HostRock(x + d, y, z))).ToArray();
                    bool from = a.Kind != GeoProvince.Shield;
                    edge.Add(Array.FindIndex(side, s => s != from));
                }
                seen++;
                if (edge.Distinct().Count() < 6 || edge.Max() - edge.Min() < 8) flat++;
            }
        }
        Assert.True(seen >= 5 && flat <= seen / 5, $"{flat} von {seen} Grenzen stehen senkrecht");
    }

    [Test]
    public static void BordersAreTheSameInAnyChunkOrder()
    {
        TerrainGenerator one = Wild(777), two = Wild(777);
        var places = new List<ChunkPos>();
        for (int x = C - 6000; x < C + 6000 && places.Count < 60; x += 64)
        {
            if (one.GeologyAt(x, C + 500).Kind == one.GeologyAt(x + 64, C + 500).Kind) continue;
            for (int i = 0; i < 3; i++)
            for (int y = 0; y < 4; y++) places.Add(new ChunkPos((x >> 5) + i, y, C + 500 >> 5));
        }
        Assert.True(places.Count >= 24, $"{places.Count} Chunks an Grenzen");
        var first = places.ToDictionary(p => p, p => one.Generate(p));
        places.Reverse();
        long rock = 0, other = 0;
        string which = "";
        foreach (var p in places)
        {
            var chunk = two.Generate(p);
            Assert.True(first[p].Serialize().AsSpan().SequenceEqual(chunk.Serialize()), $"Chunk {p} hängt von der Reihenfolge ab");
            // und das Wirtsgestein der Lagerstätten ist das Gestein, das wirklich dort liegt
            for (int k = 0; k < S * S * S; k += 97)
            {
                int x = p.X * S + k % S, y = p.Y * S + k / S / S, z = p.Z * S + k / S % S;
                ushort id = chunk.Get(k % S, k / S / S, k / S % S);
                if (!BlockRegistry.IsRock(id) || Selfcraft.Core.Content.OreIds.IsRock(id)) continue; // Paket Ores legt seine Gesteine nachträglich über das Wirtsgestein
                rock++;
                if (one.HostRock(x, y, z) is var host && host == id) continue;
                if (one.RockAt(x, y, z, one.SurfaceHeight(x, z)) == id) continue; // Hülle eines Nests
                if (id is BlockIds.Basalt or Rocks.Andesite && one.SulfurNear(x, z, 0).Any(v => v.Pocket && Math.Abs(v.Y - y) < v.Radius)) continue; // Schlot um einen Fleck Schwefel
                if (one.SurfaceHeight(x, z) is var floor && y > floor && y <= one.WaterLevel(x, z) && one.HostRock(x, floor, z) == id) continue; // Klippe im Meer: aus dem Gestein ihres Grunds
                other++;
                which += $"; {x},{y},{z}: {BlockRegistry.Get(id).Name} statt {BlockRegistry.Get(host).Name}, Boden {one.SurfaceHeight(x, z)}, Wasser {one.WaterLevel(x, z)}";
            }
        }
        Assert.True(rock > 2000 && other == 0, $"{other} von {rock} Blöcken sind nicht das Wirtsgestein{which}");
    }

    /// <summary>Lose Steine und Geröll aus je drei erzeugten Chunks in jedem Großraum, dazu das Gestein, das vier Blöcke unter dem Boden ansteht.</summary>
    private static List<(ushort Id, ushort Want, int X, int Y, int Z)> StonesOnTheGround(long seed)
    {
        const int Chunks = 3;
        var gen = Wild(seed);
        var found = new List<(ushort, ushort, int, int, int)>();
        var left = Enum.GetValues<GeoProvince>().ToHashSet();
        for (int i = 1; i < 20000 && left.Count > 0; i++) // Spirale um die Mitte, bis jeder Großraum an der Reihe war
        {
            double turn = i * 2.4, far = 9 * Math.Sqrt(i);
            int mx = (C >> 5) + (int)(Math.Cos(turn) * far), mz = (C >> 5) + (int)(Math.Sin(turn) * far);
            var here = gen.GeologyAt(mx * S + 16, mz * S + 16);
            if (here.Weight < 0.8 || !left.Contains(here.Kind)) continue;
            var chunks = new List<ChunkPos>();
            for (int k = 0; k < 9 && chunks.Count < Chunks; k++)
            {
                int cx = mx + (k % 3 - 1) * 3, cz = mz + (k / 3 - 1) * 3, h = gen.SurfaceHeight(cx * S + 16, cz * S + 16);
                if (h > Sea + 2 && (h & 31) is >= 7 and <= 24) chunks.Add(new ChunkPos(cx, h >> 5, cz)); // trocken, der Boden mitten im Chunk
            }
            if (chunks.Count < Chunks) continue;
            left.Remove(here.Kind);
            foreach (var at in chunks)
            {
                var chunk = gen.Generate(at);
                for (int ly = 0; ly < S; ly++)
                for (int lz = 0; lz < S; lz++)
                for (int lx = 0; lx < S; lx++)
                {
                    ushort id = chunk.Get(lx, ly, lz);
                    if (!Rocks.IsLoose(id) && !BlockIds.IsRubble(id)) continue;
                    int x = at.X * S + lx, y = at.Y * S + ly, z = at.Z * S + lz, h = gen.SurfaceHeight(x, z);
                    if (y == h + 1 && gen.EntrancesNear(x, z, 40).Count == 0) found.Add((id, gen.HostRock(x, h - 4, z), x, y, z)); // nicht in oder vor einer Höhle
                }
            }
        }
        Assert.True(left.Count == 0, $"{seed}: keine Stelle in {string.Join(", ", left)}");
        return found;
    }

    [Test]
    public static void LooseStonesComeFromTheRockBelow()
    {
        var parts = new List<(ushort Id, ushort Want, int X, int Y, int Z)>[Seeds.Length];
        Parallel.For(0, Seeds.Length, i => parts[i] = StonesOnTheGround(Seeds[i]));
        var loose = parts.SelectMany(p => p).Where(s => Rocks.IsLoose(s.Id)).ToList();
        var rubble = parts.SelectMany(p => p).Where(s => BlockIds.IsRubble(s.Id)).ToList();
        foreach (var s in loose.Where(s => !MoreRocks.IsLoose(s.Id))) // die über den Nestern der Erzgesteine kennt HostRock nicht
            Assert.Equal(Rocks.LooseOf(s.Want), s.Id, $"auf {Name(s.Want)} bei {s.X}, {s.Y}, {s.Z}");
        int same = rubble.Count(s => s.Id == BlockIds.RubbleOf(s.Want)), kinds = loose.Select(s => s.Want).Distinct().Count(); // Geröll neben einem Findling ist aus dessen Gestein
        Console.WriteLine($"    {loose.Count} lose Steine, {rubble.Count} Geröll (davon {same} aus dem Fels darunter) auf {kinds} Gesteinen");
        Assert.True(loose.Count > 250 && rubble.Count > 10 && same > rubble.Count * 0.75 && kinds >= 9, $"{loose.Count} lose Steine, {rubble.Count} Geröll auf {kinds} Gesteinen");
    }

    // ---------------- Die zwölf Gesteine ----------------

    [Test]
    public static void EveryRockHasWallsSlabsAndShapes()
    {
        Assert.Equal(Rocks.Count, Rocks.All.Length, "zwölf Gesteine");
        Assert.True(Rocks.All.Concat(MoreRocks.All).ToHashSet().SetEquals(BlockRegistry.StainedRocks) && BlockRegistry.StainedRocks.Length == BlockRegistry.StainedRockTiles.Length, "fleckig, bemoost und verwittert gibt es alle");
        Assert.True(BlockRegistry.All.Where(d => BlockRegistry.IsRock(d.Id) && !Selfcraft.Core.Content.OreIds.IsRock(d.Id)).Select(d => d.Id).ToHashSet().SetEquals([.. Rocks.All, MoreRocks.Shale, MoreRocks.Scoria]), "die Liste nennt jedes Gestein"); // die Gesteine der Erze: MoreRocksTests
        foreach (ushort rock in Rocks.All)
        {
            int i = Array.IndexOf(Rocks.All, rock);
            string name = Name(rock);
            foreach (ushort block in new[] { rock, Masonry.Ashlar(i), Masonry.Polished(i) })
            {
                Assert.True(Chiseled.Materials.Contains(block) && Chiseled.Is(Chiseled.Of(block)) && Chiseled.MaterialOf(Chiseled.Of(block)) == block, $"{Name(block)}: lässt sich meißeln");
                Assert.True(ItemCatalog.Listed.Any(d => d.Id == block) && ItemCatalog.Source(block).Length > 0 && Lexicon.HelpFor(block).Length > 0, $"{Name(block)}: im Lexikon");
            }
            foreach (ushort block in new[] { Masonry.Ashlar(i), Masonry.Polished(i) })
            {
                // poliert aus dem Fels, die Quader aus polierten Halbblöcken desselben Gesteins (wie in Vintage Story)
                ushort from = block == Masonry.Ashlar(i) ? Shapes.Slab(Array.FindIndex(Shapes.Materials, m => m.Block == Masonry.Polished(i))) : rock;
                Assert.True(Recipes.All.Any(r => r.Output.Id == block && r.Inputs.Contains(from)), $"{Name(block)}: Rezept aus {name}");
                Assert.True(Shapes.Materials.Any(m => m.Block == block), $"{Name(block)}: Treppe und Halbblock");
            }
            var def = BlockRegistry.Get(rock);
            Assert.True(def.NeedsTool && def.MinTier == BlockRegistry.RockTier && def.Material == BlockMaterial.Stone && def.Hardness is >= 1.2f and <= 2.7f, $"{name}: Abbau wie jeder Fels");
            Assert.True(MapPalette.BaseColor(rock) != 0 && MapGround.KindOf(rock) == MapGround.KindOf(BlockIds.Granite), $"{name}: auf der Karte Fels");
            foreach (ushort world in new[] { Rocks.LooseOf(rock), BlockIds.RubbleOf(rock), BlockIds.ErraticOf(rock, false), BlockIds.ErraticOf(rock, true) })
            {
                Assert.True(Name(world).Length > 4 && !ItemCatalog.Listed.Any(d => d.Id == world), $"{Name(world)}: nur in der Welt");
                Assert.Equal(BlockIds.IsErratic(world) ? rock : ItemIds.StoneChunk, Lexicon.ItemFor(world), $"{Name(world)}: Hilfe zum Blickziel");
            }
        }
    }

    [Test]
    public static void RocksLookDifferent()
    {
        // jedes Gestein in eigener Farbe: Marmor und Kreide liegen am nächsten beieinander
        var color = Rocks.All.ToDictionary(r => r, r => TextureAtlas.AverageColor(BlockRegistry.Get(r).TileSide));
        foreach (ushort a in Rocks.All)
        foreach (ushort b in Rocks.All)
        {
            if (a >= b) continue;
            var (p, q) = (color[a], color[b]);
            double far = Math.Sqrt(Math.Pow(p.R - q.R, 2) + Math.Pow(p.G - q.G, 2) + Math.Pow(p.B - q.B, 2));
            Assert.True(far > 9, $"{Name(a)} {p} und {Name(b)} {q} sehen gleich aus ({far:0})");
        }
        foreach (ushort rock in Rocks.All.Skip(Rocks.Old))
        {
            int tile = BlockRegistry.Get(rock).TileSide, i = Array.IndexOf(BlockRegistry.StainedRocks, rock);
            int[] own = [.. Enumerable.Range(0, 3).Select(v => TextureAtlas.VariantTile(tile, v)), BlockRegistry.StainTile(i), .. Enumerable.Range(0, 3).SelectMany(v => (int[])[BlockRegistry.WeatheredTile(i, v),
                TextureAtlas.VariantTile(BlockRegistry.MossTile(i, true), v), TextureAtlas.VariantTile(BlockRegistry.MossTile(i, false), v)])];
            Assert.True(own.Distinct().Count() == 13 && own.All(t => t >= 0 && t < BlockRegistry.TileCount), $"{Name(rock)}: dreizehn eigene Kacheln");
            foreach (int t in own)
                for (int k = 0; k < 1024; k++) Assert.True(TextureAtlas.PixelHi(t, k % 32, k / 32).A > 0, $"{Name(rock)}: Loch in Kachel {t}");
            // körnig, aber ohne einzelne grelle Punkte
            var light = Enumerable.Range(0, 1024).Select(k => TextureAtlas.PixelHi(tile, k % 32, k / 32)).Select(c => c.R * 0.3 + c.G * 0.59 + c.B * 0.11).ToList();
            double mean = light.Average(), grain = Math.Sqrt(light.Average(l => (l - mean) * (l - mean))) / mean;
            Console.WriteLine($"    {Name(rock)}: Korn {grain:0.00}");
            Assert.True(grain is > 0.03 and < 0.26, $"{Name(rock)}: Korn {grain:0.00}");
        }
    }

    [Test]
    public static void LooseStonesGiveOneChunk()
    {
        var rng = new Random(3);
        foreach (ushort rock in Rocks.All)
        {
            ushort loose = Rocks.LooseOf(rock);
            var old = BlockRegistry.Get(BlockIds.LooseStones);
            var def = BlockRegistry.Get(loose);
            Assert.True(BlockRegistry.IsLoose(loose) && def.Render == old.Render && def.Solid == old.Solid && def.Hardness == old.Hardness && def.NeedsSupport == old.NeedsSupport && def.NeedsTool == old.NeedsTool, $"{def.Name}: wie die alten");
            var got = Enumerable.Range(0, 400).SelectMany(_ => BlockDrops.Roll(loose, null, rng)).ToList();
            Assert.True(got.All(s => s.Id == ItemIds.StoneChunk) && got.Sum(s => s.Count) == 400, $"{def.Name}: je ein Steinbrocken");
            Assert.Equal(rock, Rocks.RockOfLoose(loose), "Gestein zur Kennung");
            var pile = Enumerable.Range(0, 200).SelectMany(_ => BlockDrops.Roll(BlockIds.RubbleOf(rock), null, rng)).ToList();
            Assert.True(pile.Count > 0 && pile.All(s => s.Id == ItemIds.StoneChunk), $"{Name(BlockIds.RubbleOf(rock))}: Steinbrocken");
            Assert.True(Models.Loose(loose, 0).All(b => b.Tile >= 0) && Models.Rubble(BlockIds.RubbleOf(rock), 1).Count > 3, $"{def.Name}: Modelle");
        }
        Assert.True(Rocks.LooseOf(BlockIds.Stone) == BlockIds.LooseStones && Rocks.LooseOf(BlockIds.Dirt) == BlockIds.LooseStones, "aus Stein und ohne Gestein bleiben es die gewöhnlichen");
        Assert.Equal(Rocks.Count, Rocks.All.Select(Rocks.LooseOf).Distinct().Count(), "jedes Gestein hat seine losen Steine");
    }

    [Test]
    public static void ChalkAndMarbleAreLimeToo()
    {
        foreach (ushort rock in Rocks.All)
        {
            bool lime = rock is BlockIds.Limestone or Rocks.Chalk or Rocks.Marble;
            Assert.Equal(lime, Mechanics.IsBlastFlux(rock), $"{Name(rock)}: Zuschlag im Hochofen");
            Assert.Equal(lime, Mechanics.RecipeFor(ContainerKind.Mill, rock)?.Output == ItemIds.Lime, $"{Name(rock)}: Kalk aus der Mühle");
        }
    }
}
