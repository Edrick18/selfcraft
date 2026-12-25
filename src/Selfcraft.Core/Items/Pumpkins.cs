using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

/// <summary>
/// Kürbis wie in Vintage Story 1.22 (PumpkinCropBehavior, BlockEntityPumpkinVine): Ab Stufe <see cref="VineFromStage"/> treibt die
/// Mutterpflanze bei jedem Wachstumsschritt eine Ranke auf eine freie Seite (die Menge aus „invexp 2 ± 3“ ist nie unter 1, also immer);
/// ihre letzte Stufe erreicht sie erst, wenn alle Ranken daneben verwelkt sind. Eine Ranke wächst alle <see cref="VineHours"/>
/// Spielstunden: jung, wachsend (treibt mit 50 % eine neue Ranke, bevorzugt geradeaus), ausgewachsen (blüht einmal mit 50 %).
/// Blühend setzt sie je Schritt einen Kürbis auf eine freie Seite, höchstens <see cref="MaxFruitTries"/> Mal, und verblüht mit 50 %.
/// Nach <see cref="WitherAfter"/> Schritten verwelkt sie. Ein Kürbis wächst in drei Schritten zu je <see cref="FruitHours"/> Stunden.
/// Ranken ohne Mutterpflanze oder Mutterranke sterben ab.
/// </summary>
public static class Pumpkins
{
    public const int VineFromStage = 3;
    public const double VineHours = 12, VineStage2ExtraHours = 6, FruitHours = 12;
    public const double BloomChance = 0.5, DebloomChance = 0.5, NewVineChance = 0.5, PreferredDirChance = 0.75;
    public const int MaxFruitTries = 3, WitherAfter = 6;

    public const ushort VineYoung = BlockIds.PumpkinVine0, VineBlooming = BlockIds.PumpkinVine0 + 3, VineWithered = BlockIds.PumpkinVine0 + 4;
    public const ushort FruitRipe = BlockIds.PumpkinFruit0 + 3;

    public static bool IsVine(ushort id) => id >= BlockIds.PumpkinVine0 && id <= VineWithered;
    public static bool IsFruit(ushort id) => id >= BlockIds.PumpkinFruit0 && id <= FruitRipe;

    /// <summary>Stufe einer Ranke wie in Vintage Story: 1 jung, 2 wachsend, 3 ausgewachsen (auch blühend), 4 verwelkt.</summary>
    public static int VineStage(ushort id) => id == VineBlooming ? 3 : id == VineWithered ? 4 : id - BlockIds.PumpkinVine0 + 1;

    /// <summary>Block einer Rankenstufe (1–4), nicht blühend.</summary>
    public static ushort VineBlock(int stage) => stage >= 4 ? VineWithered : (ushort)(BlockIds.PumpkinVine0 + stage - 1);

    /// <summary>Waagerechte Richtungen in der Reihenfolge von Vintage Story (Nord, Ost, Süd, West).</summary>
    public static readonly (int X, int Z)[] Sides = [(0, -1), (1, 0), (0, 1), (-1, 0)];
}
