using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Kesselhaus (Dampfkessel, Leitung, Heizkörper) und Dampfhammer.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> SteamPages()
    {
        double engines = Steam.BoilerSteam / Steam.EngineSteam;
        yield return new LexiconPage("guide:kesselhaus", Power, "Kesselhaus",
            [
                LexiconPart.Text("Ein Dampfkessel versorgt viele Abnehmer über Leitungen: Dampfmaschinen, Dampfhammer, Dampfherd und Heizkörper. Ein Feuer reicht für alle."),
                LexiconPart.Heading("Dampfkessel"),
                LexiconPart.List(
                    "Er ist zwei Blöcke lang. Die Feuertür zeigt zu dir, hinter ihr braucht er noch einen freien Block.",
                    "Rechtsklick öffnet ihn: Brennstoff einlegen und anzünden wie die Dampfmaschine.",
                    $"Er braucht {Steam.BoilerWater:0} Liter Wasser je Minute. Das Wasser steht direkt neben ihm oder kommt durch ein Wasserrohr an das hintere Ende.",
                    $"Das Manometer über der Feuertür zeigt den Druck. Unter {Steam.FlowsFrom * 100:0} % strömt noch kein Dampf in die Leitung, ab {Steam.FlowsFullyFrom * 100:0} % die ganze Menge.",
                    $"Bei vollem Feuer ist er nach {Steam.BoilerStore / Steam.BoilerSteam:0} Sekunden voll. Ohne Feuer oder Wasser sinkt der Druck wieder; braucht niemand Dampf, dauert das {Steam.BoilerStore / Steam.BoilerCooling / 60:0} Minuten.",
                    $"Bei vollem Druck bläst das Sicherheitsventil ab, das hört man weit. Das Feuer glimmt dann nur und braucht noch {Steam.LowFire * 100:0} % des Brennstoffs. Platzen kann er nicht.",
                    "Sein Rohr sitzt auf der hinteren Hälfte. In einem geschlossenen Kesselhaus gehört darüber ein Schornstein, sonst steht der Raum schnell voller Rauch."),
                LexiconPart.Heading("Dampfleitung"),
                LexiconPart.List(
                    "Sie verbindet sich nach allen Seiten, aber nie mit einem Wasserrohr.",
                    "Am Kessel sitzt sie oben auf dem Dom oder hinten an beiden Seiten. Der Dampfhammer hat Anschlüsse oben und hinten, der Heizkörper oben, unten und an beiden Enden. Dampfmaschine und Dampfherd nehmen den Dampf dort, wo sonst ihr Wasserrohr sitzt.",
                    $"In jedem Stück gehen {Steam.PipeLoss:0.#} Dampf verloren. Kurze Wege lohnen sich.",
                    "Durch eine Wand gelegt, hält sie den Raum trotzdem dicht."),
                LexiconPart.Heading("Wer wie viel braucht"),
                LexiconPart.Table(
                    "Abnehmer|Dampf|wann",
                    $"Dampfmaschine|{Steam.EngineSteam:0}|immer, wenn sie kein eigenes Feuer hat",
                    $"Dampfhammer|{Steam.HammerSteam:0}|nur, während er schlägt",
                    $"Dampfherd|{Steam.StoveSteam:0}|immer",
                    $"Heizkörper|{Steam.RadiatorSteam:0}|wenn der Raum sonst kälter wäre als {Steam.RadiatorTarget:0} °C",
                    $"Leitung|{Steam.PipeLoss:0.#}|je Stück"),
                LexiconPart.List(
                    $"Ein Kessel gibt {Steam.BoilerSteam:0} Dampf. Mehrere Kessel an einer Leitung zählen zusammen.",
                    "Wer dem Kessel am nächsten ist, bekommt zuerst. Reicht der Rest für einen Abnehmer nicht, bekommt er nichts."),
                LexiconPart.Heading("Dampfmaschine ohne Feuer"),
                LexiconPart.Text($"An der Leitung läuft sie ohne Brennstoff und Wasser und gibt dieselbe Kraft ({Mechanics.SteamEnginePower}). Brennt in ihr selbst ein Feuer, arbeitet sie damit und braucht wie immer eigenes Wasser. Der Dampfherd wird an der Leitung ebenfalls heiß, solange Dampf da ist."),
                LexiconPart.Heading("Heizkörper"),
                LexiconPart.List(
                    $"Er hängt an der Wand oder steht davor und macht einen geschlossenen Raum {Steam.RadiatorTarget:0} °C warm. Was ein Raum ist, steht bei „Klimagerät und Räume“.",
                    $"Einer reicht für {Steam.RadiatorCells} Blöcke Raumluft, zum Beispiel {Steam.RadiatorCells / 12} × 3 × 4. Einen größeren Raum macht einer allein nur ein wenig wärmer. Häng dann mehrere auf.",
                    "Spieler, Pflanzen und Vorräte spüren die Wärme. Kühlen kann er nicht.",
                    "Das Klimagerät kann mehr: Es kühlt auch und hält genau die Temperatur, die du einstellst. Arbeitet eins im Raum, bleiben die Heizkörper kalt."),
                LexiconPart.Heading("Wann es sich lohnt"),
                LexiconPart.Text($"Unter Volllast verbrennt ein Kessel {Steam.BoilerFuel:0.#}-mal so viel wie eine Dampfmaschine und versorgt {engines:0.#} davon. Für eine einzige Dampfmaschine ist ihr eigenes Feuer billiger. Ab der zweiten sparst du Brennstoff und musst nur noch an einer Stelle nachlegen. Wird wenig gebraucht, verbrennt der Kessel auch wenig."),
                LexiconPart.Recipes(BlockIds.SteamBoiler, BlockIds.SteamMain, BlockIds.Radiator),
                LexiconPart.See("guide:dampf", "guide:dampfhammer", "guide:klima", "guide:kochherde"),
            ],
            [BlockIds.SteamBoiler, BlockIds.SteamMain, BlockIds.Radiator]);

        double faster = Steam.HammerStrikes * Steam.HammerMovesPerStrike / (HelveMotion.StrikesPerSecond(PowerNet.SteamSpin) * Server.GameServer.TripHammerMovesPerStrike); // das Hammerwerk an einer Dampfmaschine
        yield return new LexiconPage("guide:dampfhammer", Power, "Dampfhammer",
            [
                LexiconPart.Text($"Er steht über einem Amboss und schmiedet dort jede Vorlage von allein: Werkzeugköpfe, Klingen, Rüstungsplatten und Bleche. Er braucht keine Welle, nur Dampf, und ist {faster:0}-mal so schnell wie das Hammerwerk."),
                LexiconPart.Heading("Aufstellen"),
                LexiconPart.List(
                    "Stell zuerst den Amboss hin und setz den Dampfhammer obenauf. Über dem Amboss müssen zwei Blöcke frei sein.",
                    "Die Dampfleitung kommt oben oder hinten an den Zylinder.",
                    $"Er braucht {Steam.HammerSteam:0} Dampf, aber nur, während er schlägt. Ohne Dampf bleibt der Hammer oben stehen."),
                LexiconPart.Heading("Schmieden"),
                LexiconPart.List(
                    "Wähl die Vorlage einmal von Hand am Amboss. Er merkt sie sich, und das Fenster des Dampfhammers nennt sie.",
                    "Danach wird jeder glühende Barren zu diesem Stück. Braucht es mehrere Barren, wartet er auf den nächsten.",
                    "Luppen und Blasenstahl schlägt er ohne Vorlage aus.",
                    "Der Amboss muss das Metall aushalten, wie beim Schmieden von Hand.",
                    $"Die schweren Schläge halten das Stück bei etwa {Steam.HammerKeeps:0} °C. Fällt der Dampf aus und es wird zu kalt, erhitz es wieder in der Esse."),
                LexiconPart.Heading("Ganz ohne Handgriff"),
                LexiconPart.List(
                    "Truhe mit Barren, Greifer, Esse, Greifer, Amboss mit Dampfhammer, Greifer, Truhe: So entstehen fertige Köpfe und Platten.",
                    "Förderband, Rutsche und Trichter legen ebenfalls auf den Amboss. Er nimmt immer nur ein Stück und nur, was heiß genug ist.",
                    "Eine Dampfmaschine an derselben Leitung treibt die Greifer."),
                LexiconPart.Heading("Hammerwerk oder Dampfhammer"),
                LexiconPart.Table(
                    "|Hammerwerk|Dampfhammer",
                    $"Antrieb|{Mechanics.Demand(BlockIds.TripHammer)} Kraft an der Welle|{Steam.HammerSteam:0} Dampf",
                    "Vorlagen|Barren, Blech, Kettenringe, Metallplättchen|alle",
                    $"Tempo|1|{faster:0}-mal so schnell"),
                LexiconPart.Recipes(BlockIds.SteamHammer),
                LexiconPart.See("guide:kesselhaus", "guide:amboss", "guide:maschinen", "guide:foerdern"),
            ],
            [BlockIds.SteamHammer]);
    }
}
