using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content.Trade;

/// <summary>Die Kennungen des Handels (docs/BEREICHE.md: Gegenstände 20000–20199, Blöcke 15000–15199). Sie stehen in Spielständen, nie verschieben.</summary>
public static class TradeIds
{
    public const ushort Coin = ItemIds.SecondRowFrom + 10; // davor legt ContentPackTests seine Probedinge hin
    public const ushort TreasureSketch = Coin + 1;

    public const ushort Counter = BlockIds.ContentFrom;
    public const ushort Crate = Counter + 1;
    public const ushort Canvas = Counter + 2, CanvasRed = Canvas + 1, CanvasBlue = Canvas + 2, CanvasGreen = Canvas + 3;
}
