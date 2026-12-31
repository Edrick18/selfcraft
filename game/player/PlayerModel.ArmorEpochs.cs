using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Core.Items;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Die drei späten Rüstungen an der Figur (Paket Epochs, <c>ArmorParts.Epochs.cs</c>), dieselben Formen wie ihre Körper in <c>Models.EpochArmor.cs</c>:
/// Industrie mit feldgrau lackierten Blechen auf Drillich, blank gestoßenen Kanten und Gurten; Strom mit Haube, Schürze und Stulpen aus rauem Spaltleder mit
/// gelber Naht; Moderne mit Plattenträger, Taschen, Schlaufenband und Schalen aus Kunststoff.
/// </summary>
internal static partial class PlayerShapes
{
    private static readonly Color FieldPaint = new(0.376f, 0.408f, 0.337f), FieldEdge = new(0.45f, 0.475f, 0.52f), FieldCloth = new(0.463f, 0.455f, 0.361f), Webbing = new(0.478f, 0.408f, 0.29f),
        SplitHide = new(0.596f, 0.376f, 0.227f), SplitWelt = new(0.384f, 0.235f, 0.157f), Kevlar = new(0.878f, 0.737f, 0.33f), FiberMask = new(0.157f, 0.165f, 0.188f),
        Polymer = new(0.306f, 0.322f, 0.314f), Cordura = new(0.44f, 0.424f, 0.345f), CorduraDark = new(0.227f, 0.235f, 0.227f), Fastener = new(0.157f, 0.165f, 0.165f),
        Bolt = new(0.588f, 0.588f, 0.557f), ArcGlass = new(0.09f, 0.2f, 0.13f), SafetyOrange = new(0.92f, 0.45f, 0.13f), ClearPane = new(0.62f, 0.76f, 0.74f);

    // ---------------- Kopf ----------------

    /// <summary>Helm oder Haube; zurück kommt die Kuppe für eine Helmzier.</summary>
    private static Ring[] LateHelmet(Builder b, Frame f, ArmorStuff stuff, float over)
    {
        if (ArmorParts.IsSecond(stuff)) return SecondHelmet(b, f, stuff, over); // PlayerModel.ArmorLate.cs
        const FigurePattern none = FigurePattern.None;
        if (stuff == ArmorStuff.ManganeseSteel) // Stahlhelm: hohe Glocke, kurzer Schirm, seitlich und hinten tief und ausgestellt
        {
            var crown = Dome(Hug(1.752f, 0.2165f, 0.208f, 0.2145f), 1.956f, 2.5f);
            b.Round(FieldPaint, 0.9f, none, crown);
            var wall = Hug(0, 0.2175f, 0.209f, 0.2155f);
            float ear = wall.SideAt(-0.075f);
            b.Wrap(ear, 16 - ear, 0, 0.05f, FieldPaint, 0.9f, none, wall.Grow(0.027f).AtHeight(1.617f), wall.Grow(0.012f).AtHeight(1.65f), wall.Grow(0.002f).AtHeight(1.7f), wall.AtHeight(1.756f));
            b.Wrap(ear + 0.03f, 16 - ear - 0.03f, 0.002f, 0.05f, FieldEdge, 0.4f, none, wall.Grow(0.0305f).AtHeight(1.608f), wall.Grow(0.028f).AtHeight(1.62f));
            b.Wrap(-ear - 0.02f, ear + 0.02f, 0, 0.045f, FieldPaint, 0.9f, none, wall.Grow(0.034f).AtHeight(1.714f), wall.Grow(0.016f).AtHeight(1.732f), wall.Grow(0.001f).AtHeight(1.757f));
            b.Wrap(-ear, ear, 0.0015f, 0.045f, FieldEdge, 0.4f, none, wall.Grow(0.0375f).AtHeight(1.705f), wall.Grow(0.035f).AtHeight(1.7165f));
            var rivets = wall.Grow(0.002f).AtHeight(1.79f);
            foreach (float u in Spread(rivets, 6)) b.Knob(rivets, u, 0.011f, 0.02f, 0.005f, Bolt);
            b.Both(0.206f, 0.24f, 1.8f, 1.824f, -0.012f, 0.012f, FieldPaint, 0.9f); // Lüftungsbolzen
            b.Both(0.236f, 0.2435f, 1.805f, 1.819f, -0.007f, 0.007f, FieldEdge, 0.4f);
            ChinStrap(b, Webbing, 1.65f);
            b.Both(0.192f, 0.2f, 1.535f, 1.56f, -0.03f, -0.002f, Bolt, 0.3f); // Schieber
            return crown;
        }
        if (stuff == ArmorStuff.SplitLeather) // Schweißerhaube: Kopf, Hals und Kragen aus Spaltleder, das Gesicht frei
        {
            const FigurePattern hide = FigurePattern.Leather;
            var crown = Dome(Hug(1.766f, 0.2125f, 0.2035f, 0.2105f), 1.935f, 2.3f);
            b.Round(SplitHide, 1, hide, crown);
            Ridge(b, crown, 0.009f, 0.0045f, Kevlar, 0.3f, false, FigurePattern.Stitch);
            Ridge(b, crown, 0.0085f, 0.0038f, Kevlar, 0.3f, true, FigurePattern.Stitch);
            var wall = Hug(0, 0.2135f, 0.2f, 0.2115f);
            float ear = wall.SideAt(-0.09f);
            b.Wrap(ear, 16 - ear, 0, 0.045f, Tone(2, SplitHide), 1, hide, wall.Grow(0.008f).AtHeight(1.472f), wall.AtHeight(1.55f), wall.AtHeight(1.77f));
            b.Wraps(ear - 0.09f, ear + 0.06f, 0.003f, 0.03f, Kevlar.Darkened(0.12f), 0.5f, none, wall.Grow(0.006f).AtHeight(1.482f), wall.AtHeight(1.55f), wall.AtHeight(1.762f)); // gesäumter Ausschnitt
            var brow = Hug(0, 0.2165f, 0.2095f, 0.2145f);
            b.Round(SplitWelt, 0.8f, hide, brow.AtHeight(1.748f), brow.AtHeight(1.782f));
            var stitches = brow.AtHeight(1.7645f);
            foreach (float u in Spread(stitches, 34)) b.Rib(u, 0.009f, 0.002f, 0.004f, Kevlar, 0.2f, none, stitches.AtHeight(1.7615f), stitches.AtHeight(1.7675f));
            b.Both(0.212f, 0.2275f, 1.703f, 1.735f, -0.016f, 0.016f, Bolt, 0.3f); // Drehnieten für den Schild
            b.On(Bone.Body, Vector3.Zero);
            float wide = f.Yoke - 0.03f + over, deep = f.ChestDeep - 0.012f + over + 0.014f;
            b.Mid(wide, 1.424f, 1.488f, 0.02f, deep + 0.004f, SplitHide, 1, hide);
            b.Both(f.Neck + 0.004f, wide + 0.004f, 1.428f, 1.484f, -deep, 0.034f, SplitHide, 1, hide);
            b.Both(f.Neck + 0.004f, wide + 0.007f, 1.421f, 1.4315f, -(deep + 0.004f), deep + 0.008f, Kevlar, 0.4f, FigurePattern.Stitch);
            return crown;
        }
        // Gefechtshelm: Schale ohne Schirm, über den Ohren hochgeschnitten; Schienen, Halter, Klettfelder, Gehörschutz
        var bowl = Dome(Hug(1.772f, 0.2185f, 0.21f, 0.2165f), 1.952f, 2.35f);
        b.Round(Polymer, 0.7f, none, bowl);
        var side = Hug(0, 0.2195f, 0.211f, 0.2175f);
        b.Round(Fastener, 0.5f, none, side.Grow(0.002f).AtHeight(1.7575f), side.Grow(0.002f).AtHeight(1.7695f)); // Gummikante
        b.Wrap(4.7f, 11.3f, 0, 0.05f, Polymer, 0.7f, none, side.Grow(0.006f).AtHeight(1.622f), side.AtHeight(1.67f), side.AtHeight(1.776f));
        b.Wrap(4.68f, 11.32f, 0.002f, 0.05f, Fastener, 0.5f, none, side.Grow(0.008f).AtHeight(1.613f), side.Grow(0.006f).AtHeight(1.625f));
        b.Both(0.212f, 0.233f, 1.792f, 1.82f, -0.115f, 0.1f, CorduraDark, 0.4f); // Schienen
        b.Both(0.23f, 0.2375f, 1.8015f, 1.8105f, -0.105f, 0.09f, Fastener, 0.2f);
        b.Mid(0.036f, 1.802f, 1.876f, -0.225f, -0.17f, CorduraDark, 0.4f); // Halter vorn
        b.Mid(0.019f, 1.82f, 1.858f, -0.232f, -0.2f, Bolt.Darkened(0.3f), 0.3f);
        foreach (float x in new[] { -0.085f, 0.085f }) b.Box(x - 0.03f, x + 0.03f, 1.93f, 1.9445f, -0.07f, 0.075f, Fastener, 1.6f); // Klettfelder oben
        b.Mid(0.07f, 1.85f, 1.902f, 0.15f, 0.2125f, Fastener, 1.6f);
        b.Both(0.186f, 0.219f, 1.583f, 1.717f, -0.056f, 0.056f, Fastener, 0.6f); // Gehörschutz
        b.Both(0.215f, 0.242f, 1.6f, 1.7f, -0.045f, 0.045f, Polymer, 0.6f);
        b.Both(0.24f, 0.2455f, 1.632f, 1.668f, -0.018f, 0.018f, SafetyOrange.Darkened(0.25f), 0.3f);
        b.Side(-1, 0.19f, 0.2f, 1.53f, 1.545f, -0.2f, -0.03f, Fastener, 0.3f); // Mikrofonbügel links
        b.Box(-0.2f, -0.1f, 1.529f, 1.543f, -0.224f, -0.206f, Fastener, 0.3f);
        b.Box(-0.112f, -0.07f, 1.522f, 1.55f, -0.232f, -0.208f, CorduraDark, 0.8f);
        ChinStrap(b, Cordura, 1.6f);
        return bowl;
    }

    /// <summary>Kinnriemen von <paramref name="top"/> an den Schläfen bis unter das Kinn.</summary>
    private static void ChinStrap(Builder b, Color color, float top)
    {
        b.Both(0.187f, 0.1955f, 1.474f, top, -0.026f, -0.004f, color, 0.8f);
        b.Mid(0.191f, 1.4625f, 1.4745f, -0.03f, 0.001f, color.Darkened(0.06f), 0.8f);
    }

    /// <summary>Splitterbrille, Schweißschild oder Klarsichtvisier vor dem Gesicht.</summary>
    private static void LateFace(Builder b, ArmorStuff stuff)
    {
        const FigurePattern none = FigurePattern.None;
        switch (stuff)
        {
            case ArmorStuff.ManganeseSteel: // zwei runde Gläser in Blechfassung, Lederrand, Gummiband
            {
                foreach (int s in new[] { -1, 1 })
                {
                    float x = s * 0.083f;
                    b.Box(x - 0.072f, x + 0.072f, 1.612f, 1.71f, -0.206f, -0.174f, Leather.Lightened(0.08f), 0.7f, FigurePattern.Leather);
                    b.Box(x - 0.056f, x + 0.056f, 1.62f, 1.702f, -0.219f, -0.2f, FieldEdge, 0.4f);
                    b.Box(x - 0.062f, x + 0.062f, 1.633f, 1.689f, -0.2175f, -0.2f, FieldEdge, 0.4f);
                    b.Box(x - 0.043f, x + 0.043f, 1.633f, 1.689f, -0.2215f, -0.21f, ClearPane, 0.1f);
                    b.Box(x - s * 0.02f - 0.008f, x - s * 0.02f + 0.008f, 1.656f, 1.683f, -0.2235f, -0.215f, ClearPane.Lightened(0.55f), 0); // Glanz
                }
                b.Mid(0.03f, 1.655f, 1.673f, -0.213f, -0.18f, FieldEdge.Darkened(0.2f), 0.4f);
                b.Both(0.15f, 0.1955f, 1.645f, 1.675f, -0.193f, 0.1f, Webbing.Darkened(0.35f), 0.8f);
                break;
            }
            case ArmorStuff.SplitLeather: // gewölbter schwarzer Schild bis unter das Kinn, darin das Fenster im Rahmen
            {
                var face = new Ring(0, 0.222f, 0.25f, 0.06f, 0.075f, 0.02f);
                float end = 2.72f;
                b.Wrap(-end, end, 0, 0.022f, FiberMask, 0.8f, none, face.Grow(-0.03f).AtHeight(1.412f), face.Grow(-0.006f).AtHeight(1.47f), face.AtHeight(1.56f), face.AtHeight(1.75f), face.Grow(-0.012f).AtHeight(1.79f));
                b.Wrap(-end, end, 0.0035f, 0.02f, FiberMask.Lightened(0.14f), 0.5f, none, face.Grow(-0.012f).AtHeight(1.779f), face.Grow(-0.013f).AtHeight(1.796f)); // Bördel
                Panel(b, face, 0, 0.112f, 1.612f, 1.727f, 0.007f, FiberMask.Lightened(0.2f), 0.3f);
                Panel(b, face, 0, 0.094f, 1.628f, 1.711f, 0.0105f, ArcGlass, 0.1f);
                b.Box(-0.075f, -0.028f, 1.69f, 1.6985f, -0.264f, -0.2575f, ArcGlass.Lightened(0.4f), 0);
                foreach (float y in new[] { 1.619f, 1.72f }) foreach (float x in new[] { -0.1f, 0.1f }) b.Box(x - 0.006f, x + 0.006f, y - 0.005f, y + 0.005f, -0.264f, -0.25f, Bolt, 0.3f);
                Panel(b, face, 0, 0.012f, 1.478f, 1.6f, 0.004f, FiberMask.Lightened(0.1f), 0.5f); // Sicke
                b.Both(0.209f, 0.2345f, 1.7f, 1.738f, -0.075f, 0.018f, FiberMask.Lightened(0.1f), 0.5f); // Bügel zum Gelenk
                b.Both(0.226f, 0.242f, 1.706f, 1.732f, -0.013f, 0.013f, Bolt, 0.3f);
                break;
            }
            default: // klare gewölbte Scheibe, oben am Helm, unten mit Kante
            {
                var face = new Ring(0, 0.226f, 0.249f, 0.04f, 0.09f, 0.02f);
                float end = 2.7f;
                b.Wrap(-end, end, 0.002f, 0.014f, Fastener, 0.5f, none, face.AtHeight(1.7505f), face.AtHeight(1.779f));
                b.Wrap(-end, end, 0.001f, 0.007f, ClearPane.Darkened(0.35f), 0.2f, none, face.Grow(-0.0065f).AtHeight(1.528f), face.Grow(-0.006f).AtHeight(1.537f));
                b.Wraps(end - 0.09f, end, 0.001f, 0.007f, ClearPane.Darkened(0.35f), 0.2f, none, face.Grow(-0.006f).AtHeight(1.535f), face.AtHeight(1.752f));
                Panel(b, face, 0.07f, 0.092f, 1.64f, 1.735f, 0.0012f, ClearPane.Lightened(0.6f), 0, 0.002f); // Spiegelung
                b.Both(0.214f, 0.2385f, 1.744f, 1.786f, -0.05f, 0.012f, CorduraDark, 0.5f);
                b.Both(0.236f, 0.2445f, 1.754f, 1.776f, -0.016f, 0.006f, Bolt, 0.3f);
                break;
            }
        }
    }

    // ---------------- Rumpf ----------------

    /// <summary>Ein Stück vorn oder hinten: <paramref name="way"/> −1 vorn, 1 hinten; <paramref name="near"/> bis <paramref name="far"/> von der Körpermitte aus.</summary>
    private static void Face(Builder b, int way, float x0, float x1, float y0, float y1, float near, float far, Color color, float grain = 1, FigurePattern pattern = FigurePattern.None) =>
        b.Box(x0, x1, y0, y1, way > 0 ? near : -far, way > 0 ? far : -near, color, grain, pattern);

    private static void LateTorso(Builder b, Frame f, float g, ArmorStuff stuff, bool shortHem)
    {
        if (ArmorParts.IsSecond(stuff)) { SecondTorso(b, f, g, stuff, shortHem); return; }
        b.On(Bone.Body, Vector3.Zero);
        float chest = f.ChestDeep + g, waist = f.WaistDeep + g, yoke = f.ChestDeep - 0.012f + g, w = f.Chest + g;
        switch (stuff)
        {
            case ArmorStuff.ManganeseSteel: // Splitterweste: Drillich, darauf vorn und hinten geschuppte Schienen, Träger, Koppel, Schurzbleche
            {
                Shell(b, f, g, 0.9f, FieldCloth, 1);
                foreach (int way in new[] { -1, 1 })
                {
                    for (int i = 0; i < 4; i++)
                    {
                        float y = 1.262f - i * 0.088f, lift = 0.03f - i * 0.006f, half = w - 0.024f - i * 0.013f, at = (y < 1.09f ? MathF.Max(waist, chest - 0.012f) : chest) + lift;
                        Face(b, way, -half, half, y, y + 0.104f, waist - 0.02f, at, FieldPaint, 0.9f);
                        Face(b, way, -(half + 0.002f), half + 0.002f, y - 0.004f, y + 0.009f, waist - 0.02f, at + 0.0045f, FieldEdge, 0.4f);
                        foreach (int s in new[] { -1, 1 }) Face(b, way, s * (half - 0.03f) - 0.008f, s * (half - 0.03f) + 0.008f, y + 0.052f, y + 0.068f, at - 0.01f, at + 0.005f, Bolt, 0.3f);
                    }
                    foreach (int s in new[] { -1, 1 }) // Träger mit Haken
                    {
                        float x = s * f.Chest * 0.5f;
                        Face(b, way, x - 0.024f, x + 0.024f, 1.345f, 1.455f + g, yoke - 0.02f, chest + 0.02f, Webbing, 0.9f);
                        Face(b, way, x - 0.029f, x + 0.029f, 1.345f, 1.37f, chest, chest + 0.04f, Bolt, 0.4f);
                    }
                }
                foreach (int s in new[] { -1, 1 })
                {
                    float x = s * f.Chest * 0.5f;
                    b.Box(x - 0.024f, x + 0.024f, 1.448f + g, 1.4575f + g, -(chest + 0.02f), chest + 0.02f, Webbing, 0.9f);
                }
                b.Mid(f.Neck + 0.036f, 1.44f, 1.482f, -(f.Neck + 0.022f), f.Neck + 0.032f, FieldCloth.Darkened(0.12f), 1);
                float hip = MathF.Max(f.Hip + g, f.Waist + g) + 0.01f, deep = MathF.Max(f.HipDeep + g, waist) + 0.01f;
                b.Mid(hip, 0.886f, 0.935f, -deep, deep, Webbing, 0.9f);
                b.Mid(0.034f, 0.882f, 0.939f, -(deep + 0.009f), -deep, Bolt, 0.4f);
                b.Mid(0.02f, 0.893f, 0.928f, -(deep + 0.012f), -deep, FieldPaint, 0.6f);
                if (shortHem) break;
                for (int side = -1; side <= 1; side += 2)
                {
                    OnSkirt(b, f, side);
                    float d = f.HipDeep + g + 0.012f + (side > 0 ? 0.002f : 0);
                    foreach (int way in new[] { -1, 1 })
                    {
                        float a = side * 0.008f, c = side * (f.Hip + g - 0.012f), x0 = MathF.Min(a, c), x1 = MathF.Max(a, c);
                        Face(b, way, x0, x1, 0.735f, 0.89f, d - 0.03f, d, FieldPaint, 0.9f);
                        Face(b, way, x0 - 0.002f, x1 + 0.002f, 0.729f, 0.742f, d - 0.03f, d + 0.005f, FieldEdge, 0.4f);
                    }
                    b.Side(side, f.Hip + g - 0.02f, f.Hip + g + 0.008f, 0.745f, 0.888f, -(d - 0.045f), d - 0.045f, FieldCloth, 1);
                }
                break;
            }
            case ArmorStuff.SplitLeather: // Schürze mit Latz; Nackenriemen, hinten über Kreuz und gebunden
            {
                const FigurePattern hide = FigurePattern.Leather;
                float bib = f.Chest * 0.62f, front = chest + 0.004f, full = f.Waist + g + 0.012f, low = f.HipDeep + g + 0.012f;
                Face(b, -1, -bib, bib, 1.105f, 1.36f, chest - 0.02f, front + 0.008f, SplitHide, 1, hide);
                Face(b, -1, -(bib + 0.003f), bib + 0.003f, 1.348f, 1.366f, chest - 0.02f, front + 0.012f, Kevlar, 0.4f, FigurePattern.Stitch);
                foreach (int s in new[] { -1, 1 })
                    Face(b, -1, MathF.Min(s * (bib + 0.002f), s * (bib - 0.012f)), MathF.Max(s * (bib + 0.002f), s * (bib - 0.012f)), 1.12f, 1.352f, chest - 0.02f, front + 0.011f, SplitWelt, 0.6f, FigurePattern.Stitch);
                // breite Bahn um die Taille bis an die Seiten
                b.Mid(w + 0.004f, 0.905f, 1.115f, -(MathF.Max(chest, waist) + 0.01f), 0.03f, Tone(1, SplitHide), 1, hide);
                b.Mid(full + 0.03f, 0.985f, 1.012f, -(MathF.Max(chest, waist) + 0.014f), MathF.Max(chest, waist) + 0.004f, SplitWelt, 0.6f, hide); // Bindegurt
                b.Mid(0.026f, 0.98f, 1.017f, MathF.Max(chest, waist), MathF.Max(chest, waist) + 0.019f, SplitWelt.Lightened(0.08f), 0.6f); // Knoten
                foreach (int s in new[] { -1, 1 }) Face(b, 1, s * 0.02f - 0.008f, s * 0.02f + 0.008f, 0.86f, 0.985f, chest, chest + 0.012f, SplitWelt, 0.6f);
                // Nackenriemen und die Bänder auf dem Rücken, in Stufen über Kreuz
                foreach (int s in new[] { -1, 1 })
                {
                    float x = s * (bib - 0.03f);
                    Face(b, -1, x - 0.016f, x + 0.016f, 1.34f, 1.458f + g * 0.7f, yoke - 0.02f, front + 0.015f, Webbing, 0.9f);
                    Face(b, -1, x - 0.02f, x + 0.02f, 1.335f, 1.36f, front, front + 0.022f, Bolt, 0.4f);
                    b.Box(x - 0.016f, x + 0.016f, 1.45f + g * 0.7f, 1.46f + g * 0.7f, -(front + 0.012f), yoke + 0.012f, Webbing, 0.9f);
                    for (int i = 0; i < 9; i++)
                    {
                        float t = i / 8f, bx = Mathf.Lerp(x, -x * 1.35f, t), y = Mathf.Lerp(1.425f, 1.035f, t);
                        Face(b, 1, bx - 0.019f, bx + 0.019f, y - 0.029f, y + 0.029f, waist - 0.01f, (y > 1.37f ? yoke : chest) + 0.007f + (s > 0 ? 0.004f : 0), Webbing, 0.9f);
                    }
                }
                // Brusttasche mit Kreide
                Face(b, -1, -0.075f, 0.075f, 1.165f, 1.268f, front, front + 0.016f, Tone(2, SplitHide), 1, hide);
                Face(b, -1, -0.078f, 0.078f, 1.252f, 1.27f, front, front + 0.0195f, Kevlar, 0.4f, FigurePattern.Stitch);
                Face(b, -1, 0.03f, 0.045f, 1.25f, 1.302f, front + 0.004f, front + 0.013f, new Color(0.92f, 0.91f, 0.86f), 0.3f);
                Face(b, -1, 0.052f, 0.06f, 1.25f, 1.288f, front + 0.004f, front + 0.012f, SafetyOrange, 0.3f);
                for (int side = -1; side <= 1; side += 2) // der Schoß geht mit den Beinen
                {
                    OnSkirt(b, f, side);
                    float d = low + (side > 0 ? 0.002f : 0), a = side * -0.004f, c = side * (f.Hip + g + 0.004f), x0 = MathF.Min(a, c), x1 = MathF.Max(a, c), end = shortHem ? 0.66f : 0.5f;
                    b.Box(x0, x1, end, 0.918f, -d, -(d - 0.02f), Tone(side > 0 ? 0 : 2, SplitHide), 1, hide);
                    b.Side(side, f.Hip + g - 0.012f, f.Hip + g + 0.008f, end + 0.02f, 0.916f, -(d - 0.004f), -0.02f, Tone(1, SplitHide), 1, hide);
                    b.Box(x0, x1, end - 0.006f, end + 0.012f, -(d + 0.004f), -(d - 0.022f), Kevlar, 0.4f, FigurePattern.Stitch);
                    float seam = side * (f.Hip + g - 0.006f);
                    b.Box(seam - 0.007f, seam + 0.007f, end, 0.916f, -(d + 0.003f), -(d - 0.01f), SplitWelt, 0.6f, FigurePattern.Stitch);
                }
                break;
            }
            default: // Plattenträger: zwei Plattentaschen, Gurt um die Seiten, Schlaufenband, drei Magazintaschen, Funkgerät
            {
                float plate = f.Chest * 0.78f, bag = chest + 0.032f;
                b.Mid(w + 0.004f, 1.0f, 1.165f, -(MathF.Max(chest, waist) + 0.004f), MathF.Max(chest, waist) + 0.004f, CorduraDark, 1); // Seitengurt
                foreach (float y in new[] { 1.03f, 1.082f, 1.134f }) b.Both(w, w + 0.009f, y - 0.011f, y + 0.011f, -0.085f, 0.085f, Cordura.Darkened(0.1f), 0.9f);
                foreach (int way in new[] { -1, 1 })
                {
                    Face(b, way, -plate, plate, 0.985f, 1.3f, waist - 0.02f, bag, Cordura, 1);
                    Face(b, way, -(plate - 0.045f), plate - 0.045f, 1.295f, 1.375f, waist, bag - 0.002f, Cordura, 1);
                    Face(b, way, -(plate - 0.02f), plate - 0.02f, 1.297f, 1.337f, waist, bag - 0.004f, Cordura, 1); // Schrägen in zwei Stufen
                    Face(b, way, -(plate + 0.002f), plate + 0.002f, 0.981f, 0.994f, waist, bag + 0.003f, CorduraDark, 1);
                    for (int row = 0; row < 5; row++)
                    {
                        float y = 1.035f + row * 0.05f;
                        if (way < 0 && y < 1.15f) continue; // dort sitzen die Magazintaschen
                        Face(b, way, -(plate - 0.006f), plate - 0.006f, y - 0.0125f, y + 0.0125f, bag - 0.01f, bag + 0.0045f, Webbing.Lerp(Cordura, 0.45f), 0.9f);
                        for (int k = -2; k <= 2; k++) Face(b, way, k * plate * 0.38f - 0.0035f, k * plate * 0.38f + 0.0035f, y - 0.0145f, y + 0.0145f, bag - 0.01f, bag + 0.0065f, CorduraDark, 0.5f);
                    }
                    Face(b, way, -(plate - 0.075f), plate - 0.075f, 1.312f, 1.36f, bag - 0.01f, bag + 0.004f, Fastener, 1.6f); // Klettfeld
                    foreach (int s in new[] { -1, 1 }) // Schultergurte
                    {
                        float x = s * f.Chest * 0.5f;
                        Face(b, way, x - 0.04f, x + 0.04f, 1.335f, 1.455f + g, yoke - 0.02f, bag - 0.007f, Cordura, 1);
                    }
                }
                foreach (int s in new[] { -1, 1 })
                {
                    float x = s * f.Chest * 0.5f;
                    b.Box(x - 0.045f, x + 0.045f, 1.445f + g, 1.468f + g, -(bag - 0.012f), bag - 0.012f, CorduraDark, 1); // Schulterpolster
                    b.Box(x - 0.02f, x + 0.02f, 1.464f + g, 1.473f + g, -0.05f, 0.05f, Webbing.Lerp(Cordura, 0.45f), 0.9f);
                }
                for (int i = -1; i <= 1; i++) // Magazintaschen
                {
                    float x = i * plate * 0.66f, half = plate * 0.29f;
                    Face(b, -1, x - half, x + half, 0.985f + (i == 0 ? 0.003f : 0), 1.13f, bag - 0.01f, bag + 0.046f, Cordura.Lightened(0.05f), 1);
                    Face(b, -1, x - half - 0.003f, x + half + 0.003f, 1.095f, 1.145f, bag - 0.01f, bag + 0.05f, CorduraDark, 1);
                    Face(b, -1, x - 0.011f, x + 0.011f, 1.045f, 1.105f, bag, bag + 0.055f, Webbing.Lerp(Cordura, 0.3f), 0.9f);
                    foreach (int s in new[] { -1, 1 }) Face(b, -1, x + s * half * 0.45f - 0.012f, x + s * half * 0.45f + 0.012f, 1.13f, 1.163f, bag + 0.006f, bag + 0.036f, Fastener, 0.4f);
                }
                // Funkgerät links, Antenne; Bergegriff am Rücken
                float rx = -f.Chest * 0.68f;
                b.Box(rx - 0.034f, rx + 0.034f, 1.19f, 1.32f, -(bag + 0.04f), -(bag - 0.02f), CorduraDark, 1);
                b.Box(rx - 0.027f, rx + 0.027f, 1.31f, 1.345f, -(bag + 0.032f), -(bag - 0.012f), Fastener, 0.4f);
                b.Box(rx - 0.022f, rx - 0.012f, 1.34f, 1.53f, -(bag + 0.02f), -(bag + 0.01f), Fastener, 0.2f);
                b.Box(rx + 0.006f, rx + 0.02f, 1.34f, 1.36f, -(bag + 0.024f), -(bag + 0.008f), SafetyOrange, 0.2f);
                Face(b, 1, -0.05f, 0.05f, 1.4f, 1.415f, yoke, yoke + 0.03f, Webbing, 0.9f);
                foreach (int s in new[] { -1, 1 }) Face(b, 1, s * 0.05f - 0.009f, s * 0.05f + 0.009f, 1.355f, 1.415f, yoke, yoke + 0.027f, Webbing, 0.9f);
                break;
            }
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- Schultern und Arme ----------------

    /// <summary><paramref name="r"/> ist die Armbreite mit Kleidung.</summary>
    private static void LateShoulder(Builder b, float r, int side, ArmorStuff stuff)
    {
        if (ArmorParts.IsSecond(stuff)) { SecondShoulder(b, r, side, stuff); return; }
        switch (stuff)
        {
            case ArmorStuff.ManganeseSteel:
                for (int i = 0; i < 3; i++)
                {
                    float half = r + 0.03f + i * 0.008f, y = 0.03f - i * 0.056f;
                    b.Side(side, -(r * 0.6f), half, y, y + 0.07f, -half, half, FieldPaint, 0.9f);
                    b.Side(side, -(r * 0.6f), half + 0.004f, y - 0.004f, y + 0.007f, -(half + 0.004f), half + 0.004f, FieldEdge, 0.4f);
                }
                b.Side(side, -(r * 0.5f), r + 0.014f, 0.095f, 0.112f, -(r + 0.012f), r + 0.012f, FieldPaint, 0.9f);
                b.Side(side, -(r * 0.3f), r * 0.3f, 0.108f, 0.1175f, -(r + 0.036f), r + 0.036f, Webbing, 0.9f);
                foreach (int z in new[] { -1, 1 }) b.Side(side, r - 0.02f, r - 0.004f, 0.055f, 0.071f, MathF.Min(z * (r + 0.028f), z * (r + 0.038f)), MathF.Max(z * (r + 0.028f), z * (r + 0.038f)), Bolt, 0.3f);
                break;
            case ArmorStuff.SplitLeather: // halber Umhang mit gelber Naht oben entlang
            {
                float half = r + 0.022f;
                b.Side(side, -(r * 0.9f), half, -0.11f, 0.092f, -half, half, SplitHide, 1, FigurePattern.Leather);
                b.Side(side, -(r * 0.8f), r + 0.01f, 0.088f, 0.107f, -(r + 0.01f), r + 0.01f, Tone(1, SplitHide), 1, FigurePattern.Leather);
                b.Side(side, -(r * 0.9f), half + 0.004f, -0.118f, -0.1f, -(half + 0.004f), half + 0.004f, Kevlar, 0.4f, FigurePattern.Stitch);
                b.Side(side, -(r * 0.8f), half + 0.003f, 0.088f, 0.0945f, -0.007f, 0.007f, SplitWelt, 0.6f);
                b.Side(side, half - 0.004f, half + 0.004f, -0.1f, 0.09f, -0.007f, 0.007f, SplitWelt, 0.6f, FigurePattern.Stitch);
                break;
            }
            default: // Gewebe, darauf die Schale mit Klettfeld
            {
                float half = r + 0.024f;
                b.Mid(half, -0.12f, 0.06f, -half, half, Cordura, 1);
                b.Mid(half + 0.004f, -0.124f, -0.1f, -(half + 0.004f), half + 0.004f, CorduraDark, 1);
                b.Side(side, -(r * 0.5f), half + 0.014f, -0.045f, 0.085f, -(half + 0.01f), half + 0.01f, Polymer, 0.7f);
                b.Side(side, -(r * 0.4f), half - 0.006f, 0.08f, 0.107f, -(half - 0.012f), half - 0.012f, Polymer.Lightened(0.05f), 0.7f);
                b.Side(side, half + 0.01f, half + 0.018f, -0.012f, 0.045f, -0.035f, 0.035f, Fastener, 1.6f);
                b.Mid(half + 0.005f, -0.09f, -0.066f, -(half + 0.005f), half + 0.005f, Webbing.Lerp(Cordura, 0.45f), 0.9f);
                break;
            }
        }
    }

    /// <summary>Ober- (<paramref name="fore"/> falsch) oder Unterarm; <paramref name="r"/> ist die halbe Dicke.</summary>
    private static void LateSleeve(Builder b, float r, int side, ArmorStuff stuff, bool fore)
    {
        if (ArmorParts.IsSecond(stuff)) { SecondSleeve(b, r, side, stuff, fore); return; }
        float y0 = fore ? -0.53f : -0.292f, y1 = fore ? -0.268f : -0.055f, z = r - 0.002f;
        switch (stuff)
        {
            case ArmorStuff.ManganeseSteel: // Drillich mit drei Spangen
                if (fore) y0 = -0.505f;
                b.Mid(r, y0, y1, -z, z, FieldCloth, 1);
                float step = (y1 - y0 - 0.03f) / 3;
                for (int i = 0; i < 3; i++)
                {
                    float y = y0 + 0.012f + i * step;
                    b.Side(side, -(r * 0.35f), r + 0.011f, y, y + step - 0.012f, -(z + 0.011f), z + 0.011f, FieldPaint, 0.9f);
                    b.Side(side, -(r * 0.35f), r + 0.0145f, y - 0.003f, y + 0.007f, -(z + 0.0145f), z + 0.0145f, FieldEdge, 0.4f);
                    b.Side(side, r + 0.008f, r + 0.016f, y + 0.024f, y + 0.038f, -0.007f, 0.007f, Bolt, 0.3f);
                }
                b.Mid(r + 0.005f, y1 - 0.014f, y1 + 0.006f, -(z + 0.005f), z + 0.005f, Webbing, 0.9f);
                break;
            case ArmorStuff.SplitLeather: // Ärmel; unten die weite Stulpe mit gelber Naht
                b.Mid(r, y0, y1, -z, z, Tone(fore ? 0 : 2, SplitHide), 1, FigurePattern.Leather);
                b.Side(side, r - 0.003f, r + 0.0035f, y0, y1, -0.006f, 0.006f, SplitWelt, 0.6f, FigurePattern.Stitch);
                b.Mid(r + 0.0035f, y1 - 0.016f, y1 + 0.002f, -(z + 0.0035f), z + 0.0035f, SplitWelt, 0.7f, FigurePattern.Leather);
                if (!fore)
                {
                    b.Mid(r + 0.0035f, y0 - 0.002f, y0 + 0.014f, -(z + 0.0035f), z + 0.0035f, Kevlar, 0.4f, FigurePattern.Stitch);
                    break;
                }
                b.Mid(r + 0.017f, -0.49f, -0.375f, -(z + 0.017f), z + 0.017f, Tone(1, SplitHide), 1, FigurePattern.Leather);
                b.Mid(r + 0.021f, -0.388f, -0.371f, -(z + 0.021f), z + 0.021f, Kevlar, 0.4f, FigurePattern.Stitch);
                b.Mid(r + 0.01f, -0.545f, -0.485f, -(z + 0.01f), z + 0.01f, Tone(3, SplitHide), 1, FigurePattern.Leather);
                b.Mid(r + 0.0125f, -0.5f, -0.488f, -(z + 0.0125f), z + 0.0125f, SplitWelt, 0.6f, FigurePattern.Stitch);
                break;
            default: // Gewebe mit Kunststoffschale außen, zwei Gurte mit Schnalle; am Unterarm sitzt sie auf dem Ellbogen
            {
                if (fore) y0 = -0.47f;
                b.Mid(r, y0, y1, -z, z, Cordura, 1);
                foreach (float y in new[] { y0, y1 - 0.014f }) b.Mid(r + 0.0035f, y, y + 0.014f, -(z + 0.0035f), z + 0.0035f, CorduraDark, 1);
                float c0 = fore ? -0.37f : -0.235f, c1 = fore ? -0.262f : -0.11f;
                b.Side(side, r * 0.1f, r + 0.014f, c0, c1, -(z - 0.02f), z + 0.014f, Polymer, 0.7f);
                b.Side(side, r * 0.4f, r + 0.02f, c0 + 0.025f, c1 - 0.025f, -(z - 0.045f), z + 0.02f, Polymer.Lightened(0.06f), 0.7f);
                foreach (float y in fore ? new[] { -0.44f, -0.398f } : new[] { -0.272f, -0.095f })
                {
                    b.Mid(r + 0.006f, y, y + 0.02f, -(z + 0.006f), z + 0.006f, Webbing.Lerp(Cordura, 0.45f), 0.9f);
                    b.Mid(0.016f, y - 0.004f, y + 0.024f, -(z + 0.014f), -z, Fastener, 0.4f);
                }
                break;
            }
        }
    }

    // ---------------- Beine ----------------

    private static void LateThigh(Builder b, Frame f, int side, float t, ArmorStuff stuff)
    {
        if (ArmorParts.IsSecond(stuff)) { SecondThigh(b, f, side, t, stuff); return; }
        float w = f.Thigh + t, d = f.ThighDeep + t;
        switch (stuff)
        {
            case ArmorStuff.ManganeseSteel: // Drillich, vorn die lange Schiene mit Grat, zwei Gurte
                Limb(b, f, side, w - 0.004f, 0.41f, 0.772f, -(d - 0.004f), d - 0.004f, FieldCloth, 1);
                Limb(b, f, side, w + 0.004f, 0.455f, 0.735f, -(d + 0.012f), -(d * 0.2f), FieldPaint, 0.9f);
                foreach (float y in new[] { 0.451f, 0.722f }) Limb(b, f, side, w + 0.008f, y, y + 0.014f, -(d + 0.016f), -(d * 0.2f), FieldEdge, 0.4f);
                Ridge(b, f, side, 0.014f, 0.47f, 0.718f, d + 0.022f, 0.02f, FieldPaint.Lightened(0.05f));
                foreach (float y in new[] { 0.512f, 0.652f })
                {
                    Limb(b, f, side, w + 0.0085f, y, y + 0.024f, -(d + 0.0165f), d + 0.003f, Webbing, 0.9f);
                    b.Side(side, f.HipX + w + 0.004f, f.HipX + w + 0.014f, y - 0.004f, y + 0.028f, -0.03f, -0.002f, Bolt, 0.4f);
                }
                break;
            case ArmorStuff.SplitLeather: // Chaps mit gelber Außennaht und Riemen
                Limb(b, f, side, w, 0.372f, 0.76f, -d, d, SplitHide, 1, FigurePattern.Leather);
                Limb(b, f, side, w + 0.004f, 0.368f, 0.386f, -(d + 0.004f), d + 0.004f, SplitWelt, 0.7f, FigurePattern.Leather);
                Limb(b, f, side, w * 0.72f, 0.42f, 0.66f, -(d + 0.006f), -(d - 0.01f), Tone(1, SplitHide), 1, FigurePattern.Leather); // doppelte Lage
                Limb(b, f, side, w * 0.75f, 0.652f, 0.664f, -(d + 0.009f), -(d - 0.01f), Kevlar, 0.4f, FigurePattern.Stitch);
                b.Side(side, f.HipX + w - 0.004f, f.HipX + w + 0.005f, 0.38f, 0.76f, -0.007f, 0.007f, Kevlar, 0.4f, FigurePattern.Stitch);
                foreach (float y in new[] { 0.47f, 0.6f })
                {
                    b.Side(side, f.HipX + w - 0.004f, f.HipX + w + 0.0085f, y, y + 0.022f, -d * 0.6f, d * 0.6f, SplitWelt, 0.6f);
                    b.Side(side, f.HipX + w, f.HipX + w + 0.014f, y - 0.004f, y + 0.026f, -0.022f, 0.002f, Bolt, 0.4f);
                }
                break;
            default: // Gewebe, vorn Schlaufenband, außen eine Tasche an zwei Gurten
                Limb(b, f, side, w - 0.002f, 0.455f, 0.745f, -(d - 0.002f), d - 0.002f, Cordura, 1);
                Limb(b, f, side, w * 0.74f, 0.5f, 0.715f, -(d + 0.012f), -(d - 0.01f), Polymer, 0.7f);
                Limb(b, f, side, w * 0.58f, 0.525f, 0.69f, -(d + 0.018f), -(d - 0.01f), Polymer.Lightened(0.06f), 0.7f);
                foreach (float y in new[] { 0.47f, 0.7f }) Limb(b, f, side, w + 0.004f, y, y + 0.022f, -(d + 0.004f), d + 0.004f, Webbing.Lerp(Cordura, 0.45f), 0.9f);
                b.Side(side, f.HipX + w - 0.004f, f.HipX + w + 0.032f, 0.525f, 0.68f, -0.06f, 0.055f, Cordura.Lightened(0.05f), 1);
                b.Side(side, f.HipX + w - 0.004f, f.HipX + w + 0.036f, 0.645f, 0.692f, -0.064f, 0.059f, CorduraDark, 1);
                b.Side(side, f.HipX + w + 0.03f, f.HipX + w + 0.04f, 0.612f, 0.655f, -0.012f, 0.01f, Webbing, 0.9f);
                break;
        }
    }

    private static void LateKnee(Builder b, Frame f, int side, float t, ArmorStuff stuff)
    {
        if (ArmorParts.IsSecond(stuff)) { SecondKnee(b, f, side, t, stuff); return; }
        float w = f.Thigh - 0.011f + t, d = f.ThighDeep - 0.012f + t;
        OnShin(b, f, side);
        switch (stuff)
        {
            case ArmorStuff.ManganeseSteel: // getriebene Kappe mit Seitenflügeln
                Limb(b, f, side, w + 0.004f, 0.375f, 0.45f, -(d + 0.004f), d + 0.004f, FieldCloth, 1);
                Limb(b, f, side, w * 0.86f, 0.358f, 0.468f, -(d + 0.026f), -(d - 0.03f), FieldPaint, 0.9f);
                Limb(b, f, side, w * 0.6f, 0.376f, 0.45f, -(d + 0.04f), -(d - 0.03f), FieldPaint.Lightened(0.04f), 0.9f);
                Limb(b, f, side, w * 0.9f, 0.353f, 0.366f, -(d + 0.03f), -(d - 0.03f), FieldEdge, 0.4f);
                Limb(b, f, side, w * 0.9f, 0.46f, 0.472f, -(d + 0.03f), -(d - 0.03f), FieldEdge, 0.4f);
                b.Side(side, f.HipX + w, f.HipX + w + 0.014f, 0.38f, 0.445f, -(d * 0.8f), d * 0.1f, FieldPaint, 0.9f);
                b.Side(side, f.HipX + w + 0.01f, f.HipX + w + 0.02f, 0.405f, 0.42f, -0.02f, -0.005f, Bolt, 0.3f);
                Limb(b, f, side, w + 0.0075f, 0.4f, 0.424f, -(d - 0.02f), d + 0.0075f, Webbing, 0.9f);
                break;
            case ArmorStuff.SplitLeather: // gestepptes Polster aus doppeltem Leder
                Limb(b, f, side, w + 0.004f, 0.36f, 0.462f, -(d + 0.004f), d + 0.004f, SplitWelt, 0.7f, FigurePattern.Leather);
                Limb(b, f, side, w * 0.84f, 0.35f, 0.474f, -(d + 0.026f), -(d - 0.02f), SplitHide, 1, FigurePattern.Leather);
                Limb(b, f, side, w * 0.6f, 0.368f, 0.456f, -(d + 0.034f), -(d - 0.02f), Tone(1, SplitHide), 1, FigurePattern.Leather);
                foreach (float y in new[] { 0.385f, 0.434f }) Limb(b, f, side, w * 0.86f, y, y + 0.007f, -(d + 0.0365f), -(d - 0.02f), Kevlar, 0.4f, FigurePattern.Stitch);
                break;
            default: // Schale mit Riffelfeld, zwei Gurte
                Limb(b, f, side, w + 0.002f, 0.352f, 0.472f, -(d + 0.002f), d + 0.002f, Cordura, 1);
                foreach (float y in new[] { 0.358f, 0.446f }) Limb(b, f, side, w + 0.0065f, y, y + 0.019f, -(d + 0.0065f), d + 0.0065f, Webbing.Lerp(Cordura, 0.45f), 0.9f);
                Limb(b, f, side, w * 0.88f, 0.362f, 0.464f, -(d + 0.026f), -(d - 0.03f), Polymer, 0.7f);
                Limb(b, f, side, w * 0.66f, 0.352f, 0.474f, -(d + 0.031f), -(d - 0.03f), Polymer, 0.7f);
                Limb(b, f, side, w * 0.56f, 0.38f, 0.446f, -(d + 0.04f), -(d - 0.03f), Fastener, 0.7f);
                foreach (float y in new[] { 0.392f, 0.41f, 0.428f }) Limb(b, f, side, w * 0.5f, y, y + 0.007f, -(d + 0.0435f), -d, Polymer.Lightened(0.08f), 0.4f);
                break;
        }
    }

    private static void LateShin(Builder b, Frame f, int side, float t, ArmorStuff stuff)
    {
        if (ArmorParts.IsSecond(stuff)) { SecondShin(b, f, side, t, stuff); return; }
        float w = f.Thigh - 0.011f + t, d = f.ThighDeep - 0.012f + t;
        switch (stuff)
        {
            case ArmorStuff.ManganeseSteel:
                Limb(b, f, side, w - 0.004f, 0.1f, 0.352f, -(d - 0.004f), d - 0.004f, FieldCloth, 1);
                Limb(b, f, side, w * 0.94f, 0.105f, 0.345f, -(d + 0.014f), -(d * 0.25f), FieldPaint, 0.9f);
                foreach (float y in new[] { 0.1f, 0.334f }) Limb(b, f, side, w * 0.97f, y, y + 0.014f, -(d + 0.018f), -(d * 0.25f), FieldEdge, 0.4f);
                Ridge(b, f, side, 0.013f, 0.118f, 0.33f, d + 0.025f, 0.02f, FieldPaint.Lightened(0.05f));
                foreach (float y in new[] { 0.155f, 0.272f })
                {
                    Limb(b, f, side, w + 0.006f, y, y + 0.022f, -(d + 0.0185f), d + 0.003f, Webbing, 0.9f);
                    b.Side(side, f.HipX + w + 0.002f, f.HipX + w + 0.012f, y - 0.004f, y + 0.026f, -0.03f, -0.002f, Bolt, 0.4f);
                }
                break;
            case ArmorStuff.SplitLeather: // Gamasche, unten weit, Zunge über dem Schuh, drei Riemen
                Limb(b, f, side, w, 0.1f, 0.356f, -d, d, SplitHide, 1, FigurePattern.Leather);
                Limb(b, f, side, w + 0.012f, 0.07f, 0.135f, -(d + 0.03f), d + 0.01f, Tone(2, SplitHide), 1, FigurePattern.Leather);
                Limb(b, f, side, w + 0.0155f, 0.066f, 0.079f, -(d + 0.0335f), d + 0.0135f, Kevlar, 0.4f, FigurePattern.Stitch);
                Limb(b, f, side, w * 0.66f, 0.05f, 0.105f, -(d + 0.085f), -d, Tone(1, SplitHide), 1, FigurePattern.Leather);
                Limb(b, f, side, w * 0.69f, 0.047f, 0.1f, -(d + 0.0885f), -(d + 0.078f), SplitWelt, 0.6f, FigurePattern.Stitch);
                Limb(b, f, side, w + 0.004f, 0.344f, 0.36f, -(d + 0.004f), d + 0.004f, SplitWelt, 0.7f, FigurePattern.Leather);
                foreach (float y in new[] { 0.16f, 0.22f, 0.28f })
                {
                    b.Side(side, f.HipX + w - 0.004f, f.HipX + w + 0.0055f, y, y + 0.017f, -d * 0.7f, d * 0.7f, SplitWelt, 0.6f);
                    b.Side(side, f.HipX + w, f.HipX + w + 0.012f, y - 0.004f, y + 0.021f, -0.016f, 0.006f, Bolt, 0.4f);
                }
                break;
            default:
                Limb(b, f, side, w - 0.002f, 0.105f, 0.348f, -(d - 0.002f), d - 0.002f, Cordura, 1);
                Limb(b, f, side, w * 0.8f, 0.112f, 0.34f, -(d + 0.018f), -(d - 0.03f), Polymer, 0.7f);
                Limb(b, f, side, w * 0.5f, 0.13f, 0.322f, -(d + 0.026f), -(d - 0.03f), Polymer.Lightened(0.06f), 0.7f);
                foreach (float y in new[] { 0.14f, 0.285f })
                {
                    Limb(b, f, side, w + 0.004f, y, y + 0.021f, -(d - 0.01f), d + 0.004f, Webbing.Lerp(Cordura, 0.45f), 0.9f);
                    b.Side(side, f.HipX + w, f.HipX + w + 0.011f, y - 0.004f, y + 0.025f, -0.02f, 0.006f, Fastener, 0.4f);
                }
                break;
        }
    }

    // ---------------- Ich-Sicht ----------------

    /// <summary>Ein Stück Ärmel am eigenen Arm, von <paramref name="from"/> bis <paramref name="to"/>.</summary>
    private static void LateRings(List<ArmRing> rings, float wide, float from, float to, ArmorStuff stuff, bool cuff)
    {
        if (ArmorParts.IsSecond(stuff)) { SecondRings(rings, wide, from, to, stuff, cuff); return; }
        float span = to - from;
        switch (stuff)
        {
            case ArmorStuff.ManganeseSteel:
                rings.Add(new ArmRing(wide, from, to, FieldCloth));
                for (int i = 0; i < 3; i++)
                {
                    float at = from + 0.006f + i * span / 3;
                    rings.Add(new ArmRing(wide + 0.08f, at, at + span / 3 - 0.01f, FieldPaint, 0.9f));
                    rings.Add(new ArmRing(wide + 0.12f, at + span / 3 - 0.02f, at + span / 3 - 0.011f, FieldEdge, 0.4f));
                }
                break;
            case ArmorStuff.SplitLeather:
                rings.Add(new ArmRing(wide, from, to, SplitHide, 1, FigurePattern.Leather));
                rings.Add(new ArmRing(wide + 0.05f, from + 0.004f, from + 0.018f, SplitWelt, 0.7f, FigurePattern.Leather));
                if (cuff)
                {
                    rings.Add(new ArmRing(wide + 0.16f, from + span * 0.42f, to - 0.01f, Tone(1, SplitHide), 1, FigurePattern.Leather));
                    rings.Add(new ArmRing(wide + 0.21f, from + span * 0.42f - 0.004f, from + span * 0.42f + 0.01f, Kevlar, 0.4f, FigurePattern.Stitch));
                    rings.Add(new ArmRing(wide + 0.21f, to - 0.022f, to - 0.008f, SplitWelt, 0.6f, FigurePattern.Stitch));
                }
                else rings.Add(new ArmRing(wide + 0.05f, to - 0.016f, to - 0.002f, Kevlar, 0.4f, FigurePattern.Stitch));
                break;
            default:
                rings.Add(new ArmRing(wide, from, to, Cordura));
                foreach (float at in new[] { from + 0.002f, to - 0.012f }) rings.Add(new ArmRing(wide + 0.04f, at, at + 0.01f, CorduraDark));
                rings.Add(new ArmRing(wide * 0.66f, from + span * 0.16f, from + span * 0.62f, Polymer, 0.7f, Height: 0.3f, Y: wide * 0.5f));
                rings.Add(new ArmRing(wide * 0.48f, from + span * 0.24f, from + span * 0.54f, Polymer.Lightened(0.06f), 0.7f, Height: 0.3f, Y: wide * 0.54f));
                rings.Add(new ArmRing(wide + 0.07f, from + span * 0.72f, from + span * 0.72f + 0.016f, Webbing.Lerp(Cordura, 0.45f), 0.9f));
                break;
        }
    }
}
