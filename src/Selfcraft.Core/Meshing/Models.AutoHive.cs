using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Automatikbeute (<see cref="AutoHives"/>), wie die übrigen Bienenstöcke gebaut (Models.Hives.cs): vorn ist +Z. Auf Beinen steht ein Gehäuse aus Edelstahl
/// und Glas, unten der flache Honigtank mit dem Hahn, darüber die acht Waben, vorn dazwischen das Flugloch, auf dem Dach vorn ein Lämpchen. Waben, Honig, Eimer
/// und Bienen kommen aus dem, was der Server meldet.
/// </summary>
public static partial class Models
{
    private const float AutoX0 = 1.3f, AutoX1 = 14.7f, AutoZ0 = 1.3f, AutoZ1 = 12.5f, AutoTank = 5.6f, AutoRoom = 8.6f, AutoTop = 14;

    private static List<ModelBox> AutoHiveBody(bool on)
    {
        int steel = St(Stainless.TileBrushed), edge = St(Stainless.TileEdge), bolt = St(Stainless.TileFitting), seal = St(Stainless.TileSeal), back = Ap(Apiary.TileSteel),
            glass = Glazing.Tile(Glazing.TileClear), hole = Hv(Hives.TileHole);
        var l = new List<ModelBox>();
        // Eckpfosten bis zum Boden, unten mit Tellern
        foreach (float x in new[] { AutoX0, AutoX1 - 1 })
            foreach (float z in new[] { AutoZ0, AutoZ1 - 1 })
            {
                l.Add(new(x, 0.5f, z, x + 1, AutoTop, z + 1, edge));
                l.Add(new(x - 0.3f, 0, z - 0.3f, x + 1.3f, 0.6f, z + 1.3f, bolt));
            }
        // Pumpe und Steuerung unter dem Tank, hinter Lüftungsschlitzen; ein Rohr führt hinauf
        l.Add(new(3.4f, 1.2f, 2, 12.6f, 4.8f, 8.2f, steel, TopTile: edge));
        l.Add(new(4, 1.8f, 8.1f, 8.4f, 4.2f, 8.35f, St(Stainless.TileGrille)));
        l.Add(new(9.6f, 2.4f, 8.1f, 11.4f, 3.6f, 8.4f, seal));
        // Boden des Tanks, Boden des Wabenraums, Rückwand
        l.Add(new(AutoX0 + 0.05f, AutoTank - 0.7f, AutoZ0 + 0.05f, AutoX1 - 0.05f, AutoTank, AutoZ1 - 0.05f, edge, TopTile: steel));
        l.Add(new(AutoX0 + 0.05f, AutoRoom - 0.4f, AutoZ0 + 0.05f, AutoX1 - 0.05f, AutoRoom, AutoZ1 - 0.05f, edge, TopTile: steel));
        l.Add(new(AutoX0 + 1, AutoTank, AutoZ0 + 0.1f, AutoX1 - 1, AutoRoom - 0.4f, AutoZ0 + 0.7f, steel));
        l.Add(new(AutoX0 + 1, AutoRoom, AutoZ0 + 0.1f, AutoX1 - 1, AutoTop, AutoZ0 + 0.7f, back));
        // Scheiben: rundum am Tank, darüber links, rechts und vorn
        foreach (var (y0, y1, front) in new[] { (AutoTank, AutoRoom - 0.4f, AutoTank), (AutoRoom, AutoTop, AutoRoom + 0.9f) })
        {
            foreach (float x in new[] { AutoX0 + 0.2f, AutoX1 - 0.4f }) l.Add(new(x, y0, AutoZ0 + 1, x + 0.2f, y1, AutoZ1 - 1, glass));
            l.Add(new(AutoX0 + 1, front, AutoZ1 - 0.4f, AutoX1 - 1, y1, AutoZ1 - 0.2f, glass));
        }
        // Flugloch: ein dunkler Schlitz in einer Leiste, davor das Brett
        l.Add(new(AutoX0 + 1, AutoRoom, AutoZ1 - 0.7f, 4.6f, AutoRoom + 0.9f, AutoZ1 + 0.1f, steel));
        l.Add(new(11.4f, AutoRoom, AutoZ1 - 0.7f, AutoX1 - 1, AutoRoom + 0.9f, AutoZ1 + 0.1f, steel));
        l.Add(new(4.6f, AutoRoom, AutoZ1 - 0.9f, 11.4f, AutoRoom + 0.7f, AutoZ1 - 0.4f, hole));
        l.Add(new(4.6f, AutoRoom + 0.7f, AutoZ1 - 0.7f, 11.4f, AutoRoom + 0.9f, AutoZ1 + 0.1f, steel));
        l.Add(new(3.8f, AutoRoom - 0.35f, AutoZ1 - 0.05f, 12.2f, AutoRoom - 0.05f, AutoZ1 + 1.9f, edge));
        // Hahn mitten über dem Eimer
        l.Add(new(7.2f, AutoTank + 0.1f, AutoZ1 - 0.2f, 8.8f, AutoTank + 1.5f, AutoZ1 + 0.8f, bolt));
        l.Add(new(7.5f, AutoTank - 0.6f, AutoZ1 + 0.1f, 8.5f, AutoTank + 1.1f, AutoZ1 + 1.1f, edge));
        l.Add(new(8.8f, AutoTank + 0.6f, AutoZ1 + 0.15f, 10.6f, AutoTank + 1, AutoZ1 + 0.55f, seal));
        // Dach, mit Dichtung aufgesetzt; vorn das Lämpchen
        l.Add(new(AutoX0 + 0.1f, AutoTop, AutoZ0 + 0.1f, AutoX1 - 0.1f, AutoTop + 0.3f, AutoZ1 - 0.1f, seal));
        l.Add(new(0.9f, AutoTop + 0.3f, 0.9f, 15.1f, AutoTop + 1.2f, AutoZ1 + 0.6f, edge, TopTile: steel));
        l.Add(new(2.2f, AutoTop + 1.2f, 2.2f, 13.8f, AutoTop + 1.7f, AutoZ1 - 0.8f, steel));
        l.Add(new(12.2f, AutoTop + 0.45f, AutoZ1 + 0.5f, 13.6f, AutoTop + 1.05f, AutoZ1 + 0.85f, St(on ? Stainless.TileLampOn : Stainless.TileLampOff)));
        // Stutzen hinten, genau in der Mitte: Dort setzt ein Rohr an
        l.Add(new(6.4f, 6.4f, 0, 9.6f, 9.6f, 0.7f, bolt));
        l.Add(new(6.9f, 6.9f, 0.6f, 9.1f, 9.1f, AutoZ0 + 0.2f, edge));
        return l;
    }

    /// <summary>Die Waben mit der Kante nach vorn an ihren Leisten; je voller, desto dicker.</summary>
    private static void AutoCombs(List<ModelBox> l, Func<int, FrameLook> look)
    {
        const float pitch = 1.34f, from = 8 - pitch * AutoHives.Combs / 2;
        for (int i = 0; i < AutoHives.Combs; i++)
        {
            float x = from + (i + 0.5f) * pitch;
            l.Add(new(x - 0.2f, AutoTop - 0.55f, AutoZ0 + 0.9f, x + 0.2f, AutoTop - 0.15f, AutoZ1 - 1, St(Stainless.TileFitting)));
            var (half, side, top) = CombLook(look(i) is FrameLook.None ? FrameLook.Drawn : look(i));
            half *= 0.92f;
            l.Add(new(x - half, AutoRoom + 0.5f, AutoZ0 + 1.2f, x + half, AutoTop - 0.5f, AutoZ1 - 1.4f, Hv(side), TopTile: Hv(top), Zoom: 2));
        }
    }

    private static void AutoHiveContents(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        var l = new List<ModelBox>();
        AutoCombs(l, i => Hives.LookAt(items, 0, i));
        var tank = AutoHives.TankOf(items);
        int honey = Hv(Hives.TileHoneyTop);
        if (tank.Tenths > 0)
            l.Add(new(AutoX0 + 0.5f, AutoTank + 0.04f, AutoZ0 + 0.8f, AutoX1 - 0.5f, AutoTank + 0.2f + (AutoRoom - AutoTank - 0.8f) * tank.Tenths / (AutoHives.TankLiters * 10f), AutoZ1 - 0.5f,
                HoneyTile(tank.Sort, honey)));
        if (tank.Bucket > 0) PressBucket(l, tank.Bucket - 1, HoneyTile(tank.Tapped, honey));
        var view = Hives.View(items);
        int strength = view.Strength;
        for (int i = 0; i < strength * 3; i++)
        {
            float x = 4.4f + 7.2f * MfRand(93, i, 0), turn = 360 * MfRand(93, i, 1), up = MfRand(93, i, 2);
            if (i % 3 == 0) // vor dem Flugloch, aber nicht bei Kälte
            {
                if (view.Resting) continue;
                float z = AutoZ1 + 0.5f + up;
                l.Add(new(x - 0.2f, AutoRoom - 0.05f, z - 0.38f, x + 0.2f, AutoRoom + 0.33f, z + 0.38f, Hv(Hives.TileBee), RotY: turn, Ox: x, Oz: z));
            }
            else l.Add(new(x - 0.2f, AutoRoom + 1.2f + 3 * up, AutoZ1 - 0.75f, x + 0.2f, AutoRoom + 1.9f + 3 * up, AutoZ1 - 0.45f, Hv(Hives.TileBee))); // drinnen an der Scheibe
        }
        list.AddRange(Facing(Modern.FacingOf(block), l));
    }

    private static List<ModelBox> AutoHiveItem()
    {
        var l = AutoHiveBody(false);
        AutoCombs(l, _ => FrameLook.Drawn);
        return l;
    }
}
