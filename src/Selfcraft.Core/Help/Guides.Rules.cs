using Selfcraft.Core.Server;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: die Regeln der Welt, aus <see cref="WorldRules.All"/>.</summary>
public static partial class Lexicon
{
    private static LexiconPage RulePage()
    {
        string[] rows = [.. WorldRules.All.Where(r => r.Live).Select(r => $"{r.Name}|{r.Key}|{r.Hint}").Prepend("Regel|Name im Befehl|Was sie tut")];
        return new LexiconPage("guide:regeln", Start, "Regeln der Welt",
        [
            P.Text("Jede Welt hat ihre Regeln: wie schnell du hungrig wirst, was nach dem Tod geschieht, ob es Monster gibt. Du wählst sie beim Erschaffen der Welt."),
            P.Heading("Später ändern"),
            P.List(
                "Welche Regeln gelten, steht im Pausenmenü (Esc) unter „Welt“ oder im Chat mit /regel.",
                "Ein Admin kann viele davon jederzeit ändern, im Pausenmenü oder mit dem Befehl. Das gilt sofort für alle.",
                "/regel hunger zeigt, was bei dieser Regel gilt und was zur Wahl steht. /regel hunger 0,5 ändert sie."),
            P.Table(rows),
            P.Heading("Fest seit dem Erschaffen"),
            P.Text($"Diese Regeln stecken in der Landschaft oder im Kalender und lassen sich nicht mehr ändern: {string.Join(", ", WorldRules.All.Where(r => !r.Live).Select(r => r.Name))}."),
            P.See("guide:mehrspieler"),
        ], []);
    }
}
