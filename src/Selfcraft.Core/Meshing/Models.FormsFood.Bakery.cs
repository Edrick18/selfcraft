using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Körper der Nahrung, Teil 3: Brot, Belegtes, Pasteten und Kuchen, Quark und Käse, Honigwabe (<c>Models.FormsFood.cs</c>).</summary>
public static partial class Models
{
    // ---------------- Brot ----------------

    private static readonly int[] FdFlourParts = [FoodParts.Flour, FoodParts.FlourRye, FoodParts.FlourFlax, FoodParts.FlourRice, FoodParts.FlourCassava,
        FoodParts.FlourAmaranth, FoodParts.FlourSunflower];
    private static readonly int[] FdDoughParts = [FoodParts.Dough, FoodParts.DoughRye, FoodParts.DoughFlax, FoodParts.DoughRice, FoodParts.DoughCassava,
        FoodParts.DoughAmaranth, FoodParts.DoughSunflower];
    private static readonly int[] FdCrustParts = [FoodParts.CrustLoaf, FoodParts.CrustRye, FoodParts.CrustFlax, FoodParts.CrustRice, FoodParts.CrustCassava,
        FoodParts.CrustAmaranth, FoodParts.CrustSunflower];

    /// <summary>Die Kachel der Oberfläche von Teig oder Brot, für die Backplätze im Ofen.</summary>
    private static int FdBreadPart(ushort id, int grain) =>
        Breads.IsDough(id) ? FdDoughParts[grain] : Breads.IsPartBaked(id) ? FoodParts.CrustSide : Breads.IsCharred(id) ? FoodParts.CrustCharred : FdCrustParts[grain];

    /// <summary>
    /// Mehl als Häufchen, Teig als Kugel, Brot als Laib: halbgebacken noch in der Farbe des Teigs mit ersten braunen Stellen, verkohlt schwarz mit
    /// ein paar Stellen Kruste; das Getreide sieht man an der Farbe.
    /// </summary>
    private static List<ModelBox> FoodBread(ushort id, int grain)
    {
        if (Breads.IsFlour(id)) return FoodFlourHeap(FdFlourParts[grain]);
        if (Breads.IsDough(id)) return FoodDough(FdDoughParts[grain]);
        if (Breads.IsPerfect(id))
            return grain == Breads.Spelt ? FoodLoaf(FoodParts.CrustSide, FoodParts.CrustLoaf) : FoodLoaf(FdCrustParts[grain], FdCrustParts[grain]);
        bool charred = Breads.IsCharred(id);
        int body = charred ? FoodParts.CrustCharred : FdDoughParts[grain];
        var l = FoodLoaf(body, body);
        int spot = charred ? FdCrustParts[grain] : FoodParts.CrustSide;
        l.Add(FdB(5.2f, 5.2f, 7f, 6.8f, 5.7f, 8.4f, spot));
        l.Add(FdB(8f, 5.2f, 8f, 9.4f, 5.7f, 9.1f, spot));
        l.Add(FdB(3.6f, 4.4f, 6f, 4.4f, 4.9f, 7.6f, spot));
        return l;
    }

    /// <summary>Brotlaib: lang gestreckt, der Rücken gewölbt, oben mit schrägen Schnitten.</summary>
    private static List<ModelBox> FoodLoaf(int side, int top) =>
    [
        FdB(2.4f, 0, 4.8f, 13.6f, 3f, 11.2f, side, top: top),
        FdB(3.2f, 3f, 5.6f, 12.8f, 4.4f, 10.4f, side, top: top),
        FdB(4.6f, 4.4f, 6.6f, 11.4f, 5.2f, 9.4f, side, top: top),
        FdB(1.6f, 0.4f, 6.4f, 2.4f, 2.6f, 9.6f, side, top: top), // das gebogene Ende
        FdB(13.6f, 0.4f, 6.4f, 14.4f, 2.6f, 9.6f, side, top: top),
    ];

    /// <summary>
    /// Eine Scheibe Brot, aufrecht und mit der Schnittfläche nach vorn: ein Rahmen aus Kruste um die helle, löchrige Krume, oben breiter wie ein Pilz.
    /// </summary>
    private static List<ModelBox> FoodBreadSlice()
    {
        const float z0 = 6.9f, z1 = 9.1f;
        return
        [
            FdB(4f, 3.2f, z0, 12f, 4.2f, z1, FoodParts.CrustSide),
            FdB(4f, 4.2f, z0, 5f, 9f, z1, FoodParts.CrustSide),
            FdB(11f, 4.2f, z0, 12f, 9f, z1, FoodParts.CrustSide),
            FdB(5f, 4.2f, z0, 11f, 9f, z1, FoodParts.CrumbBread, top: FoodParts.CrustSide),
            FdB(3.2f, 9f, z0, 4.4f, 11.6f, z1, FoodParts.CrustSide),
            FdB(11.6f, 9f, z0, 12.8f, 11.6f, z1, FoodParts.CrustSide),
            FdB(3.6f, 11.6f, z0, 12.4f, 12.8f, z1, FoodParts.CrustSide),
            FdB(4.4f, 9f, z0, 11.6f, 11.6f, z1, FoodParts.CrumbBread, top: FoodParts.CrustSide),
        ];
    }

    /// <summary>
    /// Sandwich: unten und oben eine Scheibe Brot, dazwischen Salat, Schinken und gedrehter Käse, von einem Zahnstocher mit roter Beere zusammengehalten; liegend, damit man die Lagen von der Seite sieht.
    /// </summary>
    private static List<ModelBox> FoodSandwich() =>
    [
        FdB(3.2f, 0, 3.8f, 12.8f, 1.6f, 12.2f, FoodParts.CrustSide, top: FoodParts.CrumbBread),
        FdB(2.6f, 1.6f, 3.2f, 13.4f, 2.4f, 12.8f, FoodParts.Lettuce),
        FdB(2.2f, 2.4f, 3.8f, 12.8f, 3.2f, 12.2f, FoodParts.Ham),
        FdR(3.6f, 3.2f, 4.2f, 12.4f, 4f, 11.8f, FoodParts.CheeseCut, 0, 20, 0, 8, 3.6f, 8),
        FdB(3.2f, 4f, 3.8f, 12.8f, 5.8f, 12.2f, FoodParts.CrustSide, top: FoodParts.CrustFlat),
        FdB(7.75f, 0.8f, 7.75f, 8.25f, 7.6f, 8.25f, FoodParts.StemBrown),
        FdB(7.2f, 7.6f, 7.2f, 8.8f, 9f, 8.8f, FoodParts.Berry),
    ];

    /// <summary>Belegtes Brot: eine Scheibe ohne Deckel, mit Butter bestrichen, belegt mit Schinken, einer schiefen Käsescheibe und einem Salatblatt.</summary>
    private static List<ModelBox> FoodOpenBread() =>
    [
        FdB(3.2f, 0, 3.8f, 12.8f, 1.8f, 12.2f, FoodParts.CrustSide, top: FoodParts.CrumbBread),
        FdB(3.6f, 1.8f, 4.2f, 12.4f, 2.2f, 11.8f, FoodParts.Butter),
        FdB(3.4f, 2.2f, 4.4f, 11.8f, 3f, 8.2f, FoodParts.Ham),
        FdB(4.6f, 2.2f, 8.2f, 12.2f, 2.8f, 11.6f, FoodParts.Ham),
        FdR(4.8f, 3f, 5.2f, 11.4f, 3.7f, 10.8f, FoodParts.CheeseCut, 0, 24, 0, 8, 3.3f, 8),
        FdR(2.6f, 3.3f, 8.4f, 7.4f, 3.8f, 12.4f, FoodParts.Lettuce, 0, -14, 6, 5, 3.5f, 10.4f),
        FdR(8.6f, 3.7f, 4.6f, 11.4f, 4.2f, 7.4f, FoodParts.Lettuce, 0, 30, -6, 10, 3.9f, 6),
    ];

    // ---------------- Pasteten und Kuchen ----------------

    /// <summary>Womit Pastete und Kuchen in der Hand gefüllt sind: Das Bild kennt nur die Gegenstandsnummer, darum immer Beeren.</summary>
    private static readonly int PieInHand = Pies.PieExtra([ItemIds.Berries, ItemIds.Berries, ItemIds.Berries, ItemIds.Berries], true), CakeInHand = Pies.CakeExtra(ItemIds.Berries, ItemIds.Berries);

    /// <summary>
    /// Pastete und Rührkuchen in Hand und Fach: derselbe Körper wie auf dem Brett (Models.Pies.cs), nur größer. Ein Stück ist ein Viertel davon, die Schnittflächen
    /// zum Betrachter.
    /// </summary>
    private static List<ModelBox> FoodBake(ushort id)
    {
        var board = new List<ModelBox>();
        if (id == ItemIds.RawCake) BatterOnBoard(board, new ItemStack(id, 1, 0, CakeInHand));
        else if (id == ItemIds.RawPie)
        {
            var items = new ItemStack[Sandwiches.Slots];
            items[Pies.BaseSlot] = new ItemStack(ItemIds.Dough, Pies.BaseDough + 1); // mit Deckel
            for (int i = 0; i < Pies.Layers; i++) items[Pies.FirstLayer + i] = new ItemStack(ItemIds.Berries, Pies.PerLayer);
            RawPieOnBoard(board, items);
        }
        else CutOnBoard(board, new ItemStack(id, Pies.IsSlice(id) ? 1 : Pies.Pieces, 0, Pies.IsCake(id) ? CakeInHand : PieInHand));
        var l = new List<ModelBox>();
        Place(l, board, 0, 0, 0, Pies.IsSlice(id) ? 1.8f : 1.25f);
        return l;
    }

    // ---------------- Milchprodukte ----------------

    /// <summary>Quark: ein weißer, körniger Klecks aus Lagen, obenauf eine Spitze, an der Seite ein zerlaufener Rand.</summary>
    private static List<ModelBox> FoodQuark() =>
    [
        FdB(3.4f, 0, 4.4f, 12.6f, 2.4f, 11.6f, FoodParts.Curd),
        FdB(4.4f, 2.4f, 5.2f, 11.6f, 4.4f, 10.8f, FoodParts.Curd),
        FdB(5.8f, 4.4f, 6.2f, 10.2f, 5.8f, 9.8f, FoodParts.Curd),
        FdB(6.8f, 5.8f, 7.0f, 9.2f, 6.8f, 9.0f, FoodParts.Curd),
        FdB(7.4f, 6.8f, 7.6f, 8.6f, 7.6f, 8.4f, FoodParts.Curd),
        FdB(12.2f, 0, 6.6f, 14f, 1.6f, 9.6f, FoodParts.Curd),
        FdB(2.4f, 0, 7.0f, 3.8f, 1.2f, 9.0f, FoodParts.Curd),
    ];

    /// <summary>
    /// Frischer Käse: ein blasser, ganzer Laib, weich an den Kanten und oben leicht gewölbt; das Tuch, in dem er ausgewrungen wurde, hat sich eingedrückt. Lagen von unten
    /// nach oben, jede aus Streifen hintereinander.
    /// </summary>
    private static List<ModelBox> FoodCheeseFresh()
    {
        var l = new List<ModelBox>();
        (float Y0, float Y1, float In)[] layers = [(0, 0.7f, 0.5f), (0.7f, 3.4f, 0), (3.4f, 4.2f, 0.6f), (4.2f, 4.7f, 1.7f)];
        (float Z, float Hx)[] rows = [(4.6f, 2.4f), (3.6f, 3.7f), (2.2f, 4.6f)]; // halbe Tiefe und Breite des Runds, von außen nach innen
        foreach (var (y0, y1, inset) in layers)
            for (int i = 0; i < rows.Length; i++)
            {
                float outer = rows[i].Z - inset, hx = rows[i].Hx - inset;
                if (i == rows.Length - 1)
                {
                    l.Add(FdB(8 - hx, y0, 8 - outer, 8 + hx, y1, 8 + outer, FoodParts.CheeseFresh));
                    continue;
                }
                float inner = rows[i + 1].Z - inset;
                l.Add(FdB(8 - hx, y0, 8 - outer, 8 + hx, y1, 8 - inner, FoodParts.CheeseFresh));
                l.Add(FdB(8 - hx, y0, 8 + inner, 8 + hx, y1, 8 + outer, FoodParts.CheeseFresh));
            }
        return l;
    }

    /// <summary>
    /// Käse: ein runder Laib mit gelbem Wachsrand, ein Viertel herausgeschnitten, so dass man die löchrige Schnittfläche sieht; der Laib besteht aus Streifen hintereinander.
    /// </summary>
    private static List<ModelBox> FoodCheeseWheel()
    {
        const float h = 4.6f;
        var l = new List<ModelBox>();
        // von hinten (−Z) nach vorn: vorn fehlt die rechte Hälfte (das herausgeschnittene Viertel)
        (float Z0, float Z1, float Hx, bool Half)[] rows = [(2.6f, 4.0f, 2.8f, false), (4.0f, 5.6f, 4.2f, false), (5.6f, 8.0f, 5.2f, false), (8.0f, 9.8f, 5.2f, true), (9.8f, 11.2f, 4.2f, true), (11.2f, 12.6f, 2.8f, true)];
        foreach (var (z0, z1, hx, half) in rows)
            l.Add(FdB(8 - hx, 0, z0, half ? 8f : 8 + hx, h, z1, FoodParts.CheeseRind, top: FoodParts.CheeseRind));
        // die beiden Schnittflächen: eine nach rechts (an der Mittellinie), eine nach vorn (am Rand der hinteren Hälfte)
        l.Add(FdB(8f, 0, 8f, 8.5f, h, 12.6f, FoodParts.CheeseCut));
        l.Add(FdB(8f, 0, 8f, 13.2f, h, 8.5f, FoodParts.CheeseCut));
        return l;
    }

    // ---------------- Honig ----------------

    /// <summary>Honigwabe: eine Scheibe aus sechseckigen Zellen, vorn und hinten goldene Zellen und Wachsdeckel, oben unregelmäßig abgebrochen, unten tropft Honig.</summary>
    private static List<ModelBox> FoodHoneycomb()
    {
        return
        [
            FdB(3.2f, 2.4f, 6.2f, 12.8f, 11.4f, 9.8f, FoodParts.CombFace, FoodParts.CombEdge, FoodParts.CombEdge),
            FdB(4.4f, 11.4f, 6.6f, 9.8f, 12.4f, 9.4f, FoodParts.CombFace, FoodParts.CombEdge, FoodParts.CombEdge),
            FdB(10f, 11.4f, 6.8f, 12.2f, 12f, 9.2f, FoodParts.CombFace, FoodParts.CombEdge, FoodParts.CombEdge),
            FdB(4.6f, 0.9f, 9.8f, 5.9f, 2.4f, 10.4f, FoodParts.HoneyDrip),
            FdB(9.6f, 0.2f, 5.8f, 10.9f, 2.4f, 6.2f, FoodParts.HoneyDrip),
            FdB(7.0f, 1.4f, 9.8f, 8.0f, 2.4f, 10.3f, FoodParts.HoneyDrip),
        ];
    }
}
