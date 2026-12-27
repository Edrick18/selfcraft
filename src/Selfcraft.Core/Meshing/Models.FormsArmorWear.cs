using Selfcraft.Core.Items;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Kleidung als Körper: Strohhut, Leinenkapuze, Grasumhang, Fellweste, Grasrock, Leinenhose, Bastsandalen, Leinenschuhe, Fellmütze, Pelzmantel, Fellhose, Fellstiefel und
/// Leinenhemd. Jedes Stück besteht aus seinem Stoff (Stroh geflochten, Gras in Halmen, Bast, gewebtes Leinen, Fell mit hellem Pelzbesatz); Schuhe und Hosen kommen als Paar.
/// </summary>
public static partial class Models
{
    private static List<ModelBox>? ClothingForm(ushort id)
    {
        var b = new ArmorFormBuilder();
        if (id == ItemIds.StrawHat) StrawHat(b);
        else if (id == ItemIds.LinenHood) LinenHood(b);
        else if (id == ItemIds.GrassCape) GrassCape(b);
        else if (id == ItemIds.FurVest) FurVest(b);
        else if (id == ItemIds.GrassSkirt) GrassSkirt(b);
        else if (id == ItemIds.LinenTrousers) Trousers(b, F.Linen, F.Twine, F.Twine, false);
        else if (id == ItemIds.GrassSandals) Sandals(b);
        else if (id == ItemIds.LinenShoes) LinenShoes(b);
        else if (id == ItemIds.FurHat) FurHat(b);
        else if (id == ItemIds.FurCoat) FurCoat(b);
        else if (id == ItemIds.FurLeggings) Trousers(b, F.PadFur, F.FurTrim, F.Strap, true);
        else if (id == ItemIds.FurBoots) { foreach (int side in new[] { -1, 1 }) Boot(b, side * 2.7f, F.PadFur, F.FurTrim, F.PadFur, F.Sole, true); }
        else if (id == ItemIds.LinenShirt) LinenShirt(b);
        else if (id == ItemIds.BeeHat) BeeHat(b);
        else if (id == ItemIds.BeeJacket) BeeJacket(b);
        else if (id == ItemIds.BeeTrousers) Trousers(b, F.Canvas, F.Twine, F.Twine, false);
        else if (!ClothingPackShape(b, id)) return null; // Content/Clothing
        return Finish(b);
    }

    /// <summary>Strohhut: gewölbter runder Kopf aus geflochtenem Stroh, breite, zum Rand hin fallende Krempe, ein Band aus Bast.</summary>
    private static void StrawHat(ArmorFormBuilder b)
    {
        b.Vault(F.Straw, 0.3f, 4.2f, 3.2f);
        for (int i = 0; i < 8; i++)
        {
            float a = ArmorFormBuilder.Eighth(i);
            b.Facet(F.Bast, a, 3.5f, 0.5f, 3.4f, 1.7f, 1.42f, 0.7f);                        // Band
            b.Facet(F.Straw, a, 4.5f, 0.0f, 2.9f, 0.5f, 1.8f, 0.5f);                        // Krempe: innen fast flach …
            b.Facet(F.Straw, a, 6.0f, -0.7f, 4.4f, 0.05f, 2.44f, 0.5f);                     // … außen fallend
        }
    }

    /// <summary>Imkerhut: der Strohhut, von dessen Krempe ringsum der Schleier herabhängt.</summary>
    private static void BeeHat(ArmorFormBuilder b)
    {
        b.Vault(F.Straw, 0.3f, 4.2f, 3.2f);
        for (int i = 0; i < 8; i++)
        {
            float a = ArmorFormBuilder.Eighth(i);
            b.Facet(F.Straw, a, 4.5f, 0.0f, 2.9f, 0.5f, 1.8f, 0.5f);                        // Krempe wie beim Strohhut
            b.Facet(F.Straw, a, 6.0f, -0.7f, 4.4f, 0.05f, 2.44f, 0.5f);
            b.Facet(F.Veil, a, 4.4f, -6.6f, 5.3f, -0.6f, 2.18f, 0.3f);                      // Schleier
        }
    }

    /// <summary>Imkerjacke: helles Leinen, vorn eine Leiste mit Schnallen, an den Ärmeln gleich die Handschuhe aus Leder mit langer Stulpe.</summary>
    private static void BeeJacket(ArmorFormBuilder b)
    {
        int s = F.Canvas;
        Torso(b, s, 3.7f, -5.0f, F.Canvas);
        b.TurnPair(3.4f, 5.6f, 1.2f, 4.7f, -2.2f, 2.2f, s, 0, 0, 24, py: 4.6f, top: -1);     // Ärmel
        b.TurnPair(5.4f, 6.5f, 0.9f, 4.3f, -2.4f, 2.4f, F.Glove, 0, 0, 24, py: 4.6f);        // Stulpe
        b.TurnPair(6.4f, 7.9f, 1.3f, 3.9f, -1.8f, 1.8f, F.Glove, 0, 0, 24, py: 4.6f);        // Hand
        b.TurnPair(6.3f, 7.3f, 2.2f, 3.4f, 1.6f, 2.7f, F.Glove, 0, 0, 24, py: 4.6f);         // Daumen
        b.Box(-0.45f, 0.45f, -4.8f, 4.8f, 2.5f, 3.05f, F.Twine);                             // Leiste
        foreach (float y in new[] { -3.2f, 0.2f, 3.2f }) b.Box(-0.8f, 0.8f, y, y + 0.7f, 2.65f, 3.3f, F.Strap);
        b.Pair(1.3f, 3.0f, -3.6f, -1.2f, 2.3f, 2.75f, s);                                    // Taschen
        b.Box(-3.6f, 3.6f, -5.4f, -4.7f, -2.7f, 2.7f, F.Twine);                              // Zugband am Saum
    }

    /// <summary>
    /// Leinenkapuze (Gugel) aus schrägen Bahnen, damit sie nach Stoff aussieht und nicht nach Mauerwerk: ein runder Bogen um das Gesicht, der sich nach hinten verjüngt, mit
    /// einer dunkleren Kante aus demselben Tuch; der Ausschnitt fast so breit wie die Haube, innen das Tuch im Schatten (kein schwarzes Loch). Unten schwingt der Kragen
    /// ringsum über die Schultern aus, hinten wächst der Zipfel aus der Haube und biegt sich den Rücken hinab.
    /// </summary>
    private static void LinenHood(ArmorFormBuilder b)
    {
        int s = F.Hood, edge = F.HoodEdge, inner = F.HoodInner;

        // ein Bogen von z0 bis z1: am Kinn schmaler, an den Wangen am breitesten, oben rund; grow macht ihn weiter
        void Cheeks(float z0, float z1, float grow, float wall, int tile)
        {
            float outer = 3.9f + grow;
            b.TurnPair(outer - wall, outer, -0.2f, 2.9f, z0, z1, tile, 0, 0, -13, py: 2.9f);
            b.Pair(outer - wall, outer, 2.6f, 5.4f + grow, z0, z1, tile);
        }
        void Crown(float z0, float z1, float grow, float wall, int tile)
        {
            float outer = 2.85f + grow, top = 7.9f + grow;
            b.TurnPair(outer - wall, outer, top - 3.1f, top + 0.3f, z0, z1, tile, 0, 0, 40);
            b.Box(-2.0f, 2.0f, top - wall, top, z0, z1, tile);
        }
        Cheeks(-2.0f, 3.0f, 0, 0.5f, s);
        Crown(-2.0f, 3.0f, 0, 0.5f, s);
        Cheeks(2.8f, 3.8f, 0.25f, 1.3f, edge);
        Crown(2.8f, 3.8f, 0.25f, 1.3f, edge);
        Crown(-3.3f, -1.8f, -0.35f, 0.9f, s);
        b.Box(-3.6f, 3.6f, 0.5f, 5.0f, -3.9f, -1.8f, s);                                   // Hinterkopf, nach oben schmaler
        b.Box(-2.1f, 2.1f, 4.7f, 7.0f, -3.6f, -1.8f, s);
        b.TurnPair(2.75f, 3.1f, 0.2f, 5.3f, -1.5f, 2.9f, inner, 0, 0, -8);                  // das Futter: an den Wangen, oben unter dem Bogen, hinten, am Hals
        Crown(-1.5f, 2.9f, -0.5f, 0.35f, inner);
        b.Box(-3.3f, 3.3f, 0.6f, 5.5f, -1.7f, -1.2f, inner);
        b.Box(-2.25f, 2.25f, 5.3f, 6.95f, -1.4f, -0.9f, inner);
        b.Box(-2.9f, 2.9f, 0.2f, 1.0f, -1.5f, 2.9f, inner);

        // der Kragen: Bahnen ringsum, oben am Hals fest, unten nach außen; jede mit Saum
        void Flap(float x, float z, float half, float length, float rx, float ry, float rz)
        {
            foreach (bool hem in new[] { false, true })
            {
                float y0 = hem ? 0.7f - length - 0.1f : 0.7f - length, y1 = hem ? 0.7f - length + 0.6f : 0.9f, w = hem ? half + 0.1f : half, d = hem ? 0.55f : 0.4f;
                bool side = rz != 0;
                float x0 = side ? x - d : x - w, x1 = side ? x + d : x + w, z0 = side ? z - w : z - d, z1 = side ? z + w : z + d;
                if (x == 0) b.Turn(x0, x1, y0, y1, z0, z1, hem ? edge : s, rx, ry, rz, px: x, py: 0.7f, pz: z);
                else b.TurnPair(x0, x1, y0, y1, z0, z1, hem ? edge : s, rx, ry, rz, py: 0.7f, pz: z);
            }
        }
        Flap(0, 3.2f, 2.4f, 4.4f, -30, 0, 0);
        Flap(2.5f, 2.5f, 1.9f, 3.9f, -33, 45, 0);
        Flap(3.3f, -0.2f, 2.5f, 3.8f, 0, 0, 34);
        Flap(2.5f, -2.8f, 1.9f, 3.9f, -33, 135, 0);
        Flap(0, -3.4f, 2.4f, 4.2f, 30, 0, 0);

        // der Zipfel: jedes Stück beginnt im Ende des vorigen
        void Tail(float half, float y, float z, float length, float thick, float tilt, int tile) =>
            b.Turn(-half, half, y - length, y + 0.4f, z - thick / 2, z + thick / 2, tile, tilt, 0, 0, px: 0, py: y, pz: z);
        Tail(1.8f, 6.9f, -2.9f, 2.6f, 1.9f, 48, s);
        Tail(1.35f, 5.3f, -4.7f, 2.6f, 1.5f, 20, s);
        Tail(0.9f, 2.9f, -5.6f, 2.6f, 1.1f, 11, edge);
    }

    /// <summary>
    /// Grasumhang: schmal an den Schultern, ein Halsring aus Bast mit Knoten vorn, drei überlappende Lagen Halme, die nach unten nur wenig weiter werden, vorn offen
    /// (man sieht die dunklere Innenseite), unten ungleich lange Fransen. Höher als breit.
    /// </summary>
    private static void GrassCape(ArmorFormBuilder b)
    {
        int g = F.Grass, inner = F.GrassInner;
        b.Box(-3.2f, 3.2f, 3.0f, 4.2f, -2.1f, 2.1f, g);                                     // das Schulterjoch
        b.Ring(-1.9f, 1.9f, 4.2f, 4.9f, -1.5f, 1.5f, 0.6f, F.Bast);                         // Halsring aus Bast
        b.Box(-1.3f, 1.3f, 4.2f, 4.6f, -0.9f, 0.9f, F.Dark);                                // das Halsloch
        b.Box(-2.7f, 2.7f, -4.8f, 3.4f, -1.9f, -0.8f, inner);                               // die dunkle Innenseite, durch den offenen Spalt vorn zu sehen
        // drei Lagen: Rücken, Seiten und zwei Vorderhälften; jede ist etwas breiter, tiefer und länger, der Spalt vorn öffnet sich nach unten
        (float Half, float Z, float Top, float Low, float Gap)[] layers =
            [(3.5f, 2.4f, 3.2f, 0.2f, 1.0f), (4.1f, 2.7f, 0.6f, -2.2f, 1.4f), (4.7f, 3.0f, -1.6f, -4.8f, 1.8f)];
        foreach (var (half, z, top, low, gap) in layers)
        {
            b.Box(-half, half, low, top, -z, -z + 0.9f, g);
            b.Pair(half - 0.9f, half, low, top, -z + 0.9f, z - 0.9f, g);
            b.Pair(gap, half - 0.9f, low, top, z - 0.9f, z, g);
        }
        b.Box(-0.6f, 0.6f, 2.6f, 3.6f, 2.2f, 3.0f, F.Bast);                                 // der Knoten vorn am Hals
        b.Pair(0.2f, 0.7f, -0.2f, 2.6f, 1.9f, 2.4f, F.Bast);                                // zwei Bänder hängen herab
        (float C, float W, float Len)[] front = [(2.5f, 1.0f, 1.8f), (3.5f, 1.0f, 1.1f), (4.3f, 0.8f, 1.6f)];   // Fransen am Saum, ungleich lang
        foreach (var (c, w, len) in front)
            foreach (int side in new[] { -1, 1 })
                b.Box(side * c - w / 2, side * c + w / 2, -4.8f - len, -4.4f, 2.1f, 3.0f, g);
        (float C, float W, float Len)[] back = [(0, 1.2f, 1.4f), (1.6f, 1.2f, 2.0f), (3.1f, 1.2f, 1.0f)];
        foreach (var (c, w, len) in back)
        {
            b.Box(c - w / 2, c + w / 2, -4.8f - len, -4.4f, -3.0f, -2.1f, g);
            if (c > 0) b.Box(-c - w / 2, -c + w / 2, -4.8f - len, -4.4f, -3.0f, -2.1f, g);
        }
    }

    /// <summary>Fellweste: ärmellos, hinten ein Rückenteil, vorn zwei Teile mit hellem Pelzbesatz und Schnürung, Pelzkragen und Saum.</summary>
    private static void FurVest(ArmorFormBuilder b)
    {
        int s = F.PadFur, t = F.FurTrim;
        b.Box(-3.8f, 3.8f, -4.6f, 3.8f, -2.7f, -1.4f, s);
        b.Pair(0.9f, 3.8f, -4.6f, 3.8f, 1.4f, 2.7f, s);
        b.Pair(3.0f, 3.8f, -4.6f, 1.8f, -1.4f, 1.4f, s);                                  // die Seiten, darüber die Armlöcher
        b.Pair(1.2f, 3.0f, 3.8f, 4.8f, -2.7f, 2.7f, s);                                   // Schultern
        b.Pair(0.9f, 1.9f, -4.6f, 3.4f, 2.6f, 3.0f, t);                                   // Pelzbesatz vorn
        b.Pair(1.2f, 3.0f, 3.2f, 5.2f, 1.4f, 3.0f, t);                                    // Kragen
        b.Box(-3.0f, 3.0f, 3.6f, 5.2f, -3.0f, -1.2f, t);
        b.Box(-3.9f, 3.9f, -5.2f, -4.4f, -2.8f, 2.8f, t);                                 // Saum
        for (int i = 0; i < 3; i++) b.Box(-1.2f, 1.2f, -2.6f + i * 2.2f, -2.2f + i * 2.2f, 1.7f, 2.0f, F.Strap); // Schnürung quer über die Lücke
    }

    /// <summary>Grasrock: ein Bastgürtel, rundum hängen schmale Bündel aus Halmen, unterschiedlich lang.</summary>
    private static void GrassSkirt(ArmorFormBuilder b)
    {
        const float hx = 4.6f, hz = 3.8f, top = 3.4f;
        b.Ring(-hx, hx, top, top + 1.1f, -hz, hz, 0.9f, F.Bast);
        b.Box(-hx + 0.9f, hx - 0.9f, top, top + 0.4f, -hz + 0.9f, hz - 0.9f, F.Dark);
        b.Box(-0.5f, 0.5f, top - 0.1f, top + 1.2f, hz, hz + 0.35f, F.Twine);              // Knoten vorn
        for (int i = 0; i < 6; i++)
        {
            float w = 2 * hx / 6, x = -hx + i * w, len = new[] { 7.6f, 7.0f, 7.3f, 7.3f, 7.0f, 7.6f }[i];
            Strip(b, x + 0.05f, x + w - 0.05f, top, len, hz - 0.7f, hz, 0, ArmorForm.Padding, F.Grass, F.Grass, 0);
            Strip(b, x + 0.05f, x + w - 0.05f, top, len + 0.4f, -hz, -hz + 0.7f, 0, ArmorForm.Padding, F.Grass, F.Grass, 0);
        }
        for (int i = 0; i < 3; i++)
        {
            float z = -hz + 0.7f + i * 2.1f;
            Strip(b, hx - 0.7f, hx, top, 6.6f + i % 2 * 0.5f, z, z + 1.9f, 1, ArmorForm.Padding, F.Grass, F.Grass, 0);
            Strip(b, -hx, -hx + 0.7f, top, 6.6f + i % 2 * 0.5f, z, z + 1.9f, -1, ArmorForm.Padding, F.Grass, F.Grass, 0);
        }
    }

    /// <summary>Eine Hose als Paar Beine mit Bund und Kordel; aus Leinen mit Zwirnsaum oder aus Fell mit hellem Pelzbesatz am Bund und an den Säumen.</summary>
    private static void Trousers(ArmorFormBuilder b, int cloth, int cuff, int cord, bool fur)
    {
        b.Ring(-4.0f, 4.0f, 3.2f, 4.6f, -2.5f, 2.5f, 0.9f, fur ? F.FurTrim : cloth);       // Bund
        b.Box(-3.1f, 3.1f, 3.2f, 3.6f, -1.6f, 1.6f, F.Dark);
        b.Pair(0.1f, 4.6f, 0.4f, 3.2f, -2.4f, 2.4f, cloth);                                // Hüfte und Oberschenkel
        b.Pair(0.8f, 4.3f, -3.0f, 0.4f, -2.2f, 2.2f, cloth);                               // Knie, schmaler und auseinander
        b.Pair(0.9f, 4.1f, -5.2f, -3.0f, -2.0f, 2.0f, cloth);                              // Unterschenkel
        b.Pair(0.8f, 4.3f, -5.2f, -4.2f, -2.35f, 2.35f, cuff);                             // Saum
        b.Pair(4.2f, 4.7f, -1.0f, 2.4f, -0.6f, 0.6f, fur ? F.Strap : F.Twine);              // Seitennaht
        b.Box(-0.35f, 0.35f, 3.8f, 4.7f, 2.5f, 2.9f, cord);                                // Kordel mit Knoten
        b.Pair(0.35f, 0.9f, 2.2f, 3.8f, 2.6f, 3.0f, cord);
    }

    /// <summary>Sandalen aus Bast: eine flache Sohle, ein Riemenbogen über dem Spann, eine Ferse und ein Zwirn um den Knöchel; als Paar.</summary>
    private static void Sandals(ArmorFormBuilder b)
    {
        foreach (int side in new[] { -1, 1 })
        {
            float cx = side * 2.8f;
            b.Box(cx - 1.8f, cx + 1.8f, -0.8f, 0.4f, -3.8f, 4.4f, F.Bast);
            b.Box(cx - 1.5f, cx + 1.5f, -0.8f, -0.4f, -3.6f, -1.0f, F.Sole);                // Fersenpolster unter der Sohle
            b.Box(cx - 1.8f, cx - 1.1f, 0.4f, 1.9f, 1.0f, 2.2f, F.Bast);                    // Riemenbogen über dem Spann
            b.Box(cx + 1.1f, cx + 1.8f, 0.4f, 1.9f, 1.0f, 2.2f, F.Bast);
            b.Box(cx - 1.8f, cx + 1.8f, 1.5f, 2.2f, 1.0f, 2.2f, F.Bast);
            b.Box(cx - 0.3f, cx + 0.3f, 0.4f, 1.2f, 3.2f, 3.8f, F.Bast);                    // Zehensteg
            b.Box(cx - 1.8f, cx + 1.8f, 0.4f, 1.6f, -3.8f, -3.0f, F.Bast);                  // Fersenband
            b.Box(cx - 1.9f, cx + 1.9f, 1.2f, 1.8f, -3.9f, -2.9f, F.Twine);                 // Zwirn um den Knöchel
        }
    }

    private static void LinenShoes(ArmorFormBuilder b)
    {
        foreach (int side in new[] { -1, 1 })
        {
            float cx = side * 2.8f;
            b.Box(cx - 1.9f, cx + 1.9f, -1.8f, -1.0f, -3.4f, 4.6f, F.Sole);
            b.Box(cx - 1.8f, cx + 1.8f, -1.0f, 1.4f, -3.2f, 3.8f, F.Linen);
            b.Box(cx - 1.4f, cx + 1.4f, -1.0f, 0.6f, 3.8f, 4.8f, F.Linen);                  // Kappe
            b.Box(cx - 1.8f, cx + 1.8f, 1.4f, 2.4f, -3.2f, -0.6f, F.Linen, top: F.Dark);    // Schaft hinten, innen dunkel
            b.Box(cx - 1.4f, cx + 1.4f, 1.3f, 1.7f, -0.6f, 0.8f, F.Dark);                  // Öffnung
            b.Box(cx - 0.9f, cx + 0.9f, 1.4f, 1.8f, 0.8f, 3.0f, F.Twine);                   // Schnürung
            b.Box(cx - 1.9f, cx + 1.9f, 0.9f, 1.2f, -3.3f, 3.9f, F.Twine);                  // Zwirnsaum
        }
    }

    /// <summary>Ein Stiefel (Spitze nach +Z): Sohle, Fuß, Kappe, Schaft mit Rand und Schnürung; <paramref name="fur"/>: oben ein dicker Pelzrand.</summary>
    private static void Boot(ArmorFormBuilder b, float cx, int body, int rim, int shaft, int sole, bool fur, int toe = -1)
    {
        b.Box(cx - 1.9f, cx + 1.9f, -3.6f, -2.8f, -2.4f, 4.6f, sole);
        b.Box(cx - 1.8f, cx + 1.8f, -2.8f, -0.8f, -2.2f, 4.0f, body);
        b.Box(cx - 1.5f, cx + 1.5f, -2.8f, -1.4f, 4.0f, 5.0f, toe >= 0 ? toe : body);
        b.Box(cx - 1.8f, cx + 1.8f, -0.8f, 3.2f, -2.2f, 1.8f, shaft);
        b.Ring(cx - 2.0f, cx + 2.0f, 3.2f, 4.2f, -2.4f, 2.0f, 0.65f, rim);
        b.Box(cx - 1.2f, cx + 1.2f, 3.2f, 3.6f, -1.6f, 1.3f, F.Dark);
        b.Box(cx - 0.9f, cx + 0.9f, -0.6f, 0.0f, 1.8f, 2.2f, F.Strap);                      // Schnürung vorn
        b.Box(cx - 0.9f, cx + 0.9f, 0.8f, 1.4f, 1.8f, 2.2f, F.Strap);
        b.Box(cx - 0.9f, cx + 0.9f, 2.2f, 2.8f, 1.8f, 2.2f, F.Strap);
        if (!fur) b.Box(cx - 1.9f, cx + 1.9f, -4.1f, -3.6f, -2.4f, -0.8f, F.Sole);          // Absatz unter der Sohle
    }

    private static void FurHat(ArmorFormBuilder b)
    {
        b.Vault(F.PadFur, 0.8f, 4.0f, 4.0f);
        for (int i = 0; i < 8; i++) b.Facet(F.FurTrim, ArmorFormBuilder.Eighth(i), 4.4f, -1.2f, 4.9f, 1.2f, 2.0f, 1.2f); // der hochgeschlagene Rand, oben etwas weiter
        b.Box(-3.0f, 3.0f, -1.0f, -0.6f, -3.0f, 3.0f, F.Dark);
        foreach (float a in new[] { 180f, 135, -135 }) b.Facet(F.PadFur, a, 4.6f, -3.6f, 4.0f, -0.6f, 1.9f, 0.8f); // Nackenlappen
        foreach (float a in new[] { 90f, -90 })
        {
            b.Facet(F.PadFur, a, 4.5f, -4.4f, 4.1f, -0.6f, 1.9f, 0.9f);                    // Ohrenklappen, unten etwas abstehend
            b.Facet(F.FurTrim, a, 4.75f, -5.2f, 4.65f, -4.2f, 2.0f, 1.2f);
        }
        b.Pair(3.9f, 4.4f, -6.4f, -4.8f, 0.4f, 0.9f, F.Strap);                              // Bänder
    }

    private static void FurCoat(ArmorFormBuilder b)
    {
        int s = F.PadFur, t = F.FurTrim;
        Torso(b, s, 3.8f, -5.8f, t);
        b.Box(-4.4f, 4.4f, -5.8f, -2.8f, -2.8f, 2.8f, s);                                  // der Mantel wird nach unten weit
        b.Box(-4.7f, 4.7f, -6.6f, -5.6f, -3.0f, 3.0f, t);                                  // Pelzsaum
        b.TurnPair(3.7f, 5.8f, -2.4f, 3.8f, -2.2f, 2.2f, s, 0, 0, 14, py: 3.8f);            // lange Ärmel, nach unten geneigt
        b.TurnPair(3.55f, 5.95f, -3.4f, -2.4f, -2.4f, 2.4f, t, 0, 0, 14, py: 3.8f);          // Pelzstulpen
        b.Box(-0.5f, 0.5f, -0.6f, 3.0f, 2.8f, 3.2f, F.Dark);                              // vorn der Spalt, vom Gürtel unterbrochen
        b.Box(-0.5f, 0.5f, -5.6f, -2.0f, 2.8f, 3.2f, F.Dark);
        BeltOn(b, -1.8f, -0.8f, 4.1f, 2.8f);
        b.Pair(1.2f, 2.6f, 3.4f, 5.2f, 1.6f, 3.0f, t);                                     // breiter Kragen
    }

    private static void LinenShirt(ArmorFormBuilder b)
    {
        int s = F.Linen;
        Torso(b, s, 3.6f, -4.8f, F.Twine);
        b.TurnPair(3.3f, 5.8f, 1.2f, 4.6f, -2.1f, 2.1f, s, 0, 0, 24, py: 4.6f, top: -1); // Ärmel schräg nach unten
        b.TurnPair(5.4f, 6.2f, 1.0f, 4.0f, -2.2f, 2.2f, F.Twine, 0, 0, 24, py: 4.6f);    // Bündchen
        b.Box(-0.3f, 0.3f, 2.0f, 4.8f, 2.5f, 3.0f, F.Twine);                                // Halsschlitz mit Bändern
        b.Box(-0.9f, 0.9f, 3.6f, 4.1f, 2.5f, 3.2f, F.Twine);
        b.Box(-0.9f, 0.9f, 2.6f, 3.1f, 2.5f, 3.2f, F.Twine);
        b.Box(-4.0f, 4.0f, -5.4f, -4.8f, -2.7f, 2.7f, s);                                   // Saum
        b.Box(-3.9f, 3.9f, -5.2f, -4.6f, -2.9f, 2.9f, F.Twine);
    }
}
