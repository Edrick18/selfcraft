using System.Numerics;
using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Körperbau einer Hirschrasse gegen den gemeinsamen Bauplan: Größe, Länge der Läufe, Tiefe, Breite und Länge des Rumpfs, wo der Kopf sitzt, Länge
    /// der Schnauze, Größe des Kopfs, Dicke von Hals und Läufen, Breite der Hufe, Größe der Ohren.
    /// </summary>
    private sealed record DeerShape(float Size, float Legs, float Deep, float Wide, float Far, Vector3 Poll, float Snout, float Head, float Neck, float Leg, float Hoof, float Ear);

    // Größen nach dem Leben und den Körpern in Vintage Story (Schulter etwa 0,85, 1,3, 2,0 und 1,1 Blöcke), alles vorläufig von Claude
    private static readonly DeerShape[] DeerShapes =
    [
        new(0.82f, 1, 0.92f, 0.94f, 0.94f, new(0, 1.29f, -0.5f), 0.84f, 1, 0.84f, 0.88f, 0.92f, 1.2f),
        new(1.24f, 1, 1, 1, 1, new(0, 1.3f, -0.56f), 1.08f, 1, 1.02f, 1, 1, 1),
        new(1.65f, 1.17f, 1.08f, 1.06f, 0.95f, new(0, 1.24f, -0.63f), 1.62f, 1.08f, 1.3f, 0.93f, 1.12f, 1.2f),
        new(1.06f, 0.88f, 1.1f, 1.13f, 1, new(0, 1.09f, -0.64f), 1.02f, 1.06f, 1.18f, 1.1f, 1.5f, 0.72f),
        // Wapiti und Gazelle (Content/Wildlife)
        new(1.28f, 1.06f, 1.03f, 1, 1.02f, new(0, 1.33f, -0.56f), 1.14f, 1.03f, 1.08f, 1.04f, 1.05f, 0.95f),
        new(0.87f, 1.12f, 0.84f, 0.8f, 0.9f, new(0, 1.37f, -0.5f), 0.82f, 0.94f, 0.72f, 0.7f, 0.72f, 1.3f),
        // ab Rasse 4, in der Reihenfolge ihrer Nummern: Weißwedel-, Spieß- und Sumpfhirsch, Wasserreh, Pudu, Taruka, Axis-, Südanden- und Damhirsch
        new(1.07f, 1.02f, 0.95f, 0.95f, 0.96f, new(0, 1.31f, -0.52f), 0.96f, 1, 0.9f, 0.9f, 0.92f, 1.15f),
        new(0.7f, 0.93f, 0.95f, 0.98f, 0.92f, new(0, 1.2f, -0.5f), 0.8f, 1.06f, 0.95f, 0.92f, 0.98f, 1),
        new(1.19f, 1.1f, 1, 0.98f, 1, new(0, 1.33f, -0.56f), 1.1f, 1.02f, 1.02f, 0.98f, 1.22f, 1.35f),
        new(0.65f, 0.92f, 0.95f, 1.02f, 0.93f, new(0, 1.22f, -0.5f), 0.8f, 1.05f, 0.9f, 0.96f, 0.98f, 1.35f),
        new(0.5f, 0.74f, 1.02f, 1.08f, 0.86f, new(0, 1.14f, -0.48f), 0.72f, 1.15f, 1.0f, 1.09f, 1.0f, 0.75f),
        new(0.91f, 0.9f, 1.06f, 1.06f, 0.95f, new(0, 1.25f, -0.53f), 0.95f, 1.03f, 1.07f, 1.12f, 1.1f, 1.25f),
        new(0.99f, 1.02f, 0.95f, 0.94f, 0.98f, new(0, 1.32f, -0.53f), 1, 1.01f, 0.92f, 0.9f, 0.92f, 1.1f),
        new(0.92f, 0.88f, 1.06f, 1.06f, 0.95f, new(0, 1.25f, -0.53f), 0.98f, 1.03f, 1.07f, 1.12f, 1.1f, 1.15f),
        new(0.97f, 1, 0.98f, 0.98f, 0.98f, new(0, 1.3f, -0.53f), 0.98f, 1, 1.0f, 0.95f, 0.95f, 1.05f),
        // die weiteren Gazellen und Wapitis (Breeds): Dorkas- und Damagazelle, Roosevelt- und Tule-Wapiti
        new(0.73f, 1.15f, 0.8f, 0.82f, 0.88f, new(0, 1.46f, -0.49f), 0.8f, 0.98f, 0.755f, 0.64f, 0.68f, 1.75f),
        new(1.13f, 1.22f, 0.84f, 0.8f, 0.94f, new(0, 1.6f, -0.52f), 0.92f, 0.875f, 0.745f, 0.66f, 0.72f, 1.1f),
        new(1.43f, 1.02f, 1.1f, 1.07f, 1.02f, new(0, 1.3f, -0.57f), 1.16f, 1.05f, 1.25f, 1.24f, 1.1f, 0.95f),
        new(1.1f, 1.1f, 0.96f, 0.93f, 0.98f, new(0, 1.35f, -0.54f), 1.1f, 1.02f, 0.98f, 0.96f, 1, 1.05f),
    ];

    /// <summary>Zeile von Dorkasgazelle und Roosevelt-Wapiti in <see cref="DeerShapes"/>; die zweite Rasse steht je dahinter.</summary>
    private const int MoreGazelles = 15, MoreElks = 17;

    /// <summary>Fellfarben der weiteren Gazellen und Wapitis, in derselben Reihenfolge.</summary>
    private static readonly DeerCoat[] KinCoats =
    [
        new([0xD9BE94, 0xD6B88A, 0xDCC197], [0xB08A5E, 0xA9774A, 0xB4865A], 0xF0E6CF, 0xF7F3E8), // Dorkasgazelle: blasser Sand
        new([0xD3B493, 0xEDE6D8, 0xF0EADD], [0x9A5230, 0x8E4524, 0x9A4E2B], 0xF3EEE2, 0xFAF7F0), // Damagazelle: weiß mit rostrotem Hals
        new([0x7A5638, 0x6E4E33, 0x7C5A3C], [0x35241A, 0x1F1611, 0x2A1D15], 0xA98A62, 0xD9C298), // Roosevelt-Wapiti: dunkel
        new([0xBC9C72, 0xC2A67E, 0xCBB08A], [0x72573E, 0x5E4630, 0x6E543A], 0xDCC8A2, 0xF1E8D0), // Tule-Wapiti: hell wie trockenes Gras
    ];

    /// <summary>Fellfarben einer der späteren Rassen: Rücken, dunkle Stellen und helle Stellen, je Kitz, Männchen, Weibchen.</summary>
    private sealed record DeerCoat(int[] Back, int[] Dark, int Pale, int White);

    private static readonly DeerCoat[] LaterCoats =
    [
        new([0x9A6C45, 0x8B6245, 0x97704F], [0x5E432E, 0x4A3526, 0x55402E], 0xD7C3A3, 0xF0ECE2), // Weißwedelhirsch
        new([0x8A4D2C, 0x9A4A22, 0xA4542A], [0x54301E, 0x4A2718, 0x5A301D], 0xD2A678, 0xEAD9BE), // Roter Spießhirsch
        new([0xB0683A, 0xAC5A2A, 0xB86C34], [0x3A2417, 0x1E140F, 0x261A13], 0xD9A96E, 0xEDE0C8), // Sumpfhirsch
        new([0xB89262, 0xB18A58, 0xBB9666], [0x7A5D3E, 0x6E5236, 0x7A5E40], 0xDDC7A0, 0xF0E8D6), // Wasserreh
        new([0x7C4A2C, 0x6E3F26, 0x7A482B], [0x3F281B, 0x352015, 0x3F261A], 0xAF7C52, 0xCDAF8A), // Pudu
        new([0x8A7358, 0x76614C, 0x857056], [0x4A3B2C, 0x382C21, 0x443527], 0xCBB89A, 0xEAE3D4), // Taruka
        new([0xAC6A3A, 0xA05C2C, 0xB06A36], [0x5C3820, 0x3F2A1C, 0x5A3822], 0xD9B98C, 0xF4F0E6), // Axishirsch
        new([0x6E5338, 0x554030, 0x624A35], [0x35271A, 0x281D15, 0x31241A], 0xB39A78, 0xE2D6BE), // Südandenhirsch
        new([0xB47C48, 0xA96E3E, 0xB87F4A], [0x5E3E25, 0x3A281A, 0x55381F], 0xDDC29A, 0xF4F0E6), // Damhirsch
    ];

    /// <summary>Tiere nach dem Bauplan des Hirschs mit eigenem Kleid und Kopfschmuck.</summary>
    private enum DeerLook : byte { Deer, Elk, Gazelle }

    /// <summary>
    /// Hirsche, alle nach einem Bauplan mit eigenem Körperbau je Rasse. Das Reh ist klein, fuchsrot und hinten höher als vorn, mit grauem Gesicht, großen Ohren
    /// und weißem Spiegel; der Bock trägt kurze Spieße. Der Rothirsch hat dunkle Läufe, eine Halsmähne und ein Geweih mit vielen Enden. Der Elch steht
    /// schwarzbraun auf hohen hellen Läufen, mit Buckel, langer überhängender Schnauze, Kinnbart und Schaufeln. Das Rentier trägt den Kopf tief, hat eine helle
    /// Mähne und breite Hufe, und auch die Kuh hat ein Geweih. Kitz und Rotwildkalb sind getupft, die Kälber von Elch und Rentier einfarbig.
    /// </summary>
    private static Figure Deer(byte variant, byte breed, DeerLook look = DeerLook.Deer, byte antlers = AntlerGrowth.Full, bool only = false, List<(Vector3, Vector3, Vector3, Vector3)>? solids = null, byte kin = 0)
    {
        bool elk = look == DeerLook.Elk, gazelle = look == DeerLook.Gazelle;
        bool stag = variant == Livestock.Male, fawn = Livestock.IsYoung(variant), roe = breed == 0 && !gazelle, red = breed == Breeds.RedDeer, moose = breed == Breeds.Moose, rein = breed == Breeds.Reindeer;
        bool later = look == DeerLook.Deer && breed >= Breeds.Whitetail;
        bool whitetail = later && breed == Breeds.Whitetail, brocket = later && breed == Breeds.Brocket, marsh = later && breed == Breeds.Marsh, water = later && breed == Breeds.WaterDeer;
        bool pudu = later && breed == Breeds.Pudu, taruca = later && breed == Breeds.Taruca, chital = later && breed == Breeds.Chital, guemal = later && breed == Breeds.Guemal, fallow = later && breed == Breeds.Fallow;
        bool dorcas = gazelle && kin == Breeds.Dorcas, dama = gazelle && kin == Breeds.Dama;
        int more = kin == 0 ? -1 : (gazelle ? MoreGazelles : MoreElks) + kin - 1; // eigene Form einer weiteren Gazelle oder eines weiteren Wapitis
        bool hunched = roe || brocket || water || pudu; // die kleinen sind hinten überbaut wie das Reh
        var shape = DeerShapes[more >= 0 ? more : elk ? 4 : gazelle ? 5 : later ? 6 + breed - Breeds.Whitetail : breed];
        Vector3 Hue(int young, int bull, int cow) => Coat.Rgb(fawn ? young : stag ? bull : cow);
        var own = later ? LaterCoats[breed - Breeds.Whitetail] : more >= 0 ? KinCoats[more - MoreGazelles] : null;
        var back = own is not null ? Hue(own.Back[0], own.Back[1], own.Back[2]) : gazelle ? Hue(0xC59E6E, 0xC19560, 0xC9A26C) : elk ? Hue(0xA07A54, 0xA27A52, 0xAC875E)
            : moose ? Hue(0x7C5338, 0x43342A, 0x54402F) : rein ? Hue(0x4A3A2E, 0x6A5A4B, 0x76675A) : red ? Hue(0x8E6243, 0x87593A, 0x8C674A) : Hue(0x87603F, 0x8C5F3E, 0x936848);
        var dark = own is not null ? Hue(own.Dark[0], own.Dark[1], own.Dark[2]) : gazelle ? Hue(0x5E4532, 0x3E2B1E, 0x4A3424) : elk ? Hue(0x503A28, 0x35251A, 0x45321F)
            : moose ? Hue(0x523626, 0x211A16, 0x2C221B) : rein ? Hue(0x2E2520, 0x3B312A, 0x443931) : red ? Hue(0x453528, 0x33271F, 0x453528) : Hue(0x5E432E, 0x5B4431, 0x634B37);
        var pale = own is not null ? Coat.Rgb(own.Pale) : gazelle ? Coat.Rgb(0xE6D8BA) : elk ? Coat.Rgb(0xC9AD82)
            : moose ? Hue(0x9A7252, 0x9C8E7C, 0xA59785) : rein ? Hue(0x7A6654, 0xCFC5B4, 0xCBC0AE) : Coat.Rgb(red ? 0xB39C7C : 0xCDB08A);
        var white = Coat.Rgb(own is not null ? own.White : gazelle ? 0xF2EDE0 : elk ? 0xE8DAB9 : red ? 0xDDCDB0 : 0xE9E3D6);
        var grey = Coat.Rgb(0x7E7468); // Gesicht des Rehs

        // Pelz und Bildpunkte so fein wie bei den Blöcken, auch an den Großen
        float grain = MathF.Max(1, shape.Size);
        var b = new FigureBuilder { Texels = (int)MathF.Round(32 * grain), Muted = only };
        Vector3 Pelt(Vector3 c, Vector3 p, Vector3 n, Vector3 flow, float strength = 1) => Coat.Pelt(c, p * grain, n, flow, strength);
        // Die rauen Kleider von Wasserreh, Pudu, Taruka und Südandenhirsch zeigen einzelne helle Strähnen
        Vector3 Rough(Vector3 c, Vector3 p, Vector3 n, Vector3 flow) => water || pudu || taruca || guemal
            ? Coat.Strands(c, Coat.Rgb(water ? 0xDCC79E : pudu ? 0xB7804F : taruca ? 0xBBA98C : 0x9C7C58), p * grain, n, flow, water ? 0.18f : 0.14f) : c;
        Vector3 Horn(Vector3 c, Vector3 p, float strength = 0.12f) => Coat.Grain(c, p * grain, strength);

        // Bauplan → Rasse: unter dem Bauch zählt die Länge der Läufe, darüber die Tiefe des Rumpfs
        const float Belly = 0.7f;
        float w = shape.Wide * (stag ? 1.09f : fawn ? 0.88f : 1), deep = shape.Deep * (fawn ? 0.93f : 1), legs = shape.Legs;
        float Y(float y) => y < Belly ? y * legs : Belly * legs + (y - Belly) * deep;
        Vector3 M(float x, float y, float z) => new(x * w, Y(y), z * shape.Far);
        Vector3 Plan(Vector3 p) => new(p.X / w, p.Y < Belly * legs ? p.Y / legs : Belly + (p.Y - Belly * legs) / deep, p.Z / shape.Far); // zurück: Farben messen am Bauplan
        void Trunk(Joint joint, Vector3 from, Vector3 to, float width, float up, float down, Paint paint) =>
            b.Beam(joint, M(from.X, from.Y, from.Z), M(to.X, to.Y, to.Z), width * w, up * deep, down * deep, paint);

        var poll = shape.Poll;
        var neck = M(0, 0.94f, -0.34f);
        float grow = shape.Head * (fawn ? 1.26f : stag ? 1.06f : 1), snout = shape.Snout * (fawn ? 0.7f : 1);
        var middle = new Vector3(0, 1.29f, -0.55f);
        Vector3 H(float x, float y, float z) => poll + new Vector3(x, y, z) - middle;
        Vector3 Grown(Vector3 p) => poll + (p - poll) * grow;
        Spine(b, body: M(0, 0.86f, 0), neck, head: poll, jaw: Grown(H(0, 1.26f, -0.62f)), eyes: Grown(H(0, 1.35f, -0.625f)),
            ear: Grown(H(0.07f, 1.39f, -0.55f)), tail: M(0, 0.97f, 0.47f), tailTip: M(0, 0.87f, 0.51f));
        LegPivots(b, Joint.FrontLeft, M(0.105f, 0.8f, -0.28f), M(0.105f, 0.42f, -0.29f), M(0.105f, 0.1f, -0.28f));
        LegPivots(b, Joint.BackLeft, M(0.105f, 0.82f, 0.3f), M(0.11f, 0.43f, 0.43f), M(0.11f, 0.1f, 0.39f));

        // Rumpf: Farben gemessen am Bauplan
        Vector3 Body(Vector3 at, Vector3 n)
        {
            var p = Plan(at);
            float y = p.Y + 0.05f * Coat.Noise(p, 12);
            var c = Coat.Mix(back, back * 1.18f, Coat.Step(0.6f, 1f, n.Y));
            if (roe || later) c = Coat.Mix(c, pale, Coat.Step(0.76f, 0.66f, y) * (marsh || pudu || guemal ? 0.25f : chital || fallow ? 0.9f : 0.6f)); // heller Bauch
            if (whitetail) c = Coat.Mix(c, white, Coat.Step(0.72f, 0.66f, y) * 0.85f); // weiß unter dem Leib
            else if (rein) c = Coat.Mix(Coat.Mix(c, pale, Coat.Step(0.88f, 0.84f, y) * Coat.Step(0.74f, 0.79f, y) * 0.5f), dark, Coat.Step(0.79f, 0.72f, y) * 0.75f); // heller Streif an der Flanke
            else if (dama) c = Coat.Mix(c, dark, Coat.Step(0.04f, -0.2f, p.Z + 0.1f * (Coat.Noise(p, 9, 1) - 0.5f)) * Coat.Step(0.84f, 0.9f, y) * 0.95f); // rostroter Widerrist, sonst weiß
            else if (dorcas) c = Coat.Mix(Coat.Mix(c, dark, Coat.Step(0.775f, 0.795f, y) * Coat.Step(0.85f, 0.83f, y) * 0.8f), white, Coat.Step(0.8f, 0.76f, y)); // nur ein schmaler rötlicher Streif
            else if (gazelle) c = Coat.Mix(Coat.Mix(c, dark, Coat.Step(0.775f, 0.8f, y) * Coat.Step(0.875f, 0.85f, y)), white, Coat.Step(0.8f, 0.76f, y)); // dunkler Flankenstreif über weißem Bauch
            else c = Coat.Mix(c, dark, Coat.Step(0.82f, 0.64f, y) * 0.85f);
            if (moose) c = Coat.Mix(c, back * 1.5f, Coat.Step(1.0f, 1.1f, y) * Coat.Noise(p with { Z = p.Z * 0.4f }, 16, 2) * 0.5f); // graue Haarspitzen auf dem Buckel
            float line = later ? chital ? 0.8f : fallow ? 1 : marsh ? 0.3f : 0 : !roe && !gazelle ? 0.6f : 0; // Aalstrich
            c = Coat.Mix(c, dark, Coat.Step(0.6f, 1f, n.Y) * Coat.Step(0.05f, 0.02f, MathF.Abs(p.X)) * line);
            if (red && stag) c = Coat.Mix(c, dark, Coat.Step(-0.26f, -0.42f, p.Z + 0.06f * Coat.Noise(p, 10, 1)) * 0.8f); // Übergang zur Mähne
            if (rein && !fawn) c = Coat.Mix(c, pale, Coat.Step(-0.2f, -0.4f, p.Z + 0.08f * Coat.Noise(p, 9, 1)) * Coat.Step(0.74f, 0.8f, y) * 0.8f);
            // Tupfen: Kitze bei den meisten, beim Axis- und beim Damhirsch auch die Großen
            if ((chital || fallow || fawn && (roe || red || whitetail || marsh || pudu || water)) && n.Y > -0.2f && Spot(p)) c = Coat.Mix(white, back, 0.2f);
            if (p.Z > 0.3f && !moose)
            {
                // Spiegel: beim Reh ein großer weißer Fleck, beim Rothirsch gelblich mit dunklem Rand, nach unten schmaler
                float patch = dama ? -1 : roe ? 0.08f : elk || taruca ? 0.11f : gazelle || fallow ? 0.085f : brocket || water || pudu || marsh ? -1 : 0.05f;
                float edge = MathF.Abs(p.X) - (patch + 0.5f * MathF.Max(0, p.Y - 0.76f));
                if (patch > 0 && n.Z > 0.5f && p.Y > 0.72f) c = edge < 0 ? white : edge < 0.032f && (red || gazelle || fallow) ? dark : c;
                else if (patch > 0 && n.Y > 0.5f && p.Z > (roe ? 0.46f : elk ? 0.36f : 0.4f)) c = Coat.Mix(c, white, 0.7f);
            }
            return Rough(Pelt(c, at, n, new Vector3(0, -0.6f, 1), moose || rein || water || guemal ? 1.3f : 1), at, n, new Vector3(0, -0.6f, 1));
        }
        static bool Spot(Vector3 p)
        {
            // versetzte Reihen von Tupfen auf den Flanken
            float v = p.Y * 12, u = p.Z * 9 + (MathF.Floor(v) % 2) * 0.5f;
            return p.Y > 0.76f && new Vector2(u - MathF.Floor(u) - 0.5f, (v - MathF.Floor(v) - 0.5f) * 0.75f).Length() < 0.22f && Coat.Hash((int)MathF.Floor(u), (int)MathF.Floor(v), p.X > 0 ? 1 : 2) > 0.2f;
        }
        float rump = hunched ? 0.035f : moose ? -0.03f : 0; // das Reh ist hinten überbaut, der Elch fällt nach hinten ab
        Trunk(Joint.Body, new(0, 0.9f + rump, 0.5f), new(0, 0.93f + rump * 0.6f, 0.17f), 0.31f, 0.115f, 0.225f, Body); // Kruppe
        Trunk(Joint.Body, new(0, 0.9f, 0.26f), new(0, 0.885f, -0.1f), 0.335f, 0.115f, 0.215f, Body); // Bauch
        Trunk(Joint.Body, new(0, 0.875f, -0.03f), new(0, 0.91f, -0.42f), 0.35f, 0.135f, 0.25f, Body); // Brust
        if (hunched) Trunk(Joint.Body, new(0, 0.97f, -0.04f), new(0, 1.01f, -0.37f), 0.17f, 0.045f, 0.03f, Body); // Widerrist
        else Trunk(Joint.Body, new(0, 0.98f, -0.04f), new(0, 1.03f, -0.37f), 0.17f, 0.05f, 0.03f, Body);
        if (moose)
        {
            // Buckel: steigt vom Rücken her sanft an und fällt zum Hals ab
            float hump = fawn ? 0.5f : 1;
            Trunk(Joint.Body, new(0, 1.0f, 0.14f), new(0, 1.07f + 0.02f * hump, -0.17f), 0.215f, 0.045f * hump, 0.06f, Body);
            Trunk(Joint.Body, new(0, 1.075f + 0.02f * hump, -0.13f), new(0, 1.04f + 0.02f * hump, -0.41f), 0.205f, 0.06f * hump, 0.09f, Body);
        }
        if (hunched) Trunk(Joint.Body, new(0, 0.82f, -0.37f), new(0, 0.88f, -0.44f), 0.2f, 0.1f, 0.09f, Body);
        else Trunk(Joint.Body, new(0, 0.8f, -0.37f), new(0, 0.86f, -0.47f), 0.22f, 0.12f, 0.1f, Body); // Vorderbrust

        // Hals: von der Brust zum Hinterkopf; Stellen darauf nach Anteil und Abstand (positiv: Nacken)
        Vector3 root = M(0, 0.86f, -0.28f), crown = poll + new Vector3(0, 0.02f, -0.01f), rise = Vector3.Normalize(crown - root), nape = new(0, -rise.Z, rise.Y);
        Vector3 N(float along, float off, float x = 0) => Vector3.Lerp(root, crown, along) + nape * off + new Vector3(x, 0, 0);
        Vector3 Neck(Vector3 p, Vector3 n)
        {
            float along = Vector3.Dot(p - root, rise) / (crown - root).Length() + 0.12f * Coat.Noise(p, 12), off = Vector3.Dot(p - root, nape);
            var c = elk ? Coat.Mix(dark, back, Coat.Step(0.85f, 1.25f, along) * 0.35f) // der Wapiti hat einen dunklen Hals
                : red && stag ? Coat.Mix(dark, back, Coat.Step(0.65f, 1.1f, along) * 0.8f)
                : rein && !fawn ? Coat.Mix(pale, back, Coat.Step(0.0f, 0.1f, off) * 0.45f)
                : moose ? Coat.Mix(back, dark, 0.35f)
                : Coat.Mix(back, pale, Coat.Step(0.2f, -0.8f, n.Y) * 0.5f);
            if (dama) c = Coat.Mix(Coat.Mix(dark, back, fawn ? 0.55f : 0.06f), white, n.Y < 0.2f && n.Z < -0.2f ? Coat.Step(0.09f, 0.05f, MathF.Abs(along - 0.62f)) : 0); // rostroter Hals mit weißem Kehlfleck
            if (guemal || pudu) c = Coat.Mix(c, dark, 0.2f);
            if (brocket && !fawn) c = Coat.Mix(c, Coat.Rgb(0x6E5C4C), 0.45f); // der Spießhirsch hat einen graubraunen Hals
            // weißer Kehlfleck; Taruka und Südandenhirsch tragen darunter ein zweites helles Band
            if ((whitetail || chital || fallow && !fawn || taruca || guemal && !fawn) && n.Y < -0.15f) c = Coat.Mix(c, white, Coat.Step(0.55f, 0.75f, along) * 0.9f);
            if ((taruca || guemal) && !fawn && n.Y < -0.15f) c = Coat.Mix(c, white, Coat.Step(0.1f, 0.04f, MathF.Abs(along - 0.3f)) * 0.75f);
            return Rough(Pelt(c, p, n, new Vector3(0, -1, 0.3f), red && stag || rein || guemal ? 1.2f : 0.8f), p, n, new Vector3(0, -1, 0.3f));
        }
        float thick = shape.Neck * (fawn ? 0.9f : stag ? red ? 1.27f : marsh || chital || fallow ? 1.2f : 1.12f : 1);
        if (elk && !stag) thick *= 0.96f; // sonst liegt die Halsseite genau auf der Rumpfseite und flimmert
        if (gazelle && fawn) thick *= 1.08f; // ebenso Hals und Kiefer
        if (brocket) thick *= stag ? 0.96f : fawn ? 1.06f : 1; // ebenso Hals und Vorderbrust beim Spießhirsch
        b.Beam(Joint.Neck, root, N(0.55f, 0), 0.2f * thick, 0.1f * MathF.Max(1, thick * 0.9f), 0.13f * thick, Neck);
        b.Beam(Joint.Neck, N(0.42f, 0), crown, 0.155f * thick, 0.085f, 0.095f * thick, Neck);
        if (red && stag)
        {
            b.Beam(Joint.Neck, N(0.33f, -0.125f), N(0.82f, -0.105f), 0.17f, 0.05f, 0.065f, Neck); // Kehlmähne
            FigureBuilder.Both(s => b.Fringe(Joint.Neck, N(0.24f, -0.14f, s * 0.093f), N(0.78f, -0.13f, s * 0.091f), new(0, -1, -0.35f), 0.15f, Neck, 0.85f));
            FigureBuilder.Both(s => b.Fringe(Joint.Body, M(s * 0.1f, 0.66f, -0.44f), M(s * 0.13f, 0.62f, -0.12f), new(0, -1, 0), 0.07f, Body, 0.6f));
        }
        if (rein && !fawn)
        {
            // helle Mähne: hängt am ganzen Hals bis unter die Brust
            float mane = stag ? 0.22f : 0.15f;
            b.Beam(Joint.Neck, N(0.12f, -0.12f), N(0.84f, -0.1f), 0.135f * thick, 0.05f, 0.055f, Neck);
            FigureBuilder.Both(s =>
            {
                b.Fringe(Joint.Neck, N(0.02f, -0.12f, s * 0.077f * thick), N(0.86f, -0.125f, s * 0.075f * thick), new(0, -1, -0.12f), mane, Neck, 0.95f);
                b.Fringe(Joint.Neck, N(0.06f, -0.15f, s * 0.03f), N(0.8f, -0.15f, s * 0.03f), new(0, -1, -0.12f), mane * 1.1f, Neck, 0.95f);
            });
        }

        // Kopf: Schädel und schräg abfallende Schnauze, eigener Kiefer
        float drop = moose ? 0.1f : rein ? 0.1f : 0.115f, broad = moose ? 1.12f : rein ? 1.22f : roe ? 0.92f : pudu || taruca || guemal ? 1.08f : 1; // die lange Schnauze des Elchs fällt flacher ab, die des Rentiers ist breit
        var nose = new Vector3(0, 1.345f - drop * snout, -0.65f - 0.2f * snout);
        void Head()
        {
            Vector3 At(Vector3 p) => middle + (p - poll) / grow; // Farben am Bauplan messen
            Vector3 Face(Vector3 p, Vector3 n)
            {
                var a = At(p);
                var c = Coat.Mix(back * 0.98f, dark, Coat.Step(0.4f, 0.9f, n.Y) * 0.35f);
                if (elk) c = Coat.Mix(c, dark, 0.55f);
                if (dama) c = Coat.Mix(white, dark, Coat.Step(1.375f, 1.395f, a.Y) * Coat.Step(-0.6f, -0.54f, a.Z) * 0.8f); // weißer Kopf, der Scheitel rostrot
                else if (gazelle)
                {
                    float line = 1.335f + (a.Z + 0.62f) * 0.45f; // dunkler Streif vom Auge zur Nase, darüber hell
                    if (MathF.Abs(a.X) > 0.015f && MathF.Abs(a.Y - line) < 0.016f) c = dark;
                    else if (a.Y > line && a.Z < -0.6f) c = Coat.Mix(c, white, 0.55f);
                }
                if (roe && !fawn) c = Coat.Mix(c, grey, Coat.Step(-0.6f, -0.68f, a.Z) * 0.75f);
                if (chital || marsh) c = Coat.Mix(c, dark, Coat.Step(0.5f, 0.9f, n.Y) * 0.55f); // dunkle Stirn
                if (water || pudu) c = Coat.Mix(c, back, 0.35f);
                if (pudu) c = Coat.Mix(c, dark, Coat.Step(1.345f, 1.375f, a.Y) * 0.6f); // dunkle Stirn über rötlichen Wangen
                if (brocket && !fawn) c = Coat.Mix(c, Coat.Rgb(0x55443A), Coat.Step(0.3f, 0.7f, n.Y) * 0.7f + Coat.Step(1.36f, 1.4f, a.Y) * 0.35f);
                if (rein && !fawn) c = Coat.Mix(c, dark, 0.35f);
                c = Coat.Mix(c, whitetail || marsh ? white : pale, Coat.Step(0.062f, 0.03f, new Vector2(a.Z + 0.625f, a.Y - 1.35f).Length()) * (moose ? 0.35f : 0.8f)); // heller Augenring
                c = Coat.Mix(c, pale, Coat.Step(1.3f, 1.25f, a.Y) * (moose ? 0 : 0.55f));
                if ((guemal || taruca) && !fawn && n.Y > 0.3f && a.Z < -0.52f)
                {
                    // dunkle Gabelzeichnung: ein Strich auf dem Nasenrücken, der sich über der Stirn zu den Augen teilt
                    float branch = MathF.Max(0, a.Z + 0.66f) * 0.62f;
                    if (MathF.Abs(MathF.Abs(a.X) - branch) < (stag || taruca ? 0.017f : 0.012f)) c = Coat.Mix(c, Coat.Rgb(0x1E1611), stag || taruca ? 0.9f : 0.65f);
                }
                return Pelt(c, p, n, new Vector3(0, 0.3f, 1), 0.6f);
            }
            Vector3 Muzzle(Vector3 p, Vector3 n)
            {
                float left = At(p).Z - nose.Z; // bis zur Nasenspitze
                if (roe) return left < 0.075f && left > 0.034f ? Horn(Coat.Rgb(0x2A2320), p) : left <= 0.034f ? Coat.Mix(white, pale, 0.2f) : Face(p, n); // schwarzes Nasenband, weiße Lippe
                if (moose) return Pelt(Coat.Mix(Coat.Mix(back, dark, 0.3f), pale, Coat.Step(0.16f, 0.02f, left) * 0.45f), p, n, Vector3.UnitZ, 0.6f);
                if (marsh) return left < 0.085f ? Horn(Coat.Rgb(0x231A15), p) : Coat.Mix(white, pale, 0.45f); // schwarzes Maul
                if (whitetail || taruca) return left < 0.07f && left > 0.03f ? Coat.Mix(white, pale, 0.15f) : Face(p, n); // helles Band um die Schnauze
                if (rein) return Pelt(Coat.Mix(Coat.Mix(back, dark, 0.5f), white, Coat.Step(0.075f, 0.03f, left) * (fawn ? 0.45f : 0.8f)), p, n, Vector3.UnitZ, 0.6f); // behaarte helle Nase
                return left < 0.034f * snout ? Coat.Mix(white, pale, 0.6f) : Face(p, n);
            }
            Vector3 J(Vector3 p) => H(p.X, p.Y, p.Z);
            b.Beam(Joint.Head, H(0, 1.35f, -0.5f), H(0, 1.325f, -0.68f), 0.165f, 0.075f, 0.085f, Face); // Schädel
            b.Beam(Joint.Head, H(0, 1.36f, -0.625f), J(nose), 0.105f * broad, moose ? 0.058f : 0.05f, moose ? 0.064f : 0.05f, Muzzle); // Schnauze
            if (moose)
            {
                // wulstige Nase, die Oberlippe hängt über
                b.Beam(Joint.Head, J(nose + new Vector3(0, 0.05f, 0.12f)), J(nose + new Vector3(0, -0.028f, -0.024f)), 0.134f, 0.05f, 0.078f, Muzzle);
                FigureBuilder.Both(s => b.Box(Joint.Head, J(nose + new Vector3(s * 0.052f, 0.0f, -0.022f)), new(0.02f, 0.032f, 0.03f), (p, _) => Horn(Coat.Rgb(0x15110F), p))); // Nüstern
            }
            else b.Beam(Joint.Head, J(nose + new Vector3(0, 0.028f, 0.03f)), J(nose + new Vector3(0, 0.014f, -0.016f)), rein ? 0.06f : 0.085f * broad, 0.03f, 0.042f, (p, _) => Horn(Coat.Rgb(rein ? 0x3A302B : 0x1E1916), p)); // Nase
            b.Beam(Joint.Jaw, H(0, 1.275f, -0.58f), J(nose + new Vector3(0, moose ? -0.082f : -0.052f, moose ? 0.06f : 0.03f)), 0.085f * broad, 0.03f, 0.028f,
                (p, n) => Pelt(moose ? Coat.Mix(back, pale, 0.25f) : At(p).Z < nose.Z + 0.07f ? Coat.Mix(white, pale, 0.4f) : rein ? Coat.Mix(back, pale, 0.4f) : pale, p, n, Vector3.UnitZ, 0.5f));
            SquareEyes(b, H(0.083f, 1.35f, -0.625f), moose ? new Vector2(0.044f, 0.038f) : water || pudu ? new Vector2(0.058f, 0.05f) : new Vector2(0.05f, 0.042f));

            // Ohren: schräge Platten, innen hell
            FigureBuilder.Both(s =>
            {
                float e = shape.Ear;
                var at = H(s * 0.06f, 1.4f, -0.55f);
                var tip = roe || gazelle || whitetail || taruca ? new Vector3(s * 0.062f, 0.09f, 0.012f) : water || pudu ? new Vector3(s * 0.06f, 0.072f, 0.014f) : new Vector3(s * 0.085f, 0.055f, 0.015f); // beim Reh hoch aufgestellt
                Vector3 Ear(Vector3 p, Vector3 n) => Pelt(n.Z < -0.5f ? Coat.Mix(pale, white, moose ? 0 : water || pudu || whitetail ? 0.75f : 0.3f) : Coat.Mix(back, dark, water || pudu ? 0.75f : 0.4f), p, n, Vector3.UnitY, 0.6f);
                b.Beam(Of(s, Joint.EarLeft), at, at + tip * e, 0.022f, 0.036f * e, 0.036f * e, Ear);
                b.Beam(Of(s, Joint.EarLeft), at + tip * 0.82f * e, at + tip * 1.8f * e, 0.014f, 0.025f * e, 0.025f * e, Ear);
            });
            if (water && stag)
            {
                // die Eckzähne des Wasserrehbocks ragen als kleine Hauer aus dem Oberkiefer
                Vector3 Fang(Vector3 p, Vector3 n) => Horn(Coat.Rgb(0xF0E9D6), p, 0.08f);
                FigureBuilder.Both(s => b.Chain(Joint.Head, [J(nose + new Vector3(s * 0.038f, -0.002f, 0.055f)), J(nose + new Vector3(s * 0.052f, -0.08f, 0.058f)), J(nose + new Vector3(s * 0.056f, -0.14f, 0.084f))], [0.027f, 0.016f], Fang));
            }
            if (moose && !fawn)
            {
                // Kinnbart: ein Hautlappen mit langen Haaren, hängt frei
                float bell = stag ? 1 : 0.6f;
                Vector3 Beard(Vector3 p, Vector3 n) => Pelt(Coat.Mix(back, dark, 0.7f), p, n, -Vector3.UnitY, 1.2f);
                var hang = H(0, 1.24f, -0.63f);
                b.Pivot(Joint.Beard, Joint.Head, hang.X, hang.Y, hang.Z);
                b.Beam(Joint.Beard, hang + new Vector3(0, 0.02f, 0), hang + new Vector3(0, -0.13f * bell, 0.012f), 0.05f, 0.052f, 0.048f, Beard);
                b.Beam(Joint.Beard, hang + new Vector3(0, -0.1f * bell, 0.009f), hang + new Vector3(0, -0.21f * bell, 0.018f), 0.036f, 0.03f, 0.028f, Beard);
                FigureBuilder.Both(s => b.Fringe(Joint.Beard, hang + new Vector3(s * 0.029f, -0.09f * bell, -0.04f), hang + new Vector3(s * 0.0285f, -0.09f * bell, 0.05f), new(0, -1, 0), 0.19f * bell, Beard, 0.95f));
            }
        }
        b.Scaled(poll, grow, Head);

        // Schwanz: kurzer Wedel, oben braun, unten hell; beim Reh nur ein Stummel im Spiegel
        Vector3 Tail(Vector3 p, Vector3 n) => Pelt(roe ? white : n.Z > 0.3f ? fallow ? dark : Coat.Mix(back, dark, 0.4f) : moose || pudu ? back : white, p, n, -Vector3.UnitY, 0.8f);
        float tail = roe ? 0.45f : moose ? 0.6f : pudu ? 0.35f : brocket || water || guemal || taruca ? 0.7f : whitetail || fallow || chital ? 1.25f : 1;
        b.Beam(Joint.Tail, M(0, 1.0f, 0.475f), M(0, 1.0f - 0.115f * tail, 0.525f), gazelle ? 0.045f : whitetail ? 0.098f : 0.07f, 0.022f, 0.02f, Tail);
        b.Beam(Joint.TailTip, M(0, 1.0f - 0.1f * tail, 0.52f), M(0, 1.0f - 0.19f * tail, 0.54f), gazelle ? 0.05f : 0.052f, 0.017f, 0.016f,
            gazelle ? (p, n) => Pelt(Coat.Rgb(0x2A1E16), p, n, -Vector3.UnitY, 0.8f) : Tail); // die Gazelle trägt eine schwarze Quaste

        // Beine: Schulter und Keule als Platten außen am Rumpf, darunter dünne Läufe und schwarze Hufe
        float hoof = 0.056f / legs;
        Vector3 LegCoat(Vector3 at, Vector3 n)
        {
            if (at.Y < 0.056f) return Horn(Coat.Rgb(0x1D1815), at);
            var p = Plan(at);
            float y = p.Y + 0.05f * Coat.Noise(p, 12);
            Vector3 low = dama ? white : gazelle ? Coat.Mix(back, white, 0.3f) : moose ? pale : roe || whitetail || water ? Coat.Mix(back, dark, 0.15f) : chital || fallow ? Coat.Mix(pale, back, 0.35f) : taruca ? Coat.Mix(back, pale, 0.3f) : dark * 0.92f;
            Vector3 high = moose ? Coat.Mix(back, dark, 0.7f) : roe || gazelle || later && !marsh && !guemal ? back : Coat.Mix(back, dark, 0.35f);
            var c = Coat.Mix(low, high, Coat.Step(0.5f, 0.72f, y));
            if (p.Y > 0.62f) c = Coat.Mix(c, back, Coat.Step(0.66f, 0.82f, p.Y));
            if (rein && !fawn) c = Coat.Mix(c, white, Coat.Step(hoof + 0.05f, hoof + 0.03f, p.Y) * 0.8f); // heller Ring über dem Huf
            if (stag && p.Z < 0 && !roe && !gazelle && !later && p.Y > 0.5f) c = Coat.Mix(c, dark, 0.35f);
            if (fawn && (roe || red || whitetail || marsh || pudu || water || chital || fallow) && Spot(p)) c = Coat.Mix(white, back, 0.2f);
            return Pelt(c, at, n, -Vector3.UnitY, 0.8f);
        }
        float leg = shape.Leg * (stag ? 1.1f : fawn ? water || pudu ? 1.12f : 1.05f : 1); // bei Wasserreh- und Pudukitz lägen Lauf und Rumpfseite genau aufeinander
        FigureBuilder.Both(s =>
        {
            Vector3 V(float x, float y, float z) => new(s * x * (0.6f + 0.4f * w), Y(y), z * shape.Far);
            void Leg(Joint joint, Vector3 from, Vector3 to, float width, float front, float behind) => b.Beam(joint, from, to, width * leg, front * leg, behind * leg, LegCoat);
            void Hoof(Joint joint, float x, float z) =>
                b.Beam(joint, V(x, 0, z) with { Y = 0.055f }, V(x, 0, z - 0.004f) with { Y = 0.002f }, 0.085f * leg * shape.Hoof, 0.056f * leg * MathF.Min(shape.Hoof, 1.2f), 0.04f * leg * MathF.Min(shape.Hoof, 1.2f), LegCoat);
            var (up, low, foot) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeftFoot));
            Leg(up, V(0.155f, 1.0f, -0.2f), V(0.148f, 0.68f, -0.31f), 0.09f, 0.085f, 0.105f);
            Leg(up, V(0.115f, 0.76f, -0.29f), V(0.108f, 0.41f, -0.292f), 0.092f, 0.052f, 0.052f);
            Leg(low, V(0.107f, 0.46f, -0.29f), V(0.106f, 0.09f, -0.28f), 0.066f, 0.034f, 0.034f);
            Leg(foot, V(0.106f, 0.125f, -0.272f), V(0.106f, 0.04f, -0.31f), 0.074f, 0.034f, 0.034f);
            Hoof(foot, 0.107f, -0.316f);
            (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
            Leg(up, V(0.142f, 0.99f + rump, 0.36f), V(0.136f, 0.64f, 0.29f), 0.095f, 0.13f, 0.115f);
            Leg(up, V(0.12f, 0.73f, 0.3f), V(0.112f, 0.41f, 0.435f), 0.094f, 0.06f, 0.06f);
            Leg(low, V(0.111f, 0.47f, 0.436f), V(0.11f, 0.09f, 0.388f), 0.068f, 0.035f, 0.036f);
            Leg(foot, V(0.11f, 0.125f, 0.398f), V(0.11f, 0.04f, 0.362f), 0.076f, 0.034f, 0.034f);
            Hoof(foot, 0.111f, 0.354f);
        });

        if (gazelle) { if (!fawn) GazelleHorns(b, stag, H, Horn, kin); }
        else if (antlers != AntlerGrowth.None && (elk ? stag : stag && !water || rein && !fawn))
        {
            // im Bast ist das Geweih kürzer, rundlicher und dunkel behaart, und die Enden kommen erst nach und nach (Content/Animals)
            b.Muted = false;
            b.Solids = solids;
            var velvet = AntlerGrowth.Velvety(antlers);
            Vector3 Bast(Vector3 c, Vector3 p, float strength = 0.12f) => Coat.Grain(Coat.Mix(Coat.Rgb(0x54402F), Coat.Rgb(0x8B7257), Coat.Noise(p * grain, 22, 3)), p * grain, 0.22f);
            Func<Vector3, Vector3, float, Vector3> paint = velvet ? Bast : Horn;
            if (elk) ElkAntlers(b, antlers, H, paint, kin);
            else Antlers(b, breed, stag, antlers, H, paint);
            b.Solids = null;
        }

        float bend = fawn ? 0.75f : moose ? 1.3f : 1.05f, sag = moose ? 0.16f : marsh ? 0.17f : gazelle ? 0.18f : elk ? 0.13f : 0.1f; // der hochbeinige Sumpfhirsch und die Gazellen kämen sonst nicht an den Boden
        return b.Build(new Gait(GaitKind.Walker)
        {
            LegLength = 0.8f * legs, Stride = 1.15f * legs, Graze = (Lowered(neck, poll, Grown(H(nose.X, nose.Y - 0.05f, nose.Z)), bend, sag), bend), GrazeDrop = sag,
            RunNeck = moose ? -0.2f : -0.35f, TailSwing = moose || roe ? 0.12f : 0.3f, TailRun = roe ? 0.3f : 0.9f, Flex = moose ? 0.06f : 0.1f,
            Strike = gazelle ? StrikeKind.None : stag && !water && !pudu && antlers == AntlerGrowth.Full ? StrikeKind.Gore : StrikeKind.Kick, // ohne Geweih schlagen Hirsche mit den Vorderläufen; Gazellen fliehen nur
        }, shape.Size * (fawn ? Livestock.Scale(variant) : stag ? 1 : 0.94f));
    }

    /// <summary>
    /// Gazelle: kurze, geringelte Hörner in Leierform; beim Bock lang, bei der Geiß halb so lang. Die der Dorkasgazelle schwingen weiter nach außen, die der
    /// Damagazelle liegen kurz und dick nach hinten und haken vorn wieder hoch.
    /// </summary>
    private static void GazelleHorns(FigureBuilder b, bool male, Func<float, float, float, Vector3> h, Func<Vector3, Vector3, float, Vector3> horn, byte kin) => FigureBuilder.Both(s =>
    {
        float k = male ? 1 : 0.5f;
        var root = h(s * 0.036f, 1.415f, -0.56f);
        Vector3 R(float x, float y, float z) => root + (h(s * (0.036f + x), 1.415f + y, -0.56f + z) - root) * k;
        Vector3 Ringed(Vector3 p, Vector3 n) => horn(Coat.Rgb(((int)MathF.Floor(p.Y * 46) & 1) == 0 ? 0x34291F : 0x5C4B39), p, 0.2f);
        float t = MathF.Sqrt(k);
        if (kin == Breeds.Dorcas)
            b.Chain(Joint.Head, [root, R(0.03f, 0.08f, 0.03f), R(0.085f, 0.17f, 0.085f), R(0.115f, 0.26f, 0.1f), R(0.085f, 0.34f, 0.05f), R(0.05f, 0.38f, -0.01f)],
                [0.036f * t, 0.033f * t, 0.029f * t, 0.024f * t, 0.018f], Ringed);
        else if (kin == Breeds.Dama)
            b.Chain(Joint.Head, [root, R(0.014f, 0.06f, 0.05f), R(0.045f, 0.12f, 0.13f), R(0.07f, 0.2f, 0.17f), R(0.075f, 0.29f, 0.12f)], [0.05f * t, 0.045f * t, 0.037f * t, 0.027f * t], Ringed);
        else b.Chain(Joint.Head, [root, R(0.022f, 0.09f, 0.022f), R(0.052f, 0.18f, 0.065f), R(0.058f, 0.27f, 0.07f), R(0.036f, 0.34f, 0.035f), R(0.03f, 0.385f, 0.0f)],
            [0.034f * MathF.Sqrt(k), 0.031f * MathF.Sqrt(k), 0.027f * MathF.Sqrt(k), 0.022f * MathF.Sqrt(k), 0.016f], Ringed);
    });

    /// <summary>
    /// Wapiti: eine lange Stange, die weit nach hinten schwingt, mit Sprossen nach vorn und oben; unten braun, oben hell. Das des Roosevelt-Wapitis ist dicker und endet
    /// in einer Krone, das des Tule-Wapitis steht schmaler und hat eine Sprosse weniger.
    /// </summary>
    private static void ElkAntlers(FigureBuilder b, byte stage, Func<float, float, float, Vector3> h, Func<Vector3, Vector3, float, Vector3> horn, byte kin) => Grown(b, stage, h, (s, tines) =>
    {
        float low = h(0, 1.42f, 0).Y;
        Vector3 Paint(Vector3 p, Vector3 n) => horn(Coat.Mix(Coat.Rgb(0x55402A), Coat.Rgb(0xD2BF96), (p.Y - low) / 0.75f), p, 0.2f);
        float stout = kin == Breeds.Roosevelt ? 1.28f : kin == Breeds.Tule ? 0.88f : 1, narrow = kin == Breeds.Tule ? 0.72f : 1, tall = kin == Breeds.Roosevelt ? 0.88f : kin == Breeds.Tule ? 0.92f : 1;
        Vector3 V(float x, float y, float z) => h(s * (0.045f + (x - 0.045f) * narrow), 1.42f + (y - 1.42f) * tall, z);
        void Tine(float thick, params Vector3[] at) { if (tines-- > 0) b.Chain(Joint.Head, at, [.. Enumerable.Range(0, at.Length - 1).Select(i => thick * stout * (1 - 0.22f * i))], Paint); }
        b.Chain(Joint.Head, [V(0.045f, 1.42f, -0.575f), V(0.1f, 1.54f, -0.5f), V(0.2f, 1.7f, -0.37f), V(0.29f, 1.87f, -0.22f), V(0.33f, 2.03f, -0.07f), V(0.31f, 2.17f, 0.07f)],
            [0.056f * stout, 0.049f * stout, 0.043f * stout, 0.037f * stout, 0.028f * stout], Paint);
        Tine(0.037f, V(0.064f, 1.47f, -0.56f), V(0.092f, 1.5f, -0.7f), V(0.1f, 1.59f, -0.81f));
        Tine(0.034f, V(0.105f, 1.55f, -0.49f), V(0.15f, 1.6f, -0.64f), V(0.165f, 1.71f, -0.72f));
        if (kin != Breeds.Tule) Tine(0.033f, V(0.2f, 1.7f, -0.37f), V(0.25f, 1.82f, -0.49f), V(0.255f, 1.94f, -0.53f));
        Tine(0.033f, V(0.29f, 1.87f, -0.22f), V(0.34f, 2.05f, -0.29f), V(0.34f, 2.19f, -0.29f)); // die lange vierte Sprosse
        Tine(0.028f, V(0.33f, 2.03f, -0.07f), V(0.4f, 2.14f, -0.08f), V(0.43f, 2.22f, -0.07f));
        if (kin != Breeds.Roosevelt) return;
        Tine(0.028f, V(0.325f, 2.09f, -0.01f), V(0.27f, 2.22f, -0.05f), V(0.25f, 2.33f, -0.04f)); // Krone
        Tine(0.026f, V(0.315f, 2.14f, 0.04f), V(0.4f, 2.22f, 0.1f), V(0.42f, 2.31f, 0.13f));
    });

    /// <summary>
    /// So weit muss sich der Hals senken, damit das Maul dicht über den Boden kommt, wenn sich der Kopf um <paramref name="bend"/> hebt und der Halsansatz um
    /// <paramref name="sag"/> sinkt.
    /// </summary>
    private static float Lowered(Vector3 neck, Vector3 head, Vector3 mouth, float bend, float sag)
    {
        const float Over = 0.07f; // so hoch bleibt es
        var m = mouth - head;
        m = new Vector3(0, m.Y * MathF.Cos(bend) - m.Z * MathF.Sin(bend), m.Y * MathF.Sin(bend) + m.Z * MathF.Cos(bend)) + head - neck;
        return MathF.Asin(System.Math.Clamp((Over - neck.Y + sag) / MathF.Sqrt(m.Y * m.Y + m.Z * m.Z), -0.995f, 0.995f)) - MathF.Atan2(m.Y, -m.Z);
    }

    /// <summary>
    /// Baut das Geweih links und rechts so groß, wie es in dieser Stufe ist, um den Rosenstock geschrumpft; <paramref name="build"/> bekommt die Seite und
    /// wie viele Enden schon da sind.
    /// </summary>
    private static void Grown(FigureBuilder b, byte stage, Func<float, float, float, Vector3> h, Action<int, int> build) => FigureBuilder.Both(s =>
    {
        var (size, thick, tines) = stage switch
        {
            AntlerGrowth.Buds => (0.34f, 2.1f, 0),
            AntlerGrowth.Half => (0.62f, 1.5f, 2),
            AntlerGrowth.Velvet => (0.93f, 1.22f, 99),
            _ => (1f, 1f, 99),
        };
        b.ChainWidth = thick;
        if (size == 1) build(s, tines);
        else b.Scaled(h(s * 0.045f, 1.415f, -0.57f), size, () => build(s, tines));
        b.ChainWidth = 1;
    });

    /// <summary>Geweih je Rasse; <paramref name="h"/> setzt Stellen am Kopf des Bauplans um. Die Rentierkuh trägt ein kleines.</summary>
    private static void Antlers(FigureBuilder b, byte breed, bool stag, byte stage, Func<float, float, float, Vector3> h, Func<Vector3, Vector3, float, Vector3> horn) => Grown(b, stage, h, (s, tines) =>
    {
        float low = h(0, 1.42f, 0).Y;
        var (brown, bone) = breed switch
        {
            Breeds.Moose => (Coat.Rgb(0x6A5335), Coat.Rgb(0xB59B6C)),
            Breeds.Reindeer => (Coat.Rgb(0x6E5B45), Coat.Rgb(0xBFAE90)),
            Breeds.RedDeer or Breeds.Marsh or Breeds.Chital => (Coat.Rgb(0x57462F), Coat.Rgb(0xC4B390)),
            Breeds.Whitetail or Breeds.Fallow => (Coat.Rgb(0x6B573C), Coat.Rgb(0xCDBD98)),
            _ => (Coat.Rgb(0x4A3A29), Coat.Rgb(0xA8977A)),
        };
        float full = breed switch { Breeds.Moose => 0.3f, Breeds.Reindeer => 0.6f, Breeds.RedDeer or Breeds.Marsh or Breeds.Chital => 0.6f, Breeds.Whitetail or Breeds.Fallow => 0.45f, _ => 0.24f }; // ab dieser Höhe hell
        Vector3 Paint(Vector3 p, Vector3 n) => horn(Coat.Mix(brown, bone, (p.Y - low) / full), p, 0.2f);
        Vector3 V(float x, float y, float z) => h(s * x, y, z);
        void Tine(float thick, params Vector3[] at) { if (tines-- > 0) b.Chain(Joint.Head, at, [.. Enumerable.Range(0, at.Length - 1).Select(i => thick * (1 - 0.22f * i))], Paint); }

        switch (breed)
        {
            case Breeds.Moose:
                // Stange waagrecht zur Seite, daran die große Schaufel: vorn eine kleine, hinten die hohe, am Außenrand die Enden
                b.Chain(Joint.Head, [V(0.05f, 1.42f, -0.56f), V(0.15f, 1.435f, -0.55f), V(0.25f, 1.47f, -0.54f)], [0.06f, 0.054f], Paint);
                // Platte vom Fuß an nach outward, along ist ihr Außenrand; daran die Enden
                void Palm(Vector3 at, Vector3 outward, Vector3 along, float reach, float length, float thick, int tines, float tine)
                {
                    outward = Vector3.Normalize(outward);
                    along = Vector3.Normalize(along - outward * Vector3.Dot(along, outward));
                    b.Cuboid(Joint.Head, at + outward * reach / 2, outward * reach / 2, Vector3.Normalize(Vector3.Cross(along, outward)) * thick / 2, along * length / 2, Paint);
                    for (int i = 0; i < tines; i++)
                    {
                        float t = i / (tines - 1f) - 0.5f;
                        var edge = at + outward * (reach - 0.02f) + along * t * (length - 0.05f);
                        Tine(0.043f - 0.003f * (i % 2), edge, edge + outward * tine * (0.8f + 0.4f * (i % 2)) + along * t * 0.12f + new Vector3(0, tine * 0.25f, 0));
                    }
                }
                if (stage == AntlerGrowth.Buds) break;
                Palm(V(0.225f, 1.45f, -0.4f), new(s * 0.66f, 0.74f, 0.1f), new(s * -0.1f, 0.22f, 1), 0.26f, 0.36f, 0.036f, 5, 0.11f);
                Palm(V(0.21f, 1.45f, -0.61f), new(s * 0.72f, 0.5f, -0.5f), new(s * -0.5f, 0.1f, -0.8f), 0.17f, 0.17f, 0.032f, 3, 0.09f);
                break;

            case Breeds.Reindeer:
                // Stange im Bogen nach hinten und wieder vor, oben mehrere Enden; unten ragt eine Schaufel über das Gesicht
                float k = stag ? 1.12f : 0.6f;
                var foot = V(0.05f, 1.42f, -0.56f);
                Vector3 R(float x, float y, float z) => foot + new Vector3(s * x, y, z) * k;
                b.Chain(Joint.Head, [foot, R(0.05f, 0.1f, 0.12f), R(0.13f, 0.26f, 0.24f), R(0.2f, 0.45f, 0.26f), R(0.2f, 0.62f, 0.14f), R(0.15f, 0.74f, -0.04f)],
                    [0.046f * MathF.Sqrt(k), 0.042f * MathF.Sqrt(k), 0.038f * MathF.Sqrt(k), 0.034f * MathF.Sqrt(k), 0.028f * MathF.Sqrt(k)], Paint);
                float t0 = 0.033f * MathF.Sqrt(k);
                Tine(t0, R(0.02f, 0.05f, 0.04f), R(0.06f, 0.13f, -0.12f), R(0.09f, 0.24f, -0.22f)); // Eisspross mit zwei Enden
                Tine(t0 * 0.85f, R(0.055f, 0.12f, -0.1f), R(0.12f, 0.17f, -0.2f));
                Tine(t0 * 0.9f, R(0.2f, 0.44f, 0.25f), R(0.22f, 0.53f, 0.36f)); // Hinterspross
                Tine(t0 * 0.9f, R(0.2f, 0.58f, 0.17f), R(0.23f, 0.74f, 0.2f)); // Enden oben
                Tine(t0 * 0.85f, R(0.18f, 0.67f, 0.07f), R(0.2f, 0.84f, 0.05f));
                if (stag && s < 0) // die Augsprosse ist nur auf einer Seite eine Schaufel
                {
                    Tine(0.034f, V(0.035f, 1.43f, -0.57f), V(0.012f, 1.475f, -0.74f));
                    if (stage >= AntlerGrowth.Velvet) b.Cuboid(Joint.Head, V(0.01f, 1.495f, -0.78f), new(0.011f, 0, 0), new(0, 0.07f, 0.02f), new(0, -0.016f, 0.056f), Paint);
                }
                else Tine(t0 * 0.8f, V(0.04f, 1.43f, -0.58f), V(0.05f, 1.47f, -0.68f));
                break;

            case Breeds.RedDeer:
                b.Chain(Joint.Head, [V(0.045f, 1.42f, -0.575f), V(0.1f, 1.53f, -0.52f), V(0.2f, 1.66f, -0.46f), V(0.27f, 1.82f, -0.465f), V(0.28f, 1.97f, -0.53f), V(0.245f, 2.1f, -0.61f)],
                    [0.054f, 0.047f, 0.043f, 0.038f, 0.03f], Paint);
                Tine(0.036f, V(0.065f, 1.47f, -0.555f), V(0.095f, 1.5f, -0.68f), V(0.105f, 1.6f, -0.78f)); // Augspross
                Tine(0.033f, V(0.1f, 1.535f, -0.52f), V(0.15f, 1.58f, -0.63f), V(0.165f, 1.68f, -0.7f)); // Eisspross
                Tine(0.034f, V(0.205f, 1.68f, -0.46f), V(0.255f, 1.73f, -0.57f), V(0.265f, 1.83f, -0.65f)); // Mittelspross
                Tine(0.032f, V(0.278f, 1.92f, -0.51f), V(0.345f, 2.01f, -0.46f), V(0.37f, 2.11f, -0.47f)); // Krone
                Tine(0.029f, V(0.275f, 1.97f, -0.53f), V(0.29f, 2.08f, -0.47f), V(0.285f, 2.18f, -0.46f));
                break;

            case Breeds.Whitetail:
                // die Stange steigt seitlich auf und biegt nach vorn, die Enden stehen senkrecht darauf
                b.Chain(Joint.Head, [V(0.045f, 1.42f, -0.575f), V(0.12f, 1.52f, -0.54f), V(0.2f, 1.6f, -0.57f), V(0.21f, 1.65f, -0.68f), V(0.15f, 1.69f, -0.76f)], [0.042f, 0.036f, 0.031f, 0.025f], Paint);
                Tine(0.024f, V(0.09f, 1.495f, -0.555f), V(0.1f, 1.6f, -0.58f));
                Tine(0.027f, V(0.185f, 1.59f, -0.56f), V(0.2f, 1.76f, -0.55f));
                Tine(0.023f, V(0.212f, 1.64f, -0.655f), V(0.235f, 1.77f, -0.67f));
                break;

            case Breeds.Brocket:
                // ein einziger kurzer Spieß
                b.Chain(Joint.Head, [V(0.038f, 1.42f, -0.57f), V(0.05f, 1.52f, -0.545f), V(0.056f, 1.6f, -0.5f)], [0.032f, 0.022f], Paint);
                break;

            case Breeds.Pudu:
                b.Chain(Joint.Head, [V(0.036f, 1.42f, -0.57f), V(0.045f, 1.5f, -0.552f)], [0.027f], Paint);
                break;

            case Breeds.Marsh:
                // zweimal gegabelt
                b.Chain(Joint.Head, [V(0.045f, 1.42f, -0.575f), V(0.1f, 1.55f, -0.53f), V(0.18f, 1.7f, -0.49f)], [0.052f, 0.043f], Paint);
                Tine(0.036f, V(0.1f, 1.548f, -0.53f), V(0.11f, 1.63f, -0.68f), V(0.105f, 1.72f, -0.75f)); // Augspross
                Tine(0.035f, V(0.178f, 1.695f, -0.49f), V(0.22f, 1.85f, -0.57f), V(0.235f, 1.99f, -0.585f));
                Tine(0.035f, V(0.175f, 1.69f, -0.487f), V(0.26f, 1.82f, -0.43f), V(0.3f, 1.96f, -0.4f));
                break;

            case Breeds.Taruca:
                // zwei Zinken, die gleich über dem Kopf auseinandergehen
                b.Chain(Joint.Head, [V(0.042f, 1.42f, -0.575f), V(0.07f, 1.5f, -0.56f)], [0.044f], Paint);
                Tine(0.033f, V(0.068f, 1.49f, -0.562f), V(0.095f, 1.6f, -0.64f), V(0.1f, 1.7f, -0.68f));
                Tine(0.036f, V(0.066f, 1.488f, -0.556f), V(0.13f, 1.62f, -0.5f), V(0.17f, 1.76f, -0.47f));
                break;

            case Breeds.Chital:
                // lange, schlanke Stangen mit Augspross und gegabelter Spitze
                b.Chain(Joint.Head, [V(0.045f, 1.42f, -0.575f), V(0.11f, 1.58f, -0.52f), V(0.19f, 1.76f, -0.49f), V(0.22f, 1.95f, -0.52f), V(0.21f, 2.09f, -0.58f)], [0.046f, 0.039f, 0.033f, 0.027f], Paint);
                Tine(0.031f, V(0.062f, 1.465f, -0.558f), V(0.095f, 1.52f, -0.69f), V(0.1f, 1.62f, -0.76f));
                Tine(0.028f, V(0.195f, 1.79f, -0.492f), V(0.25f, 1.9f, -0.42f), V(0.27f, 2.02f, -0.4f));
                break;

            case Breeds.Guemal:
                // kurz und einmal gegabelt
                b.Chain(Joint.Head, [V(0.042f, 1.42f, -0.575f), V(0.075f, 1.54f, -0.555f), V(0.095f, 1.67f, -0.52f)], [0.042f, 0.032f], Paint);
                Tine(0.028f, V(0.072f, 1.53f, -0.557f), V(0.09f, 1.61f, -0.66f), V(0.095f, 1.67f, -0.69f));
                break;

            case Breeds.Fallow:
                // Stange mit Augspross, oben eine Schaufel, die nach oben breiter wird, mit Zacken am hinteren und oberen Rand
                b.Chain(Joint.Head, [V(0.045f, 1.42f, -0.575f), V(0.1f, 1.55f, -0.53f), V(0.17f, 1.7f, -0.47f)], [0.048f, 0.04f], Paint);
                Tine(0.03f, V(0.063f, 1.465f, -0.555f), V(0.09f, 1.51f, -0.68f), V(0.1f, 1.59f, -0.74f));
                Tine(0.024f, V(0.11f, 1.575f, -0.523f), V(0.165f, 1.63f, -0.6f));
                if (stage == AntlerGrowth.Buds) break;
                b.Beam(Joint.Head, V(0.163f, 1.68f, -0.476f), V(0.203f, 1.8f, -0.45f), 0.036f, 0.034f, 0.028f, Paint);
                b.Beam(Joint.Head, V(0.196f, 1.775f, -0.455f), V(0.238f, 1.895f, -0.433f), 0.027f, 0.07f, 0.05f, Paint);
                b.Beam(Joint.Head, V(0.232f, 1.875f, -0.437f), V(0.262f, 1.975f, -0.421f), 0.019f, 0.092f, 0.066f, Paint);
                Tine(0.023f, V(0.215f, 1.82f, -0.39f), V(0.238f, 1.84f, -0.305f));
                Tine(0.024f, V(0.232f, 1.885f, -0.36f), V(0.27f, 1.945f, -0.275f));
                Tine(0.023f, V(0.25f, 1.945f, -0.365f), V(0.285f, 2.045f, -0.31f));
                Tine(0.022f, V(0.258f, 1.962f, -0.42f), V(0.282f, 2.08f, -0.41f));
                Tine(0.022f, V(0.256f, 1.955f, -0.476f), V(0.284f, 2.055f, -0.5f));
                break;

            default:
                // Spieße, höchstens mit zwei kurzen Enden, unten dick und geperlt
                b.Chain(Joint.Head, [V(0.04f, 1.42f, -0.575f), V(0.052f, 1.54f, -0.57f), V(0.066f, 1.68f, -0.545f)], [0.044f, 0.032f], Paint);
                Tine(0.024f, V(0.052f, 1.545f, -0.57f), V(0.062f, 1.61f, -0.635f));
                break;
        }
    });
}
