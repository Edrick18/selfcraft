using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Moderne, Gruppe „Ausrüstung“: Erzscanner, Stirnlampe, Betten, Fernwaffen und Heilmittel für Strom und Moderne.</summary>
public static partial class OutfitTests
{
    private sealed class Rock : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = new();
        public ushort Fill = BlockIds.Stone;
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z), Fill);
        public bool IsLoaded(int x, int y, int z) => true;
    }

    // ---------------- Erzscanner ----------------

    private static readonly Vec3d Eye = new(0.5, 60.6, 0.5), North = new(0, 0, -1), East = new(1, 0, 0), Down = new(0, -1, 0);

    /// <summary>Golderz der Gruppe „Glas und Gold“; der Quarzgang ist die Kennung davor.</summary>
    private const ushort GoldVein = Glazing.GoldVein, QuartzVein = Glazing.QuartzVein;

    private static List<OreDot> Ping(Vec3d look, params (int X, int Y, int Z, ushort Id)[] ores)
    {
        var rock = new Rock();
        foreach (var (x, y, z, id) in ores) rock.Map[new BlockPos(x, y, z)] = id;
        return OreScan.Scan(rock, Eye, look);
    }

    [Test]
    public static void EveryOreShowsItsOwnDotAndDeadRockNone()
    {
        var ores = new List<(ushort Id, string Name)>();
        for (int kind = 0; kind < Ores.Kinds; kind++)
            foreach (var grade in Enum.GetValues<OreGrade>()) ores.Add((Ores.Block(kind, grade), OreScan.Kinds[kind].Name));
        ores.AddRange([(BlockIds.CoalOre, "Kohle"), (BlockIds.SaltpeterOre, "Salpeter"), (BlockIds.PhosphoriteOre, "Phosphorit"), (GoldVein, "Gold"), (Larder.RockSalt, "Salz")]);
        foreach (var grade in Enum.GetValues<OreGrade>())
            ores.AddRange([(Minerals.Block(OreVariant.Malachite, grade), "Kupfer"), (Minerals.Block(OreVariant.Limonite, grade), "Eisen"), (Minerals.Block(OreVariant.Magnetite, grade), "Eisen"),
                (Ores.Block(Ores.Lead, grade), "Blei"), (Minerals.Block(OreVariant.Cerussite, grade), "Blei"), (Ores.Block(Ores.Pyrite, grade), "Schwefel")]);
        ores.AddRange([(Minerals.ZincOre, "Zink"), (Minerals.BismuthOre, "Wismut"), (Minerals.LigniteOre, "Kohle"), (Minerals.AnthraciteOre, "Kohle"), (Minerals.ChromiteOre, "Chrom"), (Minerals.SulfurCrust, "Schwefel")]);
        ores.AddRange([(Selfcraft.Core.Content.OreIds.SilverQuartz, "Silber"), (Selfcraft.Core.Content.OreIds.SilverGalena, "Silber"), (Selfcraft.Core.Content.OreIds.NickelOre, "Nickel")]); // Paket Erze
        foreach (ushort graded in Selfcraft.Core.Content.GradedOres.All) // jede Güte ist dasselbe Erz
            if (ores.FirstOrDefault(o => o.Id == Selfcraft.Core.Content.GradedOres.BaseOf(graded)).Name is { } name) ores.Add((graded, name));
        foreach (var (id, name) in ores)
        {
            var dots = Ping(North, (0, 60, -5, id));
            Assert.Equal(1, dots.Count, $"{name} ({id}): ein Leuchtpunkt");
            Assert.Equal(name, OreScan.Kinds[dots[0].Kind].Name, $"Block {id}: das richtige Erz");
        }
        // alles, was im Boden steckt und wie ein Erz heißt, kennt der Scanner; tauber Fels bleibt dunkel
        foreach (var def in BlockRegistry.All)
            Assert.Equal(ores.Any(o => o.Id == def.Id), OreScan.KindOf(def.Id) >= 0, $"{def.Name} ({def.Id}): Erz oder nicht");
        foreach (ushort dead in new[] { BlockIds.Air, BlockIds.Stone, BlockIds.Granite, QuartzVein })
            Assert.Equal(0, Ping(North, (0, 60, -5, dead)).Count, $"Block {dead}: kein Punkt");
        Assert.Equal(OreScan.Kinds.Length, OreScan.Kinds.Select(k => k.Rgb).Distinct().Count(), "jedes Erz hat seine Farbe");
        Assert.Equal(OreScan.Kinds.Length, OreScan.Kinds.Select(k => k.Name).Distinct().Count(), "und seinen Namen");
    }

    [Test]
    public static void DotsPointRoughlyThereAndNeverTellTheHeight()
    {
        // Norden ist Sektor 0, im Uhrzeigersinn weiter; ein Ring sind zwei Blöcke
        foreach (var (look, x, z, sector) in new[] { (North, 0, -7, 0), (East, 7, 0, 6), (new Vec3d(0, 0, 1), 0, 7, 12), (new Vec3d(-1, 0, 0), -7, 0, 18), (new Vec3d(1, 0, -1), 5, -5, 3) })
        {
            var dot = Ping(look, (x, 60, z, BlockIds.CopperOre)).Single();
            Assert.Equal(sector, (int)dot.Sector, $"Erz bei {x} | {z}: Himmelsrichtung");
            Assert.Equal((int)(System.Math.Sqrt(x * x + z * z) / OreScan.RingBlocks), (int)dot.Ring, $"Erz bei {x} | {z}: Entfernung");
        }
        // verschieden hoch, dieselbe Stelle auf dem Schirm; das tiefe leuchtet schwächer
        var level = Ping(North, (0, 60, -9, BlockIds.IronOre)).Single();
        var deep = Ping(new Vec3d(0, -1, -1), (0, 49, -9, BlockIds.IronOre)).Single();
        Assert.True(level.Sector == deep.Sector && level.Ring == deep.Ring && deep.Strength < level.Strength, $"tiefer liegendes ist schwächer ({deep.Strength} gegen {level.Strength})");
        Assert.True(Ping(North, (0, 60, -2, BlockIds.IronOre)).Single().Strength > Ping(North, (0, 60, -15, BlockIds.IronOre)).Single().Strength, "fernes auch");
        // ein Nest aus gleichem Erz ist ein Punkt, kein Lageplan
        Assert.Equal(1, Ping(North, (0, 60, -8, BlockIds.TinOre), (0, 61, -8, BlockIds.TinOre), (0, 62, -9, BlockIds.TinOre), (0, 59, -9, BlockIds.TinOre)).Count, "ein Nest gibt einen Punkt");
        Assert.Equal(2, Ping(North, (0, 60, -8, BlockIds.TinOre), (0, 61, -8, BlockIds.CoalOre)).Count, "verschiedene Erze bleiben verschiedene Punkte");
    }

    [Test]
    public static void NothingBeyondRangeOrBehindTheBack()
    {
        Assert.Equal(1, Ping(North, (0, 60, -OreScan.Range + 1, BlockIds.CopperOre)).Count, "gerade noch in Reichweite");
        Assert.Equal(0, Ping(North, (0, 60, -OreScan.Range - 1, BlockIds.CopperOre)).Count, "einen Block zu weit");
        Assert.Equal(0, Ping(Down, (0, 60 - OreScan.Range - 1, 0, BlockIds.CopperOre)).Count, "zu tief");
        Assert.Equal(1, Ping(Down, (0, 60 - OreScan.Range + 1, 0, BlockIds.CopperOre)).Count, "senkrecht unter den Füßen");
        Assert.Equal(0, Ping(North, (0, 60, 6, BlockIds.CopperOre)).Count, "hinter dem Rücken");
        Assert.Equal(0, Ping(North, (9, 60, 0, BlockIds.CopperOre)).Count, "quer zur Blickrichtung");
        // ein Fels ganz aus Erz: kein Punkt außerhalb des Schirms
        var all = OreScan.Scan(new Rock { Fill = BlockIds.CoalOre }, Eye, North);
        Assert.True(all.Count > 0 && all.All(d => d.Ring < OreScan.Rings && d.Sector < OreScan.Sectors && d.Strength is >= 1 and <= OreScan.MaxStrength), "jeder Punkt liegt auf dem Schirm");
        Assert.True(all.Count <= OreScan.Rings * OreScan.Sectors, $"höchstens ein Punkt je Feld ({all.Count})");
        Assert.Equal(0, OreScan.Scan(new Rock { Fill = BlockIds.CoalOre }, Eye, new Vec3d(0, 0, 0)).Count, "ohne Richtung nichts");
    }

    /// <summary>Ein Ping sieht 33³ Blöcke in einem Takt nach; das darf den Takt (50 ms) nicht sprengen. Gemessen in einer echten Welt aus Chunks.</summary>
    [Test]
    public static void OnePingFitsIntoATick()
    {
        var world = new ChunkMap();
        var generator = new Core.Gen.TerrainGenerator(4711);
        var at = new Vec3d(8.5, 40.6, 8.5);
        for (int cx = -2; cx <= 2; cx++)
        for (int cz = -2; cz <= 2; cz++)
        for (int cy = 0; cy <= 4; cy++) world.PutChunk(generator.Generate(new ChunkPos(cx, cy, cz)));
        for (int i = 0; i < 20; i++) OreScan.Scan(world, at, North); // warmlaufen
        var times = new List<double>();
        for (int i = 0; i < 40; i++)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            OreScan.Scan(world, at, i % 2 == 0 ? North : Down);
            times.Add(sw.Elapsed.TotalMilliseconds);
        }
        times.Sort();
        Console.WriteLine($"Ein Ping: im Mittel {times.Average():0.00} ms, längster {times[^1]:0.00} ms");
        Assert.True(times[times.Count / 2] < 15, $"ein Ping dauert {times[times.Count / 2]:0.00} ms");
    }
}
