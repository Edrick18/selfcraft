using Selfcraft.Core.Items;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kopfschutz als Körper: Hauben (gesteppt, Ringgeflecht, Leder), Helme (Platte je Metall wie an der Figur: genietete Kupferkappe, Bronzehelm mit Kamm und Wangenklappen,
/// Eisen-Spangenhelm mit Nasenschutz, geschlossener Stahlhelm mit Visier), Schuppen-, Lamellen- und Brigantinenhelme, dazu Visier und Helmzier (Tuch, Fell, Knochen).
/// Die Kuppeln sind rund, aus schrägen Platten (<see cref="ArmorFormBuilder.Shell"/>). Alles hat die Vorderseite nach +Z, ist etwa neun Pixel breit und hoch und steht um die Mitte.
/// </summary>
public static partial class Models
{
    private static ArmorFormBuilder HelmBuild(ArmorForm form, ArmorStuff stuff)
    {
        var b = new ArmorFormBuilder();
        int m = AfMetal(stuff);
        switch (form)
        {
            case ArmorForm.Padding: PaddedCoif(b, stuff); break;
            case ArmorForm.Chain: MailCoif(b, m); break;
            case ArmorForm.Plate: PlateHelm(b, m); break;
            case ArmorForm.Scale: ScaleHelm(b, m); break;
            case ArmorForm.Lamellar: LamellarHelm(b, m); break;
            case ArmorForm.Brigandine: BrigandineCap(b, m); break;
            default: LeatherCap(b); break;
        }
        return b;
    }

    /// <summary>
    /// Der Körper einer Haube um den Kopf: runde Kuppel, Stirnband über dem Gesicht, Wangen, Nacken und das dunkle Innere, vorn der Ausschnitt mit seinem Besatz.
    /// </summary>
    private static void Coif(ArmorFormBuilder b, int s, int trim, float r, float rise)
    {
        b.Vault(s, 1.6f, rise, r);
        foreach (float a in new[] { 180f, 135, -135, 90, -90 }) b.Facet(s, a, r - 0.4f, -3.4f, r, 1.8f, r * 0.415f, 0.8f); // Nacken und Seiten
        foreach (float a in new[] { 0f, 45, -45 }) b.Facet(s, a, r, 0.3f, r, 1.8f, r * 0.415f, 1.2f);                      // über der Öffnung
        foreach (float a in new[] { 56f, -56 }) b.Facet(s, a, r - 0.6f, -3.4f, r - 0.1f, 0.5f, 1.35f, 0.8f);               // Wangen
        b.Box(-2.6f, 2.6f, -3.2f, 0.5f, -1.7f, -1.2f, F.Dark);                  // das Innere
        b.Box(-2.7f, 2.7f, -3.5f, -3.0f, -2.8f, 1.6f, F.Dark);
        b.Pair(2.0f, 2.6f, -3.3f, 0.6f, 3.0f, 3.7f, trim);                      // Besatz am Gesichtsrand
        b.Box(-2.2f, 2.2f, 0.2f, 0.8f, 3.6f, r + 0.25f, trim);
    }

    /// <summary>Polsterhaube: gesteppte Kuppel, vorn ein Gesichtsausschnitt mit Besatz, hinten ein Nackenteil, ein Kragen auf den Schultern, zwei Kinnbänder.</summary>
    private static void PaddedCoif(ArmorFormBuilder b, ArmorStuff stuff)
    {
        int s = AfSurface(ArmorForm.Padding, stuff), trim = AfTrim(ArmorForm.Padding, stuff);
        Coif(b, s, trim, 4.1f, 3.6f);
        foreach (float a in new[] { 180f, 135, -135, 90, -90, 48, -48 }) b.Facet(s, a, 5.0f, -4.9f, 3.7f, -3.0f, 2.0f, 0.7f); // Kragen auf den Schultern
        b.Pair(1.3f, 1.8f, -6.0f, -3.4f, 3.0f, 3.5f, F.Twine);                  // Kinnbänder
        if (stuff == ArmorStuff.Fur) b.Turn(-1.2f, 1.2f, 4.6f, 5.6f, -1.2f, 1.2f, F.FurTrim, 0, 45, 0); // heller Pelzschopf obenauf
        else b.Box(-0.5f, 0.5f, 4.8f, 5.6f, -0.5f, 0.5f, F.Twine);               // Knopf
    }

    /// <summary>Kettenhaube: Ringe um Kopf, Kinn und Nacken, weiter Kragen mit Zacken am Saum, vorn ein Ausschnitt mit Lederrand.</summary>
    private static void MailCoif(ArmorFormBuilder b, int m)
    {
        int s = F.Chain + m;
        Coif(b, s, F.Strap, 4.1f, 3.5f);
        foreach (float a in new[] { 180f, 135, -135, 90, -90, 46, -46 }) b.Facet(s, a, 5.6f, -4.9f, 3.8f, -3.0f, 2.3f, 0.6f); // weiter Kragen
        foreach (float a in new[] { 180f, 135, -135, 90, -90 }) b.Facet(s, a, 5.75f, -5.8f, 5.4f, -4.6f, 0.9f, 0.5f);         // Zacken am Saum
    }

    // ---------------- Platte: je Metall eine eigene Bauweise ----------------

    /// <summary>
    /// Helm aus Platte: die Bauweise folgt dem Metall (0 Kupfer, 1 Bronze, 2 Eisen, 3 Stahl), sofern <paramref name="style"/> nicht eine andere wählt;
    /// <paramref name="collar"/>: der Stahlhelm bekommt unten seinen Halsreif.
    /// </summary>
    private static void PlateHelm(ArmorFormBuilder b, int m, int style = -1, bool collar = true)
    {
        int pl = F.Plate + m, br = F.Bright + m, sd = F.Shadow + m;
        switch (style < 0 ? AfStyle(m) : style)
        {
            case 0: // Kupferzeit: getriebene Kappe mit genietetem Rand und Wangenklappen
                OpenCap(b, pl, sd, 3.7f, cap: false);
                Rivets(b, br, 4.55f, -0.6f, 0.2f, 0.45f);
                Disc(b, br, 3.4f, 4.3f, 1.35f);
                break;
            case 1: // Antike: gegossene Glocke mit Stirnband, Wangen und Nackenschirm, darauf der Kamm für den Busch
                b.Vault(pl, 0.6f, 4.0f, 4.1f, false);
                b.Octagon(br, -0.6f, 0.8f, 4.4f);                                                 // Stirnband
                foreach (float a in new[] { 90f, -90, 58, -58 }) b.Facet(pl, a, 3.7f, -3.8f, 4.1f, -0.4f, 1.4f, 0.7f); // Wangenklappen
                foreach (float a in new[] { 90f, -90, 58, -58 }) b.Facet(br, a, 3.85f, -4.1f, 3.9f, -3.5f, 1.45f, 0.9f); // mit blanker Kante
                foreach (float a in new[] { 180f, 135, -135 }) b.Facet(pl, a, 5.0f, -3.4f, 4.0f, -0.4f, 1.9f, 0.6f);     // Nackenschirm, unten nach hinten ausgestellt
                b.Box(-2.2f, 2.2f, -3.2f, -0.5f, -3.2f, -2.8f, F.Dark);
                Comb(b, br, 0.5f, 4.35f, 0.7f, 5.4f);
                b.Box(-0.8f, 0.8f, 4.0f, 5.9f, -1.0f, 1.0f, br);
                break;
            case 2: // Frühmittelalter: Kegel mit Spangen und Nasenschutz
                b.Shell(pl, -0.2f, 4.1f, (3.4f, 2.7f), (1.1f, 5.4f), false);
                b.Octagon(sd, -1.2f, 0.3f, 4.4f);
                b.Box(-0.45f, 0.45f, -3.2f, 0.2f, 4.0f, 4.75f, pl);                               // Nasenschutz
                b.Box(-0.8f, 0.8f, -3.6f, -3.1f, 3.9f, 4.85f, sd);
                for (int i = 0; i < 4; i++)                                                       // die vier Spangen folgen dem Kegel
                {
                    b.Facet(br, ArmorFormBuilder.Eighth(i * 2), 4.35f, 0.0f, 3.62f, 3.0f, 0.55f, 0.6f);
                    b.Facet(br, ArmorFormBuilder.Eighth(i * 2), 3.65f, 2.75f, 1.35f, 5.6f, 0.5f, 0.65f);
                }
                b.Turn(-1.1f, 1.1f, 4.8f, 5.8f, -1.1f, 1.1f, br, 0, 45, 0);
                b.Box(-0.45f, 0.45f, 5.6f, 6.5f, -0.45f, 0.45f, sd);
                if (style < 0) foreach (float a in new[] { 45f, -45, 135, -135 }) b.Facet(br, a, 4.7f, -0.85f, 4.7f, -0.05f, 0.4f, 0.6f); // Niete am Rand
                break;
            default: // Spätmittelalter: ganz geschlossener Helm mit Kamm, vorgewölbtem Visier und Atemschlitzen
                b.Octagon(pl, -3.6f, 1.8f, 4.2f);
                b.Vault(pl, 1.4f, 3.7f, 4.2f);
                Comb(b, br, 0.4f, 4.4f, 1.6f, 5.7f);
                foreach (float a in new[] { 30f, -30 })                                           // Visier: zwei Hälften, die vorn in einem Grat zusammenlaufen
                {
                    b.Facet(pl, a, 5.6f, -1.2f, 4.5f, 1.6f, 2.9f, 0.9f);
                    b.Facet(pl, a, 4.3f, -3.6f, 5.6f, -1.1f, 2.9f, 0.9f);
                    b.Facet(F.Dark, a, 5.25f, 0.1f, 5.0f, 0.75f, 1.7f, 0.5f);                     // Sehschlitz
                    b.Facet(F.Dark, a - 9, 5.05f, -2.5f, 5.45f, -1.7f, 0.35f, 0.5f);              // Atemlöcher
                    b.Facet(F.Dark, a + 9, 5.05f, -2.5f, 5.45f, -1.7f, 0.35f, 0.5f);
                }
                if (collar) b.Octagon(sd, -4.4f, -3.4f, 3.8f);                                    // Halsreif, sofern kein Kettenbehang darunter hängt
                b.Pair(3.9f, 4.7f, -0.4f, 0.5f, 0.2f, 1.1f, br);                                  // Drehniet des Visiers
                break;
        }
    }

    /// <summary>Niete ringsum auf einem Rand: je einer in der Mitte und zwei an den Ecken jeder Seite.</summary>
    private static void Rivets(ArmorFormBuilder b, int tile, float r, float y0, float y1, float half)
    {
        for (int i = 0; i < 8; i++) b.Facet(tile, ArmorFormBuilder.Eighth(i), r + 0.2f, y0, r + 0.2f, y1, half, 0.6f);
    }

    /// <summary>
    /// Ein Kamm oder eine Naht von vorn nach hinten über die Kuppel: unten steil, oben flach, wie die Platten darunter (<see cref="ArmorFormBuilder.Vault"/>).
    /// </summary>
    private static void Comb(ArmorFormBuilder b, int tile, float half, float r, float y0, float top)
    {
        float rise = top - y0;
        foreach (float a in new[] { 0f, 180 })
        {
            b.Facet(tile, a, r, y0, r * 0.84f, y0 + rise * 0.55f, half, 0.8f);
            b.Facet(tile, a, r * 0.86f, y0 + rise * 0.52f, r * 0.36f, top, half, 0.8f);
        }
        b.Box(-half, half, top - 0.7f, top + 0.05f, -r * 0.4f, r * 0.4f, tile);
    }

    /// <summary>Eine kleine runde Scheibe obenauf (zwei Kästen über Eck), schließt die Kuppel statt des Deckels.</summary>
    private static void Disc(ArmorFormBuilder b, int tile, float y0, float y1, float half)
    {
        b.Box(-half, half, y0, y1, -half, half, tile);
        b.Turn(-half, half, y0 + 0.1f, y1 - 0.1f, -half, half, tile, 0, 45, 0);
    }

    /// <summary>
    /// Kappe mit offenem Gesicht: runde Kuppel auf einem Rand ringsum, an den Seiten und hinten die Wand (Wangen und Nacken), vorn der Ausschnitt mit dunklem Inneren.
    /// </summary>
    private static void OpenCap(ArmorFormBuilder b, int tile, int rim, float rise, float lowest = -3.6f, bool cap = true)
    {
        b.Vault(tile, 0.3f, rise, 4.1f, cap);
        b.Octagon(rim, -0.9f, 0.5f, 4.45f);                                      // Rand rund um die Kappe
        CapWall(b, tile, lowest);
    }

    /// <summary>Wangenklappen, Seiten und Nacken unter dem Rand einer Kappe, dahinter das dunkle Innere.</summary>
    private static void CapWall(ArmorFormBuilder b, int tile, float lowest)
    {
        foreach (float a in new[] { 180f, 135, -135, 90, -90 }) b.Facet(tile, a, 4.0f, lowest, 4.1f, -0.7f, 1.7f, 0.7f);
        b.Box(-2.2f, 2.2f, lowest + 0.2f, -0.8f, -3.3f, -2.9f, F.Dark);
    }

    private static void ScaleHelm(ArmorFormBuilder b, int m)
    {
        OpenCap(b, F.Scale + m, F.Shadow + m, 4.4f, -4.0f, false);
        foreach (float a in new[] { 58f, -58 }) b.Facet(F.Scale + m, a, 3.8f, -4.4f, 4.1f, -0.7f, 1.2f, 0.7f); // die Wangenklappen reichen weiter nach vorn
        Disc(b, F.Shadow + m, 4.0f, 4.9f, 1.4f);
        b.Box(-0.6f, 0.6f, 4.7f, 5.7f, -0.6f, 0.6f, F.Bright + m);              // Knauf
    }

    private static void LamellarHelm(ArmorFormBuilder b, int m)
    {
        int la = F.Lamella + m;
        b.Shell(la, 0.1f, 4.1f, (3.5f, 2.4f), (1.1f, 5.0f), false);
        b.Octagon(F.Strap, -0.9f, 0.3f, 4.45f);                                  // Lederband am Rand
        CapWall(b, la, -3.8f);
        Disc(b, F.Bright + m, 4.6f, 5.4f, 1.2f);
        b.Box(-0.4f, 0.4f, 5.1f, 7.2f, -0.4f, 0.4f, F.Bright + m);              // Spitze für den Busch
    }

    private static void BrigandineCap(ArmorFormBuilder b, int m)
    {
        OpenCap(b, F.Brigandine + m, F.Strap, 3.5f, -3.4f, false);
        Rivets(b, F.Brass, 4.45f, -0.5f, 0.1f, 0.4f);                            // Messingnieten im Lederrand
        Disc(b, F.Brass, 3.2f, 4.0f, 1.3f);
    }

    private static void LeatherCap(ArmorFormBuilder b)
    {
        b.Vault(F.Leather, 0.2f, 3.6f, 4.0f);
        b.Octagon(F.Burnish, -0.9f, 0.4f, 4.3f);                                 // geglätteter Rand
        foreach (float a in new[] { 90f, -90 }) b.Facet(F.Leather, a, 4.0f, -4.4f, 4.1f, -0.7f, 1.7f, 0.7f);          // lange Ohrenklappen
        foreach (float a in new[] { 180f, 135, -135 }) b.Facet(F.Leather, a, 4.2f, -3.0f, 4.0f, -0.7f, 1.7f, 0.7f);   // Nacken
        b.Box(-2.2f, 2.2f, -2.8f, -0.8f, -3.3f, -2.9f, F.Dark);
        b.Pair(3.2f, 3.7f, -5.8f, -4.2f, -0.3f, 0.2f, F.Strap);                  // Kinnbänder
        b.Pair(3.0f, 3.9f, -4.7f, -4.1f, -0.6f, 0.5f, F.Strap);
        Rivets(b, F.Brass, 4.3f, -0.5f, 0.0f, 0.4f);                             // Messingnieten
        Comb(b, F.Strap, 0.3f, 4.1f, 0.3f, 4.0f);                                // Naht über Stirn und Scheitel
    }

    // ---------------- Visier und Helmzier ----------------

    /// <summary>Visier: gewölbte Gesichtsplatte mit Nasengrat, zwei Sehschlitzen, Atemlöchern, Stirnleiste, Flügeln und einem Drehniet an jeder Seite.</summary>
    private static ArmorFormBuilder VisorBuild(int m)
    {
        var b = new ArmorFormBuilder();
        int pl = F.Plate + m, br = F.Bright + m;
        b.Box(-3.0f, 3.0f, -3.4f, 2.8f, 0.2f, 1.6f, pl);
        b.Box(-2.0f, 2.0f, -4.2f, -3.4f, 0.4f, 1.4f, pl);                       // Kinn
        b.TurnPair(2.5f, 4.0f, -3.0f, 2.4f, -1.6f, 1.0f, pl, 0, 38, 0);          // Flügel, nach hinten gebogen
        b.Box(-3.2f, 3.2f, 2.2f, 3.0f, -0.2f, 1.8f, br);                         // Stirnleiste
        b.Box(-0.5f, 0.5f, -2.6f, 1.0f, 1.4f, 2.4f, br);                         // Nasengrat
        b.Pair(0.8f, 2.7f, 0.8f, 1.5f, 1.45f, 1.8f, F.Dark);                     // Sehschlitze
        b.Pair(1.0f, 1.7f, -1.0f, -0.5f, 1.45f, 1.8f, F.Dark);                   // Atemlöcher
        b.Pair(1.0f, 1.7f, -2.0f, -1.5f, 1.45f, 1.8f, F.Dark);
        b.Pair(3.9f, 4.7f, 0.5f, 1.5f, -0.9f, 0.1f, br);                         // Drehniet
        return b;
    }

    private static ArmorFormBuilder CrestBuild(ArmorStuff stuff)
    {
        var b = new ArmorFormBuilder();
        switch (stuff)
        {
            case ArmorStuff.Linen: // wehendes Tuch, unten fest gebunden, weht nach hinten und gabelt sich in zwei Schwalbenschwänze
            {
                b.Box(-1.3f, 1.3f, -3.4f, -1.6f, -1.3f, 1.3f, F.Twine);
                b.Box(-1.2f, 1.2f, -1.6f, 1.6f, -1.0f, 1.0f, F.CrestCloth);
                b.Box(-1.4f, 1.4f, -0.2f, 0.3f, -1.4f, 1.4f, F.Twine);
                float y = 1.6f, z = 0;
                (float Angle, float Half)[] run = [(-14, 2.4f), (-36, 2.3f), (-58, 2.1f)];
                foreach (var (angle, half) in run)
                {
                    float rad = angle * MathF.PI / 180, dy = MathF.Cos(rad) * 3.2f, dz = MathF.Sin(rad) * 3.2f;
                    float my = y + dy / 2, mz = z + dz / 2;
                    b.Turn(-half, half, my - 1.6f, my + 1.6f, mz - 0.4f, mz + 0.4f, F.CrestCloth, angle, 0, 0);
                    y += dy; z += dz;
                }
                foreach (int side in new[] { -1, 1 })                                      // zwei Enden, leicht gespreizt
                {
                    float rad = -80 * MathF.PI / 180, dy = MathF.Cos(rad) * 3.4f, dz = MathF.Sin(rad) * 3.4f;
                    float x0 = side < 0 ? -2.3f : 0.1f, x1 = side < 0 ? -0.1f : 2.3f;
                    b.Turn(x0, x1, y + dy / 2 - 1.7f, y + dy / 2 + 1.7f, z + dz / 2 - 0.35f, z + dz / 2 + 0.35f, F.CrestCloth, -80, side * 14, 0);
                }
                break;
            }
            case ArmorStuff.Fur: // Bürstenkamm von vorn nach hinten, in der Mitte am höchsten
                b.Box(-1.5f, 1.5f, -1.6f, -0.2f, -5.0f, 5.0f, F.Strap);
                b.Box(-1.6f, 1.6f, -1.2f, -0.6f, -5.2f, 5.2f, F.Twine);
                for (int i = 0; i < 8; i++)
                {
                    float z = -4.9f + i * 1.25f, h = 4.2f - MathF.Abs(i - 3.5f) * 0.55f;
                    b.Box(-1.1f, 1.1f, -0.2f, h, z, z + 1.1f, F.CrestFur);
                }
                break;
            default: // Knochen: zwei geschwungene Hörner auf einem gebundenen Sockel
                b.Box(-3.0f, 3.0f, -2.0f, -0.6f, -1.4f, 1.4f, F.Strap);
                b.Box(-3.2f, 3.2f, -1.4f, -0.8f, -1.6f, 1.6f, F.Twine);
                b.TurnPair(1.2f, 2.8f, -0.6f, 2.0f, -0.9f, 0.9f, F.Bone, 0, 0, -6);
                b.TurnPair(1.8f, 3.2f, 1.6f, 3.8f, -0.8f, 0.8f, F.Bone, 0, 0, -22);
                b.TurnPair(3.0f, 4.2f, 3.2f, 5.2f, -0.7f, 0.7f, F.Bone, 0, 0, -42);
                b.TurnPair(4.5f, 5.4f, 4.6f, 6.0f, -0.6f, 0.6f, F.Bone, 0, 0, -62);
                break;
        }
        return b;
    }
}
