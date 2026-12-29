using Selfcraft.Core.Content;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Modelle des Pakets Joinery. Gebaut mit dem Rücken nach Norden, dann in die Richtung gedreht.</summary>
public static partial class Models
{
    /// <summary>
    /// Gittertür: Rahmen aus Flacheisen, vier Stäbe, in der Mitte und unten ein Querband, außen an der Angel zwei Bänder je Hälfte, unten am freien
    /// Rand das Schloss mit Griff. Liegt wie jedes Türblatt am Blockrand (<see cref="Doors.Box"/>).
    /// </summary>
    internal static IReadOnlyList<ModelBox> BarDoor(ushort id)
    {
        int facing = Doors.Facing(id);
        bool open = Doors.IsOpen(id), upper = Doors.IsUpper(id);
        var (x0, _, z0, x1, _, z1) = Doors.Box(facing, open);
        var (hx, hz) = Doors.Hinge(facing);
        bool alongX = x1 - x0 > z1 - z0;
        float t0 = alongX ? z0 : x0, hinge = alongX ? hx : hz;
        int iron = BlockRegistry.TileGateIron, plate = BlockRegistry.TileGatePlate;
        var l = new List<ModelBox>();
        // a..b längs des Blatts ab der Angel, d0..d1 in seiner Dicke (0 bis 2)
        void Part(float a, float b, float ya, float yb, float d0, float d1, int tile)
        {
            float l0 = hinge == 0 ? a : 16 - b, l1 = hinge == 0 ? b : 16 - a;
            l.Add(alongX ? new(l0, ya, t0 + d0, l1, yb, t0 + d1, tile) : new(t0 + d0, ya, l0, t0 + d1, yb, l1, tile));
        }
        float low = upper ? 0 : 0.1f, high = upper ? 15.9f : 16;
        Part(0.1f, 1.5f, low, high, 0.2f, 1.8f, iron); // Pfosten des Rahmens
        Part(14.5f, 15.9f, low, high, 0.2f, 1.8f, iron);
        if (upper) { Part(1.5f, 14.5f, 14.5f, 15.9f, 0.25f, 1.75f, iron); Part(1.5f, 14.5f, 0, 1, 0.3f, 1.7f, iron); }
        else { Part(1.5f, 14.5f, 0.1f, 1.5f, 0.25f, 1.75f, iron); Part(1.5f, 14.5f, 15, 16, 0.3f, 1.7f, iron); Part(1.5f, 14.5f, 6.6f, 7.5f, 0.35f, 1.65f, iron); }
        float from = upper ? 1 : 1.5f, to = upper ? 14.5f : 15;
        foreach (float a in (float[])[3.5f, 6.2f, 8.9f, 11.6f]) Part(a, a + 0.85f, from, to, 0.6f, 1.4f, iron); // Stäbe
        foreach (float y in upper ? (float[])[11] : [2.6f]) // Angelbänder, beidseits etwas vor dem Rahmen
        {
            Part(0.1f, 3.9f, y, y + 1.3f, 0.06f, 0.2f, plate);
            Part(0.1f, 3.9f, y, y + 1.3f, 1.8f, 1.94f, plate);
        }
        if (!upper)
        {
            Part(12, 15.2f, DoorHandleY - 2, DoorHandleY + 1.3f, 0.1f, 1.9f, plate); // Schlosskasten
            Part(12.6f, 13.4f, DoorHandleY - 1.2f, DoorHandleY + 0.4f, 0, 0.1f, iron); // Griff beidseits
            Part(12.6f, 13.4f, DoorHandleY - 1.2f, DoorHandleY + 0.4f, 1.9f, 2, iron);
        }
        return l;
    }

    /// <summary>Gitterfalltür: Rahmen, drei Stäbe auf einem Querriegel, zwei Angeln und vorn ein Ring (Angel bei z = 0, zu, unten).</summary>
    private static List<GatePart> BarHatchParts()
    {
        var parts = new List<GatePart>
        {
            new(GateStuff.Iron, 0.15f, 0.4f, 0.15f, 15.85f, 2.6f, 1.8f), // Rahmen
            new(GateStuff.Iron, 0.15f, 0.4f, 14.2f, 15.85f, 2.6f, 15.85f),
            new(GateStuff.Iron, 0.15f, 0.4f, 1.8f, 1.8f, 2.6f, 14.2f),
            new(GateStuff.Iron, 14.2f, 0.4f, 1.8f, 15.85f, 2.6f, 14.2f),
            new(GateStuff.Iron, 1.8f, 0.5f, 7.4f, 14.2f, 1.4f, 8.6f), // Querriegel unter den Stäben
        };
        foreach (float x in (float[])[4.4f, 7.5f, 10.6f]) parts.Add(new(GateStuff.Iron, x, 1.4f, 1.8f, x + 1, 2.4f, 14.2f)); // Stäbe
        foreach (float x in (float[])[3.6f, 12.4f]) parts.Add(new(GateStuff.Plate, x - 1.2f, 2.6f, 0.05f, x + 1.2f, 2.98f, 2.6f)); // Angeln
        parts.Add(new(GateStuff.Plate, 6.6f, 2.6f, 14.3f, 9.4f, 2.8f, 15.7f)); // Ring auf seiner Platte
        parts.Add(new(GateStuff.Iron, 6.8f, 2.8f, 12.6f, 7.3f, 3, 15));
        parts.Add(new(GateStuff.Iron, 8.7f, 2.8f, 12.6f, 9.2f, 3, 15));
        parts.Add(new(GateStuff.Iron, 7.3f, 2.8f, 12.6f, 8.7f, 3, 13.1f));
        return parts;
    }

    /// <summary>Ein Spinnennetz in der Hand: eine dünne Scheibe mit den Fäden, leicht zur Seite gedreht.</summary>
    internal static List<ModelBox> CobwebForm() => [new(0, 0, 7.9f, 16, 16, 8.1f, PackTile(6), -1, RotY: 20, Ox: 8, Oy: 8, Oz: 8)];

    /// <summary>Die neuen Farne in Hand und Topf: ihre Wedel ringsum wie beim Adlerfarn (<see cref="PfFern"/>).</summary>
    internal static List<ModelBox>? JoineryFern(ushort id)
    {
        int Tile(int k) => BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Joinery) + k;
        var list = new List<ModelBox>();
        void Fronds(int tile, float[] yaw, float[] lift, float reach)
        {
            for (int i = 0; i < yaw.Length; i++)
                list.Add(PfLeaf(5.5f, 3.75f, 8, 10.5f, 8 + reach, Tile(tile), -lift[i], yaw[i], 0, 8, 4.0f, 8));
        }
        if (id == JoineryIds.CinnamonFern)
        {
            Fronds(12, [0, 61, 122, 178, 241, 303], [52, 66, 48, 70, 56, 62], 6.6f);
            foreach (var (cx, cz, top, lean) in ((float, float, float, float)[])[(7.2f, 8.4f, 11.2f, 8), (8.6f, 7.2f, 12.4f, -5), (9, 9, 10, -12)])
                list.Add(PR(cx - 0.55f, 4, cz - 0.55f, cx + 0.55f, top, cz + 0.55f, Tile(15), lean, 0, lean / 2, cx, 4, cz));
        }
        else if (id == JoineryIds.DeerFern)
        {
            Fronds(13, [0, 46, 91, 134, 180, 227, 271, 318], [16, 30, 12, 26, 18, 32, 14, 28], 7);
            Fronds(13, [70, 250], [72, 78], 6.6f);
        }
        else if (id == JoineryIds.HartsTongue) Fronds(14, [0, 58, 118, 180, 240, 302], [30, 54, 38, 60, 26, 46], 6.8f);
        else return null;
        return PfCenter(list, sideways: false);
    }

    private static int PackTile(int index) => BlockRegistry.TileContent0 + ContentPacks.TileOffset(ContentId.Joinery) + index;

    /// <summary>Stocklage: neun dünne Stöcke flach auf dem Boden, acht längs und einer lose schräg darüber. Keiner ist gleich dick, lang oder gerade:
    /// Jeder besteht aus zwei leicht versetzten Stücken, manche tragen einen Astansatz. An den Enden sieht man das helle Holz.</summary>
    internal static IReadOnlyList<ModelBox> StickLayer(ushort id)
    {
        int bark = ShT(Shelves.TileBark), end = PackTile(JoineryPack.TileStickEnd);
        var l = new List<ModelBox>();
        for (int k = 0; k < 9; k++)
        {
            float Roll(int salt) => (float)Gen.Hashing.Unit(4611 + salt, 0, 0, k);
            bool loose = k == 8;
            float thick = 1.25f + Roll(0) * 0.35f;
            float x = loose ? 7.3f : k * 2f + (2 - thick) / 2 + (Roll(1) - 0.5f) * 0.25f;
            float y = loose ? 1.45f : k % 3 == 1 ? 0.2f : 0;
            float z0 = loose ? 1.2f : Roll(2) * 1.8f, z1 = loose ? 14.4f : 16 - Roll(3) * 1.8f;
            float turn = loose ? 19 : (Roll(4) - 0.5f) * 3, crook = (Roll(5) < 0.5f ? -1 : 1) * (0.2f + Roll(6) * 0.2f), mid = 5 + Roll(7) * 6;
            // die Ringkachel so schieben, dass auf dem kleinen Ende ihr helles Holz liegt und nicht der dunkle Kern
            float du = (5.4f - (2 * x + thick) % 8) / 32, dv = (4 - (32 - 2 * y - thick) % 8) / 32;
            ModelBox Turned(ModelBox b) => b with { RotY = turn, Ox = x + thick / 2, Oz = 8 };
            l.Add(Turned(new(x, y, z0, x + thick, y + thick, mid, bark, end, Grain: 2, Du: du, Dv: dv)));
            l.Add(Turned(new(x + crook, y + 0.04f, mid - 0.3f, x + crook + thick, y + thick - 0.04f, z1, bark, end, Grain: 2, Du: du - crook / 16, Dv: dv)));
            if (k % 3 != 2) continue; // Astansatz an der Seite
            float side = Roll(8) < 0.5f ? x - 0.45f : x + thick - 0.05f, at = 3 + Roll(9) * 9;
            l.Add(Turned(new(side, y + 0.3f, at, side + 0.5f, y + thick - 0.2f, at + 0.8f, bark, end, Grain: 2, Du: du, Dv: dv)));
        }
        return FurnitureTurn(id - JoineryIds.StickLayer, l);
    }

    /// <summary>Angespitzte Pfähle: vier Stämmchen schräg nach vorn oben, auf einem Riegel, mit frisch zugehauenen hellen Spitzen.</summary>
    internal static IReadOnlyList<ModelBox> Stakes(ushort id)
    {
        const int bark = Shelves.TileBark, cut = Shelves.TileRoughEnd, cord = Shelves.TileCord;
        int fresh = PackTile(JoineryPack.TileFreshWood);
        var l = new List<ModelBox>
        {
            Timber(0, 0.2f, 11.6f, 16, 2.4f, 14, bark, cut, 0, 1),   // Querholz am Boden
            Timber(0, 5.2f, 6.4f, 16, 6.9f, 8.1f, bark, cut, 0, 2),  // Riegel unter den Pfählen
        };
        foreach (float x in (float[])[1.4f, 13.4f]) // Böcke, die den Riegel tragen
            l.Add(Timber(x, 0, 6.6f, x + 1.3f, 5.3f, 7.9f, bark, cut, 1, (int)x));
        for (int k = 0; k < 4; k++)
        {
            float x = 2 + k * 4, lift = k % 2 == 0 ? 45 : 41, far = k % 2 == 0 ? 0 : 0.7f;
            ModelBox Lean(ModelBox b) => b with { RotX = lift, Ox = x, Oy = 3.2f, Oz = 14 };
            l.Add(Lean(Timber(x - 1.15f, 2.05f, 14 - 11.8f - far, x + 1.15f, 4.35f, 14 + 1.2f, bark, cut, 2, k)));
            // die Spitze in vier Stufen, mit dem Beil zugehauen
            float from = 11.8f + far;
            foreach (var (half, length) in ((float, float)[])[(0.95f, 1.6f), (0.68f, 1.4f), (0.42f, 1.2f), (0.18f, 1.0f)])
            {
                l.Add(Lean(new(x - half, 3.2f - half, 14 - from - length, x + half, 3.2f + half, 14 - from, fresh, -1, Grain: 2)));
                from += length;
            }
            foreach (float side in (float[])[-0.95f, 0.35f]) // zwei Windungen Schnur um den Riegel
                l.Add(Timber(x + side, 5.05f, 6.25f, x + side + 0.6f, 7.05f, 8.25f, cord, -1, 0) with { Du = 0.1f * k });
        }
        return FurnitureTurn(id - JoineryIds.Stakes, l);
    }

    internal static IReadOnlyList<ModelBox> TallCase(ushort id) => FurnitureTurn(Shelves.Facing(id), TallCaseForm());

    /// <summary>
    /// Hohe Vitrine: gestufter Sockel, roter Stoff mit einer Stufe hinten, vier Messingsäulen mit Scheiben dazwischen und obenauf ein Kranz aus
    /// Holz, durch dessen Glas man von oben hineinsieht.
    /// </summary>
    private static List<ModelBox> TallCaseForm()
    {
        const int wood = Shelves.TilePlank, dark = Shelves.TileDark, end = Shelves.TileEnd, brass = Shelves.TileBrass, cloth = Shelves.TileCloth;
        int glass = Glazing.Tile(Glazing.TileClear);
        var l = new List<ModelBox>
        {
            Timber(0.4f, 0, 0.4f, 15.6f, 0.8f, 15.6f, dark, end, 0, 1),
            Timber(0.9f, 0.8f, 0.9f, 15.1f, 1.7f, 15.1f, wood, end, 0, 2),
            Timber(0.5f, 1.7f, 0.5f, 15.5f, 2.3f, 15.5f, dark, end, 0, 3),
            Timber(1.4f, 2.3f, 1.4f, 14.6f, Shelves.TallCloth, 14.6f, cloth, -1, 0),
            Timber(2.2f, Shelves.TallCloth, 2.2f, 13.8f, Shelves.TallStep, 7.4f, cloth, -1, 0, 1),
        };
        const float g0 = 0.8f, g1 = 15.2f, t = 0.55f, low = 2.3f, high = 14.9f, rail = 0.45f;
        foreach (float x in (float[])[g0, g1 - t])
            foreach (float z in (float[])[g0, g1 - t]) l.Add(Timber(x, low, z, x + t, high, z + t, brass, -1, 1));
        foreach (float z in (float[])[g0, g1 - t])
        {
            l.Add(Timber(g0 + t, low, z, g1 - t, low + rail, z + t, brass, -1, 0));
            l.Add(Timber(g0 + t, high - rail, z, g1 - t, high, z + t, brass, -1, 0));
            l.Add(new(g0 + t, low + rail, z + 0.18f, g1 - t, high - rail, z + 0.36f, glass, Hide: Hidden(SidesX | SidesY)));
        }
        foreach (float x in (float[])[g0, g1 - t])
        {
            l.Add(Timber(x, low, g0 + t, x + t, low + rail, g1 - t, brass, -1, 2));
            l.Add(Timber(x, high - rail, g0 + t, x + t, high, g1 - t, brass, -1, 2));
            l.Add(new(x + 0.18f, low + rail, g0 + t, x + 0.36f, high - rail, g1 - t, glass, Hide: Hidden(SidesY | SidesZ)));
        }
        // Kranz aus Holz mit Glas in der Mitte
        const float w = 1.5f;
        foreach (float z in (float[])[0.5f, 15.5f - w]) l.Add(Timber(0.5f, high, z, 15.5f, 16, z + w, dark, end, 0, (int)z));
        foreach (float x in (float[])[0.5f, 15.5f - w]) l.Add(Timber(x, high, 0.5f + w, x + w, 16, 15.5f - w, dark, -1, 2, (int)x + 2));
        l.Add(new(0.5f + w, high + 0.4f, 0.5f + w, 15.5f - w, high + 0.55f, 15.5f - w, glass, Hide: Hidden(SidesX | SidesZ)));
        return l;
    }
}
