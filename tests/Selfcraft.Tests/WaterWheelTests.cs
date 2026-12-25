using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Wasserrad: Drehsinn mit der Strömung, Eintauchen der Schaufeln, Lagerböcke und die Zeile beim Anschauen.</summary>
public static class WaterWheelTests
{
    private sealed class Blocks : IBlockAccess
    {
        public readonly Dictionary<BlockPos, ushort> Map = [];
        public ushort GetBlock(int x, int y, int z) => Map.GetValueOrDefault(new BlockPos(x, y, z), BlockIds.Air);
        public bool IsLoaded(int x, int y, int z) => true;
    }

    private static readonly BlockPos Hub = new(0, 1, 0);

    /// <summary>Kleines Rad über einer Rinne quer zur Achse; <paramref name="down"/> +1: Wasser fließt nach +Z bzw. +X, −1 zurück, 0 steht.</summary>
    private static Blocks Channel(int axis, int down)
    {
        var w = new Blocks();
        w.Map[Hub] = Rotors.Make(RotorKind.WaterSmall, axis, 0);
        for (int a = -2; a <= 2; a++)
        {
            var water = Rotors.Cell(Hub, axis, a, -1);
            w.Map[water] = BlockRegistry.WaterOfLevel(down == 0 ? 0 : down > 0 ? a + 2 : 2 - a);
            w.Map[water.Offset(0, -1, 0)] = BlockIds.Stone;
        }
        return w;
    }

    [Test]
    public static void WheelTurnsWithTheStream()
    {
        foreach (int axis in new[] { 0, 1 })
        foreach (int down in new[] { 1, -1 })
        {
            var w = Channel(axis, down);
            var s = Rotors.State(w.GetBlock(Hub.X, Hub.Y, Hub.Z));
            int sense = WaterWheels.Sense(w, Hub, s);
            Assert.True(sense != 0, $"Strömung erkannt (Achse {axis}, {down})");
            var a = WaterWheels.Tip(s, 5, 0);
            var b = WaterWheels.Tip(s, 5, 0.05 * sense);
            double along = axis == 0 ? b.Z - a.Z : b.X - a.X;
            Assert.True(a.Y < -1 && along * down > 0, $"die untere Schaufel läuft mit dem Wasser (Achse {axis}, {down}: {along:0.000})");
        }

        // Ein Netz mit Achse: die Drehrichtung kippt als Ganzes, wenn das Rad sonst gegen den Strom liefe
        foreach (int down in new[] { 1, -1 })
        {
            var w = Channel(0, down);
            var axle = Hub.Offset(1, 0, 0);
            w.Map[axle] = BlockIds.Axle;
            var net = PowerNet.Network(w, Hub, new HashSet<BlockPos>());
            var turning = PowerNet.Turning(w, net);
            int together = turning[Hub] * turning[axle];
            WaterWheels.FollowStream(w, net, turning);
            Assert.Equal(WaterWheels.Sense(w, Hub, Rotors.State(w.GetBlock(Hub.X, Hub.Y, Hub.Z))), turning[Hub], $"Rad läuft mit dem Strom ({down})");
            Assert.Equal(together, turning[Hub] * turning[axle], "die Achse dreht weiter passend zum Rad");
        }

        var still = Channel(0, 0);
        Assert.Equal(0, WaterWheels.Sense(still, Hub, Rotors.State(still.GetBlock(Hub.X, Hub.Y, Hub.Z))), "stehendes Wasser hat keine Richtung");
    }

    [Test]
    public static void PaddlesLegsAndLookLine()
    {
        var w = Channel(0, 1);
        ushort id = w.GetBlock(Hub.X, Hub.Y, Hub.Z);
        var s = Rotors.State(id);
        Assert.Equal("Gibt 6 von 6 Kraft · 3 Felder mit fließendem Wasser", WaterWheels.Line(w, Hub, id), "läuft voll");

        // Eine volle Umdrehung: jede Schaufel taucht einmal ein und einmal auf
        int into = 0, outOf = 0;
        double step = System.Math.Tau / 400;
        for (int i = 0; i < 400; i++)
            WaterWheels.Crossings(w, Hub, s, i * step, (i + 1) * step, (_, y, _, entering) =>
            {
                if (entering) into++;
                else outOf++;
                Assert.True(y is > 0 and < 1, $"an der Wasserfläche ({y:0.00})");
            });
        Assert.True(into == 12 && outOf == 12, $"12 Schaufeln tauchen ein und auf ({into}/{outOf})");

        // Lagerböcke bis auf den Grund der Rinne, seitlich neben den Schaufeln
        Assert.Equal(24, WaterWheels.LegLength(w, Hub, s), "Beine bis auf den Grund");
        Assert.Equal(0, WaterWheels.LegLength(new Blocks(), Hub, s), "ohne Grund keine Beine");
        // das Rad ist breit (Umriss aus der Ferne): die Böcke stehen ganz außen und ragen gut einen Pixel in die Nachbarfelder
        Assert.True(Models.WheelFrame(24).All(b => b.Z0 >= 7.3f || b.Z1 <= -7.3f), "Lagerböcke außerhalb des Rads");
        Assert.True(Models.WheelFrame(24, true).All(b => b.Z0 >= 7.3f && b.Z1 <= 9.25f || b.Z1 <= -7.3f && b.Z0 >= -9.25f), "Lagerböcke kaum im Nachbarfeld");
        Assert.True(Models.WheelFrame(24).Count > Models.WheelFrame(0).Count, "Beine kommen dazu");

        // Die Schaufeln stehen deutlich über den Kranz hinaus und bleiben zwischen den Lagerböcken
        foreach (var kind in new[] { RotorKind.WaterSmall, RotorKind.WaterLarge })
        {
            var boxes = Models.Rotor(new RotorState(kind, 0, Rotors.MaxLevel(kind)));
            float paddles = Models.Reach(boxes.Where(b => b.Tile == BlockRegistry.TileRotorWet).ToList()); // nasses Holz: Schaufeln und Boden
            float rim = Models.Reach(boxes.Where(b => b.Tile == BlockRegistry.TileRotorTimber).ToList()); // Nabe und Felgen
            Assert.True(paddles - rim >= 0.25f, $"{kind}: Schaufeln ragen heraus ({paddles:0.00} zu {rim:0.00})");
            Assert.True(boxes.Where(b => b.Tile != BlockRegistry.TileAxle).All(b => b.Z0 >= -7.2f && b.Z1 <= 7.2f), $"{kind}: schmal genug für die Lager");
        }

        // Warum es steht
        var still = Channel(0, 0);
        Assert.Equal("Steht still: das Wasser fließt nicht", WaterWheels.Line(still, Hub, id), "Quelle");
        var dry = new Blocks();
        dry.Map[Hub] = id;
        Assert.Equal("Steht still: keine Schaufel in fließendem Wasser", WaterWheels.Line(dry, Hub, id), "trocken");
        w.Map[Hub.Offset(0, 1, 0)] = BlockIds.Stone;
        Assert.True(WaterWheels.Line(w, Hub, id).Contains("im Weg"), "Block im Weg");
        ushort building = Rotors.Make(RotorKind.WaterLarge, 0, 1);
        Assert.Equal($"Im Bau: als Nächstes Radkranz mit {Rotors.StagePlanks[1]} Brettern", WaterWheels.Line(dry, Hub, building), "Ausbaustufe");
    }
}
