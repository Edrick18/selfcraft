using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Meiler: Holzkohle in Lagen und die Feuerstelle, die obenauf brennt.</summary>
public static partial class Models
{
    /// <summary>Stücke obenauf (X, Z, Breite, Tiefe, wie viel tiefer als die Lage, Drehung): grobe Brocken statt einer glatten Platte.</summary>
    private static readonly (float X, float Z, float W, float D, float Down, float Turn)[] CoalLumps =
    [
        (1.2f, 1.6f, 5.2f, 1.9f, 0.1f, 12), (8.4f, 0.9f, 5.6f, 2.1f, 0.5f, -8), (3.6f, 5, 6.4f, 2, 0.3f, -17), (11.2f, 4.6f, 2.2f, 5, 0, 9),
        (1, 8.2f, 2.1f, 5.4f, 0.5f, -11), (5.2f, 9, 5.6f, 2.2f, 0, 22), (9.8f, 11.4f, 5, 2, 0.4f, -14), (4.2f, 12.8f, 5.2f, 1.9f, 0.2f, 6),
    ];

    private static IReadOnlyList<ModelBox>? CharringBlock(ushort id)
    {
        if (id == BlockIds.PitFire) return Campfire(id);
        if (Blazes.Is(id)) return Scorch(id);
        int layers = Charring.LayersOf(id);
        if (layers == 0) return null;
        float top = layers * 2;
        var list = new List<ModelBox> { new(0, 0, 0, 16, top - 1, 16, BlockRegistry.TileCharcoalPile) };
        foreach (var l in CoalLumps)
            list.Add(new(l.X, top - 1, l.Z, l.X + l.W, top - l.Down, l.Z + l.D, BlockRegistry.TileCharcoalPile,
                RotY: l.Turn, Ox: l.X + l.W / 2, Oz: l.Z + l.D / 2));
        return list;
    }

    /// <summary>Kleine glühende Punkte an der Seite, die gerade verbrennt (Mitte, Breite und Höhe auf dieser Seite).</summary>
    private static readonly (float U, float V, float W, float H)[] ScorchMarks =
        [(3, 2.5f, 2, 1), (6.5f, 4.5f, 1, 2), (10, 2, 2, 1), (13, 5.5f, 1, 1), (4.5f, 8, 1, 1), (8.5f, 7.5f, 2, 1), (12, 9.5f, 1, 2), (6, 12, 1, 1), (10.5f, 13, 1, 1)];

    /// <summary>Verkohlte Halme (Mitte und Höhe): Wo Gras auf der Stelle brennt, bleibt der Boden darunter heil.</summary>
    private static readonly (float X, float Z, float H)[] BurntStalks =
        [(3.5f, 5, 3), (6.2f, 11.4f, 2.2f), (8.4f, 7.2f, 3.6f), (11.6f, 4.2f, 2.5f), (12.4f, 10.2f, 3.2f), (5.2f, 8.4f, 1.8f), (9.6f, 12.8f, 2.8f), (8, 2.8f, 2)];

    private static IReadOnlyList<ModelBox> Scorch(ushort id)
    {
        if (Blazes.FuelOf(default, id) is not { } at)
            return [.. BurntStalks.Select(s => new ModelBox(s.X - 0.2f, 0, s.Z - 0.2f, s.X + 0.2f, s.H, s.Z + 0.2f, BlockRegistry.TileCharred))];
        var (x, y, z) = (at.X, at.Y, at.Z);
        var list = new List<ModelBox>();
        for (int i = 0; i < ScorchMarks.Length; i++)
        {
            var m = ScorchMarks[i];
            float u0 = m.U - m.W / 2, u1 = m.U + m.W / 2, v0 = m.V - m.H / 2, v1 = m.V + m.H / 2, thick = 0.15f;
            float lo = x + y + z > 0 ? 16 - thick : 0, hi = x + y + z > 0 ? 16 : thick;
            list.Add(x != 0 ? new(lo, v0, u0, hi, v1, u1, BlockRegistry.TileCharred)
                : y != 0 ? new(u0, lo, v0, u1, hi, v1, BlockRegistry.TileCharred)
                : new(u0, v0, lo, u1, v1, hi, BlockRegistry.TileCharred));
        }
        return list;
    }
}
