using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Werkstücke am Boden (<see cref="Workpiece"/>) als Körper aus ihrem Stoff: ein gewölbter Knollen mit Rinde, ein gespaltenes Scheit, Ton. Was
/// weg muss, zeigt das Spiel darüber (WorkpieceRenderer); der Stein selbst sieht aus wie Stein.
/// </summary>
public static partial class Models
{
    /// <summary>So hoch liegt ein Stein am Rand und in der Mitte (Pixel).</summary>
    public const float NoduleRim = 0.8f, NoduleHeight = 2f;

    /// <summary>
    /// Höhe des rohen Steins an dieser Stelle: zum Rand hin flacher. Sie hängt nur an der Rohform, damit sich beim Schlagen nichts bewegt.
    /// </summary>
    public static float NoduleTop(WorkRecipe? r, int x, int y)
    {
        bool Raw(int cx, int cy) => r is null ? Workpieces.SlabCell(cx, cy) : Workpieces.NoduleCell(r, cx, cy);
        const int n = Workpieces.Size;
        for (int d = 1; d <= 3; d++)
            for (int side = 0; side < 4; side++)
            {
                int ax = x + (side == 0 ? d : side == 1 ? -d : 0), ay = y + (side == 2 ? d : side == 3 ? -d : 0);
                if ((uint)ax >= n || (uint)ay >= n || !Raw(ax, ay)) return NoduleRim + (NoduleHeight - NoduleRim) * (d - 1) / 3;
            }
        return NoduleHeight;
    }

    /// <summary>Höhe der Oberseite eines Würfels (Pixel): beim Stein gewölbt, sonst volle Schichten.</summary>
    public static float WorkTop(Workpiece w, int x, int y, int layer) =>
        w.Template is { } r && Workpieces.IsKnapping(w.Kind) && !Workpieces.IsCarving(w.Kind) ? NoduleTop(r, x, y) : layer + 1;

    /// <summary>Kachel eines Würfels, der beim Schlagen noch da ist.</summary>
    public static int WorkTile(Workpiece w, int x, int y) =>
        w.Template is { } r && !r.At(x, y, 0) && (Workpieces.IsCarving(w.Kind) || WorkTop(w, x, y, 0) < NoduleHeight) ? WorkTile(w, x, y, rim: true) : WorkTile(w, x, y, rim: false);

    /// <summary>Kachel eines Würfels: außen Rinde, innen der Stoff.</summary>
    private static int WorkTile(Workpiece w, int x, int y, bool rim)
    {
        if (Workpieces.IsCarving(w.Kind))
        {
            var kind = GunWood.Kind(Workpieces.WoodOf(w.Kind)) ?? TreeKind.Oak;
            ushort log = Trees.LogOf(kind), cut = Trees.Def(kind).Planks is > 0 and var planks ? planks : log;
            return BlockRegistry.Get(rim ? log : cut).TileSide;
        }
        if (Workpieces.StoneOf(w.Kind) is { } stone)
            return rim && stone.Stuff == StoneAgeStuff.Flint ? BlockRegistry.TileCortex : StoneAgeMaterials.SurfaceTile(stone.Stuff);
        return w.Kind switch
        {
            WorkKind.FireClay => BlockRegistry.TileFireClayFace, // TileFireClay ist das Bild des Klumpens mit durchsichtigem Rand
            WorkKind.RedClay => BlockRegistry.TileRedClay,
            _ => BlockRegistry.TileClay,
        };
    }

    /// <summary>Der Körper eines Werkstücks in Pixeln des Blocks, in dem es liegt; ohne Vorlage der rohe Stein, das Scheit oder ein Klumpen Ton.</summary>
    public static List<ModelBox> WorkBody(Workpiece w)
    {
        const int n = Workpieces.Size;
        var list = new List<ModelBox>();
        bool carving = Workpieces.IsCarving(w.Kind), knap = Workpieces.IsKnapping(w.Kind);
        if (w.Template is not { } r)
        {
            for (int l = 0; l < (knap ? 1 : 2); l++)
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                double dx = (x - 7.5) / 3.2, dy = (y - 7.5) / 3.2;
                if (carving ? x is < 4 or > 11 : knap ? !Workpieces.SlabCell(x, y) : dx * dx + dy * dy > (l == 0 ? 1 : 0.5)) continue;
                float top = knap && !carving ? NoduleTop(null, x, y) : l + 1;
                list.Add(new ModelBox(x, l, y, x + 1, top, y + 1, WorkTile(w, x, y, rim: carving ? x is 4 or 11 : knap && top < NoduleHeight)));
            }
            return list;
        }
        for (int l = 0; l < w.Layers; l++)
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            if (!w.At(x, y, l)) continue;
            float top = WorkTop(w, x, y, l);
            // Seiten, an denen ein gleich hoher Würfel liegt, sieht niemand
            int hide = 0;
            for (int k = 0; k < Faces.Length; k++)
            {
                var f = Faces[k];
                int ax = x + f.Nx, ay = y + f.Nz, al = l + f.Ny;
                if (w.At(ax, ay, al) && (f.Ny != 0 || WorkTop(w, ax, ay, al) >= top)) hide |= 1 << k;
            }
            list.Add(new ModelBox(x, l, y, x + 1, top, y + 1, knap ? WorkTile(w, x, y) : WorkTile(w, x, y, rim: false), Hide: hide));
        }
        return list;
    }
}
