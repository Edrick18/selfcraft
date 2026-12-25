using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;
using Rig = Selfcraft.Tests.LampTests.Rig;

namespace Selfcraft.Tests;

/// <summary>Strom beim Spieler: Kabel, Lampen, Schalter und Maschinen setzen, Halt verlieren, umlegen, Motor treibt die Mühle, Spielstand.</summary>
public static class ElectricPlaceTests
{
    // Angeklickte Seiten wie in den Lampen-Tests; Anna blickt nach Osten
    private const int West = 1, Top = 2, Under = 3;

    private static readonly CableKind Copper = Cables.Kinds[0];

    [Test]
    public static void CablesStickToTheClickedFaceAndFallWithoutIt()
    {
        using var rig = new Rig();
        rig.Build((rig.At(1, -1), BlockIds.Stone), (rig.At(2, -1), BlockIds.Stone), (rig.At(3), BlockIds.Stone), (rig.At(1, 3), BlockIds.Stone));
        rig.Hold(Copper.First, 5);
        rig.Place(rig.At(1), Top, Cables.Make(Copper, 3), "auf den Boden");
        rig.Place(rig.At(2), West, Cables.Make(Copper, 0), "an die Wand im Osten");
        rig.Place(rig.At(1, 2), Under, Cables.Make(Copper, 2), "unter die Decke");
        rig.Client.RequestPlace(rig.At(1, 1), Top);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("Halt")), rig.Pump, "auf einem Kabel hält keins");
        Assert.Equal(2, rig.Client.Inventory[0].Count, "und es kostet nichts");
        Assert.True(Cables.Touches(rig.Block(rig.At(1)), 0, rig.Block(rig.At(2))), "Boden und Wand sind über die Innenecke verbunden");

        rig.Client.SendMove(new Vec3d(rig.O.X - 3.5, rig.O.Y, rig.O.Z + 0.5), 0, 0);
        rig.Server.SetBlocks((rig.At(3), BlockIds.Air), (rig.At(1, 3), BlockIds.Air));
        Assert.Eventually(() => rig.Block(rig.At(2)) == BlockIds.Air && rig.Block(rig.At(1, 2)) == BlockIds.Air, rig.Pump, "Wand und Decke weg: beide fallen");
        Assert.Eventually(() => rig.Total(Copper.First) == 4, rig.Pump, "als Gegenstand, nichts geht verloren");
        Assert.True(Cables.Is(rig.Block(rig.At(1))), "das am Boden bleibt");
    }

    [Test]
    public static void TheYardLampIsTwoBlocksAndOneItem()
    {
        using var rig = new Rig();
        var yard = ElectricLamps.Kinds[3];
        ushort foot = ElectricLamps.Make(yard, Mount.Floor), head = ElectricLamps.Make(yard, Mount.Floor, top: true);
        rig.Build((rig.At(1, -1), BlockIds.Stone), (rig.At(2, -1), BlockIds.Stone), (rig.At(2, 1), BlockIds.Stone));
        rig.Hold(yard.First, 3);
        rig.Client.RequestPlace(rig.At(2), Top);
        Assert.Eventually(() => rig.Chats.Any(c => c.Contains("zwei freie Blöcke")), rig.Pump, "braucht Höhe");
        rig.Place(rig.At(1), Top, foot, "Fuß");
        Assert.Eventually(() => rig.Block(rig.At(1, 1)) == head && rig.Client.Inventory[0].Count == 2, rig.Pump, "Kopf darüber, eine verbraucht");

        // Strom am Fuß: beide Teile gehen an, nur der Kopf leuchtet
        rig.Build((rig.At(1, -1, 1), BlockIds.Stone), (rig.At(1, 0, 1), BlockIds.Battery));
        rig.Server.SetBatteryForTest(rig.At(1, 0, 1), 0.5);
        Assert.Eventually(() => ElectricLamps.IsOn(rig.Block(rig.At(1))) && ElectricLamps.IsOn(rig.Block(rig.At(1, 1))), rig.Pump, "an");
        Assert.True(BlockRegistry.Get(rig.Block(rig.At(1))).LightEmission == 0 && BlockRegistry.Get(rig.Block(rig.At(1, 1))).LightEmission == yard.Light, "das Licht kommt vom Kopf");

        int before = rig.Settled(yard.First);
        rig.Client.RequestBreak(rig.At(1, 1));
        Assert.Eventually(() => rig.Block(rig.At(1)) == BlockIds.Air && rig.Block(rig.At(1, 1)) == BlockIds.Air, rig.Pump, "Kopf abgebaut: beide weg");
        Assert.Equal(before + 1, rig.Settled(yard.First), "genau eine Lampe zurück");
        rig.Place(rig.At(1), Top, foot, "Fuß");
        Assert.Eventually(() => rig.Block(rig.At(1, 1)) is var h && ElectricLamps.Is(h), rig.Pump, "Kopf");
        before = rig.Settled(yard.First);
        rig.Server.SetBlocks((rig.At(1, -1), BlockIds.Air));
        Assert.Eventually(() => rig.Block(rig.At(1)) == BlockIds.Air && rig.Block(rig.At(1, 1)) == BlockIds.Air, rig.Pump, "Boden weg: beide fallen");
        Assert.Equal(before + 1, rig.Settled(yard.First), "Boden weg: genau eine Lampe zurück");
    }

    [Test]
    public static void SwitchTurnsTheLampsOffAndOn()
    {
        using var rig = new Rig();
        // Akku, Kabel, Schalter an einer Wand hinter der Leitung, Kabel, Glühlampe
        var parts = new List<(BlockPos, ushort)>();
        for (int x = 0; x <= 5; x++) parts.Add((rig.At(x, -1, 1), BlockIds.Stone));
        parts.Add((rig.At(3, 0, 2), BlockIds.Stone));
        parts.Add((rig.At(1, 0, 1), BlockIds.Battery));
        parts.Add((rig.At(2, 0, 1), Copper.First));
        parts.Add((rig.At(4, 0, 1), Copper.First));
        parts.Add((rig.At(5, 0, 1), ElectricLamps.Kinds[0].First));
        rig.Build(parts.ToArray());
        rig.Server.SetBatteryForTest(rig.At(1, 0, 1), 1);
        rig.Hold(BlockIds.PowerSwitch, 1);
        rig.Client.RequestPlace(rig.At(3, 0, 1), 5); // Südwand: angeklickt ist ihre Nordseite
        Assert.Eventually(() => Electrics.PartOf(rig.Block(rig.At(3, 0, 1))) == ElectricPart.Switch, rig.Pump, "Schalter hängt an der Wand");
        Assert.True(PowerNet.Step(rig.At(3, 0, 1), Electrics.MountDir(rig.Block(rig.At(3, 0, 1)))) == rig.At(3, 0, 2), "an der richtigen Seite");
        bool Lit() => ElectricLamps.IsOn(rig.Block(rig.At(5, 0, 1)));
        Assert.True(!Lit(), "frisch gesetzt ist er aus");
        for (int i = 0; i < 2; i++)
        {
            rig.Client.UseBlock(rig.At(3, 0, 1));
            Assert.Eventually(Lit, rig.Pump, "an: die Lampe brennt");
            rig.Client.UseBlock(rig.At(3, 0, 1));
            Assert.Eventually(() => !Lit(), rig.Pump, "aus: die Lampe erlischt");
        }
    }

    [Test]
    public static void MotorDrivesAMillFromABatteryAndRestsWithoutWork()
    {
        using var rig = new Rig();
        // Motor – Winkelgetriebe nach oben – Mühle; die Welle des Motors zeigt zum Getriebe
        BlockPos motor = rig.At(1), gear = rig.At(2), mill = rig.At(2, 1), battery = rig.At(0);
        rig.Build((gear, PowerNet.Gear(1, 2)), (mill, BlockIds.Millstone), (battery, BlockIds.Battery));
        ushort id = Electrics.PlaceShaft(rig.Client.World, motor, BlockIds.ElectricMotor, 0);
        Assert.True(PowerNet.Step(motor, PowerNet.FacingDir(Facings.Of(id))) == gear, "die Welle dreht sich zum Getriebe");
        rig.Build((motor, id));
        rig.Server.SetBatteryForTest(battery, 1);
        Assert.Eventually(() => Electrics.IsOn(rig.Block(motor)) && rig.Server.GridAt(motor) is { } g && System.Math.Abs(g.Got - Electrics.MotorIdleWatts) < 0.1, rig.Pump,
            "ohne Arbeit läuft er leer und braucht kaum etwas");
        rig.Server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 10));
        Assert.Eventually(() => rig.Server.PowerAt(mill) is { Supply: > 0, Ratio: > 0.9 }, rig.Pump, "mit Korn gibt er so viel Kraft, wie die Mühle braucht");
        var share = rig.Server.GridAt(motor)!.Value;
        Assert.True(share.Got >= 4 * Electrics.MotorWattsPerForce && share.Got <= Electrics.MotorMaxForce * Electrics.MotorWattsPerForce, $"dafür braucht er Strom ({share.Got:0} W)");
        Assert.Eventually(() => rig.Server.ContainerSlotsForTest(mill)[ContainerRules.MachineOutSlot] is { Id: ItemIds.Flour, Count: 10 }, rig.Pump, "Mehl", 30000);
        rig.Server.SetBatteryForTest(battery, 0);
        Assert.Eventually(() => !Electrics.IsOn(rig.Block(motor)), rig.Pump, "Akku leer: der Motor steht");
    }

    [Test]
    public static void ADynamoNeverSlowsTheMill()
    {
        using var rig = new Rig();
        // Rad – Achse – Getriebe mit Mühle darüber – Dynamo am anderen Ende
        MechanicsTests.Stream(rig.Server, rig.At(0));
        BlockPos axle = rig.At(1), gear = rig.At(2), mill = rig.At(2, 1), battery = rig.At(4, 1), dyn = rig.At(3, 1);
        rig.Build((axle, BlockIds.Axle), (gear, PowerNet.Gear(1, 2)), (mill, BlockIds.Millstone), (rig.At(2, 2), BlockIds.AxleY), (rig.At(2, 3), PowerNet.Gear(3, 0)));
        dyn = rig.At(3, 3);
        ushort id = Electrics.PlaceShaft(rig.Client.World, dyn, BlockIds.Dynamo, 3);
        rig.Build((dyn, id), (dyn.Offset(1, 0, 0), BlockIds.Battery));
        Assert.Eventually(() => rig.Server.PowerAt(mill).Supply == Rotors.SmallWaterMax && rig.Server.GridAt(dyn) is { } g && g.Net.Made > 55, rig.Pump,
            "ohne Korn geht fast alle Kraft in den Dynamo");
        rig.Server.PutInContainerForTest(mill, ContainerRules.MachineInSlot, new ItemStack(ItemIds.Wheat, 60));
        Assert.Eventually(() => rig.Server.PowerAt(mill) is { Ratio: 1, Demand: > 4 } && rig.Server.GridAt(dyn) is { } g && g.Net.Made is > 10 and < 25, rig.Pump,
            "die Mühle läuft voll, der Dynamo bekommt nur den Rest");
    }

    [Test]
    public static void TheBatteryKeepsItsChargeOverARestart()
    {
        string dir = MechanicsTests.TempDir();
        try
        {
            BlockPos at;
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                at = MechanicsTests.Area(a, Pump);
                server.SetBlocks((at, BlockIds.Battery));
                server.SetBatteryForTest(at, 0.6);
                Assert.Eventually(() => a.World.GetBlock(at) == BlockIds.Battery + 3, Pump, "drei Lampen bei 60 %");
            }
            using (var server = new GameServer(MechanicsTests.Options(dir)))
            {
                server.Start();
                using var a = GameClient.Connect("127.0.0.1", server.Port, "Anna", TimeSpan.FromSeconds(10));
                void Pump() => a.Poll(_ => { });
                Assert.Eventually(() => a.World.HasChunk(at.Chunk), Pump, "geladen");
                Assert.Eventually(() => System.Math.Abs(server.BatteryAt(at) - 0.6) < 0.01, Pump, "Ladung nach dem Neustart");
            }
        }
        finally { MechanicsTests.Cleanup(dir); }
    }
}
