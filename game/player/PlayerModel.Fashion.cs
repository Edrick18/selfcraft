using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.Players;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Moderne Kleidung an der Figur (<see cref="EpochClothes"/>), Rumpf und Jacken; Beine, Füße, Hände, Kopf und Schulter stehen in PlayerModel.Fashion.Lower.cs und
/// PlayerModel.Fashion.Head.cs. Dicke, Säume und Schichten rechnet die Garderobe (<c>GarbTorso</c>, <c>HemsOf</c>), hier steht nur, wie ein Stück geschnitten ist: Nähte,
/// Taschen, Reißverschlüsse, Bündchen. Unter Rüstung bleibt davon die glatte Hülle.
/// </summary>
internal static partial class PlayerShapes
{
    /// <summary>Fällt etwas über den Hosenbund: eine geschlossene Jacke oder ein Hemd, das nicht in der Hose steckt? Dann bleibt der Bund glatt.</summary>
    private static bool Untucked(Outfit o) => o.Coat != 0 && Core.Content.Wardrobe.Info(o.Coat)?.Has(Trimming.Open) != true
        || Core.Content.Wardrobe.Info(o.Shirt)?.Look is Fashion.Tee or Fashion.Pullover or Fashion.Hoodie or Fashion.Checked && !Bibbed(o);

    /// <summary>In der Latzhose steckt jedes Hemd.</summary>
    private static bool Bibbed(Outfit o) => Core.Content.Wardrobe.Info(o.Trousers)?.Look == Fashion.Dungarees;

    private static Cloth Knitted(Cloth c) => c with { Pattern = FigurePattern.Knit };

    /// <summary>Wie weit moderne Stücke auftragen, 0: wie der Schnitt in der Garderobe.</summary>
    private static float FashionTorso(Garb g, bool sleeve) => g.Look switch
    {
        Fashion.Tee => sleeve ? 0.004f : 0.009f,
        Fashion.Pullover or Fashion.Hoodie => sleeve ? 0.008f : 0.014f,
        Fashion.Puffer => sleeve ? 0.02f : 0.032f,
        Fashion.Blazer => sleeve ? 0.012f : 0.02f,
        _ => 0,
    };

    private static float FashionLeg(Garb g) => g.Look switch { Fashion.Joggers => 0.012f, Fashion.Cargo => 0.013f, Fashion.Dungarees => 0.013f, Fashion.Jeans => 0.008f, Fashion.Shorts => 0.014f, _ => 0 };

    /// <summary>Ein schräger Streifen vorn oder hinten: je Höhe links, rechts und wie weit er vor der Körpermitte liegt.</summary>
    private static void Slip(Builder b, bool back, Cloth c, float thick, params (float Y, float X0, float X1, float Z)[] rows) =>
        b.Drop(c, Array.ConvertAll(rows, r => back ? (r.Y, r.X0, r.X1, r.Z - thick, r.Z) : (r.Y, r.X0, r.X1, -r.Z, -(r.Z - thick))));

    /// <summary>Ein umgelegter Kragen: Steg um den Hals, vorn zwei Spitzen.</summary>
    private static void PointedCollar(Builder b, Frame f, float deep, Cloth c, float drop = 1.386f)
    {
        b.Hull(f.Neck + 0.02f, 1.444f, 1.478f, f.Neck + 0.018f, c.Dark(0.08f));
        b.Mid(f.Neck + 0.032f, 1.442f, 1.474f, 0, f.Neck + 0.03f, c);
        foreach (int s in (int[])[-1, 1])
        {
            float a = s * 0.012f, e = s * (f.Neck + 0.034f), t0 = s * 0.03f, t1 = s * 0.058f;
            Slip(b, false, c, 0.016f, (drop, MathF.Min(t0, t1), MathF.Max(t0, t1), deep + 0.0105f), (drop + 0.03f, MathF.Min(s * 0.018f, s * 0.074f), MathF.Max(s * 0.018f, s * 0.074f), deep + 0.0095f),
                (1.452f, MathF.Min(a, e), MathF.Max(a, e), deep + 0.001f), (1.472f, MathF.Min(a, e), MathF.Max(a, e), f.Neck + 0.03f));
        }
    }

    /// <summary>Die Kapuze liegt im Nacken, vorn läuft ihr Rand als Kragen zusammen.</summary>
    private static void FoldedHood(Builder b, Frame f, Outfit o, float g, Cloth main, Cloth lining)
    {
        float deep = f.ChestDeep + g;
        if (o.Shoulder == 0 && !Hooded(o))
        {
            float back = f.ChestDeep + MathF.Max(g, TorsoOver(o)) - 0.004f;
            b.Drop(main.Dark(0.06f), (1.2f, -0.04f, 0.04f, back, back + 0.026f), (1.245f, -0.09f, 0.09f, back, back + 0.045f), (1.34f, -0.128f, 0.128f, back, back + 0.056f), (1.45f, -0.14f, 0.14f, back, back + 0.054f));
            b.Drop(main, (1.425f, -0.146f, 0.146f, back - 0.012f, back + 0.062f), (1.47f, -0.15f, 0.15f, back - 0.03f, back + 0.06f), (1.492f, -0.13f, 0.13f, back - 0.03f, back + 0.04f));
            b.Drop(lining, (1.47f, -0.112f, 0.112f, back - 0.02f, back + 0.028f), (1.496f, -0.112f, 0.112f, back - 0.02f, back + 0.022f));
            b.Mid(0.0035f, 1.215f, 1.45f, back + 0.05f, back + 0.0585f, main.Dark(0.22f)); // Mittelnaht
        }
        b.Mid(f.Neck + 0.05f, 1.43f, 1.482f, 0.01f, f.Neck + 0.045f, main);
        foreach (int s in (int[])[-1, 1])
        {
            float Lo(float x0, float x1) => MathF.Min(s * x0, s * x1);
            float Hi(float x0, float x1) => MathF.Max(s * x0, s * x1);
            b.Drop(main, (1.36f, Lo(-0.004f, 0.034f), Hi(-0.004f, 0.034f), -(deep + 0.014f), -deep + 0.01f), (1.42f, Lo(0.012f, f.Neck + 0.03f), Hi(0.012f, f.Neck + 0.03f), -(deep + 0.013f), 0),
                (1.482f, Lo(0.05f, f.Neck + 0.05f), Hi(0.05f, f.Neck + 0.05f), -(f.Neck + 0.03f), 0.03f));
        }
    }

    private static void Zip(Builder b, Frame f, float g, float y0, float y1, float lift, Cloth tape, Cloth metal)
    {
        Front(b, f, g, -0.009f, 0.009f, y0, y1, lift, tape);
        Front(b, f, g, -0.0032f, 0.0032f, y0, y1, lift + 0.0018f, metal);
        float z = f.ChestDeep + g + lift + 0.0045f, y = MathF.Min(y1, 1.375f);
        b.Mid(0.0055f, y - 0.03f, y - 0.004f, -z, -z + 0.008f, metal.Light(0.2f)); // Schieber
    }

    /// <summary>Ärmel mit Bündchen. <paramref name="cuff"/>: wie weit es vorsteht.</summary>
    private static void CuffedSleeve(Builder b, Frame f, Outfit o, float st, Cloth c, Cloth band, float cuff, float high)
    {
        Sleeve(b, f, st, c.Color, c.Grain, c.Pattern);
        if (!ArmoredSleeves(o)) ArmHull(b, f, cuff, -0.504f, -0.504f + high, band);
    }

    // ---------------- Hemd und Pullover ----------------

    private static void FashionTop(Builder b, Frame f, Outfit o, Garb s, bool under)
    {
        float g = GarbTorso(s, false), st = GarbTorso(s, true), deep = f.ChestDeep + g;
        bool bare = !Encased(o);
        var main = Paint(o, ShirtSlot, s.Main);
        var second = Paint(o, ShirtSlot, s.Second);
        var trim = Paint(o, ShirtSlot, s.Trim);
        if (s.Look == Fashion.Pullover) main = Knitted(main);
        b.On(Bone.Body, Vector3.Zero);
        Shell(b, f, g, 0.9f, main);
        bool tucked = s.Look == Fashion.Shirt || under || Bibbed(o); // das Oberhemd steckt in der Hose
        float hip = MathF.Max(g + 0.002f, LegThick(o.Trousers) + 0.0075f), hem = s.Look == Fashion.Checked ? 0.812f : 0.826f;
        if (!tucked)
        {
            b.Hull(f.Hip + hip, hem, 0.938f, f.HipDeep + hip, main);
            if (s.Look is Fashion.Pullover or Fashion.Hoodie) // Bund
            {
                b.Hull(f.Hip + hip - 0.002f, hem - 0.03f, hem + 0.012f, f.HipDeep + hip - 0.002f, Knitted(main.Dark(0.12f)));
                b.Hull(f.Hip + hip + 0.002f, hem + 0.004f, hem + 0.012f, f.HipDeep + hip + 0.002f, main.Dark(0.06f));
            }
            else b.Hull(f.Hip + hip + 0.0012f, hem - 0.002f, hem + 0.012f, f.HipDeep + hip + 0.0012f, main.Dark(0.12f));
        }
        if (bare) switch (s.Look)
        {
            case Fashion.Tee:
                b.Hull(f.Neck + 0.022f, 1.44f, 1.458f + g, f.Neck + 0.02f, main.Dark(0.14f)); // Halsbündchen
                b.Hull(f.Neck + 0.018f, 1.452f, 1.4595f + g, f.Neck + 0.016f, main.Dark(0.3f));
                if (under) break;
                foreach (var (y, half) in new (float, float)[] { (1.225f, 0.074f), (1.239f, 0.056f), (1.253f, 0.038f), (1.267f, 0.02f) }) // Aufdruck: Berg vor der Sonne
                    Front(b, f, g, -half - 0.01f, half - 0.01f, y, y + 0.0145f, 0.0012f, second);
                Front(b, f, g, 0.026f, 0.062f, 1.262f, 1.298f, 0.001f, new Cloth(new Color(0.93f, 0.62f, 0.2f), 0.4f));
                Front(b, f, g, -0.088f, 0.088f, 1.206f, 1.213f, 0.0012f, second);
                break;
            case Fashion.Pullover:
                b.Hull(f.Neck + 0.03f, 1.436f, 1.474f, f.Neck + 0.028f, Knitted(main.Dark(0.1f)));
                b.Hull(f.Neck + 0.022f, 1.466f, 1.479f, f.Neck + 0.02f, main.Dark(0.22f));
                if (under) break;
                b.Hull(f.Chest + g + 0.0014f, 1.238f, 1.246f, f.ChestDeep + g + 0.0014f, second); // eingestrickte Borte
                b.Hull(f.Chest + g + 0.0014f, 1.306f, 1.314f, f.ChestDeep + g + 0.0014f, second);
                for (int i = -4; i <= 4; i++)
                {
                    float x = i * (f.Chest * 2 / 9.4f), r = 0.0085f;
                    foreach (float z in (float[])[-(deep + 0.002f), deep - 0.012f])
                    {
                        b.Box(x - r, x + r, 1.2655f, 1.2865f, z, z + 0.014f, second);
                        b.Box(x - r * 2.1f, x + r * 2.1f, 1.272f, 1.28f, z + 0.0002f, z + 0.0138f, second);
                    }
                }
                break;
            case Fashion.Hoodie:
                FoldedHood(b, f, o, g, main, main.Dark(0.3f));
                if (under) break;
                float wz = f.WaistDeep + g;
                Slip(b, false, main.Dark(0.05f), 0.014f, (0.935f, -0.135f, 0.135f, wz + 0.007f), (1.0f, -0.135f, 0.135f, wz + 0.007f), (1.08f, -0.085f, 0.085f, wz + 0.006f)); // Bauchtasche
                foreach (int k in (int[])[-1, 1])
                    Slip(b, false, main.Dark(0.26f), 0.012f, (0.998f, MathF.Min(k * 0.13f, k * 0.137f), MathF.Max(k * 0.13f, k * 0.137f), wz + 0.0085f), (1.081f, MathF.Min(k * 0.08f, k * 0.087f), MathF.Max(k * 0.08f, k * 0.087f), wz + 0.0075f));
                b.Mid(0.085f, 1.076f, 1.084f, -(wz + 0.0075f), -wz + 0.004f, main.Dark(0.26f));
                foreach (int k in (int[])[-1, 1]) // Kordeln
                {
                    float x = k * 0.026f, low = k > 0 ? 1.255f : 1.235f;
                    b.Box(x - 0.0035f, x + 0.0035f, low, 1.385f, -(deep + 0.0185f), -(deep + 0.0115f), trim);
                    b.Box(x - 0.005f, x + 0.005f, low - 0.018f, low + 0.004f, -(deep + 0.02f), -(deep + 0.01f), trim.Dark(0.35f));
                    b.Box(x - 0.007f, x + 0.007f, 1.378f, 1.392f, -(deep + 0.017f), -(deep + 0.008f), new Cloth(new Color(0.7f, 0.71f, 0.73f), 0.1f));
                }
                break;
            default: // Hemden: Knopfleiste, Kragen, Brusttaschen
                Front(b, f, g, -0.017f, 0.017f, tucked ? 0.935f : 0.925f, 1.41f, 0.0022f, main.Dark(0.07f));
                if (!tucked) b.Mid(0.017f, hem, 0.925f, -(f.HipDeep + hip + 0.0024f), -f.HipDeep, main.Dark(0.07f));
                foreach (float y in (float[])[0.96f, 1.04f, 1.145f, 1.23f, 1.31f]) Front(b, f, g, -0.006f, 0.006f, y, y + 0.012f, 0.0052f, trim);
                PointedCollar(b, f, deep, main.Light(0.03f));
                if (under) break;
                b.Hull(f.Yoke + g + 0.0014f, 1.368f, 1.375f, f.ChestDeep - 0.012f + g + 0.0014f, main.Dark(0.2f)); // Sattelnaht
                bool both = s.Look == Fashion.Checked;
                foreach (int k in both ? (int[])[-1, 1] : [-1])
                {
                    float x0 = k > 0 ? 0.06f : -0.145f, x1 = k > 0 ? 0.145f : -0.06f;
                    Front(b, f, g, x0, x1, 1.2f, 1.292f, 0.0035f, main.Dark(0.03f));
                    if (both)
                    {
                        Front(b, f, g, x0 - 0.003f, x1 + 0.003f, 1.272f, 1.302f, 0.007f, main.Dark(0.12f));
                        Front(b, f, g, (x0 + x1) / 2 - 0.006f, (x0 + x1) / 2 + 0.006f, 1.279f, 1.291f, 0.0095f, trim);
                    }
                    else Front(b, f, g, x0, x1, 1.281f, 1.292f, 0.005f, main.Dark(0.1f));
                }
                break;
        }

        bool bareArms = !o.Armor[ArmorSpot.UpperArms].Any && !o.Armor[ArmorSpot.Shoulders].Any && !under;
        for (int side = -1; side <= 1; side += 2)
        {
            OnArm(b, side);
            if (s.Look == Fashion.Tee)
            {
                b.Mid(f.Arm + 0.005f + st, -0.035f, 0.064f, -(f.Arm + 0.002f + st), f.Arm + 0.002f + st, main);
                b.Mid(f.Arm + st + 0.004f, -0.17f, 0, -(f.Arm + st), f.Arm + st, main);
                if (bareArms) b.Mid(f.Arm + st + 0.0055f, -0.178f, -0.162f, -(f.Arm + st + 0.0015f), f.Arm + st + 0.0015f, main.Dark(0.12f));
                continue;
            }
            if (under) { Sleeve(b, f, st, main.Color, main.Grain, main.Pattern); continue; }
            if (s.Look is Fashion.Pullover or Fashion.Hoodie)
            {
                CuffedSleeve(b, f, o, st, main, Knitted(main.Dark(0.12f)), 0.006f, 0.052f);
                if (!ArmoredSleeves(o)) ArmHull(b, f, 0.013f, -0.466f, -0.452f, main.Dark(0.04f)); // über dem Bündchen bauscht der Stoff
                continue;
            }
            CuffedSleeve(b, f, o, st, main, main.Dark(0.06f), 0.0105f, 0.05f);
            if (ArmoredSleeves(o)) continue;
            ArmHull(b, f, 0.0118f, -0.505f, -0.499f, main.Dark(0.2f));
            b.Side(side, f.Arm + 0.006f, f.Arm + 0.0145f, -0.486f, -0.474f, 0.004f, 0.016f, trim); // Manschettenknopf
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- Jacken ----------------

    private static void FashionCoat(Builder b, Frame f, Outfit o, Garb c)
    {
        const int slot = Garments.CoatSlot;
        float g = GarbTorso(c, false), st = GarbTorso(c, true), hip = MathF.Max(HipOver(o, slot, g), LegThick(o.Trousers) + 0.009f), deep = f.ChestDeep + g, hipDeep = f.HipDeep + hip;
        bool bare = !Encased(o);
        var main = Paint(o, slot, c.Main);
        var second = Paint(o, slot, c.Second);
        var trim = Paint(o, slot, c.Trim);
        if (c.Look == Fashion.Biker) (main, second) = (main with { Pattern = FigurePattern.Leather, Grain = 0.5f }, second.Light(0.07f) with { Pattern = FigurePattern.Leather, Grain = 0.5f });
        b.On(Bone.Body, Vector3.Zero);
        float low = c.Look switch { Fashion.Puffer => 0.775f, Fashion.Biker => 0.842f, Fashion.WorkJacket => 0.79f, _ => 0.728f };
        if (c.Look == Fashion.Blazer && bare) BlazerBody(b, f, g, hip, main);
        else if (c.Look == Fashion.Puffer)
        {
            Shell(b, f, g - 0.01f, 0.9f, main.Dark(0.2f));
            Baffles(b, f, bare ? g : g - 0.008f, hip, low, main);
        }
        else
        {
            Shell(b, f, g, 0.9f, main);
            b.Hull(f.Hip + hip, low, 0.938f, hipDeep, main);
        }
        if (bare) switch (c.Look)
        {
            case Fashion.Raincoat:
                b.Hull(f.Yoke + g + 0.0016f, 1.352f, 1.4305f + g * 0.6f, f.ChestDeep - 0.0104f + g, second); // Schulterpasse
                b.Hull(f.Chest + g + 0.0016f, 1.338f, 1.377f + g * 0.4f, deep + 0.0016f, second);
                b.Hull(f.Chest + g + 0.0022f, 1.322f, 1.338f, deep + 0.0022f, trim); // Leuchtstreif rundum
                FoldedHood(b, f, o, g, main, second.Dark(0.15f));
                Front(b, f, g, -0.02f, 0.02f, 0.93f, 1.4f, 0.006f, second); // Sturmleiste
                b.Mid(0.02f, low + 0.004f, 0.93f, -(hipDeep + 0.006f), -hipDeep + 0.006f, second);
                foreach (float y in (float[])[0.98f, 1.09f, 1.2f, 1.3f]) Front(b, f, g, -0.007f, 0.007f, y, y + 0.014f, 0.0092f, trim.Dark(0.1f));
                foreach (int s in (int[])[-1, 1]) // schräge Taschen mit wasserdichtem Reißverschluss
                {
                    float x0 = s * 0.09f, x1 = s * 0.13f, z = MathF.Max(f.WaistDeep + g, hipDeep);
                    Slip(b, false, second, 0.014f, (0.84f, MathF.Min(x1, x1 + s * 0.02f), MathF.Max(x1, x1 + s * 0.02f), hipDeep + 0.0035f), (0.92f, MathF.Min(x0, x0 + s * 0.02f), MathF.Max(x0, x0 + s * 0.02f), z + 0.0035f));
                    Slip(b, false, trim, 0.014f, (0.844f, x1 + s * 0.01f - 0.003f, x1 + s * 0.01f + 0.003f, hipDeep + 0.005f), (0.916f, x0 + s * 0.01f - 0.003f, x0 + s * 0.01f + 0.003f, z + 0.005f));
                }
                b.Hull(f.Hip + hip + 0.002f, low - 0.004f, low + 0.014f, hipDeep + 0.002f, second);
                break;
            case Fashion.WorkJacket:
                b.Hull(f.Yoke + g + 0.0016f, 1.36f, 1.4305f + g * 0.6f, f.ChestDeep - 0.0104f + g, trim); // orange Schultern
                b.Hull(f.Chest + g + 0.0016f, 1.33f, 1.377f + g * 0.4f, deep + 0.0016f, trim);
                b.Hull(f.Chest + g + 0.0028f, 1.318f, 1.331f, deep + 0.0028f, new Cloth(Reflective, 0.2f));
                Zip(b, f, g, 0.93f, 1.4f, 0.003f, second, new Cloth(Bolt, 0.1f));
                b.Mid(0.009f, low, 0.93f, -(hipDeep + 0.003f), -hipDeep + 0.006f, second);
                foreach (int s in (int[])[-1, 1])
                {
                    float x0 = s > 0 ? 0.052f : -0.158f, x1 = s > 0 ? 0.158f : -0.052f;
                    Front(b, f, g, x0, x1, 1.185f, 1.292f, 0.006f, second); // Brusttaschen mit Patte
                    Front(b, f, g, x0 - 0.004f, x1 + 0.004f, 1.262f, 1.303f, 0.0105f, main.Dark(0.1f));
                    Front(b, f, g, (x0 + x1) / 2 - 0.013f, (x0 + x1) / 2 + 0.013f, 1.268f, 1.279f, 0.0125f, trim);
                    b.Side(s, 0.07f, 0.19f, 0.825f, 0.9f, -(hipDeep + 0.007f), -hipDeep + 0.006f, second); // Seitentaschen
                    b.Side(s, 0.066f, 0.194f, 0.892f, 0.914f, -(hipDeep + 0.011f), -hipDeep + 0.006f, main.Dark(0.1f));
                }
                Front(b, f, g, -0.148f, -0.14f, 1.23f, 1.316f, 0.013f, new Cloth(new Color(0.85f, 0.72f, 0.2f), 0.2f)); // Bleistift in der Brusttasche
                Back(b, f, g, -f.Chest * 0.62f, f.Chest * 0.62f, 1.24f, 1.258f, 0.0016f, Reflective, 0.2f);
                b.Hull(f.Neck + 0.036f, 1.444f, 1.496f, f.Neck + 0.034f, second);
                b.Mid(f.Neck + 0.046f, 1.44f, 1.482f, -0.03f, f.Neck + 0.046f, main);
                b.Hull(f.Hip + hip + 0.003f, low - 0.004f, low + 0.034f, hipDeep + 0.003f, second); // Bund
                break;
            case Fashion.Puffer:
                Zip(b, f, g, 0.95f, 1.4f, 0.012f, second, trim);
                b.Mid(0.009f, low, 0.95f, -(hipDeep + 0.014f), -hipDeep + 0.006f, second);
                for (int i = 0; i < 3; i++) // hoher Steppkragen
                {
                    float y = 1.44f + i * 0.026f, w = f.Neck + 0.048f - i * 0.005f;
                    b.Drop(i == 2 ? second : main, (y, -w, w, -w + 0.006f, w - 0.002f), (y + 0.013f, -w - 0.008f, w + 0.008f, -w - 0.002f, w + 0.006f), (y + 0.026f, -w, w, -w + 0.006f, w - 0.002f));
                }
                b.Hull(f.Hip + hip - 0.004f, low - 0.014f, low + 0.008f, hipDeep - 0.004f, second);
                foreach (int s in (int[])[-1, 1]) b.Side(s, 0.12f, 0.13f, 0.85f, 0.93f, -(hipDeep + 0.0125f), -hipDeep + 0.006f, second); // Eingriff
                Front(b, f, g, 0.075f, 0.125f, 1.31f, 1.332f, 0.0125f, new Cloth(new Color(0.93f, 0.92f, 0.89f), 0.2f)); // Schildchen
                break;
            case Fashion.Biker:
                BikerFront(b, f, o, g, hip, low, main, second, trim);
                break;
            case Fashion.Blazer:
            {
                float hz = hipDeep, wz = f.WaistDeep + g;
                foreach (int s in (int[])[-1, 1])
                {
                    float S(float x0, float x1, bool min) => min ? MathF.Min(s * x0, s * x1) : MathF.Max(s * x0, s * x1);
                    // Revers: vom Knopf bis zum Kragen breiter, mit Kerbe
                    Slip(b, false, second, 0.016f, (1.108f, S(-0.004f, 0.02f, true), S(-0.004f, 0.02f, false), deep + 0.006f), (1.24f, S(0.028f, 0.092f, true), S(0.028f, 0.092f, false), deep + 0.0075f),
                        (1.345f, S(0.052f, 0.128f, true), S(0.052f, 0.128f, false), deep + 0.0075f), (1.352f, S(0.054f, 0.108f, true), S(0.054f, 0.108f, false), deep + 0.0075f), (1.386f, S(0.062f, 0.112f, true), S(0.062f, 0.112f, false), deep + 0.005f));
                    b.Drop(second.Dark(0.08f), (1.38f, S(0.062f, 0.12f, true), S(0.062f, 0.12f, false), -(deep + 0.004f), -deep + 0.03f), (1.462f, S(f.Neck - 0.01f, f.Neck + 0.036f, true), S(f.Neck - 0.01f, f.Neck + 0.036f, false), -0.02f, 0.04f));
                    b.Side(s, 0.085f, 0.185f, 0.83f, 0.852f, -(hz + 0.007f), -hz + 0.008f, second); // Taschenklappen
                    b.Side(s, 0.083f, 0.187f, 0.85f, 0.857f, -(hz + 0.0045f), -hz + 0.008f, main.Dark(0.3f));
                }
                b.Mid(f.Neck + 0.036f, 1.44f, 1.476f, 0.01f, f.Neck + 0.036f, second.Dark(0.08f));
                Front(b, f, g, -0.007f, 0.011f, 1.09f, 1.108f, 0.007f, trim); // zwei Knöpfe
                b.Box(-0.007f, 0.011f, 0.985f, 1.003f, -(wz + 0.007f), -wz + 0.006f, trim);
                b.Mid(0.0022f, low, 0.93f, -(hz + 0.0014f), -hz + 0.01f, main.Dark(0.4f));
                Front(b, f, g, 0.0065f, 0.0105f, 0.93f, 1.09f, 0.0014f, main.Dark(0.4f)); // Kante der oberen Bahn
                Front(b, f, g, -0.165f, -0.115f, 1.262f, 1.274f, 0.0035f, second); // Brusttasche mit Tuch
                foreach (var (x, h) in new (float, float)[] { (-0.158f, 0.016f), (-0.143f, 0.024f), (-0.128f, 0.013f) }) Front(b, f, g, x, x + 0.012f, 1.27f, 1.274f + h, 0.0025f, new Cloth(new Color(0.94f, 0.93f, 0.9f), 0.4f));
                b.Mid(0.0025f, low, 0.9f, hz - 0.01f, hz + 0.0014f, main.Dark(0.4f)); // Rückenschlitz
                Back(b, f, g, -0.0025f, 0.0025f, 0.9f, 1.43f, 0.0014f, main.Color.Darkened(0.25f), 0.6f);
                break;
            }
            case Fashion.LabCoat:
            {
                Front(b, f, g, -0.02f, 0.02f, 0.93f, 1.3f, 0.0035f, main.Dark(0.06f));
                b.Mid(0.02f, 0.735f, 0.93f, -(hipDeep + 0.0035f), -hipDeep + 0.006f, main.Dark(0.06f));
                foreach (float y in (float[])[0.97f, 1.06f, 1.16f, 1.25f]) Front(b, f, g, -0.008f, 0.008f, y, y + 0.015f, 0.0068f, trim);
                foreach (float y in (float[])[0.79f, 0.88f]) b.Mid(0.008f, y, y + 0.015f, -(hipDeep + 0.0068f), -hipDeep + 0.006f, trim);
                foreach (int s in (int[])[-1, 1])
                {
                    float S(float x0, float x1, bool min) => min ? MathF.Min(s * x0, s * x1) : MathF.Max(s * x0, s * x1);
                    Slip(b, false, main.Dark(0.04f), 0.016f, (1.27f, S(0, 0.016f, true), S(0, 0.016f, false), deep + 0.007f), (1.35f, S(0.012f, 0.094f, true), S(0.012f, 0.094f, false), deep + 0.009f), (1.4f, S(0.024f, f.Neck + 0.03f, true), S(0.024f, f.Neck + 0.03f, false), deep + 0.006f),
                        (1.464f, S(0.05f, f.Neck + 0.036f, true), S(0.05f, f.Neck + 0.036f, false), f.Neck + 0.03f));
                    b.Side(s, 0.075f, 0.185f, 0.755f, 0.872f, -(hipDeep + 0.006f), -hipDeep + 0.006f, main.Dark(0.03f)); // aufgesetzte Taschen
                    b.Side(s, 0.073f, 0.187f, 0.86f, 0.874f, -(hipDeep + 0.0075f), -hipDeep + 0.006f, main.Dark(0.13f));
                }
                b.Mid(f.Neck + 0.036f, 1.44f, 1.476f, 0, f.Neck + 0.036f, main.Dark(0.05f));
                Front(b, f, g, -0.16f, -0.075f, 1.2f, 1.292f, 0.004f, main.Dark(0.03f));
                Front(b, f, g, -0.162f, -0.073f, 1.28f, 1.293f, 0.0055f, main.Dark(0.13f));
                foreach (var (x, tone) in new (float, Color)[] { (-0.15f, new(0.2f, 0.36f, 0.68f)), (-0.136f, new(0.75f, 0.2f, 0.18f)) }) // Stifte
                    Front(b, f, g, x, x + 0.008f, 1.262f, 1.315f, 0.0085f, new Cloth(tone, 0.1f));
                Back(b, f, g, -f.Waist * 0.6f, f.Waist * 0.6f, 1.03f, 1.056f, 0.005f, main.Color.Darkened(0.08f)); // Rückengurt
                foreach (float x in (float[])[-0.6f, 0.52f]) Back(b, f, g, f.Waist * x, f.Waist * x + 0.014f, 1.036f, 1.05f, 0.008f, trim.Color, 0.2f);
                break;
            }
        }
        for (int side = -1; side <= 1; side += 2)
        {
            OnArm(b, side);
            bool plated = ArmoredSleeves(o);
            if (c.Look == Fashion.Puffer)
            {
                Sleeve(b, f, st - 0.008f, main.Color.Darkened(0.2f), main.Grain, main.Pattern);
                b.Mid(f.Arm + 0.007f + st, -0.03f, 0.07f, -(f.Arm + 0.004f + st), f.Arm + 0.004f + st, main);
                for (int i = 0; i < (plated ? 4 : 7); i++)
                {
                    float y1 = -0.028f - i * 0.0625f, y0 = y1 - 0.0625f, a = f.Arm + st - (i > 3 ? 0.003f : 0), back = i > 3 ? 0.01f : 0;
                    b.Drop(i % 2 == 0 ? main : main.Dark(0.03f), (y0, -a + 0.008f, a - 0.008f, -a + 0.006f, a - 0.008f - back), ((y0 + y1) / 2, -a - 0.004f, a + 0.004f, -a - 0.004f, a + 0.002f - back), (y1, -a + 0.008f, a - 0.008f, -a + 0.006f, a - 0.008f - back));
                }
                if (!plated) ArmHull(b, f, 0.01f, -0.5f, -0.46f, second);
                continue;
            }
            Sleeve(b, f, st, main.Color, main.Grain, main.Pattern);
            if (plated) continue;
            float e = f.Arm + st;
            switch (c.Look)
            {
                case Fashion.Raincoat:
                    ArmHull(b, f, st + 0.0035f, -0.504f, -0.452f, second);
                    b.Side(side, e, e + 0.008f, -0.494f, -0.478f, -0.04f, 0.02f, main.Dark(0.2f)); // Klettriegel
                    b.Mid(e + 0.0015f, -0.215f, -0.2f, -(f.Arm - 0.004f + st + 0.0015f), e - 0.0025f, trim);
                    break;
                case Fashion.WorkJacket:
                    b.Mid(f.Arm + 0.0066f + st, -0.034f, 0.0635f + st * 0.5f, -(f.Arm + 0.0036f + st), f.Arm + 0.0036f + st, trim);
                    b.Mid(e + 0.0015f, -0.215f, -0.196f, -(f.Arm - 0.004f + st + 0.0015f), e - 0.0025f, new Cloth(Reflective, 0.2f));
                    b.Side(side, e - 0.02f, e + 0.003f, -0.36f, -0.25f, -0.03f, f.Arm + st - 0.002f, second); // Ellenbogen
                    ArmHull(b, f, st + 0.003f, -0.504f, -0.452f, second);
                    break;
                case Fashion.Biker:
                    ArmHull(b, f, st - 0.0035f, -0.504f, -0.45f, main);
                    ArmHull(b, f, st - 0.002f, -0.504f, -0.488f, second);
                    b.Side(side, e - 0.008f, e + 0.003f, -0.49f, -0.38f, 0.004f, 0.014f, trim); // Reißverschluss am Ärmel
                    b.Mid(0.03f, 0.05f + st * 0.5f, 0.072f + st * 0.5f, -0.02f, 0.02f, second); // Schulterklappe
                    b.Side(side, 0.012f, 0.024f, 0.07f + st * 0.5f, 0.076f + st * 0.5f, -0.007f, 0.007f, trim);
                    foreach (float y in (float[])[-0.29f, -0.265f]) b.Mid(e + 0.0014f, y, y + 0.006f, -(f.Arm - 0.004f + st + 0.0014f), e - 0.0026f, main.Dark(0.35f)); // Steppnähte
                    break;
                case Fashion.Blazer:
                    foreach (float y in (float[])[-0.488f, -0.47f, -0.452f]) b.Side(side, e - 0.012f, e - 0.001f, y, y + 0.011f, 0.024f, 0.036f, trim);
                    ArmHull(b, f, st - 0.0035f, -0.504f, -0.45f, main);
                    ArmHull(b, f, st - 0.0025f, -0.504f, -0.4995f, main.Dark(0.2f));
                    if (o.Shirt != 0) ArmHull(b, f, 0.0015f, -0.516f, -0.5f, new Cloth(new Color(0.93f, 0.92f, 0.89f), 0.6f));
                    break;
                default:
                    ArmHull(b, f, st - 0.0035f, -0.504f, -0.45f, main);
                    ArmHull(b, f, st - 0.002f, -0.504f, -0.488f, main.Dark(0.1f));
                    break;
            }
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    private static readonly Color Reflective = new(0.83f, 0.855f, 0.87f);

    /// <summary>Steppwülste einer Daunenjacke von der Hüfte bis unter die Schultern, jeder in der Mitte am dicksten.</summary>
    private static void Baffles(Builder b, Frame f, float g, float hip, float low, Cloth main)
    {
        const float top = 1.392f;
        int n = 9;
        float step = (top - low) / n;
        (float Half, float Deep) At(float y)
        {
            float t = Math.Clamp((y - low) / (top - low), 0, 1), half = Mathf.Lerp(f.Hip + hip, f.Chest + g, t), deep = Mathf.Lerp(f.HipDeep + hip, f.ChestDeep + g, t);
            return (half, deep);
        }
        for (int i = 0; i < n; i++)
        {
            float y0 = low + i * step, y1 = y0 + step, m = (y0 + y1) / 2;
            var (h0, d0) = At(y0);
            var (hm, dm) = At(m);
            var (h1, d1) = At(y1);
            b.Drop(i % 2 == 0 ? main : main.Dark(0.03f), (y0, -h0 + 0.007f, h0 - 0.007f, -d0 + 0.007f, d0 - 0.007f), (y0 + step * 0.3f, -hm - 0.003f, hm + 0.003f, -dm - 0.004f, dm + 0.004f), (m, -hm - 0.006f, hm + 0.006f, -dm - 0.008f, dm + 0.008f),
                (y1 - step * 0.3f, -hm - 0.003f, hm + 0.003f, -dm - 0.004f, dm + 0.004f), (y1, -h1 + 0.007f, h1 - 0.007f, -d1 + 0.007f, d1 - 0.007f));
        }
        float yoke = f.ChestDeep - 0.012f + g;
        b.Drop(main, (top - 0.004f, -(f.Yoke + g - 0.004f), f.Yoke + g - 0.004f, -yoke, yoke), (top + 0.034f, -(f.Yoke + g), f.Yoke + g, -yoke - 0.002f, yoke + 0.002f), (1.462f + g * 0.4f, -(f.Yoke - 0.05f), f.Yoke - 0.05f, -yoke + 0.03f, yoke - 0.03f));
    }

    /// <summary>Sakko: hinten geschlossen, vorn ein spitzer Ausschnitt bis zum oberen Knopf; darunter sieht man das Hemd.</summary>
    private static void BlazerBody(Builder b, Frame f, float g, float hip, Cloth main)
    {
        float deep = f.ChestDeep + g, yoke = deep - 0.012f;
        b.Hull(f.Hip + hip, 0.728f, 0.938f, f.HipDeep + hip, main);
        b.Hull(f.Waist + g, 0.9f, 1.118f, f.WaistDeep + g, main);
        b.Mid(f.Chest + g, 1.108f, 1.386f, -0.01f, deep, main);
        foreach (var (y0, y1, gap) in new (float, float, float)[] { (1.108f, 1.15f, 0.004f), (1.149f, 1.2f, 0.016f), (1.199f, 1.25f, 0.03f), (1.249f, 1.3f, 0.042f), (1.299f, 1.35f, 0.054f), (1.349f, 1.386f, 0.064f) })
            b.Both(gap, f.Chest + g, y0, y1, -deep, 0, main);
        b.Both(0.07f, f.Yoke + g, 1.36f, 1.43f + g * 0.6f, -yoke, yoke, main);
        b.Mid(0.09f, 1.36f, 1.43f + g * 0.6f, 0.03f, yoke, main);
        b.Both(0.082f, f.Yoke - 0.06f + g * 0.6f, 1.42f, 1.448f + g, -yoke + 0.02f, yoke - 0.02f, main);
    }

    /// <summary>Motorradjacke: schräger Reißverschluss, breite Revers mit Druckknöpfen, Gurt mit Schnalle.</summary>
    private static void BikerFront(Builder b, Frame f, Outfit o, float g, float hip, float low, Cloth main, Cloth second, Cloth trim)
    {
        float deep = f.ChestDeep + g, wz = f.WaistDeep + g, hz = f.HipDeep + hip;
        foreach (var (y0, y1, x0, x1, z) in new (float, float, float, float, float)[] { (0.925f, 1.116f, 0.055f, 0.03f, wz), (1.112f, 1.29f, 0.03f, 0.002f, deep) })
        {
            Slip(b, false, second.Dark(0.25f), 0.014f, (y0, x0 - 0.011f, x0 + 0.011f, z + 0.0025f), (y1, x1 - 0.011f, x1 + 0.011f, z + 0.0025f));
            Slip(b, false, trim, 0.014f, (y0, x0 - 0.0035f, x0 + 0.0035f, z + 0.0045f), (y1, x1 - 0.0035f, x1 + 0.0035f, z + 0.0045f));
        }
        foreach (int s in (int[])[-1, 1])
        {
            float S(float a, float c, bool min) => min ? MathF.Min(s * a, s * c) : MathF.Max(s * a, s * c);
            Slip(b, false, second, 0.018f, (1.235f, S(0.028f, 0.05f, true), S(0.028f, 0.05f, false), deep + 0.0075f), (1.3f, S(0.01f, 0.118f, true), S(0.01f, 0.118f, false), deep + 0.0095f), (1.372f, S(0.026f, 0.128f, true), S(0.026f, 0.128f, false), deep + 0.0085f),
                (1.394f, S(0.03f, 0.1f, true), S(0.03f, 0.1f, false), deep + 0.0055f));
            b.Drop(second.Light(0.03f), (1.386f, S(0.03f, 0.112f, true), S(0.03f, 0.112f, false), -(deep + 0.011f), -deep + 0.02f), (1.436f, S(0.04f, f.Neck + 0.044f, true), S(0.04f, f.Neck + 0.044f, false), -(f.Neck + 0.045f), 0.02f),
                (1.492f, S(0.06f, f.Neck + 0.036f, true), S(0.06f, f.Neck + 0.036f, false), -(f.Neck + 0.01f), 0.03f));
            foreach (var (x, y) in new (float, float)[] { (0.104f, 1.312f), (0.112f, 1.36f) }) b.Side(s, x - 0.005f, x + 0.005f, y - 0.005f, y + 0.005f, -(deep + 0.0125f), -deep, trim); // Druckknöpfe
            Slip(b, false, trim, 0.012f, (0.955f, S(0.112f, 0.12f, true), S(0.112f, 0.12f, false), wz + 0.0035f), (1.05f, S(0.142f, 0.15f, true), S(0.142f, 0.15f, false), wz + 0.0035f)); // Taschen
        }
        b.Mid(f.Neck + 0.044f, 1.44f, 1.492f, 0.01f, f.Neck + 0.042f, second);
        Slip(b, false, trim, 0.012f, (1.218f, 0.09f, 0.098f, deep + 0.003f), (1.23f, 0.15f, 0.158f, deep + 0.003f)); // Brusttasche
        if (o.Waist == 0) Buckled(b, f.Hip + hip + 0.004f, hz + 0.004f, low + 0.004f, low + 0.042f, second.Dark(0.15f), trim);
        Back(b, f, g, -f.Chest + 0.03f, f.Chest - 0.03f, 1.286f, 1.292f, 0.0014f, main.Color.Darkened(0.4f), 0.2f); // Rückenpasse
        foreach (float x in (float[])[-0.13f, 0.124f]) Back(b, f, g, x, x + 0.006f, 0.94f, 1.286f, 0.0014f, main.Color.Darkened(0.4f), 0.2f);
    }
}
