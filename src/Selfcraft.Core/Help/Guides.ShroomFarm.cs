using Selfcraft.Core.Items;
using Selfcraft.Core.World;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Pilze selbst anbauen. Alle Zahlen kommen aus <see cref="ShroomFarm"/>. Ob eine Art giftig ist, weiß diese Seite nicht.</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> ShroomFarmPages()
    {
        static string Days(double days) => days == 1 ? "1 Tag" : $"{days:0.#} Tage";
        static string After(double days) => days == 1 ? "1 Tag" : $"{days:0.#} Tagen"; // hinter „nach“
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        static string Rest(HostRhythm r) => r.Rest > 0 ? Days(r.Rest) : $"{ShroomFarm.WildRestLeast * r.Share:0} bis {Days(ShroomFarm.WildRestMost * r.Share)}";
        static string Row(string name, HostRhythm r) => $"{name}|{After(r.RunUp)}|{r.Flushes} zu {r.Least} bis {r.Most}|{Rest(r)}|{r.Compost} Kompost";
        var wild = ShroomFarm.RhythmOf(MyceliumHost.Ground);
        yield return new LexiconPage("guide:pilzzucht", Farm, "Pilze anbauen",
        [
            P.Text("Gepflanzt wird nicht der Pilz, sondern seine Brut: ein Stück lebendes Geflecht. Worauf du eine Art gefunden hast, darauf wächst sie auch bei dir."),
            P.Heading("Brut ziehen"),
            P.List(
                $"Stell einen {NameOf(ItemIds.Crock)} auf den Boden und gib hinein: einen Pilz, {ShroomFarm.GrassPerCrock} {NameOf(ItemIds.DryGrass)} und einen Liter Wasser aus dem Eimer. Dann versiegle ihn mit Bienenwachs oder Fett.",
                $"Nach {After(ShroomFarm.CrockDays)} über {Mycelium.WarmDay:0} °C ist er durchwachsen. Mit leerer Hand nimmst du {ShroomFarm.SpawnPerCrock} Portionen Brut heraus, der Topf bleibt.",
                "Statt des Pilzes geht auch eine Portion Brut. So wird aus einer immer wieder mehr.",
                $"Brut hält {Days(ShroomFarm.SpawnDays)}, in einem kühlen Keller länger. Im versiegelten Topf verdirbt sie nicht."),
            P.Heading("Wo sie wächst"),
            P.List(
                $"Liegender Stamm: Schneide mit dem Messer Kerben hinein, halte dafür die rechte Maustaste. In die {ShroomLogs.Notches.Length} Kerben kommt eine Portion Brut, darüber Bienenwachs oder Fett. Bei Eiche und Akazie schält das Messer sonst die Rinde ab, halte dort für die erste Kerbe Umschalt.",
                $"Strohbeet: Leg {ShroomFarm.GrassPerBed} {NameOf(ItemIds.DryGrass)} auf Erde aus, darauf eine Portion Brut.",
                $"{NameOf(BlockIds.ShroomBox)}: Füll {ShroomFarm.CompostPerBox} {NameOf(ItemIds.Compost)} und {ShroomFarm.ManurePerBox} {NameOf(ItemIds.Manure)} ein, darauf eine Portion Brut, darüber eine Erde. Solange keine Erde darauf liegt, holst du mit leerer Hand alles wieder heraus.",
                $"Neben einem Baum: Drück die Brut in die Erde, höchstens {ShroomFarm.TreeReach} Blöcke neben den Stamm eines lebenden Baums, bei dem die Art auch wild steht. Es darf ein selbst gepflanzter sein. Wird er gefällt, ist die Stelle verloren.",
                $"Auf der Wiese: Drück die Brut in Grasboden, über dem nur der Himmel ist.",
                $"In der Erde lebt im Umkreis von {ShroomFarm.Apart} Blöcken nur eine Stelle derselben Art. Passt ein Boden nicht, nimmt er die Brut nicht an."),
            P.Table(["Boden|Erste Pilze nach|Schübe|Ruhe dazwischen|Am Ende",
                Row("Liegender Stamm", ShroomFarm.RhythmOf(MyceliumHost.LaidLog)), Row("Strohbeet", ShroomFarm.RhythmOf(MyceliumHost.StrawBed)),
                Row(NameOf(BlockIds.ShroomBox), ShroomFarm.RhythmOf(MyceliumHost.Box)), Row("Zuchtsack im Regal", ShroomFarm.BagRhythm),
                $"Erde und Wiese|{After(wild.RunUp)}|ohne Ende|{ShroomFarm.WildRestLeast:0} bis {Days(ShroomFarm.WildRestMost)}|lebt weiter"]),
            P.Text("Die Ruhe beginnt, sobald alles gepflückt ist. Wer nicht pflückt, verliert den Schub: Die Pilze vergehen irgendwann von selbst. Der Stamm und das Strohbeet zerfallen am Ende, der Kasten bleibt stehen."),
            P.Heading("Was sie brauchen"),
            P.List(
                $"Wärme: Es zählen nur Tage über {Mycelium.WarmDay:0} °C. Dem {NameOf(BlockIds.ShroomBox)} genügen genau {Mycelium.WarmDay:0} °C, so kühl ist ein guter Keller. Bei Frost vergehen die Pilze, das Geflecht überlebt den Winter.",
                "Feuchte: Regen, Wasser in der Nähe, ein Beregner oder ein Eimer Wasser. Ein voller Eimer macht eine ganz trockene Stelle ganz nass. Ohne Blätter oder Dach darüber trocknet sie doppelt so schnell.",
                "Platz: Am Stamm und in der Erde kommt ein Pilz nur dort, wo nichts steht. Auch hohes Gras ist ihm im Weg.",
                "Ist es zu trocken, zu kalt oder zu hell, steht alles still. Danach geht es weiter, verloren ist nichts.",
                $"Dunkelheit braucht nur der {NameOf(BlockIds.ShroomBox)}: kein Tageslicht und höchstens Licht der Stärke {ShroomFarm.MostLight}. Am Stamm und im Stroh stört Licht nicht."),
            P.Heading("Ernten im Winter"),
            P.List(
                "Ein Keller schützt vor Frost, aber im tiefen Winter ist er zu kalt. Heiz ihn, dann tragen Kasten, Stroh und Stamm weiter.",
                $"Feuer macht den {NameOf(BlockIds.ShroomBox)} zu hell: Stell eine Bretterwand dazwischen oder halte Abstand."),
            P.Heading("Zuchtsack im Regal"),
            P.List(
                $"Ein Zuchtsack besteht aus {NameOf(ItemIds.SyntheticFiber)} und einer Füllung: Feuerholz für alles, was auf Stämmen wächst, Trockengras für alles aus dem Strohbeet. Andere Arten wachsen darin nicht.",
                $"Mach ihn auf dem {Stoves.ByKey("kitchen_range").Name} keimfrei. Danach stell ihn in ein Regal und gib eine Portion Brut hinein.",
                $"Er wächst nur zwischen {ShroomFarm.BagColdest:0} und {ShroomFarm.BagWarmest:0} °C. Das hält ein Klimagerät in einem geschlossenen Raum das ganze Jahr.",
                $"Das Wasser bringt ein Beregner, es reicht {Days(ShroomFarm.BagWetDays)}. Er erreicht Regale im Umkreis von {Controls.SprinklerRadius} Blöcken, bis zu {Controls.SprinklerBelow} Blöcke tiefer oder {Controls.SprinklerAbove} Block höher, und das Wasser läuft durch alle Bretter nach unten. Über seinem Kopf muss ein Block frei bleiben.",
                "Pflück mit leerer Hand, der Sack bleibt dabei stehen. Nach dem letzten Schub ist nur noch Kompost übrig."),
            P.Heading("Welche Art wohin"),
            P.Table(["Pilz|Wächst", .. Mushrooms.All.Select(m => $"{m.Name}|{ShroomFarm.Where(m)["wächst nur ".Length..]}")]),
            P.Heading("Herstellen"), P.Recipes(BlockIds.ShroomBox, ItemIds.GrowBagRaw, ItemIds.GrowBagRaw + 1),
            P.See("guide:pilze", "guide:kochtopf", "guide:naturstoffe", "guide:raumwaerme", "guide:klima", "guide:beregner", "guide:kochherde"),
        ], [.. SpawnItems.Ids, BlockIds.StrawBed0, BlockIds.ShroomBox]);
    }
}
