using Selfcraft.Core.Gen;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Help;

/// <summary>Lexikon: Vorrat, von der Salzsuche bis zum Pökelfleisch. Zahlen aus den Regeln (<see cref="Larder"/>).</summary>
public static partial class Lexicon
{
    /// <summary>Der Artikel „Vorrat“ aus seinen Abschnitten; Räuchern hängt sich hinter <see cref="CuringParts"/> an.</summary>
    private static IEnumerable<LexiconPage> LarderPages()
    {
        yield return new LexiconPage("guide:vorrat", Fire, "Vorrat für den Winter",
            [
                LexiconPart.Text("Im Winter wächst nichts, und frisches Fleisch hält nur wenige Tage. Trocknen, Räuchern und Pökeln machen es haltbar, Getrocknetes für Wochen, Geräuchertes und Gepökeltes für Jahre:"),
                KeepingTable(), // Guides.Larder.Drying.cs
                LexiconPart.Text("Trocknen und Räuchern haben eigene Artikel. Hier geht es um das Salz: Fleisch und Fisch pökelst du trocken, Gemüse legst du in Lake ein."),
                LexiconPart.Text($"Fertig Gekochtes hebst du im Steintopf auf: Versiegelt hält ein Eintopf {Farming.ShelfLifeDays(Cooking.CrockMeal(MealKind.MeatStew, seal: true)):0} Tage. Wie das geht, steht im Artikel über den Kochtopf."),
                .. SaltParts(),
                .. CuringParts(),
                LexiconPart.See("guide:trocknen", "guide:raeuchern", "guide:vorraete", "guide:erze", "guide:maschinen", "guide:feuerstelle", "guide:kochtopf", "guide:backofen"),
            ],
            [.. SaltAbout]);
    }

    private static ushort[] SaltAbout => [Larder.RockSalt, .. new[] { Larder.CopperPan, Larder.BronzePan }.SelectMany(p => new[] { p, Modern.With(p, true) }),
        ItemIds.Salt, ItemIds.SaltLump, ItemIds.BrineLiquid, ItemIds.BucketBrine, ItemIds.CuredMeat, ItemIds.CuredFish, ItemIds.PickledVegetables, ItemIds.Sauerkraut];

    private static LexiconPart[] SaltParts()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        ushort rock = Larder.RockSalt, lump = ItemIds.SaltLump, salt = ItemIds.Salt;
        double bucket = Barrels.BucketLiters * Larder.SaltPerLiter;
        return
        [
            LexiconPart.Heading("Salz finden"),
            LexiconPart.List(
                $"{NameOf(rock)} liegt in flachen, rosa und weiß gebänderten Lagern im Schichtgestein, {TerrainGenerator.SaltShallow} bis {TerrainGenerator.SaltDeep} Blöcke tief.",
                "In Savanne und Wüste tritt es an manchen Stellen offen zutage. Dort siehst du es schon von weitem als helle Fläche.",
                "Der Geologenhammer spürt es auf, der Handbohrer zeigt, wie tief es liegt.",
                $"Zum Abbauen brauchst du eine Spitzhacke aus Kupfer. Ein Block gibt {Larder.LumpsPerBlock - Larder.LumpsSpread:0} bis {Larder.LumpsPerBlock + Larder.LumpsSpread:0} {NameOf(lump)}, ein ganzes Lager reicht für viele Winter.",
                $"Mahle die Brocken in der Mühle, von Hand oder an der Welle: Aus jedem werden {Larder.SaltPerLump} {NameOf(salt)}."),
            LexiconPart.Heading("Salz sieden"),
            LexiconPart.List(
                "Am Meer kommst du ohne Bergbau zu Salz: Setz die Siedepfanne auf eine Feuerstelle.",
                $"Schöpf einen Eimer im Meer und gieß ihn mit Rechtsklick hinein. Aus Kupfer fasst sie {Larder.CopperPanLiters} Liter, aus Bronze {Larder.BronzePanLiters}.",
                "Der Eimer heißt dann „Eimer mit Meerwasser“. Wasser aus Seen, Flüssen und Höhlen ist süß, davon bleibt nichts übrig.",
                $"Solange das Feuer brennt, verkocht alle {Larder.BoilSeconds:0} Sekunden ein Liter. Ein voller Eimer hinterlässt {bucket:0} {NameOf(salt)}.",
                $"Mit leerer Hand nimmst du das Salz heraus. Liegen {Larder.PanSaltMost} {NameOf(salt)} darin, wartet die Pfanne, bis du sie leerst."),
            LexiconPart.Recipes(Larder.CopperPan, Larder.BronzePan),
        ];
    }

    private static LexiconPart[] CuringParts()
    {
        static string NameOf(ushort id) => ItemRegistry.Get(id).Name;
        static string Days(ushort id) => $"{Farming.ShelfLifeDays(id):0.#}";
        static string Row(string what, ushort raw, ushort cooked, ushort cured) => $"{what}|{Days(raw)}|{(cooked == 0 ? "–" : Days(cooked))}|{Days(cured)}";
        var meat = Larder.Cures.First(c => c.Raw == ItemIds.RawMeat);
        var cabbage = Larder.Cures.First(c => c.Raw == ItemIds.Cabbage);
        string vegetables = string.Join(", ", Larder.Cures.Where(c => c.Cured == ItemIds.PickledVegetables).Select(c => NameOf(c.Raw)));
        return
        [
            LexiconPart.Heading("Fleisch und Fisch pökeln"),
            LexiconPart.List(
                "Das Fass muss trocken sein, also keine Flüssigkeit darin.",
                $"Leg rohes Fleisch, Geflügel oder Fischfilet ins Feld „Zutat“, dazu je Stück {meat.Salt} {NameOf(ItemIds.Salt)} ins Feld „Salz“. Auf einmal gehen {Larder.CureLimit(meat)} Stück.",
                $"Nach {meat.Days:0} Tagen ist es {NameOf(meat.Cured)} oder {NameOf(ItemIds.CuredFish)}. Wie lange es noch dauert und was fehlt, steht im Fenster und oben in der Anzeige, wenn du das Fass anschaust."),
            LexiconPart.Heading("Gemüse einlegen"),
            LexiconPart.List(
                $"Gieß Wasser ins Fass und leg je {Larder.LitersPerSalt} Liter ein {NameOf(ItemIds.Salt)} dazu. Reicht es für alles, wird das Wasser sofort zu Lake. Auch Meerwasser braucht so viel Salz.",
                $"In die Lake kommt {NameOf(cabbage.Raw)}, daraus wird {NameOf(cabbage.Cured)}. Aus {vegetables} wird {NameOf(ItemIds.PickledVegetables)}.",
                $"Jedes Stück braucht {cabbage.Brine} Liter Lake und {cabbage.Days:0} Tage. Ein volles Fass nimmt {Larder.CureLimit(cabbage)} Stück auf.",
                "Was von der Lake übrig bleibt, nimmst du fürs nächste Mal oder schöpfst es mit dem Eimer heraus."),
            LexiconPart.Heading("Gut zu wissen"),
            LexiconPart.List(
                "Im Salz und in der Lake verdirbt nichts mehr. Die Zeit läuft auch, wenn niemand in der Nähe ist.",
                "Reicht das Salz oder die Lake nach dem Nachlegen nicht mehr für alles, steht es still, bis du nachfüllst. Was schon geschafft ist, bleibt, aber solange verdirbt das Rohe wie sonst auch.",
                "Legst du später etwas dazu, dauert es für alles zusammen entsprechend länger. Nimmst du es zu früh heraus, ist es noch roh, und das Salz bleibt im Fass.",
                "Gepökeltes und Eingelegtes isst du ohne Feuer. Es macht etwas weniger satt als frisch Gebratenes.",
                "Beides kommt auch in den Kochtopf oder aufs Brot."),
            LexiconPart.Heading("Wie lange es hält"),
            LexiconPart.Text("Tage im Gepäck, kühl gelagert noch länger:"),
            LexiconPart.Table("Essen|frisch|gebraten|gepökelt oder eingelegt",
                Row("Fleisch", ItemIds.RawMeat, ItemIds.CookedMeat, ItemIds.CuredMeat), Row("Geflügel", ItemIds.RawPoultry, ItemIds.CookedPoultry, ItemIds.CuredPoultry),
                Row("Fisch", ItemIds.RawFillet, ItemIds.FriedFillet, ItemIds.CuredFish), Row("Kohl", ItemIds.Cabbage, 0, ItemIds.Sauerkraut),
                Row("Möhre", ItemIds.Carrot, 0, ItemIds.PickledVegetables), Row("Zwiebel", ItemIds.Onion, 0, ItemIds.PickledVegetables)),
        ];
    }
}
