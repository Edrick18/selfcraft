using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

public static partial class Models
{
    /// <summary>
    /// Standkorb: runder Bauch aus Geflecht, der sich nach oben weitet, um die Mitte ein Bund aus Halmen, ein dicker Rand mit zwei Griffen und ein Deckel in zwei
    /// Stufen mit Öse. Gebaut aus den Stücken der Taschen (Models.Bags.cs), mittig um x = 8 und z = 8.
    /// </summary>
    private static readonly System.Lazy<IReadOnlyList<ModelBox>> ReedBasketForm = new(() =>
    {
        const int weave = BagBlocks.TileWicker, rim = BagBlocks.TileWickerRim, reed = BagBlocks.TileReed;
        var l = new List<ModelBox>();
        BagDrum(l, 8, 8, 4.7f, 0, 0.9f, rim);
        BagDrum(l, 8, 8, 5.2f, 0.7f, 3, weave);
        BagDrum(l, 8, 8, 5.7f, 2.8f, 6.6f, weave);
        BagDrum(l, 8, 8, 5.95f, 4.1f, 5, reed);
        BagDrum(l, 8, 8, 6.1f, 6.4f, 7.5f, rim);
        BagDrum(l, 8, 8, 5.6f, 7.3f, 8.3f, weave);
        BagDrum(l, 8, 8, 3.7f, 8.1f, 9, weave);
        BagDrum(l, 8, 8, 1.6f, 8.8f, 9.4f, rim);
        foreach (int side in (int[])[-1, 1])
        {
            float x = 8 + side * 6.55f; // Griffe am Rand: ein Bogen aus zwei Enden und dem Stück, das man anfasst
            foreach (int end in (int[])[-1, 1]) l.Add(BB(x - 0.5f, 5.3f, 8 + end * 1.9f - 0.45f, x + 0.5f, 7.1f, 8 + end * 1.9f + 0.45f, rim));
            l.Add(BB(x - 0.35f, 4.7f, 5.9f, x + 0.35f, 5.5f, 10.1f, reed));
            l.Add(BB(8 + side * 0.95f - 0.35f, 9.2f, 7.65f, 8 + side * 0.95f + 0.35f, 10.5f, 8.35f, rim)); // Öse auf dem Deckel
        }
        l.Add(BB(6.8f, 10.2f, 7.6f, 9.2f, 10.9f, 8.4f, reed));
        return Separate(l);
    });
}
