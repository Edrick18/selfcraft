using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Bären, alle nach einem Bauplan: ein Klotz mit tief getragenem Kopf, langen Fransen an Bauch und Kehle, dicken Beinen, breiten Tatzen mit
    /// einzelnen Krallen; sie gehen schwer, mit kurzen Schritten. Der Braunbär hat hohe Schultern und helle Striche auf dem Rücken. Der Schwarzbär ist
    /// schwarz und ohne Buckel, das Gesicht gerade und hell, die Ohren länger. Der Eisbär ist gestreckt, mit langem Hals, schmalem Kopf und kleinen
    /// Ohren. Weibchen sind schmaler, Junge gedrungen mit großem Kopf.
    /// </summary>
    private static Figure Bear(byte variant, byte breed)
    {
        var b = new FigureBuilder();
        bool male = variant == Livestock.Male, cub = Livestock.IsYoung(variant), black = breed == Breeds.Black, polar = breed == Breeds.Polar;
        Vector3 Hue(int bull, int cow, int young) => Coat.Rgb(cub ? young : male ? bull : cow);
        var back = black ? Hue(0x1D1B1D, 0x242021, 0x282324) : polar ? Hue(0xDDD4BC, 0xE4DDCA, 0xEAE5D6) : Hue(0x453326, 0x574030, 0x4D3A2C);
        var dark = black ? Hue(0x100F10, 0x151314, 0x181516) : polar ? Hue(0xB9AB88, 0xC4B898, 0xCFC5AC) : Hue(0x281E18, 0x35271E, 0x2F241C);
        var tips = black ? Hue(0x3A373B, 0x463D3A, 0x443C3A) : polar ? Hue(0xF1EBDB, 0xF5F0E3, 0xF8F5EC) : Hue(0x7D6248, 0x967557, 0x84694F);
        var snout = black ? Hue(0x8A6A48, 0x8F7050, 0x9A7B58) : polar ? Hue(0xCFC4A8, 0xD6CCB4, 0xDDD5C1) : Hue(0x775E45, 0x836A4E, 0x8A7053);
        var ring = polar ? Coat.Rgb(0x5A5145) : dark; // dunkler Rand ums Auge
        var horn = Coat.Rgb(0x1B1614);

        // Weibchen und Junge aus denselben Balken, schmaler und enger zusammengerückt
        float w = (black ? 0.95f : 1) * (cub ? 0.97f : male ? 1 : 0.93f), fat = (black ? 0.95f : 1) * (cub ? 0.9f : male ? 1 : 0.95f), far = cub ? 0.8f : polar ? 1.06f : 1;
        Vector3 V(float x, float y, float z) => new(x * w, y, z * far);
        void B(Joint joint, Vector3 from, Vector3 to, float width, float up, float down, Paint paint) => b.Beam(joint, V(from.X, from.Y, from.Z), V(to.X, to.Y, to.Z), width * w, up * fat, down * fat, paint);

        // Der Kopf ist um den Halsansatz verschoben und vergrößert; seine Farben misst er an der Stelle, die er beim Braunbären hätte
        float grow = cub ? 1.36f : male ? 1 : 0.95f, wide = polar ? 0.86f : 1;
        var middle = new Vector3(0, 0.95f, -0.84f);
        var about = V(0, 0.95f, -0.84f) + (polar ? new Vector3(0, 0.02f, cub ? -0.06f : -0.1f) : black ? new Vector3(0, 0.02f, 0) : Vector3.Zero);
        Vector3 H(float x, float y, float z) => about + new Vector3(x * wide, y, z) - middle;
        Vector3 Grown(Vector3 p) => about + (p - about) * grow;
        Vector3 At(Vector3 p) => middle + (p - about) / grow is var a ? a with { X = a.X / wide } : default;

        Spine(b, body: V(0, 0.86f, 0), neck: V(0, 0.98f, -0.56f), head: about, jaw: Grown(H(0, 0.82f, -1.0f)), eyes: Grown(H(0, 0.98f, -1.02f)),
            ear: Grown(H(0.17f, 1.08f, -0.88f)), tail: V(0, 1.03f, 0.79f), tailTip: V(0, 0.96f, 0.86f));
        LegPivots(b, Joint.FrontLeft, V(0.28f, 0.95f, -0.46f), V(0.285f, 0.57f, -0.49f), V(0.285f, 0.14f, -0.54f));
        LegPivots(b, Joint.BackLeft, V(0.27f, 0.88f, 0.42f), V(0.285f, 0.55f, 0.47f), V(0.285f, 0.18f, 0.38f));

        // Fell: lange Striche nach unten, auf dem Rücken helle Haarspitzen, zum Bauch hin dunkel
        float shine = black ? 0.6f : 1; // Schwarz glänzt nur
        Vector3 Body(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(back, dark, Coat.Step(0.95f, 0.55f, p.Y + 0.12f * Coat.Noise(p, 9)) * 0.7f);
            float top = Coat.Step(0.4f, 0.9f, n.Y) * 0.55f + Coat.Step(1.06f, 1.28f, p.Y + 0.1f * Coat.Noise(p, 10, 1)) * 0.25f;
            c = Coat.Mix(c, tips, shine * top * (0.55f + 0.8f * Coat.Noise(p with { Z = p.Z * 0.35f }, 14, 2)));
            return Coat.Pelt(c, p, n, n.Y > 0.5f ? Vector3.UnitZ : new Vector3(0, -1, 0.2f), 1.35f);
        }
        if (black)
        {
            // gerader Rücken, hinten am höchsten
            B(Joint.Body, new(0, 0.875f, 0.8f), new(0, 0.93f, 0.24f), 0.72f, 0.3f, 0.36f, Body);
            B(Joint.Body, new(0, 0.9f, 0.42f), new(0, 0.905f, -0.06f), 0.765f, 0.325f, 0.375f, Body);
            B(Joint.Body, new(0, 0.885f, 0.08f), new(0, 0.9f, -0.42f), 0.78f, 0.322f, 0.385f, Body);
            B(Joint.Body, new(0, 0.945f, -0.2f), new(0, 0.86f, -0.69f), 0.62f, 0.262f, 0.31f, Body);
        }
        else if (polar)
        {
            // langer Rumpf, die Kruppe höher als die Schultern
            B(Joint.Body, new(0, 0.885f, 0.8f), new(0, 0.935f, 0.24f), 0.73f, 0.305f, 0.36f, Body);
            B(Joint.Body, new(0, 0.9f, 0.42f), new(0, 0.905f, -0.06f), 0.765f, 0.335f, 0.38f, Body);
            B(Joint.Body, new(0, 0.885f, 0.08f), new(0, 0.925f, -0.42f), 0.775f, 0.325f, 0.395f, Body);
            B(Joint.Body, new(0, 0.965f, -0.2f), new(0, 0.9f, -0.72f), 0.6f, 0.265f, 0.32f, Body);
        }
        else
        {
            B(Joint.Body, new(0, 0.85f, 0.8f), new(0, 0.9f, 0.24f), 0.72f, 0.28f, 0.35f, Body); // Kruppe
            B(Joint.Body, new(0, 0.88f, 0.42f), new(0, 0.905f, -0.06f), 0.765f, 0.315f, 0.375f, Body); // Bauch
            B(Joint.Body, new(0, 0.88f, 0.08f), new(0, 0.965f, -0.4f), 0.79f, 0.345f, 0.415f, Body); // Schultern, der höchste Punkt
            B(Joint.Body, new(0, 1.035f, -0.2f), new(0, 0.86f, -0.7f), 0.63f, 0.272f, 0.33f, Body); // Nacken und Brust, fällt zum Kopf ab
        }
        float belly = 0.375f * (1 - fat), shaggy = cub ? 0.7f : black ? 0.85f : 1; // ein schlankerer Bauch liegt höher
        FigureBuilder.Both(s =>
        {
            Vector3 F(float x, float y, float z) => V(s * x, y + belly, z);
            b.Fringe(Joint.Body, F(0.366f, 0.53f, 0.38f), F(0.366f, 0.545f, -0.02f), -Vector3.UnitY, 0.17f * shaggy, Body, 1.3f);
            b.Fringe(Joint.Body, F(0.3f, 0.53f, 0.36f), F(0.3f, 0.55f, -0.36f), new(s * 0.1f, -1, 0), 0.17f * shaggy, Body, 0.8f);
            b.Fringe(Joint.Body, F(0.375f, 0.51f, 0.0f), F(0.375f, 0.565f, -0.4f), -Vector3.UnitY, 0.16f * shaggy, Body, 1.25f);
        });

        // Hals: dick, fällt zum Kopf hin ab; an der Kehle hängen Zotteln. Junge Braunbären tragen einen hellen Kragen
        bool collar = cub && !black && !polar;
        Vector3 Neck(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(Coat.Mix(back, tips, Coat.Step(0.4f, 0.9f, n.Y) * 0.35f * shine), dark, Coat.Step(1.0f, 0.78f, p.Y) * 0.7f);
            if (collar) c = Coat.Mix(c, Coat.Rgb(0xB49C7C), Coat.Step(0.1f, 0.05f, MathF.Abs(p.Z + 0.5f + 0.05f * Coat.Noise(p, 9))) * 0.75f);
            return Coat.Pelt(c, p, n, new Vector3(0, -1, 0.4f), 1.35f);
        }
        if (polar)
        {
            float end = about.Z / far - 0.05f;
            B(Joint.Neck, new(0, 0.98f, -0.5f), new(0, 0.975f, end), 0.42f, 0.175f, 0.225f, Neck);
            B(Joint.Neck, new(0, 0.95f, -0.62f), new(0, 0.965f, end + 0.05f), 0.345f, 0.165f, 0.235f, Neck);
        }
        else B(Joint.Neck, new(0, 0.97f, -0.5f), new(0, 0.94f, -0.9f), black ? 0.49f : 0.46f, 0.18f, 0.25f, Neck);
        if (!polar)
        {
            FigureBuilder.Both(s => b.Fringe(Joint.Neck, V(s * 0.2f, 0.71f, -0.62f), V(s * 0.19f, 0.7f, -0.9f), new(0, -1, -0.1f), 0.17f * shaggy, Neck, 1.2f));
            b.Fringe(Joint.Neck, V(-0.15f, 0.71f, -0.885f), V(0.15f, 0.71f, -0.885f), new(0, -1, -0.15f), 0.13f * shaggy, Neck, 1);
        }

        // Kopf: breiter Schädel, davor die schmale helle Schnauze mit eigenem Kiefer
        Vector3 Face(Vector3 p, Vector3 n)
        {
            var a = At(p);
            var c = Coat.Mix(back, tips, Coat.Step(0.4f, 0.9f, n.Y) * 0.45f * shine);
            c = Coat.Mix(c, dark, Coat.Step(0.88f, 0.79f, a.Y) * 0.5f);
            if (black && n.Z < -0.5f) c = Coat.Mix(c, snout, Coat.Step(0.95f, 0.9f, a.Y) * 0.7f); // helles Gesicht bis zu den Augen
            c = Coat.Mix(c, ring, Coat.Step(0.075f, 0.035f, new Vector2(a.Z + 1.03f, a.Y - 0.98f).Length()) * 0.6f);
            return Coat.Pelt(c, p, n, new Vector3(0, -0.5f, 1), 1.1f);
        }
        float pale = black ? 0.35f : 0.75f; // so weit reicht das Fell des Kopfs auf die Schnauze
        Vector3 Snout(Vector3 p, Vector3 n) =>
            Coat.Pelt(Coat.Mix(snout, back, Coat.Step(-1.16f, -1.06f, At(p).Z) * pale + Coat.Step(0.4f, 0.9f, n.Y) * 0.25f), p, n, Vector3.UnitZ, 0.8f);
        b.Scaled(about, grow, () =>
        {
            void Part(Joint joint, Vector3 from, Vector3 to, float width, float up, float down, Paint paint) => b.Beam(joint, H(from.X, from.Y, from.Z), H(to.X, to.Y, to.Z), width * wide, up, down, paint);
            float dish = black || polar ? 0.02f : 0; // gerades Profil statt der Mulde vor der Stirn
            Part(Joint.Head, new(0, 0.95f, -0.78f), new(0, 0.935f, -1.08f), 0.385f, 0.155f - dish, 0.165f, Face); // Schädel
            Part(Joint.Head, new(0, 0.9f, -0.8f), new(0, 0.885f, -0.975f), polar ? 0.415f : 0.44f, 0.085f, 0.13f, Face); // Backen
            Part(Joint.Head, new(0, 0.945f + dish, -1.05f), new(0, 0.865f, -1.27f), 0.19f, 0.07f, 0.068f + dish, Snout);
            Part(Joint.Head, new(0, 0.862f, -1.2f), new(0, 0.832f, -1.305f), 0.142f, 0.05f, 0.03f, Snout);
            Part(Joint.Head, new(0, 0.865f, -1.29f), new(0, 0.857f, -1.32f), 0.09f, 0.026f, 0.028f, (p, _) => Coat.Grain(horn, p)); // Nase
            Part(Joint.Jaw, new(0, 0.82f, -1.0f), new(0, 0.785f, -1.25f), 0.128f, 0.035f, 0.035f, (p, n) => Snout(p, n) * 0.72f);
            float ear = black ? 0.145f : polar ? 0.095f : cub ? 0.13f : 0.12f, tall = black ? 0.135f : polar ? 0.09f : 0.12f, root = black ? 1.09f : 1.07f; // Länge ab dem Schädel
            FigureBuilder.Both(s =>
                b.Box(Of(s, Joint.EarLeft), H(s * 0.165f, root + tall / 2, -0.885f), new(ear, tall, black ? 0.08f : 0.055f), (p, n) =>
                {
                    var a = At(p);
                    bool inside = n.Z < -0.5f && MathF.Abs(MathF.Abs(a.X) - 0.165f) < 0.3f * ear / wide && a.Y < root + 0.75f * tall;
                    return Coat.Pelt(inside ? Coat.Mix(snout, dark, 0.5f) : Coat.Mix(back, dark, 0.35f), p, n, Vector3.UnitY, 1);
                }, 0.08f, -s * 0.2f, -s * 0.18f));
        });
        SquareEyes(b, Grown(H(0.1935f, 0.975f, -1.035f)), new Vector2(0.05f, 0.05f) * (cub ? 1.25f : 1));

        // Stummelschwanz
        B(Joint.Tail, new(0, 1.05f, 0.78f), new(0, 0.93f, 0.87f), 0.13f, 0.045f, 0.045f, (p, n) => Body(p, n) * 0.92f);

        // Beine: Schulter und Keule als Platten außen, darunter Säulen; breite Tatzen mit einzelnen Krallen
        Vector3 LegCoat(Vector3 p, Vector3 n)
        {
            var c = Coat.Mix(dark, back, Coat.Step(0.4f, 1.0f, p.Y + 0.1f * Coat.Noise(p, 9)));
            if (p.Y < 0.13f && n.Y < 0.5f) c *= polar ? 0.9f : 0.8f;
            c = Coat.Mix(c, tips, (Coat.Step(0.4f, 0.9f, n.Y) * 0.4f + Coat.Step(0.85f, 1.12f, p.Y) * 0.22f) * shine);
            return Coat.Pelt(c, p, n, -Vector3.UnitY, 1.35f);
        }
        float claw = black || cub ? 0.75f : polar ? 0.7f : 1, paw = polar ? 1.08f : cub ? 1.06f : 1; // kurze Krallen zum Klettern, lange zum Graben
        void Claws(int s, Joint foot, float z)
        {
            Vector3 Horn(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(Coat.Rgb(0x1C1815), black || polar ? Coat.Rgb(0x34302B) : Coat.Rgb(0x57503F), Coat.Step(z + 0.005f, z - 0.07f, p.Z)), p, 0.15f);
            for (int i = 0; i < 4; i++)
            {
                float x = s * (0.285f * w + (i - 1.5f) * 0.062f * paw), behind = MathF.Abs(i - 1.5f) > 1 ? 0.015f : 0;
                b.Chain(foot, [new(x, 0.068f, z + 0.03f + behind), new(x, 0.06f, z - 0.04f * claw + behind), new(x, 0.02f, z - 0.075f * claw + behind)], [0.027f, 0.022f], Horn);
            }
        }
        FigureBuilder.Both(s =>
        {
            // Vorn und hinten rücken die Beine mit dem Rumpf zusammen, ihre Länge nach vorn bleibt
            void Leg(Joint joint, Vector3 top, Vector3 end, float width, float front, float behind)
            {
                float hip = top.Z < 0 ? -0.44f : 0.47f, move = hip * (far - 1);
                b.Beam(joint, new(s * top.X * w, top.Y, top.Z + move), new(s * end.X * w, end.Y, end.Z + move), width * w, front, behind, LegCoat);
            }
            float Z(float z) => z + (z < 0 ? -0.44f : 0.47f) * (far - 1);
            var (up, low, foot) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeftFoot));
            float high = black || polar ? 1.1f : 1.15f; // das Schulterblatt bleibt unter dem Rücken
            Leg(up, new(0.3575f, high, -0.3f), new(0.3575f, 0.6f, -0.42f), 0.135f, 0.17f, 0.175f);
            Leg(up, new(0.285f, 0.82f, -0.42f), new(0.285f, 0.44f, -0.43f), 0.262f, 0.14f, 0.15f);
            Leg(low, new(0.285f, 0.6f, -0.43f), new(0.285f, 0.115f, -0.44f), 0.245f, 0.13f, 0.14f);
            Leg(foot, new(0.285f, 0.165f, -0.44f), new(0.285f, 0.001f, -0.445f), 0.268f * paw, 0.185f, 0.125f);
            Leg(foot, new(0.285f, 0.09f, -0.6f), new(0.285f, 0.008f, -0.6f), 0.255f * paw, 0.075f, 0.06f); // Zehen
            Claws(s, foot, Z(-0.665f));
            (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
            Leg(up, new(0.345f, 1.03f, 0.49f), new(0.345f, 0.55f, 0.43f), 0.14f, 0.215f, 0.205f);
            Leg(up, new(0.285f, 0.8f, 0.43f), new(0.285f, 0.42f, 0.5f), 0.25f, 0.155f, 0.16f);
            Leg(low, new(0.285f, 0.56f, 0.48f), new(0.285f, 0.125f, 0.515f), 0.234f, 0.125f, 0.135f);
            Leg(foot, new(0.285f, 0.175f, 0.51f), new(0.285f, 0.001f, 0.505f), 0.266f * paw, 0.2f, 0.13f);
            Leg(foot, new(0.285f, 0.09f, 0.33f), new(0.285f, 0.008f, 0.33f), 0.253f * paw, 0.08f, 0.06f);
            Claws(s, foot, Z(0.26f));
        });

        return b.Build(new Gait(GaitKind.Walker)
        {
            LegLength = 0.85f, Stride = cub ? 0.72f : 0.9f, RunNeck = -0.18f, TailSwing = 0.12f, TailRun = 0.2f, Droop = 0.45f, Flex = cub ? 0.09f : 0.05f, Strike = StrikeKind.Paw,
        }, (float)Breeds.Of(EntityKind.Bear, breed)!.Size * (cub ? Livestock.Scale(variant) : male ? 1 : 0.92f));
    }
}
