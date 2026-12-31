using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Wildschwein: keilförmig, vorn hoch und schwer, der lange Kopf fast ohne Hals. Der Keiler dunkelgrau mit Borstenkamm und hellen Hauern,
    /// die Bache graubraun und schlanker, der Frischling klein und gedrungen mit hellen Längsstreifen. Beine und Bauch sind dunkel.
    /// Das Warzenschwein auf demselben Bauplan ist grau und fast nackt, hochbeiniger und schmaler, mit langer rotbrauner Mähne vom Genick bis zum
    /// Kreuz, breitem Gesicht voller Warzen und großen, weit ausladenden Hauern; seine Jungen haben keine Streifen. Das Pinselohrschwein ist fuchsrot,
    /// mit weißem Rückenkamm, weißen Augenringen und Backenbart und spitzen Ohren, von denen lange weiße Haarpinsel hängen; die Frischlinge sind gestreift.
    /// Der alte Keiler ist ein Wildschwein, dem man die Jahre ansieht: grau bereift, mit hohem Nacken und langem Borstenkamm, Narben an der Schulter, einem Riss im
    /// Ohr und fast doppelt so langen, gelben Hauern.
    /// </summary>
    private static Figure Pig(byte variant, byte breed)
    {
        bool male = variant == Livestock.Male, piglet = Livestock.IsYoung(variant), wart = breed == Breeds.Warthog, river = breed == Breeds.RiverHog, elder = breed == Breeds.ElderBoar && !piglet;
        var b = new FigureBuilder();
        var fur = Coat.Rgb(river ? piglet ? 0x8C5131 : male ? 0xB4582A : 0xC16531 : wart ? piglet ? 0x8A7465 : male ? 0x776C63 : 0x857669 : piglet ? 0x7A5F48 : elder ? male ? 0x4C4844 : 0x5F5750 : male ? 0x56504B : 0x6C5D4F);
        var dark = Coat.Rgb(river ? piglet ? 0x4F2F1E : male ? 0x33201A : 0x4C2A1B : wart ? piglet ? 0x5E4D42 : male ? 0x4A413B : 0x574A41 : piglet ? 0x4A3729 : male ? 0x25211E : 0x3A3029);
        var grizzle = Coat.Rgb(river ? piglet ? 0xAF7449 : male ? 0xCE7235 : 0xDA8140 : wart ? piglet ? 0x9C8575 : male ? 0x8C8177 : 0x978878 : piglet ? 0x9A7F60 : elder ? male ? 0x928C85 : 0x958A7E : male ? 0x746C64 : 0x8A7A68); // helle Haarspitzen, Backen
        var white = Coat.Rgb(0xECE5D6); // Kamm, Augenringe, Backenbart und Ohrpinsel des Pinselohrschweins
        var mane = Coat.Rgb(piglet ? 0x6E4C36 : male ? 0x5A3A28 : 0x6B4730);
        var stripe = Coat.Rgb(0xC9B896);
        var black = Coat.Rgb(0x141110);
        var pale = Coat.Rgb(0xC2B7A6); // Backenbart des Warzenschweins

        float w = (male ? 1.03f : piglet ? 0.84f : 0.93f) * (wart && !piglet ? 0.9f : 1), fat = (male ? 1 : piglet ? 0.8f : 0.94f) * (wart ? 0.88f : 1), high = piglet ? 0.82f : 1, far = piglet ? 0.72f : 1;
        Vector3 V(float x, float y, float z) => new(x, y * high, z * far);
        void B(Joint joint, Vector3 from, Vector3 to, float width, float up, float down, Paint paint) => b.Beam(joint, V(from.X, from.Y, from.Z), V(to.X, to.Y, to.Z), width * w, up * fat, down * fat, paint);

        Spine(b, body: V(0, 0.58f, 0), neck: V(0, 0.6f, -0.32f), head: V(0, 0.61f, -0.47f), jaw: V(0, 0.5f, -0.58f), eyes: V(0, 0.63f, -0.61f),
            ear: V(0.09f, 0.72f, -0.53f), tail: V(0, 0.64f, 0.48f), tailTip: V(0, 0.54f, 0.535f));
        LegPivots(b, Joint.FrontLeft, V(0.125f, 0.46f, -0.22f), V(0.125f, 0.2f, -0.238f), V(0.125f, 0.07f, -0.24f));
        LegPivots(b, Joint.BackLeft, V(0.12f, 0.5f, 0.33f), V(0.12f, 0.205f, 0.4f), V(0.12f, 0.07f, 0.37f));

        // Rumpf: oben hell überlaufen, nach unten dunkler
        Vector3 Body(Vector3 p, Vector3 n)
        {
            float y = p.Y / high + 0.07f * (Coat.Noise(p, 11) - 0.5f);
            var c = Coat.Mix(fur, grizzle, 0.55f * Coat.Step(0.62f, 0.84f, y) + 0.2f * Coat.Step(0.5f, 0.85f, Coat.Noise(p, 8, 4)));
            c = Coat.Mix(c, dark, Coat.Step(0.6f, 0.38f, y) * (piglet ? 0.35f : 0.8f));
            if (piglet && !wart) c = Stripes(c, p, n);
            if (elder)
            {
                c = Coat.Mix(c, grizzle, Coat.Step(0.52f, 0.72f, Coat.Noise(p, 19, 14)) * 0.45f); // grau bereift
                if (MathF.Abs(n.X) > 0.6f) c = Coat.Mix(c, Coat.Rgb(0x8C6A5E), Scar(p.Z, p.Y / high)); // Narben alter Kämpfe
            }
            return Coat.Pelt(c, p, n, new Vector3(0, -0.5f, 1), wart ? 0.35f : elder ? 1.05f : 0.75f);
        }
        // Drei schräge Striche an der Schulter, einer an der Keule
        static float Scar(float z, float y)
        {
            float Cut(float cz, float cy, float length)
            {
                float along = (z - cz) * 0.5f - (y - cy) * 0.87f, across = (z - cz) * 0.87f + (y - cy) * 0.5f;
                return MathF.Abs(along) < length && MathF.Abs(across) < 0.012f ? 0.85f : MathF.Abs(along) < length + 0.01f && MathF.Abs(across) < 0.024f ? 0.3f : 0;
            }
            return MathF.Max(MathF.Max(Cut(-0.24f, 0.62f, 0.075f), Cut(-0.18f, 0.6f, 0.06f)), MathF.Max(Cut(-0.12f, 0.64f, 0.05f), Cut(0.3f, 0.6f, 0.055f)));
        }
        // Frischling: helle Längsstreifen mit dunklem Saum, oben neben dem Aalstrich, an den Flanken drei Reihen, unten in Tupfen aufgelöst
        Vector3 Stripes(Vector3 c, Vector3 p, Vector3 n)
        {
            if (p.Z > 0.33f) return c;
            int row = (int)MathF.Floor((n.Y > 0.6f ? MathF.Abs(p.X) - 0.03f : 0.635f - p.Y + 0.05f * MathF.Max(0, -p.Z)) * 32);
            if (n.Y > 0.6f) return row is 1 ? stripe : row < 1 ? Coat.Mix(c, dark, 0.7f) : c;
            if (MathF.Abs(n.X) < 0.6f) return c;
            bool gap = row > 7 && Coat.Hash((int)MathF.Floor(p.Z * 32 / 3), row, 3) < 0.4f;
            return row is 1 or 2 or 5 or 6 or 9 ? gap ? c : Coat.Mix(stripe, c, row == 9 ? 0.35f : 0.1f) : row is > 2 and < 11 ? Coat.Mix(c, dark, 0.4f) : c;
        }
        float hump = elder ? male ? 0.045f : 0.025f : male ? 0.03f : piglet ? -0.06f : 0;
        B(Joint.Body, new(0, 0.55f, 0.5f), new(0, 0.592f, 0.15f), 0.35f, 0.13f, 0.17f, Body); // Kruppe
        B(Joint.Body, new(0, 0.575f, 0.27f), new(0, 0.59f, -0.1f), 0.392f, 0.17f, 0.245f, Body); // Bauch
        B(Joint.Body, new(0, 0.57f, 0.03f), new(0, 0.625f, -0.39f), 0.432f, 0.205f, 0.28f, Body); // Brust
        B(Joint.Body, new(0, 0.745f + hump * 0.4f, 0.14f), new(0, 0.835f + hump, -0.35f), 0.25f, 0.032f, 0.08f, Body); // Widerrist
        B(Joint.Body, new(0, 0.63f, -0.33f), new(0, 0.61f, -0.455f), wart ? 0.392f : 0.345f, 0.165f + hump * 0.4f, 0.2f, Body); // Halsansatz, füllt die Stufe beim Fressen

        // Hals: ein kurzer dicker Keil, Kehle zottig
        Vector3 Neck(Vector3 p, Vector3 n)
        {
            float y = p.Y / high + 0.07f * (Coat.Noise(p, 11) - 0.5f);
            var c = Coat.Mix(fur, grizzle, 0.45f * Coat.Step(0.55f, 0.75f, y) + 0.2f * Coat.Step(0.5f, 0.85f, Coat.Noise(p, 8, 4)));
            c = Coat.Mix(c, dark, Coat.Step(0.56f, 0.4f, y) * (piglet ? 0.3f : 0.7f));
            if (piglet && !wart) c = Stripes(c, p, n);
            return Coat.Pelt(c, p, n, new Vector3(0, -0.6f, 1), wart ? 0.4f : piglet ? 0.75f : 0.9f);
        }
        B(Joint.Neck, new(0, 0.615f, -0.27f), new(0, 0.6f, -0.49f), 0.374f, 0.195f + hump * 0.5f, 0.22f, Neck);
        B(Joint.Neck, new(0, 0.6f, -0.4f), new(0, 0.59f, -0.56f), 0.318f, 0.165f, wart ? 0.172f : 0.18f, Neck);
        if (!piglet)
        {
            // Borstenkamm vom Genick bis über den Rücken
            Vector3 Bristle(Vector3 p, Vector3 n) => Coat.Pelt(river ? white : wart ? mane : Coat.Mix(dark, grizzle, elder ? 0.62f : 0.35f), p, n, new Vector3(0, 1, 1), 1.4f);
            // Ein Streifen aus schrägen Platten, die wie Schindeln nach hinten übereinander liegen, abwechselnd höher und breiter
            float hair = elder ? male ? 0.084f : 0.055f : male ? wart ? 0.1f : river ? 0.062f : 0.075f : wart ? 0.068f : 0.04f;
            void Tuft(Joint joint, int i, float y, float z, float length)
            {
                float tall = length * (i % 2 == 0 ? 1 : 0.72f), wide = (i % 2 == 0 ? 0.074f : 0.09f) - 0.0013f * i - (joint == Joint.Neck ? 0.008f : 0);
                b.Beam(joint, V(0, y - 0.03f, z - 0.02f), V(0, y + tall, z + 0.03f + tall * 0.75f), wide * w, 0.019f, 0.021f, Bristle);
            }
            for (int i = 0; i < (wart ? 10 : male ? 9 : 7); i++)
            {
                float z = -0.335f + i * 0.054f;
                Tuft(Joint.Body, i, float.Lerp(0.835f + hump, 0.745f + hump * 0.4f, (z + 0.35f) / 0.49f) + 0.024f * fat, z, hair * (1 - i * 0.07f));
            }
            for (int i = 0; i < 3; i++) Tuft(Joint.Neck, i, 0.782f + hump * 0.5f - i * 0.006f, -0.4f - i * 0.05f, hair * (0.85f - i * 0.12f));
            if (!wart) FigureBuilder.Both(s =>
            {
                b.Fringe(Joint.Neck, V(s * 0.125f, 0.42f, -0.54f), V(s * 0.15f, 0.395f, -0.36f), new(0, -1, 0.25f), elder ? 0.13f : male ? 0.1f : 0.06f, Neck, 0.8f);
                b.Fringe(Joint.Body, V(s * 0.17f * w, 0.35f, -0.36f), V(s * 0.165f * w, 0.335f, 0.02f), new(0, -1, 0.25f), elder ? 0.09f : male ? 0.06f : 0.045f, Body, elder ? 0.6f : 0.35f);
            });
        }

        // Kopf: kantiger Schädel mit Backen, langer schräger Rüssel mit Scheibe, eigener Kiefer
        float grow = (piglet ? 1.18f : male ? 1.07f : 1) * (wart ? 1.08f : 1), snout = piglet ? 0.55f : male ? 0.88f : 0.92f;
        var middle = new Vector3(0, 0.61f, -0.47f);
        var about = V(0, middle.Y, middle.Z);
        Vector3 H(float x, float y, float z) => about + new Vector3(x, y, z) - middle;
        void Head()
        {
            Vector3 At(Vector3 p) => middle + (p - about) / grow; // Farben an der ungestreckten Figur messen
            Vector3 Face(Vector3 p, Vector3 n)
            {
                var a = At(p);
                var c = Coat.Mix(fur, dark, Coat.Step(0.4f, 0.9f, n.Y) * 0.25f + Coat.Step(-0.66f, -0.86f, a.Z) * 0.4f);
                c = Coat.Mix(c, grizzle, Coat.Step(0.6f, 0.54f, a.Y + 0.03f * Coat.Noise(a, 16)) * Coat.Step(-0.76f, -0.66f, a.Z) * 0.6f); // graue Backen
                if (river && !piglet)
                {
                    c = Coat.Mix(c, dark, Coat.Step(-0.69f, -0.76f, a.Z) * 0.85f); // dunkler Rüssel
                    c = Coat.Mix(c, white, Coat.Step(0.092f, 0.072f, new Vector2(a.Z + 0.61f, (a.Y - 0.632f) * 1.25f).Length())); // weißer Ring ums Auge
                }
                if (piglet && !wart && MathF.Abs(n.X) > 0.6f && a.Y is > 0.545f and < 0.585f && a.Z > -0.64f) c = Coat.Mix(c, stripe, 0.6f);
                c = Coat.Mix(c, dark, Coat.Step(0.05f, 0.028f, new Vector2(a.Z + 0.61f, a.Y - 0.63f).Length()) * 0.7f);
                return Coat.Pelt(c, p, n, new Vector3(0, 0.3f, 1), 0.9f);
            }
            var tip = new Vector3(0, 0.63f - 0.19f * snout, -0.6f - 0.27f * snout);
            float Axis(float z) => float.Lerp(0.645f, tip.Y, (z + 0.58f) / (tip.Z + 0.58f)); // Mitte des Rüssels
            b.Beam(Joint.Head, H(0, 0.6f, -0.44f), H(0, 0.585f, -0.66f), 0.262f, 0.13f, 0.14f, Face); // Schädel
            b.Beam(Joint.Head, H(0, 0.645f, -0.58f), H(0, tip.Y, tip.Z), 0.128f, 0.048f, 0.062f, Face); // Rüssel
            // Kiefer liegt am Rüssel an, die obere Reihe Bildpunkte ist die dunkle Maulspalte
            float back = piglet ? 0.06f : 0.035f;
            b.Beam(Joint.Jaw, H(0, Axis(-0.56f) - 0.092f, -0.56f), H(0, Axis(tip.Z + back) - 0.092f, tip.Z + back), 0.106f, 0.034f, wart ? 0.046f : 0.032f, (p, n) =>
                At(p) is var a && a.Y - Axis(a.Z) > -0.09f && n.Y > -0.6f ? black : Coat.Pelt(Coat.Mix(fur, dark, 0.45f), p, n, Vector3.UnitZ, 0.8f));
            var skin = Coat.Rgb(piglet ? 0x7D625A : male ? 0x4E423E : 0x5F4F49);
            b.Beam(Joint.Head, H(0, tip.Y + 0.005f, tip.Z + 0.022f), H(0, tip.Y - 0.006f, tip.Z - 0.014f), 0.152f, 0.058f, 0.064f, (p, n) =>
            {
                var a = At(p);
                return n.Z < -0.6f && MathF.Abs(MathF.Abs(a.X) - 0.034f) < 0.016f && MathF.Abs(a.Y - tip.Y) < 0.024f ? black : Coat.Grain(n.Z < -0.6f ? skin * 1.15f : skin, p, 0.1f);
            }); // Scheibe mit Nasenlöchern
            FigureBuilder.Both(s =>
            {
                b.Beam(Joint.Head, H(s * 0.128f, 0.545f, -0.46f), H(s * (piglet ? 0.092f : 0.078f), piglet ? 0.512f : 0.5f, piglet ? -0.665f : -0.73f), 0.05f, 0.064f, 0.088f, Face); // Backe
                if (wart && !piglet)
                {
                    // Warzen: unter dem Auge eine große, davor eine kleine; beim Keiler ragen sie weit vor
                    Vector3 Wart(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(fur, dark, 0.45f), p, 0.18f);
                    float lump = male ? 1 : 0.6f;
                    b.Box(Joint.Head, H(s * (0.15f + 0.02f * lump), 0.575f, -0.625f), new Vector3(0.075f, 0.05f, 0.05f) * lump, Wart, 0.1f, 0, s * 0.35f);
                    b.Box(Joint.Head, H(s * (0.07f + 0.015f * lump), 0.6f, -0.725f), new Vector3(0.05f, 0.036f, 0.04f) * lump, Wart, 0.1f, 0, s * 0.3f);
                }
                if (!piglet) b.Fringe(Joint.Head, H(s * 0.133f, 0.475f, -0.485f), H(s * (wart ? 0.118f : 0.108f), 0.455f, wart ? -0.61f : -0.66f), new(0, -1, 0.2f), male ? 0.085f : river ? 0.07f : 0.05f, wart || river ? (p, n) => Coat.Pelt(river ? white : pale, p, n, -Vector3.UnitY) : Face, 0.85f);
                if (river && male)
                    b.Box(Joint.Head, H(s * 0.072f, 0.612f, -0.715f), new Vector3(0.036f, 0.04f, 0.056f), (p, n) => Coat.Grain(Coat.Mix(dark, fur, 0.2f), p, 0.18f), 0.1f, 0, s * 0.25f); // Höcker am Rüssel

                Vector3 Ear(Vector3 p, Vector3 n) => Coat.Pelt(n.Z < -0.55f ? Coat.Mix(dark, black, 0.3f) : Coat.Mix(fur, dark, 0.3f), p, n, Vector3.UnitY, 1);
                float size = piglet ? 0.72f : 1;
                var root = H(s * 0.1f, 0.705f, -0.525f);
                b.Beam(Of(s, Joint.EarLeft), root, root + new Vector3(s * 0.034f, 0.078f, 0.012f) * size, 0.1f * size, 0.016f, 0.016f, Ear, s * -0.6f);
                b.Beam(Of(s, Joint.EarLeft), root + new Vector3(s * 0.027f, 0.062f, 0.008f) * size, root + new Vector3(s * 0.058f, 0.13f, 0.03f) * size, 0.062f * size, 0.012f, 0.012f, Ear, s * -0.6f);
                if (river && !piglet)
                {
                    // lange Pinsel, die von den Ohrspitzen nach außen herabhängen
                    Vector3 Tassel(Vector3 p, Vector3 n) => Coat.Pelt(white, p, n, -Vector3.UnitY, 1.2f);
                    var tip2 = root + new Vector3(s * 0.052f, 0.122f, 0.027f) * size;
                    b.Chain(Of(s, Joint.EarLeft), [tip2, tip2 + new Vector3(s * 0.062f, 0.012f, 0.014f), tip2 + new Vector3(s * 0.098f, -0.052f, 0.022f)], [0.022f, 0.012f], Tassel);
                }
                if (elder && s > 0) // ein Riss im rechten Ohr
                    b.Box(Of(s, Joint.EarLeft), root + new Vector3(0.068f, 0.075f, 0.01f), new Vector3(0.03f, 0.02f, 0.03f), (p, _) => Coat.Grain(Coat.Rgb(0x7A4B42), p, 0.2f), 0, s * -0.6f, 0.5f);
                if (!male && !elder && (!wart || piglet)) return;

                // Hauer: unten lang und nach oben gebogen, oben kurz; beim Warzenschwein sind die oberen die großen und schwingen weit nach außen und hoch
                Vector3 T(float x, float y, float z) => H(s * x, y, z);
                Vector3 Tusk(Vector3 p, Vector3 n) => Coat.Grain(Coat.Rgb(0xCFC7B2), p, 0.08f);
                if (wart)
                {
                    float big = male ? 1 : 0.6f;
                    Vector3 From(float x, float y, float z) => T(0.05f + x * big, 0.49f + y * big, -0.735f + z * big);
                    b.Chain(Joint.Head, [From(0, 0, 0), From(0.085f, -0.005f, -0.03f), From(0.15f, 0.05f, -0.05f), From(0.165f, 0.13f, -0.045f), From(0.125f, 0.2f, -0.03f)], [0.042f * big, 0.038f * big, 0.031f * big, 0.023f * big], Tusk);
                    if (male) b.Chain(Joint.Jaw, [T(0.042f, 0.422f, -0.768f), T(0.082f, 0.43f, -0.776f), T(0.096f, 0.478f, -0.78f)], [0.027f, 0.021f], Tusk);
                    return;
                }
                if (elder)
                {
                    // die Hauer des alten Keilers sind lang, gelb und abgenutzt und biegen sich vor den Augen zurück
                    Vector3 Old(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(Coat.Rgb(0xD8CBA6), Coat.Rgb(0x8E7650), Coat.Step(0.55f, 0.45f, p.Y / high)), p, 0.14f);
                    float big = male ? 1 : 0.55f;
                    Vector3 O(float x, float y, float z) => T(0.042f + x * big, 0.42f + y * big, -0.765f + z * big);
                    b.Chain(Joint.Jaw, [O(0, 0, 0), O(0.06f, 0.008f, -0.016f), O(0.092f, 0.07f, -0.032f), O(0.093f, 0.145f, -0.02f), O(0.068f, 0.205f, 0.012f)], [0.042f * big + 0.004f, 0.038f * big, 0.031f * big, 0.021f * big], Old);
                    b.Chain(Joint.Head, [T(0.05f, 0.478f, -0.728f), T(0.1f, 0.468f, -0.735f), T(0.116f, 0.515f, -0.73f)], [0.036f * big, 0.028f * big], Old);
                    return;
                }
                b.Chain(Joint.Jaw, [T(0.042f, 0.42f, -0.765f), T(0.086f, 0.43f, -0.775f), T(0.1f, 0.487f, -0.785f), T(0.09f, 0.545f, -0.775f)], [0.03f, 0.027f, 0.019f], Tusk);
                b.Chain(Joint.Head, [T(0.05f, 0.475f, -0.735f), T(0.09f, 0.468f, -0.74f), T(0.098f, 0.505f, -0.737f)], [0.027f, 0.021f], Tusk);
            });
        }
        b.Scaled(about, grow, Head);
        SquareEyes(b, about + (H(0.133f, 0.632f, -0.61f) - about) * grow, new Vector2(0.036f, 0.032f) * grow);

        // Schwanz: dünn, mit dunkler Quaste
        Vector3 Tail(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(fur, dark, 0.6f), p, n, -Vector3.UnitY);
        b.Chain(Joint.Tail, [V(0, 0.65f, 0.475f), V(0, 0.61f, 0.527f), V(0, 0.525f, 0.537f)], [0.036f, 0.031f], Tail);
        b.Chain(Joint.TailTip, [V(0, 0.555f, 0.535f), V(0, 0.44f, 0.54f)], [0.026f], Tail);
        b.Beam(Joint.TailTip, V(0, 0.46f, 0.54f), V(0, 0.36f, 0.542f), 0.052f, 0.024f, 0.022f, (p, n) => Coat.Pelt(dark, p, n, -Vector3.UnitY, 1.3f));

        // Beine: Schulter und Keule als Platten, darunter kurze dunkle Läufe und zwei Klauen je Fuß
        Vector3 LegCoat(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(piglet || wart ? Coat.Mix(fur, dark, 0.45f) : dark, fur, 0.3f * Coat.Noise(p, 9, 2));
            return Coat.Mix(Coat.Pelt(c, p, n, -Vector3.UnitY), Body(p, n), Coat.Step(0.34f, 0.5f, p.Y / high + 0.05f * Coat.Noise(p, 12)));
        }
        float leg = (male ? 1.05f : piglet ? 0.84f : 0.95f) * (wart ? 0.88f : 1);
        FigureBuilder.Both(s =>
        {
            Vector3 L(float x, float y, float z) => V(s * x * (wart && !piglet ? w + 0.01f : 0.35f + 0.65f * w), y, z);
            void Leg(Joint joint, Vector3 from, Vector3 to, float width, float front, float behind, float shine = 1) => b.Beam(joint, from, to, width * leg, front * leg, behind * leg, (p, n) => LegCoat(p, n) * shine);
            void Hoof(Joint foot, float z)
            {
                var at = L(0.123f, 0, z);
                b.Beam(foot, at + new Vector3(0, 0.115f, 0.004f) * leg, at + new Vector3(0, 0.035f, -0.022f) * leg, 0.105f * leg, 0.047f * leg, 0.045f * leg, LegCoat); // Fessel
                foreach (int toe in new[] { -1, 1 })
                    b.Box(foot, at + new Vector3(toe * 0.0255f, 0.0255f, -0.036f) * leg, new Vector3(0.044f, 0.049f, 0.105f) * leg, (p, _) => Coat.Grain(black, p, 0.2f), 0, toe * -0.09f);
            }
            var (up, low, foot) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeftFoot));
            Leg(up, L(0.216f, 0.715f, -0.13f), L(0.197f, 0.36f, -0.26f), 0.096f, 0.1f, 0.115f, 1.12f);
            Leg(up, L(0.142f, 0.47f, -0.24f), L(0.127f, 0.185f, -0.238f), 0.13f, 0.071f, 0.072f);
            Leg(low, L(0.125f, 0.235f, -0.238f), L(0.123f, 0.08f, -0.238f), 0.099f, 0.052f, 0.053f);
            Hoof(foot, -0.24f);
            (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
            Leg(up, L(0.182f, 0.64f, 0.415f), L(0.168f, 0.33f, 0.325f), 0.1f, 0.13f, 0.11f, 1.12f);
            Leg(up, L(0.138f, 0.48f, 0.325f), L(0.125f, 0.19f, 0.405f), 0.124f, 0.073f, 0.072f);
            Leg(low, L(0.124f, 0.24f, 0.405f), L(0.123f, 0.08f, 0.374f), 0.097f, 0.05f, 0.052f);
            Hoof(foot, 0.372f);
        });

        return b.Build(new Gait(GaitKind.Walker) { LegLength = 0.47f * high, Stride = piglet ? 0.55f : 0.74f, Graze = (piglet ? -0.47f : -0.68f, -0.2f), RunNeck = -0.12f, TailSwing = 0.45f, TailRun = wart ? 2.75f : 2.3f, Flex = 0.09f, Strike = StrikeKind.Hook }, Livestock.Scale(variant) * (float)Breeds.Of(EntityKind.Pig, breed)!.Size);
    }
}
