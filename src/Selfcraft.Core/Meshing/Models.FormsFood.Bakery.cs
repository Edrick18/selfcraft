using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Körper der Nahrung, Teil 3: Brot, Belegtes, Pasteten und Kuchen, Quark und Käse, Honigwabe (<c>Models.FormsFood.cs</c>).</summary>
public static partial class Models
{
    // ---------------- Brot ----------------

    /// <summary>Fladenbrot: eine flache, runde Scheibe mit Blasen auf der Oberseite, am Rand gebräunt, in der Mitte ein wenig gewölbt.</summary>
    private static List<ModelBox> FoodFlatbread()
    {
        var l = new List<ModelBox>();
        FdDisc(l, 5.6f, 0, 2.2f, FoodParts.CrustSide, -1, FoodParts.CrustFlat);
        l.Add(FdB(4.6f, 2.2f, 4.9f, 11.4f, 2.9f, 11.1f, FoodParts.CrustSide, top: FoodParts.CrustFlat));
        l.Add(FdB(5.8f, 2.9f, 6.4f, 10.2f, 3.3f, 9.6f, FoodParts.CrustSide, top: FoodParts.CrustFlat));
        return l;
    }

    /// <summary>Brotlaib: lang gestreckt, der Rücken gewölbt und mit schrägen Schnitten eingeritzt, dunkle Kruste.</summary>
    private static List<ModelBox> FoodLoaf() =>
    [
        FdB(2.4f, 0, 4.8f, 13.6f, 3f, 11.2f, FoodParts.CrustSide, top: FoodParts.CrustLoaf),
        FdB(3.2f, 3f, 5.6f, 12.8f, 4.4f, 10.4f, FoodParts.CrustSide, top: FoodParts.CrustLoaf),
        FdB(4.6f, 4.4f, 6.6f, 11.4f, 5.2f, 9.4f, FoodParts.CrustSide, top: FoodParts.CrustLoaf),
        FdB(1.6f, 0.4f, 6.4f, 2.4f, 2.6f, 9.6f, FoodParts.CrustSide, top: FoodParts.CrustLoaf), // das gebogene Ende
        FdB(13.6f, 0.4f, 6.4f, 14.4f, 2.6f, 9.6f, FoodParts.CrustSide, top: FoodParts.CrustLoaf),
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

    /// <summary>Eine ganze Pastete: runder Teigdeckel auf gerieften Rändern, oben ein Dampfloch; roh blass und grau, gebacken goldbraun.</summary>
    private static List<ModelBox> FoodPie(bool baked)
    {
        var l = new List<ModelBox>();
        int side = baked ? FoodParts.PieSide : FoodParts.PieRaw, top = baked ? FoodParts.PieBaked : FoodParts.PieRaw;
        float h = baked ? 2.8f : 2.4f;
        FdDisc(l, 5.6f, 0, h, side, -1, top);
        l.Add(FdB(4.2f, h, 5.0f, 11.8f, h + 0.8f, 11.0f, side, top: top));
        l.Add(FdB(5.6f, h + 0.8f, 6.4f, 10.4f, h + 1.2f, 9.6f, side, top: top));
        if (baked) l.Add(FdB(7.2f, h + 1.2f, 7.2f, 8.8f, h + 1.9f, 8.8f, FoodParts.PieSide, top: FoodParts.PieBaked)); // das Dampfloch mit einem Röllchen Teig
        return l;
    }

    /// <summary>
    /// Ein Kuchen: zwei Böden mit roter Konfitüre dazwischen, obenauf Zuckerguss mit Beeren; roh nur ein flacher Fladen heller Teig.
    /// </summary>
    private static List<ModelBox> FoodCake(bool baked)
    {
        var l = new List<ModelBox>();
        if (!baked)
        {
            FdDisc(l, 4.8f, 0, 3.2f, FoodParts.CakeRaw, -1, FoodParts.CakeRaw);
            l.Add(FdB(5.2f, 3.2f, 5.4f, 10.8f, 3.8f, 10.6f, FoodParts.CakeRaw, top: FoodParts.CakeRaw));
            return l;
        }
        FdDisc(l, 5.0f, 0, 2.4f, FoodParts.CakeSide, -1, FoodParts.CakeTop);
        FdDisc(l, 4.9f, 2.4f, 3.2f, FoodParts.CakeJam, -1, FoodParts.CakeJam);
        FdDisc(l, 5.0f, 3.2f, 5.4f, FoodParts.CakeSide, -1, FoodParts.CakeTop);
        l.Add(FdB(4.6f, 5.4f, 4.9f, 11.4f, 5.9f, 11.1f, FoodParts.Flour, top: FoodParts.Flour)); // Zuckerguss
        foreach (var (x, z, a) in new[] { (6.2f, 6.4f, 15f), (9.6f, 7.0f, 40f), (7.4f, 9.6f, 25f), (10.2f, 9.8f, 8f) })
            l.Add(FdBerry(x, 5.9f, z, 1.8f, a, FoodParts.Berry));
        return l;
    }

    /// <summary>
    /// Ein Stück Pastete oder Kuchen: ein Keil, dessen Spitze nach vorn zeigt, aus Streifen, die nach vorn schmaler werden; hinten die Kruste, an den Schnittflächen die Füllung.
    /// </summary>
    private static List<ModelBox> FoodWedge(bool cake)
    {
        var l = new List<ModelBox>();
        int cut = cake ? FoodParts.CakeCut : FoodParts.PieCut, side = cake ? FoodParts.CakeSide : FoodParts.PieSide, top = cake ? FoodParts.CakeTop : FoodParts.PieBaked;
        float h = cake ? 4.8f : 3.4f;
        float[] half = [3.6f, 3.0f, 2.4f, 1.8f, 1.2f, 0.6f];
        for (int i = 0; i < half.Length; i++)
        {
            float z = 4.2f + i * 1.4f;
            l.Add(FdB(8 - half[i], 0, z, 8 + half[i], h, z + 1.4f, cut, top: top));
        }
        l.Add(FdB(4.4f, 0, 3.4f, 11.6f, h, 4.2f, side, top: top)); // die Kruste hinten
        if (cake)
        {
            l.Add(FdB(5.2f, h, 4.2f, 10.8f, h + 0.5f, 7.2f, FoodParts.Flour)); // Zuckerguss
            l.Add(FdBerry(8.0f, h + 0.5f, 5.6f, 1.8f, 20, FoodParts.Berry));
        }
        else
        {
            l.Add(FdB(5.2f, h, 4.2f, 10.8f, h + 0.7f, 7.4f, side, top: top)); // der gewölbte Deckel
            l.Add(FdB(6.8f, h + 0.7f, 4.8f, 9.2f, h + 1.2f, 6.6f, side, top: top));
        }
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
