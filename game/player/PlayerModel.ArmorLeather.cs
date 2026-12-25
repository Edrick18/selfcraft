using System;
using System.Collections.Generic;
using Godot;
using Selfcraft.Game.World;

namespace Selfcraft.Game.Player;

/// <summary>
/// Gehärtetes Leder (<see cref="Selfcraft.Core.Items.ArmorForm.Leather"/>) an den acht Stellen: kein Metall, sondern warmes braunes Leder
/// mit Narbung (<see cref="FigurePattern.Leather"/>), dunklen Nahtwülsten mit hellem Garn (<see cref="FigurePattern.Stitch"/>), hellen
/// geglätteten Kanten, Riemen mit stumpfen Messingschnallen und Schnürungen aus Rohhaut. Leder sitzt außen und braucht nur Polster
/// darunter; Kette darf dazwischen liegen. Die Formen: Kappe mit Ohrenklappen, Harnisch aus Brust- und Rückenschale mit Seitenschnürung,
/// geschichtete Schulterkappen, Armschienen mit Schnürschlitz, hängende Streifen (Pteryges) am Schenkel, runde Kniekappen mit Riemen,
/// Beinschienen mit Schnürung vorn.
/// </summary>
internal static partial class PlayerShapes
{
    private static readonly Color Tan = new(0.55f, 0.335f, 0.175f);       // die Haut des Leders
    private static readonly Color Burnish = new(0.79f, 0.57f, 0.34f);     // geglättete, helle Kanten
    private static readonly Color SeamWelt = new(0.27f, 0.155f, 0.08f);   // Nahtwulst, darauf das helle Garn
    private static readonly Color BeltTone = new(0.34f, 0.2f, 0.1f);      // Riemen: dunkler
    private static readonly Color Buckle = new(0.68f, 0.55f, 0.28f);      // stumpfes Messing
    private static readonly Color Recess = new(0.13f, 0.075f, 0.045f);    // Schlitze und Fugen

    // ---------------- Bausteine ----------------

    /// <summary>Etwas anderer Ton je Bahn, damit die Bahnen nicht wie aus einem Guss aussehen.</summary>
    private static Color Tone(int k, Color c) => (k & 3) switch { 0 => c, 1 => c.Lightened(0.05f), 2 => c.Darkened(0.06f), _ => c.Lightened(0.025f) };

    private static void Hide(Builder b, float x0, float x1, float y0, float y1, float z0, float z1, Color color, float grain = 0.7f) =>
        b.Box(x0, x1, y0, y1, z0, z1, color, grain, FigurePattern.Leather);

    private static void HideMid(Builder b, float half, float y0, float y1, float z0, float z1, Color color, float grain = 0.7f) =>
        Hide(b, -half, half, y0, y1, z0, z1, color, grain);

    private static void HideBoth(Builder b, float inner, float outer, float y0, float y1, float z0, float z1, Color color, float grain = 0.7f) =>
        b.Both(inner, outer, y0, y1, z0, z1, color, grain, FigurePattern.Leather);

    /// <summary>Ein geglätteter heller Kantenstreifen.</summary>
    private static void Rim(Builder b, float x0, float x1, float y0, float y1, float z0, float z1) => b.Box(x0, x1, y0, y1, z0, z1, Burnish, 0.45f);

    /// <summary>Eine Naht: dunkler Wulst, darauf in Stichen das helle Garn (die Stiche laufen längs des Streifens).</summary>
    private static void Seam(Builder b, float x0, float x1, float y0, float y1, float z0, float z1) =>
        b.Box(x0, x1, y0, y1, z0, z1, SeamWelt, 0.3f, FigurePattern.Stitch);

    /// <summary>Ein Riemen (dunkles Leder).</summary>
    private static void Belt(Builder b, float x0, float x1, float y0, float y1, float z0, float z1) =>
        b.Box(x0, x1, y0, y1, z0, z1, BeltTone, 0.6f, FigurePattern.Leather);

    /// <summary>Ein Niet oder eine Öse aus Messing.</summary>
    private static void Stud(Builder b, float x0, float x1, float y0, float y1, float z0, float z1) => b.Box(x0, x1, y0, y1, z0, z1, Buckle, 0.2f);

    /// <summary>Eine Schnalle vorn (Blick nach −Z) auf der Fläche bei <paramref name="z"/>: Rahmen aus vier Stegen mit Dorn.</summary>
    private static void BuckleFront(Builder b, float cx, float cy, float z, float w = 0.05f, float h = 0.058f)
    {
        const float bar = 0.007f, lift = 0.011f;
        b.Box(cx - w / 2, cx + w / 2, cy + h / 2 - bar, cy + h / 2, z - lift, z + 0.002f, Buckle, 0.3f);
        b.Box(cx - w / 2, cx + w / 2, cy - h / 2, cy - h / 2 + bar, z - lift, z + 0.002f, Buckle, 0.3f);
        b.Box(cx - w / 2, cx - w / 2 + bar, cy - h / 2, cy + h / 2, z - lift, z + 0.002f, Buckle, 0.3f);
        b.Box(cx + w / 2 - bar, cx + w / 2, cy - h / 2, cy + h / 2, z - lift, z + 0.002f, Buckle, 0.3f);
        b.Box(cx - 0.0025f, cx + 0.0025f, cy - h / 2 + bar, cy + h / 2 - bar, z - lift - 0.003f, z - lift + 0.004f, Buckle.Darkened(0.18f), 0.3f);
    }

    /// <summary>Eine Schnalle an der Außenseite (<paramref name="x"/> ist der Betrag des Abstands von der Körpermitte bis zur Fläche).</summary>
    private static void BuckleSide(Builder b, int side, float x, float cy, float cz, float w = 0.04f, float h = 0.05f)
    {
        const float bar = 0.007f, lift = 0.011f;
        float a = side * (x - 0.002f), c = side * (x + lift), x0 = MathF.Min(a, c), x1 = MathF.Max(a, c);
        b.Box(x0, x1, cy + h / 2 - bar, cy + h / 2, cz - w / 2, cz + w / 2, Buckle, 0.3f);
        b.Box(x0, x1, cy - h / 2, cy - h / 2 + bar, cz - w / 2, cz + w / 2, Buckle, 0.3f);
        b.Box(x0, x1, cy - h / 2, cy + h / 2, cz - w / 2, cz - w / 2 + bar, Buckle, 0.3f);
        b.Box(x0, x1, cy - h / 2, cy + h / 2, cz + w / 2 - bar, cz + w / 2, Buckle, 0.3f);
        float p = side * (x + lift + 0.003f);
        b.Box(MathF.Min(p, c), MathF.Max(p, c), cy - h / 2 + bar, cy + h / 2 - bar, cz - 0.0025f, cz + 0.0025f, Buckle.Darkened(0.18f), 0.3f);
    }

    /// <summary>
    /// Schnürschlitz vorn (Blick nach −Z) auf der Fläche bei <paramref name="z"/>: dunkler Grund, helle Randbänder mit Ösen und die
    /// Schnur über Kreuz von Öse zu Öse.
    /// </summary>
    private static void LaceFront(Builder b, float cx, float y0, float y1, float z, float half, int rows)
    {
        b.Box(cx - half, cx + half, y0, y1, z - 0.0025f, z + 0.005f, Recess, 0.3f);
        foreach (int s in new[] { -1, 1 })
        {
            float a = cx + s * half, c = cx + s * (half + 0.009f);
            b.Box(MathF.Min(a, c), MathF.Max(a, c), y0 - 0.005f, y1 + 0.005f, z - 0.0045f, z + 0.005f, Burnish, 0.45f);
        }
        float step = (y1 - y0) / rows;
        for (int i = 0; i < rows; i++)
        {
            float y = y0 + (i + 0.5f) * step;
            foreach (int s in new[] { -1, 1 })
            {
                float a = cx + s * (half + 0.0035f), c = cx + s * (half + 0.0105f);
                b.Box(MathF.Min(a, c), MathF.Max(a, c), y - 0.0045f, y + 0.0045f, z - 0.007f, z + 0.005f, Buckle, 0.2f);
            }
            if (i == rows - 1) continue;
            // die Schnur läuft über Kreuz zur nächsten Öse
            const int pieces = 2;
            for (int cross = 0; cross < 2; cross++)
                for (int k = 0; k < pieces; k++)
                {
                    float x0 = cx - half + k * 2 * half / pieces, x1 = x0 + 2 * half / pieces + 0.002f;
                    float t0 = (float)k / pieces, t1 = (k + 1f) / pieces;
                    float ya = cross == 0 ? y + step * t0 : y + step * (1 - t1);
                    b.Box(x0, x1, ya - 0.0032f, ya + 0.0032f + step / pieces * 0.5f, z - 0.0085f - cross * 0.0028f, z - 0.0015f, Rawhide, 0.4f);
                }
        }
    }

    /// <summary>
    /// Ein Streifen auf der Fläche eines Glieds (wie <see cref="Lay"/>, aber mit Dicke und Muster): quer von <paramref name="u0"/> bis
    /// <paramref name="u1"/>, <paramref name="lift"/> vor der Hülle, <paramref name="thick"/> dick.
    /// </summary>
    private static void Strip(Builder b, Hull h, Wall face, float u0, float u1, float y0, float y1, float lift, float thick, Color color,
        float grain = 0.7f, FigurePattern pattern = FigurePattern.Leather)
    {
        switch (face)
        {
            case Wall.Front: b.Box(u0, u1, y0, y1, -(h.Front + lift), -(h.Front + lift) + thick, color, grain, pattern); break;
            case Wall.Back: b.Box(u0, u1, y0, y1, h.Back + lift - thick, h.Back + lift, color, grain, pattern); break;
            case Wall.Right: b.Box(h.X1 + lift - thick, h.X1 + lift, y0, y1, u0, u1, color, grain, pattern); break;
            default: b.Box(h.X0 - lift, h.X0 - lift + thick, y0, y1, u0, u1, color, grain, pattern); break;
        }
    }

    // ---------------- Kopf: Lederhaube ----------------

    /// <summary>
    /// Lederkappe: runde Kuppe aus vier Stücken, auf der Naht von der Stirn zum Nacken und quer von Ohr zu Ohr, Stirnband mit Nieten,
    /// Ohrenklappen mit Bändern und ein Nackenschirm mit gezackter Kante. Unten ist sie weiter als eine Kettenhaube darunter; das
    /// Gesicht bleibt frei.
    /// </summary>
    private static Ring[] LeatherCap(Builder b)
    {
        const FigurePattern hide = FigurePattern.Leather;
        var crown = Dome(Hug(1.772f, 0.215f, 0.205f, 0.213f), 1.948f, 2.4f);
        b.Round(Tan, 0.7f, hide, crown);
        Ridge(b, crown, 0.0085f, 0.0045f, SeamWelt, 0.3f, false, FigurePattern.Stitch);
        Ridge(b, crown, 0.008f, 0.0038f, SeamWelt, 0.3f, true, FigurePattern.Stitch);
        b.Round(SeamWelt, 0.3f, FigurePattern.None, Circle(1.946f, 0.024f), Circle(1.957f, 0.02f), Circle(1.96f, 0.008f)); // Knopf, wo sich die Nähte treffen

        // Stirnband mit Kanten, einer Naht und Nieten
        var band = Hug(0, 0.2285f, 0.2165f, 0.2295f);
        b.Round(BeltTone, 0.6f, hide, band.AtHeight(1.744f), band.AtHeight(1.784f));
        foreach (float y in new[] { 1.738f, 1.779f })
            b.Round(Burnish, 0.45f, FigurePattern.None, band.Grow(0.0022f).AtHeight(y), band.Grow(0.0022f).AtHeight(y + 0.011f));
        var stitches = band.AtHeight(1.7645f);
        foreach (float u in Spread(stitches, 40)) b.Rib(u, 0.0085f, 0.0022f, 0.004f, Rawhide, 0.2f, FigurePattern.None, stitches.AtHeight(1.761f), stitches.AtHeight(1.7675f));
        foreach (float u in Spread(stitches, 8)) b.Knob(stitches, u, 0.008f, 0.02f, 0.0065f, Buckle, 0.2f);

        // Ohrenklappen: oben breit, unten rund, vorn und unten gesäumt, dazu ein Band zum Binden
        b.Flaps(0.18f, 0.2215f, Burnish, 0.45f, FigurePattern.None,
            (1.536f, -0.034f, 0.034f), (1.552f, -0.068f, 0.066f), (1.6f, -0.098f, 0.1f), (1.752f, -0.104f, 0.124f));
        b.Flaps(0.18f, 0.2245f, Tone(1, Tan), 0.7f, hide,
            (1.548f, -0.03f, 0.03f), (1.561f, -0.058f, 0.057f), (1.605f, -0.087f, 0.09f), (1.752f, -0.093f, 0.115f));
        b.Both(0.215f, 0.229f, 1.652f, 1.67f, -0.0045f, 0.0045f, Buckle, 0.2f); // Öse
        b.Both(0.212f, 0.218f, 1.47f, 1.55f, -0.006f, 0.004f, Rawhide, 0.4f); // Band zum Binden unter dem Kinn
        b.Both(0.209f, 0.221f, 1.458f, 1.476f, -0.01f, 0.008f, BeltTone, 0.6f);

        // Nackenschirm: folgt der Rundung des Kopfes, unten Zungen mit hellem Saum
        var nape = Hug(0, 0.2235f, 0.19f, 0.2265f);
        b.Wrap(5.05f, 10.95f, 0, 0.05f, Tone(3, Tan), 0.7f, hide, nape.AtHeight(1.604f), nape.AtHeight(1.756f));
        for (int i = 0; i < 6; i++)
        {
            float u = 5.05f + i * 0.983f;
            b.Wrap(u + 0.05f, u + 0.933f, -0.002f, 0.044f, Tone(i, Tan), 0.7f, hide, nape.AtHeight(1.553f), nape.AtHeight(1.607f));
            b.Wrap(u + 0.04f, u + 0.943f, 0, 0.046f, Burnish, 0.45f, FigurePattern.None, nape.AtHeight(1.543f), nape.AtHeight(1.555f));
        }
        b.Wrap(5.1f, 10.9f, 0.003f, 0.004f, SeamWelt, 0.3f, FigurePattern.None, nape.AtHeight(1.638f), nape.AtHeight(1.647f));
        return crown;
    }

    // ---------------- Rumpf: Lederharnisch ----------------

    /// <summary>
    /// Eine Stufe des Harnischs: vorn die Brust-, hinten die Rückenschale und seitlich dazwischen die Lücke (<paramref name="gap"/> halb
    /// breit), durch die man auf das Polster oder die Kette schaut; ihre Kanten sind gesäumt, die Schnur läuft hindurch.
    /// </summary>
    private static void LeatherTier(Builder b, float half, float deep, float y0, float y1, float gap, int k)
    {
        HideMid(b, half, y0, y1, -deep, -gap, Tone(k, Tan));
        HideMid(b, half, y0, y1, gap, deep, Tone(k + 2, Tan));
        for (int side = -1; side <= 1; side += 2)
        {
            float x = side * half;
            // Randband an beiden Kanten der Lücke
            b.Side(side, half - 0.002f, half + 0.003f, y0 + 0.004f, y1 - 0.004f, -gap - 0.01f, -gap - 0.0015f, Burnish, 0.45f);
            b.Side(side, half - 0.002f, half + 0.003f, y0 + 0.004f, y1 - 0.004f, gap + 0.0015f, gap + 0.01f, Burnish, 0.45f);
            // die Schnur: von Kante zu Kante, Ösen an den Rändern
            int n = Math.Max(3, (int)MathF.Round((y1 - y0) / 0.05f));
            float step = (y1 - y0 - 0.03f) / n;
            for (int i = 0; i < n; i++)
            {
                float y = y0 + 0.025f + (i + 0.5f) * step;
                foreach (int way in new[] { -1, 1 })
                    b.Side(side, half, half + 0.0045f, y - 0.0045f, y + 0.0045f, way * (gap + 0.0035f) - 0.0045f, way * (gap + 0.0035f) + 0.0045f, Buckle, 0.2f);
                float a = side * (half - 0.0035f), c = side * (half + 0.0025f);
                float yi = y - 0.003f + (i % 2) * 0.012f;
                b.Box(MathF.Min(a, c), MathF.Max(a, c), yi, yi + 0.007f, -gap - 0.003f, gap + 0.003f, Rawhide, 0.4f);
                if (i < n - 1)
                {
                    float xa = side * (half - 0.003f), xb = side * (half + 0.0005f);
                    b.Box(MathF.Min(xa, xb), MathF.Max(xa, xb), y + 0.004f, y + step - 0.002f, -0.004f + (i % 2) * 0.001f, 0.004f, Rawhide, 0.4f);
                }
            }
        }
    }

    /// <summary>
    /// Der Lederharnisch: zwei Schalen (Brust und Rücken) in zwei Stufen, dazwischen seitlich die Schnürlücke; vorn und hinten je eine
    /// Mittelnaht und Quernähte, über den Schultern ein geschlossenes Joch mit Naht und ein Stehkragen, um die Mitte der Gürtel mit
    /// Schnalle, darunter (bei freien Schenkeln) ein Kranz aus kurzen Streifen. <paramref name="g"/> ist die Dicke der Hülle wie bei der Platte.
    /// </summary>
    private static void TorsoLeather(Builder b, Frame f, float g, bool shortHem)
    {
        b.On(Bone.Body, Vector3.Zero);
        const float gap = 0.027f;
        float wa = f.Waist + g, da = f.WaistDeep + g, ya0 = 0.9f, ya1 = 1.13f + g * 0.3f;
        float wb = f.Chest + g, db = f.ChestDeep + g, yb0 = 1.112f - g * 0.3f, yb1 = 1.375f + g * 0.4f;
        LeatherTier(b, wa, da, ya0, ya1, gap, 0);
        LeatherTier(b, wb, db, yb0, yb1, gap, 1);

        // Joch über den Schultern und Nacken, wie die Hülle der Platte
        float yoke = f.ChestDeep - 0.012f + g, nape = f.ChestDeep - 0.035f + g;
        HideMid(b, f.Yoke + g, 1.36f - g * 0.2f, 1.43f + g * 0.6f, -yoke, yoke, Tone(2, Tan));
        HideMid(b, f.Yoke - 0.06f + g * 0.6f, 1.418f - g * 0.1f, 1.448f + g, -nape, nape, Tone(3, Tan));
        foreach (int side in new[] { -1, 1 }) // die Schulternaht und ein Riemen darüber
        {
            float seamIn = side * 0.09f, seamOut = side * (f.Yoke + g - 0.012f);
            Seam(b, MathF.Min(seamIn, seamOut), MathF.Max(seamIn, seamOut), 1.4285f + g * 0.6f, 1.4345f + g * 0.6f, -0.011f, 0.011f);
            b.Side(side, 0.12f, 0.2f, 1.43f + g * 0.6f, 1.442f + g * 0.6f, -0.021f, 0.021f, BeltTone, 0.6f, FigurePattern.Leather);
        }
        b.Mid(f.Neck + 0.043f, 1.452f, 1.492f, -(f.Neck + 0.026f), f.Neck + 0.034f, BeltTone, 0.6f, FigurePattern.Leather); // Stehkragen
        Rim(b, -(f.Neck + 0.045f), f.Neck + 0.045f, 1.484f, 1.495f, -(f.Neck + 0.028f), f.Neck + 0.036f);

        // vorn und hinten: Mittelnaht und Quernähte, helle Borte oben an der Brustschale
        Seam(b, -0.007f, 0.007f, ya0 + 0.045f, ya1 - 0.004f, -(da + 0.0055f), -(da - 0.002f));
        Seam(b, -0.007f, 0.007f, yb0 + 0.02f, yb1 - 0.04f, -(db + 0.0055f), -(db - 0.002f));
        Seam(b, -0.007f, 0.007f, ya0 + 0.045f, ya1 - 0.004f, da - 0.002f, da + 0.0055f);
        Seam(b, -0.007f, 0.007f, yb0 + 0.02f, yb1 - 0.04f, db - 0.002f, db + 0.0055f);
        foreach (float y in new[] { 1.205f, 1.32f })
        {
            Seam(b, -(wb - 0.03f), -0.015f, y, y + 0.0075f, -(db + 0.004f), -(db - 0.002f));
            Seam(b, 0.015f, wb - 0.03f, y, y + 0.0075f, -(db + 0.004f), -(db - 0.002f));
            Seam(b, -(wb - 0.03f), wb - 0.03f, y, y + 0.0075f, db - 0.002f, db + 0.004f);
        }
        Seam(b, -(wa - 0.03f), -0.015f, 1.025f, 1.0325f, -(da + 0.004f), -(da - 0.002f));
        Seam(b, 0.015f, wa - 0.03f, 1.025f, 1.0325f, -(da + 0.004f), -(da - 0.002f));
        Seam(b, -(wa - 0.03f), wa - 0.03f, 1.025f, 1.0325f, da - 0.002f, da + 0.004f);
        Rim(b, -(wb - 0.012f), wb - 0.012f, yb1 - 0.02f, yb1 - 0.004f, -(db + 0.003f), -(db - 0.002f));
        Rim(b, -(wb - 0.012f), wb - 0.012f, yb1 - 0.02f, yb1 - 0.004f, db - 0.002f, db + 0.003f);

        // Gürtel mit Schnalle, Schlaufen und einem Ende, das herunterhängt
        float bh = MathF.Max(f.Hip + g, wa) + 0.014f, bd = MathF.Max(f.HipDeep + g, da) + 0.012f;
        b.Mid(bh, 0.876f, 0.943f, -bd, bd, BeltTone, 0.6f, FigurePattern.Leather);
        Seam(b, -(bh - 0.014f), -0.04f, 0.9085f, 0.9145f, -(bd + 0.003f), -(bd - 0.002f));
        Seam(b, 0.04f, bh - 0.014f, 0.9085f, 0.9145f, -(bd + 0.003f), -(bd - 0.002f));
        Seam(b, -(bh - 0.014f), bh - 0.014f, 0.9085f, 0.9145f, bd - 0.002f, bd + 0.003f);
        BuckleFront(b, 0f, 0.9095f, -bd);
        foreach (float x in new[] { -0.075f, 0.075f }) Belt(b, x - 0.0075f, x + 0.0075f, 0.87f, 0.949f, -(bd + 0.007f), -(bd - 0.002f));
        Belt(b, 0.032f, 0.068f, 0.795f, 0.9f, -(bd + 0.004f), -(bd - 0.002f));
        Rim(b, 0.033f, 0.067f, 0.783f, 0.795f, -(bd + 0.0055f), -(bd - 0.002f));
        Seam(b, 0.0475f, 0.0525f, 0.808f, 0.896f, -(bd + 0.0075f), -(bd + 0.002f));

        // quer über die Brust ein Riemen mit Schnalle, das Ende hängt über
        float cb = wb - 0.035f;
        Belt(b, -cb, 0.205f, 1.258f, 1.292f, -(db + 0.006f), -(db - 0.002f));
        Seam(b, -cb + 0.01f, 0.195f, 1.2725f, 1.2775f, -(db + 0.0085f), -(db + 0.004f));
        Rim(b, 0.2f, 0.212f, 1.256f, 1.294f, -(db + 0.0075f), -(db - 0.002f));
        BuckleFront(b, 0.15f, 1.275f, -(db + 0.006f), 0.046f, 0.052f);

        // unter dem Gürtel ein Kranz Streifen, die mit den Beinen gehen; über Schenkelrüstung nur ein kurzer Saum
        float tabs = shortHem ? 0.792f : 0.7f;
        for (int side = -1; side <= 1; side += 2)
        {
            OnSkirt(b, f, side);
            float step = side > 0 ? 0.003f : 0, z = f.HipDeep + g + 0.005f + step, outer = f.Hip + g + 0.012f + step;
            var hull = side > 0 ? new Hull(0.002f, outer, z, z) : new Hull(-outer, -0.002f, z, z);
            foreach (var face in Outward(side)) Pteryges(b, hull, face, 0.058f, tabs, 0.0116f, 0.9f, -0.001f, 0, tabs + 0.036f, tabs + 0.048f);
        }
        b.On(Bone.Body, Vector3.Zero);
    }

    // ---------------- Schultern und Arme (im Rahmen der Schulter) ----------------

    /// <summary>
    /// Schulterkappe aus drei übereinandergelegten Lagen, jede weiter als die darüber, mit hellem Saum, Naht und senkrechtem Riemen mit
    /// Schnalle. <paramref name="r"/> ist die Armbreite mit Kleidung.
    /// </summary>
    private static void ShoulderLeather(Builder b, float r, int side)
    {
        Span<(float Extra, float Deep, float Low, float High)> lames =
        [
            (0.04f, 0.032f, 0.026f, 0.094f), (0.048f, 0.04f, -0.03f, 0.034f), (0.056f, 0.048f, -0.088f, -0.024f),
        ];
        for (int i = 0; i < lames.Length; i++)
        {
            var (extra, deep, low, high) = lames[i];
            float half = r + extra, d = r + deep;
            HideMid(b, half, low, high, -d, d, Tone(i, Tan));
            Rim(b, -(half + 0.003f), half + 0.003f, low - 0.003f, low + 0.011f, -(d + 0.003f), d + 0.003f);
            Seam(b, -(half + 0.002f), half + 0.002f, low + 0.0165f, low + 0.0235f, -(d + 0.002f), d + 0.002f);
        }
        // die oberste Lage hat eine runde Kuppe: oben ein schmales Stück darauf
        HideMid(b, r + 0.026f, 0.09f, 0.108f, -(r + 0.016f), r + 0.016f, Tone(3, Tan));
        Rim(b, -(r + 0.028f), r + 0.028f, 0.088f, 0.096f, -(r + 0.018f), r + 0.018f);
        // Riemen außen, über alle Lagen, mit Schnalle
        b.Side(side, r + 0.0405f, r + 0.0475f, 0.03f, 0.097f, -0.013f, 0.013f, BeltTone, 0.6f, FigurePattern.Leather);
        b.Side(side, r + 0.0485f, r + 0.0555f, -0.03f, 0.034f, -0.013f, 0.013f, BeltTone, 0.6f, FigurePattern.Leather);
        b.Side(side, r + 0.0565f, r + 0.0635f, -0.088f, -0.024f, -0.013f, 0.013f, BeltTone, 0.6f, FigurePattern.Leather);
        BuckleSide(b, side, r + 0.0485f, 0.0f, 0, 0.03f, 0.036f);
    }

    /// <summary>Armschiene um den Oberarm: ein Rohr mit gesäumten Rändern, Nähten, einem Schnürschlitz vorn und einem Riemen mit Schnalle.</summary>
    private static void UpperArmLeather(Builder b, float r, int side)
    {
        r += 0.005f;
        float z = r - 0.002f;
        const float y0 = -0.292f, y1 = -0.03f;
        HideMid(b, r, y0, y1, -z, z, Tan);
        b.Mid(r + 0.004f, y0, y0 + 0.016f, -(z + 0.004f), z + 0.004f, Burnish, 0.45f);
        b.Mid(r + 0.004f, y1 - 0.016f, y1, -(z + 0.004f), z + 0.004f, Burnish, 0.45f);
        b.Mid(r + 0.0025f, y0 + 0.022f, y0 + 0.0295f, -(z + 0.0025f), z + 0.0025f, SeamWelt, 0.3f, FigurePattern.Stitch);
        b.Mid(r + 0.0025f, y1 - 0.0295f, y1 - 0.022f, -(z + 0.0025f), z + 0.0025f, SeamWelt, 0.3f, FigurePattern.Stitch);
        LaceFront(b, 0, -0.176f, y1 - 0.045f, -z, 0.0145f, 4);
        // Riemen mit Schnalle außen
        b.Mid(r + 0.006f, -0.224f, -0.196f, -(z + 0.006f), z + 0.006f, BeltTone, 0.6f, FigurePattern.Leather);
        BuckleSide(b, side, r + 0.006f, -0.21f, 0, 0.026f, 0.034f);
    }

    /// <summary>Armschiene (Stulpe) um den Unterarm: Rohr mit Schnürschlitz vorn, Riemen mit Schnalle und am Handgelenk eine ausgestellte Stulpe.</summary>
    private static void ForearmLeather(Builder b, float r, int side)
    {
        r += 0.005f;
        float front = r + 0.002f, back = r - 0.008f;
        const float y0 = -0.488f, y1 = -0.296f;
        HideMid(b, r, y0, y1, -front, back, Tan);
        b.Mid(r + 0.004f, y1 - 0.016f, y1, -(front + 0.004f), back + 0.004f, Burnish, 0.45f);
        b.Mid(r + 0.0025f, y1 - 0.0295f, y1 - 0.022f, -(front + 0.0025f), back + 0.0025f, SeamWelt, 0.3f, FigurePattern.Stitch);
        LaceFront(b, 0, -0.412f, y1 - 0.045f, -front, 0.0135f, 3);
        // die Stulpe: weiter, nach außen gebogen, mit hellem Rand und Naht
        float cuff = r + 0.016f;
        HideMid(b, cuff, -0.53f, -0.462f, -(front + 0.016f), back + 0.016f, Tone(1, Tan));
        b.Mid(cuff + 0.004f, -0.536f, -0.52f, -(front + 0.02f), back + 0.02f, Burnish, 0.45f);
        b.Mid(cuff + 0.0025f, -0.5f, -0.4925f, -(front + 0.0185f), back + 0.0185f, SeamWelt, 0.3f, FigurePattern.Stitch);
        b.Mid(r + 0.006f, -0.448f, -0.42f, -(front + 0.006f), back + 0.006f, BeltTone, 0.6f, FigurePattern.Leather);
        BuckleSide(b, side, r + 0.006f, -0.434f, -0.004f, 0.026f, 0.034f);
    }

    // ---------------- Beine ----------------

    /// <summary>
    /// Eine Lage hängender Lederstreifen (Pteryges) auf einer Fläche: je Zelle ein Streifen mit abgerundetem, hell gesäumtem Ende, das
    /// Ende jedes Streifens etwas anders lang. <paramref name="top"/> ist die Oberkante (sie verschwindet unter dem Gürtel),
    /// <paramref name="lowest"/> das tiefste Ende; zwischen <paramref name="studLow"/> und <paramref name="studHigh"/> sitzt ein Niet.
    /// </summary>
    private static void Pteryges(Builder b, Hull h, Wall face, float cell, float lowest, float stagger, float top, float lift, int tone,
        float studLow, float studHigh, bool offset = false, float thick = 0.007f, float darker = 0)
    {
        var (from, to) = Across(h, face);
        foreach (var (a, c, k) in Cells(from, to, cell, offset))
        {
            float low = lowest + (k % 3) * stagger, m = (a + c) / 2;
            var skin = Tone(k + tone, Tan.Darkened(darker));
            Strip(b, h, face, a + 0.003f, c - 0.003f, low + 0.012f, top, lift, thick, skin);
            Strip(b, h, face, a + 0.0065f, c - 0.0065f, low, low + 0.012f, lift - 0.0015f, thick + 0.0015f, skin);
            Strip(b, h, face, a + 0.0065f, c - 0.0065f, low - 0.006f, low, lift + 0.001f, thick, Burnish.Darkened(darker), 0.45f, FigurePattern.None);
            if (studHigh > studLow) Strip(b, h, face, m - 0.006f, m + 0.006f, studLow, studHigh, lift + 0.0035f, 0.005f, Buckle, 0.2f, FigurePattern.None);
        }
    }

    /// <summary>
    /// Der Lederschurz am Schenkel: ein breiter Gürtel oben mit Nieten und Naht, daran in zwei Lagen die hängenden Streifen (Pteryges)
    /// rundherum, vorn und außen die kürzeren und helleren davor; innen ein glattes Stück. <paramref name="t"/> ist die Dicke der
    /// Hülle wie bei der Platte.
    /// </summary>
    private static void ThighLeather(Builder b, Frame f, int side, float t)
    {
        float w = f.Thigh + t, d = f.ThighDeep + t;
        var hull = LegHull(f, side, w, d);
        Limb(b, f, side, w + 0.016f, 0.708f, 0.776f, -(d + 0.016f), d + 0.016f, BeltTone, 0.6f, FigurePattern.Leather);
        Limb(b, f, side, w + 0.0175f, 0.7115f, 0.7175f, -(d + 0.0175f), d + 0.0175f, SeamWelt, 0.3f, FigurePattern.Stitch);
        Limb(b, f, side, w + 0.0175f, 0.7645f, 0.7705f, -(d + 0.0175f), d + 0.0175f, SeamWelt, 0.3f, FigurePattern.Stitch);
        var faces = Outward(side);
        foreach (var face in faces)
        {
            Pteryges(b, hull, face, 0.058f, 0.472f, 0.012f, 0.724f, 0.0f, 2, 0, 0, false, 0.006f, 0.12f);  // untere Lage: länger und dunkler, hinter den oberen
            Pteryges(b, hull, face, 0.058f, 0.532f, 0.013f, 0.724f, 0.005f, 0, 0.688f, 0.7f);              // obere Lage
            var (from, to) = Across(hull, face);
            foreach (var (a, c, _) in Cells(from + 0.012f, to - 0.012f, 0.06f)) // Nieten auf dem Gürtel
                Strip(b, hull, face, (a + c) / 2 - 0.0065f, (a + c) / 2 + 0.0065f, 0.7345f, 0.7475f, 0.0195f, 0.004f, Buckle, 0.2f, FigurePattern.None);
        }
        // innen ein glattes Stück, damit der Spalt zwischen den Beinen im Gang nicht klafft
        Strip(b, hull, side > 0 ? Wall.Left : Wall.Right, -hull.Front + 0.005f, hull.Back - 0.005f, 0.52f, 0.77f, 0.005f, 0.008f, Tan.Darkened(0.16f));
        BuckleSide(b, side, f.HipX + w + 0.016f, 0.742f, 0, 0.03f, 0.036f);
    }

    /// <summary>
    /// Runde Kniekappe aus drei Stufen mit hellem Buckel und Messingknopf, darüber (am Schenkel) und darunter (am Schienbein) ein
    /// Riemen mit Schnalle. <paramref name="t"/> ist die Dicke der Hülle wie bei der Platte.
    /// </summary>
    private static void KneeLeather(Builder b, Frame f, int side, float t)
    {
        float sw = f.Thigh - 0.011f, sd = f.ThighDeep - 0.012f;
        float front = sd + t + 0.013f, x = side * f.HipX;
        OnShin(b, f, side);
        // die Kappe: ein breites und ein hohes Stück, davor die Wölbung mit Naht, in der Mitte der Knopf
        Hide(b, x - 0.074f, x + 0.074f, 0.374f, 0.446f, -(front + 0.016f), -(front - 0.016f), Tone(1, Tan));
        Hide(b, x - 0.058f, x + 0.058f, 0.358f, 0.462f, -(front + 0.016f), -(front - 0.016f), Tone(1, Tan));
        Hide(b, x - 0.046f, x + 0.046f, 0.372f, 0.448f, -(front + 0.03f), -(front - 0.016f), Tone(3, Tan));
        Rim(b, x - 0.062f, x + 0.062f, 0.4505f, 0.4655f, -(front + 0.0185f), -(front - 0.016f));
        Rim(b, x - 0.062f, x + 0.062f, 0.3545f, 0.3695f, -(front + 0.0185f), -(front - 0.016f));
        Seam(b, x - 0.04f, x + 0.04f, 0.4385f, 0.445f, -(front + 0.0335f), -(front + 0.0285f));
        Seam(b, x - 0.04f, x + 0.04f, 0.3755f, 0.382f, -(front + 0.0335f), -(front + 0.0285f));
        Stud(b, x - 0.014f, x + 0.014f, 0.395f, 0.423f, -(front + 0.0405f), -(front + 0.024f));
        foreach (int s in new[] { -1, 1 })
            foreach (float y in new[] { 0.382f, 0.438f })
                Stud(b, x + s * 0.0665f - 0.0055f, x + s * 0.0665f + 0.0055f, y - 0.0055f, y + 0.0055f, -(front + 0.0235f), -(front + 0.0145f));
        // Riemen unter der Kappe am Schienbein, Schnalle außen
        float sh = sw + t + 0.013f + 0.007f, sdp = sd + t + 0.013f + 0.007f;
        Limb(b, f, side, sh, 0.334f, 0.358f, -sdp, sdp, BeltTone, 0.6f, FigurePattern.Leather);
        Limb(b, f, side, sh + 0.0015f, 0.3425f, 0.3495f, -(sdp + 0.0015f), sdp + 0.0015f, SeamWelt, 0.3f, FigurePattern.Stitch);
        BuckleSide(b, side, f.HipX + sh, 0.346f, 0, 0.03f, 0.034f);
        // und über der Kappe am Schenkel
        OnThigh(b, f, side);
        float w = f.Thigh + t + 0.012f, d = f.ThighDeep + t + 0.012f;
        Limb(b, f, side, w, 0.455f, 0.479f, -d, d, BeltTone, 0.6f, FigurePattern.Leather);
        Limb(b, f, side, w + 0.0015f, 0.4635f, 0.4705f, -(d + 0.0015f), d + 0.0015f, SeamWelt, 0.3f, FigurePattern.Stitch);
        BuckleSide(b, side, f.HipX + w, 0.467f, 0, 0.03f, 0.034f);
    }

    /// <summary>
    /// Beinschiene: ein Rohr mit gesäumten Rändern, vorn der Schnürschlitz mit Kreuzschnur, am Knöchel ein Riemen mit Schnalle.
    /// <paramref name="t"/> ist die Dicke der Hülle wie bei der Platte.
    /// </summary>
    private static void ShinLeather(Builder b, Frame f, int side, float t)
    {
        float w = f.Thigh - 0.011f + t + 0.013f, d = f.ThighDeep - 0.012f + t + 0.013f; // vor dem Kniestück und dem Schenkel der Kette
        Limb(b, f, side, w, 0.098f, 0.394f, -d, d, Tan, 0.7f, FigurePattern.Leather);
        Limb(b, f, side, w + 0.004f, 0.098f, 0.114f, -(d + 0.004f), d + 0.004f, Burnish, 0.45f);
        Limb(b, f, side, w + 0.004f, 0.376f, 0.392f, -(d + 0.004f), d + 0.004f, Burnish, 0.45f);
        Limb(b, f, side, w + 0.0025f, 0.12f, 0.1275f, -(d + 0.0025f), d + 0.0025f, SeamWelt, 0.3f, FigurePattern.Stitch);
        Limb(b, f, side, w + 0.0025f, 0.3635f, 0.371f, -(d + 0.0025f), d + 0.0025f, SeamWelt, 0.3f, FigurePattern.Stitch);
        // innen ein glattes Stück, damit der Spalt zwischen den Beinen im Gang nicht klafft
        Strip(b, LegHull(f, side, w, d), side > 0 ? Wall.Left : Wall.Right, -d + 0.005f, d - 0.005f, 0.104f, 0.3965f, 0.005f, 0.008f, Tan.Darkened(0.16f));
        LaceFront(b, side * f.HipX, 0.185f, 0.322f, -d, 0.0155f, 4);
        Limb(b, f, side, w + 0.007f, 0.136f, 0.162f, -(d + 0.007f), d + 0.007f, BeltTone, 0.6f, FigurePattern.Leather);
        BuckleSide(b, side, f.HipX + w + 0.007f, 0.149f, 0, 0.03f, 0.034f);
    }

    // ---------------- der Arm in der Ich-Sicht ----------------

    /// <summary>Ein Plättchen oder Naht neben der Armachse (wie <c>Bit</c>), mit Muster.</summary>
    private static ArmRing LBit(float width, float height, float x, float y, float from, float to, Color color, float grain,
        FigurePattern pattern = FigurePattern.None) => new(width, from, to, color, grain, pattern, height, x, y);

    /// <summary>Die Schulterkappe in der Ich-Sicht: ein weiter Ring aus Leder, unten mit hellem Saum und einer Naht.</summary>
    private static void ArmCapLeather(List<ArmRing> rings, float width, float to)
    {
        rings.Add(new ArmRing(width, 0, to, Tan, 0.7f, FigurePattern.Leather));
        rings.Add(new ArmRing(width + 0.04f, to - 0.02f, to + 0.003f, Burnish, 0.45f));
        rings.Add(new ArmRing(width + 0.012f, to * 0.5f, to * 0.5f + 0.011f, SeamWelt, 0.3f, FigurePattern.Stitch));
    }

    /// <summary>
    /// Ein Stück Arm in der Ich-Sicht aus Leder, von <paramref name="from"/> bis <paramref name="to"/> (Abstand von der Schulter),
    /// <paramref name="baseW"/> dick: Rohr mit hellen Rändern, Nähten und einem Schnürschlitz oben mit Kreuzschnur; mit
    /// <paramref name="rich"/> auch der Riemen mit Schnalle und die Naht innen.
    /// </summary>
    private static void ArmLeather(List<ArmRing> rings, float baseW, float from, float to, bool rich)
    {
        float len = to - from, top = baseW / 2;
        rings.Add(new ArmRing(baseW, from, to, Tan, 0.7f, FigurePattern.Leather));
        rings.Add(new ArmRing(baseW + 0.03f, from - 0.002f, from + 0.016f, Burnish, 0.45f));
        rings.Add(new ArmRing(baseW + 0.03f, to - 0.016f, to + 0.002f, Burnish, 0.45f));
        rings.Add(new ArmRing(baseW + 0.012f, from + 0.026f, from + 0.0345f, SeamWelt, 0.3f, FigurePattern.Stitch));
        // der Schnürschlitz oben: dunkler Grund, helle Ränder, die Schnur quer darüber
        rings.Add(LBit(0.16f, 0.06f, 0, top, from + 0.04f, to - 0.04f, Recess, 0.3f));
        foreach (float u in new[] { -0.1f, 0.1f }) rings.Add(LBit(0.04f, 0.09f, u, top, from + 0.04f, to - 0.04f, Burnish, 0.45f));
        int rows = Math.Max(3, (int)MathF.Round(len / 0.04f));
        float step = (len - 0.08f) / rows;
        for (int i = 0; i < rows; i++)
        {
            float z = from + 0.04f + i * step + step * 0.3f;
            rings.Add(LBit(0.22f, 0.12f, 0, top, z, z + step * 0.28f, Rawhide, 0.4f));
        }
        if (!rich) return;
        // am Handgelenk der Riemen mit Schnalle, innen eine Naht
        rings.Add(new ArmRing(baseW + 0.08f, to - 0.11f, to - 0.08f, BeltTone, 0.6f, FigurePattern.Leather));
        rings.Add(LBit(0.1f, 0.09f, 0, (baseW + 0.08f) / 2, to - 0.113f, to - 0.077f, Buckle, 0.3f));
        rings.Add(LBit(0.03f, 0.3f, -top, 0.1f, from + 0.02f, to - 0.02f, SeamWelt, 0.3f, FigurePattern.Stitch));
    }
}
