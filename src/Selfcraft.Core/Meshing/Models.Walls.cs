using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>Körper der Stoffe für Auflagen (<see cref="OverlayItems"/>): in der Hand, im Fach und am Boden.</summary>
public static partial class Models
{
    /// <summary>Form eines Stoffs in Pixeln von der Blockecke, null für alles andere.</summary>
    public static IReadOnlyList<ModelBox>? WallStuffForm(ushort id)
    {
        if (!OverlayItems.Is(id)) return null;
        int t = OverlayItems.IconTile(id), stone = BlockRegistry.TileStone;
        ModelBox Turned(float x0, float y0, float z0, float x1, float y1, float z1, int tile, float yaw, float rx = 0, float rz = 0) =>
            new(x0, y0, z0, x1, y1, z1, tile, RotX: rx, RotY: yaw, RotZ: rz, Ox: (x0 + x1) / 2, Oy: (y0 + y1) / 2, Oz: (z0 + z1) / 2);
        // Häufchen aus gegeneinander gedrehten Lagen, damit kein Würfelstapel daraus wird
        List<ModelBox> Heap(float wide, float high) =>
        [
            Turned(8 - wide, 0, 8 - wide * 0.8f, 8 + wide, high * 0.34f, 8 + wide * 0.8f, t, 12),
            Turned(8 - wide * 0.78f, 0.05f, 8 - wide * 0.98f, 8 + wide * 0.78f, high * 0.3f, 8 + wide * 0.98f, t, -24),
            Turned(8 - wide * 0.7f, high * 0.2f, 8 - wide * 0.62f, 8 + wide * 0.66f, high * 0.66f, 8 + wide * 0.6f, t, 33),
            Turned(8 - wide * 0.36f, high * 0.5f, 8 - wide * 0.4f, 8 + wide * 0.4f, high, 8 + wide * 0.34f, t, -8),
        ];
        switch (id)
        {
            case OverlayItems.Moss:
            {
                var l = Heap(4.8f, 3.6f);
                foreach (var (x, z, h) in ((float, float, float)[])[(5, 6, 3.2f), (10.4f, 5.6f, 3), (6, 10.6f, 3), (9.6f, 9.8f, 4.1f), (7.6f, 7.4f, 4.6f)]) l.Add(Turned(x - 0.5f, 1, z - 0.5f, x + 0.5f, h, z + 0.5f, t, x * 17));
                return l;
            }
            case OverlayItems.Lichen: // auf einem abgeplatzten Stück Fels
                return
                [
                    Turned(3.6f, 0, 4.6f, 12.2f, 1.7f, 11.4f, stone, 14),
                    Turned(4.2f, 1.6f, 5, 8.6f, 2.3f, 9.8f, t, 30), Turned(7.6f, 1.6f, 6.6f, 11.6f, 2.15f, 11, t, -12), Turned(8, 1.65f, 5, 10.8f, 2.05f, 7.4f, t, 40),
                ];
            case OverlayItems.Mold:
                return [.. Heap(4, 2.2f), Turned(3.8f, 0, 9.4f, 6, 1.5f, 11.6f, t, 40), Turned(10.2f, 0, 4.4f, 12.6f, 1.3f, 6.6f, t, 20)];
            case OverlayItems.DeadFungi: // drei Konsolen übereinander an einem Stück Rinde
                return
                [
                    Turned(6.4f, 0.6f, 9, 9.8f, 10.6f, 10.6f, BlockRegistry.Get(BlockIds.Log).TileSide, 0),
                    Turned(4.2f, 2, 5, 11.4f, 3.3f, 9.6f, t, 0), Turned(5.2f, 1.4f, 6.2f, 10.4f, 2.1f, 9.6f, t, 0),
                    Turned(5.4f, 5.2f, 5.8f, 12, 6.4f, 9.6f, t, 0), Turned(6.4f, 4.6f, 7, 11, 5.3f, 9.6f, t, 0),
                    Turned(4.8f, 8.2f, 6.4f, 9.8f, 9.3f, 9.6f, t, 0),
                ];
            case OverlayItems.Barnacles:
            {
                List<ModelBox> l = [Turned(3.8f, 0, 4.4f, 12, 1.8f, 11.8f, stone, 10)];
                foreach (var (x, z, r, h) in ((float, float, float, float)[])[(6, 6.6f, 1.7f, 2.6f), (9.8f, 6.4f, 1.4f, 2), (7.4f, 10, 1.5f, 2.2f), (10.4f, 9.6f, 1.2f, 1.6f), (5, 9.2f, 0.9f, 1.2f)])
                {
                    l.Add(Turned(x - r, 1.7f, z - r, x + r, 1.8f + h * 0.55f, z + r, t, x * 23));
                    l.Add(Turned(x - r * 0.72f, 1.8f + h * 0.5f, z - r * 0.72f, x + r * 0.72f, 1.8f + h, z + r * 0.72f, t, x * 23 + 20));
                    l.Add(Turned(x - r * 0.34f, 1.8f + h * 0.9f, z - r * 0.34f, x + r * 0.34f, 1.86f + h, z + r * 0.34f, BlockRegistry.Get(BlockIds.Basalt).TileSide, x * 23 + 20));
                }
                return l;
            }
            case OverlayItems.Pebbles:
                return
                [
                    Turned(4, 0, 4.6f, 7.4f, 2, 7.2f, t, 25), Turned(8.2f, 0, 3.8f, 11.8f, 2.4f, 6.8f, stone, -20), Turned(9.4f, 0, 8, 12.4f, 1.8f, 10.4f, t, 50),
                    Turned(4.4f, 0, 8.4f, 8, 2.2f, 11.4f, stone, 8), Turned(6.6f, 1.9f, 6.2f, 9.6f, 3.7f, 8.8f, t, 38), Turned(8.4f, 0, 11, 10.2f, 1.2f, 12.4f, t, 15),
                ];
            case OverlayItems.PaperScraps:
                return
                [
                    Turned(3.4f, 0.1f, 4.2f, 9.2f, 0.45f, 11.4f, t, 18), Turned(7.6f, 0.6f, 5.6f, 12.4f, 0.95f, 10.6f, t, -28, rz: 6), Turned(5.4f, 1.3f, 5, 9.4f, 1.65f, 8.6f, t, 52, rx: -7),
                ];
            case OverlayItems.ChalkPiece:
                return [Turned(3.4f, 0, 6.6f, 11.6f, 2.8f, 9.4f, t, 28), Turned(11, 0.4f, 7.5f, 12.6f, 2.4f, 9.4f, t, 28) with { Ox = 7.5f, Oy = 1.4f, Oz = 8 }];
            case OverlayItems.TrackStamp: // liegt auf der Seite, die Tatze schaut nach vorn
                return
                [
                    new(3.6f, 0, 9.4f, 12.4f, 8.8f, 12, BlockRegistry.TilePlanks, EndTile: -1),
                    new(3.6f, 0, 12, 12.4f, 8.8f, 12.6f, t, Zoom: 16f / 8.8f, Du: -3.6f / 8.8f, Dv: -7.2f / 8.8f),
                    new(6.8f, 3.2f, 4.4f, 9.2f, 5.6f, 9.4f, BlockRegistry.TilePlanks), new(6.2f, 2.6f, 2.8f, 9.8f, 6.2f, 4.6f, BlockRegistry.TilePlanks),
                ];
            case OverlayItems.Grime: return Heap(4.4f, 3);
            case OverlayItems.Soil:
                return [.. Heap(4.2f, 3.4f), Turned(3, 0, 9.6f, 4.8f, 1.5f, 11.2f, t, 30), Turned(11, 0, 4, 12.8f, 1.3f, 5.6f, t, 15), Turned(10.4f, 0, 10.8f, 11.6f, 1, 12, t, 50)];
            case OverlayItems.Dust: return Heap(5, 1.9f);
            case OverlayItems.Rust:
                return
                [
                    Turned(3.6f, 0, 5, 8.2f, 0.8f, 9.4f, t, 20), Turned(7.4f, 0.5f, 4.4f, 12, 1.2f, 8.2f, t, -24, rx: 7), Turned(6, 0.7f, 7.4f, 10.6f, 1.5f, 11.4f, t, 41, rz: -6),
                    Turned(4.4f, 0, 10, 6.8f, 0.7f, 12, t, 5), Turned(10.6f, 0, 9.4f, 12.6f, 0.6f, 11.4f, t, 33),
                ];
            default: // Putzbrocken: drei Scherben mit der Rückseite aus grobem Mörtel
                return
                [
                    Turned(3.4f, 0, 4.4f, 9.4f, 1.9f, 9, t, 16), Turned(8.4f, 0, 7.4f, 12.8f, 1.7f, 12, t, -32), Turned(5.4f, 1.8f, 6, 10, 3.6f, 10, t, 40, rx: 6), Turned(4, 0, 10, 6.6f, 1.4f, 12.2f, t, 55),
                ];
        }
    }
}
