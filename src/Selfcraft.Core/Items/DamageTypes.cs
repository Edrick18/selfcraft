namespace Selfcraft.Core.Items;

/// <summary>
/// Wie ein Schlag trifft: schneidend (Hieb), spitz (Stich) oder stumpf (Wucht). Jede Waffe, jedes Geschoss und jeder Angriff eines
/// Tiers hat eine Schadensart; Rüstungen (<see cref="ArmorParts.Resist"/>) und die Panzer der Tiere halten die drei verschieden gut aus.
/// </summary>
public enum DamageType : byte
{
    Slash,  // Hieb: Schwerter, Äxte, Klauen
    Pierce, // Stich: Speere, Pfeile, Hauer, Bisse
    Blunt,  // Wucht: Keulen, Hämmer, Hörner, Fäuste
}

public static class DamageTypes
{
    public const int Count = 3;

    public static readonly DamageType[] All = [DamageType.Slash, DamageType.Pierce, DamageType.Blunt];

    public static string Name(DamageType type) => type switch
    {
        DamageType.Slash => "Hieb",
        DamageType.Pierce => "Stich",
        _ => "Wucht",
    };

    /// <summary>Die Schadensart eines Nahkampfwerkzeugs nach Bauform und Art. Ohne Werkzeug (die Faust) ist es Wucht.</summary>
    public static DamageType Of(ToolInfo? tool)
    {
        if (tool is null) return DamageType.Blunt;
        return tool.Form switch
        {
            ToolForm.Club or ToolForm.Mallet or ToolForm.Sledge or ToolForm.Mace or ToolForm.StunBaton => DamageType.Blunt,
            ToolForm.WarPick or ToolForm.Pike => DamageType.Pierce,
            ToolForm.BattleAxe or ToolForm.GreatAxe or ToolForm.Halberd or ToolForm.Longsword or ToolForm.Hatchet or ToolForm.Cleaver
                or ToolForm.Sickle or ToolForm.Machete or ToolForm.FoldingSpade or ToolForm.TitanAxe => DamageType.Slash,
            _ => tool.Kind switch
            {
                ToolKind.Sword or ToolKind.Axe or ToolKind.Knife or ToolKind.Scythe or ToolKind.Saw or Content.ToolItems.ShearsKind => DamageType.Slash,
                ToolKind.Spear or ToolKind.Pickaxe => DamageType.Pierce,
                _ => DamageType.Blunt,
            },
        };
    }

    /// <summary>Die Schadensart eines Geschosses: Breitspitzen schneiden, alles andere sticht.</summary>
    public static DamageType Of(Hunting.AmmoKind kind) => kind == Hunting.AmmoKind.Broadhead ? DamageType.Slash : DamageType.Pierce;
}
