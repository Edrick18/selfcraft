using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

// Bretter, Sägeblätter und Handsägen (Items/Boards.cs)
public static partial class Models
{
    /// <summary>So lang, hoch und dick ist ein einzelnes Brett in Pixeln (auch auf dem Haufen und auf dem Bock).</summary>
    public const float BoardLength = 14, BoardWidth = 4, BoardThick = 1;

    private static List<ModelBox>? BuildBoards(ushort id)
    {
        if (Boards.BlockOf(id) is not 0 and var planks)
        {
            // Die Kachel zeigt vier Bretter übereinander, jedes mit einem Stoß: Das Stück ist genau eines davon, vom Stoß bis zum nächsten
            int tile = BlockRegistry.Get(planks).TileSide;
            return [new ModelBox(1, 6, 7.5f, 15, 10, 8.5f, tile, Du: TextureAtlas.BoardJoint(tile, 2) / 32f, Dv: 0.125f)];
        }
        if (Boards.BladeMetal(id) is not { } metal) return null;
        var blade = StruckPiece(id)!;
        int face = ToolMaterials.SurfaceTile(metal), edge = ToolMaterials.EdgeTile(metal);
        return MfFit(StruckBody(blade, (_, y) => y == 0 ? (face, 0, 1) : (edge, 0.2f, 0.8f)), 13); // die Zähne nach unten
    }

    /// <summary>
    /// Das Blatt aufrecht: vorn (+X) die gerade Zahnreihe, der Rücken fällt in Stufen zur Spitze ab, unten die Angel für den Griff (ab <paramref name="bottom"/>).
    /// Kupfer hat grobe Zähne, jedes bessere Metall feinere; Bronze trägt eine Rippe auf dem Rücken, das Eisenblatt einen Dorn vorn an der Spitze.
    /// </summary>
    private static void SawBlade(List<ModelBox> list, Metal metal, int teeth, int seam, float bottom)
    {
        int face = ToolMaterials.SurfaceTile(metal), edge = ToolMaterials.EdgeTile(metal);
        var style = ToolMaterials.Get(metal).Style;
        float thick = style == ToolStyle.Hammered ? 0.4f : style == ToolStyle.Cast ? 0.35f : 0.28f;
        const float from = -4.5f, front = 2.2f, toothed = -2.9f; // am Griff ist ein Stück ohne Zähne
        float top = style switch { ToolStyle.Hammered => 8.5f, ToolStyle.Cast => 9.5f, _ => 10.5f };
        float heel = style switch { ToolStyle.Hammered => -1.4f, ToolStyle.Cast => -1.6f, ToolStyle.Forged => -1.7f, _ => -2.6f };
        void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => list.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile));

        B(-0.7f, bottom, -thick * 0.8f, 0.7f, from, thick * 0.8f, face); // Angel
        const int steps = 8;
        for (int i = 0; i < steps; i++)
        {
            float y0 = from + (top - from) * i / steps, y1 = from + (top - from) * (i + 1) / steps, back = heel + (0.6f - heel) * i / steps;
            B(back, y0, -thick, front - 0.5f, y1, thick, face);
            if (style == ToolStyle.Cast) B(back - 0.45f, y0, -0.6f, back + 0.25f, y1, 0.6f, edge);
        }
        // die Zahnreihe: ein heller Streifen, davor die Spitzen
        B(front - 0.5f, from, -thick * 0.9f, front, toothed, thick * 0.9f, face);
        list.AddRange(Keen(new(front - 0.5f, toothed, -thick * 0.9f, front, top, thick * 0.9f, teeth), edge, seam, 0));
        float pitch = style switch { ToolStyle.Hammered => 1.75f, ToolStyle.Cast => 1.4f, ToolStyle.Forged => 1.2f, _ => 1.0f };
        int count = (int)((top - toothed) / pitch);
        float half = pitch * 0.34f;
        for (int i = 0; i < count; i++)
        {
            // auf die Ecke gestellt; gedreht wird um den Ursprung, weil das ganze Werkzeug es auch wird (ModelBox.Spun)
            float y = toothed + (top - toothed) * (i + 0.5f) / count, cx = (front + y) * MathF.Sqrt(0.5f), cy = (y - front) * MathF.Sqrt(0.5f);
            list.Add(new ModelBox(cx - half, cy - half, -thick * 0.8f, cx + half, cy + half, thick * 0.8f, teeth, RotZ: 45));
        }
        if (style == ToolStyle.Forged) B(0.2f, top, -thick, 1.1f, top + 0.8f, thick, face); // Dorn an der Spitze
    }

    /// <summary>
    /// Die Handsäge aufrecht wie alle Werkzeuge, der Griff unten: Kupfer ist auf einen Stock geschnürt, Bronze sitzt mit zwei Nieten zwischen Holzbacken,
    /// Eisen steckt mit Zwinge in einem gebogenen Griff, die Stahlsäge hat einen geschlossenen Griff mit blanken Schrauben.
    /// </summary>
    private static List<ModelBox>? SawBody(ushort id, bool tempered)
    {
        if (Boards.SawMetal(id) is not { } metal) return null;
        int head = ToolMaterials.SurfaceTile(metal), edge = ToolMaterials.EdgeTile(metal), wood = BlockRegistry.TileToolWood;
        var list = new List<ModelBox>();
        void B(float x0, float y0, float z0, float x1, float y1, float z1, int tile) => list.Add(new ModelBox(x0, y0, z0, x1, y1, z1, tile));
        SawBlade(list, metal, tempered ? HardTile(metal, 2) : edge, tempered ? HardTile(metal, 3) : -1, -6);
        switch (ToolMaterials.Get(metal).Style)
        {
            case ToolStyle.Hammered: // ein Stock, das Blatt daran geschnürt
                B(-0.8f, -11.25f, -0.8f, 0.8f, -3.2f, 0.8f, wood);
                B(-1, -5.9f, -1, 1, -5.1f, 1, BlockRegistry.TileToolCord);
                B(-1, -4.5f, -1, 1, -3.7f, 1, BlockRegistry.TileToolCord);
                break;
            case ToolStyle.Cast: // zwei Backen, zwei Nieten
                B(-1, -10.25f, -0.85f, 1, -4, 0.85f, wood);
                B(-1.3f, -11.25f, -0.95f, 1.3f, -10.25f, 0.95f, wood);
                B(-0.35f, -5.4f, -1.05f, 0.35f, -4.7f, 1.05f, edge);
                B(-0.35f, -7.2f, -1.05f, 0.35f, -6.5f, 1.05f, edge);
                break;
            case ToolStyle.Forged: // Zwinge, der Griff biegt sich unten nach vorn
                B(-0.95f, -9.75f, -0.85f, 0.95f, -5.2f, 0.85f, wood);
                B(-0.8f, -11.25f, -0.8f, 1.7f, -9.75f, 0.8f, wood);
                B(1.7f, -10.75f, -0.7f, 2.5f, -9.25f, 0.7f, wood);
                B(-1.15f, -5.2f, -1.05f, 1.15f, -4.1f, 1.05f, head);
                break;
            default: // geschlossener Griff
                B(-0.9f, -10, -0.85f, 0.9f, -6, 0.85f, wood);
                B(-1.3f, -11.25f, -0.8f, 2.2f, -10, 0.8f, wood);
                B(2.2f, -10.3f, -0.7f, 3.1f, -5.6f, 0.7f, wood);
                B(-2.4f, -6, -0.75f, 2.6f, -3.8f, 0.75f, wood);
                B(-1.5f, -5.3f, -0.9f, -0.8f, -4.6f, 0.9f, edge);
                B(1, -5.3f, -0.9f, 1.7f, -4.6f, 0.9f, edge);
                break;
        }
        return list;
    }
}
