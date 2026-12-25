using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Bauteile: Treppen, Halbblöcke und Schornsteine (<see cref="Shapes"/>) als Körper in der Hand, im Fach und am Boden. In der Welt zeichnet sie
/// <see cref="ChunkMesher"/> selbst, mit Schatten und Licht wie volle Blöcke.
/// </summary>
public static partial class Models
{
    /// <summary>Schornstein, in Pixeln: Wandstärke um den Zug, Höhe des Kranzes und wie weit er vorsteht. Auch für <see cref="ChunkMesher"/>.</summary>
    internal const float ChimneyWall = 4, CrownHeight = 4, CrownOut = 1;

    /// <summary>Ein einzelner Schornsteinblock: vier Wände, innen verrußt, oben mit Kranz.</summary>
    private static IReadOnlyList<ModelBox> BoredForm(ushort id)
    {
        const float a = ChimneyWall, b = 16 - ChimneyWall, thin = 0.25f, o = CrownOut, y = 16 - CrownHeight;
        var def = BlockRegistry.Get(id);
        int soot = BlockRegistry.TileOvSoot;
        ModelBox Stone(float x0, float y0, float z0, float x1, float y1, float z1) => new(x0, y0, z0, x1, y1, z1, def.TileSide, TopTile: def.TileTop);
        return
        [
            Stone(0, 0, 0, 16, 16, a), Stone(0, 0, b, 16, 16, 16), Stone(0, 0, a, a, 16, b), Stone(b, 0, a, 16, 16, b),
            new(a, 0, a, b, 16, a + thin, soot), new(a, 0, b - thin, b, 16, b, soot), new(a, 0, a + thin, a + thin, 16, b - thin, soot), new(b - thin, 0, a + thin, b, 16, b - thin, soot),
            Stone(-o, y, -o, 16 + o, 16, 0), Stone(-o, y, 16, 16 + o, 16, 16 + o), Stone(-o, y, 0, 0, 16, 16), Stone(16, y, 0, 16 + o, 16, 16),
        ];
    }

    /// <summary>Die Kästen des Bauteils (<see cref="Shapes.BoxesOf"/>); sie überschneiden sich nicht, also flimmert nichts.</summary>
    private static IReadOnlyList<ModelBox> ShapeForm(ushort id, int mask)
    {
        if (Shapes.IsChimney(id)) return BoredForm(id);
        var def = BlockRegistry.Get(id);
        return [.. Shapes.BoxesOf(Shapes.Octants(id, mask)).Select(b => new ModelBox(b.X0, b.Y0, b.Z0, b.X1, b.Y1, b.Z1, def.TileSide, TopTile: def.TileTop))];
    }
}
