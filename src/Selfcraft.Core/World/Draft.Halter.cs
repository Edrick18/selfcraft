using Selfcraft.Core.Net;

namespace Selfcraft.Core.World;

// Halfter: was beim Ansehen eines Tiers neben dem Namen steht
public static partial class Draft
{
    /// <summary>Zustand eines Tiers im Halfter, leer ohne Halfter. <paramref name="viewer"/>: wer es ansieht.</summary>
    public static string HarnessText(HarnessMsg? harness, int viewer) => harness switch
    {
        null or { On: false } => "",
        { Work: DraftWork.Gin } => "Halfter, am Göpel",
        { Work: DraftWork.Plow } => "Halfter, vor dem Pflug",
        { LedBy: 0 } => "Halfter",
        _ => harness.LedBy == viewer ? "Halfter, an deinem Seil" : "Halfter, wird geführt",
    };
}
