using Selfcraft.Core.Math;

namespace Selfcraft.Core.World;

/// <summary>
/// Industrie, Gruppe „Lorenbahn“: Gleis, Weiche, Haltegleis und Prellbock. Kennungen ab <see cref="BlockIds.RailsFrom"/>. Wie ein Fahrzeug
/// darauf fährt, rechnet <see cref="Track"/>.
/// </summary>
public static partial class Rails
{
    // ---------------- Kennungen ----------------

    /// <summary>Gleis: 0 längs Z, 1 längs X, 2–5 Steigung hinauf nach Norden, Osten, Süden, Westen, 6–9 Bogen von Richtung n nach n + 1.</summary>
    public const ushort Rail = BlockIds.RailsFrom;

    /// <summary>Weiche: Richtung der Spitze (dort kommt man an und kann wählen) + 4 × Abzweig rechts + 8 × auf Abzweig gestellt.</summary>
    public const ushort Switch = BlockIds.RailsFrom + 16;

    /// <summary>Haltegleis: 0 längs Z, 1 längs X.</summary>
    public const ushort Halt = BlockIds.RailsFrom + 32;

    /// <summary>Prellbock: Richtung, aus der man hineinfährt; das Gleis endet in der Mitte des Blocks.</summary>
    public const ushort Buffer = BlockIds.RailsFrom + 36;
    // ab 40 frei

    public const int RailStates = 10, SwitchStates = 16, HaltStates = 2, BufferStates = 4;

    public static bool IsRail(ushort id) => id >= Rail && id < Rail + RailStates;
    public static bool IsSwitch(ushort id) => id >= Switch && id < Switch + SwitchStates;
    public static bool IsHalt(ushort id) => id >= Halt && id < Halt + HaltStates;
    public static bool IsBuffer(ushort id) => id >= Buffer && id < Buffer + BufferStates;

    /// <summary>Fährt darauf ein Fahrzeug?</summary>
    public static bool Is(ushort id) => IsRail(id) || IsSwitch(id) || IsHalt(id) || IsBuffer(id);

    public static readonly ModernKind[] Kinds =
    [
        new(Rail, "rail", "Gleis") { Extra = RailStates, Solid = false, Interactable = false, Hardness = 0.7f, Material = BlockMaterial.None, Tune = Grounded, Box = LowOrSlope },
        new(Switch, "rail_switch", "Weiche") { Extra = SwitchStates, Solid = false, Hardness = 0.7f, Material = BlockMaterial.None, Tune = Grounded, Box = Low },
        new(Halt, "rail_halt", "Haltegleis") { Extra = HaltStates, Solid = false, Interactable = false, Hardness = 0.7f, Material = BlockMaterial.None, Tune = Grounded, Box = Low },
        new(Buffer, "rail_buffer", "Prellbock") { Extra = BufferStates, Interactable = false, Hardness = 1.2f, Material = BlockMaterial.None, Tune = Grounded },
    ];

    private static (byte, byte, byte, byte, byte, byte) Low(int state) => (0, 0, 0, 16, 3, 16);
    private static (byte, byte, byte, byte, byte, byte) LowOrSlope(int state) => state is >= 2 and < 6 ? ((byte)0, (byte)0, (byte)0, (byte)16, (byte)16, (byte)16) : Low(state);

    /// <summary>Alles liegt auf festem Boden; fällt er weg, fällt es herunter.</summary>
    private static BlockDef Grounded(BlockDef d, int state) => d with { NeedsSupport = true };

    /// <summary>Oberfläche der Gruppe (0–63).</summary>
    internal static int Tile(int k) => Modern.Tile(ModernGroup.Rails, k);

    /// <summary>Kacheln der Gleise (0–31; ab 32 gehören sie den Fahrzeugen).</summary>
    public const int TileBallast = 0, TileSleeper = 1, TileSleeperEnd = 2, TileRunning = 3, TileRust = 4, TileSpike = 5, TileRubble = 6, TileBeam = 7, TileBeamEnd = 8,
        TileStrap = 9, TilePlank = 10, TileBoard = 11, TileWhite = 12, TileRed = 13, TileWeight = 14, TileBright = 15;

    /// <summary>Zustand beim Anschauen, leer, wenn es nichts zu sagen gibt.</summary>
    public static string Info(IBlockAccess world, BlockPos pos, ushort id) =>
        !IsSwitch(id) ? "" : Track.SwitchOf(id) is { Set: true } s ? s.Branch == (s.Tip + 3 & 3) ? "Nach rechts" : "Nach links" : "Geradeaus";
}
