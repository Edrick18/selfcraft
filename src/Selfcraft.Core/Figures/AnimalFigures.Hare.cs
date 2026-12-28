using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Feldhase: kompakt, mit großem Kopf, hochgewölbtem Rücken und kräftiger Keule. Graubraun mit heller Unterseite, lange Löffel mit schwarzen
    /// Spitzen, weiße Blume. Die Hinterläufe sind im Sitzen gefaltet: Das Sprunggelenk liegt an der Ferse, von dort zeigt der Fuß flach nach
    /// vorn. Beim Hoppeln strecken sie sich nach hinten.
    /// Der Schneehase hat kürzere Löffel und breite Pfoten, im Sommer ist er graubraun, im Winterkleid (<see cref="Livestock.WinterCoat"/>) weiß bis auf die schwarzen Ohrspitzen;
    /// das Wildkaninchen ist grau, klein und rund, mit kurzen Ohren ohne schwarze Spitzen. Der Kaphase ist sandfarben und hell, mit sehr langen
    /// Löffeln, hellem Ring ums Auge, rostrotem Nacken und scharf abgesetzter weißer Unterseite.
    /// </summary>
    /// <summary>
    /// Welche Variante gezeichnet wird: Das Winterkleid hat nur der Schneehase, Junge sehen gleich aus, und im Winterkleid auch die Erwachsenen.
    /// So bleibt das Sammelbild der Figuren klein.
    /// </summary>
    private static byte HareLook(byte variant, byte breed)
    {
        byte coat = breed == Breeds.SnowHare ? (byte)(variant & Livestock.WinterCoat) : (byte)0;
        byte look = Livestock.IsYoung(variant) ? Livestock.Baby : Livestock.Sex(variant) == Livestock.Male && coat == 0 ? Livestock.Male : Livestock.Female;
        return (byte)(look | coat);
    }

    private static Figure Hare(byte variant, byte breed)
    {
        bool snow = breed == Breeds.SnowHare, white1 = snow && (variant & Livestock.WinterCoat) != 0, rabbit = breed == Breeds.Rabbit, cape = breed == Breeds.CapeHare;
        bool young = Livestock.IsYoung(variant), buck = Livestock.Sex(variant) == Livestock.Male;
        float headSize = young ? 1.18f : 1; // Junge haben einen großen Kopf
        var b = new FigureBuilder();
        var back = Coat.Rgb(white1 ? 0xE9E7E0 : snow ? 0x6A6055 : rabbit ? 0x6E675C : cape ? 0x93784F : 0x64533E);
        var flank = Coat.Rgb(white1 ? 0xF1EFE9 : snow ? 0x8D8275 : rabbit ? 0x8E8575 : cape ? 0xB89C72 : 0x8C785D);
        var dark = Coat.Rgb(white1 ? 0xCBC8BF : snow ? 0x443C34 : rabbit ? 0x47423A : cape ? 0x5C4830 : 0x3F3426);
        var belly = Coat.Rgb(white1 ? 0xF7F6F2 : snow ? 0xD3CCC0 : rabbit ? 0xD0CABD : cape ? 0xE9DDBF : 0xCDC2AA);
        var white = Coat.Rgb(0xE2DCCD);
        var black = Coat.Rgb(0x211C18);
        var (cream, rust) = (Coat.Rgb(0xF2EAD3), Coat.Rgb(0xB36A35)); // Augenring und Nacken des Kaphasen
        if (buck) (back, flank) = (Coat.Mix(back, dark, 0.3f), Coat.Mix(flank, dark, 0.12f)); // der Rammler ist dunkler

        Spine(b, body: new(0, 0.17f, 0.02f), neck: new(0, 0.25f, -0.11f), head: new(0, 0.33f, -0.16f), jaw: new(0, 0.3f, -0.2f), eyes: new(0, 0.36f, -0.22f),
            ear: new(0.036f, 0.41f, -0.15f), tail: new(0, 0.135f, 0.2f), tailTip: new(0, 0.18f, 0.25f));
        const float leg = 0.18f; // Höhe von Schulter und Hüfte; die Gelenke liegen, wo die Bewegung sie erwartet
        var (fore, hind) = (AnimalMotion.HopFront, AnimalMotion.HopHind);
        LegPivots(b, Joint.FrontLeft, AnimalMotion.Limb.At(fore.Hip, 0.05f, leg), AnimalMotion.Limb.At(fore.Knee, 0.048f, leg), AnimalMotion.Limb.At(fore.Foot, 0.047f, leg));
        LegPivots(b, Joint.BackLeft, AnimalMotion.Limb.At(hind.Hip, 0.085f, leg), AnimalMotion.Limb.At(hind.Knee, 0.095f, leg), AnimalMotion.Limb.At(hind.Foot, 0.093f, leg));

        // Wildfarben: Rücken dunkel, nach unten heller, dazwischen einzelne dunkle und helle Bildpunkte
        Vector3 Agouti(Vector3 c, Vector3 p, Vector3 n, Vector3 flow, float strength = 1)
        {
            float speck = Coat.Hash((int)MathF.Floor(p.X * 32), (int)MathF.Floor(p.Y * 32), (int)MathF.Floor(p.Z * 32));
            c = speck > 0.84f ? Coat.Mix(c, dark, 0.3f * strength) : speck < 0.13f ? Coat.Mix(c, belly, 0.2f * strength) : c;
            return Coat.Pelt(c, p, n, flow, strength);
        }
        Vector3 Body(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(flank, back, Coat.Step(0.19f, 0.27f, p.Y + 0.05f * Coat.Noise(p, 16)));
            c = Coat.Mix(c, dark, Coat.Step(0.5f, 0.95f, n.Y) * 0.25f);
            c = Coat.Mix(c, belly, Coat.Step(0.19f, 0.11f, p.Y + 0.05f * Coat.Noise(p, 16, 1)) * 0.8f);
            // Kaphase: weiße Unterseite mit klarem Rand, dunkle Sprenkel auf dem Rücken
            if (cape) c = Coat.Mix(Coat.Mix(c, dark, Coat.Step(0.62f, 0.75f, Coat.Noise(p, 30, 3)) * Coat.Step(0.2f, 0.26f, p.Y) * 0.55f), cream, Coat.Step(0.175f, 0.15f, p.Y + 0.035f * Coat.Noise(p, 16, 1)));
            return Agouti(c, p, n, new Vector3(0, -0.4f, 1));
        }
        b.Beam(Joint.Body, new(0, 0.135f, 0.195f), new(0, 0.225f, 0.02f), 0.196f, 0.085f, 0.1f, Body); // Hinterteil, steigt zum Rücken an
        b.Beam(Joint.Body, new(0, 0.225f, 0.07f), new(0, 0.215f, -0.13f), 0.18f, 0.085f, 0.115f, Body); // Brustkorb
        b.Beam(Joint.Body, new(0, 0.19f, -0.09f), new(0, 0.215f, -0.17f), 0.142f, 0.06f, 0.085f, Body); // Vorderbrust

        // Hals: kurz, die Kehle hell
        b.Beam(Joint.Neck, new(0, 0.225f, -0.085f), new(0, 0.34f, -0.165f), 0.112f, 0.05f, 0.055f, (p, n) =>
            Agouti(cape && n.Z > -0.1f && p.Y > 0.27f ? Coat.Mix(flank, rust, 0.75f) : Coat.Mix(flank, cape ? cream : belly, Coat.Step(-0.2f, -0.7f, n.Z) * (cape ? 0.9f : 0.6f)), p, n, new Vector3(0, -1, 0.4f)));

        // Kopf: groß und klotzig, stumpfe Schnauze, eigener Kiefer
        Vector3 Face(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(flank, back, Coat.Step(0.3f, 0.9f, n.Y) * 0.8f);
            c = Coat.Mix(c, belly, Coat.Step(0.345f, 0.3f, p.Y) * 0.8f);
            float eye = new Vector2(p.Z + 0.222f, p.Y - 0.362f).Length();
            if (cape)
            {
                // breiter weißer Augenring und ein heller Streif von dort zur Nase
                if (MathF.Abs(n.X) > 0.5f) c = Coat.Mix(c, cream, Coat.Step(0.058f, 0.048f, eye));
                if (MathF.Abs(n.X) > 0.5f && p.Z < -0.24f) c = Coat.Mix(c, cream, Coat.Step(0.02f, 0.012f, MathF.Abs(p.Y - 0.352f + (p.Z + 0.25f) * -0.25f)));
            }
            else c = Coat.Mix(c, belly, Coat.Step(0.05f, 0.025f, eye) * 0.6f);
            return Agouti(c, p, n, new Vector3(0, 0, 1), 0.7f);
        }
        b.Beam(Joint.Head, new(0, 0.355f, -0.115f), new(0, 0.345f, -0.265f), 0.142f * headSize, 0.062f, 0.066f, Face); // Schädel
        b.Beam(Joint.Head, new(0, 0.355f, -0.24f), new(0, 0.318f, -0.335f), 0.094f, 0.038f, 0.036f, (p, n) => Coat.Mix(Face(p, n), belly, Coat.Step(-0.28f, -0.33f, p.Z) * 0.5f)); // Schnauze
        b.Beam(Joint.Head, new(0, 0.338f, -0.325f), new(0, 0.333f, -0.345f), 0.042f, 0.014f, 0.016f, (p, _) => Coat.Grain(Coat.Rgb(0x3B2722), p)); // Nase
        b.Beam(Joint.Jaw, new(0, 0.288f, -0.19f), new(0, 0.278f, -0.305f), 0.078f, 0.022f, 0.018f, (p, n) => Coat.Pelt(belly, p, n, Vector3.UnitZ, 0.6f));
        SquareEyes(b, new Vector3(0.071f * headSize, 0.362f, -0.222f), new Vector2(0.036f, 0.044f), Coat.Rgb(0x3A2413));

        // Löffel: lange Platten in zwei Stücken, innen hell, die Spitzen schwarz
        FigureBuilder.Both(s =>
        {
            var root = new Vector3(s * 0.036f, 0.4f, -0.148f);
            var lean = new Vector3(s * 0.05f, 0.2f, 0.07f) * (rabbit ? 0.62f : snow ? 0.78f : cape ? 1.3f : 1);
            Vector3 Ear(Vector3 p, Vector3 n)
            {
                float along = (p.Y - root.Y) / lean.Y;
                if (along > 0.8f && !rabbit) return Coat.Grain(black, p, 0.2f);
                return Agouti(n.Z < -0.5f ? Coat.Mix(Coat.Rgb(white1 ? 0xD9C3B8 : 0xA98A74), belly, Coat.Step(0.2f, 0.6f, along)) : Coat.Mix(back, dark, 0.15f), p, n, Vector3.UnitY, 0.7f);
            }
            var ear = Of(s, Joint.EarLeft);
            b.Beam(ear, root, root + lean * 0.62f, 0.056f, 0.01f, 0.01f, Ear, s * 0.45f);
            b.Beam(ear, root + lean * 0.55f, root + lean * 1.04f, 0.045f, 0.0075f, 0.0075f, Ear, s * 0.45f);
        });

        // Blume: weiß, oben schwarz
        b.Box(Joint.Tail, new(0, 0.16f, 0.225f), new(0.064f, 0.06f, 0.056f), (p, n) => Coat.Pelt(!snow && n.Y > 0.5f && n.Z < 0.1f && MathF.Abs(p.X) < 0.02f ? black : white, p, n, Vector3.UnitY, 0.6f), 0.5f);

        FigureBuilder.Both(s =>
        {
            Vector3 LegCoat(Vector3 p, Vector3 n)
            {
                var c = Coat.Mix(flank, back, Coat.Step(0.16f, 0.24f, p.Y) * 0.7f);
                c = Coat.Mix(c, belly, Coat.Step(0.07f, 0.02f, p.Y) * 0.45f + (n.X * s < -0.5f ? 0.3f : 0));
                return Agouti(c, p, n, -Vector3.UnitY, 0.9f);
            }
            void Leg(Joint joint, Vector3 top, Vector3 end, float width, float front, float behind) => b.Beam(joint, top with { X = s * top.X }, end with { X = s * end.X }, width, front, behind, LegCoat);
            // Vorderläufe: Schulterplatte, schmaler Lauf, Pfote
            float paw = snow ? 1.3f : 1; // Schneeschuhe
            var (up, low, foot) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeftFoot));
            Leg(up, new(0.083f, 0.245f, -0.065f), new(0.08f, 0.115f, -0.105f), 0.038f, 0.036f, 0.046f);
            Leg(up, new(0.056f, 0.17f, -0.1f), new(0.05f, 0.08f, -0.115f), 0.048f, 0.022f, 0.026f);
            Leg(low, new(0.049f, 0.112f, -0.114f), new(0.048f, 0.01f, -0.12f), 0.04f, 0.018f, 0.021f);
            Leg(foot, new(0.048f, 0.032f, -0.13f), new(0.048f, 0.001f, -0.13f), 0.046f * paw, 0.032f * paw, 0.03f);
            // Hinterläufe: die Keule als Platte, sie endet hinten am Sprunggelenk; der lange Fuß liegt flach nach vorn
            (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
            Leg(up, new(0.1f, 0.238f, 0.04f), new(0.106f, 0.07f, 0.115f), 0.06f, 0.066f, 0.074f);
            Leg(up, new(0.1f, 0.11f, 0.085f), new(0.097f, 0.032f, 0.165f), 0.052f, 0.028f, 0.034f);
            b.Beam(low, new(s * 0.096f, 0.026f, 0.198f), new(s * 0.094f, 0.0245f, 0.0f), 0.048f * paw, 0.022f, 0.019f, LegCoat);
            b.Beam(foot, new(s * 0.093f, 0.018f, 0.02f), new(s * 0.093f, 0.017f, -0.045f), 0.054f * paw, 0.016f, 0.016f, LegCoat);
        });

        return b.Build(new Gait(GaitKind.Hopper) { LegLength = leg, Stride = 0.75f, Graze = (-1.07f, 0.45f), TailSwing = 0.12f }, Livestock.Scale(variant) * (float)Breeds.Of(EntityKind.Hare, breed)!.Size);
    }
}
