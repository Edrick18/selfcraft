using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

public static partial class BlockIds
{
    /// <summary>Eisschollen: frisch gebrochen oder schon zusammengefroren, dazu blank oder verschneit (<see cref="IceFloes.Make"/>).</summary>
    public const ushort IceFloe = HarborFrom + 32, IceFloeEnd = IceFloe + 4;
}

/// <summary>
/// Eis brechen (<see cref="BoatDef.BreaksIce"/>) und die Schollen in der Rinne dahinter. Eine Scholle ist zugleich stehendes Wasser: Man
/// schwimmt darin, es fließt, Fische leben darunter, und jedes Boot kommt hindurch. Bei Frost wächst die Rinne wieder zu, bei Tauwetter
/// bleibt Wasser übrig (<c>GameServer.Seasons.cs</c>). Was bricht, entscheidet für Fahrer und Server <see cref="Breaks"/>. Alle Zahlen vorläufig.
/// </summary>
public static class IceFloes
{
    public static readonly ModernKind[] Kinds =
    [
        new(BlockIds.IceFloe, "ice_floes", "Eisschollen")
        {
            Extra = BlockIds.IceFloeEnd - BlockIds.IceFloe, Render = RenderKind.Liquid, Solid = false, Hardness = 0.8f, Interactable = false, Tile = TileFloe,
            // Dazwischen steht Wasser: Fläche, Licht und Eimer wie dort
            Tune = (d, _) => d with { Drop = BlockIds.Air, TileTop = BlockRegistry.TileWater, TileBottom = BlockRegistry.TileWater, TileSide = BlockRegistry.TileWater, LightOpacity = BlockDef.WaterOpacity },
        },
    ];

    // ---------------- Kacheln (ab der ersten der Gruppe Hafen) ----------------

    /// <summary>Oberseite blank, Bruchkante, verschneite Oberseite, dünnes neues Eis zwischen den Schollen.</summary>
    public const int TileFloe = 14, TileEdge = 15, TileSnow = 16, TileSkin = 17;

    // ---------------- Zustände ----------------

    private const int Snow = 1, Knit = 2;

    public static bool Is(ushort id) => id >= BlockIds.IceFloe && id < BlockIds.IceFloeEnd;

    public static ushort Make(bool snowy, bool knit = false) => (ushort)(BlockIds.IceFloe + (snowy ? Snow : 0) + (knit ? Knit : 0));

    public static bool IsSnowy(ushort id) => Is(id) && ((id - BlockIds.IceFloe) & Snow) != 0;

    /// <summary>Schon eine Nacht alt und zusammengefroren; nach der nächsten ist es wieder Eis.</summary>
    public static bool IsKnit(ushort id) => Is(id) && ((id - BlockIds.IceFloe) & Knit) != 0;

    /// <summary>
    /// Wie weit ist die Rinne nach <paramref name="days"/> Tagen Frost wieder zu? Erst wachsen die Schollen zusammen, danach ist es Eis
    /// (<paramref name="frozen"/>).
    /// </summary>
    public static ushort After(ushort id, int days, ushort frozen) =>
        days <= 0 ? id : days + (IsKnit(id) ? 1 : 0) >= 2 ? frozen : Make(IsSnowy(id), knit: true);

    // ---------------- Brechen ----------------

    /// <summary>So viel vom Reisetempo muss der Dampf hergeben, damit Eis nachgibt; darunter ist es eine Wand.</summary>
    public const double SteamFrom = 0.5;

    /// <summary>So schnell ist er im Eis unter vollem Dampf (Blöcke je Sekunde); daraus sind die Kräfte in <c>BoatBody.Ice.cs</c> bemessen.</summary>
    public const double BreakingPace = 3;

    /// <summary>
    /// Gibt dieses Eis unter einem Eisbrecher nach? Nur wo Wasser darunter ist, das die Schollen trägt (am Ufer liegt es auf dem Grund), und nur wo
    /// nichts darauf steht außer Schnee und dem, was aus dem Wasser wächst.
    /// </summary>
    public static bool Breaks(IBlockAccess world, int x, int y, int z) =>
        BlockIds.IsIce(world.GetBlock(x, y, z)) && BlockRegistry.IsLiquid(world.GetBlock(x, y - 1, z)) && IsBare(world.GetBlock(x, y + 1, z));

    private static bool IsBare(ushort above) =>
        SnowLayers.Is(above) || above is BlockIds.Air or BlockIds.WaterLily or BlockIds.WaterLilyBloom or BlockIds.Pondweed || BlockIds.IsReed(above) || Waterlife.IsAfloat(above);

    /// <summary>
    /// So viel mehr Widerstand haben Boote im Schollenfeld (Vielfaches des Rumpfs), je kleiner, desto mehr. Einem Eisbrecher machen sie nichts.
    /// </summary>
    public static double DragOf(BoatDef def) => def.BreaksIce ? 0 : System.Math.Clamp(FloeDrag * (1 - (def.HalfLength - 1) / 3), 0.1, FloeDrag);

    private const double FloeDrag = 0.8;
}
