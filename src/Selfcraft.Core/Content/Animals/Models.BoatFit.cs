using System.Collections.Concurrent;
using System.Numerics;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Was auf den Stellplätzen der Boote steht (<see cref="BoatFittings"/>), in Pixeln, Mitte des Stellplatzes am Boden im Ursprung, vorne ist −Z: Sitzbank,
/// Anbindepfosten, und Truhe, Kiste oder Korb verkleinert auf Lagerhölzern und festgezurrt.
/// </summary>
public static partial class Models
{
    /// <summary>Halbe Breite des Segelboots an der Reling bei dieser Stelle (Pixel) und wie stark sie sich dort ändert.</summary>
    public static (float X, float Slope) SailBoatSide(float z) => (WidthAt(SailHigh, z), (WidthAt(SailHigh, z + 1) - WidthAt(SailHigh, z - 1)) / 2);

    private static readonly ConcurrentDictionary<(BoatKind Kind, int Slot, ushort Item), IReadOnlyList<ModelBox>> FittingForms = new();
    private static readonly ConcurrentDictionary<BoatKind, List<Plane>> HullPlanes = new();

    /// <summary>
    /// Ein Stück Ausbau an seinem Stellplatz, im Rahmen des Boots (Pixel). Je Stellplatz eine eigene Form: Keine Fläche fällt mit einer des Rumpfs zusammen.
    /// </summary>
    public static IReadOnlyList<ModelBox> BoatFitting(BoatKind kind, int slot, ushort item) => FittingForms.GetOrAdd((kind, slot, item), _ =>
    {
        var at = BoatFittings.SlotAt(kind, slot);
        float x = (float)at.X * 16, y = (float)at.Y * 16, z = (float)at.Z * 16;
        var form = item switch { AnimalIds.BoatSeat => SeatForm(), AnimalIds.TiePost => TiePostForm(), _ => LashedLoad(item) };
        var hull = HullPlanes.GetOrAdd(kind, k => [.. Boat(k).Boxes(BoatMover.Hull).SelectMany(b => Enumerable.Range(0, Faces.Length).Where(f => (b.Hide >> f & 1) == 0).Select(f => FaceOf(b, f, 4, 0)))]);
        return SeparateThin([.. form.Select(b => b with { X0 = b.X0 + x, X1 = b.X1 + x, Y0 = b.Y0 + y, Y1 = b.Y1 + y, Z0 = b.Z0 + z, Z1 = b.Z1 + z, Ox = b.Ox + x, Oy = b.Oy + y, Oz = b.Oz + z })], hull);
    });

    /// <summary>Bank und Pfosten als Gegenstand: größer als an Bord, damit sie ihr Fach füllen.</summary>
    public static IReadOnlyList<ModelBox>? BoatFittingItem(ushort item)
    {
        if (item is not (AnimalIds.BoatSeat or AnimalIds.TiePost)) return null;
        var list = new List<ModelBox>();
        bool seat = item == AnimalIds.BoatSeat;
        Place(list, seat ? SeatForm() : TiePostForm().Select(b => b with { Z0 = b.Z0 + 2.6f, Z1 = b.Z1 + 2.6f, Oz = b.Oz + 2.6f }), 8, seat ? 4.5f : 0.6f, 8, seat ? 1.6f : 1.14f);
        return Separate(list);
    }

    private static int Plank(int tile) => BoatTiles.Of(tile);

    /// <summary>Drei Bretter auf zwei Wangen mit Kufen, dazwischen ein Steg; die Bretter sind gedübelt und an den Enden mit Tau umwickelt.</summary>
    private static List<ModelBox> SeatForm()
    {
        var l = new List<ModelBox>();
        int k = 0;
        foreach (var (z0, z1) in ((float, float)[])[(-4.2f, -1.55f), (-1.35f, 1.35f), (1.55f, 4.2f)])
            l.Add(new(-3.9f, 2.2f, z0, 3.9f, 3.2f, z1, Plank(BoatTiles.Floor), Plank(BoatTiles.LogEnd), Grain: 0, Du: 3 * k++));
        foreach (int s in (int[])[-1, 1])
        {
            float x0 = s > 0 ? 2.2f : -3.1f;
            l.Add(new(x0, 0.6f, -3.3f, x0 + 0.9f, 2.2f, 3.3f, Plank(BoatTiles.Frame), Grain: 2));
            foreach (float z in (float[])[-3.7f, 2.2f]) l.Add(new(x0 - 0.35f, 0, z, x0 + 1.25f, 0.7f, z + 1.5f, Plank(BoatTiles.Frame), Grain: 0));
            foreach (float z in (float[])[-3.15f, -0.25f, 2.65f]) l.Add(new(x0 + 0.2f, 3.1f, z, x0 + 0.7f, 3.32f, z + 0.5f, Plank(BoatTiles.LogEnd)));
            float cord = s > 0 ? 3.25f : -3.75f;
            l.Add(new(cord, 3.1f, -4.35f, cord + 0.5f, 3.4f, 4.35f, Plank(BoatTiles.Cord), Grain: 2));
            foreach (float z in (float[])[-4.4f, 4.1f]) l.Add(new(cord, 2.0f, z, cord + 0.5f, 3.3f, z + 0.3f, Plank(BoatTiles.Cord), Grain: 1));
        }
        l.Add(new(-2.3f, 0.95f, -0.45f, 2.3f, 1.75f, 0.45f, Plank(BoatTiles.Frame), Grain: 0));
        return l;
    }

    /// <summary>So hoch über dem Boden und so weit vor der Mitte des Stellplatzes sitzt das Seil am Pfosten (Pixel).</summary>
    public static readonly Vector3 TiePoint = new(0, 8.6f, -2.6f);

    /// <summary>Ein kräftiger Pfosten auf einer Bohle, mit Streben, Belegnagel, drei Schlägen Tau und einem aufgeschossenen Rest daran.</summary>
    private static List<ModelBox> TiePostForm()
    {
        const float z = -2.6f;
        int wood = Plank(BoatTiles.Frame), end = Plank(BoatTiles.LogEnd), cord = Plank(BoatTiles.Cord), dark = Plank(BoatTiles.Lagging);
        var l = new List<ModelBox>
        {
            new(-3.4f, 0, z - 1.7f, 3.4f, 0.8f, z + 1.7f, wood, end, Grain: 0),
            new(-1.7f, 0, z - 2.9f, 1.7f, 0.65f, z + 4.4f, wood, end, Grain: 2),
            new(-1.1f, 0.8f, z - 1.1f, 1.1f, 11.6f, z + 1.1f, wood, end, Grain: 1),
            new(-1.45f, 11.5f, z - 1.45f, 1.45f, 12.2f, z + 1.45f, dark, end),
            new(-0.95f, 12.2f, z - 0.95f, 0.95f, 12.8f, z + 0.95f, dark, end),
            new(-3.1f, 9.55f, z - 0.42f, 3.1f, 10.4f, z + 0.42f, dark, end, Grain: 0),
        };
        foreach (int s in (int[])[-1, 1]) // Streben quer, Köpfe des Belegnagels
        {
            l.Add(Turned(new Vector3(s * 1.95f, 2.1f, z), new Vector3(0.38f, 0, 0), new Vector3(-s * 1.05f, 1.55f, 0), new Vector3(0, 0, 0.5f), wood));
            l.Add(new(s > 0 ? 2.7f : -3.25f, 9.4f, z - 0.58f, s > 0 ? 3.25f : -2.7f, 10.55f, z + 0.58f, dark));
        }
        l.Add(Turned(new Vector3(0, 2.1f, z + 2.0f), new Vector3(0.5f, 0, 0), new Vector3(0, 1.55f, -1.05f), new Vector3(0, 0.3f, 0.45f), wood));
        for (int i = 0; i < 3; i++) // Schläge um den Pfosten, jeder ein wenig verdreht
        {
            float y = 7.1f + i * 0.72f, r = 1.42f - 0.05f * i;
            l.Add(new(-r, y, z - r, r, y + 0.62f, z + r, cord, RotY: i * 5 - 5, Oz: z, Grain: 0));
        }
        // der aufgeschossene Rest hängt am Belegnagel: ein länglicher Ring aus Tau
        foreach (var (x, y, w, h) in ((float, float, float, float)[])[(1.55f, 9.0f, 0.5f, 0.55f), (1.35f, 5.2f, 0.45f, 3.9f), (2.55f, 5.2f, 0.45f, 3.9f), (1.55f, 4.75f, 1.2f, 0.55f), (2.2f, 9.0f, 0.5f, 0.55f)])
            l.Add(new(x, y, z + 0.5f, x + w, y + h, z + 1.05f, cord, Grain: h > 1 ? 1 : 0));
        l.Add(new(1.2f, 7.2f, z + 0.42f, 3.15f, 7.95f, z + 1.15f, cord, Grain: 0));
        return l;
    }

    /// <summary>Truhe, Kiste oder Korb, wie der Block aussieht, nur kleiner: auf zwei Lagerhölzern, an jeder Seite mit Tau am Boden festgezurrt.</summary>
    private static List<ModelBox> LashedLoad(ushort item)
    {
        const float scale = BoatFittings.LoadScale, lift = 0.6f;
        var form = Block(item) ?? [new ModelBox(1, 0, 1, 15, 14, 15, BlockRegistry.Get(item).TileSide)];
        var l = new List<ModelBox>();
        Place(l, form.Select(b => b with { X0 = b.X0 - 8, X1 = b.X1 - 8, Z0 = b.Z0 - 8, Z1 = b.Z1 - 8, Ox = b.Ox - 8, Oz = b.Oz - 8 }), 0, lift, 0, scale);
        float x1 = l.Where(b => b is { RotX: 0, RotY: 0, RotZ: 0 }).Max(b => b.X1), top = l.Max(b => b.Y1);
        foreach (float z in (float[])[-2.9f, 1.9f]) l.Add(new(-x1 - 0.15f, 0, z, x1 + 0.15f, lift + 0.05f, z + 1, Plank(BoatTiles.Frame), Plank(BoatTiles.LogEnd), Grain: 0));
        foreach (int s in (int[])[-1, 1])
        {
            float x = s * (x1 + 0.1f), grip = lift + (top - lift) * 0.52f;
            foreach (int f in (int[])[-1, 1])
            {
                Vector3 a = new(x, grip, 0), b = new(x + s * 0.1f, 0.35f, f * 3.1f), way = (b - a) / 2;
                l.Add(Turned((a + b) / 2, new Vector3(0.17f, 0, 0), way, Vector3.Normalize(Vector3.Cross(new Vector3(1, 0, 0), way)) * 0.17f, Plank(BoatTiles.Cord)));
                l.Add(new(x - 0.22f, 0, f * 3.1f - 0.35f, x + 0.18f, 0.55f, f * 3.1f + 0.35f, Plank(BoatTiles.Brass)));
            }
            l.Add(new(x - 0.24f, grip - 0.4f, -0.45f, x + 0.2f, grip + 0.4f, 0.45f, Plank(BoatTiles.Cord), Grain: 0)); // der Knoten am Griff
        }
        return l;
    }
}
