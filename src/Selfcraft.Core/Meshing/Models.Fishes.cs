using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle der Gruppe „Fische“ (<see cref="Fishes"/>): ganze Fische aus ihren Figuren (<see cref="FishPaint"/>), Filets und Gräten.</summary>
public static partial class Models
{
    /// <summary>Oberflächen der Gruppe hinter denen der neun Arten.</summary>
    internal const int FishFlesh = 36, FishFried = 37, FishBone = 38, FishSkin = 39;

    private static readonly Dictionary<ushort, IReadOnlyList<ModelBox>> FishItemForms = [];

    private static int FishTile(int k) => Modern.Tile(ModernGroup.Fishes, k);

    /// <summary>Der ganze Fisch als Gegenstand für das Paket Water, das die späteren Arten hat.</summary>
    internal static IReadOnlyList<ModelBox>? FishForm(ushort id) => Fishes.OfItem(id) is null ? null : FishesItem(id);

    /// <summary>Form in der Welt; null zeichnet den Kasten des Blocks.</summary>
    private static IReadOnlyList<ModelBox>? FishesBlock(ushort id) => null;

    /// <summary>Form in der Hand und im Symbol; null nimmt bei Blöcken die Form in der Welt, bei Gegenständen ein Klötzchen.</summary>
    private static IReadOnlyList<ModelBox>? FishesItem(ushort id)
    {
        lock (FishItemForms)
        {
            if (FishItemForms.TryGetValue(id, out var form)) return form;
            var list = Fishes.OfItem(id) is { } fish ? FishPaint.Of(fish.Kind).Upright() : id switch
            {
                ItemIds.RawFillet => FishFillet(FishFlesh, FishSkin),
                ItemIds.FriedFillet => FishFillet(FishFried, FishFried),
                ItemIds.FishBones => FishBones(),
                _ => null,
            };
            if (list is null) return null;
            // die ganzen Fische sitzen schon mittig: Verschieben risse Form und Bild auseinander
            return FishItemForms[id] = Spread(Fishes.OfItem(id) is null ? FdCentre(list) : list);
        }
    }

    /// <summary>
    /// Ein Filet: vorn dick und rund, zum Schwanz hin schmal, auf der Haut liegend. Gebraten hat es sich gewölbt, und an der dicken Seite
    /// blättert das Fleisch auf.
    /// </summary>
    private static List<ModelBox> FishFillet(int flesh, int skin)
    {
        int meat = FishTile(flesh), under = FishTile(skin);
        var l = new List<ModelBox>
        {
            new(2.6f, 0, 5.2f, 11.4f, 0.6f, 10.9f, under),
            new(11.4f, 0, 6.2f, 14, 0.5f, 10, under),
            new(2.4f, 0.6f, 5, 9.2f, 2, 11, meat),
            new(1.5f, 0.5f, 6.1f, 2.4f, 1.7f, 10, meat),
            new(9.2f, 0.6f, 5.6f, 12, 1.7f, 10.5f, meat),
            new(12, 0.5f, 6.5f, 14.4f, 1.2f, 9.6f, meat),
            new(3.3f, 2, 6, 8.6f, 2.8f, 10.1f, meat),
        };
        if (flesh != FishFried)
        {
            l.Add(new(8.6f, 1.7f, 6.7f, 11.2f, 2.3f, 9.4f, meat));
            return l;
        }
        // drei Blätter, die sich beim Braten gelöst haben
        l.Add(new(3.6f, 2.8f, 6.4f, 5, 3.4f, 9.7f, meat, RotZ: 14, Ox: 4.3f, Oy: 2.8f));
        l.Add(new(5.4f, 2.8f, 6.6f, 6.8f, 3.3f, 9.6f, meat, RotZ: 12, Ox: 6.1f, Oy: 2.8f));
        l.Add(new(9.6f, 1.6f, 6.3f, 11.3f, 2.3f, 9.8f, meat, RotZ: -9, Ox: 10.4f, Oy: 1.7f));
        return l;
    }

    /// <summary>Gräten: Kopf mit Augenhöhle, Rückgrat mit Wirbeln und immer kürzeren Rippen, dahinter die Schwanzflosse.</summary>
    private static List<ModelBox> FishBones()
    {
        int bone = FishTile(FishBone);
        var l = new List<ModelBox>
        {
            // Schädel: rund um die Augenhöhle, vorn das offene Maul
            new(1.4f, 8.9f, 7, 4.6f, 10.1f, 9, bone),
            new(3.4f, 7.2f, 7.1f, 4.8f, 8.9f, 8.9f, bone),
            new(1.2f, 6.3f, 7.2f, 4.4f, 7.2f, 8.8f, bone),
            new(0.6f, 8, 7.3f, 1.8f, 8.9f, 8.7f, bone),
            new(0.8f, 5.4f, 7.4f, 3.6f, 5.9f, 8.6f, bone, RotZ: -12, Ox: 3.6f, Oy: 5.9f),
            new(4.8f, 7.7f, 7.7f, 13, 8.3f, 8.3f, bone),
            new(12.7f, 8, 7.65f, 15.4f, 8.8f, 8.35f, bone, RotZ: 32, Ox: 12.8f, Oy: 8),
            new(12.7f, 7.2f, 7.65f, 15.4f, 8, 8.35f, bone, RotZ: -32, Ox: 12.8f, Oy: 8),
        };
        float[] ribs = [2.9f, 2.7f, 2.3f, 1.8f, 1.2f];
        for (int i = 0; i < ribs.Length; i++)
        {
            float x = 5.6f + i * 1.45f;
            l.Add(new(x - 0.35f, 7.45f, 7.45f, x + 0.35f, 8.55f, 8.55f, bone)); // Wirbel
            l.Add(new(x - 0.22f, 8.5f, 7.75f, x + 0.22f, 8.5f + ribs[i], 8.25f, bone, RotZ: -24, Ox: x, Oy: 8.5f));
            l.Add(new(x - 0.22f, 7.5f - ribs[i], 7.75f, x + 0.22f, 7.5f, 8.25f, bone, RotZ: 24, Ox: x, Oy: 7.5f));
        }
        return l;
    }

    /// <summary>Ein rohes Filet in der Pfanne, um die Mitte mit dem Boden bei y = 0.</summary>
    private static ModelBox[] FilletInPan()
    {
        int meat = FishTile(FishFlesh);
        return
        [
            new(-2, 0, -0.9f, 0.7f, 0.8f, 1, meat),
            new(0.7f, 0, -0.6f, 2, 0.6f, 0.7f, meat),
            new(-1.4f, 0.8f, -0.5f, 0.3f, 1.15f, 0.6f, meat),
        ];
    }

    /// <summary>Filets auf einem Backplatz: bis zu zwei nebeneinander, die übrigen quer darüber.</summary>
    private static List<ModelBox> OvenFillets(ItemStack stack, float cx, float cz)
    {
        int tile = FishTile(stack.Id == ItemIds.RawFillet ? FishFlesh : FishFried);
        var l = new List<ModelBox>();
        for (int k = 0; k < stack.Count && k < Baking.FilletsPerSpot; k++)
        {
            float y = OvenFloor + (k / 2) * 0.75f, off = k % 2 == 0 ? -0.8f : 0.8f;
            // unten zeigen sie nach hinten, oben quer; der Schwanz ist schmaler und flacher
            if (k < 2)
            {
                l.Add(new(cx + off - 0.7f, y, cz - 0.4f, cx + off + 0.7f, y + 0.75f, cz + 1.5f, tile));
                l.Add(new(cx + off - 0.45f, y, cz - 1.5f, cx + off + 0.45f, y + 0.55f, cz - 0.4f, tile));
            }
            else
            {
                l.Add(new(cx - 1.5f, y, cz + off - 0.6f, cx + 0.4f, y + 0.7f, cz + off + 0.6f, tile));
                l.Add(new(cx + 0.4f, y, cz + off - 0.4f, cx + 1.5f, y + 0.5f, cz + off + 0.4f, tile));
            }
        }
        return l;
    }

    /// <summary>Ein ganzer Fisch auf dem Brotbrett, bereit zum Zerlegen.</summary>
    private static IReadOnlyList<ModelBox> FishOnBoard(FishDef fish, ushort block) => Spread(FishPaint.Of(fish.Kind).Lying(BoardTop, Facings.Of(block)));

    /// <summary>
    /// Gegen Flimmern wie <see cref="Separate(IReadOnlyList{ModelBox})"/>, für Körper aus vielen fast gleich dicken Gliedern: Eine Fläche, die mit
    /// einer früheren zusammenfällt, rückt auf das nächste freie Maß, nach außen oder nach innen. Nur nach innen blieben von den Schwänzen bloß
    /// Striche übrig. Rückt eine Fläche nach außen, werden die Seiten daneben breiter und können eine frühere überdecken: Deshalb prüft er jeden
    /// Kasten noch einmal, bis nichts mehr rückt.
    /// </summary>
    private static ModelBox[] Spread(List<ModelBox> boxes)
    {
        const float Step = SamePlanePx + 0.01f;
        const int Most = 12;
        var seen = new List<Plane>();
        var result = new ModelBox[boxes.Count];
        for (int k = 0; k < boxes.Count; k++)
        {
            var b = boxes[k];
            bool still = false;
            for (int round = 0; !still && round < 6; round++)
            {
                var before = b;
                for (int f = 0; f < Faces.Length; f++)
                    for (int i = 0; i <= Most * 2; i++)
                    {
                        float by = (i + 1) / 2 * Step * (i % 2 == 0 ? -1 : 1); // 0, außen, innen, weiter außen …
                        var moved = Moved(b, f, by);
                        if (-by * 4 > Thickness(b, f) || seen.Exists(other => Coincide(FaceOf(moved, f, 4, 0), other))) continue;
                        b = moved;
                        break;
                    }
                still = b == before;
            }
            for (int f = 0; f < Faces.Length; f++) seen.Add(FaceOf(b, f, 4, 0));
            result[k] = b;
        }
        return result;

        static float Thickness(ModelBox b, int face) => Faces[face].Nx != 0 ? b.X1 - b.X0 : Faces[face].Ny != 0 ? b.Y1 - b.Y0 : b.Z1 - b.Z0;

        static ModelBox Moved(ModelBox b, int face, float by)
        {
            var (x, y, z, _) = Faces[face];
            return x > 0 ? b with { X1 = b.X1 + by } : x < 0 ? b with { X0 = b.X0 - by }
                : y > 0 ? b with { Y1 = b.Y1 + by } : y < 0 ? b with { Y0 = b.Y0 - by }
                : z > 0 ? b with { Z1 = b.Z1 + by } : b with { Z0 = b.Z0 - by };
        }
    }
}
