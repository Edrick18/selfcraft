using Selfcraft.Core.Content.Animals;
using Selfcraft.Core.World;
using A = Selfcraft.Core.Content.Animals.PastureArt;
using Shape = Selfcraft.Core.Content.Animals.PastureShapes;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Modelle der Draht- und Weidezäune (<see cref="PastureIds"/>): Pfosten nur an jeder dritten Stelle, dazwischen hängt der Draht ein wenig durch; am Hang läuft er
/// schräg von Stufe zu Stufe. Gebaut wird wie bei den anderen Zäunen ein Feld nach +X und dann gedreht (<see cref="Toward"/>).
/// </summary>
public static partial class Models
{
    private static int PastureTile(int k) => A.First + k;

    // ---------------- Teile ----------------

    /// <summary>Kachel eines Teils aus <see cref="GateStuff.Art"/>: Seine Nummer in <see cref="A"/> steht in <see cref="GatePart.Wood"/>.</summary>
    private static ModelBox PastureBox(in GatePart p, ModelBox box)
    {
        float w = p.X1 - p.X0, h = p.Y1 - p.Y0, d = p.Z1 - p.Z0;
        box = box with { Tile = PastureTile(p.Wood), EndTile = p.Wood == A.Post ? PastureTile(A.PostEnd) : -1 };
        if (p.Wood == A.Mesh) return box with { Zoom = A.MeshZoom };
        return box with { Du = p.Seed * 0.21875f, Dv = p.Seed * 0.40625f, Grain = h >= w && h >= d ? -1 : w >= d ? ModelBox.TurnedX : 1 };
    }

    private static GatePart Art(int tile, float x0, float y0, float z0, float x1, float y1, float z1, int seed = 0) => new(GateStuff.Art, x0, y0, z0, x1, y1, z1, Wood: tile, Seed: seed);

    /// <summary>Ein Draht in der Ebene z = <paramref name="z"/> von einem Punkt zum anderen, halb so dick wie <paramref name="r"/> mal zwei.</summary>
    private static GatePart Strung(int tile, float x0, float y0, float x1, float y1, float r, float z = 8, int seed = 0)
    {
        float dx = x1 - x0, dy = y1 - y0, half = MathF.Sqrt(dx * dx + dy * dy) / 2, mx = (x0 + x1) / 2, my = (y0 + y1) / 2;
        return new(GateStuff.Art, mx - half, my - r, z - r, mx + half, my + r, z + r, RotZ: MathF.Atan2(dy, dx) * 180 / MathF.PI, Ox: mx, Oy: my, Oz: z, Wood: tile, Seed: seed);
    }

    /// <summary>Geflecht vom Pfosten (x = 8) bis zur Blockgrenze in eine der vier Seiten, oben und unten schräg geschnitten.</summary>
    private static ModelBox MeshPanel(int side, float low0, float low1, float high0, float high1) =>
        new(8, 7.95f, (low0 + low1) / 2, 16, 8.05f, (high0 + high1) / 2, PastureTile(A.Mesh), RotX: -90, RotY: side switch { 0 => 0, 1 => 180, 4 => -90, _ => 90 }, Ox: 8, Oy: 8, Oz: 8,
            Hide: 0b111100, Zoom: A.MeshZoom, Cut0: (low1 - low0) / 8, Cut1: (high1 - high0) / 8);

    // ---------------- Zaun ----------------

    private static readonly float[] WiresAt = [3.4f, 6.9f, 10.4f, 13.9f], StrandsAt = [4.6f, 8.8f, 13f], RimsAt = [1.4f, 8f, 14.6f];

    private static float[] HeightsOf(WireKind wire) => wire switch { WireKind.Mesh => RimsAt, WireKind.Strand => StrandsAt, _ => WiresAt };

    /// <summary>So weit (Pixel) hängt die Mitte zwischen zwei Pfosten durch.</summary>
    private static float SagOf(WireKind wire) => wire switch { WireKind.Mesh => 0, WireKind.Strand => 1.1f, WireKind.Barbed => 0.55f, _ => 0.75f };

    /// <summary>Durchhang an einer Stelle der Reihe, in Feldern ab dem Pfosten: 0 an ihm, 1 in der Mitte zum nächsten.</summary>
    private static float SagAt(float cells)
    {
        float t = cells / Shape.PostStep;
        t -= MathF.Floor(t);
        return 4 * t * (1 - t);
    }

    /// <summary>In dieser Höhe (ab dem Boden des unteren Felds) kreuzt ein Draht am Hang die Blockgrenze: Über der Kante der Stufe rücken alle zusammen.</summary>
    private static float AtStep(float y) => 17.2f + (y - 1.4f) * (6f / 13.2f);

    private static ModelBox[] PastureForm(ushort id, int mask)
    {
        var wire = PastureIds.WireOf(id);
        bool steel = PastureIds.IsSteel(id), post = Shape.HasPost(mask), above = (mask & 4) != 0, pulls = post && Shape.Pulls(mask);
        float[] at = HeightsOf(wire);
        float sag = SagOf(wire), r = steel ? 0.7f : 1.3f;
        var parts = new List<GatePart>();
        var boxes = new List<ModelBox>();
        int phaseX = mask >> Shape.PhaseX & 3, phaseZ = mask >> Shape.PhaseZ & 3;
        if (post) PasturePost(parts, 8, r, steel, above);

        for (int k = 0; k < Shape.Sides.Length; k++)
        {
            int side = Shape.Sides[k].Dir, phase = k < 2 ? phaseX : phaseZ;
            bool up = (mask >> Shape.Up + k & 1) != 0, down = !up && (mask >> Shape.Down + k & 1) != 0;
            float here = sag * SagAt(phase), edge = sag * SagAt(phase + ((k & 1) == 0 ? 0.5f : -0.5f));
            float Edge(float y) => up ? AtStep(y) : down ? AtStep(y) - 16 : y - edge;
            var arm = new List<GatePart>();
            if (up || down || (mask >> side & 1) != 0)
            {
                PastureArm(arm, wire, at, here, Edge, post ? r : 0, steel, pulls && !up && !down);
                if (wire == WireKind.Mesh) boxes.Add(MeshPanel(side, at[0], Edge(at[0]), at[^1], Edge(at[^1])));
            }
            if ((mask >> Shape.Lead + k & 1) != 0) // Zuleitung zum Weidezaungerät daneben
            {
                float y = at[1] - here;
                arm.Add(Strung(A.Lead, 8.2f, y - 0.5f, 16, LeadEdge, 0.24f));
                arm.Add(Art(A.Copper, 7.7f, y - 0.75f, 7.5f, 8.5f, y + 0.45f, 8.5f));
            }
            parts.AddRange(arm.Select(p => Toward(side, p)));
        }
        boxes.InsertRange(0, parts.Select(Finish));
        if (PastureIds.IsSigned(id)) boxes.AddRange(SignPlates(post ? (steel ? 1.1f : 1.95f) : 0.3f, Shape.Arms(mask) is var arms && (arms & 3) == 0 && arms != 0));
        return [.. boxes];
    }

    /// <summary>In dieser Höhe geht das Kabel vom Gerät über die Blockgrenze zur Litze.</summary>
    private const float LeadEdge = 7.6f;

    /// <summary>Runder Holzpfosten mit angeschrägtem Kopf oder Stahlrohr mit Kappe. Steht ein Zaun darauf, geht er durch.</summary>
    private static void PasturePost(List<GatePart> parts, float x, float r, bool steel, bool above)
    {
        int tile = steel ? A.Zinc : A.Post;
        float top = above ? 16 : steel ? 15.1f : 15.2f;
        void Pair(int t, float rad, float y0, float y1, int seed)
        {
            parts.Add(new(GateStuff.Art, x - rad, y0, 8 - rad, x + rad, y1, 8 + rad, Wood: t, Seed: seed));
            parts.Add(new(GateStuff.Art, x - rad, y0, 8 - rad, x + rad, y1 - 0.12f, 8 + rad, Ox: x, Oz: 8, RotY: 45, Wood: t, Seed: seed));
        }
        Pair(tile, r, 0, top, 0);
        if (above) return;
        if (steel) Pair(A.Barb, r + 0.14f, top, 15.6f, 1);
        else Pair(tile, r * 0.68f, top, 15.75f, 1);
    }

    /// <summary>Alles, was von der Mitte (x = 8) bis zur Blockgrenze gespannt ist.</summary>
    private static void PastureArm(List<GatePart> parts, WireKind wire, float[] at, float here, Func<float, float> edge, float post, bool steel, bool pulls)
    {
        int tile = wire switch { WireKind.Strand => A.Tape, WireKind.Barbed => A.Barb, _ => A.Wire };
        float thick = wire == WireKind.Strand ? 0.26f : wire == WireKind.Mesh ? 0.2f : 0.21f;
        for (int n = 0; n < at.Length; n++)
        {
            float y0 = at[n] - here, y1 = edge(at[n]), rise = (y1 - y0) / 8;
            float Y(float x) => y0 + (x - 8) * rise;
            float from = post == 0 ? 8 : wire == WireKind.Strand ? 8 + post + 0.9f : 8 + post * 0.7f; // beginnt im Pfosten
            float to = MathF.Abs(rise) < 0.5f ? 16 - thick * MathF.Abs(rise) : 16; // in der Ebene ragt auch keine Kante in den Nachbarn
            parts.Add(Strung(tile, from, Y(from), to, Y(to), thick, seed: n));
            if (wire == WireKind.Barbed)
                foreach (float x in new[] { 10f, 14f })
                {
                    float lean = (n + (x > 12 ? 1 : 0)) % 2 == 0 ? 28 : -28; // Stacheln: zwei gekreuzte Spitzen um den Draht
                    parts.Add(new(GateStuff.Art, x - 0.13f, Y(x) - 0.85f, 7.87f, x + 0.13f, Y(x) + 0.85f, 8.13f, RotZ: lean, Ox: x, Oy: Y(x), Oz: 8, Wood: A.Barb, Seed: 2));
                    parts.Add(new(GateStuff.Art, x + 0.17f, Y(x) - 0.13f, 7.2f, x + 0.43f, Y(x) + 0.13f, 8.8f, RotX: lean, Ox: x, Oy: Y(x), Oz: 8, Wood: A.Barb, Seed: 3));
                }
            if (post == 0) continue;
            if (wire == WireKind.Strand)
            {
                // Isolator: ein Dorn im Pfosten, darauf die Porzellanrolle mit zwei Rändern
                float a = 8 + post;
                parts.Add(Art(A.Barb, a - 0.3f, Y(a) - 0.18f, 7.82f, a + 0.5f, Y(a) + 0.18f, 8.18f));
                parts.Add(Art(A.Porcelain, a + 0.3f, Y(a) - 0.5f, 7.5f, a + 1.4f, Y(a) + 0.5f, 8.5f));
                parts.Add(Art(A.Porcelain, a + 0.45f, Y(a) - 0.75f, 7.25f, a + 0.7f, Y(a) + 0.75f, 8.75f, 1));
                parts.Add(Art(A.Porcelain, a + 1.05f, Y(a) - 0.75f, 7.25f, a + 1.3f, Y(a) + 0.75f, 8.75f, 2));
                if (!pulls) continue;
                parts.Add(Art(A.Coil, a + 1.7f, Y(a + 2.7f) - 0.42f, 7.58f, a + 3.7f, Y(a + 2.7f) + 0.42f, 8.42f)); // Zugfeder
                continue;
            }
            // Krampe oder Rohrschelle, mit der der Draht am Pfosten sitzt
            float held = post * 1.415f;
            parts.Add(Art(wire == WireKind.Barbed ? A.Barb : A.Wire, 8 + held - 0.25f, Y(8 + held) - 0.38f, 7.55f, 8 + held + 0.14f, Y(8 + held) + 0.38f, 8.45f, 4));
            if (!pulls || wire == WireKind.Mesh && n == 1) continue;
            float s = 8 + held + 0.9f; // Spanner: Bügel, Trommel und Vierkant für den Schlüssel
            parts.Add(Art(A.Zinc, s, Y(s) - 0.34f, 7.4f, s + 1.9f, Y(s) + 0.34f, 8.6f, 5));
            parts.Add(Art(A.Coil, s + 0.55f, Y(s) - 0.62f, 7.62f, s + 1.35f, Y(s) + 0.62f, 8.38f, 6));
            parts.Add(Art(A.Barb, s + 0.78f, Y(s) + 0.5f, 7.82f, s + 1.12f, Y(s) + 1.05f, 8.18f, 7));
        }
        if (!pulls) return;
        // Strebe gegen den Zug: neben dem Draht schräg vom Boden an den Pfosten
        float wide = steel ? 0.42f : 0.75f;
        parts.Add(Strung(steel ? A.Zinc : A.Post, 14.4f, steel ? 0.32f : 0.52f, 8.9f, 11.2f, wide, z: steel ? 6.7f : 6.3f, seed: 3));
        if (steel) parts.Add(Art(A.Zinc, 8.1f, 10.6f, 6.24f, 8 + post + 0.5f, 11.5f, 8 - post - 0.02f, 2));
    }

    /// <summary>Das Warnschild: auf beiden Seiten der Litze eine Tafel, an der obersten eingehängt.</summary>
    private static IEnumerable<ModelBox> SignPlates(float off, bool alongZ)
    {
        const float half = 16 / A.SignZoom / 2, low = 6.2f, high = low + 2 * half;
        float du = -(8 - half) / 16 * A.SignZoom, dv = -(1 - high / 16) * A.SignZoom;
        int sign = PastureTile(A.Sign), back = PastureTile(A.Zinc), hook = PastureTile(A.Wire);
        float z0 = 8 + off, z1 = z0 + 0.24f;
        foreach (float turn in alongZ ? new[] { 90f, 270 } : [0, 180])
        {
            // nur die Außenseite zeigt das Bild, die Kanten und die Rückseite sind Blech
            yield return new(8 - half, low, z0, 8 + half, high, z1, sign, RotY: turn, Ox: 8, Oz: 8, Zoom: A.SignZoom, Du: du, Dv: dv, Hide: 0b110111);
            yield return new(8 - half, low, z0, 8 + half, high, z1, back, RotY: turn, Ox: 8, Oz: 8, Hide: 0b001000);
            foreach (float x in new[] { 8 - half + 1.1f, 8 + half - 1.1f })
                yield return new(x - 0.15f, high - 0.1f, z0 + 0.02f, x + 0.15f, StrandsAt[^1] + 0.5f, z1 - 0.02f, hook, RotY: turn, Ox: 8, Oz: 8);
        }
    }

    // ---------------- Tor ----------------

    /// <summary>Pfosten und Flügel dieser Tore, gebaut nach Norden mit der Angel links. Der Torgriff ist keins, das schwingt: Offen hängt die Litze am Pfosten.</summary>
    private static (List<GatePart> Posts, List<GatePart> Leaf) PastureGate(ushort id, bool pair)
    {
        var wire = PastureIds.WireOf(id);
        bool steel = PastureIds.IsSteel(id);
        float r = steel ? 0.68f : 1.15f, end = pair ? 15.85f : 13.1f, left = 1.3f + r;
        List<GatePart> posts = [], leaf = [];
        PasturePost(posts, 1.3f, r, steel, above: false);
        if (!pair) PasturePost(posts, 14.7f, r, steel, above: false);
        if (wire == WireKind.Strand)
        {
            for (int n = 0; n < StrandsAt.Length; n++)
            {
                float y = StrandsAt[n];
                posts.Add(Art(A.Porcelain, left + 0.1f, y - 0.5f, 7.5f, left + 0.95f, y + 0.5f, 8.5f));
                posts.Add(Art(A.Porcelain, left + 0.35f, y - 0.75f, 7.25f, left + 0.65f, y + 0.75f, 8.75f, 1));
                if (!pair)
                {
                    posts.Add(Art(A.Porcelain, 14.7f - r - 0.6f, y - 0.5f, 7.5f, 14.7f - r - 0.05f, y + 0.5f, 8.5f));
                    posts.Add(Art(A.Wire, 14.7f - r - 0.85f, y - 0.55f, 7.85f, 14.7f - r - 0.5f, y + 0.55f, 8.15f)); // Öse
                }
                if (Gates.IsOpen(id)) HangingStrand(posts, left + 0.55f, y, n);
                else TautStrand(posts, left + 0.9f, pair ? 15.9f : 14.7f - r - 0.7f, y, n);
            }
            return (posts, leaf);
        }

        // Rahmen aus Rohr, darin die Bespannung
        const float hinge = 2.9f, low = 1.5f, high = 14.2f, tube = 0.42f;
        foreach (float x in new[] { hinge + tube, end - tube }) leaf.Add(Art(A.Zinc, x - tube, low, 8 - tube, x + tube, high, 8 + tube, (int)x));
        foreach (float y in new[] { low + tube, high - tube }) leaf.Add(Art(A.Zinc, hinge + 2 * tube, y - tube, 8 - tube + 0.05f, end - 2 * tube, y + tube, 8 + tube - 0.05f, (int)y));
        float a = hinge + 2 * tube, b = end - 2 * tube;
        switch (wire)
        {
            case WireKind.Mesh:
                leaf.Add(Art(A.Mesh, a, low + 2 * tube, 7.95f, b, high - 2 * tube, 8.05f));
                leaf.Add(Strung(A.Zinc, a, 7.8f, b, 7.8f, 0.24f, seed: 1));
                break;
            default:
            {
                bool barbed = wire == WireKind.Barbed;
                for (int n = 0; n < 4; n++)
                {
                    float y = 4 + n * 2.6f;
                    leaf.Add(Strung(barbed ? A.Barb : A.Wire, a, y, b, y, 0.21f, seed: n));
                    if (!barbed) continue;
                    for (float x = a + 1.2f + n % 2 * 1.3f; x < b - 0.7f; x += 2.6f)
                    {
                        leaf.Add(new(GateStuff.Art, x - 0.13f, y - 0.8f, 7.87f, x + 0.13f, y + 0.8f, 8.13f, RotZ: 28, Ox: x, Oy: y, Oz: 8, Wood: A.Barb, Seed: 2));
                        leaf.Add(new(GateStuff.Art, x + 0.17f, y - 0.13f, 7.25f, x + 0.43f, y + 0.13f, 8.75f, RotX: 28, Ox: x, Oy: y, Oz: 8, Wood: A.Barb, Seed: 3));
                    }
                }
                leaf.Add(Strung(A.Wire, a, low + 2 * tube, b, high - 2 * tube, 0.17f, z: 8.35f, seed: 5)); // schräger Zugdraht
                break;
            }
        }
        foreach (float y in new[] { 3.2f, 11.9f }) leaf.Add(Art(A.Barb, left - 0.1f, y, 7.5f, hinge + 0.1f, y + 0.9f, 8.5f, 1)); // Angeln
        leaf.Add(Art(A.Zinc, end - 1.5f, 8.3f, 8.45f, MathF.Min(16, end + 0.55f), 9, 8.85f, 2)); // Riegel
        leaf.Add(Art(A.Barb, end - 1.2f, 9, 8.5f, end - 0.8f, 10.1f, 8.8f, 3));
        return (posts, leaf);
    }

    /// <summary>Eingehängt: Litze, Zugfeder, der orange Griff mit Kragen und der Haken in der Öse.</summary>
    private static void TautStrand(List<GatePart> parts, float from, float to, float y, int seed)
    {
        parts.Add(Strung(A.Tape, from, y, to - 5.4f, y, 0.26f, seed: seed));
        parts.Add(Art(A.Coil, to - 5.5f, y - 0.4f, 7.6f, to - 3.6f, y + 0.4f, 8.4f));
        Grip(parts, to - 3.6f, to - 0.7f, y, 8);
        parts.Add(Art(A.Wire, to - 0.7f, y - 0.16f, 7.84f, to, y + 0.16f, 8.16f, 1));
    }

    private static void Grip(List<GatePart> parts, float x0, float x1, float y, float z)
    {
        parts.Add(Art(A.Handle, x0, y - 0.48f, z - 0.48f, x1, y + 0.48f, z + 0.48f));
        foreach (float x in new[] { x0 + 0.24f, x1 - 0.45f }) parts.Add(Art(A.Handle, x, y - 0.78f, z - 0.78f, x + 0.35f, y + 0.78f, z + 0.78f, 1));
    }

    /// <summary>Ausgehängt: Die Litze hängt vom Isolator, der Griff liegt vor dem Pfosten am Boden.</summary>
    private static void HangingStrand(List<GatePart> parts, float x, float y, int seed)
    {
        x += 0.56f * (seed - 1); // nebeneinander, nicht ineinander
        float z = 8 - 0.62f * (seed - 1), foot = 0.5f + 0.02f * seed;
        parts.Add(Art(A.Tape, x - 0.24f, foot + 0.3f, z - 0.24f, x + 0.24f, y - 0.5f, z + 0.24f, seed));
        float reach = 5.2f + seed * 1.15f, down = 6.4f - seed * 1.6f; // die drei Griffe liegen gefächert nebeneinander
        parts.Add(Art(A.Tape, x - 0.24f, foot - 0.24f, down, x + 0.24f, foot + 0.24f, z + 0.1f, seed));
        Grip(parts, x - 0.24f, x - 0.24f + 2.7f, 0.8f, down);
        parts.Add(Art(A.Wire, x + 2.46f, 0.64f, down - 0.16f, MathF.Min(reach + 3, x + 3.3f), 0.96f, down + 0.16f, 1));
    }

    // ---------------- Weidezaungerät ----------------

    /// <summary>Gerät am Pflock: Gehäuse mit Blitz und Leuchten, Erdstab, oben beim Solargerät die Zelle. <paramref name="mask"/>: zu diesen Seiten geht ein Kabel an die Litze.</summary>
    private static ModelBox[] EnergizerForm(ushort id, int mask)
    {
        bool solar = PastureIds.IsSolar(id), on = Modern.IsOn(id);
        var l = new List<ModelBox>();
        void Add(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int end = -1, int grain = -1) =>
            l.Add(new(x0, y0, z0, x1, y1, z1, PastureTile(tile), end < 0 ? -1 : PastureTile(end), Grain: grain));
        float low = solar ? 3.6f : 5.2f, high = low + 8.2f;
        const float left = 3.9f, right = 12.1f, back = 5.7f, face = 9.6f;
        Add(7, 0, 3.6f, 9, high + 1.2f, back - 0.1f, A.Post, A.PostEnd); // Pflock
        Add(left, low, back, right, high, face, A.Shell);
        Add(left + 0.5f, low - 0.5f, back + 0.5f, right - 0.5f, low, face - 0.5f, A.Barb); // Boden mit den Klemmen
        Add(left + 0.35f, high, back + 0.35f, right - 0.35f, high + 0.45f, face + 0.5f, A.Shell); // Regendach
        const float zoom = 16 / (right - left);
        Add(7.2f, high - 0.9f, face + 0.05f, 8.8f, high - 0.25f, face + 0.4f, on ? A.Glow : A.Barb); // Kontrollleuchte
        foreach (float x in new[] { left + 1.2f, right - 2.2f }) Add(x, high - 1.1f, back - 0.4f, x + 1, high - 0.3f, back, A.Zinc); // Halter am Pflock
        Add(left + 0.9f, low - 1.2f, 7.2f, left + 1.7f, low - 0.5f, 8, A.Copper); // Erdklemme, Erdkabel und Erdstab
        Add(left + 1.15f, 1.9f, 7.45f, left + 1.45f, low - 1.2f, 7.75f, A.Shell);
        Add(left + 0.85f, 0, 7.15f, left + 1.75f, 1.9f, 8.05f, A.Copper);
        if (solar)
        {
            // Zelle auf einem Bügel, nach vorn geneigt
            const float wide = 16 / 1.3f / 2;
            Add(7.5f, high + 1.2f, 4.1f, 8.5f, 14.7f, 5.1f, A.Zinc);
            l.Add(new(8 - wide, 13.8f, 2.4f, 8 + wide, 14.2f, 11, PastureTile(A.Zinc), RotX: 24, Ox: 8, Oy: 14, Oz: 6.7f, Grain: 1));
            l.Add(new(8 - wide + 0.2f, 14.2f, 2.6f, 8 + wide - 0.2f, 14.3f, 10.8f, PastureTile(A.Cell), RotX: 24, Ox: 8, Oy: 14, Oz: 6.7f, Zoom: 1.3f, Du: -(8 - wide) / 16 * 1.3f, Dv: 0.05f, Hide: 0b000010));
        }
        var boxes = new List<ModelBox>(StoveTurn(Modern.FacingOf(id), l))
        {
            // die Front für sich um Y gedreht, sonst stünde ihr Bild auf zwei Seiten spiegelverkehrt
            new(left, low, face, right, high, face + 0.15f, PastureTile(A.Front), RotY: -90 * Modern.FacingOf(id), Ox: 8, Oz: 8, Zoom: zoom, Du: -left / 16 * zoom, Dv: -(1 - high / 16) * zoom, Hide: 0b110111),
        };
        if ((mask & 0b110011) == 0) return [.. boxes];
        boxes.Add(new(7.6f, low - 1.3f, 7.6f, 8.4f, low - 0.45f, 8.4f, PastureTile(A.Lead))); // rote Klemme
        foreach (int side in (ReadOnlySpan<int>)[0, 1, 4, 5])
            if ((mask & 1 << side) != 0)
            {
                boxes.Add(Finish(Toward(side, Strung(A.Lead, 8.1f, low - 1.1f, 13.4f, low - 1.6f, 0.24f))));
                boxes.Add(Finish(Toward(side, Strung(A.Lead, 13.3f, low - 1.65f, 16, LeadEdge, 0.24f))));
            }
        return [.. boxes];
    }

    // ---------------- Gegenstände ----------------

    /// <summary>Rollen, Isolator und Schild in der Hand, am Boden und im Inventar; die Blöcke zeigen ihre eigene Form.</summary>
    public static IReadOnlyList<ModelBox>? PastureItem(ushort id)
    {
        if (!PastureIds.IsItem(id)) return null;
        var l = new List<ModelBox>();
        switch (id)
        {
            case PastureIds.Wire: Ring(l, A.Coil, 5, 1.5f, 3.4f); Ties(l, A.Wire, 5, 1.5f, 3.4f); break;
            case PastureIds.BarbedWire:
                for (int k = 0; k < 5; k++) // lose Windungen, zwischen denen die Stacheln stehen
                {
                    float radius = 5.1f + 0.45f * (k * 2 % 5 - 2) / 2, z = 8 + (k - 2) * 1.3f;
                    Ring(l, A.Barb, radius, 0.3f, 0.3f, z);
                    for (int n = 0; n < 8; n++)
                    {
                        float deg = n * 45 + k * 17, angle = deg * MathF.PI / 180, cx = 8 + radius * MathF.Cos(angle), cy = 8 + radius * MathF.Sin(angle);
                        foreach (float lean in new[] { 30f, -30f })
                            l.Add(new(cx - 0.16f, cy - 1.15f, z - 0.16f, cx + 0.16f, cy + 1.15f, z + 0.16f, PastureTile(A.Barb), RotZ: deg - 90 + lean, Ox: cx, Oy: cy, Oz: z + lean / 1000, Dv: 0.3f));
                    }
                }
                Ties(l, A.Wire, 5.1f, 0.7f, 3);
                break;
            case PastureIds.MeshRoll: // stehende Rolle, innen hohl, mit losem Ende
                for (int n = 0; n < 8; n++)
                    foreach (var (rad, high) in new[] { (4.3f, 15.5f), (2.9f, 15.2f) })
                        l.Add(new(8 - rad * 0.415f, 0.4f, 8 + rad - 0.12f, 8 + rad * 0.415f, high, 8 + rad + 0.12f, PastureTile(A.Mesh), RotY: n * 45 + (rad < 4 ? 22 : 0), Ox: 8, Oz: 8, Zoom: A.MeshZoom, Hide: 0b110011));
                l.Add(new(3.7f, 0.4f, 12.2f, 9.7f, 15.3f, 12.4f, PastureTile(A.Mesh), RotY: -12, Ox: 9.7f, Oz: 12.3f, Zoom: A.MeshZoom, Hide: 0b110011));
                foreach (float y in new[] { 3.5f, 12 })
                    for (int n = 0; n < 8; n++)
                        l.Add(new(8 - 1.95f, y, 8 + 4.5f, 8 + 1.95f, y + 0.5f, 8 + 4.75f, PastureTile(A.Wire), RotY: n * 45, Ox: 8, Oz: 8));
                break;
            case PastureIds.Tape: // Haspel
                foreach (float z in new[] { 4.6f, 10.9f }) Disc(l, A.Shell, 5.6f, z, z + 0.5f);
                Disc(l, A.Tape, 4.4f, 5.1f, 10.9f);
                Disc(l, A.Barb, 1, 3.9f, 12.1f);
                l.Add(new(11.2f, 7.6f, 11.4f, 12.2f, 8.4f, 13.4f, PastureTile(A.Handle))); // Kurbel
                break;
            case PastureIds.Knob:
                l.Add(new(7.5f, 1, 7.5f, 8.5f, 6.2f, 8.5f, PastureTile(A.Barb)));
                for (int n = 0; n < 4; n++) l.Add(new(7.25f, 1.6f + n, 7.25f, 8.75f, 1.95f + n, 8.75f, PastureTile(A.Zinc), RotY: 20 * n, Ox: 8, Oz: 8)); // Gewinde
                foreach (float turn in new[] { 0f, 45 })
                {
                    float d = turn == 0 ? 0 : 0.08f;
                    l.Add(new(6.2f, 6 + d, 6.2f, 9.8f, 13.6f - d, 9.8f, PastureTile(A.Porcelain), RotY: turn, Ox: 8, Oz: 8));
                    l.Add(new(5.2f, 7.1f + d, 5.2f, 10.8f, 8.6f - d, 10.8f, PastureTile(A.Porcelain), RotY: turn, Ox: 8, Oz: 8, Dv: 0.2f));
                    l.Add(new(5.2f, 11 + d, 5.2f, 10.8f, 12.5f - d, 10.8f, PastureTile(A.Porcelain), RotY: turn, Ox: 8, Oz: 8, Dv: 0.4f));
                }
                break;
            default:
            {
                const float zoom = 16 / 12f;
                l.Add(new(2, 2, 7.6f, 14, 14, 8.4f, PastureTile(A.Zinc)));
                foreach (bool far in new[] { false, true })
                    l.Add(new(2, 2, far ? 8.4f : 7.45f, 14, 14, far ? 8.55f : 7.6f, PastureTile(A.Sign), Zoom: zoom, Du: -2 / 16f * zoom, Dv: -(1 - 14 / 16f) * zoom, Hide: far ? 0b110111 : 0b111011));
                break;
            }
        }
        return SeparateThin(l);
    }

    /// <summary>Ein Ring aus zwölf Stücken um die Blockmitte, quer zu Z: mittlerer Radius, halbe Dicke, halbe Breite, Mitte in Z.</summary>
    private static void Ring(List<ModelBox> l, int tile, float radius, float thick, float wide, float z = 8)
    {
        float half = (radius + thick) * MathF.Tan(MathF.PI / 12);
        for (int n = 0; n < 12; n++)
            l.Add(new(8 - half, 8 + radius - thick, z - wide, 8 + half, 8 + radius + thick, z + wide, PastureTile(tile), RotZ: n * 30, Ox: 8, Oy: 8, Oz: 8, Grain: 0, Hide: 0b110000));
    }

    /// <summary>Drei Bindedrähte um einen solchen Ring.</summary>
    private static void Ties(List<ModelBox> l, int tile, float radius, float thick, float wide)
    {
        for (int n = 0; n < 3; n++)
            l.Add(new(7.6f, 8 + radius - thick - 0.25f, 8 - wide - 0.25f, 8.4f, 8 + radius + thick + 0.25f, 8 + wide + 0.25f, PastureTile(tile), RotZ: n * 120 + 15, Ox: 8, Oy: 8, Oz: 8));
    }

    /// <summary>Runde Scheibe oder Walze quer zu Z um die Blockmitte.</summary>
    private static void Disc(List<ModelBox> l, int tile, float radius, float z0, float z1)
    {
        float half = radius * MathF.Tan(MathF.PI / 8);
        for (int n = 0; n < 4; n++)
            l.Add(new(8 - radius, 8 - half, z0 + n * 0.02f, 8 + radius, 8 + half, z1 - n * 0.02f, PastureTile(tile), RotZ: n * 45, Ox: 8, Oy: 8, Oz: 8));
    }
}
