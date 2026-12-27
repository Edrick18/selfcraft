using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Die äußeren Bauarten neben der Platte an den acht Stellen des Körpers (die Helme stehen in PlayerModel.ArmorHelms.cs):
/// Schuppen (Reihen überlappender Schuppen mit gestufter Unterkante auf dunklem Grund), Lamellen (schmale stehende Plättchen, in
/// Reihen geschnürt, die Schnur sieht man) und Brigantine (gefärbtes Leinen über verdeckten Plättchen, außen nur die Nietköpfe in der
/// Farbe des Metalls). Jedes Metall behält seine Farbe und Art.
/// </summary>
internal static partial class PlayerShapes
{
    private static readonly Color DyedCloth = new(0.17f, 0.26f, 0.45f); // Leinen der Brigantinen, mit Waid gefärbt
    private static readonly Color Verdigris = new(0.36f, 0.6f, 0.47f);
    private static readonly Color Rust = new(0.58f, 0.31f, 0.17f);
    private static readonly Color Rawhide = new(0.9f, 0.8f, 0.57f); // Schnüre der Lamellen
    private static readonly Color RedCord = new(0.55f, 0.08f, 0.07f);

    /// <summary>Eisen dunkler und Stahl heller als an der Platte: in Plättchen sähen sie sich sonst zum Verwechseln ähnlich.</summary>
    private static Color FormColor(ToolMaterial m) => m.Style switch
    {
        ToolStyle.Forged => MetalColor(m).Darkened(0.17f),
        ToolStyle.Refined => MetalColor(m).Lightened(0.07f),
        _ => MetalColor(m),
    };

    private static float FormGrain(ToolMaterial m) => m.Style switch
    {
        ToolStyle.Hammered => 0.9f,
        ToolStyle.Cast => 0.25f,
        ToolStyle.Forged => 0.6f,
        _ => 0.12f,
    };

    /// <summary>Der dunkle Grund zwischen den Plättchen.</summary>
    private static Color Gaps(ToolMaterial m) => FormColor(m).Darkened(0.55f);

    // ---------------- Flächen, auf denen die Plättchen liegen ----------------

    /// <summary>Eine Hülle um Rumpf, Arm oder Bein: links und rechts, die Tiefe nach vorn und hinten (beide positiv).</summary>
    private readonly record struct Hull(float X0, float X1, float Front, float Back);

    private enum Wall { Front, Back, Right, Left }

    private static readonly Wall[] FrontBack = [Wall.Front, Wall.Back];

    /// <summary>Vorn und außen, wo man die Nieten am Glied sieht.</summary>
    private static Wall[] FrontOuter(int side) => [Wall.Front, side > 0 ? Wall.Right : Wall.Left];

    /// <summary>Vorn, hinten und außen: die Innenseite eines Glieds sieht man nicht.</summary>
    private static Wall[] Outward(int side) => [Wall.Front, Wall.Back, side > 0 ? Wall.Right : Wall.Left];

    /// <summary>Wie weit eine Fläche quer reicht: vorn und hinten in x, seitlich in z.</summary>
    private static (float From, float To) Across(Hull h, Wall face) =>
        face is Wall.Front or Wall.Back ? (h.X0, h.X1) : (-h.Front, h.Back);

    /// <summary>Ein Plättchen auf einer Fläche, quer von <paramref name="u0"/> bis <paramref name="u1"/>, <paramref name="lift"/> davor.</summary>
    private static void Lay(Builder b, Hull h, Wall face, float u0, float u1, float y0, float y1, float lift, Color color, float grain)
    {
        const float sunk = 0.006f; // so weit steckt es in der Hülle
        switch (face)
        {
            case Wall.Front: b.Tile(u0, u1, y0, y1, -(h.Front + lift), -(h.Front - sunk), color, grain); break;
            case Wall.Back: b.Tile(u0, u1, y0, y1, h.Back - sunk, h.Back + lift, color, grain); break;
            case Wall.Right: b.Tile(h.X1 - sunk, h.X1 + lift, y0, y1, u0, u1, color, grain); break;
            default: b.Tile(h.X0 - lift, h.X0 + sunk, y0, y1, u0, u1, color, grain); break;
        }
    }

    /// <summary>
    /// Ein glattes Blech auf der Innenseite eines Beins: beim Gehen klafft der Spalt zwischen den Beinen sonst als dunkler Grund
    /// auf, wo ein einzelnes Plättchen fehlt.
    /// </summary>
    private static void Inner(Builder b, Hull h, int side, float y0, float y1, ToolMaterial m) =>
        Lay(b, h, side > 0 ? Wall.Left : Wall.Right, -h.Front + 0.005f, h.Back - 0.005f, y0, y1, 0.003f, FormColor(m).Darkened(0.12f), FormGrain(m));

    /// <summary>
    /// Teilt eine Strecke in gleiche Felder von etwa <paramref name="cell"/> Breite; <paramref name="offset"/> versetzt sie um ein
    /// halbes Feld, mit halben Feldern an den Enden.
    /// </summary>
    private static IEnumerable<(float From, float To, int K)> Cells(float from, float to, float cell, bool offset = false)
    {
        int n = System.Math.Max(1, (int)MathF.Round((to - from) / cell));
        float w = (to - from) / n, shift = offset ? w / 2 : 0;
        for (int i = 0; i <= n; i++)
        {
            float a = MathF.Max(from, from + i * w - shift), z = MathF.Min(to, from + (i + 1) * w - shift);
            if (z - a > w * 0.25f) yield return (a, z, i);
        }
    }

    /// <summary>Die Hülle eines Beins (x um die Hüftmitte, innen nie über die Körpermitte, wie <see cref="Limb"/>).</summary>
    private static Hull LegHull(Frame f, int side, float half, float deep)
    {
        float inner = MathF.Max(0.004f, f.HipX - half), outer = f.HipX + half;
        return side > 0 ? new Hull(inner, outer, deep, deep) : new Hull(-outer, -inner, deep, deep);
    }

    /// <summary>Die Hülle des Rumpfs zwischen zwei Höhen (wie <see cref="Shell"/>): das weiteste Stück, das die Spanne berührt.</summary>
    private static Hull TorsoHull(Frame f, float g, float y0, float y1)
    {
        float half = 0, deep = 0;
        Span<(float Low, float High, float Half, float Deep)> parts =
        [
            (0.6f, 1.112f, f.Waist + g, f.WaistDeep + g), (1.112f, 1.375f, f.Chest + g, f.ChestDeep + g),
            (1.375f, 1.6f, f.Yoke + g, f.ChestDeep - 0.012f + g),
        ];
        foreach (var (low, high, h, d) in parts)
            if (MathF.Min(y1, high) - MathF.Max(y0, low) > 0.03f) (half, deep) = (MathF.Max(half, h), MathF.Max(deep, d));
        return new Hull(-half, half, deep, deep);
    }

    // ---------------- die drei Muster ----------------

    private const float ScaleTip = 0.024f;

    /// <summary>
    /// Eine Reihe Schuppen: <paramref name="bottom"/> ist die Unterkante der runden Spitzen, <paramref name="pitch"/> der Abstand zur
    /// Reihe darüber. Jede Schuppe reicht unter die Spitzen der Reihe darüber, die Spitzen stehen davor; jede zweite Reihe ist
    /// versetzt.
    /// </summary>
    private static void Scales(Builder b, Hull h, Wall[] faces, ToolMaterial m, float bottom, float pitch, float cell, int row, bool rich = true)
    {
        const float gap = 0.008f;
        var c = FormColor(m);
        float grain = FormGrain(m);
        foreach (var face in faces)
        {
            var (from, to) = Across(h, face);
            foreach (var (a, z, k) in Cells(from, to, cell, row % 2 == 1))
            {
                int n = (row * 5 + k * 3 + (int)face * 7) % 11;
                var body = m.Style switch
                {
                    ToolStyle.Hammered => n % 3 == 0 ? c.Darkened(0.1f) : c,
                    ToolStyle.Cast => n % 3 == 0 ? c.Darkened(0.07f) : c,
                    ToolStyle.Forged => n % 2 == 0 ? c.Darkened(0.1f) : c,
                    _ => n % 4 == 0 ? c.Lightened(0.14f) : c,
                };
                // die Unterkante fängt das Licht; Grünspan und Rost sitzen an einzelnen Spitzen
                var edge = body.Lightened(m.Style == ToolStyle.Forged ? 0.1f : 0.14f);
                if (m.Style == ToolStyle.Hammered && n == 4) edge = c.Lerp(Verdigris, 0.55f);
                else if (m.Style == ToolStyle.Forged && n == 4) edge = c.Lerp(Rust, 0.6f);
                float w = z - a - gap;
                if (!rich && face != Wall.Front) // hinten und an den Seiten der Glieder ein Stück je Schuppe, abwechselnd länger und kürzer
                {
                    Lay(b, h, face, a + gap / 2, z - gap / 2, bottom + (k % 2 == 0 ? 0 : ScaleTip), bottom + pitch - 0.004f, 0.007f, body, grain);
                    continue;
                }
                Lay(b, h, face, a + gap / 2, z - gap / 2, bottom + ScaleTip, bottom + pitch + ScaleTip * 0.6f, 0.005f, body, grain);
                Lay(b, h, face, a + gap / 2 + w * 0.14f, z - gap / 2 - w * 0.14f, bottom, bottom + ScaleTip + 0.008f, 0.01f, edge, grain);
            }
        }
    }

    private static Color Lacing(ToolMaterial m) => m.Key != "wood" && m.Style is ToolStyle.Cast or ToolStyle.Refined ? RedCord : Rawhide;

    /// <summary>
    /// Eine Reihe Lamellen: schmale stehende Plättchen mit gerundetem Kopf, quer durch sie die Schnur und darunter Stiche, mit denen
    /// die Reihe an der unteren hängt.
    /// </summary>
    private static void Lamellae(Builder b, Hull h, Wall[] faces, ToolMaterial m, float bottom, float tall, float cell = 0.066f)
    {
        const float gap = 0.01f;
        var c = FormColor(m);
        float grain = FormGrain(m), cord = bottom + tall * 0.66f;
        var lace = Lacing(m);
        foreach (var face in faces)
        {
            var (from, to) = Across(h, face);
            foreach (var (a, z, k) in Cells(from, to, cell))
            {
                var plate = m.Style switch
                {
                    ToolStyle.Hammered => (k + (int)face) % 5 == 2 ? c.Lerp(Verdigris, 0.4f) : k % 2 == 0 ? c : c.Darkened(0.1f),
                    ToolStyle.Forged => (k * 3 + (int)(bottom * 40)) % 9 == 0 ? c.Lerp(Rust, 0.5f) : k % 2 == 0 ? c : c.Darkened(0.08f),
                    _ => k % 2 == 0 ? c : c.Darkened(0.08f),
                };
                Lay(b, h, face, a + gap / 2, z - gap / 2, bottom, bottom + tall, 0.006f, plate, grain);
                // die Schnur zieht durch die Fuge zur nächsten Reihe
                if (face == Wall.Front && k % 2 == 0 && k > 0) Lay(b, h, face, a - 0.0065f, a + 0.0065f, bottom - 0.016f, bottom + 0.02f, 0.0095f, lace, 0.4f);
            }
            Lay(b, h, face, from + 0.003f, to - 0.003f, cord, cord + 0.011f, 0.0115f, lace, 0.4f);
        }
    }

    /// <summary>
    /// Ein Nietkopf oder eine Gruppe davon, je Metall anders: Kupfer große getriebene Buckel, Bronze runde Knöpfe, Eisen Paare,
    /// Stahl Paare übereinander.
    /// </summary>
    private static void Rivets(Builder b, Hull h, Wall face, ToolMaterial m, float u, float y)
    {
        var c = FormColor(m).Lightened(m.Style == ToolStyle.Forged ? 0.34f : 0.24f);
        void Head(float du, float dy, float half) => Lay(b, h, face, u + du - half, u + du + half, y + dy - half, y + dy + half, 0.009f, c, 0);
        switch (m.Style)
        {
            case ToolStyle.Hammered:
                Head(0, 0, 0.0155f);
                break;
            case ToolStyle.Cast:
                Head(0, 0, 0.0125f);
                break;
            case ToolStyle.Forged:
                Head(-0.0125f, 0, 0.0095f);
                Head(0.0125f, 0, 0.0095f);
                break;
            default: // Stahl: zwei kleine, blanke Köpfe übereinander
                Head(0, 0.0105f, 0.0092f);
                Head(0, -0.0105f, 0.0092f);
                break;
        }
    }

    /// <summary>Eine Reihe Niete über eine Strecke der Fläche, gleichmäßig verteilt, etwa alle <paramref name="spacing"/>.</summary>
    private static void RivetRow(Builder b, Hull h, Wall face, ToolMaterial m, float from, float to, float y, float spacing = 0.078f)
    {
        foreach (var (a, z, _) in Cells(from, to, spacing)) Rivets(b, h, face, m, (a + z) / 2, y);
    }

    private static void RivetRow(Builder b, Hull h, Wall[] faces, ToolMaterial m, float y, float spacing = 0.078f)
    {
        foreach (var face in faces)
        {
            var (from, to) = Across(h, face);
            RivetRow(b, h, face, m, from + 0.008f, to - 0.008f, y, spacing);
        }
    }

    /// <summary>Bronzene Brigantinen haben gegossene Borten, die anderen Lederkanten.</summary>
    private static (Color Color, float Grain) Edging(ToolMaterial m) =>
        m.Style == ToolStyle.Cast && m.Key != "wood" ? (FormColor(m).Lightened(0.12f), 0.25f) : (Leather, 0.6f);

    // ---------------- Rumpf ----------------

    /// <summary><paramref name="g"/> ist die Dicke der Hülle wie bei der Platte, <paramref name="shortHem"/>: die Schenkel sind gerüstet.</summary>
    private static void TorsoForm(Builder b, Frame f, float g, ArmorForm form, ToolMaterial m, bool shortHem)
    {
        var c = FormColor(m);
        b.On(Bone.Body, Vector3.Zero);
        var (trim, trimGrain) = Edging(m);
        switch (form)
        {
            case ArmorForm.Scale:
            {
                Shell(b, f, g, 0.9f, Gaps(m), FormGrain(m));
                for (int row = 0; row < 5; row++)
                {
                    float y = 0.94f + row * 0.097f;
                    Scales(b, TorsoHull(f, g, y, y + 0.097f), FrontBack, m, y, 0.097f, 0.12f, row);
                }
                Skirt(shortHem ? 0.772f : 0.7f, ScaleTip, (h, side) =>
                {
                    for (int row = 0; row < (shortHem ? 2 : 3); row++)
                        Scales(b, h, Outward(side), m, (shortHem ? 0.772f : 0.7f) + row * 0.072f, 0.072f, 0.1f, row, false);
                });
                b.Mid(f.Neck + 0.05f, 1.425f, 1.47f + g * 0.5f, -(f.Neck + 0.036f), f.Neck + 0.044f, Leather, 0.6f);
                break;
            }
            case ArmorForm.Lamellar:
            {
                Shell(b, f, g, 0.9f, Gaps(m), FormGrain(m));
                for (int row = 0; row < 4; row++)
                {
                    float y = 0.945f + row * 0.125f;
                    Lamellae(b, TorsoHull(f, g, y, y + 0.115f), FrontBack, m, y, 0.115f, 0.078f);
                }
                Skirt(shortHem ? 0.792f : 0.706f, 0, (h, side) =>
                {
                    for (int row = 0; row < (shortHem ? 1 : 2); row++)
                        Lamellae(b, h, Outward(side), m, (shortHem ? 0.792f : 0.706f) + row * 0.107f, 0.099f, 0.075f);
                });
                b.Both(f.Yoke * 0.42f, f.Yoke * 0.68f, 1.4f, 1.456f + g, -(f.ChestDeep + g + 0.02f), f.ChestDeep + g + 0.02f, Leather, 0.6f);
                b.Mid(f.Neck + 0.04f, 1.43f, 1.47f + g * 0.5f, -(f.Neck + 0.03f), f.Neck + 0.036f, Lacing(m), 0.6f);
                break;
            }
            default:
            {
                Shell(b, f, g, 0.9f, DyedCloth);
                for (int row = 0; row < 4; row++)
                {
                    float y = 1.0f + row * 0.1f;
                    var h = TorsoHull(f, g, y - 0.02f, y + 0.02f);
                    RivetRow(b, h, Wall.Front, m, h.X0 + 0.012f, -0.022f, y, 0.095f);
                    RivetRow(b, h, Wall.Front, m, 0.022f, h.X1 - 0.012f, y, 0.095f);
                    RivetRow(b, h, Wall.Back, m, h.X0 + 0.012f, h.X1 - 0.012f, y, 0.095f);
                }
                float hem = shortHem ? 0.776f : 0.712f;
                Skirt(hem, 0, (h, side) =>
                {
                    foreach (var face in Outward(side))
                    {
                        var (from, to) = Across(h, face);
                        Lay(b, h, face, from + 0.004f, to - 0.004f, hem - 0.004f, hem + 0.022f, 0.005f, trim, trimGrain);
                        RivetRow(b, h, face, m, from + 0.008f, to - 0.008f, hem + 0.056f, 0.1f);
                        if (!shortHem) RivetRow(b, h, face, m, from + 0.008f, to - 0.008f, hem + 0.12f, 0.1f);
                    }
                });
                // vorn geschlossen: eine Leiste mit Schnallen
                Front(b, f, g, -0.011f, 0.011f, 0.93f, 1.43f, 0.004f, trim, trimGrain);
                foreach (float y in new[] { 1.03f, 1.16f, 1.29f }) Front(b, f, g, -0.026f, 0.026f, y, y + 0.022f, 0.012f, c.Lightened(0.2f), 0.2f);
                b.Mid(f.Neck + 0.046f, 1.428f, 1.468f + g * 0.5f, -(f.Neck + 0.032f), f.Neck + 0.04f, trim, trimGrain);
                b.Both(f.Yoke * 0.5f, f.Yoke * 0.72f, 1.406f, 1.454f + g, -(f.ChestDeep + g + 0.006f), f.ChestDeep + g + 0.006f, trim, trimGrain);
                break;
            }
        }
        b.On(Bone.Body, Vector3.Zero);
        // Gürtel über der Teilung von Rumpf und Schurz
        float deep = f.HipDeep + g + 0.024f;
        b.Mid(f.Hip + g + 0.024f, 0.876f, 0.943f, -deep, deep, Leather, 0.6f);
        b.Mid(0.036f, 0.87f, 0.949f, -(deep + 0.01f), -deep + 0.006f, c.Lightened(0.24f), 0.2f);

        // der Schurz geht mit den Beinen: je Seite ein Stück, unten offen
        void Skirt(float bottom, float open, Action<Hull, int> fill)
        {
            var back = form == ArmorForm.Brigandine ? DyedCloth.Darkened(0.04f) : Gaps(m);
            for (int side = -1; side <= 1; side += 2)
            {
                OnSkirt(b, f, side);
                float step = side > 0 ? 0.003f : 0, z = f.HipDeep + g + 0.002f + step, outer = f.Hip + g + 0.006f + step;
                b.Side(side, -0.005f, outer, bottom + open - step, 0.9f - step, -z, z, back, form == ArmorForm.Brigandine ? 1 : FormGrain(m));
                fill(side > 0 ? new Hull(0.002f, outer, z, z) : new Hull(-outer, -0.002f, z, z), side);
            }
            b.On(Bone.Body, Vector3.Zero);
        }
    }

    // ---------------- Schultern und Arme (im Rahmen der Schulter) ----------------

    /// <summary><paramref name="r"/> ist die Armbreite mit Kleidung.</summary>
    private static void ShoulderForm(Builder b, float r, int side, ArmorForm form, ToolMaterial m)
    {
        float h = r + 0.05f; // weiter als Oberarm- und Kettenstück darunter
        var hull = new Hull(-h, h, h - 0.004f, h - 0.004f);
        var faces = Outward(side);
        switch (form)
        {
            case ArmorForm.Scale:
                b.Mid(h, -0.066f, 0.078f, -(h - 0.004f), h - 0.004f, Gaps(m), FormGrain(m));
                b.Mid(h - 0.014f, 0.07f, 0.114f, -(h - 0.018f), h - 0.018f, FormColor(m), FormGrain(m));
                for (int row = 0; row < 2; row++) Scales(b, hull, faces, m, -0.092f + row * 0.088f, 0.088f, 0.1f, row, false);
                break;
            case ArmorForm.Lamellar:
                b.Mid(h, -0.082f, 0.082f, -(h - 0.004f), h - 0.004f, Gaps(m), FormGrain(m));
                b.Mid(h - 0.016f, 0.076f, 0.114f, -(h - 0.02f), h - 0.02f, FormColor(m).Darkened(0.1f), FormGrain(m));
                Lamellae(b, new Hull(-h - 0.008f, h + 0.008f, h + 0.002f, h + 0.002f), faces, m, -0.09f, 0.082f, 0.09f); // ausgestellt
                Lamellae(b, hull, faces, m, 0.004f, 0.08f, 0.09f);
                break;
            default:
            {
                var (trim, grain) = Edging(m);
                b.Mid(h, -0.04f, 0.084f, -(h - 0.004f), h - 0.004f, DyedCloth);
                b.Mid(h - 0.016f, 0.076f, 0.114f, -(h - 0.02f), h - 0.02f, DyedCloth);
                b.Mid(h - 0.008f, -0.096f, -0.036f, -(h - 0.006f), h - 0.006f, DyedCloth.Darkened(0.06f));
                b.Mid(h + 0.004f, -0.042f, -0.022f, -h, h, trim, grain);
                b.Mid(h - 0.004f, -0.106f, -0.088f, -(h - 0.008f), h - 0.008f, trim, grain);
                RivetRow(b, hull, FrontOuter(side), m, 0.03f, 0.1f);
                break;
            }
        }
    }

    /// <summary><paramref name="r"/> ist die halbe Breite der Außenschicht um den Oberarm (wie bei der Platte).</summary>
    private static void UpperArmForm(Builder b, float r, int side, ArmorForm form, ToolMaterial m)
    {
        r += 0.005f; // sonst läge sie mit der Kette an der Schulter in einer Ebene
        var hull = new Hull(-r, r, r - 0.002f, r - 0.002f);
        var faces = Outward(side);
        switch (form)
        {
            case ArmorForm.Scale:
                b.Mid(r, -0.268f, -0.028f, -(r - 0.002f), r - 0.002f, Gaps(m), FormGrain(m));
                for (int row = 0; row < 3; row++) Scales(b, hull, faces, m, -0.292f + row * 0.088f, 0.088f, 0.1f, row, false);
                break;
            case ArmorForm.Lamellar:
                b.Mid(r, -0.292f, -0.028f, -(r - 0.002f), r - 0.002f, Gaps(m), FormGrain(m));
                for (int row = 0; row < 2; row++) Lamellae(b, hull, faces, m, -0.29f + row * 0.132f, 0.125f, 0.072f);
                break;
            default:
            {
                var (trim, grain) = Edging(m);
                b.Mid(r, -0.292f, -0.028f, -(r - 0.002f), r - 0.002f, DyedCloth);
                b.Mid(r + 0.005f, -0.294f, -0.27f, -(r + 0.003f), r + 0.003f, trim, grain);
                foreach (float y in new[] { -0.225f, -0.135f }) RivetRow(b, hull, FrontOuter(side), m, y, 0.1f);
                break;
            }
        }
    }

    /// <summary><paramref name="r"/> ist die halbe Breite der Außenschicht um den Unterarm (wie bei der Platte).</summary>
    private static void ForearmForm(Builder b, float r, int side, ArmorForm form, ToolMaterial m)
    {
        r += 0.005f; // und nicht mit der Kette des Oberarms
        var hull = new Hull(-r, r, r + 0.002f, r - 0.008f);
        var faces = Outward(side);
        switch (form)
        {
            case ArmorForm.Scale:
                b.Mid(r, -0.462f, -0.3f, -(r + 0.002f), r - 0.008f, Gaps(m), FormGrain(m));
                for (int row = 0; row < 3; row++) Scales(b, hull, faces, m, -0.486f + row * 0.059f, 0.059f, 0.1f, row, false);
                break;
            case ArmorForm.Lamellar:
                b.Mid(r, -0.486f, -0.296f, -(r + 0.002f), r - 0.008f, Gaps(m), FormGrain(m));
                Lamellae(b, hull, faces, m, -0.484f, 0.087f, 0.072f);
                Lamellae(b, hull, faces, m, -0.39f, 0.087f, 0.072f);
                break;
            default:
            {
                var (trim, grain) = Edging(m);
                b.Mid(r, -0.488f, -0.296f, -(r + 0.002f), r - 0.008f, DyedCloth);
                foreach (float y in new[] { -0.492f, -0.325f }) b.Mid(r + 0.005f, y, y + 0.024f, -(r + 0.007f), r - 0.003f, trim, grain);
                foreach (float y in new[] { -0.44f, -0.37f }) RivetRow(b, hull, FrontOuter(side), m, y, 0.1f);
                break;
            }
        }
    }

    // ---------------- der Arm in der Ich-Sicht ----------------

    /// <summary>Ein Plättchen, eine Fuge oder ein Niet neben der Armachse: Breite, Höhe, Abstand nach außen und nach oben (Armdicken).</summary>
    private static ArmRing Bit(float width, float height, float x, float y, float from, float to, Color color, float grain) =>
        new(width, from, to, color, grain, FigurePattern.None, height, x, y);

    /// <summary>Die Schulterkappe in der Ich-Sicht: ein weiter Ring, bei Schuppen und Lamellen mit hellem Rand.</summary>
    private static void ArmCap(List<ArmRing> rings, ArmorForm form, ToolMaterial m, float width, float to)
    {
        var (trim, trimGrain) = Edging(m);
        switch (form)
        {
            case ArmorForm.Brigandine:
                rings.Add(new ArmRing(width, 0, to, DyedCloth));
                rings.Add(new ArmRing(width + 0.04f, to - 0.016f, to + 0.003f, trim, trimGrain));
                break;
            case ArmorForm.Lamellar:
                rings.Add(new ArmRing(width, 0, to, FormColor(m), FormGrain(m)));
                rings.Add(new ArmRing(width + 0.04f, to * 0.45f, to * 0.45f + 0.014f, Lacing(m), 0.4f));
                break;
            default:
                rings.Add(new ArmRing(width, 0, to, FormColor(m), FormGrain(m)));
                rings.Add(new ArmRing(width + 0.04f, to - 0.02f, to + 0.003f, FormColor(m).Lightened(0.14f), FormGrain(m)));
                break;
        }
    }

    /// <summary>
    /// Ein Stück Arm in der Ich-Sicht in einer der neuen Bauarten, von <paramref name="from"/> bis <paramref name="to"/> (Abstand von der
    /// Schulter), <paramref name="baseW"/> dick. Man sieht oben und an der Innenseite (die Faust ist rechts, nach innen = −x);
    /// mit <paramref name="rich"/> zeigt es auch dort Fugen, Plättchen und Niete.
    /// </summary>
    private static void ArmForm(List<ArmRing> rings, ArmorForm form, ToolMaterial m, float baseW, float from, float to, bool rich)
    {
        var c = FormColor(m);
        float grain = FormGrain(m), len = to - from;
        switch (form)
        {
            case ArmorForm.Scale:
            {
                int rows = System.Math.Max(2, (int)MathF.Round(len / 0.07f));
                float pitch = len / rows;
                for (int k = 0; k < rows; k++)
                {
                    // jede Reihe liegt über der nächsten zum Handgelenk hin, ihre Spitzen stehen davor
                    float s = from + k * pitch, e = s + pitch + (k < rows - 1 ? 0.01f : 0), w = baseW + 0.04f - k * 0.014f;
                    var body = k % 2 == 0 ? c : c.Darkened(0.07f);
                    rings.Add(new ArmRing(w, s, e, body, grain));
                    rings.Add(new ArmRing(w + 0.03f, e - 0.017f, e + 0.004f, c.Lightened(0.14f), grain));
                    if (!rich) continue;
                    // Fugen zwischen den Schuppen, oben und innen, in jeder zweiten Reihe versetzt
                    foreach (float u in k % 2 == 0 ? new[] { -0.3f, 0f, 0.3f } : new[] { -0.45f, -0.15f, 0.15f, 0.45f })
                    {
                        rings.Add(Bit(0.026f, 0.034f, u, w / 2, s + 0.004f, e - 0.019f, Gaps(m), 0.4f));
                        if (System.Math.Abs(u) < 0.4f) rings.Add(Bit(0.034f, 0.026f, -w / 2, u, s + 0.004f, e - 0.019f, Gaps(m), 0.4f));
                    }
                }
                break;
            }
            case ArmorForm.Lamellar:
            {
                float w = baseW - 0.02f, plate = w / 2 + 0.012f;
                rings.Add(new ArmRing(w, from, to, Gaps(m), grain));
                // lange Plättchen längs des Arms, oben und innen, die Schnüre quer darüber
                foreach (float u in new[] { -0.36f, 0f, 0.36f })
                {
                    rings.Add(Bit(0.3f, 0.07f, u, plate, from + 0.004f, to - 0.004f, c, grain));
                    rings.Add(Bit(0.07f, 0.3f, -plate, u, from + 0.004f, to - 0.004f, c, grain));
                }
                foreach (float f in new[] { 0.3f, 0.7f })
                {
                    float z = from + len * f;
                    rings.Add(new ArmRing(baseW + 0.1f, z, z + 0.012f, Lacing(m), 0.4f));
                }
                break;
            }
            default:
            {
                var (trim, trimGrain) = Edging(m);
                var head = c.Lightened(m.Style == ToolStyle.Forged ? 0.34f : 0.24f);
                rings.Add(new ArmRing(baseW - 0.01f, from, to, DyedCloth));
                rings.Add(new ArmRing(baseW + 0.03f, from - 0.002f, from + 0.018f, trim, trimGrain));
                rings.Add(new ArmRing(baseW + 0.03f, to - 0.018f, to + 0.002f, trim, trimGrain));
                if (!rich) break;
                float top = (baseW - 0.01f) / 2;
                foreach (float f in new[] { 0.36f, 0.68f })
                {
                    float z = from + len * f;
                    foreach (float u in new[] { -0.34f, 0f, 0.34f })
                        rings.Add(Bit(0.1f, 0.06f, u, top, z, z + 0.016f, head, 0));
                    foreach (float u in new[] { -0.2f, 0.2f })
                        rings.Add(Bit(0.06f, 0.1f, -top, u, z, z + 0.016f, head, 0));
                }
                break;
            }
        }
    }

    // ---------------- Beine ----------------

    private static void ThighForm(Builder b, Frame f, int side, float t, ArmorForm form, ToolMaterial m)
    {
        float w = f.Thigh + t, d = f.ThighDeep + t;
        var hull = LegHull(f, side, w, d);
        var faces = Outward(side);
        var (trim, grain) = form == ArmorForm.Brigandine ? Edging(m) : (Leather, 0.6f);
        var ground = form == ArmorForm.Brigandine ? DyedCloth : Gaps(m);
        Limb(b, f, side, w, form == ArmorForm.Scale ? 0.466f : 0.442f, 0.776f, -d, d, ground, form == ArmorForm.Brigandine ? 1 : FormGrain(m));
        switch (form)
        {
            case ArmorForm.Scale:
                for (int row = 0; row < 3; row++) Scales(b, hull, faces, m, 0.442f + row * 0.08f, 0.08f, 0.1f, row, false);
                Inner(b, hull, side, 0.47f, 0.77f, m);
                break;
            case ArmorForm.Lamellar:
                for (int row = 0; row < 2; row++) Lamellae(b, hull, faces, m, 0.446f + row * 0.128f, 0.122f, 0.072f);
                Inner(b, hull, side, 0.45f, 0.77f, m);
                break;
            default:
                foreach (float y in new[] { 0.5f, 0.6f }) RivetRow(b, hull, FrontOuter(side), m, y, 0.1f);
                Limb(b, f, side, w + 0.005f, 0.44f, 0.464f, -(d + 0.005f), d + 0.005f, trim, grain);
                break;
        }
        // breiter Riemen oben, darunter verschwindet er unter dem Saum von Hemd und Rumpfstück
        Limb(b, f, side, w + 0.004f, 0.706f, 0.774f, -(d + 0.004f), d + 0.004f, Leather, 0.6f);
    }

    private static void KneeForm(Builder b, Frame f, int side, float t, ArmorForm form, ToolMaterial m)
    {
        float w = f.Thigh * 0.7f, sw = f.Thigh - 0.011f, sd = f.ThighDeep - 0.012f;
        float front = sd + t + 0.028f; // vor dem Schurz darüber
        float x = side * f.HipX;
        var hull = new Hull(x - w, x + w, front, front);
        Wall[] face = [Wall.Front];
        var ground = form == ArmorForm.Brigandine ? DyedCloth : Gaps(m);
        Limb(b, f, side, w, 0.358f, 0.466f, -front, -(sd + t - 0.012f), ground, form == ArmorForm.Brigandine ? 1 : FormGrain(m));
        Limb(b, f, side, sw + t + 0.02f, 0.39f, 0.42f, -(sd + t + 0.02f), sd + t + 0.02f, Leather, 0.6f);
        switch (form)
        {
            case ArmorForm.Scale:
                for (int row = 0; row < 2; row++) Scales(b, hull, face, m, 0.346f + row * 0.058f, 0.058f, 0.058f, row);
                break;
            case ArmorForm.Lamellar:
                Lamellae(b, hull, face, m, 0.362f, 0.106f, 0.052f);
                break;
            default:
            {
                var c = FormColor(m);
                b.Box(x - 0.033f, x + 0.033f, 0.38f, 0.446f, -(front + 0.016f), -front + 0.004f, c, FormGrain(m)); // Buckel
                b.Box(x - 0.015f, x + 0.015f, 0.398f, 0.428f, -(front + 0.028f), -front, c.Lightened(0.24f), 0.2f);
                Rivets(b, hull, Wall.Front, m, x - w + 0.023f, 0.444f);
                Rivets(b, hull, Wall.Front, m, x + w - 0.023f, 0.444f);
                break;
            }
        }
    }

    private static void ShinForm(Builder b, Frame f, int side, float t, ArmorForm form, ToolMaterial m)
    {
        float w = f.Thigh - 0.011f + t + 0.013f, d = f.ThighDeep - 0.012f + t + 0.013f; // vor dem Kniestück und dem Schenkel der Kette
        var hull = LegHull(f, side, w, d);
        var faces = Outward(side);
        switch (form)
        {
            case ArmorForm.Scale:
                Limb(b, f, side, w, 0.118f, 0.4f, -d, d, Gaps(m), FormGrain(m));
                for (int row = 0; row < 4; row++) Scales(b, hull, faces, m, 0.094f + row * 0.07f, 0.07f, 0.1f, row, false);
                Inner(b, hull, side, 0.1f, 0.396f, m);
                break;
            case ArmorForm.Lamellar:
                Limb(b, f, side, w, 0.096f, 0.4f, -d, d, Gaps(m), FormGrain(m));
                for (int row = 0; row < 2; row++) Lamellae(b, hull, faces, m, 0.098f + row * 0.144f, 0.14f, 0.072f);
                Inner(b, hull, side, 0.1f, 0.396f, m);
                break;
            default:
            {
                var (trim, grain) = Edging(m);
                Limb(b, f, side, w, 0.096f, 0.4f, -d, d, DyedCloth);
                Limb(b, f, side, w + 0.005f, 0.09f, 0.118f, -(d + 0.005f), d + 0.005f, trim, grain);
                foreach (float y in new[] { 0.16f, 0.255f, 0.34f }) RivetRow(b, hull, FrontOuter(side), m, y, 0.1f);
                Limb(b, f, side, w + 0.004f, 0.194f, 0.214f, -(d + 0.004f), d + 0.004f, Leather, 0.6f);
                break;
            }
        }
    }
}
