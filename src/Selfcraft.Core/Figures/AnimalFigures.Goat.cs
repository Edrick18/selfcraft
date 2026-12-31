using System.Numerics;
using Selfcraft.Core.Entities;

namespace Selfcraft.Core.Figures;

public static partial class AnimalFigures
{
    /// <summary>
    /// Ziege: schmaler Rumpf, gerades Gesicht, Hängeohren, aufgestellter Schwanz. Bock graubraun und zottig mit Bart, Bauchfransen und langen, nach
    /// hinten gebogenen Hörnern; Ziege gescheckt mit hellen Streifen im Gesicht, kurzen Hörnern und Euter; Zicklein klein und keck.
    /// Die Bergziegen stehen auf demselben Bauplan, mit aufrechten Ohren und kurzem Fell: Der Alpensteinbock ist graubraun und gedrungen, seine Säbelhörner
    /// sind dick und länger als der Hals; der Nubische Steinbock klein, sandfarben, mit schwarz-weißen Läufen und dünnen, fast zum Kreis gebogenen Hörnern;
    /// die Schraubenziege groß und fahl, mit Hörnern wie Korkenzieher und langer Mähne von der Kehle bis zur Brust; die Schneeziege weiß und
    /// rundum zottig, mit Buckel, schwarzer Nase und kurzen schwarzen Dolchen. Der Moschusochse ist schwer und dunkelbraun, mit fast bodenlangem
    /// Fell, hohem Buckel, hellem Sattel und Maul und breiten Hörnern, die sich über die Stirn legen, seitlich herabhängen und wieder aufbiegen; der
    /// Goldtakin gedrungen und goldgelb, mit dunkler, gewölbter Nase und Hörnern, die erst zur Seite und dann nach hinten oben ausschwingen.
    /// Die vier Hausziegen und der Tur: Die Angoraziege ist klein und rundum von langen, weißen Locken behangen, mit Hängeohren und flachen, seitlich gewundenen
    /// Hörnern; die Sirohiziege rostbraun mit dunklen und hellen Flecken, kurzhaarig, mit langen Ohren und zwei Glöckchen an der Kehle; die Schwarzhalsziege vorn
    /// schwarz und hinten weiß, wie mit dem Lineal getrennt, mit langem Haar; die Nubische Ziege hochbeinig und glatt, mit gewölbter Nase und Ohren, die bis unter
    /// das Kinn reichen; der Dagestan-Tur gedrungen und fuchsbraun mit hellem Bauch und dicken, glatten Hörnern, die nach außen und im Bogen zurück schwingen.
    /// </summary>
    private static Figure Goat(byte variant, byte breed)
    {
        bool buck = variant == Livestock.Male, kid = Livestock.IsYoung(variant), wild = breed is >= Breeds.AlpineIbex and <= Breeds.Takin or Breeds.DagestanTur;
        bool alpine = breed == Breeds.AlpineIbex, nubian = breed == Breeds.NubianIbex, markhor = breed == Breeds.Markhor, snow = breed == Breeds.SnowGoat;
        bool muskox = breed == Breeds.Muskox, takin = breed == Breeds.Takin, heavy = muskox || takin;
        bool angora = breed == Breeds.Angora, sirohi = breed == Breeds.Sirohi, valais = breed == Breeds.Valais, lop = breed == Breeds.NubianGoat, tur = breed == Breeds.DagestanTur;
        var b = new FigureBuilder();
        Vector3 Hue(int young, int he, int she) => Coat.Rgb(kid ? young : buck ? he : she);
        var coat = alpine ? Hue(0x8F7E69, 0x6E6052, 0x867561) : nubian ? Hue(0xC2A47C, 0xA98B64, 0xBB9B70) : markhor ? Hue(0xA28C70, 0x968A78, 0xA68D6E)
            : snow ? Hue(0xDDD7C9, 0xE2DCCE, 0xE6E1D6) : muskox ? Hue(0x5A4434, 0x3D2B1F, 0x47342A) : takin ? Hue(0x6E5236, 0xC99A46, 0xD9AE5C) 
            : angora ? Hue(0xEDE6D8, 0xDFD6C4, 0xE9E2D3) : sirohi ? Hue(0xA8693D, 0x8A4F2B, 0x9E5F36) : valais ? Hue(0x2B2623, 0x1D1917, 0x231F1C) : lop ? Hue(0x7A4427, 0x2B211C, 0x6B3920) : tur ? Hue(0x8C6A4A, 0x6F4A30, 0x8A6342) : Hue(0x91755A, 0x7E6D5A, 0x806851);
        var dark = alpine ? Hue(0x51453A, 0x37302A, 0x4C4137) : nubian ? Hue(0x6B5237, 0x33291F, 0x5A452F) : markhor ? Hue(0x5F4E3C, 0x4C443B, 0x5E4D3B)
            : snow ? Hue(0xB0A795, 0xB3A993, 0xBBB29F) : muskox ? Hue(0x36281D, 0x1F1610, 0x281D15) : takin ? Hue(0x3B2B1C, 0x463424, 0x5D472F) 
            : angora ? Hue(0xC4B9A4, 0xA99B82, 0xBCB09A) : sirohi ? Hue(0x4E2C19, 0x35201A, 0x47291A) : valais ? Hue(0x151210, 0x0F0D0C, 0x12100E) : lop ? Hue(0x3A2015, 0x15100E, 0x32190F) : tur ? Hue(0x4C3828, 0x33231A, 0x4A3424) : Hue(0x4F3D2E, 0x453A31, 0x423429);
        var pale = alpine ? Hue(0xC4B8A5, 0xB5A995, 0xC1B5A1) : nubian ? Hue(0xE3D7C0, 0xE0D4BD, 0xE4D9C4) : markhor ? Hue(0xCDC1AC, 0xCFC7B7, 0xD2C7B3)
            : snow ? Hue(0xF1EEE6, 0xF1EEE6, 0xF4F1EA) : muskox ? Hue(0xAD9C82, 0xBBAA8E, 0xB5A48A) : takin ? Hue(0x92744C, 0xE2BF70, 0xEACB82) 
            : angora ? Coat.Rgb(0xF6F2E9) : sirohi ? Hue(0xD6B08A, 0xC89C72, 0xD9B48D) : valais ? Hue(0xEFEAE0, 0xE6E0D3, 0xEDE8DD) : lop ? Hue(0xD9C6AE, 0xBFA88C, 0xDCC9B2) : tur ? Hue(0xCBB393, 0xBFA27E, 0xCDB594) : Coat.Rgb(buck ? 0xB3A48C : 0xCFC5B2);
        var skin = Coat.Rgb(0xA98478);
        bool shaggy = snow || muskox || angora || valais ? !kid : buck && !alpine && !nubian && !takin && !sirohi && !lop && !tur; // lange Fransen an Hals und Bauch
        float w = (buck ? 1.1f : 1) * (alpine || snow ? 1.06f : nubian ? 0.985f : muskox ? 1.34f : takin ? 1.27f : tur ? 1.14f : angora ? 1.04f : lop ? 0.99f : sirohi ? 1.03f : 1), front = kid ? 0.045f : 0, rear = kid ? -0.05f : 0; // das Zicklein ist kurz: Beine rücken zusammen
        float g = kid ? 1.18f : 1; // die Maße unten gelten für die Ziege; das Zicklein wird so viel größer gebaut, damit es im Spiel nicht zu winzig ist
        bool calf = kid && heavy; // die Kälber der beiden Schweren: stämmig, wollig, kurzer Hals
        var skull = (calf ? new Vector3(0, 0.7f, -0.315f) : kid ? new Vector3(0, 0.735f, -0.285f) : new Vector3(0, 0.735f, -0.355f)) * g;
        float k = (kid ? 1.0f * g : buck ? 0.84f : 0.8f) * (heavy ? kid ? 1.06f : 1.14f : 1), snout = kid ? 0.74f : 1;

        Vector3 V(float x, float y, float z) => new Vector3(x, y, z) * g;
        void Bar(Joint joint, Vector3 from, Vector3 to, float width, float up, float down, Paint paint, float roll = 0) => b.Beam(joint, from * g, to * g, width * g, up * g, down * g, (p, n) => paint(p / g, n), roll);
        Vector3 H(float x, float y, float z) => skull + new Vector3(x, y, z < -0.12f ? -0.12f + (z + 0.12f) * snout : z) * k; // Orte am Kopf, vom Kopfgelenk aus
        float end = rear * 1.4f;
        Spine(b, body: V(0, 0.48f, 0), neck: V(0, 0.5f, -0.2f + front), head: skull, jaw: H(0, -0.02f, -0.05f), eyes: H(0, 0.06f, -0.095f), ear: H(0.07f, 0.085f, -0.02f),
            tail: V(0, 0.575f, 0.31f + end), tailTip: V(0, heavy ? 0.53f : 0.64f, 0.355f + end));
        LegPivots(b, Joint.FrontLeft, V(0.085f, 0.5f, -0.195f + front), V(0.077f, 0.222f, -0.203f + front), V(0.077f, 0.066f, -0.193f + front));
        LegPivots(b, Joint.BackLeft, V(0.08f, 0.51f, 0.215f + rear), V(0.079f, 0.236f, 0.302f + rear), V(0.079f, 0.066f, 0.268f + rear));

        // Fell überall nach demselben Muster, damit Schulter und Keule zum Rumpf passen
        Vector3 Hide(Vector3 p, Vector3 n)
        {
            float patch = Coat.Noise(p, 10, 4) - 0.5f;
            if (angora)
            {
                // Locken: runde, versetzte Kringel mit Schatten dazwischen, statt glatter Haare
                float curl = Coat.Noise(p with { Y = p.Y * 0.62f }, 27, 6);
                return Coat.Mix(Coat.Mix(coat, pale, Coat.Step(0.5f, 0.8f, curl)), dark, Coat.Step(0.42f, 0.2f, curl) * 0.75f + Coat.Step(0.42f, 0.3f, p.Y) * 0.2f);
            }
            if (valais) return p.Z + 0.025f * patch < 0.005f ? Coat.Mix(coat, dark, Coat.Noise(p, 13, 2) * 0.6f) : Coat.Mix(pale, pale * 0.86f, Coat.Noise(p, 12, 8)); // scharfe Grenze mitten im Leib
            if (sirohi)
            {
                // Rostbraun mit dunklen Wolken und hellen Sprenkeln, der Bauch heller
                var s = Coat.Mix(coat, dark, Coat.Step(0.56f, 0.68f, Coat.Noise(p, 8.5f, 12)) * 0.85f);
                s = Coat.Mix(s, pale, Coat.Step(0.66f, 0.74f, Coat.Noise(p, 15, 21)) * 0.8f);
                return Coat.Mix(s, dark, Coat.Step(0.6f, 1f, n.Y) * Coat.Step(0.05f, 0.018f, MathF.Abs(p.X)) * 0.7f);
            }
            if (lop) return Coat.Mix(Coat.Mix(coat, coat * 1.35f, Coat.Step(0.35f, 0.9f, n.Y) * 0.35f), dark, Coat.Step(0.5f, 0.36f, p.Y + 0.05f * patch) * 0.45f + Coat.Step(0.7f, 1f, n.Y) * Coat.Step(0.04f, 0.015f, MathF.Abs(p.X)) * 0.6f);
            if (tur)
            {
                // fuchsbraun, dunkler Aalstrich und dunkle Brust, der Bauch hell abgesetzt
                var t = Coat.Mix(coat, coat * 1.14f, Coat.Step(0.6f, 1f, n.Y));
                t = Coat.Mix(t, dark, Coat.Step(0.6f, 1f, n.Y) * Coat.Step(0.05f, 0.018f, MathF.Abs(p.X)) * 0.8f + Coat.Step(-0.14f, -0.3f, p.Z + 0.1f * patch) * (kid ? 0.05f : buck ? 0.55f : 0.2f));
                return Coat.Mix(t, pale, Coat.Step(0.415f, 0.385f, p.Y + 0.05f * patch) * (n.Y < 0.5f ? 0.8f : 0));
            }
            var c = Coat.Mix(coat, coat * 1.16f, takin ? 0 : Coat.Step(0.6f, 1f, n.Y)); // beim Takin wirkte der helle Rücken wie ein Brett
            c = Coat.Mix(c, dark, Coat.Step(0.52f, 0.38f, p.Y + 0.06f * patch) * (snow ? 0.15f : nubian ? 0 : buck ? 0.5f : 0.3f)); // zum Bauch hin dunkler
            c = Coat.Mix(c, dark, Coat.Step(0.6f, 1f, n.Y) * Coat.Step(0.05f, 0.018f, MathF.Abs(p.X)) * (snow || muskox ? 0 : takin ? 0.55f : 0.75f)); // Aalstrich
            if (snow || takin) return c;
            // der helle Sattel des Moschusochsen hinter dem Buckel, nur mitten auf dem Rücken: bis zur Flanke wirkte er wie ein Kistenrand
            if (muskox) return Coat.Mix(c, pale, Coat.Step(0.45f, 0.9f, n.Y) * Coat.Step(0.15f, 0.08f, MathF.Abs(p.Z - 0.07f + 0.05f * patch)) * Coat.Step(0.19f, 0.09f, MathF.Abs(p.X)) * (kid ? 0.3f : 0.75f));
            if (nubian) return Coat.Mix(c, dark, Coat.Step(-0.16f, -0.3f, p.Z + 0.08f * patch) * (kid ? 0 : buck ? 0.75f : 0.2f)); // dunkle Brust
            if (wild) c = Coat.Mix(c, dark, Coat.Step(-0.1f, -0.3f, p.Z + 0.12f * patch) * (kid ? 0.05f : buck ? 0.45f : 0.2f));
            else if (buck) c = Coat.Mix(c, dark, Coat.Step(-0.06f, -0.26f, p.Z + 0.12f * patch) * 0.6f); // Schulter, Hals und Brust dunkel
            else
            {
                // Schecken: beim Zicklein ein breites Band um den Leib, bei der Ziege einzelne Flecken an der Flanke
                float band = kid ? MathF.Abs(p.Z - 0.02f + (p.Y - 0.5f) * 0.25f) / 0.095f : new Vector2((p.Z - 0.06f) / 0.14f, (p.Y - 0.44f) / 0.12f).Length();
                c = Coat.Mix(c, pale, Coat.Step(1.2f, 0.85f, band + (Coat.Noise(p, 13, 5) - 0.5f) * 1.5f) * Coat.Step(-0.14f, -0.08f, p.Z) * 0.85f);
            }
            return c;
        }
        // Die beiden Schweren tragen sichtbare Haarsträhnen: helle und dunkle im goldenen, braune im dunklen Fell
        Vector3 Locks(Vector3 c, Vector3 p, Vector3 n, Vector3 flow)
        {
            if (muskox) return Coat.Strands(c, Coat.Mix(coat, pale, 0.34f), p, n, flow, 0.2f);
            c = Coat.Strands(c, pale, p, n, flow, 0.05f);
            return Coat.Strands(c, dark, p + new Vector3(0.21f, 0.13f, 0.17f), n, flow, 0.06f);
        }
        Vector3 Body(Vector3 p, Vector3 n)
        {
            var c = Hide(p, n);
            float edge = p.Y - (kid ? 0.405f : 0.365f) - 0.04f * (Coat.Noise(p, 18) - 0.5f);
            if (n.Y < 0.5f && n.Z < 0.5f && (!buck || nubian || alpine) && !heavy && !(angora || sirohi || valais || lop || tur)) c = Coat.Mix(c, pale, Coat.Step(0.02f, -0.015f, edge) * 0.85f);
            var flow = new Vector3(0, shaggy || takin ? -1 : -0.6f, shaggy || takin ? 0.4f : 1);
            if (takin)
            {
                // goldene Schultern, zum Bauch und zum Hinterviertel dunkler, ein breiter dunkler Streif über den Rücken
                c = Coat.Mix(c, pale, Coat.Step(0.0f, -0.2f, p.Z) * Coat.Step(0.44f, 0.6f, p.Y) * 0.4f);
                c = Coat.Mix(c, dark, Coat.Step(0.46f, 0.34f, p.Y) * 0.45f + Coat.Step(0.12f, 0.3f, p.Z) * 0.3f * Coat.Noise(p, 11, 2));
                c = Coat.Mix(c, dark, Coat.Step(0.55f, 0.9f, n.Y) * Coat.Step(0.075f, 0.03f, MathF.Abs(p.X)) * 0.55f);
                c = Coat.Mix(c, dark, Coat.Step(0.3f, 0.9f, n.Y) * (0.08f + 0.3f * Coat.Noise(p, 15, 7))); // fleckig statt glatter Deckel
            }
            var fur = Coat.Pelt(c, p, n, flow, shaggy || takin ? 1.3f : 1);
            return heavy ? Locks(fur, p, n, flow) : fur;
        }
        if (calf)
        {
            Bar(Joint.Body, new(0, 0.53f, 0.262f), new(0, 0.545f, 0.06f), 0.31f, 0.084f, 0.14f, Body); // Kruppe
            Bar(Joint.Body, new(0, 0.522f, 0.15f), new(0, 0.515f, -0.07f), 0.35f, 0.093f, 0.172f, Body); // Bauch
            Bar(Joint.Body, new(0, 0.515f, -0.02f), new(0, 0.545f, -0.232f), 0.33f, 0.101f, 0.166f, Body); // Brust
            Bar(Joint.Body, new(0, 0.5f, -0.2f), new(0, 0.52f, -0.272f), 0.21f, 0.085f, 0.09f, Body); // Vorderbrust
            FigureBuilder.Both(s => b.Fringe(Joint.Body, V(s * 0.166f, 0.362f, -0.19f), V(s * 0.166f, 0.362f, 0.14f), new(0, -1, 0), 0.05f * g, (p, n) => Body(p / g, n), 0.85f)); // Flaum am Bauch
        }
        else if (kid)
        {
            Bar(Joint.Body, new(0, 0.53f, 0.27f), new(0, 0.543f, 0.07f), 0.24f, 0.075f, 0.112f, Body); // Kruppe
            Bar(Joint.Body, new(0, 0.522f, 0.14f), new(0, 0.515f, -0.07f), 0.276f, 0.084f, 0.136f, Body); // Bauch
            Bar(Joint.Body, new(0, 0.515f, -0.02f), new(0, 0.538f, -0.225f), 0.256f, 0.091f, 0.134f, Body); // Brust
            Bar(Joint.Body, new(0, 0.5f, -0.195f), new(0, 0.515f, -0.255f), 0.15f, 0.075f, 0.075f, Body); // Vorderbrust
        }
        else
        {
            Bar(Joint.Body, new(0, 0.53f, 0.345f), new(0, 0.55f, 0.1f), 0.28f * w, takin ? 0.05f : 0.082f, 0.14f, Body); // Kruppe
            Bar(Joint.Body, new(0, 0.528f, 0.18f), new(0, 0.515f, -0.08f), 0.326f * w, takin ? 0.065f : heavy ? 0.11f : 0.085f, 0.195f, Body); // Bauch; bei den Schweren ohne Delle im Rücken
            Bar(Joint.Body, new(0, 0.512f, -0.02f), new(0, 0.54f, -0.295f), 0.3f * w, takin ? 0.06f : 0.1f, 0.17f, Body); // Brust
            if (!takin) Bar(Joint.Body, new(0, 0.598f, -0.01f), new(0, 0.63f, -0.245f), 0.15f * w, 0.034f, 0.025f, Body); // Widerrist
            Bar(Joint.Body, new(0, 0.495f, -0.265f), new(0, 0.512f, -0.33f), 0.202f * w, 0.088f, 0.095f, Body); // Vorderbrust
            if (snow || angora) Bar(Joint.Body, new(0, 0.6f, 0.12f), new(0, 0.675f, -0.215f), 0.205f * w, 0.036f, 0.04f, Body); // Buckel
            if (muskox) Bar(Joint.Body, new(0, 0.605f, 0.09f), new(0, 0.708f, -0.235f), 0.232f * w, 0.047f, 0.052f, Body); // hoher Buckel
            if (takin)
            {
                // im Querschnitt rund: ein schmaler Grat, der zum hohen Widerrist ansteigt, und schräge Seiten hinab zur Flanke.
                // Ein breiter flacher Deckel sah aus wie eine Kiste
                Bar(Joint.Body, new(0, 0.555f, 0.3f), new(0, 0.648f, -0.235f), 0.15f * w, 0.055f, 0.08f, Body);
                FigureBuilder.Both(s => Bar(Joint.Body, new(s * 0.1f * w, 0.548f, 0.29f), new(s * 0.104f * w, 0.612f, -0.232f), 0.11f * w, 0.035f, 0.07f, Body, s * 0.72f));
                Bar(Joint.Body, new(0, 0.6f, -0.2f), new(0, 0.55f, -0.33f), 0.23f * w, 0.06f, 0.11f, Body); // fällt zur Brust ab
            }
            // schräge Seiten vom Höcker zur Flanke: sonst sieht der Rücken von vorn aus wie eine offene Kiste
            if (muskox)
            {
                FigureBuilder.Both(s => Bar(Joint.Body, new(s * 0.152f, 0.548f, 0.205f), new(s * 0.156f, 0.668f, -0.224f), 0.14f, 0.031f, 0.05f, Body, s * 0.62f));
                Bar(Joint.Body, new(0, 0.607f, 0.292f), new(0, 0.648f, -0.03f), 0.174f * w, 0.031f, 0.03f, Body); // Rückenwölbung, damit die Mitte nicht einsinkt
                // der Widerrist fällt schräg zur Brust ab: mit gesenktem Hals stünden dort sonst Stufen
                Bar(Joint.Body, new(0, 0.722f, -0.218f), new(0, 0.566f, -0.338f), 0.222f * w, 0.02f, 0.085f, Body);
            }
        }

        // Hals: setzt tief in der Brust an, damit er sich beim Fressen ohne Lücke senkt; beim Bock dick und zottig
        Vector3 Neck(Vector3 p, Vector3 n)
        {
            var flow = new Vector3(0, -1, 0.3f);
            var c = Coat.Mix(Hide(p, n), pale, buck || valais || lop ? 0 : Coat.Step(-0.3f, -0.8f, n.Y) * 0.2f);
            if (takin) c = Coat.Mix(c, dark, Coat.Step(-0.2f, -0.8f, n.Y) * 0.45f); // die Kehle ist dunkel
            var fur = Coat.Pelt(c, p, n, flow, shaggy || takin ? 1.3f : 0.8f);
            return heavy ? Locks(fur, p, n, flow) : fur;
        }
        float thick = muskox && !kid ? 1.55f : takin && !kid ? 1.42f : snow && !kid ? 1.35f : angora && !kid ? buck ? 1.46f : 1.38f : tur && !kid ? buck ? 1.42f : 1.3f : lop ? 1.02f : sirohi ? 1.05f : buck ? 1.28f : 1;
        if (calf)
        {
            Bar(Joint.Neck, new(0, 0.53f, -0.15f), new(0, 0.624f, -0.262f), 0.19f, 0.078f, 0.1f, Neck);
            Bar(Joint.Neck, new(0, 0.598f, -0.232f), new(0, 0.7f, -0.318f), 0.154f, 0.066f, 0.08f, Neck);
        }
        else if (kid)
        {
            Bar(Joint.Neck, new(0, 0.535f, -0.125f), new(0, 0.66f, -0.225f), 0.128f, 0.063f, 0.078f, Neck);
            Bar(Joint.Neck, new(0, 0.62f, -0.195f), new(0, 0.762f, -0.295f), 0.106f, 0.053f, 0.063f, Neck);
        }
        else
        {
            Bar(Joint.Neck, new(0, 0.53f, -0.185f), new(0, 0.665f, -0.302f), 0.166f * thick, 0.082f, 0.1f * thick, Neck);
            Bar(Joint.Neck, new(0, 0.62f, -0.27f), new(0, 0.77f, -0.37f), 0.13f * thick, 0.066f, 0.078f * thick, Neck);
        }

        // Kopf: Schädel, gerade abfallende Schnauze mit hellem Streif über das Auge, dunkle Nase und eigener Kiefer
        var mask = angora ? Coat.Mix(coat, skin, 0.22f) : Coat.Mix(coat, dark, snow || sirohi || lop || tur ? 0.05f : takin ? 0.35f : muskox ? 0.3f : nubian ? 0.2f : buck ? 0.45f : 0.15f);
        Vector3 Face(Vector3 p, Vector3 n)
        {
            var q = (p - skull) / k;
            var c = Coat.Mix(mask, dark, Coat.Step(0.4f, 0.9f, n.Y) * (q.Z < -0.03f ? 0.55f : 0.2f)); // Nasenrücken
            if (sirohi) c = Coat.Mix(c, dark, Coat.Step(0.55f, 0.7f, Coat.Noise(p, 16, 12)) * 0.6f);
            if (lop && !kid) c = Coat.Mix(c, pale, Coat.Step(0.55f, 0.75f, Coat.Noise(p, 26, 5)) * 0.35f); // grau gestichelt
            if (tur) c = Coat.Mix(c, pale, Coat.Step(-0.02f, -0.06f, q.Y - q.Z * -0.2f) * 0.5f);
            float line = 0.06f + (q.Z + 0.095f) * 0.36f; // läuft schräg vom Auge zum Maul
            if (!wild && !angora && !sirohi && !valais && MathF.Abs(n.X) > 0.5f) c = Coat.Mix(c, pale, Coat.Step(0.034f, 0.018f, MathF.Abs(q.Y - line)) * 0.85f);
            if (takin) c = Coat.Mix(c, dark, Coat.Step(-0.13f, -0.22f, q.Z) * 0.9f); // dunkle Nase
            if (muskox) c = Coat.Mix(c, pale, Coat.Step(-0.19f, -0.24f, q.Z) * 0.8f); // helles Maul
            if (kid && breed == Breeds.PlainGoat && n.Y > 0.5f && MathF.Abs(q.X) < 0.02f) c = pale; // Blesse
            return Coat.Pelt(c, p, n, new Vector3(0, 0.3f, 1), 0.6f);
        }
        Vector3 Mouth(Vector3 p, Vector3 n) => Coat.Pelt(takin || valais ? Coat.Mix(dark, mask, n.Y > 0.5f ? 0.2f : 0) : lop ? Coat.Mix(pale, mask, 0.45f) : Coat.Mix(pale, mask, n.Y > 0.5f ? 0.3f : 0), p, n, Vector3.UnitZ, 0.5f);
        bool roman = (takin || lop) && !kid; // die große gewölbte Nase des Takins, die Ramsnase der Nubischen Ziege
        b.Beam(Joint.Head, H(0, 0.045f, 0.04f), H(0, 0.042f, -0.13f), 0.15f * k, 0.064f * k, 0.088f * k, Face); // Schädel
        b.Beam(Joint.Head, H(0, 0.05f, -0.075f), H(0, 0.002f, -0.27f), (roman ? 0.128f : 0.106f) * k, 0.047f * k, (roman ? 0.062f : 0.053f) * k, Face); // Schnauze
        b.Beam(Joint.Head, H(0, 0.013f, -0.235f), H(0, -0.009f, -0.315f), (roman ? 0.118f : 0.095f) * k, 0.042f * k, (roman ? 0.05f : 0.042f) * k, Mouth); // Maul
        b.Beam(Joint.Head, H(0, 0.012f, -0.3f), H(0, 0.006f, kid ? -0.336f : -0.324f), (roman ? 0.078f : 0.05f) * k, (lop ? 0.021f : roman ? 0.028f : 0.017f) * k, (roman ? 0.024f : 0.018f) * k, (p, _) => Coat.Grain(angora ? Coat.Rgb(0xB98A7E) : Coat.Rgb(snow || valais ? 0x151211 : 0x2B211D), p)); // Nase
        b.Beam(Joint.Jaw, H(0, -0.042f, -0.03f), H(0, -0.053f, -0.292f), 0.083f * k, 0.034f * k, 0.028f * k, (p, n) => (p.Z - skull.Z) / k < -0.2f * snout ? Mouth(p, n) : Face(p, n));
        if (roman)
        {
            // Höcker auf dem Nasenrücken und Nüstern
            b.Beam(Joint.Head, H(0, lop ? 0.082f : 0.078f, -0.11f), H(0, lop ? 0.028f : 0.033f, -0.264f), 0.094f * k, 0.036f * k, 0.026f * k, Face);
            b.Beam(Joint.Head, H(0, 0.09f, -0.14f), H(0, 0.059f, -0.212f), 0.062f * k, 0.022f * k, 0.02f * k, Face);
            FigureBuilder.Both(s => b.Box(Joint.Head, H(s * 0.04f, 0.012f, -0.318f), new Vector3(0.02f, 0.022f, 0.02f) * k, (p, _) => Coat.Grain(Coat.Rgb(0x120E0C), p)));
        }
        SquareEyes(b, H(0.0765f, 0.06f, -0.095f), new Vector2(0.054f, 0.042f) * k, Coat.Rgb(snow || muskox ? 0x3A2A1C : 0x8A713C));

        // Ohren: hängen als schräge Platten neben den Wangen; beim Zicklein und den Bergziegen stehen sie zur Seite
        FigureBuilder.Both(s =>
        {
            var ear = Of(s, Joint.EarLeft);
            Vector3 Outside(Vector3 p) => Coat.Mix(coat, dark, snow ? 0.1f : wild ? 0.35f : buck ? 0.6f : 0.55f);
            if (lop || sirohi)
            {
                // lange Hängeohren in drei Stücken: vom Kopf weg, neben der Wange herab, die Spitze leicht nach vorn gedreht; bei der Nubischen Ziege bis unter das Kinn
                float reach = (lop ? 1.32f : 1.02f) * (kid ? 0.86f : 1), wide = lop ? 1.22f : 1;
                Vector3 Ear(Vector3 p, Vector3 n)
                {
                    var c = n.X * s < -0.5f ? Coat.Mix(pale, skin, 0.65f) : lop ? Coat.Mix(coat, pale, kid ? 0.1f : 0.25f + 0.55f * Coat.Step(0.45f, 0.75f, Coat.Noise(p, 22, 9))) : Coat.Mix(coat, dark, 0.35f + 0.4f * Coat.Noise(p, 13, 3));
                    return Coat.Pelt(c, p, n, -Vector3.UnitY, 0.7f);
                }
                b.Box(ear, H(s * 0.094f, 0.05f, -0.012f), new Vector3(0.024f, 0.08f, 0.056f * wide) * k, Ear, 0.05f, s * -0.3f, s * 0.75f);
                b.Box(ear, H(s * 0.118f, 0.05f - 0.075f * reach, -0.018f), new Vector3(0.018f, 0.115f * reach, 0.074f * wide) * k, Ear, 0.08f, s * -0.3f, s * 0.14f);
                b.Box(ear, H(s * 0.122f, 0.05f - 0.165f * reach, -0.034f), new Vector3(0.016f, 0.09f * reach, 0.062f * wide) * k, Ear, 0.2f, s * -0.5f, s * -0.05f);
            }
            else if (kid || wild)
            {
                Vector3 Ear(Vector3 p, Vector3 n) => Coat.Pelt(n.Z < -0.5f ? Coat.Mix(pale, skin, 0.5f) : Outside(p), p, n, Vector3.UnitX, 0.6f);
                b.Box(ear, H(s * 0.107f, 0.066f, -0.012f), new Vector3(0.09f, 0.058f, 0.02f) * k, Ear, 0.2f, s * -0.3f, s * -0.4f);
                b.Box(ear, H(s * 0.15f, 0.046f, 0f), new Vector3(0.05f, 0.046f, 0.016f) * k, Ear, 0.2f, s * -0.45f, s * -0.55f);
            }
            else
            {
                Vector3 Ear(Vector3 p, Vector3 n) => Coat.Pelt(n.X * s < -0.5f ? Coat.Mix(pale, skin, 0.6f) : Coat.Mix(Outside(p), pale, buck ? 0 : Coat.Step(-0.01f, -0.05f, (p.Y - skull.Y) / k) * 0.5f), p, n, -Vector3.UnitY, 0.7f);
                b.Box(ear, H(s * 0.087f, 0.045f, -0.012f), new Vector3(0.022f, 0.1f, 0.056f) * k, Ear, 0.1f, s * -0.35f, s * 0.42f);
                b.Box(ear, H(s * 0.112f, -0.03f, -0.014f), new Vector3(0.018f, 0.09f, 0.066f) * k, Ear, 0.05f, s * -0.35f, s * 0.24f);
            }
        });

        // Hörner: steigen von der Stirn auf und biegen sich nach hinten, beim Bock wie ein Säbel bis über den Nacken; Steinböcke tragen Wülste darauf (knobs)
        var (horn, ring) = snow ? (Coat.Rgb(0x2D2926), Coat.Rgb(0x141210)) : (Coat.Rgb(buck ? 0x85755E : 0x8B7C64), Coat.Rgb(0x3C3127));
        void Horns(float arc, float sweep, float spread, float root, float tip, int pieces, float knobs = 0) => FigureBuilder.Both(s => CaprineHorn(b, t =>
        {
            float turn = (-10 + sweep * t) * MathF.PI / 180;
            return H(s * (0.034f + spread * t * (0.5f + 0.5f * t)), 0.085f + arc * (MathF.Sin(turn) + 0.17f), -0.045f + arc * (1 - MathF.Cos(turn)));
        }, t => (tip + (root - tip) * MathF.Pow(1 - t, 0.8f)) * (1 + knobs * ((int)(t * pieces) % 2)) * k, pieces, horn, ring));
        // Schraubenziege: Die Hörner stehen als V nach oben und hinten und winden sich um sich selbst
        void Corkscrew(float length, float turns, float coil, float root, float tip, int pieces) => FigureBuilder.Both(s => CaprineHorn(b, t =>
        {
            float turn = turns * t * MathF.Tau, r = coil * MathF.Sqrt(t) * (1.15f - 0.5f * t);
            return H(s * (0.034f + 0.36f * length * t + r * MathF.Sin(turn)), 0.09f + 0.86f * length * t, -0.03f + 0.42f * length * t - r * MathF.Cos(turn));
        }, t => (tip + (root - tip) * MathF.Pow(1 - t, 0.8f)) * k, pieces, horn, ring));
        if (calf) FigureBuilder.Both(s => b.Box(Joint.Head, H(s * 0.042f, 0.112f, -0.042f), new Vector3(0.024f, 0.034f, 0.026f) * k, (p, _) => Coat.Grain(Coat.Rgb(0x3A2E22), p, 0.2f), 0.3f)); // Hornknospen
        else if (kid) { }
        else if (muskox) FigureBuilder.Both(s => CaprineHorn(b, t =>
            // von der Stirnmitte erst breit nach außen, dann neben dem Gesicht herab, die Spitze biegt wieder hoch; so weit außen, dass das Halfter darunter durchläuft
            H(s * (0.012f + 0.185f * MathF.Sin(MathF.Min(t / 0.6f, 1) * MathF.PI / 2)), 0.11f - 0.15f * MathF.Pow(MathF.Sin(MathF.Min(t / 0.72f, 1) * MathF.PI / 2), 2) + 0.27f * MathF.Max(0, t - 0.68f), -0.038f - 0.025f * t - 0.06f * t * t),
            t => (0.017f + ((buck ? 0.082f : 0.058f) - 0.017f) * MathF.Pow(1 - t, 0.75f)) * k, buck ? 7 : 6, Coat.Rgb(0xB4A587), Coat.Rgb(0x2E261E)));
        else if (takin)
        {
            // erst zur Seite, dann im Bogen nach hinten und oben, aus einem breiten Hornsockel auf der Stirn
            b.Box(Joint.Head, H(0, 0.113f, -0.048f), new Vector3(0.096f, 0.036f, 0.066f) * k, (p, _) => Coat.Grain(Coat.Rgb(0x3A2E22), p, 0.25f), 0.12f);
            FigureBuilder.Both(s => CaprineHorn(b, t =>
                H(s * (0.036f + 0.14f * MathF.Sin(t * MathF.PI * 0.62f)), 0.11f + 0.085f * t * t + 0.022f * MathF.Sin(t * MathF.PI), -0.05f + 0.17f * t * t),
                t => (0.018f + ((buck ? 0.07f : 0.052f) - 0.018f) * MathF.Pow(1 - t, 0.8f)) * k, 9, Coat.Rgb(0x7A664C), Coat.Rgb(0x1F1913)));
        }
        else if (alpine) Horns(buck ? 0.33f : 0.15f, buck ? 128 : 70, buck ? 0.155f : 0.045f, buck ? 0.08f : 0.042f, buck ? 0.033f : 0.022f, buck ? 12 : 4, buck ? 0.2f : 0);
        else if (nubian) Horns(buck ? 0.3f : 0.14f, buck ? 185 : 75, buck ? 0.145f : 0.04f, buck ? 0.058f : 0.036f, 0.02f, buck ? 13 : 4, buck ? 0.2f : 0);
        else if (markhor) Corkscrew(buck ? 0.62f : 0.2f, buck ? 2.1f : 1, buck ? 0.055f : 0.02f, buck ? 0.075f : 0.042f, 0.024f, buck ? 16 : 5);
        else if (angora && buck) FigureBuilder.Both(s => CaprineHorn(b, t =>
            // flach zur Seite und nach hinten, in anderthalb weiten Windungen
            H(s * (0.036f + 0.235f * t + 0.03f * MathF.Sin(t * 9.5f)), 0.088f + 0.045f * MathF.Sin(t * 9.5f + 0.4f) + 0.035f * t, -0.035f + 0.15f * MathF.Sin(t * 2.1f) - 0.05f * t),
            t => (0.02f + 0.046f * MathF.Pow(1 - t, 0.8f)) * k, 11, Coat.Rgb(0xB9A88A), Coat.Rgb(0x6A5A43)));
        else if (angora) Horns(0.12f, 95, 0.075f, 0.036f, 0.018f, 4);
        else if (sirohi) FigureBuilder.Both(s => CaprineHorn(b, t =>
            // kurz, nach oben und hinten, die Spitze dreht nach außen
            H(s * (0.034f + 0.035f * t + 0.05f * t * t), 0.09f + (buck ? 0.15f : 0.085f) * MathF.Sin(t * 1.35f), -0.045f + (buck ? 0.13f : 0.075f) * t * t),
            t => (0.017f + (buck ? 0.037f : 0.022f) * MathF.Pow(1 - t, 0.8f)) * k, buck ? 6 : 4, Coat.Rgb(0x5E5142), Coat.Rgb(0x2A221B)));
        else if (valais) Horns(buck ? 0.31f : 0.17f, buck ? 118 : 88, buck ? 0.2f : 0.075f, buck ? 0.068f : 0.042f, 0.022f, buck ? 11 : 5);
        else if (lop) { if (buck) Horns(0.12f, 105, 0.05f, 0.044f, 0.02f, 4); } // die Geiß ist hornlos
        else if (tur) FigureBuilder.Both(s => CaprineHorn(b, t =>
        {
            // dick und glatt: von der Stirn steil nach außen, im weiten Bogen nach hinten, die Spitzen wieder nach innen und oben
            float size = buck ? 1 : 0.42f, turn = t * (buck ? 3.35f : 2);
            return H(s * (0.045f + size * (0.25f * MathF.Sin(MathF.Min(turn * 0.72f, 2.5f)))), 0.088f + size * (0.15f * MathF.Sin(turn * 0.95f)), -0.04f + size * 0.17f * (1 - MathF.Cos(turn * 0.88f)));
        }, t => (0.026f + ((buck ? 0.104f : 0.05f) - 0.026f) * MathF.Pow(1 - t, 0.7f)) * k, buck ? 13 : 5, Coat.Rgb(0x4A4038), Coat.Rgb(0x2C2520)));
        else if (snow) Horns(0.17f, buck ? 72 : 64, 0.05f, buck ? 0.05f : 0.042f, 0.018f, 5);
        else if (buck) Horns(0.2f, 160, 0.17f, 0.066f, 0.022f, 9);
        else Horns(0.13f, 75, 0.05f, 0.042f, 0.022f, 3);

        if (muskox && !kid) // breite Hornplatte, die beide Hörner auf der Stirn verbindet
            b.Box(Joint.Head, H(0, 0.103f, -0.044f), new Vector3(0.062f, buck ? 0.05f : 0.036f, 0.07f) * k, (p, _) => Coat.Grain(Coat.Mix(Coat.Rgb(0xB4A587), Coat.Rgb(0x6E5F48), Coat.Noise(p, 40)), p, 0.25f), 0.14f);
        if (takin && !kid)
        {
            // Zottelhaar an Kehle, Brust und Bauch und ein kurzer dunkler Kamm im Nacken
            FigureBuilder.Both(s =>
            {
                b.Fringe(Joint.Body, new(s * 0.166f * w, 0.53f, -0.17f), new(s * 0.166f * w, 0.53f, 0.3f), new(s * 0.12f, -1, 0.15f), 0.1f, Body, 0.75f); // Zotteln an der Flanke
                b.Fringe(Joint.Neck, new(s * 0.052f, 0.562f, -0.345f), new(s * 0.05f, 0.672f, -0.41f), new(0, -1, -0.15f), 0.095f, Neck, 0.85f);
                b.Fringe(Joint.Body, new(s * 0.068f, 0.415f, -0.322f), new(s * 0.14f, 0.374f, -0.218f), new(0, -1, 0), 0.08f, Body, 0.85f);
                b.Fringe(Joint.Body, new(s * 0.17f, 0.352f, -0.07f), new(s * 0.17f, 0.357f, 0.17f), new(0, -1, 0), 0.058f, Body, 0.8f);
            });
            b.Fringe(Joint.Neck, new(0, 0.735f, -0.245f), new(0, 0.828f, -0.352f), new(0, 0.8f, 0.6f), 0.05f, (p, n) => Coat.Mix(Neck(p, n), dark, 0.6f), 1);
        }

        // Bart am Kinn, hängt am Kiefer nach unten und wackelt beim Kauen mit
        if (!kid && !heavy)
        {
            Vector3 Beard(Vector3 p, Vector3 n) => Coat.Pelt(Coat.Mix(coat, dark, snow || angora ? 0.15f : buck ? 0.75f : 0.45f), p, n, -Vector3.UnitY, 1.2f);
            b.Pivot(Joint.Beard, Joint.Jaw, 0, H(0, -0.05f, -0.235f).Y, H(0, -0.05f, -0.235f).Z);
            float length = (snow || valais ? 1 : buck ? alpine || tur || lop ? 0.55f : 1 : alpine || nubian || tur || lop ? 0.25f : 0.6f) * (markhor ? 1.2f : 1);
            b.Beam(Joint.Beard, H(0, -0.055f, -0.24f), H(0, -0.055f - 0.085f * length, -0.222f), (buck ? 0.05f : 0.034f) * k, 0.03f * k, 0.034f * k, Beard);
            b.Beam(Joint.Beard, H(0, -0.055f - 0.06f * length, -0.227f), H(0, -0.055f - 0.17f * length, -0.197f), (buck ? 0.034f : 0.022f) * k, 0.02f * k, 0.02f * k, Beard);
            if (buck) FigureBuilder.Both(s => b.Fringe(Joint.Beard, H(s * 0.026f, -0.08f, -0.262f), H(s * 0.025f, -0.08f, -0.18f), new(0, -1, 0.15f), 0.15f * k, Beard, 0.95f));
        }

        // Bock: zottige Fransen an Kehle, Brust und Bauch; bei der Schraubenziege eine Mähne, bei der Schneeziege auch als Hosen über den Läufen
        if (shaggy)
        {
            float throat = markhor ? 0.2f : muskox ? 0.19f : angora ? 0.16f : snow || valais ? 0.12f : 0.09f, chest = markhor || muskox || angora ? 0.15f : snow || valais ? 0.12f : 0.07f, belly = markhor ? 0.05f : muskox ? 0.17f : angora ? 0.15f : snow || valais ? 0.11f : 0.085f;
            Vector3 Mane(Vector3 p, Vector3 n) => markhor ? Coat.Pelt(Coat.Mix(pale, coat, 0.3f + 0.4f * Coat.Noise(p, 14, 3)), p, n, -Vector3.UnitY, 1.3f) : Neck(p, n);
            FigureBuilder.Both(s =>
            {
                b.Fringe(Joint.Neck, new(s * 0.055f, 0.565f, -0.355f), new(s * 0.052f, 0.675f, -0.42f), new(0, -1, -0.15f), throat, Mane, 0.85f);
                b.Fringe(Joint.Body, new(s * 0.07f, 0.418f, -0.326f), new(s * 0.142f, 0.375f, -0.22f), new(0, -1, 0), chest, markhor ? Mane : Body, 0.85f);
                b.Fringe(Joint.Body, new(s * 0.172f, 0.355f, -0.07f), new(s * 0.172f, 0.36f, 0.17f), new(0, -1, 0), belly, Body, 0.8f);
                if (angora || valais)
                {
                    // langes Haar an Flanke, Schulter und Keule; bei der Angoraziege in drei Lagen bis über die Knie
                    b.Fringe(Joint.Body, new(s * 0.176f * w, 0.47f, -0.22f), new(s * 0.176f * w, 0.47f, 0.03f), new(s * 0.1f, -1, 0), angora ? 0.17f : 0.13f, Body, 0.92f);
                    b.Fringe(Joint.Body, new(s * 0.172f * w, 0.47f, 0.02f), new(s * 0.166f * w, 0.49f, 0.33f), new(s * 0.1f, -1, 0.05f), angora ? 0.17f : 0.13f, Body, 0.92f);
                    b.Fringe(Joint.Body, new(s * 0.165f * w, 0.575f, -0.2f), new(s * 0.158f * w, 0.575f, 0.31f), new(s * 0.2f, -1, 0.05f), angora ? 0.13f : 0.09f, Body, 0.7f);
                    b.Fringe(Joint.Neck, new(s * 0.098f, 0.6f, -0.21f), new(s * 0.09f, 0.735f, -0.325f), new(s * 0.12f, -1, 0), angora ? 0.12f : 0.09f, Neck, 0.85f);
                }
                if (angora) b.Fringe(Joint.Head, H(s * 0.03f, 0.108f, -0.02f), H(s * 0.045f, 0.1f, -0.085f), new(s * 0.35f, -0.55f, -0.7f), 0.085f * k, Neck, 0.9f); // Stirnlocke
                if (!muskox) return;
                // der Mantel: lange Haare rundum, außen an Flanke, Schulter und Keule, in zwei Lagen
                b.Fringe(Joint.Body, new(s * 0.228f, 0.45f, -0.235f), new(s * 0.228f, 0.44f, 0.035f), new(s * 0.08f, -1, 0), 0.205f, Body, 0.9f);
                b.Fringe(Joint.Body, new(s * 0.217f, 0.43f, 0.06f), new(s * 0.217f, 0.46f, 0.335f), new(s * 0.08f, -1, 0), 0.185f, Body, 0.9f);
                b.Fringe(Joint.Body, new(s * 0.243f, 0.565f, -0.21f), new(s * 0.243f, 0.552f, 0.3f), new(s * 0.16f, -1, 0.05f), 0.11f, Body, 0.6f);
            });
        }

        if (sirohi && !kid) // zwei Glöckchen an der Kehle
            FigureBuilder.Both(s => b.Box(Joint.Neck, new(s * 0.024f, 0.628f, -0.385f), new(0.018f, 0.062f, 0.018f), (p, n) => Coat.Pelt(coat, p, n, -Vector3.UnitY, 0.8f), 0.05f, 0, s * 0.12f));

        // Schwanz: kurz und aufgestellt, unten hell
        Vector3 Tail(Vector3 p, Vector3 n) => Coat.Pelt(n.Z > 0.3f || angora || valais ? pale : Coat.Mix(coat, dark, 0.75f), p, n, Vector3.UnitY, 0.8f);
        if (heavy)
        {
            // bei den Schweren hängt der kurze Schwanz und verschwindet fast im Fell
            Bar(Joint.Tail, new(0, 0.575f, 0.3f + end), new(0, 0.52f, 0.362f + end), 0.07f, 0.022f, 0.022f, Tail);
            Bar(Joint.TailTip, new(0, 0.533f, 0.353f + end), new(0, 0.47f, 0.37f + end), 0.056f, 0.018f, 0.018f, Tail);
        }
        else
        {
            Bar(Joint.Tail, new(0, 0.565f, 0.3f + end), new(0, 0.648f, 0.362f + end), 0.062f, 0.018f, 0.018f, Tail);
            Bar(Joint.TailTip, new(0, 0.632f, 0.353f + end), new(0, 0.705f, 0.378f + end), 0.048f, 0.014f, 0.014f, Tail);
        }

        if (variant == Livestock.Female)
        {
            // Euter mit zwei Zitzen zwischen den Hinterbeinen
            Vector3 Udder(Vector3 p, Vector3 n) => Coat.Grain(Coat.Mix(skin, pale, 0.25f), p, 0.08f);
            b.Box(Joint.Body, new(0, 0.322f, 0.155f), new(0.088f, 0.08f, 0.125f), Udder, 0.12f);
            FigureBuilder.Both(s => b.Box(Joint.Body, new(s * 0.025f, 0.272f, 0.14f), new(0.022f, 0.05f, 0.022f), Udder, -0.12f, 0, s * 0.1f));
        }

        // Beine: Schulter und Keule als Platten außen am Rumpf, darunter gerade Läufe; bei Ziege und Zicklein helle Strümpfe
        Vector3 Plate(Vector3 p, Vector3 n)
        {
            var c = Hide(p, n);
            return Coat.Pelt(MathF.Abs(n.X) < 0.5f ? c * 1.12f : c, p, n, new Vector3(0, -1, 0.4f), shaggy ? 1.2f : 0.9f);
        }
        Vector3 LegCoat(Vector3 p, Vector3 n)
        {
            float edge = p.Y + 0.035f * (Coat.Noise(p, 24) - 0.5f);
            var c = Coat.Mix(coat, dark, snow ? 0.12f : takin ? 0.3f : alpine ? 0.75f : buck ? 0.7f : 0.35f);
            if (muskox) return Coat.Pelt(Coat.Mix(dark, pale, Coat.Step(0.24f, 0.16f, edge) * 0.9f), p, n, -Vector3.UnitY, 1); // helle Socken unter dem Mantel
            if (takin) return Coat.Pelt(Coat.Mix(c, dark, Coat.Step(0.16f, 0.08f, edge)), p, n, -Vector3.UnitY, 0.9f);
            if (nubian)
            {
                // sandfarben, vorn herunter schwarz, um Knie und Fessel je ein weißes Band
                c = n.Z < -0.5f || p.Y < 0.2f ? Coat.Mix(coat, dark, kid ? 0.45f : 0.95f) : coat;
                if (MathF.Abs(edge - 0.215f) < 0.026f || MathF.Abs(edge - 0.075f) < 0.018f) c = pale;
                return Coat.Pelt(c, p, n, -Vector3.UnitY, 0.8f);
            }
            if (angora) return Coat.Pelt(Coat.Mix(coat, dark, 0.15f + 0.25f * Coat.Noise(p, 20, 2)), p, n, -Vector3.UnitY, 1);
            if (valais) return Coat.Pelt(p.Z < 0 ? Coat.Mix(coat, dark, 0.4f) : Coat.Mix(pale, pale * 0.84f, Coat.Noise(p, 14, 3)), p, n, -Vector3.UnitY, 1);
            if (sirohi) return Coat.Pelt(Coat.Mix(Coat.Mix(coat, dark, Coat.Step(0.5f, 0.65f, Coat.Noise(p, 12, 12)) * 0.7f), pale, Coat.Step(0.13f, 0.08f, edge) * 0.6f), p, n, -Vector3.UnitY, 0.8f);
            if (lop) return Coat.Pelt(Coat.Mix(coat, dark, Coat.Step(0.3f, 0.15f, edge) * 0.8f), p, n, -Vector3.UnitY, 0.6f);
            if (tur) return Coat.Pelt(Coat.Mix(n.Z < -0.5f ? dark : Coat.Mix(coat, dark, 0.5f), pale, n.X * p.X < 0 && p.Y > 0.3f ? 0.35f : n.Z > 0.5f && p.Y < 0.24f ? 0.55f : 0), p, n, -Vector3.UnitY, 0.8f);
            if (n.X * p.X < 0 && p.Y > 0.3f) c = Coat.Mix(c, pale, buck ? 0.2f : 0.35f); // Innenseite hell
            if (alpine || snow) return Coat.Pelt(c, p, n, -Vector3.UnitY, snow ? 1.2f : 0.8f);
            c = Coat.Mix(c, pale, Coat.Step(kid ? 0.29f : 0.25f, kid ? 0.2f : 0.16f, edge) * (buck ? n.Z < -0.5f ? 0.1f : 0.6f : n.Z < -0.5f && p.Y > 0.16f ? 0.35f : 0.9f));
            return Coat.Pelt(c, p, n, -Vector3.UnitY, 0.8f);
        }
        float leg = (kid ? 1.1f : buck ? 1.12f : 1) * (heavy ? kid ? 1.36f : 1.32f : 1), plate = (kid ? 0.82f : 1) * (heavy ? kid ? 1.3f : 1.14f : 1);
        FigureBuilder.Both(s =>
        {
            float z = front;
            Vector3 P(float x, float y, float at) => new(s * x, y, at + z);
            void Leg(Joint joint, Vector3 from, Vector3 to, float width, float ahead, float behind) => Bar(joint, from, to, width * leg, ahead * leg, behind * leg, LegCoat);
            float outside = calf ? 0.146f : kid ? 0.112f : 0.136f * w;
            var (up, low, foot) = (Of(s, Joint.FrontLeft), Of(s, Joint.FrontLeftLower), Of(s, Joint.FrontLeftFoot));
            // bei den Schweren enden Schulter und Keule unter der Rückenkante
            Bar(up, P(outside, heavy ? 0.562f : kid ? 0.588f : 0.592f, -0.145f), P(outside - 0.006f, 0.388f, -0.212f), 0.076f * plate, 0.06f * plate, 0.076f * plate, Plate); // Schulter
            Leg(up, P(0.092f, 0.455f, -0.204f), P(0.08f, 0.214f, -0.204f), 0.076f, 0.042f, 0.043f);
            Leg(low, P(0.079f, 0.252f, -0.203f), P(0.078f, 0.056f, -0.195f), 0.056f, 0.028f, 0.028f);
            Leg(foot, P(0.078f, 0.084f, -0.19f), P(0.078f, 0.026f, -0.212f), 0.063f, 0.027f, 0.027f);
            CaprineHoof(b, foot, s * 0.078f * g, (-0.217f + z) * g, 0.77f * leg * g, 0.04f * g);

            z = rear;
            outside = calf ? 0.147f : kid ? 0.113f : 0.13f * w;
            (up, low, foot) = (Of(s, Joint.BackLeft), Of(s, Joint.BackLeftLower), Of(s, Joint.BackLeftFoot));
            Bar(up, P(outside, heavy ? 0.556f : 0.584f, 0.262f), P(outside - 0.007f, 0.372f, 0.208f), 0.08f * plate, 0.094f * plate, 0.082f * plate, Plate); // Keule
            Leg(up, P(0.092f, 0.45f, 0.218f), P(0.081f, 0.225f, 0.302f), 0.078f, 0.05f, 0.045f);
            Leg(low, P(0.08f, 0.268f, 0.303f), P(0.0795f, 0.056f, 0.268f), 0.058f, 0.029f, 0.029f);
            Leg(foot, P(0.0795f, 0.084f, 0.275f), P(0.0795f, 0.026f, 0.251f), 0.065f, 0.027f, 0.027f);
            CaprineHoof(b, foot, s * 0.0795f * g, (0.246f + z) * g, 0.77f * leg * g, 0.04f * g);
            if (!(snow || angora || valais) || kid) return;
            // Hosen: lange Haare rings um die Oberschenkel
            foreach (var (joint, at) in new[] { (Of(s, Joint.FrontLeft), -0.204f), (Of(s, Joint.BackLeft), 0.232f) })
                b.Fringe(joint, new(s * 0.138f, 0.362f, at - 0.045f), new(s * 0.138f, 0.362f, at + 0.055f), new(0, -1, 0), 0.13f, LegCoat, 0.9f);
        });

        return b.Build(new Gait(GaitKind.Walker)
        {
            LegLength = 0.5f * g, Stride = 0.7f * g, Graze = kid ? (-1.7f, 0.85f) : (-1.7f, 0.8f), RunNeck = -0.35f, TailSwing = kid ? 0.5f : 0.35f, TailRun = 0.15f, Flex = kid ? 0.13f : 0.1f, Strike = StrikeKind.Rear,
        }, Livestock.Scale(variant) * (float)Breeds.Of(EntityKind.Goat, breed)!.Size);
    }
}
