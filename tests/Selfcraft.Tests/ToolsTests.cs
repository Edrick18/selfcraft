using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Physics;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Paket Tools (3): Schere, Schraubenschlüssel, Schleifrad und Grunzstock, an den Regeln und am laufenden Server.</summary>
public static class ToolsTests
{
    private static ItemStack S(ushort id, int count = 1) => new(id, count);

    private static ItemStack[] Grid(params (int Slot, ItemStack Stack)[] cells)
    {
        var grid = new ItemStack[9];
        foreach (var (slot, stack) in cells) grid[slot] = stack;
        return grid;
    }

    private static ushort Made(ItemStack[] grid) => Recipes.Match(grid)?.Output.Id ?? 0;

    [Test]
    public static void RecipesAndSmithingMakeTheTools()
    {
        var chisel = S(ToolMaterials.Id(Metal.Copper, MaterialPart.Chisel));
        var hammer = S(ToolMaterials.Id(Metal.Copper, MaterialPart.Hammer));
        Assert.Equal(ToolItems.Grindstone, Made(Grid((0, hammer), (1, chisel), (4, S(BlockIds.Sandstone)))), "Schleifstein aus Sandstein mit Hammer und Meißel");
        Assert.Equal(ToolItems.Grindstone, Made(Grid((0, hammer), (1, chisel), (4, S(Rocks.Claystone)))), "und aus Tonstein");
        Assert.Equal(0, Made(Grid((1, chisel), (4, S(BlockIds.Sandstone)))), "ohne Hammer nicht");
        var knife = S(ToolMaterials.Id(Metal.Copper, MaterialPart.Knife));
        Assert.Equal(ToolItems.WormGrunter, Made(Grid((0, knife), (1, S(ItemIds.Stick)))), "Grunzstock");
        Assert.Equal(ToolItems.PlumbAndSquare, Made(Grid((1, S(ItemIds.Stick)), (4, S(ItemIds.Cordage)), (5, S(ItemIds.Stick)), (6, S(ItemIds.StoneChunk)))), "Lot und Winkel");
        ushort board = Recipes.AnyBoard;
        var wheel = Grid((0, S(ToolMaterials.Id(Metal.Iron, MaterialPart.Hammer))), (1, S(ToolItems.Grindstone)), (2, S(Boards.SawOf(Metal.Iron))), (3, S(board, 4)), (4, S(BlockIds.Axle)), (5, S(board, 4)),
            (6, S(board, 4)), (7, S(Nails.Of(Metal.Iron), 2)), (8, S(board, 4)));
        Assert.Equal(ToolItems.Wheel, Made(wheel), "Schleifrad");

        foreach (var m in ToolItems.ToolMetals)
            foreach (ushort id in new[] { ToolItems.ShearsOf(m), ToolItems.WrenchOf(m) })
            {
                var smith = Forging.All.Single(r => r.Output.Id == id);
                Assert.Equal(1, smith.Ingots, $"{ItemRegistry.Get(id).Name} aus einem Barren");
            }
        var all = new[] { ToolItems.ShearsOf(Metal.Steel), ToolItems.WrenchOf(Metal.Copper), ToolItems.Grindstone, ToolItems.Wheel, ToolItems.WormGrunter, ToolItems.PlumbAndSquare };
        foreach (ushort id in all)
        {
            Assert.True(ItemCatalog.Listed.Any(d => d.Id == id), $"{id}: im Katalog");
            Assert.True(!Models.IsExtruded(id), $"{ItemRegistry.Get(id).Name}: eigene Form");
        }
        // Werkzeuge mit Stiel stehen im Fach mit eigener, aus dem Körper gezeichneter Kachel: kein volles Quadrat
        foreach (ushort id in new[] { ToolItems.ShearsOf(Metal.Iron), ToolItems.WrenchOf(Metal.Bronze), ToolItems.WormGrunter })
        {
            int tile = ItemRegistry.Get(id).Tile;
            Assert.Equal(1, ItemRegistry.All.Count(d => d.Tile == tile), $"{ItemRegistry.Get(id).Name}: eigene Kachel");
            int solid = Enumerable.Range(0, 32 * 32).Count(i => ContentPacks.Texel(tile, i % 32, i / 32) is { A: > 128 });
            Assert.True(solid is > 40 and < 700, $"{ItemRegistry.Get(id).Name}: Symbol aus dem Körper, {solid} Bildpunkte");
        }
        Assert.True(PowerNet.Spins(ToolItems.Wheel) && PowerNet.Spins((ushort)(ToolItems.Wheel + 1)) && Models.Spinning(ToolItems.Wheel).Count > 0, "die Scheibe wird gedreht gezeichnet");
        Assert.Equal(4, ItemRegistry.MaxStack(ToolItems.Grindstone), "vier Schleifsteine");
        Assert.True(!ItemCatalog.Listed.Any(d => d.Id == ToolItems.Wheel + 1), "die zweite Richtung steht nicht im Katalog");
        Assert.Equal("Eisenschere (3800/3800)", ItemRegistry.Describe(S(ToolItems.ShearsOf(Metal.Iron))), "Name und Haltbarkeit");
    }

    [Test]
    public static void SharpeningGainsUpToATenthAndWearsOff()
    {
        var sword = S(ToolMaterials.Id(Metal.Iron, MaterialPart.Sword));
        var plain = ItemRegistry.Tool(sword)!;
        var keen = Sharpening.Step(sword);
        Assert.Equal(1, Sharpening.Level(keen), "ein Schliff");
        Assert.True(System.Math.Abs(ItemRegistry.Tool(keen)!.Damage - plain.Damage * 1.01f) < 0.001, "1 % mehr Schaden");
        for (int i = 0; i < 12; i++) keen = Sharpening.Step(keen);
        Assert.Equal(Sharpening.MaxLevel, Sharpening.Level(keen), "höchstens zehn Stufen");
        Assert.True(System.Math.Abs(ItemRegistry.Tool(keen)!.Damage - plain.Damage * 1.1f) < 0.001, "ein Zehntel mehr Schaden");
        Assert.Equal(plain.Speed, ItemRegistry.Tool(keen)!.Speed, "nicht schneller");
        Assert.True(ItemRegistry.Describe(keen).Contains("geschärft +10 %"), "steht beim Namen");

        // hält ein Viertel der Haltbarkeit (auf Fünfzehntel gerundet)
        int part = Sharpening.PartPoints(keen), lasts = part * Sharpening.Parts;
        Assert.True(System.Math.Abs(lasts - plain.Durability / 4.0) <= plain.Durability / 40.0, $"{lasts} von {plain.Durability}");
        var some = Sharpening.Step(sword);
        for (int i = 0; i < 2 * part; i++) some = Inventory.Worn(some);
        var again = Sharpening.Step(some);
        Assert.Equal(2, Sharpening.Level(again), "nachgeschliffen wird sie schärfer");
        Assert.Equal(Sharpening.Parts - 2, Sharpening.Left(again), "aber die Haltedauer füllt das nicht auf");
        var used = keen;
        for (int i = 0; i < lasts - 1; i++) used = Inventory.Worn(used);
        Assert.Equal(Sharpening.MaxLevel, Sharpening.Level(used), "bis zuletzt scharf");
        used = Inventory.Worn(used);
        Assert.Equal(0, Sharpening.Level(used), "dann stumpf");
        Assert.Equal(lasts, used.Data, "und so weit abgenutzt");
        Assert.True(Sharpening.Can(ToolMaterials.Id(Metal.Copper, MaterialPart.Pickaxe)), "Spitzhacke sticht");
        Assert.True(Sharpening.Can(ToolItems.ShearsOf(Metal.Copper)), "Schere schneidet");
        Assert.True(!Sharpening.Can(ToolMaterials.Id(Metal.Copper, MaterialPart.Hammer)) && !Sharpening.Can(ToolItems.WrenchOf(Metal.Copper))
            && !Sharpening.Can(ItemIds.Stick), "Stumpfes und anderes nicht");
    }

    [Test]
    public static void TurningGoesRoundAndBack()
    {
        ushort stair = Shapes.Stair(0, 2), slab = Shapes.Slab(0), chute = BlockIds.Chute;
        foreach (var (block, states) in new[] { (stair, 8), (slab, 6), (chute, 4) })
        {
            var seen = new HashSet<ushort>();
            ushort at = block;
            for (int i = 0; i < states; i++)
            {
                seen.Add(at);
                Assert.Equal(at, ToolRules.Turned(ToolRules.Turned(at, 1), -1), "vor und zurück");
                at = ToolRules.Turned(at, 1);
            }
            Assert.Equal(states, seen.Count, "alle Lagen");
            Assert.Equal(block, at, "einmal herum");
        }
        var bits = Chiseled.Full();
        Chiseled.Carve(bits, 0, 0, 0, 4);
        var turned = bits;
        for (int i = 0; i < 4; i++) turned = ToolRules.TurnShape(turned, 1);
        Assert.True(turned.SequenceEqual(bits), "viermal gedreht wie vorher");
        Assert.True(!ToolRules.TurnShape(bits, 1).SequenceEqual(bits), "einmal gedreht anders");
        Assert.Equal(Chiseled.Count(bits), Chiseled.Count(ToolRules.TurnShape(bits, -1)), "kein Würfel geht verloren");
        Assert.True(!ToolRules.CanTurn(BlockIds.Chest) && !ToolRules.CanTurn(BlockIds.Planks), "Truhe und voller Block nicht");
    }

    // ---------------- Am Server ----------------

    [Test]
    public static void ShearsTakeFiveLeavesMore()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var blocks = new List<(BlockPos, ushort)>();
        for (int x = 2; x <= 4; x++)
        for (int y = 0; y <= 2; y++)
        for (int z = -1; z <= 1; z++) blocks.Add((g.Feet.Offset(x, y, z), BlockIds.Leaves));
        g.Server.SetBlocks([.. blocks]);
        g.Wait(() => blocks.All(b => g.Block(b.Item1) == BlockIds.Leaves), "Laub steht");
        g.Set(0, S(ToolItems.ShearsOf(Metal.Copper)));
        g.A.SelectSlot(0);
        // Blick nach +X auf die Mitte der vorderen Seite
        var front = g.Feet.Offset(2, 1, 0);
        var eye = g.A.StartPosition + new Vec3d(0, PlayerBody.EyeHeight, 0);
        g.A.SendMove(g.A.StartPosition, (float)(System.Math.PI * 1.5), (float)System.Math.Atan2(front.Y + 0.5 - eye.Y, front.X - eye.X));
        g.A.RequestBreak(front);
        g.Wait(() => g.A.Inventory[0].Data == 1 + ToolRules.ShearExtra, "der Block und fünf dazu");
        g.Idle(300);
        Assert.Equal(1 + ToolRules.ShearExtra, blocks.Count(b => g.Block(b.Item1) == BlockIds.Air), "mehr nimmt sie nicht");
        foreach (var (dy, dz) in ((int, int)[])[(1, 0), (-1, 0), (0, 1), (0, -1)])
            Assert.Equal(BlockIds.Air, g.Block(front.Offset(0, dy, dz)), "die nächsten zuerst");
        Assert.Equal(1 + ToolRules.ShearExtra, g.A.Inventory[0].Data, "je Block eine Abnutzung");
    }

    [Test]
    public static void TheWrenchTurnsStairsAndShapes()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var pos = g.Feet.Offset(2, 0, 0);
        ushort stair = Shapes.Stair(0, 0);
        g.Server.SetBlocks((pos, stair));
        g.Wait(() => g.Block(pos) == stair, "Treppe steht");
        g.Set(0, S(ToolItems.WrenchOf(Metal.Iron)));
        g.A.SelectSlot(0);
        g.A.UseBlock(pos);
        g.Wait(() => g.Block(pos) == ToolRules.Turned(stair, 1), "ein Schritt weiter");
        g.A.UseBlock(pos, sneak: true);
        g.Wait(() => g.Block(pos) == stair, "und zurück");
        g.Wait(() => g.A.Inventory[0].Data == 2, "je Dreh eine Abnutzung");

        var cut = g.Feet.Offset(2, 0, 2);
        var bits = Chiseled.Full();
        Chiseled.Carve(bits, 0, 0, 0, 8);
        g.Server.SetChiseledForTest(cut, BlockIds.Planks, bits);
        g.Wait(() => g.A.World.ShapeAt(cut) is { } shape && shape.SequenceEqual(bits), "gemeißelter Block");
        g.A.UseBlock(cut);
        var want = ToolRules.TurnShape(bits, 1);
        g.Wait(() => g.A.World.ShapeAt(cut) is { } shape && shape.SequenceEqual(want), "die Form ist gedreht");
    }

    [Test]
    public static void TheWheelNeedsPowerAndSharpens()
    {
        using var g = new BagServerTests.Game();
        g.Fresh();
        var water = g.Feet.Offset(-4, 1, 0);
        var axle = water.Offset(1, 0, 0);
        var wheel = water.Offset(2, 0, 0);
        g.Server.SetBlocks((wheel, ToolItems.Wheel));
        g.Wait(() => g.Block(wheel) == ToolItems.Wheel, "Schleifrad steht");
        ushort knife = ToolMaterials.Id(Metal.Iron, MaterialPart.Knife);
        g.Set(0, S(knife));
        g.A.SelectSlot(0);
        g.A.UseBlock(wheel);
        g.Wait(() => g.Events.Any(e => e is ClientEvent.Chat { Text: var t } && t.Contains("Kraft")), "ohne Kraft steht es");
        Assert.Equal(0, Sharpening.Level(g.A.Inventory[0]), "und schleift nicht");

        MechanicsTests.Stream(g.Server, water);
        g.Server.SetBlocks((axle, BlockIds.Axle));
        g.Wait(() => g.Server.PowerAt(wheel) is { Ratio: > 0 }, "Kraft vom Wasserrad");
        void Grind(int level)
        {
            for (int i = 0; i < 80 && Sharpening.Level(g.A.Inventory[0]) < level; i++)
            {
                g.A.UseBlock(wheel);
                g.Idle(250);
            }
            Assert.Equal(level, Sharpening.Level(g.A.Inventory[0]), "geschliffen");
        }
        Grind(2); // Schliff um Schliff
        Assert.Equal(0, g.A.Inventory[0].Data, "ein Messer kostet das nichts");

        ushort sword = ToolMaterials.Id(Metal.Iron, MaterialPart.Sword);
        var almost = S(sword);
        for (int i = 0; i < Sharpening.MaxLevel - 1; i++) almost = Sharpening.Step(almost);
        g.Set(0, almost);
        Grind(Sharpening.MaxLevel);
        int cost = System.Math.Max(1, (int)(0.003f * ItemRegistry.Durability(almost)));
        Assert.Equal(cost, g.A.Inventory[0].Data, "ein Schwert kostet der Schliff 0,3 %");
        for (int i = 0; i < 12; i++) { g.A.UseBlock(wheel); g.Idle(250); }
        Assert.Equal(cost, g.A.Inventory[0].Data, "ganz geschliffen tut das Rad nichts mehr");
    }

    [Test]
    public static void GruntingWantsAStickAndEmptiesThePatch()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos dirt;
            using (var g = new BagServerTests.Game(dir))
            {
                g.Fresh();
                dirt = g.Feet.Offset(2, -1, 0);
                g.Server.SetBlocks((dirt, BlockIds.Dirt));
                g.Wait(() => g.Block(dirt) == BlockIds.Dirt, "Erde");
                g.Set(0, S(ToolItems.WormGrunter));
                g.A.SelectSlot(0);
                void Hold(int tries)
                {
                    for (int i = 0; i < tries; i++)
                    {
                        g.A.UseBlock(dirt, sneak: true);
                        g.Idle(250);
                    }
                }
                Hold(3);
                g.Wait(() => g.Events.Any(e => e is ClientEvent.Chat { Text: var t } && t.Contains("Stock")), "ohne Stock sagt er es");
                Assert.Equal(0, g.A.Inventory[0].Data, "nichts abgenutzt");
                int there = g.Server.WormsLeftForTest(dirt);
                Assert.True(there is > 0 and <= 8, $"begrenzter Vorrat: {there}");
                g.Server.SetOffHandForTest("Anna", S(ItemIds.Stick));
                Hold(19);
                g.Wait(() => g.A.Inventory[0].Data == 1, "vier Sekunden: einmal abgenutzt");
                Assert.True(g.Server.WormsLeftForTest(dirt) <= there, "der Vorrat wird nicht mehr");
                g.Server.GruntedForTest(dirt, 100);
                g.Idle(1000); // losgelassen und neu angesetzt
                Hold(19);
                Assert.Equal(1, g.A.Inventory[0].Data, "leer geholt: nichts mehr");
                g.Wait(() => g.Events.Any(e => e is ClientEvent.Chat { Text: var t } && t.Contains("nichts mehr")), "und er sagt es");
                Assert.True(!ToolRules.CanGrunt(BlockIds.Stone) && !ToolRules.CanGrunt(BlockIds.Sand) && ToolRules.CanGrunt(BlockIds.Farmland), "nur guter Boden und Acker");
            }
            using (var g = new BagServerTests.Game(dir))
                Assert.Equal(0, g.Server.WormsLeftForTest(dirt), "auch nach dem Neustart ist der Fleck leer");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
