using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Content.Forage;
using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Forage: Käse in Keller und Höhle, Larven und Termiten, Bambus, und was die Welt davon neu hinstellt.</summary>
public static class ForageTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    // ---------------- Weltentstehung ----------------

    private static bool IsFind(ushort id) => ForageIds.IsMound(id) || ForageIds.IsRotten(id) || ForageIds.IsShoot(id);

    [Test]
    public static void TheWorldStaysTheSameBesidesTheFinds()
    {
        int rotten = 0, mounds = 0, shoots = 0;
        // gemäßigter Wald, heißes Trockenland, Bambusland
        foreach (var (seed, mean, wanted) in new[] { (4711L, 10.0, 0), (20261438L, 28.0, 1), (99L, 31.0, 2) })
        {
            var with = new TerrainGenerator(seed) { MeanTemperature = (_, _) => mean };
            var without = new TerrainGenerator(seed) { MeanTemperature = (_, _) => mean, Foraging = false };
            var columns = new List<(int X, int Z)>();
            for (int ring = 0; ring <= 30 && columns.Count < 4; ring++)
            for (int cz = -ring; cz <= ring && columns.Count < 4; cz++)
            for (int cx = -ring; cx <= ring && columns.Count < 4; cx++)
            {
                if (System.Math.Max(System.Math.Abs(cx), System.Math.Abs(cz)) != ring) continue;
                if (Likely(with, cx * 3, cz * 3, wanted) && Finds(with, cx * 3, cz * 3, wanted)) columns.Add((cx * 3, cz * 3));
            }
            Assert.True(columns.Count >= 2, $"Seed {seed}, {mean} °C: nur {columns.Count} Säulen mit Fund {wanted}");
            foreach (var (cx, cz) in columns)
                for (int cy = 0; cy < WorldConstants.ChunkColumnHeight; cy++)
                {
                    var pos = new ChunkPos(cx, cy, cz);
                    var a = with.Generate(pos);
                    var b = without.Generate(pos);
                    for (int y = 0; y < WorldConstants.ChunkSize; y++)
                    for (int z = 0; z < WorldConstants.ChunkSize; z++)
                    for (int x = 0; x < WorldConstants.ChunkSize; x++)
                    {
                        ushort now = a.Get(x, y, z), was = b.Get(x, y, z);
                        if (now == was) continue;
                        Assert.True(IsFind(now) && was is BlockIds.Air or BlockIds.TallGrass or BlockIds.SavannaGrass or BlockIds.DryGrassTuft,
                            $"Seed {seed}, {pos} ({x},{y},{z}): aus {BlockRegistry.Get(was).Name} wurde {BlockRegistry.Get(now).Name}");
                        if (y > 0) Assert.True(BlockRegistry.IsSolid(a.Get(x, y - 1, z)), $"Seed {seed}, {pos} ({x},{y},{z}): {BlockRegistry.Get(now).Name} schwebt");
                        if (ForageIds.IsRotten(now)) rotten++;
                        else if (ForageIds.IsMound(now)) mounds++;
                        else shoots++;
                    }
                }
        }
        Assert.True(rotten > 0 && mounds > 0 && shoots > 0, $"{rotten} morsche Blöcke, {mounds} Hügel, {shoots} Schösslinge");
    }

    /// <summary>Lohnt es, hier zu erzeugen? Wald, Trockenland oder ein Bambushain.</summary>
    private static bool Likely(TerrainGenerator generator, int cx, int cz, int kind)
    {
        int x = cx * 32 + 16, z = cz * 32 + 16, h = generator.GroundAt(x, z).Height;
        return kind switch
        {
            0 => generator.Forest01(x, z) >= 0.6,
            1 => generator.Rain(x, z, h) is >= 66 and <= 96,
            _ => generator.TreesIn(cx * 32, cz * 32, cx * 32 + 31, cz * 32 + 31).Any(t => t.Plan.Kind is TreeKind.GreenBamboo or TreeKind.BrownBamboo),
        };
    }

    /// <summary>Hat die Säule einen Fund dieser Art (0 morsch, 1 Hügel, 2 Schössling)? Gesehen wird nur um die Oberfläche.</summary>
    private static bool Finds(TerrainGenerator generator, int cx, int cz, int kind)
    {
        int ground = generator.GroundAt(cx * 32 + 16, cz * 32 + 16).Height >> 5;
        for (int cy = System.Math.Max(0, ground - 1); cy <= System.Math.Min(WorldConstants.ChunkColumnHeight - 1, ground + 1); cy++)
        {
            var chunk = generator.Generate(new ChunkPos(cx, cy, cz));
            for (int y = 0; y < WorldConstants.ChunkSize; y++)
            for (int z = 0; z < WorldConstants.ChunkSize; z++)
            for (int x = 0; x < WorldConstants.ChunkSize; x++)
            {
                ushort id = chunk.Get(x, y, z);
                if (kind == 0 ? ForageIds.IsRotten(id) : kind == 1 ? ForageIds.IsMound(id) : ForageIds.IsShoot(id)) return true;
            }
        }
        return false;
    }

    // ---------------- Erträge und Rezepte ----------------

    [Test]
    public static void RottenWoodAndMoundsGiveInsects()
    {
        var rng = new Random(1);
        int grubs = 0, medium = 0, large = 0;
        for (int i = 0; i < 200; i++)
        {
            grubs += BlockDrops.Roll(ForageIds.RottenLogX, null, rng).Where(s => s.Id == ForageIds.Grubs).Sum(s => s.Count);
            medium += BlockDrops.Roll(ForageIds.Mound(false, false), null, rng).Where(s => s.Id == ForageIds.Termites).Sum(s => s.Count);
            large += BlockDrops.Roll(ForageIds.Mound(true, true), null, rng).Where(s => s.Id == ForageIds.Termites).Sum(s => s.Count);
            Assert.Equal(0, BlockDrops.Roll(ForageIds.Mound(true, true, harvested: true), null, rng).Count, "ein ausgeräumter Hügel gibt nichts");
        }
        Assert.True(grubs is > 520 and < 680 && medium is > 500 and < 700 && large is > 1400 and < 1800, $"Larven {grubs}, mittel {medium}, groß {large} (je 200)");
        Assert.True(!ItemCatalog.Listed.Any(d => ForageIds.IsMound(d.Id) || ForageIds.IsRotten(d.Id)), "Hügel und morsche Stämme stehen nicht in der Liste");
    }

    [Test]
    public static void BambooAndWaxHaveTheirRecipes()
    {
        ushort[] made = [ForageIds.BambooShootFood, ItemIds.Raft, ItemIds.StickRod, ItemIds.BowStave, Shields.Of(null, ShieldSize.Buckler), ForageIds.Conehat,
            ForageIds.LargeConehat, ForageIds.WaxedRawCheese, ItemIds.Cheese];
        var own = ContentPacks.Of(ContentId.Forage).Recipes().ToList();
        foreach (ushort id in made) Assert.True(own.Any(r => r.Output.Id == id), $"Rezept für {ItemRegistry.Get(id).Name}");
        var cut = own.Single(r => r.Output.Id == ItemIds.Cheese);
        Assert.True(cut.Inputs is [ForageIds.WaxedCheese] && cut.Output.Count == 4 && cut.Tool == ToolKind.Knife, "der gewachste Laib wird geschnitten");
        Assert.True(WetRules.RainProtection(ForageIds.Conehat) == 0.85 && WetRules.RainProtection(ForageIds.LargeConehat) == 0.9, "Regen");
        Assert.True(WetRules.RainProtection(ItemIds.Poncho) == 0.9 && WetRules.RainProtection(ItemIds.LinenCape) == 0.8 && WetRules.RainProtection(ItemIds.LinenHood) == 0.5
            && WetRules.RainProtection(ItemIds.LinenShirt) == 0, "Umhang, Poncho und Kapuze halten Regen ab (Vintage Story)");
        Assert.True(Cooking.Value(ForageIds.BlueCheese) is { Satiety: 300 } && Pies.Value(ForageIds.BlueCheese) is not null && Sandwiches.Value(ForageIds.BlueCheese) is not null, "in Topf, Pastete, aufs Brot");
        Assert.Equal(36, Pies.PieExtra([ForageIds.BlueCheese], lid: false), "Nummer in der Pastete: hinter den Obstsorten, sie steht in Spielständen");
    }

    // ---------------- Käse und Hügel auf dem Server ----------------

    private const int Length = 22;

    /// <summary>Ein Gang aus Stein, 3 breit und hoch, am Ende offen; das hintere Ende ist dunkel. Gibt die Stelle für den Behälter zurück.</summary>
    private static BlockPos Tunnel(List<(BlockPos, ushort)> blocks, BlockPos at)
    {
        for (int x = 0; x <= Length; x++)
        for (int y = 0; y < 5; y++)
        for (int z = 0; z < 5; z++)
            blocks.Add((at.Offset(x, y, z), x == 0 || y is 0 or 4 || z is 0 or 4 ? BlockIds.Stone : BlockIds.Air));
        var store = at.Offset(1, 1, 2);
        blocks.Add((store, BlockIds.Vessel));
        return store;
    }

    [Test]
    public static void WaxedCheeseRipensInTheCellarAndFreshCheeseMoldsInTheCave()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var blocks = new List<(BlockPos, ushort)>();
        // Keller: 3 × 3 × 3 innen, ringsum Stein
        var origin = g.Feet.Offset(-10, 14, -10);
        for (int x = 0; x < 5; x++)
        for (int y = 0; y < 5; y++)
        for (int z = 0; z < 5; z++)
            blocks.Add((origin.Offset(x, y, z), x is 0 or 4 || y is 0 or 4 || z is 0 or 4 ? BlockIds.Stone : BlockIds.Air));
        var cellar = origin.Offset(2, 1, 2);
        blocks.Add((cellar, BlockIds.Vessel));
        var cave = Tunnel(blocks, g.Feet.Offset(-10, 24, 4));
        blocks.Add((cave.Offset(1, 0, 0), BlockIds.Torch)); // eine Fackel daneben stört den Schimmel nicht (Vintage Story zählt nur das Tageslicht)
        var outside = g.Feet.Offset(3, 0, 0);
        blocks.Add((outside, BlockIds.Vessel));
        g.Server.AirTemperatureForTest = 20; // zu warm für den Schimmel
        g.Server.SetBlocks([.. blocks]);
        g.Wait(() => g.Block(cave) == BlockIds.Vessel && g.Block(cellar) == BlockIds.Vessel && g.Block(outside) == BlockIds.Vessel, "aufgebaut");
        g.Server.PutInContainerForTest(cellar, 0, S(ForageIds.WaxedRawCheese, 2));
        g.Server.PutInContainerForTest(cellar, 1, S(ItemIds.CheeseYoung, 2));
        g.Server.PutInContainerForTest(cave, 0, S(ItemIds.CheeseYoung, 4));
        g.Server.PutInContainerForTest(outside, 0, S(ItemIds.CheeseYoung, 4));
        ItemStack In(BlockPos p, int slot) => g.Server.ContainerSlotsForTest(p)![slot];

        g.Server.PassDaysForTest(1);
        g.Wait(() => In(cellar, 0).Data > 0 && In(cellar, 1).Data > 0, "im Keller reift beides");
        Assert.True(In(cave, 0) is { Extra: 0, Data: 0 }, "in der warmen Höhle nichts");

        g.Server.AirTemperatureForTest = 4;
        g.Server.StoreClimateAt(cave);
        g.Server.PassDaysForTest(2);
        g.Wait(() => In(cave, 0).Extra > 0, "in der kalten, dunklen Höhle wächst der Schimmel");
        Assert.True(In(outside, 0) is { Extra: 0, Data: 0 }, "draußen im Licht nicht");

        g.Server.PassDaysForTest(Dairy.RipenMinutes / 1440.0 + 1);
        g.Wait(() => In(cave, 0) is { Id: ForageIds.BlueCheese, Count: 4 } && In(cellar, 0) is { Id: ForageIds.WaxedCheese, Count: 2 }, "Blauschimmel und gewachster Laib");
        g.Wait(() => In(cellar, 1) is { Id: ItemIds.Cheese, Count: 2 }, "daneben reift der gewöhnliche Käse wie immer");
        Assert.True(In(outside, 0) is { Id: ItemIds.CheeseYoung, Extra: 0, Data: 0 }, "draußen bleibt er frisch");
    }

    [Test]
    public static void CuttingAnOldWaxedWheelGivesOldCheese()
    {
        // die Rechnung: halb alt gibt 60 % Rest, ein verderbender Laib bleibt am Verderben, frisch bleibt frisch
        const int now = 100_000;
        double waxed = (8640 + 192) * 60, plain = (4320 + 192) * 60;
        var half = new ItemStack(ForageIds.WaxedCheese, 1, (int)(now + waxed / 2));
        double left = (ForageRules.CarriedStamp(half, ItemIds.Cheese, now, 1) - now) / plain;
        Assert.True(left is > 0.59 and < 0.61, $"Rest {left}");
        var turning = half with { Data = now + 96 * 60 };
        double hours = (ForageRules.CarriedStamp(turning, ItemIds.Cheese, now, 1) - now) / 60.0;
        Assert.True(hours is > 135 and < 138, $"am Verderben noch {hours} h");
        Assert.Equal(0, ForageRules.CarriedStamp(new ItemStack(ForageIds.WaxedCheese, 1), ItemIds.Cheese, now, 1), "frisch");
        Assert.Equal(0, ForageRules.CarriedStamp(half, ItemIds.Cheese, now, 0), "nichts verdirbt");

        // und so am Raster
        using var g = new BagServerTests.Game();
        g.Fresh();
        g.Set(0, S(ForageIds.WaxedCheese, 2));
        g.Set(1, S(ItemIds.FlintKnife));
        g.Wait(() => g.A.Inventory[0].Data > 0, "der Laib hat sein Datum");
        g.Server.PassDaysForTest(100);
        g.Click(0);
        g.A.ClickSlot(SlotArea.Grid, 0, 0);
        g.Wait(() => g.A.Grid[0].Id == ForageIds.WaxedCheese, "im Raster");
        g.Click(1);
        g.A.ClickSlot(SlotArea.Grid, 1, 0);
        g.Wait(() => g.A.Grid[1].Id == ItemIds.FlintKnife, "Messer dazu");
        g.A.ClickSlot(SlotArea.Output, 0, 0);
        g.Wait(() => g.A.Cursor is { Id: ItemIds.Cheese, Count: 4 }, "vier Käse");
        double days = (g.A.Cursor.Data - (double)g.A.Grid[0].Data) / Farming.MinutesPerDay;
        Assert.True(days is > -124 and < -117, $"Käse läuft {-days} Tage vor dem Laib ab (frisch wären es 80)");
    }

    [Test]
    public static void AMoundRegrowsAndTheStandIsSaved()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos mound;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                mound = g.Feet.Offset(2, 0, 0);
                g.Server.AirTemperatureForTest = 25;
                g.Server.SetBlocks((mound, ForageIds.Mound(false, true)));
                g.Wait(() => g.Block(mound) == ForageIds.Mound(false, true), "der Hügel steht");
                g.A.RequestBreak(mound);
                g.Wait(() => g.Block(mound) == ForageIds.Mound(false, true, harvested: true), "ausgeräumt bleibt er stehen");
                g.Wait(() => g.Server.CountForTest(ForageIds.Termites) + g.Lying(ForageIds.Termites).Count > 0, "Termiten");
                g.Server.PassDaysForTest(50);
                g.Idle(2500);
                Assert.Equal(ForageIds.Mound(false, true, harvested: true), g.Block(mound), "nach 50 Tagen noch nicht");
            }
            using (var again = new BagServerTests.Game(dir))
            {
                again.Server.AirTemperatureForTest = 25;
                again.Wait(() => again.Block(mound) == ForageIds.Mound(false, true, harvested: true), "nach dem Laden noch ausgeräumt");
                again.Server.PassDaysForTest(60);
                again.Wait(() => again.Block(mound) == ForageIds.Mound(false, true), "nach zusammen 110 Tagen wieder ganz");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
