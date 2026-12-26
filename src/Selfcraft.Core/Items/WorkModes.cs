namespace Selfcraft.Core.Items;

/// <summary>Wie man ein Werkstück bearbeitet: Taste F am Ton, am Stein, am Scheit und am Amboss öffnet dafür ein Menü mit Bildern.</summary>
public enum WorkMode
{
    ClayOne, ClayTwo, ClayThree, ClayCopy, ClayAuto,
    KnapHand, KnapAuto,
    SmithHit, SmithUpset, SmithSplit, SmithAuto,
}

/// <summary>Welche Modi es zu welcher Arbeit gibt und wie sie heißen. „Von selbst“ steht immer zuletzt.</summary>
public static class WorkModes
{
    public static readonly WorkMode[] Clay = [WorkMode.ClayOne, WorkMode.ClayTwo, WorkMode.ClayThree, WorkMode.ClayCopy, WorkMode.ClayAuto];
    public static readonly WorkMode[] Knapping = [WorkMode.KnapHand, WorkMode.KnapAuto];
    public static readonly WorkMode[] Smithing = [WorkMode.SmithHit, WorkMode.SmithUpset, WorkMode.SmithSplit, WorkMode.SmithAuto];

    public static bool IsAuto(WorkMode m) => m is WorkMode.ClayAuto or WorkMode.KnapAuto or WorkMode.SmithAuto;

    /// <summary>Breite des Pinsels beim Formen; „Schicht übernehmen“ hat keinen.</summary>
    public static int Brush(WorkMode m) => m switch { WorkMode.ClayOne => 1, WorkMode.ClayTwo => 2, WorkMode.ClayThree => 3, _ => 0 };

    public static SmithMode Smith(WorkMode m) => (SmithMode)(m - WorkMode.SmithHit);

    public static WorkMode Of(SmithMode m) => WorkMode.SmithHit + (int)m;

    public static string Name(WorkMode m) => m switch
    {
        WorkMode.ClayOne => "1×1",
        WorkMode.ClayTwo => "2×2",
        WorkMode.ClayThree => "3×3",
        WorkMode.ClayCopy => "Schicht übernehmen",
        WorkMode.KnapHand => "Von Hand",
        WorkMode.SmithHit => "Schlagen",
        WorkMode.SmithUpset => "Stauchen",
        WorkMode.SmithSplit => "Trennen",
        _ => "Von selbst",
    };
}
