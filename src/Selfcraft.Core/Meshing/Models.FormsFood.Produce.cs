using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Körper der Nahrung, Teil 2: Früchte, Gemüse, Wurzeln, Hülsenfrüchte, Nüsse und Körner (<c>Models.FormsFood.cs</c>).</summary>
public static partial class Models
{
    // ---------------- Beeren und Trauben ----------------

    /// <summary>Ein Würfel Beere um seine Mitte, um die Hochachse verdreht, damit der Haufen nicht wie ein Gitter wirkt.</summary>
    private static ModelBox FdBerry(float cx, float y, float cz, float s, float yaw, int part) =>
        FdR(cx - s / 2, y, cz - s / 2, cx + s / 2, y + s, cz + s / 2, part, 0, yaw, 0, cx, y + s / 2, cz);

    /// <summary>Ein Häufchen roter Beeren mit Stiel und Blatt: fünf unten, drei darüber, eine oben, verschieden groß und locker gelegt.</summary>
    private static List<ModelBox> FoodBerries()
    {
        var l = new List<ModelBox>();
        (float X, float Z, float S, float A)[] low = [(4.8f, 5.8f, 2.9f, 14), (7.9f, 4.9f, 2.6f, 38), (11.2f, 6.2f, 3.0f, 8), (6.2f, 8.9f, 2.7f, 30), (9.7f, 8.4f, 2.8f, 22), (12.4f, 9.8f, 2.2f, 44)];
        foreach (var (x, z, s, a) in low) l.Add(FdBerry(x, 0, z, s, a, FoodParts.Berry));
        (float X, float Z, float S, float A)[] mid = [(6.5f, 6.6f, 2.7f, 20), (9.8f, 6.3f, 2.5f, 34), (8.2f, 8.9f, 2.6f, 12)];
        foreach (var (x, z, s, a) in mid) l.Add(FdBerry(x, 2.4f, z, s, a, FoodParts.Berry));
        l.Add(FdBerry(8.1f, 4.7f, 7.4f, 2.6f, 28, FoodParts.Berry));
        l.Add(FdB(7.8f, 7.1f, 7.0f, 8.4f, 8.9f, 7.6f, FoodParts.LeafGreen)); // der Stiel
        l.Add(FdR(8.3f, 7.2f, 6.4f, 11.8f, 7.7f, 8.6f, FoodParts.LeafGreen, 0, 16, -12, 8.3f, 7.4f, 7.5f)); // ein Blatt
        return l;
    }

    /// <summary>Eine Traube: zehn Beeren in vier Lagen, nach unten spitz, oben am braunen Stiel mit einem Blatt.</summary>
    private static List<ModelBox> FoodGrapes()
    {
        const float s = 2.5f;
        var l = new List<ModelBox>();
        float y = 7.6f;
        (float X, float Z, float A)[] top = [(6.7f, 6.7f, 10), (9.3f, 6.7f, 30), (6.7f, 9.3f, 24), (9.3f, 9.3f, 6)];
        foreach (var (x, z, a) in top) l.Add(FdBerry(x, y, z, s, a, FoodParts.Grape));
        y -= 2.4f;
        (float X, float Z, float A)[] mid = [(8.0f, 6.4f, 18), (6.5f, 8.8f, 34), (9.5f, 8.8f, 12)];
        foreach (var (x, z, a) in mid) l.Add(FdBerry(x, y, z, s, a, FoodParts.Grape));
        y -= 2.4f;
        (float X, float Z, float A)[] low = [(7.2f, 7.4f, 26), (8.9f, 8.6f, 8)];
        foreach (var (x, z, a) in low) l.Add(FdBerry(x, y, z, s, a, FoodParts.Grape));
        l.Add(FdBerry(8.0f, y - 2.3f, 8.0f, s - 0.2f, 20, FoodParts.Grape));
        l.Add(FdB(7.5f, 10.1f, 7.5f, 8.5f, 11.5f, 8.5f, FoodParts.StemBrown)); // der Stiel, oben ein Knick
        l.Add(FdR(8.4f, 11.1f, 7.5f, 10.4f, 11.8f, 8.5f, FoodParts.StemBrown, 0, 0, 18, 8.4f, 11.3f, 8));
        l.Add(FdR(4.2f, 10.0f, 6.0f, 7.6f, 10.5f, 10.0f, FoodParts.LeafGreen, 0, -10, 24, 7.6f, 10.2f, 8)); // ein Weinblatt
        return l;
    }

    // ---------------- Wurzeln ----------------

    /// <summary>
    /// Möhre oder Pastinake: eine Rübe aus Stufen, die zur Spitze schmaler werden, oben ein Büschel Grün; das Ganze schräg gelegt, so sieht man sie von der Seite.
    /// Die Ringe der Kachel laufen quer zur Wurzel.
    /// </summary>
    private static List<ModelBox> FoodRoot(bool parsnip)
    {
        var l = new List<ModelBox>();
        (float Len, float Half)[] segs = parsnip ? [(2.0f, 0.4f), (3.0f, 0.9f), (3.2f, 1.4f), (2.0f, 1.8f)] : [(1.6f, 0.4f), (2.4f, 0.8f), (2.6f, 1.2f), (2.2f, 1.6f)];
        int part = parsnip ? FoodParts.Parsnip : FoodParts.Carrot;
        float y = 0;
        foreach (var (len, h) in segs)
        {
            l.Add(FdB(8 - h, y, 8 - h, 8 + h, y + len, 8 + h, part));
            y += len;
        }
        // das Grün: vier schmale Blätter, nach außen gefächert
        foreach (var (rx, rz) in new[] { (0f, -24f), (0f, 24f), (22f, 0f), (-22f, 4f) })
            l.Add(FdR(7.6f, y - 0.2f, 7.7f, 8.4f, y + 3.1f, 8.3f, FoodParts.LeafGreen, rx, 0, rz, 8, y - 0.2f, 8));
        FdTilt(l, 0, 54, 8, y, 8);
        return l;
    }

    // ---------------- Knollen und Köpfe ----------------

    /// <summary>Zwiebel: bauchig mit Rippen, oben der trockene Hals, unten ein paar Wurzelfäden.</summary>
    private static List<ModelBox> FoodOnion()
    {
        var l = new List<ModelBox>();
        FdStack(l, 8, 8, 0, FoodParts.Onion, -1, -1, (0.8f, 1.6f, 1.6f), (1.1f, 2.4f, 2.4f), (3.0f, 3.0f, 3.0f), (1.1f, 2.4f, 2.4f), (0.8f, 1.4f, 1.4f));
        l.Add(FdB(7.2f, 6.8f, 7.2f, 8.8f, 8.8f, 8.8f, FoodParts.OnionPaper));
        l.Add(FdR(7.4f, 8.8f, 7.4f, 8.6f, 9.8f, 8.6f, FoodParts.OnionPaper, 0, 0, 14, 8, 8.8f, 8));
        foreach (var (x, z) in new[] { (7.0f, 7.0f), (8.4f, 7.4f), (7.4f, 8.6f), (8.6f, 8.4f) })
            l.Add(FdB(x, -0.9f, z, x + 0.5f, 0, z + 0.5f, FoodParts.OnionPaper));
        return l;
    }

    /// <summary>Rübe: unten weiß mit dünner Wurzel, die Schultern violett, oben drei Blätter.</summary>
    private static List<ModelBox> FoodTurnip()
    {
        var l = new List<ModelBox>();
        l.Add(FdB(7.4f, 0, 7.4f, 8.6f, 2.2f, 8.6f, FoodParts.TurnipWhite));
        FdStack(l, 8, 8, 2.2f, FoodParts.TurnipWhite, -1, -1, (1.2f, 2.6f, 2.6f), (2.0f, 3.5f, 3.5f));
        FdStack(l, 8, 8, 5.4f, FoodParts.TurnipPurple, -1, -1, (1.6f, 3.6f, 3.6f), (1.0f, 2.7f, 2.7f));
        l.Add(FdB(7f, 8f, 7f, 9f, 8.7f, 9f, FoodParts.LeafGreen));
        foreach (var (rx, rz) in new[] { (0f, -24f), (0f, 26f), (26f, 0f) })
            l.Add(FdR(7f, 8.5f, 7.7f, 9f, 11.7f, 8.3f, FoodParts.LeafGreen, rx, 0, rz, 8, 8.5f, 8));
        return l;
    }

    /// <summary>Kohlkopf: runder Kopf aus Lagen, unten die großen äußeren Blätter, die sich ausbreiten, und ein heller Strunk.</summary>
    private static List<ModelBox> FoodCabbage()
    {
        var l = new List<ModelBox>();
        l.Add(FdB(7f, -0.5f, 7f, 9f, 0.1f, 9f, FoodParts.CabbageDark));
        FdStack(l, 8, 8, 0, FoodParts.Cabbage, -1, -1, (0.8f, 2.4f, 2.4f), (1.4f, 3.6f, 3.6f), (2.6f, 4.3f, 4.3f), (1.4f, 3.6f, 3.6f), (0.9f, 2.4f, 2.4f));
        // die äußeren Blätter: flach, ein Stück vom Kopf weg und nach oben gebogen
        l.Add(FdR(2.4f, 0.4f, 5.8f, 5.6f, 1f, 10.4f, FoodParts.CabbageDark, 0, 0, -20, 5.6f, 0.7f, 8));
        l.Add(FdR(10.4f, 0.4f, 5.8f, 13.6f, 1f, 10.4f, FoodParts.CabbageDark, 0, 0, 20, 10.4f, 0.7f, 8));
        l.Add(FdR(5.8f, 0.4f, 10.4f, 10.4f, 1f, 13.4f, FoodParts.CabbageDark, 20, 0, 0, 8, 0.7f, 10.4f));
        return l;
    }

    /// <summary>Fenchel: heller, geriefter Knollenkörper, drei Stängel mit Wedeln.</summary>
    private static List<ModelBox> FoodFennel()
    {
        var l = new List<ModelBox>();
        FdStack(l, 8, 8, 0, FoodParts.FennelBulb, -1, -1, (0.8f, 1.6f, 1.6f), (1.4f, 2.6f, 2.6f), (3.2f, 3.3f, 3.0f), (1.2f, 2.6f, 2.4f), (0.8f, 1.8f, 1.6f));
        foreach (var (rx, rz, f) in new[] { (0f, -17f, 0), (0f, 16f, 1), (16f, 0f, 2) })
        {
            float x = 8 + (f == 0 ? -0.6f : f == 1 ? 0.6f : 0);
            float z = 8 + (f == 2 ? 0.7f : 0);
            l.Add(FdR(x - 0.55f, 7.4f, z - 0.55f, x + 0.55f, 10.2f, z + 0.55f, FoodParts.FennelBulb, rx, 0, rz, x, 7.4f, z));
            // der Wedel obenauf
            l.Add(FdR(x - 1.2f, 10.0f, z - 0.3f, x + 1.2f, 11.6f, z + 0.3f, FoodParts.LeafGreen, rx, 0, rz, x, 7.4f, z));
        }
        return l;
    }

    /// <summary>Süßholz: drei dunkle Wurzelstücke, kreuz und quer, mit hellen Schnittenden.</summary>
    private static List<ModelBox> FoodLicorice()
    {
        var l = new List<ModelBox>();
        foreach (var (z, rz) in new[] { (5.6f, -32f), (7.4f, 8f), (9.2f, 40f) })
            l.Add(FdR(2.5f, 8 - 0.8f, z - 0.8f, 13.5f, 8 + 0.8f, z + 0.8f, FoodParts.Licorice, 0, 0, rz, 8, 8, z, end: FoodParts.LicoriceCut));
        // ein kurzer, dünner Seitentrieb
        l.Add(FdR(4.4f, 8.6f, 10.4f, 8.8f, 9.4f, 11.2f, FoodParts.Licorice, 0, 0, 24, 6.6f, 9, 10.8f, end: FoodParts.LicoriceCut));
        return l;
    }

    // ---------------- Hülsenfrüchte und Nüsse ----------------

    /// <summary>Sojabohnen: ein Häufchen blassgelber Bohnen und eine grüne, behaarte Hülse daneben.</summary>
    private static List<ModelBox> FoodSoybeans()
    {
        var l = new List<ModelBox>();
        (float X, float Z, float A)[] low = [(4.6f, 4.8f, 8), (7.0f, 4.4f, 30), (9.4f, 5.0f, 16), (11.4f, 6.6f, 40), (5.4f, 7.2f, 24), (8.0f, 7.0f, 4), (10.2f, 8.4f, 34), (6.6f, 9.6f, 12), (8.8f, 10.2f, 28)];
        foreach (var (x, z, a) in low)
            l.Add(FdR(x - 1.1f, 0, z - 0.85f, x + 1.1f, 1.7f, z + 0.85f, FoodParts.Bean, 0, a, 0, x, 0.85f, z));
        (float X, float Z, float A)[] up = [(6.2f, 5.8f, 20), (9.0f, 6.2f, 36), (7.8f, 8.4f, 10)];
        foreach (var (x, z, a) in up)
            l.Add(FdR(x - 1.1f, 1.6f, z - 0.85f, x + 1.1f, 3.3f, z + 0.85f, FoodParts.Bean, 0, a, 0, x, 2.45f, z));
        // die Hülse mit drei Beulen
        l.Add(FdR(2.6f, 0, 11.2f, 10.6f, 1.5f, 12.8f, FoodParts.PodGreen, 0, -8, 0, 6.6f, 0.7f, 12));
        foreach (float x in new[] { 3.9f, 6.2f, 8.5f })
            l.Add(FdR(x - 0.9f, 1.5f, 11.4f, x + 0.9f, 2.3f, 12.6f, FoodParts.PodGreen, 0, -8, 0, 6.6f, 0.7f, 12));
        return l;
    }

    /// <summary>
    /// Erdnüsse: drei Schoten locker übereinander in verschiedenen Winkeln. Jede Schote hat zwei Wülste mit schmaler Taille und abgestuften Enden (dick, schmal, dick);
    /// die dritte ist aufgebrochen: eine offene Schale, darin zwei rotbraune Kerne.
    /// </summary>
    private static List<ModelBox> FoodPeanuts()
    {
        var l = new List<ModelBox>();
        // Teile der Schote entlang ihrer Achse: (von, bis, halbe Dicke); der Quader steht auf y0 und ist um (cx, cz) um die Hochachse gedreht
        (float A, float B, float H)[] pod = [(-4.3f, -3.3f, 0.85f), (-3.3f, -0.8f, 1.5f), (-0.8f, 0.8f, 0.9f), (0.8f, 3.3f, 1.45f), (3.3f, 4.3f, 0.8f)];
        void Closed(float cx, float cz, float y0, float angle)
        {
            foreach (var (a, b, h) in pod)
                l.Add(FdR(cx + a, y0 + (1.5f - h), cz - h, cx + b, y0 + (1.5f - h) + 2 * h, cz + h, FoodParts.PeanutShell, 0, angle, 0, cx, 0, cz));
        }
        Closed(6.9f, 4.6f, 0, 8);
        Closed(8.0f, 8.0f, 2.2f, 63);
        // die aufgebrochene: Boden, zwei Wände in drei Stücken (an der Taille niedriger), zwei Stirnkappen, innen zwei Kerne
        const float cx = 8.6f, cz = 12.0f, a = -10;
        ModelBox Part(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int top = -1) => FdR(cx + x0, y0, cz + z0, cx + x1, y1, cz + z1, tile, 0, a, 0, cx, 0, cz, top: top);
        l.Add(Part(-3.8f, 0, -1.7f, 3.8f, 0.7f, 1.7f, FoodParts.PeanutShell, FoodParts.PeanutInner));
        foreach (float s in new[] { -1f, 1f })
        {
            float z0 = s < 0 ? -1.7f : 1.1f, z1 = z0 + 0.6f;
            l.Add(Part(-3.8f, 0.7f, z0, -0.9f, 1.8f, z1, FoodParts.PeanutShell));
            l.Add(Part(-0.9f, 0.7f, z0, 0.9f, 1.1f, z1, FoodParts.PeanutShell));
            l.Add(Part(0.9f, 0.7f, z0, 3.8f, 1.8f, z1, FoodParts.PeanutShell));
        }
        l.Add(Part(-4.4f, 0.2f, -1.1f, -3.8f, 1.5f, 1.1f, FoodParts.PeanutShell));
        l.Add(Part(3.8f, 0.2f, -1.1f, 4.4f, 1.5f, 1.1f, FoodParts.PeanutShell));
        foreach (float x in new[] { -1.9f, 1.9f })
        {
            l.Add(Part(x - 1.5f, 0.7f, -1.0f, x + 1.5f, 2.1f, 1.0f, FoodParts.PeanutKernel));
            l.Add(Part(x - 1.1f, 2.1f, -0.7f, x + 1.1f, 2.7f, 0.7f, FoodParts.PeanutKernel));
        }
        return l;
    }

    // ---------------- Maniok ----------------

    /// <summary>Maniokwurzel: eine dicke, leicht gebogene Knolle aus vier Stücken, an den Enden hell geschnitten; roh braun, eingeweicht grau und aufgeweicht, geschält weiß und schlanker.</summary>
    private static List<ModelBox> FoodCassava(int part, float slim)
    {
        var l = new List<ModelBox>();
        (float X0, float X1, float H, float Dy)[] segs = [(2.0f, 4.6f, 0.8f, -0.3f), (4.6f, 8.0f, 1.4f, -0.1f), (8.0f, 11.4f, 1.7f, 0f), (11.4f, 13.6f, 1.0f, 0.4f)];
        for (int i = 0; i < segs.Length; i++)
        {
            var (x0, x1, h, dy) = segs[i];
            h *= slim;
            bool end = i is 0 or 3;
            l.Add(FdB(x0, 8 - h + dy, 8 - h, x1, 8 + h + dy, 8 + h, part, end: end ? FoodParts.CassavaWhite : -1));
        }
        FdTilt(l, 0, 12, 8, 8, 8);
        return l;
    }

    // ---------------- Ananas ----------------

    /// <summary>Eine ganze Ananas: goldener Körper mit rautigem Muster, oben die Krone aus einem Mittelblatt und vier Seitenblättern.</summary>
    private static List<ModelBox> FoodPineapple()
    {
        var l = new List<ModelBox>();
        FdStack(l, 8, 8, 0, FoodParts.PineappleSkin, -1, -1, (0.8f, 2.0f, 2.0f), (1.4f, 2.9f, 2.9f), (4.0f, 3.5f, 3.5f), (1.0f, 3.0f, 3.0f));
        l.Add(FdB(7.1f, 7.1f, 7.1f, 8.9f, 10.6f, 8.9f, FoodParts.PineappleLeaf));
        l.Add(FdR(5.7f, 7.0f, 7.65f, 7.3f, 10.0f, 8.35f, FoodParts.PineappleLeaf, 0, 0, 24, 6.5f, 7.0f, 8));
        l.Add(FdR(8.7f, 7.0f, 7.65f, 10.3f, 10.0f, 8.35f, FoodParts.PineappleLeaf, 0, 0, -24, 9.5f, 7.0f, 8));
        l.Add(FdR(7.3f, 7.0f, 8.9f, 8.7f, 10.0f, 9.6f, FoodParts.PineappleLeaf, 24, 0, 0, 8, 7.0f, 9.25f));
        l.Add(FdR(7.3f, 7.0f, 6.4f, 8.7f, 10.0f, 7.1f, FoodParts.PineappleLeaf, -24, 0, 0, 8, 7.0f, 6.75f));
        return l;
    }

    /// <summary>Eine Ananasscheibe: ein liegender Ring mit gelbem Fruchtfleisch, goldener Schale und rundem Loch in der Mitte (vier Stege und vier schräge Eckstücke).</summary>
    private static List<ModelBox> FoodPineappleRing()
    {
        const int skin = FoodParts.PineappleSkin, flesh = FoodParts.PineappleFlesh;
        var l = new List<ModelBox>
        {
            FdB(5.4f, 6.9f, 3.8f, 10.6f, 9.1f, 5.8f, skin, top: flesh),
            FdB(5.4f, 6.9f, 10.2f, 10.6f, 9.1f, 12.2f, skin, top: flesh),
            FdB(3.8f, 6.9f, 5.4f, 5.8f, 9.1f, 10.6f, skin, top: flesh),
            FdB(10.2f, 6.9f, 5.4f, 12.2f, 9.1f, 10.6f, skin, top: flesh),
        };
        // die Ecken: um 45 Grad gedrehte Quader füllen sie rund aus
        foreach (var (cx, cz) in new[] { (5.5f, 5.5f), (10.5f, 5.5f), (5.5f, 10.5f), (10.5f, 10.5f) })
            l.Add(FdR(cx - 1.25f, 6.95f, cz - 1.25f, cx + 1.25f, 9.05f, cz + 1.25f, skin, 0, 45, 0, cx, 8, cz, top: flesh));
        return l;
    }

    /// <summary>Die Krone einer Ananas: ein Stumpf mit einem Fächer spitzer Blätter, bereit zum Einpflanzen.</summary>
    private static List<ModelBox> FoodPineappleCrown()
    {
        var l = new List<ModelBox>
        {
            FdB(6.2f, 0, 6.2f, 9.8f, 2.4f, 9.8f, FoodParts.PineappleFlesh),
            FdB(6.2f, 0, 6.2f, 9.8f, 0.8f, 9.8f, FoodParts.PineappleSkin),
            FdB(7.1f, 2.4f, 7.1f, 8.9f, 8.8f, 8.9f, FoodParts.PineappleLeaf),
        };
        foreach (var (rx, rz) in new[] { (0f, 22f), (0f, -22f), (22f, 0f), (-22f, 0f), (16f, 16f), (-16f, -16f), (16f, -16f), (-16f, 16f) })
            l.Add(FdR(7.2f, 2.2f, 7.65f, 8.8f, 7.4f, 8.35f, FoodParts.PineappleLeaf, rx, 0, rz, 8, 2.2f, 8));
        return l;
    }

    // ---------------- Kürbis ----------------

    /// <summary>Kürbis: gerippter, breiter Körper aus Lagen mit sich kreuzenden Quadern (sie bilden die Rippen), oben ein knorriger Stiel.</summary>
    private static List<ModelBox> FoodPumpkin()
    {
        var l = new List<ModelBox>();
        (float Y0, float Y1, float R)[] layers = [(0, 1.2f, 3.4f), (1.2f, 3.0f, 4.7f), (3.0f, 6.6f, 5.4f), (6.6f, 8.4f, 4.7f), (8.4f, 9.4f, 3.2f)];
        foreach (var (y0, y1, r) in layers)
        {
            l.Add(FdB(8 - r, y0, 8 - r * 0.56f, 8 + r, y1, 8 + r * 0.56f, FoodParts.PumpkinSkin));
            l.Add(FdB(8 - r * 0.82f, y0, 8 - r * 0.82f, 8 + r * 0.82f, y1, 8 + r * 0.82f, FoodParts.PumpkinSkin));
            l.Add(FdB(8 - r * 0.56f, y0, 8 - r, 8 + r * 0.56f, y1, 8 + r, FoodParts.PumpkinSkin));
        }
        l.Add(FdB(7.2f, 9.4f, 7.2f, 8.8f, 11.2f, 8.8f, FoodParts.StemBrown));
        l.Add(FdR(7.6f, 11.0f, 7.2f, 10f, 12.2f, 8.8f, FoodParts.StemBrown, 0, 0, -26, 7.6f, 11.0f, 8));
        return l;
    }

    /// <summary>Ein Kürbisstück: ein dicker Schnitz mit Schale außen, innen orange Fruchtfleisch und ein paar Kernen, aufrecht stehend.</summary>
    private static List<ModelBox> FoodPumpkinPiece()
    {
        var l = new List<ModelBox>();
        // ein Bogen aus fünf Stücken um den Mittelpunkt (8 | 3): außen Schale (oben/unten der gedrehten Stücke), die Schnittflächen vorn und hinten sind Fruchtfleisch
        foreach (float a in new[] { -56f, -28f, 0f, 28f, 56f })
            l.Add(FdR(8 - 1.4f, 3 + 4.2f, 6.2f, 8 + 1.4f, 3 + 6.0f, 9.8f, FoodParts.PumpkinFlesh, 0, 0, a, 8, 3, 8, top: FoodParts.PumpkinSkin));
        return l;
    }

    // ---------------- Körner ----------------

    /// <summary>
    /// Ein Häufchen Körner aus der Kachel <paramref name="part"/>: eine Stufenpyramide, davor ein paar lose Körner. <paramref name="extra"/> 1: Keimlinge ragen heraus.
    /// </summary>
    private static List<ModelBox> FoodHeap(int part, int extra)
    {
        var l = new List<ModelBox>
        {
            FdB(3.0f, 0, 4.2f, 13.0f, 2.0f, 11.8f, part),
            FdB(4.0f, 2.0f, 5.0f, 12.0f, 3.8f, 11.0f, part),
            FdB(5.2f, 3.8f, 5.8f, 10.8f, 5.4f, 10.2f, part),
            FdB(6.4f, 5.4f, 6.8f, 9.6f, 6.6f, 9.2f, part),
            FdB(7.4f, 6.6f, 7.6f, 8.6f, 7.2f, 8.4f, part),
        };
        // lose Körner vorn und seitlich
        foreach (var (x, z, a) in new[] { (4.4f, 12.4f, 20f), (8.6f, 12.9f, -30f), (11.8f, 12.2f, 50f), (2.2f, 9.0f, 80f) })
            l.Add(FdR(x - 0.9f, 0, z - 0.5f, x + 0.9f, 1.0f, z + 0.5f, part, 0, a, 0, x, 0.5f, z));
        if (extra == 1) // Keimkorn: weiße Keimlinge
            foreach (var (x, z, a) in new[] { (5.4f, 6.4f, 25f), (9.8f, 7.4f, -20f), (7.2f, 9.6f, 12f), (11f, 9.8f, 30f), (5f, 9.4f, -8f) })
                l.Add(FdR(x - 0.35f, 2.8f, z - 0.35f, x + 0.35f, 5.0f, z + 0.35f, FoodParts.Sprout, 0, 0, a, x, 2.8f, z));
        return l;
    }
}
