using Selfcraft.Core.Entities;
using Selfcraft.Core.Items;
using P = Selfcraft.Core.Help.LexiconPart;

namespace Selfcraft.Core.Help;

public static partial class Lexicon
{
    /// <summary>Wie man den Angriff der Art nennt („mit Hieben“ gibt es nicht: man haut, sticht oder wuchtet).</summary>
    internal static string Verb(DamageType type) => type switch { DamageType.Slash => "hauen", DamageType.Pierce => "stechen", _ => "wuchten" };

    /// <summary>
    /// Wie der Artikel eine Waffe nennt (ohne Material), oder null, wenn es keine Nahkampfwaffe ist: Hieb, Stich und Wucht der Waffen
    /// kommen aus <see cref="DamageTypes.Of(ToolInfo?)"/>, hier steht nur der Name der Art.
    /// </summary>
    public static string? WeaponName(ToolInfo t) => t.Form switch
    {
        _ when Content.EpochTools.IsLate(t.Form) => null, // Akkugeräte
        ToolForm.Club => "Keule",
        ToolForm.Mace => "Streitkolben",
        ToolForm.WarPick => "Rabenschnabel",
        ToolForm.BattleAxe => "Streitaxt",
        ToolForm.GreatAxe => "Zweihandaxt",
        ToolForm.Halberd => "Hellebarde",
        ToolForm.Pike => "Pike",
        ToolForm.StunBaton => "Elektroschlagstock",
        ToolForm.Machete => "Machete",
        ToolForm.FoldingSpade => "Klappspaten",
        ToolForm.TitanAxe => "Titanbeil",
        ToolForm.Longsword => "Langschwert",
        ToolForm.Sledge => "Vorschlaghammer",
        ToolForm.Mallet => "Klöpfel und Schlägel",
        ToolForm.Hatchet => "Handbeil",
        ToolForm.Cleaver => "Hackmesser",
        ToolForm.Sickle => "Sichel",
        ToolForm.Mattock => "Keilhaue",
        ToolForm.Saw or ToolForm.Drill or ToolForm.PowerDrill or ToolForm.Chainsaw or ToolForm.Heavy or ToolForm.BroadShovel or ToolForm.Karst => null,
        _ => t.Kind switch
        {
            ToolKind.Sword => "Schwert",
            ToolKind.Spear => "Speer",
            ToolKind.Axe => "Beil",
            ToolKind.Pickaxe => "Spitzhacke",
            ToolKind.Hammer => "Hammer",
            ToolKind.Knife => "Messer",
            ToolKind.Scythe => "Sense",
            ToolKind.Saw => "Handsäge",
            _ => null,
        },
    };

    /// <summary>Die Geschosse nach Art, mit ihrem Namen im Artikel.</summary>
    private static readonly (Hunting.AmmoKind Kind, string Name)[] ShotKinds =
    [
        (Hunting.AmmoKind.Arrow, "Pfeile"), (Hunting.AmmoKind.Broadhead, "Jagdpfeile mit Breitspitze"), (Hunting.AmmoKind.Bolt, "Bolzen"),
        (Hunting.AmmoKind.Spear, "geworfene Speere"), (Hunting.AmmoKind.Javelin, "Wurfspieße"),
        (Hunting.AmmoKind.Harpoon, "Harpunen"), (Hunting.AmmoKind.Dart, "Betäubungspfeile"),
        (Hunting.AmmoKind.Ball, "Kugeln"), (Hunting.AmmoKind.Shot, "Schrot"),
    ];

    /// <summary>Gegen welche Arten eine Bauart schwach ist (Faktor unter 1), die schwächste zuerst: „stechen oder wuchten“.</summary>
    private static string WeakAgainst(Func<DamageType, float> resist)
    {
        var weak = DamageTypes.All.Where(t => resist(t) < 0.999f).OrderBy(resist).Select(Verb).ToArray();
        return weak.Length > 0 ? string.Join(" oder ", weak) : "–";
    }

    /// <summary>Gegen welche Arten eine Bauart gut hält (Faktor über 1,1), die stärkste zuerst: „hauen und stechen“.</summary>
    private static string StrongAgainst(Func<DamageType, float> resist)
    {
        var strong = DamageTypes.All.Where(t => resist(t) > 1.1f).OrderByDescending(resist).Select(Verb).ToArray();
        return strong.Length > 0 ? string.Join(" und ", strong) : "–";
    }

    private static IEnumerable<LexiconPage> DamagePages()
    {
        // Waffen: jede Art einmal, mit der Schadensart ihres ersten Gegenstands
        var kinds = ItemRegistry.All.Where(d => d.Tool is not null && WeaponName(d.Tool) is not null)
            .GroupBy(d => WeaponName(d.Tool!)!).Select(g => (Name: g.Key, Type: DamageTypes.Of(g.First().Tool))).ToList();
        string Weapons(DamageType type) => string.Join(", ", kinds.Where(k => k.Type == type).Select(k => k.Name)
            .Concat(type == DamageType.Blunt ? ["Faust (ohne Waffe)"] : []));
        string Shots(DamageType type) => string.Join(", ", ShotKinds.Where(s => DamageTypes.Of(s.Kind) == type).Select(s => s.Name));

        // Tiere: womit sie angreifen und wogegen sie gepanzert sind
        static string Armor(float a) => a > 0 ? $"{a * 100:0} %" : "–";
        var foeRows = new List<string> { "Tier|Greift an mit|Panzer|gegen Hieb|gegen Stich|gegen Wucht|Am besten" };
        foreach (var c in Creatures.All)
        {
            // verglichen werden die Prozente, wie sie in der Tabelle stehen: was dort gleich aussieht, ist auch gleich gut
            int Shown(DamageType t) => (int)System.Math.Round(c.ArmorAgainst(t) * 100);
            var best = DamageTypes.All.Where(t => Shown(t) < DamageTypes.All.Max(Shown)).OrderBy(Shown).ToArray();
            string bestText = best.Length == 0 ? "–" : string.Join(" oder ", best.Select(Verb));
            foeRows.Add($"{c.Name}|{(c.Damage > 0 ? DamageTypes.Name(c.Attack) : "greift nicht an")}|{Armor(c.Armor)}|"
                + string.Join("|", DamageTypes.All.Select(t => Armor(c.ArmorAgainst(t)))) + $"|{bestText}");
        }

        // Rat: was gegen die Rüstung einer Bauart hilft
        ArmorForm[] forms = [ArmorForm.Padding, ArmorForm.Chain, ArmorForm.Plate, ArmorForm.Scale, ArmorForm.Lamellar, ArmorForm.Brigandine, ArmorForm.Leather,
            ArmorForm.Pelt, ArmorForm.Makeshift, ArmorForm.Splinter, ArmorForm.Welding, ArmorForm.Ballistic, ArmorForm.Diving, ArmorForm.Titan];
        var adviceRows = forms.Select(f =>
                $"{ArmorParts.FormName(f)}|{WeakAgainst(t => ArmorParts.Resist(f, t))}|{StrongAgainst(t => ArmorParts.Resist(f, t))}")
            .Prepend("Wer das trägt|Besser angreifen mit|Schlecht gegen").ToArray();

        // was man gegen die Angriffsart der Tiere anzieht
        string Attackers(DamageType type)
        {
            var names = Creatures.All.Where(c => c.Damage > 0 && c.Attack == type).Select(c => c.Name).ToArray();
            return names.Length > 0 ? string.Join(", ", names) : "kein Tier";
        }
        string Wear(DamageType type) => string.Join(", ", forms.OrderByDescending(f => ArmorParts.Resist(f, type))
            .Where(f => ArmorParts.Resist(f, type) > 1.1f).Select(ArmorParts.FormName));

        // welche Bauart eine Art am besten und am schlechtesten aushält (aus den Faktoren der Bauarten)
        string Best(DamageType type) => ArmorParts.FormName(forms.OrderByDescending(f => ArmorParts.Resist(f, type)).First());
        string Worst(DamageType type) => ArmorParts.FormName(forms.OrderBy(f => ArmorParts.Resist(f, type)).First());

        yield return new LexiconPage("guide:schaden", Craft, "Schadensarten",
        [
            P.Text("Jeder Schlag und jedes Geschoss hat eine Schadensart: Hieb schneidet, Stich durchbohrt, Wucht zertrümmert. Rüstungen und Tiere halten die drei verschieden gut aus. Gegen jeden Gegner gibt es so die bessere Waffe, gegen jede Gefahr die bessere Rüstung."),
            P.Heading("Die drei Arten"),
            P.List(
                $"Hieb schneidet, mit Klingen und Beilen. Am besten hält {Best(DamageType.Slash)} ihn auf, am schlechtesten {Worst(DamageType.Slash)}.",
                $"Stich durchbohrt, mit Speeren, Spitzen und Pfeilen. Am besten hält {Best(DamageType.Pierce)} ihn auf, am schlechtesten {Worst(DamageType.Pierce)}.",
                $"Wucht zertrümmert, mit Keulen, Hämmern und Fäusten. Am besten hält {Best(DamageType.Blunt)} sie auf, am schlechtesten {Worst(DamageType.Blunt)}."),
            P.Heading("Welche Waffe welche Art hat"),
            P.List(
                $"Hieb: {Weapons(DamageType.Slash)}.",
                $"Stich: {Weapons(DamageType.Pierce)}.",
                $"Wucht: {Weapons(DamageType.Blunt)}.",
                $"Geschosse: Hieb: {Shots(DamageType.Slash)}. Stich: {Shots(DamageType.Pierce)}."),
            P.Text("Auf der Seite jeder Waffe steht ihre Schadensart. Sie ändert nicht, wie viel Schaden eine Waffe macht, nur wie viel davon die Rüstung des Gegners abhält."),
            P.Heading("Wie Rüstung die Arten aushält"),
            P.List(
                "Was eine Bauart durchlässt, wirkt je nach Art stärker oder schwächer. Im Mittel der drei Arten gilt der Schutz, der auf der Seite des Teils steht; es verschiebt sich nur, wogegen er gilt.",
                "Die Tabelle „Wogegen eine Bauart hält“ im Artikel Rüstung bauen zeigt alle Faktoren; die Seite jedes Teils nennt den Schutz je Art.",
                "Rüstung schützt nur gegen Tiere und Monster. Jedes Tier greift immer auf dieselbe Weise an, die Tabelle unten nennt sie."),
            P.Heading("Welche Tiere womit angreifen"),
            P.Table([.. foeRows]),
            P.Text("Auch Tiere halten die drei Arten verschieden aus: Die Rüstung ist der Anteil des Schadens, den ein Tier abhält; jede Schadensstufe der Waffe schwächt ihn. Die Spalten „gegen …“ zeigen sie je Art. „Am besten“ nennt, womit man ein Tier am leichtesten verwundet."),
            P.Heading("Was man gegen sie anzieht"),
            P.List([.. DamageTypes.All.Where(t => Creatures.All.Any(c => c.Damage > 0 && c.Attack == t))
                .Select(t => $"{DamageTypes.Name(t)} ({Attackers(t)}): am besten {Wear(t)}.")]),
            P.Heading("Rat für den Kampf"),
            P.Text("Wer Rüstung trägt, hat eine Schwäche. Gegen Kette zum Beispiel: stechen oder wuchten, nicht hauen."),
            P.Table([.. adviceRows]),
            P.See("guide:ruestung", "guide:kampf", "guide:heilen", "guide:ruinen", "guide:werkzeuge", "guide:jagd", "guide:kadaver"),
        ]);
    }
}
