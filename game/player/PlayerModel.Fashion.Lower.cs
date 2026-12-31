using System;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Players;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>Moderne Hosen, Schuhe und Handschuhe an der Figur (<see cref="EpochClothes"/>).</summary>
internal static partial class PlayerShapes
{
    private static void FashionLegs(Builder b, Frame f, Outfit o, Garb t)
    {
        float g = GarbLeg(t), band = g + 0.004f;
        bool encased = Encased(o), over = Untucked(o), girded = Girded(o), covered = HemsOf(o).Exists(h => h.Low < 0.5f);
        var main = Paint(o, LegsSlot, t.Main);
        var second = Paint(o, LegsSlot, t.Second);
        var trim = Paint(o, LegsSlot, t.Trim);
        bool denim = t.Look is Fashion.Jeans or Fashion.Dungarees, soft = t.Look is Fashion.Shorts or Fashion.Joggers;
        float zf = f.HipDeep + g, half = f.Hip + g;
        b.On(Bone.Body, Vector3.Zero);
        b.Hull(half, 0.724f, 0.921f, zf, main);
        b.Hull(f.Hip + band, 0.892f, encased || over ? 0.912f : 0.932f, f.HipDeep + band, soft ? Knitted(main.Dark(0.1f)) : main.Dark(denim ? 0.08f : 0.16f));
        if (!encased)
        {
            float z = f.HipDeep + band;
            if (over) { }
            else if (soft) // Tunnelzug mit weißer Kordel
            {
                foreach (int s in (int[])[-1, 1])
                {
                    float low = s > 0 ? 0.836f : 0.822f, x = s * 0.016f;
                    b.Box(x - 0.0035f, x + 0.0035f, low, 0.914f, -(z + 0.005f), -z + 0.006f, trim);
                    b.Box(x - 0.005f, x + 0.005f, low - 0.012f, low + 0.004f, -(z + 0.006f), -z + 0.006f, trim.Dark(0.3f));
                }
                b.Mid(0.02f, 0.905f, 0.915f, -(z + 0.0055f), -z + 0.006f, trim);
            }
            else
            {
                foreach (float x in (float[])[-0.72f, -0.36f, 0.36f, 0.72f]) // Gürtelschlaufen
                {
                    b.Box(f.Hip * x - 0.007f, f.Hip * x + 0.007f, 0.888f, 0.936f, -(z + 0.005f), -z + 0.004f, main.Dark(0.14f));
                    if (MathF.Abs(x) < 0.5f) continue;
                    b.Box(f.Hip * x - 0.007f, f.Hip * x + 0.007f, 0.888f, 0.936f, z - 0.004f, z + 0.005f, main.Dark(0.14f));
                }
                b.Mid(0.007f, 0.888f, 0.936f, z - 0.004f, z + 0.005f, main.Dark(0.14f));
                b.Mid(0.0022f, 0.78f, 0.892f, -(zf + 0.0014f), -zf + 0.008f, main.Dark(0.4f)); // Hosenlatz
                Slip(b, false, denim ? trim : main.Dark(0.25f), 0.01f, (0.792f, 0.004f, 0.007f, zf + 0.0016f), (0.81f, 0.02f, 0.0235f, zf + 0.0016f), (0.892f, 0.024f, 0.0275f, zf + 0.0016f));
                b.Mid(0.0085f, 0.904f, 0.921f, -(z + 0.004f), -z + 0.004f, denim ? new Cloth(new Color(0.72f, 0.45f, 0.26f), 0.1f) : trim);
            }
            foreach (int s in (int[])[-1, 1]) // Eingriffe vorn
            {
                float a = s * f.Hip * 0.46f, e = s * f.Hip * 0.93f;
                Slip(b, false, denim ? trim : main.Dark(0.3f), 0.01f, (0.812f, e - 0.0025f, e + 0.0025f, zf + 0.0015f), (0.84f, Mathf.Lerp(a, e, 0.62f) - 0.003f, Mathf.Lerp(a, e, 0.62f) + 0.003f, zf + 0.0015f), (0.893f, a - 0.0025f, a + 0.0025f, zf + 0.0015f));
                if (denim) b.Side(s, f.Hip * 0.47f, f.Hip * 0.47f + 0.008f, 0.88f, 0.888f, -(zf + 0.0035f), -zf, new Cloth(new Color(0.72f, 0.45f, 0.26f), 0.1f)); // Niete
                if (soft) continue;
                // Gesäßtaschen
                float x0 = s * f.Hip * 0.22f, x1 = s * f.Hip * 0.78f, l = MathF.Min(x0, x1), r = MathF.Max(x0, x1), m = (l + r) / 2;
                Slip(b, true, main.Dark(0.05f), 0.012f, (0.745f, l + 0.03f, r - 0.03f, zf + 0.004f), (0.762f, l + 0.004f, r - 0.004f, zf + 0.004f), (0.86f, l, r, zf + 0.004f));
                b.Box(l, r, 0.852f, 0.86f, zf - 0.004f, zf + 0.0055f, denim ? trim : main.Dark(0.24f));
                if (denim)
                {
                    Slip(b, true, trim, 0.012f, (0.805f, m - 0.004f, m + 0.004f, zf + 0.0055f), (0.812f, m - 0.03f, m - 0.022f, zf + 0.0055f)); // die geschwungene Ziernaht
                    Slip(b, true, trim, 0.012f, (0.805f, m - 0.004f, m + 0.004f, zf + 0.0056f), (0.812f, m + 0.022f, m + 0.03f, zf + 0.0056f));
                }
                else if (t.Look == Fashion.Cargo) b.Box(l - 0.002f, r + 0.002f, 0.836f, 0.868f, zf - 0.004f, zf + 0.0085f, second);
                else b.Box(m - 0.005f, m + 0.005f, 0.84f, 0.85f, zf, zf + 0.0065f, trim);
            }
            if (t.Look == Fashion.Jeans && !over) b.Box(f.Hip * 0.44f, f.Hip * 0.44f + 0.05f, 0.893f, 0.926f, z - 0.004f, z + 0.0035f, new Cloth(new Color(0.6f, 0.4f, 0.24f), 0.5f, FigurePattern.Leather)); // Lederschild
            if (t.Look is Fashion.SuitTrousers or Fashion.Cargo && o.Waist == 0 && !over)
                Buckled(b, f.Hip + band + 0.0022f, f.HipDeep + band + 0.0022f, 0.898f, 0.924f, t.Look == Fashion.Cargo ? trim.Light(0.1f) : trim, new Cloth(new Color(0.72f, 0.73f, 0.75f), 0.1f));
            if (t.Look == Fashion.Dungarees && o.Coat == 0) Bib(b, f, o, main, trim);
        }

        float w0 = f.Thigh, d = f.ThighDeep, sw = w0 - 0.011f, sd = d - 0.012f;
        bool boots = Core.Content.Wardrobe.Info(o.Shoes) is { Cut: GarbCut.Boot } || o.Shoes == ItemIds.FurBoots, bare = !girded && !covered;
        for (int side = -1; side <= 1; side += 2)
        {
            OnThigh(b, f, side);
            float outer = f.HipX + w0 + g, seam = d + g;
            if (t.Look == Fashion.Shorts)
            {
                Limb(b, f, side, w0 + g, 0.468f, 0.778f, d + g, main);
                Limb(b, f, side, w0 + g + 0.0015f, 0.464f, 0.482f, d + g + 0.0015f, main.Dark(0.12f));
                if (bare) b.Side(side, outer - 0.004f, outer + 0.0022f, 0.483f, 0.77f, -0.018f, 0.018f, trim);
                continue;
            }
            Limb(b, f, side, w0 + g, 0.372f, 0.778f, d + g, main);
            if (bare) switch (t.Look)
            {
                case Fashion.Jeans or Fashion.Dungarees:
                    b.Side(side, outer - 0.004f, outer + 0.0014f, 0.376f, 0.77f, 0.004f, 0.007f, trim); // Seitennaht
                    b.Side(side, outer - 0.004f, outer + 0.0014f, 0.376f, 0.77f, -0.005f, -0.002f, trim);
                    b.Side(side, f.HipX - 0.044f, f.HipX + 0.052f, 0.47f, 0.7f, -(seam + 0.0012f), -d, main.Light(0.07f)); // ausgewaschen
                    b.Side(side, f.HipX - 0.028f, f.HipX + 0.036f, 0.51f, 0.66f, -(seam + 0.0021f), -d, main.Light(0.13f));
                    if (t.Look == Fashion.Dungarees) // Hammerschlaufe und Zollstocktasche
                    {
                        if (side > 0) b.Side(side, outer - 0.004f, outer + 0.007f, 0.52f, 0.68f, 0.022f, 0.07f, main.Dark(0.12f));
                        if (side > 0) b.Side(side, outer - 0.004f, outer + 0.0045f, 0.6f, 0.735f, 0.032f, 0.058f, new Cloth(new Color(0.9f, 0.76f, 0.3f), 0.3f));
                        else b.Side(side, outer - 0.002f, outer + 0.013f, 0.6f, 0.74f, 0.036f, 0.052f, main.Dark(0.15f));
                    }
                    break;
                case Fashion.Cargo: // Beintaschen mit Falte und Patte
                    b.Side(side, outer - 0.004f, outer + 0.022f, 0.49f, 0.625f, -0.066f, 0.062f, main.Dark(0.04f));
                    b.Side(side, outer, outer + 0.0235f, 0.494f, 0.61f, -0.008f, 0.004f, main.Dark(0.26f));
                    b.Side(side, outer - 0.004f, outer + 0.027f, 0.6f, 0.65f, -0.07f, 0.066f, second);
                    foreach (float z in (float[])[-0.05f, 0.036f]) b.Side(side, outer, outer + 0.0295f, 0.61f, 0.622f, z, z + 0.012f, trim);
                    b.Side(side, f.HipX - 0.06f, f.HipX + 0.066f, 0.386f, 0.51f, -(seam + 0.004f), -d, second); // Knieverstärkung
                    break;
                case Fashion.Joggers:
                    foreach (float z in (float[])[-0.017f, 0.005f]) b.Side(side, outer - 0.004f, outer + 0.0016f, 0.374f, 0.776f, z, z + 0.012f, trim);
                    break;
                default: // Bügelfalte
                    b.Side(side, f.HipX - 0.0025f, f.HipX + 0.0025f, 0.374f, 0.76f, -(seam + 0.0045f), -d, main.Light(0.1f));
                    b.Side(side, f.HipX - 0.0025f, f.HipX + 0.0025f, 0.374f, 0.72f, d, seam + 0.0045f, main.Light(0.06f));
                    break;
            }
            OnShin(b, f, side);
            float lg = t.Look is Fashion.Joggers ? g - 0.002f : g, so = f.HipX + sw + lg, sz = sd + lg;
            Limb(b, f, side, sw + lg, 0.094f, 0.432f, sd + lg, main.Dark(0.03f));
            if (girded) continue;
            switch (t.Look)
            {
                case Fashion.Jeans or Fashion.Dungarees:
                    b.Side(side, so - 0.004f, so + 0.0014f, 0.14f, 0.43f, 0.004f, 0.007f, trim);
                    b.Side(side, so - 0.004f, so + 0.0014f, 0.14f, 0.43f, -0.005f, -0.002f, trim);
                    if (!boots) // umgekrempelt: die helle Innenseite
                    {
                        Limb(b, f, side, sw + lg + 0.0055f, 0.092f, 0.138f, sd + lg + 0.0055f, main.Light(0.3f));
                        Limb(b, f, side, sw + lg + 0.0068f, 0.13f, 0.1335f, sd + lg + 0.0068f, trim);
                    }
                    break;
                case Fashion.Cargo:
                    b.Side(side, f.HipX - 0.058f, f.HipX + 0.062f, 0.35f, 0.42f, -(sz + 0.004f), -sd, second);
                    if (!boots) Limb(b, f, side, sw + lg - 0.002f, 0.088f, 0.106f, sd + lg - 0.002f, second);
                    if (!boots) b.Side(side, so - 0.002f, so + 0.006f, 0.092f, 0.112f, -0.012f, 0.006f, trim); // Kordelstopper
                    break;
                case Fashion.Joggers:
                    foreach (float z in (float[])[-0.017f, 0.005f]) b.Side(side, so - 0.004f, so + 0.0016f, 0.14f, 0.43f, z, z + 0.012f, trim);
                    if (!boots) Limb(b, f, side, sw + 0.004f, 0.082f, 0.13f, sd + 0.004f, Knitted(main.Dark(0.14f)));
                    break;
                default:
                    b.Side(side, f.HipX - 0.0025f, f.HipX + 0.0025f, 0.1f, 0.43f, -(sz + 0.0045f), -sd, main.Light(0.1f));
                    b.Side(side, f.HipX - 0.0025f, f.HipX + 0.0025f, 0.1f, 0.43f, sd, sz + 0.0045f, main.Light(0.06f));
                    if (!boots) Limb(b, f, side, sw + lg + 0.0022f, 0.078f, 0.1f, -(sd + lg + 0.012f), sd + lg + 0.0022f, main.Dark(0.08f)); // fällt auf den Schuh
                    break;
            }
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    /// <summary>Latz und Träger der Latzhose, über Hemd und Pullover.</summary>
    private static void Bib(Builder b, Frame f, Outfit o, Cloth main, Cloth trim)
    {
        float g = TorsoThick(o.Shirt), fur = o.Shirt == ItemIds.FurVest ? 0.01f : 0;
        g += fur;
        var brass = new Cloth(new Color(0.74f, 0.6f, 0.34f), 0.1f);
        float deep = f.ChestDeep + g, wz = f.WaistDeep + g;
        b.Hull(MathF.Max(f.Waist + g + 0.006f, f.Hip + 0.017f), 0.9f, 0.94f, MathF.Max(wz + 0.006f, f.HipDeep + 0.017f), main);
        b.Hull(f.Waist + g + 0.006f, 0.918f, 0.97f, wz + 0.006f, main);
        b.Hull(f.Waist + g + 0.0075f, 0.963f, 0.9665f, wz + 0.0075f, trim);
        Front(b, f, g, -0.118f, 0.118f, 1.117f, 1.28f, 0.0085f, main);
        Front(b, f, g, -0.118f, 0.118f, 0.96f, 1.075f, 0.0085f, main);
        Slip(b, false, main, 0.03f, (1.07f, -0.118f, 0.118f, wz + 0.0085f), (1.122f, -0.118f, 0.118f, deep + 0.0085f)); // unter der Brust läuft der Latz schräg zur Hüfte
        Front(b, f, g, -0.12f, 0.12f, 1.262f, 1.284f, 0.0105f, main.Dark(0.1f));
        Front(b, f, g, -0.118f, 0.118f, 1.266f, 1.2685f, 0.0118f, trim);
        Front(b, f, g, -0.07f, 0.07f, 1.13f, 1.23f, 0.0125f, main.Dark(0.06f)); // Brusttasche, für Stift und Zettel geteilt
        Front(b, f, g, -0.07f, 0.07f, 1.219f, 1.2225f, 0.0138f, trim);
        Front(b, f, g, 0.028f, 0.031f, 1.13f, 1.222f, 0.0138f, trim);
        Front(b, f, g, 0.044f, 0.051f, 1.17f, 1.246f, 0.0115f, new Cloth(new Color(0.8f, 0.24f, 0.18f), 0.2f));
        Back(b, f, g, -0.105f, 0.105f, 0.96f, 1.09f, 0.0075f, main.Color, main.Grain);
        foreach (int s in (int[])[-1, 1])
        {
            float x0 = s > 0 ? 0.078f : -0.108f, x1 = s > 0 ? 0.108f : -0.078f, top = 1.45f + g;
            Front(b, f, g, x0, x1, 1.25f, 1.45f, 0.0135f, main.Dark(0.08f));
            b.Box(x0, x1, 1.43f, top + 0.008f, -(deep + 0.001f), deep - 0.012f, main.Dark(0.08f));
            Front(b, f, g, x0 - 0.003f, x1 + 0.003f, 1.252f, 1.288f, 0.017f, brass); // Schnallen
            Front(b, f, g, x0 + 0.006f, x1 - 0.006f, 1.261f, 1.279f, 0.0185f, main.Dark(0.3f));
            // hinten laufen die Träger über Kreuz
            float a = s * 0.093f, c = -s * 0.05f;
            Slip(b, true, main.Dark(s > 0 ? 0.08f : 0.12f), 0.016f, (1.08f, c - 0.016f, c + 0.016f, MathF.Max(wz, deep) + 0.0085f + s * 0.0012f), (1.44f, a - 0.016f, a + 0.016f, deep + 0.004f + s * 0.0012f));
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- Füße ----------------

    private static void FashionFeet(Builder b, Frame f, Outfit o, Garb s)
    {
        var main = Paint(o, FeetSlot, s.Main);
        var second = Paint(o, FeetSlot, s.Second);
        var trim = Paint(o, FeetSlot, s.Trim);
        float sw = f.Thigh - 0.011f, sd = f.ThighDeep - 0.012f;
        var (half, front, back) = FootOf(f);
        bool shins = o.Armor[ArmorSpot.Shins].Any;
        for (int side = -1; side <= 1; side += 2)
        {
            OnShin(b, f, side);
            float x = side * f.HipX;
            void Toe(Cloth c, params (float Y, float Half, float Z0, float Z1)[] rows) => b.Drop(c, Array.ConvertAll(rows, r => (r.Y, x - r.Half, x + r.Half, -r.Z0, -r.Z1)));
            if (s.Look == Fashion.Sneakers)
            {
                bool hidden = Core.Content.Wardrobe.Info(o.Trousers) is { Cut: not GarbCut.Skirt } leg ? leg.Look != Fashion.Shorts : o.Trousers is not 0 and not ItemIds.GrassSkirt; // lange Beine fallen über den Schaft
                Toe(second.Dark(0.32f), (-0.005f, half + 0.009f, front + 0.032f, -(back + 0.01f)), (0.005f, half + 0.012f, front + 0.04f, -(back + 0.014f))); // Laufsohle
                Toe(second, (0.004f, half + 0.013f, front + 0.041f, -(back + 0.016f)), (0.022f, half + 0.014f, front + 0.044f, -(back + 0.018f)), (0.032f, half + 0.011f, front + 0.041f, -(back + 0.015f)));
                Limb(b, f, side, half + 0.0148f, 0.0145f, 0.0185f, -(front + 0.02f), back + 0.0185f, trim.Dark(0.35f)); // Linie in der Sohle
                Toe(main, (0.028f, half + 0.007f, front + 0.032f, -(back + 0.01f)), (0.052f, half + 0.006f, front + 0.026f, -(back + 0.01f)), (0.076f, half - 0.002f, front - 0.004f, -(back + 0.008f)), (0.09f, half - 0.008f, front - 0.03f, -(back + 0.006f)));
                Toe(second, (0.03f, half + 0.0085f, front + 0.0365f, front - 0.012f), (0.052f, half + 0.005f, front + 0.03f, front - 0.012f), (0.062f, half - 0.008f, front + 0.012f, front - 0.012f)); // Zehenkappe
                Limb(b, f, side, sw + 0.002f, 0.078f, 0.114f, sd + 0.002f, main.Dark(0.08f)); // gepolsterter Schaft
                if (!hidden) Limb(b, f, side, sw + 0.0055f, 0.106f, 0.119f, sd + 0.0055f, main.Dark(0.26f));
                if (!hidden) b.Drop(trim.Dark(0.06f), (0.084f, x - 0.036f, x + 0.036f, -(front - 0.03f), -(front - 0.06f)), (0.14f, x - 0.034f, x + 0.034f, -(sd + 0.018f), -(sd + 0.004f))); // Zunge
                foreach (var (y, z) in new (float, float)[] { (0.074f, front - 0.002f), (0.086f, front - 0.022f), (0.1f, front - 0.036f) }) // Schnürung
                    if (!hidden || y < 0.09f)
                    b.Drop(trim, (y, x - 0.046f, x + 0.046f, -(z + 0.006f), -(z - 0.012f)), (y + 0.008f, x - 0.044f, x + 0.044f, -(z + 0.001f), -(z - 0.014f)));
                if (!hidden) foreach (int k in (int[])[-1, 1]) b.Box(x + k * 0.02f - 0.016f, x + k * 0.02f + 0.016f, 0.111f, 0.12f, -(front - 0.026f), -(front - 0.04f), trim); // Schleife
                foreach (float z in (float[])[0.012f, -0.014f]) // zwei schräge Streifen außen
                    b.Drop(trim, side > 0 ? (0.034f, x + half, x + half + 0.0095f, z - 0.03f, z - 0.018f) : (0.034f, x - half - 0.0095f, x - half, z - 0.03f, z - 0.018f),
                        side > 0 ? (0.076f, x + half - 0.006f, x + half + 0.003f, z + 0.004f, z + 0.016f) : (0.076f, x - half - 0.003f, x - half + 0.006f, z + 0.004f, z + 0.016f));
                b.Box(x - 0.018f, x + 0.018f, 0.05f, hidden ? 0.088f : 0.118f, back + 0.004f, back + 0.0155f, trim); // Fersenlasche
                continue;
            }
            float w = MathF.Max(0.013f, GarbOrLeg(o.Trousers) + 0.006f);
            if (s.Look == Fashion.SafetyBoots)
            {
                const float top = 0.235f;
                var nubuck = main with { Pattern = FigurePattern.Leather };
                for (int i = 0; i < 6; i++) // Stollen
                {
                    float z = back + 0.012f - i * (front + back + 0.05f) / 5.6f;
                    Limb(b, f, side, half + 0.016f, -0.006f, 0.008f, z - 0.024f, z, trim);
                }
                Toe(trim, (0.002f, half + 0.013f, front + 0.042f, -(back + 0.018f)), (0.02f, half + 0.018f, front + 0.05f, -(back + 0.02f)), (0.032f, half + 0.014f, front + 0.047f, -(back + 0.017f)));
                Toe(nubuck, (0.028f, half + 0.011f, front + 0.038f, -(sd + w - 0.004f)), (0.07f, half + 0.01f, front + 0.032f, -(sd + w - 0.004f)), (0.1f, half + 0.002f, front - 0.004f, -(sd + w - 0.004f)), (0.12f, half, front - 0.03f, -(sd + w - 0.006f)));
                Toe(trim.Light(0.05f), (0.03f, half + 0.0125f, front + 0.043f, front - 0.022f), (0.066f, half + 0.0115f, front + 0.037f, front - 0.018f), (0.078f, half + 0.004f, front + 0.022f, front - 0.012f)); // Zehenkappe
                Limb(b, f, side, sw + w, 0.09f, top - 0.02f, sd + w, nubuck);
                Limb(b, f, side, half + 0.013f, 0.03f, 0.1f, back - 0.02f, sd + w + 0.002f, second); // Ferse
                if (!shins) Limb(b, f, side, sw + w + 0.0055f, top - 0.034f, top + 0.004f, sd + w + 0.0055f, second); // gepolsterter Kragen
                if (!shins) Limb(b, f, side, sw + w + 0.0065f, top - 0.017f, top - 0.0135f, sd + w + 0.0065f, second.Dark(0.3f));
                b.Drop(second, (0.1f, x - 0.034f, x + 0.034f, -(sd + w + 0.012f), -sd), (top, x - 0.032f, x + 0.032f, -(sd + w + 0.0085f), -sd)); // Zunge
                foreach (float y in (float[])[0.112f, 0.136f, 0.16f, 0.184f])
                {
                    b.Box(x - 0.04f, x + 0.04f, y, y + 0.008f, -(sd + w + 0.0135f), -sd, new Cloth(new Color(0.9f, 0.62f, 0.2f), 0.4f));
                    foreach (int k in (int[])[-1, 1]) b.Box(x + k * 0.043f - 0.005f, x + k * 0.043f + 0.005f, y - 0.002f, y + 0.01f, -(sd + w + 0.0055f), -sd, new Cloth(Bolt, 0.1f));
                }
                b.Box(x - 0.014f, x + 0.014f, top - 0.02f, top + 0.02f, sd + w - 0.002f, sd + w + 0.009f, trim); // Zuglasche
                b.Side(side, f.HipX + sw + w, f.HipX + sw + w + 0.0035f, 0.135f, 0.16f, 0, 0.03f, new Cloth(SafetyOrange, 0.2f));
                continue;
            }
            // Gummistiefel: glänzend, weit, mit Wulst am Rand, heller Sohle und Riemen
            {
                const float top = 0.352f;
                var shine = main.Light(0.1f);
                Toe(trim.Dark(0.08f), (-0.004f, half + 0.012f, front + 0.036f, -(back + 0.014f)), (0.018f, half + 0.016f, front + 0.044f, -(back + 0.019f)));
                Toe(main, (0.016f, half + 0.012f, front + 0.037f, -(sd + w - 0.004f)), (0.05f, half + 0.012f, front + 0.036f, -(sd + w - 0.004f)), (0.08f, half + 0.004f, front + 0.012f, -(sd + w - 0.004f)), (0.108f, half - 0.002f, front - 0.026f, -(sd + w - 0.006f)));
                b.Drop(main, side > 0 ? (0.09f, f.HipX - sw - w + 0.006f, f.HipX + sw + w - 0.004f, -(sd + w - 0.004f), sd + w - 0.003f) : (0.09f, -(f.HipX + sw + w - 0.004f), -(f.HipX - sw - w + 0.006f), -(sd + w - 0.004f), sd + w - 0.003f),
                    side > 0 ? (top, MathF.Max(0.004f, f.HipX - sw - w - 0.004f), f.HipX + sw + w + 0.006f, -(sd + w + 0.005f), sd + w + 0.007f) : (top, -(f.HipX + sw + w + 0.006f), -MathF.Max(0.004f, f.HipX - sw - w - 0.004f), -(sd + w + 0.005f), sd + w + 0.007f));
                Limb(b, f, side, half + 0.0135f, 0.022f, 0.034f, -(front + 0.0395f), sd + w - 0.001f, main.Dark(0.2f)); // Rand über der Sohle
                Limb(b, f, side, sw + w + 0.0045f, 0.1f, 0.112f, -(sd + w + 0.003f), sd + w + 0.003f, main.Dark(0.14f)); // Wulst am Knöchel
                b.Box(x - 0.012f, x + 0.012f, 0.13f, 0.3f, -(sd + w + 0.0045f), -sd, shine); // Glanz vorn
                if (shins) continue;
                Limb(b, f, side, sw + w + 0.01f, top - 0.014f, top + 0.006f, sd + w + 0.0105f, second);
                b.Side(side, f.HipX + sw + w - 0.004f, f.HipX + sw + w + 0.0125f, 0.284f, 0.322f, -0.03f, 0.034f, main.Dark(0.2f)); // Riemen
                b.Side(side, f.HipX + sw + w, f.HipX + sw + w + 0.0145f, 0.289f, 0.317f, -0.012f, 0.012f, new Cloth(new Color(0.72f, 0.73f, 0.75f), 0.1f));
            }
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- Hände ----------------

    /// <summary>Arbeitshandschuhe: Gewebe auf dem Handrücken, Finger und Handfläche in Gummi getaucht, Strickbund.</summary>
    private static void FashionHands(Builder b, Frame f, Outfit o, Garb h)
    {
        const int slot = Garments.HandsSlot;
        var main = Paint(o, slot, h.Main);
        var second = Paint(o, slot, h.Second);
        var trim = Paint(o, slot, h.Trim);
        for (int side = -1; side <= 1; side += 2)
        {
            OnArm(b, side);
            float w = f.Hand + 0.007f;
            b.Mid(f.Arm - 0.004f, -0.62f, -0.52f, -(f.Arm + 0.006f), f.Arm - 0.016f, Knitted(main));
            Fist(b, f, side, main.Color, 0.007f, main.Grain);
            b.Mid(w + 0.0035f, -0.7525f, -0.689f, -0.1065f, -0.018f, second); // getauchte Finger
            b.Side(-side, w - 0.018f, w + 0.0148f, -0.7035f, -0.63f, -0.1125f, -0.056f, second.Dark(0.06f));
            b.Side(-side, w - 0.006f, w + 0.0025f, -0.735f, -0.625f, -0.088f, 0.03f, second.Dark(0.1f)); // Handfläche
            foreach (float z in (float[])[-0.07f, -0.046f, -0.022f, 0.002f]) b.Side(side, w - 0.003f, w + 0.0065f, -0.668f, -0.628f, z, z + 0.014f, trim); // Knöchelschutz
            if (ArmoredSleeves(o) || o.Coat != 0) continue;
            ArmHull(b, f, 0.014f, -0.552f, -0.478f, Knitted(trim));
            ArmHull(b, f, 0.0155f, -0.486f, -0.478f, second);
        }
        b.On(Bone.Body, Vector3.Zero);
    }
}
