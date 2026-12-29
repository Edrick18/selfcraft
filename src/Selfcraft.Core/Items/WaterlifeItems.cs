using Selfcraft.Core.World;

namespace Selfcraft.Core.Items;

public static partial class ItemIds
{
    // Wasserwelt: 3680–3719
    public const ushort RawCrab = WaterlifeItemsFrom, CookedCrab = WaterlifeItemsFrom + 1, RawMussel = WaterlifeItemsFrom + 2, CookedMussel = WaterlifeItemsFrom + 3,
        DriedKelp = WaterlifeItemsFrom + 4, FrogLegs = WaterlifeItemsFrom + 5, FriedFrogLegs = WaterlifeItemsFrom + 6, Jelly = WaterlifeItemsFrom + 7;
}

/// <summary>
/// Gegenstände der Wasserwelt (<see cref="Waterlife"/>) und ihre Kurztexte. Neue Ketten gibt es nicht: Krebse, Muscheln und Froschschenkel brät man
/// wie Fisch, Tang trocknet auf dem Gestell oder düngt den Acker, Muschelschalen sind Kalk wie die vom Strand. Alle Zahlen vorläufig (Claude).
/// </summary>
public static class WaterlifeItems
{
    /// <summary>Alle Gegenstände der Gruppe. Neues nur hinten anfügen.</summary>
    public static readonly ushort[] Ids =
        [ItemIds.RawCrab, ItemIds.CookedCrab, ItemIds.RawMussel, ItemIds.CookedMussel, ItemIds.DriedKelp, ItemIds.FrogLegs, ItemIds.FriedFrogLegs, ItemIds.Jelly];

    public const float RawCrabSatiety = 50, CookedCrabSatiety = 190, RawMusselSatiety = 40, CookedMusselSatiety = 120, DriedKelpSatiety = 80, FrogLegsSatiety = 40, FriedFrogLegsSatiety = 130;

    /// <summary>So viele Muscheln gibt eine Bank, und so oft ist eine leere Schale dabei, aus der Kalk wird.</summary>
    public const double MusselsPerBed = 2, MusselSpread = 1, ShellChance = 0.5;

    /// <summary>So viel Kalium und Stickstoff bringt frischer Tang auf den Acker: mehr als Holzasche, weniger als Pottasche.</summary>
    public const double KelpPotassium = 28, KelpNitrogen = 6;

    /// <summary>Wasserlinsen und Krebsschere holt man im Sommer aus dem Teich und gräbt sie unter: etwas Stickstoff, weniger als Mist.</summary>
    public const double PondNitrogen = 12;

    /// <summary>So lange hängt Tang auf dem Trockengestell, bis er dürr ist (Spielstunden bei gutem Wetter).</summary>
    public const double KelpDryHours = 18;

    public static IEnumerable<ItemDef> Defs() =>
    [
        Food(ItemIds.RawCrab, "raw_crab", "Krebs", RawCrabSatiety),
        Food(ItemIds.CookedCrab, "cooked_crab", "Gekochter Krebs", CookedCrabSatiety),
        Food(ItemIds.RawMussel, "raw_mussel", "Muschelfleisch", RawMusselSatiety),
        Food(ItemIds.CookedMussel, "cooked_mussel", "Gebratenes Muschelfleisch", CookedMusselSatiety),
        Food(ItemIds.DriedKelp, "dried_kelp", "Getrockneter Tang", DriedKelpSatiety, FoodGroup.Vegetable),
        Food(ItemIds.FrogLegs, "frog_legs", "Froschschenkel", FrogLegsSatiety),
        Food(ItemIds.FriedFrogLegs, "fried_frog_legs", "Gebratene Froschschenkel", FriedFrogLegsSatiety),
        new(ItemIds.Jelly, "jelly", "Qualle", Modern.IconTile(ItemIds.Jelly)),
    ];

    private static ItemDef Food(ushort id, string key, string name, float satiety, FoodGroup group = FoodGroup.Protein) => new(id, key, name, Modern.IconTile(id), new FoodInfo(satiety, group));

    /// <summary>Was auf der Feuerstelle daraus wird (<see cref="Cooking.Single"/>).</summary>
    public static (ushort Output, double MeltPoint, double Seconds)? Fry(ushort id) => id switch
    {
        ItemIds.RawCrab => (ItemIds.CookedCrab, 150, 20),
        ItemIds.RawMussel => (ItemIds.CookedMussel, 150, 15),
        ItemIds.FrogLegs => (ItemIds.FriedFrogLegs, 150, 20),
        _ => null,
    };

    /// <summary>Haltbarkeit (<see cref="Farming.Perish"/>): roh verdirbt es so schnell wie Fisch.</summary>
    public static (double FreshHours, double TransitionHours, double Rot)? Perish(ushort id) => id switch
    {
        ItemIds.RawCrab or ItemIds.RawMussel or ItemIds.FrogLegs => (36, 24, 1),
        ItemIds.CookedCrab or ItemIds.CookedMussel or ItemIds.FriedFrogLegs => (120, 36, 1),
        ItemIds.DriedKelp => (2160, 224, 0.25),
        _ => null,
    };

    /// <summary>Was ein Block der Gruppe hergibt; null, wenn er nur sich selbst gibt.</summary>
    public static List<ItemStack>? Roll(ushort block, Random rng)
    {
        ushort kind = Modern.ItemOf(block);
        var list = new List<ItemStack>();
        void Add(ushort item, int n) { if (n > 0) list.Add(new ItemStack(item, n)); }
        switch (kind)
        {
            case BlockIds.MusselBed or BlockIds.RiverMussels:
                Add(ItemIds.RawMussel, System.Math.Max(1, BlockDrops.Amount(rng, MusselsPerBed, MusselSpread)));
                Add(ItemIds.Lime, rng.NextDouble() < ShellChance ? 1 : 0);
                return list;
            case BlockIds.GiantClam:
                Add(ItemIds.RawMussel, 2 + rng.Next(2));
                Add(ItemIds.Lime, 1);
                return list;
            case BlockIds.Vent:
                Add(ItemIds.Sulfur, 1 + rng.Next(2)); // die gelben Krusten
                return list;
            case BlockIds.Sedge:
                Add(ItemIds.DryGrass, 1);
                return list;
            case BlockIds.WaterSnails or BlockIds.Barnacles:
                Add(ItemIds.Lime, rng.NextDouble() < ShellChance ? 1 : 0);
                return list;
            case BlockIds.SunkenBranch:
                Add(ItemIds.Stick, 1 + rng.Next(2));
                return list;
            case BlockIds.SunkenLog:
                Add(ItemIds.Firewood, 1 + rng.Next(2)); // etwas weniger als vom angeschwemmten
                return list;
            default: return null;
        }
    }

    /// <summary>Kurztext im Nachschlagewerk: was es ist und woher es kommt.</summary>
    public static string Help(ushort id) => id switch
    {
        BlockIds.TallPondweed => "Steht in Seen und Teichen bis knapp unter die Fläche. Dazwischen stehen gern Fische.",
        BlockIds.Hornwort => "Buschig verzweigt, in ruhigem Süßwasser. Wächst auch im eigenen Teich.",
        BlockIds.Waterweed => "Niedriges, dichtes Kraut am Grund flacher Seen und Teiche.",
        BlockIds.Stonewort => "Niedriger, rauer Rasen in klaren, auch tieferen Seen.",
        BlockIds.Eelgrass => "Wiesen auf Sand im flachen Meer, in kühlem und in warmem Wasser.",
        BlockIds.Bladderwrack => "Ledrige Algen mit Luftblasen, auf Kies und Stein nahe der Küste. Auf dem Acker düngt er mit Kalium.",
        BlockIds.Kelp => $"Wächst in kühlem Meer in Wäldern vom Grund bis unter die Fläche. Auf dem Acker düngt er mit Kalium, auf dem Trockengestell wird er in {KelpDryHours:0} Spielstunden zu Nahrung.",
        BlockIds.RedAlgae => "Feine, dunkelrote Büschel auf dem Grund des Meeres.",
        BlockIds.Sponge => "Ein Bündel hohler Röhren. Wächst in warmem Meer zwischen Korallen, in kühlem nur in der Tiefe.",
        BlockIds.SeaAnemone => "Sitzt in warmem Meer zwischen Korallen und wiegt ihre Fangarme.",
        BlockIds.MusselBed => "Bänke auf dem Grund kühler Meere. Abgebaut geben sie Muschelfleisch, manchmal auch Kalk aus den Schalen.",
        BlockIds.RiverMussels => "Stecken im Sand von Flüssen und Seen. Abgebaut geben sie Muschelfleisch, manchmal auch Kalk aus den Schalen.",
        BlockIds.WaterSnails => "Kriechen über den Grund von Seen und Meer. Ihre Häuser geben manchmal Kalk.",
        BlockIds.Starfish => "Liegt auf dem Meeresgrund, oft bei den Muscheln.",
        BlockIds.SeaUrchin => "Sitzt auf dem Meeresgrund zwischen Tang und Korallen.",
        BlockIds.SunkenBranch => "Voll Wasser gesogenes Holz am Grund. Gibt Stöcke.",
        BlockIds.SunkenLog => "Vor langer Zeit gesunken, dunkel und weich. Gibt Feuerholz.",
        BlockIds.Crowfoot => "Flutet in langen Strängen mit der Strömung, blüht weiß an der Fläche.",
        BlockIds.RiverGrass => "Lange Blätter, die sich in Flüssen mit der Strömung legen.",
        BlockIds.WaterMoss => "Dunkelgrüne Polster auf Steinen in Bächen und Flüssen.",
        BlockIds.WallCoral => "Überzieht in warmem Meer Riffwände, Überhänge und Steine. Haftet an jeder festen Fläche.",
        BlockIds.SoftCoral => "Weiche, verzweigte Äste ohne Skelett. Sitzt im warmen wie im kühlen Meer an Fels, auch unter Überhängen und in der Tiefe.",
        BlockIds.Barnacles => "Dicht an dicht auf den Felsen kühler Meere. Ihre Schalen geben manchmal Kalk.",
        BlockIds.AlgaeTurf => "Kurzer Rasen auf Steinen in Seen und im Meer. Haftet auch an Wänden.",
        BlockIds.GiantClam => "Liegt offen im warmen Meer auf Riffen und dem Sand daneben. Abgebaut gibt sie viel Muschelfleisch und Kalk.",
        BlockIds.TubeSponge => "Hohe, violette Röhren auf Riffen im warmen Meer.",
        BlockIds.TableCoral => "Breite Platten auf kurzem Fuß, auf Riffen im warmen Meer.",
        BlockIds.SugarKelp => $"Breite, gewellte Blätter am Grund kühler Meere, auch unter dem Dach der Tangwälder. Düngt den Acker mit Kalium und trocknet auf dem Trockengestell in {KelpDryHours:0} Spielstunden wie Tang.",
        BlockIds.ThongWeed => "Lange Riemen im flachen, kühlen Meer. Bei wenig Wasser legen sie sich unter der Fläche um. Düngt den Acker mit Kalium.",
        BlockIds.SeaPen => "Steckt in der Tiefe im Sand und fängt mit seinen Fiedern, was vorbeitreibt.",
        BlockIds.ColdCoral => "Weiße Gestrüppe auf Kies und Klippen in der Tiefe, wo kein Licht mehr hinkommt.",
        BlockIds.GlassSponge => "Zarte Kelche mit durchbrochener Wand, nur in tiefem Meer.",
        BlockIds.TubeWorms => "Dichte Bündel um warme Schlote in der Tiefe. Ihre roten Kronen leuchten schwach.",
        BlockIds.Vent => "Der offene Kopf eines Schlots am tiefen Meeresgrund. Er glimmt und verrät ihn von Weitem. Seine gelben Krusten geben Schwefel.",
        BlockIds.VentStone => "Dunkler Fels mit gelben Krusten rings um warme Schlote in der Tiefe. Hart und zum Bauen geeignet.",
        BlockIds.Shoreweed => "Kurzer Rasen im flachen Wasser am Ufer von Seen.",
        BlockIds.WaterSoldier => "Stachlige Rosetten, die auf Teichen und Seen schwimmen. Untergegraben düngen sie mit Stickstoff.",
        BlockIds.Duckweed => "Ein Teppich aus winzigen Blättern auf stillen Teichen. Untergegraben düngt er mit Stickstoff.",
        BlockIds.YellowLily => "Schwimmt wie die Seerose auf Seen, mit kleinen gelben Blüten.",
        BlockIds.Sargassum => "Treibt in losen Teppichen auf dem offenen Meer. Düngt den Acker mit Kalium.",
        BlockIds.WaterPlantain => "Steht mit den Füßen im Wasser, am Rand von Seen, Teichen und Flüssen.",
        BlockIds.Sedge => "Dichte Horste an feuchten Ufern und im flachen Wasser. Geschnitten geben sie Trockengras.",
        _ when Waterlife.IsReefRock(id) => "Der bunte, bewachsene Fels der Riffe im warmen Meer. Abgebaut zerfällt er in Korallenstücke; vier lebende einer Farbe geben wieder einen Block zum Bauen.",
        _ when Waterlife.IsCoral(id) => "Wächst in warmem Meer in Riffen, vom flachen Wasser bis in mittlere Tiefe.",
        ItemIds.RawCrab => "Auch aus Reuse und Schleppnetz. Ab 150 °C gegart macht er satt, roh taugt er als Köder.",
        ItemIds.CookedCrab => "Krebs an der Feuerstelle oder auf dem Herd gegart.",
        ItemIds.RawMussel => "Aus Muschelbänken am Grund von Meer, Fluss und See. Braten, in den Eintopf geben oder als Köder nehmen.",
        ItemIds.CookedMussel => "Muschelfleisch an der Feuerstelle oder auf dem Herd gebraten.",
        ItemIds.DriedKelp => "Tang vom Trockengestell: knusprig, salzig und lange haltbar.",
        ItemIds.FrogLegs => "Frösche leben an Seen und Flüssen. Die Schenkel braten oder als Köder nehmen.",
        ItemIds.Jelly => "Quallen treiben im Meer. Als Köder nehmen wie Fleisch.",
        ItemIds.FriedFrogLegs => "Froschschenkel an der Feuerstelle oder auf dem Herd gebraten.",
        _ => "",
    };
}
