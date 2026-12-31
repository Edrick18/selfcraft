using Selfcraft.Core.Items;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;
using T = Selfcraft.Core.Content.EpochTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Körper der drei späten Rüstungen (Vorderseite +Z, gebaut mit <see cref="ArmorFormBuilder"/> wie der übrige Baukasten): Splitterschutz mit lackierten Blechen auf Drillich,
/// Schweißerschutz aus rauem Spaltleder mit gelber Naht, Schutzweste aus Gewebe mit Plattentaschen, Schlaufenband und Kunststoffschalen. Die Figur trägt dieselben Formen
/// (<c>PlayerModel.ArmorEpochs.cs</c>).
/// </summary>
public static partial class Models
{
    /// <summary>Die Kachel des Pakets, wie sie der <see cref="ArmorFormBuilder"/> erwartet (er zählt ab der ersten Kachel der Rüstungskörper).</summary>
    private static int La(int k) => T.Tile(k) - F.Tile(0);

    private static List<ModelBox> LateArmorForm(ArmorPartInfo p)
    {
        if (ArmorParts.IsSecond(p.Stuff)) return SecondArmorForm(p); // Content/Late
        var b = new ArmorFormBuilder();
        int set = p.Stuff - ArmorStuff.ManganeseSteel; // 0 Industrie, 1 Strom, 2 Moderne
        switch (p.Spot)
        {
            case ArmorSpot.Helm: LateHelm(b, set); break;
            case ArmorSpot.Chest: LateChest(b, set); break;
            case ArmorSpot.Shoulders: LateShoulders(b, set); break;
            case ArmorSpot.Knees: LateKnees(b, set); break;
            case ArmorSpot.Visor: LateVisor(b, set); break;
            default: LateLimbs(b, p.Spot, set); break;
        }
        return Finish(b);
    }

    private static void LateHelm(ArmorFormBuilder b, int set)
    {
        switch (set)
        {
            case 0: // Stahlhelm: steile Glocke, vorn ein kurzer Schirm, seitlich und hinten tief heruntergezogen, seitlich die Lüftungsbolzen
            {
                int paint = La(T.FieldPaint), edge = La(T.Manganese);
                b.Vault(paint, 0.4f, 4.1f, 4.1f);
                for (int i = 0; i < 8; i++) b.Facet(paint, ArmorFormBuilder.Eighth(i), 4.35f, -1.3f, 4.1f, 0.7f, 1.8f, 0.8f);
                foreach (float a in (float[])[0, 45, -45])
                {
                    b.Facet(paint, a, 5.7f, -1.9f, 4.3f, -1.1f, 2.25f, 0.4f);
                    b.Facet(edge, a, 5.85f, -2.1f, 5.6f, -1.85f, 2.35f, 0.35f);
                }
                foreach (float a in (float[])[90, -90, 135, -135, 180])
                {
                    b.Facet(paint, a, 5.3f, -3.3f, 4.3f, -1.1f, 2.15f, 0.4f);
                    b.Facet(edge, a, 5.5f, -3.55f, 5.25f, -3.2f, 2.25f, 0.35f);
                }
                b.Pair(3.9f, 4.95f, 0.7f, 1.5f, -0.4f, 0.4f, La(T.Rivet));
                Rivets(b, La(T.Rivet), 4.35f, -0.7f, -0.3f, 0.4f);
                b.Box(-2.9f, 2.9f, -1.2f, -0.9f, -2.9f, 2.9f, F.Dark);
                b.Pair(3.1f, 3.5f, -5.4f, -1.2f, 0.4f, 1.2f, La(T.Webbing));
                b.Box(-3.3f, 3.3f, -5.9f, -5.3f, 0.3f, 1.3f, La(T.Webbing));
                b.Box(1.2f, 2.2f, -6.05f, -5.15f, 0.15f, 1.45f, La(T.Rivet));
                break;
            }
            case 1: // Schweißerhaube: Spaltleder über Kopf, Hals und Schultern, Nähte über Kreuz
            {
                int hide = La(T.Split), seam = La(T.SplitEdge);
                Coif(b, hide, seam, 4.1f, 3.6f);
                foreach (float a in (float[])[180, 135, -135, 90, -90, 47, -47])
                {
                    b.Facet(hide, a, 5.7f, -5.4f, 3.8f, -3.1f, 2.35f, 0.6f);
                    b.Facet(seam, a, 5.95f, -5.8f, 5.65f, -5.2f, 2.4f, 0.55f);
                }
                b.Box(-0.4f, 0.4f, 1.8f, 5.45f, -3.9f, 3.9f, hide);
                b.Box(-0.25f, 0.25f, 5.4f, 5.7f, -1.9f, 1.9f, seam);
                b.Box(-1.9f, 1.9f, 5.35f, 5.6f, -0.25f, 0.25f, seam);
                b.Pair(3.9f, 4.6f, -0.2f, 1, -0.6f, 0.6f, La(T.Rivet)); // Drehnieten für den Schild
                break;
            }
            default: // Gefechtshelm: Schale ohne Schirm, an den Ohren hochgeschnitten, Schienen, Halter vorn, Klettfelder, Gehörschutz, Kinnriemen
            {
                int shell = La(T.Polymer), dark = La(T.CorduraDark);
                b.Vault(shell, 0.9f, 3.5f, 4.15f);
                foreach (float a in (float[])[0, 45, -45]) b.Facet(shell, a, 4.3f, -0.3f, 4.15f, 1.2f, 1.8f, 0.7f);
                foreach (float a in (float[])[90, -90]) b.Facet(shell, a, 4.3f, 0.1f, 4.15f, 1.2f, 1.8f, 0.7f);
                foreach (float a in (float[])[180, 135, -135]) b.Facet(shell, a, 4.45f, -2.1f, 4.15f, 1.2f, 1.85f, 0.7f);
                foreach (float a in (float[])[0, 45, -45]) b.Facet(La(T.Mask), a, 4.42f, -0.55f, 4.4f, -0.15f, 1.85f, 0.5f); // Gummikante
                b.Pair(4.1f, 4.75f, 0.7f, 1.5f, -2.5f, 2, dark);
                b.Pair(4.2f, 4.9f, 0.95f, 1.25f, -2.2f, 1.7f, La(T.Mask));
                b.Box(-1.1f, 1.1f, 1.3f, 3.2f, 3.5f, 4.6f, La(T.Mask));
                b.Box(-0.6f, 0.6f, 1.7f, 2.8f, 4.5f, 4.95f, La(T.Rivet));
                b.Box(-1.5f, 1.5f, 4.3f, 4.65f, -1.6f, 1.4f, La(T.Velcro));
                b.Turn(-1.5f, 1.5f, 2.2f, 3.6f, -4, -3.4f, La(T.Velcro), 30, 0, 0);
                foreach (int s in (int[])[-1, 1])
                {
                    float x = s * 4.35f;
                    b.Box(x - 0.6f, x + 0.6f, -2.5f, 0.3f, -1.2f, 1.2f, dark);
                    b.Box(x + s * 0.25f - 0.5f, x + s * 0.25f + 0.5f, -2.1f, -0.1f, -1.55f, 1.55f, shell);
                    b.Box(x + s * 0.75f - 0.15f, x + s * 0.75f + 0.15f, -1.6f, -0.6f, -0.6f, 0.6f, La(T.Accent));
                }
                b.Pair(3.2f, 3.6f, -4.8f, -2.2f, 0.7f, 1.3f, La(T.Webbing));
                b.Box(-3.4f, 3.4f, -5, -4.4f, 0.9f, 1.8f, La(T.Webbing));
                b.Box(-1.4f, 1.4f, -5.3f, -4.2f, 1.5f, 2.5f, dark);
                break;
            }
        }
    }

    private static void LateChest(ArmorFormBuilder b, int set)
    {
        int cloth = La(set == 0 ? T.FieldCloth : set == 1 ? T.Split : T.CorduraDark), web = La(T.Webbing), rivet = La(T.Rivet);
        if (set != 1) // Weste: Vorder- und Rückenteil, Seiten, Träger
        {
            b.Box(-4.2f, 4.2f, -4.6f, 2.4f, -2.1f, 2.1f, cloth, top: F.Dark);
            b.Pair(1.6f, 3.6f, 2.2f, 4.9f, 0.9f, 2.1f, cloth);
            b.Pair(1.6f, 3.6f, 2.2f, 4.9f, -2.1f, -0.9f, cloth);
            b.Pair(1.5f, 3.7f, 4.4f, 5.4f, -2, 2, cloth);
        }
        switch (set)
        {
            case 0:
            {
                int paint = La(T.FieldPaint), edge = La(T.Manganese);
                foreach (int f in (int[])[1, -1]) // vorn und hinten je vier Schienen, von oben nach unten geschuppt
                    for (int i = 0; i < 4; i++)
                    {
                        float y = 0.8f - i * 1.85f, z = 2 + (3 - i) * 0.14f, w = 4.15f - i * 0.12f;
                        void Slab(float half, float y0, float y1, float z0, float z1, int tile) =>
                            b.Mid(half, y0, y1, f > 0 ? z0 : -z1, f > 0 ? z1 : -z0, tile);
                        Slab(w, y, y + 2.15f, z, z + 0.65f, paint);
                        Slab(w + 0.05f, y - 0.08f, y + 0.28f, z + 0.1f, z + 0.8f, edge);
                        b.Pair(w - 0.95f, w - 0.45f, y + 1, y + 1.5f, f > 0 ? z + 0.6f : -(z + 0.95f), f > 0 ? z + 0.95f : -(z + 0.6f), rivet);
                    }
                foreach (float x in (float[])[-2, 2]) // Schurzbleche unten
                {
                    b.Turn(x - 1.85f, x + 1.85f, -7.6f, -4.6f, 2, 2.6f, paint, -6, 0, 0, py: -4.6f, pz: 2);
                    b.Turn(x - 1.9f, x + 1.9f, -7.75f, -7.3f, 2.05f, 2.75f, edge, -6, 0, 0, py: -4.6f, pz: 2);
                }
                b.Pair(1.9f, 3.3f, 2.7f, 5.65f, 2, 2.35f, web);
                b.Pair(1.9f, 3.3f, 5.3f, 5.65f, -2.3f, 2.3f, web);
                b.Pair(1.7f, 3.5f, 3.3f, 4.2f, 2.2f, 2.65f, rivet);
                b.Ring(-4.6f, 4.6f, -3.2f, -2.3f, -2.9f, 2.9f, 0.3f, web);
                break;
            }
            case 1: // Schürze mit Latz, Nackenriemen, Tasche mit Kreide, hinten gekreuzte Bänder
            {
                int edge = La(T.SplitEdge);
                b.Box(-4, 4, -6.6f, 1, 1.5f, 2.2f, cloth);
                b.Pair(3.6f, 4.3f, -5.6f, 0.6f, -0.6f, 1.9f, cloth);
                b.Box(-2.7f, 2.7f, 0.8f, 4.6f, 1.5f, 2.2f, cloth);
                foreach (int s in (int[])[-1, 1]) b.Turn(s * 3.3f - 0.9f, s * 3.3f + 0.9f, 0.4f, 1.6f, 1.55f, 2.15f, cloth, 0, 0, s * -45);
                b.Box(-4.1f, 4.1f, -6.85f, -6.3f, 1.4f, 2.35f, edge);
                b.Pair(3.75f, 4.1f, -6.6f, 0.9f, 1.8f, 2.35f, edge);
                b.Box(-2.8f, 2.8f, 4.3f, 4.8f, 1.4f, 2.35f, edge);
                b.Box(-0.2f, 0.2f, -6.3f, 0.2f, 2.1f, 2.3f, edge); // Mittelnaht
                b.Box(-2.4f, 2.4f, -3.6f, -0.9f, 2.1f, 2.6f, cloth);
                b.Box(-2.5f, 2.5f, -1.15f, -0.75f, 2.05f, 2.75f, edge);
                b.Box(1.1f, 1.6f, -1.2f, 0.6f, 2.25f, 2.65f, La(T.Ceramic)); // Specksteinkreide
                b.Pair(1.9f, 2.6f, 4.3f, 6.6f, 0.2f, 2, La(T.Webbing));
                b.Box(-2.5f, 2.5f, 6.1f, 6.7f, -1.6f, 0.6f, La(T.Webbing));
                b.Pair(1.95f, 2.55f, 3.4f, 4.1f, 2.1f, 2.6f, rivet);
                foreach (int s in (int[])[-1, 1]) b.Turn(-0.4f, 0.4f, -4.6f, 5.2f, -1.9f - (s > 0 ? 0.25f : 0), -1.6f, web, 0, 0, s * 38);
                b.Ring(-4.4f, 4.4f, -1, -0.2f, -1.9f, 1.4f, 0.3f, web);
                break;
            }
            default: // Plattenträger
            {
                int bag = La(T.Cordura), dark = La(T.CorduraDark);
                foreach (int f in (int[])[1, -1])
                {
                    void At(float x0, float x1, float y0, float y1, float z0, float z1, int tile) => b.Box(x0, x1, y0, y1, f > 0 ? z0 : -z1, f > 0 ? z1 : -z0, tile);
                    At(-3.4f, 3.4f, -3.6f, 1.4f, 2, 3.1f, bag);
                    At(-2.4f, 2.4f, 1.3f, 3.1f, 2, 3.05f, bag);
                    foreach (int s in (int[])[-1, 1])
                        b.Turn(s * 2.75f - 0.85f, s * 2.75f + 0.85f, 0.75f, 2.35f, f > 0 ? 2.05f : -3.02f, f > 0 ? 3.02f : -2.05f, bag, 0, 0, s * -45);
                    foreach (float y in (float[])[-3.1f, -1.9f, -0.7f, 0.5f]) // Schlaufenband
                    {
                        At(-3.45f, 3.45f, y, y + 0.65f, 3.05f, 3.25f, web);
                        foreach (float x in (float[])[-2.3f, -1.15f, 0, 1.15f, 2.3f]) At(x - 0.1f, x + 0.1f, y - 0.05f, y + 0.7f, 3.2f, 3.32f, dark);
                    }
                    At(-1.9f, 1.9f, 1.5f, 2.7f, 3, 3.25f, La(T.Velcro));
                }
                for (int i = 0; i < 3; i++) // drei Magazintaschen
                {
                    float x = -2.3f + i * 2.3f;
                    b.Box(x - 1, x + 1, -4.6f, -1.6f, 3.2f, 4.5f, bag);
                    b.Box(x - 1.05f, x + 1.05f, -2.3f, -1.4f, 3.15f, 4.65f, dark);
                    b.Box(x - 0.25f, x + 0.25f, -3.2f, -1.9f, 4.5f, 4.75f, web);
                }
                b.Pair(3.9f, 4.6f, -3.9f, -0.6f, -2, 2, bag); // seitlicher Gurt
                b.Pair(4.5f, 4.75f, -2.9f, -1.6f, -1.6f, 1.6f, web);
                b.Pair(1.4f, 3.8f, 4.9f, 5.7f, -1.8f, 1.8f, bag);
                b.Box(-1.3f, 1.3f, 3.7f, 4.2f, -3.4f, -2.9f, web); // Bergegriff
                b.Pair(1, 1.4f, 2.6f, 4.1f, -3.3f, -2.8f, web);
                b.Box(2.3f, 4, 0.9f, 3.6f, 2.2f, 3.7f, dark); // Funkgerät mit Antenne
                b.Box(2.6f, 3.7f, 3.5f, 4.1f, 2.4f, 3.5f, La(T.Mask));
                b.Box(3.3f, 3.55f, 4, 6.6f, 2.9f, 3.15f, La(T.Rubber));
                break;
            }
        }
    }

    private static void LateShoulders(ArmorFormBuilder b, int set)
    {
        foreach (int s in (int[])[-1, 1])
        {
            float cx = s * 3.2f;
            switch (set)
            {
                case 0: // drei geschuppte Schienen am Gurt
                    for (int i = 0; i < 3; i++)
                    {
                        float y = 0.6f - i * 1.5f, w = 2.15f - i * 0.15f, x = cx + s * i * 0.35f;
                        b.Turn(x - w, x + w, y, y + 1.9f, -w - 0.1f, w + 0.1f, La(T.FieldPaint), 0, 0, s * -8);
                        b.Turn(x - w - 0.06f, x + w + 0.06f, y - 0.05f, y + 0.3f, -w - 0.16f, w + 0.16f, La(T.Manganese), 0, 0, s * -8);
                    }
                    b.Turn(cx - 1.5f, cx + 1.5f, 2.3f, 3, -1.5f, 1.5f, La(T.FieldPaint), 0, 0, s * -8);
                    b.Box(cx + s * 1.75f - 0.35f, cx + s * 1.75f + 0.35f, 1.2f, 1.8f, 2.1f, 2.5f, La(T.Rivet));
                    b.Box(cx - 0.6f, cx + 0.6f, 2.6f, 3.2f, -2, 2, La(T.Webbing));
                    break;
                case 1: // halber Umhang aus Spaltleder
                    b.Turn(cx - 2.2f, cx + 2.2f, -2.4f, 1.7f, -2.3f, 2.3f, La(T.Split), 0, 0, s * -10);
                    b.Turn(cx - 1.8f, cx + 1.8f, 1.5f, 2.6f, -1.9f, 1.9f, La(T.Split), 0, 0, s * -10);
                    b.Turn(cx - 2.3f, cx + 2.3f, -2.7f, -2.2f, -2.4f, 2.4f, La(T.SplitEdge), 0, 0, s * -10);
                    b.Turn(cx - 0.15f, cx + 0.15f, -2.3f, 2.75f, -2.4f, 2.4f, La(T.SplitEdge), 0, 0, s * -10);
                    break;
                default: // gewölbte Schale auf Gewebe, mit Schnellverschluss
                    b.Box(cx - 1.9f, cx + 1.9f, -2.6f, 1.2f, -1.9f, 1.9f, La(T.Cordura));
                    b.Turn(cx - 2.05f, cx + 2.05f, -0.9f, 1.8f, -2.05f, 2.05f, La(T.Polymer), 0, 0, s * -6);
                    b.Turn(cx - 1.6f, cx + 1.6f, 1.6f, 2.4f, -1.6f, 1.6f, La(T.Polymer), 0, 0, s * -6);
                    b.Ring(cx - 2.05f, cx + 2.05f, -2.3f, -1.6f, -2.05f, 2.05f, 0.4f, La(T.Webbing));
                    b.Box(cx - 0.6f, cx + 0.6f, -2.45f, -1.45f, 1.95f, 2.35f, La(T.Mask));
                    b.Box(cx + s * 1.75f - 0.4f, cx + s * 1.75f + 0.4f, 0, 0.9f, -0.8f, 0.8f, La(T.Velcro));
                    break;
            }
        }
        if (set == 1) // Kragen verbindet beide Hälften
        {
            b.Ring(-2.4f, 2.4f, 1.8f, 3.4f, -1.9f, 1.9f, 0.6f, La(T.Split));
            b.Ring(-2.55f, 2.55f, 3.1f, 3.6f, -2.05f, 2.05f, 0.6f, La(T.SplitEdge));
        }
        else b.Box(-1.4f, 1.4f, 2.2f, 2.8f, -0.7f, 0.7f, La(T.Webbing));
    }

    private static void LateLimbs(ArmorFormBuilder b, ArmorSpot spot, int set)
    {
        var (hw, hd, h, at) = spot switch
        {
            ArmorSpot.UpperArms => (1.75f, 1.75f, 7.4f, 3),
            ArmorSpot.Forearms => (1.75f, 1.75f, 6.6f, 2.2f),
            ArmorSpot.Thighs => (2.25f, 2.25f, 8, 3.1f),
            _ => (1.85f, 2, 9.2f, 2.7f),
        };
        int cloth = La(set == 0 ? T.FieldCloth : set == 1 ? T.Split : T.Cordura), web = La(T.Webbing);
        float y0 = -h / 2, y1 = h / 2;
        bool shin = spot == ArmorSpot.Shins, fore = spot == ArmorSpot.Forearms, thigh = spot == ArmorSpot.Thighs;
        foreach (int s in (int[])[-1, 1])
        {
            int from = b.List.Count;
            float cx = s * at, x0 = cx - hw, x1 = cx + hw;
            b.Box(x0, x1, 0, y1, -hd, hd, cloth, top: F.Dark);
            b.Box(x0 + 0.25f, x1 - 0.25f, y0, 0.05f, -hd + 0.25f, hd - 0.25f, cloth);
            switch (set)
            {
                case 0:
                {
                    int paint = La(T.FieldPaint), edge = La(T.Manganese), n = shin || thigh ? 1 : 3;
                    if (n == 1) // lange Schiene mit Grat, Rand und zwei Gurten
                    {
                        b.Box(x0 - 0.1f, x1 + 0.1f, y0 + 0.4f, y1 - 0.4f, hd - 0.9f, hd + 0.35f, paint);
                        b.Turn(cx - 0.75f, cx + 0.75f, y0 + 0.5f, y1 - 0.5f, hd - 0.6f, hd + 0.9f, paint, 0, 45, 0);
                        foreach (float y in (float[])[y0 + 0.25f, y1 - 0.75f]) b.Box(x0 - 0.18f, x1 + 0.18f, y, y + 0.5f, hd - 1, hd + 0.5f, edge);
                        foreach (float y in (float[])[y0 + 1.8f, y1 - 2.4f])
                        {
                            b.Ring(x0 - 0.25f, x1 + 0.25f, y, y + 0.7f, -hd - 0.25f, hd + 0.2f, 0.3f, web);
                            b.Box(cx + s * (hw - 0.1f) - 0.35f, cx + s * (hw - 0.1f) + 0.35f, y - 0.1f, y + 0.8f, 0, 0.9f, La(T.Rivet));
                        }
                    }
                    else
                        for (int i = 0; i < n; i++) // drei Spangen übereinander
                        {
                            float y = y1 - 2.2f - i * 2.1f;
                            b.Ring(x0 - 0.35f, x1 + 0.35f, y, y + 1.9f, -hd - 0.1f, hd + 0.35f, 0.5f, paint);
                            b.Ring(x0 - 0.42f, x1 + 0.42f, y - 0.05f, y + 0.3f, -hd - 0.17f, hd + 0.42f, 0.5f, edge);
                            b.Box(cx - 0.3f, cx + 0.3f, y + 0.8f, y + 1.35f, hd + 0.3f, hd + 0.65f, La(T.Rivet));
                        }
                    break;
                }
                case 1:
                {
                    int edge = La(T.SplitEdge);
                    b.Ring(x0 - 0.15f, x1 + 0.15f, y1 - 0.5f, y1 + 0.05f, -hd - 0.15f, hd + 0.15f, 0.5f, edge);
                    float flare = fore ? 0.6f : shin ? 0.5f : 0.1f; // Stulpen und Gamaschen unten weit
                    b.Box(x0 - flare + 0.25f, x1 + flare - 0.25f, y0 - 0.1f, y0 + 1.6f, -hd - flare + 0.25f, hd + flare - 0.25f, cloth);
                    b.Ring(x0 - flare + 0.15f, x1 + flare - 0.15f, y0 - 0.25f, y0 + 0.25f, -hd - flare + 0.15f, hd + flare - 0.15f, 0.5f, edge);
                    b.Box(cx + s * hw - 0.2f, cx + s * hw + 0.2f, y0 + 0.2f, y1 - 0.5f, -0.2f, 0.2f, edge); // Außennaht
                    foreach (float y in shin || thigh ? (float[])[-2.6f, -0.2f, 2.2f] : [1.2f]) // Schnallriemen
                    {
                        b.Box(cx - 1.3f, cx + 1.3f, y, y + 0.7f, hd, hd + 0.3f, web);
                        b.Box(cx - 0.5f, cx + 0.5f, y - 0.12f, y + 0.82f, hd + 0.15f, hd + 0.5f, La(T.Rivet));
                    }
                    if (fore) // Flicken aus doppeltem Leder auf dem Handrücken
                        b.Box(cx - 1.2f, cx + 1.2f, y0 + 1.7f, y0 + 4, hd - 0.1f, hd + 0.35f, cloth);
                    if (shin) b.Box(cx - 1.5f, cx + 1.5f, y0 - 0.1f, y0 + 1.1f, hd, hd + 2.1f, cloth); // Zunge über dem Schuh
                    break;
                }
                default:
                {
                    int shell = La(T.Polymer), dark = La(T.CorduraDark);
                    if (fore) // Ellbogenschale oben, Gewebe unten
                    {
                        b.Box(x0 - 0.2f, x1 + 0.2f, 0.4f, y1 - 0.4f, -hd - 0.5f, -hd + 0.6f, shell);
                        b.Box(cx - 1.1f, cx + 1.1f, 0.9f, y1 - 0.9f, -hd - 0.95f, -hd - 0.4f, shell);
                    }
                    else b.Box(x0 - 0.25f, x1 + 0.25f, y0 + 1, y1 - 0.9f, hd - 0.7f, hd + 0.45f, shell);
                    if (!fore)
                    {
                        b.Box(cx - 1.2f, cx + 1.2f, y0 + 1.5f, y1 - 1.4f, hd + 0.4f, hd + 0.8f, shell);
                        for (int i = 0; i < 3; i++) b.Box(cx - 0.85f, cx + 0.85f, -1.4f + i * 1.1f, -1 + i * 1.1f, hd + 0.75f, hd + 0.9f, dark); // Rillen
                    }
                    foreach (float y in (float[])[y0 + 0.3f, y1 - 1.1f])
                    {
                        b.Ring(x0 - 0.2f, x1 + 0.2f, y, y + 0.75f, -hd - 0.2f, hd + 0.2f, 0.3f, web);
                        b.Box(cx + s * hw - 0.3f, cx + s * hw + 0.3f, y - 0.1f, y + 0.85f, -0.7f, 0.7f, La(T.Mask));
                    }
                    if (thigh) // Beintasche
                    {
                        b.Box(cx + s * (hw + 0.45f) - 0.6f, cx + s * (hw + 0.45f) + 0.6f, -2.2f, 1, -1.5f, 1.3f, dark);
                        b.Box(cx + s * (hw + 0.5f) - 0.65f, cx + s * (hw + 0.5f) + 0.65f, 0.3f, 1.2f, -1.6f, 1.4f, cloth);
                    }
                    break;
                }
            }
            if (fore)
                for (int i = from; i < b.List.Count; i++) b.List[i] = b.List[i] with { RotZ = s * -15, Ox = s * at, Oy = y0, Oz = 0 }; // oben auseinander wie bei den älteren Stulpen
        }
        if (!thigh) return;
        float w = at + hw + 0.35f, z = hd + 0.35f; // Gürtel mit Schnalle
        b.Ring(-w, w, y1 - 0.2f, y1 + 1.2f, -z, z, 0.8f, set == 1 ? cloth : web);
        b.Box(-0.95f, 0.95f, y1 - 0.35f, y1 + 1.35f, z, z + 0.4f, La(set == 2 ? T.Mask : T.Rivet));
    }

    private static void LateKnees(ArmorFormBuilder b, int set)
    {
        foreach (int s in (int[])[-1, 1])
        {
            float cx = s * 2.9f;
            int web = La(T.Webbing);
            foreach (float y in (float[])[-2.3f, 1.6f])
            {
                b.Ring(cx - 2.1f, cx + 2.1f, y, y + 0.7f, -2, 1.9f, 0.4f, web);
                b.Box(cx + s * 2 - 0.3f, cx + s * 2 + 0.3f, y - 0.12f, y + 0.82f, -0.7f, 0.3f, La(set == 2 ? T.Mask : T.Rivet));
            }
            b.Box(cx - 2, cx + 2, -2.8f, 2.8f, 0.7f, 1.8f, La(set == 0 ? T.FieldCloth : set == 1 ? T.Split : T.Cordura));
            int cap = La(set == 0 ? T.FieldPaint : set == 1 ? T.Split : T.Polymer);
            b.Box(cx - 1.75f, cx + 1.75f, -1.6f, 1.6f, 1.6f, 2.5f, cap);
            b.Box(cx - 1.2f, cx + 1.2f, -2.1f, 2.1f, 1.65f, 2.45f, cap);
            b.Box(cx - 1.1f, cx + 1.1f, -1, 1, 2.4f, 3, cap);
            switch (set)
            {
                case 0:
                    b.Turn(cx - 0.7f, cx + 0.7f, -0.7f, 0.7f, 2.7f, 3.35f, La(T.Manganese), 0, 0, 45);
                    foreach (float x in (float[])[-1.45f, 1.45f]) b.Box(cx + x - 0.25f, cx + x + 0.25f, -0.25f, 0.25f, 2.4f, 2.8f, La(T.Rivet));
                    break;
                case 1: // dreifach gesteppt
                    foreach (float y in (float[])[-1.25f, -0.15f, 0.95f]) b.Box(cx - 1.8f, cx + 1.8f, y, y + 0.3f, 2.35f, 3.1f, La(T.SplitEdge));
                    break;
                default: // Profilgummi
                    foreach (float y in (float[])[-0.75f, 0, 0.75f]) b.Box(cx - 1, cx + 1, y - 0.2f, y + 0.2f, 2.9f, 3.25f, La(T.Rubber));
                    break;
            }
        }
    }

    private static void LateVisor(ArmorFormBuilder b, int set)
    {
        switch (set)
        {
            case 0: // Splitterbrille: zwei Stahlschalen mit Kreuzschlitz, gepolstert, am Gurtband
                foreach (int s in (int[])[-1, 1])
                {
                    float cx = s * 2.2f;
                    b.Turn(cx - 1.9f, cx + 1.9f, -1.9f, 1.9f, 0, 0.9f, La(T.Rubber), 0, 0, 0);
                    b.Turn(cx - 1.75f, cx + 1.75f, -1.75f, 1.75f, 0.5f, 1.5f, La(T.FieldPaint), 0, 0, 45);
                    b.Box(cx - 1.7f, cx + 1.7f, -1.7f, 1.7f, 0.6f, 1.6f, La(T.FieldPaint));
                    b.Box(cx - 1.15f, cx + 1.15f, -0.22f, 0.22f, 1.55f, 1.8f, F.Dark);
                    b.Box(cx - 0.22f, cx + 0.22f, -1.1f, 1.1f, 1.55f, 1.75f, F.Dark);
                    foreach (var (x, y) in new[] { (-1.3f, 1.3f), (1.3f, 1.3f), (-1.3f, -1.3f), (1.3f, -1.3f) })
                        b.Box(cx + x - 0.2f, cx + x + 0.2f, y - 0.2f, y + 0.2f, 1.5f, 1.85f, La(T.Rivet));
                    b.Turn(s * 4.6f - 0.35f, s * 4.6f + 0.35f, -0.9f, 0.9f, -4, 0.4f, La(T.Webbing), 0, s * 8, 0);
                }
                b.Box(-0.7f, 0.7f, -0.5f, 0.5f, 0.6f, 1.3f, La(T.Manganese)); // Steg
                b.Box(-4.9f, 4.9f, -0.9f, 0.9f, -4.3f, -3.7f, La(T.Webbing));
                break;
            case 1: // Schweißschild: gewölbte Presspappe mit Kinn, Fenster aus Schweißglas im Rahmen, seitlich die Drehknöpfe
                foreach (float a in (float[])[0, 45, -45])
                {
                    b.Facet(La(T.Mask), a, 4.5f, -2.6f, 4.5f, 3.6f, 1.95f, 0.5f);
                    b.Facet(La(T.Mask), a, 3.1f, -5.2f, 4.5f, -2.6f, a == 0 ? 1.7f : 1.55f, 0.5f);
                    b.Facet(La(T.Mask), a, 4.5f, 3.6f, 3.2f, 5, a == 0 ? 1.7f : 1.5f, 0.5f);
                }
                foreach (float a in (float[])[86, -86]) b.Facet(La(T.Mask), a, 4.5f, -1.6f, 4.5f, 3.2f, 1.2f, 0.45f);
                b.Box(-2.1f, 2.1f, -0.1f, 2.7f, 4.3f, 5.1f, La(T.Vent));
                b.Box(-1.6f, 1.6f, 0.35f, 2.25f, 5, 5.25f, La(T.WelderGlass));
                b.Pair(1.75f, 2, 2.1f, 2.5f, 5, 5.3f, La(T.Rivet));
                b.Box(-0.8f, 0.8f, -3.2f, -2.5f, 4.2f, 4.7f, La(T.Accent));
                foreach (int s in (int[])[-1, 1])
                {
                    b.Box(s * 4.75f - 0.35f, s * 4.75f + 0.35f, 0.3f, 1.9f, -0.8f, 0.8f, La(T.Accent));
                    b.Box(s * 4.75f - 0.3f, s * 4.75f + 0.3f, 0.5f, 1.7f, -1, 1, La(T.Mask));
                }
                b.Ring(-4.3f, 4.3f, 0.7f, 1.5f, -4.2f, 0.4f, 0.4f, La(T.Webbing));
                break;
            default: // Klarsichtvisier an der Helmkante
                foreach (float a in (float[])[0, 45, -45])
                {
                    b.Facet(La(T.ClearVisor), a, 4.6f, -3.4f, 5.1f, 0.4f, 2.05f, 0.35f);
                    b.Facet(La(T.ClearVisor), a, 5.1f, 0.4f, 4.6f, 2.6f, 2.05f, 0.35f);
                    b.Facet(La(T.Mask), a, 4.85f, 2.2f, 4.7f, 3.3f, 2.05f, 0.7f);
                    b.Facet(La(T.Mask), a, 4.65f, -3.75f, 4.75f, -3.3f, 2, 0.5f);
                }
                b.Pair(4.2f, 5, 1.6f, 3.4f, -1.4f, 1.8f, La(T.Mask));
                b.Pair(4.9f, 5.3f, 2, 3, -0.6f, 0.4f, La(T.Rivet));
                break;
        }
    }
}
