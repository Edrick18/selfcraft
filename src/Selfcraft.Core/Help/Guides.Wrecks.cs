using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Der Artikel über die Trümmer in den Ruinen (<see cref="Wrecks"/>).</summary>
public static partial class Lexicon
{
    private static LexiconPage WrecksPage()
    {
        static string Range((int From, int To) n) => $"{n.From} bis {n.To}";
        ushort[] about = [.. Wrecks.All.SelectMany(e => Enumerable.Range(BlockIds.WreckFrom + e.Offset, e.Count)).Select(i => (ushort)i)];
        return new LexiconPage("guide:truemmer", Craft, "Trümmer",
        [
            P.Text("In den Ruinen siehst du, was dort einmal gearbeitet hat: Dampfmaschinen, Mühlen, Öfen und Fässer. Rost und Fäulnis haben nichts davon heil gelassen, es läuft nicht mehr und lässt sich weder herrichten noch mitnehmen."),
            P.Text($"Morsches Holz gibt mit dem Beil noch {Range(Wrecks.Firewood)} Feuerholz, von Hand nur {Range(Wrecks.Sticks)} Stöcke, Steinernes zerfällt in {Range(Wrecks.Stones)} lose Steine, und Verrostetes zerbröselt ganz. Wer so etwas haben will, baut es sich selbst, wenn seine Zeit gekommen ist."),
            P.Show([.. Wrecks.Kinds]),
            P.See(["guide:ruinen"]),
        ], about);
    }
}
