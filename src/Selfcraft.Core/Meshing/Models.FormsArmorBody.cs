using Selfcraft.Core.Items;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Rumpfschutz als Körper: Wams, Kettenhemd, Brustpanzer (Platte je Metall: Brustscheibe an Riemen, Muskelpanzer, Spangenpanzer, Plattenharnisch), Schuppen-, Lamellen- und
/// Lederharnisch, Brigantine; dazu die Schultern als Paar (Polsterwülste, Kettenkragen, Plattenkappen aus überlappenden Streifen, Schuppen, Lamellen, Brigantine, Leder).
/// Der Rumpf ist ein gestufter Körper (Hüfte, Brust, Schulterjoch mit Halsausschnitt), die Bauart bestimmt Fläche und Beiwerk.
/// </summary>
public static partial class Models
{
    /// <summary>
    /// Der Rumpf in Stufen: Unterleib (z ±2,4), Brust (z ±2,8), Schulterjoch (z ±2,3). Gibt nichts zurück; Maße: Brust halb <paramref name="half"/> breit, von
    /// <paramref name="hem"/> (unten) bis 4,8 (Schulter), der Halsausschnitt ist ein dunkler Boden.
    /// </summary>
    private static void Torso(ArmorFormBuilder b, int tile, float half = 3.8f, float hem = -5.0f, int collar = -1, int collarTop = -1)
    {
        b.Box(-(half - 0.3f), half - 0.3f, hem, -0.6f, -2.4f, 2.4f, tile);
        b.Box(-half, half, -0.6f, 3.4f, -2.8f, 2.8f, tile);
        b.Box(-(half - 0.3f), half - 0.3f, 3.4f, 4.8f, -2.3f, 2.3f, tile);
        b.Box(-1.4f, 1.4f, 4.8f, 5.3f, -1.1f, 1.1f, F.Dark);
        if (collar >= 0) b.Ring(-2.0f, 2.0f, 4.8f, 5.6f, -1.7f, 1.7f, 0.6f, collar, collarTop);
    }

    private static ArmorFormBuilder ChestBuild(ArmorForm form, ArmorStuff stuff, bool withShoulders)
    {
        var b = new ArmorFormBuilder();
        int m = AfMetal(stuff);
        switch (form)
        {
            case ArmorForm.Padding: PaddedDoublet(b, stuff); break;
            case ArmorForm.Chain: MailShirt(b, m); break;
            case ArmorForm.Plate: PlateCuirass(b, m, withShoulders); break;
            case ArmorForm.Scale: ScaleArmor(b, m); break;
            case ArmorForm.Lamellar: LamellarArmor(b, m); break;
            case ArmorForm.Brigandine: Brigandine(b, m); break;
            default: LeatherHarness(b); break;
        }
        return b;
    }

    /// <summary>Wams: dickes Polster um den Rumpf, Leinen in Steppnähten, Fell mit hellem Saum; vorn geschnürt, an den Schultern Wülste für die Ärmellöcher.</summary>
    private static void PaddedDoublet(ArmorFormBuilder b, ArmorStuff stuff)
    {
        int s = AfSurface(ArmorForm.Padding, stuff), trim = AfTrim(ArmorForm.Padding, stuff);
        bool fur = stuff == ArmorStuff.Fur;
        Torso(b, s, 3.8f, -4.8f, trim);
        b.Pair(3.6f, 5.2f, 2.0f, 4.4f, -2.3f, 2.3f, s);                        // Wülste an den Armlöchern
        b.Box(-4.2f, 4.2f, -5.4f, -4.4f, -2.8f, 2.8f, trim);                   // Saum
        b.Box(-0.25f, 0.25f, -4.4f, 4.6f, 2.8f, 3.1f, fur ? F.Strap : F.Twine); // Schnürung
        for (int i = 0; i < 4; i++) b.Box(-0.9f, 0.9f, -3.4f + i * 2.4f, -3.0f + i * 2.4f, 2.8f, 3.2f, fur ? F.Strap : F.Twine);
    }

    /// <summary>Kettenhemd: Ringgeflecht mit kurzen Ärmeln, am Saum Zacken, am Hals ein Lederrand.</summary>
    private static void MailShirt(ArmorFormBuilder b, int m)
    {
        int ch = F.Chain + m;
        Torso(b, ch, 3.6f, -4.6f, F.Strap);
        b.Pair(3.3f, 5.8f, 0.8f, 4.4f, -2.3f, 2.3f, ch);                       // kurze Ärmel
        b.Pair(5.3f, 5.9f, 0.6f, 4.4f, -2.4f, 2.4f, F.Strap);                  // Ärmelsaum
        for (int i = 0; i < 5; i++)                                             // Zacken am Saum, vorn und hinten
        {
            float x = (i - 2) * 1.4f - 0.625f, down = AfRank(i, 5) % 2 * 0.7f;
            b.Box(x, x + 1.25f, -5.8f + down, -4.6f, 1.8f, 2.6f, ch);
            b.Box(x, x + 1.25f, -5.8f + down, -4.6f, -2.6f, -1.8f, ch);
        }
        b.Pair(3.0f, 3.9f, -5.8f, -4.6f, -1.4f, 1.4f, ch);                      // und an den Seiten
    }

    /// <summary>Gürtel um den Rumpf mit Schnalle vorn (Leder, Messing).</summary>
    private static void BeltOn(ArmorFormBuilder b, float y0, float y1, float half, float depth, int belt = F.Strap)
    {
        b.Box(-half, half, y0, y1, -depth, depth, belt);
        b.Box(-0.8f, 0.8f, y0 - 0.1f, y1 + 0.1f, depth, depth + 0.45f, F.Brass);
        b.Box(-0.3f, 0.3f, y0 + 0.2f, y1 - 0.2f, depth + 0.35f, depth + 0.8f, F.Dark);
    }

    /// <summary>
    /// Eine Scheibe aus gestuften Kästen (ein Achteck): Mitte (<paramref name="cx"/>, <paramref name="cy"/>), Halbmesser <paramref name="r"/>. Die drei Kästen stehen um je
    /// ein Zehntel Pixel versetzt, damit ihre Flächen nicht in einer Ebene liegen (das Netz flimmerte sonst, und die Trennung rückte sie dünn).
    /// </summary>
    private static void Octagon(ArmorFormBuilder b, float cx, float cy, float r, float z0, float z1, int tile)
    {
        b.Box(cx - r, cx + r, cy - r * 0.5f, cy + r * 0.5f, z0, z1 - 0.2f, tile);
        b.Box(cx - r * 0.78f, cx + r * 0.78f, cy - r * 0.78f, cy + r * 0.78f, z0 + 0.2f, z1, tile);
        b.Box(cx - r * 0.5f, cx + r * 0.5f, cy - r, cy + r, z0 + 0.1f, z1 - 0.1f, tile);
    }

    private static void PlateCuirass(ArmorFormBuilder b, int m, bool withShoulders)
    {
        int pl = F.Plate + m, br = F.Bright + m, sd = F.Shadow + m;
        switch (AfStyle(m))
        {
            case 0: // Kupfer: getriebene Brust- und Rückenscheibe an Lederriemen
                Octagon(b, 0, 0.6f, 4.2f, 1.9f, 2.9f, sd);                                  // Rand der Scheibe (dunkler, etwas größer)
                Octagon(b, 0, 0.6f, 3.7f, 2.4f, 3.3f, pl);
                Octagon(b, 0, 0.6f, 1.6f, 3.2f, 3.9f, br);                                  // Buckel
                Octagon(b, 0, 0.6f, 3.7f, -3.3f, -2.4f, pl);                                 // Rückenscheibe
                Octagon(b, 0, 0.6f, 4.2f, -2.9f, -1.9f, sd);
                for (int i = 0; i < 4; i++)                                                  // Niete rund um den Buckel
                {
                    float a = i * 90 * MathF.PI / 180 + 0.785f;
                    float x = MathF.Cos(a) * 2.7f, y = 0.6f + MathF.Sin(a) * 2.7f;
                    b.Box(x - 0.4f, x + 0.4f, y - 0.4f, y + 0.4f, 3.25f, 3.65f, br);
                }
                b.Pair(1.9f, 3.0f, 2.8f, 5.4f, 1.4f, 2.3f, F.Strap);                           // Schulterriemen vorn und hinten, darüber verbunden
                b.Pair(1.9f, 3.0f, 2.8f, 5.4f, -2.3f, -1.4f, F.Strap);
                b.Pair(1.9f, 3.0f, 4.6f, 5.4f, -2.3f, 2.3f, F.Strap);
                b.Pair(3.4f, 4.4f, -3.6f, -2.8f, -2.4f, 2.4f, F.Strap);                         // Seitenriemen
                b.Box(-4.4f, 4.4f, -3.4f, -2.6f, -2.0f, -1.5f, F.Strap);
                b.Box(-4.4f, 4.4f, -3.4f, -2.6f, 1.5f, 2.0f, F.Strap);
                b.Pair(3.9f, 4.7f, -3.5f, -2.5f, -0.5f, 0.5f, F.Brass);                         // Schnallen
                break;
            case 1: // Bronze: Muskelpanzer, darunter Lederstreifen mit Bronzeenden
                Torso(b, pl, 3.8f, -4.4f, br);
                b.Pair(0.3f, 3.3f, 0.6f, 2.8f, 2.7f, 3.3f, br);                               // Brustmuskeln
                b.Pair(0.3f, 3.0f, 0.1f, 0.6f, 2.75f, 3.15f, sd);
                for (int i = 0; i < 3; i++) b.Pair(0.4f, 1.9f, -3.3f + i * 1.2f, -2.4f + i * 1.2f, 2.3f, 2.8f, br); // Bauchmuskeln
                b.Box(-0.3f, 0.3f, -4.2f, 2.9f, 2.8f, 3.2f, sd);                                // die Rinne in der Mitte
                b.Pair(2.2f, 3.4f, 3.9f, 5.0f, -2.6f, 2.6f, pl);                               // Schulterstücke
                b.Pair(2.4f, 3.2f, 4.6f, 5.2f, -2.4f, 2.4f, br);
                for (int i = 0; i < 4; i++)                                                      // Lederstreifen unter dem Saum
                {
                    float x = (i - 1.5f) * 1.8f - 0.75f;
                    b.Box(x, x + 1.5f, -6.4f, -4.4f, 1.9f, 2.5f, F.Strap);
                    b.Box(x - 0.1f, x + 1.6f, -6.4f, -5.8f, 1.8f, 2.6f, br);
                    b.Box(x, x + 1.5f, -6.4f, -4.4f, -2.5f, -1.9f, F.Strap);
                    b.Box(x - 0.1f, x + 1.6f, -6.4f, -5.8f, -2.6f, -1.8f, br);
                }
                break;
            case 2: // Eisen: Brust und Rücken aus genieteten Spangen, unten schaut die Kette vor
                Torso(b, pl, 3.8f, -4.2f, sd);
                b.Box(-4.1f, 4.1f, -3.6f, -2.9f, -2.7f, 2.7f, sd);                              // Bauchband
                b.Box(-4.4f, 4.4f, 0.8f, 1.6f, -3.0f, 3.0f, sd);                                // Brustband
                b.Box(-0.7f, 0.7f, -4.2f, 4.6f, 2.8f, 3.3f, br);                                // Spange vorn
                b.Box(-0.7f, 0.7f, -4.2f, 4.6f, -3.3f, -2.8f, br);                              // und hinten
                b.Pair(2.6f, 3.5f, 0.9f, 1.5f, 3.0f, 3.4f, br);                                 // Niete
                b.Pair(2.6f, 3.5f, -3.5f, -3.0f, 2.7f, 3.1f, br);
                b.Pair(1.6f, 3.2f, 4.4f, 5.4f, -2.6f, 2.6f, pl);                                // Schulterspangen
                b.Pair(2.0f, 2.8f, 5.2f, 5.7f, -2.0f, 2.0f, br);
                b.Box(-3.6f, 3.6f, -5.6f, -4.2f, -2.3f, 2.3f, F.Chain + m);                     // die Kette darunter
                for (int i = 0; i < 4; i++) b.Box((i - 1.5f) * 1.8f - 0.6f, (i - 1.5f) * 1.8f + 0.6f, -6.4f + AfRank(i, 4) % 2 * 0.4f, -5.6f, 1.8f, 2.4f, F.Chain + m);
                break;
            default: // Stahl: Plattenharnisch, Brustplatte mit Grat, darunter überlappende Schöße, Schulterkappen
                Torso(b, pl, 3.8f, -3.2f, br);
                b.Box(-3.2f, 3.2f, -0.4f, 3.6f, 2.8f, 3.5f, pl);                                 // vorgewölbte Brust
                b.Box(-0.35f, 0.35f, -0.4f, 3.8f, 3.4f, 3.9f, br);                              // Grat
                b.Box(-3.2f, 3.2f, -0.4f, 3.6f, -3.5f, -2.8f, pl);                              // Rücken
                b.Box(-4.3f, 4.3f, -4.2f, -3.0f, -2.9f, 2.9f, pl);                              // Schöße: drei überlappende Streifen
                b.Box(-4.6f, 4.6f, -5.4f, -4.2f, -3.1f, 3.1f, pl);
                b.Box(-4.9f, 4.9f, -6.4f, -5.4f, -3.3f, 3.3f, pl);
                b.Box(-4.4f, 4.4f, -4.4f, -4.0f, -3.3f, 3.3f, br);                           // blanke Kanten
                b.Box(-4.7f, 4.7f, -5.6f, -5.2f, -3.5f, 3.5f, br);
                b.Box(-5.0f, 5.0f, -6.6f, -6.2f, -3.7f, 3.7f, br);
                b.Pair(2.2f, 4.2f, 3.8f, 4.8f, -2.6f, 2.6f, pl);                                // Schulterkappen
                b.Pair(3.4f, 4.8f, 3.0f, 4.0f, -2.5f, 2.5f, pl);
                b.Pair(3.2f, 3.9f, 0.8f, 1.5f, 3.4f, 3.8f, br);                                 // Niete
                break;
        }
        if (withShoulders) // die alten ganzen Stücke trugen auch Schulterstücke
        {
            b.Pair(3.9f, 6.1f, 3.4f, 4.6f, -2.7f, 2.7f, pl);
            b.Pair(4.3f, 6.5f, 2.4f, 3.4f, -2.9f, 2.9f, pl);
            b.Pair(4.7f, 6.7f, 1.4f, 2.4f, -3.0f, 3.0f, br);
        }
    }

    private static void ScaleArmor(ArmorFormBuilder b, int m)
    {
        int sc = F.Scale + m;
        Torso(b, sc, 3.8f, -4.4f, F.Shadow + m);
        b.Pair(3.5f, 5.0f, 2.2f, 4.4f, -2.3f, 2.3f, sc);                                 // Schulterschuppen
        b.Pair(1.8f, 2.8f, 3.4f, 5.2f, -2.4f, 2.4f, F.Strap);                           // Schulterriemen
        for (int i = 0; i < 5; i++)                                                       // der untere Rand hängt in einzelnen Schuppenreihen
        {
            float x = (i - 2) * 1.5f - 0.7f;
            b.Box(x, x + 1.4f, -5.8f, -4.4f, 2.0f, 2.8f, sc);
            b.Box(x, x + 1.4f, -5.8f, -4.4f, -2.8f, -2.0f, sc);
        }
        BeltOn(b, -3.8f, -3.0f, 4.0f, 2.7f);
    }

    private static void LamellarArmor(ArmorFormBuilder b, int m)
    {
        int la = F.Lamella + m;
        Torso(b, la, 3.8f, -4.6f, F.Strap);
        b.Pair(3.5f, 5.0f, 2.2f, 4.4f, -2.3f, 2.3f, la);                                 // Schulterkappen
        b.Pair(1.8f, 3.0f, 3.2f, 5.4f, -2.4f, 2.4f, F.Strap);                            // Lederjoch
        b.Pair(3.9f, 4.5f, -4.4f, 3.0f, -1.4f, -0.8f, F.Twine);                          // Schnürung an den Seiten
        b.Pair(3.9f, 4.5f, -4.4f, 3.0f, 0.8f, 1.4f, F.Twine);
        for (int i = 0; i < 4; i++) b.Pair(3.5f, 4.6f, -3.8f + i * 2.2f, -3.2f + i * 2.2f, -0.9f, 0.9f, F.Twine);
        for (int i = 0; i < 4; i++)                                                       // Schurz aus einzelnen Lamellenstreifen
        {
            float x = (i - 1.5f) * 2.0f - 0.9f;
            b.Box(x, x + 1.8f, -6.2f, -4.6f, 2.0f, 2.7f, la);
            b.Box(x, x + 1.8f, -6.2f, -4.6f, -2.7f, -2.0f, la);
        }
        BeltOn(b, -3.8f, -3.0f, 4.0f, 2.7f);
    }

    private static void Brigandine(ArmorFormBuilder b, int m)
    {
        int bg = F.Brigandine + m;
        Torso(b, bg, 3.8f, -4.6f, F.Strap);
        b.Pair(3.5f, 5.0f, 2.2f, 4.4f, -2.3f, 2.3f, bg);
        b.Pair(1.6f, 2.8f, 3.4f, 5.4f, -2.4f, 2.4f, F.Strap);                            // Schulterriemen
        b.Box(-0.7f, 0.7f, -4.6f, 4.4f, 2.8f, 3.2f, F.Strap);                            // Verschlussleiste vorn mit Messingnieten
        for (int i = 0; i < 4; i++) b.Box(-0.4f, 0.4f, -3.8f + i * 2.4f, -3.2f + i * 2.4f, 3.15f, 3.5f, F.Brass);
        b.Box(-4.1f, 4.1f, -5.4f, -4.6f, -2.7f, 2.7f, F.Strap);                          // Saum
        b.Pair(3.4f, 4.4f, -0.8f, 0.2f, 2.8f, 3.3f, F.Brass);                            // Nietköpfe an der Schulterleiste
    }

    /// <summary>Lederharnisch: Brust- und Rückenschale, helle Kanten, Seitenschnürung, Schulterriemen mit Schnallen, am Saum hängende Streifen.</summary>
    private static void LeatherHarness(ArmorFormBuilder b)
    {
        Torso(b, F.Leather, 3.8f, -4.4f, F.Burnish);
        b.Box(-4.1f, 4.1f, -4.8f, -4.4f, -2.7f, 2.7f, F.Burnish);                        // helle Saumkante
        b.Pair(3.5f, 5.0f, 2.2f, 4.2f, -2.3f, 2.3f, F.Leather);
        b.Pair(3.4f, 5.1f, 2.0f, 2.5f, -2.4f, 2.4f, F.Burnish);
        b.Pair(1.6f, 2.8f, 3.4f, 5.4f, -2.4f, 2.4f, F.Strap);
        b.Pair(2.0f, 2.8f, 3.6f, 4.4f, 2.3f, 2.9f, F.Brass);                             // Schnalle am Riemen
        b.Pair(3.9f, 4.5f, -3.6f, 3.0f, -0.9f, 0.9f, F.Dark);                            // Seitenschnürung
        for (int i = 0; i < 5; i++) b.Pair(3.95f, 4.6f, -3.2f + i * 1.3f, -2.7f + i * 1.3f, -1.2f, 1.2f, F.Twine);
        for (int i = 0; i < 5; i++)                                                       // hängende Lederstreifen
        {
            float x = (i - 2) * 1.6f - 0.7f;
            b.Box(x, x + 1.4f, -6.2f, -4.8f, 2.0f, 2.6f, F.Strap);
            b.Box(x, x + 1.4f, -6.2f, -4.8f, -2.6f, -2.0f, F.Strap);
        }
        b.Box(-0.5f, 0.5f, -4.2f, 3.4f, 2.8f, 3.1f, F.Dark);                             // Mittelnaht
    }

    // ---------------- Schultern ----------------

    private static ArmorFormBuilder ShouldersBuild(ArmorForm form, ArmorStuff stuff)
    {
        var b = new ArmorFormBuilder();
        int m = AfMetal(stuff);
        switch (form)
        {
            case ArmorForm.Padding: PaddedShoulders(b, stuff); break;
            case ArmorForm.Chain: MailMantle(b, m); break;
            case ArmorForm.Plate: Pauldrons(b, F.Plate + m, F.Bright + m, F.Bright + m, true); break;
            case ArmorForm.Scale: Pauldrons(b, F.Scale + m, F.Shadow + m, F.Shadow + m, false); break;
            case ArmorForm.Lamellar: Pauldrons(b, F.Lamella + m, F.Strap, F.Twine, false); break;
            case ArmorForm.Brigandine: Pauldrons(b, F.Brigandine + m, F.Strap, F.Brass, false); break;
            default: Pauldrons(b, F.Leather, F.Burnish, F.Brass, false, true); break;
        }
        return b;
    }

    /// <summary>Zwei gepolsterte Wülste, mit Zwirn zusammengebunden.</summary>
    private static void PaddedShoulders(ArmorFormBuilder b, ArmorStuff stuff)
    {
        int s = AfSurface(ArmorForm.Padding, stuff), trim = AfTrim(ArmorForm.Padding, stuff);
        b.Pair(1.4f, 5.8f, -1.2f, 1.4f, -2.8f, 2.8f, s);
        b.Pair(2.0f, 5.4f, 1.4f, 2.6f, -2.2f, 2.2f, s);
        b.Pair(2.6f, 5.0f, -2.2f, -1.2f, -2.4f, 2.4f, s);
        b.Pair(1.4f, 5.9f, -0.3f, 0.3f, -2.9f, 2.9f, trim);                                 // Saum
        b.Pair(2.0f, 2.8f, 1.0f, 2.8f, -2.4f, 2.4f, trim);
        b.Box(-1.5f, 1.5f, 0.2f, 0.9f, -0.5f, 0.5f, F.Twine);                               // das Band dazwischen
    }

    /// <summary>Kettenkragen: ein weites Schulterstück mit Halsausschnitt, vorn und hinten ein Behang, rundum ein Zackensaum.</summary>
    private static void MailMantle(ArmorFormBuilder b, int m)
    {
        int ch = F.Chain + m;
        b.Box(-6, 6, 0.4f, 2.0f, -4.4f, -1.8f, ch);                                         // hinten
        b.Box(-6, 6, 0.4f, 2.0f, 1.8f, 4.4f, ch);                                           // vorn
        b.Pair(2.0f, 6, 0.4f, 2.0f, -1.8f, 1.8f, ch);
        b.Box(-1.8f, 1.8f, 0.4f, 0.85f, -1.8f, 1.8f, F.Dark);                                // der Halsausschnitt
        b.Pair(4.6f, 6.0f, -0.8f, 0.4f, -3.8f, 3.8f, ch);                                   // die Schultern hängen über die Arme
        b.Box(-5.2f, 5.2f, -0.8f, 0.4f, 3.0f, 4.4f, ch);
        b.Box(-5.2f, 5.2f, -0.8f, 0.4f, -4.4f, -3.0f, ch);
        for (int i = 0; i < 7; i++)
        {
            float x = (i - 3) * 1.6f - 0.7f, d = AfRank(i, 7) % 2 * 0.6f;
            b.Box(x, x + 1.4f, -1.8f - d, -0.8f, 3.4f, 4.4f, ch);
            b.Box(x, x + 1.4f, -1.8f - d, -0.8f, -4.4f, -3.4f, ch);
        }
        b.Ring(-2.2f, 2.2f, 2.0f, 2.6f, -2.2f, 2.2f, 0.7f, F.Strap);                        // Kragenrand aus Leder
    }

    /// <summary>
    /// Ein Paar Schulterkappen, jede aus drei überlappenden, nach außen größer werdenden Streifen, etwas nach außen geneigt, mit einem Riemen dazwischen.
    /// <paramref name="rim"/> ist der Besatz der untersten Kante, <paramref name="stud"/> Niete oder Schnallen.
    /// </summary>
    private static void Pauldrons(ArmorFormBuilder b, int tile, int rim, int stud, bool ridge, bool buckled = false)
    {
        // jede Kappe ist ein gewölbter Stapel: oben schmal, nach unten breiter, unten ein Rand
        b.Pair(1.9f, 4.5f, 2.4f, 3.4f, -1.9f, 1.9f, tile);
        b.Pair(1.3f, 5.1f, 1.3f, 2.4f, -2.6f, 2.6f, tile);
        b.Pair(0.9f, 5.5f, 0.2f, 1.3f, -3.1f, 3.1f, tile);
        b.Pair(0.7f, 5.7f, -0.5f, 0.2f, -3.3f, 3.3f, rim);
        if (ridge) b.Pair(2.2f, 4.2f, 3.4f, 3.9f, -0.45f, 0.45f, F.Bright + (tile - F.Plate)); // Grat
        b.Pair(4.9f, 5.7f, 0.5f, 1.1f, -0.4f, 0.4f, stud);
        b.Pair(2.6f, 3.4f, 2.0f, 2.6f, 2.55f, 3.1f, stud);
        b.Pair(2.6f, 3.4f, 2.0f, 2.6f, -3.1f, -2.55f, stud);
        b.Box(-1.6f, 1.6f, 0.6f, 1.6f, -0.7f, 0.7f, F.Strap);                               // Riemen zwischen den Kappen
        if (buckled) b.Pair(1.0f, 1.8f, 0.4f, 1.8f, 0.6f, 1.2f, F.Brass);
    }
}
