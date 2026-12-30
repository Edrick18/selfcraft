using Selfcraft.Core.Content.Riding;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Am Reittier: Medaillon (Besitz, Karte), Knochenflöte, Sozius-Sitz und Laterne.</summary>
public static class RidingExtrasTests
{
    private const Tack Ready = Tack.Saddle | Tack.Bridle | Tack.Tamed;

    private static int Wapiti(BagServerTests.Game game, int dx, int dz) =>
        game.Server.SpawnAnimalForTest(EntityKind.Wapiti, Livestock.Female, game.Feet.Offset(dx, 0, dz).Center);

    private static void Hold(BagServerTests.Game game, int slot, ItemStack stack)
    {
        game.A.SelectSlot(slot);
        game.Set(slot, stack);
    }

    [Test]
    public static void RecipesAndItemsFollowTheModel()
    {
        var recipes = Tacks.Recipes(10220).ToList();
        ushort bronze = Nails.Of(Metal.Bronze);
        foreach (var (design, shape) in new[] { (0, "#/#"), (1, "###"), (2, "##/##"), (3, "#/#/#") })
        {
            var r = recipes.Single(x => x.Output.Id == Tacks.Medal(design));
            Assert.True(r.Shape == shape && r.Inputs.All(i => i == ItemIds.Leather || i == bronze) && r.Inputs.Contains(bronze), "Medaillon " + Tacks.Medals[design]);
        }
        Assert.True(recipes.Single(r => r.Output.Id == Tacks.Flute) is { Inputs: [ItemIds.Bone], Tool: ToolKind.Knife }, "Flöte aus einem Knochen mit dem Messer");
        foreach (var (seat, leather) in new[] { (Tacks.Pillion, ItemIds.Leather), (Tacks.SturdyPillion, Selfcraft.Core.Content.Chemistry.ChemistryItems.SturdyLeather) })
            Assert.True(recipes.Single(r => r.Output.Id == seat) is var p && p.Inputs.All(i => i == leather) && p.Amounts!.Sum() == 7, "Sitz aus sieben Leder");

        for (int d = 0; d < Tacks.Medals.Length; d++)
            Assert.True(ItemRegistry.Exists(Tacks.Medal(d)) && ItemRegistry.MaxStack(Tacks.Medal(d)) == 1 && Selfcraft.Core.Meshing.Models.ItemForm(Tacks.Medal(d)) is { Count: > 5 }, "Medaillon mit Form");
        foreach (var item in new[] { Tacks.Flute, Tacks.Pillion, Tacks.SturdyPillion })
            Assert.True(ItemRegistry.Exists(item) && Selfcraft.Core.Meshing.Models.ItemForm(item) is { Count: > 5 }, ItemRegistry.Get(item).Name + " mit Form");
        Assert.Equal(16, ItemRegistry.MaxStack(Tacks.Flute), "Flöten stapeln zu 16");

        // Die neuen Plätze liegen hinter der Ladung: Alte Spielstände behalten ihre
        Assert.Equal(Mounts.BlanketSlot + 1, Mounts.MedallionSlot, "hinter der Ladung und der Satteldecke");
        foreach (var (kind, variant) in new[] { (EntityKind.Wapiti, Livestock.Female), (EntityKind.Wapiti, Livestock.Male), (EntityKind.Deer, Livestock.Female) })
            foreach (var part in new[] { Tack.Pillion, Tack.Pillion | Tack.SturdyPillion, Tack.Lantern, Tack.Medallion, Tack.Medallion | Mounts.WithDesign(3) })
                Assert.True(Selfcraft.Core.Figures.AnimalFigures.TackFor(kind, variant, part) is { Positions.Length: > 40 }, $"{kind} {variant}: {part} am Tier");
        // jede Laterne in ihrem Metall und mit ihrem Futter, die kleine kleiner
        var hung = new[] { Lanterns.Of(Metal.Iron), Lanterns.Of(Metal.Gold), Lanterns.Of(Metal.Gold, Lining.Silver), Lanterns.Of(Metal.Gold, small: true) }
            .Select(k => Selfcraft.Core.Figures.AnimalFigures.LanternFor(EntityKind.Wapiti, Livestock.Female, k.First)).ToArray();
        Assert.True(!hung[0].Average.SequenceEqual(hung[1].Average) && hung[2].Positions.Length > hung[1].Positions.Length, "Metall und Futter sind zu sehen");
        Assert.True(hung[3].Positions.Length == hung[1].Positions.Length && hung[3].Positions.Min(p => p.Y) > hung[1].Positions.Min(p => p.Y), "die kleine hängt weniger tief");
        // Das Medaillon bleibt an der Stirn, auch beim Hirsch mit seinen Augsprossen
        foreach (var variant in (byte[])[Livestock.Female, Livestock.Male])
        {
            var medal = Selfcraft.Core.Figures.AnimalFigures.TackFor(EntityKind.Wapiti, variant, Tack.Medallion)!.Positions;
            Assert.True(medal.Max(p => MathF.Abs(p.X)) < 0.15f && medal.Max(p => p.Y) - medal.Min(p => p.Y) < 0.2f, "klein am Kopf");
        }
    }

    [Test]
    public static void TheMedallionMakesItYoursAndShowsItOnTheMap()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            using (var game = new BagServerTests.Game(dir))
            {
                var server = game.Server;
                game.B = game.Join("Bea");
                game.Wait(() => server.PositionForTest("Bea") is not null, "Bea ist da");
                int half = Wapiti(game, 2, -1), deer = Wapiti(game, 2, 0), second = Wapiti(game, 2, 2);
                server.MakeMountForTest(half, Tack.Saddle);
                server.MakeMountForTest(deer, Ready);
                server.MakeMountForTest(second, Ready);

                Hold(game, 0, new ItemStack(Tacks.Medal(2), 1));
                game.A.UseMount(half, false);
                game.Idle();
                Assert.True(server.OwnerForTest(half) == "" && game.A.Inventory[0].Id == Tacks.Medal(2), "halb zahm nimmt es keines");
                Assert.True(game.A.MountMark is null, "noch kein Zeichen auf der Karte");

                game.A.UseMount(deer, false);
                game.Wait(() => server.OwnerForTest(deer) == "anna" && game.A.Inventory[0].IsEmpty, "Annas Tier");
                Assert.True(server.MountForTest(deer)!.Value.Tack == (Ready | Tack.Medallion | Mounts.WithDesign(2)), "mit diesem Muster");
                game.Wait(() => game.A.MountMark is { } m && System.Math.Abs(m.X - server.AnimalPositionForTest(deer)!.Value.X) < 1.5, "auf ihrer Karte");

                Hold(game, 1, new ItemStack(Tacks.Medal(0), 1));
                game.A.UseMount(second, false);
                game.Idle();
                Assert.True(server.OwnerForTest(second) == "" && game.A.Inventory[1].Id == Tacks.Medal(0), "nur eines je Spieler");

                // Bea kommt nicht in den Sattel und nicht an die Taschen
                game.B.UseMount(deer, false);
                game.B.UseMount(deer, true);
                game.Idle();
                Assert.True(game.B.MountId == 0 && game.B.Container is null, "nicht ihres");
                Assert.True(game.B.MountMark is null, "und nicht auf ihrer Karte");
                server.SaveForTest();
            }
            using (var game = new BagServerTests.Game(dir))
            {
                var server = game.Server;
                game.Wait(() => server.AnimalsOfKindForTest(EntityKind.Wapiti).Length == 3, "alle wieder da");
                int deer = server.AnimalsOfKindForTest(EntityKind.Wapiti).Single(id => server.OwnerForTest(id) == "anna");
                game.Wait(() => game.A.MountMark is not null, "nach dem Neustart auf der Karte");

                // im Fenster abgenommen gehört es niemandem mehr
                var near = server.AnimalPositionForTest(deer)!.Value;
                server.RunCommand($"/tp {(int)System.Math.Floor(near.X)} {(int)System.Math.Floor(near.Y)} {(int)System.Math.Floor(near.Z) + 2} Anna");
                game.Wait(() => server.PositionForTest("Anna") is { } p && (p - server.AnimalPositionForTest(deer)!.Value).Length < 4, "beim Tier");
                game.A.SelectSlot(8);
                game.A.UseMount(deer, true);
                game.Wait(() => game.A.Container is { Kind: ContainerKind.SaddleBags }, "Fenster offen");
                game.A.ClickSlot(SlotArea.Container, Mounts.MedallionSlot, 2);
                game.Wait(() => server.OwnerForTest(deer) == "" && game.A.MountMark is null, "abgenommen");
            }
        }
        finally { Directory.Delete(dir, true); }
    }

    [Test]
    public static void TheFluteCallsTheOwnMount()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        var ground = new List<(BlockPos, ushort)>();
        for (int dz = -30; dz <= 4; dz++)
        for (int dx = -4; dx <= 4; dx++)
        {
            ground.Add((game.Feet.Offset(dx, -1, dz), BlockIds.Planks));
            for (int dy = 0; dy <= 4; dy++) ground.Add((game.Feet.Offset(dx, dy, dz), BlockIds.Air));
        }
        game.Wait(() => ground.All(b => game.A.World.HasChunk(b.Item1.Chunk)), "Chunks");
        server.SetBlocks([.. ground]);
        game.Wait(() => ground.All(b => game.Block(b.Item1) == b.Item2), "Bahn steht");

        int deer = Wapiti(game, 0, -2);
        server.MakeMountForTest(deer, Tack.Saddle | Tack.Tamed);
        Hold(game, 0, new ItemStack(Tacks.Medal(1), 1));
        game.A.UseMount(deer, false);
        game.Wait(() => server.OwnerForTest(deer) == "anna", "ihres");
        var feet = server.PositionForTest("Anna")!.Value;
        double Away() => (server.AnimalPositionForTest(deer)!.Value - server.PositionForTest("Anna")!.Value).Length;

        // zu Fuß: Von weit hinten kommt es gelaufen
        server.MoveAnimalForTest(deer, game.Feet.Offset(0, 0, -20).Center);
        game.Idle(300);
        Assert.True(Away() > 15, "gesattelt wartet es, wo es steht");
        Hold(game, 1, new ItemStack(Tacks.Flute, 1));
        game.A.CallMount();
        game.Wait(() => Away() < 12, "es läuft los", 8000);
        game.Wait(() => Away() <= Mounts.CallStop + 0.5, "und ist da", 15000);

        // eingemauert: Nach ein paar Sekunden steht es trotzdem da
        var hole = game.Feet.Offset(0, 0, -24);
        var walls = new List<(BlockPos, ushort)>();
        for (int dx = -2; dx <= 2; dx++)
        for (int dz = -2; dz <= 2; dz++)
            if (System.Math.Abs(dx) == 2 || System.Math.Abs(dz) == 2)
                for (int dy = 0; dy <= 3; dy++) walls.Add((hole.Offset(dx, dy, dz), BlockIds.Planks));
        server.SetBlocks([.. walls]);
        server.MoveAnimalForTest(deer, hole.Center);
        game.Idle(2500);
        Assert.True(Away() > 15, "es steckt fest");
        game.A.CallMount();
        game.Wait(() => Away() <= 5, "plötzlich bei ihr", 20000);
        Assert.True((server.PositionForTest("Anna")!.Value - feet).Length < 1, "sie selbst blieb stehen");
    }

    [Test]
    public static void ASecondPlayerRidesBehindAndTheLanternHangs()
    {
        using var game = new BagServerTests.Game();
        var server = game.Server;
        game.B = game.Join("Bea");
        game.Wait(() => server.PositionForTest("Bea") is not null, "Bea ist da");
        int deer = Wapiti(game, 2, 0);
        server.MakeMountForTest(deer, Ready);

        Hold(game, 0, new ItemStack(Lamps.ByKey("iron_lantern").First, 1));
        game.A.UseMount(deer, false);
        game.Wait(() => server.MountForTest(deer)!.Value.Tack == (Ready | Tack.Lantern), "Laterne am Hals");
        Hold(game, 1, new ItemStack(Tacks.Pillion, 1));
        game.A.UseMount(deer, false);
        game.Wait(() => server.MountForTest(deer)!.Value.Tack == (Ready | Tack.Lantern | Tack.Pillion), "Sitz drauf");

        game.A.SelectSlot(8);
        game.A.UseMount(deer, false);
        game.Wait(() => game.A.MountId == deer, "Anna lenkt");
        game.B.SelectSlot(8);
        game.B.UseMount(deer, false);
        game.Wait(() => game.B.PillionId == deer && game.B.MountId == 0, "Bea sitzt hinten");
        game.Wait(() => game.A.MountStates.TryGetValue(deer, out var seen) && seen.Rider == game.A.PlayerId && seen.Passenger == game.B.PlayerId, "beide gemeldet");
        game.Wait(() => server.PositionForTest("Anna") is { } a && server.PositionForTest("Bea") is { } b && (a - b).Length is > 0.2 and < 0.7, "hinter ihr");

        // Anna steigt ab und will den besetzten Sitz nehmen: Er bleibt
        game.A.LeaveMount();
        game.Wait(() => game.A.MountId == 0, "abgestiegen");
        game.A.UseMount(deer, true);
        game.Wait(() => game.A.Container is { Kind: ContainerKind.SaddleBags }, "Fenster offen");
        game.A.ClickSlot(SlotArea.Container, Mounts.PillionSlot, 2);
        game.Idle();
        Assert.True((server.MountForTest(deer)!.Value.Tack & Tack.Pillion) != 0 && game.B.PillionId == deer, "besetzt geht er nicht ab");

        game.B.LeaveMount();
        game.Wait(() => game.B.PillionId == 0 && game.A.MountStates[deer].Passenger == 0, "Bea ist unten");
        game.Idle();
        game.A.ClickSlot(SlotArea.Container, Mounts.PillionSlot, 2);
        game.Wait(() => (server.MountForTest(deer)!.Value.Tack & Tack.Pillion) == 0, "leer geht er ab");
        Assert.True(game.A.MountLanterns[deer] == Lamps.ByKey(LampKind.Lantern).First && game.B.MountLanterns[deer] == game.A.MountLanterns[deer], "beide sehen die eiserne");
        game.A.ClickSlot(SlotArea.Container, Mounts.LanternSlot, 2);
        game.Wait(() => server.MountForTest(deer)!.Value.Tack == Ready, "Laterne ab");
        game.Wait(() => game.B.MountLanterns[deer] == 0, "auch für Bea");
        ushort small = Lanterns.Of(Metal.Gold, Lining.Silver, true).First;
        server.MakeMountForTest(deer, Ready | Tack.Lantern, small);
        game.Wait(() => game.A.MountLanterns[deer] == small && game.B.MountLanterns[deer] == small, "die kleine goldene mit Silberfutter");
    }
}
