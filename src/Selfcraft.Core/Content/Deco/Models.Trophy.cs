using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Paket Bauen und Deko, Teil „Trophy“: die Formen. Geschnitzt wird mit <see cref="Carving"/>, gebaut wird jede Form nur einmal.
/// </summary>
public static partial class Models
{
    private static readonly Dictionary<(int What, int A, int B), ModelBox[]> TrophyShapes = [];

    private static ModelBox[] TrophyShape((int What, int A, int B) key, System.Func<List<ModelBox>> build)
    {
        lock (TrophyShapes)
        {
            if (TrophyShapes.TryGetValue(key, out var known)) return known;
            if (TrophyShapes.Count > 600) TrophyShapes.Clear(); // Fische jeder Größe an jeder Wand: nicht endlos sammeln
            // um die Blockmitte entflimmert, so wie Prüfung und Ding in der Hand rechnen: Bei fast gleich schrägen Flächen zählt der Ursprung
            var around = Spread([.. build().Select(b => Moved(b, -8))]);
            return TrophyShapes[key] = [.. around.Select(b => Moved(b, 8))];
        }

        static ModelBox Moved(ModelBox b, float by) => b with
        {
            X0 = b.X0 + by, Y0 = b.Y0 + by, Z0 = b.Z0 + by, X1 = b.X1 + by, Y1 = b.Y1 + by, Z1 = b.Z1 + by, Ox = b.Ox + by, Oy = b.Oy + by, Oz = b.Oz + by,
        };
    }

    // ---------------- Geweihhalterung ----------------

    /// <summary>Das geschnitzte Schild, vorn +Z, an der Wand bei z = 0, in die Richtung der Wand gedreht.</summary>
    internal static IReadOnlyList<ModelBox> TrophyMountModel(ushort id)
    {
        if (TrophyIds.MountFacing(id) == 0)
            return TrophyShape((0, TrophyIds.MountShape(id), 0), () =>
            {
                var c = new Carving();
                MountCarving(c, TrophyIds.MountShape(id));
                return c.Boxes();
            });
        // das fertig entflimmerte Schild nach Norden als Ganzes gedreht: je Richtung für sich entflimmert fiele es verschieden aus
        var turned = new Carving();
        foreach (var box in Block(TrophyIds.MountFacingBase(id))!) turned.Add(box);
        return [.. turned.Faced(TrophyIds.MountFacing(id))];
    }

    /// <summary>Was an der Halterung hängt, vor dem Schild.</summary>
    private static void TrophyShown(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        if (items.Count == 0 || items[0].IsEmpty) return;
        ushort id = items[0].Id;
        int facing = TrophyIds.MountFacing(block), extra = items[0].Extra;
        if (id == ItemIds.Antler)
            list.AddRange(TrophyShape((1, facing, 0), () =>
            {
                var c = new Carving();
                TrophyAntlers(c);
                return c.Faced(facing);
            }));
        else if (Content.Animals.AntlerGrowth.Is(id)) // das Geweih eines anderen Hirsches in seiner eigenen Form und Größe
            list.AddRange(TrophyShape((1, facing, id), () => [.. HungAntlers(id, facing)]));
        else if (Content.Herdbook.Trophies.Of(items[0]) is not null) list.AddRange(HungTrophy(items[0], facing)); // Kopf eines Tiers (Content/Herdbook)
        else if (MonsterLoot.TrophyKind(id) is { } monster) list.AddRange(TrophyOnMount(monster, facing)); // Models.MonsterLoot.cs
        else if (TrophyIds.FishOf(id) is { } fish)
            // so groß, wie er war: ein kapitaler reicht über das Schild hinaus
            list.AddRange(TrophyShape((2 + (int)fish.Kind * 4 + facing, id, extra), () =>
            {
                var caught = CatchOf(fish.Kind);
                float size = System.Math.Clamp(13f * (float)FishItems.SizeOf(extra), 10, 18), s = size / caught.Length;
                var shift = new Vector3(0, -s * ((caught.Low + caught.High) / 2 - 8), 1.45f - (8 + s * (caught.Back - 8)));
                var boxes = new List<ModelBox>();
                Mounted(boxes, caught, s, shift, facing);
                return boxes;
            }));
        else if (BodyOf(id) is { Count: > 0 } body)
        {
            var shown = new List<ModelBox>();
            Hang(shown, body, ItemRegistry.Shield(id) is not null ? 10 : 15);
            list.AddRange(TurnFront(facing, shown));
        }
    }

    /// <summary>Flach ans Schild: die dünne Seite nach vorn, höchstens <paramref name="size"/> Pixel breit und hoch, um die Mitte.</summary>
    private static void Hang(List<ModelBox> list, IReadOnlyList<ModelBox> body, float size, float most = 1.2f)
    {
        var (x0, y0, z0, x1, y1, z1) = Bounds(body);
        if (x1 - x0 < z1 - z0) // die dünne Seite zeigt zur Seite: erst drehen
        {
            body = TurnFront(1, body);
            (x0, y0, z0, x1, y1, z1) = Bounds(body);
        }
        float s = System.Math.Min(size / (16 * System.Math.Max(x1 - x0, y1 - y0)), most);
        Place(list, body, 8 - 8 * (x0 + x1) * s, 8 - 8 * (y0 + y1) * s, 1.9f - 16 * z0 * s, s);
    }

    // ---------------- Galionsfigur ----------------

    /// <summary>Der geschnitzte Sockel am Boden, oben bei y = 3.</summary>
    internal static IReadOnlyList<ModelBox> FigureheadStand() => TrophyShape((-1, 0, 0), () =>
    {
        var c = new Carving();
        CarvedPlinth(c);
        return c.Boxes();
    });

    /// <summary>Halsansatz und Kopf je Figur (Bär, Zahnrad, Sirene, Schädel, Wolf), am Boden und am Bug.</summary>
    private static (Vector3 Base, Vector3 Head) FigureheadPose(int kind, bool bow) => bow
        ? (new(8, 3, 5), kind switch { 0 => new(8, 10.2f, 14.4f), 1 => new(8, 11, 13), 2 => new(8, 12, 14.1f), 3 => new(8, 10, 14), _ => new(8, 10.4f, 14.8f) })
        : kind switch
        {
            0 => (new(8, 3, 6), new(8, 11.8f, 8.4f)),
            1 => (new(8, 3, 7), new(8, 12.4f, 8.6f)),
            2 => (new(8, 3, 6.4f), new(8, 14, 7.8f)),
            3 => (new(8, 3, 7.4f), new(8, 11.6f, 8.8f)),
            _ => (new(8, 3, 6), new(8, 12, 8)),
        };

    /// <summary>Die Figur um (8, 8) in x und z, auf dem Sockel, das Gesicht in Richtung <paramref name="facing"/> (0: +Z).</summary>
    private static IReadOnlyList<ModelBox> FigureheadFigure(int kind, int facing) => TrophyShape((-2, kind, facing & 3), () =>
    {
        var c = new Carving();
        var (b, h) = FigureheadPose(kind, false);
        Figurehead(c, kind, b, h, false);
        return c.Faced(facing);
    });

    /// <summary>In der Hand und im Fach: Sockel samt Figur.</summary>
    private static IReadOnlyList<ModelBox> FigureheadItem(ushort id) => [.. FigureheadStand(), .. FigureheadFigure(WoodVariants.Oak(id) - TrophyIds.Figurehead, 0)];

    /// <summary>Am Boden: die Figur auf dem Sockel, in die Richtung, die im Extra steht.</summary>
    private static void FigureShown(List<ModelBox> list, ushort block, IReadOnlyList<ItemStack> items)
    {
        if (items.Count == 0 || items[0].IsEmpty) return;
        list.AddRange(WoodVariants.Retile(FigureheadFigure(WoodVariants.Oak(block) - TrophyIds.Figurehead, items[0].Extra), WoodVariants.Of(block)));
    }

    /// <summary>
    /// Am Bug des Segelboots, in Pixeln des Boots: Gesicht nach vorn (−Z), weit vorgeneigt vor dem Vordersteven, damit das Vorstag hinter dem Kopf
    /// bleibt; am Steven zwei geschnitzte Wangen mit Voluten.
    /// </summary>
    public static List<ModelBox> FigureheadOnBow(ushort item)
    {
        int kind = WoodVariants.Oak(item) - TrophyIds.Figurehead;
        return [.. WoodVariants.Retile(TrophyShape((-3, kind, 0), () =>
        {
            const float Scale = 1.12f;
            var figure = new Carving();
            var (b, h) = FigureheadPose(kind, true);
            Figurehead(figure, kind, b, h, true);
            var around = Quaternion.CreateFromAxisAngle(Vector3.UnitY, System.MathF.PI);
            // der Halsansatz b kommt auf den Steven, gut eine halbe Elle über dem Wasser
            var boxes = figure.Boxes(Scale, around, new Vector3(0, 7, -40.2f) - Vector3.Transform(b * Scale, around));
            var saddle = new Carving();
            int dark = Wood(DecoPack.TrophyWoodDark), mid = Wood(DecoPack.TrophyWoodMid);
            foreach (float x in (float[])[-1.7f, 1.7f])
            {
                saddle.Taper([new(x, 10.6f, -41), new(x, 7.6f, -38), new(x, 4.6f, -35.2f), new(x, 3, -34), new(x, 2, -35), new(x, 2.8f, -35.9f), new(x, 3.6f, -35.3f)],
                    [1.4f, 2.0f, 2.0f, 1.6f, 1.2f, 1.0f, 0.7f], dark);
                saddle.Taper([new(x * 1.2f, 9.4f, -40), new(x * 1.2f, 7, -37.5f), new(x * 1.2f, 4.6f, -35.4f)], [0.5f, 0.6f, 0.5f], mid);
            }
            saddle.Boxes(boxes);
            return boxes;
        }), WoodVariants.Of(item))]; // geschnitzt aus dem Holz des Gegenstands
    }

    // ---------------- Ausgestopfte Fische ----------------

    /// <summary>Der Fisch auf seinem Brett, das Brett auf einem kleinen Fuß.</summary>
    internal static IReadOnlyList<ModelBox> StuffedFishForm(FishKind kind) => TrophyShape((-4, (int)kind, 0), () =>
    {
        var caught = CatchOf(kind);
        float foot = caught.Low - 1.2f;
        var list = new List<ModelBox>();
        Mounted(list, caught, 1, new Vector3(0, -foot, 0), 0);
        var c = new Carving();
        float z = caught.Back;
        c.Span(4.2f, 0, z - 1.2f, 11.8f, 0.7f, z + 2.2f, Wood(DecoPack.TrophyWoodDark));
        c.Span(4.8f, 0.7f, z - 0.7f, 11.2f, 1.05f, z + 1.6f, Wood(DecoPack.TrophyWoodMid));
        c.Span(6.6f, 1.05f, z - 0.2f, 9.4f, 1.6f, z + 0.9f, Wood(DecoPack.TrophyWoodDark));
        c.Boxes(list);
        return list;
    });
}
