using Selfcraft.Core.Items;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Schutz für Arme und Beine als Körper: Oberarme, Unterarme, Schenkel (Polster, Kette, Platte) und Waden als Paar von Röhren mit offenem oberen Ende und Besatz. Man soll sie im
/// Fach unterscheiden: Oberarme kurz und gerade mit Abstand, Unterarme als V und zum Handgelenk hin schmal, Schenkel am Gürtel, Waden mit Wadenbauch und Fuß. Dazu
/// je Bauart eigenes Beiwerk (Bänder, Lamellenstreifen, Elbogenkachel, Schienbeingrat, Schnürung); Schurze (Schuppen, Lamellen, Brigantine, Leder) als Gürtel mit hängenden
/// Streifen; Knie als Paar von Kappen auf Riemen.
/// </summary>
public static partial class Models
{
    private static ArmorFormBuilder LimbsBuild(ArmorSpot spot, ArmorForm form, ArmorStuff stuff)
    {
        var b = new ArmorFormBuilder();
        // halbe Breite, halbe Tiefe, Höhe, Abstand der Mitte von der Mitte des Stücks
        var (hw, hd, h, at) = spot switch
        {
            ArmorSpot.UpperArms => (1.8f, 1.8f, 7.8f, 3.0f),
            ArmorSpot.Forearms => (1.8f, 1.8f, 6.4f, 2.1f),
            ArmorSpot.Thighs => (2.3f, 2.3f, 7.8f, 3.1f),
            _ => (1.9f, 2.1f, 9.2f, 2.7f),
        };
        float y0 = -h / 2, y1 = h / 2;
        foreach (int side in new[] { -1, 1 })
        {
            int from = b.List.Count;
            Tube(b, side * at, y0, y1, hw, hd, spot, form, stuff);
            if (spot != ArmorSpot.Forearms) continue;
            for (int i = from; i < b.List.Count; i++) b.List[i] = b.List[i] with { RotZ = side * -15, Ox = side * at, Oy = y0, Oz = 0 }; // oben auseinander
        }
        if (spot == ArmorSpot.Thighs) // Gürtel mit Schnalle, wie beim Schurz
        {
            float x = at + hw + 0.35f, z = hd + 0.35f;
            b.Ring(-x, x, y1 - 0.2f, y1 + 1.2f, -z, z, 0.8f, F.Strap);
            b.Box(-0.9f, 0.9f, y1 - 0.3f, y1 + 1.3f, z, z + 0.35f, F.Brass);
            b.Box(-0.35f, 0.35f, y1 + 0.2f, y1 + 0.75f, z + 0.3f, z + 0.65f, F.Dark);
        }
        return b;
    }

    /// <summary>Eine Röhre mit Besatz am oberen offenen Ende (der Boden ist dunkel), dazu das Beiwerk der Bauart.</summary>
    private static void Tube(ArmorFormBuilder b, float cx, float y0, float y1, float hw, float hd, ArmorSpot spot, ArmorForm form, ArmorStuff stuff)
    {
        int s = AfSurface(form, stuff), trim = AfTrim(form, stuff), m = AfMetal(stuff);
        float x0 = cx - hw, x1 = cx + hw;
        float taper = spot switch { ArmorSpot.UpperArms => 0.15f, ArmorSpot.Thighs => 0.35f, ArmorSpot.Shins => 0.5f, _ => 0.6f }, mid0 = (y0 + y1) / 2;
        b.Box(x0, x1, mid0, y1 - 0.8f, -hd, hd, s, top: F.Dark);                           // oben weiter, unten schmaler
        b.Box(x0 + taper, x1 - taper, y0, mid0, -hd + taper, hd - taper, s);
        b.Ring(x0 - 0.15f, x1 + 0.15f, y1 - 0.8f, y1, -hd - 0.15f, hd + 0.15f, 0.6f, trim);
        float flare = spot is ArmorSpot.Forearms ? 0.55f : spot is ArmorSpot.Shins or ArmorSpot.UpperArms ? 0.3f : 0;
        float low = taper - flare; // aufgeweiteter Rand am Handgelenk, Knöchel, Ellbogen
        if (flare > 0 && form != ArmorForm.Padding) b.Box(x0 + low, x1 - low, y0, y0 + 1.1f, -hd + low, hd - low, trim);
        if (spot == ArmorSpot.Shins)
        {
            b.Box(cx - 1.25f, cx + 1.25f, y0, y0 + 1.3f, hd - 1, hd + 2, form == ArmorForm.Padding ? s : trim); // der Fuß nach vorn
            b.Box(x0 + 0.2f, x1 - 0.2f, mid0 - 0.6f, y1 - 1.6f, -hd - 0.7f, -hd, s);                              // Wadenbauch hinten
        }
        float mid = (y0 + y1) / 2;
        float In(float y) => y < mid0 ? taper : 0; // so viel schmaler ist die Röhre in dieser Höhe
        switch (form)
        {
            case ArmorForm.Padding:
                foreach (float y in new[] { y0 + (y1 - y0) * 0.25f, y0 + (y1 - y0) * 0.65f })
                    b.Box(x0 - 0.2f + In(y), x1 + 0.2f - In(y), y, y + 0.55f, -hd - 0.2f + In(y), hd + 0.2f - In(y), F.Twine); // Bänder um das Polster
                b.Box(x0 - 0.1f + taper, x1 + 0.1f - taper, y0, y0 + 0.7f, -hd - 0.1f + taper, hd + 0.1f - taper, trim);
                break;
            case ArmorForm.Chain:
                b.Box(x0 - 0.1f + taper, x1 + 0.1f - taper, y0 - 0.1f, y0 + 0.4f, -hd - 0.1f + taper, hd + 0.1f - taper, F.Shadow + m);
                break;
            case ArmorForm.Plate:
                foreach (float y in new[] { y0 + (y1 - y0) * 0.33f, y0 + (y1 - y0) * 0.66f })
                    b.Box(x0 - 0.12f + In(y), x1 + 0.12f - In(y), y, y + 0.45f, -hd - 0.12f + In(y), hd + 0.12f - In(y), F.Shadow + m); // Fugen zwischen den Schienen
                b.Box(cx - 0.45f, cx + 0.45f, y0 + 1.0f, y1 - 1.2f, hd - taper, hd + 0.4f, F.Bright + m);           // Grat vorn
                break;
            case ArmorForm.Scale:
                b.Box(x0 - 0.1f, x1 + 0.1f, y0 + (y1 - y0) * 0.5f, y0 + (y1 - y0) * 0.5f + 0.4f, -hd - 0.1f, hd + 0.1f, F.Shadow + m);
                break;
            case ArmorForm.Lamellar:
                foreach (float y in new[] { y0 + (y1 - y0) * 0.3f, y0 + (y1 - y0) * 0.7f })
                    b.Box(x0 - 0.1f + In(y), x1 + 0.1f - In(y), y, y + 0.5f, -hd - 0.1f + In(y), hd + 0.1f - In(y), F.Twine);
                break;
            case ArmorForm.Brigandine:
                b.Box(x0 - 0.15f, x1 + 0.15f, mid - 0.3f, mid + 0.4f, -hd - 0.15f, hd + 0.15f, F.Strap);
                b.Box(cx - 0.55f, cx + 0.55f, mid - 0.45f, mid + 0.55f, hd + 0.1f, hd + 0.5f, F.Brass); // Schnalle vorn
                break;
            default: // Leder: Schnürschlitz vorn mit gekreuzten Bändern, Messingniete
                b.Box(cx - 0.4f, cx + 0.4f, y0 + 1.4f, y1 - 1.2f, hd - taper, hd + 0.3f, F.Dark);
                for (int i = 0; i < 3; i++)
                {
                    float y = y0 + 1.8f + i * ((y1 - y0 - 4.2f) / 2);
                    b.Box(cx - 0.95f, cx + 0.95f, y, y + 0.4f, hd - taper, hd + 0.45f, F.Twine);
                }
                break;
        }
        if (spot == ArmorSpot.UpperArms && form is ArmorForm.Plate or ArmorForm.Scale or ArmorForm.Lamellar or ArmorForm.Brigandine && cx != 0)
            b.Box(x0 + 0.2f, x1 - 0.2f, y0 - 0.0f, y0 + 1.7f, -hd - 0.9f, -hd, trim);                    // Ellbogenflügel
    }

    // ---------------- Schurze ----------------

    /// <summary>
    /// Schurz der Oberschenkel (Schuppen, Lamellen, Brigantine, Leder): ein Gürtel mit Schnalle und rundum hängende Streifen, vorn und hinten je vier, an den Seiten je zwei,
    /// unten etwas ausgestellt.
    /// </summary>
    private static ArmorFormBuilder SkirtBuild(ArmorForm form, ArmorStuff stuff)
    {
        var b = new ArmorFormBuilder();
        int s = AfSurface(form, stuff), trim = AfTrim(form, stuff), m = AfMetal(stuff);
        const float hx = 4.6f, hz = 3.8f, top = 3.4f;
        b.Ring(-hx, hx, top, top + 1.2f, -hz, hz, 0.9f, F.Strap);                         // Gürtel
        b.Box(-hx + 0.9f, hx - 0.9f, top, top + 0.4f, -hz + 0.9f, hz - 0.9f, F.Dark);
        b.Box(-0.9f, 0.9f, top - 0.1f, top + 1.3f, hz, hz + 0.35f, F.Brass);              // Schnalle
        b.Box(-0.35f, 0.35f, top + 0.35f, top + 0.85f, hz + 0.3f, hz + 0.6f, F.Dark);
        for (int i = 0; i < 4; i++)
        {
            float x = -hx + i * (2 * hx / 4), len = i is 0 or 3 ? 8.0f : 7.2f;
            Strip(b, x + 0.1f, x + 2 * hx / 4 - 0.1f, top, len, hz - 0.8f, hz, 0, form, s, trim, m);                          // vorn
            Strip(b, x + 0.1f, x + 2 * hx / 4 - 0.1f, top, len, -hz, -hz + 0.8f, 0, form, s, trim, m);                        // hinten
        }
        for (int i = 0; i < 2; i++)
        {
            float z = -hz + 0.8f + i * (hz - 0.8f);
            Strip(b, hx - 0.8f, hx, top, 7.6f, z, z + (hz - 0.8f) - 0.2f, 1, form, s, trim, m);                                // rechts
            Strip(b, -hx, -hx + 0.8f, top, 7.6f, z, z + (hz - 0.8f) - 0.2f, -1, form, s, trim, m);                             // links
        }
        return b;
    }

    /// <summary>Ein hängender Streifen vom Gürtel nach unten, unten nach außen geneigt (<paramref name="out"/> 0 vorn/hinten, ±1 rechts/links), mit Besatz am Ende.</summary>
    private static void Strip(ArmorFormBuilder b, float x0, float x1, float top, float len, float z0, float z1, int outward, ArmorForm form, int s, int trim, int m)
    {
        float y0 = top - len;
        float rx = outward == 0 ? (z0 > 0 ? -7 : 7) : 0, rz = outward == 1 ? 7 : outward == -1 ? -7 : 0;
        b.Turn(x0, x1, y0, top, z0, z1, s, rx, 0, rz, py: top, pz: (z0 + z1) / 2, px: (x0 + x1) / 2);
        // Besatz am unteren Ende und Beiwerk
        if (trim != s) b.Turn(x0 - 0.1f, x1 + 0.1f, y0 - 0.1f, y0 + 0.7f, z0 - 0.1f, z1 + 0.1f, trim, rx, 0, rz, py: top, pz: (z0 + z1) / 2, px: (x0 + x1) / 2);
        if (outward == 0 && form is ArmorForm.Brigandine or ArmorForm.Leather)
        {
            float cx = (x0 + x1) / 2, cz = (z0 + z1) / 2, sy = top - len * 0.55f;
            bool fr = z0 > 0;
            float zf = fr ? z1 : z0; // die Außenseite des Streifens
            b.Turn(cx - 0.3f, cx + 0.3f, sy, sy + 0.6f, fr ? zf - 0.05f : zf - 0.3f, fr ? zf + 0.3f : zf + 0.05f, F.Brass, rx, 0, 0, py: top, pz: cz, px: cx); // Messingniet
        }
    }

    // ---------------- Knie ----------------

    private static ArmorFormBuilder KneesBuild(ArmorForm form, ArmorStuff stuff)
    {
        var b = new ArmorFormBuilder();
        int s = AfSurface(form, stuff), trim = AfTrim(form, stuff), m = AfMetal(stuff);
        foreach (int side in new[] { -1, 1 })
        {
            float cx = side * 3.0f;
            if (form == ArmorForm.Padding)
            {
                b.Box(cx - 2.2f, cx + 2.2f, -2.2f, 2.2f, -2.0f, 2.8f, s);                       // dickes Kissen
                b.Box(cx - 1.7f, cx + 1.7f, -1.7f, 1.7f, 2.8f, 3.4f, s);
                b.Box(cx - 2.3f, cx + 2.3f, -0.3f, 0.5f, -2.1f, 2.9f, F.Twine);                  // Band ringsum
                b.Box(cx - 2.3f, cx + 2.3f, -2.3f, -1.6f, -2.1f, 2.9f, trim);
                b.Box(cx - 2.3f, cx + 2.3f, 1.6f, 2.3f, -2.1f, 2.9f, trim);
                continue;
            }
            b.Ring(cx - 2.2f, cx + 2.2f, -0.9f, 0.9f, -2.2f, 2.2f, 0.6f, F.Strap);              // Riemen um das Knie
            b.Box(cx - 2.2f, cx + 2.2f, -2.3f, 2.3f, 1.2f, 2.4f, s);                           // die Kappe: Sockel, Mitte, Spitze
            b.Box(cx - 1.7f, cx + 1.7f, -1.8f, 1.8f, 2.4f, 3.3f, s);
            b.Box(cx - 0.9f, cx + 0.9f, -1.0f, 1.0f, 3.3f, 3.9f, form == ArmorForm.Plate ? F.Bright + m : form == ArmorForm.Leather ? F.Brass : trim);
            b.Box(cx - 2.0f, cx + 2.0f, 2.3f, 3.0f, 1.2f, 2.5f, trim);                          // Rand oben und unten
            b.Box(cx - 2.0f, cx + 2.0f, -3.0f, -2.3f, 1.2f, 2.5f, trim);
            if (form is ArmorForm.Plate or ArmorForm.Scale or ArmorForm.Lamellar)
                b.Box(side > 0 ? cx + 2.2f : cx - 2.6f, side > 0 ? cx + 2.6f : cx - 2.2f, -0.5f, 0.5f, 0.3f, 1.4f, F.Bright + m); // Gelenkniet an der Außenseite
        }
        return b;
    }
}
