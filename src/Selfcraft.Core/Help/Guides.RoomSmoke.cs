using Selfcraft.Core.Physics;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Rauch im geschlossenen Raum (<see cref="RoomSmoke"/>). Zahlen aus dem Code.</summary>
public static partial class Lexicon
{
    private static LexiconPage RoomSmokePage()
    {
        (string Name, int Area, int Height)[] rooms = [("Kammer 3 × 3 × 3", 9, 3), ("Stube 5 × 3 × 5", 25, 3), ("Saal 8 × 4 × 8", 64, 4)];
        static string Lasts(double seconds) => double.IsPositiveInfinity(seconds) ? "nie" : seconds < 90 ? $"{System.Math.Round(seconds / 10) * 10:0} Sekunden" : $"{seconds / 60:0.#} Minuten";
        string Row(string name, double rate) => $"{name}|" + string.Join("|", rooms.Select(r => Lasts(RoomSmoke.SecondsTo(PlayerBody.EyeHeight, r.Area, r.Height, rate, 0))));
        int torches = (int)System.Math.Round(RoomSmoke.Cracks / RoomSmoke.TorchRate);
        return new LexiconPage("guide:rauch", Fire, "Rauch im Raum",
        [
            LexiconPart.Text("Jedes Feuer raucht. Im Freien und bei offener Tür zieht der Rauch ab. In einem geschlossenen Raum sammelt er sich unter der Decke und sinkt immer tiefer."),
            LexiconPart.Heading("Was er anrichtet"),
            LexiconPart.List(
                "Steckt dein Kopf im Rauch, geht dir die Luft aus wie beim Tauchen. Ist sie weg, verlierst du jede Sekunde Leben.",
                "Weiter unten ist die Luft noch gut. Im Bett liegst du tiefer, aber wenn der Rauch dort ankommt, wachst du hustend auf.",
                "Tür auf, und der Rauch ist weg. Die Wärme leider auch.",
                "Tieren macht er nichts aus."),
            LexiconPart.Heading("Wann er auf Kopfhöhe hängt"),
            LexiconPart.Table([$"Feuer|{string.Join("|", rooms.Select(r => r.Name))}", Row("Feuerstelle, Herd, Räucherpfanne", RoomSmoke.HearthRate), Row("dieselben mit Torf", RoomSmoke.HearthRate * Peat.SmokeTimes),
                Row("Schmelzofen, Rennofen, Esse", RoomSmoke.KilnRate),
                Row("Dampfkessel, Dampfmaschine, Hochofen", RoomSmoke.BoilerRate), Row("6 Fackeln", 6 * RoomSmoke.TorchRate)]),
            LexiconPart.List(
                $"Fackeln rauchen nur schwach. {torches} davon schaden auch im kleinsten Raum nie, viele in einer engen Kammer schon.",
                "Kerzen, Öllampen, Dampf und Strom rauchen nicht.",
                $"Torf raucht {Peat.SmokeTimes:0.#}-mal so stark wie Holz und Kohle.",
                $"Glut raucht noch mit {RoomSmoke.EmberShare * 100:0} %. Ist das Feuer aus, verzieht sich der Rauch in ein paar Minuten durch die Ritzen."),
            LexiconPart.Heading("Wohin damit"),
            LexiconPart.Text("Ein Schornstein führt den Rauch durchs Dach, und die Wärme bleibt im Raum. Steht er genau über dem Feuer, nimmt er allen Rauch mit, gleich wie groß das Feuer ist. An einer anderen Stelle im Raum schafft einer so viel, wie eine Feuerstelle macht."),
            LexiconPart.See("guide:schornstein", "guide:raumwaerme", "guide:herden", "guide:raeuchern", "guide:kesselhaus"),
        ], []);
    }
}
