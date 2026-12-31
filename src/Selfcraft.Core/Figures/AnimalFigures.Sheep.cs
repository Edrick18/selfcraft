using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Wildschaf nach dem Mufflon: kräftiger Rumpf, helle Stiefel, heller Bauch und Spiegel. Widder mit Schneckenhörnern, dunkler Mähne an Kehle
    /// und Brust und hellem Sattel; Mutterschaf graubraun und schlicht mit kurzem Hals; Lamm hell mit großem Kopf und dicken Beinen.
    /// Das Dickhornschaf auf demselben Bauplan ist schwerer, gleichmäßig hellbraun, ohne Mähne und Sattel, mit großem weißem Spiegel und weißem Maul; der
    /// Widder trägt dicke, eng gerollte Schnecken, das Mutterschaf kurze Säbel.
    /// Die Hausschafe stehen auf demselben Bauplan, tragen aber immer ihr Vlies: das Merinoschaf cremeweiß mit Halsfalten, die Heidschnucke mit schwarzem Kopf und
    /// Hörnern bei beiden, das Karakulschaf schwarz mit Hängeohren und Fettschwanz, das Fuchsschaf mit fuchsrotem Kopf und ohne Hörner.
    /// </summary>
    /// <param name="shorn">Frisch geschoren: schmaler und bis auf das kurze Unterhaar kahl (Content/Wool).</param>
    /// <param name="wool">Nur die Wolle in dieser Stufe, an denselben Gelenken; sie kommt über das geschorene Tier.</param>
    private static Figure Sheep(byte variant, byte breed, bool shorn = false, int wool = 0)
    {
        bool ram = variant == Livestock.Male, lamb = Livestock.IsYoung(variant), big = breed == Breeds.Bighorn;
        bool merino = breed == Breeds.Merino, heath = breed == Breeds.HeathSheep, karakul = breed == Breeds.Karakul, foxy = breed == Breeds.FoxSheep, domestic = Content.Wool.Fleece.Of(breed).Domestic;
        bool dressed = domestic && !shorn && !lamb && wool == 0; // ein Hausschaf ohne Angabe steht im vollen Vlies da
        shorn |= dressed;
        var b = new FigureBuilder();
        var coat = Coat.Rgb(merino ? lamb ? 0xF0E8DA : 0xE6D8C2 : heath ? lamb ? 0x2F2B2A : 0x26221F : karakul ? lamb ? 0x1D1917 : 0x211C1A : foxy ? lamb ? 0x8E4A26 : ram ? 0x8F4C28 : 0x9C5730 : big ? lamb ? 0xA8967D : ram ? 0x7D634A : 0x8D745A : lamb ? 0x9C876C : ram ? 0x66503F : 0x7B6650);
        var dark = Coat.Rgb(merino ? 0xCDB79C : heath ? 0x161312 : karakul ? 0x120F0E : foxy ? 0x6B3519 : big ? lamb ? 0x7D6A54 : ram ? 0x4B3828 : 0x5C4835 : lamb ? 0x6F5C48 : ram ? 0x2F241D : 0x4B3D31);
        var pale = Coat.Rgb(merino ? 0xF6EFE3 : heath ? 0x3B3533 : karakul ? 0x2E2725 : foxy ? 0xB06A3C : big ? 0xE4DDCE : lamb ? 0xD3C9B6 : 0xCBC0AC);
        var saddle = Coat.Rgb(0xA89A82);
        float w = big ? ram ? 1.16f : 1.06f : ram ? 1.08f : 1, front = lamb ? 0.075f : 0, rear = lamb ? -0.07f : 0; // das Lamm ist kurz: Beine rücken zusammen
        var skull = lamb ? new Vector3(0, 1.0f, -0.375f) : ram ? new Vector3(0, 1.07f, -0.49f) : new Vector3(0, 1.045f, -0.465f);
        float k = lamb ? 1.24f : ram ? 1.08f : 1, snout = lamb ? 0.76f : 1;

        Vector3 H(float x, float y, float z) => skull + new Vector3(x, y, z < -0.12f ? -0.12f + (z + 0.12f) * snout : z) * k; // Orte am Kopf, vom Kopfgelenk aus
        float end = rear * 1.45f;
        Spine(b, body: new(0, 0.75f, 0), neck: new(0, 0.74f, -0.27f + front), head: skull, jaw: H(0, -0.02f, -0.05f), eyes: H(0, 0.062f, -0.1f), ear: H(0.075f, 0.075f, -0.02f),
            tail: new(0, 0.87f, 0.48f + end), tailTip: new(0, 0.8f, 0.515f + end));
        LegPivots(b, Joint.FrontLeft, new(0.115f, 0.74f, -0.27f + front), new(0.11f, 0.335f, -0.283f + front), new(0.11f, 0.09f, -0.266f + front));
        LegPivots(b, Joint.BackLeft, new(0.115f, 0.75f, 0.3f + rear), new(0.115f, 0.36f, 0.418f + rear), new(0.115f, 0.09f, 0.373f + rear));

        var size = Livestock.Scale(variant) * (float)Breeds.Of(EntityKind.Sheep, breed)!.Size;
        if (wool > 0) return SheepWool(b, wool, w, ram, big, Coat.Rgb(Content.Wool.Fleece.Of(breed).Rgb), size, heath);
        var stubble = Coat.Rgb(Content.Wool.Fleece.Of(breed).Stubble);
        if (shorn) w *= 0.93f;

        // Fell überall nach demselben Muster, damit Schulter und Keule zum Rumpf passen
        Vector3 Hide(Vector3 p, Vector3 n)
        {
            float patch = Coat.Noise(p, 8, 2) - 0.5f;
            if (domestic && lamb)
            {
                // Lammlocken: kleine Wirbel, beim Karakul eng und glänzend
                float curl = MathF.Sin(p.X * 80 + 6 * patch) * MathF.Sin(p.Y * 80 + 5 * patch) * MathF.Sin(p.Z * 80 + 7 * patch);
                return Coat.Mix(coat, karakul || heath ? Coat.Rgb(0x5A5350) : pale, Coat.Step(0.1f, 0.6f, curl) * (karakul ? 0.75f : 0.5f)) * (1 + 0.08f * curl);
            }
            if (shorn) return ShornHide(p, n, stubble);
            var c = Coat.Mix(coat, coat * 1.16f, Coat.Step(0.6f, 1f, n.Y));
            c = Coat.Mix(c, dark, Coat.Step(0.78f, 0.6f, p.Y + 0.07f * patch) * (lamb ? 0.2f : 0.4f)); // zum Bauch hin dunkler
            c = Coat.Mix(c, dark, Coat.Step(0.6f, 1f, n.Y) * Coat.Step(0.055f, 0.02f, MathF.Abs(p.X)) * (big ? 0.25f : lamb ? 0.35f : 0.6f)); // Aalstrich
            if (big) return c;
            if (ram) c = Coat.Mix(c, dark, Coat.Step(-0.1f, -0.38f, p.Z + patch * 0.16f - (p.Y - 0.75f) * 0.3f) * 0.85f);
            if (!lamb)
            {
                // Sattel: beim Widder hell und an den Rändern ausgefranst, beim Mutterschaf nur ein Hauch
                float d = new Vector2((p.Z - 0.05f - (p.Y - 0.8f) * 0.5f) / 0.2f, (p.Y - 0.83f) / 0.17f).Length() + patch * 0.7f + (Coat.Noise(p, 24, 6) - 0.5f) * 0.5f;
                c = Coat.Mix(c, saddle, Coat.Step(1.2f, 0.45f, d) * (n.Y > 0.5f ? 0.45f : 1) * (ram ? 0.8f : 0.28f));
            }
            return c;
        }
        Vector3 Body(Vector3 p, Vector3 n)
        {
            var c = Hide(p, n);
            if (shorn || domestic) return Coat.Pelt(c, p, n, new Vector3(0, -0.6f, 1), 0.45f);
            float edge = p.Y - (lamb ? 0.605f : 0.575f) - 0.05f * (Coat.Noise(p, 14) - 0.5f);
            if (n.Y < 0.5f && p.Z < 0.44f + end)
            {
                c = Coat.Mix(c, dark, Coat.Step(0.09f, 0.03f, edge) * (lamb ? 0.1f : 0.45f)); // dunkler Flankenstreif über dem hellen Bauch
                c = Coat.Mix(c, ram && !big && p.Z < -0.2f ? dark : pale, Coat.Step(0.02f, -0.012f, edge) * 0.9f);
            }
            if (n.Z > 0.5f && p.Z > 0.3f)
            {
                // heller Spiegel mit dunklem Rand, nach oben schmaler
                float side = MathF.Abs(p.X) - (0.125f - 0.45f * MathF.Max(0, p.Y - 0.78f)) * (big ? 1.45f : lamb ? 0.9f : 1);
                c = side < 0 && p.Y < (big ? 0.92f : 0.89f) ? pale : Coat.Mix(c, dark, side < 0.035f ? 0.7f : 0);
            }
            return Coat.Pelt(c, p, n, new Vector3(0, -0.6f, 1));
        }
        if (lamb)
        {
            b.Beam(Joint.Body, new(0, 0.765f, 0.395f), new(0, 0.78f, 0.12f), 0.325f, 0.115f, 0.165f, Body); // Kruppe
            b.Beam(Joint.Body, new(0, 0.76f, 0.2f), new(0, 0.75f, -0.09f), 0.366f, 0.128f, 0.185f, Body); // Bauch
            b.Beam(Joint.Body, new(0, 0.75f, -0.03f), new(0, 0.77f, -0.31f), 0.344f, 0.14f, 0.19f, Body); // Brust
            b.Beam(Joint.Body, new(0, 0.725f, -0.27f), new(0, 0.745f, -0.35f), 0.2f, 0.1f, 0.1f, Body); // Vorderbrust
        }
        else
        {
            b.Beam(Joint.Body, new(0, 0.79f, 0.5f), new(0, 0.815f, 0.16f), 0.35f * w, 0.125f, 0.2f, Body); // Kruppe
            b.Beam(Joint.Body, new(0, 0.79f, 0.27f), new(0, 0.77f, -0.1f), 0.39f * w, 0.13f, 0.245f, Body); // Bauch
            b.Beam(Joint.Body, new(0, 0.765f, -0.03f), new(0, 0.8f, -0.42f), 0.374f * w, 0.15f, 0.25f, Body); // Brust
            b.Beam(Joint.Body, new(0, 0.885f, -0.02f), new(0, 0.935f, -0.36f), 0.2f * w, 0.05f, 0.03f, Body); // Widerrist
            b.Beam(Joint.Body, new(0, 0.735f, -0.37f), new(0, 0.76f, -0.465f), 0.25f * w, 0.125f, 0.135f, Body); // Vorderbrust
        }

        // Hals: setzt tief in der Brust an, damit er sich beim Fressen ohne Lücke senkt; beim Widder dick mit Mähne an der Kehle
        Vector3 Neck(Vector3 p, Vector3 n)
        {
            var c = shorn ? Hide(p, n) : ram && !big ? Coat.Mix(dark, coat, Coat.Step(0.2f, 0.9f, n.Y) * 0.35f) : Coat.Mix(Hide(p, n), lamb ? pale : dark, Coat.Step(-0.2f, -0.8f, n.Y) * 0.4f);
            return Coat.Pelt(c, p, n, new Vector3(0, -1, 0.3f), shorn ? 0.45f : ram && !big ? 1.25f : 0.8f);
        }
        if (lamb)
        {
            b.Beam(Joint.Neck, new(0, 0.79f, -0.17f), new(0, 0.95f, -0.31f), 0.176f, 0.085f, 0.11f, Neck);
            b.Beam(Joint.Neck, new(0, 0.9f, -0.265f), H(0, 0.025f, -0.02f), 0.15f, 0.078f, 0.09f, Neck);
        }
        else
        {
            float thick = ram ? big ? 1.36f : 1.22f : domestic ? 1.06f : 1;
            b.Beam(Joint.Neck, new(0, 0.785f, -0.25f), new(0, 0.97f, -0.405f), 0.24f * thick, 0.115f, 0.15f * thick, Neck);
            b.Beam(Joint.Neck, new(0, 0.905f, -0.365f), H(0, 0.03f, -0.01f), 0.184f * thick, 0.095f, 0.115f * thick, Neck);
        }
        if (merino && !lamb)
        {
            // Halsfalten: zwei Hautwülste quer unter der Kehle
            for (int i = 0; i < 2; i++)
                b.Box(Joint.Neck, new(0, 0.795f + 0.062f * i, -0.485f - 0.036f * i), new(0.225f - 0.02f * i, 0.04f, 0.07f), Neck, 0.75f);
        }
        if (ram && !big && !shorn)
        {
            // Fransen an Kehle, Brust und Halsansatz
            b.Beam(Joint.Neck, new(0, 0.8f, -0.44f), new(0, 0.99f, -0.565f), 0.18f, 0.05f, 0.055f, Neck);
            FigureBuilder.Both(s => b.Fringe(Joint.Neck, new(s * 0.082f, 0.76f, -0.46f), new(s * 0.078f, 0.97f, -0.595f), new(0, -1, -0.3f), 0.14f, Neck, 0.85f));
            FigureBuilder.Both(s => b.Fringe(Joint.Body, new(s * 0.1f, 0.63f, -0.475f), new(s * 0.14f, 0.545f, -0.2f), new(0, -1, 0), 0.085f, Body, 0.7f));
            b.Fringe(Joint.Body, new(-0.11f, 0.64f, -0.465f), new(0.11f, 0.64f, -0.465f), new(0, -1, -0.1f), 0.11f, Body, 0.85f);
        }

        // Kopf: Schädel, schräg abfallende Schnauze mit hellem Maul, dunkle Nase und eigener Kiefer
        var mask = Coat.Mix(coat, dark, domestic ? 0.15f : big ? 0.12f : ram ? 0.6f : lamb ? 0.08f : 0.3f);
        Vector3 Face(Vector3 p, Vector3 n)
        {
            var q = (p - skull) / k;
            var c = Coat.Mix(mask, dark, Coat.Step(0.4f, 0.9f, n.Y) * 0.4f);
            if (domestic) return Coat.Pelt(karakul && !lamb ? Coat.Mix(c, Coat.Rgb(0x4A3A30), Coat.Step(0.55f, 0.7f, Coat.Noise(p, 13, 4)) * 0.5f) : c, p, n, new Vector3(0, 0.3f, 1), 0.6f);
            c = Coat.Mix(c, pale, Coat.Step(0.066f, 0.034f, new Vector2(q.Z + 0.1f, q.Y - 0.062f).Length()) * (ram ? 0.35f : 0.5f)); // heller Augenring
            c = Coat.Mix(c, pale, Coat.Step(0.0f, -0.05f, q.Y) * 0.4f);
            return Coat.Pelt(c, p, n, new Vector3(0, 0.3f, 1), 0.6f);
        }
        Vector3 Mouth(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(pale, mask, n.Y > 0.5f ? big ? 0.1f : 0.25f : 0), p, n, Vector3.UnitZ, 0.5f);
        b.Beam(Joint.Head, H(0, 0.04f, 0.045f), H(0, 0.035f, -0.145f), 0.166f * k, 0.075f * k, 0.09f * k, Face); // Schädel
        b.Beam(Joint.Head, H(0, 0.05f, -0.08f), H(0, -0.012f, -0.27f), 0.12f * k, 0.053f * k, 0.06f * k, Face); // Schnauze
        b.Beam(Joint.Head, H(0, 0.004f, -0.235f), H(0, -0.024f, -0.32f), 0.108f * k, 0.042f * k, 0.047f * k, Mouth); // Maul
        b.Beam(Joint.Head, H(0, 0.002f, -0.3f), H(0, -0.007f, lamb ? -0.342f : -0.329f), 0.056f * k, 0.016f * k, 0.02f * k, (p, _) => Coat.Grain(Coat.Rgb(merino ? 0xB98B7E : 0x2B211D), p)); // Nase
        b.Beam(Joint.Jaw, H(0, -0.052f, -0.035f), H(0, -0.07f, -0.295f), 0.094f * k, 0.036f * k, 0.03f * k, (p, n) => (p.Z - skull.Z) / k < -0.2f * snout ? Mouth(p, n) : Face(p, n));
        SquareEyes(b, H(0.0845f, 0.062f, -0.1f), new Vector2(0.05f, 0.04f) * k, Coat.Rgb(heath || karakul ? 0xA98545 : lamb ? 0x4A3420 : 0x6B5230));

        // Ohren: kurze Platten, seitlich abstehend, innen hell
        FigureBuilder.Both(s =>
        {
            Vector3 Ear(Vector3 p, Vector3 n) => Coat.Pelt(n.Z < -0.5f ? Coat.Mix(Coat.Mix(pale, Coat.Rgb(0xA07F70), 0.35f), coat, 0.35f) : Coat.Mix(coat, dark, ram && !big ? 0.6f : 0.35f), p, n, Vector3.UnitX, 0.6f);
            float droop = (lamb ? -0.38f : -0.12f) * s;
            if (karakul)
            {
                // lange Hängeohren
                b.Beam(Of(s, Joint.EarLeft), H(s * 0.078f, 0.072f, -0.012f), H(s * 0.128f, 0.02f, -0.02f), 0.02f, 0.034f * k, 0.034f * k, Ear);
                b.Beam(Of(s, Joint.EarLeft), H(s * 0.122f, 0.034f, -0.018f), H(s * 0.139f, -0.115f, -0.034f), 0.017f, 0.04f * k, 0.036f * k, Ear);
                return;
            }
            b.Box(Of(s, Joint.EarLeft), H(s * 0.114f, lamb ? 0.062f : 0.074f, -0.008f), new Vector3(0.1f, 0.066f, 0.02f) * k, Ear, 0.25f, s * -0.5f, droop);
            b.Box(Of(s, Joint.EarLeft), H(s * 0.162f, lamb ? 0.043f : 0.068f, 0.018f), new Vector3(0.056f, 0.046f, 0.015f) * k, Ear, 0.25f, s * -0.66f, droop);
        });

        // Schneckenhörner: von der Stirn nach hinten außen, unter dem Ohr herum bis neben die Wange; Mutterschafe tragen nur Stummel
        var (hornLight, hornDark) = big ? (Coat.Rgb(0xA08D6B), Coat.Rgb(0x5B4933)) : (Coat.Rgb(0x8F8064), Coat.Rgb(0x4A3C2C));
        if (heath) (hornLight, hornDark) = (Coat.Rgb(0x8A8174), Coat.Rgb(0x3B342D));
        if (foxy) { } // hornlos
        else if (merino && !ram || karakul && !ram) { }
        else if (ram && big) // dick wie ein Arm, eine volle Windung, die Spitze neben dem Auge
            FigureBuilder.Both(s => CaprineHorn(b, t =>
            {
                float turn = (-38 + 325 * t) * MathF.PI / 180, r = 0.158f - 0.05f * t;
                return H(s * (0.062f + 0.115f * Coat.Step(0.02f, 0.5f, t) + 0.06f * Coat.Step(0.55f, 1, t)), 0.012f + r * MathF.Cos(turn), 0.03f + r * MathF.Sin(turn));
            }, t => 0.034f + 0.098f * MathF.Pow(1 - t, 0.62f), 13, hornLight, hornDark));
        else if (heath && !lamb && !ram) // auch die Schnucke trägt Hörner: Sicheln nach hinten und außen
            FigureBuilder.Both(s => CaprineHorn(b, t => H(s * (0.042f + 0.12f * t), 0.09f + 0.16f * t - 0.12f * t * t, -0.05f + 0.19f * t * t + 0.05f * t), t => 0.05f - 0.026f * t, 6, hornLight, hornDark));
        else if (!lamb && big) // Mutterschaf: kurze Säbel nach hinten
            FigureBuilder.Both(s => CaprineHorn(b, t => H(s * (0.04f + 0.05f * t), 0.09f + 0.15f * t - 0.05f * t * t, -0.05f + 0.13f * t * t + 0.03f * t), t => 0.046f - 0.022f * t, 4, hornLight, hornDark));
        else if (ram)
            FigureBuilder.Both(s => CaprineHorn(b, t =>
            {
                float turn = (-26 + 270 * t) * MathF.PI / 180, r = 0.152f - 0.036f * t;
                return H(s * (0.05f + 0.135f * Coat.Step(0.03f, 0.6f, t) + 0.02f * Coat.Step(0.6f, 1, t)), 0.004f + r * MathF.Cos(turn), 0.006f + r * MathF.Sin(turn));
            }, t => 0.03f + 0.07f * MathF.Pow(1 - t, 0.75f), 12, hornLight, hornDark));
        else if (!lamb)
            FigureBuilder.Both(s => CaprineHorn(b, t => H(s * (0.038f + 0.014f * t), 0.095f + 0.07f * t, -0.05f + 0.045f * t * t), t => 0.034f - 0.012f * t, 2, hornLight, hornDark));

        // Schwanz: kurz, dunkel vor dem hellen Spiegel
        Vector3 Tail(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(coat, dark, lamb ? 0.35f : domestic ? 0.2f : 0.8f), p, n, -Vector3.UnitY, 0.8f);
        var locks = Coat.Rgb(Content.Wool.Fleece.Of(breed).Rgb);
        Vector3 Woolen(Vector3 p, Vector3 n) => lamb ? Hide(p, n) : Coat.Pelt(Coat.Mix(locks, coat, 0.35f * Coat.Noise(p, 22, 6)), p, n, -Vector3.UnitY, 1);
        if (karakul)
        {
            // Fettschwanz: ein breites Polster, das bis zu den Sprunggelenken hängt, mit dünner Spitze
            float f = lamb ? 0.62f : 1;
            b.Beam(Joint.Tail, new(0, 0.9f, 0.47f + end), new(0, 0.66f, 0.57f + end), 0.27f * f, 0.07f * f, 0.06f * f, Woolen);
            b.Beam(Joint.Tail, new(0, 0.7f, 0.55f + end), new(0, 0.56f, 0.565f + end), 0.21f * f, 0.055f * f, 0.05f * f, Woolen);
            b.Beam(Joint.TailTip, new(0, 0.6f, 0.565f + end), new(0, 0.44f, 0.56f + end), 0.07f * f, 0.024f, 0.024f, Woolen);
        }
        else if (domestic)
        {
            // Wollschwanz: bei der Heidschnucke kurz, sonst bis zu den Keulen
            float l = heath ? 0.6f : 1;
            b.Beam(Joint.Tail, new(0, 0.9f, 0.485f + end), new(0, 0.9f - 0.16f * l, 0.545f + end), 0.09f, 0.03f, 0.03f, Woolen);
            b.Beam(Joint.TailTip, new(0, 0.9f - 0.13f * l, 0.538f + end), new(0, 0.9f - 0.32f * l, 0.555f + end), 0.074f, 0.024f, 0.024f, Woolen);
        }
        else
        {
        b.Beam(Joint.Tail, new(0, 0.885f, 0.475f + end), new(0, 0.79f, 0.522f + end), 0.066f, 0.02f, 0.02f, Tail);
        b.Beam(Joint.TailTip, new(0, 0.81f, 0.515f + end), new(0, 0.735f, 0.53f + end), 0.05f, 0.015f, 0.015f, Tail);
        }

        // Beine: Schulter und Keule als Platten außen am Rumpf, darunter gerade Läufe mit hellen Stiefeln, vorn ein dunkler Streif
        Vector3 Plate(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(Hide(p, n), dark, Coat.Step(0.66f, 0.54f, p.Y) * (lamb ? 0.05f : shorn ? 0.35f : 0.2f));
            return Coat.Pelt(MathF.Abs(n.X) < 0.5f ? c * 1.12f : c, p, n, new Vector3(0, -1, 0.4f), 0.9f);
        }
        Vector3 LegCoat(Vector3 p, Vector3 n)
        {
            float edge = p.Y + 0.05f * (Coat.Noise(p, 18) - 0.5f);
            if (domestic) return Coat.Pelt(Coat.Mix(coat, dark, 0.2f), p, n, -Vector3.UnitY, 0.8f); // Läufe wie der Kopf
            var c = Coat.Mix(coat, dark, lamb ? 0.12f : big ? 0.55f : ram ? 0.75f : 0.45f);
            if (n.X * p.X < 0 && p.Y > 0.45f) c = Coat.Mix(c, pale, 0.4f); // Innenseite hell
            float white = Coat.Step(lamb ? 0.52f : 0.4f, lamb ? 0.38f : 0.27f, edge);
            if (big) white = n.Z > 0.5f ? Coat.Step(0.62f, 0.5f, edge) : 0; // nur die Rückseite der Läufe ist weiß
            c = Coat.Mix(c, pale, white * (n.Z < -0.5f && p.Y > 0.24f && !lamb ? 0.3f : 0.95f));
            return Coat.Pelt(c, p, n, -Vector3.UnitY, 0.8f);
        }
        float leg = lamb ? 1.12f : ram ? 1.1f : 1, plate = lamb ? 0.8f : 1;
        FigureBuilder.Both(s =>
        {
            float z = front;
            Vector3 V(float x, float y, float at) => new(s * x, y, at + z);
            void Leg(Joint joint, Vector3 from, Vector3 to, float width, float ahead, float behind) => b.Beam(joint, from, to, width * leg, ahead * leg, behind * leg, LegCoat);
            float outside = lamb ? 0.153f : 0.168f * w;
            var (up, low, foot) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeftFoot));
            b.Beam(up, V(outside, lamb ? 0.862f : 0.882f, -0.2f), V(outside - 0.008f, 0.58f, -0.292f), 0.1f * plate, 0.088f * plate, 0.112f * plate, Plate); // Schulter
            Leg(up, V(0.125f, 0.67f, -0.283f), V(0.113f, 0.325f, -0.285f), 0.1f, 0.055f, 0.057f);
            Leg(low, V(0.112f, 0.38f, -0.283f), V(0.111f, 0.08f, -0.27f), 0.074f, 0.037f, 0.037f);
            Leg(foot, V(0.111f, 0.115f, -0.262f), V(0.111f, 0.035f, -0.293f), 0.082f, 0.036f, 0.036f);
            CaprineHoof(b, foot, s * 0.111f, -0.3f + z, leg, 0.052f);

            z = rear;
            outside = lamb ? 0.154f : 0.16f * w;
            (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
            b.Beam(up, V(outside, lamb ? 0.856f : 0.872f, 0.362f), V(outside - 0.009f, 0.555f, 0.288f), 0.104f * plate, 0.13f * plate, 0.112f * plate, Plate); // Keule
            Leg(up, V(0.128f, 0.66f, 0.3f), V(0.118f, 0.345f, 0.418f), 0.102f, 0.066f, 0.06f);
            Leg(low, V(0.117f, 0.405f, 0.42f), V(0.116f, 0.08f, 0.372f), 0.076f, 0.038f, 0.038f);
            Leg(foot, V(0.116f, 0.115f, 0.382f), V(0.116f, 0.035f, 0.349f), 0.084f, 0.036f, 0.036f);
            CaprineHoof(b, foot, s * 0.116f, 0.342f + z, leg, 0.052f);
        });

        if (dressed) AddWool(b, 4, w / 0.93f, ram, big, locks, heath);
        return b.Build(new Gait(GaitKind.Walker)
        {
            LegLength = 0.74f, Stride = 1.05f, Graze = lamb ? (-1.88f, 0.9f) : (-1.8f, 0.95f), GrazeDrop = lamb ? 0 : ram ? 0.04f : 0.09f, RunNeck = -0.4f, TailSwing = lamb ? 0.55f : 0.3f, TailRun = lamb ? 0.8f : 0.3f, Flex = 0.09f, Strike = StrikeKind.Butt,
        }, size);
    }
}
