using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Trocknen, und die Wege zum haltbaren Fleisch im Vergleich. Zahlen aus den Regeln (<see cref="Larder"/>).</summary>
public static partial class Lexicon
{
    private static IEnumerable<LexiconPage> DryPages()
    {
        yield return new LexiconPage("guide:trocknen", Fire, "Trocknen",
            [
                LexiconPart.Text("An der Luft wird Fleisch und Fisch haltbar, ganz ohne Feuer und Salz. Das geht schon in der Steinzeit: Häng es über ein Gestell und warte ein paar Tage."),
                .. DryParts(),
                LexiconPart.See("guide:raeuchern", "guide:bogenbau", "guide:vorrat", "guide:vorraete", "guide:kadaver", "guide:angeln", "guide:wetter"),
            ],
            [BlockIds.DryRack, ItemIds.DriedMeat, ItemIds.DriedFish]);
    }

    private static LexiconPart[] DryParts()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        static string Days(ushort id) => $"{Farming.ShelfLifeDays(id):0.#}";
        static string Speed(double rate) => rate <= 0 ? "gar nicht" : rate >= 1 ? "normal" : $"{rate * 100:0} %";
        static string Row(ushort raw) => $"{NameOf(raw)}|{NameOf(Larder.DryJobFor(raw)!.Dried)}|{Days(raw)}|{Days(Larder.DryJobFor(raw)!.Dried)}";
        string Place(string where, SmokeSpace space) => $"{where}|{Speed(Larder.DryRate(space, Larder.DryTemperature, 0))}|{Speed(Larder.DryRate(space, Larder.DryTemperature, 1))}";
        ushort rack = BlockIds.DryRack, stick = ItemIds.Stick, cord = ItemIds.Cordage;
        var recipe = Recipes.All.First(r => r.Output.Id == rack);
        int Need(ushort id) => recipe.Inputs.Where(i => i == id).Count();
        var hours = new List<string> { "Temperatur (°C)|Fleisch (Std.)|Fisch (Std.)" };
        foreach (int t in new[] { 0, 10, 20, 30 }) hours.Add($"{t}|{Larder.DryMeatHours / Larder.DryWarmth(t):0}|{Larder.DryFishHours / Larder.DryWarmth(t):0}");
        return
        [
            LexiconPart.Heading("Das Gestell"),
            LexiconPart.List(
                $"Aus {Need(stick)} Stöcken und {Need(cord)} {NameOf(cord)} machst du im Raster ein {NameOf(rack)}, ganz ohne Werkzeug. Flachs für den Zwirn wächst auch wild.",
                "Es steht auf festem Boden. Mehrere nebeneinander werden zu einem langen Gestell mit gemeinsamen Pfosten."),
            LexiconPart.Recipes(rack, cord),
            LexiconPart.Heading("Aufhängen und abnehmen"),
            LexiconPart.List(
                $"Nimm rohes Fleisch, Geflügel, Fischfilet oder einen ganzen Fisch in die Hand und klick mit rechts auf das Gestell. Mit Umschalt hängst du so viele auf, wie passen.",
                $"Es hat {Larder.Hooks} Plätze für je {Larder.PerDryPlace} Stücke. Ein ganzer Fisch braucht einen Platz für sich.",
                "Mit leerer Hand nimmst du ab, was fertig ist, und danach auch, was noch roh ist. Mit Umschalt kommt alles Fertige auf einmal.",
                "Schau das Gestell an: Dort steht, wie lange es noch dauert. Du siehst es auch an den Stücken, sie werden dunkler und dünner.",
                "Was du zu früh abnimmst, fängt beim nächsten Mal von vorn an.",
                "Auch geschnitzte Bogenstäbe und Kompositarme trocknen hier (siehe Bogenbau)."),
            LexiconPart.Heading("Luft, Wärme und Regen"),
            LexiconPart.Text($"Bei {Larder.DryTemperature:0} °C hängt Fleisch {Larder.DryMeatHours:0} Stunden und Fisch {Larder.DryFishHours:0}. In warmer Luft geht es schneller, in kalter langsamer:"),
            LexiconPart.Table([.. hours]),
            LexiconPart.Text("Dazu kommt es darauf an, wo das Gestell steht:"),
            LexiconPart.Table("Wo es steht|bei trockenem Wetter|bei Regen und Schnee",
                Place("unter freiem Himmel", SmokeSpace.Open), Place("unter einem Dach, Seiten offen", SmokeSpace.Roofed), Place("in einem geschlossenen Raum", SmokeSpace.Closed)),
            LexiconPart.List(
                "Solange es trocknet, verdirbt es nicht. Hängt es im Regen, steht das Trocknen still, und Rohes wird wieder schlecht.",
                "Am besten steht das Gestell unter einem Dach ohne Wände.",
                "Es trocknet auch weiter, wenn niemand in der Nähe ist."),
            LexiconPart.Heading("Was daraus wird"),
            LexiconPart.Table("Aus|wird|hielt (Tage)|hält (Tage)", Row(ItemIds.RawMeat), Row(ItemIds.RawPoultry), Row(ItemIds.RawFillet)),
            LexiconPart.List(
                $"Ein ganzer Fisch gibt so viele Stücke {NameOf(ItemIds.DriedFish)}, wie er Filets hat.",
                "Auch Quallen kannst du aufhängen. Sie bestehen fast nur aus Wasser: Es bleibt ein dünnes, salziges Blatt, das man essen kann.",
                "Getrocknetes isst du ohne Feuer. Es macht etwas weniger satt als frisch Gebratenes.",
                $"Geräuchert hält Fleisch {Days(ItemIds.SmokedMeat)} Tage und gepökelt {Days(ItemIds.CuredMeat)}. Dafür brauchst du mehr als Stöcke und Schnur."),
        ];
    }

    /// <summary>Die Wege, Fleisch und Fisch haltbar zu machen, nebeneinander (Tage im Gepäck).</summary>
    private static LexiconPart KeepingTable()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        static string Days(ushort id) => id == 0 ? "–" : $"{Farming.ShelfLifeDays(id):0.#}";
        static string Row(string how, ushort meat, ushort fish, string needs) => $"{how}|{Days(meat)}|{Days(fish)}|{needs}";
        return LexiconPart.Table("|Fleisch (Tage)|Fisch (Tage)|Das brauchst du",
            Row("roh", ItemIds.RawMeat, ItemIds.RawFillet, "–"),
            Row("getrocknet", ItemIds.DriedMeat, ItemIds.DriedFish, $"{NameOf(BlockIds.DryRack)}, trockenes Wetter"),
            Row("geräuchert", ItemIds.SmokedMeat, ItemIds.SmokedFish, $"{NameOf(BlockIds.SmokeRack)}, {NameOf(BlockIds.SmokePan)}, Holz"),
            Row("gepökelt", ItemIds.CuredMeat, ItemIds.CuredFish, $"{NameOf(BlockIds.Barrel)}, {NameOf(ItemIds.Salt)}"),
            Row("gepökelt, dann geräuchert", ItemIds.SmokedHam, 0, "alles für beides"));
    }
}
