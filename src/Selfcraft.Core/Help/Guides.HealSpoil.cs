using Selfcraft.Core.Items;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    /// <summary>
    /// Abschnitt im Artikel „Heilmittel und Verarzten“ darüber, was verdirbt und was nicht (Teil „Verderben“). Die Tage kommen aus
    /// <see cref="Farming.ShelfLifeDays"/>, die Namen aus der Registry; was beim Verderben bleibt, aus <see cref="Farming.LeftWhenSpoiled"/>. Nur,
    /// wenn unter diesen Heilmitteln etwas verdirbt; sonst leer. Zu den Heilmitteln zählen hier, was zu ihnen gehört: die Heilkräuter (für Umschlag
    /// und Tee, Süßholz nur für den Tee) und der Kochtopf mit Tee.
    /// </summary>
    private static IEnumerable<LexiconPart> HealSpoilParts(IReadOnlyList<ItemDef> heals)
    {
        var spoil = heals.Where(d => Farming.IsPerishable(d.Id)).ToList();
        if (spoil.Count == 0) return [];
        var keep = heals.Where(d => !Farming.IsPerishable(d.Id)).ToList();
        string Name(ushort id) => ItemRegistry.Get(id).Name;

        // alles, was verdirbt: die Heilmittel und, was dazugehört
        var all = spoil.Select(d => d.Id).ToList();
        void Also(bool wanted, params ushort[] ids)
        {
            if (wanted) all.AddRange(ids.Where(id => ItemRegistry.Exists(id) && Farming.IsPerishable(id) && !all.Contains(id)));
        }
        Also(all.Contains(ItemIds.Poultice) || all.Contains(ItemIds.HerbTea), ItemIds.HerbYarrow, ItemIds.HerbLavender);
        Also(all.Contains(ItemIds.HerbTea), ItemIds.HerbTeaPot, ItemIds.Licorice);

        // je gleiche Frist eine Zeile, die kürzeste zuerst
        var lines = all.GroupBy(Farming.ShelfLifeDays).OrderBy(g => g.Key)
            .Select(g => $"{(g.Key == 1 ? "1 Tag" : $"{g.Key:0.#} Tage")}: {string.Join(", ", g.Select(Name))}.").ToArray();

        // was beim Verderben bleibt: Verdorbenes oder das Gefäß
        var rotten = all.Where(id => Farming.LeftWhenSpoiled(id) == 0).Select(Name).ToList();
        var vessels = all.Where(id => Farming.LeftWhenSpoiled(id) != 0).Select(id => $"{Name(id)} lässt {Name(Farming.LeftWhenSpoiled(id))} zurück").ToList();
        var after = new List<string>();
        if (rotten.Count > 0) after.Add($"Verdorben wird aus {string.Join(", ", rotten)} {Name(ItemIds.Rot)} (zum Düngen).");
        if (vessels.Count > 0) after.Add($"Das Gefäß bleibt: {string.Join("; ", vessels)}.");

        var parts = new List<LexiconPart>
        {
            P.Heading("Was verdirbt"),
            P.Text("Was pflanzlich oder feucht ist, verdirbt wie Essen. Am Gegenstand steht, wie lange es noch frisch ist. Die Zahlen sind Spieltage."),
            P.List(lines),
            P.Text(string.Join(" ", after)),
        };
        if (keep.Count > 0)
            parts.AddRange([
                P.Text("Das hier verdirbt nicht:"),
                P.List([.. keep.Select(d => $"{d.Name}: {HealKeeps(d.Id)}")]),
            ]);
        parts.AddRange([
            P.Text("Wie bei Essen hält es kühl gelagert länger; in der Schnellleiste läuft die Frist mit voller Geschwindigkeit, in manchen Taschen langsamer. Mehr dazu im Artikel Vorräte und Verderben."),
            P.See("guide:vorraete"),
        ]);
        return parts;
    }

    /// <summary>
    /// Warum ein Heilmittel nicht verdirbt, in einem Satz (für die Gegenstandsseite und den Artikel). Für ein Heilmittel, das hier nicht
    /// vorkommt, steht nur, dass es sich hält.
    /// </summary>
    public static string HealKeeps(ushort id) => id switch
    {
        ItemIds.LinenBandage => "Trockenes Leinen fault nicht, der Verband hält sich.",
        ItemIds.HoneyBandage => "Honig konserviert und hält die Wunde rein, der Verband hält sich.",
        ItemIds.WaxedBandage => "Das Wachs versiegelt das Leinen gegen Nässe und Fäulnis, der Verband hält sich.",
        ItemIds.FirstAidKit => "Der Blechkasten schließt dicht, die Verbände darin halten sich.",
        ItemIds.SterileBandage => "Keimfrei verpackt und mit Branntwein ausgewaschen hält sich der Verband.",
        ItemIds.SprayBandage => "In der dichten Dose bleibt alles keimfrei, der Sprühverband hält sich.",
        Content.LateIds.Infusion => "Die Lösung ist keimfrei verschlossen, die Infusion hält sich.",
        Content.LateIds.Injector => "Jede Patrone ist zugeschmolzen, der Autoinjektor hält sich.",
        ItemIds.Tincture => "Der Branntwein konserviert die Kräuter, die Tinktur hält sich.",
        ItemIds.HealingDraught => "Branntwein und Honig konservieren, der Trank hält sich.",
        _ => "Es verdirbt nicht.",
    };
}
