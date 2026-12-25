using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Modelle der Falltüren, Gatter und Hubtore (Regeln in <see cref="Gates"/>). Jedes wird aus <see cref="GatePart"/> in einer Grundlage
/// gebaut und dann gedreht; die Kacheln kommen erst danach dazu, damit die Maserung immer längs der Bretter läuft.
///
/// <para>Das Hubtor richtet sich nach seinen Nachbarn (<see cref="Connected"/>): Schienen nur an den Rändern, Spitzen oder Gummileiste
/// nur in der untersten Reihe, Kasten oder Balken in der obersten.</para>
/// </summary>
public static partial class Models
{
    private enum GateStuff : byte { Board, Beam, Rail, Log, Iron, Plate, Slat, Case, Track, Rubber }

    /// <summary>Ein Quader vor dem Drehen; schräge Teile liegen um (Ox, Oy, Oz) gedreht.</summary>
    private readonly record struct GatePart(GateStuff Stuff, float X0, float Y0, float Z0, float X1, float Y1, float Z1, float RotX = 0, float RotZ = 0,
        float Ox = 0, float Oy = 0, float Oz = 0);

    private static IReadOnlyList<ModelBox> Gate(ushort id) => Gates.IsHatch(id) ? HatchModel(id) : FenceGateModel(id);

    /// <summary>Wie ein Gegenstand in der Hand und am Boden: die Falltür liegt flach in der Mitte, vom Hubtor ein Stück mit Kasten und Schienen.</summary>
    internal static IReadOnlyList<ModelBox> GateItem(ushort id)
    {
        ushort item = Gates.ItemOf(id);
        return Gates.IsHatch(item) ? [.. Block(item)!.Select(b => b with { Y0 = b.Y0 + 6.5f, Y1 = b.Y1 + 6.5f })]
            : Gates.IsLift(item) ? Connected(Gates.Lift(item, 0, open: false, top: true), 0)
            : Block(item)!;
    }

    // ---------------- Drehen und Kacheln ----------------

    /// <summary>Aus der Lage nach Norden in eine andere Richtung (wie <see cref="Gates.Turn"/>).</summary>
    private static GatePart Turn(int facing, GatePart p) => (facing & 3) switch
    {
        0 => p,
        1 => p with { X0 = 16 - p.Z1, Z0 = p.X0, X1 = 16 - p.Z0, Z1 = p.X1, RotX = -p.RotZ, RotZ = p.RotX, Ox = 16 - p.Oz, Oz = p.Ox },
        2 => p with { X0 = 16 - p.X1, Z0 = 16 - p.Z1, X1 = 16 - p.X0, Z1 = 16 - p.Z0, RotX = -p.RotX, RotZ = -p.RotZ, Ox = 16 - p.Ox, Oz = 16 - p.Oz },
        _ => p with { X0 = p.Z0, Z0 = 16 - p.X1, X1 = p.Z1, Z1 = 16 - p.X0, RotX = p.RotZ, RotZ = -p.RotX, Ox = p.Oz, Oz = 16 - p.Ox },
    };

    /// <summary>Kachel und Maserung: Holz läuft längs der längsten Seite, an den Enden Stirnholz.</summary>
    private static ModelBox Finish(GatePart p)
    {
        var box = new ModelBox(p.X0, p.Y0, p.Z0, p.X1, p.Y1, p.Z1, 0, RotX: p.RotX, RotZ: p.RotZ, Ox: p.Ox, Oy: p.Oy, Oz: p.Oz);
        (int across, int up, int end) = p.Stuff switch
        {
            GateStuff.Board => (BlockRegistry.TileGateBoard, BlockRegistry.TileGateBoardUp, BlockRegistry.TileGateBoardEnd),
            GateStuff.Beam => (BlockRegistry.TileGateBeam, BlockRegistry.TileGateBeamUp, BlockRegistry.TileGateBoardEnd),
            GateStuff.Rail => (BlockRegistry.TileGateRail, BlockRegistry.TileGateRailUp, BlockRegistry.TileGateBoardEnd),
            GateStuff.Log => (BlockRegistry.TileLogSide, BlockRegistry.TileLogSide, BlockRegistry.TileLogTop),
            _ => (0, 0, 0),
        };
        if (across == 0)
            return box with
            {
                Tile = p.Stuff switch
                {
                    GateStuff.Iron => BlockRegistry.TileGateIron,
                    GateStuff.Plate => BlockRegistry.TileGatePlate,
                    GateStuff.Slat => BlockRegistry.TileGateSlat,
                    GateStuff.Case => BlockRegistry.TileGateCase,
                    GateStuff.Track => BlockRegistry.TileGateTrack,
                    _ => BlockRegistry.TileGateRubber,
                },
            };
        float w = p.X1 - p.X0, h = p.Y1 - p.Y0, d = p.Z1 - p.Z0;
        return h >= w && h >= d ? box with { Tile = up, EndTile = end } : box with { Tile = across, EndTile = end, TopTile = w >= d ? across : up };
    }

    // ---------------- Falltür ----------------

    private static ModelBox[] HatchModel(ushort id)
    {
        var parts = Gates.ItemOf(id) == BlockIds.IronHatch ? IronHatchParts() : WoodHatchParts();
        bool open = Gates.IsOpen(id), high = Gates.IsHigh(id);
        const float t = Gates.Plate;
        return [.. parts.Select(p => (open, high) switch
        {
            (false, false) => p,
            (false, true) => p with { Y0 = p.Y0 + 16 - t, Y1 = p.Y1 + 16 - t },
            // hochgeklappt: die Oberseite lehnt an der Wand der Angel
            (true, false) => p with { Y0 = p.Z0, Y1 = p.Z1, Z0 = t - p.Y1, Z1 = t - p.Y0 },
            // heruntergeklappt: sie hängt an der Wand, die Oberseite zeigt in die Öffnung
            _ => p with { Y0 = 16 - p.Z1, Y1 = 16 - p.Z0, Z0 = p.Y0, Z1 = p.Y1 },
        }).Select(p => Finish(Turn(Gates.Facing(id), p)))];
    }

    /// <summary>Vier Bretter auf zwei Querriegeln, darüber zwei Langbänder mit Nieten, vorn ein Ring zum Ziehen (Angel bei z = 0, zu, unten).</summary>
    private static List<GatePart> WoodHatchParts()
    {
        var parts = new List<GatePart>();
        float[] top = [2.5f, 2.42f, 2.5f, 2.36f], end = [15.8f, 15.9f, 15.7f, 15.85f];
        for (int k = 0; k < 4; k++) parts.Add(new(GateStuff.Board, 16 - end[k], 1, k * 4 + 0.12f, end[k], top[k], k * 4 + 3.88f));
        foreach (float x in new[] { 3.4f, 12.6f })
        {
            parts.Add(new(GateStuff.Beam, x - 1.2f, 0, 0.7f, x + 1.2f, 1, 15.3f)); // Querriegel
            parts.Add(new(GateStuff.Iron, x - 0.6f, 2.3f, 0.2f, x + 0.6f, 2.78f, 12.2f)); // Langband
            parts.Add(new(GateStuff.Iron, x - 0.35f, 2.3f, 12.2f, x + 0.35f, 2.72f, 13.4f));
            parts.Add(new(GateStuff.Iron, x - 1, 1.6f, 0, x + 1, 2.95f, 0.9f)); // Angel
            foreach (float z in new[] { 2.4f, 6, 9.8f }) parts.Add(new(GateStuff.Iron, x - 0.28f, 2.78f, z - 0.28f, x + 0.28f, 3, z + 0.28f)); // Nieten
        }
        // Ring auf seiner Platte
        parts.Add(new(GateStuff.Iron, 7, 2.3f, 12.3f, 9, 2.66f, 13.3f));
        parts.Add(new(GateStuff.Iron, 6.8f, 2.66f, 12.6f, 7.25f, 2.98f, 14.9f));
        parts.Add(new(GateStuff.Iron, 8.75f, 2.66f, 12.6f, 9.2f, 2.98f, 14.9f));
        parts.Add(new(GateStuff.Iron, 7.25f, 2.66f, 12.6f, 8.75f, 2.98f, 13.05f));
        parts.Add(new(GateStuff.Iron, 7.25f, 2.66f, 14.45f, 8.75f, 2.98f, 14.9f));
        parts.Add(new(GateStuff.Iron, 7.3f, 0.35f, 12.6f, 8.7f, 1, 15.6f)); // Riegel auf der Unterseite
        return parts;
    }

    /// <summary>Genietete Eisenplatte in einem Winkelrahmen, unten zwei Rippen, oben Bänder und ein Bügel.</summary>
    private static List<GatePart> IronHatchParts()
    {
        var parts = new List<GatePart>
        {
            new(GateStuff.Plate, 1, 1, 1, 15, 2.2f, 15),
            new(GateStuff.Iron, 0.15f, 0.4f, 0.15f, 15.85f, 2.62f, 1.4f), // Rahmen
            new(GateStuff.Iron, 0.15f, 0.4f, 14.6f, 15.85f, 2.62f, 15.85f),
            new(GateStuff.Iron, 0.15f, 0.4f, 1.4f, 1.4f, 2.62f, 14.6f),
            new(GateStuff.Iron, 14.6f, 0.4f, 1.4f, 15.85f, 2.62f, 14.6f),
            new(GateStuff.Iron, 5, 0, 1.4f, 5.8f, 1, 14.6f), // Rippen
            new(GateStuff.Iron, 10.2f, 0, 1.4f, 11, 1, 14.6f),
            new(GateStuff.Iron, 6.1f, 2.2f, 12, 6.7f, 2.98f, 12.7f), // Bügel
            new(GateStuff.Iron, 9.3f, 2.2f, 12, 9.9f, 2.98f, 12.7f),
            new(GateStuff.Iron, 6.7f, 2.6f, 12.05f, 9.3f, 2.98f, 12.65f),
        };
        foreach (float x in new[] { 3.6f, 12.4f })
        {
            parts.Add(new(GateStuff.Iron, x - 1, 2.2f, 1.4f, x + 1, 2.56f, 5.6f)); // Band
            parts.Add(new(GateStuff.Iron, x - 1.3f, 1.5f, 0, x + 1.3f, 2.98f, 1)); // Angel
            foreach (float z in new[] { 2.5f, 4.6f }) parts.Add(new(GateStuff.Iron, x - 0.3f, 2.56f, z - 0.3f, x + 0.3f, 2.8f, z + 0.3f));
        }
        for (int k = 0; k < 4; k++) // Nieten im Rahmen
        {
            float a = 2.6f + k * 3.6f;
            parts.Add(new(GateStuff.Iron, a - 0.3f, 2.62f, 14.9f, a + 0.3f, 2.86f, 15.5f));
            parts.Add(new(GateStuff.Iron, 0.45f, 2.62f, a - 0.3f, 1.05f, 2.86f, a + 0.3f));
            parts.Add(new(GateStuff.Iron, 14.95f, 2.62f, a - 0.3f, 15.55f, 2.86f, a + 0.3f));
        }
        return parts;
    }

    // ---------------- Gatter ----------------

    /// <summary>
    /// Zwei Pfosten wie die des Flechtzauns, dazwischen ein Flügel aus vier Latten mit Strebe. Offen schwingt er um seinen linken Pfosten
    /// herum; am Ende ragt er ein kleines Stück über den Block hinaus.
    /// </summary>
    private static ModelBox[] FenceGateModel(ushort id)
    {
        const float pivot = 2.7f;
        GatePart[] posts =
        [
            new(GateStuff.Log, 0, 0, 6.6f, 2.6f, 16, 9.4f), new(GateStuff.Log, 13.4f, 0, 6.6f, 16, 16, 9.4f),
            new(GateStuff.Iron, 13.1f, 7.9f, 6.1f, 14.7f, 9.5f, 6.6f), // Schließblech am Pfosten
        ];
        GatePart[] leaf =
        [
            new(GateStuff.Rail, 2.9f, 1.4f, 7.3f, 4.5f, 14.8f, 8.7f), new(GateStuff.Rail, 11.5f, 1.6f, 7.3f, 13.1f, 14.5f, 8.7f), // Rahmen
            new(GateStuff.Rail, 4.5f, 2.3f, 7.5f, 11.5f, 4, 8.5f), new(GateStuff.Rail, 4.5f, 5.7f, 7.55f, 11.5f, 7.2f, 8.45f), // Latten
            new(GateStuff.Rail, 4.5f, 8.9f, 7.55f, 11.5f, 10.4f, 8.45f), new(GateStuff.Rail, 4.5f, 12.1f, 7.5f, 11.5f, 13.7f, 8.5f),
            new(GateStuff.Rail, 2, 7.4f, 8.5f, 14, 8.6f, 9.1f, RotZ: 54, Ox: 8, Oy: 8, Oz: 8.8f), // Strebe
            new(GateStuff.Iron, 1.7f, 2.7f, 6.9f, 6.8f, 3.6f, 7.3f), new(GateStuff.Iron, 1.7f, 12.5f, 6.9f, 6.8f, 13.4f, 7.3f), // Bänder
            new(GateStuff.Iron, 11.8f, 8.3f, 6.7f, 13.9f, 9.1f, 7.3f), // Riegel
        ];
        if (Gates.IsOpen(id))
            leaf = [.. leaf.Select(p => p with
            {
                X0 = pivot + p.Z0 - 8, X1 = pivot + p.Z1 - 8, Z0 = 8 - (p.X1 - pivot), Z1 = 8 - (p.X0 - pivot),
                RotX = p.RotZ, RotZ = 0, Ox = pivot + p.Oz - 8, Oz = 8 - (p.Ox - pivot),
            })];
        return [.. posts.Concat(leaf).Select(p => Finish(Turn(Gates.Facing(id), p)))];
    }

    // ---------------- Hubtore ----------------

    /// <summary>
    /// Ein Block eines Hubtors; <paramref name="mask"/> wie in <see cref="Connected"/>: wohin das Tor weitergeht. Gebaut wird längs X, bei der
    /// anderen Achse tauschen X und Z.
    /// </summary>
    private static ModelBox[] LiftModel(ushort id, int mask)
    {
        int axis = Gates.Axis(id);
        bool Goes(int side) => (mask & (1 << side)) != 0;
        bool right = Goes(axis == 0 ? 0 : 4), left = Goes(axis == 0 ? 1 : 5), below = Goes(3);
        var parts = Gates.ItemOf(id) == BlockIds.RollGate
            ? RollGateParts(Gates.IsOpen(id), Gates.IsTop(id), left, right, below)
            : PortcullisParts(Gates.IsOpen(id), Gates.IsTop(id), left, right, below);
        return [.. parts.Select(p => Finish(axis == 0 ? p : p with
        {
            X0 = p.Z0, Z0 = p.X0, X1 = p.Z1, Z1 = p.X1, RotX = p.RotZ, RotZ = p.RotX, Ox = p.Oz, Oz = p.Ox,
        }))];
    }

    /// <summary>Senkrechte Balken mit Eisenschuhen und Spitzen, quer genietete Eisenbänder, oben der Sturzbalken, an den Rändern Führungen aus Holz.</summary>
    private static List<GatePart> PortcullisParts(bool open, bool top, bool left, bool right, bool below)
    {
        var parts = new List<GatePart>();
        void Spike(float u, float tip)
        {
            parts.Add(new(GateStuff.Iron, u - 1.1f, tip + 2.6f, 6.9f, u + 1.1f, tip + 4.1f, 9.1f)); // Schuh
            parts.Add(new(GateStuff.Iron, u - 0.7f, tip + 1.2f, 7.3f, u + 0.7f, tip + 2.6f, 8.7f));
            parts.Add(new(GateStuff.Iron, u - 0.32f, tip, 7.68f, u + 0.32f, tip + 1.2f, 8.32f));
        }
        float[] bars = [2, 6, 10, 14];
        if (!open)
        {
            foreach (float u in bars)
            {
                parts.Add(new(GateStuff.Beam, u - 0.9f, below ? 0 : 3.4f, 7.1f, u + 0.9f, top ? 14 : 16, 8.9f));
                if (!below) Spike(u, 0);
            }
            foreach (float y in new[] { 5.6f, 12.4f })
                foreach (bool front in new[] { true, false })
                {
                    float w0 = front ? 6.5f : 8.9f, w1 = front ? 7.1f : 9.5f;
                    parts.Add(new(GateStuff.Iron, left ? 0 : 0.3f, y - 0.7f, w0, right ? 16 : 15.7f, y + 0.7f, w1));
                    foreach (float u in bars)
                        parts.Add(new(GateStuff.Iron, u - 0.4f, y - 0.4f, front ? 6.2f : 9.5f, u + 0.4f, y + 0.4f, front ? 6.5f : 9.8f)); // Niete
                }
        }
        else if (top)
            foreach (float u in bars) Spike(u, 11); // das hochgezogene Gitter schaut unter dem Balken hervor
        if (top)
        {
            parts.Add(new(GateStuff.Beam, 0, 13.6f, 5, 16, 16, 11)); // Sturzbalken mit zwei Eisenbändern
            foreach (float u in new[] { 3.4f, 12.6f }) parts.Add(new(GateStuff.Iron, u - 0.7f, 13.3f, 4.7f, u + 0.7f, 15.95f, 11.3f));
        }
        float high = top ? 13.6f : 16;
        if (!left) Guides(0, 1.5f);
        if (!right) Guides(14.5f, 16);
        return parts;

        void Guides(float u0, float u1)
        {
            parts.Add(new(GateStuff.Beam, u0, 0, 5, u1, high, 6.4f));
            parts.Add(new(GateStuff.Beam, u0, 0, 9.6f, u1, high, 11));
        }
    }

    /// <summary>Stahllamellen mit Gelenken, unten Leiste und Gummi, an den Rändern U-Schienen, oben der Blechkasten mit der Walze darin (offen dick aufgerollt).</summary>
    private static List<GatePart> RollGateParts(bool open, bool top, bool left, bool right, bool below)
    {
        const float slat = 4, box = 16 - Gates.HeadLook; // vier Lamellen je Block: so sitzt ihre gemalte Wölbung genau (GateSlat)
        var parts = new List<GatePart>();
        float u0 = left ? 0 : 0.4f, u1 = right ? 16 : 15.6f;
        if (!open)
        {
            for (int k = 0; k < (top ? 3 : 4); k++)
            {
                bool foot = k == 0 && !below;
                parts.Add(new(GateStuff.Slat, u0, k * slat + (foot ? 2.2f : 0.45f), 7.35f, u1, (k + 1) * slat, 8.65f));
                if (foot) continue;
                parts.Add(new(GateStuff.Slat, u0, k * slat, 6.95f, u1, k * slat + 0.45f, 9.05f)); // Gelenk
            }
            if (!below)
            {
                parts.Add(new(GateStuff.Track, u0, 0.6f, 6.5f, u1, 2.2f, 9.5f));
                parts.Add(new(GateStuff.Rubber, u0, 0, 6.8f, u1, 0.6f, 9.2f));
            }
        }
        if (top)
        {
            parts.Add(new(GateStuff.Case, 0, box, 4, 16, 16, 4.6f)); // Kasten: vorn, hinten, Deckel und zwei Lippen unten
            parts.Add(new(GateStuff.Case, 0, box, 11.4f, 16, 16, 12));
            parts.Add(new(GateStuff.Case, 0, 15.4f, 4.6f, 16, 16, 11.4f));
            parts.Add(new(GateStuff.Case, 0, box, 4.6f, 16, box + 0.5f, 5.9f));
            parts.Add(new(GateStuff.Case, 0, box, 10.1f, 16, box + 0.5f, 11.4f));
            if (!left) parts.Add(new(GateStuff.Case, 0, box + 0.5f, 4.6f, 0.6f, 15.4f, 11.4f));
            if (!right) parts.Add(new(GateStuff.Case, 15.4f, box + 0.5f, 4.6f, 16, 15.4f, 11.4f));
            foreach (float u in new[] { 1.6f, 14.4f }) // Schrauben am Blech
                foreach (float y in new[] { 12.2f, 14.8f })
                {
                    parts.Add(new(GateStuff.Track, u - 0.3f, y - 0.3f, 3.8f, u + 0.3f, y + 0.3f, 4));
                    parts.Add(new(GateStuff.Track, u - 0.3f, y - 0.3f, 12, u + 0.3f, y + 0.3f, 12.2f));
                }
            float r = open ? 1.7f : 0.9f, mid = 13.2f; // Walze: zwei um 45° verdrehte Kästen
            var roll = open ? GateStuff.Slat : GateStuff.Track;
            parts.Add(new(roll, left ? 0 : 0.6f, mid - r, 8 - r, right ? 16 : 15.4f, mid + r, 8 + r));
            parts.Add(new(roll, left ? 0 : 0.6f, mid - r, 8 - r, right ? 16 : 15.4f, mid + r, 8 + r, RotX: 45, Ox: 8, Oy: mid, Oz: 8));
        }
        float high = top ? box : 16;
        if (!left) Rails(0, 1.4f, 0, 0.4f);
        if (!right) Rails(14.6f, 16, 15.6f, 16);
        return parts;

        void Rails(float a, float b, float back0, float back1)
        {
            parts.Add(new(GateStuff.Track, a, 0, 5.8f, b, high, 6.6f));
            parts.Add(new(GateStuff.Track, a, 0, 9.4f, b, high, 10.2f));
            parts.Add(new(GateStuff.Track, back0, 0, 6.6f, back1, high, 9.4f)); // Grund der Schiene
        }
    }
}
