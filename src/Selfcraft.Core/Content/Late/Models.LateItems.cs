using Selfcraft.Core.Content;
using Selfcraft.Core.World;
using E = Selfcraft.Core.Content.EpochTiles;
using T = Selfcraft.Core.Content.LateTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>Gegenstände der Gruppe „Zweite Ausführungen“ (<see cref="LateIds"/>) in der Hand, am Boden und als Symbol.</summary>
public static partial class Models
{
    /// <summary>Form eines Gegenstands der Gruppe, null für alles andere (Waffen baut Models.LateTools.cs, die Boote Models.LateBoats.cs).</summary>
    public static IReadOnlyList<ModelBox>? LateForm(ushort id)
    {
        if (!LateIds.IsItem(id)) return null;
        if (Items.ArmorParts.Info(id) is { } part) return ArmorPartForm(part) is { } worn ? SeparateThin(worn) : null;
        if (DecoJewels.Info(id) is { } jewel) return SeparateThin(JewelForm(jewel));
        var l = new List<ModelBox>();
        switch (id)
        {
            case LateIds.Infusion: InfusionShape(l); break;
            case LateIds.Injector: InjectorShape(l); break;
            case LateIds.TitanWhite: // Farbtopf voll weißem Pulver, daneben ein Häufchen
                LateLathe(l, 7, 7.6f, E.Tile(E.Chrome), (0, 0.5f, 3.8f), (0.5f, 5, 4), (5, 5.6f, 4.3f));
                LateRound(l, 7, 7.6f, 5.5f, 5.8f, 3.6f, T.Tile(T.White));
                LateLathe(l, 7, 7.6f, T.Tile(T.White), (5.7f, 6.3f, 2.7f), (6.3f, 6.8f, 1.5f));
                LateRound(l, 7, 7.6f, 1.6f, 3.8f, 4.12f, T.Tile(T.TitanBlue));
                LateLathe(l, 12.4f, 11.8f, T.Tile(T.White), (0, 0.5f, 2.2f), (0.5f, 1, 1.4f), (1, 1.4f, 0.7f));
                break;
            case LateIds.TitanSponge: // poröser Brocken
            {
                int sponge = T.Tile(T.Sponge);
                l.Add(Turned(Lb(3.4f, 0, 4.4f, 12.4f, 4.6f, 11.4f, sponge), 0, 14, 0, 8, 0, 8));
                l.Add(Turned(Lb(4.6f, 0.4f, 3.4f, 10.4f, 6.4f, 12.4f, sponge), 0, -11, 4, 8, 0, 8));
                l.Add(Turned(Lb(5.6f, 4, 5.6f, 10.8f, 8, 10.4f, sponge), 6, 38, 0, 8, 5, 8));
                foreach (var (x, y, z, r) in ((float, float, float, float)[])[(3, 0, 6.4f, 1.5f), (11.8f, 0, 9.6f, 1.7f), (9, 6.6f, 6, 1.1f), (6, 5.6f, 10.4f, 1.2f), (11, 3.6f, 5, 1.2f)])
                    l.Add(Turned(Lb(x - r, y, z - r, x + r, y + r * 1.7f, z + r, sponge), 0, x * 40, 0, x, y, z));
                break;
            }
            case LateIds.TitanSheet: SheetStack(l, T.Tile(T.Titan), T.Tile(T.TitanBlue)); break;
            case LateIds.NickelSteel: SheetStack(l, T.Tile(T.NickelSteel), T.Tile(T.Nickel)); break;
            case LateIds.DriedJelly: // dünne, am Rand gewellte Scheibe, zwei übereinander
            {
                int jelly = T.Tile(T.DriedJelly);
                foreach (var (x, z, y, r, turn) in ((float, float, float, float, float)[])[(7.4f, 8.4f, 0, 5, 0), (8.8f, 7.4f, 0.9f, 4.4f, 24)])
                {
                    LateRound(l, x, z, y + 0.2f, y + 0.6f, r * 0.82f, jelly);
                    for (int i = 0; i < 12; i++)
                    {
                        float a = i * 30 + turn, up = i % 2 == 0 ? 14 : -12;
                        l.Add(Turned(Lb(x - r * 0.27f, y + 0.25f, z + r * 0.74f, x + r * 0.27f, y + 0.6f, z + r, jelly), up, a, 0, x, y + 0.4f, z));
                    }
                    LateRound(l, x, z, y + 0.55f, y + 0.85f, r * 0.3f, jelly);
                }
                break;
            }
            case LateIds.Bearing: // zwei Halbschalen, die obere liegt schräg daneben
                HalfShell(l, 6, 7.8f, 0, 3.2f, 4.6f, 0);
                HalfShell(l, 10.2f, 8.4f, 0.2f, 3.2f, 4.1f, 38);
                break;
            case LateIds.Fitting: FittingShape(l); break;
            default: return LateBoatItem(id);
        }
        return SeparateThin(l);
    }

    /// <summary>Zwei Bleche übereinander, das obere verdreht, an der Kante umgelegt und gelocht.</summary>
    private static void SheetStack(List<ModelBox> l, int metal, int edge)
    {
        l.Add(Lb(2.4f, 0, 4, 13.6f, 0.7f, 12, metal));
        l.Add(Lb(2.4f, 0.6f, 4, 3, 1.5f, 12, edge));
        l.Add(Turned(Lb(2.8f, 0.9f, 4.2f, 13.4f, 1.6f, 11.8f, metal), 0, 9, 0, 8, 1, 8));
        l.Add(Turned(Lb(12.8f, 1.5f, 4.2f, 13.4f, 2.4f, 11.8f, edge), 0, 9, 0, 8, 1, 8));
        foreach (float z in (float[])[6.2f, 9.8f]) l.Add(Turned(Lb(4, 1.55f, z - 0.3f, 12, 1.95f, z + 0.3f, metal), 0, 9, 0, 8, 1, 8)); // Sicken
        foreach (float x in (float[])[3.6f, 12]) l.Add(Turned(Lb(x - 0.3f, 1.6f, 7.7f, x + 0.3f, 1.8f, 8.3f, E.Tile(E.Rivet)), 0, 9, 0, 8, 1, 8));
    }

    /// <summary>Halbe Lagerschale: innen blank, mit Schmiernut und Bund an beiden Enden.</summary>
    private static void HalfShell(List<ModelBox> l, float cx, float cz, float y, float r, float half, float turn)
    {
        int metal = T.Tile(T.LeadBronze), oil = T.Tile(T.Nickel);
        ModelBox At(ModelBox b, float roll) => Turned(b, 0, turn, roll, cx, y + r, cz);
        for (int i = 0; i < 5; i++)
        {
            float roll = -72 + i * 36;
            l.Add(At(Lb(cx - r * 0.33f, y + 0.1f, cz - half, cx + r * 0.33f, y + 0.9f, cz + half, metal), roll));
            foreach (float z in (float[])[-half, half - 0.7f]) l.Add(At(Lb(cx - r * 0.36f, y - 0.35f, cz + z, cx + r * 0.36f, y + 0.8f, cz + z + 0.7f, metal), roll));
            l.Add(At(Lb(cx - r * 0.3f, y + 0.85f, cz - 0.3f, cx + r * 0.3f, y + 1, cz + 0.3f, oil), roll));
        }
    }

    /// <summary>Wasserhahn: Standrohr mit Sockel, gebogener Auslauf, Kreuzgriff oben.</summary>
    private static void FittingShape(List<ModelBox> l)
    {
        int nickel = T.Tile(T.Nickel), seal = E.Tile(E.Rubber);
        LateLathe(l, 8, 11, nickel, (0, 0.8f, 2.6f), (0.8f, 1.5f, 1.8f), (1.5f, 7, 1.2f), (7, 8, 1.8f), (8, 9.2f, 1.1f), (9.2f, 10, 1.5f));
        LateRound(l, 8, 11, 0.75f, 0.9f, 2.7f, seal);
        l.Add(Lb(7.1f, 5.4f, 4.4f, 8.9f, 7.2f, 10.4f, nickel));
        l.Add(Turned(Lb(7.12f, 5.42f, 2.2f, 8.88f, 7.15f, 4.8f, nickel), -38, 0, 0, 8, 6.3f, 4.6f));
        l.Add(Lb(7.15f, 2.4f, 2.5f, 8.85f, 5, 4.2f, nickel));
        l.Add(Lb(6.95f, 1.9f, 2.3f, 9.05f, 2.7f, 4.4f, nickel));
        foreach (int turn in (int[])[45, -45])
        {
            l.Add(Turned(Lb(4.6f, 9.4f, 10.55f, 11.4f, 10.3f, 11.45f, nickel), 0, turn, 0, 8, 10, 11));
            foreach (float x in (float[])[4.4f, 10.8f]) l.Add(Turned(Lb(x, 9.2f, 10.35f, x + 0.8f, 10.5f, 11.65f, nickel), 0, turn, 0, 8, 10, 11));
        }
        l.Add(Lb(7.5f, 9.9f, 10.5f, 8.5f, 10.7f, 11.5f, T.Tile(T.TitanBlue)));
    }

    /// <summary>Infusion: Glasflasche kopfüber im Drahtbügel, Tropfkammer, Schlauch mit Klemme und Nadel.</summary>
    private static void InfusionShape(List<ModelBox> l)
    {
        int glass = T.Tile(T.Jar), fluid = T.Tile(T.Fluid), rubber = E.Tile(E.Rubber), metal = T.Tile(T.Nickel);
        LateLathe(l, 8, 8, fluid, (6.2f, 7, 1.9f), (7, 11, 2.7f));
        LateLathe(l, 8, 8, glass, (11, 13.6f, 2.75f), (13.6f, 14.3f, 2.1f));
        LateRound(l, 8, 8, 8, 10.4f, 2.86f, T.Tile(T.Label));
        LateLathe(l, 8, 8, rubber, (5.4f, 6.3f, 1.2f));
        // Bügel
        foreach (float x in (float[])[4.8f, 10.8f]) l.Add(Lb(x, 7, 7.8f, x + 0.4f, 15, 8.2f, metal));
        l.Add(Lb(4.8f, 14.8f, 7.78f, 11.2f, 15.2f, 8.22f, metal));
        l.Add(Lb(7.8f, 15.1f, 7.8f, 8.2f, 16, 8.2f, metal));
        l.Add(Lb(7.8f, 15.7f, 7.8f, 9.2f, 16.1f, 8.2f, metal));
        // Tropfkammer und Schlauch in Bögen
        LateRound(l, 8, 8, 3.4f, 5.5f, 0.75f, glass);
        LateRound(l, 8, 8, 3.5f, 4.2f, 0.62f, fluid);
        l.Add(Lb(7.75f, 1.4f, 7.75f, 8.25f, 3.5f, 8.25f, fluid));
        l.Add(Lb(7.75f, 0.9f, 7.75f, 12, 1.4f, 8.25f, fluid));
        l.Add(Lb(11.5f, 1.3f, 7.76f, 12, 5.4f, 8.24f, fluid));
        l.Add(Lb(11.1f, 3, 7.3f, 12.4f, 4.2f, 8.7f, E.Tile(E.Accent)));
        l.Add(Lb(11.52f, 5.3f, 7.75f, 14, 5.8f, 8.25f, fluid));
        l.Add(Lb(13.4f, 4, 7.4f, 14.2f, 5.9f, 8.6f, rubber));
        l.Add(Lb(13.72f, 2, 7.92f, 13.88f, 4.1f, 8.08f, metal));
    }

    /// <summary>Autoinjektor: dicker Stift mit Sichtfenster, orangefarbener Druckkappe, Daumenring und vier Patronen im Magazin.</summary>
    private static void InjectorShape(List<ModelBox> l)
    {
        int body = T.Tile(T.Injector), dark = E.Tile(E.CorduraDark), accent = E.Tile(E.Accent), glass = T.Tile(T.Jar), fluid = T.Tile(T.Fluid), metal = T.Tile(T.NickelSteel);
        LateLathe(l, 8, 8, metal, (1.4f, 2.4f, 0.8f));
        LateLathe(l, 8, 8, accent, (2.2f, 3.6f, 1.5f));
        LateLathe(l, 8, 8, body, (3.6f, 12, 2.1f), (12, 12.8f, 1.7f));
        LateLathe(l, 8, 8, dark, (4.2f, 4.8f, 2.25f), (7.6f, 8, 2.25f), (11, 11.6f, 2.25f));
        l.Add(Lb(7.2f, 5, 9.6f, 8.8f, 7.4f, 10.3f, fluid));
        foreach (float x in (float[])[6.9f, 8.75f]) l.Add(Lb(x, 4.9f, 9.6f, x + 0.35f, 7.5f, 10.45f, metal));
        l.Add(Lb(7, 8.3f, 9.7f, 9, 10.7f, 10.25f, T.Tile(T.Label)));
        LateLathe(l, 8, 8, dark, (12.7f, 14.4f, 0.9f));
        LateLathe(l, 8, 8, accent, (14.3f, 15, 1.4f));
        // Magazin an der Seite: vier Patronen, man sieht die Köpfe
        l.Add(Lb(9.8f, 4.6f, 7, 12.4f, 11.4f, 9, dark));
        for (int i = 0; i < 4; i++)
        {
            float y = 5 + i * 1.6f;
            l.Add(Lb(12.2f, y, 7.4f, 12.8f, y + 1.1f, 8.6f, glass));
            l.Add(Lb(12.7f, y + 0.2f, 7.6f, 13.1f, y + 0.9f, 8.4f, metal));
        }
        // Clip zum Anstecken
        l.Add(Lb(4.9f, 11.4f, 7.6f, 6.2f, 11.9f, 8.4f, metal));
        l.Add(Lb(4.9f, 6, 7.6f, 5.3f, 11.8f, 8.4f, metal));
    }
}
