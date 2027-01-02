using Selfcraft.Core.Help;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;
using R = Selfcraft.Core.Content.Animals.PastureRules;

namespace Selfcraft.Core.Content.Animals;

/// <summary>Lexikon zu Drahtzäunen und Weidezäunen.</summary>
public static class PasturePages
{
    public static IEnumerable<LexiconPage> All()
    {
        ushort plain = PastureIds.Fence(WireKind.Plain, false), mesh = PastureIds.Fence(WireKind.Mesh, false), barbed = PastureIds.Fence(WireKind.Barbed, false), strand = PastureIds.Fence(WireKind.Strand, false),
            handle = PastureIds.Gate(WireKind.Strand, false);
        yield return new LexiconPage("guide:drahtzaun", Lexicon.Farm, "Drahtzäune",
        [
            P.Text($"Ein Eisenbarren gibt {AnimalPack.WirePerIngot} Zaundraht, und damit ziehst du viele Blöcke Zaun. Am Hang läuft der Draht schräg von Stufe zu Stufe. Man sieht hindurch."),
            P.Table(["Zaun|Hält|Lässt durch",
                "Drahtzaun|Vieh, Bären, Monster|kleine Tiere, Wölfe, Hyänen, Hunde, Geschosse",
                "Maschendraht|alle|nichts",
                "Stacheldraht|Vieh, Monster, die meisten Raubtiere|kleine Tiere, Geschosse"]),
            P.Heading("Stacheldraht"),
            P.List(
                "Er kratzt Tiere, Monster und Menschen, tötet aber niemanden.",
                $"Ein Raubtier lässt nach dem Kratzer meist {R.BarbLeast:0} bis {R.BarbMost:0} Sekunden davon ab. Etwa jedes sechste Mal zwängt es sich hindurch."),
            P.Recipes(plain, mesh, barbed, PastureIds.Gate(WireKind.Plain, false)),
            P.Show(plain, mesh, barbed),
            P.See("guide:weidezaun", "guide:bauen"),
        ], [PastureIds.Wire, PastureIds.MeshRoll, PastureIds.BarbedWire, .. Both(WireKind.Plain), .. Both(WireKind.Mesh), .. Both(WireKind.Barbed)]);

        yield return new LexiconPage("guide:weidezaun", Lexicon.Farm, "Weidezaun mit Strom",
        [
            P.Text("Ein Weidezaungerät schickt kurze Schläge durch die Litze. Sie tun weh, töten aber nicht."),
            P.Heading("So baust du ihn"),
            P.List(
                $"Setze das Gerät neben ein Feld der Litze. Es versorgt alles, was zusammenhängt, auch über geschlossene Torgriffe, höchstens {R.MostFields} Felder.",
                $"Das eine braucht {R.Watts:0} W aus dem Netz oder einem Akku. Das andere hat eine Solarzelle und einen eigenen Akku für {R.SolarHours / 24:0.#} Tage.",
                "Rechtsklick auf das Gerät zeigt Spannung und Länge. Mit Umschalt schaltest du es aus und ein.",
                "Den Torgriff hängst du mit Rechtsklick aus. So lange hat die Litze dahinter keinen Strom, wenn sie nur über ihn versorgt wird.",
                "Ein Warnschild hängst du mit Rechtsklick an die Litze."),
            P.Heading("Spannung"),
            P.List(
                $"Am Gerät sind es {R.FullVolts:0} kV. Unter {R.HoldVolts:0.0} kV hält die Litze keine Tiere mehr.",
                $"Je länger der Zaun, desto weniger bleibt: bei {R.HalfLength} Feldern die Hälfte.",
                "Hohes Gras, Feldfrüchte und Laub an der Litze leiten Strom ab, bei Regen doppelt so viel. Mähe am Zaun entlang.",
                "Auf nassem Boden trifft ein Schlag stärker."),
            P.Heading("Tiere"),
            P.List(
                "Wer einen Schlag bekommen hat, hält danach Abstand, auch wenn der Strom einmal ausfällt.",
                $"Ab und zu prüft eines die Litze. Spürt es ein paarmal nichts, geht es hindurch. Nach {R.LessonDays:0} Tagen ohne Schlag ist alles vergessen.",
                "Auch Raubtiere lernen und lassen dein Vieh dann in Ruhe. Monster weichen zurück, kommen aber wieder.",
                "Katzen, Hasen und andere ganz kleine Tiere laufen unter der Litze durch.",
                "Ohne Strom ist der Zaun nur eine Schnur: Tiere, die den Schlag nicht kennen, gehen hindurch."),
            P.Heading("Menschen"),
            P.List("Auch du bekommst einen Schlag. Er kostet höchstens einen halben Punkt Leben und tötet niemanden.", "Über die Litze kannst du springen."),
            P.Recipes(strand, handle, PastureIds.Energizer, PastureIds.SolarEnergizer, PastureIds.Tape, PastureIds.Knob, PastureIds.Sign),
            P.Show(strand, PastureIds.Energizer, PastureIds.SolarEnergizer),
            P.See("guide:drahtzaun", "guide:herden"),
        ], [PastureIds.Tape, PastureIds.Knob, PastureIds.Sign, PastureIds.Energizer, PastureIds.SolarEnergizer, .. Both(WireKind.Strand)]);
    }

    private static ushort[] Both(WireKind kind) => [PastureIds.Fence(kind, false), PastureIds.Fence(kind, true), PastureIds.Gate(kind, false), PastureIds.Gate(kind, true)];
}
