using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.Server;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Paket Pipeline: Kurztexte für den Katalog und die Seiten im Lexikon.</summary>
public sealed partial class PipelinePack
{
    public override string? Source(ushort id) => id switch
    {
        PipeIds.BottleFull => "Mit der Glasflasche Rechtsklick auf Wasser, ein Fass, einen Tank oder einen Wasserhahn, oder am Lager auf eine Flüssigkeit klicken",
        PipeIds.BottleMilk => "Mit der Glasflasche Rechtsklick auf ein Fass oder einen Tank mit Milch; sie nimmt die Frist mit",
        PipeIds.BottleJuice or PipeIds.BottleWine => "Mit der Glasflasche Rechtsklick auf ein Fass oder einen Tank mit Saft, Bier, Met oder Wein; sie nimmt die Frist mit",
        PipeIds.Granulate => "Aus Kohle, Branntkalk, Salz und Säure gekochtes Harz in Körnern. Daraus werden leichte Rohre für die Rohrpost.",
        PipeIds.Link => "Sitzt an der Lagerleitung wie ein Lagerbrett. Das Fass, der Tank oder die Regentonne davor gehört dann zum Lager, und das Brett zählt den Inhalt in Litern.",
        PipeIds.Intake => "Sitzt an der Leitung eines Lagerkontors und holt Flüssigkeit aus dem Gefäß davor oder Wasser aus einem Wasserrohr ins Lager.",
        PipeIds.Outlet => "Sitzt an der Leitung eines Lagerkontors und füllt das Gefäß davor bis zu einer Menge oder speist Wasser in ein Wasserrohr.",
        PipeIds.Switch or PipeIds.PlasticSwitch => "Verbindet bis zu sechs Rohre. Jede Büchse nimmt von selbst den kürzesten Weg zu ihrem Ziel.",
        PipeIds.Sender => $"Schickt, was in ihren {PipeIds.SenderSlots} Fächern liegt, in Büchsen durch das Rohr zu einer Empfangsstation. Im Fenster wählst du das Ziel.",
        PipeIds.Receiver => "Hier kommen die Büchsen an. An einer Lagerleitung mit Lagerkontor wandert der Inhalt gleich ins Lager.",
        PipeIds.Blower => $"Drückt Luft ins Rohr. Die Welle kommt von hinten, sie gibt {Tubes.ShaftDemand} Kraft ab.",
        PipeIds.ElectricBlower => $"Drückt doppelt so viel Luft ins Rohr wie das Gebläse an der Welle. Braucht {Tubes.Watts:0} Watt.",
        _ when PipeIds.IsTube(id) && PipeIds.TubeItem(PipeIds.StuffOf(id)) == id => PipeIds.StuffOf(id) switch
        {
            TubeStuff.Glass => "Rohr der Rohrpost. Durch das Glas siehst du die Büchsen fliegen.",
            TubeStuff.Brass => "Rohr der Rohrpost. Es biegt sich beim Setzen von selbst zum nächsten Stück.",
            _ => "Leichtes Rohr der Rohrpost. Es biegt sich beim Setzen von selbst zum nächsten Stück.",
        },
        _ => null,
    };

    public override bool Explains(ushort id) => (PipeIds.IsItem(id) && !Bottles.IsFull(id) || PipeIds.Is(id)) && PipeIds.ItemOf(id) == id;

    public override string? Uses(ushort id) => id == KilnIds.Bottle ? "Fasst einen Liter Wasser, Milch, Saft oder Gegorenes, aus Fass, Tank, Hahn und Lager." : null;

    public override IEnumerable<LexiconPage> Pages()
    {
        yield return new LexiconPage("guide:lagerfluessig", Lexicon.Storage, "Flüssigkeiten im Lager",
            [
                LexiconPart.Text("Stell ein Fass, einen Tank oder eine Regentonne neben die Lagerleitung und setz einen Fassanschluss dazwischen. Das Lager zählt den Inhalt dann in Litern. Die Flüssigkeit bleibt im Gefäß: Brichst du den Anschluss ab, ist sie noch da."),
                LexiconPart.List(
                    "Mit Eimer, Krug oder Flasche am Mauszeiger auf eine Flüssigkeit klicken: links füllt oder leert das Gefäß ganz, rechts einen Liter.",
                    "Mit freiem Mauszeiger klicken: Ein leeres Gefäß kommt aus deinem Gepäck, sonst ein Eimer aus dem Lager. Mit Umschalt landet es gleich im Gepäck.",
                    "Gemischt wird nie. Jede Flüssigkeit sucht erst ihresgleichen, dann ein leeres Gefäß.",
                    "Ein Fass mit Zutat, Salz oder Eis ist angesetzt. Das Lager rührt es nicht an.",
                    "Milch und Saft verderben im Fass wie bisher, und was gären will, gärt weiter."),
                LexiconPart.Text("Will ein Rezept einen vollen Eimer, zapft das Lager ihn selbst, wenn ein leerer Eimer und zehn Liter da sind. Das gilt für das Raster am Brett und für die Aufträge der Fertiger."),
                LexiconPart.Recipes(PipeIds.Link),
                LexiconPart.Heading("Einlass und Auslass"),
                LexiconPart.Text($"Beide brauchen ein Lagerkontor. Zwischen Gefäßen laufen bis {GameServer.TapLiters} Liter in der Sekunde, an einem Wasserrohr {GameServer.TapFlow:0} Liter in der Minute."),
                LexiconPart.List(
                    "Der Einlass holt alles oder nur die gewählte Flüssigkeit. Was im Fass noch gären soll, lässt er stehen, außer du wählst genau das.",
                    "Der Auslass füllt das Gefäß davor bis zur eingestellten Menge, etwa das Fass für die Gerberei."),
                LexiconPart.Recipes(PipeIds.Intake, PipeIds.Outlet),
                LexiconPart.See("guide:rohrpost"),
            ], [PipeIds.Link, PipeIds.Intake, PipeIds.Outlet, KilnIds.Bottle, PipeIds.BottleFull, PipeIds.BottleMilk, PipeIds.BottleJuice, PipeIds.BottleWine, BlockIds.Barrel, BlockIds.Tank]);
        yield return new LexiconPage("guide:rohrpost", Lexicon.Storage, "Rohrpost",
            [
                LexiconPart.Text("Luft schiebt kleine Büchsen durch Rohre. Du brauchst eine Sendestation, eine Empfangsstation, Rohre dazwischen und irgendwo am Rohr ein Gebläse."),
                LexiconPart.List(
                    "Die Empfangsstation trägt einen Namen, den du im Fenster ändern kannst. Die Sendestation schickt an den Namen, den du dort wählst. Tragen mehrere denselben, nimmt sie die nächste mit Platz.",
                    "Rohre schließen an Stationen überall an, nur nicht vorn. Ein Rohr hat zwei Enden. Wo sich Wege teilen, gehört eine Weiche hin.",
                    "Ist das Ziel voll, bleibt alles in der Sendestation. Kommt eine Büchse entgegen, wartet die nächste.",
                    "Brichst du ein Rohr ab, in dem gerade eine Büchse steckt, fällt ihr Inhalt dort heraus."),
                LexiconPart.Text($"Ein Gebläse an der Welle versorgt {Tubes.Reach} Rohre und Weichen mit vollem Druck, ein elektrisches doppelt so viele. Bei mehr Rohren oder weniger Kraft fliegen die Büchsen langsamer, unter {Tubes.LeastPressure * 100:0} % Druck bleiben sie stehen. Mehrere Gebläse helfen sich. Bei vollem Druck schafft eine Büchse {Tubes.Speed:0} Blöcke in der Sekunde."),
                LexiconPart.Text("Eine Büchse trägt ein Viertel eines Stapels, höchstens sechzehn Stück, oder ein Schriftstück."),
                LexiconPart.Heading("Am Lager"),
                LexiconPart.Text("Beide Stationen schließen an die Lagerleitung an. Mit Lagerkontor holt die Sendestation die eingestellte Sorte aus dem Lager nach, und die Empfangsstation räumt ins Lager ein. So verbindest du zwei Lager, zwischen denen keine Leitung liegt."),
                LexiconPart.Recipes(PipeIds.TubeItem(TubeStuff.Brass), PipeIds.TubeItem(TubeStuff.Glass), PipeIds.TubeItem(TubeStuff.Plastic), PipeIds.Switch, PipeIds.Sender, PipeIds.Receiver, PipeIds.Blower, PipeIds.ElectricBlower),
                LexiconPart.See("guide:lagerfluessig"),
            ], [PipeIds.TubeItem(TubeStuff.Brass), PipeIds.TubeItem(TubeStuff.Glass), PipeIds.TubeItem(TubeStuff.Plastic), PipeIds.Switch, PipeIds.PlasticSwitch, PipeIds.Sender, PipeIds.Receiver, PipeIds.Blower, PipeIds.ElectricBlower, PipeIds.Granulate]);
    }
}
