using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.World;

namespace Selfcraft.Game;

/// <summary>
/// Paket Pipeline: <c>PipeTubes</c> Rohrpost mit Glasstücken, Stationen, Gebläsen und fliegenden Büchsen, <c>PipeStore</c> Anschlüsse an Fass, Tank und Regentonne und das Lagerfenster mit
/// Flüssigkeiten, <c>PipeThings</c> Symbole, Hand und Boden, <c>PipeBook</c> Fenster und Lexikon in kleinen Fenstern und mit größerer Oberfläche.
/// </summary>
public partial class Probe
{
    private static ushort PipeBack(ushort machine, int dir) => PipeIds.Turned(machine, Enumerable.Range(0, 4).First(f => PowerNet.FacingDir(f) == dir));

    private static ushort PipeTube(TubeStuff stuff, int a, int b) => PipeIds.Tube(stuff, a, b);

    private async Task PipeTubes(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 176, 11, 5);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        const TubeStuff B = TubeStuff.Brass, G = TubeStuff.Glass, K = TubeStuff.Plastic;
        // Strecke: Sendestation, hoch, über die Köpfe, hinunter zur Empfangsstation; in der Mitte eine Weiche zu einer zweiten
        var put = new List<(BlockPos, ushort)>
        {
            (At(-6), PipeBack(PipeIds.Sender, 5)), (At(-6, 1), PipeTube(G, 3, 2)), (At(-6, 2), PipeTube(B, 3, 0)),
            (At(-5, 2), PipeTube(G, 0, 1)), (At(-4, 2), PipeTube(G, 0, 1)), (At(-3, 2), PipeTube(B, 0, 1)), (At(-2, 2), PipeTube(G, 0, 1)), (At(-1, 2), PipeTube(B, 0, 1)),
            (At(0, 2), PipeIds.Switch), (At(1, 2), PipeTube(B, 0, 1)), (At(2, 2), PipeTube(G, 0, 1)), (At(3, 2), PipeTube(G, 1, 4)), (At(3, 2, 1), PipeTube(G, 5, 0)), (At(4, 2, 1), PipeTube(G, 1, 3)),
            (At(4, 1, 1), PipeTube(G, 2, 3)), (At(4, 0, 1), PipeBack(PipeIds.Receiver, 5)),
            (At(0, 1), PipeTube(K, 2, 3)), (At(0), PipeBack(PipeIds.Receiver, 5)),
            (At(0, 3), PipeTube(B, 3, 1)), (At(-1, 3), PipeBack(PipeIds.ElectricBlower, 5)),
            (At(-8), PipeBack(PipeIds.Blower, 5)), (At(-8, 1), PipeTube(B, 3, 2)), (At(7), PipeBack(PipeIds.ElectricBlower, 5)), (At(7, 1), PipeTube(K, 3, 2)), (At(9), PipeIds.PlasticSwitch),
            (At(9, 1), PipeTube(K, 3, 2)), (At(10), PipeTube(K, 1, 4)),
        };
        await ClutterSet(s, put, "Rohrpost");
        await HousePower(s, [At(-1, 3, -1)]);
        server.NameStationForTest(At(4, 0, 1), "Küche");
        server.NameStationForTest(At(0), "Keller");
        server.NameStationForTest(At(-6), "Küche");
        await Seconds(2);
        await FurnishShot(s, Eye(0, 2.2, 8.5), Eye(0, 1.5, 0.5), "strecke_leer", 75);
        await FurnishShot(s, Eye(-5, 1.3, 3), Eye(-5.5, 0.7, 0.5), "sendestation", 50);
        await FurnishShot(s, Eye(-7.1, 1.6, 1.6), Eye(-5.5, 0.7, 0.5), "sendestation_schraeg", 50);
        await FurnishShot(s, Eye(4.5, 1.2, 4), Eye(4.5, 0.6, 1.5), "empfangsstation", 50);
        await FurnishShot(s, Eye(-6.6, 1.1, 2.4), Eye(-7.5, 0.5, 0.5), "geblaese_welle", 48);
        await FurnishShot(s, Eye(8.4, 1.1, 2.4), Eye(7.5, 0.5, 0.5), "geblaese_strom", 48);
        await FurnishShot(s, Eye(10.5, 1.5, 2.8), Eye(9.9, 0.5, 0.6), "kunststoff", 50);
        await FurnishShot(s, Eye(0.5, 2.7, 2.5), Eye(0.5, 2.5, 0.5), "weiche", 50);
        await FurnishShot(s, Eye(5, 3, 3.6), Eye(4, 2.4, 1), "bogen_glas", 55);

        // Büchsen im Flug
        server.PutInContainerForTest(At(-6), 0, new ItemStack(BlockIds.Dirt, 64));
        server.PutInContainerForTest(At(-6), 1, new ItemStack(BlockIds.Dirt, 64));
        await HouseWaits(() => s.Client.Capsules.Count > 0, "Keine Büchse fliegt ab");
        int seen = 0;
        for (int i = 0; i < 6; i++)
        {
            await HouseWaits(() => s.Capsules.Drawn > 0, "Keine Büchse zu sehen");
            await FurnishShot(s, Eye(-3.5, 2.6, 3.4), Eye(-3.5, 2.45, 0.5), $"flug_{i}", 55, 0.13);
            seen += s.Capsules.Drawn;
        }
        for (int i = 0; i < 4; i++) await FurnishShot(s, Eye(4.6, 2.4, 3.6), Eye(4.1, 2.2, 1.2), $"flug_bogen_{i}", 50, 0.17);
        Note($"Büchsen in {seen} Bildern gezeichnet");
        await HouseWaits(() => server.ContainerSlotsForTest(At(4, 0, 1)).Where(x => !x.IsEmpty).Sum(x => x.Count) == 128, "Die Post kam nicht vollständig an", 40);
        await Seconds(1);
        Note($"angekommen: {server.ContainerSlotsForTest(At(4, 0, 1)).Where(x => !x.IsEmpty).Sum(x => x.Count)} Stück");

        // Fenster der Stationen
        s.Hud.Visible = true;
        await PipeWindow(s, At(-6), "fenster_sendestation");
        await PipeWindow(s, At(4, 0, 1), "fenster_empfangsstation");
    }

    private async Task PipeWindow(GameSession s, BlockPos at, string name)
    {
        await RuinsStand(s, new Vec3d(at.X + 0.5, at.Y + 0.01, at.Z + 2.4));
        Face(s, at.Center);
        await Seconds(0.4);
        s.Client.UseBlock(at);
        await HouseWaits(() => s.Client.Container is not null, $"{name}: geht nicht auf");
        await Seconds(0.8);
        Shot(name);
        await InAllSizes(name, () => null);
        s.SetInventoryOpen(false);
        await Seconds(0.3);
    }

    private async Task PipeStore(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 240, 11, 5);
        BlockPos At(int x, int up = 0, int z = 0) => new(cx + x, y + up, cz + 1 + z);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + 1 + z);
        // Leitung am Boden, darüber die Fässer; Brett, Truhe, Tank und Regentonne daneben
        var put = new List<(BlockPos, ushort)>();
        for (int x = -4; x <= 4; x++) put.Add((At(x, 0, -1), BlockIds.StoragePipe));
        foreach (int x in (int[])[-4, -3, -2, 2, 3]) put.Add((At(x), BlockIds.Barrel));
        foreach (int x in (int[])[-4, -3, -2, 2, 3]) put.Add((At(x, 0, -1), (ushort)(PipeIds.Link + 4)));
        put.AddRange([(At(0, 1, -1), StorageParts.Make(3, 4)), (At(1, 1, -1), BlockIds.Chest), (At(5, 0, -1), (ushort)(PipeIds.Link + 0)), (At(6, 0, -1), BlockIds.Tank), (At(6, 1, -1), (ushort)(BlockIds.Tank + 1))]);
        // Einlass und Auslass mit je einem Fass davor
        put.AddRange([(At(-5, 0, -1), (ushort)(PipeIds.Intake + 1)), (At(-6, 0, -1), BlockIds.Barrel), (At(0, 0, -1), BlockIds.StoragePipe), (At(0, 0, 0), (ushort)(PipeIds.Outlet + 4)), (At(0, 0, 1), BlockIds.Barrel)]);
        await ClutterSet(s, [.. put.GroupBy(p => p.Item1).Select(g => g.Last())], "Lager mit Fässern"); // wer zuletzt genannt ist, gilt
        ushort wine = Barrels.LiquidIn(ItemIds.BucketGrapeWine);
        server.FillVesselForTest(At(-4), ItemIds.WaterLiquid, 50);
        server.FillVesselForTest(At(-3), ItemIds.WaterLiquid, 30);
        server.FillVesselForTest(At(-2), ItemIds.MilkLiquid, 20);
        server.FillVesselForTest(At(2), wine, 45);
        server.FillVesselForTest(At(3), Barrels.LiquidIn(ItemIds.BucketHoney), 12);
        server.FillVesselForTest(At(6, 0, -1), ItemIds.WaterLiquid, 250);
        server.SetTapForTest(At(0), ItemIds.WaterLiquid, 20);
        server.PutInContainerForTest(At(1, 1, -1), 0, new ItemStack(ItemIds.Bucket, 4));
        server.PutInContainerForTest(At(1, 1, -1), 1, new ItemStack(ItemIds.Flour, 20));
        await Seconds(3);
        await FurnishShot(s, Eye(0.5, 2.6, 6.5), Eye(0.5, 0.5, -0.5), "lager", 70);
        await FurnishShot(s, Eye(-1.2, 2.1, 1.6), Eye(-1.8, 0.4, -0.5), "fassanschluss", 55);
        await FurnishShot(s, Eye(-4.4, 1.5, 1.2), Eye(-5, 0.5, -0.6), "einlass", 50);
        await FurnishShot(s, Eye(2, 1.5, 2.2), Eye(0.5, 0.4, 0.5), "auslass", 50);
        await FurnishShot(s, Eye(4.2, 1.3, 1.2), Eye(5.6, 0.5, -0.5), "tankanschluss", 50);
        var all = server.LiquidsForTest(At(0, 0, -1));
        Note("Lager: " + string.Join(", ", all.Select(x => $"{x.Value} l {ItemRegistry.Get(x.Key).Name}")));
        if (server.VesselForTest(At(0, 0, 1)).Count != 20) Fail($"Der Auslass hat {server.VesselForTest(At(0, 0, 1)).Count} statt 20 Liter gegeben");
        s.Hud.Visible = true;
        await RuinsStand(s, Eye(0.5, 0.01, 2.6));
        server.ClearInventoryForTest("Probe");
        server.SetSlotForTest("Probe", 0, new ItemStack(ItemIds.Bucket, 2));
        server.SetSlotForTest("Probe", 1, new ItemStack(KilnIds.Bottle, 3));
        s.Client.UseBlock(At(0, 1, -1));
        await HouseWaits(() => s.Client.Terminal is not null, "Das Lagerfenster geht nicht auf");
        await Seconds(1);
        Shot("lagerfenster");
        s.InventoryScreen.ShowTabForProbe(ItemCategory.Liquid);
        await Seconds(0.4);
        Shot("lagerfenster_fluessig");
        await InAllSizes("lagerfenster_fluessig", () => null);
        s.Client.TerminalClick(ItemIds.WaterLiquid, 0, 0);
        await HouseWaits(() => s.Client.Cursor.Id == ItemIds.BucketWater, "Kein Wasser am Mauszeiger");
        await Seconds(0.3);
        Shot("gezapft");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        await PipeWindow(s, At(0), "fenster_auslass");
        await PipeWindow(s, At(-5, 0, -1), "fenster_einlass");
    }

    private static List<ItemStack> PipeAll() =>
    [
        new(PipeIds.Link, 1), new(PipeIds.Intake, 1), new(PipeIds.Outlet, 1), new(PipeIds.TubeItem(TubeStuff.Brass), 1), new(PipeIds.TubeItem(TubeStuff.Glass), 1), new(PipeIds.TubeItem(TubeStuff.Plastic), 1),
        new(PipeIds.Switch, 1), new(PipeIds.PlasticSwitch, 1), new(PipeIds.Sender, 1), new(PipeIds.Receiver, 1), new(PipeIds.Blower, 1), new(PipeIds.ElectricBlower, 1), new(PipeIds.Granulate, 12),
        Bottles.Of(ItemIds.WaterLiquid, 1, 0), Bottles.Of(ItemIds.MilkLiquid, 1, 0), Bottles.Of(Barrels.LiquidIn(ItemIds.BucketGrapeJuice), 1, 0), Bottles.Of(Barrels.LiquidIn(ItemIds.BucketGrapeWine), 1, 0),
        Bottles.Of(Barrels.LiquidIn(ItemIds.BucketHoney), 1, 0), Bottles.Of(ItemIds.WaterLiquid, 1, 3), new(KilnIds.Bottle, 1),
    ];

    private async Task PipeThings(GameSession s)
    {
        var server = s.Server!;
        var (cx, y, cz) = await FurnishRoom(s, 304, 11, 4);
        Vec3d Eye(double x, double up, double z) => new(cx + x, y + up, cz + z);
        s.Hud.Visible = true;
        static int Place(int i) => i < 10 ? i : i + 4;
        var items = PipeAll();
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < items.Count; i++) server.SetSlotForTest("Probe", Place(i), items[i]);
        await Until(() => s.Client.Inventory[Place(items.Count - 1)].Id == items[^1].Id, 5, "im Rucksack");
        s.SetInventoryOpen(true);
        await Seconds(1.2);
        Shot("symbole");
        s.SetInventoryOpen(false);
        await Seconds(0.3);
        for (int i = 0; i < items.Count; i++)
        {
            await KilnHeld(s, items[i]);
            await Seconds(0.3);
            Shot($"hand_{i:00}_{ItemRegistry.Get(items[i].Id).Key}");
        }
        server.ClearInventoryForTest("Probe");
        for (int i = 0; i < items.Count; i++) server.DropItemForTest(Eye(-5 + i % 10 * 1.0, 0.5, 1 + i / 10 * 1.2), items[i]);
        await Seconds(1.5);
        await FurnishShot(s, Eye(-3, 1.6, 4.4), Eye(-3, 0, 1.6), "am_boden_links", 60);
        await FurnishShot(s, Eye(2, 1.6, 4.4), Eye(2, 0, 1.6), "am_boden_rechts", 60);
    }

    private async Task PipeBook(GameSession s)
    {
        foreach (var page in new PipelinePack().Pages().Select(l => l.Id))
        {
            s.OpenLexicon(page);
            await Seconds(0.8);
            await InAllSizes("lexikon_" + page.Replace(':', '_'), () => null);
        }
        s.CloseLexicon();
    }
}
