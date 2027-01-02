using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Geräte von Brettspiel, Kegelbahn und Schießstand. Steckt in Kennungen: nur hinten anfügen.</summary>
public enum GameBlock : byte
{
    Morris, Draughts, Chess, Backgammon, // wie TableKind
    Lane, PinDeck, BallRack, SetterShaft, SetterMotor, ScoreBoard, StrawTarget, WoodTarget, Catcher,
}

/// <summary>
/// Kennungen des Pakets Games (docs/BEREICHE.md: Blöcke 61196–61349, Gegenstände 25450–25599, Rezepte 57300–57499, Probe 12500–12549) und die Fragen an sie.
/// Jeder Block hat vier Richtungen: dorthin blickt, wer davorsteht. Sie stecken in Spielständen: nie umnummerieren.
/// </summary>
public static class GameIds
{
    public const ushort First = 61196, End = 61350, FirstItem = 25450, EndItem = 25600;
    public const int FirstRecipe = 57300, RecipeCount = 200, FirstProbe = 12500;

    public const int Blocks = (int)GameBlock.Catcher + 1;
    public const ushort LastBlock = First + Blocks * 4 - 1;

    /// <summary>Kegelkugel und Kegel.</summary>
    public const ushort Ball = FirstItem, Pin = FirstItem + 1, LastItem = Pin;

    /// <summary>Brett; Kegelstand und Kugelkasten (vier Kugeln); Tafel; Zielscheibe.</summary>
    public const ContainerKind BoardKind = (ContainerKind)113, BowlingKind = (ContainerKind)114, ScoreKind = (ContainerKind)115, TargetKind = (ContainerKind)116;

    public const int BallSlots = 4, TargetSlots = 24;

    public static bool Is(ushort id) => id is >= First and <= LastBlock;
    public static bool IsItem(ushort id) => id is >= FirstItem and < EndItem;

    public static GameBlock Of(ushort id) => (GameBlock)((id - First) / 4);
    public static int Facing(ushort id) => id - First & 3;
    public static ushort Make(GameBlock block, int facing = 0) => (ushort)(First + (int)block * 4 + (facing & 3));
    public static ushort ItemOf(ushort id) => Is(id) ? Make(Of(id)) : id;
    public static ushort FacingBase(ushort id) => Is(id) ? Make(Of(id)) : (ushort)0;

    private static bool Is(ushort id, GameBlock block) => Is(id) && Of(id) == block;

    public static bool IsBoard(ushort id) => Is(id) && Of(id) <= GameBlock.Backgammon;
    public static TableKind BoardOf(ushort id) => (TableKind)Of(id);
    public static bool IsLane(ushort id) => Is(id, GameBlock.Lane);
    public static bool IsDeck(ushort id) => Is(id, GameBlock.PinDeck);
    public static bool IsRack(ushort id) => Is(id, GameBlock.BallRack);
    public static bool IsCatcher(ushort id) => Is(id, GameBlock.Catcher);
    public static bool IsSetter(ushort id) => HasShaft(id) || IsPowered(id);
    public static bool IsScore(ushort id) => Is(id, GameBlock.ScoreBoard);
    public static bool IsTarget(ushort id) => Is(id) && Of(id) is GameBlock.StrawTarget or GameBlock.WoodTarget;
    public static bool IsStraw(ushort id) => Is(id, GameBlock.StrawTarget);

    public static ContainerKind KindOf(ushort id) => !Is(id) ? ContainerKind.None : Of(id) switch
    {
        <= GameBlock.Backgammon => BoardKind, GameBlock.PinDeck or GameBlock.BallRack => BowlingKind, GameBlock.ScoreBoard => ScoreKind,
        GameBlock.StrawTarget or GameBlock.WoodTarget => TargetKind, _ => ContainerKind.None,
    };

    public static bool IsKind(ContainerKind kind) => kind is BoardKind or BowlingKind or ScoreKind or TargetKind;

    public static int SlotsOf(ContainerKind kind) => kind switch { BowlingKind => BallSlots, TargetKind => TargetSlots, _ => 1 };

    // ---------------- Kraft ----------------

    public static bool HasShaft(ushort id) => Is(id, GameBlock.SetterShaft);

    /// <summary>Die Welle kommt von rechts, von vorn gesehen.</summary>
    public static int Ports(ushort id) => HasShaft(id) ? 1 << PowerNet.FacingDir(Facing(id) + 1 & 3) : 0;

    public static int Demand(ushort id) => HasShaft(id) ? 2 : 0;

    public static bool IsPowered(ushort id) => Is(id, GameBlock.SetterMotor);

    /// <summary>Schritt in die Richtung eines Blocks (0 = Norden, dann im Uhrzeigersinn).</summary>
    public static (int X, int Z) Step(int facing) => (facing & 3) switch { 0 => (0, -1), 1 => (1, 0), 2 => (0, 1), _ => (-1, 0) };
}
