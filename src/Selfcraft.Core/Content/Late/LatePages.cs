using Selfcraft.Core.Help;
using Selfcraft.Core.Items;
using Selfcraft.Core.World;

namespace Selfcraft.Core.Content;

/// <summary>Lexikon der Gruppe „Zweite Ausführungen“ (<see cref="LateIds"/>): vier Seiten und Abschnitte für Schlafen und Heilmittel. Das Luftkissen steht in Lexicon.Hover.cs.</summary>
public static class LatePages
{
    private static ushort[] Range(ushort first, int count) => [.. Enumerable.Range(first, count).Select(i => (ushort)i)];

    private static string Name(ushort id) => ItemRegistry.Get(id).Name;

    public static IEnumerable<LexiconPage> Pages() => [MetalPage(), ArmorPage(), WeaponPage(), GlowPage()];

    private static LexiconPage MetalPage()
    {
        ushort[] tableware = [LateIds.Cutlery, LateIds.Goblet, LateIds.Candlestick, LateIds.Vase], jewels = Range(LateIds.Jewels, LateIds.JewelCount);
        ushort[] rare = [OreIds.NickelIngot, OreIds.CupronickelIngot, OreIds.ElectrumIngot, OreIds.MolybdochalkosIngot, OreIds.Emerald, OreIds.Peridot, OreIds.Ilmenite];
        return new LexiconPage("guide:seltene_metalle", Lexicon.Metals, "Nickel, Elektrum, Bleibronze und Titan",
        [
            LexiconPart.Text("Diese Metalle und Steine taugen nicht für gewöhnliches Werkzeug. Jedes hat etwas anderes, das es besser kann."),
            LexiconPart.List([.. rare.Select(id => $"{Name(id)}: {LateItems.Uses(id)}.")]),
            LexiconPart.Heading("Titan aus Ilmenit"),
            LexiconPart.List(
                $"Weißfarbe: Ilmenit in ein Fass mit Schwefelsäure legen. Nach {LateItems.WhiteHours:0} Spielstunden gibt jeder Liter zwei Titanweiß.",
                $"Metall: Der Elektroofen macht aus {LateItems.IlmenitePerSponge} Ilmenit und Koks einen Titanschwamm, dann aus {LateItems.SpongePerSheet} Schwämmen und Flussmittel ein Titanblech."),
            LexiconPart.Recipes(LateIds.TitanWhite, LateIds.TitanSponge, LateIds.TitanSheet, ItemIds.DyeOf(Dye.White)),
            LexiconPart.Heading("Nickelstahl"),
            LexiconPart.Text($"Der Elektroofen verschmilzt {LateItems.SteelPerNickel} Stahlbleche mit einem Nickelbarren. Der Stahl bleibt auch bei Frost zäh."),
            LexiconPart.Recipes(LateIds.NickelSteel),
            LexiconPart.Heading("Lagerschalen und Armaturen"),
            LexiconPart.Text("In Bleibronze läuft eine Welle fast ohne Fett: Elektromotor und Lore kommen damit mit weniger Eisen aus. Armaturen ersetzen an Spüle, Waschbecken und Badewanne das Rohr."),
            LexiconPart.Recipes(LateIds.Bearing, LateIds.Fitting),
            LexiconPart.Heading("Für den Tisch"),
            LexiconPart.Text("Der Kerzenleuchter lässt sich mit Rechtsklick anzünden und löschen."),
            LexiconPart.Recipes(tableware),
            LexiconPart.Heading("Schmuck und Armbanduhr"),
            LexiconPart.Text("Mit der Uhr in der Hand oder am Handgelenk siehst du die Uhrzeit, auch wenn die Info-Tafel ausgeschaltet ist."),
            LexiconPart.Recipes(jewels),
            LexiconPart.See("guide:zweite_ruestung", "guide:stromwaffen", "guide:tiegelstahl", "guide:erze"),
        ],
            [LateIds.TitanWhite, LateIds.TitanSponge, LateIds.TitanSheet, LateIds.NickelSteel, LateIds.Bearing, LateIds.Fitting, .. tableware, .. jewels]);
    }

    private static LexiconPage ArmorPage()
    {
        var rows = ArmorParts.SecondSets.Select(x => $"{ArmorParts.FormName(x.Form)}|{ArmorParts.Protection(x.Form, x.Stuff) * 100:0} %|{ArmorParts.GuardOf(x.Form, x.Stuff).Level}|{ArmorParts.LoadOf(x.Form) * 100:0} %")
            .Prepend("Rüstung|Schutz|Schutzstufe|bremst").ToArray();
        return new LexiconPage("guide:zweite_ruestung", Lexicon.Craft, "Taucheranzug und Titanrüstung",
        [
            LexiconPart.Text("Zwei Rüstungen für Strom und Moderne. Die eine ist für das Wasser gemacht, die andere für die Höhe."),
            LexiconPart.Table(rows),
            LexiconPart.Heading("Strom: Taucheranzug"),
            LexiconPart.List(
                $"Im ganzen Satz reicht die Luft unter Wasser {ArmorParts.DivingBreath:0}-mal so lange. Einzelne Teile helfen nach ihrem Anteil, ohne den Helm hilft keines.",
                "Er hält auch dicht: Du wirst weder im Wasser noch im Regen nass.",
                "Er kommt direkt über die Kleidung. Gegen Zähne und Klingen schützt er schlecht, und an Land ist er schwer."),
            LexiconPart.Recipes(Range(LateIds.DivingSuit, ArmorParts.BodySpots)),
            LexiconPart.Heading("Moderne: Titanrüstung"),
            LexiconPart.List(
                "Darunter braucht sie nur das Polster, keine Kette. Sie schützt wie Stahl und bremst dabei fast nicht.",
                $"Federn an Knien und Schienbeinen fangen Stürze ab: Im ganzen Satz bleiben {(1 - ArmorParts.TitanFall) * 100:0} % des Schadens."),
            LexiconPart.Recipes(Range(LateIds.TitanArmor, ArmorParts.BodySpots)),
            LexiconPart.See("guide:ruestung", "guide:spaete_ruestung", "guide:seltene_metalle", "guide:gummi"),
        ],
            Range(LateIds.DivingSuit, LateIds.ArmorCount));
    }

    private static LexiconPage WeaponPage()
    {
        ushort[] weapons = [LateIds.StunBaton, LateIds.Machete, LateIds.FoldingSpade, LateIds.TitanAxe];
        return new LexiconPage("guide:stromwaffen", Lexicon.Craft, "Schlagstock, Machete, Klappspaten und Titanbeil",
        [
            LexiconPart.Text("Vier Nahkampfwaffen für Strom und Moderne. Härter als ein Stahlschwert schlägt keine, aber jede kann etwas, das ein Schwert nicht kann."),
            LexiconPart.List([.. weapons.Select(id => LateWeapons.Note(id) + ".")]),
            LexiconPart.Text("Der Schlagstock lädt an der Ladestation. Leer ist er nur noch ein Stock."),
            LexiconPart.Recipes(weapons),
            LexiconPart.See("guide:kampf", "guide:schaden", "guide:werkzeuge", "guide:akkugeraete", "guide:seltene_metalle"),
        ],
            weapons);
    }

    private static LexiconPage GlowPage() => new("guide:leuchtpilze", Lexicon.Craft, "Pilzleuchte und Leuchtfarbe",
    [
        LexiconPart.Text("Die blauen Leuchtpilze aus den Höhlen lassen sich pflücken und verarbeiten. Ihr Licht ist schwach, aber es geht nie aus."),
        LexiconPart.List(
            $"{Name(LateIds.ShroomLantern)}: {LateItems.Help(LateIds.ShroomLantern)}",
            $"{Name(LateIds.GlowPaint)}: {LateItems.Help(LateIds.GlowPaint)}"),
        LexiconPart.Recipes(LateIds.ShroomLantern, LateIds.GlowPaint),
        LexiconPart.See("guide:hoehlen", "guide:licht", "guide:seltene_metalle"),
    ],
        [LateIds.ShroomLantern, LateIds.GlowPaint]);

    /// <summary>Abschnitt im Artikel „Schlafen“.</summary>
    public static IEnumerable<LexiconPart> BedParts() =>
    [
        LexiconPart.Heading("Schlafplätze mit eigenem Können"),
        LexiconPart.List([.. new[] { LateIds.MassageBed, LateIds.Capsule, LateIds.AirMattress, LateIds.BivouacTent }.Select(id => $"{Name(id)}: {LateItems.Help(id)}")]),
    ];

    /// <summary>Abschnitt im Artikel „Heilmittel und Verarzten“.</summary>
    public static IEnumerable<LexiconPart> HealParts(IReadOnlyList<ItemDef> heals) => heals.All(d => d.Id != LateIds.Infusion) ? [] :
    [
        LexiconPart.Heading("Infusion und Autoinjektor"),
        LexiconPart.List([.. new[] { LateIds.Infusion, LateIds.Injector }.Select(id => $"{Name(id)}: {LateItems.Uses(id)}.")]),
        LexiconPart.Recipes(LateIds.Infusion, LateIds.Injector),
    ];
}
