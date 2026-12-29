using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Die Blätter der großen Holztore (<see cref="BigGates"/>). Jedes wird in einer Grundlage gebaut: zu, nach Norden, die Angel links bei x = 0, die
/// Vorderseite (zum Setzenden) bei z = 16. Daraus wird gedreht (offen), gespiegelt (Angel rechts) und in die Richtung gelegt; die Kacheln kommen
/// danach (<see cref="Finish"/>), damit die Maserung längs läuft. Gezeichnet wird das ganze Blatt vom Angelblock aus.
///
/// <para>Die vier sehen verschieden aus: die hohe Tür mit drei Riegeln und Streben, das 2×2-Tor als gerahmtes Feld mit einer Strebe, das 2×3-Tor
/// wie ein Scheunentor mit Kreuzstreben und Schubriegel, das 2×4-Tor wie ein Burgtor mit Eisenbändern, Nagelköpfen und Sperrbalken.</para>
/// </summary>
public static partial class Models
{
    /// <summary>Ein Teil des Blatts samt der Stelle der Kachel, damit nicht jedes Brett dieselbe Maserung zeigt.</summary>
    private readonly record struct LeafPart(GatePart Part, float Du = 0, float Dv = 0);

    /// <summary>Tiefen im Blatt: Riegel vorn und hinten auf den Brettern, darauf die Beschläge bis zur Grenze des Blatts (14 bis 16).</summary>
    private const float FrontWood = 15.5f, FrontIron = 15.85f, BackWood = 14.15f, BackIron = 14f;

    private static IReadOnlyList<ModelBox> BigGateModel(ushort id)
    {
        var cell = BigGates.Decode(id);
        return WoodVariants.Retile([.. BigGateLeaf(BigGates.SizeOf(id)).Select(p =>
        {
            var q = p.Part;
            if (cell.Open) // um die Angelkante nach vorn: das Blatt steht längs an der linken Seite
            {
                q = Turn(3, q);
                q = q with { X0 = q.X0 - 14, X1 = q.X1 - 14, Ox = q.Ox - 14 };
            }
            if (cell.Mirrored) q = q with { X0 = 16 - q.X1, X1 = 16 - q.X0, RotZ = -q.RotZ, RotY = -q.RotY, Ox = 16 - q.Ox };
            return Finish(Turn(cell.Facing, q)) with { Du = p.Du, Dv = p.Dv };
        })], cell.Wood);
    }

    /// <summary>Das Tor als Gegenstand in der Hand, am Boden und im Symbol: geschlossen, um die Mitte des Felds gerückt (das Spiel verkleinert es).</summary>
    internal static IReadOnlyList<ModelBox> BigGateItem(ushort id)
    {
        float dx = -(BigGates.Width(BigGates.SizeOf(id)) - 1) * 8f;
        return [.. Block(BigGates.Item(BigGates.WoodOf(id), BigGates.SizeOf(id)))!.Select(b => b with { X0 = b.X0 + dx, X1 = b.X1 + dx, Ox = b.Ox + dx, Z0 = b.Z0 - 7, Z1 = b.Z1 - 7, Oz = b.Oz - 7 })];
    }

    private static List<LeafPart> BigGateLeaf(GateSize size)
    {
        var parts = new List<LeafPart>();
        float w = BigGates.Width(size) * 16, h = BigGates.Height(size) * 16;

        void Box(GateStuff stuff, float x0, float y0, float z0, float x1, float y1, float z1) => parts.Add(new(new(stuff, x0, y0, z0, x1, y1, z1)));
        // Riegel, Rahmenholz: auf der Vorder- oder Rückseite der Bretter
        void Wood(float x0, float y0, float x1, float y1, bool front) =>
            Box(GateStuff.Beam, x0, y0, front ? FrontWood : BackWood, x1, y1, front ? FrontIron : 14.5f);
        void Iron(float x0, float y0, float x1, float y1, bool front) =>
            Box(GateStuff.Iron, x0, y0, front ? FrontIron : BackIron, x1, y1, front ? 16 : BackWood);
        void Nail(float x, float y, bool front) => Iron(x - 0.45f, y - 0.45f, x + 0.45f, y + 0.45f, front);
        // Strebe von (ax, ay) nach (bx, by): ein schräges Holz, etwas flacher als die Riegel; <paramref name="lift"/> trennt zwei, die sich kreuzen
        void Brace(float ax, float ay, float bx, float by, float thick, bool front, float lift = 0)
        {
            float cx = (ax + bx) / 2, cy = (ay + by) / 2, dx = bx - ax, dy = by - ay;
            float half = (System.MathF.Sqrt(dx * dx + dy * dy) - thick * 0.7f) / 2;
            float z0 = front ? FrontWood - lift : 14.25f + lift, z1 = front ? 15.75f - lift : 14.5f;
            parts.Add(new(new(GateStuff.Beam, cx - half, cy - thick / 2, z0, cx + half, cy + thick / 2, z1,
                RotZ: System.MathF.Atan2(dy, dx) * 180 / System.MathF.PI, Ox: cx, Oy: cy, Oz: (z0 + z1) / 2)));
        }
        // Langband: Angelrolle an der Kante, darauf ein Band mit Spitze und Nägeln
        void Strap(float y, float length, bool front)
        {
            Box(GateStuff.Iron, 0, y - 1.8f, front ? 15.55f : BackIron, 1.4f, y + 1.8f, front ? 16 : 14.45f);
            Iron(1.4f, y - 0.75f, length, y + 0.75f, front);
            Iron(length, y - 0.4f, length + 1.5f, y + 0.4f, front);
            Iron(length + 1.5f, y - 0.18f, length + 2.5f, y + 0.18f, front);
            foreach (float x in new[] { 3.2f, length - 1.4f })
                Box(GateStuff.Iron, x - 0.35f, y - 0.35f, front ? 15.9f : 13.9f, x + 0.35f, y + 0.35f, front ? 16.1f : 14.1f);
        }
        // Zugring an seiner Platte
        void Ring(float x, float y, bool front, float big = 1)
        {
            Iron(x - 1.1f * big, y + 1.3f * big, x + 1.1f * big, y + 2.5f * big, front);
            float z0 = front ? 15.9f : 13.75f, z1 = front ? 16.25f : 14.1f;
            Box(GateStuff.Iron, x - 1.5f * big, y - 1.7f * big, z0, x - 0.9f * big, y + 1.6f * big, z1);
            Box(GateStuff.Iron, x + 0.9f * big, y - 1.7f * big, z0, x + 1.5f * big, y + 1.6f * big, z1);
            Box(GateStuff.Iron, x - 0.9f * big, y - 2.3f * big, z0, x + 0.9f * big, y - 1.7f * big, z1);
        }

        // Stehende Bretter, vier Pixel breit, abwechselnd einen Hauch tiefer
        float thickness = size == GateSize.Great ? 0.65f : 0.5f;
        for (int k = 0; k * 4 < w; k++)
        {
            float t = thickness - (k % 2 == 0 ? 0 : 0.1f);
            parts.Add(new(new(GateStuff.Board, k * 4, 0.2f, 15 - t, k * 4 + 4, h - 0.2f, 15 + t), Du: k * 7 % 5 * 0.21f, Dv: k * 0.37f));
        }

        switch (size)
        {
            case GateSize.Tall:
                foreach (float y in new[] { 3f, 22.2f, 41.4f })
                {
                    Wood(0.2f, y, 15.8f, y + 3.6f, front: true);
                    Wood(0.2f, y, 15.8f, y + 3.6f, front: false);
                    foreach (float x in new[] { 2f, 6, 10, 14 }) Nail(x, y + 1.8f, front: false);
                }
                Brace(0.4f, 6.6f, 15.6f, 22.2f, 2.4f, front: true);
                Brace(0.4f, 25.8f, 15.6f, 41.4f, 2.4f, front: true);
                Strap(4.8f, 9.5f, front: true);
                Strap(43.2f, 9.5f, front: true);
                Nail(13.6f, 4.8f, front: true);
                Nail(13.6f, 43.2f, front: true);
                foreach (float x in new[] { 2f, 6, 10, 14 }) Nail(x, 24, front: true);
                Ring(12.8f, 29, front: true);
                Ring(12.8f, 29, front: false);
                break;

            case GateSize.Square:
                foreach (bool front in new[] { true, false })
                {
                    Wood(0.2f, 0.2f, 3.4f, 31.8f, front); // Rahmen
                    Wood(28.6f, 0.2f, 31.8f, 31.8f, front);
                    Wood(3.4f, 0.2f, 28.6f, 3.4f, front);
                    Wood(3.4f, 28.6f, 28.6f, 31.8f, front);
                    Strap(1.8f, front ? 19 : 13, front);
                    Strap(30.2f, front ? 19 : 13, front);
                    foreach (float y in new[] { 7f, 16, 25 }) Nail(30.2f, y, front);
                    // Eckbeschläge an der Schließseite
                    Iron(26, 1, 31.4f, 2.6f, front);
                    Iron(29.8f, 2.6f, 31.4f, 6.4f, front);
                    Iron(26, 29.4f, 31.4f, 31, front);
                    Iron(29.8f, 25.6f, 31.4f, 29.4f, front);
                }
                Brace(3.4f, 3.4f, 28.6f, 28.6f, 3.2f, front: true);
                Wood(3.4f, 14.4f, 28.6f, 17.6f, front: false);
                foreach (float x in new[] { 6f, 10, 14, 18, 22, 26 }) Nail(x, 16, front: false);
                Ring(25, 13, front: true);
                Ring(25, 10.5f, front: false);
                break;

            case GateSize.Barn:
                foreach (float y in new[] { 3f, 22, 41 })
                    foreach (bool front in new[] { true, false })
                    {
                        Wood(0.2f, y, 31.8f, y + 4, front);
                        if (!front)
                            for (float x = 2; x < 32; x += 4) Nail(x, y + 2, front);
                        else
                            foreach (float x in new[] { 24f, 28 }) Nail(x, y + 2, front);
                    }
                foreach (float y in new[] { 7f, 26 })
                {
                    Brace(0.6f, y, 31.4f, y + 15, 2.6f, front: true);
                    Brace(0.6f, y + 15, 31.4f, y, 2.6f, front: true, lift: 0.08f);
                    Brace(0.6f, y, 31.4f, y + 15, 2.6f, front: false);
                    Box(GateStuff.Iron, 15.55f, y + 7.05f, 15.6f, 16.45f, y + 7.95f, FrontIron); // Nagel im Kreuz
                }
                foreach (float y in new[] { 5f, 24, 43 }) Strap(y, 18, front: true);
                // Schubriegel innen auf dem mittleren Riegel, in zwei Krampen
                Box(GateStuff.Iron, 19, 23.3f, 13.65f, 31.6f, 24.7f, 14.15f);
                Box(GateStuff.Iron, 25, 24.7f, 13.65f, 26.2f, 26.4f, 14.15f); // Griff
                foreach (float x in new[] { 21f, 29 }) Box(GateStuff.Iron, x - 0.6f, 22.6f, 13.45f, x + 0.6f, 25.4f, 14.15f);
                Ring(27, 33, front: true, big: 1.2f);
                break;

            default:
                foreach (float y in new[] { 6f, 22, 41, 57 })
                    foreach (bool front in new[] { true, false })
                    {
                        Box(GateStuff.Iron, 0, y - 1.5f, front ? 15.65f : 14.15f, 31.8f, y + 1.5f, front ? FrontIron : 14.35f);
                        for (float x = 4; x < 32; x += 4) Nail(x, y, front);
                        Box(GateStuff.Iron, 0, y - 2.3f, front ? 15.5f : BackIron, 1.8f, y + 2.3f, front ? 16 : 14.5f); // Angel
                    }
                // Nagelköpfe in versetzten Reihen zwischen den Bändern
                foreach (var (y, from) in new[] { (11.5f, 4f), (16.5f, 8f), (27.5f, 4f), (35.5f, 8f), (46.5f, 4f), (51.5f, 8f) })
                    for (float x = from; x <= 29; x += 8)
                    {
                        Box(GateStuff.Iron, x - 0.85f, y - 0.85f, 15.6f, x + 0.85f, y + 0.85f, FrontIron);
                        Nail(x, y, front: true);
                    }
                // Eisenschuh unten, Kappe oben
                foreach (bool front in new[] { true, false })
                {
                    Iron(0, 0.2f, 31.8f, 2.4f, front);
                    Iron(0, 61.6f, 31.8f, 63.8f, front);
                }
                Ring(24.5f, 30.5f, front: true, big: 1.6f);
                // innen der Sperrbalken in seinen Haken
                Box(GateStuff.Beam, 2, 30, 13.2f, 30, 33.4f, 14.15f);
                foreach (float x in new[] { 6f, 16, 26 })
                {
                    Box(GateStuff.Iron, x - 0.9f, 28.8f, 13, x + 0.9f, 30, 14.15f);
                    Box(GateStuff.Iron, x - 0.9f, 30, 13, x + 0.9f, 32.4f, 13.2f);
                }
                Ring(24.5f, 48.5f, front: false, big: 1.2f);
                break;
        }
        return parts;
    }
}
