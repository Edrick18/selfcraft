using Selfcraft.Core.Client;
using Selfcraft.Core.Effects;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Handmühle zum Ansehen: Korn im Auge, Mehlhäufchen in der Rinne und Mehlstaub, der liegen bleibt.</summary>
public static class MillTests
{
    [Test]
    public static void QuernShowsGrainAndMeal()
    {
        IReadOnlyList<ModelBox> Shown(ItemStack grain, ItemStack meal) => Models.Shown(BlockIds.Millstone, [grain, meal]);

        Assert.Equal(0, Shown(ItemStack.Empty, ItemStack.Empty).Count, "leere Mühle: nichts zu sehen");
        var wheat = Shown(new ItemStack(ItemIds.Wheat, 5), ItemStack.Empty);
        Assert.True(wheat.Count > 0 && wheat.All(p => p.Tile == BlockRegistry.TileQuernGrain), "Korn liegt im Auge");
        Assert.True(wheat.All(p => p.Y0 >= 6.95f && p.X0 >= 6 && p.X1 <= 10 && p.Z0 >= 6 && p.Z1 <= 10), "und zwar oben in der Mitte");

        // je mehr fertig ist, desto mehr Häufchen
        int[] boxes = [.. new[] { 1, 9, 24 }.Select(n => Shown(ItemStack.Empty, new ItemStack(ItemIds.Flour, n)).Count)];
        Assert.True(boxes[0] > 0 && boxes[1] > boxes[0] && boxes[2] > boxes[1], $"Häufchen wachsen mit der Menge ({string.Join(", ", boxes)})");
        var heaps = Shown(ItemStack.Empty, new ItemStack(ItemIds.Flour, 64));
        Assert.True(heaps.All(p => p.Y0 >= 1 && p.Y1 <= 4 && p.X0 >= 1.5f && p.X1 <= 14.5f && p.Z0 >= 13.5f && p.Z1 <= 15.5f),
            "Häufchen liegen in der Mehlrinne vorn");
        Assert.True(Shown(ItemStack.Empty, new ItemStack(ItemIds.FlintPowder, 3)).All(p => p.Tile != BlockRegistry.TileQuernFlour),
            "Feuersteinmehl ist grau, nicht weiß");

        // jedes Mahlgut bekommt ein Bild; das Fenster hebt nur seine Zeile hervor
        foreach (var r in Mechanics.Recipes.Where(r => r.Machine == ContainerKind.Mill))
            Assert.True(Models.QuernGrainTile(r.Input) >= 0 && Models.QuernGrainTile(r.Input) < BlockRegistry.TileCount, $"Bild für {ItemRegistry.Get(r.Input).Name}");

        // Läuferstein mit Kurbel und eine Spindel, die nur unter einer Achse zu sehen ist
        Assert.Equal(2, Models.Spinning(BlockIds.Millstone).Count, "Läuferstein und Spindel");
        Assert.True(PowerNet.Links(BlockIds.AxleY, 3, BlockIds.Millstone), "senkrechte Achse darüber greift in die Mühle");
    }

    [Test]
    public static void MillContentsReachTheClient()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new Selfcraft.Core.Server.GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var mill = MechanicsTests.Area(a, Pump);
            server.SetBlocks((mill, BlockIds.Millstone));
            Assert.Eventually(() => a.World.GetBlock(mill) == BlockIds.Millstone, Pump, "Mühle steht");

            server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 4));
            Assert.Eventually(() => a.Displays.TryGetValue(mill, out var v) && v.Length == 2 && v[0].Id == ItemIds.Wheat && v[1].IsEmpty, Pump,
                "das Korn im Auge wird gemeldet");
            server.PutInContainerForTest(mill, ContainerRules.MachineOutSlot, new ItemStack(ItemIds.Flour, 12));
            Assert.Eventually(() => a.Displays.TryGetValue(mill, out var v) && v[1] is { Id: ItemIds.Flour, Count: 12 }, Pump, "das Mehl auch");
            server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, ItemStack.Empty);
            server.PutInContainerForTest(mill, ContainerRules.MachineOutSlot, ItemStack.Empty);
            Assert.Eventually(() => !a.Displays.ContainsKey(mill), Pump, "leer: nichts mehr zu sehen");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void MachineWindowsShowStateWithoutRecipeText()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using var server = new Selfcraft.Core.Server.GameServer(MechanicsTests.Options(dir));
            server.Start();
            using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
            void Pump() => a.Poll(_ => { });
            var feet = a.StartPosition.ToBlockPos();
            Assert.Eventually(() => a.World.HasChunk(feet.Chunk), Pump, "Chunk");

            // Sägewerk, Drahtzieherei und Mühle in Reichweite, dazu das Hammerwerk in allen vier Ausrichtungen: Es hat kein Fenster
            var hammers = new List<(BlockPos Pos, ushort Id)>();
            var placed = new List<(BlockPos Pos, ushort Id, ContainerKind Kind)>();
            for (int f = 0; f < 4; f++) hammers.Add((feet.Offset(2, 1, f - 2), MachineFacings.Make(BlockIds.TripHammer, f)));
            placed.Add((feet.Offset(-2, 1, -1), BlockIds.Sawmill, ContainerKind.Sawmill));
            placed.Add((feet.Offset(-2, 1, 0), BlockIds.WireDrawer, ContainerKind.WireDrawer));
            placed.Add((feet.Offset(-2, 1, 1), BlockIds.Millstone, ContainerKind.Mill));
            server.SetBlocks([.. placed.Select(p => (p.Pos, p.Id)), .. hammers]);
            Assert.Eventually(() => placed.All(p => a.World.GetBlock(p.Pos) == p.Id), Pump, "Maschinen stehen");

            foreach (var (pos, id, kind) in placed)
            {
                a.UseBlock(pos);
                Assert.Eventually(() => a.Container is { } c && c.Pos == pos && c.Kind == kind, Pump, $"Fenster von {BlockRegistry.Get(id).Name} (Kennung {id})");
                string info = a.Container!.Info;
                Assert.True(!info.Contains('→'), $"{kind}: Rezepte stehen nicht mehr als Text da ({info})");
                Assert.True(info.Contains("Kraft"), $"{kind}: die Kraftzeile bleibt ({info})");
                a.CloseInventory();
            }
            Assert.Eventually(() => hammers.All(h => a.World.GetBlock(h.Pos) == h.Id), Pump, "Hammerwerke stehen");
            foreach (var (pos, _) in hammers) a.UseBlock(pos);
            for (int i = 0; i < 30; i++) { Pump(); Thread.Sleep(10); }
            Assert.True(a.Container is null, "das Hammerwerk hat kein Fenster");

            Assert.True(ContainerRules.SlotHidden(ContainerKind.TripHammer, ContainerRules.MachineInSlot)
                        && ContainerRules.SlotHidden(ContainerKind.TripHammer, ContainerRules.MachineOutSlot), "keine toten Felder am Hammerwerk");
            Assert.True(!ContainerRules.SlotHidden(ContainerKind.Sawmill, ContainerRules.MachineInSlot), "die anderen Maschinen behalten ihre Felder");
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void FlourSettlesOnTheTray()
    {
        var sim = new ParticleSim(8);
        double floor = 10 + 1.1 / 16;
        sim.FlourDust(0.5, 10 + 4.4 / 16, 0.5, 5.2f / 16, floor, (238, 230, 206), 30);
        Assert.Equal(31, sim.Count, "30 Krumen und ein Wölkchen");
        for (int i = 0; i < 25; i++) sim.Update(0.02f, (_, y, _) => y <= 10, (_, _, _) => false, 0, 0);
        var crumbs = sim.Items.ToArray().Where(p => p.Kind == ParticleKind.Flour).ToArray();
        Assert.True(crumbs.Length > 0 && crumbs.All(p => p.Y >= floor - 0.001), "keine Krume fällt durch das Brett");
        Assert.True(crumbs.Count(p => p.Resting) > crumbs.Length / 2, $"die meisten liegen nach einer halben Sekunde ({crumbs.Count(p => p.Resting)} von {crumbs.Length})");
        for (int i = 0; i < 100; i++) sim.Update(0.02f, (_, y, _) => y <= 10, (_, _, _) => false, 0, 0);
        Assert.Equal(0, sim.Count, "nach 2,5 s ist der Staub weg");
    }
}
