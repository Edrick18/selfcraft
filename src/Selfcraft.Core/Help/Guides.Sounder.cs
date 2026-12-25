using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Abschnitt der Seite „Boote“: Echolot. Zahlen aus den Regeln.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPart> SounderParts()
    {
        string name = ItemRegistry.Get(ItemIds.Sounder).Name;
        yield return LexiconPart.Heading(name);
        yield return LexiconPart.List(
            $"Mit dem {name} in der Hand rechts auf ein fertiges Boot klicken, von außen oder von deinem Platz aus. Es sitzt dann am Steuer. Jedes Boot trägt eines.",
            $"Es passt an {string.Join(", ", Boats.All.Where(Sounder.Fits).Select(b => b.Name))}.",
            $"Solange jemand an Bord ist, läuft das Bild von rechts nach links: rechts ist jetzt, links ist eben. Es reicht {Sounder.Range} Blöcke tief.",
            $"Von Linie zu Linie sind es {SounderScreen.LineEvery} Blöcke, jede fünfte ist heller. In tiefem Wasser rücken sie enger zusammen.",
            "Unten steht der Grund: ein breites, helles Band ist Fels, ein dünner Strich Schlamm oder Erde. Grüne Fäden darüber sind Pflanzen.",
            "Eine Sichel ist ein Fisch, über den das Boot hinwegfährt. Je größer er ist, desto dicker wird sie. Welche Art es ist, siehst du nicht.",
            "Eine Wolke ist ein Schwarm kleiner Fische.",
            "Ein fahrendes Boot verscheucht die Fische, die dicht unter ihm stehen. Lass dich treiben, dann kommen sie zurück ins Bild.",
            "Es zeigt nur, was unter dem Boot ist, nicht, was davor liegt.");
    }
}
