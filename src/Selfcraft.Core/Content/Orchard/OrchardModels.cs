using Selfcraft.Core.Meshing;

namespace Selfcraft.Core.Content.Orchard;

/// <summary>Körper der Baumblöcke (Stamm, Äste, Steckling, Edelreis) und der Früchte und Stecklinge in der Hand, in Pixeln von der Blockecke.</summary>
public static class OrchardModels
{
    public static IReadOnlyList<ModelBox>? Block(ushort id, int firstTile)
    {
        int bark = firstTile + OrchardArt.Bark, end = firstTile + OrchardArt.BarkEnd, wrap = firstTile + OrchardArt.Wrap;
        if (id == FruitTrees.DeadCutting)
        {
            int dead = firstTile + OrchardArt.Dead;
            return
            [
                new(7, 0, 7, 9, 11, 9, dead), new(8, 6, 7.5f, 9, 11, 8.5f, dead, RotZ: -35, Ox: 8, Oy: 6, Oz: 8),
                new(7, 8, 7.5f, 8, 13, 8.5f, dead, RotZ: 30, Ox: 8, Oy: 8, Oz: 8),
            ];
        }
        if (!FruitTrees.IsWood(id)) return null;
        var kind = FruitTrees.KindOf(id);
        int leaf = firstTile + OrchardArt.Leaf(kind, 0);
        // Die Äste ragen über ihren Block hinaus, sonst klaffte zwischen ihnen und dem dünneren Stamm daneben oder darunter eine Lücke
        return FruitTrees.FormOf(id) switch
        {
            FruitForm.Trunk => [new(5, 0, 5, 11, 16, 11, bark, end), new(4.4f, 0, 7, 5, 9, 9, bark), new(11, 3, 6.6f, 11.6f, 13, 8.6f, bark), new(7, 1, 11, 9, 8, 11.6f, bark)],
            FruitForm.Up => [new(6, -6, 6, 10, 16, 10, bark, end)],
            FruitForm.AlongX => [new(-6, 6, 6, 22, 10, 10, bark, end), new(5, 10, 7, 7, 13, 9, bark), new(10, 3.5f, 7, 12, 6, 9, bark)],
            FruitForm.AlongZ => [new(6, 6, -6, 10, 10, 22, bark, end), new(7, 10, 5, 9, 13, 7, bark), new(7, 3.5f, 10, 9, 6, 12, bark)],
            FruitForm.GraftX =>
            [
                new(-6, 7, 7, 14, 9, 9, bark, end), new(2, 6.4f, 6.4f, 6, 9.6f, 9.6f, wrap), new(6, 7, 3, 15, 15, 13, leaf, Cross: true),
            ],
            FruitForm.GraftZ =>
            [
                new(7, 7, -6, 9, 9, 14, bark, end), new(6.4f, 6.4f, 2, 9.6f, 9.6f, 6, wrap), new(3, 7, 6, 13, 15, 15, leaf, Cross: true),
            ],
            _ =>
            [
                new(7, -6, 7, 9, 10, 9, bark, end), new(6.4f, 0, 6.4f, 9.6f, 2.6f, 9.6f, wrap),
                new(3.5f, 6, 3.5f, 12.5f, 14, 12.5f, leaf, Cross: true),
            ],
        };
    }

    /// <summary>Eine Kugel aus drei Quadern mit gestutzten Ecken, um (<paramref name="x"/>, <paramref name="y"/>, <paramref name="z"/>) mit Halbmessern zur Seite und nach oben.</summary>
    private static void Ball(List<ModelBox> list, float x, float y, float z, float r, float h, int tile)
    {
        float s = r * 0.72f, t = h * 0.72f;
        list.Add(new(x - r, y - t, z - s, x + r, y + t, z + s, tile));
        list.Add(new(x - s, y - h, z - s, x + s, y + h, z + s, tile));
        list.Add(new(x - s, y - t, z - r, x + s, y + t, z + r, tile));
    }

    public static IReadOnlyList<ModelBox>? Item(ushort id, int firstTile)
    {
        int bark = firstTile + OrchardArt.Bark, stalk = firstTile + OrchardArt.BarkEnd;
        if (OrchardItems.CuttingKind(id) is { } cut)
        {
            int leaf = firstTile + OrchardArt.Leaf(cut, 0);
            return
            [
                new(7.3f, 1, 7.3f, 8.7f, 14, 8.7f, bark, stalk, RotZ: 20, Ox: 8, Oy: 8, Oz: 8),
                new(8, 9, 5, 14, 15, 11, leaf, Cross: true), new(4, 6, 5, 9, 11, 11, leaf, Cross: true),
            ];
        }
        if (OrchardItems.FruitOf(id) is not { } kind) return null;
        int skin = firstTile + OrchardArt.Skin(kind), green = firstTile + OrchardArt.Leaf(kind, 0);
        var list = new List<ModelBox>();
        switch (kind)
        {
            case FruitKind.Cherry:
                Ball(list, 5, 5, 8, 2.6f, 2.6f, skin);
                Ball(list, 11, 4.4f, 8, 2.6f, 2.6f, skin);
                list.Add(new(6.4f, 7, 7.7f, 7, 14, 8.3f, stalk, RotZ: -18, Ox: 6.7f, Oy: 7, Oz: 8));
                list.Add(new(9.4f, 6.4f, 7.7f, 10, 14, 8.3f, stalk, RotZ: 16, Ox: 9.7f, Oy: 6.4f, Oz: 8));
                break;
            case FruitKind.Olive:
                Ball(list, 8, 8, 8, 2.6f, 3.6f, skin);
                list.Add(new(7.7f, 11.4f, 7.7f, 8.3f, 13.4f, 8.3f, stalk));
                break;
            case FruitKind.Mango:
                Ball(list, 8, 7, 8, 4, 5, skin);
                Ball(list, 9, 10, 8, 3, 3, skin);
                list.Add(new(7.6f, 12, 7.6f, 8.4f, 14.6f, 8.4f, bark));
                break;
            case FruitKind.Pear:
                Ball(list, 8, 6, 8, 4.4f, 3.8f, skin);
                Ball(list, 8, 10.4f, 8, 2.6f, 3, skin);
                list.Add(new(7.6f, 13, 7.6f, 8.4f, 15.6f, 8.4f, bark));
                break;
            case FruitKind.Breadfruit:
                Ball(list, 8, 8, 8, 6, 6.4f, skin);
                list.Add(new(7.2f, 14.2f, 7.2f, 8.8f, 16, 8.8f, bark));
                break;
            case FruitKind.Lychee:
                Ball(list, 8, 7, 8, 3.4f, 3.4f, skin);
                list.Add(new(7.7f, 10, 7.7f, 8.3f, 12.6f, 8.3f, stalk));
                break;
            case FruitKind.Pomegranate:
                Ball(list, 8, 7.4f, 8, 5, 5, skin);
                list.Add(new(6.2f, 12.2f, 6.2f, 9.8f, 13.4f, 9.8f, skin));
                list.Add(new(6.2f, 13.4f, 6.2f, 7.2f, 15, 7.2f, skin));
                list.Add(new(8.8f, 13.4f, 6.2f, 9.8f, 15, 7.2f, skin));
                list.Add(new(6.2f, 13.4f, 8.8f, 7.2f, 15, 9.8f, skin));
                list.Add(new(8.8f, 13.4f, 8.8f, 9.8f, 15, 9.8f, skin));
                break;
            case FruitKind.Mulberry: // drei längliche Beeren an einem Zweig
                foreach (var (x, y, z) in ((float, float, float)[])[(5.2f, 5, 7), (10.6f, 4.6f, 7.6f), (8, 7, 10)])
                {
                    Ball(list, x, y, z, 1.9f, 2.9f, skin);
                    list.Add(new(x - 0.22f, y + 2.7f, z - 0.22f, x + 0.22f, 12, z + 0.22f, stalk, RotZ: (x - 8) * 4, Ox: x, Oy: y + 2.7f, Oz: z));
                }
                list.Add(new(3, 11.6f, 7.5f, 13, 12.5f, 8.5f, bark));
                list.Add(new(9, 11, 5, 14, 15, 10, green, Cross: true));
                break;
            default:
                // Äpfel, Orange und Pfirsich: rund, mit Stiel und einem Blatt
                Ball(list, 8, 7.4f, 8, 4.8f, 4.6f, skin);
                list.Add(new(7.6f, 11.6f, 7.6f, 8.4f, 14.4f, 8.4f, bark));
                list.Add(new(8.4f, 12, 6.5f, 11.4f, 15, 9.5f, green, Cross: true));
                break;
        }
        return list;
    }
}
