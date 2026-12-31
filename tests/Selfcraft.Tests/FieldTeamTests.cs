using Selfcraft.Core.Client;
using Selfcraft.Core.Content;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Feldmaschinen hinter dem Rind: Sämaschine und Mähmaschine (<see cref="FieldMachines"/>), dazu was sie überhaupt sind.</summary>
public static class FieldTeamTests
{
    private const float East = PlowTests.Meadow.East, West = PlowTests.Meadow.West;

    private static ItemStack S(ushort id, int count = 1, int worn = 0) => new(id, count, worn);

    [Test]
    public static void EverythingHasNumberNameRecipeAndShape()
    {
        ushort[] blocks = [BlockIds.Thresher, BlockIds.FieldWinch, BlockIds.RopeSheave], items = [FieldItems.Drill, FieldItems.Reaper, .. FieldItems.Sheaves];
        Assert.True(BlockRegistry.All.Where(b => b.Id is >= BlockIds.FieldsFrom and < BlockIds.FieldsTo && BlockRegistry.Exists(b.Id) && b.Name.Length > 0).All(b => FieldMachines.FacingBase(b.Id) != 0), "nichts Fremdes in der Gruppe");
        foreach (ushort id in blocks)
            for (int f = 0; f < 4; f++)
                Assert.True(Facings.Make(id, f) == id + f && Facings.Of((ushort)(id + f)) == f && Models.Block((ushort)(id + f)) is { Count: > 10 }, $"{BlockRegistry.Get(id).Name} in vier Richtungen");
        foreach (ushort id in items) Assert.True(ItemRegistry.Exists(id) && Models.ItemForm(id) is { Count: > 15 }, $"{id} hat Namen und Form");
        foreach (ushort id in (ushort[])[.. blocks, FieldItems.Drill, FieldItems.Reaper])
            Assert.True(Recipes.All.Count(r => r.Output.Id == id) == 1 && FieldItems.Help(id) is { Length: > 40 }, $"{ItemRegistry.Get(id).Name} lässt sich bauen und wird erklärt");
        Assert.True(items.Concat(blocks).All(i => ContentPacks.Owner(i) is WaterPack), "gehört zum Paket Wasser und Acker");
        Assert.True(ItemRegistry.MaxStack(FieldItems.Drill) == 1 && ItemRegistry.MaxStack(FieldItems.Sheaf(0)) == 16, "Stapel");
        // Fünfzehnhundert Felder reichen für fünfhundert Schritte; das Eisen lohnt sich gegenüber der Eisenhacke
        Assert.True(FieldMachines.DrillUses > Draft.PlowUses && FieldMachines.ReaperUses > Draft.PlowUses, "hält länger als der hölzerne Pflug");
        Assert.True(FieldItems.Crops.All(c => FieldMachines.Reapable(c.RipeStage) && !FieldMachines.Reapable(c.FirstStage)), "nur Reifes");
        foreach (var root in new[] { Farming.Carrot, Farming.Onion, Farming.Cabbage }) Assert.True(!FieldMachines.Reapable(root.RipeStage), "Rüben und Kohl stehen auf keinem Halm");
        Assert.True(FieldMachines.DrillCrop(Farming.Pumpkin.Seed) is null && FieldMachines.DrillCrop(Farming.Cassava.Seed) is null && FieldMachines.DrillCrop(Farming.Wheat.Seed) == Farming.Wheat
            && FieldMachines.DrillCrop(Farming.Carrot.Seed) == Farming.Carrot, "was durch die Rohre passt");
    }

    [Test]
    public static void LoadMessageAndLook()
    {
        Assert.True(Protocol.Decode(Protocol.Encode(new FieldLoadMsg(7, FieldItems.Sheaf(2), 5)).AsSpan(4)) is FieldLoadMsg { Entity: 7, Count: 5 } m && m.Load == S(FieldItems.Sheaf(2), 5) && new FieldLoadMsg(7, 0, 0).Load.IsEmpty, "hin und zurück");
        Assert.True(FieldMachines.LoadText(DraftWork.Drill, S(Farming.Wheat.Seed, 40)).Contains("40") && FieldMachines.LoadText(DraftWork.Drill, default).Contains("leer"), "der Blick auf das Rind zählt das Saatgut");
        Assert.True(Draft.HarnessText(new HarnessMsg(1, true, 0, DraftWork.Reaper), 2, S(FieldItems.Sheaf(0), 3)).Contains("3 Dinkelgarbe"), "und die Garben");
    }

    /// <summary>Beide Maschinen passen genau an Zugwaage und Griff des Pflugs, stehen auf dem Boden und überdecken drei Felder.</summary>
    [Test]
    public static void MachinesFitTheTeam()
    {
        foreach (var body in new[] { Models.DrillBody, Models.ReaperBody(false) })
        {
            Assert.True(body.Any(b => System.Math.Abs((b.Y0 + b.Y1) / 2 - Models.PlowBarUp * 16) < 0.4f && b.Z0 < -Models.PlowBarAhead * 16 && b.Z1 > -Models.PlowBarAhead * 16), "Zugwaage");
            Assert.True(body.Any(b => System.Math.Abs(b.Oy - Models.PlowGripUp * 16) < 0.2f && System.Math.Abs(b.Oz - Models.PlowGripBehind * 16) < 0.2f), "Griff");
        }
        foreach (var (wheels, up) in new[] { (Models.DrillWheels, Models.DrillWheelUp), (Models.ReaperWheels, Models.ReaperWheelUp) })
            Assert.True(System.Math.Abs(wheels.Max(b => b.Y1) - up) < 0.6f && wheels.Min(b => b.X0) < -24 && wheels.Max(b => b.X1) > 24, "Räder rollen auf dem Boden, außerhalb der drei Felder");
        Assert.True(Models.ReaperReel.All(b => b.X1 < -2 || b.X0 > 2 || b.Y1 < 1), "durch die Mitte der Haspel läuft der Baum");
        for (int n = 1; n <= FieldMachines.TableSheaves; n++) Assert.True(Models.ReaperSheaves(0, n).Count > Models.ReaperSheaves(0, n - 1).Count, "jede Garbe ist zu sehen");
        Assert.True(Models.DrillSeeds(4, Farming.Wheat.Seed).Max(b => b.Y1) > Models.DrillSeeds(1, Farming.Wheat.Seed).Max(b => b.Y1) + 3, "der Kasten leert sich sichtbar");
    }

    [Test]
    public static void OxDrillsThreeRowsUntilTheBoxIsEmpty()
    {
        using var m = new PlowTests.Meadow(BlockIds.Farmland);
        m.Server.AirTemperatureForTest = 18;
        int goat = m.Beast(EntityKind.Goat, 1.5, -3);
        m.Hand(S(FieldItems.Drill));
        m.Stand(0, 0.5, East);
        m.Anna.UseEntity(goat);
        m.Until(() => m.Said.Any(t => t.Contains("Rind")), "die Ziege ist zu schwach");
        m.Server.RemoveCreatureForTest(goat); // sie fräße die junge Saat
        int cow = m.Beast(EntityKind.Cattle, 1.5, 0.5);
        // ein Stein auf dem Feld und eine alte tote Pflanze in der Bahn
        m.Server.SetBlocks((m.At(6, 0, 1), BlockIds.Stone), (m.At(7, 0, 0), BlockIds.DeadCrop));
        m.Until(() => m.Anna.World.GetBlock(m.At(7, 0, 0)) == BlockIds.DeadCrop, "Hindernis");
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Entities[cow].Harness is { Work: DraftWork.Drill } && m.Anna.Inventory[0].IsEmpty, "angehängt");

        ushort seed = Farming.Wheat.Seed;
        m.Hand(S(Farming.Pumpkin.Seed, 5));
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Entities[cow].Harness is { Work: DraftWork.None }, "Kürbiskerne passen nicht: der Klick hängt sie ab");
        m.Hand(S(FieldItems.Drill));
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Entities[cow].Harness is { Work: DraftWork.Drill }, "wieder dran");
        m.Hand(S(seed, 26));
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Inventory[0].IsEmpty && m.Anna.Entities[cow].FieldLoad == S(seed, 26), "26 Körner im Kasten, alle sehen es");
        m.Hand(S(Farming.Rye.Seed, 4));
        m.Anna.UseEntity(cow);
        m.Until(() => m.Said.Any(t => t.StartsWith("Im Kasten sind noch")), "eine Sorte zur Zeit");
        m.Hand(default);

        m.Drive(cow, 0, 0.5, 14);
        m.Until(() => m.Anna.Entities[cow].FieldLoad.IsEmpty, "leer gesät");
        m.Until(() => Sown(m, Farming.Wheat).Count == 26, "jedes Korn eine Pflanze");
        var sown = Sown(m, Farming.Wheat);
        Assert.True(sown.All(p => p.Z is >= -1 and <= 1) && Enumerable.Range(-1, 3).All(z => sown.Count(p => p.Z == z) >= 7), "drei Reihen");
        Assert.True(!sown.Contains((6, 1)) && sown.Contains((7, 0)), "nicht in den Stein, aber über die tote Pflanze");
        Assert.Equal(26, m.Server.PlowForTest(cow)!.Value.Plow.Data, "je Feld ein Punkt Abnutzung");
    }

    private static List<(int X, int Z)> Sown(PlowTests.Meadow m, CropDef crop)
    {
        var list = new List<(int, int)>();
        for (int dz = -7; dz <= 7; dz++)
        for (int dx = -9; dx <= 20; dx++)
            if (Farming.CropOf(m.Anna.World.GetBlock(m.At(dx, 0, dz))) == crop) list.Add((dx, dz));
        return list;
    }

    /// <summary>Was bei diesem Wetter erfriert, bleibt im Kasten.</summary>
    [Test]
    public static void DrillKeepsTheSeedInTheCold()
    {
        using var m = new PlowTests.Meadow(BlockIds.Farmland);
        m.Server.AirTemperatureForTest = -15;
        int cow = m.Beast(EntityKind.Cattle, 1.5, 0.5);
        m.Hand(S(FieldItems.Drill));
        m.Stand(0, 0.5, East);
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Inventory[0].IsEmpty, "angehängt");
        m.Server.SetFieldLoadForTest(cow, S(Farming.Rice.Seed, 50));
        m.Drive(cow, 0, 0.5, 8);
        Assert.Equal(50, m.Server.FieldLoadForTest(cow).Count, "nichts verschwendet");
        m.Server.AirTemperatureForTest = 24;
        m.Drive(cow, 8, 0.5, 16);
        m.Until(() => m.Server.FieldLoadForTest(cow).Count < 45, "in der Wärme sät sie");
    }

    [Test]
    public static void ReaperTakesOnlyRipeStalksAndThrowsBundles()
    {
        using var m = new PlowTests.Meadow(BlockIds.Farmland);
        m.Server.AirTemperatureForTest = 18;
        ushort ripe = Farming.Wheat.RipeStage, green = Farming.Wheat.FirstStage, carrot = Farming.Carrot.RipeStage;
        var field = new List<(BlockPos, ushort)>();
        for (int dx = 4; dx <= 11; dx++)
        for (int dz = -2; dz <= 2; dz++) field.Add((m.At(dx, 0, dz), dx == 7 && dz == 0 ? green : dx == 9 && dz == 1 ? carrot : ripe));
        m.Server.SetBlocks([.. field]);
        m.Until(() => m.Anna.World.GetBlock(m.At(11, 0, 2)) == ripe, "das Feld steht");
        int cow = m.Beast(EntityKind.Cattle, 1.5, 0.5);
        m.Hand(S(FieldItems.Reaper));
        m.Stand(0, 0.5, East);
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Entities[cow].Harness is { Work: DraftWork.Reaper }, "angehängt");
        m.Drive(cow, 0, 0.5, 13);
        m.Until(() => Enumerable.Range(4, 8).All(dx => Enumerable.Range(-1, 3).All(dz => (dx, dz) is (7, 0) or (9, 1) || m.Anna.World.GetBlock(m.At(dx, 0, dz)) == BlockIds.Air)), "drei Reihen gemäht");
        Assert.True(m.Anna.World.GetBlock(m.At(7, 0, 0)) == green && m.Anna.World.GetBlock(m.At(9, 0, 1)) == carrot, "Unreifes und Rüben bleiben stehen");
        Assert.True(Enumerable.Range(4, 8).All(dx => m.Anna.World.GetBlock(m.At(dx, 0, -2)) == ripe && m.Anna.World.GetBlock(m.At(dx, 0, 2)) == ripe), "die Reihen daneben auch");
        Assert.Equal(22, m.Server.PlowForTest(cow)!.Value.Plow.Data, "je Feld ein Punkt Abnutzung");

        // Bündel zu sechs liegen dahinter (oder sind schon aufgehoben), der Rest auf dem Tisch
        ushort sheaf = FieldItems.SheafOf(Farming.Wheat);
        int Lying() => m.Anna.Entities.Values.Where(e => e.Kind == EntityKind.Item && e.ItemId == sheaf).Sum(e => e.Count);
        int table = m.Server.FieldLoadForTest(cow).Count;
        Assert.Equal(22 % FieldMachines.TableSheaves, table, "auf dem Tisch");
        m.Until(() => Lying() + m.Owned(sheaf) == 22 - table, "drei Bündel");
        // die leere Hand nimmt zuerst die Garben vom Tisch, dann die Maschine ab
        Thread.Sleep(600);
        m.Server.ClearInventoryForTest("Anna");
        m.Hand(default);
        m.Server.MoveAnimalForTest(cow, m.Server.PositionForTest("Anna")!.Value + new Vec3d(2, 0, 0));
        Thread.Sleep(200);
        m.Anna.UseEntity(cow);
        m.Until(() => m.Owned(sheaf) >= table && m.Anna.Entities[cow].FieldLoad.IsEmpty, "der Tisch ist abgeräumt");
        Assert.True(m.Anna.Entities[cow].Harness is { Work: DraftWork.Reaper }, "sie hängt noch");
    }

    /// <summary>Auf fremdem Land lassen Pflug und Maschinen die Felder in Ruhe.</summary>
    [Test]
    public static void ForeignLandStaysUntouched()
    {
        using var m = new PlowTests.Meadow(BlockIds.Farmland, admin: "Bernd");
        m.Server.AirTemperatureForTest = 18;
        var field = new List<(BlockPos, ushort)>();
        for (int dx = 4; dx <= 14; dx++) for (int dz = -1; dz <= 1; dz++) field.Add((m.At(dx, 0, dz), Farming.Wheat.RipeStage));
        m.Server.SetBlocks([.. field]);
        using var bernd = GameClient.Connect("127.0.0.1", m.Server.Port, "Bernd", TimeSpan.FromSeconds(10));
        void Both() { m.Pump(); bernd.Poll(_ => { }); }
        Assert.Eventually(() => m.Server.PositionForTest("Bernd") is not null, Both, "Bernd ist da");
        for (double x = 0; x < 8.5; x += 0.2) // geht ans Feld
        {
            bernd.SendMove(m.Spot(System.Math.Min(x + 0.5, 8.5), -3.5), East, 0);
            Both();
            Thread.Sleep(40);
        }
        Assert.Eventually(() => m.Server.PositionForTest("Bernd") is { } p && p.ToBlockPos() == m.At(8, 0, -4), Both, "Bernd steht am Feld");
        foreach (string line in new[] { "/land claim new", "/land claim start", "/land claim end", "/land claim grow east 6", "/land claim grow south 8", "/land claim grow up 4", "/land claim grow down 2", "/land claim add",
                     "/land claim save Feld" }) bernd.SendChat(line);
        Assert.Eventually(() => m.Server.ClaimOwnerForTest(m.At(10, -1, 0)) == "Bernd" && m.Server.ClaimOwnerForTest(m.At(6, 0, 0)) is null, Both, "sein Land beginnt mitten im Feld");
        int cow = m.Beast(EntityKind.Cattle, 1.5, 0.5);
        m.Hand(S(FieldItems.Reaper));
        m.Stand(0, 0.5, East);
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Entities[cow].Harness is { Work: DraftWork.Reaper }, "angehängt");
        m.Drive(cow, 0, 0.5, 13);
        Thread.Sleep(300);
        m.Pump();
        Assert.True(Enumerable.Range(4, 11).All(dx => Enumerable.Range(-1, 3).All(dz => m.Anna.World.GetBlock(m.At(dx, 0, dz)) == (dx < 8 ? BlockIds.Air : Farming.Wheat.RipeStage))), "gemäht nur bis zur Grenze");
    }

    [Test]
    public static void MachineAndLoadSurviveSaving()
    {
        using var m = new PlowTests.Meadow(BlockIds.Farmland);
        int cow = m.Beast(EntityKind.Cattle, 1.5, 0.5);
        m.Hand(S(FieldItems.Drill, 1, 42));
        m.Stand(0, 0.5, East);
        m.Anna.UseEntity(cow);
        m.Until(() => m.Anna.Entities[cow].Harness is { Work: DraftWork.Drill }, "angehängt");
        m.Server.SetFieldLoadForTest(cow, S(Farming.Rye.Seed, 77));
        m.Reopen();
        ClientEntity? Cow() => m.Anna.Entities.Values.FirstOrDefault(e => e.Kind == EntityKind.Cattle);
        m.Until(() => Cow() is { Harness.Work: DraftWork.Drill } c && c.FieldLoad == S(Farming.Rye.Seed, 77), "Maschine und Saatgut sind noch da, auch im Bild");
        Assert.Equal(42, m.Server.PlowForTest(Cow()!.Id)!.Value.Plow.Data, "mit ihrer Abnutzung");
        m.Hand(default);
        m.Anna.UseEntity(Cow()!.Id);
        m.Until(() => Cow()!.Harness is { LedBy: > 0 }, "der erste Klick nimmt das Gespann auf");
        m.Anna.UseEntity(Cow()!.Id);
        m.Until(() => m.Owned(FieldItems.Drill) == 1 && m.Owned(Farming.Rye.Seed) == 77, "der zweite gibt Maschine und Saatgut zurück");
    }
}
