using System.Net;
using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Falsches oder zu schwaches Werkzeug prallt ab, der Block bleibt stehen (Entscheidung des Nutzers, wie in Vintage Story).</summary>
public static class ToolBounceTests
{
    private static ToolInfo? Tool(Metal metal, MetalTool tool = MetalTool.Pickaxe) => ItemRegistry.Tool(Metals.Tool(metal, tool));

    [Test]
    public static void OnlyTheRightToolGetsThrough()
    {
        int needing = 0;
        foreach (var def in BlockRegistry.All.Where(b => b.Breakable))
        {
            double byHand = BlockDrops.BreakSeconds(def, null);
            Assert.Equal(def.NeedsTool, double.IsInfinity(byHand), $"{def.Name}: von Hand");
            if (!def.NeedsTool) continue;
            needing++;
            var need = BlockInfo.NeedOf(def, null);
            Assert.True(need.Tool != 0 && double.IsFinite(BlockDrops.BreakSeconds(def, ItemRegistry.Tool(need.Tool))), $"{def.Name}: {need.Text} reicht nicht");
            foreach (var item in ItemRegistry.All.Where(i => i.Tool is { } t && (t.Tier < def.MinTier || !BlockDrops.Suits(def, t))))
                Assert.True(double.IsInfinity(BlockDrops.BreakSeconds(def, item.Tool)), $"{item.Name} kommt durch {def.Name}");
        }
        Assert.True(needing > 60, $"nur {needing} Blöcke brauchen ein Werkzeug");
    }

    [Test]
    public static void EveryStepOfTheLadderCounts()
    {
        void Needs(ushort block, Metal least)
        {
            foreach (var metal in new[] { Metal.Copper, Metal.Bronze, Metal.Iron, Metal.Steel })
                Assert.Equal(metal >= least, double.IsFinite(BlockDrops.BreakSeconds(BlockRegistry.Get(block), Tool(metal))), $"{BlockRegistry.Get(block).Name} mit {metal}");
        }
        Needs(BlockIds.Granite, Metal.Copper);
        Needs(BlockIds.TinOre, Metal.Copper);
        Needs(BlockIds.IronOre, Metal.Bronze);
        Needs(BlockIds.CoalOre, Metal.Bronze);
        Needs(Glazing.GoldVein, Metal.Iron);
        Assert.True(double.IsInfinity(BlockDrops.BreakSeconds(BlockRegistry.Get(BlockIds.Granite), Tool(Metal.Steel, MetalTool.Axe))), "auch ein Stahlbeil prallt am Fels ab");
    }

    /// <summary>
    /// Wunsch des Nutzers: Eine Steinschaufel ist nicht alles, was man braucht. Die Stoffe unterscheiden sich spürbar, und jedes bessere
    /// Material spart je Block Zeit, die man merkt.
    /// </summary>
    [Test]
    public static void MaterialsDifferAndBetterToolsPay()
    {
        static double Took(ushort block, ushort tool) => BlockDrops.BreakSeconds(BlockRegistry.Get(block), tool == 0 ? null : ItemRegistry.Tool(tool));
        ushort[] ground = [BlockIds.Sand, BlockIds.Dirt, BlockIds.Gravel, BlockIds.Clay];
        ushort Shovel(Metal m) => Metals.Tool(m, MetalTool.Shovel);
        for (int i = 1; i < ground.Length; i++)
            foreach (ushort tool in new ushort[] { 0, ItemIds.StoneShovel, Shovel(Metal.Copper), Shovel(Metal.Steel) })
                Assert.True(Took(ground[i], tool) > Took(ground[i - 1], tool) * 1.1, $"{BlockRegistry.Get(ground[i]).Name} hält länger als {BlockRegistry.Get(ground[i - 1]).Name}");
        foreach (ushort block in ground)
        {
            ushort[] ladder = [0, ItemIds.StoneShovel, Shovel(Metal.Copper), Shovel(Metal.Bronze), Shovel(Metal.Iron), Shovel(Metal.Steel)];
            for (int i = 1; i < ladder.Length; i++)
                // Vintage Story: die Eisenschaufel (6) ist nur ein Neuntel schneller als die aus Bronze (5,4)
                Assert.True(Took(block, ladder[i]) < Took(block, ladder[i - 1]) * 0.92, $"{BlockRegistry.Get(block).Name}: {ItemRegistry.Get(ladder[i]).Name} lohnt sich");
        }
        Assert.True(Took(BlockIds.Dirt, ItemIds.StoneShovel) is > 0.7 and < 1, "Erde mit der Steinschaufel: knapp eine Sekunde");
        Assert.True(Took(BlockIds.Dirt, 0) is > 1.5 and < 2.2, "Erde von Hand: rund zwei Sekunden");
        double chalk = Took(Rocks.Chalk, Metals.Tool(Metal.Copper, MetalTool.Pickaxe)), basalt = Took(BlockIds.Basalt, Metals.Tool(Metal.Copper, MetalTool.Pickaxe));
        Assert.True(chalk is > 1 and < 1.6 && basalt is > 2.2 and < 3, $"weicher und harter Fels ({chalk:0.0} und {basalt:0.0} s)");
        Assert.True(Took(BlockIds.IronOre, Metals.Tool(Metal.Bronze, MetalTool.Pickaxe)) < 3, "Erz ist zäh, aber keine Strafe");
        // Was ohne Werkzeug abgeht, geht in zumutbarer Zeit ab
        foreach (var def in BlockRegistry.All.Where(b => b.Breakable && !b.NeedsTool))
            Assert.True(BlockDrops.BreakSeconds(def, null) <= System.Math.Max(9, def.Hardness), $"{def.Name}: {BlockDrops.BreakSeconds(def, null):0.0} s von Hand");
    }

    /// <summary>Womit ein Anfänger sich aus jedem Loch heraushilft und was er zum Bauen braucht, geht weiter mit der Hand.</summary>
    [Test]
    public static void ABeginnerIsNeverStuck()
    {
        foreach (ushort id in new[] { BlockIds.Dirt, Soil.Grass(2), BlockIds.Sand, BlockIds.Gravel, BlockIds.Clay, BlockIds.Leaves, BlockIds.FlintVein, BlockIds.LooseStones,
                     BlockIds.LooseFlint, BlockIds.LooseSticks, BlockIds.LooseCopper, BlockIds.TallGrass, BlockIds.Planks, BlockIds.DryStoneWall, BlockIds.Chest,
                     BlockIds.WoodDoor, BlockIds.Campfire })
            Assert.True(BlockDrops.BreakSeconds(BlockRegistry.Get(id), null) is > 0 and < 10, $"{BlockRegistry.Get(id).Name} geht nicht von Hand");
    }

    [Test]
    public static void ABounceHasItsOwnSound()
    {
        Assert.Equal((Sound.Chisel, 1.35f), Sounds.Bounce(new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Pickaxe), 1), BlockIds.IronOre), "Metall am Erz");
        Assert.Equal(Sound.Knap, Sounds.Bounce(new ItemStack(ItemIds.FlintShovel, 1), BlockIds.Granite).Sound, "Feuerstein am Fels");
        Assert.Equal(Sound.StepStone, Sounds.Bounce(ItemStack.Empty, BlockIds.Granite).Sound, "Hand am Fels");
        Assert.Equal(Sound.StepWood, Sounds.Bounce(ItemStack.Empty, BlockIds.Log).Sound, "Hand am Stamm");
    }

    /// <summary>Der Server entscheidet: Wer es trotzdem verlangt, bekommt den Block zurück und nichts nutzt sich ab.</summary>
    [Test]
    public static void TheServerKeepsTheBlock()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-prall-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2, SpawnCreatures = false,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            BlockPos ore = feet.Offset(2, 0, 0), marker = feet.Offset(2, 0, 1);
            int sel = a.Inventory.Selected;

            // Nach jedem Schlag ein Block, der von Hand geht: Ist er weg, hat der Server auch den Schlag davor bearbeitet
            void Strike(ushort block, ushort tool, bool falls)
            {
                string what = $"{BlockRegistry.Get(block).Name} mit {(tool == 0 ? "der Hand" : ItemRegistry.Get(tool).Name)}";
                server.SetBlocks((ore, block), (marker, BlockIds.Leaves));
                server.SetSlotForTest("Anna", sel, tool == 0 ? ItemStack.Empty : new ItemStack(tool, 1));
                Assert.Eventually(() => a.World.GetBlock(ore) == block && a.World.GetBlock(marker) == BlockIds.Leaves && a.Inventory[sel].Id == tool, Pump, what + ": bereit");
                a.RequestBreak(ore);
                a.RequestBreak(marker);
                Assert.Eventually(() => a.World.GetBlock(marker) == BlockIds.Air, Pump, what + ": bearbeitet");
                Assert.Equal(falls ? BlockIds.Air : block, a.World.GetBlock(ore), what);
                // das Laub zum Merken kostet wie jeder abgebaute Block einen Punkt, der Abpraller nichts
                // das Inventar kommt erst nach dem Block an
                int wear = tool == 0 ? 0 : falls ? 2 : 1;
                Assert.Eventually(() => (int)a.Inventory[sel].Data == wear, Pump, what + $": Verschleiß {wear}");
            }
            ushort copper = Metals.Tool(Metal.Copper, MetalTool.Pickaxe), bronze = Metals.Tool(Metal.Bronze, MetalTool.Pickaxe);
            Strike(BlockIds.Granite, 0, false);
            Strike(BlockIds.Log, 0, false);
            Strike(BlockIds.IronOre, copper, false);
            Strike(BlockIds.Granite, copper, true);
            Strike(BlockIds.IronOre, bronze, true);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}
