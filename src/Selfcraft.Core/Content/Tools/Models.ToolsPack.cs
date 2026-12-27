using Selfcraft.Core.Content;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Die Körper des Pakets Tools: Schere, Schraubenschlüssel, Grunzstock, Schleifstein, Lot und Winkel, das Schleifrad.</summary>
public static partial class Models
{
    private static int ToolsTile(int index) => ContentPacks.Of(ContentId.Tools).FirstTile + index;

    /// <summary>
    /// Werkzeuge mit Stiel (aufrecht um die Mitte wie die übrigen, die Faust bei <see cref="ToolGrip"/>): Schere, Schraubenschlüssel und
    /// Grunzstock; null für alles andere. Die Metalle haben ihre Flächen und Kanten wie ihre Werkzeuge.
    /// </summary>
    private static List<ModelBox>? PackTool(ushort id, bool tempered = false)
    {
        var list = new List<ModelBox>();
        void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => list.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile));
        // Eine Schneide: angelassen vorn strohgelb mit blassblauem Saum, zum Körper hin blank (Keen, Models.Quench.cs: side sagt, wo der Körper liegt)
        void Cut(float x0, float y0, float z0, float x1, float y1, float z1, int tile, int side)
        {
            var box = new ModelBox(x0, y0, z0, x1, y1, z1, tile);
            if (!tempered) { list.Add(box); return; }
            var metal = ToolItems.MetalOfTool(id);
            list.AddRange(Keen(box with { Tile = HardTile(metal, 2) }, tile, HardTile(metal, 3), side));
        }
        if (ToolItems.IsShears(id))
        {
            var m = ToolItems.MetalOfTool(id);
            int body = ToolMaterials.SurfaceTile(m), edge = ToolMaterials.EdgeTile(m);
            // zwei Blätter oben, die Schneiden innen, die Spitzen schmaler
            B(-1.9f, 0, -0.45f, -0.8f, 7.5f, 0.05f, body);
            Cut(-0.8f, 0, -0.4f, -0.2f, 8, 0, edge, 0);
            Cut(-1.3f, 7.5f, -0.4f, -0.8f, 9.5f, 0, body, 3);
            B(0.8f, 0, -0.05f, 1.9f, 7.5f, 0.45f, body);
            Cut(0.2f, 0, 0, 0.8f, 8, 0.4f, edge, 1);
            Cut(0.8f, 7.5f, 0, 1.3f, 9.5f, 0.4f, body, 3);
            B(-0.9f, -1.2f, -0.65f, 0.9f, 0.4f, 0.65f, edge); // Niet
            foreach (int side in (int[])[-1, 1])
            {
                float z0 = side > 0 ? -0.45f : 0.05f, z1 = z0 + 0.45f;
                void S(float x0, float y0, float x1, float y1) => B(side > 0 ? x0 : -x1, y0, z0, side > 0 ? x1 : -x0, y1, z1, body);
                S(0.2f, -3, 1.4f, -1);
                S(1, -4.6f, 2.4f, -2.8f);
                S(0.7f, -5.6f, 3.6f, -4.4f);   // Öse oben
                S(0.7f, -9.8f, 3.6f, -8.6f);   // Öse unten
                S(0.7f, -8.6f, 1.7f, -5.6f);
                S(2.6f, -8.6f, 3.6f, -5.6f);
            }
            return list;
        }
        if (ToolItems.IsWrench(id))
        {
            var m = ToolItems.MetalOfTool(id);
            int body = ToolMaterials.SurfaceTile(m), edge = ToolMaterials.EdgeTile(m);
            B(-0.75f, -10.5f, -0.6f, 0.75f, 4, 0.6f, body);      // Stiel
            B(-1.2f, -11.5f, -0.75f, 1.2f, -10.5f, 0.75f, edge); // Endknauf
            B(-1.1f, -8.5f, -0.75f, 1.1f, -5.5f, 0.75f, BlockRegistry.TileToolLeather);
            B(-2.5f, 4, -0.7f, 2.5f, 5.8f, 0.7f, body);          // Maulgrund
            Cut(-2.5f, 5.8f, -0.7f, -1, 9, 0.7f, body, 3);       // Backen
            Cut(1, 5.8f, -0.7f, 2.5f, 9, 0.7f, body, 3);
            Cut(-1, 5.8f, -0.55f, -0.65f, 8.6f, 0.55f, edge, 3); // Spannflächen
            Cut(0.65f, 5.8f, -0.55f, 1, 8.6f, 0.55f, edge, 3);
            return list;
        }
        if (id == ToolItems.WormGrunter)
        {
            int wood = ToolsTile(ToolsPack.TileGrunter), dark = ToolsTile(ToolsPack.TileNotch);
            B(-1, -11, -1, 1, -1, 1, wood);       // Stab
            B(-0.75f, -1, -0.75f, 0.75f, -0.2f, 0.75f, dark); // Kerben
            B(-1, -0.2f, -1, 1, 1.2f, 1, wood);
            B(-0.75f, 1.2f, -0.75f, 0.75f, 2, 0.75f, dark);
            B(-1, 2, -1, 1, 3.4f, 1, wood);
            B(-0.75f, 3.4f, -0.75f, 0.75f, 4.2f, 0.75f, dark);
            B(-1, 4.2f, -1, 1, 6, 1, wood);
            B(-1.6f, 6, -1.6f, 1.6f, 8.5f, 1.6f, wood);       // dicker Kopf zum Reiben
            return list;
        }
        return null;
    }

    /// <summary>Metall von Schere und Schraubenschlüssel, für die Farben des Härtens (<see cref="Tool(ushort, byte)"/>).</summary>
    private static Metal? PackToolMetal(ushort id) => ToolItems.IsShears(id) || ToolItems.IsWrench(id) ? ToolItems.MetalOfTool(id) : null;

    /// <summary>Gegenstände ohne Stiel (0 bis 16): Schleifstein, Lot und Winkel.</summary>
    internal static IReadOnlyList<ModelBox>? ToolsItemForm(ushort id)
    {
        var list = new List<ModelBox>();
        void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => list.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile));
        if (id == ToolItems.Grindstone)
        {
            int rim = ToolsTile(ToolsPack.TileStone), face = ToolsTile(ToolsPack.TileStoneFace);
            B(4.5f, 0, 6, 11.5f, 13, 10, rim);
            B(1.5f, 3, 6, 14.5f, 10, 10, rim);
            B(3, 1.5f, 6, 13, 11.5f, 10, rim);
            B(4, 2.5f, 5.8f, 12, 10.5f, 6, face);
            B(4, 2.5f, 10, 12, 10.5f, 10.2f, face);
            B(7, 5.5f, 5.7f, 9, 7.5f, 10.3f, ToolsTile(ToolsPack.TileNotch)); // Achsloch
            return list;
        }
        if (id == ToolItems.PlumbAndSquare)
        {
            int wood = ToolsTile(ToolsPack.TileSquare), cord = BlockRegistry.TileCordage, stone = ToolsTile(ToolsPack.TileStone);
            B(2, 0, 7, 14.5f, 2, 9, wood);      // liegender Schenkel
            B(2, 2, 7, 4, 15, 9, wood);         // stehender Schenkel
            B(4, 2, 7.6f, 5.2f, 3.2f, 8.4f, wood);
            B(4, 13.8f, 7.75f, 10.2f, 14.4f, 8.25f, cord); // Schnur vom Holz
            B(9.6f, 6, 7.75f, 10.2f, 14, 8.25f, cord);
            B(8.6f, 3, 6.8f, 11.2f, 6, 9.2f, stone);       // Lot
            return list;
        }
        return null;
    }

    /// <summary>Der feste Teil des Schleifrads: Gestell mit Trog, je Achse.</summary>
    internal static IReadOnlyList<ModelBox> WheelFrame(int axis)
    {
        int wood = BlockRegistry.TilePlanks, dark = ToolsTile(ToolsPack.TileNotch);
        var list = new List<ModelBox>();
        // für die Achse entlang X gebaut: Böcke links und rechts, darunter ein Trog mit Wasser
        void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile)
        {
            if (axis == 0) list.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile));
            else list.Add(new ModelBox(z0, y0, x0, z1, y1, x1, tile));
        }
        foreach (float x in (float[])[1, 13])
        {
            B(x, 0, 2.5f, x + 2, 2, 13.5f, wood);   // Schwelle
            B(x, 2, 6, x + 2, 9.5f, 10, wood);      // Pfosten mit dem Lager
        }
        B(3, 0, 2.5f, 13, 1.2f, 13.5f, wood);       // Boden des Trogs
        B(3, 1.2f, 2.5f, 13, 3, 3.5f, wood);
        B(3, 1.2f, 12.5f, 13, 3, 13.5f, wood);
        B(3, 1.2f, 3.5f, 13, 1.8f, 12.5f, dark);
        return list;
    }

    /// <summary>Scheibe und Welle, die sich drehen (um die Blockmitte, um die lokale Z-Achse gebaut).</summary>
    private static IReadOnlyList<SpinPart> GrindSpin(int axis)
    {
        int rim = ToolsTile(ToolsPack.TileStone), face = ToolsTile(ToolsPack.TileStoneFace);
        var list = new List<ModelBox>();
        TransDisc(list, 5.8f, -2.2f, 2.2f, face, rim);
        list.Add(TransCore(-8, 8));
        list.Add(new ModelBox(-1.4f, -1.4f, -3, 1.4f, 1.4f, 3, BlockRegistry.TileTransIron));
        return [new SpinPart(list, axis == 0 ? 0 : 4)];
    }
}
