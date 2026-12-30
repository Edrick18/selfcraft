using System.Numerics;
using Selfcraft.Core.Figures;
using Selfcraft.Core.Items;
using Selfcraft.Core.Math;
using Selfcraft.Core.Meshing;
using Selfcraft.Core.Entities;
using Selfcraft.Core.Net;
using Selfcraft.Core.World;

namespace Selfcraft.Tests;

/// <summary>Die Laterne am Mast des Segelboots: anbringen, tauschen, Licht, Speichern, Zerlegen und ihr Platz zwischen Tauwerk, Segeln und Wimpel.</summary>
public static class BoatLanternTests
{
    private static readonly ushort Iron = Lanterns.Of(Metal.Iron).First, SmallGold = Lanterns.Of(Metal.Gold, Lining.Silver, true).First;

    [Test]
    public static void TheSailBoatCarriesALanternThatIsSwappedSavedAndGivenBack()
    {
        string dir;
        BlockPos feet;
        using (var g = new BoatServerTests.Game(keep: true))
        {
            (dir, feet) = (g.Dir, g.Feet);
            g.Stand();
            int id = g.Spawn(BoatKind.SailBoat);
            g.Hold(new ItemStack(Iron, 2));
            g.A.UseEntity(id);
            g.Until(() => g.A.BoatLanterns.GetValueOrDefault(id) == Iron && g.A.Inventory[0].Count == 1, "die eiserne hängt");
            Assert.True(g.A.Aboard is null, "nicht eingestiegen");
            g.B = g.Join("Bernd");
            g.Until(() => g.B.BoatLanterns.GetValueOrDefault(id) == Iron, "Bernd sieht sie beim Beitritt");

            // dieselbe noch einmal: Der Klick gehört dem Boot
            g.A.UseEntity(id);
            g.Until(() => g.A.Aboard is not null, "eingestiegen");
            Assert.Equal(1, g.A.Inventory[0].Count, "keine zweite verbraucht");
            g.A.BoatAction(BoatAct.Leave);
            g.Until(() => g.A.Aboard is null, "ausgestiegen");

            g.Server.ClearInventoryForTest("Anna");
            g.Stand();
            g.Hold(new ItemStack(SmallGold, 1));
            g.A.UseEntity(id);
            g.Until(() => g.A.BoatLanterns[id] == SmallGold && g.B.BoatLanterns[id] == SmallGold && g.Count(Iron) == 1, "getauscht, die eiserne kommt zurück");
            g.Server.ClearInventoryForTest("Anna");
            g.Until(() => g.Server.BoatsForTest().All(b => b.Resting), "das Boot ruht");
        }
        try
        {
            using var g = new BoatServerTests.Game(dir: dir, feet: feet, keep: true);
            g.Stand();
            g.Until(() => g.A.Boats.Count == 1, "das Boot ist wieder da");
            int id = g.Server.BoatsForTest().Single().Id;
            g.Until(() => g.A.BoatLanterns.GetValueOrDefault(id) == SmallGold, "mit seiner Laterne");
            g.Hold(new ItemStack(ItemIds.CrankSaw, 1));
            g.A.Attack(id);
            g.Until(() => g.Server.BoatsForTest().Length == 0 && g.Server.CountForTest(SmallGold) == 1, "beim Zerlegen zurück");
        }
        finally { MechanicsTests.Cleanup(dir); }
    }

    [Test]
    public static void FigureheadAndLanternHangSideBySide()
    {
        ushort bear = Selfcraft.Core.Content.TrophyIds.Figurehead;
        using var g = new BoatServerTests.Game();
        g.Stand();
        int id = g.Spawn(BoatKind.SailBoat);
        foreach (ushort item in new[] { bear, Iron })
        {
            g.Hold(new ItemStack(item, 1));
            g.A.UseEntity(id);
            g.Until(() => g.A.Inventory[0].IsEmpty, "angebracht");
        }
        g.Until(() => g.A.Figureheads.GetValueOrDefault(id) == bear && g.A.BoatLanterns.GetValueOrDefault(id) == Iron, "beide gemeldet");
    }

    [Test]
    public static void OnlyTheSailBoatHasTheSpot()
    {
        foreach (var def in Boats.All) Assert.Equal(def.Kind == BoatKind.SailBoat, def.Lantern is not null, def.Name);
        using var g = new BoatServerTests.Game();
        g.Stand();
        int id = g.Spawn(BoatKind.RowBoat);
        g.Hold(new ItemStack(Iron, 1));
        g.A.UseEntity(id);
        g.Until(() => g.A.Aboard is not null, "im Ruderboot sitzt man damit");
        Assert.Equal(1, g.Count(Iron), "die Laterne bleibt in der Hand");
    }

    [Test]
    public static void ItLightsTheDeckAgainstMonsters()
    {
        using var g = new BoatServerTests.Game();
        g.Stand();
        g.Server.SetTimeOfDayForTest(0);
        int id = g.Spawn(BoatKind.SailBoat);
        var deck = g.Boat().Position + new Vec3d(0, 0.4, 0);
        double dark = g.Server.BodyLightForTest(deck);
        g.Hold(new ItemStack(Iron, 1));
        g.A.UseEntity(id);
        g.Until(() => g.A.BoatLanterns.GetValueOrDefault(id) == Iron, "sie hängt");
        double lit = g.Server.BodyLightForTest(deck);
        Assert.True(Darkness.Is(dark) && !Darkness.Is(lit), $"an Deck erst {dark:0.0}, dann {lit:0.0}");
    }

    /// <summary>Jede Laterne hängt am Mast an, steckt in keinem Tau und keinem Segel und bleibt unter dem Wimpel, wohin er auch weht und wenn er bei Flaute hängt.</summary>
    [Test]
    public static void EveryLanternHasRoomAtTheMast()
    {
        var form = Models.Boat(BoatKind.SailBoat);
        var pennant = form.Pivot(BoatMover.Pennant);
        var flag = form.Boxes(BoatMover.Pennant);
        // Unterkante des Wimpels bis zu diesem Abstand vom Mast, wagerecht und um ein halbes Bogenmaß gesenkt (BoatRig.Sail)
        float Under(float far) => flag.Min(b => MathF.Min(b.Y0, b.Z0 * MathF.Cos(0.5f) > far ? 0 : b.Y0 * MathF.Cos(0.5f) - MathF.Min(b.Z1, far / MathF.Cos(0.5f)) * MathF.Sin(0.5f))) + pennant.Y;
        // Tauwerk und Mast in kleinen Schritten entlang jedes Stücks
        var rig = form.Boxes(BoatMover.Hull).Where(b => MathF.Max(b.Y0, b.Y1) > 40).SelectMany(Along).ToArray();
        var jib = form.Pivot(BoatMover.Jib);
        float head = jib.Y + form.Boxes(BoatMover.Jib).Max(b => b.Y1);
        foreach (ushort item in Lanterns.Items.Concat(Lanterns.SmallItems))
        {
            string name = ItemRegistry.Get(item).Name;
            var boxes = Models.LanternOnMast(item);
            foreach (var b in boxes) Assert.True(b.Y1 < Under(pennant.Z - b.Z0), $"{name}: unter dem Wimpel ({b.Y1:0.0} / {Under(pennant.Z - b.Z0):0.0})");
            Assert.True(boxes.Min(b => b.Y0) > head, $"{name}: über der Fock ({boxes.Min(b => b.Y0):0.0} / {head:0.0})");
            Assert.True(MathF.Abs(boxes.Max(b => b.Z1) + 15.1f) < 0.1f, $"{name}: am Mast");
            var stuck = rig.Where(p => boxes.Any(b => p.X > b.X0 && p.X < b.X1 && p.Y > b.Y0 && p.Y < b.Y1 && p.Z > b.Z0 && p.Z < b.Z1 && p.Z < -15.3f)).ToArray();
            Assert.True(stuck.Length == 0, $"{name}: steckt im Tauwerk bei {stuck.FirstOrDefault()}");
            var place = Boats.Get(BoatKind.SailBoat).Lantern!.Value * 16;
            Assert.True(place.X > boxes.Min(b => b.X0) && place.X < boxes.Max(b => b.X1) && place.Y > boxes.Min(b => b.Y0) && place.Y < boxes.Max(b => b.Y1)
                && place.Z > boxes.Min(b => b.Z0) && place.Z < boxes.Max(b => b.Z1), $"{name}: das Licht kommt aus ihr");
        }
    }

    /// <summary>Wer im Ausguck hockt, hat den Mast zwischen den Knien und die Füße auf der Saling, neben der Laterne; die Beine drehen nicht mit dem Blick.</summary>
    [Test]
    public static void TheLookoutSitsAroundTheMast()
    {
        const float mastZ = -14, cap = 1.5f; // Models.Boats.Wood: Mastmitte und der dickste Ring am Topp (Pixel)
        var def = Boats.Get(BoatKind.SailBoat);
        Assert.True(!def.IsCrow(3) && def.IsCrow(4) && !Boats.Get(BoatKind.Trawler).IsCrow(4), "nur der fünfte Platz des Segelboots");
        var at = def.Crow!.Value * 16;
        var (left, ahead, right) = (BoatMotion.Crow(3), BoatMotion.Crow(0), BoatMotion.Crow(-3));
        Assert.True(left.Twist > 0 && right.Twist == -left.Twist && ahead.Twist == 0, "der Rumpf folgt dem Blick ein Stück");
        Assert.True(left.FootRight == ahead.FootRight && right.FootLeft == ahead.FootLeft, "die Füße bleiben stehen");

        // die Beine liegen in einer Ebene, die um Splay nach außen zeigt; Maße der breiten und der schmalen Statur (PlayerShapes), dazu Platz für Rüstung
        foreach (var (hip, thigh, deep) in new[] { (0.13f, 0.1075f, 0.1225f), (0.11f, 0.09f, 0.107f) })
        {
            var way = new Vector2(MathF.Sin(ahead.Splay), -MathF.Cos(ahead.Splay)); // rechtes Bein von oben: rechts, nach hinten
            var side = new Vector2(-way.Y, way.X);
            var root = new Vector2((float)at.X + hip * 16, (float)at.Z);
            float gap = MathF.Abs(Vector2.Dot(new Vector2(0, mastZ) - root, side)) - thigh * 16 - cap;
            Assert.True(gap > 0.6f, $"Bein und Mast: {gap:0.00} Pixel Platz");

            var foot = root + way * (-ahead.FootRight.Z / MathF.Cos(ahead.Splay) * 16);
            var yard = Models.Boat(BoatKind.SailBoat).Boxes(BoatMover.Hull).Single(b => MathF.Abs(b.Y1 - (float)at.Y) < 0.4f && b.X1 - b.X0 > 5 && b.Z1 - b.Z0 < 2);
            Assert.True(foot.X < yard.X1 && foot.Y > yard.Z0 - 1 && foot.Y < yard.Z1 + 1, $"der Fuß steht auf der Saling ({foot} / {yard.X1:0.0})");
            foreach (ushort item in Lanterns.Items.Concat(Lanterns.SmallItems))
                foreach (var b in Models.LanternOnMast(item).Where(b => b.Y1 > at.Y && b.Y0 < at.Y + 2))
                    for (float t = -deep + 0.024f; t <= deep + 0.051f; t += 0.02f)
                        for (float u = -1; u <= 1; u += 0.25f)
                        {
                            var p = foot + way * t * 16 + side * u * (thigh - 0.017f) * 16;
                            Assert.True(!(p.X > b.X0 && p.X < b.X1 && p.Y > b.Z0 && p.Y < b.Z1), $"{ItemRegistry.Get(item).Name}: der Fuß steckt darin bei {p}");
                        }
        }
    }

    /// <summary>Punkte auf der Mittellinie eines Stücks, längs seiner langen Seite, im Rahmen des Boots.</summary>
    private static IEnumerable<Vector3> Along(ModelBox b)
    {
        const float rad = MathF.PI / 180;
        var about = new Vector3(b.Ox, b.Oy, b.Oz);
        var turn = Matrix4x4.CreateRotationX(b.RotX * rad) * Matrix4x4.CreateRotationY(b.RotY * rad) * Matrix4x4.CreateRotationZ(b.RotZ * rad);
        Vector3 lo = new(b.X0, b.Y0, b.Z0), hi = new(b.X1, b.Y1, b.Z1), mid = (lo + hi) / 2, size = hi - lo;
        var axis = size.X >= size.Y && size.X >= size.Z ? Vector3.UnitX : size.Y >= size.Z ? Vector3.UnitY : Vector3.UnitZ;
        float length = Vector3.Dot(size, axis);
        for (float t = -length / 2; t <= length / 2; t += 0.25f) yield return Vector3.Transform(mid + axis * t - about, turn) + about;
    }

    [Test]
    public static void ItDoesNotFlicker()
    {
        var found = new List<string>();
        foreach (var item in new[] { Iron, Lanterns.Of(Metal.Copper, Lining.Gold).First, Lanterns.Of(Metal.Brass, small: true).First, SmallGold })
        {
            var m = new MeshData();
            Models.Emit(m, Models.LanternOnMast(item), 0, 0, 0, 1, 0);
            found.AddRange(FlickerTests.Pairs(m, [.. Enumerable.Range(0, m.VertexCount / 4).Select(q => "#" + q / 6)]).Select(h => ItemRegistry.Get(item).Name + ": " + h));
        }
        Assert.True(found.Count == 0, $"{found.Count} Paare: {string.Join("; ", found.Take(6))}");
    }
}
