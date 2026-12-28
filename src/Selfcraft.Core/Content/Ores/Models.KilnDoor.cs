using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Paket Erze: die Ofentür des Bienenkorbofens. Ein verrußtes Ziegelblatt in einem genieteten Eisenrahmen, je Hälfte ein Angelband, unten die
/// Schrägstrebe und der Riegel mit Griff, oben das Guckloch mit Ring und Steg. Alles bleibt im Block, auch offen.
/// </summary>
public static partial class Models
{
    /// <summary>
    /// Teile in Maßen des Blatts: <c>s</c> längs ab der Angel (0 bis 16), <c>y</c> Höhe, <c>d</c> in die Tiefe von der Innenfläche (0) zur
    /// Außenfläche (2); <see cref="Doors.Box"/> legt fest, wo das Blatt im Block steht.
    /// </summary>
    internal static IReadOnlyList<ModelBox> KilnDoorForm(ushort id)
    {
        int facing = Doors.Facing(id);
        bool open = Doors.IsOpen(id), upper = Doors.IsUpper(id);
        int iron = BlockRegistry.TileOvIron, plate = BlockRegistry.TileOvPlate, soot = BlockRegistry.TileOvSoot, sooty = BlockRegistry.TileOvFireSoot,
            streak = BlockRegistry.TileOvStreak, rivet = BlockRegistry.TileAnvilTop,
            bricks = KilnTiles.Tile(upper ? KilnTiles.DoorHigh : KilnTiles.DoorLow);

        // Blattmaß → Block: erst für Richtung 0 (zu: längs +X vorn an z 14 bis 16; offen: an x 0 bis 2 nach −Z), dann je Richtung um 90° gedreht
        (float X, float Z) Map(float s, float d)
        {
            var (x, z) = open ? (d, 16 - s) : (s, 14 + d);
            for (int i = 0; i < facing; i++) (x, z) = (16 - z, x);
            return (x, z);
        }
        var boxes = new List<ModelBox>();
        ModelBox Make(float s0, float s1, float y0, float y1, float d0, float d1, int tile)
        {
            var (ax, az) = Map(s0, d0);
            var (bx, bz) = Map(s1, d1);
            return new ModelBox(System.Math.Min(ax, bx), y0, System.Math.Min(az, bz), System.Math.Max(ax, bx), y1, System.Math.Max(az, bz), tile);
        }
        void Add(float s0, float s1, float y0, float y1, float d0, float d1, int tile) => boxes.Add(Make(s0, s1, y0, y1, d0, d1, tile));
        void Rivet(float s, float y, float d) => Add(s - 0.4f, s + 0.4f, y - 0.4f, y + 0.4f, d, d + 0.25f, rivet);

        // Blatt: innen der Ruß, davor die Ziegel, außen zurückgesetzt hinter dem Rahmen
        Add(0, 16, 0, 16, 0.45f, 0.9f, sooty);
        Add(0, 16, 0, 16, 0.9f, 1.15f, bricks);
        // innen zwei schlichte Bänder
        foreach (float y in (float[])[3.2f, 11.4f]) Add(0.2f, 15.8f, y, y + 1.4f, 0.05f, 0.45f, iron);

        // Rahmen außen: zwei Holme, unten und oben die Riegel, an der Fuge zwischen den Hälften je ein schmaler
        float low = upper ? 1.1f : 1.7f, high = upper ? 14.3f : 14.9f;
        Add(0, 1.5f, 0, 16, 1.15f, 1.7f, plate);
        Add(14.5f, 16, 0, 16, 1.15f, 1.7f, plate);
        Add(1.5f, 14.5f, 0, low, 1.15f, 1.68f, plate);
        Add(1.5f, 14.5f, high, 16, 1.15f, 1.68f, plate);
        foreach (float y in (float[])[1.2f, 8, 13.8f])
            foreach (float s in (float[])[0.75f, 15.25f]) Rivet(s, y, 1.7f);
        foreach (float s in (float[])[4.2f, 8, 11.8f])
        {
            Rivet(s, low / 2, 1.68f);
            Rivet(s, (high + 16) / 2, 1.68f);
        }

        // Angelband mit auslaufender Spitze und Nieten, an der Angel die Hülse mit dem Zapfen
        float band = upper ? 2.6f : 3.4f;
        Add(0.2f, 9.4f, band, band + 1.8f, 1.06f, 1.75f, iron);
        Add(9.4f, 11, band + 0.35f, band + 1.45f, 1.06f, 1.75f, iron);
        Add(11, 12, band + 0.6f, band + 1.2f, 1.06f, 1.75f, iron);
        foreach (float s in (float[])[2.6f, 5.6f, 8.6f]) Rivet(s, band + 0.9f, 1.72f);
        Add(0.1f, 1.2f, band - 0.7f, band + 2.5f, 0.98f, 1.98f, iron);
        Add(0.35f, 0.95f, band + 2.5f, band + 2.9f, 1.3f, 1.8f, rivet);

        if (!upper)
        {
            // Schrägstrebe vom Angelband zur oberen Ecke am Schloss
            float s0 = 1.6f, y0 = band + 1.6f, s1 = 13.8f, y1 = 14.8f;
            float ds = s1 - s0, dy = y1 - y0, length = System.MathF.Sqrt(ds * ds + dy * dy), angle = System.MathF.Atan2(dy, ds) * 180 / System.MathF.PI;
            float sc = (s0 + s1) / 2, yc = (y0 + y1) / 2;
            var brace = Make(sc - length / 2, sc + length / 2, yc - 0.6f, yc + 0.6f, 0.98f, 1.55f, iron);
            var (ox, oz) = Map(sc, 1.35f);
            var (ux, uz) = Map(sc + 1, 1.35f);
            brace = brace with { Ox = ox, Oy = yc, Oz = oz };
            boxes.Add(System.MathF.Abs(ux - ox) > 0.5f ? brace with { RotZ = (ux - ox) * angle } : brace with { RotX = -(uz - oz) * angle });
            // Riegelblech, Riegel bis zur Laibung und Bügelgriff auf zwei Stegen
            float grip = DoorHandleY - 1.6f;
            Add(11.6f, 14.4f, grip - 2.6f, grip + 2.8f, 1.1f, 1.45f, plate);
            Add(12.2f, 15.9f, grip - 0.6f, grip + 0.6f, 1.45f, 1.8f, iron);
            foreach (float y in (float[])[grip - 2.6f, grip + 1.8f]) Add(12.4f, 13.2f, y, y + 0.8f, 1.45f, 1.72f, iron);
            Add(12.45f, 13.15f, grip - 2.8f, grip + 2.8f, 1.72f, 1.98f, rivet);
        }
        else
        {
            // Guckloch: achteckiger Ring, dunkle Öffnung, ein Steg davor, vier Nieten; darüber die Rußfahne
            const float cs = 8, cy = 8.6f;
            // gestaffelt in der Tiefe, damit sich keine Flächen in einer Ebene decken
            Add(cs - 2.9f, cs + 2.9f, cy - 1.7f, cy + 1.7f, 1.15f, 1.62f, iron);
            Add(cs - 1.7f, cs + 1.7f, cy - 2.9f, cy + 2.9f, 1.07f, 1.54f, iron);
            Add(cs - 2.3f, cs + 2.3f, cy - 2.3f, cy + 2.3f, 0.99f, 1.7f, iron);
            Add(cs - 1.7f, cs + 1.7f, cy - 1.0f, cy + 1.0f, 1.5f, 1.78f, soot);
            Add(cs - 1.0f, cs + 1.0f, cy - 1.7f, cy + 1.7f, 1.4f, 1.86f, soot);
            Add(cs - 0.25f, cs + 0.25f, cy - 1.9f, cy + 1.9f, 1.3f, 1.96f, plate);
            foreach (var (s, y) in ((float, float)[])[(cs - 2.6f, cy - 2.6f), (cs + 2.6f, cy - 2.6f), (cs - 2.6f, cy + 2.6f), (cs + 2.6f, cy + 2.6f)])
                Rivet(s, y, 1.15f);
            Add(cs - 3.2f, cs + 3.2f, cy + 3, 14.2f, 1.15f, 1.23f, streak);
        }
        return boxes;
    }
}
