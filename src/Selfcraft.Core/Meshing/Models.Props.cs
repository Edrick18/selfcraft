using Selfcraft.Core.World;

namespace Selfcraft.Core.Meshing;

/// <summary>
/// Alles bewegt sich, Teil 6: Öfen, Behälter und Kleinteile als Modelle statt als Kästen mit Kacheln. Maße in Pixeln (0–16) wie im
/// Block, mit den Kacheln, die die Blöcke schon hatten; das Feuer darin zeichnet der Feuer-Zeichner (<see cref="Flames"/>).
/// </summary>
public static partial class Models
{
    /// <summary>Höhe des Glutbetts der Esse (Pixel); dort liegen Glut und Werkstück.</summary>
    public const float ForgeBed = 10;

    /// <summary>Höhe, auf der der Docht der Öllampe endet (Pixel); dort sitzt die Flamme.</summary>
    public const float LampWick = 3.5f;

    private static IReadOnlyList<ModelBox>? PropBlock(ushort id)
    {
        var def = BlockRegistry.Get(id);
        int side = def.TileSide, top = def.TileTop;
        int wood = BlockRegistry.TileLogSide, end = BlockRegistry.TileLogTop;
        int iron = BlockRegistry.TileAnvilSide, ironTop = BlockRegistry.TileAnvilTop;
        switch (id)
        {
            // Öfen (Models.Ovens)
            case BlockIds.Forge or BlockIds.ForgeLit:
                return Forge(id == BlockIds.ForgeLit);
            case BlockIds.Bloomery or BlockIds.BloomeryLit:
                return Bloomery(id == BlockIds.BloomeryLit);
            case BlockIds.Smelter or BlockIds.SmelterLit:
                return Smelter(id == BlockIds.SmelterLit);
            case BlockIds.OilLamp:
                // Tonschale mit Griff und Docht; die Flamme sitzt auf dem Docht (Flames)
                return
                [
                    new(5.5f, 0, 5.5f, 10.5f, 1, 10.5f, side),
                    new(5, 1, 5, 11, 2.5f, 11, side), // oben der Talg im Rand der Schale
                    new(10.5f, 1, 7.2f, 12.5f, 2.2f, 8.8f, side),                    // Griff
                    new(7.6f, 2.5f, 7.6f, 8.4f, LampWick, 8.4f, BlockRegistry.TileCharred),
                ];
            case BlockIds.Lever or BlockIds.LeverOn:
            {
                // Hebel: Steinsockel, Holzstange schräg nach Norden (aus) oder Süden (an), Knauf
                float tilt = id == BlockIds.LeverOn ? 30 : -30;
                return
                [
                    new(5, 0, 4, 11, 2, 12, BlockRegistry.TileStone),
                    new(6.5f, 2, 6.5f, 9.5f, 3, 9.5f, iron, ironTop),
                    new(7.3f, 2, 7.3f, 8.7f, 9, 8.7f, wood, end, RotX: tilt, Ox: 8, Oy: 2.5f, Oz: 8),
                    new(6.8f, 8.2f, 6.8f, 9.2f, 10, 9.2f, iron, ironTop, RotX: tilt, Ox: 8, Oy: 2.5f, Oz: 8),
                ];
            }
            case BlockIds.BloomeryChimney:
                return Chimney(cap: true); // ohne Nachbarn mit Krone, siehe OvenContext
            case BlockIds.Irrigator or BlockIds.IrrigatorWet:
                // Rieselrohr ohne Anschluss (als Gegenstand); in der Welt zeichnet es Connected mit seinen Rohren (Schritt 6, Teil 4)
                return Irrigator(id, 0);
        }
        return null;
    }
}
