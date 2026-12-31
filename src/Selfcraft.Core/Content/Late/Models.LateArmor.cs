using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using F = Selfcraft.Core.Meshing.ArmorFormTiles;
using T = Selfcraft.Core.Content.LateTiles;
using E = Selfcraft.Core.Content.EpochTiles;

namespace Selfcraft.Core.Meshing;

/// <summary>Taucheranzug und Titanrüstung als Gegenstand (wie Models.EpochArmor.cs; an der Figur: game/player/PlayerModel.ArmorLate.cs).</summary>
public static partial class Models
{
    /// <summary>Kachel der Gruppe, wie sie der <see cref="ArmorFormBuilder"/> erwartet.</summary>
    private static int Lw(int k) => T.Tile(k) - F.Tile(0);

    private static List<ModelBox> SecondArmorForm(ArmorPartInfo p)
    {
        var b = new ArmorFormBuilder();
        bool titan = p.Stuff == ArmorStuff.Titanium;
        switch (p.Spot)
        {
            case ArmorSpot.Helm: if (titan) TitanHelm(b); else DivingHelm(b); break;
            case ArmorSpot.Chest: if (titan) TitanChest(b); else DivingChest(b); break;
            case ArmorSpot.Shoulders: if (titan) TitanShoulders(b); else DivingCorselet(b); break;
            case ArmorSpot.Knees: SecondKnees(b, titan); break;
            default: SecondLimbs(b, p.Spot, titan); break;
        }
        return Finish(b);
    }

    /// <summary>Taucherhelm: Kugel aus Kupfernickel, vorn, seitlich und oben ein vergittertes Bullauge, hinten der Luftschlauch, unten der Schraubring.</summary>
    private static void DivingHelm(ArmorFormBuilder b)
    {
        int metal = Lw(T.Cupronickel), glass = Lw(T.Porthole), ring = Lw(T.LeadBronze), rubber = La(E.Rubber), rivet = La(E.Rivet);
        b.Vault(metal, 0.2f, 3.9f, 4.4f);
        for (int i = 0; i < 8; i++) b.Facet(metal, ArmorFormBuilder.Eighth(i), 4.1f, -3.4f, 4.4f, 0.5f, 1.85f, 0.8f);
        for (int i = 0; i < 8; i++) b.Facet(ring, ArmorFormBuilder.Eighth(i), 4.7f, -4.6f, 4.6f, -3.3f, 1.95f, 0.8f);
        for (int i = 0; i < 8; i++)
        {
            float a = (i * 45 + 22.5f) * MathF.PI / 180;
            float x = MathF.Sin(a) * 4.55f, z = MathF.Cos(a) * 4.55f;
            b.Box(x - 0.35f, x + 0.35f, -4.3f, -3.5f, z - 0.35f, z + 0.35f, rivet);
        }
        // großes Fenster vorn mit Gitter
        void Window(float yaw, float r, float y)
        {
            float a = yaw * MathF.PI / 180, cx = MathF.Sin(a) * 4.5f, cz = MathF.Cos(a) * 4.5f;
            b.Turn(cx - r, cx + r, y - r * 0.45f, y + r * 0.45f, cz - 0.5f, cz + 0.45f, ring, 0, yaw, 0);
            b.Turn(cx - r * 0.45f, cx + r * 0.45f, y - r, y + r, cz - 0.5f, cz + 0.4f, ring, 0, yaw, 0);
            b.Turn(cx - r * 0.76f, cx + r * 0.76f, y - r * 0.76f, y + r * 0.76f, cz - 0.5f, cz + 0.35f, ring, 0, yaw, 0);
            float g = r * 0.7f;
            b.Turn(cx - g, cx + g, y - g * 0.5f, y + g * 0.5f, cz - 0.4f, cz + 0.62f, glass, 0, yaw, 0);
            b.Turn(cx - g * 0.6f, cx + g * 0.6f, y - g, y + g, cz - 0.4f, cz + 0.56f, glass, 0, yaw, 0);
            foreach (float o in (float[])[-0.32f, 0.32f])
            {
                b.Turn(cx - r, cx + r, y + o * r - 0.13f, y + o * r + 0.13f, cz + 0.45f, cz + 0.85f, metal, 0, yaw, 0);
                b.Turn(cx - 0.13f, cx + 0.13f, y - r, y + r, cz + 0.45f, cz + 0.8f, metal, 0, yaw, 0, px: cx, pz: cz);
            }
        }
        Window(0, 2.1f, 0);
        Window(90, 1.6f, 0.2f);
        Window(-90, 1.6f, 0.2f);
        // Bügel oben, Ventil und Schlauch hinten
        b.Pair(1, 1.4f, 3.8f, 4.9f, -0.3f, 0.3f, metal);
        b.Box(-1.4f, 1.4f, 4.7f, 5.1f, -0.35f, 0.35f, metal);
        b.Turn(1, 2.2f, 1, 2.2f, -5.2f, -3.8f, ring, 0, 0, 45);
        b.Turn(1, 2.1f, 0.2f, 1.6f, -6.4f, -5, rubber, 20, 0, 0);
        b.Box(1.05f, 2.05f, -3.4f, 0.6f, -6.8f, -5.8f, rubber);
        for (int i = 0; i < 3; i++) b.Box(0.95f, 2.15f, -3 + i * 1.2f, -2.6f + i * 1.2f, -6.9f, -5.7f, Lw(T.DivingSeam));
    }

    private static void DivingChest(ArmorFormBuilder b)
    {
        int cloth = Lw(T.Diving), seam = Lw(T.DivingSeam), belt = La(E.Webbing), lead = Lw(T.LeadBronze);
        b.Box(-4.3f, 4.3f, -5.4f, 3.2f, -2.3f, 2.3f, cloth, top: F.Dark);
        b.Pair(2.2f, 4.2f, 3, 4.3f, -2, 2, cloth);
        b.Ring(-2.7f, 2.7f, 2.9f, 4.4f, -2.1f, 2.1f, 0.6f, La(E.Rubber)); // Gummikragen
        b.Box(-0.3f, 0.3f, -5.2f, 2.9f, 2.2f, 2.5f, seam);
        b.Pair(3.7f, 4.1f, -5.2f, 3, 2.2f, 2.45f, seam);
        foreach (float y in (float[])[-4.9f, 2.3f]) b.Ring(-4.45f, 4.45f, y, y + 0.4f, -2.45f, 2.45f, 0.3f, seam);
        // Gewichtsgürtel mit Bleistücken
        b.Ring(-4.7f, 4.7f, -3.4f, -2, -2.7f, 2.7f, 0.4f, belt);
        foreach (float x in (float[])[-3.2f, -1.6f, 1.6f, 3.2f])
        {
            b.Box(x - 0.65f, x + 0.65f, -3.8f, -1.6f, 2.6f, 3.6f, lead);
            b.Box(x - 0.65f, x + 0.65f, -3.8f, -1.6f, -3.6f, -2.6f, lead);
        }
        b.Box(-0.8f, 0.8f, -3.5f, -1.9f, 2.6f, 3.1f, Lw(T.Cupronickel));
        // Leinen über Kreuz halten das Brustgewicht
        foreach (int s in (int[])[-1, 1]) b.Turn(-0.35f, 0.35f, -2.8f, 3.6f, 2.3f + (s > 0 ? 0.2f : 0), 2.6f + (s > 0 ? 0.2f : 0), belt, 0, 0, s * 32);
        b.Box(-1.2f, 1.2f, -0.6f, 1.6f, 2.7f, 3.6f, lead);
    }

    /// <summary>Die Brustplatte, auf die der Helm geschraubt wird: Kragenring, vorn und hinten ein Schild, über den Schultern gewölbt.</summary>
    private static void DivingCorselet(ArmorFormBuilder b)
    {
        int metal = Lw(T.Cupronickel), ring = Lw(T.LeadBronze), rivet = La(E.Rivet);
        for (int i = 0; i < 8; i++) b.Facet(ring, ArmorFormBuilder.Eighth(i), 3.1f, 1.6f, 3, 3, 1.3f, 0.8f);
        b.TurnPair(2.2f, 5.2f, 0.4f, 1.3f, -2.4f, 2.4f, metal, 0, 0, -18);
        b.TurnPair(4.4f, 6, -1.2f, -0.2f, -2.1f, 2.1f, metal, 0, 0, -52);
        foreach (int f in (int[])[1, -1])
        {
            b.Turn(-3.4f, 3.4f, -2.8f, 1.6f, f > 0 ? 2.1f : -2.9f, f > 0 ? 2.9f : -2.1f, metal, f * -10, 0, 0);
            b.Turn(-2.4f, 2.4f, -4, -2.6f, f > 0 ? 2.6f : -3.3f, f > 0 ? 3.3f : -2.6f, metal, f * -4, 0, 0);
            foreach (float x in (float[])[-2.6f, -0.9f, 0.9f, 2.6f]) b.Box(x - 0.3f, x + 0.3f, -2.2f, -1.6f, f > 0 ? 2.9f : -3.5f, f > 0 ? 3.5f : -2.9f, rivet);
        }
        b.Box(-2.5f, 2.5f, -4.15f, -3.8f, 2.55f, 3.45f, ring);
    }

    private static void TitanHelm(ArmorFormBuilder b)
    {
        int titan = Lw(T.Titan), blue = Lw(T.TitanBlue), dark = La(E.Mask);
        b.Vault(titan, 0.9f, 3.3f, 4);
        foreach (float a in (float[])[180, 135, -135, 90, -90]) b.Facet(titan, a, 4.1f, -2.8f, 4, 1.1f, 1.72f, 0.7f);
        foreach (float a in (float[])[0, 45, -45])
        {
            b.Facet(titan, a, 4.25f, 0, 4, 1.4f, 1.8f, 0.7f);
            b.Facet(blue, a, 4.5f, -0.25f, 4.4f, 0.25f, 1.9f, 0.4f);
        }
        // Kamm aus drei abgestuften Platten
        for (int i = 0; i < 3; i++) b.Box(-0.7f + i * 0.12f, 0.7f - i * 0.12f, 3.6f + i * 0.35f, 4.5f + i * 0.35f, -3 + i * 0.8f, 2.6f - i * 0.6f, i == 1 ? blue : titan);
        // Wangenbügel, unten zum Kinn gezogen
        foreach (int s in (int[])[-1, 1])
        {
            b.Turn(s * 3.7f - 0.35f, s * 3.7f + 0.35f, -3.9f, 0.4f, 0.8f, 3, titan, 0, 0, s * -4);
            b.Turn(s * 2.8f - 0.9f, s * 2.8f + 0.9f, -4.6f, -3.3f, 2.4f, 3.1f, titan, 0, s * 32, 0);
            b.Box(s * 4.15f - 0.35f, s * 4.15f + 0.35f, -1.2f, 0.4f, -1, 0.6f, dark);
            b.Box(s * 4.4f - 0.2f, s * 4.4f + 0.2f, -0.8f, 0, -0.6f, 0.2f, blue);
        }
        for (int i = 0; i < 3; i++) b.Box(-2.2f, 2.2f, -3.4f - i * 0.75f, -2.8f - i * 0.75f, -4.2f - i * 0.1f, -3.5f - i * 0.1f, i % 2 == 0 ? titan : dark); // Nackenlamellen
    }

    private static void TitanChest(ArmorFormBuilder b)
    {
        int titan = Lw(T.Titan), blue = Lw(T.TitanBlue), under = La(E.CorduraDark), web = La(E.Webbing);
        b.Box(-4, 4, -5, 2.6f, -1.9f, 1.9f, under, top: F.Dark);
        b.Pair(1.7f, 3.6f, 2.4f, 4.9f, -1.9f, 1.9f, under);
        foreach (int f in (int[])[1, -1])
        {
            void At(float x0, float x1, float y0, float y1, float z0, float z1, int tile, float rz = 0) =>
                b.Turn(x0, x1, y0, y1, f > 0 ? z0 : -z1, f > 0 ? z1 : -z0, tile, 0, 0, rz);
            foreach (int s in (int[])[-1, 1]) // zwei Brustplatten, zur Mitte hin angeschrägt
            {
                At(MathF.Min(s * 0.25f, s * 3.9f), MathF.Max(s * 0.25f, s * 3.9f), -0.6f, 2.6f, 1.8f, 2.7f, titan);
                At(MathF.Min(s * 0.6f, s * 3.2f), MathF.Max(s * 0.6f, s * 3.2f), 0.2f, 2, 2.6f, 3, titan);
                At(MathF.Min(s * 1.9f, s * 3.4f), MathF.Max(s * 1.9f, s * 3.4f), 2.5f, 4.6f, 1.8f, 2.5f, titan);
                At(MathF.Min(s * 3.25f, s * 3.75f), MathF.Max(s * 3.25f, s * 3.75f), -0.4f, 2.4f, 2.6f, 2.95f, blue);
            }
            for (int i = 0; i < 4; i++) At(-3.8f + i * 0.2f, 3.8f - i * 0.2f, -1.9f - i * 1.15f, -0.75f - i * 1.15f, 1.85f + (3 - i) * 0.1f, 2.45f + (3 - i) * 0.1f, i == 0 ? blue : titan); // Bauchlamellen
        }
        b.Pair(3.9f, 4.45f, -3.8f, 1, -1.4f, 1.4f, titan);
        b.Pair(1.6f, 3.7f, 4.5f, 5.2f, -2.1f, 2.1f, titan);
        b.Ring(-4.25f, 4.25f, -5.6f, -4.8f, -2.5f, 2.5f, 0.4f, web);
        b.Box(-0.8f, 0.8f, -5.8f, -4.6f, 2.4f, 2.9f, blue);
    }

    private static void TitanShoulders(ArmorFormBuilder b)
    {
        int titan = Lw(T.Titan), blue = Lw(T.TitanBlue);
        foreach (int s in (int[])[-1, 1])
        {
            float cx = s * 3.3f;
            b.Turn(cx - 1.9f, cx + 1.9f, 1.2f, 2.3f, -2, 2, titan, 0, 0, s * -14);
            b.Turn(cx - 1.4f, cx + 1.4f, 2.1f, 2.8f, -1.5f, 1.5f, titan, 0, 0, s * -14);
            for (int i = 0; i < 3; i++) // Lamellen übereinander, nach unten kürzer
            {
                float x = cx + s * (0.7f + i * 0.35f), y = 0.2f - i * 1.15f, w = 1.75f - i * 0.12f;
                b.Turn(x - w, x + w, y, y + 1.35f, -2 + i * 0.12f, 2 - i * 0.12f, i == 1 ? blue : titan, 0, 0, s * -20);
            }
            b.Turn(cx - 0.35f, cx + 0.35f, 2.6f, 3.2f, -1, 1, blue, 0, 0, s * -14);
            b.Box(cx + s * 0.9f - 0.3f, cx + s * 0.9f + 0.3f, 0.9f, 1.5f, 1.9f, 2.35f, La(E.Rivet));
        }
    }

    private static void SecondKnees(ArmorFormBuilder b, bool titanium)
    {
        foreach (int s in (int[])[-1, 1])
        {
            float cx = s * 2.7f;
            if (titanium) // Gelenk mit Kappe und zwei Federn an den Seiten
            {
                int titan = Lw(T.Titan), blue = Lw(T.TitanBlue), spring = Lw(T.NickelSteel);
                b.Box(cx - 1.7f, cx + 1.7f, -2.4f, 2.4f, -1.5f, 1.4f, La(E.CorduraDark));
                b.Box(cx - 1.75f, cx + 1.75f, -1.2f, 1.2f, 1.2f, 2.3f, titan);
                b.Box(cx - 1.2f, cx + 1.2f, -0.75f, 0.75f, 2.2f, 2.8f, titan);
                b.Box(cx - 1.55f, cx + 1.55f, 1.35f, 2.3f, 1.2f, 1.9f, titan);
                b.Box(cx - 1.55f, cx + 1.55f, -2.3f, -1.35f, 1.2f, 1.9f, titan);
                b.Box(cx - 0.3f, cx + 0.3f, -0.6f, 0.6f, 2.7f, 3, blue);
                foreach (int o in (int[])[-1, 1])
                {
                    float x = cx + o * 1.95f;
                    for (int i = 0; i < 5; i++) b.Box(x - 0.35f, x + 0.35f, -2 + i * 0.85f, -1.6f + i * 0.85f, -0.45f, 0.45f, spring);
                    b.Box(x - 0.15f, x + 0.15f, -2.3f, 2.3f, -0.15f, 0.15f, La(E.Chrome));
                }
                continue;
            }
            int cloth = Lw(T.Diving), seam = Lw(T.DivingSeam), rubber = La(E.Rubber);
            b.Box(cx - 1.8f, cx + 1.8f, -2.4f, 2.4f, -1.6f, 1.5f, cloth);
            b.Box(cx - 1.65f, cx + 1.65f, -1.7f, 1.7f, 1.4f, 2.1f, rubber);
            b.Box(cx - 1.25f, cx + 1.25f, -1.25f, 1.25f, 2, 2.6f, rubber);
            foreach (float y in (float[])[-2.55f, 2.15f]) b.Ring(cx - 1.95f, cx + 1.95f, y, y + 0.4f, -1.75f, 1.7f, 0.3f, seam);
            for (int i = 0; i < 3; i++) b.Box(cx - 1, cx + 1, -0.85f + i * 0.65f, -0.5f + i * 0.65f, 2.5f, 2.8f, seam);
        }
    }

    private static void SecondLimbs(ArmorFormBuilder b, ArmorSpot spot, bool titanium)
    {
        var (hw, hd, h, at) = spot switch
        {
            ArmorSpot.UpperArms => (1.75f, 1.75f, 7.4f, 3),
            ArmorSpot.Forearms => (1.75f, 1.75f, 6.6f, 2.2f),
            ArmorSpot.Thighs => (2.25f, 2.25f, 8, 3.1f),
            _ => (1.85f, 2, 9.2f, 2.7f),
        };
        float y0 = -h / 2, y1 = h / 2;
        bool shin = spot == ArmorSpot.Shins, fore = spot == ArmorSpot.Forearms;
        int titan = Lw(T.Titan), blue = Lw(T.TitanBlue), cloth = titanium ? La(E.CorduraDark) : Lw(T.Diving), seam = Lw(T.DivingSeam), rubber = La(E.Rubber);
        foreach (int s in (int[])[-1, 1])
        {
            float cx = s * at, x0 = cx - hw, x1 = cx + hw, outer = cx + s * hw;
            b.Box(x0, x1, 0, y1, -hd, hd, cloth, top: F.Dark);
            b.Box(x0 + 0.2f, x1 - 0.2f, y0, 0.05f, -hd + 0.2f, hd - 0.2f, cloth);
            if (titanium)
            {
                // Schale vorn in zwei Stufen, Außenspange mit blauem Streifen, Riemen
                b.Box(x0 - 0.1f, x1 + 0.1f, y0 + 1.1f, y1 - 0.7f, hd - 0.7f, hd + 0.3f, titan);
                b.Box(cx - hw * 0.6f, cx + hw * 0.6f, y0 + 1.7f, y1 - 1.3f, hd + 0.2f, hd + 0.75f, titan);
                b.Box(cx - 0.2f, cx + 0.2f, y0 + 2.1f, y1 - 1.7f, hd + 0.65f, hd + 0.95f, blue);
                b.Box(outer - 0.3f, outer + 0.4f, y0 + 0.9f, y1 - 0.9f, -hd * 0.55f, hd * 0.55f, titan);
                foreach (float y in (float[])[y0 + 1.4f, y1 - 2]) b.Ring(x0 - 0.2f, x1 + 0.2f, y, y + 0.55f, -hd - 0.2f, hd + 0.1f, 0.3f, La(E.Webbing));
                if (shin) // die Blattfeder unter dem Schuh
                {
                    b.Turn(cx - 0.9f, cx + 0.9f, y0 - 0.6f, y0 + 1.2f, hd - 0.2f, hd + 0.4f, blue, -20, 0, 0);
                    b.Turn(cx - 1.1f, cx + 1.1f, y0 - 1.1f, y0 - 0.6f, -hd - 0.4f, hd + 1.6f, titan, 6, 0, 0);
                    b.Box(cx - 0.8f, cx + 0.8f, y0 - 1.7f, y0 - 1.3f, -hd, hd + 1.2f, Lw(T.NickelSteel));
                }
                continue;
            }
            foreach (float y in (float[])[y0 + 0.35f, y1 - 0.75f]) b.Ring(x0 - 0.12f, x1 + 0.12f, y, y + 0.4f, -hd - 0.12f, hd + 0.12f, 0.35f, seam);
            b.Box(outer - 0.18f, outer + 0.18f, y0 + 0.4f, y1 - 0.5f, -0.2f, 0.2f, seam);
            for (int i = 0; i < 3; i++) // Falten im steifen Tuch
                b.Ring(x0 - 0.08f, x1 + 0.08f, y0 + 1.7f + i * (h - 3.6f) / 3, y0 + 2.2f + i * (h - 3.6f) / 3, -hd - 0.08f, hd + 0.08f, 0.35f, cloth);
            if (fore) // dreifingriger Handschuh mit Gummimanschette
            {
                b.Ring(x0 - 0.3f, x1 + 0.3f, y0 + 0.2f, y0 + 1.3f, -hd - 0.3f, hd + 0.3f, 0.5f, rubber);
                b.Box(cx - 1.5f, cx + 1.5f, y0 - 1.8f, y0 + 0.3f, -1.1f, 1.1f, rubber);
                b.Box(cx - 1.4f, cx - 0.1f, y0 - 3.1f, y0 - 1.7f, -0.9f, 0.9f, rubber);
                b.Box(cx + 0.1f, cx + 1.4f, y0 - 3, y0 - 1.7f, -0.9f, 0.9f, rubber);
                b.Turn(cx - s * 1.9f - 0.45f, cx - s * 1.9f + 0.45f, y0 - 1.9f, y0 - 0.2f, -0.6f, 0.6f, rubber, 0, 0, s * -18);
            }
            if (!shin) continue;
            // Stiefel mit Messingkappe und Bleisohle
            b.Box(cx - 1.95f, cx + 1.95f, y0 - 1.3f, y0 + 1.6f, -hd - 0.1f, hd + 2, La(E.Split));
            b.Box(cx - 2.05f, cx + 2.05f, y0 - 1.2f, y0 + 0.5f, hd + 0.9f, hd + 2.3f, Lw(T.Cupronickel));
            b.Box(cx - 2.15f, cx + 2.15f, y0 - 2, y0 - 1.2f, -hd - 0.3f, hd + 2.4f, Lw(T.LeadBronze));
            foreach (float z in (float[])[-0.6f, 1.2f]) b.Box(cx - 2.1f, cx + 2.1f, y0 - 0.1f, y0 + 1.7f, z, z + 0.6f, La(E.Webbing));
        }
    }
}
