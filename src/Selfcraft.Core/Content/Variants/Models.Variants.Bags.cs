using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using T = Selfcraft.Core.Content.VariantTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>Die vier späteren Taschen (<see cref="Items.Bags.More"/>), gebaut wie die übrigen: der Rücken nach −Z, mittig um x = 8 und z = 8, der Boden bei y = 0.</summary>
public static partial class Models
{
    private static bool VariantBag(List<ModelBox> l, ushort id, bool worn)
    {
        switch (id)
        {
            case VariantIds.PackBasket: PackBasketShape(l); return true;
            case VariantIds.CourierBag: CourierShape(l, worn); return true;
            case VariantIds.TravelBag: DuffelShape(l, worn); return true;
            case VariantIds.ToolBag: ToolBagShape(l); return true;
            default: return false;
        }
    }

    private static void VarRim(List<ModelBox> l, float x0, float z0, float x1, float z1, float y0, float y1, float wall, int tile)
    {
        l.Add(Lb(x0, y0, z0, x1, y1, z0 + wall, tile));
        l.Add(Lb(x0, y0, z1 - wall, x1, y1, z1, tile));
        l.Add(Lb(x0, y0, z0 + wall, x0 + wall, y1, z1 - wall, tile));
        l.Add(Lb(x1 - wall, y0, z0 + wall, x1, y1, z1 - wall, tile));
    }

    /// <summary>Riemen mit eckiger Schnalle aus diesem Metall.</summary>
    private static void VarBuckle(List<ModelBox> l, float x, float y0, float y1, float z, float wide, int metal, int strap)
    {
        float at = y0 + (y1 - y0) * 0.3f;
        l.Add(Lb(x - wide / 2, y0, z, x + wide / 2, y1, z + 0.3f, strap));
        l.Add(Lb(x - wide / 2 - 0.3f, at, z + 0.02f, x + wide / 2 + 0.3f, at + 1.3f, z + 0.5f, metal));
        l.Add(Lb(x - wide / 2 + 0.15f, at + 0.3f, z + 0.1f, x + wide / 2 - 0.15f, at + 1, z + 0.62f, strap));
    }

    /// <summary>Tragekiepe: hoher Korb aus Weide, unten schmaler, der Rand mit Bronze beschlagen; breite Lederriemen, darin liegt noch etwas Stroh.</summary>
    private static void PackBasketShape(List<ModelBox> l)
    {
        int weave = Vt(T.Willow), bronze = Vt(T.Bronze), rim = Bg(BagBlocks.TileWickerRim), strap = Bg(BagBlocks.TileStrap);
        l.Add(Lb(4.4f, 0, 5, 11.6f, 0.8f, 10.8f, rim));
        l.Add(Lb(4.1f, 0.6f, 4.7f, 11.9f, 3.8f, 11.2f, weave));
        l.Add(Lb(3.6f, 3.6f, 4.5f, 12.4f, 7.4f, 11.8f, weave));
        l.Add(Lb(3.1f, 7.2f, 4.3f, 12.9f, 10.8f, 12.3f, weave, top: Bg(BagBlocks.TileReed)));
        VarRim(l, 2.7f, 4.1f, 13.3f, 12.8f, 10.6f, 13.8f, 0.7f, weave);
        VarRim(l, 2.4f, 3.8f, 13.6f, 13.1f, 13.5f, 14.5f, 1.2f, rim);
        foreach (float y in (float[])[3.5f, 7.1f]) VarRim(l, y < 5 ? 3.85f : 3.3f, y < 5 ? 4.5f : 4.25f, y < 5 ? 12.15f : 12.7f, y < 5 ? 11.5f : 12.1f, y, y + 0.55f, 0.6f, rim); // stärkere Ruten
        foreach (float x in (float[])[2.2f, 12.3f]) // Beschläge an den Ecken und Standhölzer
            foreach (float z in (float[])[3.6f, 11.8f]) l.Add(Lb(x, 12.9f, z, x + 1.5f, 14.7f, z + 1.5f, bronze));
        foreach (float x in (float[])[4.2f, 10.9f])
            foreach (float z in (float[])[4.6f, 10.4f]) l.Add(Lb(x, -0.01f, z, x + 0.9f, 10.7f, z + 0.9f, rim));
        l.Add(Lb(7.1f, 9.3f, 12.2f, 8.9f, 12.4f, 12.95f, bronze)); // Schild mit Ring für den Strick
        l.Add(Lb(7.5f, 9.8f, 12.9f, 8.5f, 11.4f, 13.2f, rim));
        foreach (var (x, z) in ((float, float)[])[(4.6f, 6.2f), (8.4f, 5.4f), (10.4f, 8.8f), (6.2f, 9.6f)]) l.Add(Turned(Lb(x, 10.7f, z, x + 1.9f, 11.15f, z + 0.35f, Bg(BagBlocks.TileReed)), 0, x * 21, 0, x + 1, 11, z));
        foreach (float x in (float[])[5.3f, 10.7f]) l.Add(Lb(x - 0.9f, 1.6f, 3.5f, x + 0.9f, 13.2f, 4.4f, strap));
        l.Add(Lb(4, 11.4f, 3.45f, 12, 12.4f, 4.35f, strap));
    }

    /// <summary>Botentasche: flach und breit, die Klappe reicht fast bis unten und trägt ein Siegel; Eisenschnallen, obenauf eine Rolle für Schriftstücke.</summary>
    private static void CourierShape(List<ModelBox> l, bool worn)
    {
        int hide = Vt(T.CourierHide), dark = Bg(BagBlocks.TileLeatherDark), iron = Vt(T.IronBand), steel = Vt(T.CastIron), strap = Bg(BagBlocks.TileStrap), paper = Vt(T.ThermoScale);
        l.Add(Lb(2.6f, 0, 6, 13.4f, 7.6f, 9.6f, hide));
        l.Add(Lb(2.3f, 0, 5.8f, 13.7f, 0.8f, 9.8f, dark));
        foreach (float x in (float[])[2.2f, 12.9f]) l.Add(Lb(x, 0.6f, 6.3f, x + 0.9f, 7, 9.3f, dark)); // Seitenfalten
        l.Add(Lb(2.3f, 7.3f, 5.7f, 13.7f, 8.1f, 10.1f, hide));
        l.Add(Lb(2.3f, 2.9f, 9.6f, 13.7f, 7.9f, 10.15f, hide));
        l.Add(Lb(3.3f, 1.9f, 9.55f, 12.7f, 3, 10.1f, hide)); // die Klappe läuft unten schmaler aus
        l.Add(Lb(2.2f, 2.7f, 9.9f, 13.8f, 3.1f, 10.3f, dark));
        foreach (float x in (float[])[2.2f, 13.4f]) l.Add(Lb(x, 2.8f, 9.9f, x + 0.4f, 7.9f, 10.3f, dark)); // Keder
        foreach (float x in (float[])[4.3f, 11.7f]) VarBuckle(l, x, 1, 7.4f, 10.15f, 1.1f, steel, strap);
        l.Add(Lb(6.9f, 4.4f, 10.1f, 9.1f, 6.6f, 10.4f, iron)); // Siegel
        l.Add(Turned(Lb(7.2f, 4.7f, 10.35f, 8.8f, 6.3f, 10.6f, Vt(T.ThermoRed)), 0, 0, 45, 8, 5.5f, 10.4f));
        // Brieftube in zwei Schlaufen
        l.Add(Lb(3.1f, 8.2f, 6.9f, 12.9f, 9.9f, 8.6f, hide));
        l.Add(Lb(2.6f, 8.05f, 6.75f, 3.4f, 10.05f, 8.75f, steel));
        l.Add(Lb(12.6f, 8.05f, 6.75f, 13.1f, 10.05f, 8.75f, steel));
        l.Add(Lb(13, 8.5f, 7.2f, 13.7f, 9.6f, 8.3f, paper));
        foreach (float x in (float[])[5, 10.1f]) l.Add(Lb(x, 8, 6.65f, x + 0.9f, 10.15f, 8.85f, strap));
        if (!worn) Loop(l, 5.1f, 5, 12.9f, 7.2f, BagBlocks.TileStrap, 1.2f);
    }

    /// <summary>Reisetasche: liegende Rolle aus festem Tuch mit Lederenden, Reißverschluss der Länge nach, zwei Gurte rundum, die oben zu Griffen zusammenlaufen.</summary>
    private static void DuffelShape(List<ModelBox> l, bool worn)
    {
        int cloth = Vt(T.Duffel), hide = Vt(T.CourierHide), steel = Vt(T.Steel), web = Bg(BagBlocks.TileStrap), dark = Bg(BagBlocks.TileLeatherDark);
        l.Add(Lb(1.1f, 0.9f, 4.6f, 14.9f, 6.9f, 11.4f, cloth));
        l.Add(Lb(1.05f, 0, 5.6f, 14.95f, 7.8f, 10.4f, cloth));
        l.Add(Lb(1.08f, 0.4f, 5.05f, 14.92f, 7.4f, 10.95f, cloth));
        foreach (int s in (int[])[-1, 1]) // Enden
        {
            float a = s < 0 ? 0.5f : 14.8f;
            l.Add(Lb(a, 1.3f, 5, a + 0.7f, 6.5f, 11, hide));
            l.Add(Lb(a + 0.02f, 0.5f, 5.9f, a + 0.68f, 7.3f, 10.1f, hide));
            l.Add(Lb(s < 0 ? 0.1f : 15.4f, 3.6f, 6.9f, s < 0 ? 0.6f : 15.9f, 4.4f, 9.1f, dark)); // Seitengriff
        }
        l.Add(Lb(1.9f, 7.7f, 7.8f, 14.1f, 8, 8.2f, steel)); // Reißverschluss
        l.Add(Lb(1.7f, 7.65f, 7.5f, 14.3f, 7.9f, 8.5f, dark));
        l.Add(Lb(2.3f, 7.9f, 7.6f, 2.8f, 8.2f, 9.4f, steel));
        l.Add(Lb(5.4f, 1.4f, 11.3f, 10.6f, 5.6f, 12, cloth)); // Fach vorn
        l.Add(Lb(5.2f, 4.8f, 11.35f, 10.8f, 6, 12.2f, hide));
        l.Add(Lb(7.6f, 4.3f, 12, 8.4f, 5.2f, 12.4f, steel));
        foreach (float x in (float[])[3.6f, 11.5f])
        {
            l.Add(Lb(x, 0.3f, 4.4f, x + 0.9f, 7.2f, 11.6f, web));
            l.Add(Lb(x, -0.02f, 5.4f, x + 0.9f, 7.95f, 10.6f, web));
            foreach (float z in (float[])[6.2f, 9.2f]) l.Add(Lb(x + 0.1f, 7.8f, z, x + 0.8f, 9.6f, z + 0.5f, web)); // Griffe hinten und vorn
        }
        foreach (float z in (float[])[6.2f, 9.2f]) l.Add(Lb(3.8f, 9.4f, z - 0.05f, 12.2f, 10.05f, z + 0.55f, web));
        l.Add(Lb(6.4f, 9.25f, 6, 9.6f, 10.25f, 9.95f, hide)); // Manschette um beide
        if (!worn) Loop(l, 6.9f, 4, 12.8f, 8.2f, BagBlocks.TileStrap, 1);
    }

    /// <summary>Werkzeugtasche: aufrecht stehendes Segeltuch mit Stahlbügel, den man weit aufklappt; in den Fächern außen stecken Griffe.</summary>
    private static void ToolBagShape(List<ModelBox> l)
    {
        int cloth = Vt(T.ToolCanvas), hide = Bg(BagBlocks.TileLeatherDark), steel = Vt(T.Steel), black = Vt(T.Bakelite), brass = Vt(T.Brass), red = Vt(T.BarVinyl), inside = Bg(BagBlocks.TileInside);
        l.Add(Lb(1.7f, 0, 5, 14.3f, 1.2f, 11, black)); // Gummiboden
        l.Add(Lb(2, 1, 5.2f, 14, 6.6f, 10.8f, cloth));
        l.Add(Lb(2.3f, 6.4f, 5.6f, 13.7f, 7.8f, 10.4f, cloth, top: inside));
        VarRim(l, 2.1f, 5.5f, 13.9f, 10.5f, 7.6f, 8.3f, 0.5f, steel); // Bügel
        foreach (float x in (float[])[1.75f, 13.75f]) l.Add(Lb(x, 7.3f, 7.4f, x + 0.5f, 8.6f, 8.6f, brass)); // Gelenke
        for (int k = 0; k < 4; k++) // Fächer vorn mit Griffen
        {
            float x = 2.3f + k * 2.9f;
            l.Add(Lb(x, 1.1f, 10.7f, x + 2.6f, 4.6f, 11.6f, cloth, top: inside));
            l.Add(Lb(x - 0.05f, 4.1f, 10.72f, x + 2.65f, 4.8f, 11.8f, hide));
            if (k == 3) continue;
            l.Add(Lb(x + 0.8f, 4.7f, 10.85f, x + 1.7f, 7.2f + k % 2 * 0.8f, 11.55f, k switch { 0 => red, 1 => BlockRegistry.TilePlanks, _ => black }));
            l.Add(Lb(x + 0.95f, 7.1f + k % 2 * 0.8f, 11, x + 1.55f, 7.5f + k % 2 * 0.8f, 11.4f, steel));
        }
        foreach (float x in (float[])[1.1f, 13.9f]) l.Add(Lb(x, 1.1f, 6.2f, x + 1, 4.6f, 9.8f, hide, top: inside));
        foreach (float z in (float[])[5.15f, 10.35f]) // zwei Griffe, oben ein Rohr
        {
            foreach (float x in (float[])[5, 10.3f]) l.Add(Lb(x, 5.6f, z, x + 0.7f, 10.5f, z + 0.5f, hide));
            l.Add(Lb(5, 10.3f, z - 0.05f, 11, 11, z + 0.55f, hide));
        }
        foreach (float x in (float[])[4.1f, 11]) l.Add(Lb(x, 5.4f, 10.8f, x + 0.9f, 6.3f, 11.05f, brass));
    }
}
