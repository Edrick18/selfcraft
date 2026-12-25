using Selfcraft.Core.Audio;
using Selfcraft.Core.Client;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Formen von Lore und Grubenlok: Sie passen auf das Gleis, ihre Teile greifen ineinander, nichts flimmert; dazu der Takt ihrer Klänge.</summary>
public static class WagonModelTests
{
    private static MeshData Built(IReadOnlyList<ModelBox> boxes)
    {
        var m = new MeshData();
        Models.Emit(m, boxes, 0, 0, 0, 1, 0);
        return m;
    }

    /// <summary>Kleinster und größter Wert je Achse, in Blöcken.</summary>
    private static (Vec3d Low, Vec3d High) Reach(IReadOnlyList<ModelBox> boxes)
    {
        var m = Built(boxes);
        double[] low = [9, 9, 9], high = [-9, -9, -9];
        for (int i = 0; i < m.VertexCount * 3; i++) (low[i % 3], high[i % 3]) = (System.Math.Min(low[i % 3], m.Positions[i]), System.Math.Max(high[i % 3], m.Positions[i]));
        return (new(low[0], low[1], low[2]), new(high[0], high[1], high[2]));
    }

    private static readonly LocoPart[] Parts = Enum.GetValues<LocoPart>();

    [Test]
    public static void NothingFlickers()
    {
        var forms = new List<(string Name, IReadOnlyList<ModelBox> Boxes)> { ("Lore", Models.CartFrame), ("Lok", Models.LocoFrame), ("Bretter", [.. Models.CartFrame, .. Models.CartBench]) };
        foreach (var kind in Enum.GetValues<WagonKind>())
        {
            foreach (bool back in (bool[])[false, true]) forms.Add(($"{kind} Räder {back}", Models.WagonWheels(kind, back)));
            foreach (bool shut in (bool[])[false, true]) forms.Add(($"{kind} Kupplung {shut}", Models.WagonCoupling(kind, shut)));
        }
        foreach (var part in Parts) forms.Add(($"Lok {part}", Models.LocoForm(part)));
        for (int level = 1; level <= Models.HeapLevels; level++) forms.Add(($"Haufen {level}", Models.CartHeap(level, Models.CargoTile(ItemIds.Coal))));
        foreach (var (name, boxes) in forms)
        {
            Assert.True(boxes.Count > 0, $"{name} hat eine Form");
            var m = Built(boxes);
            var labels = boxes.SelectMany((b, k) => Enumerable.Repeat($"{name} #{k} ({b.X0:0.0} {b.Y0:0.0} {b.Z0:0.0} bis {b.X1:0.0} {b.Y1:0.0} {b.Z1:0.0})", 6 - System.Numerics.BitOperations.PopCount((uint)b.Hide))).ToList();
            var hits = FlickerTests.Pairs(m, labels).ToList();
            Assert.True(hits.Count == 0, $"{hits.Count} Paare: {hits.FirstOrDefault()}");
        }
    }

    [Test]
    public static void WheelsStandOnTheRailsAndTheBodyFits()
    {
        foreach (var kind in Enum.GetValues<WagonKind>())
        {
            var def = Wagons.Get(kind);
            var wheels = Reach(Models.WagonWheels(kind, false));
            // der Spurkranz reicht innen einen halben Pixel tiefer als die Lauffläche
            Assert.True(System.Math.Abs(-wheels.Low.Y - def.WheelRadius - 0.5 / 16) < 0.004, $"{def.Name}: Rad {-wheels.Low.Y * 16:0.00} px, Halbmesser {def.WheelRadius * 16:0.00} px");
            var frame = kind == WagonKind.Loco ? Models.LocoFrame : Models.CartFrame;
            var (low, high) = Reach(frame);
            Assert.True(low.Y > Track.RailTop, $"{def.Name}: nichts hängt auf den Schienen ({low.Y * 16:0.0} px)");
            Assert.True(high.X < 0.5 && low.X > -0.5, $"{def.Name}: bleibt über dem eigenen Gleis ({high.X * 16:0.0} px)");
            Assert.True(high.Z < def.Reach && low.Z > -def.Reach, $"{def.Name}: Zwischen gekuppelten Fahrzeugen bleibt Luft ({low.Z * 16:0.0} bis {high.Z * 16:0.0} px)");
            Assert.True(Models.CouplingZ(kind) / 16 < def.Reach, $"{def.Name}: das Gelenk liegt vor der Mitte zwischen zweien");
        }
    }

    [Test]
    public static void TheRodsKeepTheirLength()
    {
        double? tall = null;
        foreach (int side in (int[])[1, -1])
        {
            (float Low, float High) slide = (99, -99);
            for (int k = 0; k < 64; k++)
            {
                var gear = Models.LocoGear(side, k * MathF.Tau / 64);
                double length = (gear.Main - gear.Crosshead).Length();
                tall ??= length;
                Assert.True(System.Math.Abs(length - tall.Value) < 0.01, $"Treibstange {length:0.00} statt {tall:0.00} px");
                slide = (MathF.Min(slide.Low, gear.Crosshead.Z), MathF.Max(slide.High, gear.Crosshead.Z));
                if (k == 0) continue;
                float way = (gear.Coupling - Models.LocoGear(side, (k - 1) * MathF.Tau / 64).Coupling).Length();
                Assert.True(way is > 0.05f and < 0.25f, $"die Kuppelstange läuft mit den Rädern um ({way:0.00} px)");
            }
            Assert.True(slide.High - slide.Low is > 2 and < 4, $"der Kreuzkopf gleitet hin und her ({slide.High - slide.Low:0.0} px)");
        }
    }

    [Test]
    public static void TheHeapGrowsWithTheLoad()
    {
        Assert.Equal(0, Models.HeapLevel(0), "leer");
        Assert.Equal(1, Models.HeapLevel(0.001f), "schon ein Stück sieht man");
        Assert.Equal(Models.HeapLevels, Models.HeapLevel(1), "voll");
        int tile = Models.CargoTile(ItemIds.Coal);
        double before = 0;
        for (int level = 1; level <= Models.HeapLevels; level++)
        {
            var (low, high) = Reach(Models.CartHeap(level, tile));
            Assert.True(high.Y > before, $"Stufe {level} ist höher als die davor");
            Assert.True(high.X < Wagons.Cart.HalfWidth && low.X > -Wagons.Cart.HalfWidth, $"Stufe {level} liegt in der Wanne");
            before = high.Y;
        }
        Assert.True(before < Wagons.Cart.Height + 0.15, $"auch voll ragt er nur etwas über den Rand ({before:0.00})");
        Assert.True(Models.CargoTile(ItemIds.Coal) != Models.CargoTile(ItemIds.IronPlate), "Kohle und Eisen sehen verschieden aus");
    }

    /// <summary>Zweimal dieselbe Strecke, verschieden schnell: gleich viele Auspuffschläge und Schienenstöße.</summary>
    [Test]
    public static void SoundsFollowTheWay()
    {
        var world = WagonTests.Yard.Line(90);
        (int Chuffs, int Joints, double Way) Run(float speed)
        {
            var view = new WagonView(7, WagonKind.Loco, new Vec3d(4, 5, 0.5), 0);
            var noise = new WagonNoise(view, new Random(3));
            view.Apply(new WagonStateMsg(7, WagonFlags.Lit, 0, 0, 0, 1, 255, 255, 255, 200));
            var spot = new TrackSpot(new BlockPos(3, 5, 0), 3, 1, 0.5);
            int chuffs = 0, joints = 0;
            double start = double.NaN;
            for (double way = 0; way < 60; way += speed / 60.0)
            {
                view.Hear(world, new WagonPlace(7, Track.Move(world, spot, way).Spot, speed));
                view.Glide(world, 1 / 60.0);
                if (double.IsNaN(start)) start = view.Rolled;
                noise.Step(1 / 60.0, (sound, _, _) =>
                {
                    if (sound == Sound.LocoChuff) chuffs++;
                    if (sound == Sound.RailJoint) joints++;
                });
            }
            return (chuffs, joints, System.Math.Abs(view.Rolled - start));
        }
        var slow = Run(1.5f);
        var fast = Run(6);
        Assert.True(System.Math.Abs(slow.Chuffs - slow.Way / WagonNoise.ChuffEvery) <= 1.5 && System.Math.Abs(fast.Chuffs - fast.Way / WagonNoise.ChuffEvery) <= 1.5, $"Schläge {slow.Chuffs} und {fast.Chuffs} auf {fast.Way:0} Blöcken");
        Assert.True(System.Math.Abs(slow.Joints - slow.Way / WagonNoise.RailLength) <= 1.5 && System.Math.Abs(fast.Joints - fast.Way / WagonNoise.RailLength) <= 1.5, $"Stöße {slow.Joints} und {fast.Joints}");
    }
}
