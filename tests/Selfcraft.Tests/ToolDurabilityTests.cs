using System.Net;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Vintage-Treue 8, Teil 4: Haltbarkeit je Werkzeug nach dem Vintage-Story-Wiki (Bronze = Zinnbronze).</summary>
public static class ToolDurabilityTests
{
    [Test]
    public static void DurabilityPerToolFollowsTheWiki()
    {
        // Wiki „Tools“: Kupfer, Zinnbronze, Eisen, Stahl; das Schwert hat die Werte des Falx
        var table = new (MetalTool Tool, int[] Values)[]
        {
            (MetalTool.Pickaxe, [300, 450, 1000, 2500]),
            (MetalTool.Axe, [250, 400, 900, 1800]),
            (MetalTool.Shovel, [400, 600, 1200, 3000]),
            (MetalTool.Hoe, [200, 280, 500, 1250]),
            (MetalTool.Knife, [300, 450, 900, 2250]),
            (MetalTool.Sword, [250, 450, 850, 2125]),
            (MetalTool.Hammer, [500, 750, 1800, 4500]),
        };
        foreach (var (tool, values) in table)
            for (int i = 0; i < ToolMaterials.ClassicCount; i++)
            {
                var m = ToolMaterials.Classic[i];
                var def = ItemRegistry.Get(Metals.Tool(m, tool));
                Assert.Equal(values[i], def.Durability, $"{def.Name}");
                Assert.Equal(Metals.Tier(m), def.Tool!.Tier, $"{def.Name}: Stufe wie im Wiki");
            }
        Assert.True(new[] { 450, 600, 1350, 3400 }.SequenceEqual(ToolMaterials.Classic.Select(m => ItemRegistry.Get(Metals.Scythe(m)).Durability)), "Sensen");
        Assert.True(new[] { 600, 1000, 2000 }.SequenceEqual(Chisels.Metals_.Select(m => ItemRegistry.Get(Chisels.Of(m)).Durability)), "Meißel");
        Assert.True(new[] { 500, 1000, 2500 }.SequenceEqual(Tongs.Metals_.Select(m => ItemRegistry.Get(Tongs.Of(m)).Durability)), "Metallzangen");
        Assert.Equal(35, ItemRegistry.Get(ItemIds.WoodTongs).Durability, "Holzzange");

        // Steinzeit: Feuerstein und Stein, mit Knochengriff länger (Wiki-Werte, schon seit Vintage-Treue 2)
        foreach (var (id, value) in new[] { (ItemIds.FlintKnife, 130), (ItemIds.FlintKnifeBone, 150), (ItemIds.FlintAxe, 60), (ItemIds.FlintAxeBone, 70),
                     (ItemIds.FlintShovel, 90), (ItemIds.FlintHoe, 40), (ItemIds.FlintSpear, 32), (ItemIds.StoneKnife, 90), (ItemIds.StoneKnifeBone, 110),
                     (ItemIds.StoneAxe, 50), (ItemIds.StoneAxeBone, 60), (ItemIds.StoneShovel, 60), (ItemIds.StoneHoe, 30), (ItemIds.StoneSpear, 16), (ItemIds.FireDrill, 20) })
            Assert.Equal(value, ItemRegistry.Get(id).Durability, ItemRegistry.Get(id).Name);

        // Die Rüstung bleibt bis Teil 5 unverändert
        Assert.True(new[] { 120, 208, 336, 600 }.SequenceEqual(ToolMaterials.Classic.Select(m => ItemRegistry.Get(Metals.Armor(m, ArmorPiece.Chest)).Durability)), "Rüstung");

        // Anzeige mit Haltbarkeit
        Assert.Equal("Kupferspitzhacke (298/300, Stufe 2)", ItemDisplay(new ItemStack(Metals.Tool(Metal.Copper, MetalTool.Pickaxe), 1, 2)), "Anzeige");
    }

    private static string ItemDisplay(ItemStack s) => ItemRegistry.Describe(s);

    [Test]
    public static void CopperPickaxeBreaksAfterItsLastBlock()
    {
        string dir = Path.Combine(Path.GetTempPath(), "selfcraft-test-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            using var server = new GameServer(new ServerOptions
            {
                WorldDirectory = dir, Port = 0, BindAddress = IPAddress.Loopback, Seed = 4711, ViewDistance = 2,
                Admins = ["Anna"], SpawnCreatures = false,
            });
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");
            var stones = Enumerable.Range(1, 3).Select(i => feet.Offset(2, 0, i - 2)).ToList();
            server.SetBlocks([.. stones.Select(p => (p, BlockIds.Granite))]);
            Assert.Eventually(() => stones.All(p => a.World.GetBlock(p) == BlockIds.Granite), Pump, "drei Granitblöcke");

            // Kupferspitzhacke mit noch 3 von 300 Punkten
            ushort pick = Metals.Tool(Metal.Copper, MetalTool.Pickaxe);
            int sel = a.Inventory.Selected;
            server.SetSlotForTest("Anna", sel, new ItemStack(pick, 1, 297));
            Assert.Eventually(() => a.Inventory[sel] is { Count: 1, Data: 297 } st && st.Id == pick, Pump, "Spitzhacke in der Hand");
            for (int i = 0; i < 2; i++)
            {
                a.RequestBreak(stones[i]);
                int expect = 298 + i;
                Assert.Eventually(() => a.World.GetBlock(stones[i]) == BlockIds.Air && a.Inventory[sel].Data == expect, Pump, $"Block {i + 1}: {expect}/300 verbraucht");
            }
            a.RequestBreak(stones[2]);
            Assert.Eventually(() => a.World.GetBlock(stones[2]) == BlockIds.Air && a.Inventory[sel].IsEmpty, Pump, "nach dem 300. Block zerbrochen");
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }
}
