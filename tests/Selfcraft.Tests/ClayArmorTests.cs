using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 8, Teil 5: blauer und roter Ton, Rüstung auf drei Plätzen mit eigener Kleidung, Pfanne, kristallisiertes Erz.</summary>
public static class ClayArmorTests
{
    [Test]
    public static void ArmorHasThreeSlotsAndClothingFour()
    {
        Assert.Equal(8, ArmorRules.Slots, "drei Rüstungs- und vier Kleidungsfelder, dazu die Stirnlampe");
        Assert.Equal(7, ArmorRules.ClothingFirst + 4, "vier Kleidungsfelder hinter der Rüstung");
        Assert.Equal(Outfit.HeadlampSlot, ArmorRules.SlotOf(ItemIds.Headlamp), "die Stirnlampe hat ihr eigenes Feld");
        foreach (var m in ToolMaterials.Classic) // Stiefel gibt es nur als alte Gegenstände
        {
            Assert.Equal(0, ArmorRules.SlotOf(Metals.Armor(m, ArmorPiece.Helmet)), "Helm auf den Kopf");
            Assert.Equal(1, ArmorRules.SlotOf(Metals.Armor(m, ArmorPiece.Chest)), "Brustpanzer an den Körper");
            Assert.Equal(2, ArmorRules.SlotOf(Metals.Armor(m, ArmorPiece.Legs)), "Beinschienen an die Beine");
            Assert.Equal(-1, ArmorRules.SlotOf(Metals.Armor(m, ArmorPiece.Boots)), "keine Metallstiefel mehr");
        }
        Assert.Equal(ArmorRules.ClothingFirst + 0, ArmorRules.SlotOf(ItemIds.FurHat), "Fellmütze ins Kleidungsfeld Kopf");
        Assert.Equal(ArmorRules.ClothingFirst + 3, ArmorRules.SlotOf(ItemIds.FurBoots), "Fellstiefel an die Füße");
        Assert.True(!ArmorRules.Fits(0, ItemIds.FurHat) && !ArmorRules.Fits(ArmorRules.ClothingFirst, Metals.Armor(Metal.Iron, ArmorPiece.Helmet)),
            "Kleidung und Rüstung haben getrennte Felder");
        Assert.Equal("Füße", ArmorRules.SlotName(6), "Name des letzten Felds");

        // Rüstung und Kleidung zugleich: Schutz aus der Rüstung, Wärme aus der Kleidung
        var worn = new ItemStack[ArmorRules.Slots];
        for (int i = 0; i < worn.Length; i++) worn[i] = ItemStack.Empty;
        for (int p = 0; p < ArmorRules.ArmorSlots; p++) worn[p] = new ItemStack(Metals.Armor(Metal.Iron, (ArmorPiece)p), 1);
        worn[ArmorRules.ClothingFirst + 0] = new ItemStack(ItemIds.FurHat, 1);
        worn[ArmorRules.ClothingFirst + 1] = new ItemStack(ItemIds.FurCoat, 1);
        worn[ArmorRules.ClothingFirst + 2] = new ItemStack(ItemIds.FurLeggings, 1);
        worn[ArmorRules.ClothingFirst + 3] = new ItemStack(ItemIds.FurBoots, 1);
        Assert.True(System.Math.Abs(ArmorRules.Protection(worn) - Metals.SetProtection(Metal.Iron) - ArmorParts.Protection(ArmorForm.Padding, ArmorStuff.Linen)) < 1e-4, "volle Eisenrüstung aus drei Teilen");
        Assert.Equal(11f, (float)ArmorRules.Warmth(worn), "Fellkleidung (8 °C) und das Polster der Rüstung (3 °C) wärmen zusammen");

        // Alte Metallstiefel: aus dem Katalog verschwunden, im Raster in zwei Bleche zerlegt
        ushort boots = Metals.Armor(Metal.Bronze, ArmorPiece.Boots);
        Assert.True(!ItemCatalog.Listed.Any(e => e.Id == boots), "Metallstiefel nicht mehr im Katalog");
        var refund = ItemRegistry.Upgrade(new ItemStack(boots, 1));
        Assert.True(refund.Id == Forging.Plate(Metal.Bronze) && refund.Count == 2, "alte Stiefel werden zu zwei Bronzeblechen");
    }

    [Test]
    public static void OldSavesMoveArmorIntoTheNewSlots()
    {
        // Spielstand vor Teil 5: vier gemeinsame Felder (Helm, Brust, Beine, Stiefel), Fellmütze statt Helm
        var saved = new PlayerData
        {
            Armor =
            [
                new() { Slot = 0, Id = ItemIds.FurHat },
                new() { Slot = 1, Id = Metals.Armor(Metal.Copper, ArmorPiece.Chest), Data = 7 },
                new() { Slot = 2, Id = ItemIds.FurLeggings },
                new() { Slot = 3, Id = Metals.Armor(Metal.Copper, ArmorPiece.Boots) },
            ],
        };
        var armor = new ItemStack[ArmorRules.Slots];
        for (int i = 0; i < armor.Length; i++) armor[i] = ItemStack.Empty;
        var inv = new Inventory();
        saved.ApplyArmor(armor, inv);
        Assert.Equal(ItemIds.FurHat, armor[ArmorRules.ClothingFirst].Id, "Fellmütze ins Kleidungsfeld");
        Assert.True(armor[1].Id == Metals.Armor(Metal.Copper, ArmorPiece.Chest) && armor[1].Data == 7, "Brustpanzer bleibt mit Abnutzung");
        Assert.Equal(ItemIds.FurLeggings, armor[ArmorRules.ClothingFirst + 2].Id, "Fellhose ins Kleidungsfeld");
        Assert.True(armor[0].IsEmpty && armor[2].IsEmpty, "Kopf und Beine der Rüstung frei");
        Assert.Equal(2, inv.CountOf(Forging.Plate(Metal.Copper)), "Kupferstiefel als zwei Bleche ins Inventar");
    }

    [Test]
    public static void BlueAndRedClayDropAndForm()
    {
        var rng = new Random(5);
        foreach (var (block, ball) in new[] { (BlockIds.Clay, ItemIds.ClayBall), (BlockIds.RedClay, ItemIds.RedClayBall) })
        {
            int total = 0, min = int.MaxValue, max = 0;
            for (int i = 0; i < 400; i++)
            {
                int n = BlockDrops.Roll(block, null, rng).Where(s => s.Id == ball).Sum(s => s.Count);
                total += n; min = System.Math.Min(min, n); max = System.Math.Max(max, n);
            }
            Assert.True(min >= 3 && max <= 6 && System.Math.Abs(total / 400.0 - 4.5) < 0.25, $"{BlockRegistry.Get(block).Name}: 4,5 ± 1 Klumpen ({min}–{max}, Schnitt {total / 400.0:0.00})");
        }
        Assert.Equal("Blauer Ton", BlockRegistry.Get(BlockIds.Clay).Name, "der alte Ton ist der blaue");

        // Roter Ton gilt in allen Rezepten als Ton
        Assert.True(Recipes.Accepts(Recipes.AnyClay, ItemIds.RedClayBall) && Recipes.Variants(Recipes.AnyClay).Contains(ItemIds.RedClayBall), "Rezeptgruppe Ton");
        var grid = new ItemStack[Recipes.GridSize];
        for (int i = 0; i < grid.Length; i++) grid[i] = ItemStack.Empty;
        for (int i = 0; i < 8; i++) grid[i] = new ItemStack(ItemIds.RedClayBall, 1);
        grid[8] = new ItemStack(ItemIds.FlintPowder, 1);
        Assert.Equal(ItemIds.FireClay, (ushort)(Recipes.Match(grid)?.Output.Id ?? 0), "Feuerton auch aus rotem Ton");

        // Formen: eigene Art, dieselben Vorlagen wie blauer Ton
        Assert.Equal(WorkKind.RedClay, Workpieces.KindFor(ItemIds.RedClayBall), "roter Ton formt als roter Ton");
        Assert.Equal(ItemIds.RedClayBall, Workpieces.Material(WorkKind.RedClay), "verbraucht roten Ton");
        Assert.True(Workpieces.For(WorkKind.RedClay).Select(r => r.Id).SequenceEqual(Workpieces.For(WorkKind.Clay).Select(r => r.Id))
                    && Workpieces.For(WorkKind.RedClay).Any(), "dieselben Vorlagen");
    }

    [Test]
    public static void ClayLiesWhereVintageStoryPutsIt()
    {
        var gen = new TerrainGenerator(4711) { MeanTemperature = (_, _) => 15 };
        const int sea = WorldConstants.SeaLevel, n = WorldConstants.ChunkSize;
        int blueAbove = 0, red = 0, redBelowSea = 0, redTooDry = 0;
        for (int cz = 0; cz < 12; cz++)
        for (int cx = 0; cx < 12; cx++)
        for (int cy = sea / n - 1; cy <= sea / n + 1; cy++)
        {
            var pos = new ChunkPos(WorldConstants.WorldCenter / n + cx * 3, cy, WorldConstants.WorldCenter / n + cz * 3);
            var chunk = gen.Generate(pos);
            for (int ly = 0; ly < n; ly++)
            for (int lz = 0; lz < n; lz++)
            for (int lx = 0; lx < n; lx++)
            {
                ushort id = chunk.Get(lx, ly, lz);
                int x = pos.X * n + lx, y = pos.Y * n + ly, z = pos.Z * n + lz;
                if (id == BlockIds.Clay && y > sea + 1) blueAbove++;
                if (id != BlockIds.RedClay) continue;
                red++;
                int h = gen.SurfaceHeight(x, z);
                if (h <= sea + 1) redBelowSea++;
                if (gen.Rain(x, z, h) / 255 < TerrainGenerator.RedClayMinRain) redTooDry++;
            }
        }
        Assert.Equal(0, blueAbove, "blauer Ton nur bis zur Wasserlinie");
        Assert.True(red > 50, $"roter Ton im Land ({red} Blöcke)");
        Assert.True(redBelowSea == 0 && redTooDry == 0, $"roter Ton nur an Land mit genug Regen ({redBelowSea}, {redTooDry})");

        // Bei Frost unter −10 °C kein roter Ton
        var cold = new TerrainGenerator(4711) { MeanTemperature = (_, _) => -15 };
        int coldRed = 0;
        for (int i = 0; i < 16; i++)
        {
            var chunk = cold.Generate(new ChunkPos(WorldConstants.WorldCenter / n + i * 5, sea / n, WorldConstants.WorldCenter / n + i * 3));
            for (int ly = 0; ly < n; ly++) for (int lz = 0; lz < n; lz++) for (int lx = 0; lx < n; lx++)
                if (chunk.Get(lx, ly, lz) == BlockIds.RedClay) coldRed++;
        }
        Assert.Equal(0, coldRed, "kein roter Ton in der Kälte");
    }

    [Test]
    public static void PanAndCrystallizedOre()
    {
        // Pfanne wie in Vintage Story: Quarz 3 %, Gold 0,4 %
        Assert.True(Panning.Table.Contains((ItemIds.Quartz, 1 / 33.33)) && Panning.Table.Contains((ItemIds.GoldNugget, 1 / 250.0)), "Quarz und Gold in der Tabelle");
        Assert.True(Panning.Table.All(t => t.Item != 0), "keine leeren Plätze mehr");
        var rng = new Random(9);
        int quartz = 0, gold = 0;
        for (int i = 0; i < 100_000; i++)
        {
            var s = Panning.Roll(rng);
            if (s.Id == ItemIds.Quartz) quartz++;
            if (s.Id == ItemIds.GoldNugget) gold++;
        }
        Assert.True(quartz is > 2700 and < 3300 && gold is > 300 and < 500, $"Quarz {quartz}, Gold {gold} von 100 000");

        // Kristallisiertes Erz: 1 % je Erzblock, Güte wie das Erz
        int crystals = 0, wrong = 0;
        ushort richCopper = Ores.Block(0, OreGrade.Rich);
        var pick = ItemRegistry.Tool(Metals.Tool(Metal.Bronze, MetalTool.Pickaxe));
        for (int i = 0; i < 20_000; i++)
            foreach (var s in BlockDrops.Roll(richCopper, pick, rng))
                if (CrystalOres.Is(s.Id)) { crystals++; if (s.Id != CrystalOres.Of(0, OreGrade.Rich)) wrong++; }
        Assert.True(crystals is > 140 and < 260 && wrong == 0, $"kristallisiertes reiches Kupfererz: {crystals} von 20 000");

        // Einheiten wie in Vintage Story; schmelzen lässt es sich erst zerschlagen
        Assert.True(new[] { 30, 40, 50, 70 }.SequenceEqual(Enumerable.Range(0, 4).Select(g => CrystalOres.Units(0, (OreGrade)g))), "Kupfer");
        Assert.True(new[] { 10, 20, 30, 40 }.SequenceEqual(Enumerable.Range(0, 4).Select(g => CrystalOres.Units(1, (OreGrade)g))), "Zinnstein");
        for (int k = 0; k < Ores.Kinds; k++) Assert.Equal(0, Casting.Units(new ItemStack(CrystalOres.Of(k, OreGrade.Rich), 1), out _), "nicht in den Tiegel");

        // Mit dem Hammer in Brocken: Eisen reich 50 Einheiten = 10 Brocken
        var grid = new ItemStack[Recipes.GridSize];
        for (int i = 0; i < grid.Length; i++) grid[i] = ItemStack.Empty;
        grid[0] = new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Hammer), 1);
        grid[3] = new ItemStack(CrystalOres.Of(2, OreGrade.Rich), 1);
        var r = Recipes.Match(grid);
        Assert.True(r is not null && r.Output.Id == ItemIds.IronOreChunk && r.Output.Count == 10, $"Hammer zerschlägt Eisenkristall ({r?.Output})");
        Assert.True(ItemCatalog.Listed.Count(e => CrystalOres.Is(e.Id)) == 3, "im Katalog je Erz ein Eintrag");
    }
}
