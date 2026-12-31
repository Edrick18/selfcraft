using Selfcraft.Core.Client;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: das Einstellungsfenster und was hilft, wenn das Spiel ruckelt. Namen und Zahlen kommen aus <see cref="GameOptions"/>.</summary>
public static partial class Lexicon
{
    private static LexiconPage SettingsPage()
    {
        static string Named(FrameCost cost) => string.Join(", ", GameOptions.All.Where(o => o.Tab == OptionTab.Graphics && o.Cost == cost).Select(o => o.Name));
        return new LexiconPage("guide:einstellungen", Start, "Einstellungen",
        [
            P.Text("Im Hauptmenü und im Pausenmenü (Esc) gibt es den Knopf „Einstellungen“. Alles gilt sofort und bleibt für alle deine Welten gespeichert."),
            P.List(
                "Grafik: wie weit und wie fein das Spiel zeichnet.",
                "Anzeige: Fenster, Bildrate, Sichtfeld, Größe der Oberfläche, die Info-Tafel, Blockinfo, Koordinaten, Bedienhinweise, Fadenkreuz, Farben und die Farbhilfe.",
                "Ton: Lautstärke im Ganzen und je Art von Klang, das Ausgabegerät und Geräusche als Text.",
                "Steuerung: Tempo der Maus, oben und unten tauschen, Rennen und Schleichen per Antippen, Klopfen, Tonformen und Schmieden von selbst, Nachrücken, Gamepad, Zahl der Sicherungen.",
                "Tasten: welche Taste, Maustaste oder welcher Knopf am Gamepad was tut; Zeile anklicken, dann die neue drücken."),
            P.Text("Fährst du über eine Zeile, steht rechts, was sie bewirkt und wie viel Bildrate sie kostet. Oben rechts läuft die Bildrate mit. „Bild ansehen“ nimmt das Fenster kurz weg. Ein roter Strich vor der Zeile heißt: nicht wie vorgegeben. Der runde Pfeil daneben stellt sie zurück."),
            P.Heading("Wenn es ruckelt"),
            P.List(
                $"Stelle zuerst die Qualitätsstufe niedriger. Es gibt {QualityPresets.Names.Length}, von „{QualityPresets.Names[0]}“ bis „{QualityPresets.Names[^1]}“; vorgegeben ist „{QualityPresets.Names[QualityPresets.Default]}“.",
                $"Am meisten kosten: {Named(FrameCost.High)}.",
                $"Danach kommen: {Named(FrameCost.Medium)}.",
                "Reißt das Bild beim Umsehen, schalte VSync an. Fühlt sich die Maus träge an, schalte VSync aus und begrenze die Bildrate."),
            P.Heading("Sichtweite"),
            P.Text($"Du siehst zwischen {GameOptions.ViewDistance.Steps[0].Text} und {GameOptions.ViewDistance.Steps[^1].Text} weit. In deiner eigenen Welt gilt, was du wählst. Auf einem fremden Server hat jeder seine eigene Sichtweite, aber höchstens die des Servers."),
            P.Heading(GameOptions.FarLand.Name),
            P.Text($"Hinter der Sichtweite geht das Land weiter, bis zu {GameOptions.FarLand.Steps[^1].Text} weit und je ferner, desto gröber. So siehst du von einem Berg Küsten, Wälder und Gebirge, zu denen du noch wandern musst, und auch große Bauten. Tiere, Türen und Licht gibt es dort draußen nicht zu sehen. Nach dem Betreten einer Welt füllt sich die Ferne in den ersten Sekunden."),
            P.List(
                $"Vorgegeben sind {GameOptions.FarLand.Steps[GameOptions.FarLand.Nearest(GameOptions.FarLand.Default)].Text}. Mehr Fernsicht kostet weniger Bildrate als mehr Sichtweite, {GameOptions.FarLand.Steps[^1].Text} kosten trotzdem viel, am meisten an Küsten und auf Bergen.",
                $"„{GameOptions.FarDetail.Name}“ bestimmt, wie weit draußen du noch einzelne Bäume und Stufen erkennst, von „{GameOptions.FarDetail.Steps[0].Text}“ bis „{GameOptions.FarDetail.Steps[^1].Text}“.",
                "Regen und Schneetreiben ziehen die Sicht zu, bei klarem Wetter reicht sie am weitesten.",
                "Auf „aus“ endet die Welt an der Sichtweite im Dunst."),
            P.Heading("Besser sehen und hören"),
            P.List(
                "Farbhilfe: Wer Rot und Grün oder Blau und Gelb schlecht unterscheidet, wählt hier seine Schwäche. Farben, die sonst gleich aussähen, rücken auseinander, in der Welt wie in den Fenstern. Auch auf Fotos ist sie zu sehen.",
                "Geräusche als Text: Unten rechts steht, was ringsum klingt, mit einem Pfeil zur Seite, von der es kommt. Gefahr steht in Rot. Was du selbst tust, steht nicht da.",
                "Fadenkreuz: Form, Größe und Farbe stehen unter „Anzeige“."),
            P.See("guide:steuerung", "guide:gamepad", "guide:klaenge", "guide:fotomodus", "guide:spielstaende", "guide:mehrspieler"),
        ], []);
    }
}
