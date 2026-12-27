namespace Selfcraft.Core.Items;

/// <summary>Wie man ein Werkstück bearbeitet: Taste F am Ton, am Stein, am Scheit und am Amboss öffnet dafür ein Menü mit Bildern.</summary>
public enum WorkMode
{
    ClayOne, ClayTwo, ClayThree, ClayCopy, ClayAuto,
    KnapHand, KnapAuto,
    SmithHit, SmithUpsetUp, SmithUpsetRight, SmithUpsetDown, SmithUpsetLeft, SmithSplit, SmithAuto,
}

/// <summary>Welche Modi es zu welcher Arbeit gibt und wie sie heißen. „Von selbst“ steht immer zuletzt.</summary>
public static class WorkModes
{
    public static readonly WorkMode[] Clay = [WorkMode.ClayOne, WorkMode.ClayTwo, WorkMode.ClayThree, WorkMode.ClayCopy, WorkMode.ClayAuto];
    public static readonly WorkMode[] Knapping = [WorkMode.KnapHand, WorkMode.KnapAuto];
    public static readonly WorkMode[] Smithing =
        [WorkMode.SmithHit, WorkMode.SmithUpsetUp, WorkMode.SmithUpsetRight, WorkMode.SmithUpsetDown, WorkMode.SmithUpsetLeft, WorkMode.SmithSplit, WorkMode.SmithAuto];

    public static bool IsAuto(WorkMode m) => m is WorkMode.ClayAuto or WorkMode.KnapAuto or WorkMode.SmithAuto;

    /// <summary>Breite des Pinsels beim Formen; „Schicht übernehmen“ hat keinen.</summary>
    public static int Brush(WorkMode m) => m switch { WorkMode.ClayOne => 1, WorkMode.ClayTwo => 2, WorkMode.ClayThree => 3, _ => 0 };

    public static SmithMode Smith(WorkMode m) => m switch
    {
        WorkMode.SmithHit => SmithMode.Hit,
        WorkMode.SmithSplit => SmithMode.Split,
        WorkMode.SmithAuto => SmithMode.Auto,
        _ => SmithMode.Upset,
    };

    /// <summary>Wohin Stauchen schiebt, in Vierteldrehungen vom Blick aus: 0 hoch (nach vorn), 1 rechts, 2 runter, 3 links.</summary>
    public static int UpsetTurn(WorkMode m) => m is >= WorkMode.SmithUpsetUp and <= WorkMode.SmithUpsetLeft ? m - WorkMode.SmithUpsetUp : 0;

    /// <summary>Der Menüpunkt zu dieser Hammerart (beim Stauchen mit seiner Richtung).</summary>
    public static WorkMode Of(SmithMode m, int upsetTurn = 0) => m switch
    {
        SmithMode.Hit => WorkMode.SmithHit,
        SmithMode.Upset => WorkMode.SmithUpsetUp + (upsetTurn & 3),
        SmithMode.Split => WorkMode.SmithSplit,
        _ => WorkMode.SmithAuto,
    };

    public static string Name(WorkMode m) => m switch
    {
        WorkMode.ClayOne => "1×1",
        WorkMode.ClayTwo => "2×2",
        WorkMode.ClayThree => "3×3",
        WorkMode.ClayCopy => "Schicht übernehmen",
        WorkMode.KnapHand => "Von Hand",
        WorkMode.SmithHit => "Schwerer Schlag",
        WorkMode.SmithUpsetUp => "Stauchen hoch",
        WorkMode.SmithUpsetRight => "Stauchen rechts",
        WorkMode.SmithUpsetDown => "Stauchen runter",
        WorkMode.SmithUpsetLeft => "Stauchen links",
        WorkMode.SmithSplit => "Trennen",
        _ => "Von selbst",
    };
}
