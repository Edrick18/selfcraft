using Selfcraft.Core.Entities;
using Selfcraft.Core.Help;
using Selfcraft.Core.Items;

namespace Selfcraft.Core.Content.Herdbook;

/// <summary>Paket Herdbook: Kurztexte und die Seite über Rassen, Eier und Trophäen. Zahlen kommen aus <see cref="HenHabits"/> und <see cref="Breeds"/>.</summary>
public sealed partial class HerdbookPack
{
    public override string? Source(ushort id) => id switch
    {
        Trophies.Raw => "Beim Ausnehmen mit dem Messer im Schleichen: von Waschbär, Hyäne, Gazelle, Wapiti, Schaf und Huhn. Kostet ein Fell, beim Huhn die Federn.",
        Trophies.Stuffed => $"Eine rohe Trophäe, {Trophies.Hours:0} Stunden mit einem Liter Boraxlösung im Fass.",
        _ => null,
    };

    public override string? Uses(ushort id) => Trophies.Is(id) ? "Schmuck: an die Geweihhalterung, ins Regal oder auf den Boden." : null;

    public override bool Explains(ushort id) => Trophies.Is(id);

    /// <summary>Die Hühner in Zahlen: je Rasse eine Zeile.</summary>
    private static LexiconPart HenTable()
    {
        var rows = new List<string> { "Rasse|lebt|Eier|Ei|brütet|Fleisch|legt ab" };
        string[] homes = ["überall, wo Hühner leben", "warmes, eher trockenes Land", "kühles Land", "warmes, feuchtes Land", "Hügel und Bergland"];
        rows.AddRange(Breeds.Of(EntityKind.Chicken).Select(b =>
        {
            var h = HenHabits.Of(b.Id);
            double meat = Breeds.Def(EntityKind.Chicken, b.Id).Drops.First(d => d.Item == ItemIds.RawPoultry).Avg;
            string sits = h.Broody >= 1 ? "immer" : h.Broody <= 0 ? "nie" : h.Broody > 0.5 ? "oft" : "selten";
            return $"{b.Name}|{homes[b.Id]}|{100 / h.LayRest:0} %|{h.Egg}|{sits}|{meat:0.##}|{(h.LaysAbove is { } least ? $"{least:0} °C" : "immer")}";
        }));
        return LexiconPart.Table([.. rows]);
    }

    public override IEnumerable<LexiconPage> Pages()
    {
        yield return new LexiconPage("guide:rassen", Lexicon.Farm, "Rassen, Eier und Trophäen",
            [
                LexiconPart.Text("Fast jede Tierart hat mehrere Rassen. Jede lebt in ihrem Klima, sieht anders aus und benimmt sich anders. Gezüchtet geben Tiere ihre Rasse an die Jungen weiter."),
                LexiconPart.Heading("Hühner"),
                HenTable(),
                LexiconPart.List(
                    "Eier in Prozent des Landhuhns. Unter der Temperatur in der letzten Spalte legt die Rasse nicht.",
                    "Das Leghorn legt am meisten, setzt sich aber nie auf ein Nest. Leg seine Eier einer Henne unter, die brütet.",
                    "Das Brahma ist das Fleischhuhn: groß, ruhig und selbst bei starkem Frost munter. Es braucht länger, bis es groß ist.",
                    $"Das Seidenhuhn ist klein und legt wenig, brütet aber jedes volle Nest aus, und zwar {HenHabits.Of(Breeds.Silkie).Hatching:0.0}-mal so schnell. Es lässt sich fast aufheben.",
                    "Das Araucana hat keinen Schwanz, Federbommeln an den Ohren und legt türkise Eier.",
                    "Ein Ei ist nur befruchtet, wenn ein Hahn derselben Rasse in der Nähe ist. Schlüpfen wird immer die Rasse des Eis, egal wer darauf sitzt."),
                LexiconPart.Heading("Felle und Eier"),
                LexiconPart.List(
                    "Fellen und Eiern siehst du die Rasse an, und der Name nennt sie. Gesalzene, gefettete und gegerbte Felle behalten ihre Zeichnung bis zum Pelz.",
                    "Für Rezepte ist es gleich, von welcher Rasse Fell und Ei sind."),
                LexiconPart.Heading("Trophäen"),
                LexiconPart.List(
                    "Schleich und nimm den Kadaver mit dem Messer aus: Dann kommt statt eines Fells der Kopf mit heraus, beim Huhn statt der Federn der ganze Balg. Hörner und Geweih bleiben daran.",
                    "Das geht bei erwachsenen Waschbären, Hyänen, Gazellen, Wapitis, Schafen und Hühnern, solange der Kadaver nicht angefressen ist. Ein Wapitihirsch braucht sein fertiges Geweih.",
                    $"Roh verdirbt eine Trophäe wie ein Fell. {Trophies.Hours:0} Stunden mit einem Liter Boraxlösung im Fass machen sie haltbar.",
                    "Sie kommt an die Geweihhalterung, ins Regal oder auf den Boden."),
                LexiconPart.Show(Trophies.Raw, Trophies.Stuffed),
                LexiconPart.See("guide:tiere", "guide:schafe", "guide:wolle", "guide:kadaver", "guide:trophy"),
            ], [Trophies.Raw, Trophies.Stuffed]);
    }
}
