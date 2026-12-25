using Selfcraft.Core.Items;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die ganzen Stücke: die alten Metallrüstungen (Helm, Brustpanzer, Beinschienen, Stiefel je Kupfer, Bronze, Eisen, Stahl; sie stellen Polster, Kette und Platte
/// des Metalls dar, wie <see cref="ArmorParts.Legacy"/>) und die drei zusammengebauten Stücke (Kopf-, Körper-, Beinrüstung mit allen Schichten). Kettenringe und
/// Metallplättchen formt die Gruppe der Stoffe.
/// </summary>
public static partial class Models
{
    /// <summary>Ein altes ganzes Metallstück: Helm mit Kettenbehang, Brustpanzer mit Schulterstücken, Beinschienen als Paar mit Knie und Schenkel, Stiefel als Paar.</summary>
    private static List<ModelBox>? OldMetalForm(int m, ArmorPiece piece)
    {
        if (m < 0) return null;
        var stuff = (ArmorStuff)((int)ArmorStuff.Copper + m);
        var b = new ArmorFormBuilder();
        switch (piece)
        {
            case ArmorPiece.Helmet:
                PlateHelm(b, m, collar: false);
                MailAventail(b, m, m == 2 ? -0.8f : -3.0f, m is 1 or 3 ? 2 : 4); // Bronze- und Stahlhelm haben selbst schon viele Teile
                break;
            case ArmorPiece.Chest:
                return Finish(ChestBuild(ArmorForm.Plate, stuff, true));
            case ArmorPiece.Legs:
                PlateLegs(b, m);
                break;
            default:
                foreach (int side in new[] { -1, 1 })
                    Boot(b, side * 2.7f, F.Leather, F.Bright + m, F.Leather, F.Sole, false, F.Plate + m);
                foreach (int side in new[] { -1, 1 })
                {
                    float cx = side * 2.7f;
                    b.Box(cx - 1.2f, cx + 1.2f, -0.4f, 3.0f, 1.8f, 2.4f, F.Plate + m);               // Schienbeinplatte
                    b.Box(cx - 0.35f, cx + 0.35f, 0.0f, 2.8f, 2.4f, 2.7f, F.Bright + m);
                    b.Box(cx - 2.0f, cx + 2.0f, -2.2f, -1.4f, -2.3f, 4.1f, F.Shadow + m);             // Ristband
                }
                break;
        }
        return Finish(b);
    }

    /// <summary>
    /// Der Kettenbehang unter einem Helm: Nacken und Seiten hängen ab <paramref name="top"/> herunter und fallen auf die Schultern, am Saum 0, 2 oder 4 Zacken (<paramref name="teeth"/>), hinten zuerst.
    /// </summary>
    private static void MailAventail(ArmorFormBuilder b, int m, float top, int teeth)
    {
        int ch = F.Chain + m;
        foreach (float a in new[] { 180f, 135, -135, 90, -90 }) b.Facet(ch, a, 5.1f, -5.8f, 3.9f, top, 2.1f, 0.6f);
        foreach (float a in new[] { 157.5f, -157.5f, 112.5f, -112.5f }.Take(teeth)) b.Facet(ch, a, 5.4f, -6.6f, 5.1f, -5.5f, 0.9f, 0.5f);
    }

    /// <summary>
    /// Beinschutz als Paar, je Bein in drei Stücken übereinander: Schenkelplatte, Kniekappe, Schiene mit Grat und weitem Rand; Riemen mit Schnallen. Alles im Metall
    /// <paramref name="m"/>.
    /// </summary>
    private static void PlateLegs(ArmorFormBuilder b, int m, bool padded = false)
    {
        int pl = F.Plate + m, br = F.Bright + m, sd = F.Shadow + m;
        foreach (int side in new[] { -1, 1 })
        {
            float cx = side * 2.5f;
            b.Box(cx - 2.0f, cx + 2.0f, 1.0f, 5.4f, -2.0f, 2.0f, pl);                         // Schenkelplatte
            b.Box(cx - 2.2f, cx + 2.2f, 4.6f, 5.4f, -2.2f, 2.2f, br);
            b.Box(cx - 2.1f, cx + 2.1f, 2.6f, 3.1f, -2.1f, 2.1f, sd);
            b.Box(cx - 1.8f, cx + 1.8f, -0.9f, 1.0f, 1.4f, 2.6f, pl);                          // Knie
            b.Box(cx - 0.9f, cx + 0.9f, -0.3f, 0.5f, 2.6f, 3.2f, br);
            b.Box(cx - 1.6f, cx + 1.6f, -5.6f, -0.9f, -1.9f, 1.9f, pl);                        // Schiene
            b.Box(cx - 0.35f, cx + 0.35f, -5.2f, -1.2f, 1.9f, 2.3f, br);
            b.Box(cx - 1.9f, cx + 1.9f, -5.6f, -4.6f, -2.2f, 2.2f, br);
            b.Box(cx - 1.7f, cx + 1.7f, -3.2f, -2.7f, -2.0f, 2.0f, sd);
            b.Box(cx - 2.2f, cx + 2.2f, 3.6f, 4.2f, -2.3f, 2.3f, F.Strap);
            b.Box(cx - 0.5f, cx + 0.5f, 3.5f, 4.3f, 2.2f, 2.6f, F.Brass);
            if (padded) b.Box(cx - 2.3f, cx + 2.3f, 5.4f, 6.4f, -2.3f, 2.3f, F.PadLinen);       // das Polster schaut oben hervor
        }
    }

    // ---------------- Die zusammengebauten Stücke ----------------

    /// <summary>
    /// Kopf-, Körper- und Beinrüstung: alle Schichten übereinander, wie das Symbol sie zeigt (Stahl außen, Eisenketten darunter, Leinenpolster am Rand): ein Nasenhelm mit
    /// Kettenhaube und Polsterkragen, ein Plattenharnisch mit Kettenärmeln und Polstersaum, Beinschienen mit Kettenhose und Polster.
    /// </summary>
    private static List<ModelBox> AssembledForm(ArmorPiece zone)
    {
        var b = new ArmorFormBuilder();
        switch (zone)
        {
            case ArmorPiece.Helmet:
                PlateHelm(b, 3, 2);
                MailAventail(b, 2, -0.8f, 0);
                foreach (float a in new[] { 180f, 135, -135, 90, -90 }) b.Facet(F.PadLinen, a, 5.4f, -7.4f, 4.6f, -5.6f, 2.2f, 0.8f); // Polsterkragen
                break;
            case ArmorPiece.Chest:
                foreach (var box in ChestBuild(ArmorForm.Plate, ArmorStuff.Steel, true).List) b.List.Add(box);
                b.Pair(5.6f, 6.6f, -0.6f, 1.4f, -2.4f, 2.4f, F.Chain + 2);                      // Kettenärmel unter den Schultern
                b.Box(-4.0f, 4.0f, -7.4f, -6.5f, -2.8f, 2.8f, F.PadLinen);                       // Polstersaum
                break;
            default:
                PlateLegs(b, 3, true);
                b.Pair(0.3f, 4.8f, 0.6f, 1.2f, -2.5f, 2.5f, F.Chain + 2);
                break;
        }
        return Finish(b);
    }
}
